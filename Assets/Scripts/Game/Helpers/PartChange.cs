using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.SaveSystem;
using Seb.Types;
using UnityEngine;

namespace DLS.Game
{
	// Exchanges a part for a version of itself that has different pins (for example with another number of bits).
	// Wires stay connected if there's still a pin that they fit on, and are removed otherwise.
	public class PartChange
	{
		readonly DevChipInstance chip;
		readonly IMoveable[] newParts; // these have the same IDs as the old ones
		readonly Dictionary<PinAddress, PinInstance> newPins; // what each of the old pins has become

		PartChange(DevChipInstance chip, IMoveable[] newParts, Dictionary<PinAddress, PinInstance> newPins)
		{
			this.chip = chip;
			this.newParts = newParts;
			this.newPins = newPins;
		}

		// ---- Types of changes ----

		// Change the number of bits of a splitter, merger, bus or RAM. Returns null if there's another chip in the library that has the name of the new part
		public static PartChange ForBits(DevChipInstance chip, SubChipInstance part, VariablePart newVersion)
		{
			List<IMoveable> newParts = new();
			Dictionary<PinAddress, PinInstance> newPins = new();

			if (!TryExchange(part, newVersion)) return null;

			if (part.IsBus && chip.TryGetSubChipByID(part.LinkedBusPairID, out SubChipInstance otherEnd))
			{
				VariablePart otherVersion = newVersion.Type == ChipType.Bus ? VariablePart.BusTerminus(newVersion.BitCount) : VariablePart.Bus(newVersion.BitCount);
				if (!TryExchange(otherEnd, otherVersion)) return null;
			}

			return new PartChange(chip, newParts.ToArray(), newPins);

			bool TryExchange(SubChipInstance oldPart, VariablePart version)
			{
				ChipDescription newChip = Project.ActiveProject.chipLibrary.GetChipDescription(version.Name);
				if (newChip.ChipType != oldPart.ChipType) return false;

				// A leg of a splitter only stays the same if it still carries the same bits
				Dictionary<int, int> newPinIDs = new();
				int[][] newFolds = oldPart.ChipType == ChipType.Ram ? GetNewFolds(oldPart, newChip) : null;

				foreach (PinInstance oldPin in oldPart.AllPins)
				{
					if (TryFindNewPin(oldPart, oldPin, newChip, newFolds, out int id)) newPinIDs.Add(oldPin.Address.PinID, id);
				}

				SubChipDescription desc = DescriptionCreator.CreateSubChipDescription(oldPart);
				desc.Name = newChip.Name;
				desc.FoldedPins = newFolds;
				desc.UnusedPins = desc.UnusedPins?.Where(newPinIDs.ContainsKey).Select(id => newPinIDs[id]).ToArray();
				desc.OutputPinColourInfo = desc.OutputPinColourInfo?.Where(c => newPinIDs.ContainsKey(c.PinID)).Select(c => new OutputPinColourInfo(c.PinColour, newPinIDs[c.PinID])).ToArray();
				SubChipInstance newPart = new(newChip, desc);

				foreach (PinInstance oldPin in oldPart.AllPins)
				{
					if (newPinIDs.TryGetValue(oldPin.Address.PinID, out int id)) newPins.Add(oldPin.Address, newPart.AllPins.First(p => p.Address.PinID == id));
				}

				Align(chip, oldPart, newPart, newPins);
				newParts.Add(newPart);
				return true;
			}
		}

		// Change the direction or number of bits of an input/output pin
		public static PartChange ForPin(DevChipInstance chip, DevPinInstance pin, bool isInput, bool isTwoWay, PinBitCount bitCount)
		{
			DevPinInstance newPin = new(pin.GetDescriptionForType(isInput, isTwoWay, bitCount), isInput);

			// Only use the tall style if there's enough space for it
			if (newPin.IsTall && !pin.IsTall && IsBlocked(chip, newPin))
			{
				newPin.SetTall(false);
				newPin.Position = pin.Position;
			}

			return new PartChange(chip, new IMoveable[] { newPin }, new Dictionary<PinAddress, PinInstance> { { pin.Pin.Address, newPin.Pin } });
		}

		// Pins that have been folded stay that way, along with any new ones (such as A8 if there had only been A7 to A0 so far)
		static int[][] GetNewFolds(SubChipInstance oldPart, ChipDescription newChip)
		{
			int[][] oldGroups = PinFolding.FindGroups(oldPart.OriginalDescription);
			return PinFolding.GetValidFolds(newChip, PinFolding.FindGroups(newChip).Where(g => !IsUnfolded(g)).ToArray());

			bool IsUnfolded(int[] newGroup)
			{
				// (the last pin of a group is the one with the lowest number, which always exists)
				int[] oldGroup = oldGroups.FirstOrDefault(g => g[^1] == newGroup[^1]);
				return oldGroup != null && PinFolding.GetFold(oldPart.FoldedPins, PinFolding.GetWidePinID(oldGroup)) == null;
			}
		}

