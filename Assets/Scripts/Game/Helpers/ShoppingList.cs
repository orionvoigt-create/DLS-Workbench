using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using DLS.Description;
using DLS.SaveSystem;
using DLS.Simulation;

namespace DLS.Game
{
	// SHOPPING LIST: the real parts (74HC chips on a 5 V supply) that a chip can be built from, where they go on breadboards, and every wire.
	// The chip is followed down into the chips inside it until something is a real part (see RealParts and FlatNetlist).
	public static class ShoppingList
	{
		public const string FolderName = "Shopping Lists";
		const int Open = -1, High = -2, Low = -3; // (special nets: not connected, +5 V, ground)
		const int SlotsPerBoard = 7, ColumnsPerSlot = 9, FirstColumn = 2;
		static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

		// ---- What's in a plan ----

		public class Item
		{
			public string Part, Purpose, Note;
			public int Count;
		}

		public class Package
		{
			public string Name; // U1, U2...
			public string Part;
			public int Board, Column, Pins; // (pin 1 is in row e of the first column)
			public readonly List<string> Wiring = new();
			internal PartType Type;
			internal Unit[] Units;
			internal readonly Dictionary<int, int> holesUsed = new();
		}

		public class Rom
		{
			public string Title;
			public uint[] Bytes;
		}

		public class Plan
		{
			public string ChipName;
			public readonly List<Item> Items = new();
			public readonly List<Package> Packages = new();
			public readonly List<string> LeftOut = new();
			public readonly List<string> Notes = new();
			public readonly List<string> IoWiring = new();
			public readonly List<Rom> Roms = new();
			public int Boards;
		}

		// ---- Real parts ----

		internal class PartType
		{
			public string Name, Purpose, UnitWord = "gate";
			public int Pins = 14, Vcc = 14, Gnd = 7;
			public int[][] UnitIn, UnitOut; // pin numbers of each unit's inputs and outputs
			public int[] TieHigh = Array.Empty<int>(), TieLow = Array.Empty<int>(); // pins that always go to +5 V or ground
			public int[] UnusedHigh = Array.Empty<int>(); // inputs that go to +5 V rather than ground when they're not used (PRE and CLR)
			public bool PairsShareSecondInput; // (the enable of a 74HC75 is shared by latches 1 and 2, and by 3 and 4)
			public int Slots => Pins > 16 ? 2 : 1;
		}

		static readonly int[][] quadIn = { new[] { 1, 2 }, new[] { 4, 5 }, new[] { 9, 10 }, new[] { 12, 13 } };
		static readonly int[][] quadOut = { new[] { 3 }, new[] { 6 }, new[] { 8 }, new[] { 11 } };
		static readonly int[][] tripleIn = { new[] { 1, 2, 13 }, new[] { 3, 4, 5 }, new[] { 9, 10, 11 } };
		static readonly int[][] tripleOut = { new[] { 12 }, new[] { 6 }, new[] { 8 } };
		static readonly int[][] dualIn = { new[] { 1, 2, 4, 5 }, new[] { 9, 10, 12, 13 } };
		static readonly int[][] dualOut = { new[] { 6 }, new[] { 8 } };

		static readonly PartType HC00 = new() { Name = "74HC00", Purpose = "4 NAND gates (2 inputs)", UnitIn = quadIn, UnitOut = quadOut };
		static readonly PartType HC08 = new() { Name = "74HC08", Purpose = "4 AND gates (2 inputs)", UnitIn = quadIn, UnitOut = quadOut };
		static readonly PartType HC32 = new() { Name = "74HC32", Purpose = "4 OR gates (2 inputs)", UnitIn = quadIn, UnitOut = quadOut };
		static readonly PartType HC86 = new() { Name = "74HC86", Purpose = "4 XOR gates", UnitIn = quadIn, UnitOut = quadOut };
		static readonly PartType HC02 = new() { Name = "74HC02", Purpose = "4 NOR gates (2 inputs)", UnitIn = new[] { new[] { 2, 3 }, new[] { 5, 6 }, new[] { 8, 9 }, new[] { 11, 12 } }, UnitOut = new[] { new[] { 1 }, new[] { 4 }, new[] { 10 }, new[] { 13 } } };
		static readonly PartType HC7266 = new() { Name = "74HC7266", Purpose = "4 XNOR gates", UnitIn = new[] { new[] { 1, 2 }, new[] { 5, 6 }, new[] { 8, 9 }, new[] { 12, 13 } }, UnitOut = new[] { new[] { 3 }, new[] { 4 }, new[] { 10 }, new[] { 11 } } };
		static readonly PartType HC04 = new() { Name = "74HC04", Purpose = "6 NOT gates", UnitIn = new[] { new[] { 1 }, new[] { 3 }, new[] { 5 }, new[] { 9 }, new[] { 11 }, new[] { 13 } }, UnitOut = new[] { new[] { 2 }, new[] { 4 }, new[] { 6 }, new[] { 8 }, new[] { 10 }, new[] { 12 } } };
		static readonly PartType HC11 = new() { Name = "74HC11", Purpose = "3 AND gates (3 inputs)", UnitIn = tripleIn, UnitOut = tripleOut };
		static readonly PartType HC10 = new() { Name = "74HC10", Purpose = "3 NAND gates (3 inputs)", UnitIn = tripleIn, UnitOut = tripleOut };
		static readonly PartType HC27 = new() { Name = "74HC27", Purpose = "3 NOR gates (3 inputs)", UnitIn = tripleIn, UnitOut = tripleOut };
		static readonly PartType HC4075 = new() { Name = "74HC4075", Purpose = "3 OR gates (3 inputs)", UnitIn = new[] { new[] { 3, 4, 5 }, new[] { 1, 2, 8 }, new[] { 11, 12, 13 } }, UnitOut = new[] { new[] { 6 }, new[] { 9 }, new[] { 10 } } };
		static readonly PartType HC21 = new() { Name = "74HC21", Purpose = "2 AND gates (4 inputs)", UnitIn = dualIn, UnitOut = dualOut };
		static readonly PartType HC20 = new() { Name = "74HC20", Purpose = "2 NAND gates (4 inputs)", UnitIn = dualIn, UnitOut = dualOut };
		static readonly PartType HC4002 = new() { Name = "74HC4002", Purpose = "2 NOR gates (4 inputs)", UnitIn = new[] { new[] { 2, 3, 4, 5 }, new[] { 9, 10, 11, 12 } }, UnitOut = new[] { new[] { 1 }, new[] { 13 } } };
		static readonly PartType HC30 = new() { Name = "74HC30", Purpose = "1 NAND gate (8 inputs)", UnitIn = new[] { new[] { 1, 2, 3, 4, 5, 6, 11, 12 } }, UnitOut = new[] { new[] { 8 } } };

