using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DLS.Description;
using DLS.SaveSystem;
using DLS.Simulation;

namespace DLS.Game
{
	// Saved answers of a chip (see SelfTestDescription), and checking them again in the background whenever something has been saved
	public static class SelfTest
	{
		public enum State
		{
			Unknown, // no answers, or not checked yet
			Running,
			Passed,
			Failed
		}

		public class Result
		{
			public bool Passed;
			public string Difference; // what's different (null if it passed)
		}

		const int MaxTableRows = 1024; // chips with more input bits than a full table get this many combinations, chosen once
		const int MaxRecordedSteps = 2000;
		const int MaxStepsPerRow = 256;

		static readonly ConcurrentDictionary<string, (State state, string difference)> results = new(StringComparer.OrdinalIgnoreCase);
		static CancellationTokenSource cancel;

		public static State Status(string chipName) => chipName != null && results.TryGetValue(chipName, out var r) ? r.state : State.Unknown;
		public static string Difference(string chipName) => chipName != null && results.TryGetValue(chipName, out var r) ? r.difference : null;

		// ---- Saving answers ----

		// Returns the message to show
		public static string SaveAnswers(Project project, string chipName)
		{
			ChipLibrary library = project.chipLibrary;
			if (!library.TryGetChipDescription(chipName, out ChipDescription chip) || library.IsBuiltinChip(chipName)) return "Only chips that you've made can have answers.";
			if (chip.OutputPins.Length == 0) return "This chip has no outputs to check.";

			SelfTestDescription answers = MakeTableAnswers(chip, library, out bool dependsOnMemory);
			string message = $"Answers saved: {CountLines(answers.Data):N0} combinations.";

			if (dependsOnMemory)
			{
				ulong[][] recording = GetRecordedInputs(project, chip);
				if (recording == null) return "This chip remembers things, so its answers are a recording. Open it, RECORD each of its inputs, run it, then SAVE ANSWERS.";
				answers = MakeRecordingAnswers(chip, library, recording);
				message = $"Answers saved: a recording of {recording.Length:N0} steps.";
			}

			chip.SelfTest = answers;
			Saver.SaveChip(chip, project.description.ProjectName);
			RetestAll(library);
			return message;
		}

		static int CountLines(string text) => text.Length == 0 ? 0 : text.Count(c => c == '\n') + 1;

		static SelfTestDescription CreateDescription(ChipDescription chip, string kind) => new()
		{
			Kind = kind,
			InputIDs = chip.InputPins.Select(p => p.ID).ToArray(),
			OutputIDs = chip.OutputPins.Select(p => p.ID).ToArray(),
			Inputs = chip.InputPins.Select(p => p.Name).ToArray(),
			Outputs = chip.OutputPins.Select(p => p.Name).ToArray()
		};

		// Every combination of the inputs if there aren't too many, otherwise a fixed selection: all off, all on, each bit on its own, and the rest chosen at random (always the same ones)
		static SelfTestDescription MakeTableAnswers(ChipDescription chip, ChipLibrary library, out bool dependsOnMemory)
		{
			int[] bits = chip.InputPins.Select(p => (int)p.BitCount).ToArray();
			List<ulong[]> combinations = ChooseCombinations(bits);

			Tester forwards = new(chip, library), backwards = new(chip, library);
			ulong[][] outputs = combinations.Select(forwards.Settle).ToArray();
			ulong[][] outputsBackwards = new ulong[combinations.Count][];
			for (int i = combinations.Count - 1; i >= 0; i--) outputsBackwards[i] = backwards.Settle(combinations[i]);
			dependsOnMemory = Enumerable.Range(0, combinations.Count).Any(i => !outputs[i].SequenceEqual(outputsBackwards[i]));

			SelfTestDescription answers = CreateDescription(chip, "table");
			answers.Data = string.Join("\n", combinations.Select((c, i) => Line(c, outputs[i], chip)));
			return answers;
		}

