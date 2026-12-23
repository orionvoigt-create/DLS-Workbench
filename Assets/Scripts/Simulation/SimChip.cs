using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Game;

namespace DLS.Simulation
{
	public class SimChip
	{
		public readonly ChipType ChipType;
		public readonly int ID;

		// Some builtin chips, such as RAM, require an internal state for memory
		// (can also be used for other arbitrary chip-specific data)
		public readonly uint[] InternalState = Array.Empty<uint>();
		public readonly bool IsBuiltin;
		public readonly ChipDescription Description; // (null for chips that weren't made from a description)
		public SimPin[] InputPins = Array.Empty<SimPin>();
		public SimPin[] OutputPins = Array.Empty<SimPin>();
		public SimChip[] SubChips = Array.Empty<SimChip>();

		// Inputs that the player holds at a value of their own while looking inside of this chip (by pin ID; null if there are none).
		// The inside of the chip then gets that value instead of the one from the outer chip. Replaced as a whole when it changes (it's read by the simulation thread).
		public Dictionary<int, ulong> HeldInputs;

		// Pins that have been folded into a wide one (null if there aren't any, which is the case for most chips)
		public SimFold[] InputFolds;
		public SimFold[] OutputFolds;

		public bool IsSorted; // whether its parts are in the right order already (see SimCompiler)
		public bool HasMemory;
		public bool HasToGoFirst; // without having received everything, because it's part of a loop
		public int Index; // place among the parts of the chip that contains it (see SimCompiler)
		public int ProgramID; // the version of the simulation that its pins belong to (see SimProgram)
		public bool IsNew = true; // hasn't been running yet

		// Memory whose contents aren't known, because it was told to store such a signal (null if there isn't any)
		public uint[] UnknownMemory;
		public readonly RamSize RamSize;
		public int NumFoldedInputs => InputFolds?.Length ?? 0;

		public SimChip()
		{
			ID = -1;
		}

		public SimChip(ChipDescription desc, int id, uint[] internalState, SimChip[] subChips)
		{
			SubChips = subChips;
			ID = id;
			Description = desc;
			ChipType = desc.ChipType;
			IsBuiltin = ChipType != ChipType.Custom;

			// ---- Create pins (don't allocate unnecessarily as very many sim chips maybe created!) ----
			if (desc.InputPins.Length > 0)
			{
				InputPins = new SimPin [desc.InputPins.Length];
				for (int i = 0; i < InputPins.Length; i++)
				{
					InputPins[i] = CreateSimPinFromDescription(desc.InputPins[i], true, this);
				}
			}

			if (desc.OutputPins.Length > 0)
			{
				OutputPins = new SimPin [desc.OutputPins.Length];
				for (int i = 0; i < OutputPins.Length; i++)
				{
					OutputPins[i] = CreateSimPinFromDescription(desc.OutputPins[i], false, this);
				}
			}

			for (int i = 0; i < InputPins.Length; i++)
			{
				if (desc.InputPins[i].IsTwoWay) AddOtherHalf(InputPins[i]);
			}

			// ---- Initialize internal state ----
			const int addressSize_8Bit = 256;

			if (ChipType is ChipType.DisplayRGB)
			{
				// first 256 bits = display buffer, next 256 bits = back buffer, last bit = clock state (to allow edge-trigger behaviour)
				InternalState = new uint[addressSize_8Bit * 2 + 1];
			}
			else if (ChipType is ChipType.DisplayDot)
			{
				// first 256 bits = display buffer, next 256 bits = back buffer, last bit = clock state (to allow edge-trigger behaviour)
				InternalState = new uint[addressSize_8Bit * 2 + 1];
			}
			else if (ChipType is ChipType.dev_Ram_8Bit)
			{
				InternalState = new uint[addressSize_8Bit + 1]; // +1 for clock state (to allow edge-trigger behaviour)
				FillWithRandomData(InternalState, 8);
			}
			else if (ChipType is ChipType.Ram)
			{
				RamSize = RamSize.FromName(desc.Name);
				InternalState = new uint[RamSize.NumRows];
				FillWithRandomData(InternalState, RamSize.BitCount);
			}
			else if (ChipType is ChipType.TextScreen)
			{
				InternalState = new uint[TextScreen.StateLength];
			}
			else if (ChipType is ChipType.Dice)
			{
				// The number it shows, and the state of the number generator (which REWIND can turn back)
				InternalState = new uint[2];
				InternalState[1] = Simulator.Settings.SameEveryRun ? 0x2545F491u : (uint)Simulator.CreateRandomSeed() | 1;
				InternalState[0] = Simulation.SimDevice.NextRandom(ref InternalState[1]) & 255;
			}
			else if (ChipTypeHelper.IsPanelPartType(ChipType))
			{
				// The number that the player has set (saved with the part)
				InternalState = new uint[1];
				if (internalState is { Length: > 0 }) InternalState[0] = internalState[0] & 255;
			}
			else if (ChipType is ChipType.Clock)
			{
				// Its own speed (see ClockSpeed), and how far along it is
				InternalState = new uint[2];
				if (internalState is { Length: > 0 }) InternalState[0] = internalState[0];
			}
			// Load in serialized persistent state (rom data, etc.)
			else if (internalState is { Length: > 0 })
			{
				InternalState = new uint[internalState.Length];
				UpdateInternalState(internalState);
			}
		}

