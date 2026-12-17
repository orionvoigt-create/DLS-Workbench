using System;
using System.Linq;
using DLS.Game;
using DLS.SaveSystem;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;

namespace DLS.Graphics
{
	// Menu for turning the selected parts into a new chip
	public static class MakeChipMenu
	{
		const float Width = 52;
		const int MaxCharsPerLine = 46;
		const int MaxLines = 6; // for each list of pins

		static readonly UIHandle ID_NameField = new("MakeChipMenu_NameField");
		static readonly Func<string, bool> validateName = ChipSaveMenu.ValidateChipNameInput;

		static ChipMaker maker;
		static Action<string> onConfirm;

		public static void Open(ChipMaker maker, Action<string> onConfirm)
		{
			MakeChipMenu.maker = maker;
			MakeChipMenu.onConfirm = onConfirm;
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.MakeChip);
		}

		public static void OnMenuOpened() => UI.GetInputFieldState(ID_NameField).ClearText();

		public static void DrawMenu()
		{
			const float spacing = 0.8f;
			DrawSettings.UIThemeDLS theme = DrawSettings.ActiveUITheme;
			Color labelColour = new(1, 1, 1, 0.5f);

			MenuHelper.DrawBackgroundOverlay();
			Draw.ID panelID = UI.ReservePanel();

			using (UI.BeginBoundsScope(true))
			{
				Vector2 topLeft = new(UI.Centre.x - Width / 2, UI.Height * 0.8f);

				DrawLine("MAKE A NEW CHIP FROM " + (maker.PartCount == 1 ? "1 PART" : maker.PartCount + " PARTS"), labelColour);
				topLeft.y -= spacing / 2;

				InputFieldState nameField = UI.InputField(ID_NameField, theme.ChipNameInputField, topLeft, new Vector2(Width, DrawSettings.ButtonHeight * 1.6f), "Name", Anchor.TopLeft, 1, validateName, true);
				topLeft = UI.PrevBounds.BottomLeft + Vector2.down * spacing;

				string name = nameField.text.Trim();
				bool isNameUsed = Project.ActiveProject.chipLibrary.HasChip(name) || DLS.Description.ChipDescription.NameMatch(Project.ActiveProject.ActiveDevChipName, name);
				bool isValid = SaveUtils.ValidFileName(name) && !string.IsNullOrWhiteSpace(name) && !isNameUsed;
				if (isNameUsed && name.Length > 0) DrawLine("There is already a chip with this name", new Color(1, 0.45f, 0.4f));

				topLeft.y -= spacing / 2;
				DrawPins("Inputs", maker.Pins.Where(p => p.IsInput && !p.IsTwoWay).ToArray());
				DrawPins("Outputs", maker.Pins.Where(p => !p.IsInput).ToArray());
				DrawPins("Two-way", maker.Pins.Where(p => p.IsTwoWay).ToArray());
				if (maker.Pins.Count == 0) DrawLine("No inputs or outputs", Color.white);
				topLeft.y -= spacing / 2;

				if (maker.UnconnectedPinCount > 0)
				{
					string text = $"UNCONNECTED PINS ({maker.UnconnectedPinCount}): {(maker.IncludeUnconnectedPins ? "INCLUDED" : "LEFT OUT")}";

					if (UI.Button(text, theme.ButtonTheme, topLeft, new Vector2(Width, DrawSettings.ButtonHeight), true, false, false, Anchor.TopLeft))
					{
						maker.IncludeUnconnectedPins = !maker.IncludeUnconnectedPins;
						maker.UpdatePins();
					}

					topLeft = UI.PrevBounds.BottomLeft + Vector2.down * spacing;
				}

				int button = MenuHelper.DrawButtonPair("CANCEL", "MAKE CHIP", topLeft, Width, false, true, isValid);
				MenuHelper.DrawReservedMenuPanel(panelID, UI.GetCurrentBoundsScope());

				if (button == 0 || KeyboardShortcuts.CancelShortcutTriggered) UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
				else if (isValid && (button == 1 || KeyboardShortcuts.ConfirmShortcutTriggered))
				{
					UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
					onConfirm(name);
				}

				void DrawPins(string label, ChipMaker.Pin[] pins)
				{
					if (pins.Length == 0) return;
					string names = string.Join(",  ", pins.Select(p => p.Name));
					string[] lines = UI.LineBreakByCharCount(names, MaxCharsPerLine).TrimEnd().Split('\n');
					if (lines.Length > MaxLines) lines = lines.Take(MaxLines - 1).Append("...").ToArray();

					float labelTop = topLeft.y;
					DrawLine(label, labelColour);
					topLeft.y = labelTop;
					foreach (string line in lines) DrawLine(line, Color.white, 10);
					topLeft.y -= spacing / 4;
				}

				void DrawLine(string text, Color colour, float indent = 0)
				{
					MenuHelper.DrawText(text, topLeft + Vector2.right * (indent + 0.5f), Anchor.TopLeft, colour);
					topLeft.y -= theme.FontSizeRegular * 1.5f;
				}
			}
		}
	}
}
