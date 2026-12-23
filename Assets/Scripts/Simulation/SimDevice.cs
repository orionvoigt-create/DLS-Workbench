using System;
using DLS.Description;

namespace DLS.Simulation
{
	// A built-in part that does something more complex than working out one signal from two others
	public class SimDevice
	{
		public readonly SimChip Chip;
		public readonly ChipType Type;
		readonly int[][] inputs; // nodes of each input pin, starting with the lowest bit
		readonly int[][] outputs;
		readonly bool unknownSignals;

		bool wasClockHigh;
		double cyclePosition; // of a clock with its own speed, from 0 to 1 (it's high in the first half)

		internal int LastLoggedStep = -1; // (for REWIND)
		internal (bool wasClockHigh, double cyclePosition) GetState() => (wasClockHigh, cyclePosition);

		internal void SetState(bool wasHigh, double position)
		{
			wasClockHigh = wasHigh;
			cyclePosition = position;
			if (HasOwnSpeed) Chip.InternalState[1] = (uint)(cyclePosition * uint.MaxValue);
		}

		internal int[][] InputNodes => inputs;
		internal int[][] OutputNodes => outputs;

		public SimDevice(SimChip chip, int[][] inputs, int[][] outputs, SimSettings settings)
		{
			Chip = chip;
			Type = chip.ChipType;
			this.inputs = inputs;
			this.outputs = outputs;
			unknownSignals = settings.UnknownSignals;
			if (Type == ChipType.Clock) cyclePosition = Chip.InternalState[1] / (double)uint.MaxValue;
			wasClockHigh = ClockPinIndex >= 0 && chip.InputPins[ClockPinIndex].FirstBitHigh;
		}

		// ---- Parts that do something by themselves ----

		public static bool IsSource(ChipType type) => type is ChipType.Clock or ChipType.Key || ChipTypeHelper.IsPanelPartType(type);

		public bool UpdateSource(byte[] signals, int frame)
		{
			if (ChipTypeHelper.IsPanelPartType(Type)) return Write(signals, 0, Chip.InternalState[0] & 255, true);

			bool isHigh = Type == ChipType.Key ? SimKeyboardHelper.KeyIsHeld((char)Chip.InternalState[0]) : HasOwnSpeed ? AdvanceClock() : IsSharedClockHigh(frame);
			return SetSignal(signals, outputs[0][0], isHigh ? PinState.LogicHigh : PinState.LogicLow);
		}

		// A clock usually runs at the speed that's shared by all of them, but can also have one of its own
		public bool HasOwnSpeed => Type == ChipType.Clock && Chip.InternalState[0] > 0;
		public double OwnSpeed => ClockSpeed.ToHertz(Chip.InternalState[0]);

		static bool IsSharedClockHigh(int frame) => Simulator.stepsPerClockTransition != 0 && ((frame / Simulator.stepsPerClockTransition) & 1) == 0;

		// Will this clock (with its own speed) go high in the next step?
		public bool GoesHighNext { get; private set; }

		bool AdvanceClock()
		{
			const double tolerance = 1e-9; // (for rounding errors)
			bool isHigh = cyclePosition < 0.5 - tolerance;

			SimHistory.LogDevice(this);
			cyclePosition += Math.Min(0.5, OwnSpeed / Math.Max(1, Simulator.StepsPerSecond));
			if (cyclePosition >= 1 - tolerance) cyclePosition = Math.Max(0, cyclePosition - 1);

			GoesHighNext = !isHigh && cyclePosition < 0.5 - tolerance;
			Chip.InternalState[1] = (uint)(cyclePosition * uint.MaxValue);
			return isHigh;
		}

		// ---- All other parts ----

		int ClockPinIndex => Type switch
		{
			ChipType.Ram => Chip.InputPins.Length - Chip.NumFoldedInputs - 1,
			ChipType.dev_Ram_8Bit => 4,
			ChipType.DisplayRGB => 7,
			ChipType.DisplayDot => 5,
			ChipType.Dice => 0,
			ChipType.TextScreen => 3,
			_ => -1
		};

