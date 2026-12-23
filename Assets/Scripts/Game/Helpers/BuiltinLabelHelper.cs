using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using UnityEngine;

namespace DLS.Game
{
	// The pins of built-in chips can be labelled by the player, just like those of custom chips
	public static class BuiltinLabelHelper
	{
		static readonly HashSet<string> listedChipNames = BuiltinChipCreator.CreateAllBuiltinChipDescriptions().Select(c => c.Name).ToHashSet(ChipDescription.NameComparer);

		// Input/output pins are given their own label wherever they're placed, and buses have nothing to label.
		// The same goes for parts which aren't listed in the library (see VariablePart)
		public static bool CanLabel(ChipDescription chip)
		{
			return !ChipTypeHelper.IsPinType(chip.ChipType) && !ChipTypeHelper.IsBusType(chip.ChipType) && listedChipNames.Contains(chip.Name);
		}

		public static void ApplyLabels(List<BuiltinChipLabels> allLabels, ChipDescription[] builtinChips)
		{
			if (allLabels == null) return;

			foreach (BuiltinChipLabels labels in allLabels)
			{
				ChipDescription chip = Array.Find(builtinChips, c => c.NameMatch(labels.ChipName));
				if (chip == null || !CanLabel(chip)) continue;

				chip.Notes = labels.Notes;

				foreach (BuiltinChipLabels.PinLabel label in labels.Pins ?? Array.Empty<BuiltinChipLabels.PinLabel>())
				{
					ApplyLabel(chip.InputPins, label);
					ApplyLabel(chip.OutputPins, label);
				}

				UpdateAppearance(chip);
			}

			static void ApplyLabel(PinDescription[] pins, BuiltinChipLabels.PinLabel label)
			{
				int index = Array.FindIndex(pins, p => p.ID == label.PinID);
				if (index == -1) return;

				pins[index].Name = label.Name;
				pins[index].Notes = label.Notes ?? pins[index].Notes; // (no description of the player's own: the built-in one stays)
			}
		}

		// Get list of labels with the entry for the given chip updated to its current state (returns null if no chips are labelled)
		public static List<BuiltinChipLabels> UpdateLabels(List<BuiltinChipLabels> allLabels, ChipDescription chip)
		{
			List<BuiltinChipLabels> updated = allLabels == null ? new List<BuiltinChipLabels>() : allLabels.Where(l => !chip.NameMatch(l.ChipName)).ToList();

			ChipDescription original = CreateOriginal(chip);
			BuiltinChipLabels.PinLabel[] changedPins = chip.InputPins.Concat(chip.OutputPins)
				.Where((pin, i) => pin.Name != PinLayoutHelper.GetPin(original, i).Name || pin.Notes != PinLayoutHelper.GetPin(original, i).Notes)
				.Select(pin => new BuiltinChipLabels.PinLabel { PinID = pin.ID, Name = pin.Name, Notes = pin.Notes })
				.ToArray();

			if (changedPins.Length > 0 || chip.Notes != null)
			{
				updated.Add(new BuiltinChipLabels { ChipName = chip.Name, Notes = chip.Notes, Pins = changedPins });
			}

			return updated.Count == 0 ? null : updated;
		}

		// Many built-in chips don't have their pin names printed on them, but once the player has chosen a name it should be visible.
		// (except on chips without a visible title, since these have something else in the middle, such as a display)
		public static void UpdateAppearance(ChipDescription chip)
		{
			ChipDescription original = CreateOriginal(chip);
			bool isRenamed = chip.InputPins.Concat(chip.OutputPins).Where((pin, i) => pin.Name != PinLayoutHelper.GetPin(original, i).Name).Any();
			bool printNames = isRenamed && chip.NameLocation != NameDisplayLocation.Hidden;

			chip.PinLabels = printNames ? PinLabelMode.OnChip : original.PinLabels;
			chip.Size = isRenamed ? Vector2.Max(original.Size, PinLayoutHelper.CalculateMinChipSize(chip)) : original.Size;
		}

		static ChipDescription CreateOriginal(ChipDescription chip) => Array.Find(BuiltinChipCreator.CreateAllBuiltinChipDescriptions(), c => c.NameMatch(chip.Name));
	}
}