using System;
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
	// Panel on the left side of the screen with the menu, a search box, the bars of starred chips, and the whole library
	public static class PartsPanel
	{
		public const float DefaultWidth = 20;
		public const float MinWidth = 12;
		public const float MaxWidth = 36;
		public const float HiddenWidth = 1.6f;
		public const string AllTabName = "All";

		const float Pad = 0.4f;
		const float HeaderHeight = 2.4f;
		const float SearchHeight = 2.2f;
		const float TabHeight = 2;
		const float RowHeight = 2;
		const float RowIndent = 1.25f;
		const int MaxIndentLevel = 6;
		const float EdgeGrabWidth = 0.6f;
		const string HideText = "\u00ab"; // «
		const string ShowText = "\u00bb"; // »
		public const string HiddenMenuText = "\u2261"; // ≡ (menu button while the panel is hidden)

		static readonly UIHandle ID_Search = new("PartsPanel_Search");
		static readonly UIHandle ID_Scroll = new("PartsPanel_Scroll");
		static readonly Color edgeHoverCol = new(1, 1, 1, 0.25f);
		static readonly Color reasonTextCol = new(1, 0.8f, 0.35f);

		// ---- State ----
		public static bool ShowingAll { get; private set; }
		public static string HoveredChip { get; private set; }
		public static bool IsMouseOver { get; private set; }
		public static Vector2 SearchBoxCentre { get; private set; }
		public static float ListTop { get; private set; } // (in UI units)
		static readonly HashSet<string> openFolders = new(StringComparer.OrdinalIgnoreCase);
		static List<PartsPanelItems.Row> rows = new();
		static Project drawnProject;
		static bool ignoreInputs;
		static bool isScrolling;
		static bool isResizing;
		static bool isDraggingChipOut;
		static int lastDrawFrame = -1;
		static Bounds2D hoveredRowBounds;
		static PinoutDiagram hoverDiagram;
		static string hoverDiagramName;
		static Bounds2D panelBounds;

		public static bool WasDrawn => lastDrawFrame == Time.frameCount;
		public static bool IsTyping => UI.GetInputFieldState(ID_Search).focused;
		public static bool IsHidden(Project project) => project.description.Prefs_PartsPanelHidden;

		public static float GetWidth(Project project)
		{
			if (IsHidden(project)) return HiddenWidth;
			float width = project.description.Prefs_PartsPanelWidth;
			return width <= 0 ? DefaultWidth : Mathf.Clamp(width, MinWidth, MaxWidth);
		}

		public static Vector2 HideButtonCentre(Project project)
		{
			float top = UI.Width * 9 / 16f - UIDrawer.GetTopBarHeight(project);
			float x = IsHidden(project) ? HiddenWidth / 2 : GetWidth(project) - Pad - HeaderHeight / 2;
			return new Vector2(x, top - Pad - HeaderHeight / 2);
		}

		// Why a chip can't be placed in the chip that's being shown (null if it can)
		public static string GetDisabledReason(Project project, string chipName)
		{
			if (!project.CanEditViewedChip) return "You're only viewing this chip. Press Edit to change it.";
			if (project.ViewedChip.CanAddSubchip(chipName)) return null;
			return ChipDescription.NameMatch(chipName, project.ViewedChip.ChipName) ? "A chip can't go inside of itself." : "It contains the chip you're editing.";
		}

		public static void ShowBar(Project project, int index)
		{
			ShowingAll = false;
			StarredBars.Show(ref project.description, index);
			project.SaveCurrentProjectDescription();
		}

		public static void Draw(Project project, bool inOtherMenu)
		{
			drawnProject = project;
			lastDrawFrame = Time.frameCount;
			HoveredChip = null;
			UIThemeDLS theme = ActiveUITheme;
			float top = UI.Height - UIDrawer.GetTopBarHeight(project);
			float width = GetWidth(project);
			ignoreInputs = inOtherMenu || ContextMenu.HasFocus() || InputHelper.IsMouseHeld(MouseButton.Middle) || isResizing;

			panelBounds = new Bounds2D(Vector2.zero, new Vector2(width, top));
			UI.DrawPanel(panelBounds, theme.StarredBarCol);
			IsMouseOver = UI.MouseInsideBounds(panelBounds);

			if (IsHidden(project))
			{
				Vector2 buttonSize = new(HiddenWidth - Pad, HeaderHeight);
				if (UI.Button(ShowText, theme.ChipButton, new Vector2(HiddenWidth / 2, top - Pad), buttonSize, true, false, false, Anchor.CentreTop, ignoreInputs: ignoreInputs)) SetHidden(project, false);
				if (UI.Button(HiddenMenuText, theme.MenuButtonTheme, UI.PrevBounds.CentreBottom + Vector2.down * Pad, buttonSize, !inOtherMenu, false, false, Anchor.CentreTop, ignoreInputs: ignoreInputs)) BottomBarUI.ToggleMenu();
				BottomBarUI.MenuTopLeft = UI.PrevBounds.TopRight + Vector2.right * Pad;
				return;
			}

			// ---- Menu button, and button for hiding the panel ----
			Vector2 menuPos = new(Pad, top - Pad);
			if (UI.Button("MENU", theme.MenuButtonTheme, menuPos, new Vector2(1.5f, HeaderHeight), !inOtherMenu, true, false, Anchor.TopLeft, ignoreInputs: ignoreInputs)) BottomBarUI.ToggleMenu();
			BottomBarUI.MenuTopLeft = UI.PrevBounds.BottomLeft + Vector2.down * Pad;
			if (UI.Button(HideText, theme.ChipButton, new Vector2(width - Pad, top - Pad), new Vector2(HeaderHeight, HeaderHeight), true, false, false, Anchor.TopRight, ignoreInputs: ignoreInputs)) SetHidden(project, true);

			// ---- Search ----
			Vector2 searchTopLeft = new(Pad, top - Pad * 2 - HeaderHeight);
			Vector2 searchSize = new(width - Pad * 2, SearchHeight);
			SearchBoxCentre = searchTopLeft + new Vector2(searchSize.x / 2, -searchSize.y / 2);
			InputFieldTheme searchTheme = theme.ChipNameInputField;
			searchTheme.font = theme.FontRegular;
			searchTheme.fontSize = theme.FontSizeRegular;
			searchTheme.defaultTextCol = ColHelper.MakeCol(0.4f);
			InputFieldState search = UI.InputField(ID_Search, searchTheme, searchTopLeft, searchSize, "Search", Anchor.TopLeft, 1);
			if (search.focused) HandleSearchKeys(project, search);

			// ---- Tabs: one for each bar, and one for the whole library ----
			float y = searchTopLeft.y - SearchHeight - Pad;
			float x = Pad;
			int barCount = StarredBars.Count(project.description);
			for (int i = 0; i <= barCount; i++)
			{
				bool isAll = i == barCount;
				string name = isAll ? AllTabName : StarredBars.GetName(project.description, i);
				bool isActive = isAll ? ShowingAll : !ShowingAll && i == project.description.ActiveStarredBar;
				float tabWidth = UI.CalculateTextSize(name, theme.ChipButton.fontSize, theme.ChipButton.font).x + 1.2f;
				if (x > Pad && x + tabWidth > width - Pad)
				{
					x = Pad;
					y -= TabHeight + Pad / 2;
				}

				if (UI.Button(name, isActive ? theme.MenuButtonTheme : theme.ChipButton, new Vector2(x, y), new Vector2(tabWidth, TabHeight), true, false, false, Anchor.TopLeft, ignoreInputs: ignoreInputs))
				{
					if (isAll) ShowingAll = true;
					else ShowBar(project, i);
				}

				x += tabWidth + Pad / 2;
			}

			// ---- Folders and chips ----
			y -= TabHeight + Pad;
			ListTop = y;
			rows = PartsPanelItems.GetRows(project.description, ShowingAll, search.text, openFolders);
			isScrolling = UI.GetScrollbarState(ID_Scroll).isDragging;
			UI.DrawScrollView(ID_Scroll, new Vector2(Pad, y), new Vector2(width - Pad * 2, y - Pad), UILayoutHelper.DefaultSpacing, Anchor.TopLeft, theme.ScrollTheme, DrawRow, rows.Count);

			HandleChipDragging(project);
			DrawEdgeHandle(project, width, top);
			if (HoveredChip != null && !ignoreInputs && !isDraggingChipOut)
			{
				UI.StartNewLayer();
				DrawHoverInfo(project, width);
			}
		}

		static void DrawRow(Vector2 topLeft, float width, int index, bool isLayoutOnly)
		{
			PartsPanelItems.Row row = rows[index];
			Project project = drawnProject;
			float indent = Mathf.Min(row.Depth, MaxIndentLevel) * RowIndent;
			string label = row.IsFolder ? row.Folder.GetDisplayString(CollectionHelper.GetChildren(project.description.ChipCollections, row.Folder).Count > 0, row.IsOpen) : row.Name;
			bool enabled = row.IsFolder || GetDisabledReason(project, row.Name) == null;
			ButtonTheme buttonTheme = row.IsFolder ? ActiveUITheme.ChipLibraryCollectionToggleOff : ActiveUITheme.ChipLibraryChipToggleOff;

			bool pressed = UI.Button(label, buttonTheme, topLeft + Vector2.right * indent, new Vector2(width - indent, RowHeight), enabled, false, false, Anchor.TopLeft, true, 1, ignoreInputs || isScrolling);
			if (isLayoutOnly) return;

			bool mouseOver = UI.MouseInsideBounds(UI.PrevBounds) && Seb.Vis.Draw.IsPointInsideActiveMask(InputHelper.MousePos) && !ignoreInputs && !isScrolling;
			if (mouseOver && !row.IsFolder)
			{
				HoveredChip = row.Name;
				hoveredRowBounds = UI.PrevBounds;
			}

			if (pressed)
			{
				if (row.IsFolder && row.Folder.Chips.Count > 0 && KeyboardShortcuts.TakeFirstFromCollectionModifierHeld) StartPlacing(project, row.Folder.Chips[0]);
				else if (row.IsFolder && !openFolders.Remove(row.Name)) openFolders.Add(row.Name);
				else if (!row.IsFolder) StartPlacing(project, row.Name);
			}
			else if (mouseOver && InputHelper.IsMouseDownThisFrame(MouseButton.Right))
			{
				ContextMenu.OpenPartsPanelContextMenu(row.Name, row.IsFolder);
			}
		}

		static void StartPlacing(Project project, string chipName)
		{
			if (GetDisabledReason(project, chipName) != null) return;
			project.controller.StartPlacing(project.chipLibrary.GetChipDescription(chipName));
			isDraggingChipOut = InputHelper.IsMouseHeld(MouseButton.Left);
		}

		// A chip that's dragged out of the panel is placed where the mouse is released
		static void HandleChipDragging(Project project)
		{
			if (!isDraggingChipOut) return;
			if (!InputHelper.IsMouseUpThisFrame(MouseButton.Left) && InputHelper.IsMouseHeld(MouseButton.Left)) return;

			isDraggingChipOut = false;
			if (!IsMouseOver && project.controller.IsPlacingElements) project.controller.FinishPlacingFromDrag();
		}

		static void HandleSearchKeys(Project project, InputFieldState search)
		{
			if (InputHelper.IsKeyDownThisFrame(KeyCode.Escape))
			{
				search.ClearText();
				search.SetFocus(false);
			}
			else if (InputHelper.IsKeyDownThisFrame(KeyCode.Return) || InputHelper.IsKeyDownThisFrame(KeyCode.KeypadEnter))
			{
				foreach (PartsPanelItems.Row row in PartsPanelItems.GetRows(project.description, ShowingAll, search.text, openFolders))
				{
					if (row.IsFolder || GetDisabledReason(project, row.Name) != null) continue;
					search.ClearText();
					search.SetFocus(false);
					project.controller.StartPlacing(project.chipLibrary.GetChipDescription(row.Name));
					break;
				}
			}
		}

		// The right edge of the panel can be dragged to make it wider or narrower
		static void DrawEdgeHandle(Project project, float width, float top)
		{
			Bounds2D handle = new(new Vector2(width - EdgeGrabWidth / 2, 0), new Vector2(width + EdgeGrabWidth / 2, top));
			bool mouseOver = UI.MouseInsideBounds(handle) && !ContextMenu.HasFocus();
			bool canStart = mouseOver && !ignoreInputs && !project.controller.IsPlacingOrMovingElementOrCreatingWire;

			if (canStart && InputHelper.IsMouseDownThisFrame(MouseButton.Left)) isResizing = true;
			UI.DrawPanel(handle, mouseOver || isResizing ? edgeHoverCol : Color.clear);

			if (!isResizing) return;

			project.description.Prefs_PartsPanelWidth = Mathf.Clamp(UI.ScreenToUISpace(InputHelper.MousePos).x, MinWidth, MaxWidth);
			if (!InputHelper.IsMouseHeld(MouseButton.Left))
			{
				isResizing = false;
				project.SaveCurrentProjectDescription();
			}
		}

		// Pinout of the chip under the mouse, or why it can't be used
		static void DrawHoverInfo(Project project, float panelWidth)
		{
			UIThemeDLS theme = ActiveUITheme;
			string reason = GetDisabledReason(project, HoveredChip);
			Vector2 topLeft = new(panelWidth + Pad, hoveredRowBounds.Top);

			if (reason != null)
			{
				Vector2 textSize = UI.CalculateTextSize(reason, theme.FontSizeRegular, theme.FontRegular);
				Bounds2D box = Bounds2D.CreateFromTopLeftAndSize(topLeft, textSize + new Vector2(2, 1.2f));
				UI.DrawPanel(box, theme.MenuPanelCol);
				UI.DrawText(reason, theme.FontRegular, theme.FontSizeRegular, box.Centre, Anchor.TextCentre, reasonTextCol);
				return;
			}

			if (!project.chipLibrary.TryGetChipDescription(HoveredChip, out ChipDescription desc)) return;
			if (hoverDiagram == null || hoverDiagramName != desc.Name)
			{
				hoverDiagram = new PinoutDiagram(desc);
				hoverDiagramName = desc.Name;
			}

			Vector2 size = new(22, 16);
			topLeft.y = Mathf.Clamp(topLeft.y, size.y + Pad, UI.Height - Pad);
			Bounds2D bounds = Bounds2D.CreateFromTopLeftAndSize(topLeft, size);
			UI.DrawPanel(bounds, theme.MenuPanelCol);
			hoverDiagram.DrawInArea(Bounds2D.Shrink(bounds, 1), -1, -1);
		}

		static void SetHidden(Project project, bool hidden)
		{
			project.description.Prefs_PartsPanelHidden = hidden;
			project.SaveCurrentProjectDescription();
		}

		public static void Reset()
		{
			ShowingAll = false;
			HoveredChip = null;
			IsMouseOver = false;
			isResizing = false;
			isDraggingChipOut = false;
			hoverDiagram = null;
			hoverDiagramName = null;
			openFolders.Clear();
		}
	}
}
