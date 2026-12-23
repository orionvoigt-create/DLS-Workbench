using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using DLS.Description;
using DLS.Graphics;
using DLS.SaveSystem;
using DLS.Simulation;
using UnityEngine;

namespace DLS.Game
{
	// CHIP FROM TABLE: a chip made from the project's own gates that gives what a table says.
	// Each output is the fewest products of the inputs (rows marked X are free), products used by several outputs are made once,
	// and the gates are the project's own NOT, AND and OR chips (found by what they do), or NAND gates if it has none of a kind.
	public static class TableChip
	{
		public const string FolderName = "FROM TABLES";
		public const int MaxInputs = 6, MaxOutputs = 8;

		public class Spec
		{
			public string Name;
			public string[] Inputs, Outputs;
			public char[,] Cells; // [row, output]: '0', '1' or 'X' (don't care). The first input has the highest bit of the row number.
		}

		public class Result
		{
			public bool Ok;
			public string Message;
			public string ChipName;
		}

		// A product of inputs: the bits in Mask are the inputs that are part of it, Value says whether each of those is on (input 0 is the highest bit of a row number)
		public struct Product
		{
			public int Mask, Value;
		}

		public static List<Product> Minimise(int inputs, IList<int> ones, IList<int> dontCares)
		{
			return Explainer.MinimiseRows(inputs, ones, dontCares.ToHashSet()).Select(t => new Product { Mask = t.Mask, Value = t.Value }).ToList();
		}

		// ---- Building ----

		public static Result Build(Project project, Spec spec)
		{
			ChipLibrary library = project.chipLibrary;
			string name = (spec.Name ?? string.Empty).Trim();
			if (name.Length == 0) return Fail("Give the chip a name");
			if (!SaveUtils.ValidFileName(name) || SaveUtils.NameContainsForbiddenChar(name)) return Fail("A chip name can't have that letter in it");
			if (library.HasChip(name)) return Fail($"There's already a chip called {name}");
			int inputs = spec.Inputs.Length, outputs = spec.Outputs.Length;
			if (inputs is < 1 or > MaxInputs || outputs is < 1 or > MaxOutputs) return Fail($"A table can have 1 to {MaxInputs} inputs and 1 to {MaxOutputs} outputs");

			Circuit circuit = new(library, inputs);
			string[] equations = new string[outputs];
			for (int o = 0; o < outputs; o++)
			{
				List<int> ones = new(), free = new();
				for (int row = 0; row < 1 << inputs; row++)
				{
					char c = char.ToUpperInvariant(spec.Cells[row, o]);
					if (c == '1') ones.Add(row);
					else if (c == 'X') free.Add(row);
				}

				List<Product> products = Minimise(inputs, ones, free);
				circuit.OutputSignals.Add(circuit.SignalFor(products));
				equations[o] = spec.Outputs[o] + " = " + EquationText(products, spec.Inputs);
			}

			ChipDescription chip = circuit.CreateChip(name, spec);
			chip.Notes = string.Join("\n", equations);
			chip.SelfTest = Answers(chip, spec);

			// (a chip that doesn't do what the table says is never saved, whatever went wrong)
			string mismatch = Compare(chip, library, spec);
			if (mismatch != null) return Fail("The chip couldn't be made: " + mismatch);

			Saver.SaveChip(chip, project.description.ProjectName);
			library.NotifyChipSaved(chip);
			project.description.ChipCollections ??= new List<ChipCollection>();
			ChipCollection folder = project.description.ChipCollections.FirstOrDefault(c => c.Parent == null && c.Name == FolderName);
			if (folder == null) project.description.ChipCollections.Add(folder = new ChipCollection(FolderName));
			folder.Chips.Add(chip.Name);
			project.UpdateAndSaveProjectDescription();
			SelfTest.RetestAll(library);
			project.LoadDevChipOrCreateNewIfDoesntExist(chip.Name, true);

			return new Result { Ok = true, ChipName = chip.Name, Message = $"Made {chip.Name}" + circuit.PartsText() };

			static Result Fail(string message) => new() { Ok = false, Message = message };
		}

