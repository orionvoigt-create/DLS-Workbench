using System;
using System.Linq;
using DLS.Game;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// Bar at the top of the screen for switching between the chips that are open
	public static class TabBar
	{
		public const float Height = 2.8f;
		public const string NewChipButtonText = "+ New chip";
		const float closeButtonWidth = 2.4f;
		const float spacing = 0.2f;
		const float textPad = 1;
		const float markRadius = 0.4f;
		const float markWidth = 1.15f;
		const string ellipsis = "...";

		static readonly Color barCol = ColHelper.MakeCol(0.07f);
		static readonly Color tabCol = ColHelper.MakeCol(0.15f);
		static readonly Color tabHoverCol = ColHelper.MakeCol(0.21f);
		static readonly Color activeTabCol = ColHelper.MakeCol(0.32f);
		static readonly Color closeHoverCol = new(0.75f, 0.25f, 0.25f);
		static readonly Color textCol = ColHelper.MakeCol(0.65f);
		static readonly Color unsavedCol = new(1, 0.8f, 0.35f);

		// ---- State ----
		static Bounds2D[] tabBounds = Array.Empty<Bounds2D>();
		static DisplayedName[] displayedNames = Array.Empty<DisplayedName>();

		// Always shown, so that it's clear which chip is being edited
		public static bool IsVisible(Project project) => true;

		const string NewChipButtonTextShort = "+";

		// The button only says "new chip" if there's room for it without having to shorten any of the names
		static string newChipButtonText = NewChipButtonText;
		static float NewTabButtonWidth => newChipButtonText == NewChipButtonText ? UI.CalculateTextSize(NewChipButtonText, ActiveUITheme.FontSizeRegular, ActiveUITheme.FontRegular).x + 2 : 3;

		public static void DrawBar(Project project, float topBarHeight)
		{
			UI.DrawPanel(UI.TopLeft + Vector2.down * topBarHeight, new Vector2(UI.Width, Height), barCol, Anchor.TopLeft);

			int numTabs = project.Tabs.Count;
			Array.Resize(ref tabBounds, numTabs);
			Array.Resize(ref displayedNames, numTabs);
			for (int i = 0; i < numTabs; i++) displayedNames[i].SetName(GetName(project, project.Tabs[i]));

			newChipButtonText = NewChipButtonText;
			if (displayedNames.Sum(n => n.TabWidth) + spacing * (numTabs + 2) + NewTabButtonWidth > UI.Width) newChipButtonText = NewChipButtonTextShort;

			float maxTabWidth = CalculateMaxTabWidth(UI.Width - NewTabButtonWidth - spacing * (numTabs + 2));
			Vector2 topLeft = new(spacing, UI.Height - topBarHeight - spacing);
			bool ignoreInputs = ContextMenu.HasFocus() || project.controller.IsCreatingSelectionBox || InputHelper.IsMouseHeld(MouseButton.Left);
			ChipTab tabToOpen = null;
			ChipTab tabToClose = null;

			for (int i = 0; i < numTabs; i++)
			{
				ChipTab tab = project.Tabs[i];
				tabBounds[i] = Bounds2D.CreateFromTopLeftAndSize(topLeft, new Vector2(Mathf.Min(maxTabWidth, displayedNames[i].TabWidth), Height - spacing));
				topLeft.x = tabBounds[i].Right + spacing;
				bool isActive = tab == project.ActiveTab;
				bool mouseOver = IsMouseOver(tabBounds[i]);
				Color backgroundCol = isActive ? activeTabCol : mouseOver ? tabHoverCol : tabCol;
				UI.DrawPanel(tabBounds[i], backgroundCol);

				// ---- Name ----
				Vector2 textPos = tabBounds[i].CentreLeft + Vector2.right * textPad;
				if (tab.HasUnsavedMark)
				{
					UI.DrawCircle(textPos + Vector2.right * markRadius / 2, markRadius, unsavedCol);
					textPos.x += markWidth;
				}

				displayedNames[i].SetMaxWidth(tabBounds[i].Right - textPos.x - (isActive ? closeButtonWidth : textPad / 2));
				UI.DrawText(displayedNames[i].Text, ActiveUITheme.FontRegular, ActiveUITheme.FontSizeRegular, textPos, Anchor.TextCentreLeft, isActive ? Color.white : textCol);

				// ---- Close button (on the current tab, and the one that the mouse is over) ----
				bool mouseOverClose = false;
				if (isActive || mouseOver)
				{
					Bounds2D closeBounds = GetCloseButtonBounds(i);
					mouseOverClose = IsMouseOver(closeBounds);
					UI.DrawPanel(closeBounds, mouseOverClose ? closeHoverCol : backgroundCol);
					DrawCross(closeBounds.Centre, 0.45f, mouseOverClose ? Color.white : textCol);
				}

				// ---- Handle input ----
				if (!mouseOver) continue;
				bool leftMouseDown = InputHelper.IsMouseDownThisFrame(MouseButton.Left);
				if (InputHelper.IsMouseDownThisFrame(MouseButton.Middle) || (leftMouseDown && mouseOverClose)) tabToClose = tab;
				else if (leftMouseDown) tabToOpen = tab;
			}

			bool newTabButtonPressed = UI.Button(newChipButtonText, ActiveUITheme.ChipButton, topLeft, new Vector2(NewTabButtonWidth - spacing, Height - spacing), true, false, false, Anchor.TopLeft, ignoreInputs: ignoreInputs && !InputHelper.IsMouseDownThisFrame(MouseButton.Left));

			if (newTabButtonPressed) project.OpenBlankChipInTab();
			else if (tabToOpen != null) project.ActivateTab(tabToOpen);
			else if (tabToClose != null) CloseTab(project, tabToClose);

			bool IsMouseOver(Bounds2D bounds) => UI.MouseInsideBounds(bounds) && !ContextMenu.HasFocus() && (!ignoreInputs || InputHelper.IsMouseDownThisFrame(MouseButton.Left));
		}

		// Close the given tab, but ask what to do with unsaved changes first
		public static void CloseTab(Project project, ChipTab tab)
		{
			project.controller.CancelEverything();
			DevChipInstance[] unsavedChips = project.GetUnsavedChips(tab);

			if (unsavedChips.Length == 0)
			{
				project.CloseTab(tab);
				return;
			}

			project.ActivateTab(tab); // show the player what this is about
			UnsavedChangesPopup.OpenPopup(UnsavedChangesPopup.DescribeUnsavedChips(unsavedChips), SaveAndClose, () => project.CloseTab(tab));

			void SaveAndClose()
			{
				while (true)
				{
					if (project.CanEditViewedChip && project.ActiveChipHasUnsavedChanges())
					{
						// New chips need a name first
						if (!project.ChipHasBeenSavedBefore)
						{
							UIDrawer.SetActiveMenu(UIDrawer.MenuType.ChipSave);
							return;
						}

						project.SaveViewedChip();
					}

					if (!project.IsLookingInside) break;
					project.ReturnToPreviousViewedChip();
				}

				project.CloseTab(tab);
			}
		}

		public static Vector2 GetCloseButtonCentre(int index) => GetCloseButtonBounds(index).Centre;

		static Bounds2D GetCloseButtonBounds(int index)
		{
			Bounds2D bounds = tabBounds[index];
			return new Bounds2D(new Vector2(bounds.Right - closeButtonWidth, bounds.Bottom), bounds.Max);
		}

		static void DrawCross(Vector2 centre, float size, Color col)
		{
			const float thickness = 0.1f;
			Vector2 diagonal = Vector2.one * size;
			Vector2 otherDiagonal = new(size, -size);
			UI.DrawLine(centre - diagonal, centre + diagonal, thickness, col);
			UI.DrawLine(centre - otherDiagonal, centre + otherDiagonal, thickness, col);
		}

		static string GetName(Project project, ChipTab tab)
		{
			string name = tab.RootChip.ChipName;
			if (!string.IsNullOrEmpty(name)) return name;

			int number = project.Tabs.TakeWhile(t => t != tab).Count(t => string.IsNullOrEmpty(t.RootChip.ChipName)) + 1;
			return number == 1 ? "New chip" : "New chip " + number;
		}

		// If there isn't enough space for all tabs, then only the widest ones are made narrower
		static float CalculateMaxTabWidth(float availableWidth)
		{
			float[] widths = displayedNames.Select(n => n.TabWidth).OrderBy(w => w).ToArray();

			for (int i = 0; i < widths.Length; i++)
			{
				float maxWidth = availableWidth / (widths.Length - i);
				if (widths[i] > maxWidth) return maxWidth;
				availableWidth -= widths[i];
			}

			return float.MaxValue;
		}

		// Name of a chip, shortened if there's not enough space for it
		struct DisplayedName
		{
			string fullName;
			float maxWidth;
			public string Text { get; private set; }
			public float TabWidth { get; private set; } // how wide the tab should be for the name to fit

			public void SetName(string name)
			{
				if (name == fullName) return;
				fullName = name;
				Text = name;
				maxWidth = float.MaxValue;
				TabWidth = textPad + markWidth + CalculateWidth(name) + closeButtonWidth + 0.1f;
			}

			public void SetMaxWidth(float width)
			{
				if (Mathf.Abs(width - maxWidth) < 0.01f) return;
				maxWidth = width;
				Text = fullName;

				for (int length = fullName.Length - 1; length > 0 && CalculateWidth(Text) > width; length--)
				{
					Text = fullName.Substring(0, length).TrimEnd() + ellipsis;
				}
			}

			static float CalculateWidth(string text) => UI.CalculateTextSize(text, ActiveUITheme.FontSizeRegular, ActiveUITheme.FontRegular).x;
		}
	}
}
