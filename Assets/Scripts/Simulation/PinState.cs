namespace DLS.Simulation
{
	// Helper class for dealing with pin state.
	// Pin state is stored as a uint64, with format:
	// Tristate flags (most significant 32 bits) | Bit states (least significant 32 bits)
	public static class PinState
	{
		// Each bit has three possible states (tri-state logic):
		public const ushort LogicLow = 0;
		public const ushort LogicHigh = 1;
		public const ushort LogicDisconnected = 2;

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
			return (ushort)(bitState | (tri << 1)); // Combine to form tri-stated value: 0 = LOW, 1 = HIGH, 2 = DISCONNECTED
		}

		public static bool FirstBitHigh(ulong state) => (state & 1) == LogicHigh;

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

		// Combine two signals on the same wire. Where they're in conflict, the given flag decides which way it goes (high if true, otherwise low)
		public static ulong Combine(ulong a, ulong b, bool resolveConflictsHigh)
		{
			ulong or = a | b;
			ulong and = a & b;
			uint disconnectedInEither = GetTristateFlags(or);
			uint bits = (uint)(resolveConflictsHigh ? or : and);
			bits = (bits & ~disconnectedInEither) | (GetBitStates(or) & disconnectedInEither); // (disconnected bits are always zero, so this takes the other value)

			ulong state = 0;
			Set(ref state, bits, GetTristateFlags(and));
			return state;
		}

		public static void SetAllDisconnected(ref ulong state) => Set(ref state, 0, uint.MaxValue);
	}
}
