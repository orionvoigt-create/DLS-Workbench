# Parts for programs

Six built-in parts, new in 1.9.0, for giving a processor something to read and something to show. [MPU Board 2](8-bit-mpu.md#mpu-board-2) uses all of them. They're in the library next to the parts they're most like: SWITCHES, DIAL and NUMBER PAD next to BUTTON, DICE next to CLOCK, and LED BAR and TEXT SCREEN next to LED.

![The six new parts](images/parts.png)

## Setting a number
Each of these has one 8-bit output, `OUT`. Use them where they're placed: inside another chip, they keep what they were set to when that chip was saved, like a KEY. Their setting is saved with the chip. REWIND doesn't change them back, since they're your hand rather than part of the circuit.

- **SWITCHES**: eight switches, bit 7 on the left. Click one to flip it.
- **DIAL**: a knob from 0 to 255, with the number under it. Drag up or to the right to turn it up, or scroll over it. Shift + scroll turns it by 16.
- **NUMBER PAD**: keys 0 to 9 and C, with the number above them. A key adds its digit at the end (4, then 2, is 42). If that would go over 255, it starts again with that digit. C sets it to 0.

## Showing a number
- **LED BAR**: eight LEDs in a row for the 8-bit input `IN`, bit 7 on the left. Right-click it to choose its colour, like an LED.

## Random numbers
- **DICE**: a new number from 0 to 255 on `OUT` each time `CLK` turns on. The numbers come from the part itself, so after REWIND they come out the same again.

## TEXT SCREEN
20 lines of 40 letters. Inputs: `CHAR` (8 bits), `WRITE`, `CLEAR` and `CLK`.

When CLK turns on:
- with CLEAR on, the screen is emptied;
- otherwise, with WRITE on, the letter with the number on CHAR is written where the cursor is (the line under the next place), and the cursor moves on.

| CHAR | What it does |
|---|---|
| 32 to 126 | The letter: 65 is A, 97 is a, 48 is 0, 32 is a space |
| 10 | Starts a new line |
| 8 | Goes back one place |
| 12 | Empties the screen |

After the last line, everything moves up a line. In a program in SIMPLE, `say "HELLO"` writes a whole line.