		// When a real memory chip is switched on, there's no telling what's in it
		static void FillWithRandomData(uint[] memory, int numBits)
		{
			if (Simulator.Settings.SameEveryRun) return;
			SimpleRandom random = new(Simulator.CreateRandomSeed());
			for (int i = 0; i < memory.Length; i++) memory[i] = random.Next() & PinState.GetBitMask(numBits);
		}

		// Add a wide pin for each of the given groups of pins (see PinFolding). Anything inside of the chip continues to use the regular pins.
		public void FoldPins(int[][] validFolds)
		{
			if (validFolds == null) return;
			List<SimFold> inputFolds = new(), outputFolds = new();

			foreach (int[] fold in validFolds)
			{
				bool isInput = InputPins.Any(p => p.ID == fold[0]);
				SimPin[] pins = fold.Select(id => Array.Find(isInput ? InputPins : OutputPins, p => p.ID == id)).ToArray();
				bool isTwoWay = IsTwoWay(pins[0]);

				SimPin widePin = new(PinFolding.GetWidePinID(fold), isInput, this, (PinBitCount)pins.Sum(p => p.BitCount));
				AddPin(widePin, isInput, isTwoWay);
				(isInput ? inputFolds : outputFolds).Add(new SimFold(widePin, pins));
				if (isTwoWay) outputFolds.Add(new SimFold(widePin.OtherHalf, pins.Select(p => p.OtherHalf).ToArray()));
			}

			if (inputFolds.Count > 0) InputFolds = inputFolds.ToArray();
			if (outputFolds.Count > 0) OutputFolds = outputFolds.ToArray();
		}

		public void UpdateInternalState(uint[] source) => Array.Copy(source, InternalState, InternalState.Length);

		// Is this the chip that has been opened? (as opposed to one that's inside of another chip)
		bool IsRoot => ID == -1;

		public (bool success, SimChip chip) TryGetSubChipFromID(int id)
		{
			// Todo: address possible errors if accessing from main thread while being modified on sim thread?
			foreach (SimChip s in SubChips)
			{
				if (s?.ID == id)
				{
					return (true, s);
				}
			}

			return (false, null);
		}

		public SimChip GetSubChipFromID(int id)
		{
			(bool success, SimChip chip) = TryGetSubChipFromID(id);
			if (success) return chip;

			throw new Exception("Failed to find subchip with id " + id);
		}