		static string EquationText(List<Product> products, string[] inputs)
		{
			if (products.Count == 0) return "0";
			if (products.Count == 1 && products[0].Mask == 0) return "1";

			return string.Join(" + ", products.Select(p =>
			{
				List<string> literals = new();
				for (int i = 0; i < inputs.Length; i++)
				{
					int bit = 1 << (inputs.Length - 1 - i);
					if ((p.Mask & bit) != 0) literals.Add((p.Value & bit) != 0 ? inputs[i] : Explainer.AddBar(inputs[i]));
				}

				return string.Join("·", literals);
			}));
		}

		// The rows of the table that have no X, as SAVE ANSWERS writes them
		static SelfTestDescription Answers(ChipDescription chip, Spec spec)
		{
			List<string> lines = new();
			int inputs = spec.Inputs.Length;
			for (int row = 0; row < 1 << inputs; row++)
			{
				char[] outs = Enumerable.Range(0, spec.Outputs.Length).Select(o => char.ToUpperInvariant(spec.Cells[row, o])).ToArray();
				if (outs.Contains('X')) continue;
				string ins = string.Join(",", Enumerable.Range(0, inputs).Select(i => (row >> (inputs - 1 - i)) & 1));
				lines.Add(ins + "|" + string.Join(",", outs));
			}

			return new SelfTestDescription
			{
				Kind = "table",
				InputIDs = chip.InputPins.Select(p => p.ID).ToArray(),
				OutputIDs = chip.OutputPins.Select(p => p.ID).ToArray(),
				Inputs = chip.InputPins.Select(p => p.Name).ToArray(),
				Outputs = chip.OutputPins.Select(p => p.Name).ToArray(),
				Data = string.Join("\n", lines)
			};
		}

		// What's different from the table (null if nothing)
		static string Compare(ChipDescription chip, ChipLibrary library, Spec spec)
		{
			TruthTable.Result table = TruthTable.Compute(chip, library);
			if (table.TooBig != null) return table.TooBig;

			for (int row = 0; row < 1 << spec.Inputs.Length; row++)
			{
				for (int o = 0; o < spec.Outputs.Length; o++)
				{
					char want = char.ToUpperInvariant(spec.Cells[row, o]);
					if (want == 'X') continue;
					ulong state = table.Rows[row][o];
					char got = PinState.GetTristateFlags(state) != 0 ? '?' : (state & 1) == 1 ? '1' : '0';
					if (got != want) return $"{spec.Outputs[o]} is {got} instead of {want} in row {row}";
				}
			}

			return null;
		}

		// ---- The gates of the project ----

		class Gates
		{
			public ChipDescription Not;
			public readonly SortedDictionary<int, ChipDescription> And = new(), Or = new();
		}

		static readonly ConditionalWeakTable<ChipDescription, object> shapes = new();

		static Gates FindGates(ChipLibrary library)
		{
			Gates gates = new();
			IEnumerable<ChipDescription> candidates = library.allChips
				.Where(c => !library.IsBuiltinChip(c.Name) && c.OutputPins.Length == 1 && c.InputPins.Length is >= 1 and <= TruthTable.MaxInputBits)
				.Where(c => c.InputPins.All(p => p.BitCount == PinBitCount.Bit1 && !p.IsTwoWay) && c.OutputPins[0].BitCount == PinBitCount.Bit1)
				.OrderBy(c => c.SubChips?.Length ?? 0).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase); // (the simplest one of each kind)

			foreach (ChipDescription chip in candidates)
			{
				ChipShape shape = (ChipShape)shapes.GetValue(chip, c => GateRecognizer.Recognize(c, library));
				int n = chip.InputPins.Length;
				if (shape == ChipShape.Not && n == 1) gates.Not ??= chip;
				else if (shape == ChipShape.And && n >= 2) gates.And.TryAdd(n, chip);
				else if (shape == ChipShape.Or && n >= 2) gates.Or.TryAdd(n, chip);
			}

			return gates;
		}

		// ---- The circuit ----

		// Parts and what's connected to their inputs. A signal is an input of the chip (0, 1...) or the output of a part (number of inputs + the part's index).
		class Circuit
		{
			class Part
			{
				public ChipDescription Chip;
				public int[] Inputs;
				public int Level; // (column)
			}

			readonly ChipLibrary library;
			readonly int inputCount;
			readonly Gates gates;
			readonly ChipDescription nand;
			readonly List<Part> parts = new();
			readonly Dictionary<int, int> inverted = new();
			readonly Dictionary<(int, int), int> productSignals = new();
			int always0 = -1, always1 = -1;
			public readonly List<int> OutputSignals = new();

