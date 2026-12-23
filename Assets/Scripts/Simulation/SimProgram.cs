using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using DLS.Description;

namespace DLS.Simulation
{
	// Works out the signal of one node from the signals of two others
	public struct SimOp
	{
		public int A;
		public int B;
		public int Out;
		public uint Table; // the result for each combination of the two signals (see SimTables)
	}

	// A chip with everything that's inside of it, converted into a plain list of operations that are carried out one after the other in each step of the simulation.
	// All pins that are connected with each other share a single 'node' for each of their bits, so wires don't need any time, no matter how many chips they go through.
	// This is created by SimCompiler, and has to be created again whenever something about the circuit changes.
	public class SimProgram
	{
		// The first few nodes never change
		public const int NodeDisconnected = 0;
		public const int NodeLow = 1;
		public const int NodeHigh = 2;
		public const int NumFixedNodes = 3;

		// Every so often, anything that's up to chance in a real circuit may go the other way
		const int StepsBetweenShuffles = 100;

		static int numProgramsCreated;
		public readonly int ID = Interlocked.Increment(ref numProgramsCreated);
		public readonly SimChip Root;
		public readonly SimSettings Settings;
		public int NumOps => ops.Length;
		public int NumNodes => signals.Length;

		// Signal of each node (PinState.LogicLow, LogicHigh, LogicDisconnected or LogicUnknown)
		internal readonly byte[] signals;

		readonly SimOp[] ops;
		readonly Section[] sections;
		readonly int[] conflictOps; // where signals from several sources come together
		readonly SwapPair[] swapPairs;

		readonly SimDevice[] sources; // parts that do something by themselves, such as clocks
		readonly SimDevice[] buzzers;
		readonly SimChip[] displays;
		readonly Dictionary<int, int> inputIndices = new(); // by ID
		readonly ulong[] inputStates;

		// Places in the list of wide pins, which have a node for each bit (starting with the lowest one)
		readonly int[] wideNodes;
		readonly NetSourceFinder netSources;
		readonly Dictionary<int, int[]> lateSignals;

		readonly SimpleRandom random;
		uint conflictTable = SimTables.CombineLow;
		int settledTables; // whether nothing has changed in the last step with each of the two ways to resolve conflicts

		// What has to happen in the next step?
		const int StepNotNeeded = 0; // (would have the exact same result as the last one)
		const int StepAgain = 1;
		const int StepWithNewSignals = 2;
		int needsStep = StepWithNewSignals;

		// The clock that determines how long a tick is (null if that's the speed shared by all clocks which don't have their own)
		public SimDevice GetLeadingClock()
		{
			SimDevice[] clocks = sources.Where(s => s.Type == ChipType.Clock).ToArray();
			return clocks.All(c => c.HasOwnSpeed) ? clocks.OrderByDescending(c => c.OwnSpeed).FirstOrDefault() : null;
		}

		internal SimProgram(SimCompiler.Result result, SimSettings settings)
		{
			Root = result.Root;
			Settings = settings;
			ops = result.Ops;
			sections = result.Sections;
			conflictOps = result.ConflictOps;
			swapPairs = result.SwapPairs;
			sources = result.Sources;
			buzzers = result.Buzzers;
			displays = result.Displays;
			wideNodes = result.WideNodes;
			netSources = result.NetSources;
			lateSignals = result.LateSignals;
			inputStates = new ulong[Root.InputPins.Length];
			signals = new byte[result.NumNodes];
			random = new SimpleRandom(settings.SameEveryRun ? 1 : Simulator.CreateRandomSeed());

			LoadSignals(result);
			SetProgramID(Root);
		}

		void SetProgramID(SimChip chip)
		{
			chip.ProgramID = ID;
			chip.IsNew = false;
			foreach (SimChip subChip in chip.SubChips) SetProgramID(subChip);
		}

