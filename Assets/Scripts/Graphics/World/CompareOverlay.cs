using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Game;
using DLS.SaveSystem;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// COMPARE (under OLDER SAVES): marks what's changed in a chip since an older save of it, while it's open.
	// Added parts are outlined in green, removed ones in red where they were, moved ones get an arrow from their old place,
	// rewired wires are orange, and renamed pins say what they used to be called. A bar at the top steps through them.
	public static class CompareOverlay
	{
		public const string DoneText = "DONE";
		public const string NextText = ">";
		public const string PrevText = "<";
		public const float BarHeight = 2.6f;

		public static readonly Color AddedCol = new(0.3f, 0.95f, 0.4f);
		public static readonly Color RemovedCol = new(1, 0.3f, 0.3f);
		public static readonly Color MovedCol = new(0.35f, 0.8f, 1);
		public static readonly Color RewiredCol = new(1, 0.6f, 0.15f);
		public static readonly Color RenamedCol = new(1, 0.9f, 0.3f);

		const int FramesBetweenUpdates = 10;
		const float Pad = 0.3f;

		public static bool IsOn => older != null;
		public static string ChipName { get; private set; }
		public static string OlderLabel { get; private set; }
		public static IReadOnlyList<ChipDiff.Change> Changes => changes;
		public static int Index { get; private set; } = -1;
		public static readonly Dictionary<ChangeKind, int> LastDrawn = new(); // markers drawn in the last frame, of each kind (for tests)

		static ChipDescription older;
		static List<ChipDiff.Change> changes = new();
		static int framesUntilUpdate;
		static float selectTime;

		public static void Start(Project project, ChipDescription olderChip, string chipName, string olderLabel)
		{
			older = olderChip;
			ChipName = chipName;
			OlderLabel = olderLabel;
			Index = -1;
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
			project.OpenInTab(chipName);
			Refresh(project);
		}

		public static void Stop()
		{
			older = null;
			changes = new List<ChipDiff.Change>();
			Index = -1;
			LastDrawn.Clear();
		}

		// Is the chip that's being compared on the screen? (the marks are only shown on it, and not while looking inside a part)
		public static bool IsShowing(Project project) => IsOn && project?.ActiveTab != null && !project.IsLookingInside && ChipDescription.NameMatch(project.ActiveTab.RootChip.ChipName, ChipName);

		static void Refresh(Project project)
		{
			if (!IsShowing(project)) return;
			changes = ChipDiff.Compare(older, DescriptionCreator.CreateChipDescription(project.ViewedChip));
			if (Index >= changes.Count) Index = changes.Count - 1;
		}

		public static void Select(Project project, int index)
		{
			if (changes.Count == 0) return;
			Index = (index % changes.Count + changes.Count) % changes.Count;
			selectTime = Time.time;
			ChipDiff.Change change = changes[Index];
			Vector2 from = change.Kind == ChangeKind.Removed ? change.OldPos : change.NewPos;
			Bounds2D target = Bounds2D.CreateFromCentreAndSize(from, Vector2.one * 3);
			if (change.Kind == ChangeKind.Moved) target = Bounds2D.Grow(target, Bounds2D.CreateFromCentreAndSize(change.OldPos, Vector2.one * 3));
			CameraController.FlyTo(target);
		}

		// ---- The bar at the top of the editing area ----

		public static void DrawBar(Project project, Bounds2D editArea, bool inOtherMenu)
		{
			if (!IsOn) return;
			if (!IsShowing(project))
			{
				if (project?.ActiveTab != null && project.FindTab(ChipName) == null) Stop(); // (the chip has been closed)
				return;
			}

			if (--framesUntilUpdate <= 0)
			{
				framesUntilUpdate = FramesBetweenUpdates;
				Refresh(project);
			}

			UIThemeDLS theme = ActiveUITheme;
			bool ignoreInputs = inOtherMenu || ContextMenu.HasFocus();
			Bounds2D bar = new(new Vector2(editArea.Left, editArea.Top - BarHeight), new Vector2(editArea.Right, editArea.Top));
			UI.DrawPanel(bar, new Color(0.1f, 0.1f, 0.1f, 0.94f));
			UI.DrawPanel(new Vector2(bar.Left, bar.Bottom), new Vector2(bar.Width, 0.12f), MovedCol, Anchor.BottomLeft);

			float y = bar.Centre.y;
			Vector2 buttonSize = new(2.5f, BarHeight - Pad * 2);
			float x = bar.Left + Pad + 0.4f;
			string count = changes.Count == 0 ? "no changes" : changes.Count == 1 ? "1 change" : $"{changes.Count} changes";
			string title = $"SINCE {OlderLabel.ToUpperInvariant()}: {count}";
			UI.DrawText(title, theme.FontBold, theme.FontSizeRegular, new Vector2(x, y), Anchor.TextCentreLeft, ColHelper.MakeCol(0.75f));
			x += UI.CalculateTextSize(title, theme.FontSizeRegular, theme.FontBold).x + 1.2f;

			if (changes.Count > 0)
			{
				if (UI.Button(PrevText, theme.ChipButton, new Vector2(x, y), buttonSize, true, false, false, Anchor.CentreLeft, ignoreInputs: ignoreInputs)) Select(project, Index < 0 ? changes.Count - 1 : Index - 1);
				x += buttonSize.x + 0.25f;
				if (UI.Button(NextText, theme.ChipButton, new Vector2(x, y), buttonSize, true, false, false, Anchor.CentreLeft, ignoreInputs: ignoreInputs)) Select(project, Index + 1);
				x += buttonSize.x + 1;

				if (Index >= 0)
				{
					ChipDiff.Change change = changes[Index];
					UI.DrawPanel(new Vector2(x, y), new Vector2(0.35f, BarHeight - Pad * 3), ColOf(change.Kind), Anchor.CentreLeft);
					UI.DrawText($"{Index + 1}/{changes.Count}  {change.Text}", theme.FontRegular, theme.FontSizeRegular, new Vector2(x + 0.8f, y), Anchor.TextCentreLeft, Color.white);
				}
			}

			Vector2 doneSize = new(UI.CalculateTextSize(DoneText, theme.ChipButton.fontSize, theme.ChipButton.font).x + 1.5f, BarHeight - Pad * 2);
			if (UI.Button(DoneText, theme.MenuButtonTheme, new Vector2(bar.Right - Pad, y), doneSize, true, false, false, Anchor.CentreRight, ignoreInputs: ignoreInputs)) Stop();
		}

		public static Color ColOf(ChangeKind kind) => kind switch
		{
			ChangeKind.Added => AddedCol,
			ChangeKind.Removed => RemovedCol,
			ChangeKind.Moved => MovedCol,
			ChangeKind.Rewired => RewiredCol,
			_ => RenamedCol
		};

		// ---- The marks on the chip ----

		public static void DrawMarkers(Project project)
		{
			LastDrawn.Clear();
			if (!IsShowing(project)) return;
			DevChipInstance chip = project.ViewedChip;

			for (int i = 0; i < changes.Count; i++)
			{
				ChipDiff.Change change = changes[i];
				bool selected = i == Index;
				float pulse = selected ? 1.6f + Mathf.Sin((Time.time - selectTime) * 8) * 0.4f : 1;
				Color col = ColOf(change.Kind);
				if (DrawChange(chip, change, col, pulse)) LastDrawn[change.Kind] = LastDrawn.GetValueOrDefault(change.Kind) + 1;
			}
		}

		static bool DrawChange(DevChipInstance chip, ChipDiff.Change change, Color col, float pulse)
		{
			float thickness = 0.08f * pulse;

			switch (change.Kind)
			{
				case ChangeKind.Added:
				{
					if (!TryGetBounds(chip, change, out Bounds2D bounds)) return false;
					Seb.Vis.Draw.QuadOutline(bounds.Centre, bounds.Size + Vector2.one * 0.2f, thickness, col);
					return true;
				}
				case ChangeKind.Removed:
				{
					Vector2 size = change.IsPin ? new Vector2(2.2f, 1.2f) : SizeOfPart(change.OldName);
					Seb.Vis.Draw.QuadOutline(change.OldPos, size, thickness, col);
					Seb.Vis.Draw.Line(change.OldPos - size / 2, change.OldPos + size / 2, thickness * 0.6f, new Color(col.r, col.g, col.b, 0.5f));
					Seb.Vis.Draw.Text(ActiveUITheme.FontBold, Seb.Vis.Text.Rendering.StyledChar.RemoveStyles(change.OldName ?? ""), 0.4f, change.OldPos + Vector2.up * (size.y / 2 + 0.35f), Anchor.TextCentre, col);
					return true;
				}
				case ChangeKind.Moved:
				{
					if (!TryGetBounds(chip, change, out Bounds2D bounds)) return false;
					Seb.Vis.Draw.QuadOutline(change.OldPos, bounds.Size, thickness * 0.5f, new Color(col.r, col.g, col.b, 0.35f));
					DrawArrow(change.OldPos, bounds.Centre, thickness, col);
					return true;
				}
				case ChangeKind.Rewired:
				{
					if (change.NewWire is { } newWire && TryFindWire(chip, newWire, out WireInstance wire))
					{
						for (int p = 0; p < wire.WirePointCount - 1; p++) Seb.Vis.Draw.Line(wire.GetWirePoint(p), wire.GetWirePoint(p + 1), 0.15f * pulse, col);
						return true;
					}

					if (change.NewWire == null && change.OldWire is { Points: { Length: > 1 } } oldWire)
					{
						for (int p = 0; p < oldWire.Points.Length - 1; p++) DrawDashedLine(oldWire.Points[p], oldWire.Points[p + 1], 0.12f * pulse, RemovedCol);
						return true;
					}

					return false;
				}
				default:
				{
					if (!TryGetBounds(chip, change, out Bounds2D bounds)) return false;
					Seb.Vis.Draw.QuadOutline(bounds.Centre, bounds.Size + Vector2.one * 0.2f, thickness, col);
					string was = "was " + Seb.Vis.Text.Rendering.StyledChar.RemoveStyles(change.OldName ?? "");
					Seb.Vis.Draw.Text(ActiveUITheme.FontBold, was, 0.36f, new Vector2(bounds.Centre.x, bounds.Top + 0.4f), Anchor.TextCentre, col);
					return true;
				}
			}
		}

		static bool TryGetBounds(DevChipInstance chip, ChipDiff.Change change, out Bounds2D bounds)
		{
			foreach (IMoveable element in chip.Elements)
			{
				if (element.ID != change.ElementID) continue;
				if (change.IsPin != element is DevPinInstance) continue;
				bounds = element.BoundingBox;
				return true;
			}

			bounds = default;
			return false;
		}

		static bool TryFindWire(DevChipInstance chip, WireDescription description, out WireInstance found)
		{
			foreach (WireInstance wire in chip.Wires)
			{
				if (PinAddress.Equals(wire.SourcePin.Address, description.SourcePinAddress) && PinAddress.Equals(wire.TargetPin.Address, description.TargetPinAddress))
				{
					found = wire;
					return true;
				}
			}

			found = null;
			return false;
		}

		static Vector2 SizeOfPart(string name)
		{
			ChipLibrary library = Project.ActiveProject?.chipLibrary;
			if (name != null && library != null && library.TryGetChipDescription(name, out ChipDescription description)) return description.Size + Vector2.one * ChipOutlineWidth;
			return Vector2.one * 2;
		}

		static void DrawArrow(Vector2 from, Vector2 to, float thickness, Color col)
		{
			Vector2 dir = to - from;
			if (dir.sqrMagnitude < 0.0001f) return;
			dir /= dir.magnitude;
			Vector2 side = new(-dir.y, dir.x);
			Seb.Vis.Draw.Line(from, to, thickness, col);
			Seb.Vis.Draw.Line(to, to - dir * 0.5f + side * 0.3f, thickness, col);
			Seb.Vis.Draw.Line(to, to - dir * 0.5f - side * 0.3f, thickness, col);
			Seb.Vis.Draw.Point(from, thickness * 1.6f, col);
		}

		static void DrawDashedLine(Vector2 a, Vector2 b, float thickness, Color col)
		{
			const float dash = 0.3f;
			float length = (b - a).magnitude;
			for (float t = 0; t < length; t += dash * 2) Seb.Vis.Draw.Line(Vector2.Lerp(a, b, t / length), Vector2.Lerp(a, b, Mathf.Min(1, (t + dash) / length)), thickness, col);
		}
	}
}