		static List<ulong[]> ChooseCombinations(int[] bits)
		{
			int totalBits = bits.Sum();
			List<ulong[]> combinations = new();

			if (totalBits <= TruthTable.MaxInputBits)
			{
				for (int row = 0; row < 1 << totalBits; row++) combinations.Add(Split((ulong)row));
				return combinations;
			}

			HashSet<string> added = new();
			Add(0);
			Add(~0ul);
			for (int b = 0; b < totalBits; b++) Add(1ul << b);
			for (int b = 0; b < totalBits; b++) Add(~(1ul << b));

			ulong state = 0x9E3779B97F4A7C15;
			while (combinations.Count < MaxTableRows)
			{
				state ^= state << 13;
				state ^= state >> 7;
				state ^= state << 17;
				Add(state);
			}

			return combinations;

			void Add(ulong row)
			{
				ulong[] values = Split(row);
				if (added.Add(string.Join(",", values))) combinations.Add(values);
			}

			// The first input has the highest bits
			ulong[] Split(ulong row)
			{
				ulong[] values = new ulong[bits.Length];
				for (int i = bits.Length - 1; i >= 0; i--)
				{
					values[i] = row & ((1ul << bits[i]) - 1);
					row >>= bits[i];
				}

				return values;
			}
		}

		// The inputs of the chip that's being shown, as they were at each recorded step (null if not all of them have been recorded)
		static ulong[][] GetRecordedInputs(Project project, ChipDescription chip)
		{
			ChipTab tab = project.ActiveTab;
			if (tab == null || tab.Chips.Count() != 1 || !ChipDescription.NameMatch(project.ViewedChip.LastSavedDescription?.Name, chip.Name)) return null;
			if (SimWatch.StoredCount == 0) return null;

			int[] rowOfInput = new int[chip.InputPins.Length];
			for (int i = 0; i < chip.InputPins.Length; i++)
			{
				rowOfInput[i] = -1;
				for (int r = 0; r < SimWatch.Rows.Count; r++)
				{
					SimPinPath path = SimWatch.Rows[r].Path;
					if (path.SubChipIDs.Length == 0 && path.Address.PinOwnerID == chip.InputPins[i].ID) rowOfInput[i] = r;
				}

				if (rowOfInput[i] == -1) return null;
			}

			int steps = Math.Min(SimWatch.StoredCount, MaxRecordedSteps);
			ulong[][] recording = new ulong[steps][];
			for (int s = 0; s < steps; s++)
			{
				int stepsAgo = steps - 1 - s;
				recording[s] = new ulong[chip.InputPins.Length];
				for (int i = 0; i < chip.InputPins.Length; i++)
				{
					ulong sample = SimWatch.GetSample(rowOfInput[i], stepsAgo);
					recording[s][i] = PinState.GetBitStates(sample) & PinState.GetBitMask((int)chip.InputPins[i].BitCount);
				}
			}

			return recording;
		}

		static SelfTestDescription MakeRecordingAnswers(ChipDescription chip, ChipLibrary library, ulong[][] recording)
		{
			Tester tester = new(chip, library);
			SelfTestDescription answers = CreateDescription(chip, "recording");
			answers.Data = string.Join("\n", recording.Select(inputs => Line(inputs, tester.OneStep(inputs), chip)));
			return answers;
		}

		static string Line(ulong[] inputs, ulong[] outputs, ChipDescription chip)
		{
			StringBuilder sb = new();
			sb.Append(string.Join(",", inputs.Select(v => v.ToString("X"))));
			sb.Append('|');
			for (int o = 0; o < outputs.Length; o++)
			{
				if (o > 0) sb.Append(',');
				sb.Append(OutputText(outputs[o], (int)chip.OutputPins[o].BitCount));
			}

			return sb.ToString();
		}

		static string OutputText(ulong state, int bits)
		{
			uint mask = PinState.GetBitMask(bits);
			return (PinState.GetTristateFlags(state) & mask) != 0 ? "?" : (PinState.GetBitStates(state) & mask).ToString("X");
		}

