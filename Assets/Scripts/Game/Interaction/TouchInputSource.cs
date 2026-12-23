using System;
using Seb.Helpers;
using Seb.Helpers.InputHandling;
using UnityEngine;

namespace DLS.Game
{
	// Turns fingers on a touchscreen into what the game already understands from a mouse:
	// - On a menu or panel, a finger is the left button, straight away.
	// - On the board, a tap is a click; dragging from a part, pin or wire drags it, and dragging from empty space moves the view (as the middle button does).
	// - Press and hold (half a second without moving), then lift: a right-click, which opens the menu. Press and hold, then drag: the left button (a selection box on empty space).
	// - Two fingers zoom (pinch) and move the view (read by the camera); over a menu or panel they scroll it.
	// Keys, text and the mouse wheel come from the source underneath. The mouse takes over again when it moves.
	public class TouchInputSource : IInputSource
	{
		public const float MoveThreshold = 12; // (pixels: less than this is still a tap or a hold)
		public const float HoldTime = 0.5f; // (seconds)
		const float MouseQuietTime = 0.5f; // (mouse events that the system makes from touches are ignored for this long after a finger)
		const float PixelsPerScrollNotch = 40;
		static readonly Vector2 ParkedPos = new(-100000, -100000); // (where the pointer goes between touches, so that nothing stays highlighted)

		public static TouchInputSource Active { get; private set; }

		readonly IInputSource inner;

		enum State
		{
			Idle,
			Hover, // (a finger has just gone down: the pointer goes there for one frame first, to find out what's under it)
			Undecided, // (on the board: a tap, a drag or a hold?)
			Pressing,
			Pinching
		}

		State state;
		int fingerId;
		Vector2 startPos;
		float startTime;
		bool startedOnSomething;
		MouseButton pressedButton;
		bool pressedOnBoard;
		MouseButton? releaseNextFrame;
		bool parkNextFrame;

		// ---- The mouse as the game sees it ----
		bool usingTouch;
		Vector2 pointerPos = ParkedPos;
		readonly bool[] held = new bool[3], down = new bool[3], up = new bool[3];
		Vector2 touchScroll;
		float lastTouchTime = -10;
		Vector2 innerMouseAtLastTouch;

		// ---- Two fingers ----
		int pinchIdA, pinchIdB;
		float pinchDistPrev;
		Vector2 pinchCentrePrev;
		bool pinchDecided, pinchOverUI, pinchBothDown;

		public bool IsPinching => state == State.Pinching && pinchBothDown && pinchDecided && !pinchOverUI;
		public Vector2 PinchCentre { get; private set; } // (pixels)
		public float PinchScale { get; private set; } = 1; // (how much further apart the fingers are than in the frame before)
		public Vector2 PinchMove { get; private set; } // (pixels the point between the fingers moved since the frame before)

		// ---- Press and hold: how far it has got (0 when nothing is being held), for the ring that shows it ----
		public float HoldProgress { get; private set; }
		public Vector2 HoldPos => startPos;

		public TouchInputSource(IInputSource inner)
		{
			this.inner = inner;
			Active = this;
		}

		// Once at the start of every frame, before anything reads the input
		public void Update()
		{
			Array.Clear(down, 0, 3);
			Array.Clear(up, 0, 3);
			touchScroll = Vector2.zero;
			PinchScale = 1;
			PinchMove = Vector2.zero;
			HoldProgress = 0;

			if (releaseNextFrame is MouseButton release)
			{
				held[(int)release] = false;
				up[(int)release] = true;
				releaseNextFrame = null;
				parkNextFrame = true;
			}
			else if (parkNextFrame)
			{
				parkNextFrame = false;
				if (state == State.Idle && !BoardIsBusy()) pointerPos = ParkedPos;
			}

			TouchPoint[] touches = inner.Touches;
			int active = 0;
			foreach (TouchPoint t in touches)
			{
				if (!t.Ended) active++;
			}

			if (touches.Length > 0)
			{
				usingTouch = true;
				lastTouchTime = Time.time;
				innerMouseAtLastTouch = inner.MousePosition;
			}
			else if (usingTouch && state == State.Idle && releaseNextFrame == null && Time.time - lastTouchTime > MouseQuietTime)
			{
				bool mouseMoved = (inner.MousePosition - innerMouseAtLastTouch).sqrMagnitude > 4;
				bool mousePressed = inner.IsMouseDownThisFrame(MouseButton.Left) || inner.IsMouseDownThisFrame(MouseButton.Right) || inner.IsMouseDownThisFrame(MouseButton.Middle);
				if (mouseMoved || mousePressed) usingTouch = false;
			}

			if (!usingTouch) return;

			if (state == State.Pinching)
			{
				UpdatePinch(touches, active);
				return;
			}

			if (active >= 2)
			{
				CancelOneFinger();
				StartPinch(touches);
				return;
			}

			UpdateOneFinger(touches, active);
		}

