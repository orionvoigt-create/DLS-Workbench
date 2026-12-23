using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using DLS.Description;
using DLS.Graphics;
using DLS.SaveSystem;
using DLS.Simulation;
using Seb.Vis.Text.Rendering;
using UnityEngine;

namespace DLS.Game
{
	// A printable page about a chip, laid out like the datasheet of a real one: what it is, its features, a pinout, a table of the pins,
	// how it works (a truth table, or a timing diagram for chips that remember), what's inside, which chips use it, and its versions.
	// Plain HTML with no scripts and no outside links.
	public static class Datasheet
	{
		static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
		static readonly Regex NumberedName = new(@"^([A-Z]+)(\d+)$");

		const int FullTableMaxBits = 5; // bigger tables are shown as examples (TRUTH TABLE in the library has them all)
		const int ExampleRows = 16;
		const int RunCycles = 10;
		const int MaxRecordingColumns = 24;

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

		public static string Html(Project project, ChipDescription chip) => new Sheet(project, chip).Build();

		// ---- One pin, as drawn and listed ----

		class PinInfo
		{
			public int Number;
			public string Name;
			public string Type; // IN, OUT or I/O
			public int Bits;
			public string Notes;
			public bool IsInput;
			public PinSide Side;
			public float Along; // position along its side (world units, from the centre of the chip)
			public string Base; // D for D7 (null if the name isn't a letter and a number)
			public int Bit = -1;
			public bool Barred;
		}

		// A column of a table or a row of a timing diagram: one pin, or several 1-bit pins that make up a bigger number (highest bit first)
		class Column
		{
			public string Label; // (with styled letters, not yet HTML)
			public int[] Pins; // indexes into the chip's input or output pins
			public int Bits;
		}

		class Sheet
		{
			readonly Project project;
			readonly ChipLibrary library;
			readonly ChipDescription chip;
			readonly bool isBuiltin;
			readonly List<PinInfo> pins = new();
			readonly StringBuilder sb = new();
			readonly string summary;

			bool? remembers;
			TruthTable.Result table;

			public Sheet(Project project, ChipDescription chip)
			{
				this.project = project;
				library = project.chipLibrary;
				this.chip = chip;
				isBuiltin = chip.ChipType != ChipType.Custom;
				summary = FirstSentence(chip.Notes) ?? BuiltinSummary(chip);

				PinoutDiagram diagram = new(chip);
				for (int i = 0; i < diagram.Pins.Length; i++)
				{
					PinInstance pin = diagram.Pins[i];
					PinDescription desc = FindPin(pin.Address.PinID, out bool isInput);
					string plain = PinDescriber.Plain(pin.Name);
					Match m = NumberedName.Match(plain);
					Vector2 dir = pin.ForwardDir;
					Vector2 pos = pin.GetWorldPos();
					pins.Add(new PinInfo
					{
						Number = diagram.PinNumbers[i], Name = pin.Name, Type = pin.IsTwoWay ? "I/O" : pin.IsSourcePin ? "OUT" : "IN", Bits = (int)pin.bitCount,
						Notes = string.IsNullOrWhiteSpace(desc.Notes) ? null : desc.Notes.Trim(), IsInput = isInput,
						Side = dir.x < -0.5f ? PinSide.Left : dir.x > 0.5f ? PinSide.Right : dir.y > 0.5f ? PinSide.Top : PinSide.Bottom,
						Along = Mathf.Abs(dir.x) > 0.5f ? pos.y : pos.x,
						Base = m.Success ? m.Groups[1].Value : null, Bit = m.Success ? int.Parse(m.Groups[2].Value) : -1, Barred = PinDescriber.IsBarred(pin.Name)
					});
				}
			}

			PinDescription FindPin(int id, out bool isInput)
			{
				isInput = true;
				foreach (PinDescription p in chip.InputPins) if (p.ID == id) return p;
				isInput = false;
				foreach (PinDescription p in chip.OutputPins) if (p.ID == id) return p;
				return default;
			}

			public string Build()
			{
				AppendHead();
				AppendHeader();
				Safely("features", "Features", AppendFeatures);
				Safely("pinout", "Pinout", AppendPinout);
				Safely("pins", "Pins", AppendPinTable);
				Safely("how", "How it works", AppendHowItWorks);
				Safely("inside", "Inside", AppendInside);
				Safely("used", "Used in", AppendUsedIn);
				Safely("versions", "Versions", AppendVersions);
				sb.Append("<footer>Made with DLS Workbench ").Append(Main.ModVersion).Append(" on ").Append(DateTime.Now.ToString("d MMMM yyyy", Inv))
					.Append(", for Digital Logic Sim by Sebastian Lague.</footer>\n</div>\n</body>\n</html>\n");
				return sb.ToString();
			}

			// ---- Page ----

