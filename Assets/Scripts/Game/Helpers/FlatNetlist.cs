using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;

namespace DLS.Game
{
	// A chip broken down into the parts that real parts can stand in for (see RealParts), with the signal of every pin bit given as a net number.
	// Splits, merges, buses and buffers that don't invert only pass signals on, so they become part of the nets rather than parts.
	public class FlatNetlist
	{
		public class Part
		{
			public string Path; // names of the chips it's inside, then its own label or name
			public ChipDescription Chip;
			public RealParts.Leaf Leaf;
			public uint[] InternalData; // (ROM contents, clock speed...)
			public int[][] Inputs; // net of each bit (bit 0 first) of each input pin, in the order of the chip's inputs
			public int[][] Outputs;
		}

		public readonly List<Part> Parts = new();
		public int[][] TopInputs; // nets of the top chip's own pins
		public int[][] TopOutputs;
		public int NetCount;

		// ---- Building ----

		readonly List<int> parent = new(); // (to join nets)
		readonly List<(Part part, bool isInput, int pin)> pending = new();
		readonly ChipLibrary library;

		FlatNetlist(ChipLibrary library) => this.library = library;

		public static FlatNetlist Build(ChipDescription top, ChipLibrary library)
		{
			FlatNetlist net = new(library);
			Dictionary<int, int[]> pinNets = net.Expand(top, top.Name, 0);
			net.TopInputs = top.InputPins.Select(p => pinNets[p.ID]).ToArray();
			net.TopOutputs = top.OutputPins.Select(p => pinNets[p.ID]).ToArray();
			net.Renumber();
			return net;
		}

		int NewNet()
		{
			parent.Add(parent.Count);
			return parent.Count - 1;
		}

		int[] NewNets(int bits) => Enumerable.Range(0, bits).Select(_ => NewNet()).ToArray();

		int Find(int n)
		{
			while (parent[n] != n) n = parent[n] = parent[parent[n]];
			return n;
		}

		void Join(int a, int b)
		{
			a = Find(a);
			b = Find(b);
			if (a != b) parent[Math.Max(a, b)] = Math.Min(a, b);
		}

		void Join(int[] a, int[] b)
		{
			for (int i = 0; i < Math.Min(a.Length, b.Length); i++) Join(a[i], b[i]);
		}

		// Adds everything inside the chip; returns the nets of its own pins (by pin ID)
		Dictionary<int, int[]> Expand(ChipDescription chip, string path, int depth)
		{
			if (depth > 64) throw new Exception("Chips inside each other too deeply");

			// The chip's own pins
			Dictionary<(int owner, int pin), int[]> nets = new();
			Dictionary<int, int[]> own = new();
			foreach (PinDescription pin in chip.InputPins.Concat(chip.OutputPins))
			{
				int[] bits = NewNets((int)pin.BitCount);
				own[pin.ID] = bits;
				nets[(pin.ID, 0)] = bits;
			}

			// The parts
			Dictionary<int, SubChipDescription> partsByID = chip.SubChips.ToDictionary(s => s.ID);
			foreach (SubChipDescription sub in chip.SubChips)
			{
				ChipDescription full = library.GetChipDescription(sub.Name);
				int[][] folds = PinFolding.GetValidFolds(full, sub.FoldedPins);
				ChipDescription seen = PinFolding.CreateFoldedVersion(full, folds); // (the pins as the wires see them)
				string subPath = path + " > " + (string.IsNullOrEmpty(sub.Label) ? sub.Name : sub.Label);

				// Nets of the part's own (unfolded) pins
				Dictionary<int, int[]> inner;
				RealParts.Leaf leaf = RealParts.Recognise(full, library);
				if (leaf == null) inner = Expand(full, subPath, depth + 1);
				else
				{
					inner = full.InputPins.Concat(full.OutputPins).ToDictionary(p => p.ID, p => NewNets((int)p.BitCount));
					if (leaf.Kind == LeafKind.Gate && leaf.Gate == ChipShape.Buffer) Join(inner[full.InputPins[0].ID], inner[full.OutputPins[0].ID]); // (a buffer that doesn't invert is just a wire)
					else if (!PassesThrough(full.ChipType))
					{
						Parts.Add(new Part
						{
							Path = subPath, Chip = full, Leaf = leaf, InternalData = sub.InternalData,
							Inputs = full.InputPins.Select(p => inner[p.ID]).ToArray(),
							Outputs = full.OutputPins.Select(p => inner[p.ID]).ToArray()
						});
					}
				}

				// The pins that the wires see (a folded pin is the bits of the pins in it, the last pin having the lowest bits)
				foreach (PinDescription pin in seen.InputPins.Concat(seen.OutputPins))
				{
					int[] fold = folds?.FirstOrDefault(f => PinFolding.GetWidePinID(f) == pin.ID && f.Length > 1);
					nets[(sub.ID, pin.ID)] = fold == null ? inner[pin.ID] : fold.Reverse().SelectMany(id => inner[id]).ToArray();
				}

				// Parts that only pass on signals
				switch (full.ChipType)
				{
					case ChipType.Split:
					{
						int[] all = inner[full.InputPins[0].ID];
						int bit = 0;
						foreach (PinDescription outPin in full.OutputPins.Reverse())
						{
							Join(inner[outPin.ID], all.Skip(bit).Take((int)outPin.BitCount).ToArray());
							bit += (int)outPin.BitCount;
						}

						break;
					}
					case ChipType.Merge:
					{
						int[] all = inner[full.OutputPins[0].ID];
						int bit = 0;
						foreach (PinDescription inPin in full.InputPins.Reverse())
						{
							Join(inner[inPin.ID], all.Skip(bit).Take((int)inPin.BitCount).ToArray());
							bit += (int)inPin.BitCount;
						}

						break;
					}
					case ChipType.Bus: // (the bus line is a wire from its output to the other end, which only shows the signal)
					{
						Join(inner[full.InputPins[0].ID], inner[full.OutputPins[0].ID]);
						break;
					}
				}
			}

			// The wires
			foreach (WireDescription wire in chip.Wires)
			{
				if (!nets.TryGetValue(Key(wire.SourcePinAddress), out int[] source) || !nets.TryGetValue(Key(wire.TargetPinAddress), out int[] target)) continue;
				if (source.Length == target.Length) Join(source, target); // (as in the simulation, a wire between pins of different sizes carries nothing)
			}

			return own;

			(int, int) Key(PinAddress a) => partsByID.ContainsKey(a.PinOwnerID) ? (a.PinOwnerID, a.PinID) : (a.PinOwnerID, 0);
		}

		static bool PassesThrough(ChipType type) => type is ChipType.Split or ChipType.Merge or ChipType.Bus or ChipType.BusTerminus;

		// Nets numbered from 0 with no gaps
		void Renumber()
		{
			Dictionary<int, int> numbers = new();
			int Number(int n)
			{
				n = Find(n);
				if (!numbers.TryGetValue(n, out int number)) numbers[n] = number = numbers.Count;
				return number;
			}

			int[] Renumbered(int[] bits) => bits.Select(Number).ToArray();
			TopInputs = TopInputs.Select(Renumbered).ToArray();
			TopOutputs = TopOutputs.Select(Renumbered).ToArray();
			foreach (Part part in Parts)
			{
				part.Inputs = part.Inputs.Select(Renumbered).ToArray();
				part.Outputs = part.Outputs.Select(Renumbered).ToArray();
			}

			NetCount = numbers.Count;
		}
	}
}
