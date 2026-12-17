using System;
using System.Collections.Generic;
using DLS.Graphics;
using Seb.Types;
using UnityEngine;

namespace DLS.Game
{
	// The points of a wire, along with the functions for changing its shape without losing the right angles.
	// (Note: axis 0 is horizontal, and axis 1 is vertical)
	public class WirePath
	{
		public const int NoAxis = -1;
		const float StraightTolerance = 0.03f;
		const float MinStubLength = DrawSettings.GridSize * 2; // how far a wire should go straight out of a pin before turning

		public readonly List<Vector2> Points = new();
		public readonly List<Segment> Segments = new();

		public struct Segment
		{
			// Which segments of the original wire has this been made from?
			public int FirstOriginal;
			public int LastOriginal;

			// Can this be moved sideways to make space for other wires?
			public bool IsFree;

			public bool CameFrom(int originalIndex) => originalIndex >= FirstOriginal && originalIndex <= LastOriginal;
		}

		// Info about where a wire starts or ends
		public struct End
		{
			public Vector2 Position;
			public Vector2 Dir; // direction in which the wire should leave from here (zero if it doesn't matter)
			public Bounds2D Bounds; // of the part that the wire is connected to
		}

		public WirePath(IEnumerable<Vector2> points)
		{
			Points.AddRange(points);
			for (int i = 0; i + 1 < Points.Count; i++) Segments.Add(new Segment { FirstOriginal = i, LastOriginal = i });
		}

		int OriginalSegmentCount => Segments.Count;

		public static int GetAxis(Vector2 a, Vector2 b)
		{
			Vector2 delta = b - a;
			float x = Mathf.Abs(delta.x), y = Mathf.Abs(delta.y);
			if (y <= StraightTolerance && x > y) return 0;
			if (x <= StraightTolerance && y > x) return 1;
			return NoAxis;
		}

		public int GetAxis(int segmentIndex) => GetAxis(Points[segmentIndex], Points[segmentIndex + 1]);

		// Connect the two ends of this wire to different positions than before. Wires that don't have right angles to begin with are simply stretched.
		public void MoveEnds(End start, End end)
		{
			RemoveDuplicatePoints();
			(int startAxis, bool leavesStart) = GetStartInfo(start.Dir);
			Reverse();
			(int endAxis, bool leavesEnd) = GetStartInfo(end.Dir);
			Reverse();

			float startStub = Mathf.Min(MinStubLength, Mathf.Abs((Points[1] - Points[0])[Mathf.Max(0, startAxis)]));
			float endStub = Mathf.Min(MinStubLength, Mathf.Abs((Points[^1] - Points[^2])[Mathf.Max(0, endAxis)]));

			MoveStart(start.Position);
			Reverse();
			MoveStart(end.Position);
			Reverse();

			// Don't let the wire go straight back into the part that it's coming from
			bool isPossible = true;
			if (leavesStart) isPossible &= TryKeepStub(start.Dir, startStub);
			Reverse();
			if (leavesEnd) isPossible &= TryKeepStub(end.Dir, endStub);
			Reverse();
			if (leavesStart) isPossible &= HasStub(start.Dir, startStub);

			if (!isPossible)
			{
				if (!leavesStart) start.Dir = GetDirTowards(start.Position, end.Position, startAxis);
				if (!leavesEnd) end.Dir = GetDirTowards(end.Position, start.Position, endAxis);
				if (start.Dir != Vector2.zero && end.Dir != Vector2.zero) Reconnect(start, end);
			}

			Simplify();
		}

		(int axis, bool leavesInDir) GetStartInfo(Vector2 dir)
		{
			int axis = GetAxis(0);
			return (axis, axis != NoAxis && Vector2.Dot(Points[1] - Points[0], dir) > StraightTolerance);
		}

		static Vector2 GetDirTowards(Vector2 from, Vector2 to, int axis)
		{
			Vector2 dir = Vector2.zero;
			if (axis != NoAxis) dir[axis] = to[axis] >= from[axis] ? 1 : -1;
			return dir;
		}

