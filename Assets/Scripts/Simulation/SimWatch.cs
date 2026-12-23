using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Game;

namespace DLS.Simulation
{
	// Where a pin is: the IDs of the chips to go through from the chip that's open, and the address of the pin in the last of those.
	// Unlike a SimPin, this stays valid when the simulation is built again (for example after a change to the circuit).
	public class SimPinPath
	{
		public readonly int[] SubChipIDs;
		public readonly PinAddress Address;

		public SimPinPath(int[] subChipIDs, PinAddress address)
		{
			SubChipIDs = subChipIDs;
			Address = address;
		}

		// Path of a pin of the chip that's being shown (which may be inside of others)
		public static SimPinPath For(Project project, PinInstance pin) => new(project.ActiveTab.Chips.Skip(1).Select(c => c.PartID).ToArray(), pin.Address);

		// Returns null if the pin doesn't exist (anymore)
		public SimPin Resolve(SimChip root)
		{
			try
			{
				SimChip chip = root;
				foreach (int id in SubChipIDs) chip = chip.GetSubChipFromID(id);
				return chip.GetSimPinFromAddress(Address);
			}
			catch (Exception)
			{
				return null;
			}
		}
	}

	// Records the signals of a few pins in every step of the simulation, for the signal recorder
	public static class SimWatch
	{
		public const int MaxRows = 16;
		public const int HistoryLength = 10000;

		public class Row
		{
			public readonly SimPinPath Path;
			public readonly int BitCount;
			public string Name;
			public readonly ulong[] Samples = new ulong[HistoryLength];
			internal long FirstSample; // (the number of the first sample that was recorded for this row)
			internal SimPin Pin;
			internal int ProgramID = -1;
			public bool IsFound { get; internal set; }

			public Row(SimPinPath path, int bitCount, string name)
			{
				Path = path;
				BitCount = bitCount;
				Name = name;
			}
		}

		// (replaced as a whole when it changes, since the simulation thread reads it)
		static Row[] rows = Array.Empty<Row>();
		static readonly int[] frames = new int[HistoryLength];
		static long sampleCount;
		static int storedCount; // (how many of the samples are still there: at most HistoryLength, and fewer after going back)
		static int writeIndex;

		public static IReadOnlyList<Row> Rows => rows;
		public static long SampleCount => sampleCount;
		public static int StoredCount => storedCount;

		// Returns the index of the new row (-1 if there are too many already)
		public static int Add(SimPinPath path, int bitCount, string name)
		{
			if (rows.Length >= MaxRows) return -1;
			rows = rows.Append(new Row(path, bitCount, name) { FirstSample = sampleCount }).ToArray();
			return rows.Length - 1;
		}

		public static void Remove(int index)
		{
			if (index < 0 || index >= rows.Length) return;
			rows = rows.Where((_, i) => i != index).ToArray();
		}

		public static void Move(int index, int newIndex)
		{
			if (index < 0 || index >= rows.Length || newIndex < 0 || newIndex >= rows.Length) return;
			List<Row> list = rows.ToList();
			Row row = list[index];
			list.RemoveAt(index);
			list.Insert(newIndex, row);
			rows = list.ToArray();
		}

		public static void Clear()
		{
			rows = Array.Empty<Row>();
			sampleCount = 0;
			storedCount = 0;
			writeIndex = 0;
		}

		// Forget the latest steps (when the simulation goes back to an earlier moment, with REWIND)
		public static void DropLast(int steps)
		{
			steps = Math.Min(steps, storedCount);
			if (steps <= 0) return;
			sampleCount -= steps;
			storedCount -= steps;
			writeIndex = ((writeIndex - steps) % HistoryLength + HistoryLength) % HistoryLength;
		}

		// Value of a row a number of steps ago (0 is the latest one). Anything from before the row was added counts as not driven.
		public static ulong GetSample(int row, int stepsAgo)
		{
			Row[] r = rows;
			if (row < 0 || row >= r.Length || stepsAgo < 0 || stepsAgo >= StoredCount || sampleCount - 1 - stepsAgo < r[row].FirstSample) return NotDriven;
			return r[row].Samples[IndexOf(stepsAgo)];
		}

		// Number of the step of the simulation that a sample was taken in
		public static int GetFrame(int stepsAgo) => stepsAgo < 0 || stepsAgo >= StoredCount ? -1 : frames[IndexOf(stepsAgo)];

		static int IndexOf(int stepsAgo) => ((writeIndex - 1 - stepsAgo) % HistoryLength + HistoryLength) % HistoryLength;

		static ulong NotDriven
		{
			get
			{
				ulong state = 0;
				PinState.SetAllDisconnected(ref state);
				return state;
			}
		}

		// Called by the simulation thread after each step
		internal static void Record(SimProgram program, int frame)
		{
			Row[] r = rows;
			if (r.Length == 0) return;

			int index = writeIndex;
			frames[index] = frame;

			foreach (Row row in r)
			{
				if (row.ProgramID != program.ID)
				{
					row.Pin = row.Path.Resolve(program.Root);
					row.ProgramID = program.ID;
					row.IsFound = row.Pin != null;
				}

				row.Samples[index] = program.GetStateSafe(row.Pin);
			}

			writeIndex = (index + 1) % HistoryLength;
			if (storedCount < HistoryLength) storedCount++;
			sampleCount++;
		}
	}

	public enum StopKind
	{
		TurnsOn,
		TurnsOff,
		Changes,
		Equals
	}

	// The simulation pauses by itself when this happens
	public class StopCondition
	{
		public readonly SimPinPath Path;
		public readonly StopKind Kind;
		public readonly ulong Value; // (for Equals)
		public readonly string Name;
		public bool Enabled = true;

		internal SimPin Pin;
		internal int ProgramID = -1;
		internal ulong? Before;

		public StopCondition(SimPinPath path, StopKind kind, ulong value, string name)
		{
			Path = path;
			Kind = kind;
			Value = value;
			Name = name;
		}

		public string Describe() => Kind switch
		{
			StopKind.TurnsOn => Name + " turns on",
			StopKind.TurnsOff => Name + " turns off",
			StopKind.Changes => Name + " changes",
			_ => $"{Name} = {Value:X}"
		};
	}

	// List of stop conditions that can be changed by the main thread while the simulation thread reads it
	public class StopConditionList
	{
		readonly List<StopCondition> list = new();
		StopCondition[] snapshot = Array.Empty<StopCondition>();

		public int Count => snapshot.Length;
		public StopCondition this[int index] => snapshot[index];
		public IReadOnlyList<StopCondition> All => snapshot;

		public void Add(StopCondition condition) => Change(() => list.Add(condition));
		public void Remove(StopCondition condition) => Change(() => list.Remove(condition));
		public void Clear() => Change(list.Clear);

		void Change(Action action)
		{
			lock (list)
			{
				action();
				snapshot = list.ToArray();
			}
		}

		internal StopCondition[] Snapshot => snapshot;
	}
}
