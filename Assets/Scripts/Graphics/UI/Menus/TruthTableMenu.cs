using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DLS.Description;
using DLS.Game;
using DLS.Simulation;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.Text.Rendering;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// Every combination of a chip's inputs with what comes out (TABLE), and what that means (FORMULA). Worked out in the background.
	public static class TruthTableMenu
	{
		const float RowHeight = 1.5f;
		const float MinWidth = 58, MaxWidth = 96, Padding = 2;
		static Vector2 listSize = new(MinWidth, 26);
		static readonly UIHandle ID_Scrollbar = new("TruthTable_Scrollbar");
		static readonly UI.ScrollViewDrawElementFunc drawRow = DrawRow;

		static string chipName;
		static bool returnToLibrary;
		static Task<TruthTable.Result> task;
		static CancellationTokenSource cancel;
		static TruthTable.Result result;

		static string[] headerCells = Array.Empty<string>();
		static string[][] tableCells = Array.Empty<string[]>();
		static float[] columnX = Array.Empty<float>(); // (centre of each column, from the left of the list)
		static float dividerX, tableWidth;
		static string[] formulaLines = Array.Empty<string>();
		static string info, memoryNote;

		public static bool ShowingFormula { get; private set; }
		public static bool IsReady => result != null;

		public static void Open(ChipDescription chip, bool showFormula, bool fromLibrary = false)
		{
			cancel?.Cancel();
			cancel = new CancellationTokenSource();
			CancellationToken token = cancel.Token;
			ChipLibrary library = Project.ActiveProject.chipLibrary;

			chipName = chip.Name;
			returnToLibrary = fromLibrary;
			ShowingFormula = showFormula;
			result = null;
			tableCells = Array.Empty<string[]>();
			formulaLines = headerCells = Array.Empty<string>();
			info = memoryNote = string.Empty;
			listSize.x = MinWidth;
			UI.GetScrollbarState(ID_Scrollbar).scrollY = 0;
			task = Task.Run(() => TruthTable.Compute(chip, library, token), token);
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.TruthTable);
		}

		public static void DrawMenu()
		{
			if (result == null && task is { IsCompleted: true })
			{
				if (task.Status == TaskStatus.RanToCompletion && task.Result != null) SetResult(task.Result);
				else Close();
				task = null;
				if (result == null) return;
			}

			MenuHelper.DrawBackgroundOverlay();
			Draw.ID panelID = UI.ReservePanel();

			using (UI.BeginBoundsScope(true))
			{
				UIThemeDLS theme = ActiveUITheme;
				Vector2 topLeft = UI.Centre + new Vector2(-listSize.x / 2, listSize.y / 2 + 1);
				UI.DrawText("Truth table of " + chipName, theme.FontBold, theme.FontSizeRegular, topLeft + Vector2.up * 3.5f, Anchor.TextCentreLeft, new Color(0.46f, 1, 0.54f));
				HelpButton.Draw(topLeft + new Vector2(listSize.x, 2.4f), "truth-table", 2);

				// Tabs (the one that's shown is highlighted)
				Vector2 tabPos = topLeft + Vector2.up * 2.4f;
				foreach (bool isFormulaTab in new[] { false, true })
				{
					ButtonTheme tabTheme = isFormulaTab == ShowingFormula ? theme.ChipLibraryChipToggleOn : theme.ButtonTheme;
					if (UI.Button(isFormulaTab ? "FORMULA" : "TABLE", tabTheme, tabPos, new Vector2(14, 2), true, false, false, Anchor.TopLeft) && isFormulaTab != ShowingFormula)
					{
						ShowingFormula = isFormulaTab;
						UI.GetScrollbarState(ID_Scrollbar).scrollY = 0;
					}

					tabPos = UI.PrevBounds.TopRight + Vector2.right * DefaultButtonSpacing;
				}

				Bounds2D listBounds = new(topLeft + Vector2.down * listSize.y, topLeft + Vector2.right * listSize.x);
				if (result == null)
				{
					UI.DrawPanel(listBounds, new Color(0.12f, 0.12f, 0.12f));
					UI.DrawText("Working it out...", theme.FontRegular, theme.FontSizeRegular, listBounds.Centre, Anchor.TextCentre, Color.white);
				}
				else if (result.TooBig != null)
				{
					UI.DrawPanel(listBounds, new Color(0.12f, 0.12f, 0.12f));
					UI.DrawText(result.TooBig, theme.FontRegular, theme.FontSizeRegular, listBounds.Centre, Anchor.TextCentre, Color.white);
				}
				else
				{
					if (!ShowingFormula)
					{
						DrawCells(headerCells, topLeft + new Vector2(Padding + 1, -0.9f), new Color(0.46f, 1, 0.54f)); // (the list below has an inner margin of 1)
						topLeft += Vector2.down * 1.8f;
					}

					int count = ShowingFormula ? formulaLines.Length : tableCells.Length;
					UI.DrawScrollView(ID_Scrollbar, topLeft, new Vector2(listSize.x, ShowingFormula ? listSize.y : listSize.y - 1.8f), 0, Anchor.TopLeft, theme.ScrollTheme, drawRow, count);
				}

				Vector2 infoPos = listBounds.BottomLeft + Vector2.down * 1.2f;
				UI.DrawText(info, theme.FontRegular, theme.FontSizeRegular * 0.8f, infoPos, Anchor.TextCentreLeft, ColHelper.MakeCol(0.75f));
				bool hasNote = memoryNote.Length > 0;
				if (hasNote) UI.DrawText(memoryNote, theme.FontRegular, theme.FontSizeRegular * 0.8f, infoPos + Vector2.down * 1.3f, Anchor.TextCentreLeft, new Color(1, 0.8f, 0.3f));

				int button = MenuHelper.DrawButtonPair("COPY", "CLOSE", listBounds.BottomLeft + Vector2.down * (hasNote ? 3.7f : 2.4f), listSize.x, false, result is { TooBig: null }, true);
				MenuHelper.DrawReservedMenuPanel(panelID, UI.GetCurrentBoundsScope());

				if (button == 0) Copy();
				else if (button == 1 || KeyboardShortcuts.CancelShortcutTriggered) Close();
			}
		}

		static void DrawRow(Vector2 topLeft, float width, int index, bool isLayoutPass)
		{
			if (isLayoutPass)
			{
				UI.DrawPanel(topLeft, new Vector2(width, RowHeight), Color.clear, Anchor.TopLeft);
				return;
			}

			UIThemeDLS theme = ActiveUITheme;
			Color bg = !ShowingFormula && index % 2 == 1 ? new Color(1, 1, 1, 0.04f) : Color.clear;
			UI.DrawPanel(topLeft, new Vector2(width, RowHeight), bg, Anchor.TopLeft);
			Vector2 textPos = topLeft + new Vector2(Padding, -RowHeight / 2);
			if (ShowingFormula) UI.DrawText(formulaLines[index], theme.FontRegular, theme.FontSizeRegular, textPos, Anchor.TextCentreLeft, Color.white);
			else DrawCells(tableCells[index], textPos, Color.white);
		}

		static void DrawCells(string[] cells, Vector2 leftCentre, Color col)
		{
			UIThemeDLS theme = ActiveUITheme;
			for (int i = 0; i < cells.Length; i++)
			{
				UI.DrawText(cells[i], theme.FontRegular, theme.FontSizeRegular, leftCentre + Vector2.right * columnX[i], Anchor.TextCentre, col);
			}

			if (cells.Length > 0) UI.DrawText("|", theme.FontRegular, theme.FontSizeRegular, leftCentre + Vector2.right * dividerX, Anchor.TextCentreLeft, ColHelper.MakeCol(0.5f));
		}

		// Does every column fit in the window?
		public static bool AllColumnsFit => tableWidth + Padding * 2 <= listSize.x;

		static void Close()
		{
			cancel?.Cancel();
			task = null;
			if (returnToLibrary) ChipLibraryMenu.OpenAtChip(chipName);
			else UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
		}

		// ---- Text ----

		public static string FormatValue(ulong value, int bits) => bits == 1 ? (value & 1).ToString() : value.ToString("X" + Mathf.CeilToInt(bits / 4f));

		public static string FormatState(ulong state, int bits)
		{
			uint mask = PinState.GetBitMask(bits);
			if ((PinState.GetTristateFlags(state) & mask) != 0) return bits == 1 ? "?" : new string('?', Mathf.CeilToInt(bits / 4f));
			return FormatValue(PinState.GetBitStates(state) & mask, bits);
		}

		static void SetResult(TruthTable.Result table)
		{
			result = table;
			if (table.TooBig != null)
			{
				info = string.Empty;
				return;
			}

			// Columns are as wide as their name or value (measured, since small letters are narrower than others)
			string[] names = table.InputNames.Concat(table.OutputNames).ToArray();
			int[] bits = table.InputBits.Concat(table.OutputBits).ToArray();
			int inputCount = table.InputNames.Length;
			float fontSize = ActiveUITheme.FontSizeRegular;
			float gap = UI.CalculateTextSize("M", fontSize, ActiveUITheme.FontRegular).x;

			columnX = new float[names.Length];
			float x = 0;
			for (int i = 0; i < names.Length; i++)
			{
				if (i == inputCount)
				{
					dividerX = x;
					x += gap * 2;
				}

				string widestValue = new('0', bits[i] == 1 ? 1 : Mathf.CeilToInt(bits[i] / 4f));
				float width = Mathf.Max(UI.CalculateTextSize(names[i], fontSize, ActiveUITheme.FontRegular).x, UI.CalculateTextSize(widestValue, fontSize, ActiveUITheme.FontRegular).x);
				columnX[i] = x + width / 2;
				x += width + gap;
			}

			tableWidth = x;
			headerCells = names;
			tableCells = new string[table.Rows.Length][];
			for (int row = 0; row < table.Rows.Length; row++)
			{
				string[] cells = new string[names.Length];
				for (int i = 0; i < inputCount; i++) cells[i] = FormatValue(table.GetInput(row, i), table.InputBits[i]);
				for (int o = 0; o < table.OutputNames.Length; o++) cells[inputCount + o] = FormatState(table.Rows[row][o], table.OutputBits[o]);
				tableCells[row] = cells;
			}

			info = $"{table.Rows.Length:N0} rows" + (table.InputBits.Concat(table.OutputBits).Any(b => b > 1) ? ". Wide pins are in hex." : ".");
			if (table.DependsOnMemory) memoryNote = "The outputs depend on what's stored: tried from switching on, row by row.";

			// Formula tab
			List<string> lines = new();
			string kind = Explainer.KindName(table);
			if (kind != null) lines.Add("This works like " + KindWithArticle(kind) + ".");
			if (table.InputBitCount > Explainer.MaxFormulaInputBits && !table.DependsOnMemory) lines.Add($"Formulas go up to {Explainer.MaxFormulaInputBits} input bits.");
			if (lines.Count > 0) lines.Add(string.Empty);

			for (int o = 0; o < table.OutputNames.Length; o++)
			{
				string formula = Explainer.Formula(table, o);
				if (formula != null) lines.AddRange(formula.Split('\n'));
				lines.AddRange(Explainer.Sentence(table, o).Split('\n'));
				lines.Add(string.Empty);
			}

			formulaLines = lines.ToArray();

			// Wide enough for the table and the longest line of text
			float longest = formulaLines.Select(l => UI.CalculateTextSize(l, fontSize, ActiveUITheme.FontRegular).x).DefaultIfEmpty(0).Max();
			listSize.x = Mathf.Clamp(Mathf.Max(tableWidth, longest) + Padding * 2 + 2, MinWidth, MaxWidth);
		}

		static string KindWithArticle(string kind) => kind switch
		{
			"majority" => "a majority gate",
			"selector" or "decoder" => "a " + kind,
			"adder" => "an adder",
			"AND" or "OR" or "XOR" or "XNOR" => "an " + kind + " gate",
			_ => "a " + kind + " gate"
		};

		static void Copy()
		{
			if (result == null || result.TooBig != null) return;
			StringBuilder sb = new();

			if (ShowingFormula)
			{
				foreach (string line in formulaLines) sb.AppendLine(PlainText(line));
			}
			else
			{
				int inputCount = result.InputNames.Length;
				sb.Append(string.Join("\t", result.InputNames.Concat(result.OutputNames).Select(PlainText))).Append('\n');
				for (int row = 0; row < result.Rows.Length; row++)
				{
					IEnumerable<string> inputs = Enumerable.Range(0, inputCount).Select(i => FormatValue(result.GetInput(row, i), result.InputBits[i]));
					IEnumerable<string> outputs = Enumerable.Range(0, result.OutputNames.Length).Select(o => FormatState(result.Rows[row][o], result.OutputBits[o]));
					sb.Append(string.Join("\t", inputs.Concat(outputs))).Append('\n');
				}
			}

			InputHelper.CopyToClipboard(sb.ToString());
			Toast.Show("Copied");
		}

		// Text for other programs: bars become a line over the letter, and small numbers become subscript digits
		public static string PlainText(string text)
		{
			StringBuilder sb = new();
			foreach (char c in text)
			{
				char plain = StyledChar.Parse(c, out CharStyle style);
				sb.Append((style & CharStyle.Subscript) != 0 && plain is >= '0' and <= '9' ? (char)('\u2080' + (plain - '0')) : plain);
				if ((style & CharStyle.Bar) != 0) sb.Append('\u0304');
			}

			return sb.ToString();
		}
	}
}