		static bool TryFindNewPin(SubChipInstance oldPart, PinInstance oldPin, ChipDescription newChip, int[][] newFolds, out int newPinID)
		{
			if (oldPart.ChipType == ChipType.Ram)
			{
				// Each bit always has the same pin
				int[] oldPins = PinFolding.GetFold(oldPart.FoldedPins, oldPin.Address.PinID) ?? new[] { oldPin.Address.PinID };
				int lowestPin = oldPins[^1];
				int[] newFold = newFolds?.FirstOrDefault(f => Array.IndexOf(f, lowestPin) != -1);
				newPinID = newFold == null ? lowestPin : PinFolding.GetWidePinID(newFold);
				return newFold == null ? newChip.InputPins.Concat(newChip.OutputPins).Any(p => p.ID == lowestPin) : newFold[^1] == lowestPin;
			}

			PinDescription[] newPins = oldPin.IsSourcePin ? newChip.OutputPins : newChip.InputPins;
			newPinID = newPins[0].ID;
			if (!ChipTypeHelper.IsConversionType(oldPart.ChipType)) return true;

			PinInstance[] oldLegs = SignalNames.GetLegs(oldPart);
			int legIndex = Array.IndexOf(oldLegs, oldPin);
			if (legIndex == -1) return true;

			int lowestBit = SignalNames.GetLowestBitOfLeg(oldLegs, legIndex);

			for (int i = newPins.Length - 1; i >= 0 && lowestBit >= 0; i--)
			{
				newPinID = newPins[i].ID;
				if (lowestBit == 0) return newPins[i].BitCount == oldPin.bitCount;
				lowestBit -= (int)newPins[i].BitCount;
			}

			return false;
		}

		// Place the new part such that its wires can stay where they are (as far as possible)
		static void Align(DevChipInstance chip, SubChipInstance oldPart, SubChipInstance newPart, Dictionary<PinAddress, PinInstance> newPins)
		{
			PinInstance anchor = oldPart.AllPins.Where(p => newPins.TryGetValue(p.Address, out PinInstance newPin) && newPin.bitCount == p.bitCount && chip.Nets.GetNet(p) != null)
				.OrderByDescending(p => oldPart.AllPins.Count(other => other.Side == p.Side)).FirstOrDefault();

			if (anchor != null) newPart.Position += anchor.GetWorldPos() - newPins[anchor.Address].GetWorldPos();
			else
			{
				// Shift it (by less than a grid cell) to keep the pins lined up with the grid
				Vector2 offset = newPart.SnapPoint - oldPart.SnapPoint;
				newPart.Position += new Vector2(GridHelper.SnapToGrid(offset.x), GridHelper.SnapToGrid(offset.y)) - offset;
			}

			if (IsBlocked(chip, newPart)) ChipMaker.MoveToFreeSpace(newPart, GetObstacles(chip, newPart));
		}

		static Bounds2D[] GetObstacles(DevChipInstance chip, IMoveable part) => chip.Elements.Where(e => e.ID != part.ID && e.IsObstacle).Select(e => e.BoundingBox).ToArray();

		static bool IsBlocked(DevChipInstance chip, IMoveable part) => GetObstacles(chip, part).Any(part.BoundingBox.Overlaps);

		// ---- Result ----

		// Wires that will be removed, since they no longer fit (the line of a bus doesn't count, since its number of bits changes along with the bus)
		public int LostWireCount => chip.Wires.Count(IsLost);

		bool IsLost(WireInstance wire)
		{
			bool isSourceChanged = IsChanged(wire.SourcePin), isTargetChanged = IsChanged(wire.TargetPin);
			if (!isSourceChanged && !isTargetChanged) return false;

			PinInstance source = isSourceChanged ? newPins.GetValueOrDefault(wire.SourcePin.Address) : wire.SourcePin;
			PinInstance target = isTargetChanged ? newPins.GetValueOrDefault(wire.TargetPin.Address) : wire.TargetPin;
			return source == null || target == null || source.bitCount != target.bitCount;
		}

		bool IsChanged(PinInstance pin) => newParts.Any(p => p.ID == pin.Address.PinOwnerID);

		// Get what the chip looks like afterwards (the chip itself isn't affected)
		public ChipState CreateState()
		{
			DevChipInstance copy = chip.CreateCopy();
			HashSet<IMoveable> oldParts = copy.Elements.Where(e => newParts.Any(p => p.ID == e.ID)).ToHashSet();

			foreach (WireInstance wire in copy.Wires.Where(IsLost).ToArray()) WireReconnector.RemoveWire(copy, wire);

			// The line of a bus
			for (int i = 0; i < copy.Wires.Count; i++)
			{
				WireInstance wire = copy.Wires[i];
				if (!IsChanged(wire.SourcePin) || !IsChanged(wire.TargetPin) || newPins[wire.SourcePin.Address].bitCount == wire.bitCount) continue;

				WireInstance.ConnectionInfo source = new() { pin = newPins[wire.SourcePin.Address] }, target = new() { pin = newPins[wire.TargetPin.Address] };
				copy.Wires[i] = new WireInstance(source, target, WireReconnector.GetPoints(wire), wire.spawnOrder) { Name = wire.Name };
			}

			WireReconnector.Changes changes = WireReconnector.MoveEnds(copy, oldParts, p => newPins.GetValueOrDefault(p.Address), true);
			foreach (IMoveable part in oldParts) copy.RemovePartOnly(part);

			foreach (IMoveable part in newParts)
			{
				if (part is SubChipInstance subChip) copy.AddNewSubChip(subChip, true);
				else copy.AddNewDevPin((DevPinInstance)part, true);
			}

			copy.SetElementOrder(chip.GetElementOrder());

			// Wires only need a new path if the pin is somewhere else now
			changes.MovedWires.RemoveAll(w => IsSamePlace(w.hasSourceChanged ? w.oldPoints[0] : w.oldPoints[^1], (w.hasSourceChanged ? w.wire.SourcePin : w.wire.TargetPin).GetWorldPos()));
			new WireRouter(copy).ReconnectEnds(changes.MovedWires, changes.NewWires);
			WireReconnector.CleanUp(copy);
			return new ChipState(copy);

			static bool IsSamePlace(Vector2 a, Vector2 b) => (a - b).sqrMagnitude < 0.00001f;
		}
	}
}
