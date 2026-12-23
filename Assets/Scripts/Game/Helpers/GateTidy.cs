using System.Collections.Generic;
using System.IO;
using System.Linq;
using DLS.Description;
using DLS.Graphics;
using DLS.SaveSystem;

namespace DLS.Game
{
	// Since there's a bar with the seven simple gates, they're only kept in the Gates folder (and a bar called Gates):
	// done once for each project, when it's first opened with 1.13.0 or newer, after a backup of the project
	public static class GateTidy
	{
		public const string GatesName = "Gates";

		// Called when a project is opened. isNew: just created (nothing to back up, and nothing to tell)
		public static void TidyOnOpen(Project project, bool isNew)
		{
			if (project.description.GatesTidied) return;

			string[] gates = GateFinder.Find(project).Where(g => g != null).ToArray();
			bool changes = WouldChange(project.description, gates);
			string backup = null;
			if (changes && !isNew)
			{
				try { backup = SaveBackup.BackUpProject(project.description.ProjectName, "Backup before the gates tidy"); }
				catch (System.Exception e)
				{
					// (nothing is moved without a copy from before: it's tried again the next time the project is opened)
					UnityEngine.Debug.Log("Gates tidy skipped, no backup: " + e.Message);
					Toast.Show("The gates weren't moved to the Gates folder this time: a copy of the project from before couldn't be made. It will be tried again next time the project is opened.");
					return;
				}
			}

			if (changes) Tidy(project.description, gates);
			project.description.GatesTidied = true;
			Saver.SaveProjectDescription(project.description);

			if (backup != null) Toast.Show($"The seven gates are now only in the Gates folder and the gates bar at the bottom. A copy of the project from before is in \"{Path.GetFileName(backup)}\", next to the Projects folder.");
		}

		public static bool WouldChange(ProjectDescription desc, string[] gates)
		{
			ProjectDescription copy = desc; // (struct: only the lists are shared, so check on copies of them)
			copy.ChipCollections = desc.ChipCollections.Select(c => Copy(c)).ToList();
			copy.StarredList = desc.StarredList?.ToList();
			copy.StarredBars = desc.StarredBars?.Select(b => new StarredBar(b.Name, b.Items?.ToList())).ToList();
			return Tidy(copy, gates) > 0;
		}

		// Removes the gates from every folder that isn't Gates (or inside it) and from every bar not called Gates, and puts any of them that
		// are then in no folder into Gates (made if there isn't one). Returns how many places were changed.
		public static int Tidy(ProjectDescription desc, string[] gates)
		{
			int changes = 0;
			bool IsGate(string name) => gates.Any(g => ChipDescription.NameMatch(g, name));

			// ---- Folders ----
			List<ChipCollection> folders = desc.ChipCollections;
			ChipCollection gatesFolder = CollectionHelper.Find(folders, GatesName);
			int firstWithGate = -1;
			for (int i = 0; i < folders.Count; i++)
			{
				ChipCollection folder = folders[i];
				if (gatesFolder != null && CollectionHelper.IsSameOrInside(folders, folder, gatesFolder)) continue;
				int removed = folder.Chips.RemoveAll(IsGate);
				if (removed == 0) continue;
				changes++;
				if (firstWithGate == -1) firstWithGate = i;
			}

			foreach (string gate in gates)
			{
				bool inGates = gatesFolder != null && folders.Any(f => CollectionHelper.IsSameOrInside(folders, f, gatesFolder) && f.Chips.Any(c => ChipDescription.NameMatch(c, gate)));
				if (inGates) continue;
				if (gatesFolder == null)
				{
					gatesFolder = new ChipCollection(GatesName);
					folders.Insert(firstWithGate == -1 ? folders.Count : firstWithGate, gatesFolder);
				}

				gatesFolder.Chips.Add(gate);
				changes++;
			}

			// ---- Bars ----
			int barCount = StarredBars.Count(desc);
			for (int i = 0; i < barCount; i++)
			{
				if (string.Equals(StarredBars.GetName(desc, i), GatesName, System.StringComparison.OrdinalIgnoreCase)) continue;
				List<StarredItem> items = desc.StarredBars == null || i == desc.ActiveStarredBar ? desc.StarredList : desc.StarredBars[i].Items;
				if (items != null && items.RemoveAll(item => !item.IsCollection && IsGate(item.Name)) > 0) changes++;
			}

			return changes;
		}

		static ChipCollection Copy(ChipCollection c)
		{
			ChipCollection copy = new(c.Name, c.Chips.ToArray()) { Parent = c.Parent, IsToggledOpen = c.IsToggledOpen };
			return copy;
		}
	}
}
