using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Simulation;
using Seb.Vis.Text.Rendering;

namespace DLS.Game
{
	// Describes what a chip does, from its truth table: the shortest formula for each output, a sentence, and the name of the kind of chip
	// (if it's a well known one). Formulas go up to 6 input bits; the other two up to the size of a truth table.
	public static class Explainer
	{
		public const int MaxFormulaInputBits = 6;
		const int MaxTermsInSentence = 3;

		// ---- Formula ----

		// Shortest sum of products for each bit of the output, such as "Y = A·B̄ + Ā·B" (null if there are too many inputs, or if the outputs depend on memory)
		public static string Formula(TruthTable.Result table, int output)
		{
			if (!HasTable(table) || table.DependsOnMemory) return null;
			Bits bits = new(table);
			if (bits.InputCount > MaxFormulaInputBits) return null;

			List<string> lines = new();
			foreach (int outputBit in bits.BitsOfOutput(output))
			{
				List<Term> terms = Minimise(bits, outputBit);
				string sum = terms.Count == 0 ? "0" : terms.Count == 1 && terms[0].Mask == 0 ? "1" : string.Join(" + ", terms.Select(t => TermText(bits, t)));
				lines.Add(bits.OutputBitNames[outputBit] + " = " + sum);
			}

			return string.Join("\n", lines);
		}

		static string TermText(Bits bits, Term term)
		{
			List<string> literals = new();
			for (int v = 0; v < bits.InputCount; v++)
			{
				if ((term.Mask & bits.VarMask(v)) == 0) continue;
				bool on = (term.Value & bits.VarMask(v)) != 0;
				literals.Add(on ? bits.InputBitNames[v] : AddBar(bits.InputBitNames[v]));
			}

			return string.Join("·", literals);
		}

		// Name with a line over it (keeps subscripts)
		public static string AddBar(string name)
		{
			char[] chars = name.ToCharArray();
			for (int i = 0; i < chars.Length; i++)
			{
				char plain = StyledChar.Parse(chars[i], out CharStyle style);
				chars[i] = StyledChar.Create(plain, style | CharStyle.Bar);
			}

			return new string(chars);
		}

		// A product of some of the inputs: Mask says which inputs are part of it, and Value whether each of those is on or off
		struct Term
		{
			public int Value, Mask;
			public Term(int value, int mask) => (Value, Mask) = (value, mask);
		}

		// Quine-McCluskey: find all prime implicants, then the smallest set of them that covers every row where the output is on
		static List<Term> Minimise(Bits bits, int outputBit)
		{
			List<int> onRows = new();
			HashSet<int> careless = new();
			for (int row = 0; row < bits.RowCount; row++)
			{
				int state = bits.Output(row, outputBit);
				if (state == 1) onRows.Add(row);
				else if (state < 0) careless.Add(row); // (unknown values don't matter)
			}

			List<Term> chosen = MinimiseRows(bits.InputCount, onRows, careless).Select(t => new Term(t.Value, t.Mask)).ToList();
			chosen.Sort((a, b) => CompareTerms(bits, a, b));
			return chosen;
		}

