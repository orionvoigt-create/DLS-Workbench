using DLS.Game;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// EXPORT on a chip's page in the library: the kinds of file a chip can be written as, each with a line saying what it's for.
	// It takes the place of the buttons while it's open; picking one, Escape, BACK or a click anywhere else closes it.
	public static class ExportMenu
	{
		public enum Choice
		{
			None,
			Share,
			Datasheet,
			ShoppingList,
			Verilog
		}

		static readonly (string name, string about, Choice choice, bool ownChipsOnly)[] entries =
		{
			("SHARE", "This chip and all chips in it, as one file to give away", Choice.Share, true),
			("DATASHEET", "A page about the chip to read or print (it opens)", Choice.Datasheet, false),
			("SHOPPING LIST", "Real 74HC chips to build it with, on breadboards", Choice.ShoppingList, true),
			("VERILOG", "Verilog code of it, for FPGA tools and simulators", Choice.Verilog, true)
		};

		static readonly Color aboutCol = ColHelper.MakeCol(0.6f);
		static readonly Color panelCol = ColHelper.MakeCol255(30);

		public static bool IsOpen { get; private set; }
		public static void Open() => IsOpen = true;
		public static void Close() => IsOpen = false;

		// Draws the list in the given area, and returns what was picked (isBuiltin: only a datasheet can be made of a built-in part)
		public static Choice Draw(Bounds2D area, bool isBuiltin)
		{
			const float nameWidth = 17;
			float rowHeight = (area.Height - ButtonHeight - DefaultButtonSpacing * entries.Length) / entries.Length;
			Vector2 topLeft = area.TopLeft;
			Choice picked = Choice.None;
			ButtonTheme theme = ActiveUITheme.ButtonTheme;

			foreach ((string name, string about, Choice choice, bool ownChipsOnly) in entries)
			{
				bool enabled = !(ownChipsOnly && isBuiltin);
				if (UI.Button(name, theme, topLeft, new Vector2(nameWidth, rowHeight), enabled, false, false, Anchor.TopLeft)) picked = choice;

				Vector2 aboutTopLeft = topLeft + Vector2.right * (nameWidth + DefaultButtonSpacing);
				float aboutWidth = area.Right - aboutTopLeft.x;
				UI.DrawPanel(aboutTopLeft, new Vector2(aboutWidth, rowHeight), panelCol, Anchor.TopLeft);
				string text = enabled ? about : "Only for chips of your own";
				float fontSize = FitFontSize(text, aboutWidth - 2);
				UI.DrawText(text, ActiveUITheme.FontRegular, fontSize, aboutTopLeft + new Vector2(1, -rowHeight / 2), Anchor.TextCentreLeft, aboutCol);
				topLeft += Vector2.down * (rowHeight + DefaultButtonSpacing);
			}

			// How to get back
			const float backWidth = 12;
			string hint = "Escape or a click anywhere else closes this list";
			UI.DrawText(hint, ActiveUITheme.FontRegular, FitFontSize(hint, area.Width - backWidth - 2), topLeft + new Vector2(1, -ButtonHeight / 2), Anchor.TextCentreLeft, aboutCol);
			bool back = UI.Button("BACK", theme, new Vector2(area.Right, topLeft.y), new Vector2(backWidth, ButtonHeight), true, false, false, Anchor.TopRight);

			if (picked != Choice.None || back) Close();
			else if (InputHelper.IsMouseDownThisFrame(MouseButton.Left) && !UI.MouseInsideBounds(area)) Close();
			return picked;
		}

		static float FitFontSize(string text, float width)
		{
			float size = ActiveUITheme.FontSizeRegular * 0.85f;
			float textWidth = UI.CalculateTextSize(text, size, ActiveUITheme.FontRegular).x;
			return textWidth <= width ? size : Mathf.Max(size * 0.6f, size * width / textWidth);
		}
	}
}
