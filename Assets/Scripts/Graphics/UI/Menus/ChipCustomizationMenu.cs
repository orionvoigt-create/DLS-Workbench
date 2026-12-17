using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Game;
using Seb.Helpers;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;

namespace DLS.Graphics
{
	public static class ChipCustomizationMenu
	{
		static readonly string[] nameDisplayOptions =
		{
			"Name: Middle",
			"Name: Top",
			"Name: Hidden"
		};

		// Note: order corresponds to PinLabelMode enum (excluding the first value, since that's not an option)
		static readonly string[] pinLabelOptions =
		{
			"Pins: Labels",
			"Pins: Numbers",
			"Pins: Popup"
		};

		// Note: order corresponds to ChipShape enum
		static readonly string[] shapeOptions =
		{
			"Shape: Box",
			"Shape: AND",
			"Shape: NAND",
			"Shape: OR",
			"Shape: NOR",
			"Shape: XOR",
			"Shape: XNOR",
			"Shape: NOT",
			"Shape: Buffer"
		};

		// ---- State ----
		static Vector2 sizeOfBox; // size that the chip had before a symbol was chosen
		static SubChipInstance[] subChipsWithDisplays;
		static string displayLabelString;
		static string colHexCodeString;

		static readonly UIHandle ID_DisplaysScrollView = new("CustomizeMenu_DisplaysScroll");
		static readonly UIHandle ID_ColourPicker = new("CustomizeMenu_ChipCol");
		static readonly UIHandle ID_ColourHexInput = new("CustomizeMenu_ChipColHexInput");
		static readonly UIHandle ID_NameDisplayOptions = new("CustomizeMenu_NameDisplayOptions");
		static readonly UIHandle ID_ShapeOptions = new("CustomizeMenu_ShapeOptions");
		static readonly UIHandle ID_PinLabelOptions = new("CustomizeMenu_PinLabelOptions");
		static readonly UIHandle ID_PinNameInput = new("CustomizeMenu_PinNameInput");
		static PinInstance pinBeingRenamed;
		static readonly UI.ScrollViewDrawElementFunc drawDisplayScrollEntry = DrawDisplayScroll;
		static readonly Func<string, bool> hexStringInputValidator = ValidateHexStringInput;

		public static bool IsRenamingPin => pinBeingRenamed != null && UI.GetInputFieldState(ID_PinNameInput).focused;

		public static void OnMenuOpened()
		{
			DevChipInstance chip = Project.ActiveProject.ViewedChip;
			subChipsWithDisplays = chip.GetSubchips().Where(c => c.Description.HasDisplay()).OrderBy(c => c.Position.x).ThenBy(c => c.Position.y).ToArray();
			CustomizationSceneDrawer.OnCustomizationMenuOpened();
			displayLabelString = $"DISPLAYS ({subChipsWithDisplays.Length}):";

			InitUIFromChipDescription();
		}

		public static void DrawMenu()
		{
			// Don't draw menu when placing display
			if (CustomizationSceneDrawer.IsPlacingDisplay) return;

			// Pin popup is drawn on top of this menu, and has to be closed before anything else can be clicked on
			bool pinPopupOpen = PinEditMenu.CustomizePopupIsOpen;
			if (pinPopupOpen && !PinEditMenu.MouseIsOverMenu) InputHelper.ConsumeMouseButtonDownEvent(MouseButton.Left);

			using (UI.BeginDisabledScope(pinPopupOpen))
			{
				DrawMainMenu();
			}

			if (pinPopupOpen)
			{
				UI.StartNewLayer();
				PinEditMenu.DrawMenu();
			}
		}

		public static void OpenPinEditPopup(SubChipInstance chip, PinInstance pin)
		{
			// Make sure that the popup is the only thing receiving keyboard input
			CustomizationSceneDrawer.ClearPinSelection();
			UI.GetInputFieldState(ID_PinNameInput).SetFocus(false);
			UI.GetInputFieldState(ID_ColourHexInput).SetFocus(false);

			PinEditMenu.OpenCustomizePopup(chip, pin);
		}

