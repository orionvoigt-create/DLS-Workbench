using System.Linq;
using DLS.Game;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// Displayed while looking inside of a chip (VIEW, or zooming into it): the inside runs live as part of the outer chip, and is only looked at.
	// (to change a chip or switch its inputs, OPEN it: see PageBar)
	public static class ViewedChipsBar
	{
		const float pad = 0.75f;
		static readonly Color editingCol = new(1, 0.8f, 0.35f);

		public static void DrawViewedChipsBanner(Project project, float topBarHeight)
		{
			Vector2 topLeft = UI.TopLeft + Vector2.down * topBarHeight;
			bool isEditing = project.CanEditViewedChip;

			UI.DrawPanel(topLeft, new Vector2(UI.Width, InfoBarHeight), ActiveUITheme.InfoBarCol, Anchor.TopLeft);

			Vector2 pos = new(pad, topLeft.y - InfoBarHeight / 2);
			UI.DrawText(project.viewedChipsString, ActiveUITheme.FontBold, ActiveUITheme.ButtonTheme.fontSize, pos, Anchor.TextCentreLeft, isEditing ? editingCol : Color.white);

			Vector2 buttonSize = new(8, InfoBarHeight - pad);
			Vector2 buttonCentreRight = new(UI.Width - pad, pos.y);
			bool ignoreInputs = ContextMenu.HasFocus();

			bool backButtonPressed = DrawButton("Back");
			bool saveButtonPressed = isEditing && DrawButton("Save"); // (only if it's being edited some other way, such as bringing back an older save)

			// (while editing, escape is used for cancelling things instead)
			if (backButtonPressed || (!isEditing && KeyboardShortcuts.CancelShortcutTriggered)) GoBack(project);
			else if (saveButtonPressed) UIDrawer.SetActiveMenu(UIDrawer.MenuType.ChipSave);

			bool DrawButton(string text)
			{
				bool isPressed = UI.Button(text, ActiveUITheme.ChipButton, buttonCentreRight, buttonSize, true, false, false, Anchor.CentreRight, ignoreInputs: ignoreInputs);
				buttonCentreRight.x -= buttonSize.x + pad / 2;
				return isPressed;
			}
		}

		static void GoBack(Project project)
		{
			if (!project.CanEditViewedChip || !project.ActiveChipHasUnsavedChanges())
			{
				project.ReturnToPreviousViewedChip();
				return;
			}

			UnsavedChangesPopup.OpenPopup(UnsavedChangesPopup.DescribeUnsavedChips(new[] { project.ViewedChip }), SaveAndGoBack, project.ReturnToPreviousViewedChip);

			void SaveAndGoBack()
			{
				project.SaveViewedChip();
				project.ReturnToPreviousViewedChip();
			}
		}
	}
}
