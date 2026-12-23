using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace DLS.Description
{
	public struct SubChipDescription
	{
		// Anything in the file that this version doesn't know about (written by a newer version), kept so that it's still there when that version opens it again
		[JsonExtensionData] public Dictionary<string, JToken> Unknown;

		public string Name;
		public int ID; // Unique within parent chip. ID > 0
		public string Label;
		public Vector2 Position;
		public OutputPinColourInfo[] OutputPinColourInfo;

		// Arbitrary data for specific chip types:
		// ROM: stores memory contents
		// BUS: stores id of linked bus pair (origin/terminus), and horizontal flip value (0 = no, 1 = yes)
		// KEY: stores bound key code
		// Otherwise is null
		public uint[] InternalData;

		// Name of the program that's stored in a ROM (null if it doesn't have one)
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public string ProgramName;

		// A program in words that was loaded into a ROM, and its language (INSTRUCTIONS or SIMPLE), so that it can be shown again (null if there isn't one)
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public string ProgramSource;

		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public string ProgramLanguage;

		// Notes beside the rows of a ROM (null if there are none)
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public RowNote[] RowNotes;

		// IDs of pins that the player has marked as not being used (null if there are none)
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public int[] UnusedPins;

		// Groups of pins that have been folded into a single wide one, given by their IDs starting with the highest bits (null if there are none, see PinFolding)
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public int[][] FoldedPins;

		// Number of quarter turns (clockwise) that the chip has been rotated by
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public int Turns;

		// Has the chip been mirrored from left to right? (before turning it)
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool IsMirrored;

		public SubChipDescription(string name, int id, string label, Vector2 position, OutputPinColourInfo[] outputPinColInfo, uint[] internalData = null)
		{
			Unknown = null;
			Name = name;
			ID = id;
			Label = label;
			Position = position;
			OutputPinColourInfo = outputPinColInfo;
			InternalData = internalData;
			ProgramName = null;
			ProgramSource = null;
			ProgramLanguage = null;
			RowNotes = null;
			UnusedPins = null;
			FoldedPins = null;
			Turns = 0;
			IsMirrored = false;
		}
	}

	// A note beside a row of a ROM
	public struct RowNote
	{
		public int Row;
		public string Text;

		public RowNote(int row, string text)
		{
			Row = row;
			Text = text;
		}
	}

	public struct OutputPinColourInfo
	{
		public PinColour PinColour;
		public int PinID;

		public OutputPinColourInfo(PinColour pinColour, int pinID)
		{
			PinColour = pinColour;
			PinID = pinID;
		}
	}
}