using System.Linq;
using DLS.Game;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// Short guide and list of all shortcuts. Can be opened from the main menu, and while working on a project.
	public static class HelpMenu
	{
		const float keyColumnWidth = 23;
		const float textColumnWidth = 63;
		const float totalWidth = keyColumnWidth + textColumnWidth;
		const float rowHeight = 2;
		const int rowCount = 21;
		const string KeysPageName = "KEYS";

		static readonly Color headerCol = new(0.46f, 1, 0.54f);
		static readonly Color keyCol = new(1, 0.85f, 0.45f);

		static Page[] pages = CreatePages();

		// (the keys can be changed by the player, so this is done each time the menu is opened)
		static Page[] CreatePages() => new Page[]
		{
			new("GUIDE",
				Header("MAKING A CHIP"),
				new Line("Place a part", "Click it in the parts panel, then click where you want it."),
				new Line("Gates", "NAND to NOT are in the bar at the bottom of the board."),
				new Line("New chip", "+ after the tabs at the top."),
				new Line("Connect pins", "Click one pin, then the other. Click in between for corners."),
				new Line("Join wires", "Start or end a wire on another wire."),
				new Line("Try it out", "Click an input to switch it on or off."),
				new Line("Save it", "MENU (top left): SAVE CHIP. Then it's a part for other chips."),
				Header("CHIPS WITH REAL PINOUTS"),
				new Line("Name and number", "Right-click an input or output: LABEL & NUMBER."),
				new Line("Describe a pin", "Right-click it: DESCRIPTION. It's in the chip's datasheet."),
				new Line("Arrange the pins", "Save with CUSTOMIZE, and drag pins to any side of the chip."),
				new Line("Read the datasheet", "Right-click a chip: PINOUT shows what each pin does."),
				new Line("Pins you don't need", "Right-click a pin of a chip: NOT USED puts a cross on it."),
				new Line("See how it works", "Right-click a chip: VIEW looks inside. OPEN runs and edits it."),
				new Line("Use another chip", "Right-click: REPLACE CHIP keeps the wires if the pins fit."),
				Header("IF SOMETHING GOES WRONG"),
				new Line("Undo", "Works for names, colours and the contents of a ROM too."),
				new Line("Older saves", "The library keeps the last 20 saves of every chip."),
				new Line("After a crash", "Open the project again, and you can get unsaved work back.")),
			new("TOOLS",
				Header("WITH SEVERAL PARTS SELECTED"),
				new Line("ALIGN, SPACE", "Put them in line, or leave the same space between them."),
				new Line("TIDY WIRES", "Finds better paths for the wires. Right-click works for one."),
				new Line("AREA", "Puts a coloured box with a title around them."),
				new Line("MAKE CHIP", "Turns them into a chip of their own. The wires stay connected."),
				new Line("Copy and paste", "Works between chips too."),
				Header("WIRES"),
				new Line("Several at once", "Shift+click the first and the last pin, then drag from one."),
				new Line("Moving a chip", "Wires with square corners keep them when you move a chip."),
				Header("RIGHT-CLICK"),
				new Line("A chip: FOLD PINS", "D7 to D0 become one wide pin, with one thick wire."),
				new Line("A chip: UNPACK", "Replaces it with the parts that it's made of."),
				new Line("Empty space: NOTE", "Writes something next to your circuit."),
				Header("OPENING A CHIP (RIGHT-CLICK IT)"),
				new Line("OPEN", "Its own page, starting from what it's doing right now."),
				new Line("VIEW, EDIT", "VIEW runs it by itself. EDIT changes it, then SAVE."),
				new Line("SAVE, BACK", "SAVE says first what changes in other chips. BACK: the board."),
				Header("SEVERAL CHIPS"),
				new Line("OPEN IN TAB", "Each chip gets a tab at the top. A dot means unsaved changes."),
				new Line("Close a tab", "Click the cross, or use the middle mouse button.")),
			new("LIBRARY",
				Header("THE PARTS PANEL"),
				new Line("Click or drag a chip", "Places it. Point at one to see its pinout."),
				new Line("LIBRARY", "At the top of the panel: open, rename, sort and share chips."),
				new Line("A chip's page", "Click a pin to name or describe it. EDIT: the description."),
				new Line("Search", "Type part of a name. Enter places the first one."),
				new Line("Tabs", "One for each bar, and All for the whole library."),
				new Line("Edge of the panel", "Drag it to make the panel wider. \u00ab hides it."),
				new Line("Long folder names", "End in \u2026. Point at one to see the whole name."),
				Header("THE GATES BAR"),
				new Line("NAND to NOT", "Click one, then the board. \u25bc folds it, PREFS hides it."),
				new Line("Which chip", "Yours that works like that gate. Grey: not made yet."),
				new Line("Gates folder", "Has all the gates. Since 1.13.0, other folders don't."),
				Header("BARS"),
				new Line("STAR", "Puts a chip or a whole folder on the bar that's shown."),
				new Line("Change the order", "Drag things around under STARRED."),
				new Line("More than one bar", "STARRED: NEW BAR. For example, one for gates, one for memory."),
				Keys("Go to the next bar.", Command.NextBar),
				Header("FOLDERS"),
				new Line("Move something", "Drag a chip or folder up, down, or into another folder."),
				new Line("New folder", "Folders can have folders inside them.")),
			new("MOUSE",
				Header("MOVING AROUND"),
				new Line("Drag, right button", "Move around (also the middle button). A click opens a menu."),
				new Line("Scroll wheel", "Zoom. Touchpad: two fingers move, a pinch zooms."),
				new Line("Drag to the edge", "The view follows a wire or part that you drag there."),
				Header("PLACING AND MOVING"),
				new Line("Hold Shift", "Place several of the same part. Keeps wires and moves straight."),
				new Line("Hold Ctrl", "Snap to the grid."),
				new Line("Scroll wheel", "Changes the space between parts, when placing more than one."),
				new Line("Shift+click a folder", "Takes the first chip from a folder in the parts panel."),
				Header("SELECTING AND LOOKING"),
				new Line("Drag", "Selects everything in the box. Shift+click adds to it."),
				new Line("Hover over a wire", "Shows its name, its value, and everything it's connected to."),
				new Line("Hover over a pin", "Shows its name and what it does."),
				Header("RIGHT-CLICK"),
				new Line("Wire", "Give it a label, change its shape, tidy it, or delete it."),
				new Line("Anything else", "Everything that you can do with it."),
				Header("TOUCHSCREEN"),
				new Line("Tap, drag", "Like the mouse. On empty space, dragging moves the view."),
				new Line("Press and hold", "The right-click menu. Hold, then drag: select a box."),
				new Line("Two fingers", "Pinch to zoom, move to pan. Over a list they scroll it.")),
			new(KeysPageName,
				Header("SIMULATION"),
				Keys("Pause or run. A single step.", Command.TogglePaused, Command.Step),
				Keys("Run until right before the next tick of the clock.", Command.ClockTick),
				Header("CHIPS AND MENUS"),
				Keys("New chip, save chip, library.", Command.NewChip, Command.Save, Command.Library),
				Keys("Find a chip. Enter places it, Shift+Enter opens it.", Command.FindChip),
				Keys("Preferences, main menu, this help.", Command.Preferences, Command.MainMenu, Command.Help),
				Keys("Go to the next open chip, close this one.", Command.NextTab, Command.CloseTab),
				Header("EDITING"),
				Keys("Undo, redo.", Command.Undo, Command.Redo),
				Keys("Copy, cut, paste.", Command.Copy, Command.Cut, Command.Paste),
				Keys("Duplicate what's selected, select everything.", Command.Duplicate, Command.SelectAll),
				Keys("Rotate, mirror. Also while placing a part.", Command.Rotate, Command.Mirror),
				Keys("Delete what's selected, or the last corner of a new wire.", Command.Delete),
				Keys("Hold for the parts that you've used lately.", Command.RecentParts),
				new Line("Escape, Enter", "Cancel or go back. Done with changing the shape of a wire."),
				Header("VIEW"),
				Keys("Find something in this chip.", Command.FindInChip),
				Keys("Show the whole chip, show the grid, minimap on or off.", Command.ResetCamera, Command.ToggleGrid, Command.ToggleMinimap),
				Keys("Show the names of pins (choose this in the preferences).", Command.TogglePinNames)),
			new("PARTS",
				Header("TYPING LABELS"),
				new Line("Ctrl+B", "Bar above the letters, for pins that are active when low."),
				new Line("Ctrl+Equals", "Small and low, like the 2 in H2O. Or Ctrl+Shift+Minus."),
				new Line("Ctrl+Shift+Equals", "Small and high."),
				Header("PARTS"),
				new Line("PIN", "Turns into an input or output when you connect it."),
				new Line("DIRECTION & BITS", "Right-click it: input, output or I/O, with 1 to 32 bits."),
				new Line("Pins with many bits", "Show the names of the pins they're connected to."),
				new Line("", "Right-click a single bit to give it a name of your own."),
				new Line("I/O", "Sends or receives. Click the arrow to change the direction."),
				new Line("8-1BIT, 1-8BIT, BUS", "Can have other sizes as well. Right-click: BITS."),
				new Line("ALWAYS 1, ALWAYS 0", "For inputs that never change."),
				new Line("BUTTON, KEY", "On while you hold it, or while you hold a key on the keyboard."),
				new Line("CLOCK", "Goes on and off by itself. Right-click: SPEED, like 2 Hz."),
				new Line("3-STATE BUFFER", "Lets several chips share a wire, one at a time."),
				new Line("HEX DISPLAY", "Shows 8 bits as two digits, 00 to FF."),
				new Line("RAM", "Memory with up to 64K rows. Right-click: SIZE."),
				Header("ROM"),
				new Line("Right-click: EDIT", "One row per address. Enter goes to the next row."),
				new Line("PASTE ALL", "Puts in a whole program that you've copied, one value per line.")),
			new("SIGNALS",
				Header("WHAT A WIRE CAN SHOW"),
				new Line("Dark or bright red", "Off (0) or on (1)."),
				new Line("Black", "Not driven: nothing sends a signal here right now."),
				new Line("Turquoise", "Unknown: it could be 0 or 1, so the game doesn't guess."),
				Header("WHERE UNKNOWN SIGNALS COME FROM"),
				new Line("No wire", "An input that isn't connected. Use ALWAYS 0 or ALWAYS 1."),
				new Line("Nothing drives it", "A chip reads a black wire, like one whose buffers are all off."),
				new Line("Finding the cause", "Follow the turquoise wires back to where they start."),
				Header("PREFERENCES > SIMULATION (EACH PROJECT HAS ITS OWN)"),
				new Line("Unwired inputs", "COUNT AS 0 treats them as off, like older versions did."),
				new Line("Same result every run", "Good for finding a fault. Without it, flip-flops and RAM"),
				new Line("", "start with random values, like real ones."),
				Header("TRYING THINGS OUT"),
				new Line("STEP", "One step: each gate reacts once."),
				new Line("TICK", "Runs until the clock goes on the next time."),
				new Line("Speed", "Drag at the top. All the way to the right is as fast as it can.")),
			new("TESTING",
				Header("RIGHT-CLICK A WIRE OR PIN"),
				new Line("RECORD", "Draws its signal over time, in the signal recorder."),
				new Line("PROBE", "Shows its value next to it. Double-click for hex or decimal."),
				new Line("STOP WHEN", "Pauses as soon as it becomes 1, 0, or a number you choose."),
				new Line("TRACE", "Lights up everything it reaches. TRACE BACK: where it's from."),
				Header("RIGHT-CLICK A CHIP"),
				new Line("TRUTH TABLE", "What comes out for every input. COPY copies it as text."),
				new Line("EXPLAIN", "What the chip does, as a formula and in words."),
				Header("AT THE TOP"),
				new Line("FAULTS", "Marks outputs that fight, open inputs, unknown values,"),
				new Line("", "and inputs that change too close to the clock."),
				new Line("REWIND", "Keeps every step, so that < can go back. Running on from"),
				new Line("", "there forgets what came after."),
				Header("LIBRARY"),
				new Line("SAVE ANSWERS", "Remembers what a chip should do: it's tested after saves."),
				new Line("OLDER SAVES: COMPARE", "Marks what has changed in the chip since then."),
				new Line("Inside chips", "All of these work while you're looking inside a chip too."),
				Header("LABEL CHECKER"),
				new Line("CHECK", "Lists pins without a name, and pins that share one.")),
			new("PROGRAMS",
				Header("RIGHT-CLICK THE MPU: PROGRAM"),
				new Line("ROWS", "Each row in hex and in words, with a note. Lit while it runs."),
				new Line("WORDS", "Write it in INSTRUCTIONS or SIMPLE. LOAD puts it in the ROM."),
				new Line("", "The line under it says what's wrong, and where."),
				new Line("MEMORY", "All the RAM inside the MPU and on the board."),
				new Line("SAVE, OPEN", "Programs are files in the project's Programs folder."),
				new Line("EXAMPLES", "Programs that come with the game, for both MPUs."),
				Header("SIMPLE"),
				new Line("x = 5, x = y + 3", "Also -, and, or, xor. x = input reads the board."),
				new Line("show x", "Puts x on the board's display."),
				new Line("repeat 5 times", "Does the lines up to end 5 times. forever: over and over."),
				new Line("if x is less than y", "Also is, is not, is more than. else is optional. Then end."),
				new Line("while x is not 0", "Does the lines up to end as long as it's true."),
				Header("NEW PARTS"),
				new Line("SWITCHES, DIAL, PAD", "Set a number with the mouse: click, drag or scroll, type."),
				new Line("LED BAR, DICE", "8 lights for 8 bits. A random number each time CLK goes on."),
				new Line("TEXT SCREEN", "20 lines of 40 letters. CHAR is written when CLK goes on."),
				new Line("8-Bit MPU 2", "4 registers, a stack, interrupts. Try MPU Board 2.")),
			new("SHARING",
				Header("SHARE A CHIP (LIBRARY: EXPORT)"),
				new Line("SHARE", "One .dlschip file with the chip and every chip inside it."),
				new Line("", "It's in the Shared Chips folder, ready to send to someone."),
				new Line("Adding one", "Drop the file on the game, or use ADD SHARED CHIP."),
				new Line("", "Your own chips are never changed: if one has the same name,"),
				new Line("", "the new one is added as NAME (shared). Folder: SHARED."),
				Header("DATASHEET (LIBRARY: EXPORT)"),
				new Line("DATASHEET", "A page like a real chip's: pinout, pins, what it does"),
				new Line("", "(a truth table or a timing diagram), what's inside, where"),
				new Line("", "it's used. It opens in your browser, ready to print."),
				Header("VERSIONS"),
				new Line("NEW VERSION", "Makes X v2: change it without changing the chips that use X."),
				new Line("SWITCH ALL", "Puts it in the place of older versions, in every chip."),
				new Line("", "Chips that use a pin it doesn't have are left as they are."),
				new Line("", "What they were before is in OLDER SAVES."),
				Header("LOOKS (PREFERENCES > LOOK AND WIRES)"),
				new Line("Theme", "Dark, Light, Blueprint, Green Screen, or your own colours."),
				new Line("Wire colours", "BY JOB: data green, address blue, clock yellow, control red.")),
			new("EXTRAS",
				Header("LARGE CHIPS"),
				new Line("Minimap", "Click it to go somewhere else. It's there when needed."),
				new Line("Find in this chip", "Looks for parts, pins, wires and notes by name."),
				Header("ZOOM INTO CHIPS (PREFERENCES > EDITING)"),
				new Line("Zoom into chips", "ON: scroll in on a chip to look inside it, as with VIEW."),
				new Line("", "Scroll back out to leave it. It's OFF until you turn it on."),
				Header("CHIP FROM TABLE (IN THE LIBRARY)"),
				new Line("The table", "Name the pins, then click outputs: 0, 1 or X (don't care)."),
				new Line("BUILD", "Builds it from your own NOT, AND and OR chips."),
				new Line("", "It goes in FROM TABLES, with the table saved as its answers."),
				Header("REAL CHIPS AND FPGAS (LIBRARY: EXPORT)"),
				new Line("SHOPPING LIST", "74HC chips to buy, where they go on breadboards, every wire."),
				new Line("", "A page for your browser, in the Shopping Lists folder."),
				new Line("VERILOG", "The chip as Verilog for FPGA tools, and a test bench for it."),
				new Line("", "In the Verilog folder. Every CLOCK becomes the clk input."),
				Header("HOW A CHIP LOOKS"),
				new Line("SAVE: CUSTOMIZE", "Size, colour, where the pins go, and where the name goes."),
				new Line("Shape", "Draws the chip as an AND, OR, XOR or NOT symbol."),
				new Line("Description", "Library: EDIT. Its first sentence heads the datasheet.")),
			new("ABOUT",
				Header("DIGITAL LOGIC SIM"),
				new Line("Made by", "Sebastian Lague"),
				new Line("Version", Main.DLSVersion.ToString()),
				Header("DLS WORKBENCH"),
				new Line("Version", Main.ModVersion.ToString()),
				new Line("What it adds", "Chips like real ones, with pinouts, and tools to test them."),
				new Line("", "It's unofficial: please don't report its bugs to Sebastian."),
				new Line("Before 1.7.0", "It was called the Pinout mod."),
				new Line("Updates", "The game tells you when there's a new version."),
				new Line("VERSIONS", "In the main menu: any version from 1.7.0 on, also older ones."),
				new Line("Preferences", "The same in every project, except SIMULATION."),
				new Line("Download and news", "github.com/orionvoigt-create/DLS-Workbench"),
				new Line("Your saves", "Are separate from those of the original game."),
				new Line("Ctrl+Alt+Shift+O", "Opens the folder that they're in."),
				new Line("Alt+Enter", "Full screen."))
		};

		public static readonly string[] PageNames = pages.Select(p => p.Name).ToArray();

		static int activePageIndex;
		static int openedFrame;

		// Must be called when the menu is opened
		public static void OnMenuOpened()
		{
			pages = CreatePages();
			activePageIndex = 0;
			openedFrame = Time.frameCount;
		}

		public static void DrawMenu()
		{
			if (DrawContents()) UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
		}

		// Returns true if the menu should be closed
		public static bool DrawContents()
		{
			UIThemeDLS theme = ActiveUITheme;
			const float contentHeight = rowHeight * rowCount;

			MenuHelper.DrawBackgroundOverlay();
			Draw.ID panelID = UI.ReservePanel();

			using (UI.BeginBoundsScope(true))
			{
				// ---- Page buttons ----
				Vector2 topLeft = UI.Centre + new Vector2(-totalWidth / 2, contentHeight / 2 + ButtonHeight);
				float tabWidth = (totalWidth - DefaultButtonSpacing * (pages.Length - 1)) / pages.Length;
				// Every tab's name fits: if the longest doesn't at the usual size, all of them get the same smaller size
				float tabFontScale = 1;
				foreach (Page page in pages) tabFontScale = Mathf.Min(tabFontScale, (tabWidth - 1) / Mathf.Max(0.01f, UI.CalculateTextSize(page.Name, theme.ButtonTheme.fontSize, theme.ButtonTheme.font).x));

				for (int i = 0; i < pages.Length; i++)
				{
					Vector2 tabPos = topLeft + Vector2.right * (i * (tabWidth + DefaultButtonSpacing));
					ButtonTheme tabTheme = i == activePageIndex ? theme.MenuButtonTheme : theme.ButtonTheme;
					tabTheme.fontSize *= tabFontScale;
					if (UI.Button(pages[i].Name, tabTheme, tabPos, new Vector2(tabWidth, ButtonHeight), true, false, false, Anchor.TopLeft)) activePageIndex = i;
				}

				// ---- Text ----
				Vector2 rowPos = topLeft + Vector2.down * (ButtonHeight + rowHeight);
				foreach (Line line in pages[activePageIndex].Lines)
				{
					if (line.IsHeader)
					{
						UI.DrawText(line.Key, theme.FontBold, theme.FontSizeRegular, rowPos, Anchor.TextCentreLeft, headerCol);
					}
					else
					{
						if (line.Key.Length > 0) DrawKey(line.Key, rowPos);
						UI.DrawText(line.Text, theme.FontRegular, theme.FontSizeRegular, rowPos + Vector2.right * keyColumnWidth, Anchor.TextCentreLeft, Color.white);
					}

					rowPos += Vector2.down * rowHeight;
				}

				// ---- Close button ----
				Vector2 buttonPos = topLeft + Vector2.down * (ButtonHeight + contentHeight + DefaultButtonSpacing);
				bool canChangeKeys = pages[activePageIndex].Name == KeysPageName && UIDrawer.ActiveMenu == UIDrawer.MenuType.Help; // (not from the main menu)
				float buttonWidth = canChangeKeys ? (totalWidth - DefaultButtonSpacing) / 2 : totalWidth;

				if (canChangeKeys)
				{
					bool changeKeys = UI.Button("CHANGE KEYS", theme.ButtonTheme, buttonPos, new Vector2(buttonWidth, ButtonHeight), true, false, false, Anchor.TopLeft);
					if (changeKeys)
					{
						ShortcutsMenu.OpenedFromPreferences = false;
						UIDrawer.SetActiveMenu(UIDrawer.MenuType.Shortcuts);
					}
					buttonPos.x += buttonWidth + DefaultButtonSpacing;
				}

				bool close = UI.Button("CLOSE", theme.ButtonTheme, buttonPos, new Vector2(buttonWidth, ButtonHeight), true, false, false, Anchor.TopLeft);

				MenuHelper.DrawReservedMenuPanel(panelID, UI.GetCurrentBoundsScope());

				bool closeShortcut = KeyboardShortcuts.CancelShortcutTriggered || KeyboardShortcuts.HelpShortcutTriggered;
				return close || (closeShortcut && Time.frameCount > openedFrame);
			}
		}

		static void DrawKey(string text, Vector2 pos)
		{
			const float maxWidth = keyColumnWidth - 1;
			UIThemeDLS theme = ActiveUITheme;

			// Keys that the player has chosen might be longer than the original ones
			float width = UI.CalculateTextSize(text, theme.FontSizeRegular, theme.FontRegular).x;
			float fontSize = theme.FontSizeRegular * Mathf.Min(1, maxWidth / width);
			UI.DrawText(text, theme.FontRegular, fontSize, pos, Anchor.TextCentreLeft, keyCol);
		}

		static Line Header(string text) => new(text, null);

		// Description of one or more commands, in the same order as in the text
		static Line Keys(string text, params Command[] commands) => new(string.Join(", ", commands.Select(GetKeyNames)), text);

		static string GetKeyNames(Command command)
		{
			string names = CommandKeys.GetAllNames(command);
			return names.Length == 0 ? "-" : names; // (the player might have removed the key)
		}

		class Page
		{
			public readonly string Name;
			public readonly Line[] Lines;

			public Page(string name, params Line[] lines)
			{
				Name = name;
				Lines = lines;
			}
		}

		readonly struct Line
		{
			public readonly string Key;
			public readonly string Text; // null if this is a header
			public bool IsHeader => Text == null;

			public Line(string key, string text)
			{
				Key = key;
				Text = text;
			}
		}
	}
}
