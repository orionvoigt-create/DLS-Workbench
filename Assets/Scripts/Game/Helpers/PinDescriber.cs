using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using DLS.Description;
using Seb.Vis.Text.Rendering;

namespace DLS.Game
{
	// Suggests a description for a pin from its name, but only where the name alone makes the pin's job clear: CLK, EN, a bar for "works while off",
	// numbered bits such as D0 to D7. Names like A or Y say nothing about what the pin does, so they get nothing (null).
	public static class PinDescriber
	{
		static readonly Regex NumberedName = new(@"^([A-Z]+)(\d+)$");

		public static string Suggest(ChipDescription chip, PinDescription pin, bool isInput)
		{
			string name = Plain(pin.Name);
			if (name.Length == 0) return null;
			bool barred = IsBarred(pin.Name);
			string whileOn = barred ? "while off" : "while on";
			int bits = (int)pin.BitCount;

			switch (name)
			{
				case "CLK": case "CLOCK": case "CK": return "Clock: the chip acts on each pulse";
				case "RESET": case "RST": return $"Reset: starts the chip over {whileOn}";
				case "CLR": case "CLEAR": return $"Clear: sets the stored value to 0 {whileOn}";
				case "PRE": case "PRESET": case "SET": return $"Preset: sets the stored value to 1 {whileOn}";
				case "EN": case "ENABLE": return $"Enable: the chip only works {whileOn}";
				case "ENP": return "Count enable P: counts only while ENP and ENT are both on";
				case "ENT": return "Count enable T: counts only while ENP and ENT are both on";
				case "OE": return $"Output enable: outputs are driven only {whileOn}, else let go";
				case "CE": case "CS": return $"Chip select: the chip only responds {whileOn}";
				case "WE": return $"Write enable: new data is stored only {whileOn}";
				case "WR": case "WRITE": return isInput ? $"Write: stores the data {whileOn}" : $"Write: goes {(barred ? "off" : "on")} during a write";
				case "RD": case "READ": return isInput ? $"Read: puts the data out {whileOn}" : $"Read: goes {(barred ? "off" : "on")} during a read";
				case "LD": case "LOAD": return HasInput(chip, "D") ? $"Load: takes in the value on D {whileOn}" : $"Load: takes in a new value {whileOn}";
				case "SEL": case "SELECT": return "Select: chooses which input or output is used";
				case "CIN": return "Carry in: adds 1 more";
				case "COUT": case "CO": return "Carry out: on when the answer is too big for the outputs";
				case "OVF": case "OV": case "OVERFLOW": return "Overflow: on when a signed answer is out of range";
				case "NEG": case "NEGATIVE": return "Negative: on when the answer's highest bit is on";
				case "ZERO": return "Zero: on when the answer is 0";
				case "RCO": return "Ripple carry out: on at the highest count, to chain counters";
				case "INT": case "IRQ": return "Interrupt: asks for the interrupt code to run" + (barred ? " (while off)" : "");
				case "VCC": return "Power: keep this on";
				case "GND": return "Ground: keep this off";
				case "SUB": return "Subtract: on gives A - B instead of A + B";
			}

			// Numbered bits of a bigger number (D0 to D7)
			Match match = NumberedName.Match(name);
			if (match.Success)
			{
				string baseName = match.Groups[1].Value;
				int bit = int.Parse(match.Groups[2].Value);
				List<int> siblings = (isInput ? chip.InputPins : chip.OutputPins).Select(p => NumberedName.Match(Plain(p.Name))).Where(m => m.Success && m.Groups[1].Value == baseName).Select(m => int.Parse(m.Groups[2].Value)).ToList();
				if (siblings.Count >= 2)
				{
					string end = bit == siblings.Min() ? " (the lowest)" : bit == siblings.Max() ? " (the highest)" : "";
					return $"Bit {bit} of {baseName}{end}";
				}
			}

			// The usual names of a chip that remembers one bit
			if (bits == 1)
			{
				if (isInput && name == "D" && !barred && HasOutput(chip, "Q")) return "Data: the value to store";
				if (!isInput && name == "Q") return barred ? "The opposite of Q" : "The stored value";
				if (!isInput && name is "QN" or "NQ" or "QBAR") return "The opposite of Q";
				if (isInput && name == "J" && HasInput(chip, "K")) return "Sets Q to 1 on the clock (with K on too: switches it over)";
				if (isInput && name == "K" && HasInput(chip, "J")) return "Sets Q to 0 on the clock (with J on too: switches it over)";
			}

			// A wide pin says at least how big a number it carries
			if (bits > 1) return $"{(bits is 8 or 11 or 18 || bits / 10 == 8 ? "An" : "A")} {bits}-bit value";
			return null;
		}

		// The name without styles, in capitals and without spaces
		public static string Plain(string name) => string.IsNullOrEmpty(name) ? string.Empty : StyledChar.RemoveStyles(name).Replace(" ", "").ToUpperInvariant();

		// Every letter has a bar over it: the pin does its job while it's off
		public static bool IsBarred(string name)
		{
			bool any = false;
			foreach (char c in name ?? string.Empty)
			{
				char plain = StyledChar.Parse(c, out CharStyle style);
				if (!char.IsLetter(plain)) continue;
				if ((style & CharStyle.Bar) == 0) return false;
				any = true;
			}

			return any;
		}

		static bool HasInput(ChipDescription chip, string plainName) => chip.InputPins.Any(p => Plain(p.Name) == plainName || NumberedName.Match(Plain(p.Name)) is { Success: true } m && m.Groups[1].Value == plainName);
		static bool HasOutput(ChipDescription chip, string plainName) => chip.OutputPins.Any(p => Plain(p.Name) == plainName);
	}
}
