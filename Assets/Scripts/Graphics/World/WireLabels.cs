using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Game;
using Seb.Vis;
using UnityEngine;

namespace DLS.Graphics
{
	// Works out where to put the labels of wires, and the values of 4-bit and 8-bit ones
	public static class WireLabels
	{
		public const float ValueSpacing = 0.08f;
		public const float Padding = 0.04f;

		public static readonly List<Label> All = new();
		static readonly float[] valueLengths = new float[9];
		static ChipNets lastNets;
		static int lastNamesHash;

		// Where each label was the last time, as a fraction of the length of its wire. While things are being moved, a label stays as close to that as it can
		// (so it goes along with its wire), instead of jumping to the middle of whichever piece of the wire happens to be the longest (which may change from one frame to the next).
		static Dictionary<WireInstance, float> positionsBefore = new();
		static Dictionary<WireInstance, float> positionsNow = new();
		const float KeepWhileLengthT = 0.5f; // (the piece of wire that it's on, compared with the longest one)

		public static void Update(DevChipInstance chip, bool wiresHaveMoved)
		{
			int namesHash = 0;
			foreach (WireInstance wire in chip.Wires) namesHash = namesHash * 31 + (wire.Name?.GetHashCode() ?? 0);
			if (!wiresHaveMoved && chip.Nets == lastNets && namesHash == lastNamesHash) return;

			lastNets = chip.Nets;
			lastNamesHash = namesHash;
			All.Clear();
			(positionsBefore, positionsNow) = (positionsNow, positionsBefore);
			positionsNow.Clear();

			foreach (ChipNets.Net net in chip.Nets.All)
			{
				if (net.Wires.Count == 0) continue;
				bool hasValue = net.Wires[0].bitCount != PinBitCount.Bit1;
				bool isAnyNamed = false;

				foreach (WireInstance wire in net.Wires)
				{
					if (wire.Name == null) continue;
					isAnyNamed = true;
					All.Add(CreateLabel(wire, hasValue));
				}

				// All of these wires carry the same value, so just show it once (on the longest one, unless it's already shown next to a name)
				if (hasValue && !isAnyNamed)
				{
					WireInstance longest = net.Wires.OrderByDescending(w => GetLongestSegment(w).length).First();
					WireInstance before = net.Wires.FirstOrDefault(w => positionsBefore.ContainsKey(w));
					bool keep = before != null && GetLongestSegment(before).length >= GetLongestSegment(longest).length * KeepWhileLengthT;
					All.Add(CreateLabel(keep ? before : longest, true));
				}
			}
		}

		static (Vector2 start, Vector2 end, float length) GetLongestSegment(WireInstance wire)
		{
			(Vector2 start, Vector2 end, float length) longest = default;

			for (int i = 0; i < wire.WirePointCount - 1; i++)
			{
				Vector2 start = wire.GetWirePoint(i);
				Vector2 end = wire.GetWirePoint(i + 1);
				float length = (end - start).magnitude;
				if (i == 0 || length > longest.length + 0.001f) longest = (start, end, length);
			}

			return longest;
		}

		static Label CreateLabel(WireInstance wire, bool hasValue)
		{
			Label label = CreateNearPositionBefore(wire, hasValue) ?? CreateOnLongestSegment(wire, hasValue);
			positionsNow[wire] = GetFractionOfLength(wire, label.Position);
			return label;
		}

		// The place on the wire that's closest to where the label was, where it still fits on a straight piece (null if there's none)
		static Label? CreateNearPositionBefore(WireInstance wire, bool hasValue)
		{
			if (!positionsBefore.TryGetValue(wire, out float fraction)) return null;

			float half = GetLabelLength(wire, hasValue) / 2 + 0.1f;
			float minLength = GetLongestSegment(wire).length * KeepWhileLengthT;
			float target = fraction * GetTotalLength(wire);
			Label? best = null;
			float bestDst = float.MaxValue;
			float distanceAtStart = 0;

			for (int i = 0; i < wire.WirePointCount - 1; i++)
			{
				Vector2 start = wire.GetWirePoint(i);
				Vector2 end = wire.GetWirePoint(i + 1);
				float length = (end - start).magnitude;
				float distanceAtEnd = distanceAtStart + length;

				if (length >= half * 2 && length >= minLength)
				{
					float along = Mathf.Clamp(target - distanceAtStart, half, length - half);
					float dst = Mathf.Abs(distanceAtStart + along - target);

					if (dst < bestDst)
					{
						Vector2 dir = (end - start) / length;
						bestDst = dst;
						best = new Label(wire, start + dir * along, Mathf.Abs(dir.y) > Mathf.Abs(dir.x) * 2, hasValue);
					}
				}

				distanceAtStart = distanceAtEnd;
			}

			return best;
		}

