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
    /// Captures Android ApplicationExitInfo (API 30+) on next launch into a standalone
    /// playtest_exit_*.jsonl so UploadPendingPreviousSessions picks it up automatically.
    /// Fully guarded — must never crash the game or fail to compile off-Android.
    /// </summary>
    public static class PlaytestAndroidExitInfo
    {
        const string PrefsKey = "PlaytestLab_LastExitTimestampMs";
        const int MaxTraceBytes = 4096;
        const int MaxRecords = 5;

        /// <summary>
        /// Read recent process exit reasons newer than the last saved timestamp and write
        /// a standalone jsonl under PlaytestLogs. Safe to call every launch.
        /// </summary>
        public static void CaptureOnLaunch()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                CaptureOnLaunchInternal();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[PlaytestExitInfo] Capture failed: " + ex.Message);
            }
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static void CaptureOnLaunchInternal()
        {
            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
            {
                int sdk = version.GetStatic<int>("SDK_INT");
                if (sdk < 30)
                    return;
            }

            long lastSeenMs = 0;
            try
            {
                string raw = PlayerPrefs.GetString(PrefsKey, "0");
                long.TryParse(raw, out lastSeenMs);
            }
            catch { lastSeenMs = 0; }

            using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                if (activity == null)
                    return;

                string packageName = activity.Call<string>("getPackageName");
                using (AndroidJavaObject am = activity.Call<AndroidJavaObject>("getSystemService", "activity"))
                {
                    if (am == null)
                        return;

                    using (AndroidJavaObject list = am.Call<AndroidJavaObject>(
                        "getHistoricalProcessExitReasons", packageName, 0, MaxRecords))
                    {
                        if (list == null)
                            return;

                        int count = list.Call<int>("size");
                        if (count <= 0)
                            return;

                        long newestMs = lastSeenMs;
                        var sb = new StringBuilder(1024);
                        int written = 0;

                        for (int i = 0; i < count; i++)
                        {
                            using (AndroidJavaObject info = list.Call<AndroidJavaObject>("get", i))
                            {
                                if (info == null)
                                    continue;

                                long ts = 0;
                                try { ts = info.Call<long>("getTimestamp"); }
                                catch { continue; }
                                if (ts <= lastSeenMs)
                                    continue;
                                if (ts > newestMs)
                                    newestMs = ts;

                                int reason = 0;
                                int status = 0;
                                string description = string.Empty;
                                long pss = 0;
                                long rss = 0;
                                try { reason = info.Call<int>("getReason"); } catch { /* ignore */ }
                                try { status = info.Call<int>("getStatus"); } catch { /* ignore */ }
                                try { description = info.Call<string>("getDescription") ?? string.Empty; } catch { /* ignore */ }
                                try { pss = info.Call<long>("getPss"); } catch { /* ignore */ }
                                try { rss = info.Call<long>("getRss"); } catch { /* ignore */ }

                                string traceSnippet = ReadTraceSnippet(info);

                                if (sb.Length > 0)
                                    sb.Append('\n');
                                sb.Append('{');
                                AppendField(sb, "utc", DateTime.UtcNow.ToString("o"));
                                AppendField(sb, "type", "android_exit_info");
                                AppendNumber(sb, "timestampMs", ts);
                                AppendField(sb, "reason", ReasonName(reason));
                                AppendNumber(sb, "reasonCode", reason);
                                AppendNumber(sb, "status", status);
                                AppendField(sb, "description", description);
                                AppendNumber(sb, "pssKb", pss);
                                AppendNumber(sb, "rssKb", rss);
                                if (!string.IsNullOrEmpty(traceSnippet))
                                    AppendField(sb, "trace", traceSnippet);
                                if (sb.Length > 0 && sb[sb.Length - 1] == ',')
                                    sb.Length--;
                                sb.Append('}');
                                written++;
                            }
                        }

                        if (written <= 0)
                            return;

                        string dir = Path.Combine(Application.persistentDataPath, "PlaytestLogs");
                        Directory.CreateDirectory(dir);
                        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                        // playtest_*.jsonl so UploadPendingPreviousSessions picks it up.
                        string path = Path.Combine(dir, "playtest_exit_" + stamp + ".jsonl");
                        File.WriteAllText(path, sb.ToString() + "\n", Encoding.UTF8);

                        PlayerPrefs.SetString(PrefsKey, newestMs.ToString());
                        PlayerPrefs.Save();
                        Debug.Log(string.Format("[PlaytestExitInfo] Wrote {0} exit record(s) to {1}", written, Path.GetFileName(path)));
                    }
                }
            }
        }

        static string ReadTraceSnippet(AndroidJavaObject info)
        {
            AndroidJavaObject stream = null;
            try
            {
                stream = info.Call<AndroidJavaObject>("getTraceInputStream");
                if (stream == null)
                    return string.Empty;

                var sb = new StringBuilder(256);
                for (int i = 0; i < MaxTraceBytes; i++)
                {
                    int b = stream.Call<int>("read");
                    if (b < 0)
                        break;
                    if (b == '\n' || b == '\r' || b == '\t' || (b >= 32 && b < 127))
                        sb.Append((char)b);
                    else
                        sb.Append('?');
                }
                return sb.ToString();
            }
            catch
            {
                return string.Empty;
            }
            finally
            {
                if (stream != null)
                {
                    try { stream.Call("close"); } catch { /* ignore */ }
                    try { stream.Dispose(); } catch { /* ignore */ }
                }
            }
        }

        static string ReasonName(int reason)
        {
            switch (reason)
            {
                case 1: return "EXIT_SELF";
                case 2: return "SIGNALED";
                case 3: return "LOW_MEMORY";
                case 4: return "CRASH";
                case 5: return "CRASH_NATIVE";
                case 6: return "ANR";
                case 7: return "INITIALIZATION_FAILURE";
                case 8: return "PERMISSION_CHANGE";
                case 9: return "EXCESSIVE_RESOURCE_USAGE";
                case 10: return "USER_REQUESTED";
                case 11: return "USER_STOPPED";
                case 12: return "DEPENDENCY_DIED";
                case 13: return "OTHER";
                case 14: return "FREEZER";
                case 15: return "PACKAGE_STATE_CHANGE";
                case 16: return "PACKAGE_UPDATED";
                default: return "UNKNOWN_" + reason;
            }
        }

        static void AppendField(StringBuilder sb, string key, string value)
        {
            sb.Append('"').Append(key).Append("\":\"")
                .Append(Esc(value)).Append("\",");
        }

        static void AppendNumber(StringBuilder sb, string key, long value)
        {
            sb.Append('"').Append(key).Append("\":").Append(value).Append(',');
        }

        static string Esc(string s)
        {
            if (string.IsNullOrEmpty(s))
                return string.Empty;
            return s.Replace("\\", "\\\\")
                .Replace("\"", "\\\"")
                .Replace("\n", "\\n")
                .Replace("\r", "\\r")
                .Replace("\t", "\\t");
        }
#endif
    }
}
