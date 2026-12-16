using System;
using System.Collections.Generic;
using DLS.Description;
using DLS.Game;
using UnityEngine;

namespace DLS.Graphics
{
	// Finds all places where wires cross each other without being connected, so that this can be made visible.
	// If both are thin wires, then one of them hops over the other. Thick wires instead have a small gap on either side of them, such that they appear to be on top.
	public static class WireCrossings
	{
		public const float HopRadius = 0.075f;
		const float EndMargin = 0.04f; // (wires that merely touch each other are not considered to be crossing)

		public static readonly List<Crossing> All = new();
		public static int UpdateCount { get; private set; }

		static readonly Dictionary<WireInstance, List<Hop>> hops = new();
		static readonly Dictionary<WireInstance, List<Crossing>> gaps = new();
		static readonly Dictionary<WireInstance, List<Vector2>> points = new(); // all points on each wire where other wires cross or join it

		static readonly List<Segment> segments = new();
		static readonly Comparison<Segment> SegmentComparison = (a, b) => a.Min.x.CompareTo(b.Min.x);
		static readonly Comparison<Hop> HopComparison = (a, b) => a.SegmentIndex != b.SegmentIndex ? a.SegmentIndex.CompareTo(b.SegmentIndex) : a.Start.CompareTo(b.Start);
		static uint lastHash;
		static DevChipInstance lastChip;

		public static List<Hop> GetHops(WireInstance wire) => hops.GetValueOrDefault(wire);
		public static List<Crossing> GetGaps(WireInstance wire) => gaps.GetValueOrDefault(wire);
		public static List<Vector2> GetPoints(WireInstance wire) => points.GetValueOrDefault(wire);

		// Calculate everything again if the shape of any of the wires has changed. Returns true if that's the case.
		public static bool Update(DevChipInstance chip)
		{
			segments.Clear();
			uint hash = (uint)chip.Wires.Count;

			foreach (WireInstance wire in chip.Wires)
			{
				Vector2 prev = wire.GetWirePoint(0);
				AddToHash(prev);

				for (int i = 1; i < wire.WirePointCount; i++)
				{
					Vector2 next = wire.GetWirePoint(i);
					AddToHash(next);
					segments.Add(new Segment(wire, i - 1, prev, next));
					prev = next;
				}

				// (wires are replaced by new instances in some cases, such as when undoing something)
				hash = hash * 31 + (uint)System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(wire);
			}

			if (hash == lastHash && chip == lastChip) return false;

			lastHash = hash;
			lastChip = chip;
			Calculate(chip);
			return true;

			void AddToHash(Vector2 p)
			{
				hash = (hash ^ (uint)p.x.GetHashCode()) * 16777619;
				hash = (hash ^ (uint)p.y.GetHashCode()) * 16777619;
			}
		}

		static void Calculate(DevChipInstance chip)
		{
			UpdateCount++;
			All.Clear();
			hops.Clear();
			gaps.Clear();
			points.Clear();

			segments.Sort(SegmentComparison);

			for (int i = 0; i < segments.Count; i++)
			{
				Segment a = segments[i];

				for (int j = i + 1; j < segments.Count && segments[j].Min.x <= a.Max.x; j++)
				{
					Segment b = segments[j];
					if (a.Min.y > b.Max.y || b.Min.y > a.Max.y || a.Wire == b.Wire) continue;
					CheckIfCrossing(a, b);
				}
			}

			foreach (WireInstance wire in chip.Wires)
			{
				if (wire.SourceConnectionInfo.IsConnectedAtWire) AddPoint(wire.SourceConnectionInfo.connectedWire, wire.GetWirePoint(0));
				if (wire.TargetConnectionInfo.IsConnectedAtWire) AddPoint(wire.TargetConnectionInfo.connectedWire, wire.GetWirePoint(wire.WirePointCount - 1));
			}

			foreach (List<Hop> wireHops in hops.Values)
			{
				wireHops.Sort(HopComparison);

				// If hops are too close together then combine them
				for (int i = wireHops.Count - 1; i > 0; i--)
				{
					if (wireHops[i].SegmentIndex != wireHops[i - 1].SegmentIndex || wireHops[i].Start > wireHops[i - 1].End + 0.02f) continue;
					wireHops[i - 1] = new Hop(wireHops[i].SegmentIndex, wireHops[i - 1].Start, wireHops[i].End);
					wireHops.RemoveAt(i);
				}
			}
		}