		// The fewest products of inputs (then the fewest inputs in them) that are on for every row in onRows, and off for every other row that isn't careless.
		// Rows are numbered by their inputs, the first input having the highest bit; Mask says which inputs are part of a product, and Value whether each of those is on.
		public static List<(int Mask, int Value)> MinimiseRows(int inputCount, IList<int> onRows, ICollection<int> careless)
		{
			int all = (1 << inputCount) - 1;
			if (onRows.Count == 0) return new List<(int, int)>();

			// Combine terms that differ in one input, until nothing can be combined anymore
			HashSet<Term> current = new(onRows.Concat(careless).Select(r => new Term(r, all)));
			HashSet<Term> primes = new();
			while (current.Count > 0)
			{
				HashSet<Term> next = new();
				HashSet<Term> combined = new();
				Term[] list = current.ToArray();
				for (int i = 0; i < list.Length; i++)
				{
					for (int j = i + 1; j < list.Length; j++)
					{
						if (list[i].Mask != list[j].Mask) continue;
						int diff = list[i].Value ^ list[j].Value;
						if (diff == 0 || (diff & (diff - 1)) != 0) continue;
						next.Add(new Term(list[i].Value & ~diff, list[i].Mask & ~diff));
						combined.Add(list[i]);
						combined.Add(list[j]);
					}
				}

				foreach (Term t in list)
				{
					if (!combined.Contains(t)) primes.Add(t);
				}

				current = next;
			}

			// Choose: terms that are the only one covering some row first, then the smallest number of others (or as few as can be found quickly)
			List<Term> primeList = primes.Where(p => onRows.Any(r => Covers(p, r))).ToList();
			List<Term> chosen = new();
			HashSet<int> uncovered = new(onRows);

			foreach (int row in onRows)
			{
				Term[] covering = primeList.Where(p => Covers(p, row)).ToArray();
				if (covering.Length == 1 && !chosen.Contains(covering[0])) chosen.Add(covering[0]);
			}

			uncovered.RemoveWhere(r => chosen.Any(c => Covers(c, r)));
			List<Term> rest = primeList.Where(p => !chosen.Contains(p) && uncovered.Any(r => Covers(p, r))).ToList();

			if (uncovered.Count > 0)
			{
				List<Term> best = null;
				if (rest.Count <= 16)
				{
					// Smallest combination (fewest terms, then fewest inputs)
					for (int combo = 1; combo < 1 << rest.Count; combo++)
					{
						List<Term> pick = Enumerable.Range(0, rest.Count).Where(i => (combo & (1 << i)) != 0).Select(i => rest[i]).ToList();
						if (best != null && (pick.Count > best.Count || (pick.Count == best.Count && Literals(pick) >= Literals(best)))) continue;
						if (uncovered.All(r => pick.Any(p => Covers(p, r)))) best = pick;
					}
				}
				else
				{
					// Too many to try them all: keep taking the term that covers the most rows
					best = new List<Term>();
					HashSet<int> left = new(uncovered);
					while (left.Count > 0)
					{
						Term t = rest.OrderByDescending(p => left.Count(r => Covers(p, r))).ThenBy(p => Popcount(p.Mask)).First();
						best.Add(t);
						left.RemoveWhere(r => Covers(t, r));
					}
				}

				chosen.AddRange(best);
			}

			return chosen.Select(t => (t.Mask, t.Value)).ToList();

			static bool Covers(Term t, int row) => (row & t.Mask) == t.Value;
			static int Literals(List<Term> terms) => terms.Sum(t => Popcount(t.Mask));
		}

		// Order in which terms are written: input by input, those with the input on first, then off, then without it
		static int CompareTerms(Bits bits, Term a, Term b)
		{
			for (int v = 0; v < bits.InputCount; v++)
			{
				int rankA = Rank(a, bits.VarMask(v)), rankB = Rank(b, bits.VarMask(v));
				if (rankA != rankB) return rankA.CompareTo(rankB);
			}

			return 0;

			static int Rank(Term t, int mask) => (t.Mask & mask) == 0 ? 2 : (t.Value & mask) != 0 ? 0 : 1;
		}

		static int Popcount(int x)
		{
			int count = 0;
			for (; x != 0; x &= x - 1) count++;
			return count;
		}

		// ---- Sentence ----

		public static string Sentence(TruthTable.Result table, int output)
		{
			if (table == null) return null;
			if (table.TooBig != null) return table.TooBig;
			string name = table.OutputNames[output];
			if (table.DependsOnMemory) return $"{name} depends on what's stored, not only on the inputs.";

			Bits bits = new(table);
			int[] outputBits = bits.BitsOfOutput(output);
			if (outputBits.Length > 4) return $"{name} has {outputBits.Length} bits. The table shows what each combination gives.";
			return string.Join("\n", outputBits.Select(b => BitSentence(bits, b)));
		}

