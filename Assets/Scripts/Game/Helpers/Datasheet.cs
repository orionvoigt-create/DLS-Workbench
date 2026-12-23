using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using DLS.Description;
using DLS.Graphics;
using DLS.SaveSystem;
using Seb.Vis.Text.Rendering;
using UnityEngine;

namespace DLS.Game
{
	// A printable page about a chip: pinout, pin table, truth table and what's inside. Plain HTML with no scripts and no outside links.
	public static class Datasheet
	{
		static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

		public static string Write(Project project, string chipName)
		{
			ChipDescription chip = project.chipLibrary.GetChipDescription(chipName);
			string folder = SavePaths.GetDatasheetsPath(project.description.ProjectName);
			Directory.CreateDirectory(folder);
			string fileName = new(chip.Name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
			string path = Path.Combine(folder, fileName + ".html");
			File.WriteAllText(path, Html(project, chip), new UTF8Encoding(false));
			return path;
		}

		public static string Html(Project project, ChipDescription chip)
		{
			ChipLibrary library = project.chipLibrary;
			bool isBuiltin = chip.ChipType != ChipType.Custom;
			StringBuilder sb = new();

			sb.Append("<!DOCTYPE html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n");
			sb.Append("<title>").Append(Escape(Plain(chip.Name))).Append(" (datasheet)</title>\n");
			sb.Append(@"<style>
@page { size: A4; margin: 15mm; }
body { font-family: 'Segoe UI', Helvetica, Arial, sans-serif; color: #000; background: #fff; max-width: 180mm; margin: 0 auto; padding: 8mm 0; font-size: 10.5pt; }
h1 { font-size: 22pt; margin: 0 0 2pt 0; }
h2 { font-size: 12.5pt; border-bottom: 1.5px solid #000; margin: 16pt 0 6pt 0; padding-bottom: 2pt; break-after: avoid; }
.made { color: #555; font-size: 9pt; margin: 0 0 8pt 0; }
.desc { white-space: pre-wrap; margin: 6pt 0; }
table { border-collapse: collapse; margin: 4pt 0; }
th, td { border: 1px solid #999; padding: 2pt 7pt; text-align: left; vertical-align: top; }
th { background: #eee; }
tr { break-inside: avoid; }
.tt td, .tt th { text-align: center; font-family: Consolas, 'Courier New', monospace; }
.tt .first-out { border-left: 2.5px solid #000; }
.note { color: #444; font-style: italic; }
svg { display: block; margin: 8pt auto; }
</style>
</head>
<body>
");

			// ---- Header ----
			sb.Append("<h1>").Append(Styled(chip.Name)).Append("</h1>\n");
			sb.Append("<p class=\"made\">").Append(isBuiltin ? "Built-in chip" : "Custom chip").Append(" &middot; DLS Workbench ").Append(Main.ModVersion).Append(" &middot; ")
				.Append(DateTime.Now.ToString("d MMMM yyyy", Inv)).Append("</p>\n");
			if (!string.IsNullOrWhiteSpace(chip.Notes)) sb.Append("<p class=\"desc\">").Append(Escape(chip.Notes.Trim())).Append("</p>\n");

			// ---- Pinout ----
			PinoutDiagram diagram = new(chip);
			int[] order = Enumerable.Range(0, diagram.Pins.Length).OrderBy(i => diagram.PinNumbers[i]).ToArray();
			sb.Append("<h2>Pinout</h2>\n");
			AppendPinout(sb, chip, diagram);

			// ---- Pins ----
			sb.Append("<h2>Pins</h2>\n<table>\n<tr><th>Pin</th><th>Name</th><th>Type</th><th>Bits</th><th>Description</th></tr>\n");
			foreach (int i in order)
			{
				PinInstance pin = diagram.Pins[i];
				string type = pin.IsTwoWay ? "I/O" : pin.IsSourcePin ? "OUT" : "IN";
				string notes = PinLayoutHelper.GetPin(chip, i).Notes;
				sb.Append("<tr class=\"pin\"><td>").Append(diagram.PinNumbers[i]).Append("</td><td>").Append(Styled(pin.Name)).Append("</td><td>").Append(type)
					.Append("</td><td>").Append((int)pin.bitCount).Append("</td><td>").Append(string.IsNullOrWhiteSpace(notes) ? string.Empty : Escape(notes.Trim())).Append("</td></tr>\n");
			}

			sb.Append("</table>\n");

			// ---- Truth table ----
			if (!isBuiltin || chip.ChipType == ChipType.Nand)
			{
				sb.Append("<h2>Truth table</h2>\n");
				AppendTruthTable(sb, chip, library);
			}

			// ---- Inside ----
			if (!isBuiltin)
			{
				sb.Append("<h2>Inside</h2>\n");
				if (chip.SubChips.Length == 0) sb.Append("<p class=\"note\">There are no parts inside this chip.</p>\n");
				else
				{
					sb.Append("<table>\n<tr><th>Part</th><th>Count</th></tr>\n");
					foreach (IGrouping<string, SubChipDescription> group in chip.SubChips.GroupBy(s => s.Name, ChipDescription.NameComparer).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
					{
						sb.Append("<tr class=\"part\"><td>").Append(Styled(group.Key)).Append("</td><td>").Append(group.Count()).Append("</td></tr>\n");
					}

					sb.Append("</table>\n");

					Dictionary<string, int> builtinParts = CountBuiltinParts(chip, library);
					sb.Append("<p>All the way down, it is made of these built-in parts:</p>\n<table>\n<tr><th>Part</th><th>Count</th></tr>\n");
					foreach (KeyValuePair<string, int> part in builtinParts.OrderByDescending(p => p.Key == "NAND").ThenByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
					{
						sb.Append("<tr class=\"down\"><td>").Append(Styled(part.Key)).Append("</td><td>").Append(part.Value).Append("</td></tr>\n");
					}

					sb.Append("</table>\n");
				}
			}

			sb.Append("</body>\n</html>\n");
			return sb.ToString();
		}

		// ---- Truth table ----

		static void AppendTruthTable(StringBuilder sb, ChipDescription chip, ChipLibrary library)
		{
			int inputBits = chip.InputPins.Sum(p => (int)p.BitCount);
			if (chip.InputPins.Length == 0 || chip.OutputPins.Length == 0)
			{
				sb.Append("<p class=\"note\">There's no table, since the chip has no ").Append(chip.InputPins.Length == 0 ? "inputs" : "outputs").Append(".</p>\n");
				return;
			}

			if (ContainsMemory(chip, library, new HashSet<string>(ChipDescription.NameComparer)))
			{
				sb.Append("<p class=\"note\">This chip remembers: its outputs depend on what's stored.</p>\n");
				return;
			}

			if (inputBits > TruthTable.MaxInputBits)
			{
				sb.Append("<p class=\"note\">Too many inputs for a table: ").Append(inputBits).Append(" input bits would be ")
					.Append((Math.Pow(2, inputBits)).ToString("N0", Inv)).Append(" rows.</p>\n");
				return;
			}

			TruthTable.Result table = chip.ChipType == ChipType.Nand ? NandTable(chip) : TruthTable.Compute(chip, library);
			if (table.DependsOnMemory)
			{
				sb.Append("<p class=\"note\">This chip remembers: its outputs depend on what's stored.</p>\n");
				return;
			}

			sb.Append("<table class=\"tt\">\n<tr>");
			foreach (string name in table.InputNames) sb.Append("<th>").Append(Styled(name)).Append("</th>");
			for (int o = 0; o < table.OutputNames.Length; o++) sb.Append(o == 0 ? "<th class=\"first-out\">" : "<th>").Append(Styled(table.OutputNames[o])).Append("</th>");
			sb.Append("</tr>\n");

			for (int r = 0; r < table.Rows.Length; r++)
			{
				// (the first output cell's border is set on the column with CSS below, so that rows stay easy to compare as text)
				sb.Append("<tr class=\"tt\">");
				for (int i = 0; i < table.InputNames.Length; i++) sb.Append("<td>").Append(TruthTableMenu.FormatValue(table.GetInput(r, i), table.InputBits[i])).Append("</td>");
				for (int o = 0; o < table.OutputNames.Length; o++) sb.Append("<td>").Append(TruthTableMenu.FormatState(table.Rows[r][o], table.OutputBits[o])).Append("</td>");
				sb.Append("</tr>\n");
			}

			sb.Append("</table>\n");
			sb.Append("<style>.tt td:nth-child(").Append(table.InputNames.Length + 1).Append(") { border-left: 2.5px solid #000; }</style>\n");
			if (table.OutputBits.Any(b => b > 1) || table.InputBits.Any(b => b > 1)) sb.Append("<p class=\"note\">Pins with more than one bit show their value in hex. A ? means the output isn't driven.</p>\n");
		}

		static TruthTable.Result NandTable(ChipDescription chip)
		{
			TruthTable.Result table = new()
			{
				InputNames = chip.InputPins.Select(p => p.Name).ToArray(),
				InputBits = chip.InputPins.Select(p => (int)p.BitCount).ToArray(),
				OutputNames = chip.OutputPins.Select(p => p.Name).ToArray(),
				OutputBits = chip.OutputPins.Select(p => (int)p.BitCount).ToArray(),
				Rows = new ulong[4][]
			};

			for (int r = 0; r < 4; r++) table.Rows[r] = new[] { (ulong)(r == 3 ? 0 : 1) };
			return table;
		}

		// RAM, ROM and the like (at any depth): what comes out depends on what has been stored
		static bool ContainsMemory(ChipDescription chip, ChipLibrary library, HashSet<string> seen)
		{
			if (chip.ChipType is ChipType.Ram or ChipType.Rom_256x16 or ChipType.dev_Ram_8Bit) return true;
			if (chip.ChipType != ChipType.Custom || !seen.Add(chip.Name)) return false;
			foreach (SubChipDescription part in chip.SubChips)
			{
				if (library.TryGetChipDescription(part.Name, out ChipDescription desc) && ContainsMemory(desc, library, seen)) return true;
			}

			return false;
		}

		// Built-in parts at any depth (custom chips are counted by what's inside them)
		static Dictionary<string, int> CountBuiltinParts(ChipDescription chip, ChipLibrary library)
		{
			Dictionary<string, Dictionary<string, int>> memo = new(ChipDescription.NameComparer);

			Dictionary<string, int> Count(ChipDescription desc)
			{
				if (memo.TryGetValue(desc.Name, out Dictionary<string, int> known)) return known;
				Dictionary<string, int> counts = new();
				memo[desc.Name] = counts; // (in case a chip somehow contains itself)

				foreach (SubChipDescription part in desc.SubChips)
				{
					if (!library.TryGetChipDescription(part.Name, out ChipDescription partDesc)) continue;
					if (partDesc.ChipType != ChipType.Custom)
					{
						string name = partDesc.ChipType == ChipType.Nand ? "NAND" : partDesc.Name;
						counts[name] = counts.GetValueOrDefault(name) + 1;
						continue;
					}

					foreach (KeyValuePair<string, int> inner in Count(partDesc)) counts[inner.Key] = counts.GetValueOrDefault(inner.Key) + inner.Value;
				}

				return counts;
			}

			return Count(chip);
		}

		// ---- Pinout drawing ----

		static void AppendPinout(StringBuilder sb, ChipDescription chip, PinoutDiagram diagram)
		{
			Vector2 size = Vector2.Max(chip.Size, PinLayoutHelper.CalculateMinChipSize(chip));
			float scale = Mathf.Min(80, 420 / Mathf.Max(size.x, size.y));
			float margin = 0.45f * scale;
			float width = size.x * scale + margin * 2;
			float height = size.y * scale + margin * 2;
			float fontSize = Mathf.Clamp(scale * 0.14f, 7, 12);
			string F(float v) => v.ToString("0.#", Inv);
			float X(float worldX) => margin + (worldX + size.x / 2) * scale;
			float Y(float worldY) => margin + (size.y / 2 - worldY) * scale;

			sb.Append("<svg width=\"").Append(F(width)).Append("\" height=\"").Append(F(height)).Append("\" viewBox=\"0 0 ").Append(F(width)).Append(' ').Append(F(height))
				.Append("\" font-family=\"Segoe UI, Helvetica, Arial, sans-serif\">\n");
			sb.Append("<rect x=\"").Append(F(margin)).Append("\" y=\"").Append(F(margin)).Append("\" width=\"").Append(F(size.x * scale)).Append("\" height=\"").Append(F(size.y * scale))
				.Append("\" rx=\"4\" fill=\"#f4f4f4\" stroke=\"#000\" stroke-width=\"2\"/>\n");
			sb.Append("<text x=\"").Append(F(width / 2)).Append("\" y=\"").Append(F(height / 2)).Append("\" text-anchor=\"middle\" dominant-baseline=\"middle\" font-weight=\"bold\" font-size=\"")
				.Append(F(fontSize * 1.4f)).Append("\">").Append(StyledSvg(chip.Name)).Append("</text>\n");

			for (int i = 0; i < diagram.Pins.Length; i++)
			{
				PinInstance pin = diagram.Pins[i];
				Vector2 pos = pin.GetWorldPos();
				Vector2 dir = pin.ForwardDir;
				Vector2 tip = pos + dir * 0.16f;
				Vector2 number = pos + dir * 0.3f;
				Vector2 name = pos - dir * 0.08f;

				sb.Append("<line x1=\"").Append(F(X(pos.x))).Append("\" y1=\"").Append(F(Y(pos.y))).Append("\" x2=\"").Append(F(X(tip.x))).Append("\" y2=\"").Append(F(Y(tip.y)))
					.Append("\" stroke=\"#000\" stroke-width=\"").Append(F(pin.bitCount == PinBitCount.Bit1 ? 2.5f : 5)).Append("\"/>\n");

				string numberAnchor = dir.x < -0.5f ? "end" : dir.x > 0.5f ? "start" : "middle";
				sb.Append("<text x=\"").Append(F(X(number.x))).Append("\" y=\"").Append(F(Y(number.y))).Append("\" text-anchor=\"").Append(numberAnchor)
					.Append("\" dominant-baseline=\"middle\" fill=\"#555\" font-size=\"").Append(F(fontSize * 0.85f)).Append("\">").Append(diagram.PinNumbers[i]).Append("</text>\n");

				bool vertical = Mathf.Abs(dir.y) > 0.5f;
				string nameAnchor = vertical ? (dir.y > 0 ? "end" : "start") : (dir.x < 0 ? "start" : "end");
				sb.Append("<text x=\"").Append(F(X(name.x))).Append("\" y=\"").Append(F(Y(name.y))).Append("\" text-anchor=\"").Append(nameAnchor).Append("\" dominant-baseline=\"middle\" font-size=\"").Append(F(fontSize));
				if (vertical) sb.Append("\" transform=\"rotate(-90 ").Append(F(X(name.x))).Append(' ').Append(F(Y(name.y))).Append(')');
				sb.Append("\">").Append(StyledSvg(pin.Name)).Append("</text>\n");
			}

			sb.Append("</svg>\n");
		}

		// ---- Text ----

		static string Plain(string text) => new(text.Select(c => StyledChar.Parse(c, out _)).ToArray());

		public static string Escape(string text) => text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

		// Bars become a line over the letters, and small numbers are written small
		public static string Styled(string text) => StyledText(text, false);
		static string StyledSvg(string text) => StyledText(text, true);

		static string StyledText(string text, bool svg)
		{
			StringBuilder sb = new();
			int i = 0;
			while (i < text.Length)
			{
				StyledChar.Parse(text[i], out CharStyle style);
				StringBuilder run = new();
				while (i < text.Length)
				{
					char plain = StyledChar.Parse(text[i], out CharStyle s);
					if (s != style) break;
					run.Append(plain);
					i++;
				}

				string part = Escape(run.ToString());
				bool bar = (style & CharStyle.Bar) != 0;
				bool sub = (style & CharStyle.Subscript) != 0;
				bool sup = (style & CharStyle.Superscript) != 0;
				if (svg)
				{
					if (sub || sup) part = $"<tspan baseline-shift=\"{(sub ? "sub" : "super")}\" font-size=\"70%\">{part}</tspan>";
					if (bar) part = $"<tspan style=\"text-decoration:overline\">{part}</tspan>";
				}
				else
				{
					if (sub) part = $"<sub>{part}</sub>";
					if (sup) part = $"<sup>{part}</sup>";
					if (bar) part = $"<span style=\"text-decoration:overline\">{part}</span>";
				}

				sb.Append(part);
			}

			return sb.ToString();
		}
	}
}
