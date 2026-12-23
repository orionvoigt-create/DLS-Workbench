using System.Collections.Generic;

namespace DLS.Description
{
	public static class ChipTypeHelper
	{
		const string mulSymbol = "\u00d7";

		static readonly Dictionary<ChipType, string> Names = new()
		{
			// ---- Basic Chips ----
			{ ChipType.Nand, "NAND" },
			{ ChipType.Clock, "CLOCK" },
			{ ChipType.Pulse, "PULSE" },
			{ ChipType.TriStateBuffer, "3-STATE BUFFER" },
			{ ChipType.Constant_1, "ALWAYS 1" },
			{ ChipType.Constant_0, "ALWAYS 0" },
			// ---- Memory ----
			{ ChipType.dev_Ram_8Bit, "dev.RAM-8" },
			{ ChipType.Rom_256x16, $"ROM 256{mulSymbol}16" },
			// ---- Displays -----
			{ ChipType.DisplayRGB, "RGB DISPLAY" },
			{ ChipType.DisplayDot, "DOT DISPLAY" },
			{ ChipType.SevenSegmentDisplay, "7-SEGMENT" },
			{ ChipType.HexDisplay, "HEX DISPLAY" },
			{ ChipType.DisplayLED, "LED" },
			{ ChipType.LedBar, "LED BAR" },
			{ ChipType.TextScreen, "TEXT SCREEN" },
			{ ChipType.Dice, "DICE" },
			{ ChipType.Switches, "SWITCHES" },
			{ ChipType.Dial, "DIAL" },
			{ ChipType.NumberPad, "NUMBER PAD" },

			{ ChipType.Buzzer, "BUZZER" },

			// ---- Not really chips (but convenient to treat them as such anyway) ----

			// ---- Inputs/Outputs ----
			{ ChipType.Pin, "PIN" },
			{ ChipType.Button, "BUTTON" },
			{ ChipType.Key, "KEY" }
		};

		// Get name of a part that only exists in a single version (for others, see VariablePart)
		public static string GetName(ChipType type) => Names[type];

		public static bool IsBusType(ChipType type) => IsBusOriginType(type) || IsBusTerminusType(type);

		public static bool IsBusOriginType(ChipType type) => type == ChipType.Bus;

		public static bool IsBusTerminusType(ChipType type) => type == ChipType.BusTerminus;

		// Chips that split a signal up into its bits, or put bits together
		public static bool IsConversionType(ChipType type) => type is ChipType.Split or ChipType.Merge;

		public static bool IsConstantType(ChipType type) => type is ChipType.Constant_1 or ChipType.Constant_0;

		public static bool IsRomType(ChipType type) => type == ChipType.Rom_256x16;

		// Parts that the player sets with the mouse where they're placed (SWITCHES, DIAL, NUMBER PAD)
		public static bool IsPanelPartType(ChipType type) => type is ChipType.Switches or ChipType.Dial or ChipType.NumberPad;

		// Input/output pins are represented as chips for convenience, but aren't really chips
		public static bool IsPinType(ChipType type) => type is ChipType.Pin or ChipType.Button;
	}
}
