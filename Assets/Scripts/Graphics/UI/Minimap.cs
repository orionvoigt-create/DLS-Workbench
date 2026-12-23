using System.Collections.Generic;
using DLS.Description;
using DLS.Game;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// Small overview of the whole chip, which is shown while only a part of it can be seen. Can be clicked to move around.
	public static class Minimap
	{
		const float MaxWidth = 20;
		const float MaxHeight = 14;
		const float Margin = 0.7f;
		const float Padding = 0.5f;

		static readonly Color backgroundCol = new(0.11f, 0.11f, 0.11f, 0.92f);
		static readonly Color wireCol = new(0.5f, 0.5f, 0.5f, 0.6f);
		static readonly Color pinCol = new(0.85f, 0.85f, 0.85f);

		// Positions of the wires are remembered for a moment, since large chips have thousands of wire points
		const float UpdateInterval = 0.15f;
		static readonly List<(Vector2 a, Vector2 b, bool isBus)> wireSegments = new();
		static Bounds2D content;
		static DevChipInstance contentChip;
		static float contentTime;
		static int contentWireCount, contentElementCount;

		static bool isDragging;
		static Bounds2D uiBounds;

		public static bool IsVisible(Project project) => !project.description.Prefs_HideMinimap && !FitsOnScreen(project);

		static bool FitsOnScreen(Project project)
		{
			UpdateContent(project.ViewedChip);
			if (content.Size.x <= 0 || content.Size.y <= 0) return true;

			Bounds2D view = GetView(project);
			float tolerance = Mathf.Max(content.Width, content.Height) * 0.02f;
			return view.Left <= content.Left + tolerance && view.Right >= content.Right - tolerance && view.Bottom <= content.Bottom + tolerance && view.Top >= content.Top - tolerance;
		}

		// Part of the world that can currently be seen (and isn't covered by the bars at the top and bottom)
		static Bounds2D GetView(Project project)
		{
			float unitsPerUIUnit = InputHelper.WorldCam.orthographicSize * 2 / (Screen.height * UI.Width / Screen.width);
			Vector2 centre = InputHelper.WorldCam.transform.position;
			Vector2 halfSize = new Vector2(InputHelper.WorldCam.orthographicSize * Screen.width / Screen.height, InputHelper.WorldCam.orthographicSize);
			float top = UIDrawer.GetTopBarHeight(project) * unitsPerUIUnit;
			Bounds2D area = EditArea.GetBounds(project);
			return new Bounds2D(centre - halfSize + new Vector2(area.Left, area.Bottom) * unitsPerUIUnit, centre + halfSize + Vector2.down * top);
		}

		static void UpdateContent(DevChipInstance chip)
		{
			bool isSameContent = chip == contentChip && chip.Wires.Count == contentWireCount && chip.Elements.Count == contentElementCount;
			if (isSameContent && Time.time - contentTime < UpdateInterval && Time.time >= contentTime) return;

			contentChip = chip;
			contentTime = Time.time;
			contentWireCount = chip.Wires.Count;
			contentElementCount = chip.Elements.Count;

			content = Bounds2D.CreateEmpty();
			foreach (IMoveable element in chip.Elements) content = Bounds2D.Grow(content, element.BoundingBox);

			wireSegments.Clear();

			foreach (WireInstance wire in chip.Wires)
			{
				Vector2 previous = wire.GetWirePoint(0);

				for (int i = 1; i < wire.WirePointCount; i++)
				{
					Vector2 point = wire.GetWirePoint(i);
					wireSegments.Add((previous, point, wire.bitCount != PinBitCount.Bit1));
					content = Bounds2D.Grow(content, point);
					previous = point;
				}
			}
		}

		public static void Draw(Project project, float topBarHeight)
		{
			if (KeyboardShortcuts.ToggleMinimapShortcutTriggered) Toggle(project);

			if (!IsVisible(project))
			{
				isDragging = false;
				return;
			}

			// ---- Layout ----
			float scale = Mathf.Min((MaxWidth - Padding * 2) / content.Width, (MaxHeight - Padding * 2) / content.Height);
			Vector2 size = Vector2.Max(content.Size * scale + Vector2.one * Padding * 2, Vector2.one * 3);
			float right = UI.Width - FaultsPanel.GetWidth() - MpuWindow.GetWidth() - Margin; // (left of the list of faults or the MPU window, if one is open)
			float top = UI.Height - topBarHeight - Margin - (CompareOverlay.IsShowing(Project.ActiveProject) ? CompareOverlay.BarHeight : 0); // (below the bar for COMPARE, if it's there)
			uiBounds = new Bounds2D(new Vector2(right - size.x, top - size.y), new Vector2(right, top));

			HandleInput(scale);

			// ---- Draw ----
			Seb.Vis.Draw.StartLayer(Vector2.zero, 1, true);
			UI.DrawPanel(uiBounds.Centre, size + Vector2.one * 0.25f, Color.black);
			UI.DrawPanel(uiBounds.Centre, size, backgroundCol);

			using (UI.CreateMaskScope(uiBounds))
			{
				foreach (IMoveable element in project.ViewedChip.Elements)
				{
					if (element is NoteInstance { IsArea: true } area) DrawBox(area.BoundingBox, WithAlpha(NoteDrawer.GetColour(area.Colour), 0.3f));
				}

				foreach ((Vector2 a, Vector2 b, bool isBus) in wireSegments)
				{
					const float minLength = 0.1f; // (shorter than a pixel)
					if (((a - b) * scale).sqrMagnitude > minLength * minLength) UI.DrawLine(ToMap(a), ToMap(b), isBus ? 0.14f : 0.07f, wireCol);
				}

				foreach (IMoveable element in project.ViewedChip.Elements)
				{
					if (element is SubChipInstance subChip) DrawBox(subChip.BoundingBox, GetChipColour(subChip));
					else if (element is DevPinInstance) DrawBox(element.BoundingBox, pinCol);
					else if (element is NoteInstance { IsArea: false } note) DrawBox(note.BoundingBox, WithAlpha(NoteDrawer.GetColour(note.Colour), 0.6f));
				}

				// What can be seen right now
				Bounds2D view = GetView(project);
				DrawFrame(new Bounds2D(ToMap(view.Min), ToMap(view.Max)), 0.16f, Color.white);
			}

			UI.OverridePreviousBounds(uiBounds);

			Vector2 ToMap(Vector2 world) => uiBounds.Centre + (world - content.Centre) * scale;

			void DrawBox(Bounds2D box, Color col)
			{
				const float minSize = 0.25f;
				UI.DrawPanel(ToMap(box.Centre), Vector2.Max(box.Size * scale, Vector2.one * minSize), col);
			}
		}

		static void HandleInput(float scale)
		{
			Vector2 mousePos = UI.ScreenToUISpace(InputHelper.MousePos);
			if (InputHelper.IsMouseDownThisFrame(MouseButton.Left) && uiBounds.PointInBounds(mousePos) && !ContextMenu.IsOpen) isDragging = true;
			if (!InputHelper.IsMouseHeld(MouseButton.Left)) isDragging = false;
			if (!isDragging) return;

			mousePos = Vector2.Max(uiBounds.Min, Vector2.Min(uiBounds.Max, mousePos));
			CameraController.MoveTo(content.Centre + (mousePos - uiBounds.Centre) / scale);
		}

		static void Toggle(Project project)
		{
			project.description.Prefs_HideMinimap = !project.description.Prefs_HideMinimap;
			project.UpdateAndSaveProjectDescription();

			if (project.description.Prefs_HideMinimap) Toast.Show($"Minimap is off. Press {CommandKeys.GetName(Command.ToggleMinimap)} to turn it on again");
			else Toast.Show(IsVisible(project) ? "Minimap is on" : "Minimap is on. It appears when the chip doesn't fit on the screen");
		}

		static Color GetChipColour(SubChipInstance chip)
		{
			Color col = chip.Description.Colour;
			return ColHelper.Luminance(col) < 0.12f ? Color.Lerp(WithAlpha(col, 1), Color.white, 0.3f) : WithAlpha(col, 1);
		}

		static void DrawFrame(Bounds2D box, float thickness, Color col)
		{
			UI.DrawPanel(new Bounds2D(new Vector2(box.Left, box.Top - thickness), box.Max), col);
			UI.DrawPanel(new Bounds2D(box.Min, new Vector2(box.Right, box.Bottom + thickness)), col);
			UI.DrawPanel(new Bounds2D(box.Min, new Vector2(box.Left + thickness, box.Top)), col);
			UI.DrawPanel(new Bounds2D(new Vector2(box.Right - thickness, box.Bottom), box.Max), col);
		}

		static Color WithAlpha(Color col, float alpha) => new(col.r, col.g, col.b, alpha);
	}
}
