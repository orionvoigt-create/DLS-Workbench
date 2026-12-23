using DLS.Game;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;

namespace DLS.Graphics
{
	// The key in the bottom left corner when wires are coloured by job
	public static class WireJobKey
	{
		const float Pad = 0.8f;
		const float Swatch = 1.2f;

		public static void Draw(Project project)
		{
			if (!WireJobs.ByJob) return;

			DrawSettings.UIThemeDLS theme = DrawSettings.ActiveUITheme;
			Bounds2D area = EditArea.GetBounds(project);
			float rowHeight = Swatch + 0.5f;
			float width = Pad * 3 + Swatch + UI.CalculateTextSize("ADDRESS", theme.FontSizeRegular, theme.FontBold).x;
			float height = Pad * 2 + rowHeight * WireJobs.All.Length - 0.5f;
			Vector2 bottomLeft = new(area.Left + 1, area.Bottom + 1);
			UI.DrawPanel(new Bounds2D(bottomLeft, bottomLeft + new Vector2(width, height)), new Color(0.05f, 0.05f, 0.05f, 0.85f));

			float y = bottomLeft.y + height - Pad - Swatch / 2;
			foreach (WireJob job in WireJobs.All)
			{
				Color col = DrawSettings.ActiveTheme.StateHighCol[(int)WireJobs.Colour(job)];
				Vector2 swatchCentre = new(bottomLeft.x + Pad + Swatch / 2, y);
				UI.DrawPanel(swatchCentre, new Vector2(Swatch, Swatch * 0.5f), col);
				UI.DrawText(WireJobs.Name(job), theme.FontBold, theme.FontSizeRegular, new Vector2(swatchCentre.x + Swatch / 2 + Pad, y), Anchor.TextCentreLeft, Color.white);
				y -= rowHeight;
			}
		}
	}
}
