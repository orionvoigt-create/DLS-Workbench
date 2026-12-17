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
		const int MaxChipNotesLength = 160;
		const int MaxPinNotesLength = 80;

		const float ListPanelWidth = 34.5f;
		const float RowHeight = 2;
		const float RowIndent = 1.75f;
		const int MaxIndentLevel = 6;
		const float DetailsPadding = 1.5f;
		const float SectionSpacing = 0.75f;
		const float PinRowPadding = 0.6f;
		const float PinNotesFontSize = 1.2f;

		// ---- UI elements ----
		static readonly UIHandle ID_FoldersScrollbar = new("ChipLibrary_FoldersScrollbar");
		static readonly UIHandle ID_StarredScrollbar = new("ChipLibrary_StarredScrollbar");
		static readonly UIHandle ID_PinsScrollbar = new("ChipLibrary_PinsScrollbar");
		static readonly UIHandle ID_NameInput = new("ChipLibrary_NameField");
		static readonly UIHandle ID_PinNameInput = new("ChipLibrary_PinNameField");
		static readonly UIHandle ID_NotesInput = new("ChipLibrary_NotesField");

		static readonly string[] tabNames = { "FOLDERS", "STARRED" };
		static readonly string[] buttonNames_chipAction = { "USE", "OPEN", "OLDER SAVES", "DELETE" };
		static readonly string[] buttonNames_organize = { "STAR", "MOVE UP", "MOVE DOWN", "MOVE TO" };
		static readonly string[] buttonNames_organizeStarred = { "UN-STAR", "MOVE UP", "MOVE DOWN" };
		static readonly string[] buttonNames_folderAction = { "NEW SUBFOLDER", "RENAME", "DELETE" };
		static readonly string[] buttonNames_main = { "NEW FOLDER", "EXIT LIBRARY" };
		static readonly bool[] interactableStates = new bool[4];

		static readonly UI.ScrollViewDrawElementFunc drawFolderRow = DrawFolderRow;
		static readonly UI.ScrollViewDrawElementFunc drawStarredRow = DrawStarredRow;
		static readonly UI.ScrollViewDrawElementFunc drawPinRow = DrawPinRow;
		static readonly Func<string, bool> validateFolderNameInput = name => name.Length <= MaxFolderNameLength;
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
		static bool showStarred;
		static ChipCollection selectedFolder;
		static int selectedChipIndex = -1; // index inside of selected folder (-1 if the folder itself is selected)
		static int selectedStarredIndex = -1;

		static readonly List<Row> rows = new();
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

		static Project project => Project.ActiveProject;
		static List<ChipCollection> folders => project.description.ChipCollections;
		static List<StarredItem> starredList => project.description.StarredList;
		static ButtonTheme FolderTheme(bool selected) => selected ? ActiveUITheme.ChipLibraryCollectionToggleOn : ActiveUITheme.ChipLibraryCollectionToggleOff;
		static ButtonTheme ChipTheme(bool selected) => selected ? ActiveUITheme.ChipLibraryChipToggleOn : ActiveUITheme.ChipLibraryChipToggleOff;

		static bool IsTyping => UI.GetInputFieldState(ID_NotesInput).focused || UI.GetInputFieldState(ID_PinNameInput).focused;

		static string SelectedChipName
		{
			get
			{
				if (showStarred) return selectedStarredIndex == -1 || starredList[selectedStarredIndex].IsCollection ? null : starredList[selectedStarredIndex].Name;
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

			using (UI.BeginDisabledScope(mode is not (Mode.Browse or Mode.Move)))
			{
				DrawListPanel(listPanel);
			}

			DrawDetailsPanel(detailsPanel);

			// Write changes to the save file once player is finished typing
			if (!IsTyping) SaveModifiedChip();

			if (KeyboardShortcuts.CancelShortcutTriggered || (KeyboardShortcuts.LibraryShortcutTriggered && !wasOpenedThisFrame))
			{
				if (mode != Mode.Browse) mode = Mode.Browse;
				else if (wasTyping) StopTyping();
				else ExitLibrary();
			}

			wasOpenedThisFrame = false;
		}

		// ---- List panel ----

		static void DrawListPanel(Bounds2D panel)
		{
			MenuHelper.DrawReservedMenuPanel(UI.ReservePanel(), panel, false);
			Bounds2D content = Bounds2D.Shrink(panel, 1);

			// Tabs
			Vector2 tabSize = new((content.Width - DefaultButtonSpacing) / 2, ButtonHeight);
			for (int i = 0; i < tabNames.Length; i++)
			{
				bool isActiveTab = showStarred == (i == 1);
				Vector2 tabTopLeft = content.TopLeft + Vector2.right * ((tabSize.x + DefaultButtonSpacing) * i);

				if (isActiveTab)
				{
					MenuHelper.DrawCentredTextWithBackground(tabNames[i], tabTopLeft, tabSize, Anchor.TopLeft, titleTextCol, titleBackgroundCol, true);
				}
				else if (UI.Button(tabNames[i], ActiveUITheme.ButtonTheme, tabTopLeft, tabSize, mode == Mode.Browse, false, false, Anchor.TopLeft))
				{
					showStarred = i == 1;
				}
			}

			Bounds2D listBounds = new(content.Min, content.Max + Vector2.down * (tabSize.y + SectionSpacing));

			if (showStarred)
			{
				isScrolling = UI.GetScrollbarState(ID_StarredScrollbar).isDragging;
				UI.DrawScrollView(ID_StarredScrollbar, listBounds.TopLeft, listBounds.Size, UILayoutHelper.DefaultSpacing, Anchor.TopLeft, ActiveUITheme.ScrollTheme, drawStarredRow, starredList.Count);
			}
			else
			{
				// When choosing where to move something, display all folders and no chips
				if (mode == Mode.Move) CreateRows(rows, folder => true, false);
				else CreateRows(rows, folder => folder.IsToggledOpen, true);

				ScrollBarState scrollState = UI.GetScrollbarState(ID_FoldersScrollbar);
				isScrolling = scrollState.isDragging;

				if (scrollToSelection)
				{
					scrollToSelection = false;
					ScrollToRow(scrollState, rows.FindIndex(r => r.Folder == selectedFolder && r.ChipIndex == selectedChipIndex), listBounds.Height);
				}

				UI.DrawScrollView(ID_FoldersScrollbar, listBounds.TopLeft, listBounds.Size, UILayoutHelper.DefaultSpacing, Anchor.TopLeft, ActiveUITheme.ScrollTheme, drawFolderRow, rows.Count);
			}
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
			scrollState.scrollY = rowIndex * (RowHeight + UILayoutHelper.DefaultSpacing) - listHeight / 2; // (gets clamped to a valid value when drawn)
		}

		// Draw a folder or chip in the folder tree. Returns true if it was clicked.
		public static bool DrawRow(Row row, Vector2 topLeft, float width, bool selected, bool isScrolling)
		{
			bool isFolder = row.ChipIndex == -1;
			string label = isFolder ? row.Folder.GetDisplayString(CollectionHelper.GetChildren(folders, row.Folder).Count > 0, row.IsOpen) : row.Folder.Chips[row.ChipIndex];
			return DrawRow(row, label, isFolder ? FolderTheme(selected) : ChipTheme(selected), true, topLeft, width, isScrolling);
		}

		static bool DrawRow(Row row, string label, ButtonTheme theme, bool enabled, Vector2 topLeft, float width, bool isScrolling)
		{
			float indent = Mathf.Min(row.Depth, MaxIndentLevel) * RowIndent;
			return UI.Button(label, theme, topLeft + Vector2.right * indent, new Vector2(width - indent, RowHeight), enabled, false, false, Anchor.TopLeft, true, 1, isScrolling);
		}

		static void DrawFolderRow(Vector2 topLeft, float width, int index, bool isLayoutPass)
		{
			Row row = rows[index];

			if (mode == Mode.Move)
			{
				if (DrawRow(row, row.Folder.Name, FolderTheme(false), CanMoveSelectionTo(row.Folder), topLeft, width, isScrolling))
				{
					MoveSelectionTo(row.Folder);
				}
			}
			else if (DrawRow(row, topLeft, width, row.Folder == selectedFolder && row.ChipIndex == selectedChipIndex, isScrolling))
			{
				Select(row.Folder, row.ChipIndex);
				// If holding control, select without toggling
				if (row.ChipIndex == -1 && !InputHelper.CtrlIsHeld) row.Folder.IsToggledOpen = !row.Folder.IsToggledOpen;
			}
		}

		static void DrawStarredRow(Vector2 topLeft, float width, int index, bool isLayoutPass)
		{
			StarredItem item = starredList[index];
			bool selected = index == selectedStarredIndex;
			ButtonTheme theme = item.IsCollection ? FolderTheme(selected) : ChipTheme(selected);

			if (UI.Button(item.Name, theme, topLeft, new Vector2(width, RowHeight), true, false, false, Anchor.TopLeft, true, 1, isScrolling))
			{
				selectedStarredIndex = index;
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
					DrawFolderNamePage(content);
					break;
				case Mode.Move:
					DrawMovePage(content);
					break;
				case Mode.ConfirmDelete:
					DrawConfirmDeletePage(content);
					break;
				default:
				{
					int buttonIndex = DrawButtons(buttonNames_main, content.BottomLeft, content.Width, Anchor.BottomLeft);
					content = new Bounds2D(content.Min + Vector2.up * (ButtonHeight + SectionSpacing * 1.5f), content.Max);

					string chipName = SelectedChipName;
					if (chipName != null) DrawChipPage(chipName, content);
					else if (showStarred && selectedStarredIndex != -1) DrawStarredFolderPage(content);
					else if (!showStarred && selectedFolder != null) DrawFolderPage(content);
					else DrawTitle("CHIP LIBRARY", "Select a chip to see its pinout", content);

					if (buttonIndex == 0) StartNamingFolder(Mode.CreateFolder);
					else if (buttonIndex == 1) ExitLibrary();
					break;
				}
			}
		}

		static void DrawChipPage(string chipName, Bounds2D content)
		{
			bool isBuiltin = project.chipLibrary.IsBuiltinChip(chipName);
			string location = showStarred ? "STARRED" : CollectionHelper.GetPath(folders, selectedFolder);
			Vector2 topLeft = DrawTitle(chipName, isBuiltin ? location + " (built-in)" : location, content);

			if (project.chipLibrary.TryGetChipDescription(chipName, out ChipDescription chip))
			{
				SetDisplayedChip(chip);

				// Buttons are placed at the bottom, and the pinout gets all the space that's left over
				const float notesHeight = 6.6f;
				float controlsHeight = ButtonHeight * 2 + DefaultButtonSpacing;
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

			Vector2 buttonsTopLeft = content.BottomLeft + Vector2.up * (ButtonHeight * 2 + DefaultButtonSpacing);
			DrawChipActionButtons(chipName, isBuiltin, chip != null, buttonsTopLeft, content.Width);
			buttonsTopLeft += Vector2.down * (ButtonHeight + DefaultButtonSpacing);

			if (showStarred) DrawStarredOrganizeButtons(buttonsTopLeft, content.Width);
			else DrawOrganizeButtons(chipName, false, selectedChipIndex > 0, selectedChipIndex < selectedFolder.Chips.Count - 1, true, buttonsTopLeft, content.Width);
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

			string placeholder = isPinSelected ? "Notes (optional)" : "What does this chip do?";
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
				if (nextTableIndex < pinTable.Length) SelectPin(pinTable[nextTableIndex].PinIndex, isEditingNotes);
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
			interactableStates[2] = !isDefaultFolder;
			Vector2 buttonsTopLeft = content.BottomLeft + Vector2.up * (ButtonHeight * 2 + DefaultButtonSpacing);
			int buttonIndex = DrawButtons(buttonNames_folderAction, buttonsTopLeft, content.Width, Anchor.TopLeft, true);
			buttonsTopLeft += Vector2.down * (ButtonHeight + DefaultButtonSpacing);

			DrawOrganizeButtons(folder.Name, true, CollectionHelper.CanMoveAmongSiblings(folders, folder, -1), CollectionHelper.CanMoveAmongSiblings(folders, folder, 1), !isDefaultFolder, buttonsTopLeft, content.Width);

			if (buttonIndex == 0) StartNamingFolder(Mode.CreateSubfolder);
			else if (buttonIndex == 1) StartNamingFolder(Mode.RenameFolder);
			else if (buttonIndex == 2)
			{
				if (folder.Chips.Count == 0 && numSubfolders == 0) DeleteSelectedFolder();
				else
				{
					string message = "Are you sure you want to delete this folder?";
					if (folder.Chips.Count > 0) message += $" The chips inside of it will be moved to \"{(parent ?? GetDefaultFolder()).Name}\".";
					if (numSubfolders > 0) message += parent == null ? " Its subfolders will be moved to the top level." : $" Its subfolders will be moved to \"{parent.Name}\".";
					StartConfirmingDelete(message, warningColMedium);
				}
			}
		}

		static void DrawStarredFolderPage(Bounds2D content)
		{
			DrawTitle(starredList[selectedStarredIndex].Name, "STARRED", content);
			DrawStarredOrganizeButtons(content.BottomLeft + Vector2.up * ButtonHeight, content.Width);
		}

		static void DrawFolderNamePage(Bounds2D content)
		{
			string title = mode switch
			{
				Mode.CreateFolder => "NEW FOLDER",
				Mode.CreateSubfolder => "NEW SUBFOLDER",
				_ => "RENAME FOLDER"
			};
			Vector2 topLeft = DrawTitle(title, mode == Mode.CreateFolder ? string.Empty : CollectionHelper.GetPath(folders, selectedFolder), content);

			InputFieldTheme inputTheme = ActiveUITheme.ChipNameInputField;
			inputTheme.fontSize = ActiveUITheme.FontSizeRegular;
			InputFieldState nameField = UI.InputField(ID_NameInput, inputTheme, topLeft, new Vector2(content.Width, ButtonHeight), "Name", Anchor.TopLeft, 1, validateFolderNameInput, true);

			string name = nameField.text.Trim();
			ChipCollection folderWithSameName = CollectionHelper.Find(folders, name);
			bool nameIsTaken = folderWithSameName != null && !(mode == Mode.RenameFolder && folderWithSameName == selectedFolder);
			bool isValid = !string.IsNullOrEmpty(name) && !nameIsTaken;

			int buttonIndex = MenuHelper.DrawButtonPair("CANCEL", mode == Mode.RenameFolder ? "RENAME" : "CREATE", UI.PrevBounds.BottomLeft, content.Width, true, true, isValid);
			if (nameIsTaken) MenuHelper.DrawText("There is already a folder with this name", UI.PrevBounds.BottomLeft + Vector2.down * 1.5f, Anchor.TopLeft, warningColMedium);

			if (buttonIndex == 0) mode = Mode.Browse;
			else if (isValid && (buttonIndex == 1 || KeyboardShortcuts.ConfirmShortcutTriggered))
			{
				if (mode == Mode.RenameFolder) project.RenameCollection(folders.IndexOf(selectedFolder), name);
				else
				{
					ChipCollection newFolder = new(name);
					if (mode == Mode.CreateSubfolder) newFolder.Parent = selectedFolder.Name;
					folders.Add(newFolder);
					ShowInFolders(newFolder, -1);
				}

				mode = Mode.Browse;
			}
		}

		static void DrawMovePage(Bounds2D content)
		{
			bool movingChip = selectedChipIndex != -1;
			Vector2 topLeft = DrawTitle("MOVE " + (movingChip ? SelectedChipName : selectedFolder.Name), string.Empty, content);
			MenuHelper.DrawText("Click on the folder that it should go in", topLeft + Vector2.down * 0.5f, Anchor.TopLeft, Color.white);
			topLeft += Vector2.down * 3;

			if (movingChip)
			{
				if (UI.Button("CANCEL", ActiveUITheme.ButtonTheme, topLeft, new Vector2(content.Width, ButtonHeight), true, false, false, Anchor.TopLeft)) mode = Mode.Browse;
			}
			else
			{
				bool isAtTopLevel = CollectionHelper.GetParent(folders, selectedFolder) == null;
				int buttonIndex = MenuHelper.DrawButtonPair("CANCEL", "MOVE TO TOP LEVEL", topLeft, content.Width, false, true, !isAtTopLevel);
				if (buttonIndex == 0) mode = Mode.Browse;
				else if (buttonIndex == 1) MoveSelectionTo(null);
			}
		}

		static void DrawConfirmDeletePage(Bounds2D content)
		{
			Vector2 topLeft = DrawTitle("DELETE " + (SelectedChipName ?? selectedFolder.Name), string.Empty, content);
			MenuHelper.DrawText(confirmMessage, topLeft + Vector2.down * 0.5f, Anchor.TopLeft, confirmMessageCol);
			int buttonIndex = MenuHelper.DrawButtonPair("CANCEL", "DELETE", new Vector2(topLeft.x, UI.PrevBounds.Bottom), content.Width, true);

			if (buttonIndex == 0) mode = Mode.Browse;
			else if (buttonIndex == 1 || KeyboardShortcuts.ConfirmShortcutTriggered)
			{
				if (SelectedChipName != null) DeleteSelectedChip();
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

		static void DrawChipActionButtons(string chipName, bool isBuiltin, bool chipExists, Vector2 topLeft, float width)
		{
			interactableStates[0] = chipExists && project.ViewedChip.CanAddSubchip(chipName);
			interactableStates[1] = chipExists && !isBuiltin;
			interactableStates[2] = chipExists && !isBuiltin && OlderSaves.Any(chipName, project.description.ProjectName);
			interactableStates[3] = chipExists && !isBuiltin;
			int buttonIndex = DrawButtons(buttonNames_chipAction, topLeft, width, Anchor.TopLeft, true);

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
			else if (buttonIndex == 2) // older saves
			{
				ExitLibrary();
				OlderSavesMenu.Open(chipName);
			}
			else if (buttonIndex == 3) // delete
			{
				(string message, bool warn) = CreateDeleteChipMessage(chipName);
				StartConfirmingDelete(message, warn ? warningColHigh : warningColMedium);
			}
		}

		// Buttons for starring and moving the item selected in the folders tab
		static void DrawOrganizeButtons(string name, bool isFolder, bool canMoveUp, bool canMoveDown, bool canMoveToFolder, Vector2 topLeft, float width)
		{
			bool isStarred = project.description.IsStarred(name, isFolder);
			buttonNames_organize[0] = isStarred ? "UN-STAR" : "STAR";
			interactableStates[0] = true;
			interactableStates[1] = canMoveUp;
			interactableStates[2] = canMoveDown;
			interactableStates[3] = canMoveToFolder;
			int buttonIndex = DrawButtons(buttonNames_organize, topLeft, width, Anchor.TopLeft, true);

			if (buttonIndex == 0) project.SetStarred(name, !isStarred, isFolder);
			else if (buttonIndex == 3) mode = Mode.Move;
			else if (buttonIndex != -1)
			{
				int direction = buttonIndex == 1 ? -1 : 1;
				if (isFolder) CollectionHelper.MoveAmongSiblings(folders, selectedFolder, direction);
				else
				{
					int targetIndex = selectedChipIndex + direction;
					(selectedFolder.Chips[selectedChipIndex], selectedFolder.Chips[targetIndex]) = (selectedFolder.Chips[targetIndex], selectedFolder.Chips[selectedChipIndex]);
					selectedChipIndex = targetIndex;
				}
			}
		}

		static void DrawStarredOrganizeButtons(Vector2 topLeft, float width)
		{
			int index = selectedStarredIndex;
			interactableStates[0] = true;
			interactableStates[1] = index > 0;
			interactableStates[2] = index < starredList.Count - 1;
			int buttonIndex = DrawButtons(buttonNames_organizeStarred, topLeft, width, Anchor.TopLeft, true);

			if (buttonIndex == 0)
			{
				project.SetStarred(starredList[index].Name, false, starredList[index].IsCollection);
				ClampStarredSelection();
			}
			else if (buttonIndex != -1)
			{
				int targetIndex = buttonIndex == 1 ? index - 1 : index + 1;
				(starredList[index], starredList[targetIndex]) = (starredList[targetIndex], starredList[index]);
				selectedStarredIndex = targetIndex;
			}
		}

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

			diagram = new PinoutDiagram(displayedChip);
			pinTable[Array.FindIndex(pinTable, p => p.PinIndex == selectedPinIndex)].Name = name;
		}

		static void SetSelectedNotes(string notes)
		{
			if (string.IsNullOrWhiteSpace(notes)) notes = null;
			SetNotes(displayedChip, notes);

			// Chips that are open for editing keep track of their last saved version, and this may be a different instance to the one in the library
			foreach (DevChipInstance openChip in project.Tabs.SelectMany(t => t.Chips))
			{
				ChipDescription saved = openChip.LastSavedDescription;
				if (saved != null && saved != displayedChip && saved.NameMatch(displayedChip.Name)) SetNotes(saved, notes);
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
			showStarred = false;
			Select(folder, chipIndex);
			if (chipIndex != -1) folder.IsToggledOpen = true;
			CollectionHelper.Reveal(folders, folder);
			scrollToSelection = true;
		}

		static void ClampStarredSelection() => selectedStarredIndex = Mathf.Min(selectedStarredIndex, starredList.Count - 1);

		// ---- Moving and deleting ----

		static bool CanMoveSelectionTo(ChipCollection folder)
		{
			if (selectedChipIndex != -1) return folder != selectedFolder;
			return !CollectionHelper.IsSameOrInside(folders, folder, selectedFolder) && folder != CollectionHelper.GetParent(folders, selectedFolder);
		}

		// Move selected chip or folder into the given folder (or to the top level if null)
		static void MoveSelectionTo(ChipCollection folder)
		{
			mode = Mode.Browse;

			if (selectedChipIndex == -1)
			{
				selectedFolder.Parent = folder?.Name;
				ShowInFolders(selectedFolder, -1);
			}
			else
			{
				folder.Chips.Add(SelectedChipName);
				selectedFolder.Chips.RemoveAt(selectedChipIndex);
				ShowInFolders(folder, folder.Chips.Count - 1);
			}
		}

		static void StartConfirmingDelete(string message, Color messageCol)
		{
			const int maxCharsPerLine = 57;
			confirmMessage = UI.LineBreakByCharCount(message, maxCharsPerLine).TrimEnd();
			confirmMessageCol = messageCol;
			mode = Mode.ConfirmDelete;
		}

		static void DeleteSelectedChip()
		{
			project.DeleteChip(SelectedChipName);
			displayedChip = null;

			if (selectedFolder != null) selectedChipIndex = Mathf.Min(selectedChipIndex, selectedFolder.Chips.Count - 1);
			ClampStarredSelection();
		}

		static void DeleteSelectedFolder()
		{
			ChipCollection parent = CollectionHelper.GetParent(folders, selectedFolder);
			(parent ?? GetDefaultFolder()).Chips.AddRange(selectedFolder.Chips);

			foreach (ChipCollection subfolder in CollectionHelper.GetChildren(folders, selectedFolder))
			{
				subfolder.Parent = parent?.Name;
			}

			project.SetStarred(selectedFolder.Name, false, true, false);
			ClampStarredSelection();

			int index = folders.IndexOf(selectedFolder);
			folders.RemoveAt(index);
			Select(parent ?? folders[Mathf.Max(0, index - 1)], -1);

			project.SaveCurrentProjectDescription();
		}

		static void StartNamingFolder(Mode namingMode)
		{
			mode = namingMode;
			UI.GetInputFieldState(ID_NameInput).SetText(namingMode == Mode.RenameFolder ? selectedFolder.Name : string.Empty);
		}

		static bool IsDefaultFolder(ChipCollection folder) => ChipDescription.NameMatch(folder.Name, DefaultFolderName);

		static ChipCollection GetDefaultFolder() => CollectionHelper.Find(folders, DefaultFolderName);

		// ---- Opening and closing ----

		// Open the library with the given chip selected
		public static void OpenAtChip(string chipName)
		{
			chipToShowOnOpen = chipName;
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.ChipLibrary);
		}

		public static void OnMenuOpened()
		{
			wasOpenedThisFrame = true;
			mode = Mode.Browse;
			displayedChip = null; // may have been modified since last time the menu was open, so needs to be refreshed
			EnsureAllChipsAreInFolders();

			// Make sure selection is still valid
			ClampStarredSelection();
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
			// Ensure the mandatory "OTHER" folder exists
			if (GetDefaultFolder() == null) folders.Add(new ChipCollection(DefaultFolderName));

			// Automatically add any chips not in a folder to the "OTHER" folder
			HashSet<string> chipsInFolders = new(folders.SelectMany(c => c.Chips), ChipDescription.NameComparer);

			foreach (ChipDescription chip in project.chipLibrary.allChips)
			{
				if (!chipsInFolders.Contains(chip.Name)) GetDefaultFolder().Chips.Add(chip.Name);
			}
		}

		public static void Reset()
		{
			mode = Mode.Browse;
			showStarred = false;
			Select(null, -1);
			selectedStarredIndex = -1;
			chipToShowOnOpen = null;
			displayedChip = null;
			chipWithUnsavedChanges = null;
		}

		static void ExitLibrary()
		{
			StopTyping();
			SaveModifiedChip();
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

		enum Mode
		{
			Browse,
			CreateFolder,
			CreateSubfolder,
			RenameFolder,
			Move,
			ConfirmDelete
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
