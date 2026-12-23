using System.IO;
using UnityEngine;

namespace DLS.Game
{
	// Shows a file or folder in the system's file browser
	public static class FileReveal
	{
		public static void ShowFile(string path)
		{
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
			try
			{
				System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + path.Replace('/', '\\') + "\"");
				return;
			}
			catch (System.Exception)
			{
				// (open the folder instead)
			}
#endif
			ShowFolder(Path.GetDirectoryName(path));
		}

		// Opens a file with the program that goes with it (a web page in the browser)
		public static void OpenFile(string path) => Application.OpenURL(new System.Uri(path).AbsoluteUri);

		public static void ShowFolder(string folder)
		{
			Directory.CreateDirectory(folder);
			Application.OpenURL("file:///" + folder.Replace('\\', '/'));
		}
	}
}
