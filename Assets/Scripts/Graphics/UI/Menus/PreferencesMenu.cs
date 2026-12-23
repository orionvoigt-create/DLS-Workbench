using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Game;
using DLS.SaveSystem;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;

namespace DLS.Graphics
{
	// Preferences, in pages: opened from a project (Ctrl+P, or the menu) or from the main menu.
	// Everything except the SIMULATION page is the same in every project (see AppPrefs). SIMULATION belongs to the open project, since it changes how its chips behave.
	// Changes show straight away; CANCEL puts everything back, CONFIRM keeps it (and applies the WINDOW page).
	public static class PreferencesMenu
	{
		public const int DisplayMode_Always = 0;
		public const int DisplayMode_OnHover = 1;
		public const int DisplayMode_TabToggle = 2;

		public enum Page { Look, Wires, Editing, Moving, Simulation, Window, Updates, Keyboard, Help }

		// What the menu asks for when it closes
		public enum Result { None, Closed, OpenShortcuts, OpenCustomTheme, OpenVersions }

		public static Page ActivePage { get; private set; }

		// ---- Layout ----
		const float PageListWidth = 19;
		const float ColumnGap = 2;
		const float ContentWidth = 71;
		const float MenuWidth = PageListWidth + ColumnGap + ContentWidth;
		const float RowHeight = DrawSettings.SelectorWheelHeight;
		const float RowSpacing = 0.3f;
		const float HeaderHeight = 3;
		const int MaxRows = 8;
		const float ExplanationHeight = 5;
		const float ContentHeight = HeaderHeight + MaxRows * (RowHeight + RowSpacing) + ExplanationHeight;
		const float PageButtonHeight = DrawSettings.ButtonHeight;
		const float PageButtonGap = 0.4f;
		public static readonly Vector2 settingFieldSize = new(22, RowHeight);

		static readonly Color headerCol = new(0.46f, 1, 0.54f);
		static readonly Color dimCol = new(1, 1, 1, 0.55f);

		static readonly string[] PageNames = { "LOOK", "WIRES", "EDITING", "MOVING AROUND", "SIMULATION", "WINDOW", "UPDATES", "KEYBOARD", "HELP" };

		// The help's topic about each page (for its ? button)
		static readonly string[] PageTopics = { "prefs-look", "prefs-wires", "prefs-editing", "prefs-moving", "prefs-simulation", "prefs-window", "prefs-updates", "prefs-keyboard", "prefs-help" };

		static readonly string[] PageIntros =
		{
			"How the board looks. The same in every project.",
			"How wires look, and how they're drawn. The same in every project.",
			"How placing and moving things behaves. The same in every project.",
			"How the view moves. Drag with the right or middle mouse button (or Alt and the left one) to move it. The same in every project.",
			"How this project's chips run. Each project has its own, because these change what its chips do.",
			"The game's window. Changes here are made when you press CONFIRM.",
			"New versions of DLS Workbench, from GitHub.",
			"Every command has a key, and every key can be changed. Keys are the same in every project.",
			"Help in the game: hints, ? buttons, guides and tips."
		};

		// ---- Options ----
		static readonly string[] PinDisplayOptions = { "Always", "On Hover", "" }; // (the last depends on the key)
		static readonly string[] OffOn = { "Off", "On" };
		static readonly string[] ShowHide = { "Show", "Hide" };
		static readonly string[] SnappingOptions = { "Hold Ctrl", "If Grid Shown", "Always" };
		static readonly string[] StraightWireOptions = { "Hold Shift", "If Grid Shown", "Always" };
		static readonly string[] SimulationStatusOptions = { "Active", "Paused" };
		static readonly string[] WireInfoOptions = { "On Hover", "Off" };
		static readonly string[] MinimapOptions = { "If Needed", "Off" };
		static readonly string[] WireCrossingOptions = { "Bridges", "Plain" };
		static readonly string[] UnwiredInputOptions = { "Unknown", "Count as 0" };
		static readonly string[] GateSymbolOptions = { "Automatic", "By Hand" };
		static readonly string[] WireColourOptions = { "As Chosen", "By Job" };
		static readonly string[] ScrollingOptions = { "Automatic", "Zooms", "Moves" };
		static readonly string[] OnOff = { "On", "Off" };
		static readonly int[] SpeedValues = { 25, 50, 75, 100, 125, 150, 200, 300 };
		static readonly string[] SpeedOptions = SpeedValues.Select(v => v + "%").ToArray();
		static readonly string[] FullScreenOptions = { "Off", "Maximized", "Borderless", "Exclusive" };
		static readonly FullScreenMode[] FullScreenModes = { FullScreenMode.Windowed, FullScreenMode.MaximizedWindow, FullScreenMode.FullScreenWindow, FullScreenMode.ExclusiveFullScreen };
		static readonly string[] UpdateOptions = { "On Start", "Never" };
		static readonly Vector2Int[] Resolutions = { new(960, 540), new(1280, 720), new(1920, 1080), new(2560, 1440) };
		static readonly string[] ResolutionNames = Resolutions.Select(r => $"{r.x} x {r.y}").ToArray();

