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
	// In the place of the tab bar while a chip has been opened with OPEN: where you are (the board › the opened chips), and at the right
	// VIEW | EDIT, SAVE (once something has been changed) and BACK.
	public static class PageBar
	{
		public const float Height = TabBar.Height;
		public const string Separator = " \u203a "; // ›
		const string ellipsis = "\u2026";
		const float spacing = 0.2f;
		const float textPad = 1;
		const float modeButtonWidth = 5.6f;
		const float backButtonWidth = 6.4f;
		const float saveButtonWidth = 6.4f;

		static readonly Color barCol = ColHelper.MakeCol(0.07f);
		static readonly Color currentModeCol = ColHelper.MakeCol(0.32f);
		static readonly Color pathCol = ColHelper.MakeCol(0.65f);
		static readonly Color editingCol = new(1, 0.8f, 0.35f);

		public static string PathText { get; private set; } = "";
		public static Bounds2D BackButtonBounds { get; private set; }
		public static Bounds2D SaveButtonBounds { get; private set; }
		static Bounds2D viewButtonBounds, editButtonBounds;
		public static Bounds2D ModeButtonBounds(bool edit) => edit ? editButtonBounds : viewButtonBounds;

		// Names from the board to the chip that's open now
		public static string FullPath(Project project) => string.Join(Separator, new[] { TabBar.GetName(project, project.BoardTab) }.Concat(project.Pages.Select(p => p.RootChip.ChipName)));

		// escapeTaken: Escape was for the bar of a chip being looked inside, drawn before this one in the same frame
		public static void Draw(Project project, float topBarHeight, bool escapeTaken = false)
		{
			UI.DrawPanel(UI.TopLeft + Vector2.down * topBarHeight, new Vector2(UI.Width, Height), barCol, Anchor.TopLeft);
			bool ignoreInputs = (ContextMenu.HasFocus() || project.controller.IsCreatingSelectionBox || InputHelper.IsMouseHeld(MouseButton.Left)) && !InputHelper.IsMouseDownThisFrame(MouseButton.Left);
			ButtonTheme theme = ActiveUITheme.ChipButton;
			bool editing = !project.IsViewingPage;
			float top = UI.Height - topBarHeight - spacing;
			Vector2 size = new(0, Height - spacing);

			// ---- At the right: BACK, then SAVE (after a change), then VIEW | EDIT ----
			float right = UI.Width - spacing;
			bool backPressed = UI.Button("BACK", theme, new Vector2(right, top), new Vector2(backButtonWidth, size.y), true, false, false, Anchor.TopRight, ignoreInputs: ignoreInputs);
			BackButtonBounds = UI.PrevBounds;
			right = BackButtonBounds.Left - spacing * 3;

			bool savePressed = false;
			SaveButtonBounds = default;
			if (editing && project.ViewedChip == project.RootChip && project.RootChip.HasUnsavedContent)
			{
				savePressed = UI.Button("SAVE", theme, new Vector2(right, top), new Vector2(saveButtonWidth, size.y), true, false, false, Anchor.TopRight, ignoreInputs: ignoreInputs);
				SaveButtonBounds = UI.PrevBounds;
				right = SaveButtonBounds.Left - spacing * 3;
			}

			bool editPressed = DrawModeButton("EDIT", editing, ref editButtonBounds);
			bool viewPressed = DrawModeButton("VIEW", !editing, ref viewButtonBounds);

			// ---- At the left: where you are (cut at the left when it's too long, since the end says which chip is open) ----
			float left = spacing + textPad;
			float maxWidth = right - spacing * 2 - left;
			string path = FullPath(project);
			float fontSize = ActiveUITheme.FontSizeRegular;
			if (UI.CalculateTextSize(path, fontSize, ActiveUITheme.FontRegular).x > maxWidth)
			{
				while (path.Length > 1 && UI.CalculateTextSize(ellipsis + path, fontSize, ActiveUITheme.FontRegular).x > maxWidth) path = path.Substring(1);
				path = ellipsis + path.TrimStart();
			}

			PathText = path;
			string currentName = project.RootChip.ChipName;
			int split = path.EndsWith(currentName) ? path.Length - currentName.Length : path.Length;
			Vector2 textPos = new(left, top - size.y / 2);
			UI.DrawText(path.Substring(0, split), ActiveUITheme.FontRegular, fontSize, textPos, Anchor.TextCentreLeft, pathCol);
			textPos.x += UI.CalculateTextSize(path.Substring(0, split), fontSize, ActiveUITheme.FontRegular).x;
			UI.DrawText(path.Substring(split), ActiveUITheme.FontBold, fontSize, textPos, Anchor.TextCentreLeft, editing ? editingCol : Color.white);

			// ---- Input (Escape is BACK in VIEW; while editing, it cancels things instead) ----
			bool escape = !editing && !escapeTaken && !project.IsLookingInside && KeyboardShortcuts.CancelShortcutTriggered && UIDrawer.ActiveMenu == UIDrawer.MenuType.None && !ContextMenu.IsOpen;
			if (backPressed || escape) project.GoBackFromPage();
			else if (savePressed) project.SaveOpenedChip();
			else if (editPressed && !editing) project.SetPageEditing(true);
			else if (viewPressed && editing) project.SetPageEditing(false);

			// The mode that's on is shown pressed in; the other one is a button
			bool DrawModeButton(string text, bool isCurrent, ref Bounds2D bounds)
			{
				Vector2 topRight = new(right, top);
				bool pressed = false;
				if (isCurrent)
				{
					bounds = Bounds2D.CreateFromTopLeftAndSize(topRight - Vector2.right * modeButtonWidth, new Vector2(modeButtonWidth, size.y));
					UI.DrawPanel(bounds, currentModeCol);
					UI.DrawText(text, ActiveUITheme.FontBold, fontSizeOf(theme), bounds.Centre, Anchor.TextCentre, text == "EDIT" ? editingCol : Color.white);
				}
				else
				{
					pressed = UI.Button(text, theme, topRight, new Vector2(modeButtonWidth, size.y), true, false, false, Anchor.TopRight, ignoreInputs: ignoreInputs);
					bounds = UI.PrevBounds;
				}

				right = bounds.Left - spacing;
				return pressed;
			}

			static float fontSizeOf(ButtonTheme t) => t.fontSize;
		}
	}
}
