using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using Seb.Vis.Text.Rendering;

namespace DLS.Game
{
	// Finds names for the individual bits of input/output pins and of splitters/mergers, by following the wires to the first pin that has a proper name.
	public class SignalNames
	{
		readonly ChipNets nets;
		readonly Dictionary<PinInstance, string[]> bitNames = new();
		readonly Dictionary<SubChipInstance, string[]> legNames = new();

		// Pins that are waiting to be visited, and the nets that have been already (just here to avoid allocating new ones for every search)
		readonly Queue<(PinInstance pin, int bit)> queue = new();
		readonly HashSet<(ChipNets.Net net, int bit)> visited = new();

		public SignalNames(ChipNets nets)
		{
			this.nets = nets;
		}

		// Get name of a single bit of an input/output pin (null if it doesn't have one)
		public string GetBitName(DevPinInstance devPin, int bit)
		{
			string label = devPin.GetBitLabel(bit);
			if (!string.IsNullOrWhiteSpace(label)) return label;

			if (!bitNames.TryGetValue(devPin.Pin, out string[] names))
			{
				names = new string[(int)devPin.BitCount];
				for (int i = 0; i < names.Length; i++) names[i] = GetName(Find(devPin.Pin, i, null), 1);

				RemoveRepeatedNames(names);
				bitNames.Add(devPin.Pin, names);
			}

			return names[bit];
		}

		// Get name for a leg of a splitter or merger, which is one of the pins on the side that has several of them (null if it doesn't have one)
		public string GetLegName(PinInstance leg)
		{
			SubChipInstance chip = (SubChipInstance)leg.parent;
			PinInstance[] legs = GetLegs(chip);
			int index = Array.IndexOf(legs, leg);
			if (index == -1) return null;

			if (!legNames.TryGetValue(chip, out string[] names))
			{
				names = CreateLegNames(chip, legs);
				legNames.Add(chip, names);
			}

			return names[index];
		}

		public static PinInstance[] GetLegs(SubChipInstance conversionChip) => conversionChip.InputPins.Length > 1 ? conversionChip.InputPins : conversionChip.OutputPins;

		// Index of the first bit (of the pin on the other side) that the given leg is connected to
		public static int GetLowestBitOfLeg(PinInstance[] legs, int legIndex)
		{
			int bit = 0;
			for (int i = legs.Length - 1; i > legIndex; i--) bit += (int)legs[i].bitCount;
			return bit;
		}

		string[] CreateLegNames(SubChipInstance chip, PinInstance[] legs)
		{
			PinInstance wholePin = chip.InputPins.Length > 1 ? chip.OutputPins[0] : chip.InputPins[0];

			// Use whatever the leg itself is wired to, or otherwise the name of the signal on the other side
			string[] names = legs.Select(leg => GetName(Find(leg, 0, chip), (int)leg.bitCount)).ToArray();
			string[] otherNames = legs.Select((leg, i) => GetName(Find(wholePin, GetLowestBitOfLeg(legs, i), chip), (int)leg.bitCount)).ToArray();
			RemoveRepeatedNames(names);
			RemoveRepeatedNames(otherNames);

			for (int i = 0; i < names.Length; i++) names[i] ??= otherNames[i];
			return names;
		}

		// If several bits have ended up with the same name (for example, because they all go to the enable pin of a different chip),
		// then that isn't useful for telling them apart.
		static void RemoveRepeatedNames(string[] names)
		{
			string[] repeated = names.Where(n => n != null).GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key).ToArray();

			for (int i = 0; i < names.Length; i++)
			{
				if (repeated.Contains(names[i])) names[i] = null;
			}
		}

		static string GetName((PinInstance pin, int bit) source, int numBits)
		{
			if (source.pin == null) return null;
			int sourceBitCount = (int)source.pin.bitCount;
			if (sourceBitCount == numBits) return source.pin.Name;
			if (sourceBitCount < numBits) return null;

			string[] labels = source.pin.parent is DevPinInstance devPin ? devPin.BitLabels : source.pin.Description.BitLabels;
			if (numBits == 1 && labels != null && !string.IsNullOrWhiteSpace(labels[source.bit])) return labels[source.bit];

			string number = numBits == 1 ? source.bit.ToString() : $"{source.bit + numBits - 1}-{source.bit}";
			return source.pin.Name + StyledChar.Create(number, CharStyle.Subscript);
		}

		// Get name that a new input/output pin should be given, based on what it's connected to (null if there isn't a good one)
		public string GetNameForPin(DevPinInstance devPin)
		{
			(PinInstance pin, int bit) source = Find(devPin.Pin, 0, null);
			return source.pin?.parent is SubChipInstance ? GetName(source, (int)devPin.BitCount) : null;
		}

		// Find the closest named pin that the given bit is connected to, either directly or through splitters and mergers.
		(PinInstance pin, int bit) Find(PinInstance start, int bit, SubChipInstance ignoredChip)
		{
			// (pins of chips are more useful than other input/output pins)
			(PinInstance pin, int bit) result = Find(start, bit, ignoredChip, false);
			return result.pin != null ? result : Find(start, bit, ignoredChip, true);
		}

		(PinInstance pin, int bit) Find(PinInstance start, int startBit, SubChipInstance ignoredChip, bool lookForDevPins)
		{
			queue.Clear();
			visited.Clear();
			queue.Enqueue((start, startBit));

			while (queue.Count > 0)
			{
				(PinInstance pin, int bit) = queue.Dequeue();
				ChipNets.Net net = nets.GetNet(pin);
				if (net == null || !visited.Add((net, bit))) continue;

				// Pins that send a signal should be named after where it goes to, and all others after where it comes from
				PinInstance namedPin = null;

				foreach (PinInstance other in net.Pins)
				{
					if (other == start || other.parent == ignoredChip || other.parent is DevPinInstance != lookForDevPins || !HasProperName(other)) continue;
					bool isOtherEnd = other.IsSourcePin != start.IsSourcePin;
					if (isOtherEnd || namedPin == null) namedPin = other;
					if (isOtherEnd) break;
				}

				if (namedPin != null) return (namedPin, bit);

				foreach (PinInstance other in net.Pins)
				{
					if (other.parent is SubChipInstance chip && chip != ignoredChip && ChipTypeHelper.IsConversionType(chip.ChipType)) queue.Enqueue(GetPinOnOtherSide(chip, other, bit));
				}
			}

			return default;
		}

		// Find where a bit comes out on the other side of a splitter or merger
		public static (PinInstance pin, int bit) GetPinOnOtherSide(SubChipInstance chip, PinInstance pin, int bit)
		{
			PinInstance[] legs = GetLegs(chip);
			int index = Array.IndexOf(legs, pin);
			if (index != -1) return (chip.InputPins.Length > 1 ? chip.OutputPins[0] : chip.InputPins[0], GetLowestBitOfLeg(legs, index) + bit);

			index = legs.Length - 1;

			while (bit >= (int)legs[index].bitCount)
			{
				bit -= (int)legs[index].bitCount;
				index--;
			}

			return (legs[index], bit);
		}

		static bool HasProperName(PinInstance pin)
		{
			if (pin.parent is SubChipInstance chip && (chip.IsBus || ChipTypeHelper.IsConversionType(chip.ChipType))) return false;
			return !PinLayoutHelper.IsDefaultName(pin.Name);
		}
	}
}
