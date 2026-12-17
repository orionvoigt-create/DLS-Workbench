using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using DLS.Description;
using DLS.Graphics;
using Seb.Types;
using UnityEngine;

namespace DLS.Game
{
	// Finds tidy paths for wires: at right angles, around chips, with as few corners and crossings as possible, and with space between them.
	// This is done by searching for the cheapest path on the grid, one wire at a time. Since each wire can only avoid those that have been routed
	// before it, this is repeated a few times (with all the other wires staying in place each time).
	public class WireRouter
	{
		// Costs are in units of grid cells travelled
		const float BendCost = 6;
		const float CrossingCost = 7;
		const float TouchCost = 80; // corner right on top of another wire
		const float OverlapCost = 200; // per cell
		const float InsideChipCost = 100; // per cell
		const float NextToWireCost = 0.6f; // per cell
		const float NextToChipCost = 0.4f; // per cell
		const float BehindPinCost = 3; // per cell (the name of an input/output pin is displayed there, and the outside of the circuit should stay empty)
		const float SameNetOverlapCost = 0.5f; // per cell (on top of a wire that this one is connected with anyway)
		const float SlantedCost = 60;
		const float CentreBias = 0.004f; // makes corners go halfway between the two ends if it doesn't matter otherwise

		const float Cell = DrawSettings.GridSize;
		const int StubCells = 2; // wires go straight out of a pin for at least this many cells
		const float Margin = 3;
		const long MaxMilliseconds = 2500; // after this, no more attempts are made to improve paths that have already been found

		readonly DevChipInstance chip;
		readonly ChipNets nets;
		readonly Dictionary<WireInstance, Wire> wires = new();

		// ---- Grid ----
		int minX, minY, width, height;
		float[] chipCosts; // cost for each grid point because of chips
		float chipCostsWireWidth; // width of the wire that these costs are for
		float[] horizontalCosts, verticalCosts; // cost of entering a grid point in each direction because of other wires
		byte[] wiresAtPoint; // which directions do other wires go in at this point?
		const byte HorizontalWire = 1, VerticalWire = 2, WireCorner = 4;

		// ---- Search state (there are two states for each point: having arrived horizontally, or vertically) ----
		float[] bestCosts;
		int[] previousStates;
		float[] goalCosts; // cost of finishing at each state (infinite if not possible)
		readonly List<int> goalStates = new();
		readonly MinHeap queue = new();

		class Wire
		{
			public WireInstance Instance;
			public ChipNets.Net Net;
			public float Width;
			public int Depth;
			public bool IsRouted; // (false if this still has to be routed, in which case it doesn't get in the way of others)
			public List<Vector2> Points;
			public int SourceSegmentIndex, TargetSegmentIndex;

			// Path that this wire has been following so far, starting at the end that has to be connected in a different way now.
			// If this exists, then the wire only goes a different way until it gets back onto its old path.
			public List<Vector2> OldPath;
			public bool IsOldPathReversed; // does the old path begin at the target end of the wire?

			// Get the part of the wire that's closest to the given point
			public int FindSegment(Vector2 point)
			{
				int best = 0;
				float bestDistance = float.MaxValue;

				for (int i = 0; i + 1 < Points.Count; i++)
				{
					float distance = (WireInstance.ClosestPointOnLineSegment(point, Points[i], Points[i + 1]) - point).sqrMagnitude;
					if (distance >= bestDistance) continue;
					bestDistance = distance;
					best = i;
				}

				return best;
			}
		}

		public WireRouter(DevChipInstance chip)
		{
			this.chip = chip;
			nets = new ChipNets(chip);

			foreach (WireInstance instance in chip.Wires) Add(instance);

			Wire Add(WireInstance instance)
			{
				if (instance == null) return null;
				if (wires.TryGetValue(instance, out Wire wire)) return wire;

				Wire source = Add(instance.SourceConnectionInfo.connectedWire), target = Add(instance.TargetConnectionInfo.connectedWire);
				wire = new Wire
				{
					Instance = instance,
					Net = nets.GetNet(instance),
					Width = WireLayoutHelper.GetTotalWidth(instance.bitCount),
					Depth = Mathf.Max(source?.Depth ?? -1, target?.Depth ?? -1) + 1,
					IsRouted = true,
					Points = Enumerable.Range(0, instance.WirePointCount).Select(instance.GetWirePoint).ToList(),
					SourceSegmentIndex = instance.SourceConnectionInfo.wireConnectionSegmentIndex,
					TargetSegmentIndex = instance.TargetConnectionInfo.wireConnectionSegmentIndex
				};

				wires.Add(instance, wire);
				return wire;
			}
		}

		// Get the given wires, along with all wires that are attached to them
		HashSet<Wire> WithAttachedWires(IEnumerable<Wire> wiresToExtend)
		{
			HashSet<Wire> all = wiresToExtend.ToHashSet();

			foreach (Wire wire in wires.Values.OrderBy(w => w.Depth))
			{
				if (IsConnectedTo(wire, all)) all.Add(wire);
			}

			return all;
		}

		// Find new paths for the given wires, as well as for all wires that are attached to them
		public void Route(IEnumerable<WireInstance> wiresToRoute, int numPasses = 3)
		{
			HashSet<Wire> toRoute = WithAttachedWires(wiresToRoute.Select(w => wires[w]));
			if (toRoute.Count == 0) return;

			CreateGrid(toRoute);
			RouteFromScratch(toRoute, numPasses);
			ApplyPaths(toRoute);
		}

