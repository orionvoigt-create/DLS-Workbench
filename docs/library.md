# The library and how chips look

## Folders

![The library, with folders for each kind of chip](images/library-folders.png)

Open the library with **LIBRARY** at the top of the parts panel, or **Ctrl+L**. **Drag** a chip or a folder to move it: up, down, or into another folder. A line shows where it will go. Folders can have more folders inside them.

## The parts panel

![The parts panel, with the Gates tab and a folder open](images/panel.png)

Since version 1.7.0, everything that used to be on the bar at the bottom is in a panel on the left:

- **LIBRARY** at the top opens the library. (Since 1.13.0, **MENU** is at the top left of the screen, at the left of the tabs, and stays there when the panel is hidden.)
- **Search:** type part of a name to list every chip that has it. **Enter** places the first one. The magnifying glass at its right starts the search too.
- **Tabs:** one for each bar of starred chips, and **All** for the whole library. **B** goes to the next bar.
- **Folders** open and close right there, with the folders inside them indented. A name too long for the panel ends in …, and shows in full when you point at it.
- **Click** a chip to place it, or **drag** it to where you want it. Point at a chip to see its pinout next to the panel.
- **Right-click** a chip for OPEN IN TAB, PINOUT and STAR.
- Chips that can't be used right now are greyed out. Point at one to see why, for example because it contains the chip that you're editing.
- Drag the **edge** of the panel to make it wider. **«** hides it, and **»** brings it back.

