using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DLS.Description;
using DLS.Graphics;
using DLS.SaveSystem;
using Seb.Helpers;
using UnityEngine;

namespace DLS.Game
{
	public static class Main
	{
		public static readonly Version DLSVersion = new(2, 1, 6);
		public const string ModName = "DLS Workbench"; // (called the Pinout mod until version 1.6.0)
		public static readonly Version ModVersion = new(1, 16, 0); // version of DLS Workbench
		public static readonly Version DLSVersion_EarliestCompatible = new(2, 0, 0);
		public const string LastUpdatedString = "5 May 2025";
		public static AppSettings ActiveAppSettings;

		public static Project ActiveProject { get; private set; }

		public static Vector2Int FullScreenResolution => new(Display.main.systemWidth, Display.main.systemHeight);
		public static AudioState audioState;
		static int framesSinceProjectOpened;

		public static void Init(AudioState audioState)
		{
			// Fingers on a touchscreen are turned into mouse buttons by the game itself (see TouchInputSource), not by Unity
			Input.simulateMouseWithTouches = false;
			if (InputHelper.InputSource is not TouchInputSource) InputHelper.InputSource = new TouchInputSource(InputHelper.InputSource);
			SavePaths.ImportProjectsFromOriginalGame();
			SavePaths.EnsureDirectoryExists(SavePaths.ProjectsPath);
			SaveAndApplyAppSettings(Loader.LoadAppSettings());
			AppPrefs.OnStartup();
			Main.audioState = audioState;
		}

		public static void Update()
		{
			TouchInputSource.Active?.Update();
			if (UIDrawer.ActiveMenu != UIDrawer.MenuType.MainMenu)
			{
				CameraController.Update();
				ActiveProject.Update();
				UpdateLastProject();

				InteractionState.ClearFrame();
				WorldDrawer.DrawWorld(ActiveProject);
			}

			FileDrop.Update();
			UIDrawer.Draw();

			HandleGlobalInput();
		}


		public static void SaveAndApplyAppSettings(AppSettings newSettings)
		{
			// Save new settings
			ActiveAppSettings = newSettings;
			Saver.SaveAppSettings(newSettings);
			// Apply settings to app
			CommandKeys.ApplyChanges(newSettings.Shortcuts);
			int width = newSettings.fullscreenMode is FullScreenMode.Windowed ? newSettings.ResolutionX : FullScreenResolution.x;
			int height = newSettings.fullscreenMode is FullScreenMode.Windowed ? newSettings.ResolutionY : FullScreenResolution.y;
			Screen.SetResolution(width, height, newSettings.fullscreenMode);
			QualitySettings.vSyncCount = newSettings.VSyncEnabled ? 1 : 0;
			ThemePresets.Apply(newSettings);
		}

		// Continue where the player left off last time (if possible)
		public static void OpenLastProjectOrMainMenu()
		{
			string projectName = ActiveAppSettings.LastProject;
			LoadMainMenu();
			if (ActiveAppSettings.DisableResume || string.IsNullOrEmpty(projectName) || !Loader.ProjectExists(projectName)) return;

			// If anything goes wrong, then the game should start in the main menu the next time (see UpdateLastProject for where this is set again)
			SetLastProject(null);

			try
			{
				if (!MainMenu.CanOpenProject(Loader.LoadProjectDescription(projectName)).canOpen) return;
				CreateOrLoadProject(projectName);
				if (GameUpdater.LastUpdateMessage != null) Toast.Show(GameUpdater.LastUpdateMessage);
			}
			catch (Exception e)
			{
				Debug.LogException(e);
				LoadMainMenu();
			}
		}

		// Once the project has been open for a moment without any problems, remember it for the next time
		static void UpdateLastProject()
		{
			const int minFrames = 30;
			framesSinceProjectOpened++;
			if (framesSinceProjectOpened == minFrames) SetLastProject(ActiveProject.description.ProjectName);
		}

		public static void SaveShortcuts()
		{
			ActiveAppSettings.Shortcuts = CommandKeys.GetChanges();
			Saver.SaveAppSettings(ActiveAppSettings);
		}

