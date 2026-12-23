# Building and changing circuits

Everything here can be undone with **Ctrl+Z**. All of the keys can be changed under **Preferences > KEYBOARD > CHANGE KEYS**.

## Several chips at once

![Three open chips with a tab for each](images/tabs.png)

Every chip that you open from the library gets its own **tab** at the top. A dot means that it has unsaved changes. The tab bar is always there, so you can always see which chip you're editing, and **+ New chip** at its end starts an empty one.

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
- **Scrolling** zooms. With a touchpad, choose **Scrolling: Moves** in **Preferences > MOVING AROUND**: then two fingers move the view, and a pinch or **Ctrl**+scroll zooms. Scrolling sideways always moves sideways.
- The same page has a **speed** for zooming, scrolling, drag-zooming and following the edge, and **Invert scrolling**. [All the preferences](preferences.md)
- When you drag a wire, parts or a selection box to the **edge of the screen**, the view follows.

## Looking inside a chip

![Holding an input of a 1-bit adder while looking inside it](images/view-held.png)

Right-click a chip and choose **View** to look inside while it's running.

- **Click an input's light** to hold it on, then off, and a third time to give it back to the outer chip. Held inputs have an orange ring, and only this one chip on the board gets the held value. With a wide input, a click changes one bit, and a right-click lets go of it. Leaving the chip lets go of everything.
- **Right-click** works there too, with everything that doesn't change the chip: PINOUT, VIEW (to look deeper), and SHOW CONTENTS for a ROM.
- **Edit** at the top lets you change the chip there, with its real inputs still coming from outside. **Save** changes every copy of that chip, and **Back** without saving throws the changes away.

## Notes and areas

![An area around some gates, with a note below](images/notes.png)

Right-click an empty spot and choose **Note** or **Area**. An area takes everything inside along when you move it by its title. Drag the edges to change the size.

## Finding your way around large chips

- **Minimap:** whenever a chip doesn't fit on the screen, there's a small map of it in the corner. Click it to go there. **M** hides it.
- **Ctrl+Shift+F** finds parts, pins, wires and notes in the open chip by name, and moves to them.
- **Ctrl+R** shows the whole chip.
