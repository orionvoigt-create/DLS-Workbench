using System.Collections.Generic;
using DLS.Description;
using DLS.Game;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// Small version of the library, for choosing which folder to save a chip in
	public static class ChipSaveInMenu
	{
		static readonly UIHandle ID_Scrollbar = new("ChipSaveIn_Scrollbar");
		static readonly UI.ScrollViewDrawElementFunc drawRow = DrawRow;
		static readonly List<ChipLibraryMenu.Row> rows = new();

		static ChipCollection selectedFolder;
		static string title;
		static bool scrollToSelection;
		static bool isScrolling;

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
			MenuHelper.DrawBackgroundOverlay();

			Vector2 size = new(38, 43);
			Bounds2D panel = Bounds2D.CreateFromCentreAndSize(UI.Centre + Vector2.up, size);
			MenuHelper.DrawReservedMenuPanel(UI.ReservePanel(), panel, false);
			Bounds2D content = Bounds2D.Shrink(panel, 1);

			// Title
			MenuHelper.DrawCentredTextWithBackground(title, content.TopLeft, new Vector2(content.Width, ButtonHeight), Anchor.TopLeft, ColHelper.MakeCol("#3CD168"), ColHelper.MakeCol("#1D1D1D"), true);

			// Folders
			float spacing = ButtonHeight + DefaultButtonSpacing * 2;
			Bounds2D listBounds = new(content.Min + Vector2.up * spacing, content.Max + Vector2.down * spacing);
			ChipLibraryMenu.CreateRows(rows, folder => folder.IsToggledOpen, true);

			ScrollBarState scrollState = UI.GetScrollbarState(ID_Scrollbar);
			isScrolling = scrollState.isDragging;

			if (scrollToSelection)
			{
				scrollToSelection = false;
				ChipLibraryMenu.ScrollToRow(scrollState, rows.FindIndex(r => r.Folder == selectedFolder), listBounds.Height);
			}

			UI.DrawScrollView(ID_Scrollbar, listBounds.TopLeft, listBounds.Size, UILayoutHelper.DefaultSpacing, Anchor.TopLeft, ActiveUITheme.ScrollTheme, drawRow, rows.Count);

			// Buttons
			Vector2 buttonsTopLeft = content.BottomLeft + Vector2.up * ButtonHeight;
			int buttonIndex = MenuHelper.DrawButtonPair("BACK", "SAVE", buttonsTopLeft, content.Width, false, true, selectedFolder != null);

			if (buttonIndex == 0 || KeyboardShortcuts.CancelShortcutTriggered)
			{
				UIDrawer.SetActiveMenu(UIDrawer.MenuType.ChipSave);
			}
			else if (buttonIndex == 1 || (KeyboardShortcuts.ConfirmShortcutTriggered && selectedFolder != null))
			{
				ChipSaveMenu.SaveInFolder(selectedFolder);
			}
		}

		static void DrawRow(Vector2 topLeft, float width, int index, bool isLayoutPass)
		{
			ChipLibraryMenu.Row row = rows[index];
			bool isFolder = row.ChipIndex == -1;
			bool isSelected = isFolder && row.Folder == selectedFolder;
			if (!ChipLibraryMenu.DrawRow(row, topLeft, width, isSelected, isScrolling)) return;

			// Clicking a chip selects the folder that it's in. Clicking a folder also opens it (or closes it again if already selected)
			if (isFolder) row.Folder.IsToggledOpen = !isSelected || !row.Folder.IsToggledOpen;
			selectedFolder = row.Folder;
		}

		public static void Reset()
		{
			selectedFolder = null;
		}
	}
}
