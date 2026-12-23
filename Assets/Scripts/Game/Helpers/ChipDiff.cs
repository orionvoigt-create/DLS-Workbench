using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using Seb.Vis.Text.Rendering;
using UnityEngine;

namespace DLS.Game
{
	public enum ChangeKind
	{
		Added,
		Removed,
		Moved,
		Rewired,
		PinRenamed
	}

	// What's different between two versions of a chip (for COMPARE, under OLDER SAVES).
	// Parts and pins are matched by their IDs, and wires by the pins at both of their ends.
	public static class ChipDiff
	{
		const float MinMoveDistance = 0.01f;

		public class Change
		{
			public ChangeKind Kind;
			public int ElementID; // part or pin (for a wire: the part or pin that it goes into)
			public Vector2 OldPos;
			public Vector2 NewPos;
			public string Text;
			public bool IsPin; // (one of the chip's own pins, rather than a part)
			public string OldName; // (of a part that's gone, or a pin's old name)
			public WireDescription? OldWire; // (a wire that's changed: as it was, and as it is now)
			public WireDescription? NewWire;
		}

		public static List<Change> Compare(ChipDescription older, ChipDescription newer)
		{
			List<Change> changes = new();
			if (older == null || newer == null) return changes;

			// ---- Parts ----
			Dictionary<int, SubChipDescription> oldParts = ByID(older.SubChips ?? new SubChipDescription[0], s => s.ID);
			Dictionary<int, SubChipDescription> newParts = ByID(newer.SubChips ?? new SubChipDescription[0], s => s.ID);
			HashSet<int> addedOrRemoved = new();

			foreach (SubChipDescription part in newer.SubChips ?? new SubChipDescription[0])
			{
				if (!oldParts.TryGetValue(part.ID, out SubChipDescription old))
				{
					changes.Add(new Change { Kind = ChangeKind.Added, ElementID = part.ID, NewPos = part.Position, OldPos = part.Position, Text = $"Added {PartName(part)}" });
					addedOrRemoved.Add(part.ID);
				}
				else if ((old.Position - part.Position).sqrMagnitude > MinMoveDistance * MinMoveDistance)
				{
					changes.Add(new Change { Kind = ChangeKind.Moved, ElementID = part.ID, OldPos = old.Position, NewPos = part.Position, Text = $"Moved {PartName(part)}" });
				}
			}

			foreach (SubChipDescription part in older.SubChips ?? new SubChipDescription[0])
			{
				if (newParts.ContainsKey(part.ID)) continue;
				changes.Add(new Change { Kind = ChangeKind.Removed, ElementID = part.ID, OldPos = part.Position, NewPos = part.Position, Text = $"Removed {PartName(part)}", OldName = part.Name });
				addedOrRemoved.Add(part.ID);
			}

			// ---- The chip's own pins ----
			PinDescription[] oldPins = AllPins(older);
			Dictionary<int, PinDescription> newPins = ByID(AllPins(newer), p => p.ID);
			Dictionary<int, PinDescription> oldPinsByID = ByID(oldPins, p => p.ID);

			foreach (PinDescription pin in AllPins(newer))
			{
				if (!oldPinsByID.TryGetValue(pin.ID, out PinDescription old))
				{
					changes.Add(new Change { Kind = ChangeKind.Added, ElementID = pin.ID, IsPin = true, NewPos = pin.Position, OldPos = pin.Position, Text = $"Added pin {Plain(pin.Name)}" });
					addedOrRemoved.Add(pin.ID);
					continue;
				}

				if (old.Name != pin.Name) changes.Add(new Change { Kind = ChangeKind.PinRenamed, ElementID = pin.ID, IsPin = true, OldPos = old.Position, NewPos = pin.Position, OldName = old.Name, Text = $"Renamed pin {Plain(old.Name)} to {Plain(pin.Name)}" });
				if ((old.Position - pin.Position).sqrMagnitude > MinMoveDistance * MinMoveDistance) changes.Add(new Change { Kind = ChangeKind.Moved, ElementID = pin.ID, IsPin = true, OldPos = old.Position, NewPos = pin.Position, Text = $"Moved pin {Plain(pin.Name)}" });
			}

			foreach (PinDescription pin in oldPins)
			{
				if (newPins.ContainsKey(pin.ID)) continue;
				changes.Add(new Change { Kind = ChangeKind.Removed, ElementID = pin.ID, IsPin = true, OldPos = pin.Position, NewPos = pin.Position, OldName = pin.Name, Text = $"Removed pin {Plain(pin.Name)}" });
				addedOrRemoved.Add(pin.ID);
			}

			// ---- Wires (leaving out those of parts and pins that have been added or removed: they belong to that change) ----
			List<WireDescription> oldWires = (older.Wires ?? new WireDescription[0]).Where(w => !TouchesAny(w, addedOrRemoved)).ToList();
			List<WireDescription> newWires = (newer.Wires ?? new WireDescription[0]).Where(w => !TouchesAny(w, addedOrRemoved)).ToList();
			List<WireDescription> gone = oldWires.Where(o => !newWires.Any(n => SameConnection(o, n))).ToList();
			List<WireDescription> made = newWires.Where(n => !oldWires.Any(o => SameConnection(o, n))).ToList();

			// A wire that now goes from the same place to somewhere else (or into the same place from somewhere else) is one change
			foreach (WireDescription wire in made)
			{
				int match = gone.FindIndex(o => PinAddress.Equals(o.SourcePinAddress, wire.SourcePinAddress) || PinAddress.Equals(o.TargetPinAddress, wire.TargetPinAddress));
				WireDescription? old = match >= 0 ? gone[match] : null;
				if (match >= 0) gone.RemoveAt(match);

				string into = PinName(newer, wire.TargetPinAddress);
				string text = old == null ? $"New wire into {into}" : PinAddress.Equals(old.Value.TargetPinAddress, wire.TargetPinAddress) ? $"Rewired {into}: now from {PinName(newer, wire.SourcePinAddress)}" : $"Rewired {PinName(newer, wire.SourcePinAddress)}: now into {into}";
				changes.Add(new Change { Kind = ChangeKind.Rewired, ElementID = wire.TargetPinAddress.PinOwnerID, OldPos = Middle(old ?? wire), NewPos = Middle(wire), Text = text, OldWire = old, NewWire = wire });
			}

			foreach (WireDescription wire in gone)
			{
				changes.Add(new Change { Kind = ChangeKind.Rewired, ElementID = wire.TargetPinAddress.PinOwnerID, OldPos = Middle(wire), NewPos = Middle(wire), Text = $"Removed wire into {PinName(older, wire.TargetPinAddress)}", OldWire = wire });
			}

			return changes;
		}

