# Wide pins and wires

A pin or a wire can carry 1 to 32 bits. This makes circuits with a lot of parallel wires much easier to read.

## Inputs and outputs

There's one part for all of them: **PIN**, in the IN/OUT folder. Connect it to something, and it becomes an input or an output with the same number of bits.

![The menu for changing the direction and the number of bits of a pin](images/bits.png)

To choose for yourself, right-click the pin and choose **Direction & bits**. An **I/O** pin goes both ways, see [Two-way pins](io-pins.md). If you change the number of bits later, wires that no longer fit are removed. The menu says how many before you confirm.

## Fold pins

![A register with separate pins above, and the same register with folded pins below](images/fold.png)

Right-click a chip and choose **Fold pins**. Pins that belong together, such as D₇ to D₀, become one wide pin.

- **Eight wires become one.** Splitters and mergers that are no longer needed disappear. If the wires go somewhere that can't be folded, a splitter or merger is added instead.
- **For just one group**, right-click one of its pins and choose **Fold D₇₋₀**.
- **To get the separate pins back**, right-click the chip and choose **Unfold pins**, or right-click a wide pin and choose **Unfold**.
- Select several chips and right-click one of them to fold all of them at once.

Folding only changes how that one copy of the chip looks. It works the same as before, and keeps what's stored in it.

**Which pins belong together?** Inputs with the same name and a number after it, without a gap in the numbers. The same goes for outputs and for I/O pins. So if you name the inputs of your own chip D0, D1, D2 and D3, they can be folded.

## Splitters, mergers and buses

Place any of them, right-click it and choose **Bits**.

- **A splitter or merger** has a total, and a number of bits for each of its small pins. For example, 16 in total with 4 for each gives you four pins with 4 bits.
- **A bus** can have any number of bits.

You only need them when something really has to be taken apart, such as an instruction that contains an address.
