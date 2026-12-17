using System;
using DLS.Description;

namespace DLS.Simulation
{
	// Note: the state is only up to date after Simulator.UpdatePinStates, since the signals are kept in a separate place while the simulation is running (see SimProgram)
	public class SimPin
	{
		public readonly int ID;
		public readonly SimChip parentChip;
		public readonly bool isInput;
		public ulong State;
		public readonly byte BitCount;

		public SimPin[] ConnectedTargetPins = Array.Empty<SimPin>();

		// Used by the simulation to find the pin's current signal (see SimCompiler)
		public const int NodeUnresolved = -1;
		public const int NodeBeingResolved = -2;
		public int Node = NodeUnresolved;
		public int Index;

		// Address of pin from where this pin last received its input
		public int latestSourceID;
		public int latestSourceParentChipID;

		// Number of wires that input their signal to this pin.
		public ushort numInputConnections;

		// Extra information about joined and two-way pins (null for all other pins).
		// This is kept separate since most pins don't need it, and there can be millions of them.
		SimPinJoins joins;

		// If this pin has been joined to other pins of the same type (input to input, or output to output), then all pins that are connected together share a single signal.
		// This is done with a hidden pin: it receives the signals from all of the source pins, and passes the result on to all of the target pins.
		// (Pins can be joined both by the wires inside of the chip that they belong to, and by those on the outside)
		public SimPin JoinPin_Inside => joins?.JoinPin_Inside; // the hidden pin (null if this pin hasn't been joined to others)
		public SimPin JoinPin_Outside => joins?.JoinPin_Outside;

		// Used on the hidden pin only (otherwise null)
		public SimPin[] JoinedTargetPins => joins?.TargetPins;
		public SimPin[] JoinedSourcePins => joins?.SourcePins; // only if there's a two-way pin among the pins that have been joined together

		// A two-way pin consists of an input half and an output half, which refer to each other here (null for all other pins).
		// This way, each half is connected in the same way as any other pin: the input half is a target on the outside of the chip, and a source on the inside (and vice versa for the output half).
		public SimPin OtherHalf => joins?.OtherHalf;

		// If this is a two-way pin that has been folded together with others, or the wide pin that these have been folded into (otherwise null)
		public SimFold Fold => joins?.Fold;

		public SimPin(int id, bool isInput, SimChip parentChip, PinBitCount bitCount = PinBitCount.Bit8)
		{
			BitCount = (byte)bitCount;
			this.parentChip = parentChip;
			this.isInput = isInput;
			ID = id;
			latestSourceID = -1;
			latestSourceParentChipID = -1;

			PinState.SetAllDisconnected(ref State);
		}

		public bool FirstBitHigh => PinState.FirstBitHigh(State);

		public bool IsSending
		{
			get
			{
				return PinState.GetDisconnectedBits(State, BitCount) != PinState.GetBitMask(BitCount);
			}
		}

		// Turn this input pin into the input half of a two-way pin
		public void CreateOtherHalf()
		{
			SimPin outputHalf = new(ID, false, parentChip, (PinBitCount)BitCount);
			outputHalf.joins = new SimPinJoins { OtherHalf = this };
			joins = new SimPinJoins { OtherHalf = outputHalf };
		}

		// Create the hidden pin for a group of pins that have been joined together
		public static SimPin CreateJoinPin(SimChip chip, PinBitCount bitCount, SimPin[] targetPins, SimPin[] sourcePinsIfTwoWay)
		{
			return new SimPin(-1, false, chip, bitCount) { joins = new SimPinJoins { TargetPins = targetPins, SourcePins = sourcePinsIfTwoWay } };
		}

		public void SetFold(SimFold fold) => joins.Fold = fold;

		// Get the hidden pin as seen from the given chip, which is either the chip that this pin belongs to, or the one that contains it
		public SimPin GetJoinPin(SimChip viewedFrom) => parentChip == viewedFrom ? JoinPin_Inside : JoinPin_Outside;

		public void SetJoinPin(SimChip viewedFrom, SimPin joinPin)
		{
			if (joins == null)
			{
				if (joinPin == null) return;
				joins = new SimPinJoins();
			}

			if (parentChip == viewedFrom) joins.JoinPin_Inside = joinPin;
			else joins.JoinPin_Outside = joinPin;
		}
	}

	public class SimPinJoins
	{
		public SimPin JoinPin_Inside;
		public SimPin JoinPin_Outside;
		public SimPin OtherHalf;
		public SimFold Fold;

		// For the hidden pin:
		public SimPin[] TargetPins;
		public SimPin[] SourcePins;
	}
}