		// (inputs D, CLK, PRE, CLR; outputs Q, QN)
		static readonly PartType HC74 = new()
		{
			Name = "74HC74", Purpose = "2 D flip-flops", UnitWord = "flip-flop",
			UnitIn = new[] { new[] { 2, 3, 4, 1 }, new[] { 12, 11, 10, 13 } }, UnitOut = new[] { new[] { 5, 6 }, new[] { 9, 8 } }, UnusedHigh = new[] { 4, 1, 10, 13 }
		};

		// (inputs D, E; outputs Q, QN)
		static readonly PartType HC75 = new()
		{
			Name = "74HC75", Purpose = "4 D latches", UnitWord = "latch", Pins = 16, Vcc = 5, Gnd = 12, PairsShareSecondInput = true,
			UnitIn = new[] { new[] { 2, 13 }, new[] { 3, 13 }, new[] { 6, 4 }, new[] { 7, 4 } }, UnitOut = new[] { new[] { 16, 1 }, new[] { 15, 14 }, new[] { 10, 11 }, new[] { 9, 8 } }
		};

		// (inputs A, OE)
		static readonly PartType HC126 = new() { Name = "74HC126", Purpose = "4 3-state buffers", UnitWord = "buffer", UnitIn = new[] { new[] { 2, 1 }, new[] { 5, 4 }, new[] { 9, 10 }, new[] { 12, 13 } }, UnitOut = quadOut };

		// (inputs A, B, C, D; outputs a to g)
		static readonly PartType HC4511 = new()
		{
			Name = "74HC4511", Purpose = "7-segment driver (0 to 9)", UnitWord = "driver", Pins = 16, Vcc = 16, Gnd = 8, TieHigh = new[] { 3, 4 }, TieLow = new[] { 5 },
			UnitIn = new[] { new[] { 7, 1, 2, 6 } }, UnitOut = new[] { new[] { 13, 12, 11, 10, 9, 15, 14 } }
		};

		// (inputs A0 to A14, WE, OE; outputs IO0 to IO7)
		static readonly PartType SRAM62256 = new()
		{
			Name = "62256", Purpose = "RAM, 32K × 8", UnitWord = "RAM", Pins = 28, Vcc = 28, Gnd = 14, TieLow = new[] { 20 },
			UnitIn = new[] { new[] { 10, 9, 8, 7, 6, 5, 4, 3, 25, 24, 21, 23, 2, 26, 1, 27, 22 } }, UnitOut = new[] { new[] { 11, 12, 13, 15, 16, 17, 18, 19 } }
		};

		// (inputs A0 to A12; outputs IO0 to IO7)
		static readonly PartType EEPROM28C64 = new()
		{
			Name = "AT28C64", Purpose = "EEPROM, 8K × 8 (holds a ROM's contents)", UnitWord = "EEPROM", Pins = 28, Vcc = 28, Gnd = 14, TieLow = new[] { 20, 22 }, TieHigh = new[] { 27 },
			UnitIn = new[] { new[] { 10, 9, 8, 7, 6, 5, 4, 3, 25, 24, 21, 23, 2 } }, UnitOut = new[] { new[] { 11, 12, 13, 15, 16, 17, 18, 19 } }
		};

		static readonly PartType NE555 = new()
		{
			Name = "NE555", Purpose = "Timer, for CLOCK", UnitWord = "timer", Pins = 8, Vcc = 8, Gnd = 1, TieHigh = new[] { 4 },
			UnitIn = new[] { Array.Empty<int>() }, UnitOut = new[] { new[] { 3 } }
		};

		static readonly Dictionary<(ChipShape, int), PartType> gateParts = new()
		{
			{ (ChipShape.Not, 1), HC04 },
			{ (ChipShape.And, 2), HC08 }, { (ChipShape.And, 3), HC11 }, { (ChipShape.And, 4), HC21 },
			{ (ChipShape.Nand, 2), HC00 }, { (ChipShape.Nand, 3), HC10 }, { (ChipShape.Nand, 4), HC20 }, { (ChipShape.Nand, 8), HC30 },
			{ (ChipShape.Or, 2), HC32 }, { (ChipShape.Or, 3), HC4075 },
			{ (ChipShape.Nor, 2), HC02 }, { (ChipShape.Nor, 3), HC27 }, { (ChipShape.Nor, 4), HC4002 },
			{ (ChipShape.Xor, 2), HC86 }, { (ChipShape.Xnor, 2), HC7266 }
		};

		internal class Unit
		{
			public PartType Type;
			public int[] In, Out;
			public string Source;
		}

		// Switches, buttons, LEDs and displays, which go at the edge of the board
		class IoEnd
		{
			public int Net;
			public string Label;
			public bool Drives;
		}

		// ---- Making the plan ----

		public static Plan Make(Project project, ChipDescription chip)
		{
			Builder b = new(project, chip);
			return b.Make();
		}

		class Builder
		{
			readonly Project project;
			readonly ChipDescription chip;
			readonly Plan plan = new();
			readonly List<Unit> units = new();
			readonly List<IoEnd> io = new();
			readonly Dictionary<int, int> constants = new(); // (nets driven by ALWAYS 1 or ALWAYS 0)
			readonly Dictionary<int, int> alias = new(); // (nets that are the same as another one)
			readonly Dictionary<string, int> leftOut = new();
			readonly Dictionary<string, string> leftOutReasons = new();
			readonly HashSet<string> notes = new();
			readonly List<(string part, string purpose, int count)> extras = new();
			readonly List<(Unit unit, string title, uint[] bytes)> roms = new();
			readonly List<(Unit unit, double hertz)> clocks = new();
			int netCount;
			int switches, buttons, leds, sevenSegs;

