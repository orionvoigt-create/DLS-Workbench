using System;
using DLS.Description;
using DLS.Game;
using DLS.SaveSystem;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;

namespace DLS.Graphics
{
	public static class PreferencesMenu
	{
		const float entrySpacing = 0.3f;
		const float columnWidth = 44;
		const float columnSpacing = 2;
		const float menuWidth = columnWidth * 2 + columnSpacing;
		const float verticalOffset = 15;

		public const int DisplayMode_Always = 0;
		public const int DisplayMode_OnHover = 1;
		public const int DisplayMode_TabToggle = 2;

		static readonly string[] PinDisplayOptions =
		{
			"Always",
			"On Hover",
			"", // (depends on the key)
		};

		static readonly string[] GridDisplayOptions =
		{
			"Off",
			"On"
		};

		static readonly string[] SnappingOptions =
		{
			"Hold Ctrl",
			"If Grid Shown",
			"Always"
		};

		static readonly string[] StraightWireOptions =
		{
			"Hold Shift",
			"If Grid Shown",
			"Always"
		};

		static readonly string[] SimulationStatusOptions =
		{
			"Active",
			"Paused"
		};

		static readonly string[] WireValueOptions =
		{
			"Show",
			"Hide"
		};

		static readonly string[] SpeedBarOptions =
		{
			"Show",
			"Hide"
		};

		static readonly string[] WireInfoOptions =
		{
			"On Hover",
			"Off"
		};

		static readonly string[] MinimapOptions =
		{
			"If Needed",
			"Off"
		};

		static readonly string[] WireCrossingOptions =
		{
			"Bridges",
			"Plain"
		};

		static readonly string[] UnwiredInputOptions =
		{
			"Unknown",
			"Count as 0"
		};

		static readonly string[] SameEveryRunOptions =
		{
			"Off",
			"On"
		};

		static readonly Vector2 entrySize = new(columnWidth, DrawSettings.SelectorWheelHeight);
		public static readonly Vector2 settingFieldSize = new(17.5f, entrySize.y);

		// ---- State ----
		static readonly UIHandle ID_MainPinNames = new("PREFS_MainPinNames");
		static readonly UIHandle ID_ChipPinNames = new("PREFS_ChipPinNames");
		static readonly UIHandle ID_GridDisplay = new("PREFS_GridDisplay");
		static readonly UIHandle ID_WireValues = new("PREFS_WireValues");
		static readonly UIHandle ID_WireInfo = new("PREFS_WireInfo");
		static readonly UIHandle ID_WireCrossings = new("PREFS_WireCrossings");
		static readonly UIHandle ID_Minimap = new("PREFS_Minimap");
		static readonly UIHandle ID_Snapping = new("PREFS_Snapping");
		static readonly UIHandle ID_StraightWires = new("PREFS_StraightWires");
		static readonly UIHandle ID_SimStatus = new("PREFS_SimStatus");
		static readonly UIHandle ID_SpeedBar = new("PREFS_SpeedBar");
		static readonly UIHandle ID_UnwiredInputs = new("PREFS_UnwiredInputs");
		static readonly UIHandle ID_SameEveryRun = new("PREFS_SameEveryRun");
		static readonly UIHandle ID_ClockSpeedInput = new("PREFS_ClockSpeed");
		static readonly UIHandle ID_Scrolling = new("PREFS_Scrolling");
		static readonly UIHandle ID_ZoomInto = new("PREFS_ZoomInto");
		static readonly string[] ZoomIntoOptions = { "Off", "On" };
		static readonly UIHandle ID_GateSymbols = new("PREFS_GateSymbols");
		static readonly string[] GateSymbolOptions = { "Automatic", "By Hand" };
		static readonly UIHandle ID_WireColours = new("PREFS_WireColours");
		static readonly UIHandle ID_Theme = new("PREFS_Theme");
		static AppSettings originalAppSettings;
		static readonly string[] WireColourOptions = { "As Chosen", "By Job" };
		static readonly string[] ScrollingOptions = { "Zooms", "Moves" };
		static bool originalScrollMovesView;

		static string showGridLabel;
		static string minimapLabel;
		static string simStatusLabel;
		static readonly Func<string, bool> integerInputValidator = ValidateIntegerInput;

		static ProjectDescription originalProjectDesc;