		public SimPin GetSimPinFromAddress(PinAddress address)
		{
			// Todo: address possible errors if accessing from main thread while being modified on sim thread?
			foreach (SimChip s in SubChips)
			{
				if (s.ID == address.PinOwnerID)
				{
					foreach (SimPin pin in s.InputPins)
					{
						if (pin.ID == address.PinID) return pin;
					}

					foreach (SimPin pin in s.OutputPins)
					{
						if (pin.ID == address.PinID) return pin;
					}
				}
			}

			foreach (SimPin pin in InputPins)
			{
				if (pin.ID == address.PinOwnerID) return pin;
			}

			foreach (SimPin pin in OutputPins)
			{
				if (pin.ID == address.PinOwnerID) return pin;
			}

			throw new Exception("Failed to find pin with address: " + address.PinID + ", " + address.PinOwnerID);
		}


		// Take over everything that's stored in another version of this chip
		public void CopyStateFrom(SimChip source)
		{
			// (data of some chips can be edited by the player, in which case it has been set already)
			bool hasEditableData = ChipTypeHelper.IsRomType(ChipType) || ChipType is ChipType.Key;
			if (source.ChipType != ChipType) return;
			IsNew = source.IsNew;
			if (ChipType == ChipType.Clock) InternalState[1] = source.InternalState[1];
			else if (ChipType == ChipType.Ram) CopyMemoryFrom(source);
			else if (!hasEditableData && source.InternalState.Length == InternalState.Length)
			{
				UpdateInternalState(source.InternalState);
				UnknownMemory = (uint[])source.UnknownMemory?.Clone();
			}

			HeldInputs = source.HeldInputs;
			CopyPins(source.InputPins, InputPins);
			CopyPins(source.OutputPins, OutputPins);

			// (the pins of the other version may not have been folded in the same way)
			foreach (SimFold fold in InputFolds ?? Array.Empty<SimFold>()) fold.Collect();
			foreach (SimFold fold in OutputFolds ?? Array.Empty<SimFold>()) fold.Collect();

			foreach (SimChip subChip in SubChips)
			{
				(bool success, SimChip sourceSubChip) = source.TryGetSubChipFromID(subChip.ID);
				if (success) subChip.CopyStateFrom(sourceSubChip);
			}

			static void CopyPins(SimPin[] source, SimPin[] target)
			{
				foreach (SimPin pin in target)
				{
					SimPin sourcePin = Array.Find(source, p => p.ID == pin.ID);
					if (sourcePin != null) pin.State = sourcePin.State;
				}
			}
		}

		// The other RAM may have a different size, so keep whatever fits
		void CopyMemoryFrom(SimChip source)
		{
			uint rowMask = PinState.GetBitMask(RamSize.BitCount);
			int numRows = Math.Min(InternalState.Length, source.InternalState.Length);
			for (int i = 0; i < numRows; i++) InternalState[i] = source.InternalState[i] & rowMask;

			if (source.UnknownMemory == null) return;
			UnknownMemory = new uint[InternalState.Length];
			for (int i = 0; i < numRows; i++) UnknownMemory[i] = source.UnknownMemory[i] & rowMask;
		}

		// Set the state of each pin to the one that it must have had, according to the sub-chips that it's connected to
		public void UpdatePinsFromSubChips()
		{
			foreach (SimPin pin in InputPins)
			{
				SimPin target = GetTargets(pin).FirstOrDefault(t => t.parentChip != this);
				if (target != null) pin.State = target.State;
			}

			foreach (SimPin source in SubChips.SelectMany(s => s.OutputPins).OrderBy(p => p.IsSending))
			{
				foreach (SimPin target in GetTargets(source).Where(t => t.parentChip == this)) target.State = source.State;
			}

			static IEnumerable<SimPin> GetTargets(SimPin source) => source.ConnectedTargetPins.SelectMany(p => p.JoinedTargetPins ?? new[] { p });
		}

		public void RemoveSubChip(int id)
		{
			SubChips = SubChips.Where(s => s.ID != id).ToArray();
			IsSorted = false;
		}