			public Builder(Project project, ChipDescription chip)
			{
				this.project = project;
				this.chip = chip;
				plan.ChipName = chip.Name;
			}

			int NewNet() => netCount++;

			int Net(int n)
			{
				while (alias.TryGetValue(n, out int other)) n = other;
				return constants.TryGetValue(n, out int c) ? c : n;
			}

			Unit Add(PartType type, int[] ins, int[] outs, string source)
			{
				Unit unit = new() { Type = type, In = ins, Out = outs, Source = source };
				units.Add(unit);
				return unit;
			}

			void LeaveOut(string name, string reason)
			{
				leftOut[name] = leftOut.TryGetValue(name, out int n) ? n + 1 : 1;
				leftOutReasons[name] = reason;
			}

			public Plan Make()
			{
				ChipLibrary library = project.chipLibrary;
				FlatNetlist net = FlatNetlist.Build(chip, library);
				netCount = net.NetCount;

				// Constants first, since anything can use them
				foreach (FlatNetlist.Part part in net.Parts.Where(p => p.Leaf.Kind == LeafKind.Builtin && p.Chip.ChipType is ChipType.Constant_0 or ChipType.Constant_1))
				{
					constants[part.Outputs[0][0]] = part.Chip.ChipType == ChipType.Constant_1 ? High : Low;
				}

				// The chip's own pins: switches and LEDs
				for (int p = 0; p < chip.InputPins.Length; p++) AddSwitches(net.TopInputs[p], PlainName(chip.InputPins[p].Name), "Switch");
				for (int p = 0; p < chip.OutputPins.Length; p++) AddLeds(net.TopOutputs[p], PlainName(chip.OutputPins[p].Name));

				foreach (FlatNetlist.Part part in net.Parts) AddPart(part);

				Place();
				Wire();
				List();
				return plan;
			}

			// ---- Parts ----

			void AddPart(FlatNetlist.Part part)
			{
				RealParts.Leaf leaf = part.Leaf;
				int[] ins = part.Inputs.Select(p => p.Length > 0 ? p[0] : Open).ToArray();
				switch (leaf.Kind)
				{
					case LeafKind.Gate:
						AddGate(leaf.Gate, ins, part.Outputs[0][0], part.Path);
						return;
					case LeafKind.DFlipFlop:
					{
						int FlipFlopInput(string role)
						{
							int index = Array.IndexOf(leaf.InputRoles, role);
							return index >= 0 ? ins[index] : High; // (no PRE or CLR: they stay off, which is +5 V)
						}

						Add(HC74, new[] { FlipFlopInput("D"), FlipFlopInput("CLK"), FlipFlopInput("PRE"), FlipFlopInput("CLR") }, Outputs(part, leaf), part.Path);
						return;
					}
					case LeafKind.DLatch:
					{
						Add(HC75, new[] { ins[Array.IndexOf(leaf.InputRoles, "D")], ins[Array.IndexOf(leaf.InputRoles, "EN")] }, Outputs(part, leaf), part.Path);
						return;
					}
				}

				AddBuiltin(part);
			}

			static int[] Outputs(FlatNetlist.Part part, RealParts.Leaf leaf)
			{
				int q = Array.IndexOf(leaf.OutputRoles, "Q"), qn = Array.IndexOf(leaf.OutputRoles, "QN");
				return new[] { q >= 0 ? part.Outputs[q][0] : Open, qn >= 0 ? part.Outputs[qn][0] : Open };
			}

			// Gates wider than a real part are made from 2-input gates
			void AddGate(ChipShape shape, int[] ins, int output, string source)
			{
				if (ins.Length == 1 && shape is not ChipShape.Not)
				{
					if (shape is ChipShape.Nand or ChipShape.Nor or ChipShape.Xnor) shape = ChipShape.Not;
					else
					{
						alias[output] = ins[0];
						return;
					}
				}

				if (gateParts.TryGetValue((shape, ins.Length), out PartType type))
				{
					Add(type, ins, new[] { output }, source);
					return;
				}

				PartType inner = shape is ChipShape.And or ChipShape.Nand ? HC08 : shape is ChipShape.Or or ChipShape.Nor ? HC32 : HC86;
				List<int> signals = ins.ToList();
				while (signals.Count > 2)
				{
					List<int> next = new();
					for (int i = 0; i + 1 < signals.Count; i += 2)
					{
						int n = NewNet();
						Add(inner, new[] { signals[i], signals[i + 1] }, new[] { n }, source);
						next.Add(n);
					}

					if (signals.Count % 2 == 1) next.Add(signals[^1]);
					signals = next;
				}

				Add(gateParts[(shape, 2)], signals.ToArray(), new[] { output }, source);
			}

