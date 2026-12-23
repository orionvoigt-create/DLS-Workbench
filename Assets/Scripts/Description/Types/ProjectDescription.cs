using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace DLS.Description
{
	public struct ProjectDescription
	{
		// Anything in the file that this version doesn't know about (written by a newer version), kept so that it's still there when that version opens it again
		[JsonExtensionData] public Dictionary<string, JToken> Unknown;

		public string ProjectName;
		public string DLSVersion_LastSaved;
		public string DLSVersion_EarliestCompatible;
		public DateTime CreationTime;
		public DateTime LastSaveTime;

		// Prefs
		public int Prefs_MainPinNamesDisplayMode; // No longer used (replaced by Prefs_MainPinLabelsDisplayMode)
		public int Prefs_MainPinLabelsDisplayMode; // Note: the default value is 'always', so that's what projects saved before this setting existed will use
		public int Prefs_ChipPinNamesDisplayMode;
		public int Prefs_GridDisplayMode;
		public int Prefs_Snapping;
		public int Prefs_StraightWires;
		public bool Prefs_SimPaused;
		public int Prefs_SimTargetStepsPerSecond;
		public int Prefs_SimStepsPerClockTick;

		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool Prefs_SimUnwiredIsZero; // otherwise, an input that isn't connected to anything is unknown

		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool Prefs_SimSameEveryRun;

		// (these are stored such that the default value is to show them)
		public bool Prefs_HideWireValues;
		public bool Prefs_HideWireInfo;
		public bool Prefs_PlainWireCrossings;
		public bool Prefs_HideSpeedBar;

		// Parts panel on the left side (a width of 0 means the default one)
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public float Prefs_PartsPanelWidth;

		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool Prefs_PartsPanelHidden;

		// Chips that do the same as a logic gate aren't drawn as its symbol by themselves
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool Prefs_NoAutoGateShapes;

		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool Prefs_HideMinimap;

		// The seven simple gates have been taken out of every folder and bar but Gates (done once, since 1.13.0, which has a bar for them)
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool GatesTidied;

		// Pins whose job is clear from their name have been given a description where they had none (done once, since 1.15.0)
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool PinNotesFilled;

		// Wire colours: 0 = as chosen on the pins, 1 = by job (data, address, control, clock)
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public int Prefs_WireColours;

		// List of all player-created chips (in order of creation -- oldest first)
		public string[] AllCustomChipNames;

		public List<StarredItem> StarredList;

		// All bars with starred items, if there are several (null otherwise). The items on the active bar are in StarredList.
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public List<StarredBar> StarredBars;

		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public int ActiveStarredBar;

		public List<ChipCollection> ChipCollections;

		// Parts that have been placed recently (null if there are none)
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public List<RecentPart> RecentParts;

		// Chips to open along with the project (null if there are none)
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public List<OpenChip> OpenChips;

		// Built-in chips that the player has labelled (null if there are none)
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public List<BuiltinChipLabels> BuiltinChipLabels;

		// ---- Helper functions ----
		public bool IsStarred(string chipName, bool isCollection)
		{
			foreach (StarredItem item in StarredList)
			{
				if (item.IsCollection == isCollection && ChipDescription.NameMatch(chipName, item.Name)) return true;
			}

			return false;
		}
	}

	public struct StarredItem
	{
		// Anything in the file that this version doesn't know about (written by a newer version), kept so that it's still there when that version opens it again
		[JsonExtensionData] public Dictionary<string, JToken> Unknown;

		public string Name;
		public bool IsCollection;

		// Cached displayed strings to avoid allocations. (Not serialized, just regenerated on load)
		[JsonIgnore] string bottomBar_collectionDisplayNameOpen;
		[JsonIgnore] string bottomBar_collectionDisplayNameClosed;


		public StarredItem(string name, bool isCollection) : this()
		{
			Name = name;
			IsCollection = isCollection;

			CacheDisplayStrings();
		}

		public void CacheDisplayStrings()
		{
			bottomBar_collectionDisplayNameOpen = "\u25b4<halfSpace>" + Name;
			bottomBar_collectionDisplayNameClosed = "\u25b8<halfSpace>" + Name;
		}

		public string GetDisplayStringForBottomBar(bool open)
		{
			if (IsCollection) return open ? bottomBar_collectionDisplayNameOpen : bottomBar_collectionDisplayNameClosed;
			return Name;
		}
	}

	public class StarredBar
	{
		public string Name;

		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public List<StarredItem> Items; // (null if this is the active bar)

		public StarredBar(string name, List<StarredItem> items)
		{
			Name = name;
			Items = items;
		}
	}

	public class ChipCollection
	{
		// Anything in the file that this version doesn't know about (written by a newer version), kept so that it's still there when that version opens it again
		[JsonExtensionData] public Dictionary<string, JToken> Unknown;

		public readonly List<string> Chips;
		[JsonIgnore] string displayName_closed;
		[JsonIgnore] string displayName_empty;

		// Cached displayed strings to avoid allocations. (Not serialized, just regenerated on load)
		[JsonIgnore] string displayName_open;
		[JsonIgnore] public string BottomBarName_Enter { get; private set; }
		[JsonIgnore] public string BottomBarName_Back { get; private set; }
		public bool IsToggledOpen;
		public string Name;

		// Name of the collection that this one is nested inside (null if it's at the top level)
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public string Parent;

		public ChipCollection(string name, params string[] chips)
		{
			Name = name;
			Chips = new List<string>(chips);
			UpdateDisplayStrings();
		}

		public void UpdateDisplayStrings()
		{
			displayName_open = "\u25bc " + Name;
			displayName_closed = "\u25b6 " + Name;
			displayName_empty = "\u25cc " + Name;
			BottomBarName_Enter = "\u25b8 " + Name;
			BottomBarName_Back = "\u25c2 " + Name;
		}

		public string GetDisplayString(bool hasNestedCollections, bool isOpen)
		{
			if (Chips.Count == 0 && !hasNestedCollections) return displayName_empty;
			return isOpen ? displayName_open : displayName_closed;
		}
	}
}