using DLS.Game;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// The ? at the top right of a menu: it opens the help at the topic about that menu, and closing the help goes back to the menu
	public static class HelpButton
	{
		public const string Text = "?";

		public static bool TurnedOff => Main.ActiveAppSettings.HelpButtonsOff;

		// The ? drawn last, and its topic (for the tests)
		public static string DrawnTopic { get; private set; }
		public static Bounds2D DrawnBounds { get; private set; }
		static int drawnFrame = -1;
		public static bool DrawnThisFrame => drawnFrame == Time.frameCount;

		// Draws a square ? button with its top right corner here. Returns how wide it is: 0 when ? buttons are turned off.
		public static float Draw(Vector2 topRight, string topicId, float size, bool ignoreInputs = false) => Draw(topRight, topicId, size, ActiveUITheme.ButtonTheme, ignoreInputs);

		public static float Draw(Vector2 topRight, string topicId, float size, ButtonTheme theme, bool ignoreInputs = false)
		{
			if (TurnedOff) return 0;

			bool pressed = UI.Button(Text, theme, topRight, new Vector2(size, size), true, false, false, Anchor.TopRight, ignoreInputs: ignoreInputs);
			if (UI.MouseInsideBounds(UI.PrevBounds)) // (its hint says which topic)
			{
				HelpTopics.Topic topic = HelpTopics.Find(topicId);
				Hints.ThisOne(topic == null ? "Opens the help." : $"Opens the help at {topic.Title}.");
			}
			DrawnTopic = topicId;
			DrawnBounds = UI.PrevBounds;
			drawnFrame = Time.frameCount;

			if (pressed) HelpMenu.OpenAt(topicId);
			return size;
		}
	}
}
