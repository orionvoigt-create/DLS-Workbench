using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using DLS.Description;
using DLS.SaveSystem;
using DLS.Simulation;
using Seb.Vis.Text.Rendering;

namespace DLS.Game
{
	// VERILOG: a chip as Verilog-2001 (for FPGA tools and Verilog simulators), one module for each chip with the chips inside first, and a test bench.
	// Chips that work as gates, D flip-flops or D latches (see RealParts) are written as what they do, so FPGA tools make real flip-flops of them.
	public static class VerilogExport
	{
		public const string FolderName = "Verilog";
		const string ClockName = "clk";
		static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

		static readonly HashSet<string> keywords = new()
		{
			"always", "and", "assign", "automatic", "begin", "buf", "bufif0", "bufif1", "case", "casex", "casez", "cell", "cmos", "config", "deassign", "default", "defparam", "design", "disable", "edge", "else", "end", "endcase", "endconfig", "endfunction", "endgenerate", "endmodule", "endprimitive", "endspecify", "endtable", "endtask", "event", "for", "force", "forever", "fork", "function", "generate", "genvar", "highz0", "highz1", "if", "ifnone", "incdir", "include", "initial", "inout", "input", "instance", "integer", "join", "large", "liblist", "library", "localparam", "macromodule", "medium", "module", "nand", "negedge", "nmos", "nor", "noshowcancelled", "not", "notif0", "notif1", "or", "output", "parameter", "pmos", "posedge", "primitive", "pull0", "pull1", "pulldown", "pullup", "pulsestyle_onevent", "pulsestyle_ondetect", "rcmos", "real", "realtime", "reg", "release", "repeat", "rnmos", "rpmos", "rtran", "rtranif0", "rtranif1", "scalared", "showcancelled", "signed", "small", "specify", "specparam", "strong0", "strong1", "supply0", "supply1", "table", "task", "time", "tran", "tranif0", "tranif1", "tri", "tri0", "tri1", "triand", "trior", "trireg", "unsigned", "use", "uwire", "vectored", "wait", "wand", "weak0", "weak1", "while", "wire", "wor", "xnor", "xor"
		};

		// A name that Verilog allows and that isn't taken yet (it's then taken): letters, digits and _, with _n for a name with a bar (RESET̄ is RESET_n)
		public static string SafeName(string name, HashSet<string> taken)
		{
			StringBuilder sb = new();
			bool barred = false;
			foreach (char raw in name ?? string.Empty)
			{
				char c = StyledChar.Parse(raw, out CharStyle style);
				if (c < 128 && char.IsLetterOrDigit(c))
				{
					sb.Append(c);
					barred |= (style & CharStyle.Bar) != 0;
				}
				else sb.Append('_');
			}

			string text = Regex.Replace(sb.ToString(), "_+", "_").Trim('_');
			if (barred) text += "_n";
			if (text.Length == 0) text = "pin";
			if (char.IsDigit(text[0])) text = "_" + text;
			string result = text;
			for (int i = 1; keywords.Contains(result) || taken.Contains(result); i++) result = text + "_" + i;
			taken.Add(result);
			return result;
		}

		// ---- Files ----

		public static string Write(Project project, string chipName)
		{
			ChipDescription chip = project.chipLibrary.GetChipDescription(chipName);
			string folder = Path.Combine(SavePaths.GetProjectPath(project.description.ProjectName), FolderName);
			Directory.CreateDirectory(folder);
			(string design, string testBench) = Make(project, chip);
			string path = Path.Combine(folder, FileName(chip) + ".v");
			File.WriteAllText(path, design, new UTF8Encoding(false));
			File.WriteAllText(Path.Combine(folder, FileName(chip) + "_tb.v"), testBench, new UTF8Encoding(false));
			return path;
		}

		static string FileName(ChipDescription chip) => new(chip.Name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());

		public static (string design, string testBench) Make(Project project, ChipDescription chip) => new Exporter(project, chip).Run();

		// Names in comments: plain letters only (some tools don't like others)
		static string Plain(string text)
		{
			StringBuilder sb = new();
			foreach (char raw in text ?? string.Empty)
			{
				char c = StyledChar.Parse(raw, out _);
				sb.Append(c == '\u00d7' ? 'x' : c is '\n' or '\r' or '\t' ? ' ' : c < 32 || c >= 127 ? '?' : c);
			}

			return sb.ToString();
		}

		static string Range(int width) => width == 1 ? string.Empty : $"[{width - 1}:0] ";

		// ---- Making the Verilog ----

