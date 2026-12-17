using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Game;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;

namespace DLS.Graphics
{
	public static class BottomBarUI
	{
		public const float barHeight = 3;
		const float padY = 0.3f;
		const float buttonSpacing = 0.25f;
		const float buttonHeight = barHeight - padY * 2;

		const string shortcutTextCol = "<color=#666666ff>";

		static readonly (string name, Command command)[] menuEntries =
		{
			("NEW CHIP", Command.NewChip),
			("SAVE CHIP", Command.Save),
			("FIND CHIP", Command.FindChip),
			("LIBRARY", Command.Library),
			("PREFS", Command.Preferences),
			("HELP", Command.Help),
			("QUIT", Command.MainMenu)
		};

		static readonly string[] menuButtonNames = new string[menuEntries.Length]; // (these include the keys)
		static int keysVersion = -1;

		const int NewChipButtonIndex = 0;
		const int SaveChipButtonIndex = 1;
		const int FindChipButtonIndex = 2;
		const int LibraryButtonIndex = 3;
		const int OptionsButtonIndex = 4;
		const int HelpButtonIndex = 5;
		const int QuitButtonIndex = 6;

		// ---- State ----
		static float scrollX;
		static float chipBarTotalWidthLastFrame;
		static bool isDraggingChipBar;
		static float mouseDragPrev;
		static bool canScrollChipBar;
		static bool wasPlacingElementsLastFrame;

		static int toggleMenuFrame;
		static int collectionInteractFrame;
		static ChipCollection activeCollection;
		static ChipCollection popupCollection; // either the active collection, or one that's nested inside of it
		static readonly List<PopupItem> popupItems = new();
		static Vector2 collectionPopupBottomLeft;
		static Bounds2D barBounds_ScreenSpace;

		// For choosing a different bar
		static bool isBarPopupOpen;
		static int barPopupInteractFrame;
		static Vector2 barPopupBottomLeft;
		static string barButtonName;
		static string barNameOnButton;

		// True if scrolling will move the chip bar
		public static bool WillUseScrollInput => canScrollChipBar && MouseIsOverBar();

		public static bool IsCollectionPopupOpen => activeCollection != null;

		static bool MenuButtonsAndShortcutsEnabled => Project.ActiveProject.CanEditViewedChip;

		public static void DrawUI(Project project)
		{
			DrawBottomBar(project);

			if (UIDrawer.ActiveMenu == UIDrawer.MenuType.BottomBarMenuPopup)
			{
				DrawPopupMenu();
			}

			if (UIDrawer.ActiveMenu is UIDrawer.MenuType.BottomBarMenuPopup or UIDrawer.MenuType.None)
			{
				HandleKeyboardShortcuts();
			}
		}

		static void DrawPopupMenu()
		{
			UpdateMenuButtonNames();
			ButtonTheme theme = DrawSettings.ActiveUITheme.MenuPopupButtonTheme;
			float menuWidth = Draw.CalculateTextBoundsSize(menuButtonNames[0].AsSpan(), theme.fontSize, theme.font).x + 1;
			Vector2 pos = new(buttonSpacing, barHeight + buttonSpacing);
			Vector2 size = new(menuWidth, buttonHeight);
			Draw.ID panelID = UI.ReservePanel();

			using (UI.BeginBoundsScope(true))
			{
				for (int i = menuButtonNames.Length - 1; i >= 0; i--)
				{
					bool buttonEnabled = MenuButtonsAndShortcutsEnabled || i is QuitButtonIndex or OptionsButtonIndex or HelpButtonIndex;
					string text = menuButtonNames[i];
					if (UI.Button(text, theme, pos, size, buttonEnabled, false, false, Anchor.BottomLeft))
					{
						ButtonPressed(i);
					}

					pos = UI.PrevBounds.TopLeft;
				}

				if (UpdatePopup.IsUpdateAvailable && UI.Button("UPDATE TO " + GameUpdater.NewVersionName, DrawSettings.ActiveUITheme.MenuButtonTheme, pos, size, true, false, false, Anchor.BottomLeft))
				{
					UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
					UpdatePopup.OpenFromProject();
				}

				Bounds2D uiBounds = UI.GetCurrentBoundsScope();
				UI.ModifyPanel(panelID, uiBounds.Centre, uiBounds.Size + Vector2.one * (buttonSpacing * 2), Color.white);
			}

			// Close if clicked nothing or pressed esc
			if (UIDrawer.ActiveMenu is UIDrawer.MenuType.BottomBarMenuPopup)
			{
				if (InputHelper.IsAnyMouseButtonDownThisFrame_IgnoreConsumed() && Time.frameCount != toggleMenuFrame)
				{
					UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
				}

				if (KeyboardShortcuts.CancelShortcutTriggered)
				{
					UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
				}
			}

			void ButtonPressed(int i)
			{
				if (i == NewChipButtonIndex) CreateNewChip();
				else if (i == SaveChipButtonIndex) OpenSaveMenu();
				else if (i == FindChipButtonIndex) OpenSearchMenu();
				else if (i == LibraryButtonIndex) OpenLibraryMenu();
				else if (i == OptionsButtonIndex) OpenPreferencesMenu();
				else if (i == HelpButtonIndex) UIDrawer.SetActiveMenu(UIDrawer.MenuType.Help);
				else if (i == QuitButtonIndex) ExitToMainMenu();
			}
		}

