using System;
using System.Linq;
using DLS.Description;
using UnityEngine;

namespace DLS.Graphics
{
	public enum ThemeName
	{
		Dark,
		Light,
		Blueprint,
		GreenScreen,
		Custom
	}

	// The colours of the board for each theme. Only the board changes: menus, chips' own colours, displays and LEDs stay as they are.
	public static class ThemePresets
	{
		public static readonly string[] Names = { "Dark", "Light", "Blueprint", "Green Screen", "Custom" };
		static readonly DrawSettings.ThemeDLS dark = DrawSettings.CreateDarkTheme();

		public static Color DefaultCustomBackground => dark.BackgroundCol;
		public static Color DefaultCustomGrid => dark.GridCol;
		public static Color DefaultCustomWire => dark.StateHighCol[(int)PinColour.Red];

		// The theme from the game's settings
		public static void Apply(AppSettings settings)
		{
			Apply(DrawSettings.ActiveTheme, (ThemeName)Mathf.Clamp(settings.Theme, 0, Names.Length - 1), ParseOr(settings.CustomBackground, DefaultCustomBackground), ParseOr(settings.CustomGrid, DefaultCustomGrid), ParseOr(settings.CustomWire, DefaultCustomWire));
		}

		public static void Apply(DrawSettings.ThemeDLS theme, ThemeName name, Color customBg, Color customGrid, Color customWire)
		{
			// Everything starts from the dark theme (the arrays are filled in, not replaced, since they may be held elsewhere)
			CopyColours(dark, theme);

			if (name == ThemeName.Light)
			{
				theme.BackgroundCol = Col255(236, 236, 232);
				theme.GridCol = Col255(214, 214, 210);
				for (int i = 0; i < 8; i++)
				{
					Color on = i == (int)PinColour.White ? new Color(0.3f, 0.3f, 0.3f) : dark.StateHighCol[i] * 0.82f;
					on.a = 1;
					theme.StateHighCol[i] = on;
					theme.StateLowCol[i] = Color.Lerp(on, theme.BackgroundCol, 0.72f);
					theme.StateHoverCol[i] = Color.Lerp(on, theme.BackgroundCol, 0.6f);
				}

				theme.StateDisconnectedCol = Col255(120, 120, 120);
				theme.SelectionBoxCol = new Color(0, 0, 0, 0.1f);
				theme.SelectionBoxMovingCol = new Color(0, 0, 0, 0.125f);
			}
			else if (name == ThemeName.Blueprint)
			{
				theme.BackgroundCol = Col255(24, 63, 124);
				theme.GridCol = Col255(46, 90, 156);
				for (int i = 0; i < 8; i++)
				{
					Color on = i == (int)PinColour.White ? Col255(230, 240, 255) : Color.Lerp(dark.StateHighCol[i], Color.white, 0.55f);
					Color off = i == (int)PinColour.White ? Col255(70, 110, 170) : Color.Lerp(on, theme.BackgroundCol, 0.7f);
					SetPair(theme, i, on, off);
				}

				theme.StateDisconnectedCol = Col255(12, 35, 80);
				theme.StateUnknownCol = Col255(120, 230, 255);
			}
			else if (name == ThemeName.GreenScreen)
			{
				theme.BackgroundCol = Col255(6, 12, 6);
				theme.GridCol = Col255(14, 34, 14);
				// Brighter colours become brighter greens, so they can still be told apart a little
				int[] order = Enumerable.Range(0, 8).OrderBy(i => Luminance(dark.StateHighCol[i])).ThenBy(i => i).ToArray();
				for (int i = 0; i < 8; i++)
				{
					float k = i == (int)PinColour.White ? 1 : 0.55f + 0.4f * Array.IndexOf(order, i) / 7f;
					Color on = i == (int)PinColour.White ? Col255(70, 255, 90) : new Color(0.27f * k, k, 0.35f * k);
					Color off = i == (int)PinColour.White ? Col255(20, 70, 20) : new Color(on.r * 0.29f, on.g * 0.275f, on.b * 0.22f);
					SetPair(theme, i, on, off);
				}

				theme.StateUnknownCol = Col255(200, 255, 120);
			}
			else if (name == ThemeName.Custom)
			{
				theme.BackgroundCol = Opaque(customBg);
				theme.GridCol = Opaque(customGrid);
				// (the 8 colours stay, for pins and for Wire colours: By Job; wires themselves all take the chosen colour)
				theme.OneWireColour = true;
				theme.OneWireOn = Opaque(customWire);
				theme.OneWireOff = new Color(customWire.r * 0.3f, customWire.g * 0.3f, customWire.b * 0.3f);
			}

			if (theme == DrawSettings.ActiveTheme) Game.CameraController.UpdateBackground();
		}

		public static string ToHex(Color col) => "#" + ColorUtility.ToHtmlStringRGB(col);

		public static Color ParseOr(string hex, Color fallback) => !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color col) ? Opaque(col) : fallback;

		static void CopyColours(DrawSettings.ThemeDLS from, DrawSettings.ThemeDLS to)
		{
			to.BackgroundCol = from.BackgroundCol;
			to.GridCol = from.GridCol;
			to.StateDisconnectedCol = from.StateDisconnectedCol;
			to.StateUnknownCol = from.StateUnknownCol;
			to.SelectionBoxCol = from.SelectionBoxCol;
			to.SelectionBoxMovingCol = from.SelectionBoxMovingCol;
			Array.Copy(from.StateHighCol, to.StateHighCol, 8);
			Array.Copy(from.StateLowCol, to.StateLowCol, 8);
			Array.Copy(from.StateHoverCol, to.StateHoverCol, 8);
			to.OneWireColour = false;
			to.OneWireOn = to.OneWireOff = Color.clear;
		}

		static void SetPair(DrawSettings.ThemeDLS theme, int i, Color on, Color off)
		{
			theme.StateHighCol[i] = on;
			theme.StateLowCol[i] = off;
			theme.StateHoverCol[i] = Color.Lerp(off, on, 0.15f);
		}

		static float Luminance(Color c) => 0.3f * c.r + 0.59f * c.g + 0.11f * c.b;
		static Color Opaque(Color c) => new(c.r, c.g, c.b, 1);
		static Color Col255(int r, int g, int b) => new(r / 255f, g / 255f, b / 255f, 1);
	}
}
