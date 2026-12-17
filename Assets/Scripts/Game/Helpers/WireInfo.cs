using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Simulation;
using Seb.Vis.Text.Rendering;

namespace DLS.Game
{
	// Describes what a wire carries, where that comes from, and all of the places that it goes to (following it through splitters, mergers and buses)
	public class WireInfo
	{
		public readonly string Title;
		public readonly List<string> From = new();
		public readonly List<string> To = new();
		public readonly List<string> Shared = new(); // two-way pins

		readonly WireInstance wire;
		readonly ChipNets nets;
		ulong lastState;
		string valueString;

		public WireInfo(DevChipInstance chip, WireInstance wire)
		{
			this.wire = wire;
			nets = chip.Nets;

			string label = wire.Name ?? nets.GetNet(wire).Wires.FirstOrDefault(w => w.Name != null)?.Name;
			Title = label ?? (wire.bitCount == PinBitCount.Bit1 ? "WIRE" : $"{(int)wire.bitCount}-BIT WIRE");

			List<(PinInstance pin, int bit)> sources = new();
			List<(PinInstance pin, int bit)> targets = new();
			List<(PinInstance pin, int bit)> twoWay = new();

			for (int bit = (int)wire.bitCount - 1; bit >= 0; bit--)
			{
				Follow(wire.SourcePin, bit, true, sources, twoWay);
				Follow(wire.SourcePin, bit, false, targets, twoWay);
			}

			From.AddRange(Describe(sources));
			To.AddRange(Describe(targets));
			Shared.AddRange(Describe(twoWay));
		}

		// The info is outdated once something about the wires has changed
		public bool IsFor(WireInstance wire, DevChipInstance chip) => this.wire == wire && nets == chip.Nets;

		public string Value
		{
			get
			{
				ulong state = wire.SignalState;

				if (valueString == null || state != lastState)
				{
					valueString = CreateValueString(state, wire.bitCount);
					lastState = state;
				}

				return valueString;
			}
		}

		// (in the order of PinState.GetBitTristatedValue)
		const char DisconnectedSymbol = '-';
		const char UnknownSymbol = '?';
		static readonly string[] ValueNames = { "OFF", "ON", "NOT DRIVEN", "UNKNOWN" };
		static readonly char[] BitSymbols = { '0', '1', DisconnectedSymbol, UnknownSymbol };

		static string CreateValueString(ulong state, PinBitCount bitCount)
		{
			int numBits = (int)bitCount;
			if (bitCount == PinBitCount.Bit1) return ValueNames[PinState.GetBitTristatedValue(state, 0)];

			string binary = string.Empty;

			for (int i = numBits - 1; i >= 0; i--)
			{
				binary += BitSymbols[PinState.GetBitTristatedValue(state, i)];
				if (i % 4 == 0 && i > 0) binary += " ";
			}

			if (binary.All(c => c is DisconnectedSymbol or ' ')) return ValueNames[PinState.LogicDisconnected];
			if (binary.All(c => c is UnknownSymbol or ' ')) return ValueNames[PinState.LogicUnknown];
			if (PinState.GetUndefinedBits(state, numBits) != 0) return "BIN " + binary;
			return $"HEX {GetHexString(state, bitCount)}   DEC {PinState.GetBitStates(state)}   BIN {binary}";
		}

		// Number of digits that are needed for displaying the value of a signal
		public static int GetHexLength(PinBitCount bitCount) => ((int)bitCount + 3) / 4;

		// Short text for displaying the value of a signal ('-' means that nothing is driving it, and '?' that it's unknown)
		public static string GetHexString(ulong state, PinBitCount bitCount)
		{
			uint disconnected = PinState.GetDisconnectedBits(state, (int)bitCount);
			uint undefined = PinState.GetUndefinedBits(state, (int)bitCount);
			uint value = PinState.GetBitStates(state) & PinState.GetBitMask((int)bitCount);
			Span<char> digits = stackalloc char[GetHexLength(bitCount)];

			for (int i = digits.Length - 1; i >= 0; i--)
			{
				bool isUnknown = ((undefined ^ disconnected) & 0xF) != 0;
				digits[i] = isUnknown ? UnknownSymbol : (disconnected & 0xF) != 0 ? DisconnectedSymbol : "0123456789ABCDEF"[(int)(value & 0xF)];
				disconnected >>= 4;
				undefined >>= 4;
				value >>= 4;
			}

			return new string(digits);
		}

