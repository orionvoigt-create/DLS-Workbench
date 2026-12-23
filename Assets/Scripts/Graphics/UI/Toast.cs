using System.Collections.Generic;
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
		public static string Message => message; // (what's shown now, if anything)
		static float startTime;
		static float duration;

		public static void Show(string text)
		{
			message = text;
			startTime = Time.time;
			duration = Mathf.Max(Duration, text.Length / 18f); // (a long message stays up long enough to be read)
		}

		public static void Draw(Bounds2D area, float extraBottom)
		{
			if (message == null) return;

			float timeRemaining = duration - (Time.time - startTime);

			if (timeRemaining <= 0)
			{
				message = null;
				return;
			}

			float alpha = Mathf.Clamp01(timeRemaining / FadeDuration);
			DrawSettings.UIThemeDLS theme = DrawSettings.ActiveUITheme;
			// A message wider than the board is broken into lines
			List<string> lines = PreferencesMenu.WrapText(message, area.Width - 6, theme.FontSizeRegular, theme.FontBold);
			float lineHeight = theme.FontSizeRegular * 1.45f;
			float textWidth = 0;
			foreach (string line in lines) textWidth = Mathf.Max(textWidth, UI.CalculateTextSize(line, theme.FontSizeRegular, theme.FontBold).x);
			Vector2 size = new(textWidth + 3, lineHeight * lines.Count + 1.6f - (lineHeight - theme.FontSizeRegular));
			Vector2 centre = new(area.Centre.x, area.Bottom + extraBottom + 1 + size.y / 2);
			int mouseMark = UI.BeginMouseThrough(); // (it doesn't catch clicks: whatever is under it can still be clicked)
			UI.DrawPanel(centre, size, new Color(0.05f, 0.05f, 0.05f, 0.93f * alpha));
			float top = centre.y + lineHeight * (lines.Count - 1) / 2;
			for (int i = 0; i < lines.Count; i++)
			{
				UI.DrawText(lines[i], theme.FontBold, theme.FontSizeRegular, new Vector2(centre.x, top - lineHeight * i), Anchor.TextCentre, new Color(1, 1, 1, alpha));
			}

			UI.EndMouseThrough(mouseMark);
		}

		public static void Reset() => message = null;
	}
}
