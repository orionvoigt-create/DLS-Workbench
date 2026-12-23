# Features A to Z

Every feature of DLS Workbench 1.16.0, in the same words as the help in the game. Press **F1** in the game (or **HELP** in the main menu) to read it there, with a search. Names in capitals are buttons and menu entries, as the game calls them. Keys are the standard ones: they can be changed in **Preferences > KEYBOARD**.

How to go about building kinds of circuits is in the [Guides](guides.md).

## Topics

- [3-STATE BUFFER and buses](#buffer) (Parts)
- [The 8-bit MPUs](#mpu) (Programs and the MPU)
- [About DLS Workbench](#about) (About)
- [All the keys](#keys) (Getting started)
- [Buttons, keys and dials](#inputs) (Parts)
- [Changing a wire](#wire-menu) (Wires)
- [CHECK (pin names)](#label-check) (Testing)
- [CHIP FROM TABLE](#chip-from-table) (Extras)
- [A chip's library page](#chip-page) (Sharing)
- [CLOCK and PULSE](#clock) (Parts)
- [DATASHEET](#datasheet) (Sharing)
- [Displays and lights](#displays) (Parts)
- [The example chips](#example-chips) (Parts)
- [FAULTS](#faults) (Testing)
- [Folders, stars and bars](#folders-bars) (Sharing)
- [The gates bar](#gates-bar) (The editor)
- [How a chip looks](#customize) (The editor)
- [How wires look](#wire-looks) (Wires)
- [Inputs and outputs](#pins) (Parts)
- [The library](#library) (Sharing)
- [Looking inside a chip](#looking-inside) (The editor)
- [The main menu](#main-menu) (Getting started)
- [MAKE CHIP and UNPACK](#make-chip) (The editor)
- [Making wires](#wiring) (Wires)
- [MENU](#menu) (The editor)
- [Minimap and find](#large-chips) (The editor)
- [Moving around](#moving-around) (Getting started)
- [NAND and the gates](#nand) (Parts)
- [NEW VERSION, SWITCH ALL](#versions-of-chip) (Sharing)
- [Notes and areas](#notes-areas) (The editor)
- [OLDER SAVES and COMPARE](#compare) (Testing)
- [OPEN, VIEW and EDIT](#opening) (The editor)
- [The parts panel](#parts-panel) (The editor)
- [Pin names, descriptions](#pin-names) (Parts)
- [Placing and moving parts](#placing) (The editor)
- [Preferences](#preferences) (Preferences)
- [Preferences: EDITING](#prefs-editing) (Preferences)
- [Preferences: HELP](#prefs-help) (Preferences)
- [Preferences: KEYBOARD](#prefs-keyboard) (Preferences)
- [Preferences: LOOK](#prefs-look) (Preferences)
- [Preferences: MOVING AROUND](#prefs-moving) (Preferences)
- [Preferences: SIMULATION](#prefs-simulation) (Preferences)
- [Preferences: UPDATES](#prefs-updates) (Preferences)
- [Preferences: WINDOW](#prefs-window) (Preferences)
- [Preferences: WIRES](#prefs-wires) (Preferences)
- [PROBE](#probes) (Testing)
- [The program window](#program-window) (Programs and the MPU)
- [Projects](#projects) (Getting started)
- [RAM and ROM](#memory) (Parts)
- [The recorder (RECORD)](#recorder) (Testing)
- [REPLACE CHIP](#replace) (The editor)
- [REWIND](#rewind) (Testing)
- [Right-click menus](#right-click) (The editor)
- [Running and stepping](#running) (Testing)
- [SAVE ANSWERS (self-test)](#self-test) (Testing)
- [Saving a chip](#saving) (The editor)
- [Selecting and arranging](#selecting) (The editor)
- [SHARE, ADD SHARED CHIP](#share) (Sharing)
- [SHOPPING LIST](#shopping-list) (Extras)
- [STOP WHEN](#stop-when) (Testing)
- [Tabs and new chips](#tabs) (The editor)
- [Themes and wire colours](#themes) (Extras)
- [Tips](#tips) (Getting started)
- [Tools for finding faults](#testing-tools) (Testing)
- [The top bar](#top-bar) (The editor)
- [Touchscreens](#touchscreen) (Getting started)
- [TRACE and TRACE BACK](#trace) (Testing)
- [TRUTH TABLE and EXPLAIN](#truth-table) (Testing)
- [Two-way pins (I/O)](#io-pins) (Parts)
- [Undo and recovery](#undo-and-recovery) (Getting started)
- [Updates and VERSIONS](#game-versions) (About)
- [VERILOG](#verilog) (Extras)
- [Welcome](#welcome) (Getting started)
- [What a wire shows](#signals) (Wires)
- [What's on the screen](#screen) (The editor)
- [Wide pins and buses](#wide-pins) (Parts)
- [Writing in INSTRUCTIONS](#instructions) (Programs and the MPU)
- [Writing in SIMPLE](#simple) (Programs and the MPU)
- [Your first chip](#first-chip) (Getting started)
- [Your saves](#saves) (About)

<a id="buffer"></a>

## 3-STATE BUFFER and buses

*Parts*

A 3-STATE BUFFER passes its input on while ENABLE is on, and lets go of the wire while it's off. Several of them on one wire let several chips take turns using it: a bus. The example chips have an 8-Bit 3-State Buffer: eight of them, with one OE (output enable) for all.

### WATCH OUT

Turn on only one at a time. Two that send different values make the wire random (FAULTS marks it). With all of them off, nothing drives the wire: it's black, and a chip that reads it gets unknown.

See also: [Two-way pins (I/O)](#io-pins), [A shared bus](guides.md#guide-bus), [What a wire shows](#signals)

<a id="mpu"></a>

## The 8-bit MPUs

*Programs and the MPU*

The Computer folder has two working processors, made from the example chips, each with a board to run programs on.

- **8-Bit MPU**: Two registers, one instruction each clock, a two-way data bus. Runs on MPU Board.
- **8-Bit MPU 2**: Four registers, a stack, a shifter and interrupts (INT). Runs on MPU Board 2.
- **MPU Board 2**: A display, an LED BAR and a TEXT SCREEN to write to; SWITCHES, a DICE, a DIAL and a NUMBER PAD to read. It writes HELLO.
- **Running**: Turn RUN on, wait for one clock, then RESET on. Or use RUN and RESET in the program window.

See also: [The program window](#program-window), [A program in ROM](guides.md#guide-program)

<a id="about"></a>

## About DLS Workbench

*About*

- **Version**: DLS Workbench 1.16.0, a mod of Digital Logic Sim 2.1.6.
- **Digital Logic Sim**: Made by Sebastian Lague.
- **DLS Workbench**: An unofficial mod: chips like real ones, with pinouts, and tools to test them. Please don't report its bugs to Sebastian.
- **Before 1.7.0**: It was called the Pinout mod.
- **Download, news**: github.com/orionvoigt-create/DLS-Workbench

See also: [Updates and VERSIONS](#game-versions), [Your saves](#saves)

<a id="keys"></a>

## All the keys

*Getting started*

Every command has a key, and every key can be changed: CHANGE KEYS below, or Preferences: KEYBOARD. These are your keys.

### SIMULATION

- **Ctrl+Space, Space**: Pause or run. One step.
- **Right**: Runs until just before the next tick of the clock.

### CHIPS AND MENUS

- **Ctrl+N, Ctrl+S, Ctrl+L**: New chip, save chip, library.
- **Ctrl+F**: Find a chip. Enter places it, Shift+Enter opens it.
- **Ctrl+P, Ctrl+Q, F1**: Preferences, main menu, this help.
- **Ctrl+Tab, Ctrl+Shift+Tab, Ctrl+W**: Next open chip, the one before, close this one.

### EDITING

- **Ctrl+Z, Ctrl+Shift+Z**: Undo, redo.
- **Ctrl+C, Ctrl+X, Ctrl+V**: Copy, cut, paste.
- **Shift+D, Alt+D, Ctrl+A**: Duplicate what's selected, select everything.
- **R, F**: Turn, mirror. Also while placing a part.
- **Backspace, Delete**: Delete what's selected, or the last corner of a new wire.
- **Q**: Hold for the parts you've used lately.
- **Escape, Enter**: Cancel or go back. Done changing the shape of a wire.

### THE VIEW

- **Ctrl+Shift+F**: Find something in this chip.
- **Ctrl+R, Ctrl+G, M**: Show the whole chip, the grid, the minimap.
- **Tab**: Show the names of pins (when chosen in the preferences).
- **B**: The next bar of the parts panel.

### TYPING NAMES

- **Ctrl+B**: A bar over the letters, for pins that work while off.
- **Ctrl+Equals**: Small and low, like the 2 in H2O. Also Ctrl+Shift+Minus.
- **Ctrl+Shift+Equals**: Small and high.

### ANYWHERE

- **Alt+Enter**: Full screen.
- **Ctrl+Alt+Shift+O**: Opens the folder with your saves.

<a id="inputs"></a>

## Buttons, keys and dials

*Parts*

- **ALWAYS 0, ALWAYS 1**: For inputs that never change.
- **BUTTON**: On while you hold it.
- **KEY**: On while you hold a key on the keyboard. Right-click: REBIND.
- **SWITCHES**: Eight switches, bit 7 on the left. Click one to flip it.
- **DIAL**: 0 to 255. Drag up or right, or scroll over it. Shift+scroll goes by 16.
- **NUMBER PAD**: Keys 0 to 9 and C. A key adds its digit at the end; C sets it to 0.

SWITCHES, DIAL and NUMBER PAD keep what they were set to when a chip was saved, if they're inside it. REWIND doesn't change them back.

See also: [Inputs and outputs](#pins), [The 8-bit MPUs](#mpu)

<a id="wire-menu"></a>

## Changing a wire

*Wires*

Right-click a wire:

- **LABEL**: A name. Everything joined to it shows the same name when you point at it.
- **EDIT**: Move its corners. Enter when done.
- **Colour**: A wire takes the colour of the pin it starts at: right-click that pin to change it.
- **TIDY**: A better path, with few corners and crossings. Never happens by itself.
- **RECORD, PROBE, STOP WHEN, TRACE**: Testing tools.
- **DELETE**: Deletes it.

See also: [Tools for finding faults](#testing-tools), [How wires look](#wire-looks)

<a id="label-check"></a>

## CHECK (pin names)

*Testing*

CHECK in the library lists pins that are hard to tell apart: no name, still called IN or OUT, or sharing a name. Click one to name it; Enter goes to the next. GND, VCC and NC may be there more than once.

See also: [Pin names, descriptions](#pin-names), [The library](#library)

<a id="chip-from-table"></a>

## CHIP FROM TABLE

*Extras*

At the bottom of the library. Name the chip, choose 1 to 6 inputs and 1 to 8 outputs, and name the pins. Click the output cells: 0, 1 or X (don't care). ALL sets a whole column. BUILD makes it from your own NOT, AND and OR chips with as few gates as it can, puts it in the FROM TABLES folder, and saves the table as its answers.

See also: [TRUTH TABLE and EXPLAIN](#truth-table), [SAVE ANSWERS (self-test)](#self-test)

<a id="chip-page"></a>

## A chip's library page

*Sharing*

- **Pinout and pins**: Each pin's number, name, in or out, and what it does. Click a pin to rename or describe it.
- **Description**: EDIT changes it. Its first sentence heads the datasheet.
- **USE**: Places it.
- **OPEN IN TAB**: Opens it in a tab of its own.
- **STAR**: Puts it on the bar that's shown.
- **TRUTH TABLE**: What comes out for every input.
- **OLDER SAVES**: The last 20 saves, with COMPARE and RESTORE.
- **SAVE ANSWERS**: So it's tested after every save.
- **EXPORT**: SHARE, DATASHEET, SHOPPING LIST, VERILOG.
- **NEW VERSION**: A copy to change and try.
- **DELETE**: Takes it out of the library.

Buttons that can't be used are grey: built-in parts have no TRUTH TABLE or DELETE, and while you're only looking (VIEW) nothing is placed or deleted.

See also: [DATASHEET](#datasheet), [NEW VERSION, SWITCH ALL](#versions-of-chip), [SAVE ANSWERS (self-test)](#self-test)

<a id="clock"></a>

## CLOCK and PULSE

*Parts*

- **CLOCK**: Goes on and off by itself, at the speed in the top bar.
- **SPEED**: Right-click a clock to give it its own speed, from 0.01 Hz up.
- **TICK**: In the top bar: runs until the clock goes on again. Without a clock at the top's speed, it follows the fastest.
- **PULSE**: When IN turns on, OUT stays on for a set number of steps. Right-click: EDIT, how many.
- **DICE**: A new number from 0 to 255 each time CLK turns on.

How many steps the circuit gets between changes of the clock is in Preferences: SIMULATION.

See also: [Running and stepping](#running), [Clocks and edges](guides.md#guide-clock-edge), [FAULTS](#faults)

<a id="datasheet"></a>

## DATASHEET

*Sharing*

Library: pick a chip, EXPORT, DATASHEET. A page like a real chip's datasheet opens in your browser, ready to print (A4) or save as a PDF.

- **Top**: The name and what it does: the first sentence of the chip's description.
- **Features**: Pins, buses, memory, clock, how many NAND gates, answers, versions.
- **Pinout**: Every pin numbered and named. Brackets mark the pins of one number.
- **Pins**: What each pin does, from its description.
- **How it works**: A truth table, or a timing diagram for chips that remember things.
- **Inside, used in**: Its parts, and the chips that use it.

Give your pins descriptions and your chip one, and its datasheet explains itself.

See also: [Pin names, descriptions](#pin-names), [A chip's library page](#chip-page), [SHARE, ADD SHARED CHIP](#share)

<a id="displays"></a>

## Displays and lights

*Parts*

- **LED**: One light. Right-click: its colour.
- **LED BAR**: Eight lights for 8 bits, bit 7 on the left.
- **HEX DISPLAY**: 8 bits as two digits, 00 to FF. A dash means unknown.
- **7-SEGMENT**: One digit, with a pin for each segment.
- **DOT DISPLAY, RGB DISPLAY**: A screen of 16 by 16 dots. ADDRESS picks a dot, WRITE stores it when CLOCK goes on, REFRESH shows what's written, RESET clears it.
- **TEXT SCREEN**: 20 lines of 40 letters. CHAR is written where the cursor is when CLK goes on with WRITE on. CLEAR empties it.
- **BUZZER**: Makes a sound: PITCH sets how high, VOLUME how loud.

See also: [Driving a display](guides.md#guide-display), [The 8-bit MPUs](#mpu)

<a id="example-chips"></a>

## The example chips

*Parts*

The example chips (Pinout Chips) follow the same rules, so you know what to expect from one you haven't used:

- **Colours**: Gates red, math orange, selectors turquoise, counters purple, memory blue, displays and wiring black.
- **Places**: Data in at the top left, then the pins that control it, CLK last. Outputs on the right.
- **Names**: D in, Q stored. A and B are two numbers, S or Y the answer. CLK clock, WE write, EN enable, SEL choose. Bit 0 is the lowest.
- **A bar**: Over a name: the pin works while off.
- **Answers**: Most have their answers saved, so the library shows a green tick while they still work.

See also: [The library](#library), [SAVE ANSWERS (self-test)](#self-test)

<a id="faults"></a>

## FAULTS

*Testing*

FAULTS in the top bar lists what looks wrong in the open chip, and marks it:

- **Fighting outputs**: Two outputs on one wire, one sending 1 and the other 0.
- **Open inputs**: Inputs of parts with no wire.
- **Unknown values**: And where they come from.
- **Going nowhere**: Outputs and inputs not connected (grey: often on purpose).
- **Too close to the clock**: An input that changed just before CLK, so the result is luck.

Click a fault to go there. Pins marked NOT USED aren't faults. PAUSE AT CLOCK WARNINGS pauses right when one happens.

See also: [What a wire shows](#signals), [Finding a fault](guides.md#guide-fault), [CLOCK and PULSE](#clock)

<a id="folders-bars"></a>

## Folders, stars and bars

*Sharing*

- **STAR**: Puts a chip or folder on the bar that's shown in the parts panel.
- **NEW BAR**: In the library, under STARRED. For example one bar for gates, one for memory. RENAME BAR and DELETE BAR change the one that's picked.
- **UN-STAR**: Right-click a chip or folder in a bar of the parts panel to take it off.
- **Order**: Drag things under STARRED.
- **B**: Goes to the next bar.
- **Folders**: Drag a chip or folder up, down, or into another folder. Pick a folder for NEW SUBFOLDER, RENAME, STAR and DELETE (its chips move up a level).

See also: [The library](#library), [The parts panel](#parts-panel)

<a id="gates-bar"></a>

## The gates bar

*The editor*

At the bottom of the board: NAND, AND, OR, XOR, NOR, XNOR and NOT. Click one, then the board. Hold Shift to place more than one.

- **Which chip**: Your own chip for that gate: the one with its name if it works like that gate, or else the one with the shortest name that does.
- **Grey**: You haven't made that gate yet. Point at it to see how. Make a chip that works like it, and it shows up by itself.
- **▼**: Folds the bar to a small GATES tab. Preferences: EDITING hides it.

Gates with more inputs are in the Gates folder. The seven gates are kept only in the Gates folder, and on the Gates bar.

See also: [NAND and the gates](#nand), [The parts panel](#parts-panel)

<a id="customize"></a>

## How a chip looks

*The editor*

SAVE: CUSTOMIZE changes how the chip looks on other boards.

- **Size, colour**: Drag its corner, pick a colour.
- **Pins**: Drag them to any side.
- **Name**: Where the name goes, or none.
- **Shape**: A box, or the symbol of AND, NAND, OR, NOR, XOR, XNOR, NOT or a buffer.

### GATE SYMBOLS

A new chip that does the same as one of the gates (one output, up to 10 inputs, nothing it remembers) is drawn as that gate's symbol, and a note says so. CUSTOMIZE: Shape changes it back. Preferences: LOOK, Gate symbols: BY HAND turns this off.

See also: [Saving a chip](#saving), [Preferences: LOOK](#prefs-look)

<a id="wire-looks"></a>

## How wires look

*Wires*

- **Values**: A wide wire shows the number it carries.
- **Point at a wire**: Its name, value, who sends and who listens.
- **Bridges**: A small hop where two wires cross without being joined. A dot means joined.
- **Wire colours: BY JOB**: Data green, address blue, clock yellow, control red, with a key in the corner.

All of these can be turned off in Preferences: WIRES.

See also: [Preferences: WIRES](#prefs-wires), [Themes and wire colours](#themes)

<a id="pins"></a>

## Inputs and outputs

*Parts*

There's one part for all of them: PIN, in the In/Out folder. Connect it to something, and it becomes an input or output with the same number of bits.

- **Direction & bits**: Right-click it: input, output or I/O, with 1 to 32 bits.
- **Click**: An input's light switches it on and off. A wide input has a light for each bit.
- **FLIP**: Faces the other way. It also decides which side of the finished chip it starts on.
- **PUSH BUTTON**: Right-click a 1-bit input: it's on only while you hold it. SWITCH makes it a switch again.
- **TALL, SMALL**: Right-click a wide input or output: a light for each bit, one above the other, or one small box with its value. Up to 16 bits start out tall.
- **Colour**: Right-click it and pick a colour: its wires take it.
- **Order**: The chip's pins are in the order of the pins on the board, from the top.

### WATCH OUT

If you change the number of bits later, wires that no longer fit are removed. The menu says how many first.

See also: [Two-way pins (I/O)](#io-pins), [Wide pins and buses](#wide-pins), [Pin names, descriptions](#pin-names)

<a id="library"></a>

## The library

*Sharing*

Open it with LIBRARY at the top of the parts panel, or Ctrl+L.

- **FOLDERS**: Every chip, in folders. Drag to move a chip or folder, also into another folder.
- **STARRED**: The bars of the parts panel. Drag to change the order.
- **CHECK**: Pins that are hard to tell apart.
- **A chip**: Click it for its page.
- **NEW FOLDER**: Folders can have folders inside.
- **ADD SHARED CHIP**: Adds a chip someone shared.
- **CHIP FROM TABLE**: Makes a chip from a table you fill in.
- **EXIT LIBRARY**: Back to the board. So does Escape.

See also: [A chip's library page](#chip-page), [Folders, stars and bars](#folders-bars), [SHARE, ADD SHARED CHIP](#share)

<a id="looking-inside"></a>

## Looking inside a chip

*The editor*

Right-click a chip: VIEW looks inside it while it runs, as part of the board. What you see is what that copy of the chip is doing. Back or Escape comes out. It only looks: the inputs come from the board, and nothing can be changed. To switch its inputs or change it, use OPEN. Right-click works inside, with everything that doesn't change the chip: PINOUT, VIEW (to look deeper), RECORD, TRACE, SHOW CONTENTS.

### ZOOM INTO CHIPS

With Preferences: EDITING, Zoom into chips on, keep scrolling in on a chip until it fills the screen, and you're looking inside it, still running. Scroll out to come back out, one chip at a time.

See also: [OPEN, VIEW and EDIT](#opening), [Preferences: EDITING](#prefs-editing)

<a id="main-menu"></a>

## The main menu

*Getting started*

What's there when the game starts, and after QUIT in a project.

- **NEW PROJECT**: A new project. Give it a name; it starts with NAND and the other built-in parts.
- **OPEN PROJECT**: Your projects, to open one.
- **PREFERENCES**: The preferences. SIMULATION belongs to each project, so it can only be changed in a project.
- **VERSIONS**: Every version from 1.7.0 on, with what's in it, and INSTALL to change to it.
- **HELP**: This help. Key: F1.
- **QUIT**: Closes the game.
- **Tip**: Under the buttons, a different one each time. PREFERENCES, HELP turns them off.

### OPEN PROJECT

- **OPEN**: Opens the project you picked.
- **DUPLICATE**: A copy of it, under a new name.
- **RENAME**: Gives it another name.
- **DELETE**: Deletes it, after asking.
- **BACK**: Back to the main menu.

See also: [Projects](#projects), [Updates and VERSIONS](#game-versions), [Tips](#tips)

<a id="make-chip"></a>

## MAKE CHIP and UNPACK

*The editor*

### MAKE CHIP

Select some parts and press MAKE CHIP. They're replaced by a new chip that has them inside. It gets a pin for every wire that went in or out, named after what it's connected to, and those wires stay connected.

### UNPACK

Right-click a chip: UNPACK replaces it with the parts inside it, and moves everything else out of the way. The chip stays in your library.

See also: [Selecting and arranging](#selecting), [Saving a chip](#saving)

<a id="wiring"></a>

## Making wires

*Wires*

- **Connect**: Click a pin, then the other. Click in between for corners.
- **Join a wire**: Start or end a wire on another wire.
- **Several at once**: Shift+click the first and the last pin, then drag from one of them: the others follow in order.
- **Straight**: Hold Shift for wires that only go across and up or down (Preferences: WIRES).
- **Undo a corner**: Backspace, Delete takes off the last corner while drawing.
- **Escape**: Stops drawing the wire.

Wires with square corners keep them when you move a part.

See also: [Changing a wire](#wire-menu), [What a wire shows](#signals), [Wide pins and buses](#wide-pins)

<a id="menu"></a>

## MENU

*The editor*

MENU is at the top left, at the left of the tabs. It stays there when the parts panel is hidden.

- **NEW CHIP**: An empty chip, in a new tab. Key: Ctrl+N.
- **SAVE CHIP**: Saves the chip, or saves it under a name. Key: Ctrl+S.
- **FIND CHIP**: Type part of a chip's name to place it. Key: Ctrl+F.
- **PREFS**: The preferences. Key: Ctrl+P.
- **HELP**: This help. Key: F1.
- **QUIT**: Back to the main menu. You're asked first about anything unsaved. Key: Ctrl+Q.
- **UPDATE TO**: Shown when there's a new version of DLS Workbench.

See also: [Saving a chip](#saving), [Preferences](#preferences), [Updates and VERSIONS](#game-versions)

<a id="large-chips"></a>

## Minimap and find

*The editor*

- **Minimap**: A small map of the chip, in a corner, when it doesn't fit on the screen. Click it to go there. M hides it.
- **Ctrl+Shift+F**: Finds parts, pins, wires and notes in the open chip by name, and moves to them.
- **Ctrl+R**: Shows the whole chip.

See also: [Moving around](#moving-around)

<a id="moving-around"></a>

## Moving around

*Getting started*

### THE VIEW

- **Right mouse button**: Drag to move the view. A right-click without moving opens the menu.
- **Middle button**: Drag to move the view too. So does Alt with the left button.
- **Mouse wheel**: Zooms, towards the mouse.
- **Touchpad**: Two fingers move the view in every direction, a pinch zooms.
- **Ctrl + scroll**: Always zooms.
- **Edge of the screen**: When you drag a wire, a part or a selection box there, the view follows.
- **Ctrl+R**: Shows the whole chip.

How fast all of this goes, and which way, is in Preferences: MOVING AROUND. Scrolling can also be set to always zoom or always move.

### WATCH OUT

A mouse wheel and a touchpad both scroll. With Scrolling: AUTOMATIC, the game tells them apart by the small, smooth steps a touchpad makes. If it guesses wrong on your computer, choose ZOOMS or MOVES.

See also: [Touchscreens](#touchscreen), [Preferences: MOVING AROUND](#prefs-moving), [Minimap and find](#large-chips)

<a id="nand"></a>

## NAND and the gates

*Parts*

NAND is the one gate that's built in: every other chip is made from it, all the way down. Make NOT, AND and OR from NAND, then everything else from those.

- **Gates folder**: The example chips have every gate, with 2 to 10 inputs (the Multi-Input folders).
- **Gates bar**: The seven gates with two inputs, at the bottom.
- **Symbols**: Chips that work like gates are drawn as gate symbols.

See also: [The gates bar](#gates-bar), [How a chip looks](#customize), [The example chips](#example-chips)

<a id="versions-of-chip"></a>

## NEW VERSION, SWITCH ALL

*Sharing*

- **NEW VERSION**: Library: makes NAME v2, a copy to change and test. Everything that used NAME still does.
- **SWITCH ALL**: On the new version: every chip that uses an older one switches to it, wires and all.

Pins are matched by name. A chip that uses a pin the new version doesn't have isn't switched, and the note says why. What switched chips were before is in their OLDER SAVES.

See also: [REPLACE CHIP](#replace), [OLDER SAVES and COMPARE](#compare)

<a id="notes-areas"></a>

## Notes and areas

*The editor*

Right-click an empty spot and choose NOTE or AREA.

- **NOTE**: Text next to your circuit. Double-click it to change it.
- **AREA**: A coloured box with a title. Moving it by its title takes everything inside along. Drag its edges to change its size. Right-click: SELECT INSIDE selects everything in it.
- **EDIT**: Right-click a note or area to change its text and colour; DELETE removes it, not what's inside.

See also: [Selecting and arranging](#selecting)

<a id="compare"></a>

## OLDER SAVES and COMPARE

*Testing*

In the library, OLDER SAVES has the last 20 saves of a chip.

- **COMPARE**: Opens the chip with what changed since then marked: added (green), removed (red outline), moved (arrow), rewired (orange), renamed pins.
- **\< and \>**: Step through the changes. DONE ends it.
- **RESTORE**: Goes back to that save.

See also: [Undo and recovery](#undo-and-recovery), [SAVE ANSWERS (self-test)](#self-test)

<a id="opening"></a>

## OPEN, VIEW and EDIT

*The editor*

Right-click a chip of your own on the board and choose OPEN. It gets a page of its own, starting from what it's doing right then: its inputs and what it remembers.

- **VIEW**: Where it starts. Switch its inputs and watch it run by itself. The board waits. Escape is BACK.
- **EDIT**: Change it. SAVE shows up after the first change, and saves it with the same name.
- **BACK**: Goes back up, to the board just as you left it.
- **The bar**: Shows where you are, like Board › MPU › ALU.

Before a change is saved that reaches other chips, such as a removed pin, a notice lists what changes and where: CONTINUE or CANCEL. OPEN works on the page too, for the chips inside it.

### WATCH OUT

Every copy of the chip gets the change, on every board. To try something without that, make a NEW VERSION first (library).

See also: [Looking inside a chip](#looking-inside), [NEW VERSION, SWITCH ALL](#versions-of-chip), [Tabs and new chips](#tabs)

<a id="parts-panel"></a>

## The parts panel

*The editor*

The panel on the left has every part you can place.

- **LIBRARY**: At the top: open the library. Key: Ctrl+L.
- **Search**: Type part of a name. Enter places the first one.
- **Bars**: One tab for each bar of starred chips, and All for everything. B goes to the next.
- **Folders**: Open and close right there. Long names end in ... and show in full when you point at them.
- **Click or drag**: Places a chip. Point at one to see its pinout.
- **Right-click**: OPEN IN TAB and PINOUT. On a bar, UN-STAR takes it off. STAR is in the library.
- **Grey**: Can't be used here, for example a chip that contains the one you're editing. Point at it to see why.
- **Edge**: Drag it to make the panel wider. « hides the panel, » brings it back.

See also: [The library](#library), [Folders, stars and bars](#folders-bars), [The gates bar](#gates-bar)

<a id="pin-names"></a>

## Pin names, descriptions

*Parts*

- **LABEL & NUMBER**: Right-click an input or output: its name, and its pin number on the chip.
- **DESCRIPTION**: A few words on what the pin does. It's shown when you point at the pin, in the library, and in the datasheet.
- **In the library**: Click a pin on a chip's page to name or describe it. Enter goes to the next pin.
- **Bars and small letters**: While typing: Ctrl+B for a bar (works while off), Ctrl+Equals small and low, Ctrl+Shift+Equals small and high.
- **NOT USED**: Right-click a pin of a chip: puts a cross on it, so you can see later that it's empty on purpose.
- **PINOUT**: Right-click a chip: what each pin does.

Projects from before 1.15.0 got descriptions for pins whose names say what they do, like CLK or D0, once. Descriptions you write are never changed.

See also: [CHECK (pin names)](#label-check), [DATASHEET](#datasheet), [A chip's library page](#chip-page)

<a id="placing"></a>

## Placing and moving parts

*The editor*

- **Place**: Click a part in the panel or the gates bar, then click on the board.
- **Shift**: Place several of the same part. While moving, Shift keeps wires and moves straight.
- **Ctrl**: Snap to the grid (Preferences: EDITING).
- **Scroll wheel**: While placing more than one, changes the space between them.
- **R, F**: Turns a part a quarter, or mirrors it: while placing it, for what's selected, or what's under the mouse.
- **Q**: Hold for a ring with the last eight parts you've used. Move towards one and let go.
- **Shift+click folder**: Takes the first chip from a folder in the parts panel.

Inputs, outputs and buses can only be mirrored, not turned.

See also: [Selecting and arranging](#selecting), [Making wires](#wiring)

<a id="preferences"></a>

## Preferences

*Preferences*

Ctrl+P, MENU: PREFS, or PREFERENCES in the main menu. The pages are on the left; rest the mouse on a setting to see what it does. CONFIRM keeps the changes, CANCEL (or Escape) puts them back.

- **Every project**: LOOK, WIRES, EDITING, MOVING AROUND.
- **This project**: SIMULATION, because it changes what the chips do.
- **The game**: WINDOW, UPDATES, KEYBOARD.

See also: [Preferences: LOOK](#prefs-look), [Preferences: SIMULATION](#prefs-simulation)

<a id="prefs-editing"></a>

## Preferences: EDITING

*Preferences*

How placing and moving things behaves. The same in every project.

- **Snap to grid**: Parts and wire corners land on the grid: while Ctrl is held, when the grid is shown, or always. (Hold Ctrl, If Grid Shown, Always)
- **Zoom into chips**: Keep scrolling in on a chip and it opens where it is, still running, down to the NAND gates. Scroll out to leave it. (Off, On)
- **Gates bar**: A bar at the bottom of the board with NAND, AND, OR, XOR, NOR, XNOR and NOT, ready to place. Its ▼ button folds it to a small GATES tab. (Show, Hide)

See also: [The gates bar](#gates-bar), [Looking inside a chip](#looking-inside)

<a id="prefs-help"></a>

## Preferences: HELP

*Preferences*

Help in the game: hints, ? buttons, guides and tips.

- **Hints**: Rest the mouse on a button for a moment, and a box says what it does. (Off, On)
- **? buttons**: A ? at the top right of many menus, which opens the help at the topic for that menu. (Show, Hide)
- **Guides**: The guides in the help: how to go about building kinds of things, such as a counter or a bus. (Show, Hide)
- **Tips**: A tip under the buttons of the main menu, a different one each time. (Show, Hide)
- **OPEN THE HELP**: This help, at the start.

See also: [Welcome](#welcome), [Tips](#tips)

<a id="prefs-keyboard"></a>

## Preferences: KEYBOARD

*Preferences*

Every command has a key, and every key can be changed. Keys are the same in every project.

- **CHANGE KEYS**: Every command. Click its key, then press the new one. DONE goes back.

See also: [All the keys](#keys)

<a id="prefs-look"></a>

## Preferences: LOOK

*Preferences*

How the board looks. The same in every project.

- **Theme**: Colours of the board, the wires and the menus. CUSTOM lets you choose your own. (Dark, Light, Blueprint, Green Screen, Custom)
- **Show grid**: Lines on the board to line things up with. Snap to grid and Straight wires can follow them. (Off, On)
- **Minimap**: A small map of the whole chip in a corner, shown when the chip doesn't fit on the screen. (If Needed, Off)
- **Show I/O pin labels**: Names of the chip's own inputs and outputs, next to them on the board. (Always, On Hover, )
- **Show chip pin names**: Names of the pins of the parts on the board: always, when the mouse is over the part, or while the key is held. (Always, On Hover, )
- **Gate symbols**: AUTOMATIC draws chips that work like AND, OR, NOT and the other gates as gate symbols. BY HAND: you choose for each chip (CUSTOMIZE). (Automatic, By Hand)
- **Speed bar**: The bar at the top with RUN, STEP, the speed slider, the clock and FAULTS. (Show, Hide)

See also: [Themes and wire colours](#themes), [How a chip looks](#customize)

<a id="prefs-moving"></a>

## Preferences: MOVING AROUND

*Preferences*

How the view moves. Drag with the right or middle mouse button (or Alt and the left one) to move it. The same in every project.

- **Scrolling**: AUTOMATIC: a touchpad moves the view in every direction and a mouse wheel zooms. ZOOMS or MOVES: scrolling always does that. Ctrl+scroll (a pinch on a touchpad) zooms, and scrolling sideways moves. (Automatic, Zooms, Moves)
- **Smooth movement**: ON: zooming and moving by scrolling glide there in about a tenth of a second. OFF: the view jumps there at once. (On, Off)
- **Zoom speed**: How far one notch of the mouse wheel zooms.
- **Scroll move speed**: How far scrolling moves the view: one notch of the mouse wheel, or a swipe on a touchpad.
- **Drag-zoom speed**: How fast dragging with Alt and the right mouse button zooms.
- **Edge-pan speed**: How fast the view moves when you drag something to the edge of the screen.
- **Invert scrolling**: Turns the mouse wheel's direction around, for zooming and for moving. (Off, On)

See also: [Moving around](#moving-around)

<a id="prefs-simulation"></a>

## Preferences: SIMULATION

*Preferences*

How this project's chips run. Each project has its own, because these change what its chips do.

- **Sim status**: PAUSED stops the simulation, so that you can go one step (STEP) or one clock tick (TICK) at a time. (Active, Paused)
- **Unwired inputs**: An input with no wire is UNKNOWN (shown as x), or counts as 0, as in older versions of the game. (Unknown, Count as 0)
- **Same result every run**: Normally gates take turns in a changing order and memory starts random, as in a real circuit. ON makes every run the same, which helps to find a fault. (Off, On)
- **Steps per half clock tick**: How many steps the circuit gets before the CLOCK changes. Too few, and a slow circuit can't keep up.

See also: [Running and stepping](#running), [What a wire shows](#signals)

<a id="prefs-updates"></a>

## Preferences: UPDATES

*Preferences*

New versions of DLS Workbench, from GitHub.

- **Check for updates**: ON START looks for a new version when the game starts, and offers it in the main menu. NEVER doesn't go online. (On Start, Never)
- **VERSIONS**: Every version from 1.7.0 on, to change to, also an older one.

See also: [Updates and VERSIONS](#game-versions)

<a id="prefs-window"></a>

## Preferences: WINDOW

*Preferences*

The game's window. Changes here are made when you press CONFIRM.

- **Resolution**: Size of the window, when it isn't full screen. (1920 x 1080, 1920 x 1080, 1920 x 1080, 1920 x 1080)
- **Fullscreen**: OFF: a window. MAXIMIZED: a window as big as the screen. BORDERLESS: the whole screen. EXCLUSIVE: the whole screen, only for the game. (Off, Maximized, Borderless, Exclusive)
- **VSync**: Draws in step with the screen, which stops tearing and saves power. (Off, On)
- **Open where I left off**: Start in the project and chips that were open when the game was closed, instead of in the main menu. (Off, On)

See also: [Your saves](#saves)

<a id="prefs-wires"></a>

## Preferences: WIRES

*Preferences*

How wires look, and how they're drawn. The same in every project.

- **Values on wires**: The number that a wire of more than one bit carries, written on it. (Show, Hide)
- **Wire info**: A box with a wire's name, its value and where it goes, while the mouse is over it. (On Hover, Off)
- **Wire crossings**: BRIDGES draws a small hop where two wires cross without being joined. PLAIN just crosses them. (Bridges, Plain)
- **Wire colours**: AS CHOSEN uses each wire's own colour. BY JOB colours wires by what they carry: clock, data, address, control. (As Chosen, By Job)
- **Straight wires**: Wires only go across and up or down: while Shift is held, when the grid is shown, or always. (Hold Shift, If Grid Shown, Always)

See also: [How wires look](#wire-looks)

<a id="probes"></a>

## PROBE

*Testing*

Right-click a wire: PROBE clips a small label onto it that always shows its value. Right-click the probe: BINARY, HEX or DECIMAL. Drag it wherever it's easiest to read; a line shows its wire. DELETE takes it off.

See also: [The recorder (RECORD)](#recorder)

<a id="program-window"></a>

## The program window

*Programs and the MPU*

Right-click a chip with a ROM inside (like the MPU) and choose PROGRAM. The window stays on the right while you work.

- **RUN, STEP, RESET**: Work the board's pins of those names.
- **ROWS**: Every row of the ROM in hex and in words, with a note. Lit while it runs. Click a value or note to change it.
- **WORDS**: Write the program in INSTRUCTIONS or SIMPLE. The line under it says if it fits, or what's wrong where.
- **LOAD**: Puts it in the ROM.
- **SAVE, OPEN**: Programs are files in the project's Programs folder.
- **EXAMPLES**: Programs that come with the game.
- **MEMORY**: All the RAM inside the MPU and on the board.

A change to a ROM inside a part saves that part, so every board with it gets the program.

See also: [Writing in INSTRUCTIONS](#instructions), [Writing in SIMPLE](#simple), [RAM and ROM](#memory)

<a id="projects"></a>

## Projects

*Getting started*

A project is a set of chips that you build together, with its own library and preferences for the simulation. The example project, Pinout Chips, comes with the game.

- **NEW PROJECT**: In the main menu. Give it a name; it starts with NAND and the other built-in parts.
- **OPEN PROJECT**: The list of your projects. Pick one, then OPEN. DUPLICATE makes a copy, RENAME gives it another name, DELETE removes it (you're asked first).
- **Chips from elsewhere**: To use chips from another project, SHARE them there and ADD SHARED CHIP here.

See also: [SHARE, ADD SHARED CHIP](#share), [Your saves](#saves), [Your first chip](#first-chip)

<a id="memory"></a>

## RAM and ROM

*Parts*

### RAM

One part, from 2 to 64K rows with 1 to 32 bits each. Right-click: SIZE.

- **A**: The row.
- **D**: What to store.
- **WE**: On: store D when CLK goes on.
- **Q**: Always shows what's in the row.

Like a real one, it starts with random contents. When searching, you can type a size, like ram 4kx16.

### ROM

- **EDIT**: Right-click: one row per address. Enter goes to the next row.
- **PASTE ALL**: Puts in a whole program you've copied, one value per line.
- **Display**: HEX, binary or decimal. Rows with letters need HEX.
- **PROGRAM**: On a chip with a ROM inside: the program window.

See also: [The program window](#program-window), [Memory and addresses](guides.md#guide-memory)

<a id="recorder"></a>

## The recorder (RECORD)

*Testing*

Right-click a wire or pin: RECORD. A panel at the bottom draws its signal over time, one row for each signal.

- **Scroll**: Zooms in time. Drag to move back and forth.
- **Click**: Picks a moment: every row shows its value there.
- **Right-click a name**: RENAME, MOVE UP, MOVE DOWN or REMOVE.
- **Top edge**: Drag it to make the panel taller.
- **GO BACK TO HERE**: With REWIND on, goes back to that moment.

It keeps the last 10,000 steps.

See also: [REWIND](#rewind), [STOP WHEN](#stop-when)

<a id="replace"></a>

## REPLACE CHIP

*The editor*

Right-click a chip: REPLACE CHIP puts another chip in its place. Wires stay connected to pins with the same names, so a newer version of a chip, or one with the same pins, drops right in.

See also: [NEW VERSION, SWITCH ALL](#versions-of-chip)

<a id="rewind"></a>

## REWIND

*Testing*

REWIND in the top bar remembers every step from then on. \< next to it goes back one step; in the recorder, click a moment: GO BACK TO HERE. Everything goes back: wires, RAM, displays, clocks, and your inputs. Running on from an earlier moment forgets what came after it. It keeps up to 512 MB of steps, and big circuits run about half as fast while it's on.

See also: [The recorder (RECORD)](#recorder), [Running and stepping](#running)

<a id="right-click"></a>

## Right-click menus

*The editor*

Right-click anything to see what you can do with it. What's there depends on what it is. While you're only looking inside a chip, the entries that would change it aren't there.

### A CHIP

- **VIEW**: Look inside it while it runs, as part of the board.
- **OPEN**: A page of its own, starting from what it's doing now: VIEW to try it, EDIT to change it.
- **OPEN IN TAB**: The saved chip, in a tab of its own.
- **PINOUT**: What each of its pins does.
- **TRUTH TABLE**: What comes out for every combination of inputs.
- **EXPLAIN**: What each output does, as a formula, and in words for well-known chips.
- **LABEL**: A name: on a chip, shown on it; on a wire, shared by everything joined to it.
- **ROTATE, MIRROR**: Turn it a quarter, or mirror it.
- **REPLACE CHIP**: Put another chip in its place. Wires stay on pins with the same names.
- **UNPACK**: Replace it with the parts inside it.
- **FOLD PINS**: Pins that belong together, like D0 to D7, become one wide pin. UNFOLD PINS separates them again.
- **DELETE**: Delete it.

### A PIN OR A WIRE

- **RECORD**: Draw its signal over time, in the recorder at the bottom.
- **STOP WHEN**: Pause as soon as it becomes 1, 0 or a number you choose.
- **PROBE**: Clip on a small label that always shows its value.
- **TRACE**: Light up everything its signal reaches.
- **TRACE BACK**: Light up everything it comes from.
- **NOT USED**: Mark a pin of a chip as empty on purpose. USED takes the mark off.
- **EDIT**: A wire: move its corners. A ROM: fill in its rows. A PULSE: how long it stays on. A note or area: its text and colour.
- **TIDY**: A better path for the wire, with few corners and crossings.
- **Colours**: On a pin, the colour of its wires. On an LED or LED BAR, the colour it lights up in.

### AN INPUT OR OUTPUT

- **LABEL & NUMBER**: Its name, and its pin number on the finished chip.
- **DESCRIPTION**: What the pin does, for its tooltip, the library and the datasheet.
- **DIRECTION & BITS**: Input, output or two-way, with 1 to 32 bits.
- **LABEL BIT**: A name for the one bit you right-clicked, on a wide pin.
- **FLIP**: Face the other way.
- **PUSH BUTTON**: A 1-bit input that's on only while you hold it. SWITCH makes it a switch again.
- **TALL, SMALL**: A light for each bit, one above the other, or one small box with the value.

### EVERYTHING ELSE

- **COPY**: Copy what's selected.
- **TIDY WIRES**: Better paths for the wires of what's selected.
- **MAKE CHIP**: Turn what's selected into a chip of its own.
- **NOTE, AREA**: A note, or a coloured box with a title, where you right-clicked.
- **PASTE**: What you copied, where you right-clicked.
- **SELECT INSIDE**: Select everything in the area.
- **BINARY, HEX, DECIMAL**: How a probe shows its value.
- **SPEED**: A clock's own speed.
- **SIZE**: How many rows and bits a RAM has.
- **BITS**: How many bits a splitter, merger or BUS has.
- **REBIND**: Which key a KEY listens to.
- **PROGRAM**: The program window, for a chip with a ROM inside.
- **SHOW CONTENTS**: What's in a ROM, while you're only looking.
- **UN-STAR**: Take it off this bar of the parts panel.
- **RENAME, MOVE UP, MOVE DOWN, REMOVE**: For a row of the recorder (and REMOVE for a STOP WHEN).

See also: [Changing a wire](#wire-menu), [Pin names, descriptions](#pin-names), [Tools for finding faults](#testing-tools)

<a id="running"></a>

## Running and stepping

*Testing*

- **PAUSE, RUN**: In the top bar. Key: Ctrl+Space.
- **STEP**: One step: each gate reacts once. Key: Space.
- **TICK**: Runs until just before the clock goes on again. Key: Right.
- **Speed**: Drag the steps/s slider in the top bar.

Gates in a real circuit are never equally fast, so the game changes their order all the time, and memory starts random. That's how a circuit that only works by luck shows itself. Preferences: SIMULATION, Same result every run makes every run the same, which helps when looking for a fault.

See also: [The top bar](#top-bar), [REWIND](#rewind), [Preferences: SIMULATION](#prefs-simulation)

<a id="self-test"></a>

## SAVE ANSWERS (self-test)

*Testing*

On a chip's page in the library, SAVE ANSWERS remembers what the chip does now. From then on it's tested again in the background after every save and when the project opens: a green tick while it still does the same, a red ! with what's different when it doesn't. For a chip that remembers things, RECORD each input, run it a while, then SAVE ANSWERS: the recording is played back from switching on.

See also: [TRUTH TABLE and EXPLAIN](#truth-table), [OLDER SAVES and COMPARE](#compare), [A chip's library page](#chip-page)

<a id="saving"></a>

## Saving a chip

*The editor*

MENU: SAVE CHIP, or Ctrl+S, opens the save menu.

- **Name**: The chip's name. It has to be new, unless you're saving the same chip.
- **SAVE**: Saves it. Every chip that uses it gets the change.
- **SAVE AS**: A copy under a new name, for a chip that's been saved before.
- **RENAME**: Gives it another name everywhere it's used.
- **SAVE IN**: Choose the library folder it goes in.
- **CUSTOMIZE**: How it looks: size, colour, where the pins go.

### WATCH OUT

Saving a change that reaches other chips, such as a pin you've removed, changes them too: their wires to that pin go. When you've opened a chip with OPEN, a notice lists what changes first.

See also: [How a chip looks](#customize), [OPEN, VIEW and EDIT](#opening), [The library](#library)

<a id="selecting"></a>

## Selecting and arranging

*The editor*

- **Drag on the board**: Selects everything in the box. Shift+click adds or takes away.
- **Ctrl+A**: Selects everything.
- **Ctrl+C, Ctrl+X, Ctrl+V**: Also from one chip to another. The wires between the parts come along.
- **Shift+D, Alt+D**: A copy of what's selected.
- **Backspace, Delete**: Deletes what's selected.

### WITH SEVERAL PARTS SELECTED

- **Right-click**: COPY, ROTATE, MIRROR, TIDY WIRES, MAKE CHIP, DELETE.
- **ALIGN**: Puts them in line with the one that's furthest to that side.
- **SPACE**: Leaves the same gap between all of them.
- **TIDY WIRES**: Finds better paths for their wires, with few corners and crossings.
- **AREA**: A coloured box with a title around them.
- **MAKE CHIP**: Turns them into a chip of their own.

See also: [MAKE CHIP and UNPACK](#make-chip), [Notes and areas](#notes-areas), [Changing a wire](#wire-menu)

<a id="share"></a>

## SHARE, ADD SHARED CHIP

*Sharing*

### SHARE

Library: pick a chip, EXPORT, SHARE. One .dlschip file with the chip and every chip of yours inside it, in the Shared Chips folder, ready to send.

### ADDING ONE

- **Drop it**: Drop the file on the game window.
- **ADD SHARED CHIP**: At the bottom of the library: the files in Shared Chips. Pick one, then ADD. SHOW FOLDER opens the folder, BACK goes back.

Your own chips are never changed. If you have a different chip with the same name, the new one is added as NAME (shared). The chips go in a folder called SHARED.

See also: [DATASHEET](#datasheet), [The library](#library)

<a id="shopping-list"></a>

## SHOPPING LIST

*Extras*

Library: EXPORT, SHOPPING LIST. A page for building the chip for real, with 74HC chips on 5 V: what to buy, breadboard layouts, every wire hole to hole, and ROM contents for an EEPROM programmer. Parts with no simple real version (DIAL, NUMBER PAD, DICE, TEXT SCREEN, dot displays) are listed as left out.

See also: [VERILOG](#verilog)

<a id="stop-when"></a>

## STOP WHEN

*Testing*

Right-click a wire: STOP WHEN pauses the simulation as soon as it becomes 1, 0, or a number you choose. The top bar says STOPPED, a message says why, and the view moves to the wire. Several can be set at once; they're listed in the recorder's header, and right-click one there: REMOVE.

See also: [The recorder (RECORD)](#recorder), [Running and stepping](#running)

<a id="tabs"></a>

## Tabs and new chips

*The editor*

Every chip that you open with OPEN IN TAB (in the library, the parts panel, or a chip's right-click menu) gets a tab at the top. + at the end of the tabs starts an empty chip.

- **+**: A new, empty chip, in a tab of its own.
- **A dot**: The chip has changes that aren't saved.
- **Ctrl+Tab, Ctrl+Shift+Tab**: The next tab, the one before.
- **Ctrl+W**: Closes the tab. So does its cross, or the middle mouse button. You're asked first if anything isn't saved.

Only the chip you're looking at runs. The next time you start the game it opens the same tabs, at the same place (Preferences: WINDOW, Open where I left off). On a chip's own page (OPEN), there are no tabs: BACK goes back.

See also: [OPEN, VIEW and EDIT](#opening), [Saving a chip](#saving)

<a id="themes"></a>

## Themes and wire colours

*Extras*

Preferences: LOOK, Theme: Dark, Light, Blueprint, Green Screen, or Custom (your own background, grid and wire colours: EDIT CUSTOM THEME). Preferences: WIRES, Wire colours: BY JOB colours wires by what they carry.

See also: [Preferences: LOOK](#prefs-look), [How wires look](#wire-looks)

<a id="tips"></a>

## Tips

*Getting started*

One of these is shown under the buttons of the main menu, a different one each time.

Rest the mouse on a button for a moment to see what it does.

Right-click anything to see what you can do with it.

F1 opens the help, on the board and in the main menu.

Ctrl+F finds a chip by its name, to place it.

Every key can be changed: PREFERENCES, KEYBOARD, CHANGE KEYS.

RECORD, on a wire's right-click menu, draws its signal over time.

STOP WHEN pauses the moment a signal becomes what you choose.

REWIND, in the top bar, lets you go back step by step.

FAULTS, in the top bar, lists what looks wrong in a chip.

EXPLAIN, on a chip's right-click menu, says what each output does.

MAKE CHIP turns the parts you selected into a chip of their own.

OLDER SAVES, on a chip's library page, has its last 20 saves.

The guides in the help show how to build registers, counters, buses and more.

Hold Shift while placing a part to place several of it.

Ctrl+Z undoes and Ctrl+Shift+Z redoes, also for names, colours and the contents of a ROM.

See also: [Welcome](#welcome), [All the keys](#keys)

<a id="testing-tools"></a>

## Tools for finding faults

*Testing*

- **Right-click a wire**: RECORD, PROBE, STOP WHEN, TRACE.
- **Right-click a chip**: TRUTH TABLE, EXPLAIN.
- **The top bar**: FAULTS, REWIND.
- **The library**: SAVE ANSWERS, TRUTH TABLE, OLDER SAVES: COMPARE, CHECK.

They all work while looking inside a chip too.

See also: [Finding a fault](guides.md#guide-fault), [The recorder (RECORD)](#recorder), [FAULTS](#faults)

<a id="top-bar"></a>

## The top bar

*The editor*

- **PAUSE, RUN**: Stops or starts the simulation. Key: Ctrl+Space.
- **STEP**: Pauses, then goes one step: each gate reacts once. Key: Space.
- **TICK**: Runs until just before the clock goes on again. Key: Right.
- **steps/s**: How many steps a second. Drag the slider; all the way right is as fast as it can.
- **CLOCK**: How fast every CLOCK goes, in Hz. Click it to change it.
- **REWIND**: Remembers every step from now on, so that \< can go back.
- **FAULTS**: A list of what looks wrong in the chip, marked on it.
- **STOPPED**: Shown when a STOP WHEN has paused it.

The bar can be hidden in Preferences: LOOK, Speed bar.

See also: [Running and stepping](#running), [REWIND](#rewind), [FAULTS](#faults), [CLOCK and PULSE](#clock), [STOP WHEN](#stop-when)

<a id="touchscreen"></a>

## Touchscreens

*Getting started*

Everything works with your fingers too, on a laptop or tablet with a touchscreen.

- **Tap**: A click: place a part, start or end a wire, switch an input.
- **Drag on empty space**: Moves the view.
- **Drag on a part**: Moves the part.
- **Press and hold**: A ring fills up, then the right-click menu opens.
- **Hold, then drag**: A selection box.
- **Two fingers**: Pinch to zoom, move them to move the view. Over a menu or a list they scroll it.

With a mouse and a touchscreen together, the mouse takes over again as soon as it moves.

See also: [Moving around](#moving-around)

<a id="trace"></a>

## TRACE and TRACE BACK

*Testing*

Right-click a wire or pin: TRACE lights up everything its signal reaches, and the rest fades. TRACE BACK shows everything it comes from. Escape ends it.

See also: [FAULTS](#faults)

<a id="truth-table"></a>

## TRUTH TABLE and EXPLAIN

*Testing*

Right-click a chip: TRUTH TABLE shows what comes out for every combination of inputs. Chips that remember things are tried from switching on. COPY puts it in the clipboard as text. EXPLAIN shows what each output does as a formula, and in words for well-known chips like adders and selectors. It's also on every chip's page in the library.

See also: [SAVE ANSWERS (self-test)](#self-test), [CHIP FROM TABLE](#chip-from-table)

<a id="io-pins"></a>

## Two-way pins (I/O)

*Parts*

An I/O pin sends and receives through the same pin, like the data pins of real processors and memory.

- **To send**: Connect a 3-STATE BUFFER to it. While its ENABLE is on, the chip sends; while off, it lets go of the wire.
- **To receive**: A wire from the pin to whatever reads it. It carries what's on the wire, whoever sent it.
- **Testing it**: Click its light to send 1, then 0, then stop. The arrow starts or stops sending.

### WATCH OUT

Only one chip may send at a time. If nobody sends, the wire is black (read as 0); if two send different values, the result is random.

See also: [3-STATE BUFFER and buses](#buffer), [A shared bus](guides.md#guide-bus)

<a id="undo-and-recovery"></a>

## Undo and recovery

*Getting started*

### UNDO

- **Ctrl+Z, Ctrl+Shift+Z**: Undo and redo. Works for names, colours, wires, and the contents of a ROM too.

### OLDER SAVES

The library keeps the last 20 saves of every chip. Pick a chip, then OLDER SAVES: COMPARE shows what changed since, and RESTORE goes back to it.

### AFTER A CRASH

Open the project again: the game offers the work that wasn't saved.

### BACKUPS

Before the game changes your saves by itself, such as the first time a project is opened in a new version, it makes a copy of the project in a folder next to Projects, with the date in its name.

See also: [OLDER SAVES and COMPARE](#compare), [Your saves](#saves)

<a id="game-versions"></a>

## Updates and VERSIONS

*About*

- **UPDATE**: When there's a new version, the main menu offers it. Your chips stay as they are.
- **VERSIONS**: In the main menu: every version from 1.7.0 on. An older one asks first and backs up your projects.

From 1.12.0 on, a chip keeps what an older version doesn't know about, so going back and forth loses nothing.

See also: [Preferences: UPDATES](#prefs-updates)

<a id="verilog"></a>

## VERILOG

*Extras*

Library: EXPORT, VERILOG. The chip as Verilog, one module per chip, and a test bench that runs it for 1000 clock cycles. In the project's Verilog folder. Every CLOCK becomes one input, clk.

See also: [SHOPPING LIST](#shopping-list)

<a id="welcome"></a>

## Welcome

*Getting started*

DLS Workbench is Digital Logic Sim with tools for building chips like real ones: chips with pinouts, datasheets and descriptions, tools for testing and finding faults, an 8-bit processor you can program in words, and ways to share what you make.

This help has a topic for every feature. Pick one on the left, or type in the search field: it looks through the titles and all of the text. Enter shows the first topic it finds.

### FINDING HELP

- **Search**: Type a word, like clock, datasheet or undo.
- **Topics**: Grouped like the game: the editor, parts, wires, testing and so on.
- **Guides**: How to go about building kinds of things, such as a counter or a bus.
- **? buttons**: Many menus have a ? at the top right. It opens the help at the topic for that menu.
- **Hints**: Rest the mouse on a button or a setting to see what it does.
- **CAPITALS**: Names in capitals are buttons and menu entries, as they're called in the game. (The right-click menu writes them in small letters.)
- **On GitHub**: The same text, as Features A to Z and Guides, with pictures in the docs.
- **F1**: Opens and closes this help.
- **Turning them off**: Hints, ? buttons, guides and tips each have a setting: PREFERENCES, HELP.

See also: [Your first chip](#first-chip), [Moving around](#moving-around), [What's on the screen](#screen), [All the keys](#keys), [Tips](#tips)

<a id="signals"></a>

## What a wire shows

*Wires*

- **Dark or bright red**: Off (0) or on (1).
- **Black**: Nothing drives it right now.
- **Turquoise**: Unknown: it could be 0 or 1, so the game doesn't guess.

### WHERE UNKNOWN COMES FROM

- **An input with no wire**: Connect ALWAYS 0 or ALWAYS 1 if it should stay the same.
- **A wire nobody drives**: Like a bus whose buffers are all off.

Follow the turquoise wires back to where they start, and you've found the cause. FAULTS does that for you. Preferences: SIMULATION, Unwired inputs: COUNT AS 0 treats them as off, as older versions did. If two outputs on one wire disagree, it's up to chance which one wins, so the wire can flicker.

See also: [FAULTS](#faults), [Preferences: SIMULATION](#prefs-simulation)

<a id="screen"></a>

## What's on the screen

*The editor*

- **The top bar**: PAUSE, STEP, TICK, the speed, the CLOCK speed, REWIND and FAULTS.
- **Tabs**: Under it: MENU, a tab for each open chip, and + for a new one.
- **MENU**: New chip, save, find, preferences, help and quit.
- **Parts panel**: On the left: LIBRARY, a search, the bars and folders of parts.
- **The board**: The chip you're working on. Its inputs are on the left, outputs on the right.
- **Gates bar**: At the bottom: NAND to NOT, ready to place.
- **Minimap**: In a corner, when the chip doesn't fit on the screen.

See also: [The top bar](#top-bar), [Tabs and new chips](#tabs), [MENU](#menu), [The parts panel](#parts-panel), [The gates bar](#gates-bar)

<a id="wide-pins"></a>

## Wide pins and buses

*Parts*

A pin or a wire can carry 1 to 32 bits, so eight wires can be one.

- **FOLD PINS**: Right-click a chip: pins that belong together, like D7 to D0, become one wide pin.
- **UNFOLD PINS**: Gets the separate pins back.
- **Splitter, merger**: Take a wide wire apart, or put one together. Right-click: BITS.
- **BUS**: Any number of bits. Right-click: BITS.
- **Names**: A wide pin shows the names of the pins its bits go to. Right-click one bit of it: LABEL BIT names that bit yourself.

Pins belong together when they have the same name with numbers after it, without gaps: D0, D1, D2, D3.

See also: [Inputs and outputs](#pins), [Making wires](#wiring)

<a id="instructions"></a>

## Writing in INSTRUCTIONS

*Programs and the MPU*

One instruction per line, from the MPU's instruction list.

- **; or //**: Comments. They become the notes of their rows.
- **loop:**: A label: stands for the row it's on.
- **TOTAL = 0x10**: A name for a number.
- **Numbers**: 42, 0x2A, 2Ah, $2A or %00101010, and sums like TOTAL + 1.
- **Board names**: OUTPUT, INPUT on MPU Board; DISPLAY, LIGHTS, SCREEN, SWITCHES, DICE, DIAL, PAD on MPU Board 2.
- **AT 0xF0**: Puts the next instruction at row F0.
- **ROW 2405**: A raw row, in hex.

See also: [Writing in SIMPLE](#simple), [The program window](#program-window)

<a id="simple"></a>

## Writing in SIMPLE

*Programs and the MPU*

A small language that's turned into instructions for you.

- **x = 5, x = y + 3**: Also -, and, or, xor.
- **x = input**: Reads INPUT. On MPU Board 2: switches, dial, pad or dice.
- **show x**: Puts x on the board's display.
- **repeat 5 times**: The lines up to end, 5 times.
- **while x is less than y**: As long as it's true. Also is, is not, is more than.
- **if x is y**: Then else (optional), then end.
- **forever**: Over and over, up to end.
- **stop**: Stops the program.
- **lights x, say HELLO**: MPU Board 2: the LED BAR, and a line on the screen.

A variable has to get a value on a line above the one that uses it.

See also: [Writing in INSTRUCTIONS](#instructions), [The program window](#program-window)

<a id="first-chip"></a>

## Your first chip

*Getting started*

A chip is a circuit that you save, so that you can use it as a part in other chips. Here is the whole way round, once.

### MAKING IT

- **1. A new chip**: + at the end of the tabs at the top, or Ctrl+N.
- **2. Inputs, outputs**: Place a PIN from the parts panel (In/Out), and connect it. It becomes an input or output by itself.
- **3. Parts**: Click a part in the panel or the gates bar, then click on the board.
- **4. Wires**: Click a pin, then the pin it goes to. Click in between for corners.
- **5. Try it**: Click an input to switch it on and off, and watch the outputs.
- **6. Save it**: MENU: SAVE CHIP, or Ctrl+S. Give it a name.

From then on it's in the parts panel and the library, like any other part.

### GOOD HABITS

- **Names**: Name every input and output (right-click: LABEL & NUMBER). The names are what you see on the chip.
- **Small chips**: Build and test small chips, then use them in bigger ones.
- **Test it**: Before you use a chip, check it with its TRUTH TABLE, or SAVE ANSWERS so it's tested after every save.

See also: [Making wires](#wiring), [Inputs and outputs](#pins), [Saving a chip](#saving), [TRUTH TABLE and EXPLAIN](#truth-table), [Planning a bigger chip](guides.md#guide-plan)

<a id="saves"></a>

## Your saves

*About*

Your projects are separate from the original game's. Ctrl+Alt+Shift+O opens the folder they're in. Backups, Shared Chips, and each project's Datasheets, Programs, Verilog and Shopping Lists folders are next to them.

See also: [Undo and recovery](#undo-and-recovery)

