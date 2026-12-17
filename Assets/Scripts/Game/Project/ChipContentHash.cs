using System.Runtime.CompilerServices;
using DLS.Description;
using UnityEngine;

namespace DLS.Game
{
	// Cheap way of testing if anything has changed on the chip that's being edited (can be done every frame)
	public static class ChipContentHash
	{
		public static long Calculate(DevChipInstance chip)
		{
			Hasher hasher = new(17);

			foreach (IMoveable element in chip.Elements)
			{
				hasher.Add(element.ID);
				hasher.Add(element.Position);

				if (element is DevPinInstance devPin) devPin.AddToHash(ref hasher);
				else if (element is SubChipInstance subChip) subChip.AddToHash(ref hasher);
				else if (element is NoteInstance note) note.AddToHash(ref hasher);
			}

			foreach (WireInstance wire in chip.Wires)
			{
				wire.AddToHash(ref hasher);
			}

			return hasher.Value;
		}

		// Same as above, but only includes things that can affect the names of signals
		public static long CalculateConnections(DevChipInstance chip)
		{
			Hasher hasher = new(31);

			foreach (IMoveable element in chip.Elements)
			{
				hasher.Add(element.ID);
				hasher.Add(RuntimeHelpers.GetHashCode(element)); // (parts can be exchanged for others with the same ID)
				if (element is not DevPinInstance devPin) continue;
				hasher.Add(RuntimeHelpers.GetHashCode(devPin.Pin));
				hasher.Add(devPin.Pin.Name);
				devPin.AddLabelsToHash(ref hasher);
			}

			foreach (WireInstance wire in chip.Wires)
			{
				hasher.Add(wire.SourcePin.Address);
				hasher.Add(wire.TargetPin.Address);
			}

			return hasher.Value;
		}

		public struct Hasher
		{
			public long Value;

			public Hasher(long start) => Value = start;

			public void Add(int x) => Value = unchecked((Value ^ x) * 1099511628211 + 7);
			public void Add(uint x) => Add((int)x);
			public void Add(bool x) => Add(x ? 1 : 2);
			public void Add(string x) => Add(x == null ? 0 : x.GetHashCode());
			public void Add(PinAddress x)
			{
				Add(x.PinOwnerID);
				Add(x.PinID);
			}

			public void Add(Vector2 x)
			{
				Add(x.x.GetHashCode());
				Add(x.y.GetHashCode());
			}

			// For positions that are the result of a calculation, and thus might not be exactly the same each time
			public void AddRounded(Vector2 x)
			{
				const float precision = 4096;
				Add(Mathf.RoundToInt(x.x * precision));
				Add(Mathf.RoundToInt(x.y * precision));
			}
		}
	}
}
