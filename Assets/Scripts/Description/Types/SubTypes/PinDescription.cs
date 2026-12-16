using Newtonsoft.Json;
using UnityEngine;

namespace DLS.Description
{
	public struct PinDescription
	{
		public string Name;
		public int ID;
		public Vector2 Position;
		public PinBitCount BitCount;
		public PinColour Colour;
		public PinValueDisplayMode ValueDisplayMode;

		// Where the pin sits on the edge of the chip (see PinLayoutHelper)
		public PinSide Side;
		public int SideSlot;

		// Two-way pins can both send and receive. They're stored along with the input pins.
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool IsTwoWay;

		// Two-way pins can be flipped to face the other way while editing, in which case they're on the right of the finished chip by default
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool IsFlipped;

		// Is each bit displayed on its own row while editing? (only for pins with multiple bits)
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool IsTall;

		// Is this input a push button, rather than a switch? (only for pins with a single bit)
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool IsButton;

		// Labels that the player has given to individual bits, starting with the lowest one (null if none of them have a label)
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public string[] BitLabels;

		// What the pin does, in the player's own words (null if nothing has been written)
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public string Notes;

		public PinDescription(string name, int id, Vector2 position, PinBitCount bitCount, PinColour colour, PinValueDisplayMode valueDisplayMode)
		{
			Name = name;
			ID = id;
			Position = position;
			BitCount = bitCount;
			Colour = colour;
			ValueDisplayMode = valueDisplayMode;
			Side = PinSide.Auto;
			SideSlot = 0;
			IsTwoWay = false;
			IsFlipped = false;
			IsTall = false;
			IsButton = false;
			BitLabels = null;
			Notes = null;
		}
	}

	public enum PinSide
	{
		Auto, // Inputs on left, outputs on right. Note: must be first, so that it's the default for chips saved before this setting existed
		Left,
		Right,
		Top,
		Bottom
	}

	public enum PinBitCount
	{
		Bit1 = 1,
		Bit4 = 4,
		Bit8 = 8
	}

	public enum PinColour
	{
		Red,
		Orange,
		Yellow,
		Green,
		Blue,
		Violet,
		Pink,
		White
	}

	public enum PinValueDisplayMode
	{
		Off,
		UnsignedDecimal,
		SignedDecimal,
		HEX
	}
}