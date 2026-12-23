using System;
using System.Collections.Generic;
using System.Globalization;
using DLS.Game;
using DLS.SaveSystem;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// Every version from 1.7.0 on, from GitHub: what's in each one, known problems, and INSTALL to change to it.
	// Before changing to an older version, the projects are backed up (an older version may leave out of a chip what it doesn't know about).
	public static class VersionsMenu
	{
		public enum Result { None, Closed, Installing }

		// (BACK goes back to Preferences if it was opened from there)
		public static bool OpenedFromPreferences;

		// ---- Layout ----
		const float ListWidth = 38;
		const float ColumnGap = 2;
		const float DetailsWidth = 52;
		const float MenuWidth = ListWidth + ColumnGap + DetailsWidth;
		const float HeaderHeight = 3;
		const float BodyHeight = 30;
		const float RowHeight = 2.4f;

		static readonly Color headerCol = new(0.46f, 1, 0.54f);
		static readonly Color dimCol = new(1, 1, 1, 0.55f);
		static readonly Color latestCol = new(0.55f, 0.75f, 1);
		static readonly Color problemCol = Color.yellow;

		static readonly UIHandle ID_List = new("Versions_List");
		static readonly UIHandle ID_Details = new("Versions_Details");

		static int selectedVersion; // (as Version.ToInt(); -1: none yet)
		static bool confirming;
		static string message; // (shown in yellow under the details, e.g. when a backup fails)

		public static void OnMenuOpened()
		{
			confirming = false;
			message = null;
			selectedVersion = -1;
			if (GameUpdater.ListStage != GameUpdater.ReleaseListStage.Loaded) GameUpdater.ListReleasesInBackground();
		}

		public static Result DrawMenu()
		{
			UIThemeDLS theme = ActiveUITheme;
			MenuHelper.DrawBackgroundOverlay();
			Draw.ID panelID = UI.ReservePanel();
			Result result = Result.None;

			Vector2 topLeft = UI.Centre + new Vector2(-MenuWidth / 2, (HeaderHeight + BodyHeight + ButtonHeight) / 2 + 1);
			float right = topLeft.x + MenuWidth;

			// ---- Header ----
			Vector2 headerPos = topLeft + Vector2.down * (ButtonHeight / 2);
			UI.DrawText("VERSIONS", theme.FontBold, theme.FontSizeRegular, headerPos, Anchor.TextCentreLeft, headerCol);
			float helpWidth = HelpButton.Draw(new Vector2(right, topLeft.y), "game-versions", ButtonHeight);
			UI.DrawText($"You have {Main.ModName} {Main.ModVersion}", theme.FontRegular, theme.FontSizeRegular, new Vector2(right - (helpWidth > 0 ? helpWidth + 0.8f : 0), headerPos.y), Anchor.TextCentreRight, dimCol);

			Vector2 bodyTopLeft = topLeft + Vector2.down * HeaderHeight;
			IReadOnlyList<GameUpdater.ReleaseInfo> releases = GameUpdater.Releases;
			GameUpdater.ReleaseListStage listStage = GameUpdater.ListStage;
			bool retry = false;

			if (listStage == GameUpdater.ReleaseListStage.Loaded && releases.Count > 0)
			{
				if (IndexOf(releases, selectedVersion) < 0) selectedVersion = DefaultSelection(releases);

				// ---- List ----
				UI.DrawScrollView(ID_List, bodyTopLeft, new Vector2(ListWidth, BodyHeight), 0, Anchor.TopLeft, theme.ScrollTheme, (rowTopLeft, width, index, isLayoutPass) => DrawRow(releases, rowTopLeft, width, index, isLayoutPass), releases.Count);

				// ---- The chosen version ----
				Vector2 detailsTopLeft = bodyTopLeft + Vector2.right * (ListWidth + ColumnGap);
				GameUpdater.ReleaseInfo release = releases[IndexOf(releases, selectedVersion)];
				if (confirming) result = DrawConfirmation(release, detailsTopLeft);
				else result = DrawDetails(release, releases[0], detailsTopLeft);
			}
			else
			{
				string text = listStage switch
				{
					GameUpdater.ReleaseListStage.Failed => "Couldn't reach GitHub, so the versions can't be listed. Check the internet connection, then TRY AGAIN.",
					GameUpdater.ReleaseListStage.Loaded => "There are no versions to show.",
					_ => "Looking up the versions on GitHub..."
				};
				PreferencesMenu.DrawWrapped(text, bodyTopLeft + Vector2.down * 1, MenuWidth, listStage == GameUpdater.ReleaseListStage.Failed ? problemCol : Color.white, 3);

				if (listStage == GameUpdater.ReleaseListStage.Failed)
				{
					retry = UI.Button("TRY AGAIN", theme.ButtonTheme, bodyTopLeft + Vector2.down * 6, new Vector2(20, ButtonHeight), true, false, false, Anchor.TopLeft);
				}
			}

			// ---- Back ----
			Vector2 buttonTopLeft = bodyTopLeft + Vector2.down * (BodyHeight + DefaultButtonSpacing * 2);
			bool back = UI.Button("BACK", theme.ButtonTheme, buttonTopLeft, new Vector2(MenuWidth, ButtonHeight), true, false, false, Anchor.TopLeft);
			MenuHelper.DrawReservedMenuPanel(panelID, Bounds2D.CreateFromTopLeftAndSize(topLeft, new Vector2(MenuWidth, topLeft.y - UI.PrevBounds.Bottom)));

			if (retry) GameUpdater.ListReleasesInBackground();

			if (KeyboardShortcuts.CancelShortcutTriggered)
			{
				if (confirming) confirming = false;
				else back = true;
			}

			return back ? Result.Closed : result;
		}

		static void DrawRow(IReadOnlyList<GameUpdater.ReleaseInfo> releases, Vector2 topLeft, float width, int index, bool isLayoutPass)
		{
			UIThemeDLS theme = ActiveUITheme;
			GameUpdater.ReleaseInfo release = releases[index];
			bool selected = release.Version.ToInt() == selectedVersion;
			ButtonTheme rowTheme = selected ? theme.ProjectSelectionButtonSelected : theme.ProjectSelectionButton;

			if (UI.Button(string.Empty, rowTheme, topLeft, new Vector2(width, RowHeight), !isLayoutPass, false, false, Anchor.TopLeft))
			{
				selectedVersion = release.Version.ToInt();
				confirming = false;
				message = null;
			}

			Bounds2D rowBounds = UI.PrevBounds;
			if (isLayoutPass) return;

			float y = topLeft.y - RowHeight / 2;
			UI.DrawText(release.Version.ToString(), theme.FontBold, theme.FontSizeRegular, new Vector2(topLeft.x + 1, y), Anchor.TextCentreLeft, release.Problem != null ? problemCol : Color.white);
			if (release.Date != default) UI.DrawText(release.Date.ToString("d MMM yyyy", CultureInfo.InvariantCulture), theme.FontRegular, theme.FontSizeRegular, new Vector2(topLeft.x + 9, y), Anchor.TextCentreLeft, dimCol);
			(string label, Color col) = Label(release, releases[0]);
			UI.DrawText(label, theme.FontRegular, theme.FontSizeRegular, new Vector2(topLeft.x + width - 1, y), Anchor.TextCentreRight, col);
			UI.OverridePreviousBounds(rowBounds); // (the list goes by the size of the row, not of the last text)
		}

		static Result DrawDetails(GameUpdater.ReleaseInfo release, GameUpdater.ReleaseInfo latest, Vector2 topLeft)
		{
			UIThemeDLS theme = ActiveUITheme;
			float lineHeight = theme.FontSizeRegular * 1.45f;
			Vector2 pos = topLeft;
			int comparison = release.Version.ToInt().CompareTo(Main.ModVersion.ToInt());

			UI.DrawText($"{Main.ModName} {release.Version}", theme.FontBold, theme.FontSizeRegular, pos + Vector2.down * (lineHeight / 2), Anchor.TextCentreLeft, headerCol);
			pos.y -= lineHeight;

			string when = release.Date != default ? $"Released {release.Date.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)}. " : string.Empty;
			string which = comparison == 0 ? "This is the version you have." : comparison > 0 ? "Newer than the one you have." : "Older than the one you have.";
			if (release == latest && comparison != 0) which += " The latest.";
			pos.y -= DrawParagraph(when + which, pos, dimCol, 2);
			pos.y -= lineHeight * 0.4f;

			if (release.Title.Length > 0) pos.y -= DrawParagraph(release.Title, pos, Color.white, 2);
			if (release.Problem != null) pos.y -= DrawParagraph("Known problem: " + release.Problem, pos, problemCol, 3);
			pos.y -= lineHeight * 0.4f;

			// Its notes, as much as there's room for (RELEASE PAGE has them all)
			float buttonsTop = topLeft.y - BodyHeight + ButtonHeight + (message != null ? lineHeight * 2 : 0);
			int linesLeft = Mathf.FloorToInt((pos.y - buttonsTop - 0.5f) / lineHeight);
			List<string> noteLines = new();
			foreach (string rawParagraph in release.Summary.Split('\n'))
			{
				// (the title is already shown above)
				string paragraph = release.Title.Length > 0 && rawParagraph.StartsWith(release.Title, StringComparison.Ordinal) ? rawParagraph.Substring(release.Title.Length).Trim() : rawParagraph;
				if (paragraph.Length > 0) noteLines.AddRange(PreferencesMenu.WrapText(paragraph, DetailsWidth, theme.FontSizeRegular, theme.FontRegular));
			}

			if (linesLeft > 0 && noteLines.Count > linesLeft)
			{
				// Cut: the last line that fits ends with "...", and still fits
				noteLines.RemoveRange(linesLeft, noteLines.Count - linesLeft);
				string last = noteLines[linesLeft - 1];
				while (last.Length > 0 && UI.CalculateTextSize(last + " ...", theme.FontSizeRegular, theme.FontRegular).x > DetailsWidth) last = last.Substring(0, last.Length - 1);
				noteLines[linesLeft - 1] = last.TrimEnd() + " ...";
			}

			for (int i = 0; i < Mathf.Min(noteLines.Count, Mathf.Max(0, linesLeft)); i++)
			{
				UI.DrawText(noteLines[i], theme.FontRegular, theme.FontSizeRegular, pos + Vector2.down * (lineHeight * (i + 0.5f)), Anchor.TextCentreLeft, dimCol);
			}

			if (message != null) PreferencesMenu.DrawWrapped(message, new Vector2(topLeft.x, buttonsTop), DetailsWidth, problemCol, 2);

			// ---- Buttons ----
			bool busy = GameUpdater.CurrentStage is GameUpdater.Stage.Downloading or GameUpdater.Stage.ReadyToInstall or GameUpdater.Stage.Installing;
			bool canInstall = GameUpdater.CanReplaceGameFiles();
			string installText = comparison == 0 ? "INSTALLED" : !canInstall ? "DOWNLOAD PAGE" : comparison > 0 ? "UPDATE TO " + release.Version : "INSTALL " + release.Version;
			Vector2 buttonsTopLeft = new(topLeft.x, topLeft.y - BodyHeight + ButtonHeight);
			int button = MenuHelper.DrawButtonPair("RELEASE PAGE", installText, buttonsTopLeft, DetailsWidth, false, true, comparison != 0 && !busy);

			if (button == 0) Application.OpenURL(release.PageUrl);
			else if (button == 1)
			{
				if (!canInstall) Application.OpenURL(release.PageUrl);
				else if (comparison < 0) confirming = true;
				else return Install(release, false);
			}

			return Result.None;
		}

		static Result DrawConfirmation(GameUpdater.ReleaseInfo release, Vector2 topLeft)
		{
			UIThemeDLS theme = ActiveUITheme;
			float lineHeight = theme.FontSizeRegular * 1.45f;
			Vector2 pos = topLeft;

			UI.DrawText($"Go back to version {release.Version}?", theme.FontBold, theme.FontSizeRegular, pos + Vector2.down * (lineHeight / 2), Anchor.TextCentreLeft, problemCol);
			pos.y -= lineHeight * 1.4f;

			pos.y -= DrawParagraph("Your projects will be backed up first, to a new folder beside them, in:", pos, Color.white, 2);
			pos.y -= DrawParagraph(SaveBackup.BackupParentFolder, pos, dimCol, 3);
			pos.y -= lineHeight * 0.4f;

			bool keepsUnknown = release.Version.ToInt() >= new Main.Version(1, 12, 0).ToInt();
			string loss = keepsUnknown
				? $"{release.Version} doesn't know about things added after it: they stay in your saves, but won't show there."
				: $"Versions before 1.12.0 leave out what they don't know about when they save a chip. The backup keeps everything.";
			pos.y -= DrawParagraph(loss, pos, Color.white, 3);
			pos.y -= lineHeight * 0.4f;

			pos.y -= DrawParagraph($"The game will download {Mathf.CeilToInt(release.DownloadSize / 1000000f)} MB, close, and open again as {release.Version}. To come back, use UPDATE in that version.", pos, dimCol, 3);

			if (message != null) PreferencesMenu.DrawWrapped(message, pos + Vector2.down * (lineHeight * 0.5f), DetailsWidth, problemCol, 2);

			Vector2 buttonsTopLeft = new(topLeft.x, topLeft.y - BodyHeight + ButtonHeight);
			int button = MenuHelper.DrawButtonPair("CANCEL", "INSTALL " + release.Version, buttonsTopLeft, DetailsWidth, false);
			if (button == 0) confirming = false;
			else if (button == 1) return Install(release, true);
			return Result.None;
		}

		static Result Install(GameUpdater.ReleaseInfo release, bool backUpFirst)
		{
			if (backUpFirst)
			{
				try
				{
					SaveBackup.BackUpProjects($"Backup before {release.Version} (from {Main.ModVersion})");
				}
				catch (Exception e)
				{
					message = "Couldn't back up the projects, so nothing has changed. " + e.Message;
					return Result.None;
				}
			}

			if (!GameUpdater.Target(release))
			{
				message = "A version is already being downloaded.";
				return Result.None;
			}

			confirming = false;
			GameUpdater.DownloadInBackground();
			return Result.Installing;
		}

		// Height of the text drawn
		static float DrawParagraph(string text, Vector2 topLeft, Color col, int maxLines)
		{
			UIThemeDLS theme = ActiveUITheme;
			int lines = Mathf.Min(maxLines, PreferencesMenu.WrapText(text, DetailsWidth, theme.FontSizeRegular, theme.FontRegular).Count);
			PreferencesMenu.DrawWrapped(text, topLeft, DetailsWidth, col, maxLines);
			return lines * theme.FontSizeRegular * 1.45f;
		}

		static (string, Color) Label(GameUpdater.ReleaseInfo release, GameUpdater.ReleaseInfo latest)
		{
			int comparison = release.Version.ToInt().CompareTo(Main.ModVersion.ToInt());
			if (comparison == 0) return ("INSTALLED", headerCol); // (that it's also the latest is said on the right: there's no room for both here)
			if (release == latest) return ("LATEST", latestCol);
			return comparison > 0 ? ("NEWER", Color.white) : ("OLDER", dimCol);
		}

		static int IndexOf(IReadOnlyList<GameUpdater.ReleaseInfo> releases, int version)
		{
			for (int i = 0; i < releases.Count; i++)
			{
				if (releases[i].Version.ToInt() == version) return i;
			}

			return -1;
		}

		// The version installed, if it's in the list; otherwise the newest
		static int DefaultSelection(IReadOnlyList<GameUpdater.ReleaseInfo> releases)
		{
			int installed = IndexOf(releases, Main.ModVersion.ToInt());
			return releases[installed >= 0 ? installed : 0].Version.ToInt();
		}
	}
}