		// Look for better paths for the given wires, as well as for all wires that are attached to them. Those that are fine already stay as they are.
		public void Tidy(IEnumerable<WireInstance> wiresToTidy)
		{
			const int maxPasses = 6;
			const float minImprovement = 4;

			HashSet<Wire> toRoute = WithAttachedWires(wiresToTidy.Select(w => wires[w]));
			if (toRoute.Count == 0) return;

			CreateGrid(toRoute);
			Stopwatch stopwatch = Stopwatch.StartNew();

			// Start over with those that can't stay the way they are
			RouteFromScratch(WithAttachedWires(toRoute.Where(HasToBeRouted)), 2);

			// Then try to improve them one by one (those with the most obvious problems first)
			List<List<Wire>> groups = toRoute.Select(w => WithAttachedWires(new[] { w }).OrderBy(other => other.Depth).ToList()).ToList();

			for (int pass = 0; pass < maxPasses; pass++)
			{
				bool hasImproved = false;

				foreach ((List<Wire> group, float avoidableCost) in groups.Select(g => (g, g.Sum(GetAvoidableCost))).OrderByDescending(g => g.Item2).ToList())
				{
					if (avoidableCost < minImprovement) break;
					if (stopwatch.ElapsedMilliseconds > MaxMilliseconds) break;

					float oldCost = group.Sum(GetCost);
					List<(List<Vector2> points, int sourceSegment, int targetSegment)> oldPaths = group.Select(w => (w.Points, w.SourceSegmentIndex, w.TargetSegmentIndex)).ToList();
					RouteGroup(group);

					if (group.Sum(GetCost) <= oldCost - minImprovement) hasImproved = true;
					else
					{
						for (int i = 0; i < group.Count; i++) (group[i].Points, group[i].SourceSegmentIndex, group[i].TargetSegmentIndex) = oldPaths[i];
					}
				}

				if (!hasImproved) break;
			}

			ApplyPaths(toRoute);
		}

		void RouteFromScratch(HashSet<Wire> toRoute, int numPasses)
		{
			Stopwatch stopwatch = Stopwatch.StartNew();

			// Wires which are attached to each other are always routed together
			List<List<Wire>> groups = new();
			foreach (Wire wire in toRoute.OrderBy(w => w.Depth))
			{
				List<Wire> group = groups.Find(g => IsConnectedTo(wire, g));
				if (group == null) groups.Add(new List<Wire> { wire });
				else group.Add(wire);
			}

			// The shortest ones have the least choice in where to go, so those come first
			groups = groups.OrderBy(g => GetDistance(g[0])).ToList();
			foreach (Wire wire in toRoute) wire.IsRouted = false;

			for (int pass = 0; pass < numPasses; pass++)
			{
				foreach (List<Wire> group in groups)
				{
					if (pass > 0 && stopwatch.ElapsedMilliseconds > MaxMilliseconds) return;
					RouteGroup(group);
				}
			}
		}

		// Find paths for a wire and all those that are attached to it
		void RouteGroup(List<Wire> group)
		{
			foreach (Wire wire in group) wire.IsRouted = false;

			foreach (Wire wire in group)
			{
				FindPath(wire);
				wire.IsRouted = true;
			}
		}

		static void ApplyPaths(IEnumerable<Wire> routedWires)
		{
			// (wires that are still the same are left alone, since even the smallest rounding error would count as a change)
			foreach (Wire wire in routedWires.Where(HasChanged).OrderBy(w => w.Depth))
			{
				wire.Instance.ApplyShapeState(new WireInstance.ShapeState(wire.Points.ToArray(), wire.Points[0], wire.Points[^1], wire.SourceSegmentIndex, wire.TargetSegmentIndex, wire.Instance.Name));
			}
		}

		static bool HasChanged(Wire wire)
		{
			WireInstance instance = wire.Instance;
			if (wire.Points.Count != instance.WirePointCount) return true;
			if (wire.SourceSegmentIndex != instance.SourceConnectionInfo.wireConnectionSegmentIndex || wire.TargetSegmentIndex != instance.TargetConnectionInfo.wireConnectionSegmentIndex) return true;

			for (int i = 0; i < wire.Points.Count; i++)
			{
				if ((wire.Points[i] - instance.GetWirePoint(i)).sqrMagnitude > 0.0001f * 0.0001f) return true;
			}

			return false;
		}

		static float GetDistance(Wire wire)
		{
			Vector2 offset = wire.Points[^1] - wire.Points[0];
			return Mathf.Abs(offset.x) + Mathf.Abs(offset.y);
		}

		// ---- Rating of paths ----

		bool HasToBeRouted(Wire wire)
		{
			for (int i = 0; i + 1 < wire.Points.Count; i++)
			{
				if (IsSlanted(wire.Points[i], wire.Points[i + 1])) return true;
			}

			GetProblemCost(wire, out bool isBlocked);
			return isBlocked;
		}

		static bool IsSlanted(Vector2 a, Vector2 b) => (b - a).magnitude > 0.03f && WirePath.GetAxis(a, b) == WirePath.NoAxis;

		// Same costs as when searching for a path, but based on the exact positions (wires don't have to be on the grid)
		float GetCost(Wire wire) => GetShapeCost(wire) + GetProblemCost(wire, out _);

