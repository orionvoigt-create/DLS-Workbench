using System.Collections.Generic;
using DLS.Description;
using DLS.SaveSystem;

namespace DLS.Game
{
	// Remembers all of the names, labels, colours, etc. on a chip, as well as the shapes of the wires.
	// By comparing two of these, changes to any of these things can be undone without every menu having to keep track of what it's doing.
	// (note: positions of elements are not included, and neither is which elements and wires exist, since the undo controller has separate actions for those)
	public class ChipPropertySnapshot
	{
		readonly Dictionary<int, PinDescription> pins = new();
		readonly Dictionary<int, SubChipDescription> subChips = new();
		readonly WireInstance[] wires;
		readonly WireInstance.ShapeState[] wireStates;

		public ChipPropertySnapshot(DevChipInstance chip)
		{
			foreach (IMoveable element in chip.Elements)
			{
				if (element is DevPinInstance devPin) pins[devPin.ID] = DescriptionCreator.CreatePinDescription(devPin);
				else if (element is SubChipInstance subChip) subChips[subChip.ID] = DescriptionCreator.CreateSubChipDescription(subChip);
			}

			wires = chip.Wires.ToArray();
			wireStates = new WireInstance.ShapeState[wires.Length];
			for (int i = 0; i < wires.Length; i++) wireStates[i] = wires[i].GetShapeState();
		}

		// Get list of everything that's different in the new snapshot (or null if there's nothing)
		public static ChangeList Compare(ChipPropertySnapshot before, ChipPropertySnapshot after, bool includeWires)
		{
			ChangeList changes = new();

			foreach ((int id, PinDescription pinAfter) in after.pins)
			{
				if (before.pins.TryGetValue(id, out PinDescription pinBefore) && !HasSameProperties(pinBefore, pinAfter)) changes.Pins.Add((pinBefore, pinAfter));
			}

			foreach ((int id, SubChipDescription subChipAfter) in after.subChips)
			{
				if (before.subChips.TryGetValue(id, out SubChipDescription subChipBefore) && !HasSameProperties(subChipBefore, subChipAfter)) changes.SubChips.Add((subChipBefore, subChipAfter));
			}

			// If wires have been added or removed, then the others may have been modified because of that (which the corresponding undo action will take care of)
			if (includeWires && HasSameElements(before.wires, after.wires))
			{
				for (int i = 0; i < after.wires.Length; i++)
				{
					if (!before.wireStates[i].Equals(after.wireStates[i])) changes.Wires.Add((i, before.wireStates[i], after.wireStates[i]));
				}
			}

			return changes.IsEmpty ? null : changes;
		}

		public static bool HasSameProperties(PinDescription a, PinDescription b)
		{
			return a.Name == b.Name && a.Colour == b.Colour && a.ValueDisplayMode == b.ValueDisplayMode && a.Side == b.Side && a.SideSlot == b.SideSlot
			       && a.IsFlipped == b.IsFlipped && a.IsTall == b.IsTall && a.IsButton == b.IsButton && a.IsUnset == b.IsUnset && HasSameElements(a.BitLabels, b.BitLabels);
		}

		public static bool HasSameProperties(SubChipDescription a, SubChipDescription b)
		{
			return a.Label == b.Label && a.ProgramName == b.ProgramName && a.ProgramSource == b.ProgramSource && a.ProgramLanguage == b.ProgramLanguage && HasSameElements(a.RowNotes, b.RowNotes) && a.Turns == b.Turns && a.IsMirrored == b.IsMirrored && HasSameElements(a.UnusedPins, b.UnusedPins) && HasSameElements(a.InternalData, b.InternalData) && HasSameElements(a.OutputPinColourInfo, b.OutputPinColourInfo);
		}

		static bool HasSameElements<T>(T[] a, T[] b)
		{
			int lengthA = a?.Length ?? 0;
			int lengthB = b?.Length ?? 0;
			if (lengthA != lengthB) return false;

			for (int i = 0; i < lengthA; i++)
			{
				if (!EqualityComparer<T>.Default.Equals(a[i], b[i])) return false;
			}

			return true;
		}

		public class ChangeList
		{
			public readonly List<(PinDescription before, PinDescription after)> Pins = new();
			public readonly List<(SubChipDescription before, SubChipDescription after)> SubChips = new();
			public readonly List<(int wireIndex, WireInstance.ShapeState before, WireInstance.ShapeState after)> Wires = new();

			public bool IsEmpty => Pins.Count == 0 && SubChips.Count == 0 && Wires.Count == 0;

			public void Apply(DevChipInstance chip, bool undo, bool selectElements)
			{
				foreach (IMoveable element in chip.Elements.ToArray())
				{
					foreach ((PinDescription before, PinDescription after) in Pins)
					{
						if (before.ID != element.ID) continue;
						((DevPinInstance)element).ApplyProperties(undo ? before : after);
						if (selectElements) Project.ActiveProject.controller.Select(element);
					}

					foreach ((SubChipDescription before, SubChipDescription after) in SubChips)
					{
						if (before.ID != element.ID) continue;
						((SubChipInstance)element).ApplyProperties(undo ? before : after);
						if (selectElements) Project.ActiveProject.controller.Select(element);
					}
				}

				foreach ((int wireIndex, WireInstance.ShapeState before, WireInstance.ShapeState after) in Wires)
				{
					chip.Wires[wireIndex].ApplyShapeState(undo ? before : after);
				}
			}
		}
	}
}
