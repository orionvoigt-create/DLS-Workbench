using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Game;
using DLS.Simulation;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// FAULTS: a list at the right of the editing area of things that are probably mistakes in the chip that's shown, and markers on them
	public static class FaultsPanel
	{
		public const string ButtonText = "FAULTS";
		public const float Width = 25;
		const float HeaderHeight = 2.2f;
		const float Pad = 0.3f;
		const float RowHeight = 2.6f;
		const float RowFontSize = 1.1f;
		const int FramesBetweenUpdates = 6;

		static readonly Color backgroundCol = ColHelper.MakeCol(0.11f);
		static readonly Color rowCol = ColHelper.MakeCol(0.15f);
		static readonly Color rowHoverCol = ColHelper.MakeCol(0.22f);
		static readonly Color fightCol = new(0.95f, 0.3f, 0.3f);
		static readonly Color clockCol = new(1f, 0.85f, 0.2f);
		static readonly Color unknownCol = new(0.75f, 0.45f, 1f);
		static readonly Color openCol = new(1f, 0.55f, 0.2f);
		static readonly Color unusedCol = new(0.6f, 0.6f, 0.6f, 0.55f);
		static readonly UIHandle ID_List = new("Faults_List");

		public static bool IsOn { get; private set; }
		public static IReadOnlyList<Fault> CurrentFaults => faults;
		public static Bounds2D PanelBounds { get; private set; }

		static List<Fault> faults = new();
		static int framesUntilUpdate;
		static Fault selected;
		static float selectedTime;
		static Project projectOfList;

		public static float GetWidth() => IsOn ? Width : 0;

		public static void Toggle(Project project)
		{
			IsOn = !IsOn;
			if (IsOn) MpuWindow.Close(); // (only one of them is docked at the right at a time)
			RaceWatch.Library = project.chipLibrary;
			RaceWatch.Clear();
			RaceWatch.Enabled = IsOn;
			if (!IsOn)
			{
				RaceWatch.PauseOnWarning = false;
				faults = new List<Fault>();
				selected = null;
			}

			framesUntilUpdate = 0;
		}

		public static void Reset()
		{
			if (IsOn) Toggle(Project.ActiveProject);
			IsOn = false;
			RaceWatch.Enabled = false;
			faults = new List<Fault>();
		}

		// Look for faults again every few frames (and right away when something has changed)
		static void UpdateFaults(Project project)
		{
			if (--framesUntilUpdate > 0 && projectOfList == project) return;
			framesUntilUpdate = FramesBetweenUpdates;
			projectOfList = project;

			Func<SimPinPath, bool> fightChecker = Simulator.GetFightChecker();
			int[] viewedPath = project.ActiveTab.Chips.Skip(1).Select(c => c.PartID).ToArray();
			faults = FaultFinder.Find(project.ViewedChip, pin => fightChecker(SimPinPath.For(project, pin)), RaceWatch.GetWarnings(), viewedPath);
			if (selected != null) selected = faults.FirstOrDefault(f => f.Element == selected.Element && f.Kind == selected.Kind);
		}

		// ---- The list ----

		public static void Draw(Project project, Bounds2D editArea, bool inOtherMenu)
		{
			if (!IsOn) return;
			UpdateFaults(project);

			UIThemeDLS theme = ActiveUITheme;
			PanelBounds = new Bounds2D(new Vector2(UI.Width - Width, EditArea.GetPanelsBottom(project)), new Vector2(UI.Width, editArea.Top));
			UI.DrawPanel(PanelBounds, backgroundCol);
			bool ignoreInputs = inOtherMenu || ContextMenu.HasFocus();

			// Header
			float top = PanelBounds.Top;
			string title = faults.Count == 0 ? ButtonText : $"{ButtonText} ({faults.Count})";
			UI.DrawText(title, theme.FontBold, theme.FontSizeRegular, new Vector2(PanelBounds.Left + Pad + 0.5f, top - HeaderHeight / 2), Anchor.TextCentreLeft, ColHelper.MakeCol(0.6f));
			HelpButton.Draw(new Vector2(PanelBounds.Right - Pad - 4.5f - Pad, top - Pad), "faults", HeaderHeight - Pad * 2, theme.ChipButton, ignoreInputs);
			if (UI.Button("CLOSE", theme.ChipButton, new Vector2(PanelBounds.Right - Pad, top - Pad), new Vector2(4.5f, HeaderHeight - Pad * 2), true, false, false, Anchor.TopRight, ignoreInputs: ignoreInputs))
			{
				Toggle(project);
				return;
			}

			// Pausing at clock warnings
			float pauseTop = top - HeaderHeight;
			string pauseText = RaceWatch.PauseOnWarning ? "PAUSING AT CLOCK WARNINGS" : "PAUSE AT CLOCK WARNINGS";
			ButtonTheme pauseTheme = RaceWatch.PauseOnWarning ? theme.MenuButtonTheme : theme.ChipButton;
			pauseTheme.fontSize = Mathf.Min(pauseTheme.fontSize, 1.25f);
			if (UI.Button(pauseText, pauseTheme, new Vector2(PanelBounds.Left + Pad, pauseTop), new Vector2(Width - Pad * 2, HeaderHeight - Pad * 2), true, false, false, Anchor.TopLeft, ignoreInputs: ignoreInputs))
			{
				RaceWatch.PauseOnWarning = !RaceWatch.PauseOnWarning;
			}

			float listTop = pauseTop - HeaderHeight + Pad;
			if (faults.Count == 0)
			{
				UI.DrawText("No faults found.", theme.FontRegular, theme.FontSizeRegular, new Vector2(PanelBounds.Left + Pad + 0.5f, listTop - 1.2f), Anchor.TextCentreLeft, ColHelper.MakeCol(0.6f));
				return;
			}

			Vector2 listSize = new(Width - Pad * 2, listTop - PanelBounds.Bottom - Pad);
			UI.DrawScrollView(ID_List, new Vector2(PanelBounds.Left + Pad, listTop), listSize, 0.2f, Anchor.TopLeft, theme.ScrollTheme, (topLeft, width, index, isLayoutPass) => DrawRow(topLeft, width, index, isLayoutPass, ignoreInputs), faults.Count);
		}

		static void DrawRow(Vector2 topLeft, float width, int index, bool isLayoutPass, bool ignoreInputs)
		{
			Fault fault = faults[index];
			Bounds2D bounds = new(topLeft + Vector2.down * RowHeight, topLeft + Vector2.right * width);
			bool hover = !ignoreInputs && !isLayoutPass && UI.MouseInsideBounds(bounds);
			UI.DrawPanel(bounds, hover || fault == selected ? rowHoverCol : rowCol);

			Color col = ColourOf(fault);
			UI.DrawPanel(new Vector2(bounds.Left, bounds.Top), new Vector2(0.35f, RowHeight), col, Anchor.TopLeft);

			string[] lines = SplitInTwo(fault.Text, width - 1.4f);
			Color textCol = fault.Faint ? ColHelper.MakeCol(0.6f) : Color.white;
			float lineGap = lines[1].Length == 0 ? 0 : RowFontSize * 1.1f;
			Vector2 textPos = new(bounds.Left + 0.9f, bounds.Centre.y);
			UI.DrawText(lines[0], ActiveUITheme.FontRegular, RowFontSize, textPos + Vector2.up * lineGap / 2, Anchor.TextCentreLeft, textCol);
			if (lines[1].Length > 0) UI.DrawText(lines[1], ActiveUITheme.FontRegular, RowFontSize, textPos + Vector2.down * lineGap / 2, Anchor.TextCentreLeft, textCol);

			UI.OverridePreviousBounds(bounds);
			if (hover && InputHelper.IsMouseDownThisFrame(MouseButton.Left))
			{
				selected = fault;
				selectedTime = Time.time;
				FlyTo(fault);
			}
		}

		static string[] SplitInTwo(string text, float width)
		{
			float Measure(string s) => UI.CalculateTextSize(s, RowFontSize, ActiveUITheme.FontRegular).x;
			if (Measure(text) <= width) return new[] { text, "" };

			string[] words = text.Split(' ');
			int first = 1;
			while (first < words.Length && Measure(string.Join(" ", words, 0, first + 1)) <= width) first++;
			string second = string.Join(" ", words, first, words.Length - first);
			if (Measure(second) > width)
			{
				while (second.Length > 0 && Measure(second + "...") > width) second = second[..^1];
				second = second.TrimEnd(' ', ',') + "...";
			}

			return new[] { string.Join(" ", words, 0, first), second };
		}

		static void FlyTo(Fault fault)
		{
			if (!TryGetPosition(fault, out Vector2 pos, out Vector2 size)) return;
			CameraController.FlyTo(Bounds2D.CreateFromCentreAndSize(pos, Vector2.Max(size, Vector2.one * 3)));
		}

		static bool TryGetPosition(Fault fault, out Vector2 pos, out Vector2 size)
		{
			size = Vector2.one;
			switch (fault.Element)
			{
				case PinInstance pin:
					pos = pin.GetWorldPos();
					return true;
				case WireInstance wire:
					pos = MiddleOf(wire);
					return true;
				case SubChipInstance sub:
					Bounds2D box = sub.SelectionBoundingBox;
					pos = box.Centre;
					size = box.Size;
					return true;
				default:
					pos = Vector2.zero;
					return false;
			}
		}

		static Vector2 MiddleOf(WireInstance wire)
		{
			int n = wire.WirePointCount;
			if (n == 0) return Vector2.zero;
			if (n == 1) return wire.GetWirePoint(0);
			float total = 0;
			for (int i = 0; i < n - 1; i++) total += (wire.GetWirePoint(i + 1) - wire.GetWirePoint(i)).magnitude;
			float half = total / 2;
			for (int i = 0; i < n - 1; i++)
			{
				Vector2 a = wire.GetWirePoint(i), b = wire.GetWirePoint(i + 1);
				float length = (b - a).magnitude;
				if (half <= length) return Vector2.Lerp(a, b, length == 0 ? 0 : half / length);
				half -= length;
			}

			return wire.GetWirePoint(n - 1);
		}

		static Color ColourOf(Fault fault) => fault.Kind switch
		{
			FaultKind.Fight => fightCol,
			FaultKind.TooCloseToClock => clockCol,
			FaultKind.Unknown => unknownCol,
			FaultKind.OpenInput => openCol,
			_ => unusedCol
		};

		// ---- Markers in the editing area ----

		public static void DrawMarkers(DevChipInstance chip)
		{
			if (!IsOn || projectOfList == null || chip != projectOfList.ViewedChip) return;

			foreach (Fault fault in faults)
			{
				if (!TryGetPosition(fault, out Vector2 pos, out Vector2 size)) continue;
				bool isSelected = fault == selected && Time.time - selectedTime < 4;
				float pulse = isSelected ? 1 + 0.25f * Mathf.Sin((Time.time - selectedTime) * 8) : 1;
				Color col = ColourOf(fault);

				switch (fault.Kind)
				{
					case FaultKind.TooCloseToClock:
						Seb.Vis.Draw.QuadOutline(pos, size + Vector2.one * 0.15f * pulse, 0.08f * pulse, col);
						Seb.Vis.Draw.Text(ActiveUITheme.FontBold, "CLOCK!", 0.32f, new Vector2(pos.x, pos.y + size.y / 2 + 0.25f), Anchor.TextCentre, col);
						break;
					case FaultKind.Unknown:
						Seb.Vis.Draw.Diamond(pos, Vector2.one * 0.32f * pulse, col);
						Seb.Vis.Draw.Text(ActiveUITheme.FontBold, "?", 0.28f, pos, Anchor.TextCentre, Color.black);
						break;
					default:
						Seb.Vis.Draw.PointOutline(pos, PinRadius * 2.1f * pulse, PinRadius * (fault.Faint ? 0.35f : 0.55f), col);
						break;
				}
			}
		}
	}
}
