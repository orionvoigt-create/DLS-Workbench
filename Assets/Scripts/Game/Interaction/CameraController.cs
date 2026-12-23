using System;
using System.Collections.Generic;
using DLS.Graphics;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis.UI;
using UnityEngine;
using ContextMenu = DLS.Graphics.ContextMenu;
using Object = UnityEngine.Object;

namespace DLS.Game
{
	public static class CameraController
	{
		public const float StartupOrthoSize = 5;

		static readonly float zoomSpeed = 1f;
		static readonly bool zoomToMouse = true;
		public static readonly Vector2 zoomRange = new(0.2f, 256); // (far enough out to show the inside of a large chip where its small body was, when zooming into chips)
		static Camera camera;
		static Transform camT;
		static bool isMovingCamera;
		static bool isDragZoomingCamera;
		static Vector2 dragZoomMousePrev;

		static Vector2 mouseDragScreenPosOld;

		// The right button moves the view when it's dragged, and opens a menu when it's only clicked
		const float RightClickMaxMovement = 4; // (pixels)
		static bool isRightButtonPressed;
		static bool rightButtonIsDragging;
		static Vector2 rightButtonPressPos;
		static int rightClickFrame = -1;
		public static bool RightClickedThisFrame => rightClickFrame == Time.frameCount;

		// The view follows the mouse when something is dragged to the edge of the screen
		public const float EdgePanSpeed = 1.5f; // (times the zoom level, per second)
		const float EdgeZoneT = 0.03f;

		static ViewState customizeView = new();
		static ViewState mainMenuView = new();
		public static ViewState activeView;
		static Dictionary<string, ViewState> chipViewStateLookup = new();

		// Smooth movement to a different place
		const float FlightDuration = 0.3f;
		static ViewState flightView; // the view that's being moved (null if it isn't moving)
		static ViewState flightStart, flightTarget;
		static float flightStartTime;

		static bool CanMove => UIDrawer.ActiveMenu is UIDrawer.MenuType.None or UIDrawer.MenuType.BottomBarMenuPopup or UIDrawer.MenuType.ChipCustomization or UIDrawer.MenuType.Find;
		static bool CanZoom => CanMove;
		static bool CanStartNewInput => !InteractionState.MouseIsOverUI;

		static bool InChipView => UIDrawer.ActiveMenu != UIDrawer.MenuType.ChipCustomization;

		public static void Reset()
		{
			chipViewStateLookup = new Dictionary<string, ViewState>();
			customizeView = new ViewState();
			mainMenuView = new ViewState();
			activeView = new ViewState();
			flightView = null;

			camera = Object.FindAnyObjectByType<Camera>();
			camT = camera.transform;

			UpdateCameraState();
			camera.backgroundColor = DrawSettings.ActiveTheme.BackgroundCol;
		}

		// (when the theme changes)
		public static void UpdateBackground()
		{
			if (camera != null) camera.backgroundColor = DrawSettings.ActiveTheme.BackgroundCol;
		}

		public static void Update()
		{
			ViewState newActiveViewState = GetActiveViewState();
			if (activeView != newActiveViewState)
			{
				activeView = newActiveViewState;
			}
			else
			{
				if (KeyboardShortcuts.ResetCameraShortcutTriggered)
				{
					chipViewStateLookup.Remove(GetChipKey(Project.ActiveProject));
				}

				Vector2 mouseScreenPos = InputHelper.MousePos;
				Vector2 mouseWorldPos = camera.ScreenToWorldPoint(mouseScreenPos);

				UpdateFlight();
				HandleRightButton(mouseScreenPos);
				HandlePanInput(mouseScreenPos, mouseWorldPos);
				HandleZoomInput(mouseScreenPos);
				HandleEdgePanning(mouseScreenPos);
			}

			UpdateCameraState();
		}

		// Move smoothly to the given view of the current chip
		public static void FlyTo(ViewState target)
		{
			flightView = activeView;
			flightStart = activeView.Copy();
			flightTarget = target.Copy();
			flightStartTime = Time.time;
		}

