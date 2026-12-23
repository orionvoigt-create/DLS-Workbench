# Names and wires

How to see what every pin and wire does, without having to remember it.

## Names on pins with several bits

![An input and an output with 8 bits, showing the names of the pins they're connected to](images/names.png)

Inputs and outputs with more than one bit have a row for each bit, with its name next to it. The name comes from the pin that the bit ends up at, even if it goes through a splitter first. Bits that aren't connected to a pin with a name only show their number.

- **To name a bit yourself**, right-click its row and choose the first entry, such as **Label bit 7**. Your own name always wins.
- **For the small shape** without names, right-click the pin and choose **Small**. Its wires stay where they are.

A new input or output also takes the name of the first pin you connect it to. Once you've typed a name, it keeps that.

## Wires

![A labelled wire, with the info that shows when hovering over it](images/wires.png)

- **Label**: right-click a wire and choose **Label**. Everything that's joined to that wire shows the same name when you hover over it.
- **Value**: wires with more than one bit show their value.
- **Hover** over a wire to see its name, its value, who is sending, and who is listening.
- **Bridges**: where two wires cross without being connected, one of them has a small bridge. A dot means that they are connected.

All of these can be switched off in **Preferences > WIRES** (Ctrl+P).

## Pins you don't need

Right-click a pin of a chip and choose **Not used**. This puts a cross on it, so that you can see later that it's empty on purpose. An empty input counts as 0. If it needs to be 1, connect an **ALWAYS 1** to it.
