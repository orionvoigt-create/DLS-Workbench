using System;
using System.Linq;
using DLS.Description;
using DLS.Graphics;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;

namespace DLS.Game
{
	// Text or a coloured area on the canvas (see NoteDescription)
	public class NoteInstance : IMoveable
	{
		const int MaxCharsPerLine = 40; // if the player hasn't chosen a width
		const float Padding = 0.1f;
		static readonly Vector2 minAreaSize = new(0.5f, 0.5f);

		public readonly bool IsArea;
		public string Text { get; private set; }
		public NoteColour Colour { get; private set; }
		public NoteTextSize TextSize { get; private set; }

		public string DisplayText { get; private set; } // (with line breaks)
		public ProbeDescription Probe { get; private set; } // (null if this isn't a probe)
		public bool IsProbe => Probe != null;
		float maxLineWidth; // (zero if automatic)
		Vector2 size;

		public NoteInstance(NoteDescription description)
		{
			ID = description.ID;
			IsArea = description.IsArea;
			Apply(description);
		}

		public void Apply(NoteDescription description)
		{
			Position = description.Position;
			Probe = description.Probe?.Clone();
			Text = IsProbe ? GetLongestProbeText(Probe) : description.Text ?? string.Empty; // (a probe is as large as the longest value that it can show)
			Colour = description.Colour;
			TextSize = description.TextSize;

			if (IsArea)
			{
				DisplayText = Text.Replace('\n', ' ');
				size = Vector2.Max(description.Size, minAreaSize);
			}
			else
			{
				maxLineWidth = description.Size.x;
				UpdateTextLayout();
			}
		}

		public void SetProbeFormat(ProbeFormat format)
		{
			if (!IsProbe) return;
			Probe.Format = format;
			Text = GetLongestProbeText(Probe);
			UpdateTextLayout();
		}

		static string GetLongestProbeText(ProbeDescription probe) => probe.Format switch
		{
			ProbeFormat.Binary => new string('0', Mathf.Max(1, probe.Bits)),
			ProbeFormat.Hex => new string('0', Mathf.Max(1, Mathf.CeilToInt(probe.Bits / 4f))),
			_ => ((1ul << Mathf.Clamp(probe.Bits, 1, 32)) - 1).ToString()
		};

		public NoteDescription CreateDescription() => new()
		{
			ID = ID,
			Probe = Probe?.Clone(),
			Text = IsProbe ? string.Empty : Text,
			Position = Position,
			Size = IsArea ? size : new Vector2(maxLineWidth, 0),
			IsArea = IsArea,
			Colour = Colour,
			TextSize = TextSize
		};

		public float FontSize => GetFontSize(TextSize);

		public static float GetFontSize(NoteTextSize textSize) => textSize switch
		{
			NoteTextSize.Small => 0.16f,
			NoteTextSize.Medium => 0.26f,
			NoteTextSize.Large => 0.5f,
			_ => 1
		};

		// Height of the bar at the top of an area
		public float TitleHeight => FontSize + Padding * 1.4f;

		public Bounds2D TitleBounds => new(new Vector2(BoundingBox.Left, Mathf.Max(BoundingBox.Bottom, BoundingBox.Top - TitleHeight)), BoundingBox.Max);
		public Vector2 TextPosition => new(BoundingBox.Left + Padding, BoundingBox.Top - (IsArea ? TitleHeight / 2 : Padding));

		void UpdateTextLayout()
		{
			float charWidth = Draw.CalculateTextBoundsSize("MMMMMMMMMM", FontSize, DrawSettings.FontBold).x / 10;
			int maxChars = maxLineWidth == 0 ? MaxCharsPerLine : Mathf.Max(1, Mathf.FloorToInt((maxLineWidth - Padding * 2) / charWidth + 0.1f));
			DisplayText = BreakLines(Text, maxChars);

			Vector2 textSize = Draw.CalculateTextBoundsSize(DisplayText, FontSize, DrawSettings.FontBold);
			float lineHeight = Mathf.Max(FontSize * 0.75f, textSize.y);
			size = new Vector2(maxLineWidth == 0 ? textSize.x + Padding * 2 : maxLineWidth, lineHeight + Padding * 2);
		}

		public static string BreakLines(string text, int maxCharsPerLine)
		{
			return string.Join("\n", text.Split('\n').Select(line => UI.LineBreakByCharCount(line, maxCharsPerLine).Replace("\r", string.Empty).TrimEnd()));
		}

