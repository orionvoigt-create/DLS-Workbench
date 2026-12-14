using System.Collections.Generic;
using DLS.Description;
using DLS.Game;
using Seb.Vis.UI;
using UnityEngine;

namespace DLS.Graphics
{
	// For choosing which folder to save a chip in
	public static class ChipSaveInMenu
	{
		static readonly UIHandle ID_Scrollbar = new("ChipSaveIn_Scrollbar");
		static readonly UI.ScrollViewDrawElementFunc drawRow = DrawRow;
		static readonly List<ChipLibraryMenu.Row> rows = new();

		static ChipCollection selectedFolder;
		static string title;
		static bool scrollToSelection;

		static List<ChipCollection> folders => Project.ActiveProject.description.ChipCollections;

		public static void OnMenuOpened()
		{
			ChipLibraryMenu.EnsureAllChipsAreInFolders();
			title = $"SAVE {ChipSaveMenu.ActiveCustomizeDescription.Name} IN";

			// Start at the folder that the chip is already in, or otherwise at the folder that was used last time
			ChipDescription lastSaved = Project.ActiveProject.ViewedChip.LastSavedDescription;
			if (lastSaved != null) selectedFolder = CollectionHelper.FindCollectionWithChip(folders, lastSaved.Name);
			if (!folders.Contains(selectedFolder)) selectedFolder = null;

			if (selectedFolder != null)
			{
				CollectionHelper.Reveal(folders, selectedFolder);
				scrollToSelection = true;
			}
		}

		public static void DrawMenu()
		{
			ChipLibraryMenu.CreateRows(rows, folder => folder.IsToggledOpen, true);

			int scrollToRow = scrollToSelection ? rows.FindIndex(r => r.Folder == selectedFolder) : -1;
			scrollToSelection = false;

			MenuHelper.CancelConfirmResult result = SmallLibraryPanel.Draw(ID_Scrollbar, title, null, rows, drawRow, scrollToRow, "SAVE", selectedFolder != null);
			if (result == MenuHelper.CancelConfirmResult.Cancel) UIDrawer.SetActiveMenu(UIDrawer.MenuType.ChipSave);
			else if (result == MenuHelper.CancelConfirmResult.Confirm) ChipSaveMenu.SaveInFolder(selectedFolder);
		}

		static void DrawRow(Vector2 topLeft, float width, int index, bool isLayoutPass)
		{
			ChipLibraryMenu.Row row = rows[index];
			bool isSelected = row.IsFolder && row.Folder == selectedFolder;
			if (!ChipLibraryMenu.DrawRow(row, topLeft, width, isSelected, SmallLibraryPanel.IsScrolling)) return;

			// Clicking a chip selects the folder that it's in. Clicking a folder also opens it (or closes it again if already selected)
			if (row.IsFolder) row.Folder.IsToggledOpen = !isSelected || !row.Folder.IsToggledOpen;
			selectedFolder = row.Folder;
		}

		public static void Reset()
		{
			selectedFolder = null;
		}
	}
}
