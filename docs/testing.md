# Testing and finding faults

Tools for finding out what a circuit really does, and why it doesn't do what you meant. They all work while you're looking inside a chip too.

| Where | Tool |
|---|---|
| Right-click a wire or pin | [RECORD](#the-signal-recorder), [PROBE](#probes), [STOP WHEN](#stop-when), [TRACE](#trace) |
| Right-click a chip | [TRUTH TABLE](#truth-table-and-explain), [EXPLAIN](#truth-table-and-explain) |
| The top bar | [FAULTS](#faults), [REWIND](#rewind) |
| The library | [SAVE ANSWERS](#self-test), [TRUTH TABLE](#truth-table-and-explain), [OLDER SAVES: COMPARE](#compare) |

## The signal recorder

Right-click a wire or a pin and choose **RECORD**. A panel opens at the bottom and draws the signal over time, like a logic analyser: one row for each signal, with the values of wider signals in boxes.

![The signal recorder, with A switched on and off](images/testing-recorder.png)

- Scroll over it to zoom, and drag to move back and forth in time. Click to choose a moment: every row shows its value there.
- Right-click a row's name to rename it, move it up or down, or remove it. Drag the top edge of the panel to make it taller.
- It keeps the last 10,000 steps.

## Probes

Right-click a wire and choose **PROBE**. A small label is clipped onto it that always shows the wire's value. Double-click it to switch between binary, hex and decimal (also in its right-click menu), and drag it wherever it's easiest to read. A line shows which wire it belongs to.

## Stop when

Right-click a wire and choose **STOP WHEN**: the simulation pauses as soon as it becomes 1, 0, or a number you choose (for wires with several bits). The top bar says **STOPPED**, a message says why, and the view moves to the wire. Several conditions can be set at once; they're listed in the header of the signal recorder.

## Trace

Right-click a wire or pin and choose **TRACE**: everything that its signal reaches lights up, and the rest fades. **TRACE BACK** does the opposite, and shows everything that the signal comes from. It goes through parts to what comes out of them (or what goes into them). Press Escape to end it.

![TRACE from input A](images/testing-trace.png)

## Truth table and explain

Right-click a chip and choose **TRUTH TABLE** (it's also on every chip's page in the library). It shows what comes out for every combination of inputs. Chips with memory are tried from switching on. **COPY** puts the table in the clipboard as text.

![The truth table of a 1-bit adder](images/testing-truth-table.png)

**EXPLAIN** opens the same window at **FORMULA**: what each output does, as a formula, and in words when the chip is something well known, such as an adder, a selector or one of the gates.

![EXPLAIN on a 1-bit adder](images/testing-explain.png)

## Faults

**FAULTS** in the top bar opens a list at the right of the chip that's open, and marks each fault on the chip:

- outputs that fight over one wire (one sends 1, the other 0)
- inputs of parts that aren't connected
- wires with an unknown value, and where it comes from
- outputs and inputs that go nowhere (in grey, since that's often on purpose)
- inputs that change too close to the clock

Click a fault in the list to go there. Pins that you've marked as NOT USED aren't faults.

![FAULTS on a small chip with open inputs](images/testing-faults.png)

### Too close to the clock

While FAULTS is on, every chip with an input called **CLK** is watched as it runs. A flip-flop or register reads its inputs when the clock changes, so they must have settled by then. If one of them changed only a few steps before, the result depends on luck, and the list says so, for example *D of 8-Bit Register changed 2 steps before CLK, in 8-Bit MPU*. How many steps a chip needs is found by trying it on its own.

**PAUSE AT CLOCK WARNINGS**, at the top of the list, pauses the simulation right there.

An input that changes in the same step as the clock, because of that same change of the clock, isn't a warning: that's how a shift register or a counter works in the game. This also counts for chips that turn their clock around with a NOT gate inside, as many counters do.

An 8-bit computer built from flip-flops and registers runs without warnings at the normal speed. With a clock that changes every 3 steps, its registers' inputs get warnings, which is a sign that the clock is too fast for the circuit.

## Rewind

**REWIND** in the top bar remembers every step from then on, so you can go back. While it's on, **<** next to it goes back one step (and pauses). In the signal recorder, click a moment and choose **GO BACK TO HERE**. The header says how many steps are kept.

- Everything goes back: wires, the contents of RAM, displays and clocks, and your inputs.
- Running or stepping on from an earlier moment throws away what came after it.
- It keeps up to 512 MB of steps: that's about 1.7 million steps of the 8-bit MPU board. The oldest ones are let go first.
- A big circuit runs about twice as slowly while it's on. Changing the circuit starts again from there.

![Going back with REWIND](images/testing-rewind.png)

## Self-test

On a chip's page in the library, **SAVE ANSWERS** remembers what the chip does now: its whole truth table, or 1,024 fixed combinations for chips with more than 10 input bits. From then on, the chip is tested again in the background whenever you save anything and when the project opens. The library shows a green tick next to chips that still do the same, and a red **!** next to those that don't, with what's different, such as *S₀ should be 1 but is 0, with only CIN on.*

A chip that remembers things (flip-flops, registers, counters) needs a recording instead: open it, RECORD each of its inputs, run it for a while, then SAVE ANSWERS. The recording is played back from switching on.

70 of the example chips come with their answers already saved.

![A chip's page with its self-test](images/testing-self-test.png)

## Compare

In the library, **OLDER SAVES** now has **COMPARE**. It opens the chip and marks what has changed since that save:

- added parts in green
- removed ones as red outlines where they used to be
- moved ones with an arrow from where they were
- wires that go somewhere else in orange
- renamed pins, with their old name

The bar at the top steps through the changes with **<** and **>**, and moves the view to each one. Changes you make while comparing show up straight away. **DONE** ends it.

![COMPARE after removing a gate and adding another](images/testing-compare.png)
