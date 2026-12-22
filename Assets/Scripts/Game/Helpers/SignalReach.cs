using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;

namespace DLS.Game
{
	// Which outputs of a chip can be affected by each of its inputs (by following the wires inside of it, and the chips inside of those).
	// Built-in chips are taken to connect every input to every output. Two-way pins count as both inputs and outputs.
	public static class SignalReach
	{
		static readonly Dictionary<ChipDescription, Dictionary<int, int[]>> cache = new();

		// (call when chips may have changed)
		public static void ClearCache() => cache.Clear();

		public static int[] OutputsReachedFrom(ChipDescription chip, ChipLibrary lib, int inputPinID) => GetReach(chip, lib).TryGetValue(inputPinID, out int[] outputs) ? outputs : Array.Empty<int>();

		// For a placed chip of which some pins have been folded into wide ones (see PinFolding)
		public static int[] OutputsReachedFrom(ChipDescription chip, ChipLibrary lib, int inputPinID, int[][] folds)
		{
			if (folds == null || folds.Length == 0) return OutputsReachedFrom(chip, lib, inputPinID);

			int[] inputs = (inputPinID < 0 ? PinFolding.GetFold(folds, inputPinID) : null) ?? new[] { inputPinID };
			HashSet<int> outputs = new();
			foreach (int input in inputs)
			{
				foreach (int output in OutputsReachedFrom(chip, lib, input)) outputs.Add(VisiblePinID(folds, output));
			}

			outputs.Remove(inputPinID); // (a folded two-way pin doesn't reach itself)
			return outputs.ToArray();
		}

		// ID of the pin as it's seen from outside of a placed chip: either the pin itself, or the wide pin that it has been folded into
		static int VisiblePinID(int[][] folds, int pinID)
		{
			if (folds == null) return pinID;
			foreach (int[] fold in folds)
			{
				if (Array.IndexOf(fold, pinID) >= 0) return PinFolding.GetWidePinID(fold);
			}

			return pinID;
		}

		public static int[] InputsReaching(ChipDescription chip, ChipLibrary lib, int outputPinID)
		{
			List<int> inputs = new();
			foreach (KeyValuePair<int, int[]> pair in GetReach(chip, lib))
			{
				if (Array.IndexOf(pair.Value, outputPinID) >= 0) inputs.Add(pair.Key);
			}

			return inputs.ToArray();
		}

		static Dictionary<int, int[]> GetReach(ChipDescription chip, ChipLibrary lib)
		{
			if (cache.TryGetValue(chip, out Dictionary<int, int[]> reach)) return reach;

			reach = chip.ChipType == ChipType.Custom ? CalculateReach(chip, lib) : AllToAll(chip);
			cache[chip] = reach;
			return reach;
		}

		static Dictionary<int, int[]> AllToAll(ChipDescription chip)
		{
			PinDescription[] inputs = chip.InputPins ?? Array.Empty<PinDescription>();
			PinDescription[] outputs = chip.OutputPins ?? Array.Empty<PinDescription>();
			Dictionary<int, int[]> reach = new();

			foreach (PinDescription input in inputs)
			{
				reach[input.ID] = outputs.Select(p => p.ID).Concat(inputs.Where(p => p.IsTwoWay && p.ID != input.ID).Select(p => p.ID)).ToArray();
			}

			return reach;
		}

		static long Key(int ownerID, int pinID) => ((long)ownerID << 32) | (uint)pinID;
		static long Key(PinAddress address) => Key(address.PinOwnerID, address.PinID);

		static Dictionary<int, int[]> CalculateReach(ChipDescription chip, ChipLibrary lib)
		{
			PinDescription[] inputs = chip.InputPins ?? Array.Empty<PinDescription>();
			PinDescription[] outputs = chip.OutputPins ?? Array.Empty<PinDescription>();

			// Which pins can be both sources and targets
			HashSet<long> twoWayPins = new(inputs.Where(p => p.IsTwoWay).Select(p => Key(p.ID, 0)));
			HashSet<long> busPins = new();
			HashSet<long> sourcePins = new(inputs.Select(p => Key(p.ID, 0)));
			Dictionary<long, List<long>> next = new();

			foreach (SubChipDescription subChip in chip.SubChips ?? Array.Empty<SubChipDescription>())
			{
				if (!lib.TryGetChipDescription(subChip.Name, out ChipDescription subDesc)) continue;
				bool isBus = ChipTypeHelper.IsBusType(subDesc.ChipType);
				int[][] folds = subChip.FoldedPins;

				foreach (int inputID in (subDesc.InputPins ?? Array.Empty<PinDescription>()).Select(p => VisiblePinID(folds, p.ID)).Distinct())
				{
					foreach (int output in OutputsReachedFrom(subDesc, lib, inputID, folds)) Link(Key(subChip.ID, inputID), Key(subChip.ID, output), isBus);
				}

				foreach (PinDescription pin in subDesc.InputPins ?? Array.Empty<PinDescription>())
				{
					if (pin.IsTwoWay) twoWayPins.Add(Key(subChip.ID, VisiblePinID(folds, pin.ID)));
					if (isBus) busPins.Add(Key(subChip.ID, pin.ID));
				}

				foreach (PinDescription pin in subDesc.OutputPins ?? Array.Empty<PinDescription>())
				{
					sourcePins.Add(Key(subChip.ID, VisiblePinID(folds, pin.ID)));
					if (isBus) busPins.Add(Key(subChip.ID, pin.ID));
				}
			}

			foreach (WireDescription wire in chip.Wires ?? Array.Empty<WireDescription>())
			{
				long source = Key(wire.SourcePinAddress), target = Key(wire.TargetPinAddress);
				// Wires that join pins (two-way pins, buses, input to input, output to output) carry the signal both ways
				bool joins = twoWayPins.Contains(source) || twoWayPins.Contains(target) || busPins.Contains(source) || busPins.Contains(target) || sourcePins.Contains(source) == sourcePins.Contains(target);
				Link(source, target, joins);
			}

			HashSet<long> outputKeys = new(outputs.Select(p => Key(p.ID, 0)).Concat(inputs.Where(p => p.IsTwoWay).Select(p => Key(p.ID, 0))));
			Dictionary<int, int[]> reach = new();

			foreach (PinDescription input in inputs)
			{
				long start = Key(input.ID, 0);
				HashSet<long> visited = new() { start };
				Queue<long> queue = new();
				queue.Enqueue(start);

				while (queue.Count > 0)
				{
					if (!next.TryGetValue(queue.Dequeue(), out List<long> following)) continue;
					foreach (long n in following)
					{
						if (visited.Add(n)) queue.Enqueue(n);
					}
				}

				reach[input.ID] = visited.Where(k => k != start && outputKeys.Contains(k)).Select(k => (int)(k >> 32)).ToArray();
			}

			return reach;

			void Link(long a, long b, bool bothWays)
			{
				Add(a, b);
				if (bothWays) Add(b, a);
			}

			void Add(long a, long b)
			{
				if (!next.TryGetValue(a, out List<long> list)) next[a] = list = new List<long>();
				list.Add(b);
			}
		}
	}
}
