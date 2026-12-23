using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using DLS.Description;
using DLS.Game;
using Random = System.Random;

namespace DLS.Simulation
{
	public static class Simulator
	{
		public static readonly Random rng = new();
		static readonly Stopwatch stopwatch = Stopwatch.StartNew();
		public static int stepsPerClockTransition;
		public static int simulationFrame;

		// How the simulation is supposed to work, as chosen by the player
		public static SimSettings Settings = new(true, false);
		public static double StepsPerSecond = 1000; // (needed for clocks that have their own speed)

		// The chip that's being simulated, in a form that can be run quickly
		static SimProgram program;
		static bool needsNewProgram;

		static double elapsedSecondsOld;
		static double deltaTime;
		static SimAudio audioState;

		// Modifications to the sim are made from the main thread, but only applied on the sim thread to avoid conflicts
		static readonly ConcurrentQueue<SimModifyCommand> modificationQueue = new();
		static List<SimModifyCommand> currentGroup; // (main thread only)

		// ---- Simulation outline ----
		// 1) Whenever something about the circuit has changed, turn all of it into a list of simple operations, which are in the same order as the signals (see SimCompiler).
		// 2) In each step, pass on the inputs that are controlled by the player, and carry out all of the operations once (see SimProgram).
		// 3) Nothing else has to know about this: when the states of some pins are needed, they are looked up in the program (see UpdatePinStates).

		public static void RunSimulationStep(SimChip rootSimChip, DevPinInstance[] inputPins, SimAudio audioState)
		{
			Simulator.audioState = audioState;
			audioState.InitFrame();

			if (needsNewProgram || program == null || program.Root != rootSimChip || !program.Settings.Equals(Settings))
			{
				UpdatePinStates();
				if (Settings.SameEveryRun && rootSimChip.IsNew) simulationFrame = 0; // (clocks depend on this)
				program = SimCompiler.Compile(rootSimChip, Settings);
				needsNewProgram = false;
			}

			lastInputPins = inputPins;
			SimHistory.BeginStep(program, simulationFrame);
			simulationFrame++;

			// Get player-controlled input states and copy values to the sim
			foreach (DevPinInstance input in inputPins)
			{
				// (the sim may be temporarily out of sync since it's running on a separate thread, so just ignore any pins that don't exist)
				program.SetInput(input.ID, input.Pin.PlayerInputState);
				if (!input.IsTwoWay) input.Pin.State = input.Pin.PlayerInputState; // (two-way pins display the signal on the wire instead)
			}

			program.Step(simulationFrame, audioState);
			SimHistory.EndStep(program);
			UpdateAudioState();
			AfterStep();
		}

		// ---- Things that look at every step: the signal recorder, and conditions for stopping ----

		public static readonly StopConditionList StopConditions = new();
		public static volatile bool StopRequested;
		public static string StopReason { get; private set; }
		public static SimPinPath StopPath { get; private set; }
		public static int StopFrame { get; private set; }

		public static void ClearStop()
		{
			StopRequested = false;
			StopReason = null;
			StopPath = null;
		}

		// Pause, for a reason found while stepping (by something other than a stop condition)
		internal static void RequestStop(string reason, SimPinPath path)
		{
			if (StopRequested) return;
			StopReason = reason;
			StopPath = path;
			StopFrame = simulationFrame;
			StopRequested = true;
		}

		// Pins (as paths from the chip at the top) where outputs fight over a signal (see FaultFinder)
		public static Func<SimPinPath, bool> GetFightChecker()
		{
			SimProgram p = program;
			if (p == null) return _ => false;
			HashSet<int> nodes = new();
			p.AddFightingNodes(nodes);
			return path => nodes.Count > 0 && p.IsOnAnyNode(path.Resolve(p.Root), nodes);
		}

		static void AfterStep()
		{
			SimWatch.Record(program, simulationFrame);
			if (RaceWatch.Enabled || RaceWatch.WatchedCount > 0) RaceWatch.AfterStep(program, simulationFrame);
			StopCondition[] conditions = StopConditions.Snapshot;
			if (conditions.Length > 0) CheckStopConditions(conditions);
		}