			void AddBuiltin(FlatNetlist.Part part)
			{
				ChipDescription desc = part.Chip;
				string name = PlainName(desc.Name);
				int[] Bits(int pin) => part.Inputs[pin];
				int[] OutBits(int pin) => part.Outputs[pin];

				switch (desc.ChipType)
				{
					case ChipType.Nand:
						Add(HC00, new[] { Bits(0)[0], Bits(1)[0] }, new[] { OutBits(0)[0] }, part.Path);
						break;
					case ChipType.TriStateBuffer:
						for (int b = 0; b < Bits(0).Length; b++) Add(HC126, new[] { Bits(0)[b], Bits(1)[0] }, new[] { OutBits(0)[b] }, part.Path);
						break;
					case ChipType.Constant_0 or ChipType.Constant_1:
						break;
					case ChipType.Clock:
					{
						uint own = part.InternalData is { Length: > 0 } ? part.InternalData[0] : 0;
						double hertz = own > 0 ? ClockSpeed.ToHertz(own) : project.targetTicksPerSecond / (2.0 * Math.Max(1, project.stepsPerClockTransition));
						clocks.Add((Add(NE555, Array.Empty<int>(), new[] { OutBits(0)[0] }, part.Path), hertz));
						break;
					}
					case ChipType.Rom_256x16:
					{
						uint[] data = part.InternalData ?? new uint[256];
						int[] address = Bits(0).Concat(Enumerable.Repeat(Low, 5)).ToArray();
						Unit low = Add(EEPROM28C64, address, OutBits(1), part.Path);
						Unit high = Add(EEPROM28C64, address.ToArray(), OutBits(0), part.Path);
						roms.Add((low, $"{part.Path}: OUT A (the low 8 bits)", data.Select(d => d & 0xFF).ToArray()));
						roms.Add((high, $"{part.Path}: OUT B (the high 8 bits)", data.Select(d => (d >> 8) & 0xFF).ToArray()));
						notes.Add("Each ROM is two AT28C64 EEPROMs; write the contents below into them with an EEPROM programmer first.");
						break;
					}
					case ChipType.Ram:
					{
						int bits = desc.OutputPins.Length, addressBits = desc.InputPins.Length - bits - 2;
						if (addressBits > 15)
						{
							LeaveOut(name, "it has more rows than a 62256 RAM (32K)");
							break;
						}

						// (pins start with the highest bit)
						int[] data = Enumerable.Range(0, bits).Select(i => Bits(bits - 1 - i)[0]).ToArray();
						int[] address = Enumerable.Range(0, addressBits).Select(i => Bits(bits + addressBits - 1 - i)[0]).ToArray();
						int[] q = Enumerable.Range(0, bits).Select(i => OutBits(bits - 1 - i)[0]).ToArray();
						AddRam(address, data, q, Bits(bits + addressBits)[0], Bits(bits + addressBits + 1)[0], part.Path);
						break;
					}
					case ChipType.dev_Ram_8Bit:
						AddRam(Bits(0), Bits(1), OutBits(0), Bits(2)[0], Bits(4)[0], part.Path);
						notes.Add($"{name}: RESET isn't wired, since a 62256 can't be cleared all at once.");
						break;
					case ChipType.Button:
						buttons++;
						io.Add(new IoEnd { Net = OutBits(0)[0], Label = $"Push button ({part.Path})", Drives = true });
						break;
					case ChipType.Key:
						buttons++;
						io.Add(new IoEnd { Net = OutBits(0)[0], Label = $"Push button for the key ({part.Path})", Drives = true });
						notes.Add("A KEY becomes a push button.");
						break;
					case ChipType.Switches:
						AddSwitches(OutBits(0), part.Path, "Switch");
						break;
					case ChipType.DisplayLED:
						AddLeds(Bits(0), part.Path);
						break;
					case ChipType.LedBar:
						AddLeds(Bits(0), part.Path);
						break;
					case ChipType.SevenSegmentDisplay:
					{
						sevenSegs++;
						string display = $"7-segment display {sevenSegs}";
						for (int s = 0; s < 8; s++) io.Add(new IoEnd { Net = Bits(s)[0], Label = $"{display} segment {(s == 7 ? "DP" : ((char)('a' + s)).ToString())} (through a 330 Ω resistor)" });
						break;
					}
					case ChipType.HexDisplay:
					{
						// Two digits, each a 74HC4511 and a display
						for (int digit = 1; digit >= 0; digit--)
						{
							sevenSegs++;
							string display = $"7-segment display {sevenSegs}";
							int[] segments = Enumerable.Range(0, 7).Select(_ => NewNet()).ToArray();
							Add(HC4511, Bits(0).Skip(digit * 4).Take(4).ToArray(), segments, part.Path + (digit == 1 ? " (left digit)" : " (right digit)"));
							for (int s = 0; s < 7; s++) io.Add(new IoEnd { Net = segments[s], Label = $"{display} segment {(char)('a' + s)} (through a 330 Ω resistor)" });
						}

						notes.Add("A HEX DISPLAY becomes two 7-segment displays with a 74HC4511 each, which show 0 to 9 only (A to F stay dark).");
						break;
					}
					case ChipType.Buzzer:
						extras.Add(("Buzzer (5 V, active)", "BUZZER", 1));
						io.Add(new IoEnd { Net = Bits(1)[3], Label = $"Buzzer + ({part.Path}; − to ground)" });
						notes.Add("The buzzer sounds while the highest bit of VOLUME is on, always at its own pitch.");
						break;
					case ChipType.Pulse:
						LeaveOut(name, "no simple real part (an NE555 as a one-shot can stand in)");
						break;
					case ChipType.Dial:
						LeaveOut(name, "it's turned with the mouse; a real one would be a rotary encoder with more logic");
						break;
					case ChipType.NumberPad:
						LeaveOut(name, "a real keypad needs logic that scans its keys");
						break;
					case ChipType.Dice:
						LeaveOut(name, "it makes random numbers, and there's no simple real part for that");
						break;
					case ChipType.TextScreen:
						LeaveOut(name, "it shows 20 lines of 40 letters, which needs a display with its own controller");
						break;
					case ChipType.DisplayRGB or ChipType.DisplayDot:
						LeaveOut(name, "a screen of pixels needs a display with its own controller");
						break;
					default:
						LeaveOut(name, "no simple real part");
						break;
				}
			}

			// A 62256 for every 8 bits; it writes while WE (from a NAND of WRITE and CLOCK) is off, and its data goes in through 3-state buffers
			void AddRam(int[] address, int[] data, int[] q, int write, int clock, string source)
			{
				int notWriting = NewNet(), writing = NewNet();
				Add(HC00, new[] { write, clock }, new[] { notWriting }, source + " (write)");
				Add(HC00, new[] { notWriting, notWriting }, new[] { writing }, source + " (write)");
				int[] pins = Enumerable.Range(0, 15).Select(i => i < address.Length ? address[i] : Low).ToArray();

				for (int first = 0; first < data.Length; first += 8)
				{
					int[] outs = Enumerable.Range(first, 8).Select(i => i < q.Length ? q[i] : Open).ToArray();
					Add(SRAM62256, pins.Append(notWriting).Append(writing).ToArray(), outs, source);
					for (int i = first; i < Math.Min(first + 8, data.Length); i++) Add(HC126, new[] { data[i], writing }, new[] { q[i] }, source + " (data in)");
				}

				notes.Add("A RAM is written while WRITE and CLOCK are both on (the game writes when CLOCK turns on), so change the address and data only while CLOCK is off.");
			}

			void AddSwitches(int[] bits, string name, string kind)
			{
				for (int b = 0; b < bits.Length; b++)
				{
					switches++;
					io.Add(new IoEnd { Net = bits[b], Label = $"{kind} {name}{(bits.Length > 1 ? " bit " + b : "")}", Drives = true });
				}
			}

