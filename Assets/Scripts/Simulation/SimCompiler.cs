using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;

namespace DLS.Simulation
{
	// Converts a chip into a SimProgram:
	// 1) Collect everything that's inside of it, on all levels.
	// 2) Sort the parts of each chip, such that signals arrive at a part before it's that part's turn. Where parts are waiting for each other, there's no right order,
	//    so one of them has to go first with what it has received in the last step.
	// 3) Find out which pins are connected with each other, and give each of them its nodes.
	// 4) Write down the operations in that order.
	class SimCompiler
	{
		const int MaxSwapLength = 64;

		readonly SimSettings settings;
		readonly SimpleRandom random;
		readonly SimChip root;

		// ---- Connections ---- (the sources of each pin are in a linked list)
		readonly List<SimPin> pins = new();
		readonly List<int> firstLinks = new(); // for each pin
		readonly List<(SimPin source, int nextLink)> links = new();
		readonly Dictionary<SimPin, (SimFold fold, int index)> foldedPins = new(); // all pins that get their signal from a fold

		// ---- Nodes ----
		readonly List<int> wideNodes = new();
		readonly List<(SimPin pin, int bit)> nodesBeingResolved = new();
		readonly List<(SimPin pin, int firstNode)> outputNodes = new();
		readonly List<Join> joins = new();
		readonly Dictionary<int, Join> joinsByNode = new();
		readonly Dictionary<int, List<(Join join, int driverIndex)>> joinsByDriver = new();
		readonly Dictionary<int[], Join[]> joinsBySources = new(new SequenceComparer());
		readonly Dictionary<int[], Join> sharedJoinsByDrivers = new(new SequenceComparer());
		readonly Dictionary<SimPin, Join[]> joinsByPin = new(); // one for each bit
		readonly List<(SimPin[] sources, Join[] joins)> joinsWithoutDrivers = new();
		readonly Dictionary<SimPin, List<(Join[] joins, int sourceIndex)>> joinsBySourcePin = new();
		readonly NetSourceFinder netSources = new();
		int numNodes = SimProgram.NumFixedNodes;
		int loopStart = int.MaxValue;

		// ---- Operations ----
		SimOp[] ops = new SimOp[256];
		int numOps;
		readonly List<SimProgram.Section> sections = new();
		readonly List<int> conflictOps = new();
		readonly List<SimProgram.SwapPair> swapPairs = new();
		readonly List<SimDevice> sources = new();
		readonly List<SimDevice> buzzers = new();
		readonly List<SimChip> displays = new();
		readonly HashSet<int> alwaysDriven = new() { SimProgram.NodeLow, SimProgram.NodeHigh };
		readonly Dictionary<int, int[]> lateSignals = new(); // sources of those wires where something arrives after the signal has been used
		readonly List<(SimPin pin, ulong state)> heldInputs = new(); // inputs that the player holds at a value of their own
		readonly Dictionary<int, int> replacements = new(); // nodes which currently have the same signal as another one, so there's no need to copy it
		readonly uint nandTable, bufferTable;

		internal class Result
		{
			public SimChip Root;
			public SimOp[] Ops;
			public SimProgram.Section[] Sections;
			public int[] ConflictOps;
			public SimProgram.SwapPair[] SwapPairs;
			public SimDevice[] Sources;
			public SimDevice[] Buzzers;
			public SimChip[] Displays;
			public List<Join> Joins;
			public Dictionary<int, int[]> LateSignals;
			public int[] WideNodes;
			public NetSourceFinder NetSources;
			public List<(SimPin pin, int firstNode)> OutputNodes;
			public List<(SimPin pin, ulong state)> HeldInputs;
			public int NumNodes;
		}