			public Circuit(ChipLibrary library, int inputCount)
			{
				this.library = library;
				this.inputCount = inputCount;
				gates = FindGates(library);
				nand = library.GetChipDescription(ChipTypeHelper.GetName(ChipType.Nand));
			}

			int Add(ChipDescription chip, params int[] inputs)
			{
				parts.Add(new Part { Chip = chip, Inputs = inputs, Level = 1 + (inputs.Length == 0 ? 0 : inputs.Max(LevelOf)) });
				return inputCount + parts.Count - 1;
			}

			int LevelOf(int signal) => signal < inputCount ? 0 : parts[signal - inputCount].Level;

			// The signal of an output with the given products
			public int SignalFor(List<Product> products)
			{
				if (products.Count == 0) return always0 >= 0 ? always0 : always0 = Add(library.GetChipDescription(ChipTypeHelper.GetName(ChipType.Constant_0)));
				if (products.Count == 1 && products[0].Mask == 0) return always1 >= 0 ? always1 : always1 = Add(library.GetChipDescription(ChipTypeHelper.GetName(ChipType.Constant_1)));
				return Or(products.Select(ProductSignal).ToList());
			}

			int ProductSignal(Product p)
			{
				if (productSignals.TryGetValue((p.Mask, p.Value), out int signal)) return signal;

				List<int> literals = new();
				for (int i = 0; i < inputCount; i++)
				{
					int bit = 1 << (inputCount - 1 - i);
					if ((p.Mask & bit) != 0) literals.Add((p.Value & bit) != 0 ? i : Not(i));
				}

				return productSignals[(p.Mask, p.Value)] = And(literals);
			}

			int Not(int signal)
			{
				if (inverted.TryGetValue(signal, out int result)) return result;
				return inverted[signal] = gates.Not != null ? Add(gates.Not, signal) : Add(nand, signal, signal);
			}

			int And(List<int> signals) => Combine(signals, gates.And, (a, b) => Not(Add(nand, a, b)));
			int Or(List<int> signals) => Combine(signals, gates.Or, (a, b) => Add(nand, Not(a), Not(b)));

			// One signal from several: with the narrowest gate that's wide enough, or a chain of the widest ones; with NAND gates if there are none
			int Combine(List<int> signals, SortedDictionary<int, ChipDescription> widths, Func<int, int, int> twoFromNand)
			{
				signals = signals.Distinct().ToList();
				if (widths.Count == 0)
				{
					while (signals.Count > 1)
					{
						List<int> next = new();
						for (int i = 0; i < signals.Count; i += 2) next.Add(i + 1 < signals.Count ? twoFromNand(signals[i], signals[i + 1]) : signals[i]);
						signals = next;
					}

					return signals[0];
				}

				int widest = widths.Keys.Max();
				while (signals.Count > widest)
				{
					List<int> next = new();
					for (int i = 0; i < signals.Count; i += widest) next.Add(Gate(signals.Skip(i).Take(widest).ToList()));
					signals = next;
				}

				return Gate(signals);

				int Gate(List<int> group)
				{
					if (group.Count == 1) return group[0];
					ChipDescription chip = widths.First(w => w.Key >= group.Count).Value;
					// (inputs that are left over get one of the signals again, which changes nothing)
					return Add(chip, Enumerable.Range(0, chip.InputPins.Length).Select(i => group[Math.Min(i, group.Count - 1)]).ToArray());
				}
			}

			public string PartsText()
			{
				if (parts.Count == 0) return string.Empty;
				List<string> counts = parts.GroupBy(p => p.Chip.Name).OrderByDescending(g => g.Count()).Select(g => $"{g.Count()} {g.Key}").ToList();
				return " with " + (counts.Count == 1 ? counts[0] : string.Join(", ", counts.Take(counts.Count - 1)) + " and " + counts[^1]);
			}

			// ---- Layout ----

