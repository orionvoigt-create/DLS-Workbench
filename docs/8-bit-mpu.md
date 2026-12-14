# 8-bit MPU

A small working processor, made from the example chips. Every instruction takes one clock. It's still in progress: it has no output pins yet.

![The 8-bit MPU running a program](images/mpu.png)

## Running a program
1. Open **8-bit MPU**, right-click the ROM and choose **EDIT**.
2. Set the display to **HEX** and type one instruction per row, or use **PASTE ALL**.
3. With RESET off, turn CLK on and off once. Then turn RESET on, and keep turning CLK on and off.

## Displays
Three displays show R1, R2 and the current ROM row as two hex digits. For example, `2A` is 42 and ROM row `10` is row 16.

## Instructions
`nn` is a number or a ROM row, and `a` is a RAM address from 0 to F. R1 is the top register.

| Code | What it does |
|---|---|
| `24nn` / `34nn` | Put a number in R1 / R2 |
| `200a` / `300a` | Load R1 / R2 from RAM |
| `400a` | Store R1 in RAM |
| `2800` / `3800` | R1 + R2, into R1 / R2 |
| `2C00` / `3C00` | R1 - R2, into R1 / R2 |
| `2900` / `3900` | R1 AND R2, into R1 / R2 |
| `2A00` / `3A00` | R1 OR R2, into R1 / R2 |
| `2B00` / `3B00` | R1 XOR R2, into R1 / R2 |
| `80nn` | Jump to row nn |
| `8Cnn` | Jump to row nn if R1 = R2 |
| `0000` | Do nothing |

The first two digits are the control signals, from the highest bit to the lowest: JUMP, RAM WE, REG WE, REG SEL, ALU, SUB, OP2, OP1. With ALU off, SUB chooses the number from the ROM instead of the RAM. With ALU on, a jump only happens if the ALU's answer is zero.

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
