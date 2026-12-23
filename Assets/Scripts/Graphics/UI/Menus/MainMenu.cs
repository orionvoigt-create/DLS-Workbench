using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Game;
using DLS.SaveSystem;
using DLS.Simulation;
using Seb.Helpers;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;

namespace DLS.Graphics
{
	public static class MainMenu
	{
		public const int MaxProjectNameLength = 20;
		const bool capitalize = true;

		static MenuScreen activeMenuScreen = MenuScreen.Main;
		static MenuScreen helpReturnScreen = MenuScreen.Main;
		static PopupKind activePopup = PopupKind.None;

		static readonly UIHandle ID_ProjectNameInput = new("MainMenu_ProjectNameInputField");
		static readonly UIHandle ID_ProjectsScrollView = new("MainMenu_ProjectsScrollView");


		static readonly Func<string, bool> projectNameValidator = ProjectNameValidator;
		static readonly UI.ScrollViewDrawContentFunc loadProjectScrollViewDrawer = DrawAllProjectsInScrollView;


		static readonly string[] menuButtonNames =
		{
			FormatButtonString("New Project"),
			FormatButtonString("Open Project"),
			FormatButtonString("Preferences"),
			FormatButtonString("Versions"),
			FormatButtonString("Help"),
			FormatButtonString("Quit")
		};

		static readonly string[] openProjectButtonNames =
		{
			FormatButtonString("Back"),
			FormatButtonString("Delete"),
			FormatButtonString("Duplicate"),
			FormatButtonString("Rename"),
			FormatButtonString("Open")
		};


		static readonly bool[] openProjectButtonStates = new bool[openProjectButtonNames.Length];

		static ProjectDescription[] allProjectDescriptions;
		static string[] allProjectNames;
		static (bool compatible, string message)[] projectCompatibilities;

		static int selectedProjectIndex;

		static readonly string authorString = "Created by: Sebastian Lague";
		static readonly string versionString = CreateVersionString(string.Empty);
		static readonly string versionString_upToDate = CreateVersionString(" - up to date");
		static readonly string versionString_checkFailed = CreateVersionString(" - couldn't check for updates");
		static string SelectedProjectName => allProjectDescriptions[selectedProjectIndex].ProjectName;

		static string FormatButtonString(string s) => capitalize ? s.ToUpper() : s;