		static void DrawMainMenu()
		{
			const float width = 20;
			const float pad = UILayoutHelper.DefaultSpacing;
			const float pw = width - pad * 2;

			DrawSettings.UIThemeDLS theme = DrawSettings.ActiveUITheme;
			UI.DrawPanel(UI.TopLeft, new Vector2(width, UI.Height), theme.MenuPanelCol, Anchor.TopLeft);

			// ---- Cancel/confirm buttons ----
			int cancelConfirmButtonIndex = MenuHelper.DrawButtonPair("CANCEL", "CONFIRM", UI.TopLeft + Vector2.down * pad, pw, false);

			// ---- Shape UI ----
			ChipShape shape = (ChipShape)UI.WheelSelector(ID_ShapeOptions, shapeOptions, NextPos(), new Vector2(pw, DrawSettings.ButtonHeight), theme.OptionsWheel, Anchor.TopLeft);
			if (shape != ChipSaveMenu.ActiveCustomizeDescription.Shape) SetShape(ChipSaveMenu.ActiveCustomizeChip, shape);
			bool isBox = shape == ChipShape.Box; // (symbols don't have any text on them)

			// ---- Chip name UI ----
			int nameDisplayMode = UI.WheelSelector(ID_NameDisplayOptions, nameDisplayOptions, NextPos(), new Vector2(pw, DrawSettings.ButtonHeight), theme.OptionsWheel, Anchor.TopLeft, enabled: isBox);
			if (nameDisplayMode != (int)ChipSaveMenu.ActiveCustomizeDescription.NameLocation)
			{
				ChipSaveMenu.ActiveCustomizeDescription.NameLocation = (NameDisplayLocation)nameDisplayMode;
				ApplyPinChanges(ChipSaveMenu.ActiveCustomizeChip);
			}

			// ---- Chip colour UI ----
			Color newCol = UI.DrawColourPicker(ID_ColourPicker, NextPos(), pw, Anchor.TopLeft);
			InputFieldTheme inputTheme = MenuHelper.Theme.ChipNameInputField;
			inputTheme.fontSize = MenuHelper.Theme.FontSizeRegular;

			InputFieldState hexColInput = UI.InputField(ID_ColourHexInput, inputTheme, NextPos(), new Vector2(pw, DrawSettings.ButtonHeight), "#", Anchor.TopLeft, 1, hexStringInputValidator);

			if (newCol != ChipSaveMenu.ActiveCustomizeDescription.Colour)
			{
				ChipSaveMenu.ActiveCustomizeDescription.Colour = newCol;
				UpdateChipColHexStringFromColour(newCol);
			}
			else if (colHexCodeString != hexColInput.text)
			{
				UpdateChipColFromHexString(hexColInput.text);
			}

			// ---- Pins UI ----
			Color labelCol = ColHelper.Darken(theme.MenuPanelCol, 0.01f);
			DrawPinsUI(inputTheme);

			// ---- Displays UI ----
			Vector2 labelPos = NextPos(1);
			UI.TextWithBackground(labelPos, new Vector2(pw, DrawSettings.ButtonHeight), Anchor.TopLeft, displayLabelString, theme.FontBold, theme.FontSizeRegular, Color.white, labelCol);

			const float scrollViewHeight = 6.4f;
			float scrollViewSpacing = UILayoutHelper.DefaultSpacing;
			UI.DrawScrollView(ID_DisplaysScrollView, NextPos(), new Vector2(pw, scrollViewHeight), scrollViewSpacing, Anchor.TopLeft, theme.ScrollTheme, drawDisplayScrollEntry, subChipsWithDisplays.Length);

			void DrawPinsUI(InputFieldTheme nameInputTheme)
			{
				SubChipInstance chip = ChipSaveMenu.ActiveCustomizeChip;

				UI.TextWithBackground(NextPos(1), new Vector2(pw, DrawSettings.ButtonHeight), Anchor.TopLeft, "PINS:", theme.FontBold, theme.FontSizeRegular, Color.white, labelCol);

				PinLabelMode pinLabelMode = (PinLabelMode)(1 + UI.WheelSelector(ID_PinLabelOptions, pinLabelOptions, NextPos(), new Vector2(pw, DrawSettings.ButtonHeight), theme.OptionsWheel, Anchor.TopLeft, enabled: isBox));
				if (pinLabelMode != chip.Description.PinLabels)
				{
					chip.Description.PinLabels = pinLabelMode;
					ApplyPinChanges(chip);
				}

				// Name of selected pin
				PinInstance selectedPin = CustomizationSceneDrawer.SelectedPin;
				InputFieldState nameInput = UI.GetInputFieldState(ID_PinNameInput);

				if (selectedPin != pinBeingRenamed)
				{
					pinBeingRenamed = selectedPin;
					nameInput.SetText(selectedPin == null ? string.Empty : selectedPin.Name, selectedPin != null);
					if (selectedPin == null) nameInput.SetFocus(false);
					else
					{
						nameInput.SelectAll();
						UI.GetInputFieldState(ID_ColourHexInput).SetFocus(false);
					}
				}

				if (selectedPin == null)
				{
					UI.TextWithBackground(NextPos(), new Vector2(pw, DrawSettings.ButtonHeight), Anchor.TopLeft, "Click or drag a pin", theme.FontRegular, theme.FontSizeRegular, Color.gray, labelCol);
					MenuHelper.DrawTextStyleButtons(nameInput, NextPos(), new Vector2(pw, DrawSettings.ButtonHeight), false, false);
				}
				else
				{
					UI.InputField(ID_PinNameInput, nameInputTheme, NextPos(), new Vector2(pw, DrawSettings.ButtonHeight), "Pin name", Anchor.TopLeft, 1, PinEditMenu.ValidatePinNameInput, allowStyles: true);
					MenuHelper.DrawTextStyleButtons(nameInput, NextPos(), new Vector2(pw, DrawSettings.ButtonHeight), false);

					if (nameInput.text != selectedPin.Name)
					{
						int pinIndex = Array.IndexOf(chip.AllPins, selectedPin);
						PinDescription pinDesc = PinLayoutHelper.GetPin(chip.Description, pinIndex);
						pinDesc.Name = nameInput.text;
						PinLayoutHelper.SetPin(chip.Description, pinIndex, pinDesc);
						ApplyPinChanges(chip);
					}
				}

				if (UI.Button("RESET PIN LAYOUT", theme.ButtonTheme, NextPos(), new Vector2(pw, DrawSettings.ButtonHeight), PinLayoutHelper.HasCustomLayout(chip.Description), false, false, Anchor.TopLeft))
				{
					PinLayoutHelper.ResetLayout(chip.Description);
					ApplyPinChanges(chip);
				}
			}

			Vector2 NextPos(float extraPadding = 0)
			{
				return UI.PrevBounds.BottomLeft + Vector2.down * (pad + extraPadding);
			}

			// Cancel
			if (cancelConfirmButtonIndex == 0)
			{
				RevertChanges();
				UIDrawer.SetActiveMenu(UIDrawer.MenuType.ChipSave);
			}
			// Confirm
			else if (cancelConfirmButtonIndex == 1)
			{
				UpdateCustomizeDescription();
				UIDrawer.SetActiveMenu(UIDrawer.MenuType.ChipSave);
			}
		}

