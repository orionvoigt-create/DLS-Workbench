using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using DLS.Description;
using UnityEngine;

namespace DLS.SaveSystem
{
	// Changes that haven't been saved yet are regularly written to a separate file, so that they aren't lost if the game closes unexpectedly
	public static class UnsavedWork
	{
		static Task pendingWrite = Task.CompletedTask;

		public static void Write((ChipDescription chip, string name)[] chips, string projectName, bool waitUntilDone)
		{
			UnsavedWorkDescription[] descriptions = chips.Select(c => new UnsavedWorkDescription { ChipName = c.name, Time = DateTime.Now, Chip = c.chip }).ToArray();
			UnsavedWorkDescription contents = descriptions[0];
			if (descriptions.Length > 1) contents.Others = descriptions.Skip(1).ToArray();
			string path = SavePaths.GetUnsavedWorkPath(projectName);

			// Large chips take a moment to write, so don't make the player wait for it
			pendingWrite = pendingWrite.ContinueWith(_ =>
			{
				try
				{
					Saver.WriteToFile(Serializer.SerializeUnsavedWork(contents), path);
				}
				catch (Exception e)
				{
					Debug.Log("Failed to write unsaved work: " + e.Message);
				}
			});

			if (waitUntilDone) pendingWrite.Wait();
		}

		// Returns null if there is none
		public static UnsavedWorkDescription Load(string projectName)
		{
			try
			{
				pendingWrite.Wait();
				string path = SavePaths.GetUnsavedWorkPath(projectName);
				if (!File.Exists(path)) return null;

				UnsavedWorkDescription contents = Serializer.DeserializeUnsavedWork(File.ReadAllText(path));
				return contents?.Chip == null ? null : contents;
			}
			catch (Exception e)
			{
				Debug.Log("Failed to load unsaved work: " + e.Message);
				return null;
			}
		}

		public static void Delete(string projectName)
		{
			try
			{
				pendingWrite.Wait();
				string path = SavePaths.GetUnsavedWorkPath(projectName);
				if (File.Exists(path)) File.Delete(path);
			}
			catch (Exception e)
			{
				Debug.Log("Failed to delete unsaved work: " + e.Message);
			}
		}
	}
}