		static void CheckIfCrossing(Segment a, Segment b)
		{
			// (if parallel, then there's no single point where they cross)
			float cross = a.Dir.x * b.Dir.y - a.Dir.y * b.Dir.x;
			if (Mathf.Abs(cross) < 0.05f) return;

			Vector2 offset = b.Start - a.Start;
			float dstA = (offset.x * b.Dir.y - offset.y * b.Dir.x) / cross;
			float dstB = (offset.x * a.Dir.y - offset.y * a.Dir.x) / cross;
			if (!IsOnSegment(a, dstA) || !IsOnSegment(b, dstB)) return;

			Vector2 point = a.Start + a.Dir * dstA;
			bool isHop = a.Wire.bitCount == PinBitCount.Bit1 && b.Wire.bitCount == PinBitCount.Bit1;
			bool aIsOver;

			if (isHop)
			{
				// Prefer to have the more horizontal wire hop over the other one, but only if there's space to do so
				float steepnessA = Mathf.Abs(a.Dir.y);
				float steepnessB = Mathf.Abs(b.Dir.y);
				aIsOver = Mathf.Abs(steepnessA - steepnessB) > 0.01f ? steepnessA < steepnessB : a.Wire.spawnOrder > b.Wire.spawnOrder;

				bool hasSpaceA = HasSpaceForHop(a, dstA);
				bool hasSpaceB = HasSpaceForHop(b, dstB);
				if (!hasSpaceA && !hasSpaceB) return;
				if (aIsOver ? !hasSpaceA : !hasSpaceB) aIsOver = !aIsOver;

				if (aIsOver) GetOrCreate(hops, a.Wire).Add(new Hop(a.Index, dstA - HopRadius, dstA + HopRadius));
				else GetOrCreate(hops, b.Wire).Add(new Hop(b.Index, dstB - HopRadius, dstB + HopRadius));
			}
			else aIsOver = DevSceneDrawer.WireOrderCompareIgnoringSignal(a.Wire, b.Wire) > 0;

			Crossing crossing = aIsOver ? new Crossing(a, b, point, isHop) : new Crossing(b, a, point, isHop);
			All.Add(crossing);
			AddPoint(a.Wire, point);
			AddPoint(b.Wire, point);
			if (!isHop) GetOrCreate(gaps, crossing.Over).Add(crossing);
		}

		static bool IsOnSegment(Segment segment, float dst)
		{
			// Corners of a wire belong to two segments, so leave out the last tiny bit to avoid counting the same crossing twice
			float marginStart = segment.Index == 0 ? EndMargin : 0.01f;
			float marginEnd = segment.Index == segment.Wire.WirePointCount - 2 ? EndMargin : 0.01f;
			return dst > marginStart && dst < segment.Length - marginEnd;
		}

		static bool HasSpaceForHop(Segment segment, float dst) => dst > HopRadius + 0.01f && dst < segment.Length - HopRadius - 0.01f;

		static void AddPoint(WireInstance wire, Vector2 point) => GetOrCreate(points, wire).Add(point);

		static List<T> GetOrCreate<T>(Dictionary<WireInstance, List<T>> lookup, WireInstance wire)
		{
			if (!lookup.TryGetValue(wire, out List<T> list)) lookup.Add(wire, list = new List<T>());
			return list;
		}

		public readonly struct Segment
		{
			public readonly WireInstance Wire;
			public readonly int Index;
			public readonly Vector2 Start;
			public readonly Vector2 Dir;
			public readonly float Length;
			public readonly Vector2 Min;
			public readonly Vector2 Max;

			public Segment(WireInstance wire, int index, Vector2 start, Vector2 end)
			{
				Wire = wire;
				Index = index;
				Start = start;
				Length = (end - start).magnitude;
				Dir = Length > 0 ? (end - start) / Length : Vector2.zero;
				Min = Vector2.Min(start, end);
				Max = Vector2.Max(start, end);
			}
		}

		// Part of a wire (measured by the distance from the start of the given segment) that goes over one or more other wires
		public readonly struct Hop
		{
			public readonly int SegmentIndex;
			public readonly float Start;
			public readonly float End;

			public Hop(int segmentIndex, float start, float end)
			{
				SegmentIndex = segmentIndex;
				Start = start;
				End = end;
			}
		}

		public readonly struct Crossing
		{
			public readonly WireInstance Over;
			public readonly WireInstance Under;
			public readonly Vector2 OverDir;
			public readonly Vector2 UnderDir;
			public readonly Vector2 Point;
			public readonly bool IsHop;

			public Crossing(Segment over, Segment under, Vector2 point, bool isHop)
			{
				Over = over.Wire;
				Under = under.Wire;
				OverDir = over.Dir;
				UnderDir = under.Dir;
				Point = point;
				IsHop = isHop;
			}
		}
	}
}