		static string BitSentence(Bits bits, int outputBit)
		{
			string y = bits.OutputBitNames[outputBit];
			int[] vars = bits.InputsThatMatter(outputBit);
			string[] names = vars.Select(v => bits.InputBitNames[v]).ToArray();

			if (vars.Length == 0) return $"{y} is always " + (bits.Output(0, outputBit) == 1 ? "on" : "off");

			Pattern pattern = FindPattern(bits, outputBit, vars);
			string list = vars.Length == 2 ? $"{names[0]} and {names[1]}" : string.Join(", ", names.Take(names.Length - 1)) + " and " + names[^1];

			switch (pattern)
			{
				case Pattern.Same: return $"{y} follows {names[0]}";
				case Pattern.Not: return $"{y} is on when {names[0]} is off";
				case Pattern.And: return vars.Length == 2 ? $"{y} is on when {list} are both on" : $"{y} is on when {list} are all on";
				case Pattern.Or: return vars.Length == 2 ? $"{y} is on when {names[0]} or {names[1]} is on" : $"{y} is on when any of {list} is on";
				case Pattern.Xor: return vars.Length == 2 ? $"{y} is on when {list} differ" : $"{y} is on when an odd number of {list} are on";
				case Pattern.Nand: return vars.Length == 2 ? $"{y} is off only when {list} are both on" : $"{y} is off only when {list} are all on";
				case Pattern.Nor: return vars.Length == 2 ? $"{y} is on only when {list} are both off" : $"{y} is on only when {list} are all off";
				case Pattern.Xnor: return vars.Length == 2 ? $"{y} is on when {list} are the same" : $"{y} is on when an even number of {list} are on";
				case Pattern.Majority: return $"{y} is on when most of {list} are on";
			}

			// One input chooses between two others
			if (FindSelection(bits, outputBit, vars, out int select, out int whenOn, out int whenOff))
			{
				return $"{y} is {bits.InputBitNames[whenOn]} when {bits.InputBitNames[select]} is on, and {bits.InputBitNames[whenOff]} when it's off";
			}

			// Otherwise, term by term
			if (bits.InputCount <= MaxFormulaInputBits)
			{
				List<Term> terms = Minimise(bits, outputBit);
				if (terms.Count <= MaxTermsInSentence)
				{
					return $"{y} is on when " + string.Join(", or when ", terms.Select(t => TermSentence(bits, t)));
				}
			}

			int onCount = Enumerable.Range(0, bits.RowCount).Count(r => bits.Output(r, outputBit) == 1);
			return $"{y} is on in {onCount} of the {bits.RowCount} combinations";
		}

		static string TermSentence(Bits bits, Term term)
		{
			List<string> parts = new();
			for (int v = 0; v < bits.InputCount; v++)
			{
				if ((term.Mask & bits.VarMask(v)) == 0) continue;
				parts.Add(bits.InputBitNames[v] + ((term.Value & bits.VarMask(v)) != 0 ? " is on" : " is off"));
			}

			return parts.Count == 1 ? parts[0] : string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[^1];
		}

		enum Pattern
		{
			None,
			Same,
			Not,
			And,
			Or,
			Xor,
			Nand,
			Nor,
			Xnor,
			Majority
		}

		// Is the output a simple function of the given inputs (which are all the inputs that it depends on)?
		static Pattern FindPattern(Bits bits, int outputBit, int[] vars)
		{
			bool same = true, not = true, and = true, or = true, xor = true, majority = vars.Length >= 3 && vars.Length % 2 == 1;

			for (int row = 0; row < bits.RowCount; row++)
			{
				int state = bits.Output(row, outputBit);
				if (state < 0) return Pattern.None;
				bool on = state == 1;
				int count = vars.Count(v => bits.Input(row, v));

				same &= vars.Length == 1 && on == (count == 1);
				not &= vars.Length == 1 && on == (count == 0);
				and &= on == (count == vars.Length);
				or &= on == (count > 0);
				xor &= on == (count % 2 == 1);
				majority &= on == (count * 2 > vars.Length);
			}

			if (same) return Pattern.Same;
			if (not) return Pattern.Not;
			if (and) return Pattern.And;
			if (or) return Pattern.Or;
			if (xor) return Pattern.Xor;
			if (majority) return Pattern.Majority;

			// The same patterns, but with the output inverted
			bool nand = true, nor = true, xnor = true;
			for (int row = 0; row < bits.RowCount; row++)
			{
				bool on = bits.Output(row, outputBit) == 1;
				int count = vars.Count(v => bits.Input(row, v));
				nand &= on == (count != vars.Length);
				nor &= on == (count == 0);
				xnor &= on == (count % 2 == 0);
			}

			return nand ? Pattern.Nand : nor ? Pattern.Nor : xnor ? Pattern.Xnor : Pattern.None;
		}

