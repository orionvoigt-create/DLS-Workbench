using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using DLS.Description;
using DLS.SaveSystem;
using Seb.Vis.Text.Rendering;

namespace DLS.Game
{
	public class SwitchResult
	{
		public readonly List<string> Switched = new();
		public readonly List<(string name, string reason)> NotSwitched = new();
		public string Message;
	}

	// NEW VERSION makes a copy of a chip ("X v2") that can be changed without affecting the chips that use X. SWITCH ALL then puts it in their place.
	public static class ChipVersions
	{
		// The number of the version, if the chip is one (0 if it isn't)
		public static int VersionNumber(ChipDescription chip)
		{
			if (string.IsNullOrEmpty(chip.VersionOf) || chip.Version < 2) return 0;
			return chip.Name.EndsWith(" v" + chip.Version, StringComparison.OrdinalIgnoreCase) ? chip.Version : 0;
		}

		public static bool IsVersion(ChipDescription chip) => VersionNumber(chip) > 0;

		// Name of the first version (the chip itself if it isn't a version)
		public static string FirstVersionName(ChipDescription chip) => IsVersion(chip) ? chip.VersionOf : chip.Name;

		public static string NewVersion(Project project, string chipName)
		{
			ChipLibrary library = project.chipLibrary;
			ChipDescription chip = library.GetChipDescription(chipName);
			string first = FirstVersionName(chip);
			int number = 2;
			while (library.HasChip($"{first} v{number}")) number++;

			ChipDescription copy = Saver.CloneChipDescription(chip);
			copy.Name = $"{first} v{number}";
			copy.VersionOf = first;
			copy.Version = number;
			Saver.SaveChip(copy, project.description.ProjectName);
			library.NotifyChipSaved(copy);

			// In the same folder, just after the chip it was made from (or starred if that isn't in a folder)
			ChipCollection folder = CollectionHelper.FindCollectionWithChip(project.description.ChipCollections, chipName);
			if (folder != null)
			{
				int index = folder.Chips.FindIndex(n => ChipDescription.NameMatch(n, chipName));
				folder.Chips.Insert(index + 1, copy.Name);
			}
			else project.SetStarred(copy.Name, true, false, false);

			project.UpdateAndSaveProjectDescription();
			SelfTest.RetestAll(library);
			return copy.Name;
		}

		// Every chip that uses an older version of the given one is changed to use it instead (wires are kept).
		// A chip isn't changed if a pin of the old version that's connected to something has no pin of the same name on the new one.
		public static SwitchResult SwitchAll(Project project, string versionName)
		{
			ChipLibrary library = project.chipLibrary;
			ChipDescription newVersion = library.GetChipDescription(versionName);
			string first = FirstVersionName(newVersion);
			int newNumber = Math.Max(1, VersionNumber(newVersion));

			// Older versions: the first one, and every version with a lower number
			HashSet<string> older = new(ChipDescription.NameComparer);
			foreach (ChipDescription chip in library.allChips)
			{
				if (chip.ChipType != ChipType.Custom || chip.NameMatch(versionName)) continue;
				int number = chip.NameMatch(first) ? 1 : ChipDescription.NameMatch(FirstVersionName(chip), first) ? VersionNumber(chip) : 0;
				if (number > 0 && number < newNumber) older.Add(chip.Name);
			}

			HashSet<string> unsaved = new(project.GetUnsavedChips().Select(c => c.LastSavedDescription?.Name).Where(n => n != null), ChipDescription.NameComparer);
			SwitchResult result = new();
			List<ChipDescription> changed = new();

			foreach (ChipDescription chip in library.allChips.ToArray())
			{
				if (chip.ChipType != ChipType.Custom || older.Contains(chip.Name) || chip.NameMatch(versionName)) continue;
				if (!chip.SubChips.Any(s => older.Contains(s.Name))) continue;

				if (unsaved.Contains(chip.Name))
				{
					result.NotSwitched.Add((chip.Name, "it has unsaved changes"));
					continue;
				}

				ChipDescription updated = Saver.CloneChipDescription(chip);
				string problem = null;
				for (int i = 0; i < updated.SubChips.Length && problem == null; i++)
				{
					if (older.Contains(updated.SubChips[i].Name)) problem = Switch(updated, i, library.GetChipDescription(updated.SubChips[i].Name), newVersion);
				}

				if (problem != null) result.NotSwitched.Add((chip.Name, problem));
				else
				{
					changed.Add(updated);
					result.Switched.Add(chip.Name);
				}
			}

			foreach (ChipDescription chip in changed)
			{
				Saver.SaveChip(chip, project.description.ProjectName); // (keeps the version from before in OLDER SAVES)
				library.NotifyChipSaved(chip);
			}

			if (changed.Count > 0)
			{
				project.NotifyChipsSavedElsewhere(changed);
				SelfTest.RetestAll(library);
			}

			result.Message = CreateMessage(result, versionName);
			return result;
		}

