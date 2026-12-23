using System.Collections.Generic;
using System.Linq;

namespace DLS.Game
{
	// The instructions of MPU 1 and MPU 2: words to rows, and rows to words. (See docs/8-bit-mpu.md and docs/programs.md.)
	public static class InstructionSet
	{
		public enum OperandKind
		{
			Register, // R1
			Number, // 5, or a name
			Address, // [0x10]
			RegisterAddress // [R2]
		}

		public readonly struct Operand
		{
			public readonly OperandKind Kind;
			public readonly int Value; // the register (1 = R1) or the number

			public Operand(OperandKind kind, int value)
			{
				Kind = kind;
				Value = value;
			}
		}

		// Thrown with a message for the player (the assembler adds the line)
		public class WordsException : System.Exception
		{
			public WordsException(string message) : base(message)
			{
			}
		}

		// ---- Names ----
		static readonly string[] mpu1Words = { "NOTHING", "LOAD", "STORE", "ADD", "SUB", "AND", "OR", "XOR", "JUMP", "JUMP IF SAME", "JUMP IF LESS", "CALL", "RETURN" };
		static readonly string[] mpu2OnlyWords = { "MOVE", "COMPARE", "SHIFT LEFT", "SHIFT RIGHT", "JUMP IF ZERO", "JUMP IF NOT ZERO", "JUMP IF NOT SAME", "PUSH", "POP", "RETURN FROM INTERRUPT", "INTERRUPTS ON", "INTERRUPTS OFF" };

		// All the words, longest first (so that JUMP IF SAME isn't taken for JUMP)
		public static readonly string[][] AllWords = mpu1Words.Concat(mpu2OnlyWords).Select(w => w.Split(' ')).OrderByDescending(w => w.Length).ToArray();

		public static bool IsMpu2Only(string word) => mpu2OnlyWords.Contains(word);

		public static readonly (string name, int address)[] MpuBoardNames = { ("OUTPUT", 0x20), ("INPUT", 0x40) };
		public static readonly (string name, int address)[] MpuBoard2Names = { ("DISPLAY", 0x20), ("LIGHTS", 0x21), ("SCREEN", 0x22), ("SWITCHES", 0x40), ("DICE", 0x41), ("DIAL", 0x42), ("PAD", 0x43) };

		public static (string name, int address)[] BoardNames(Board board) => board == Board.MpuBoard ? MpuBoardNames : MpuBoard2Names;

		public static string MpuName(Mpu mpu) => mpu == Mpu.Mpu1 ? "MPU 1" : "MPU 2";

		// ---- Words to rows ----
		public static uint Encode(string word, Operand[] ops, Mpu mpu)
		{
			if (mpu == Mpu.Mpu1 && IsMpu2Only(word)) throw new WordsException($"MPU 1 doesn't have {word} (MPU 2 does)");
			foreach (Operand op in ops)
			{
				if (op.Kind is OperandKind.Register or OperandKind.RegisterAddress) CheckRegister(op.Value, mpu);
			}

			return mpu == Mpu.Mpu1 ? EncodeMpu1(word, ops) : EncodeMpu2(word, ops);
		}

		static void CheckRegister(int r, Mpu mpu)
		{
			int count = mpu == Mpu.Mpu1 ? 2 : 4;
			if (r < 1 || r > count) throw new WordsException($"R{r} isn't a register: {MpuName(mpu)} has {(mpu == Mpu.Mpu1 ? "R1 and R2" : "R1 to R4")}");
		}

		static bool Is(Operand[] ops, params OperandKind[] kinds) => ops.Length == kinds.Length && ops.Select(o => o.Kind).SequenceEqual(kinds);

		static WordsException Needs(string word, Mpu mpu) => new($"{word} needs {Usage(word, mpu)}");

