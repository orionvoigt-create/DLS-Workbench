using System;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;

namespace DLS.Game
{
	// Two copies of the game would overwrite each other's saves, so opening it again just brings the first one to the front.
	// (Unity has a setting for this as well, but it would also prevent the installer of a new version from starting)
	public static class SingleInstance
	{
		static Mutex mutex; // (held for as long as the game is open)

		public static bool IsDuplicate { get; private set; }

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		static void Check()
		{
			if (Application.isEditor || UpdateInstaller.IsInstalling) return;

			try
			{
				mutex = new Mutex(true, $"{Application.companyName}.{Application.productName}", out bool isFirst);
				IsDuplicate = !isFirst;
			}
			catch (Exception e)
			{
				Debug.Log("Couldn't check if the game is already open: " + e.Message);
			}

			if (!IsDuplicate) return;
			ShowOtherInstance();
			CloseImmediately();
		}

		// Regular quitting only happens once the game has finished starting, which takes a few seconds. Nothing has been loaded yet, so there's no need to wait for that.
		public static void CloseImmediately() => System.Diagnostics.Process.GetCurrentProcess().Kill();

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
		const string UnityWindowClass = "UnityWndClass";
		const int ShowRestored = 9;

		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		static extern IntPtr FindWindowEx(IntPtr parent, IntPtr previous, string className, string title);

		[DllImport("user32.dll")]
		static extern uint GetWindowThreadProcessId(IntPtr window, out uint processID);

		[DllImport("user32.dll")]
		static extern bool IsIconic(IntPtr window);

		[DllImport("user32.dll")]
		static extern bool ShowWindow(IntPtr window, int command);

		[DllImport("user32.dll")]
		static extern bool SetForegroundWindow(IntPtr window);

		static void ShowOtherInstance()
		{
			uint ownProcessID = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
			IntPtr window = IntPtr.Zero;

			while ((window = FindWindowEx(IntPtr.Zero, window, UnityWindowClass, Application.productName)) != IntPtr.Zero)
			{
				GetWindowThreadProcessId(window, out uint processID);
				if (processID == ownProcessID) continue;

				if (IsIconic(window)) ShowWindow(window, ShowRestored);
				SetForegroundWindow(window);
				return;
			}
		}
#else
		static void ShowOtherInstance()
		{
		}
#endif
	}
}
