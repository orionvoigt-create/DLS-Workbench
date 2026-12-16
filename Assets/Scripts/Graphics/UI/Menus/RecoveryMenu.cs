using System;
using DLS.Description;
using DLS.Game;
using DLS.SaveSystem;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;

namespace DLS.Graphics
{
	// Shown when opening a project if the game was closed last time before the changes to a chip were saved
	public static class RecoveryMenu
	{
		static UnsavedWorkDescription unsavedWork;
		static string message;

		public static void Open(UnsavedWorkDescription contents)
		{
			unsavedWork = contents;
			string chip = string.IsNullOrWhiteSpace(contents.ChipName) ? "a new chip" : contents.ChipName;
			message = $"The game was closed before you saved {chip}.\nYour changes from {DescribeTime(contents.Time)} are still here.";
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.Recovery);
		}

		public static void DrawMenu()
		{
			DrawSettings.UIThemeDLS theme = DrawSettings.ActiveUITheme;
			MenuHelper.DrawBackgroundOverlay();

			using (UI.BeginBoundsScope(true))
			{
				Draw.ID panelID = UI.ReservePanel();
				Draw.ID textBGPanelID = UI.ReservePanel();
				UI.DrawText(message, theme.FontRegular, theme.FontSizeRegular, UI.Centre + Vector2.up * 5, Anchor.TextCentre, Color.white);
				UI.ModifyPanel(textBGPanelID, Bounds2D.Grow(UI.PrevBounds, 1.5f), ColHelper.MakeCol(0.11f));

				Vector2 topLeft = UI.PrevBounds.BottomLeft + Vector2.down * 1;
				int button = MenuHelper.DrawButtonPair("THROW IT AWAY", "GET IT BACK", topLeft, UI.PrevBounds.Width, false);
				MenuHelper.DrawReservedMenuPanel(panelID, UI.GetCurrentBoundsScope());

				if (button == -1) return;

				UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
				Project project = Project.ActiveProject;
				if (button == 0) UnsavedWork.Delete(project.description.ProjectName);
				else project.OpenAsUnsaved(unsavedWork.Chip, !project.chipLibrary.HasChip(unsavedWork.ChipName));
			}
		}

		public static string DescribeTime(DateTime time)
		{
			int daysAgo = (DateTime.Now.Date - time.Date).Days;
			string day = daysAgo switch
			{
				0 => "today",
				1 => "yesterday",
				_ => time.ToString(time.Year == DateTime.Now.Year ? "d MMM" : "d MMM yyyy")
			};
			return $"{day} {time:HH:mm}";
		}
	}
}