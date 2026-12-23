using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using DLS.Description;
using DLS.Game;
using Seb.Vis.Text.Rendering;

namespace DLS.Simulation
{
	// Watches every chip with a CLK input (nested ones too) for other inputs that change too close to the clock:
	// in the same step as CLK, or so shortly before it that the chip hasn't had time to settle (measured once per chip, from its own parts).
	// Only runs while switched on (by FAULTS), on the simulation thread.
	public static class RaceWatch
	{
		public class Warning
		{
			public int[] Path; // IDs of the chips from the top down to the chip itself
			public string[] Names; // names of those chips
			public string InputName;
			public int StepsBefore; // 0 if it changed in the same step as CLK
			public int Frame;
			public string ChipName => Names[^1];
		}

		public const int MaxWarnings = 200;
		const int MaxSettleSteps = 64;
		const string ClockName = "CLK";

		public static volatile bool Enabled;
		public static volatile bool PauseOnWarning;
		public static ChipLibrary Library;

		static readonly object warningLock = new();
		static readonly List<Warning> warnings = new();
		public static int Version { get; private set; }

		static Watched[] watched = Array.Empty<Watched>();
		static int watchedProgramID = -1;
		static readonly ConditionalWeakTable<ChipDescription, Timing> timings = new();
		static readonly Dictionary<string, int> settleByName = new(StringComparer.OrdinalIgnoreCase);

		public static int WatchedCount => watched.Length;
		public static long EdgesSeen { get; private set; } // (how many changes of CLK were looked at: for testing)

		public static Warning[] GetWarnings()
		{
			lock (warningLock) return warnings.ToArray();
		}

		// After REWIND has gone back to an earlier step: what was seen after it doesn't count any more
		internal static void Rewound()
		{
			foreach (Watched w in watched)
			{
				w.IsPrimed = false;
				Array.Fill(w.LastChange, -1);
			}
		}

		public static void Clear()
		{
			lock (warningLock)
			{
				warnings.Clear();
				Version++;
			}
		}

		// How many steps the chip with that name was measured to need (-1 if it hasn't been measured)
		public static int SettleStepsOf(string chipName)
		{
			lock (settleByName) return settleByName.TryGetValue(chipName, out int steps) ? steps : -1;
		}

		public static bool IsClockName(string pinName) => string.Equals(StyledChar.RemoveStyles(pinName ?? "").Trim(), ClockName, StringComparison.OrdinalIgnoreCase);

		// ---- Each step ----

		internal static void AfterStep(SimProgram program, int frame)
		{
			if (!Enabled)
			{
				watched = Array.Empty<Watched>();
				watchedProgramID = -1;
				return;
			}

			if (program.ID != watchedProgramID)
			{
				watched = FindChipsWithClock(program);
				watchedProgramID = program.ID;
			}

			foreach (Watched w in watched) Check(w, program, frame);
		}

		static void Check(Watched w, SimProgram program, int frame)
		{
			for (int i = 0; i < w.Inputs.Length; i++)
			{
				ulong state = program.GetStateSafe(w.Inputs[i]);
				if (w.IsPrimed && state != w.InputsBefore[i]) w.LastChange[i] = frame;
				w.InputsBefore[i] = state;
			}

			ulong clock = program.GetStateSafe(w.Clock);
			if (w.IsPrimed && IsKnown(clock) && IsKnown(w.ClockBefore) && (clock & 1) != (w.ClockBefore & 1))
			{
				bool rising = (clock & 1) == 1;
				EdgesSeen++;
				if (rising ? w.Timing.Rising : w.Timing.Falling)
				{
					for (int i = 0; i < w.Inputs.Length; i++)
					{
						int stepsBefore = frame - w.LastChange[i];
						if (w.LastChange[i] < 0 || stepsBefore < 0 || stepsBefore > w.Timing.SettleSteps) continue;
						if (stepsBefore == 0 && w.ComesFromClock[i]) continue; // (it changed because of this same change of the clock, such as the output of another flip-flop: that's how it's meant to work)
						Report(w, i, stepsBefore, frame);
					}
				}
			}

			w.ClockBefore = clock;
			w.IsPrimed = true;
		}

		static bool IsKnown(ulong state) => (PinState.GetTristateFlags(state) & 1) == 0;

		static void Report(Watched w, int input, int stepsBefore, int frame)
		{
			bool isNew;
			lock (warningLock)
			{
				int existing = warnings.FindIndex(x => x.Path.SequenceEqual(w.Path) && x.InputName == w.InputNames[input]);
				isNew = existing == -1;
				if (!isNew) warnings.RemoveAt(existing);
				else if (warnings.Count >= MaxWarnings) warnings.RemoveAt(0);
				warnings.Add(new Warning { Path = w.Path, Names = w.Names, InputName = w.InputNames[input], StepsBefore = stepsBefore, Frame = frame });
				Version++;
			}

			if (PauseOnWarning)
			{
				string when = stepsBefore == 0 ? "in the same step as" : stepsBefore == 1 ? "1 step before" : $"{stepsBefore} steps before";
				SimPinPath path = new(w.Path[..^1], new PinAddress(w.Path[^1], w.Clock.ID));
				Simulator.RequestStop($"too close to the clock: {w.InputNames[input]} of {w.Names[^1]} changed {when} CLK", path);
			}
		}

		// ---- Finding the chips ----

		class Watched
		{
			public int[] Path;
			public string[] Names;
			public SimPin Clock;
			public SimPin[] Inputs;
			public string[] InputNames;
			public Timing Timing;
			public ulong ClockBefore;
			public ulong[] InputsBefore;
			public int[] LastChange;
			public bool[] ComesFromClock; // whether a change of CLK can lead to a change of that input
			public bool IsPrimed;
		}

