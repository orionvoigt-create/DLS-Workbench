using System;
using System.Linq;
using DLS.Description;
using DLS.Simulation;

namespace DLS.Game
{
	// Finds out whether a chip does the same as a logic gate, so that it can be drawn as that gate's symbol
	public static class GateRecognizer
	{
		// Returns ChipShape.Box if it isn't a gate
		public static ChipShape Recognize(ChipDescription chip, ChipLibrary library)
		{
			if (chip.OutputPins.Length != 1 || chip.OutputPins[0].BitCount != PinBitCount.Bit1) return ChipShape.Box;
			if (chip.InputPins.Length is < 1 or > TruthTable.MaxInputBits || chip.InputPins.Any(p => p.BitCount != PinBitCount.Bit1)) return ChipShape.Box;

			TruthTable.Result table;
			try
			{
				table = TruthTable.Compute(chip, library);
			}
			catch (Exception)
			{
				return ChipShape.Box; // (a chip that can't be simulated on its own isn't a gate either)
			}

			if (table == null || table.TooBig != null || table.DependsOnMemory) return ChipShape.Box;

			int n = chip.InputPins.Length;
			int rowCount = 1 << n;
			int[] outputs = new int[rowCount];
			for (int row = 0; row < rowCount; row++)
			{
				ulong state = table.Rows[row][0];
				if (PinState.GetTristateFlags(state) != 0) return ChipShape.Box; // (unknown, or not driven)
				outputs[row] = (int)(state & 1);
			}

			ChipShape[] candidates = n == 1 ? new[] { ChipShape.Not, ChipShape.Buffer } : new[] { ChipShape.And, ChipShape.Nand, ChipShape.Or, ChipShape.Nor, ChipShape.Xor, ChipShape.Xnor };
			foreach (ChipShape shape in candidates)
			{
				if (Enumerable.Range(0, rowCount).All(row => outputs[row] == Expected(shape, row, n))) return shape;
			}

			return ChipShape.Box;
		}

		static int Expected(ChipShape shape, int row, int n)
		{
			int ones = CountOnes(row);
			return shape switch
			{
				ChipShape.And => ones == n ? 1 : 0,
				ChipShape.Nand => ones == n ? 0 : 1,
				ChipShape.Or => ones > 0 ? 1 : 0,
				ChipShape.Nor => ones > 0 ? 0 : 1,
				ChipShape.Xor => ones % 2,
				ChipShape.Xnor => 1 - ones % 2,
				ChipShape.Not => 1 - row,
				ChipShape.Buffer => row,
				_ => -1
			};
		}

		static int CountOnes(int x)
		{
			int count = 0;
			for (; x != 0; x &= x - 1) count++;
			return count;
		}

		public static string GetName(ChipShape shape) => shape switch
		{
			ChipShape.Buffer => "buffer",
			_ => shape.ToString().ToUpper()
		};
	}
}
