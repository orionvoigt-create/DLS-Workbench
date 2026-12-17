using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Graphics;
using DLS.SaveSystem;
using DLS.Simulation;
using Seb.Types;
using UnityEngine;

namespace DLS.Game
{
	// Replaces a chip with the parts that are inside of it
	public class ChipUnpacker
	{
		const float Padding = DrawSettings.GridSize * 3;

		public readonly ChipState State; // of the chip that contains the unpacked one
		public readonly PartLink[] Links;
		public readonly int[] PartIDs;
		public readonly string[] MissingChips; // parts that couldn't be put there, since they're no longer in the library

		public ChipUnpacker(DevChipInstance chip, SubChipInstance originalSubChip)
		{
			DevChipInstance copy = chip.CreateCopy();
			PinFolder folder = new(copy);
			folder.UnfoldAll(originalSubChip.ID); // (the parts inside are connected to the individual pins)
			folder.TidyWires();
			copy.TryGetSubChipByID(originalSubChip.ID, out SubChipInstance subChip);
			ChipFragment.Contents contents = ChipFragment.Instantiate(subChip.Description, copy, true);

			// ---- Make space ----
			Bounds2D contentBounds = GetBounds(contents);
			Vector2 offset = GridHelper.SnapToGrid(subChip.Position - contentBounds.Centre);
			Bounds2D area = Bounds2D.Translate(contentBounds, offset);
			MakeSpace(copy, subChip, Bounds2D.Grow(area, Padding * 2));

			// ---- Add the parts ----
			foreach (IMoveable element in contents.Elements) element.Position += offset;

			foreach (WireInstance wire in contents.Wires)
			{
				WireInstance.ShapeState shape = wire.GetShapeState();
				wire.ApplyShapeState(new WireInstance.ShapeState(shape.Points.Select(p => p + offset).ToArray(), shape.SourceConnectionPoint + offset, shape.TargetConnectionPoint + offset, shape.SourceSegmentIndex, shape.TargetSegmentIndex, shape.Name));
			}

			HashSet<WireInstance> outerWires = copy.Wires.ToHashSet();
			DevPinInstance[] innerPins = contents.Elements.OfType<DevPinInstance>().ToArray();

			foreach (IMoveable element in contents.Elements)
			{
				if (element is SubChipInstance part) copy.AddNewSubChip(part, true);
				else if (element is NoteInstance note) copy.AddNote(note);
			}

			// For each pin of the chip, there's a pin in the same place which can be reached from the outside
			Dictionary<int, DevPinInstance> outerPins = new();

			foreach (DevPinInstance innerPin in innerPins)
			{
				PinDescription desc = DescriptionCreator.CreatePinDescription(innerPin);
				desc.IsFlipped = !desc.IsFlipped;
				DevPinInstance outerPin = new(desc, innerPin.IsInputPin);
				outerPin.Position += innerPin.PinPosition - outerPin.PinPosition;
				outerPins.Add(innerPin.ID, outerPin);
				copy.AddNewDevPin(outerPin, true);
			}

			foreach (WireInstance wire in contents.Wires) copy.AddWire(wire, true);

			// ---- Connect the wires of the chip to its parts ----
			WireReconnector.Changes changes = WireReconnector.MoveEnds(copy, new HashSet<IMoveable> { subChip }, p => contents.NewIDs.TryGetValue(p.Address.PinID, out int id) && outerPins.TryGetValue(id, out DevPinInstance pin) ? pin.Pin : null, true);
			copy.DeleteElement(subChip);
			new WireRouter(copy).ReconnectEnds(changes.MovedWires, changes.NewWires);

			foreach (DevPinInstance innerPin in innerPins)
			{
				PinInstance outerPin = outerPins[innerPin.ID].Pin;

				foreach (WireInstance wire in copy.Wires)
				{
					if (wire.SourcePin == outerPin) wire.SourceConnectionInfo.pin = innerPin.Pin;
					if (wire.TargetPin == outerPin) wire.TargetConnectionInfo.pin = innerPin.Pin;
				}
			}

			HashSet<WireInstance> combinedWires = new();

			foreach (DevPinInstance innerPin in innerPins)
			{
				combinedWires.Add(WireReconnector.RemoveJunction(copy, innerPin.Pin, outerWires.Contains));
				copy.DeleteElement(outerPins[innerPin.ID]);
			}

			// These no longer have to go to where the pin of the chip was
			WireReconnector.CleanUp(copy);
			new WireRouter(copy).Tidy(copy.Wires.Where(combinedWires.Contains));

			State = new ChipState(copy);
			MissingChips = contents.UnknownChips.ToArray();
			PartIDs = contents.Elements.Where(e => e is not DevPinInstance).Select(e => e.ID).ToArray();
			HashSet<int> subChipIDs = contents.Elements.OfType<SubChipInstance>().Select(s => s.ID).ToHashSet();
			Links = contents.NewIDs.Where(p => subChipIDs.Contains(p.Value)).Select(p => new PartLink(p.Value, originalSubChip.ID, p.Key)).ToArray();
		}