		// Combines the signals from several sources.
		// If it's for a regular pin, then the part that it belongs to works with whatever has arrived there in the current step, by the time that it's this part's turn. That only makes a difference
		// for wires that lead in a circle, for example if an output of a part is connected to one of its own inputs. (If nothing has arrived, then it's what had been there at the end of the last step.)
		// On the other hand, the wires on two-way pins are shared by everything that's connected to them, so in this case it's always the latest signal from all of the sources.
		internal class Join
		{
			public int[] Drivers;
			public bool[] HasArrived; // in the current step
			public int Node;
			public int FirstTempNode; // for intermediate results
			public bool IsShared; // (two-way pins)
			public bool IsOutdated; // something has arrived that hasn't been taken into account yet
			public bool IsUpToDateInStep; // has been updated in the current step
			public bool IsNeededInNextStep;

			public void SetDrivers(int[] drivers)
			{
				Drivers = drivers;
				HasArrived = drivers.Select(d => d < SimProgram.NumFixedNodes).ToArray();
				IsOutdated = HasArrived.Contains(true);
			}
		}

		class SequenceComparer : IEqualityComparer<int[]>
		{
			public bool Equals(int[] a, int[] b) => a.AsSpan().SequenceEqual(b);

			public int GetHashCode(int[] numbers)
			{
				HashCode hash = new();
				foreach (int number in numbers) hash.Add(number);
				return hash.ToHashCode();
			}
		}

		SimCompiler(SimChip root, SimSettings settings)
		{
			this.root = root;
			this.settings = settings;
			random = new SimpleRandom(settings.SameEveryRun ? 1 : Simulator.CreateRandomSeed());
			nandTable = settings.UnknownSignals ? SimTables.Nand : SimTables.NandWithoutUnknown;
			bufferTable = settings.UnknownSignals ? SimTables.Buffer : SimTables.BufferWithoutUnknown;
		}

		public static SimProgram Compile(SimChip root, SimSettings settings) => new(new SimCompiler(root, settings).Run(), settings);

		Result Run()
		{
			RegisterPins(root);
			RegisterConnections(root);
			SortParts(root);
			foreach (SimPin pin in root.InputPins) AddOutputNodes(pin);
			AddHeldInputs(root);
			AddOutputNodes(root);
			foreach (SimPin pin in pins) Resolve(pin);

			PrepareJoins();

			foreach (SimPin pin in root.InputPins) NotifyWritten(pin);
			foreach ((SimPin pin, ulong _) in heldInputs) NotifyWritten(pin);
			NotifyArrived(root.InputPins);
			AddSources(root);
			AddOps(root);
			FinishJoins();
			sections.Add(new SimProgram.Section(numOps, null));
			Array.Resize(ref ops, numOps);

			return new Result
			{
				Root = root,
				Ops = ops,
				Sections = sections.ToArray(),
				ConflictOps = conflictOps.ToArray(),
				SwapPairs = swapPairs.ToArray(),
				Sources = sources.ToArray(),
				Buzzers = buzzers.ToArray(),
				Displays = displays.ToArray(),
				Joins = joins,
				LateSignals = lateSignals,
				WideNodes = wideNodes.ToArray(),
				NetSources = netSources,
				OutputNodes = outputNodes,
				HeldInputs = heldInputs,
				NumNodes = numNodes
			};
		}

		// ---- 1) Collect everything ----

		void RegisterPins(SimChip chip)
		{
			foreach (SimPin pin in chip.InputPins) Register(pin);
			foreach (SimPin pin in chip.OutputPins) Register(pin);

			foreach (SimFold fold in chip.InputFolds ?? Array.Empty<SimFold>())
			{
				for (int i = 0; i < fold.Pins.Length; i++) foldedPins[fold.Pins[i]] = (fold, i);
			}

			foreach (SimFold fold in chip.OutputFolds ?? Array.Empty<SimFold>()) foldedPins[fold.WidePin] = (fold, -1);

			foreach (SimChip subChip in chip.SubChips) RegisterPins(subChip);

			void Register(SimPin pin)
			{
				RegisterPin(pin);
				if (pin.JoinPin_Inside != null) pin.JoinPin_Inside.Index = -1;
				if (pin.JoinPin_Outside != null) pin.JoinPin_Outside.Index = -1;
			}
		}

