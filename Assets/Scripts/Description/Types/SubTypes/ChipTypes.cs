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

		// ---- Displays ----
		SevenSegmentDisplay,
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
		Constant_0
	}
}