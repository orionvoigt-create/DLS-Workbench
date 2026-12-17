using System;
using System.Collections.Generic;
using System.Linq;
using Seb.Helpers;
using UnityEngine;

namespace DLS.Game
{
	// Everything that can be done with a key of the player's choice.
	// Note: these names are used in the settings file, so they mustn't be changed.
	public enum Command
	{
		NewChip,
		Save,
		FindChip,
		Library,
		Preferences,
		Help,
		MainMenu,
		NextTab,
		PreviousTab,
		CloseTab,
		TogglePaused,
		Step,
		ClockTick,
		Undo,
		Redo,
		Copy,
		Cut,
		Paste,
		Duplicate,
		SelectAll,
		Rotate,
		Mirror,
		Delete,
		RecentParts,
		FindInChip,
		ResetCamera,
		ToggleGrid,
		ToggleMinimap,
		TogglePinNames,
		NextBar
	}

	// Keeps track of which keys belong to which command
	public static class CommandKeys
	{
		static readonly KeyCombination[] none = Array.Empty<KeyCombination>();

		static readonly Dictionary<Command, KeyCombination[]> defaultKeys = new()
		{
			{ Command.NewChip, Ctrl(KeyCode.N) },
			{ Command.Save, Ctrl(KeyCode.S) },
			{ Command.FindChip, Ctrl(KeyCode.F) },
			{ Command.Library, Ctrl(KeyCode.L) },
			{ Command.Preferences, Ctrl(KeyCode.P) },
			{ Command.Help, Single(KeyCode.F1) },
			{ Command.MainMenu, Ctrl(KeyCode.Q) },
			{ Command.NextTab, Ctrl(KeyCode.Tab) },
			{ Command.PreviousTab, CtrlShift(KeyCode.Tab) },
			{ Command.CloseTab, Ctrl(KeyCode.W) },
			{ Command.TogglePaused, Ctrl(KeyCode.Space) },
			{ Command.Step, Single(KeyCode.Space) },
			{ Command.ClockTick, Single(KeyCode.RightArrow) },
			{ Command.Undo, Ctrl(KeyCode.Z) },
			{ Command.Redo, CtrlShift(KeyCode.Z) },
			{ Command.Copy, Ctrl(KeyCode.C) },
			{ Command.Cut, Ctrl(KeyCode.X) },
			{ Command.Paste, Ctrl(KeyCode.V) },
			{ Command.Duplicate, new[] { new KeyCombination(KeyCode.D, shift: true), new KeyCombination(KeyCode.D, alt: true) } },
			{ Command.SelectAll, Ctrl(KeyCode.A) },
			{ Command.Rotate, Single(KeyCode.R) },
			{ Command.Mirror, Single(KeyCode.F) },
			{ Command.Delete, new[] { new KeyCombination(KeyCode.Backspace), new KeyCombination(KeyCode.Delete) } },
			{ Command.RecentParts, Single(KeyCode.Q) },
			{ Command.FindInChip, CtrlShift(KeyCode.F) },
			{ Command.ResetCamera, Ctrl(KeyCode.R) },
			{ Command.ToggleGrid, Ctrl(KeyCode.G) },
			{ Command.ToggleMinimap, Single(KeyCode.M) },
			{ Command.TogglePinNames, Single(KeyCode.Tab) },
			{ Command.NextBar, Single(KeyCode.B) }
		};

		public static readonly Command[] AllCommands = defaultKeys.Keys.ToArray();

		static Dictionary<Command, KeyCombination[]> keys = new(defaultKeys);

		// Increased whenever a key is changed, so that texts which contain the name of a key can be updated
		public static int Version { get; private set; }

		public static bool IsDefault(Command command) => keys[command].SequenceEqual(defaultKeys[command]);

		// Letter or digit that the command is on (zero if it's something else)
		public static char GetCharacter(Command command) => keys[command].Length == 0 ? '\0' : keys[command][0].Character;