		static void UpdateMenuButtonNames()
		{
			if (keysVersion == CommandKeys.Version) return;
			keysVersion = CommandKeys.Version;

			const int nameLength = 13;
			int keyLength = menuEntries.Max(e => CommandKeys.GetName(e.command).Length);

			for (int i = 0; i < menuEntries.Length; i++)
			{
				menuButtonNames[i] = menuEntries[i].name.PadRight(nameLength) + shortcutTextCol + CommandKeys.GetName(menuEntries[i].command).PadRight(Mathf.Max(6, keyLength));
			}
		}

		static void DrawBottomBar(Project project)
		{
			Bounds2D bounds_UISpace = new(Vector2.zero, new Vector2(UI.Width, barHeight));
			barBounds_ScreenSpace = UI.UIToScreenSpace(bounds_UISpace);

			bool inOtherMenu = !(UIDrawer.ActiveMenu is UIDrawer.MenuType.BottomBarMenuPopup or UIDrawer.MenuType.None);
			DrawSettings.UIThemeDLS theme = DrawSettings.ActiveUITheme;
			// If mouse is over context menu, then ignore inputs (don't want to actually disable the buttons because the grey-out effect is distracting here)
			// Also if middle mouse is held, as may be dragging the bar so don't want to select buttons
			bool ignoreInputs = ContextMenu.HasFocus() || InputHelper.IsMouseHeld(MouseButton.Middle);
			bool isRightClick = InputHelper.IsMouseDownThisFrame(MouseButton.Right);

			UI.DrawPanel(bounds_UISpace, theme.StarredBarCol);

			// Menu toggle button
			Vector2 menuButtonPos = new(buttonSpacing, padY);
			Vector2 menuButtonSize = new(1.5f, barHeight - padY * 2);
			bool menuButtonEnabled = !inOtherMenu;

			if (UI.Button("MENU", theme.MenuButtonTheme, menuButtonPos, menuButtonSize, menuButtonEnabled, true, false, Anchor.BottomLeft, ignoreInputs: ignoreInputs))
			{
				UIDrawer.ToggleBottomPopupMenu();
				toggleMenuFrame = Time.frameCount;
			}


			if (StarredBars.Count(project.description) > 1) DrawBarButton(project, !inOtherMenu, ignoreInputs);
			else isBarPopupOpen = false;

			// Chips
			ButtonTheme buttonTheme = theme.ChipButton;

			using (UI.CreateMaskScopeMinMax(new Vector2(UI.PrevBounds.Right + buttonSpacing, 0), new Vector2(UI.Width, barHeight)))
			{
				bool chipButtonsEnabled = !inOtherMenu && project.CanEditViewedChip;

				// -- Chip bar drag/scroll input --
				if (MouseIsOverBar())
				{
					const float scrollSensitivity = 2;
					scrollX += Maths.AbsoluteMax(InputHelper.MouseScrollDelta.x, InputHelper.MouseScrollDelta.y) * -scrollSensitivity;
					if (InputHelper.IsMouseDownThisFrame(MouseButton.Middle))
					{
						isDraggingChipBar = true;
						mouseDragPrev = UI.ScreenToUISpace(InputHelper.MousePos).x;
					}
				}

				if (isDraggingChipBar)
				{
					float mouseDragNew = UI.ScreenToUISpace(InputHelper.MousePos).x;
					scrollX += mouseDragNew - mouseDragPrev;
					mouseDragPrev = mouseDragNew;
					if (InputHelper.IsMouseUpThisFrame(MouseButton.Middle))
					{
						isDraggingChipBar = false;
					}
				}

				// -- Draw --
				float chipButtonsRegionStartX = UI.PrevBounds.Right + buttonSpacing;
				float chipButtonRegionWidth = UI.Width - chipButtonsRegionStartX;

				canScrollChipBar = chipBarTotalWidthLastFrame > chipButtonRegionWidth;
				scrollX = Mathf.Clamp(scrollX, Mathf.Min(0, chipButtonRegionWidth - chipBarTotalWidthLastFrame), 0);
				float buttonPosX = chipButtonsRegionStartX + scrollX;
				float firstButtonLeft = buttonPosX;

				for (int i = 0; i < project.description.StarredList.Count; i++)
				{
					StarredItem starred = project.description.StarredList[i];
					bool isToggledOpenCollection = activeCollection != null && ChipDescription.NameMatch(starred.Name, activeCollection.Name);
					string buttonName = starred.GetDisplayStringForBottomBar(isToggledOpenCollection);

					float textOffsetX = 0;

					Vector2 buttonPos = new(buttonPosX, padY);
					Vector2 buttonSize = new(0.5f, buttonHeight);

					if (starred.IsCollection)
					{
						textOffsetX = -0.2f;
						buttonSize.x += -0.5f;
					}

					bool canAdd = starred.IsCollection || project.ViewedChip.CanAddSubchip(buttonName);

					if (UI.Button(buttonName, buttonTheme, buttonPos, buttonSize, chipButtonsEnabled && canAdd, true, false, Anchor.BottomLeft, textOffsetX: textOffsetX, ignoreInputs: ignoreInputs))
					{
						if (starred.IsCollection)
						{
							ChipCollection newActiveCollection = GetChipCollectionByName(starred.Name);
							// Take first item from collection without opening
							if (newActiveCollection.Chips.Count > 0 && KeyboardShortcuts.TakeFirstFromCollectionModifierHeld)
							{
								project.controller.StartPlacing(newActiveCollection.Chips[0]);
								activeCollection = null;
							}
							// Open collection in popup
							else
							{
								collectionPopupBottomLeft = new Vector2(UI.PrevBounds.Left, barHeight);
								activeCollection = newActiveCollection == activeCollection ? null : newActiveCollection;
								popupCollection = activeCollection;
								collectionInteractFrame = Time.frameCount;
							}
						}
						else
						{
							project.controller.StartPlacing(project.chipLibrary.GetChipDescription(starred.Name));
							activeCollection = null;
						}
					}
					else if (isRightClick && UI.MouseInsideBounds(UI.PrevBounds))
					{
						ContextMenu.OpenBottomBarContextMenu(starred.Name, starred.IsCollection, false);
					}


					buttonPosX += UI.PrevBounds.Width + buttonSpacing;
				}

				// Record total width of all buttons to be used as scroll bounds for the next frame
				chipBarTotalWidthLastFrame = UI.PrevBounds.Right - firstButtonLeft + buttonSpacing;
			}


			DrawCollectionsPopup();
			DrawBarPopup(project);
			wasPlacingElementsLastFrame = project.controller.IsPlacingElements;
		}