		class Exporter
		{
			readonly Project project;
			readonly ChipLibrary library;
			readonly ChipDescription top;
			readonly bool unwiredIsZero;
			readonly HashSet<string> moduleNames = new();
			readonly Dictionary<string, string> moduleOf = new(); // (chip name → module)
			readonly Dictionary<string, string[]> portsOf = new(); // (chip name → ports, in the order of its inputs and then outputs)
			readonly Dictionary<string, bool> clocked = new();
			readonly List<string> modules = new();
			readonly SortedDictionary<string, string> builtins = new(StringComparer.Ordinal);
			readonly Dictionary<string, string> roms = new(); // (contents → module)
			double clockHertz = -1;
			string topModule;
			List<(string dir, string name, int width)> topPorts;

			public Exporter(Project project, ChipDescription chip)
			{
				this.project = project;
				library = project.chipLibrary;
				top = chip;
				unwiredIsZero = project.description.Prefs_SimUnwiredIsZero;
			}

			public (string, string) Run()
			{
				topModule = Emit(top, true);
				StringBuilder sb = new();
				sb.Append("// ").Append(Plain(top.Name)).Append(" as Verilog-2001, made by DLS Workbench ").Append(Main.ModVersion).Append(" on ").Append(DateTime.Now.ToString("d MMMM yyyy", Inv)).Append('\n');
				sb.Append("// One module for each chip, the chips inside first; the last one, ").Append(topModule).Append(", is the whole chip.\n");
				if (NeedsClock(top)) sb.Append("// Every CLOCK in it is the input ").Append(ClockName).Append(" of ").Append(topModule).Append(".\n");
				sb.Append(unwiredIsZero ? "// An input with no wire is 0, as the project counts it (nets are tri0).\n" : "// An input with no wire is x (unknown), as in the game.\n");
				sb.Append('\n');
				foreach (string text in builtins.Values) sb.Append(text).Append('\n');
				foreach (string text in modules) sb.Append(text).Append('\n');
				return (sb.ToString(), TestBench());
			}

			// ---- Which modules need the clock ----

			bool NeedsClock(ChipDescription chip)
			{
				if (clocked.TryGetValue(chip.Name, out bool known)) return known;
				clocked[chip.Name] = false; // (in case of a loop)
				bool needs = false;
				if (RealParts.Recognise(chip, library) == null)
				{
					foreach (SubChipDescription sub in chip.SubChips)
					{
						ChipDescription full = library.GetChipDescription(sub.Name);
						if (full == null) continue;
						needs |= full.ChipType is ChipType.Clock or ChipType.Pulse || (full.ChipType == ChipType.Custom && NeedsClock(full));
					}
				}

				return clocked[chip.Name] = needs;
			}

			// ---- Modules ----

			// Writes the module of a chip (and of the chips inside it, first); returns its name
			string Emit(ChipDescription chip, bool isTop)
			{
				if (moduleOf.TryGetValue(chip.Name, out string done)) return done;
				string name = SafeName("chip " + Plain(chip.Name).ToLowerInvariant(), moduleNames);
				moduleOf[chip.Name] = name;

				HashSet<string> taken = new() { ClockName };
				string[] ports = chip.InputPins.Concat(chip.OutputPins).Select(p => SafeName(p.Name, taken)).ToArray();
				portsOf[chip.Name] = ports;

				RealParts.Leaf leaf = RealParts.Recognise(chip, library);
				if (isTop) topPorts = PinPorts(chip, ports).ToList();
				string text = leaf != null && leaf.Kind != LeafKind.Builtin ? LeafModule(chip, name, ports, leaf, taken) : ChipModule(chip, name, ports, taken, isTop);
				modules.Add(text);
				return name;
			}

			static void Header(StringBuilder sb, string comment, string name, IEnumerable<(string dir, string name, int width)> ports)
			{
				sb.Append(comment);
				sb.Append("module ").Append(name).Append(" (\n");
				sb.Append(string.Join(",\n", ports.Select(p => $"\t{p.dir} {Range(p.width)}{p.name}")));
				sb.Append("\n);\n");
			}

			IEnumerable<(string, string, int)> PinPorts(ChipDescription chip, string[] ports) =>
				chip.InputPins.Select((p, i) => (p.IsTwoWay ? "inout" : "input", ports[i], (int)p.BitCount))
					.Concat(chip.OutputPins.Select((p, i) => ("output", ports[chip.InputPins.Length + i], (int)p.BitCount)));