		// Continue with the signals that the pins have had so far. Anything that isn't known starts with either a 0 or a 1, like the memory of a real circuit when it's switched on.
		void LoadSignals(SimCompiler.Result result)
		{
			signals[NodeDisconnected] = PinState.LogicDisconnected;
			signals[NodeLow] = PinState.LogicLow;
			signals[NodeHigh] = PinState.LogicHigh;

			foreach ((SimPin pin, int firstNode) in result.OutputNodes)
			{
				for (int i = 0; i < pin.BitCount; i++)
				{
					int signal = PinState.GetBitTristatedValue(pin.State, i);
					bool canBeDisconnected = pin.parentChip == Root || pin.parentChip.ChipType == ChipType.TriStateBuffer;
					if (signal == PinState.LogicUnknown || (signal == PinState.LogicDisconnected && !canBeDisconnected)) signal = Settings.SameEveryRun ? PinState.LogicLow : random.NextBit();
					signals[firstNode + i] = (byte)signal;
				}
			}

			for (int i = 0; i < Root.InputPins.Length; i++)
			{
				inputIndices[Root.InputPins[i].ID] = i;
				SetInputState(i, Root.InputPins[i].State);
			}

			// (nothing else writes to the nodes of held inputs, so they keep their value until the program is created again)
			foreach ((SimPin pin, ulong state) in result.HeldInputs)
			{
				for (int i = 0; i < pin.BitCount; i++) signals[GetNode(pin, i)] = (byte)PinState.GetBitTristatedValue(state, i);
			}

			// (some of them depend on others)
			for (int i = 0; i < 2; i++)
			{
				foreach (SimCompiler.Join join in result.Joins)
				{
					int signal = PinState.LogicDisconnected;
					foreach (int driver in join.Drivers) signal = SimTables.GetResult(SimTables.CombineLow, signal, signals[driver]);
					signals[join.Node] = (byte)signal;
				}
			}
		}

		// Something has changed, so nothing is settled anymore
		public void Wake() => Interlocked.Exchange(ref needsStep, StepWithNewSignals);

		public void Step(int frame, SimAudio audio)
		{
			int nextStep = Interlocked.Exchange(ref needsStep, StepNotNeeded);

			foreach (SimDevice source in sources)
			{
				if (source.UpdateSource(signals, frame)) nextStep = StepWithNewSignals;
			}

			if (nextStep == StepWithNewSignals) settledTables = 0;

			if (frame % StepsBetweenShuffles == 0 && !Settings.SameEveryRun) ShuffleOrder();

			if (nextStep != StepNotNeeded)
			{
				bool hasConflictOps = conflictOps.Length > 0 && !Settings.SameEveryRun;
				if (hasConflictOps) ChooseWinnerOfConflicts();

				if (Run()) settledTables = 0;
				else settledTables |= conflictTable == SimTables.CombineLow ? 1 : 2;

				if (settledTables != 3 && (hasConflictOps || settledTables == 0)) Interlocked.CompareExchange(ref needsStep, StepAgain, StepNotNeeded);
			}

			foreach (SimDevice buzzer in buzzers) buzzer.PlaySound(signals, audio);
		}

		// Carry out all of the operations. Returns true if anything has changed
		unsafe bool Run()
		{
			int changes = 0;

			fixed (SimOp* firstOp = ops)
			fixed (byte* s = signals)
			{
				SimOp* op = firstOp;

				foreach (Section section in sections)
				{
					SimOp* end = firstOp + section.OpEnd;

					for (; op < end; op++)
					{
						byte* target = s + op->Out;
						int signal = (int)(op->Table >> ((s[op->A] << 3) | (s[op->B] << 1))) & 3;
						changes |= *target ^ signal;
						*target = (byte)signal;
					}

					if (section.Device != null && section.Device.Update(signals)) changes = 1;
				}
			}

			return changes != 0;
		}

		// Set the signal of a pin that's controlled by the player
		// (for REWIND)
		internal ulong[] InputStates => inputStates;

		internal void SwapInputStates(ulong[] states)
		{
			for (int i = 0; i < states.Length && i < inputStates.Length; i++) (inputStates[i], states[i]) = (states[i], inputStates[i]);
		}

		public bool TryGetInputState(int pinID, out ulong state)
		{
			bool found = inputIndices.TryGetValue(pinID, out int index);
			state = found ? inputStates[index] : 0;
			return found;
		}

		public void SetInput(int pinID, ulong state)
		{
			if (!inputIndices.TryGetValue(pinID, out int index) || inputStates[index] == state) return;
			SetInputState(index, state);
			Wake();
		}

		void SetInputState(int index, ulong state)
		{
			SimPin pin = Root.InputPins[index];
			inputStates[index] = state;
			for (int i = 0; i < pin.BitCount; i++) signals[GetNode(pin, i)] = (byte)PinState.GetBitTristatedValue(state, i);
		}

