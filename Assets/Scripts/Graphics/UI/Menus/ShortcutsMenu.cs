using System.Collections.Generic;
using DLS.Game;
using Seb.Helpers;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// List of all commands, where each of them can be given a different key
	public static class ShortcutsMenu
	{
		const float nameWidth = 20;
		const float keyWidth = 17;
		const float columnSpacing = 4;
		const float totalWidth = (nameWidth + keyWidth) * 2 + columnSpacing;
		const float rowHeight = 2.2f;
		const float headerSpacing = 0.5f; // extra space above each header
		const string waitingText = "Press a key...";
		const string defaultMessage = "Click a key to change it, or right-click to remove it.";

		static readonly Color headerCol = new(0.46f, 1, 0.54f);
		static readonly Color warningCol = new(1, 0.8f, 0.35f);
		static readonly Color changedCol = new(1, 0.85f, 0.45f);

		static readonly Group[][] columns =
		{
			new[]
			{
				new Group("CHIPS AND MENUS",
					("New chip", Command.NewChip),
					("Save chip", Command.Save),
					("Find a chip", Command.FindChip),
					("Library", Command.Library),
					("Next bottom bar", Command.NextBar),
					("Preferences", Command.Preferences),
					("Help", Command.Help),
					("Main menu", Command.MainMenu)),
				new Group("OPEN CHIPS",
					("Next", Command.NextTab),
					("Previous", Command.PreviousTab),
					("Close", Command.CloseTab)),
				new Group("SIMULATION",
					("Pause or run", Command.TogglePaused),
					("Single step", Command.Step),
					("Tick of the clock", Command.ClockTick))
			},
			new[]
			{
				new Group("EDITING",
					("Undo", Command.Undo),
					("Redo", Command.Redo),
					("Copy", Command.Copy),
					("Cut", Command.Cut),
					("Paste", Command.Paste),
					("Duplicate", Command.Duplicate),
					("Select all", Command.SelectAll),
					("Rotate", Command.Rotate),
					("Mirror", Command.Mirror),
					("Delete", Command.Delete),
					("Recent parts", Command.RecentParts)),
				new Group("VIEW",
					("Find in this chip", Command.FindInChip),
					("Show the whole chip", Command.ResetCamera),
					("Grid", Command.ToggleGrid),
					("Minimap", Command.ToggleMinimap),
					("Pin names", Command.TogglePinNames))
			}
		};

		static readonly Dictionary<Command, Vector2> buttonCentres = new();

		// ---- State ----
		static Command? commandToChange; // waiting for the player to press a key for this one
		static int startedWaitingFrame;
		static string message;
		static bool messageIsWarning;

		// (DONE goes back to Preferences if they opened this menu, otherwise to the board)
		public static bool OpenedFromPreferences;

		public static void OnMenuOpened()
		{
			commandToChange = null;
			ShowMessage(defaultMessage, false);
		}

		// Returns true when the menu is closed
		public static bool DrawMenu()
		{
			UIThemeDLS theme = ActiveUITheme;
			MenuHelper.DrawBackgroundOverlay();
			Draw.ID panelID = UI.ReservePanel();

			const float contentHeight = rowHeight * 18 + headerSpacing;
			bool wasWaiting = commandToChange.HasValue;
			if (wasWaiting && Time.frameCount > startedWaitingFrame) HandleKeyPress();

			using (UI.BeginBoundsScope(true))
			{
				Vector2 topLeft = UI.Centre + new Vector2(-totalWidth / 2, contentHeight / 2 + 3);

				for (int i = 0; i < columns.Length; i++)
				{
					Vector2 rowPos = topLeft + new Vector2(i * (nameWidth + keyWidth + columnSpacing), -rowHeight / 2);

					foreach (Group group in columns[i])
					{
						UI.DrawText(group.Name, theme.FontBold, theme.FontSizeRegular, rowPos, Anchor.TextCentreLeft, headerCol);
						rowPos.y -= rowHeight;

						foreach ((string name, Command command) in group.Entries)
						{
							DrawRow(name, command, rowPos);
							rowPos.y -= rowHeight;
						}

						rowPos.y -= headerSpacing;
					}
				}

				// ---- Message and buttons ----
				Vector2 messagePos = topLeft + Vector2.down * (contentHeight + rowHeight * 0.75f);
				UI.DrawText(message, theme.FontRegular, theme.FontSizeRegular, messagePos, Anchor.TextCentreLeft, messageIsWarning ? warningCol : new Color(1, 1, 1, 0.6f));

				Vector2 buttonsTopLeft = messagePos + Vector2.down * (rowHeight * 0.75f);
				int button = MenuHelper.DrawButtonPair("RESET ALL", "DONE", buttonsTopLeft, totalWidth, false);
				MenuHelper.DrawReservedMenuPanel(panelID, UI.GetCurrentBoundsScope());

				if (button == 0)
				{
					commandToChange = null;
					CommandKeys.ResetAll();
					Main.SaveShortcuts();
					ShowMessage("Everything is back on its original key.", false);
				}
				else if (button == 1 || (!wasWaiting && (KeyboardShortcuts.CancelShortcutTriggered || KeyboardShortcuts.ConfirmShortcutTriggered)))
				{
					return true;
				}
			}

			return false;
		}

		// (in UI space)
		public static Vector2 GetButtonCentre(Command command) => buttonCentres[command];

		static void DrawRow(string name, Command command, Vector2 centreLeft)
		{
			UIThemeDLS theme = ActiveUITheme;
			UI.DrawText(name, theme.FontRegular, theme.FontSizeRegular, centreLeft, Anchor.TextCentreLeft, Color.white);

			bool isWaiting = commandToChange == command;
			string keys = CommandKeys.GetAllNames(command);
			string text = isWaiting ? waitingText : keys.Length == 0 ? "-" : keys;

			ButtonTheme buttonTheme = isWaiting ? theme.MenuButtonTheme : theme.ChipButton;
			if (!isWaiting && !CommandKeys.IsDefault(command)) buttonTheme.textCols.normal = changedCol;

			bool isPressed = UI.Button(text, buttonTheme, centreLeft + Vector2.right * nameWidth, new Vector2(keyWidth, rowHeight - 0.25f), true, false, false, Anchor.CentreLeft);
			buttonCentres[command] = UI.PrevBounds.Centre;
			bool isRightClicked = UI.MouseInsideBounds(UI.PrevBounds) && InputHelper.IsMouseDownThisFrame(MouseButton.Right);

			if (isPressed)
			{
				commandToChange = command;
				startedWaitingFrame = Time.frameCount;
				ShowMessage($"{name}: press the new key, along with Ctrl, Shift or Alt if you like. Escape cancels.", false);
			}
			else if (isRightClicked)
			{
				commandToChange = null;
				Change(command, null);
				ShowMessage($"{name} doesn't have a key anymore.", false);
			}
		}

		static void HandleKeyPress()
		{
			// (clicking somewhere else cancels as well)
			if (KeyboardShortcuts.CancelShortcutTriggered || InputHelper.IsMouseDownThisFrame(MouseButton.Left))
			{
				commandToChange = null;
				ShowMessage(defaultMessage, false);
				return;
			}

			if (!KeyCombination.TryGetPressed(out KeyCombination key)) return;

			Command command = commandToChange.Value;
			commandToChange = null;
			Command? previousOwner = Change(command, key);

			if (previousOwner == null) ShowMessage($"{GetDisplayName(command)} is on {key.Name} now.", false);
			else
			{
				string otherKeys = CommandKeys.GetAllNames(previousOwner.Value);
				string consequence = otherKeys.Length == 0 ? "which doesn't have a key now" : $"which is only on {otherKeys} now";
				ShowMessage($"{key.Name} was used for {GetDisplayName(previousOwner.Value)}, {consequence}.", true);
			}
		}

		static Command? Change(Command command, KeyCombination? key)
		{
			Command? previousOwner = CommandKeys.Change(command, key);
			Main.SaveShortcuts();
			return previousOwner;
		}

		static void ShowMessage(string text, bool isWarning)
		{
			message = text;
			messageIsWarning = isWarning;
		}

		static string GetDisplayName(Command command)
		{
			foreach (Group[] column in columns)
			{
				foreach (Group group in column)
				{
					foreach ((string name, Command otherCommand) in group.Entries)
					{
						if (otherCommand == command) return name;
					}
				}
			}

			return command.ToString();
		}

		class Group
		{
			public readonly string Name;
			public readonly (string name, Command command)[] Entries;

			public Group(string name, params (string name, Command command)[] entries)
			{
				Name = name;
				Entries = entries;
			}
		}
	}
}