		// The output half of a two-way pin comes after all the regular output pins
		void AddOtherHalf(SimPin inputHalf)
		{
			inputHalf.CreateOtherHalf();
			Array.Resize(ref OutputPins, OutputPins.Length + 1);
			OutputPins[^1] = inputHalf.OtherHalf;
		}

		public void AddPin(SimPin pin, bool isInput, bool isTwoWay = false)
		{
			if (!IsRoot && (isInput ? InputPins : OutputPins).Any(p => p.ID == pin.ID)) return; // (see RemovePin)

			if (isInput)
			{
				Array.Resize(ref InputPins, InputPins.Length + 1);
				InputPins[^1] = pin;
				if (isTwoWay) AddOtherHalf(pin);
			}
			else
			{
				Array.Resize(ref OutputPins, OutputPins.Length + 1);
				OutputPins[^1] = pin;
			}
		}

		static SimPin CreateSimPinFromDescription(PinDescription desc, bool isInput, SimChip parent) => new(desc.ID, isInput, parent, desc.BitCount);

		// If this chip is inside of another one, then its pins remain connected to the outside, in case that the player decides to bring the pin back.
		// They will be gone once the chip is saved, since the simulation of the outer chip is rebuilt at that point.
		public void RemovePin(int removePinID)
		{
			if (!IsRoot) return;

			InputPins = InputPins.Where(p => p.ID != removePinID).ToArray();
			OutputPins = OutputPins.Where(p => p.ID != removePinID).ToArray();
		}

		public void AddSubChip(SimChip subChip)
		{
			Array.Resize(ref SubChips, SubChips.Length + 1);
			SubChips[^1] = subChip;
			IsSorted = false;
		}

		// Create all the connections inside of this chip
		public void SetConnections(WireDescription[] wires)
		{
			bool hasJoinedPins = false;

			foreach (WireDescription wire in wires)
			{
				hasJoinedPins |= !AddConnection(wire.SourcePinAddress, wire.TargetPinAddress);
			}

			if (hasJoinedPins) SetConnectionsWithJoinedPins(wires.Select(w => (w.SourcePinAddress, w.TargetPinAddress)).ToArray());
		}

