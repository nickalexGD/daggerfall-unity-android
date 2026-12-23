// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.Collections;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Checks GitHub Releases for a newer APK and installs it on Android.
    /// </summary>
    public class GitHubReleaseUpdater : MonoBehaviour
    {
        const string ReleasesUrl = "https://api.github.com/repos/nickalexGD/daggerfall-unity-android/releases/latest";
        const string UserAgent = "DaggerfallUnity-Android-Updater";

        public static GitHubReleaseUpdater Instance { get; private set; }

        public bool UpdateAvailable { get; private set; }
        public string LatestVersionLabel { get; private set; }
        public string LatestApkUrl { get; private set; }
        public float DownloadProgress { get; private set; }
        public bool IsBusy { get; private set; }

        public event Action<bool, string> OnUpdateAvailabilityChanged;
        public event Action<string> OnStatusMessage;

        bool silentChecked;
        bool showProgressGui;
        string progressLabel = string.Empty;

        public static void EnsureExists()
        {
            if (Instance != null)
                return;
            GameObject go = new GameObject("GitHubReleaseUpdater");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GitHubReleaseUpdater>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            EnsureExists();
        }

        public void SilentCheckOnLaunch()
        {
            if (silentChecked)
                return;
            silentChecked = true;
            StartCoroutine(CheckCoroutine(false));
        }

        public void CheckForUpdates(bool interactive)
        {
            if (IsBusy)
            {
                RaiseStatus(interactive ? "Update check already in progress…" : null);
                return;
            }
            StartCoroutine(CheckCoroutine(interactive));
        }

        IEnumerator CheckCoroutine(bool interactive)
        {
            IsBusy = true;
            if (interactive)
                RaiseStatus("Checking for updates…");

            using (UnityWebRequest req = UnityWebRequest.Get(ReleasesUrl))
            {
                req.timeout = 20;
                req.SetRequestHeader("User-Agent", UserAgent);
                req.SetRequestHeader("Accept", "application/vnd.github+json");
                yield return req.SendWebRequest();

#if UNITY_2020_2_OR_NEWER
                bool ok = req.result == UnityWebRequest.Result.Success;
#else
                bool ok = !req.isNetworkError && !req.isHttpError;
#endif
                if (!ok)
                {
                    IsBusy = false;
                    if (interactive)
                        RaiseStatus("Could not reach GitHub Releases. Try again later.");
                    yield break;
                }

                string json = req.downloadHandler.text;
                string tag = ExtractJsonString(json, "tag_name");
                string apkUrl = ExtractFirstApkUrl(json);

                if (string.IsNullOrEmpty(tag))
                {
                    IsBusy = false;
                    if (interactive)
                        RaiseStatus("No release tag found.");
                    yield break;
                }

                // Normalize tags like "v1.0.10" / "V1.0.10" → "1.0.10" for numeric compare
                string remoteVersion = NormalizeVersionLabel(tag);
                string localVersion = GetLocalVersion();
                LatestVersionLabel = "v" + remoteVersion;
                LatestApkUrl = apkUrl;

                bool newer = IsRemoteNewer(localVersion, remoteVersion);
                UpdateAvailable = newer && !string.IsNullOrEmpty(apkUrl);
                OnUpdateAvailabilityChanged?.Invoke(UpdateAvailable, LatestVersionLabel);

                IsBusy = false;

                if (!interactive)
                    yield break;

                if (!newer)
                {
                    RaiseStatus(string.Format("You're up to date (v{0}).", localVersion));
                    yield break;
                }

                if (string.IsNullOrEmpty(apkUrl))
                {
                    RaiseStatus("Update found but no APK asset is attached to the release.");
                    yield break;
                }

                // Prompt download
                showProgressGui = true;
                progressLabel = string.Format("Update {0} available. Downloading…", LatestVersionLabel);
                yield return DownloadAndInstall(apkUrl, remoteVersion);
            }
        }

        IEnumerator DownloadAndInstall(string url, string version)
        {
            IsBusy = true;
            DownloadProgress = 0f;
            string dest = Path.Combine(Application.temporaryCachePath, "dfu-update-" + version + ".apk");

            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = 0;
                req.SetRequestHeader("User-Agent", UserAgent);
                var op = req.SendWebRequest();
                while (!op.isDone)
                {
                    DownloadProgress = req.downloadProgress;
                    progressLabel = string.Format("Downloading {0}… {1}%", LatestVersionLabel, Mathf.RoundToInt(DownloadProgress * 100f));
                    yield return null;
                }

#if UNITY_2020_2_OR_NEWER
                bool ok = req.result == UnityWebRequest.Result.Success;
#else
                bool ok = !req.isNetworkError && !req.isHttpError;
#endif
                if (!ok)
                {
                    IsBusy = false;
                    showProgressGui = false;
                    RaiseStatus("Download failed. Check your connection and try again.");
                    yield break;
                }

                try
                {
                    File.WriteAllBytes(dest, req.downloadHandler.data);
                }
                catch (Exception ex)
                {
                    IsBusy = false;
                    showProgressGui = false;
                    RaiseStatus("Could not save APK: " + ex.Message);
                    yield break;
                }
            }

            progressLabel = "Installing…";
            bool launched = AndroidApkInstaller.InstallApk(dest, out string error);
            IsBusy = false;
            showProgressGui = false;

            if (!launched)
                RaiseStatus(string.IsNullOrEmpty(error) ? "Could not launch installer." : error);
            else
                RaiseStatus("Opening Android installer…");
        }

        void OnGUI()
        {
            if (!showProgressGui)
                return;

            float w = Mathf.Min(Screen.width * 0.7f, 480f);
            float h = 70f;
            Rect box = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.12f, w, h);
            GUI.Box(box, GUIContent.none);
            GUI.Label(new Rect(box.x + 12f, box.y + 10f, w - 24f, 24f), progressLabel);
            Rect barBg = new Rect(box.x + 12f, box.y + 40f, w - 24f, 16f);
            GUI.Box(barBg, GUIContent.none);
            GUI.Box(new Rect(barBg.x, barBg.y, barBg.width * Mathf.Clamp01(DownloadProgress), barBg.height), GUIContent.none);
        }

        void RaiseStatus(string msg)
        {
            if (string.IsNullOrEmpty(msg))
                return;
            OnStatusMessage?.Invoke(msg);
            DaggerfallUI.AddHUDText(msg);
            Debug.Log("[GitHubReleaseUpdater] " + msg);
        }

        public static string GetLocalVersion()
        {
            // Prefer Application.version (bundleVersion); fall back to VersionInfo
            string v = Application.version;
            if (string.IsNullOrEmpty(v))
                v = VersionInfo.DaggerfallUnityForAndroidVersion;
            return NormalizeVersionLabel(v);
        }

        /// <summary>
        /// Strip a single leading 'v'/'V' and surrounding whitespace so tags like
        /// "v1.0.10" compare numerically against Application.version "1.0.9".
        /// </summary>
        public static string NormalizeVersionLabel(string label)
        {
            if (string.IsNullOrEmpty(label))
                return "0";
            string v = label.Trim();
            if (v.Length > 1 && (v[0] == 'v' || v[0] == 'V') && char.IsDigit(v[1]))
                v = v.Substring(1);
            return v.Trim();
        }

        /// <summary>
        /// Numeric dotted compare (1.0.10 &gt; 1.0.9). Ignores prerelease suffixes.
        /// </summary>
        public static bool IsRemoteNewer(string local, string remote)
        {
            int[] a = ParseVersion(NormalizeVersionLabel(local));
            int[] b = ParseVersion(NormalizeVersionLabel(remote));
            int len = Mathf.Max(a.Length, b.Length);
            for (int i = 0; i < len; i++)
            {
                int av = i < a.Length ? a[i] : 0;
                int bv = i < b.Length ? b[i] : 0;
                if (bv > av) return true;
                if (bv < av) return false;
            }
            return false;
        }

        static int[] ParseVersion(string v)
        {
            if (string.IsNullOrEmpty(v))
                return new[] { 0 };
            // Keep only numeric dotted segments (ignore -rc / +meta etc.)
            Match m = Regex.Match(v, @"(\d+)(?:\.(\d+))?(?:\.(\d+))?(?:\.(\d+))?");
            if (!m.Success)
                return new[] { 0 };
            var list = new System.Collections.Generic.List<int>();
            for (int i = 1; i < m.Groups.Count; i++)
            {
                if (m.Groups[i].Success)
                    list.Add(int.Parse(m.Groups[i].Value));
            }
            if (list.Count == 0)
                return new[] { 0 };
            return list.ToArray();
        }

        static string ExtractJsonString(string json, string key)
        {
            // Lightweight extract: "key": "value"
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"([^\"]+)\"");
            return m.Success ? UnescapeJsonString(m.Groups[1].Value) : null;
        }

        static string ExtractFirstApkUrl(string json)
        {
            // Prefer browser_download_url entries that end in .apk (case-insensitive).
            MatchCollection matches = Regex.Matches(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+)\"");
            foreach (Match m in matches)
            {
                string url = UnescapeJsonString(m.Groups[1].Value);
                if (url.EndsWith(".apk", StringComparison.OrdinalIgnoreCase))
                    return url;
                // Some mirrors append query strings
                int q = url.IndexOf('?');
                string path = q >= 0 ? url.Substring(0, q) : url;
                if (path.EndsWith(".apk", StringComparison.OrdinalIgnoreCase))
                    return url;
            }

            // Fallback: asset "name": "...apk" near a browser_download_url in the same object
            Match nameMatch = Regex.Match(json,
                "\"name\"\\s*:\\s*\"([^\"]+\\.apk)\"[\\s\\S]{0,400}?\"browser_download_url\"\\s*:\\s*\"([^\"]+)\"",
                RegexOptions.IgnoreCase);
            if (nameMatch.Success)
                return UnescapeJsonString(nameMatch.Groups[2].Value);

            return null;
        }

        static string UnescapeJsonString(string s)
        {
            if (string.IsNullOrEmpty(s))
                return s;
            return s
                .Replace("\\/", "/")
                .Replace("\\u0026", "&")
                .Replace("\\\"", "\"");
        }
    }
}
