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
			float bottom = customizing ? 0 : RecorderPanel.GetHeight() + GatesBar.GetHeight(project);
			float right = UI.Width - (customizing ? 0 : FaultsPanel.GetWidth() + MpuWindow.GetWidth());
			float top = ScreenHeight - (customizing ? 0 : UIDrawer.GetTopBarHeight(project));
			return new Bounds2D(new Vector2(left, bottom), new Vector2(right, Mathf.Max(top, bottom + 1)));
		}

		// Where the panels at the right (FAULTS, the MPU window) end at the bottom: on the recorder, next to the gates bar
		public static float GetPanelsBottom(Project project) => UIDrawer.ActiveMenu == UIDrawer.MenuType.ChipCustomization ? 0 : RecorderPanel.GetHeight();

		// The same area in pixels (the UI keeps a 16:9 shape, with bars at the sides of the window if needed)
		public static Bounds2D GetScreenBounds(Project project)
		{
			float scale = Mathf.Min(Screen.width / UI.Width, Screen.height / ScreenHeight);
			Vector2 offset = new((Screen.width - UI.Width * scale) / 2, (Screen.height - ScreenHeight * scale) / 2);
			Bounds2D area = GetBounds(project);
			return new Bounds2D(offset + area.Min * scale, offset + area.Max * scale);
		}
	}
}
