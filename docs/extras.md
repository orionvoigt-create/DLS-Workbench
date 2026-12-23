# Extras

Since version 1.11.0 you can scroll down into a chip and through the chips inside it, make a chip by filling in a table, and take a chip out of the game: as a shopping list of real 74HC chips with a plan for wiring them on breadboards, or as Verilog for an FPGA. Everything here is also on the EXTRAS page of the help (F1).

## Zoom into chips
Turn it on in **Preferences > EDITING**: **Zoom into chips: On**. It's off until you turn it on, so that zooming in on a big chip to wire its pins doesn't open it by surprise.

With it on, keep scrolling in on one of your chips. When it fills most of the screen, you're looking inside it where it is (as with VIEW, not OPEN): its inside takes the place of its body, still running, and you can keep scrolling in on a chip inside that. MPU Board 2 opens into the 8-Bit MPU 2, which opens into the 8-Bit ALU, then the 1-Bit ALU, the 1-Bit Adder, and the XOR, down to its NAND gates. Built-in parts like NAND are the end.

![Scrolling into MPU Board 2: the 8-Bit MPU 2, then its 8-Bit ALU, then a 1-Bit ALU](images/zoom-into-chips.png)

Scroll out and you go back out the same way, one chip at a time. The bar at the top shows where you are (Looking inside: 8-Bit MPU 2 › 8-Bit ALU), and **Back** works as it always has.

A few things to know:
- Everything keeps running while you're inside: the board goes on writing HELLO while you look at an adder.
- Inside, you only look: to switch a chip's inputs or change it, right-click it and choose **Open**.
- Nothing opens while you're dragging a part or drawing a wire.
- You can zoom out further than before (four times as far), because the inside of a big chip can be 30 times the size of its body.

## Chip from table
**CHIP FROM TABLE** at the bottom of the library opens a table. Give the chip a name, choose how many inputs (1 to 6) and outputs (1 to 8) it has with − and +, and name the pins. Then click the output cells to say what should come out for each row: each click goes **0 → 1 → X**, where X means "I don't care". **ALL** under an output sets the whole column.

![The table for a 3-input majority chip: Y is 1 when two or more inputs are on](images/chip-from-table.png)

**BUILD** makes the chip from **your own** NOT, AND and OR chips (the game finds them by what they do, not by their names), with as few gates as it can: it uses the X rows to make things simpler, and a part shared by two outputs is built once. If your project doesn't have one of these gates, it uses NAND gates for that one.

The new chip goes in the library folder **FROM TABLES** and opens, laid out from inputs to outputs. A note says what it's made of, like "Made Majority with 3 AND and 1 3-Input OR". The table is saved as the chip's answers (see [Testing](testing.md)), so the game checks it after every save, and the description says what it does, for example `Y = B·C + A·C + A·B`. Majority, in the FROM TABLES folder of the example chips, was made this way.