		// Button with the name of the bar that's currently being shown
		static void DrawBarButton(Project project, bool enabled, bool ignoreInputs)
		{
			string barName = StarredBars.GetActiveName(project.description);
			if (barNameOnButton != barName)
			{
				barNameOnButton = barName;
				barButtonName = "\u25b4<halfSpace>" + barName;
			}

			Vector2 pos = new(UI.PrevBounds.Right + buttonSpacing, padY);
			if (!UI.Button(barButtonName, DrawSettings.ActiveUITheme.MenuButtonTheme, pos, new Vector2(0.5f, buttonHeight), enabled, true, false, Anchor.BottomLeft, ignoreInputs: ignoreInputs)) return;

			isBarPopupOpen = !isBarPopupOpen;
			barPopupInteractFrame = Time.frameCount;
			barPopupBottomLeft = new Vector2(pos.x, barHeight);
		}

		static void DrawBarPopup(Project project)
		{
			if (!isBarPopupOpen) return;

			DrawSettings.UIThemeDLS theme = DrawSettings.ActiveUITheme;
			const string editText = "EDIT BARS";
			int barCount = StarredBars.Count(project.description);
			const int editButtonIndex = -1;
			int? pressedIndex = null;

			// All bars, with the button for editing them at the very top
			float width = CalculateWidth(editText);
			for (int i = 0; i < barCount; i++)
			{
				width = Mathf.Max(width, CalculateWidth(StarredBars.GetName(project.description, i)));
			}

			Vector2 panelSize = new(width + buttonSpacing * 2, (buttonHeight + buttonSpacing) * (barCount + 1) + buttonSpacing);
			UI.DrawPanel(barPopupBottomLeft, panelSize, theme.StarredBarCol, Anchor.BottomLeft);
			Vector2 buttonPos = barPopupBottomLeft + Vector2.one * buttonSpacing;

			for (int i = barCount - 1; i >= editButtonIndex; i--)
			{
				bool isEditButton = i == editButtonIndex;
				ButtonTheme buttonTheme = i == project.description.ActiveStarredBar ? theme.MenuButtonTheme : theme.ChipButton;
				if (isEditButton) buttonTheme.textCols.normal = new Color(1, 1, 1, 0.5f);
				string label = isEditButton ? editText : StarredBars.GetName(project.description, i);
				if (UI.Button(label, buttonTheme, buttonPos, new Vector2(width, buttonHeight), true, false, false, Anchor.BottomLeft)) pressedIndex = i;
				buttonPos.y += buttonHeight + buttonSpacing;
			}

			if (pressedIndex >= 0)
			{
				ShowBar(project, pressedIndex.Value);
			}
			else if (pressedIndex == editButtonIndex)
			{
				isBarPopupOpen = false;
				ChipLibraryMenu.OpenAtStarred();
			}
			else if (KeyboardShortcuts.CancelShortcutTriggered || UIDrawer.ActiveMenu != UIDrawer.MenuType.None || (InputHelper.IsAnyMouseButtonDownThisFrame_IgnoreConsumed() && Time.frameCount != barPopupInteractFrame))
			{
				isBarPopupOpen = false;
			}

			float CalculateWidth(string text) => UI.CalculateTextSize(text, theme.ChipButton.fontSize, theme.ChipButton.font).x + 1.5f;
		}