			void AddLeds(int[] bits, string name)
			{
				for (int b = 0; b < bits.Length; b++)
				{
					leds++;
					io.Add(new IoEnd { Net = bits[b], Label = $"LED {name}{(bits.Length > 1 ? " bit " + b : "")} (through a 330 Ω resistor)" });
				}
			}

			// ---- Placing ----

			// Units go into chips in the order they were found, so that the gates of one chip of yours tend to share a real chip
			void Place()
			{
				Dictionary<PartType, List<Package>> open = new();
				foreach (Unit unit in units)
				{
					if (!open.TryGetValue(unit.Type, out List<Package> packages)) open[unit.Type] = packages = new List<Package>();
					Package package = null;
					int slot = -1;
					foreach (Package p in packages)
					{
						slot = FreeUnit(p, unit);
						if (slot >= 0)
						{
							package = p;
							break;
						}
					}

					if (package == null)
					{
						package = new Package { Name = "U" + (plan.Packages.Count + 1), Part = unit.Type.Name, Pins = unit.Type.Pins, Type = unit.Type, Units = new Unit[unit.Type.UnitIn.Length] };
						plan.Packages.Add(package);
						packages.Add(package);
						slot = FreeUnit(package, unit);
					}

					package.Units[slot] = unit;
				}

				// Seven chips side by side along the middle of each board (bigger ones take two places)
				int board = 1, place = 0;
				foreach (Package package in plan.Packages)
				{
					if (place + package.Type.Slots > SlotsPerBoard)
					{
						board++;
						place = 0;
					}

					package.Board = board;
					package.Column = FirstColumn + place * ColumnsPerSlot;
					place += package.Type.Slots;
				}

				plan.Boards = plan.Packages.Count == 0 ? 0 : board;
			}

			// (latches that share an enable pin must have the same enable)
			int FreeUnit(Package package, Unit unit)
			{
				for (int i = 0; i < package.Units.Length; i++)
				{
					if (package.Units[i] != null) continue;
					if (!package.Type.PairsShareSecondInput) return i;
					Unit partner = package.Units[i ^ 1];
					if (partner == null || Net(partner.In[1]) == Net(unit.In[1])) return i;
				}

				return -1;
			}

			// ---- Wiring ----

			class End
			{
				public Package Package;
				public int Pin;
				public IoEnd Io;
				public bool Drives;
			}

			void Wire()
			{
				Dictionary<int, List<End>> ends = new();

				void AddEnd(int net, End end)
				{
					net = Net(net);
					if (!ends.TryGetValue(net, out List<End> list)) ends[net] = list = new List<End>();
					list.Add(end);
				}

				foreach (Package package in plan.Packages)
				{
					PartType type = package.Type;
					package.Wiring.Add($"Pin {type.Vcc} to +5 V");
					package.Wiring.Add($"Pin {type.Gnd} to ground");
					package.Wiring.Add($"A 0.1 µF capacitor from pin {type.Vcc} to ground, close to the chip");
					foreach (int pin in type.TieHigh) package.Wiring.Add($"Pin {pin} to +5 V");
					foreach (int pin in type.TieLow) package.Wiring.Add($"Pin {pin} to ground");

					List<int> unusedHigh = new(), unusedLow = new();
					for (int u = 0; u < package.Units.Length; u++)
					{
						Unit unit = package.Units[u];
						int[] inPins = type.UnitIn[u], outPins = type.UnitOut[u];
						if (unit == null)
						{
							foreach (int pin in inPins.Distinct()) (type.UnusedHigh.Contains(pin) ? unusedHigh : unusedLow).Add(pin);
							continue;
						}

						for (int i = 0; i < inPins.Length; i++)
						{
							if (type.PairsShareSecondInput && i == 1 && (u & 1) == 1 && package.Units[u ^ 1] != null) continue; // (the shared enable is wired once)
							int n = Net(unit.In[i]);
							if (n == High) package.Wiring.Add($"Pin {inPins[i]} to +5 V");
							else if (n == Low) package.Wiring.Add($"Pin {inPins[i]} to ground");
							else if (n == Open) unusedLow.Add(inPins[i]);
							else AddEnd(n, new End { Package = package, Pin = inPins[i] });
						}

						for (int o = 0; o < outPins.Length; o++)
						{
							if (unit.Out[o] != Open) AddEnd(unit.Out[o], new End { Package = package, Pin = outPins[o], Drives = true });
						}
					}

					if (unusedHigh.Count > 0) package.Wiring.Add($"{PinList(unusedHigh)} to +5 V (not used)");
					if (unusedLow.Count > 0) package.Wiring.Add($"{PinList(unusedLow)} to ground (not used)");
				}

				foreach (IoEnd end in io)
				{
					int n = Net(end.Net);
					if (n is High or Low) plan.IoWiring.Add($"{end.Label} to {(n == High ? "+5 V" : "ground")}");
					else if (n != Open) AddEnd(n, new End { Io = end, Drives = end.Drives });
				}

				Dictionary<Package, int> order = new();
				for (int i = 0; i < plan.Packages.Count; i++) order[plan.Packages[i]] = i;

				// Each signal goes from pin to pin in a chain (so that no hole needs more than two wires): what drives it first, then the chips in order, then LEDs and displays
				foreach (List<End> list in ends.Values)
				{
					List<End> chain = list.OrderBy(e => e.Drives ? 0 : 1).ThenBy(e => e.Package == null ? 1 : 0).ThenBy(e => e.Package == null ? 0 : order[e.Package]).ThenBy(e => e.Pin).ToList();
					if (!chain.Any(e => e.Drives))
					{
						if (chain.All(e => e.Package == null)) continue;
						string first = Describe(chain[0]);
						AddLine(chain[0], $"{first} to ground (nothing drives it in the game)");
					}

					for (int i = 0; i + 1 < chain.Count; i++) AddLine(chain[i], $"{Describe(chain[i])} to {Describe(chain[i + 1])}");
				}

				foreach ((Unit unit, double hertz) in clocks) AddClockParts(unit, hertz);
			}

			void AddLine(End from, string line)
			{
				if (from.Package != null) from.Package.Wiring.Add(line);
				else plan.IoWiring.Add(line);
			}