![Majority, as BUILD made it from the project's own AND and OR chips](images/chip-from-table-built.png)

Before anything is saved, the made chip is run through all the rows and compared with your table. If they ever differ, nothing is saved and the note says so.

## Shopping list
**SHOPPING LIST** (in the library: EXPORT, on one of your chips) writes a page and opens it in your browser. It's in the `Shopping Lists` folder of the project. It's for building the chip for real, with 74HC chips on 5 V:

1. **What to buy**: each real chip, what it's for and how many, then switches, LEDs, resistors, a 0.1 µF capacitor for every chip, breadboards, jumper wires and a power supply.
2. **Left out**: parts that have no simple real version (the DIAL, NUMBER PAD, DICE, TEXT SCREEN and the dot and colour displays), and why.
3. **Breadboards**: a drawing of each 830-hole breadboard with its chips (U1, U2...) and pin 1 marked.
4. **Wiring**: for each chip, its power and the pins it doesn't use, then every wire, like `U1 pin 3 (board 1, d4) to U1 pin 4 (board 1, d5)`, with the row and column of the hole at both ends. Switches, buttons, LEDs and displays go at the edge of the boards.
5. **ROM contents**, if the chip has a ROM: in hex, ready for an EEPROM programmer.

![The shopping list of Majority](images/shopping-list.png)

To find the real chips, the game goes down into your chip until each part works as something it knows:

| In the game | Real part |
|---|---|
| NOT | 1/6 of a 74HC04 |
| AND with 2, 3 or 4 inputs | 74HC08, 74HC11, 74HC21 |
| NAND with 2, 3, 4 or 8 inputs | 74HC00, 74HC10, 74HC20, 74HC30 |
| OR with 2 or 3 inputs | 74HC32, 74HC4075 |
| NOR with 2, 3 or 4 inputs | 74HC02, 74HC27, 74HC4002 |
| XOR, XNOR | 74HC86, 74HC7266 |
| A chip that works as a D flip-flop | half a 74HC74 |
| A chip that works as a D latch | a quarter of a 74HC75 |
| 3-STATE BUFFER | a quarter of a 74HC126 for each bit |
| RAM | a 62256 for each 8 bits |
| ROM 256×16 | two AT28C64 EEPROMs |
| CLOCK | an NE555, with the resistors and capacitor for its speed |
| Input pins, BUTTON, KEY, SWITCHES | a switch or push button and a 10 kΩ resistor for each bit |
| Output pins, LED, LED BAR, 7-SEGMENT | LEDs or a 7-segment display, with a 330 Ω resistor for each |
| HEX DISPLAY | a 7-segment display with a 74HC4511 (it shows 0 to 9 only) |
| BUZZER | a 5 V buzzer |

Like the gates, flip-flops and latches are found by what they do. Anything else (a register, a counter, an ALU) is listed as the gates and flip-flops it's made of, not as a 74HC574 or 74HC161, so the list can always be built, even if it isn't always the smallest. Splits, merges, buses and ALWAYS 0 or 1 need no part: they're wires, +5 V or ground. Gates wider than a real chip are made from smaller ones.

## Verilog
**VERILOG** (in the library: EXPORT, under SHOPPING LIST) writes the chip as Verilog, the language FPGA tools and chip simulators read. Explorer opens with the file selected. There are two files in the `Verilog` folder of the project:

- `<chip>.v`: one module for each of your chips, the chips inside first, and the whole chip last.
- `<chip>_tb.v`: a test bench that runs the chip for 1000 clock cycles at the game's clock speed with all its inputs off, and writes a wave file you can look at in a viewer like GTKWave.

With [Icarus Verilog](https://steveicarus.github.io/iverilog/), for example:

```
iverilog -o sim "MPU Board 2.v" "MPU Board 2_tb.v"
vvp sim
```

How your chip is written:
- Pins become ports: `input`, `output`, or `inout` for two-way pins, and `[7:0]` for wide pins. Names are made safe for Verilog: `RESET` with a bar becomes `RESET_n`, `8-Bit ALU` becomes the module `chip_8_bit_alu`.
- Chips that work as gates are written as what they do. So are chips that work as **D flip-flops** and **D latches**, as `always` blocks, so FPGA tools make real flip-flops of them. Memory you've built from gates in some other way stays as those gates, with a note, because some FPGA tools warn about loops.
- The game's own parts get small modules, only when they're used: `dls_nand`, `dls_tristate`, a RAM of the right size, a ROM with its contents, `dls_pulse` and `dls_dice` (with its own random numbers, not the game's).
- Every **CLOCK** becomes one input, `clk`, of the whole chip, passed down to the chips that need it.
- In the chip you export, SWITCHES, the DIAL, the NUMBER PAD, BUTTON and KEY become inputs, and LEDs, the LED BAR, the TEXT SCREEN and the other displays become outputs, named after their labels. Inside other chips, they keep the value they were saved with, and displays are left out.
- An input with no wire is `x` (unknown), as in the game, or 0 if the project counts unwired inputs as 0 (in **Preferences > SIMULATION**).

Here is Majority, from the table above (the AND and 3-Input OR modules come before it in the file):

```verilog
// Majority
module chip_majority (
	input A,
	input B,
	input C,
	output Y
);
	wire n1, n2, n3;
	chip_and and_1 (.A(A), .B(B), .Y(n1));
	chip_and and_2 (.A(A), .B(C), .Y(n2));
	chip_and and_3 (.A(B), .B(C), .Y(n3));
	chip_3_input_or _3_input_or (.A(n3), .B(n2), .C(n1), .Y(Y));
endmodule
```

The files are checked by a small Verilog simulator in the mod's tests: MPU Board 2 as Verilog writes HELLO on its text screen outputs, as it does in the game.
