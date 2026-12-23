# Writing programs

Since version 1.9.0, you don't have to type hex rows into a ROM any more. Write the program in words, load it, and watch it run.

![The MPU window next to MPU Board 2](images/programs-window.png)

## Opening the MPU window
Right-click a chip that has a ROM inside it, at any depth, and choose **PROGRAM**. On the [MPU Board](8-bit-mpu.md#mpu-board) that's the 8-Bit MPU, and on [MPU Board 2](8-bit-mpu.md#mpu-board-2) it's the 8-Bit MPU 2. A ROM itself has PROGRAM too. If a chip has more than one ROM inside, the window uses the one labelled **PROGRAM**, or else the first one.

The window stays open on the right of the board while you work. It closes the FAULTS list, and the other way round.

At the top:
- **RUN**, **STEP** and **RESET** work the board's pins of the same name, so you don't have to find them. STEP gives one clock.
- A box for each labelled display inside the MPU, such as R1, R2 and the ROM row, in hex.

## ROWS
All 256 rows of the ROM: the row number, the value in hex, the instruction in words, and a note. While the simulation runs, the row that's running is lit, and the list scrolls along with it (unless you've just scrolled it yourself).

Click a value or a note to change it. It goes into the ROM when you press Enter or click somewhere else.

When the ROM is inside a part, like the MPU on a board, a change saves that part: **every board with that MPU gets the program**, and the board keeps running. The note at the bottom says so. While you're only looking inside a chip, you can read everything but not change it.

## WORDS
Type the program here, one line at a time. Enter starts a new line, Backspace at the start of a line joins it to the one above, and Ctrl+V pastes many lines at once.

- **The two wheels** choose the language (INSTRUCTIONS or SIMPLE) and the MPU (MPU 1 or MPU 2). The MPU is chosen for you from the chip.
- **The line under the program** says if it fits ("Fits in 23 rows"), or which line is wrong and why ("Line 4: LOAD needs a register and a number, like LOAD R1, 5"). That line turns red. It's checked as you type, and CHECK does it again.
- **LOAD** puts it in the ROM. Comments become the notes of their rows, and the words are saved with the ROM, so they're there the next time.
- **SAVE** and **OPEN**: programs are text files in the `Programs` folder of the project. Type a name in the box first. **SHOW FOLDER** opens that folder.
- **EXAMPLES**: [programs that come with the game](#examples).

## MEMORY
All the RAM inside the MPU and on the board, eight bytes to a line, with the address in front. It changes as the program runs.

## INSTRUCTIONS
One instruction per line, in the words of the MPU's [instruction list](8-bit-mpu.md#instructions):

```
; Adds INPUT to a total, over and over
TOTAL = 0x10            ; the RAM on the board that keeps the total
        LOAD R1, 0
        STORE R1, [TOTAL]
loop:   LOAD R1, [TOTAL]
        LOAD R2, [INPUT]
        ADD R1, R2
        STORE R1, [TOTAL]
        STORE R1, [OUTPUT]
        JUMP loop
```

- **Comments** start with `;` or `//`.
- **Labels** end with `:`, and stand for the row they're on.
- **Names for numbers**: `TOTAL = 0x10`, on a line above the ones that use it. Labels can be used anywhere.
- **Numbers** can be written as `42`, `0x2A`, `2Ah`, `$2A` or `%00101010`, and added up, like `TOTAL + 1`.
- **The board's addresses** have names already: `OUTPUT` and `INPUT` on MPU Board; `DISPLAY`, `LIGHTS`, `SCREEN`, `SWITCHES`, `DICE`, `DIAL` and `PAD` on MPU Board 2.
- `AT 0xF0` puts the next instruction at row F0. `ROW 2405` puts a raw row, in hex.

## SIMPLE
A small language that's turned into instructions for you. Indenting is up to you.

```
; TIMES TABLE: shows INPUT times 1 to 10
n = input
total = 0
repeat 10 times
  total = total + n
  show total
end
```

| Line | What it does |
|---|---|
| `x = 5`, `x = y` | Gives x a value |
| `x = y + 3` | Also `-`, `and`, `or`, `xor`. On MPU 2 also `y shifted left by 2` and `y shifted right by 1` |
| `x = input` | Reads INPUT (MPU Board). On MPU Board 2: `switches`, `dial`, `pad` or `dice` |
| `show x` | Puts x on the board's display |
| `repeat 5 times` … `end` | Does the lines in between 5 times. `repeat x times` works too |
| `while x is less than y` … `end` | Does them as long as it's true. Also `is`, `is not` and `is more than` |
| `if x is y` … `else` … `end` | Does them only if it's true. `else` is optional |
| `forever` … `end` | Does them over and over |
| `stop` | Stops the program |
| `lights x` | MPU Board 2: shows x on the LED BAR |
| `say "HELLO"` | MPU Board 2: writes HELLO on the screen, then starts a new line |

Variables are kept in the RAM inside the MPU: 14 of them on MPU 1 and 24 on MPU 2 (each `repeat` that's running needs one too). A variable has to get a value on a line above the one where it's used.

## Examples
**EXAMPLES** lists these. Each one explains itself in its first lines.

| Example | Board | Language | What it does |
|---|---|---|---|
| COUNTER | MPU Board | SIMPLE | Counts up on the display |
| TIMES TABLE | MPU Board | SIMPLE | Shows INPUT times 1 to 10 |
| FIBONACCI | MPU Board | INSTRUCTIONS | 1 1 2 3 5 8 … up to 233 (E9) |
| LOCK | MPU Board | SIMPLE | 01 when INPUT is the code 42, otherwise EE |
| LIGHT SHOW | MPU Board | INSTRUCTIONS | 01 02 04 … 80, over and over |
| COUNTER 2 | MPU Board 2 | INSTRUCTIONS | Counts up on the DISPLAY |
| TIMES TABLE 2 | MPU Board 2 | SIMPLE | Shows the SWITCHES times 1 to 10 |
| FIBONACCI 2 | MPU Board 2 | INSTRUCTIONS | The same, with four registers and no RAM |
| LOCK 2 | MPU Board 2 | SIMPLE | Type 42 on the NUMBER PAD to open it |
| LIGHT SHOW 2 | MPU Board 2 | SIMPLE | A light runs along the LED BAR and back |
| HELLO | MPU Board 2 | SIMPLE | Writes HELLO on the screen |
| DICE GAME | MPU Board 2 | INSTRUCTIONS | Press INT to roll: 1 to 6, with as many lights |

## With your own MPU
The window works with any chip that has a ROM inside. The words follow the instruction list of MPU 1 or MPU 2, so for an MPU of your own design, use ROWS and type the hex values, with a note for each row.