		// (a damaged file could have the same ID twice: the first one counts)
		static Dictionary<int, T> ByID<T>(IEnumerable<T> items, System.Func<T, int> getID)
		{
			Dictionary<int, T> byID = new();
			foreach (T item in items) byID.TryAdd(getID(item), item);
			return byID;
		}

		static PinDescription[] AllPins(ChipDescription chip) => (chip.InputPins ?? new PinDescription[0]).Concat(chip.OutputPins ?? new PinDescription[0]).ToArray();

		static bool TouchesAny(WireDescription wire, HashSet<int> owners) => owners.Contains(wire.SourcePinAddress.PinOwnerID) || owners.Contains(wire.TargetPinAddress.PinOwnerID);

		static bool SameConnection(WireDescription a, WireDescription b) =>
			PinAddress.Equals(a.SourcePinAddress, b.SourcePinAddress) && PinAddress.Equals(a.TargetPinAddress, b.TargetPinAddress) && a.ConnectionType == b.ConnectionType;

		static Vector2 Middle(WireDescription wire)
		{
			if (wire.Points == null || wire.Points.Length == 0) return Vector2.zero;
			return (wire.Points[0] + wire.Points[^1]) / 2;
		}

		static string PartName(SubChipDescription part) => Plain(string.IsNullOrWhiteSpace(part.Label) ? part.Name : part.Label);

		static string Plain(string name) => StyledChar.RemoveStyles(name ?? "");

		// Such as "B of AND", or "OUT" for one of the chip's own pins
		static string PinName(ChipDescription chip, PinAddress address)
		{
			PinDescription[] pins = AllPins(chip);
			foreach (PinDescription pin in pins)
			{
				if (pin.ID == address.PinOwnerID) return Plain(pin.Name);
			}

			foreach (SubChipDescription part in chip.SubChips ?? new SubChipDescription[0])
			{
				if (part.ID != address.PinOwnerID) continue;
				string pinName = null;
				ChipLibrary library = Project.ActiveProject?.chipLibrary;
				if (library != null && library.TryGetChipDescription(part.Name, out ChipDescription partChip))
				{
					pinName = AllPins(partChip).FirstOrDefault(p => p.ID == address.PinID).Name;
				}

				return pinName == null ? PartName(part) : $"{Plain(pinName)} of {PartName(part)}";
			}

			return "a pin";
		}
	}
}
