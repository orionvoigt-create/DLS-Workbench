using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// For moving the rows of a list to a different place by dragging them.
	// It's up to the list to decide where the row would go (while its rows are being drawn), and to move it there once it has been dropped.
	public class RowDragger
	{
		public enum Result
		{
			None,
			Clicked, // mouse has been pressed and released without moving it
			Dropped
		}

		const float MinDragDistance = 0.7f;
		const float AutoScrollMargin = 1.5f;
		const float AutoScrollSpeed = 25;
		const float LineThickness = 0.25f;

		static readonly Color targetCol = new(1, 0.8f, 0.2f);
		static readonly Color noTargetCol = ColHelper.MakeCol(0.55f);

		string label;
		bool isPressed;
		Vector2 pressPos;
		Bounds2D listBounds;
		Bounds2D targetBounds;
		bool targetIsLine;

		public bool IsDragging { get; private set; }

		// Would something happen if the mouse was released now?
		public bool HasTarget { get; private set; }

		static Vector2 MousePos => UI.ScreenToUISpace(InputHelper.MousePos);

		// Called when the mouse has been pressed on a row
		public void Press(string rowLabel)
		{
			label = rowLabel;
			pressPos = MousePos;
			isPressed = true;
			IsDragging = false;
		}

		public void Cancel()
		{
			isPressed = false;
			IsDragging = false;
		}

		// Called before the list is drawn
		public void Update(Bounds2D listBounds, ScrollBarState scrollState)
		{
			this.listBounds = listBounds;
			HasTarget = false;
			if (!isPressed) return;

			IsDragging |= (MousePos - pressPos).magnitude > MinDragDistance;
			if (!IsDragging || MousePos.x < listBounds.Left || MousePos.x > listBounds.Right) return;

			// Scroll when the mouse is close to the top or bottom (it's up to the list to make sure that the position is valid)
			if (listBounds.Top - MousePos.y < AutoScrollMargin) scrollState.scrollY -= AutoScrollSpeed * Time.deltaTime;
			else if (MousePos.y - listBounds.Bottom < AutoScrollMargin) scrollState.scrollY += AutoScrollSpeed * Time.deltaTime;
		}

		// Is something being held above this row? (the spaces in between belong to the closest one, and everything that's left at the bottom to the last one)
		public bool IsMouseOverRow(Bounds2D row, float spacing, bool isLastRow, out float distanceBelowCentre, out bool isBelowList)
		{
			Vector2 mousePos = MousePos;
			distanceBelowCentre = row.Centre.y - mousePos.y;
			isBelowList = isLastRow && mousePos.y < row.Bottom - spacing;

			bool isInList = mousePos.x >= listBounds.Left && mousePos.x <= listBounds.Right && mousePos.y >= listBounds.Bottom && mousePos.y <= listBounds.Top;
			return IsDragging && isInList && mousePos.y <= row.Top + spacing / 2 && (isLastRow || mousePos.y > row.Bottom - spacing / 2);
		}

		// The row would go in between two others
		public void SetTargetLine(Vector2 left, float width)
		{
			HasTarget = true;
			targetIsLine = true;
			targetBounds = Bounds2D.CreateFromCentreAndSize(left + Vector2.right * (width / 2), new Vector2(width, LineThickness));
		}

		// The row would go inside of another
		public void SetTargetRow(Bounds2D bounds)
		{
			HasTarget = true;
			targetIsLine = false;
			targetBounds = bounds;
		}

		// Called after the list has been drawn
		public Result Finish()
		{
			if (!isPressed) return Result.None;

			if (IsDragging && InputHelper.IsMouseDownThisFrame(MouseButton.Right))
			{
				InputHelper.ConsumeMouseButtonDownEvent(MouseButton.Right);
				Cancel();
				return Result.None;
			}

			if (InputHelper.IsMouseHeld(MouseButton.Left))
			{
				if (IsDragging) Draw();
				return Result.None;
			}

			Result result = !IsDragging ? Result.Clicked : HasTarget ? Result.Dropped : Result.None;
			Cancel();
			return result;
		}

		void Draw()
		{
			UI.StartNewLayer();

			if (HasTarget)
			{
				using (UI.CreateMaskScope(listBounds))
				{
					UI.DrawPanel(targetBounds, targetIsLine ? targetCol : new Color(targetCol.r, targetCol.g, targetCol.b, 0.4f));
				}
			}

			// Name of the row next to the mouse
			Vector2 size = UI.CalculateTextSize(label, ActiveUITheme.FontSizeRegular, ActiveUITheme.FontBold) + new Vector2(1.6f, 0.9f);
			Vector2 topLeft = MousePos + new Vector2(1.2f, -0.4f);
			UI.DrawPanel(topLeft, size, HasTarget ? targetCol : noTargetCol, Anchor.TopLeft);
			UI.DrawText(label, ActiveUITheme.FontBold, ActiveUITheme.FontSizeRegular, topLeft + new Vector2(size.x, -size.y) / 2, Anchor.TextCentre, Color.black);
		}
	}
}