			// "U3 pin 2 (board 1, d12)": the hole is next to the pin, in its column (a new one for each wire)
			static string Describe(End end)
			{
				if (end.Io != null) return end.Io.Label;
				Package p = end.Package;
				int half = p.Pins / 2;
				bool lowSide = end.Pin <= half;
				int column = lowSide ? p.Column + end.Pin - 1 : p.Column + p.Pins - end.Pin;
				int used = p.holesUsed.TryGetValue(end.Pin, out int n) ? n : 0;
				p.holesUsed[end.Pin] = used + 1;
				char row = lowSide ? "dcba"[Math.Min(used, 3)] : "ghij"[Math.Min(used, 3)];
				return $"{p.Name} pin {end.Pin} (board {p.Board}, {row}{column})";
			}

			static string PinList(List<int> pins)
			{
				pins = pins.Distinct().OrderBy(p => p).ToList();
				return (pins.Count == 1 ? "Pin " : "Pins ") + (pins.Count == 1 ? pins[0].ToString() : string.Join(", ", pins.Take(pins.Count - 1)) + " and " + pins[^1]);
			}

			// An NE555 that turns on and off at the clock's speed: R1 from +5 V to pin 7, R2 from pin 7 to pin 6, C from pin 6 to ground
			void AddClockParts(Unit unit, double hertz)
			{
				Package package = plan.Packages.First(p => p.Units.Contains(unit));
				(double r2, double c) = ClockValues(hertz);
				double actual = 1.44 / ((1000 + 2 * r2) * c);
				package.Wiring.Add("Pin 2 to pin 6");
				package.Wiring.Add("A 1 kΩ resistor (R1) from +5 V to pin 7");
				package.Wiring.Add($"A {Ohms(r2)} resistor (R2) from pin 7 to pin 6");
				package.Wiring.Add($"A {Farads(c)} capacitor from pin 6 to ground (− side to ground)");
				package.Wiring.Add("A 10 nF capacitor from pin 5 to ground");
				package.Wiring.Add($"This runs at about {Hertz(actual)} (CLOCK is {Hertz(hertz)})");
				extras.Add(("Resistor 1 kΩ", "R1 of the NE555", 1));
				extras.Add(($"Resistor {Ohms(r2)}", "R2 of the NE555", 1));
				extras.Add(($"Capacitor {Farads(c)}", "timing capacitor of the NE555", 1));
				extras.Add(("Capacitor 10 nF", "for pin 5 of the NE555", 1));
			}

			// ---- What to buy ----

			void List()
			{
				foreach (IGrouping<PartType, Package> group in plan.Packages.GroupBy(p => p.Type))
				{
					PartType type = group.Key;
					Package last = group.Last();
					int used = last.Units.Count(u => u != null), size = last.Units.Length;
					string note = size > 1 && used < size ? $"{used} of {size} {type.UnitWord}s used in the last one" : string.Empty;
					if (group.Count() == 1 && size > 1 && used < size) note = $"{used} of {size} {type.UnitWord}s used";
					plan.Items.Add(new Item { Part = type.Name, Purpose = type.Purpose, Count = group.Count(), Note = note });
				}

				if (switches > 0) plan.Items.Add(new Item { Part = "Slide switch", Purpose = "inputs", Count = switches, Note = "with a 10 kΩ resistor to ground on its output" });
				if (buttons > 0) plan.Items.Add(new Item { Part = "Push button", Purpose = "BUTTON and KEY", Count = buttons, Note = "with a 10 kΩ resistor to ground on its output" });
				if (leds > 0) plan.Items.Add(new Item { Part = "LED", Purpose = "outputs", Count = leds, Note = "with a 330 Ω resistor in series" });
				if (sevenSegs > 0) plan.Items.Add(new Item { Part = "7-segment display (common cathode)", Purpose = "7-SEGMENT and HEX DISPLAY", Count = sevenSegs, Note = "common pin to ground" });
				foreach (IGrouping<string, (string part, string purpose, int count)> group in extras.GroupBy(e => e.part))
				{
					plan.Items.Add(new Item { Part = group.Key, Purpose = string.Join(", ", group.Select(e => e.purpose).Distinct()), Count = group.Sum(e => e.count), Note = string.Empty });
				}

				int pullDowns = switches + buttons;
				int seriesResistors = leds + io.Count(e => e.Label.StartsWith("7-segment"));
				if (pullDowns > 0) plan.Items.Add(new Item { Part = "Resistor 10 kΩ", Purpose = "switches and buttons", Count = pullDowns, Note = string.Empty });
				if (seriesResistors > 0) plan.Items.Add(new Item { Part = "Resistor 330 Ω", Purpose = "LEDs and display segments", Count = seriesResistors, Note = string.Empty });
				if (plan.Packages.Count > 0) plan.Items.Add(new Item { Part = "Capacitor 0.1 µF", Purpose = "one next to each chip, from +5 V to ground", Count = plan.Packages.Count, Note = string.Empty });

				int wires = plan.Packages.Sum(p => p.Wiring.Count(w => w.Contains(" to "))) + plan.IoWiring.Count + plan.Boards * 4;
				plan.Items.Add(new Item { Part = "Breadboard (830 holes)", Purpose = "7 chips on each", Count = Math.Max(1, plan.Boards), Note = string.Empty });
				plan.Items.Add(new Item { Part = "Jumper wires", Purpose = "the connections below", Count = (int)Math.Ceiling(wires * 1.1 / 10) * 10, Note = "about" });
				plan.Items.Add(new Item { Part = "5 V power supply", Purpose = "a USB supply, or a 7805 regulator", Count = 1, Note = string.Empty });

				foreach (KeyValuePair<string, int> part in leftOut) plan.LeftOut.Add($"{part.Key}{(part.Value > 1 ? $" ({part.Value})" : "")}: {leftOutReasons[part.Key]}. Its pins aren't wired.");
				plan.Notes.AddRange(notes);
				foreach ((Unit unit, string title, uint[] bytes) in roms)
				{
					Package package = plan.Packages.First(p => p.Units.Contains(unit));
					plan.Roms.Add(new Rom { Title = $"{package.Name} (AT28C64): {title}", Bytes = bytes });
				}
			}
		}

