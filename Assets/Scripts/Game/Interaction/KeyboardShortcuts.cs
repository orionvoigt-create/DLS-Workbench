using DLS.Graphics;
using Seb.Helpers;
using UnityEngine;

namespace DLS.Game
{
	public static class KeyboardShortcuts
	{
		// ---- Main Menu shortcuts
		public static bool MainMenu_NewProjectShortcutTriggered => CtrlShortcutTriggered(KeyCode.N);
		public static bool MainMenu_OpenProjectShortcutTriggered => CtrlShortcutTriggered(KeyCode.O);
		public static bool MainMenu_SettingsShortcutTriggered => CtrlShortcutTriggered(KeyCode.S);
		public static bool MainMenu_QuitShortcutTriggered => CtrlShortcutTriggered(KeyCode.Q);

		// ---- Bottom Bar Menu shortcuts ----
		public static bool SaveShortcutTriggered => IsTriggered(Command.Save);
		public static bool LibraryShortcutTriggered => IsTriggered(Command.Library);
		public static bool PreferencesShortcutTriggered => IsTriggered(Command.Preferences);
		public static bool CreateNewChipShortcutTriggered => IsTriggered(Command.NewChip);
		public static bool QuitToMainMenuShortcutTriggered => IsTriggered(Command.MainMenu);
		public static bool SearchShortcutTriggered => IsTriggered(Command.FindChip);
		public static bool FindInChipShortcutTriggered => IsTriggered(Command.FindInChip);

		public static bool NextTabShortcutTriggered => IsTriggered(Command.NextTab);
		public static bool PreviousTabShortcutTriggered => IsTriggered(Command.PreviousTab);
		public static bool CloseTabShortcutTriggered => IsTriggered(Command.CloseTab);

		// ---- Misc shortcuts ----
		public static bool DuplicateShortcutTriggered => IsTriggered(Command.Duplicate);
		public static bool SelectAllShortcutTriggered => IsTriggered(Command.SelectAll);
		public static bool CopyShortcutTriggered => IsTriggered(Command.Copy);
		public static bool CutShortcutTriggered => IsTriggered(Command.Cut);
		public static bool PasteShortcutTriggered => IsTriggered(Command.Paste);
		public static bool ToggleGridShortcutTriggered => IsTriggered(Command.ToggleGrid);
		public static bool ResetCameraShortcutTriggered => IsTriggered(Command.ResetCamera);
		public static bool UndoShortcutTriggered => IsTriggered(Command.Undo);
		public static bool RedoShortcutTriggered => IsTriggered(Command.Redo);

		// (note: if the circuit uses a KEY chip with the same key as one of these, it's up to the caller to decide which one comes first)
		public static bool RotateShortcutTriggered => CommandKeys.IsTriggered(Command.Rotate);
		public static bool MirrorShortcutTriggered => CommandKeys.IsTriggered(Command.Mirror);
		public static bool TogglePinNamesShortcutTriggered => IsTriggered(Command.TogglePinNames);
		public static bool NextBarShortcutTriggered => IsTriggered(Command.NextBar);
		public static bool RecentPartsShortcutTriggered => CommandKeys.IsTriggered(Command.RecentParts);
		public static bool RecentPartsKeyHeld => CommandKeys.IsHeld(Command.RecentParts);
		public static bool ToggleMinimapShortcutTriggered => IsTriggered(Command.ToggleMinimap);
		public static bool CancelShortcutTriggered => InputHelper.IsKeyDownThisFrame(KeyCode.Escape);
		public static bool ConfirmShortcutTriggered => InputHelper.IsKeyDownThisFrame(KeyCode.Return) || InputHelper.IsKeyDownThisFrame(KeyCode.KeypadEnter);
		public static bool DeleteShortcutTriggered => IsTriggered(Command.Delete);
		public static bool SimNextStepShortcutTriggered => IsTriggered(Command.Step);
		public static bool SimNextClockTickShortcutTriggered => IsTriggered(Command.ClockTick);
		public static bool HelpShortcutTriggered => IsTriggered(Command.Help);
		public static bool SimPauseToggleShortcutTriggered => IsTriggered(Command.TogglePaused);

		// ---- Dev shortcuts ----
		public static bool OpenSaveDataFolderShortcutTriggered => InputHelper.IsKeyDownThisFrame(KeyCode.O) && InputHelper.CtrlIsHeld && InputHelper.ShiftIsHeld && InputHelper.AltIsHeld;

		// ---- Modifiers ----
		public static bool SnapModeHeld => InputHelper.CtrlIsHeld;

		// In "Multi-mode", placed chips will be duplicated once placed to allow placing again; selecting a chip will add it to the current selection; etc.
		public static bool MultiModeHeld => InputHelper.AltIsHeld || InputHelper.ShiftIsHeld;
		public static bool StraightLineModeHeld => InputHelper.ShiftIsHeld;
		public static bool StraightLineModeTriggered => InputHelper.IsKeyDownThisFrame(KeyCode.LeftShift);
		public static bool CameraActionKeyHeld => InputHelper.AltIsHeld;
		public static bool TakeFirstFromCollectionModifierHeld => InputHelper.CtrlIsHeld || InputHelper.AltIsHeld || InputHelper.ShiftIsHeld;

		// ---- Helpers ----
		// Note: if there's a KEY chip with the same key in the circuit, then the player most likely wants to press that
		static bool IsTriggered(Command command) => CommandKeys.IsTriggered(command) && !IsKeyUsedByCircuit(command) && !MightBeTyping();

		// Inside of menus, keys on their own might be meant for a text field
		static bool MightBeTyping()
		{
			bool isInMenu = UIDrawer.ActiveMenu is not (UIDrawer.MenuType.None or UIDrawer.MenuType.MainMenu or UIDrawer.MenuType.BottomBarMenuPopup);
			if (PartsPanel.IsTyping || RecorderPanel.IsTyping || MpuWindow.IsTyping) return true;
			return isInMenu && !InputHelper.CtrlIsHeld && !InputHelper.AltIsHeld && !IsFunctionKeyDown();
		}

		static bool IsFunctionKeyDown()
		{
			for (KeyCode key = KeyCode.F1; key <= KeyCode.F15; key++)
			{
				if (InputHelper.IsKeyDownThisFrame(key)) return true;
			}

			return false;
		}

		static bool IsKeyUsedByCircuit(Command command)
		{
			char key = CommandKeys.GetCharacter(command);
			return key != '\0' && !InputHelper.ShiftIsHeld && UIDrawer.ActiveMenu != UIDrawer.MenuType.MainMenu && Project.ActiveProject?.IsKeyUsedByCircuit(key) == true;
		}

		static bool CtrlShortcutTriggered(KeyCode key) => InputHelper.IsKeyDownThisFrame(key) && InputHelper.CtrlIsHeld && !(InputHelper.AltIsHeld || InputHelper.ShiftIsHeld);
	}
}