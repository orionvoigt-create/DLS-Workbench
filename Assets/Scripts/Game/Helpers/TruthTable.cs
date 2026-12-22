using System;
using System.Linq;
using System.Threading;
using DLS.Description;
using DLS.Simulation;

namespace DLS.Game
{
	// Tries every combination of a chip's inputs and writes down what comes out, using a simulation of its own (separate from the one that's running)
	public static class TruthTable
	{
		public const int MaxInputBits = 10;
		const int MaxStepsPerRow = 256;

		public class Result
		{
			public string[] InputNames;
			public int[] InputBits;
			public string[] OutputNames;
			public int[] OutputBits;
			public ulong[][] Rows; // [row][output], as pin states (bits that are unknown or not driven have their flag set). The first input has the highest bits of the row number.
			public bool DependsOnMemory; // the outputs aren't always the same for the same inputs
			public string TooBig; // why there's no table (null if there is one)

			public int InputBitCount => InputBits.Sum();

			// Value of an input in the given row
			public ulong GetInput(int row, int input)
			{
				int shift = 0;
				for (int i = InputBits.Length - 1; i > input; i--) shift += InputBits[i];
				return ((ulong)row >> shift) & ((1ul << InputBits[input]) - 1);
			}
		}

		public static Result Compute(ChipDescription chip, ChipLibrary library, CancellationToken cancel = default)
		{
			Result result = new()
			{
				InputNames = chip.InputPins.Select(p => p.Name).ToArray(),
				InputBits = chip.InputPins.Select(p => (int)p.BitCount).ToArray(),
				OutputNames = chip.OutputPins.Select(p => p.Name).ToArray(),
				OutputBits = chip.OutputPins.Select(p => (int)p.BitCount).ToArray()
			};

			if (result.InputBitCount > MaxInputBits)
			{
				result.TooBig = $"It has {result.InputBitCount} input bits. Tables go up to {MaxInputBits}.";
				return result;
			}

			int rowCount = 1 << result.InputBitCount;
			result.Rows = Run(chip, library, result, Enumerable.Range(0, rowCount), cancel);
			if (result.Rows == null) return null;

			// Going through the rows in the opposite order shows whether anything depends on what happened before
			ulong[][] backwards = Run(chip, library, result, Enumerable.Range(0, rowCount).Reverse(), cancel);
			if (backwards == null) return null;
			result.DependsOnMemory = Enumerable.Range(0, rowCount).Any(r => !result.Rows[r].SequenceEqual(backwards[r]));
			return result;
		}

		// Returns null if cancelled
		static ulong[][] Run(ChipDescription chip, ChipLibrary library, Result result, System.Collections.Generic.IEnumerable<int> order, CancellationToken cancel)
		{
			SimChip root = Simulator.BuildSimChip(chip, library);
			SimProgram program = SimCompiler.Compile(root, new SimSettings(true, true));
			SimAudio audio = new();
			ulong[][] rows = new ulong[1 << result.InputBitCount][];
			int frame = 0;

			foreach (int row in order)
			{
				if (cancel.IsCancellationRequested) return null;

				for (int i = 0; i < root.InputPins.Length; i++)
				{
					int index = Array.FindIndex(chip.InputPins, p => p.ID == root.InputPins[i].ID);
					program.SetInput(root.InputPins[i].ID, result.GetInput(row, index));
				}

				// Run until the outputs stay the same for a few steps
				ulong[] outputs = null;
				int unchanged = 0;
				for (int step = 0; step < MaxStepsPerRow && unchanged < 3; step++)
				{
					program.Step(++frame, audio);
					ulong[] now = chip.OutputPins.Select(p => program.GetState(Array.Find(root.OutputPins, o => o.ID == p.ID))).ToArray();
					unchanged = outputs != null && now.SequenceEqual(outputs) ? unchanged + 1 : 0;
					outputs = now;
				}

				rows[row] = outputs ?? Array.Empty<ulong>();
			}

			return rows;
		}
	}
}