			// A gate, flip-flop or latch, written as what it does
			string LeafModule(ChipDescription chip, string name, string[] ports, RealParts.Leaf leaf, HashSet<string> taken)
			{
				StringBuilder sb = new();
				string[] ins = ports.Take(chip.InputPins.Length).ToArray(), outs = ports.Skip(chip.InputPins.Length).ToArray();
				string what = leaf.Kind switch
				{
					LeafKind.Gate => "works as " + (leaf.Gate == ChipShape.Not ? "a NOT gate" : leaf.Gate == ChipShape.Buffer ? "a buffer" : $"a {ins.Length}-input {leaf.Gate.ToString().ToUpperInvariant()} gate"),
					LeafKind.DFlipFlop => "works as a D flip-flop (Q takes D when CLK turns on), so it's written as one and FPGA tools make a real flip-flop of it",
					_ => "works as a D latch (Q follows D while EN is on), so it's written as one"
				};
				Header(sb, $"// {Plain(chip.Name)}: {what}\n", name, PinPorts(chip, ports));

				if (leaf.Kind == LeafKind.Gate)
				{
					string expr = leaf.Gate switch
					{
						ChipShape.And => string.Join(" & ", ins),
						ChipShape.Nand => "~(" + string.Join(" & ", ins) + ")",
						ChipShape.Or => string.Join(" | ", ins),
						ChipShape.Nor => "~(" + string.Join(" | ", ins) + ")",
						ChipShape.Xor => string.Join(" ^ ", ins),
						ChipShape.Xnor => "~(" + string.Join(" ^ ", ins) + ")",
						ChipShape.Not => "~" + ins[0],
						_ => ins[0]
					};
					foreach (string o in outs) sb.Append("\tassign ").Append(o).Append(" = ").Append(expr).Append(";\n");
				}
				else
				{
					string state = SafeName("state", taken);
					string Role(string role) => ins[Array.IndexOf(leaf.InputRoles, role)];
					sb.Append("\treg ").Append(state).Append(" = 1'b0;\n");
					if (leaf.Kind == LeafKind.DLatch)
					{
						sb.Append("\talways @(*)\n\t\tif (").Append(Role("EN")).Append(") ").Append(state).Append(" = ").Append(Role("D")).Append(";\n");
					}
					else if (leaf.HasPresetAndClear)
					{
						sb.Append($"\talways @(posedge {Role("CLK")} or negedge {Role("PRE")} or negedge {Role("CLR")})\n");
						sb.Append($"\t\tif (!{Role("CLR")}) {state} <= 1'b0;\n\t\telse if (!{Role("PRE")}) {state} <= 1'b1;\n\t\telse {state} <= {Role("D")};\n");
					}
					else sb.Append($"\talways @(posedge {Role("CLK")})\n\t\t{state} <= {Role("D")};\n");

					for (int o = 0; o < outs.Length; o++) sb.Append("\tassign ").Append(outs[o]).Append(" = ").Append(leaf.OutputRoles[o] == "Q" ? state : "~" + state).Append(";\n");
				}

				sb.Append("endmodule\n");
				return sb.ToString();
			}

			// ---- A chip made of other chips ----

			class Net
			{
				public string Port; // (a net that's an input pin of the chip is called by it)
				public int Bit, Width;
				public string Wire;
				public int Drivers;
				public bool IsRead, IsUsed;
			}