		float GetAvoidableCost(Wire wire)
		{
			Vector2 offset = wire.Points[^1] - wire.Points[0];
			bool isStraight = Mathf.Min(Mathf.Abs(offset.x), Mathf.Abs(offset.y)) < 0.03f;
			return GetCost(wire) - GetDistance(wire) / Cell - (isStraight ? 0 : BendCost);
		}

		static float GetShapeCost(Wire wire)
		{
			float cost = (wire.Points.Count - 2) * BendCost;

			for (int i = 0; i + 1 < wire.Points.Count; i++)
			{
				Vector2 offset = wire.Points[i + 1] - wire.Points[i];
				cost += (Mathf.Abs(offset.x) + Mathf.Abs(offset.y)) / Cell;
				if (IsSlanted(wire.Points[i], wire.Points[i + 1])) cost += SlantedCost;
			}

			return cost;
		}

		// Cost of everything that's in the way (or at least close by)
		float GetProblemCost(Wire wire, out bool isBlocked)
		{
			float cost = 0;
			float overlapCost = 0;

			for (int i = 0; i + 1 < wire.Points.Count; i++)
			{
				Vector2 a = wire.Points[i], b = wire.Points[i + 1];
				bool isHorizontal = Mathf.Abs(b.x - a.x) >= Mathf.Abs(b.y - a.y);
				Bounds2D line = new(Vector2.Min(a, b), Vector2.Max(a, b));

				foreach (IMoveable element in chip.Elements)
				{
					if (!element.IsObstacle) continue;

					// (first and last part of the wire are allowed to go into the pin that they belong to)
					bool isOwnPin = (i == 0 && IsAtPinOf(wire.Instance.SourceConnectionInfo, element, b)) || (i + 2 == wire.Points.Count && IsAtPinOf(wire.Instance.TargetConnectionInfo, element, a));
					if (!isOwnPin) overlapCost += GetOverlap(element.BoundingBox, Mathf.Max(0.03f, wire.Width / 2)) * InsideChipCost;
					if (element is DevPinInstance devPin) cost += GetOverlap(GetAreaBehindPin(devPin), 0) * BehindPinCost;
				}

				float GetOverlap(Bounds2D box, float padding)
				{
					float overlapX = Mathf.Min(line.Right, box.Right + padding) - Mathf.Max(line.Left, box.Left - padding);
					float overlapY = Mathf.Min(line.Top, box.Top + padding) - Mathf.Max(line.Bottom, box.Bottom - padding);
					return overlapX < 0 || overlapY < 0 ? 0 : (isHorizontal ? overlapX : overlapY) / Cell;
				}
			}

			foreach (Wire other in wires.Values)
			{
				if (!other.IsRouted || other == wire) continue;
				float requiredDistance = (wire.Width + other.Width) / 2 + 0.005f;

				for (int i = 0; i + 1 < wire.Points.Count; i++)
				{
					for (int j = 0; j + 1 < other.Points.Count; j++)
					{
						float pairCost = GetCostOfPair(wire, i, other, j, requiredDistance);
						if (pairCost > TouchCost) overlapCost += pairCost;
						else cost += pairCost;
					}
				}
			}

			isBlocked = overlapCost > InsideChipCost;
			return cost + overlapCost;

			static bool IsAtPinOf(WireInstance.ConnectionInfo connection, IMoveable element, Vector2 nextPoint)
			{
				return !connection.IsConnectedAtWire && connection.pin.parent == element && Vector2.Dot(nextPoint - connection.pin.GetWorldPos(), GetPinDir(connection.pin)) > 0;
			}
		}

		static float GetCostOfPair(Wire wire, int segmentIndex, Wire other, int otherSegmentIndex, float requiredDistance)
		{
			Vector2 a = wire.Points[segmentIndex], b = wire.Points[segmentIndex + 1], c = other.Points[otherSegmentIndex], d = other.Points[otherSegmentIndex + 1];
			if (Mathf.Max(a.x, b.x) + Cell * 2 < Mathf.Min(c.x, d.x) || Mathf.Max(c.x, d.x) + Cell * 2 < Mathf.Min(a.x, b.x)) return 0;
			if (Mathf.Max(a.y, b.y) + Cell * 2 < Mathf.Min(c.y, d.y) || Mathf.Max(c.y, d.y) + Cell * 2 < Mathf.Min(a.y, b.y)) return 0;

			bool isHorizontal = Mathf.Abs(b.x - a.x) >= Mathf.Abs(b.y - a.y), isOtherHorizontal = Mathf.Abs(d.x - c.x) >= Mathf.Abs(d.y - c.y);
			int along = isHorizontal ? 0 : 1, across = 1 - along;

			if (isHorizontal == isOtherHorizontal)
			{
				float distance = Mathf.Abs(a[across] - c[across]);
				float overlap = Mathf.Min(Mathf.Max(a[along], b[along]), Mathf.Max(c[along], d[along])) - Mathf.Max(Mathf.Min(a[along], b[along]), Mathf.Min(c[along], d[along]));
				if (overlap <= 0.01f) return 0;

				if (wire.Net == other.Net) return distance < requiredDistance ? overlap / Cell * SameNetOverlapCost : 0;
				if (distance < requiredDistance) return TouchCost + overlap / Cell * OverlapCost;
				return distance < requiredDistance + Cell ? overlap / Cell * NextToWireCost : 0;
			}

			if (wire.Net == other.Net) return 0;

			// How far does each of them go past the other one?
			float before = c[along] - Mathf.Min(a[along], b[along]), after = Mathf.Max(a[along], b[along]) - c[along];
			float otherBefore = a[across] - Mathf.Min(c[across], d[across]), otherAfter = Mathf.Max(c[across], d[across]) - a[across];
			float nearest = Mathf.Min(Mathf.Min(before, after), Mathf.Min(otherBefore, otherAfter));
			if (nearest < -requiredDistance) return 0;

			return nearest < requiredDistance ? TouchCost / 2 : CrossingCost; // (corners are found twice)
		}

