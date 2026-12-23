using System;
using System.Linq;
using DLS.Description;
using DLS.Simulation;

namespace DLS.Game
{
	// Runs one chip on its own, apart from the simulation that's running, for tools that try out its inputs
	public class ChipRunner
	{
		readonly ChipDescription chip;
		readonly SimChip root;
		readonly SimProgram program;
		readonly SimAudio audio = new();
		int frame;

		public ChipRunner(ChipDescription chip, ChipLibrary library)
		{
			this.chip = chip;
			root = Simulator.BuildSimChip(chip, library);
			program = SimCompiler.Compile(root, new SimSettings(true, true)); // (as TRUTH TABLE: an input without a signal is unknown, and nothing is left to chance)
		}

		// Input given by its place in the chip's list of inputs
		public void Set(int input, ulong value) => program.SetInput(chip.InputPins[input].ID, value);

		// Outputs in the order of the chip's list of outputs (as pin states: bits that are unknown or not driven have their flag set)
		public ulong[] Outputs => chip.OutputPins.Select(p => program.GetState(Array.Find(root.OutputPins, o => o.ID == p.ID))).ToArray();

		public void Step(int steps = 1)
		{
			for (int i = 0; i < steps; i++) program.Step(++frame, audio);
		}

		// Runs until the outputs stay the same for a few steps
		public ulong[] Settle(int maxSteps = 256)
		{
			ulong[] outputs = null;
			int unchanged = 0;
			for (int step = 0; step < maxSteps && unchanged < 3; step++)
			{
				Step();
				ulong[] now = Outputs;
				unchanged = outputs != null && now.SequenceEqual(outputs) ? unchanged + 1 : 0;
				outputs = now;
			}

			return outputs ?? Outputs;
		}
	}
}