		public static void Draw()
		{
			Simulator.UpdateInPausedState();
			
			// (Preferences and the menus opened from it handle Escape themselves: it cancels their changes. The help goes back to where it was opened from.)
			bool screenHandlesEscape = activeMenuScreen is MenuScreen.Preferences or MenuScreen.Shortcuts or MenuScreen.CustomTheme or MenuScreen.Versions or MenuScreen.Help;
			if (KeyboardShortcuts.CancelShortcutTriggered && activePopup == PopupKind.None && !screenHandlesEscape)
			{
				BackToMain();
			}

			UI.DrawFullscreenPanel(ColHelper.MakeCol255(47, 47, 53));
			const string title = "DIGITAL LOGIC SIM";
			const float titleFontSize = 11.5f;
			const float titleHeight = 24;
			const float shaddowOffset = -0.33f;
			Color shadowCol = ColHelper.MakeCol255(87, 94, 230);

			// (the title is left out behind the bigger menus, which cover where it goes)
			if (activeMenuScreen is MenuScreen.Main or MenuScreen.LoadProject)
			{
				UI.DrawText(title, FontType.Born2bSporty, titleFontSize, UI.Centre + Vector2.up * (titleHeight + shaddowOffset), Anchor.CentreTop, shadowCol);
				UI.DrawText(title, FontType.Born2bSporty, titleFontSize, UI.Centre + Vector2.up * titleHeight, Anchor.CentreTop, Color.white);
				UI.DrawText("WORKBENCH", FontType.Born2bSporty, titleFontSize * 0.4f, UI.Centre + Vector2.up * (titleHeight - 11.5f), Anchor.CentreTop, shadowCol); // (the name of this mod)
			}

			if (activeMenuScreen != MenuScreen.Help) DrawVersionInfo(); // (the help covers the whole screen, and text would show through it)

			switch (activeMenuScreen)
			{
				case MenuScreen.Main:
					DrawMainScreen();
					break;
				case MenuScreen.LoadProject:
					DrawLoadProjectScreen();
					break;
				case MenuScreen.Preferences:
				{
					PreferencesMenu.Result result = PreferencesMenu.DrawMenu(null);
					if (result == PreferencesMenu.Result.Closed) BackToMain();
					else if (result == PreferencesMenu.Result.OpenShortcuts)
					{
						activeMenuScreen = MenuScreen.Shortcuts;
						ShortcutsMenu.OnMenuOpened();
					}
					else if (result == PreferencesMenu.Result.OpenCustomTheme)
					{
						activeMenuScreen = MenuScreen.CustomTheme;
						CustomThemeMenu.OnMenuOpened();
					}
					else if (result == PreferencesMenu.Result.OpenVersions) OpenVersions(true);

					break;
				}
				case MenuScreen.Versions:
				{
					VersionsMenu.Result result = VersionsMenu.DrawMenu();
					if (result == VersionsMenu.Result.Closed)
					{
						if (VersionsMenu.OpenedFromPreferences) OpenPreferences();
						else BackToMain();
					}
					else if (result == VersionsMenu.Result.Installing)
					{
						BackToMain();
						activePopup = PopupKind.Update;
					}

					break;
				}
				case MenuScreen.Shortcuts:
					if (ShortcutsMenu.DrawMenu()) OpenPreferences();
					break;
				case MenuScreen.CustomTheme:
					if (CustomThemeMenu.DrawMenu()) OpenPreferences();
					break;
				case MenuScreen.Help:
					if (HelpMenu.DrawContents())
					{
						// (back to the screen it was opened from, as it was: a ? in the preferences keeps the changes not yet confirmed)
						if (helpReturnScreen == MenuScreen.Main) BackToMain();
						else activeMenuScreen = helpReturnScreen;
					}

					break;
			}

			switch (activePopup)
			{
				case PopupKind.DeleteConfirmation:
					DrawDeleteProjectConfirmationPopup();
					break;
				case PopupKind.NamePopup_RenameProject:
					DrawNamePopup();
					break;
				case PopupKind.NamePopup_DuplicateProject:
					DrawNamePopup();
					break;
				case PopupKind.NamePopup_NewProject:
					DrawNamePopup();
					break;
				case PopupKind.Update:
					if (UpdatePopup.Draw()) activePopup = PopupKind.None;
					break;
			}
		}

		public static void OnMenuOpened()
		{
			activeMenuScreen = MenuScreen.Main;
			activePopup = PopupKind.None;
			selectedProjectIndex = -1;
			NextTip();
		}

		// ---- A tip under the buttons: a different one each time the main menu opens (PREFERENCES, HELP turns them off) ----
		static int tipIndex = -1;

		static void NextTip()
		{
			int count = HelpTopics.Tips.Count;
			if (count == 0) return;
			tipIndex = tipIndex < 0 ? (int)(System.DateTime.Now.Ticks / 10_000_000 % count) : (tipIndex + 1) % count;
		}

		static List<string> tipLines;
		static (int index, int keys, float fontSize) tipLinesFor = (-1, -1, 0);

		static void DrawTip(DrawSettings.UIThemeDLS theme)
		{
			if (Main.ActiveAppSettings.HelpTipsOff || GameUpdater.LastUpdateMessage != null) return;

			float fontSize = theme.FontSizeRegular;
			if (tipLinesFor != (tipIndex, CommandKeys.Version, fontSize)) // (made again only when the tip, the keys in it, or the theme change)
			{
				IReadOnlyList<string> tips = HelpTopics.Tips;
				if (tips.Count == 0) return;
				if (tipIndex < 0 || tipIndex >= tips.Count) NextTip();
				tipLines = PreferencesMenu.WrapText("Tip: " + tips[tipIndex], 80, fontSize, theme.FontRegular);
				tipLinesFor = (tipIndex, CommandKeys.Version, fontSize);
			}

			List<string> lines = tipLines;
			float lineHeight = fontSize * 1.35f;
			float y = 9.2f;
			foreach (string line in lines.Take(2))
			{
				UI.DrawText(line, theme.FontRegular, fontSize, new Vector2(UI.Centre.x, y), Anchor.TextCentre, new Color(1, 1, 1, 0.55f));
				y -= lineHeight;
			}
		}

