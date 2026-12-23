# Sharing chips

Since version 1.10.0 a chip can travel as one file, get a datasheet to print, and have a new version that you can try out before the chips that use it switch to it. All of this is on the third row of buttons in the library, under the chip.

![A chip's page in the library, with SHARE, DATASHEET, NEW VERSION and SWITCH ALL](images/versions-library.png)

## SHARE
Open the library (Ctrl+L), pick one of your own chips and press **SHARE**. The game writes one file, `<chip name>.dlschip`, with the chip and every chip of yours inside it, at any depth. Built-in parts aren't in the file, because every copy of the game has them. ROM contents, notes, programs and descriptions go along, because they're part of the chips.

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
**DATASHEET** writes a page about the chip, like the datasheet of a real IC, and opens it in your browser. Print it from there, or save it as a PDF. It's in the `Datasheets` folder of the project.

![The datasheet of the 1-Bit Adder](images/datasheet.png)

The page has:
- **The name, the description**, and the version of the game it was made with.
- **The pinout**: the chip as the library draws it, with every pin numbered and named. Bars are drawn over names and subscripts are small, as in the game.
- **The pins**: number, name, in or out, and how many bits.
- **The truth table**: what comes out for every input, the same as TRUTH TABLE in the right-click menu. It's left out, with the reason, when the chip has more than 10 input bits (that would be over 2,000 rows), or when it remembers things, like a register or anything with RAM or ROM inside, because then the outputs don't only depend on the inputs.
- **Inside**: how many of each part are directly inside, and how many of each built-in part it's made of all the way down, starting with NAND gates.

Built-in parts have DATASHEET too, with the pinout and the pins (and a truth table for NAND). The page has no scripts and no links to the internet, so it's safe to send to anyone.

## Versions of a chip
Say your MPU and several boards use `4-Bit Counter`, and you want to change how it works without breaking them while you try.

1. Pick `4-Bit Counter` in the library and press **NEW VERSION**. You get `4-Bit Counter v2`, a copy in the same folder, open on the board. Everything that used `4-Bit Counter` still does.
2. Change `4-Bit Counter v2` and test it. The library says "Version 2 of 4-Bit Counter" next to its name. NEW VERSION on it again makes `4-Bit Counter v3`.
3. When it's ready, pick it in the library and press **SWITCH ALL**. Every chip that uses an older version (`4-Bit Counter`, or `v2` when you switch to `v3`) now uses this one, with its wires where they were.

Pins are matched by name, so you can move pins around and the wires follow. A chip that uses a pin the new version doesn't have, like a pin you've renamed, isn't switched: the note lists it with the reason, for example "Not switched: 8-Bit Counter (4-Bit Counter v2 has no pin CLR)". Rename the pin back, or switch that chip by hand with REPLACE. A chip that's open with unsaved changes isn't switched either; save it and press SWITCH ALL again.

Every chip that's switched is saved, and what it was before is in its **OLDER SAVES**, so COMPARE shows what changed and RESTORE goes back. The older version stays in the library until you DELETE it.