		// Work out the outputs from the inputs. Returns true if anything has changed (and may continue to do so)
		public bool Update(byte[] signals)
		{
			switch (Type)
			{
				case ChipType.Rom_256x16: return UpdateRom(signals);
				case ChipType.Ram: return UpdateRam(signals);
				case ChipType.dev_Ram_8Bit: return UpdateRamWithReset(signals);
				case ChipType.DisplayRGB: return UpdateDisplay(signals, 4, 5, 6);
				case ChipType.DisplayDot: return UpdateDisplay(signals, 2, 3, 4);
				case ChipType.Pulse: return UpdatePulse(signals);
				case ChipType.Dice: return UpdateDice(signals);
				case ChipType.TextScreen: return UpdateTextScreen(signals);
				default: return false;
			}
		}

		bool UpdateRom(byte[] signals)
		{
			const uint byteMask = 0b11111111;
			bool isKnown = TryRead(signals, 0, out uint address);
			uint data = Chip.InternalState[address];
			return Write(signals, 0, (data >> 8) & byteMask, isKnown) | Write(signals, 1, data & byteMask, isKnown);
		}

		// Pins: data (one for each bit), address (one for each bit), write enable, clock. All of them start with the highest bit
		bool UpdateRam(byte[] signals)
		{
			RamSize size = Chip.RamSize;
			int writePin = size.BitCount + size.AddressBitCount;
			bool isAddressKnown = TryReadPins(signals, size.BitCount, size.AddressBitCount, out uint address, out _);

			if (IsRisingEdge(signals, writePin + 1) && signals[inputs[writePin][0]] != PinState.LogicLow)
			{
				bool isWriteKnown = signals[inputs[writePin][0]] == PinState.LogicHigh;
				if (isAddressKnown && (isWriteKnown || unknownSignals))
				{
					bool isDataKnown = TryReadPins(signals, 0, size.BitCount, out uint data, out uint unknownBits);
					if (!isWriteKnown) unknownBits = PinState.GetBitMask(size.BitCount);
					Keep(Chip.InternalState, (int)address, data);
					if (Chip.UnknownMemory != null || !isDataKnown || !isWriteKnown)
					{
						if (Chip.UnknownMemory == null)
						{
							if (SimHistory.Recording) SimHistory.LogUnknownMemory(Chip);
							Chip.UnknownMemory = new uint[size.NumRows];
						}

						Keep(Chip.UnknownMemory, (int)address, unknownBits);
					}
				}
			}

			uint stored = Chip.InternalState[address];
			uint unknown = !isAddressKnown ? uint.MaxValue : Chip.UnknownMemory?[address] ?? 0;
			bool hasChanged = false;

			for (int i = 0; i < size.BitCount; i++)
			{
				int bit = size.BitCount - i - 1;
				int signal = ((unknown >> bit) & 1) != 0 ? PinState.LogicUnknown : (int)((stored >> bit) & 1);
				hasChanged |= SetSignal(signals, outputs[i][0], signal);
			}

			return hasChanged;
		}

		bool UpdateRamWithReset(byte[] signals)
		{
			uint[] memory = Chip.InternalState;
			bool isAddressKnown = TryRead(signals, 0, out uint address);

			if (IsRisingEdge(signals, 4))
			{
				if (IsHigh(signals, 3)) ClearKept(memory, 0, memory.Length);
				else if (IsHigh(signals, 2) && isAddressKnown)
				{
					TryRead(signals, 1, out uint data);
					Keep(memory, (int)address, data);
				}
			}

			return Write(signals, 0, memory[address], isAddressKnown);
		}

