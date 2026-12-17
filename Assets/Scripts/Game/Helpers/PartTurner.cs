using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using UnityEngine;

namespace DLS.Game
{
	// Turns or mirrors a group of parts around its centre, along with the wires between them.
	// Everything is calculated from the original arrangement, so that after a full turn it's back to exactly how it was before.
	public class PartTurner
	{
		const float MaxNudge = 1; // the parts may be moved by up to this distance if there isn't enough space

		readonly DevChipInstance chip;
		readonly IMoveable[] parts;
		readonly PartState[] originals;
		readonly WireInstance[] chipWires;
		readonly WireFollower wireFollower;
		readonly Vector2 centre;

		Orientation orientation; // (relative to the original arrangement)
		Vector2 nudge;
		long contentHash; // state of the chip after it was last changed by this

		readonly struct PartState
		{
			public readonly Vector2 Position;
			public readonly Orientation Orientation;
			public readonly bool IsFlipped;
			public readonly NoteDescription Note;

			public PartState(IMoveable part)
			{
				Position = part.Position;
				Orientation = part is SubChipInstance subChip ? subChip.Orientation : default;
				IsFlipped = IsPartFlipped(part);
				Note = part is NoteInstance note ? note.CreateDescription() : default;
			}
		}

		public PartTurner(DevChipInstance chip, IEnumerable<IMoveable> partsToTurn)
		{
			this.chip = chip;
			parts = partsToTurn.ToArray();
			originals = parts.Select(p => new PartState(p)).ToArray();
			chipWires = chip.Wires.ToArray();
			wireFollower = new WireFollower(chip);
			centre = GetCentre(parts);
			contentHash = ChipContentHash.Calculate(chip);
		}

		// Input/output pins and buses are always horizontal (but they can be mirrored)
		public static bool CanTurn(IMoveable part) => part is SubChipInstance { IsBus: false } or NoteInstance;

		// Can this be used to turn the given parts even further? (not if anything else has been changed in the meantime)
		public bool CanContinue(DevChipInstance currentChip, IEnumerable<IMoveable> partsToTurn)
		{
			return currentChip == chip && partsToTurn.ToHashSet().SetEquals(parts) && chip.Wires.SequenceEqual(chipWires) && ChipContentHash.Calculate(chip) == contentHash;
		}

		// Returns false (without changing anything) if there's no space
		public bool TryTurn(bool mirror)
		{
			Orientation oldOrientation = orientation;
			Vector2 oldNudge = nudge;
			Orientation newOrientation = mirror ? orientation.Mirror() : orientation.Turn();
			bool hasSpace = false;

			foreach (Vector2 offset in GetNudges())
			{
				Apply(newOrientation, offset);
				hasSpace = !IsBlocked();
				if (hasSpace) break;
			}

			if (!hasSpace) Apply(oldOrientation, oldNudge);
			wireFollower.Update(GetWireTransform);
			contentHash = ChipContentHash.Calculate(chip);
			return hasSpace;
		}

		void Apply(Orientation newOrientation, Vector2 offset)
		{
			orientation = newOrientation;
			nudge = offset;

			for (int i = 0; i < parts.Length; i++)
			{
				if (parts[i] is NoteInstance note)
				{
					note.Apply(originals[i].Note);
					if (orientation.IsSideways) note.TurnArea();
				}
				else SetOrientation(parts[i], originals[i].Orientation.Then(orientation), originals[i].IsFlipped ^ orientation.IsMirrored);
				parts[i].Position = Transform(originals[i].Position);
				if (!(orientation.IsDefault && offset == Vector2.zero)) parts[i].Position += GetSnapOffset(parts[i]);
			}
		}

		Vector2 Transform(Vector2 point) => centre + orientation.Apply(point - centre) + nudge;

		System.Func<Vector2, Vector2> GetWireTransform(WireInstance wire)
		{
			return parts.Contains(wire.SourcePin.parent) && parts.Contains(wire.TargetPin.parent) ? Transform : null;
		}

		bool IsBlocked() => chip.Elements.Any(other => other.IsObstacle && !parts.Contains(other) && parts.Any(part => part.IsObstacle && part.BoundingBox.Overlaps(other.BoundingBox)));

		// Try the closest positions first
		static IEnumerable<Vector2> GetNudges()
		{
			int max = Mathf.RoundToInt(MaxNudge / Graphics.DrawSettings.GridSize);
			List<Vector2> offsets = new();

			for (int y = -max; y <= max; y++)
			{
				for (int x = -max; x <= max; x++) offsets.Add(new Vector2(x, y));
			}

			return offsets.Where(o => o.sqrMagnitude <= max * max).OrderBy(o => o.sqrMagnitude).Select(o => o * Graphics.DrawSettings.GridSize);
		}

		static Vector2 GetCentre(IMoveable[] parts)
		{
			if (parts.Length == 1 && parts[0] is SubChipInstance) return parts[0].Position;

			Vector2 min = Vector2.one * float.MaxValue, max = Vector2.one * float.MinValue;

			foreach (IMoveable part in parts)
			{
				Vector2 halfSize = part is SubChipInstance subChip ? subChip.Size / 2 : part.BoundingBox.Size / 2;
				Vector2 partCentre = part is SubChipInstance ? part.Position : part.BoundingBox.Centre;
				min = Vector2.Min(min, partCentre - halfSize);
				max = Vector2.Max(max, partCentre + halfSize);
			}

			return GridHelper.SnapToGrid((min + max) / 2, true, true);
		}

		// Wires must be able to go straight out of the pins along the grid
		static Vector2 GetSnapOffset(IMoveable part)
		{
			Vector2 offset = GridHelper.SnapToGrid(part.SnapPoint, true, true) - part.SnapPoint;
			if (part is not SubChipInstance subChip) return new Vector2(0, offset.y);
			if (subChip.AllPins.All(p => p.IsOnVerticalEdge)) offset.x = 0;
			if (subChip.AllPins.All(p => !p.IsOnVerticalEdge)) offset.y = 0;
			return offset;
		}

		static bool IsPartFlipped(IMoveable part) => part is SubChipInstance subChip ? subChip.BusIsFlipped : part is DevPinInstance { IsFlipped: true };

		static void SetOrientation(IMoveable part, Orientation orientation, bool isFlipped)
		{
			if (part is SubChipInstance { IsBus: false } subChip) subChip.SetOrientation(orientation);
			else if (IsPartFlipped(part) != isFlipped) Flip(part);
		}

		static void Flip(IMoveable part)
		{
			if (part is SubChipInstance subChip) subChip.FlipBus();
			else ((DevPinInstance)part).Flip();
		}

		// Turn or mirror something on the spot
		public static void Turn(IMoveable part, bool mirror)
		{
			if (part is SubChipInstance { IsBus: false } subChip) subChip.SetOrientation(mirror ? subChip.Orientation.Mirror() : subChip.Orientation.Turn());
			else if (part is NoteInstance note)
			{
				if (!mirror) note.TurnArea();
			}
			else if (mirror) Flip(part);
		}
	}
}