		// Replace all the connections inside of this chip. Unlike AddConnection and RemoveConnection, this supports joining pins of the same type.
		// All pins that are connected together with such a wire share a single signal (this goes for wires on two-way pins as well). Anything else is connected in the regular way.
		public void SetConnectionsWithJoinedPins((PinAddress a, PinAddress b)[] wires)
		{
			IsSorted = false;

			// ---- Clear existing connections ----
			foreach (SimPin pin in InputPins) ClearSource(pin);
			foreach (SimPin pin in OutputPins) ClearTarget(pin);
			foreach (SimChip subChip in SubChips)
			{
				foreach (SimPin pin in subChip.OutputPins) ClearSource(pin);
				foreach (SimPin pin in subChip.InputPins) ClearTarget(pin);
			}

			// ---- Divide pins into groups that are connected together ----
			Dictionary<SimPin, List<SimPin>> groupByPin = new();
			List<(SimPin a, SimPin b)> connections = new();

			foreach ((PinAddress a, PinAddress b) in wires)
			{
				SimPin pinA, pinB;

				try
				{
					pinA = GetSimPinFromAddress(a);
					pinB = GetSimPinFromAddress(b);
				}
				catch (Exception)
				{
					continue; // Pin may no longer exist (see AddConnection)
				}

				if (pinA.BitCount != pinB.BitCount) continue;

				connections.Add((pinA, pinB));
				List<SimPin> groupA = GetGroup(pinA);
				List<SimPin> groupB = GetGroup(pinB);
				MergeGroups(groupA, groupB);
			}

			HashSet<SimPin> mergedBusOutputs = MergeBusesWithTwoWayPins();

			// ---- Create connections ----
			HashSet<List<SimPin>> joinedGroups = new();
			foreach ((SimPin a, SimPin b) in connections)
			{
				if (IsTwoWay(a) || IsTwoWay(b) || IsSource(a) == IsSource(b) || IsExtraBusTerminusConnection(a, b)) joinedGroups.Add(groupByPin[a]);
			}

			foreach ((SimPin a, SimPin b) in connections)
			{
				if (!joinedGroups.Contains(groupByPin[a])) Connect(a, b);
			}

			foreach (List<SimPin> group in joinedGroups)
			{
				bool hasTwoWayPin = group.Any(IsTwoWay);
				SimPin[] targetPins = group.Where(p => !IsSource(p)).ToArray();
				SimPin[] sourcePinsIfTwoWay = hasTwoWayPin ? group.Where(p => IsSource(p) && !mergedBusOutputs.Contains(p)).ToArray() : null;
				SimPin joinPin = SimPin.CreateJoinPin(this, (PinBitCount)group[0].BitCount, targetPins, sourcePinsIfTwoWay);

				foreach (SimPin pin in group)
				{
					pin.SetJoinPin(this, joinPin);
					if (!IsSource(pin) || mergedBusOutputs.Contains(pin)) continue;
					pin.ConnectedTargetPins = new[] { joinPin };
					joinPin.numInputConnections++;
				}

				if (joinPin.numInputConnections == 0) continue;

				foreach (SimPin pin in joinPin.JoinedTargetPins)
				{
					// (the two halves of a pin obviously don't count as a connection)
					pin.numInputConnections = hasTwoWayPin ? (ushort)(joinPin.numInputConnections - (IsTwoWay(pin) ? 1 : 0)) : (ushort)1;
				}
			}

			// ---- Reset pins that no longer receive a signal ----
			foreach (SimPin pin in OutputPins) ResetIfUnconnected(pin);
			foreach (SimChip subChip in SubChips)
			{
				foreach (SimPin pin in subChip.InputPins) ResetIfUnconnected(pin);
			}

			return;

			void MergeGroups(List<SimPin> groupA, List<SimPin> groupB)
			{
				if (groupA == groupB) return;
				groupA.AddRange(groupB);
				foreach (SimPin pin in groupB) groupByPin[pin] = groupA;
			}

			// A bus only passes on signals from its input to its output. That isn't enough if there's a two-way pin on it, so in that case treat both ends of it as a single pin.
			// Returns the output pins of those buses (since these are no longer needed as a source).
			HashSet<SimPin> MergeBusesWithTwoWayPins()
			{
				HashSet<SimPin> merged = new();
				bool foundAny;

				do
				{
					foundAny = false;
					foreach (SimChip subChip in SubChips)
					{
						if (!ChipTypeHelper.IsBusOriginType(subChip.ChipType) || merged.Contains(subChip.OutputPins[0])) continue;

						List<SimPin> inputGroup = GetGroup(subChip.InputPins[0]);
						List<SimPin> outputGroup = GetGroup(subChip.OutputPins[0]);
						if (!inputGroup.Any(IsTwoWay) && !outputGroup.Any(IsTwoWay)) continue;

						MergeGroups(inputGroup, outputGroup);
						merged.Add(subChip.OutputPins[0]);
						foundAny = true; // (there may now be a two-way pin on another bus that's connected to this one)
					}
				} while (foundAny);

				return merged;
			}

			List<SimPin> GetGroup(SimPin pin)
			{
				if (!groupByPin.TryGetValue(pin, out List<SimPin> group))
				{
					group = new List<SimPin> { pin };
					groupByPin.Add(pin, group);

					if (IsTwoWay(pin))
					{
						group.Add(pin.OtherHalf);
						groupByPin.Add(pin.OtherHalf, group);
					}
				}

				return group;
			}

			// Bus terminus only displays the signal of the bus, so anything else connected to it must be joined with the bus for its signal to go anywhere
			bool IsExtraBusTerminusConnection(SimPin source, SimPin target)
			{
				if (!IsBusTerminus(target)) return false;
				foreach ((SimPin a, SimPin b) in connections)
				{
					if (b == target && a != source) return true;
				}

				return false;
			}

			void ClearSource(SimPin pin)
			{
				pin.ConnectedTargetPins = Array.Empty<SimPin>();
				pin.SetJoinPin(this, null);
			}

			void ClearTarget(SimPin pin)
			{
				pin.numInputConnections = 0;
				pin.SetJoinPin(this, null);
			}

			static void ResetIfUnconnected(SimPin pin)
			{
				if (pin.numInputConnections > 0) return;
				PinState.SetAllDisconnected(ref pin.State);
				pin.latestSourceID = -1;
				pin.latestSourceParentChipID = -1;
			}
		}

