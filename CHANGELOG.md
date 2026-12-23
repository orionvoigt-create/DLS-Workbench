# Change list

Everything that's different from the original [Digital Logic Sim](https://github.com/SebLague/Digital-Logic-Sim) 2.1.6, newest first.

## 1.16.0 (23 December 2026)

The last of five releases of fixes and polish: the game now explains every feature itself, with a help that has a topic for each one, guides, hints on buttons and ? buttons in menus, and the same text on GitHub. Explained in [Help in the game](docs/help.md).

### The help
- **A topic for every feature**, instead of three pages (GUIDE, TOOLS, KEYS): every button, menu entry, part, setting and tool, in groups like the game's (Getting started, The editor, Parts, Wires, Testing, Programs and the MPU, Sharing, Extras, Preferences, Guides, About).
- **Search**: type words, and it lists the topics with all of them, the best first. Enter shows the first one.
- **Your keys** are in the text, as you've set them. **See also** links go to the topics that belong together.
- Opens with **F1** on the board and in the main menu, **MENU > HELP**, **HELP** in the main menu, and the new ? buttons. Closing it goes back to where you were.
- **Ten guides**: clocks and edges, a register, a counter, a shared bus, an ALU, memory and addresses, driving a display, a program in ROM, finding a fault, and planning a bigger chip. They use the example chips as examples.

### Hints, ? buttons and tips
- **Hints**: rest the mouse on a button for a moment and a box says what it does, in the help's words. On the board, in MENU, in right-click menus, in the library, when saving, in CUSTOMIZE, in CHIP FROM TABLE and in the main menu.
- **? buttons** at the top right of the preferences (each page), the library, TRUTH TABLE, OLDER SAVES, CHIP FROM TABLE, VERSIONS, the program window, the signal recorder and FAULTS. Closing the help goes back to that menu as it was, also to unconfirmed changes in the preferences.
- **A tip** under the buttons of the main menu, a different one each time.
- **Preferences > HELP** (a new page) turns each of them off, and has OPEN THE HELP.

### On GitHub
- **[Features A to Z](docs/features.md)** and **[Guides](docs/guides.md)**: the help's text, made from the game's own, so they always say the same. Pictures of the help in [Help in the game](docs/help.md).

### Fixes
- In the main menu, Escape in the help goes back to the screen it was opened from. Before, it always went to the main screen.
- In the main menu, the line at the bottom (who made the game, and the version) no longer shows through the help.

## 1.15.0 (23 December 2026)

The fourth of five releases of fixes and polish: datasheets laid out like a real chip's, a description for every pin, a clearer chip page in the library, and no text cut off anywhere. Explained in [Sharing chips](docs/sharing.md#datasheet), [The library](docs/library.md#a-chips-page) and [Names and wires](docs/names-and-wires.md#what-a-pin-does).

### Datasheets
- **Laid out like a real IC's**: the name and what it does, **features** (pins, buses, clock, pins that work while off, NAND gates all the way down, saved answers, version), the **pinout** with brackets for the pins of one number, the **pins** with what each one does, **how it works**, what's **inside**, which chips it's **used in**, and its **versions**.
- **How it works** shows the full truth table up to 5 input bits, and 16 example rows (numbers in hex) for more, instead of nothing over 10 bits.
- **Chips that remember things** get a **timing diagram**: their saved recording, or else a short run of 10 clock cycles. Numbers made of several pins are drawn as one band with the value in hex.
- **Made for printing on A4**: page numbers, sections never split across pages, and it fits narrow windows and phones too.
- NAND and the 3-state buffer have descriptions for their pins.
- A chip that can't be run by itself (a part inside it is missing from the library) still gets its page, with a note where a section couldn't be made.
- **EXPORT** says so when a file can't be written (for example, a read-only folder), for SHARE, DATASHEET, SHOPPING LIST and VERILOG alike.

### Pin descriptions
- **Right-click an input or output: Description** says what the pin does, in up to 160 letters. It's also in the LABEL & NUMBER menu, where Tab goes from name to number to description.
- Shown in the library under each pin, in datasheets, and when you point at a pin.
- **Projects from before**: pins whose names say what they do (CLK, EN, RESET, D0, Q3 and so on) get a description the first time the project is opened, after a copy of the project is made. Your own descriptions are never changed. Every pin of the example chips is described.

