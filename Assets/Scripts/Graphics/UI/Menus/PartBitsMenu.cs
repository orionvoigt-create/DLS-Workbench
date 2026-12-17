using System;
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
	// Menu for changing the number of bits of a pin, bus, splitter, merger or RAM (as well as the direction of a pin, and the number of rows of a RAM)
	public static class PartBitsMenu
	{
		const float Width = 40;
		const float Spacing = 0.8f;
		const int RowOptionsPerLine = 8;

		public static readonly UIHandle ID_BitCount = new("PartBitsMenu_BitCount");
		public static readonly UIHandle ID_BitsPerLeg = new("PartBitsMenu_BitsPerLeg");

		static readonly int[] CommonBitCounts = { 1, 2, 4, 8, 11, 16, 32 };
		static readonly int[] CommonLegSizes = { 1, 2, 4, 8, 16 };
		static readonly string[] DirectionNames = { "INPUT", "OUTPUT", "I/O" };
		static readonly Func<string, bool> numberValidator = text => text.Length <= 2 && text.All(c => c is >= '0' and <= '9');

		static IMoveable target;
		static DevPinInstance pin; // null if this isn't about a pin
		static SubChipInstance part; // null if this is about a pin
		static VariablePart current;
		static int directionIndex;
		static int addressBitCount; // (only for a RAM)

		// How many wires would be removed by what's currently entered?
		static (int bitCount, int bitsPerLeg, int directionIndex, int addressBitCount) lastChecked;
		static int lostWireCount;

		public static void Open(IMoveable element)
		{
			target = element;
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.PartBits);
		}

		public static void OnMenuOpened()
		{
			pin = target as DevPinInstance;
			part = target as SubChipInstance;
			lastChecked = default;
			lostWireCount = 0;

			if (pin != null)
			{
				current = VariablePart.Pin((int)pin.BitCount, pin.IsInputPin, !pin.IsInputPin || pin.IsTwoWay);
				directionIndex = pin.IsTwoWay ? 2 : pin.IsInputPin ? 0 : 1;
			}
			else VariablePart.TryParse(part.Description.Name, out current);
			addressBitCount = current.AddressBitCount;

			InputFieldState bitsField = UI.GetInputFieldState(ID_BitCount);
			bitsField.SetText(current.BitCount.ToString());
			bitsField.SetFocus(true);
			bitsField.SelectAll();

			InputFieldState legField = UI.GetInputFieldState(ID_BitsPerLeg);
			legField.SetText(current.BitsPerLeg.ToString(), false);
			legField.SetFocus(false);
		}

		public static void DrawMenu()
		{
			MenuHelper.DrawBackgroundOverlay();
			Draw.ID panelID = UI.ReservePanel();

			using (UI.BeginBoundsScope(true))
			{
				Vector2 topLeft = new(UI.Centre.x - Width / 2, UI.Height * 0.72f);
				Vector2 rowSize = new(Width, DrawSettings.SelectorWheelHeight);
				UpdateInputFocus();

				// Direction
				if (pin != null)
				{
					int pressed = MenuHelper.DrawOptions(DirectionNames, directionIndex, topLeft, Width);
					if (pressed != -1) directionIndex = pressed;
					topLeft = NextPos();
				}

				// Number of rows
				if (current.IsRam)
				{
					MenuHelper.DrawLabelSectionOfLabelInputPair(topLeft, rowSize, "Rows", Color.white, true);
					UI.OverridePreviousBounds(Bounds2D.CreateFromTopLeftAndSize(topLeft, rowSize));
					topLeft = NextPos();

					for (int first = RamSize.MinAddressBitCount; first <= RamSize.MaxAddressBitCount; first += RowOptionsPerLine)
					{
						string[] names = Enumerable.Range(first, RowOptionsPerLine).Select(RamSize.FormatRowCount).ToArray();
						int pressed = MenuHelper.DrawOptions(names, addressBitCount - first, topLeft, Width);
						if (pressed != -1) addressBitCount = first + pressed;
						topLeft = NextPos();
					}
				}

				// Number of bits
				string label = current.IsConversion ? $"Bits in total (2-{VariablePart.MaxBitCount})" : current.IsRam ? $"Bits in each row (1-{VariablePart.MaxBitCount})" : $"Bits (1-{VariablePart.MaxBitCount})";
				InputFieldState bitsField = MenuHelper.LabeledInputField(label, Color.white, topLeft, rowSize, ID_BitCount, numberValidator, 6, true);
				topLeft = NextPos();
				DrawNumbers(current.IsConversion ? CommonBitCounts.Skip(1).ToArray() : CommonBitCounts, bitsField);
				int.TryParse(bitsField.text, out int bitCount);
				int bitsPerLeg = 0;

				if (current.IsConversion)
				{
					InputFieldState legField = MenuHelper.LabeledInputField("Bits for each pin", Color.white, topLeft, rowSize, ID_BitsPerLeg, numberValidator, 6, true);
					topLeft = NextPos();
					DrawNumbers(CommonLegSizes, legField);
					int.TryParse(legField.text, out bitsPerLeg);
				}

				// Let player know what this will do
				VariablePart newVersion = pin != null ? VariablePart.Pin(bitCount, directionIndex != 1, directionIndex != 0) : current.IsRam ? VariablePart.Ram(addressBitCount, bitCount) : current.WithSize(bitCount, bitsPerLeg);
				bool isValid = newVersion.IsValid;
				if (isValid) UpdateLostWireCount(newVersion);

				string hint = isValid ? GetDescription(newVersion) : GetProblem(newVersion);
				MenuHelper.DrawLeftAlignTextWithBackground(hint, topLeft, new Vector2(Width, 1.5f), Anchor.TopLeft, isValid && lostWireCount == 0 ? Color.gray : DrawSettings.ActiveTheme.PinTagNumberCol, Color.clear);
				topLeft = NextPos();

				MenuHelper.CancelConfirmResult result = MenuHelper.DrawCancelConfirmButtons(topLeft, Width, false, canConfirm: isValid);
				MenuHelper.DrawReservedMenuPanel(panelID, UI.GetCurrentBoundsScope());

				if (result == MenuHelper.CancelConfirmResult.None) return;
				UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
				if (result == MenuHelper.CancelConfirmResult.Confirm) Apply(newVersion);

				void DrawNumbers(int[] numbers, InputFieldState field)
				{
					int pressed = MenuHelper.DrawOptions(numbers.Select(n => n.ToString()).ToArray(), Array.FindIndex(numbers, n => n.ToString() == field.text), topLeft, Width);
					if (pressed != -1) field.SetText(numbers[pressed].ToString());
					topLeft = NextPos();
				}
			}

			static Vector2 NextPos() => UI.PrevBounds.BottomLeft + Vector2.down * Spacing;
		}

		static void Apply(VariablePart newVersion)
		{
			ChipInteractionController controller = Project.ActiveProject.controller;
			if (pin != null) controller.ChangePin(pin, newVersion.IsInput, newVersion.IsInput && newVersion.IsOutput, newVersion.BitCount);
			else controller.ChangeBits(part, newVersion);
		}

		static void UpdateInputFocus()
		{
			InputFieldState bitsField = UI.GetInputFieldState(ID_BitCount), legField = UI.GetInputFieldState(ID_BitsPerLeg);

			if (!current.IsConversion)
			{
				bitsField.SetFocus(true);
				return;
			}

			if (InputHelper.IsKeyDownThisFrame(KeyCode.Tab))
			{
				(InputFieldState previous, InputFieldState next) = legField.focused ? (legField, bitsField) : (bitsField, legField);
				previous.SetFocus(false);
				next.SetFocus(true);
				next.SelectAll();
			}

			if (!bitsField.focused && !legField.focused) bitsField.SetFocus(true);
		}

		static void UpdateLostWireCount(VariablePart newVersion)
		{
			(int, int, int, int) values = (newVersion.BitCount, newVersion.BitsPerLeg, directionIndex, newVersion.AddressBitCount);
			if (values == lastChecked) return;
			lastChecked = values;

			DevChipInstance chip = Project.ActiveProject.ViewedChip;
			PartChange change = pin != null ? PartChange.ForPin(chip, pin, newVersion.IsInput, newVersion.IsInput && newVersion.IsOutput, (PinBitCount)newVersion.BitCount) : PartChange.ForBits(chip, part, newVersion);
			lostWireCount = change?.LostWireCount ?? 0;
		}

		static string GetDescription(VariablePart newVersion)
		{
			if (lostWireCount > 0) return lostWireCount == 1 ? "Removes 1 wire that won't fit anymore" : $"Removes {lostWireCount} wires that won't fit anymore";
			if (!newVersion.IsConversion) return "All wires will stay connected";

			int[] legs = newVersion.GetLegSizes();
			return legs.Distinct().Count() == 1 ? $"{legs.Length} pins with {ChipInteractionController.GetBitCountText(legs[0])} each" : $"{legs.Length} pins, the first one with {ChipInteractionController.GetBitCountText(legs[0])}";
		}

		static string GetProblem(VariablePart newVersion)
		{
			if (!VariablePart.IsValidBitCount(newVersion.BitCount)) return $"There can be 1 to {VariablePart.MaxBitCount} bits";
			return "Each pin needs fewer bits than the total";
		}
	}
}
