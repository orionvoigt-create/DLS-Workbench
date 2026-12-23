using DLS.Description;
using DLS.Game;
using DLS.SaveSystem;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// A bar at the bottom of the board with the seven simple gates: NAND, AND, OR, XOR, NOR, XNOR and NOT.
	// It can't be changed (the parts panel is for that); it can be collapsed to a small tab, or hidden in the preferences.
	public static class GatesBar
	{
		public const float Height = 3.2f;
		public const string CollapsedText = "GATES \u25b2"; // ▲
		const string CollapseText = "\u25bc"; // ▼
		const float Pad = 0.4f;
		static readonly Color hintCol = new(1, 0.8f, 0.35f);

		public static Bounds2D BarBounds { get; private set; }
		public static Bounds2D CollapseButtonBounds { get; private set; }
		public static readonly Bounds2D[] ButtonBounds = new Bounds2D[7];
		public static bool IsMouseOver { get; private set; } // (a chip picked from the bar is placed with a click on the board, not where the mouse is let go of)

		static AppSettings Settings => Main.ActiveAppSettings;

		public static bool IsShown(Project project) => !Settings.HideGatesBar && UIDrawer.ActiveMenu != UIDrawer.MenuType.ChipCustomization && !project.IsViewingPage;

		// How much of the bottom of the board it takes (nothing while it's collapsed to its tab)
		public static float GetHeight(Project project) => IsShown(project) && !Settings.GatesBarCollapsed ? Height : 0;

		public static void Draw(Project project, Bounds2D editArea, bool inOtherMenu)
		{
			IsMouseOver = false;
			if (!IsShown(project)) return;
			UIThemeDLS theme = ActiveUITheme;
			bool ignoreInputs = inOtherMenu || ContextMenu.HasFocus() || InputHelper.IsMouseHeld(MouseButton.Middle) || project.controller.IsCreatingSelectionBox;
			float bottom = RecorderPanel.GetHeight();

			if (Settings.GatesBarCollapsed)
			{
				if (UI.Button(CollapsedText, theme.ChipButton, new Vector2(editArea.Left + Pad, bottom + Pad), new Vector2(1, 0.6f), true, true, true, Anchor.BottomLeft, ignoreInputs: ignoreInputs)) SetCollapsed(false);
				CollapseButtonBounds = UI.PrevBounds;
				IsMouseOver = UI.MouseInsideBounds(CollapseButtonBounds);
				if (UI.MouseInsideBounds(CollapseButtonBounds) && !ignoreInputs) DrawHint("Show the bar with the gates", CollapseButtonBounds, Color.white);
				return;
			}

			BarBounds = new Bounds2D(new Vector2(editArea.Left, bottom), new Vector2(editArea.Right, bottom + Height));
			UI.DrawPanel(BarBounds, theme.StarredBarCol);
			IsMouseOver = UI.MouseInsideBounds(BarBounds);

			string[] chips = GateFinder.Find(project);
			ButtonTheme buttonTheme = theme.ChipButton;
			float buttonWidth = UI.CalculateTextSize("XNOR", buttonTheme.fontSize, buttonTheme.font).x + 2.4f;
			Vector2 size = new(buttonWidth, Height - Pad * 2);
			float x = editArea.Left + Pad;
			string hint = null;
			Color hintColour = Color.white;
			Bounds2D hintBounds = default;

			for (int i = 0; i < GateFinder.GateNames.Length; i++)
			{
				string gate = GateFinder.GateNames[i];
				string chip = chips[i];
				string reason = chip == null ? $"Make a chip that works like {gate}, and it shows here" : PartsPanel.GetDisabledReason(project, chip);

				bool pressed = UI.Button(gate, buttonTheme, new Vector2(x, bottom + Pad), size, reason == null, false, false, Anchor.BottomLeft, ignoreInputs: ignoreInputs);
				Hints.NotThisOne(); // (it has a hint of its own)
				ButtonBounds[i] = UI.PrevBounds;
				x = UI.PrevBounds.Right + Pad;

				if (pressed) PartsPanel.StartPlacing(project, chip);
				if (!ignoreInputs && UI.MouseInsideBounds(ButtonBounds[i]))
				{
					hintBounds = ButtonBounds[i];
					if (reason != null) (hint, hintColour) = (reason, hintCol);
					else if (!ChipNameIs(chip, gate)) hint = chip; // (the project's chip for it has another name)
				}
			}

			if (UI.Button(CollapseText, buttonTheme, new Vector2(x + Pad, bottom + Pad), new Vector2(size.y, size.y), true, false, false, Anchor.BottomLeft, ignoreInputs: ignoreInputs)) SetCollapsed(true);
			CollapseButtonBounds = UI.PrevBounds;
			if (!ignoreInputs && UI.MouseInsideBounds(CollapseButtonBounds)) (hint, hintColour, hintBounds) = ("Hide this bar (" + CollapsedText + " shows it again)", Color.white, CollapseButtonBounds);

			if (hint != null) DrawHint(hint, hintBounds, hintColour);
		}

		static bool ChipNameIs(string chip, string gate) => string.Equals(chip, gate, System.StringComparison.OrdinalIgnoreCase);

		static void SetCollapsed(bool collapsed)
		{
			Main.ActiveAppSettings.GatesBarCollapsed = collapsed;
			Saver.SaveAppSettings(Main.ActiveAppSettings);
		}

		// A box just above the button, kept on the screen
		static void DrawHint(string text, Bounds2D button, Color col)
		{
			UIThemeDLS theme = ActiveUITheme;
			UI.StartNewLayer();
			Vector2 textSize = UI.CalculateTextSize(text, theme.FontSizeRegular, theme.FontRegular);
			Vector2 boxSize = textSize + new Vector2(2, 1.2f);
			float left = Mathf.Clamp(button.Left, 0, UI.Width - boxSize.x);
			Bounds2D box = Bounds2D.CreateFromTopLeftAndSize(new Vector2(left, button.Top + Pad + boxSize.y), boxSize);
			UI.DrawPanel(box, theme.MenuPanelCol);
			UI.DrawText(text, theme.FontRegular, theme.FontSizeRegular, box.Centre, Anchor.TextCentre, col);
		}
	}
}
