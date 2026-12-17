using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;

namespace DLS.Game
{
	public static class BuiltinCollectionCreator
	{
		public static StarredItem[] GetDefaultStarredList()
		{
			return new StarredItem[]
			{
				new("IN/OUT", true),
				new(ChipTypeHelper.GetName(ChipType.Nand), false)
			};
		}

		public static ChipCollection[] CreateDefaultChipCollections()
		{
			return new[]
			{
				CreateChipCollection("BASIC",
					ChipType.Nand,
					ChipType.Clock,
					ChipType.Pulse,
					ChipType.Key,
					ChipType.TriStateBuffer,
					ChipType.Constant_1,
					ChipType.Constant_0
				),
				CreateChipCollection("IN/OUT",
					ChipType.Pin,
					ChipType.Button
				),
				CreateChipCollection("MERGE/SPLIT",
					VariablePart.Merge(1, 4),
					VariablePart.Merge(1, 8),
					VariablePart.Merge(4, 8),
					VariablePart.Split(4, 1),
					VariablePart.Split(8, 4),
					VariablePart.Split(8, 1)
				),
				CreateChipCollection("BUS",
					VariablePart.Bus(1),
					VariablePart.Bus(4),
					VariablePart.Bus(8)
				),
				CreateChipCollection("DISPLAY",
					ChipType.SevenSegmentDisplay,
					ChipType.DisplayDot,
					ChipType.DisplayRGB,
					ChipType.DisplayLED
				),
				CreateChipCollection("MEMORY",
					ChipType.Rom_256x16
				)
			};
		}

		// Some parts didn't exist yet when older projects were created, so add them to the folder where the parts that are most similar to them are
		public static void AddMissingParts(List<ChipCollection> collections, string pinName)
		{
			AddMissing(pinName, ChipType.Button);
			AddMissing(ChipTypeHelper.GetName(ChipType.Nand), ChipType.Constant_1, ChipType.Constant_0);

			void AddMissing(string similarPart, params ChipType[] newParts)
			{
				foreach (string partName in newParts.Select(ChipTypeHelper.GetName))
				{
					if (collections.Any(c => Contains(c, partName))) continue;
					ChipCollection folder = collections.Find(c => Contains(c, similarPart));
					folder?.Chips.Add(partName); // (if there's no such folder, then the library will put it in the default one)
				}
			}

			static bool Contains(ChipCollection collection, string chipName) => collection.Chips.Any(c => ChipDescription.NameMatch(c, chipName));
		}

		// There used to be a separate part for each type of input/output pin. Now there's just a single one, which goes to where the first of the old ones was
		public static void MergePins(ProjectDescription project, string pinName)
		{
			string[] customChipNames = project.AllCustomChipNames ?? Array.Empty<string>();
			bool isInFolder = project.ChipCollections.Any(c => c.Chips.Any(IsPin));
			bool isStarred = project.StarredList.Any(s => !s.IsCollection && IsPin(s.Name));

			foreach (ChipCollection folder in project.ChipCollections)
			{
				int index = folder.Chips.FindIndex(IsOldPin);
				if (index == -1) continue;

				if (!isInFolder) folder.Chips.Insert(index, pinName);
				isInFolder = true;
				folder.Chips.RemoveAll(IsOldPin);
			}

			int starIndex = project.StarredList.FindIndex(IsOldStar);
			if (starIndex == -1) return;
			if (!isStarred) project.StarredList.Insert(starIndex, new StarredItem(pinName, false));
			project.StarredList.RemoveAll(IsOldStar);

			bool IsPin(string name) => ChipDescription.NameMatch(name, pinName);
			bool IsOldStar(StarredItem item) => !item.IsCollection && IsOldPin(item.Name);

			bool IsOldPin(string name)
			{
				if (IsPin(name) || customChipNames.Contains(name, ChipDescription.NameComparer)) return false;
				if (BuiltinChipCreator.PossiblePinNames.Contains(name, ChipDescription.NameComparer)) return true;
				return VariablePart.TryParse(name, out VariablePart part) && part.Type == ChipType.Pin;
			}
		}

		static ChipCollection CreateChipCollection(string name, params ChipType[] chipTypes)
		{
			return new ChipCollection(name, chipTypes.Select(t => ChipTypeHelper.GetName(t)).ToArray());
		}

		static ChipCollection CreateChipCollection(string name, params VariablePart[] parts)
		{
			return new ChipCollection(name, parts.Select(p => p.Name).ToArray());
		}
	}
}