		void MoveStart(Vector2 newStart)
		{
			int axis = GetAxis(0);
			int last = Points.Count - 1;

			if (axis == NoAxis)
			{
				Points[0] = newStart;
				return;
			}

			// The points up to the next corner have to move sideways as well
			int across = 1 - axis;
			int corner = 1;
			while (corner < last && GetAxis(corner) == axis) corner++;

			if (corner < last)
			{
				bool nextIsAcross = GetAxis(corner) == across;
				float oldDelta = Points[corner + 1][across] - Points[corner][across];
				for (int i = 1; i <= corner; i++) SetCoord(i, across, newStart[across]);

				// If wire now has to go up instead of down, then its order relative to neighbouring wires may have to change as well
				bool isBetweenEnds = last == 3 && corner == 1 && GetAxis(Points[2], Points[3]) == axis;
				float newDelta = Points[corner + 1][across] - Points[corner][across];
				if (nextIsAcross && isBetweenEnds && oldDelta * newDelta < 0) SetFree(corner);
			}
			else if (Mathf.Abs(newStart[across] - Points[last][across]) > StraightTolerance)
			{
				// It's straight all the way to the other end, so two corners are needed
				while (Points.Count > 2) RemovePoint(1);
				float middle = SnapToGrid((newStart[axis] + Points[^1][axis]) / 2);
				Vector2 end = Points[^1];
				InsertPoint(0, MakePoint(axis, middle, newStart[across]));
				InsertPoint(1, MakePoint(axis, middle, end[across]));
				SetFree(1);
			}

			Points[0] = newStart;
		}

		bool HasStub(Vector2 dir, float length) => Vector2.Dot(Points[1] - Points[0], dir) >= length - 0.001f;

		// Make sure that the wire leaves its start in the given direction, by moving its first corner if necessary
		bool TryKeepStub(Vector2 dir, float length)
		{
			if (HasStub(dir, length)) return true;

			int axis = dir.x != 0 ? 0 : 1;
			bool canMoveCorner = Points.Count >= 4 && GetAxis(2) != 1 - axis && (GetAxis(1) == 1 - axis || Points[1] == Points[2]);
			if (!canMoveCorner) return false;

			float coord = Points[0][axis] + dir[axis] * length;
			SetCoord(1, axis, coord);
			SetCoord(2, axis, coord);
			SetFree(1);
			return true;
		}

		// Throw away the current shape, and connect the two ends in a simple way
		void Reconnect(End start, End end)
		{
			int originalCount = OriginalSegmentCount;
			int lastOriginal = 0;
			for (int i = 0; i < originalCount; i++) lastOriginal = Mathf.Max(lastOriginal, Segments[i].LastOriginal);

			Points.Clear();
			Segments.Clear();
			Points.AddRange(CreateConnection(start, end));
			for (int i = 0; i + 1 < Points.Count; i++) Segments.Add(new Segment { FirstOriginal = 0, LastOriginal = lastOriginal, IsFree = i > 0 && i + 2 < Points.Count });
		}

		// Simplest connection with right angles between two ends (parts that are in the way are ignored)
		public static List<Vector2> CreateConnection(End start, End end)
		{
			Vector2 a = start.Position, b = end.Position;
			Vector2 a1 = a + start.Dir * MinStubLength, b1 = b + end.Dir * MinStubLength;
			int axis = start.Dir.x != 0 ? 0 : 1;
			int across = 1 - axis;
			bool isSameAxis = end.Dir[across] == 0;

			if (!isSameAxis)
			{
				Vector2 corner = MakePoint(axis, b[axis], a[across]);
				bool isCornerInFront = Vector2.Dot(corner - a, start.Dir) >= MinStubLength && Vector2.Dot(corner - b, end.Dir) >= MinStubLength;
				return isCornerInFront ? new List<Vector2> { a, corner, b } : new List<Vector2> { a, a1, MakePoint(axis, a1[axis], b1[across]), b1, b };
			}

			if (start.Dir == end.Dir)
			{
				float furthest = start.Dir[axis] > 0 ? Mathf.Max(a1[axis], b1[axis]) : Mathf.Min(a1[axis], b1[axis]);
				return new List<Vector2> { a, MakePoint(axis, furthest, a[across]), MakePoint(axis, furthest, b[across]), b };
			}

			if (Vector2.Dot(b1 - a1, start.Dir) >= 0)
			{
				if (Mathf.Abs(a[across] - b[across]) <= StraightTolerance) return new List<Vector2> { a, b };
				float middle = SnapToGrid((a[axis] + b[axis]) / 2);
				return new List<Vector2> { a, MakePoint(axis, middle, a[across]), MakePoint(axis, middle, b[across]), b };
			}

			// The ends are facing away from each other, so go between the two parts if there's space, or otherwise around them
			float way;
			(End lower, End upper) = a[across] < b[across] ? (start, end) : (end, start);
			float lowerEdge = lower.Bounds.Max[across], upperEdge = upper.Bounds.Min[across];

			if (upperEdge - lowerEdge >= DrawSettings.GridSize * 2) way = (upperEdge + lowerEdge) / 2;
			else
			{
				float above = Mathf.Max(start.Bounds.Max[across], end.Bounds.Max[across]) + MinStubLength;
				float below = Mathf.Min(start.Bounds.Min[across], end.Bounds.Min[across]) - MinStubLength;
				way = above - Mathf.Max(a[across], b[across]) < Mathf.Min(a[across], b[across]) - below ? above : below;
			}

			way = SnapToGrid(way);
			return new List<Vector2> { a, a1, MakePoint(axis, a1[axis], way), MakePoint(axis, b1[axis], way), b1, b };
		}

