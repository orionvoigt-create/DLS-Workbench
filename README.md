# Digital Logic Sim: Pinout

A modified version of [Sebastian Lague's Digital Logic Sim](https://github.com/SebLague/Digital-Logic-Sim) in which saved chips work like real ICs: every pin can go on any side of the chip and has its own label, and the library shows a datasheet-style pinout for each chip.

![A 4-bit counter built from labelled chips](docs/images/counter.png)

## Download

Get the latest version from the [Releases page](../../releases/latest):

- **Digital-Logic-Sim-Pinout-Windows.zip**: the game. Extract it and run `Digital-Logic-Sim-Pinout.exe`.
- **Pinout-Chips.zip**: a project with [ready-made chips](docs/library.md#the-example-chips) (gates, adders, ALUs, a shifter, flip-flops, registers, counters, selectors, and a small [8-bit processor](docs/8-bit-mpu.md)).

Windows may warn that the game is from an unknown publisher, because it isn't signed. Choose **More info**, then **Run anyway**.

From version 1.2.0, the main menu tells you when there's a new version and can install it for you. The check only asks GitHub for the latest version number, and can be switched off in Settings.

**Your saves are separate from the original game's.** The first time you run this version, it copies your projects over from the original game. The originals are only read, never changed. Chips you make in one version afterwards don't show up in the other.

**To use the example chips:** extract `Pinout-Chips.zip`, then put the `Pinout Chips` folder in this one (start the game once first, so that it exists):

```
%USERPROFILE%\AppData\LocalLow\SebastianLague\Digital-Logic-Sim-Pinout\Projects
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
- **Gates as logic symbols**: draw a chip as an AND, OR, XOR or NOT instead of a box.
- **Built-in chips can be labelled too**, including NAND. These labels are stored with the project.
- **A name for every bit**: inputs and outputs with several bits show the names of the pins they're connected to, and you can name bits yourself. [More about this](docs/names-and-wires.md)

### Library
- **Folders inside folders.**
- **A datasheet page for every chip**, with its pinout, a numbered pin list, a description and notes for each pin.
- **SAVE IN**: choose the folder for a chip when you save it.
- **Drag chips and folders** to where you want them.
- **Several bars at the bottom** with your starred chips, such as one for gates and one for memory. Press B to change bars.
- **Starred folders stay open**, so you can place several chips in a row.
- **Label checker**: lists all pins that have no name, or share one.

[How the library works, and what the example chips do](docs/library.md)

![The library, showing the pinout of a 4-bit counter](docs/images/library.png)

### Building circuits
- **Several open chips, with a tab for each.** The game starts where you left off.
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

### Safety net
- **Older saves**: the last 20 saves of every chip are kept.
- **Recovery** of unsaved work if the game closes unexpectedly.
- **Undo for everything**, including names, colours and the contents of a ROM.

### Fixes
- Undoing a deleted wire or bus brings back the wires that were attached to it.
- Fixed a rare crash in the simulation while a project is loading.

See the [change list](CHANGELOG.md) for details. The commits go through the changes one by one, starting from the unmodified original.

## Building it yourself

1. Install Unity **6000.0.46f1**.
2. Open this folder as a project in Unity Hub.
3. Choose **File > Build Profiles**, and build the scene `Assets/Build/DLS.unity` for Windows.

## Credits

Digital Logic Sim was created by [Sebastian Lague](https://github.com/SebLague) as part of his series [Exploring How Computers Work](https://www.youtube.com/playlist?list=PLFt_AvWsXl0dPhqVsKt1Ni_46ARyiCGSq). The original is [on GitHub](https://github.com/SebLague/Digital-Logic-Sim) and [on itch.io](https://sebastian.itch.io/digital-logic-sim). This is an unofficial modification, and isn't made or supported by him.

The changes in this version were written with Claude Code.

Released under the [MIT License](LICENSE), like the original. Some included parts have their own licenses, which are next to them in the source: Newtonsoft.Json and some of the fonts.
