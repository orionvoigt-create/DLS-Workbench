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
					ChipType.In_1Bit,
					ChipType.In_4Bit,
					ChipType.In_8Bit,
					ChipType.In_Button,
					ChipType.Out_1Bit,
					ChipType.Out_4Bit,
					ChipType.Out_8Bit,
					ChipType.InOut_1Bit,
					ChipType.InOut_4Bit,
					ChipType.InOut_8Bit
				),
				CreateChipCollection("MERGE/SPLIT",
					ChipType.Merge_1To4Bit,
					ChipType.Merge_1To8Bit,
					ChipType.Merge_4To8Bit,
					ChipType.Split_4To1Bit,
					ChipType.Split_8To4Bit,
					ChipType.Split_8To1Bit
				),
				CreateChipCollection("BUS",
					ChipType.Bus_1Bit,
					ChipType.Bus_4Bit,
					ChipType.Bus_8Bit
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
		public static void AddMissingParts(List<ChipCollection> collections)
		{
			AddMissing(ChipType.Out_8Bit, ChipType.InOut_1Bit, ChipType.InOut_4Bit, ChipType.InOut_8Bit);
			AddMissing(ChipType.In_8Bit, ChipType.In_Button);
			AddMissing(ChipType.Nand, ChipType.Constant_1, ChipType.Constant_0);

			void AddMissing(ChipType similarPart, params ChipType[] newParts)
			{
				foreach (string partName in newParts.Select(ChipTypeHelper.GetName))
				{
					if (collections.Any(c => Contains(c, partName))) continue;
					ChipCollection folder = collections.Find(c => Contains(c, ChipTypeHelper.GetName(similarPart)));
					folder?.Chips.Add(partName); // (if there's no such folder, then the library will put it in the default one)
				}
			}

			static bool Contains(ChipCollection collection, string chipName) => collection.Chips.Any(c => ChipDescription.NameMatch(c, chipName));
		}

		static ChipCollection CreateChipCollection(string name, params ChipType[] chipTypes)
		{
			return new ChipCollection(name, chipTypes.Select(t => ChipTypeHelper.GetName(t)).ToArray());
		}
	}
}