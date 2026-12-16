using System.Collections.Generic;
using DLS.Description;

namespace DLS.Game
{
	// Groups of pins that are connected together by wires (and thus all share the same signal)
	public class ChipNets
	{
		static readonly PinInstance[] NoPins = { };

		readonly Dictionary<PinInstance, Net> netFromPin = new();
		public readonly List<Net> All = new();

		public ChipNets(DevChipInstance chip)
		{
			foreach (WireInstance wire in chip.Wires)
			{
				Net net = Join(wire.SourcePin, wire.TargetPin);
				net.Wires.Add(wire);
			}

			// The two ends of a bus share the same signal as well
			foreach (SubChipInstance subChip in chip.GetSubchips())
			{
				if (!ChipTypeHelper.IsBusOriginType(subChip.ChipType)) continue;

				Join(subChip.InputPins[0], subChip.OutputPins[0]);
				if (chip.TryGetSubChipByID(subChip.LinkedBusPairID, out SubChipInstance terminus)) Join(subChip.OutputPins[0], terminus.InputPins[0]);
			}

			foreach (Net net in netFromPin.Values)
			{
				if (net.Pins.Count > 0 && !net.IsListed) All.Add(net);
				net.IsListed = true;
			}
		}

		// Get net that the pin belongs to (null if not connected to anything)
		public Net GetNet(PinInstance pin) => netFromPin.GetValueOrDefault(pin);

		public Net GetNet(WireInstance wire) => GetNet(wire.SourcePin);

		public IReadOnlyList<PinInstance> GetConnectedPins(PinInstance pin) => GetNet(pin)?.Pins ?? (IReadOnlyList<PinInstance>)NoPins;

		Net Join(PinInstance a, PinInstance b)
		{
			Net netA = GetOrCreateNet(a);
			Net netB = GetOrCreateNet(b);
			if (netA == netB) return netA;

			// Merge smaller net into the larger one
			if (netA.Pins.Count < netB.Pins.Count) (netA, netB) = (netB, netA);

			foreach (PinInstance pin in netB.Pins) netFromPin[pin] = netA;
			netA.Pins.AddRange(netB.Pins);
			netA.Wires.AddRange(netB.Wires);
			return netA;
		}

		Net GetOrCreateNet(PinInstance pin)
		{
			if (!netFromPin.TryGetValue(pin, out Net net))
			{
				net = new Net();
				net.Pins.Add(pin);
				netFromPin.Add(pin, net);
			}

			return net;
		}

		public class Net
		{
			public readonly List<PinInstance> Pins = new();
			public readonly List<WireInstance> Wires = new();
			public bool IsListed;
		}
	}
}