			string ChipModule(ChipDescription chip, string name, string[] ports, HashSet<string> taken, bool isTop)
			{
				Local local = new(this, chip);
				bool needsClock = NeedsClock(chip);
				List<(string dir, string name, int width)> extraPorts = new();
				StringBuilder body = new(), assigns = new();

				// The chip's own pins
				for (int i = 0; i < chip.InputPins.Length; i++)
				{
					int[] bits = local.Own[chip.InputPins[i].ID];
					for (int b = 0; b < bits.Length; b++)
					{
						Net net = local.NetOf(bits[b]);
						net.Drivers++;
						if (net.Port == null) (net.Port, net.Bit, net.Width) = (ports[i], b, bits.Length);
					}
				}

				// (an output names its net too, so a 3-state signal leaves the chip as it is: an assign in between would drive z on, or 0 from a tri0 net)
				for (int i = 0; i < chip.OutputPins.Length; i++)
				{
					int[] bits = local.Own[chip.OutputPins[i].ID];
					for (int b = 0; b < bits.Length; b++)
					{
						Net net = local.NetOf(bits[b]);
						net.IsRead = true;
						if (net.Port == null) (net.Port, net.Bit, net.Width) = (ports[chip.InputPins.Length + i], b, bits.Length);
					}
				}

				// Ports of the exported chip for the parts set by the player and the displays (named before anything else, so they get the plain names)
				string LabelOf(Local.Part part) => string.IsNullOrWhiteSpace(part.Sub.Label) ? Plain(part.Full.Name) : Plain(part.Sub.Label);
				Dictionary<Local.Part, string[]> partPorts = new();
				if (isTop)
				{
					foreach (Local.Part part in local.Parts)
					{
						string label = LabelOf(part).ToLowerInvariant();
						if (IsSetByPlayer(part.Full.ChipType)) partPorts[part] = new[] { SafeName(label, taken) };
						else if (IsDisplay(part.Full.ChipType))
						{
							PinDescription[] pins = part.Full.InputPins;
							partPorts[part] = pins.Select(pin => SafeName(label + (pins.Length > 1 ? " " + Plain(pin.Name).ToLowerInvariant() : ""), taken)).ToArray();
						}
					}
				}

				// The parts
				foreach (Local.Part part in local.Parts)
				{
					ChipDescription full = part.Full;
					string label = LabelOf(part);
					List<string> conns = new();
					void Reads(int[] bits) => Array.ForEach(bits, b => local.NetOf(b).IsRead = true);
					void Drives(int[] bits) => Array.ForEach(bits, b => local.NetOf(b).Drivers++);
					string Conn(string port, int[] bits) => $".{port}({local.Ref(bits)})";
					int[] In(int i) => part.Inner[full.InputPins[i].ID];
					int[] Out(int i) => part.Inner[full.OutputPins[i].ID];

					if (full.ChipType == ChipType.Custom)
					{
						string module = Emit(full, false);
						string[] subPorts = portsOf[full.Name];
						if (NeedsClock(full)) conns.Add($".{ClockName}({ClockName})");
						for (int i = 0; i < full.InputPins.Length; i++)
						{
							Reads(In(i));
							if (full.InputPins[i].IsTwoWay) Drives(In(i));
							conns.Add(Conn(subPorts[i], In(i)));
						}

						for (int i = 0; i < full.OutputPins.Length; i++)
						{
							Drives(Out(i));
							conns.Add(Conn(subPorts[full.InputPins.Length + i], Out(i)));
						}

						Instance(body, module, SafeName(label.ToLowerInvariant(), taken), conns);
						continue;
					}

					string Builtin(string module, string text, params (string port, int[] bits, bool drives)[] pins)
					{
						builtins.TryAdd(module, text);
						foreach ((string port, int[] bits, bool drives) in pins)
						{
							if (drives) Drives(bits);
							else Reads(bits);
							conns.Add(Conn(port, bits));
						}

						Instance(body, module, SafeName(label.ToLowerInvariant(), taken), conns);
						return module;
					}

					// (several single-bit pins as one number, the first pin being the highest bit)
					int[] Pins(Func<int, int[]> pin, int first, int count) => Enumerable.Range(first, count).Reverse().SelectMany(pin).ToArray();

					switch (full.ChipType)
					{
						case ChipType.Nand:
							Builtin("dls_nand", NandModule, ("a", In(0), false), ("b", In(1), false), ("out", Out(0), true));
							break;
						case ChipType.TriStateBuffer:
							Builtin("dls_tristate", TristateModule, ("in", In(0), false), ("enable", In(1), false), ("out", Out(0), true));
							break;
						case ChipType.Constant_0 or ChipType.Constant_1:
							Drives(Out(0));
							assigns.Append($"\tassign {local.Ref(Out(0))} = 1'b{(full.ChipType == ChipType.Constant_1 ? 1 : 0)};\n");
							break;
						case ChipType.Clock:
							Drives(Out(0));
							assigns.Append($"\tassign {local.Ref(Out(0))} = {ClockName}; // {label}\n");
							if (clockHertz < 0) clockHertz = part.Sub.InternalData is { Length: > 0 } d && d[0] > 0 ? ClockSpeed.ToHertz(d[0]) : project.targetTicksPerSecond / (2.0 * Math.Max(1, project.stepsPerClockTransition));
							break;
						case ChipType.Pulse:
							conns.Add($".{ClockName}({ClockName})");
							Builtin("dls_pulse", PulseModule, ("in", In(0), false), ("out", Out(0), true));
							break;
						case ChipType.Rom_256x16:
						{
							uint[] data = part.Sub.InternalData ?? new uint[256];
							string key = string.Join(",", data);
							if (!roms.TryGetValue(key, out string module)) roms[key] = module = "dls_rom_" + (roms.Count + 1);
							Builtin(module, RomModule(module, data), ("address", In(0), false), ("out_b", Out(0), true), ("out_a", Out(1), true));
							break;
						}
						case ChipType.Ram:
						{
							int bits = full.OutputPins.Length, addressBits = full.InputPins.Length - bits - 2, rows = 1 << addressBits;
							string module = $"dls_ram_{rows}x{bits}";
							Builtin(module, RamModule(module, rows, bits, addressBits), ("d", Pins(In, 0, bits), false), ("a", Pins(In, bits, addressBits), false),
								("we", In(bits + addressBits), false), ("clk", In(bits + addressBits + 1), false), ("q", Pins(Out, 0, bits), true));
							break;
						}
						case ChipType.dev_Ram_8Bit:
							Builtin("dls_ram_256x8_reset", ResetRamModule, ("address", In(0), false), ("data", In(1), false), ("write", In(2), false), ("reset", In(3), false), ("clock", In(4), false), ("out", Out(0), true));
							break;
						case ChipType.Dice:
							Builtin("dls_dice", DiceModule, ("clk", In(0), false), ("out", Out(0), true));
							break;
						case var setByPlayer when IsSetByPlayer(setByPlayer):
						{
							// Set by the player: an input of the chip that's exported, otherwise the value it was saved with
							int[] bits = Out(0);
							Drives(bits);
							if (isTop)
							{
								string port = partPorts[part][0];
								extraPorts.Add(("input", port, bits.Length));
								assigns.Append($"\tassign {local.Ref(bits)} = {port};\n");
							}
							else
							{
								uint value = ChipTypeHelper.IsPanelPartType(full.ChipType) && part.Sub.InternalData is { Length: > 0 } d ? d[0] & 255 : 0;
								assigns.Append($"\tassign {local.Ref(bits)} = {bits.Length}'d{value & (uint)((1UL << bits.Length) - 1)}; // {label}, as it was saved\n");
							}

							break;
						}
						case var display when IsDisplay(display):
						{
							// Shows something: outputs of the chip that's exported, otherwise left out
							if (!isTop)
							{
								body.Append($"\t// {label}: left out (displays only become outputs of the chip that's exported)\n");
								break;
							}

							for (int i = 0; i < full.InputPins.Length; i++)
							{
								string port = partPorts[part][i];
								extraPorts.Add(("output", port, In(i).Length));
								Reads(In(i));
								assigns.Append($"\tassign {port} = {local.Ref(In(i))};\n");
							}

							break;
						}
						case ChipType.Split or ChipType.Merge or ChipType.Bus or ChipType.BusTerminus:
							break; // (they only join wires)
						default:
							body.Append($"\t// {label}: left out (there's no Verilog for it)\n");
							break;
					}
				}

				// Outputs
				StringBuilder outputs = new();
				for (int i = 0; i < chip.OutputPins.Length; i++)
				{
					// (only the bits whose net is called by another pin need an assign)
					string port = ports[chip.InputPins.Length + i];
					int[] bits = local.Own[chip.OutputPins[i].ID];
					bool[] own = bits.Select((bit, b) => local.NetOf(bit) is { } net && net.Port == port && net.Bit == b).ToArray();
					if (!own.Any(o => o))
					{
						outputs.Append($"\tassign {port} = {local.Ref(bits)};\n");
						continue;
					}

					for (int b = 0; b < bits.Length; b++)
					{
						string target = bits.Length == 1 ? port : $"{port}[{b}]";
						if (!own[b]) outputs.Append($"\tassign {target} = {local.Ref(new[] { bits[b] })};\n");
						else if (local.NetOf(bits[b]).Drivers == 0) outputs.Append($"\tassign {target} = 1'b{(unwiredIsZero ? '0' : 'x')}; // (no wire)\n");
					}
				}

				// Nets
				List<string> wires = new(), tris = new();
				foreach (Net net in local.Nets.Where(n => n.IsUsed && n.Port == null))
				{
					net.Wire = SafeName("n" + (wires.Count + tris.Count + 1), taken);
					(unwiredIsZero || net.Drivers > 1 ? tris : wires).Add(net.Wire);
				}

				// (names are only known now, so the text that uses them is made again)
				string Fill(string text) => local.FillNames(text);
				StringBuilder sb = new();
				string comment = $"// {Plain(chip.Name)}\n" + (local.HasLoop ? "// (it has memory made of gates; FPGA tools may warn about the loops)\n" : "");
				IEnumerable<(string, string, int)> header = PinPorts(chip, ports).Concat(extraPorts);
				if (needsClock) header = new[] { ("input", ClockName, 1) }.Concat(header);
				if (isTop) topPorts = header.ToList();
				Header(sb, comment, name, header);
				AppendNames(sb, "wire", wires);
				AppendNames(sb, unwiredIsZero ? "tri0" : "tri", tris);
				foreach (Net net in local.Nets.Where(n => n.IsUsed && n.IsRead && n.Drivers == 0 && n.Port == null))
				{
					if (!unwiredIsZero) sb.Append("\tassign ").Append(net.Wire).Append(" = 1'bx; // (no wire)\n");
				}

				sb.Append(Fill(assigns.ToString())).Append(Fill(body.ToString())).Append(Fill(outputs.ToString()));
				sb.Append("endmodule\n");
				return sb.ToString();
			}