		// Area that's used by the parts, up to the point where the wires from outside arrive
		static Bounds2D GetBounds(ChipFragment.Contents contents)
		{
			Bounds2D bounds = Bounds2D.CreateEmpty();

			foreach (IMoveable element in contents.Elements)
			{
				if (element is DevPinInstance devPin) bounds = Bounds2D.Grow(bounds, devPin.PinPosition);
				else bounds = Bounds2D.Grow(bounds, element.BoundingBox);
			}

			foreach (WireInstance wire in contents.Wires)
			{
				for (int i = 0; i < wire.WirePointCount; i++) bounds = Bounds2D.Grow(bounds, wire.GetWirePoint(i));
			}

			return contents.Elements.Count == 0 ? new Bounds2D(Vector2.zero, Vector2.zero) : bounds;
		}

		// Move everything that's in the way of the parts further away from the chip
		static void MakeSpace(DevChipInstance chip, SubChipInstance subChip, Bounds2D area)
		{
			const float tolerance = 0.01f;
			Bounds2D oldArea = Bounds2D.Grow(subChip.BoundingBox, -tolerance * 2);
			IMoveable[] others = chip.Elements.Where(e => e != subChip).ToArray();
			Vector2[][] otherWires = chip.Wires.Where(w => w.SourcePin.parent != subChip && w.TargetPin.parent != subChip).Select(WireReconnector.GetPoints).ToArray();

			// How far does everything on each side of the chip have to move?
			Vector2 toMin = RoundUp(oldArea.Min - area.Min), toMax = RoundUp(area.Max - oldArea.Max);
			(Vector2 toMin, Vector2 toMax) best = (toMin, toMax);
			float bestCost = float.MaxValue;

			// It might be enough to move things on some of the sides
			for (int sides = 0; sides < 16; sides++)
			{
				(Vector2 toMin, Vector2 toMax) option = (new Vector2((sides & 1) != 0 ? toMin.x : 0, (sides & 2) != 0 ? toMin.y : 0), new Vector2((sides & 4) != 0 ? toMax.x : 0, (sides & 8) != 0 ? toMax.y : 0));
				float cost = others.Sum(e => GetShift(e.Position, option).magnitude) + sides * 0.001f;
				if (cost >= bestCost || !HasSpace(option)) continue;
				bestCost = cost;
				best = option;
			}

			if (best == (Vector2.zero, Vector2.zero)) return;

			WireFollower follower = new(chip);

			foreach (IMoveable element in others)
			{
				if (element is NoteInstance { IsArea: true } note)
				{
					// Areas also become larger if necessary, so that they still surround the same parts
					NoteDescription desc = note.CreateDescription();
					Vector2 min = Move(note.BoundingBox.Min), max = Move(note.BoundingBox.Max);
					desc.Position = (min + max) / 2;
					desc.Size = max - min;
					note.Apply(desc);
				}
				else element.Position += GetShift(element.Position, best);
			}

			follower.Update(_ => Move, false);

			Vector2 Move(Vector2 point) => point + GetShift(point, best);

			Vector2 GetShift(Vector2 point, (Vector2 toMin, Vector2 toMax) option)
			{
				Vector2 shift = Vector2.zero;

				for (int axis = 0; axis < 2; axis++)
				{
					if (point[axis] <= oldArea.Min[axis]) shift[axis] = -option.toMin[axis];
					else if (point[axis] >= oldArea.Max[axis]) shift[axis] = option.toMax[axis];
				}

				return shift;
			}

			bool HasSpace((Vector2 toMin, Vector2 toMax) option)
			{
				foreach (IMoveable element in others)
				{
					if (element.IsObstacle && Bounds2D.Translate(element.BoundingBox, GetShift(element.Position, option)).Overlaps(area)) return false;
				}

				foreach (Vector2[] points in otherWires)
				{
					for (int i = 0; i + 1 < points.Length; i++)
					{
						Vector2 a = points[i] + GetShift(points[i], option), b = points[i + 1] + GetShift(points[i + 1], option);
						if (new Bounds2D(Vector2.Min(a, b), Vector2.Max(a, b)).Overlaps(area)) return false;
					}
				}

				return true;
			}

			static Vector2 RoundUp(Vector2 distance)
			{
				const float step = DrawSettings.GridSize;
				return new Vector2(Mathf.Max(0, Mathf.Ceil(distance.x / step) * step), Mathf.Max(0, Mathf.Ceil(distance.y / step) * step));
			}
		}
	}
}