		static float GetTotalLength(WireInstance wire)
		{
			float total = 0;
			for (int i = 0; i < wire.WirePointCount - 1; i++) total += (wire.GetWirePoint(i + 1) - wire.GetWirePoint(i)).magnitude;
			return total;
		}

		// How far along the wire a point is (which has to be on the wire), from 0 at its start to 1 at its end
		static float GetFractionOfLength(WireInstance wire, Vector2 point)
		{
			float total = GetTotalLength(wire), distance = 0, bestDst = float.MaxValue, result = 0.5f;
			if (total <= 0) return result;

			for (int i = 0; i < wire.WirePointCount - 1; i++)
			{
				Vector2 start = wire.GetWirePoint(i);
				Vector2 end = wire.GetWirePoint(i + 1);
				float length = (end - start).magnitude;
				float along = length > 0 ? Mathf.Clamp(Vector2.Dot(point - start, (end - start) / length), 0, length) : 0;
				float dst = ((length > 0 ? start + (end - start) / length * along : start) - point).magnitude;
				if (dst < bestDst) (bestDst, result) = (dst, (distance + along) / total);
				distance += length;
			}

			return result;
		}

		static Label CreateOnLongestSegment(WireInstance wire, bool hasValue)
		{
			(Vector2 start, Vector2 end, float _) = GetLongestSegment(wire);
			Vector2 delta = end - start;
			bool isVertical = Mathf.Abs(delta.y) > Mathf.Abs(delta.x) * 2;

			// Keep away from places where other wires cross or join this one
			float minDst = GetLabelLength(wire, hasValue) / 2 + 0.1f;
			List<Vector2> obstacles = WireCrossings.GetPoints(wire);
			Vector2 bestPos = Vector2.Lerp(start, end, 0.5f);
			float bestDst = GetDstToObstacles(bestPos);

			for (int i = 1; i <= 8 && bestDst < minDst; i++)
			{
				float offset = (i + 1) / 2 * 0.1f * (i % 2 == 0 ? 1 : -1);
				Vector2 pos = Vector2.Lerp(start, end, 0.5f + offset);
				float dst = GetDstToObstacles(pos);
				if (dst > bestDst) (bestPos, bestDst) = (pos, dst);
			}

			return new Label(wire, bestPos, isVertical, hasValue);

			float GetDstToObstacles(Vector2 pos)
			{
				float min = float.MaxValue;
				if (obstacles == null) return min;
				foreach (Vector2 obstacle in obstacles) min = Mathf.Min(min, (obstacle - pos).magnitude);
				return min;
			}
		}

		public static float GetLabelLength(WireInstance wire, bool hasValue)
		{
			float length = wire.Name == null ? 0 : Draw.CalculateTextBoundsSize(wire.Name, DrawSettings.FontSizeWireLabel, DrawSettings.FontBold).x;
			if (hasValue) length += GetValueLength(wire.bitCount) + (wire.Name == null ? 0 : ValueSpacing);
			return length + Padding * 2;
		}

		static float GetValueLength(PinBitCount bitCount)
		{
			int i = WireInfo.GetHexLength(bitCount);
			if (valueLengths[i] == 0) valueLengths[i] = Draw.CalculateTextBoundsSize(new string('0', i), DrawSettings.FontSizeWireLabel, DrawSettings.FontBold).x;
			return valueLengths[i];
		}

		public readonly struct Label
		{
			public readonly WireInstance Wire;
			public readonly Vector2 Position;
			public readonly bool IsVertical;
			public readonly bool HasValue;

			public Label(WireInstance wire, Vector2 position, bool isVertical, bool hasValue)
			{
				Wire = wire;
				Position = position;
				IsVertical = isVertical;
				HasValue = hasValue;
			}
		}
	}
}