		static string Usage(string word, Mpu mpu) => word switch
		{
			"LOAD" => "a register and a number, like LOAD R1, 5 (or an address, like LOAD R1, [0x10])",
			"STORE" => mpu == Mpu.Mpu1 ? "R1 and an address, like STORE R1, [0x10]" : "a register and an address, like STORE R1, [0x30]",
			"ADD" when mpu == Mpu.Mpu1 => "two registers, like ADD R1, R2 (into R1) or ADD R2, R1 (into R2)",
			"ADD" => "two registers, like ADD R1, R2, or a register and a number, like ADD R1, 5",
			"SUB" when mpu == Mpu.Mpu1 => "R1 and R2, like SUB R1, R2 (into R1), or just R2, like SUB R2 (R1 - R2 into R2)",
			"AND" or "OR" or "XOR" when mpu == Mpu.Mpu1 => $"two registers, like {word} R1, R2 (into R1) or {word} R2, R1 (into R2)",
			"SUB" or "AND" or "OR" or "XOR" or "MOVE" or "COMPARE" => $"two registers, like {word} R1, R2",
			"SHIFT LEFT" or "SHIFT RIGHT" => $"a register and how far, like {word} R1, 1",
			"PUSH" or "POP" => $"a register, like {word} R1",
			"CALL" => "a row, like CALL multiply",
			_ when word.StartsWith("JUMP") => $"a row, like {word} loop",
			_ => "nothing after it"
		};

		static uint Row(int high, int low) => (uint)((high << 8) | low);

		static uint EncodeMpu1(string word, Operand[] ops)
		{
			switch (word)
			{
				case "NOTHING" when ops.Length == 0: return 0;
				case "RETURN" when ops.Length == 0: return 0x8100;
				case "LOAD":
				{
					if (ops.Length == 2 && ops[0].Kind == OperandKind.Register)
					{
						int reg = ops[0].Value == 1 ? 0 : 0x10;
						if (ops[1].Kind == OperandKind.Number) return Row(0x24 | reg, ops[1].Value);
						if (ops[1].Kind == OperandKind.Address) return Row(0x20 | reg, ops[1].Value);
						if (ops[1].Kind == OperandKind.RegisterAddress)
						{
							if (ops[1].Value != 2) throw new WordsException("MPU 1 can only use the address in R2, like LOAD R1, [R2]");
							return Row(0x21 | reg, 0);
						}
					}

					break;
				}
				case "STORE":
				{
					if (ops.Length == 2 && ops[0].Kind == OperandKind.Register)
					{
						if (ops[0].Value != 1) throw new WordsException("MPU 1 can only store R1, like STORE R1, [0x10]");
						if (ops[1].Kind is OperandKind.Address or OperandKind.Number) return Row(0x40, ops[1].Value);
						if (ops[1].Kind == OperandKind.RegisterAddress)
						{
							if (ops[1].Value != 2) throw new WordsException("MPU 1 can only use the address in R2, like STORE R1, [R2]");
							return 0x4100;
						}
					}

					break;
				}
				case "ADD" or "AND" or "OR" or "XOR":
				{
					if (Is(ops, OperandKind.Register, OperandKind.Register) && ops[0].Value != ops[1].Value)
					{
						int op = word switch { "ADD" => 0x28, "AND" => 0x29, "OR" => 0x2A, _ => 0x2B };
						return Row(op | (ops[0].Value == 2 ? 0x10 : 0), 0);
					}

					break;
				}
				case "SUB":
				{
					if (Is(ops, OperandKind.Register, OperandKind.Register) && ops[0].Value == 1 && ops[1].Value == 2) return 0x2C00;
					if (Is(ops, OperandKind.Register) && ops[0].Value == 2) return 0x3C00;
					if (Is(ops, OperandKind.Register, OperandKind.Register) && ops[0].Value == 2 && ops[1].Value == 1)
					{
						throw new WordsException("MPU 1 can only take R2 away from R1: SUB R1, R2 puts the answer in R1, and SUB R2 puts it in R2");
					}

					break;
				}
				case "JUMP" or "JUMP IF SAME" or "JUMP IF LESS" or "CALL":
				{
					if (Is(ops, OperandKind.Number))
					{
						int op = word switch { "JUMP" => 0x80, "JUMP IF SAME" => 0x8C, "JUMP IF LESS" => 0x9C, _ => 0x82 };
						return Row(op, ops[0].Value);
					}

					break;
				}
			}

			throw Needs(word, Mpu.Mpu1);
		}

