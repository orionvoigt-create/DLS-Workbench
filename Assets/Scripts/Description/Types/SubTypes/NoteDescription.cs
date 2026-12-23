using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace DLS.Description
{
	// Something that the player has written on the canvas while editing a chip. This is either just some text, or a coloured area with a title.
	// (doesn't have any effect on the circuit)
	public struct NoteDescription
	{
		// Anything in the file that this version doesn't know about (written by a newer version), kept so that it's still there when that version opens it again
		[JsonExtensionData] public Dictionary<string, JToken> Unknown;

		public int ID;
		public string Text;
		public Vector2 Position; // centre

		// Size of an area. For text, x is the maximum width of a line (zero if that hasn't been chosen by the player), and y isn't used.
		public Vector2 Size;

		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool IsArea;

		public NoteColour Colour;
		public NoteTextSize TextSize;

		// A probe is a small tag that shows the value of a wire (null for notes and areas)
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public ProbeDescription Probe;
	}

	public class ProbeDescription
	{
		// Anything in the file that this version doesn't know about (written by a newer version), kept so that it's still there when that version opens it again
		[JsonExtensionData] public Dictionary<string, JToken> Unknown;

		public PinAddress Source; // the pin that sends the signal
		public int Bits;
		public ProbeFormat Format;

		public ProbeDescription Clone() => new() { Source = Source, Bits = Bits, Format = Format };
	}

	public enum ProbeFormat
	{
		Binary,
		Hex,
		Decimal
	}

	public enum NoteColour
	{
		Grey,
		Red,
		Orange,
		Yellow,
		Green,
		Blue,
		Purple,
		Pink
	}

	public enum NoteTextSize
	{
		Small,
		Medium,
		Large,
		Huge
	}
}