			static bool IsSetByPlayer(ChipType type) => type is ChipType.Button or ChipType.Key or ChipType.Switches or ChipType.Dial or ChipType.NumberPad;
			static bool IsDisplay(ChipType type) => type is ChipType.DisplayLED or ChipType.LedBar or ChipType.SevenSegmentDisplay or ChipType.HexDisplay or ChipType.TextScreen or ChipType.Buzzer or ChipType.DisplayRGB or ChipType.DisplayDot;

			static void Instance(StringBuilder sb, string module, string name, List<string> conns)
			{
				sb.Append('\t').Append(module).Append(' ').Append(name).Append(" (").Append(string.Join(", ", conns)).Append(");\n");
			}

			static void AppendNames(StringBuilder sb, string kind, List<string> names)
			{
				for (int i = 0; i < names.Count; i += 12) sb.Append('\t').Append(kind).Append(' ').Append(string.Join(", ", names.Skip(i).Take(12))).Append(";\n");
			}

			// ---- The nets inside one chip (as in FlatNetlist, but only one level deep) ----

			class Local
			{
				public class Part
				{
					public SubChipDescription Sub;
					public ChipDescription Full;
					public Dictionary<int, int[]> Inner; // (bits of its own pins, by pin ID)
					public RealParts.Leaf Leaf;

