using System;
using System.Collections.Generic;
using DLS.Description;

namespace DLS.Game
{
	// Works out which chips and folders are listed in the parts panel
	public static class PartsPanelItems
	{
		public readonly struct Row
		{
			public readonly string Name;
			public readonly bool IsFolder;
			public readonly int Depth; // how many folders it's inside of (in the list)
			public readonly bool IsOpen; // (folders only)
			public readonly ChipCollection Folder; // the folder itself, or the one that a chip is listed in (null for chips that are starred by themselves, or found by searching)

			public Row(string name, bool isFolder, int depth, bool isOpen, ChipCollection folder)
			{
				Name = name;
				IsFolder = isFolder;
				Depth = depth;
				IsOpen = isOpen;
				Folder = folder;
			}
		}

		// The starred items of the bar that's being shown, or all folders of the library. Folders show their contents if they're open.
		// While searching, all chips whose name contains the search text are listed instead (each one only once).
		public static List<Row> GetRows(ProjectDescription project, bool showAll, string search, ICollection<string> openFolders)
		{
			List<Row> rows = new();
			List<ChipCollection> folders = project.ChipCollections ?? new List<ChipCollection>();
			search = search?.Trim();

			if (!string.IsNullOrEmpty(search))
			{
				HashSet<string> found = new(StringComparer.OrdinalIgnoreCase);
				foreach (ChipCollection folder in folders)
				{
					foreach (string chip in folder.Chips)
					{
						if (chip.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 && found.Add(chip)) rows.Add(new Row(chip, false, 0, false, null));
					}
				}

				return rows;
			}

			if (showAll)
			{
				foreach (ChipCollection folder in CollectionHelper.GetChildren(folders, null)) AddFolder(folder, 0);
				return rows;
			}

			foreach (StarredItem item in project.StarredList ?? new List<StarredItem>())
			{
				if (!item.IsCollection)
				{
					rows.Add(new Row(item.Name, false, 0, false, null));
					continue;
				}

				ChipCollection folder = folders.Find(f => ChipDescription.NameMatch(f.Name, item.Name));
				if (folder != null) AddFolder(folder, 0);
			}

			return rows;

			void AddFolder(ChipCollection folder, int depth)
			{
				bool isOpen = openFolders.Contains(folder.Name);
				rows.Add(new Row(folder.Name, true, depth, isOpen, folder));
				if (!isOpen) return;

				foreach (ChipCollection nested in CollectionHelper.GetChildren(folders, folder)) AddFolder(nested, depth + 1);
				foreach (string chip in folder.Chips) rows.Add(new Row(chip, false, depth + 1, false, folder));
			}
		}
	}
}
