using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace DLS.Simulation
{
	// REWIND: remembers what each step changed (signals, memory, the state of parts such as clocks), so that the simulation can go back.
	// Each step is kept as the values that it changed. Going back swaps them with the current ones, so the same record can be used to go forward again,
	// until the simulation runs on from there (which throws away what came after it). The oldest steps are let go to stay within the memory limit.
	public static class SimHistory
	{
		public const long DefaultMemoryLimitBytes = 512L * 1024 * 1024;
		public static long MemoryLimitBytes = DefaultMemoryLimitBytes;

		public static bool Enabled { get; private set; }
		public static int StepsKept => past.Count;
		public static int StepsAhead => future.Count;
		public static long BytesUsed { get; private set; }
		public static volatile bool PauseRequested; // (taken by the project, which pauses)

		[ThreadStatic] internal static bool Recording; // (while a step is being carried out, on the thread that does it: other threads also simulate chips, for truth tables and self-tests)
		public static bool HasPending => pendingBack > 0 || pendingForward > 0;

		static readonly LinkedList<Entry> past = new(); // oldest first
		static readonly Stack<Entry> future = new();
		static readonly object historyLock = new();
		static int pendingBack, pendingForward;
		static int programID = -1;
		static byte[] shadow; // the signals after the last step
		static Entry current;
		static int stepNumber;

		public static void SetEnabled(bool enabled)
		{
			Enabled = enabled;
			if (!enabled) Clear();
		}

		public static void Clear()
		{
			lock (historyLock)
			{
				past.Clear();
				future.Clear();
				BytesUsed = 0;
				programID = -1;
				shadow = null;
				current = null;
			}
		}

		// Go back (or forward again) by some steps: done by the simulation (see Simulator.ApplyPendingRewind), which is paused
		public static void StepBack(int steps)
		{
			if (steps <= 0) return;
			Interlocked.Add(ref pendingBack, steps);
			PauseRequested = true;
		}

		public static void StepForward(int steps)
		{
			if (steps <= 0) return;
			Interlocked.Add(ref pendingForward, steps);
			PauseRequested = true;
		}

		// ---- Recording a step ----

		internal static void BeginStep(SimProgram program, int frame)
		{
			Recording = false;
			if (!Enabled)
			{
				if (past.Count > 0 || future.Count > 0) Clear();
				return;
			}

			lock (historyLock)
			{
				if (program.ID != programID || shadow == null || shadow.Length != program.signals.Length)
				{
					past.Clear();
					future.Clear();
					BytesUsed = 0;
					programID = program.ID;
					shadow = (byte[])program.signals.Clone();
				}
			}

			current = new Entry { Frame = frame, Inputs = (ulong[])program.InputStates.Clone() };
			stepNumber++;
			Recording = true;
		}

		internal static void EndStep(SimProgram program)
		{
			if (!Recording || current == null) return;
			Recording = false;
			Entry entry = current;
			current = null;

			// Signals that have changed (with the values they had before)
			byte[] signals = program.signals;
			List<int> nodes = new();
			List<byte> values = new();
			FindChanges(signals, shadow, nodes, values);
			entry.Nodes = nodes.ToArray();
			entry.Values = values.ToArray();

			if (entry.Inputs.AsSpan().SequenceEqual(program.InputStates)) entry.Inputs = null; // (to save memory: they're the same as after the step)
			// (roughly what it takes in memory, with what .NET needs for each object and array: the entry, its place in the list, and three arrays)
			entry.Bytes = 200 + entry.Nodes.Length * 5L + (entry.Inputs?.Length ?? 0) * 8L;
			if (entry.Changes != null)
			{
				foreach (Change c in entry.Changes) entry.Bytes += c.Bytes;
			}

			lock (historyLock)
			{
				// Running on throws away what came after
				foreach (Entry e in future) BytesUsed -= e.Bytes;
				future.Clear();

				past.AddLast(entry);
				BytesUsed += entry.Bytes;
				while (BytesUsed > MemoryLimitBytes && past.Count > 0)
				{
					BytesUsed -= past.First.Value.Bytes;
					past.RemoveFirst();
				}
			}
		}

		// Compares the signals 8 at a time, and copies the new ones into the shadow
		static void FindChanges(byte[] signals, byte[] shadow, List<int> nodes, List<byte> values)
		{
			ReadOnlySpan<ulong> now = MemoryMarshal.Cast<byte, ulong>(signals.AsSpan());
			ReadOnlySpan<ulong> before = MemoryMarshal.Cast<byte, ulong>(shadow.AsSpan());
			for (int i = 0; i < now.Length; i++)
			{
				if (now[i] == before[i]) continue;
				for (int b = i * 8; b < i * 8 + 8; b++) AddIfChanged(b);
			}

			for (int b = now.Length * 8; b < signals.Length; b++) AddIfChanged(b);

			void AddIfChanged(int node)
			{
				if (signals[node] == shadow[node]) return;
				nodes.Add(node);
				values.Add(shadow[node]);
				shadow[node] = signals[node];
			}
		}

		// Called by parts before they change what they keep
		internal static void LogValue(uint[] array, int index) => Add(new ValueChange(array, index));
		internal static void LogRange(uint[] array, int start, int count) => Add(new RangeChange(array, start, count));
		internal static void LogUnknownMemory(SimChip chip) => Add(new UnknownMemoryChange(chip));

		internal static void LogDevice(SimDevice device)
		{
			if (!Recording || device.LastLoggedStep == stepNumber) return; // (only its state from before the step is needed)
			device.LastLoggedStep = stepNumber;
			Add(new DeviceChange(device));
		}

		static void Add(Change change)
		{
			if (!Recording || current == null) return;
			(current.Changes ??= new List<Change>()).Add(change);
		}

		// ---- Going back and forward ----

		// Returns the number of steps it went back (negative if forward)
		internal static int ApplyPending(SimProgram program, ref int frame)
		{
			int moved = 0;
			lock (historyLock) // (the simulation's thread and the main thread may both try this: whichever is second waits until it's done)
			{
				int back = Interlocked.Exchange(ref pendingBack, 0);
				int forward = Interlocked.Exchange(ref pendingForward, 0);
				if (back == 0 && forward == 0) return 0;
				if (program == null || program.ID != programID || shadow == null) return 0;

				for (int i = 0; i < back && past.Count > 0; i++)
				{
					Entry e = past.Last.Value;
					past.RemoveLast();
					Swap(e, program, ref frame, true);
					future.Push(e);
					moved++;
				}

				for (int i = 0; i < forward && future.Count > 0; i++)
				{
					Entry e = future.Pop();
					Swap(e, program, ref frame, false);
					past.AddLast(e);
					moved--;
				}

				Array.Copy(program.signals, shadow, shadow.Length);
				if (moved > 0) SimWatch.DropLast(moved); // (the recorder goes back too)
			}

			program.Wake();
			return moved;
		}

		static void Swap(Entry e, SimProgram program, ref int frame, bool backwards)
		{
			// (changes to what parts keep are undone in the opposite order of how they were made)
			if (e.Changes != null)
			{
				if (backwards)
				{
					for (int i = e.Changes.Count - 1; i >= 0; i--) e.Changes[i].Swap();
				}
				else
				{
					foreach (Change c in e.Changes) c.Swap();
				}
			}

			byte[] signals = program.signals;
			for (int i = 0; i < e.Nodes.Length; i++) (signals[e.Nodes[i]], e.Values[i]) = (e.Values[i], signals[e.Nodes[i]]);

			if (e.Inputs != null) program.SwapInputStates(e.Inputs);
			(frame, e.Frame) = (e.Frame, frame);
		}

		class Entry
		{
			public int Frame;
			public int[] Nodes;
			public byte[] Values;
			public ulong[] Inputs;
			public List<Change> Changes;
			public long Bytes;
		}

		abstract class Change
		{
			public abstract void Swap();
			public virtual int Bytes => 56; // (the object, and its place in the list)
		}

		class ValueChange : Change
		{
			readonly uint[] array;
			readonly int index;
			uint value;

			public ValueChange(uint[] array, int index)
			{
				this.array = array;
				this.index = index;
				value = array[index];
			}

			public override void Swap() => (array[index], value) = (value, array[index]);
		}

		class RangeChange : Change
		{
			readonly uint[] array;
			readonly int start;
			readonly uint[] values;

			public RangeChange(uint[] array, int start, int count)
			{
				this.array = array;
				this.start = start;
				values = new uint[count];
				Array.Copy(array, start, values, 0, count);
			}

			public override void Swap()
			{
				for (int i = 0; i < values.Length; i++) (array[start + i], values[i]) = (values[i], array[start + i]);
			}

			public override int Bytes => 80 + values.Length * 4;
		}

		class UnknownMemoryChange : Change
		{
			readonly SimChip chip;
			uint[] memory;

			// (made right before the memory for unknown bits is first needed: changes to it after that are logged one by one)
			public UnknownMemoryChange(SimChip chip)
			{
				this.chip = chip;
				memory = chip.UnknownMemory;
			}

			public override void Swap() => (chip.UnknownMemory, memory) = (memory, chip.UnknownMemory);
		}

		class DeviceChange : Change
		{
			readonly SimDevice device;
			bool wasClockHigh;
			double cyclePosition;

			public DeviceChange(SimDevice device)
			{
				this.device = device;
				(wasClockHigh, cyclePosition) = device.GetState();
			}

			public override void Swap()
			{
				(bool w, double c) = device.GetState();
				device.SetState(wasClockHigh, cyclePosition);
				(wasClockHigh, cyclePosition) = (w, c);
			}
		}
	}
}
