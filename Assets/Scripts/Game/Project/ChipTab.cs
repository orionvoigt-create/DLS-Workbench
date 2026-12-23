using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.SaveSystem;
using DLS.Simulation;

namespace DLS.Game
{
	// A chip that has been opened for editing. From there, the player can look inside of the chips that have been placed in it (and edit those as well).
	public class ChipTab
	{
		public readonly DevChipInstance RootChip;
		public readonly ChipInteractionController Controller;

		// At the bottom of the stack is the chip that has been opened. Every chip that the player has entered from there is placed above on the stack.
		public readonly Stack<DevChipInstance> ViewStack = new();

		// Identifies a chip that doesn't have a name yet
		public readonly string KeyWhileUnnamed = "\n" + numCreated++;
		static int numCreated;

		// The simulation of a chip that isn't being viewed is only updated once it's needed
		public bool NeedsNewSimulation;

		// Show the player that there are unsaved changes?
		public bool HasUnsavedMark;

		// A page: a chip opened with OPEN from a chip in this tab (or from another page), shown on its own and running by itself.
		// Pages aren't in the tab bar and aren't saved as open tabs. Null for a tab.
		public ChipTab OpenedFrom;
		public bool IsPage => OpenedFrom != null;

		// When the simulation of this chip should pause by itself
		public readonly List<StopCondition> StopConditions = new();

		public ChipTab(Project project, DevChipInstance rootChip)
		{
			RootChip = rootChip;
			Controller = new ChipInteractionController(project);
			ViewStack.Push(rootChip);
		}

		public DevChipInstance ViewedChip => ViewStack.Peek();
		public bool IsLookingInside => ViewStack.Count > 1;

		// The opened chip comes first
		public IEnumerable<DevChipInstance> Chips => ViewStack.Reverse();
		public IEnumerable<DevChipInstance> EditedChips => Chips.Where(c => c.CanEdit);

		// Has nothing been done here yet?
		public bool IsEmpty => !IsLookingInside && RootChip.LastSavedDescription == null && RootChip.Elements.Count == 0;

		// Get the chip that contains the given one (null if it's the one that has been opened)
		public DevChipInstance GetParent(DevChipInstance chip) => Chips.TakeWhile(c => c != chip).LastOrDefault();

		// Stop looking inside of the given chip, and everything inside of that
		public void Leave(DevChipInstance chip)
		{
			while (chip != RootChip && ViewStack.Contains(chip)) Simulator.ReleaseHeldInputs(ViewStack.Pop().SimChip);
		}

		// Start over with a new simulation of the chip in its current state, but keep everything that's stored in it.
		// Note: the simulation thread must not be using the old one while this is done.
		public void RebuildSimulation()
		{
			NeedsNewSimulation = false;
			DevChipInstance[] chips = Chips.ToArray();

			// Chips that the player is looking at may have unsaved changes, so use those instead of the version in the library
			Simulator.OpenPart openPart = null;
			for (int i = chips.Length - 1; i > 0; i--) openPart = new Simulator.OpenPart(chips[i].PartID, DescriptionCreator.CreateChipDescription(chips[i]), openPart);

			SimChip[] oldSimChips = chips.Select(c => c.SimChip).ToArray();
			RootChip.SetSimChip(Simulator.BuildSimChip(DescriptionCreator.CreateChipDescription(RootChip), Project.ActiveProject.chipLibrary, openPart));
			for (int i = 1; i < chips.Length; i++) chips[i].SetSimChip(chips[i - 1].SimChip.GetSubChipFromID(chips[i].PartID));
			for (int i = 0; i < chips.Length; i++) chips[i].SimChip.CopyStateFrom(oldSimChips[i]);
		}
	}
}