		public static void DrawMenu(Project project)
		{
			//HandleKeyboardShortcuts();

			DrawSettings.UIThemeDLS theme = DrawSettings.ActiveUITheme;
			MenuHelper.DrawBackgroundOverlay();
			Draw.ID panelID = UI.ReservePanel();

			const float headerSpacing = 1.35f;
			Color labelCol = Color.white;
			Color headerCol = new(0.46f, 1, 0.54f);
			Vector2 topLeft = UI.Centre + new Vector2(-menuWidth / 2, verticalOffset);
			Vector2 labelPosCurr = topLeft;

			using (UI.BeginBoundsScope(true))
			{
				// ---- Draw settings ----
				DrawHeader("DISPLAY:");
				int mainPinNamesMode = DrawNextWheel("Show I/O pin labels", PinDisplayOptions, ID_MainPinNames);
				int chipPinNamesMode = DrawNextWheel("Show chip pin names", PinDisplayOptions, ID_ChipPinNames);
				int gridDisplayMode = DrawNextWheel(showGridLabel, GridDisplayOptions, ID_GridDisplay);
				bool hideWireValues = DrawNextWheel("Values on wires", WireValueOptions, ID_WireValues) == 1;
				bool hideWireInfo = DrawNextWheel("Wire info", WireInfoOptions, ID_WireInfo) == 1;
				bool plainWireCrossings = DrawNextWheel("Wire crossings", WireCrossingOptions, ID_WireCrossings) == 1;
				bool hideMinimap = DrawNextWheel(minimapLabel, MinimapOptions, ID_Minimap) == 1;
				int wireColours = DrawNextWheel("Wire colours", WireColourOptions, ID_WireColours);
				int themeIndex = DrawNextWheel("Theme", ThemePresets.Names, ID_Theme);
				if (themeIndex != Main.ActiveAppSettings.Theme)
				{
					Main.ActiveAppSettings.Theme = themeIndex;
					ThemePresets.Apply(Main.ActiveAppSettings);
				}
				float leftColumnBottom = UI.PrevBounds.Bottom;

				// (second column)
				labelPosCurr = topLeft + Vector2.right * (columnWidth + columnSpacing);
				DrawHeader("EDITING:");
				int snappingMode = DrawNextWheel("Snap to grid", SnappingOptions, ID_Snapping);
				int straightWireMode = DrawNextWheel("Straight wires", StraightWireOptions, ID_StraightWires);
				bool scrollMovesView = DrawNextWheel("Scrolling", ScrollingOptions, ID_Scrolling) == 1;
				bool zoomIntoChips = DrawNextWheel("Zoom into chips", ZoomIntoOptions, ID_ZoomInto) == 1;
				bool noAutoGateShapes = DrawNextWheel("Gate symbols", GateSymbolOptions, ID_GateSymbols) == 1;

				DrawHeader("SIMULATION:");
				bool pauseSim = MenuHelper.LabeledOptionsWheel(simStatusLabel, labelCol, labelPosCurr, entrySize, ID_SimStatus, SimulationStatusOptions, settingFieldSize.x, true) == 1;
				AddSpacing();
				bool hideSpeedBar = DrawNextWheel("Speed bar", SpeedBarOptions, ID_SpeedBar) == 1;
				bool unwiredIsZero = DrawNextWheel("Unwired inputs", UnwiredInputOptions, ID_UnwiredInputs) == 1;
				bool sameEveryRun = DrawNextWheel("Same result every run", SameEveryRunOptions, ID_SameEveryRun) == 1;
				InputFieldState clockSpeedInputFieldState = MenuHelper.LabeledInputField("Steps per half clock tick", labelCol, labelPosCurr, entrySize, ID_ClockSpeedInput, integerInputValidator, settingFieldSize.x, true);

				// Keys belong to the game instead of the project, so these have a separate menu
				Vector2 shortcutsButtonTopLeft = new(topLeft.x, Mathf.Min(leftColumnBottom, UI.PrevBounds.Bottom) - entrySpacing * 4);
				bool customTheme = themeIndex == (int)ThemeName.Custom;
				float shortcutsButtonWidth = customTheme ? (menuWidth - columnSpacing) / 2 : menuWidth;
				bool openShortcuts = UI.Button("KEYBOARD SHORTCUTS", theme.ButtonTheme, shortcutsButtonTopLeft, new Vector2(shortcutsButtonWidth, DrawSettings.ButtonHeight), true, false, false, Anchor.TopLeft);
				bool openCustomTheme = customTheme && UI.Button("EDIT CUSTOM THEME", theme.ButtonTheme, shortcutsButtonTopLeft + Vector2.right * (shortcutsButtonWidth + columnSpacing), new Vector2(shortcutsButtonWidth, DrawSettings.ButtonHeight), true, false, false, Anchor.TopLeft);

				// Draw cancel/confirm buttons
				Vector2 buttonTopLeft = new(topLeft.x, UI.PrevBounds.Bottom + DrawSettings.DefaultButtonSpacing * 2);
				MenuHelper.CancelConfirmResult result = MenuHelper.DrawCancelConfirmButtons(buttonTopLeft, menuWidth, true);

				// Draw menu background
				Bounds2D menuBounds = UI.GetCurrentBoundsScope();
				MenuHelper.DrawReservedMenuPanel(panelID, menuBounds);

				// ---- Handle changes ----
				int.TryParse(clockSpeedInputFieldState.text, out int clockSpeed);

				// Assign changes immediately so can see them take effect in background
				project.description.Prefs_MainPinLabelsDisplayMode = mainPinNamesMode;
				project.description.Prefs_ChipPinNamesDisplayMode = chipPinNamesMode;
				project.description.Prefs_GridDisplayMode = gridDisplayMode;
				project.description.Prefs_HideWireValues = hideWireValues;
				project.description.Prefs_HideWireInfo = hideWireInfo;
				project.description.Prefs_PlainWireCrossings = plainWireCrossings;
				project.description.Prefs_HideMinimap = hideMinimap;
				project.description.Prefs_WireColours = wireColours;
				project.description.Prefs_Snapping = snappingMode;
				project.description.Prefs_StraightWires = straightWireMode;
				project.description.Prefs_HideSpeedBar = hideSpeedBar;
				project.description.Prefs_SimUnwiredIsZero = unwiredIsZero;
				project.description.Prefs_SimSameEveryRun = sameEveryRun;
				project.description.Prefs_SimStepsPerClockTick = clockSpeed;
				project.description.Prefs_SimPaused = pauseSim;
				project.description.Prefs_NoAutoGateShapes = noAutoGateShapes;
				Main.ActiveAppSettings.ScrollMovesView = scrollMovesView; // (belongs to the game rather than the project)
				Main.ActiveAppSettings.ZoomIntoChips = zoomIntoChips;

				// Cancel / Confirm
				if (result == MenuHelper.CancelConfirmResult.Cancel)
				{
					// Restore original description
					project.description = originalProjectDesc;
					Main.ActiveAppSettings.ScrollMovesView = originalScrollMovesView;
					Main.ActiveAppSettings.ZoomIntoChips = originalAppSettings.ZoomIntoChips;
					Main.ActiveAppSettings.Theme = originalAppSettings.Theme;
					ThemePresets.Apply(Main.ActiveAppSettings);
					UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
				}
				else if (result == MenuHelper.CancelConfirmResult.Confirm || openShortcuts || openCustomTheme)
				{
					// Save changes
					project.UpdateAndSaveProjectDescription(project.description);
					if (Main.ActiveAppSettings.ScrollMovesView != originalScrollMovesView || Main.ActiveAppSettings.ZoomIntoChips != originalAppSettings.ZoomIntoChips || Main.ActiveAppSettings.Theme != originalAppSettings.Theme) Saver.SaveAppSettings(Main.ActiveAppSettings);
					UIDrawer.SetActiveMenu(openShortcuts ? UIDrawer.MenuType.Shortcuts : openCustomTheme ? UIDrawer.MenuType.CustomTheme : UIDrawer.MenuType.None);
				}
			}

			return;

			int DrawNextWheel(string label, string[] options, UIHandle id)
			{
				int index = MenuHelper.LabeledOptionsWheel(label, labelCol, labelPosCurr, entrySize, id, options, settingFieldSize.x, true);
				AddSpacing();
				return index;
			}

			void DrawHeader(string text)
			{
				AddHeaderSpacing();
				UI.DrawText(text, theme.FontBold, theme.FontSizeRegular, labelPosCurr, Anchor.TextCentreLeft, headerCol);
				AddHeaderSpacing();
			}

			void AddSpacing()
			{
				labelPosCurr.y -= entrySize.y + entrySpacing;
			}

			void AddHeaderSpacing()
			{
				labelPosCurr.y -= headerSpacing;
			}
		}

