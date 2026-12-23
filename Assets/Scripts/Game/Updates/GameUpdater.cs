using System;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace DLS.Game
{
	// Looks for a newer version of the mod on its GitHub page, and downloads it if the player wants to.
	// (see UpdateInstaller for how it's then put in place of the current version)
	public static class GameUpdater
	{
		public enum Stage
		{
			Idle,
			Checking,
			UpToDate,
			CheckFailed,
			Available,
			Downloading,
			ReadyToInstall,
			Installing,
			Failed
		}

		const string DownloadFileName = "DLS-Workbench-Windows.zip";
		const int CheckTimeoutMs = 15 * 1000;
		const int DownloadStallTimeoutMs = 30 * 1000;

		static string latestReleaseUrl = "https://api.github.com/repos/orionvoigt-create/DLS-Workbench/releases/latest";
		static string repositoryUrl = "https://github.com/orionvoigt-create/DLS-Workbench/";

		// ---- State (partly written to by background tasks) ----
		static volatile Stage stage;
		static volatile Release latestRelease;
		static volatile string errorMessage;
		static long downloadedBytes;
		static bool canReplaceGameFiles;
		static CancellationTokenSource downloadCancellation;
		static Task cleanUpTask = Task.CompletedTask;

		public static Stage CurrentStage => stage;
		public static string ErrorMessage => errorMessage;
		public static string NewVersionName => latestRelease?.Version.ToString();
		public static string NewVersionPageUrl => latestRelease?.PageUrl;
		public static long DownloadSize => latestRelease?.DownloadSize ?? 0;
		public static float DownloadProgress => DownloadSize == 0 ? 0 : Interlocked.Read(ref downloadedBytes) / (float)DownloadSize;

		// Result of the update that has just been installed (null if there wasn't one)
		public static string LastUpdateMessage { get; private set; }
		public static bool LastUpdateSucceeded { get; private set; }

		// If the game isn't able to replace itself, then the player can still download the new version from the website
		public static bool CanInstall => latestRelease != null && latestRelease.DownloadUrl != null && canReplaceGameFiles;

		static string GameFolder => Path.GetDirectoryName(Path.GetFullPath(Application.dataPath));

		// (this can't be in the same place as the saves, since Windows doesn't allow programs that are started from there to write to any other folders).
		// It keeps the name from when this mod was called the Pinout mod, since that's where an update from version 1.6.0 puts the result.
		static string UpdateFolder => Path.Combine(GameFolder, "Pinout-Update");
		static string ExtractFolder => Path.Combine(UpdateFolder, "New version");
		public static string NewVersionFolder => Path.Combine(ExtractFolder, "DLS-Workbench");

		public static void OnGameStarted()
		{
			if (Application.isEditor) return;

			ReadResultOfLastUpdate();

			string gameFolder = GameFolder;
			string updateFolder = UpdateFolder;
			cleanUpTask = Task.Run(() => CleanUp(gameFolder, updateFolder));

			if (!Main.ActiveAppSettings.DisableUpdateCheck) CheckInBackground();
		}

		public static void CheckInBackground()
		{
			if (stage is not (Stage.Idle or Stage.CheckFailed)) return;

			stage = Stage.Checking;
			canReplaceGameFiles = Application.platform == RuntimePlatform.WindowsPlayer && UpdateInstaller.CanReplaceGameFiles(GameFolder);
			string url = latestReleaseUrl;
			int check = checkNumber; // (a check started before Reset() mustn't overwrite what came after)

			Task.Run(async () =>
			{
				try
				{
					using HttpClient client = CreateClient();
					using CancellationTokenSource timeout = new(CheckTimeoutMs);
					using HttpResponseMessage response = await client.GetAsync(url, timeout.Token);
					response.EnsureSuccessStatusCode();

					Release release = ParseRelease(await response.Content.ReadAsStringAsync());
					if (check != checkNumber) return;
					latestRelease = release;
					stage = release.Version.ToInt() > Main.ModVersion.ToInt() ? Stage.Available : Stage.UpToDate;
				}
				catch (Exception e)
				{
					if (check != checkNumber) return;
					Debug.Log("Couldn't check for updates: " + e.GetBaseException().Message);
					stage = Stage.CheckFailed;
				}
			});
		}

		public static void DownloadInBackground()
		{
			if (stage != Stage.Available || !CanInstall) return;

			stage = Stage.Downloading;
			Interlocked.Exchange(ref downloadedBytes, 0);
			downloadCancellation = new CancellationTokenSource();

			Release release = latestRelease;
			CancellationToken cancelToken = downloadCancellation.Token;
			string updateFolder = UpdateFolder;
			string extractFolder = ExtractFolder;
			string newVersionFolder = NewVersionFolder;

			Task.Run(async () =>
			{
				try
				{
					await cleanUpTask;
					DeleteFolder(updateFolder);
					Directory.CreateDirectory(updateFolder);

					string zipPath = Path.Combine(updateFolder, DownloadFileName);
					await Download(release, zipPath, cancelToken);
					Extract(zipPath, extractFolder);
					File.Delete(zipPath);
					if (!UpdateInstaller.IsGameFolder(newVersionFolder)) throw new InvalidDataException("The download doesn't contain the game.");

					cancelToken.ThrowIfCancellationRequested();
					stage = Stage.ReadyToInstall;
				}
				catch (Exception e)
				{
					TryDeleteFolder(updateFolder);

					if (cancelToken.IsCancellationRequested) stage = Stage.Available;
					else Fail(e is HttpRequestException or OperationCanceledException ? "The connection to GitHub was lost." : e.Message);
				}
			});
		}

		public static void CancelDownload() => downloadCancellation?.Cancel();

		// Hand over to the new version, which will replace the current one as soon as it's closed
		public static void InstallIfReady()
		{
			if (stage == Stage.ReadyToInstall)
			{
				try
				{
					UpdateInstaller.StartInstaller(NewVersionFolder, GameFolder, UpdateFolder);
					stage = Stage.Installing;
				}
				catch (Exception e)
				{
					TryDeleteFolder(UpdateFolder);
					Debug.Log(e);
					Fail("Couldn't start the new version.");
				}
			}
			else if (stage == Stage.Installing)
			{
				UpdateInstaller.InstallerState state = UpdateInstaller.GetInstallerState(UpdateFolder);
				if (state == UpdateInstaller.InstallerState.Running) Application.Quit();
				else if (state == UpdateInstaller.InstallerState.Failed) Fail("Couldn't start the new version.");
			}
		}

		// Allow the player to try again
		public static void DismissFailure()
		{
			if (stage == Stage.Failed) stage = Stage.Available;
		}

		static void Fail(string message)
		{
			Debug.Log("Update failed: " + message);
			errorMessage = message;
			stage = Stage.Failed;
		}

		static HttpClient CreateClient()
		{
			HttpClient client = new() { Timeout = Timeout.InfiniteTimeSpan };
			client.DefaultRequestHeaders.Add("User-Agent", "DLS-Workbench"); // (required by GitHub)
			return client;
		}

		static Release ParseRelease(string json)
		{
			JObject releaseInfo = JObject.Parse(json);
			string versionName = (string)releaseInfo["tag_name"] ?? string.Empty;
			string pageUrl = (string)releaseInfo["html_url"];
			if (!Main.Version.TryParse(versionName.TrimStart('v'), out Main.Version version)) throw new InvalidDataException("Unknown version: " + versionName);

			Release release = new(version, IsFromRepository(pageUrl) ? pageUrl : repositoryUrl);
			if (releaseInfo["assets"] is not JArray assets) return release;

			foreach (JToken asset in assets)
			{
				if ((string)asset["name"] != DownloadFileName) continue;

				// Only accept a download if it's possible to check that it has arrived exactly the way that it was uploaded
				const string checksumPrefix = "sha256:";
				const int checksumLength = 64;
				string checksum = (string)asset["digest"] ?? string.Empty;
				string downloadUrl = (string)asset["browser_download_url"];
				if (!checksum.StartsWith(checksumPrefix) || checksum.Length != checksumPrefix.Length + checksumLength || !IsFromRepository(downloadUrl)) continue;

				release.DownloadUrl = downloadUrl;
				release.DownloadSize = (long)asset["size"];
				release.Checksum = checksum.Substring(checksumPrefix.Length);
			}

			return release;
		}

		static bool IsFromRepository(string url) => url != null && url.StartsWith(repositoryUrl, StringComparison.Ordinal);

		static async Task Download(Release release, string path, CancellationToken cancelToken)
		{
			using HttpClient client = CreateClient();
			using CancellationTokenSource stallTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancelToken);
			stallTimeout.CancelAfter(DownloadStallTimeoutMs);

			using HttpResponseMessage response = await client.GetAsync(release.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, stallTimeout.Token);
			response.EnsureSuccessStatusCode();

			using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
			using Stream source = await response.Content.ReadAsStreamAsync();
			using CancellationTokenRegistration closeOnCancel = stallTimeout.Token.Register(response.Dispose); // (reading doesn't always respond to the token by itself)
			using FileStream file = File.Create(path);
			byte[] buffer = new byte[1 << 16];
			long totalBytes = 0;

			while (true)
			{
				int numBytes;
				try
				{
					numBytes = await source.ReadAsync(buffer, 0, buffer.Length, stallTimeout.Token);
				}
				catch (Exception e) when (e is not OperationCanceledException)
				{
					throw new HttpRequestException(e.Message, e);
				}

				if (numBytes == 0) break;

				stallTimeout.CancelAfter(DownloadStallTimeoutMs);
				totalBytes += numBytes;
				if (totalBytes > release.DownloadSize) throw new InvalidDataException("The download is larger than it should be.");

				hash.AppendData(buffer, 0, numBytes);
				file.Write(buffer, 0, numBytes);
				Interlocked.Exchange(ref downloadedBytes, totalBytes);
			}

			string checksum = BitConverter.ToString(hash.GetHashAndReset()).Replace("-", string.Empty);
			bool isIntact = totalBytes == release.DownloadSize && string.Equals(checksum, release.Checksum, StringComparison.OrdinalIgnoreCase);
			if (!isIntact) throw new InvalidDataException("The download is damaged.");
		}

		static void Extract(string zipPath, string folder)
		{
			string root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;
			using ZipArchive zip = ZipFile.OpenRead(zipPath);

			foreach (ZipArchiveEntry entry in zip.Entries)
			{
				string path = Path.GetFullPath(Path.Combine(root, entry.FullName));
				if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("The download contains files that don't belong there.");

				bool isFolder = entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\");
				Directory.CreateDirectory(isFolder ? path : Path.GetDirectoryName(path));
				if (isFolder) continue;

				using Stream source = entry.Open();
				using FileStream file = File.Create(path);
				source.CopyTo(file);
			}
		}

		static void ReadResultOfLastUpdate()
		{
			LastUpdateMessage = null;

			try
			{
				(bool hasResult, bool succeeded, string message) = UpdateInstaller.ReadResult(UpdateFolder);
				if (!hasResult) return;

				LastUpdateSucceeded = succeeded;
				LastUpdateMessage = succeeded ? "Updated to version " + Main.ModVersion : "The update couldn't be installed, so this is still the old version. " + message;
				UpdateInstaller.DeleteResult(UpdateFolder);
			}
			catch (Exception e)
			{
				Debug.Log("Couldn't read result of update: " + e.Message);
			}
		}

		// Remove what's left of the last update
		static void CleanUp(string gameFolder, string updateFolder)
		{
			const int maxAttempts = 20;

			// The installer may still be busy closing
			for (int i = 0; i < maxAttempts && Directory.Exists(updateFolder); i++)
			{
				if (!TryDeleteFolder(updateFolder)) Thread.Sleep(500);
			}

			UpdateInstaller.DeleteOldFiles(gameFolder);
		}

		static void DeleteFolder(string path)
		{
			if (Directory.Exists(path)) Directory.Delete(path, true);
		}

		static bool TryDeleteFolder(string path)
		{
			try
			{
				DeleteFolder(path);
				return true;
			}
			catch (Exception)
			{
				return false;
			}
		}

		static volatile int checkNumber;

		public static void Reset()
		{
			checkNumber++;
			stage = Stage.Idle;
			latestRelease = null;
			errorMessage = null;
			LastUpdateMessage = null;
		}

		class Release
		{
			public readonly Main.Version Version;
			public readonly string PageUrl;

			// Null if there isn't a download that the game can install by itself
			public string DownloadUrl;
			public long DownloadSize;
			public string Checksum;

			public Release(Main.Version version, string pageUrl)
			{
				Version = version;
				PageUrl = pageUrl;
			}
		}
	}
}
