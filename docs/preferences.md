# Preferences

Open them with **Ctrl+P**, from **MENU** at the top left of a project, or with **PREFERENCES** in the main menu. Since version 1.12.0 they're split into pages, listed on the left. Move the mouse over a setting, or a page, to see what it does under the list.

**CONFIRM** keeps the changes, **CANCEL** puts everything back as it was when you opened them, and **Escape** is the same as CANCEL. They open at the page you used last.

## Which settings go where

Most settings are about how **you** like to work, so they're the same in every project: change the grid once and it stays that way when you open another project. The top right of each page says which kind it is.

| Kind | Pages |
|---|---|
| **Every project** | LOOK, WIRES, EDITING, MOVING AROUND |
| **This project** | SIMULATION, because these change what a project's chips do. Another person opening your project gets the same results. |
| **The game** | WINDOW, UPDATES, KEYBOARD, HELP |

The first time you open a project in 1.12.0, its settings become the ones for every project. A project made by an older version still keeps its own copy in its file, so that older version can still read it.

From the main menu there's no project open, so SIMULATION only says so.

## LOOK

| Setting | Choices | What it does |
|---|---|---|
| Theme | Dark, Light, Blueprint, Green Screen, Custom | Colours of the board, the wires and the menus. With **Custom**, **EDIT CUSTOM THEME** appears. [More about themes](looks.md) |
| Show grid | Off, On | Lines on the board to line things up with. The key that turns it on and off is shown next to the name. |
| Show I/O pin labels | Always, On Hover, (key) | Names of the chip's own inputs and outputs, next to them. |
| Show chip pin names | Always, On Hover, (key) | Names of the pins of parts on the board: always, while the mouse is over the part, or while the key is held. |
| Gate symbols | Automatic, By Hand | **Automatic** draws a chip that works like AND, OR, NOT and the other gates as that gate's symbol. **By Hand**: you choose for each chip in CUSTOMIZE. |
| Speed bar | Show, Hide | The bar at the top with RUN, STEP, the speed, the clock and FAULTS. |

## WIRES

| Setting | Choices | What it does |
|---|---|---|
| Values on wires | Show, Hide | The number that a wire of more than one bit carries, written on it. |
| Wire info | On Hover, Off | A box with a wire's name, value, and where it goes, while the mouse is over it. |
| Wire crossings | Bridges, Plain | **Bridges** draws a small hop where two wires cross without being joined. |
| Wire colours | As Chosen, By Job | **By Job** colours wires by what they carry: clock, data, address and control. [More](looks.md#wire-colours) |
| Straight wires | Hold Shift, If Grid Shown, Always | Wires only go across and up or down. |

## EDITING

| Setting | Choices | What it does |
|---|---|---|
| Snap to grid | Hold Ctrl, If Grid Shown, Always | Parts and wire corners land on the grid. |
| Zoom into chips | Off, On | Keep scrolling in on a chip and it opens where it is, still running. [More](extras.md#zoom-into-chips) |
| Gates bar | Show, Hide | The bar at the bottom of the board with NAND, AND, OR, XOR, NOR, XNOR and NOT. Its ▼ folds it to a small GATES tab. [More](editing.md#the-gates-bar) |

## MOVING AROUND

Drag with the right or middle mouse button (or **Alt** and the left one) to move the view. These settings change how fast and which way it goes. Each speed goes from 25% to 300%; 100% is how it was before 1.12.0.

| Setting | What it does |
|---|---|
| Scrolling | **Automatic** (the default): a touchpad moves the view in every direction, and a mouse wheel zooms. **Zooms** or **Moves**: scrolling always does that. Ctrl+scroll (a pinch on a touchpad) always zooms, and scrolling sideways always moves. |
| Smooth movement | **On**: zooming and moving by scrolling glide there in about a tenth of a second. **Off**: the view jumps there at once. |
| Zoom speed | How far one notch of the wheel zooms. |
| Scroll move speed | How far scrolling moves the view: one notch of the mouse wheel, or a swipe on a touchpad. |
| Drag-zoom speed | How fast dragging with Alt and the right mouse button zooms. |
| Edge-pan speed | How fast the view follows when you drag a wire or part to the edge of the screen. |
| Invert scrolling | Turns the wheel's direction around, for zooming and for moving (up and down, and sideways). |

## SIMULATION (each project has its own)

| Setting | Choices | What it does |
|---|---|---|
| Sim status | Active, Paused | **Paused** stops the simulation, so that you can go one step (STEP) or one clock tick (TICK) at a time. |
| Unwired inputs | Unknown, Count as 0 | An input with no wire is unknown (x), or off as in older versions. [Why unknown](simulation.md#signals) |
| Same result every run | Off, On | Normally gates take turns in a changing order and memory starts random, like a real circuit. **On** makes every run the same, which helps to find a fault. |
| Steps per half clock tick | a number | How many steps the circuit gets before the CLOCK changes. Fewer is faster; too few and a slow circuit can't keep up with its clock. |

## WINDOW

These are made when you press **CONFIRM**. **Ctrl+S** in the main menu opens this page.

| Setting | What it does |
|---|---|
| Resolution | The size of the window, when it isn't full screen. |
| Fullscreen | **Off**: a window. **Maximized**: a window as big as the screen. **Borderless**: the whole screen. **Exclusive**: the whole screen, only for the game. **Alt+Enter** also switches. |
| VSync | Draws in step with the screen, which stops tearing and saves power. |
| Open where I left off | Start in the project and chips that were open when the game closed, instead of in the main menu. |

## UPDATES

| Setting | What it does |
|---|---|
| Check for updates | **On Start** looks for a new version when the game starts and offers it in the main menu. **Never** doesn't go online. |
| VERSIONS | Every version from 1.7.0 on, with **INSTALL** to change to it, also to an older one. [How it works](versions.md) |

## KEYBOARD

A list of the main keys, and **CHANGE KEYS** for every command. Click a key, then press the new one. When you're done, **DONE** goes back to the preferences.

## HELP

New in 1.16.0. What the [help in the game](help.md) shows besides its topics. Everything is on at first.

| Setting | Choices | What it does |
|---|---|---|
| Hints | Off, On | Rest the mouse on a button for a moment, and a box says what it does. |
| ? buttons | Show, Hide | A **?** at the top right of many menus, which opens the help at the topic for that menu. |
| Guides | Show, Hide | The guides in the help: how to go about building kinds of things, such as a counter or a bus. |
| Tips | Show, Hide | A tip under the buttons of the main menu, a different one each time. |
| OPEN THE HELP | | The help, at its start. |

The **?** at the top right of each page of the preferences opens the help at that page's topic. Closing the help goes back to the preferences, with your changes still there to CONFIRM or CANCEL.

![The HELP page of the preferences](images/preferences-help.png)
