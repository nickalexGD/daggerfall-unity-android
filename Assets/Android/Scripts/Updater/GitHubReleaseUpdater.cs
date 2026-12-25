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
    /// Renders a high-DPI OnGUI overlay so status is visible on Title Screen and Settings.
    /// </summary>
    public class GitHubReleaseUpdater : MonoBehaviour
    {
        const string ReleasesUrl = "https://api.github.com/repos/nickalexGD/daggerfall-unity-android/releases/latest";
        const string UserAgent = "DaggerfallUnity-Android-Updater";
        const float UpToDateAutoDismissSeconds = 4f;

        enum OverlayState
        {
            Hidden,
            Checking,
            UpToDate,
            Downloading,
            Installing,
            ActionRequired
        }

        public static GitHubReleaseUpdater Instance { get; private set; }

        public bool UpdateAvailable { get; private set; }
        public string LatestVersionLabel { get; private set; }
        public string LatestApkUrl { get; private set; }
        public float DownloadProgress { get; private set; }
        public bool IsBusy { get; private set; }

        /// <summary>
        /// True while the OnGUI update card is visible. Menu navigators must swallow B/Back
        /// so dismissing "You're up to date!" does not also CloseWindow() the title screen
        /// (which leaves a blank/white UI stack).
        /// </summary>
        public bool IsOverlayVisible
        {
            get { return overlayState != OverlayState.Hidden; }
        }

        public event Action<bool, string> OnUpdateAvailabilityChanged;
        public event Action<string> OnStatusMessage;

        bool silentChecked;
        OverlayState overlayState = OverlayState.Hidden;
        string statusLabel = string.Empty;
        string cachedApkPath;
        ulong downloadedBytes;
        ulong totalBytes;
        float upToDateDismissAt = -1f;
        bool cancelRequested;

        Texture2D pixelTex;
        GUIStyle labelStyle;
        GUIStyle buttonStyle;
        float cachedGuiScale = -1f;
        int cachedScreenW = -1;
        int cachedScreenH = -1;

        static readonly Color CardBg = new Color(0.08f, 0.09f, 0.12f, 0.94f);
        static readonly Color TrackBg = new Color(0.18f, 0.19f, 0.22f, 1f);
        static readonly Color FillGold = new Color(0.92f, 0.74f, 0.22f, 1f);
        static readonly Color TextColor = new Color(0.95f, 0.95f, 0.97f, 1f);
        static readonly Color ButtonBg = new Color(0.16f, 0.18f, 0.24f, 1f);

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

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            DestroyPixelTex();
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
                if (interactive)
                    ShowOverlay(OverlayState.Checking, "Update check already in progress…");
                return;
            }
            StartCoroutine(CheckCoroutine(interactive));
        }

        /// <summary>
        /// Retries installing a previously downloaded APK without re-downloading.
        /// </summary>
        public void InstallCachedApk()
        {
            if (string.IsNullOrEmpty(cachedApkPath) || !File.Exists(cachedApkPath))
            {
                ShowOverlay(OverlayState.ActionRequired, "No downloaded APK found. Tap Check for Updates to download again.");
                return;
            }

            ShowOverlay(OverlayState.Installing, "Download complete — opening Android installer…");
            bool launched = AndroidApkInstaller.InstallApk(cachedApkPath, out string error);
            if (!launched)
            {
                ShowOverlay(OverlayState.ActionRequired,
                    string.IsNullOrEmpty(error) ? "Could not launch installer." : error);
            }
            else
            {
                ShowOverlay(OverlayState.Installing, "Download complete — opening Android installer…");
            }
        }

        IEnumerator CheckCoroutine(bool interactive)
        {
            IsBusy = true;
            if (interactive)
            {
                string local = GetLocalVersion();
                ShowOverlay(OverlayState.Checking, string.Format("Checking for updates… (Current: v{0})", local));
            }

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
                        ShowOverlay(OverlayState.ActionRequired, "Could not reach GitHub Releases. Try again later.");
                    yield break;
                }

                string json = req.downloadHandler.text;
                string tag = ExtractJsonString(json, "tag_name");
                string apkUrl = ExtractFirstApkUrl(json);

                if (string.IsNullOrEmpty(tag))
                {
                    IsBusy = false;
                    if (interactive)
                        ShowOverlay(OverlayState.ActionRequired, "No release tag found.");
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
                    ShowOverlay(OverlayState.UpToDate, string.Format("You're up to date! (v{0})", localVersion));
                    yield break;
                }

                if (string.IsNullOrEmpty(apkUrl))
                {
                    ShowOverlay(OverlayState.ActionRequired, "Update found but no APK asset is attached to the release.");
                    yield break;
                }

                // If we already have this version cached, offer install instead of re-downloading
                string existing = Path.Combine(Application.temporaryCachePath, "dfu-update-" + remoteVersion + ".apk");
                if (File.Exists(existing))
                {
                    cachedApkPath = existing;
                    ShowOverlay(OverlayState.ActionRequired,
                        string.Format("Update {0} is ready. Tap Install Downloaded APK.", LatestVersionLabel));
                    yield break;
                }

                yield return DownloadAndInstall(apkUrl, remoteVersion);
            }
        }

        IEnumerator DownloadAndInstall(string url, string version)
        {
            IsBusy = true;
            cancelRequested = false;
            DownloadProgress = 0f;
            downloadedBytes = 0;
            totalBytes = 0;
            string dest = Path.Combine(Application.temporaryCachePath, "dfu-update-" + version + ".apk");
            ShowOverlay(OverlayState.Downloading, string.Format("Downloading {0}… 0%", LatestVersionLabel));

            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = 0;
                req.SetRequestHeader("User-Agent", UserAgent);
                var op = req.SendWebRequest();
                while (!op.isDone)
                {
                    if (cancelRequested)
                    {
                        req.Abort();
                        break;
                    }

                    DownloadProgress = req.downloadProgress;
                    downloadedBytes = req.downloadedBytes;
                    if (totalBytes == 0)
                        totalBytes = TryParseContentLength(req);

                    UpdateDownloadLabel(LatestVersionLabel);
                    yield return null;
                }

                if (cancelRequested)
                {
                    IsBusy = false;
                    ShowOverlay(OverlayState.ActionRequired, "Download cancelled.");
                    yield break;
                }

#if UNITY_2020_2_OR_NEWER
                bool ok = req.result == UnityWebRequest.Result.Success;
#else
                bool ok = !req.isNetworkError && !req.isHttpError;
#endif
                if (!ok)
                {
                    IsBusy = false;
                    ShowOverlay(OverlayState.ActionRequired, "Download failed. Check your connection and try again.");
                    yield break;
                }

                try
                {
                    File.WriteAllBytes(dest, req.downloadHandler.data);
                    cachedApkPath = dest;
                }
                catch (Exception ex)
                {
                    IsBusy = false;
                    ShowOverlay(OverlayState.ActionRequired, "Could not save APK: " + ex.Message);
                    yield break;
                }
            }

            ShowOverlay(OverlayState.Installing, "Download complete — opening Android installer…");
            bool launched = AndroidApkInstaller.InstallApk(dest, out string error);
            IsBusy = false;

            if (!launched)
            {
                ShowOverlay(OverlayState.ActionRequired,
                    string.IsNullOrEmpty(error) ? "Could not launch installer." : error);
            }
            else
            {
                ShowOverlay(OverlayState.Installing, "Download complete — opening Android installer…");
                // Keep visible briefly so the user sees confirmation, then leave as soft dismissible
                upToDateDismissAt = Time.realtimeSinceStartup + UpToDateAutoDismissSeconds;
            }
        }

        void UpdateDownloadLabel(string versionLabel)
        {
            int pct = Mathf.RoundToInt(Mathf.Clamp01(DownloadProgress) * 100f);
            if (totalBytes > 0)
            {
                statusLabel = string.Format("Downloading {0}… {1}% ({2} / {3} MB)",
                    versionLabel, pct, FormatMb(downloadedBytes), FormatMb(totalBytes));
            }
            else if (downloadedBytes > 0)
            {
                statusLabel = string.Format("Downloading {0}… {1}% ({2} MB)",
                    versionLabel, pct, FormatMb(downloadedBytes));
            }
            else
            {
                statusLabel = string.Format("Downloading {0}… {1}%", versionLabel, pct);
            }
        }

        static string FormatMb(ulong bytes)
        {
            return (bytes / (1024.0 * 1024.0)).ToString("0.0");
        }

        static ulong TryParseContentLength(UnityWebRequest req)
        {
            try
            {
                string header = req.GetResponseHeader("Content-Length");
                if (!string.IsNullOrEmpty(header) && ulong.TryParse(header, out ulong len) && len > 0)
                    return len;
            }
            catch (Exception) { /* ignore */ }
            return 0;
        }

        void ShowOverlay(OverlayState state, string message)
        {
            overlayState = state;
            statusLabel = message ?? string.Empty;
            RaiseStatus(statusLabel);

            if (state == OverlayState.UpToDate)
                upToDateDismissAt = Time.realtimeSinceStartup + UpToDateAutoDismissSeconds;
            else if (state != OverlayState.Installing)
                upToDateDismissAt = -1f;
        }

        void DismissOverlay()
        {
            overlayState = OverlayState.Hidden;
            statusLabel = string.Empty;
            upToDateDismissAt = -1f;
        }

        void Update()
        {
            if (overlayState == OverlayState.Hidden)
                return;

            // Auto-dismiss up-to-date / brief install confirmation
            if (upToDateDismissAt > 0f && Time.realtimeSinceStartup >= upToDateDismissAt)
            {
                if (overlayState == OverlayState.UpToDate || overlayState == OverlayState.Installing)
                {
                    DismissOverlay();
                    return;
                }
            }

            // Tap / A / B dismisses up-to-date or install confirmation
            if (overlayState == OverlayState.UpToDate || overlayState == OverlayState.Installing)
            {
                if (WasDismissInput())
                    DismissOverlay();
            }
            // Checking: B / Esc / Back cancels the card without popping the title screen
            else if (overlayState == OverlayState.Checking)
            {
                if (WasCancelInput() || Input.GetKeyDown(KeyCode.Backspace))
                    DismissOverlay();
            }
        }

        void OnGUI()
        {
            if (overlayState == OverlayState.Hidden)
                return;

            GUI.depth = -1000;
            EnsureGuiStyles();
            EnsurePixelTex();

            float scale = GetGuiScale();
            float pad = 16f * scale;
            float cardW = Mathf.Min(Screen.width - pad * 2f, 720f * scale);
            float lineH = 28f * scale;
            float barH = 18f * scale;
            float btnH = 44f * scale;
            float btnGap = 10f * scale;

            bool showBar = overlayState == OverlayState.Downloading;
            bool showCancel = overlayState == OverlayState.Downloading;
            bool showActions = overlayState == OverlayState.ActionRequired;
            bool showCloseOnly = overlayState == OverlayState.UpToDate
                || overlayState == OverlayState.Checking
                || overlayState == OverlayState.Installing;

            float contentH = pad + lineH * 2.2f + pad;
            if (showBar)
                contentH += barH + pad * 0.5f;
            if (showCancel)
                contentH += btnH + btnGap;
            if (showActions)
                contentH += (btnH + btnGap) * 3f;
            if (showCloseOnly && overlayState != OverlayState.Checking)
                contentH += btnH + btnGap;

            float cardH = contentH;
            Rect card = new Rect((Screen.width - cardW) * 0.5f, Screen.height * 0.10f, cardW, cardH);

            // Card background
            Color prev = GUI.color;
            GUI.color = CardBg;
            GUI.DrawTexture(card, pixelTex);
            GUI.color = prev;

            // Subtle border
            DrawRectOutline(card, new Color(1f, 1f, 1f, 0.12f), Mathf.Max(1f, scale));

            Rect textRect = new Rect(card.x + pad, card.y + pad, card.width - pad * 2f, lineH * 2.2f);
            GUI.Label(textRect, statusLabel, labelStyle);

            float y = textRect.yMax + pad * 0.4f;

            if (showBar)
            {
                Rect track = new Rect(card.x + pad, y, card.width - pad * 2f, barH);
                GUI.color = TrackBg;
                GUI.DrawTexture(track, pixelTex);
                float fillW = track.width * Mathf.Clamp01(DownloadProgress);
                if (fillW > 0.5f)
                {
                    Rect fill = new Rect(track.x, track.y, fillW, track.height);
                    GUI.color = FillGold;
                    GUI.DrawTexture(fill, pixelTex);
                }
                GUI.color = prev;
                y = track.yMax + pad * 0.6f;
            }

            Event e = Event.current;

            if (showCancel)
            {
                Rect cancelRect = new Rect(card.x + pad, y, card.width - pad * 2f, btnH);
                if (DrawButton(cancelRect, "Cancel", e) || WasCancelInput())
                    cancelRequested = true;
                y = cancelRect.yMax + btnGap;
            }

            if (showActions)
            {
                bool hasApk = !string.IsNullOrEmpty(cachedApkPath) && File.Exists(cachedApkPath);
                bool handledGamepad = false;

                if (hasApk)
                {
                    Rect installRect = new Rect(card.x + pad, y, card.width - pad * 2f, btnH);
                    if (DrawButton(installRect, "Install Downloaded APK", e) || WasConfirmInput())
                    {
                        InstallCachedApk();
                        handledGamepad = true;
                    }
                    y = installRect.yMax + btnGap;
                }

                Rect browserRect = new Rect(card.x + pad, y, card.width - pad * 2f, btnH);
                if (!handledGamepad && (DrawButton(browserRect, "Open in Browser", e) || WasSecondaryInput()))
                {
                    if (!string.IsNullOrEmpty(LatestApkUrl))
                        Application.OpenURL(LatestApkUrl);
                    else
                        Application.OpenURL("https://github.com/nickalexGD/daggerfall-unity-android/releases/latest");
                    handledGamepad = true;
                }
                y = browserRect.yMax + btnGap;

                Rect closeRect = new Rect(card.x + pad, y, card.width - pad * 2f, btnH);
                // B / Escape closes; do not also treat A as Close when Install is available
                if (!handledGamepad && (DrawButton(closeRect, "Close", e)
                    || Input.GetKeyDown(KeyCode.JoystickButton1)
                    || Input.GetKeyDown(KeyCode.Escape)
                    || (!hasApk && WasConfirmInput())))
                {
                    DismissOverlay();
                }
            }
            else if (showCloseOnly && overlayState != OverlayState.Checking)
            {
                Rect closeRect = new Rect(card.x + pad, y, card.width - pad * 2f, btnH);
                if (DrawButton(closeRect, "Close", e))
                    DismissOverlay();
            }
        }

        bool DrawButton(Rect rect, string text, Event e)
        {
            Color prev = GUI.color;
            GUI.color = ButtonBg;
            GUI.DrawTexture(rect, pixelTex);
            GUI.color = prev;
            DrawRectOutline(rect, new Color(1f, 1f, 1f, 0.18f), Mathf.Max(1f, GetGuiScale() * 0.5f));
            GUI.Label(rect, text, buttonStyle);

            if (e.type == EventType.MouseUp && rect.Contains(e.mousePosition))
            {
                e.Use();
                return true;
            }
            return false;
        }

        void DrawRectOutline(Rect r, Color color, float thickness)
        {
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, thickness), pixelTex);
            GUI.DrawTexture(new Rect(r.x, r.yMax - thickness, r.width, thickness), pixelTex);
            GUI.DrawTexture(new Rect(r.x, r.y, thickness, r.height), pixelTex);
            GUI.DrawTexture(new Rect(r.xMax - thickness, r.y, thickness, r.height), pixelTex);
            GUI.color = prev;
        }

        float GetGuiScale()
        {
            if (cachedScreenW == Screen.width && cachedScreenH == Screen.height && cachedGuiScale > 0f)
                return cachedGuiScale;

            cachedScreenW = Screen.width;
            cachedScreenH = Screen.height;

            float dpi = Screen.dpi > 1f ? Screen.dpi : 160f;
            float dpiScale = dpi / 160f;
            float resScale = Mathf.Max(Screen.width, Screen.height) / 1280f;
            cachedGuiScale = Mathf.Clamp(Mathf.Max(dpiScale, resScale), 1.25f, 4.5f);
            cachedGuiScale = Mathf.Max(cachedGuiScale, Screen.height / 720f);
            return cachedGuiScale;
        }

        void EnsureGuiStyles()
        {
            float scale = GetGuiScale();
            int fontSize = Mathf.RoundToInt(18f * scale);
            int btnFontSize = Mathf.RoundToInt(17f * scale);

            if (labelStyle == null)
                labelStyle = new GUIStyle(GUI.skin.label);
            labelStyle.fontSize = fontSize;
            labelStyle.normal.textColor = TextColor;
            labelStyle.wordWrap = true;
            labelStyle.alignment = TextAnchor.UpperLeft;
            labelStyle.richText = false;

            if (buttonStyle == null)
                buttonStyle = new GUIStyle(GUI.skin.label);
            buttonStyle.fontSize = btnFontSize;
            buttonStyle.normal.textColor = TextColor;
            buttonStyle.alignment = TextAnchor.MiddleCenter;
            buttonStyle.fontStyle = FontStyle.Bold;
        }

        void EnsurePixelTex()
        {
            if (pixelTex != null)
                return;
            pixelTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            pixelTex.SetPixel(0, 0, Color.white);
            pixelTex.Apply(false, true);
            pixelTex.hideFlags = HideFlags.HideAndDontSave;
        }

        void DestroyPixelTex()
        {
            if (pixelTex != null)
            {
                Destroy(pixelTex);
                pixelTex = null;
            }
        }

        static bool WasConfirmInput()
        {
            // A / Enter
            return Input.GetKeyDown(KeyCode.JoystickButton0)
                || Input.GetKeyDown(KeyCode.Return)
                || Input.GetKeyDown(KeyCode.KeypadEnter)
                || Input.GetKeyDown(KeyCode.Space);
        }

        static bool WasDismissInput()
        {
            // A or B / Esc / tap handled in DrawButton; also B / Escape / Backspace
            return Input.GetKeyDown(KeyCode.JoystickButton0)
                || Input.GetKeyDown(KeyCode.JoystickButton1)
                || Input.GetKeyDown(KeyCode.Escape)
                || Input.GetKeyDown(KeyCode.Backspace)
                || Input.GetMouseButtonDown(0);
        }

        static bool WasCancelInput()
        {
            // B
            return Input.GetKeyDown(KeyCode.JoystickButton1) || Input.GetKeyDown(KeyCode.Escape);
        }

        static bool WasSecondaryInput()
        {
            // X
            return Input.GetKeyDown(KeyCode.JoystickButton2);
        }

        void RaiseStatus(string msg)
        {
            if (string.IsNullOrEmpty(msg))
                return;
            OnStatusMessage?.Invoke(msg);
            // HUD text is invisible on Title Screen / Pause menus — overlay is the primary feedback.
            // Still emit HUD text for in-game contexts where HUD is visible.
            try
            {
                if (DaggerfallUI.Instance != null)
                    DaggerfallUI.AddHUDText(msg);
            }
            catch (Exception) { /* UI may not be ready */ }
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
