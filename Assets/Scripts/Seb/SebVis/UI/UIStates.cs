using System;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis.Text.Rendering;
using UnityEngine;

namespace Seb.Vis.UI
{
	public class WheelSelectorState
	{
		public int index;
	}

	public class ScrollBarState
	{
		public float dragScrollOffset;
		public bool isDragging;
		public float scrollY;
	}

	public struct SliderState
	{
		public float progressT;
		public bool handleSelected;
	}

	public class ColourPickerState
	{
		public float hue;
		public float sat;
		public float val;
		public bool satValHandleSelected;
		public bool hueHandleSelected;

		public Color GetRGB() => Color.HSVToRGB(hue, sat, val);

		public void SetRGB(Color col)
		{
			(hue, sat, val) = ColHelper.GetHSV(col);
		}
	}


	public class ButtonState
	{
		int buttonPressFrame;
		int buttonReleaseFrame;
		public bool isDown;
		public bool toggleState;

		public bool ButtonPressedThisFrame => buttonPressFrame == Time.frameCount;
		public bool ButtonReleasedThisFrame => buttonReleaseFrame == Time.frameCount;

		public void NotifyPressed()
		{
			isDown = true;
			buttonPressFrame = Time.frameCount;
		}

		public void NotifyReleased()
		{
			isDown = false;
			buttonReleaseFrame = Time.frameCount;
		}

		public void NotifyCancelled()
		{
			isDown = false;
		}
	}

	public class InputFieldState
	{
		public TriggerState arrowKeyTrigger;
		public TriggerState backspaceTrigger;
		public int cursorBeforeCharIndex;
		public TriggerState deleteTrigger;
		public bool isMouseDownInBounds;
		public bool isSelecting;
		public float lastInputTime;
		public float scrollX; // how far the text is shifted to the left, when it's too long to fit in the field
		public int selectionStartIndex;
		public string text { get; private set; } = string.Empty;
		public bool focused { get; private set; }

		// Area in which clicks don't change the focus or selection. Used for buttons that change the style of the selected text.
		public Bounds2D styleButtonBounds;
		CharStyle? typingStyleOverride; // style chosen for the text that's typed next (forgotten when the cursor is moved)

		public int SelectionMinIndex => Mathf.Min(selectionStartIndex, cursorBeforeCharIndex);
		public int SelectionMaxIndex => Mathf.Max(selectionStartIndex, cursorBeforeCharIndex);

		public void ClearText()
		{
			text = string.Empty;
			cursorBeforeCharIndex = 0;
			isSelecting = false;
			typingStyleOverride = null;
		}

		// Style that newly typed text will have. By default this is the same as the text to the left of the cursor.
		public CharStyle TypingStyle
		{
			get
			{
				if (typingStyleOverride.HasValue) return typingStyleOverride.Value;
				if (isSelecting)
				{
					bool replacingAllText = SelectionMaxIndex - SelectionMinIndex == text.Length;
					return replacingAllText ? CharStyle.None : StyledChar.GetStyle(text[SelectionMinIndex]);
				}

				return cursorBeforeCharIndex == 0 ? CharStyle.None : StyledChar.GetStyle(text[cursorBeforeCharIndex - 1]);
			}
			set => typingStyleOverride = value;
		}

		// Test if all of the selected text has the given style (or if nothing is selected: whether newly typed text will have it)
		public bool HasStyle(CharStyle style)
		{
			if (!isSelecting) return (TypingStyle & style) != 0;

			bool anyStyled = false;
			for (int i = SelectionMinIndex; i < SelectionMaxIndex; i++)
			{
				if ((StyledChar.GetStyle(text[i]) & style) != 0) anyStyled = true;
				else if (StyledChar.Create(text[i], style) != text[i]) return false; // (ignore characters that can't be styled)
			}

			return anyStyled;
		}

		// Add or remove style from the selected text (or if nothing is selected: from the text that's typed next)
		public void ToggleStyle(CharStyle style)
		{
			bool remove = HasStyle(style);

			if (isSelecting)
			{
				char[] chars = text.ToCharArray();
				for (int i = SelectionMinIndex; i < SelectionMaxIndex; i++)
				{
					chars[i] = StyledChar.Create(chars[i], Modify(StyledChar.GetStyle(chars[i])));
				}

				text = new string(chars);
			}
			else TypingStyle = Modify(TypingStyle);

			UpdateLastInputTime();

			CharStyle Modify(CharStyle current)
			{
				if (remove) return current & ~style;
				if (style == CharStyle.Bar) return current | CharStyle.Bar;
				return (current & CharStyle.Bar) | style; // can't be subscript and superscript at the same time
			}
		}

