# 8-Bit MPU

A small working processor, made from the example chips. Every instruction takes one clock. It has a two-way data bus, so it can work with memory and other chips around it.

![The 8-Bit MPU running a program](images/mpu.png)

Since version 1.9.0 you can write its programs in words: right-click the MPU and choose **PROGRAM**. See [Writing programs](programs.md). There's also a stronger [8-Bit MPU 2](#8-bit-mpu-2).

## Running a program
1. Open **8-Bit MPU**, right-click the ROM and choose **EDIT**.
2. Set the display to **HEX** and type one instruction per row, or use **PASTE ALL**. In any other display, codes like `2405` are read as normal numbers. Since version 1.1.4, **PASTE ALL** switches to HEX by itself if any row has a letter in it.
3. With RESET off, turn CLK on and off once. Then turn RESET on, and keep turning CLK on and off.

## Displays
Three displays show R1, R2 and the current ROM row as two hex digits. For example, `2A` is 42 and ROM row `10` is row 16.

## Instructions
`nn` is a number, a ROM row or an address. R1 is the top register.

| Code | What it does |
|---|---|
| `24nn` / `34nn` | Put a number in R1 / R2 |
| `20nn` / `30nn` | Load R1 / R2 from address nn |
| `40nn` | Store R1 at address nn |
| `2100` / `3100` | Load R1 / R2 from the address in R2 |
| `4100` | Store R1 at the address in R2 |
| `2800` / `3800` | R1 + R2, into R1 / R2 |
| `2C00` / `3C00` | R1 - R2, into R1 / R2 |
| `2900` / `3900` | R1 AND R2, into R1 / R2 |
| `2A00` / `3A00` | R1 OR R2, into R1 / R2 |
| `2B00` / `3B00` | R1 XOR R2, into R1 / R2 |
| `80nn` | Jump to row nn |
| `8Cnn` | Jump to row nn if R1 = R2 |
| `9Cnn` | Jump to row nn if R1 < R2 |
| `82nn` | Call: jump to row nn, and remember the row after this one |
| `8100` | Return: jump to the row that the last call remembered |
| `0000` | Do nothing |

The first two digits are the control signals, from the highest bit to the lowest: JUMP, RAM WE, REG WE, REG SEL, ALU, SUB, OP1, OP0. With ALU off, SUB chooses the number from the ROM instead of the RAM. With ALU on, a jump only happens if the ALU's answer is zero. With REG SEL on as well, it only happens if the ALU has no carry, which means that R1 is less than R2.

With ALU off, OP0 and OP1 have other jobs. OP0 takes the address from R2, or in a jump, the row from the last call. OP1 makes a jump a call.