		static bool FindSelection(Bits bits, int outputBit, int[] vars, out int select, out int whenOn, out int whenOff)
		{
			select = whenOn = whenOff = -1;
			if (vars.Length != 3) return false;

			foreach (int s in vars)
			{
				int[] others = vars.Where(v => v != s).ToArray();
				foreach ((int a, int b) in new[] { (others[0], others[1]), (others[1], others[0]) })
				{
					bool matches = true;
					for (int row = 0; row < bits.RowCount && matches; row++)
					{
						matches = bits.Output(row, outputBit) == (bits.Input(row, bits.Input(row, s) ? a : b) ? 1 : 0);
					}

					if (matches)
					{
						(select, whenOn, whenOff) = (s, a, b);
						return true;
					}
				}
			}

			return false;
		}

		// ---- Kind ----

		// AND, OR, XOR, NAND, NOR, XNOR, NOT, majority, selector, decoder or adder (null if it's none of those)
		public static string KindName(TruthTable.Result table)
		{
			if (!HasTable(table) || table.DependsOnMemory) return null;
			Bits bits = new(table);
			if (bits.OutputCount == 0 || bits.InputCount == 0) return null;

			if (bits.OutputCount == 1 && bits.InputsThatMatter(0).Length == bits.InputCount)
			{
				Pattern pattern = FindPattern(bits, 0, Enumerable.Range(0, bits.InputCount).ToArray());
				string name = pattern switch
				{
					Pattern.Not => "NOT",
					Pattern.And when bits.InputCount >= 2 => "AND",
					Pattern.Or when bits.InputCount >= 2 => "OR",
					Pattern.Xor when bits.InputCount >= 2 => "XOR",
					Pattern.Nand when bits.InputCount >= 2 => "NAND",
					Pattern.Nor when bits.InputCount >= 2 => "NOR",
					Pattern.Xnor when bits.InputCount >= 2 => "XNOR",
					Pattern.Majority => "majority",
					_ => null
				};
				if (name != null) return name;
			}

			if (IsAdder(bits)) return "adder";
			if (IsDecoder(bits)) return "decoder";
			if (IsSelector(bits)) return "selector";
			return null;
		}

