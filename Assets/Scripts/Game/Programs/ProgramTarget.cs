using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.SaveSystem;
using DLS.Simulation;
using Seb.Vis.Text.Rendering;

namespace DLS.Game
{
	// The ROM that the MPU window shows: a ROM in the chip that's open, or one inside of a part of it (at any depth, like the ROM in the MPU on a board)
	public class ProgramTarget
	{
		public const string LanguageInstructions = "INSTRUCTIONS";
		public const string LanguageSimple = "SIMPLE";

		public readonly int[] Path; // IDs of the parts from the open chip down to the ROM (the last one is the ROM)
		public readonly string PartName; // the part that was clicked
		public readonly string HolderName; // the saved chip that has the ROM in it (null if the ROM is directly in the open chip)
		public readonly DevChipInstance Chip; // the open chip

		ProgramTarget(DevChipInstance chip, int[] path, string partName, string holderName)
		{
			Chip = chip;
			Path = path;
			PartName = partName;
			HolderName = holderName;
		}

		public int RomID => Path[^1];
		public bool IsDirect => HolderName == null;

		// The ROM in (or of) a part of the open chip, or null if it hasn't got one. The one nearest to the outside is found first.
		public static ProgramTarget Find(Project project, SubChipInstance part)
		{
			DevChipInstance chip = project.ViewedChip;
			if (ChipTypeHelper.IsRomType(part.ChipType)) return new ProgramTarget(chip, new[] { part.ID }, part.Description.Name, null);
			if (part.ChipType != ChipType.Custom) return null;

			// The ROM labelled PROGRAM, wherever it is inside; if none is, the first ROM (the least deep one)
			ChipLibrary library = project.chipLibrary;
			Queue<(ChipDescription desc, int[] path)> queue = new();
			HashSet<string> seen = new(ChipDescription.NameComparer);
			queue.Enqueue((part.OriginalDescription, new[] { part.ID }));
			ProgramTarget first = null;

			while (queue.Count > 0)
			{
				(ChipDescription desc, int[] path) = queue.Dequeue();
				if (desc == null || !seen.Add(desc.Name)) continue;

				foreach (SubChipDescription sub in desc.SubChips)
				{
					if (!library.TryGetChipDescription(sub.Name, out ChipDescription subDesc) || !ChipTypeHelper.IsRomType(subDesc.ChipType)) continue;
					ProgramTarget target = new(chip, path.Append(sub.ID).ToArray(), part.Description.Name, desc.Name);
					if (string.Equals(sub.Label?.Trim(), ProgramLabel, StringComparison.OrdinalIgnoreCase)) return target;
					first ??= target;
				}

				foreach (SubChipDescription sub in desc.SubChips)
				{
					if (library.TryGetChipDescription(sub.Name, out ChipDescription subDesc) && subDesc.ChipType == ChipType.Custom) queue.Enqueue((subDesc, path.Append(sub.ID).ToArray()));
				}
			}

			return first;
		}

		public const string ProgramLabel = "PROGRAM";

		// ---- The ROM and its program ----

		public SubChipInstance DirectRom => IsDirect && Chip.TryGetSubChipByID(RomID, out SubChipInstance rom) ? rom : null;

		ChipDescription Holder(Project project) => IsDirect ? null : project.chipLibrary.TryGetChipDescription(HolderName, out ChipDescription desc) ? desc : null;

		public bool Exists(Project project)
		{
			if (IsDirect) return DirectRom != null;
			ChipDescription holder = Holder(project);
			return holder != null && holder.SubChips.Any(s => s.ID == RomID);
		}

		// The ROM as it's saved (or as it is in the open chip)
		public SubChipDescription GetRom(Project project)
		{
			if (IsDirect) return DescriptionCreator.CreateSubChipDescription(DirectRom);
			return Holder(project).SubChips.First(s => s.ID == RomID);
		}

		// Programs can be loaded unless the chip is only being looked at
		public bool CanLoad(Project project) => project.CanEditViewedChip && project.ViewedChip == Chip;

		// Put rows (and the program in words, and notes) into the ROM. Returns what the player is told.
		public string Load(Project project, uint[] rows, string source, string language, RowNote[] notes)
		{
			if (!CanLoad(project)) return null;
			if (IsDirect)
			{
				SubChipInstance rom = DirectRom;
				if (rom == null) return null;
				for (int i = 0; i < rom.InternalData.Length; i++) rom.InternalData[i] = i < rows.Length ? rows[i] : 0;
				rom.ProgramSource = string.IsNullOrWhiteSpace(source) ? null : source;
				rom.ProgramLanguage = rom.ProgramSource == null ? null : language;
				rom.RowNotes = notes == null || notes.Length == 0 ? null : notes;
				project.NotifyRomContentsEdited(rom);
				return "Loaded the program into the ROM (save the chip to keep it)";
			}

			project.SaveRomInSavedChip(HolderName, RomID, rows, string.IsNullOrWhiteSpace(source) ? null : source, language, notes);
			return $"Saved the new program in {HolderName}";
		}

		// ---- The simulation ----

		public SimChip GetRomSim(SimChip viewedSim) => Follow(viewedSim, Path.Length);

		// The chip that has the ROM in it
		public SimChip GetHolderSim(SimChip viewedSim) => Follow(viewedSim, Path.Length - 1);

		SimChip Follow(SimChip chip, int count)
		{
			for (int i = 0; i < count && chip != null; i++)
			{
				(bool found, SimChip sub) = chip.TryGetSubChipFromID(Path[i]);
				chip = found ? sub : null;
			}

			return chip;
		}

		// ---- Guesses ----

		// MPU 2 has a name that ends in 2, or an INT pin
		public Mpu GuessMpu(Project project)
		{
			ChipDescription holder = IsDirect ? Chip.LastSavedDescription : Holder(project);
			string name = IsDirect ? Chip.ChipName : HolderName;
			bool hasInt = holder != null && holder.InputPins.Any(p => StyledChar.RemoveStyles(p.Name).Trim().Equals("INT", StringComparison.OrdinalIgnoreCase));
			if (IsDirect) hasInt |= Chip.GetInputPins().Any(p => StyledChar.RemoveStyles(p.Pin.Name).Trim().Equals("INT", StringComparison.OrdinalIgnoreCase));
			return hasInt || (name ?? "").TrimEnd().EndsWith("2") || PartName.TrimEnd().EndsWith("2") ? Mpu.Mpu2 : Mpu.Mpu1;
		}

		public static Board BoardFor(Mpu mpu) => mpu == Mpu.Mpu2 ? Board.MpuBoard2 : Board.MpuBoard;
	}
}