		// Fit the whole chip on the screen
		public static void FrameAll()
		{
			flightView = null;
			chipViewStateLookup.Remove(GetChipKey(Project.ActiveProject));
		}

		// Move to something, and zoom if it's too small or too large to be seen well. Part of the screen may be covered on the left side (in addition to the parts panel).
		public static void FlyTo(Bounds2D target, float coveredWidthT = 0)
		{
			coveredWidthT += EditArea.GetBounds(Project.ActiveProject).Left / UI.Width;
			const float maxComfortableSize = 5.5f;
			float aspect = (float)Screen.width / Screen.height;
			float minSize = Mathf.Max(target.Height / 2, target.Width / 2 / (aspect * (1 - coveredWidthT))) * 1.4f;
			float orthoSize = Mathf.Clamp(activeView.OrthoSize, minSize, Mathf.Max(minSize, maxComfortableSize));
			orthoSize = Mathf.Clamp(orthoSize, zoomRange.x, zoomRange.y);

			FlyTo(new ViewState { OrthoSize = orthoSize, Pos = target.Centre + Vector2.left * (orthoSize * aspect * coveredWidthT) });
		}

		public static void MoveTo(Vector2 position)
		{
			flightView = null;
			MovePosition(position - activeView.Pos);
		}

		static void UpdateFlight()
		{
			if (flightView == null) return;

			// Let the player take over at any time
			bool isInterrupted = isMovingCamera || isDragZoomingCamera || (InputHelper.MouseScrollDelta.y != 0 && CanStartNewInput);

			if (flightView != activeView || isInterrupted)
			{
				flightView = null;
				return;
			}

			float t = Mathf.Clamp01((Time.time - flightStartTime) / FlightDuration);
			float easedT = t * t * (3 - 2 * t);
			activeView.Pos = Vector2.Lerp(flightStart.Pos, flightTarget.Pos, easedT);
			activeView.OrthoSize = Mathf.Lerp(flightStart.OrthoSize, flightTarget.OrthoSize, easedT);
			if (t >= 1) flightView = null;
		}

		// Pan with middle-mouse drag or alt+left-mouse drag
		static void HandlePanInput(Vector2 mouseScreenPos, Vector2 mouseWorldPos)
		{
			if (CanMove)
			{
				bool altLeftMouseDown = KeyboardShortcuts.CameraActionKeyHeld && InputHelper.IsMouseDownThisFrame(MouseButton.Left);
				bool middleMouseDown = InputHelper.IsMouseDownThisFrame(MouseButton.Middle);

				if ((altLeftMouseDown || middleMouseDown) && !isDragZoomingCamera)
				{
					mouseDragScreenPosOld = mouseScreenPos;
					isMovingCamera = CanStartNewInput;
					ContextMenu.CloseContextMenu();
				}

				if ((InputHelper.IsMouseHeld(MouseButton.Middle) || InputHelper.IsMouseHeld(MouseButton.Left) || (InputHelper.IsMouseHeld(MouseButton.Right) && rightButtonIsDragging)) && isMovingCamera)
				{
					Vector2 mouseWorldPosOld = camera.ScreenToWorldPoint(mouseDragScreenPosOld);
					MovePosition(mouseWorldPosOld - mouseWorldPos);
					mouseDragScreenPosOld = mouseScreenPos;
				}
			}

			// Release
			if (InputHelper.IsMouseUpThisFrame(MouseButton.Middle) || InputHelper.IsMouseUpThisFrame(MouseButton.Left))
			{
				isMovingCamera = false;
			}
		}

