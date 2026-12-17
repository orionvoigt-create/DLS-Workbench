using Newtonsoft.Json;
using UnityEngine;

namespace DLS.Description
{
	// Something that the player has written on the canvas while editing a chip. This is either just some text, or a coloured area with a title.
	// (doesn't have any effect on the circuit)
	public struct NoteDescription
	{
		public int ID;
		public string Text;
		public Vector2 Position; // centre

		// Size of an area. For text, x is the maximum width of a line (zero if that hasn't been chosen by the player), and y isn't used.
		public Vector2 Size;

		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool IsArea;

		public NoteColour Colour;
		public NoteTextSize TextSize;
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
