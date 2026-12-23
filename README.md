# DLS Workbench

An unofficial mod of [Sebastian Lague's Digital Logic Sim](https://github.com/SebLague/Digital-Logic-Sim) for building bigger circuits: saved chips work like real ICs, with every pin on any side and its own label, the library shows a datasheet-style pinout for each chip, and there are tools for finding your way around and testing what you've built.

Until version 1.6.0 it was called **Digital Logic Sim: Pinout**.

![A 4-bit counter built from labelled chips](docs/images/counter.png)

## Download

Get the latest version from the [Releases page](../../releases/latest):

- **DLS-Workbench-Windows.zip**: the game. Extract it and run `DLS-Workbench.exe`.
- **Pinout-Chips.zip**: a project with [ready-made chips](docs/library.md#the-example-chips) (gates, adders, ALUs, a shifter, flip-flops, registers, counters, selectors, and two small [8-bit processors](docs/8-bit-mpu.md) with boards to run them on).

Windows may warn that the game is from an unknown publisher, because it isn't signed. Choose **More info**, then **Run anyway**.

From version 1.2.0, the main menu tells you when there's a new version and can install it for you. The check only asks GitHub for the latest version number, and can be switched off in **Preferences > UPDATES**. **VERSIONS** in the main menu installs any version from 1.7.0 on, also an older one, after backing up your projects. [How it works](docs/versions.md) (The release also has `Digital-Logic-Sim-Pinout-Windows.zip`, which is the same game with the old file names, so that version 1.6.0 can update itself.)

**Your saves are separate from the original game's.** The first time you run this version, it copies your projects from the Pinout mod if you had it, and otherwise from the original game. The old folders are only read, never changed. Chips you make in one version afterwards don't show up in the other.

**To use the example chips:** extract `Pinout-Chips.zip`, then put the `Pinout Chips` folder in this one (start the game once first, so that it exists):

```
%USERPROFILE%\AppData\LocalLow\SebastianLague\DLS-Workbench\Projects
```

## What's different from the original

### Pins and labels
- **Pins on any side.** In the Customize screen, drag a pin to any edge of the chip. The others move out of the way, and the chip grows if it needs to.
- **One adjustable PIN** for inputs and outputs, with 1 to 32 bits. It takes the right direction and width from whatever you connect it to.
- **Wide pins**: fold D₇ to D₀ into a single pin, so that eight wires become one. [How it works](docs/wide-pins.md)
- **Two-way pins** can both send and receive, so several chips can share one data bus. [How to use them](docs/io-pins.md)
- **Labels printed on the chip**, all the time, with no hovering. Pin numbers are optional, and run counterclockwise from the top left like on a real IC.
- **Bars, subscripts and superscripts**: a bar over a label for active-low signals (Ctrl+B), D₁ (Ctrl+Shift+Minus) and X² (Ctrl+Shift+Plus).
- **Numbers and labels while editing.** Every input and output pin shows both, and a right-click changes them.
- **Gates as logic symbols**: draw a chip as an AND, OR, XOR or NOT instead of a box. A chip that does the same as a gate is drawn as one by itself.
- **Built-in chips can be labelled too**, including NAND. These labels are stored with the project.
- **A name for every bit**: inputs and outputs with several bits show the names of the pins they're connected to, and you can name bits yourself. [More about this](docs/names-and-wires.md)

### Library
- **Parts panel on the left**, instead of the bar at the bottom: LIBRARY, a search box, a tab for each bar of starred chips and one for the whole library, folders that open in place, and the pinout of the chip under the mouse. Drag a chip out of it or click it.
- **A gates bar** at the bottom of the board with NAND, AND, OR, XOR, NOR, XNOR and NOT, from your own chips, ready to place.
- **Folders inside folders.**
- **A datasheet for every chip**, laid out like a real IC's: features, a pinout with buses, what every pin does, a truth table or a timing diagram, what's inside and where it's used. Ready to print. Every pin can have a description.
- **SAVE IN**: choose the folder for a chip when you save it.
- **Drag chips and folders** to where you want them.
- **Several bars** of starred chips, such as one for gates and one for memory. Press B to change bars.
- **Gates with 3 to 10 inputs**: AND, NAND, OR, NOR, XOR and XNOR, among the example chips.
- **Label checker**: lists all pins that have no name, or share one.

[How the library works, and what the example chips do](docs/library.md)

![The library, showing the pinout of a 4-bit counter](docs/images/library.png)

### Building circuits
- **Several open chips, with a tab for each.** The tab bar is always there, with MENU at its left and **+** for a new chip. The game starts where you left off.
- **Move around by dragging with the right mouse button.** On a touchpad, two fingers move the view and a pinch zooms, and zooming glides smoothly. The view follows when you drag something to the edge.
- **Touchscreens work**: one finger moves the view or a part, a tap clicks, press and hold for the right-click menu, two fingers pinch to zoom.
- **Open a chip from the board on its own page**, starting from what it's doing, to try it out (VIEW) or change it (EDIT). Before a save that changes the chips it's used in, a notice says what and where. **VIEW** still looks inside a running chip as part of the board.
- **Copy and paste between chips, turn and mirror parts, line them up, and tidy their wires.**
- **Connect eight pins with one drag**, or with one thick wire. Wires, splitters and buses can have any number of bits up to 32.
- **Make a chip out of the parts you've selected**, unpack a chip into its parts, or change it while looking inside.
- **Notes, coloured areas, a minimap, and a search** for large chips.
- **Your own keyboard shortcuts.** [How all of this works](docs/editing.md)
- **Wires tell you what they carry**: labels, values, and a list of everything a wire is connected to. [More about this](docs/names-and-wires.md)
- **Push buttons, ALWAYS 1 and ALWAYS 0**, and a cross for pins that you leave empty on purpose.
- **Speed bar**: run, pause, change the speed, or run one tick of the clock at a time.
- **Connect anything to anything**: input to input, output to output, and wire to wire.
- **Replace chip**: right-click a chip to swap it for another one with the same number of inputs and outputs. The wires stay connected.
- **Scroll to change the spacing** between several chips while you're placing them.

![Choosing a chip to replace a 3-input AND with](docs/images/replace-chip.png)

### Simulation
- **Runs as one fast program** instead of chip by chip, so that a whole processor runs at full speed.
- **Unknown signals**: inputs without a wire show up in their own colour, instead of quietly counting as 0.
- **RAM** from 2 to 64K rows, and a **hex display** with two digits.
- **A speed for each clock**, and a switch for getting the same result every run. [How circuits run](docs/simulation.md)

### Testing and finding faults
- **Signal recorder, probes and STOP WHEN**: watch signals over time, read a wire's value, and pause when something happens.
- **TRACE**: light up everything a signal reaches, or everything it comes from.
- **Truth table and EXPLAIN**: what a chip does, as a table, a formula and in words.
- **FAULTS**: outputs that fight, open inputs, unknown values, and inputs that change too close to the clock.
- **REWIND**: go back step by step, memory and all.
- **Self-test and COMPARE**: chips are tested again after every save, and you can see what changed since an older save. [How all of this works](docs/testing.md)

![FAULTS on a small chip](docs/images/testing-faults.png)

### Programs
- **Write programs in words**: right-click a chip with a ROM inside, like the MPU on its board, and choose PROGRAM. Write instructions such as `LOAD R1, 5`, or lines like `repeat 10 times`, and LOAD puts them in the ROM. Mistakes are explained, line by line.
- **Watch it run**: the row that's running is lit, there's a note for every row, the registers and all the memory are shown, and RUN, STEP and RESET are buttons.
- **Programs as files**, and twelve examples to start from. [How to write programs](docs/programs.md)
- **New parts**: SWITCHES, a DIAL and a NUMBER PAD to set a number, an LED BAR, a DICE that gives random numbers, and a TEXT SCREEN. [The new parts](docs/parts.md)
- **8-Bit MPU 2**: a bigger processor among the example chips, with four registers, a stack, a shifter and interrupts, on a board with all the new parts. [How it works](docs/8-bit-mpu.md#8-bit-mpu-2)

![Writing a program for MPU Board 2](docs/images/programs-window.png)

### Sharing and looks
- **Share a chip as one file**, with every chip inside it. Drop the file on the game to add it: your own chips are never changed. [How sharing works](docs/sharing.md)
- **Datasheets**: a page to print for any chip, with its pinout, pins, truth table and what's inside.
- **Chip versions**: try out `NAME v2` while your other chips keep the first one, then SWITCH ALL.
- **Themes**: Light, Blueprint, Green Screen or your own colours, and **wire colours by job** (data, address, clock, control). [Themes and wire colours](docs/looks.md)

![MPU Board 2 in the Blueprint theme](docs/images/theme-blueprint.png)

### Extras
- **Zoom into chips**: keep scrolling in on a chip and it opens where it is, still running, down to the NAND gates (turn it on in Preferences > EDITING).
- **Chip from table**: fill in what should come out, and the chip is built from your own gates.
- **Shopping list**: the real 74HC chips for a chip, where they go on breadboards and every wire.
- **Verilog**: the chip as Verilog for an FPGA, with a test bench. [All about the extras](docs/extras.md)

![Scrolling into MPU Board 2](docs/images/zoom-into-chips.png)

### Help
- **Help in the game** (**F1**): a topic for every feature, in groups, with a search, and your own keys in the text. [How the help works](docs/help.md)
- **Ten guides** on how to go about building things: clocks and edges, a register, a counter, a shared bus, an ALU, memory, a display, a program in ROM, finding a fault, and planning a bigger chip.
- **Hints**: rest the mouse on a button for a moment to see what it does.
- **? buttons** at the top right of menus open the help at the topic for that menu, and a **tip** in the main menu.
- **On GitHub**, the same text: [Features A to Z](docs/features.md) and [Guides](docs/guides.md).

![The help in the game](docs/images/help.png)

### Preferences
- **Pages**: LOOK, WIRES, EDITING, MOVING AROUND, SIMULATION, WINDOW, UPDATES, KEYBOARD and HELP, each setting explained under the mouse. Open them from the main menu too.
- **The same in every project**, except SIMULATION, which belongs to each project because it changes what its chips do.
- **Speeds** for zooming, scrolling, drag-zooming and following the edge, and **Invert scrolling**. [Every setting](docs/preferences.md)

### Safety net
- **Older saves**: the last 20 saves of every chip are kept.
- **Newer saves in older versions**: from 1.12.0 on, a chip keeps what an older version doesn't know about, and going back to an older version backs up your projects first.
- **Recovery** of unsaved work if the game closes unexpectedly.
- **Undo for everything**, including names, colours and the contents of a ROM.

### Fixes
- Undoing a deleted wire or bus brings back the wires that were attached to it.
- Fixed a rare crash in the simulation while a project is loading.
- Wire labels no longer jump from one end of a wire to the other while you move things.

See the [change list](CHANGELOG.md) for details. The commits go through the changes one by one, starting from the unmodified original.

## Building it yourself

1. Install Unity **6000.0.46f1**.
2. Open this folder as a project in Unity Hub.
3. Choose **File > Build Profiles**, and build the scene `Assets/Build/DLS.unity` for Windows.

## Credits

Digital Logic Sim was created by [Sebastian Lague](https://github.com/SebLague) as part of his series [Exploring How Computers Work](https://www.youtube.com/playlist?list=PLFt_AvWsXl0dPhqVsKt1Ni_46ARyiCGSq). The original is [on GitHub](https://github.com/SebLague/Digital-Logic-Sim) and [on itch.io](https://sebastian.itch.io/digital-logic-sim). This is an unofficial modification, and isn't made or supported by him.

The changes in this version were written with Claude Code.

Released under the [MIT License](LICENSE), like the original. Some included parts have their own licenses, which are next to them in the source: Newtonsoft.Json and some of the fonts.
