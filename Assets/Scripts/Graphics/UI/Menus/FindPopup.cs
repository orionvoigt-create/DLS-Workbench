using System;
using System.Collections.Generic;
using DLS.Game;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// Finds things inside of the chip that's currently open, and flies to them
	public static class FindPopup
	{
		const float Width = 34;
		const float Margin = 0.8f;
		const float RowHeight = 2.6f;

		static readonly UIHandle ID_SearchInput = new("FindPopup_SearchInput");
		static readonly UIHandle ID_Scrollbar = new("FindPopup_Scrollbar");
		static readonly Func<string, bool> searchStringValidator = ValidateSearchInput;
		static readonly UI.ScrollViewDrawElementFunc drawEntry = DrawEntry;

		static List<ChipSearch.Result> results = new();
		static int selectedIndex;
		static int menuOpenedFrame;
		static int confirmedIndex;
		static string initialText;
		static CameraController.ViewState originalView; // (so that it can go back after cancelling)

		static Project project => Project.ActiveProject;

		public static void Open(string searchString = "")
		{
			initialText = searchString;
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.Find);
		}

		public static void OnMenuOpened()
		{
			menuOpenedFrame = Time.frameCount;
			originalView = CameraController.activeView.Copy();
			UI.GetInputFieldState(ID_SearchInput).SetText(initialText);
			UpdateResults(initialText);
		}

		static bool ValidateSearchInput(string text)
		{
			const int maxLength = 60;
			if (Time.frameCount == menuOpenedFrame || text.Length > maxLength) return false;
			UpdateResults(text);
			return true;
		}

		static void UpdateResults(string text)
		{
			results = ChipSearch.Find(project.ViewedChip, text);
			UI.GetScrollbarState(ID_Scrollbar).scrollY = 0;

			// Don't move around until there's something to search for
			if (string.IsNullOrWhiteSpace(text) || results.Count == 0)
			{
				selectedIndex = -1;
				FindHighlight.Clear();
				CameraController.FlyTo(originalView);
			}
			else Select(0);
		}

		static void Select(int index)
		{
			selectedIndex = index;
			FindHighlight.Show(results[index].Bounds);

			// (the left side of the screen is covered by this menu)
			CameraController.FlyTo(results[index].Bounds, (Width + Margin * 2) / UI.Width);
		}

		public static void DrawMenu()
		{
			confirmedIndex = -1;
			float bottom = Margin;
			Vector2 topLeft = new(EditArea.GetBounds(Project.ActiveProject).Left + Margin, UI.Height - Margin);
			Draw.ID panelID = UI.ReservePanel();

			using (UI.BeginBoundsScope(true))
			{
				int tab = DrawTabs(topLeft, Width, true);
				topLeft = UI.PrevBounds.BottomLeft + Vector2.down * DefaultButtonSpacing;

				InputFieldTheme inputTheme = ActiveUITheme.ChipNameInputField;
				inputTheme.fontSize = ActiveUITheme.FontSizeRegular * 1.3f;
				InputFieldState inputField = UI.InputField(ID_SearchInput, inputTheme, topLeft, new Vector2(Width, 3.6f), "Name of anything in here", Anchor.TopLeft, 1, searchStringValidator, true);
				topLeft = UI.PrevBounds.BottomLeft + Vector2.down * DefaultButtonSpacing;

				Vector2 listSize = new(Width, topLeft.y - bottom);
				UI.DrawScrollView(ID_Scrollbar, topLeft, listSize, 0.3f, Anchor.TopLeft, ActiveUITheme.ScrollTheme, drawEntry, results.Count);
				Bounds2D listBounds = Bounds2D.CreateFromTopLeftAndSize(topLeft, listSize);
				if (results.Count == 0) UI.DrawText("Nothing found", ActiveUITheme.FontRegular, ActiveUITheme.FontSizeRegular, listBounds.CentreTop + Vector2.down * 3, Anchor.TextCentre, new Color(1, 1, 1, 0.5f));

				MenuHelper.DrawReservedMenuPanel(panelID, UI.GetCurrentBoundsScope());

				HandleInput(inputField, tab);
			}
		}

		static void HandleInput(InputFieldState inputField, int pressedTab)
		{
			if (results.Count > 0)
			{
				int direction = (InputHelper.IsKeyDownThisFrame(KeyCode.DownArrow) ? 1 : 0) - (InputHelper.IsKeyDownThisFrame(KeyCode.UpArrow) ? 1 : 0);

				if (direction != 0)
				{
					Select(Mathf.Clamp(selectedIndex + direction, 0, results.Count - 1));
					ScrollToSelected();
				}
			}

			bool wasJustOpened = Time.frameCount == menuOpenedFrame;

			if (pressedTab == 0 || (KeyboardShortcuts.SearchShortcutTriggered && !wasJustOpened))
			{
				Close(true);
				SearchPopup.Open(inputField.text);
			}
			else if (KeyboardShortcuts.CancelShortcutTriggered || (KeyboardShortcuts.FindInChipShortcutTriggered && !wasJustOpened)) Close(true);
			else if (KeyboardShortcuts.ConfirmShortcutTriggered && selectedIndex != -1) Confirm(selectedIndex);
			else if (confirmedIndex != -1)
			{
				Select(confirmedIndex);
				Confirm(confirmedIndex);
			}
		}

		static void Confirm(int index)
		{
			ChipSearch.Result result = results[index];
			Close(false);
			FindHighlight.FadeOut();
			if (result.Element != null && project.CanEditViewedChip) project.controller.Select(result.Element, false);
		}

		static void Close(bool goBack)
		{
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
			if (!goBack) return;
			FindHighlight.Clear();
			CameraController.FlyTo(originalView);
		}

		static void ScrollToSelected()
		{
			const float step = RowHeight + 0.3f;
			ScrollBarState scroll = UI.GetScrollbarState(ID_Scrollbar);
			float listHeight = UI.Height - 12;
			scroll.scrollY = Mathf.Clamp(scroll.scrollY, (selectedIndex + 1) * step - listHeight, selectedIndex * step); // (gets clamped to a valid value when drawn)
		}

		static void DrawEntry(Vector2 topLeft, float width, int index, bool isLayoutPass)
		{
			Bounds2D bounds = Bounds2D.CreateFromTopLeftAndSize(topLeft, new Vector2(width, RowHeight));

			if (!isLayoutPass && bounds.Top > 0 && bounds.Bottom < UI.Height)
			{
				ChipSearch.Result result = results[index];
				ButtonTheme theme = index == selectedIndex ? ActiveUITheme.ChipLibraryChipToggleOn : ActiveUITheme.ChipLibraryChipToggleOff;
				if (UI.Button(string.Empty, theme, topLeft, bounds.Size, true, false, false, Anchor.TopLeft)) confirmedIndex = index;

				float fontSize = ActiveUITheme.FontSizeRegular;
				Color textCol = index == selectedIndex ? Color.black : Color.white;
				float kindWidth = Mathf.Min(width * 0.45f, GetWidth(result.Kind, fontSize * 0.8f));
				DrawShortened(result.Name, fontSize, bounds.CentreLeft + Vector2.right * 0.8f, Anchor.TextCentreLeft, width - kindWidth - 2.6f, textCol);
				DrawShortened(result.Kind, fontSize * 0.8f, bounds.CentreRight + Vector2.left * 0.8f, Anchor.TextCentreRight, kindWidth, new Color(textCol.r, textCol.g, textCol.b, 0.55f));
			}

			UI.OverridePreviousBounds(bounds);
		}

		static float GetWidth(string text, float fontSize) => UI.CalculateTextSize(text, fontSize, ActiveUITheme.FontRegular).x;

		static void DrawShortened(string text, float fontSize, Vector2 pos, Anchor anchor, float maxWidth, Color col)
		{
			float width = GetWidth(text, fontSize);

			if (width > maxWidth + 0.01f)
			{
				int length = Mathf.Max(1, Mathf.FloorToInt(text.Length * maxWidth / width) - 2);
				text = text[..length] + "..";
			}

			UI.DrawText(text, ActiveUITheme.FontRegular, fontSize, pos, anchor, col);
		}

		// For switching between searching the library and searching the open chip. Returns index of the button that has been pressed (or -1)
		public static int DrawTabs(Vector2 topLeft, float width, bool isFindActive)
		{
			int pressed = -1;
			Bounds2D bounds = Bounds2D.CreateFromTopLeftAndSize(topLeft, new Vector2(width, ButtonHeight));

			for (int i = 0; i < 2; i++)
			{
				bool isActive = i == 1 == isFindActive;
				(Vector2 size, Vector2 centre) = UILayoutHelper.HorizontalLayout(2, i, bounds.Centre, bounds.Size, DefaultButtonSpacing);
				bool isPressed = UI.Button(i == 0 ? "LIBRARY" : "THIS CHIP", isActive ? ActiveUITheme.ChipLibraryChipToggleOn : ActiveUITheme.ButtonTheme, centre, size, true, false, false);
				if (isPressed && !isActive) pressed = i;
			}

			UI.OverridePreviousBounds(bounds);
			return pressed;
		}
	}
}