		// For datasheets: runs the chip through the rows of inputs one after another (what it remembers carries over), and gives the outputs once each row has settled
		public static ulong[][] Run(ChipDescription chip, ChipLibrary library, IList<ulong[]> rows)
		{
			Tester tester = new(chip, library);
			return rows.Select(tester.Settle).ToArray();
		}

		// ---- Checking ----

		public static Result Check(ChipDescription chip, ChipLibrary library)
		{
			SelfTestDescription answers = chip.SelfTest;
			if (answers == null) return new Result { Passed = true };

			// Pins are found by their ID, in case they've been moved around or renamed
			int[] inputOrder = answers.InputIDs.Select(id => Array.FindIndex(chip.InputPins, p => p.ID == id)).ToArray();
			int[] outputOrder = answers.OutputIDs.Select(id => Array.FindIndex(chip.OutputPins, p => p.ID == id)).ToArray();
			int missing = Array.IndexOf(inputOrder, -1) >= 0 ? Array.IndexOf(inputOrder, -1) : -1;
			if (missing >= 0 || outputOrder.Contains(-1) || chip.InputPins.Length != answers.InputIDs.Length)
			{
				string gone = missing >= 0 ? answers.Inputs[missing] : outputOrder.Contains(-1) ? answers.Outputs[Array.IndexOf(outputOrder, -1)] : null;
				return Fail("The pins have changed since the answers were saved" + (gone != null ? $" ({gone} is gone)" : "") + ". SAVE ANSWERS again.");
			}

			Tester tester = new(chip, library);
			string[] lines = answers.Data.Split('\n');
			bool isRecording = answers.Kind == "recording";

			for (int l = 0; l < lines.Length; l++)
			{
				string[] halves = lines[l].Split('|');
				if (halves.Length != 2) continue;
				string[] inputTexts = halves[0].Split(','), expected = halves[1].Split(',');

				ulong[] inputs = new ulong[chip.InputPins.Length];
				for (int i = 0; i < inputOrder.Length && i < inputTexts.Length; i++) inputs[inputOrder[i]] = ulong.Parse(inputTexts[i], NumberStyles.HexNumber);

				ulong[] outputs = isRecording ? tester.OneStep(inputs) : tester.Settle(inputs);

				for (int o = 0; o < outputOrder.Length && o < expected.Length; o++)
				{
					PinDescription pin = chip.OutputPins[outputOrder[o]];
					string got = OutputText(outputs[outputOrder[o]], (int)pin.BitCount);
					if (got == expected[o]) continue;

					string what = $"{pin.Name} should be {ValueText(expected[o], (int)pin.BitCount)} but is {ValueText(got, (int)pin.BitCount)}";
					return Fail(isRecording ? $"{what} at step {l + 1} of the recording." : $"{what}, with {DescribeInputs(chip, inputs)}.");
				}
			}

			return new Result { Passed = true };

			static Result Fail(string difference) => new() { Passed = false, Difference = difference };
		}

		// Which inputs are on (most combinations have only a few, and a list of every input would be too long to read)
		static string DescribeInputs(ChipDescription chip, ulong[] inputs)
		{
			List<string> on = new();
			for (int i = 0; i < chip.InputPins.Length; i++)
			{
				int bits = (int)chip.InputPins[i].BitCount;
				if (bits == 1 && inputs[i] != 0) on.Add(chip.InputPins[i].Name);
				else if (bits > 1) on.Add(chip.InputPins[i].Name + "=" + inputs[i].ToString("X"));
			}

			if (on.Count == 0) return "every input off";
			bool anyWide = chip.InputPins.Any(p => (int)p.BitCount > 1);
			string list = on.Count == 1 ? on[0] : string.Join(", ", on.Take(on.Count - 1)) + " and " + on[^1];
			return anyWide ? list : on.Count == chip.InputPins.Length ? "every input on" : (on.Count == 1 ? "only " : "") + list + " on";
		}

