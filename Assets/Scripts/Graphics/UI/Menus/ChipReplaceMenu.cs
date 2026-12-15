using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Game;
using Seb.Vis.UI;
using UnityEngine;

namespace DLS.Graphics
{
	// For choosing which chip to replace another one with. Only the chips that fit (and the folders they're in) are displayed.
	public static class ChipReplaceMenu
	{
		static readonly UIHandle ID_Scrollbar = new("ChipReplace_Scrollbar");
		static readonly UI.ScrollViewDrawElementFunc drawRow = DrawRow;
		static readonly List<ChipLibraryMenu.Row> rows = new();

		static readonly HashSet<string> fittingChips = new(ChipDescription.NameComparer);
		static readonly HashSet<ChipCollection> foldersWithFittingChips = new(); // either directly, or inside of a subfolder
		static readonly HashSet<ChipCollection> closedFolders = new();

		static SubChipInstance subChip;
		static string selectedChip;
		static string title;
		static string info;

		static Project project => Project.ActiveProject;
		static List<ChipCollection> folders => project.description.ChipCollections;

		public static void OnMenuOpened()
		{
			ChipLibraryMenu.EnsureAllChipsAreInFolders();
			subChip = (SubChipInstance)ContextMenu.interactionContext;
			selectedChip = null;
			UI.GetScrollbarState(ID_Scrollbar).scrollY = 0;

			fittingChips.Clear();
			fittingChips.UnionWith(project.chipLibrary.allChips.Where(chip => ChipReplaceHelper.CanReplace(subChip, chip, project.ViewedChip)).Select(chip => chip.Name));

			closedFolders.Clear();
			foldersWithFittingChips.Clear();
			foreach (ChipCollection folder in folders.Where(folder => folder.Chips.Any(fittingChips.Contains)))
			{
				foldersWithFittingChips.UnionWith(folders.Where(other => CollectionHelper.IsSameOrInside(folders, folder, other)));
			}

			title = $"REPLACE {subChip.Description.Name} WITH";
			info = CreateInfoString();
		}

		public static void DrawMenu()
		{
			ChipLibraryMenu.CreateRows(rows, folder => !closedFolders.Contains(folder), true);
			rows.RemoveAll(row => row.IsFolder ? !foldersWithFittingChips.Contains(row.Folder) : !fittingChips.Contains(row.ChipName));

			MenuHelper.CancelConfirmResult result = SmallLibraryPanel.Draw(ID_Scrollbar, title, info, rows, drawRow, -1, "REPLACE", selectedChip != null);
			if (result == MenuHelper.CancelConfirmResult.None) return;

			UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
			if (result == MenuHelper.CancelConfirmResult.Confirm) project.controller.ReplaceSubChip(subChip, project.chipLibrary.GetChipDescription(selectedChip));
		}

		static void DrawRow(Vector2 topLeft, float width, int index, bool isLayoutPass)
		{
			ChipLibraryMenu.Row row = rows[index];
			bool isSelected = !row.IsFolder && row.ChipName == selectedChip;
			if (!ChipLibraryMenu.DrawRow(row, topLeft, width, isSelected, SmallLibraryPanel.IsScrolling)) return;

			if (!row.IsFolder) selectedChip = row.ChipName;
			else if (!closedFolders.Remove(row.Folder)) closedFolders.Add(row.Folder);
		}

		static string CreateInfoString()
		{
			int numTwoWay = subChip.InputPins.Count(p => p.IsTwoWay);
			int numInputs = subChip.InputPins.Length - numTwoWay;
			int numOutputs = subChip.OutputPins.Length;
			string pins = $"{numInputs} {(numInputs == 1 ? "input" : "inputs")} and {numOutputs} {(numOutputs == 1 ? "output" : "outputs")}";
			if (numTwoWay > 0) pins = $"{numInputs} in, {numOutputs} out and {numTwoWay} I/O";

			return fittingChips.Count == 0 ? $"No others with {pins}" : $"Chips with {pins}";
		}
	}
}