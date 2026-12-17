namespace DLS.Description
{
	// A RAM can have any number of rows (as long as it's a power of two), and any number of bits in each of them. This is part of its name, for example "RAM 256×8" or "RAM 64K×8".
	public readonly struct RamSize
	{
		public const int MinAddressBitCount = 1;
		public const int MaxAddressBitCount = 16;

		const string NamePrefix = "RAM ";
		const char Separator = '\u00d7';

		public readonly int AddressBitCount;
		public readonly int BitCount; // in each row

		public RamSize(int addressBitCount, int bitCount)
		{
			AddressBitCount = addressBitCount;
			BitCount = bitCount;
		}

		public int NumRows => 1 << AddressBitCount;
		public bool IsValid => AddressBitCount is >= MinAddressBitCount and <= MaxAddressBitCount && VariablePart.IsValidBitCount(BitCount);
		public string Name => NamePrefix + FormatRowCount(AddressBitCount) + Separator + BitCount;

		public static string FormatRowCount(int addressBitCount) => addressBitCount >= 10 ? (1 << (addressBitCount - 10)) + "K" : (1 << addressBitCount).ToString();

		// The player can't type that sign, so accept a regular x as well
		public static string WithMultiplicationSign(string name) => name.Replace('x', Separator).Replace('X', Separator);

		public static RamSize FromName(string name) => TryParse(name, out RamSize size) ? size : new RamSize(8, 8);

		public static bool TryParse(string name, out RamSize size)
		{
			size = default;
			if (name == null || !name.StartsWith(NamePrefix, ChipDescription.NameComparison)) return false;

			for (int i = MinAddressBitCount; i <= MaxAddressBitCount; i++)
			{
				string start = NamePrefix + FormatRowCount(i) + Separator;
				if (!name.StartsWith(start, ChipDescription.NameComparison) || !int.TryParse(name.Substring(start.Length), out int bitCount)) continue;
				size = new RamSize(i, bitCount);
				return size.IsValid && ChipDescription.NameMatch(size.Name, name); // (must be written in the exact same way)
			}

			return false;
		}
	}
}