		static void DrawMainScreen()
		{
			if (activePopup != PopupKind.None) return;

			DrawSettings.UIThemeDLS theme = DrawSettings.ActiveUITheme;
			float buttonWidth = 15;

			int buttonIndex = UI.VerticalButtonGroup(menuButtonNames, theme.MainMenuButtonTheme, UI.Centre + Vector2.up * 6, new Vector2(buttonWidth, 0), false, true, 1);

			if (buttonIndex == 0 || KeyboardShortcuts.MainMenu_NewProjectShortcutTriggered) // New project
			{
				RefreshLoadedProjects();
				activePopup = PopupKind.NamePopup_NewProject;
			}
			else if (buttonIndex == 1 || KeyboardShortcuts.MainMenu_OpenProjectShortcutTriggered) // Load project
			{
				RefreshLoadedProjects();
				selectedProjectIndex = -1;
				activeMenuScreen = MenuScreen.LoadProject;
			}
			else if (buttonIndex == 2) OpenPreferences();
			else if (KeyboardShortcuts.MainMenu_SettingsShortcutTriggered)
			{
				PreferencesMenu.OpenAtPage(PreferencesMenu.Page.Window);
				OpenPreferences();
			}
			else if (buttonIndex == 3) OpenVersions(false);
			else if (buttonIndex == 4 || KeyboardShortcuts.HelpShortcutTriggered) OpenHelp();
			else if (buttonIndex == 5 || KeyboardShortcuts.MainMenu_QuitShortcutTriggered) // Quit
			{
				Quit();
			}
			else if (UpdatePopup.DrawOffer(new Vector2(UI.Centre.x, 12)))
			{
				activePopup = PopupKind.Update;
			}

			DrawTip(theme);

			if (GameUpdater.LastUpdateMessage != null)
			{
				Color messageCol = GameUpdater.LastUpdateSucceeded ? new Color(0.46f, 1, 0.54f) : Color.yellow;
				UI.DrawText(GameUpdater.LastUpdateMessage, theme.FontRegular, theme.FontSizeRegular, new Vector2(UI.Centre.x, 6.5f), Anchor.TextCentre, messageCol);
			}
		}

