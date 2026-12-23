using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DLS.Game
{
	// The simple language: lines like "x = 5", "repeat 5 times", "if x is less than y", "show x".
	// It's turned into INSTRUCTIONS (text), which the assembler then turns into rows.
	// Variables are kept in the RAM inside the MPU, in the order in which they first get a value.
	public static class SimpleCompiler
	{
		class CompileError : Exception
		{
			public readonly int Line;

			public CompileError(int line, string message) : base(message) => Line = line;
		}

		static readonly HashSet<string> keywords = new(StringComparer.OrdinalIgnoreCase)
		{
			"repeat", "times", "while", "if", "else", "end", "forever", "stop", "show", "lights", "say", "is", "not", "less", "more", "than",
			"shifted", "left", "right", "by", "and", "or", "xor", "input", "dice", "switches", "dial", "pad"
		};

		public static ProgramResult Compile(string source, Mpu mpu, Board board, out string instructions)
		{
			Compiler compiler = new(mpu, board);
			try
			{
				compiler.Run((source ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'));
			}
			catch (CompileError e)
			{
				instructions = compiler.Text(out _);
				return ProgramResult.Fail(e.Line, e.Message);
			}

			instructions = compiler.Text(out List<int> sourceLines);
			ProgramResult result = Assembler.Assemble(instructions, mpu, board);
			if (!result.Ok)
			{
				// Name the line of the program, not the line of the instructions
				int line = result.ErrorLine > 0 && result.ErrorLine <= sourceLines.Count ? sourceLines[result.ErrorLine - 1] : 0;
				string message = Regex.Replace(result.Error, @"^Line \d+: ", "");
				return ProgramResult.Fail(line, message);
			}

			return result;
		}

		class Block
		{
			public string Kind; // repeat, while, if, forever
			public int Line;
			public int Number;
			public bool HasElse;
			public string Counter;
		}

		class Compiler
		{
			readonly Mpu mpu;
			readonly Board board;
			readonly List<(string text, int line)> code = new();
			readonly List<string> variables = new(); // (in the order of their addresses)
			readonly Dictionary<string, string> asmNames = new(StringComparer.OrdinalIgnoreCase);
			readonly HashSet<string> setVariables = new(StringComparer.OrdinalIgnoreCase);
			readonly Stack<Block> blocks = new();
			readonly List<string> freeCounters = new();
			int blockCount;
			int counterCount;
			int lineNumber;
			string pendingNote;

			public Compiler(Mpu mpu, Board board)
			{
				this.mpu = mpu;
				this.board = board;
			}

			int MaxVariables => mpu == Mpu.Mpu1 ? 14 : 24;
			string MpuName => InstructionSet.MpuName(mpu);
			bool IsMpu2 => mpu == Mpu.Mpu2;

			public string Text(out List<int> sourceLines)
			{
				StringBuilder sb = new();
				sourceLines = new List<int>();
				sb.Append("; Made from the program in the simple language. Variables (their addresses in the RAM inside the MPU):\n");
				sourceLines.Add(0);
				for (int i = 0; i < variables.Count; i++)
				{
					sb.Append($"{asmNames[variables[i]]} = 0x{i:X2}\n");
					sourceLines.Add(0);
				}

				foreach ((string text, int line) in code)
				{
					sb.Append(text).Append('\n');
					sourceLines.Add(line);
				}

				return sb.ToString();
			}

			void Emit(string instruction)
			{
				string text = "\t" + instruction;
				if (pendingNote != null)
				{
					text += " ; " + pendingNote;
					pendingNote = null;
				}

				code.Add((text, lineNumber));
			}

			void Label(string label) => code.Add((label + ":", lineNumber));

			CompileError Error(string message) => new(lineNumber, message);

			public void Run(string[] lines)
			{
				for (int i = 0; i < lines.Length; i++)
				{
					lineNumber = i + 1;
					string line = StripComment(lines[i]).Trim();
					if (line.Length == 0) continue;
					pendingNote = line;
					List<string> tokens = Tokenize(line);
					Statement(tokens);
				}

				if (blocks.Count > 0)
				{
					Block open = blocks.Peek();
					throw new CompileError(open.Line, $"this {open.Kind} has no end");
				}

				lineNumber = lines.Length;
				Label(".stop");
				Emit("JUMP .stop");
			}

			static string StripComment(string line)
			{
				bool inQuotes = false;
				for (int i = 0; i < line.Length; i++)
				{
					if (line[i] == '"') inQuotes = !inQuotes;
					if (inQuotes) continue;
					if (line[i] == ';' || (line[i] == '/' && i + 1 < line.Length && line[i + 1] == '/')) return line.Substring(0, i);
				}

				return line;
			}

			List<string> Tokenize(string line)
			{
				List<string> tokens = new();
				int i = 0;
				while (i < line.Length)
				{
					char c = line[i];
					if (char.IsWhiteSpace(c)) i++;
					else if (c == '"')
					{
						int end = line.IndexOf('"', i + 1);
						if (end < 0) throw Error("the text has no \" at its end");
						tokens.Add(line.Substring(i, end - i + 1));
						i = end + 1;
					}
					else if (char.IsLetterOrDigit(c) || c == '_' || c == '$' || c == '%')
					{
						int start = i;
						i++;
						while (i < line.Length && (char.IsLetterOrDigit(line[i]) || line[i] == '_')) i++;
						tokens.Add(line.Substring(start, i - start));
					}
					else if ("=+-".IndexOf(c) >= 0)
					{
						tokens.Add(c.ToString());
						i++;
					}
					else throw Error($"I don't understand the {c} in this line");
				}

				return tokens;
			}

			static bool Is(List<string> t, int i, string word) => i < t.Count && t[i].Equals(word, StringComparison.OrdinalIgnoreCase);

			void Statement(List<string> t)
			{
				string first = t[0].ToLowerInvariant();

				if (t.Count >= 2 && t[1] == "=")
				{
					Assignment(t);
					return;
				}

				switch (first)
				{
					case "show":
					case "lights":
					{
						if (first == "lights" && board != Board.MpuBoard2) throw Error("lights only works on MPU Board 2 (it has the LED BAR)");
						if (t.Count != 2) throw Error($"{first} needs one number or variable, like {first} x");
						LoadAtom(1, t[1]);
						Emit($"STORE R1, [{(first == "lights" ? "LIGHTS" : board == Board.MpuBoard ? "OUTPUT" : "DISPLAY")}]");
						return;
					}
					case "say":
					{
						if (board != Board.MpuBoard2) throw Error("say only works on MPU Board 2 (it has the TEXT SCREEN)");
						if (t.Count != 2 || !t[1].StartsWith("\"")) throw Error("say needs text in quotes, like say \"HELLO\"");
						string text = t[1].Substring(1, t[1].Length - 2);
						int last = -1;
						foreach (char c in text.Append('\n'))
						{
							int code = c == '\n' ? 10 : c;
							if (code != 10 && (code < 32 || code > 126)) throw Error($"the screen can't show {c}");
							if (code != last) Emit($"LOAD R1, {code}");
							Emit("STORE R1, [SCREEN]");
							last = code;
						}

						return;
					}
					case "repeat":
					{
						if (t.Count != 3 || !Is(t, 2, "times")) throw Error("repeat needs how often, like repeat 5 times");
						Block b = Open("repeat");
						b.Counter = TakeCounter();
						LoadAtom(1, t[1]);
						Emit($"STORE R1, [{b.Counter}]");
						Label($".repeat{b.Number}");
						Emit($"LOAD R1, [{b.Counter}]");
						Emit("LOAD R2, 0");
						if (IsMpu2)
						{
							Emit("COMPARE R1, R2");
							Emit($"JUMP IF ZERO .end{b.Number}");
						}
						else Emit($"JUMP IF SAME .end{b.Number}");

						return;
					}
					case "while":
					{
						Block b = Open("while");
						Label($".while{b.Number}");
						Condition(t, 1, $".end{b.Number}", b.Number);
						return;
					}
					case "if":
					{
						Block b = Open("if");
						Condition(t, 1, $".else{b.Number}", b.Number);
						return;
					}
					case "else":
					{
						if (t.Count != 1) throw Error("else goes on a line of its own");
						if (blocks.Count == 0 || blocks.Peek().Kind != "if" || blocks.Peek().HasElse) throw Error("else needs an if above it (and only one else for each if)");
						Block b = blocks.Peek();
						b.HasElse = true;
						Emit($"JUMP .end{b.Number}");
						Label($".else{b.Number}");
						return;
					}
					case "forever":
					{
						if (t.Count != 1) throw Error("forever goes on a line of its own");
						Block b = Open("forever");
						Label($".forever{b.Number}");
						return;
					}
					case "end":
					{
						if (t.Count != 1) throw Error("end goes on a line of its own");
						if (blocks.Count == 0) throw Error("there's an end here, but nothing to end");
						Close(blocks.Pop());
						return;
					}
					case "stop":
					{
						if (t.Count != 1) throw Error("stop goes on a line of its own");
						Emit("JUMP .stop");
						return;
					}
				}

				throw Error("I don't understand this line. Lines look like: x = 5, show x, repeat 5 times, while x is less than y, if x is y, else, end, forever, stop");
			}

			Block Open(string kind)
			{
				Block b = new() { Kind = kind, Line = lineNumber, Number = ++blockCount };
				blocks.Push(b);
				return b;
			}

			void Close(Block b)
			{
				switch (b.Kind)
				{
					case "repeat":
						Emit($"LOAD R1, [{b.Counter}]");
						if (IsMpu2) Emit("ADD R1, 255");
						else
						{
							Emit("LOAD R2, 1");
							Emit("SUB R1, R2");
						}

						Emit($"STORE R1, [{b.Counter}]");
						Emit($"JUMP .repeat{b.Number}");
						Label($".end{b.Number}");
						freeCounters.Add(b.Counter);
						break;
					case "while":
						Emit($"JUMP .while{b.Number}");
						Label($".end{b.Number}");
						break;
					case "if":
						Label(b.HasElse ? $".end{b.Number}" : $".else{b.Number}");
						break;
					case "forever":
						Emit($"JUMP .forever{b.Number}");
						break;
				}
			}

			// A place in the RAM for the count of a repeat (given back at its end, for the next repeat)
			string TakeCounter()
			{
				if (freeCounters.Count > 0)
				{
					string free = freeCounters[^1];
					freeCounters.RemoveAt(freeCounters.Count - 1);
					return free;
				}

				string name = $".count{++counterCount}";
				AddVariable(name, name);
				return name;
			}

			void AddVariable(string name, string asmName)
			{
				if (variables.Count >= MaxVariables) throw Error($"there's no room for {(name.StartsWith(".") ? "the count of this repeat" : name)}: {MpuName} has room for {MaxVariables} variables (and each repeat that's running needs one too)");
				variables.Add(name);
				asmNames[name] = asmName;
			}

			// "a is less than b", and so on: jumps to the given label if it isn't so
			void Condition(List<string> t, int i, string otherwise, int number)
			{
				if (i >= t.Count) throw Error("this needs two things to compare, like x is less than 5");
				string a = t[i];
				int pos = i + 1;
				if (!Is(t, pos, "is")) throw Error("this needs two things to compare, like x is less than 5 (also: is, is not, is more than)");
				pos++;
				string kind = "is";
				if (Is(t, pos, "not"))
				{
					kind = "not";
					pos++;
				}
				else if ((Is(t, pos, "less") || Is(t, pos, "more")) && Is(t, pos + 1, "than"))
				{
					kind = t[pos].ToLowerInvariant();
					pos += 2;
				}

				if (pos != t.Count - 1) throw Error("this needs two things to compare, like x is less than 5 (also: is, is not, is more than)");
				string b = t[pos];

				if (kind == "more") (a, b) = (b, a); // (a > b is the same as b < a)
				LoadAtom(1, a);
				LoadAtom(2, b);

				string yes = $".yes{number}";
				if (IsMpu2)
				{
					Emit("COMPARE R1, R2");
					if (kind == "is") Emit($"JUMP IF NOT ZERO {otherwise}");
					else if (kind == "not") Emit($"JUMP IF ZERO {otherwise}");
					else
					{
						Emit($"JUMP IF LESS {yes}");
						Emit($"JUMP {otherwise}");
						Label(yes);
					}
				}
				else
				{
					if (kind == "not") Emit($"JUMP IF SAME {otherwise}");
					else
					{
						Emit(kind == "is" ? $"JUMP IF SAME {yes}" : $"JUMP IF LESS {yes}");
						Emit($"JUMP {otherwise}");
						Label(yes);
					}
				}
			}

			void Assignment(List<string> t)
			{
				string target = t[0];
				CheckVariableName(target);
				if (t.Count < 3) throw Error($"{target} = needs a number or variable after it, like {target} = 5");

				if (t.Count == 3) LoadAtom(1, t[2]);
				else if (t.Count == 5 && t[3] is "+" or "-" || t.Count == 5 && (Is(t, 3, "and") || Is(t, 3, "or") || Is(t, 3, "xor")))
				{
					LoadAtom(1, t[2]);
					LoadAtom(2, t[4]);
					string op = t[3].ToLowerInvariant() switch { "+" => "ADD", "-" => "SUB", "and" => "AND", "or" => "OR", _ => "XOR" };
					Emit($"{op} R1, R2");
				}
				else if (t.Count == 6 && Is(t, 3, "shifted") && (Is(t, 4, "left") || Is(t, 4, "right")) || t.Count == 7 && Is(t, 3, "shifted") && Is(t, 5, "by"))
				{
					if (!IsMpu2) throw Error("only MPU 2 can shift");
					if (t.Count != 7) throw Error("this needs how far, like x = y shifted left by 2");
					int k = Number(t[6]);
					if (k < 1 || k > 7) throw Error($"a shift goes 1 to 7 places, not {k}");
					LoadAtom(1, t[2]);
					Emit($"SHIFT {t[4].ToUpperInvariant()} R1, {k}");
				}
				else throw Error($"I don't understand what {target} should be. It can be a number or variable, or two of them with +, -, and, or, xor between them{(IsMpu2 ? ", or something shifted left or right by a number" : "")}");

				if (!asmNames.ContainsKey(target)) AddVariable(target, SafeAsmName(target));
				setVariables.Add(target);
				Emit($"STORE R1, [{asmNames[target]}]");
			}

			void CheckVariableName(string name)
			{
				if (!(char.IsLetter(name[0]) || name[0] == '_') || keywords.Contains(name)) throw Error($"{name} can't be the name of a variable");
			}

			// Variable names that are also words of the instructions get something in front of them there
			string SafeAsmName(string name)
			{
				bool clash = InstructionSet.AllWords.Any(w => w[0].Equals(name, StringComparison.OrdinalIgnoreCase)) ||
				             InstructionSet.BoardNames(board).Any(b => b.name.Equals(name, StringComparison.OrdinalIgnoreCase)) ||
				             Regex.IsMatch(name, @"^[Rr]\d+$") || name.Equals("AT", StringComparison.OrdinalIgnoreCase) || name.Equals("ROW", StringComparison.OrdinalIgnoreCase);
				return clash ? "var_" + name : name;
			}

			int Number(string token)
			{
				long n;
				try
				{
					n = Assembler.ParseNumber(token);
				}
				catch (Exception)
				{
					throw Error($"{token} isn't a number");
				}

				if (n > 255) throw Error($"{token} is more than 255, the biggest number that fits");
				return (int)n;
			}

			// A number, a variable, or something on the board, into R1 or R2
			void LoadAtom(int register, string atom)
			{
				string r = "R" + register;
				if (char.IsDigit(atom[0]) || atom[0] == '$' || atom[0] == '%')
				{
					Emit($"LOAD {r}, {Number(atom)}");
					return;
				}

				if (atom.StartsWith("\"")) throw Error("text can only be used with say");
				string lower = atom.ToLowerInvariant();
				switch (lower)
				{
					case "input":
						if (board != Board.MpuBoard) throw Error("MPU Board 2 has no INPUT: use SWITCHES, DIAL, PAD or DICE");
						Emit($"LOAD {r}, [INPUT]");
						return;
					case "dice" or "switches" or "dial" or "pad":
						if (board != Board.MpuBoard2) throw Error($"{lower} is only on MPU Board 2");
						Emit($"LOAD {r}, [{lower.ToUpperInvariant()}]");
						return;
				}

				if (keywords.Contains(atom) || !(char.IsLetter(atom[0]) || atom[0] == '_')) throw Error($"{atom} can't be used here");
				if (!setVariables.Contains(atom)) throw Error($"{atom} is used before it gets a value");
				Emit($"LOAD {r}, [{asmNames[atom]}]");
			}
		}
	}
}
