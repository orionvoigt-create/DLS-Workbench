#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace DLS.Game
{
	// Lets the game window accept files dropped from Explorer. A hook on the game's own thread picks up the drop message
	// before the window handles it (the window itself never asks for dropped files, so nothing else is affected).
	public static class WindowsFileDrop
	{
		const int WH_GETMESSAGE = 3;
		const uint WM_DROPFILES = 0x0233;
		const uint WM_NULL = 0;
		const int PM_REMOVE = 1;

		delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
		delegate bool EnumThreadWndProc(IntPtr hWnd, IntPtr lParam);

		[StructLayout(LayoutKind.Sequential)]
		struct MSG
		{
			public IntPtr hwnd;
			public uint message;
			public IntPtr wParam;
			public IntPtr lParam;
			public uint time;
			public int ptX;
			public int ptY;
		}

		[DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);
		[DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hhk);
		[DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
		[DllImport("user32.dll")] static extern bool EnumThreadWindows(uint dwThreadId, EnumThreadWndProc lpfn, IntPtr lParam);
		[DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
		[DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
		[DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string lpModuleName);
		[DllImport("shell32.dll")] static extern void DragAcceptFiles(IntPtr hWnd, bool fAccept);
		[DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern uint DragQueryFile(IntPtr hDrop, uint iFile, StringBuilder lpszFile, uint cch);
		[DllImport("shell32.dll")] static extern void DragFinish(IntPtr hDrop);

		static IntPtr hook;
		static IntPtr window;
		static HookProc hookProc; // (kept so that it isn't garbage collected while Windows still calls it)
		static Action<IEnumerable<string>> onDrop;

		public static void Install(Action<IEnumerable<string>> onFilesDropped)
		{
			if (hook != IntPtr.Zero) return;
			onDrop = onFilesDropped;

			try
			{
				uint threadId = GetCurrentThreadId();
				EnumThreadWindows(threadId, FindGameWindow, IntPtr.Zero);
				if (window == IntPtr.Zero) return;

				hookProc = OnMessage;
				hook = SetWindowsHookEx(WH_GETMESSAGE, hookProc, GetModuleHandle(null), threadId);
				if (hook != IntPtr.Zero) DragAcceptFiles(window, true);
			}
			catch (Exception e)
			{
				UnityEngine.Debug.LogWarning("Dropping files on the window won't work: " + e.Message);
			}
		}

		public static void Uninstall()
		{
			if (hook == IntPtr.Zero) return;
			DragAcceptFiles(window, false);
			UnhookWindowsHookEx(hook);
			hook = IntPtr.Zero;
		}

		static bool FindGameWindow(IntPtr hWnd, IntPtr lParam)
		{
			StringBuilder name = new(64);
			GetClassName(hWnd, name, name.Capacity);
			if (name.ToString() != "UnityWndClass") return true;
			window = hWnd;
			return false;
		}

		static IntPtr OnMessage(int code, IntPtr wParam, IntPtr lParam)
		{
			// Only when the message is taken from the queue (a look at it that leaves it there would otherwise handle the same drop twice)
			if (code == 0 && wParam == (IntPtr)PM_REMOVE)
			{
				try
				{
					MSG msg = Marshal.PtrToStructure<MSG>(lParam);
					if (msg.message == WM_DROPFILES)
					{
						IntPtr drop = msg.wParam;
						List<string> paths = new();
						uint count = DragQueryFile(drop, 0xFFFFFFFF, null, 0);
						for (uint i = 0; i < count; i++)
						{
							uint length = DragQueryFile(drop, i, null, 0);
							StringBuilder path = new((int)length + 1);
							DragQueryFile(drop, i, path, length + 1);
							paths.Add(path.ToString());
						}

						DragFinish(drop);

						// The window gets an empty message instead (the drop has been freed)
						msg.message = WM_NULL;
						Marshal.StructureToPtr(msg, lParam, false);
						onDrop?.Invoke(paths);
					}
				}
				catch (Exception e)
				{
					UnityEngine.Debug.LogWarning("A dropped file couldn't be read: " + e.Message); // (never let an error go back into Windows)
				}
			}

			return CallNextHookEx(hook, code, wParam, lParam);
		}
	}
}
#endif
