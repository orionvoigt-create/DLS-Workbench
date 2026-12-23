using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using static DLS.Game.InstructionSet;

namespace DLS.Game
{
	// Turns a program written in words (INSTRUCTIONS) into ROM rows, and rows back into words.
	// One instruction per line. Comments start with ; or //. Labels end with a colon. NAME = number gives a number a name.
	// Numbers: 42, 0x2A, 2Ah, $2A, %00101010. AT row: the next instruction goes in that row. ROW 2405: a row as it is (in hex).
	public static class Assembler
	{
		enum TokenType
		{
			Word,
			Number,
			Symbol
		}

		readonly struct Token
		{
			public readonly TokenType Type;
			public readonly string Text;

			public Token(TokenType type, string text)
			{
				Type = type;
				Text = text;
			}

			public bool IsSymbol(char c) => Type == TokenType.Symbol && Text[0] == c;
			public string Upper => Text.ToUpperInvariant();
		}

		// A number that may still need names (labels can come further down)
		class Expression
		{
			public readonly List<(int sign, Token term)> Terms = new();
			public string Text => string.Concat(Terms.Select((t, i) => (i == 0 ? (t.sign < 0 ? "-" : "") : t.sign < 0 ? " - " : " + ") + t.term.Text));
		}

		class ParsedOperand
		{
			public OperandKind Kind;
			public int Register;
			public Expression Number;
		}

		class Line
		{
			public int LineNumber;
			public int Row;
			public string Word;
			public ParsedOperand[] Operands;
			public uint? RawRow;
		}

		class AssemblyError : Exception
		{
			public AssemblyError(string message) : base(message)
			{
			}
		}

		public static string Disassemble(uint row, Mpu mpu, Board? board = null) => Decode(row, mpu, board);

