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

		// Pin may be attached to a chip or a devPin as its parent
		public readonly IMoveable parent;
		public uint State; // sim state
		public uint PlayerInputState; // dev input pins only
		public PinColour Colour;
		public string Name;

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
			Colour = desc.Colour;

			IsBusPin = parent is SubChipInstance subchip && subchip.IsBus;
			Side = isSourcePin ? PinSide.Right : PinSide.Left;
			PinState.SetAllDisconnected(ref State);
		}

		// What the player has written about this pin in the library (null if nothing)
		public string Notes => parent is SubChipInstance subChip ? PinLayoutHelper.GetPin(subChip.Description, Array.IndexOf(subChip.AllPins, this)).Notes : null;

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
			uint pinState = (IsSourcePin && canUsePlayerState) ? PlayerInputState : State; // dev input pin uses player state (so it updates even when sim is paused)
			uint state = PinState.GetBitTristatedValue(pinState, bitIndex);

			if (state == PinState.LogicDisconnected) return DrawSettings.ActiveTheme.StateDisconnectedCol;
			return DrawSettings.GetStateColour(state == PinState.LogicHigh, (uint)Colour, hover);
			
		}
	}
}