using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using DLS.Game;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.Text.Rendering;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// Resting the mouse on a button for a moment shows what it does. The words come from the help: the line of the
	// help's topics for the open menu whose name is the button's name, so the hint and the help always say the same thing.
	public static class Hints
	{
		public const float Delay = 0.6f; // seconds
		const float MaxWidth = 30;

		public static string Shown { get; private set; } // (the hint on the screen, if any; for the tests)
		public static Bounds2D Box { get; private set; }
		public static Vector2 UISize { get; private set; } // (of the screen it was drawn on)

		static string hoveredText;
		static Bounds2D hoveredBounds;
		static int hoveredFrame = -1;
		static string restingOn;
		static float restingSince;
		static readonly Dictionary<(string, string), string> found = new();
		static int foundForKeys = -1;

		static Hints() => UI.ButtonHovered += (text, bounds, enabled) =>
		{
			hoveredText = text;
			hoveredBounds = bounds;
			hoveredFrame = Time.frameCount;
		};

		public static bool TurnedOff => Main.ActiveAppSettings.HelpHintsOff;

		// For a button drawn just now that shows something of its own when the mouse rests on it (a chip in the parts panel shows its pinout)
		public static void NotThisOne()
		{
			if (hoveredFrame == Time.frameCount && UI.MouseInsideBounds(UI.PrevBounds)) hoveredText = null;
		}

		// For a button drawn just now whose hint isn't in the help (the ? buttons)
		public static void ThisOne(string hint)
		{
			if (hoveredFrame != Time.frameCount || !UI.MouseInsideBounds(UI.PrevBounds)) return;
			ownHint = hint;
			ownHintFrame = Time.frameCount;
		}

		static string ownHint;
		static int ownHintFrame = -1;

		// Called once a frame, after everything else is drawn
		public static void Draw()
		{
			Shown = null;
			bool hovering = hoveredFrame == Time.frameCount && !string.IsNullOrWhiteSpace(hoveredText) && !InputHelper.IsMouseHeld(MouseButton.Left) && !InputHelper.IsMouseHeld(MouseButton.Right) && !TurnedOff;
			string resting = hovering ? hoveredText + "|" + hoveredBounds.Centre : null;
			if (resting != restingOn)
			{
				restingOn = resting;
				restingSince = Time.time;
				return;
			}

			if (resting == null || Time.time - restingSince < Delay) return;

			string hint = ownHintFrame == Time.frameCount ? ownHint : For(hoveredText, hoveredBounds.Centre);
			if (hint == null) return;
			Shown = hint;
			DrawBox(hint, hoveredBounds);
		}

		// What a button with this name does, in the open menu (null if the help doesn't say). At: where it is, in UI space.
		public static string For(string buttonText) => For(buttonText, new Vector2(-1, -1));

		public static string For(string buttonText, Vector2 at)
		{
			string[] topics = TopicsForOpenMenu(at);
			if (topics.Length == 0) return null;
			bool rightClickMenu = ContextMenu.IsOpen; // (its entries are written in small letters; everywhere else buttons are in capitals, and names that people chose aren't)

			if (foundForKeys != CommandKeys.Version)
			{
				found.Clear(); // (the texts have the player's keys in them)
				foundForKeys = CommandKeys.Version;
			}

			string name = Name(buttonText, rightClickMenu);
			(string, string) key = (string.Join(",", topics), name);
			if (found.TryGetValue(key, out string hint)) return hint;

			hint = Find(topics, name, rightClickMenu, exact: true) ?? Find(topics, name, rightClickMenu, exact: false);
			found[key] = hint;
			return hint;
		}

		// The topics whose lines are the hints for the menu that's open (on the board: for the panel that the button is in)
		static string[] TopicsForOpenMenu(Vector2 at)
		{
			if (ContextMenu.IsOpen) return new[] { "right-click" };

			return UIDrawer.ActiveMenu switch
			{
				UIDrawer.MenuType.None when MpuWindow.IsOn && MpuWindow.PanelBounds.PointInBounds(at) => new[] { "program-window" },
				UIDrawer.MenuType.None when FaultsPanel.IsOn && FaultsPanel.PanelBounds.PointInBounds(at) => new[] { "faults" },
				UIDrawer.MenuType.None when RecorderPanel.IsOpen && RecorderPanel.PanelBounds.PointInBounds(at) => new[] { "recorder", "rewind" },
				UIDrawer.MenuType.None => new[] { "screen", "top-bar", "tabs", "parts-panel", "gates-bar", "rewind" },
				UIDrawer.MenuType.BottomBarMenuPopup => new[] { "menu" },
				UIDrawer.MenuType.ChipLibrary => new[] { "chip-page", "library", "folders-bars", "share", "label-check", "versions-of-chip", "compare", "self-test" },
				UIDrawer.MenuType.ChipSave or UIDrawer.MenuType.ChipSaveIn => new[] { "saving" },
				UIDrawer.MenuType.ChipCustomization => new[] { "customize" },
				UIDrawer.MenuType.TableChip => new[] { "chip-from-table" },
				UIDrawer.MenuType.MainMenu when !MainMenu.IsHelpShown => new[] { "main-menu", "projects", "game-versions" },
				_ => Array.Empty<string>() // (the help explains itself, and the preferences explain each setting already)
			};
		}

		// A button's name without its styles or a number after it (Label bit 3)
		static string Name(string text, bool anyCase)
		{
			string name = StyledChar.RemoveStyles(text).Trim();
			if (anyCase) name = name.ToUpperInvariant();
			return Regex.Replace(name, @"\s+\d+$", "");
		}

		// The text of the first line, in these topics, named like the button. Exactly, or else the button's name starts with it (STEP Space).
		// Only lines named in capitals (or with signs, like + and ▼) are about buttons.
		static string Find(string[] topicIds, string name, bool anyCase, bool exact)
		{
			foreach (string id in topicIds)
			{
				HelpTopics.Topic topic = HelpTopics.Find(id);
				if (topic == null) continue;

				foreach (HelpTopics.Block block in topic.Blocks)
				{
					if (block.Kind is not (HelpTopics.BlockKind.Item or HelpTopics.BlockKind.Keys) || block.Key == null) continue;
					foreach (string part in block.Key.Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries))
					{
						string keyName = StyledChar.RemoveStyles(part).Trim();
						if (keyName.Length == 0 || keyName.Any(char.IsLower)) continue;
						if (exact ? name == keyName : name.StartsWith(keyName + " ")) return block.Text;
					}
				}
			}

			return null;
		}

		static (string text, float fontSize) boxFor;
		static List<string> boxLines;
		static float boxTextWidth;

		// Under the button, or above it if there's no room, and always on the screen
		static void DrawBox(string text, Bounds2D button)
		{
			UIThemeDLS theme = ActiveUITheme;
			float fontSize = theme.FontSizeRegular;
			float lineHeight = fontSize * 1.35f;
			float pad = 0.8f;
			if (boxFor != (text, fontSize)) // (measured again only when the hint or the theme changes)
			{
				boxLines = PreferencesMenu.WrapText(text, MaxWidth, fontSize, theme.FontRegular);
				boxTextWidth = boxLines.Max(l => UI.CalculateTextSize(l, fontSize, theme.FontRegular).x);
				boxFor = (text, fontSize);
			}

			List<string> lines = boxLines;
			float textWidth = boxTextWidth;
			Vector2 size = new(textWidth + pad * 2, lines.Count * lineHeight + pad * 2);

			float gap = 0.5f;
			float top = button.Bottom - gap;
			if (top - size.y < 0) top = button.Top + gap + size.y;
			top = Mathf.Clamp(top, size.y, UI.Height);
			float left = Mathf.Clamp(button.Centre.x - size.x / 2, 0, UI.Width - size.x);

			Box = Bounds2D.CreateFromTopLeftAndSize(new Vector2(left, top), size);
			UISize = new Vector2(UI.Width, UI.Height);
			UI.StartNewLayer();
			UI.DrawPanel(new Bounds2D(Box.Min - Vector2.one * 0.15f, Box.Max + Vector2.one * 0.15f), new Color(1, 1, 1, 0.25f));
			UI.DrawPanel(Box, theme.MenuPanelCol);
			float y = top - pad;
			foreach (string line in lines)
			{
				UI.DrawText(line, theme.FontRegular, fontSize, new Vector2(left + pad, y - lineHeight / 2), Anchor.TextCentreLeft, Color.white);
				y -= lineHeight;
			}
		}
	}
}