		// Which edges of this note are at the given point? (x: -1 = left, 1 = right, y: -1 = bottom, 1 = top)
		public Vector2Int GetEdgesAt(Vector2 point, float maxDistance)
		{
			if (IsProbe) return Vector2Int.zero; // (can't be resized)
			Bounds2D box = BoundingBox;
			if (!new Bounds2D(box.Min - Vector2.one * maxDistance, box.Max + Vector2.one * maxDistance).PointInBounds(point)) return Vector2Int.zero;

			int x = Mathf.Abs(point.x - box.Right) <= maxDistance ? 1 : Mathf.Abs(point.x - box.Left) <= maxDistance ? -1 : 0;
			int y = Mathf.Abs(point.y - box.Bottom) <= maxDistance ? -1 : Mathf.Abs(point.y - box.Top) <= maxDistance ? 1 : 0;
			return new Vector2Int(x, IsArea ? y : 0); // (the height of text depends on how many lines there are)
		}

		// Can be grabbed by its text or its edges (but not from inside of an area, since that's where the circuit is)
		public bool CanGrabAt(Vector2 point, float maxEdgeDistance)
		{
			if (GetEdgesAt(point, maxEdgeDistance) != Vector2Int.zero) return true;
			return (IsArea ? TitleBounds : BoundingBox).PointInBounds(point);
		}

		// Move the given edges (see above), while the opposite ones stay where they are
		public void MoveEdges(Vector2Int edges, Vector2 min, Vector2 max)
		{
			Vector2 minSize = IsArea ? minAreaSize : new Vector2(FontSize * 2 + Padding * 2, 0);
			Bounds2D old = BoundingBox;

			if (edges.x > 0) max.x = Mathf.Max(max.x, min.x + minSize.x);
			else min.x = Mathf.Min(min.x, max.x - minSize.x);
			if (edges.y > 0) max.y = Mathf.Max(max.y, min.y + minSize.y);
			else min.y = Mathf.Min(min.y, max.y - minSize.y);

			if (IsArea)
			{
				size = max - min;
				Position = (min + max) / 2;
				return;
			}

			maxLineWidth = max.x - min.x;
			UpdateTextLayout();
			Position = new Vector2((min.x + max.x) / 2, old.Top - size.y / 2);
		}

		// Swap width and height
		public void TurnArea()
		{
			if (IsArea) size = new Vector2(size.y, size.x);
		}

		public bool Surrounds(IMoveable element)
		{
			if (!IsArea || element == this) return false;
			Bounds2D inner = element.BoundingBox, outer = BoundingBox;

			// Parts may stick out a little, but another area has to be completely inside
			if (element.IsObstacle) return outer.PointInBounds(inner.Centre);
			return inner.Left >= outer.Left && inner.Right <= outer.Right && inner.Bottom >= outer.Bottom && inner.Top <= outer.Top;
		}

		public void AddToHash(ref ChipContentHash.Hasher hasher)
		{
			hasher.Add(Text);
			hasher.Add(size);
			if (IsProbe)
			{
				hasher.Add((int)Probe.Format);
				hasher.Add(Probe.Source.PinOwnerID);
				hasher.Add(Probe.Source.PinID);
			}
			hasher.Add((int)Colour);
			hasher.Add((int)TextSize);
		}

		// ---- IMoveable ----
		public int ID { get; }
		public Vector2 Position { get; set; }
		public Vector2 MoveStartPosition { get; set; }
		public Vector2 StraightLineReferencePoint { get; set; }
		public bool HasReferencePointForStraightLineMovement { get; set; }
		public bool IsSelected { get; set; }
		public bool IsValidMovePos { get; set; } = true;
		public bool IsObstacle => false;
		public Vector2 SnapPoint => Position + new Vector2(-size.x, size.y) / 2;
		public Bounds2D BoundingBox => Bounds2D.CreateFromCentreAndSize(Position, size);
		public Bounds2D SelectionBoundingBox => BoundingBox;

		public bool ShouldBeIncludedInSelectionBox(Vector2 selectionCentre, Vector2 selectionSize)
		{
			Bounds2D selection = Bounds2D.CreateFromCentreAndSize(selectionCentre, new Vector2(Mathf.Abs(selectionSize.x), Mathf.Abs(selectionSize.y)));
			if (!IsArea) return selection.PointInBounds(Position);
			return selection.PointInBounds(BoundingBox.Min) && selection.PointInBounds(BoundingBox.Max);
		}
	}
}