		// The outputs, read as a number, are the sum of the inputs, read as numbers (the weight of each bit is worked out from the table itself,
		// so that it also works for chips with a separate pin for each bit)
		static bool IsAdder(Bits bits)
		{
			if (bits.OutputCount < 2 || bits.HasUnknownOutputs) return false;
			if (Enumerable.Range(0, bits.OutputCount).Any(o => bits.Output(0, o) != 0)) return false;

			// Each input on its own turns on a single output
			int[] outputOf = new int[bits.InputCount];
			for (int v = 0; v < bits.InputCount; v++)
			{
				int[] on = Enumerable.Range(0, bits.OutputCount).Where(o => bits.Output(bits.VarMask(v), o) == 1).ToArray();
				if (on.Length != 1) return false;
				outputOf[v] = on[0];
			}

			// Two inputs that turn on the same output, together turn on the next one up: that gives the weight of each output
			long[] weight = new long[bits.OutputCount];
			Queue<int> queue = new();
			HashSet<int> carriedInto = new();
			Dictionary<int, int> carryOf = new();
			for (int i = 0; i < bits.InputCount; i++)
			{
				for (int j = i + 1; j < bits.InputCount; j++)
				{
					if (outputOf[i] != outputOf[j]) continue;
					int[] on = Enumerable.Range(0, bits.OutputCount).Where(o => bits.Output(bits.VarMask(i) | bits.VarMask(j), o) == 1).ToArray();
					if (on.Length != 1) return false;
					if (carryOf.TryGetValue(outputOf[i], out int existing) && existing != on[0]) return false;
					carryOf[outputOf[i]] = on[0];
					carriedInto.Add(on[0]);
				}
			}

			// (start from the output that no pair of inputs carries into; without any carry, it's not adding anything up)
			int[] starts = outputOf.Distinct().Where(o => !carriedInto.Contains(o)).ToArray();
			if (starts.Length != 1 || carryOf.Count == 0) return false;

			weight[starts[0]] = 1;
			queue.Enqueue(starts[0]);
			while (queue.Count > 0)
			{
				int o = queue.Dequeue();
				if (carryOf.TryGetValue(o, out int carry) && weight[carry] == 0)
				{
					weight[carry] = weight[o] * 2;
					queue.Enqueue(carry);
				}
			}

			if (weight.Any(w => w == 0)) return false;

			// Check every row
			long[] inputWeight = outputOf.Select(o => weight[o]).ToArray();
			for (int row = 0; row < bits.RowCount; row++)
			{
				long sumIn = 0, sumOut = 0;
				for (int v = 0; v < bits.InputCount; v++)
				{
					if (bits.Input(row, v)) sumIn += inputWeight[v];
				}

				for (int o = 0; o < bits.OutputCount; o++)
				{
					if (bits.Output(row, o) == 1) sumOut += weight[o];
				}

				if (sumIn != sumOut) return false;
			}

			return true;
		}

		// At most one output is on at a time, and every output is the one that's on for some of the inputs
		static bool IsDecoder(Bits bits)
		{
			if (bits.OutputCount < 4 || bits.HasUnknownOutputs) return false;
			HashSet<int> used = new();
			for (int row = 0; row < bits.RowCount; row++)
			{
				int onCount = 0, last = -1;
				for (int o = 0; o < bits.OutputCount; o++)
				{
					if (bits.Output(row, o) != 1) continue;
					onCount++;
					last = o;
				}

				if (onCount > 1) return false;
				if (onCount == 1) used.Add(last);
			}

			return used.Count == bits.OutputCount;
		}

		// One to three of the inputs choose which of the other inputs each output follows
		static bool IsSelector(Bits bits)
		{
			if (bits.HasUnknownOutputs) return false;
			int n = bits.InputCount;
			ulong[][] inputRows = Enumerable.Range(0, n).Select(v => bits.RowMask(r => bits.Input(r, v))).ToArray();
			ulong[][] outputRows = Enumerable.Range(0, bits.OutputCount).Select(o => bits.RowMask(r => bits.Output(r, o) == 1)).ToArray();

			for (int size = 1; size <= 3 && size + 2 <= n; size++)
			{
				foreach (int[] select in Combinations(n, size))
				{
					if (SelectsAll(select)) return true;
				}
			}

			return false;

			bool SelectsAll(int[] select)
			{
				ulong[][] rowsOfValue = Enumerable.Range(0, 1 << select.Length).Select(value => bits.RowMask(r => SelectValue(r, select) == value)).ToArray();

				for (int o = 0; o < bits.OutputCount; o++)
				{
					HashSet<int> followed = new();
					foreach (ulong[] rows in rowsOfValue)
					{
						int found = -1;
						for (int v = 0; v < n && found < 0; v++)
						{
							if (Array.IndexOf(select, v) < 0 && SameIn(rows, inputRows[v], outputRows[o])) found = v;
						}

						if (found < 0) return false;
						followed.Add(found);
					}

					if (followed.Count < 2) return false;
				}

				return true;
			}

			int SelectValue(int row, int[] select)
			{
				int value = 0;
				foreach (int v in select) value = (value << 1) | (bits.Input(row, v) ? 1 : 0);
				return value;
			}

			static bool SameIn(ulong[] rows, ulong[] a, ulong[] b)
			{
				for (int i = 0; i < rows.Length; i++)
				{
					if (((a[i] ^ b[i]) & rows[i]) != 0) return false;
				}

				return true;
			}
		}

