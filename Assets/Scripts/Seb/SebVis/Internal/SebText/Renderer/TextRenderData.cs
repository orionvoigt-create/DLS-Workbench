using System.Collections.Generic;
using Seb.Vis.Text.FontLoading;
using Seb.Vis.Text.Rendering.Helpers;
using UnityEngine;

namespace Seb.Vis.Text.Rendering
{
	public class TextRenderData
	{
		// [Shader Data] for each glyph, stores: bezier points
		public readonly List<Vector2> bezierPoints = new();

		// [Shader Data] for each unique glyph, stores: bezier offset, num contours, contour length/s
		public readonly List<int> glyphMetadata = new();
		public readonly Dictionary<Glyph, int> glyphMetadataIndexLookup = new();

		// Rotated copies of glyphs, for drawing vertical text
		readonly Dictionary<Glyph, Glyph> verticalGlyphLookup = new();

		// Bars of different sizes (these are drawn as glyphs, so that they always have the same draw order and anti-aliasing as the text below)
		readonly Dictionary<Vector2, Glyph> barGlyphLookup = new();

		public Glyph GetBarGlyph(Vector2 size)
		{
			if (!barGlyphLookup.TryGetValue(size, out Glyph barGlyph))
			{
				barGlyph = GlyphHelper.CreateBarGlyph(size);
				barGlyphLookup.Add(size, barGlyph);
			}

			return barGlyph;
		}

		public Glyph GetVerticalGlyph(Glyph glyph)
		{
			if (!verticalGlyphLookup.TryGetValue(glyph, out Glyph verticalGlyph))
			{
				verticalGlyph = GlyphHelper.CreateVerticalGlyph(glyph);
				verticalGlyphLookup.Add(glyph, verticalGlyph);
			}

			return verticalGlyph;
		}
	}
}