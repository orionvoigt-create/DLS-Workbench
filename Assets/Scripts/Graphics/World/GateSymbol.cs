using DLS.Description;
using DLS.Game;
using Seb.Vis;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// Draws a chip as one of the symbols that are used for gates in textbooks, instead of as a box (see ChipShape).
	// The symbol always keeps its proportions, and is connected to the pins by short lines.
	public static class GateSymbol
	{
		// The following are relative to the height of the symbol
		const float BackCurveDepth = 0.16f;
		const float XorCurveDistance = 0.15f;
		const float OrStraightLength = 0.25f;
		const float TriangleLength = 0.87f;
		const float AndLength = 1.15f;
		static readonly float OrLength = OrStraightLength + Mathf.Sqrt(0.75f); // sides are arcs with the radius of the height

		const float BubbleRadius = 0.05f;
		const float MinLineLength = GridSize * 0.6f;
		const float LineThickness = 0.011f;
		const float OutlineThickness = 0.018f;

		static readonly Vector2[] backCurve = CreateBackCurve();
		static readonly Vector2[] andOutline = CreateAndOutline();
		static readonly Vector2[] orOutline = CreateOrOutline();
		static readonly Vector2[] triangleOutline = { new(0, 0.5f), new(TriangleLength, 0), new(0, -0.5f), new(0, 0.5f) };

		public static bool HasBubble(ChipShape shape) => shape is ChipShape.Nand or ChipShape.Nor or ChipShape.Xnor or ChipShape.Not;

		static bool HasSecondCurve(ChipShape shape) => shape is ChipShape.Xor or ChipShape.Xnor;

		static Vector2[] GetOutline(ChipShape shape) => shape switch
		{
			ChipShape.And or ChipShape.Nand => andOutline,
			ChipShape.Not or ChipShape.Buffer => triangleOutline,
			_ => orOutline
		};

		// Length of the symbol relative to its height (without the bubble)
		static float GetLength(ChipShape shape) => shape switch
		{
			ChipShape.And or ChipShape.Nand => AndLength,
			ChipShape.Not or ChipShape.Buffer => TriangleLength,
			ChipShape.Or or ChipShape.Nor => OrLength,
			_ => OrLength + XorCurveDistance
		};

		static float GetBubbleLength(ChipShape shape) => HasBubble(shape) ? BubbleRadius * 2 : 0;

		// Width that a chip should have for its symbol to be (about) as tall as the chip. It's the same for all types of gates, so that one can be replaced with another.
		public static float CalculateWidth(ChipShape shape, float chipHeight)
		{
			float length = shape is ChipShape.Not or ChipShape.Buffer ? TriangleLength : AndLength;
			return chipHeight * length + (BubbleRadius + MinLineLength) * 2;
		}

		public static Vector2 GetBubbleCentre(ChipDescription desc) => new(new Layout(desc).Front + BubbleRadius, 0);

		// Where the parts of the symbol are, relative to the centre of the chip (which is facing to the right)
		readonly struct Layout
		{
			public readonly float Height;
			public readonly float Back; // left end of the body
			public readonly float Front; // right end of the body
			public readonly float Left, Right; // ends of the whole symbol

			public Layout(ChipDescription desc)
			{
				ChipShape shape = desc.Shape;
				float bubbleLength = GetBubbleLength(shape);
				Height = Mathf.Min(desc.Size.y, Mathf.Max(GridSize, desc.Size.x - bubbleLength - MinLineLength * 2) / GetLength(shape));

				Right = (Height * GetLength(shape) + bubbleLength) / 2;
				Left = -Right;
				Front = Right - bubbleLength;
				Back = Left + (HasSecondCurve(shape) ? XorCurveDistance * Height : 0);
			}
		}

		// Lines from the pins to the symbol
		public static void DrawLines(SubChipInstance chip)
		{
			Layout layout = new(chip.Description);

			foreach (PinInstance pin in chip.AllPins)
			{
				Vector2 pinPos = ToLocal(pin.GetWorldPos() - chip.Position, chip.Orientation);
				Vector2 dir = ToLocal(pin.ForwardDir, chip.Orientation);
				bool isBesideSymbol = Mathf.Abs(pinPos.y) > layout.Height * 0.45f;

				if (Mathf.Abs(dir.x) < 0.5f)
				{
					// Pin is at the top or bottom
					DrawLine(pinPos, new Vector2(pinPos.x, 0));
					DrawLine(new Vector2(pinPos.x, 0), Vector2.zero);
				}
				else if (dir.x < 0 && isBesideSymbol)
				{
					// The back of the symbol is extended if there are more pins than fit next to it
					float x = layout.Back;
					DrawLine(pinPos, new Vector2(x, pinPos.y));
					DrawLine(new Vector2(x, pinPos.y), new Vector2(x, 0));
				}
				else if (dir.x > 0 && pinPos.y != 0)
				{
					float x = (layout.Right + pinPos.x) / 2;
					DrawLine(pinPos, new Vector2(x, pinPos.y));
					DrawLine(new Vector2(x, pinPos.y), new Vector2(x, 0));
					DrawLine(new Vector2(x, 0), Vector2.zero);
				}
				else DrawLine(pinPos, new Vector2(0, pinPos.y));
			}

			void DrawLine(Vector2 a, Vector2 b) => Draw.Line(ToWorld(a, chip), ToWorld(b, chip), LineThickness, ActiveTheme.PinCol);
		}

		public static void DrawBody(SubChipInstance chip, Color col, Color outlineCol)
		{
			ChipShape shape = chip.Description.Shape;
			Layout layout = new(chip.Description);
			Vector2[] outline = GetOutline(shape);

			// Body (split into triangles which overlap slightly, so that there can't be any gaps between them)
			Vector2 centre = GetPoint(new Vector2(0.5f, 0));

			for (int i = 0; i < outline.Length - 1; i++)
			{
				Vector2 a = GetPoint(outline[i]), b = GetPoint(outline[i + 1]);
				Draw.Triangle(centre, a, b + (b - a) * 0.02f, col);
			}

			DrawPath(outline, 0);
			if (HasSecondCurve(shape)) DrawPath(backCurve, -XorCurveDistance);

			if (HasBubble(shape))
			{
				Vector2 bubbleCentre = ToWorld(new Vector2(layout.Front + BubbleRadius, 0), chip);
				Draw.Point(bubbleCentre, BubbleRadius + OutlineThickness / 2, outlineCol);
				Draw.Point(bubbleCentre, BubbleRadius - OutlineThickness / 2, col);
			}

			Vector2 GetPoint(Vector2 point) => ToWorld(new Vector2(layout.Back, 0) + point * layout.Height, chip);

			void DrawPath(Vector2[] points, float offsetX)
			{
				Vector2 offset = new(offsetX, 0);
				for (int i = 0; i < points.Length - 1; i++) Draw.Line(GetPoint(points[i] + offset), GetPoint(points[i + 1] + offset), OutlineThickness, outlineCol);
			}
		}

		static Vector2 ToWorld(Vector2 localPos, SubChipInstance chip) => chip.Position + chip.Orientation.Apply(localPos);

		static Vector2 ToLocal(Vector2 offset, Orientation orientation) => new(Vector2.Dot(offset, orientation.Apply(Vector2.right)), Vector2.Dot(offset, orientation.Apply(Vector2.up)));

		// ---- Shapes ---- (with a height of 1, and starting at x = 0)

		static Vector2[] CreateBackCurve()
		{
			const int resolution = 10;
			Vector2[] points = new Vector2[resolution + 1];

			for (int i = 0; i <= resolution; i++)
			{
				float y = i / (float)resolution - 0.5f;
				points[i] = new Vector2(BackCurveDepth * (1 - 4 * y * y), y);
			}

			return points;
		}

		static Vector2[] CreateAndOutline()
		{
			const int resolution = 20;
			Vector2[] points = new Vector2[resolution + 4];
			points[0] = new Vector2(0, -0.5f);
			points[1] = new Vector2(0, 0.5f);

			for (int i = 0; i <= resolution; i++)
			{
				float angle = Mathf.PI * (0.5f - i / (float)resolution);
				points[i + 2] = new Vector2(AndLength - 0.5f + Mathf.Cos(angle) * 0.5f, Mathf.Sin(angle) * 0.5f);
			}

			points[^1] = points[0];
			return points;
		}

		static Vector2[] CreateOrOutline()
		{
			const int resolution = 10; // per side
			int n = backCurve.Length;
			Vector2[] points = new Vector2[n + resolution * 2 + 2];
			backCurve.CopyTo(points, 0);

			for (int i = 0; i <= resolution; i++)
			{
				// From the straight part to the tip
				float angle = Mathf.PI * (0.5f - i / (float)resolution / 3);
				Vector2 point = new(OrStraightLength + Mathf.Cos(angle), Mathf.Sin(angle) - 0.5f);
				points[n + i] = point;
				points[n + resolution * 2 - i] = new Vector2(point.x, -point.y);
			}

			points[^1] = points[0];
			return points;
		}
	}
}