			void AppendHead()
			{
				sb.Append("<!DOCTYPE html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n");
				sb.Append("<title>").Append(Escape(Plain(chip.Name))).Append(" (datasheet)</title>\n");
				sb.Append(@"<style>
@page { size: A4; margin: 15mm 15mm 17mm 15mm; @bottom-right { content: ""Page "" counter(page) "" of "" counter(pages); font: 8pt 'Segoe UI', Helvetica, Arial, sans-serif; color: #666; } }
:root { --accent: #1d3f6e; --rule: #b9c4d3; --soft: #eef2f7; }
html { background: #d9dde3; }
body { margin: 0; padding: 12mm 0; font-family: 'Segoe UI', Helvetica, Arial, sans-serif; color: #111; font-size: 10.5pt; line-height: 1.4; }
.page { box-sizing: border-box; background: #fff; max-width: 210mm; margin: 0 auto; padding: 14mm 15mm; box-shadow: 0 1px 6px rgba(0,0,0,.25); }
@media screen and (max-width: 820px) { body { padding: 0; } .page { padding: 6mm; box-shadow: none; } ul.features, .chips { columns: 1; } }
header { border-bottom: 3px solid var(--accent); padding-bottom: 8pt; margin-bottom: 4pt; }
.brand { display: flex; justify-content: space-between; color: var(--accent); font-size: 8.5pt; font-weight: 600; letter-spacing: .08em; text-transform: uppercase; }
h1 { font-size: 24pt; margin: 4pt 0 2pt 0; line-height: 1.15; }
.summary { font-size: 12pt; margin: 0 0 4pt 0; color: #222; }
.made { color: #555; font-size: 8.5pt; margin: 0; }
h2 { font-size: 11.5pt; color: var(--accent); text-transform: uppercase; letter-spacing: .06em; border-bottom: 1px solid var(--rule); margin: 16pt 0 6pt 0; padding-bottom: 2pt; break-after: avoid; page-break-after: avoid; }
section { break-inside: avoid; page-break-inside: avoid; }
section.long { break-inside: auto; page-break-inside: auto; }
ul.features { columns: 2; column-gap: 10mm; margin: 0; padding-left: 14pt; }
ul.features li { break-inside: avoid; margin-bottom: 2pt; }
.desc { white-space: pre-wrap; margin: 4pt 0 8pt 0; }
table { border-collapse: collapse; margin: 4pt 0; }
thead { display: table-header-group; }
th, td { border: 1px solid var(--rule); padding: 2pt 7pt; text-align: left; vertical-align: top; }
th { background: var(--soft); font-weight: 600; }
tr { break-inside: avoid; page-break-inside: avoid; }
table.pins { width: 100%; }
table.pins td:nth-child(1), table.pins td:nth-child(3), table.pins td:nth-child(4) { white-space: nowrap; }
.tt td, .tt th { text-align: center; font-family: Consolas, 'Courier New', monospace; }
.note { color: #444; font-style: italic; }
.source { color: #444; font-size: 9pt; margin: 2pt 0 6pt 0; }
figure { margin: 6pt 0; text-align: center; break-inside: avoid; page-break-inside: avoid; }
figcaption { color: #555; font-size: 8.5pt; margin-top: 2pt; }
svg { max-width: 100%; height: auto; }
.chips { columns: 2; column-gap: 10mm; margin: 0; padding-left: 14pt; }
footer { margin-top: 18pt; padding-top: 4pt; border-top: 1px solid var(--rule); color: #666; font-size: 8pt; }
@media print { html { background: none; } body { padding: 0; } .page { box-shadow: none; padding: 0; max-width: none; } }
</style>
</head>
<body>
<div class=""page"">
");
			}

			void AppendHeader()
			{
				sb.Append("<header>\n<div class=\"brand\"><span>Datasheet</span><span>").Append(isBuiltin ? "Built-in chip" : "Custom chip").Append("</span></div>\n");
				sb.Append("<h1>").Append(Styled(chip.Name)).Append("</h1>\n");
				if (summary != null) sb.Append("<p class=\"summary\">").Append(Escape(summary)).Append("</p>\n");
				sb.Append("<p class=\"made\">").Append(isBuiltin ? "Built-in chip" : "Custom chip").Append(" &middot; DLS Workbench ").Append(Main.ModVersion).Append(" &middot; ")
					.Append(DateTime.Now.ToString("d MMMM yyyy", Inv)).Append("</p>\n</header>\n");
			}

			void Heading(string id, string text, bool longSection = false) => sb.Append(longSection ? "<section class=\"long\">" : "<section>").Append("<h2 id=\"").Append(id).Append("\">").Append(text).Append("</h2>\n");
			void EndSection() => sb.Append("</section>\n");

			// A section that can't be made (for example, a part inside the chip is missing from the library, so it can't be run)
			// is left out with a note, and the rest of the page is still made
			void Safely(string id, string title, Action append)
			{
				int start = sb.Length;
				try { append(); }
				catch (Exception e)
				{
					sb.Length = start;
					UnityEngine.Debug.Log($"Datasheet of {chip.Name}: {title} left out: {e}");
					Heading(id, title);
					Note("This part of the page couldn't be made: the simulator couldn't run the chip by itself (" + e.Message + "). The rest of the page is as usual.");
					EndSection();
				}
			}

			// ---- Features ----

			void AppendFeatures()
			{
				Heading("features", "Features");
				List<string> items = new();
				int ins = pins.Count(p => p.Type == "IN"), outs = pins.Count(p => p.Type == "OUT"), twoWay = pins.Count(p => p.Type == "I/O");
				string pinText = pins.Count == 0 ? "No pins" : $"{Count(ins, "input")} and {Count(outs, "output")}" + (twoWay > 0 ? $", and {Count(twoWay, "two-way pin")}" : "") + $" ({Count(pins.Count, "pin")} in all)";
				items.Add(Escape(pinText));

				List<(string label, int bits)> buses = BusGroups(pins.OrderBy(p => p.IsInput ? 0 : 1).ThenBy(p => p.Number).ToList());
				List<PinInfo> wide = pins.Where(p => p.Bits > 1).ToList();
				if (buses.Count > 0) items.Add("Buses: " + string.Join(", ", buses.Select(b => b.label + $" ({b.bits} bits)")));
				if (wide.Count > 0) items.Add("Wide pins: " + string.Join(", ", wide.Select(p => Styled(p.Name) + $" ({p.Bits} bits)")));

				if (!isBuiltin || chip.ChipType == ChipType.Nand)
				{
					bool mem = Remembers();
					items.Add(mem ? "Remembers: what comes out depends on what came before" : "Doesn't remember: the same inputs always give the same outputs");
				}

				List<PinInfo> clocks = pins.Where(p => p.IsInput && IsClockName(PinDescriber.Plain(p.Name))).ToList();
				if (clocks.Count > 0) items.Add("Clock input: " + string.Join(", ", clocks.Select(p => Styled(p.Name))));
				List<PinInfo> barred = pins.Where(p => p.Barred).ToList();
				if (barred.Count > 0) items.Add("Works while off (a bar over the name): " + string.Join(", ", barred.Select(p => Styled(p.Name))));

				if (!isBuiltin)
				{
					Dictionary<string, int> parts = CountBuiltinParts(chip, library);
					if (parts.Count > 0)
					{
						List<string> made = parts.OrderByDescending(p => p.Key == "NAND").ThenByDescending(p => p.Value).Select(p => p.Key == "NAND" ? Count(p.Value, "NAND gate") : $"{p.Value:N0} &times; " + Styled(p.Key)).ToList();
						items.Add("Made of " + JoinAnd(made) + ", all the way down");
					}
				}
				else items.Add("Built into the simulator");

				if (chip.SelfTest != null)
				{
					bool isRecording = chip.SelfTest.Kind == "recording";
					int lines = string.IsNullOrEmpty(chip.SelfTest.Data) ? 0 : chip.SelfTest.Data.Count(c => c == '\n') + 1;
					SelfTest.State state = SelfTest.Status(chip.Name);
					string check = state switch
					{
						SelfTest.State.Passed => "and it still gives them",
						SelfTest.State.Failed => "but it no longer gives them: " + Escape(SelfTest.Difference(chip.Name) ?? ""),
						_ => "(not checked yet)"
					};
					items.Add($"Saved answers ({(isRecording ? $"a recording of {lines:N0} steps" : $"{lines:N0} combinations")}), {check}");
				}

				int version = ChipVersions.VersionNumber(chip);
				if (version > 0) items.Add($"Version {version} of " + Styled(chip.VersionOf));
				int users = library.allChips.Count(c => c.ChipType == ChipType.Custom && c.SubChips.Any(s => ChipDescription.NameMatch(s.Name, chip.Name)));
				if (users > 0) items.Add($"Used in {Count(users, "other chip")}");

				sb.Append("<ul class=\"features\">\n");
				foreach (string item in items) sb.Append("<li>").Append(item).Append("</li>\n");
				sb.Append("</ul>\n");
				EndSection();
			}

			// ---- Pinout drawing ----

			void AppendPinout()
			{
				Heading("pinout", "Pinout");
				if (pins.Count == 0)
				{
					sb.Append("<p class=\"note\">This chip has no pins.</p>\n");
					EndSection();
					return;
				}

				const float pitch = 24, nameFont = 13, numberFont = 10, titleFont = 15, pinLength = 26, pad = 8;

				// Slots along each side, keeping the gaps that the chip has between its pins
				float[] gaps = pins.GroupBy(p => p.Side).SelectMany(g => g.Select(p => p.Along).OrderBy(a => a).Zip(g.Select(p => p.Along).OrderBy(a => a).Skip(1), (a, b) => b - a)).Where(d => d > 0.0001f).ToArray();
				float gap = gaps.Length > 0 ? gaps.Min() : 1;
				Dictionary<PinInfo, float> slot = new();
				foreach (IGrouping<PinSide, PinInfo> side in pins.GroupBy(p => p.Side))
				{
					// (where the chip's own spacing would make a side very long, the pins are spaced evenly instead)
					List<PinInfo> along = side.OrderBy(p => p.Along).ToList();
					bool even = (along.Last().Along - along.First().Along) / gap > along.Count * 4;
					float centre = even ? (along.Count - 1) / 2f : 0;
					for (int i = 0; i < along.Count; i++) slot[along[i]] = even ? i - centre : along[i].Along / gap;
				}

				float NameWidth(PinInfo p) => TextWidth(p.Name, nameFont) + (p.Bits > 1 ? TextWidth($" [{p.Bits}]", nameFont * 0.75f) : 0);
				float SideNames(PinSide side) => pins.Where(p => p.Side == side).Select(NameWidth).DefaultIfEmpty(0).Max();
				float MaxSlot(params PinSide[] sides) => pins.Where(p => sides.Contains(p.Side)).Select(p => Math.Abs(slot[p])).DefaultIfEmpty(-1).Max();

				float titleWidth = TextWidth(chip.Name, titleFont) * 1.08f;
				float bodyWidth = Mathf.Max(6 * pitch, 2 * (MaxSlot(PinSide.Top, PinSide.Bottom) + 1) * pitch, SideNames(PinSide.Left) + SideNames(PinSide.Right) + titleWidth + 4 * pad);
				float bodyHeight = Mathf.Max(3 * pitch, 2 * (MaxSlot(PinSide.Left, PinSide.Right) + 1) * pitch, SideNames(PinSide.Top) + SideNames(PinSide.Bottom) + titleFont + 4 * pad);

				// Buses get a bracket and one label outside the pin numbers
				List<(PinSide side, List<PinInfo> members)> buses = new();
				foreach (IGrouping<PinSide, PinInfo> side in pins.GroupBy(p => p.Side))
				{
					List<PinInfo> along = side.OrderBy(p => p.Side is PinSide.Left or PinSide.Right ? -slot[p] : slot[p]).ToList();
					foreach (List<PinInfo> run in ConsecutiveBits(along)) buses.Add((side.Key, run));
				}

				string BusLabel(List<PinInfo> run) => run.First().Bit < run.Last().Bit ? Styled(run.First().Name, true) + "–" + Styled(run.Last().Name, true) : Styled(run.Last().Name, true) + "–" + Styled(run.First().Name, true);
				float BusLabelWidth(List<PinInfo> run) => TextWidth(run.First().Name, nameFont) * 2 + 12;
				float Outside(PinSide side, bool horizontal)
				{
					List<(PinSide side, List<PinInfo> members)> mine = buses.Where(b => b.side == side).ToList();
					if (!pins.Any(p => p.Side == side)) return pad;
					float busSpace = mine.Count == 0 ? 0 : 10 + (horizontal ? mine.Max(b => BusLabelWidth(b.members)) : nameFont + 6);
					return pinLength + busSpace + pad;
				}

				float left = Outside(PinSide.Left, true), right = Outside(PinSide.Right, true), top = Outside(PinSide.Top, false) + titleFont * 0, bottom = Outside(PinSide.Bottom, false);
				float width = left + bodyWidth + right, height = top + bodyHeight + bottom;
				float cx = left + bodyWidth / 2, cy = top + bodyHeight / 2;
				float bodyLeft = left, bodyRight = left + bodyWidth, bodyTop = top, bodyBottom = top + bodyHeight;

				Vector2 Where(PinInfo p) => p.Side switch
				{
					PinSide.Left => new Vector2(bodyLeft, cy - slot[p] * pitch),
					PinSide.Right => new Vector2(bodyRight, cy - slot[p] * pitch),
					PinSide.Top => new Vector2(cx + slot[p] * pitch, bodyTop),
					_ => new Vector2(cx + slot[p] * pitch, bodyBottom)
				};
				Vector2 Out(PinSide side) => side switch { PinSide.Left => Vector2.left, PinSide.Right => Vector2.right, PinSide.Top => Vector2.down, _ => Vector2.up }; // (y goes down in SVG)

				sb.Append("<figure>\n<svg class=\"pinout\" width=\"").Append(F(width)).Append("\" height=\"").Append(F(height)).Append("\" viewBox=\"0 0 ").Append(F(width)).Append(' ').Append(F(height))
					.Append("\" font-family=\"Segoe UI, Helvetica, Arial, sans-serif\" role=\"img\">\n");
				sb.Append("<rect x=\"").Append(F(bodyLeft)).Append("\" y=\"").Append(F(bodyTop)).Append("\" width=\"").Append(F(bodyWidth)).Append("\" height=\"").Append(F(bodyHeight))
					.Append("\" rx=\"5\" fill=\"#f3f5f8\" stroke=\"#000\" stroke-width=\"2\"/>\n");
				sb.Append("<text class=\"title\" x=\"").Append(F(cx)).Append("\" y=\"").Append(F(cy)).Append("\" text-anchor=\"middle\" dominant-baseline=\"middle\" font-weight=\"bold\" font-size=\"")
					.Append(F(titleFont)).Append("\">").Append(StyledSvg(chip.Name)).Append("</text>\n");

				foreach (PinInfo p in pins.OrderBy(p => p.Number))
				{
					Vector2 at = Where(p), dir = Out(p.Side), tip = at + dir * pinLength;
					bool vertical = p.Side is PinSide.Top or PinSide.Bottom;
					sb.Append("<line x1=\"").Append(F(at.x)).Append("\" y1=\"").Append(F(at.y)).Append("\" x2=\"").Append(F(tip.x)).Append("\" y2=\"").Append(F(tip.y))
						.Append("\" stroke=\"#000\" stroke-width=\"").Append(p.Bits > 1 ? "4.5" : "2").Append("\"/>\n");

					// Number: outside, on the far side of the line from the next pin's
					Vector2 numberAt = vertical ? at + dir * 9 + new Vector2(4, 0) : at + dir * 4 + new Vector2(0, -5);
					string numberAnchor = vertical ? "start" : p.Side == PinSide.Left ? "end" : "start";
					sb.Append("<text class=\"number\" x=\"").Append(F(numberAt.x)).Append("\" y=\"").Append(F(numberAt.y)).Append("\" text-anchor=\"").Append(numberAnchor)
						.Append("\" fill=\"#555\" font-size=\"").Append(F(numberFont)).Append("\">").Append(p.Number).Append("</text>\n");

					// Name: inside, next to the pin
					Vector2 nameAt = at - dir * 6;
					string nameAnchor = vertical ? (p.Side == PinSide.Top ? "end" : "start") : (p.Side == PinSide.Left ? "start" : "end");
					sb.Append("<text class=\"name\" x=\"").Append(F(nameAt.x)).Append("\" y=\"").Append(F(nameAt.y)).Append("\" text-anchor=\"").Append(nameAnchor).Append("\" dominant-baseline=\"middle\" font-size=\"").Append(F(nameFont));
					if (vertical) sb.Append("\" transform=\"rotate(-90 ").Append(F(nameAt.x)).Append(' ').Append(F(nameAt.y)).Append(')');
					sb.Append("\">").Append(StyledSvg(p.Name));
					if (p.Bits > 1) sb.Append("<tspan fill=\"#666\" font-size=\"75%\"> [").Append(p.Bits).Append("]</tspan>");
					sb.Append("</text>\n");
				}

				foreach ((PinSide side, List<PinInfo> members) in buses)
				{
					Vector2 a = Where(members.First()), b = Where(members.Last()), dir = Out(side);
					float reach = pinLength + 6;
					Vector2 a2 = a + dir * reach, b2 = b + dir * reach;
					sb.Append("<path class=\"bus\" d=\"M").Append(F(a2.x - dir.x * 4)).Append(' ').Append(F(a2.y - dir.y * 4)).Append(" L").Append(F(a2.x)).Append(' ').Append(F(a2.y))
						.Append(" L").Append(F(b2.x)).Append(' ').Append(F(b2.y)).Append(" L").Append(F(b2.x - dir.x * 4)).Append(' ').Append(F(b2.y - dir.y * 4)).Append("\" fill=\"none\" stroke=\"#1d3f6e\" stroke-width=\"1.5\"/>\n");
					Vector2 mid = (a2 + b2) / 2 + dir * 6;
					string anchor = side == PinSide.Left ? "end" : side == PinSide.Right ? "start" : "middle";
					float dy = side == PinSide.Top ? -4 : side == PinSide.Bottom ? nameFont : 0;
					sb.Append("<text class=\"buslabel\" x=\"").Append(F(mid.x)).Append("\" y=\"").Append(F(mid.y + dy)).Append("\" text-anchor=\"").Append(anchor)
						.Append("\" dominant-baseline=\"middle\" fill=\"#1d3f6e\" font-weight=\"600\" font-size=\"").Append(F(nameFont - 1)).Append("\">").Append(BusLabel(members)).Append("</text>\n");
				}

				sb.Append("</svg>\n<figcaption>Pins are numbered as on the chip in the simulator.");
				if (pins.Any(p => p.Barred)) sb.Append(" A bar over a name means the pin does its job while it's off.");
				if (pins.Any(p => p.Bits > 1)) sb.Append(" [8] is a pin that carries 8 bits at once.");
				if (buses.Count > 0) sb.Append(" A bracket marks the pins of one number.");
				sb.Append("</figcaption>\n</figure>\n");
				EndSection();
			}

			// ---- Pin table ----

			void AppendPinTable()
			{
				Heading("pins", "Pins", true);
				if (pins.Count == 0)
				{
					sb.Append("<p class=\"note\">This chip has no pins.</p>\n");
					EndSection();
					return;
				}

				sb.Append("<table class=\"pins\">\n<thead><tr><th>Pin</th><th>Name</th><th>Type</th><th>Bits</th><th>Description</th></tr></thead>\n<tbody>\n");
				List<PinInfo> byNumber = pins.OrderBy(p => p.Number).ToList();
				for (int i = 0; i < byNumber.Count;)
				{
					List<PinInfo> run = ConsecutiveBits(byNumber.Skip(i).ToList()).FirstOrDefault(r => r.First() == byNumber[i]);
					string groupNotes = run == null ? null : GroupNotes(run);
					if (run != null && groupNotes != null)
					{
						sb.Append("<tr class=\"pin bus\"><td>").Append(NumberList(run.Select(p => p.Number).ToList())).Append("</td><td>").Append(Styled(run.First().Name)).Append("–").Append(Styled(run.Last().Name))
							.Append("</td><td>").Append(run[0].Type).Append("</td><td>1 each</td><td>").Append(Escape(groupNotes)).Append("</td></tr>\n");
						i += run.Count;
						continue;
					}

					PinInfo p = byNumber[i];
					sb.Append("<tr class=\"pin\"><td>").Append(p.Number).Append("</td><td>").Append(Styled(p.Name)).Append("</td><td>").Append(p.Type)
						.Append("</td><td>").Append(p.Bits).Append("</td><td>").Append(p.Notes == null ? string.Empty : Escape(p.Notes)).Append("</td></tr>\n");
					i++;
				}

				sb.Append("</tbody>\n</table>\n");
				if (pins.Any(p => p.Notes == null) && !isBuiltin) sb.Append("<p class=\"note\">To describe a pin, right-click it inside the chip and choose Description, or select it on the chip's page in the library.</p>\n");
				EndSection();
			}

			// A run of pins that are the bits of one number, with one description for all of them (null if their descriptions say different things)
			static string GroupNotes(List<PinInfo> run)
			{
				if (run.All(p => p.Notes == null)) return string.Empty;
				if (run.Any(p => p.Notes == null)) return null;
				string[] cores = run.Select(p => Regex.Replace(Regex.Replace(p.Notes, @"^Bit \d+ of ", ""), @" \(the (lowest|highest)\)$", "")).Distinct().ToArray();
				if (cores.Length != 1 || cores[0] == run[0].Notes) return null;
				string lowest = Plain(run.OrderBy(p => p.Bit).First().Name);
				return char.ToUpperInvariant(cores[0][0]) + cores[0].Substring(1) + $", {run.Count} bits ({lowest} is the lowest)";
			}

			static string NumberList(List<int> numbers)
			{
				bool up = numbers.Zip(numbers.Skip(1), (a, b) => b == a + 1).All(x => x);
				bool down = numbers.Zip(numbers.Skip(1), (a, b) => b == a - 1).All(x => x);
				if (numbers.Count > 2 && (up || down)) return numbers.First() + "–" + numbers.Last();
				return string.Join(", ", numbers);
			}

			// ---- How it works ----

			void AppendHowItWorks()
			{
				Heading("how", "How it works", true);
				// (the first sentence is at the top already)
				string notes = chip.Notes?.Trim() ?? string.Empty;
				if (summary != null && notes.StartsWith(summary)) notes = notes.Substring(summary.Length).Trim();
				if (notes.Length > 0) sb.Append("<p class=\"desc\">").Append(Escape(notes)).Append("</p>\n");

				int inputBits = chip.InputPins.Sum(p => (int)p.BitCount);
				if (isBuiltin && chip.ChipType != ChipType.Nand) Note("This is a built-in part of the simulator. Its pins are above, and the help (? in the menu) says how to use it.");
				else if (chip.OutputPins.Length == 0) Note("It has no outputs, so there's no table or timing diagram.");
				else if (chip.InputPins.Length == 0) Note("It has no inputs, so there's no table or timing diagram.");
				else if (!Remembers())
				{
					if (inputBits <= FullTableMaxBits) AppendTruthTable();
					else AppendExamples(inputBits);
				}
				else if (!AppendRecording() && !AppendRun())
				{
					Note("It remembers, so a table can't show what it does, and it has no pin named CLK (or EN) to run it with. To show a timing diagram here, open the chip, RECORD its inputs while you run it, and choose SAVE ANSWERS on its page in the library.");
				}

				EndSection();
			}

			void Note(string text) => sb.Append("<p class=\"note\">").Append(Escape(text)).Append("</p>\n");

			bool Remembers()
			{
				if (remembers != null) return remembers.Value;
				if (chip.ChipType == ChipType.Nand) return (remembers = false).Value;
				if (isBuiltin || chip.InputPins.Length == 0 || chip.OutputPins.Length == 0) return (remembers = ContainsMemory(chip, library, new HashSet<string>(ChipDescription.NameComparer))).Value;
				if (ContainsMemory(chip, library, new HashSet<string>(ChipDescription.NameComparer))) return (remembers = true).Value;

				int inputBits = chip.InputPins.Sum(p => (int)p.BitCount);
				if (inputBits <= TruthTable.MaxInputBits)
				{
					table = TruthTable.Compute(chip, library);
					return (remembers = table.DependsOnMemory).Value;
				}

				// Too many inputs for every combination: try a selection forwards and backwards, as SAVE ANSWERS does
				List<ulong[]> rows = SampleRows(64);
				ulong[][] forwards = SelfTest.Run(chip, library, rows);
				ulong[][] backwards = SelfTest.Run(chip, library, rows.AsEnumerable().Reverse().ToList()).Reverse().ToArray();
				return (remembers = Enumerable.Range(0, rows.Count).Any(i => !forwards[i].SequenceEqual(backwards[i]))).Value;
			}

			void AppendTruthTable()
			{
				TruthTable.Result t = chip.ChipType == ChipType.Nand ? NandTable(chip) : table ?? TruthTable.Compute(chip, library);
				sb.Append("<table class=\"tt\">\n<thead><tr>");
				foreach (string name in t.InputNames) sb.Append("<th>").Append(Styled(name)).Append("</th>");
				for (int o = 0; o < t.OutputNames.Length; o++) sb.Append("<th>").Append(Styled(t.OutputNames[o])).Append("</th>");
				sb.Append("</tr></thead>\n<tbody>\n");

				for (int r = 0; r < t.Rows.Length; r++)
				{
					sb.Append("<tr class=\"tt\">");
					for (int i = 0; i < t.InputNames.Length; i++) sb.Append("<td>").Append(TruthTableMenu.FormatValue(t.GetInput(r, i), t.InputBits[i])).Append("</td>");
					for (int o = 0; o < t.OutputNames.Length; o++) sb.Append("<td>").Append(TruthTableMenu.FormatState(t.Rows[r][o], t.OutputBits[o])).Append("</td>");
					sb.Append("</tr>\n");
				}

				sb.Append("</tbody>\n</table>\n");
				sb.Append("<style>.tt td:nth-child(").Append(t.InputNames.Length + 1).Append("), .tt th:nth-child(").Append(t.InputNames.Length + 1).Append(") { border-left: 2.5px solid #000; }</style>\n");
				sb.Append("<p class=\"source\">Every combination of the inputs, worked out by running the chip.");
				if (t.OutputBits.Any(b => b > 1) || t.InputBits.Any(b => b > 1)) sb.Append(" Pins with more than one bit show their value in hex.");
				sb.Append(" A ? means the output isn't driven.</p>\n");
			}

			// Some rows of a table that would be too long to print
			void AppendExamples(int inputBits)
			{
				List<Column> ins = Columns(chip.InputPins), outs = Columns(chip.OutputPins);
				List<ulong[]> rows = SampleRows(ExampleRows).OrderBy(r => string.Join(",", ins.Select(c => ColumnValue(c, r).ToString("X16")))).ToList();
				ulong[][] results = SelfTest.Run(chip, library, rows);

				sb.Append("<table class=\"tt\">\n<thead><tr>");
				foreach (Column c in ins) sb.Append("<th>").Append(Styled(c.Label)).Append("</th>");
				foreach (Column c in outs) sb.Append("<th>").Append(Styled(c.Label)).Append("</th>");
				sb.Append("</tr></thead>\n<tbody>\n");
				for (int r = 0; r < rows.Count; r++)
				{
					sb.Append("<tr class=\"tt\">");
					foreach (Column c in ins) sb.Append("<td>").Append(TruthTableMenu.FormatValue(ColumnValue(c, rows[r]), c.Bits)).Append("</td>");
					foreach (Column c in outs) sb.Append("<td>").Append(FormatColumnState(c, results[r])).Append("</td>");
					sb.Append("</tr>\n");
				}

				sb.Append("</tbody>\n</table>\n");
				sb.Append("<style>.tt td:nth-child(").Append(ins.Count + 1).Append("), .tt th:nth-child(").Append(ins.Count + 1).Append(") { border-left: 2.5px solid #000; }</style>\n");
				string all = Math.Pow(2, inputBits).ToString("N0", Inv);
				sb.Append("<p class=\"source\">Some examples, worked out by running the chip: with ").Append(inputBits).Append(" input bits, the full table would have ").Append(all).Append(" rows");
				sb.Append(inputBits <= TruthTable.MaxInputBits ? " (TRUTH TABLE in the library shows them all)." : ".");
				if (ins.Concat(outs).Any(c => c.Bits > 1)) sb.Append(" Numbers made of several pins, and pins with more than one bit, are in hex.");
				sb.Append("</p>\n");
			}

			// From the answers saved with a recording, if there are any and the pins haven't changed since
			bool AppendRecording()
			{
				SelfTestDescription answers = chip.SelfTest;
				if (answers == null || answers.Kind != "recording" || string.IsNullOrEmpty(answers.Data)) return false;
				int[] inputOrder = answers.InputIDs.Select(id => Array.FindIndex(chip.InputPins, p => p.ID == id)).ToArray();
				int[] outputOrder = answers.OutputIDs.Select(id => Array.FindIndex(chip.OutputPins, p => p.ID == id)).ToArray();
				if (inputOrder.Contains(-1) || outputOrder.Contains(-1) || inputOrder.Length != chip.InputPins.Length) return false;

				List<ulong[]> inputs = new(), outputs = new();
				string[] lines = answers.Data.Split('\n');
				foreach (string line in lines)
				{
					string[] halves = line.Split('|');
					if (halves.Length != 2) continue;
					string[] inTexts = halves[0].Split(','), outTexts = halves[1].Split(',');
					ulong[] ins = new ulong[chip.InputPins.Length], outs = new ulong[chip.OutputPins.Length];
					for (int i = 0; i < inputOrder.Length && i < inTexts.Length; i++) ulong.TryParse(inTexts[i], NumberStyles.HexNumber, Inv, out ins[inputOrder[i]]);
					for (int o = 0; o < outputOrder.Length && o < outTexts.Length; o++)
					{
						int bits = (int)chip.OutputPins[outputOrder[o]].BitCount;
						outs[outputOrder[o]] = outTexts[o] == "?" ? PinState.GetBitMask(bits) * (1ul << 32) : ulong.TryParse(outTexts[o], NumberStyles.HexNumber, Inv, out ulong v) ? v : 0;
					}

					// (steps where nothing changes are left out)
					if (inputs.Count > 0 && inputs.Last().SequenceEqual(ins) && outputs.Last().SequenceEqual(outs)) continue;
					inputs.Add(ins);
					outputs.Add(outs);
				}

				if (inputs.Count == 0) return false;
				int total = lines.Length;
				bool cut = inputs.Count > MaxRecordingColumns;
				if (cut)
				{
					inputs = inputs.Take(MaxRecordingColumns).ToList();
					outputs = outputs.Take(MaxRecordingColumns).ToList();
				}

				int clock = ClockPin(out _);
				AppendDiagram(inputs, outputs, clock);
				sb.Append("<p class=\"source\">From the chip's saved answers: ").Append(cut ? $"the first {MaxRecordingColumns} changes of a recording of {total:N0} steps" : $"a recording of {total:N0} steps")
					.Append(" (steps where nothing changed are left out). Numbers made of several pins are in hex.</p>\n");
				return true;
			}

			// A short run with its clock: reset-type pins in the first cycle, enable-type pins on, the rest changing every cycle
			bool AppendRun()
			{
				int clock = ClockPin(out bool clockIsEnable);
				if (clock < 0) return false;

				List<int> resets = new(), held = new(), off = new(), data = new();
				for (int i = 0; i < chip.InputPins.Length; i++)
				{
					if (i == clock) continue;
					string name = PinDescriber.Plain(chip.InputPins[i].Name);
					if (name is "RESET" or "RST" or "CLR" or "CLEAR") resets.Add(i);
					else if (name is "EN" or "ENABLE" or "ENP" or "ENT" or "OE" or "CE" or "CS" or "WE" or "VCC") held.Add(i);
					else if (name is "GND" or "INT" or "IRQ" or "PRE" or "PRESET" or "SET" or "LD" or "LOAD" or "RD" or "WR" or "READ" or "WRITE") off.Add(i);
					else data.Add(i);
				}

				List<ulong[]> rows = new();
				for (int step = 0; step < RunCycles * 2; step++)
				{
					int cycle = step / 2;
					ulong[] row = new ulong[chip.InputPins.Length];
					for (int i = 0; i < row.Length; i++)
					{
						PinDescription pin = chip.InputPins[i];
						ulong mask = PinState.GetBitMask((int)pin.BitCount);
						ulong on = PinDescriber.IsBarred(pin.Name) ? 0 : mask, inactive = mask & ~on;
						if (i == clock) row[i] = (ulong)(step % 2);
						else if (resets.Contains(i)) row[i] = cycle == 0 ? on : inactive;
						else if (held.Contains(i)) row[i] = on;
						else if (off.Contains(i)) row[i] = inactive;
						else row[i] = Mix((ulong)(i * 7919 + cycle * 104729 + 12345)) & mask;
					}

					rows.Add(row);
				}

				ulong[][] results = SelfTest.Run(chip, library, rows);
				AppendDiagram(rows, results.ToList(), clock);

				string Names(List<int> list) => JoinAnd(list.Select(i => Styled(chip.InputPins[i].Name)).ToList());
				sb.Append("<p class=\"source\">From a short run of ").Append(RunCycles).Append(" clock cycles: ").Append(Styled(chip.InputPins[clock].Name)).Append(clockIsEnable ? " goes on and off as a clock" : " goes on and off");
				if (resets.Count > 0) sb.Append("; ").Append(Names(resets)).Append(" is used in the first cycle only");
				if (held.Count > 0) sb.Append("; ").Append(Names(held)).Append(held.Count == 1 ? " stays on" : " stay on");
				if (off.Count > 0) sb.Append("; ").Append(Names(off)).Append(off.Count == 1 ? " isn't used" : " aren't used");
				if (data.Count > 0) sb.Append("; the other inputs change every cycle");
				sb.Append(". Numbers made of several pins are in hex. To show a run of your own instead, RECORD the inputs, run it, and choose SAVE ANSWERS in the library.</p>\n");
				return true;
			}

			// The input that steps the chip along: CLK, or EN for a chip without one (like a latch). Returns -1 if there's none.
			int ClockPin(out bool isEnable)
			{
				isEnable = false;
				int clk = Array.FindIndex(chip.InputPins, p => p.BitCount == PinBitCount.Bit1 && IsClockName(PinDescriber.Plain(p.Name)));
				if (clk >= 0) return clk;
				isEnable = true;
				return Array.FindIndex(chip.InputPins, p => p.BitCount == PinBitCount.Bit1 && PinDescriber.Plain(p.Name) is "EN" or "ENABLE");
			}

			void AppendDiagram(List<ulong[]> inputs, List<ulong[]> outputs, int clock)
			{
				int steps = inputs.Count;
				List<TimingDiagram.Signal> signals = new();
				foreach (Column c in Columns(chip.InputPins)) signals.Add(Signal(c, true, inputs));
				foreach (Column c in Columns(chip.OutputPins)) signals.Add(Signal(c, false, outputs));

				List<int> edges = new();
				if (clock >= 0)
				{
					for (int s = 1; s < steps; s++)
					{
						if ((inputs[s][clock] & 1) == 1 && (inputs[s - 1][clock] & 1) == 0) edges.Add(s);
					}
				}

				sb.Append("<figure>\n").Append(TimingDiagram.Svg(signals, steps, edges)).Append("</figure>\n");

				TimingDiagram.Signal Signal(Column c, bool isInput, List<ulong[]> states)
				{
					TimingDiagram.Signal signal = new() { Name = c.Label, Bits = c.Bits, IsInput = isInput, Values = new ulong[steps], Unknown = new bool[steps] };
					for (int s = 0; s < steps; s++)
					{
						ulong value = 0;
						bool unknown = false;
						foreach (int pin in c.Pins)
						{
							int bits = (int)(isInput ? chip.InputPins[pin] : chip.OutputPins[pin]).BitCount;
							ulong state = states[s][pin];
							ulong mask = PinState.GetBitMask(bits);
							if (!isInput && (PinState.GetTristateFlags(state) & mask) != 0) unknown = true;
							value = (value << bits) | ((isInput ? state : PinState.GetBitStates(state)) & mask);
						}

						signal.Values[s] = value;
						signal.Unknown[s] = unknown;
					}

					return signal;
				}
			}

			// ---- Inside ----

			void AppendInside()
			{
				Heading("inside", "Inside", true);
				if (isBuiltin)
				{
					Note("A built-in part of the simulator: there are no other parts inside it.");
					EndSection();
					return;
				}

				List<SubChipDescription> parts = chip.SubChips.Where(s => !IsWiringPart(s.Name)).ToList();
				int wiring = chip.SubChips.Length - parts.Count;
				if (parts.Count == 0) Note(chip.SubChips.Length == 0 ? "There are no parts inside this chip." : "There are only wiring parts inside this chip.");
				else
				{
					sb.Append("<p>The parts directly inside it:</p>\n<table>\n<thead><tr><th>Part</th><th>Count</th></tr></thead>\n<tbody>\n");
					foreach (IGrouping<string, SubChipDescription> group in parts.GroupBy(s => s.Name, ChipDescription.NameComparer).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
					{
						sb.Append("<tr class=\"part\"><td>").Append(Styled(group.Key)).Append("</td><td>").Append(group.Count().ToString("N0", Inv)).Append("</td></tr>\n");
					}

					sb.Append("</tbody>\n</table>\n");
				}

				if (wiring > 0) sb.Append("<p class=\"source\">Wiring parts (buses, splitters and mergers: ").Append(wiring).Append(") aren't listed.</p>\n");

				Dictionary<string, int> builtinParts = CountBuiltinParts(chip, library);
				if (builtinParts.Count > 0)
				{
					sb.Append("<p>All the way down, it is made of these built-in parts:</p>\n<table>\n<thead><tr><th>Part</th><th>Count</th></tr></thead>\n<tbody>\n");
					foreach (KeyValuePair<string, int> part in builtinParts.OrderByDescending(p => p.Key == "NAND").ThenByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
					{
						sb.Append("<tr class=\"down\"><td>").Append(Styled(part.Key)).Append("</td><td>").Append(part.Value.ToString("N0", Inv)).Append("</td></tr>\n");
					}

					sb.Append("</tbody>\n</table>\n");
				}

				EndSection();
			}

			bool IsWiringPart(string name) => library.TryGetChipDescription(name, out ChipDescription d) && (ChipTypeHelper.IsBusType(d.ChipType) || ChipTypeHelper.IsConversionType(d.ChipType));

			// ---- Used in ----

			void AppendUsedIn()
			{
				Heading("used", "Used in");
				List<(ChipDescription user, int count)> users = library.allChips.Where(c => c.ChipType == ChipType.Custom && !c.NameMatch(chip.Name))
					.Select(c => (c, c.SubChips.Count(s => ChipDescription.NameMatch(s.Name, chip.Name)))).Where(u => u.Item2 > 0)
					.OrderBy(u => u.c.Name, StringComparer.OrdinalIgnoreCase).ToList();
				if (users.Count == 0) Note("Not used in any other chip of this project yet.");
				else
				{
					sb.Append("<ul class=\"chips\">\n");
					foreach ((ChipDescription user, int count) in users) sb.Append("<li>").Append(Styled(user.Name)).Append(count > 1 ? $" ({count} of them)" : "").Append("</li>\n");
					sb.Append("</ul>\n");
				}

				EndSection();
			}

			// ---- Versions ----

			void AppendVersions()
			{
				Heading("versions", "Versions");
				string first = ChipVersions.FirstVersionName(chip);
				List<ChipDescription> versions = library.allChips.Where(c => c.NameMatch(first) || (ChipVersions.IsVersion(c) && ChipDescription.NameMatch(c.VersionOf, first)))
					.OrderBy(c => ChipVersions.VersionNumber(c)).ToList();
				if (versions.Count <= 1) Note("This chip has no other versions. NEW VERSION in the library makes a copy to change without changing the chips that use this one.");
				else
				{
					sb.Append("<ul class=\"chips\">\n");
					foreach (ChipDescription v in versions)
					{
						int number = ChipVersions.VersionNumber(v);
						sb.Append("<li>").Append(Styled(v.Name)).Append(number == 0 ? " (the first version)" : "").Append(v.NameMatch(chip.Name) ? " &larr; this one" : "").Append("</li>\n");
					}

					sb.Append("</ul>\n");
				}

				EndSection();
			}

			// ---- Columns, rows and values ----

			// Pins in order, with 1-bit pins named like D0, D1, D2... (three or more) put together as one number, highest bit first
			static List<Column> Columns(PinDescription[] pinList)
			{
				List<Column> columns = new();
				HashSet<int> used = new();
				for (int i = 0; i < pinList.Length; i++)
				{
					if (used.Contains(i)) continue;
					Match m = NumberedName.Match(PinDescriber.Plain(pinList[i].Name));
					if (m.Success && pinList[i].BitCount == PinBitCount.Bit1)
					{
						string baseName = m.Groups[1].Value;
						List<(int index, int bit)> members = Enumerable.Range(0, pinList.Length).Where(j => !used.Contains(j) && pinList[j].BitCount == PinBitCount.Bit1)
							.Select(j => (j, NumberedName.Match(PinDescriber.Plain(pinList[j].Name)))).Where(x => x.Item2.Success && x.Item2.Groups[1].Value == baseName)
							.Select(x => (x.j, int.Parse(x.Item2.Groups[2].Value))).GroupBy(x => x.Item2).Select(g => g.First()).OrderByDescending(x => x.Item2).ToList();
						if (members.Count >= 3)
						{
							foreach ((int index, int _) in members) used.Add(index);
							columns.Add(new Column { Label = pinList[members.First().index].Name + "–" + pinList[members.Last().index].Name, Pins = members.Select(x => x.index).ToArray(), Bits = members.Count });
							continue;
						}
					}

					used.Add(i);
					columns.Add(new Column { Label = pinList[i].Name, Pins = new[] { i }, Bits = (int)pinList[i].BitCount });
				}

				return columns;
			}

			ulong ColumnValue(Column c, ulong[] row)
			{
				ulong value = 0;
				foreach (int pin in c.Pins)
				{
					int bits = (int)chip.InputPins[pin].BitCount;
					value = (value << bits) | (row[pin] & PinState.GetBitMask(bits));
				}

				return value;
			}

			string FormatColumnState(Column c, ulong[] outputs)
			{
				ulong value = 0;
				foreach (int pin in c.Pins)
				{
					int bits = (int)chip.OutputPins[pin].BitCount;
					ulong mask = PinState.GetBitMask(bits);
					if ((PinState.GetTristateFlags(outputs[pin]) & mask) != 0) return new string('?', Mathf.Max(1, Mathf.CeilToInt(c.Bits / 4f)));
					value = (value << bits) | (PinState.GetBitStates(outputs[pin]) & mask);
				}

				return TruthTableMenu.FormatValue(value, c.Bits);
			}

			// All off, all on, then a fixed selection (always the same ones), with no row twice
			List<ulong[]> SampleRows(int count)
			{
				List<ulong[]> rows = new();
				HashSet<string> seen = new();
				Add(_ => 0);
				Add(i => PinState.GetBitMask((int)chip.InputPins[i].BitCount));
				ulong state = 0x9E3779B97F4A7C15;
				for (int attempt = 0; rows.Count < count && attempt < count * 8; attempt++)
				{
					state = Mix(state);
					ulong seed = state;
					Add(i => Mix(seed + (ulong)i * 0x632BE59BD9B4E019) & PinState.GetBitMask((int)chip.InputPins[i].BitCount));
				}

				return rows;

				void Add(Func<int, ulong> value)
				{
					ulong[] row = Enumerable.Range(0, chip.InputPins.Length).Select(value).ToArray();
					if (seen.Add(string.Join(",", row))) rows.Add(row);
				}
			}
		}

		// ---- Helpers ----

		static ulong Mix(ulong x)
		{
			x ^= x >> 30; x *= 0xBF58476D1CE4E5B9;
			x ^= x >> 27; x *= 0x94D049BB133111EB;
			return x ^ (x >> 31);
		}

		static bool IsClockName(string plain) => plain is "CLK" or "CLOCK" or "CK";

		// Runs of neighbouring pins (in the given order) that are bits of one number: same letters, numbers going up or down by one, at least two
		static List<List<PinInfo>> ConsecutiveBits(List<PinInfo> ordered)
		{
			List<List<PinInfo>> runs = new();
			int i = 0;
			while (i < ordered.Count)
			{
				int j = i + 1;
				if (ordered[i].Base != null && ordered[i].Bits == 1)
				{
					int step = j < ordered.Count && ordered[j].Base == ordered[i].Base ? ordered[j].Bit - ordered[i].Bit : 0;
					if (step is 1 or -1)
					{
						while (j < ordered.Count && ordered[j].Base == ordered[i].Base && ordered[j].Bits == 1 && ordered[j].Type == ordered[i].Type && ordered[j].Bit - ordered[j - 1].Bit == step) j++;
					}
				}

				if (j - i >= 2) runs.Add(ordered.GetRange(i, j - i));
				i = j;
			}

			return runs;
		}

		static List<(string label, int bits)> BusGroups(List<PinInfo> ordered) => ConsecutiveBits(ordered).Where(r => r.Count >= 3)
			.Select(r => { List<PinInfo> low = r.OrderBy(p => p.Bit).ToList(); return (Styled(low.First().Name) + "–" + Styled(low.Last().Name), r.Count); }).ToList();

		static string FirstSentence(string text)
		{
			if (string.IsNullOrWhiteSpace(text)) return null;
			text = text.Trim();
			Match m = Regex.Match(text, @"^(.+?[.!?])(\s|$)", RegexOptions.Singleline);
			string first = m.Success ? m.Groups[1].Value : text;
			int newline = first.IndexOf('\n');
			return newline > 0 ? first.Substring(0, newline).Trim() : first;
		}

		static string BuiltinSummary(ChipDescription chip) => chip.ChipType switch
		{
			ChipType.Nand => "Off only when both inputs are on. Every other chip can be built from NAND gates.",
			ChipType.TriStateBuffer => "Passes its input through while enabled, and lets go of the wire while not.",
			ChipType.Clock => "Turns on and off by itself, at the speed set with CLOCK at the top.",
			ChipType.Pulse => "Turns on for a moment when its input turns on.",
			ChipType.Rom_256x16 => "256 rows of 16 bits, written with its PROGRAM or EDIT menu.",
			ChipType.Ram or ChipType.dev_Ram_8Bit => "Stores a number at each address, and shows the one at the address it's given.",
			ChipType.SevenSegmentDisplay or ChipType.HexDisplay or ChipType.DisplayRGB or ChipType.DisplayDot or ChipType.DisplayLED => "Shows what comes in on its pins.",
			ChipType.Key => "On while its key on the keyboard is held down.",
			ChipType.Button => "On while it's held down with the mouse.",
			ChipType.Buzzer => "Makes a sound while it's on.",
			ChipType.Constant_1 => "Always on.",
			ChipType.Constant_0 => "Always off.",
			ChipType.Switches or ChipType.Dial or ChipType.NumberPad => "A panel part that gives an 8-bit number.",
			ChipType.Merge => "Puts several pins together into one wider one.",
			ChipType.Split => "Splits a wide pin into narrower ones.",
			ChipType.Bus or ChipType.BusTerminus => "Carries a signal across the chip without a wire.",
			_ => null
		};

		static string Count(int n, string thing) => $"{n:N0} {thing}{(n == 1 ? "" : "s")}";

		static string JoinAnd(List<string> items) => items.Count switch
		{
			0 => "",
			1 => items[0],
			_ => string.Join(", ", items.Take(items.Count - 1)) + " and " + items[items.Count - 1]
		};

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

		// Built-in parts at any depth (custom chips are counted by what's inside them; wiring parts aren't counted)
		static Dictionary<string, int> CountBuiltinParts(ChipDescription chip, ChipLibrary library)
		{
			Dictionary<string, Dictionary<string, int>> memo = new(ChipDescription.NameComparer);

			Dictionary<string, int> CountIn(ChipDescription desc)
			{
				if (memo.TryGetValue(desc.Name, out Dictionary<string, int> known)) return known;
				Dictionary<string, int> counts = new();
				memo[desc.Name] = counts; // (in case a chip somehow contains itself)

				foreach (SubChipDescription part in desc.SubChips)
				{
					if (!library.TryGetChipDescription(part.Name, out ChipDescription partDesc)) continue;
					if (partDesc.ChipType != ChipType.Custom)
					{
						if (ChipTypeHelper.IsBusType(partDesc.ChipType) || ChipTypeHelper.IsConversionType(partDesc.ChipType)) continue;
						string name = partDesc.ChipType == ChipType.Nand ? "NAND" : partDesc.Name;
						counts[name] = counts.GetValueOrDefault(name) + 1;
						continue;
					}

					foreach (KeyValuePair<string, int> inner in CountIn(partDesc)) counts[inner.Key] = counts.GetValueOrDefault(inner.Key) + inner.Value;
				}

				return counts;
			}

			return CountIn(chip);
		}

		// ---- Text ----

		static string F(float v) => v.ToString("0.#", Inv);

		static string Plain(string text) => new(text.Select(c => StyledChar.Parse(c, out _)).ToArray());

		public static string Escape(string text) => text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

		// Roughly how wide some text is in a sans-serif font (small letters count less)
		public static float TextWidth(string text, float fontSize)
		{
			float width = 0;
			foreach (char c in text ?? string.Empty)
			{
				char plain = StyledChar.Parse(c, out CharStyle style);
				float w = char.IsUpper(plain) || char.IsDigit(plain) ? 0.66f : plain == ' ' ? 0.3f : plain is 'i' or 'l' or 'j' or '.' or ',' ? 0.3f : 0.55f;
				if ((style & (CharStyle.Subscript | CharStyle.Superscript)) != 0) w *= 0.72f;
				width += w * fontSize;
			}

			return width;
		}

		// Bars become a line over the letters, and small numbers are written small
		public static string Styled(string text) => StyledText(text, false);
		public static string StyledSvg(string text) => StyledText(text, true);
		static string Styled(string text, bool svg) => StyledText(text, svg);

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
					if (sub || sup) part = $"<tspan baseline-shift=\"{(sub ? "sub" : "super")}\" font-size=\"72%\">{part}</tspan>";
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
