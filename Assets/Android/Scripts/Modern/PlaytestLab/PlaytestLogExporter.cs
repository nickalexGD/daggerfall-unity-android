// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// One-tap export of the latest playtest .jsonl log: clipboard, share sheet, and local copies.
    /// </summary>
    public static class PlaytestLogExporter
    {
        const int MaxClipboardLines = 400;

        public struct ExportResult
        {
            public bool Ok;
            public string Message;
            public string SourcePath;
            public int EventCount;
            public int LineCount;
        }

        public static ExportResult ExportLatest()
        {
            if (PlaytestTelemetryLogger.IsRecording)
                PlaytestTelemetryLogger.WriteSnapshotNow("pre_export");

            string source = ResolveLatestLogPath();
            if (string.IsNullOrEmpty(source) || !File.Exists(source))
            {
                return new ExportResult
                {
                    Ok = false,
                    Message = "No playtest log found. Turn Telemetry Logging ON first.",
                };
            }

            string allText;
            try
            {
                PlaytestTelemetryLogger.FlushNow();
                allText = PlaytestGitHubUploader.ReadAllTextShared(source);
            }
            catch (Exception ex)
            {
                return new ExportResult
                {
                    Ok = false,
                    Message = "Failed to read log: " + ex.Message,
                    SourcePath = source,
                };
            }

            string[] lines = allText.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            int eventCount = lines.Length;
            string clipboardText = BuildClipboardText(lines);

            // Always mirror to latest_playtest.jsonl
            string persistentDir = Path.Combine(Application.persistentDataPath, "PlaytestLogs");
            string latestPath = Path.Combine(persistentDir, "latest_playtest.jsonl");
            try
            {
                Directory.CreateDirectory(persistentDir);
                File.WriteAllText(latestPath, allText);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[PlaytestLogExporter] latest copy failed: " + ex.Message);
            }

            // Best-effort public Download folder copy (may fail under Scoped Storage)
            bool downloadOk = false;
            string downloadPath = string.Empty;
            try
            {
                string downloadDir = "/storage/emulated/0/Download/DaggerfallPlaytestLogs";
                Directory.CreateDirectory(downloadDir);
                downloadPath = Path.Combine(downloadDir, Path.GetFileName(source));
                File.WriteAllText(downloadPath, allText);
                CopyOlderLogs(persistentDir, downloadDir, Path.GetFileName(source));
                downloadOk = true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[PlaytestLogExporter] Download copy skipped: " + ex.Message);
            }

            try
            {
                GUIUtility.systemCopyBuffer = clipboardText;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[PlaytestLogExporter] Clipboard failed: " + ex.Message);
            }

            bool shareOk = TryAndroidShare(clipboardText, Path.GetFileName(source));

            var sb = new StringBuilder(160);
            sb.Append("Copied log to clipboard");
            if (shareOk)
                sb.Append(" & opened Share sheet");
            sb.AppendFormat(" ({0} events)", eventCount);
            if (downloadOk)
                sb.Append(". Also saved to Download/DaggerfallPlaytestLogs/");
            else
                sb.Append(". Saved under app PlaytestLogs/latest_playtest.jsonl");

            return new ExportResult
            {
                Ok = true,
                Message = sb.ToString(),
                SourcePath = source,
                EventCount = eventCount,
                LineCount = lines.Length,
            };
        }

        // Long sessions span several files, so the Download folder gets every retained log.
        static void CopyOlderLogs(string fromDir, string toDir, string skipName)
        {
            string[] files = Directory.GetFiles(fromDir, "playtest_*.jsonl");
            for (int i = 0; i < files.Length; i++)
            {
                string name = Path.GetFileName(files[i]);
                if (name == skipName)
                    continue;
                var target = new FileInfo(Path.Combine(toDir, name));
                if (!target.Exists || target.Length != new FileInfo(files[i]).Length)
                    File.Copy(files[i], target.FullName, true);
            }
        }

        static string ResolveLatestLogPath()
        {
            if (!string.IsNullOrEmpty(PlaytestTelemetryLogger.CurrentLogPath)
                && File.Exists(PlaytestTelemetryLogger.CurrentLogPath))
                return PlaytestTelemetryLogger.CurrentLogPath;

            string dir = Path.Combine(Application.persistentDataPath, "PlaytestLogs");
            if (!Directory.Exists(dir))
                return null;

            string[] files = Directory.GetFiles(dir, "playtest_*.jsonl");
            if (files == null || files.Length == 0)
            {
                string latestMirror = Path.Combine(dir, "latest_playtest.jsonl");
                return File.Exists(latestMirror) ? latestMirror : null;
            }
            Array.Sort(files, (a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
            return files[0];
        }

        static string BuildClipboardText(string[] lines)
        {
            var sb = new StringBuilder(Math.Min(lines.Length, MaxClipboardLines) * 120 + 200);
            sb.AppendLine("# Daggerfall Playtest Log");
            sb.Append("# file=").AppendLine(PlaytestTelemetryLogger.CurrentLogFileName ?? "latest");
            sb.Append("# events=").AppendLine(lines.Length.ToString());
            sb.Append("# device=").AppendLine(SystemInfo.deviceModel);
            sb.Append("# screen=").Append(Screen.width).Append('x').AppendLine(Screen.height.ToString());
            sb.AppendLine("# --- jsonl ---");

            int start = Math.Max(0, lines.Length - MaxClipboardLines);
            if (start > 0)
                sb.AppendLine(string.Format("# ... truncated {0} earlier lines ...", start));

            for (int i = start; i < lines.Length; i++)
                sb.AppendLine(lines[i]);

            return sb.ToString();
        }

        static bool TryAndroidShare(string text, string title)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                using (AndroidJavaObject intent = new AndroidJavaObject("android.content.Intent", "android.intent.action.SEND"))
                {
                    intent.Call<AndroidJavaObject>("setType", "text/plain");
                    intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.SUBJECT", title ?? "playtest log");
                    intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.TEXT", text ?? string.Empty);

                    using (AndroidJavaClass intentClass = new AndroidJavaClass("android.content.Intent"))
                    using (AndroidJavaObject chooser = intentClass.CallStatic<AndroidJavaObject>(
                        "createChooser", intent, "Share playtest log"))
                    {
                        activity.Call("startActivity", chooser);
                    }
                    return true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[PlaytestLogExporter] Share intent failed: " + ex.Message);
                return false;
            }
#else
            Debug.Log("[PlaytestLogExporter] Share sheet is Android-only. Clipboard filled (" + (text != null ? text.Length : 0) + " chars).");
            return false;
#endif
        }
    }
}