		static void DrawLoadProjectScreen()
		{
			const int backButtonIndex = 0;
			const int deleteButtonIndex = 1;
			const int duplicateButtonIndex = 2;
			const int renameButtonIndex = 3;
			const int openButtonIndex = 4;
			DrawSettings.UIThemeDLS theme = DrawSettings.ActiveUITheme;

			// (the list starts below the title, and is grey inside so that it stands out from the menu behind it)
			Vector2 pos = UI.Centre + new Vector2(0, ListTopAboveCentre);
			Vector2 size = new(68, 24);
			ScrollViewTheme listTheme = theme.ScrollTheme;
			listTheme.backgroundCol = ColHelper.MakeCol255(62, 62, 70);

			UI.DrawScrollView(ID_ProjectsScrollView, pos, size, Anchor.CentreTop, listTheme, loadProjectScrollViewDrawer);
			ButtonTheme buttonTheme = DrawSettings.ActiveUITheme.MainMenuButtonTheme;

			bool projectSelected = selectedProjectIndex >= 0 && selectedProjectIndex < allProjectDescriptions.Length;
			bool compatibleProject = projectSelected && projectCompatibilities[selectedProjectIndex].compatible;

			for (int i = 0; i < openProjectButtonStates.Length; i++)
			{
				bool buttonEnabled = activePopup == PopupKind.None && (compatibleProject || i == backButtonIndex || (i == deleteButtonIndex && projectSelected));
				openProjectButtonStates[i] = buttonEnabled;
			}

			Vector2 buttonRegionPos = UI.PrevBounds.BottomLeft + Vector2.down * DrawSettings.VerticalButtonSpacing;
			int buttonIndex = UI.HorizontalButtonGroup(openProjectButtonNames, openProjectButtonStates, buttonTheme, buttonRegionPos, UI.PrevBounds.Width, UILayoutHelper.DefaultSpacing, 0, Anchor.TopLeft);

			if (projectSelected && !compatibleProject)
			{
				Vector2 errorMessagePos = UI.PrevBounds.BottomLeft + Vector2.down * (DrawSettings.DefaultButtonSpacing * 2);
				UI.DrawText(projectCompatibilities[selectedProjectIndex].message, buttonTheme.font, buttonTheme.fontSize, errorMessagePos, Anchor.TopLeft, Color.yellow);
			}

			// ---- Handle button input ----
			if (buttonIndex == backButtonIndex) BackToMain();
			else if (buttonIndex == deleteButtonIndex) activePopup = PopupKind.DeleteConfirmation;
			else if (buttonIndex == duplicateButtonIndex) activePopup = PopupKind.NamePopup_DuplicateProject;
			else if (buttonIndex == renameButtonIndex) activePopup = PopupKind.NamePopup_RenameProject;
			else if (buttonIndex == openButtonIndex) Main.CreateOrLoadProject(SelectedProjectName, string.Empty);
		}

		static bool ProjectNameValidator(string inputString) => inputString.Length <= 20 && !SaveUtils.NameContainsForbiddenChar(inputString);

		static void DrawAllProjectsInScrollView(Vector2 topLeft, float width, bool isLayoutPass)
		{
			float spacing = 0;
			bool enabled = activePopup == PopupKind.None;

			for (int i = 0; i < allProjectDescriptions.Length; i++)
			{
				ProjectDescription desc = allProjectDescriptions[i];
				bool selected = i == selectedProjectIndex;
				ButtonTheme buttonTheme = selected ? DrawSettings.ActiveUITheme.ProjectSelectionButtonSelected : DrawSettings.ActiveUITheme.ProjectSelectionButton;
				if (!projectCompatibilities[i].compatible) buttonTheme.textCols.normal.a = 0.5f;

				if (UI.Button(desc.ProjectName, buttonTheme, topLeft, new Vector2(width, 0), enabled, false, true, Anchor.TopLeft))
				{
					selectedProjectIndex = i;
				}

				topLeft = UI.PrevBounds.BottomLeft + Vector2.down * spacing;
			}
		}


		static void RefreshLoadedProjects()
		{
			allProjectDescriptions = Loader.LoadAllProjectDescriptions();
			allProjectNames = allProjectDescriptions.Select(d => d.ProjectName).ToArray();
			projectCompatibilities = allProjectDescriptions.Select(d => CanOpenProject(d)).ToArray();
		}

		public static (bool canOpen, string failureReason) CanOpenProject(ProjectDescription projectDescription)
		{
			try
			{
				Main.Version earliestCompatible = Main.Version.Parse(projectDescription.DLSVersion_EarliestCompatible);
				Main.Version currentVersion = Main.DLSVersion;

				// In case project was made with a newer version of the sim, check if this version is able to open it
				bool canOpen = currentVersion.ToInt() >= earliestCompatible.ToInt();
				string failureReason = canOpen ? string.Empty : $"This project requires version {earliestCompatible} or later.";
				return (canOpen, failureReason);
			}
			catch
			{
				Debug.Log("Incompatible project: " + projectDescription.ProjectName);
				return (false, "Unrecognized project format");
			}
		}

		static void BackToMain()
		{
			UI.GetInputFieldState(ID_ProjectNameInput).ClearText();
			activeMenuScreen = MenuScreen.Main;
			activePopup = PopupKind.None;
		}


		const float ListTopAboveCentre = 8.5f;

