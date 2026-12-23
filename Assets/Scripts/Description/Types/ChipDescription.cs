using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System;
using Newtonsoft.Json;
using UnityEngine;

namespace DLS.Description
{
	public class ChipDescription
	{
		// Anything in the file that this version doesn't know about (written by a newer version), kept so that it's still there when that version opens it again
		[JsonExtensionData] public Dictionary<string, JToken> Unknown;

		// ---- Name Comparison ----
		public const StringComparison NameComparison = StringComparison.OrdinalIgnoreCase;
		public static readonly StringComparer NameComparer = StringComparer.OrdinalIgnoreCase;

		// ---- Data ----
		public string DLSVersion;

		// Version of DLS Workbench (or the Pinout mod, as it was called before 1.7.0) that this chip was last saved with (null if it hasn't been saved since version 1.2.0)
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public string ModVersion;

		public string Name;
		public NameDisplayLocation NameLocation;
		public PinLabelMode PinLabels;
		public ChipType ChipType;

		// Gates can be drawn as a symbol instead of as a box
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public ChipShape Shape;

		public Vector2 Size;
		public Color Colour;
		public PinDescription[] InputPins;
		public PinDescription[] OutputPins;
		public SubChipDescription[] SubChips;
		public WireDescription[] Wires;
		public DisplayDescription[] Displays;

		// Text and coloured areas on the canvas (null if there aren't any)
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public NoteDescription[] CanvasNotes;

		// A chip made with NEW VERSION: the name of the first version (null for chips that aren't versions), and its number (2 for "X v2")
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public string VersionOf;
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public int Version;

		// What the chip does, in the player's own words (null if nothing has been written)
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public string Notes;

		// What the chip is supposed to do (null if the player hasn't saved any answers, see SelfTest)
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public SelfTestDescription SelfTest;

		// ---- Convenience Functions ----
		public bool HasDisplay() => Displays != null && Displays.Length > 0;
		public bool NameMatch(string otherName) => NameMatch(Name, otherName);

		// Get a version of this chip that has different pins (everything else is shared)
		public ChipDescription WithPins(PinDescription[] inputPins, PinDescription[] outputPins)
		{
			ChipDescription variant = (ChipDescription)MemberwiseClone();
			variant.InputPins = inputPins;
			variant.OutputPins = outputPins;
			return variant;
		}

		public static bool NameMatch(string a, string b) => string.Equals(a, b, NameComparison);
	}

	public enum ChipShape
	{
		Box,
		And,
		Nand,
		Or,
		Nor,
		Xor,
		Xnor,
		Not,
		Buffer
	}

	public enum NameDisplayLocation
	{
		Centre,
		Top,
		Hidden
	}

	public enum PinLabelMode
	{
		Unset, // Chip was saved before this setting existed (replaced when the chip is loaded, see UpgradeHelper)
		OnChip, // Names are printed on the chip next to each pin
		OnChipNumbered, // Same as above, but with pin numbers as well
		Popup // Names are not printed on the chip. Instead, they pop up next to it depending on the player's preferences
	}
}