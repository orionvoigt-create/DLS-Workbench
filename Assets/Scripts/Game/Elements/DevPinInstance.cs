using System;
using DLS.Description;
using DLS.Simulation;
using Seb.Helpers;
using Seb.Types;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Game
{
	public class DevPinInstance : IMoveable
	{
		public readonly PinBitCount BitCount;
		public readonly char[] decimalDisplayCharBuffer = new char[16];

		// Size/Layout info
		public Vector2 faceDir => new(IsInputPin ^ IsFlipped ? 1 : -1, 0);

		public readonly bool IsInputPin; // (also true for two-way pins)
		public readonly bool IsTwoWay;
		public readonly string Name;
		public readonly PinInstance Pin;
		public readonly Vector2Int StateGridDimensions;
		public readonly Vector2 StateGridSize;

		public PinValueDisplayMode pinValueDisplayMode;

		// Where this pin goes on the edge of the finished chip (see PinLayoutHelper)
		public PinSide LayoutSide;
		public int LayoutSlot;

		ushort lastValueSentByPlayer; // (two-way pins only)

		public DevPinInstance(PinDescription pinDescription, bool isInput)
		{
			Name = pinDescription.Name;
			ID = pinDescription.ID;
			IsInputPin = isInput;
			IsTwoWay = pinDescription.IsTwoWay;
			Position = pinDescription.Position;
			BitCount = pinDescription.BitCount;

			Pin = new PinInstance(pinDescription, new PinAddress(ID, 0), this, isInput);
			pinValueDisplayMode = pinDescription.ValueDisplayMode;
			LayoutSide = pinDescription.Side;
			LayoutSlot = pinDescription.SideSlot;
			if (pinDescription.IsFlipped) Flip();

			// Calculate layout info
			StateGridDimensions = BitCount switch
			{
				PinBitCount.Bit1 => new Vector2Int(1, 1),
				PinBitCount.Bit4 => new Vector2Int(2, 2),
				PinBitCount.Bit8 => new Vector2Int(4, 2),
				_ => throw new Exception("Bit count not implemented")
			};
			StateGridSize = BitCount switch
			{
				PinBitCount.Bit1 => Vector2.one * (DevPinStateDisplayRadius * 2 + DevPinStateDisplayOutline * 2),
				_ => (Vector2)StateGridDimensions * MultiBitPinStateDisplaySquareSize + Vector2.one * DevPinStateDisplayOutline
			};
		}

		public Vector2 HandlePosition => Position;
		public Vector2 StateDisplayPosition => HandlePosition + faceDir * (DevPinHandleWidth / 2 + StateGridSize.x / 2 + 0.065f);

		public Vector2 PinPosition
		{
			get
			{
				int gridDst = BitCount is PinBitCount.Bit1 or PinBitCount.Bit4 ? 6 : 9;
				if (IsTwoWay) gridDst += 2; // leave some space for the arrow
				return HandlePosition + faceDir * (GridSize * gridDst);
			}
		}


		// Two-way pins have an arrow between the state display and the pin, showing whether the player is currently sending (pointing at the pin), or receiving
		public Vector2 DirectionArrowPosition
		{
			get
			{
				float start = StateDisplayPosition.x + faceDir.x * StateGridSize.x / 2;
				float end = PinPosition.x - faceDir.x * PinRadius;
				return new Vector2((start + end) / 2, HandlePosition.y);
			}
		}

		// Face the other way (only for two-way pins, since the others always have inputs coming in from the left and outputs going out to the right)
		public bool IsFlipped { get; private set; }

		public void Flip()
		{
			IsFlipped = !IsFlipped;
			Pin.Side = faceDir.x > 0 ? PinSide.Right : PinSide.Left;
		}

		public Vector2 Position { get; set; }
		public Vector2 MoveStartPosition { get; set; }
		public Vector2 StraightLineReferencePoint { get; set; }
		public int ID { get; }

		public bool IsSelected { get; set; }
		public bool HasReferencePointForStraightLineMovement { get; set; }
		public bool IsValidMovePos { get; set; }

		public Bounds2D SelectionBoundingBox => CreateBoundingBox(SelectionBoundsPadding);

		public Bounds2D BoundingBox => CreateBoundingBox(0);


		public Vector2 SnapPoint => Pin.GetWorldPos();

		public bool ShouldBeIncludedInSelectionBox(Vector2 selectionCentre, Vector2 selectionSize)
		{
			Bounds2D selfBounds = SelectionBoundingBox;
			return Maths.BoxesOverlap(selectionCentre, selectionSize, selfBounds.Centre, selfBounds.Size);
		}

		public int GetStateDecimalDisplayValue()
		{
			uint rawValue = PinState.GetBitStates(Pin.State);
			int displayValue = (int)rawValue;

			if (pinValueDisplayMode == PinValueDisplayMode.SignedDecimal)
			{
				displayValue = Maths.TwosComplement(rawValue, (int)BitCount);
			}

			return displayValue;
		}

		// Everything that the player can change about this pin must be included here (except for its position, see ChipContentHash)
		public void AddToHash(ref ChipContentHash.Hasher hasher)
		{
			hasher.Add(Pin.Name);
			if (IsInputPin) hasher.Add((int)Pin.Colour); // (colour of an output pin depends on the signal it receives)
			hasher.Add((int)LayoutSide);
			hasher.Add(LayoutSlot);
			hasher.Add((int)pinValueDisplayMode);
			hasher.Add(IsFlipped);
		}

		// Set everything that the player can change about this pin (except for its position)
		public void ApplyProperties(PinDescription desc)
		{
			Pin.Name = desc.Name;
			if (IsInputPin) Pin.Colour = desc.Colour;
			LayoutSide = desc.Side;
			LayoutSlot = desc.SideSlot;
			pinValueDisplayMode = desc.ValueDisplayMode;
			if (IsFlipped != desc.IsFlipped) Flip();
		}

		Bounds2D CreateBoundingBox(float pad)
		{
			float x1 = HandlePosition.x - faceDir.x * DevPinHandleWidth / 2;
			float x2 = PinPosition.x + faceDir.x * PinRadius;
			float minX = Mathf.Min(x1, x2);
			float maxX = Mathf.Max(x1, x2);

			Vector2 centre = new((minX + maxX) / 2, HandlePosition.y);
			Vector2 size = new Vector2(maxX - minX, BoundsHeight()) + Vector2.one * pad;
			return Bounds2D.CreateFromCentreAndSize(centre, size);
		}

		public Bounds2D HandleBounds() => Bounds2D.CreateFromCentreAndSize(HandlePosition, GetHandleSize());

		public float BoundsHeight() => StateGridSize.y;

		public Vector2 GetHandleSize() => new(DevPinHandleWidth, BoundsHeight());

		public void ToggleState(int bitIndex)
		{
			if (IsTwoWay && !Pin.IsPlayerSending)
			{
				// Start sending to a two-way pin
				PinState.Set(ref Pin.PlayerInputState, (ushort)(1 << bitIndex), 0);
			}
			else if (IsTwoWay && BitCount == PinBitCount.Bit1 && !PinState.FirstBitHigh(Pin.PlayerInputState))
			{
				// With just a single bit, simply click through all of the options: high, low, and not sending anything
				PinState.SetAllDisconnected(ref Pin.PlayerInputState);
			}
			else PinState.Toggle(ref Pin.PlayerInputState, bitIndex);
		}

		// Start or stop sending to a two-way pin
		public void ToggleDirection()
		{
			if (Pin.IsPlayerSending)
			{
				lastValueSentByPlayer = PinState.GetBitStates(Pin.PlayerInputState);
				PinState.SetAllDisconnected(ref Pin.PlayerInputState);
			}
			else PinState.Set(ref Pin.PlayerInputState, lastValueSentByPlayer, 0);
		}

		public bool PointIsOnDirectionArrow(Vector2 point) => IsTwoWay && Maths.PointInCircle2D(point, DirectionArrowPosition, DevPinDirectionArrowRadius);

		public bool PointIsInInteractionBounds(Vector2 point) => PointIsInHandleBounds(point) || PointIsInStateIndicatorBounds(point);

		public bool PointIsInStateIndicatorBounds(Vector2 point) => Maths.PointInCircle2D(point, StateDisplayPosition, DevPinStateDisplayRadius);

		public bool PointIsInHandleBounds(Vector2 point) => HandleBounds().PointInBounds(point);
	}
}