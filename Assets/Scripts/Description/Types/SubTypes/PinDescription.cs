using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace DLS.Description
{
	public struct PinDescription
	{
		// Anything in the file that this version doesn't know about (written by a newer version), kept so that it's still there when that version opens it again
		[JsonExtensionData] public Dictionary<string, JToken> Unknown;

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

		// Has this pin been flipped to face the other way while editing? It's then also on the other side of the finished chip by default
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool IsFlipped;

		// Is each bit displayed on its own row while editing? (only for pins with multiple bits)
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool IsTall;

		// Is this input a push button, rather than a switch? (only for pins with a single bit)
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool IsButton;

		// Has nobody decided yet what kind of pin this is? It then takes its direction and number of bits from the first thing that it's connected to
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool IsUnset;

		// Labels that the player has given to individual bits, starting with the lowest one (null if none of them have a label)
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public string[] BitLabels;

		// What the pin does, in the player's own words (null if nothing has been written)
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public string Notes;

		public PinDescription(string name, int id, Vector2 position, PinBitCount bitCount, PinColour colour, PinValueDisplayMode valueDisplayMode)
		{
			Unknown = null;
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
			IsUnset = false;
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

	// Note: a pin can have any number of bits from 1 to 32, so these are just the most common ones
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