		// Shortcuts shown on the KEYBOARD page
		static readonly (string name, Command command)[] KeyboardSummary =
		{
			("Preferences", Command.Preferences), ("Help", Command.Help), ("Library", Command.Library), ("Undo", Command.Undo),
			("Pause or run", Command.TogglePaused), ("Show grid", Command.ToggleGrid)
		};

		// ---- State ----
		static readonly UIHandle ID_StepsPerTick = new("PREFS_ClockSpeed");
		static readonly Func<string, bool> integerInputValidator = ValidateIntegerInput;
		static Project project; // (null in the main menu)
		static AppSettings originalAppSettings;
		static ProjectDescription originalProjectDesc;
		static string showGridLabel;
		static string minimapLabel;
		static string simStatusLabel;
		static Dictionary<Page, Row[]> rows;

		static ref AppSettings S => ref Main.ActiveAppSettings;

		sealed class Row
		{
			public readonly Func<string> Label;
			public readonly string Explanation;
			public readonly Func<string[]> Options;
			public readonly Func<int> Get;
			public readonly Action<int> Set;
			public readonly Func<bool> Enabled;

			public Row(string label, string explanation, string[] options, Func<int> get, Action<int> set, Func<bool> enabled = null) : this(() => label, explanation, () => options, get, set, enabled)
			{
			}

			public Row(Func<string> label, string explanation, Func<string[]> options, Func<int> get, Action<int> set, Func<bool> enabled = null)
			{
				Label = label;
				Explanation = explanation;
				Options = options;
				Get = get;
				Set = set;
				Enabled = enabled;
			}
		}

