using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace DLS.Description
{
	public struct AppSettings
	{
		// Anything in the file that this version doesn't know about (written by a newer version), kept so that it's still there when that version opens it again
		[JsonExtensionData] public Dictionary<string, JToken> Unknown;

		public int ResolutionX;
		public int ResolutionY;
		public FullScreenMode fullscreenMode;
		public bool VSyncEnabled;
		public bool DisableUpdateCheck;

		// Scrolling moves the view instead of zooming (Ctrl+scroll zooms then, like a pinch on a touchpad)
		public bool ScrollMovesView;

		// Scrolling in on a chip that fills most of the view opens it, and scrolling out of it goes back out
		public bool ZoomIntoChips;

		// Project to open when the game starts (null to start in the main menu)
		public string LastProject;
		public bool DisableResume;

		// Colours of the board (see ThemeName), and the colours of the custom theme as #RRGGBB (null for the default)
		public int Theme;
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public string CustomBackground;
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public string CustomGrid;
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public string CustomWire;

		// Keys that the player has chosen: name of the command, and the keys that belong to it (null if there are none)
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public Dictionary<string, string> Shortcuts;

		// ---- Settings that are the same in every project (see AppPrefs). Each project's description has a copy of them, under the same names with Prefs_ in front ----
		public bool SharedPrefsSet; // (false until they've been taken from a project for the first time)
		public int MainPinLabels;
		public int ChipPinNames;
		public int Grid;
		public int Snapping;
		public int StraightWires;
		public int WireColours;
		public bool HideWireValues;
		public bool HideWireInfo;
		public bool PlainWireCrossings;
		public bool HideMinimap;
		public bool HideSpeedBar;
		public bool NoAutoGateShapes;
		public bool PartsPanelHidden;
		public float PartsPanelWidth;

		// ---- How fast things move, in percent (0 means 100: files from before version 1.12.0 don't have these) ----
		public int ZoomSpeed; // one notch of the mouse wheel
		public int ScrollSpeed; // scrolling that moves the view
		public int DragZoomSpeed; // Alt + right-drag
		public int EdgePanSpeed; // dragging something to the edge of the screen
		public bool InvertScroll; // the wheel zooms and moves the other way

		public static AppSettings Default() =>
			new()
			{
				ResolutionX = 1920,
				ResolutionY = 1080,
				fullscreenMode = FullScreenMode.FullScreenWindow,
				VSyncEnabled = true
			};
	}
}