using System.Linq;
using DLS.Game;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// CHIP FROM TABLE: fill in what should come out, and a chip is made that does it, from the project's own gates.
	// The table is kept while the game runs (until a chip is made from it), so closing the menu by mistake loses nothing.
	public static class TableChipMenu
	{
		const float ColumnWidth = 5.6f, RowHeight = 1.8f, Gap = 0.4f, DividerWidth = 2;
		const int VisibleRows = 10;
		const string DefaultName = "New Chip";
		static readonly UIHandle ID_Name = new("TableChip_Name");
		static readonly UIHandle ID_Scrollbar = new("TableChip_Scrollbar");
		static readonly UI.ScrollViewDrawElementFunc drawRow = DrawRow;
		static readonly Color titleCol = new(0.46f, 1, 0.54f);
		static readonly Color inputValueCol = ColHelper.MakeCol(0.55f);
		static readonly Color errorCol = new(1, 0.45f, 0.4f);

		static readonly char[,] cells = new char[1 << TableChip.MaxInputs, TableChip.MaxOutputs];
		static int inputCount, outputCount;
		static bool started;
		static string message = string.Empty;

		public static int Rows => 1 << inputCount;
		public static char Cell(int row, int output) => cells[row, output];

		public static void ClickCell(int row, int output) => cells[row, output] = Next(cells[row, output]);

		public static void SetName(string name) => UI.GetInputFieldState(ID_Name).SetText(name, false);

		static char Next(char c) => c switch { '0' => '1', '1' => 'X', _ => '0' };

		static UIHandle PinID(bool isInput, int index) => new(isInput ? "TableChip_InputName" : "TableChip_OutputName", index);
		static InputFieldState PinField(bool isInput, int index) => UI.GetInputFieldState(PinID(isInput, index));

		public static void OnMenuOpened()
		{
			message = string.Empty;
			if (!started) Reset();
		}

		// Two inputs (A and B), one output (Y), all 0
		static void Reset()
		{
			started = true;
			for (int r = 0; r < cells.GetLength(0); r++)
			{
				for (int o = 0; o < cells.GetLength(1); o++) cells[r, o] = '0';
			}

			inputCount = 0;
			outputCount = 0;
			for (int i = 0; i < 2; i++) AddInput();
			AddOutput();
			SetName(DefaultName);
			UI.GetScrollbarState(ID_Scrollbar).scrollY = 0;
		}

		// ---- Inputs and outputs ----

		// The new input is the last one (the lowest bit of a row number): every row becomes two rows, one for each value of the new input
		static void AddInput()
		{
			for (int r = (1 << inputCount) - 1; r >= 0; r--)
			{
				for (int o = 0; o < TableChip.MaxOutputs; o++) cells[2 * r, o] = cells[2 * r + 1, o] = cells[r, o];
			}

			string name = Enumerable.Range(0, 26).Select(i => ((char)('A' + i)).ToString()).First(n => !Enumerable.Range(0, inputCount).Any(i => PinField(true, i).text == n));
			PinField(true, inputCount).SetText(name, false);
			inputCount++;
		}

		// The last input goes: the rows where it was off are kept
		static void RemoveInput()
		{
			inputCount--;
			for (int r = 0; r < 1 << inputCount; r++)
			{
				for (int o = 0; o < TableChip.MaxOutputs; o++) cells[r, o] = cells[2 * r, o];
			}
		}

		// Y for one output, Y0, Y1... for several (names that have been changed stay as they are)
		static void AddOutput()
		{
			for (int r = 0; r < cells.GetLength(0); r++) cells[r, outputCount] = '0';
			if (outputCount == 1 && PinField(false, 0).text == "Y") PinField(false, 0).SetText("Y0", false);
			PinField(false, outputCount).SetText(outputCount == 0 ? "Y" : "Y" + outputCount, false);
			outputCount++;
		}

		static void RemoveOutput()
		{
			outputCount--;
			if (outputCount == 1 && PinField(false, 0).text == "Y0") PinField(false, 0).SetText("Y", false);
		}

		// ---- Drawing ----

		public static void DrawMenu()
		{
			MenuHelper.DrawBackgroundOverlay();
			Draw.ID panelID = UI.ReservePanel();

			using (UI.BeginBoundsScope(true))
			{
				UIThemeDLS theme = ActiveUITheme;
				float tableWidth = (inputCount + outputCount) * ColumnWidth + DividerWidth + 2; // (the list has an inner margin of 1)
				float width = Mathf.Max(60, tableWidth);
				float listHeight = Mathf.Min(Rows, VisibleRows) * RowHeight + 2;
				float height = 2 + 2.6f * 3 + 2.4f + listHeight + 6;
				Vector2 topLeft = UI.Centre + new Vector2(-width / 2, height / 2);
				Vector2 tableLeft = topLeft + Vector2.right * (width - tableWidth) / 2;

				UI.DrawText("Chip from table", theme.FontBold, theme.FontSizeRegular, topLeft + Vector2.down * 1, Anchor.TextCentreLeft, titleCol);
				HelpButton.Draw(topLeft + Vector2.right * width, "chip-from-table", 2);
				Vector2 pos = topLeft + Vector2.down * 2.4f;

				// Name
				MenuHelper.LabeledInputField("NAME", Color.white, pos, new Vector2(width, ButtonHeight), ID_Name, ChipSaveMenu.ValidateChipNameInput, width - 14, true);
				pos.y -= ButtonHeight + Gap * 2;

				// Number of inputs and outputs
				float half = (width - Gap) / 2;
				int inputChange = DrawCounter("INPUTS", inputCount, 1, TableChip.MaxInputs, pos, half);
				int outputChange = DrawCounter("OUTPUTS", outputCount, 1, TableChip.MaxOutputs, pos + Vector2.right * (half + Gap), half);
				pos.y -= ButtonHeight + Gap * 2;

				// Names of the pins (the column headings), and under each output a button that sets the whole column
				Vector2 fieldSize = new(ColumnWidth - Gap, ButtonHeight);
				InputFieldTheme fieldTheme = theme.ChipNameInputField;
				fieldTheme.font = theme.FontRegular;
				fieldTheme.fontSize = theme.FontSizeRegular;
				for (int i = 0; i < inputCount; i++)
				{
					UI.InputField(PinID(true, i), fieldTheme, new Vector2(ColumnLeft(tableLeft.x, i), pos.y), fieldSize, "?", Anchor.TopLeft, 0.5f, PinEditMenu.ValidatePinNameInput);
				}

				int columnToSet = -1;
				for (int o = 0; o < outputCount; o++)
				{
					float x = ColumnLeft(tableLeft.x, inputCount + o);
					UI.InputField(PinID(false, o), fieldTheme, new Vector2(x, pos.y), fieldSize, "?", Anchor.TopLeft, 0.5f, PinEditMenu.ValidatePinNameInput);
					if (UI.Button("ALL", theme.ButtonTheme, new Vector2(x, pos.y - ButtonHeight - Gap / 2), fieldSize, true, false, false, Anchor.TopLeft)) columnToSet = o;
				}

				UI.DrawText("|", theme.FontRegular, theme.FontSizeRegular, new Vector2(DividerX(tableLeft.x), pos.y - ButtonHeight / 2), Anchor.TextCentre, ColHelper.MakeCol(0.5f));
				pos.y -= (ButtonHeight + Gap / 2) * 2 + Gap;

				// The rows
				listLeft = tableLeft.x;
				UI.DrawScrollView(ID_Scrollbar, new Vector2(tableLeft.x, pos.y), new Vector2(tableWidth, listHeight), 0, Anchor.TopLeft, theme.ScrollTheme, drawRow, Rows);
				pos.y -= listHeight + Gap;

				if (message.Length > 0) UI.DrawText(message, theme.FontRegular, theme.FontSizeRegular * 0.8f, pos + Vector2.down * 0.8f, Anchor.TextCentreLeft, errorCol);
				pos.y -= 1.6f;

				int button = MenuHelper.DrawButtonPair("CANCEL", "BUILD", pos, width, false);
				MenuHelper.DrawReservedMenuPanel(panelID, UI.GetCurrentBoundsScope());

				// (changes after drawing, so that what's drawn this frame matches what's stored)
				if (inputChange > 0) AddInput();
				else if (inputChange < 0) RemoveInput();
				if (outputChange > 0) AddOutput();
				else if (outputChange < 0) RemoveOutput();
				if (columnToSet >= 0)
				{
					char value = Next(cells[0, columnToSet]);
					for (int r = 0; r < Rows; r++) cells[r, columnToSet] = value;
				}

				if (button == 1) Build();
				else if (button == 0 || KeyboardShortcuts.CancelShortcutTriggered) UIDrawer.SetActiveMenu(UIDrawer.MenuType.ChipLibrary);
			}
		}

		static float listLeft;

		static float ColumnLeft(float tableLeft, int column) => tableLeft + 1 + column * ColumnWidth + (column >= inputCount ? DividerWidth : 0);
		static float DividerX(float tableLeft) => tableLeft + 1 + inputCount * ColumnWidth + DividerWidth / 2 - Gap / 2;

		// Label, then - count + (returns -1, 0 or 1)
		static int DrawCounter(string label, int count, int min, int max, Vector2 topLeft, float width)
		{
			UIThemeDLS theme = ActiveUITheme;
			const float buttonWidth = 3;
			UI.DrawText(label, theme.FontRegular, theme.FontSizeRegular, topLeft + new Vector2(0.5f, -ButtonHeight / 2), Anchor.TextCentreLeft, Color.white);
			Vector2 plusPos = topLeft + Vector2.right * (width - buttonWidth);
			Vector2 countCentre = plusPos + new Vector2(-buttonWidth / 2 - Gap, -ButtonHeight / 2);
			Vector2 minusPos = countCentre + new Vector2(-buttonWidth / 2 - Gap - buttonWidth, ButtonHeight / 2);
			int change = 0;
			if (UI.Button("-", theme.ButtonTheme, minusPos, new Vector2(buttonWidth, ButtonHeight), count > min, false, false, Anchor.TopLeft)) change = -1;
			UI.DrawText(count.ToString(), theme.FontRegular, theme.FontSizeRegular, countCentre, Anchor.TextCentre, Color.white);
			if (UI.Button("+", theme.ButtonTheme, plusPos, new Vector2(buttonWidth, ButtonHeight), count < max, false, false, Anchor.TopLeft)) change = 1;
			return change;
		}

		static void DrawRow(Vector2 topLeft, float width, int row, bool isLayoutPass)
		{
			if (isLayoutPass)
			{
				UI.DrawPanel(topLeft, new Vector2(width, RowHeight), Color.clear, Anchor.TopLeft);
				return;
			}

			UIThemeDLS theme = ActiveUITheme;
			UI.DrawPanel(topLeft, new Vector2(width, RowHeight), row % 2 == 1 ? new Color(1, 1, 1, 0.04f) : Color.clear, Anchor.TopLeft);
			float centreY = topLeft.y - RowHeight / 2;
			for (int i = 0; i < inputCount; i++)
			{
				int bit = (row >> (inputCount - 1 - i)) & 1;
				UI.DrawText(bit.ToString(), theme.FontRegular, theme.FontSizeRegular, new Vector2(ColumnLeft(listLeft, i) + (ColumnWidth - Gap) / 2, centreY), Anchor.TextCentre, inputValueCol);
			}

			UI.DrawText("|", theme.FontRegular, theme.FontSizeRegular, new Vector2(DividerX(listLeft), centreY), Anchor.TextCentre, ColHelper.MakeCol(0.5f));

			for (int o = 0; o < outputCount; o++)
			{
				char c = cells[row, o];
				ButtonTheme buttonTheme = c == '1' ? theme.ChipLibraryChipToggleOn : theme.ButtonTheme;
				Vector2 cellPos = new(ColumnLeft(listLeft, inputCount + o), topLeft.y - 0.1f);
				if (UI.Button(c.ToString(), buttonTheme, cellPos, new Vector2(ColumnWidth - Gap, RowHeight - 0.2f), true, false, false, Anchor.TopLeft)) ClickCell(row, o);
			}
		}

		// ---- Building ----

		static void Build()
		{
			TableChip.Spec spec = new()
			{
				Name = UI.GetInputFieldState(ID_Name).text,
				Inputs = Enumerable.Range(0, inputCount).Select(i => PinName(true, i)).ToArray(),
				Outputs = Enumerable.Range(0, outputCount).Select(o => PinName(false, o)).ToArray(),
				Cells = new char[Rows, outputCount]
			};
			for (int r = 0; r < Rows; r++)
			{
				for (int o = 0; o < outputCount; o++) spec.Cells[r, o] = cells[r, o];
			}

			TableChip.Result result = TableChip.Build(Project.ActiveProject, spec);
			if (!result.Ok)
			{
				message = result.Message;
				return;
			}

			started = false; // (a new table next time)
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
			Toast.Show(result.Message);
		}

		// (an empty name is the column's default)
		static string PinName(bool isInput, int index)
		{
			string name = PinField(isInput, index).text.Trim();
			if (name.Length > 0) return name;
			return isInput ? ((char)('A' + index)).ToString() : outputCount == 1 ? "Y" : "Y" + index;
		}
	}
}