		// Dragging with the right button moves the view. If the mouse hardly moved, it was a click instead (which opens a menu)
		static void HandleRightButton(Vector2 mouseScreenPos)
		{
			// (a right-click while placing something only cancels that)
			bool isPlacing = Project.ActiveProject?.controller != null && Project.ActiveProject.controller.IsPlacingOrMovingElementOrCreatingWire;
			if (InputHelper.IsMouseDownThisFrame(MouseButton.Right) && !KeyboardShortcuts.CameraActionKeyHeld && CanStartNewInput && !isMovingCamera && !isPlacing)
			{
				isRightButtonPressed = true;
				rightButtonIsDragging = false;
				rightButtonPressPos = mouseScreenPos;
			}

			if (!isRightButtonPressed) return;

			if (!rightButtonIsDragging && CanMove && (mouseScreenPos - rightButtonPressPos).magnitude > RightClickMaxMovement)
			{
				rightButtonIsDragging = true;
				isMovingCamera = true;
				mouseDragScreenPosOld = rightButtonPressPos;
				ContextMenu.CloseContextMenu();
			}

			if (!InputHelper.IsMouseHeld(MouseButton.Right))
			{
				if (!rightButtonIsDragging) rightClickFrame = Time.frameCount;
				else isMovingCamera = false;
				isRightButtonPressed = false;
				rightButtonIsDragging = false;
			}
		}

		static void HandleEdgePanning(Vector2 mouseScreenPos)
		{
			ChipInteractionController controller = Project.ActiveProject?.controller;
			if (controller == null || !CanMove || isMovingCamera) return;
			bool isDragging = controller.IsCreatingWire || controller.IsMovingSelection || controller.IsCreatingSelectionBox || controller.IsPlacingElements || controller.isMovingWireEditPoint;
			if (!isDragging) return;

			Bounds2D area = EditArea.GetScreenBounds(Project.ActiveProject);
			if (!area.PointInBounds(mouseScreenPos)) return;

			float zone = Mathf.Max(12, Mathf.Min(area.Width, area.Height) * EdgeZoneT * 16 / 9f);
			Vector2 dir = Vector2.zero;
			if (mouseScreenPos.x < area.Left + zone) dir.x = -(1 - (mouseScreenPos.x - area.Left) / zone);
			else if (mouseScreenPos.x > area.Right - zone) dir.x = 1 - (area.Right - mouseScreenPos.x) / zone;
			if (mouseScreenPos.y < area.Bottom + zone) dir.y = -(1 - (mouseScreenPos.y - area.Bottom) / zone);
			else if (mouseScreenPos.y > area.Top - zone) dir.y = 1 - (area.Top - mouseScreenPos.y) / zone;
			if (dir == Vector2.zero) return;

			flightView = null;
			MovePosition(dir * (EdgePanSpeed * AppPrefs.Sens(Main.ActiveAppSettings.EdgePanSpeed) * activeView.OrthoSize * Time.deltaTime));
		}

