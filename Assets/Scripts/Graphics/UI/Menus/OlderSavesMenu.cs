using System;
using DLS.Description;
using DLS.Game;
using DLS.SaveSystem;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// List of the versions of a chip that were replaced by saving it again
	public static class OlderSavesMenu
	{
		const float RowHeight = 2;
		static readonly Vector2 listSize = new(24, 22);
		const float infoWidth = 28.5f;
		const float totalWidth = 24 + DefaultButtonSpacing + infoWidth;
		static readonly UIHandle ID_Scrollbar = new("OlderSaves_Scrollbar");
		static readonly UI.ScrollViewDrawElementFunc drawRow = DrawRow;

		public const string CompareText = "COMPARE";
		static string chipName;
		static OlderSaves.Entry[] entries;
		static string[] entryNames;
		static int selectedIndex;
		static ChipDescription selectedChip;
		static string selectedInfo;

		public static void Open(string chip)
		{
			chipName = chip;
			entries = OlderSaves.GetAll(chipName, Project.ActiveProject.description.ProjectName);
			entryNames = new string[entries.Length];
			for (int i = 0; i < entries.Length; i++) entryNames[i] = RecoveryMenu.DescribeTime(entries[i].Time);

			UI.GetScrollbarState(ID_Scrollbar).scrollY = 0;
			Select(0);
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.OlderSaves);
		}

		public static void DrawMenu()
		{
			MenuHelper.DrawBackgroundOverlay();
			Draw.ID panelID = UI.ReservePanel();

			using (UI.BeginBoundsScope(true))
			{
				Vector2 topLeft = UI.Centre + new Vector2(-totalWidth / 2, listSize.y / 2);
				UI.DrawText("Older saves of " + chipName, ActiveUITheme.FontBold, ActiveUITheme.FontSizeRegular, topLeft + Vector2.up * 1.5f, Anchor.TextCentreLeft, new Color(0.46f, 1, 0.54f));
				HelpButton.Draw(topLeft + new Vector2(totalWidth, 2.5f), "compare", 2);
				UI.DrawScrollView(ID_Scrollbar, topLeft, listSize, 0, Anchor.TopLeft, ActiveUITheme.ScrollTheme, drawRow, entries.Length);

				Vector2 infoTopLeft = topLeft + Vector2.right * (listSize.x + DefaultButtonSpacing);
				Bounds2D infoBounds = new(infoTopLeft + Vector2.down * listSize.y, infoTopLeft + Vector2.right * infoWidth);
				UI.DrawPanel(infoBounds, new Color(0.12f, 0.12f, 0.12f));
				UI.DrawText(selectedInfo, ActiveUITheme.FontRegular, ActiveUITheme.FontSizeRegular, infoTopLeft + new Vector2(1, -1), Anchor.TopLeft, Color.white);

				Vector2 buttonsTopLeft = topLeft + Vector2.down * (listSize.y + DefaultButtonSpacing);
				int button = MenuHelper.DrawButtonTriplet("BACK", CompareText, "OPEN", buttonsTopLeft, totalWidth, false, true, selectedChip != null, selectedChip != null);
				MenuHelper.DrawReservedMenuPanel(panelID, UI.GetCurrentBoundsScope());

				if (button == 0 || KeyboardShortcuts.CancelShortcutTriggered) ChipLibraryMenu.OpenAtChip(chipName);
				else if (button == 1) CompareOverlay.Start(Project.ActiveProject, selectedChip, chipName, entryNames[selectedIndex]);
				else if (button == 2 || (KeyboardShortcuts.ConfirmShortcutTriggered && selectedChip != null))
				{
					// This replaces what's currently open if the chip already has a tab
					Project project = Project.ActiveProject;
					ChipTab tab = project.FindTab(chipName);
					DevChipInstance[] unsavedChips = tab == null ? Array.Empty<DevChipInstance>() : project.GetUnsavedChips(tab);
					if (unsavedChips.Length > 0) UnsavedChangesPopup.OpenPopup(unsavedChips, OpenSelectedIfConfirmed);
					else OpenSelectedIfConfirmed(true);
				}
			}
		}

		static void OpenSelectedIfConfirmed(bool confirm)
		{
			if (!confirm)
			{
				UIDrawer.SetActiveMenu(UIDrawer.MenuType.OlderSaves);
				return;
			}

			UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
			Project.ActiveProject.OpenAsUnsaved(selectedChip, false);
		}

		static void DrawRow(Vector2 topLeft, float width, int index, bool isLayoutPass)
		{
			ButtonTheme theme = index == selectedIndex ? ActiveUITheme.ChipLibraryChipToggleOn : ActiveUITheme.ChipLibraryChipToggleOff;
			if (UI.Button(entryNames[index], theme, topLeft, new Vector2(width, RowHeight), true, false, false, Anchor.TopLeft, true, 1) && !isLayoutPass) Select(index);
		}

		static void Select(int index)
		{
			selectedIndex = index;
			selectedChip = index < entries.Length ? OlderSaves.Load(entries[index], chipName) : null;

			if (entries.Length == 0) selectedInfo = "There are no older saves yet.";
			else if (selectedChip == null) selectedInfo = "This file is damaged.";
			else
			{
				ChipDescription current = Project.ActiveProject.chipLibrary.GetChipDescription(chipName);
				selectedInfo = Describe("Parts", selectedChip.SubChips.Length, current.SubChips.Length);
				selectedInfo += Describe("Wires", selectedChip.Wires.Length, current.Wires.Length);
				selectedInfo += Describe("Pins", selectedChip.InputPins.Length + selectedChip.OutputPins.Length, current.InputPins.Length + current.OutputPins.Length);
				selectedInfo += "\nOPEN puts this version on the\nscreen. Your newest save stays\nuntil you press SAVE.";
				selectedInfo += "\n\nCOMPARE shows what has changed\nsince then.";
			}

			static string Describe(string name, int count, int currentCount) => $"{name + ":",-7}{count,4}" + (count == currentCount ? "" : $"  (now {currentCount})") + "\n";
		}
	}
}