					// (a gate: a loop of these is memory made of gates)
					public bool IsGate => Full.ChipType is ChipType.Nand or ChipType.TriStateBuffer || Leaf is { Kind: LeafKind.Gate };
				}

				public readonly Dictionary<int, int[]> Own = new();
				public readonly List<Part> Parts = new();
				readonly List<int> parent = new();
				readonly Dictionary<int, Net> nets = new();

				public IEnumerable<Net> Nets => Enumerable.Range(0, parent.Count).Where(i => Find(i) == i && nets.ContainsKey(i)).Select(i => nets[i]);

				public Local(Exporter exporter, ChipDescription chip)
				{
					Dictionary<(int, int), int[]> seenPins = new();
					foreach (PinDescription pin in chip.InputPins.Concat(chip.OutputPins))
					{
						Own[pin.ID] = NewBits((int)pin.BitCount);
						seenPins[(pin.ID, 0)] = Own[pin.ID];
					}

					Dictionary<int, SubChipDescription> subs = chip.SubChips.ToDictionary(s => s.ID);
					foreach (SubChipDescription sub in chip.SubChips)
					{
						ChipDescription full = exporter.library.GetChipDescription(sub.Name);
						if (full == null) continue;
						int[][] folds = PinFolding.GetValidFolds(full, sub.FoldedPins);
						ChipDescription seen = PinFolding.CreateFoldedVersion(full, folds);
						Dictionary<int, int[]> inner = full.InputPins.Concat(full.OutputPins).ToDictionary(p => p.ID, p => NewBits((int)p.BitCount));
						Parts.Add(new Part { Sub = sub, Full = full, Inner = inner, Leaf = RealParts.Recognise(full, exporter.library) });
						foreach (PinDescription pin in seen.InputPins.Concat(seen.OutputPins))
						{
							int[] fold = folds?.FirstOrDefault(f => PinFolding.GetWidePinID(f) == pin.ID && f.Length > 1);
							seenPins[(sub.ID, pin.ID)] = fold == null ? inner[pin.ID] : fold.Reverse().SelectMany(id => inner[id]).ToArray();
						}

						switch (full.ChipType)
						{
							case ChipType.Split:
							{
								int[] all = inner[full.InputPins[0].ID];
								int bit = 0;
								foreach (PinDescription outPin in full.OutputPins.Reverse())
								{
									Join(inner[outPin.ID], all.Skip(bit).Take((int)outPin.BitCount).ToArray());
									bit += (int)outPin.BitCount;
								}

								break;
							}
							case ChipType.Merge:
							{
								int[] all = inner[full.OutputPins[0].ID];
								int bit = 0;
								foreach (PinDescription inPin in full.InputPins.Reverse())
								{
									Join(inner[inPin.ID], all.Skip(bit).Take((int)inPin.BitCount).ToArray());
									bit += (int)inPin.BitCount;
								}

								break;
							}
							case ChipType.Bus:
								Join(inner[full.InputPins[0].ID], inner[full.OutputPins[0].ID]);
								break;
						}
					}

					foreach (WireDescription wire in chip.Wires)
					{
						if (!seenPins.TryGetValue(Key(wire.SourcePinAddress), out int[] source) || !seenPins.TryGetValue(Key(wire.TargetPinAddress), out int[] target)) continue;
						if (source.Length == target.Length) Join(source, target); // (as in the game, a wire between pins of different sizes carries nothing)
					}

					(int, int) Key(PinAddress a) => subs.ContainsKey(a.PinOwnerID) ? (a.PinOwnerID, a.PinID) : (a.PinOwnerID, 0);
					FindLoops();
				}

				int[] NewBits(int count) => Enumerable.Range(0, count).Select(_ =>
				{
					parent.Add(parent.Count);
					return parent.Count - 1;
				}).ToArray();

				public int Find(int n)
				{
					while (parent[n] != n) n = parent[n] = parent[parent[n]];
					return n;
				}

				void Join(int[] a, int[] b)
				{
					for (int i = 0; i < Math.Min(a.Length, b.Length); i++)
					{
						int x = Find(a[i]), y = Find(b[i]);
						if (x != y) parent[Math.Max(x, y)] = Math.Min(x, y);
					}
				}