		static Dictionary<Page, Row[]> CreateRows() => new()
		{
			[Page.Look] = new Row[]
			{
				new("Theme", "Colours of the board, the wires and the menus. CUSTOM lets you choose your own.", ThemePresets.Names, () => S.Theme, v =>
				{
					S.Theme = v;
					ThemePresets.Apply(S);
				}),
				new(() => showGridLabel, "Lines on the board to line things up with. Snap to grid and Straight wires can follow them.", () => OffOn, () => S.Grid, v => S.Grid = v),
				new(() => minimapLabel, "A small map of the whole chip in a corner, shown when the chip doesn't fit on the screen.", () => MinimapOptions, () => B(S.HideMinimap), v => S.HideMinimap = v == 1),
				new(() => "Show I/O pin labels", "Names of the chip's own inputs and outputs, next to them on the board.", () => PinDisplayOptions, () => S.MainPinLabels, v => S.MainPinLabels = v),
				new(() => "Show chip pin names", "Names of the pins of the parts on the board: always, when the mouse is over the part, or while the key is held.", () => PinDisplayOptions, () => S.ChipPinNames, v => S.ChipPinNames = v),
				new("Gate symbols", "AUTOMATIC draws chips that work like AND, OR, NOT and the other gates as gate symbols. BY HAND: you choose for each chip (CUSTOMIZE).", GateSymbolOptions, () => B(S.NoAutoGateShapes), v => S.NoAutoGateShapes = v == 1),
				new("Speed bar", "The bar at the top with RUN, STEP, the speed slider, the clock and FAULTS.", ShowHide, () => B(S.HideSpeedBar), v => S.HideSpeedBar = v == 1)
			},
			[Page.Wires] = new Row[]
			{
				new("Values on wires", "The number that a wire of more than one bit carries, written on it.", ShowHide, () => B(S.HideWireValues), v => S.HideWireValues = v == 1),
				new("Wire info", "A box with a wire's name, its value and where it goes, while the mouse is over it.", WireInfoOptions, () => B(S.HideWireInfo), v => S.HideWireInfo = v == 1),
				new("Wire crossings", "BRIDGES draws a small hop where two wires cross without being joined. PLAIN just crosses them.", WireCrossingOptions, () => B(S.PlainWireCrossings), v => S.PlainWireCrossings = v == 1),
				new("Wire colours", "AS CHOSEN uses each wire's own colour. BY JOB colours wires by what they carry: clock, data, address, control.", WireColourOptions, () => S.WireColours == 1 ? 1 : 0, v => S.WireColours = v),
				new("Straight wires", "Wires only go across and up or down: while Shift is held, when the grid is shown, or always.", StraightWireOptions, () => S.StraightWires, v => S.StraightWires = v)
			},
			[Page.Editing] = new Row[]
			{
				new("Snap to grid", "Parts and wire corners land on the grid: while Ctrl is held, when the grid is shown, or always.", SnappingOptions, () => S.Snapping, v => S.Snapping = v),
				new("Zoom into chips", "Keep scrolling in on a chip and it opens where it is, still running, down to the NAND gates. Scroll out to leave it.", OffOn, () => B(S.ZoomIntoChips), v => S.ZoomIntoChips = v == 1),
				new("Gates bar", "A bar at the bottom of the board with NAND, AND, OR, XOR, NOR, XNOR and NOT, ready to place. Its \u25bc button folds it to a small GATES tab.", ShowHide, () => B(S.HideGatesBar), v => S.HideGatesBar = v == 1)
			},
			[Page.Moving] = new Row[]
			{
				new("Scrolling", "AUTOMATIC: a touchpad moves the view in every direction and a mouse wheel zooms. ZOOMS or MOVES: scrolling always does that. Ctrl+scroll (a pinch on a touchpad) zooms, and scrolling sideways moves.", ScrollingOptions, () => S.ScrollMode, v =>
				{
					S.ScrollMode = v;
					S.ScrollMovesView = v == AppSettings.ScrollMoves; // (for older versions)
				}),
				new("Smooth movement", "ON: zooming and moving by scrolling glide there in about a tenth of a second. OFF: the view jumps there at once.", OnOff, () => B(S.NoSmoothMovement), v => S.NoSmoothMovement = v == 1),
				new("Zoom speed", "How far one notch of the mouse wheel zooms.", SpeedOptions, () => SpeedIndex(S.ZoomSpeed), v => S.ZoomSpeed = SpeedValues[v]),
				new("Scroll move speed", "How far scrolling moves the view: one notch of the mouse wheel, or a swipe on a touchpad.", SpeedOptions, () => SpeedIndex(S.ScrollSpeed), v => S.ScrollSpeed = SpeedValues[v]),
				new("Drag-zoom speed", "How fast dragging with Alt and the right mouse button zooms.", SpeedOptions, () => SpeedIndex(S.DragZoomSpeed), v => S.DragZoomSpeed = SpeedValues[v]),
				new("Edge-pan speed", "How fast the view moves when you drag something to the edge of the screen.", SpeedOptions, () => SpeedIndex(S.EdgePanSpeed), v => S.EdgePanSpeed = SpeedValues[v]),
				new("Invert scrolling", "Turns the mouse wheel's direction around, for zooming and for moving.", OffOn, () => B(S.InvertScroll), v => S.InvertScroll = v == 1)
			},
			[Page.Simulation] = new Row[]
			{
				new(() => simStatusLabel, "PAUSED stops the simulation, so that you can go one step (STEP) or one clock tick (TICK) at a time.", () => SimulationStatusOptions, () => B(project.description.Prefs_SimPaused), v => project.description.Prefs_SimPaused = v == 1),
				new("Unwired inputs", "An input with no wire is UNKNOWN (shown as x), or counts as 0, as in older versions of the game.", UnwiredInputOptions, () => B(project.description.Prefs_SimUnwiredIsZero), v => project.description.Prefs_SimUnwiredIsZero = v == 1),
				new("Same result every run", "Normally gates take turns in a changing order and memory starts random, as in a real circuit. ON makes every run the same, which helps to find a fault.", OffOn, () => B(project.description.Prefs_SimSameEveryRun), v => project.description.Prefs_SimSameEveryRun = v == 1)
			},
			[Page.Window] = new Row[]
			{
				new(() => "Resolution", "Size of the window, when it isn't full screen.", () => S.fullscreenMode == FullScreenMode.Windowed ? ResolutionNames : ResolutionNames.Select(_ => $"{Main.FullScreenResolution.x} x {Main.FullScreenResolution.y}").ToArray(), ResolutionIndex, v =>
				{
					S.ResolutionX = Resolutions[v].x;
					S.ResolutionY = Resolutions[v].y;
				}, () => S.fullscreenMode == FullScreenMode.Windowed),
				new("Fullscreen", "OFF: a window. MAXIMIZED: a window as big as the screen. BORDERLESS: the whole screen. EXCLUSIVE: the whole screen, only for the game.", FullScreenOptions, () => Mathf.Max(0, Array.IndexOf(FullScreenModes, S.fullscreenMode)), v => S.fullscreenMode = FullScreenModes[v]),
				new("VSync", "Draws in step with the screen, which stops tearing and saves power.", OffOn, () => B(S.VSyncEnabled), v => S.VSyncEnabled = v == 1),
				new("Open where I left off", "Start in the project and chips that were open when the game was closed, instead of in the main menu.", OffOn, () => B(!S.DisableResume), v => S.DisableResume = v == 0)
			},
			[Page.Updates] = new Row[]
			{
				new("Check for updates", "ON START looks for a new version when the game starts, and offers it in the main menu. NEVER doesn't go online.", UpdateOptions, () => B(S.DisableUpdateCheck), v => S.DisableUpdateCheck = v == 1)
			},
			[Page.Keyboard] = Array.Empty<Row>(),
			[Page.Help] = new Row[]
			{
				new("Hints", "Rest the mouse on a button for a moment, and a box says what it does.", OffOn, () => B(!S.HelpHintsOff), v => S.HelpHintsOff = v == 0),
				new("? buttons", "A ? at the top right of many menus, which opens the help at the topic for that menu.", ShowHide, () => B(S.HelpButtonsOff), v => S.HelpButtonsOff = v == 1),
				new("Guides", "The guides in the help: how to go about building kinds of things, such as a counter or a bus.", ShowHide, () => B(S.HelpGuidesOff), v => S.HelpGuidesOff = v == 1),
				new("Tips", "A tip under the buttons of the main menu, a different one each time.", ShowHide, () => B(S.HelpTipsOff), v => S.HelpTipsOff = v == 1)
			}
		};

