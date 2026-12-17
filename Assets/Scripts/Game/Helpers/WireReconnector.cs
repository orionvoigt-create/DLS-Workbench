using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using UnityEngine;

namespace DLS.Game
{
	// Functions for connecting the wires of a chip to different pins, without changing what they're connected to otherwise.
	// Note: these are only meant for chips that aren't being simulated (the result can then be applied to the actual chip, see DevChipInstance.ApplyState).
	public static class WireReconnector
	{
		// Wires that used to go to one of the given parts are connected to other pins instead (or removed if there isn't any).
		// Any wires that are no longer needed are removed, so afterwards there aren't any left which are connected to these parts.
		// Wires between the old parts are also removed, unless those should be connected to the other pins as well.
		// Returns the wires that need a new path to their pin (see WireRouter.ReconnectEnds).
		public static Changes MoveEnds(DevChipInstance chip, ISet<IMoveable> oldParts, Func<PinInstance, PinInstance> getNewPin, bool keepInnerWires = false)
		{
			bool IsOld(PinInstance pin) => oldParts.Contains(pin.parent);

			// If several wires go from the same signal to the same pin, then only one of them is needed
			ConnectedPins groups = new(chip, w => !IsOld(w.SourcePin) && !IsOld(w.TargetPin), part => !oldParts.Contains(part));
			HashSet<WireInstance> unusedWires = new();
			Dictionary<(PinInstance, PinInstance), WireInstance> usedWires = new();

			foreach (WireInstance wire in GetInOrderOfAttachment(chip.Wires))
			{
				if (IsOld(wire.SourcePin) == IsOld(wire.TargetPin))
				{
					if (keepInnerWires && IsOld(wire.SourcePin) && (getNewPin(wire.SourcePin) == null || getNewPin(wire.TargetPin) == null)) unusedWires.Add(wire);
					continue;
				}

				(PinInstance oldPin, PinInstance otherPin) = IsOld(wire.SourcePin) ? (wire.SourcePin, wire.TargetPin) : (wire.TargetPin, wire.SourcePin);
				PinInstance newPin = getNewPin(oldPin);
				if (newPin == null || !usedWires.TryAdd((newPin, groups.Find(otherPin)), wire)) unusedWires.Add(wire);
			}

			foreach (WireInstance wire in unusedWires) RemoveWire(chip, wire);

			// Wires which are attached to a wire between the old parts can no longer follow it
			Dictionary<WireInstance, Vector2[]> oldPoints = chip.Wires.ToDictionary(w => w, GetPoints);
			HashSet<WireInstance> innerWires = chip.Wires.Where(w => !keepInnerWires && IsOld(w.SourcePin) && IsOld(w.TargetPin)).ToHashSet();
			chip.Wires.RemoveAll(innerWires.Contains);

			Changes changes = new();

			foreach (WireInstance wire in chip.Wires)
			{
				bool hasSourceMoved = Reconnect(ref wire.SourceConnectionInfo), hasTargetMoved = Reconnect(ref wire.TargetConnectionInfo);
				if (hasSourceMoved && hasTargetMoved) changes.NewWires.Add(wire);
				else if (hasSourceMoved || hasTargetMoved) changes.MovedWires.Add((wire, oldPoints[wire], hasSourceMoved));
			}

			return changes;

			// Returns true if the end of the wire has to go somewhere else
			bool Reconnect(ref WireInstance.ConnectionInfo connection)
			{
				if (!IsOld(connection.pin)) return false;
				connection.pin = getNewPin(connection.pin);
				if (connection.IsConnectedAtWire && innerWires.Contains(connection.connectedWire)) connection.connectedWire = null;
				return !connection.IsConnectedAtWire;
			}
		}

		public class Changes
		{
			public readonly List<(WireInstance wire, Vector2[] oldPoints, bool hasSourceChanged)> MovedWires = new(); // these can follow their old path
			public readonly List<WireInstance> NewWires = new(); // these can't
		}