		void RegisterPin(SimPin pin)
		{
			pin.Index = pins.Count;
			pins.Add(pin);
			firstLinks.Add(-1);

			// (a pin with several bits has its nodes in a separate list)
			pin.Node = pin.BitCount == 1 ? SimPin.NodeUnresolved : wideNodes.Count;
			if (pin.BitCount > 1) wideNodes.AddRange(Enumerable.Repeat(SimPin.NodeUnresolved, pin.BitCount));
		}

		void RegisterConnections(SimChip chip)
		{
			foreach (SimPin pin in chip.InputPins) RegisterTargets(pin);
			foreach (SimPin pin in chip.OutputPins) RegisterJoinPin(pin);

			foreach (SimChip subChip in chip.SubChips)
			{
				foreach (SimPin pin in subChip.OutputPins) RegisterTargets(pin);
				foreach (SimPin pin in subChip.InputPins) RegisterJoinPin(pin);
				if (!subChip.IsBuiltin) RegisterConnections(subChip);
			}

			void RegisterJoinPin(SimPin pin)
			{
				SimPin joinPin = pin.GetJoinPin(chip);
				if (joinPin != null && joinPin.Index == -1) RegisterPin(joinPin);
			}

			void RegisterTargets(SimPin source)
			{
				RegisterJoinPin(source);

				foreach (SimPin target in source.ConnectedTargetPins)
				{
					if (target.Index == -1 || target.Index >= pins.Count || pins[target.Index] != target) continue; // (has been removed, see SimChip.RemovePin)
					links.Add((source, firstLinks[target.Index]));
					firstLinks[target.Index] = links.Count - 1;
				}
			}
		}

		// ---- 2) Sort parts ----

		// Also finds out if the chip has memory, which means that its outputs don't only depend on its current inputs
		void SortParts(SimChip chip)
		{
			SimChip[] parts = chip.SubChips;
			int count = parts.Length;
			bool hasLoop = false;

			foreach (SimChip part in parts)
			{
				if (!part.IsBuiltin) SortParts(part);
				else part.HasMemory = IsMemoryType(part.ChipType);
			}

			if (chip.IsSorted) return;
			chip.IsSorted = true;

			// ---- Find out which other parts each of them has to wait for ----
			int[] numMissing = new int[count];
			List<int>[] targets = new List<int>[count];
			List<(int pinIndex, int source)>[] incoming = new List<(int, int)>[count];

			for (int i = 0; i < count; i++)
			{
				targets[i] = new List<int>();
				incoming[i] = new List<(int, int)>();
				parts[i].Index = i;
				parts[i].HasToGoFirst = false;
			}

			for (int i = 0; i < count; i++)
			{
				for (int pinIndex = 0; pinIndex < parts[i].InputPins.Length; pinIndex++)
				{
					SimPin pin = parts[i].InputPins[pinIndex];
					SimPin joinPin = pin.JoinPin_Outside;

					if (joinPin?.JoinedSourcePins != null)
					{
						foreach (SimPin source in joinPin.JoinedSourcePins) AddSource(source, i, pinIndex);
					}
					else
					{
						for (int link = firstLinks[(joinPin ?? pin).Index]; link != -1; link = links[link].nextLink) AddSource(links[link].source, i, pinIndex);
					}
				}
			}

			// ---- Sort ----
			SimChip[] sorted = new SimChip[count];
			bool[] isDone = new bool[count];
			Queue<int> ready = new();
			for (int i = 0; i < count; i++)
			{
				if (numMissing[i] == 0) ready.Enqueue(i);
			}

			for (int numDone = 0; numDone < count; numDone++)
			{
				int next;

				if (ready.Count > 0) next = ready.Dequeue();
				else
				{
					next = ChooseStuckPart();
					parts[next].HasToGoFirst = true;
					hasLoop = true;
				}

				isDone[next] = true;
				sorted[numDone] = parts[next];

				foreach (int target in targets[next])
				{
					numMissing[target]--;
					if (numMissing[target] == 0 && !isDone[target]) ready.Enqueue(target);
				}
			}

			chip.SubChips = sorted;
			chip.HasMemory = hasLoop || parts.Any(p => p.HasMemory);
			return;

			void AddSource(SimPin sourcePin, int target, int pinIndex)
			{
				int source = sourcePin.parentChip.Index;
				if (source == target || source >= count || parts[source] != sourcePin.parentChip) return; // (for example, an input pin of the chip itself)
				targets[source].Add(target);
				incoming[target].Add((pinIndex, source));
				numMissing[target]++;
			}

			// All remaining parts are waiting for each other, so choose the one that's the least affected by not having received everything yet
			int ChooseStuckPart()
			{
				int best = -1;
				float bestScore = float.MaxValue;
				int numEqual = 0;

				for (int i = 0; i < count; i++)
				{
					if (isDone[i]) continue;

					// Parts with memory (such as registers) usually only need their inputs at the next clock tick. Buses and splitters would merely pass on an old signal.
					float score = (float)incoming[i].Where(x => !isDone[x.source]).Select(x => x.pinIndex).Distinct().Count() / parts[i].InputPins.Length;
					if (!parts[i].HasMemory) score += 10;
					if (IsPassThroughType(parts[i].ChipType)) score += 100;

					if (score < bestScore)
					{
						bestScore = score;
						best = i;
						numEqual = 1;
					}
					else if (score == bestScore && !settings.SameEveryRun && random.Next(++numEqual) == 0) best = i;
				}

				return best;
			}
		}