		void UpdateOneFinger(TouchPoint[] touches, int active)
		{
			if (state == State.Idle)
			{
				if (active == 0) return;
				TouchPoint first = Array.Find(touches, t => !t.Ended);
				fingerId = first.Id;
				startPos = first.Position;
				startTime = Time.time;
				pointerPos = first.Position;
				state = State.Hover;
				return;
			}

			int index = Array.FindIndex(touches, t => t.Id == fingerId);
			if (index < 0)
			{
				// (lost without being lifted: let go of everything)
				CancelOneFinger();
				return;
			}

			TouchPoint finger = touches[index];

			if (state == State.Hover)
			{
				if (InteractionState.MouseIsOverUI)
				{
					Press(MouseButton.Left, startPos, false);
					if (finger.Ended) ReleaseNextFrame();
					else state = State.Pressing;
					return;
				}

				startedOnSomething = InteractionState.ElementUnderMouse != null;
				state = State.Undecided;
			}

			if (state == State.Undecided)
			{
				bool moved = (finger.Position - startPos).magnitude > MoveThreshold;
				bool heldLong = Time.time - startTime >= HoldTime;

				if (finger.Ended)
				{
					// A tap is a click, a hold is a right-click
					Press(heldLong && !moved ? MouseButton.Right : MouseButton.Left, startPos, true);
					ReleaseNextFrame();
					return;
				}

				if (moved)
				{
					// (the button goes down where the finger went down, and the pointer follows the finger from the next frame, so none of the movement is lost)
					Press(heldLong || startedOnSomething ? MouseButton.Left : MouseButton.Middle, startPos, true);
					state = State.Pressing;
					return;
				}

				pointerPos = startPos;
				HoldProgress = Mathf.Clamp01((Time.time - startTime) / HoldTime);
				return;
			}

			if (state == State.Pressing)
			{
				pointerPos = finger.Position;
				if (finger.Ended)
				{
					held[(int)pressedButton] = false;
					up[(int)pressedButton] = true;
					state = State.Idle;
					parkNextFrame = true;
				}
			}
		}

		void StartPinch(TouchPoint[] touches)
		{
			TouchPoint a = Array.Find(touches, t => !t.Ended);
			TouchPoint b = Array.Find(touches, t => !t.Ended && t.Id != a.Id);
			pinchIdA = a.Id;
			pinchIdB = b.Id;
			pinchDistPrev = Mathf.Max(1, (a.Position - b.Position).magnitude);
			pinchCentrePrev = (a.Position + b.Position) / 2;
			PinchCentre = pinchCentrePrev;
			pointerPos = pinchCentrePrev; // (for one frame, to find out whether the fingers are on a menu or panel)
			pinchDecided = false;
			pinchBothDown = true;
			state = State.Pinching;
		}

		void UpdatePinch(TouchPoint[] touches, int active)
		{
			int ia = Array.FindIndex(touches, t => t.Id == pinchIdA && !t.Ended);
			int ib = Array.FindIndex(touches, t => t.Id == pinchIdB && !t.Ended);

			if (ia >= 0 && ib >= 0 && pinchBothDown)
			{
				Vector2 a = touches[ia].Position, b = touches[ib].Position;
				Vector2 centre = (a + b) / 2;
				float dist = Mathf.Max(1, (a - b).magnitude);

				if (!pinchDecided)
				{
					pinchDecided = true;
					pinchOverUI = InteractionState.MouseIsOverUI;
				}

				if (pinchOverUI)
				{
					// (fingers going up show what's further down, as on a phone)
					Vector2 delta = centre - pinchCentrePrev;
					touchScroll = new Vector2(0, -delta.y / PixelsPerScrollNotch);
				}
				else
				{
					PinchScale = dist / pinchDistPrev;
					PinchMove = centre - pinchCentrePrev;
				}

				PinchCentre = centre;
				pinchDistPrev = dist;
				pinchCentrePrev = centre;
				pointerPos = centre;
				return;
			}

			// One finger lifted: nothing happens until both are
			pinchBothDown = false;
			if (active == 0)
			{
				state = State.Idle;
				parkNextFrame = true;
			}
		}

