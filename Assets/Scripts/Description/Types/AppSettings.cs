using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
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