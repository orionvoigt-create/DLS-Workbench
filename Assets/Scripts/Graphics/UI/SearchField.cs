using System;
using System.Collections.Generic;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;

namespace DLS.Graphics
{
	// A text box for searching, with a magnifying glass at its right end (clicking the glass puts the cursor in the box)
	public static class SearchField
	{
		// The last search fields drawn, by name: the box for the text, and the box with the magnifying glass (for the tests)
		public static readonly Dictionary<string, (Bounds2D field, Bounds2D icon)> Drawn = new();

		// topLeft and size are for the whole thing, glass included; the box for the text ends where the glass begins
		// (UI.PrevBounds is part of the glass afterwards: place what comes next from topLeft and size)
		public static InputFieldState Draw(string name, UIHandle id, InputFieldTheme theme, Vector2 topLeft, Vector2 size, string placeholder, float textPad, Func<string, bool> validation = null, bool forceFocus = false)
		{
			float iconWidth = Mathf.Min(size.y, size.x * 0.3f);
			Bounds2D icon = Bounds2D.CreateFromTopLeftAndSize(topLeft + Vector2.right * (size.x - iconWidth), new Vector2(iconWidth, size.y));
			InputFieldState state = UI.InputField(id, theme, topLeft, new Vector2(size.x - iconWidth, size.y), placeholder, Anchor.TopLeft, textPad, validation, forceFocus);
			Bounds2D field = UI.PrevBounds;
			Drawn[name] = (field, icon);
			DrawIcon(icon, theme, state.focused);

			if (InputHelper.IsMouseDownThisFrame(MouseButton.Left) && UI.MouseInsideBounds(icon) && Seb.Vis.Draw.IsPointInsideActiveMask(InputHelper.MousePos))
			{
				state.SetFocus(true);
				state.SetCursorIndex(state.text.Length, false);
			}

			return state;
		}

		// A ring with a short handle, in the colour of the box's placeholder text
		static void DrawIcon(Bounds2D box, InputFieldTheme theme, bool focused)
		{
			// (one box with the text: it covers the right side of the outline the text box draws while it's focused, and the outline goes around both)
			const float outline = 0.05f; // (as thick as the text box's)
			float inset = focused ? outline : 0;
			UI.DrawPanel(new Bounds2D(new Vector2(box.Left - outline, box.Bottom + inset), new Vector2(box.Right - inset, box.Top - inset)), theme.bgCol);
			if (focused)
			{
				UI.DrawPanel(new Bounds2D(new Vector2(box.Left - outline, box.Top - outline), box.TopRight), theme.focusBorderCol);
				UI.DrawPanel(new Bounds2D(new Vector2(box.Left - outline, box.Bottom), new Vector2(box.Right, box.Bottom + outline)), theme.focusBorderCol);
				UI.DrawPanel(new Bounds2D(new Vector2(box.Right - outline, box.Bottom), box.TopRight), theme.focusBorderCol);
			}

			Color col = theme.defaultTextCol;
			float h = box.Height;
			float radius = h * 0.2f;
			float thickness = Mathf.Max(0.12f, h * 0.06f);
			Vector2 centre = box.Centre + new Vector2(-h * 0.07f, h * 0.07f);
			Vector2 dir = new Vector2(1, -1).normalized;

			UI.DrawLine(centre + dir * radius, centre + dir * (radius + h * 0.2f), thickness * 1.4f, col);
			UI.DrawCircle(centre, radius + thickness / 2, col);
			UI.DrawCircle(centre, radius - thickness / 2, theme.bgCol);
		}
	}
}
