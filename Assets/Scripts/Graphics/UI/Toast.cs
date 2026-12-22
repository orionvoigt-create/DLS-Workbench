using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;

namespace DLS.Graphics
{
	// Short message at the bottom of the screen, which goes away by itself
	public static class Toast
	{
		const float Duration = 4;
		const float FadeDuration = 0.4f;

		static string message;
		static float startTime;

		public static void Show(string text)
		{
			message = text;
			startTime = Time.time;
		}

		public static void Draw(Bounds2D area, float extraBottom)
		{
			if (message == null) return;

			float timeRemaining = Duration - (Time.time - startTime);

			if (timeRemaining <= 0)
			{
				message = null;
				return;
			}

			float alpha = Mathf.Clamp01(timeRemaining / FadeDuration);
			DrawSettings.UIThemeDLS theme = DrawSettings.ActiveUITheme;
			Vector2 size = UI.CalculateTextSize(message, theme.FontSizeRegular, theme.FontBold) + new Vector2(3, 1.6f);
			Vector2 centre = new(area.Centre.x, area.Bottom + extraBottom + 1 + size.y / 2);
			UI.DrawPanel(centre, size, new Color(0.05f, 0.05f, 0.05f, 0.93f * alpha));
			UI.DrawText(message, theme.FontBold, theme.FontSizeRegular, centre, Anchor.TextCentre, new Color(1, 1, 1, alpha));
		}

		public static void Reset() => message = null;
	}
}
