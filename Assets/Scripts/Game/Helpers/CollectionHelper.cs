using System.Collections.Generic;
using DLS.Description;

namespace DLS.Game
{
	// Chip collections can be nested inside one another, like folders.
	// They're stored in a single flat list (as they were before nesting existed), where each collection holds the name of its parent.
	// The order of collections that share a parent is simply their order in the list.
	public static class CollectionHelper
	{
		public static ChipCollection Find(List<ChipCollection> collections, string name)
		{
			if (string.IsNullOrEmpty(name)) return null;

			foreach (ChipCollection collection in collections)
			{
				if (ChipDescription.NameMatch(collection.Name, name)) return collection;
			}

			return null;
		}

		// Find the collection that the given chip is in (null if there is none)
		public static ChipCollection FindCollectionWithChip(List<ChipCollection> collections, string chipName)
		{
			foreach (ChipCollection collection in collections)
			{
				if (collection.Chips.Exists(name => ChipDescription.NameMatch(name, chipName))) return collection;
			}

			return null;
		}

		// Toggle open all collections that this one is nested inside, so that it can be seen
		public static void Reveal(List<ChipCollection> collections, ChipCollection collection)
		{
			while ((collection = GetParent(collections, collection)) != null)
			{
				collection.IsToggledOpen = true;
			}
		}

		// Returns null if collection is at the top level
		public static ChipCollection GetParent(List<ChipCollection> collections, ChipCollection collection) => Find(collections, collection.Parent);

		// Get all collections directly inside the given parent (or all top-level collections if parent is null)
		public static List<ChipCollection> GetChildren(List<ChipCollection> collections, ChipCollection parent)
		{
			List<ChipCollection> children = new();

			foreach (ChipCollection collection in collections)
			{
				if (GetParent(collections, collection) == parent) children.Add(collection);
			}

			return children;
		}

		// Is the collection nested (at any depth) inside the other collection? Also true if they're the same collection.
		public static bool IsSameOrInside(List<ChipCollection> collections, ChipCollection collection, ChipCollection other)
		{
			while (collection != null)
			{
				if (collection == other) return true;
				collection = GetParent(collections, collection);
			}

			return false;
		}

		// Names of all collections leading to this one, for example: "MEMORY > RAM > 8 BIT"
		public static string GetPath(List<ChipCollection> collections, ChipCollection collection)
		{
			string path = collection.Name;
			while ((collection = GetParent(collections, collection)) != null)
			{
				path = collection.Name + " > " + path;
			}

			return path;
		}

		public static bool CanMoveAmongSiblings(List<ChipCollection> collections, ChipCollection collection, int direction) => FindSiblingIndex(collections, collection, direction) != -1;

		// Swap places with the previous (direction = -1) or next (direction = 1) collection that has the same parent
		public static void MoveAmongSiblings(List<ChipCollection> collections, ChipCollection collection, int direction)
		{
			int index = collections.IndexOf(collection);
			int siblingIndex = FindSiblingIndex(collections, collection, direction);
			if (siblingIndex == -1) return;

			(collections[index], collections[siblingIndex]) = (collections[siblingIndex], collections[index]);
		}

		static int FindSiblingIndex(List<ChipCollection> collections, ChipCollection collection, int direction)
		{
			ChipCollection parent = GetParent(collections, collection);

			for (int i = collections.IndexOf(collection) + direction; i >= 0 && i < collections.Count; i += direction)
			{
				if (GetParent(collections, collections[i]) == parent) return i;
			}

			return -1;
		}

		// Make sure that every collection can be reached from the top level (in case save file was edited by hand, for example)
		public static void RepairHierarchy(List<ChipCollection> collections)
		{
			foreach (ChipCollection collection in collections)
			{
				ChipCollection ancestor = GetParent(collections, collection);

				// Parent doesn't exist
				if (ancestor == null) collection.Parent = null;

				// Collection is inside of itself (limit number of steps, since might also run into a loop that this collection is not a part of)
				for (int i = 0; i < collections.Count && ancestor != null; i++)
				{
					if (ancestor == collection)
					{
						collection.Parent = null;
						break;
					}

					ancestor = GetParent(collections, ancestor);
				}
			}
		}
	}
}