		static void DrawDisplayScroll(Vector2 pos, float width, int i, bool isLayoutPass)
		{
			DrawSettings.UIThemeDLS theme = DrawSettings.ActiveUITheme;

			SubChipInstance subChip = subChipsWithDisplays[i];
			ChipDescription chipDesc = subChip.Description;
			string label = subChip.Label;
			string displayName = string.IsNullOrWhiteSpace(label) ? chipDesc.Name : label;

			// Don't allow adding same display multiple times
			bool enabled = CustomizationSceneDrawer.SelectedDisplay == null || subChip.ID != CustomizationSceneDrawer.SelectedDisplay.Desc.SubChipID; // display is removed from list when selected, so check manually here
			foreach (DisplayInstance d in ChipSaveMenu.ActiveCustomizeChip.Displays)
			{
				if (d.Desc.SubChipID == subChip.ID)
				{
					enabled = false;
					break;
				}
			}

			// Display selected, start placement
			if (UI.Button(displayName, theme.ButtonTheme, pos, new Vector2(width, 0), enabled, false, true, Anchor.TopLeft))
			{
				SubChipDescription subChipDesc = new(chipDesc.Name, subChipsWithDisplays[i].ID, string.Empty, Vector2.zero, null);
				SubChipInstance instance = new(chipDesc, subChipDesc);
				CustomizationSceneDrawer.StartPlacingDisplay(instance);
			}
		}