		public static void OnMenuOpened(Project project)
		{
			PreferencesMenu.project = project;
			rows ??= CreateRows();
			AppPrefs.EnsureSet();
			originalAppSettings = Main.ActiveAppSettings;
			if (project != null) originalProjectDesc = project.description;

			showGridLabel = CreateLabel("Show grid", Command.ToggleGrid);
			minimapLabel = CreateLabel("Minimap", Command.ToggleMinimap);
			simStatusLabel = CreateLabel("Sim status", Command.TogglePaused);
			string pinNamesKey = CommandKeys.GetName(Command.TogglePinNames);
			PinDisplayOptions[DisplayMode_TabToggle] = pinNamesKey.Length is > 0 and <= 6 ? pinNamesKey + " to Toggle" : "With Key";

			if (project != null) UI.GetInputFieldState(ID_StepsPerTick).SetText(project.description.Prefs_SimStepsPerClockTick + "", false);
		}

		public static void OpenAtPage(Page page) => ActivePage = page;

		public static Result DrawMenu(Project project)
		{
			DrawSettings.UIThemeDLS theme = DrawSettings.ActiveUITheme;
			MenuHelper.DrawBackgroundOverlay();
			Draw.ID panelID = UI.ReservePanel();

			Vector2 topLeft = UI.Centre + new Vector2(-MenuWidth / 2, (ContentHeight + DrawSettings.ButtonHeight) / 2 + 1);
			string explanation = null;
			Result request = Result.None;

			// ---- Pages ----
			Vector2 pagePos = topLeft;
			for (int i = 0; i < PageNames.Length; i++)
			{
				bool active = i == (int)ActivePage;
				if (UI.Button(PageNames[i], active ? theme.ChipLibraryChipToggleOn : theme.ButtonTheme, pagePos, new Vector2(PageListWidth, PageButtonHeight), true, false, false, Anchor.TopLeft)) ActivePage = (Page)i;
				if (UI.MouseInsideBounds(UI.PrevBounds)) explanation = PageIntros[i];
				pagePos.y -= PageButtonHeight + PageButtonGap;
			}

			// ---- Contents of the page ----
			Vector2 contentTopLeft = topLeft + Vector2.right * (PageListWidth + ColumnGap);
			float contentRight = contentTopLeft.x + ContentWidth;
			bool perProject = ActivePage == Page.Simulation;
			Vector2 headerPos = contentTopLeft + Vector2.down * (PageButtonHeight / 2);
			UI.DrawText(PageNames[(int)ActivePage], theme.FontBold, theme.FontSizeRegular, headerPos, Anchor.TextCentreLeft, headerCol);
			string scope = perProject ? project == null ? "NO PROJECT OPEN" : "THIS PROJECT: " + project.description.ProjectName.ToUpper() : ActivePage is Page.Window or Page.Updates or Page.Keyboard or Page.Help ? "THE GAME" : "EVERY PROJECT";
			float helpWidth = HelpButton.Draw(new Vector2(contentRight, contentTopLeft.y), PageTopics[(int)ActivePage], PageButtonHeight);
			if (helpWidth > 0 && UI.MouseInsideBounds(UI.PrevBounds)) explanation = "The help about this page.";
			UI.DrawText(scope, theme.FontRegular, theme.FontSizeRegular, new Vector2(contentRight - (helpWidth > 0 ? helpWidth + 0.8f : 0), headerPos.y), Anchor.TextCentreRight, dimCol);

			Vector2 rowPos = contentTopLeft + Vector2.down * HeaderHeight;

			if (perProject && project == null)
			{
				DrawWrapped("Open a project to change these. Each project has its own, because they change how its chips behave.", rowPos, ContentWidth, Color.white, 3);
			}
			else
			{
				foreach (Row row in rows[ActivePage]) DrawRow(row, ref rowPos, ref explanation);
			}

			switch (ActivePage)
			{
				case Page.Look when S.Theme == (int)ThemeName.Custom:
					if (DrawWideButton("EDIT CUSTOM THEME", ref rowPos, "Choose the colours of the custom theme.", ref explanation)) request = Result.OpenCustomTheme;
					break;
				case Page.Simulation when project != null:
				{
					InputFieldState stepsField = MenuHelper.LabeledInputField("Steps per half clock tick", Color.white, rowPos, new Vector2(ContentWidth, RowHeight), ID_StepsPerTick, integerInputValidator, settingFieldSize.x, true);
					if (UI.MouseInsideBounds(UI.PrevBounds)) explanation = "How many steps of the simulation the CLOCK stays on, and then off. More steps give slow circuits (like a whole MPU) time to settle.";
					if (int.TryParse(stepsField.text, out int steps)) project.description.Prefs_SimStepsPerClockTick = steps;
					rowPos.y -= RowHeight + RowSpacing;
					break;
				}
				case Page.Updates:
					UI.DrawText($"Installed: DLS Workbench {Main.ModVersion} (a mod of Digital Logic Sim {Main.DLSVersion})", theme.FontRegular, theme.FontSizeRegular, rowPos + Vector2.down * (RowHeight / 2), Anchor.TextCentreLeft, dimCol);
					rowPos.y -= RowHeight + RowSpacing;
					if (DrawWideButton("VERSIONS", ref rowPos, "Every version from 1.7.0 on: what's in each one, known problems, and INSTALL to change to it (also to an older one).", ref explanation)) request = Result.OpenVersions;
					break;
				case Page.Keyboard:
					foreach ((string name, Command command) in KeyboardSummary)
					{
						Vector2 centreLeft = rowPos + Vector2.down * (RowHeight / 2);
						UI.DrawText(name, theme.FontRegular, theme.FontSizeRegular, centreLeft + Vector2.right, Anchor.TextCentreLeft, Color.white);
						UI.DrawText(CommandKeys.GetName(command), theme.FontRegular, theme.FontSizeRegular, new Vector2(contentRight - 1, centreLeft.y), Anchor.TextCentreRight, dimCol);
						rowPos.y -= RowHeight + RowSpacing;
					}

					if (DrawWideButton("CHANGE KEYS", ref rowPos, "Every command, with its key. Click a key to change it.", ref explanation)) request = Result.OpenShortcuts;
					break;
				case Page.Help:
					if (DrawWideButton("OPEN THE HELP", ref rowPos, $"A topic for every feature, and guides. Also {CommandKeys.GetName(Command.Help)} on the board and in the main menu.", ref explanation)) HelpMenu.OpenAt(HelpMenu.StartTopicId);
					break;
			}

			// ---- What the row under the mouse does ----
			Vector2 explanationTopLeft = new(contentTopLeft.x, topLeft.y - (ContentHeight - ExplanationHeight) - 0.5f);
			DrawWrapped(explanation ?? PageIntros[(int)ActivePage], explanationTopLeft, ContentWidth, explanation == null ? dimCol : Color.white, 2);

			// ---- Cancel / confirm ----
			Vector2 buttonTopLeft = new(topLeft.x, topLeft.y - ContentHeight);
			MenuHelper.CancelConfirmResult result = MenuHelper.DrawCancelConfirmButtons(buttonTopLeft, MenuWidth, true);
			MenuHelper.DrawReservedMenuPanel(panelID, Bounds2D.CreateFromTopLeftAndSize(topLeft, new Vector2(MenuWidth, topLeft.y - UI.PrevBounds.Bottom)));

			// Show the changes on the board straight away
			if (project != null) AppPrefs.ApplyTo(ref project.description);

			if (result == MenuHelper.CancelConfirmResult.Cancel)
			{
				bool appChanged = !SameSettings(Main.ActiveAppSettings, originalAppSettings);
				Main.ActiveAppSettings = originalAppSettings;
				ThemePresets.Apply(Main.ActiveAppSettings);
				if (appChanged) Saver.SaveAppSettings(Main.ActiveAppSettings);
				if (project != null) project.description = originalProjectDesc;
				return Result.Closed;
			}

			if (result == MenuHelper.CancelConfirmResult.Confirm || request != Result.None)
			{
				SaveChanges(project);
				return request == Result.None ? Result.Closed : request;
			}

			return Result.None;
		}

