using System;
using DLS.Description;
using DLS.Game;
using DLS.SaveSystem;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.Text.Rendering;
using Seb.Vis.UI;
using UnityEngine;

namespace DLS.Graphics
{
	// Menu for changing the label and number of a pin. The pin can either be an input/output pin of the circuit that's being edited,
	// or a pin on the chip in the customization view (in which case this is displayed as a popup on top of the customization menu).
	public static class PinEditMenu
	{
		const string MaxLengthPinName = "MY LONG PIN NAME";
		const string DefaultHint = "Enter another number to swap";
		const string BarHint = "Ctrl+B: bar for active low";
		const string SubscriptHint = "Ctrl+Shift+Minus: subscript";
		const string SuperscriptHint = "Ctrl+Shift+Plus: superscript";

		static readonly UIHandle ID_NameField = new("PinEditMenu_NameField");
		static readonly UIHandle ID_NumberField = new("PinEditMenu_NumberField");
		static readonly UIHandle ID_ValueDisplayMode = new("PinEditMenu_ValueDisplayMode");
		static readonly UIHandle ID_DescriptionField = new("PinEditMenu_DescriptionField");
		static readonly Func<string, bool> descriptionValidator = text => text.Length <= ChipLibraryMenu.MaxPinNotesLength;
		static bool focusDescription;

		static readonly string[] CancelConfirmButtonNames =
		{
			"CANCEL", "CONFIRM"
		};

		static readonly bool[] ButtonGroupInteractStates = { true, true };

		static readonly string[] PinDecimalDisplayOptions =
		{
			"Off",
			"Unsigned",
			"Signed",
			"HEX"
		};

		static readonly Func<string, bool> numberValidator = ValidatePinNumberInput;

		// ---- State ----
		static DevPinInstance devPin; // null if customizing
		static SubChipInstance customizeChip; // null if editing circuit
		static ChipDescription chipDesc;
		static int pinIndex;
		static int[] pinNumbers;

		static string numberFieldLabel;
		static string swapHint;
		static int swapHintNumber;
		static bool numberFieldWasFocused;
		static bool selectNumberOnMouseRelease;
		static Bounds2D menuBounds;

		// Pin on the customized chip for which the popup is currently open (null if it isn't)
		public static PinInstance CustomizePin => customizeChip?.AllPins[pinIndex];
		public static bool CustomizePopupIsOpen => customizeChip != null;
		public static bool MouseIsOverMenu => UI.MouseInsideBounds(menuBounds);

		public static void SetTargetPin(DevPinInstance devPin, bool atDescription = false)
		{
			PinEditMenu.devPin = devPin;
			customizeChip = null;
			focusDescription = atDescription;
		}

		public static void OnMenuOpened()
		{
			ChipDescription desc = DescriptionCreator.CreatePinLayoutDescription(Project.ActiveProject.ViewedChip);
			Init(desc, PinLayoutHelper.IndexOfPin(desc, devPin.ID));
			UI.GetWheelSelectorState(ID_ValueDisplayMode).index = (int)devPin.pinValueDisplayMode;

			InputFieldState descriptionField = UI.GetInputFieldState(ID_DescriptionField);
			descriptionField.SetText(devPin.Notes ?? string.Empty, false);
			descriptionField.SetFocus(focusDescription);
			if (focusDescription) UI.GetInputFieldState(ID_NameField).SetFocus(false);
			focusDescription = false;
		}

		public static void OpenCustomizePopup(SubChipInstance chip, PinInstance pin)
		{
			devPin = null;
			customizeChip = chip;
			Init(chip.Description, Array.IndexOf(chip.AllPins, pin));
		}

		public static void CloseCustomizePopup() => customizeChip = null;

		static void Init(ChipDescription desc, int index)
		{
			chipDesc = desc;
			pinIndex = index;
			pinNumbers = PinLayoutHelper.CalculatePinNumbers(PinLayoutHelper.CalculateLayout(desc));
			numberFieldLabel = pinNumbers.Length == 1 ? "Pin number" : $"Pin number (1-{pinNumbers.Length})";
			swapHintNumber = pinNumbers[pinIndex];
			swapHint = DefaultHint;
			numberFieldWasFocused = false;
			selectNumberOnMouseRelease = false;
			menuBounds = default;

			InputFieldState nameField = UI.GetInputFieldState(ID_NameField);
			nameField.SetText(PinLayoutHelper.GetPin(desc, index).Name);
			nameField.SelectAll();

			UI.GetInputFieldState(ID_NumberField).SetText(pinNumbers[index].ToString(), false);
			UI.GetInputFieldState(ID_NumberField).SetFocus(false);
		}