		public static ProgramResult Assemble(string source, Mpu mpu, Board board)
		{
			string[] sourceLines = (source ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
			Dictionary<string, int> names = new(StringComparer.OrdinalIgnoreCase); // labels and numbers with names
			Dictionary<string, int> nameLines = new(StringComparer.OrdinalIgnoreCase);
			List<Line> lines = new();
			ProgramResult result = new();
			List<string> pendingLabels = new();
			int row = 0;
			int firstLineTooFar = 0;

			// ---- 1) Read the lines: labels, names, and which row each instruction goes in ----
			for (int i = 0; i < sourceLines.Length; i++)
			{
				int lineNumber = i + 1;
				try
				{
					(string code, string comment) = SplitComment(sourceLines[i]);
					List<Token> tokens = Tokenize(code);
					int pos = 0;

					// Labels
					while (pos + 1 < tokens.Count && tokens[pos].Type == TokenType.Word && tokens[pos + 1].IsSymbol(':'))
					{
						string label = tokens[pos].Text;
						if (IsRegisterName(label) || IsWordStart(label)) throw new AssemblyError($"{label} can't be a label, since it's one of the words of the instructions");
						AddName(label, row);
						pendingLabels.Add(label);
						pos += 2;
					}

					if (pos >= tokens.Count)
					{
						continue;
					}

					// NAME = number
					if (tokens[pos].Type == TokenType.Word && pos + 1 < tokens.Count && tokens[pos + 1].IsSymbol('='))
					{
						string name = tokens[pos].Text;
						if (IsRegisterName(name) || IsWordStart(name)) throw new AssemblyError($"{name} can't be a name, since it's one of the words of the instructions");
						pos += 2;
						Expression value = ParseExpression(tokens, ref pos);
						ExpectEnd(tokens, pos);
						AddName(name, Evaluate(value, names, board, true, 0, 255));
						continue;
					}

					string first = tokens[pos].Upper;

					// AT row
					if (first == "AT" && tokens[pos].Type == TokenType.Word)
					{
						pos++;
						Expression at = ParseExpression(tokens, ref pos);
						ExpectEnd(tokens, pos);
						int target = Evaluate(at, names, board, true, 0, int.MaxValue);
						if (target >= ProgramResult.RomRows) throw new AssemblyError($"AT {at.Text} is past the last row of the ROM (0xFF)");
						if (target < row) throw new AssemblyError($"AT {at.Text} goes back to rows that are already used (the program is at row 0x{row:X2} by now)");
						row = target;
						foreach (string label in pendingLabels) names[label] = row; // (labels just above it belong to the new row)
						continue;
					}

					Line line = new() { LineNumber = lineNumber, Row = row };

					// ROW 2405 (in hex)
					if (first == "ROW" && tokens[pos].Type == TokenType.Word)
					{
						pos++;
						if (pos >= tokens.Count) throw new AssemblyError("ROW needs the row in hex, like ROW 2405");
						line.RawRow = ParseRawRow(tokens[pos]);
						ExpectEnd(tokens, pos + 1);
					}
					else
					{
						line.Word = MatchWord(tokens, ref pos);
						line.Operands = ParseOperands(tokens, pos);
					}

					if (row >= ProgramResult.RomRows && firstLineTooFar == 0) firstLineTooFar = lineNumber;
					if (row < ProgramResult.RomRows) result.RowNotes[row] = MakeNote(pendingLabels, comment);
					pendingLabels.Clear();
					lines.Add(line);
					row++;
				}
				catch (AssemblyError e)
				{
					return ProgramResult.Fail(lineNumber, e.Message);
				}
				catch (WordsException e)
				{
					return ProgramResult.Fail(lineNumber, e.Message);
				}

				void AddName(string name, int value)
				{
					if (nameLines.TryGetValue(name, out int otherLine)) throw new AssemblyError($"there's already a label or name called {name} (on line {otherLine})");
					names[name] = value;
					nameLines[name] = lineNumber;
				}
			}

			if (row > ProgramResult.RomRows) return ProgramResult.Fail(firstLineTooFar, $"the program needs {row} rows, but the ROM has {ProgramResult.RomRows}");

			// ---- 2) Turn each instruction into its row ----
			foreach (Line line in lines)
			{
				try
				{
					if (line.RawRow != null)
					{
						result.Rows[line.Row] = line.RawRow.Value;
						continue;
					}

					Operand[] ops = line.Operands.Select(o => o.Kind switch
					{
						OperandKind.Register or OperandKind.RegisterAddress => new Operand(o.Kind, o.Register),
						_ => new Operand(o.Kind, Evaluate(o.Number, names, board, false, 0, 255))
					}).ToArray();
					result.Rows[line.Row] = Encode(line.Word, ops, mpu);
				}
				catch (AssemblyError e)
				{
					return ProgramResult.Fail(line.LineNumber, e.Message);
				}
				catch (WordsException e)
				{
					return ProgramResult.Fail(line.LineNumber, e.Message);
				}
			}

			result.RowCount = row;
			// Notes only for rows that are used
			for (int i = row; i < ProgramResult.RomRows; i++) result.RowNotes[i] = "";
			return result;
		}

		// ---- Reading a line ----
		static (string code, string comment) SplitComment(string line)
		{
			int semicolon = line.IndexOf(';');
			int slashes = line.IndexOf("//", StringComparison.Ordinal);
			int start = semicolon < 0 ? slashes : slashes < 0 ? semicolon : Math.Min(semicolon, slashes);
			if (start < 0) return (line, "");
			string comment = line.Substring(start + (start == slashes ? 2 : 1)).Trim();
			return (line.Substring(0, start), comment);
		}

		// (labels that start with a dot aren't shown: the simple language makes those)
		static string MakeNote(List<string> labels, string comment)
		{
			string labelText = string.Join(": ", labels.Where(l => !l.StartsWith(".")));
			if (labelText.Length == 0) return comment;
			return comment.Length == 0 ? labelText : labelText + ": " + comment;
		}

		static List<Token> Tokenize(string code)
		{
			List<Token> tokens = new();
			int i = 0;
			while (i < code.Length)
			{
				char c = code[i];
				if (char.IsWhiteSpace(c))
				{
					i++;
				}
				else if (char.IsLetter(c) || c == '_' || c == '.')
				{
					int start = i;
					while (i < code.Length && (char.IsLetterOrDigit(code[i]) || code[i] == '_' || code[i] == '.')) i++;
					tokens.Add(new Token(TokenType.Word, code.Substring(start, i - start)));
				}
				else if (char.IsDigit(c) || c == '$' || c == '%')
				{
					int start = i;
					i++;
					while (i < code.Length && (char.IsLetterOrDigit(code[i]) || code[i] == '_')) i++;
					tokens.Add(new Token(TokenType.Number, code.Substring(start, i - start)));
				}
				else if ("[],+-=:".IndexOf(c) >= 0)
				{
					tokens.Add(new Token(TokenType.Symbol, c.ToString()));
					i++;
				}
				else
				{
					throw new AssemblyError($"I don't know what {c} means here");
				}
			}

			return tokens;
		}

		static bool IsRegisterName(string word) => word.Length >= 2 && (word[0] == 'R' || word[0] == 'r') && word.Skip(1).All(char.IsDigit);

		// (AT and ROW may still be used as names: a line that starts with them is only read as AT or ROW if no = follows)
		static bool IsWordStart(string word) => AllWords.Any(w => w[0].Equals(word, StringComparison.OrdinalIgnoreCase));

		// The words of an instruction, like JUMP IF SAME
		static string MatchWord(List<Token> tokens, ref int pos)
		{
			foreach (string[] words in AllWords)
			{
				if (pos + words.Length > tokens.Count) continue;
				bool match = true;
				for (int i = 0; i < words.Length && match; i++)
				{
					match = tokens[pos + i].Type == TokenType.Word && tokens[pos + i].Upper == words[i];
				}

				if (match)
				{
					pos += words.Length;
					return string.Join(" ", words);
				}
			}

			Token t = tokens[pos];
			throw new AssemblyError(t.Type == TokenType.Word ? $"I don't know the word {t.Text}" : $"a line should start with an instruction, like LOAD, not with {t.Text}");
		}

		static ParsedOperand[] ParseOperands(List<Token> tokens, int pos)
		{
			List<ParsedOperand> operands = new();
			while (pos < tokens.Count)
			{
				if (operands.Count > 0 && tokens[pos].IsSymbol(','))
				{
					pos++;
					if (pos >= tokens.Count) throw new AssemblyError("there's nothing after the comma");
				}

				ParsedOperand op = new();
				if (tokens[pos].IsSymbol('['))
				{
					pos++;
					if (pos < tokens.Count && tokens[pos].Type == TokenType.Word && IsRegisterName(tokens[pos].Text))
					{
						op.Kind = OperandKind.RegisterAddress;
						op.Register = int.Parse(tokens[pos].Text.Substring(1));
						pos++;
					}
					else
					{
						op.Kind = OperandKind.Address;
						op.Number = ParseExpression(tokens, ref pos);
					}

					if (pos >= tokens.Count || !tokens[pos].IsSymbol(']')) throw new AssemblyError("a [ needs a ] after it, like [0x10]");
					pos++;
				}
				else if (tokens[pos].Type == TokenType.Word && IsRegisterName(tokens[pos].Text))
				{
					op.Kind = OperandKind.Register;
					op.Register = int.Parse(tokens[pos].Text.Substring(1));
					pos++;
				}
				else
				{
					op.Kind = OperandKind.Number;
					op.Number = ParseExpression(tokens, ref pos);
				}

				operands.Add(op);
				if (pos < tokens.Count && !tokens[pos].IsSymbol(',') && !tokens[pos].IsSymbol('[') && tokens[pos].Type == TokenType.Symbol)
				{
					throw new AssemblyError($"I don't know what {tokens[pos].Text} means here");
				}
			}

			return operands.ToArray();
		}

		static Expression ParseExpression(List<Token> tokens, ref int pos)
		{
			Expression e = new();
			int sign = 1;
			if (pos < tokens.Count && tokens[pos].IsSymbol('-'))
			{
				sign = -1;
				pos++;
			}

			while (true)
			{
				if (pos >= tokens.Count || tokens[pos].Type == TokenType.Symbol) throw new AssemblyError("a number or name is missing");
				e.Terms.Add((sign, tokens[pos]));
				pos++;
				if (pos < tokens.Count && (tokens[pos].IsSymbol('+') || tokens[pos].IsSymbol('-')))
				{
					sign = tokens[pos].IsSymbol('+') ? 1 : -1;
					pos++;
				}
				else return e;
			}
		}

		static void ExpectEnd(List<Token> tokens, int pos)
		{
			if (pos < tokens.Count) throw new AssemblyError($"I don't know what {tokens[pos].Text} means here");
		}

		static int Evaluate(Expression e, Dictionary<string, int> names, Board board, bool onlyNamesAbove, int min, int max)
		{
			long total = 0;
			foreach ((int sign, Token term) in e.Terms)
			{
				long value;
				if (term.Type == TokenType.Number) value = ParseNumber(term.Text);
				else if (names.TryGetValue(term.Text, out int named)) value = named;
				else
				{
					int boardIndex = Array.FindIndex(BoardNames(board), b => b.name.Equals(term.Text, StringComparison.OrdinalIgnoreCase));
					if (boardIndex >= 0) value = BoardNames(board)[boardIndex].address;
					else if (IsRegisterName(term.Text)) throw new AssemblyError($"{term.Text} is a register, but a number is needed here");
					else throw new AssemblyError(onlyNamesAbove ? $"there's no name called {term.Text} above this line" : $"there's no label called {term.Text}");
				}

				total += sign * value;
			}

			if (total > max) throw new AssemblyError(max == 255 ? $"{(e.Terms.Count == 1 ? e.Text : e.Text + " is " + total + ", which")} is more than 255, the biggest number that fits" : $"{e.Text} is too big");
			if (total < min) throw new AssemblyError($"{e.Text} is less than 0");
			return (int)total;
		}

		public static long ParseNumber(string text)
		{
			string t = text.Replace("_", "");
			try
			{
				if (t.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) return long.Parse(t.Substring(2), NumberStyles.HexNumber);
				if (t.StartsWith("0b", StringComparison.OrdinalIgnoreCase)) return Convert.ToInt64(t.Substring(2), 2);
				if (t.StartsWith("$")) return long.Parse(t.Substring(1), NumberStyles.HexNumber);
				if (t.StartsWith("%")) return Convert.ToInt64(t.Substring(1), 2);
				if (t.EndsWith("h", StringComparison.OrdinalIgnoreCase)) return long.Parse(t.Substring(0, t.Length - 1), NumberStyles.HexNumber);
				return long.Parse(t, NumberStyles.None, CultureInfo.InvariantCulture);
			}
			catch (Exception e) when (e is FormatException or OverflowException or ArgumentException)
			{
				throw new AssemblyError($"{text} isn't a number (numbers look like 42, 0x2A, 2Ah, $2A or %00101010)");
			}
		}

		static uint ParseRawRow(Token token)
		{
			string t = token.Text;
			bool plainHex = t.Length > 0 && t.All(Uri.IsHexDigit);
			long value;
			if (plainHex) value = long.Parse(t, NumberStyles.HexNumber);
			else if (token.Type == TokenType.Number) value = ParseNumber(t);
			else throw new AssemblyError("ROW needs the row in hex, like ROW 2405");
			if (value > 0xFFFF) throw new AssemblyError($"{t} doesn't fit in a row (the biggest is FFFF)");
			return (uint)value;
		}

		// ---- Rows to text (for the ROWS list and VIEW AS INSTRUCTIONS) ----
		public static string DisassembleProgram(uint[] rows, int count, Mpu mpu, Board? board, string[] notes = null)
		{
			StringBuilder sb = new();
			for (int i = 0; i < count; i++)
			{
				string note = notes != null && i < notes.Length ? notes[i] : "";
				sb.Append(Disassemble(rows[i], mpu, board));
				if (!string.IsNullOrEmpty(note)) sb.Append(" ; ").Append(note);
				sb.Append('\n');
			}

			return sb.ToString();
		}
	}
}