		static string CreateMessage(SwitchResult result, string versionName)
		{
			string message = result.Switched.Count switch
			{
				0 when result.NotSwitched.Count == 0 => $"No chips use an older version of {versionName}",
				1 => "Switched 1 chip",
				_ => $"Switched {result.Switched.Count} chips"
			};

			if (result.NotSwitched.Count > 0) message += ". Not switched: " + string.Join(", ", result.NotSwitched.Select(n => $"{n.name} ({n.reason})"));
			return message;
		}

		// Put the new version in the place of the part with the given index. Returns why it can't be done (null if it's done).
		static string Switch(ChipDescription chip, int partIndex, ChipDescription oldVersion, ChipDescription newVersion)
		{
			SubChipDescription part = chip.SubChips[partIndex];
			HashSet<int> used = new();
			foreach (WireDescription wire in chip.Wires)
			{
				if (wire.SourcePinAddress.PinOwnerID == part.ID) used.Add(wire.SourcePinAddress.PinID);
				if (wire.TargetPinAddress.PinOwnerID == part.ID) used.Add(wire.TargetPinAddress.PinID);
			}

			foreach (NoteDescription note in chip.CanvasNotes ?? Array.Empty<NoteDescription>())
			{
				if (note.Probe != null && note.Probe.Source.PinOwnerID == part.ID) used.Add(note.Probe.Source.PinID);
			}

			// Pins that are folded into a wide pin count as used when the wide pin is
			foreach (int[] fold in part.FoldedPins ?? Array.Empty<int[]>())
			{
				if (used.Contains(PinFolding.GetWidePinID(fold))) used.UnionWith(fold);
			}

			Dictionary<int, int> newIDs = new();
			string missing = MatchPins(oldVersion.InputPins, newVersion.InputPins, used, newIDs) ?? MatchPins(oldVersion.OutputPins, newVersion.OutputPins, used, newIDs);
			if (missing != null) return $"{newVersion.Name} has no pin {missing}";

			int[][] folds = null;
			if (part.FoldedPins != null)
			{
				folds = new int[part.FoldedPins.Length][];
				for (int f = 0; f < folds.Length; f++)
				{
					if (part.FoldedPins[f].Any(id => !newIDs.ContainsKey(id))) return $"{newVersion.Name} doesn't have the pins that are folded together";
					folds[f] = part.FoldedPins[f].Select(id => newIDs[id]).ToArray();
					newIDs[PinFolding.GetWidePinID(part.FoldedPins[f])] = PinFolding.GetWidePinID(folds[f]);
				}
			}

			part.Name = newVersion.Name;
			part.FoldedPins = folds;
			part.OutputPinColourInfo = part.OutputPinColourInfo?.Where(c => newIDs.ContainsKey(c.PinID)).Select(c => new OutputPinColourInfo(c.PinColour, newIDs[c.PinID])).ToArray();
			chip.SubChips[partIndex] = part;

			for (int w = 0; w < chip.Wires.Length; w++)
			{
				chip.Wires[w].SourcePinAddress = Moved(chip.Wires[w].SourcePinAddress);
				chip.Wires[w].TargetPinAddress = Moved(chip.Wires[w].TargetPinAddress);
			}

			foreach (NoteDescription note in chip.CanvasNotes ?? Array.Empty<NoteDescription>())
			{
				if (note.Probe != null) note.Probe.Source = Moved(note.Probe.Source);
			}

			return null;

			PinAddress Moved(PinAddress address) => address.PinOwnerID == part.ID && newIDs.TryGetValue(address.PinID, out int id) ? new PinAddress(part.ID, id) : address;
		}

		// Pins are matched by name (first exactly, then without bars and the like). Pins that aren't connected to anything may also be matched by position.
		// Returns the name of a connected pin that has no match (null if there isn't one).
		static string MatchPins(PinDescription[] oldPins, PinDescription[] newPins, HashSet<int> used, Dictionary<int, int> newIDs)
		{
			List<PinDescription> remaining = newPins.ToList();
			Match((a, b) => a.Name == b.Name, false);
			Match((a, b) => string.Equals(Plain(a.Name), Plain(b.Name), StringComparison.OrdinalIgnoreCase), false);
			Match((_, _) => true, true);

			foreach (PinDescription pin in oldPins)
			{
				if (used.Contains(pin.ID) && !newIDs.ContainsKey(pin.ID)) return Plain(pin.Name);
			}

			return null;

			void Match(Func<PinDescription, PinDescription, bool> belongTogether, bool onlyUnused)
			{
				foreach (PinDescription oldPin in oldPins)
				{
					if (newIDs.ContainsKey(oldPin.ID) || (onlyUnused && used.Contains(oldPin.ID))) continue;
					int index = remaining.FindIndex(newPin => newPin.BitCount == oldPin.BitCount && newPin.IsTwoWay == oldPin.IsTwoWay && belongTogether(oldPin, newPin));
					if (index == -1) continue;
					newIDs.Add(oldPin.ID, remaining[index].ID);
					remaining.RemoveAt(index);
				}
			}
		}

		static string Plain(string name) => StyledChar.RemoveStyles(name ?? string.Empty).Trim();
	}
}