		// Find new paths for wires of which only one end has changed. The rest of the wire stays the same if possible.
		public void ReconnectEnds(IEnumerable<(WireInstance wire, Vector2[] oldPoints, bool hasSourceChanged)> wiresToReconnect, IEnumerable<WireInstance> otherWiresToRoute, int numPasses = 3)
		{
			List<WireInstance> toRoute = new(otherWiresToRoute);

			foreach ((WireInstance instance, Vector2[] oldPoints, bool hasSourceChanged) in wiresToReconnect)
			{
				Wire wire = wires[instance];
				wire.OldPath = hasSourceChanged ? oldPoints.ToList() : oldPoints.Reverse().ToList();
				wire.IsOldPathReversed = !hasSourceChanged;
				toRoute.Add(instance);
			}

			// Same for wires that are attached to these
			HashSet<Wire> changed = toRoute.Select(w => wires[w]).ToHashSet();

			foreach (Wire wire in wires.Values.OrderBy(w => w.Depth))
			{
				if (changed.Contains(wire) || !IsConnectedTo(wire, changed)) continue;
				changed.Add(wire);

				WireInstance source = wire.Instance.SourceConnectionInfo.connectedWire, target = wire.Instance.TargetConnectionInfo.connectedWire;
				bool isSourceAffected = source != null && changed.Contains(wires[source]), isTargetAffected = target != null && changed.Contains(wires[target]);
				if (isSourceAffected && isTargetAffected) continue;

				wire.OldPath = wire.Points.ToList();
				wire.IsOldPathReversed = isTargetAffected;
				if (isTargetAffected) wire.OldPath.Reverse();
			}

			Route(toRoute, numPasses);
		}

		bool IsConnectedTo(Wire wire, ICollection<Wire> others)
		{
			WireInstance source = wire.Instance.SourceConnectionInfo.connectedWire, target = wire.Instance.TargetConnectionInfo.connectedWire;
			return (source != null && others.Contains(wires[source])) || (target != null && others.Contains(wires[target]));
		}

		// ---- Grid ----

		void CreateGrid(IEnumerable<Wire> toRoute)
		{
			Bounds2D bounds = Bounds2D.CreateEmpty();

			foreach (Wire wire in toRoute)
			{
				foreach (Vector2 point in wire.OldPath ?? wire.Points) bounds = Bounds2D.Grow(bounds, point);
				bounds = Bounds2D.Grow(bounds, wire.Instance.SourcePin.parent.BoundingBox);
				bounds = Bounds2D.Grow(bounds, wire.Instance.TargetPin.parent.BoundingBox);
			}

			// (wires that these are attached to may go further than that)
			foreach (Wire wire in toRoute)
			{
				foreach (WireInstance parent in new[] { wire.Instance.SourceConnectionInfo.connectedWire, wire.Instance.TargetConnectionInfo.connectedWire })
				{
					if (parent == null) continue;
					foreach (Vector2 point in wires[parent].Points) bounds = Bounds2D.Grow(bounds, point);
				}
			}

			minX = Mathf.FloorToInt((bounds.Left - Margin) / Cell);
			minY = Mathf.FloorToInt((bounds.Bottom - Margin) / Cell);
			width = Mathf.CeilToInt((bounds.Right + Margin) / Cell) - minX + 1;
			height = Mathf.CeilToInt((bounds.Top + Margin) / Cell) - minY + 1;

			int numPoints = width * height;
			chipCosts = new float[numPoints];
			chipCostsWireWidth = -1;
			horizontalCosts = new float[numPoints];
			verticalCosts = new float[numPoints];
			wiresAtPoint = new byte[numPoints];
			bestCosts = new float[numPoints * 2];
			previousStates = new int[numPoints * 2];
			goalCosts = new float[numPoints * 2];
			Array.Fill(goalCosts, float.PositiveInfinity);
		}

		// Work out where the chips are (wider wires have to keep a larger distance from them)
		void UpdateChipCosts(float wireWidth)
		{
			if (chipCostsWireWidth == wireWidth) return;
			chipCostsWireWidth = wireWidth;
			Array.Clear(chipCosts, 0, chipCosts.Length);
			float blockedDistance = Mathf.Max(0.1f, wireWidth / 2 + 0.03f);

			foreach (IMoveable element in chip.Elements)
			{
				if (!element.IsObstacle) continue;
				Bounds2D box = element.BoundingBox;
				AddChipCost(box, blockedDistance + Cell, NextToChipCost);
				AddChipCost(box, blockedDistance, InsideChipCost);
				if (element is DevPinInstance devPin) AddChipCost(GetAreaBehindPin(devPin), 0, BehindPinCost);
			}

			void AddChipCost(Bounds2D box, float distance, float cost)
			{
				int x0 = Mathf.Max(0, Mathf.CeilToInt((box.Left - distance) / Cell) - minX), x1 = Mathf.Min(width - 1, Mathf.FloorToInt((box.Right + distance) / Cell) - minX);
				int y0 = Mathf.Max(0, Mathf.CeilToInt((box.Bottom - distance) / Cell) - minY), y1 = Mathf.Min(height - 1, Mathf.FloorToInt((box.Top + distance) / Cell) - minY);

				for (int y = y0; y <= y1; y++)
				{
					for (int x = x0; x <= x1; x++) chipCosts[y * width + x] = Mathf.Max(chipCosts[y * width + x], cost);
				}
			}
		}

