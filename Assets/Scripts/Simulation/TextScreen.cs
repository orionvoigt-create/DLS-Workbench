using System.Text;

namespace DLS.Simulation
{
	// What the TEXT SCREEN part keeps: one letter for each place (0 = nothing there), then where the next letter goes
	public static class TextScreen
	{
		public const int Columns = 40;
		public const int Rows = 20;
		public const int NumCells = Columns * Rows;
		public const int CursorIndex = NumCells;
		public const int StateLength = NumCells + 1;

		public const int NewLine = 10, Backspace = 8, ClearScreen = 12;

		// The letters of a line, without the empty places at the end
		public static string Line(SimChip screen, int row)
		{
			if (screen == null || screen.InternalState.Length < StateLength) return "";
			StringBuilder sb = new();
			for (int col = 0; col < Columns; col++)
			{
				uint c = screen.InternalState[row * Columns + col];
				sb.Append(c is >= 32 and <= 126 ? (char)c : ' ');
			}

			return sb.ToString().TrimEnd();
		}

		public static int Cursor(SimChip screen) => screen == null || screen.InternalState.Length < StateLength ? 0 : (int)screen.InternalState[CursorIndex];
	}
}