		static void ShowBar(Project project, int index)
		{
			isBarPopupOpen = false;
			activeCollection = null;
			scrollX = 0;
			StarredBars.Show(ref project.description, index);
			project.SaveCurrentProjectDescription();
		}

		static void DrawCollectionsPopup()
		{
			if (activeCollection == null) return;

			CreatePopupItems();
			if (popupItems.Count == 0) return;

			DrawSettings.UIThemeDLS theme = DrawSettings.ActiveUITheme;
			Project project = Project.ActiveProject;

			int firstButtonIndex = popupItems.Count - 1;
			int pressedIndex = -1;
			Vector2 layoutOrigin = collectionPopupBottomLeft + new Vector2(0, 0);
			bool expandLeft = layoutOrigin.x > UI.HalfWidth;
			bool isFirstPartial = true;
			bool openedContextMenu = false;
			bool mouseIsOverPopup = false;

			while (firstButtonIndex >= 0)
			{
				Bounds2D collectionBounds = default;
				int numButtonsToDraw = 0;

				// Layout pass: calculate draw bounds (stop before going past top of screen)
				using (UI.BeginBoundsScope(draw: false))
				{
					Vector2 buttonLayoutPos = layoutOrigin;

					for (int i = firstButtonIndex; i >= 0; i--)
					{
						UI.Button(popupItems[i].Label, DrawSettings.ActiveUITheme.ChipButton, buttonLayoutPos, new Vector2(0, buttonHeight), false, true, false, Anchor.BottomLeft, false, 0);
						buttonLayoutPos = UI.PrevBounds.TopLeft + Vector2.up * buttonSpacing;

						// Stop if approaching top of screen (we'll draw the rest of the collection starting on a new line)
						if (buttonLayoutPos.y > UI.Height - 0.1f) break;

						collectionBounds = UI.GetCurrentBoundsScope();
						numButtonsToDraw++;
					}
				}

				if (expandLeft && !isFirstPartial)
				{
					collectionBounds = Bounds2D.Translate(collectionBounds, Vector2.left * collectionBounds.Width);
				}

				// Draw the collections (or as much as fit vertically), as well as a background panel
				Bounds2D panelBounds = Bounds2D.Grow(collectionBounds, buttonSpacing * 2);
				panelBounds = new Bounds2D(new Vector2(panelBounds.Min.x, barHeight), panelBounds.Max);
				UI.DrawPanel(panelBounds, theme.StarredBarCol);
				mouseIsOverPopup |= UI.MouseInsideBounds(panelBounds);
				int buttonIndex = DrawCollectionsPopupPartial(collectionBounds.BottomLeft, collectionBounds.Width, firstButtonIndex, numButtonsToDraw, ref openedContextMenu);
				if (buttonIndex != -1) pressedIndex = buttonIndex;

				// Prepare for next part of the collection (if not all did fit on the screen)
				firstButtonIndex -= numButtonsToDraw;
				layoutOrigin = expandLeft ? panelBounds.BottomLeft : panelBounds.BottomRight;
				isFirstPartial = false;
			}

			if (!openedContextMenu)
			{
				if (pressedIndex != -1 && popupItems[pressedIndex].Collection != null)
				{
					popupCollection = popupItems[pressedIndex].Collection;
				}
				else if (pressedIndex != -1)
				{
					// Note: collection stays open so that more chips can be taken from it
					project.controller.StartPlacing(project.chipLibrary.GetChipDescription(popupItems[pressedIndex].Label));
				}
				else if (ShouldCloseCollectionsPopup(mouseIsOverPopup))
				{
					activeCollection = null;
				}
			}
		}