		// Remove a pin that only passes on a signal, by connecting everything that's wired to it directly to each other.
		// If possible, the first wire continues from one which fulfills the condition, to one which doesn't. Returns that wire (or null if nothing was connected there).
		public static WireInstance RemoveJunction(DevChipInstance chip, PinInstance junction, Func<WireInstance, bool> isFirst)
		{
			WireInstance[] attached = chip.Wires.Where(w => w.SourcePin == junction || w.TargetPin == junction).ToArray();

			if (attached.Length < 2)
			{
				foreach (WireInstance wire in attached) RemoveWire(chip, wire);
				return null;
			}

			WireInstance[] direct = attached.Where(w => !GetEnd(w, junction).IsConnectedAtWire).ToArray();
			WireInstance a, b;
			List<Vector2> points;
			WireInstance.ConnectionInfo start, end;
			Vector2 junctionPos = junction.GetWorldPos();

			if (direct.Length >= 2)
			{
				// Continue from one wire to the next
				a = direct.FirstOrDefault(isFirst) ?? direct[0];
				b = direct.FirstOrDefault(w => w != a && isFirst(w) != isFirst(a)) ?? direct.First(w => w != a);
				points = GetPointsTowards(a, a.TargetPin == junction);
				points.AddRange(GetPointsTowards(b, b.SourcePin == junction).Skip(1));
				(start, end) = (GetOtherEnd(a, junction), GetOtherEnd(b, junction));
			}
			else
			{
				// All of the others are attached somewhere along this wire. So, it doesn't have to go any further than the last one of them
				a = direct[0];
				List<Vector2> pointsFromJunction = GetPointsTowards(a, a.SourcePin == junction);
				b = chip.Wires.Where(w => w.IsConnectedToWire(a)).OrderBy(w => GetDistanceAlong(pointsFromJunction, GetAttachmentPoint(w, a))).First();
				bool isSourceAttached = b.SourceConnectionInfo.connectedWire == a;
				Vector2 attachmentPoint = GetAttachmentPoint(b, a);

				int segment = FindSegment(pointsFromJunction, attachmentPoint);
				points = pointsFromJunction.Skip(segment + 1).Reverse().ToList();
				points.AddRange(GetPointsTowards(b, isSourceAttached));
				(start, end) = (GetOtherEnd(a, junction), isSourceAttached ? b.TargetConnectionInfo : b.SourceConnectionInfo);
			}

			WirePath path = new(points);
			path.Simplify();
			int index = Mathf.Min(chip.Wires.IndexOf(a), chip.Wires.IndexOf(b));
			WireInstance combined = new(start, end, path.Points.ToArray(), a.spawnOrder) { Name = a.Name ?? b.Name };

			// All others are attached to the new wire
			List<(WireInstance wire, bool isSource, Vector2 point)> toAttach = new();

			foreach (WireInstance wire in chip.Wires)
			{
				if (wire == a || wire == b) continue;
				CheckEnd(wire.SourceConnectionInfo, 0, true);
				CheckEnd(wire.TargetConnectionInfo, wire.WirePointCount - 1, false);

				void CheckEnd(WireInstance.ConnectionInfo connection, int pointIndex, bool isSource)
				{
					bool isAttached = connection.connectedWire == a || connection.connectedWire == b;
					bool isAtJunction = connection.pin == junction && !connection.IsConnectedAtWire;
					if (isAttached || isAtJunction) toAttach.Add((wire, isSource, isAtJunction ? junctionPos : wire.GetWirePoint(pointIndex)));
				}
			}

			foreach ((WireInstance wire, bool isSource, Vector2 point) in toAttach)
			{
				WireInstance.ConnectionInfo connection = isSource ? wire.SourceConnectionInfo : wire.TargetConnectionInfo;
				connection.connectedWire = combined;
				connection.wireConnectionSegmentIndex = FindSegment(path.Points, point);
				connection.connectionPoint = point;
				if (isSource) wire.SourceConnectionInfo = connection;
				else wire.TargetConnectionInfo = connection;
			}

			chip.Wires.Remove(a);
			chip.Wires.Remove(b);
			chip.Wires.Insert(index, combined);
			CleanUp(chip);
			return combined;
		}

		// After wires have been connected to other pins: make sure that they go from source to target, and that wires which are attached to others agree with those about their pins
		public static void CleanUp(DevChipInstance chip)
		{
			WireInstance[] ordered = GetInOrderOfAttachment(chip.Wires).ToArray();

			foreach (WireInstance wire in ordered)
			{
				UpdatePin(ref wire.SourceConnectionInfo, wire.TargetConnectionInfo);
				UpdatePin(ref wire.TargetConnectionInfo, wire.SourceConnectionInfo);
				if (!wire.IsBusWire && !wire.SourcePin.IsSourcePin && wire.TargetPin.IsSourcePin) Flip(chip, wire);
			}

			// (wires must come after those that they're attached to)
			chip.Wires.Clear();
			chip.Wires.AddRange(ordered);

			static void UpdatePin(ref WireInstance.ConnectionInfo connection, WireInstance.ConnectionInfo otherEnd)
			{
				WireInstance parent = connection.connectedWire;
				if (parent == null) return;

				bool isValid = connection.pin == parent.SourcePin || connection.pin == parent.TargetPin_BusCorrected;
				if (isValid && (!parent.IsBusWire || otherEnd.IsConnectedAtWire)) return;
				connection.pin = otherEnd.IsConnectedAtWire ? parent.GetPinForConnectionFrom(otherEnd.connectedWire) : parent.GetPinForConnectionFrom(otherEnd.pin);
			}
		}