		static bool IsMemoryType(ChipType type) => type is ChipType.Ram or ChipType.dev_Ram_8Bit or ChipType.DisplayRGB or ChipType.DisplayDot or ChipType.Pulse or ChipType.Dice or ChipType.TextScreen;
		static bool IsPassThroughType(ChipType type) => type is ChipType.Split or ChipType.Merge or ChipType.Bus;

		// ---- 3) Give nodes to all pins ----

		// First come the pins where signals are created (in the order in which this happens, since memory is faster that way)
		void AddOutputNodes(SimChip chip)
		{
			foreach (SimChip part in chip.SubChips)
			{
				if (!part.IsBuiltin) AddOutputNodes(part);
				else if (HasOutputNodes(part.ChipType))
				{
					foreach (SimPin pin in part.OutputPins)
					{
						if (!foldedPins.ContainsKey(pin)) AddOutputNodes(pin);
					}
				}
			}
		}

		void AddOutputNodes(SimPin pin)
		{
			outputNodes.Add((pin, numNodes));
			for (int i = 0; i < pin.BitCount; i++) SetNode(pin, i, numNodes++);
		}

		// An input that the player holds at a value of its own works like an input of the outer chip: it gets nodes of its own, which nothing else writes to
		void AddHeldInputs(SimChip chip)
		{
			foreach (SimChip part in chip.SubChips)
			{
				if (part.IsBuiltin) continue;
				Dictionary<int, ulong> held = part.HeldInputs;

				if (held != null)
				{
					foreach (SimPin pin in part.InputPins)
					{
						if (!held.TryGetValue(pin.ID, out ulong state) || pin.Index == -1) continue;
						AddOutputNodes(pin);
						heldInputs.Add((pin, state));
					}
				}

				AddHeldInputs(part);
			}
		}

		static bool HasOutputNodes(ChipType type) => !IsPassThroughType(type) && !ChipTypeHelper.IsConstantType(type);

		void Resolve(SimPin pin)
		{
			for (int i = 0; i < pin.BitCount; i++) GetNode(pin, i);
		}

		void SetNode(SimPin pin, int bit, int node)
		{
			if (pin.BitCount == 1) pin.Node = node;
			else wideNodes[pin.Node + bit] = node;
		}

