using System;
using System.Linq;
using Seb.Helpers;
using UnityEngine;

namespace DLS.Game
{
	// A key, along with the modifier keys that have to be held while pressing it
	public readonly struct KeyCombination : IEquatable<KeyCombination>
	{
		public readonly KeyCode Key;
		public readonly bool Ctrl;
		public readonly bool Shift;
		public readonly bool Alt;

		// Keys that are needed for something else
		static readonly KeyCode[] reservedKeys =
		{
			KeyCode.None, KeyCode.Escape, KeyCode.Return, KeyCode.KeypadEnter,
			KeyCode.LeftShift, KeyCode.RightShift, KeyCode.LeftControl, KeyCode.RightControl, KeyCode.LeftAlt, KeyCode.RightAlt, KeyCode.AltGr,
			KeyCode.LeftWindows, KeyCode.RightWindows, KeyCode.LeftCommand, KeyCode.RightCommand, KeyCode.Menu,
			KeyCode.CapsLock, KeyCode.Numlock, KeyCode.ScrollLock, KeyCode.Print, KeyCode.SysReq, KeyCode.Break, KeyCode.Pause
		};

		static readonly KeyCode[] usableKeys = Enum.GetValues(typeof(KeyCode)).Cast<KeyCode>().Where(k => k < KeyCode.Mouse0 && !reservedKeys.Contains(k)).Distinct().ToArray();

		public KeyCombination(KeyCode key, bool ctrl = false, bool shift = false, bool alt = false)
		{
			Key = key;
			Ctrl = ctrl;
			Shift = shift;
			Alt = alt;
		}

		public bool HasModifier => Ctrl || Shift || Alt;

		// Letter or digit, if that's all it is (otherwise zero)
		public char Character
		{
			get
			{
				if (HasModifier) return '\0';
				if (Key is >= KeyCode.A and <= KeyCode.Z) return (char)('A' + (Key - KeyCode.A));
				if (Key is >= KeyCode.Alpha0 and <= KeyCode.Alpha9) return (char)('0' + (Key - KeyCode.Alpha0));
				return '\0';
			}
		}

		// Short name for displaying to the player
		public string Name => (Ctrl ? "Ctrl+" : "") + (Alt ? "Alt+" : "") + (Shift ? "Shift+" : "") + GetKeyName(Key);

		// Get the keys that are being pressed right now
		public static bool TryGetPressed(out KeyCombination combination)
		{
			foreach (KeyCode key in usableKeys)
			{
				if (!InputHelper.IsKeyDownThisFrame(key)) continue;
				combination = new KeyCombination(key, InputHelper.CtrlIsHeld, InputHelper.ShiftIsHeld, InputHelper.AltIsHeld);
				return true;
			}

			combination = default;
			return false;
		}

		// Text for saving to file (doesn't change, unlike the name that's displayed)
		public string Serialize() => (Ctrl ? "Ctrl+" : "") + (Alt ? "Alt+" : "") + (Shift ? "Shift+" : "") + Key;

		public static bool TryParse(string text, out KeyCombination combination)
		{
			combination = default;
			string[] parts = text.Split('+');
			string[] modifiers = parts.Take(parts.Length - 1).ToArray();
			if (modifiers.Any(m => m is not ("Ctrl" or "Alt" or "Shift"))) return false;
			if (!Enum.TryParse(parts[^1], out KeyCode key) || !usableKeys.Contains(key)) return false;

			combination = new KeyCombination(key, modifiers.Contains("Ctrl"), modifiers.Contains("Shift"), modifiers.Contains("Alt"));
			return true;
		}

		static string GetKeyName(KeyCode key)
		{
			if (key is >= KeyCode.Alpha0 and <= KeyCode.Alpha9) return (key - KeyCode.Alpha0).ToString();
			if (key is >= KeyCode.Keypad0 and <= KeyCode.Keypad9) return "Num " + (key - KeyCode.Keypad0);

			return key switch
			{
				KeyCode.LeftArrow => "Left",
				KeyCode.RightArrow => "Right",
				KeyCode.UpArrow => "Up",
				KeyCode.DownArrow => "Down",
				KeyCode.PageUp => "Page Up",
				KeyCode.PageDown => "Page Down",
				KeyCode.KeypadPlus => "Num +",
				KeyCode.KeypadMinus => "Num -",
				KeyCode.KeypadMultiply => "Num *",
				KeyCode.KeypadDivide => "Num /",
				KeyCode.KeypadPeriod => "Num .",
				KeyCode.KeypadEquals => "Num =",
				KeyCode.Comma => ",",
				KeyCode.Period => ".",
				KeyCode.Slash => "/",
				KeyCode.Backslash => "\\",
				KeyCode.Semicolon => ";",
				KeyCode.Quote => "'",
				KeyCode.BackQuote => "`",
				KeyCode.Minus => "-",
				KeyCode.Equals => "=",
				KeyCode.LeftBracket => "[",
				KeyCode.RightBracket => "]",
				_ => key.ToString()
			};
		}

		public bool Equals(KeyCombination other) => Key == other.Key && Ctrl == other.Ctrl && Shift == other.Shift && Alt == other.Alt;
		public override bool Equals(object obj) => obj is KeyCombination other && Equals(other);
		public override int GetHashCode() => (int)Key * 8 + (Ctrl ? 1 : 0) + (Shift ? 2 : 0) + (Alt ? 4 : 0);
	}
}
