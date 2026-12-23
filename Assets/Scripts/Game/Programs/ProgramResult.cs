using System.Linq;

namespace DLS.Game
{
	// Which MPU a program is for (their instructions differ)
	public enum Mpu
	{
		Mpu1,
		Mpu2
	}

	// Which board a program runs on (this gives names to its addresses, like OUTPUT)
	public enum Board
	{
		MpuBoard,
		MpuBoard2
	}

	// The rows that a program turned into, or what's wrong with it
	public class ProgramResult
	{
		public const int RomRows = 256;

		public readonly uint[] Rows = new uint[RomRows];
		public readonly string[] RowNotes = Enumerable.Repeat("", RomRows).ToArray();
		public int RowCount; // rows after this one aren't used (they're 0)
		public int ErrorLine; // the line that's wrong (counted from 1), or 0
		public string Error; // null if the program is fine

		public bool Ok => Error == null;

		public static ProgramResult Fail(int line, string message) => new() { ErrorLine = line, Error = line > 0 ? $"Line {line}: {message}" : message };
	}
}