		static IEnumerable<int[]> Combinations(int n, int size)
		{
			int[] c = Enumerable.Range(0, size).ToArray();
			while (true)
			{
				yield return (int[])c.Clone();
				int i = size - 1;
				while (i >= 0 && c[i] == n - size + i) i--;
				if (i < 0) yield break;
				c[i]++;
				for (int j = i + 1; j < size; j++) c[j] = c[j - 1] + 1;
			}
		}

		static bool HasTable(TruthTable.Result table) => table != null && table.TooBig == null && table.Rows != null;

		// The truth table split into single bits. Input bit 0 is the highest bit of the row number (the highest bit of the first input).
		class Bits
		{
			public readonly int InputCount, OutputCount, RowCount;
			public readonly string[] InputBitNames, OutputBitNames;
			public readonly bool HasUnknownOutputs;
			readonly int[][] outputs; // [row][output bit]: 1 on, 0 off, -1 unknown
			readonly int[] outputBitStart, outputBitCount;

			public Bits(TruthTable.Result table)
			{
				InputCount = table.InputBitCount;
				RowCount = table.Rows.Length;
				InputBitNames = BitNames(table.InputNames, table.InputBits);
				OutputBitNames = BitNames(table.OutputNames, table.OutputBits);
				OutputCount = OutputBitNames.Length;

				outputBitCount = table.OutputBits;
				outputBitStart = new int[table.OutputBits.Length];
				for (int i = 1; i < outputBitStart.Length; i++) outputBitStart[i] = outputBitStart[i - 1] + table.OutputBits[i - 1];

				outputs = new int[RowCount][];
				for (int row = 0; row < RowCount; row++)
				{
					outputs[row] = new int[OutputCount];
					for (int o = 0; o < table.OutputBits.Length; o++)
					{
						ulong state = table.Rows[row][o];
						uint values = PinState.GetBitStates(state), unknown = PinState.GetTristateFlags(state);
						for (int b = 0; b < table.OutputBits[o]; b++)
						{
							int bit = table.OutputBits[o] - 1 - b; // (highest bit first)
							bool isUnknown = ((unknown >> bit) & 1) != 0;
							outputs[row][outputBitStart[o] + b] = isUnknown ? -1 : (int)((values >> bit) & 1);
							HasUnknownOutputs |= isUnknown;
						}
					}
				}
			}

			public int AllInputs => (1 << InputCount) - 1;
			public int VarMask(int v) => 1 << (InputCount - 1 - v);
			public bool Input(int row, int v) => (row & VarMask(v)) != 0;
			public int Output(int row, int outputBit) => outputs[row][outputBit];
			public int[] BitsOfOutput(int output) => Enumerable.Range(outputBitStart[output], outputBitCount[output]).ToArray();

			public int[] InputsThatMatter(int outputBit)
			{
				return Enumerable.Range(0, InputCount).Where(v =>
				{
					for (int row = 0; row < RowCount; row++)
					{
						if (Output(row, outputBit) != Output(row ^ VarMask(v), outputBit)) return true;
					}

					return false;
				}).ToArray();
			}

			public ulong[] RowMask(Func<int, bool> include)
			{
				ulong[] mask = new ulong[(RowCount + 63) / 64];
				for (int row = 0; row < RowCount; row++)
				{
					if (include(row)) mask[row / 64] |= 1ul << (row % 64);
				}

				return mask;
			}

			static string[] BitNames(string[] names, int[] bitCounts)
			{
				List<string> result = new();
				for (int i = 0; i < names.Length; i++)
				{
					if (bitCounts[i] == 1) result.Add(names[i]);
					else
					{
						for (int b = bitCounts[i] - 1; b >= 0; b--) result.Add(names[i] + StyledChar.Create(b.ToString(), CharStyle.Subscript));
					}
				}

				return result.ToArray();
			}
		}
	}
}
