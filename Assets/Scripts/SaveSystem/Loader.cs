using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DLS.Description;
using DLS.Game;

namespace DLS.SaveSystem
{
	public static class Loader
	{
		public static AppSettings LoadAppSettings()
		{
			if (File.Exists(SavePaths.AppSettingsPath))
			{
				string settingsString = File.ReadAllText(SavePaths.AppSettingsPath);
				return Serializer.DeserializeAppSettings(settingsString);
			}

			return AppSettings.Default();
		}

		public static Project LoadProject(string projectName)
		{
			ProjectDescription projectDescription = LoadProjectDescription(projectName);
			ChipLibrary chipLibrary = LoadChipLibrary(projectDescription);
			return new Project(projectDescription, chipLibrary);
		}

		public static bool ProjectExists(string projectName)
		{
			string path = SavePaths.GetProjectDescriptionPath(projectName);
			return File.Exists(path);
		}

		public static ProjectDescription LoadProjectDescription(string projectName)
		{
			string path = SavePaths.GetProjectDescriptionPath(projectName);
			if (!File.Exists(path)) throw new Exception("No project description found at " + path);

			ProjectDescription desc = Serializer.DeserializeProjectDescription(File.ReadAllText(path));
			desc.ProjectName = projectName; // Enforce name = directory name (in case player modifies manually -- operations like deleting projects rely on this)

			for (int i = 0; i < desc.StarredList.Count; i++)
			{
				StarredItem starred = desc.StarredList[i];
				starred.CacheDisplayStrings();
				desc.StarredList[i] = starred;
			}

			string pinName = BuiltinChipCreator.GetPinName(desc.AllCustomChipNames);
			BuiltinCollectionCreator.MergePins(desc, pinName);
			BuiltinCollectionCreator.AddMissingParts(desc.ChipCollections, pinName);

			foreach (ChipCollection collection in desc.ChipCollections)
			{
				collection.UpdateDisplayStrings();
			}

			CollectionHelper.RepairHierarchy(desc.ChipCollections);

			return desc;
		}

		// Get list of saved project descriptions (ordered by last save time)
		public static ProjectDescription[] LoadAllProjectDescriptions()
		{
			List<ProjectDescription> projectDescriptions = new();

			foreach (string dir in Directory.EnumerateDirectories(SavePaths.ProjectsPath))
			{
				try
				{
					string projectName = Path.GetFileName(dir);
					projectDescriptions.Add(LoadProjectDescription(projectName));
				}
				catch (Exception)
				{
					// Ignore invalid project directory
				}
			}

			projectDescriptions.Sort((a, b) => b.LastSaveTime.CompareTo(a.LastSaveTime));
			return projectDescriptions.ToArray();
		}

		// Returns null if file is missing or damaged
		public static ChipDescription TryReadChip(string path)
		{
			if (!File.Exists(path)) return null;
			ChipDescription chip = Serializer.DeserializeChipDescription(File.ReadAllText(path));
			if (string.IsNullOrEmpty(chip?.Name)) return null;

			chip.SubChips ??= Array.Empty<SubChipDescription>();
			chip.InputPins ??= Array.Empty<PinDescription>();
			chip.OutputPins ??= Array.Empty<PinDescription>();
			chip.Wires ??= Array.Empty<WireDescription>();
			return chip;
		}

		static ChipDescription LoadNewestOlderSave(string chipName, string projectName)
		{
			foreach (OlderSaves.Entry entry in OlderSaves.GetAll(chipName, projectName))
			{
				ChipDescription chip = OlderSaves.Load(entry, chipName);
				if (chip != null) return chip;
			}

			throw new Exception("File is missing or damaged, and there are no older saves: " + chipName);
		}

		static ChipLibrary LoadChipLibrary(ProjectDescription projectDescription)
		{
			string chipDirectoryPath = SavePaths.GetChipsPath(projectDescription.ProjectName);
			ChipDescription[] loadedChips = new ChipDescription[projectDescription.AllCustomChipNames.Length];

			if (!Directory.Exists(chipDirectoryPath) && loadedChips.Length > 0) throw new DirectoryNotFoundException(chipDirectoryPath);

			ChipDescription[] builtinChips = BuiltinChipCreator.CreateAllBuiltinChipDescriptions(projectDescription.AllCustomChipNames);
			HashSet<string> customChipNameHashset = new(ChipDescription.NameComparer);

			for (int i = 0; i < loadedChips.Length; i++)
			{
				string chipPath = Path.Combine(chipDirectoryPath, projectDescription.AllCustomChipNames[i] + ".json");
				ChipDescription chipDesc = TryReadChip(chipPath) ?? LoadNewestOlderSave(projectDescription.AllCustomChipNames[i], projectDescription.ProjectName);
				loadedChips[i] = chipDesc;
				customChipNameHashset.Add(chipDesc.Name);
			}


			// If built-in chip name conflicts with a custom chip, the built-in chip must have been added in a newer version.
			// In that case, simply exclude the built-in chip. TODO: warn player that they should rename their chip if they want access to new builtin version
			builtinChips = builtinChips.Where(b => !customChipNameHashset.Contains(b.Name)).ToArray();

			UpgradeHelper.ApplyVersionChanges(loadedChips, builtinChips);
			BuiltinLabelHelper.ApplyLabels(projectDescription.BuiltinChipLabels, builtinChips);
			return new ChipLibrary(loadedChips, builtinChips);
		}
	}
}