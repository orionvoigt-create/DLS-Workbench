using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Game;
using DLS.SaveSystem;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// List of all chips (organized into folders) on the left, and details about the selected chip or folder on the right.
	// Note: folders are called 'chip collections' in the code and save files, since they couldn't originally be nested.
	public static class ChipLibraryMenu
	{
		const string DefaultFolderName = "OTHER";
		const int MaxFolderNameLength = 24;
		const int MaxBarNameLength = 16;
		const int MaxChipNotesLength = 160;
		public const int MaxPinNotesLength = 80;

		const float ListPanelWidth = 34.5f;
		const float RowHeight = 2;
		const float RowSpacing = UILayoutHelper.DefaultSpacing;
		const float RowIndent = 1.75f;
		const int MaxIndentLevel = 6;
		const float DetailsPadding = 1.5f;
		const float SectionSpacing = 0.75f;
		const float PinRowPadding = 0.6f;
		const float PinNotesFontSize = 1.2f;
		const float OpenFolderDelay = 0.6f; // when holding something above a closed folder

		// ---- UI elements ----
		static readonly UIHandle ID_FoldersScrollbar = new("ChipLibrary_FoldersScrollbar");
		static readonly UIHandle ID_StarredScrollbar = new("ChipLibrary_StarredScrollbar");
		static readonly UIHandle ID_CheckScrollbar = new("ChipLibrary_CheckScrollbar");
		static readonly UIHandle ID_BarWheel = new("ChipLibrary_BarWheel");
		static readonly UIHandle ID_PinsScrollbar = new("ChipLibrary_PinsScrollbar");
		static readonly UIHandle ID_NameInput = new("ChipLibrary_NameField");
		static readonly UIHandle ID_PinNameInput = new("ChipLibrary_PinNameField");
		static readonly UIHandle ID_NotesInput = new("ChipLibrary_NotesField");
		static readonly UIHandle ID_SharedScrollbar = new("ChipLibrary_SharedScrollbar");

		static readonly string[] tabNames = { "FOLDERS", "STARRED", "CHECK" };
		static readonly string[] buttonNames_chip = { "USE", "OPEN IN TAB", "STAR" };
		static readonly string[] buttonNames_chipFile = { "OLDER SAVES", "TRUTH TABLE", "DELETE" };
		static readonly string[] buttonNames_chipShare = { "SHARE", "DATASHEET", "NEW VERSION" };
		static readonly string[] buttonNames_chipShareVersion = { "SHARE", "DATASHEET", "NEW VERSION", "SWITCH ALL" };
		static readonly string[] buttonNames_chipExtras = { "SHOPPING LIST", "VERILOG" };
		static readonly string[] buttonNames_shared = { "BACK", "ADD", "SHOW FOLDER" };
		static readonly string[] buttonNames_folder = { "NEW SUBFOLDER", "RENAME" };
		static readonly string[] buttonNames_folderStar = { "STAR", "DELETE" };
		static readonly string[] buttonNames_bars = { "NEW BAR", "RENAME BAR", "DELETE BAR" };
		static readonly string[] buttonNames_main = { "NEW FOLDER", "ADD SHARED CHIP", "CHIP FROM TABLE", "EXIT LIBRARY" };
		static readonly bool[] interactableStates = new bool[4];

		static readonly UI.ScrollViewDrawElementFunc drawFolderRow = DrawFolderRow;
		static readonly UI.ScrollViewDrawElementFunc drawStarredRow = DrawStarredRow;
		static readonly UI.ScrollViewDrawElementFunc drawIssueRow = DrawIssueRow;
		static readonly UI.ScrollViewDrawElementFunc drawPinRow = DrawPinRow;
		static readonly UI.ScrollViewDrawElementFunc drawSharedRow = DrawSharedRow;
		static readonly Func<string, bool> validateFolderNameInput = name => name.Length <= MaxFolderNameLength;
		static readonly Func<string, bool> validateBarNameInput = name => name.Length <= MaxBarNameLength;
		static readonly Func<string, bool> validateChipNotesInput = text => text.Length <= MaxChipNotesLength;
		static readonly Func<string, bool> validatePinNotesInput = text => text.Length <= MaxPinNotesLength;

		static readonly Color titleTextCol = ColHelper.MakeCol("#3CD168");
		static readonly Color titleBackgroundCol = ColHelper.MakeCol("#1D1D1D");
		static readonly Color sectionBackgroundCol = ColHelper.MakeCol255(30);
		static readonly Color dimTextCol = ColHelper.MakeCol(0.6f);
		static readonly Color pinNumberCol = new(1, 0.8f, 0.2f);
		static readonly Color warningColHigh = new(0.95f, 0.35f, 0.35f);
		static readonly Color warningColMedium = new(1f, 0.75f, 0.2f);

		// ---- State ----
		static Mode mode;
		static Tab tab;
		static ChipCollection selectedFolder;
		static int selectedChipIndex = -1; // index inside of selected folder (-1 if the folder itself is selected)
		static int selectedStarredIndex = -1;

		static readonly List<Row> rows = new();
		static string[] barNames = Array.Empty<string>();
		static int barShownByWheel = -1;

		// What's being dragged, and where it would go
		static readonly RowDragger dragger = new();
		static Row draggedRow;
		static ChipCollection targetFolder; // (null for the top level)
		static ChipCollection targetNextFolder; // folder that the dragged one would go in front of (null for the end)
		static int targetIndex; // index inside of the folder (for chips), or in the starred list
		static ChipCollection hoveredClosedFolder;
		static float hoverTime;

		// Pins that should get a better name
		static readonly List<IssueRow> issueRows = new();
		static string chipToCheck;
		static bool issuesNeedRefresh;

		static bool scrollToSelection;
		static bool isScrolling;
		static bool wasOpenedThisFrame;
		static string chipToShowOnOpen;
		static string confirmMessage;
		static Color confirmMessageCol;

		// Info about the chip that's currently being displayed
		static ChipDescription displayedChip;
		static PinoutDiagram diagram;
		static PinTableEntry[] pinTable;
		static string displayedNotes;
		static int selectedPinIndex = -1;
		static int pinUnderMouseInDiagram = -1;
		static int pinUnderMouseInTable = -1;
		static Vector2 chipSizeBeforeRenamingPin;
		static bool inputsNeedRefresh;
		static bool focusPinNameInput;
		static bool focusNotesInput;
		static ChipDescription chipWithUnsavedChanges;

		// Files in the Shared Chips folder (for ADD SHARED CHIP)
		static string[] sharedFiles = Array.Empty<string>();
		static ShareFile[] sharedContents = Array.Empty<ShareFile>();
		static int selectedSharedIndex = -1;

		static Project project => Project.ActiveProject;
		static List<ChipCollection> folders => project.description.ChipCollections;
		static List<StarredItem> starredList => project.description.StarredList;
		static ButtonTheme FolderTheme(bool selected) => selected ? ActiveUITheme.ChipLibraryCollectionToggleOn : ActiveUITheme.ChipLibraryCollectionToggleOff;
		static ButtonTheme ChipTheme(bool selected) => selected ? ActiveUITheme.ChipLibraryChipToggleOn : ActiveUITheme.ChipLibraryChipToggleOff;

		static bool IsTyping => UI.GetInputFieldState(ID_NotesInput).focused || UI.GetInputFieldState(ID_PinNameInput).focused;

		// Typing, naming a folder or about to delete something (a dropped chip waits until this is over)
		public static bool IsBusy => UIDrawer.ActiveMenu == UIDrawer.MenuType.ChipLibrary && (IsTyping || mode is not (Mode.Browse or Mode.SharedChips));

		static string SelectedChipName
		{
			get
			{
				if (tab == Tab.Check) return chipToCheck;
				if (tab == Tab.Starred) return selectedStarredIndex == -1 || starredList[selectedStarredIndex].IsCollection ? null : starredList[selectedStarredIndex].Name;
				return selectedFolder == null || selectedChipIndex == -1 ? null : selectedFolder.Chips[selectedChipIndex];
			}
		}

		public static void DrawMenu()
		{
			MenuHelper.DrawBackgroundOverlay();

			Vector2 edgePadding = new(3.25f, 2.6f);
			const float offsetY = 1.13f;
			const float panelSpacing = 1.5f;
			float panelHeight = UI.Height - edgePadding.y * 2;

			Vector2 topLeft = UI.TopLeft + new Vector2(edgePadding.x, offsetY - edgePadding.y);
			Bounds2D listPanel = Bounds2D.CreateFromTopLeftAndSize(topLeft, new Vector2(ListPanelWidth, panelHeight));
			Bounds2D detailsPanel = Bounds2D.CreateFromTopLeftAndSize(listPanel.TopRight + Vector2.right * panelSpacing, new Vector2(UI.Width - edgePadding.x * 2 - ListPanelWidth - panelSpacing, panelHeight));

			bool wasTyping = IsTyping;

			using (UI.BeginDisabledScope(mode != Mode.Browse))
			{
				DrawListPanel(listPanel);
			}

			DrawDetailsPanel(detailsPanel);

			// Write changes to the save file once player is finished typing
			if (!IsTyping) SaveModifiedChip();

			if (KeyboardShortcuts.CancelShortcutTriggered || (KeyboardShortcuts.LibraryShortcutTriggered && !wasOpenedThisFrame))
			{
				if (dragger.IsDragging) dragger.Cancel();
				else if (mode != Mode.Browse) mode = Mode.Browse;
				else if (wasTyping) StopTyping();
				else ExitLibrary();
			}

			wasOpenedThisFrame = false;
		}

		// ---- List panel ----

		static void DrawListPanel(Bounds2D panel)
		{
			RefreshIssues();

			MenuHelper.DrawReservedMenuPanel(UI.ReservePanel(), panel, false);
			Bounds2D content = Bounds2D.Shrink(panel, 1);

			// Tabs
			Vector2 tabSize = new((content.Width - DefaultButtonSpacing * (tabNames.Length - 1)) / tabNames.Length, ButtonHeight);
			for (int i = 0; i < tabNames.Length; i++)
			{
				bool isActiveTab = tab == (Tab)i;
				Vector2 tabTopLeft = content.TopLeft + Vector2.right * ((tabSize.x + DefaultButtonSpacing) * i);

				if (isActiveTab)
				{
					MenuHelper.DrawCentredTextWithBackground(tabNames[i], tabTopLeft, tabSize, Anchor.TopLeft, titleTextCol, titleBackgroundCol, true);
				}
				else if (UI.Button(tabNames[i], ActiveUITheme.ButtonTheme, tabTopLeft, tabSize, mode == Mode.Browse, false, false, Anchor.TopLeft))
				{
					tab = (Tab)i;
				}
			}

			Bounds2D listBounds = new(content.Min, content.Max + Vector2.down * (tabSize.y + SectionSpacing));

			if (tab == Tab.Folders) DrawFoldersTab(listBounds);
			else if (tab == Tab.Starred) DrawStarredTab(listBounds);
			else DrawCheckTab(listBounds);
		}

		static void DrawFoldersTab(Bounds2D listBounds)
		{
			CreateRows(rows, folder => folder.IsToggledOpen, true);

			ScrollBarState scrollState = UI.GetScrollbarState(ID_FoldersScrollbar);
			isScrolling = scrollState.isDragging || dragger.IsDragging;

			if (scrollToSelection)
			{
				scrollToSelection = false;
				ScrollToRow(scrollState, rows.FindIndex(r => r.Folder == selectedFolder && r.ChipIndex == selectedChipIndex), listBounds.Height);
			}

			dragger.Update(listBounds, scrollState);
			UI.DrawScrollView(ID_FoldersScrollbar, listBounds.TopLeft, listBounds.Size, RowSpacing, Anchor.TopLeft, ActiveUITheme.ScrollTheme, drawFolderRow, rows.Count);
			if (!dragger.HasTarget) hoveredClosedFolder = null;

			RowDragger.Result result = dragger.Finish();
			if (result == RowDragger.Result.Dropped)
			{
				if (draggedRow.IsFolder) MoveFolder(draggedRow.Folder, targetFolder, targetNextFolder);
				else MoveChip(draggedRow.Folder, draggedRow.ChipIndex, targetFolder, targetIndex);
			}
			else if (result == RowDragger.Result.Clicked && draggedRow.IsFolder && !InputHelper.CtrlIsHeld) // (if holding control, only select the folder)
			{
				draggedRow.Folder.IsToggledOpen = !draggedRow.Folder.IsToggledOpen;
			}
		}

		static void DrawStarredTab(Bounds2D listBounds)
		{
			// Choose between the bars, if there are several
			if (StarredBars.Count(project.description) > 1)
			{
				DrawBarWheel(listBounds.TopLeft, new Vector2(listBounds.Width, ButtonHeight));
				listBounds = new Bounds2D(listBounds.Min, listBounds.Max + Vector2.down * (ButtonHeight + SectionSpacing));
			}

			interactableStates[0] = true;
			interactableStates[1] = true;
			interactableStates[2] = StarredBars.Count(project.description) > 1;
			int buttonIndex = DrawButtons(buttonNames_bars, listBounds.BottomLeft, listBounds.Width, Anchor.BottomLeft, true);
			listBounds = new Bounds2D(listBounds.Min + Vector2.up * (ButtonHeight + SectionSpacing), listBounds.Max);

			ScrollBarState scrollState = UI.GetScrollbarState(ID_StarredScrollbar);
			isScrolling = scrollState.isDragging || dragger.IsDragging;
			dragger.Update(listBounds, scrollState);
			UI.DrawScrollView(ID_StarredScrollbar, listBounds.TopLeft, listBounds.Size, RowSpacing, Anchor.TopLeft, ActiveUITheme.ScrollTheme, drawStarredRow, starredList.Count);
			if (starredList.Count == 0) MenuHelper.DrawText("Nothing on this bar yet", listBounds.TopLeft + new Vector2(1, -1), Anchor.TopLeft, dimTextCol);

			if (dragger.Finish() == RowDragger.Result.Dropped) MoveStarred(selectedStarredIndex, targetIndex);

			if (buttonIndex == 0) StartNaming(Mode.CreateBar, string.Empty);
			else if (buttonIndex == 1) StartNaming(Mode.RenameBar, StarredBars.GetActiveName(project.description));
			else if (buttonIndex == 2)
			{
				if (starredList.Count == 0) DeleteBar();
				else StartConfirmingDelete("Are you sure you want to delete this bar? Everything on it will still be in its folder.", warningColMedium, Mode.ConfirmDeleteBar);
			}
		}

		static void DrawBarWheel(Vector2 topLeft, Vector2 size)
		{
			int activeBar = project.description.ActiveStarredBar;
			int count = StarredBars.Count(project.description);
			if (barNames.Length != count) barNames = new string[count];
			for (int i = 0; i < count; i++)
			{
				barNames[i] = StarredBars.GetName(project.description, i);
			}

			WheelSelectorState wheel = UI.GetWheelSelectorState(ID_BarWheel);
			if (barShownByWheel != activeBar || wheel.index >= count) wheel.index = activeBar;

			barShownByWheel = UI.WheelSelector(ID_BarWheel, barNames, topLeft, size, ActiveUITheme.OptionsWheel, Anchor.TopLeft);
			if (barShownByWheel != activeBar) ShowBar(barShownByWheel);
		}

		static void DrawCheckTab(Bounds2D listBounds)
		{
			isScrolling = UI.GetScrollbarState(ID_CheckScrollbar).isDragging;
			UI.DrawScrollView(ID_CheckScrollbar, listBounds.TopLeft, listBounds.Size, RowSpacing, Anchor.TopLeft, ActiveUITheme.ScrollTheme, drawIssueRow, issueRows.Count);
			if (issueRows.Count == 0) MenuHelper.DrawText("All pins have a name of their own", listBounds.TopLeft + new Vector2(1, -1), Anchor.TopLeft, dimTextCol);
		}

		// Create list of everything that should currently be visible in the folder tree
		public static void CreateRows(List<Row> rows, Func<ChipCollection, bool> isOpen, bool includeChips)
		{
			rows.Clear();
			AddRows(null, 0);

			void AddRows(ChipCollection parent, int depth)
			{
				foreach (ChipCollection folder in CollectionHelper.GetChildren(folders, parent))
				{
					bool open = isOpen(folder);
					rows.Add(new Row(folder, -1, depth, open));
					if (!open) continue;

					AddRows(folder, depth + 1);

					for (int i = 0; i < folder.Chips.Count && includeChips; i++)
					{
						rows.Add(new Row(folder, i, depth + 1));
					}
				}
			}
		}

		// Scroll so that the given row is in the middle of the list (if possible)
		public static void ScrollToRow(ScrollBarState scrollState, int rowIndex, float listHeight)
		{
			scrollState.scrollY = rowIndex * (RowHeight + RowSpacing) - listHeight / 2; // (gets clamped to a valid value when drawn)
		}

		// Draw a folder or chip in the folder tree. Returns true if it was clicked.
		public static bool DrawRow(Row row, Vector2 topLeft, float width, bool selected, bool isScrolling)
		{
			bool isFolder = row.ChipIndex == -1;
			string label = isFolder ? row.Folder.GetDisplayString(CollectionHelper.GetChildren(folders, row.Folder).Count > 0, row.IsOpen) : row.Folder.Chips[row.ChipIndex];
			bool clicked = DrawRow(row, label, isFolder ? FolderTheme(selected) : ChipTheme(selected), true, topLeft, width, isScrolling);
			if (!isFolder) DrawSelfTestMark(UI.PrevBounds, label, selected);
			return clicked;
		}

		static bool DrawRow(Row row, string label, ButtonTheme theme, bool enabled, Vector2 topLeft, float width, bool isScrolling)
		{
			float indent = GetIndent(row);
			return UI.Button(label, theme, topLeft + Vector2.right * indent, new Vector2(width - indent, RowHeight), enabled, false, false, Anchor.TopLeft, true, 1, isScrolling);
		}

		static void DrawFolderRow(Vector2 topLeft, float width, int index, bool isLayoutPass)
		{
			Row row = rows[index];

			if (DrawRow(row, topLeft, width, row.Folder == selectedFolder && row.ChipIndex == selectedChipIndex, isScrolling))
			{
				Select(row.Folder, row.ChipIndex);
				draggedRow = row;
				dragger.Press(row.IsFolder ? row.Folder.Name : row.ChipName);
			}

			if (!isLayoutPass) UpdateFolderTarget(index, UI.PrevBounds);
		}

		// If something is being held above this row, figure out where it would go
		static void UpdateFolderTarget(int rowIndex, Bounds2D rowBounds)
		{
			if (!dragger.IsMouseOverRow(rowBounds, RowSpacing, rowIndex == rows.Count - 1, out float distanceBelowCentre, out bool isBelowList)) return;

			Row row = rows[rowIndex];
			bool isOverClosedFolder = false;
			targetNextFolder = null;

			if (draggedRow.IsFolder)
			{
				const float middleArea = RowHeight * 0.25f;

				if (isBelowList)
				{
					if (SetTarget(null)) dragger.SetTargetLine(rowBounds.BottomLeft + new Vector2(-GetIndent(row), -RowSpacing / 2), rowBounds.Width + GetIndent(row));
				}
				else if (row.IsFolder && distanceBelowCentre < -middleArea) // in front of this one
				{
					targetNextFolder = row.Folder;
					if (SetTarget(CollectionHelper.GetParent(folders, row.Folder))) DrawLine(false, 0);
				}
				else if (row.IsFolder && distanceBelowCentre > middleArea && row.IsOpen && rowIndex < rows.Count - 1 && rows[rowIndex + 1].Depth > row.Depth) // first one inside of this one
				{
					targetNextFolder = CollectionHelper.GetChildren(folders, row.Folder).FirstOrDefault();
					if (SetTarget(row.Folder)) DrawLine(true, 1);
				}
				else if (row.IsFolder && distanceBelowCentre > middleArea) // after this one
				{
					ChipCollection parent = CollectionHelper.GetParent(folders, row.Folder);
					List<ChipCollection> siblings = CollectionHelper.GetChildren(folders, parent);
					targetNextFolder = siblings.ElementAtOrDefault(siblings.IndexOf(row.Folder) + 1);
					if (SetTarget(parent)) DrawLine(true, 0);
				}
				else if (SetTarget(row.Folder)) // inside of this one (or the one that this chip is in)
				{
					int folderRowIndex = rows.FindIndex(r => r.IsFolder && r.Folder == row.Folder);
					float indentDifference = GetIndent(row) - GetIndent(rows[folderRowIndex]);
					Vector2 topLeft = rowBounds.TopLeft + new Vector2(-indentDifference, (rowIndex - folderRowIndex) * (RowHeight + RowSpacing));
					dragger.SetTargetRow(Bounds2D.CreateFromTopLeftAndSize(topLeft, new Vector2(rowBounds.Width + indentDifference, RowHeight)));
					isOverClosedFolder = row.IsFolder && !row.IsOpen;
				}
			}
			else if (!row.IsFolder)
			{
				bool isBelow = distanceBelowCentre > 0;
				targetFolder = row.Folder;
				targetIndex = row.ChipIndex + (isBelow ? 1 : 0);
				DrawLine(isBelow, 0);
			}
			else if (!isBelowList && row.Folder != draggedRow.Folder)
			{
				targetFolder = row.Folder;
				targetIndex = row.Folder.Chips.Count;
				dragger.SetTargetRow(rowBounds);
				isOverClosedFolder = !row.IsOpen;
			}

			// Open the folder after a moment, so that things can be put at a specific place inside of it
			if (!isOverClosedFolder || hoveredClosedFolder != row.Folder) hoverTime = 0;
			hoveredClosedFolder = isOverClosedFolder ? row.Folder : null;
			hoverTime += Time.deltaTime;
			if (isOverClosedFolder && hoverTime > OpenFolderDelay) row.Folder.IsToggledOpen = true;

			bool SetTarget(ChipCollection folder)
			{
				targetFolder = folder;
				if (IsDefaultFolder(draggedRow.Folder) && folder != null) return false;
				return !CollectionHelper.IsSameOrInside(folders, folder, draggedRow.Folder);
			}

			void DrawLine(bool isBelowRow, int extraDepth)
			{
				Vector2 left = isBelowRow ? rowBounds.BottomLeft + Vector2.down * (RowSpacing / 2) : rowBounds.TopLeft + Vector2.up * (RowSpacing / 2);
				dragger.SetTargetLine(left + Vector2.right * (RowIndent * extraDepth), rowBounds.Width - RowIndent * extraDepth);
			}
		}

		static float GetIndent(Row row) => Mathf.Min(row.Depth, MaxIndentLevel) * RowIndent;

		static void DrawStarredRow(Vector2 topLeft, float width, int index, bool isLayoutPass)
		{
			StarredItem item = starredList[index];
			bool selected = index == selectedStarredIndex;
			ButtonTheme theme = item.IsCollection ? FolderTheme(selected) : ChipTheme(selected);

			if (UI.Button(item.Name, theme, topLeft, new Vector2(width, RowHeight), true, false, false, Anchor.TopLeft, true, 1, isScrolling))
			{
				selectedStarredIndex = index;
				dragger.Press(item.Name);
			}

			Bounds2D rowBounds = UI.PrevBounds;
			if (!item.IsCollection) DrawSelfTestMark(rowBounds, item.Name, selected);
			if (isLayoutPass || !dragger.IsMouseOverRow(rowBounds, RowSpacing, index == starredList.Count - 1, out float distanceBelowCentre, out _)) return;

			bool isBelow = distanceBelowCentre > 0;
			targetIndex = isBelow ? index + 1 : index;
			dragger.SetTargetLine(isBelow ? rowBounds.BottomLeft + Vector2.down * (RowSpacing / 2) : rowBounds.TopLeft + Vector2.up * (RowSpacing / 2), width);
		}

		// Either the name of a chip, or one of its pins that should get a better name
		static void DrawIssueRow(Vector2 topLeft, float width, int index, bool isLayoutPass)
		{
			IssueRow row = issueRows[index];
			float indent = row.IsChip ? 0 : RowIndent;
			bool isDisplayed = chipToCheck == row.ChipName && displayedChip != null && displayedChip.NameMatch(row.ChipName);
			bool isSelected = isDisplayed && (selectedPinIndex == -1 ? row.IsChip : GetSelectedPin().ID == row.PinID);

			if (UI.Button(row.Label, row.IsChip ? FolderTheme(isSelected) : ChipTheme(isSelected), topLeft + Vector2.right * indent, new Vector2(width - indent, RowHeight), true, false, false, Anchor.TopLeft, true, 1, isScrolling))
			{
				ShowIssue(row);
			}
		}

		// ---- Details panel ----

		static void DrawDetailsPanel(Bounds2D panel)
		{
			MenuHelper.DrawReservedMenuPanel(UI.ReservePanel(), panel, false);
			Bounds2D content = Bounds2D.Shrink(panel, DetailsPadding);

			switch (mode)
			{
				case Mode.CreateFolder:
				case Mode.CreateSubfolder:
				case Mode.RenameFolder:
				case Mode.CreateBar:
				case Mode.RenameBar:
					DrawNamePage(content);
					break;
				case Mode.ConfirmDelete:
				case Mode.ConfirmDeleteBar:
					DrawConfirmDeletePage(content);
					break;
				case Mode.SharedChips:
					DrawSharedChipsPage(content);
					break;
				default:
				{
					int buttonIndex = DrawButtons(buttonNames_main, content.BottomLeft, content.Width, Anchor.BottomLeft);
					content = new Bounds2D(content.Min + Vector2.up * (ButtonHeight + SectionSpacing * 1.5f), content.Max);

					string chipName = SelectedChipName;
					if (chipName != null) DrawChipPage(chipName, content);
					else if (tab == Tab.Starred && selectedStarredIndex != -1) DrawStarredFolderPage(content);
					else if (tab == Tab.Folders && selectedFolder != null) DrawFolderPage(content);
					else DrawStartPage(content);

					if (buttonIndex == 0) StartNaming(Mode.CreateFolder, string.Empty);
					else if (buttonIndex == 1) OpenSharedChips();
					else if (buttonIndex == 2) UIDrawer.SetActiveMenu(UIDrawer.MenuType.TableChip);
					else if (buttonIndex == 3) ExitLibrary();
					break;
				}
			}
		}

		static void DrawStartPage(Bounds2D content)
		{
			string nextBarKey = CommandKeys.GetName(Command.NextBar);
			string text = tab switch
			{
				Tab.Folders => "Drag chips and folders to where you want them to be.",
				Tab.Starred => "Everything with a star is on the bar at the bottom.\nDrag it here to change the order.\n\nIs the bar getting too long? Then make another one.\nTo change bars, press the button next to MENU" + (nextBarKey.Length > 0 ? " or " + nextBarKey + "." : "."),
				_ => "These pins are hard to tell apart: they have no name, are\nstill called IN or OUT, or share a name with another pin.\n\nClick on one to name it. Enter goes on to the next one."
			};

			Vector2 topLeft = DrawTitle(tab == Tab.Check ? "LABEL CHECKER" : "CHIP LIBRARY", "Select a chip to see its pinout", content);
			MenuHelper.DrawText(text, topLeft + Vector2.down * 0.5f, Anchor.TopLeft, Color.white);
		}

		static void DrawChipPage(string chipName, Bounds2D content)
		{
			bool isBuiltin = project.chipLibrary.IsBuiltinChip(chipName);
			ChipCollection folder = tab == Tab.Folders ? selectedFolder : CollectionHelper.FindCollectionWithChip(folders, chipName);
			string location = folder == null ? string.Empty : CollectionHelper.GetPath(folders, folder);
			bool chipFound = project.chipLibrary.TryGetChipDescription(chipName, out ChipDescription chip);
			if (chipFound && ChipVersions.IsVersion(chip)) location = $"Version {chip.Version} of {chip.VersionOf}";
			Vector2 topLeft = DrawTitle(chipName, isBuiltin ? location + " (built-in)" : location, content);

			if (chipFound)
			{
				SetDisplayedChip(chip);

				// Buttons are placed at the bottom, and the pinout gets all the space that's left over
				const float notesHeight = 6.6f;
				float controlsHeight = ButtonHeight * 4 + DefaultButtonSpacing * 3 + (isBuiltin ? 0 : ButtonHeight + DefaultButtonSpacing);
				bool canLabel = CanLabel(chip);
				float notesSectionHeight = canLabel ? notesHeight + ButtonHeight + SectionSpacing * 2 : 0;
				Bounds2D pinoutBounds = new(content.Min + Vector2.up * (controlsHeight + SectionSpacing * 1.5f + notesSectionHeight), new Vector2(content.Right, topLeft.y));

				DrawPinout(pinoutBounds);
				if (canLabel) DrawNotes(pinoutBounds.BottomLeft + Vector2.down * SectionSpacing, new Vector2(content.Width, notesHeight));
			}
			else
			{
				MenuHelper.DrawText("This chip could not be found.", topLeft, Anchor.TopLeft, dimTextCol);
			}

			Vector2 buttonsTopLeft = content.BottomLeft + Vector2.up * (ButtonHeight * 4 + DefaultButtonSpacing * 3);
			DrawChipButtons(chipName, isBuiltin, chip != null, buttonsTopLeft, content.Width);
			if (!isBuiltin && chip != null) DrawSelfTestStrip(chip, buttonsTopLeft + Vector2.up * (ButtonHeight + DefaultButtonSpacing), content.Width);
		}

		// ---- Self-test ----

		// What the chip's saved answers say, and a button for saving new ones
		static void DrawSelfTestStrip(ChipDescription chip, Vector2 topLeft, float width)
		{
			const float buttonWidth = 17;
			UI.DrawPanel(topLeft, new Vector2(width - buttonWidth - DefaultButtonSpacing, ButtonHeight), sectionBackgroundCol, Anchor.TopLeft);

			SelfTest.State state = chip.SelfTest == null ? SelfTest.State.Unknown : SelfTest.Status(chip.Name);
			(string text, Color col) = state switch
			{
				SelfTest.State.Passed => ("Self-test: answers still match", titleTextCol),
				SelfTest.State.Failed => ("Self-test: " + SelfTest.Difference(chip.Name), warningColHigh),
				SelfTest.State.Running => ("Self-test: checking...", dimTextCol),
				_ => chip.SelfTest == null ? ("No answers saved: they'd be checked after every save.", dimTextCol) : ("Self-test: not checked yet", dimTextCol)
			};

			Vector2 textPos = topLeft + new Vector2(1, -ButtonHeight / 2);
			if (state is SelfTest.State.Passed or SelfTest.State.Failed)
			{
				DrawSelfTestSymbol(textPos + Vector2.right * 0.7f, state, 0.6f);
				textPos.x += 2;
			}

			// Long text (such as what's different) goes on two smaller lines, and is cut short if even that isn't enough
			float textWidth = width - buttonWidth - DefaultButtonSpacing - 1.5f - (textPos.x - topLeft.x);
			float fontSize = ActiveUITheme.FontSizeRegular;
			if (TextWidth(text, fontSize) <= textWidth) UI.DrawText(text, ActiveUITheme.FontRegular, fontSize, textPos, Anchor.TextCentreLeft, col);
			else
			{
				fontSize = ButtonHeight * 0.36f;
				string[] lines = SplitInTwo(text, fontSize, textWidth);
				float lineGap = lines[1].Length == 0 ? 0 : fontSize * 1.15f;
				UI.DrawText(lines[0], ActiveUITheme.FontRegular, fontSize, textPos + Vector2.up * lineGap / 2, Anchor.TextCentreLeft, col);
				UI.DrawText(lines[1], ActiveUITheme.FontRegular, fontSize, textPos + Vector2.down * lineGap / 2, Anchor.TextCentreLeft, col);
			}

			ButtonTheme theme = ActiveUITheme.ButtonTheme;
			if (UI.Button("SAVE ANSWERS", theme, topLeft + Vector2.right * width, new Vector2(buttonWidth, ButtonHeight), !IsLookOnly, false, false, Anchor.TopRight))
			{
				string message = SelfTest.SaveAnswers(project, chip.Name);
				Toast.Show(message);
			}
		}

		static float TextWidth(string text, float fontSize) => UI.CalculateTextSize(text, fontSize, ActiveUITheme.FontRegular).x;

		// Fill the first line with as many words as fit, then the second (ending in "..." if the rest doesn't fit)
		static string[] SplitInTwo(string text, float fontSize, float width)
		{
			string[] words = text.Split(' ');
			int first = 0;
			while (first < words.Length && TextWidth(string.Join(" ", words, 0, first + 1), fontSize) <= width) first++;
			first = Mathf.Max(first, 1);
			string second = string.Join(" ", words, first, words.Length - first);
			if (TextWidth(second, fontSize) > width)
			{
				while (second.Length > 0 && TextWidth(second + "...", fontSize) > width) second = second[..^1];
				second = second.TrimEnd(' ', ',') + "...";
			}

			return new[] { string.Join(" ", words, 0, first), second };
		}

		// A tick (if the chip's answers still match) or a warning sign (if not) at the end of a row in the list
		static void DrawSelfTestMark(Bounds2D rowBounds, string chipName, bool selected)
		{
			SelfTest.State state = SelfTest.Status(chipName);
			if (state is SelfTest.State.Unknown or SelfTest.State.Running) return;
			DrawSelfTestSymbol(new Vector2(rowBounds.Right - 1.2f, rowBounds.Centre.y), state, Mathf.Min(0.5f, rowBounds.Height * 0.3f), selected);
		}

		static void DrawSelfTestSymbol(Vector2 centre, SelfTest.State state, float size, bool onSelected = false)
		{
			if (state == SelfTest.State.Passed)
			{
				Color col = onSelected ? Color.black : titleTextCol;
				Vector2 a = centre + new Vector2(-size, 0), b = centre + new Vector2(-size * 0.3f, -size * 0.7f), c = centre + new Vector2(size, size * 0.8f);
				UI.DrawLine(a, b, size * 0.35f, col);
				UI.DrawLine(b, c, size * 0.35f, col);
			}
			else if (state == SelfTest.State.Failed)
			{
				UI.DrawCircle(centre, size * 1.15f, warningColHigh);
				UI.DrawText("!", ActiveUITheme.FontBold, size * 2.4f, centre, Anchor.TextCentre, Color.black);
			}
		}

		static void DrawPinout(Bounds2D bounds)
		{
			const float tableWidth = 27.5f;
			Bounds2D diagramBounds = new(bounds.Min, bounds.Max + Vector2.left * (tableWidth + SectionSpacing));
			Bounds2D tableBounds = new(new Vector2(bounds.Right - tableWidth, bounds.Bottom), bounds.Max);

			// Diagram
			UI.DrawPanel(diagramBounds, sectionBackgroundCol);
			pinUnderMouseInDiagram = diagram.DrawInArea(Bounds2D.Shrink(diagramBounds, 1), pinUnderMouseInTable, selectedPinIndex);
			if (pinUnderMouseInDiagram != -1 && InputHelper.IsMouseDownThisFrame(MouseButton.Left)) SelectPin(pinUnderMouseInDiagram);

			// Table
			pinUnderMouseInTable = -1;
			isScrolling = UI.GetScrollbarState(ID_PinsScrollbar).isDragging;
			UI.DrawScrollView(ID_PinsScrollbar, tableBounds.TopLeft, tableBounds.Size, UILayoutHelper.DefaultSpacing / 2, Anchor.TopLeft, ActiveUITheme.ScrollTheme, drawPinRow, pinTable.Length);
		}

		static void DrawPinRow(Vector2 topLeft, float width, int index, bool isLayoutPass)
		{
			PinTableEntry entry = pinTable[index];
			bool selected = entry.PinIndex == selectedPinIndex;

			ButtonTheme theme = ChipTheme(selected);
			if (!selected)
			{
				theme.buttonCols.hover = ColHelper.MakeCol(0.25f); // text isn't drawn by the button itself, so use a colour that doesn't require it to change
				if (entry.PinIndex == pinUnderMouseInDiagram) theme.buttonCols.normal = theme.buttonCols.hover;
			}

			if (UI.Button(string.Empty, theme, topLeft, new Vector2(width, entry.RowHeight), true, false, false, Anchor.TopLeft, ignoreInputs: isScrolling))
			{
				SelectPin(entry.PinIndex);
			}

			Bounds2D rowBounds = UI.PrevBounds;
			if (!isLayoutPass && UI.MouseInsideBounds(rowBounds) && Draw.IsPointInsideActiveMask(InputHelper.MousePos)) pinUnderMouseInTable = entry.PinIndex;

			const float nameOffsetX = 3.4f;
			Color textCol = selected ? Color.black : Color.white;
			Vector2 textPos = topLeft + Vector2.down * (RowHeight / 2);
			MenuHelper.DrawText(entry.Number, textPos + Vector2.right * (nameOffsetX - 0.8f), Anchor.TextCentreRight, selected ? Color.black : pinNumberCol, true);
			MenuHelper.DrawText(entry.Name, textPos + Vector2.right * nameOffsetX, Anchor.TextCentreLeft, textCol);
			MenuHelper.DrawText(entry.Type, textPos + Vector2.right * (width - PinRowPadding), Anchor.TextCentreRight, selected ? Color.black : dimTextCol);

			if (entry.Notes != null)
			{
				UI.DrawText(entry.Notes, ActiveUITheme.FontRegular, PinNotesFontSize, topLeft + new Vector2(nameOffsetX, -RowHeight), Anchor.TopLeft, selected ? Color.black : dimTextCol);
			}

			UI.OverridePreviousBounds(rowBounds);
		}

		// Text describing what the chip does, and an input field for editing it (or the name and notes of the selected pin)
		static void DrawNotes(Vector2 topLeft, Vector2 size)
		{
			UI.DrawPanel(topLeft, size, sectionBackgroundCol, Anchor.TopLeft);
			Vector2 textTopLeft = topLeft + new Vector2(1, -0.8f);
			if (displayedNotes == null) MenuHelper.DrawText("No description yet", textTopLeft, Anchor.TopLeft, dimTextCol);
			else MenuHelper.DrawText(displayedNotes, textTopLeft, Anchor.TopLeft, Color.white);

			// Label
			bool isPinSelected = selectedPinIndex != -1;
			float labelWidth = isPinSelected ? 8 : 13;
			Vector2 inputTopLeft = topLeft + Vector2.down * (size.y + SectionSpacing);
			string label = isPinSelected ? "PIN " + diagram.PinNumbers[selectedPinIndex] : "DESCRIPTION";
			MenuHelper.DrawLeftAlignTextWithBackground(label, inputTopLeft, new Vector2(labelWidth, ButtonHeight), Anchor.TopLeft, isPinSelected ? pinNumberCol : titleTextCol, titleBackgroundCol, true);
			inputTopLeft.x += labelWidth;

			// Input fields
			InputFieldState nameInput = UI.GetInputFieldState(ID_PinNameInput);
			InputFieldState notesInput = UI.GetInputFieldState(ID_NotesInput);
			if (inputsNeedRefresh)
			{
				inputsNeedRefresh = false;
				nameInput.SetText(isPinSelected ? GetSelectedPin().Name : string.Empty, false);
				notesInput.SetText(GetSelectedNotes(), false);
			}

			InputFieldTheme inputTheme = ActiveUITheme.ChipNameInputField;
			inputTheme.font = ActiveUITheme.FontRegular;
			inputTheme.fontSize = ActiveUITheme.FontSizeRegular;
			inputTheme.defaultTextCol = ColHelper.MakeCol(0.35f);

			if (isPinSelected)
			{
				const float nameInputWidth = 19;
				UI.InputField(ID_PinNameInput, inputTheme, inputTopLeft, new Vector2(nameInputWidth, ButtonHeight), "Label", Anchor.TopLeft, 1, PinEditMenu.ValidatePinNameInput, allowStyles: true);
				inputTopLeft.x += nameInputWidth + DefaultButtonSpacing;

				const float styleButtonsWidth = 10;
				MenuHelper.DrawTextStyleButtons(nameInput, inputTopLeft, new Vector2(styleButtonsWidth, ButtonHeight), false);
				inputTopLeft.x += styleButtonsWidth + DefaultButtonSpacing;

				if (focusPinNameInput)
				{
					nameInput.SetFocus(true);
					nameInput.SelectAll();
				}

				if (nameInput.text != GetSelectedPin().Name) SetSelectedPinName(nameInput.text);
			}

			string placeholder = isPinSelected ? "What does this pin do?" : "What does this chip do?";
			UI.InputField(ID_NotesInput, inputTheme, inputTopLeft, new Vector2(topLeft.x + size.x - inputTopLeft.x, ButtonHeight), placeholder, Anchor.TopLeft, 1, isPinSelected ? validatePinNotesInput : validateChipNotesInput);

			if (focusNotesInput) notesInput.SetFocus(true);
			focusPinNameInput = false;
			focusNotesInput = false;

			if (notesInput.text != GetSelectedNotes()) SetSelectedNotes(notesInput.text);

			// Move on to the next pin when enter/tab is pressed, so that all pins can be labelled without using the mouse
			if (IsTyping && (KeyboardShortcuts.ConfirmShortcutTriggered || InputHelper.IsKeyDownThisFrame(KeyCode.Tab)))
			{
				bool isEditingNotes = notesInput.focused;
				int nextTableIndex = Array.FindIndex(pinTable, p => p.PinIndex == selectedPinIndex) + 1;
				StopTyping();
				if (tab == Tab.Check && isPinSelected) ShowNextIssue();
				else if (nextTableIndex < pinTable.Length) SelectPin(pinTable[nextTableIndex].PinIndex, isEditingNotes);
			}
		}

		static void StopTyping()
		{
			UI.GetInputFieldState(ID_PinNameInput).SetFocus(false);
			UI.GetInputFieldState(ID_NotesInput).SetFocus(false);
		}

		static void DrawFolderPage(Bounds2D content)
		{
			ChipCollection folder = selectedFolder;
			ChipCollection parent = CollectionHelper.GetParent(folders, folder);
			int numSubfolders = CollectionHelper.GetChildren(folders, folder).Count;
			Vector2 topLeft = DrawTitle(folder.Name, parent == null ? string.Empty : "in " + CollectionHelper.GetPath(folders, parent), content);

			string info = $"{folder.Chips.Count} {(folder.Chips.Count == 1 ? "chip" : "chips")}";
			if (numSubfolders > 0) info += $", {numSubfolders} {(numSubfolders == 1 ? "subfolder" : "subfolders")}";
			MenuHelper.DrawText(info, topLeft + Vector2.down * 0.5f, Anchor.TopLeft, dimTextCol);

			bool isDefaultFolder = IsDefaultFolder(folder);
			interactableStates[0] = true;
			interactableStates[1] = !isDefaultFolder;
			Vector2 buttonsTopLeft = content.BottomLeft + Vector2.up * (ButtonHeight * 2 + DefaultButtonSpacing);
			int buttonIndex = DrawButtons(buttonNames_folder, buttonsTopLeft, content.Width, Anchor.TopLeft, true);
			if (buttonIndex == 0) StartNaming(Mode.CreateSubfolder, string.Empty);
			else if (buttonIndex == 1) StartNaming(Mode.RenameFolder, folder.Name);

			buttonsTopLeft += Vector2.down * (ButtonHeight + DefaultButtonSpacing);
			bool isStarred = project.description.IsStarred(folder.Name, true);
			buttonNames_folderStar[0] = GetStarButtonName(isStarred);
			buttonIndex = DrawButtons(buttonNames_folderStar, buttonsTopLeft, content.Width, Anchor.TopLeft, true);
			if (buttonIndex == 0) SetStarred(folder.Name, !isStarred, true);
			else if (buttonIndex == 1)
			{
				if (folder.Chips.Count == 0 && numSubfolders == 0) DeleteSelectedFolder();
				else
				{
					string message = "Are you sure you want to delete this folder?";
					if (folder.Chips.Count > 0) message += $" The chips inside of it will be moved to \"{parent?.Name ?? DefaultFolderName}\".";
					if (numSubfolders > 0) message += parent == null ? " Its subfolders will be moved to the top level." : $" Its subfolders will be moved to \"{parent.Name}\".";
					StartConfirmingDelete(message, warningColMedium, Mode.ConfirmDelete);
				}
			}
		}

		static void DrawStarredFolderPage(Bounds2D content)
		{
			string name = starredList[selectedStarredIndex].Name;
			DrawTitle(name, "Folder", content);
			bool removeStar = UI.Button(GetStarButtonName(true), ActiveUITheme.ButtonTheme, content.BottomLeft, new Vector2(content.Width, ButtonHeight), true, false, false, Anchor.BottomLeft);
			if (removeStar) SetStarred(name, false, true);
		}

		static void DrawNamePage(Bounds2D content)
		{
			bool isBar = mode is Mode.CreateBar or Mode.RenameBar;
			bool isRenaming = mode is Mode.RenameFolder or Mode.RenameBar;
			string title = mode switch
			{
				Mode.CreateFolder => "NEW FOLDER",
				Mode.CreateSubfolder => "NEW SUBFOLDER",
				Mode.RenameFolder => "RENAME FOLDER",
				Mode.CreateBar => "NEW BAR",
				_ => "RENAME BAR"
			};
			Vector2 topLeft = DrawTitle(title, mode is Mode.CreateSubfolder or Mode.RenameFolder ? CollectionHelper.GetPath(folders, selectedFolder) : string.Empty, content);

			InputFieldTheme inputTheme = ActiveUITheme.ChipNameInputField;
			inputTheme.fontSize = ActiveUITheme.FontSizeRegular;
			InputFieldState nameField = UI.InputField(ID_NameInput, inputTheme, topLeft, new Vector2(content.Width, ButtonHeight), "Name", Anchor.TopLeft, 1, isBar ? validateBarNameInput : validateFolderNameInput, true);

			string name = nameField.text.Trim();
			bool nameIsTaken = isBar ? IsBarNameTaken(name) : IsFolderNameTaken(name);
			bool isValid = !string.IsNullOrEmpty(name) && !nameIsTaken;

			int buttonIndex = MenuHelper.DrawButtonPair("CANCEL", isRenaming ? "RENAME" : "CREATE", UI.PrevBounds.BottomLeft, content.Width, true, true, isValid);
			if (nameIsTaken) MenuHelper.DrawText($"There is already a {(isBar ? "bar" : "folder")} with this name", UI.PrevBounds.BottomLeft + Vector2.down * 1.5f, Anchor.TopLeft, warningColMedium);

			if (buttonIndex == 0) mode = Mode.Browse;
			else if (isValid && (buttonIndex == 1 || KeyboardShortcuts.ConfirmShortcutTriggered))
			{
				if (mode == Mode.RenameFolder) project.RenameCollection(folders.IndexOf(selectedFolder), name);
				else if (mode == Mode.RenameBar)
				{
					StarredBars.RenameActive(ref project.description, name);
					project.SaveCurrentProjectDescription();
				}
				else if (mode == Mode.CreateBar)
				{
					StarredBars.Add(ref project.description, name);
					OnBarChanged();
				}
				else
				{
					ChipCollection newFolder = new(name);
					if (mode == Mode.CreateSubfolder) newFolder.Parent = selectedFolder.Name;
					folders.Add(newFolder);
					ShowInFolders(newFolder, -1);
				}

				mode = Mode.Browse;
			}

			bool IsFolderNameTaken(string newName)
			{
				ChipCollection folderWithSameName = CollectionHelper.Find(folders, newName);
				return folderWithSameName != null && !(isRenaming && folderWithSameName == selectedFolder);
			}

			bool IsBarNameTaken(string newName)
			{
				int barWithSameName = StarredBars.Find(project.description, newName);
				return barWithSameName != -1 && !(isRenaming && barWithSameName == project.description.ActiveStarredBar);
			}
		}

		static void DrawConfirmDeletePage(Bounds2D content)
		{
			bool isBar = mode == Mode.ConfirmDeleteBar;
			Vector2 topLeft = DrawTitle("DELETE " + (isBar ? StarredBars.GetActiveName(project.description) : SelectedChipName ?? selectedFolder.Name), string.Empty, content);
			MenuHelper.DrawText(confirmMessage, topLeft + Vector2.down * 0.5f, Anchor.TopLeft, confirmMessageCol);
			int buttonIndex = MenuHelper.DrawButtonPair("CANCEL", "DELETE", new Vector2(topLeft.x, UI.PrevBounds.Bottom), content.Width, true);

			if (buttonIndex == 0) mode = Mode.Browse;
			else if (buttonIndex == 1 || KeyboardShortcuts.ConfirmShortcutTriggered)
			{
				if (isBar) DeleteBar();
				else if (SelectedChipName != null) DeleteSelectedChip();
				else DeleteSelectedFolder();
				mode = Mode.Browse;
			}
		}

		// Returns top left of the region below the title
		static Vector2 DrawTitle(string title, string info, Bounds2D content)
		{
			const float height = 2.6f;
			MenuHelper.DrawLeftAlignTextWithBackground(title, content.TopLeft, new Vector2(content.Width, height), Anchor.TopLeft, titleTextCol, titleBackgroundCol, true);

			// Draw info on the right, cutting off the start if there's not enough space
			float charWidth = UI.CalculateTextSize("M", ActiveUITheme.FontSizeRegular, ActiveUITheme.FontRegular).x;
			int maxInfoLength = Mathf.Max(3, (int)((content.Width - 4) / charWidth) - title.Length);
			if (info.Length > maxInfoLength) info = "..." + info.Substring(info.Length - maxInfoLength + 3);
			MenuHelper.DrawText(info, content.TopRight + new Vector2(-1, -height / 2), Anchor.TextCentreRight, dimTextCol);

			return content.TopLeft + Vector2.down * (height + SectionSpacing);
		}

		// ---- Buttons ----

		static int DrawButtons(string[] names, Vector2 pos, float width, Anchor anchor, bool useInteractableStates = false)
		{
			ReadOnlySpan<bool> states = useInteractableStates ? interactableStates.AsSpan(0, names.Length) : null;
			return UI.HorizontalButtonGroup(names, states, ActiveUITheme.ButtonTheme, pos, new Vector2(width, ButtonHeight), DefaultButtonSpacing, 0, anchor);
		}

		// While looking inside of a chip without editing it, the library only shows things (nothing is placed, deleted or put back)
		public static bool IsLookOnly => !project.CanEditViewedChip;

		static void DrawChipButtons(string chipName, bool isBuiltin, bool chipExists, Vector2 topLeft, float width)
		{
			bool isStarred = project.description.IsStarred(chipName, false);
			buttonNames_chip[2] = GetStarButtonName(isStarred);
			interactableStates[0] = chipExists && project.ViewedChip.CanAddSubchip(chipName) && !IsLookOnly;
			interactableStates[1] = chipExists && !isBuiltin && !project.IsOnPage; // (an opened chip's page has no tabs: BACK first)
			interactableStates[2] = true;
			int buttonIndex = DrawButtons(buttonNames_chip, topLeft, width, Anchor.TopLeft, true);

			interactableStates[0] = chipExists && !isBuiltin && OlderSaves.Any(chipName, project.description.ProjectName) && !IsLookOnly && !project.IsOnPage;
			interactableStates[1] = chipExists && !isBuiltin;
			interactableStates[2] = chipExists && !isBuiltin && !IsLookOnly && !project.IsOnPage;
			int fileButtonIndex = DrawButtons(buttonNames_chipFile, topLeft + Vector2.down * (ButtonHeight + DefaultButtonSpacing), width, Anchor.TopLeft, true);

			bool isVersion = chipExists && ChipVersions.IsVersion(project.chipLibrary.GetChipDescription(chipName));
			interactableStates[0] = chipExists && !isBuiltin;
			interactableStates[1] = chipExists;
			interactableStates[2] = chipExists && !isBuiltin && !IsLookOnly && !project.IsOnPage; // (a new version opens in a tab)
			interactableStates[3] = !IsLookOnly;
			int shareButtonIndex = DrawButtons(isVersion ? buttonNames_chipShareVersion : buttonNames_chipShare, topLeft + Vector2.down * (ButtonHeight + DefaultButtonSpacing) * 2, width, Anchor.TopLeft, true);

			// (these work on what a chip of your own is made of)
			interactableStates[0] = chipExists && !isBuiltin;
			interactableStates[1] = chipExists && !isBuiltin;
			int extrasButtonIndex = DrawButtons(buttonNames_chipExtras, topLeft + Vector2.down * (ButtonHeight + DefaultButtonSpacing) * 3, width, Anchor.TopLeft, true);

			if (buttonIndex == 0) // use
			{
				project.controller.StartPlacing(project.chipLibrary.GetChipDescription(chipName));
				ExitLibrary();
			}
			else if (buttonIndex == 1) // open
			{
				project.OpenInTab(chipName);
				ExitLibrary();
			}
			else if (buttonIndex == 2) // star
			{
				SetStarred(chipName, !isStarred, false);
			}
			else if (fileButtonIndex == 0) // older saves
			{
				ExitLibrary();
				OlderSavesMenu.Open(chipName);
			}
			else if (fileButtonIndex == 1) // truth table
			{
				ExitLibrary();
				TruthTableMenu.Open(project.chipLibrary.GetChipDescription(chipName), false, true);
			}
			else if (fileButtonIndex == 2) // delete
			{
				(string message, bool warn) = CreateDeleteChipMessage(chipName);
				StartConfirmingDelete(message, warn ? warningColHigh : warningColMedium, Mode.ConfirmDelete);
			}
			else if (shareButtonIndex == 0) // share
			{
				ShareChip(chipName);
			}
			else if (shareButtonIndex == 1) // datasheet
			{
				StopTyping();
				SaveModifiedChip();
				string path = Datasheet.Write(project, chipName);
				Toast.Show($"The datasheet of {chipName} is in the Datasheets folder");
				FileReveal.OpenFile(path);
			}
			else if (extrasButtonIndex == 0) // shopping list
			{
				StopTyping();
				SaveModifiedChip();
				string path = ShoppingList.Write(project, chipName);
				Toast.Show($"The shopping list of {chipName} is in the {ShoppingList.FolderName} folder");
				FileReveal.OpenFile(path);
			}
			else if (extrasButtonIndex == 1) // Verilog
			{
				StopTyping();
				SaveModifiedChip();
				string path = VerilogExport.Write(project, chipName);
				Toast.Show($"The Verilog of {chipName} is in the {VerilogExport.FolderName} folder");
				FileReveal.ShowFile(path);
			}
			else if (shareButtonIndex == 2) // new version
			{
				StopTyping();
				SaveModifiedChip();
				string versionName = ChipVersions.NewVersion(project, chipName);
				project.OpenInTab(versionName);
				ExitLibrary();
				Toast.Show($"Made {versionName}. Chips that use {ChipVersions.FirstVersionName(project.chipLibrary.GetChipDescription(versionName))} keep it until you press SWITCH ALL");
			}
			else if (shareButtonIndex == 3) // switch all
			{
				StopTyping();
				SaveModifiedChip();
				Toast.Show(ChipVersions.SwitchAll(project, chipName).Message);
			}
		}

		// ---- Sharing ----

		static void ShareChip(string chipName)
		{
			StopTyping();
			SaveModifiedChip();
			string path = ChipShare.Write(project, chipName);
			int inside = ChipShare.Read(path).Chips.Length - 1;
			Toast.Show(inside == 0 ? $"Shared {chipName}" : $"Shared {chipName} with {inside} {(inside == 1 ? "chip" : "chips")} inside it");
			FileReveal.ShowFile(path);
		}

		static void OpenSharedChips()
		{
			StopTyping();
			SaveModifiedChip();
			sharedFiles = ChipShare.GetSharedFiles();
			sharedContents = sharedFiles.Select(ChipShare.TryRead).ToArray();
			selectedSharedIndex = sharedFiles.Length > 0 ? 0 : -1;
			UI.GetScrollbarState(ID_SharedScrollbar).scrollY = 0;
			mode = Mode.SharedChips;
		}

		static void DrawSharedChipsPage(Bounds2D content)
		{
			Vector2 topLeft = DrawTitle("ADD SHARED CHIP", "Shared Chips folder", content);

			string info;
			if (sharedFiles.Length == 0) info = "There are no shared chips yet. Press SHARE on a chip,\nor put .dlschip files from other players in the folder.";
			else if (selectedSharedIndex < 0) info = string.Empty;
			else if (sharedContents[selectedSharedIndex] == null) info = "This file can't be read.";
			else
			{
				ShareFile file = sharedContents[selectedSharedIndex];
				ChipDescription main = file.Chips.First(c => c.NameMatch(file.Main));
				int inside = file.Chips.Length - 1;
				info = $"{file.Main} ({(inside == 0 ? "no chips inside it" : inside + (inside == 1 ? " chip" : " chips") + " inside it")})";
				if (!string.IsNullOrWhiteSpace(main.Notes)) info += "\n" + MaxLines(UI.LineBreakByCharCount(main.Notes.Trim(), 57).TrimEnd(), 3);
				info += "\n\nADD puts it in folder " + ChipShare.SharedFolderName + ". Chips you already have are\nnot added again, and yours are never changed.";
			}

			float infoHeight = UI.CalculateTextSize(info, ActiveUITheme.FontSizeRegular, ActiveUITheme.FontRegular).y;
			Vector2 listSize = new(content.Width, Mathf.Max(RowHeight, topLeft.y - content.Bottom - ButtonHeight - infoHeight - SectionSpacing * 3));
			UI.DrawScrollView(ID_SharedScrollbar, topLeft, listSize, RowSpacing, Anchor.TopLeft, ActiveUITheme.ScrollTheme, drawSharedRow, sharedFiles.Length);
			MenuHelper.DrawText(info, new Vector2(topLeft.x + 0.5f, topLeft.y - listSize.y - SectionSpacing * 1.5f), Anchor.TopLeft, Color.white);

			interactableStates[0] = true;
			interactableStates[1] = selectedSharedIndex >= 0 && sharedContents[selectedSharedIndex] != null && !IsLookOnly;
			interactableStates[2] = true;
			int buttonIndex = DrawButtons(buttonNames_shared, content.BottomLeft, content.Width, Anchor.BottomLeft, true);

			if (buttonIndex == 0) mode = Mode.Browse;
			else if (buttonIndex == 1)
			{
				ShareResult result = ChipShare.Add(project, sharedContents[selectedSharedIndex]);
				Toast.Show(result.Message);
				string shown = result.Added.LastOrDefault() ?? result.AlreadyHere.LastOrDefault();
				mode = Mode.Browse;
				if (shown != null) ShowChip(shown);
			}
			else if (buttonIndex == 2) FileReveal.ShowFolder(SavePaths.SharedChipsPath);
		}

		static void DrawSharedRow(Vector2 topLeft, float width, int index, bool isLayoutPass)
		{
			string name = System.IO.Path.GetFileNameWithoutExtension(sharedFiles[index]);
			if (UI.Button(name, ChipTheme(index == selectedSharedIndex), topLeft, new Vector2(width, RowHeight), true, false, false, Anchor.TopLeft, true, 1) && !isLayoutPass) selectedSharedIndex = index;

			ShareFile file = sharedContents[index];
			string count = file == null ? "can't be read" : file.Chips.Length == 1 ? "1 chip" : file.Chips.Length + " chips";
			MenuHelper.DrawText(count, topLeft + new Vector2(width - 1, -RowHeight / 2), Anchor.TextCentreRight, index == selectedSharedIndex ? new Color(0, 0, 0, 0.6f) : dimTextCol);
		}

		static string MaxLines(string text, int max)
		{
			string[] lines = text.Split('\n');
			return lines.Length <= max ? text : string.Join("\n", lines.Take(max)) + "...";
		}

		// Show a chip in the folders (after it has been added)
		static void ShowChip(string chipName)
		{
			foreach (ChipCollection folder in folders)
			{
				int chipIndex = folder.Chips.FindIndex(name => ChipDescription.NameMatch(name, chipName));
				if (chipIndex == -1) continue;
				tab = Tab.Folders;
				ShowInFolders(folder, chipIndex);
				return;
			}
		}

		static string GetStarButtonName(bool isStarred) => isStarred ? "UN-STAR" : "STAR";

		// ---- Pin names and notes ----

		static void SetDisplayedChip(ChipDescription chip)
		{
			if (chip == displayedChip) return;

			StopTyping();
			SaveModifiedChip();
			displayedChip = chip;
			diagram = new PinoutDiagram(chip);
			pinTable = new PinTableEntry[diagram.Pins.Length];
			for (int i = 0; i < pinTable.Length; i++)
			{
				PinInstance pin = diagram.Pins[i];
				string type = pin.IsTwoWay ? "I/O" : pin.IsSourcePin ? "OUT" : "IN";
				if (pin.bitCount != PinBitCount.Bit1) type += " x" + (int)pin.bitCount;
				pinTable[i] = new PinTableEntry(i, diagram.PinNumbers[i], pin.Name, type);
			}

			Array.Sort(pinTable, (a, b) => diagram.PinNumbers[a.PinIndex].CompareTo(diagram.PinNumbers[b.PinIndex]));
			UI.GetScrollbarState(ID_PinsScrollbar).scrollY = 0;

			selectedPinIndex = -1;
			pinUnderMouseInTable = -1;
			inputsNeedRefresh = true;
			UpdateDisplayedNotes();
		}

		// Select pin to edit the name and notes of (or deselect if already selected)
		static void SelectPin(int pinIndex, bool editNotes = false)
		{
			StopTyping();
			selectedPinIndex = pinIndex == selectedPinIndex ? -1 : pinIndex;
			chipSizeBeforeRenamingPin = displayedChip.Size;
			inputsNeedRefresh = true;

			bool canEdit = selectedPinIndex != -1 && CanLabel(displayedChip);
			focusPinNameInput = canEdit && !editNotes;
			focusNotesInput = canEdit && editNotes;
		}

		static bool CanLabel(ChipDescription chip) => !project.chipLibrary.IsBuiltinChip(chip.Name) || BuiltinLabelHelper.CanLabel(chip);

		static PinDescription GetSelectedPin() => PinLayoutHelper.GetPin(displayedChip, selectedPinIndex);

		static string GetSelectedNotes() => (selectedPinIndex == -1 ? displayedChip.Notes : GetSelectedPin().Notes) ?? string.Empty;

		static void SetSelectedPinName(string name)
		{
			project.RenamePinOfSavedChip(displayedChip, GetSelectedPin().ID, name, chipSizeBeforeRenamingPin);
			chipWithUnsavedChanges = displayedChip;
			issuesNeedRefresh = true;

			diagram = new PinoutDiagram(displayedChip);
			pinTable[Array.FindIndex(pinTable, p => p.PinIndex == selectedPinIndex)].Name = name;
		}

		static void SetSelectedNotes(string notes)
		{
			if (string.IsNullOrWhiteSpace(notes)) notes = null;
			SetNotes(displayedChip, notes);

			// Chips that are open for editing keep track of their last saved version, and this may be a different instance to the one in the library
			foreach (DevChipInstance openChip in project.AllTabs.SelectMany(t => t.Chips))
			{
				ChipDescription saved = openChip.LastSavedDescription;
				if (saved != null && saved != displayedChip && saved.NameMatch(displayedChip.Name)) SetNotes(saved, notes);

				// The pins of an open copy show the new description too (it's the newest change, so it's what saving that copy keeps)
				if (selectedPinIndex != -1 && saved != null && saved.NameMatch(displayedChip.Name))
				{
					int pinID = PinLayoutHelper.GetPin(displayedChip, selectedPinIndex).ID;
					foreach (DevPinInstance devPin in openChip.GetInputPins().Concat(openChip.GetOutputPins()).Where(p => p.ID == pinID))
					{
						devPin.Notes = notes;
						devPin.NotesEdited = false;
					}
				}
			}

			chipWithUnsavedChanges = displayedChip;
			UpdateDisplayedNotes();

			void SetNotes(ChipDescription chip, string newNotes)
			{
				if (selectedPinIndex == -1) chip.Notes = newNotes;
				else
				{
					int pinID = PinLayoutHelper.GetPin(displayedChip, selectedPinIndex).ID;
					SetPinNotes(chip.InputPins, pinID, newNotes);
					SetPinNotes(chip.OutputPins, pinID, newNotes);
				}
			}

			static void SetPinNotes(PinDescription[] pins, int pinID, string newNotes)
			{
				for (int i = 0; i < pins.Length; i++)
				{
					if (pins[i].ID == pinID) pins[i].Notes = newNotes;
				}
			}
		}

		static void UpdateDisplayedNotes()
		{
			const int maxCharsPerLine = 57;
			const int maxCharsPerLine_Pin = 28;
			displayedNotes = Format(displayedChip.Notes, maxCharsPerLine);

			for (int i = 0; i < pinTable.Length; i++)
			{
				string notes = Format(PinLayoutHelper.GetPin(displayedChip, pinTable[i].PinIndex).Notes, maxCharsPerLine_Pin);
				pinTable[i].Notes = notes;
				pinTable[i].RowHeight = RowHeight;
				if (notes != null) pinTable[i].RowHeight += UI.CalculateTextSize(notes, PinNotesFontSize, ActiveUITheme.FontRegular).y + PinRowPadding;
			}

			static string Format(string notes, int lineLength) => string.IsNullOrWhiteSpace(notes) ? null : UI.LineBreakByCharCount(notes, lineLength).TrimEnd();
		}

		static void SaveModifiedChip()
		{
			if (chipWithUnsavedChanges == null) return;

			// Make sure that chip hasn't been deleted or replaced by a new version in the meantime
			if (project.chipLibrary.TryGetChipDescription(chipWithUnsavedChanges.Name, out ChipDescription chip) && chip == chipWithUnsavedChanges)
			{
				if (project.chipLibrary.IsBuiltinChip(chip.Name))
				{
					project.description.BuiltinChipLabels = BuiltinLabelHelper.UpdateLabels(project.description.BuiltinChipLabels, chip);
					project.UpdateAndSaveProjectDescription();
				}
				else Saver.SaveChip(chip, project.description.ProjectName);
			}

			chipWithUnsavedChanges = null;
		}

		// ---- Selection ----

		static void Select(ChipCollection folder, int chipIndex)
		{
			selectedFolder = folder;
			selectedChipIndex = chipIndex;
		}

		// Select folder (or a chip inside of it), and make sure that it's visible
		static void ShowInFolders(ChipCollection folder, int chipIndex)
		{
			tab = Tab.Folders;
			Select(folder, chipIndex);
			if (chipIndex != -1) folder.IsToggledOpen = true;
			CollectionHelper.Reveal(folders, folder);
			scrollToSelection = true;
		}

		static void ClampStarredSelection() => selectedStarredIndex = Mathf.Min(selectedStarredIndex, starredList.Count - 1);

		static void SetStarred(string name, bool star, bool isFolder)
		{
			project.SetStarred(name, star, isFolder);
			ClampStarredSelection();
		}

		// ---- Pins that should get a better name ----

		// Find all pins that can't be told apart by their names (but leave the list as it is while typing)
		static void RefreshIssues()
		{
			if (!issuesNeedRefresh || IsTyping) return;

			issuesNeedRefresh = false;
			issueRows.Clear();
			List<LabelChecker.Issue> issues = LabelChecker.FindIssues(project.chipLibrary, project.description.AllCustomChipNames);

			foreach (LabelChecker.Issue issue in issues)
			{
				if (issueRows.Count == 0 || issueRows[^1].ChipName != issue.ChipName) issueRows.Add(new IssueRow(issue.ChipName));
				issueRows.Add(new IssueRow(issue));
			}

			tabNames[(int)Tab.Check] = issues.Count == 0 ? "CHECK" : $"CHECK ({issues.Count})";
		}

		static void ShowIssue(IssueRow row)
		{
			if (!project.chipLibrary.TryGetChipDescription(row.ChipName, out ChipDescription chip)) return;

			StopTyping();
			chipToCheck = row.ChipName;
			SetDisplayedChip(chip);
			selectedPinIndex = -1;
			inputsNeedRefresh = true;

			if (!row.IsChip) SelectPin(Enumerable.Range(0, diagram.Pins.Length).First(i => PinLayoutHelper.GetPin(chip, i).ID == row.PinID));
		}

		static void ShowNextIssue()
		{
			int pinID = GetSelectedPin().ID;
			int index = issueRows.FindIndex(r => r.ChipName == chipToCheck && !r.IsChip && r.PinID == pinID);
			if (index == -1) return;

			index = issueRows.FindIndex(index + 1, r => !r.IsChip);
			if (index != -1) ShowIssue(issueRows[index]);
		}

		// ---- Moving and deleting ----

		static void MoveChip(ChipCollection folder, int index, ChipCollection newFolder, int newIndex)
		{
			string chipName = folder.Chips[index];
			folder.Chips.RemoveAt(index);
			if (newFolder == folder && newIndex > index) newIndex--;

			newFolder.Chips.Insert(newIndex, chipName);
			Select(newFolder, newIndex);
		}

		// Move folder into a different one (or to the top level if null), in front of the given one (or to the end if null)
		static void MoveFolder(ChipCollection folder, ChipCollection newParent, ChipCollection nextFolder)
		{
			if (nextFolder == folder) return; // already there

			folder.Parent = newParent?.Name;
			folders.Remove(folder);
			folders.Insert(nextFolder == null ? folders.Count : folders.IndexOf(nextFolder), folder);
			Select(folder, -1);
		}

		static void MoveStarred(int index, int newIndex)
		{
			StarredItem item = starredList[index];
			starredList.RemoveAt(index);
			if (newIndex > index) newIndex--;

			starredList.Insert(newIndex, item);
			selectedStarredIndex = newIndex;
		}

		static void ShowBar(int index)
		{
			StarredBars.Show(ref project.description, index);
			OnBarChanged();
		}

		static void DeleteBar()
		{
			StarredBars.DeleteActive(ref project.description);
			OnBarChanged();
		}

		static void OnBarChanged()
		{
			selectedStarredIndex = -1;
			barShownByWheel = -1;
			UI.GetScrollbarState(ID_StarredScrollbar).scrollY = 0;
			project.SaveCurrentProjectDescription();
		}

		static void StartConfirmingDelete(string message, Color messageCol, Mode confirmMode)
		{
			const int maxCharsPerLine = 57;
			confirmMessage = UI.LineBreakByCharCount(message, maxCharsPerLine).TrimEnd();
			confirmMessageCol = messageCol;
			mode = confirmMode;
		}

		static void DeleteSelectedChip()
		{
			project.DeleteChip(SelectedChipName);
			displayedChip = null;
			chipToCheck = null;
			issuesNeedRefresh = true;

			if (selectedFolder != null) selectedChipIndex = Mathf.Min(selectedChipIndex, selectedFolder.Chips.Count - 1);
			ClampStarredSelection();
		}

		static void DeleteSelectedFolder()
		{
			ChipCollection parent = CollectionHelper.GetParent(folders, selectedFolder);
			if (selectedFolder.Chips.Count > 0) (parent ?? GetOrCreateDefaultFolder()).Chips.AddRange(selectedFolder.Chips);

			foreach (ChipCollection subfolder in CollectionHelper.GetChildren(folders, selectedFolder))
			{
				subfolder.Parent = parent?.Name;
			}

			project.RemoveStars(selectedFolder.Name, true);
			ClampStarredSelection();

			int index = folders.IndexOf(selectedFolder);
			folders.RemoveAt(index);
			Select(parent ?? folders.ElementAtOrDefault(Mathf.Max(0, index - 1)), -1);

			project.SaveCurrentProjectDescription();
		}

		static void StartNaming(Mode namingMode, string currentName)
		{
			mode = namingMode;
			UI.GetInputFieldState(ID_NameInput).SetText(currentName);
		}

		static bool IsDefaultFolder(ChipCollection folder) => ChipDescription.NameMatch(folder.Name, DefaultFolderName);

		static ChipCollection GetOrCreateDefaultFolder()
		{
			ChipCollection folder = CollectionHelper.Find(folders, DefaultFolderName);
			if (folder == null) folders.Add(folder = new ChipCollection(DefaultFolderName));
			return folder;
		}

		static void RemoveDefaultFolderIfEmpty()
		{
			ChipCollection folder = CollectionHelper.Find(folders, DefaultFolderName);
			if (folder == null || folder.Chips.Count > 0 || CollectionHelper.GetChildren(folders, folder).Count > 0) return;

			folders.Remove(folder);
			project.RemoveStars(folder.Name, true);
			ClampStarredSelection();
			if (selectedFolder == folder) Select(null, -1);
		}

		// ---- Opening and closing ----

		// Open the library with the given chip selected
		public static void OpenAtChip(string chipName)
		{
			chipToShowOnOpen = chipName;
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.ChipLibrary);
		}

		// Open the library at the bar with starred items
		public static void OpenAtStarred()
		{
			tab = Tab.Starred;
			selectedStarredIndex = -1;
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.ChipLibrary);
		}

		public static void OnMenuOpened()
		{
			wasOpenedThisFrame = true;
			mode = Mode.Browse;
			issuesNeedRefresh = true;
			dragger.Cancel();
			displayedChip = null; // may have been modified since last time the menu was open, so needs to be refreshed
			EnsureAllChipsAreInFolders();

			// Make sure selection is still valid
			ClampStarredSelection();
			if (chipToCheck != null && !project.chipLibrary.HasChip(chipToCheck)) chipToCheck = null;
			if (!folders.Contains(selectedFolder)) Select(null, -1);
			else selectedChipIndex = Mathf.Min(selectedChipIndex, selectedFolder.Chips.Count - 1);

			if (chipToShowOnOpen != null)
			{
				foreach (ChipCollection folder in folders)
				{
					int chipIndex = folder.Chips.FindIndex(name => ChipDescription.NameMatch(name, chipToShowOnOpen));
					if (chipIndex == -1) continue;

					ShowInFolders(folder, chipIndex);
					break;
				}

				chipToShowOnOpen = null;
			}
		}

		public static void EnsureAllChipsAreInFolders()
		{
			RemoveDefaultFolderIfEmpty();

			// Put chips that aren't in any folder in the default one
			HashSet<string> chipsInFolders = new(folders.SelectMany(c => c.Chips), ChipDescription.NameComparer);

			foreach (ChipDescription chip in project.chipLibrary.allChips)
			{
				if (!chipsInFolders.Contains(chip.Name)) GetOrCreateDefaultFolder().Chips.Add(chip.Name);
			}
		}

		public static void Reset()
		{
			mode = Mode.Browse;
			tab = Tab.Folders;
			Select(null, -1);
			selectedStarredIndex = -1;
			barShownByWheel = -1;
			chipToCheck = null;
			chipToShowOnOpen = null;
			displayedChip = null;
			chipWithUnsavedChanges = null;
		}

		static void ExitLibrary()
		{
			StopTyping();
			SaveModifiedChip();
			RemoveDefaultFolderIfEmpty();
			project.UpdateAndSaveProjectDescription();
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
		}

		static (string message, bool warn) CreateDeleteChipMessage(string chipName)
		{
			List<string> parentNames = project.chipLibrary.GetDirectParentChips(chipName).Select(c => c.Name).ToList();
			bool usedInCurrentChip = project.ViewedChip.GetSubchips().Any(s => s.Description.NameMatch(chipName));

			// It may also have been placed in other open chips that haven't been saved yet
			foreach (DevChipInstance openChip in project.Tabs.SelectMany(t => t.Chips))
			{
				string name = string.IsNullOrEmpty(openChip.ChipName) ? "New chip" : openChip.ChipName;
				if (openChip != project.ViewedChip && !parentNames.Contains(name) && openChip.GetSubchips().Any(s => s.Description.NameMatch(chipName))) parentNames.Add(name);
			}

			if (usedInCurrentChip)
			{
				parentNames.Remove(project.ViewedChip.ChipName);
				parentNames.Insert(0, "the CURRENT CHIP");
			}

			string message = "Are you sure you want to delete this chip? ";
			bool warn = parentNames.Count > 0;

			if (project.ViewedChip.LastSavedDescription?.NameMatch(chipName) == true)
			{
				message = "Are you sure you want to delete the chip that you are CURRENTLY EDITING? ";
				warn = true;
			}
			else if (project.FindTab(chipName) is { } tab && project.GetUnsavedChips(tab).Length > 0)
			{
				message = "Are you sure you want to delete this chip? It has UNSAVED CHANGES. ";
				warn = true;
			}

			message += parentNames.Count switch
			{
				0 => "It is not used anywhere.",
				1 => $"It is used by {FormatChipName(0)}.",
				2 => $"It is used by {FormatChipName(0)} and {FormatChipName(1)}.",
				_ => $"It is used by {FormatChipName(0)} and {parentNames.Count - 1} others."
			};

			return (message, warn);

			string FormatChipName(int index) => index == 0 && usedInCurrentChip ? parentNames[index] : $"\"{parentNames[index]}\"";
		}

		// ---- Types ----

		enum Tab
		{
			Folders,
			Starred,
			Check
		}

		enum Mode
		{
			Browse,
			CreateFolder,
			CreateSubfolder,
			RenameFolder,
			CreateBar,
			RenameBar,
			ConfirmDelete,
			ConfirmDeleteBar,
			SharedChips
		}

		public readonly struct Row
		{
			public readonly ChipCollection Folder;
			public readonly int ChipIndex; // -1 if this row is for the folder itself
			public readonly int Depth;
			public readonly bool IsOpen; // are the contents of the folder being shown?

			public bool IsFolder => ChipIndex == -1;
			public string ChipName => IsFolder ? null : Folder.Chips[ChipIndex];

			public Row(ChipCollection folder, int chipIndex, int depth, bool isOpen = false)
			{
				IsOpen = isOpen;
				Folder = folder;
				ChipIndex = chipIndex;
				Depth = depth;
			}
		}

		readonly struct IssueRow
		{
			public readonly string ChipName;
			public readonly int PinID;
			public readonly bool IsChip; // is this the row with the name of the chip, above those of its pins?
			public readonly string Label;

			public IssueRow(string chipName)
			{
				ChipName = chipName;
				PinID = -1;
				IsChip = true;
				Label = chipName;
			}

			public IssueRow(LabelChecker.Issue issue)
			{
				ChipName = issue.ChipName;
				PinID = issue.PinID;
				IsChip = false;
				Label = $"Pin {issue.PinNumber}: {issue.Text}";
			}
		}

		// Strings are cached here to avoid allocating when drawing
		struct PinTableEntry
		{
			public readonly int PinIndex;
			public readonly string Number;
			public string Name;
			public readonly string Type;
			public string Notes;
			public float RowHeight;

			public PinTableEntry(int pinIndex, int number, string name, string type)
			{
				PinIndex = pinIndex;
				Number = number.ToString();
				Name = name;
				Type = type;
				Notes = null;
				RowHeight = ChipLibraryMenu.RowHeight;
			}
		}
	}
}