		static uint EncodeMpu2(string word, Operand[] ops)
		{
			int D(int i) => (ops[i].Value - 1) << 2;
			int S(int i) => ops[i].Value - 1;

			switch (word)
			{
				case "NOTHING" when ops.Length == 0: return 0;
				case "RETURN" when ops.Length == 0: return 0xD000;
				case "RETURN FROM INTERRUPT" when ops.Length == 0: return 0xF000;
				case "INTERRUPTS ON" when ops.Length == 0: return 0xF100;
				case "INTERRUPTS OFF" when ops.Length == 0: return 0xF200;
				case "LOAD":
				{
					if (Is(ops, OperandKind.Register, OperandKind.Number)) return Row(0x10 | D(0), ops[1].Value);
					if (Is(ops, OperandKind.Register, OperandKind.Address)) return Row(0x20 | D(0), ops[1].Value);
					if (Is(ops, OperandKind.Register, OperandKind.RegisterAddress)) return Row(0x30 | D(0) | S(1), 0);
					break;
				}
				case "STORE":
				{
					if (Is(ops, OperandKind.Register, OperandKind.Address) || Is(ops, OperandKind.Register, OperandKind.Number)) return Row(0x40 | D(0), ops[1].Value);
					if (Is(ops, OperandKind.Register, OperandKind.RegisterAddress)) return Row(0x50 | D(0) | S(1), 0);
					break;
				}
				case "ADD" when Is(ops, OperandKind.Register, OperandKind.Number):
					return Row(0x70 | D(0), ops[1].Value);
				case "ADD" or "SUB" or "AND" or "OR" or "XOR" or "MOVE" or "COMPARE":
				{
					if (Is(ops, OperandKind.Register, OperandKind.Register))
					{
						int fn = word switch { "ADD" => 0x00, "SUB" => 0x04, "AND" => 0x01, "OR" => 0x02, "XOR" => 0x03, "MOVE" => 0x12, _ => 0x84 };
						return Row(0x60 | D(0) | S(1), fn);
					}

					break;
				}
				case "SHIFT LEFT" or "SHIFT RIGHT":
				{
					if (Is(ops, OperandKind.Register, OperandKind.Number))
					{
						int k = ops[1].Value;
						if (k < 1 || k > 7) throw new WordsException($"{word} goes 1 to 7 places, not {k}");
						return Row(0x60 | D(0), (word == "SHIFT LEFT" ? 0x0C : 0x08) | (k << 4));
					}

					break;
				}
				case "JUMP" or "JUMP IF ZERO" or "JUMP IF SAME" or "JUMP IF NOT ZERO" or "JUMP IF NOT SAME" or "JUMP IF LESS" or "CALL":
				{
					if (Is(ops, OperandKind.Number))
					{
						int op = word switch { "JUMP" => 0x80, "JUMP IF ZERO" or "JUMP IF SAME" => 0x90, "JUMP IF NOT ZERO" or "JUMP IF NOT SAME" => 0xA0, "JUMP IF LESS" => 0xB0, _ => 0xC0 };
						return Row(op, ops[0].Value);
					}

					break;
				}
				case "PUSH" or "POP":
				{
					if (Is(ops, OperandKind.Register)) return Row(0xE0 | D(0) | (word == "POP" ? 1 : 0), 0);
					break;
				}
			}

			throw Needs(word, Mpu.Mpu2);
		}

		// ---- Rows to words ----
		public static string Decode(uint row, Mpu mpu, Board? board)
		{
			string words = row > 0xFFFF ? null : mpu == Mpu.Mpu1 ? DecodeMpu1(row, board) : DecodeMpu2(row, board);
			return words ?? "ROW " + (row & 0xFFFF).ToString("X4");
		}

		static string Address(int n, Board? board)
		{
			if (board != null)
			{
				foreach ((string name, int address) in BoardNames(board.Value))
				{
					if (address == n) return $"[{name}]";
				}
			}

			return $"[0x{n:X2}]";
		}

