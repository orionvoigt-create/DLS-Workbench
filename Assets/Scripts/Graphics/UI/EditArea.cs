using DLS.Game;
using Seb.Types;
using Seb.Vis.UI;
using UnityEngine;

namespace DLS.Graphics
{
	// The part of the screen where the chip can be seen: everything that isn't covered by the parts panel or the bars at the top
	public static class EditArea
	{
		const float ScreenHeight = UI.Width * 9 / 16f; // (in UI units)

		public static Bounds2D GetBounds(Project project)
		{
			bool customizing = UIDrawer.ActiveMenu == UIDrawer.MenuType.ChipCustomization;
			float left = customizing ? 0 : PartsPanel.GetWidth(project);
			float bottom = 0;
			float top = ScreenHeight - (customizing ? 0 : UIDrawer.GetTopBarHeight(project));
			return new Bounds2D(new Vector2(left, bottom), new Vector2(UI.Width, Mathf.Max(top, bottom + 1)));
		}
	}
}
