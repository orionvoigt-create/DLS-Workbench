namespace DLS.Graphics
{
	public static partial class HelpTopics
	{
		// The text of every topic. How it's written:
		//   @ id | Group | Title | words that also find it      a new topic
		//   # HEADING                                          a heading
		//   - NAME :: what it is                               a line with a name on the left
		//   ! Undo, Redo :: what they do                       a line with the keys of commands on the left (the player's own keys)
		//   > id, id                                           "See also", with a button for each topic
		//   %prefs Look                                        every setting of that page of the preferences, with what it does
		//   anything else                                      text; lines that follow each other are one paragraph. {Undo} is the key of a command.
		// The same text makes docs/features.md and docs/guides.md on GitHub.
		const string Source = @"
@ welcome | Getting started | Welcome | start introduction help how hello begin
DLS Workbench is Digital Logic Sim with tools for building chips like real ones: chips with pinouts, datasheets and descriptions, tools for testing and finding faults, an 8-bit processor you can program in words, and ways to share what you make.

This help has a topic for every feature. Pick one on the left, or type in the search field: it looks through the titles and all of the text. Enter shows the first topic it finds.

# FINDING HELP
- Search :: Type a word, like clock, datasheet or undo.
- Topics :: Grouped like the game: the editor, parts, wires, testing and so on.
- Guides :: How to go about building kinds of things, such as a counter or a bus.
- ? buttons :: Many menus have a ? at the top right. It opens the help at the topic for that menu.
- Hints :: Rest the mouse on a button or a setting to see what it does.
- CAPITALS :: Names in capitals are buttons and menu entries, as they're called in the game. (The right-click menu writes them in small letters.)
- On GitHub :: The same text, as Features A to Z and Guides, with pictures in the docs.
- {Help} :: Opens and closes this help.
- Turning them off :: Hints, ? buttons, guides and tips each have a setting: PREFERENCES, HELP.
> first-chip, moving-around, screen, keys, tips

@ first-chip | Getting started | Your first chip | start new make build tutorial beginner
A chip is a circuit that you save, so that you can use it as a part in other chips. Here is the whole way round, once.

# MAKING IT
- 1. A new chip :: + at the end of the tabs at the top, or {NewChip}.
- 2. Inputs, outputs :: Place a PIN from the parts panel (In/Out), and connect it. It becomes an input or output by itself.
- 3. Parts :: Click a part in the panel or the gates bar, then click on the board.
- 4. Wires :: Click a pin, then the pin it goes to. Click in between for corners.
- 5. Try it :: Click an input to switch it on and off, and watch the outputs.
- 6. Save it :: MENU: SAVE CHIP, or {Save}. Give it a name.
From then on it's in the parts panel and the library, like any other part.

# GOOD HABITS
- Names :: Name every input and output (right-click: LABEL & NUMBER). The names are what you see on the chip.
- Small chips :: Build and test small chips, then use them in bigger ones.
- Test it :: Before you use a chip, check it with its TRUTH TABLE, or SAVE ANSWERS so it's tested after every save.
> wiring, pins, saving, truth-table, guide-plan

@ moving-around | Getting started | Moving around | mouse wheel zoom pan drag view camera touchpad scroll
# THE VIEW
- Right mouse button :: Drag to move the view. A right-click without moving opens the menu.
- Middle button :: Drag to move the view too. So does Alt with the left button.
- Mouse wheel :: Zooms, towards the mouse.
- Touchpad :: Two fingers move the view in every direction, a pinch zooms.
- Ctrl + scroll :: Always zooms.
- Edge of the screen :: When you drag a wire, a part or a selection box there, the view follows.
- {ResetCamera} :: Shows the whole chip.
How fast all of this goes, and which way, is in Preferences: MOVING AROUND. Scrolling can also be set to always zoom or always move.

# WATCH OUT
A mouse wheel and a touchpad both scroll. With Scrolling: AUTOMATIC, the game tells them apart by the small, smooth steps a touchpad makes. If it guesses wrong on your computer, choose ZOOMS or MOVES.
> touchscreen, prefs-moving, large-chips

@ touchscreen | Getting started | Touchscreens | touch finger tablet tap hold pinch phone
Everything works with your fingers too, on a laptop or tablet with a touchscreen.
- Tap :: A click: place a part, start or end a wire, switch an input.
- Drag on empty space :: Moves the view.
- Drag on a part :: Moves the part.
- Press and hold :: A ring fills up, then the right-click menu opens.
- Hold, then drag :: A selection box.
- Two fingers :: Pinch to zoom, move them to move the view. Over a menu or a list they scroll it.
With a mouse and a touchscreen together, the mouse takes over again as soon as it moves.
> moving-around

@ undo-and-recovery | Getting started | Undo and recovery  | undo redo mistake restore backup crash lost recover
# UNDO
! Undo, Redo :: Undo and redo. Works for names, colours, wires, and the contents of a ROM too.

# OLDER SAVES
The library keeps the last 20 saves of every chip. Pick a chip, then OLDER SAVES: COMPARE shows what changed since, and RESTORE goes back to it.

# AFTER A CRASH
Open the project again: the game offers the work that wasn't saved.

# BACKUPS
Before the game changes your saves by itself, such as the first time a project is opened in a new version, it makes a copy of the project in a folder next to Projects, with the date in its name.
> compare, saves

@ keys | Getting started | All the keys | keyboard shortcuts hotkeys keys bindings change
Every command has a key, and every key can be changed: CHANGE KEYS below, or Preferences: KEYBOARD. These are your keys.
# SIMULATION
! TogglePaused, Step :: Pause or run. One step.
! ClockTick :: Runs until just before the next tick of the clock.
# CHIPS AND MENUS
! NewChip, Save, Library :: New chip, save chip, library.
! FindChip :: Find a chip. Enter places it, Shift+Enter opens it.
! Preferences, MainMenu, Help :: Preferences, main menu, this help.
! NextTab, PreviousTab, CloseTab :: Next open chip, the one before, close this one.
# EDITING
! Undo, Redo :: Undo, redo.
! Copy, Cut, Paste :: Copy, cut, paste.
! Duplicate, SelectAll :: Duplicate what's selected, select everything.
! Rotate, Mirror :: Turn, mirror. Also while placing a part.
! Delete :: Delete what's selected, or the last corner of a new wire.
! RecentParts :: Hold for the parts you've used lately.
- Escape, Enter :: Cancel or go back. Done changing the shape of a wire.
# THE VIEW
! FindInChip :: Find something in this chip.
! ResetCamera, ToggleGrid, ToggleMinimap :: Show the whole chip, the grid, the minimap.
! TogglePinNames :: Show the names of pins (when chosen in the preferences).
! NextBar :: The next bar of the parts panel.
# TYPING NAMES
- Ctrl+B :: A bar over the letters, for pins that work while off.
- Ctrl+Equals :: Small and low, like the 2 in H2O. Also Ctrl+Shift+Minus.
- Ctrl+Shift+Equals :: Small and high.
# ANYWHERE
- Alt+Enter :: Full screen.
- Ctrl+Alt+Shift+O :: Opens the folder with your saves.

@ projects | Getting started | Projects | project new open main menu rename delete duplicate
A project is a set of chips that you build together, with its own library and preferences for the simulation. The example project, Pinout Chips, comes with the game.
- NEW PROJECT :: In the main menu. Give it a name; it starts with NAND and the other built-in parts.
- OPEN PROJECT :: The list of your projects. Pick one, then OPEN. DUPLICATE makes a copy, RENAME gives it another name, DELETE removes it (you're asked first).
- Chips from elsewhere :: To use chips from another project, SHARE them there and ADD SHARED CHIP here.
> share, saves, first-chip

@ main-menu | Getting started | The main menu | main menu start screen quit title open project
What's there when the game starts, and after QUIT in a project.
- NEW PROJECT :: A new project. Give it a name; it starts with NAND and the other built-in parts.
- OPEN PROJECT :: Your projects, to open one.
- PREFERENCES :: The preferences. SIMULATION belongs to each project, so it can only be changed in a project.
- VERSIONS :: Every version from 1.7.0 on, with what's in it, and INSTALL to change to it.
- HELP :: This help. Key: {Help}.
- QUIT :: Closes the game.
- Tip :: Under the buttons, a different one each time. PREFERENCES, HELP turns them off.
# OPEN PROJECT
- OPEN :: Opens the project you picked.
- DUPLICATE :: A copy of it, under a new name.
- RENAME :: Gives it another name.
- DELETE :: Deletes it, after asking.
- BACK :: Back to the main menu.
> projects, game-versions, tips

@ tips | Getting started | Tips | tips tricks hints ideas
One of these is shown under the buttons of the main menu, a different one each time.

Rest the mouse on a button for a moment to see what it does.

Right-click anything to see what you can do with it.

{Help} opens the help, on the board and in the main menu.

{FindChip} finds a chip by its name, to place it.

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

{Undo} undoes and {Redo} redoes, also for names, colours and the contents of a ROM.
> welcome, keys

@ screen | The editor | What's on the screen | layout overview parts interface board where
- The top bar :: PAUSE, STEP, TICK, the speed, the CLOCK speed, REWIND and FAULTS.
- Tabs :: Under it: MENU, a tab for each open chip, and + for a new one.
- MENU :: New chip, save, find, preferences, help and quit.
- Parts panel :: On the left: LIBRARY, a search, the bars and folders of parts.
- The board :: The chip you're working on. Its inputs are on the left, outputs on the right.
- Gates bar :: At the bottom: NAND to NOT, ready to place.
- Minimap :: In a corner, when the chip doesn't fit on the screen.
> top-bar, tabs, menu, parts-panel, gates-bar

@ menu | The editor | MENU | hamburger menu new chip save find prefs help quit
MENU is at the top left, at the left of the tabs. It stays there when the parts panel is hidden.
- NEW CHIP :: An empty chip, in a new tab. Key: {NewChip}.
- SAVE CHIP :: Saves the chip, or saves it under a name. Key: {Save}.
- FIND CHIP :: Type part of a chip's name to place it. Key: {FindChip}.
- PREFS :: The preferences. Key: {Preferences}.
- HELP :: This help. Key: {Help}.
- QUIT :: Back to the main menu. You're asked first about anything unsaved. Key: {MainMenu}.
- UPDATE TO :: Shown when there's a new version of DLS Workbench.
> saving, preferences, game-versions

@ tabs | The editor | Tabs and new chips | tab open in tab close plus several chips
Every chip that you open with OPEN IN TAB (in the library, the parts panel, or a chip's right-click menu) gets a tab at the top. + at the end of the tabs starts an empty chip.
- + :: A new, empty chip, in a tab of its own.
- A dot :: The chip has changes that aren't saved.
! NextTab, PreviousTab :: The next tab, the one before.
! CloseTab :: Closes the tab. So does its cross, or the middle mouse button. You're asked first if anything isn't saved.
Only the chip you're looking at runs. The next time you start the game it opens the same tabs, at the same place (Preferences: WINDOW, Open where I left off).
On a chip's own page (OPEN), there are no tabs: BACK goes back.
> opening, saving

@ top-bar | The editor | The top bar | pause run step tick speed steps per second clock rewind faults slider
- PAUSE, RUN :: Stops or starts the simulation. Key: {TogglePaused}.
- STEP :: Pauses, then goes one step: each gate reacts once. Key: {Step}.
- TICK :: Runs until just before the clock goes on again. Key: {ClockTick}.
- steps/s :: How many steps a second. Drag the slider; all the way right is as fast as it can.
- CLOCK :: How fast every CLOCK goes, in Hz. Click it to change it.
- REWIND :: Remembers every step from now on, so that < can go back.
- FAULTS :: A list of what looks wrong in the chip, marked on it.
- STOPPED :: Shown when a STOP WHEN has paused it.
The bar can be hidden in Preferences: LOOK, Speed bar.
> running, rewind, faults, clock, stop-when

@ parts-panel | The editor | The parts panel | library search panel sidebar folders bars tabs starred hide
The panel on the left has every part you can place.
- LIBRARY :: At the top: open the library. Key: {Library}.
- Search :: Type part of a name. Enter places the first one.
- Bars :: One tab for each bar of starred chips, and All for everything. {NextBar} goes to the next.
- Folders :: Open and close right there. Long names end in ... and show in full when you point at them.
- Click or drag :: Places a chip. Point at one to see its pinout.
- Right-click :: OPEN IN TAB and PINOUT. On a bar, UN-STAR takes it off. STAR is in the library.
- Grey :: Can't be used here, for example a chip that contains the one you're editing. Point at it to see why.
- Edge :: Drag it to make the panel wider. « hides the panel, » brings it back.
> library, folders-bars, gates-bar

@ gates-bar | The editor | The gates bar | gates nand and or xor nor xnor not bottom bar
At the bottom of the board: NAND, AND, OR, XOR, NOR, XNOR and NOT. Click one, then the board. Hold Shift to place more than one.
- Which chip :: Your own chip for that gate: the one with its name if it works like that gate, or else the one with the shortest name that does.
- Grey :: You haven't made that gate yet. Point at it to see how. Make a chip that works like it, and it shows up by itself.
- ▼ :: Folds the bar to a small GATES tab. Preferences: EDITING hides it.
Gates with more inputs are in the Gates folder. The seven gates are kept only in the Gates folder, and on the Gates bar.
> nand, parts-panel

@ placing | The editor | Placing and moving parts | place move drag shift ctrl snap grid rotate mirror recent
- Place :: Click a part in the panel or the gates bar, then click on the board.
- Shift :: Place several of the same part. While moving, Shift keeps wires and moves straight.
- Ctrl :: Snap to the grid (Preferences: EDITING).
- Scroll wheel :: While placing more than one, changes the space between them.
! Rotate, Mirror :: Turns a part a quarter, or mirrors it: while placing it, for what's selected, or what's under the mouse.
! RecentParts :: Hold for a ring with the last eight parts you've used. Move towards one and let go.
- Shift+click folder :: Takes the first chip from a folder in the parts panel.
Inputs, outputs and buses can only be mirrored, not turned.
> selecting, wiring

@ selecting | The editor | Selecting and arranging  | select copy paste duplicate align space tidy area box
- Drag on the board :: Selects everything in the box. Shift+click adds or takes away.
! SelectAll :: Selects everything.
! Copy, Cut, Paste :: Also from one chip to another. The wires between the parts come along.
! Duplicate :: A copy of what's selected.
! Delete :: Deletes what's selected.
# WITH SEVERAL PARTS SELECTED
- Right-click :: COPY, ROTATE, MIRROR, TIDY WIRES, MAKE CHIP, DELETE.
- ALIGN :: Puts them in line with the one that's furthest to that side.
- SPACE :: Leaves the same gap between all of them.
- TIDY WIRES :: Finds better paths for their wires, with few corners and crossings.
- AREA :: A coloured box with a title around them.
- MAKE CHIP :: Turns them into a chip of their own.
> make-chip, notes-areas, wire-menu

@ make-chip | The editor | MAKE CHIP and UNPACK | make chip unpack extract inline refactor
# MAKE CHIP
Select some parts and press MAKE CHIP. They're replaced by a new chip that has them inside. It gets a pin for every wire that went in or out, named after what it's connected to, and those wires stay connected.
# UNPACK
Right-click a chip: UNPACK replaces it with the parts inside it, and moves everything else out of the way. The chip stays in your library.
> selecting, saving

@ saving | The editor | Saving a chip | save save as save in rename folder name
MENU: SAVE CHIP, or {Save}, opens the save menu.
- Name :: The chip's name. It has to be new, unless you're saving the same chip.
- SAVE :: Saves it. Every chip that uses it gets the change.
- SAVE AS :: A copy under a new name, for a chip that's been saved before.
- RENAME :: Gives it another name everywhere it's used.
- SAVE IN :: Choose the library folder it goes in.
- CUSTOMIZE :: How it looks: size, colour, where the pins go.
# WATCH OUT
Saving a change that reaches other chips, such as a pin you've removed, changes them too: their wires to that pin go. When you've opened a chip with OPEN, a notice lists what changes first.
> customize, opening, library

@ customize | The editor | How a chip looks | customize size colour color shape symbol pins layout name position gate symbols
SAVE: CUSTOMIZE changes how the chip looks on other boards.
- Size, colour :: Drag its corner, pick a colour.
- Pins :: Drag them to any side.
- Name :: Where the name goes, or none.
- Shape :: A box, or the symbol of AND, NAND, OR, NOR, XOR, XNOR, NOT or a buffer.
# GATE SYMBOLS
A new chip that does the same as one of the gates (one output, up to 10 inputs, nothing it remembers) is drawn as that gate's symbol, and a note says so. CUSTOMIZE: Shape changes it back. Preferences: LOOK, Gate symbols: BY HAND turns this off.
> saving, prefs-look

@ opening | The editor | OPEN, VIEW and EDIT  | open view edit page back look inside try change
Right-click a chip of your own on the board and choose OPEN. It gets a page of its own, starting from what it's doing right then: its inputs and what it remembers.
- VIEW :: Where it starts. Switch its inputs and watch it run by itself. The board waits. Escape is BACK.
- EDIT :: Change it. SAVE shows up after the first change, and saves it with the same name.
- BACK :: Goes back up, to the board just as you left it.
- The bar :: Shows where you are, like Board › MPU › ALU.
Before a change is saved that reaches other chips, such as a removed pin, a notice lists what changes and where: CONTINUE or CANCEL.
OPEN works on the page too, for the chips inside it.
# WATCH OUT
Every copy of the chip gets the change, on every board. To try something without that, make a NEW VERSION first (library).
> looking-inside, versions-of-chip, tabs

@ looking-inside | The editor | Looking inside a chip | view look inside zoom into chips back running
Right-click a chip: VIEW looks inside it while it runs, as part of the board. What you see is what that copy of the chip is doing. Back or Escape comes out.
It only looks: the inputs come from the board, and nothing can be changed. To switch its inputs or change it, use OPEN.
Right-click works inside, with everything that doesn't change the chip: PINOUT, VIEW (to look deeper), RECORD, TRACE, SHOW CONTENTS.
# ZOOM INTO CHIPS
With Preferences: EDITING, Zoom into chips on, keep scrolling in on a chip until it fills the screen, and you're looking inside it, still running. Scroll out to come back out, one chip at a time.
> opening, prefs-editing

@ replace | The editor | REPLACE CHIP | replace swap chip another
Right-click a chip: REPLACE CHIP puts another chip in its place. Wires stay connected to pins with the same names, so a newer version of a chip, or one with the same pins, drops right in.
> versions-of-chip

@ notes-areas | The editor | Notes and areas | note comment text area box group title
Right-click an empty spot and choose NOTE or AREA.
- NOTE :: Text next to your circuit. Double-click it to change it.
- AREA :: A coloured box with a title. Moving it by its title takes everything inside along. Drag its edges to change its size. Right-click: SELECT INSIDE selects everything in it.
- EDIT :: Right-click a note or area to change its text and colour; DELETE removes it, not what's inside.
> selecting

@ large-chips | The editor | Minimap and find  | minimap map find search big large navigate
- Minimap :: A small map of the chip, in a corner, when it doesn't fit on the screen. Click it to go there. {ToggleMinimap} hides it.
! FindInChip :: Finds parts, pins, wires and notes in the open chip by name, and moves to them.
! ResetCamera :: Shows the whole chip.
> moving-around

@ right-click | The editor | Right-click menus | right click context menu options entries
Right-click anything to see what you can do with it. What's there depends on what it is. While you're only looking inside a chip, the entries that would change it aren't there.

# A CHIP
- VIEW :: Look inside it while it runs, as part of the board.
- OPEN :: A page of its own, starting from what it's doing now: VIEW to try it, EDIT to change it.
- OPEN IN TAB :: The saved chip, in a tab of its own.
- PINOUT :: What each of its pins does.
- TRUTH TABLE :: What comes out for every combination of inputs.
- EXPLAIN :: What each output does, as a formula, and in words for well-known chips.
- LABEL :: A name: on a chip, shown on it; on a wire, shared by everything joined to it.
- ROTATE, MIRROR :: Turn it a quarter, or mirror it.
- REPLACE CHIP :: Put another chip in its place. Wires stay on pins with the same names.
- UNPACK :: Replace it with the parts inside it.
- FOLD PINS :: Pins that belong together, like D0 to D7, become one wide pin. UNFOLD PINS separates them again.
- DELETE :: Delete it.

# A PIN OR A WIRE
- RECORD :: Draw its signal over time, in the recorder at the bottom.
- STOP WHEN :: Pause as soon as it becomes 1, 0 or a number you choose.
- PROBE :: Clip on a small label that always shows its value.
- TRACE :: Light up everything its signal reaches.
- TRACE BACK :: Light up everything it comes from.
- NOT USED :: Mark a pin of a chip as empty on purpose. USED takes the mark off.
- EDIT :: A wire: move its corners. A ROM: fill in its rows. A PULSE: how long it stays on. A note or area: its text and colour.
- TIDY :: A better path for the wire, with few corners and crossings.
- Colours :: On a pin, the colour of its wires. On an LED or LED BAR, the colour it lights up in.

# AN INPUT OR OUTPUT
- LABEL & NUMBER :: Its name, and its pin number on the finished chip.
- DESCRIPTION :: What the pin does, for its tooltip, the library and the datasheet.
- DIRECTION & BITS :: Input, output or two-way, with 1 to 32 bits.
- LABEL BIT :: A name for the one bit you right-clicked, on a wide pin.
- FLIP :: Face the other way.
- PUSH BUTTON :: A 1-bit input that's on only while you hold it. SWITCH makes it a switch again.
- TALL, SMALL :: A light for each bit, one above the other, or one small box with the value.

# EVERYTHING ELSE
- COPY :: Copy what's selected.
- TIDY WIRES :: Better paths for the wires of what's selected.
- MAKE CHIP :: Turn what's selected into a chip of its own.
- NOTE, AREA :: A note, or a coloured box with a title, where you right-clicked.
- PASTE :: What you copied, where you right-clicked.
- SELECT INSIDE :: Select everything in the area.
- BINARY, HEX, DECIMAL :: How a probe shows its value.
- SPEED :: A clock's own speed.
- SIZE :: How many rows and bits a RAM has.
- BITS :: How many bits a splitter, merger or BUS has.
- REBIND :: Which key a KEY listens to.
- PROGRAM :: The program window, for a chip with a ROM inside.
- SHOW CONTENTS :: What's in a ROM, while you're only looking.
- UN-STAR :: Take it off this bar of the parts panel.
- RENAME, MOVE UP, MOVE DOWN, REMOVE :: For a row of the recorder (and REMOVE for a STOP WHEN).
> wire-menu, pin-names, testing-tools

@ pins | Parts | Inputs and outputs | pin input output in out direction bits io
There's one part for all of them: PIN, in the In/Out folder. Connect it to something, and it becomes an input or output with the same number of bits.
- Direction & bits :: Right-click it: input, output or I/O, with 1 to 32 bits.
- Click :: An input's light switches it on and off. A wide input has a light for each bit.
- FLIP :: Faces the other way. It also decides which side of the finished chip it starts on.
- PUSH BUTTON :: Right-click a 1-bit input: it's on only while you hold it. SWITCH makes it a switch again.
- TALL, SMALL :: Right-click a wide input or output: a light for each bit, one above the other, or one small box with its value. Up to 16 bits start out tall.
- Colour :: Right-click it and pick a colour: its wires take it.
- Order :: The chip's pins are in the order of the pins on the board, from the top.
# WATCH OUT
If you change the number of bits later, wires that no longer fit are removed. The menu says how many first.
> io-pins, wide-pins, pin-names

@ io-pins | Parts | Two-way pins (I/O) | io two way bidirectional data bus inout
An I/O pin sends and receives through the same pin, like the data pins of real processors and memory.
- To send :: Connect a 3-STATE BUFFER to it. While its ENABLE is on, the chip sends; while off, it lets go of the wire.
- To receive :: A wire from the pin to whatever reads it. It carries what's on the wire, whoever sent it.
- Testing it :: Click its light to send 1, then 0, then stop. The arrow starts or stops sending.
# WATCH OUT
Only one chip may send at a time. If nobody sends, the wire is black (read as 0); if two send different values, the result is random.
> buffer, guide-bus

@ wide-pins | Parts | Wide pins and buses  | wide bus bits split merge splitter merger fold unfold 8 bit
A pin or a wire can carry 1 to 32 bits, so eight wires can be one.
- FOLD PINS :: Right-click a chip: pins that belong together, like D7 to D0, become one wide pin.
- UNFOLD PINS :: Gets the separate pins back.
- Splitter, merger :: Take a wide wire apart, or put one together. Right-click: BITS.
- BUS :: Any number of bits. Right-click: BITS.
- Names :: A wide pin shows the names of the pins its bits go to. Right-click one bit of it: LABEL BIT names that bit yourself.
Pins belong together when they have the same name with numbers after it, without gaps: D0, D1, D2, D3.
> pins, wiring

@ pin-names | Parts | Pin names, descriptions  | label name number description rename bar subscript not used pinout
- LABEL & NUMBER :: Right-click an input or output: its name, and its pin number on the chip.
- DESCRIPTION :: A few words on what the pin does. It's shown when you point at the pin, in the library, and in the datasheet.
- In the library :: Click a pin on a chip's page to name or describe it. Enter goes to the next pin.
- Bars and small letters :: While typing: Ctrl+B for a bar (works while off), Ctrl+Equals small and low, Ctrl+Shift+Equals small and high.
- NOT USED :: Right-click a pin of a chip: puts a cross on it, so you can see later that it's empty on purpose.
- PINOUT :: Right-click a chip: what each pin does.
Projects from before 1.15.0 got descriptions for pins whose names say what they do, like CLK or D0, once. Descriptions you write are never changed.
> label-check, datasheet, chip-page

@ inputs | Parts | Buttons, keys and dials  | button key switches dial number pad always 0 1 constant input
- ALWAYS 0, ALWAYS 1 :: For inputs that never change.
- BUTTON :: On while you hold it.
- KEY :: On while you hold a key on the keyboard. Right-click: REBIND.
- SWITCHES :: Eight switches, bit 7 on the left. Click one to flip it.
- DIAL :: 0 to 255. Drag up or right, or scroll over it. Shift+scroll goes by 16.
- NUMBER PAD :: Keys 0 to 9 and C. A key adds its digit at the end; C sets it to 0.
SWITCHES, DIAL and NUMBER PAD keep what they were set to when a chip was saved, if they're inside it. REWIND doesn't change them back.
> pins, mpu

@ clock | Parts | CLOCK and PULSE | clock hz speed frequency tick pulse timing
- CLOCK :: Goes on and off by itself, at the speed in the top bar.
- SPEED :: Right-click a clock to give it its own speed, from 0.01 Hz up.
- TICK :: In the top bar: runs until the clock goes on again. Without a clock at the top's speed, it follows the fastest.
- PULSE :: When IN turns on, OUT stays on for a set number of steps. Right-click: EDIT, how many.
- DICE :: A new number from 0 to 255 each time CLK turns on.
How many steps the circuit gets between changes of the clock is in Preferences: SIMULATION.
> running, guide-clock-edge, faults

@ buffer | Parts | 3-STATE BUFFER and buses | tristate three state buffer enable bus share wire
A 3-STATE BUFFER passes its input on while ENABLE is on, and lets go of the wire while it's off. Several of them on one wire let several chips take turns using it: a bus.
The example chips have an 8-Bit 3-State Buffer: eight of them, with one OE (output enable) for all.
# WATCH OUT
Turn on only one at a time. Two that send different values make the wire random (FAULTS marks it). With all of them off, nothing drives the wire: it's black, and a chip that reads it gets unknown.
> io-pins, guide-bus, signals

@ memory | Parts | RAM and ROM | ram rom memory size address data store program contents edit paste
# RAM
One part, from 2 to 64K rows with 1 to 32 bits each. Right-click: SIZE.
- A :: The row.
- D :: What to store.
- WE :: On: store D when CLK goes on.
- Q :: Always shows what's in the row.
Like a real one, it starts with random contents. When searching, you can type a size, like ram 4kx16.
# ROM
- EDIT :: Right-click: one row per address. Enter goes to the next row.
- PASTE ALL :: Puts in a whole program you've copied, one value per line.
- Display :: HEX, binary or decimal. Rows with letters need HEX.
- PROGRAM :: On a chip with a ROM inside: the program window.
> program-window, guide-memory

@ displays | Parts | Displays and lights | led hex display 7 segment dot rgb text screen led bar buzzer show
- LED :: One light. Right-click: its colour.
- LED BAR :: Eight lights for 8 bits, bit 7 on the left.
- HEX DISPLAY :: 8 bits as two digits, 00 to FF. A dash means unknown.
- 7-SEGMENT :: One digit, with a pin for each segment.
- DOT DISPLAY, RGB DISPLAY :: A screen of 16 by 16 dots. ADDRESS picks a dot, WRITE stores it when CLOCK goes on, REFRESH shows what's written, RESET clears it.
- TEXT SCREEN :: 20 lines of 40 letters. CHAR is written where the cursor is when CLK goes on with WRITE on. CLEAR empties it.
- BUZZER :: Makes a sound: PITCH sets how high, VOLUME how loud.
> guide-display, mpu

@ nand | Parts | NAND and the gates | nand gate gates and or not xor built in multi input
NAND is the one gate that's built in: every other chip is made from it, all the way down. Make NOT, AND and OR from NAND, then everything else from those.
- Gates folder :: The example chips have every gate, with 2 to 10 inputs (the Multi-Input folders).
- Gates bar :: The seven gates with two inputs, at the bottom.
- Symbols :: Chips that work like gates are drawn as gate symbols.
> gates-bar, customize, example-chips

@ example-chips | Parts | The example chips | examples pinout chips folders colours rules naming
The example chips (Pinout Chips) follow the same rules, so you know what to expect from one you haven't used:
- Colours :: Gates red, math orange, selectors turquoise, counters purple, memory blue, displays and wiring black.
- Places :: Data in at the top left, then the pins that control it, CLK last. Outputs on the right.
- Names :: D in, Q stored. A and B are two numbers, S or Y the answer. CLK clock, WE write, EN enable, SEL choose. Bit 0 is the lowest.
- A bar :: Over a name: the pin works while off.
- Answers :: Most have their answers saved, so the library shows a green tick while they still work.
> library, self-test

@ wiring | Wires | Making wires | wire connect pin corner join several shift straight
- Connect :: Click a pin, then the other. Click in between for corners.
- Join a wire :: Start or end a wire on another wire.
- Several at once :: Shift+click the first and the last pin, then drag from one of them: the others follow in order.
- Straight :: Hold Shift for wires that only go across and up or down (Preferences: WIRES).
- Undo a corner :: {Delete} takes off the last corner while drawing.
- Escape :: Stops drawing the wire.
Wires with square corners keep them when you move a part.
> wire-menu, signals, wide-pins

@ wire-menu | Wires | Changing a wire | wire label colour color shape edit tidy delete right click
Right-click a wire:
- LABEL :: A name. Everything joined to it shows the same name when you point at it.
- EDIT :: Move its corners. Enter when done.
- Colour :: A wire takes the colour of the pin it starts at: right-click that pin to change it.
- TIDY :: A better path, with few corners and crossings. Never happens by itself.
- RECORD, PROBE, STOP WHEN, TRACE :: Testing tools.
- DELETE :: Deletes it.
> testing-tools, wire-looks

@ signals | Wires | What a wire shows | colour red black turquoise unknown floating high low x signal value
- Dark or bright red :: Off (0) or on (1).
- Black :: Nothing drives it right now.
- Turquoise :: Unknown: it could be 0 or 1, so the game doesn't guess.
# WHERE UNKNOWN COMES FROM
- An input with no wire :: Connect ALWAYS 0 or ALWAYS 1 if it should stay the same.
- A wire nobody drives :: Like a bus whose buffers are all off.
Follow the turquoise wires back to where they start, and you've found the cause. FAULTS does that for you.
Preferences: SIMULATION, Unwired inputs: COUNT AS 0 treats them as off, as older versions did.
If two outputs on one wire disagree, it's up to chance which one wins, so the wire can flicker.
> faults, prefs-simulation

@ wire-looks | Wires | How wires look | values bridges crossing info hover wire colours by job theme
- Values :: A wide wire shows the number it carries.
- Point at a wire :: Its name, value, who sends and who listens.
- Bridges :: A small hop where two wires cross without being joined. A dot means joined.
- Wire colours: BY JOB :: Data green, address blue, clock yellow, control red, with a key in the corner.
All of these can be turned off in Preferences: WIRES.
> prefs-wires, themes

@ running | Testing | Running and stepping | run pause step tick speed simulation steps same result random
- PAUSE, RUN :: In the top bar. Key: {TogglePaused}.
- STEP :: One step: each gate reacts once. Key: {Step}.
- TICK :: Runs until just before the clock goes on again. Key: {ClockTick}.
- Speed :: Drag the steps/s slider in the top bar.
Gates in a real circuit are never equally fast, so the game changes their order all the time, and memory starts random. That's how a circuit that only works by luck shows itself. Preferences: SIMULATION, Same result every run makes every run the same, which helps when looking for a fault.
> top-bar, rewind, prefs-simulation

@ testing-tools | Testing | Tools for finding faults | test debug fault tools find bug
- Right-click a wire :: RECORD, PROBE, STOP WHEN, TRACE.
- Right-click a chip :: TRUTH TABLE, EXPLAIN.
- The top bar :: FAULTS, REWIND.
- The library :: SAVE ANSWERS, TRUTH TABLE, OLDER SAVES: COMPARE, CHECK.
They all work while looking inside a chip too.
> guide-fault, recorder, faults

@ recorder | Testing | The recorder (RECORD)  | record recorder logic analyser waveform timing graph history
Right-click a wire or pin: RECORD. A panel at the bottom draws its signal over time, one row for each signal.
- Scroll :: Zooms in time. Drag to move back and forth.
- Click :: Picks a moment: every row shows its value there.
- Right-click a name :: RENAME, MOVE UP, MOVE DOWN or REMOVE.
- Top edge :: Drag it to make the panel taller.
- GO BACK TO HERE :: With REWIND on, goes back to that moment.
It keeps the last 10,000 steps.
> rewind, stop-when

@ probes | Testing | PROBE | probe value label watch hex decimal binary
Right-click a wire: PROBE clips a small label onto it that always shows its value. Right-click the probe: BINARY, HEX or DECIMAL. Drag it wherever it's easiest to read; a line shows its wire. DELETE takes it off.
> recorder

@ stop-when | Testing | STOP WHEN | stop when breakpoint pause condition
Right-click a wire: STOP WHEN pauses the simulation as soon as it becomes 1, 0, or a number you choose. The top bar says STOPPED, a message says why, and the view moves to the wire. Several can be set at once; they're listed in the recorder's header, and right-click one there: REMOVE.
> recorder, running

@ trace | Testing | TRACE and TRACE BACK | trace highlight path where from reaches
Right-click a wire or pin: TRACE lights up everything its signal reaches, and the rest fades. TRACE BACK shows everything it comes from. Escape ends it.
> faults

@ faults | Testing | FAULTS | faults errors problems warnings fighting unconnected unknown setup timing clock
FAULTS in the top bar lists what looks wrong in the open chip, and marks it:
- Fighting outputs :: Two outputs on one wire, one sending 1 and the other 0.
- Open inputs :: Inputs of parts with no wire.
- Unknown values :: And where they come from.
- Going nowhere :: Outputs and inputs not connected (grey: often on purpose).
- Too close to the clock :: An input that changed just before CLK, so the result is luck.
Click a fault to go there. Pins marked NOT USED aren't faults. PAUSE AT CLOCK WARNINGS pauses right when one happens.
> signals, guide-fault, clock

@ rewind | Testing | REWIND | rewind back undo time history step back
REWIND in the top bar remembers every step from then on. < next to it goes back one step; in the recorder, click a moment: GO BACK TO HERE.
Everything goes back: wires, RAM, displays, clocks, and your inputs. Running on from an earlier moment forgets what came after it. It keeps up to 512 MB of steps, and big circuits run about half as fast while it's on.
> recorder, running

@ truth-table | Testing | TRUTH TABLE and EXPLAIN | truth table explain formula logic boolean expression
Right-click a chip: TRUTH TABLE shows what comes out for every combination of inputs. Chips that remember things are tried from switching on. COPY puts it in the clipboard as text.
EXPLAIN shows what each output does as a formula, and in words for well-known chips like adders and selectors.
It's also on every chip's page in the library.
> self-test, chip-from-table

@ self-test | Testing | SAVE ANSWERS (self-test) | save answers self test check tick regression
On a chip's page in the library, SAVE ANSWERS remembers what the chip does now. From then on it's tested again in the background after every save and when the project opens: a green tick while it still does the same, a red ! with what's different when it doesn't.
For a chip that remembers things, RECORD each input, run it a while, then SAVE ANSWERS: the recording is played back from switching on.
> truth-table, compare, chip-page

@ compare | Testing | OLDER SAVES and COMPARE | older saves compare restore history diff changes
In the library, OLDER SAVES has the last 20 saves of a chip.
- COMPARE :: Opens the chip with what changed since then marked: added (green), removed (red outline), moved (arrow), rewired (orange), renamed pins.
- < and > :: Step through the changes. DONE ends it.
- RESTORE :: Goes back to that save.
> undo-and-recovery, self-test

@ label-check | Testing | CHECK (pin names)  | check labels names missing duplicate
CHECK in the library lists pins that are hard to tell apart: no name, still called IN or OUT, or sharing a name. Click one to name it; Enter goes to the next. GND, VCC and NC may be there more than once.
> pin-names, library

@ mpu | Programs and the MPU | The 8-bit MPUs | mpu cpu processor computer board 8 bit mpu 2 registers stack interrupt
The Computer folder has two working processors, made from the example chips, each with a board to run programs on.
- 8-Bit MPU :: Two registers, one instruction each clock, a two-way data bus. Runs on MPU Board.
- 8-Bit MPU 2 :: Four registers, a stack, a shifter and interrupts (INT). Runs on MPU Board 2.
- MPU Board 2 :: A display, an LED BAR and a TEXT SCREEN to write to; SWITCHES, a DICE, a DIAL and a NUMBER PAD to read. It writes HELLO.
- Running :: Turn RUN on, wait for one clock, then RESET on. Or use RUN and RESET in the program window.
> program-window, guide-program

@ program-window | Programs and the MPU | The program window  | program window rows words memory load assemble
Right-click a chip with a ROM inside (like the MPU) and choose PROGRAM. The window stays on the right while you work.
- RUN, STEP, RESET :: Work the board's pins of those names.
- ROWS :: Every row of the ROM in hex and in words, with a note. Lit while it runs. Click a value or note to change it.
- WORDS :: Write the program in INSTRUCTIONS or SIMPLE. The line under it says if it fits, or what's wrong where.
- LOAD :: Puts it in the ROM.
- SAVE, OPEN :: Programs are files in the project's Programs folder.
- EXAMPLES :: Programs that come with the game.
- MEMORY :: All the RAM inside the MPU and on the board.
A change to a ROM inside a part saves that part, so every board with it gets the program.
> instructions, simple, memory

@ instructions | Programs and the MPU | Writing in INSTRUCTIONS | assembly assembler instructions load store jump label comment
One instruction per line, from the MPU's instruction list.
- ; or // :: Comments. They become the notes of their rows.
- loop: :: A label: stands for the row it's on.
- TOTAL = 0x10 :: A name for a number.
- Numbers :: 42, 0x2A, 2Ah, $2A or %00101010, and sums like TOTAL + 1.
- Board names :: OUTPUT, INPUT on MPU Board; DISPLAY, LIGHTS, SCREEN, SWITCHES, DICE, DIAL, PAD on MPU Board 2.
- AT 0xF0 :: Puts the next instruction at row F0.
- ROW 2405 :: A raw row, in hex.
> simple, program-window

@ simple | Programs and the MPU | Writing in SIMPLE | simple language variables repeat if while show say forever
A small language that's turned into instructions for you.
- x = 5, x = y + 3 :: Also -, and, or, xor.
- x = input :: Reads INPUT. On MPU Board 2: switches, dial, pad or dice.
- show x :: Puts x on the board's display.
- repeat 5 times :: The lines up to end, 5 times.
- while x is less than y :: As long as it's true. Also is, is not, is more than.
- if x is y :: Then else (optional), then end.
- forever :: Over and over, up to end.
- stop :: Stops the program.
- lights x, say HELLO :: MPU Board 2: the LED BAR, and a line on the screen.
A variable has to get a value on a line above the one that uses it.
> instructions, program-window

@ library | Sharing | The library | library folders chips manage organise organize
Open it with LIBRARY at the top of the parts panel, or {Library}.
- FOLDERS :: Every chip, in folders. Drag to move a chip or folder, also into another folder.
- STARRED :: The bars of the parts panel. Drag to change the order.
- CHECK :: Pins that are hard to tell apart.
- A chip :: Click it for its page.
- NEW FOLDER :: Folders can have folders inside.
- ADD SHARED CHIP :: Adds a chip someone shared.
- CHIP FROM TABLE :: Makes a chip from a table you fill in.
- EXIT LIBRARY :: Back to the board. So does Escape.
> chip-page, folders-bars, share

@ chip-page | Sharing | A chip's library page  | chip page library pinout pins description buttons use export
- Pinout and pins :: Each pin's number, name, in or out, and what it does. Click a pin to rename or describe it.
- Description :: EDIT changes it. Its first sentence heads the datasheet.
- USE :: Places it.
- OPEN IN TAB :: Opens it in a tab of its own.
- STAR :: Puts it on the bar that's shown.
- TRUTH TABLE :: What comes out for every input.
- OLDER SAVES :: The last 20 saves, with COMPARE and RESTORE.
- SAVE ANSWERS :: So it's tested after every save.
- EXPORT :: SHARE, DATASHEET, SHOPPING LIST, VERILOG.
- NEW VERSION :: A copy to change and try.
- DELETE :: Takes it out of the library.
Buttons that can't be used are grey: built-in parts have no TRUTH TABLE or DELETE, and while you're only looking (VIEW) nothing is placed or deleted.
> datasheet, versions-of-chip, self-test

@ folders-bars | Sharing | Folders, stars and bars | folders star starred bar bars organise new bar
- STAR :: Puts a chip or folder on the bar that's shown in the parts panel.
- NEW BAR :: In the library, under STARRED. For example one bar for gates, one for memory. RENAME BAR and DELETE BAR change the one that's picked.
- UN-STAR :: Right-click a chip or folder in a bar of the parts panel to take it off.
- Order :: Drag things under STARRED.
! NextBar :: Goes to the next bar.
- Folders :: Drag a chip or folder up, down, or into another folder. Pick a folder for NEW SUBFOLDER, RENAME, STAR and DELETE (its chips move up a level).
> library, parts-panel

@ share | Sharing | SHARE, ADD SHARED CHIP  | share export import file dlschip send friend add shared
# SHARE
Library: pick a chip, EXPORT, SHARE. One .dlschip file with the chip and every chip of yours inside it, in the Shared Chips folder, ready to send.
# ADDING ONE
- Drop it :: Drop the file on the game window.
- ADD SHARED CHIP :: At the bottom of the library: the files in Shared Chips. Pick one, then ADD. SHOW FOLDER opens the folder, BACK goes back.
Your own chips are never changed. If you have a different chip with the same name, the new one is added as NAME (shared). The chips go in a folder called SHARED.
> datasheet, library

@ datasheet | Sharing | DATASHEET | datasheet print pdf pinout document export html
Library: pick a chip, EXPORT, DATASHEET. A page like a real chip's datasheet opens in your browser, ready to print (A4) or save as a PDF.
- Top :: The name and what it does: the first sentence of the chip's description.
- Features :: Pins, buses, memory, clock, how many NAND gates, answers, versions.
- Pinout :: Every pin numbered and named. Brackets mark the pins of one number.
- Pins :: What each pin does, from its description.
- How it works :: A truth table, or a timing diagram for chips that remember things.
- Inside, used in :: Its parts, and the chips that use it.
Give your pins descriptions and your chip one, and its datasheet explains itself.
> pin-names, chip-page, share

@ versions-of-chip | Sharing | NEW VERSION, SWITCH ALL  | version v2 new version switch all upgrade
- NEW VERSION :: Library: makes NAME v2, a copy to change and test. Everything that used NAME still does.
- SWITCH ALL :: On the new version: every chip that uses an older one switches to it, wires and all.
Pins are matched by name. A chip that uses a pin the new version doesn't have isn't switched, and the note says why. What switched chips were before is in their OLDER SAVES.
> replace, compare

@ chip-from-table | Extras | CHIP FROM TABLE | chip from table truth table build logic minimise karnaugh
At the bottom of the library. Name the chip, choose 1 to 6 inputs and 1 to 8 outputs, and name the pins. Click the output cells: 0, 1 or X (don't care). ALL sets a whole column.
BUILD makes it from your own NOT, AND and OR chips with as few gates as it can, puts it in the FROM TABLES folder, and saves the table as its answers.
> truth-table, self-test

@ shopping-list | Extras | SHOPPING LIST | shopping list real chips 74hc breadboard build parts buy
Library: EXPORT, SHOPPING LIST. A page for building the chip for real, with 74HC chips on 5 V: what to buy, breadboard layouts, every wire hole to hole, and ROM contents for an EEPROM programmer.
Parts with no simple real version (DIAL, NUMBER PAD, DICE, TEXT SCREEN, dot displays) are listed as left out.
> verilog

@ verilog | Extras | VERILOG | verilog fpga hdl export iverilog test bench
Library: EXPORT, VERILOG. The chip as Verilog, one module per chip, and a test bench that runs it for 1000 clock cycles. In the project's Verilog folder. Every CLOCK becomes one input, clk.
> shopping-list

@ themes | Extras | Themes and wire colours | theme dark light blueprint green custom colours colors look
Preferences: LOOK, Theme: Dark, Light, Blueprint, Green Screen, or Custom (your own background, grid and wire colours: EDIT CUSTOM THEME).
Preferences: WIRES, Wire colours: BY JOB colours wires by what they carry.
> prefs-look, wire-looks

@ preferences | Preferences | Preferences | preferences settings options prefs configure
{Preferences}, MENU: PREFS, or PREFERENCES in the main menu. The pages are on the left; rest the mouse on a setting to see what it does. CONFIRM keeps the changes, CANCEL (or Escape) puts them back.
- Every project :: LOOK, WIRES, EDITING, MOVING AROUND.
- This project :: SIMULATION, because it changes what the chips do.
- The game :: WINDOW, UPDATES, KEYBOARD.
> prefs-look, prefs-simulation

@ prefs-look | Preferences | Preferences: LOOK | look theme grid minimap labels names gate symbols speed bar
%prefs Look
> themes, customize

@ prefs-wires | Preferences | Preferences: WIRES | wires values info crossings colours straight
%prefs Wires
> wire-looks

@ prefs-editing | Preferences | Preferences: EDITING | editing snap grid zoom into chips gates bar
%prefs Editing
> gates-bar, looking-inside

@ prefs-moving | Preferences | Preferences: MOVING AROUND | moving scrolling zoom speed smooth invert sensitivity touchpad
%prefs Moving
> moving-around

@ prefs-simulation | Preferences | Preferences: SIMULATION | simulation paused unwired same result steps per tick
%prefs Simulation
- Steps per half clock tick :: How many steps the circuit gets before the CLOCK changes. Too few, and a slow circuit can't keep up.
> running, signals

@ prefs-window | Preferences | Preferences: WINDOW | window resolution fullscreen vsync start
%prefs Window
> saves

@ prefs-updates | Preferences | Preferences: UPDATES | updates check versions install
%prefs Updates
- VERSIONS :: Every version from 1.7.0 on, to change to, also an older one.
> game-versions

@ prefs-keyboard | Preferences | Preferences: KEYBOARD | keyboard keys change keys rebind shortcuts
%prefs Keyboard
- CHANGE KEYS :: Every command. Click its key, then press the new one. DONE goes back.
> keys

@ prefs-help | Preferences | Preferences: HELP | help hints tooltips question mark buttons guides tips turn off
%prefs Help
- OPEN THE HELP :: This help, at the start.
> welcome, tips

@ guide-clock-edge | Guides | Clocks and edges | guide flip flop latch edge rising clock timing memory remember sequential
Everything that remembers something should change on the clock, at the same moment, so that the rest of the circuit always reads values that have settled. This guide builds that from NAND up.

# THE TWO KINDS
- D LATCH :: D, EN and Q. While EN is on, Q follows D. When EN goes off, Q keeps the last D.
- D FLIP-FLOP :: D, CLK and Q. Q takes D only at the moment CLK turns on, and keeps it for the whole tick.
A flip-flop is what you want almost everywhere: the output changes once per tick, never halfway.

# BUILDING THEM
- 1. A latch :: Two NOR gates (or NANDs), each one's output into the other's input. It holds one bit. Two ANDs in front let D in only while EN is on.
- 2. A flip-flop :: Two latches one after the other. The first is open while CLK is off, the second (with a NOT on its EN) while CLK is on. So D gets through only as CLK turns on.
- The examples :: D Latch and D Flip-Flop are built exactly like this. Right-click one: VIEW to look inside.

# GOOD HABITS
- One clock :: Every flip-flop gets the same CLK wire. A gate on the clock delays it, so part of the circuit ticks late. To skip a tick, use WE (see A register), not a gate on CLK.
- Settle first :: Inputs must stop changing before CLK turns on. FAULTS says Too close to the clock when one changed just before.
- Time to settle :: A long chain of gates needs steps to settle. If it can't keep up, slow the CLOCK or raise Steps per half clock tick (Preferences: SIMULATION).

# TRYING IT
RECORD CLK, D and Q, then press TICK a few times: Q should change only right after CLK turns on. REWIND lets you go back and look again.
> clock, guide-register, faults, recorder

@ guide-register | Guides | A register | guide register store byte write enable we load memory 8 bit
A register keeps a number until you tell it to take a new one. Processors use them for everything they're working on.

# WHAT IT DOES
- Pins :: D in, Q out, WE (write enable) and CLK.
- Rule :: When CLK turns on and WE is on, Q becomes D. Otherwise Q stays as it is.

# BUILDING IT
- 1. One bit :: A D FLIP-FLOP, with a selector in front of D: WE on picks the new D, WE off picks the flip-flop's own Q, so it keeps it. That's the example 1-Bit Register.
- 2. Eight bits :: Eight of them side by side, sharing WE and CLK. Name the inputs D0 to D7 and the outputs Q0 to Q7, bit 0 lowest.
- 3. Neater :: Right-click it on a board: FOLD PINS turns D0 to D7 into one 8-bit pin, and Q0 to Q7 too.
- The examples :: 1-Bit Register, 4-Bit Register and 8-Bit Register.

# WATCH OUT
- Starting value :: Flip-flops start out unknown, or random. Write a value before reading one, or add a CLR input that sets it to 0.
- Don't gate CLK :: Making WE with an AND on the clock works by luck. The selector is the reliable way.

# TESTING IT
Set D with SWITCHES or a DIAL, RECORD D, WE and Q, and TICK a few times with WE on and off. When it works, SAVE ANSWERS: it's tested again after every save.
> guide-clock-edge, guide-counter, self-test, wide-pins

@ guide-counter | Guides | A counter | guide counter count up program counter increment load clear binary
A counter adds 1 on every tick. It's what steps a processor through its program, and what divides a clock.

# THE SIMPLE WAY
- 1. A register :: Start with a register (see A register), with WE always on.
- 2. Add 1 :: Its Q goes into an adder whose other input is 1, and the adder's sum goes back to D. Every tick, Q becomes Q + 1.
- 3. Control :: Put a selector in front of D to choose between Q + 1 (count), the D inputs (LD, load a value) and 0 (CLR, clear). EN on counts; off, it holds.
- 4. Carry out :: An output that's on when every bit is 1 (RCO, ripple carry out) lets two counters make a bigger one.

# THE EXAMPLES
- 4-Bit Counter :: Built from JK flip-flops, with the pins of a real counter chip: LD and CLR (with a bar: they work while off), ENP, ENT and RCO.
- 8-Bit Counter :: Two 4-Bit Counters, the second counting when the first's RCO is on.
- 11-Bit Program Counter :: The one inside the MPU.

# WATCH OUT
- Overflow :: After the highest number it goes back to 0. That's normal.
- Load and count :: Decide which wins if LD and EN are on together, and write it in the pin descriptions.

# TESTING IT
Connect a HEX DISPLAY to Q and run it. RECORD Q to see it count, and STOP WHEN Q is a number to stop right there.
> guide-register, stop-when, displays

@ guide-bus | Guides | A shared bus | guide bus tristate three state buffer shared data bus io enable output
A bus is one set of wires that several chips take turns to use, so they don't each need wires to all the others. Processors move data between registers, memory and the ALU this way.

# HOW IT WORKS
- Senders :: Each chip that sends puts its outputs through a 3-STATE BUFFER (8-Bit 3-State Buffer for 8 bits). Only while its OE (or ENABLE) is on does it drive the bus.
- Readers :: Any chip can read the bus: a wire from it to an input.
- One at a time :: The control logic turns on exactly one sender per tick, and the WE of whichever chip should take the value.

# BUILDING IT
- 1. The bus :: A BUS part, or one wide wire, with the right number of bits.
- 2. Senders :: A buffer from each register's Q to the bus.
- 3. Readers :: The bus into each register's D.
- 4. Control :: A decoder (the example 3-to-8 Decoder) turns a number into one OE at a time, so two can never be on together.
- Across a chip :: For a bus that goes in and out of a chip, use an I/O pin (Two-way pins).

# WATCH OUT
- Two senders :: Two buffers on at once with different values make the bus random. FAULTS shows it as fighting outputs.
- No sender :: With every buffer off, the bus is driven by nothing: black wires, and turquoise (unknown) in what reads it. Read it only in a tick when something sends.
> buffer, io-pins, faults, signals

@ guide-alu | Guides | An ALU | guide alu arithmetic logic unit adder subtract flags zero carry overflow
The ALU does the arithmetic and logic of a processor: it takes two numbers, A and B, and gives one answer, S, plus flags about it.

# STEP BY STEP
- 1. Add :: A 1-bit adder (two XORs, two ANDs and an OR) adds two bits and a carry. Eight in a row, each one's carry out into the next one's carry in, add two 8-bit numbers.
- 2. Subtract :: A minus B is A plus (not B) plus 1. Put an XOR on each B bit with SUB, and connect SUB to the first carry in.
- 3. Logic :: AND, OR and XOR of A and B, bit by bit.
- 4. Choose :: OP pins pick which answer comes out, with selectors.
- 5. Flags :: ZERO (every bit of S is 0: a NOR of them), NEG (bit 7 of S), COUT (the last carry) and OVF (the sign went wrong).
- The examples :: 1-Bit ALU does one bit of all of this; 8-Bit ALU is eight of them plus the flags. Right-click: EXPLAIN says what each output does.

# BUILD IT ONE BIT AT A TIME
Make a 1-bit ALU first and test it with its TRUTH TABLE: it's small enough to read whole. Then put eight together.

# TESTING IT
Two DIALs for A and B, and a HEX DISPLAY on S. Try 0, 1, 127, 128 and 255, with SUB on and off. SAVE ANSWERS on both, so they're tested again after every change.
> truth-table, self-test, inputs

@ guide-memory | Guides | Memory and addresses | guide memory ram rom address map decoder bank chip select
Memory is a list of rows, each with a number: the address. A processor sends the address, then reads the row or writes it.

# USING RAM
- Pins :: A (address), D (data in), WE (write), CLK and Q (data out). Right-click: SIZE for how many rows and bits.
- Write :: Address on A, value on D, WE on: it's stored when CLK turns on.
- Read :: Address on A: Q shows that row right away.
- Start :: RAM starts out random, like a real one. Clear what you need before you read it.

# AN ADDRESS MAP
When there's more than one thing to read or write (RAM, a display, switches), give each a range of addresses.
- 1. Decide :: For example 00 to 1F is RAM, F0 the display, F1 the switches.
- 2. Decode :: Gates that check the top bits of the address turn on the right one: its WE for writing, its buffer onto the data bus for reading.
- 3. Write it down :: Put the map in the chip's description, so its datasheet shows it.
The MPU boards work like this: see the table in The 8-bit MPUs on GitHub, and MEMORY in the program window.

# ROM
A ROM is memory that keeps its contents in the save. Right-click: EDIT to fill it, or PASTE ALL from a list.
> memory, guide-bus, guide-program

@ guide-display | Guides | Driving a display | guide display 7 segment hex led show number decoder
A number inside a circuit is easiest to check when you can see it.

# THE QUICK WAY
- HEX DISPLAY :: 8 bits in, two digits out (00 to FF). Nothing to build.
- LED BAR :: Every bit as a light.
- Probes :: PROBE on a wire shows its value right there, in hex, binary or decimal.

# BUILDING A DRIVER
- 1. One digit :: A 7-SEGMENT has a pin for each segment, A to G. A decoder turns 4 bits into those seven: for each segment, the numbers that light it.
- 2. Make it from a table :: CHIP FROM TABLE, with 4 inputs and 7 outputs: fill in which segments each number lights, and BUILD makes the gates.
- 3. Two digits :: Split 8 bits into two groups of 4 (a splitter), each into its own decoder and 7-SEGMENT.
- The examples :: Hex to 7-Segment and 2-Digit Hex Display are built like this.

# BIGGER SCREENS
DOT DISPLAY and RGB DISPLAY (16 by 16) and TEXT SCREEN (20 lines of 40 letters) are written to one dot or letter at a time, on the clock: see Displays and lights.
> displays, chip-from-table, probes

@ guide-program | Guides | A program in ROM | guide program rom mpu assembly instructions run board
A processor reads its program from a ROM, one row at a time. This is how to write one and run it on the example MPU.

# RUNNING ONE
- 1. Open the board :: Place MPU Board 2 (or MPU Board), or OPEN IN TAB from the library.
- 2. Program window :: Right-click the MPU: PROGRAM.
- 3. An example :: EXAMPLES, pick one, then LOAD.
- 4. Run :: RUN, then RESET once. Speed it up with the steps/s slider.

# WRITING YOUR OWN
- SIMPLE :: Lines like x = 5, show x, repeat 3 times. Easiest to start with.
- INSTRUCTIONS :: One instruction per line, for full control. Labels like loop: and names for addresses.
- Check it :: The line under WORDS says whether it fits, or what's wrong and where. LOAD puts it in the ROM.
- Watch it :: ROWS lights the row that's running. STEP goes one instruction at a time; MEMORY shows the RAM.

# YOUR OWN PROCESSOR
Put a ROM inside your chip: PROGRAM works on it too, with rows in hex. Write the meaning of each bit in the chip's description.
> program-window, simple, instructions, mpu

@ guide-fault | Guides | Finding a fault | guide debug fault bug wrong not working broken troubleshoot
When a chip doesn't do what it should, find where its signals first go wrong. Work from the outputs back.

# FIRST LOOK
- FAULTS :: Lists fighting outputs, open inputs, unknown values and clock warnings, and marks them. Start here.
- Colours :: Turquoise means unknown: follow it back to where it starts. Black means nothing drives it.
- Point at wires :: Shows each value, and who sends and listens.

# NARROW IT DOWN
- 1. Make it repeat :: Preferences: SIMULATION, Same result every run, so the fault happens every time.
- 2. Stop at the moment :: STOP WHEN on a wire that should never be some value.
- 3. Look back :: REWIND, and the recorder: click a moment to see every recorded value then. GO BACK TO HERE.
- 4. Follow it :: TRACE BACK from the wrong output lights up everything it depends on.
- 5. Look inside :: VIEW a chip on the way to see what it's doing right now.
- 6. Test parts alone :: TRUTH TABLE of each chip it uses. A chip with saved answers shows a red ! when it's broken.

# AFTER A CHANGE
COMPARE in OLDER SAVES shows what changed since it last worked.
> faults, testing-tools, rewind, trace, compare

@ guide-plan | Guides | Planning a bigger chip | guide plan project big design organise organize hierarchy processor mpu
A big chip, like a processor, is many small ones. Plan it that way and it stays easy to test and change.

# BEFORE YOU BUILD
- What it does :: Write it in one sentence. That becomes the first line of its description and its datasheet.
- Its pins :: List the inputs and outputs, with names and what each one does.
- Its parts :: Which smaller chips it needs: registers, an ALU, a counter, a bus, memory. Each gets the same treatment.

# BUILD FROM THE BOTTOM
- 1. Small first :: Make and test the smallest chips. SAVE ANSWERS on each.
- 2. Then combine :: Use them in the next level. MAKE CHIP turns a tested group into a part.
- 3. Keep it tidy :: AREAs with titles, wire LABELs, TIDY WIRES, FOLD PINS.
- 4. One clock :: Every part that remembers takes the same CLK.

# KEEP TRACK
- Folders :: A folder for each part of the design, and a bar for what you use most.
- Versions :: NEW VERSION before a big change, then SWITCH ALL when it works.
- Datasheets :: EXPORT, DATASHEET for each chip: it shows the pins, what's inside and where it's used.
- Real chips :: SHOPPING LIST shows what it would take to build for real.

The 8-Bit MPU in the examples is built this way: OPEN it and look around.
> first-chip, guide-bus, guide-memory, versions-of-chip, datasheet

@ about | About | About DLS Workbench | about version credits sebastian lague unofficial github
- Version :: DLS Workbench {Version}, a mod of Digital Logic Sim 2.1.6.
- Digital Logic Sim :: Made by Sebastian Lague.
- DLS Workbench :: An unofficial mod: chips like real ones, with pinouts, and tools to test them. Please don't report its bugs to Sebastian.
- Before 1.7.0 :: It was called the Pinout mod.
- Download, news :: github.com/orionvoigt-create/DLS-Workbench
> game-versions, saves

@ game-versions | About | Updates and VERSIONS | update versions install older newer download
- UPDATE :: When there's a new version, the main menu offers it. Your chips stay as they are.
- VERSIONS :: In the main menu: every version from 1.7.0 on. An older one asks first and backs up your projects.
From 1.12.0 on, a chip keeps what an older version doesn't know about, so going back and forth loses nothing.
> prefs-updates

@ saves | About | Your saves | saves folder files projects backup location
Your projects are separate from the original game's. Ctrl+Alt+Shift+O opens the folder they're in. Backups, Shared Chips, and each project's Datasheets, Programs, Verilog and Shopping Lists folders are next to them.
> undo-and-recovery
";
	}
}
