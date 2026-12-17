using System;
using System.Linq;
using DLS.Game;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;

namespace DLS.Graphics
{
	public static class UnsavedChangesPopup
	{
		static readonly string[] buttonNames = { "CANCEL", "DON'T SAVE", "SAVE" };
		static readonly bool[] buttonStates = { true, true, true };

		static string message;
		static Action<bool> onClosedCallback; // false = cancel, true = continue
		static Action onSave; // null if there's only the choice between cancelling and continuing without saving
		static Action onDontSave;

		public static void DrawMenu()
		{
			MenuHelper.DrawBackgroundOverlay();

			Color textCol = new(1, 0.4f, 0.45f);
			Vector2 textPos = UI.Centre + Vector2.up * 5;

			using (UI.BeginBoundsScope(true))
			{
				Draw.ID panelID = UI.ReservePanel();
				Draw.ID textBGPanelID = UI.ReservePanel();
				UI.DrawText(message, DrawSettings.ActiveUITheme.FontRegular, DrawSettings.ActiveUITheme.FontSizeRegular, textPos, Anchor.TextCentre, textCol);
				Bounds2D textBounds = Bounds2D.Grow(UI.PrevBounds, 1.5f);
				if (onSave != null) textBounds = Bounds2D.Grow(textBounds, Bounds2D.CreateFromCentreAndSize(textBounds.Centre, new Vector2(42, 0))); // enough space for all buttons
				UI.ModifyPanel(textBGPanelID, textBounds, ColHelper.MakeCol(0.11f));
				UI.OverridePreviousBounds(textBounds);

				Vector2 topLeft = textBounds.BottomLeft + Vector2.down * 1;

				if (onSave != null)
				{
					int button = UI.HorizontalButtonGroup(buttonNames, buttonStates, DrawSettings.ActiveUITheme.ButtonTheme, topLeft, textBounds.Width, DrawSettings.DefaultButtonSpacing, 0, Anchor.TopLeft);
					if (KeyboardShortcuts.CancelShortcutTriggered) button = 0;
					else if (KeyboardShortcuts.ConfirmShortcutTriggered) button = 2;

					MenuHelper.DrawReservedMenuPanel(panelID, UI.GetCurrentBoundsScope());
					if (button == -1) return;

					UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
					if (button == 1) onDontSave();
					else if (button == 2) onSave();
					return;
				}

				MenuHelper.CancelConfirmResult result = MenuHelper.DrawCancelConfirmButtons(topLeft, textBounds.Width, false);
				MenuHelper.DrawReservedMenuPanel(panelID, UI.GetCurrentBoundsScope());

				if (result == MenuHelper.CancelConfirmResult.Cancel) // cancel
				{
					UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
					onClosedCallback?.Invoke(false);
				}
				else if (result == MenuHelper.CancelConfirmResult.Confirm) // continue
				{
					UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
					onClosedCallback?.Invoke(true);
				}
			}
		}

		// Ask if it's okay to lose the changes of the given chips
		public static void OpenPopup(DevChipInstance[] unsavedChips, Action<bool> callback)
		{
			message = DescribeUnsavedChips(unsavedChips) + "\nAre you sure you want to continue?";
			onClosedCallback = callback;
			onSave = null;
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.UnsavedChanges);
		}

		public static string DescribeUnsavedChips(DevChipInstance[] unsavedChips)
		{
			string[] names = unsavedChips.Select(c => string.IsNullOrEmpty(c.ChipName) ? "A new chip" : c.ChipName).ToArray();
			return names.Length switch
			{
				1 => names[0] + " has",
				2 => names[0] + " and " + names[1] + " have",
				_ => names[0] + " and " + (names.Length - 1) + " other chips have"
			} + " unsaved changes.";
		}

		// Let the player decide if the changes should be saved (nothing happens if they cancel)
		public static void OpenPopup(string message, Action onSave, Action onDontSave)
		{
			UnsavedChangesPopup.message = message;
			UnsavedChangesPopup.onSave = onSave;
			UnsavedChangesPopup.onDontSave = onDontSave;
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.UnsavedChanges);
		}
	}
}
