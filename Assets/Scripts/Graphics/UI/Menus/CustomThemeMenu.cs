using DLS.Description;
using DLS.Game;
using DLS.SaveSystem;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;

namespace DLS.Graphics
{
	// EDIT CUSTOM THEME: three colours of the custom theme, shown on the board behind the menu as they're changed
	public static class CustomThemeMenu
	{
		const float Width = 32;
		const float Spacing = 0.6f;
		static readonly string[] partNames = { "BACKGROUND", "GRID", "WIRES ON" };
		static readonly UIHandle ID_Picker = new("CustomTheme_Picker");
		static readonly Color[] cols = new Color[3];
		static readonly Color activeTabTextCol = ColHelper.MakeCol("#3CD168");
		static readonly Color activeTabBackgroundCol = ColHelper.MakeCol("#1D1D1D");
		static AppSettings original;
		static int part;

		public static void OnMenuOpened()
		{
			original = Main.ActiveAppSettings;
			cols[0] = ThemePresets.ParseOr(original.CustomBackground, ThemePresets.DefaultCustomBackground);
			cols[1] = ThemePresets.ParseOr(original.CustomGrid, ThemePresets.DefaultCustomGrid);
			cols[2] = ThemePresets.ParseOr(original.CustomWire, ThemePresets.DefaultCustomWire);
			ShowPart(0);
		}

		// Returns true when the menu is closed (it goes back to Preferences)
		public static bool DrawMenu()
		{
			DrawSettings.UIThemeDLS theme = DrawSettings.ActiveUITheme;
			Draw.ID panelID = UI.ReservePanel();
			// (on the right and without the dark overlay, so that the board can be seen)
			Vector2 topLeft = new(UI.Width - Width - 4, UI.Height - 6);

			using (UI.BeginBoundsScope(true))
			{
				UI.DrawText("CUSTOM THEME", theme.FontBold, theme.FontSizeRegular, topLeft + Vector2.down * 1, Anchor.TextCentreLeft, new Color(0.46f, 1, 0.54f));

				Vector2 tabSize = new((Width - Spacing * 2) / 3, DrawSettings.ButtonHeight);
				float tabTop = topLeft.y - 2.5f;
				for (int i = 0; i < 3; i++)
				{
					Vector2 tabTopLeft = new(topLeft.x + (tabSize.x + Spacing) * i, tabTop);
					if (i == part) MenuHelper.DrawCentredTextWithBackground(partNames[i], tabTopLeft, tabSize, Anchor.TopLeft, activeTabTextCol, activeTabBackgroundCol, true);
					else if (UI.Button(partNames[i], theme.ButtonTheme, tabTopLeft, tabSize, true, false, false, Anchor.TopLeft)) ShowPart(i);
				}

				Color picked = UI.DrawColourPicker(ID_Picker, new Vector2(topLeft.x, tabTop - tabSize.y - Spacing * 2), Width, Anchor.TopLeft);
				if (picked != cols[part])
				{
					cols[part] = picked;
					ThemePresets.Apply(DrawSettings.ActiveTheme, ThemeName.Custom, cols[0], cols[1], cols[2]);
				}

				Vector2 buttonTopLeft = new(topLeft.x, UI.PrevBounds.Bottom - Spacing);
				MenuHelper.CancelConfirmResult result = MenuHelper.DrawCancelConfirmButtons(buttonTopLeft, Width, true);
				MenuHelper.DrawReservedMenuPanel(panelID, UI.GetCurrentBoundsScope());

				if (result == MenuHelper.CancelConfirmResult.Cancel)
				{
					ThemePresets.Apply(original);
					return true;
				}
				else if (result == MenuHelper.CancelConfirmResult.Confirm)
				{
					AppSettings settings = Main.ActiveAppSettings;
					settings.Theme = (int)ThemeName.Custom;
					settings.CustomBackground = ThemePresets.ToHex(cols[0]);
					settings.CustomGrid = ThemePresets.ToHex(cols[1]);
					settings.CustomWire = ThemePresets.ToHex(cols[2]);
					Main.ActiveAppSettings = settings;
					Saver.SaveAppSettings(settings);
					ThemePresets.Apply(settings);
					return true;
				}
			}

			return false;
		}

		static void ShowPart(int index)
		{
			part = index;
			UI.GetColourPickerState(ID_Picker).SetRGB(cols[index]);
		}
	}
}
