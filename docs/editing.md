# Building and changing circuits

Everything here can be undone with **Ctrl+Z**. All of the keys can be changed under **Preferences > KEYBOARD > CHANGE KEYS**.

## Several chips at once

![Three open chips with a tab for each](images/tabs.png)

Every chip that you open with **OPEN IN TAB** (in the library, the parts panel, or the right-click menu of a chip) gets its own **tab** at the top. A dot means that it has unsaved changes. The tab bar is always there, so you can always see which chip you're editing. **MENU** is at its left, and **+** at its end starts an empty chip. With many tabs, their names end in … and MENU shrinks to its ☰ icon.

- **Ctrl+Tab** goes to the next one, and **Ctrl+Shift+Tab** to the one before.
- **Ctrl+W**, the cross, or a click with the middle mouse button closes a tab. You're asked first if there's anything to save.
- Only the chip that you're looking at is running.

The next time you start the game, it opens the same project with the same tabs, at the same spot. If you'd rather start in the main menu, switch off **Open where I left off** in **Preferences > WINDOW**.

## Parts

- **Copy, cut and paste** with **Ctrl+C**, **Ctrl+X** and **Ctrl+V**, also from one chip to another. The wires between the parts come along.
- **R** turns a part by a quarter, and **F** mirrors it. This works while placing it, for everything that's selected, or for whatever is under the mouse. Inputs, outputs and buses can only be mirrored.
- **Hold Q** for a ring with the last eight parts you've used. Move towards one and let go.

Select more than one part for these buttons:

![Buttons that appear when several parts are selected](images/toolbar.png)

| Button | What it does |
|---|---|
| ALIGN | Puts the parts in line with the one that's furthest to that side |
| SPACE | Leaves the same gap between all of them |
| TIDY WIRES | Finds better paths for their wires |
| AREA | Puts a coloured box with a title around them |
| MAKE CHIP | Turns them into a chip of their own |

## Wires

- **Connect several pins at once:** hold **Shift** and click the first and the last pin. Then drag from one of them to where it should go, and the others follow in order.
- **One thick wire instead of eight thin ones:** right-click a chip and choose **Fold pins**. [More about this](wide-pins.md)
- **Wires with square corners keep them** when you move the parts at their ends.
- **Tidy** looks for paths with few corners and crossings that go around chips. Right-click a wire to do this for just that one. It never happens by itself.

## Chips from parts, and parts from chips

![The menu for making a chip from the selected parts](images/make-chip.png)

**MAKE CHIP** replaces the selected parts with a new chip that has them inside. It gets a pin for every wire that went in or out, named after what it's connected to, and those wires stay connected.

**Unpack** (right-click a chip) does the opposite: it replaces the chip with the parts that are inside of it, and moves everything else out of the way. The chip itself stays in your library.

## Moving around

- **Drag with the right mouse button** to move the view. A right-click without moving still opens the menu.
- The **middle mouse button**, or **Alt** and the left button, move it too.
- **A mouse wheel** zooms, towards the mouse.
- **On a touchpad**, two fingers move the view in every direction, and a pinch zooms. This is **Scrolling: Automatic** in **Preferences > MOVING AROUND**, the choice you start with: it tells a touchpad from a wheel by the small, smooth steps a touchpad makes. **Zooms** or **Moves** make scrolling always do that instead. **Ctrl**+scroll always zooms, and scrolling sideways always moves sideways.
- **Smooth movement**: zooming and moving by scrolling glide there in about a tenth of a second. Turn it off on the same page if you'd rather the view jumps.
- The same page has a **speed** for zooming, scrolling, drag-zooming and following the edge, and **Invert scrolling**. [All the preferences](preferences.md)
- When you drag a wire, parts or a selection box to the **edge of the screen**, the view follows.

## Touchscreens

Everything works with your fingers too, on a laptop or tablet with a touchscreen:

| Do this | And this happens |
|---|---|
| Tap | A click: place a part, start or end a wire, switch an input, press a button. |
| Drag one finger on empty space | Moves the view. |
| Drag one finger on a part | Moves the part, like dragging it with the mouse. |
| Press and hold | A ring fills up, then the right-click menu opens. |
| Press and hold on empty space, then drag | A selection box. |
| Two fingers | Pinch to zoom, and move them together to move the view. Over a menu or the parts panel, they scroll it. |

After a tap, nothing stays highlighted under where your finger was. If you use a mouse and a touchscreen together, the mouse takes over again as soon as it moves.

## The gates bar

