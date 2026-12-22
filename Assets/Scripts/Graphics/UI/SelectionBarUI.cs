using System;
using DLS.Game;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// Toolbar for arranging things, which is shown while multiple parts are selected
	public static class SelectionBarUI
	{
		const float Height = 3;
		const float DistanceFromBottomBar = 1;
		const float Pad = 0.3f;
		const float ButtonSpacing = 0.25f;
		const float GroupSpacing = 1.4f;

		readonly struct Item
		{
			public readonly string Text;
			public readonly Action<ChipInteractionController> OnPress; // (null if this is just a label, which is also the start of a new group)
			public readonly float SpaceBefore;

			public Item(string text, Action<ChipInteractionController> onPress, bool isStartOfGroup = false)
			{
				Text = text;
				OnPress = onPress;
				SpaceBefore = isStartOfGroup ? GroupSpacing : ButtonSpacing;
			}

			public float Width => UI.CalculateTextSize(Text, ActiveUITheme.FontSizeRegular, ActiveUITheme.FontRegular).x + 1.4f;
		}

		static readonly Item[] items =
		{
			new("ALIGN", null),
			new("LEFT", c => c.AlignSelection(PartArranger.Edge.Left)),
			new("RIGHT", c => c.AlignSelection(PartArranger.Edge.Right)),
			new("TOP", c => c.AlignSelection(PartArranger.Edge.Top)),
			new("BOTTOM", c => c.AlignSelection(PartArranger.Edge.Bottom)),
			new("SPACE", null, true),
			new("ACROSS", c => c.SpaceSelection(0)),
			new("DOWN", c => c.SpaceSelection(1)),
			new("TIDY WIRES", c => c.TidySelection(), true),
			new("AREA", c => c.CreateAreaAroundSelection()),
			new("MAKE CHIP", c => c.MakeChipFromSelection())
		};

		// Amount of space that's being used above the bottom bar
		public static float GetOccupiedHeight(Project project) => IsVisible(project) ? Height + DistanceFromBottomBar : 0;

		static bool IsVisible(Project project)
		{
			ChipInteractionController controller = project.controller;
			return controller.SelectedElements.Count > 1 && controller.HasControl && !controller.IsPlacingOrMovingElementOrCreatingWire && !controller.IsCreatingSelectionBox;
		}

		public static void DrawBar(Project project)
		{
			if (!IsVisible(project)) return;

			bool ignoreInputs = ContextMenu.HasFocus() || InputHelper.IsMouseHeld(MouseButton.Middle);
			Action<ChipInteractionController> pressedAction = null;

			float width = Pad * 2 - ButtonSpacing;
			foreach (Item item in items) width += item.SpaceBefore + item.Width;

			Bounds2D area = EditArea.GetBounds(project);
			Vector2 centre = new(area.Centre.x, area.Bottom + DistanceFromBottomBar + Height / 2);
			UI.DrawPanel(centre, new Vector2(width, Height), ActiveUITheme.StarredBarCol);
			float x = centre.x - width / 2 + Pad - ButtonSpacing;

			foreach (Item item in items)
			{
				x += item.SpaceBefore;
				float itemWidth = item.Width;
				if (item.OnPress == null) UI.DrawText(item.Text, ActiveUITheme.FontRegular, ActiveUITheme.FontSizeRegular, new Vector2(x + itemWidth / 2, centre.y), Anchor.TextCentre, new Color(1, 1, 1, 0.45f));
				else if (UI.Button(item.Text, ActiveUITheme.ChipButton, new Vector2(x, centre.y), new Vector2(itemWidth, Height - Pad * 2), true, false, false, Anchor.CentreLeft, ignoreInputs: ignoreInputs)) pressedAction = item.OnPress;
				x += itemWidth;
			}

			pressedAction?.Invoke(project.controller);
		}
	}
}
