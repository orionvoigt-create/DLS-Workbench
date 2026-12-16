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

		static readonly Color headerCol = new(0.46f, 1, 0.54f);
		static readonly Color keyCol = new(1, 0.85f, 0.45f);

		static readonly Page[] pages =
		{
			new("GUIDE",
				Header("MAKING A CHIP"),
				new Line("Place a part", "Click it at the bottom, then click where you want it."),
				new Line("Connect pins", "Click one pin, then the other. Click in between for corners."),
				new Line("Join wires", "Start or end a wire on another wire."),
				new Line("Try it out", "Click an input to switch it on or off."),
				new Line("Save it", "Ctrl+S. Then you can use it as a part in other chips."),
				Header("CHIPS WITH REAL PINOUTS"),
				new Line("Name and number", "Right-click an input or output: LABEL & NUMBER."),
				new Line("Arrange the pins", "Save with CUSTOMIZE, and drag pins to any side of the chip."),
				new Line("Read the datasheet", "Right-click a chip: PINOUT shows what each pin does."),
				new Line("Pins you don't need", "Right-click a pin of a chip: NOT USED puts a cross on it."),
				new Line("See how it works", "Right-click a chip: VIEW looks inside, OPEN lets you change it."),
				new Line("Use another chip", "Right-click: REPLACE CHIP keeps the wires if the pins fit."),
				Header("IF SOMETHING GOES WRONG"),
				new Line("Undo", "Ctrl+Z. Works for names, colours and the contents of a ROM too."),
				new Line("Older saves", "The library keeps the last 20 saves of every chip."),
				new Line("After a crash", "Open the project again, and you can get unsaved work back.")),
			new("MOUSE",
				Header("MOVING AROUND"),
				new Line("Scroll wheel", "Zoom in and out. Or hold Alt and drag with the right button."),
				new Line("Drag, middle button", "Move around. Or hold Alt and drag with the left button."),
				Header("PLACING AND MOVING"),
				new Line("Hold Shift", "Place several of the same part. Keeps wires and moves straight."),
				new Line("Hold Ctrl", "Snap to the grid."),
				new Line("Scroll wheel", "Changes the space between parts, when placing more than one."),
				new Line("Shift+click a folder", "Takes the first chip from a folder at the bottom."),
				Header("SELECTING"),
				new Line("Drag", "Selects everything in the box."),
				new Line("Shift+click", "Adds to what's already selected."),
				Header("LOOKING"),
				new Line("Hover over a wire", "Shows its name, its value, and everything it's connected to."),
				new Line("Hover over a pin", "Shows its name and what it does."),
				Header("RIGHT-CLICK"),
				new Line("Wire", "Give it a label, change its shape, or delete it."),
				new Line("Input or output", "Name, number, colour, size, and switch or push button."),
				new Line("Chip or its pins", "Everything that you can do with them.")),
			new("KEYS",
				Header("SIMULATION"),
				new Line("Ctrl+Space", "Pause or run."),
				new Line("Space", "Do a single step."),
				new Line("Right arrow", "Run until right before the next tick of the clock."),
				Header("MENUS"),
				new Line("Ctrl+N, Ctrl+S", "New chip, save chip."),
				new Line("Ctrl+F", "Find a chip. Enter places it, Shift+Enter opens it."),
				new Line("Ctrl+L, Ctrl+P", "Library, preferences."),
				new Line("Ctrl+Q", "Back to the main menu."),
				new Line("F1", "This help."),
				Header("EDITING"),
				new Line("Ctrl+Z, Ctrl+Shift+Z", "Undo, redo."),
				new Line("Shift+D", "Duplicate what's selected."),
				new Line("Backspace, Delete", "Delete what's selected, or the last corner of a new wire."),
				new Line("Enter", "Done with changing the shape of a wire."),
				new Line("Escape", "Cancel, close a menu, or leave the chip you're looking into."),
				Header("VIEW"),
				new Line("Ctrl+G, Ctrl+R", "Show the grid, show the whole chip."),
				new Line("Tab", "Show the names of pins (choose this in the preferences)."),
				new Line("Alt+Enter", "Full screen.")),
			new("LABELS AND PARTS",
				Header("TYPING LABELS"),
				new Line("Ctrl+B", "Bar above the letters, for pins that are active when low."),
				new Line("Ctrl+Equals", "Small and low, like the 2 in H2O. Or Ctrl+Shift+Minus."),
				new Line("Ctrl+Shift+Equals", "Small and high."),
				Header("PARTS"),
				new Line("IN-1 and BUTTON", "Stays on until you click again, or only while you hold it."),
				new Line("IN-8 and OUT-8", "Show the names of the pins they're connected to."),
				new Line("", "Right-click a single bit to give it a name of your own."),
				new Line("I/O", "Sends or receives. Click the arrow to change the direction."),
				new Line("ALWAYS 1, ALWAYS 0", "For inputs that never change."),
				new Line("KEY", "Is on while you hold a key on your keyboard."),
				new Line("CLOCK", "Goes on and off by itself. Set its speed at the top."),
				new Line("3-STATE BUFFER", "Lets several chips share a wire, one at a time."),
				Header("ROM"),
				new Line("Right-click: EDIT", "One row per address. Enter goes to the next row."),
				new Line("PASTE ALL", "Puts in a whole program that you've copied, one value per line.")),
			new("ABOUT",
				Header("DIGITAL LOGIC SIM"),
				new Line("Made by", "Sebastian Lague"),
				new Line("Version", Main.DLSVersion.ToString()),
				Header("PINOUT MOD"),
				new Line("Version", Main.ModVersion.ToString()),
				new Line("What it adds", "Chips with pins, labels and datasheets like real ones."),
				new Line("", "It's unofficial: please don't report its bugs to Sebastian."),
				new Line("Updates", "The main menu tells you when there's a new version."),
				new Line("Download and news", "github.com/orionvoigt-create/Digital-Logic-Sim-Pinout"),
				new Line("Your saves", "Are separate from those of the original game."),
				new Line("Ctrl+Alt+Shift+O", "Opens the folder that they're in."))
		};

		public static readonly string[] PageNames = pages.Select(p => p.Name).ToArray();

		static int activePageIndex;
		static int openedFrame;

		// Must be called when the menu is opened
		public static void OnMenuOpened()
		{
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

				for (int i = 0; i < pages.Length; i++)
				{
					Vector2 tabPos = topLeft + Vector2.right * (i * (tabWidth + DefaultButtonSpacing));
					ButtonTheme tabTheme = i == activePageIndex ? theme.MenuButtonTheme : theme.ButtonTheme;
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
						if (line.Key.Length > 0) UI.DrawText(line.Key, theme.FontRegular, theme.FontSizeRegular, rowPos, Anchor.TextCentreLeft, keyCol);
						UI.DrawText(line.Text, theme.FontRegular, theme.FontSizeRegular, rowPos + Vector2.right * keyColumnWidth, Anchor.TextCentreLeft, Color.white);
					}

					rowPos += Vector2.down * rowHeight;
				}

				// ---- Close button ----
				Vector2 buttonPos = topLeft + Vector2.down * (ButtonHeight + contentHeight + DefaultButtonSpacing);
				bool close = UI.Button("CLOSE", theme.ButtonTheme, buttonPos, new Vector2(totalWidth, ButtonHeight), true, false, false, Anchor.TopLeft);

				MenuHelper.DrawReservedMenuPanel(panelID, UI.GetCurrentBoundsScope());

				bool closeShortcut = KeyboardShortcuts.CancelShortcutTriggered || KeyboardShortcuts.HelpShortcutTriggered;
				return close || (closeShortcut && Time.frameCount > openedFrame);
			}
		}

		static Line Header(string text) => new(text, null);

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