		// R2 and C for an NE555 with R1 = 1 kΩ: the largest usual capacitor that needs an R2 of at least 10 kΩ, then the nearest standard resistor
		static (double r2, double c) ClockValues(double hertz)
		{
			double[] caps = { 100e-6, 10e-6, 1e-6, 100e-9, 10e-9, 1e-9 };
			double r2 = 0, c = caps[^1];
			foreach (double cap in caps)
			{
				r2 = (1.44 / (Math.Max(hertz, 1e-6) * cap) - 1000) / 2;
				c = cap;
				if (r2 >= 10e3) break;
			}

			r2 = Math.Clamp(r2, 1000, 1e6);
			double[] e12 = { 1.0, 1.2, 1.5, 1.8, 2.2, 2.7, 3.3, 3.9, 4.7, 5.6, 6.8, 8.2 };
			double decade = Math.Pow(10, Math.Floor(Math.Log10(r2)));
			double best = e12.Select(v => v * decade).Append(10 * decade).OrderBy(v => Math.Abs(Math.Log(v / r2))).First();
			return (best, c);
		}

		static string Ohms(double r) => r >= 1e6 ? (r / 1e6).ToString("0.#", Inv) + " MΩ" : r >= 1e3 ? (r / 1e3).ToString("0.#", Inv) + " kΩ" : r.ToString("0", Inv) + " Ω";
		static string Farads(double c) => c >= 1e-6 ? (c * 1e6).ToString("0.#", Inv) + " µF" : c >= 1e-9 ? (c * 1e9).ToString("0.#", Inv) + " nF" : (c * 1e12).ToString("0", Inv) + " pF";
		static string Hertz(double f) => f >= 1e6 ? (f / 1e6).ToString("0.##", Inv) + " MHz" : f >= 1e3 ? (f / 1e3).ToString("0.##", Inv) + " kHz" : f.ToString("0.##", Inv) + " Hz";

		static string PlainName(string name) => new((name ?? string.Empty).Select(c => Seb.Vis.Text.Rendering.StyledChar.Parse(c, out _)).ToArray());

		// ---- The page ----