		static void CheckStopConditions(StopCondition[] conditions)
		{
			foreach (StopCondition c in conditions)
			{
				if (!c.Enabled)
				{
					c.Before = null;
					continue;
				}

				if (c.ProgramID != program.ID)
				{
					c.Pin = c.Path.Resolve(program.Root);
					c.ProgramID = program.ID;
				}

				ulong now = program.GetStateSafe(c.Pin);
				ulong? before = c.Before;
				c.Before = now;
				if (before == null || c.Pin == null || StopRequested) continue;

				int bits = c.Pin.BitCount;
				uint mask = PinState.GetBitMask(bits);
				bool known = (PinState.GetTristateFlags(now) & mask) == 0;
				bool knownBefore = (PinState.GetTristateFlags(before.Value) & mask) == 0;
				uint value = PinState.GetBitStates(now) & mask, valueBefore = PinState.GetBitStates(before.Value) & mask;

				bool hit = c.Kind switch
				{
					StopKind.TurnsOn => known && (value & 1) == 1 && !(knownBefore && (valueBefore & 1) == 1),
					StopKind.TurnsOff => known && (value & 1) == 0 && knownBefore && (valueBefore & 1) == 1,
					StopKind.Changes => now != before.Value,
					_ => known && value == (uint)(c.Value & mask) && !(knownBefore && valueBefore == value)
				};

				if (!hit) continue;
				StopReason = c.Describe();
				StopPath = c.Path;
				StopFrame = simulationFrame;
				StopRequested = true;
			}
		}

		// REWIND: go back (or forward) to where the player asked, and pause there. Done by the simulation's thread (and by tests)
		static DevPinInstance[] lastInputPins;

		public static void ApplyPendingRewind()
		{
			if (!SimHistory.HasPending && !SimHistory.PauseRequested) return;
			Project project = Project.ActiveProject;
			if (SimHistory.PauseRequested)
			{
				SimHistory.PauseRequested = false;
				if (project != null) project.description.Prefs_SimPaused = true;
			}

			SimProgram current = program;
			if (current == null || needsNewProgram) return;
			int moved = SimHistory.ApplyPending(current, ref simulationFrame);
			if (moved == 0) return;

			// The player's inputs are put back as they were then too
			if (lastInputPins != null)
			{
				foreach (DevPinInstance input in lastInputPins)
				{
					if (!current.TryGetInputState(input.ID, out ulong state)) continue;
					input.Pin.PlayerInputState = state;
					if (!input.IsTwoWay) input.Pin.State = state;
				}
			}

			if (project != null) project.simPausedSingleStepCounter -= moved;
			RaceWatch.Rewound();
			foreach (StopCondition condition in StopConditions.Snapshot) condition.Before = null; // (so that nothing counts as a change from the step it came back from)
			current.UpdateAllPins();
		}

		// Make sure that all pins have their current state
		// Note: this should only be called from the sim thread (or while it's waiting)
		public static void UpdatePinStates()
		{
			if (!needsNewProgram) program?.UpdateAllPins();
		}

		// Make sure that everything which can be seen while looking at the given chip has its current state
		public static void UpdateVisiblePinStates(SimChip viewedChip)
		{
			if (!needsNewProgram) program?.UpdateVisiblePins(viewedChip);
		}

		// Make sure that a part deeper inside (and the parts directly in it) has its current pin states, for panels that show what's in there
		public static void UpdatePinStatesInside(SimChip chip)
		{
			if (!needsNewProgram && chip != null) program?.UpdatePinsInside(chip);
		}

		// Has to be called when anything that's stored in a chip has been changed by the player
		public static void NotifyDataChanged() => program?.Wake();

		public static uint CreateRandomSeed() => (uint)rng.Next();

		// Will the clock go high in the next step?
		public static bool IsLastStepOfClockTick()
		{
			SimDevice leadingClock = program?.GetLeadingClock();
			if (leadingClock != null) return leadingClock.GoesHighNext;

			long stepsPerClockTick = stepsPerClockTransition * 2L;
			return stepsPerClockTick <= 0 || (simulationFrame + 1L) % stepsPerClockTick == 0;
		}

		public static void UpdateInPausedState()
		{
			if (audioState != null)
			{
				audioState.InitFrame();
				UpdateAudioState();
			}
		}

