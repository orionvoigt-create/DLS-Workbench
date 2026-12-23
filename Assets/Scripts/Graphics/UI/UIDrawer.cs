using DLS.Game;
using Seb.Vis.UI;
using UnityEngine;

namespace DLS.Graphics
{
	public static class UIDrawer
	{
		public enum MenuType
		{
			None,
			ChipSave,
			ChipSaveIn,
			ChipReplace,
			ChipLibrary,
			BottomBarMenuPopup,
			ChipCustomization,
			Preferences,
			PinRename,
			MainMenu,
			RebindKeyChip,
			RomEdit,
			PulseEdit,
			UnsavedChanges,
			Search,
			ChipLabelPopup,
			Recovery,
			OlderSaves,
			Help,
			NoteEdit,
			Find,
			MakeChip,
			Update,
			Shortcuts,
			PartBits,
			ClockSpeed,
			StopWhen,
			TruthTable,
			CustomTheme,
			TableChip,
			Versions,
			SaveNotice
		}

		static MenuType activeMenuOld;

		public static MenuType ActiveMenu { get; private set; }

		public static void Draw()
		{
			NotifyIfActiveMenuChanged();

			using (UI.CreateFixedAspectUIScope(drawLetterbox: true))
			{
				if (ActiveMenu is MenuType.MainMenu)
				{
					DrawAppMenus();
				}
				else
				{
					DrawProjectMenus(Project.ActiveProject);
					DrawTouchHoldRing();
				}

				Hints.Draw(); // (last: on top of everything)
			}

			InteractionState.MouseIsOverUI = UI.IsMouseOverUIThisFrame;
		}

		// A ring that fills up while a finger is held still on the board: when it's full, lifting the finger opens the menu
		static void DrawTouchHoldRing()
		{
			TouchInputSource touch = TouchInputSource.Active;
			if (touch == null || touch.HoldProgress < 0.3f) return;

			// (drawn straight onto the screen, not as part of the menus: the board under the finger must still count as the board)
			float radius = (UI.UIToScreenSpace(Vector2.right * 2.4f) - UI.UIToScreenSpace(Vector2.zero)).x;
			float t = (touch.HoldProgress - 0.3f) / 0.7f;
			Seb.Vis.Draw.Point(touch.HoldPos, radius, new Color(1, 1, 1, 0.12f));
			Seb.Vis.Draw.Point(touch.HoldPos, radius * t, new Color(1, 1, 1, touch.HoldProgress >= 1 ? 0.45f : 0.25f));
		}

		static void DrawAppMenus()
		{
			MainMenu.Draw();
		}

