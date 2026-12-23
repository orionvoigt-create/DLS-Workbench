using System.Collections.Generic;
using System.Linq;
using DLS.Description;

namespace DLS.Game
{
	// What saving a new version of a chip changes in the chips it's used in (for the notice before SAVE on an opened chip):
	// pins added, removed, renamed or with a different number of bits, the wires that go with them, and saved answers that stop matching.
	public static class SaveEffects
	{
		const int MaxNamesListed = 3;

		// One line for each thing that changes outside the chip (empty: nothing does)
		public static List<string> Describe(Project project, ChipDescription before, ChipDescription after)
		{
			List<string> lines = new();
			if (before == null || after == null) return lines;

			ChipLibrary library = project.chipLibrary;
			ChipDescription[] users = library.GetDirectParentChips(before.Name).Where(c => !ChipDescription.NameMatch(c.Name, before.Name)).ToArray();
			string usedIn = users.Length == 0 ? "it isn't used in any chip yet" : "in " + NameList(users.Select(u => u.Name));

			// ---- Pins ----
			PinDescription[] pinsBefore = (before.InputPins ?? new PinDescription[0]).Concat(before.OutputPins ?? new PinDescription[0]).ToArray();
			PinDescription[] pinsAfter = (after.InputPins ?? new PinDescription[0]).Concat(after.OutputPins ?? new PinDescription[0]).ToArray();

			foreach (PinDescription pin in pinsBefore)
			{
				PinDescription? now = Find(pinsAfter, pin.ID);
				if (now == null) lines.Add($"Pin {Plain(pin.Name)} removed: {WiresThatGo(users, before.Name, pin.ID)}");
				else if (now.Value.BitCount != pin.BitCount) lines.Add($"Pin {Plain(pin.Name)} now has {(int)now.Value.BitCount} bit{(now.Value.BitCount == PinBitCount.Bit1 ? "" : "s")} (it had {(int)pin.BitCount}): {WiresThatGo(users, before.Name, pin.ID)}");
				else if (now.Value.Name != pin.Name) lines.Add($"Pin {Plain(pin.Name)} renamed to {Plain(now.Value.Name)}: the name changes on every {before.Name}, {usedIn}");
			}

			foreach (PinDescription pin in pinsAfter)
			{
				if (Find(pinsBefore, pin.ID) == null) lines.Add($"New pin {Plain(pin.Name)}: every {before.Name} gets it, unconnected, {usedIn}");
			}

			// ---- Saved answers of the chips around it ----
			lines.AddRange(AnswersThatStopMatching(library, before.Name, after));
			return lines;
		}

		static PinDescription? Find(PinDescription[] pins, int id)
		{
			foreach (PinDescription p in pins)
			{
				if (p.ID == id) return p;
			}

			return null;
		}

		// "2 wires go, in A and B" / "no wires go (it isn't wired in any chip)"
		static string WiresThatGo(ChipDescription[] users, string chipName, int pinID)
		{
			int total = 0;
			List<string> where = new();

			foreach (ChipDescription user in users)
			{
				HashSet<int> parts = new(user.SubChips.Where(s => ChipDescription.NameMatch(s.Name, chipName)).Select(s => s.ID));
				int count = user.Wires.Count(w => IsAt(w.SourcePinAddress) || IsAt(w.TargetPinAddress));
				if (count == 0) continue;
				total += count;
				where.Add(user.Name);

				bool IsAt(PinAddress a) => a.PinID == pinID && parts.Contains(a.PinOwnerID);
			}

			if (total == 0) return "no wires go (it isn't wired in any chip)";
			return $"{total} wire{(total == 1 ? "" : "s")} go{(total == 1 ? "es" : "")}, in {NameList(where)}";
		}

		// Chips that contain this one (also further out), have saved answers, and match them now but wouldn't with the new version
		static IEnumerable<string> AnswersThatStopMatching(ChipLibrary library, string chipName, ChipDescription after)
		{
			List<ChipDescription> around = new();
			HashSet<string> seen = new(ChipDescription.NameComparer) { chipName };
			Queue<string> todo = new();
			todo.Enqueue(chipName);
			while (todo.Count > 0)
			{
				foreach (ChipDescription parent in library.GetDirectParentChips(todo.Dequeue()))
				{
					if (!seen.Add(parent.Name)) continue;
					todo.Enqueue(parent.Name);
					if (parent.SelfTest != null) around.Add(parent);
				}
			}

			if (around.Count == 0) yield break;

			ChipDescription[] all = library.allChips.ToArray();
			ChipDescription[] builtins = all.Where(c => library.IsBuiltinChip(c.Name)).ToArray();
			ChipLibrary withNewVersion = new(all.Where(c => !library.IsBuiltinChip(c.Name)).Select(c => ChipDescription.NameMatch(c.Name, chipName) ? after : c).ToArray(), builtins);

			foreach (ChipDescription chip in around)
			{
				if (!SelfTest.Check(chip, library).Passed) continue; // (only news if they match now)
				if (!SelfTest.Check(chip, withNewVersion).Passed) yield return $"{chip.Name}: its saved answers no longer match";
			}
		}

		static string NameList(IEnumerable<string> names)
		{
			string[] list = names.Distinct().ToArray();
			if (list.Length <= MaxNamesListed) return list.Length <= 1 ? string.Join("", list) : string.Join(", ", list.Take(list.Length - 1)) + " and " + list[list.Length - 1];
			return string.Join(", ", list.Take(MaxNamesListed)) + $" and {list.Length - MaxNamesListed} more";
		}

		// (as it's shown on the chip: the game's letters for lines over letters and small numbers are kept)
		static string Plain(string name) => string.IsNullOrEmpty(name) ? "?" : name;
	}
}