		int GetNode(SimPin pin, int bit)
		{
			int node = pin.BitCount == 1 ? pin.Node : wideNodes[pin.Node + bit];
			if (node >= 0) return node;

			if (node == SimPin.NodeBeingResolved)
			{
				// Wires that lead in a circle don't contribute any signal
				loopStart = Math.Min(loopStart, nodesBeingResolved.IndexOf((pin, bit)));
				return SimProgram.NodeDisconnected;
			}

			int depth = nodesBeingResolved.Count;
			int outerLoopStart = loopStart;
			loopStart = int.MaxValue;
			nodesBeingResolved.Add((pin, bit));
			SetNode(pin, bit, SimPin.NodeBeingResolved);

			node = FindNode(pin, bit);

			// If it's part of a circle that begins with another pin, then it has to be looked at again from the outside
			nodesBeingResolved.RemoveAt(depth);
			bool isInLoop = loopStart < depth;
			SetNode(pin, bit, isInLoop ? SimPin.NodeUnresolved : node);
			loopStart = isInLoop ? Math.Min(loopStart, outerLoopStart) : outerLoopStart;
			return node;
		}

		int FindNode(SimPin pin, int bit)
		{
			SimChip chip = pin.parentChip;

			if (pin.JoinedSourcePins != null)
			{
				NetSourceFinder.Net net = netSources.GetNet(pin, bit);
				if (net.FirstPlace != (pin, bit)) return GetNode(net.FirstPlace.joinPin, net.FirstPlace.bit);
				return GetNodeOfSharedWire(net.Sources.Select(s => GetNode(s.pin, s.bit)));
			}

			if (pin.JoinedTargetPins != null) return FindNodeOfSources(pin, bit);

			if (foldedPins.Count > 0 && foldedPins.TryGetValue(pin, out (SimFold fold, int index) folded))
			{
				SimFold fold = folded.fold;
				if (folded.index != -1) return GetNode(fold.WidePin, fold.LowestBits[folded.index] + bit);
				int index = fold.GetPinIndex(bit);
				return GetNode(fold.Pins[index], bit - fold.LowestBits[index]);
			}

			if (chip.IsBuiltin && !pin.isInput) return FindNodeOfBuiltin(chip, pin, bit);

			SimPin joinPin = pin.isInput ? pin.JoinPin_Outside : pin.JoinPin_Inside;
			return joinPin != null ? GetNode(joinPin, bit) : FindNodeOfSources(pin, bit);
		}

		// Some parts don't need any time, so they only pass on signals from one pin to another
		int FindNodeOfBuiltin(SimChip chip, SimPin pin, int bit)
		{
			switch (chip.ChipType)
			{
				case ChipType.Constant_0: return SimProgram.NodeLow;
				case ChipType.Constant_1: return SimProgram.NodeHigh;
				case ChipType.Bus: return GetNode(chip.InputPins[0], bit);
				case ChipType.Split:
				{
					for (int i = chip.OutputPins.Length - 1; chip.OutputPins[i] != pin; i--) bit += chip.OutputPins[i].BitCount; // (the last pin has the lowest bits)
					return GetNode(chip.InputPins[0], bit);
				}
				case ChipType.Merge:
				{
					for (int i = chip.InputPins.Length - 1; i >= 0; i--)
					{
						SimPin inputPin = chip.InputPins[i];
						if (bit < inputPin.BitCount) return GetNode(inputPin, bit);
						bit -= inputPin.BitCount;
					}

					break;
				}
			}

			return SimProgram.NodeDisconnected;
		}

		int FindNodeOfSources(SimPin pin, int bit)
		{
			int link = firstLinks[pin.Index];
			if (link == -1) return SimProgram.NodeDisconnected;
			if (links[link].nextLink == -1) return GetNode(links[link].source, bit);

			if (!joinsByPin.TryGetValue(pin, out Join[] pinJoins))
			{
				List<SimPin> pinSources = new();
				for (; link != -1; link = links[link].nextLink) pinSources.Add(links[link].source);
				pinJoins = GetJoins(pin, pinSources.Distinct().OrderBy(s => s.Index).ToArray());
				joinsByPin.Add(pin, pinJoins);
			}

			return pinJoins[bit].Node;
		}

		Join[] GetJoins(SimPin pin, SimPin[] pinSources)
		{
			// Pins that are connected to the same things can share the result. But if a part just passes it on, then it also has to be available later on, so it needs one for itself.
			int owner = IsPassThroughType(pin.parentChip.ChipType) ? pin.Index : -1;
			int[] key = pinSources.Select(s => s.Index).Append(owner).ToArray();
			if (joinsBySources.TryGetValue(key, out Join[] result)) return result;

			result = new Join[pin.BitCount];
			for (int i = 0; i < result.Length; i++) result[i] = AddJoin();
			joinsBySources.Add(key, result);
			joinsWithoutDrivers.Add((pinSources, result));
			return result;
		}

