using System.Runtime.CompilerServices;
using DLS.Description;
using DLS.Game;
using DLS.Simulation;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// Drawing (and clicking) of the parts added in 1.9.0: SWITCHES, DIAL, NUMBER PAD, LED BAR, DICE and TEXT SCREEN.
	// Each is drawn as a display, so that it also shows on the chips it's placed in. It can only be clicked where it's placed itself.
	public static class PanelParts
	{
		const float G = GridSize;
		public const float ScreenCellWidth = 0.1f;
		public const float ScreenCellHeight = 0.18f;
		public static float ScreenAspect => TextScreen.Rows * ScreenCellHeight / (TextScreen.Columns * ScreenCellWidth);

		static readonly string[] padKeys = { "789", "456", "123", "C0" };
		static readonly Color faceCol = new(0.07f, 0.07f, 0.07f);
		static readonly Color keyCol = new(0.32f, 0.32f, 0.32f);
		static readonly Color keyHoverCol = new(0.45f, 0.45f, 0.45f);
		static readonly Color screenTextCol = new(0.35f, 1f, 0.45f);

		// True while the mouse is over a DIAL (scrolling then turns it, instead of zooming)
		public static bool DialUnderMouse { get; private set; }
		static bool dialUnderMouseThisFrame;

		// The DIAL that's being turned by dragging
		static DisplayInstance dialBeingDragged;
		static Vector2 dialDragStartMouse;
		static uint dialDragStartValue;
		const float DialPixelsPerStep = 3;

		class Layout
		{
			public Vector2 Centre;
			public float Scale;
			public Vector2? TurnCentre;
			public bool WasInteractive; // (a click only counts if the part could already be clicked in the frame before: not the click that placed it)
		}

		static readonly ConditionalWeakTable<DisplayInstance, Layout> layouts = new();

		public static bool IsPanelPart(ChipType type) => type is ChipType.Switches or ChipType.Dial or ChipType.NumberPad or ChipType.LedBar or ChipType.Dice or ChipType.TextScreen;

		public static Vector2 FaceSize(ChipType type) => type switch
		{
			ChipType.Switches => new Vector2(G * 16, G * 5),
			ChipType.Dial => new Vector2(G * 7, G * 7),
			ChipType.NumberPad => new Vector2(G * 8, G * 12),
			_ => Vector2.one
		};

		// Height of the display, as a fraction of its width
		public static float Aspect(ChipType type) => type switch
		{
			ChipType.Switches or ChipType.Dial or ChipType.NumberPad => FaceSize(type).y / FaceSize(type).x,
			ChipType.LedBar => 1 / 8f,
			ChipType.TextScreen => ScreenAspect,
			_ => 1
		};

		// SWITCHES and LED BAR turn along with their chip; the others stay upright, so that they can still be read
		static bool TurnsWithChip(ChipType type) => type is ChipType.Switches or ChipType.LedBar;

		// Called before the displays of the viewed chip are drawn
		public static void BeginFrame()
		{
			DialUnderMouse = dialUnderMouseThisFrame;
			dialUnderMouseThisFrame = false;
			if (dialBeingDragged != null && !InputHelper.IsMouseHeld(MouseButton.Left)) dialBeingDragged = null;
		}

		public static Bounds2D Draw(DisplayInstance display, Vector2 centre, float scale, SubChipInstance rootChip, SimChip sim, Vector2? turnCentre)
		{
			ChipType type = display.DisplayType;
			Layout layout = layouts.GetValue(display, _ => new Layout()); // (not GetOrCreateValue: that makes it by reflection, and the build leaves out constructors that are only used that way)
			layout.Centre = centre;
			layout.Scale = scale;
			layout.TurnCentre = TurnsWithChip(type) ? turnCentre : null;

			bool interactive = sim != null && rootChip.ChipType == type && CanInteract();
			bool canClick = interactive && layout.WasInteractive;
			layout.WasInteractive = interactive;

			return type switch
			{
				ChipType.Switches => DrawSwitches(layout, display, rootChip, sim, interactive, canClick),
				ChipType.Dial => DrawDial(layout, display, rootChip, sim, interactive, canClick),
				ChipType.NumberPad => DrawNumberPad(layout, rootChip, sim, interactive, canClick),
				ChipType.LedBar => DrawLedBar(layout, sim),
				ChipType.Dice => DrawDice(layout, sim),
				_ => DrawTextScreen(layout, sim)
			};
		}

		static bool CanInteract()
		{
			ChipInteractionController controller = Project.ActiveProject.controller;
			return !InteractionState.MouseIsOverUI && !UIDrawer.InInputBlockingMenu() && !controller.IsPlacingOrMovingElementOrCreatingWire && !controller.IsCreatingSelectionBox;
		}

		static uint Value(SimChip sim) => sim == null || sim.InternalState.Length == 0 ? 0 : sim.InternalState[0] & 255;

		// The setting is kept with the part (and so saved with the chip), except while just looking inside of a chip
		static void SetValue(SubChipInstance part, SimChip sim, uint value)
		{
			value &= 255;
			sim.InternalState[0] = value;
			if (Project.ActiveProject.CanEditViewedChip && part.InternalData is { Length: > 0 }) part.InternalData[0] = value;
			Simulator.NotifyDataChanged();
		}

		// ---- Positions (also used by the tests) ----
		static Vector2 Turn(Layout l, Vector2 p)
		{
			if (l.TurnCentre == null) return p;
			Vector2 o = p - l.TurnCentre.Value;
			return l.TurnCentre.Value + new Vector2(-o.y, o.x);
		}

		static Vector2 TurnSize(Layout l, Vector2 s) => l.TurnCentre == null ? s : new Vector2(s.y, s.x);

		static Layout LayoutOf(SubChipInstance part) => part.Displays.Count > 0 && layouts.TryGetValue(part.Displays[0], out Layout l) ? l : new Layout { Centre = part.Position, Scale = FaceSize(part.ChipType).x };

		static Vector2 SwitchLocal(Layout l, int bit) => l.Centre + new Vector2((3.5f - bit) / 8 * l.Scale, 0);
		public static Vector2 SwitchPos(SubChipInstance part, int bit) { Layout l = LayoutOf(part); return Turn(l, SwitchLocal(l, bit)); }

		public static Vector2 DialPos(SubChipInstance part) => LayoutOf(part).Centre;

		static float PadUnit(Layout l) => l.Scale / 8;

		static Vector2 PadKeyLocal(Layout l, int row, int col)
		{
			float u = PadUnit(l);
			return l.Centre + new Vector2((col - 1) * 2.3f * u, (2.15f - row * 2.3f) * u);
		}

		public static Vector2 PadKeyPos(SubChipInstance part, char key)
		{
			Layout l = LayoutOf(part);
			for (int row = 0; row < padKeys.Length; row++)
			{
				int col = padKeys[row].IndexOf(key);
				if (col >= 0) return PadKeyLocal(l, row, col);
			}

			return l.Centre;
		}

		static bool MouseIn(Vector2 centre, Vector2 size)
		{
			Vector2 m = InputHelper.MousePosWorld;
			return Mathf.Abs(m.x - centre.x) <= size.x / 2 && Mathf.Abs(m.y - centre.y) <= size.y / 2;
		}

		static Bounds2D FaceBounds(Layout l, ChipType type) => Bounds2D.CreateFromCentreAndSize(l.Centre, TurnSize(l, new Vector2(l.Scale, l.Scale * Aspect(type))));

		// ---- SWITCHES ----
		static Bounds2D DrawSwitches(Layout l, DisplayInstance display, SubChipInstance part, SimChip sim, bool interactive, bool canClick)
		{
			Bounds2D bounds = FaceBounds(l, ChipType.Switches);
			Seb.Vis.Draw.Quad(bounds.Centre, bounds.Size, faceCol);
			uint value = Value(sim);
			float cell = l.Scale / 8;
			float faceHeight = l.Scale * Aspect(ChipType.Switches);
			Color onCol = GetStateColour(true, 0);

			for (int bit = 0; bit < 8; bit++)
			{
				Vector2 local = SwitchLocal(l, bit);
				Vector2 pos = Turn(l, local);
				bool on = ((value >> bit) & 1) != 0;
				bool hover = interactive && MouseIn(pos, TurnSize(l, new Vector2(cell, faceHeight)));

				Seb.Vis.Draw.Quad(pos, TurnSize(l, new Vector2(cell * 0.5f, faceHeight * 0.74f)), Color.black);
				Vector2 knob = Turn(l, local + new Vector2(0, (on ? 1 : -1) * faceHeight * 0.18f));
				Color knobCol = on ? onCol : hover ? keyHoverCol : keyCol;
				if (on && hover) knobCol = Color.Lerp(onCol, Color.white, 0.25f);
				Seb.Vis.Draw.Quad(knob, TurnSize(l, new Vector2(cell * 0.62f, faceHeight * 0.34f)), knobCol);

				if (hover)
				{
					InteractionState.NotifyUnspecifiedElementUnderMouse();
					if (canClick && InputHelper.IsMouseDownThisFrame(MouseButton.Left)) SetValue(part, sim, value ^ (1u << bit));
				}
			}

			return bounds;
		}

		// ---- DIAL ----
		static Bounds2D DrawDial(Layout l, DisplayInstance display, SubChipInstance part, SimChip sim, bool interactive, bool canClick)
		{
			Bounds2D bounds = FaceBounds(l, ChipType.Dial);
			Seb.Vis.Draw.Quad(bounds.Centre, bounds.Size, faceCol);
			float u = l.Scale / 7;
			uint value = Value(sim);

			bool dragging = dialBeingDragged == display && sim != null;
			bool hover = interactive && (InputHelper.MousePosWorld - l.Centre).magnitude <= u * 3.2f;

			if (hover || dragging)
			{
				if (hover) dialUnderMouseThisFrame = true;
				InteractionState.NotifyUnspecifiedElementUnderMouse();

				if (hover && canClick && InputHelper.IsMouseDownThisFrame(MouseButton.Left))
				{
					dialBeingDragged = display;
					dialDragStartMouse = InputHelper.MousePos;
					dialDragStartValue = value;
				}
				else if (dragging && InputHelper.IsMouseHeld(MouseButton.Left))
				{
					Vector2 delta = InputHelper.MousePos - dialDragStartMouse;
					int target = Mathf.Clamp((int)dialDragStartValue + Mathf.RoundToInt((delta.x + delta.y) / DialPixelsPerStep), 0, 255);
					if (target != value) SetValue(part, sim, (uint)target);
				}

				float scroll = InputHelper.MouseScrollDelta.y;
				if (hover && scroll != 0 && !dragging)
				{
					int target = Mathf.Clamp((int)value + (scroll > 0 ? 1 : -1) * (InputHelper.ShiftIsHeld ? 16 : 1), 0, 255);
					if (target != value) SetValue(part, sim, (uint)target);
				}

				value = Value(sim);
			}

			// Ring of ticks, the knob and its pointer
			for (int i = 0; i <= 16; i++)
			{
				Vector2 dir = AngleDir(i / 16f);
				Seb.Vis.Draw.Line(l.Centre + dir * u * 2.9f, l.Centre + dir * u * (i % 4 == 0 ? 3.35f : 3.15f), u * 0.12f, ColHelper.MakeCol(0.5f));
			}

			Seb.Vis.Draw.Point(l.Centre, u * 2.6f, hover || dragging ? keyHoverCol : keyCol);
			Vector2 pointer = AngleDir(value / 255f);
			Seb.Vis.Draw.Line(l.Centre + pointer * u * 1.5f, l.Centre + pointer * u * 2.4f, u * 0.3f, GetStateColour(true, 0));
			Seb.Vis.Draw.Text(FontBold, value.ToString(), u * 1.3f, l.Centre, Anchor.TextCentre, Color.white);
			return bounds;

			// 0 points to the lower left, 255 to the lower right (turning clockwise)
			static Vector2 AngleDir(float t)
			{
				float angle = (225 - 270 * t) * Mathf.Deg2Rad;
				return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
			}
		}

		// ---- NUMBER PAD ----
		static Bounds2D DrawNumberPad(Layout l, SubChipInstance part, SimChip sim, bool interactive, bool canClick)
		{
			Bounds2D bounds = FaceBounds(l, ChipType.NumberPad);
			Seb.Vis.Draw.Quad(bounds.Centre, bounds.Size, faceCol);
			float u = PadUnit(l);
			uint value = Value(sim);

			// Readout
			Vector2 readout = l.Centre + new Vector2(0, 4.6f * u);
			Seb.Vis.Draw.Quad(readout, new Vector2(7 * u, 2 * u), Color.black);
			Seb.Vis.Draw.Text(FontBold, value.ToString(), u * 1.5f, readout + new Vector2(3.1f * u, 0), Anchor.TextCentreRight, screenTextCol);

			for (int row = 0; row < padKeys.Length; row++)
			{
				for (int col = 0; col < padKeys[row].Length; col++)
				{
					char key = padKeys[row][col];
					Vector2 pos = PadKeyLocal(l, row, col);
					Vector2 size = Vector2.one * (2 * u);
					bool hover = interactive && MouseIn(pos, size);
					bool pressed = hover && InputHelper.IsMouseHeld(MouseButton.Left);
					Seb.Vis.Draw.Quad(pos, size, pressed ? ColHelper.MakeCol(0.6f) : hover ? keyHoverCol : keyCol);
					Seb.Vis.Draw.Text(FontBold, key.ToString(), u * 1.3f, pos, Anchor.TextCentre, Color.white);

					if (hover)
					{
						InteractionState.NotifyUnspecifiedElementUnderMouse();
						if (canClick && InputHelper.IsMouseDownThisFrame(MouseButton.Left)) SetValue(part, sim, PressKey(value, key));
					}
				}
			}

			return bounds;
		}

		// A digit is added on the right, unless that would go past 255 (then the number starts again with that digit). C clears it.
		public static uint PressKey(uint value, char key)
		{
			if (key == 'C') return 0;
			uint digit = (uint)(key - '0');
			uint next = value * 10 + digit;
			return next > 255 ? digit : next;
		}

		// ---- LED BAR ----
		static Bounds2D DrawLedBar(Layout l, SimChip sim)
		{
			Bounds2D bounds = FaceBounds(l, ChipType.LedBar);
			Seb.Vis.Draw.Quad(bounds.Centre, bounds.Size, Color.black);
			float cell = l.Scale / 8;
			uint colIndex = sim != null && sim.InternalState.Length > 0 ? sim.InternalState[0] : 0;
			ulong state = sim != null ? sim.InputPins[0].State : 0;

			for (int bit = 0; bit < 8; bit++)
			{
				bool on = sim != null && PinState.GetBitTristatedValue(state, bit) == PinState.LogicHigh;
				Color col = sim == null ? Color.black : GetStateColour(on, colIndex);
				Vector2 pos = Turn(l, l.Centre + new Vector2((3.5f - bit) * cell, 0));
				Seb.Vis.Draw.Quad(pos, Vector2.one * (cell * 0.86f), col);
			}

			return bounds;
		}

		// ---- DICE ----
		static Bounds2D DrawDice(Layout l, SimChip sim)
		{
			Bounds2D bounds = FaceBounds(l, ChipType.Dice);
			Seb.Vis.Draw.Quad(bounds.Centre, bounds.Size, new Color(0.92f, 0.92f, 0.88f));
			float s = l.Scale;
			// Four pips in the corners, and the number in the middle
			for (int i = 0; i < 4; i++)
			{
				Vector2 corner = new((i % 2 == 0 ? -1 : 1) * s * 0.33f, (i < 2 ? -1 : 1) * s * 0.33f);
				Seb.Vis.Draw.Point(l.Centre + corner, s * 0.06f, new Color(0.15f, 0.15f, 0.15f));
			}

			string text = sim == null ? "" : Value(sim).ToString();
			Seb.Vis.Draw.Text(FontBold, text, s * 0.3f, l.Centre, Anchor.TextCentre, new Color(0.6f, 0.08f, 0.08f));
			return bounds;
		}

		// ---- TEXT SCREEN ----
		static float charWidthAtSize1;

		static Bounds2D DrawTextScreen(Layout l, SimChip sim)
		{
			Bounds2D bounds = FaceBounds(l, ChipType.TextScreen);
			Seb.Vis.Draw.Quad(bounds.Centre, bounds.Size, Color.black);
			if (sim == null || sim.InternalState.Length < TextScreen.StateLength) return bounds;

			if (charWidthAtSize1 == 0)
			{
				charWidthAtSize1 = Seb.Vis.Draw.CalculateTextBoundsSize("MMMMMMMMMM", 1, FontRegular).x / 10;
				if (charWidthAtSize1 <= 0) charWidthAtSize1 = 0.6f;
			}

			float cellW = l.Scale / TextScreen.Columns;
			float cellH = l.Scale * ScreenAspect / TextScreen.Rows;
			float fontSize = cellW / charWidthAtSize1;
			Vector2 topLeft = l.Centre + new Vector2(-l.Scale / 2, l.Scale * ScreenAspect / 2);
			uint[] cells = sim.InternalState;
			char[] line = new char[TextScreen.Columns];

			for (int row = 0; row < TextScreen.Rows; row++)
			{
				int length = 0;
				for (int col = 0; col < TextScreen.Columns; col++)
				{
					uint c = cells[row * TextScreen.Columns + col];
					line[col] = c is >= 32 and <= 126 ? (char)c : ' ';
					if (line[col] != ' ') length = col + 1;
				}

				if (length > 0)
				{
					Vector2 pos = topLeft + new Vector2(0, -(row + 0.5f) * cellH);
					Seb.Vis.Draw.Text(FontRegular, new string(line, 0, length), fontSize, pos, Anchor.TextCentreLeft, screenTextCol);
				}
			}

			// Underline where the next letter goes
			int cursor = Mathf.Clamp((int)cells[TextScreen.CursorIndex], 0, TextScreen.NumCells - 1);
			Vector2 cursorPos = topLeft + new Vector2((cursor % TextScreen.Columns + 0.5f) * cellW, -(cursor / TextScreen.Columns + 0.88f) * cellH);
			Seb.Vis.Draw.Quad(cursorPos, new Vector2(cellW * 0.85f, cellH * 0.08f), screenTextCol);
			return bounds;
		}
	}
}
