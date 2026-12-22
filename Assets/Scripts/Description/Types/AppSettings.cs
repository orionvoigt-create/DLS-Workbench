using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace DLS.Description
{
	public struct AppSettings
	{
		public int ResolutionX;
		public int ResolutionY;
		public FullScreenMode fullscreenMode;
		public bool VSyncEnabled;
		public bool DisableUpdateCheck;

		// Scrolling moves the view instead of zooming (Ctrl+scroll zooms then, like a pinch on a touchpad)
		public bool ScrollMovesView;

		// Project to open when the game starts (null to start in the main menu)
		public string LastProject;
		public bool DisableResume;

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