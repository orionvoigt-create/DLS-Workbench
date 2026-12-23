using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace DLS.Game
{
	// A timing diagram for datasheets, as SVG: one row per signal with time going to the right. A 1-bit signal is a line that is high while on;
	// a wider one is a band with its value (in hex) written where it changes. Grey means not driven or unknown.
	public static class TimingDiagram
	{
		public class Signal
		{
			public string Name; // (may have styled letters)
			public int Bits;
			public bool IsInput;
			public ulong[] Values; // for each step
			public bool[] Unknown; // for each step
		}

		const float FontSize = 12;
		const float RowHeight = 30;
		const float GroupLabelHeight = 18;

		static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
		static string F(float v) => v.ToString("0.#", Inv);

		// edges: the steps at which the clock goes on (marked with a dashed line)
		public static string Svg(IReadOnlyList<Signal> signals, int steps, IReadOnlyList<int> edges)
		{
			float nameWidth = Math.Clamp(signals.Max(s => Datasheet.TextWidth(s.Name, FontSize)) + 18, 70, 220);
			float stepWidth = Math.Clamp(600 / (float)Math.Max(steps, 1), 18, 44);
			float width = nameWidth + steps * stepWidth + 12;

			bool hasInputs = signals.Any(s => s.IsInput), hasOutputs = signals.Any(s => !s.IsInput);
			float height = 4 + signals.Count * RowHeight + (hasInputs ? GroupLabelHeight : 0) + (hasOutputs ? GroupLabelHeight : 0) + 4;

			StringBuilder sb = new();
			sb.Append("<svg class=\"timing\" width=\"").Append(F(width)).Append("\" height=\"").Append(F(height)).Append("\" viewBox=\"0 0 ").Append(F(width)).Append(' ').Append(F(height))
				.Append("\" font-family=\"Segoe UI, Helvetica, Arial, sans-serif\" role=\"img\">\n");

			// Clock edges, behind everything else
			float top = 4, bottom = height - 4;
			foreach (int edge in edges)
			{
				float x = nameWidth + edge * stepWidth;
				sb.Append("<line class=\"edge\" x1=\"").Append(F(x)).Append("\" y1=\"").Append(F(top)).Append("\" x2=\"").Append(F(x)).Append("\" y2=\"").Append(F(bottom))
					.Append("\" stroke=\"#8fa8c8\" stroke-width=\"1\" stroke-dasharray=\"3 3\"/>\n");
			}

			float y = top;
			bool? lastGroup = null;
			foreach (Signal signal in signals)
			{
				if (lastGroup != signal.IsInput)
				{
					sb.Append("<text x=\"2\" y=\"").Append(F(y + 12)).Append("\" font-size=\"10\" font-weight=\"bold\" letter-spacing=\"1\" fill=\"#6a7a90\">").Append(signal.IsInput ? "INPUTS" : "OUTPUTS").Append("</text>\n");
					if (lastGroup != null) sb.Append("<line x1=\"0\" y1=\"").Append(F(y + 1)).Append("\" x2=\"").Append(F(width)).Append("\" y2=\"").Append(F(y + 1)).Append("\" stroke=\"#ccc\"/>\n");
					y += GroupLabelHeight;
					lastGroup = signal.IsInput;
				}

				float high = y + 7, low = y + 23, mid = y + 15;
				sb.Append("<text class=\"signame\" x=\"").Append(F(nameWidth - 8)).Append("\" y=\"").Append(F(mid)).Append("\" text-anchor=\"end\" dominant-baseline=\"middle\" font-size=\"").Append(F(FontSize)).Append("\">")
					.Append(Datasheet.StyledSvg(signal.Name)).Append("</text>\n");

				if (signal.Bits == 1) AppendWave(sb, signal, steps, nameWidth, stepWidth, high, low);
				else AppendBand(sb, signal, steps, nameWidth, stepWidth, high, low, mid);
				y += RowHeight;
			}

			sb.Append("</svg>\n");
			return sb.ToString();
		}

		static void AppendWave(StringBuilder sb, Signal signal, int steps, float left, float stepWidth, float high, float low)
		{
			StringBuilder path = new();
			float? lastY = null;
			for (int s = 0; s < steps; s++)
			{
				float x0 = left + s * stepWidth, x1 = x0 + stepWidth;
				if (signal.Unknown[s])
				{
					sb.Append("<rect x=\"").Append(F(x0)).Append("\" y=\"").Append(F(high)).Append("\" width=\"").Append(F(stepWidth)).Append("\" height=\"").Append(F(low - high)).Append("\" fill=\"#e2e2e2\"/>\n");
					lastY = null;
					continue;
				}

				float y = (signal.Values[s] & 1) != 0 ? high : low;
				if (lastY == null) path.Append('M').Append(F(x0)).Append(' ').Append(F(y));
				else if (lastY != y) path.Append(" L").Append(F(x0)).Append(' ').Append(F(y));
				path.Append(" L").Append(F(x1)).Append(' ').Append(F(y));
				lastY = y;
			}

			if (path.Length > 0) sb.Append("<path d=\"").Append(path).Append("\" fill=\"none\" stroke=\"#000\" stroke-width=\"1.6\"/>\n");
		}

		static void AppendBand(StringBuilder sb, Signal signal, int steps, float left, float stepWidth, float high, float low, float mid)
		{
			int start = 0;
			while (start < steps)
			{
				int end = start + 1;
				while (end < steps && signal.Unknown[end] == signal.Unknown[start] && (signal.Unknown[start] || signal.Values[end] == signal.Values[start])) end++;

				float x0 = left + start * stepWidth, x1 = left + end * stepWidth;
				float slant = Math.Min(3, (x1 - x0) / 4);
				sb.Append("<polygon points=\"").Append(F(x0)).Append(',').Append(F(mid)).Append(' ').Append(F(x0 + slant)).Append(',').Append(F(high)).Append(' ')
					.Append(F(x1 - slant)).Append(',').Append(F(high)).Append(' ').Append(F(x1)).Append(',').Append(F(mid)).Append(' ')
					.Append(F(x1 - slant)).Append(',').Append(F(low)).Append(' ').Append(F(x0 + slant)).Append(',').Append(F(low))
					.Append("\" fill=\"").Append(signal.Unknown[start] ? "#e2e2e2" : "#fff").Append("\" stroke=\"#000\" stroke-width=\"1.2\"/>\n");

				string text = signal.Unknown[start] ? "?" : signal.Values[start].ToString("X");
				if (Datasheet.TextWidth(text, 11) < x1 - x0 - 2 * slant - 2)
				{
					sb.Append("<text class=\"value\" x=\"").Append(F((x0 + x1) / 2)).Append("\" y=\"").Append(F(mid)).Append("\" text-anchor=\"middle\" dominant-baseline=\"middle\" font-size=\"11\" font-family=\"Consolas, 'Courier New', monospace\">")
						.Append(text).Append("</text>\n");
				}

				start = end;
			}
		}
	}
}