		public static void ApplyPinChanges(SubChipInstance chip)
		{
			// Enlarge chip if needed to fit the labels
			chip.Description.Size = Vector2.Max(chip.Description.Size, chip.MinSize);
			chip.UpdatePinLayout();
		}

		static void SetShape(SubChipInstance chip, ChipShape shape)
		{
			ChipDescription desc = chip.Description;
			if (desc.Shape == ChipShape.Box) sizeOfBox = desc.Size;

			desc.Shape = shape;
			desc.Size = shape == ChipShape.Box ? Vector2.Max(sizeOfBox, chip.MinSize) : chip.MinSize;
			chip.UpdatePinLayout();
		}

		static void RevertChanges()
		{
			ChipSaveMenu.RevertCustomizationStateToBeforeEnteringCustomizeMenu();
			InitUIFromChipDescription();
		}

		static void InitUIFromChipDescription()
		{
			// Init col picker to chip colour
			ColourPickerState chipColourPickerState = UI.GetColourPickerState(ID_ColourPicker);
			Color.RGBToHSV(ChipSaveMenu.ActiveCustomizeDescription.Colour, out chipColourPickerState.hue, out chipColourPickerState.sat, out chipColourPickerState.val);
			UpdateChipColHexStringFromColour(chipColourPickerState.GetRGB());

			// Init name display mode
			WheelSelectorState nameDisplayWheelState = UI.GetWheelSelectorState(ID_NameDisplayOptions);
			nameDisplayWheelState.index = (int)ChipSaveMenu.ActiveCustomizeDescription.NameLocation;

			UI.GetWheelSelectorState(ID_ShapeOptions).index = (int)ChipSaveMenu.ActiveCustomizeDescription.Shape;
			sizeOfBox = Vector2.zero;

			// Init pin settings
			UI.GetWheelSelectorState(ID_PinLabelOptions).index = (int)ChipSaveMenu.ActiveCustomizeDescription.PinLabels - 1;
			CustomizationSceneDrawer.ClearPinSelection();
			pinBeingRenamed = null;
		}

		static void UpdateCustomizeDescription()
		{
			List<DisplayInstance> displays = ChipSaveMenu.ActiveCustomizeChip.Displays;
			ChipSaveMenu.ActiveCustomizeDescription.Displays = displays.Select(s => s.Desc).ToArray();
		}

		static void UpdateChipColHexStringFromColour(Color col)
		{
			int colInt = (byte)(col.r * 255) << 16 | (byte)(col.g * 255) << 8 | (byte)(col.b * 255);
			colHexCodeString = "#" + $"{colInt:X6}";
			UI.GetInputFieldState(ID_ColourHexInput).SetText(colHexCodeString, false);
		}

		static void UpdateChipColFromHexString(string hexString)
		{
			colHexCodeString = hexString;
			hexString = hexString.Replace("#", "");
			hexString = hexString.PadRight(6, '0');

			if (ColHelper.TryParseHexCode(hexString, out Color col))
			{
				UI.GetColourPickerState(ID_ColourPicker).SetRGB(col);
				ChipSaveMenu.ActiveCustomizeDescription.Colour = col;
			}
		}

		static bool ValidateHexStringInput(string text)
		{
			if (string.IsNullOrWhiteSpace(text)) return true;

			int numHexDigits = 0;

			for (int i = 0; i < text.Length; i++)
			{
				if (i == 0 && text[i] == '#') continue;

				if (Uri.IsHexDigit(text[i]))
				{
					numHexDigits++;
				}
				else return false;
			}

			return numHexDigits <= 6;
		}
	}
}