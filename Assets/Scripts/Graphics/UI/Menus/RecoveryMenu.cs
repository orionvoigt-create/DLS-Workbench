using System;
using System.Linq;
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
		static UnsavedWorkDescription[] unsavedChips;
		static string message;

		public static void Open(UnsavedWorkDescription[] contents)
		{
			unsavedChips = contents;
			string chips = GetName(0) + contents.Length switch
			{
				1 => string.Empty,
				2 => $" and {GetName(1)}",
				_ => $" and {contents.Length - 1} other chips"
			};
			message = $"The game was closed before you saved {chips}.\nYour changes from {DescribeTime(contents[0].Time)} are still here.";
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.Recovery);

			static string GetName(int index) => string.IsNullOrWhiteSpace(unsavedChips[index].ChipName) ? "a new chip" : unsavedChips[index].ChipName;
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
				if (button == 0)
				{
					UnsavedWork.Delete(project.description.ProjectName);
					return;
				}

				// (the chip that the player was looking at comes first in the list, so open that one last)
				foreach (UnsavedWorkDescription work in unsavedChips.Reverse())
				{
					project.OpenAsUnsaved(work.Chip, !project.chipLibrary.HasChip(work.ChipName));
				}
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