		static string ValueText(ulong value, int bits) => bits == 1 ? value.ToString() : value.ToString("X");
		static string ValueText(string hex, int bits) => hex == "?" ? "unknown" : hex;

		// Version of a chip without one of its input pins (used for testing what happens when pins change)
		public static ChipDescription WithoutPin(ChipDescription chip, int inputPinID)
		{
			return new ChipDescription
			{
				Name = chip.Name, ChipType = chip.ChipType, Size = chip.Size, Colour = chip.Colour, SubChips = chip.SubChips, Wires = chip.Wires, Displays = chip.Displays, SelfTest = chip.SelfTest,
				InputPins = chip.InputPins.Where(p => p.ID != inputPinID).ToArray(), OutputPins = chip.OutputPins
			};
		}

		// ---- In the background ----

		// Check every chip that has answers again (in the background; any earlier round that's still going is stopped)
		public static void RetestAll(ChipLibrary library)
		{
			cancel?.Cancel();
			cancel = new CancellationTokenSource();
			CancellationToken token = cancel.Token;

			// A copy of the library, since chips may be saved while this is going on
			ChipDescription[] all = library.allChips.ToArray();
			ChipLibrary copy = new(all.Where(c => !library.IsBuiltinChip(c.Name)).ToArray(), all.Where(c => library.IsBuiltinChip(c.Name)).ToArray());
			ChipDescription[] withAnswers = all.Where(c => c.SelfTest != null).ToArray();

			foreach (string name in results.Keys.ToArray())
			{
				if (!withAnswers.Any(c => c.NameMatch(name))) results.TryRemove(name, out _);
			}

			foreach (ChipDescription chip in withAnswers) results[chip.Name] = (State.Running, null);

			Task.Run(() =>
			{
				foreach (ChipDescription chip in withAnswers)
				{
					if (token.IsCancellationRequested) return;
					try
					{
						Result result = Check(chip, copy);
						if (!token.IsCancellationRequested) results[chip.Name] = (result.Passed ? State.Passed : State.Failed, result.Difference);
					}
					catch (Exception e)
					{
						if (!token.IsCancellationRequested) results[chip.Name] = (State.Failed, "It couldn't be tested: " + e.Message);
					}
				}
			}, token);
		}

		// Its own simulation of a chip
		class Tester
		{
			readonly ChipDescription chip;
			readonly SimChip root;
			readonly SimProgram program;
			readonly SimAudio audio = new();
			readonly SimPin[] outputPins;
			int frame;

			public Tester(ChipDescription chip, ChipLibrary library)
			{
				this.chip = chip;
				root = Simulator.BuildSimChip(chip, library);
				program = SimCompiler.Compile(root, new SimSettings(true, true));
				outputPins = chip.OutputPins.Select(p => Array.Find(root.OutputPins, o => o.ID == p.ID)).ToArray();
			}

			void SetInputs(ulong[] inputs)
			{
				for (int i = 0; i < chip.InputPins.Length; i++) program.SetInput(chip.InputPins[i].ID, inputs[i]);
			}

			ulong[] ReadOutputs() => outputPins.Select(p => p == null ? 0 : program.GetState(p)).ToArray();

			// Run until the outputs stay the same for a few steps
			public ulong[] Settle(ulong[] inputs)
			{
				SetInputs(inputs);
				ulong[] outputs = null;
				int unchanged = 0;
				for (int step = 0; step < MaxStepsPerRow && unchanged < 3; step++)
				{
					program.Step(++frame, audio);
					ulong[] now = ReadOutputs();
					unchanged = outputs != null && now.SequenceEqual(outputs) ? unchanged + 1 : 0;
					outputs = now;
				}

				return outputs;
			}

			public ulong[] OneStep(ulong[] inputs)
			{
				SetInputs(inputs);
				program.Step(++frame, audio);
				return ReadOutputs();
			}
		}
	}
}