		static Bounds2D GetAreaBehindPin(DevPinInstance devPin)
		{
			const float length = 4;
			const float padding = 0.5f;
			Bounds2D box = devPin.BoundingBox;
			return devPin.faceDir.x > 0 ? new Bounds2D(new Vector2(box.Left - length, box.Bottom - padding), new Vector2(box.Left, box.Top + padding)) : new Bounds2D(new Vector2(box.Right, box.Bottom - padding), new Vector2(box.Right + length, box.Top + padding));
		}

		// (positions halfway between two grid lines must always be rounded in the same direction, so that wires don't end up on top of each other)
		static int ToCell(float position) => Mathf.FloorToInt(position / Cell + 0.5f + 0.01f);

		int GetPointIndex(Vector2 position)
		{
			int x = Mathf.Clamp(ToCell(position.x) - minX, 0, width - 1);
			int y = Mathf.Clamp(ToCell(position.y) - minY, 0, height - 1);
			return y * width + x;
		}

		Vector2 GetPosition(int pointIndex) => new((pointIndex % width + minX) * Cell, (pointIndex / width + minY) * Cell);

		// Work out where the other wires are
		void UpdateWireCosts(Wire wireToRoute)
		{
			UpdateChipCosts(wireToRoute.Width);
			Array.Clear(horizontalCosts, 0, horizontalCosts.Length);
			Array.Clear(verticalCosts, 0, verticalCosts.Length);
			Array.Clear(wiresAtPoint, 0, wiresAtPoint.Length);

			foreach (Wire other in wires.Values)
			{
				if (!other.IsRouted) continue;

				if (other.Net == wireToRoute.Net)
				{
					for (int i = 0; i + 1 < other.Points.Count; i++) AddSameNetSegment(GetPointIndex(other.Points[i]), GetPointIndex(other.Points[i + 1]));
					continue;
				}

				float requiredDistance = (wireToRoute.Width + other.Width) / 2 + 0.03f;
				int blockedCells = Mathf.CeilToInt(requiredDistance / Cell) - 1;

				for (int i = 0; i + 1 < other.Points.Count; i++)
				{
					int ax = ToCell(other.Points[i].x) - minX, ay = ToCell(other.Points[i].y) - minY;
					int bx = ToCell(other.Points[i + 1].x) - minX, by = ToCell(other.Points[i + 1].y) - minY;

					if (ay == by) AddSegment(ax, bx, ay, true, blockedCells);
					else if (ax == bx) AddSegment(ay, by, ax, false, blockedCells);
					else
					{
						// (slanted)
						int steps = Mathf.Max(Mathf.Abs(bx - ax), Mathf.Abs(by - ay));
						for (int step = 0; step <= steps; step++) Mark(Mathf.RoundToInt(Mathf.Lerp(ax, bx, step / (float)steps)), Mathf.RoundToInt(Mathf.Lerp(ay, by, step / (float)steps)), HorizontalWire | VerticalWire);
					}

					if (i > 0) Mark(ax, ay, WireCorner);
				}
			}

			void AddSameNetSegment(int a, int b)
			{
				bool isHorizontal = a / width == b / width;
				if (!isHorizontal && a % width != b % width) return;
				for (int i = Mathf.Min(a, b); i <= Mathf.Max(a, b); i += isHorizontal ? 1 : width) (isHorizontal ? horizontalCosts : verticalCosts)[i] += SameNetOverlapCost;
			}

			void AddSegment(int from, int to, int line, bool isHorizontal, int blockedCells)
			{
				int lineCount = isHorizontal ? height : width;
				int start = Mathf.Max(0, Mathf.Min(from, to)), end = Mathf.Min((isHorizontal ? width : height) - 1, Mathf.Max(from, to));
				float[] costs = isHorizontal ? horizontalCosts : verticalCosts;

				for (int offset = -blockedCells - 1; offset <= blockedCells + 1; offset++)
				{
					int otherLine = line + offset;
					if (otherLine < 0 || otherLine >= lineCount) continue;
					float cost = Mathf.Abs(offset) <= blockedCells ? OverlapCost : NextToWireCost;

					for (int i = start; i <= end; i++) costs[isHorizontal ? otherLine * width + i : i * width + otherLine] += cost;
				}

				for (int i = start; i <= end; i++)
				{
					if (isHorizontal) Mark(i, line, HorizontalWire);
					else Mark(line, i, VerticalWire);
				}
			}

			void Mark(int x, int y, int flags)
			{
				if (x >= 0 && x < width && y >= 0 && y < height) wiresAtPoint[y * width + x] |= (byte)flags;
			}
		}

