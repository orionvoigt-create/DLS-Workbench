using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Game;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;

namespace DLS.Graphics
{
	public static class BottomBarUI
	{
		const float barHeight = 3;
		const float padY = 0.3f;
		const float buttonSpacing = 0.25f;
		const float buttonHeight = barHeight - padY * 2;

		const string shortcutTextCol = "<color=#666666ff>";

		static readonly (string name, Command command)[] menuEntries =
		{
			("NEW CHIP", Command.NewChip),
			("SAVE CHIP", Command.Save),
			("FIND CHIP", Command.FindChip),
			("PREFS", Command.Preferences),
			("HELP", Command.Help),
			("QUIT", Command.MainMenu)
		};

		static readonly string[] menuButtonNames = new string[menuEntries.Length]; // (these include the keys)
		static int keysVersion = -1;

		const int NewChipButtonIndex = 0;
		const int SaveChipButtonIndex = 1;
		const int FindChipButtonIndex = 2;
		const int OptionsButtonIndex = 3;
		const int HelpButtonIndex = 4;
		const int QuitButtonIndex = 5;

		// ---- State ----
		static int toggleMenuFrame;

		// Where the menu opens (set by the tab bar, which has the button for it)
		public static Vector2 MenuTopLeft;

		static bool MenuButtonsAndShortcutsEnabled => Project.ActiveProject.CanEditViewedChip;

		// The bar at the bottom has been replaced by the parts panel: what's left here is the menu and its keyboard shortcuts
		public static void DrawUI(Project project)
		{
			if (UIDrawer.ActiveMenu == UIDrawer.MenuType.BottomBarMenuPopup)
			{
				DrawPopupMenu();
			}

			if (UIDrawer.ActiveMenu is UIDrawer.MenuType.BottomBarMenuPopup or UIDrawer.MenuType.None)
			{
				HandleKeyboardShortcuts();
			}
		}

		public static void ToggleMenu()
		{
			UIDrawer.ToggleBottomPopupMenu();
			toggleMenuFrame = Time.frameCount;
		}

		static void DrawPopupMenu()
		{
			UpdateMenuButtonNames();
			ButtonTheme theme = DrawSettings.ActiveUITheme.MenuPopupButtonTheme;
			float menuWidth = Draw.CalculateTextBoundsSize(menuButtonNames[0].AsSpan(), theme.fontSize, theme.font).x + 1;
			UI.StartNewLayer(); // (on top of the parts panel)
			Vector2 pos = MenuTopLeft + new Vector2(buttonSpacing, -buttonSpacing);
			Vector2 size = new(menuWidth, buttonHeight);
			Draw.ID panelID = UI.ReservePanel();

			using (UI.BeginBoundsScope(true))
			{
				if (UpdatePopup.IsUpdateAvailable && UI.Button("UPDATE TO " + GameUpdater.NewVersionName, DrawSettings.ActiveUITheme.MenuButtonTheme, pos, size, true, false, false, Anchor.TopLeft))
				{
					UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
					UpdatePopup.OpenFromProject();
				}

				if (UpdatePopup.IsUpdateAvailable) pos = UI.PrevBounds.BottomLeft;

				for (int i = 0; i < menuButtonNames.Length; i++)
				{
					bool buttonEnabled = MenuButtonsAndShortcutsEnabled || i is QuitButtonIndex or OptionsButtonIndex or HelpButtonIndex;
					if (i is NewChipButtonIndex && Project.ActiveProject.IsOnPage) buttonEnabled = false; // (an opened chip's page has no tabs: BACK first)
					string text = menuButtonNames[i];
					if (UI.Button(text, theme, pos, size, buttonEnabled, false, false, Anchor.TopLeft))
					{
						ButtonPressed(i);
					}

					pos = UI.PrevBounds.BottomLeft;
				}

				Bounds2D uiBounds = UI.GetCurrentBoundsScope();
				UI.ModifyPanel(panelID, uiBounds.Centre, uiBounds.Size + Vector2.one * (buttonSpacing * 2), Color.white);
			}

			// Close if clicked nothing or pressed esc
			if (UIDrawer.ActiveMenu is UIDrawer.MenuType.BottomBarMenuPopup)
			{
				if (InputHelper.IsAnyMouseButtonDownThisFrame_IgnoreConsumed() && Time.frameCount != toggleMenuFrame)
				{
					UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
				}

				if (KeyboardShortcuts.CancelShortcutTriggered)
				{
					UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
				}
			}

			void ButtonPressed(int i)
			{
				if (i == NewChipButtonIndex) CreateNewChip();
				else if (i == SaveChipButtonIndex)
				{
					if (Project.ActiveProject.IsOnPage) Project.ActiveProject.SaveOpenedChip(); // (saved where it is, with no new name)
					else OpenSaveMenu();
				}
				else if (i == FindChipButtonIndex) OpenSearchMenu();
				else if (i == OptionsButtonIndex) OpenPreferencesMenu();
				else if (i == HelpButtonIndex) UIDrawer.SetActiveMenu(UIDrawer.MenuType.Help);
				else if (i == QuitButtonIndex) ExitToMainMenu();
			}
		}