		static bool ShouldCloseCollectionsPopup(bool mouseIsOverPopup)
		{
			if (KeyboardShortcuts.CancelShortcutTriggered || UIDrawer.ActiveMenu != UIDrawer.MenuType.None) return true;
			if (!InputHelper.IsAnyMouseButtonDownThisFrame_IgnoreConsumed() || Time.frameCount == collectionInteractFrame) return false;

			// Don't close if clicked in between the buttons
			if (mouseIsOverPopup && !ContextMenu.HasFocus()) return false;

			// Don't close when placing the chips (or moving the camera while doing so), since might want to take more chips from the collection afterwards.
			bool placingOrMovingCamera = InputHelper.IsMouseDownThisFrame(MouseButton.Left) || InputHelper.IsMouseDownThisFrame(MouseButton.Middle);
			return !(wasPlacingElementsLastFrame && placingOrMovingCamera && !MouseIsOverBar());
		}

		// Popup contains all nested collections, followed by all chips.
		// If currently looking inside a nested collection, there's also a button at the very bottom for going back to its parent.
		static void CreatePopupItems()
		{
			List<ChipCollection> allCollections = Project.ActiveProject.description.ChipCollections;
			popupItems.Clear();

			foreach (ChipCollection nested in CollectionHelper.GetChildren(allCollections, popupCollection))
			{
				popupItems.Add(new PopupItem(nested.BottomBarName_Enter, nested));
			}

			foreach (string chipName in popupCollection.Chips)
			{
				popupItems.Add(new PopupItem(chipName, null));
			}

			if (popupCollection != activeCollection)
			{
				popupItems.Add(new PopupItem(popupCollection.BottomBarName_Back, CollectionHelper.GetParent(allCollections, popupCollection)));
			}
		}