		static void UpdateAudioState()
		{
			double elapsedSeconds = stopwatch.Elapsed.TotalSeconds;
			if (simulationFrame <= 1) deltaTime = 0;
			else deltaTime = elapsedSeconds - elapsedSecondsOld;
			elapsedSecondsOld = stopwatch.Elapsed.TotalSeconds;
			audioState.NotifyAllNotesRegistered(deltaTime);
		}

		public static void UpdateKeyboardInputFromMainThread()
		{
			SimKeyboardHelper.RefreshInputState();
		}

		public static SimChip BuildSimChip(ChipDescription chipDesc, ChipLibrary library)
		{
			return BuildSimChip(chipDesc, library, -1, null);
		}

		public static SimChip BuildSimChip(ChipDescription chipDesc, ChipLibrary library, int subChipID, uint[] internalState)
		{
			SimChip simChip = BuildSimChipRecursive(chipDesc, library, subChipID, internalState);
			return simChip;
		}

		// Use the given description for one of the parts, instead of the one from the library
		public static SimChip BuildSimChip(ChipDescription chipDesc, ChipLibrary library, OpenPart openPart)
		{
			return BuildSimChipRecursive(chipDesc, library, -1, null, openPart);
		}

		// A part that the player is looking at (and which may have unsaved changes), and optionally a part inside of that one
		public class OpenPart
		{
			public readonly int ID;
			public readonly ChipDescription Description;
			public readonly OpenPart Inner;

			public OpenPart(int id, ChipDescription description, OpenPart inner)
			{
				ID = id;
				Description = description;
				Inner = inner;
			}
		}

		// Recursively build full representation of chip from its description for simulation.
		static SimChip BuildSimChipRecursive(ChipDescription chipDesc, ChipLibrary library, int subChipID, uint[] internalState, OpenPart openPart = null)
		{
			// Recursively create subchips
			SimChip[] subchips = chipDesc.SubChips.Length == 0 ? Array.Empty<SimChip>() : new SimChip[chipDesc.SubChips.Length];

			for (int i = 0; i < chipDesc.SubChips.Length; i++)
			{
				SubChipDescription subchipDesc = chipDesc.SubChips[i];
				bool isOpenPart = openPart != null && openPart.ID == subchipDesc.ID;
				ChipDescription subchipFullDesc = isOpenPart ? openPart.Description : library.GetChipDescription(subchipDesc.Name);
				SimChip subChip = BuildSimChipRecursive(subchipFullDesc, library, subchipDesc.ID, subchipDesc.InternalData, isOpenPart ? openPart.Inner : null);
				subChip.FoldPins(PinFolding.GetValidFolds(subchipFullDesc, subchipDesc.FoldedPins));
				subchips[i] = subChip;
			}

			SimChip simChip = new(chipDesc, subChipID, internalState, subchips);


			// Create connections
			simChip.SetConnections(chipDesc.Wires);

			return simChip;
		}

		public static void AddPin(SimChip simChip, int pinID, bool isInputPin, bool isTwoWay, PinBitCount bitCount)
		{
			SimModifyCommand command = new()
			{
				type = SimModifyCommand.ModificationType.AddPin,
				modifyTarget = simChip,
				simPinToAdd = new SimPin(pinID, isInputPin, simChip, bitCount),
				pinIsInputPin = isInputPin,
				pinIsTwoWay = isTwoWay
			};
			Enqueue(command);
		}

		public static void RemovePin(SimChip simChip, int pinID)
		{
			SimModifyCommand command = new()
			{
				type = SimModifyCommand.ModificationType.RemovePin,
				modifyTarget = simChip,
				removePinID = pinID
			};
			Enqueue(command);
		}

		public static void AddSubChip(SimChip simChip, ChipDescription desc, ChipLibrary chipLibrary, int subChipID, uint[] subChipInternalData, int[][] foldedPins = null, bool keepState = false)
		{
			SimModifyCommand command = new()
			{
				type = SimModifyCommand.ModificationType.AddSubchip,
				modifyTarget = simChip,
				chipDesc = desc,
				lib = chipLibrary,
				subChipID = subChipID,
				subChipInternalData = subChipInternalData,
				foldedPins = foldedPins,
				keepState = keepState
			};
			Enqueue(command);
		}

