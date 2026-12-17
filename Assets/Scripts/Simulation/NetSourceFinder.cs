using System;
using System.Collections.Generic;

namespace DLS.Simulation
{
	// Two-way pins connect the wires inside of a chip with the wires on the outside, as if it was all just one long wire.
	// So, everything that's connected in this way (across any number of chips) shares a single signal. This finds out where that signal is coming from.
	class NetSourceFinder
	{
		readonly Dictionary<(SimPin joinPin, int bit), Net> nets = new();
		readonly Dictionary<SimPin, List<(SimPin pin, int bit, SimPin arrivalPin)>> arrivals = new(); // for the hidden pins that the player has been looking at

		// Everything that's connected with one bit of a hidden pin (see SimPin.JoinPin)
		public class Net
		{
			public (SimPin joinPin, int bit) FirstPlace;
			public readonly List<(SimPin pin, int bit)> Sources = new();
		}

		public Net GetNet(SimPin joinPin, int bit)
		{
			if (nets.TryGetValue((joinPin, bit), out Net net)) return net;

			net = new Net { FirstPlace = (joinPin, bit) };
			Queue<(SimPin joinPin, int bit)> queue = new();
			Visit(joinPin, bit);

			while (queue.Count > 0)
			{
				(SimPin currentJoinPin, int currentBit) = queue.Dequeue();

				foreach (SimPin pin in currentJoinPin.JoinedSourcePins)
				{
					(SimPin nextJoinPin, SimPin nextPin, int nextBit) = GetOtherSide(pin, currentBit);
					if (nextJoinPin != null) Visit(nextJoinPin, nextBit);
					else net.Sources.Add((nextPin, nextBit));
				}
			}

			return net;

			void Visit(SimPin nextJoinPin, int nextBit)
			{
				if (nets.TryAdd((nextJoinPin, nextBit), net)) queue.Enqueue((nextJoinPin, nextBit));
			}
		}

		// Find the hidden pin on the other side of a pin. If there isn't one, then this is where a signal is coming from
		static (SimPin joinPin, SimPin pin, int bit) GetOtherSide(SimPin pin, int bit)
		{
			SimFold fold = pin.Fold;

			if (pin.OtherHalf == null) return (null, pin, bit);
			if (fold == null) return (pin.isInput ? pin.JoinPin_Outside : pin.JoinPin_Inside, pin, bit);

			if (fold.WidePin == pin || fold.WidePin == pin.OtherHalf)
			{
				int index = fold.GetPinIndex(bit);
				SimPin foldedPin = fold.Pins[index].isInput == pin.isInput ? fold.Pins[index] : fold.Pins[index].OtherHalf;
				return (foldedPin.JoinPin_Inside, foldedPin, bit - fold.LowestBits[index]);
			}

			int foldedIndex = Array.FindIndex(fold.Pins, p => p == pin || p == pin.OtherHalf);
			SimPin joinPin = fold.WidePin.JoinPin_Outside;
			return joinPin != null ? (joinPin, pin, bit + fold.LowestBits[foldedIndex]) : (null, pin, bit);
		}

		// Get the pin through which a signal is arriving at the given hidden pin at the moment (null if there's none)
		public SimPin FindSendingPin(SimPin joinPin, SimProgram program)
		{
			if (!arrivals.TryGetValue(joinPin, out List<(SimPin, int, SimPin)> candidates))
			{
				candidates = FindArrivals(joinPin);
				arrivals.Add(joinPin, candidates);
			}

			foreach ((SimPin pin, int bit, SimPin arrivalPin) in candidates)
			{
				if (program.IsSending(pin, bit)) return arrivalPin;
			}

			return null;
		}

		static List<(SimPin, int, SimPin)> FindArrivals(SimPin startPin)
		{
			List<(SimPin, int, SimPin)> found = new();
			HashSet<(SimPin, int)> visited = new();
			Queue<(SimPin joinPin, int bit, SimPin arrivalPin)> queue = new();

			for (int i = 0; i < startPin.BitCount; i++)
			{
				visited.Add((startPin, i));
				queue.Enqueue((startPin, i, null));
			}

			while (queue.Count > 0)
			{
				(SimPin joinPin, int bit, SimPin arrivalPin) = queue.Dequeue();

				foreach (SimPin pin in joinPin.JoinedSourcePins)
				{
					(SimPin nextJoinPin, SimPin nextPin, int nextBit) = GetOtherSide(pin, bit);
					if (nextJoinPin == null) found.Add((nextPin, nextBit, arrivalPin ?? pin));
					else if (visited.Add((nextJoinPin, nextBit))) queue.Enqueue((nextJoinPin, nextBit, arrivalPin ?? pin));
				}
			}

			return found;
		}
	}
}