			public ChipDescription CreateChip(string name, Spec spec)
			{
				const float partGap = 0.5f, pinGap = 0.5f;
				DevChipInstance chip = new();

				// Inputs on the left
				DevPinInstance[] inputPins = spec.Inputs.Select(n => AddPin(n, true)).ToArray();
				PlaceColumn(inputPins.Select(p => (IMoveable)p).ToArray(), 0, pinGap, p => ((DevPinInstance)p).PinPosition);

				// Then the parts, a column for each level, in the order of what they're connected to (so that few wires cross)
				SubChipInstance[] subChips = new SubChipInstance[parts.Count];
				Dictionary<int, float> signalY = new();
				for (int i = 0; i < inputCount; i++) signalY[i] = inputPins[i].PinPosition.y;

				float x = 0;
				int levels = parts.Count == 0 ? 0 : parts.Max(p => p.Level);
				for (int level = 1; level <= levels; level++)
				{
					int[] inColumn = Enumerable.Range(0, parts.Count).Where(i => parts[i].Level == level)
						.OrderByDescending(i => parts[i].Inputs.Length == 0 ? float.MaxValue : parts[i].Inputs.Average(s => signalY[s])).ThenBy(i => i).ToArray();
					if (inColumn.Length == 0) continue;

					foreach (int i in inColumn)
					{
						subChips[i] = new SubChipInstance(parts[i].Chip, DescriptionCreator.CreateSubChipDescriptionForPlacement(parts[i].Chip, IDGenerator.GenerateNewElementID(chip), Vector2.zero));
						chip.AddNewSubChip(subChips[i], true);
					}

					// (room for the wires that pass between the columns)
					int wiresIn = inColumn.SelectMany(i => parts[i].Inputs).Distinct().Count();
					float width = inColumn.Max(i => subChips[i].Size.x);
					x += 2 + wiresIn * 0.25f + width / 2;
					PlaceColumn(inColumn.Select(i => (IMoveable)subChips[i]).ToArray(), x, partGap, e => e.Position);
					x += width / 2;
					foreach (int i in inColumn) signalY[inputCount + i] = subChips[i].OutputPins[0].GetWorldPos().y;
				}

				// Outputs on the right
				DevPinInstance[] outputPins = spec.Outputs.Select(n => AddPin(n, false)).ToArray();
				x += 2 + OutputSignals.Distinct().Count() * 0.25f;
				PlaceColumn(outputPins.Select(p => (IMoveable)p).ToArray(), x, pinGap, p => ((DevPinInstance)p).PinPosition);

				// Wires
				for (int i = 0; i < parts.Count; i++)
				{
					for (int k = 0; k < parts[i].Inputs.Length; k++) Connect(parts[i].Inputs[k], subChips[i].InputPins[k]);
				}

				for (int o = 0; o < outputPins.Length; o++) Connect(OutputSignals[o], outputPins[o].Pin);
				new WireRouter(chip).Tidy(chip.Wires.ToList());

				ChipDescription desc = DescriptionCreator.CreateChipDescription(chip);
				desc.Name = name;
				desc.Size = PinLayoutHelper.CalculateMinChipSize(desc);
				return desc;

				DevPinInstance AddPin(string pinName, bool isInput)
				{
					PinDescription pinDesc = new(pinName, IDGenerator.GenerateNewElementID(chip), Vector2.zero, PinBitCount.Bit1, PinColour.Red, PinValueDisplayMode.Off);
					DevPinInstance pin = new(pinDesc, isInput);
					chip.AddNewDevPin(pin, true);
					return pin;
				}

				void Connect(int signal, PinInstance target)
				{
					PinInstance source = signal < inputCount ? inputPins[signal].Pin : subChips[signal - inputCount].OutputPins[0];
					WireInstance wire = new(new WireInstance.ConnectionInfo { pin = source }, new WireInstance.ConnectionInfo { pin = target }, new[] { source.GetWorldPos(), target.GetWorldPos() }, chip.Wires.Count);
					chip.AddWire(wire, true);
				}
			}

			// Top to bottom, centred on the middle, on the grid (anchor is the point of each element that goes to x)
			static void PlaceColumn(IMoveable[] elements, float x, float gap, Func<IMoveable, Vector2> anchor)
			{
				float[] heights = elements.Select(e => e.BoundingBox.Height).ToArray();
				float total = heights.Sum() + gap * Mathf.Max(0, elements.Length - 1);
				float top = total / 2;
				for (int i = 0; i < elements.Length; i++)
				{
					float centreY = top - heights[i] / 2;
					Vector2 offset = anchor(elements[i]) - elements[i].Position;
					elements[i].Position = GridHelper.SnapToGrid(new Vector2(x, centreY) - offset);
					top -= heights[i] + gap;
				}
			}
		}
	}
}
