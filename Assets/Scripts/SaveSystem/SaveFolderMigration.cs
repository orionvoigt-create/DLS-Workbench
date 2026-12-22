using System;
using System.IO;
using UnityEngine;

namespace DLS.SaveSystem
{
	// Until version 1.6.0, this mod was called the Pinout mod, and its saves were in a folder called Digital-Logic-Sim-Pinout.
	// The first time that DLS Workbench is started, it copies the projects and settings from there. The old folder is never changed.
	public static class SaveFolderMigration
	{
		public const string OldFolderName = "Digital-Logic-Sim-Pinout";
		public const string NoteFileName = "copied-from-Digital-Logic-Sim-Pinout.txt";

		// Returns true if anything was copied
		public static bool CopyOldSavesIfNeeded(string newRoot, string oldRoot)
		{
			string oldProjects = Path.Combine(oldRoot, "Projects");
			string newProjects = Path.Combine(newRoot, "Projects");
			if (Directory.Exists(newProjects) || !Directory.Exists(oldProjects)) return false;

			try
			{
				Directory.CreateDirectory(newRoot);

				// Copy to a temporary folder first, so that there are no incomplete projects if something goes wrong
				string tempPath = SaveUtils.EnsureUniqueDirectoryName(Path.Combine(newRoot, "Projects Import"));
				SaveUtils.CopyDirectory(oldProjects, tempPath, true);
				Directory.Move(tempPath, newProjects);

				CopyIfThere("AppSettings.json");
				string deletedProjects = Path.Combine(oldRoot, "Deleted Projects");
				if (Directory.Exists(deletedProjects) && !Directory.Exists(Path.Combine(newRoot, "Deleted Projects"))) SaveUtils.CopyDirectory(deletedProjects, Path.Combine(newRoot, "Deleted Projects"), true);

				File.WriteAllText(Path.Combine(newRoot, NoteFileName), $"Projects and settings were copied from {oldRoot} on {DateTime.Now:yyyy-MM-dd HH:mm}. That folder was left as it was.");
				return true;
			}
			catch (Exception e)
			{
				Debug.LogError("Failed to copy saves from the Pinout mod: " + e.Message);
				return false;
			}

			void CopyIfThere(string fileName)
			{
				string from = Path.Combine(oldRoot, fileName), to = Path.Combine(newRoot, fileName);
				if (File.Exists(from) && !File.Exists(to)) File.Copy(from, to);
			}
		}
	}
}
