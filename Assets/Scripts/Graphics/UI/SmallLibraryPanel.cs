using System.Collections.Generic;
using DLS.Game;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// Small version of the library, used by the menus for choosing a folder or a chip
	public static class SmallLibraryPanel
	{
		const float InfoHeight = 2;

		static readonly Color titleTextCol = ColHelper.MakeCol("#3CD168");
		static readonly Color titleBackgroundCol = ColHelper.MakeCol("#1D1D1D");
		static readonly Color infoTextCol = ColHelper.MakeCol(0.6f);

		public static bool IsScrolling { get; private set; }

		// Info is an optional line of text below the title. The list is scrolled to show the given row (if it's not -1).
		public static MenuHelper.CancelConfirmResult Draw(UIHandle scrollbarID, string title, string info, List<ChipLibraryMenu.Row> rows, UI.ScrollViewDrawElementFunc drawRow, int scrollToRow, string confirmName, bool canConfirm)
		{
			MenuHelper.DrawBackgroundOverlay();

			Vector2 size = new(38, 43);
			Bounds2D panel = Bounds2D.CreateFromCentreAndSize(UI.Centre + Vector2.up, size);
			MenuHelper.DrawReservedMenuPanel(UI.ReservePanel(), panel, false);
			Bounds2D content = Bounds2D.Shrink(panel, 1);

			// Title
			MenuHelper.DrawCentredTextWithBackground(title, content.TopLeft, new Vector2(content.Width, ButtonHeight), Anchor.TopLeft, titleTextCol, titleBackgroundCol, true);

			// Folders and chips
			float spacing = ButtonHeight + DefaultButtonSpacing * 2;
			Bounds2D listBounds = new(content.Min + Vector2.up * spacing, content.Max + Vector2.down * spacing);

			if (info != null)
			{
				MenuHelper.DrawText(info, listBounds.CentreTop + Vector2.down * (InfoHeight / 2 - DefaultButtonSpacing), Anchor.TextCentre, infoTextCol);
				listBounds = new Bounds2D(listBounds.Min, listBounds.Max + Vector2.down * InfoHeight);
			}

			ScrollBarState scrollState = UI.GetScrollbarState(scrollbarID);
			IsScrolling = scrollState.isDragging;
			if (scrollToRow != -1) ChipLibraryMenu.ScrollToRow(scrollState, scrollToRow, listBounds.Height);

			UI.DrawScrollView(scrollbarID, listBounds.TopLeft, listBounds.Size, UILayoutHelper.DefaultSpacing, Anchor.TopLeft, ActiveUITheme.ScrollTheme, drawRow, rows.Count);

			// Buttons
			Vector2 buttonsTopLeft = content.BottomLeft + Vector2.up * ButtonHeight;
			int buttonIndex = MenuHelper.DrawButtonPair("BACK", confirmName, buttonsTopLeft, content.Width, false, true, canConfirm);

			if (buttonIndex == 0 || KeyboardShortcuts.CancelShortcutTriggered) return MenuHelper.CancelConfirmResult.Cancel;
			if (buttonIndex == 1 || (KeyboardShortcuts.ConfirmShortcutTriggered && canConfirm)) return MenuHelper.CancelConfirmResult.Confirm;
			return MenuHelper.CancelConfirmResult.None;
		}
	}
}