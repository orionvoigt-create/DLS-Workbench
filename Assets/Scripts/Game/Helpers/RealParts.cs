using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using DLS.Description;

namespace DLS.Game
{
	public enum LeafKind
	{
		Gate, // a chip of the player's that works as a logic gate
		DFlipFlop, // Q takes D when CLK turns on (with PRE and CLR that set and clear it while they're off, if it has them)
		DLatch, // Q follows D while EN is on
		Builtin // a built-in part
	}

	// Finds the chips that a real part can stand in for: gates, D flip-flops and D latches (by what they do, not by their names)
	public static class RealParts
	{
		public class Leaf
		{
			public LeafKind Kind;
			public ChipShape Gate; // (for a gate)
			public int Inputs; // (for a gate)
			public ChipType Builtin; // (for a built-in part)
			public string[] InputRoles; // (for a flip-flop or latch: "D", "CLK", "PRE", "CLR" or "EN", in the order of the chip's inputs)
			public string[] OutputRoles; // ("Q" or "QN")

			public bool HasPresetAndClear => InputRoles != null && InputRoles.Contains("PRE");
		}

		// Chips that were looked at already (a saved chip gets a new description, so it's looked at again)
		static readonly ConditionalWeakTable<ChipDescription, Found> known = new();

		class Found
		{
			public Leaf Leaf;
		}

		const int MaxGateInputs = 8; // (the widest gate that's a real part: the 8-input NAND 74HC30)

		// The real part that this chip is, or null if it has to be broken down into the chips inside it
		public static Leaf Recognise(ChipDescription chip, ChipLibrary library)
		{
			if (library.IsBuiltinChip(chip.Name)) return new Leaf { Kind = LeafKind.Builtin, Builtin = chip.ChipType };

			return known.GetValue(chip, c => new Found { Leaf = Find(c, library) }).Leaf;
		}

		static Leaf Find(ChipDescription chip, ChipLibrary library)
		{
			bool allSingleBits = chip.InputPins.All(p => p.BitCount == PinBitCount.Bit1 && !p.IsTwoWay) && chip.OutputPins.All(p => p.BitCount == PinBitCount.Bit1 && !p.IsTwoWay);
			if (!allSingleBits || chip.InputPins.Length == 0) return null;

			if (chip.InputPins.Length <= MaxGateInputs)
			{
				ChipShape shape = GateRecognizer.Recognize(chip, library);
				if (shape != ChipShape.Box) return new Leaf { Kind = LeafKind.Gate, Gate = shape, Inputs = chip.InputPins.Length };
			}

			int ins = chip.InputPins.Length, outs = chip.OutputPins.Length;
			if (outs is < 1 or > 2) return null;

			try
			{
				if (ins == 2)
				{
					foreach (string[] roles in new[] { new[] { "D", "CLK" }, new[] { "CLK", "D" } })
					{
						string[] outRoles = TryFlipFlop(chip, library, roles);
						if (outRoles != null) return new Leaf { Kind = LeafKind.DFlipFlop, InputRoles = roles, OutputRoles = outRoles };
					}

					foreach (string[] roles in new[] { new[] { "D", "EN" }, new[] { "EN", "D" } })
					{
						string[] outRoles = TryLatch(chip, library, roles);
						if (outRoles != null) return new Leaf { Kind = LeafKind.DLatch, InputRoles = roles, OutputRoles = outRoles };
					}
				}
				else if (ins == 4)
				{
					foreach (string[] roles in Permutations(new[] { "D", "CLK", "PRE", "CLR" }))
					{
						string[] outRoles = TryFlipFlop(chip, library, roles);
						if (outRoles != null) return new Leaf { Kind = LeafKind.DFlipFlop, InputRoles = roles, OutputRoles = outRoles };
					}
				}
			}
			catch (Exception)
			{
				// (a chip that can't be run on its own is simply broken down)
			}

			return null;
		}