![The gates bar at the bottom of the board](images/gates-bar.png)

Along the bottom of the board is a bar with the seven simple gates: **NAND, AND, OR, XOR, NOR, XNOR and NOT**. Click one, then click on the board to place it. Hold **Shift** to place more than one.

- Each button places **your own chip** for that gate. That's the chip with the gate's name, if it works like that gate. If it doesn't, or there's no chip with that name, it's the chip with the shortest name that does (with two inputs, or one for NOT). Point at a button to see which chip it is, if its name is different.
- A gate that you haven't made yet is **grey**. Point at it to see how to get it: make a chip that works like it, and it shows up by itself. In a new project, only NAND is there.
- **▼** folds the bar to a small **GATES ▲** tab at the bottom left, which brings it back. **Preferences > EDITING > Gates bar** hides it altogether.
- The bar can't be changed, and has no gates with more than two inputs. Those are in the **Gates** folder, with all the others.

### Gates only in the Gates folder

Since there's a bar for them, the seven gates are kept only in the **Gates** folder (and folders inside it), and on a bar called **Gates**. The first time you open a project with 1.13.0 or newer, they're taken out of every other folder and bar, such as MPU. Before that, a copy of the project is made in a folder called "Backup before the gates tidy" and the date, next to the Projects folder, and a message tells you where. If the project has no Gates folder, one is made with them.

This happens only once for each project: you can put a gate back anywhere you like afterwards, and it stays there. Nothing is deleted: the chips themselves stay in your library.

## Opening a chip

![A latch opened from the board it's on, with the bar for VIEW, EDIT and BACK](images/open-page.png)

Right-click a chip of your own on the board and choose **Open**. It gets a page of its own, without the tabs, so that you can try it out and change it by itself:

- **It starts from what it's doing right now**: its inputs, and what it remembers (flip-flops, registers, RAM, the clock). From then on it runs by itself. The board waits, and is just as it was when you come back.
- The bar at the top shows where you are, such as *MPU Board › 8-bit MPU › ALU*, with **VIEW | EDIT** and **BACK** at the right. The simulation bar (pause, step, speed) stays.
- **VIEW** (where it starts): switch its inputs, press its buttons, turn its dials. It can't be changed, and the parts panel and gates bar are hidden. **Escape** is BACK.
- **EDIT**: the parts panel and gates bar come back and you can change anything. **SAVE** shows up after the first change, and saves the chip with the same name (**Ctrl+S** too). Every copy of the chip gets the change, wherever it's used.
- **Before saving a change that reaches the chips it's used in**, such as a pin that's removed, renamed, gets a different number of bits, or a new one, a notice lists what will change and where (for example "Pin R removed: 1 wire goes, in Latch board"), and chips whose saved answers would stop matching. **CONTINUE** saves, **CANCEL** goes back to editing.

![The notice before saving a change that reaches other chips](images/save-notice.png)

- **VIEW** or **BACK** with unsaved changes asks first: SAVE, DON'T SAVE or CANCEL. Quitting asks about them too.
- **Open** works on the page too, for a chip inside it: each level gets its own page, and **BACK** goes up one.
- On a page there are no tabs, so the keys for tabs (Ctrl+Tab, Ctrl+W) and new chips do nothing. **OPEN IN TAB** is the old way of opening a chip: it gets a tab, and starts from nothing.

## Looking inside a chip

Right-click a chip and choose **View** to look inside it while it's running, as part of the board: what you see inside is what the chip on the board is doing. The bar at the top says *Looking inside: Latch*, with **Back** (or **Escape**) to come out. **Zoom into chips** (Preferences > EDITING) does the same when you scroll in on a chip.

- It only looks: the inputs inside come from the board, and nothing can be changed. To switch its inputs or change it, **Open** it instead. (Before 1.14.0, VIEW had an Edit button and could hold inputs; OPEN now does both.)
- **Right-click** works there too, with everything that doesn't change the chip: PINOUT, VIEW (to look deeper), RECORD, TRACE, and SHOW CONTENTS for a ROM.

## Notes and areas

![An area around some gates, with a note below](images/notes.png)

Right-click an empty spot and choose **Note** or **Area**. An area takes everything inside along when you move it by its title. Drag the edges to change the size.

## Finding your way around large chips

- **Minimap:** whenever a chip doesn't fit on the screen, there's a small map of it in the corner. Click it to go there. **M** hides it.
- **Ctrl+Shift+F** finds parts, pins, wires and notes in the open chip by name, and moves to them.
- **Ctrl+R** shows the whole chip.