		static void OpenVersions(bool fromPreferences)
		{
			activeMenuScreen = MenuScreen.Versions;
			VersionsMenu.OpenedFromPreferences = fromPreferences;
			VersionsMenu.OnMenuOpened();
		}

		// Shows the help, from whichever screen of the main menu is open (HelpMenu.OpenAt chooses the topic)
		public static void OpenHelp()
		{
			if (activeMenuScreen != MenuScreen.Help) helpReturnScreen = activeMenuScreen;
			activeMenuScreen = MenuScreen.Help;
			HelpMenu.OnMenuOpened();
		}

		public static bool IsHelpShown => UIDrawer.ActiveMenu == UIDrawer.MenuType.MainMenu && activeMenuScreen == MenuScreen.Help;

		static void OpenPreferences()
		{
			activeMenuScreen = MenuScreen.Preferences;
			PreferencesMenu.OnMenuOpened(null);
		}

		static void DrawNamePopup()
		{
			DrawSettings.UIThemeDLS theme = DrawSettings.ActiveUITheme;

			UI.StartNewLayer();
			UI.DrawFullscreenPanel(theme.MenuBackgroundOverlayCol);

			using (UI.BeginBoundsScope(true))
			{
				Draw.ID panelID = UI.ReservePanel();

				InputFieldTheme inputTheme = theme.ChipNameInputField;

				Vector2 charSize = UI.CalculateTextSize("M", inputTheme.fontSize, inputTheme.font);
				Vector2 padding = new(2, 2);
				Vector2 inputFieldSize = new Vector2(charSize.x * MaxProjectNameLength, charSize.y) + padding * 2;


				InputFieldState state = UI.InputField(ID_ProjectNameInput, inputTheme, UI.Centre, inputFieldSize, "", Anchor.Centre, padding.x, projectNameValidator, true);

				string projectName = state.text;
				bool validProjectName = !string.IsNullOrWhiteSpace(projectName) && SaveUtils.ValidFileName(projectName);
				bool projectNameAlreadyExists = false;
				foreach (string existingProjectName in allProjectNames)
				{
					projectNameAlreadyExists |= string.Equals(projectName, existingProjectName, StringComparison.CurrentCultureIgnoreCase);
				}

				bool canCreateProject = validProjectName && !projectNameAlreadyExists;

				Vector2 buttonsRegionSize = new(inputFieldSize.x, 5);
				Vector2 buttonsRegionCentre = UILayoutHelper.CalculateCentre(UI.PrevBounds.BottomLeft, buttonsRegionSize, Anchor.TopLeft);
				(Vector2 size, Vector2 centre) layoutCancel = UILayoutHelper.HorizontalLayout(2, 0, buttonsRegionCentre, buttonsRegionSize);
				(Vector2 size, Vector2 centre) layoutConfirm = UILayoutHelper.HorizontalLayout(2, 1, buttonsRegionCentre, buttonsRegionSize);

				bool cancelButton = UI.Button("CANCEL", theme.MainMenuButtonTheme, layoutCancel.centre, new Vector2(layoutCancel.size.x, 0), true, false, true);
				bool confirmButton = UI.Button("CONFIRM", theme.MainMenuButtonTheme, layoutConfirm.centre, new Vector2(layoutConfirm.size.x, 0), canCreateProject, false, true);

				if (cancelButton || KeyboardShortcuts.CancelShortcutTriggered)
				{
					state.ClearText();
					activePopup = PopupKind.None;
				}

				if (confirmButton || KeyboardShortcuts.ConfirmShortcutTriggered)
				{
					state.ClearText();
					PopupKind kind = activePopup;
					activePopup = PopupKind.None;
					OnNamePopupConfirmed(kind, projectName);
				}

				UI.ModifyPanel(panelID, UI.GetCurrentBoundsScope().Centre, UI.GetCurrentBoundsScope().Size + Vector2.one * 2, ColHelper.MakeCol255(37, 37, 43));
			}
		}