		static int DrawCollectionsPopupPartial(Vector2 bottomLeftCurr, float maxWidth, int startIndex, int count, ref bool openedContextMenu)
		{
			int pressedIndex = -1;
			int endIndex = startIndex - count + 1;
			ButtonTheme theme = DrawSettings.ActiveUITheme.ChipButton;
			DevChipInstance viewedChip = Project.ActiveProject.ViewedChip;
			bool ignoreInputs = ContextMenu.HasFocus();

			// Draw pop-up buttons
			for (int i = startIndex; i >= endIndex; i--)
			{
				const float offsetX = 0.55f;
				PopupItem item = popupItems[i];
				bool isChip = item.Collection == null;
				bool enabled = !isChip || viewedChip.CanAddSubchip(item.Label);
				if (UI.Button(item.Label, theme, bottomLeftCurr, new Vector2(maxWidth, buttonHeight), enabled, false, false, Anchor.BottomLeft, true, offsetX, ignoreInputs))
				{
					pressedIndex = i;
				}
				else if (isChip && InputHelper.IsMouseDownThisFrame(MouseButton.Right) && UI.MouseInsideBounds(UI.PrevBounds))
				{
					ContextMenu.OpenBottomBarContextMenu(item.Label, false, true);
					openedContextMenu = true;
				}

				bottomLeftCurr = UI.PrevBounds.TopLeft + Vector2.up * buttonSpacing;
			}

			return pressedIndex;
		}

		static ChipCollection GetChipCollectionByName(string name)
		{
			foreach (ChipCollection c in Project.ActiveProject.description.ChipCollections)
			{
				if (ChipDescription.NameMatch(c.Name, name))
				{
					return c;
				}
			}

			throw new Exception("Failed to find collection with name: " + name);
		}

		static bool MouseIsOverBar() => InputHelper.MouseInBounds_ScreenSpace(barBounds_ScreenSpace);

		static void ExitToMainMenu()
		{
			DevChipInstance[] unsavedChips = Project.ActiveProject.GetUnsavedChips();
			if (unsavedChips.Length > 0) UnsavedChangesPopup.OpenPopup(unsavedChips, ExitIfTrue);
			else ExitIfTrue(true);

			static void ExitIfTrue(bool exit)
			{
				if (exit)
				{
					Project.ActiveProject.NotifyExit(true);
					UIDrawer.SetActiveMenu(UIDrawer.MenuType.MainMenu);
				}
			}
		}

		static void OpenSaveMenu() => UIDrawer.SetActiveMenu(UIDrawer.MenuType.ChipSave);
		static void OpenSearchMenu() => UIDrawer.SetActiveMenu(UIDrawer.MenuType.Search);
		static void OpenLibraryMenu() => UIDrawer.SetActiveMenu(UIDrawer.MenuType.ChipLibrary);
		static void OpenPreferencesMenu() => UIDrawer.SetActiveMenu(UIDrawer.MenuType.Preferences);

		static void CreateNewChip() => Project.ActiveProject.OpenBlankChipInTab();

		static void HandleKeyboardShortcuts()
		{
			if (MenuButtonsAndShortcutsEnabled)
			{
				if (KeyboardShortcuts.CreateNewChipShortcutTriggered) CreateNewChip();
				if (KeyboardShortcuts.SaveShortcutTriggered) OpenSaveMenu();
				if (KeyboardShortcuts.LibraryShortcutTriggered) OpenLibraryMenu();
			}

			if (KeyboardShortcuts.NextBarShortcutTriggered)
			{
				Project project = Project.ActiveProject;
				int barCount = StarredBars.Count(project.description);
				if (barCount > 1) ShowBar(project, (project.description.ActiveStarredBar + 1) % barCount);
			}

			if (KeyboardShortcuts.PreferencesShortcutTriggered) OpenPreferencesMenu();
			if (KeyboardShortcuts.QuitToMainMenuShortcutTriggered) ExitToMainMenu();
		}

		public static void Reset()
		{
			scrollX = 0;
			chipBarTotalWidthLastFrame = 0;
			isDraggingChipBar = false;
			canScrollChipBar = false;
			wasPlacingElementsLastFrame = false;
			activeCollection = null;
			isBarPopupOpen = false;
		}

		readonly struct PopupItem
		{
			public readonly string Label;
			public readonly ChipCollection Collection; // collection to show when pressed (null if this item is a chip)

			public PopupItem(string label, ChipCollection collection)
			{
				Label = label;
				Collection = collection;
			}
		}
	}
}