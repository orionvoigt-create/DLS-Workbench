using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DLS.Description;
using DLS.Game;

namespace DLS.SaveSystem
{
	// A shared chip: one file with a chip and every custom chip inside of it (at any depth), each chip after the chips it uses
	public class ShareFile
	{
		public int Format;
		public string ModVersion;
		public string Main;
		public ChipDescription[] Chips;
	}

	public class ShareResult
	{
		public readonly List<string> Added = new();
		public readonly List<string> AlreadyHere = new();
		public readonly List<(string from, string to)> Renamed = new();
		public string Message;
	}

	public class ShareException : Exception
	{
		public ShareException(string message) : base(message) { }
	}

	public static class ChipShare
	{
		public const string Extension = ".dlschip";
		public const string NotAShareFile = "That file isn't a shared chip";
		public const string SharedFolderName = "SHARED";
		const int Format = 1;

		// ---- Sharing ----

		public static ShareFile Create(Project project, string chipName)
		{
			ChipLibrary library = project.chipLibrary;
			List<ChipDescription> chips = new();
			HashSet<string> seen = new(ChipDescription.NameComparer);

			void Visit(string name)
			{
				if (library.IsBuiltinChip(name) || !seen.Add(name) || !library.TryGetChipDescription(name, out ChipDescription chip)) return;
				foreach (SubChipDescription part in chip.SubChips) Visit(part.Name);
				chips.Add(chip);
			}

			Visit(chipName);
			return new ShareFile { Format = Format, ModVersion = Main.ModVersion.ToString(), Main = chips[^1].Name, Chips = chips.ToArray() };
		}

		// Writes the file into the Shared Chips folder, and returns its path
		public static string Write(Project project, string chipName)
		{
			ShareFile file = Create(project, chipName);
			SavePaths.EnsureDirectoryExists(SavePaths.SharedChipsPath);
			string path = Path.Combine(SavePaths.SharedChipsPath, file.Main + Extension);
			Saver.WriteToFile(Serializer.SerializeObject(file), path);
			return path;
		}

		// ---- Reading ----

		public static ShareFile Read(string path)
		{
			ShareFile file;
			try
			{
				file = Serializer.DeserializeOrThrow<ShareFile>(File.ReadAllText(path));
			}
			catch (Exception)
			{
				throw new ShareException(NotAShareFile);
			}

			if (file == null || file.Format < 1 || string.IsNullOrEmpty(file.Main) || file.Chips == null || file.Chips.Length == 0 || file.Chips.Any(c => string.IsNullOrEmpty(c?.Name)) || !file.Chips.Any(c => c.NameMatch(file.Main)))
			{
				throw new ShareException(NotAShareFile);
			}

			if (file.Format > Format || file.Chips.Any(c => !Enum.IsDefined(typeof(ChipType), c.ChipType))) throw new ShareException(NeedsNewerMessage(file));

			foreach (ChipDescription chip in file.Chips)
			{
				chip.SubChips ??= Array.Empty<SubChipDescription>();
				chip.InputPins ??= Array.Empty<PinDescription>();
				chip.OutputPins ??= Array.Empty<PinDescription>();
				chip.Wires ??= Array.Empty<WireDescription>();
			}

			return file;
		}

		// What a shared file holds, for the list of shared chips (null if it can't be read)
		public static ShareFile TryRead(string path)
		{
			try
			{
				return Read(path);
			}
			catch (ShareException)
			{
				return null;
			}
		}

		public static string[] GetSharedFiles()
		{
			if (!Directory.Exists(SavePaths.SharedChipsPath)) return Array.Empty<string>();
			return Directory.GetFiles(SavePaths.SharedChipsPath, "*" + Extension).OrderByDescending(File.GetLastWriteTimeUtc).ToArray();
		}

		// ---- Adding ----

		public static ShareResult AddFile(Project project, string path)
		{
			try
			{
				return Add(project, Read(path));
			}
			catch (ShareException e)
			{
				return new ShareResult { Message = e.Message };
			}
		}

