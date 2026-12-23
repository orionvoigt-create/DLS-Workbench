using DLS.Game;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// Popup for downloading and installing a newer version of the game
	public static class UpdatePopup
	{
		const float width = 62;
		const float lineHeight = 2.2f;
		static readonly Color headerCol = new(0.46f, 1, 0.54f);

		static bool hasNotified;

		// (can be ready to install here if the download finished at the same moment as it was cancelled. An older version chosen in VERSIONS isn't offered as an update.)
		public static bool IsUpdateAvailable => GameUpdater.TargetIsNewer && GameUpdater.CurrentStage is GameUpdater.Stage.Available or GameUpdater.Stage.ReadyToInstall;

		// While a project is open, the update can be found in the menu. Let the player know about that once.
		public static void NotifyIfAvailable()
		{
			if (hasNotified || !IsUpdateAvailable) return;
			hasNotified = true;
			Toast.Show($"Version {GameUpdater.NewVersionName} is available (see MENU)");
		}

		public static void Reset() => hasNotified = false;

		// Open the popup, or the website if the game can't update itself
		public static void OpenFromProject()
		{
			if (GameUpdater.CanInstall) UIDrawer.SetActiveMenu(UIDrawer.MenuType.Update);
			else Application.OpenURL(GameUpdater.NewVersionPageUrl);
		}

		// Short note in the main menu. Returns true if the player wants to know more.
		public static bool DrawOffer(Vector2 centre)
		{
			if (!IsUpdateAvailable) return false;

			UI.DrawText($"Version {GameUpdater.NewVersionName} is available", ActiveUITheme.FontBold, ActiveUITheme.FontSizeRegular, centre + Vector2.up * 2.2f, Anchor.TextCentre, headerCol);
			bool canInstall = GameUpdater.CanInstall;
			bool pressed = UI.Button(canInstall ? "UPDATE" : "DOWNLOAD PAGE", ActiveUITheme.MenuButtonTheme, centre + Vector2.down * 0.6f, new Vector2(canInstall ? 15 : 17, ButtonHeight), true, false, false);
			if (pressed && !canInstall) Application.OpenURL(GameUpdater.NewVersionPageUrl);
			return pressed && canInstall;
		}

		// Returns true when the popup should be closed
		public static bool Draw()
		{
			GameUpdater.InstallIfReady();
			GameUpdater.Stage stage = GameUpdater.CurrentStage;

			UI.StartNewLayer();
			MenuHelper.DrawBackgroundOverlay();
			Draw.ID panelID = UI.ReservePanel();
			bool close = false;

			using (UI.BeginBoundsScope(true))
			{
				Vector2 topLeft = UI.Centre + new Vector2(-width / 2, 8);
				Vector2 textPos = topLeft;

				if (stage == GameUpdater.Stage.Available)
				{
					bool older = !GameUpdater.TargetIsNewer;
					DrawLine($"Version {GameUpdater.NewVersionName}" + (older ? " (older than this one)" : string.Empty), headerCol, true);
					DrawLine($"You have version {Main.ModVersion}.", Color.white);
					DrawLine($"The game will download {ToMegabytes(GameUpdater.DownloadSize)} MB, close, and open again by itself.", Color.white);
					DrawLine("Your projects and settings stay the way they are.", Color.white);

					int button = MenuHelper.DrawButtonTriplet("LATER", "WHAT'S NEW", older ? "INSTALL" : "UPDATE", textPos, width, false);
					if (button == 0 || KeyboardShortcuts.CancelShortcutTriggered)
					{
						GameUpdater.ForgetTarget();
						close = true;
					}
					else if (button == 1) Application.OpenURL(GameUpdater.NewVersionPageUrl);
					else if (button == 2) GameUpdater.DownloadInBackground();
				}
				else if (stage == GameUpdater.Stage.Downloading)
				{
					float progress = Mathf.Clamp01(GameUpdater.DownloadProgress);
					DrawLine($"Downloading version {GameUpdater.NewVersionName}", headerCol, true);
					DrawLine($"{ToMegabytes((long)(progress * GameUpdater.DownloadSize))} of {ToMegabytes(GameUpdater.DownloadSize)} MB", Color.white);

					UI.DrawPanel(textPos + Vector2.down * 0.3f, new Vector2(width, 1), ColHelper.MakeCol(0.1f), Anchor.CentreLeft);
					UI.DrawPanel(textPos + Vector2.down * 0.3f, new Vector2(width * progress, 1), ActiveUITheme.MenuButtonTheme.buttonCols.normal, Anchor.CentreLeft);
					textPos += Vector2.down * 1.8f;

					if (DrawSingleButton("CANCEL") || KeyboardShortcuts.CancelShortcutTriggered)
					{
						GameUpdater.CancelDownload();
						close = true;
					}
				}
				else if (stage == GameUpdater.Stage.Failed)
				{
					DrawLine("The update couldn't be installed", Color.yellow, true);
					string[] errorLines = UI.LineBreakByCharCount(GameUpdater.ErrorMessage, 66).Split('\n');
					foreach (string line in errorLines) DrawLine(line, Color.white);
					DrawLine("Nothing has changed. You can also get it from the website.", Color.white);

					int button = MenuHelper.DrawButtonPair("CLOSE", "DOWNLOAD PAGE", textPos, width, false);
					if (button == 1) Application.OpenURL(GameUpdater.NewVersionPageUrl);

					if (button == 0 || KeyboardShortcuts.CancelShortcutTriggered)
					{
						GameUpdater.DismissFailure();
						GameUpdater.ForgetTarget();
						close = true;
					}
				}
				else
				{
					DrawLine("Installing", headerCol, true);
					DrawLine("The game will close, and open again in a moment.", Color.white);
				}

				MenuHelper.DrawReservedMenuPanel(panelID, UI.GetCurrentBoundsScope());
				return close;

				void DrawLine(string text, Color col, bool bold = false)
				{
					MenuHelper.DrawText(text, textPos, Anchor.TextCentreLeft, col, bold);
					textPos += Vector2.down * lineHeight;
				}

				bool DrawSingleButton(string text) => UI.Button(text, ActiveUITheme.ButtonTheme, textPos, new Vector2(width, ButtonHeight), true, false, false, Anchor.TopLeft);
			}
		}

		static string ToMegabytes(long bytes) => Mathf.CeilToInt(bytes / 1000000f).ToString();
	}
}
