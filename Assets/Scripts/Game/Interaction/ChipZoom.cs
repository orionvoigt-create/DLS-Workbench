using System.Linq;
using DLS.Description;
using DLS.Graphics;
using Seb.Types;
using UnityEngine;

namespace DLS.Game
{
	// With the setting "Zoom into chips" on, scrolling in on a chip that fills most of the view opens it in place, and scrolling out of it goes back out.
	// The inside of the chip is shown where its body was on the screen, so that it looks like one long zoom.
	public static class ChipZoom
	{
		public const float OpenAt = 0.6f; // (part of the view's height or width that the chip's body fills)
		public const float CloseAt = 0.4f; // (far from OpenAt, so that small steps back and forth don't open and leave the chip in turn)

		public static bool Enabled => Main.ActiveAppSettings.ZoomIntoChips;

		// Everything that's inside the chip (its parts, pins and wires)
		public static Bounds2D InsideBounds(DevChipInstance chip) => CameraController.ContentBounds(chip);

		// (after scrolling zoomed the view, with the mouse at the given place; zoomWanted is where the scroll would have taken it without the limits)
		public static void AfterZoom(Vector2 mouseWorld, float zoomBefore, float zoomWanted)
		{
			Project project = Project.ActiveProject;
			if (!Enabled || zoomWanted == zoomBefore || project == null) return;
			if (project.controller.IsPlacingOrMovingElementOrCreatingWire || project.controller.IsCreatingSelectionBox) return;

			if (zoomWanted < zoomBefore) TryOpen(project, mouseWorld);
			else TryLeave(project, zoomWanted);
		}

		static void TryOpen(Project project, Vector2 mouseWorld)
		{
			SubChipInstance chip = project.ViewedChip.GetSubchips().LastOrDefault(s => s.ChipType == ChipType.Custom && Body(s).PointInBounds(mouseWorld));
			if (chip == null || Fill(Body(chip).Size, CameraController.activeView.OrthoSize) < OpenAt) return;
			if (project.ViewedChip.SimChip?.GetSubChipFromID(chip.ID) == null) return; // (a part that isn't running yet)

			Bounds2D body = Body(chip);
			CameraController.ViewState outside = CameraController.activeView;
			int depth = project.ActiveTab.ViewStack.Count;
			project.EnterViewMode(chip);
			if (project.ActiveTab.ViewStack.Count == depth) return;

			// (if the inside is too large to be shown that small, it's shown as small as possible, in the same place)
			Bounds2D inside = InsideBounds(project.ViewedChip);
			float zoom = ClampZoom(outside.OrthoSize / Scale(body, inside));
			CameraController.SetViewOfViewedChip(inside.Centre - (body.Centre - outside.Pos) * (zoom / outside.OrthoSize), zoom);
		}

		static void TryLeave(Project project, float zoomWanted)
		{
			if (!project.IsLookingInside) return;

			DevChipInstance chip = project.ViewedChip;
			DevChipInstance outsideChip = project.ActiveTab.ViewStack.ElementAt(1);
			if (!outsideChip.TryGetSubChipByID(chip.PartID, out SubChipInstance part)) return;

			// The size that the chip's body would have on the screen, with its inside where it is now
			Bounds2D body = Body(part);
			Bounds2D inside = InsideBounds(chip);
			CameraController.ViewState view = CameraController.activeView;
			float outsideZoom = view.OrthoSize * Scale(body, inside);
			bool atLimit = zoomWanted > CameraController.zoomRange.y && view.OrthoSize >= CameraController.zoomRange.y; // (a chip whose inside is too large to get that small)
			if (Fill(body.Size, outsideZoom) >= CloseAt && !atLimit) return;

			if (project.CanEditViewedChip && project.ActiveChipHasUnsavedChanges())
			{
				Toast.Show("Save or undo your changes to go back out");
				return;
			}

			// (the body goes where the inside was, or, from a chip that's too large for that, to a size where it doesn't open again straight away)
			if (Fill(body.Size, outsideZoom) >= CloseAt) outsideZoom = Fill(body.Size, 1) / (CloseAt * 0.9f);
			outsideZoom = ClampZoom(outsideZoom);
			project.ReturnToPreviousViewedChip();
			CameraController.SetViewOfViewedChip(body.Centre - (inside.Centre - view.Pos) * (outsideZoom / view.OrthoSize), outsideZoom);
		}

		static float ClampZoom(float zoom) => Mathf.Clamp(zoom, CameraController.zoomRange.x, CameraController.zoomRange.y);

		static Bounds2D Body(SubChipInstance chip) => Bounds2D.CreateFromCentreAndSize(chip.Position, chip.Size);

		// How much of the view (its height or width, whichever is filled more) something of the given size fills
		static float Fill(Vector2 size, float orthoSize)
		{
			float aspect = Screen.width / (float)Mathf.Max(1, Screen.height);
			return Mathf.Max(size.y / (orthoSize * 2), size.x / (orthoSize * 2 * aspect));
		}

		// Size of the chip's body for each unit of its inside, when the inside just fits in the body
		static float Scale(Bounds2D body, Bounds2D inside)
		{
			float min = DrawSettings.GridSize;
			return Mathf.Min(body.Width / Mathf.Max(inside.Width, min), body.Height / Mathf.Max(inside.Height, min));
		}
	}
}