		// Zoom with middle mouse scroll, or alt+right-mouse drag
		static void HandleZoomInput(Vector2 mouseScreenPos)
		{
			if (CanStartNewInput && CanZoom)
			{
				Vector2 mouseWorldPosAfterPanning = camera.ScreenToWorldPoint(mouseScreenPos);
				float zoomPrev = activeView.OrthoSize;
				float targetZoom = zoomPrev;
				bool scrollZoomed = false;

				if (isDragZoomingCamera)
				{
					Vector2 delta = mouseScreenPos - dragZoomMousePrev;
					dragZoomMousePrev = mouseScreenPos;
					float zoomDeltaRaw = -delta.magnitude * Mathf.Sign(Mathf.Abs(delta.x) > Mathf.Abs(delta.y) ? delta.x : -delta.y);
					float zoomDelta = zoomDeltaRaw / Screen.width * zoomSpeed * 5 * AppPrefs.Sens(Main.ActiveAppSettings.DragZoomSpeed) * zoomPrev;
					targetZoom = zoomPrev + zoomDelta;
				}
				// Scrolling zooms, or moves the view (depending on the setting, and the opposite while Ctrl is held). Sideways scrolling always moves the view.
				else if (CanMiddleMouseZoom())
				{
					Vector2 scroll = InputHelper.MouseScrollDelta;
					if (Main.ActiveAppSettings.InvertScroll) scroll.y = -scroll.y;
					bool scrollMoves = Main.ActiveAppSettings.ScrollMovesView && !InputHelper.CtrlIsHeld;
					const float scrollMoveSpeed = 0.15f; // (times the zoom level, per notch)
					Vector2 move = new(scroll.x, scrollMoves ? scroll.y : 0);
					if (move != Vector2.zero)
					{
						flightView = null;
						MovePosition(move * (zoomPrev * scrollMoveSpeed * AppPrefs.Sens(Main.ActiveAppSettings.ScrollSpeed)));
						mouseWorldPosAfterPanning = camera.ScreenToWorldPoint(mouseScreenPos);
					}

					if (!scrollMoves)
					{
						float deltaZoom = -scroll.y * zoomPrev * zoomSpeed * 0.1f * AppPrefs.Sens(Main.ActiveAppSettings.ZoomSpeed);
						targetZoom = zoomPrev + deltaZoom;
						scrollZoomed = scroll.y != 0;
					}
				}

				SetZoom(targetZoom);

				if (zoomPrev != activeView.OrthoSize)
				{
					ContextMenu.CloseContextMenu();

					// Adjust cam pos to centre zoom on mouse
					if (zoomToMouse && CanMove && !isDragZoomingCamera)
					{
						Vector2 mouseWorldPosAfterZoom = camera.ScreenToWorldPoint(mouseScreenPos);
						MovePosition(mouseWorldPosAfterPanning - mouseWorldPosAfterZoom);
					}
				}

				// (scrolling may open the chip under the mouse, or leave the one that's open)
				if (scrollZoomed) ChipZoom.AfterZoom(camera.ScreenToWorldPoint(mouseScreenPos), zoomPrev, targetZoom);


				// Alt-left mouse drag zoom
				if (InputHelper.IsMouseDownThisFrame(MouseButton.Right) && KeyboardShortcuts.CameraActionKeyHeld && !isMovingCamera)
				{
					isDragZoomingCamera = true;
					dragZoomMousePrev = mouseScreenPos;
				}
			}

			if (InputHelper.IsMouseUpThisFrame(MouseButton.Right))
			{
				isDragZoomingCamera = false;
			}
		}

		static bool CanMiddleMouseZoom()
		{
			// Scrolling may instead be used for adjusting spacing when placing multiple elements
			ChipInteractionController controller = Project.ActiveProject.controller;
			if (controller.ScrollAdjustsSpacing || (InputHelper.ShiftIsHeld && controller.IsPlacingElements)) return false;
			if (PanelParts.DialUnderMouse) return false; // (scrolling turns the DIAL)
			return InputHelper.IsMouseInGameWindow();
		}

		static void MovePosition(Vector2 delta)
		{
			activeView.Pos += delta;

			UpdateCameraState();
		}

		static void SetZoom(float zoom)
		{
			activeView.OrthoSize = Math.Clamp(zoom, zoomRange.x, zoomRange.y);

			UpdateCameraState();
		}

		static void UpdateCameraState()
		{
			Vector2 pos2D = activeView.Pos;
			camT.position = new Vector3(pos2D.x, pos2D.y, -10);
			camera.orthographicSize = activeView.OrthoSize;
		}

		static ViewState GetActiveViewState()
		{
			ViewState activeOld = activeView;
			ViewState activeViewNew;

			if (UIDrawer.ActiveMenu == UIDrawer.MenuType.ChipCustomization)
			{
				if (activeOld != customizeView)
				{
					customizeView = new ViewState();
				}

				activeViewNew = customizeView;
			}
			else if (UIDrawer.ActiveMenu == UIDrawer.MenuType.MainMenu)
			{
				activeViewNew = mainMenuView;
			}
			else
			{
				DevChipInstance viewedChip = Project.ActiveProject.ViewedChip;
				string viewedChipKey = GetChipKey(Project.ActiveProject);

				if (!chipViewStateLookup.TryGetValue(viewedChipKey, out activeViewNew))
				{
					activeViewNew = GetViewForChip(viewedChip);
					chipViewStateLookup.Add(viewedChipKey, activeViewNew);
				}
			}

			return activeViewNew;
		}

		static string GetChipKey(Project project)
		{
			string name = project.ViewedChip.ChipName;
			return string.IsNullOrEmpty(name) ? project.ActiveTab.KeyWhileUnnamed : name;
		}