		// Find all pins that either send the given bit, or which receive it
		void Follow(PinInstance start, int startBit, bool toSources, List<(PinInstance pin, int bit)> result, List<(PinInstance pin, int bit)> twoWayResult)
		{
			Queue<(PinInstance pin, int bit)> queue = new();
			HashSet<(ChipNets.Net net, int bit)> visited = new();
			queue.Enqueue((start, startBit));

			while (queue.Count > 0)
			{
				(PinInstance pin, int bit) = queue.Dequeue();

				// (if the other side of a splitter isn't connected to anything, then the signal ends there)
				ChipNets.Net net = nets.GetNet(pin);
				if (net == null || !visited.Add((net, bit))) continue;

				foreach (PinInstance other in net.Pins)
				{
					if (other.IsBusPin) continue;

					if (other.IsTwoWay)
					{
						if (!twoWayResult.Contains((other, bit))) twoWayResult.Add((other, bit));
					}
					else if (other.IsSourcePin == toSources)
					{
						if (other.parent is SubChipInstance chip && ChipTypeHelper.IsConversionType(chip.ChipType)) queue.Enqueue(SignalNames.GetPinOnOtherSide(chip, other, bit));
						else if (!result.Contains((other, bit))) result.Add((other, bit));
					}
				}
			}
		}

		static IEnumerable<string> Describe(List<(PinInstance pin, int bit)> pins)
		{
			foreach (IGrouping<IMoveable, (PinInstance pin, int bit)> group in pins.GroupBy(p => p.pin.parent))
			{
				List<string> pinNames = new();

				foreach (IGrouping<PinInstance, int> pinGroup in group.GroupBy(p => p.pin, p => p.bit))
				{
					string name = string.Empty;
					if (group.Key is SubChipInstance) name = string.IsNullOrWhiteSpace(pinGroup.Key.Name) ? "PIN " + pinGroup.Key.NumberLabel : pinGroup.Key.Name;

					// Only mention individual bits if it doesn't involve the entire pin
					int[] bits = pinGroup.OrderByDescending(b => b).ToArray();

					if (bits.Length < (int)pinGroup.Key.bitCount)
					{
						bool isRange = bits.Length > 1 && bits[0] - bits[^1] == bits.Length - 1;
						string bitText = bits.Length == 1 ? "BIT " + bits[0] : isRange ? $"BITS {bits[0]}-{bits[^1]}" : "BITS " + string.Join(", ", bits);
						name = (name + " " + bitText).Trim();
					}

					if (name.Length > 0) pinNames.Add(name);
				}

				string parentText;

				if (group.Key is SubChipInstance chip)
				{
					parentText = chip.Description.Name.Replace('\n', ' ');
					if (!string.IsNullOrWhiteSpace(chip.Label)) parentText += $" \"{chip.Label}\"";
				}
				else
				{
					DevPinInstance devPin = (DevPinInstance)group.Key;
					parentText = (devPin.IsTwoWay ? "I/O " : devPin.Pin.IsSourcePin ? "INPUT " : "OUTPUT ") + devPin.Pin.Name;
				}

				if (group.Key is SubChipInstance { AllPins: { Length: 1 } }) pinNames.Clear(); // (it's clear which pin is meant)
				yield return pinNames.Count == 0 ? parentText : parentText + ": " + string.Join(", ", CombineNumberedNames(pinNames));
			}
		}

		// Shorten lists of names such as A8, A7, A6, A5 to A8-A5
		static IEnumerable<string> CombineNumberedNames(List<string> names)
		{
			for (int i = 0; i < names.Count; i++)
			{
				(string text, int number) current = SplitNumber(names[i]);
				int end = i;
				int step = 0;

				while (current.number != -1 && end + 1 < names.Count)
				{
					(string text, int number) next = SplitNumber(names[end + 1]);
					int difference = next.number - current.number;
					if (next.text != current.text || next.number == -1 || Math.Abs(difference) != 1 || (step != 0 && difference != step)) break;

					step = difference;
					current = next;
					end++;
				}

				if (end - i >= 2)
				{
					yield return names[i] + "-" + names[end];
					i = end;
				}
				else yield return names[i];
			}
		}

		static (string text, int number) SplitNumber(string name)
		{
			string plain = StyledChar.RemoveStyles(name);
			string text = plain.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
			return (text, int.TryParse(plain.Substring(text.Length), out int number) ? number : -1);
		}
	}
}