		public static void AddConnection(SimChip simChip, PinAddress source, PinAddress target)
		{
			SimModifyCommand command = new()
			{
				type = SimModifyCommand.ModificationType.AddConnection,
				modifyTarget = simChip,
				sourcePinAddress = source,
				targetPinAddress = target
			};
			Enqueue(command);
		}

		public static void RemoveConnection(SimChip simChip, PinAddress source, PinAddress target)
		{
			SimModifyCommand command = new()
			{
				type = SimModifyCommand.ModificationType.RemoveConnection,
				modifyTarget = simChip,
				sourcePinAddress = source,
				targetPinAddress = target
			};
			Enqueue(command);
		}

		// Replace all connections (needed if there are any wires joining pins of the same type)
		public static void SetConnections(SimChip simChip, (PinAddress, PinAddress)[] connections)
		{
			SimModifyCommand command = new()
			{
				type = SimModifyCommand.ModificationType.SetConnections,
				modifyTarget = simChip,
				connections = connections
			};
			Enqueue(command);
		}

		public static void RemoveSubChip(SimChip simChip, int id)
		{
			SimModifyCommand command = new()
			{
				type = SimModifyCommand.ModificationType.RemoveSubChip,
				modifyTarget = simChip,
				removeSubChipID = id
			};
			Enqueue(command);
		}

		// All modifications until the group ends are applied at once, so the simulation never runs with only some of them
		// ---- Inputs held by the player while looking inside of a chip ----

		static readonly Dictionary<int, ulong> noHeldInputs = new();

		public static IReadOnlyDictionary<int, ulong> GetHeldInputs(SimChip chip) => chip?.HeldInputs ?? noHeldInputs;

		// Hold an input of the given chip at a value (or give it back to the outer chip with null)
		public static void SetHeldInput(SimChip chip, int pinID, ulong? state)
		{
			Dictionary<int, ulong> held = chip.HeldInputs == null ? new Dictionary<int, ulong>() : new Dictionary<int, ulong>(chip.HeldInputs);
			if (state.HasValue) held[pinID] = state.Value;
			else held.Remove(pinID);

			chip.HeldInputs = held.Count == 0 ? null : held;
			needsNewProgram = true;
		}

		// Give back all inputs of the given chip, and of everything inside of it
		public static void ReleaseHeldInputs(SimChip chip)
		{
			if (chip == null) return;
			if (chip.HeldInputs != null)
			{
				chip.HeldInputs = null;
				needsNewProgram = true;
			}

			foreach (SimChip subChip in chip.SubChips) ReleaseHeldInputs(subChip);
		}

		public static void BeginGroup() => currentGroup = new List<SimModifyCommand>();

		// Optionally, parts that have moved into a chip (or out of it) keep their state
		public static void EndGroup(PartLink[] links = null)
		{
			SimModifyCommand command = new() { type = SimModifyCommand.ModificationType.Group, group = currentGroup, links = links };
			currentGroup = null;
			if (command.group.Count > 0) modificationQueue.Enqueue(command);
		}

		static void Enqueue(SimModifyCommand command)
		{
			if (currentGroup != null) currentGroup.Add(command);
			else modificationQueue.Enqueue(command);
		}

		static void ApplyGroup(SimModifyCommand groupCommand)
		{
			Dictionary<int, SimChip> removedChips = new();
			List<SimChip> addedChips = new();

			foreach (SimModifyCommand cmd in groupCommand.group)
			{
				if (cmd.type == SimModifyCommand.ModificationType.RemoveSubChip)
				{
					(bool success, SimChip removedChip) = cmd.modifyTarget.TryGetSubChipFromID(cmd.removeSubChipID);
					if (success) removedChips[removedChip.ID] = removedChip;
				}

				ApplyModification(cmd);
				if (cmd.type != SimModifyCommand.ModificationType.AddSubchip) continue;

				SimChip addedChip = cmd.modifyTarget.SubChips[^1];
				addedChips.Add(addedChip);
				if (cmd.keepState && removedChips.TryGetValue(addedChip.ID, out SimChip previousVersion)) addedChip.CopyStateFrom(previousVersion);
			}

			if (groupCommand.links == null) return;

			Dictionary<int, SimChip> addedChipLookup = addedChips.ToDictionary(c => c.ID, c => c);
			HashSet<SimChip> newParents = new();

			foreach (PartLink link in groupCommand.links)
			{
				SimChip source, target;

				if (addedChipLookup.TryGetValue(link.ChipID, out SimChip parent))
				{
					removedChips.TryGetValue(link.PartID, out source);
					target = parent.TryGetSubChipFromID(link.InnerID).chip;
					newParents.Add(parent);
				}
				else
				{
					source = removedChips.TryGetValue(link.ChipID, out parent) ? parent.TryGetSubChipFromID(link.InnerID).chip : null;
					addedChipLookup.TryGetValue(link.PartID, out target);
				}

				if (source != null && target != null) target.CopyStateFrom(source);
			}

			foreach (SimChip parent in newParents) parent.UpdatePinsFromSubChips();
		}