		// ---- Search ----

		static Vector2 GetPinDir(PinInstance pin) => pin.parent is DevPinInstance devPin ? devPin.faceDir : pin.ForwardDir;

		void FindPath(Wire wire)
		{
			WireInstance.ConnectionInfo source = wire.Instance.SourceConnectionInfo, target = wire.Instance.TargetConnectionInfo;
			List<Vector2> path = FindDirectPath(source, target);

			if (path == null)
			{
				UpdateWireCosts(wire);
				path = wire.IsOldPathReversed ? Search(target, source, wire.OldPath) : Search(source, target, wire.OldPath);
				if (wire.IsOldPathReversed) path?.Reverse();
			}

			FitToEnds(wire, path);
		}

		// Pins which are facing each other can simply be connected with a straight line, as long as there's nothing in between
		List<Vector2> FindDirectPath(WireInstance.ConnectionInfo source, WireInstance.ConnectionInfo target)
		{
			if (source.IsConnectedAtWire || target.IsConnectedAtWire) return null;

			Vector2 a = source.pin.GetWorldPos(), b = target.pin.GetWorldPos();
			Vector2 dir = GetPinDir(source.pin);
			if (Vector2.Dot(dir, GetPinDir(target.pin)) > -0.5f || Vector2.Dot(b - a, dir) <= 0 || WirePath.GetAxis(a, b) == WirePath.NoAxis) return null;

			Bounds2D line = new(Vector2.Min(a, b) - Vector2.one * 0.02f, Vector2.Max(a, b) + Vector2.one * 0.02f);
			bool isBlocked = chip.Elements.Any(e => e.IsObstacle && e != source.pin.parent && e != target.pin.parent && e.BoundingBox.Overlaps(line));
			return isBlocked ? null : new List<Vector2> { a, b };
		}

		List<Vector2> Search(WireInstance.ConnectionInfo source, WireInstance.ConnectionInfo target, List<Vector2> oldPath)
		{
			Dictionary<int, int> oldPathStates = new(); // states from which the old path can be followed to the end (with index of the next point)
			Array.Fill(bestCosts, float.PositiveInfinity);
			queue.Clear();
			goalStates.Clear();

			foreach ((int state, float cost) in GetEndStates(source, target))
			{
				goalStates.Add(state);
				goalCosts[state] = Mathf.Min(goalCosts[state], cost);
			}

			if (oldPath != null) AddOldPathGoals();

			int goalMinX = int.MaxValue, goalMaxX = int.MinValue, goalMinY = int.MaxValue, goalMaxY = int.MinValue;

			foreach (int state in goalStates)
			{
				int x = (state >> 1) % width, y = (state >> 1) / width;
				goalMinX = Mathf.Min(goalMinX, x);
				goalMaxX = Mathf.Max(goalMaxX, x);
				goalMinY = Mathf.Min(goalMinY, y);
				goalMaxY = Mathf.Max(goalMaxY, y);
			}

			float centreX = 0, centreY = 0;

			foreach ((int state, float cost) in GetEndStates(target, source, true))
			{
				int x = (state >> 1) % width, y = (state >> 1) / width;
				centreX = (x + (goalMinX + goalMaxX) / 2f) / 2;
				centreY = (y + (goalMinY + goalMaxY) / 2f) / 2;
				Reach(state, -1, cost);
			}

			int finalState = -1;
			const int finishedFlag = 1 << 30;

			while (queue.Count > 0)
			{
				(int state, float priority) = queue.Pop();

				if ((state & finishedFlag) != 0)
				{
					finalState = state & ~finishedFlag;
					break;
				}

				float cost = bestCosts[state];
				if (priority > cost + GetMinRemainingCost(state >> 1) + 0.001f) continue; // (has already been reached in a better way)

				if (!float.IsPositiveInfinity(goalCosts[state])) queue.Push(state | finishedFlag, cost + goalCosts[state]);

				int point = state >> 1;
				bool isVertical = (state & 1) != 0;
				int px = point % width, py = point / width;

				// Corner at this point
				float turnCost = BendCost + CentreBias * (Mathf.Abs(px - centreX) + Mathf.Abs(py - centreY));
				if (wiresAtPoint[point] != 0) turnCost += TouchCost;

				if (px > 0) TryMove(point - 1, false);
				if (px < width - 1) TryMove(point + 1, false);
				if (py > 0) TryMove(point - width, true);
				if (py < height - 1) TryMove(point + width, true);

				void TryMove(int nextPoint, bool moveVertically)
				{
					// (never turn around)
					if (previousStates[state] >> 1 == nextPoint && previousStates[state] != -1) return;

					float moveCost = 1 + chipCosts[nextPoint] + (moveVertically ? verticalCosts : horizontalCosts)[nextPoint];
					byte others = wiresAtPoint[nextPoint];

					if (others != 0)
					{
						if ((others & WireCorner) != 0) moveCost += TouchCost;
						else if ((others & (moveVertically ? HorizontalWire : VerticalWire)) != 0) moveCost += CrossingCost;
					}

					if (moveVertically != isVertical) moveCost += turnCost;
					Reach((nextPoint << 1) | (moveVertically ? 1 : 0), state, cost + moveCost);
				}
			}

			foreach (int state in goalStates) goalCosts[state] = float.PositiveInfinity;
			if (finalState == -1) return null;

			List<Vector2> path = GetPathTo(finalState);
			if (oldPathStates.TryGetValue(finalState, out int nextPointIndex))
			{
				JoinOldPath(path, oldPath, nextPointIndex);
			}

			return path;

			void AddOldPathGoals()
			{
				const float oldPathCostFactor = 0.5f; // prefer not to change anything
				float remainingCost = 0;

				for (int i = oldPath.Count - 2; i > 0; i--)
				{
					int a = GetPointIndex(oldPath[i]), b = GetPointIndex(oldPath[i + 1]);
					bool isHorizontal = a / width == b / width;
					if (a == b) continue;
					if (!isHorizontal && a % width != b % width) return;

					int step = isHorizontal ? Math.Sign(b - a) : Math.Sign(b - a) * width;

					for (int point = b; point != a + -step; point -= step)
					{
						if (point != b)
						{
							remainingCost += 1 + chipCosts[point] + (isHorizontal ? horizontalCosts : verticalCosts)[point];
							if ((wiresAtPoint[point] & (isHorizontal ? VerticalWire : HorizontalWire)) != 0) remainingCost += CrossingCost;
						}

						AddGoal(point, !isHorizontal, remainingCost * oldPathCostFactor, i + 1);
						AddGoal(point, isHorizontal, (remainingCost + BendCost) * oldPathCostFactor, i + 1);
					}

					remainingCost += BendCost;
				}
			}

			void AddGoal(int point, bool isVertical, float cost, int nextPointIndex)
			{
				int state = (point << 1) | (isVertical ? 1 : 0);
				if (cost >= goalCosts[state]) return;

				goalStates.Add(state);
				goalCosts[state] = cost;
				oldPathStates[state] = nextPointIndex;
			}

			void Reach(int state, int previousState, float cost)
			{
				if (cost >= bestCosts[state]) return;
				bestCosts[state] = cost;
				previousStates[state] = previousState;
				queue.Push(state, cost + GetMinRemainingCost(state >> 1));
			}

			float GetMinRemainingCost(int point)
			{
				int x = point % width, y = point / width;
				return Mathf.Max(0, goalMinX - x, x - goalMaxX) + Mathf.Max(0, goalMinY - y, y - goalMaxY);
			}
		}