		// When several signals are in conflict, then it's up to chance which of them wins
		void ChooseWinnerOfConflicts()
		{
			uint table = random.NextBit() == 0 ? SimTables.CombineLow : SimTables.CombineHigh;
			if (table == conflictTable) return;
			conflictTable = table;
			foreach (int index in conflictOps) ops[index].Table = table;
		}

		// When several gates are waiting for each other, then it's up to chance which of them goes first
		void ShuffleOrder()
		{
			foreach (SwapPair pair in swapPairs)
			{
				if (random.NextBit() == 0) continue;
				Array.Reverse(ops, pair.Start, pair.LengthA);
				Array.Reverse(ops, pair.Start + pair.LengthA, pair.LengthB);
				Array.Reverse(ops, pair.Start, pair.LengthA + pair.LengthB);
				(pair.LengthA, pair.LengthB) = (pair.LengthB, pair.LengthA);
			}
		}

		// ---- Reading signals ----

		int GetNode(SimPin pin, int bit) => pin.BitCount == 1 ? pin.Node : wideNodes[pin.Node + bit];

		// Nodes where signals from several sources come together and disagree (both are sending, one 0 and the other 1)
		public void AddFightingNodes(HashSet<int> nodes)
		{
			foreach (int index in conflictOps)
			{
				SimOp op = ops[index];
				int a = signals[op.A], b = signals[op.B];
				if (a > PinState.LogicHigh || b > PinState.LogicHigh || a == b) continue;
				nodes.Add(op.A);
				nodes.Add(op.B);
				nodes.Add(op.Out);
			}
		}

		// Nodes of each bit of the pin (empty if it isn't part of this program)
		public int[] NodesOf(SimPin pin)
		{
			if (pin == null || pin.Node < 0 || pin.parentChip.ProgramID != ID) return Array.Empty<int>();
			if (pin.BitCount == 1) return new[] { pin.Node };
			int[] nodes = new int[pin.BitCount];
			for (int i = 0; i < nodes.Length; i++) nodes[i] = wideNodes[pin.Node + i];
			return nodes;
		}

		// Every node that a change of the given node can lead to (through gates and parts such as memory)
		public HashSet<int> NodesReachedFrom(int start)
		{
			int[][] next = GetNextNodes();
			HashSet<int> reached = new() { start };
			Stack<int> todo = new();
			todo.Push(start);
			while (todo.Count > 0)
			{
				int node = todo.Pop();
				if (node < 0 || node >= next.Length || next[node] == null) continue;
				foreach (int n in next[node])
				{
					if (reached.Add(n)) todo.Push(n);
				}
			}

			return reached;
		}

		int[][] nextNodes;
		Dictionary<int, int> writers; // (node -> the operation that sets it, or -1 if several do)

		// Where a signal really comes from, going back past NOT gates and buffers (operations with only one input that changes).
		// A chip that turns its clock around with a NOT gate inside is then still clocked by the same clock as the chips next to it.
		public int SourceOf(int node)
		{
			if (writers == null)
			{
				Dictionary<int, int> found = new();
				for (int i = 0; i < ops.Length; i++) found[ops[i].Out] = found.ContainsKey(ops[i].Out) ? -1 : i;

				writers = found;
			}

			for (int hops = 0; hops < 32; hops++)
			{
				if (!writers.TryGetValue(node, out int index) || index < 0) break;
				SimOp op = ops[index];
				bool aChanges = Changes(op.A, op.Out), bChanges = Changes(op.B, op.Out) && op.B != op.A;
				if (aChanges == bChanges) break; // (two inputs that change, or none)
				node = aChanges ? op.A : op.B;
			}

			return node;

			// (an input that is only its own output fed back in, as in a NAND with its output wired to an input, doesn't count)
			bool Changes(int input, int output)
			{
				if (input < NumFixedNodes || input == output) return false;
				return !(writers.TryGetValue(input, out int w) && w >= 0 && (ops[w].A == output || ops[w].B == output));
			}
		}

