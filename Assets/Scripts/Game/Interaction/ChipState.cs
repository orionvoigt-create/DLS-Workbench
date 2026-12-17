using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.SaveSystem;

namespace DLS.Game
{
	// Everything that can be changed while editing a chip. This makes it possible to undo changes of any kind (see UndoController.RecordChange)
	public class ChipState
	{
		public readonly SubChipDescription[] SubChips;
		public readonly PinDescription[] Pins;
		public readonly bool[] PinIsInput;
		public readonly WireDescription[] Wires;
		public readonly NoteDescription[] Notes;
		public readonly int[] ElementOrder;

		public ChipState(DevChipInstance chip)
		{
			DescriptionCreator.UpdateWireIndicesForDescriptionCreation(chip);
			DevPinInstance[] devPins = chip.Elements.OfType<DevPinInstance>().ToArray();

			SubChips = chip.GetSubchips().Select(DescriptionCreator.CreateSubChipDescription).ToArray();
			Pins = devPins.Select(DescriptionCreator.CreatePinDescription).ToArray();
			PinIsInput = devPins.Select(p => p.IsInputPin).ToArray();
			Wires = chip.Wires.Select(DescriptionCreator.CreateWireDescription).ToArray();
			Notes = chip.GetNotes().Select(n => n.CreateDescription()).ToArray();
			ElementOrder = chip.GetElementOrder();
		}
	}
}