		Join AddJoin()
		{
			Join join = new() { Node = numNodes++ };
			joins.Add(join);
			joinsByNode.Add(join.Node, join);
			return join;
		}

		int GetNodeOfSharedWire(IEnumerable<int> drivers)
		{
			SortedSet<int> allDrivers = new();
			foreach (int driver in drivers)
			{
				if (joinsByNode.TryGetValue(driver, out Join other) && other.IsShared) allDrivers.UnionWith(other.Drivers);
				else if (driver != SimProgram.NodeDisconnected) allDrivers.Add(driver);
			}

			if (allDrivers.Count == 0) return SimProgram.NodeDisconnected;
			if (allDrivers.Count == 1) return allDrivers.Min;

			int[] all = allDrivers.ToArray();

			if (!sharedJoinsByDrivers.TryGetValue(all, out Join join))
			{
				join = AddJoin();
				join.IsShared = true;
				join.SetDrivers(all);
				sharedJoinsByDrivers.Add(all, join);
			}

			return join.Node;
		}

		void PrepareJoins()
		{
			foreach ((SimPin[] pinSources, Join[] pinJoins) in joinsWithoutDrivers)
			{
				for (int i = 0; i < pinJoins.Length; i++)
				{
					int bit = i, ownNode = pinJoins[i].Node;
					pinJoins[i].SetDrivers(pinSources.Select(s => GetNode(s, bit)).Select(n => n == ownNode ? SimProgram.NodeDisconnected : n).ToArray());
				}

				for (int i = 0; i < pinSources.Length; i++)
				{
					if (!joinsBySourcePin.TryGetValue(pinSources[i], out List<(Join[], int)> list)) joinsBySourcePin.Add(pinSources[i], list = new List<(Join[], int)>());
					list.Add((pinJoins, i));
				}
			}

			foreach (Join join in joins)
			{
				join.FirstTempNode = numNodes;
				numNodes += Math.Max(0, join.Drivers.Length - 2);

				for (int i = 0; i < join.Drivers.Length; i++)
				{
					// (shared wires can change at any time)
					if (!join.IsShared && !(joinsByNode.TryGetValue(join.Drivers[i], out Join driver) && driver.IsShared)) continue;
					if (!joinsByDriver.TryGetValue(join.Drivers[i], out List<(Join, int)> list)) joinsByDriver.Add(join.Drivers[i], list = new List<(Join, int)>());
					list.Add((join, i));
				}
			}
		}

		// ---- 4) Write down the operations ----

		// Parts that do something by themselves come before everything else
		void AddSources(SimChip chip)
		{
			foreach (SimChip subChip in chip.SubChips)
			{
				if (!subChip.IsBuiltin) AddSources(subChip);
				else if (SimDevice.IsSource(subChip.ChipType))
				{
					sources.Add(CreateDevice(subChip));
					foreach (SimPin pin in subChip.OutputPins) NotifyWritten(pin);
				}
			}
		}

		void AddOps(SimChip chip)
		{
			bool isAfterStuckPart = false, isStuckPartSimple = false;
			int stuckPartStart = 0;

			foreach (SimChip part in chip.SubChips)
			{
				int start = numOps, numSectionsBefore = sections.Count, numConflictOpsBefore = conflictOps.Count;

				UpdateJoins(part.InputPins, chip);

				if (part.IsBuiltin) AddBuiltin(part);
				else
				{
					// (whatever is on the chip's pins gets sent to the parts inside of it, even if it has been there for longer)
					NotifyArrived(part.InputPins);
					AddOps(part);
				}

				NotifyArrived(part.OutputPins);

				if (numOps == start && sections.Count == numSectionsBefore) continue;
				bool isSimple = sections.Count == numSectionsBefore && conflictOps.Count == numConflictOpsBefore;
				if (isAfterStuckPart && isStuckPartSimple && isSimple && numOps - stuckPartStart <= MaxSwapLength) AddSwapPair(stuckPartStart, start);
				isAfterStuckPart = part.HasToGoFirst;
				isStuckPartSimple = isSimple;
				stuckPartStart = start;
			}

			UpdateJoins(chip.OutputPins, chip);
		}