The seven simple gates are also in the **gates bar** at the bottom of the board. [More about it](editing.md#the-gates-bar)

![Searching for chips in the parts panel](images/search.png)

### More than one bar

Everything with a **star** is on the bar that's shown. If that gets too long, make more bars, such as one for gates and one for memory:

1. In the library, go to **STARRED** and choose **NEW BAR**.
2. Go back to **FOLDERS**, and star what you want on it.

Under **STARRED**, you can drag things to change their order.

## A chip's page

![The page of the 4-Bit Counter in the library: its pinout, pins with descriptions, its description with EDIT, three rows of buttons, and a ? for the help](images/library-chip-page.png)

Pick a chip in the library to see its page:

- **The pinout**, as big as fits, and next to it **the pins**: number, name, in or out, and what each one does. **Click a pin** (in the list or on the pinout) to rename it or describe it, in the two rows under the pinout: its name with the bar, subscript and superscript buttons, and **DOES**, its description. Enter goes on to the next pin.
- **The description** of the chip, all of it. **EDIT** changes it; **Enter** keeps it. Its first sentence heads the chip's datasheet.
- **The self-test line**: whether its saved answers still match.
- **USE** places it, **OPEN IN TAB** opens it in a tab of its own, **STAR** puts it on the bar that's shown.
- **TRUTH TABLE**, **OLDER SAVES** (with COMPARE and RESTORE) and **SAVE ANSWERS** check what it does. [More about testing](testing.md)
- **EXPORT** lists what can be made from it: [SHARE](sharing.md#share), [DATASHEET](sharing.md#datasheet), [SHOPPING LIST](extras.md#shopping-list) and [VERILOG](extras.md#verilog), each with what it makes. **NEW VERSION** makes a copy to change ([versions](sharing.md#versions-of-a-chip)), and **DELETE** takes it out.

Buttons that can't be used are greyed out: built-in parts have no TRUTH TABLE, SAVE ANSWERS or DELETE, and while you're only looking at a chip (VIEW), USE, SAVE ANSWERS, NEW VERSION and DELETE wait until you're back.

## Gates as logic symbols

![Gates drawn as logic symbols, inside an adder](images/symbols.png)

A chip can look like the symbol for AND, NAND, OR, NOR, XOR, XNOR, NOT or a buffer instead of a box. When you save it, choose **CUSTOMIZE**, and then **Shape**. The outputs go at the tip, and the size follows from the number of pins. There's no text on a symbol, but you can still see the names of its pins by moving the mouse over them.

The built-in NAND is always drawn this way.

**The game spots gates by itself:** when you save a new chip that does the same as one of these gates (with one output, up to 10 inputs, and nothing that it remembers), it's drawn as that symbol, and a note says so. **CUSTOMIZE > Shape** changes it back, and a chip that you've set to a box yourself stays a box. To switch this off, choose **Gate symbols: By Hand** in the preferences.

![A chip made of a NAND and a NOT, drawn as an AND by itself](images/auto-symbol.png)

### Gates with many inputs

The example chips have AND, NAND, OR, NOR, XOR and XNOR with 3 to 10 inputs, each in its **Multi-Input** folder. They're built from the gates with two inputs: AND, OR and XOR as a tree, and NAND, NOR and XNOR as one of those with a NOT behind it. The **Gates** bar has the six folders.

![All six gates with ten inputs](images/gates10.png)

## Label checker

![The label checker, with a list of pins](images/checker.png)

**CHECK** in the library lists the pins that are hard to tell apart: they have no name, are still called IN or OUT, or share a name with another pin. Click on one to name it, and **Enter** goes on to the next one. GND, VCC and NC can be there more than once, as on real chips.

## The example chips

All of them follow the same rules, so that you know what to expect from a chip that you haven't used before:

- **Colours:** gates are red, math is orange, selectors and distributors are turquoise, counters are purple, memory is blue, and displays and wiring are black.
- **Places:** data goes in at the top left, then come the pins that control it, and CLK is last. Outputs are on the right.
- **Names:** D is data that goes in and Q is what's stored. A and B are two numbers, and S or Y is the answer. CLK is the clock, WE switches writing on, EN switches the chip on, and SEL chooses between two things. The bit with the number 0 is the lowest one.
- **A bar over a name** means that the pin does its job when it's off.
- **Self-test:** the ones that don't remember anything come with their answers saved, so the library shows a green tick next to them as long as they still work the same. [More about it](testing.md#self-test)

| Folder | What's in it |
|---|---|
| In/Out | Pins, buttons, keys, clock, buzzer, and inputs that never change |
| Gates | All gates with 2 to 4 inputs, and an AND with 5 |
| Math | Adders, ALUs, and a shifter |
| Selectors and Decoders | Selectors pass on A or B. Distributors send D to A or to B. The decoder turns a number from 0 to 7 into one of eight outputs. |
| Counters | 4 and 8 bits, 1 to 7, and the program counter of the MPU |
| Memory | Latches, flip-flops, registers, RAM, ROM, and a stack |
| Wiring | Splitters, buses, and buffers for sharing a wire |
| Displays | LEDs, digits and dots |
| Computer | The [8-Bit MPU](8-bit-mpu.md) and the bigger [8-Bit MPU 2](8-bit-mpu.md#8-bit-mpu-2), each with a board to run programs on |
| From tables | Majority: Y is on when two or more of A, B and C are. It was made with [CHIP FROM TABLE](extras.md#chip-from-table). |

### 8-Bit Shifter

Moves the bits of D over by 0 to 7 places in one go. Moving them one place to the left doubles a number, and one place to the right halves it.

| Pin | What it does |
|---|---|
| D7 to D0 | The number |
| S2 to S0 | How many places |
| LEFT | On: to the left. Off: to the right. |
| FILL | What goes into the empty places. Usually 0. |
| Y7 to Y0 | The answer |
| C<sub>OUT</sub> | The last bit that fell out |

For example, 22 moved by 2 is 88 with LEFT on, and 5 with LEFT off.

### What the chips used to be called

Version 1.6.0 changed the names of some example chips. The numbers of inputs and outputs are the same as before.

| Before | Now |
|---|---|
| 2X 4-Bit Shift, 2X 8-Bit Shift | 4-Bit Selector, 8-Bit Selector |
| 1-Bit, 4-Bit and 8-Bit, 2 Output Shift | 1-Bit, 4-Bit and 8-Bit Distributor |
| 4-bit and 8-bit binary counter | 4-Bit Counter, 8-Bit Counter |
| ADDER, ALU | 1-Bit Adder, 4-Bit ALU |
| JK-FF, D LATCH, D FLIP-FLOP | JK Flip-Flop, D Latch, D Flip-Flop |
| 8-bit MPU | 8-Bit MPU |