		// Continue along the old path, starting on the way to the given point of it. The old path doesn't have to be on the grid, so the two must be lined up with each other.
		static void JoinOldPath(List<Vector2> path, List<Vector2> oldPath, int nextPointIndex)
		{
			// (the last point is the pin itself, which is added later on)
			List<Vector2> rest = oldPath.GetRange(nextPointIndex, oldPath.Count - 1 - nextPointIndex);
			int axis = WirePath.GetAxis(oldPath[nextPointIndex - 1], oldPath[nextPointIndex]);

			if (axis != WirePath.NoAxis)
			{
				int across = 1 - axis;
				int corner = path.Count - 1;
				while (corner > 0 && Mathf.Abs(path[corner][axis] - path[corner - 1][axis]) > Cell / 2) corner--;

				if (corner > 0)
				{
					// Move the new part, up to its last corner
					for (int i = corner; i < path.Count; i++) path[i] = WithCoord(path[i], across, oldPath[nextPointIndex][across]);
				}
				else
				{
					// The new part comes straight from the pin, so move the old part up to its next corner instead
					for (int i = 0; i < rest.Count; i++)
					{
						bool isCorner = nextPointIndex + i + 1 < oldPath.Count && WirePath.GetAxis(oldPath[nextPointIndex + i], oldPath[nextPointIndex + i + 1]) != axis;
						rest[i] = WithCoord(rest[i], across, path[^1][across]);
						if (isCorner) break;
					}
				}
			}

			path.AddRange(rest);
		}

		static Vector2 WithCoord(Vector2 point, int axis, float value)
		{
			point[axis] = value;
			return point;
		}

		// All states from which the given end of a wire can be reached. For a pin that's just a point straight in front of it, while other wires can be joined anywhere.
		IEnumerable<(int state, float cost)> GetEndStates(WireInstance.ConnectionInfo otherEnd, WireInstance.ConnectionInfo end, bool isStart = false)
		{
			if (!end.IsConnectedAtWire)
			{
				Vector2 dir = GetPinDir(end.pin);
				Vector2 stub = dir * (Cell * GetStubLength(end.pin, otherEnd));
				int state = GetPointIndex(end.pin.GetWorldPos() + stub) << 1;
				bool isVerticalPin = dir.y != 0;

				yield return (state | (isVerticalPin ? 1 : 0), 0);
				if (!isStart) yield return (state | (isVerticalPin ? 0 : 1), BendCost);
				yield break;
			}

			Wire parent = wires[end.connectedWire];

			for (int i = 0; i + 1 < parent.Points.Count; i++)
			{
				int a = GetPointIndex(parent.Points[i]), b = GetPointIndex(parent.Points[i + 1]);
				bool isHorizontal = a / width == b / width;
				if (!isHorizontal && a % width != b % width) continue; // (can't join slanted parts)

				int step = isHorizontal ? Math.Sign(b - a) : Math.Sign(b - a) * width;
				int count = step == 0 ? 0 : (b - a) / step;

				for (int j = 0; j <= count; j++)
				{
					// Leave some space to the pins at the ends
					const float nextToPinCost = 10;
					bool isNextToPin = (i == 0 && j < StubCells && !parent.Instance.SourceConnectionInfo.IsConnectedAtWire) || (i + 2 == parent.Points.Count && count - j < StubCells && !parent.Instance.TargetConnectionInfo.IsConnectedAtWire);
					float cost = isNextToPin ? nextToPinCost : 0;

					// (should be at a right angle to the other wire)
					yield return (((a + j * step) << 1) | (isHorizontal ? 1 : 0), cost);
				}
			}
		}