		static void SaveChanges(Project project)
		{
			AppSettings s = Main.ActiveAppSettings;
			AppSettings o = originalAppSettings;
			bool windowChanged = s.ResolutionX != o.ResolutionX || s.ResolutionY != o.ResolutionY || s.fullscreenMode != o.fullscreenMode || s.VSyncEnabled != o.VSyncEnabled;
			if (windowChanged) Main.SaveAndApplyAppSettings(s);
			else Saver.SaveAppSettings(s);

			if (project != null) project.UpdateAndSaveProjectDescription(project.description);
			originalAppSettings = Main.ActiveAppSettings;
			if (project != null) originalProjectDesc = project.description;
		}

		static bool SameSettings(AppSettings a, AppSettings b) => Serializer.SerializeAppSettings(a) == Serializer.SerializeAppSettings(b);

		static void DrawRow(Row row, ref Vector2 pos, ref string explanation)
		{
			DrawSettings.UIThemeDLS theme = DrawSettings.ActiveUITheme;
			string[] options = row.Options();
			int index = Mathf.Clamp(row.Get(), 0, options.Length - 1);
			Vector2 size = new(ContentWidth, RowHeight);
			Vector2 centreRight = MenuHelper.DrawLabelSectionOfLabelInputPair(pos, size, row.Label(), Color.white, true);
			bool enabled = row.Enabled?.Invoke() ?? true;
			int newIndex = UI.WheelSelector(index, options, centreRight, new Vector2(settingFieldSize.x, RowHeight), theme.OptionsWheel, Anchor.CentreRight, true, enabled);
			if (newIndex != index) row.Set(newIndex);

			if (UI.MouseInsideBounds(Bounds2D.CreateFromTopLeftAndSize(pos, size))) explanation = row.Explanation;
			pos.y -= RowHeight + RowSpacing;
		}