		// Names for displaying to the player (empty if the command doesn't have a key)
		public static string GetName(Command command) => keys[command].Length == 0 ? string.Empty : keys[command][0].Name;
		public static string GetAllNames(Command command) => string.Join(", ", keys[command].Select(k => k.Name));

		// Get the command that a key belongs to (null if it isn't used)
		public static Command? Find(KeyCombination key)
		{
			foreach (Command command in AllCommands)
			{
				if (keys[command].Contains(key)) return command;
			}

			return null;
		}

		public static bool IsTriggered(Command command)
		{
			foreach (KeyCombination key in keys[command])
			{
				if (InputHelper.IsKeyDownThisFrame(key.Key) && HasRightModifiers(command, key)) return true;
			}

			return false;
		}

		public static bool IsHeld(Command command)
		{
			foreach (KeyCombination key in keys[command])
			{
				if (InputHelper.IsKeyHeld(key.Key)) return true;
			}

			return false;
		}

		static bool HasRightModifiers(Command command, KeyCombination key)
		{
			KeyCombination held = new(key.Key, InputHelper.CtrlIsHeld, InputHelper.ShiftIsHeld, InputHelper.AltIsHeld);
			if (held.Equals(key)) return true;

			// Modifiers might be held for other reasons (shift for placing multiple parts, for example), so ignore those where possible
			if (key.HasModifier || Find(held) != null) return false;
			return command is Command.Delete or Command.Help || (!held.Ctrl && (!held.Alt || command == Command.Step));
		}

		// Give the command a different key (or none at all). Returns the command that this key has been taken away from, if there is one.
		public static Command? Change(Command command, KeyCombination? newKey)
		{
			Command? previousOwner = newKey.HasValue ? Find(newKey.Value) : null;
			if (previousOwner == command) previousOwner = null;
			if (previousOwner.HasValue) keys[previousOwner.Value] = keys[previousOwner.Value].Where(k => !k.Equals(newKey.Value)).ToArray();

			keys[command] = newKey.HasValue ? new[] { newKey.Value } : none;
			Version++;
			return previousOwner;
		}

		public static void ResetAll()
		{
			keys = new Dictionary<Command, KeyCombination[]>(defaultKeys);
			Version++;
		}

		// ---- Saving and loading ----

		// Get all keys that are different from the default ones (null if there aren't any)
		public static Dictionary<string, string> GetChanges()
		{
			Command[] changedCommands = AllCommands.Where(c => !IsDefault(c)).ToArray();
			return changedCommands.Length == 0 ? null : changedCommands.ToDictionary(c => c.ToString(), c => string.Join(" ", keys[c].Select(k => k.Serialize())));
		}

		public static void ApplyChanges(Dictionary<string, string> changes)
		{
			ResetAll();
			if (changes == null) return;

			foreach ((string commandName, string keyNames) in changes)
			{
				if (keyNames == null || !Enum.TryParse(commandName, out Command command) || !defaultKeys.ContainsKey(command)) continue;

				List<KeyCombination> newKeys = new();
				bool isValid = true;

				foreach (string keyName in keyNames.Split(' ', StringSplitOptions.RemoveEmptyEntries))
				{
					if (KeyCombination.TryParse(keyName, out KeyCombination key)) newKeys.Add(key);
					else isValid = false;
				}

				if (isValid) keys[command] = newKeys.ToArray();
			}

			// If the file was edited by hand, then there might be keys that are used more than once
			HashSet<KeyCombination> usedKeys = new();
			foreach (Command command in AllCommands.OrderBy(IsDefault))
			{
				keys[command] = keys[command].Where(usedKeys.Add).ToArray();
			}
		}

		static KeyCombination[] Single(KeyCode key) => new[] { new KeyCombination(key) };
		static KeyCombination[] Ctrl(KeyCode key) => new[] { new KeyCombination(key, ctrl: true) };
		static KeyCombination[] CtrlShift(KeyCode key) => new[] { new KeyCombination(key, ctrl: true, shift: true) };
	}
}
