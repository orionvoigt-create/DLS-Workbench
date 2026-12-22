using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using DLS.SaveSystem;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace DLS.Game
{
	// Replaces the game with a newer version. A running program can't be replaced, so this is done by the new version: the old one starts it (without
	// a window) and closes itself, after which the new version copies itself to the folder of the old one, and then starts the game from there.
	public static class UpdateInstaller
	{
		public enum InstallerState
		{
			Starting,
			Running,
			Failed
		}

		// Until version 1.6.0, the game was called Digital-Logic-Sim-Pinout. A game that has been updated from that version may still have the old names.
		static readonly string[] gameNames = { "DLS-Workbench", "Digital-Logic-Sim-Pinout" };

		// Name of the game's program in the given folder (null if there isn't one)
		static string GetGameName(string folder) => gameNames.FirstOrDefault(name => File.Exists(Path.Combine(folder, name + ".exe")) && Directory.Exists(Path.Combine(folder, name + "_Data")));
		static string GetExePath(string folder) => Path.Combine(folder, (GetGameName(folder) ?? gameNames[0]) + ".exe");
		const string InstallArgument = "-installUpdate";
		const string StartedFileName = "started.txt";
		const string ResultFileName = "result.txt";
		const string ResultSuccess = "ok";
		const string NewSuffix = ".update-new";
		const string OldSuffix = ".update-old";
		const int RetryDelayMs = 500;
		static int maxRetries = 20;

		static Process installer;
		static float installerStartTime;

		// True if this instance of the game has only been started for installing itself
		public static readonly bool IsInstalling = Array.IndexOf(Environment.GetCommandLineArgs(), InstallArgument) != -1;

		// ---- Old version ----

		public static bool IsGameFolder(string folder)
		{
			return GetGameName(folder) != null && File.Exists(Path.Combine(folder, "UnityPlayer.dll"));
		}

		public static bool CanReplaceGameFiles(string gameFolder)
		{
			if (!IsGameFolder(gameFolder)) return false;

			try
			{
				// Check if we're allowed to write to this folder
				string testPath = Path.Combine(gameFolder, "test" + NewSuffix);
				File.WriteAllText(testPath, string.Empty);
				File.Delete(testPath);
				return true;
			}
			catch (Exception)
			{
				return false;
			}
		}

		public static void StartInstaller(string newFolder, string gameFolder, string updateFolder)
		{
			string logPath = Path.Combine(updateFolder, "log.txt");
			int processID = Process.GetCurrentProcess().Id;

			installer = Process.Start(new ProcessStartInfo
			{
				FileName = GetExePath(newFolder),
				Arguments = $"-batchmode -nographics -logFile \"{logPath}\" {InstallArgument} \"{gameFolder}\" \"{updateFolder}\" {processID}",
				WorkingDirectory = newFolder,
				UseShellExecute = false
			});
			installerStartTime = Time.unscaledTime;
		}

		public static InstallerState GetInstallerState(string updateFolder)
		{
			const float maxStartTime = 30;
			if (File.Exists(Path.Combine(updateFolder, StartedFileName))) return InstallerState.Running;
			if (installer == null || installer.HasExited || Time.unscaledTime - installerStartTime > maxStartTime) return InstallerState.Failed;
			return InstallerState.Starting;
		}

		// ---- New version ----

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		static void InstallIfRequested()
		{
			string[] args = Environment.GetCommandLineArgs();
			int index = Array.IndexOf(args, InstallArgument);
			if (index == -1) return;

			if (index + 3 >= args.Length)
			{
				SingleInstance.CloseImmediately();
				return;
			}

			string gameFolder = args[index + 1];
			string updateFolder = args[index + 2];
			string newFolder = Path.GetDirectoryName(Path.GetFullPath(Application.dataPath));
			string result = ResultSuccess;

			try
			{
				File.WriteAllText(Path.Combine(updateFolder, StartedFileName), string.Empty);
				if (int.TryParse(args[index + 3], out int oldProcessID)) WaitForExit(oldProcessID);
				ReplaceGameFiles(newFolder, gameFolder);
			}
			catch (Exception e)
			{
				result = "failed\n" + e.Message;
			}

			File.WriteAllText(Path.Combine(updateFolder, ResultFileName), result);

			// Start the game again (this is still the old version if something went wrong).
			// Using the shell means that it doesn't inherit our open files, so that it's able to delete the log.
			Process.Start(new ProcessStartInfo { FileName = GetExePath(gameFolder), WorkingDirectory = gameFolder, UseShellExecute = true });
			SingleInstance.CloseImmediately();
		}

		static void WaitForExit(int processID)
		{
			const int maxWaitMs = 60 * 1000;

			try
			{
				using Process process = Process.GetProcessById(processID);
				process.WaitForExit(maxWaitMs);
			}
			catch (ArgumentException)
			{
				// Has already exited
			}
		}

		// Replace the game with the one in the new folder. Other files that the player has put in the game's folder are left alone.
		// If anything goes wrong, then the old version is restored.
		public static void ReplaceGameFiles(string newFolder, string gameFolder)
		{
			if (!IsGameFolder(newFolder) || !IsGameFolder(gameFolder)) throw new InvalidOperationException("The folder of the game wasn't found.");

			string[] names = Directory.GetFileSystemEntries(newFolder).Select(Path.GetFileName).ToArray();
			string oldGameName = GetGameName(gameFolder), newGameName = GetGameName(newFolder);
			List<string> movedAway = new();
			List<string> putInPlace = new();

			try
			{
				// Start with the part that takes the longest and is the most likely to fail (for example if the disk is full), since nothing has been changed yet
				foreach (string name in names)
				{
					Delete(GetPath(name + NewSuffix));
					Copy(Path.Combine(newFolder, name), GetPath(name + NewSuffix));
				}

				// Then swap old and new, which only means renaming them
				foreach (string name in names)
				{
					if (Exists(GetPath(name)))
					{
						Delete(GetPath(name + OldSuffix));
						Retry(() => Move(GetPath(name), GetPath(name + OldSuffix)));
						movedAway.Add(name);
					}

					Retry(() => Move(GetPath(name + NewSuffix), GetPath(name)));
					putInPlace.Add(name);
				}
			}
			catch (Exception)
			{
				foreach (string name in putInPlace) TryRestore(() => Delete(GetPath(name)));
				foreach (string name in movedAway) TryRestore(() => Move(GetPath(name + OldSuffix), GetPath(name)));
				foreach (string name in names) TryDelete(GetPath(name + NewSuffix));
				throw;
			}

			foreach (string name in names) TryDelete(GetPath(name + OldSuffix));

			// A game that still had the old names now has the new ones as well, so the old ones aren't needed anymore
			if (oldGameName != newGameName)
			{
				TryDelete(GetPath(oldGameName + ".exe"));
				TryDelete(GetPath(oldGameName + "_Data"));
			}

			return;

			string GetPath(string name) => Path.Combine(gameFolder, name);

			// Restore as much as possible, even if there's a problem with one of the files
			static void TryRestore(Action action)
			{
				try
				{
					Retry(action);
				}
				catch (Exception e)
				{
					Debug.LogError("Couldn't restore old version: " + e.Message);
				}
			}
		}

		// ---- After the update ----

		public static (bool hasResult, bool succeeded, string message) ReadResult(string updateFolder)
		{
			string path = Path.Combine(updateFolder, ResultFileName);
			if (!File.Exists(path)) return (false, false, null);

			string[] lines = File.ReadAllLines(path);
			bool succeeded = lines.Length > 0 && lines[0] == ResultSuccess;
			return (true, succeeded, succeeded ? string.Empty : string.Join(" ", lines.Skip(1)));
		}

		public static void DeleteResult(string updateFolder) => File.Delete(Path.Combine(updateFolder, ResultFileName));

		// Files of the old version may have still been in use when it was replaced
		public static void DeleteOldFiles(string gameFolder)
		{
			if (!IsGameFolder(gameFolder)) return;

			foreach (string path in Directory.GetFileSystemEntries(gameFolder, "*" + OldSuffix))
			{
				bool hasBeenReplaced = Exists(path.Substring(0, path.Length - OldSuffix.Length));
				if (hasBeenReplaced) TryDelete(path);
			}
		}

		// ---- Helpers for both files and folders ----

		static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

		static void Move(string from, string to)
		{
			if (Directory.Exists(from)) Directory.Move(from, to);
			else File.Move(from, to);
		}

		static void Copy(string from, string to)
		{
			if (Directory.Exists(from)) SaveUtils.CopyDirectory(from, to, true);
			else File.Copy(from, to);
		}

		static void Delete(string path)
		{
			if (Directory.Exists(path)) Directory.Delete(path, true);
			else if (File.Exists(path)) File.Delete(path);
		}

		static void TryDelete(string path)
		{
			try
			{
				Delete(path);
			}
			catch (Exception)
			{
				// Will be tried again when the game starts
			}
		}

		// Files can be in use for a moment, for example by a virus scanner
		static void Retry(Action action)
		{
			for (int attempt = 1;; attempt++)
			{
				try
				{
					action();
					return;
				}
				catch (Exception e) when (attempt < maxRetries && e is IOException or UnauthorizedAccessException)
				{
					Thread.Sleep(RetryDelayMs);
				}
			}
		}
	}
}
