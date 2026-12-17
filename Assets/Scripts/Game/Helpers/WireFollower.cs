using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Graphics;
using Seb.Types;
using UnityEngine;

namespace DLS.Game
{
	// Changes the shape of wires while the parts that they're connected to are being moved, such that they keep their right angles.
	// The result only depends on the original shapes and on where the parts are now (so moving something back also restores its wires).
	public class WireFollower
	{
		const float MinChange = 0.0001f;
		static readonly float LaneSpacing = DrawSettings.GridSize;

		readonly DevChipInstance chip; // (null if the wires haven't been added to a chip yet)
		readonly List<Wire> wires; // in order of attachment, meaning that wires which others are attached to come first

		class Wire
		{
			public WireInstance Instance;
			public object Net;
			public int Depth;
			public WireInstance.ShapeState OriginalState;
			public Vector2[] OriginalPoints;
			public WirePath Path; // current shape
			public bool IsChanged;
			public Vector2[] MovedPoints; // original points, after moving the whole wire along with the parts at both of its ends
			public Vector2 OriginalStartDir, OriginalEndDir; // directions in which the pins were facing
			public Vector2 ExpectedStartDir, ExpectedEndDir; // same, after moving the whole wire
			public Vector2 StartDir, EndDir;
			public float Width;
		}

		public WireFollower(DevChipInstance chip) : this(chip.Wires, new ChipNets(chip))
		{
			this.chip = chip;
		}

		public WireFollower(IEnumerable<WireInstance> wireInstances, ChipNets nets = null)
		{
			Dictionary<WireInstance, Wire> lookup = new();
			foreach (WireInstance wire in wireInstances) Add(wire);
			wires = lookup.Values.OrderBy(w => w.Depth).ToList();

			Wire Add(WireInstance instance)
			{
				if (instance == null) return null;
				if (lookup.TryGetValue(instance, out Wire wire)) return wire;

				Wire sourceWire = Add(instance.SourceConnectionInfo.connectedWire);
				Wire targetWire = Add(instance.TargetConnectionInfo.connectedWire);
				Vector2[] points = new Vector2[instance.WirePointCount];
				for (int i = 0; i < points.Length; i++) points[i] = instance.GetWirePoint(i);

				wire = new Wire
				{
					Instance = instance,
					Net = nets == null ? instance : nets.GetNet(instance),
					Depth = Mathf.Max(sourceWire?.Depth ?? -1, targetWire?.Depth ?? -1) + 1,
					OriginalState = instance.GetShapeState(),
					OriginalPoints = points,
					Path = new WirePath(points),
					OriginalStartDir = sourceWire == null ? CreateEnd(instance.SourcePin).Dir : Vector2.zero,
					OriginalEndDir = targetWire == null ? CreateEnd(instance.TargetPin).Dir : Vector2.zero,
					Width = ((int)instance.bitCount - 1) * DrawSettings.WireThickness * 2 * 0.925f + DrawSettings.WireThickness * 2
				};
				lookup.Add(instance, wire);
				return wire;
			}
		}