		public static void DrawMenu()
		{
			// The numbers next to the pins are useful for choosing a new number, so don't cover up the chip when customizing
			if (!CustomizePopupIsOpen) UI.DrawFullscreenPanel(DrawSettings.ActiveUITheme.MenuBackgroundOverlayCol);
			float spacing = 0.8f;

			DrawSettings.UIThemeDLS theme = DrawSettings.ActiveUITheme;
			InputFieldTheme inputTheme = DrawSettings.ActiveUITheme.ChipNameInputField;
			Draw.ID panelID = UI.ReservePanel();

			using (UI.BeginBoundsScope(true))
			{
				Vector2 unpaddedSize = Draw.CalculateTextBoundsSize(MaxLengthPinName, inputTheme.fontSize, inputTheme.font);
				const float padX = 2.25f;
				Vector2 inputFieldSize = unpaddedSize + new Vector2(padX, 2.25f);
				Vector2 pos = CustomizePopupIsOpen ? new Vector2(UI.Centre.x + 10, 15) : UI.Centre + Vector2.up * 5;

				UpdateInputFocus();

				// Draw name field
				InputFieldState nameField = UI.InputField(ID_NameField, inputTheme, pos, inputFieldSize, "Label", Anchor.Centre, padX / 2, ValidatePinNameInput, allowStyles: true);
				Bounds2D nameFieldBounds = UI.PrevBounds;
				Vector2 rowSize = new(nameFieldBounds.Width, DrawSettings.SelectorWheelHeight);

				// Draw buttons for styling the name
				CharStyle styleUnderMouse = MenuHelper.DrawTextStyleButtons(nameField, NextPos(), new Vector2(rowSize.x, DrawSettings.ButtonHeight), true);

				// Draw number field
				InputFieldState numberField = MenuHelper.LabeledInputField(numberFieldLabel, Color.white, NextPos(), rowSize, ID_NumberField, numberValidator, 6, true);
				bool isValidNumber = int.TryParse(numberField.text, out int newNumber) && newNumber >= 1 && newNumber <= pinNumbers.Length;

				// Draw the description (what the pin does): not while customizing, since that only arranges the pins
				if (devPin != null)
				{
					MenuHelper.DrawLeftAlignTextWithBackground("Description (what it does)", NextPos(), new Vector2(rowSize.x, 1.5f), Anchor.TopLeft, Color.white, Color.clear);
					InputFieldTheme descriptionTheme = theme.ChipNameInputField;
					descriptionTheme.fontSize *= 0.6f;
					UI.InputField(ID_DescriptionField, descriptionTheme, NextPos(), new Vector2(rowSize.x, DrawSettings.ButtonHeight), "Optional, up to " + ChipLibraryMenu.MaxPinNotesLength + " letters", Anchor.TopLeft, 1, descriptionValidator);
				}

				// Draw hint
				UpdateSwapHint(isValidNumber ? newNumber : -1);
				string hint = styleUnderMouse switch
				{
					CharStyle.Bar => BarHint,
					CharStyle.Subscript => SubscriptHint,
					CharStyle.Superscript => SuperscriptHint,
					_ => swapHint
				};

				Color hintCol = hint != swapHint || swapHint == DefaultHint ? Color.gray : DrawSettings.ActiveTheme.PinTagNumberCol;
				MenuHelper.DrawLeftAlignTextWithBackground(hint, NextPos(), new Vector2(rowSize.x, 1.5f), Anchor.TopLeft, hintCol, Color.clear);

				// Draw value display options
				if (devPin != null && devPin.BitCount != PinBitCount.Bit1)
				{
					const float wheelWidth = 15.2f;
					MenuHelper.LabeledOptionsWheel("Decimal Display", Color.white, NextPos(), rowSize, ID_ValueDisplayMode, PinDecimalDisplayOptions, wheelWidth, true);
				}

				// Draw cancel/confirm buttons
				ButtonGroupInteractStates[1] = isValidNumber;
				int buttonIndex = UI.HorizontalButtonGroup(CancelConfirmButtonNames, ButtonGroupInteractStates, theme.ButtonTheme, NextPos(), nameFieldBounds.Width, DrawSettings.DefaultButtonSpacing, 0, Anchor.TopLeft);

				menuBounds = Bounds2D.Grow(UI.GetCurrentBoundsScope(), DrawSettings.PanelUIPadding);
				MenuHelper.DrawReservedMenuPanel(panelID, UI.GetCurrentBoundsScope());

				// Keyboard shortcuts and UI input
				if (KeyboardShortcuts.CancelShortcutTriggered || buttonIndex == 0) Close();
				else if ((KeyboardShortcuts.ConfirmShortcutTriggered && isValidNumber) || buttonIndex == 1) Confirm(nameField.text, newNumber);
			}

			Vector2 NextPos() => UI.PrevBounds.BottomLeft + Vector2.down * spacing;
		}