		// How far can the given segment be moved sideways, without changing the rest of the wire too much?
		public (float min, float max, float preferred) GetFreeRange(int segmentIndex, Vector2 startDir, Vector2 endDir)
		{
			int axis = GetAxis(segmentIndex);
			int side = 1 - axis;
			float current = Points[segmentIndex][side];
			float min = float.MinValue, max = float.MaxValue;

			bool isAfterStart = segmentIndex == 1;
			bool isBeforeEnd = segmentIndex == Segments.Count - 2;
			if (isAfterStart) Limit(Points[0][side], startDir[side]);
			if (isBeforeEnd) Limit(Points[^1][side], endDir[side]);
			if (min > max) return (current, current, current);
			return (min, max, Mathf.Clamp(current, min, max));

			void Limit(float coord, float dir)
			{
				if (dir > 0) min = Mathf.Max(min, Mathf.Min(current, coord + MinStubLength));
				if (dir < 0) max = Mathf.Min(max, Mathf.Max(current, coord - MinStubLength));
			}
		}

		public void MoveSegment(int segmentIndex, int axisToMoveAlong, float coord)
		{
			SetCoord(segmentIndex, axisToMoveAlong, coord);
			SetCoord(segmentIndex + 1, axisToMoveAlong, coord);
		}

		// Remove all points which aren't at a corner (unless they're on a slanted part of the wire)
		public void Simplify()
		{
			RemoveDuplicatePoints();

			for (int i = Points.Count - 2; i > 0; i--)
			{
				int axis = GetExactAxis(i - 1);
				if (axis != NoAxis && axis == GetExactAxis(i)) RemovePoint(i);
			}

			RemoveDuplicatePoints();
		}

		int GetExactAxis(int segmentIndex)
		{
			Vector2 delta = Points[segmentIndex + 1] - Points[segmentIndex];
			const float tolerance = 0.002f;
			return Mathf.Abs(delta.y) < tolerance ? 0 : Mathf.Abs(delta.x) < tolerance ? 1 : NoAxis;
		}

		void RemoveDuplicatePoints()
		{
			for (int i = Points.Count - 1; i > 0 && Points.Count > 2; i--)
			{
				if ((Points[i] - Points[i - 1]).sqrMagnitude > 0.002f * 0.002f) continue;
				// (the very first and last points have to stay exactly where they are)
				RemovePoint(i == Points.Count - 1 ? i - 1 : i == 1 ? 1 : i);
			}
		}

		public void Reverse()
		{
			Points.Reverse();
			Segments.Reverse();
		}

		void RemovePoint(int index)
		{
			Segment a = Segments[index - 1], b = Segments[index];
			Segments[index - 1] = new Segment { FirstOriginal = Mathf.Min(a.FirstOriginal, b.FirstOriginal), LastOriginal = Mathf.Max(a.LastOriginal, b.LastOriginal), IsFree = false };
			Segments.RemoveAt(index);
			Points.RemoveAt(index);
		}

		void InsertPoint(int segmentIndex, Vector2 point)
		{
			Points.Insert(segmentIndex + 1, point);
			Segments.Insert(segmentIndex, Segments[segmentIndex]);
		}

		void SetFree(int segmentIndex)
		{
			Segment segment = Segments[segmentIndex];
			segment.IsFree = true;
			Segments[segmentIndex] = segment;
		}

		void SetCoord(int pointIndex, int axis, float value)
		{
			Vector2 point = Points[pointIndex];
			point[axis] = value;
			Points[pointIndex] = point;
		}

		static Vector2 MakePoint(int axis, float along, float across) => axis == 0 ? new Vector2(along, across) : new Vector2(across, along);

		static float SnapToGrid(float value) => GridHelper.SnapToGrid(value);
	}
}
