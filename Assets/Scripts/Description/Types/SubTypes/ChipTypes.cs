namespace DLS.Description
{
	public enum ChipType
	{
		Custom,

		// ---- Basic Chips ----
		Nand,
		TriStateBuffer,
		Clock,
		Pulse,

		// ---- Memory ----
		dev_Ram_8Bit,
		Rom_256x16,
		Ram, // (with any number of rows and bits, see RamSize)

		// ---- Displays ----
		SevenSegmentDisplay,
		HexDisplay,
		DisplayRGB,
		DisplayDot,
		DisplayLED,

		// ---- Merge / Split ---- (with any number of bits, see VariablePart)
		Merge,
		Split,

		// ---- In / Out Pins ----
		Pin, // (input, output, or two-way, with any number of bits)
		Button,
		Key,

		// ---- Buses ---- (with any number of bits)
		Bus,
		BusTerminus,

		// ---- Audio ----
		Buzzer,

		// ---- Constants ----
		Constant_1,
		Constant_0,

		// ---- Added in DLS Workbench 1.9.0 (new types go at the end, since the numbers are saved) ----
		Switches, // 8 switches, one 8-bit output
		Dial, // turned with the mouse, one 8-bit output
		NumberPad, // keys 0 to 9 and C, one 8-bit output
		LedBar, // 8 LEDs, one 8-bit input
		Dice, // a random 8-bit number each time the clock turns on
		TextScreen // 20 lines of 40 letters
	}
}