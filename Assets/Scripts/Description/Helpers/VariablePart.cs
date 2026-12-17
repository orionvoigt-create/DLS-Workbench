using System;

namespace DLS.Description
{
	// Input/output pins, buses, splitters, mergers and RAMs exist with any number of bits. There are far too many of those to list them all in the library,
	// so instead they're identified by their name (such as "8-1BIT") and created when needed.
	public readonly struct VariablePart
	{
		public const int MaxBitCount = 32;

		const string BusPrefix = "BUS-";
		const string BusTerminusPrefix = "BUS-TERMINUS-";
		const string InputPrefix = "IN-";
		const string OutputPrefix = "OUT-";
		const string TwoWayPrefix = "I/O-";
		const string ConversionSuffix = "BIT";

		public readonly ChipType Type;
		public readonly int BitCount;
		public readonly int AddressBitCount; // (only for a RAM)
		public readonly int BitsPerLeg; // the legs of a splitter or merger are the pins on the side that has several of them
		public readonly bool IsInput; // (a two-way pin is both an input and an output)
		public readonly bool IsOutput;

		VariablePart(ChipType type, int bitCount, int bitsPerLeg = 0, bool isInput = false, bool isOutput = false, int addressBitCount = 0)
		{
			Type = type;
			BitCount = bitCount;
			BitsPerLeg = bitsPerLeg;
			IsInput = isInput;
			IsOutput = isOutput;
			AddressBitCount = addressBitCount;
		}

		public static VariablePart Split(int bitCount, int bitsPerLeg) => new(ChipType.Split, bitCount, bitsPerLeg);
		public static VariablePart Merge(int bitsPerLeg, int bitCount) => new(ChipType.Merge, bitCount, bitsPerLeg);
		public static VariablePart Bus(int bitCount) => new(ChipType.Bus, bitCount);
		public static VariablePart BusTerminus(int bitCount) => new(ChipType.BusTerminus, bitCount);
		public static VariablePart Pin(int bitCount, bool isInput, bool isOutput) => new(ChipType.Pin, bitCount, 0, isInput, isOutput);

		public static VariablePart Ram(int addressBitCount, int bitCount) => new(ChipType.Ram, bitCount, addressBitCount: addressBitCount);

		public VariablePart WithSize(int bitCount, int bitsPerLeg) => new(Type, bitCount, bitsPerLeg, IsInput, IsOutput, AddressBitCount);

		public bool IsConversion => Type is ChipType.Split or ChipType.Merge;
		public bool IsRam => Type == ChipType.Ram;
		public bool IsValid => IsValidBitCount(BitCount) && (!IsConversion || (BitsPerLeg >= 1 && BitsPerLeg < BitCount)) && (!IsRam || RamSize.IsValid);
		public RamSize RamSize => new(AddressBitCount, BitCount);

		public string Name => Type switch
		{
			ChipType.Split => $"{BitCount}-{BitsPerLeg}{ConversionSuffix}",
			ChipType.Merge => $"{BitsPerLeg}-{BitCount}{ConversionSuffix}",
			ChipType.Bus => BusPrefix + BitCount,
			ChipType.BusTerminus => BusTerminusPrefix + BitCount,
			ChipType.Pin => (IsInput && IsOutput ? TwoWayPrefix : IsInput ? InputPrefix : OutputPrefix) + BitCount,
			ChipType.Ram => RamSize.Name,
			_ => throw new Exception("Not a part with a variable number of bits: " + Type)
		};

		// Number of bits of each leg, starting with the highest bits. If the bits can't be split up evenly, then the first leg has fewer of them
		public int[] GetLegSizes()
		{
			int[] sizes = new int[(BitCount + BitsPerLeg - 1) / BitsPerLeg];
			Array.Fill(sizes, BitsPerLeg);
			sizes[0] = BitCount - BitsPerLeg * (sizes.Length - 1);
			return sizes;
		}

		public static bool TryParse(string name, out VariablePart part)
		{
			part = default;
			if (name == null) return false;

			if (TryParseNumber(BusTerminusPrefix, out int bitCount)) part = BusTerminus(bitCount);
			else if (TryParseNumber(BusPrefix, out bitCount)) part = Bus(bitCount);
			else if (TryParseNumber(InputPrefix, out bitCount)) part = Pin(bitCount, true, false);
			else if (TryParseNumber(OutputPrefix, out bitCount)) part = Pin(bitCount, false, true);
			else if (TryParseNumber(TwoWayPrefix, out bitCount)) part = Pin(bitCount, true, true);
			else if (RamSize.TryParse(name, out RamSize size)) part = Ram(size.AddressBitCount, size.BitCount);
			else if (name.EndsWith(ConversionSuffix, ChipDescription.NameComparison))
			{
				string[] numbers = name.Substring(0, name.Length - ConversionSuffix.Length).Split('-');
				if (numbers.Length != 2 || !TryParseBitCount(numbers[0], out int from) || !TryParseBitCount(numbers[1], out int to)) return false;
				part = from > to ? Split(from, to) : Merge(from, to);
			}
			else return false;

			return part.IsValid;

			bool TryParseNumber(string prefix, out int number)
			{
				number = 0;
				return name.StartsWith(prefix, ChipDescription.NameComparison) && TryParseBitCount(name.Substring(prefix.Length), out number);
			}
		}

		static bool TryParseBitCount(string text, out int bitCount)
		{
			// (must be written in the same way as in the name of the part)
			return int.TryParse(text, out bitCount) && IsValidBitCount(bitCount) && text == bitCount.ToString();
		}

		public static bool IsValidBitCount(int bitCount) => bitCount is >= 1 and <= MaxBitCount;
	}
}
