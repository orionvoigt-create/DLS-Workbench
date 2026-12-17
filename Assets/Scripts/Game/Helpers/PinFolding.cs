using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Graphics;
using Seb.Vis.Text.Rendering;
using UnityEngine;

namespace DLS.Game
{
	// When a chip has been placed, its numbered pins (such as A7 to A0) can be folded into a single wide one. This only affects the way that this
	// particular chip is connected, the chip in the library always keeps all of its pins.
	// A fold is a list of the IDs of those pins, starting with the one that has the highest bits.
	public static class PinFolding
	{
		// ---- Groups of pins ----

		// Get all groups of pins that can be folded
		public static int[][] FindGroups(ChipDescription chip)
		{
			if (ChipTypeHelper.IsBusType(chip.ChipType) || ChipTypeHelper.IsConversionType(chip.ChipType) || ChipTypeHelper.IsPinType(chip.ChipType)) return Array.Empty<int[]>();

			List<int[]> groups = new();
			AddGroups(chip.InputPins);

			// The outputs of a ROM are the two halves of a row
			if (ChipTypeHelper.IsRomType(chip.ChipType)) groups.Add(chip.OutputPins.Select(p => p.ID).ToArray());
			else AddGroups(chip.OutputPins);

			return groups.ToArray();

			void AddGroups(PinDescription[] pins)
			{
				var numberedPins = pins.Where(p => p.ID >= 0).Select(p => (pin: p, name: NumberedName.Parse(p.Name))).Where(p => p.name != null);

				foreach (var sameName in numberedPins.GroupBy(p => (p.name.Prefix, p.pin.BitCount, p.pin.IsTwoWay)))
				{
					(PinDescription pin, NumberedName name)[] ordered = sameName.OrderBy(p => p.name.Number).ToArray();
					if (ordered.Select(p => p.name.Number).Distinct().Count() < ordered.Length) continue;

					int maxCount = VariablePart.MaxBitCount / (int)sameName.Key.BitCount;
					List<int[]> parts = new();
					List<int> current = new();

					for (int i = 0; i < ordered.Length; i++)
					{
						current.Insert(0, ordered[i].pin.ID);
						bool isLast = i == ordered.Length - 1 || ordered[i + 1].name.Number != ordered[i].name.Number + 1 || current.Count == maxCount;
						if (!isLast) continue;
						if (current.Count > 1) parts.Insert(0, current.ToArray());
						current.Clear();
					}

					groups.AddRange(parts);
				}
			}
		}

		// Parts that can have a very large number of pins start out with all of them folded (null if this isn't one of those)
		public static int[][] GetDefaultFolds(ChipDescription chip) => chip.ChipType == ChipType.Ram ? GetValidFolds(chip, FindGroups(chip)) : null;

		// Get all groups of pins that can still be folded
		public static int[][] FindGroups(SubChipInstance chip)
		{
			return FindGroups(chip.OriginalDescription).Where(g => !g.Any(id => IsFolded(chip.FoldedPins, id))).ToArray();
		}

		static bool IsFolded(int[][] folds, int pinID) => folds != null && folds.Any(f => Array.IndexOf(f, pinID) != -1);

		// Get name for several pins or wires, of which the first one has the highest number
		public static string GetRangeName(IReadOnlyList<string> names)
		{
			NumberedName first = NumberedName.Parse(names[0]), last = NumberedName.Parse(names[^1]);
			if (first != null && last != null && first.Prefix == last.Prefix) return first.Prefix + StyledChar.Create($"{first.Number}-{last.Number}", first.NumberStyle);

			// Use whatever is the same in all names
			int length = names.Min(n => n?.Length ?? 0);
			int numSame = 0;
			while (numSame < length && names.All(n => n[numSame] == names[0][numSame])) numSame++;
			string sameStart = numSame == 0 ? string.Empty : names[0].Substring(0, numSame).TrimEnd();
			return sameStart.Length > 0 ? sameStart : names[0] + "-" + names[^1];
		}

		// Get shorter version of a name from the above function
		public static string RemoveNumbers(string rangeName)
		{
			NumberedName last = NumberedName.Parse(rangeName);
			string start = last == null || !StyledChar.RemoveStyles(last.Prefix).EndsWith('-') ? null : last.Prefix.Substring(0, last.Prefix.Length - 1);
			return NumberedName.Parse(start)?.Prefix.TrimEnd() ?? rangeName;
		}

