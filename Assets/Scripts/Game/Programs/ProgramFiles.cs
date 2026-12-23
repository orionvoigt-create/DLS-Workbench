using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DLS.SaveSystem;
using UnityEngine;

namespace DLS.Game
{
	// Programs in words, saved as text files in the Programs folder of the project
	public static class ProgramFiles
	{
		public const string Extension = ".txt";
		static readonly char[] notAllowed = Path.GetInvalidFileNameChars();

		public static string Folder(string projectName) => Path.Combine(SavePaths.GetProjectPath(projectName), "Programs");

		// Name and description (the first comment of the program) of every program in the folder
		public static List<(string name, string description)> List(string projectName)
		{
			List<(string, string)> list = new();
			string folder = Folder(projectName);
			if (!Directory.Exists(folder)) return list;

			foreach (string path in Directory.GetFiles(folder, "*" + Extension).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
			{
				string description = string.Empty;
				try
				{
					description = FirstComment(File.ReadAllText(path));
				}
				catch (Exception)
				{
					// (a file that can't be read is still listed)
				}

				list.Add((Path.GetFileNameWithoutExtension(path), description));
			}

			return list;
		}

		public static string FirstComment(string text)
		{
			foreach (string rawLine in text.Replace("\r", "").Split('\n'))
			{
				string line = rawLine.Trim();
				if (line.Length == 0) continue;
				if (line.StartsWith(";")) return line.Substring(1).Trim();
				if (line.StartsWith("//")) return line.Substring(2).Trim();
				return string.Empty;
			}

			return string.Empty;
		}

		public static string Read(string projectName, string name) => File.ReadAllText(Path.Combine(Folder(projectName), name + Extension)).Replace("\r\n", "\n");

		// Letters that can't be in a file name are left out
		public static string CleanName(string name) => new string((name ?? "").Where(c => Array.IndexOf(notAllowed, c) < 0).ToArray()).Trim();

		public static bool Exists(string projectName, string name) => File.Exists(Path.Combine(Folder(projectName), CleanName(name) + Extension));

		public static void Save(string projectName, string name, string text)
		{
			Directory.CreateDirectory(Folder(projectName));
			File.WriteAllText(Path.Combine(Folder(projectName), CleanName(name) + Extension), text.Replace("\r\n", "\n"));
		}

		public static void ShowFolder(string projectName)
		{
			string folder = Folder(projectName);
			Directory.CreateDirectory(folder);
			Application.OpenURL("file:///" + folder.Replace('\\', '/'));
		}

		// Is a program in the simple language? (if it isn't sure, it keeps the language that was chosen)
		public static string GuessLanguage(string text, Mpu mpu, string current)
		{
			bool instructions = Assembler.Assemble(text, mpu, ProgramTarget.BoardFor(mpu)).Ok;
			bool simple = SimpleCompiler.Compile(text, mpu, ProgramTarget.BoardFor(mpu), out _).Ok;
			if (instructions && !simple) return ProgramTarget.LanguageInstructions;
			if (simple && !instructions) return ProgramTarget.LanguageSimple;
			return current;
		}
	}
}