		void AddSwapPair(int start, int middle)
		{
			// (they must not overlap, so if there are any inside of the two parts already, then leave it at that)
			if (swapPairs.Count > 0 && swapPairs[^1].Start + swapPairs[^1].LengthA + swapPairs[^1].LengthB > start) return;
			swapPairs.Add(new SimProgram.SwapPair { Start = start, LengthA = middle - start, LengthB = numOps - middle });
		}

		void AddBuiltin(SimChip chip)
		{
			switch (chip.ChipType)
			{
				case ChipType.Nand:
				case ChipType.TriStateBuffer:
				{
					SimPin output = chip.OutputPins[0];
					AddOp(Read(chip.InputPins[0], 0), Read(chip.InputPins[1], 0), GetNode(output, 0), chip.ChipType == ChipType.Nand ? nandTable : bufferTable);
					if (chip.ChipType == ChipType.Nand) alwaysDriven.Add(GetNode(output, 0));
					NotifyWritten(output);
					break;
				}
				case ChipType.Rom_256x16:
				case ChipType.Ram:
				case ChipType.dev_Ram_8Bit:
				case ChipType.DisplayRGB:
				case ChipType.DisplayDot:
				case ChipType.Pulse:
				case ChipType.Dice:
				case ChipType.TextScreen:
				{
					SimDevice device = CreateDevice(chip); // (may add some operations)
					sections.Add(new SimProgram.Section(numOps, device));
					foreach (SimPin pin in chip.OutputPins) NotifyWritten(pin);
					break;
				}
				case ChipType.Buzzer:
				{
					buzzers.Add(CreateDevice(chip));
					break;
				}
				case ChipType.SevenSegmentDisplay:
				case ChipType.HexDisplay:
				case ChipType.DisplayLED:
				case ChipType.LedBar:
				{
					displays.Add(chip);
					break;
				}
			}
		}

		SimDevice CreateDevice(SimChip chip)
		{
			int[][] inputs = chip.InputPins.Select(p => Enumerable.Range(0, p.BitCount).Select(i => Read(p, i)).ToArray()).ToArray();
			int[][] outputs = chip.OutputPins.Select(p => Enumerable.Range(0, p.BitCount).Select(i => GetNode(p, i)).ToArray()).ToArray();
			return new SimDevice(chip, inputs, outputs, settings);
		}

		// Get the node where a signal can be found at this point
		int Read(SimPin pin, int bit) => Read(GetNode(pin, bit));

		int Read(int node)
		{
			if (joinsByNode.TryGetValue(node, out Join join))
			{
				if (join.IsShared && join.IsOutdated) Update(join);
				if (!join.IsUpToDateInStep) join.IsNeededInNextStep = true;
			}

			return replacements.TryGetValue(node, out int replacement) ? replacement : node;
		}

		void NotifyWritten(SimPin pin)
		{
			for (int i = 0; i < pin.BitCount; i++) NotifyWritten(GetNode(pin, i));
		}

		void NotifyWritten(int node)
		{
			if (!joinsByDriver.TryGetValue(node, out List<(Join, int)> affected)) return;

			foreach ((Join join, int driverIndex) in affected)
			{
				bool isNew = !join.IsOutdated;
				join.IsOutdated = true;
				join.HasArrived[driverIndex] = true;
				if (join.IsShared && isNew) NotifyWritten(join.Node);
			}
		}

		// Called when pins have sent their signals to everything that they're connected to
		void NotifyArrived(SimPin[] sourcePins)
		{
			if (joinsBySourcePin.Count == 0) return;

			foreach (SimPin source in sourcePins)
			{
				if (!joinsBySourcePin.TryGetValue(source, out List<(Join[], int)> affected)) continue;

				foreach ((Join[] pinJoins, int sourceIndex) in affected)
				{
					foreach (Join join in pinJoins)
					{
						join.IsOutdated = true;
						join.HasArrived[sourceIndex] = true;
					}
				}
			}
		}