		void Press(MouseButton button, Vector2 pos, bool onBoard)
		{
			pointerPos = pos;
			held[(int)button] = true;
			down[(int)button] = true;
			pressedButton = button;
			pressedOnBoard = onBoard;
		}

		void ReleaseNextFrame()
		{
			releaseNextFrame = pressedButton;
			state = State.Idle;
		}

		// A second finger (or a lost one) stops what the first was doing; something being dragged on the board goes back
		void CancelOneFinger()
		{
			if (state == State.Pressing)
			{
				held[(int)pressedButton] = false;
				up[(int)pressedButton] = true;
				if (pressedOnBoard && pressedButton == MouseButton.Left) Project.ActiveProject?.controller?.CancelEverything();
			}

			state = State.Idle;
		}

		static bool BoardIsBusy()
		{
			ChipInteractionController controller = Project.ActiveProject?.controller;
			return controller != null && (controller.IsPlacingOrMovingElementOrCreatingWire || controller.IsCreatingSelectionBox);
		}

		static bool IsMouseKey(KeyCode key, out MouseButton button)
		{
			button = (MouseButton)(key - KeyCode.Mouse0);
			return key is KeyCode.Mouse0 or KeyCode.Mouse1 or KeyCode.Mouse2;
		}

		bool InnerMouseKeyDown => inner.IsKeyDownThisFrame(KeyCode.Mouse0) || inner.IsKeyDownThisFrame(KeyCode.Mouse1) || inner.IsKeyDownThisFrame(KeyCode.Mouse2);
		bool InnerMouseKeyHeld => inner.IsKeyHeld(KeyCode.Mouse0) || inner.IsKeyHeld(KeyCode.Mouse1) || inner.IsKeyHeld(KeyCode.Mouse2);

		// ---- IInputSource ----
		public Vector2 MousePosition => usingTouch ? pointerPos : inner.MousePosition;
		public string InputString => inner.InputString;
		public Vector2 MouseScrollDelta => touchScroll != Vector2.zero ? touchScroll : inner.MouseScrollDelta;
		public TouchPoint[] Touches => inner.Touches;

		public bool AnyKeyOrMouseDownThisFrame => usingTouch ? down[0] || down[1] || down[2] || (inner.AnyKeyOrMouseDownThisFrame && !InnerMouseKeyDown) : inner.AnyKeyOrMouseDownThisFrame;
		public bool AnyKeyOrMouseHeldThisFrame => usingTouch ? held[0] || held[1] || held[2] || (inner.AnyKeyOrMouseHeldThisFrame && !InnerMouseKeyHeld) : inner.AnyKeyOrMouseHeldThisFrame;

		public bool IsKeyDownThisFrame(KeyCode key) => IsMouseKey(key, out MouseButton b) ? IsMouseDownThisFrame(b) : inner.IsKeyDownThisFrame(key);
		public bool IsKeyUpThisFrame(KeyCode key) => IsMouseKey(key, out MouseButton b) ? IsMouseUpThisFrame(b) : inner.IsKeyUpThisFrame(key);
		public bool IsKeyHeld(KeyCode key) => IsMouseKey(key, out MouseButton b) ? IsMouseHeld(b) : inner.IsKeyHeld(key);

		public bool IsMouseDownThisFrame(MouseButton button) => usingTouch ? down[(int)button] : inner.IsMouseDownThisFrame(button);
		public bool IsMouseUpThisFrame(MouseButton button) => usingTouch ? up[(int)button] : inner.IsMouseUpThisFrame(button);
		public bool IsMouseHeld(MouseButton button) => usingTouch ? held[(int)button] : inner.IsMouseHeld(button);
	}
}