		static bool DrawWideButton(string text, ref Vector2 pos, string hoverText, ref string explanation)
		{
			bool pressed = UI.Button(text, DrawSettings.ActiveUITheme.ButtonTheme, pos, new Vector2(ContentWidth, DrawSettings.ButtonHeight), true, false, false, Anchor.TopLeft);
			if (UI.MouseInsideBounds(UI.PrevBounds)) explanation = hoverText;
			pos.y -= DrawSettings.ButtonHeight + RowSpacing;
			return pressed;
		}

		// Text broken into lines that fit the width (words that don't fit after the last line are left out)
		public static void DrawWrapped(string text, Vector2 topLeft, float width, Color col, int maxLines)
		{
			DrawSettings.UIThemeDLS theme = DrawSettings.ActiveUITheme;
			float lineHeight = theme.FontSizeRegular * 1.45f;
			List<string> lines = WrapText(text, width, theme.FontSizeRegular, theme.FontRegular);

			for (int i = 0; i < Mathf.Min(maxLines, lines.Count); i++)
			{
				UI.DrawText(lines[i], theme.FontRegular, theme.FontSizeRegular, topLeft + Vector2.down * (lineHeight * (i + 0.5f)), Anchor.TextCentreLeft, col);
			}
		}

		public static List<string> WrapText(string text, float width, float fontSize, FontType font)
		{
			List<string> lines = new();
			string line = string.Empty;

			foreach (string word in text.Split(' '))
			{
				string candidate = line.Length == 0 ? word : line + " " + word;
				if (UI.CalculateTextSize(candidate, fontSize, font).x <= width)
				{
					line = candidate;
					continue;
				}

				if (line.Length > 0) lines.Add(line);
				line = word;

				// A word too long for a line by itself (such as a folder path) is broken where it has to be
				while (line.Length > 1 && UI.CalculateTextSize(line, fontSize, font).x > width)
				{
					int fit = line.Length - 1;
					while (fit > 1 && UI.CalculateTextSize(line.Substring(0, fit), fontSize, font).x > width) fit--;
					lines.Add(line.Substring(0, fit));
					line = line.Substring(fit);
				}
			}

			if (line.Length > 0) lines.Add(line);
			return lines;
		}