		static void OnNamePopupConfirmed(PopupKind kind, string name)
		{
			if (kind is PopupKind.NamePopup_RenameProject or PopupKind.NamePopup_DuplicateProject)
			{
				if (kind is PopupKind.NamePopup_RenameProject)
				{
					Saver.RenameProject(SelectedProjectName, name);
					if (Main.ActiveAppSettings.LastProject == SelectedProjectName) Main.SetLastProject(name);
				}

				if (kind is PopupKind.NamePopup_DuplicateProject) Saver.DuplicateProject(SelectedProjectName, name);

				RefreshLoadedProjects();
				selectedProjectIndex = 0; // the modified project will now be at top of list
				UI.GetScrollbarState(ID_ProjectsScrollView).scrollY = 0; // scroll to top so selection is visible
			}
			else if (kind is PopupKind.NamePopup_NewProject)
			{
				Main.CreateOrLoadProject(name);
			}
		}

		static void DrawDeleteProjectConfirmationPopup()
		{
			DrawSettings.UIThemeDLS theme = DrawSettings.ActiveUITheme;

			UI.StartNewLayer();
			UI.DrawFullscreenPanel(theme.MenuBackgroundOverlayCol);

			using (UI.BeginBoundsScope(true))
			{
				Draw.ID panelID = UI.ReservePanel();
				UI.DrawText("Are you sure you want to delete this project?", theme.FontRegular, theme.FontSizeRegular, UI.Centre, Anchor.Centre, Color.yellow);

				Vector2 buttonRegionTopLeft = UI.PrevBounds.BottomLeft + Vector2.down * DrawSettings.VerticalButtonSpacing;
				float buttonRegionWidth = UI.PrevBounds.Width;
				int buttonIndex = UI.HorizontalButtonGroup(new[] { "CANCEL", "DELETE" }, theme.MainMenuButtonTheme, buttonRegionTopLeft, buttonRegionWidth, DrawSettings.HorizontalButtonSpacing, 0, Anchor.TopLeft);
				UI.ModifyPanel(panelID, UI.GetCurrentBoundsScope().Centre, UI.GetCurrentBoundsScope().Size + Vector2.one * 2, ColHelper.MakeCol255(37, 37, 43));

				if (buttonIndex == 0) // Cancel
				{
					activePopup = PopupKind.None;
				}
				else if (buttonIndex == 1) // Delete
				{
					Saver.DeleteProject(SelectedProjectName);
					selectedProjectIndex = -1;
					RefreshLoadedProjects();
					activePopup = PopupKind.None;
				}
			}
		}

		static void DrawVersionInfo()
		{
			DrawSettings.UIThemeDLS theme = DrawSettings.ActiveUITheme;
			UI.DrawPanel(UI.BottomLeft, new Vector2(UI.Width, 4), ColHelper.MakeCol255(37, 37, 43), Anchor.BottomLeft);

			float pad = 1;
			Color col = new(1, 1, 1, 0.5f);

			Vector2 versionPos = UI.PrevBounds.CentreLeft + Vector2.right * pad;
			Vector2 datePos = UI.PrevBounds.CentreRight + Vector2.left * pad;
			UI.DrawText(authorString, theme.FontRegular, theme.FontSizeRegular, versionPos, Anchor.TextCentreLeft, col);

			string versionText = GameUpdater.CurrentStage switch
			{
				GameUpdater.Stage.UpToDate => versionString_upToDate,
				GameUpdater.Stage.CheckFailed => versionString_checkFailed,
				_ => versionString
			};
			UI.DrawText(versionText, theme.FontRegular, theme.FontSizeRegular, datePos, Anchor.TextCentreRight, col);
		}

		static string CreateVersionString(string status) => $"{Main.ModName} {Main.ModVersion}{status} (mod of Digital Logic Sim {Main.DLSVersion})";

		static void Quit()
		{
			Application.Quit();
		}

		enum MenuScreen
		{
			Main,
			LoadProject,
			Preferences,
			Shortcuts,
			CustomTheme,
			Versions,
			Help
		}

		enum PopupKind
		{
			None,
			DeleteConfirmation,
			NamePopup_RenameProject,
			NamePopup_DuplicateProject,
			NamePopup_NewProject,
			Update
		}
	}
}