		// Note: this should only be called from the sim thread
		public static void ApplyModifications()
		{
			if (modificationQueue.Count > 0)
			{
				// (the state of everything that stays the same has to be kept)
				UpdatePinStates();
				needsNewProgram = true;
			}

			while (modificationQueue.Count > 0)
			{
				if (modificationQueue.TryDequeue(out SimModifyCommand cmd)) ApplyModification(cmd);
			}
		}

		static void ApplyModification(SimModifyCommand cmd)
		{
			if (cmd.type == SimModifyCommand.ModificationType.Group)
			{
				ApplyGroup(cmd);
			}
			else if (cmd.type == SimModifyCommand.ModificationType.AddSubchip)
			{
				SimChip newSubChip = BuildSimChip(cmd.chipDesc, cmd.lib, cmd.subChipID, cmd.subChipInternalData);
				newSubChip.FoldPins(PinFolding.GetValidFolds(cmd.chipDesc, cmd.foldedPins));
				cmd.modifyTarget.AddSubChip(newSubChip);
			}
			else if (cmd.type == SimModifyCommand.ModificationType.RemoveSubChip)
			{
				cmd.modifyTarget.RemoveSubChip(cmd.removeSubChipID);
			}
			else if (cmd.type == SimModifyCommand.ModificationType.AddConnection)
			{
				cmd.modifyTarget.AddConnection(cmd.sourcePinAddress, cmd.targetPinAddress);
			}
			else if (cmd.type == SimModifyCommand.ModificationType.RemoveConnection)
			{
				cmd.modifyTarget.RemoveConnection(cmd.sourcePinAddress, cmd.targetPinAddress); //
			}
			else if (cmd.type == SimModifyCommand.ModificationType.SetConnections)
			{
				cmd.modifyTarget.SetConnectionsWithJoinedPins(cmd.connections);
			}
			else if (cmd.type == SimModifyCommand.ModificationType.AddPin)
			{
				cmd.modifyTarget.AddPin(cmd.simPinToAdd, cmd.pinIsInputPin, cmd.pinIsTwoWay);
			}
			else if (cmd.type == SimModifyCommand.ModificationType.RemovePin)
			{
				cmd.modifyTarget.RemovePin(cmd.removePinID);
			}
		}

		public static void Reset()
		{
			simulationFrame = 0;
			program = null;
			modificationQueue?.Clear();
			stopwatch.Restart();
			elapsedSecondsOld = 0;
		}

		struct SimModifyCommand
		{
			public enum ModificationType
			{
				AddSubchip,
				RemoveSubChip,
				AddConnection,
				RemoveConnection,
				SetConnections,
				AddPin,
				RemovePin,
				Group
			}

			public ModificationType type;
			public SimChip modifyTarget;
			public ChipDescription chipDesc;
			public ChipLibrary lib;
			public int subChipID;
			public uint[] subChipInternalData;
			public int[][] foldedPins;
			public bool keepState; // take over the state of the chip with the same ID that has been removed by the same group
			public PinAddress sourcePinAddress;
			public PinAddress targetPinAddress;
			public (PinAddress, PinAddress)[] connections;
			public SimPin simPinToAdd;
			public bool pinIsInputPin;
			public bool pinIsTwoWay;
			public int removePinID;
			public int removeSubChipID;
			public List<SimModifyCommand> group;
			public PartLink[] links;
		}
	}
}