		static void UpdateInputFocus()
		{
			InputFieldState nameField = UI.GetInputFieldState(ID_NameField);
			InputFieldState numberField = UI.GetInputFieldState(ID_NumberField);
			InputFieldState descriptionField = UI.GetInputFieldState(ID_DescriptionField);
			bool hasDescription = devPin != null;

			// Tab goes on to the next field: name, number, description
			if (InputHelper.IsKeyDownThisFrame(KeyCode.Tab))
			{
				int now = numberField.focused ? 1 : hasDescription && descriptionField.focused ? 2 : 0;
				int next = (now + 1) % (hasDescription ? 3 : 2);
				nameField.SetFocus(next == 0);
				numberField.SetFocus(next == 1);
				descriptionField.SetFocus(next == 2);
				if (next == 0) nameField.SelectAll();
			}

			// Always have one of the fields focused
			if (!nameField.focused && !numberField.focused && !(hasDescription && descriptionField.focused)) nameField.SetFocus(true);

			// Select the current number when clicking on the field, so that typing a new one replaces it
			selectNumberOnMouseRelease |= numberField.focused && !numberFieldWasFocused;
			if (selectNumberOnMouseRelease && !InputHelper.IsMouseHeld(MouseButton.Left))
			{
				selectNumberOnMouseRelease = false;
				numberField.SelectAll();
			}

			numberFieldWasFocused = numberField.focused;
		}

		// Let player know which pin will end up with the old number (note: new number is -1 if invalid)
		static void UpdateSwapHint(int newNumber)
		{
			if (newNumber == swapHintNumber) return;
			swapHintNumber = newNumber;

			if (newNumber == -1) swapHint = pinNumbers.Length == 1 ? "This chip only has one pin" : $"Enter a number from 1 to {pinNumbers.Length}";
			else if (newNumber == pinNumbers[pinIndex]) swapHint = DefaultHint;
			else
			{
				string otherName = PinLayoutHelper.GetPin(chipDesc, Array.IndexOf(pinNumbers, newNumber)).Name;
				swapHint = string.IsNullOrWhiteSpace(otherName) ? $"Swaps with pin {newNumber}" : $"Swaps with {otherName}";
			}
		}

		static void Confirm(string newName, int newNumber)
		{
			PinDescription pinDesc = PinLayoutHelper.GetPin(chipDesc, pinIndex);
			pinDesc.Name = newName;
			PinLayoutHelper.SetPin(chipDesc, pinIndex, pinDesc);
			PinLayoutHelper.ChangePinNumber(chipDesc, pinIndex, newNumber);

			if (CustomizePopupIsOpen)
			{
				ChipCustomizationMenu.ApplyPinChanges(customizeChip);
			}
			else
			{
				Project.ActiveProject.ViewedChip.ApplyPinNamesAndLayout(chipDesc);
				if (devPin.BitCount != PinBitCount.Bit1) devPin.pinValueDisplayMode = (PinValueDisplayMode)UI.GetWheelSelectorState(ID_ValueDisplayMode).index;

				string description = UI.GetInputFieldState(ID_DescriptionField).text.Trim();
				if (description != (devPin.Notes ?? string.Empty))
				{
					devPin.Notes = description.Length == 0 ? null : description;
					devPin.NotesEdited = true;
				}
			}

			Close();
		}

		static void Close()
		{
			if (CustomizePopupIsOpen) CloseCustomizePopup();
			else UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
		}

		public static bool ValidatePinNameInput(string name) => name.Length <= MaxLengthPinName.Length;

		static bool ValidatePinNumberInput(string text)
		{
			foreach (char c in text)
			{
				if (c is < '0' or > '9') return false;
			}

			return text.Length <= 3;
		}
	}
}