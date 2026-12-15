# 8-bit MPU

A small working processor, made from the example chips. Every instruction takes one clock. It has a two-way data bus, so it can work with memory and other chips around it.

![The 8-bit MPU running a program](images/mpu.png)

## Running a program
1. Open **8-bit MPU**, right-click the ROM and choose **EDIT**.
2. Set the display to **HEX** and type one instruction per row, or use **PASTE ALL**.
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
| `2800` / `3800` | R1 + R2, into R1 / R2 |
| `2C00` / `3C00` | R1 - R2, into R1 / R2 |
| `2900` / `3900` | R1 AND R2, into R1 / R2 |
| `2A00` / `3A00` | R1 OR R2, into R1 / R2 |
| `2B00` / `3B00` | R1 XOR R2, into R1 / R2 |
| `80nn` | Jump to row nn |
| `8Cnn` | Jump to row nn if R1 = R2 |
| `0000` | Do nothing |

The first two digits are the control signals, from the highest bit to the lowest: JUMP, RAM WE, REG WE, REG SEL, ALU, SUB, OP2, OP1. With ALU off, SUB chooses the number from the ROM instead of the RAM. With ALU on, a jump only happens if the ALU's answer is zero.

## Addresses
| Address | Where it goes |
|---|---|
| `00` to `0F` | The 16 bytes of RAM inside the chip |
| `10` to `FF` | Outside, through the data pins |

So `4005` stores R1 inside the chip, and `4010` sends it out.

## Pins
| Pin | Direction | What it does |
|---|---|---|
| CLK | in | One instruction each time it goes on and off |
| RESET | in | Low: start again at row 0 on the next clock |
| A8 to A1 | out | The address (the last two digits of the instruction) |
| D8 to D1 | two-way | The data. Nobody is sending unless RD or WR is low. |
| WR | out | Low while the MPU sends R1 to the data pins |
| RD | out | Low while the MPU reads the data pins |

RESET, WR and RD are active low, so they have a bar over their name on the chip.

## Connecting other chips
![The MPU with a register and a display on its data bus](images/mpu-bus.png)

**Output:** connect D8 to D1 to the D pins of a register, WR through a NOT to its WE, and both chips to the same CLK. `4010` then puts R1 in that register. The picture shows it with a display.

**Input:** put an **8-Bit 3-State Buffer** between the inputs and the data pins, and connect RD through a NOT to its OE. `2010` then reads the inputs into R1, and `3010` into R2.

**More than one chip:** give each chip its own addresses, so that only one reacts. For example, AND the NOT's output with A5 for the WE of a RAM, and with A6 for the WE of a register. The RAM is then at `10` to `1F`, and the register at `20`. Do the same with RD for everything that sends.

Always use the same CLK for the outside chips. Don't use WR as a clock.

## MPU Board
A ready-made circuit around the MPU: 16 more bytes of RAM, an output display, an input and a clock.

![The MPU Board running its program](images/mpu-board.png)

1. Open **MPU Board** and click the lights of INPUT to choose a number.
2. Turn RUN on, wait until the clock has gone on and off once, then turn RESET on.

The program that's in the ROM adds INPUT to a total, over and over, and shows the total on the display. Change INPUT while it runs to count in other steps. To go through it by hand, leave RUN off and turn STEP on and off.

A circuit this big runs slowly. To speed it up, set **Steps per clock tick** to 100 in the preferences.

| Address | What's there |
|---|---|
| `10` to `1F` | RAM |
| `20` | Output display (write) |
| `40` | INPUT (read) |

To run another program, change the ROM inside **8-bit MPU**, save it, and open the board again.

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