		// Name that ends with a number, such as D7
		class NumberedName
		{
			public string Prefix;
			public int Number;
			public CharStyle NumberStyle;

			// Returns null if it doesn't end with a number (or consists of nothing else)
			public static NumberedName Parse(string name)
			{
				if (string.IsNullOrWhiteSpace(name)) return null;

				string plain = StyledChar.RemoveStyles(name);
				int start = plain.Length;
				while (start > 0 && plain[start - 1] is >= '0' and <= '9') start--;

				if (string.IsNullOrWhiteSpace(plain.Substring(0, start)) || !int.TryParse(plain.Substring(start), out int number)) return null;
				return new NumberedName { Prefix = name.Substring(0, start), Number = number, NumberStyle = StyledChar.GetStyle(name[start]) };
			}
		}

		// ---- Folds of a chip ----

		// The wide pin can be told apart from all regular pins, since the IDs of those are never negative
		public static int GetWidePinID(int[] fold) => -2 - fold[0];
		public static int[] GetFold(int[][] folds, int widePinID) => folds?.FirstOrDefault(f => GetWidePinID(f) == widePinID);

		// The chip in the library may have changed since its pins were folded, so leave out any pins that are gone or no longer fit (null if there's nothing left)
		public static int[][] GetValidFolds(ChipDescription chip, int[][] folds)
		{
			if (folds == null || folds.Length == 0) return null;

			List<int[]> validFolds = new();
			HashSet<int> usedPins = new();

			foreach (int[] fold in folds)
			{
				if (fold == null) continue;

				PinDescription[] pins = null;
				List<int> valid = new();
				bool isTwoWay = false;
				int bitCount = 0;

				foreach (int id in fold)
				{
					if (id < 0) continue;
					pins ??= chip.InputPins.Any(p => p.ID == id) ? chip.InputPins : chip.OutputPins.Any(p => p.ID == id) ? chip.OutputPins : null;
					int index = pins == null ? -1 : Array.FindIndex(pins, p => p.ID == id);
					if (index == -1) continue;

					if (valid.Count == 0) isTwoWay = pins[index].IsTwoWay;
					if (pins[index].IsTwoWay != isTwoWay || bitCount + (int)pins[index].BitCount > VariablePart.MaxBitCount || !usedPins.Add(id)) continue;

					bitCount += (int)pins[index].BitCount;
					valid.Add(id);
				}

				if (valid.Count > 1) validFolds.Add(valid.ToArray());
			}

			return validFolds.Count == 0 ? null : validFolds.ToArray();
		}

		public static bool AreEqual(int[][] a, int[][] b)
		{
			if (a == null || b == null) return a == b;
			return a.Length == b.Length && a.Zip(b, (foldA, foldB) => foldA.SequenceEqual(foldB)).All(isSame => isSame);
		}

		// Get version of the chip in which each of the given folds is a single pin
		public static ChipDescription CreateFoldedVersion(ChipDescription chip, int[][] validFolds)
		{
			if (validFolds == null) return chip;

			ChipDescription foldedVersion = chip.WithPins(Fold(chip.InputPins), Fold(chip.OutputPins));
			if (IsSizedByPins(chip)) foldedVersion.Size.y = SubChipInstance.MinChipHeightForPins(foldedVersion.InputPins, foldedVersion.OutputPins);
			return foldedVersion;

			PinDescription[] Fold(PinDescription[] pins)
			{
				List<PinDescription> result = new();

				foreach (PinDescription pin in pins)
				{
					int[] fold = validFolds.FirstOrDefault(f => Array.IndexOf(f, pin.ID) != -1);
					if (fold == null) result.Add(pin);
					else if (fold[0] == pin.ID) result.Add(CreateWidePin(fold.Select(id => Array.Find(pins, p => p.ID == id)).ToArray(), GetWidePinID(fold)));
				}

				return result.ToArray();
			}
		}

		static PinDescription CreateWidePin(PinDescription[] pins, int id)
		{
			PinDescription widePin = pins[0];
			widePin.ID = id;
			widePin.Name = GetRangeName(pins.Select(p => p.Name).ToArray());
			widePin.BitCount = (PinBitCount)pins.Sum(p => (int)p.BitCount);

			string[] notes = pins.Select(p => p.Notes).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToArray();
			widePin.Notes = notes.Length == 0 ? null : string.Join("\n", notes);

			// Names of the individual bits (starting with the lowest one)
			widePin.BitLabels = pins.Reverse().SelectMany(p => p.BitCount == PinBitCount.Bit1 ? new[] { p.Name } : p.BitLabels ?? new string[(int)p.BitCount]).ToArray();
			return widePin;
		}

