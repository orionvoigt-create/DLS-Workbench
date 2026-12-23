using System;
using System.IO;

namespace DLS.SaveSystem
{
	// A copy of every project, made before the game changes to an older version (which may not keep everything that's in them)
	public static class SaveBackup
	{
		// Copies the projects folder into a new folder beside it, named after the reason and the time. Returns that folder.
		public static string BackUpProjects(string reason)
		{
			string parent = Path.GetDirectoryName(SavePaths.ProjectsPath);
			string name = $"{reason} {DateTime.Now:yyyy-MM-dd HH-mm}";
			string folder = Path.Combine(parent, name);
			for (int i = 2; Directory.Exists(folder); i++) folder = Path.Combine(parent, $"{name} ({i})");

			Directory.CreateDirectory(folder);
			if (Directory.Exists(SavePaths.ProjectsPath)) CopyFolder(SavePaths.ProjectsPath, folder);
			return folder;
		}

		// Copies one project's folder into a new folder beside the projects folder (inside it, a folder with the project's name). Returns the new folder.
		public static string BackUpProject(string projectName, string reason)
		{
			string parent = Path.GetDirectoryName(SavePaths.ProjectsPath);
			string name = $"{reason} {DateTime.Now:yyyy-MM-dd HH-mm}";
			string folder = Path.Combine(parent, name);
			for (int i = 2; Directory.Exists(folder); i++) folder = Path.Combine(parent, $"{name} ({i})");

			string target = Path.Combine(folder, projectName);
			Directory.CreateDirectory(target);
			string source = SavePaths.GetProjectPath(projectName);
			if (Directory.Exists(source)) CopyFolder(source, target);
			return folder;
		}

		// Where the next backup would go (for telling the player before it's made)
		public static string BackupParentFolder => Path.GetDirectoryName(SavePaths.ProjectsPath);

		static void CopyFolder(string source, string target)
		{
			foreach (string dir in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
			{
				Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(source, dir)));
			}

			foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
			{
				File.Copy(file, Path.Combine(target, Path.GetRelativePath(source, file)), true);
			}
		}
	}
}
