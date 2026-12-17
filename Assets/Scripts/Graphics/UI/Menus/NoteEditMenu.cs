using System;
using DLS.Description;
using DLS.Game;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;

namespace DLS.Graphics
{
	// Menu for typing a note, or the title of an area
	public static class NoteEditMenu
	{
		const int MaxLength = 400;
		const char LineBreakChar = '¶'; // line breaks are displayed like this while typing
		const int MaxPreviewLines = 6;
		const float Width = 52;

		static readonly UIHandle ID_TextField = new("NoteEditMenu_TextField");
		static readonly NoteColour[] colours = (NoteColour[])Enum.GetValues(typeof(NoteColour));
		static readonly NoteTextSize[] textSizes = (NoteTextSize[])Enum.GetValues(typeof(NoteTextSize));
		static readonly Func<string, bool> validateInput = text => text.Length <= MaxLength;

		static NoteDescription note;
		static Action<NoteDescription> onConfirm;

		public static void Open(NoteDescription note, Action<NoteDescription> onConfirm)
		{
			NoteEditMenu.note = note;
			NoteEditMenu.onConfirm = onConfirm;
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.NoteEdit);
		}

		public static void OnMenuOpened()
		{
			InputFieldState inputField = UI.GetInputFieldState(ID_TextField);
			inputField.SetText((note.Text ?? string.Empty).Replace('\n', LineBreakChar));
			inputField.SelectAll();
		}

		public static void DrawMenu()
		{
			const float spacing = 0.8f;
			DrawSettings.UIThemeDLS theme = DrawSettings.ActiveUITheme;

			MenuHelper.DrawBackgroundOverlay();
			Draw.ID panelID = UI.ReservePanel();

			using (UI.BeginBoundsScope(true))
			{
				Vector2 topLeft = new(UI.Centre.x - Width / 2, UI.Height * 0.8f);

				// Text
				Vector2 inputFieldSize = new(Width, DrawSettings.ButtonHeight * 1.6f);
				InputFieldState inputField = UI.InputField(ID_TextField, theme.ChipNameInputField, topLeft, inputFieldSize, note.IsArea ? "Title" : "Text", Anchor.TopLeft, 1, validateInput, true, true);
				topLeft = UI.PrevBounds.BottomLeft + Vector2.down * spacing;

				MenuHelper.DrawTextStyleButtons(inputField, topLeft, new Vector2(Width, DrawSettings.ButtonHeight), true);
				topLeft = UI.PrevBounds.BottomLeft + Vector2.down * spacing;

				if (!note.IsArea)
				{
					bool addLine = UI.Button("NEW LINE (SHIFT+ENTER)", theme.ButtonTheme, topLeft, new Vector2(Width, DrawSettings.ButtonHeight), true, false, false, Anchor.TopLeft);
					topLeft = UI.PrevBounds.BottomLeft + Vector2.down * spacing;
					if (addLine || (InputHelper.ShiftIsHeld && KeyboardShortcuts.ConfirmShortcutTriggered)) inputField.TryInsertText(LineBreakChar.ToString(), validateInput);
				}

				note.Text = inputField.text.Replace(LineBreakChar, '\n').TrimEnd();

				// Colour and size
				for (int i = 0; i < colours.Length; i++)
				{
					if (DrawOption(colours[i].ToString().ToUpper(), i, colours.Length, note.Colour == colours[i], NoteDrawer.GetColour(colours[i]))) note.Colour = colours[i];
				}

				topLeft.y = UI.PrevBounds.Bottom - spacing;

				for (int i = 0; i < textSizes.Length; i++)
				{
					if (DrawOption(textSizes[i].ToString().ToUpper(), i, textSizes.Length, note.TextSize == textSizes[i], null)) note.TextSize = textSizes[i];
				}

				topLeft.y = UI.PrevBounds.Bottom - spacing;

				// Long text doesn't fit into the input field
				if (!note.IsArea) DrawPreview();

				MenuHelper.CancelConfirmResult result = MenuHelper.DrawCancelConfirmButtons(topLeft, Width, false, false);
				MenuHelper.DrawReservedMenuPanel(panelID, UI.GetCurrentBoundsScope());

				if (KeyboardShortcuts.CancelShortcutTriggered || result == MenuHelper.CancelConfirmResult.Cancel) UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
				else if ((KeyboardShortcuts.ConfirmShortcutTriggered && !InputHelper.ShiftIsHeld) || result == MenuHelper.CancelConfirmResult.Confirm)
				{
					UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
					onConfirm(note);
				}

				void DrawPreview()
				{
					const int maxCharsPerLine = 48;
					string[] lines = NoteInstance.BreakLines(note.Text, maxCharsPerLine).Split('\n');
					if (lines.Length > MaxPreviewLines) lines = lines[..MaxPreviewLines];
					string text = string.Join("\n", lines);

					Vector2 size = new(Width, 2 + theme.FontSizeRegular * 1.35f * lines.Length);
					Color colour = NoteDrawer.GetColour(note.Colour);
					UI.DrawPanel(topLeft, size, Color.Lerp(Color.black, colour, 0.2f), Anchor.TopLeft);
					Bounds2D previewBounds = UI.PrevBounds;
					MenuHelper.DrawText(text, previewBounds.TopLeft + new Vector2(1, -1), Anchor.TopLeft, Color.Lerp(colour, Color.white, 0.55f), true);
					topLeft = previewBounds.BottomLeft + Vector2.down * spacing;
				}

				bool DrawOption(string text, int index, int count, bool isActive, Color? colour)
				{
					const float gap = 0.4f;
					float buttonWidth = (Width - gap * (count - 1)) / count;
					ButtonTheme buttonTheme = isActive ? theme.ChipLibraryChipToggleOn : theme.ButtonTheme;

					if (colour != null)
					{
						buttonTheme.buttonCols.normal = Color.Lerp(Color.black, colour.Value, isActive ? 1 : 0.4f);
						buttonTheme.buttonCols.hover = Color.Lerp(Color.black, colour.Value, isActive ? 1 : 0.6f);
						buttonTheme.buttonCols.pressed = colour.Value;
						buttonTheme.textCols.normal = buttonTheme.textCols.hover = buttonTheme.textCols.pressed = isActive ? Color.black : Color.white;
						buttonTheme.fontSize *= 0.85f;
					}

					return UI.Button(text, buttonTheme, topLeft + Vector2.right * (index * (buttonWidth + gap)), new Vector2(buttonWidth, DrawSettings.ButtonHeight), true, false, false, Anchor.TopLeft);
				}
			}
		}
	}
}
