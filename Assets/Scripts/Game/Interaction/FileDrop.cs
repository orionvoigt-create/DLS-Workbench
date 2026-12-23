using System;
using System.Collections.Generic;
using System.IO;
using DLS.Graphics;
using DLS.SaveSystem;

namespace DLS.Game
{
	// Files dropped on the game window: shared chips are added to the open project
	public static class FileDrop
	{
		public const string WrongFileMessage = "Drop a .dlschip file to add a shared chip";
		static readonly Queue<string> waiting = new();

		public static int NumWaiting
		{
			get
			{
				lock (waiting) return waiting.Count;
			}
		}

		// Start accepting dropped files (Windows only)
		public static void Install()
		{
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
			WindowsFileDrop.Install(Receive);
#endif
		}

		public static void Uninstall()
		{
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
			WindowsFileDrop.Uninstall();
#endif
		}

		// Files that were dropped (they're added once nothing is in the way)
		public static void Receive(IEnumerable<string> paths)
		{
			lock (waiting)
			{
				foreach (string path in paths) waiting.Enqueue(path);
			}
		}

		// Not while text might be typed somewhere, or while a menu other than the library is open
		public static bool CanAddNow()
		{
			if (Project.ActiveProject == null) return false;
			if (PartsPanel.IsTyping || RecorderPanel.IsTyping || MpuWindow.IsTyping || ChipLibraryMenu.IsBusy) return false;
			return UIDrawer.ActiveMenu is UIDrawer.MenuType.None or UIDrawer.MenuType.ChipLibrary or UIDrawer.MenuType.BottomBarMenuPopup;
		}

		public static void Update()
		{
			if (NumWaiting == 0 || !CanAddNow()) return;

			List<string> paths = new();
			lock (waiting)
			{
				while (waiting.Count > 0) paths.Add(waiting.Dequeue());
			}

			List<string> messages = new();
			bool wrongFile = false;
			foreach (string path in paths)
			{
				if (string.Equals(Path.GetExtension(path), ChipShare.Extension, StringComparison.OrdinalIgnoreCase)) messages.Add(ChipShare.AddFile(Project.ActiveProject, path).Message);
				else wrongFile = true;
			}

			if (wrongFile) messages.Add(WrongFileMessage);
			Toast.Show(string.Join("\n", messages));
		}
	}
}
