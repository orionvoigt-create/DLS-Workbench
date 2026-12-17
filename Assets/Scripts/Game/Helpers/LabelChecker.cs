using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;

namespace DLS.Game
{
	// Finds pins on the player's chips that can't be told apart by their names
	public static class LabelChecker
	{
		// Real chips often have several of these
		static readonly string[] reusableNames = { "NC", "GND", "VCC", "VDD", "VSS" };

		public static List<Issue> FindIssues(ChipLibrary library, IEnumerable<string> chipNames)
		{
			List<Issue> issues = new();

			foreach (string chipName in chipNames)
			{
				if (library.TryGetChipDescription(chipName, out ChipDescription chip)) AddIssues(chip, issues);
			}

			return issues;
		}

		static void AddIssues(ChipDescription chip, List<Issue> issues)
		{
			PinDescription[] pins = chip.InputPins.Concat(chip.OutputPins).ToArray();
			int[] numbers = PinLayoutHelper.CalculatePinNumbers(PinLayoutHelper.CalculateLayout(chip));
			List<Issue> found = new();

			for (int i = 0; i < pins.Length; i++)
			{
				string text = GetIssue(i);
				if (text != null) found.Add(new Issue(chip.Name, pins[i].ID, numbers[i], text));
			}

			issues.AddRange(found.OrderBy(issue => issue.PinNumber));

			string GetIssue(int index)
			{
				string name = pins[index].Name;
				if (string.IsNullOrWhiteSpace(name)) return "no name";
				if (PinLayoutHelper.IsDefaultName(name)) return "still called " + name;
				if (reusableNames.Contains(GetPlainName(name), StringComparer.OrdinalIgnoreCase)) return null;

				int other = Array.FindIndex(pins, p => p.ID != pins[index].ID && string.Equals(p.Name?.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));
				return other == -1 ? null : $"same name as pin {numbers[other]}";
			}
		}

		static string GetPlainName(string name) => Seb.Vis.Text.Rendering.StyledChar.RemoveStyles(name).Replace("_", string.Empty).Trim();

		public readonly struct Issue
		{
			public readonly string ChipName;
			public readonly int PinID;
			public readonly int PinNumber;
			public readonly string Text;

			public Issue(string chipName, int pinID, int pinNumber, string text)
			{
				ChipName = chipName;
				PinID = pinID;
				PinNumber = pinNumber;
				Text = text;
			}
		}
	}
}
