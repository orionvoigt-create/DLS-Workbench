using System.Collections.Generic;
using System.IO;
using DLS.Description;
using DLS.Graphics;
using DLS.SaveSystem;

namespace DLS.Game
{
	// Pins whose job is clear from their name (CLK, EN, D0...) get a description, where they have none: done once for each project,
	// when it's first opened with 1.15.0 or newer, after a backup of the project. Descriptions written by the player are never changed.
	public static class PinNotesFill
	{
		public const string BackupReason = "Backup before pin descriptions";

		// Called when a project is opened. isNew: just created (nothing to back up, and nothing to tell)
		public static void FillOnOpen(Project project, bool isNew)
		{
			if (project.description.PinNotesFilled) return;

			// What would change (worked out on copies, so that nothing changes if the backup can't be made)
			List<ChipDescription> changed = new();
			List<PinDescription[][]> newPins = new();
			int pinCount = 0;
			foreach (string name in project.description.AllCustomChipNames ?? new string[0])
			{
				if (!project.chipLibrary.TryGetChipDescription(name, out ChipDescription chip)) continue;
				PinDescription[] inputs = (PinDescription[])chip.InputPins.Clone(), outputs = (PinDescription[])chip.OutputPins.Clone();
				int added = Fill(chip, inputs, true) + Fill(chip, outputs, false);
				if (added == 0) continue;
				pinCount += added;
				changed.Add(chip);
				newPins.Add(new[] { inputs, outputs });
			}

			string backup = null;
			if (changed.Count > 0 && !isNew)
			{
				try { backup = SaveBackup.BackUpProject(project.description.ProjectName, BackupReason); }
				catch (System.Exception e)
				{
					// (nothing is changed without a copy from before: it's tried again the next time the project is opened)
					UnityEngine.Debug.Log("Pin descriptions skipped, no backup: " + e.Message);
					Toast.Show("Pins weren't given descriptions this time: a copy of the project from before couldn't be made. It will be tried again next time the project is opened.");
					return;
				}
			}

			try
			{
				for (int i = 0; i < changed.Count; i++)
				{
					ChipDescription chip = changed[i];
					chip.InputPins = newPins[i][0];
					chip.OutputPins = newPins[i][1];
					Saver.SaveChip(chip, project.description.ProjectName);
				}
			}
			catch (System.Exception e)
			{
				// (the chips saved so far keep their descriptions, and the rest are done next time: a description that's there is never changed)
				UnityEngine.Debug.Log("Pin descriptions stopped: " + e.Message);
				Toast.Show("Not every pin could be given a description: a chip couldn't be saved. The rest will be done next time the project is opened.");
				return;
			}

			project.description.PinNotesFilled = true;
			Saver.SaveProjectDescription(project.description);

			if (backup != null) Toast.Show($"{pinCount} pins in {changed.Count} chips now have a description, since their names say what they do (like CLK, EN or D0). Right-click a pin and choose Description to change one. A copy of the project from before is in \"{Path.GetFileName(backup)}\", next to the Projects folder.");
		}

		// Gives each pin without a description the one its name suggests. Returns how many were given one.
		static int Fill(ChipDescription chip, PinDescription[] pins, bool isInput)
		{
			int count = 0;
			for (int i = 0; i < pins.Length; i++)
			{
				if (!string.IsNullOrWhiteSpace(pins[i].Notes)) continue;
				string suggestion = PinDescriber.Suggest(chip, pins[i], isInput);
				if (suggestion == null) continue;
				pins[i].Notes = suggestion;
				count++;
			}

			return count;
		}
	}
}
