using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace DLS.Simulation
{
	// Two-way pins connect the wires inside of a chip with the wires on the outside, as if it was all just one long wire.
	// So, everything that's connected in this way (across any number of chips) shares a single signal, which is worked out here from all the pins that are sending to it.
	public class SimNet
	{
		static int currentVersion;
		readonly int version = currentVersion;

		// The hidden pins which are connected together (one for each chip that the signal passes through, see SimPin.JoinPin)
		readonly List<SimPin> joinPins = new();
		readonly Dictionary<SimPin, int> joinPinIndices = new();

		// The pins where signals come from. This doesn't include two-way pins, since those merely pass on the signal from the other side.
		readonly List<SimPin> sources = new();

		// The pin through which the signal from each source (first index) arrives at each of the hidden pins (second index). Null if it doesn't get there.
		readonly SimPin[][] arrivalPins;
		readonly int[] latestSourceIndices; // for each of the hidden pins

		// If some of the two-way pins have been folded (see SimFold), then not everything has the same bits. In that case, all the bits of the
		// entire net are numbered, and these are the places where the bits of each hidden pin and of each source are found (otherwise null).
		readonly Segment[][] joinPinSegments;
		readonly Segment[][] sourceSegments;
		readonly ulong[] states;

		public SimNet(SimPin joinPin)
		{
			List<(int joinPinIndex, int lowestBit)> sourceLocations = new();
			List<List<Link>> links = new(); // for each of the hidden pins
			bool hasFolds = false;
			Add(joinPin);

			for (int i = 0; i < joinPins.Count; i++) // (more are added along the way)
			{
				int joinPinIndex = i;
				links.Add(new List<Link>());

				foreach (SimPin pin in joinPins[i].JoinedSourcePins)
				{
					hasFolds |= pin.Fold != null;
					FindLinks(pin, links[i], (source, lowestBit) =>
					{
						sources.Add(source);
						sourceLocations.Add((joinPinIndex, lowestBit));
					});
				}

				foreach (Link link in links[i]) Add(link.JoinPin);
			}

			arrivalPins = new SimPin[sources.Count][];
			for (int i = 0; i < sources.Count; i++) arrivalPins[i] = FindArrivalPins(i);

			latestSourceIndices = new int[joinPins.Count];
			Array.Fill(latestSourceIndices, -1);

			if (hasFolds)
			{
				int[][] bitNumbers = NumberAllBits(out int numBits);
				joinPinSegments = bitNumbers.Select(numbers => CreateSegments(numbers, 0, numbers.Length)).ToArray();
				sourceSegments = sources.Select((source, i) => CreateSegments(bitNumbers[sourceLocations[i].joinPinIndex], sourceLocations[i].lowestBit, source.BitCount)).ToArray();
				states = new ulong[(numBits + Segment.BitsPerState - 1) / Segment.BitsPerState];
			}

			UpdateState();
			return;

			void Add(SimPin pin)
			{
				if (!joinPinIndices.TryAdd(pin, joinPins.Count)) return;
				joinPins.Add(pin);
				pin.SetNet(this);
			}

			SimPin[] FindArrivalPins(int sourceIndex)
			{
				(int startIndex, int startBit) = sourceLocations[sourceIndex];
				SimPin[] arrivals = new SimPin[joinPins.Count];
				ulong[] visitedBits = new ulong[joinPins.Count];
				Queue<(int index, ulong bits)> queue = new();
				Visit(startIndex, (ulong)PinState.GetBitMask(sources[sourceIndex].BitCount) << startBit, sources[sourceIndex]);

				while (queue.Count > 0)
				{
					(int index, ulong bits) = queue.Dequeue();
					foreach (Link link in links[index]) Visit(joinPinIndices[link.JoinPin], link.GetBitsOnOtherSide(bits), link.ArrivalPin);
				}

				return arrivals;

				void Visit(int index, ulong bits, SimPin arrivalPin)
				{
					bits &= ~visitedBits[index];
					if (bits == 0) return;
					visitedBits[index] |= bits;
					arrivals[index] ??= arrivalPin;
					queue.Enqueue((index, bits));
				}
			}

			// Give the same number to all bits which are connected together
			int[][] NumberAllBits(out int numBits)
			{
				int[][] numbers = joinPins.Select(p => Enumerable.Repeat(-1, p.BitCount).ToArray()).ToArray();
				Stack<(int index, int bit)> stack = new();
				numBits = 0;

				// (beginning with the widest one, so that most of the others only have a single segment)
				foreach (int firstIndex in Enumerable.Range(0, joinPins.Count).OrderByDescending(i => joinPins[i].BitCount))
				{
					for (int firstBit = 0; firstBit < numbers[firstIndex].Length; firstBit++)
					{
						if (numbers[firstIndex][firstBit] != -1) continue;
						stack.Push((firstIndex, firstBit));

						while (stack.Count > 0)
						{
							(int index, int bit) = stack.Pop();
							if (numbers[index][bit] != -1) continue;
							numbers[index][bit] = numBits;

							foreach (Link link in links[index])
							{
								if (link.Contains(bit)) stack.Push((joinPinIndices[link.JoinPin], bit - link.LowestBit + link.LowestBitOnOtherSide));
							}
						}

						numBits++;
					}
				}

				return numbers;
			}
		}

		// Connections can only change by way of SimChip.SetConnectionsWithJoinedPins. It's simplest to just start afresh when that happens.
		public bool IsOutdated => version != currentVersion;
		public static void NotifyConnectionsChanged() => Interlocked.Increment(ref currentVersion);

		// Find the hidden pins on the other side of a pin. If it has any bits that don't lead anywhere, then these are where a signal comes from
		static void FindLinks(SimPin pin, List<Link> links, Action<SimPin, int> addSource)
		{
			SimFold fold = pin.Fold;

			if (pin.OtherHalf == null) addSource(pin, 0);
			else if (fold == null) AddLink(pin.isInput ? pin.JoinPin_Outside : pin.JoinPin_Inside, pin, pin, 0, 0);
			else if (fold.WidePin == pin || fold.WidePin == pin.OtherHalf)
			{
				for (int i = 0; i < fold.Pins.Length; i++)
				{
					SimPin foldedPin = fold.Pins[i].isInput == pin.isInput ? fold.Pins[i] : fold.Pins[i].OtherHalf;
					AddLink(foldedPin.JoinPin_Inside, foldedPin, foldedPin, fold.LowestBits[i], 0);
				}
			}
			else
			{
				int index = Array.FindIndex(fold.Pins, p => p == pin || p == pin.OtherHalf);
				AddLink(fold.WidePin.JoinPin_Outside, fold.WidePin, pin, 0, fold.LowestBits[index]);
			}

			void AddLink(SimPin joinPin, SimPin arrivalPin, SimPin narrowPin, int lowestBit, int lowestBitOnOtherSide)
			{
				if (joinPin != null) links.Add(new Link(joinPin, arrivalPin, lowestBit, lowestBitOnOtherSide, narrowPin.BitCount));
				else addSource(narrowPin, lowestBit);
			}
		}

		// Way from one hidden pin to another one, for some of its bits
		readonly struct Link
		{
			public readonly SimPin JoinPin; // on the other side
			public readonly SimPin ArrivalPin; // what this looks like from the other side
			public readonly int LowestBit;
			public readonly int LowestBitOnOtherSide;
			readonly int bitCount;

			public Link(SimPin joinPin, SimPin arrivalPin, int lowestBit, int lowestBitOnOtherSide, int bitCount)
			{
				JoinPin = joinPin;
				ArrivalPin = arrivalPin;
				LowestBit = lowestBit;
				LowestBitOnOtherSide = lowestBitOnOtherSide;
				this.bitCount = bitCount;
			}

			public bool Contains(int bit) => bit >= LowestBit && bit < LowestBit + bitCount;
			public ulong GetBitsOnOtherSide(ulong bits) => ((bits >> LowestBit) & PinState.GetBitMask(bitCount)) << LowestBitOnOtherSide;
		}

		// Some bits of a pin that are next to each other in the net as well
		readonly struct Segment
		{
			public const int BitsPerState = 32;

			public readonly int LowestBit; // of the pin
			public readonly int BitCount;
			public readonly int StateIndex;
			public readonly int LowestBitInState;

			public Segment(int lowestBit, int bitCount, int firstNumber)
			{
				LowestBit = lowestBit;
				BitCount = bitCount;
				StateIndex = firstNumber / BitsPerState;
				LowestBitInState = firstNumber % BitsPerState;
			}
		}

		static Segment[] CreateSegments(int[] bitNumbers, int lowestBit, int bitCount)
		{
			List<Segment> segments = new();
			int start = 0;

			for (int i = 1; i <= bitCount; i++)
			{
				bool isSameSegment = i < bitCount && bitNumbers[lowestBit + i] == bitNumbers[lowestBit + i - 1] + 1 && bitNumbers[lowestBit + i] % Segment.BitsPerState != 0;
				if (isSameSegment) continue;
				segments.Add(new Segment(start, i - start, bitNumbers[lowestBit + start]));
				start = i;
			}

			return segments.ToArray();
		}

		public void ReceiveInput(SimPin source)
		{
			int sourceIndex = sources.IndexOf(source);
			if (sourceIndex == -1) return;

			UpdateState();

			// (the signal only gets to some of the pins if there are folds, otherwise it's the same for all of them)
			bool isSending = source.IsSending;
			int count = states == null && !IsNewSource(0) ? 0 : joinPins.Count;

			for (int i = 0; i < count; i++)
			{
				SimPin arrivalPin = arrivalPins[sourceIndex][i];
				if (arrivalPin == null || !IsNewSource(i)) continue;

				latestSourceIndices[i] = sourceIndex;
				SetLatestSource(joinPins[i], arrivalPin);
				foreach (SimPin target in joinPins[i].JoinedTargetPins) SetLatestSource(target, arrivalPin);
			}

			bool IsNewSource(int joinPinIndex) => latestSourceIndices[joinPinIndex] != sourceIndex && (latestSourceIndices[joinPinIndex] == -1 || isSending);
		}

		// Every pin simply gets the latest signal from all of the sources. (Chips on a shared wire are usually all waiting for one another, so
		// unlike with other pins, it isn't possible to wait until everything has arrived.)
		void UpdateState()
		{
			bool resolveConflictsHigh = Simulator.RandomBool();

			if (states != null)
			{
				UpdateStateWithFolds(resolveConflictsHigh);
				return;
			}

			ulong state = 0;
			PinState.SetAllDisconnected(ref state);

			foreach (SimPin source in sources) state = PinState.Combine(state, source.State, resolveConflictsHigh);

			foreach (SimPin joinPin in joinPins) SetState(joinPin, state);
		}

		void UpdateStateWithFolds(bool resolveConflictsHigh)
		{
			ulong disconnected = 0;
			PinState.SetAllDisconnected(ref disconnected);
			Array.Fill(states, disconnected);

			for (int i = 0; i < sourceSegments.Length; i++)
			{
				foreach (Segment segment in sourceSegments[i])
				{
					// (the source has no effect on any of the other bits)
					ulong otherBits = disconnected & ~PinState.PlaceBits(disconnected, segment.BitCount, segment.LowestBitInState);
					ulong bits = PinState.GetBits(sources[i].State, segment.LowestBit, segment.BitCount) << segment.LowestBitInState;
					states[segment.StateIndex] = PinState.Combine(states[segment.StateIndex], bits | otherBits, resolveConflictsHigh);
				}
			}

			for (int i = 0; i < joinPinSegments.Length; i++)
			{
				ulong state = 0;
				foreach (Segment segment in joinPinSegments[i]) state |= PinState.GetBits(states[segment.StateIndex], segment.LowestBitInState, segment.BitCount) << segment.LowestBit;
				SetState(joinPins[i], state);
			}
		}

		static void SetState(SimPin joinPin, ulong state)
		{
			joinPin.State = state;
			foreach (SimPin target in joinPin.JoinedTargetPins) target.State = state;
		}

		static void SetLatestSource(SimPin pin, SimPin source)
		{
			pin.latestSourceID = source.ID;
			pin.latestSourceParentChipID = source.parentChip.ID;
		}
	}
}