		// Remove a wire, such that others which are attached to it go all the way to the pin instead
		public static void RemoveWire(DevChipInstance chip, WireInstance wire)
		{
			chip.Wires.Remove(wire);
			foreach (WireInstance other in chip.Wires.Where(w => w.IsConnectedToWire(wire)).ToArray()) other.RemoveConnectionDependency(wire, chip);
		}

		static void Flip(DevChipInstance chip, WireInstance wire)
		{
			int lastSegment = wire.WirePointCount - 2;
			wire.SwapEnds();

			foreach (WireInstance other in chip.Wires)
			{
				if (other.SourceConnectionInfo.connectedWire == wire) other.SourceConnectionInfo.wireConnectionSegmentIndex = lastSegment - other.SourceConnectionInfo.wireConnectionSegmentIndex;
				if (other.TargetConnectionInfo.connectedWire == wire) other.TargetConnectionInfo.wireConnectionSegmentIndex = lastSegment - other.TargetConnectionInfo.wireConnectionSegmentIndex;
			}
		}

		// Wires that others are attached to come first (apart from that, the order stays the same)
		public static List<WireInstance> GetInOrderOfAttachment(IEnumerable<WireInstance> wires)
		{
			List<WireInstance> ordered = new();
			HashSet<WireInstance> added = new();
			foreach (WireInstance wire in wires) Add(wire);
			return ordered;

			void Add(WireInstance wire)
			{
				if (wire == null || !added.Add(wire)) return;
				Add(wire.SourceConnectionInfo.connectedWire);
				Add(wire.TargetConnectionInfo.connectedWire);
				ordered.Add(wire);
			}
		}

		public static Vector2[] GetPoints(WireInstance wire) => Enumerable.Range(0, wire.WirePointCount).Select(wire.GetWirePoint).ToArray();

		static List<Vector2> GetPointsTowards(WireInstance wire, bool isTowardsTarget)
		{
			List<Vector2> points = GetPoints(wire).ToList();
			if (!isTowardsTarget) points.Reverse();
			return points;
		}

		static WireInstance.ConnectionInfo GetEnd(WireInstance wire, PinInstance pin) => wire.SourcePin == pin ? wire.SourceConnectionInfo : wire.TargetConnectionInfo;
		static WireInstance.ConnectionInfo GetOtherEnd(WireInstance wire, PinInstance pin) => wire.SourcePin == pin ? wire.TargetConnectionInfo : wire.SourceConnectionInfo;
		static Vector2 GetAttachmentPoint(WireInstance wire, WireInstance parent) => wire.GetWirePoint(wire.SourceConnectionInfo.connectedWire == parent ? 0 : wire.WirePointCount - 1);

		static int FindSegment(IReadOnlyList<Vector2> points, Vector2 position)
		{
			int best = 0;
			float bestDistance = float.MaxValue;

			for (int i = 0; i + 1 < points.Count; i++)
			{
				float distance = (WireInstance.ClosestPointOnLineSegment(position, points[i], points[i + 1]) - position).magnitude;
				if (distance >= bestDistance - 0.0001f) continue;
				bestDistance = distance;
				best = i;
			}

			return best;
		}

		static float GetDistanceAlong(IReadOnlyList<Vector2> points, Vector2 position)
		{
			int segment = FindSegment(points, position);
			float distance = (position - points[segment]).magnitude;
			for (int i = 0; i < segment; i++) distance += (points[i + 1] - points[i]).magnitude;
			return distance;
		}

		// Pins which are connected to each other through the given wires and parts
		class ConnectedPins
		{
			readonly Dictionary<PinInstance, PinInstance> parents = new();

			public ConnectedPins(DevChipInstance chip, Func<WireInstance, bool> includeWire, Func<IMoveable, bool> includePart)
			{
				foreach (WireInstance wire in chip.Wires.Where(includeWire)) Join(wire.SourcePin, wire.TargetPin);

				foreach (SubChipInstance bus in chip.GetSubchips().Where(s => ChipTypeHelper.IsBusOriginType(s.ChipType) && includePart(s))) Join(bus.InputPins[0], bus.OutputPins[0]);
			}

			void Join(PinInstance a, PinInstance b) => parents[Find(a)] = Find(b);

			public PinInstance Find(PinInstance pin)
			{
				while (parents.TryGetValue(pin, out PinInstance parent) && parent != pin) pin = parent;
				return pin;
			}
		}
	}
}