		int[][] GetNextNodes()
		{
			if (nextNodes != null) return nextNodes;
			List<int>[] lists = new List<int>[signals.Length];
			void Link(int from, int to)
			{
				if (from < NumFixedNodes || from >= lists.Length) return;
				(lists[from] ??= new List<int>()).Add(to);
			}

			foreach (SimOp op in ops)
			{
				Link(op.A, op.Out);
				Link(op.B, op.Out);
			}

			foreach (Section section in sections)
			{
				if (section.Device == null) continue;
				foreach (int[] input in section.Device.InputNodes)
				foreach (int from in input)
				foreach (int[] output in section.Device.OutputNodes)
				foreach (int to in output)
					Link(from, to);
			}

			return nextNodes = lists.Select(l => l?.ToArray()).ToArray();
		}

		// Whether any bit of the pin is on one of the given nodes
		public bool IsOnAnyNode(SimPin pin, HashSet<int> nodes)
		{
			if (pin == null || pin.Node < 0 || pin.parentChip.ProgramID != ID || nodes.Count == 0) return false;
			if (pin.BitCount == 1) return nodes.Contains(pin.Node);
			for (int i = 0; i < pin.BitCount; i++)
			{
				if (nodes.Contains(wideNodes[pin.Node + i])) return true;
			}

			return false;
		}

		// The same, but for a pin that may not be part of this program (which counts as not driven)
		public ulong GetStateSafe(SimPin pin)
		{
			if (pin == null || pin.Node < 0 || pin.parentChip.ProgramID != ID)
			{
				ulong state = 0;
				PinState.SetAllDisconnected(ref state);
				return state;
			}

			return GetState(pin);
		}

		public ulong GetState(SimPin pin)
		{
			if (pin.BitCount == 1) return PinState.FromTristatedValue(GetSignal(pin.Node));

			ulong state = 0;
			for (int i = 0; i < pin.BitCount; i++) state |= PinState.FromTristatedValue(GetSignal(wideNodes[pin.Node + i])) << i;
			return state;
		}

		int GetSignal(int node)
		{
			if (!lateSignals.TryGetValue(node, out int[] drivers)) return signals[node];

			// The part that this is for has already used the signal before everything had arrived there
			int low = PinState.LogicDisconnected;
			int high = PinState.LogicDisconnected;

			foreach (int driver in drivers)
			{
				low = SimTables.GetResult(SimTables.CombineLow, low, signals[driver]);
				high = SimTables.GetResult(SimTables.CombineHigh, high, signals[driver]);
			}

			return low == high ? low : signals[node];
		}

		// Pass on the current signals to all pins
		public void UpdateAllPins() => UpdateAllPins(Root);

		void UpdateAllPins(SimChip chip)
		{
			UpdatePinsOfChip(chip);
			foreach (SimChip subChip in chip.SubChips) UpdateAllPins(subChip);
		}

		// Pass on the current signals to the pins of a chip and to those of the parts that it consists of, as well as to all displays
		public void UpdateVisiblePins(SimChip chip)
		{
			UpdatePinsOfChip(chip);
			foreach (SimChip subChip in chip.SubChips) UpdatePinsOfChip(subChip);
			foreach (SimChip display in displays) UpdatePinsOfChip(display);
			if (chip.ProgramID == ID) UpdateLatestSources(chip);
		}

		public void UpdatePinsInside(SimChip chip)
		{
			UpdatePinsOfChip(chip);
			foreach (SimChip subChip in chip.SubChips) UpdatePinsOfChip(subChip);
		}

		void UpdatePinsOfChip(SimChip chip)
		{
			if (chip.ProgramID != ID) return; // (has just been added, or it's in another tab)

			foreach (SimPin pin in chip.InputPins) Update(pin);
			foreach (SimPin pin in chip.OutputPins) Update(pin);

			void Update(SimPin pin)
			{
				if (pin.Node >= 0) pin.State = GetState(pin);
				if (pin.JoinPin_Inside?.Node >= 0) pin.JoinPin_Inside.State = GetState(pin.JoinPin_Inside);
				if (pin.JoinPin_Outside?.Node >= 0) pin.JoinPin_Outside.State = GetState(pin.JoinPin_Outside);
			}
		}

