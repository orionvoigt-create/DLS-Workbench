using DLS.Description;
using UnityEngine;

namespace DLS.Game
{
	// Which way around a chip has been placed: first it's (optionally) mirrored from left to right, and then turned clockwise
	public readonly struct Orientation
	{
		public readonly int Turns; // number of quarter turns (0 to 3)
		public readonly bool IsMirrored;

		public Orientation(int turns, bool isMirrored)
		{
			Turns = turns & 3;
			IsMirrored = isMirrored;
		}

		public bool IsSideways => Turns % 2 == 1;
		public bool IsDefault => Turns == 0 && !IsMirrored;

		// Get the orientation after turning / mirroring the chip once more
		public Orientation Turn() => new(Turns + 1, IsMirrored);
		public Orientation Mirror() => new(-Turns, !IsMirrored);

		// Get the orientation after changing this one further in the given way
		public Orientation Then(Orientation next)
		{
			Orientation result = next.IsMirrored ? Mirror() : this;
			return new Orientation(result.Turns + next.Turns, result.IsMirrored);
		}

		public Vector2 ApplyToSize(Vector2 size) => IsSideways ? new Vector2(size.y, size.x) : size;

		// Convert an offset from the centre of the chip
		public Vector2 Apply(Vector2 offset)
		{
			if (IsMirrored) offset.x = -offset.x;
			for (int i = 0; i < Turns; i++) offset = TurnClockwise(offset);
			return offset;
		}

		public PinLayoutHelper.PinPlacement Apply(PinLayoutHelper.PinPlacement placement)
		{
			PinSide side = placement.Side;
			float offset = placement.EdgeOffset;

			if (IsMirrored)
			{
				if (side == PinSide.Left) side = PinSide.Right;
				else if (side == PinSide.Right) side = PinSide.Left;
				else offset = -offset;
			}

			for (int i = 0; i < Turns; i++)
			{
				if (side is PinSide.Top or PinSide.Bottom) offset = -offset;
				side = TurnClockwise(side);
			}

			return new PinLayoutHelper.PinPlacement(side, offset);
		}

		public PinLayoutHelper.LabelInsets Apply(PinLayoutHelper.LabelInsets insets)
		{
			if (IsMirrored) (insets.Left, insets.Right) = (insets.Right, insets.Left);
			for (int i = 0; i < Turns; i++) (insets.Top, insets.Right, insets.Bottom, insets.Left) = (insets.Left, insets.Top, insets.Right, insets.Bottom);
			return insets;
		}

		public static Vector2 TurnClockwise(Vector2 offset) => new(offset.y, -offset.x);

		static PinSide TurnClockwise(PinSide side) => side switch
		{
			PinSide.Left => PinSide.Top,
			PinSide.Top => PinSide.Right,
			PinSide.Right => PinSide.Bottom,
			_ => PinSide.Left
		};
	}
}
