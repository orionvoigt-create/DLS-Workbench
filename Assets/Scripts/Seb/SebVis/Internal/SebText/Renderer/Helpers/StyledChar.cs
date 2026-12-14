using System;

namespace Seb.Vis.Text.Rendering
{
	[Flags]
	public enum CharStyle
	{
		None = 0,
		Bar = 1,
		Subscript = 2,
		Superscript = 4
	}

	// Allows each character of a string to have its own style.
	// A styled character is stored as one character from the part of unicode that's reserved for private use. Since it's still just one character,
	// the text can be edited, measured and saved in the same way as any other text.
	public static class StyledChar
	{
		const int FirstStyledChar = 0xE000;
		const int NumCharsPerStyle = 0x400; // only the first 1024 unicode characters can be styled (covers latin and greek)

		// Note: order must not be changed, as this would mess up text in existing save files
		static readonly CharStyle[] styles =
		{
			CharStyle.Bar,
			CharStyle.Subscript,
			CharStyle.Superscript,
			CharStyle.Bar | CharStyle.Subscript,
			CharStyle.Bar | CharStyle.Superscript
		};

		// Get styled version of the character (replaces existing style). If character can't be styled, then it is returned without any style.
		public static char Create(char c, CharStyle style)
		{
			c = Parse(c, out _);
			int styleIndex = Array.IndexOf(styles, style);
			if (styleIndex == -1 || c >= NumCharsPerStyle || char.IsControl(c)) return c;
			return (char)(FirstStyledChar + styleIndex * NumCharsPerStyle + c);
		}

		public static string Create(string text, CharStyle style)
		{
			char[] chars = text.ToCharArray();
			for (int i = 0; i < chars.Length; i++) chars[i] = Create(chars[i], style);
			return new string(chars);
		}

		// Split styled character into the regular character and its style
		public static char Parse(char c, out CharStyle style)
		{
			int offset = c - FirstStyledChar;
			if (offset < 0 || offset >= styles.Length * NumCharsPerStyle)
			{
				style = CharStyle.None;
				return c;
			}

			style = styles[offset / NumCharsPerStyle];
			return (char)(offset % NumCharsPerStyle);
		}

		public static CharStyle GetStyle(char c)
		{
			Parse(c, out CharStyle style);
			return style;
		}

		public static string RemoveStyles(string text) => Create(text, CharStyle.None);
	}
}