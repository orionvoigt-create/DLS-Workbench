# Sharing chips

Since version 1.10.0 a chip can travel as one file, get a datasheet to print, and have a new version that you can try out before the chips that use it switch to it. SHARE and DATASHEET are under **EXPORT** on a chip's page in the library, and NEW VERSION is next to it. (Before 1.15.0 they were buttons of their own.)

![EXPORT on a chip's page in the library: SHARE, DATASHEET, SHOPPING LIST and VERILOG, each with what it makes](images/library-export.png)

EXPORT's list takes the place of the buttons. **Escape**, **BACK** or a click anywhere else closes it. SHOPPING LIST and VERILOG are [in Extras](extras.md#shopping-list).

## SHARE
Open the library (Ctrl+L), pick one of your own chips and press **EXPORT**, then **SHARE**. The game writes one file, `<chip name>.dlschip`, with the chip and every chip of yours inside it, at any depth. Built-in parts aren't in the file, because every copy of the game has them. ROM contents, notes, programs and descriptions go along, because they're part of the chips.

The file goes in the `Shared Chips` folder, next to `Projects`, and Explorer opens with it selected, ready to send to someone:

```
%USERPROFILE%\AppData\LocalLow\SebastianLague\DLS-Workbench\Shared Chips
```

There's one `Shared Chips` folder for all your projects, so it's also the way to take a chip from one of your projects to another.

## Adding a shared chip
There are two ways:

- **Drop the file on the game window**, from Explorer, an email or a chat. It's added to the project that's open. While you're typing a name or a menu is open, it waits until you're done. Several files at once are added one after the other.
- **ADD SHARED CHIP** at the bottom of the library lists the files in `Shared Chips`, newest first, with how many chips each has and what the main chip does. Pick one and press **ADD**. **SHOW FOLDER** opens the folder, to put files there that you've been sent.

A note at the bottom of the screen says what happened, like "Added MPU Board 2 and 33 chips inside it (12 were already here)". The chips go in a library folder called **SHARED**, where you can move them anywhere.

**Your own chips are never changed.** For each chip in the file:
- If you don't have a chip with that name, it's added.
- If you have one with the same name and the same insides, yours is used and nothing is added.
- If you have one with the same name but it's different, yours stays as it is and the new one is added as `<name> (shared)` (or `(shared 2)`, and so on). The chips from the file that use it are changed to use that name, so they work as they did for the person who shared them.

Adding the same file again adds nothing. To take shared chips out again, DELETE them in the library.

A file that isn't a shared chip, or is damaged, gets "That file isn't a shared chip". A file from a newer version of DLS Workbench that uses a part this version doesn't have gets "This chip needs DLS Workbench 1.x or newer", and nothing is added.

## DATASHEET
**EXPORT > DATASHEET** writes a page about the chip, laid out like the datasheet of a real IC, and opens it in your browser. It's in the `Datasheets` folder of the project. Print it from the browser, or save it as a PDF: it's made for A4 pages, with page numbers, and a section is never split across two pages.

![The top of the datasheet of the 4-Bit Counter: its features, pinout and pins](images/datasheet.png)

From the top:
- **The name and what it does**: the first sentence of the chip's description (EDIT on its page in the library). Built-in parts have a sentence of their own.
- **Features**: how many pins, which pins make up a number (a bus, such as D0–D3), wide pins, whether it remembers things, its clock input, pins that work while off (a bar over the name), how many NAND gates it's made of all the way down, whether it has saved answers, its version, and how many other chips use it.
- **Pinout**: the chip with every pin numbered and named, as in the game. Brackets mark the pins of one number.
- **Pins**: number, name, in or out, bits, and the pin's description. The pins of one number share a row, like *1–4 · D3–D0 · The value to load, 4 bits (D0 is the lowest)*. Pins without a description have a note saying how to give them one.
- **How it works**: the rest of the description, and then one of these:
  - For a chip that doesn't remember anything, its **truth table**: every row, up to 5 input bits; 16 example rows for more, with the pins of a number shown together in hex.
  - For a chip that remembers things (a flip-flop, a register, a counter), a **timing diagram**: its saved answers if they're a recording, or else a short run of 10 clock cycles with its clear pins used at the start. Pins of one number are shown as one band with the value in hex.
- **Inside**: the parts directly inside it, and the built-in parts it's made of all the way down.
- **Used in**: the chips that use it, and how many times.
- **Versions**: its other versions, if it has any.

![The timing diagram of the 4-Bit Counter: cleared in the first cycle, then counting up](images/datasheet-timing.png)

Built-in parts have DATASHEET too. The page has no scripts and no links to the internet, so it's safe to send to anyone.

## Versions of a chip
Say your MPU and several boards use `4-Bit Counter`, and you want to change how it works without breaking them while you try.

1. Pick `4-Bit Counter` in the library and press **NEW VERSION**. You get `4-Bit Counter v2`, a copy in the same folder, open on the board. Everything that used `4-Bit Counter` still does.
2. Change `4-Bit Counter v2` and test it. The library says "Version 2 of 4-Bit Counter" next to its name. NEW VERSION on it again makes `4-Bit Counter v3`.
3. When it's ready, pick it in the library and press **SWITCH ALL**. Every chip that uses an older version (`4-Bit Counter`, or `v2` when you switch to `v3`) now uses this one, with its wires where they were.

Pins are matched by name, so you can move pins around and the wires follow. A chip that uses a pin the new version doesn't have, like a pin you've renamed, isn't switched: the note lists it with the reason, for example "Not switched: 8-Bit Counter (4-Bit Counter v2 has no pin CLR)". Rename the pin back, or switch that chip by hand with REPLACE. A chip that's open with unsaved changes isn't switched either; save it and press SWITCH ALL again.

Every chip that's switched is saved, and what it was before is in its **OLDER SAVES**, so COMPARE shows what changed and RESTORE goes back. The older version stays in the library until you DELETE it.