		static string RowNumber(int n) => $"0x{n:X2}";

		static string DecodeMpu1(uint row, Board? board)
		{
			int high = (int)(row >> 8), n = (int)(row & 0xFF);
			return high switch
			{
				0x00 when n == 0 => "NOTHING",
				0x24 => $"LOAD R1, {n}",
				0x34 => $"LOAD R2, {n}",
				0x20 => $"LOAD R1, {Address(n, board)}",
				0x30 => $"LOAD R2, {Address(n, board)}",
				0x21 when n == 0 => "LOAD R1, [R2]",
				0x31 when n == 0 => "LOAD R2, [R2]",
				0x40 => $"STORE R1, {Address(n, board)}",
				0x41 when n == 0 => "STORE R1, [R2]",
				0x28 when n == 0 => "ADD R1, R2",
				0x38 when n == 0 => "ADD R2, R1",
				0x29 when n == 0 => "AND R1, R2",
				0x39 when n == 0 => "AND R2, R1",
				0x2A when n == 0 => "OR R1, R2",
				0x3A when n == 0 => "OR R2, R1",
				0x2B when n == 0 => "XOR R1, R2",
				0x3B when n == 0 => "XOR R2, R1",
				0x2C when n == 0 => "SUB R1, R2",
				0x3C when n == 0 => "SUB R2",
				0x80 => $"JUMP {RowNumber(n)}",
				0x8C => $"JUMP IF SAME {RowNumber(n)}",
				0x9C => $"JUMP IF LESS {RowNumber(n)}",
				0x82 => $"CALL {RowNumber(n)}",
				0x81 when n == 0 => "RETURN",
				_ => null
			};
		}

		static string DecodeMpu2(uint row, Board? board)
		{
			int op = (int)(row >> 12), d = (int)(row >> 10) & 3, s = (int)(row >> 8) & 3, n = (int)(row & 0xFF);
			string rd = "R" + (d + 1), rs = "R" + (s + 1);

			switch (op)
			{
				case 0x0: return row == 0 ? "NOTHING" : null;
				case 0x1: return s == 0 ? $"LOAD {rd}, {n}" : null;
				case 0x2: return s == 0 ? $"LOAD {rd}, {Address(n, board)}" : null;
				case 0x3: return n == 0 ? $"LOAD {rd}, [{rs}]" : null;
				case 0x4: return s == 0 ? $"STORE {rd}, {Address(n, board)}" : null;
				case 0x5: return n == 0 ? $"STORE {rd}, [{rs}]" : null;
				case 0x6:
				{
					string fn = n switch { 0x00 => "ADD", 0x04 => "SUB", 0x01 => "AND", 0x02 => "OR", 0x03 => "XOR", 0x12 => "MOVE", 0x84 => "COMPARE", _ => null };
					if (fn != null) return $"{fn} {rd}, {rs}";
					int k = (n >> 4) & 7;
					if (s == 0 && k > 0 && (n & 0x8F) == 0x0C) return $"SHIFT LEFT {rd}, {k}";
					if (s == 0 && k > 0 && (n & 0x8F) == 0x08) return $"SHIFT RIGHT {rd}, {k}";
					return null;
				}
				case 0x7: return s == 0 ? $"ADD {rd}, {n}" : null;
				case >= 0x8 and <= 0xC:
				{
					if (d != 0 || s != 0) return null;
					string word = op switch { 0x8 => "JUMP", 0x9 => "JUMP IF ZERO", 0xA => "JUMP IF NOT ZERO", 0xB => "JUMP IF LESS", _ => "CALL" };
					return $"{word} {RowNumber(n)}";
				}
				case 0xD: return row == 0xD000 ? "RETURN" : null;
				case 0xE: return n == 0 && s <= 1 ? $"{(s == 0 ? "PUSH" : "POP")} {rd}" : null;
				default:
					return row switch { 0xF000 => "RETURN FROM INTERRUPT", 0xF100 => "INTERRUPTS ON", 0xF200 => "INTERRUPTS OFF", _ => null };
			}
		}
	}
}
