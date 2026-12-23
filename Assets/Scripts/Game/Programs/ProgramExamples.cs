using System.Collections.Generic;

namespace DLS.Game
{
	// Programs that come with the game, explained (the EXAMPLES list of the MPU window)
	public static class ProgramExamples
	{
		public readonly struct Example
		{
			public readonly string Name;
			public readonly string Description;
			public readonly Mpu Mpu;
			public readonly string Language;
			public readonly string Source;

			public Example(string name, string description, Mpu mpu, string language, string source)
			{
				Name = name;
				Description = description;
				Mpu = mpu;
				Language = language;
				Source = source;
			}
		}

		public static readonly List<Example> All = new()
		{
			new Example("COUNTER", "Counts up on the display, one step per clock", Mpu.Mpu1, ProgramTarget.LanguageSimple,
				"; COUNTER: counts up on the display\n" +
				"n = 0\n" +
				"forever\n" +
				"  show n\n" +
				"  n = n + 1\n" +
				"end\n")
		};
	}
}
