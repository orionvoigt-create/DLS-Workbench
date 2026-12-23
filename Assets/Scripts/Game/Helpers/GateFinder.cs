using System.Linq;
using DLS.Description;

namespace DLS.Game
{
	// Finds the project's own chips for the seven simple logic gates (for the gates bar)
	public static class GateFinder
	{
		public static readonly string[] GateNames = { "NAND", "AND", "OR", "XOR", "NOR", "XNOR", "NOT" };
		static readonly ChipShape[] shapes = { ChipShape.Nand, ChipShape.And, ChipShape.Or, ChipShape.Xor, ChipShape.Nor, ChipShape.Xnor, ChipShape.Not };

		static ChipLibrary cachedLibrary;
		static int cachedVersion = -1;
		static string[] cached;

		// The names of the chips, in the order of GateNames (null for a gate the project doesn't have).
		// A chip with the gate's name that works like it wins; otherwise the shortest name of the chips that work like it.
		// Only two inputs (one for NOT): a 3-input AND isn't one of them.
		public static string[] Find(Project project)
		{
			ChipLibrary library = project.chipLibrary;
			if (library == cachedLibrary && library.Version == cachedVersion) return cached;

			string[] found = new string[GateNames.Length];
			for (int i = 0; i < GateNames.Length; i++)
			{
				if (library.TryGetChipDescription(GateNames[i], out ChipDescription named) && WorksLike(named, i, library)) found[i] = named.Name;
			}

			foreach (ChipDescription chip in library.allChips.OrderBy(c => c.Name.Length).ThenBy(c => c.Name, System.StringComparer.OrdinalIgnoreCase))
			{
				if (found.All(f => f != null)) break;
				int inputs = chip.InputPins?.Length ?? 0;
				if (inputs is not (1 or 2) || chip.OutputPins?.Length != 1) continue;

				int i = System.Array.IndexOf(shapes, ShapeOf(chip, library));
				if (i >= 0 && found[i] == null && inputs == (shapes[i] == ChipShape.Not ? 1 : 2)) found[i] = chip.Name;
			}

			cachedLibrary = library;
			cachedVersion = library.Version;
			cached = found;
			return found;
		}

		static bool WorksLike(ChipDescription chip, int gate, ChipLibrary library)
		{
			int inputs = chip.InputPins?.Length ?? 0;
			return inputs == (shapes[gate] == ChipShape.Not ? 1 : 2) && ShapeOf(chip, library) == shapes[gate];
		}

		static ChipShape ShapeOf(ChipDescription chip, ChipLibrary library) => chip.ChipType switch
		{
			ChipType.Nand => ChipShape.Nand,
			ChipType.Custom => GateRecognizer.Recognize(chip, library),
			_ => ChipShape.Box
		};
	}
}
