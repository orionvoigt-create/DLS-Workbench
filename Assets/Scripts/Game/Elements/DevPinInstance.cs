using System;
using DLS.Description;
using DLS.SaveSystem;
using DLS.Simulation;
using Seb.Helpers;
using Seb.Types;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Game
{
	public class DevPinInstance : IMoveable
	{
		const int MaxTallBitCount = 16; // pins with more bits than this start out small

		public PinBitCount BitCount { get; private set; }
		public readonly char[] decimalDisplayCharBuffer = new char[16];

		// Size/Layout info
		public Vector2 faceDir => new(IsInputPin ^ IsFlipped ? 1 : -1, 0);

		public bool IsInputPin { get; private set; } // (also true for two-way pins)
		public bool IsTwoWay { get; private set; }
		public PinInstance Pin { get; private set; } // (this is replaced when changing the type of the pin)

		// Does this still have to take its direction and number of bits from whatever it's connected to first?
		public bool IsUnset { get; private set; }

		public PinValueDisplayMode pinValueDisplayMode;

		// Where this pin goes on the edge of the finished chip (see PinLayoutHelper)
		public PinSide LayoutSide;
		public int LayoutSlot;

		// Labels that the player has given to individual bits, starting with the lowest one (null if none of them have a label)
		public string[] BitLabels { get; private set; }

		// What the pin does (shown when hovering over it, in the library and in datasheets). NotesEdited: changed here since the chip was loaded or saved,
		// so saving uses this; otherwise saving keeps what's saved (it may have been changed in the library meanwhile)
		public string Notes;
		public bool NotesEdited;

		uint lastValueSentByPlayer; // (two-way pins only)

		public DevPinInstance(PinDescription pinDescription, bool isInput)
		{
			ID = pinDescription.ID;
			Load(pinDescription, isInput);
		}

		void Load(PinDescription pinDescription, bool isInput)
		{
			IsInputPin = isInput;
			IsTwoWay = pinDescription.IsTwoWay;
			IsUnset = pinDescription.IsUnset;
			Position = pinDescription.Position;
			BitCount = pinDescription.BitCount;

			Pin = new PinInstance(pinDescription, new PinAddress(ID, 0), this, isInput);
			Notes = pinDescription.Notes;
			NotesEdited = false;
			pinValueDisplayMode = pinDescription.ValueDisplayMode;
			LayoutSide = pinDescription.Side;
			LayoutSlot = pinDescription.SideSlot;
			IsFlipped = false;
			if (pinDescription.IsFlipped) Flip();
			IsTall = pinDescription.IsTall && BitCount != PinBitCount.Bit1;
			IsButton = pinDescription.IsButton && CanBeButton;
			BitLabels = (string[])pinDescription.BitLabels?.Clone();
		}

		public static bool IsTallByDefault(PinBitCount bitCount) => (int)bitCount is > 1 and <= MaxTallBitCount;

		// Get description of what this would look like as another type of pin. It stays in place, and faces the same way as before
		public PinDescription GetDescriptionForType(bool isInput, bool isTwoWay, PinBitCount bitCount)
		{
			PinDescription desc = DescriptionCreator.CreatePinDescription(this);
			if (PinLayoutHelper.IsDefaultName(desc.Name)) desc.Name = PinLayoutHelper.GetDefaultName(isInput, isTwoWay);
			desc.IsFlipped = isInput != faceDir.x > 0;
			desc.IsTwoWay = isTwoWay;
			desc.IsUnset = false;

			if (bitCount != BitCount)
			{
				desc.BitCount = bitCount;
				desc.BitLabels = null;
				desc.IsTall = IsTallByDefault(bitCount) && (IsTall || BitCount == PinBitCount.Bit1);
				if (BitCount == PinBitCount.Bit1) desc.ValueDisplayMode = PinValueDisplayMode.Off;
			}

			return desc;
		}

		// Turn this into another type of pin. This is only possible while it isn't connected to anything
		public void ChangeType(bool isInput, bool isTwoWay, PinBitCount bitCount)
		{
			Vector2 pinPos = PinPosition;
			Load(GetDescriptionForType(isInput, isTwoWay, bitCount), isInput);
			Position += pinPos - PinPosition;
		}

		public void SetFacingRight(bool right)
		{
			if (faceDir.x > 0 != right) Flip();
		}

		public Vector2 HandlePosition => Position;
		public bool IsObstacle => true;

		// Tall pins have the state of each bit on its own row (with the name of the bit next to it). Otherwise, the bits are arranged in two rows.
		public bool IsTall { get; private set; }

		// Push buttons are only on while being held down with the mouse
		public bool IsButton { get; private set; }
		public bool CanBeButton => IsInputPin && !IsTwoWay && BitCount == PinBitCount.Bit1;

		public void SetIsButton(bool isButton)
		{
			if (IsButton == isButton || !CanBeButton) return;

			IsButton = isButton;
			PinState.Set(ref Pin.PlayerInputState, PinState.LogicLow);
		}

		// (the top row might not be full)
		public Vector2Int StateGridDimensions
		{
			get
			{
				int numBits = (int)BitCount;
				int numColumns = IsTall ? 1 : numBits <= 3 ? numBits : numBits == 4 ? 2 : numBits <= 16 ? 4 : 8;
				return new Vector2Int(numColumns, (numBits + numColumns - 1) / numColumns);
			}
		}

		// Distance between the centres of neighbouring bits
		Vector2 StateGridSpacing => new(MultiBitPinStateDisplaySquareSize, IsTall ? TallDevPinRowHeight : MultiBitPinStateDisplaySquareSize);

		public Vector2 StateGridSize => BitCount switch
		{
			PinBitCount.Bit1 => Vector2.one * (DevPinStateDisplayRadius * 2 + DevPinStateDisplayOutline * 2),
			_ => StateGridDimensions * StateGridSpacing + Vector2.one * DevPinStateDisplayOutline
		};

		public Vector2 StateDisplayPosition
		{
			get
			{
				// The squares of a tall pin go at the end, to leave space for the names
				if (IsTall) return HandlePosition + faceDir * (GridSize * TallDevPinLength - PinRadius - 0.08f - StateGridSize.x / 2);
				return HandlePosition + faceDir * (DevPinHandleWidth / 2 + StateGridSize.x / 2 + 0.065f);
			}
		}

		public Vector2 GetBitPosition(int bitIndex)
		{
			// Highest bit comes first, and the lowest one is in the bottom right corner
			Vector2Int dimensions = StateGridDimensions;
			int i = dimensions.x * dimensions.y - 1 - bitIndex;
			Vector2 offsetFromTopLeft = new(i % dimensions.x + 0.5f, -(i / dimensions.x + 0.5f));
			Vector2 topLeft = StateDisplayPosition + new Vector2(-dimensions.x, dimensions.y) * StateGridSpacing / 2;
			return topLeft + offsetFromTopLeft * StateGridSpacing;
		}

		// Get index of the bit at the given position, including the space for its name (-1 if there is none)
		public int GetBitAt(Vector2 point)
		{
			if (BitCount == PinBitCount.Bit1) return -1;

			for (int i = 0; i < (int)BitCount; i++)
			{
				Vector2 pos = GetBitPosition(i);
				if (Mathf.Abs(point.y - pos.y) > StateGridSpacing.y / 2) continue;
				if (Mathf.Abs(point.x - pos.x) <= StateGridSpacing.x / 2) return i;
				if (IsTall && (pos.x - point.x) * faceDir.x > 0 && (point.x - HandlePosition.x) * faceDir.x > DevPinHandleWidth / 2) return i;
			}

			return -1;
		}

		// Switch between the tall and the small layout (the pin itself stays in place, so that its wires aren't affected)
		public void SetTall(bool isTall)
		{
			if (isTall == IsTall || BitCount == PinBitCount.Bit1) return;

			Vector2 pinPos = PinPosition;
			IsTall = isTall;
			Position += pinPos - PinPosition;
		}

		public string GetBitLabel(int bitIndex) => BitLabels?[bitIndex];

		public void SetBitLabel(int bitIndex, string label)
		{
			BitLabels ??= new string[(int)BitCount];
			BitLabels[bitIndex] = string.IsNullOrWhiteSpace(label) ? null : label;
			if (Array.TrueForAll(BitLabels, string.IsNullOrEmpty)) BitLabels = null;
		}

		public Vector2 PinPosition
		{
			get
			{
				int numColumns = StateGridDimensions.x;
				int gridDst = IsTall ? TallDevPinLength : numColumns <= 2 ? 6 : numColumns <= 4 ? 9 : 16;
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

		// Face the other way (unless it has been placed somewhere else by the player, the pin is then also on the other side of the finished chip)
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

		public bool IsValueKnown => PinState.GetUndefinedBits(Pin.State, (int)BitCount) == 0;

		public long GetStateDecimalDisplayValue()
		{
			uint rawValue = PinState.GetBitStates(Pin.State);
			long displayValue = rawValue;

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
			hasher.Add(IsInputPin);
			hasher.Add(IsTwoWay);
			hasher.Add((int)BitCount);
			hasher.Add(IsUnset);
			if (IsInputPin) hasher.Add((int)Pin.Colour); // (colour of an output pin depends on the signal it receives)
			hasher.Add((int)LayoutSide);
			hasher.Add(LayoutSlot);
			hasher.Add((int)pinValueDisplayMode);
			hasher.Add(IsFlipped);
			hasher.Add(IsTall);
			hasher.Add(IsButton);
			AddLabelsToHash(ref hasher);
		}

		public void AddLabelsToHash(ref ChipContentHash.Hasher hasher)
		{
			if (BitLabels == null) return;
			foreach (string label in BitLabels) hasher.Add(label);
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
			SetTall(desc.IsTall);
			SetIsButton(desc.IsButton);
			IsUnset = desc.IsUnset;
			BitLabels = (string[])desc.BitLabels?.Clone();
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

		public float BoundsHeight() => IsTall ? TallDevPinRowHeight * (int)BitCount - 0.03f : Mathf.Max(StateGridSize.y, SubChipInstance.PinHeightFromBitCount(BitCount));

		public Vector2 GetHandleSize() => new(DevPinHandleWidth, BoundsHeight());

		public void ToggleState(int bitIndex)
		{
			if (IsTwoWay && !Pin.IsPlayerSending)
			{
				// Start sending to a two-way pin
				PinState.Set(ref Pin.PlayerInputState, 1u << bitIndex, 0);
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