		public static string Write(Project project, string chipName)
		{
			ChipDescription chip = project.chipLibrary.GetChipDescription(chipName);
			string folder = Path.Combine(SavePaths.GetProjectPath(project.description.ProjectName), FolderName);
			Directory.CreateDirectory(folder);
			string fileName = new(chip.Name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
			string path = Path.Combine(folder, fileName + ".html");
			File.WriteAllText(path, Html(project, chip), new UTF8Encoding(false));
			return path;
		}

		public static string Html(Project project, ChipDescription chip)
		{
			Plan plan = Make(project, chip);
			StringBuilder sb = new();
			string E(string text) => Datasheet.Escape(text);

			sb.Append("<!DOCTYPE html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n");
			sb.Append("<title>").Append(E(PlainName(chip.Name))).Append(" (shopping list)</title>\n");
			sb.Append(@"<style>
@page { size: A4; margin: 15mm; }
body { font-family: 'Segoe UI', Helvetica, Arial, sans-serif; color: #000; background: #fff; max-width: 180mm; margin: 0 auto; padding: 8mm 0; font-size: 10.5pt; }
h1 { font-size: 22pt; margin: 0 0 2pt 0; }
h2 { font-size: 12.5pt; border-bottom: 1.5px solid #000; margin: 16pt 0 6pt 0; padding-bottom: 2pt; break-after: avoid; }
h3 { font-size: 10.5pt; margin: 10pt 0 2pt 0; break-after: avoid; }
.made { color: #555; font-size: 9pt; margin: 0 0 8pt 0; }
.src { color: #555; font-size: 9pt; margin: 0 0 2pt 0; }
table { border-collapse: collapse; margin: 4pt 0; }
th, td { border: 1px solid #999; padding: 2pt 7pt; text-align: left; vertical-align: top; }
th { background: #eee; }
td.n { text-align: right; }
tr { break-inside: avoid; }
ul { margin: 2pt 0; padding-left: 18pt; }
li { margin: 1pt 0; }
pre { font-family: Consolas, 'Courier New', monospace; font-size: 9pt; margin: 2pt 0 8pt 0; }
svg { display: block; margin: 6pt 0; break-inside: avoid; }
</style>
</head>
<body>
");

			sb.Append("<h1>").Append(Datasheet.Styled(chip.Name)).Append(" &middot; shopping list</h1>\n");
			sb.Append("<p class=\"made\">DLS Workbench ").Append(Main.ModVersion).Append(" &middot; ").Append(DateTime.Now.ToString("d MMMM yyyy", Inv))
				.Append(" &middot; For 74HC chips on a 5 V supply</p>\n");

			// ---- What to buy ----
			sb.Append("<h2>What to buy</h2>\n<table>\n<tr><th>Part</th><th>What it's for</th><th>How many</th><th></th></tr>\n");
			foreach (Item item in plan.Items)
			{
				sb.Append("<tr><td>").Append(E(item.Part)).Append("</td><td>").Append(E(item.Purpose)).Append("</td><td class=\"n\">").Append(item.Count).Append("</td><td>").Append(E(item.Note ?? string.Empty)).Append("</td></tr>\n");
			}

			sb.Append("</table>\n");

			if (plan.LeftOut.Count > 0)
			{
				sb.Append("<h2>Left out</h2>\n<ul>\n");
				foreach (string line in plan.LeftOut) sb.Append("<li>").Append(E(line)).Append("</li>\n");
				sb.Append("</ul>\n");
			}

			if (plan.Notes.Count > 0)
			{
				sb.Append("<h2>Notes</h2>\n<ul>\n");
				foreach (string line in plan.Notes) sb.Append("<li>").Append(E(line)).Append("</li>\n");
				sb.Append("</ul>\n");
			}

			// ---- Breadboards ----
			if (plan.Boards > 0)
			{
				sb.Append("<h2>Breadboards</h2>\n<p>Each chip sits across the middle of the board, with pin 1 (the dot) in row e. Join the + rails of every board to +5 V and the − rails to ground.</p>\n");
				for (int board = 1; board <= plan.Boards; board++) AppendBoard(sb, plan, board);
			}

			// ---- Wiring ----
			sb.Append("<h2>Wiring</h2>\n");
			foreach (Package package in plan.Packages)
			{
				int lastColumn = package.Column + package.Pins / 2 - 1;
				sb.Append("<h3>").Append(package.Name).Append(" &middot; ").Append(E(package.Part)).Append(" (board ").Append(package.Board).Append(", columns ").Append(package.Column).Append(" to ").Append(lastColumn).Append(")</h3>\n");
				string[] sources = package.Units.Where(u => u != null).Select(u => u.Source).Distinct().ToArray();
				sb.Append("<p class=\"src\">").Append(E(string.Join(" · ", sources.Take(4)) + (sources.Length > 4 ? $" and {sources.Length - 4} more" : ""))).Append("</p>\n<ul>\n");
				foreach (string line in package.Wiring) sb.Append("<li>").Append(E(line)).Append("</li>\n");
				sb.Append("</ul>\n");
			}

			if (plan.IoWiring.Count > 0)
			{
				sb.Append("<h3>Switches, buttons, LEDs and displays</h3>\n<p class=\"src\">These go at the edge of the boards. A switch or button connects to +5 V, with a 10 kΩ resistor from its output to ground; an LED or segment goes to ground through its resistor.</p>\n<ul>\n");
				foreach (string line in plan.IoWiring) sb.Append("<li>").Append(E(line)).Append("</li>\n");
				sb.Append("</ul>\n");
			}

			// ---- ROM contents ----
			if (plan.Roms.Count > 0)
			{
				sb.Append("<h2>ROM contents</h2>\n<p>In hex, 16 bytes to a line, from address 00. Addresses from 100 on aren't used.</p>\n");
				foreach (Rom rom in plan.Roms)
				{
					sb.Append("<h3>").Append(E(rom.Title)).Append("</h3>\n<pre>");
					for (int row = 0; row < rom.Bytes.Length; row += 16)
					{
						sb.Append(row.ToString("X2", Inv)).Append(':');
						for (int i = row; i < Math.Min(row + 16, rom.Bytes.Length); i++) sb.Append(' ').Append(rom.Bytes[i].ToString("X2", Inv));
						sb.Append('\n');
					}

					sb.Append("</pre>\n");
				}
			}

			sb.Append("</body>\n</html>\n");
			return sb.ToString();
		}

		// A board from above: 63 columns, rows j to f, the middle, rows e to a, and a rail at the top and bottom
		static void AppendBoard(StringBuilder sb, Plan plan, int board)
		{
			const float step = 10, left = 20, top = 30;
			float width = left * 2 + step * 63, height = top * 2 + step * 11 + 20;
			sb.Append($"<svg width=\"{width.ToString(Inv)}\" height=\"{height.ToString(Inv)}\" viewBox=\"0 0 {width.ToString(Inv)} {height.ToString(Inv)}\" font-family=\"Segoe UI, Helvetica, Arial, sans-serif\">\n");
			sb.Append($"<rect x=\"2\" y=\"2\" width=\"{(width - 4).ToString(Inv)}\" height=\"{(height - 4).ToString(Inv)}\" rx=\"6\" fill=\"#f4f4f4\" stroke=\"#999\"/>\n");
			sb.Append($"<text x=\"{left}\" y=\"16\" font-size=\"11\" font-weight=\"bold\">Board {board}</text>\n");
			string[] rows = { "j", "i", "h", "g", "f", "", "e", "d", "c", "b", "a" };
			for (int r = 0; r < rows.Length; r++)
			{
				if (rows[r].Length == 0) continue;
				float y = top + 10 + r * step;
				sb.Append($"<text x=\"{(left - 10).ToString(Inv)}\" y=\"{(y + 3).ToString(Inv)}\" font-size=\"8\" fill=\"#777\">{rows[r]}</text>\n");
				for (int c = 1; c <= 63; c++) sb.Append($"<circle cx=\"{(left + (c - 0.5f) * step).ToString(Inv)}\" cy=\"{y.ToString(Inv)}\" r=\"1.3\" fill=\"#bbb\"/>");
				sb.Append('\n');
			}

			for (int c = 5; c <= 63; c += 5) sb.Append($"<text x=\"{(left + (c - 0.5f) * step).ToString(Inv)}\" y=\"{(top + 4).ToString(Inv)}\" font-size=\"7\" fill=\"#777\" text-anchor=\"middle\">{c}</text>");
			sb.Append($"<line x1=\"{left}\" y1=\"{top - 8}\" x2=\"{left + 63 * step}\" y2=\"{top - 8}\" stroke=\"#c33\" stroke-width=\"1.5\"/><text x=\"{left + 63 * step + 4}\" y=\"{top - 5}\" font-size=\"9\" fill=\"#c33\">+</text>\n");
			sb.Append($"<line x1=\"{left}\" y1=\"{height - top + 8}\" x2=\"{left + 63 * step}\" y2=\"{height - top + 8}\" stroke=\"#33c\" stroke-width=\"1.5\"/><text x=\"{left + 63 * step + 4}\" y=\"{height - top + 11}\" font-size=\"9\" fill=\"#33c\">−</text>\n");

			foreach (Package p in plan.Packages.Where(p => p.Board == board))
			{
				int columns = p.Pins / 2;
				float x = left + (p.Column - 1) * step + 1, y = top + 10 + 4 * step - 3, w = columns * step - 2, h = 2 * step + 6;
				sb.Append($"<rect x=\"{x.ToString(Inv)}\" y=\"{y.ToString(Inv)}\" width=\"{w.ToString(Inv)}\" height=\"{h.ToString(Inv)}\" rx=\"2\" fill=\"#222\"/>");
				sb.Append($"<circle cx=\"{(x + 4).ToString(Inv)}\" cy=\"{(y + h - 4).ToString(Inv)}\" r=\"1.8\" fill=\"#fff\"/>");
				sb.Append($"<text x=\"{(x + w / 2).ToString(Inv)}\" y=\"{(y + h / 2 - 1).ToString(Inv)}\" font-size=\"8\" fill=\"#fff\" text-anchor=\"middle\">{p.Name}</text>");
				sb.Append($"<text x=\"{(x + w / 2).ToString(Inv)}\" y=\"{(y + h / 2 + 8).ToString(Inv)}\" font-size=\"6.5\" fill=\"#ccc\" text-anchor=\"middle\">{Datasheet.Escape(p.Part)}</text>\n");
			}

			sb.Append("</svg>\n");
		}
	}
}
