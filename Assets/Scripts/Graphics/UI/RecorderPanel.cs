using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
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
	// Signal recorder at the bottom of the editing area: the recorded signals drawn over time, like a logic analyzer
	public static class RecorderPanel
	{
		public const string Title = "SIGNAL RECORDER";
		public const string CloseText = "CLOSE";
		public const string GoBackText = "GO BACK TO HERE";
		public const float DefaultHeight = 12;
		public const float MinHeight = 6;
		public const float MaxHeight = 30;

		const float HeaderHeight = 2.2f;
		const float NameWidth = 11;
		const float Pad = 0.3f;
		const float MaxRowHeight = 1.7f;
		const float LineWidth = 0.09f;
		const float EdgeGrab = 0.5f;
		const float MinStepsPerUnit = 0.05f;

		static readonly UIHandle ID_Rename = new("Recorder_Rename");
		static readonly Color backgroundCol = ColHelper.MakeCol(0.11f);
		static readonly Color rowCol = ColHelper.MakeCol(0.14f);
		static readonly Color highCol = new(0.95f, 0.3f, 0.3f);
		static readonly Color lowCol = new(0.55f, 0.15f, 0.15f);
		static readonly Color unknownCol = new(0.15f, 0.8f, 0.8f);
		static readonly Color notDrivenCol = ColHelper.MakeCol(0.45f);
		static readonly Color wideCol = new(0.95f, 0.75f, 0.25f);
		static readonly Color tickCol = new(1, 1, 1, 0.08f);
		static readonly Color cursorCol = new(1, 1, 1, 0.75f);
		static readonly Color valueCol = new(1, 0.8f, 0.2f);

		// ---- State ----
		public static float Height = DefaultHeight;
		public static float StepsPerUnit = 3; // zoom: how many steps of the simulation fit in one UI unit
		public static int StepsAgoAtRight; // 0 = shows what's happening right now
		public static int CursorStepsAgo = -1; // moment that's been clicked on (-1 if none), counted from the newest sample when it was clicked
		static long cursorSampleNumber = -1;
		public static Bounds2D PanelBounds { get; private set; }
		public static Bounds2D WaveBounds { get; private set; }
		static int renamingRow = -1;
		static bool isResizing;
		static bool isPressing, isDragging;
		static Vector2 pressPos;
		static int pressStepsAgo;
		static int lastNameClickRow = -1;
		static float lastNameClickTime;

		public static bool IsOpen => SimWatch.Rows.Count > 0 || Simulator.StopConditions.Count > 0;
		public static bool IsTyping => renamingRow != -1 && UI.GetInputFieldState(ID_Rename).focused;
		public static float GetHeight() => !IsOpen ? 0 : SimWatch.Rows.Count == 0 ? HeaderHeight + Pad : Mathf.Clamp(Height, MinHeight, MaxHeight); // (just the header if there are only conditions for stopping)
		public static void GoLive() => StepsAgoAtRight = 0;

		public static void AddRow(Project project, PinInstance pin, string name)
		{
			if (SimWatch.Rows.Count >= SimWatch.MaxRows)
			{
				Toast.Show($"The signal recorder has room for {SimWatch.MaxRows} signals. Remove one first.");
				return;
			}

			SimWatch.Add(SimPinPath.For(project, pin), (int)pin.bitCount, string.IsNullOrWhiteSpace(name) ? "?" : name);
		}

		public static void Close()
		{
			if (Project.ActiveProject?.ActiveTab != null) StopConditions.Clear(Project.ActiveProject);
			else Simulator.StopConditions.Clear();
			SimWatch.Clear();
			CursorStepsAgo = -1;
			cursorSampleNumber = -1;
			renamingRow = -1;
			StepsAgoAtRight = 0;
		}

		public static void Draw(Project project, Bounds2D editArea, bool inOtherMenu)
		{
			if (!IsOpen) return;

			UIThemeDLS theme = ActiveUITheme;
			float height = GetHeight();
			PanelBounds = new Bounds2D(new Vector2(editArea.Left, 0), new Vector2(UI.Width, height));
			UI.DrawPanel(PanelBounds, backgroundCol);
			bool ignoreInputs = inOtherMenu || ContextMenu.HasFocus();

			// ---- Header ----
			Vector2 headerLeft = new(PanelBounds.Left + Pad, height - HeaderHeight / 2);
			UI.DrawText(Title, theme.FontBold, theme.FontSizeRegular, headerLeft, Anchor.TextCentreLeft, ColHelper.MakeCol(0.6f));
			float helpWidth = HelpButton.Draw(new Vector2(PanelBounds.Right - Pad - 4.5f - Pad, height - Pad), "recorder", HeaderHeight - Pad * 2, theme.ChipButton, ignoreInputs);
			if (UI.Button(CloseText, theme.ChipButton, new Vector2(PanelBounds.Right - Pad, height - Pad), new Vector2(4.5f, HeaderHeight - Pad * 2), true, false, false, Anchor.TopRight, ignoreInputs: ignoreInputs))
			{
				Close();
				return;
			}

			DrawRewind(project, new Vector2(headerLeft.x + UI.CalculateTextSize(Title, theme.FontSizeRegular, theme.FontBold).x + 1.5f, headerLeft.y), ignoreInputs);
			DrawStopConditions(project, new Vector2(PanelBounds.Right - Pad - 5 - (helpWidth > 0 ? helpWidth + Pad : 0), height - HeaderHeight / 2), ignoreInputs);
			HandleResizing(ignoreInputs);

			// ---- Rows ----
			IReadOnlyList<SimWatch.Row> rows = SimWatch.Rows;
			float top = height - HeaderHeight;
			float rowHeight = Mathf.Min(MaxRowHeight, (top - Pad) / Mathf.Max(1, rows.Count));
			WaveBounds = new Bounds2D(new Vector2(PanelBounds.Left + NameWidth, Pad), new Vector2(PanelBounds.Right - Pad, top));
			ClampView();
			HandleWaveInput(ignoreInputs);
			DrawTicks(top - rowHeight * rows.Count);

			for (int i = 0; i < rows.Count; i++)
			{
				Bounds2D rowBounds = new(new Vector2(PanelBounds.Left, top - rowHeight * (i + 1)), new Vector2(PanelBounds.Right, top - rowHeight * i));
				if (i % 2 == 0) UI.DrawPanel(rowBounds, rowCol);
				DrawName(project, rows[i], i, rowBounds, ignoreInputs);
				Bounds2D wave = new(new Vector2(WaveBounds.Left, rowBounds.Bottom + rowHeight * 0.15f), new Vector2(WaveBounds.Right, rowBounds.Top - rowHeight * 0.15f));
				if (rows[i].BitCount == 1) DrawBit(i, wave);
				else DrawWide(i, rows[i].BitCount, wave);
			}

			DrawCursor(top - rowHeight * rows.Count);
		}

		// ---- Time ----

		static int VisibleSteps => Mathf.Max(1, Mathf.CeilToInt(WaveBounds.Width * StepsPerUnit));

		static float XOfStepsAgo(float stepsAgo) => WaveBounds.Right - (stepsAgo - StepsAgoAtRight) / StepsPerUnit;
		static float StepsAgoAtX(float x) => StepsAgoAtRight + (WaveBounds.Right - x) * StepsPerUnit;

		static void ClampView()
		{
			float maxStepsPerUnit = Mathf.Max(MinStepsPerUnit, SimWatch.HistoryLength / Mathf.Max(1, WaveBounds.Width));
			StepsPerUnit = Mathf.Clamp(StepsPerUnit, MinStepsPerUnit, maxStepsPerUnit);
			StepsAgoAtRight = Mathf.Clamp(StepsAgoAtRight, 0, Mathf.Max(0, SimWatch.StoredCount - VisibleSteps));
		}

		static void HandleWaveInput(bool ignoreInputs)
		{
			Vector2 mouse = UI.ScreenToUISpace(InputHelper.MousePos);
			bool overWave = WaveBounds.PointInBounds(mouse) && !ignoreInputs;

			// Scroll to zoom (around the point under the mouse)
			if (overWave && InputHelper.MouseScrollDelta.y != 0)
			{
				float stepsAtMouse = StepsAgoAtX(mouse.x);
				StepsPerUnit *= Mathf.Pow(1.25f, -Mathf.Sign(InputHelper.MouseScrollDelta.y));
				ClampView();
				StepsAgoAtRight = Mathf.Max(0, Mathf.RoundToInt(stepsAtMouse - (WaveBounds.Right - mouse.x) * StepsPerUnit));
				ClampView();
			}

			// Drag to move back and forth in time, click to choose a moment
			if (overWave && InputHelper.IsMouseDownThisFrame(MouseButton.Left))
			{
				isPressing = true;
				isDragging = false;
				pressPos = mouse;
				pressStepsAgo = StepsAgoAtRight;
			}

			if (!isPressing) return;

			if (!isDragging && (mouse - pressPos).magnitude > 0.3f) isDragging = true;
			if (isDragging)
			{
				StepsAgoAtRight = Mathf.RoundToInt(pressStepsAgo + (mouse.x - pressPos.x) * StepsPerUnit);
				ClampView();
			}

			if (!InputHelper.IsMouseHeld(MouseButton.Left))
			{
				if (!isDragging)
				{
					CursorStepsAgo = Mathf.RoundToInt(StepsAgoAtX(mouse.x));
					cursorSampleNumber = SimWatch.SampleCount - 1 - CursorStepsAgo;
				}

				isPressing = false;
				isDragging = false;
			}
		}

		static void HandleResizing(bool ignoreInputs)
		{
			Bounds2D grab = new(new Vector2(PanelBounds.Left, PanelBounds.Top - EdgeGrab / 2), new Vector2(PanelBounds.Right, PanelBounds.Top + EdgeGrab / 2));
			if (!ignoreInputs && UI.MouseInsideBounds(grab) && InputHelper.IsMouseDownThisFrame(MouseButton.Left)) isResizing = true;
			if (!isResizing) return;

			Height = Mathf.Clamp(UI.ScreenToUISpace(InputHelper.MousePos).y, MinHeight, MaxHeight);
			if (!InputHelper.IsMouseHeld(MouseButton.Left)) isResizing = false;
		}

		// ---- Drawing ----

		static void DrawName(Project project, SimWatch.Row row, int index, Bounds2D rowBounds, bool ignoreInputs)
		{
			UIThemeDLS theme = ActiveUITheme;
			Bounds2D nameBounds = new(rowBounds.Min, new Vector2(rowBounds.Left + NameWidth - Pad, rowBounds.Top));
			Vector2 textPos = new(nameBounds.Left + Pad, nameBounds.Centre.y);

			if (renamingRow == index)
			{
				InputFieldTheme fieldTheme = theme.ChipNameInputField;
				fieldTheme.font = theme.FontRegular;
				fieldTheme.fontSize = theme.FontSizeRegular;
				InputFieldState field = UI.InputField(ID_Rename, fieldTheme, nameBounds.TopLeft, nameBounds.Size, row.Name, Anchor.TopLeft, 0.5f, null, true);
				if (InputHelper.IsKeyDownThisFrame(KeyCode.Return) || InputHelper.IsKeyDownThisFrame(KeyCode.KeypadEnter))
				{
					if (!string.IsNullOrWhiteSpace(field.text)) row.Name = field.text.Trim();
					renamingRow = -1;
				}
				else if (InputHelper.IsKeyDownThisFrame(KeyCode.Escape)) renamingRow = -1;

				return;
			}

			UI.DrawText(row.Name, theme.FontRegular, theme.FontSizeRegular, textPos, Anchor.TextCentreLeft, Color.white);

			// Value at the moment that's been clicked on
			int cursor = CursorAgoNow;
			if (cursor >= 0 && cursor < SimWatch.StoredCount)
			{
				string value = "= " + FormatValue(SimWatch.GetSample(index, cursor), row.BitCount);
				UI.DrawText(value, theme.FontRegular, theme.FontSizeRegular, new Vector2(nameBounds.Right - Pad, textPos.y), Anchor.TextCentreRight, valueCol);
			}

			bool mouseOver = UI.MouseInsideBounds(nameBounds) && !ignoreInputs;
			if (!mouseOver) return;

			if (InputHelper.IsMouseDownThisFrame(MouseButton.Right)) ContextMenu.OpenRecorderRowMenu(index, row.Name);
			else if (InputHelper.IsMouseDownThisFrame(MouseButton.Left))
			{
				// Double-click to rename
				if (lastNameClickRow == index && Time.time - lastNameClickTime < 0.4f)
				{
					renamingRow = index;
					UI.GetInputFieldState(ID_Rename).SetText(row.Name);
				}

				lastNameClickRow = index;
				lastNameClickTime = Time.time;
			}
		}

		// The cursor stays at the same sample while new ones come in
		// With REWIND on: go back to the moment that's been clicked on (as long as it's still kept), or else say how much is kept
		static void DrawRewind(Project project, Vector2 centreLeft, bool ignoreInputs)
		{
			if (!SimHistory.Enabled) return;
			UIThemeDLS theme = ActiveUITheme;
			int ago = CursorAgoNow;

			if (ago > 0 && ago <= SimHistory.StepsKept)
			{
				Vector2 size = new(UI.CalculateTextSize(GoBackText, theme.ChipButton.fontSize, theme.ChipButton.font).x + 1.5f, HeaderHeight - Pad * 2);
				if (UI.Button(GoBackText, theme.ChipButton, centreLeft, size, true, false, false, Anchor.CentreLeft, ignoreInputs: ignoreInputs)) SpeedBarUI.StepBack(project, ago);
			}
			else
			{
				string text = $"REWIND: {SimHistory.StepsKept.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} steps kept";
				UI.DrawText(text, theme.FontRegular, theme.FontSizeRegular * 0.8f, centreLeft, Anchor.TextCentreLeft, ColHelper.MakeCol(0.45f));
			}
		}

		static int CursorAgoNow => cursorSampleNumber < 0 ? -1 : (int)(SimWatch.SampleCount - 1 - cursorSampleNumber);

		static void DrawBit(int row, Bounds2D area)
		{
			// One column every few pixels: a line at the top (on), at the bottom (off), or in the middle (unknown or not driven), and a vertical line where it changes
			float columnWidth = 0.15f;
			int columns = Mathf.CeilToInt(area.Width / columnWidth);
			int previousLevel = -2;

			for (int c = 0; c < columns; c++)
			{
				float x1 = area.Right - c * columnWidth, x0 = Mathf.Max(area.Left, x1 - columnWidth);
				int newest = Mathf.FloorToInt(StepsAgoAtX(x1)), oldest = Mathf.FloorToInt(StepsAgoAtX(x0));
				if (newest >= SimWatch.StoredCount) break;
				oldest = Mathf.Min(oldest, SimWatch.StoredCount - 1);

				int level = -2; // -1 = changes within this column
				for (int s = newest; s <= oldest && level != -1; s++)
				{
					int l = LevelOf(SimWatch.GetSample(row, s));
					level = level == -2 ? l : level == l ? l : -1;
				}

				if (level == -2) continue;
				if (level == -1 || (previousLevel >= 0 && previousLevel != level)) UI.DrawPanel(new Bounds2D(new Vector2(x1 - LineWidth / 2, area.Bottom), new Vector2(x1 + LineWidth / 2, area.Top)), highCol);
				if (level >= 0)
				{
					float y = level == 1 ? area.Top : level == 0 ? area.Bottom : area.Centre.y;
					Color col = level == 1 ? highCol : level == 0 ? lowCol : level == 2 ? unknownCol : notDrivenCol;
					UI.DrawPanel(new Bounds2D(new Vector2(x0, y - LineWidth / 2), new Vector2(x1, y + LineWidth / 2)), col);
				}

				previousLevel = level;
			}
		}

		// 0 = off, 1 = on, 2 = unknown, 3 = not driven
		static int LevelOf(ulong state)
		{
			int signal = PinState.GetBitTristatedValue(state, 0);
			return signal == PinState.LogicLow ? 0 : signal == PinState.LogicHigh ? 1 : signal == PinState.LogicUnknown ? 2 : 3;
		}

		static void DrawWide(int row, int bits, Bounds2D area)
		{
			UIThemeDLS theme = ActiveUITheme;
			int newest = StepsAgoAtRight, oldest = Mathf.Min(SimWatch.StoredCount - 1, StepsAgoAtRight + VisibleSteps);
			int runStart = newest;
			ulong runValue = SimWatch.GetSample(row, newest);

			for (int s = newest + 1; s <= oldest + 1; s++)
			{
				bool end = s > oldest;
				ulong value = end ? 0 : SimWatch.GetSample(row, s);
				if (!end && value == runValue) continue;

				// Box from the newer end of the run (runStart) to the older one (s - 1)
				float xNew = Mathf.Min(area.Right, XOfStepsAgo(runStart)), xOld = Mathf.Max(area.Left, XOfStepsAgo(s));
				if (xNew > xOld)
				{
					Bounds2D box = new(new Vector2(xOld, area.Bottom), new Vector2(xNew, area.Top));
					bool known = (PinState.GetTristateFlags(runValue) & PinState.GetBitMask(bits)) == 0;
					Color col = known ? wideCol : unknownCol;
					UI.DrawPanel(new Bounds2D(box.Min, new Vector2(box.Right, box.Bottom + LineWidth)), col);
					UI.DrawPanel(new Bounds2D(new Vector2(box.Left, box.Top - LineWidth), box.Max), col);
					UI.DrawPanel(new Bounds2D(new Vector2(box.Left, box.Bottom), new Vector2(box.Left + LineWidth, box.Top)), col);

					string text = FormatValue(runValue, bits);
					if (UI.CalculateTextSize(text, theme.FontSizeRegular * 0.8f, theme.FontRegular).x < box.Width - 0.4f)
					{
						UI.DrawText(text, theme.FontRegular, theme.FontSizeRegular * 0.8f, box.Centre, Anchor.TextCentre, Color.white);
					}
				}

				runStart = s;
				runValue = value;
			}
		}

		static void DrawTicks(float bottom)
		{
			int stepsPerTick = Simulator.stepsPerClockTransition * 2;
			if (stepsPerTick <= 0 || stepsPerTick / StepsPerUnit < 0.4f) return;

			int newest = StepsAgoAtRight, oldest = Mathf.Min(SimWatch.StoredCount - 1, StepsAgoAtRight + VisibleSteps);
			for (int s = newest; s <= oldest; s++)
			{
				int frame = SimWatch.GetFrame(s);
				if (frame < 0 || frame % stepsPerTick != 0) continue;
				float x = XOfStepsAgo(s);
				UI.DrawPanel(new Bounds2D(new Vector2(x - 0.03f, bottom), new Vector2(x + 0.03f, WaveBounds.Top)), tickCol);
			}
		}

		static void DrawCursor(float bottom)
		{
			int cursor = CursorAgoNow;
			if (cursor < 0) return;
			float x = XOfStepsAgo(cursor);
			if (x < WaveBounds.Left || x > WaveBounds.Right) return;
			UI.DrawPanel(new Bounds2D(new Vector2(x - 0.04f, bottom), new Vector2(x + 0.04f, WaveBounds.Top)), cursorCol);
		}

		public static string FormatValue(ulong state, int bits)
		{
			uint mask = PinState.GetBitMask(bits);
			uint flags = PinState.GetTristateFlags(state) & mask;
			if (flags == mask) return PinState.GetDisconnectedBits(state, bits) == mask ? "-" : "?";
			if (flags != 0) return "?";
			uint value = PinState.GetBitStates(state) & mask;
			return bits == 1 ? value.ToString() : value.ToString("X" + Mathf.CeilToInt(bits / 4f));
		}

		// The conditions for stopping, as buttons in the header: a click switches one on or off, a right-click has more
		static void DrawStopConditions(Project project, Vector2 rightCentre, bool ignoreInputs)
		{
			IReadOnlyList<StopCondition> conditions = Simulator.StopConditions.All;
			if (conditions.Count == 0) return;

			UIThemeDLS theme = ActiveUITheme;
			Vector2 pos = rightCentre;
			for (int i = conditions.Count - 1; i >= 0; i--)
			{
				StopCondition c = conditions[i];
				ButtonTheme buttonTheme = c.Enabled ? theme.MenuButtonTheme : theme.ChipButton;
				if (UI.Button(c.Describe(), buttonTheme, pos, new Vector2(0, HeaderHeight - Pad * 2), true, true, false, Anchor.CentreRight, ignoreInputs: ignoreInputs)) c.Enabled = !c.Enabled;
				else if (!ignoreInputs && UI.MouseInsideBounds(UI.PrevBounds) && InputHelper.IsMouseDownThisFrame(MouseButton.Right)) ContextMenu.OpenStopConditionMenu(c);
				pos = UI.PrevBounds.CentreLeft + Vector2.left * Pad;
			}

			UI.DrawText("STOP WHEN:", theme.FontRegular, theme.FontSizeRegular, pos, Anchor.TextCentreRight, ColHelper.MakeCol(0.6f));
		}

		// When the simulation has stopped by itself: show where that happened. Running it again forgets about it.
		static bool hasShownStop;

		public static void UpdateStops(Project project)
		{
			if (Simulator.StopReason == null)
			{
				hasShownStop = false;
				return;
			}

			if (project.simPaused && !hasShownStop)
			{
				hasShownStop = true;
				Toast.Show("Stopped: " + Simulator.StopReason);
				FlyToStop(project);
			}
			else if (!project.simPaused && hasShownStop)
			{
				Simulator.ClearStop();
				hasShownStop = false;
			}
		}

		static void FlyToStop(Project project)
		{
			SimPinPath path = Simulator.StopPath;
			if (path == null || !project.ActiveTab.Chips.Skip(1).Select(c => c.PartID).SequenceEqual(path.SubChipIDs)) return; // (only if it's in the chip that's being shown)

			foreach (IMoveable element in project.ViewedChip.Elements)
			{
				PinInstance[] pins = element is SubChipInstance s ? s.AllPins : element is DevPinInstance d ? new[] { d.Pin } : Array.Empty<PinInstance>();
				foreach (PinInstance pin in pins)
				{
					if (pin.Address.PinOwnerID != path.Address.PinOwnerID || pin.Address.PinID != path.Address.PinID) continue;
					CameraController.FlyTo(Bounds2D.CreateFromCentreAndSize(pin.GetWorldPos(), Vector2.one * 2));
					return;
				}
			}
		}

		public static void RenameRow(int index)
		{
			renamingRow = index;
			if (index >= 0 && index < SimWatch.Rows.Count) UI.GetInputFieldState(ID_Rename).SetText(SimWatch.Rows[index].Name);
		}

		public static void Reset()
		{
			Close();
			Height = DefaultHeight;
			isResizing = false;
			isPressing = false;
		}
	}
}
