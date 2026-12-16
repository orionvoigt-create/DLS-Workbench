using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using DLS.Description;
using UnityEngine;

namespace DLS.SaveSystem
{
	// Whenever a chip is saved, the version that's about to be replaced is kept, so that the player can go back to it
	public static class OlderSaves
	{
		public const int MaxPerChip = 20;
		const string TimeFormat = "yyyy-MM-dd HH-mm-ss-fff";

		public readonly struct Entry
		{
			public readonly string Path;
			public readonly DateTime Time; // when this version was saved

			public Entry(string path, DateTime time)
			{
				Path = path;
				Time = time;
			}
		}

		// Newest first
		public static Entry[] GetAll(string chipName, string projectName)
		{
			string directory = SavePaths.GetOlderSavesPath(projectName, chipName);
			if (!Directory.Exists(directory)) return Array.Empty<Entry>();

			List<Entry> entries = new();
			foreach (string path in Directory.GetFiles(directory, "*.json"))
			{
				string name = Path.GetFileNameWithoutExtension(path);
				if (name.Length < TimeFormat.Length) continue;
				if (!DateTime.TryParseExact(name.Substring(0, TimeFormat.Length), TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime time)) continue;
				entries.Add(new Entry(path, time));
			}

			return entries.OrderByDescending(e => e.Time).ThenByDescending(e => e.Path, StringComparer.Ordinal).ToArray();
		}

		public static bool Any(string chipName, string projectName) => Directory.Exists(SavePaths.GetOlderSavesPath(projectName, chipName));

		// Returns null if the file is damaged
		public static ChipDescription Load(Entry entry, string chipName)
		{
			ChipDescription chip = Loader.TryReadChip(entry.Path);
			if (chip != null) chip.Name = chipName; // (may have been renamed since)
			return chip;
		}

		// Must be called before the chip's file is overwritten
		public static void KeepCurrentVersion(string chipFilePath, string newContents, string chipName, string projectName)
		{
			try
			{
				if (!File.Exists(chipFilePath)) return;
				string contents = File.ReadAllText(chipFilePath);
				if (contents == newContents || !contents.TrimStart().StartsWith("{")) return; // (don't keep identical versions, or damaged files)

				string fileName = File.GetLastWriteTime(chipFilePath).ToString(TimeFormat, CultureInfo.InvariantCulture) + ".json";
				string path = Path.Combine(SavePaths.GetOlderSavesPath(projectName, chipName), fileName);
				SavePaths.EnsureDirectoryExists(Path.GetDirectoryName(path));
				File.Copy(chipFilePath, SaveUtils.EnsureUniqueFileName(path));

				foreach (Entry entry in GetAll(chipName, projectName).Skip(MaxPerChip)) File.Delete(entry.Path);
			}
			catch (Exception e)
			{
				// Being unable to keep the old version shouldn't prevent the player from saving the new one
				Debug.Log("Failed to keep older save of chip: " + e.Message);
			}
		}

		public static void NotifyChipRenamed(string nameOld, string nameNew, string projectName)
		{
			try
			{
				if (ChipDescription.NameMatch(nameOld, nameNew)) return;
				string directoryOld = SavePaths.GetOlderSavesPath(projectName, nameOld);
				if (!Directory.Exists(directoryOld)) return;

				string directoryNew = SavePaths.GetOlderSavesPath(projectName, nameNew);
				SavePaths.EnsureDirectoryExists(directoryNew);

				foreach (string path in Directory.GetFiles(directoryOld))
				{
					File.Move(path, SaveUtils.EnsureUniqueFileName(Path.Combine(directoryNew, Path.GetFileName(path))));
				}

				Directory.Delete(directoryOld);
			}
			catch (Exception e)
			{
				Debug.Log("Failed to rename older saves of chip: " + e.Message);
			}
		}
	}
}