				public Net NetOf(int bit)
				{
					int root = Find(bit);
					if (!nets.TryGetValue(root, out Net net)) nets[root] = net = new Net();
					net.IsUsed = true;
					return net;
				}

				// Bits (lowest first) as Verilog: a name, a range of a port, or several joined with { } (highest first). Names are filled in later.
				public string Ref(int[] bits)
				{
					foreach (int b in bits) NetOf(b);
					List<string> parts = new();
					int i = bits.Length - 1;
					while (i >= 0)
					{
						Net net = NetOf(bits[i]);
						if (net.Port != null && net.Width > 1)
						{
							// (a run of bits of the same port, highest first)
							int j = i;
							while (j > 0 && NetOf(bits[j - 1]) is { } next && next.Port == net.Port && next.Bit == NetOf(bits[j]).Bit - 1) j--;
							int high = net.Bit, low = NetOf(bits[j]).Bit;
							parts.Add(high == net.Width - 1 && low == 0 ? net.Port : high == low ? $"{net.Port}[{high}]" : $"{net.Port}[{high}:{low}]");
							i = j - 1;
							continue;
						}

						parts.Add(net.Port ?? $"\u0001{Find(bits[i])}\u0002");
						i--;
					}

					return parts.Count == 1 ? parts[0] : "{" + string.Join(", ", parts) + "}";
				}

				public string FillNames(string text) => Regex.Replace(text, "\u0001(\\d+)\u0002", m => nets[int.Parse(m.Groups[1].Value)].Wire);

				// Is there a loop of gates (a gate whose output comes back to one of its inputs through other gates)?
				public bool HasLoop { get; private set; }

				void FindLoops()
				{
					Dictionary<int, List<int>> readersOfNet = new(); // (net → parts that read it)
					for (int p = 0; p < Parts.Count; p++)
					{
						foreach (PinDescription pin in Parts[p].Full.InputPins)
						foreach (int bit in Parts[p].Inner[pin.ID])
						{
							int net = Find(bit);
							if (!readersOfNet.TryGetValue(net, out List<int> list)) readersOfNet[net] = list = new List<int>();
							list.Add(p);
						}
					}

					int[] state = new int[Parts.Count]; // (0 = not seen, 1 = being looked at, 2 = done)
					for (int p = 0; p < Parts.Count && !HasLoop; p++) Visit(p);

					void Visit(int start)
					{
						Stack<(int part, IEnumerator<int> next)> stack = new();
						if (state[start] != 0) return;
						state[start] = 1;
						stack.Push((start, Next(start).GetEnumerator()));
						while (stack.Count > 0 && !HasLoop)
						{
							(int part, IEnumerator<int> next) = stack.Peek();
							if (!next.MoveNext())
							{
								state[part] = 2;
								stack.Pop();
								continue;
							}

							int to = next.Current;
							if (state[to] == 1) HasLoop = true;
							else if (state[to] == 0)
							{
								state[to] = 1;
								stack.Push((to, Next(to).GetEnumerator()));
							}
						}
					}

					IEnumerable<int> Next(int p)
					{
						if (!Parts[p].IsGate) yield break;
						foreach (PinDescription pin in Parts[p].Full.OutputPins)
						foreach (int bit in Parts[p].Inner[pin.ID])
						{
							if (readersOfNet.TryGetValue(Find(bit), out List<int> list))
							{
								foreach (int r in list.Where(r => Parts[r].IsGate)) yield return r;
							}
						}
					}
				}
			}

			// ---- Built-in parts ----

			const string NandModule = "// NAND\nmodule dls_nand (\n\tinput a,\n\tinput b,\n\toutput out\n);\n\tassign out = ~(a & b);\nendmodule\n";

			const string TristateModule = "// 3-STATE BUFFER: OUT is IN while ENABLE is on, otherwise it isn't driven\nmodule dls_tristate (\n\tinput in,\n\tinput enable,\n\toutput out\n);\n\tassign out = enable ? in : 1'bz;\nendmodule\n";

			const string PulseModule = "// PULSE: on for one clock (clk) after IN turns on\nmodule dls_pulse (\n\tinput clk,\n\tinput in,\n\toutput out\n);\n\treg last = 1'b0;\n\treg on = 1'b0;\n\talways @(posedge clk) begin\n\t\ton <= in & ~last;\n\t\tlast <= in;\n\tend\n\tassign out = on;\nendmodule\n";

			const string DiceModule = "// DICE: a new number each time CLK turns on (its own random numbers, not the game's)\nmodule dls_dice (\n\tinput clk,\n\toutput [7:0] out\n);\n\treg [31:0] seed = 32'h2545F491;\n\treg [7:0] value = 8'h00;\n\talways @(posedge clk) begin\n\t\tseed = seed ^ (seed << 13);\n\t\tseed = seed ^ (seed >> 17);\n\t\tseed = seed ^ (seed << 5);\n\t\tvalue <= seed[15:8];\n\tend\n\tassign out = value;\nendmodule\n";

