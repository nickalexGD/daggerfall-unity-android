// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Uploads playtest .jsonl logs to the dedicated <c>playtest-logs</c> branch via GitHub Contents API.
    /// Token is read only from PlayerPrefs — never hardcoded.
    /// </summary>
    public static class PlaytestGitHubUploader
    {
        public const string TokenPrefsKey = "PlaytestLab_GitHubToken";
        const string UploadedPrefsKey = "PlaytestLab_UploadedLogs";
        const string OwnerRepo = "nickalexGD/daggerfall-unity-android";
        const string LogsBranch = "playtest-logs";
        const string BaseBranch = "android";
        const string ApiRoot = "https://api.github.com/repos/" + OwnerRepo;

        public static bool HasToken
        {
            get { return !string.IsNullOrEmpty(GetToken()); }
        }

        public static string MaskedTokenStatus
        {
            get
            {
                string t = GetToken();
                if (string.IsNullOrEmpty(t))
                    return "GitHub Token: Not set";
                return "GitHub Token: Saved [OK]";
            }
        }

        public static string GetToken()
        {
            return PlayerPrefs.GetString(TokenPrefsKey, string.Empty);
        }

        public static bool SaveTokenFromClipboard(out string status)
        {
            string clip = string.Empty;
            try { clip = GUIUtility.systemCopyBuffer ?? string.Empty; }
            catch { clip = string.Empty; }

            clip = (clip ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(clip))
            {
                status = "Clipboard empty - copy a GitHub PAT first.";
                return false;
            }

            // Basic sanity: tokens are one reasonably long word. Exporting puts a whole log on the
            // clipboard, which must not be saved as a token. Never echo the value.
            if (clip.Length < 20 || clip.Length > 255 || clip.IndexOfAny(new[] { ' ', '\t', '\r', '\n' }) >= 0)
            {
                status = "Clipboard does not look like a GitHub token.";
                return false;
            }

            PlayerPrefs.SetString(TokenPrefsKey, clip);
            PlayerPrefs.Save();
            status = "GitHub Token: Saved [OK]";
            return true;
        }

        public static void ClearToken()
        {
            PlayerPrefs.DeleteKey(TokenPrefsKey);
            PlayerPrefs.Save();
        }

        const int RequestTimeoutSeconds = 15;
        const float UploadStaleSeconds = 60f;

        static bool isUploading;
        static float uploadStartedRealtime;

        /// <summary>Last auto-upload result for Playtest Lab status display.</summary>
        public static string LastAutoUploadStatus { get; private set; }

        public static bool IsLogUploaded(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
                return false;
            return LoadUploadedNames().Contains(fileName);
        }

        /// <summary>Clear a stuck upload latch (host destroyed / stale coroutine).</summary>
        public static void ClearUploadLatch()
        {
            isUploading = false;
        }

        static bool TryBeginUpload()
        {
            if (isUploading)
            {
                if (Time.realtimeSinceStartup - uploadStartedRealtime > UploadStaleSeconds)
                {
                    Debug.LogWarning("[PlaytestUpload] Clearing stale isUploading latch.");
                    isUploading = false;
                }
                else
                    return false;
            }
            isUploading = true;
            uploadStartedRealtime = Time.realtimeSinceStartup;
            return true;
        }

        public static void UploadLatest(MonoBehaviour host, Action<string> onStatus)
        {
            if (host == null)
            {
                if (onStatus != null)
                    onStatus("Internal error: no host for upload coroutine.");
                return;
            }
            if (!TryBeginUpload())
            {
                if (onStatus != null)
                    onStatus("Upload already in progress...");
                return;
            }
            host.StartCoroutine(UploadLatestRoutine(onStatus));
        }

        /// <summary>
        /// Best-effort upload of prior-session .jsonl files (skips the active recording file).
        /// Call on launch — guarded against concurrent duplicates.
        /// </summary>
        public static void UploadPendingPreviousSessions(MonoBehaviour host, string activeLogPath)
        {
            if (host == null || !HasToken)
                return;
            if (!TryBeginUpload())
                return;
            host.StartCoroutine(UploadPendingPreviousSessionsRoutine(activeLogPath));
        }

        static IEnumerator UploadPendingPreviousSessionsRoutine(string activeLogPath)
        {
            try
            {
                yield return UploadPendingPreviousSessionsBody(activeLogPath);
            }
            finally
            {
                isUploading = false;
            }
        }

        static IEnumerator UploadPendingPreviousSessionsBody(string activeLogPath)
        {
            string token = GetToken();
            if (string.IsNullOrEmpty(token))
                yield break;

            string dir = Path.Combine(Application.persistentDataPath, "PlaytestLogs");
            if (!Directory.Exists(dir))
                yield break;

            string[] files = null;
            try { files = Directory.GetFiles(dir, "playtest_*.jsonl"); }
            catch { files = null; }
            if (files == null || files.Length == 0)
                yield break;

            string activeName = string.IsNullOrEmpty(activeLogPath)
                ? null
                : Path.GetFileName(activeLogPath);

            bool branchOk = false;
            string branchErr = null;
            yield return EnsureBranchExists(token, err =>
            {
                branchOk = string.IsNullOrEmpty(err);
                branchErr = err;
            });
            if (!branchOk)
            {
                SetAutoUploadStatus("Auto-upload error: " + (branchErr ?? "branch check failed"), true);
                yield break;
            }

            Array.Sort(files, (a, b) => File.GetLastWriteTimeUtc(a).CompareTo(File.GetLastWriteTimeUtc(b)));
            HashSet<string> uploaded = LoadUploadedNames();
            int okCount = 0;
            string lastError = null;
            for (int i = 0; i < files.Length; i++)
            {
                string path = files[i];
                string name = Path.GetFileName(path);
                if (string.IsNullOrEmpty(name))
                    continue;
                if (!string.IsNullOrEmpty(activeName)
                    && string.Equals(name, activeName, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (uploaded.Contains(name))
                    continue;
                if (!File.Exists(path))
                    continue;

                bool ok = false;
                string err = null;
                yield return UploadOneFile(token, path, (success, e) => { ok = success; err = e; });
                if (ok)
                {
                    MarkUploaded(name);
                    uploaded.Add(name);
                    okCount++;
                }
                else if (!string.IsNullOrEmpty(err))
                    lastError = err;
            }

            if (okCount > 0 && string.IsNullOrEmpty(lastError))
                SetAutoUploadStatus(string.Format("Auto-uploaded {0} log{1} [OK]", okCount, okCount == 1 ? string.Empty : "s"), false);
            else if (okCount > 0)
                SetAutoUploadStatus(string.Format("Auto-uploaded {0} log{1} (some failed: {2})", okCount, okCount == 1 ? string.Empty : "s", lastError), true);
            else if (!string.IsNullOrEmpty(lastError))
                SetAutoUploadStatus("Auto-upload error: " + lastError, true);
        }

        static void SetAutoUploadStatus(string msg, bool warn)
        {
            LastAutoUploadStatus = msg ?? string.Empty;
            if (warn)
                Debug.LogWarning("[PlaytestUpload] " + LastAutoUploadStatus);
            else if (!string.IsNullOrEmpty(LastAutoUploadStatus))
                Debug.Log("[PlaytestUpload] " + LastAutoUploadStatus);
            if (!string.IsNullOrEmpty(LastAutoUploadStatus))
                PlaytestStatusToast.Show(LastAutoUploadStatus);
        }

        static IEnumerator UploadLatestRoutine(Action<string> onStatus)
        {
            try
            {
                yield return UploadLatestBody(onStatus);
            }
            finally
            {
                isUploading = false;
            }
        }

        static IEnumerator UploadLatestBody(Action<string> onStatus)
        {
            string token = GetToken();
            if (string.IsNullOrEmpty(token))
            {
                Report(onStatus, "Token missing - Paste GitHub Token first.");
                yield break;
            }

            PlaytestTelemetryLogger.FlushNow();
            string path = PlaytestTelemetryLogger.CurrentLogPath;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                // Fall back to newest file
                string dir = Path.Combine(Application.persistentDataPath, "PlaytestLogs");
                if (Directory.Exists(dir))
                {
                    string[] files = Directory.GetFiles(dir, "playtest_*.jsonl");
                    if (files != null && files.Length > 0)
                    {
                        Array.Sort(files, (a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
                        path = files[0];
                    }
                }
            }

            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                Report(onStatus, "No playtest log to upload.");
                yield break;
            }

            string fileName = Path.GetFileName(path);

            Report(onStatus, "Uploading...");

            // Ensure playtest-logs branch exists
            bool branchOk = false;
            string branchError = null;
            yield return EnsureBranchExists(token, err =>
            {
                branchOk = string.IsNullOrEmpty(err);
                branchError = err;
            });

            if (!branchOk)
            {
                Report(onStatus, branchError ?? "Could not ensure playtest-logs branch.");
                yield break;
            }

            bool latestOk = false;
            string latestError = null;
            yield return UploadOneFile(token, path, (ok, err) =>
            {
                latestOk = ok;
                latestError = err;
            });

            if (!latestOk)
            {
                Report(onStatus, latestError ?? "Upload failed.");
                yield break;
            }

            // Keep the live recording file unmarked so a later Upload Latest can resend growth.
            if (!(PlaytestTelemetryLogger.IsRecording
                && string.Equals(fileName, PlaytestTelemetryLogger.CurrentLogFileName, StringComparison.OrdinalIgnoreCase)))
                MarkUploaded(fileName);

            int extraOk = 0;
            int extraFail = 0;
            List<string> pending = CollectUnuploadedLogs(fileName);
            for (int i = 0; i < pending.Count; i++)
            {
                string extraPath = pending[i];
                string extraName = Path.GetFileName(extraPath);
                Report(onStatus, string.Format("Uploaded {0} [OK]. Sending {1}...", fileName, extraName));
                bool extraSuccess = false;
                yield return UploadOneFile(token, extraPath, (ok, err) => { extraSuccess = ok; });
                if (extraSuccess)
                {
                    MarkUploaded(extraName);
                    extraOk++;
                }
                else
                    extraFail++;
            }

            if (extraOk == 0 && extraFail == 0)
                Report(onStatus, string.Format("Uploaded to playtest-logs/{0} [OK]", fileName));
            else if (extraFail == 0)
                Report(onStatus, string.Format("Uploaded to playtest-logs/{0} [OK] (+{1} older)", fileName, extraOk));
            else
                Report(onStatus, string.Format("Uploaded to playtest-logs/{0} [OK] (+{1} older, {2} failed)", fileName, extraOk, extraFail));
        }

        static IEnumerator UploadOneFile(string token, string path, Action<bool, string> onDone)
        {
            string fileName = Path.GetFileName(path);
            string content;
            try { content = ReadAllTextShared(path); }
            catch (Exception ex)
            {
                onDone(false, "Read failed: " + ex.Message);
                yield break;
            }

            string apiPath = "playtest-logs/" + fileName;
            string url = ApiRoot + "/contents/" + apiPath;
            string b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(content));
            string body = string.Format(
                "{{\"message\":\"Playtest log {0}\",\"content\":\"{1}\",\"branch\":\"{2}\"}}",
                EscJson(fileName),
                b64,
                LogsBranch);

            using (UnityWebRequest req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPUT))
            {
                byte[] raw = Encoding.UTF8.GetBytes(body);
                req.uploadHandler = new UploadHandlerRaw(raw);
                req.downloadHandler = new DownloadHandlerBuffer();
                ApplyAuth(req, token);
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = RequestTimeoutSeconds;

                yield return req.SendWebRequest();

#if UNITY_2020_2_OR_NEWER
                bool failed = req.result != UnityWebRequest.Result.Success;
#else
                bool failed = req.isNetworkError || req.isHttpError;
#endif
                long code = req.responseCode;
                string resp = req.downloadHandler != null ? req.downloadHandler.text : string.Empty;

                if ((failed || (code != 201 && code != 200)) && code == 422)
                {
                    string existingSha = null;
                    yield return GetExistingFileSha(token, apiPath, sha => existingSha = sha);
                    if (!string.IsNullOrEmpty(existingSha))
                    {
                        string updateBody = string.Format(
                            "{{\"message\":\"Playtest log {0} (update)\",\"content\":\"{1}\",\"branch\":\"{2}\",\"sha\":\"{3}\"}}",
                            EscJson(fileName),
                            b64,
                            LogsBranch,
                            existingSha);
                        using (UnityWebRequest retry = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPUT))
                        {
                            byte[] raw2 = Encoding.UTF8.GetBytes(updateBody);
                            retry.uploadHandler = new UploadHandlerRaw(raw2);
                            retry.downloadHandler = new DownloadHandlerBuffer();
                            ApplyAuth(retry, token);
                            retry.SetRequestHeader("Content-Type", "application/json");
                            retry.timeout = RequestTimeoutSeconds;
                            yield return retry.SendWebRequest();
#if UNITY_2020_2_OR_NEWER
                            bool retryFailed = retry.result != UnityWebRequest.Result.Success;
#else
                            bool retryFailed = retry.isNetworkError || retry.isHttpError;
#endif
                            long code2 = retry.responseCode;
                            if (!retryFailed && (code2 == 200 || code2 == 201))
                            {
                                onDone(true, null);
                                yield break;
                            }
                            onDone(false, SummarizeHttpError(code2, retry.downloadHandler != null ? retry.downloadHandler.text : null));
                            yield break;
                        }
                    }
                }

                if (failed || (code != 201 && code != 200))
                {
                    onDone(false, SummarizeHttpError(code, resp));
                    yield break;
                }

                onDone(true, null);
            }
        }

        /// <summary>
        /// Read a log that may still be open by the telemetry writer (FileShare.ReadWrite).
        /// </summary>
        public static string ReadAllTextShared(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var sr = new StreamReader(fs, Encoding.UTF8))
                return sr.ReadToEnd();
        }

        static List<string> CollectUnuploadedLogs(string latestFileName)
        {
            var result = new List<string>();
            string dir = Path.Combine(Application.persistentDataPath, "PlaytestLogs");
            if (!Directory.Exists(dir))
                return result;

            HashSet<string> uploaded = LoadUploadedNames();
            string[] files = Directory.GetFiles(dir, "playtest_*.jsonl");
            if (files == null || files.Length == 0)
                return result;

            Array.Sort(files, (a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
            string currentName = PlaytestTelemetryLogger.CurrentLogFileName;
            for (int i = 0; i < files.Length; i++)
            {
                string name = Path.GetFileName(files[i]);
                if (string.Equals(name, latestFileName, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (PlaytestTelemetryLogger.IsRecording
                    && string.Equals(name, currentName, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (uploaded.Contains(name))
                    continue;
                result.Add(files[i]);
            }
            return result;
        }

        static HashSet<string> LoadUploadedNames()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string raw = PlayerPrefs.GetString(UploadedPrefsKey, string.Empty);
            if (string.IsNullOrEmpty(raw))
                return set;
            string[] parts = raw.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
                set.Add(parts[i]);
            return set;
        }

        static void MarkUploaded(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
                return;
            HashSet<string> set = LoadUploadedNames();
            set.Add(fileName);
            var sb = new StringBuilder();
            foreach (string name in set)
            {
                if (sb.Length > 0)
                    sb.Append('|');
                sb.Append(name);
            }
            PlayerPrefs.SetString(UploadedPrefsKey, sb.ToString());
            PlayerPrefs.Save();
        }

        static IEnumerator GetExistingFileSha(string token, string apiPath, Action<string> onDone)
        {
            string url = ApiRoot + "/contents/" + apiPath + "?ref=" + LogsBranch;
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                ApplyAuth(req, token);
                req.timeout = RequestTimeoutSeconds;
                yield return req.SendWebRequest();
#if UNITY_2020_2_OR_NEWER
                bool failed = req.result != UnityWebRequest.Result.Success;
#else
                bool failed = req.isNetworkError || req.isHttpError;
#endif
                if (failed || req.responseCode != 200)
                {
                    onDone(null);
                    yield break;
                }
                onDone(ExtractJsonString(req.downloadHandler.text, "sha"));
            }
        }

        static IEnumerator EnsureBranchExists(string token, Action<string> onDone)
        {
            string refUrl = ApiRoot + "/git/ref/heads/" + LogsBranch;
            using (UnityWebRequest getRef = UnityWebRequest.Get(refUrl))
            {
                ApplyAuth(getRef, token);
                getRef.timeout = RequestTimeoutSeconds;
                yield return getRef.SendWebRequest();

#if UNITY_2020_2_OR_NEWER
                bool getFailed = getRef.result != UnityWebRequest.Result.Success;
#else
                bool getFailed = getRef.isNetworkError || getRef.isHttpError;
#endif
                if (!getFailed && getRef.responseCode == 200)
                {
                    onDone(null);
                    yield break;
                }

                if (getRef.responseCode != 404 && getFailed)
                {
                    onDone(SummarizeHttpError(getRef.responseCode, getRef.downloadHandler != null ? getRef.downloadHandler.text : null));
                    yield break;
                }
            }

            // Create from android HEAD
            string androidSha = null;
            string androidErr = null;
            yield return GetBranchSha(token, BaseBranch, (sha, err) =>
            {
                androidSha = sha;
                androidErr = err;
            });

            if (string.IsNullOrEmpty(androidSha))
            {
                onDone(androidErr ?? "Could not read android branch SHA.");
                yield break;
            }

            string createBody = string.Format(
                "{{\"ref\":\"refs/heads/{0}\",\"sha\":\"{1}\"}}",
                LogsBranch,
                androidSha);

            using (UnityWebRequest create = new UnityWebRequest(ApiRoot + "/git/refs", UnityWebRequest.kHttpVerbPOST))
            {
                byte[] raw = Encoding.UTF8.GetBytes(createBody);
                create.uploadHandler = new UploadHandlerRaw(raw);
                create.downloadHandler = new DownloadHandlerBuffer();
                ApplyAuth(create, token);
                create.SetRequestHeader("Content-Type", "application/json");
                create.timeout = RequestTimeoutSeconds;
                yield return create.SendWebRequest();

#if UNITY_2020_2_OR_NEWER
                bool createFailed = create.result != UnityWebRequest.Result.Success;
#else
                bool createFailed = create.isNetworkError || create.isHttpError;
#endif
                long code = create.responseCode;
                // 201 created, or 422 if race-created
                if (!createFailed && (code == 201 || code == 200 || code == 422))
                {
                    onDone(null);
                    yield break;
                }

                onDone(SummarizeHttpError(code, create.downloadHandler != null ? create.downloadHandler.text : null));
            }
        }

        static IEnumerator GetBranchSha(string token, string branch, Action<string, string> onDone)
        {
            string url = ApiRoot + "/git/ref/heads/" + branch;
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                ApplyAuth(req, token);
                req.timeout = RequestTimeoutSeconds;
                yield return req.SendWebRequest();

#if UNITY_2020_2_OR_NEWER
                bool failed = req.result != UnityWebRequest.Result.Success;
#else
                bool failed = req.isNetworkError || req.isHttpError;
#endif
                if (failed || req.responseCode != 200)
                {
                    onDone(null, SummarizeHttpError(req.responseCode, req.downloadHandler != null ? req.downloadHandler.text : null));
                    yield break;
                }

                string json = req.downloadHandler.text;
                string sha = ExtractJsonString(json, "sha");
                if (string.IsNullOrEmpty(sha))
                    onDone(null, "android ref response missing sha.");
                else
                    onDone(sha, null);
            }
        }

        static void ApplyAuth(UnityWebRequest req, string token)
        {
            req.SetRequestHeader("Authorization", "Bearer " + token);
            req.SetRequestHeader("Accept", "application/vnd.github+json");
            req.SetRequestHeader("User-Agent", "DaggerfallPlaytestLab");
            req.SetRequestHeader("X-GitHub-Api-Version", "2022-11-28");
        }

        static string ExtractJsonString(string json, string key)
        {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(key))
                return null;
            string needle = "\"" + key + "\"";
            int idx = json.IndexOf(needle, StringComparison.Ordinal);
            if (idx < 0)
                return null;
            int colon = json.IndexOf(':', idx + needle.Length);
            if (colon < 0)
                return null;
            int q1 = json.IndexOf('"', colon + 1);
            if (q1 < 0)
                return null;
            int q2 = json.IndexOf('"', q1 + 1);
            if (q2 < 0)
                return null;
            return json.Substring(q1 + 1, q2 - q1 - 1);
        }

        static string SummarizeHttpError(long code, string body)
        {
            if (code == 401 || code == 403)
                return string.Format("HTTP {0}: token missing/invalid or lacking repo contents:write.", code);
            if (code == 404)
                return "HTTP 404: repo or path not found (check token scopes).";
            string msg = ExtractJsonString(body ?? string.Empty, "message");
            if (!string.IsNullOrEmpty(msg))
                return string.Format("HTTP {0}: {1}", code, msg);
            return string.Format("HTTP {0}: upload failed.", code);
        }

        static string EscJson(string s)
        {
            if (string.IsNullOrEmpty(s))
                return string.Empty;
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        static void Report(Action<string> onStatus, string msg)
        {
            if (onStatus != null)
                onStatus(msg);
            // Pin upload progress/result in the fixed bottom-left toast stack (no HUD drift).
            if (!string.IsNullOrEmpty(msg)
                && (msg.IndexOf("[OK]", System.StringComparison.Ordinal) >= 0
                    || msg.StartsWith("Uploaded", System.StringComparison.Ordinal)
                    || msg.StartsWith("Auto-uploaded", System.StringComparison.Ordinal)
                    || msg.StartsWith("Upload failed", System.StringComparison.Ordinal)
                    || msg.StartsWith("Uploading", System.StringComparison.Ordinal)))
            {
                PlaytestStatusToast.Show(msg);
            }
        }
    }
}
