using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Graphics;
using Seb.Types;
using UnityEngine;

namespace DLS.Game
{
	// Lines up parts along one of their edges, or puts equal gaps between them
	public static class PartArranger
	{
		public enum Edge
		{
			Left,
			Right,
			Top,
			Bottom
		}

		const float MinGap = DrawSettings.GridSize * 2;
		const float PositionStep = DrawSettings.GridSize / 2; // (parts stay on the grid)

		public static void Align(DevChipInstance chip, IReadOnlyList<IMoveable> selection, Edge edge)
		{
			IReadOnlyList<IMoveable> parts = GetPartsToArrange(selection);
			int axis = edge is Edge.Left or Edge.Right ? 0 : 1;
			bool isMax = edge is Edge.Right or Edge.Top;
			float[] edges = parts.Select(p => isMax ? GetBody(p).Max[axis] : GetBody(p).Min[axis]).ToArray();
			float target = isMax ? edges.Max() : edges.Min();

			Vector2[] offsets = new Vector2[parts.Count];
			for (int i = 0; i < parts.Count; i++) offsets[i][axis] = Round(target - edges[i]);

			// Parts that are next to each other would end up in the same place, so move those apart in the other direction
			int otherAxis = 1 - axis;
			int[] order = GetOrder(parts, otherAxis);

			for (int i = 1; i < order.Length; i++)
			{
				float end = order.Take(i).Max(index => parts[index].BoundingBox.Max[otherAxis] + offsets[index][otherAxis]);
				float start = parts[order[i]].BoundingBox.Min[otherAxis];
				if (start <= end) offsets[order[i]][otherAxis] = RoundUp(end + MinGap - start);
			}

			Move(chip, parts, offsets);
		}

		public static void Space(DevChipInstance chip, IReadOnlyList<IMoveable> selection, int axis)
		{
			IReadOnlyList<IMoveable> parts = GetPartsToArrange(selection);
			int[] order = GetOrder(parts, axis);
			Bounds2D[] bounds = order.Select(i => parts[i].BoundingBox).ToArray();
			float start = bounds[0].Min[axis], end = bounds[^1].Max[axis];
			float totalSize = bounds.Sum(b => b.Size[axis]);
			float gap = (end - start - totalSize) / (parts.Count - 1);

			if (gap < MinGap)
			{
				gap = MinGap;
				start = (start + end) / 2 - (totalSize + gap * (parts.Count - 1)) / 2;
			}

			Vector2[] offsets = new Vector2[parts.Count];

			for (int i = 0; i < order.Length; i++)
			{
				offsets[order[i]][axis] = Round(start - bounds[i].Min[axis]);
				start += bounds[i].Size[axis] + gap;
			}

			Move(chip, parts, offsets);
		}

		static void Move(DevChipInstance chip, IReadOnlyList<IMoveable> parts, Vector2[] offsets)
		{
			Dictionary<IMoveable, Vector2> offsetLookup = new();
			for (int i = 0; i < parts.Count; i++) offsetLookup.Add(parts[i], offsets[i]);

			if (chip.Elements.Any(e => e.IsObstacle && !offsetLookup.ContainsKey(e) && offsetLookup.Any(p => Bounds2D.Translate(p.Key.BoundingBox, p.Value).Overlaps(e.BoundingBox))))
			{
				Toast.Show("There's not enough space, something is in the way");
				return;
			}

			chip.UndoController.RecordChange(() =>
			{
				WireFollower wires = new(chip);
				foreach ((IMoveable part, Vector2 offset) in offsetLookup) part.Position += offset;
				wires.Update(GetWireTransform);
			});

			// Wires between parts that are moved by the same amount simply move along
			Func<Vector2, Vector2> GetWireTransform(WireInstance wire)
			{
				if (!offsetLookup.TryGetValue(wire.SourcePin.parent, out Vector2 offset) || !offsetLookup.TryGetValue(wire.TargetPin.parent, out Vector2 other)) return null;
				return offset == other && offset != Vector2.zero ? point => point + offset : null;
			}
		}

		// Notes stay where they are, unless nothing else is selected
		static IReadOnlyList<IMoveable> GetPartsToArrange(IReadOnlyList<IMoveable> selection)
		{
			IMoveable[] parts = selection.Where(p => p.IsObstacle).ToArray();
			return parts.Length > 1 ? parts : selection;
		}

		static int[] GetOrder(IReadOnlyList<IMoveable> parts, int axis) => Enumerable.Range(0, parts.Count).OrderBy(i => parts[i].BoundingBox.Centre[axis]).ToArray();

		// Use the edges of the chip itself, no matter if there are any pins sticking out
		static Bounds2D GetBody(IMoveable part) => part is SubChipInstance subChip ? Bounds2D.CreateFromCentreAndSize(subChip.Position, subChip.Size) : part.BoundingBox;

		static float Round(float value) => Mathf.Round(value / PositionStep) * PositionStep;
		static float RoundUp(float value) => Mathf.Ceil(value / PositionStep - 0.001f) * PositionStep;
	}
}
