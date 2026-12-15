using System.Collections.Generic;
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

		// The pins where signals come from. This doesn't include two-way pins, since those merely pass on the signal from the other side.
		readonly List<SimPin> sources = new();

		// The pin through which the signal from each source (first index) arrives at each of the hidden pins (second index)
		readonly SimPin[][] arrivalPins;
		int latestSourceIndex = -1;

		public SimNet(SimPin joinPin)
		{
			Dictionary<SimPin, int> indices = new();
			List<int> sourceLocations = new();
			Add(joinPin);

			for (int i = 0; i < joinPins.Count; i++) // (more are added along the way)
			{
				foreach (SimPin pin in joinPins[i].JoinedSourcePins)
				{
					SimPin otherSide = GetOtherSide(pin);

					if (otherSide != null) Add(otherSide);
					else
					{
						sources.Add(pin);
						sourceLocations.Add(i);
					}
				}
			}

			arrivalPins = new SimPin[sources.Count][];
			for (int i = 0; i < sources.Count; i++) arrivalPins[i] = FindArrivalPins(sources[i], sourceLocations[i]);

			UpdateState();
			return;

			void Add(SimPin pin)
			{
				if (!indices.TryAdd(pin, joinPins.Count)) return;
				joinPins.Add(pin);
				pin.SetNet(this);
			}

			SimPin[] FindArrivalPins(SimPin source, int startIndex)
			{
				SimPin[] arrivals = new SimPin[joinPins.Count];
				arrivals[startIndex] = source;
				Queue<int> queue = new();
				queue.Enqueue(startIndex);

				while (queue.Count > 0)
				{
					foreach (SimPin pin in joinPins[queue.Dequeue()].JoinedSourcePins)
					{
						SimPin otherSide = GetOtherSide(pin);
						if (otherSide == null || arrivals[indices[otherSide]] != null) continue;
						arrivals[indices[otherSide]] = pin;
						queue.Enqueue(indices[otherSide]);
					}
				}

				return arrivals;
			}
		}

		// Connections can only change by way of SimChip.SetConnectionsWithJoinedPins. It's simplest to just start afresh when that happens.
		public bool IsOutdated => version != currentVersion;
		public static void NotifyConnectionsChanged() => Interlocked.Increment(ref currentVersion);

		// If this is a two-way pin, get the hidden pin on the other side of it (null if there's nothing connected there)
		static SimPin GetOtherSide(SimPin pin)
		{
			if (pin.OtherHalf == null) return null;
			return pin.isInput ? pin.JoinPin_Outside : pin.JoinPin_Inside;
		}

		public void ReceiveInput(SimPin source)
		{
			int sourceIndex = sources.IndexOf(source);
			if (sourceIndex == -1) return;

			UpdateState();

			if (latestSourceIndex == sourceIndex || (latestSourceIndex != -1 && !source.IsSending)) return;

			latestSourceIndex = sourceIndex;
			for (int i = 0; i < joinPins.Count; i++)
			{
				SetLatestSource(joinPins[i], arrivalPins[sourceIndex][i]);
				foreach (SimPin target in joinPins[i].JoinedTargetPins) SetLatestSource(target, arrivalPins[sourceIndex][i]);
			}
		}

		// Every pin simply gets the latest signal from all of the sources. (Chips on a shared wire are usually all waiting for one another, so
		// unlike with other pins, it isn't possible to wait until everything has arrived.)
		void UpdateState()
		{
			bool resolveConflictsHigh = Simulator.RandomBool();
			uint state = 0;
			PinState.SetAllDisconnected(ref state);

			foreach (SimPin source in sources) state = PinState.Combine(state, source.State, resolveConflictsHigh);

			foreach (SimPin joinPin in joinPins)
			{
				joinPin.State = state;
				foreach (SimPin target in joinPin.JoinedTargetPins) target.State = state;
			}
		}

		static void SetLatestSource(SimPin pin, SimPin source)
		{
			pin.latestSourceID = source.ID;
			pin.latestSourceParentChipID = source.parentChip.ID;
		}
	}
}