		// Update all wires to fit the current positions of the parts.
		// Optionally, some wires can first be moved as a whole (function should return null for all the others).
		public void Update(Func<WireInstance, Func<Vector2, Vector2>> getTransform = null, bool isTurning = true)
		{
			Dictionary<WireInstance, Wire> lookup = wires.ToDictionary(w => w.Instance, w => w);

			foreach (IGrouping<int, Wire> group in wires.GroupBy(w => w.Depth))
			{
				Wire[] changedWires = group.Where(UpdateWire).ToArray();
				ArrangeFreeSegments(changedWires);
				foreach (Wire wire in changedWires) Apply(wire);
			}

			if (chip != null) RouteTurnedWires();

			bool UpdateWire(Wire wire)
			{
				Func<Vector2, Vector2> transform = getTransform?.Invoke(wire.Instance);
				Vector2[] points = transform == null ? wire.OriginalPoints : wire.OriginalPoints.Select(transform).ToArray();
				WirePath.End start = GetEnd(wire.Instance.SourceConnectionInfo, wire.OriginalState.SourceSegmentIndex, points[0], points[1]);
				WirePath.End end = GetEnd(wire.Instance.TargetConnectionInfo, wire.OriginalState.TargetSegmentIndex, points[^1], points[^2]);

				bool haveEndsMoved = (start.Position - points[0]).magnitude > MinChange || (end.Position - points[^1]).magnitude > MinChange;
				bool isChanged = transform != null || haveEndsMoved || IsChanged(wire.Instance.SourceConnectionInfo) || IsChanged(wire.Instance.TargetConnectionInfo);

				if (!isChanged)
				{
					if (wire.IsChanged) Restore(wire);
					return false;
				}

				wire.IsChanged = true;
				wire.MovedPoints = points;
				wire.ExpectedStartDir = GetExpectedDir(isTurning ? transform : null, wire.OriginalPoints[0], wire.OriginalStartDir);
				wire.ExpectedEndDir = GetExpectedDir(isTurning ? transform : null, wire.OriginalPoints[^1], wire.OriginalEndDir);
				wire.StartDir = start.Dir;
				wire.EndDir = end.Dir;
				wire.Path = new WirePath(points);
				if (haveEndsMoved) wire.Path.MoveEnds(start, end);
				return true;
			}

			bool IsChanged(WireInstance.ConnectionInfo connection) => connection.IsConnectedAtWire && lookup[connection.connectedWire].IsChanged;

			WirePath.End GetEnd(WireInstance.ConnectionInfo connection, int originalSegmentIndex, Vector2 oldPosition, Vector2 neighbour)
			{
				if (connection.IsConnectedAtWire)
				{
					(Vector2 point, _) = FindAttachmentPoint(lookup[connection.connectedWire].Path, originalSegmentIndex, oldPosition, WirePath.GetAxis(oldPosition, neighbour));
					return new WirePath.End { Position = point, Bounds = new Bounds2D(point, point) };
				}

				return CreateEnd(connection.pin);
			}
		}

		// If a pin is facing a different way now, then the wire can't keep its shape
		void RouteTurnedWires()
		{
			List<(WireInstance, Vector2[], bool)> reconnect = new();
			List<WireInstance> routeAgain = new();

			foreach (Wire wire in wires)
			{
				if (!wire.IsChanged) continue;
				bool hasStartTurned = HasTurned(wire.StartDir, wire.ExpectedStartDir), hasEndTurned = HasTurned(wire.EndDir, wire.ExpectedEndDir);
				if (hasStartTurned && hasEndTurned) routeAgain.Add(wire.Instance);
				else if (hasStartTurned || hasEndTurned) reconnect.Add((wire.Instance, wire.MovedPoints, hasStartTurned));
			}

			if (routeAgain.Count + reconnect.Count == 0) return;

			WireRouter router = new(chip);
			router.ReconnectEnds(reconnect, routeAgain);

			static bool HasTurned(Vector2 dir, Vector2 expectedDir) => (dir - expectedDir).sqrMagnitude > 0.01f;
		}

		static Vector2 GetExpectedDir(Func<Vector2, Vector2> transform, Vector2 position, Vector2 dir) => transform == null ? dir : transform(position + dir) - transform(position);

		public static WirePath.End CreateEnd(PinInstance pin)
		{
			return new WirePath.End
			{
				Position = pin.GetWorldPos(),
				Dir = pin.parent is DevPinInstance devPin ? devPin.faceDir : pin.ForwardDir,
				Bounds = pin.parent.BoundingBox
			};
		}

		// Where should something be attached to a wire, after the shape of that wire has changed?
		static (Vector2 point, int segmentIndex) FindAttachmentPoint(WirePath path, int originalSegmentIndex, Vector2 oldPoint, int arrivalAxis)
		{
			(Vector2 point, int segmentIndex) best = default;
			float bestCost = float.MaxValue;

			for (int i = 0; i < path.Segments.Count; i++)
			{
				Vector2 point = WireInstance.ClosestPointOnLineSegment(oldPoint, path.Points[i], path.Points[i + 1]);
				Vector2 offset = point - oldPoint;
				float cost = Mathf.Abs(offset.x) + Mathf.Abs(offset.y);

				if (arrivalAxis != WirePath.NoAxis)
				{
					// Prefer making the other wire longer or shorter, instead of moving it sideways
					cost += Mathf.Abs(offset[1 - arrivalAxis]) * 2;
					if (path.GetAxis(i) == arrivalAxis) cost += 5;
				}

				if (!path.Segments[i].CameFrom(originalSegmentIndex)) cost += 20;
				if (cost >= bestCost) continue;

				bestCost = cost;
				best = (point, i);
			}

			return best;
		}

