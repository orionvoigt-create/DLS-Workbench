using System.Collections.Generic;
using Seb.Helpers;
using Seb.Vis;
using UnityEngine;

namespace DLS.Graphics
{
	public static class WireDrawer
	{
		public static float DrawWireStraight(Vector2[] points, float thickness, Color col, Vector2 interactPos)
		{
			float interactSqrDst = float.MaxValue;
			Vector2 inA = points[0];

			for (int i = 1; i < points.Length; i++)
			{
				Vector2 inB = points[i];
				WireSegmentDraw(inA, inB, thickness, col, interactPos, ref interactSqrDst);
				inA = inB;
			}

			return interactSqrDst;
		}

		// Draw wire with small bridges that go over other wires
		public static float DrawWireWithHops(Vector2[] points, List<WireCrossings.Hop> hops, float thickness, Color col, Vector2 interactPos)
		{
			const int resolution = 5;
			const float radius = WireCrossings.HopRadius;
			float interactSqrDst = float.MaxValue;
			int hopIndex = 0;
			Vector2 pos = points[0];

			for (int i = 0; i < points.Length - 1; i++)
			{
				Vector2 dir = (points[i + 1] - points[i]).normalized;
				Vector2 hopDir = new(-dir.y, dir.x);
				if (hopDir.y < -0.01f || (hopDir.y < 0.01f && hopDir.x > 0)) hopDir = -hopDir; // always go over the top (or over the left side if wire is vertical)

				for (; hopIndex < hops.Count && hops[hopIndex].SegmentIndex == i; hopIndex++)
				{
					// Quarter of a circle at both ends, with a straight line in between them (in case it goes over several wires at once)
					Vector2 startCentre = points[i] + dir * (hops[hopIndex].Start + radius);
					Vector2 endCentre = points[i] + dir * (hops[hopIndex].End - radius);
					for (int j = 0; j <= resolution; j++) DrawTo(startCentre + GetPointOnArc(-dir, hopDir, j));
					for (int j = resolution; j >= 0; j--) DrawTo(endCentre + GetPointOnArc(dir, hopDir, j));
				}

				DrawTo(points[i + 1]);
			}

			return interactSqrDst;

			void DrawTo(Vector2 next)
			{
				if ((next - pos).sqrMagnitude < 0.000001f) return;
				WireSegmentDraw(pos, next, thickness, col, interactPos, ref interactSqrDst);
				pos = next;
			}

			static Vector2 GetPointOnArc(Vector2 startDir, Vector2 endDir, int j)
			{
				float angle = j / (float)resolution * Mathf.PI / 2;
				return (startDir * Mathf.Cos(angle) + endDir * Mathf.Sin(angle)) * radius;
			}
		}

		static void WireSegmentDraw(Vector2 start, Vector2 end, float thickness, Color col, Vector2 interactPos, ref float minSqrDst)
		{
			Draw.Line(start, end, thickness, col);
			float sqrDst = Maths.SqrDistanceToLineSegment(interactPos, start, end);
			if (sqrDst < minSqrDst) minSqrDst = sqrDst;
		}

		public static float DrawWireCurved(Vector2[] points, float thickness, Color col, Vector2 interactPos)
		{
			float interactSqrDst = float.MaxValue;
			Vector2 inA = points[0];

			float curveSize = 0.12f;
			int resolution = 20;

			for (int i = 1; i < points.Length - 1; i++)
			{
				Vector2 inB = points[i];
				Vector2 inC = points[i + 1];
				Vector2 targetPoint = inB;
				Vector2 targetDir = (inB - inA).normalized;
				float dstToTarget = (inB - inA).magnitude;
				float dstToCurveStart = Mathf.Max(dstToTarget - curveSize, dstToTarget / 2);

				Vector2 nextTargetDir = (inC - inB).normalized;
				float nextLineLength = (inC - inB).magnitude;

				Vector2 curveStartPoint = inA + targetDir * dstToCurveStart;
				Vector2 curveEndPoint = targetPoint + nextTargetDir * Mathf.Min(curveSize, nextLineLength / 2);

				// Bezier
				for (int j = 0; j < resolution; j++)
				{
					float t = j / (resolution - 1f);
					Vector2 a = Vector2.Lerp(curveStartPoint, targetPoint, t);
					Vector2 b = Vector2.Lerp(targetPoint, curveEndPoint, t);
					Vector2 p = Vector2.Lerp(a, b, t);

					WireSegmentDraw(inA, p, thickness, col, interactPos, ref interactSqrDst);
					inA = p;
				}
			}

			WireSegmentDraw(inA, points[^1], thickness, col, interactPos, ref interactSqrDst);
			return interactSqrDst;
		}
	}
}