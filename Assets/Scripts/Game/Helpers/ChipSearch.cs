using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Graphics;
using Seb.Types;
using Seb.Vis.Text.Rendering;
using UnityEngine;

namespace DLS.Game
{
	// Finds things by name inside of the chip that's currently open: parts, labels, pins, wires, and notes
	public static class ChipSearch
	{
		public class Result
		{
			public string Name;
			public string Kind;
			public Bounds2D Bounds;
			public IMoveable Element; // (null for wires and for the pins of parts)
			public int Priority; // order of results that match equally well
		}

		public static List<Result> Find(DevChipInstance chip, string searchString)
		{
			string query = Simplify(searchString);
			List<Result> all = GetEverything(chip);

			// With nothing to search for, give an overview (but there would be far too many pins)
			if (query.Length == 0) return all.Where(r => r.Element != null).OrderBy(r => r.Priority).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();

			return all
				.Select(r => (result: r, score: GetScore(Simplify(r.Name), query)))
				.Where(r => r.score != NoMatch)
				.OrderBy(r => r.score).ThenBy(r => r.result.Priority).ThenBy(r => r.result.Name.Length).ThenBy(r => r.result.Name, StringComparer.OrdinalIgnoreCase)
				.Select(r => r.result)
				.ToList();
		}

		const int NoMatch = int.MaxValue;

		static int GetScore(string name, string query)
		{
			int index = name.IndexOf(query, StringComparison.Ordinal);
			if (index == -1) return NoMatch;
			if (name.Length == query.Length) return 0;
			return index == 0 ? 1 : 2;
		}

		// Ignore things which are easily misremembered: upper/lower case, spaces, dashes, and whether there's a bar over it or it's written in small letters
		static string Simplify(string text) => StyledChar.RemoveStyles(text ?? string.Empty).Replace(" ", "").Replace("-", "").Replace("\n", "").ToUpperInvariant();

		static List<Result> GetEverything(DevChipInstance chip)
		{
			List<Result> results = new();

			foreach (IMoveable element in chip.Elements)
			{
				switch (element)
				{
					case NoteInstance note when !string.IsNullOrWhiteSpace(note.Text):
						Add(note.Text.Replace('\n', ' '), note.IsArea ? "AREA" : "NOTE", note.BoundingBox, note, note.IsArea ? 0 : 1);
						break;
					case DevPinInstance devPin:
						string kind = devPin.IsTwoWay ? "IN/OUT" : devPin.IsInputPin ? "INPUT" : "OUTPUT";
						Add(string.IsNullOrWhiteSpace(devPin.Pin.Name) ? "PIN" : devPin.Pin.Name, kind, devPin.BoundingBox, devPin, 2);
						break;
					case SubChipInstance subChip:
						AddSubChip(subChip);
						break;
				}
			}

			foreach (WireInstance wire in chip.Wires)
			{
				if (!string.IsNullOrWhiteSpace(wire.Name)) Add(wire.Name, "WIRE", GetMiddleOfWire(wire), null, 5);
			}

			return results;

			void AddSubChip(SubChipInstance subChip)
			{
				string chipName = subChip.Description.Name;
				bool hasLabel = !string.IsNullOrWhiteSpace(subChip.Label);

				if (hasLabel) Add(subChip.Label, chipName, subChip.BoundingBox, subChip, 3);
				Add(chipName, hasLabel ? subChip.Label : "PART", subChip.BoundingBox, subChip, 4);

				foreach (PinInstance pin in subChip.AllPins)
				{
					if (string.IsNullOrWhiteSpace(pin.Name) || subChip.IsBus) continue;
					Add(pin.Name, "PIN OF " + (hasLabel ? subChip.Label : chipName), Bounds2D.CreateFromCentreAndSize(pin.GetWorldPos(), Vector2.one * DrawSettings.PinRadius * 4), null, 6);
				}
			}

			void Add(string name, string kind, Bounds2D bounds, IMoveable element, int priority)
			{
				results.Add(new Result { Name = name, Kind = kind, Bounds = bounds, Element = element, Priority = priority });
			}
		}

		// Longest straight part, since that's where the label of the wire is
		static Bounds2D GetMiddleOfWire(WireInstance wire)
		{
			Vector2 bestA = wire.GetWirePoint(0), bestB = bestA;

			for (int i = 0; i < wire.WirePointCount - 1; i++)
			{
				Vector2 a = wire.GetWirePoint(i), b = wire.GetWirePoint(i + 1);
				if ((b - a).sqrMagnitude > (bestB - bestA).sqrMagnitude) (bestA, bestB) = (a, b);
			}

			return Bounds2D.CreateFromCentreAndSize((bestA + bestB) / 2, Vector2.one * 0.5f);
		}
	}
}