		// Plays the chip through the steps of a D flip-flop; returns which output is Q and which is QN, or null if it doesn't behave like one
		static string[] TryFlipFlop(ChipDescription chip, ChipLibrary library, string[] roles)
		{
			ChipRunner run = new(chip, library);
			int D = Array.IndexOf(roles, "D"), C = Array.IndexOf(roles, "CLK"), PRE = Array.IndexOf(roles, "PRE"), CLR = Array.IndexOf(roles, "CLR");
			if (PRE >= 0) { run.Set(PRE, 1); run.Set(CLR, 1); }

			// (input changes, then the Q that must follow; -1 = not checked)
			(int d, int c, int q)[] steps =
			{
				(1, 0, -1), (1, 1, 1), (0, 1, 1), (0, 0, 1), (0, 1, 0), (1, 1, 0), (1, 0, 0), (0, 0, 0), (1, 0, 0), (1, 1, 1), (0, 1, 1), (0, 0, 1)
			};

			List<ulong[]> seen = new();
			List<int> wanted = new();
			foreach ((int d, int c, int q) in steps)
			{
				run.Set(D, (ulong)d);
				run.Set(C, (ulong)c);
				seen.Add(run.Settle());
				wanted.Add(q);
			}

			if (PRE >= 0)
			{
				// Clear and preset work while CLK stays off (and they're active when off)
				(int pre, int clr, int q)[] setReset = { (1, 0, 0), (1, 1, 0), (0, 1, 1), (1, 1, 1), (1, 0, 0) };
				foreach ((int pre, int clr, int q) in setReset)
				{
					run.Set(PRE, (ulong)pre);
					run.Set(CLR, (ulong)clr);
					seen.Add(run.Settle());
					wanted.Add(q);
				}
			}

			return MatchOutputs(chip, seen, wanted);
		}

		static string[] TryLatch(ChipDescription chip, ChipLibrary library, string[] roles)
		{
			ChipRunner run = new(chip, library);
			int D = Array.IndexOf(roles, "D"), E = Array.IndexOf(roles, "EN");
			(int d, int e, int q)[] steps = { (1, 1, 1), (0, 1, 0), (1, 1, 1), (1, 0, 1), (0, 0, 1), (1, 0, 1), (0, 1, 0), (0, 0, 0), (1, 0, 0), (1, 1, 1) };
			List<ulong[]> seen = new();
			List<int> wanted = new();
			foreach ((int d, int e, int q) in steps)
			{
				run.Set(D, (ulong)d);
				run.Set(E, (ulong)e);
				seen.Add(run.Settle());
				wanted.Add(q);
			}

			return MatchOutputs(chip, seen, wanted);
		}

		// Each output must always be Q, or always the opposite of Q, at every checked step (and one of them must be Q)
		static string[] MatchOutputs(ChipDescription chip, List<ulong[]> seen, List<int> wanted)
		{
			string[] outRoles = new string[chip.OutputPins.Length];
			for (int o = 0; o < outRoles.Length; o++)
			{
				bool isQ = true, isQN = true;
				for (int s = 0; s < seen.Count; s++)
				{
					if (wanted[s] < 0) continue;
					ulong v = seen[s][o];
					isQ &= v == (ulong)wanted[s];
					isQN &= v == (ulong)(1 - wanted[s]);
				}

				if (!isQ && !isQN) return null;
				outRoles[o] = isQ ? "Q" : "QN";
			}

			return outRoles.Contains("Q") && outRoles.Distinct().Count() == outRoles.Length ? outRoles : null;
		}

		static IEnumerable<string[]> Permutations(string[] items)
		{
			if (items.Length <= 1)
			{
				yield return items;
				yield break;
			}

			for (int i = 0; i < items.Length; i++)
			{
				string[] rest = items.Where((_, j) => j != i).ToArray();
				foreach (string[] p in Permutations(rest)) yield return new[] { items[i] }.Concat(p).ToArray();
			}
		}
	}
}
