// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Compact newline-delimited JSON telemetry. Records quietly on real saves and, with the input
    /// overlay, in Playtest Lab sessions.
    /// Idle when <see cref="IsRecording"/> is false — no file I/O, no heavy polling.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public partial class PlaytestTelemetryLogger : MonoBehaviour
    {
        public static PlaytestTelemetryLogger Instance { get; private set; }

        public static bool IsRecording { get; private set; }
        public static bool ShowOnScreenOverlay { get; set; }
        public static int EventCount { get; private set; }
        public static string CurrentLogFileName { get; private set; }
        public static string CurrentLogPath { get; private set; }
        public static float SessionElapsedSeconds
        {
            get { return IsRecording ? Time.realtimeSinceStartup - sessionStartRealtime : 0f; }
        }

        public static string LiveModeLabel
        {
            get
            {
                return AndroidXboxGamepadAdapter.IsGamepadMode ? "CONTROLLER" : "TOUCH";
            }
        }

        public static string LiveWindowShortName
        {
            get { return ShortWindowName(GetTopWindowName()); }
        }

        public static string LivePressedButtons
        {
            get { return Instance != null ? Instance.BuildPressedButtonsLine() : string.Empty; }
        }

        public static string LivePressTrail
        {
            get { return Instance != null ? Instance.BuildPressTrail() : string.Empty; }
        }

        const int MaxRetainedSessions = 10;
        const int MaxSessionsSafetyCap = 25;
        /// <summary>A longer session continues in a new file, which also keeps each upload small.</summary>
        const long MaxLogFileBytes = 1536 * 1024;
        const int WriteBufferChars = 16 * 1024;
        const float FlushIntervalSeconds = 1f;
        const float StickThrottleSeconds = 0.2f; // ~5/sec
        const float SnapshotIntervalSeconds = 5f;
        const float HitchThresholdMs = 50f;
        const float StickSignificantDelta = 0.18f;
        const int MaxUnityLogDupesTracked = 64;
        const int MaxUnityLogRepeatsBeforeSkip = 3;
        const int CrashLogRepeatInterval = 100;

        static readonly string[] FaceButtonLabels =
        {
            "A", "B", "X", "Y", "LB", "RB", "Select", "Start",
            "L3", "R3", "D-Up", "D-Down", "D-Left", "D-Right"
        };

        static float sessionStartRealtime;
        static readonly object writeLock = new object();
        static bool applicationQuitting;
        static bool persistAcrossReload;
        static string persistedPath;
        static string persistedFileName;
        static float persistedSessionStart;
        static int persistedEventCount;
        static bool deathMarkerPending;

        StreamWriter writer;
        long currentFileBytes;
        int currentFilePart = 1;
        bool writingEvent;
        readonly Dictionary<string, int> crashLogCounts = new Dictionary<string, int>(MaxUnityLogDupesTracked);
        StringBuilder lineBuf = new StringBuilder(512);
        float nextFlushAt;
        float nextStickLogAt;
        float nextSnapshotAt;
        Vector2 lastLoggedLeftStick;
        Vector2 lastLoggedRightStick;
        bool lastLeftActive;
        bool lastRightActive;
        string lastWindowName = string.Empty;
        int lastWindowCount = -1;
        string lastFocusKey = string.Empty;
        bool lastSheathed = true;
        bool lastHasReadySpell;
        string lastSpellName = string.Empty;
        bool lastPendingSwing;
        string lastToastText = string.Empty;
        float[] buttonDownAt = new float[16];
        readonly bool[] sampledButtonDown = new bool[16];
        readonly bool[] prevSampledHeld = new bool[16];
        float ltDownAt;
        float rtDownAt;
        readonly Queue<string> pressTrail = new Queue<string>(4);
        readonly Dictionary<string, int> unityLogCounts = new Dictionary<string, int>(MaxUnityLogDupesTracked);
        readonly List<string> trackedWindowStack = new List<string>(16);
        bool handlingUnityLog;
        bool crashLogHandlerSubscribed;
        static int crashLogGuard;

        // Touch tracking
        bool touchActive;
        Vector2 touchBeganPixel;
        float touchBeganTime;

        FieldInfo windowsField;

        // Lightweight hitch / frame-time window (reset every 5s snapshot). Zero alloc on hot path.
        int windowFrameCount;
        float windowFrameMsSum;
        float windowWorstFrameMs;
        float windowFpsMin;
        int windowHitchCount;
        int windowGcGen0AtStart = -1;

        // Single-frame camera pitch/yaw jump diagnostics (no camera changes).
        const float CameraSnapPitchThreshold = 25f;
        const float CameraSnapYawThreshold = 45f;
        float prevCameraPitch;
        float prevCameraYaw;
        bool hasPrevCameraLook;
        float cameraSnapSuppressUntil;

        void Awake()
        {
            Instance = this;
            windowsField = typeof(UserInterfaceManager).GetField("windows", BindingFlags.Instance | BindingFlags.NonPublic);
            TryResumePersistedSession();
        }

        void Start()
        {
            // Capture Android exit reasons from the prior process, then upload leftovers on launch
            // (never start a network request while Android is suspending sockets on pause/quit).
            PlaytestAndroidExitInfo.CaptureOnLaunch();
            if (PlaytestGitHubUploader.HasToken)
                PlaytestGitHubUploader.UploadPendingPreviousSessions(this, CurrentLogPath);
        }

        void OnDestroy()
        {
            PlaytestGitHubUploader.ClearUploadLatch();
            UnsubscribeCrashLogHandler();
            // Death / scene reload must keep the same .jsonl. Only quit (or explicit stop) ends the file.
            if (applicationQuitting)
            {
                StopRecording(flush: true);
            }
            else if (IsRecording)
            {
                PersistSessionForReload();
                Flush();
                CloseWriter();
            }
            if (Instance == this)
                Instance = null;
        }

        void OnEnable()
        {
            Application.logMessageReceived += OnUnityLog;
            SubscribeCrashLogHandler();
            PopupText.OnTextAdded += OnPopupText;
            ModernQuestToast.OnToastShown += OnQuestToast;
            CombatFeedback.OnCombatResolved += OnCombatResolved;
            PlayerDeath.OnPlayerDeath += OnPlayerDeathMarker;
            SceneManager.sceneLoaded += OnSceneLoadedMarker;
            SubscribeGameplayEvents();
        }

        void OnDisable()
        {
            Application.logMessageReceived -= OnUnityLog;
            UnsubscribeCrashLogHandler();
            PopupText.OnTextAdded -= OnPopupText;
            ModernQuestToast.OnToastShown -= OnQuestToast;
            CombatFeedback.OnCombatResolved -= OnCombatResolved;
            PlayerDeath.OnPlayerDeath -= OnPlayerDeathMarker;
            SceneManager.sceneLoaded -= OnSceneLoadedMarker;
            UnsubscribeGameplayEvents();
        }

        void OnApplicationPause(bool pauseStatus)
        {
            if (!pauseStatus)
                return;
            // Flush only — Android suspends sockets on pause; upload on next Start().
            Flush();
        }

        void OnApplicationQuit()
        {
            applicationQuitting = true;
            persistAcrossReload = false;
            // Android kills the process immediately on quit; flush to disk and let next launch upload.
            Flush();
            StopRecording(flush: true);
        }

        void Update()
        {
            ProcessPendingGameSession();

            if (!IsRecording)
                return;

            if (writer == null)
                TryResumePersistedSession();
            if (currentFileBytes >= MaxLogFileBytes)
                RotateLogFile();

            SampleFrameTiming();
            SnapshotButtonEdges();
            SampleButtons();
            SampleTriggers();
            SampleSticks();
            SampleTouch();
            SampleWindowAndFocus();
            SampleCombatSpellState();
            SamplePeriodicSnapshot();
            SampleCameraSnapLook();
            SampleGameplayState();

            if (Time.unscaledTime >= nextFlushAt)
                Flush();
        }

        /// <summary>
        /// Detect a single-frame pitch/yaw jump during gameplay and log the exact
        /// input sources. Does NOT alter camera movement — diagnostics only.
        /// Skips spawn/door/load SetFacing snaps (large delta with near-zero look input).
        /// </summary>
        void SampleCameraSnapLook()
        {
            if (!gameplayActive)
                return;
            if (GameManager.Instance == null || GameManager.Instance.PlayerMouseLook == null)
                return;
            if (GameManager.IsGamePaused)
                return;

            PlayerMouseLook look = GameManager.Instance.PlayerMouseLook;
            float newPitch = look.Pitch;
            float newYaw = look.Yaw;

            if (!hasPrevCameraLook)
            {
                prevCameraPitch = newPitch;
                prevCameraYaw = newYaw;
                hasPrevCameraLook = true;
                return;
            }

            if (Time.unscaledTime < cameraSnapSuppressUntil)
            {
                prevCameraPitch = newPitch;
                prevCameraYaw = newYaw;
                return;
            }

            float pitchDelta = Mathf.Abs(newPitch - prevCameraPitch);
            float yawDelta = Mathf.Abs(Mathf.DeltaAngle(prevCameraYaw, newYaw));
            float prevPitch = prevCameraPitch;
            float prevYaw = prevCameraYaw;
            prevCameraPitch = newPitch;
            prevCameraYaw = newYaw;

            if (pitchDelta <= CameraSnapPitchThreshold && yawDelta <= CameraSnapYawThreshold)
                return;

            float rawMouseX = 0f, rawMouseY = 0f;
            float capturedMouseX = 0f, capturedMouseY = 0f;
            float gamepadLookX = 0f, gamepadLookY = 0f;
            float touchLookX = 0f, touchLookY = 0f;
            try
            {
                if (InputManager.Instance != null)
                {
                    rawMouseX = InputManager.Instance.MouseLookX;
                    rawMouseY = InputManager.Instance.MouseLookY;
                    capturedMouseX = InputManager.Instance.MouseX;
                    capturedMouseY = InputManager.Instance.MouseY;
                    gamepadLookX = InputManager.Instance.JoyLookX;
                    gamepadLookY = InputManager.Instance.JoyLookY;
                    touchLookX = InputManager.Instance.TouchJoyLookX;
                    touchLookY = InputManager.Instance.TouchJoyLookY;
                }
            }
            catch { /* input mid-teardown */ }

            float mouseMag = Mathf.Abs(rawMouseX) + Mathf.Abs(rawMouseY);
            float padMag = Mathf.Abs(gamepadLookX) + Mathf.Abs(gamepadLookY);
            float touchMag = Mathf.Abs(touchLookX) + Mathf.Abs(touchLookY);
            float inputMag = mouseMag + padMag + touchMag;

            // Spawn / door / load SetFacing: large orientation jump with essentially no look input.
            if (inputMag < 0.02f)
            {
                cameraSnapSuppressUntil = Time.unscaledTime + 0.35f;
                return;
            }

            string activeSource = "mouse";
            if (padMag >= mouseMag && padMag >= touchMag)
                activeSource = "gamepad";
            else if (touchMag >= mouseMag && touchMag >= padMag)
                activeSource = "touch";

            float dt = Time.unscaledDeltaTime;
            WriteEvent("camera_snap", sb =>
            {
                AppendNumber(sb, "prevPitch", prevPitch, 2);
                AppendNumber(sb, "newPitch", newPitch, 2);
                AppendNumber(sb, "prevYaw", prevYaw, 2);
                AppendNumber(sb, "newYaw", newYaw, 2);
                AppendNumber(sb, "dt", dt, 4);
                AppendNumber(sb, "rawMouseX", rawMouseX, 3);
                AppendNumber(sb, "rawMouseY", rawMouseY, 3);
                AppendNumber(sb, "capturedMouseX", capturedMouseX, 3);
                AppendNumber(sb, "capturedMouseY", capturedMouseY, 3);
                AppendNumber(sb, "gamepadLookX", gamepadLookX, 3);
                AppendNumber(sb, "gamepadLookY", gamepadLookY, 3);
                AppendNumber(sb, "touchLookX", touchLookX, 3);
                AppendNumber(sb, "touchLookY", touchLookY, 3);
                AppendField(sb, "activeInputSource", activeSource);
            });
        }

        /// <summary>
        /// Accumulate min/avg FPS, worst frame ms, and hitch count for the current 5s window.
        /// Intentionally allocation-free (no strings, no LINQ, no boxing).
        /// </summary>
        void SampleFrameTiming()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f)
                return;

            float frameMs = dt * 1000f;
            float fps = 1f / dt;

            if (windowFrameCount == 0)
            {
                windowFpsMin = fps;
                windowWorstFrameMs = frameMs;
                windowFrameMsSum = 0f;
                windowHitchCount = 0;
                windowGcGen0AtStart = System.GC.CollectionCount(0);
            }

            windowFrameCount++;
            windowFrameMsSum += frameMs;
            if (frameMs > windowWorstFrameMs)
                windowWorstFrameMs = frameMs;
            if (fps < windowFpsMin)
                windowFpsMin = fps;
            if (frameMs > HitchThresholdMs)
                windowHitchCount++;
        }

        void ResetFrameTimingWindow()
        {
            windowFrameCount = 0;
            windowFrameMsSum = 0f;
            windowWorstFrameMs = 0f;
            windowFpsMin = 0f;
            windowHitchCount = 0;
            windowGcGen0AtStart = System.GC.CollectionCount(0);
        }

        public static void EnsureInstance()
        {
            if (Instance != null)
                return;
            PlaytestLabBootstrap_Ensure();
        }

        static void PlaytestLabBootstrap_Ensure()
        {
            if (UnityEngine.Object.FindObjectOfType<PlaytestTelemetryLogger>() != null)
                return;
            var go = new GameObject("PlaytestLabHost");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<PlaytestTelemetryLogger>();
            go.AddComponent<PlaytestInputOverlay>();
        }

        public static void StartRecording(bool enableOverlay = true)
        {
            EnsureInstance();
            if (Instance == null)
                return;
            if (IsRecording)
            {
                ShowOnScreenOverlay = enableOverlay || ShowOnScreenOverlay;
                if (Instance.writer == null)
                    Instance.TryResumePersistedSession();
                return;
            }
            Instance.BeginSession(enableOverlay);
        }

        public static void StopRecording(bool flush = true)
        {
            if (Instance != null)
                Instance.EndSession(flush);
            else if (!persistAcrossReload)
                IsRecording = false;
        }

        public static void ToggleRecording()
        {
            if (IsRecording)
                StopRecording();
            else
                StartRecording(ShowOnScreenOverlay || ModernQuestStateStore.IsEphemeralPreviewSession);
        }

        public static void DropMarker(string note = "User flagged issue here")
        {
            if (Instance == null || !IsRecording)
                return;
            Instance.WriteEvent("marker", sb =>
            {
                AppendField(sb, "note", note ?? "User flagged issue here");
            });
            Instance.Flush();
        }

        /// <summary>
        /// Concise Playtest Lab telemetry for open-camp spawn results
        /// (target count, spawned count, fallback/skip reason, layout id/theme).
        /// </summary>
        public static void LogCampSpawn(
            int targetCount,
            int spawnedCount,
            string reason = null,
            string layoutId = null,
            string theme = null)
        {
            if (Instance == null || !IsRecording)
                return;
            Instance.WriteEvent("camp_spawn", sb =>
            {
                AppendNumber(sb, "target", targetCount, 0);
                AppendNumber(sb, "spawned", spawnedCount, 0);
                if (!string.IsNullOrEmpty(reason))
                    AppendField(sb, "reason", reason);
                if (!string.IsNullOrEmpty(layoutId))
                    AppendField(sb, "layoutId", layoutId);
                if (!string.IsNullOrEmpty(theme))
                    AppendField(sb, "theme", theme);
            });
        }

        /// <summary>
        /// Lightweight open-camp spawn/fail line for playtest logs — always records zoneId,
        /// mapPixel, campPos, playerPos, enemyCount, and catalogCount so empty Beast Lair
        /// arrivals are diagnosable without device logcat.
        /// </summary>
        public static void LogOpenCampSpawn(
            ModernContractState contract,
            DaggerfallConnect.Utility.DFPosition mapPixel,
            Vector3 campPos,
            Vector3 playerPos,
            int enemyCount,
            int catalogCount,
            bool spawned,
            string reason = null,
            string zoneId = null)
        {
            if (Instance == null || !IsRecording)
                return;

            if (string.IsNullOrEmpty(zoneId) && contract != null)
                zoneId = contract.ContractId ?? string.Empty;

            Instance.WriteEvent("open_camp_spawn", sb =>
            {
                AppendField(sb, "zoneId", zoneId ?? string.Empty);
                AppendNumber(sb, "mapPixelX", mapPixel.X, 0);
                AppendNumber(sb, "mapPixelY", mapPixel.Y, 0);
                AppendNumber(sb, "campPosX", campPos.x, 2);
                AppendNumber(sb, "campPosY", campPos.y, 2);
                AppendNumber(sb, "campPosZ", campPos.z, 2);
                AppendNumber(sb, "playerPosX", playerPos.x, 2);
                AppendNumber(sb, "playerPosY", playerPos.y, 2);
                AppendNumber(sb, "playerPosZ", playerPos.z, 2);
                AppendNumber(sb, "enemyCount", enemyCount, 0);
                AppendNumber(sb, "catalogCount", catalogCount, 0);
                AppendField(sb, "spawned", spawned ? "true" : "false");
                if (!string.IsNullOrEmpty(reason))
                    AppendField(sb, "reason", reason);
                if (contract != null && !string.IsNullOrEmpty(contract.Title))
                    AppendField(sb, "title", contract.Title);
            });
            Instance.Flush();
        }

        /// <summary>Force-flush the active session writer to disk.</summary>
        public static void FlushNow()
        {
            if (Instance != null)
                Instance.Flush();
        }

        void BeginSession(bool enableOverlay)
        {
            if (IsRecording)
            {
                if (writer == null)
                    TryResumePersistedSession();
                return;
            }

            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "PlaytestLogs");
                Directory.CreateDirectory(dir);
                PruneOldSessions(dir);

                string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                // A second session inside the same second must not overwrite the first.
                string baseName = "playtest_" + stamp;
                for (int i = 2; File.Exists(Path.Combine(dir, baseName + ".jsonl")); i++)
                    baseName = "playtest_" + stamp + "_" + i;
                CurrentLogFileName = baseName + ".jsonl";
                CurrentLogPath = Path.Combine(dir, CurrentLogFileName);

                OpenWriter(append: false);
                currentFilePart = 1;
                sessionIsLab = ModernQuestStateStore.IsEphemeralPreviewSession;
                sessionStartRealtime = Time.realtimeSinceStartup;
                EventCount = 0;
                IsRecording = true;
                hasPrevCameraLook = false;
                cameraSnapSuppressUntil = 0f;
                ShowOnScreenOverlay = enableOverlay;
                nextFlushAt = Time.unscaledTime + FlushIntervalSeconds;
                nextStickLogAt = 0f;
                nextSnapshotAt = Time.unscaledTime + SnapshotIntervalSeconds;
                lastWindowName = string.Empty;
                lastWindowCount = -1;
                lastFocusKey = string.Empty;
                unityLogCounts.Clear();
                lock (writeLock)
                    crashLogCounts.Clear();
                pressTrail.Clear();
                trackedWindowStack.Clear();
                ResetButtonTimers();

                persistAcrossReload = false;
                WriteSessionStart();
                Flush();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[PlaytestTelemetry] Failed to start session: " + ex.Message);
                IsRecording = false;
                CloseWriter();
            }
        }

        /// <summary>
        /// Events collect in memory and reach disk on the one-second flush, so ordinary frames do
        /// no file I/O. Errors flush immediately.
        /// </summary>
        void OpenWriter(bool append)
        {
            var stream = new FileStream(
                CurrentLogPath,
                append ? FileMode.Append : FileMode.Create,
                FileAccess.Write,
                FileShare.ReadWrite);
            lock (writeLock)
            {
                currentFileBytes = append ? stream.Length : 0;
                writer = new StreamWriter(stream, new UTF8Encoding(false), WriteBufferChars);
            }
        }

        /// <summary>Continue the same session in a new file once the current one is full.</summary>
        void RotateLogFile()
        {
            string previousName = CurrentLogFileName;
            string previousPath = CurrentLogPath;
            try
            {
                string dir = Path.GetDirectoryName(CurrentLogPath);
                string baseName = Path.GetFileNameWithoutExtension(CurrentLogFileName);
                string partSuffix = "_part" + currentFilePart;
                if (currentFilePart > 1 && baseName.EndsWith(partSuffix, StringComparison.Ordinal))
                    baseName = baseName.Substring(0, baseName.Length - partSuffix.Length);

                CloseWriter();
                PruneOldSessions(dir);
                CurrentLogFileName = baseName + "_part" + (currentFilePart + 1) + ".jsonl";
                CurrentLogPath = Path.Combine(dir, CurrentLogFileName);
                OpenWriter(append: false);
                currentFilePart++;
                WriteEvent("session_part", sb =>
                {
                    AppendNumber(sb, "part", currentFilePart, 0);
                    AppendField(sb, "previous", previousName);
                });
                // Each part stands alone when uploaded, so repeat the device and build header.
                WriteSessionStart();
                Flush();
            }
            catch (Exception ex)
            {
                CurrentLogFileName = previousName;
                CurrentLogPath = previousPath;
                Debug.LogWarning("[PlaytestTelemetry] Log rotation failed: " + ex.Message);
                EndSession(flush: false);
            }
        }

        void PersistSessionForReload()
        {
            persistAcrossReload = IsRecording && !string.IsNullOrEmpty(CurrentLogPath);
            persistedPath = CurrentLogPath;
            persistedFileName = CurrentLogFileName;
            persistedSessionStart = sessionStartRealtime;
            persistedEventCount = EventCount;
        }

        void TryResumePersistedSession()
        {
            if (!persistAcrossReload || string.IsNullOrEmpty(persistedPath))
                return;
            if (writer != null)
                return;

            try
            {
                if (!File.Exists(persistedPath))
                {
                    persistAcrossReload = false;
                    IsRecording = false;
                    return;
                }

                CurrentLogPath = persistedPath;
                CurrentLogFileName = persistedFileName;
                sessionStartRealtime = persistedSessionStart;
                EventCount = persistedEventCount;
                OpenWriter(append: true);
                IsRecording = true;
                persistAcrossReload = false;
                nextFlushAt = Time.unscaledTime + FlushIntervalSeconds;
                nextSnapshotAt = Time.unscaledTime + SnapshotIntervalSeconds;
                WriteEvent("session_resume", sb =>
                {
                    AppendField(sb, "reason", "host_recreated");
                    AppendLocationFields(sb);
                });
                if (deathMarkerPending)
                {
                    deathMarkerPending = false;
                    WriteEvent("marker", sb =>
                    {
                        AppendField(sb, "note", "player_respawn");
                        AppendLocationFields(sb);
                    });
                }
                Flush();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[PlaytestTelemetry] Failed to resume session: " + ex.Message);
            }
        }

        void OnPlayerDeathMarker(object sender, EventArgs e)
        {
            if (!IsRecording)
                return;
            deathMarkerPending = true;
            WriteEvent("marker", sb =>
            {
                AppendField(sb, "note", "player_death");
                AppendLocationFields(sb);
                AppendPlayerVitals(sb);
            });
            Flush();
        }

        void OnSceneLoadedMarker(Scene scene, LoadSceneMode mode)
        {
            if (!IsRecording)
                return;
            WriteEvent("marker", sb =>
            {
                AppendField(sb, "note", deathMarkerPending ? "player_respawn" : "scene_loaded");
                AppendField(sb, "scene", scene.name ?? string.Empty);
                AppendLocationFields(sb);
            });
            if (deathMarkerPending)
                deathMarkerPending = false;
            Flush();
        }

        void EndSession(bool flush)
        {
            persistAcrossReload = false;
            deathMarkerPending = false;
            if (!IsRecording && writer == null)
                return;
            IsRecording = false;
            if (flush)
                Flush();
            CloseWriter();
        }

        void CloseWriter()
        {
            lock (writeLock)
            {
                if (writer != null)
                {
                    try { writer.Flush(); writer.Dispose(); }
                    catch { /* ignore */ }
                    writer = null;
                }
            }
        }

        void Flush()
        {
            lock (writeLock)
            {
                if (writer != null)
                {
                    try { writer.Flush(); }
                    catch { /* ignore */ }
                }
            }
            nextFlushAt = Time.unscaledTime + FlushIntervalSeconds;
        }

        static void PruneOldSessions(string dir)
        {
            try
            {
                string[] files = Directory.GetFiles(dir, "playtest_*.jsonl");
                if (files == null || files.Length <= MaxRetainedSessions)
                    return;
                Array.Sort(files, (a, b) => File.GetLastWriteTimeUtc(a).CompareTo(File.GetLastWriteTimeUtc(b)));

                // Prefer deleting already-uploaded logs so crash leftovers survive for upload.
                int remaining = files.Length;
                for (int i = 0; i < files.Length && remaining > MaxRetainedSessions; i++)
                {
                    string name = Path.GetFileName(files[i]);
                    if (!PlaytestGitHubUploader.IsLogUploaded(name) && remaining <= MaxSessionsSafetyCap)
                        continue;
                    try
                    {
                        File.Delete(files[i]);
                        remaining--;
                    }
                    catch { /* ignore */ }
                }
            }
            catch { /* ignore */ }
        }

        void WriteSessionStart()
        {
            WriteEvent("session_start", sb =>
            {
                AppendField(sb, "device", SystemInfo.deviceModel);
                AppendField(sb, "screen", string.Format("{0}x{1}", Screen.width, Screen.height));
                AppendNumber(sb, "dpi", Screen.dpi, 1);
                float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 0f;
                AppendNumber(sb, "aspect", aspect, 3);
                AppendField(sb, "appVersion", VersionInfo.DaggerfallUnityVersionPlatformIndependent);
                AppendField(sb, "unity", Application.unityVersion);
                AppendField(sb, "product", Application.productName);
                AppendField(sb, "gitBuild", Application.version);
                AppendField(sb, "platform", Application.platform.ToString());
                AppendField(sb, "initialMode", LiveModeLabel.ToLowerInvariant());
                AppendLocationFields(sb);
                AppendSettingsSnapshot(sb);
            });
        }

        static void AppendSettingsSnapshot(StringBuilder sb)
        {
            var s = DaggerfallUnity.Settings;
            if (s == null)
                return;
            AppendBool(sb, "SwapHealthAndFatigueColors", s.SwapHealthAndFatigueColors);
            AppendBool(sb, "ToggleSneak", s.ToggleSneak);
            AppendBool(sb, "ShowEnemyHealthBars", s.ShowEnemyHealthBars);
            AppendBool(sb, "EnableModernChronicleQuests", s.EnableModernChronicleQuests);
            AppendBool(sb, "EnableModernMelee", s.EnableModernMelee);
            AppendBool(sb, "EnableSoftLockOn", s.EnableSoftLockOn);
            AppendBool(sb, "ShowFloatingCombatText", s.ShowFloatingCombatText);
            AppendBool(sb, "ephemeralPreview", ModernQuestStateStore.IsEphemeralPreviewSession);
        }

        /// <summary>
        /// Capture rising edges from held state before menus ConsumeButtonDown.
        /// GetButton stays true after consume; GetButtonDown does not.
        /// </summary>
        void SnapshotButtonEdges()
        {
            for (int i = 0; i < FaceButtonLabels.Length; i++)
            {
                bool held = AndroidXboxGamepadAdapter.GetButton(i);
                sampledButtonDown[i] = (held && !prevSampledHeld[i])
                    || AndroidXboxGamepadAdapter.GetButtonDown(i);
                prevSampledHeld[i] = held;
            }
        }

        void SampleButtons()
        {
            for (int i = 0; i < FaceButtonLabels.Length; i++)
            {
                if (sampledButtonDown[i])
                {
                    buttonDownAt[i] = Time.unscaledTime;
                    RememberPress(FaceButtonLabels[i]);
                    string label = FaceButtonLabels[i];
                    WriteEvent("btn_down", sb =>
                    {
                        AppendField(sb, "btn", label);
                        AppendWindowStack(sb);
                    });
                }
                if (AndroidXboxGamepadAdapter.GetButtonUp(i))
                {
                    float held = buttonDownAt[i] > 0f
                        ? (Time.unscaledTime - buttonDownAt[i]) * 1000f
                        : 0f;
                    buttonDownAt[i] = 0f;
                    string label = FaceButtonLabels[i];
                    WriteEvent("btn_up", sb =>
                    {
                        AppendField(sb, "btn", label);
                        AppendNumber(sb, "heldMs", held, 0);
                        AppendWindowStack(sb);
                    });
                }
            }
        }

        void SampleTriggers()
        {
            if (AndroidXboxGamepadAdapter.LeftTriggerDown)
            {
                ltDownAt = Time.unscaledTime;
                RememberPress("LT");
                WriteEvent("btn_down", sb =>
                {
                    AppendField(sb, "btn", "LT");
                    AppendNumber(sb, "axis", AndroidXboxGamepadAdapter.LeftTrigger, 2);
                    AppendWindowStack(sb);
                });
            }
            if (AndroidXboxGamepadAdapter.LeftTriggerUp)
            {
                float held = ltDownAt > 0f ? (Time.unscaledTime - ltDownAt) * 1000f : 0f;
                ltDownAt = 0f;
                WriteEvent("btn_up", sb =>
                {
                    AppendField(sb, "btn", "LT");
                    AppendNumber(sb, "heldMs", held, 0);
                    AppendWindowStack(sb);
                });
            }
            if (AndroidXboxGamepadAdapter.RightTriggerDown)
            {
                rtDownAt = Time.unscaledTime;
                RememberPress("RT");
                WriteEvent("btn_down", sb =>
                {
                    AppendField(sb, "btn", "RT");
                    AppendNumber(sb, "axis", AndroidXboxGamepadAdapter.RightTrigger, 2);
                    AppendWindowStack(sb);
                });
            }
            if (AndroidXboxGamepadAdapter.RightTriggerUp)
            {
                float held = rtDownAt > 0f ? (Time.unscaledTime - rtDownAt) * 1000f : 0f;
                rtDownAt = 0f;
                WriteEvent("btn_up", sb =>
                {
                    AppendField(sb, "btn", "RT");
                    AppendNumber(sb, "heldMs", held, 0);
                    AppendWindowStack(sb);
                });
            }
        }

        void SampleSticks()
        {
            if (Time.unscaledTime < nextStickLogAt)
                return;

            Vector2 ls = AndroidXboxGamepadAdapter.LeftStick;
            Vector2 rs = AndroidXboxGamepadAdapter.RightStick;
            float lm = ls.magnitude;
            float rm = rs.magnitude;
            bool leftActive = lm > 0.01f;
            bool rightActive = rm > 0.01f;

            bool leftChanged = (leftActive != lastLeftActive)
                || (leftActive && Vector2.Distance(ls, lastLoggedLeftStick) >= StickSignificantDelta);
            bool rightChanged = (rightActive != lastRightActive)
                || (rightActive && Vector2.Distance(rs, lastLoggedRightStick) >= StickSignificantDelta);

            if (!leftChanged && !rightChanged)
                return;

            nextStickLogAt = Time.unscaledTime + StickThrottleSeconds;
            lastLoggedLeftStick = ls;
            lastLoggedRightStick = rs;
            lastLeftActive = leftActive;
            lastRightActive = rightActive;

            WriteEvent("stick", sb =>
            {
                AppendNumber(sb, "lx", ls.x, 2);
                AppendNumber(sb, "ly", ls.y, 2);
                AppendNumber(sb, "lm", lm, 2);
                AppendNumber(sb, "rx", rs.x, 2);
                AppendNumber(sb, "ry", rs.y, 2);
                AppendNumber(sb, "rm", rm, 2);
            });
        }

        void SampleTouch()
        {
            if (Input.touchCount <= 0)
            {
                if (Application.isEditor && Input.GetMouseButtonDown(0))
                    BeginTouch(Input.mousePosition);
                else if (Application.isEditor && touchActive && Input.GetMouseButtonUp(0))
                    EndTouch(Input.mousePosition);
                return;
            }

            Touch t = Input.GetTouch(0);
            if (t.phase == TouchPhase.Began)
                BeginTouch(t.position);
            else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                EndTouch(t.position);
        }

        void BeginTouch(Vector2 pixel)
        {
            touchActive = true;
            touchBeganPixel = pixel;
            touchBeganTime = Time.unscaledTime;
            float nx = Screen.width > 0 ? pixel.x / Screen.width : 0f;
            float ny = Screen.height > 0 ? pixel.y / Screen.height : 0f;
            WriteEvent("touch", sb =>
            {
                AppendField(sb, "phase", "Began");
                AppendNumber(sb, "px", pixel.x, 0);
                AppendNumber(sb, "py", pixel.y, 0);
                AppendNumber(sb, "nx", nx, 3);
                AppendNumber(sb, "ny", ny, 3);
            });
        }

        void EndTouch(Vector2 pixel)
        {
            if (!touchActive)
                return;
            touchActive = false;
            float nx = Screen.width > 0 ? pixel.x / Screen.width : 0f;
            float ny = Screen.height > 0 ? pixel.y / Screen.height : 0f;
            float drag = Vector2.Distance(pixel, touchBeganPixel);
            float durMs = (Time.unscaledTime - touchBeganTime) * 1000f;
            WriteEvent("touch", sb =>
            {
                AppendField(sb, "phase", "Ended");
                AppendNumber(sb, "px", pixel.x, 0);
                AppendNumber(sb, "py", pixel.y, 0);
                AppendNumber(sb, "nx", nx, 3);
                AppendNumber(sb, "ny", ny, 3);
                AppendNumber(sb, "dragPx", drag, 1);
                AppendNumber(sb, "durationMs", durMs, 0);
            });
        }

        void SampleWindowAndFocus()
        {
            string top = GetTopWindowName();
            int count = DaggerfallUI.UIManager != null ? DaggerfallUI.UIManager.WindowCount : 0;
            if (top != lastWindowName || count != lastWindowCount)
            {
                string action = "switch";
                if (lastWindowCount >= 0 && count != lastWindowCount)
                    action = count > lastWindowCount ? "open" : "close";
                string from = string.IsNullOrEmpty(lastWindowName) ? "none" : lastWindowName;
                lastWindowName = top;
                lastWindowCount = count;
                RebuildTrackedStack();
                WriteEvent("window_change", sb =>
                {
                    AppendField(sb, "action", action);
                    AppendField(sb, "from", from);
                    AppendField(sb, "to", top);
                    AppendNumber(sb, "windowCount", count, 0);
                    AppendWindowStack(sb);
                });
            }

            string focusKey;
            string focusLabel;
            string focusType;
            int focusIndex;
            GetFocusInfo(out focusLabel, out focusType, out focusIndex, out focusKey);
            if (focusKey != lastFocusKey)
            {
                lastFocusKey = focusKey;
                if (!string.IsNullOrEmpty(focusKey))
                {
                    WriteEvent("focus_change", sb =>
                    {
                        AppendField(sb, "focusLabel", focusLabel);
                        AppendField(sb, "focusType", focusType);
                        AppendNumber(sb, "focusIndex", focusIndex, 0);
                        AppendWindowStack(sb);
                    });
                }
            }
        }

        void SampleCombatSpellState()
        {
            var wm = GameManager.Instance != null ? GameManager.Instance.WeaponManager : null;
            if (wm != null)
            {
                bool sheathed = wm.Sheathed;
                if (sheathed != lastSheathed)
                {
                    lastSheathed = sheathed;
                    WriteCombatEvent(sheathed ? "sheathe" : "draw", null, null);
                }

                bool pending = ModernMeleeController.HasPendingSwing;
                if (pending && !lastPendingSwing)
                {
                    string swing = ModernMeleeController.PendingHeavyAttack ? "heavy" : "light";
                    string dir = ModernMeleeController.ForcedSwingDirection.ToString();
                    WriteCombatEvent("swing_start", swing, dir);
                }
                lastPendingSwing = pending;
            }

            EntityEffectManager eem = GameManager.Instance != null
                ? GameManager.Instance.PlayerEffectManager
                : null;
            if (eem != null)
            {
                bool hasReady = eem.HasReadySpell;
                string spellName = string.Empty;
                if (hasReady && eem.ReadySpell != null)
                    spellName = eem.ReadySpell.Settings.Name ?? string.Empty;

                if (hasReady != lastHasReadySpell || (hasReady && spellName != lastSpellName))
                {
                    int cost = 0;
                    if (hasReady && eem.ReadySpell != null)
                    {
                        try
                        {
                            var settings = eem.ReadySpell.Settings;
                            (int _, int spellPointCost) = FormulaHelper.CalculateTotalEffectCosts(
                                settings.Effects, settings.TargetType, null, settings.MinimumCastingCost);
                            cost = spellPointCost;
                        }
                        catch
                        {
                            cost = 0;
                        }
                    }

                    PlayerEntity pe = GameManager.Instance.PlayerEntity;
                    int curMp = pe != null ? pe.CurrentMagicka : 0;
                    int maxMp = pe != null ? pe.MaxMagicka : 0;
                    string outcome = hasReady ? "ready" : "cleared";
                    if (hasReady && pe != null && curMp < cost && cost > 0)
                        outcome = "insufficient";

                    WriteEvent("spell", sb =>
                    {
                        AppendField(sb, "spell", spellName);
                        AppendNumber(sb, "cost", cost, 0);
                        AppendNumber(sb, "magicka", curMp, 0);
                        AppendNumber(sb, "magickaMax", maxMp, 0);
                        AppendField(sb, "outcome", outcome);
                        AppendBool(sb, "ready", hasReady);
                    });
                    lastSpellName = spellName;
                }
                lastHasReadySpell = hasReady;
            }
        }

        void WriteCombatEvent(string action, string swing, string direction)
        {
            WriteEvent("combat", sb =>
            {
                AppendField(sb, "action", action);
                if (!string.IsNullOrEmpty(swing))
                    AppendField(sb, "swing", swing);
                if (!string.IsNullOrEmpty(direction))
                    AppendField(sb, "direction", direction);

                var wm = GameManager.Instance != null ? GameManager.Instance.WeaponManager : null;
                if (wm != null)
                {
                    AppendBool(sb, "sheathed", wm.Sheathed);
                    string weaponName = "Melee";
                    if (wm.ScreenWeapon != null)
                        weaponName = wm.ScreenWeapon.WeaponType.ToString();
                    AppendField(sb, "weapon", weaponName);
                }

                AppendPlayerVitals(sb);
                AppendTargetFields(sb);
            });
        }

        void OnCombatResolved(DaggerfallEntityBehaviour target, int damage, CombatTextKind kind)
        {
            if (!IsRecording)
                return;
            WriteEvent("combat", sb =>
            {
                AppendField(sb, "action", "resolve");
                AppendField(sb, "result", kind.ToString());
                AppendNumber(sb, "damage", damage, 0);
                AppendPlayerVitals(sb);
                AppendTargetFields(sb, target);
            });
        }

        void SamplePeriodicSnapshot()
        {
            if (Time.unscaledTime < nextSnapshotAt)
                return;
            nextSnapshotAt = Time.unscaledTime + SnapshotIntervalSeconds;
            WriteSnapshot("periodic");
        }

        public static void WriteSnapshotNow(string reason = "manual")
        {
            if (Instance != null && IsRecording)
                Instance.WriteSnapshot(reason);
        }

        void WriteSnapshot(string reason)
        {
            // Capture window stats before the lambda so Reset can run after write.
            int frames = windowFrameCount;
            float fpsMin = windowFpsMin;
            float fpsAvg = frames > 0 ? (1000f / (windowFrameMsSum / frames)) : 0f;
            float worstMs = windowWorstFrameMs;
            int hitches = windowHitchCount;
            int gc0Start = windowGcGen0AtStart;
            int gc0Now = System.GC.CollectionCount(0);
            int gc0Delta = gc0Start >= 0 ? Mathf.Max(0, gc0Now - gc0Start) : 0;
            float heapMB = System.GC.GetTotalMemory(false) / (1024f * 1024f);

            WriteEvent("snapshot", sb =>
            {
                AppendField(sb, "reason", reason);
                AppendLocationFields(sb);
                AppendPlayerVitals(sb);
                if (GameManager.Instance != null && GameManager.Instance.PlayerObject != null)
                {
                    Vector3 p = GameManager.Instance.PlayerObject.transform.position;
                    AppendNumber(sb, "x", p.x, 2);
                    AppendNumber(sb, "y", p.y, 2);
                    AppendNumber(sb, "z", p.z, 2);
                }
                AppendNumber(sb, "fps", 1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime), 1);

                // Hitch / frame-time diagnostics over the prior 5s window.
                if (frames > 0)
                {
                    AppendNumber(sb, "fpsMin", fpsMin, 1);
                    AppendNumber(sb, "fpsAvg", fpsAvg, 1);
                    AppendNumber(sb, "worstFrameMs", worstMs, 1);
                    AppendNumber(sb, "hitchCount", hitches, 0);
                }
                AppendNumber(sb, "gcGen0Delta", gc0Delta, 0);
                AppendNumber(sb, "gcHeapMB", heapMB, 2);
                AppendHitchContextFields(sb);
            });

            ResetFrameTimingWindow();
        }

        /// <summary>
        /// Cheap outdoor hitch context: weather, exterior/town flags, active enemy count.
        /// Avoids allocating — uses existing GameManager queries only.
        /// </summary>
        static void AppendHitchContextFields(StringBuilder sb)
        {
            string weather = "Unknown";
            bool isExterior = true;
            bool isInTown = false;
            int activeEnemies = 0;

            if (GameManager.Instance != null)
            {
                var pee = GameManager.Instance.PlayerEnterExit;
                if (pee != null)
                    isExterior = !pee.IsPlayerInside && !pee.IsPlayerInsideDungeon;

                var gps = GameManager.Instance.PlayerGPS;
                if (gps != null)
                    isInTown = gps.IsPlayerInTown();

                var wm = GameManager.Instance.WeatherManager;
                if (wm != null)
                {
                    if (wm.IsSnowing)
                        weather = "Snow";
                    else if (wm.IsStorming)
                        weather = "Thunder";
                    else if (wm.IsRaining)
                        weather = "Rain";
                    else if (wm.IsOvercast)
                        weather = "Overcast";
                    else if (wm.PlayerWeather != null)
                        weather = wm.PlayerWeather.WeatherType.ToString();
                    else
                        weather = "Sunny";
                }

                // StreamingTarget child count ≈ active streaming tiles / location roots (cheap).
                if (GameManager.Instance.StreamingTarget != null)
                    AppendNumber(sb, "activeStreamingTiles", GameManager.Instance.StreamingTarget.transform.childCount, 0);

                activeEnemies = CountActiveEnemiesCheap();
            }

            AppendField(sb, "weather", weather);
            AppendBool(sb, "isExterior", isExterior);
            AppendBool(sb, "isInTown", isInTown);
            AppendNumber(sb, "activeEnemies", activeEnemies, 0);
        }

        /// <summary>
        /// Living enemy census via ActiveGameObjectDatabase (no FindObjectsOfType alloc).
        /// </summary>
        static int CountActiveEnemiesCheap()
        {
            int living = 0;
            foreach (DaggerfallEntityBehaviour beh in ActiveGameObjectDatabase.GetActiveEnemyBehaviours())
            {
                if (beh == null || beh.Entity == null)
                    continue;
                if (beh.EntityType != EntityTypes.EnemyMonster && beh.EntityType != EntityTypes.EnemyClass)
                    continue;
                if (beh.Entity.CurrentHealth > 0)
                    living++;
            }
            return living;
        }

        void OnPopupText(string text)
        {
            if (!IsRecording || string.IsNullOrEmpty(text))
                return;
            WriteEvent("hud_popup", sb =>
            {
                AppendField(sb, "source", "PopupText");
                AppendField(sb, "text", text);
                AppendNumber(sb, "count", 1, 0);
            });
        }

        void OnQuestToast(string text)
        {
            if (!IsRecording || string.IsNullOrEmpty(text))
                return;
            if (text == lastToastText)
                return;
            lastToastText = text;
            WriteEvent("hud_popup", sb =>
            {
                AppendField(sb, "source", "ModernQuestToast");
                AppendField(sb, "text", text);
                AppendNumber(sb, "count", 1, 0);
            });
        }

        void SubscribeCrashLogHandler()
        {
            if (crashLogHandlerSubscribed)
                return;
            Application.logMessageReceivedThreaded += OnCrashLogThreaded;
            crashLogHandlerSubscribed = true;
        }

        void UnsubscribeCrashLogHandler()
        {
            if (!crashLogHandlerSubscribed)
                return;
            Application.logMessageReceivedThreaded -= OnCrashLogThreaded;
            crashLogHandlerSubscribed = false;
        }

        /// <summary>
        /// Threaded handler so Error/Exception/Assert hit disk even if the main thread is dying.
        /// Avoids Unity APIs that are main-thread-only.
        /// </summary>
        void OnCrashLogThreaded(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
                return;
            if (!IsRecording)
                return;
            if (!string.IsNullOrEmpty(condition) && condition.StartsWith("[Playtest"))
                return;
            if (Interlocked.CompareExchange(ref crashLogGuard, 1, 0) != 0)
                return;

            try
            {
                if (writer == null)
                    return;

                // An exception thrown every frame must not fill the log or force a disk write per frame.
                string key = condition ?? string.Empty;
                if (key.Length > 160)
                    key = key.Substring(0, 160);
                int repeats;
                lock (writeLock)
                {
                    if (!crashLogCounts.TryGetValue(key, out repeats) && crashLogCounts.Count >= MaxUnityLogDupesTracked)
                        crashLogCounts.Clear();
                    repeats++;
                    crashLogCounts[key] = repeats;
                }
                if (repeats > MaxUnityLogRepeatsBeforeSkip && repeats % CrashLogRepeatInterval != 0)
                    return;

                var sb = new StringBuilder(512);
                sb.Append('{');
                AppendField(sb, "utc", DateTime.UtcNow.ToString("o"));
                AppendField(sb, "type", "unity_log");
                AppendField(sb, "level", type.ToString());
                AppendField(sb, "msg", condition ?? string.Empty);
                string st = stackTrace ?? string.Empty;
                if (st.Length > 1200)
                    st = st.Substring(0, 1200);
                AppendField(sb, "stack", st);
                AppendNumber(sb, "repeats", repeats, 0);
                AppendBool(sb, "crashPath", true);
                if (sb.Length > 0 && sb[sb.Length - 1] == ',')
                    sb.Length--;
                sb.Append('}');

                lock (writeLock)
                {
                    if (writer == null)
                        return;
                    try
                    {
                        writer.WriteLine(sb.ToString());
                        currentFileBytes += sb.Length + 1;
                        EventCount++;
                        writer.Flush();
                    }
                    catch { /* ignore — process may be dying */ }
                }
            }
            finally
            {
                Interlocked.Exchange(ref crashLogGuard, 0);
            }
        }

        void OnUnityLog(string condition, string stackTrace, LogType type)
        {
            if (!IsRecording || handlingUnityLog)
                return;
            // Error/Exception/Assert are handled by OnCrashLogThreaded for crash durability.
            if (type != LogType.Warning)
                return;
            // Ignore our own telemetry warnings
            if (!string.IsNullOrEmpty(condition) && condition.StartsWith("[Playtest"))
                return;

            string key = type + "|" + (condition ?? string.Empty);
            if (key.Length > 180)
                key = key.Substring(0, 180);

            int count;
            if (!unityLogCounts.TryGetValue(key, out count))
            {
                if (unityLogCounts.Count >= MaxUnityLogDupesTracked)
                    return;
                count = 0;
            }
            count++;
            unityLogCounts[key] = count;
            if (count > MaxUnityLogRepeatsBeforeSkip && (count % 10) != 0)
                return;

            handlingUnityLog = true;
            try
            {
                WriteEvent("unity_log", sb =>
                {
                    AppendField(sb, "level", type.ToString());
                    AppendField(sb, "msg", condition);
                    AppendNumber(sb, "repeats", count, 0);
                });
            }
            finally
            {
                handlingUnityLog = false;
            }
        }

        void WriteEvent(string type, Action<StringBuilder> extra)
        {
            // Building a line can itself log a warning, which would re-enter and corrupt lineBuf.
            if (writer == null || writingEvent)
                return;

            writingEvent = true;
            try { BuildEventLine(type, extra); }
            finally { writingEvent = false; }

            lock (writeLock)
            {
                if (writer == null)
                    return;
                try
                {
                    writer.WriteLine(lineBuf.ToString());
                    currentFileBytes += lineBuf.Length + 1;
                    EventCount++;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[PlaytestTelemetry] Write failed: " + ex.Message);
                }
            }
        }

        void BuildEventLine(string type, Action<StringBuilder> extra)
        {
            lineBuf.Length = 0;
            lineBuf.Append('{');
            AppendFieldRaw(lineBuf, "t", SessionElapsedSeconds.ToString("0.00", CultureInfo.InvariantCulture));
            AppendField(lineBuf, "utc", DateTime.UtcNow.ToString("o"));
            AppendField(lineBuf, "type", type);
            AppendField(lineBuf, "mode", AndroidXboxGamepadAdapter.IsGamepadMode ? "controller" : "touch");
            AppendField(lineBuf, "window", GetTopWindowName());
            if (extra != null)
            {
                int headerLength = lineBuf.Length;
                try
                {
                    extra(lineBuf);
                }
                catch (Exception ex)
                {
                    // Callers sit inside quest, combat and spawn events; telemetry must never break them.
                    lineBuf.Length = headerLength;
                    AppendField(lineBuf, "telemetryError", ex.Message);
                }
            }
            // Remove trailing comma
            if (lineBuf.Length > 0 && lineBuf[lineBuf.Length - 1] == ',')
                lineBuf.Length--;
            lineBuf.Append('}');
        }

        void RebuildTrackedStack()
        {
            trackedWindowStack.Clear();
            if (DaggerfallUI.UIManager == null)
                return;

            var mgr = DaggerfallUI.UIManager as UserInterfaceManager;
            if (mgr != null && windowsField != null)
            {
                try
                {
                    var stack = windowsField.GetValue(mgr) as Stack<IUserInterfaceWindow>;
                    if (stack != null)
                    {
                        IUserInterfaceWindow[] arr = stack.ToArray();
                        // ToArray is top-first; reverse for bottom→top
                        for (int i = arr.Length - 1; i >= 0; i--)
                            trackedWindowStack.Add(WindowName(arr[i]));
                        return;
                    }
                }
                catch { /* fall through */ }
            }

            trackedWindowStack.Add(GetTopWindowName());
        }

        void AppendWindowStack(StringBuilder sb)
        {
            sb.Append("\"windowStack\":[");
            for (int i = 0; i < trackedWindowStack.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append('"').Append(Esc(trackedWindowStack[i])).Append('"');
            }
            sb.Append("],");
        }

        static void AppendLocationFields(StringBuilder sb)
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerGPS == null)
            {
                AppendField(sb, "region", "unknown");
                AppendField(sb, "location", "unknown");
                AppendField(sb, "area", "unknown");
                return;
            }

            var gps = GameManager.Instance.PlayerGPS;
            AppendField(sb, "region", gps.CurrentRegionName ?? string.Empty);
            string loc = gps.HasCurrentLocation ? gps.CurrentLocalizedLocationName : "wilderness";
            AppendField(sb, "location", loc);

            string area = "exterior";
            var pee = GameManager.Instance.PlayerEnterExit;
            if (pee != null)
            {
                if (pee.IsPlayerInsideDungeon)
                    area = "dungeon";
                else if (pee.IsPlayerInside)
                    area = "interior";
            }
            AppendField(sb, "area", area);
        }

        static void AppendPlayerVitals(StringBuilder sb)
        {
            PlayerEntity pe = GameManager.Instance != null ? GameManager.Instance.PlayerEntity : null;
            if (pe == null)
                return;
            AppendNumber(sb, "hp", pe.CurrentHealth, 0);
            AppendNumber(sb, "hpMax", pe.MaxHealth, 0);
            AppendNumber(sb, "fatigue", pe.CurrentFatigue, 0);
            AppendNumber(sb, "fatigueMax", pe.MaxFatigue, 0);
            AppendNumber(sb, "magicka", pe.CurrentMagicka, 0);
            AppendNumber(sb, "magickaMax", pe.MaxMagicka, 0);
        }

        static void AppendTargetFields(StringBuilder sb, DaggerfallEntityBehaviour overrideTarget = null)
        {
            DaggerfallEntityBehaviour target = overrideTarget;
            if (target == null)
                target = SoftLockOnController.LockedTarget;
            if (target == null)
                target = CombatFeedback.ReticleTarget;
            if (target == null || target.Entity == null)
                return;

            string name = target.Entity.Name;
            if (string.IsNullOrEmpty(name) && target.Entity is EnemyEntity enemy)
                name = TextManager.Instance.GetLocalizedEnemyName(enemy.MobileEnemy.ID);

            AppendField(sb, "target", name ?? "enemy");
            AppendNumber(sb, "targetHp", target.Entity.CurrentHealth, 0);
            AppendNumber(sb, "targetHpMax", target.Entity.MaxHealth, 0);

            if (GameManager.Instance != null && GameManager.Instance.PlayerObject != null)
            {
                float dist = Vector3.Distance(
                    GameManager.Instance.PlayerObject.transform.position,
                    target.transform.position);
                AppendNumber(sb, "targetDist", dist, 2);
            }
        }

        static void GetFocusInfo(out string label, out string type, out int index, out string key)
        {
            label = string.Empty;
            type = string.Empty;
            index = -1;
            key = string.Empty;

            if (UniversalMenuGamepadNav.Instance != null
                && !string.IsNullOrEmpty(UniversalMenuGamepadNav.FocusedLabel))
            {
                label = UniversalMenuGamepadNav.FocusedLabel;
                type = UniversalMenuGamepadNav.FocusedTypeName ?? string.Empty;
                index = UniversalMenuGamepadNav.FocusedIndex;
                key = type + "|" + index + "|" + label;
                return;
            }

            if (DaggerfallUI.UIManager == null || DaggerfallUI.UIManager.TopWindow == null)
                return;

            BaseScreenComponent focus = DaggerfallUI.UIManager.TopWindow.FocusControl;
            if (focus == null)
                return;

            type = focus.GetType().Name;
            Button btn = focus as Button;
            if (btn != null && btn.Label != null)
                label = btn.Label.Text ?? string.Empty;
            else
            {
                TextLabel tl = focus as TextLabel;
                if (tl != null)
                    label = tl.Text ?? string.Empty;
            }
            key = type + "|" + label;
        }

        public static string GetTopWindowName()
        {
            if (DaggerfallUI.UIManager == null || DaggerfallUI.UIManager.TopWindow == null)
                return "GameplayHUD";
            return WindowName(DaggerfallUI.UIManager.TopWindow);
        }

        static string WindowName(IUserInterfaceWindow window)
        {
            if (window == null)
                return "null";
            if (window is DaggerfallHUD)
                return "GameplayHUD";
            return window.GetType().Name;
        }

        public static string ShortWindowName(string full)
        {
            if (string.IsNullOrEmpty(full) || full == "GameplayHUD")
                return "HUD";
            if (full.StartsWith("Modern"))
                full = full.Substring("Modern".Length);
            if (full.StartsWith("Daggerfall"))
                full = full.Substring("Daggerfall".Length);
            if (full.EndsWith("Window"))
                full = full.Substring(0, full.Length - "Window".Length);
            if (full.EndsWith("Overlay"))
                full = full.Substring(0, full.Length - "Overlay".Length);
            if (full.Length > 14)
                full = full.Substring(0, 14);
            return full;
        }

        void RememberPress(string label)
        {
            if (pressTrail.Count >= 3)
                pressTrail.Dequeue();
            pressTrail.Enqueue(label);
        }

        string BuildPressedButtonsLine()
        {
            lineBuf.Length = 0;
            for (int i = 0; i < FaceButtonLabels.Length; i++)
            {
                if (AndroidXboxGamepadAdapter.GetButton(i))
                {
                    if (lineBuf.Length > 0) lineBuf.Append('+');
                    lineBuf.Append(FaceButtonLabels[i]);
                }
            }
            if (AndroidXboxGamepadAdapter.LeftTriggerHeld)
            {
                if (lineBuf.Length > 0) lineBuf.Append('+');
                lineBuf.Append("LT");
            }
            if (AndroidXboxGamepadAdapter.RightTriggerHeld)
            {
                if (lineBuf.Length > 0) lineBuf.Append('+');
                lineBuf.Append("RT");
            }
            return lineBuf.Length > 0 ? lineBuf.ToString() : "-";
        }

        string BuildPressTrail()
        {
            if (pressTrail.Count == 0)
                return string.Empty;
            lineBuf.Length = 0;
            foreach (string p in pressTrail)
            {
                if (lineBuf.Length > 0) lineBuf.Append(" -> ");
                lineBuf.Append(p);
            }
            return lineBuf.ToString();
        }

        void ResetButtonTimers()
        {
            for (int i = 0; i < buttonDownAt.Length; i++)
                buttonDownAt[i] = 0f;
            ltDownAt = 0f;
            rtDownAt = 0f;
            for (int i = 0; i < sampledButtonDown.Length; i++)
            {
                sampledButtonDown[i] = false;
                prevSampledHeld[i] = false;
            }
            touchActive = false;
            lastPendingSwing = false;
            lastHasReadySpell = false;
            lastSpellName = string.Empty;
            if (GameManager.Instance != null && GameManager.Instance.WeaponManager != null)
                lastSheathed = GameManager.Instance.WeaponManager.Sheathed;
        }

        static void AppendField(StringBuilder sb, string key, string value)
        {
            sb.Append('"').Append(key).Append("\":\"").Append(Esc(value)).Append("\",");
        }

        static void AppendFieldRaw(StringBuilder sb, string key, string rawValue)
        {
            sb.Append('"').Append(key).Append("\":\"").Append(rawValue).Append("\",");
        }

        static void AppendNumber(StringBuilder sb, string key, float value, int decimals)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                value = 0f;
            string fmt = "0";
            if (decimals == 1) fmt = "0.0";
            else if (decimals == 2) fmt = "0.00";
            else if (decimals == 3) fmt = "0.000";
            else if (decimals == 4) fmt = "0.0000";
            sb.Append('"').Append(key).Append("\":").Append(value.ToString(fmt, CultureInfo.InvariantCulture)).Append(',');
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
    }
}
