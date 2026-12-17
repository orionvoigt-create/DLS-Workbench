# The library and how chips look

## Folders

![The library, with folders for each kind of chip](images/library-folders.png)

Open the library with **MENU > LIBRARY** or **Ctrl+L**. **Drag** a chip or a folder to move it: up, down, or into another folder. A line shows where it will go. Folders can have more folders inside them.

## Several bars at the bottom

![The four bars of the example chips](images/bars.png)

Everything with a **star** is on the bar at the bottom. If that gets too long, make more bars, such as one for gates and one for memory:

1. In the library, go to **STARRED** and choose **NEW BAR**.
2. Go back to **FOLDERS**, and star what you want on it.

Press **B** for the next bar, or click the name of the bar to choose one. Under **STARRED**, you can drag things to change their order.

## Gates as logic symbols

![Gates drawn as logic symbols, inside an adder](images/symbols.png)

A chip can look like the symbol for AND, NAND, OR, NOR, XOR, XNOR, NOT or a buffer instead of a box. When you save it, choose **CUSTOMIZE**, and then **Shape**. The outputs go at the tip, and the size follows from the number of pins. There's no text on a symbol, but you can still see the names of its pins by moving the mouse over them.

The built-in NAND is always drawn this way.

## Label checker

![The label checker, with a list of pins](images/checker.png)

**CHECK** in the library lists the pins that are hard to tell apart: they have no name, are still called IN or OUT, or share a name with another pin. Click on one to name it, and **Enter** goes on to the next one. GND, VCC and NC can be there more than once, as on real chips.

## The example chips

All of them follow the same rules, so that you know what to expect from a chip that you haven't used before:

- **Colours:** gates are red, math is orange, selectors and distributors are turquoise, counters are purple, memory is blue, and displays and wiring are black.
- **Places:** data goes in at the top left, then come the pins that control it, and CLK is last. Outputs are on the right.
- **Names:** D is data that goes in and Q is what's stored. A and B are two numbers, and S or Y is the answer. CLK is the clock, WE switches writing on, EN switches the chip on, and SEL chooses between two things. The bit with the number 0 is the lowest one.
- **A bar over a name** means that the pin does its job when it's off.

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
| Computer | The [8-Bit MPU](8-bit-mpu.md) and its board |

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