		static int B(bool b) => b ? 1 : 0;

		static int SpeedIndex(int percent)
		{
			int p = percent <= 0 ? 100 : percent;
			int best = 0;
			for (int i = 1; i < SpeedValues.Length; i++)
			{
				if (Mathf.Abs(SpeedValues[i] - p) < Mathf.Abs(SpeedValues[best] - p)) best = i;
			}

			return best;
		}

		static int ResolutionIndex()
		{
			int best = 0;
			for (int i = 1; i < Resolutions.Length; i++)
			{
				if (Mathf.Abs(Resolutions[i].x - S.ResolutionX) < Mathf.Abs(Resolutions[best].x - S.ResolutionX)) best = i;
			}

			return best;
		}

		public static void HandleKeyboardShortcuts()
		{
			bool inPrefsMenu = UIDrawer.ActiveMenu == UIDrawer.MenuType.Preferences;
			bool anyChange = false;

			if (KeyboardShortcuts.ToggleGridShortcutTriggered)
			{
				Project.ActiveProject.ToggleGridDisplay();
				Main.ActiveAppSettings.Grid = Project.ActiveProject.description.Prefs_GridDisplayMode; // (the grid is the same in every project)
				anyChange = true;
			}

			if (KeyboardShortcuts.SimPauseToggleShortcutTriggered)
			{
				Project.ActiveProject.description.Prefs_SimPaused = !Project.ActiveProject.description.Prefs_SimPaused;
				anyChange = true;
			}

			if (anyChange && !inPrefsMenu) Project.ActiveProject.SaveCurrentProjectDescription();
		}

		public static bool ValidateIntegerInput(string s)
		{
			if (string.IsNullOrEmpty(s)) return true;
			if (s.Contains(" ")) return false;
			return int.TryParse(s, out _);
		}

		// For the help: what a page is for, and each of its settings with what it does and its choices
		public static string PageIntro(Page page) => PageIntros[(int)page];
		public static string PageName(Page page) => PageNames[(int)page];

		public static List<(string label, string explanation, string[] options)> DescribePage(Page page)
		{
			// (the labels that show a key are given their plain names for this)
			(string grid, string minimap, string status) = (showGridLabel, minimapLabel, simStatusLabel);
			(showGridLabel, minimapLabel, simStatusLabel) = ("Show grid", "Minimap", "Sim status");
			try
			{
				return CreateRows()[page].Select(row => (row.Label(), row.Explanation, row.Options?.Invoke())).ToList();
			}
			finally
			{
				(showGridLabel, minimapLabel, simStatusLabel) = (grid, minimap, status);
			}
		}

		static string CreateLabel(string name, Command command) => name + UI.CreateColouredText("  " + CommandKeys.GetName(command), new Color(1, 1, 1, 0.3f));
	}
}