		// Parts may be so close together that there isn't much space in front of the pins
		static int GetStubLength(PinInstance pin, WireInstance.ConnectionInfo otherEnd)
		{
			if (otherEnd.IsConnectedAtWire) return StubCells;

			Vector2 dir = GetPinDir(pin);
			Vector2 offset = otherEnd.pin.GetWorldPos() - pin.GetWorldPos();
			bool areFacing = Vector2.Dot(dir, GetPinDir(otherEnd.pin)) < -0.5f;
			float distance = Vector2.Dot(offset, dir) / Cell;
			return areFacing && distance > 0 && distance < StubCells * 2 ? Mathf.Max(1, Mathf.FloorToInt(distance / 2)) : StubCells;
		}

		List<Vector2> GetPathTo(int finalState)
		{
			List<Vector2> points = new();
			int state = finalState;

			while (state != -1)
			{
				points.Add(GetPosition(state >> 1));
				state = previousStates[state];
			}

			points.Reverse();
			return points;
		}

		// The path is made up of grid points, so adjust it to start and end at exactly the right places
		void FitToEnds(Wire wire, List<Vector2> path)
		{
			WireInstance.ConnectionInfo source = wire.Instance.SourceConnectionInfo, target = wire.Instance.TargetConnectionInfo;
			WirePath.End start = GetEnd(source, path?[0] ?? wire.Points[0]), end = GetEnd(target, path?[^1] ?? wire.Points[^1]);

			if (path == null) path = WirePath.CreateConnection(start, end);
			else
			{
				// Add the part that goes straight into the pin
				if (!source.IsConnectedAtWire) path.Insert(0, GetStart(start));
				if (!target.IsConnectedAtWire) path.Add(GetStart(end));
			}

			WirePath wirePath = new(path);
			wirePath.Simplify();
			wirePath.MoveEnds(start, end);
			wire.Points = wirePath.Points;
			if (source.IsConnectedAtWire) LineUpWithNextPoint(source, 0, 1);
			if (target.IsConnectedAtWire) LineUpWithNextPoint(target, wire.Points.Count - 1, wire.Points.Count - 2);

			if (source.IsConnectedAtWire) wire.SourceSegmentIndex = wires[source.connectedWire].FindSegment(wire.Points[0]);
			if (target.IsConnectedAtWire) wire.TargetSegmentIndex = wires[target.connectedWire].FindSegment(wire.Points[^1]);

			Vector2 GetStart(WirePath.End pinEnd) => GetPosition(GetPointIndex(pinEnd.Position));

			// Move the point where this wire is attached to another one slightly along that wire, so that the last part is perfectly straight
			void LineUpWithNextPoint(WireInstance.ConnectionInfo connection, int index, int nextIndex)
			{
				Vector2 point = wire.Points[index], next = wire.Points[nextIndex];
				int axis = WirePath.GetAxis(point, next);
				if (axis == WirePath.NoAxis) return;

				Wire parent = wires[connection.connectedWire];
				int segment = parent.FindSegment(point);
				Vector2 a = parent.Points[segment], b = parent.Points[segment + 1];
				int across = 1 - axis;
				if (WirePath.GetAxis(a, b) != across) return;

				wire.Points[index] = WireInstance.ClosestPointOnLineSegment(WithCoord(point, across, next[across]), a, b);
			}

			WirePath.End GetEnd(WireInstance.ConnectionInfo connection, Vector2 position)
			{
				if (!connection.IsConnectedAtWire) return WireFollower.CreateEnd(connection.pin);

				Wire parent = wires[connection.connectedWire];
				int segment = parent.FindSegment(position);
				Vector2 point = WireInstance.ClosestPointOnLineSegment(position, parent.Points[segment], parent.Points[segment + 1]);
				return new WirePath.End { Position = point, Bounds = new Bounds2D(point, point) };
			}
		}

		// Queue from which the state with the lowest priority value is taken first
		class MinHeap
		{
			readonly List<(int state, float priority)> items = new();

			public int Count => items.Count;
			public void Clear() => items.Clear();

			public void Push(int state, float priority)
			{
				items.Add((state, priority));
				int i = items.Count - 1;

				while (i > 0)
				{
					int parent = (i - 1) / 2;
					if (items[parent].priority <= priority) break;
					items[i] = items[parent];
					i = parent;
				}

				items[i] = (state, priority);
			}

			public (int state, float priority) Pop()
			{
				(int, float) first = items[0];
				(int state, float priority) last = items[^1];
				items.RemoveAt(items.Count - 1);
				if (items.Count == 0) return first;

				int i = 0;
				while (true)
				{
					int child = i * 2 + 1;
					if (child >= items.Count) break;
					if (child + 1 < items.Count && items[child + 1].priority < items[child].priority) child++;
					if (items[child].priority >= last.priority) break;
					items[i] = items[child];
					i = child;
				}

				items[i] = last;
				return first;
			}
		}
	}
}
