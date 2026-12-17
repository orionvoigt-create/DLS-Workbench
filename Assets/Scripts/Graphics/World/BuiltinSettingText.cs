using System.Collections.Generic;
using DLS.Description;
using DLS.Game;
using DLS.Simulation;

namespace DLS.Graphics
{
	// Text displayed on built-in chips to show how they've been set up by the player
	public static class BuiltinSettingText
	{
		// (remembered to avoid creating new strings every frame)
		static readonly Dictionary<uint, string> pulseTexts = new();
		static readonly Dictionary<uint, string> clockTexts = new();

		// Returns null if chip doesn't have any setting to display
		public static string Get(SubChipInstance chip)
		{
			switch (chip.ChipType)
			{
				case ChipType.Clock:
					uint ownSpeed = chip.InternalData[0];
					if (ownSpeed == 0) return Project.ActiveProject?.ClockSpeedText;
					if (!clockTexts.TryGetValue(ownSpeed, out string clockText)) clockTexts.Add(ownSpeed, clockText = Project.FormatFrequency(ClockSpeed.ToHertz(ownSpeed)));
					return clockText;
				case ChipType.Pulse:
					uint length = chip.InternalData[0];
					if (!pulseTexts.TryGetValue(length, out string text)) pulseTexts.Add(length, text = length == 1 ? "1 STEP" : length + " STEPS");
					return text;
				case ChipType.Rom_256x16:
					return chip.ProgramName;
				default:
					return null;
			}
		}
	}
}