		// Called when it's a part's turn (or for the output pins of a chip, once everything inside of it is done)
		void UpdateJoins(SimPin[] partPins, SimChip chip)
		{
			if (joinsByPin.Count == 0) return;

			foreach (SimPin pin in partPins)
			{
				if (!joinsByPin.TryGetValue(pin.GetJoinPin(chip) ?? pin, out Join[] pinJoins)) continue;
				foreach (Join join in pinJoins)
				{
					if (join.IsOutdated) Update(join);
				}
			}
		}

		void Update(Join join, bool isEndOfStep = false)
		{
			join.IsOutdated = false;
			join.IsUpToDateInStep = true;

			int numTempNodes = 0;
			int[] arrived = GetDrivers(i => join.IsShared || isEndOfStep || join.HasArrived[i]);
			int[] late = GetDrivers(i => !(join.IsShared || isEndOfStep || join.HasArrived[i])).Except(arrived).ToArray();
			replacements.Remove(join.Node);

			// As long as nothing is sent by those that have arrived, it's still what the others had sent in the last step
			bool needsLate = late.Length > 0 && !arrived.Any(alwaysDriven.Contains);
			int result = Combine(arrived, !needsLate);

			if (needsLate)
			{
				int resultOfLate = Combine(late, false);
				AddOp(result, resultOfLate, join.Node, SimTables.FillIn);
				result = join.Node;
			}

			if (result != join.Node)
			{
				if (join.IsNeededInNextStep) AddOp(result, SimProgram.NodeDisconnected, join.Node, SimTables.CombineLow);
				else replacements.Add(join.Node, result);
			}

			NotifyWritten(join.Node);

			int[] GetDrivers(Func<int, bool> condition) => join.Drivers.Where((d, i) => d != SimProgram.NodeDisconnected && condition(i)).Select(Read).Distinct().ToArray();

			int Combine(int[] drivers, bool isFinal)
			{
				if (drivers.Length == 0) return SimProgram.NodeDisconnected;
				int node = drivers[0];

				for (int i = 1; i < drivers.Length; i++)
				{
					int target = isFinal && i == drivers.Length - 1 ? join.Node : join.FirstTempNode + numTempNodes++;
					conflictOps.Add(numOps);
					AddOp(node, drivers[i], target, SimTables.CombineLow);
					node = target;
				}

				return node;
			}
		}

		// Some signals have to be available in the next step, before anything new has arrived
		void FinishJoins()
		{
			UpdateSharedJoins();

			foreach (Join join in joins)
			{
				if (join.Drivers.Length > 0 && join.IsNeededInNextStep && (join.IsOutdated || !join.IsUpToDateInStep)) Update(join, true);
			}

			UpdateSharedJoins();

			foreach (Join join in joins)
			{
				if (join.IsOutdated && !replacements.ContainsKey(join.Node)) lateSignals.Add(join.Node, join.Drivers.Select(GetReplacement).ToArray());
			}

			// From now on, nodes are only used for looking up what's on a pin
			if (replacements.Count == 0) return;
			for (int i = 0; i < wideNodes.Count; i++) wideNodes[i] = GetReplacement(wideNodes[i]);
			foreach (SimPin pin in pins)
			{
				if (pin.BitCount == 1) pin.Node = GetReplacement(pin.Node);
			}

			int GetReplacement(int node) => replacements.TryGetValue(node, out int replacement) ? replacement : node;

			void UpdateSharedJoins()
			{
				foreach (Join join in joins)
				{
					if (join.IsShared && join.IsOutdated) Update(join);
				}
			}
		}

		void AddOp(int a, int b, int target, uint table)
		{
			if (numOps == ops.Length) Array.Resize(ref ops, ops.Length * 2);
			ops[numOps++] = new SimOp { A = a, B = b, Out = target, Table = table };
		}
	}
}
