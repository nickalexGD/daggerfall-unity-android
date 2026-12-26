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
        // v2: bump so the first launch of the new APK re-captures tombstones still in
        // Android's getHistoricalProcessExitReasons ring buffer (lossless base64).
        const string PrefsKey = "PlaytestLab_LastExitTimestampMs_v2";
        const int MaxTraceBytes = 512 * 1024;
        const int TraceChunkBytes = 8192;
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

                                string traceBase64;
                                int traceBytes;
                                bool traceTruncated;
                                bool hasTrace = TryCaptureTraceBase64(info, out traceBase64, out traceBytes, out traceTruncated);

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
                                if (hasTrace)
                                {
                                    AppendField(sb, "traceBase64", traceBase64);
                                    AppendNumber(sb, "traceBytes", traceBytes);
                                    AppendBool(sb, "traceTruncated", traceTruncated);
                                }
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

        /// <summary>
        /// Lossless capture of ApplicationExitInfo.getTraceInputStream() bytes as base64.
        /// Uses AndroidJNI bulk reads to avoid Unity's byte[] in-place copy trap and to
        /// stay far under MaxTraceBytes JNI call counts (~64 chunks of 8 KB).
        /// </summary>
        static bool TryCaptureTraceBase64(AndroidJavaObject info, out string base64, out int byteCount, out bool truncated)
        {
            base64 = string.Empty;
            byteCount = 0;
            truncated = false;

            AndroidJavaObject stream = null;
            try
            {
                stream = info.Call<AndroidJavaObject>("getTraceInputStream");
                if (stream == null)
                    return false;

                byte[] bytes = ReadStreamRawBytes(stream, out truncated);
                if (bytes == null || bytes.Length == 0)
                    return false;

                byteCount = bytes.Length;
                base64 = Convert.ToBase64String(bytes);
                return true;
            }
            catch
            {
                base64 = string.Empty;
                byteCount = 0;
                truncated = false;
                return false;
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

        /// <summary>
        /// Bulk-read an InputStream via JNI InputStream.read(byte[],int,int).
        /// Avoids AndroidJavaObject.Call&lt;int&gt;("read", csharpByteArray) which does not
        /// reliably copy bytes back into the managed array on Unity IL2CPP.
        /// </summary>
        static byte[] ReadStreamRawBytes(AndroidJavaObject stream, out bool truncated)
        {
            truncated = false;

            IntPtr streamPtr = stream.GetRawObject();
            if (streamPtr == IntPtr.Zero)
                return null;

            IntPtr streamClass = IntPtr.Zero;
            IntPtr javaBuf = IntPtr.Zero;
            try
            {
                streamClass = AndroidJNI.GetObjectClass(streamPtr);
                if (streamClass == IntPtr.Zero)
                    return null;

                IntPtr readMethod = AndroidJNI.GetMethodID(streamClass, "read", "([BII)I");
                if (readMethod == IntPtr.Zero)
                    return null;

                javaBuf = AndroidJNI.NewSByteArray(TraceChunkBytes);
                if (javaBuf == IntPtr.Zero)
                    return null;

                using (var ms = new MemoryStream(Math.Min(MaxTraceBytes, TraceChunkBytes * 4)))
                {
                    var args = new jvalue[3];
                    args[0].l = javaBuf;
                    args[1].i = 0;

                    while (true)
                    {
                        int remaining = MaxTraceBytes - (int)ms.Length;
                        if (remaining <= 0)
                        {
                            // Cap hit — peek one more byte to detect truncation.
                            args[2].i = 1;
                            int extra = AndroidJNI.CallIntMethod(streamPtr, readMethod, args);
                            truncated = extra > 0;
                            break;
                        }

                        args[2].i = Math.Min(TraceChunkBytes, remaining);
                        int n = AndroidJNI.CallIntMethod(streamPtr, readMethod, args);
                        if (n < 0)
                            break; // EOF
                        if (n == 0)
                            break; // avoid spin on quirky streams

                        sbyte[] chunk = AndroidJNI.FromSByteArray(javaBuf);
                        if (chunk == null || chunk.Length < n)
                            break;

                        byte[] managed = new byte[n];
                        Buffer.BlockCopy(chunk, 0, managed, 0, n);
                        ms.Write(managed, 0, n);
                    }

                    return ms.Length > 0 ? ms.ToArray() : null;
                }
            }
            finally
            {
                if (javaBuf != IntPtr.Zero)
                {
                    try { AndroidJNI.DeleteLocalRef(javaBuf); } catch { /* ignore */ }
                }
                if (streamClass != IntPtr.Zero)
                {
                    try { AndroidJNI.DeleteLocalRef(streamClass); } catch { /* ignore */ }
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

        static void AppendBool(StringBuilder sb, string key, bool value)
        {
            sb.Append('"').Append(key).Append("\":").Append(value ? "true" : "false").Append(',');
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