		public void SetFocus(bool newFocusState)
		{
			if (newFocusState != focused)
			{
				focused = newFocusState;
				lastInputTime = Time.time;

				if (newFocusState == false)
				{
					isSelecting = false;
				}
			}
		}

		public void Delete(bool deleteLeft, Func<string, bool> validation = null)
		{
			if (text.Length == 0) return;

			if (isSelecting)
			{
				isSelecting = false;
				int deleteStartIndex = Math.Min(cursorBeforeCharIndex, selectionStartIndex);
				int deleteCount = Math.Abs(cursorBeforeCharIndex - selectionStartIndex);
				string newText = text.Remove(deleteStartIndex, deleteCount);

				if (validation == null || validation(newText))
				{
					text = newText;
					if (cursorBeforeCharIndex > selectionStartIndex)
					{
						SetCursorIndex(selectionStartIndex);
					}
				}
			}
			else
			{
				if (deleteLeft && cursorBeforeCharIndex > 0)
				{
					string newText = text.Remove(cursorBeforeCharIndex - 1, 1);
					CharStyle deletedStyle = StyledChar.GetStyle(text[cursorBeforeCharIndex - 1]);
					if (validation == null || validation(newText))
					{
						text = newText;
						DecrementCursor();
						TypingStyle = deletedStyle; // so that style is kept when correcting a typo
					}
				}
				else if (!deleteLeft && cursorBeforeCharIndex < text.Length)
				{
					string newText = text.Remove(cursorBeforeCharIndex, 1);
					if (validation == null || validation(newText)) text = newText;
				}
			}

			UpdateLastInputTime();
		}

		public void SelectAll()
		{
			SetCursorIndex(0);
			SetCursorIndex(text.Length, true);
		}

		public void SetCursorIndex(int i, bool select = false)
		{
			if (select && !isSelecting)
			{
				isSelecting = true;
				selectionStartIndex = cursorBeforeCharIndex;
			}

			cursorBeforeCharIndex = i;
			cursorBeforeCharIndex = Mathf.Clamp(cursorBeforeCharIndex, 0, text.Length);
			typingStyleOverride = null;
			UpdateLastInputTime();

			if (cursorBeforeCharIndex == selectionStartIndex || !select)
			{
				isSelecting = false;
			}
		}

		public void UpdateLastInputTime()
		{
			lastInputTime = Time.time;
		}

		public void SetText(string newText, bool focus = true)
		{
			if (string.IsNullOrEmpty(newText)) text = string.Empty;
			else text = newText;

			SetCursorIndex(text.Length);
			SetFocus(focus);
		}

		public void TryInsertText(string textToAdd, Func<string, bool> validation = null)
		{
			string originalText = text;

			if (isSelecting) Delete(true);

			string newText = text;
			if (cursorBeforeCharIndex == text.Length) newText += textToAdd;
			else newText = newText.Insert(cursorBeforeCharIndex, textToAdd);

			if (validation == null || validation(newText))
			{
				text = newText;
				SetCursorIndex(cursorBeforeCharIndex + textToAdd.Length);
			}
			else text = originalText;
		}

		public void IncrementCursor(bool select = false)
		{
			if (isSelecting && !select) SetCursorIndex(SelectionMaxIndex); // jump to end of active selection
			else SetCursorIndex(cursorBeforeCharIndex + 1, select);
		}

		public void DecrementCursor(bool select = false)
		{
			if (isSelecting && !select) SetCursorIndex(SelectionMinIndex); // jump to start of active selection
			else SetCursorIndex(cursorBeforeCharIndex - 1, select);
		}

		public int NextWordEndIndex()
		{
			bool hasEncounteredNonSpaceChar = false;

			for (int i = cursorBeforeCharIndex; i < text.Length; i++)
			{
				if (char.IsWhiteSpace(text[i]) && hasEncounteredNonSpaceChar) return i;
				if (!char.IsWhiteSpace(text[i])) hasEncounteredNonSpaceChar = true;
			}

			return text.Length;
		}

		public int PrevWordIndex()
		{
			bool hasEncounteredNonSpaceChar = false;

			for (int i = cursorBeforeCharIndex - 1; i >= 0; i--)
			{
				if (char.IsWhiteSpace(text[i]) && hasEncounteredNonSpaceChar) return i + 1;
				if (!char.IsWhiteSpace(text[i])) hasEncounteredNonSpaceChar = true;
			}

			return 0;
		}

		public struct TriggerState
		{
			public float lastManualTime;
			public float lastAutoTiggerTime;
		}
	}
}