using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.SaveSystem;

namespace DLS.Game
{
	// Some parts of a chip, together with the wires between them (stored as the description of a chip that doesn't contain anything else).
	// These can be put into any other chip.
	public static class ChipFragment
	{
		public static ChipDescription Create(DevChipInstance chip, IEnumerable<IMoveable> elements)
		{
			// Make a copy of the whole chip, and then delete everything else from it. Wires that were attached to the deleted ones thus continue to the pin as usual.
			HashSet<int> elementIDs = elements.Select(e => e.ID).ToHashSet();
			ChipDescription everything = DescriptionCreator.CreateChipDescription(chip);
			(DevChipInstance copy, _) = DevChipInstance.LoadFromDescriptionTest(everything, Project.ActiveProject.chipLibrary);

			foreach (IMoveable element in copy.Elements.ToArray())
			{
				if (!elementIDs.Contains(element.ID)) copy.DeleteElement(element);
			}

			return DescriptionCreator.CreateChipDescription(copy);
		}

		// Create all the parts and wires of a fragment, so that they can be added to the given chip.
		// Any chips that can't be put there are left out.
		public static Contents Instantiate(ChipDescription fragment, DevChipInstance target, bool keepIDs = false)
		{
			Contents contents = new();
			ChipLibrary library = Project.ActiveProject.chipLibrary;
			ChipDescription desc = Saver.CloneChipDescription(fragment);
			Dictionary<int, int> newIDs = contents.NewIDs;
			HashSet<int> usedIDs = target.Elements.Select(e => e.ID).ToHashSet();

			foreach (SubChipDescription subChip in desc.SubChips)
			{
				if (!library.HasChip(subChip.Name)) contents.UnknownChips.Add(subChip.Name);
				else if (!target.CanAddSubchip(subChip.Name)) contents.RecursiveChips.Add(subChip.Name);
			}

			desc.SubChips = desc.SubChips.Where(s => !contents.UnknownChips.Contains(s.Name) && !contents.RecursiveChips.Contains(s.Name)).ToArray();

			for (int i = 0; i < desc.SubChips.Length; i++) desc.SubChips[i].ID = CreateNewID(desc.SubChips[i].ID);
			for (int i = 0; i < desc.InputPins.Length; i++) SetUpPin(ref desc.InputPins[i]);
			for (int i = 0; i < desc.OutputPins.Length; i++) SetUpPin(ref desc.OutputPins[i]);
			for (int i = 0; i < (desc.CanvasNotes?.Length ?? 0); i++) desc.CanvasNotes[i].ID = CreateNewID(desc.CanvasNotes[i].ID);

			for (int i = 0; i < desc.SubChips.Length; i++)
			{
				bool isBus = ChipTypeHelper.IsBusType(library.GetChipDescription(desc.SubChips[i].Name).ChipType);
				if (isBus && newIDs.TryGetValue((int)desc.SubChips[i].InternalData[0], out int pairID)) desc.SubChips[i].InternalData[0] = (uint)pairID;
			}

			for (int i = 0; i < desc.Wires.Length; i++)
			{
				desc.Wires[i].SourcePinAddress = GetNewAddress(desc.Wires[i].SourcePinAddress);
				desc.Wires[i].TargetPinAddress = GetNewAddress(desc.Wires[i].TargetPinAddress);
			}

			int firstSpawnOrder = target.Wires.Count > 0 ? target.Wires.Max(w => w.spawnOrder) + 1 : 0;
			(DevChipInstance chip, _) = DevChipInstance.LoadFromDescriptionTest(desc, library, firstSpawnOrder);
			contents.Elements.AddRange(chip.Elements);
			contents.Wires.AddRange(chip.Wires);
			return contents;

			void SetUpPin(ref PinDescription pin)
			{
				pin.ID = CreateNewID(pin.ID);
				pin.Side = PinSide.Auto; // the spot on the edge of the chip may already be taken
				pin.SideSlot = 0;
			}

			int CreateNewID(int oldID)
			{
				int newID = oldID;
				if (!keepIDs) newID = IDGenerator.GenerateNewElementID(target);
				while (!usedIDs.Add(newID)) newID = IDGenerator.GenerateNewElementID(target);

				newIDs[oldID] = newID;
				return newID;
			}

			PinAddress GetNewAddress(PinAddress address) => new(newIDs.GetValueOrDefault(address.PinOwnerID, -1), address.PinID);
		}

		public class Contents
		{
			public readonly List<IMoveable> Elements = new();
			public readonly List<WireInstance> Wires = new();
			public readonly Dictionary<int, int> NewIDs = new();
			public readonly HashSet<string> UnknownChips = new(ChipDescription.NameComparer); // not in the library of this project
			public readonly HashSet<string> RecursiveChips = new(ChipDescription.NameComparer); // are, or contain, the chip that they'd be added to
		}
	}
}