		// The project's own chips are never changed: a chip with the same name and other contents is added under a new name
		public static ShareResult Add(Project project, ShareFile file)
		{
			ShareResult result = new();
			ChipLibrary library = project.chipLibrary;

			// Every part has to be one of the chips in the file, or a built-in part of this game
			HashSet<string> inFile = new(file.Chips.Select(c => c.Name), ChipDescription.NameComparer);
			foreach (ChipDescription chip in file.Chips)
			{
				foreach (SubChipDescription part in chip.SubChips)
				{
					if (inFile.Contains(part.Name) || library.IsBuiltinChip(part.Name)) continue;
					result.Message = IsNewer(file.ModVersion) ? NeedsNewerMessage(file) : $"{file.Main} uses {part.Name}, which isn't in the file";
					return result;
				}
			}

			Dictionary<string, string> newNames = new(ChipDescription.NameComparer);
			List<ChipDescription> toSave = new();

			foreach (ChipDescription incoming in file.Chips)
			{
				ChipDescription chip = Saver.CloneChipDescription(incoming);
				for (int i = 0; i < chip.SubChips.Length; i++)
				{
					if (newNames.TryGetValue(chip.SubChips[i].Name, out string newName)) chip.SubChips[i].Name = newName;
				}

				string name = chip.Name;
				string sameChip = FindSameChip(library, chip);
				if (sameChip != null)
				{
					result.AlreadyHere.Add(sameChip);
					newNames[name] = sameChip;
					continue;
				}

				if (IsTaken(library, toSave, name))
				{
					string free = null;
					for (int n = 1; free == null; n++)
					{
						string candidate = n == 1 ? $"{name} (shared)" : $"{name} (shared {n})";
						if (!IsTaken(library, toSave, candidate)) free = candidate;
					}

					chip.Name = free;
					newNames[name] = free;
					result.Renamed.Add((name, free));
				}

				toSave.Add(chip);
				result.Added.Add(chip.Name);
			}

			if (toSave.Count > 0)
			{
				foreach (ChipDescription chip in toSave)
				{
					Saver.SaveChip(chip, project.description.ProjectName);
					library.NotifyChipSaved(chip);
				}

				project.description.ChipCollections ??= new List<ChipCollection>();
				ChipCollection folder = project.description.ChipCollections.FirstOrDefault(c => c.Parent == null && c.Name == SharedFolderName);
				if (folder == null) project.description.ChipCollections.Add(folder = new ChipCollection(SharedFolderName));
				foreach (ChipDescription chip in toSave) folder.Chips.Add(chip.Name);
				project.UpdateAndSaveProjectDescription();
				SelfTest.RetestAll(library);
			}

			string mainName = newNames.TryGetValue(file.Main, out string mainNew) ? mainNew : file.Main;
			result.Message = CreateMessage(result, mainName, file.Chips.Length);
			return result;
		}

		// The chip in the project that has the same contents as the given one (under its own name, or under a "(shared)" name from an earlier time), or null
		static string FindSameChip(ChipLibrary library, ChipDescription chip)
		{
			for (int n = 0; n < 100; n++)
			{
				string name = n == 0 ? chip.Name : n == 1 ? $"{chip.Name} (shared)" : $"{chip.Name} (shared {n})";
				if (library.IsBuiltinChip(name)) continue;
				if (!library.TryGetChipDescription(name, out ChipDescription own)) return null;
				if (SameContents(own, chip)) return own.Name;
			}

			return null;
		}

		static bool SameContents(ChipDescription own, ChipDescription incoming)
		{
			ChipDescription copy = Saver.CloneChipDescription(incoming);
			copy.Name = own.Name;
			copy.ModVersion = own.ModVersion;
			copy.DLSVersion = own.DLSVersion;
			return Serializer.SerializeChipDescription(copy) == Serializer.SerializeChipDescription(own);
		}

		static bool IsTaken(ChipLibrary library, List<ChipDescription> toSave, string name) => library.HasChip(name) || library.IsBuiltinChip(name) || toSave.Any(c => c.NameMatch(name));

		static string CreateMessage(ShareResult result, string mainName, int chipCount)
		{
			if (result.Added.Count == 0) return chipCount > 1 ? $"{mainName} is already here, with the {chipCount - 1} {Chips(chipCount - 1)} inside it" : $"{mainName} is already here";

			bool mainAdded = result.Added.Contains(mainName);
			int inside = result.Added.Count - (mainAdded ? 1 : 0);
			string message = mainAdded ? inside > 0 ? $"Added {mainName} and {inside} {Chips(inside)} inside it" : $"Added {mainName}" : $"Added {inside} {Chips(inside)} inside {mainName}";

			List<string> notes = new();
			if (result.AlreadyHere.Count > 0) notes.Add(result.AlreadyHere.Count == 1 ? "1 was already here" : $"{result.AlreadyHere.Count} were already here");
			if (result.Renamed.Count == 1) notes.Add($"1 added as {result.Renamed[0].to}");
			else if (result.Renamed.Count > 1) notes.Add($"{result.Renamed.Count} added with (shared) names");
			return notes.Count == 0 ? message : $"{message} ({string.Join(", ", notes)})";
		}

		static string Chips(int count) => count == 1 ? "chip" : "chips";

		static bool IsNewer(string version) => Main.Version.TryParse(version ?? string.Empty, out Main.Version v) && v.ToInt() > Main.ModVersion.ToInt();

		static string NeedsNewerMessage(ShareFile file) => string.IsNullOrEmpty(file.ModVersion) ? "This chip needs a newer version of DLS Workbench" : $"This chip needs DLS Workbench {file.ModVersion} or newer";
	}
}