		class Timing
		{
			public int SettleSteps;
			public bool Rising = true;
			public bool Falling = true;
		}

		static Watched[] FindChipsWithClock(SimProgram program)
		{
			List<Watched> found = new();
			Dictionary<int, HashSet<int>> reachedByClockNode = new();
			Visit(program.Root, new List<int>(), new List<string>(), true);
			return found.ToArray();

			bool ComesFrom(SimPin clock, SimPin input)
			{
				int[] clockNodes = program.NodesOf(clock);
				if (clockNodes.Length == 0) return false;
				int source = program.SourceOf(clockNodes[0]); // (past NOT gates: a counter that turns its clock around inside is still set by the same clock change as the one before it)
				if (!reachedByClockNode.TryGetValue(source, out HashSet<int> reached)) reachedByClockNode[source] = reached = program.NodesReachedFrom(source);
				return program.NodesOf(input).Any(reached.Contains);
			}

			void Visit(SimChip chip, List<int> path, List<string> names, bool isRoot)
			{
				ChipDescription desc = chip.Description;
				if (!isRoot && desc != null)
				{
					int clockIndex = Array.FindIndex(desc.InputPins, p => IsClockName(p.Name));
					SimPin clock = clockIndex == -1 ? null : Array.Find(chip.InputPins, p => p.ID == desc.InputPins[clockIndex].ID);
					if (clock != null)
					{
						List<SimPin> inputs = new();
						List<string> inputNames = new();
						foreach (PinDescription pin in desc.InputPins)
						{
							SimPin simPin = Array.Find(chip.InputPins, p => p.ID == pin.ID);
							if (simPin == null || simPin == clock) continue;
							inputs.Add(simPin);
							inputNames.Add(StyledChar.RemoveStyles(pin.Name));
						}

						found.Add(new Watched
						{
							Path = path.ToArray(),
							Names = names.ToArray(),
							Clock = clock,
							Inputs = inputs.ToArray(),
							InputNames = inputNames.ToArray(),
							Timing = GetTiming(desc),
							InputsBefore = new ulong[inputs.Count],
							ComesFromClock = inputs.Select(input => ComesFrom(clock, input)).ToArray(),
							LastChange = Enumerable.Repeat(-1, inputs.Count).ToArray()
						});
					}
				}

				foreach (SimChip sub in chip.SubChips)
				{
					path.Add(sub.ID);
					names.Add(sub.Description?.Name ?? "?");
					Visit(sub, path, names, false);
					path.RemoveAt(path.Count - 1);
					names.RemoveAt(names.Count - 1);
				}
			}
		}

		// ---- Measuring a chip ----

		static Timing GetTiming(ChipDescription desc)
		{
			if (timings.TryGetValue(desc, out Timing timing)) return timing;

			try
			{
				timing = Measure(desc);
			}
			catch (Exception)
			{
				timing = new Timing(); // (only the same step is checked)
			}

			timings.AddOrUpdate(desc, timing);
			lock (settleByName) settleByName[desc.Name] = timing.SettleSteps;
			return timing;
		}

		// Simulate the chip on its own: which changes of CLK make a difference to the outputs, and how many steps a change of any other input takes to stop changing anything inside it
		static Timing Measure(ChipDescription desc)
		{
			Timing timing = new() { Rising = false, Falling = false };
			if (Library == null) return new Timing();

			SimChip root = Simulator.BuildSimChip(desc, Library);
			SimProgram program = SimCompiler.Compile(root, new SimSettings(false, true));
			SimAudio audio = new();
			int frame = 0;

			PinDescription[] pins = desc.InputPins;
			int clockIndex = Array.FindIndex(pins, p => IsClockName(p.Name));
			ulong[] values = new ulong[pins.Length];
			Random random = new(1);

			for (int trial = 0; trial < 6; trial++)
			{
				for (int i = 0; i < pins.Length; i++) values[i] = (ulong)random.Next() & PinState.GetBitMask((int)pins[i].BitCount);
				values[clockIndex] = 0;
				Apply();
				SettleCount();

				ulong[] outputs = Outputs();
				values[clockIndex] = 1;
				Apply();
				SettleCount();
				timing.Rising |= !Outputs().SequenceEqual(outputs);

				outputs = Outputs();
				values[clockIndex] = 0;
				Apply();
				SettleCount();
				timing.Falling |= !Outputs().SequenceEqual(outputs);

				// How long a change takes, with the clock at each level
				if (trial >= 2) continue;
				for (int level = 0; level < 2; level++)
				{
					values[clockIndex] = (ulong)level;
					Apply();
					SettleCount();
					for (int i = 0; i < pins.Length; i++)
					{
						if (i == clockIndex) continue;
						values[i] ^= 1;
						Apply();
						timing.SettleSteps = Math.Max(timing.SettleSteps, SettleCount());
					}
				}
			}

			// (if no change of the clock made a difference in these tries, then both count)
			if (!timing.Rising && !timing.Falling) timing.Rising = timing.Falling = true;
			return timing;

			void Apply()
			{
				for (int i = 0; i < pins.Length; i++) program.SetInput(pins[i].ID, values[i]);
			}

			// Steps until nothing changes anymore
			int SettleCount()
			{
				byte[] before = new byte[program.signals.Length];
				for (int step = 0; step < MaxSettleSteps; step++)
				{
					Array.Copy(program.signals, before, before.Length);
					program.Step(++frame, audio);
					if (program.signals.AsSpan().SequenceEqual(before)) return step;
				}

				return MaxSettleSteps;
			}

			ulong[] Outputs() => root.OutputPins.Select(p => program.GetStateSafe(p)).ToArray();
		}
	}
}
