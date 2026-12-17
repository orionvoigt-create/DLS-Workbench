namespace DLS.Simulation
{
	// Helper class for dealing with pin state.
	// Pin state is stored as a uint64, with format:
	// Tristate flags (most significant 32 bits) | Bit states (least significant 32 bits)
	public static class PinState
	{
		// Each bit has four possible states. A wire is disconnected if nothing is sending a signal to it. A gate that needs to know such a signal can't tell what its result is, which makes that one unknown.
		public const byte LogicLow = 0;
		public const byte LogicHigh = 1;
		public const byte LogicDisconnected = 2;
		public const byte LogicUnknown = 3;

		public const int MaxBitCount = 32;
		const int FlagShift = 32;

		// Mask for single bit value (bit state, and tristate flag)
		public const ulong SingleBitMask = 1 | (1ul << FlagShift);

		public static uint GetBitStates(ulong state) => (uint)state;
		public static uint GetTristateFlags(ulong state) => (uint)(state >> FlagShift);

		public static void Set(ref ulong state, uint bitStates, uint tristateFlags)
		{
			state = bitStates | ((ulong)tristateFlags << FlagShift);
		}

		public static void Set(ref ulong state, ulong other) => state = other;

		public static ushort GetBitTristatedValue(ulong state, int bitIndex)
		{
			uint bitState = (GetBitStates(state) >> bitIndex) & 1;
			uint tri = (GetTristateFlags(state) >> bitIndex) & 1;
			return (ushort)(bitState | (tri << 1)); // Combine to form tri-stated value: 0 = LOW, 1 = HIGH, 2 = DISCONNECTED, 3 = UNKNOWN
		}

		public static ulong FromTristatedValue(int value) => (ulong)(value & 1) | ((ulong)(value >> 1) << FlagShift);

		// Get all bits whose state isn't known, either because they're disconnected or because they depend on something that is
		public static uint GetUndefinedBits(ulong state, int numBits) => GetTristateFlags(state) & GetBitMask(numBits);
		public static uint GetDisconnectedBits(ulong state, int numBits) => GetTristateFlags(state) & ~GetBitStates(state) & GetBitMask(numBits);

		public static bool FirstBitHigh(ulong state) => (state & SingleBitMask) == LogicHigh;

		// Mask for the given number of bits (without the corresponding tristate flags)
		public static uint GetBitMask(int numBits) => (uint)((1ul << numBits) - 1);

		// Get part of a state, starting at the given bit. The result starts at the first bit, with all bits that aren't part of it being zero.
		// (To put it back to where it was, it can simply be shifted.)
		public static ulong GetBits(ulong state, int lowestBit, int numBits)
		{
			ulong mask = GetBitMask(numBits);
			return (state >> lowestBit) & (mask | (mask << FlagShift));
		}

		// Combine the states of several groups of bits into a single one (with the first bit of each group starting at the given place)
		public static ulong PlaceBits(ulong state, int numBits, int lowestBit) => GetBits(state, 0, numBits) << lowestBit;

		public static void Toggle(ref ulong state, int bitIndex)
		{
			// Clear tristate flags (can't be disconnected if toggling as only input dev pins are allowed)
			Set(ref state, GetBitStates(state) ^ (1u << bitIndex), 0);
		}

		public static void SetAllDisconnected(ref ulong state) => Set(ref state, 0, uint.MaxValue);
	}
}
