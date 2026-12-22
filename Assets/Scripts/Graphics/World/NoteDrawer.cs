using System;
using System.Collections.Generic;
using DLS.Description;
using DLS.Game;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using DLS.Simulation;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// Draws the player's notes, which go underneath everything else
	public static class NoteDrawer
	{
		static readonly List<NoteInstance> notes = new();

		public static Color GetColour(NoteColour colour) => colour switch
		{
			NoteColour.Red => new Color(0.95f, 0.36f, 0.34f),
			NoteColour.Orange => new Color(0.98f, 0.6f, 0.25f),
			NoteColour.Yellow => new Color(0.96f, 0.83f, 0.3f),
			NoteColour.Green => new Color(0.4f, 0.8f, 0.42f),
			NoteColour.Blue => new Color(0.36f, 0.66f, 0.98f),
			NoteColour.Purple => new Color(0.68f, 0.5f, 0.98f),
			NoteColour.Pink => new Color(0.98f, 0.5f, 0.78f),
			_ => new Color(0.78f, 0.78f, 0.78f)
		};

		// How close to an edge does the mouse have to be for resizing?
		public static float MaxEdgeDistance => Mathf.Max(0.05f, InputHelper.WorldCam.orthographicSize * 2 / Screen.height * 5);

		public static void DrawNotes(ChipInteractionController controller)
		{
			notes.Clear();

			foreach (IMoveable element in controller.ActiveDevChip.Elements)
			{
				if (element is NoteInstance note) notes.Add(note);
			}

			if (controller.IsPlacingElements)
			{
				foreach (IMoveable element in controller.SelectedElements)
				{
					if (element is NoteInstance note) notes.Add(note);
				}
			}

			if (notes.Count == 0) return;

			// Largest areas first, since others may be inside of them
			notes.Sort((a, b) => a.IsArea != b.IsArea ? b.IsArea.CompareTo(a.IsArea) : GetArea(b).CompareTo(GetArea(a)));

			foreach (NoteInstance note in notes) DrawNote(note, controller);
			static float GetArea(NoteInstance note) => note.BoundingBox.Size.x * note.BoundingBox.Size.y;
		}

		static void DrawNote(NoteInstance note, ChipInteractionController controller)
		{
			if (note.IsProbe)
			{
				DrawProbe(note, controller);
				return;
			}

			Bounds2D box = note.BoundingBox;
			Color colour = GetColour(note.Colour);
			float pixel = InputHelper.WorldCam.orthographicSize * 2 / Screen.height;

			bool isMouseOver = controller.CanInteractWithPin && !controller.IsPlacingOrMovingElementOrCreatingWire && note.CanGrabAt(InputHelper.MousePosWorld, MaxEdgeDistance);
			if (isMouseOver) InteractionState.NotifyElementUnderMouse(note);

			bool isHighlighted = note.IsSelected || (isMouseOver && controller.HasControl);
			float edgeThickness = Mathf.Max(0.02f, pixel * (isHighlighted ? 2 : 1));

			Draw.Quad(box.Centre, box.Size, WithAlpha(colour, note.IsArea ? 0.09f : 0.14f));
			if (note.IsArea) Draw.Quad(note.TitleBounds.Centre, note.TitleBounds.Size, WithAlpha(colour, isHighlighted ? 0.34f : 0.22f));
			if (note.IsArea || isHighlighted) DrawOutline(box, edgeThickness, WithAlpha(colour, isHighlighted ? 1 : 0.5f));

			// Text can't be read anymore when it's just a few pixels high
			const float minVisibleHeight = 4;
			if (note.FontSize < pixel * minVisibleHeight || note.DisplayText.Length == 0) return;
			Color textCol = Color.Lerp(colour, Color.white, 0.55f);

			if (!note.IsArea)
			{
				Draw.Text(FontBold, note.DisplayText, note.FontSize, note.TextPosition, Anchor.TopLeft, textCol);
				return;
			}

			// Title is shrunk if the area is too narrow for it
			float maxWidth = box.Size.x - (note.TextPosition.x - box.Left) * 2;
			float width = Draw.CalculateTextBoundsSize(note.DisplayText, note.FontSize, FontBold).x;
			float fontSize = width > maxWidth ? note.FontSize * maxWidth / width : note.FontSize;
			Draw.Text(FontBold, note.DisplayText, fontSize, note.TextPosition, Anchor.TextCentreLeft, textCol);
		}

		static readonly Color probeCol = new(1, 0.8f, 0.2f);

		// Tag with the value of a wire, and a thin line to the nearest spot on that wire
		static void DrawProbe(NoteInstance note, ChipInteractionController controller)
		{
			Bounds2D box = note.BoundingBox;
			float pixel = InputHelper.WorldCam.orthographicSize * 2 / Screen.height;
			bool isMouseOver = controller.CanInteractWithPin && !controller.IsPlacingOrMovingElementOrCreatingWire && box.PointInBounds(InputHelper.MousePosWorld);
			if (isMouseOver) InteractionState.NotifyElementUnderMouse(note);
			bool isHighlighted = note.IsSelected || (isMouseOver && controller.HasControl);

			PinInstance source = FindPin(controller.ActiveDevChip, note.Probe.Source);
			if (source != null) Draw.Line(box.Centre, NearestPointOfSignal(controller.ActiveDevChip, source, box.Centre), Mathf.Max(0.02f, pixel * 1.5f), WithAlpha(probeCol, 0.6f));

			Draw.Quad(box.Centre, box.Size, new Color(0.06f, 0.06f, 0.06f, 0.95f));
			DrawOutline(box, Mathf.Max(0.02f, pixel * (isHighlighted ? 2 : 1)), WithAlpha(probeCol, isHighlighted ? 1 : 0.7f));
			string text = source == null ? "-" : FormatProbeValue(source.State, note.Probe);
			Draw.Text(FontBold, text, note.FontSize, box.Centre, Anchor.TextCentre, probeCol);
		}

		public static string FormatProbeValue(ulong state, ProbeDescription probe)
		{
			int bits = Mathf.Max(1, probe.Bits);
			uint mask = PinState.GetBitMask(bits);
			if ((PinState.GetTristateFlags(state) & mask) != 0) return "?";
			uint value = PinState.GetBitStates(state) & mask;

			return probe.Format switch
			{
				ProbeFormat.Binary => Convert.ToString(value, 2).PadLeft(bits, '0'),
				ProbeFormat.Hex => value.ToString("X" + Mathf.CeilToInt(bits / 4f)),
				_ => value.ToString()
			};
		}

		static PinInstance FindPin(DevChipInstance chip, PinAddress address)
		{
			foreach (IMoveable element in chip.Elements)
			{
				if (element is DevPinInstance devPin && devPin.Pin.Address.PinOwnerID == address.PinOwnerID && devPin.Pin.Address.PinID == address.PinID) return devPin.Pin;
				if (element is SubChipInstance subChip && subChip.ID == address.PinOwnerID)
				{
					foreach (PinInstance pin in subChip.AllPins)
					{
						if (pin.Address.PinID == address.PinID) return pin;
					}
				}
			}

			return null;
		}

		static Vector2 NearestPointOfSignal(DevChipInstance chip, PinInstance source, Vector2 point)
		{
			Vector2 best = source.GetWorldPos();
			float bestDst = (best - point).sqrMagnitude;

			foreach (WireInstance wire in chip.Wires)
			{
				if (wire.SourcePin != source) continue;
				for (int i = 0; i < wire.WirePointCount - 1; i++)
				{
					Vector2 a = wire.GetWirePoint(i), b = wire.GetWirePoint(i + 1);
					Vector2 p = (Vector2)Maths.ClosestPointOnLineSegment(point, a, b);
					float dst = (p - point).sqrMagnitude;
					if (dst < bestDst) (best, bestDst) = (p, dst);
				}
			}

			return best;
		}

		static void DrawOutline(Bounds2D box, float thickness, Color col)
		{
			Draw.Quad(new Vector2(box.Centre.x, box.Top - thickness / 2), new Vector2(box.Size.x, thickness), col);
			Draw.Quad(new Vector2(box.Centre.x, box.Bottom + thickness / 2), new Vector2(box.Size.x, thickness), col);
			Draw.Quad(new Vector2(box.Left + thickness / 2, box.Centre.y), new Vector2(thickness, box.Size.y - thickness * 2), col);
			Draw.Quad(new Vector2(box.Right - thickness / 2, box.Centre.y), new Vector2(thickness, box.Size.y - thickness * 2), col);
		}

		static Color WithAlpha(Color col, float alpha) => new(col.r, col.g, col.b, alpha);
	}
}