		// ---- Layout ----

		// Most chips stay the way they are when their pins are folded. But since a RAM can have more than 80 pins, it's only as large as it has to be.
		static bool IsSizedByPins(ChipDescription chip) => chip.ChipType == ChipType.Ram;

		public readonly struct PlacedPin
		{
			public readonly PinLayoutHelper.PinPlacement Placement;
			public readonly string NumberLabel; // (null for wide pins)

			public PlacedPin(PinLayoutHelper.PinPlacement placement, string numberLabel)
			{
				Placement = placement;
				NumberLabel = numberLabel;
			}
		}

		// Find places for all pins of the folded version. The regular pins stay exactly where they are, and each wide pin goes in the middle of those that it replaces.
		public static PlacedPin[] CalculateLayout(ChipDescription chip, ChipDescription foldedVersion, int[][] validFolds)
		{
			PinLayoutHelper.PinPlacement[] oldPlacements = PinLayoutHelper.CalculateLayout(chip);
			int[] oldNumbers = PinLayoutHelper.CalculatePinNumbers(oldPlacements);

			PinDescription[] pins = foldedVersion.InputPins.Concat(foldedVersion.OutputPins).ToArray();

			if (IsSizedByPins(chip))
			{
				return PinLayoutHelper.CalculateLayout(foldedVersion).Select((p, i) => new PlacedPin(p, GetNumberLabel(pins[i].ID))).ToArray();
			}

			PlacedPin[] result = new PlacedPin[pins.Length];
			List<(PinSide side, float offset, float size)> occupied = new();

			for (int i = 0; i < pins.Length; i++)
			{
				if (GetFold(validFolds, pins[i].ID) != null) continue;
				int oldIndex = PinLayoutHelper.IndexOfPin(chip, pins[i].ID);
				result[i] = new PlacedPin(oldPlacements[oldIndex], GetNumberLabel(pins[i].ID));
				occupied.Add((oldPlacements[oldIndex].Side, oldPlacements[oldIndex].EdgeOffset, GetLength(pins[i])));
			}

			for (int i = 0; i < pins.Length; i++)
			{
				int[] fold = GetFold(validFolds, pins[i].ID);
				if (fold == null) continue;

				PinLayoutHelper.PinPlacement[] members = fold.Select(id => oldPlacements[PinLayoutHelper.IndexOfPin(chip, id)]).ToArray();
				PinSide side = members.GroupBy(m => m.Side).OrderByDescending(g => g.Count()).First().Key;
				float[] offsets = members.Where(m => m.Side == side).Select(m => m.EdgeOffset).ToArray();
				float offset = FindFreeOffset(side, offsets[0] + GridHelper.SnapToGrid(offsets.Average() - offsets[0]), GetLength(pins[i]));
				result[i] = new PlacedPin(new PinLayoutHelper.PinPlacement(side, offset), null);
				occupied.Add((side, offset, GetLength(pins[i])));
			}

			return result;

			string GetNumberLabel(int pinID) => GetFold(validFolds, pinID) != null ? null : oldNumbers[PinLayoutHelper.IndexOfPin(chip, pinID)].ToString();

			static float GetLength(PinDescription pin) => PinLayoutHelper.PinCellCount(pin.BitCount) * DrawSettings.GridSize;

			// Get the closest place where the pin doesn't overlap any others (or the ideal one, if there's no space anywhere)
			float FindFreeOffset(PinSide side, float idealOffset, float length)
			{
				float maxOffset = ((PinLayoutHelper.IsVerticalEdge(side) ? chip.Size.y : chip.Size.x) - length) / 2 + 0.001f;

				for (int step = 0; step * DrawSettings.GridSize <= maxOffset * 2; step++)
				{
					foreach (int direction in new[] { 1, -1 })
					{
						float offset = idealOffset + step * direction * DrawSettings.GridSize;
						if (step > 0 && Mathf.Abs(offset) > maxOffset) continue;
						if (!occupied.Any(o => o.side == side && Mathf.Abs(o.offset - offset) < (o.size + length) / 2 - 0.001f)) return offset;
					}
				}

				return idealOffset;
			}
		}
	}
}
