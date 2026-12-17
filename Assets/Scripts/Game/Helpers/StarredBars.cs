using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using UnityEngine;

namespace DLS.Game
{
	// The player can have several bars with starred chips and folders. One of them is shown at the bottom of the screen.
	// The items on that one are always in ProjectDescription.StarredList, and those on the others are stored separately.
	public static class StarredBars
	{
		const string DefaultName = "Main";

		public static int Count(in ProjectDescription project) => project.StarredBars?.Count ?? 1;

		public static string GetName(in ProjectDescription project, int index) => project.StarredBars == null ? DefaultName : project.StarredBars[index].Name;

		public static string GetActiveName(in ProjectDescription project) => GetName(project, project.ActiveStarredBar);

		public static int Find(in ProjectDescription project, string name)
		{
			for (int i = 0; i < Count(project); i++)
			{
				if (ChipDescription.NameMatch(GetName(project, i), name)) return i;
			}

			return -1;
		}

		public static void Show(ref ProjectDescription project, int index)
		{
			if (index == project.ActiveStarredBar) return;

			project.StarredBars[project.ActiveStarredBar].Items = project.StarredList;
			project.StarredList = project.StarredBars[index].Items;
			project.StarredBars[index].Items = null;
			project.ActiveStarredBar = index;
		}

		// Create an empty bar, and show it
		public static void Add(ref ProjectDescription project, string name)
		{
			EnsureListExists(ref project);
			project.StarredBars.Add(new StarredBar(name, new List<StarredItem>()));
			Show(ref project, project.StarredBars.Count - 1);
		}

		public static void RenameActive(ref ProjectDescription project, string name)
		{
			EnsureListExists(ref project);
			project.StarredBars[project.ActiveStarredBar].Name = name;
		}

		// Delete the bar that's being shown (unless it's the only one)
		public static void DeleteActive(ref ProjectDescription project)
		{
			if (Count(project) == 1) return;

			int index = project.ActiveStarredBar;
			Show(ref project, index == 0 ? 1 : index - 1);
			project.StarredBars.RemoveAt(index);
			if (index == 0) project.ActiveStarredBar = 0;
		}

		// Items of all bars
		public static IEnumerable<List<StarredItem>> GetAllLists(ProjectDescription project)
		{
			yield return project.StarredList;
			if (project.StarredBars == null) yield break;

			foreach (StarredBar bar in project.StarredBars)
			{
				if (bar.Items != null) yield return bar.Items;
			}
		}

		// Make sure that everything fits together (in case the file was edited by hand, for example), and prepare the items for being displayed
		public static void PrepareAfterLoading(ref ProjectDescription project)
		{
			if (project.StarredBars is { Count: 0 }) project.StarredBars = null;
			project.ActiveStarredBar = Mathf.Clamp(project.ActiveStarredBar, 0, Count(project) - 1);

			for (int i = 0; i < Count(project) && project.StarredBars != null; i++)
			{
				StarredBar bar = project.StarredBars[i];
				bar.Items = i == project.ActiveStarredBar ? null : bar.Items ?? new List<StarredItem>();
			}

			foreach (List<StarredItem> items in GetAllLists(project))
			{
				for (int i = 0; i < items.Count; i++)
				{
					StarredItem item = items[i];
					item.CacheDisplayStrings();
					items[i] = item;
				}
			}
		}

		static void EnsureListExists(ref ProjectDescription project) => project.StarredBars ??= new List<StarredBar> { new(DefaultName, null) };
	}
}
