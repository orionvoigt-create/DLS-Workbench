using System;
using DLS.Description;
using DLS.Graphics;
using DLS.Simulation;
using UnityEngine;

namespace DLS.Game
{
	public class PinInstance : IInteractable
	{
		public readonly PinAddress Address;

		public readonly PinBitCount bitCount;
		public readonly bool IsBusPin;
		public readonly bool IsSourcePin;
		public readonly bool IsTwoWay; // can both send and receive (this is in addition to being a source or target pin)

		// Pin may be attached to a chip or a devPin as its parent
		public readonly IMoveable parent;
		public ulong State; // sim state
		public ulong PlayerInputState; // dev input pins only
		public PinColour Colour;
		public PinColour? ReceivedColour; // colour of the signal on a two-way dev pin (null if there isn't anything connected to it)
		public string Name;
		public string ShortName; // printed on the chip in place of the actual name (null if there's enough space for that)
		public bool IsMarkedUnused; // has the player marked this pin of a chip as intentionally not being connected to anything?

		// Edge of the parent chip that this pin is on, and its offset from the centre of that edge
		public PinSide Side;
		public float EdgeOffset;
		public string NumberLabel; // Null if pin hasn't been given a number


		public PinInstance(PinDescription desc, PinAddress address, IMoveable parent, bool isSourcePin)
		{
			this.parent = parent;
			bitCount = desc.BitCount;
			Name = desc.Name;
			Address = address;
			IsSourcePin = isSourcePin;
			IsTwoWay = desc.IsTwoWay;
			Colour = desc.Colour;

			IsBusPin = parent is SubChipInstance subchip && subchip.IsBus;
			Side = isSourcePin ? PinSide.Right : PinSide.Left;
			PinState.SetAllDisconnected(ref State);
			if (IsTwoWay) PinState.SetAllDisconnected(ref PlayerInputState);
		}

		// Info about this pin from the library (empty for input/output pins of the chip that's being edited)
		public PinDescription Description => parent is SubChipInstance subChip ? PinLayoutHelper.GetPin(subChip.Description, Array.IndexOf(subChip.AllPins, this)) : default;

		// What the player has written about this pin in the library (null if nothing)
		public string Notes => parent is DevPinInstance devPin ? devPin.Notes : Description.Notes;

		public string PrintedName => ShortName ?? Name;

		// The player can always control an input pin, but a two-way pin only when choosing to send something to it
		public bool IsPlayerSending => !IsTwoWay || PinState.GetTristateFlags(PlayerInputState) == 0;

		public bool IsOnVerticalEdge => PinLayoutHelper.IsVerticalEdge(Side);
		public Vector2 ForwardDir => PinLayoutHelper.GetOutwardDir(Side);


		public Vector2 GetWorldPos()
		{
			switch (parent)
			{
				case DevPinInstance devPin:
					return devPin.PinPosition;
				case SubChipInstance subchip:
				{
					Vector2 edgeDst = subchip.Size / 2 + Vector2.one * (DrawSettings.ChipOutlineWidth / 2 - DrawSettings.SubChipPinInset);
					Vector2 edgeCentre = Vector2.Scale(ForwardDir, edgeDst);
					Vector2 offsetAlongEdge = IsOnVerticalEdge ? new Vector2(0, EdgeOffset) : new Vector2(EdgeOffset, 0);
					return subchip.Position + edgeCentre + offsetAlongEdge;
				}
				default:
					throw new Exception("Parent type not supported");
			}
		}

		public void SetBusFlip(bool flipped)
		{
			Side = IsSourcePin ^ flipped ? PinSide.Right : PinSide.Left;
		}

		public Color GetColLow() => DrawSettings.ActiveTheme.StateLowCol[(int)Colour];
		public Color GetColHigh() => DrawSettings.ActiveTheme.StateHighCol[(int)Colour];

		public Color GetStateCol(int bitIndex, bool hover = false, bool canUsePlayerState = true)
		{
			return DrawSettings.GetSignalColour(GetTristatedState(bitIndex, canUsePlayerState), (uint)(ReceivedColour ?? Colour), hover);
		}

		public uint GetTristatedState(int bitIndex, bool canUsePlayerState = true)
		{
			ulong pinState = (IsSourcePin && canUsePlayerState && IsPlayerSending) ? PlayerInputState : State; // dev input pin uses player state (so it updates even when sim is paused)
			return PinState.GetBitTristatedValue(pinState, bitIndex);
		}
	}
}