### Using the address in R2
With `20nn` and `40nn`, the address is always the same. With `2100` and `4100`, a loop can add 1 to R2 each time and work through a whole list. See [Add up a list](#add-up-a-list).

### Comparing
`9Cnn` sees R1 and R2 as numbers from 00 to FF. See [Divide INPUT by 7](#divide-input-by-7).

### Call and return
Use these for a piece of code that you need in more than one place. The MPU remembers up to four rows, so a called piece of code can make calls too. After a fifth call inside the others, it forgets the first one. See [Square INPUT](#square-input).

## Addresses
| Address | Where it goes |
|---|---|
| `00` to `0F` | The 16 bytes of RAM inside the chip |
| `10` to `FF` | Outside, through the data pins |

So `4005` stores R1 inside the chip, and `4010` sends it out. It works the same way when the address comes from R2.

If nothing answers at an address, the number that's loaded is [unknown](simulation.md), and turns turquoise. That also happens if you open the MPU on its own and run a program that needs something outside. Run those on the [MPU Board](#mpu-board), or use only addresses `00` to `0F`.

## Pins
| Pin | Direction | What it does |
|---|---|---|
| RESET | in | Low: start again at row 0 on the next clock |
| CLK | in | One instruction each time it goes on and off |
| WR | out | Low while the MPU sends R1 to the data pins |
| RD | out | Low while the MPU reads the data pins |
| D7 to D0 | two-way | The data. Nobody is sending unless RD or WR is low. |
| A7 to A0 | out | The address: the last two digits of the instruction, or R2 |

RESET, WR and RD are active low, so they have a bar over their name on the chip. Inputs are on the left, and everything else is on the right. On the board, D7 to D0 are [folded](wide-pins.md) into one wide pin.

## Connecting other chips
![The MPU with a register and a display on its data bus](images/mpu-bus.png)

**Output:** connect D7 to D0 to the D pins of a register, WR through a NOT to its WE, and both chips to the same CLK. `4010` then puts R1 in that register. The picture shows it with a display. The pins are [folded](wide-pins.md) there, so that a single wire is enough for all 8 bits.

**Input:** put an **8-Bit 3-State Buffer** between the inputs and the data pins, and connect RD through a NOT to its OE. `2010` then reads the inputs into R1, and `3010` into R2.

**More than one chip:** give each chip its own addresses, so that only one reacts. For example, AND the NOT's output with A4 for the WE of a RAM, and with A5 for the WE of a register. The RAM is then at `10` to `1F`, and the register at `20`. Do the same with RD for everything that sends.

Always use the same CLK for the outside chips. Don't use WR as a clock.

## MPU Board
A ready-made circuit around the MPU: 16 more bytes of RAM, an output display, an input and a clock.

![The MPU Board running its program](images/mpu-board.png)

1. Open **MPU Board** and click the lights of INPUT to choose a number.
2. Turn RUN on, wait until the clock has gone on and off once, then turn RESET on.

The program that's in the ROM adds INPUT to a total, over and over, and shows the total on the display. Change INPUT while it runs to count in other steps. To go through it by hand, leave RUN off and turn STEP on and off.

To make it faster, drag the speed at the top to the right. The MPU needs about 100 steps for half a clock tick, so you can also lower **Steps per half clock tick** to that in **Preferences > SIMULATION**.

| Address | What's there |
|---|---|
| `10` to `1F` | RAM |
| `20` | Output display (write) |
| `40` | INPUT (read) |

To run another program, change the ROM inside **8-Bit MPU**, save it, and open the board again.

```
2400
4010
2010
3040
2800
4010
4020
8002
```

## More programs for the MPU Board
Copy a program and use **PASTE ALL** in the ROM inside **8-Bit MPU**. Check that the display says **HEX** before you click **CONFIRM**. Then save the chip, and open the board again.

### Add up a list
Puts 5, 10, 20 and 30 in the RAM at `10` to `13`. Then it adds them up in a loop, with the address in R2. The display shows `41`, which is 65.

```
2405
4010
240A
4011
2414
4012
241E
4013
2400
4000
2410
4001
3001
2100
3000
2800
4000
2001
3401
2800
4001
3414
8C18
800C
2000
4020
801A
```

### Divide INPUT by 7
Takes 7 away until what's left is less than 7, and counts how often. Set INPUT to 30 (`1E`) and the display shows `04`. Change INPUT for a new answer.

```
2040
4000
2400
4001
2000
3407
9C0E
2C00
4000
2001
3401
2800
4001
8004
2001
4020
8000
```

### Square INPUT
Calls a piece of code that multiplies two numbers: address `00` times address `01`, with the answer in R1. Set INPUT to 5 and the display shows `19`, which is 25. Answers over 255 don't fit in 8 bits.

```
2040
4000
4001
8206
4020
8000
2400
4002
2000
3400
8C13
3401
2C00
4000
2002
3001
2800
4002
8008
2002
8100
```

## Example: 6 x 7
Ends with 42 in R1 after about 70 clocks, so the R1 display shows `2A`.

```
2400
4000
2406
4001
2000
3407
2800
4000
2001
3401
2C00
4001
3400
8C0F
8004
2000
8010
```

## 8-Bit MPU 2
A bigger version, new in 1.9.0: four registers, a stack, a shifter and interrupts. Like the first one, it does one instruction per clock, and it has the same pins, plus **INT**.

![The inside of 8-Bit MPU 2](images/mpu2-inside.png)

Write its programs with **PROGRAM** (see [Writing programs](programs.md)), and run them on [MPU Board 2](#mpu-board-2).

### Instructions
Each row is four hex digits: what to do, then x, then a number n in the last two. x says which registers: it's d × 4 + s, where d and s are the two registers in the instruction (R1 to R4 are 0 to 3, and s is 0 when there's only one). For example `ADD R2, R3` is `6600`: R2 is 1 and R3 is 2, and 1 × 4 + 2 = 6.

| Words | Code | What it does |
|---|---|---|
| `NOTHING` | `0000` | Nothing |
| `LOAD Rd, n` | `1xnn` | Rd = n |
| `LOAD Rd, [n]` | `2xnn` | Rd = memory at n |
| `LOAD Rd, [Rs]` | `3x00` | Rd = memory at the address in Rs |
| `STORE Rd, [n]` | `4xnn` | Memory at n = Rd |
| `STORE Rd, [Rs]` | `5x00` | Memory at the address in Rs = Rd |
| `ADD Rd, Rs` | `6x00` | Rd = Rd + Rs |
| `SUB Rd, Rs` | `6x04` | Rd = Rd - Rs |
| `AND`, `OR`, `XOR Rd, Rs` | `6x01`, `6x02`, `6x03` | Rd = Rd AND / OR / XOR Rs |
| `MOVE Rd, Rs` | `6x12` | Rd = Rs |
| `COMPARE Rd, Rs` | `6x84` | Works out Rd - Rs for the flags, but keeps Rd |
| `SHIFT LEFT Rd, k` | `6xkC` | Moves the bits of Rd k places to the left (k = 0 to 7) |
| `SHIFT RIGHT Rd, k` | `6xk8` | Moves them k places to the right |
| `ADD Rd, n` | `7xnn` | Rd = Rd + n. `ADD Rd, 255` takes 1 away |
| `JUMP n` | `80nn` | Go on at row n |
| `JUMP IF ZERO n` | `90nn` | Only if the last answer was 0. After COMPARE it's also called `JUMP IF SAME` |
| `JUMP IF NOT ZERO n` | `A0nn` | Only if it wasn't. Also `JUMP IF NOT SAME` |
| `JUMP IF LESS n` | `B0nn` | After COMPARE or SUB: only if Rd was less than Rs |
| `CALL n` | `C0nn` | Remember the next row on the stack, and go on at row n |
| `RETURN` | `D000` | Go back to the row that the last CALL remembered |
| `PUSH Rd` | `Ex00` | Put Rd on the stack |
| `POP Rd` | `Ex00`, with s = 1 | Take the top of the stack off again, into Rd |
| `RETURN FROM INTERRUPT` | `F000` | Like RETURN, and turns interrupts on again |
| `INTERRUPTS ON` / `OFF` | `F100` / `F200` | |

The number after a 6 says what the ALU does: bits 1 and 0 choose add, AND, OR or XOR, bit 2 subtracts (or, with a shift, goes left), bit 3 shifts, bit 4 starts from 0 instead of Rd, bits 6 to 4 say how far to shift, and bit 7 throws the answer away.

**Flags:** every instruction that starts with 6 or 7 sets two flags. ZERO is on when the answer is 0. CARRY is on when an addition went over 255, when a subtraction didn't go below 0, or with the last bit that a shift pushed out; it's off after AND, OR, XOR and MOVE. JUMP IF LESS jumps when CARRY is off.

### Memory and the stack
| Address | Where it goes |
|---|---|
| `00` to `1F` | The 32 bytes of RAM inside the chip. The stack uses the top of it. |
| `20` to `FF` | Outside, through the data pins |

The stack starts at `1F` and grows down: CALL and PUSH write a byte and go one lower, RETURN and POP go back up and read it. RESET puts it back at `1F`. The STACK display shows where it is. Programs in SIMPLE keep their variables at `00` to `17`, so the stack has room for 8.

### Interrupts
When INT turns on while interrupts are on, the MPU doesn't run its next row. Instead it calls row `F0`, remembering the row it would have run, and interrupts go off. Put the code for INT at row `F0` with `AT 0xF0`, and end it with **RETURN FROM INTERRUPT**, which goes back and turns interrupts on again. Interrupts are off after RESET, so a program that wants them starts with **INTERRUPTS ON**. A press of INT is noticed even if it's shorter than a clock.

### How it works inside
Most of it is like the first MPU, but the control signals don't come straight from the instruction. A second ROM, labelled **CONTROL**, turns what to do (4 bits), s (2 bits) and the two flags into 16 control lines, from REG WE down to INTERRUPTS OFF. That's called microcode. To change what an instruction does, change a row of CONTROL instead of rewiring. A third little ROM holds `C0F0`, the CALL F0 that takes the place of the row from the program when there's an interrupt.

The displays show R1 to R4, the ROM row and the stack.

## MPU Board 2
MPU 2 with something at every address: a display, an LED BAR and a TEXT SCREEN to write to, and SWITCHES, a DICE, a DIAL and a NUMBER PAD to read from. It comes with a program that writes HELLO on the screen.

![MPU Board 2 running HELLO](images/mpu-board-2.png)

1. Open **MPU Board 2**.
2. Turn RUN on, wait until the clock has gone on and off once, then turn RESET on. Or use RUN and RESET in the [MPU window](programs.md).
3. Press **INT** for an interrupt.

| Address | Name in programs | What's there |
|---|---|---|
| `20` | DISPLAY | 2-digit display (write) |
| `21` | LIGHTS | LED BAR (write) |
| `22` | SCREEN | TEXT SCREEN: writes one letter (write) |
| `40` | SWITCHES | 8 switches (read) |
| `41` | DICE | A new random number on each read |
| `42` | DIAL | The dial, 0 to 255 (read) |
| `43` | PAD | The NUMBER PAD (read) |

The screen is cleared while RESET is low. For the letters, see [TEXT SCREEN](parts.md#text-screen).
