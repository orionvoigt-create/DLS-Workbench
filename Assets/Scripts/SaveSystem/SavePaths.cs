using System;
using System.IO;
using UnityEngine;

namespace DLS.SaveSystem
{
	public static class SavePaths
	{
		const bool UseBuildPathInEditor = false;

		public const string ProjectFileName = "ProjectDescription.json";
		public static readonly string dataPath_Build = Application.persistentDataPath;
		static readonly string dataPath_Editor = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "TestData");
		public static readonly string AllData = Application.isEditor && !UseBuildPathInEditor ? dataPath_Editor : dataPath_Build;

		// Path to save folder for all projects
		public static readonly string ProjectsPath = Path.Combine(AllData, "Projects");
		public static readonly string DeletedProjectsPath = Path.Combine(AllData, "Deleted Projects");
		public static readonly string AppSettingsPath = Path.Combine(AllData, "AppSettings.json");

		// Shared chip files (one folder for all projects, so that a chip shared from one project can be added to another)
		public static readonly string SharedChipsPath = Path.Combine(AllData, "Shared Chips");

		// This is a modified version of the game, with its own save folder next to the original's
		static readonly string ProjectsPath_OriginalGame = Path.Combine(dataPath_Build, "..", "Digital-Logic-Sim", "Projects");

		public static void EnsureDirectoryExists(string directoryPath) => Directory.CreateDirectory(directoryPath);

		// The first time this version is run, copy over the projects from the old save folder of this mod (see SaveFolderMigration), or else from the original game.
		// The originals are only read from, never modified.
		public static void ImportProjectsFromOriginalGame()
		{
			if (AllData != dataPath_Build || Directory.Exists(ProjectsPath)) return;
			if (SaveFolderMigration.CopyOldSavesIfNeeded(AllData, Path.Combine(dataPath_Build, "..", SaveFolderMigration.OldFolderName))) return;
			if (!Directory.Exists(ProjectsPath_OriginalGame)) return;

			try
			{
				// Copy to a temporary folder first, so that we don't end up with incomplete projects if something goes wrong
				string tempPath = SaveUtils.EnsureUniqueDirectoryName(Path.Combine(AllData, "Projects Import"));
				SaveUtils.CopyDirectory(ProjectsPath_OriginalGame, tempPath, true);
				Directory.Move(tempPath, ProjectsPath);
			}
			catch (Exception e)
			{
				Debug.LogError("Failed to import projects from original game: " + e.Message);
			}
		}

		// ---- Path to save folder for a specific project ----
		public static string GetProjectPath(string projectName) => Path.Combine(ProjectsPath, projectName);
		public static string GetDeletedProjectPath(string projectName) => Path.Combine(DeletedProjectsPath, projectName);
		public static string GetChipsPath(string projectName) => Path.Combine(GetProjectPath(projectName), "Chips");
		public static string GetDatasheetsPath(string projectName) => Path.Combine(GetProjectPath(projectName), "Datasheets");
		public static string GetDeletedChipsPath(string projectName) => Path.Combine(GetProjectPath(projectName), "Deleted Chips");
		public static string GetOlderSavesPath(string projectName, string chipName) => Path.Combine(GetProjectPath(projectName), "Backups", chipName);
		public static string GetUnsavedWorkPath(string projectName) => Path.Combine(GetProjectPath(projectName), "Unsaved Work.json");
		public static string GetProjectDescriptionPath(string projectName) => Path.Combine(GetProjectPath(projectName), ProjectFileName);
	}
}