		// Calculate view params to fit given chip into screen (or as much as possible within max zoom setting)
		public static ViewState GetViewForChip(DevChipInstance viewedChip)
		{
			Bounds2D bounds = ContentBounds(viewedChip);

			ViewState view = new();
			if (Mathf.Max(bounds.Size.x, bounds.Size.y) < DrawSettings.GridSize) return view;

			// Set cam orthoSize to fit contents of chip on screen
			const float uiScreenHeight = UI.Width * 9 / 16f;
			Bounds2D area = EditArea.GetBounds(Project.ActiveProject);
			float visibleHeightT = area.Height / uiScreenHeight;
			float visibleWidthT = area.Width / UI.Width;
			view.OrthoSize = Mathf.Max(bounds.Height / visibleHeightT, bounds.Width / visibleWidthT * 9 / 16f) * 0.5f;
			view.OrthoSize += view.OrthoSize * 0.1f; // Padding
			const float minSize = 3.5f; // (so that small chips aren't shown enormously large)
			view.OrthoSize = Mathf.Clamp(view.OrthoSize, minSize, zoomRange.y);

			// Move cam from bounds centre to account for the parts of the screen that are covered by the panel and bars
			float worldUnitsPerUIUnit = view.OrthoSize * 2 / uiScreenHeight;
			view.Pos = bounds.Centre - (area.Centre - new Vector2(UI.Width, uiScreenHeight) / 2) * worldUnitsPerUIUnit;
			return view;
		}

		// Everything in the chip: its parts, pins and wires
		public static Bounds2D ContentBounds(DevChipInstance viewedChip)
		{
			Bounds2D bounds = Bounds2D.CreateEmpty();
			bool pinLabelsVisible = Project.ActiveProject.AlwaysDrawDevPinLabels;
			if (pinLabelsVisible) viewedChip.UpdatePinNumbers();

			foreach (IMoveable element in viewedChip.Elements)
			{
				bounds = Bounds2D.Grow(bounds, element.SelectionBoundingBox);
				if (pinLabelsVisible && element is DevPinInstance devPin) bounds = Bounds2D.Grow(bounds, DevSceneDrawer.GetPinTagBounds(devPin.Pin));
			}

			foreach (WireInstance wire in viewedChip.Wires)
			{
				float wireWidth = WireLayoutHelper.GetTotalWidth(wire.bitCount);
				for (int i = 1; i < wire.WirePointCount - 1; i++)
				{
					Vector2 a = wire.GetWirePoint(i);
					Vector2 b = wire.GetWirePoint(i + 1);
					Vector2 dir = (b - a).normalized;
					Vector2 perp = new(-dir.y, dir.x);
					bounds = Bounds2D.Grow(bounds, a + perp * wireWidth / 2);
					bounds = Bounds2D.Grow(bounds, a - perp * wireWidth / 2);
				}
			}

			return bounds;
		}

		// Get the part of the chip that was visible when the player last looked at it (null if they haven't)
		public static ViewState GetLastView(string chipName) => chipViewStateLookup.TryGetValue(chipName, out ViewState view) ? view : null;

		public static void SetLastView(string chipName, Vector2 pos, float orthoSize)
		{
			chipViewStateLookup[chipName] = new ViewState { Pos = pos, OrthoSize = Mathf.Clamp(orthoSize, zoomRange.x, zoomRange.y) };
		}

		// Show the chip that's being viewed from the given place, straight away
		public static void SetViewOfViewedChip(Vector2 pos, float orthoSize)
		{
			ViewState view = new() { Pos = pos, OrthoSize = Mathf.Clamp(orthoSize, zoomRange.x, zoomRange.y) };
			chipViewStateLookup[GetChipKey(Project.ActiveProject)] = view;
			flightView = null;
			activeView = view;
			UpdateCameraState();
		}

		public static void NotifyChipNameChanged(string nameNew)
		{
			chipViewStateLookup[nameNew] = activeView;
		}

		public class ViewState
		{
			public float OrthoSize = StartupOrthoSize;
			public Vector2 Pos = Vector2.zero;

			public ViewState Copy() => new() { OrthoSize = OrthoSize, Pos = Pos };
		}
	}
}