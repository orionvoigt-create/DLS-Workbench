namespace DLS.Simulation
{
	// Connects several pins of a chip (which are used by everything inside of it) with the single wide pin that they've been folded into (which is used on the outside).
	// Two-way pins have one of these for each of their halves.
	public class SimFold
	{
		public readonly SimPin WidePin;
		public readonly SimPin[] Pins; // starting with the highest bits
		public readonly int[] LowestBits; // place of each pin's first bit in the wide pin

		public SimFold(SimPin widePin, SimPin[] pins)
		{
			WidePin = widePin;
			Pins = pins;
			LowestBits = new int[pins.Length];

			for (int i = pins.Length - 2; i >= 0; i--) LowestBits[i] = LowestBits[i + 1] + pins[i + 1].BitCount;

			if (widePin.OtherHalf == null) return;
			widePin.SetFold(this);
			foreach (SimPin pin in pins) pin.SetFold(this);
		}

		// Pass on the state of the wide pin to the others
		public void Spread()
		{
			for (int i = 0; i < Pins.Length; i++) Pins[i].State = PinState.GetBits(WidePin.State, LowestBits[i], Pins[i].BitCount);
		}

		// Combine the states of the pins into that of the wide one
		public void Collect()
		{
			ulong state = 0;
			for (int i = 0; i < Pins.Length; i++) state |= PinState.PlaceBits(Pins[i].State, Pins[i].BitCount, LowestBits[i]);
			WidePin.State = state;
		}
	}
}