		static void DrawProjectMenus(Project project)
		{
			MenuType menuToDraw = ActiveMenu; // cache state in case it changes while drawing/updating the menus

			if (menuToDraw != MenuType.ChipCustomization)
			{
				bool inOtherMenu = !(menuToDraw is MenuType.None or MenuType.BottomBarMenuPopup);
				PartsPanel.Draw(project, inOtherMenu);
				RecorderPanel.Draw(project, EditArea.GetBounds(project), inOtherMenu);
				RecorderPanel.UpdateStops(project);
				GatesBar.Draw(project, EditArea.GetBounds(project), inOtherMenu);
				FaultsPanel.Draw(project, EditArea.GetBounds(project), inOtherMenu);
				MpuWindow.Draw(project, EditArea.GetBounds(project), inOtherMenu);
				CompareOverlay.DrawBar(project, EditArea.GetBounds(project), inOtherMenu);
				BottomBarUI.DrawUI(project);
				UI.StartNewLayer(); // (menus are drawn on top of the panel, including its text)
			}

			if (menuToDraw == MenuType.ChipSave) ChipSaveMenu.DrawMenu();
			else if (menuToDraw == MenuType.ChipSaveIn) ChipSaveInMenu.DrawMenu();
			else if (menuToDraw == MenuType.ChipReplace) ChipReplaceMenu.DrawMenu();
			else if (menuToDraw == MenuType.ChipLibrary) ChipLibraryMenu.DrawMenu();
			else if (menuToDraw == MenuType.ChipCustomization) ChipCustomizationMenu.DrawMenu();
			else if (menuToDraw == MenuType.Preferences)
			{
				PreferencesMenu.Result result = PreferencesMenu.DrawMenu(project);
				if (result == PreferencesMenu.Result.Closed) SetActiveMenu(MenuType.None);
				else if (result == PreferencesMenu.Result.OpenShortcuts)
				{
					ShortcutsMenu.OpenedFromPreferences = true;
					SetActiveMenu(MenuType.Shortcuts);
				}
				else if (result == PreferencesMenu.Result.OpenCustomTheme) SetActiveMenu(MenuType.CustomTheme);
				else if (result == PreferencesMenu.Result.OpenVersions)
				{
					VersionsMenu.OpenedFromPreferences = true;
					SetActiveMenu(MenuType.Versions);
				}
			}
			else if (menuToDraw == MenuType.Versions)
			{
				VersionsMenu.Result result = VersionsMenu.DrawMenu();
				if (result == VersionsMenu.Result.Closed) SetActiveMenu(VersionsMenu.OpenedFromPreferences ? MenuType.Preferences : MenuType.None);
				else if (result == VersionsMenu.Result.Installing) SetActiveMenu(MenuType.Update);
			}
			else if (menuToDraw == MenuType.PinRename) PinEditMenu.DrawMenu();
			else if (menuToDraw == MenuType.RebindKeyChip) RebindKeyChipMenu.DrawMenu();
			else if (menuToDraw == MenuType.RomEdit) RomEditMenu.DrawMenu();
			else if (menuToDraw == MenuType.UnsavedChanges) UnsavedChangesPopup.DrawMenu();
			else if (menuToDraw == MenuType.SaveNotice) SaveNoticeMenu.DrawMenu();
			else if (menuToDraw == MenuType.Search) SearchPopup.DrawMenu();
			else if (menuToDraw == MenuType.ChipLabelPopup) ChipLabelMenu.DrawMenu();
			else if (menuToDraw == MenuType.PulseEdit) PulseEditMenu.DrawMenu();
			else if (menuToDraw == MenuType.Recovery) RecoveryMenu.DrawMenu();
			else if (menuToDraw == MenuType.OlderSaves) OlderSavesMenu.DrawMenu();
			else if (menuToDraw == MenuType.Help) HelpMenu.DrawMenu();
			else if (menuToDraw == MenuType.NoteEdit) NoteEditMenu.DrawMenu();
			else if (menuToDraw == MenuType.Find) FindPopup.DrawMenu();
			else if (menuToDraw == MenuType.MakeChip) MakeChipMenu.DrawMenu();
			else if (menuToDraw == MenuType.Shortcuts)
			{
				if (ShortcutsMenu.DrawMenu()) SetActiveMenu(ShortcutsMenu.OpenedFromPreferences ? MenuType.Preferences : MenuType.None);
			}
			else if (menuToDraw == MenuType.PartBits) PartBitsMenu.DrawMenu();
			else if (menuToDraw == MenuType.ClockSpeed) ClockSpeedMenu.DrawMenu();
			else if (menuToDraw == MenuType.StopWhen) StopWhenMenu.DrawMenu();
			else if (menuToDraw == MenuType.TruthTable) TruthTableMenu.DrawMenu();
			else if (menuToDraw == MenuType.CustomTheme)
			{
				if (CustomThemeMenu.DrawMenu()) SetActiveMenu(MenuType.Preferences);
			}
			else if (menuToDraw == MenuType.TableChip) TableChipMenu.DrawMenu();
			else if (menuToDraw == MenuType.Update)
			{
				if (UpdatePopup.Draw()) SetActiveMenu(MenuType.None);
			}
			else
			{
				WireInfoPanel.DrawIfHovering(project);

				if (SpeedBarUI.IsVisible(project)) SpeedBarUI.DrawBar(project);
				else if (project.simPaused) SimPausedUI.DrawPausedBanner();

				bool wasLookingInside = project.IsLookingInside; // (then Escape belongs to the bar inside, even once it has gone back out)
				if (wasLookingInside) ViewedChipsBar.DrawViewedChipsBanner(project, GetTopBarHeight(project) - DrawSettings.InfoBarHeight);
				Minimap.Draw(project, GetTopBarHeight(project));
				WireJobKey.Draw(project);
				if (TabBar.IsVisible(project)) TabBar.DrawBar(project, GetStatusBarHeight(project)); // (last, since this may change what's being viewed)
				else if (project.IsOnPage) PageBar.Draw(project, GetStatusBarHeight(project), escapeTaken: wasLookingInside);
				SelectionBarUI.DrawBar(project);
				UpdatePopup.NotifyIfAvailable();
				Toast.Draw(EditArea.GetBounds(project), SelectionBarUI.GetOccupiedHeight(project));
				RecentPartsRing.Update(project);
			}

			ContextMenu.Update();
		}

		// Height of everything that covers the top of the screen while editing or viewing a chip
		public static float GetTopBarHeight(Project project)
		{
			float height = GetStatusBarHeight(project);
			if (TabBar.IsVisible(project)) height += TabBar.Height;
			else if (project.IsOnPage) height += PageBar.Height;
			if (project.IsLookingInside) height += DrawSettings.InfoBarHeight;
			return height;
		}