		void Apply(Wire wire)
		{
			WireInstance.ConnectionInfo source = wire.Instance.SourceConnectionInfo, target = wire.Instance.TargetConnectionInfo;
			int sourceSegment = wire.OriginalState.SourceSegmentIndex, targetSegment = wire.OriginalState.TargetSegmentIndex;
			if (source.IsConnectedAtWire) sourceSegment = GetSegmentIndex(source.connectedWire, sourceSegment, wire.Path.Points[0]);
			if (target.IsConnectedAtWire) targetSegment = GetSegmentIndex(target.connectedWire, targetSegment, wire.Path.Points[^1]);

			wire.Instance.ApplyShapeState(new WireInstance.ShapeState(wire.Path.Points.ToArray(), wire.Path.Points[0], wire.Path.Points[^1], sourceSegment, targetSegment, wire.Instance.Name));

			int GetSegmentIndex(WireInstance parent, int originalSegmentIndex, Vector2 point)
			{
				WirePath parentPath = wires.First(w => w.Instance == parent).Path;
				int best = 0;
				float bestCost = float.MaxValue;

				for (int i = 0; i < parentPath.Segments.Count; i++)
				{
					// (if it's attached at a corner, then prefer the same segment as before)
					float cost = (WireInstance.ClosestPointOnLineSegment(point, parentPath.Points[i], parentPath.Points[i + 1]) - point).magnitude;
					if (!parentPath.Segments[i].CameFrom(originalSegmentIndex)) cost += 0.01f;
					if (cost >= bestCost) continue;
					bestCost = cost;
					best = i;
				}

				return best;
			}
		}

		// Put everything back to how it was in the beginning
		public void Restore()
		{
			foreach (Wire wire in wires.Where(w => w.IsChanged)) Restore(wire);
		}

		static void Restore(Wire wire)
		{
			wire.IsChanged = false;
			wire.Path = new WirePath(wire.OriginalPoints);
			wire.Instance.ApplyShapeState(wire.OriginalState);
		}

		// Shapes of all changed wires, with the index of the wire in the chip
		public Dictionary<int, (WireInstance.ShapeState before, WireInstance.ShapeState after)> GetChanges()
		{
			Dictionary<int, (WireInstance.ShapeState, WireInstance.ShapeState)> changes = new();

			foreach (Wire wire in wires.Where(w => w.IsChanged))
			{
				WireInstance.ShapeState state = wire.Instance.GetShapeState();
				if (!state.Equals(wire.OriginalState)) changes.Add(chip.Wires.IndexOf(wire.Instance), (wire.OriginalState, state));
			}

			return changes;
		}

		// ---- Make sure that wires which got new corners don't end up on top of each other ----

		void ArrangeFreeSegments(Wire[] changedWires)
		{
			List<(Wire wire, int index)> freeSegments = new();

			foreach (Wire wire in changedWires)
			{
				for (int i = 1; i < wire.Path.Segments.Count - 1; i++)
				{
					if (wire.Path.Segments[i].IsFree && wire.Path.GetAxis(i) != WirePath.NoAxis) freeSegments.Add((wire, i));
				}
			}

			if (freeSegments.Count == 0) return;

			// Start with those in the middle, so that the others can be put to either side of them
			Vector2 centre = freeSegments.Aggregate(Vector2.zero, (sum, s) => sum + GetCentre(s.wire, s.index)) / freeSegments.Count;
			freeSegments = freeSegments.OrderBy(s => (GetCentre(s.wire, s.index) - centre).sqrMagnitude).ToList();

			HashSet<(Wire, int)> undecided = new();

			foreach ((Wire wire, int index) in freeSegments)
			{
				undecided.Add((wire, index - 1));
				undecided.Add((wire, index));
				undecided.Add((wire, index + 1));
			}

			foreach ((Wire wire, int index) in freeSegments)
			{
				PlaceFreeSegment(wire, index, undecided);
				undecided.Remove((wire, index - 1));
				undecided.Remove((wire, index));
				undecided.Remove((wire, index + 1));
			}

			static Vector2 GetCentre(Wire wire, int index) => (wire.Path.Points[index] + wire.Path.Points[index + 1]) / 2;
		}

