# How circuits run

From version 1.5.0, the game turns the whole circuit into one fast program before it runs it. You don't have to do anything for it. When you change the circuit, the program is made again.

## Signals

A wire can show four things:

| Colour | Meaning |
|---|---|
| Dark or bright red | Off (0) or on (1) |
| Black | Not driven: nothing is sending a signal here right now |
| Turquoise | **Unknown:** it could be 0 or 1 |

![An AND with one input that isn't connected, so its output is unknown](images/unknown.png)

Real chips don't promise anything about an input that isn't connected, so the game doesn't guess either. The unknown signal goes through the circuit until it no longer matters. An AND with a 0 on its other input is off in any case.

**Where do unknown signals come from?**

- **An input has no wire.** Connect **ALWAYS 0** or **ALWAYS 1** if it's supposed to stay the same.
- **A chip reads a wire that nothing drives.** For example, all of the 3-STATE BUFFERs on a bus are off.

Follow the turquoise wires back to where they start, and you've found the cause.

If two outputs on one wire disagree, that's not unknown: it's up to chance which of them wins, so the wire can flicker between 0 and 1.

If you'd like unwired inputs to be off, as in older versions: **Preferences > SIMULATION > Unwired inputs > Count as 0**. Each project has its own.

## RAM

![RAM with a hex display, and a clock with a speed of its own](images/ram.png)

**RAM** is a single part, from 2 to 64K rows with 1 to 32 bits each. To change the size, right-click it and choose **Size**. The contents stay.

| Pin | What it does |
|---|---|
| A | The row |
| D | What to store |
| WE | On: store D when CLK goes on |
| CLK | Clock |
| Q | Always shows what's in the row |

Like in a real one, the contents are random when the circuit starts.

When you search for a part, you can type a size, like `ram 4kx16`. If you'd like separate pins, right-click the RAM and choose **Unfold pins**.

## HEX DISPLAY

Shows 8 bits as two digits, `00` to `FF`. A digit is a dash if its signal is unknown, and stays dark if nothing drives it.

## Clocks with their own speed

All clocks run at the speed that's shown at the top. To give one its own, right-click it and choose **Speed**: from 0.01 Hz up. It keeps that speed if you change the one at the top.

**TICK** runs until the clock goes on the next time. If no clock uses the speed at the top, it follows the fastest one.

## The same result every run

Gates in a real circuit are never equally fast, so the game changes their order all the time, and flip-flops start with random values. That's how you notice a circuit that only works by luck.

When you're looking for a fault, it helps if the same thing happens each time: **Preferences > SIMULATION > Same result every run > On**.
