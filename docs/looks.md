# Themes and wire colours

Two settings in **Preferences** (Ctrl+P, or the menu at the bottom) since version 1.10.0 change how the board looks: **Theme** on the LOOK page and **Wire colours** on the WIRES page. Both are the same in every project. Menus, the colours of your chips, displays and LEDs stay as they are.

## Theme
**Theme** changes the background, the grid, and the colours of wires and pins. It's for every project.

| Theme | What it's like |
|---|---|
| Dark | As the game has always been. |
| Light | Light grey paper, with deeper colours on the wires so they stand out. |
| Blueprint | Blue paper with white and light blue wires. |
| Green Screen | Black with green wires, like an old computer screen. |
| Custom | Your own colours. |

![Light](images/theme-light.png)

![Blueprint](images/theme-blueprint.png)

![Green Screen](images/theme-green-screen.png)

With **Custom**, the button **EDIT CUSTOM THEME** appears next to KEYBOARD SHORTCUTS. It has three colours, BACKGROUND, GRID and WIRES ON, each with the same colour picker as a chip's colour. The board changes behind the picker as you choose. All wires take the WIRES ON colour, and wires that are off are a dark shade of it.

Each theme has its own colours for wires that nothing drives and for unknown signals, chosen to stand out on its background.

## Wire colours
**Wire colours: By Job** colours every wire by what it does, and shows a small key in the bottom-left corner of the board:

| Job | Colour | Which wires |
|---|---|---|
| Data | green | wires to or from pins called D or Q (with a number), DATA or CHAR, and any wire of more than 1 bit that isn't a clock or an address |
| Address | blue | wires to the address pins (A0, A1, ...) of a RAM or ROM, or between two address pins |
| Clock | yellow | wires from a CLOCK, or to or from a pin called CLK or CLOCK |
| Control | red | every other 1-bit wire, like WE, EN, RESET and the wires between gates |

On is the bright shade and off the dark shade, as with the colours you choose. A wire that starts on another wire has the job of the wire it starts on. The key is there for as long as By Job is on.

**As Chosen** puts back the colours you chose for each pin; By Job doesn't change them.

![MPU Board 2 with Wire colours: By Job](images/wires-by-job.png)