		static void UpdateMenuButtonNames()
		{
			if (keysVersion == CommandKeys.Version) return;
			keysVersion = CommandKeys.Version;

			const int nameLength = 13;
			int keyLength = menuEntries.Max(e => CommandKeys.GetName(e.command).Length);

			for (int i = 0; i < menuEntries.Length; i++)
			{
				menuButtonNames[i] = menuEntries[i].name.PadRight(nameLength) + shortcutTextCol + CommandKeys.GetName(menuEntries[i].command).PadRight(Mathf.Max(6, keyLength));
			}
		}

		static void ExitToMainMenu()
		{
			DevChipInstance[] unsavedChips = Project.ActiveProject.GetUnsavedChips();
			if (unsavedChips.Length > 0) UnsavedChangesPopup.OpenPopup(unsavedChips, ExitIfTrue);
			else ExitIfTrue(true);

			static void ExitIfTrue(bool exit)
			{
				if (exit)
				{
					Project.ActiveProject.NotifyExit(true);
					UIDrawer.SetActiveMenu(UIDrawer.MenuType.MainMenu);
				}
			}
		}

		static void OpenSaveMenu() => UIDrawer.SetActiveMenu(UIDrawer.MenuType.ChipSave);
		static void OpenSearchMenu() => UIDrawer.SetActiveMenu(UIDrawer.MenuType.Search);
		public static void OpenLibraryMenu() => UIDrawer.SetActiveMenu(UIDrawer.MenuType.ChipLibrary);
		static void OpenPreferencesMenu() => UIDrawer.SetActiveMenu(UIDrawer.MenuType.Preferences);

		static void CreateNewChip() => Project.ActiveProject.OpenBlankChipInTab();

		static void HandleKeyboardShortcuts()
		{
			if (MenuButtonsAndShortcutsEnabled)
			{
				Project project = Project.ActiveProject;
				if (KeyboardShortcuts.CreateNewChipShortcutTriggered) CreateNewChip();
				if (KeyboardShortcuts.SaveShortcutTriggered)
				{
					// (an opened chip is saved where it is, with no new name: SAVE on its bar)
					if (!project.IsOnPage) OpenSaveMenu();
					else if (!project.IsViewingPage) project.SaveOpenedChip();
				}
				if (KeyboardShortcuts.LibraryShortcutTriggered) OpenLibraryMenu();
			}

			if (KeyboardShortcuts.NextBarShortcutTriggered)
			{
				Project project = Project.ActiveProject;
				int barCount = StarredBars.Count(project.description);
				if (barCount > 1) PartsPanel.ShowBar(project, (project.description.ActiveStarredBar + 1) % barCount);
			}

			if (KeyboardShortcuts.PreferencesShortcutTriggered) OpenPreferencesMenu();
			if (KeyboardShortcuts.QuitToMainMenuShortcutTriggered) ExitToMainMenu();
		}

		public static void Reset()
		{
			toggleMenuFrame = 0;
		}
	}
}