		static float GetStatusBarHeight(Project project)
		{
			if (SpeedBarUI.IsVisible(project)) return SpeedBarUI.Height;
			return project.simPaused ? DrawSettings.InfoBarHeight : 0;
		}

		public static bool InInputBlockingMenu() => !(ActiveMenu is MenuType.None or MenuType.BottomBarMenuPopup or MenuType.ChipCustomization);

		static void NotifyIfActiveMenuChanged()
		{
			// UI Changed -- notify opened
			if (ActiveMenu != activeMenuOld)
			{
				if (activeMenuOld == MenuType.ChipCustomization) CustomizationSceneDrawer.OnCustomizationMenuClosed();

				if (ActiveMenu == MenuType.ChipSave) ChipSaveMenu.OnMenuOpened();
				else if (ActiveMenu == MenuType.ChipSaveIn) ChipSaveInMenu.OnMenuOpened();
				else if (ActiveMenu == MenuType.ChipReplace) ChipReplaceMenu.OnMenuOpened();
				else if (ActiveMenu == MenuType.ChipLibrary) ChipLibraryMenu.OnMenuOpened();
				else if (ActiveMenu == MenuType.ChipCustomization) ChipCustomizationMenu.OnMenuOpened();
				else if (ActiveMenu == MenuType.PinRename) PinEditMenu.OnMenuOpened();
				else if (ActiveMenu == MenuType.Preferences) PreferencesMenu.OnMenuOpened(Project.ActiveProject);
				else if (ActiveMenu == MenuType.CustomTheme) CustomThemeMenu.OnMenuOpened();
				else if (ActiveMenu == MenuType.Versions) VersionsMenu.OnMenuOpened();
				else if (ActiveMenu == MenuType.TableChip) TableChipMenu.OnMenuOpened();
				else if (ActiveMenu == MenuType.MainMenu) MainMenu.OnMenuOpened();
				else if (ActiveMenu == MenuType.RebindKeyChip) RebindKeyChipMenu.OnMenuOpened();
				else if (ActiveMenu == MenuType.RomEdit) RomEditMenu.OnMenuOpened();
				else if (ActiveMenu == MenuType.Search) SearchPopup.OnMenuOpened();
				else if (ActiveMenu == MenuType.ChipLabelPopup) ChipLabelMenu.OnMenuOpened();
				else if (ActiveMenu == MenuType.PulseEdit) PulseEditMenu.OnMenuOpened();
				else if (ActiveMenu == MenuType.Help) HelpMenu.OnMenuOpened();
				else if (ActiveMenu == MenuType.NoteEdit) NoteEditMenu.OnMenuOpened();
				else if (ActiveMenu == MenuType.Find) FindPopup.OnMenuOpened();
				else if (ActiveMenu == MenuType.MakeChip) MakeChipMenu.OnMenuOpened();
				else if (ActiveMenu == MenuType.Shortcuts) ShortcutsMenu.OnMenuOpened();
				else if (ActiveMenu == MenuType.PartBits) PartBitsMenu.OnMenuOpened();
				else if (ActiveMenu == MenuType.ClockSpeed) ClockSpeedMenu.OnMenuOpened();
				else if (ActiveMenu == MenuType.StopWhen) StopWhenMenu.OnMenuOpened();

				if (InInputBlockingMenu() && Project.ActiveProject != null && Project.ActiveProject.controller != null)
				{
					Project.ActiveProject.controller.CancelEverything();
					RecentPartsRing.Close();
				}

				activeMenuOld = ActiveMenu;
			}
		}

		public static void ToggleBottomPopupMenu()
		{
			SetActiveMenu(ActiveMenu is MenuType.None ? MenuType.BottomBarMenuPopup : MenuType.None);
		}

		public static void SetActiveMenu(MenuType type)
		{
			ActiveMenu = type;
		}

		// Goes back to a menu that was open before, as it was left: unlike SetActiveMenu, the menu isn't told it has been opened, so it doesn't start over
		public static void ReturnToMenu(MenuType type)
		{
			ActiveMenu = type;
			activeMenuOld = type;
		}

		public static void Reset()
		{
			SetActiveMenu(MenuType.None);
			activeMenuOld = MenuType.None;
			ContextMenu.Reset();
			UI.ResetAllStates();
			BottomBarUI.Reset();
			PartsPanel.Reset();
			RecorderPanel.Reset();
			FaultsPanel.Reset();
			MpuWindow.Reset();
			CompareOverlay.Stop();
			ChipSaveMenu.Reset();
			ChipSaveInMenu.Reset();
			RomEditMenu.Reset();
			ChipLibraryMenu.Reset();
			SearchPopup.Reset();
			SpeedBarUI.Reset();
			Toast.Reset();
			UpdatePopup.Reset();
			RecentPartsRing.Reset();
			FindHighlight.Clear();
		}
	}
}