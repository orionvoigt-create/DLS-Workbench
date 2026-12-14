using System;
using DLS.Description;
using DLS.Game;
using DLS.SaveSystem;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;
using ChipTypeHelper = DLS.Description.ChipTypeHelper;

namespace DLS.Graphics
{
	// Diagram of a chip with all of its pins labelled, for displaying in menus
	public class PinoutDiagram
	{
		const float MaxScale = 10; // UI units per world unit

		static readonly Color HighlightedPinCol = new(0.85f, 0.85f, 0.85f);
		static readonly Color SelectedPinCol = new(1, 0.8f, 0.2f);

		public readonly int[] PinNumbers;
		readonly SubChipInstance chip;
		readonly Bounds2D contentBounds; // in world units, relative to the centre of the chip
		readonly bool hasOutsideLabels;

		public PinoutDiagram(ChipDescription chipDescription)
		{
			// Always display pin names and numbers, regardless of how the chip looks when it's placed.
			// The exception is chips with displays, since these would cover up the names. If such a chip doesn't have names printed on it already, draw them on the outside instead.
			ChipDescription desc = Saver.CloneChipDescription(chipDescription);
			if (!desc.HasDisplay()) desc.PinLabels = PinLabelMode.OnChipNumbered;

			// Input pin of bus is only used behind the scenes, so don't include it in the diagram
			if (ChipTypeHelper.IsBusOriginType(desc.ChipType))
			{
				desc.InputPins = Array.Empty<PinDescription>();
				desc.ChipType = ChipType.Custom;
			}

			desc.Size = Vector2.Max(desc.Size, PinLayoutHelper.CalculateMinChipSize(desc));

			chip = new SubChipInstance(desc, new SubChipDescription(desc.Name, 0, string.Empty, Vector2.zero, null));
			hasOutsideLabels = !chip.HasPrintedPinNames;
			contentBounds = CalculateContentBounds();
			PinNumbers = PinLayoutHelper.CalculatePinNumbers(PinLayoutHelper.CalculateLayout(desc));
		}

		public PinInstance[] Pins => chip.AllPins;

		// Draw diagram as large as possible inside the given area.
		// Returns the index of the pin under the mouse (-1 if none)
		public int DrawInArea(Bounds2D area, int highlightedPinIndex, int selectedPinIndex)
		{
			// Set up a drawing layer that maps from world units to the given area of the screen
			float scaleUI = Mathf.Min(MaxScale, Mathf.Min(area.Width / contentBounds.Width, area.Height / contentBounds.Height));
			Bounds2D area_ss = UI.UIToScreenSpace(area);
			float scale = scaleUI * area_ss.Width / area.Width;
			Vector2 offset = area_ss.Centre - contentBounds.Centre * scale;

			int pinUnderMouseIndex = GetPinIndexAtPoint((InputHelper.MousePos - offset) / scale);
			if (pinUnderMouseIndex != -1) highlightedPinIndex = pinUnderMouseIndex;

			IInteractable elementUnderMouse = InteractionState.ElementUnderMouse;
			Draw.StartLayer(offset, scale, true);

			using (Draw.BeginMaskScope(contentBounds.Min, contentBounds.Max))
			{
				DevSceneDrawer.DrawSubChip(chip);

				if (highlightedPinIndex != -1) CustomizationSceneDrawer.DrawPinOutline(chip.AllPins[highlightedPinIndex], HighlightedPinCol);
				if (selectedPinIndex != -1) CustomizationSceneDrawer.DrawPinOutline(chip.AllPins[selectedPinIndex], SelectedPinCol);

				if (hasOutsideLabels)
				{
					foreach (PinInstance pin in chip.AllPins) DevSceneDrawer.DrawPinLabel(pin);
				}
			}

			DevSceneDrawer.DrawSubchipDisplays(chip);

			InteractionState.NotifyElementUnderMouse(elementUnderMouse); // this chip is not part of the world, so shouldn't have any effect on what's considered to be under the mouse there
			UI.StartNewLayer();
			return pinUnderMouseIndex;
		}

		int GetPinIndexAtPoint(Vector2 point)
		{
			for (int i = 0; i < chip.AllPins.Length; i++)
			{
				PinInstance pin = chip.AllPins[i];
				Vector2 size = new(PinRadius * 2.5f, SubChipInstance.PinHeightFromBitCount(pin.bitCount));
				if (!pin.IsOnVerticalEdge) size = new Vector2(size.y, size.x);

				if (Maths.PointInBox2D(point, pin.GetWorldPos(), size)) return i;
			}

			return -1;
		}

		Bounds2D CalculateContentBounds()
		{
			Bounds2D bounds = chip.SelectionBoundingBox;
			if (!hasOutsideLabels) return bounds;

			foreach (PinInstance pin in chip.AllPins)
			{
				if (string.IsNullOrWhiteSpace(pin.Name)) continue;

				float labelLength = Draw.CalculateTextBoundsSize(pin.Name, FontSizePinLabel, FontBold).x + LabelBackgroundPadding.x + PinRadius + 0.1f;
				Vector2 labelEnd = pin.GetWorldPos() + pin.ForwardDir * labelLength;
				Vector2 halfThickness = Vector2.one * FontSizePinLabel;
				bounds = Bounds2D.Grow(bounds, new Bounds2D(labelEnd - halfThickness, labelEnd + halfThickness));
			}

			return bounds;
		}
	}
}
