using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using Seb.Vis.Text.Rendering;
using UnityEngine;

namespace DLS.Game
{
	// Helps with connecting multiple pins at once. Pins belong together if they're on the same edge of a chip, or if they're input/output pins that are placed above each other.
	public static class PinGroups
	{
		// Get all pins that belong together with the given one (including the pin itself), from top to bottom or from left to right
		public static List<PinInstance> GetGroup(DevChipInstance chip, PinInstance pin)
		{
			const float maxDevPinOffset = 0.5f;
			IEnumerable<PinInstance> pins;

			if (pin.parent is SubChipInstance subChip) pins = subChip.AllPins;
			else pins = chip.Elements.OfType<DevPinInstance>().Select(d => d.Pin).Where(p => Mathf.Abs(p.GetWorldPos().x - pin.GetWorldPos().x) < maxDevPinOffset);

			return pins.Where(p => p.Side == pin.Side && p.bitCount == pin.bitCount).OrderBy(p => pin.IsOnVerticalEdge ? -p.GetWorldPos().y : p.GetWorldPos().x).ToList();
		}

		// Get the given two pins and everything in between (empty if they don't belong together)
		public static List<PinInstance> GetRange(DevChipInstance chip, PinInstance a, PinInstance b)
		{
			List<PinInstance> group = GetGroup(chip, a);
			int indexA = group.IndexOf(a), indexB = group.IndexOf(b);
			if (indexB == -1) return new List<PinInstance>();
			return group.GetRange(Mathf.Min(indexA, indexB), Mathf.Abs(indexA - indexB) + 1);
		}

		// Decide which pins should be connected when dragging from one of the given pins (which are in order) to some other pin
		public static List<(PinInstance from, PinInstance to)> Match(DevChipInstance chip, List<PinInstance> pins, PinInstance grabbedPin, PinInstance target)
		{
			List<PinInstance> targets = GetGroup(chip, target);
			int grabbedIndex = pins.IndexOf(grabbedPin);
			bool canFit = target.bitCount == grabbedPin.bitCount || IsUnset(target) || IsUnset(grabbedPin);
			if (grabbedIndex == -1 || !canFit || pins.Any(targets.Contains)) return new();

			List<(PinInstance, PinInstance)> best = GetBestDirection(grabbedIndex);
			if (best.Count == pins.Count) return best;

			// There aren't enough pins on one side of the target, so perhaps that's where the first or last one should go
			foreach (int index in new[] { 0, pins.Count - 1 })
			{
				List<(PinInstance, PinInstance)> pairs = GetBestDirection(index);
				if (pairs.Count == pins.Count) return pairs;
			}

			return best;

			List<(PinInstance, PinInstance)> GetBestDirection(int index)
			{
				List<(PinInstance, PinInstance)> sameOrder = GetPairs(index, 1), reversed = GetPairs(index, -1);

				// If the pins are numbered, then those with the same number belong together. Otherwise, avoid having to cross the wires.
				int scoreDifference = CountMatchingNumbers(reversed, pins[index], target) - CountMatchingNumbers(sameOrder, pins[index], target);
				if (scoreDifference == 0) scoreDifference = CountCrossings(sameOrder) - CountCrossings(reversed);
				if (scoreDifference == 0) scoreDifference = reversed.Count - sameOrder.Count;
				return scoreDifference > 0 ? reversed : sameOrder;
			}

			List<(PinInstance, PinInstance)> GetPairs(int index, int direction)
			{
				int targetIndex = targets.IndexOf(target);
				List<(PinInstance, PinInstance)> pairs = new();

				for (int i = 0; i < pins.Count; i++)
				{
					int j = targetIndex + (i - index) * direction;
					if (j >= 0 && j < targets.Count) pairs.Add((pins[i], targets[j]));
				}

				return pairs;
			}
		}

		// (these can be connected to any pin, no matter how many bits it has)
		static bool IsUnset(PinInstance pin) => pin.parent is DevPinInstance { IsUnset: true };

		// Count how many pairs have numbers that are the same distance apart as those of the first pair
		static int CountMatchingNumbers(List<(PinInstance from, PinInstance to)> pairs, PinInstance firstFrom, PinInstance firstTo)
		{
			int? difference = GetNumber(firstFrom) - GetNumber(firstTo);
			if (difference == null) return 0;
			return pairs.Count(p => p.from != firstFrom && GetNumber(p.from) - GetNumber(p.to) == difference);
		}

		// Get number from a name such as D7 or A0 (null if there isn't any)
		static int? GetNumber(PinInstance pin)
		{
			if (pin.parent is SubChipInstance chip && ChipTypeHelper.IsConversionType(chip.ChipType))
			{
				PinInstance[] legs = SignalNames.GetLegs(chip);
				int legIndex = Array.IndexOf(legs, pin);
				return legIndex == -1 ? null : SignalNames.GetLowestBitOfLeg(legs, legIndex) / (int)pin.bitCount;
			}

			string name = StyledChar.RemoveStyles(pin.Name ?? string.Empty);
			int end = name.Length;
			while (end > 0 && !IsDigit(name[end - 1])) end--;
			int start = end;
			while (start > 0 && IsDigit(name[start - 1])) start--;
			return int.TryParse(name.Substring(start, end - start), out int number) ? number : null;

			static bool IsDigit(char c) => c is >= '0' and <= '9';
		}

		static int CountCrossings(List<(PinInstance from, PinInstance to)> pairs)
		{
			int count = 0;

			for (int i = 0; i < pairs.Count; i++)
			{
				for (int j = 0; j < i; j++)
				{
					Vector2 a = pairs[i].from.GetWorldPos(), b = pairs[i].to.GetWorldPos(), c = pairs[j].from.GetWorldPos(), d = pairs[j].to.GetWorldPos();
					if (GetSide(a, b, c) * GetSide(a, b, d) < 0 && GetSide(c, d, a) * GetSide(c, d, b) < 0) count++;
				}
			}

			return count;

			static int GetSide(Vector2 a, Vector2 b, Vector2 p)
			{
				float cross = (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
				return Math.Abs(cross) < 0.0001f ? 0 : Math.Sign(cross);
			}
		}
	}
}