### The library's chip page
- **A bigger pinout**, and the pins with their descriptions next to it.
- **The chip's description is shown once**, in full, with **EDIT** to change it (Enter keeps it). Click a pin to rename it, or to describe it in the new **DOES** row.
- **Three rows of buttons**: USE, OPEN IN TAB, STAR · TRUTH TABLE, OLDER SAVES, SAVE ANSWERS · EXPORT, NEW VERSION, DELETE.
- **EXPORT** lists SHARE, DATASHEET, SHOPPING LIST and VERILOG, each with a line on what it makes. Escape, BACK or a click elsewhere closes it.
- For built-in parts, only DATASHEET can be used in EXPORT. While only looking at a chip (VIEW), the library can't place, test, copy or delete chips; names and descriptions can still be changed.

### Nothing cut off
- Every menu was checked at 1280×720, 1600×900, 1920×1080 and 1920×1200, for text that spills out of its box and for button names that touch its edges. The help's PROGRAMS tab didn't fit, and ADD SHARED CHIP and CHIP FROM TABLE touched their edges: tab names and a row of buttons now shrink together when one of them needs it.
- Help lines for pin descriptions, the chip page and EXPORT.

## 1.14.0 (23 December 2026)

The third of four releases of fixes and polish: a chip on the board can be opened on a page of its own, to try it out or change it, and VIEW goes back to only looking. Explained in [Building and changing circuits](docs/editing.md#opening-a-chip).

### Opening a chip
- **Right-click a chip: Open** gives it a page of its own, without the tabs, starting from what it's doing on the board right then: its inputs and what it remembers. Then it runs by itself, and the board waits until you come back.
- **A bar at the top** in place of the tabs shows where you are (*Board › Chip › Chip inside*), with **VIEW | EDIT** and **BACK** at the right. The simulation bar stays.
- **VIEW** (where it starts): switch its inputs, press its buttons, but nothing can be changed, so the parts panel and gates bar are hidden. **Escape** goes back.
- **EDIT**: change it as usual. **SAVE** appears after the first change and saves it under the same name, so that every copy gets the change (**Ctrl+S** too, and SAVE CHIP in the menu). There's no "save as" on a page.
- **Before a save that changes the chips it's used in** (a pin removed, renamed, with another number of bits, or a new one; saved answers that would stop matching) a notice says what changes and where. **CONTINUE** or **CANCEL**.
- Going back to VIEW, BACK, or quitting with unsaved changes asks first. EDIT says if the chip has other unsaved changes in a tab.
- **Open** works again for chips inside an opened chip, as deep as you like; BACK goes up one level.
- **OPEN IN TAB** is the old Open: the chip gets a tab and starts from nothing. That's what OPEN is called now in the library, the parts panel and the starred bar, where a chip has nothing to start from.

### Looking inside a chip
- **VIEW** (and Zoom into chips) only looks now: what's inside runs as part of the board, with **Back** at the top and *Looking inside: …*. Its Edit button and holding its inputs are gone, since Open does both better.

### Help
- New in Help > TOOLS: OPENING A CHIP. LARGE CHIPS moved to EXTRAS.

## 1.13.0 (23 December 2026)

The second of four releases of fixes and polish: moving around with a touchpad or a touchscreen, a bar with the seven simple gates, and a tidier top of the screen and parts panel. Explained in [Building and changing circuits](docs/editing.md) and [The library](docs/library.md).

### Moving around
- **Scrolling: AUTOMATIC** is the new choice for what scrolling does, and the one you start with: on a **touchpad**, two fingers move the view in every direction and a pinch zooms; a **mouse wheel** still zooms. **ZOOMS** and **MOVES** make scrolling always do that, as before. **Ctrl+scroll** always zooms. Your choice from 1.12.0 is kept.
- **Smooth movement**: zooming and moving by scrolling glide there in about a tenth of a second, instead of jumping. Preferences > MOVING AROUND turns it off.
- **Invert scrolling** now turns around both directions of moving, also sideways.

### Touchscreens
- **One finger** on empty space moves the view; on a part, it moves the part. A **tap** is a click.
- **Press and hold** (a ring fills up) opens the right-click menu. Hold on empty space and then drag, without lifting, for a selection box.
- **Two fingers** pinch to zoom and move the view together. Over a menu or the parts panel, they scroll it.

### The gates bar
- **A bar along the bottom of the board with NAND, AND, OR, XOR, NOR, XNOR and NOT**, from the left. Click one, then click on the board (hold Shift to place more). It can't be changed, and it has no multi-input gates.
- Each button places **your own chip** for that gate: the one with that name if it works like that gate, or else the one with the shortest name that does. Point at a button to see which chip it is. A gate you haven't made yet is grey, and says how to get it.
- **▼** folds it to a small GATES tab, and **Preferences > EDITING > Gates bar** hides it.
- **The seven gates are now only in the Gates folder** (and a bar called Gates), not in other folders such as MPU. This happens once, the first time you open a project with 1.13.0, after a copy of the project is made in "Backup before the gates tidy" next to the Projects folder. If there's no Gates folder, one is made; if the copy can't be made, nothing is moved and it's tried again next time. The example chips' MPU bar no longer has AND, OR and NOT.

### The top of the screen and the parts panel
- **MENU** is now at the left of the tabs, with a ☰ icon, instead of at the top of the parts panel. With many tabs it shrinks to just the icon.
- **+** (instead of "+ New chip") starts a new chip, with a small gap after the last tab.
- **LIBRARY** is at the top of the parts panel, above the search, instead of in the menu.
- **A magnifying glass** at the right of every search box: in the parts panel, in Find a chip, and in Find in this chip. Click it to start typing.
- **Long folder names** in the parts panel end in … instead of running over the edge, and the whole name shows when you point at one.
- Shortened tab names end in … too.

### Fixes
- Long messages at the bottom of the screen are now broken into lines, stay a little longer, and no longer get in the way of clicking what's under them.

## 1.12.0 (23 December 2026)

The first of four releases of fixes and polish. Preferences are rebuilt into pages, open from the main menu too, and mostly apply to every project; VERSIONS lets you change to any version from 1.7.0 on; and saves are ready for going back and forth between versions. Everything here is explained in [Preferences](docs/preferences.md) and [Versions](docs/versions.md).

### Preferences
- **Pages**: LOOK, WIRES, EDITING, MOVING AROUND, SIMULATION, WINDOW, UPDATES and KEYBOARD. Every setting, and every page, says what it does when the mouse is over it, and the top right says whether it's for every project, this project, or the game.
- **The same in every project**: looks, wires, editing and movement settings (the grid, snapping, straight wires, wire colours, pin labels, the minimap, the parts panel and others) are now kept for the game, not for each project. The first project you open in 1.12.0 gives them their starting values. **SIMULATION** (paused, unwired inputs, same result every run, steps per half clock tick) stays with each project, because it changes what the chips do.
- **Speeds**: zoom speed, scroll move speed, drag-zoom speed and edge-pan speed, from 25% to 300%, and **Invert scrolling**.
- **From the main menu**: PREFERENCES replaces SETTINGS, with every page (SIMULATION needs a project). **Ctrl+S** there opens the WINDOW page, as before.
- **CANCEL** puts everything back, including the theme. **CHANGE KEYS** and **EDIT CUSTOM THEME** come back to the preferences when you're done.

### Versions
- **VERSIONS** in the main menu, and in Preferences > UPDATES: every version from 1.7.0 on, newest first, labelled INSTALLED, LATEST, NEWER or OLDER, with its date, what it's about, its notes and known problems (in yellow, from `versions.json` in this repository).
- **INSTALL** changes to the version you choose, also to an older one. Before going back, your projects are **backed up** to a new folder beside them, after a warning that says where. An older version is never offered as an update afterwards.

### Saves
- **Data from newer versions is kept.** From now on, when this or a later version saves a chip or project, anything in it that the version doesn't know about is kept as it is, instead of being left out. Going back to an older version and saving no longer loses what a newer version added.

### Main menu
- New buttons: NEW PROJECT, OPEN PROJECT, PREFERENCES, VERSIONS, HELP, QUIT.
- **OPEN PROJECT** now shows the project list on its own, on a grey background, instead of over the menu.

### Fixes
- Long words, such as folder paths, now wrap in menus instead of running off the side.

## 1.11.0 (23 December 2026)

Scroll into your chips, make a chip from a table, and take a chip out of the game as real parts or as Verilog. Everything here is explained in [Extras](docs/extras.md), and on the new EXTRAS page of the help.

### Zoom into chips
- **Zoom into chips** in Preferences (off until you turn it on). With it on, scrolling in on one of your chips until it fills most of the screen opens it in place, still running, and you can keep going into the chips inside it, down to the NAND gates. Scrolling out goes back out, one chip at a time.
- You can zoom out four times as far as before, since the inside of a big chip can be much bigger than its body.

### Chip from table
- **CHIP FROM TABLE** at the bottom of the library: name the chip and its pins, click the outputs (0, 1, or X for "don't care") and press **BUILD**. The chip is made from your own NOT, AND and OR chips (or NAND gates if you don't have them), with as few gates as it can, and goes in the folder FROM TABLES.
- The table is saved as the chip's answers, so it's checked after every save, and the description says what each output is, like `Y = A·B + C'`.

### Taking a chip out of the game
- **SHOPPING LIST** under a chip in the library: a page with the 74HC chips and other parts to buy, a drawing of the breadboards and every wire from hole to hole, and the ROM contents for an EEPROM programmer. In the `Shopping Lists` folder.
- **VERILOG** under a chip in the library: the chip as Verilog-2001, one module for each chip, with gates, D flip-flops and D latches written as what they do, and a test bench that runs it at the game's clock speed. In the `Verilog` folder.

## 1.10.0 (23 December 2026)

Chips you can hand to someone else, datasheets, versions of a chip, and new looks for the board. Everything here is explained in [Sharing chips](docs/sharing.md) and [Themes and wire colours](docs/looks.md), and on the new SHARING page of the help.

### Sharing
- **SHARE** in the library writes one `.dlschip` file with the chip and every chip of yours inside it, in the `Shared Chips` folder, and shows it in Explorer.
- **Drop the file on the game window** to add it to the project that's open, or use **ADD SHARED CHIP** at the bottom of the library to pick one from the folder.
- Your own chips are never changed: a different chip with the same name is added as `NAME (shared)`, and chips you already have are used as they are. Added chips go in a folder called SHARED.
- Files that aren't shared chips, or need a newer version of the game, are refused with a note saying why.

### Datasheets
- **DATASHEET** in the library writes a page to print for any chip, and opens it in the browser: the pinout, the pins, the truth table (or why there isn't one), and the parts inside, down to the NAND gates.

### Versions
- **NEW VERSION** copies a chip as `NAME v2`, so you can change it while the chips that use it keep using the first one.
- **SWITCH ALL** on a version puts it in the place of the older versions in every chip, with the wires kept. Chips that use a pin the new version doesn't have are left as they are and listed. What each switched chip was before is in its OLDER SAVES.

### Looks
- **Theme** in Preferences: Dark (as before), Light, Blueprint, Green Screen, or Custom, with **EDIT CUSTOM THEME** to choose the background, the grid and the wire colour.
- **Wire colours: By Job** colours wires by what they carry: data green, addresses blue, clocks yellow and control red, with a key in the corner.

### Fixes
- In 1.9.0, a chip with one of the new parts on it (SWITCHES, DIAL, NUMBER PAD, LED BAR, DICE or TEXT SCREEN), like MPU Board 2, stopped the screen from being drawn properly while it was open. The game build had left out a piece of code that these parts need.

## 1.9.0 (23 December 2026)

Programs in words, new parts to read and show numbers, and a second processor. Everything here is explained in [Writing programs](docs/programs.md), [Parts for programs](docs/parts.md) and [8-Bit MPU 2](docs/8-bit-mpu.md#8-bit-mpu-2), and on the new PROGRAMS page of the help.

### The MPU window
- **PROGRAM** in the right-click menu of every chip with a ROM inside it, at any depth, and of a ROM. It opens a window on the right of the board.
- **ROWS**: every row of the ROM in hex and in words, with a note of your own. The row that's running is lit, and the list follows it.
- **WORDS**: write the program in INSTRUCTIONS (like `LOAD R1, 5`, with labels, names and comments) or in SIMPLE (like `x = 5`, `repeat 10 times`, `if x is less than y`, `show x`). It's checked as you type, and a mistake names the line and what's wrong. LOAD puts it in the ROM; comments become the notes of the rows.
- Loading into the MPU on a board saves the MPU, and the board keeps running with the new program.
- **SAVE** and **OPEN** keep programs as text files in the project's `Programs` folder. **SHOW FOLDER** opens it.
- **EXAMPLES**: counter, times table, Fibonacci, a lock and a light show for both MPUs, and HELLO and a dice game for MPU 2.
- **MEMORY**: all the RAM inside the MPU and on the board, live.
- **RUN, STEP and RESET** buttons, and the MPU's displays (R1, R2, the ROM row) at the top.

### New parts
- **SWITCHES**, **DIAL** and **NUMBER PAD**: set an 8-bit number with the mouse.
- **LED BAR**: 8 LEDs for 8 bits.
- **DICE**: a new random number each time CLK turns on.
- **TEXT SCREEN**: 20 lines of 40 letters.

### Example chips
- **8-Bit MPU 2**: four registers, a stack in its 32 bytes of RAM, a shifter, flags, CALL and RETURN, PUSH and POP, and interrupts on the new INT pin. Its instructions are decoded by a ROM of its own (microcode).
- **MPU Board 2**: MPU 2 with a display, the LED BAR and the TEXT SCREEN to write to, and SWITCHES, DICE, DIAL and NUMBER PAD to read from, and an INT button. It comes with a program that writes HELLO.

## 1.8.0 (22 December 2026)

Tools for testing circuits and finding faults. Everything here is explained in [Testing and finding faults](docs/testing.md), and on the new TESTING page of the help.

### Watching signals
- **Signal recorder**: right-click a wire or pin and choose RECORD. A panel at the bottom draws the signals over time, with the values of wide signals in boxes. Zoom, drag, and click a moment to read every value there.
- **Probes**: PROBE clips a label onto a wire that always shows its value, in binary, hex or decimal.
- **Stop when**: pause as soon as a wire becomes 1, 0 or a number. The view moves to it, and the top bar says STOPPED.
- **Trace**: light up everything that a signal reaches (TRACE), or everything it comes from (TRACE BACK).

### Understanding chips
- **Truth table**: right-click a chip, or use the button on its library page. COPY puts it in the clipboard.
- **Explain**: what each output does as a formula, and in words for well-known chips such as adders and selectors.

### Finding faults
- **FAULTS** in the top bar lists and marks outputs that fight, open inputs, unknown values and outputs that go nowhere.
- **Too close to the clock**: while FAULTS is on, every chip with a CLK input is watched, and it warns when an input changed just before the clock did. It can pause right there.

### Going back
- **REWIND** in the top bar remembers every step (up to 512 MB), and **<** goes back one. In the signal recorder, GO BACK TO HERE goes back to the moment you clicked. RAM, displays, clocks and inputs go back too.

### Checking that chips still work
- **Self-test**: SAVE ANSWERS on a chip's library page, and it's tested again after every save. The library shows a tick or a red ! next to each chip. 70 of the example chips have their answers saved.
- **Compare**: OLDER SAVES has COMPARE, which marks what has changed since an older save: added, removed and moved parts, rewired wires and renamed pins.

### Smaller changes
- The speed slider in the top bar is a little shorter, to make room for FAULTS and REWIND. When the bar gets full, the clock's speed loses its CLOCK label.

## 1.7.0 (22 December 2026)

### A new name
- **DLS Workbench**: the mod has grown well beyond pinouts, so it has a name of its own. The game is now `DLS-Workbench.exe`, the download `DLS-Workbench-Windows.zip`, and the GitHub page [orionvoigt-create/DLS-Workbench](https://github.com/orionvoigt-create/DLS-Workbench) (old links still work).
- On its first start, the game copies the projects and settings from the Pinout mod's save folder into its own. The old folder isn't changed.
- Version 1.6.0 can still update itself: the release also has the download with the old name.

### Parts panel
- **A panel on the left takes the place of the bar at the bottom**, with the menu, a search box, a tab for each bar and one for the whole library, and folders that open in place. Drag a chip out of it, or click it. Point at a chip to see its pinout. [More about it](docs/library.md#the-parts-panel)
- The panel can be made wider, or hidden.

### Editing
- **The tab bar is always there**, so you can see which chip you're editing, with a **+ New chip** button. Emptying a chip that has been saved shows a note that you're still editing it.
- **Moving around:** drag with the right mouse button. With a touchpad, choose **Scrolling: Moves** in the preferences, and pinch to zoom. The view follows when you drag something to the edge of the screen. [More about it](docs/editing.md#moving-around)
- **Looking inside a chip:** click an input's light to hold it on or off, and right-click things for PINOUT, VIEW or the contents of a ROM. [More about it](docs/editing.md#looking-inside-a-chip)

### Gates
- **A chip that does the same as a gate is drawn as its symbol** when you save it. This can be switched off in the preferences (Gate symbols: By Hand).
- **Example chips:** AND, NAND, OR, NOR, XOR and XNOR with 3 to 10 inputs (35 new ones), in their Multi-Input folders. The Gates bar has the six folders instead of the 3-input gates.

### Fixes
- Wire labels, such as the name of a bus, no longer jump from one end of the wire to the other while you move things.

## 1.6.0 (17 December 2026)

Everything here is explained in [The library and how chips look](docs/library.md).

### Library
- **Drag chips and folders** to move them. The MOVE buttons are gone.
- **Several bars at the bottom** with starred chips. Press B for the next one, or click the name of the bar.
- **Label checker:** a list of all pins without a name, or with the same name as another pin. Click on one to name it.

### How chips look
- **Gates as logic symbols:** choose a shape under CUSTOMIZE. The built-in NAND has one too.
- RAM has the same colour as ROM.

### Example chips
- **Nine new ones:** an 8-Bit Shifter, a 1-Bit Selector, and the gates that were missing (OR, NAND, NOR, XOR and XNOR with 3 or 4 inputs).
- **Sorted into nine folders** by what they do, with four bars at the bottom.
- **One style for all names.** The "2X Shift" chips are now called Selector, because they choose between A and B, and the "2 Output Shift" chips are called Distributor.
- **The same word for the same pin** on every chip, such as CLK and WE. Data is at the top left, CLK is last, and outputs are on the right.
- **One colour for each kind of chip**, and a description for every chip.
- The MPU and its board use wide pins, so they have less than half as many wires. They run their programs exactly as before.

### Other changes
- The help has a page about the library.

## 1.5.1 (17 December 2026)

- The help and the guide were wrong about one thing: if two outputs on one wire disagree, the signal doesn't become unknown. It's up to chance which of them wins, as in older versions.

## 1.5.0 (17 December 2026)

Everything here is explained in [How circuits run](docs/simulation.md). **Before you continue with your own chips:** inputs without a wire are now "unknown" instead of off. If a chip relied on that, connect ALWAYS 0 to those inputs, or choose **Count as 0** in the preferences.

### Simulation
- **Much faster:** the game turns the whole circuit into one fast program before it runs. In a test on the same computer, the MPU Board went from 1.2 to about 2,800 clocks per second.
- **Unknown signals:** an input without a wire is neither 0 nor 1, and neither is one whose wire isn't driven by anything. They have their own colour, so that you can follow them back to the cause.
- **Same result every run**, if you want it: no more random start values and no random order of gates. It's in the preferences.

### New parts
- **RAM** with 2 to 64K rows of 1 to 32 bits. Right-click it and choose **Size**.
- **HEX DISPLAY:** one 8-bit input, two digits.
- **A speed for each CLOCK:** right-click it, choose **Speed**, and type 1 Hz or 50 Hz.

### Example chips
- The 15 RAM chips made of gates are gone. The 8-bit MPU, its board and the 8-Bit Stack use the new RAM instead.
- Inputs that had no wire are now connected to ALWAYS 0 or ALWAYS 1. The MPU runs its programs exactly as before.

### Other changes
- The preferences have two columns, and the help has a page about signals.

## 1.4.0 (17 December 2026)

The new parts and folding are explained in [Wide pins and wires](docs/wide-pins.md). Your projects open as before, with the same names and connections. Once a chip uses any of the new things, older versions can't open it properly.

### Pins
- **One PIN part instead of nine.** It becomes an input or an output when you connect it, with the right number of bits. To choose yourself, right-click it: **Direction & bits**. It can also be an I/O pin, which goes both ways.
- **Fold pins:** right-click a chip to turn D₇ to D₀ into a single wide pin. The eight wires become one thick wire, and splitters that are no longer needed disappear. **Unfold** brings the separate pins back. Every copy of a chip can be folded differently.

### Wires
- **Any width from 1 to 32 bits** for pins, wires and buses. For example, a ROM row can be one wire with 16 bits.
- **Splitters, mergers and buses of any size:** place one, right-click it, and choose **Bits**.
- Tidied wires keep more distance from chips if they're thick.

### Example chips
- **The pins now count from 0**, like on a datasheet: D₇ to D₀ instead of D₈ to D₁. Only the names have changed. If you use the example chips in a project of your own, your copies stay as they are.

## 1.3.0 (16 December 2026)

Everything here is explained in [Building and changing circuits](docs/editing.md). Your chips stay as they are. Once a chip has been saved with this version, older versions won't show its notes, and turned parts will face the usual way again.

### Opening chips
- **Tabs:** chips now open next to each other, so you can keep several open and switch with a click or **Ctrl+Tab**. Opening another chip no longer asks you to save the one you're in.
- **Open where you left off:** the game starts in your last project, with the same chips at the same spot. You can switch this off in the settings of the main menu.
- If there's a new version of the mod, the game mentions it while you're in a project too. You'll find it under MENU.

### Building
- **Copy, cut and paste** (Ctrl+C, X and V), also between chips.
- **Turn parts** with **R** and mirror them with **F**.
- **Connect several pins with one drag:** Shift+click the first and the last one, then drag.
- **Wires keep their square corners** when you move a part.
- **Select several parts** for buttons that line them up, space them evenly, or **tidy their wires**.
- **Hold Q** for the parts you've used lately.

### Chips from parts
- **MAKE CHIP** turns the selected parts into a chip, with its pins named and connected.
- **Unpack** replaces a chip with the parts inside of it.
- **Edit while looking inside:** View a chip, and then change it with its real inputs still running.

### Large chips
- **Notes and coloured areas** to write down what's what.
- **Minimap**, whenever a chip doesn't fit on the screen. **M** hides it.
- **Find in this chip** (Ctrl+Shift+F) goes to a part, pin, wire or note.

### Keys
- **Choose your own keys** for everything: MENU > PREFS > KEYBOARD SHORTCUTS.
- The help (F1) has a new page about all of these tools.

The example chips are the same as in 1.2.0.

## 1.2.0 (16 December 2026)

Every project opens as before. Parts with new pin names are moved slightly where needed, so that their pins stay on their wires. Once a chip has been saved with this version, older versions won't show the new things in it.

### Nothing gets lost
- **Older saves:** the last 20 saves of every chip are kept. Go back to one with **OLDER SAVES** in the library.
- **Recovery:** if the game closes unexpectedly, you get your unsaved changes back the next time you open the project.
- **Undo works for everything:** names, labels, colours, flipping and the contents of a ROM too, not only parts and wires.

### Names and labels
- **IN-8, OUT-8 and the 4-bit ones show a name next to every bit**, taken from the chip they're connected to. Right-click a bit to give it a name of your own, or to go back to the smaller shape. In chips you already have, they use the new shape wherever there's enough space for it.
- Splitters (like 8-1BIT) and all built-in parts have their pin names printed on them. NAND's pins are now called A, B and Y.
- A new input or output is named after the pin you connect it to, unless you've named it yourself.
- Labels are dark on light chips. They're hidden when you've zoomed out too far to read them.
- Parts with settings show them: the length of a PULSE, and the name of the program in a ROM.

### Wires
- **Label a wire** with a right-click.
- **Hover over a wire** to see its name, its value, and everything it's connected to.
- Wires with more than one bit show their value.
- Wires that cross without being connected have a small bridge.

These can all be switched off in the preferences.

### Parts
- **BUTTON**: only on while you hold it. Any IN-1 can be changed into one with a right-click, and back.
- **ALWAYS 1** and **ALWAYS 0**: for inputs that never change.
- **NOT USED**: right-click a pin of a chip to put a cross on it, to show that it's empty on purpose.

### Running the simulation
- **Speed bar** at the top: run, pause, speed and clock. It also says when a circuit is too large to reach the speed you've set.
- **Right arrow** runs one full tick of the clock. **Space** still does a single step.

### Menus
- **Help** (F1), with all the keys and mouse controls.
- Right-click menus have the same entries in the same order for every part.
- The main menu shows the version of this mod, and **tells you when there's a new one. The game can install it by itself.** It asks GitHub once, when the game starts. To switch that off, go to Settings.

The example chips are the same as in 1.1.4.

## 1.1.4 (15 December 2026)

### ROM editor
- **PASTE ALL** now recognizes hex programs. If any row has a letter in it, like `240A`, the whole program is read as hex and the display switches to HEX. Before, rows like `2405` were read as decimal numbers unless the display was already set to HEX, so a pasted program could be wrong without looking wrong.
- Programs without any letters are still read the way the display is set, so set it to HEX first.

The example chips are the same as in 1.1.3.

## 1.1.3 (15 December 2026)

Only the example chips have changed. The game is the same as in 1.1.

### 8-bit MPU
- **Address from a register:** `2100` and `3100` load from the address in R2, and `4100` stores there. A loop can now work through a list in RAM.
- **Jump if less than:** `9Cnn` jumps if R1 is less than R2.
- **Call and return:** `82nn` calls a piece of code, and `8100` goes back to the row after the call. Up to four calls can be inside each other.
- All older instructions, the pins and the program in the ROM are the same. [All instructions](docs/8-bit-mpu.md#instructions), and [three new programs](docs/8-bit-mpu.md#more-programs-for-the-mpu-board)

### New chip
- **8-Bit Stack**: remembers up to four numbers and gives back the last one first. The MPU uses it for call and return.

## 1.1.2 (15 December 2026)

Only the example chips have changed. The game is the same as in 1.1.

### New chips
- **MPU Board**: the 8-bit MPU with RAM, an output display, an input and a clock around it, ready to run. [How to use it](docs/8-bit-mpu.md#mpu-board)
- **8-Bit 3-State Buffer**: lets eight bits onto a shared bus, or keeps them off it. Use it to connect inputs or a RAM to a data bus.

### 8-bit MPU
- The ROM now has the board's program: it adds the input to a total and shows it. The old program that counts up was `2400 3401 2800 8002`.

## 1.1.1 (15 December 2026)

Only the example chips have changed. The game is the same as in 1.1.

### 8-bit MPU
- The 8-bit MPU can now work with chips around it. It has a two-way data bus (D8 to D1), an address bus (A8 to A1), and RD and WR outputs. [How to connect it](docs/8-bit-mpu.md#connecting-other-chips)
- Addresses 00 to 0F are still the RAM inside. Addresses 10 to FF now go outside, so `4010` sends R1 out and `2010` reads a value in. Before, they used the RAM inside as well.
- The chip has 20 pins, numbered like a real one.
- It needs version 1.1 of the game, because it uses two-way pins.

## 1.1 (14 December 2026)

### Two-way pins
- **I/O-1, I/O-4 and I/O-8** are new pins that can both send and receive, like the data pins of a real memory chip or processor. They're in the IN/OUT folder, also in projects you already have. [How to use them](docs/io-pins.md)
- On the finished chip, an I/O pin can go on any side and has a label and number like any other pin. The library lists it as I/O.
- While editing a chip, click the pin's light to send 1, then 0, then nothing. Click its arrow to start or stop sending.
- Right-click the pin and choose **Flip** to make it face the other way.
- **Replace chip** only offers chips with the same number of I/O pins.

### Speed
- Large circuits run a little faster.

### Your existing chips
Chips that don't use I/O pins work and are saved the same as before. Chips that do use them won't work in the original game.

## 1.0.4 (14 December 2026)

Only the example chips have changed. The game is the same as in 1.0.

### New chip
- **2-Digit Hex Display** shows an 8-bit number as two hex digits, 00 to FF.

### 8-bit MPU
- Three displays show R1, R2 and the current ROM row.

## 1.0.3 (14 December 2026)

Only the example chips have changed. The game is the same as in 1.0.

### 8-bit MPU
- The 8-bit MPU now runs programs: it reads them from a ROM, has two registers, 16 bytes of RAM and the 8-Bit ALU, and can jump. The ROM comes with a program that counts up. [How to program it](docs/8-bit-mpu.md)

## 1.0.2 (13 December 2026)

Only the example chips have changed. The game is the same as in 1.0.

### New example chips
- **8-Bit ALU**: adds, subtracts, or does AND, OR or XOR on two 8-bit numbers, with carry, overflow, negative and zero outputs.
- **1-Bit ALU**: one bit of the 8-Bit ALU. Its carry pins are on the bottom and top, so the bits stack in a straight line.

## 1.0.1 (13 December 2026)

Only the example chips have changed. The game is the same as in 1.0.

### Counters
- Fixed: the 4-bit and 8-bit counters sometimes jumped to a wrong number. One flip-flop's new output could reach another flip-flop before that one had seen the same clock edge. JK-FF now has a D LATCH that holds its output until the clock goes back, so every flip-flop sees the old values.
- The counters still read their inputs when the clock goes on, but the new number now shows when it goes off.

### New example chips
- **3-to-8 Decoder**: turns on the one output whose number is on its inputs.
- **Hex to 7-Segment**: shows a 4-bit number as 0 to 9 or A to F on a 7-SEGMENT display.
- **11-Bit Program Counter**: counts, holds, clears, or jumps to an address. It fits the address pins of 8X2K RAM.
- **8-bit binary counter**: two 4-bit binary counters in a row.

## 1.0 (13 December 2026)

### Labels on built-in chips
- NAND and the other built-in chips can be labelled and given notes, like your own chips: right-click one and choose **Pinout**.
- The labels are printed on every copy of the chip in the project. KEY, LED and the displays only show them when you hover over a pin.
- They're stored in the project file. Typing a pin's original name removes its label again.
- A chip no longer asks to be saved just because the size of a chip inside it has changed.

### Replace chip
- Right-click a chip and choose **Replace chip** to swap it for another one with the same number and size of inputs and outputs.
- Pins with the same label stay matched, and any others are matched in order. The chip keeps its position, label and output colours.
- Works with undo and redo.

### SAVE IN
- A **SAVE IN** button next to SAVE opens a small version of the library for choosing a folder. The chip isn't starred.
- Fixed a rare crash in the simulation while a project is loading (also in the original game).

### Wire to wire
- A wire can be drawn from any wire to any other wire with the same number of bits.
- Deleting one of them leaves the others connected.
- Undoing a deleted wire or bus brings back the wires that were attached to it (also in the original game).

### Pin to pin
- Any pin can be connected to any other pin with the same number of bits: input to input, output to output, or input to output.
- If two connected outputs disagree, the result is random, which is how the original game handles conflicts.

### Placing several chips
- Starred folders on the bottom bar stay open when you click a chip in them.
- Scrolling while holding several new chips changes the spacing between them.

### Bars, subscripts and superscripts
- Any part of a label can have a bar over it (Ctrl+B), or be lowered (Ctrl+Shift+Minus, or Ctrl+=) or raised (Ctrl+Shift+Plus).
- Works for pin labels and for the labels of placed chips.

### Pin numbers and labels while editing
- Input and output pins always show their number and label next to them. This can be changed in the preferences.
- Right-click a pin to change either one. Choosing a number that's already taken swaps the two pins.

### Pinouts and library
- Pins can be dragged to any side of the chip in the Customize screen.
- Pin labels are printed on the chip, with optional numbers.
- Folders can be put inside other folders.
- Every chip has a page in the library with its pinout, a list of its pins, a description and pin notes. Search looks through the descriptions too.
- This version has its own save folder. Projects are copied over from the original game the first time it runs.