		public static void SetLastProject(string projectName)
		{
			if (ActiveAppSettings.LastProject == projectName) return;
			ActiveAppSettings.LastProject = projectName;
			Saver.SaveAppSettings(ActiveAppSettings);
		}

		public static void LoadMainMenu()
		{
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.MainMenu);
		}

		public static void CreateOrLoadProject(string projectName, string startupChipName = "")
		{
			bool isNew = !Loader.ProjectExists(projectName);
			if (!isNew) ActiveProject = LoadProject(projectName);
			else ActiveProject = CreateProject(projectName);

			// (settings such as the grid and wire values are the same in every project)
			if (AppPrefs.OnProjectOpened(ref ActiveProject.description)) Saver.SaveProjectDescription(ActiveProject.description);
			GateTidy.TidyOnOpen(ActiveProject, isNew);
			PinNotesFill.FillOnOpen(ActiveProject, isNew);

			if (string.IsNullOrEmpty(startupChipName) && !ActiveAppSettings.DisableResume) ActiveProject.OpenChipsFromLastTime();
			else ActiveProject.LoadDevChipOrCreateNewIfDoesntExist(startupChipName);

			framesSinceProjectOpened = 0;
			ActiveProject.audioState = audioState; // (must be set before starting, since it's used by the simulation thread)
			ActiveProject.StartSimulation();
			SelfTest.RetestAll(ActiveProject.chipLibrary); // (in the background)
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
			ActiveProject.OfferUnsavedWork();
		}

		static Project CreateProject(string projectName)
		{
			ProjectDescription initialDescription = new()
			{
				ProjectName = projectName,
				DLSVersion_LastSaved = DLSVersion.ToString(),
				DLSVersion_EarliestCompatible = DLSVersion_EarliestCompatible.ToString(),
				CreationTime = DateTime.Now,
				Prefs_ChipPinNamesDisplayMode = PreferencesMenu.DisplayMode_OnHover,
				Prefs_MainPinNamesDisplayMode = PreferencesMenu.DisplayMode_OnHover,
				Prefs_MainPinLabelsDisplayMode = PreferencesMenu.DisplayMode_Always,
				Prefs_SimTargetStepsPerSecond = 1000,
				Prefs_SimStepsPerClockTick = 250,
				Prefs_SimPaused = false,
				AllCustomChipNames = Array.Empty<string>(),
				StarredList = BuiltinCollectionCreator.GetDefaultStarredList().ToList(),
				ChipCollections = new List<ChipCollection>(BuiltinCollectionCreator.CreateDefaultChipCollections())
			};

			Saver.SaveProjectDescription(initialDescription);
			return LoadProject(projectName);
		}

		public static void OpenSaveDataFolderInFileBrowser()
		{
			try
			{
				string path = SavePaths.AllData;

				if (!Directory.Exists(path)) throw new Exception("Path does not not exist: " + path);

				path = path.Replace("\\", "/");
				string url = "file://" + (path.StartsWith("/") ? path : "/" + path);
				Application.OpenURL(url);
			}
			catch (Exception e)
			{
				Debug.LogError("Error opening folder: " + e.Message);
			}
		}

		static Project LoadProject(string projectName) => Loader.LoadProject(projectName);

		static void HandleGlobalInput()
		{
			if (KeyboardShortcuts.OpenSaveDataFolderShortcutTriggered) OpenSaveDataFolderInFileBrowser();
		}

		public class Version
		{
			public readonly int Major;
			public readonly int Minor;
			public readonly int Patch;

			public Version(int major, int minor, int patch)
			{
				Major = major;
				Minor = minor;
				Patch = patch;
			}

			public int ToInt() => Major * 100000 + Minor * 1000 + Patch;

			public static Version Parse(string versionString)
			{
				string[] versionParts = versionString.Split('.');
				int major = int.Parse(versionParts[0]);
				int minor = int.Parse(versionParts[1]);
				int patch = int.Parse(versionParts[2]);
				return new Version(major, minor, patch);
			}

			public static bool TryParse(string versionString, out Version version)
			{
				try
				{
					version = Parse(versionString);
					return true;
				}
				catch
				{
					version = null;
					return false;
				}
			}

			public override string ToString() => $"{Major}.{Minor}.{Patch}";
		}
	}
}