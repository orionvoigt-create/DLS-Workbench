using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Game;
using DLS.Graphics;
using Seb.Types;
using UnityEngine;

namespace DLS.SaveSystem
{
	public static class UpgradeHelper
	{
		public static void ApplyVersionChanges(ChipDescription[] customChips, ChipDescription[] builtinChips)
		{
			Main.Version defaultVersion = new(2, 0, 0);
			Main.Version version_2_1_4 = new(2, 1, 4);
			Dictionary<string, ChipDescription> allChips = new(ChipDescription.NameComparer);
			foreach (ChipDescription chipDesc in builtinChips.Concat(customChips)) allChips[chipDesc.Name] = chipDesc;

			foreach (ChipDescription chipDesc in customChips)
			{
				if (!Main.Version.TryParse(chipDesc.DLSVersion, out Main.Version chipVersion))
				{
					chipVersion = defaultVersion;
				}

				if (chipVersion.ToInt() <= version_2_1_4.ToInt())
				{
					UpdateChipPre_2_1_5(chipDesc);
					chipDesc.DLSVersion = version_2_1_4.ToString();
				}

				if (chipDesc.PinLabels == PinLabelMode.Unset) UpdateChipWithoutPinLabels(chipDesc);
			}

			// (this depends on the size of other chips, so those need to be up to date already)
			foreach (ChipDescription chipDesc in customChips)
			{
				if (chipDesc.ModVersion == null) UpdateChipPreMod_1_2_0(chipDesc, allChips);
				chipDesc.ModVersion = Main.ModVersion.ToString();
			}
		}

		static void UpdateChipPreMod_1_2_0(ChipDescription chipDesc, Dictionary<string, ChipDescription> allChips)
		{
			// ---- Some built-in chips became wider, to make space for the names of their pins. So, move them such that the pins are still in the same place ----
			for (int i = 0; i < chipDesc.SubChips.Length; i++)
			{
				if (!TryFindChip(chipDesc.SubChips[i].Name, out ChipDescription subChip)) continue;

				float oldWidth = subChip.ChipType switch
				{
					ChipType.Key => DrawSettings.GridSize * 3,
					ChipType.Pulse => DrawSettings.GridSize * 8,
					ChipType.DisplayLED => DrawSettings.GridSize * 2,
					ChipType.DisplayDot => DrawSettings.GridSize * 14,
					ChipType.DisplayRGB => DrawSettings.GridSize * 21,
					_ => subChip.Size.x
				};

				// (can only be done for one of the sides, so choose the one which has the most pins)
				float offset = (subChip.Size.x - oldWidth) / 2;
				chipDesc.SubChips[i].Position.x += subChip.InputPins.Length == 0 ? -offset : offset;
			}

			// ---- Added option to show each bit of a pin on its own row. Use that wherever there's enough space for it ----
			List<(int id, Bounds2D bounds)> obstacles = new();
			foreach (PinDescription pin in chipDesc.InputPins) obstacles.Add((pin.ID, new DevPinInstance(pin, true).BoundingBox));
			foreach (PinDescription pin in chipDesc.OutputPins) obstacles.Add((pin.ID, new DevPinInstance(pin, false).BoundingBox));

			foreach (SubChipDescription subChipDesc in chipDesc.SubChips)
			{
				if (!TryFindChip(subChipDesc.Name, out ChipDescription subChip)) continue;
				Vector2 pinsSize = Vector2.right * (DrawSettings.PinRadius * 2);
				obstacles.Add((subChipDesc.ID, Bounds2D.CreateFromCentreAndSize(subChipDesc.Position, subChip.Size + pinsSize)));
			}

			MakePinsTall(chipDesc.InputPins, true);
			MakePinsTall(chipDesc.OutputPins, false);

			bool TryFindChip(string name, out ChipDescription chip)
			{
				if (allChips.TryGetValue(name, out chip)) return true;
				if (!VariablePart.TryParse(name, out VariablePart part)) return false;
				chip = BuiltinChipCreator.CreateVariablePart(part);
				return true;
			}

			void MakePinsTall(PinDescription[] pins, bool isInput)
			{
				for (int i = 0; i < pins.Length; i++)
				{
					if (pins[i].BitCount == PinBitCount.Bit1) continue;

					DevPinInstance devPin = new(pins[i], isInput);
					devPin.SetTall(true);
					Bounds2D bounds = devPin.BoundingBox;
					if (obstacles.Any(o => o.id != pins[i].ID && o.bounds.Overlaps(bounds))) continue;

					pins[i].IsTall = true;
					pins[i].Position = devPin.Position;
					int index = obstacles.FindIndex(o => o.id == pins[i].ID);
					obstacles[index] = (pins[i].ID, bounds);
				}
			}
		}

		// Print pin names on chips that were saved before there was a setting for it
		static void UpdateChipWithoutPinLabels(ChipDescription chipDesc)
		{
			UseNotesAsNames(chipDesc.InputPins, PinLayoutHelper.DefaultInputPinName);
			UseNotesAsNames(chipDesc.OutputPins, PinLayoutHelper.DefaultOutputPinName);

			// (a display would most likely cover up the names)
			chipDesc.PinLabels = chipDesc.HasDisplay() ? PinLabelMode.Popup : PinLabelMode.OnChip;
			chipDesc.Size = Vector2.Max(chipDesc.Size, PinLayoutHelper.CalculateMinChipSize(chipDesc));

			// The library used to only have a text field for the notes of a pin, and not for its name.
			// So, if a pin still has the default name but also has some (short) notes, then those are most likely intended to be the name.
			static void UseNotesAsNames(PinDescription[] pins, string defaultName)
			{
				for (int i = 0; i < pins.Length; i++)
				{
					if (pins[i].Name != defaultName || string.IsNullOrWhiteSpace(pins[i].Notes) || !PinEditMenu.ValidatePinNameInput(pins[i].Notes)) continue;

					pins[i].Name = pins[i].Notes;
					pins[i].Notes = null;
				}
			}
		}

		static void UpdateChipPre_2_1_5(ChipDescription chipDesc)
		{
			string ledName = ChipTypeHelper.GetName(ChipType.DisplayLED);

			// Update input pin cols
			for (int i = 0; i < chipDesc.InputPins.Length; i++)
			{
				chipDesc.InputPins[i].Colour = GetNewPinColour(chipDesc.InputPins[i].Colour);
			}

			// ---- Added LED colour option (requires instance data array size of 1 for led subchips) ----
			for (int i = 0; i < chipDesc.SubChips.Length; i++)
			{
				SubChipDescription subChipDesc = chipDesc.SubChips[i];

				// Ensure LED type has colour data
				if (ChipDescription.NameMatch(subChipDesc.Name, ledName) && (subChipDesc.InternalData == null || subChipDesc.InternalData.Length == 0))
				{
					chipDesc.SubChips[i].InternalData = DescriptionCreator.CreateDefaultInstanceData(ChipType.DisplayLED);
				}

				// Update subchip output pin cols
				if (subChipDesc.OutputPinColourInfo == null) continue;
				for (int j = 0; j < subChipDesc.OutputPinColourInfo.Length; j++)
				{
					subChipDesc.OutputPinColourInfo[j].PinColour = GetNewPinColour(subChipDesc.OutputPinColourInfo[j].PinColour);
				}
			}

			// ---- Inserted ORANGE as colour option at index 1, so update old indices to correct values ----
			static PinColour GetNewPinColour(PinColour colOld)
			{
				int colourIndex = (int)colOld;
				if (colourIndex > 0) colourIndex++;

				return (PinColour)colourIndex;
			}
		}
	}
}