		public static void OnMenuOpened()
		{
			originalProjectDesc = Project.ActiveProject.description;
			originalScrollMovesView = Main.ActiveAppSettings.ScrollMovesView;
			originalAppSettings = Main.ActiveAppSettings;

			showGridLabel = CreateLabel("Show grid", Command.ToggleGrid);
			minimapLabel = CreateLabel("Minimap", Command.ToggleMinimap);
			simStatusLabel = CreateLabel("Sim Status", Command.TogglePaused);
			string pinNamesKey = CommandKeys.GetName(Command.TogglePinNames);
			PinDisplayOptions[DisplayMode_TabToggle] = pinNamesKey.Length is > 0 and <= 6 ? pinNamesKey + " to Toggle" : "With Key";

			UpdateUIFromDescription();
		}

		static void UpdateUIFromDescription()
		{
			// No need to update if not in menu
			if (UIDrawer.ActiveMenu != UIDrawer.MenuType.Preferences) return;

			ProjectDescription projDesc = Project.ActiveProject.description;

			// -- Wheels
			UI.GetWheelSelectorState(ID_MainPinNames).index = projDesc.Prefs_MainPinLabelsDisplayMode;
			UI.GetWheelSelectorState(ID_ChipPinNames).index = projDesc.Prefs_ChipPinNamesDisplayMode;
			UI.GetWheelSelectorState(ID_GridDisplay).index = projDesc.Prefs_GridDisplayMode;
			UI.GetWheelSelectorState(ID_WireValues).index = projDesc.Prefs_HideWireValues ? 1 : 0;
			UI.GetWheelSelectorState(ID_WireInfo).index = projDesc.Prefs_HideWireInfo ? 1 : 0;
			UI.GetWheelSelectorState(ID_WireCrossings).index = projDesc.Prefs_PlainWireCrossings ? 1 : 0;
			UI.GetWheelSelectorState(ID_Minimap).index = projDesc.Prefs_HideMinimap ? 1 : 0;
			UI.GetWheelSelectorState(ID_WireColours).index = projDesc.Prefs_WireColours == 1 ? 1 : 0;
			UI.GetWheelSelectorState(ID_Theme).index = Mathf.Clamp(Main.ActiveAppSettings.Theme, 0, ThemePresets.Names.Length - 1);
			UI.GetWheelSelectorState(ID_Snapping).index = projDesc.Prefs_Snapping;
			UI.GetWheelSelectorState(ID_StraightWires).index = projDesc.Prefs_StraightWires;
			UI.GetWheelSelectorState(ID_SimStatus).index = projDesc.Prefs_SimPaused ? 1 : 0;
			UI.GetWheelSelectorState(ID_SpeedBar).index = projDesc.Prefs_HideSpeedBar ? 1 : 0;
			UI.GetWheelSelectorState(ID_UnwiredInputs).index = projDesc.Prefs_SimUnwiredIsZero ? 1 : 0;
			UI.GetWheelSelectorState(ID_SameEveryRun).index = projDesc.Prefs_SimSameEveryRun ? 1 : 0;
			UI.GetWheelSelectorState(ID_Scrolling).index = Main.ActiveAppSettings.ScrollMovesView ? 1 : 0;
			UI.GetWheelSelectorState(ID_ZoomInto).index = Main.ActiveAppSettings.ZoomIntoChips ? 1 : 0;
			UI.GetWheelSelectorState(ID_GateSymbols).index = projDesc.Prefs_NoAutoGateShapes ? 1 : 0;
			// -- Input fields
			UI.GetInputFieldState(ID_ClockSpeedInput).SetText(projDesc.Prefs_SimStepsPerClockTick + "", false);
		}

		public static void HandleKeyboardShortcuts()
		{
			bool inPrefsMenu = UIDrawer.ActiveMenu == UIDrawer.MenuType.Preferences;
			bool anyChange = false;

			if (KeyboardShortcuts.ToggleGridShortcutTriggered)
			{
				Project.ActiveProject.ToggleGridDisplay();
				anyChange = true;
			}

			if (KeyboardShortcuts.SimPauseToggleShortcutTriggered)
			{
				Project.ActiveProject.description.Prefs_SimPaused = !Project.ActiveProject.description.Prefs_SimPaused;
				anyChange = true;
			}

			if (anyChange)
			{
				if (inPrefsMenu) UpdateUIFromDescription();
				else Project.ActiveProject.SaveCurrentProjectDescription();
			}
		}

		public static bool ValidateIntegerInput(string s)
		{
			if (string.IsNullOrEmpty(s)) return true;
			if (s.Contains(" ")) return false;
			return int.TryParse(s, out _);
		}

		static string CreateLabel(string name, Command command) => name + UI.CreateColouredText("  " + CommandKeys.GetName(command), new Color(1, 1, 1, 0.3f));
	}
}