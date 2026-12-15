# Two-way pins

A regular pin only goes one way: IN pins receive, OUT pins send. An **I/O pin** does both, so a chip can send a value out and read one in through the same pin. Real processors and memory chips use this for their data pins: everything shares one set of wires, and only one chip sends at a time.

![Inside a chip with an I/O pin](images/io-inside.png)

## Building a chip with an I/O pin

1. Take **I/O-1**, **I/O-4** or **I/O-8** from the IN/OUT folder.
2. To send, connect a **3-STATE BUFFER** to the pin. While its ENABLE is 1, the chip sends. While ENABLE is 0, the chip lets go of the wire, so that another chip can use it.
3. To receive, connect a wire from the pin to whatever needs the value. It always carries what's on the wire, no matter who sent it.

A 3-STATE BUFFER handles one bit. For I/O-8, use an 8-1BIT, eight buffers that share one ENABLE, and a 1-8BIT.

## Testing it

| Click | What it does |
| --- | --- |
| The light of an I/O-1 | Sends 1, then 0, then stops sending |
| A light of an I/O-4 or I/O-8 | Starts sending, then switches that bit |
| The arrow | Starts or stops sending |

The arrow points away from the light while you're sending, and towards the light while the pin is listening. The light shows the value on the wire, and is black when nobody is sending.

Right-click the pin for its label, number and colour, or choose **Flip** to make it face the other way. This also decides whether it starts out on the left or the right of the finished chip, where you can drag it to any side in the Customize screen.

## Sharing a wire

![Three chips sharing an 8-bit data bus](images/io-shared.png)

Connect the I/O pins of several chips with one wire or bus, and turn on only one buffer at a time.

- If **nobody** is sending, the wire is black, and gates connected to it read it as 0.
- If **two chips send different values**, the result is random. In a real circuit, this could damage the chips.