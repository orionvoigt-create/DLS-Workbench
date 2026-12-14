# Change list

Everything that's different from the original [Digital Logic Sim](https://github.com/SebLague/Digital-Logic-Sim) 2.1.6, newest first.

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
