# Guides

How to go about building kinds of circuits, step by step, with the parts of DLS Workbench 1.16.0. They're also in the help in the game (**F1**), under Guides. What each part and tool does is in [Features A to Z](features.md).

- [Clocks and edges](#guide-clock-edge)
- [A register](#guide-register)
- [A counter](#guide-counter)
- [A shared bus](#guide-bus)
- [An ALU](#guide-alu)
- [Memory and addresses](#guide-memory)
- [Driving a display](#guide-display)
- [A program in ROM](#guide-program)
- [Finding a fault](#guide-fault)
- [Planning a bigger chip](#guide-plan)

<a id="guide-clock-edge"></a>

## Clocks and edges

Everything that remembers something should change on the clock, at the same moment, so that the rest of the circuit always reads values that have settled. This guide builds that from NAND up.

### THE TWO KINDS

- **D LATCH**: D, EN and Q. While EN is on, Q follows D. When EN goes off, Q keeps the last D.
- **D FLIP-FLOP**: D, CLK and Q. Q takes D only at the moment CLK turns on, and keeps it for the whole tick.

A flip-flop is what you want almost everywhere: the output changes once per tick, never halfway.

### BUILDING THEM

- **1. A latch**: Two NOR gates (or NANDs), each one's output into the other's input. It holds one bit. Two ANDs in front let D in only while EN is on.
- **2. A flip-flop**: Two latches one after the other. The first is open while CLK is off, the second (with a NOT on its EN) while CLK is on. So D gets through only as CLK turns on.
- **The examples**: D Latch and D Flip-Flop are built exactly like this. Right-click one: VIEW to look inside.

### GOOD HABITS

- **One clock**: Every flip-flop gets the same CLK wire. A gate on the clock delays it, so part of the circuit ticks late. To skip a tick, use WE (see A register), not a gate on CLK.
- **Settle first**: Inputs must stop changing before CLK turns on. FAULTS says Too close to the clock when one changed just before.
- **Time to settle**: A long chain of gates needs steps to settle. If it can't keep up, slow the CLOCK or raise Steps per half clock tick (Preferences: SIMULATION).

### TRYING IT

RECORD CLK, D and Q, then press TICK a few times: Q should change only right after CLK turns on. REWIND lets you go back and look again.

See also: [CLOCK and PULSE](features.md#clock), [A register](#guide-register), [FAULTS](features.md#faults), [The recorder (RECORD)](features.md#recorder)

<a id="guide-register"></a>

## A register

A register keeps a number until you tell it to take a new one. Processors use them for everything they're working on.

### WHAT IT DOES

- **Pins**: D in, Q out, WE (write enable) and CLK.
- **Rule**: When CLK turns on and WE is on, Q becomes D. Otherwise Q stays as it is.

### BUILDING IT

- **1. One bit**: A D FLIP-FLOP, with a selector in front of D: WE on picks the new D, WE off picks the flip-flop's own Q, so it keeps it. That's the example 1-Bit Register.
- **2. Eight bits**: Eight of them side by side, sharing WE and CLK. Name the inputs D0 to D7 and the outputs Q0 to Q7, bit 0 lowest.
- **3. Neater**: Right-click it on a board: FOLD PINS turns D0 to D7 into one 8-bit pin, and Q0 to Q7 too.
- **The examples**: 1-Bit Register, 4-Bit Register and 8-Bit Register.

### WATCH OUT

- **Starting value**: Flip-flops start out unknown, or random. Write a value before reading one, or add a CLR input that sets it to 0.
- **Don't gate CLK**: Making WE with an AND on the clock works by luck. The selector is the reliable way.

### TESTING IT

Set D with SWITCHES or a DIAL, RECORD D, WE and Q, and TICK a few times with WE on and off. When it works, SAVE ANSWERS: it's tested again after every save.

See also: [Clocks and edges](#guide-clock-edge), [A counter](#guide-counter), [SAVE ANSWERS (self-test)](features.md#self-test), [Wide pins and buses](features.md#wide-pins)

<a id="guide-counter"></a>

## A counter

A counter adds 1 on every tick. It's what steps a processor through its program, and what divides a clock.

### THE SIMPLE WAY

- **1. A register**: Start with a register (see A register), with WE always on.
- **2. Add 1**: Its Q goes into an adder whose other input is 1, and the adder's sum goes back to D. Every tick, Q becomes Q + 1.
- **3. Control**: Put a selector in front of D to choose between Q + 1 (count), the D inputs (LD, load a value) and 0 (CLR, clear). EN on counts; off, it holds.
- **4. Carry out**: An output that's on when every bit is 1 (RCO, ripple carry out) lets two counters make a bigger one.

### THE EXAMPLES

- **4-Bit Counter**: Built from JK flip-flops, with the pins of a real counter chip: LD and CLR (with a bar: they work while off), ENP, ENT and RCO.
- **8-Bit Counter**: Two 4-Bit Counters, the second counting when the first's RCO is on.
- **11-Bit Program Counter**: The one inside the MPU.

### WATCH OUT

- **Overflow**: After the highest number it goes back to 0. That's normal.
- **Load and count**: Decide which wins if LD and EN are on together, and write it in the pin descriptions.

### TESTING IT

Connect a HEX DISPLAY to Q and run it. RECORD Q to see it count, and STOP WHEN Q is a number to stop right there.

See also: [A register](#guide-register), [STOP WHEN](features.md#stop-when), [Displays and lights](features.md#displays)

<a id="guide-bus"></a>

## A shared bus

A bus is one set of wires that several chips take turns to use, so they don't each need wires to all the others. Processors move data between registers, memory and the ALU this way.

### HOW IT WORKS

- **Senders**: Each chip that sends puts its outputs through a 3-STATE BUFFER (8-Bit 3-State Buffer for 8 bits). Only while its OE (or ENABLE) is on does it drive the bus.
- **Readers**: Any chip can read the bus: a wire from it to an input.
- **One at a time**: The control logic turns on exactly one sender per tick, and the WE of whichever chip should take the value.

### BUILDING IT

- **1. The bus**: A BUS part, or one wide wire, with the right number of bits.
- **2. Senders**: A buffer from each register's Q to the bus.
- **3. Readers**: The bus into each register's D.
- **4. Control**: A decoder (the example 3-to-8 Decoder) turns a number into one OE at a time, so two can never be on together.
- **Across a chip**: For a bus that goes in and out of a chip, use an I/O pin (Two-way pins).

### WATCH OUT

- **Two senders**: Two buffers on at once with different values make the bus random. FAULTS shows it as fighting outputs.
- **No sender**: With every buffer off, the bus is driven by nothing: black wires, and turquoise (unknown) in what reads it. Read it only in a tick when something sends.

See also: [3-STATE BUFFER and buses](features.md#buffer), [Two-way pins (I/O)](features.md#io-pins), [FAULTS](features.md#faults), [What a wire shows](features.md#signals)

<a id="guide-alu"></a>

## An ALU

The ALU does the arithmetic and logic of a processor: it takes two numbers, A and B, and gives one answer, S, plus flags about it.

### STEP BY STEP

- **1. Add**: A 1-bit adder (two XORs, two ANDs and an OR) adds two bits and a carry. Eight in a row, each one's carry out into the next one's carry in, add two 8-bit numbers.
- **2. Subtract**: A minus B is A plus (not B) plus 1. Put an XOR on each B bit with SUB, and connect SUB to the first carry in.
- **3. Logic**: AND, OR and XOR of A and B, bit by bit.
- **4. Choose**: OP pins pick which answer comes out, with selectors.
- **5. Flags**: ZERO (every bit of S is 0: a NOR of them), NEG (bit 7 of S), COUT (the last carry) and OVF (the sign went wrong).
- **The examples**: 1-Bit ALU does one bit of all of this; 8-Bit ALU is eight of them plus the flags. Right-click: EXPLAIN says what each output does.

### BUILD IT ONE BIT AT A TIME

Make a 1-bit ALU first and test it with its TRUTH TABLE: it's small enough to read whole. Then put eight together.

### TESTING IT

Two DIALs for A and B, and a HEX DISPLAY on S. Try 0, 1, 127, 128 and 255, with SUB on and off. SAVE ANSWERS on both, so they're tested again after every change.

See also: [TRUTH TABLE and EXPLAIN](features.md#truth-table), [SAVE ANSWERS (self-test)](features.md#self-test), [Buttons, keys and dials](features.md#inputs)

<a id="guide-memory"></a>

## Memory and addresses

Memory is a list of rows, each with a number: the address. A processor sends the address, then reads the row or writes it.

### USING RAM

- **Pins**: A (address), D (data in), WE (write), CLK and Q (data out). Right-click: SIZE for how many rows and bits.
- **Write**: Address on A, value on D, WE on: it's stored when CLK turns on.
- **Read**: Address on A: Q shows that row right away.
- **Start**: RAM starts out random, like a real one. Clear what you need before you read it.

### AN ADDRESS MAP

When there's more than one thing to read or write (RAM, a display, switches), give each a range of addresses.

- **1. Decide**: For example 00 to 1F is RAM, F0 the display, F1 the switches.
- **2. Decode**: Gates that check the top bits of the address turn on the right one: its WE for writing, its buffer onto the data bus for reading.
- **3. Write it down**: Put the map in the chip's description, so its datasheet shows it.

The MPU boards work like this: see the table in The 8-bit MPUs on GitHub, and MEMORY in the program window.

### ROM

A ROM is memory that keeps its contents in the save. Right-click: EDIT to fill it, or PASTE ALL from a list.

See also: [RAM and ROM](features.md#memory), [A shared bus](#guide-bus), [A program in ROM](#guide-program)

<a id="guide-display"></a>

## Driving a display

A number inside a circuit is easiest to check when you can see it.

### THE QUICK WAY

- **HEX DISPLAY**: 8 bits in, two digits out (00 to FF). Nothing to build.
- **LED BAR**: Every bit as a light.
- **Probes**: PROBE on a wire shows its value right there, in hex, binary or decimal.

### BUILDING A DRIVER

- **1. One digit**: A 7-SEGMENT has a pin for each segment, A to G. A decoder turns 4 bits into those seven: for each segment, the numbers that light it.
- **2. Make it from a table**: CHIP FROM TABLE, with 4 inputs and 7 outputs: fill in which segments each number lights, and BUILD makes the gates.
- **3. Two digits**: Split 8 bits into two groups of 4 (a splitter), each into its own decoder and 7-SEGMENT.
- **The examples**: Hex to 7-Segment and 2-Digit Hex Display are built like this.

### BIGGER SCREENS

DOT DISPLAY and RGB DISPLAY (16 by 16) and TEXT SCREEN (20 lines of 40 letters) are written to one dot or letter at a time, on the clock: see Displays and lights.

See also: [Displays and lights](features.md#displays), [CHIP FROM TABLE](features.md#chip-from-table), [PROBE](features.md#probes)

<a id="guide-program"></a>

## A program in ROM

A processor reads its program from a ROM, one row at a time. This is how to write one and run it on the example MPU.

### RUNNING ONE

- **1. Open the board**: Place MPU Board 2 (or MPU Board), or OPEN IN TAB from the library.
- **2. Program window**: Right-click the MPU: PROGRAM.
- **3. An example**: EXAMPLES, pick one, then LOAD.
- **4. Run**: RUN, then RESET once. Speed it up with the steps/s slider.

### WRITING YOUR OWN

- **SIMPLE**: Lines like x = 5, show x, repeat 3 times. Easiest to start with.
- **INSTRUCTIONS**: One instruction per line, for full control. Labels like loop: and names for addresses.
- **Check it**: The line under WORDS says whether it fits, or what's wrong and where. LOAD puts it in the ROM.
- **Watch it**: ROWS lights the row that's running. STEP goes one instruction at a time; MEMORY shows the RAM.

### YOUR OWN PROCESSOR

Put a ROM inside your chip: PROGRAM works on it too, with rows in hex. Write the meaning of each bit in the chip's description.

See also: [The program window](features.md#program-window), [Writing in SIMPLE](features.md#simple), [Writing in INSTRUCTIONS](features.md#instructions), [The 8-bit MPUs](features.md#mpu)

<a id="guide-fault"></a>

## Finding a fault

When a chip doesn't do what it should, find where its signals first go wrong. Work from the outputs back.

### FIRST LOOK

- **FAULTS**: Lists fighting outputs, open inputs, unknown values and clock warnings, and marks them. Start here.
- **Colours**: Turquoise means unknown: follow it back to where it starts. Black means nothing drives it.
- **Point at wires**: Shows each value, and who sends and listens.

### NARROW IT DOWN

- **1. Make it repeat**: Preferences: SIMULATION, Same result every run, so the fault happens every time.
- **2. Stop at the moment**: STOP WHEN on a wire that should never be some value.
- **3. Look back**: REWIND, and the recorder: click a moment to see every recorded value then. GO BACK TO HERE.
- **4. Follow it**: TRACE BACK from the wrong output lights up everything it depends on.
- **5. Look inside**: VIEW a chip on the way to see what it's doing right now.
- **6. Test parts alone**: TRUTH TABLE of each chip it uses. A chip with saved answers shows a red ! when it's broken.

### AFTER A CHANGE

COMPARE in OLDER SAVES shows what changed since it last worked.

See also: [FAULTS](features.md#faults), [Tools for finding faults](features.md#testing-tools), [REWIND](features.md#rewind), [TRACE and TRACE BACK](features.md#trace), [OLDER SAVES and COMPARE](features.md#compare)

<a id="guide-plan"></a>

## Planning a bigger chip

A big chip, like a processor, is many small ones. Plan it that way and it stays easy to test and change.

### BEFORE YOU BUILD

- **What it does**: Write it in one sentence. That becomes the first line of its description and its datasheet.
- **Its pins**: List the inputs and outputs, with names and what each one does.
- **Its parts**: Which smaller chips it needs: registers, an ALU, a counter, a bus, memory. Each gets the same treatment.

### BUILD FROM THE BOTTOM

- **1. Small first**: Make and test the smallest chips. SAVE ANSWERS on each.
- **2. Then combine**: Use them in the next level. MAKE CHIP turns a tested group into a part.
- **3. Keep it tidy**: AREAs with titles, wire LABELs, TIDY WIRES, FOLD PINS.
- **4. One clock**: Every part that remembers takes the same CLK.

### KEEP TRACK

- **Folders**: A folder for each part of the design, and a bar for what you use most.
- **Versions**: NEW VERSION before a big change, then SWITCH ALL when it works.
- **Datasheets**: EXPORT, DATASHEET for each chip: it shows the pins, what's inside and where it's used.
- **Real chips**: SHOPPING LIST shows what it would take to build for real.

The 8-Bit MPU in the examples is built this way: OPEN it and look around.

See also: [Your first chip](features.md#first-chip), [A shared bus](#guide-bus), [Memory and addresses](#guide-memory), [NEW VERSION, SWITCH ALL](features.md#versions-of-chip), [DATASHEET](features.md#datasheet)