		void PlaceFreeSegment(Wire wire, int index, HashSet<(Wire, int)> undecided)
		{
			const int maxSteps = 24;
			int axis = wire.Path.GetAxis(index);
			if (axis == WirePath.NoAxis) return;

			int side = 1 - axis;
			(float min, float max, float preferred) = wire.Path.GetFreeRange(index, wire.StartDir, wire.EndDir);
			List<(Wire wire, Vector2 a, Vector2 b)> others = GetSegmentsNear(wire, index, maxSteps * LaneSpacing, undecided);

			float bestCost = float.MaxValue;
			float best = preferred;

			for (int step = 0; step <= maxSteps; step++)
			{
				for (int sign = -1; sign <= 1; sign += 2)
				{
					if (step == 0 && sign == 1) continue;
					float coord = preferred + step * sign * LaneSpacing;
					if (coord < min - MinChange || coord > max + MinChange) continue;

					float cost = step * 0.1f + GetCost(coord);
					if (cost >= bestCost - MinChange) continue;
					bestCost = cost;
					best = coord;
				}

				if (bestCost <= step * 0.1f) break; // can't get any better
			}

			wire.Path.MoveSegment(index, side, best);

			float GetCost(float coord)
			{
				wire.Path.MoveSegment(index, side, coord);
				float cost = 0;
				for (int i = index - 1; i <= index + 1; i++) cost += GetCollisionCost(wire, wire.Path.Points[i], wire.Path.Points[i + 1], others);
				return cost;
			}
		}

		List<(Wire wire, Vector2 a, Vector2 b)> GetSegmentsNear(Wire wire, int index, float distance, HashSet<(Wire, int)> undecided)
		{
			Vector2 p0 = wire.Path.Points[index - 1], p1 = wire.Path.Points[index], p2 = wire.Path.Points[index + 1], p3 = wire.Path.Points[index + 2];
			Vector2 min = Vector2.Min(Vector2.Min(p0, p1), Vector2.Min(p2, p3)) - Vector2.one * distance;
			Vector2 max = Vector2.Max(Vector2.Max(p0, p1), Vector2.Max(p2, p3)) + Vector2.one * distance;
			List<(Wire, Vector2, Vector2)> segments = new();

			foreach (Wire other in wires)
			{
				if (other.Net == wire.Net) continue;

				for (int i = 0; i < other.Path.Segments.Count; i++)
				{
					Vector2 a = other.Path.Points[i], b = other.Path.Points[i + 1];
					if (Mathf.Max(a.x, b.x) < min.x || Mathf.Min(a.x, b.x) > max.x || Mathf.Max(a.y, b.y) < min.y || Mathf.Min(a.y, b.y) > max.y) continue;
					if (!undecided.Contains((other, i))) segments.Add((other, a, b));
				}
			}

			return segments;
		}

		static float GetCollisionCost(Wire wire, Vector2 a, Vector2 b, List<(Wire wire, Vector2 a, Vector2 b)> others)
		{
			const float overlapCost = 100;
			const float crossingCost = 4;
			float cost = 0;
			int axis = WirePath.GetAxis(a, b);
			if (axis == WirePath.NoAxis) return 0;
			int side = 1 - axis;
			float min = Mathf.Min(a[axis], b[axis]), max = Mathf.Max(a[axis], b[axis]);

			foreach ((Wire other, Vector2 otherA, Vector2 otherB) in others)
			{
				int otherAxis = WirePath.GetAxis(otherA, otherB);
				if (otherAxis == WirePath.NoAxis) continue;

				if (otherAxis == axis)
				{
					float requiredDistance = Mathf.Max(LaneSpacing, (wire.Width + other.Width) / 2 + 0.05f) - 0.01f;
					if (Mathf.Abs(a[side] - otherA[side]) >= requiredDistance) continue;
					float overlapLength = Mathf.Min(max, Mathf.Max(otherA[axis], otherB[axis])) - Mathf.Max(min, Mathf.Min(otherA[axis], otherB[axis]));
					if (overlapLength > 0.01f) cost += overlapCost + overlapLength;
				}
				else
				{
					bool crossesOther = otherA[axis] > min && otherA[axis] < max;
					bool isCrossed = a[side] > Mathf.Min(otherA[side], otherB[side]) && a[side] < Mathf.Max(otherA[side], otherB[side]);
					if (crossesOther && isCrossed) cost += crossingCost;
				}
			}

			return cost;
		}
	}
}
