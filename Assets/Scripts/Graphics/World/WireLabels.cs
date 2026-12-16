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

		public static void Update(DevChipInstance chip, bool wiresHaveMoved)
		{
			int namesHash = 0;
			foreach (WireInstance wire in chip.Wires) namesHash = namesHash * 31 + (wire.Name?.GetHashCode() ?? 0);
			if (!wiresHaveMoved && chip.Nets == lastNets && namesHash == lastNamesHash) return;

			lastNets = chip.Nets;
			lastNamesHash = namesHash;
			All.Clear();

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
				if (hasValue && !isAnyNamed) All.Add(CreateLabel(net.Wires.OrderByDescending(w => GetLongestSegment(w).length).First(), true));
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
			int i = (int)bitCount;
			if (valueLengths[i] == 0) valueLengths[i] = Draw.CalculateTextBoundsSize(bitCount == PinBitCount.Bit4 ? "0" : "00", DrawSettings.FontSizeWireLabel, DrawSettings.FontBold).x;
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