		// Does this pin send a signal to other pins inside of this chip? (input pins of this chip, and output pins of its subchips)
		bool IsSource(SimPin pin) => pin.parentChip == this ? pin.isInput : !pin.isInput;

		static bool IsTwoWay(SimPin pin) => pin.OtherHalf != null;

		static bool IsBusTerminus(SimPin pin) => ChipTypeHelper.IsBusTerminusType(pin.parentChip.ChipType);

		static void Connect(SimPin sourcePin, SimPin targetPin)
		{
			Array.Resize(ref sourcePin.ConnectedTargetPins, sourcePin.ConnectedTargetPins.Length + 1);
			sourcePin.ConnectedTargetPins[^1] = targetPin;
			targetPin.numInputConnections++;
		}

		// Connect a source pin to a target pin.
		// Returns false if this is not possible because the pins should be joined instead (see SetConnectionsWithJoinedPins)
		public bool AddConnection(PinAddress sourcePinAddress, PinAddress targetPinAddress)
		{
			try
			{
				SimPin sourcePin = GetSimPinFromAddress(sourcePinAddress);
				SimPin targetPin = GetSimPinFromAddress(targetPinAddress);

				// Pin may have become wider (or narrower) since the wire was placed. In that case the wire isn't there anymore when the chip is opened, so it doesn't do anything here either.
				if (sourcePin.BitCount != targetPin.BitCount) return true;

				if (IsTwoWay(sourcePin) || IsTwoWay(targetPin) || IsSource(sourcePin) == IsSource(targetPin)) return false;
				if (targetPin.numInputConnections > 0 && IsBusTerminus(targetPin)) return false;

				Connect(sourcePin, targetPin);
				IsSorted = false;
			}
			catch (Exception)
			{
				// Can fail to find pin if player has edited an existing chip to remove the pin, and then a chip is opened which uses the old version of that modified chip.
				// In that case we just ignore the failure and no connection is made.
			}

			return true;
		}

		public void RemoveConnection(PinAddress sourcePinAddress, PinAddress targetPinAddress)
		{
			IsSorted = false;
			SimPin sourcePin = GetSimPinFromAddress(sourcePinAddress);
			SimPin removeTargetPin = GetSimPinFromAddress(targetPinAddress);

			// Remove first matching connection
			for (int i = 0; i < sourcePin.ConnectedTargetPins.Length; i++)
			{
				if (sourcePin.ConnectedTargetPins[i] == removeTargetPin)
				{
					SimPin[] newArray = new SimPin[sourcePin.ConnectedTargetPins.Length - 1];
					Array.Copy(sourcePin.ConnectedTargetPins, 0, newArray, 0, i);
					Array.Copy(sourcePin.ConnectedTargetPins, i + 1, newArray, i, sourcePin.ConnectedTargetPins.Length - i - 1);
					sourcePin.ConnectedTargetPins = newArray;

					removeTargetPin.numInputConnections -= 1;
					if (removeTargetPin.numInputConnections == 0)
					{
						PinState.SetAllDisconnected(ref removeTargetPin.State);
						removeTargetPin.latestSourceID = -1;
						removeTargetPin.latestSourceParentChipID = -1;
					}

					break;
				}
			}
		}
	}
}