		// Keep track of where the signal on each pin is coming from (which determines its colour)
		void UpdateLatestSources(SimChip chip)
		{
			foreach (SimPin source in chip.InputPins) NotifyTargets(source);

			foreach (SimChip subChip in chip.SubChips)
			{
				foreach (SimPin source in subChip.OutputPins) NotifyTargets(source);
			}

			void NotifyTargets(SimPin source)
			{
				foreach (SimPin target in source.ConnectedTargetPins)
				{
					if (target.JoinedSourcePins != null)
					{
						SimPin arrivalPin = netSources.FindSendingPin(target, this);
						if (arrivalPin != null) SetLatestSource(target, arrivalPin);
					}
					else if (target.numInputConnections == 1 || source.IsSending || target.latestSourceID == -1) SetLatestSource(target, source);

					if (target.JoinedTargetPins == null) continue;
					foreach (SimPin joinedPin in target.JoinedTargetPins)
					{
						joinedPin.latestSourceID = target.latestSourceID;
						joinedPin.latestSourceParentChipID = target.latestSourceParentChipID;
					}
				}
			}

			static void SetLatestSource(SimPin pin, SimPin source)
			{
				pin.latestSourceID = source.ID;
				pin.latestSourceParentChipID = source.parentChip.ID;
			}
		}

		internal bool IsSending(SimPin pin, int bit) => signals[GetNode(pin, bit)] != PinState.LogicDisconnected;

		// Operations up to the given one, followed by a part that's too complex for those
		internal readonly struct Section
		{
			public readonly int OpEnd;
			public readonly SimDevice Device;

			public Section(int opEnd, SimDevice device)
			{
				OpEnd = opEnd;
				Device = device;
			}
		}

		// Operations that can trade places with the ones that come after them
		internal class SwapPair
		{
			public int Start;
			public int LengthA;
			public int LengthB;
		}
	}

	public readonly struct SimSettings
	{
		public readonly bool UnknownSignals; // gates can't tell what an input without a signal is (otherwise it counts as 0)
		public readonly bool SameEveryRun; // leave nothing to chance

		public SimSettings(bool unknownSignals, bool sameEveryRun)
		{
			UnknownSignals = unknownSignals;
			SameEveryRun = sameEveryRun;
		}

		public bool Equals(SimSettings other) => UnknownSignals == other.UnknownSignals && SameEveryRun == other.SameEveryRun;
	}

	// The result of a gate for each combination of its two inputs. There are four possible signals, so this fits in 32 bits (with 2 bits for each result)
	public static class SimTables
	{
		public static readonly uint Nand = Create((a, b) => a == Low || b == Low ? High : a == High && b == High ? Low : Unknown);
		public static readonly uint NandWithoutUnknown = Create((a, b) => a == High && b == High ? Low : High);

		// Passes on the first signal, but only while the second one is on
		public static readonly uint Buffer = Create((a, enable) => enable == Low ? Disconnected : enable == High && a != Disconnected ? a : Unknown);
		public static readonly uint BufferWithoutUnknown = Create((a, enable) => enable == High ? a : Disconnected);

		// Several signals on the same wire
		public static readonly uint CombineLow = Create((a, b) => Combine(a, b, Low));
		public static readonly uint CombineHigh = Create((a, b) => Combine(a, b, High));

		// The second signal only counts as long as nothing is sent by the first one
		public static readonly uint FillIn = Create((a, b) => a == Disconnected ? b : a);

		const int Low = PinState.LogicLow;
		const int High = PinState.LogicHigh;
		const int Disconnected = PinState.LogicDisconnected;
		const int Unknown = PinState.LogicUnknown;

		public static int GetResult(uint table, int a, int b) => (int)(table >> ((a << 3) | (b << 1))) & 3;

		static int Combine(int a, int b, int resultOfConflict)
		{
			if (a == Disconnected || a == b) return b;
			if (b == Disconnected) return a;
			return a == Unknown || b == Unknown ? Unknown : resultOfConflict;
		}

		static uint Create(Func<int, int, int> function)
		{
			uint table = 0;
			for (int a = 0; a < 4; a++)
			{
				for (int b = 0; b < 4; b++) table |= (uint)function(a, b) << ((a << 3) | (b << 1));
			}

			return table;
		}
	}

	public class SimpleRandom
	{
		uint state;
		public SimpleRandom(uint seed) => state = seed * 747796405 + 2891336453;

		public uint Next()
		{
			state = state * 747796405 + 2891336453;
			uint result = ((state >> (int)((state >> 28) + 4)) ^ state) * 277803737;
			return (result >> 22) ^ result;
		}

		public int NextBit() => (int)(Next() >> 31);
		public int Next(int max) => (int)(Next() % (uint)max);
	}
}