		// Anything that's written to a display only shows up once the refresh pin is turned on (until then, it's kept in the second half of the memory)
		bool UpdateDisplay(byte[] signals, int resetPin, int writePin, int refreshPin)
		{
			const int numPixels = 256;
			uint[] memory = Chip.InternalState;
			TryRead(signals, 0, out uint address);

			if (IsRisingEdge(signals, refreshPin + 1))
			{
				if (IsHigh(signals, resetPin)) ClearKept(memory, numPixels, numPixels);
				else if (IsHigh(signals, writePin))
				{
					uint pixel = 0;
					for (int i = resetPin - 1; i > 0; i--)
					{
						TryRead(signals, i, out uint value);
						pixel = (pixel << 4) | value;
					}

					Keep(memory, (int)address + numPixels, pixel);
				}

				if (IsHigh(signals, refreshPin))
				{
					if (SimHistory.Recording) SimHistory.LogRange(memory, 0, numPixels);
					Array.Copy(memory, numPixels, memory, 0, numPixels);
				}
			}

			bool hasChanged = false;
			for (int i = 0; i < outputs.Length; i++) hasChanged |= Write(signals, i, memory[address] >> (i * 4), true);
			return hasChanged;
		}

		// A new number each time the clock turns on. The generator's state is kept (and logged), so going back gives the same numbers again.
		bool UpdateDice(byte[] signals)
		{
			uint[] state = Chip.InternalState;
			if (IsRisingEdge(signals, 0))
			{
				uint seed = state[1];
				uint value = NextRandom(ref seed) & 255;
				Keep(state, 1, seed);
				Keep(state, 0, value);
			}

			return Write(signals, 0, state[0], true);
		}

		public static uint NextRandom(ref uint seed)
		{
			// xorshift32
			seed ^= seed << 13;
			seed ^= seed >> 17;
			seed ^= seed << 5;
			return seed >> 8;
		}

		// Pins: CHAR (8 bits), WRITE, CLEAR, CLK
		bool UpdateTextScreen(byte[] signals)
		{
			if (!IsRisingEdge(signals, 3)) return false;
			uint[] cells = Chip.InternalState;

			if (IsHigh(signals, 2)) ClearScreen(cells);
			else if (IsHigh(signals, 1) && TryRead(signals, 0, out uint c))
			{
				int cursor = (int)cells[TextScreen.CursorIndex];
				if (c == TextScreen.ClearScreen) ClearScreen(cells);
				else if (c == TextScreen.NewLine) MoveCursor(cells, (cursor / TextScreen.Columns + 1) * TextScreen.Columns);
				else if (c == TextScreen.Backspace)
				{
					if (cursor > 0)
					{
						Keep(cells, cursor - 1, 0);
						Keep(cells, TextScreen.CursorIndex, (uint)(cursor - 1));
					}
				}
				else if (c >= 32)
				{
					Keep(cells, cursor, c);
					MoveCursor(cells, cursor + 1);
				}
			}

			return false;

			static void ClearScreen(uint[] cells)
			{
				ClearKept(cells, 0, TextScreen.NumCells);
				Keep(cells, TextScreen.CursorIndex, 0);
			}

			// Past the last line, everything moves up a line
			static void MoveCursor(uint[] cells, int cursor)
			{
				if (cursor >= TextScreen.NumCells)
				{
					if (SimHistory.Recording) SimHistory.LogRange(cells, 0, TextScreen.NumCells);
					Array.Copy(cells, TextScreen.Columns, cells, 0, TextScreen.NumCells - TextScreen.Columns);
					Array.Clear(cells, TextScreen.NumCells - TextScreen.Columns, TextScreen.Columns);
					cursor -= TextScreen.Columns;
				}

				Keep(cells, TextScreen.CursorIndex, (uint)cursor);
			}
		}

