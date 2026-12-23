using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;

namespace DLS.Game
{
	public class ChipLibrary
	{
		public readonly List<ChipDescription> allChips = new();

		// Goes up every time a chip is added, changed, renamed or removed (so that what's worked out from the library can be kept until then)
		public int Version { get; private set; }

		readonly HashSet<string> builtinChipNames = new(ChipDescription.NameComparer);
		Dictionary<string, ChipDescription> descriptionFromNameLookup = new(ChipDescription.NameComparer);

		readonly List<ChipDescription> hiddenChips = new();

		// Parts that can have any number of bits aren't all listed in the library, so the others are created when they're needed for the first time
		// (the simulation may be looking for them at the same time)
		readonly ConcurrentDictionary<string, ChipDescription> createdParts = new(ChipDescription.NameComparer);

		public ChipLibrary(ChipDescription[] customChips, ChipDescription[] builtinChips)
		{
			// Add built-in chips to list of all chips
			foreach (ChipDescription chip in builtinChips)
			{
				AddChipToLibrary(chip, chip.ChipType == ChipType.dev_Ram_8Bit);
				builtinChipNames.Add(chip.Name);
			}

			// Add custom chips to list of all chips
			foreach (ChipDescription chip in customChips)
			{
				AddChipToLibrary(chip);
			}

			RebuildChipDescriptionLookup();
		}

		void RebuildChipDescriptionLookup()
		{
			Version++;
			// (the simulation may be using the lookup at the same time, so it must never be incomplete)
			Dictionary<string, ChipDescription> newLookup = new(ChipDescription.NameComparer);

			foreach (ChipDescription desc in allChips)
			{
				newLookup.Add(desc.Name, desc);
			}

			foreach (ChipDescription desc in hiddenChips)
			{
				newLookup.Add(desc.Name, desc);
			}

			descriptionFromNameLookup = newLookup;
		}


		public bool IsBuiltinChip(string name) => builtinChipNames.Contains(name) || (!descriptionFromNameLookup.ContainsKey(name) && VariablePart.TryParse(name, out _));

		public bool HasChip(string name) => TryGetChipDescription(name, out _);

		public ChipDescription GetChipDescription(string name) => TryGetChipDescription(name, out ChipDescription description) ? description : throw new KeyNotFoundException("There's no chip called " + name);

		public bool TryGetChipDescription(string name, out ChipDescription description)
		{
			// (if the player happens to have made a chip with the name of one of the variable parts, then that's the one to use)
			if (descriptionFromNameLookup.TryGetValue(name, out description)) return true;
			if (!VariablePart.TryParse(name, out VariablePart part)) return false;

			description = createdParts.GetOrAdd(part.Name, _ => BuiltinChipCreator.CreateVariablePart(part));
			return true;
		}

		public void RemoveChip(string chipName)
		{
			allChips.RemoveAll(c => c.NameMatch(chipName));
			RebuildChipDescriptionLookup();
		}

		public void NotifyChipSaved(ChipDescription description)
		{
			// Replace chip description if already exists
			bool foundChip = false;

			for (int i = 0; i < allChips.Count; i++)
			{
				if (allChips[i].NameMatch(description.Name))
				{
					allChips[i] = description;
					foundChip = true;
					break;
				}
			}

			// Otherwise add as new description
			if (!foundChip) AddChipToLibrary(description);

			RebuildChipDescriptionLookup();
		}

		public void NotifyChipRenamed(ChipDescription description, string nameOld)
		{
			// Replace chip description
			for (int i = 0; i < allChips.Count; i++)
			{
				if (allChips[i].NameMatch(nameOld))
				{
					allChips[i] = description;
					break;
				}
			}

			RebuildChipDescriptionLookup();
		}

		public string[] GetAllCustomChipNames()
		{
			List<string> customChipNames = new();

			foreach (ChipDescription chip in allChips)
			{
				if (!IsBuiltinChip(chip.Name))
				{
					customChipNames.Add(chip.Name);
				}
			}

			return customChipNames.ToArray();
		}

		// Returns the descriptions of all chips that use the given chip as a direct subchip
		public ChipDescription[] GetDirectParentChips(string chipName)
		{
			List<ChipDescription> parents = new();

			foreach (ChipDescription other in allChips)
			{
				if (other.SubChips == null) continue;
				if (other.SubChips.Any(subchip => ChipDescription.NameMatch(subchip.Name, chipName)))
				{
					parents.Add(other);
				}
			}

			return parents.ToArray();
		}

		void AddChipToLibrary(ChipDescription description, bool hidden = false)
		{
			if (hidden) hiddenChips.Add(description);
			else allChips.Add(description);
		}
	}
}