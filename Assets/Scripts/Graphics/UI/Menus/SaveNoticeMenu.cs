using System;
using System.Collections.Generic;
using DLS.Game;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;

namespace DLS.Graphics
{
	// Before SAVE on an opened chip, when the change reaches the chips that it's used in: what will change and where, then CANCEL or CONTINUE
	public static class SaveNoticeMenu
	{
		const float Width = 52;
		const int MaxLinesShown = 12;
		static readonly string[] buttonNames = { "CANCEL", "CONTINUE" };
		static readonly bool[] buttonStates = { true, true };

		static List<string> lines = new();
		static Action onContinue;

		public static IReadOnlyList<string> Lines => lines;
		public static Bounds2D PanelBounds { get; private set; }

		public static void Open(List<string> changes, Action whenContinued)
		{
			lines = changes ?? new List<string>();
			onContinue = whenContinued;
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.SaveNotice);
		}

		public static void DrawMenu()
		{
			MenuHelper.DrawBackgroundOverlay();
			DrawSettings.UIThemeDLS theme = DrawSettings.ActiveUITheme;
			float fontSize = theme.FontSizeRegular;
			float lineHeight = fontSize * 1.45f;

			using (UI.BeginBoundsScope(true))
			{
				Draw.ID panelID = UI.ReservePanel();
				Vector2 topLeft = UI.Centre + new Vector2(-Width / 2, 14);

				UI.DrawText("Saving will change the chips it's used in", theme.FontBold, fontSize, topLeft, Anchor.TopLeft, Color.white);
				topLeft.y -= lineHeight * 1.6f;

				// (each change on its own lines, broken to fit; after many, the rest is counted)
				int shown = 0;
				for (int i = 0; i < lines.Count; i++)
				{
					List<string> wrapped = PreferencesMenu.WrapText(lines[i], Width - 2, fontSize, theme.FontRegular);
					if (shown + wrapped.Count > MaxLinesShown)
					{
						UI.DrawText($"…and {lines.Count - i} more", theme.FontRegular, fontSize, topLeft, Anchor.TopLeft, ColHelper.MakeCol(0.6f));
						topLeft.y -= lineHeight;
						break;
					}

					for (int w = 0; w < wrapped.Count; w++)
					{
						UI.DrawText((w == 0 ? "• " : "  ") + wrapped[w], theme.FontRegular, fontSize, topLeft, Anchor.TopLeft, new Color(1, 0.8f, 0.35f));
						topLeft.y -= lineHeight;
						shown++;
					}
				}

				// (a way back, in case: also broken into lines, so the panel stays the same width)
				topLeft.y -= lineHeight * 0.5f;
				foreach (string line in PreferencesMenu.WrapText("An earlier save can be brought back with OLDER SAVES in the library.", Width, fontSize * 0.9f, theme.FontRegular))
				{
					UI.DrawText(line, theme.FontRegular, fontSize * 0.9f, topLeft, Anchor.TopLeft, ColHelper.MakeCol(0.6f));
					topLeft.y -= lineHeight * 0.9f;
				}

				topLeft.y -= lineHeight * 0.5f;

				int button = UI.HorizontalButtonGroup(buttonNames, buttonStates, theme.ButtonTheme, topLeft, Width, DrawSettings.DefaultButtonSpacing, 0, Anchor.TopLeft);
				if (KeyboardShortcuts.CancelShortcutTriggered) button = 0;
				else if (KeyboardShortcuts.ConfirmShortcutTriggered) button = 1;

				MenuHelper.DrawReservedMenuPanel(panelID, UI.GetCurrentBoundsScope());
				PanelBounds = Bounds2D.Grow(UI.GetCurrentBoundsScope(), DrawSettings.PanelUIPadding);
				if (button == -1) return;

				UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
				Action action = onContinue;
				onContinue = null;
				if (button == 1) action?.Invoke();
			}
		}
	}
}