			const string ResetRamModule = "// RAM 256x8 with RESET: on the rising edge of CLOCK, RESET clears it, otherwise WRITE writes DATA at ADDRESS\nmodule dls_ram_256x8_reset (\n\tinput [7:0] address,\n\tinput [7:0] data,\n\tinput write,\n\tinput reset,\n\tinput clock,\n\toutput [7:0] out\n);\n\treg [7:0] mem [0:255];\n\tinteger i;\n\tinitial for (i = 0; i < 256; i = i + 1) mem[i] = 8'h00;\n\talways @(posedge clock)\n\t\tif (reset) begin\n\t\t\tfor (i = 0; i < 256; i = i + 1) mem[i] <= 8'h00;\n\t\tend\n\t\telse if (write) mem[address] <= data;\n\tassign out = mem[address];\nendmodule\n";

			static string RamModule(string name, int rows, int bits, int addressBits)
			{
				string zero = $"{bits}'h0";
				return $"// RAM {rows}x{bits}: D is written at A when CLK turns on while WE is on\nmodule {name} (\n\tinput {Range(bits)}d,\n\tinput {Range(addressBits)}a,\n\tinput we,\n\tinput clk,\n\toutput {Range(bits)}q\n);\n" +
					$"\treg [{bits - 1}:0] mem [0:{rows - 1}];\n\tinteger i;\n\tinitial for (i = 0; i < {rows}; i = i + 1) mem[i] = {zero};\n\talways @(posedge clk)\n\t\tif (we) mem[a] <= d;\n\tassign q = mem[a];\nendmodule\n";
			}

			static string RomModule(string name, uint[] data)
			{
				StringBuilder sb = new();
				sb.Append($"// ROM 256x16: OUT B is the high 8 bits of each word, OUT A the low 8\nmodule {name} (\n\tinput [7:0] address,\n\toutput [7:0] out_b,\n\toutput [7:0] out_a\n);\n");
				sb.Append("\treg [15:0] mem [0:255];\n\twire [15:0] word = mem[address];\n\tinteger i;\n\tinitial begin\n\t\tfor (i = 0; i < 256; i = i + 1) mem[i] = 16'h0000;\n");
				for (int i = 0; i < Math.Min(256, data.Length); i++)
				{
					if ((data[i] & 0xFFFF) != 0) sb.Append($"\t\tmem[{i}] = 16'h{data[i] & 0xFFFF:X4};\n");
				}

				sb.Append("\tend\n\tassign out_b = word[15:8];\n\tassign out_a = word[7:0];\nendmodule\n");
				return sb.ToString();
			}

			// ---- Test bench ----

			string TestBench()
			{
				double hertz = clockHertz > 0 ? clockHertz : project.targetTicksPerSecond / (2.0 * Math.Max(1, project.stepsPerClockTransition));
				double halfNs = 1e9 / (2 * hertz);
				bool micro = halfNs > 2e9;
				long half = Math.Max(1, (long)Math.Round(micro ? halfNs / 1000 : halfNs));
				string bench = topModule + "_tb";
				StringBuilder sb = new();
				sb.Append(micro ? "`timescale 1us / 1ns\n" : "`timescale 1ns / 1ps\n");
				sb.Append($"// Test bench for {Plain(top.Name)}: runs {topModule} for 1000 clock cycles with the clock at the game's speed ({hertz.ToString("0.###", Inv)} Hz)\n");
				sb.Append($"// and all inputs 0, and writes {topModule}.vcd. With Icarus Verilog: iverilog -o sim \"{FileName(top)}.v\" \"{FileName(top)}_tb.v\", then vvp sim\n");
				sb.Append($"module {bench};\n");
				sb.Append("\treg clk = 1'b0;\n");
				foreach ((string dir, string name, int width) p in topPorts ?? new List<(string, string, int)>())
				{
					if (p.name == ClockName) continue;
					if (p.dir == "input") sb.Append($"\treg {Range(p.width)}{p.name} = {p.width}'d0;\n");
					else sb.Append($"\twire {Range(p.width)}{p.name};\n");
				}

				sb.Append($"\t{topModule} dut (\n");
				sb.Append(string.Join(",\n", (topPorts ?? new List<(string, string, int)>()).Select(p => $"\t\t.{p.name}({p.name})")));
				sb.Append("\n\t);\n");
				sb.Append($"\talways #{half} clk = ~clk;\n");
				sb.Append($"\tinitial begin\n\t\t$dumpfile(\"{topModule}.vcd\");\n\t\t$dumpvars(0, {bench});\n\t\trepeat (1000) @(posedge clk);\n\t\t$finish;\n\tend\nendmodule\n");
				return sb.ToString();
			}
		}
	}
}
