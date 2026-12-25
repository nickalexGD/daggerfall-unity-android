// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.Collections;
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
                return "GitHub Token: Saved ✓";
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
                status = "Clipboard empty — copy a GitHub PAT first.";
                return false;
            }

            // Basic sanity: tokens are reasonably long; never echo the value.
            if (clip.Length < 20)
            {
                status = "Clipboard does not look like a GitHub token.";
                return false;
            }

            PlayerPrefs.SetString(TokenPrefsKey, clip);
            PlayerPrefs.Save();
            status = "GitHub Token: Saved ✓";
            return true;
        }

        public static void ClearToken()
        {
            PlayerPrefs.DeleteKey(TokenPrefsKey);
            PlayerPrefs.Save();
        }

        public static void UploadLatest(MonoBehaviour host, Action<string> onStatus)
        {
            if (host == null)
            {
                if (onStatus != null)
                    onStatus("Internal error: no host for upload coroutine.");
                return;
            }
            host.StartCoroutine(UploadLatestRoutine(onStatus));
        }

        static IEnumerator UploadLatestRoutine(Action<string> onStatus)
        {
            string token = GetToken();
            if (string.IsNullOrEmpty(token))
            {
                Report(onStatus, "Token missing — Paste GitHub Token first.");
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
            string content;
            try { content = File.ReadAllText(path, Encoding.UTF8); }
            catch (Exception ex)
            {
                Report(onStatus, "Read failed: " + ex.Message);
                yield break;
            }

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
                req.SetRequestHeader("Authorization", "Bearer " + token);
                req.SetRequestHeader("Accept", "application/vnd.github+json");
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("User-Agent", "DaggerfallPlaytestLab");
                req.SetRequestHeader("X-GitHub-Api-Version", "2022-11-28");

                yield return req.SendWebRequest();

#if UNITY_2020_2_OR_NEWER
                bool failed = req.result != UnityWebRequest.Result.Success;
#else
                bool failed = req.isNetworkError || req.isHttpError;
#endif
                long code = req.responseCode;
                string resp = req.downloadHandler != null ? req.downloadHandler.text : string.Empty;

                // 422 usually means file exists — fetch sha and retry with update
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
                            yield return retry.SendWebRequest();
#if UNITY_2020_2_OR_NEWER
                            bool retryFailed = retry.result != UnityWebRequest.Result.Success;
#else
                            bool retryFailed = retry.isNetworkError || retry.isHttpError;
#endif
                            long code2 = retry.responseCode;
                            if (!retryFailed && (code2 == 200 || code2 == 201))
                            {
                                Report(onStatus, string.Format("Uploaded to playtest-logs/{0} ✓", fileName));
                                yield break;
                            }
                            Report(onStatus, SummarizeHttpError(code2, retry.downloadHandler != null ? retry.downloadHandler.text : null));
                            yield break;
                        }
                    }
                }

                if (failed || (code != 201 && code != 200))
                {
                    string detail = SummarizeHttpError(code, resp);
                    Report(onStatus, detail);
                    yield break;
                }

                Report(onStatus, string.Format("Uploaded to playtest-logs/{0} ✓", fileName));
            }
        }

        static IEnumerator GetExistingFileSha(string token, string apiPath, Action<string> onDone)
        {
            string url = ApiRoot + "/contents/" + apiPath + "?ref=" + LogsBranch;
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                ApplyAuth(req, token);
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
        }
    }
}
