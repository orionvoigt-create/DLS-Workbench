using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Simulation;

namespace DLS.Game
{
	public enum FaultKind
	{
		Fight, // outputs that disagree over one signal
		TooCloseToClock, // an input of a chip with a clock changed too close to CLK (see RaceWatch)
		Unknown, // a wire with an unknown value
		OpenInput, // an input that isn't connected to anything
		UnusedOutput // an output that goes nowhere (often fine, such as an unused carry)
	}

	public class Fault
	{
		public FaultKind Kind;
		public object Element; // the pin, wire or chip it's about
		public string Text;
		public bool Faint;
	}

	// Things in a chip that are probably mistakes (shown by FAULTS)
	public static class FaultFinder
	{
		// isFighting: whether outputs disagree over the signal that a pin receives (if not given, only wires that go into the same pin are compared).
		// clockWarnings and viewedPath: warnings from RaceWatch, and the IDs of the chips from the top down to the one being shown.
		public static List<Fault> Find(DevChipInstance chip, Func<PinInstance, bool> isFighting = null, IEnumerable<RaceWatch.Warning> clockWarnings = null, int[] viewedPath = null)
		{
			List<Fault> faults = new();
			HashSet<PinInstance> connected = new();
			foreach (WireInstance wire in chip.Wires)
			{
				if (wire.SourcePin != null) connected.Add(wire.SourcePin);
				if (wire.TargetPin != null) connected.Add(wire.TargetPin);
				if (wire.IsBusWire) connected.Add(wire.TargetPin_BusCorrected);
			}

			isFighting ??= pin => WiresDisagree(chip, pin);

			foreach (IMoveable element in chip.Elements)
			{
				if (element is SubChipInstance sub)
				{
					if (ChipTypeHelper.IsBusType(sub.ChipType)) continue;
					string label = Label(sub);

					foreach (PinInstance pin in sub.InputPins)
					{
						if (connected.Contains(pin))
						{
							if (isFighting(pin)) faults.Add(new Fault { Kind = FaultKind.Fight, Element = pin, Text = $"Outputs fight over {pin.Name} of {label}" });
						}
						else if (!pin.IsMarkedUnused) faults.Add(new Fault { Kind = FaultKind.OpenInput, Element = pin, Text = $"{pin.Name} of {label} isn't connected" });
					}

					foreach (PinInstance pin in sub.OutputPins)
					{
						if (!connected.Contains(pin) && !pin.IsMarkedUnused) faults.Add(new Fault { Kind = FaultKind.UnusedOutput, Element = pin, Text = $"{pin.Name} of {label} goes nowhere", Faint = true });
					}
				}
				else if (element is DevPinInstance devPin)
				{
					PinInstance pin = devPin.Pin;
					if (devPin.IsInputPin)
					{
						if (!connected.Contains(pin)) faults.Add(new Fault { Kind = FaultKind.UnusedOutput, Element = pin, Text = $"Input {pin.Name} goes nowhere", Faint = true });
						else if (devPin.IsTwoWay && isFighting(pin)) faults.Add(new Fault { Kind = FaultKind.Fight, Element = pin, Text = $"Outputs fight over input {pin.Name}" });
					}
					else if (!connected.Contains(pin)) faults.Add(new Fault { Kind = FaultKind.OpenInput, Element = pin, Text = $"Output {pin.Name} isn't connected" });
					else if (isFighting(pin)) faults.Add(new Fault { Kind = FaultKind.Fight, Element = pin, Text = $"Outputs fight over output {pin.Name}" });
				}
			}

			// Wires with an unknown value (one for each pin that sends it, since all of its wires have the same value)
			HashSet<PinInstance> unknownSources = new();
			foreach (WireInstance wire in chip.Wires)
			{
				if (!wire.IsFullyConnected || wire.IsBusWire || !HasUnknownBits(wire.SourcePin) || !unknownSources.Add(wire.SourcePin)) continue;
				string from = wire.SourcePin.parent is SubChipInstance s ? $"{wire.SourcePin.Name} of {Label(s)}" : $"input {wire.SourcePin.Name}";
				faults.Add(new Fault { Kind = FaultKind.Unknown, Element = wire, Text = $"Unknown value from {from}" });
			}

			if (clockWarnings != null) AddClockWarnings(chip, clockWarnings, viewedPath ?? Array.Empty<int>(), faults);

			// Worst first (the order of the kinds), otherwise in the order they were found
			return faults.Select((f, i) => (f, i)).OrderBy(x => x.f.Kind).ThenBy(x => x.i).Select(x => x.f).ToList();
		}

		static string Label(SubChipInstance sub) => string.IsNullOrWhiteSpace(sub.Label) ? sub.Description.Name : sub.Label;

		// Wires going into the same pin from outputs that send different values
		static bool WiresDisagree(DevChipInstance chip, PinInstance pin)
		{
			uint? seen = null;
			uint mask = PinState.GetBitMask((int)pin.bitCount);
			foreach (WireInstance wire in chip.Wires)
			{
				if (wire.TargetPin != pin || wire.SourcePin == null || wire.IsBusWire) continue;
				ulong state = wire.SourcePin.State;
				uint driven = ~PinState.GetTristateFlags(state) & mask;
				if (driven != mask) continue;
				uint value = PinState.GetBitStates(state) & mask;
				if (seen != null && seen != value) return true;
				seen = value;
			}

			return false;
		}

		static bool HasUnknownBits(PinInstance pin)
		{
			if (pin == null) return false;
			uint mask = PinState.GetBitMask((int)pin.bitCount);
			return (PinState.GetTristateFlags(pin.State) & PinState.GetBitStates(pin.State) & mask) != 0;
		}

		// One fault for each part (of the chip that's shown) with a warning somewhere inside it, about the latest one
		static void AddClockWarnings(DevChipInstance chip, IEnumerable<RaceWatch.Warning> warnings, int[] viewedPath, List<Fault> faults)
		{
			Dictionary<int, List<RaceWatch.Warning>> byPart = new();
			foreach (RaceWatch.Warning w in warnings)
			{
				if (w.Path.Length <= viewedPath.Length || !w.Path.Take(viewedPath.Length).SequenceEqual(viewedPath)) continue;
				int partID = w.Path[viewedPath.Length];
				if (!byPart.TryGetValue(partID, out List<RaceWatch.Warning> list)) byPart[partID] = list = new List<RaceWatch.Warning>();
				list.Add(w);
			}

			foreach ((int partID, List<RaceWatch.Warning> list) in byPart)
			{
				if (!chip.TryGetSubChipByID(partID, out SubChipInstance sub)) continue;
				RaceWatch.Warning latest = list.OrderBy(w => w.Frame).Last();
				// (what changed comes first, and where it is after that, since that may be long)
				bool isNested = latest.Path.Length > viewedPath.Length + 1;
				string chipName = isNested ? latest.Names[^1] : Label(sub);
				string path = string.Join(" > ", new[] { Label(sub) }.Concat(latest.Names.Skip(viewedPath.Length + 1).SkipLast(1)));
				string when = latest.StepsBefore == 0 ? "in the same step as" : latest.StepsBefore == 1 ? "1 step before" : $"{latest.StepsBefore} steps before";
				string more = list.Count > 1 ? $" ({list.Count - 1} more)" : "";
				faults.Add(new Fault { Kind = FaultKind.TooCloseToClock, Element = sub, Text = $"{latest.InputName} of {chipName} changed {when} CLK{more}" + (isNested ? $", in {path}" : "") });
			}
		}
	}
}
