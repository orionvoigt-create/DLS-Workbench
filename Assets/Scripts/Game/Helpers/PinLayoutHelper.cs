using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Graphics;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Game
{
	// Calculates where pins sit around the edges of a chip.
	//
	// A chip uses the 'classic' layout (inputs evenly spaced on the left edge, outputs on the right) until the player moves one of its pins.
	// From then on, each pin stores which edge it's on, along with its position on that edge. The position (slot) is a grid cell index relative
	// to the centre of the edge, so that pins stay put when the chip is resized. It increases downwards on left/right edges, and rightwards on top/bottom edges.
	//
	// Pins are indexed here with inputs first, followed by outputs (same as SubChipInstance.AllPins)
	public static class PinLayoutHelper
	{
		public const string DefaultInputPinName = "IN";
		public const string DefaultTwoWayPinName = "I/O";
		public const string DefaultOutputPinName = "OUT";
		public const string DefaultUnsetPinName = "PIN"; // (see PinDescription.IsUnset)

		// Ordered counterclockwise from top left, since this is how the pins of real chips are numbered
		static readonly PinSide[] AllSides = { PinSide.Left, PinSide.Bottom, PinSide.Right, PinSide.Top };

		public static bool HasCustomLayout(ChipDescription desc) => desc.InputPins.Any(p => p.Side != PinSide.Auto) || desc.OutputPins.Any(p => p.Side != PinSide.Auto);

		public static bool IsVerticalEdge(PinSide side) => side is PinSide.Left or PinSide.Right;

		public static Vector2 GetOutwardDir(PinSide side) => side switch
		{
			PinSide.Left => Vector2.left,
			PinSide.Right => Vector2.right,
			PinSide.Top => Vector2.up,
			PinSide.Bottom => Vector2.down,
			_ => throw new Exception("Pin has not been assigned a side")
		};

		// Length of chip edge (in grid cells) that a pin takes up
		public static int PinCellCount(PinBitCount bitCount) => bitCount switch
		{
			PinBitCount.Bit1 => 2,
			<= PinBitCount.Bit4 => 3,
			_ => 4
		};

		// ---- Layout ----

		public static PinPlacement[] CalculateLayout(ChipDescription desc)
		{
			PinPlacement[] placements = new PinPlacement[PinCount(desc)];

			if (HasCustomLayout(desc))
			{
				LabelInsets insets = CalculateLabelInsets(desc);

				foreach (PinSide side in AllSides)
				{
					foreach (EdgePin pin in GetPinsOnEdge(desc, side, GetEdgeRange(desc.Size, side, insets)))
					{
						placements[pin.Index] = new PinPlacement(side, CellToOffset(desc.Size, side, pin.Centre));
					}
				}
			}
			else
			{
				CalculateClassicLayout(desc, PinSide.Left, placements);
				CalculateClassicLayout(desc, PinSide.Right, placements);
			}

			return placements;
		}

		static void CalculateClassicLayout(ChipDescription desc, PinSide side, PinPlacement[] placements)
		{
			int[] pins = GetClassicPins(desc, side);
			float chipHeight = desc.Size.y;

			// If only one pin, it should be placed in the centre
			if (pins.Length == 1)
			{
				placements[pins[0]] = new PinPlacement(side, 0);
				return;
			}

			(float minHeight, float[] pinGridY) = SubChipInstance.CalculateDefaultPinLayout(pins.Select(i => GetPin(desc, i).BitCount).ToArray());

			// Evenly distribute any remaining space between the pins
			float spaceRemaining = Mathf.Max(0, chipHeight - minHeight);

			for (int i = 0; i < pins.Length; i++)
			{
				float spacing = spaceRemaining / (pins.Length - 1) * i;
				placements[pins[i]] = new PinPlacement(side, chipHeight / 2 + pinGridY[i] * GridSize - spacing);
			}
		}

		// Get indices of all pins on the given side (from top to bottom) when using the classic layout
		static int[] GetClassicPins(ChipDescription desc, PinSide side)
		{
			IEnumerable<int> pins = Enumerable.Range(0, PinCount(desc)).Where(i => GetSide(desc, i) == side);

			// Both lists of pins are in order already, but pins that have been flipped belong somewhere in between the ones on the other side
			if (desc.InputPins.Any(p => p.IsFlipped) || desc.OutputPins.Any(p => p.IsFlipped)) pins = pins.OrderByDescending(i => GetPin(desc, i).Position.y);

			return pins.ToArray();
		}

		// Pin numbers run counterclockwise from the top left (starting at 1), like on a real chip
		public static int[] CalculatePinNumbers(PinPlacement[] placements)
		{
			int[] numbers = new int[placements.Length];

			IEnumerable<int> order = Enumerable.Range(0, placements.Length)
				.OrderBy(i => Array.IndexOf(AllSides, placements[i].Side))
				.ThenBy(i => placements[i].Side is PinSide.Left or PinSide.Top ? -placements[i].EdgeOffset : placements[i].EdgeOffset);

			int number = 1;
			foreach (int i in order) numbers[i] = number++;
			return numbers;
		}

		// ---- Editing ----

		// Move pin to whichever spot around the chip's edge is closest to the given position (relative to centre of chip).
		// Other pins are pushed out of the way, and the chip is enlarged if there isn't enough space.
		public static void MovePin(ChipDescription desc, int pinIndex, Vector2 localPos, PinSide currentSide)
		{
			AssignExplicitSlots(desc);

			PinDescription pin = GetPin(desc, pinIndex);
			pin.Side = GetClosestEdge(desc.Size, localPos, currentSide);
			SetPin(desc, pinIndex, pin);
			desc.Size = Vector2.Max(desc.Size, CalculateMinChipSize(desc));

			(int min, int max) range = GetEdgeRange(desc.Size, pin.Side, CalculateLabelInsets(desc));
			int numCells = PinCellCount(pin.BitCount);
			float targetCell = PosToCell(desc.Size, pin.Side, localPos);

			List<EdgePin> pins = GetPinsOnEdge(desc, pin.Side, range, pinIndex);
			int insertIndex = pins.Count(p => p.Centre < targetCell);
			int slot = Mathf.Clamp(Mathf.RoundToInt(targetCell - numCells / 2f), range.min, range.max - numCells);
			pins.Insert(insertIndex, new EdgePin(pinIndex, numCells, slot));

			ResolveOverlaps(pins, range, insertIndex);
			SaveSlots(desc, pins);
		}

		// Move pin to the spot that currently has the given number. The pin which was there takes its place (so all other pins keep their numbers).
		public static void ChangePinNumber(ChipDescription desc, int pinIndex, int newNumber)
		{
			int otherPinIndex = Array.IndexOf(CalculatePinNumbers(CalculateLayout(desc)), newNumber);
			if (otherPinIndex == -1 || otherPinIndex == pinIndex) return;

			AssignExplicitSlots(desc);

			PinDescription pin = GetPin(desc, pinIndex);
			PinDescription otherPin = GetPin(desc, otherPinIndex);
			(pin.Side, otherPin.Side) = (otherPin.Side, pin.Side);
			(pin.SideSlot, otherPin.SideSlot) = (otherPin.SideSlot, pin.SideSlot);
			SetPin(desc, pinIndex, pin);
			SetPin(desc, otherPinIndex, otherPin);

			// The pins may not be the same size, or have the same length of name
			desc.Size = Vector2.Max(desc.Size, CalculateMinChipSize(desc));
			ResolveAllOverlaps(desc);
		}

		// Return to the classic layout (inputs on left, outputs on right)
		public static void ResetLayout(ChipDescription desc)
		{
			for (int i = 0; i < PinCount(desc); i++)
			{
				PinDescription pin = GetPin(desc, i);
				pin.Side = PinSide.Auto;
				pin.SideSlot = 0;
				SetPin(desc, i, pin);
			}

			desc.Size = Vector2.Max(desc.Size, CalculateMinChipSize(desc));
		}

		// Put each pin on the given side (in the order of the given positions, from top to bottom or from left to right), and make the chip as small as possible
		public static void ArrangePins(ChipDescription desc, Func<PinDescription, (PinSide side, float position)> getPlace)
		{
			(PinSide side, float position)[] places = Enumerable.Range(0, PinCount(desc)).Select(i => getPlace(GetPin(desc, i))).ToArray();

			foreach (PinSide side in AllSides)
			{
				int[] indices = Enumerable.Range(0, places.Length).Where(i => places[i].side == side).OrderBy(i => places[i].position).ToArray();
				int slot = -indices.Sum(i => PinCellCount(GetPin(desc, i).BitCount)) / 2;

				foreach (int i in indices)
				{
					PinDescription pin = GetPin(desc, i);
					pin.Side = side;
					pin.SideSlot = slot;
					SetPin(desc, i, pin);
					slot += PinCellCount(pin.BitCount);
				}
			}

			desc.Size = CalculateMinChipSize(desc);
			ResolveAllOverlaps(desc);
		}

		// Assign a side and slot to all pins, based on where they're currently being displayed
		static void AssignExplicitSlots(ChipDescription desc)
		{
			PinPlacement[] placements = CalculateLayout(desc);

			for (int i = 0; i < placements.Length; i++)
			{
				PinDescription pin = GetPin(desc, i);
				float centreCell = OffsetToCell(desc.Size, placements[i].Side, placements[i].EdgeOffset);
				pin.Side = placements[i].Side;
				pin.SideSlot = Mathf.RoundToInt(centreCell - PinCellCount(pin.BitCount) / 2f);
				SetPin(desc, i, pin);
			}

			// Pins in the classic layout aren't necessarily aligned to the grid, so the rounding may have introduced some overlaps
			ResolveAllOverlaps(desc);
		}

		static void ResolveAllOverlaps(ChipDescription desc)
		{
			LabelInsets insets = CalculateLabelInsets(desc);
			foreach (PinSide side in AllSides)
			{
				SaveSlots(desc, GetPinsOnEdge(desc, side, GetEdgeRange(desc.Size, side, insets)));
			}
		}

		static PinSide GetClosestEdge(Vector2 chipSize, Vector2 localPos, PinSide currentSide)
		{
			// Favour current side a little so that pin doesn't flicker back and forth between two sides at the corners
			const float currentSideBias = GridSize * 0.25f;

			PinSide sideX = localPos.x < 0 ? PinSide.Left : PinSide.Right;
			PinSide sideY = localPos.y < 0 ? PinSide.Bottom : PinSide.Top;

			// How far outside the chip the position is on each axis (negative if inside)
			float outsideX = Mathf.Abs(localPos.x) - chipSize.x / 2 + (sideX == currentSide ? currentSideBias : 0);
			float outsideY = Mathf.Abs(localPos.y) - chipSize.y / 2 + (sideY == currentSide ? currentSideBias : 0);
			return outsideX > outsideY ? sideX : sideY;
		}

		// ---- Size ----

		// Names are only printed on the chip once at least one of its pins has been named. Otherwise, they'd just take up space to say 'IN' and 'OUT'.
		// (except for built-in chips). There's no space for them on the symbol of a gate.
		public static bool ShouldPrintPinNames(ChipDescription desc) => desc.Shape == ChipShape.Box && desc.PinLabels switch
		{
			PinLabelMode.OnChipNumbered => true,
			PinLabelMode.OnChip => desc.ChipType != ChipType.Custom || desc.InputPins.Any(p => IsNamed(p, GetDefaultName(true, p.IsTwoWay))) || desc.OutputPins.Any(p => IsNamed(p, DefaultOutputPinName)),
			_ => false
		};

		public static bool IsDefaultName(string name) => string.IsNullOrWhiteSpace(name) || name is DefaultInputPinName or DefaultOutputPinName or DefaultTwoWayPinName or DefaultUnsetPinName;

		public static string GetDefaultName(bool isInput, bool isTwoWay) => isTwoWay ? DefaultTwoWayPinName : isInput ? DefaultInputPinName : DefaultOutputPinName;

		static bool IsNamed(PinDescription pin, string defaultName) => !string.IsNullOrWhiteSpace(pin.Name) && pin.Name != defaultName && pin.Name != DefaultUnsetPinName;

		// Amount of space taken up inside the chip by the pin labels along each edge
		public static LabelInsets CalculateLabelInsets(ChipDescription desc)
		{
			LabelInsets insets = new();
			if (!ShouldPrintPinNames(desc)) return insets;

			bool hasNumbers = desc.PinLabels == PinLabelMode.OnChipNumbered;
			if (hasNumbers) insets.NumberColumn = DevSceneDrawer.CalculatePinNumberWidth(PinCount(desc).ToString()) + OnChipPinLabelPadding;

			for (int i = 0; i < PinCount(desc); i++)
			{
				string name = GetPin(desc, i).Name;
				bool hasName = !string.IsNullOrWhiteSpace(name);
				if (!hasName && !hasNumbers) continue;

				insets = AddLabel(insets, GetSide(desc, i), name);
			}

			return insets;
		}

		// Make sure that there's enough space for the label of a pin on the given side
		public static LabelInsets AddLabel(LabelInsets insets, PinSide side, string name)
		{
			float labelSize = insets.NumberColumn + OnChipPinLabelPadding;
			if (!string.IsNullOrWhiteSpace(name)) labelSize += DevSceneDrawer.CalculateOnChipPinLabelWidth(name) + OnChipPinLabelPadding;

			switch (side)
			{
				case PinSide.Left:
					insets.Left = Mathf.Max(insets.Left, labelSize);
					break;
				case PinSide.Right:
					insets.Right = Mathf.Max(insets.Right, labelSize);
					break;
				case PinSide.Top:
					insets.Top = Mathf.Max(insets.Top, labelSize);
					break;
				case PinSide.Bottom:
					insets.Bottom = Mathf.Max(insets.Bottom, labelSize);
					break;
			}

			return insets;
		}

		// Is the space that's left by the labels of the pins large enough for the name of the chip?
		public static bool HasSpaceForName(ChipDescription desc, LabelInsets insets)
		{
			const float padding = 0.04f;
			Vector2 nameSize = Vector2.zero;
			if (desc.NameLocation != NameDisplayLocation.Hidden) nameSize = DevSceneDrawer.CalculateChipNameBounds(SubChipInstance.CreateMultiLineName(desc.Name));
			return desc.Size.x - insets.Left - insets.Right >= nameSize.x + padding && desc.Size.y - insets.Top - insets.Bottom >= nameSize.y + padding;
		}

		public static Vector2 CalculateMinChipSize(ChipDescription desc)
		{
			if (desc.Shape != ChipShape.Box) return CalculateMinSymbolSize(desc);

			if (!ShouldPrintPinNames(desc) && !HasCustomLayout(desc))
			{
				return SubChipInstance.CalculateMinChipSize(GetDescriptions(PinSide.Left), GetDescriptions(PinSide.Right), desc.Name);
				PinDescription[] GetDescriptions(PinSide side) => GetClassicPins(desc, side).Select(i => GetPin(desc, i)).ToArray();
			}

			LabelInsets insets = CalculateLabelInsets(desc);

			// Space for the name
			Vector2 nameSize = Vector2.one * (GridSize * 2);
			if (desc.NameLocation != NameDisplayLocation.Hidden)
			{
				string multiLineName = SubChipInstance.CreateMultiLineName(desc.Name);
				nameSize.x = DevSceneDrawer.CalculateChipNameBounds(multiLineName).x + GridSize;
				nameSize.y = GridSize * (multiLineName != desc.Name ? 4 : 3);
			}

			float width = Mathf.Max(nameSize.x + insets.Left + insets.Right, PinRadius * 4);
			float height = nameSize.y + insets.Top + insets.Bottom;

			// Space for the pins
			int numCellsVertical = Mathf.Max(CountCellsOnEdge(desc, PinSide.Left), CountCellsOnEdge(desc, PinSide.Right));
			int numCellsHorizontal = Mathf.Max(CountCellsOnEdge(desc, PinSide.Top), CountCellsOnEdge(desc, PinSide.Bottom));

			height = Mathf.Max(height, numCellsVertical * GridSize);
			if (numCellsHorizontal > 0)
			{
				width = Mathf.Max(width, (numCellsHorizontal + CornerCellCount(insets.Left) + CornerCellCount(insets.Right)) * GridSize);
			}

			return RoundUpToGrid(width, height);
		}

		// Round up such that pins will align with the grid
		static Vector2 RoundUpToGrid(float width, float height)
		{
			const float widthOffset = ChipOutlineWidth - 2 * SubChipPinInset;
			const float epsilon = 0.001f;
			width = Mathf.CeilToInt((width + widthOffset) / (GridSize * 2) - epsilon) * GridSize * 2 - widthOffset;
			height = Mathf.CeilToInt(height / GridSize - epsilon) * GridSize;

			return new Vector2(width, height);
		}

		static Vector2 CalculateMinSymbolSize(ChipDescription desc)
		{
			bool hasSinglePins = desc.InputPins.Length <= 1 && desc.OutputPins.Length <= 1;
			int numCells = Mathf.Max(hasSinglePins ? 3 : 4, Mathf.Max(CountCellsOnEdge(desc, PinSide.Left), CountCellsOnEdge(desc, PinSide.Right)));
			int numCellsHorizontal = Mathf.Max(CountCellsOnEdge(desc, PinSide.Top), CountCellsOnEdge(desc, PinSide.Bottom));

			float height = numCells * GridSize;
			float width = Mathf.Max(GateSymbol.CalculateWidth(desc.Shape, height), (numCellsHorizontal + 2) * GridSize);
			return RoundUpToGrid(width, height);
		}

		static int CountCellsOnEdge(ChipDescription desc, PinSide side)
		{
			int count = 0;
			for (int i = 0; i < PinCount(desc); i++)
			{
				if (GetSide(desc, i) == side) count += PinCellCount(GetPin(desc, i).BitCount);
			}

			return count;
		}

		// ---- Edge helpers ----

		// Number of cells at the end of the top/bottom edges to keep clear, so that pins (and their labels) don't overlap those on the left/right edges
		static int CornerCellCount(float labelInset) => Mathf.Max(1, Mathf.CeilToInt(labelInset / GridSize - 0.01f));

		// Range of grid cells that pins can be placed in on the given edge (max is exclusive)
		static (int min, int max) GetEdgeRange(Vector2 chipSize, PinSide side, LabelInsets insets)
		{
			if (IsVerticalEdge(side))
			{
				int numCells = VerticalCellCount(chipSize);
				return (-(numCells / 2), numCells - numCells / 2);
			}

			int halfNumCells = Mathf.FloorToInt((chipSize.x + ChipOutlineWidth) / (GridSize * 2) + 0.01f);
			return (-halfNumCells + CornerCellCount(insets.Left), halfNumCells - CornerCellCount(insets.Right));
		}

		static int VerticalCellCount(Vector2 chipSize) => Mathf.FloorToInt(chipSize.y / GridSize + 0.01f);

		// Convert between position along edge in grid cells, and offset from the centre of the edge in world units
		static float CellToOffset(Vector2 chipSize, PinSide side, float cell) => IsVerticalEdge(side) ? chipSize.y / 2 - (cell + VerticalCellCount(chipSize) / 2) * GridSize : cell * GridSize;

		static float OffsetToCell(Vector2 chipSize, PinSide side, float offset) => IsVerticalEdge(side) ? (chipSize.y / 2 - offset) / GridSize - VerticalCellCount(chipSize) / 2 : offset / GridSize;

		static float PosToCell(Vector2 chipSize, PinSide side, Vector2 localPos) => OffsetToCell(chipSize, side, IsVerticalEdge(side) ? localPos.y : localPos.x);

		// Get all pins on the given edge, ordered along the edge and with any overlaps resolved
		static List<EdgePin> GetPinsOnEdge(ChipDescription desc, PinSide side, (int min, int max) range, int ignorePinIndex = -1)
		{
			List<EdgePin> pins = new();
			List<EdgePin> unplacedPins = new();

			for (int i = 0; i < PinCount(desc); i++)
			{
				if (i == ignorePinIndex || GetSide(desc, i) != side) continue;

				PinDescription pin = GetPin(desc, i);
				EdgePin edgePin = new(i, PinCellCount(pin.BitCount), pin.SideSlot);
				(pin.Side == PinSide.Auto ? unplacedPins : pins).Add(edgePin);
			}

			pins = pins.OrderBy(p => p.Centre).ToList();
			ResolveOverlaps(pins, range);

			// Pins that were added to the chip after its layout was customized go in the first available gap
			foreach (EdgePin pin in unplacedPins)
			{
				InsertInFirstGap(pins, pin, range);
			}

			if (unplacedPins.Count > 0) ResolveOverlaps(pins, range);
			return pins;
		}

		static void InsertInFirstGap(List<EdgePin> pins, EdgePin pin, (int min, int max) range)
		{
			pin.Slot = range.min;

			for (int i = 0; i < pins.Count; i++)
			{
				if (pin.Slot + pin.NumCells <= pins[i].Slot)
				{
					pins.Insert(i, pin);
					return;
				}

				pin.Slot = pins[i].Slot + pins[i].NumCells;
			}

			pins.Add(pin);
		}

		// Push pins apart so that none are overlapping, and all are inside the given range (assuming they can fit).
		// The order of the pins is maintained, and if an anchor is specified then that pin will stay in place if possible.
		static void ResolveOverlaps(List<EdgePin> pins, (int min, int max) range, int anchorIndex = 0)
		{
			for (int i = anchorIndex - 1; i >= 0; i--)
			{
				pins[i].Slot = Mathf.Min(pins[i].Slot, pins[i + 1].Slot - pins[i].NumCells);
			}

			for (int i = 1; i < pins.Count; i++)
			{
				pins[i].Slot = Mathf.Max(pins[i].Slot, pins[i - 1].Slot + pins[i - 1].NumCells);
			}

			int max = range.max;
			for (int i = pins.Count - 1; i >= 0; i--)
			{
				pins[i].Slot = Mathf.Min(pins[i].Slot, max - pins[i].NumCells);
				max = pins[i].Slot;
			}

			int min = range.min;
			foreach (EdgePin pin in pins)
			{
				pin.Slot = Mathf.Max(pin.Slot, min);
				min = pin.Slot + pin.NumCells;
			}
		}

		static void SaveSlots(ChipDescription desc, List<EdgePin> edgePins)
		{
			foreach (EdgePin edgePin in edgePins)
			{
				PinDescription pin = GetPin(desc, edgePin.Index);
				pin.SideSlot = edgePin.Slot;
				SetPin(desc, edgePin.Index, pin);
			}
		}

		// ---- Pin access helpers ----

		static int PinCount(ChipDescription desc) => desc.InputPins.Length + desc.OutputPins.Length;

		public static int IndexOfPin(ChipDescription desc, int pinID)
		{
			int inputIndex = Array.FindIndex(desc.InputPins, p => p.ID == pinID);
			return inputIndex != -1 ? inputIndex : desc.InputPins.Length + Array.FindIndex(desc.OutputPins, p => p.ID == pinID);
		}

		static PinSide GetSide(ChipDescription desc, int pinIndex)
		{
			PinDescription pin = GetPin(desc, pinIndex);
			if (pin.Side != PinSide.Auto) return pin.Side;
			bool isInput = pinIndex < desc.InputPins.Length;
			return isInput ^ pin.IsFlipped ? PinSide.Left : PinSide.Right;
		}

		public static PinDescription GetPin(ChipDescription desc, int pinIndex) => pinIndex < desc.InputPins.Length ? desc.InputPins[pinIndex] : desc.OutputPins[pinIndex - desc.InputPins.Length];

		public static void SetPin(ChipDescription desc, int pinIndex, PinDescription pin)
		{
			if (pinIndex < desc.InputPins.Length) desc.InputPins[pinIndex] = pin;
			else desc.OutputPins[pinIndex - desc.InputPins.Length] = pin;
		}

		// ---- Types ----

		public readonly struct PinPlacement
		{
			public readonly PinSide Side;
			public readonly float EdgeOffset; // Offset from the centre of the edge (along y axis for left/right edges, and x axis for top/bottom edges)

			public PinPlacement(PinSide side, float edgeOffset)
			{
				Side = side;
				EdgeOffset = edgeOffset;
			}
		}

		public struct LabelInsets
		{
			public float Left;
			public float Right;
			public float Top;
			public float Bottom;
			public float NumberColumn; // Space reserved for the pin number, between the edge of the chip and the pin name (included in the above values)
		}

		class EdgePin
		{
			public readonly int Index;
			public readonly int NumCells;
			public int Slot; // first cell covered by this pin

			public EdgePin(int index, int numCells, int slot)
			{
				Index = index;
				NumCells = numCells;
				Slot = slot;
			}

			public float Centre => Slot + NumCells / 2f;
		}
	}
}