		bool UpdatePulse(byte[] signals)
		{
			const int durationIndex = 0, stepsRemainingIndex = 1, inputOldIndex = 2;
			uint[] state = Chip.InternalState;
			int input = signals[inputs[0][0]];
			bool isInputHigh = input == PinState.LogicHigh;

			if (state[stepsRemainingIndex] == 0 && isInputHigh && state[inputOldIndex] == 0) Keep(state, stepsRemainingIndex, state[durationIndex]);
			Keep(state, inputOldIndex, isInputHigh ? 1u : 0);

			bool isOn = state[stepsRemainingIndex] > 0;
			if (isOn) Keep(state, stepsRemainingIndex, state[stepsRemainingIndex] - 1);

			int output = isOn ? PinState.LogicHigh : input > PinState.LogicHigh ? input : PinState.LogicLow;
			return SetSignal(signals, outputs[0][0], output) | isOn;
		}

		public void PlaySound(byte[] signals, SimAudio audio)
		{
			TryRead(signals, 0, out uint frequency);
			TryRead(signals, 1, out uint volume);
			audio.RegisterNote((int)frequency, volume);
		}

		// ---- Helpers ----

		// Change something that the part keeps (so that REWIND can undo it)
		static void Keep(uint[] memory, int index, uint value)
		{
			if (memory[index] == value) return;
			if (SimHistory.Recording) SimHistory.LogValue(memory, index);
			memory[index] = value;
		}

		static void ClearKept(uint[] memory, int start, int count)
		{
			if (SimHistory.Recording) SimHistory.LogRange(memory, start, count);
			Array.Clear(memory, start, count);
		}

		bool IsHigh(byte[] signals, int pinIndex) => signals[inputs[pinIndex][0]] == PinState.LogicHigh;

		bool IsRisingEdge(byte[] signals, int clockPinIndex)
		{
			bool isClockHigh = IsHigh(signals, clockPinIndex);
			bool isRisingEdge = isClockHigh && !wasClockHigh;
			if (isClockHigh != wasClockHigh) SimHistory.LogDevice(this);
			wasClockHigh = isClockHigh;
			return isRisingEdge;
		}

		// Get the number on a pin, with any unknown bits being zero. Returns false if there are some
		bool TryRead(byte[] signals, int pinIndex, out uint value)
		{
			int[] nodes = inputs[pinIndex];
			int unknownBits = 0;
			value = 0;

			for (int i = nodes.Length - 1; i >= 0; i--)
			{
				int signal = signals[nodes[i]];
				unknownBits |= signal & 2;
				value = (value << 1) | (uint)(signal == PinState.LogicHigh ? 1 : 0);
			}

			return unknownBits == 0 || !unknownSignals;
		}

		// Get the number on several pins with a single bit each, starting with the highest one
		bool TryReadPins(byte[] signals, int firstPin, int count, out uint value, out uint unknownBits)
		{
			value = 0;
			unknownBits = 0;

			for (int i = firstPin; i < firstPin + count; i++)
			{
				int signal = signals[inputs[i][0]];
				value = (value << 1) | (uint)(signal == PinState.LogicHigh ? 1 : 0);
				unknownBits = (unknownBits << 1) | (uint)(signal >> 1);
			}

			if (!unknownSignals) unknownBits = 0;
			return unknownBits == 0;
		}

		bool Write(byte[] signals, int pinIndex, uint value, bool isKnown)
		{
			bool hasChanged = false;
			foreach (int node in outputs[pinIndex])
			{
				hasChanged |= SetSignal(signals, node, isKnown ? (int)(value & 1) : PinState.LogicUnknown);
				value >>= 1;
			}

			return hasChanged;
		}

		static bool SetSignal(byte[] signals, int node, int signal)
		{
			if (signals[node] == signal) return false;
			signals[node] = (byte)signal;
			return true;
		}
	}

	// The speed of a clock is stored as a whole number (of thousandths of a hertz)
	public static class ClockSpeed
	{
		public const double MinHertz = 0.01;
		public const double MaxHertz = 1000000;

		public static double ToHertz(uint value) => value / 1000.0;
		public static uint FromHertz(double hertz) => (uint)Math.Round(hertz * 1000);
	}
}
