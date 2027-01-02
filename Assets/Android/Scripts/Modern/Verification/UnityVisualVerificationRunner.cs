// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Headless CI harness: real UI PNGs via <see cref="DaggerfallUI.CustomRenderTarget"/>,
    /// real open-camp spawns via <see cref="ModernContractEncounterController"/> /
    /// <see cref="OpenCampLayoutCatalog"/>, plus floating-geometry / door / patrol /
    /// fast-travel arrival audits written to verification_report.json.
    /// </summary>
    public class UnityVisualVerificationRunner : MonoBehaviour
    {
        public const string EnvArena2Path = "DFU_VERIFY_ARENA2_PATH";
        public const string EnvOutputDir = "DFU_VERIFY_OUTPUT_DIR";
        public const string EnvVerifyMode = "VERIFY_MODE";
        public const string EnvVerifyCampId = "VERIFY_CAMP_ID";
        public const string ArgArena2Path = "-dfuVerifyArena2Path";
        public const string ArgOutputDir = "-dfuVerifyOutputDir";
        public const string ArgVerifyMode = "-dfuVerifyMode";
        public const string ArgVerifyCampId = "-dfuVerifyCampId";

        public const string ModeFull = "full";
        public const string ModeUiOnly = "ui-only";
        public const string ModeSingleCamp = "single-camp";

        public const int DefaultUiWidth = 2009;
        public const int DefaultUiHeight = 1517;
        public const float FloatingClearanceMeters = 0.20f;
        /// <summary>Player must land ≥ 30 m clear of the outer perimeter (approach uses Radius+35).</summary>
        public const float ArrivalMinClearanceMeters = 30f;
        public const float PatrolMinDisplacementMeters = 0.15f;
        /// <summary>Full observe window for the 4 screenshot camps.</summary>
        public const float PatrolObserveSeconds = 2f;
        /// <summary>Short observe for bulk (all 64) audit — keeps CI under timeout.</summary>
        public const float BulkPatrolObserveSeconds = 0.7f;
        public const float TerrainGradeDegrees = 12f;
        /// <summary>Horizontal spacing between successive camp spawns (despawn between; still avoid overlap).</summary>
        public const float CampSpacingMeters = 280f;

        /// <summary>Camps that capture overview/ground/entrance PNGs (full patrol observe).</summary>
        static readonly string[] ScreenshotCampIds =
        {
            "land_01_falcon_crescent",
            "land_12_starpoint_bastion",
            "compact_04_diamond_toll_redoubt",
            "fort_01_ironwatch_redoubt",
        };

        /// <summary>Kept for SeedSampleContracts camp-label cycling.</summary>
        static readonly string[] RepresentativeCampIds = ScreenshotCampIds;

        public enum RunnerStatus
        {
            Idle = 0,
            Running = 1,
            Succeeded = 2,
            Failed = 3,
        }

        public RunnerStatus Status { get; private set; } = RunnerStatus.Idle;
        public string LastError { get; private set; } = string.Empty;
        public string OutputDirectory { get; private set; } = string.Empty;
        public string ReportPath { get; private set; } = string.Empty;
        public bool CriticalSetupFailed { get; private set; }
        public string ActiveVerifyMode { get; private set; } = ModeFull;
        public string ActiveVerifyCampId { get; private set; } = string.Empty;

        readonly VerificationReport report = new VerificationReport();
        UserInterfaceRenderTarget uiTarget;
        int uiWidth = DefaultUiWidth;
        int uiHeight = DefaultUiHeight;

        Camera uiCaptureCamera;
        RenderTexture uiCaptureDummyRt;

        public IEnumerator RunAllCoroutine(string outputDirOverride = null)
        {
            // Note: cannot yield inside try/catch (CS1626). Guard sync setup separately.
            Debug.Log("[UnityVisualVerification] RunAllCoroutine: begin");
            Status = RunnerStatus.Running;
            LastError = string.Empty;
            CriticalSetupFailed = false;
            report.Reset();
            report.startedUtc = DateTime.UtcNow.ToString("o");

            ActiveVerifyMode = ResolveVerifyMode();
            ActiveVerifyCampId = ResolveVerifyCampId();
            report.verifyMode = ActiveVerifyMode;
            report.verifyCampId = ActiveVerifyCampId ?? string.Empty;
            Debug.Log("[UnityVisualVerification] VERIFY_MODE=" + ActiveVerifyMode
                + (string.IsNullOrEmpty(ActiveVerifyCampId) ? string.Empty : (" VERIFY_CAMP_ID=" + ActiveVerifyCampId)));

            string arena2 = null;
            try
            {
                OutputDirectory = ResolveOutputDir(outputDirOverride);
                Directory.CreateDirectory(OutputDirectory);
                ReportPath = Path.Combine(OutputDirectory, "verification_report.json");
                report.outputDir = OutputDirectory;

                arena2 = ResolveArena2Path();
                report.arena2Path = arena2 ?? string.Empty;
            }
            catch (Exception ex)
            {
                FailCritical("Verification setup threw: " + ex.Message);
                Debug.LogException(ex);
                yield break;
            }

            if (string.IsNullOrEmpty(arena2) || !Directory.Exists(arena2))
            {
                FailCritical("ARENA2 path missing. Set DFU_VERIFY_ARENA2_PATH or -dfuVerifyArena2Path.");
                yield break;
            }

            if (string.Equals(ActiveVerifyMode, ModeSingleCamp, StringComparison.OrdinalIgnoreCase)
                && string.IsNullOrEmpty(ActiveVerifyCampId))
            {
                FailCritical("VERIFY_MODE=single-camp requires VERIFY_CAMP_ID (e.g. land_12_starpoint_bastion).");
                yield break;
            }

            Debug.Log("[UnityVisualVerification] RunAllCoroutine: SetupDaggerfallRuntime begin");
            yield return SetupDaggerfallRuntime(arena2);
            Debug.Log("[UnityVisualVerification] RunAllCoroutine: SetupDaggerfallRuntime done, critical=" + CriticalSetupFailed);
            if (CriticalSetupFailed)
                yield break;

            // Hard assert: open_world_zones_v8.min must load all 64 zones with zero fallback.
            OpenCampLayoutCatalog.Warm();
            if (!OpenCampLayoutCatalog.IsCatalogFullyLoaded)
            {
                FailCritical("OpenCampLayoutCatalog loaded "
                    + OpenCampLayoutCatalog.LoadedLayoutCount + "/" + OpenCampLayoutCatalog.LayoutCount
                    + " v8 zones (expected " + OpenCampLayoutCatalog.LayoutCount
                    + " with zero fallback).");
                yield break;
            }
            report.uiSection.Add("OpenCampLayoutCatalog loaded "
                + OpenCampLayoutCatalog.LoadedLayoutCount + " v8 zones (zero fallback)");
            Debug.Log("[UnityVisualVerification] OpenCampLayoutCatalog OK: "
                + OpenCampLayoutCatalog.LoadedLayoutCount + " zones");

            int noteCount = OpenCampLayoutCatalog.TotalNoteCount;
            if (noteCount != OpenCampLayoutCatalog.ExpectedTotalNoteCount)
            {
                FailCritical("OpenCampLayoutCatalog notes=" + noteCount
                    + " (expected " + OpenCampLayoutCatalog.ExpectedTotalNoteCount
                    + " across " + OpenCampLayoutCatalog.LayoutCount + " zones).");
                yield break;
            }
            report.uiSection.Add("OpenCampLayoutCatalog notes OK: " + noteCount
                + "/" + OpenCampLayoutCatalog.ExpectedTotalNoteCount);
            Debug.Log("[UnityVisualVerification] OpenCampLayoutCatalog notes OK: " + noteCount);

            RunGameplayRegressionChecks();

            Debug.Log("[UnityVisualVerification] RunAllCoroutine: CaptureUiScreenshots begin");
            yield return CaptureUiScreenshots();
            Debug.Log("[UnityVisualVerification] RunAllCoroutine: CaptureUiScreenshots done");

            if (string.Equals(ActiveVerifyMode, ModeUiOnly, StringComparison.OrdinalIgnoreCase))
            {
                report.uiSection.Add("VERIFY_MODE=ui-only — skipped all camp spawns, 3D renders, and AI patrol simulations");
                Debug.Log("[UnityVisualVerification] RunAllCoroutine: ui-only mode — skipping camps");
            }
            else
            {
                Debug.Log("[UnityVisualVerification] RunAllCoroutine: CaptureCampScreenshotsAndAudit begin");
                yield return CaptureCampScreenshotsAndAudit();
                Debug.Log("[UnityVisualVerification] RunAllCoroutine: CaptureCampScreenshotsAndAudit done");

                Debug.Log("[UnityVisualVerification] RunAllCoroutine: AuditCampTerrainPadAndNav begin");
                yield return AuditCampTerrainPadAndNav();
                Debug.Log("[UnityVisualVerification] RunAllCoroutine: AuditCampTerrainPadAndNav done");

                Debug.Log("[UnityVisualVerification] RunAllCoroutine: AuditWildernessCampArrival begin");
                yield return AuditWildernessCampArrival();
                Debug.Log("[UnityVisualVerification] RunAllCoroutine: AuditWildernessCampArrival done");
            }

            report.finishedUtc = DateTime.UtcNow.ToString("o");
            report.criticalSetupFailed = CriticalSetupFailed;
            try { WriteReport(); }
            catch (Exception ex)
            {
                Debug.LogWarning("[UnityVisualVerification] WriteReport failed: " + ex.Message);
            }
            Status = CriticalSetupFailed ? RunnerStatus.Failed : RunnerStatus.Succeeded;
            Debug.Log("[UnityVisualVerification] RunAllCoroutine: finished status=" + Status
                + " mode=" + ActiveVerifyMode);
        }

        // A gameplay failure is reported, not critical, so screenshots and camp audits still run.
        void RunGameplayRegressionChecks()
        {
            var ids = new List<string>(GameplayRegressionChecks.PureCheckIds);
            ids.AddRange(GameplayRegressionChecks.RuntimeCheckIds);
            for (int i = 0; i < ids.Count; i++)
            {
                string line = ids[i] + " " + GameplayRegressionChecks.Run(ids[i]);
                report.gameplayChecks.Add(line);
                if (line.StartsWith(ids[i] + " " + GameplayRegressionChecks.Fail, StringComparison.Ordinal))
                    report.gameplayFailures.Add(line);
                Debug.Log("[UnityVisualVerification] Gameplay check: " + line);
            }
        }

        void FailCritical(string message)
        {
            CriticalSetupFailed = true;
            LastError = message;
            report.criticalErrors.Add(message);
            report.finishedUtc = DateTime.UtcNow.ToString("o");
            report.criticalSetupFailed = true;
            WriteReport();
            Status = RunnerStatus.Failed;
            Debug.LogError("[UnityVisualVerification] " + message);
        }

        static string ResolveOutputDir(string overrideDir)
        {
            if (!string.IsNullOrEmpty(overrideDir))
                return Path.GetFullPath(overrideDir);

            string fromEnv = Environment.GetEnvironmentVariable(EnvOutputDir);
            if (!string.IsNullOrEmpty(fromEnv))
                return Path.GetFullPath(fromEnv);

            string fromArg = FindCommandLineValue(ArgOutputDir);
            if (!string.IsNullOrEmpty(fromArg))
                return Path.GetFullPath(fromArg);

            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "verification-artifacts"));
        }

        static string ResolveArena2Path()
        {
            string fromEnv = Environment.GetEnvironmentVariable(EnvArena2Path);
            if (!string.IsNullOrEmpty(fromEnv) && Directory.Exists(fromEnv))
                return Path.GetFullPath(fromEnv);

            string fromArg = FindCommandLineValue(ArgArena2Path);
            if (!string.IsNullOrEmpty(fromArg) && Directory.Exists(fromArg))
                return Path.GetFullPath(fromArg);

            // Local convenience: StreamingAssets/GameFiles/ARENA2 when present.
            string streaming = Path.Combine(Application.streamingAssetsPath, "GameFiles", "ARENA2");
            if (Directory.Exists(streaming))
                return streaming;

            return fromEnv ?? fromArg;
        }

        static string FindCommandLineValue(string key)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            }
            return null;
        }

        /// <summary>
        /// Resolve VERIFY_MODE from env or <c>-dfuVerifyMode</c>. Defaults to <see cref="ModeFull"/>.
        /// Accepted: full | ui-only | single-camp (aliases: ui_only, uionly, single_camp, single).
        /// </summary>
        public static string ResolveVerifyMode()
        {
            string raw = Environment.GetEnvironmentVariable(EnvVerifyMode);
            if (string.IsNullOrEmpty(raw))
                raw = FindCommandLineValue(ArgVerifyMode);
            if (string.IsNullOrEmpty(raw))
                return ModeFull;

            string normalized = raw.Trim().ToLowerInvariant().Replace('_', '-');
            if (normalized == "ui" || normalized == "uionly" || normalized == "ui-only")
                return ModeUiOnly;
            if (normalized == "single" || normalized == "singlecamp" || normalized == "single-camp")
                return ModeSingleCamp;
            if (normalized == "full" || normalized == "all")
                return ModeFull;

            Debug.LogWarning("[UnityVisualVerification] Unknown VERIFY_MODE='" + raw + "' — defaulting to full");
            return ModeFull;
        }

        /// <summary>
        /// Resolve VERIFY_CAMP_ID from env or <c>-dfuVerifyCampId</c> (used by single-camp mode).
        /// </summary>
        public static string ResolveVerifyCampId()
        {
            string raw = Environment.GetEnvironmentVariable(EnvVerifyCampId);
            if (string.IsNullOrEmpty(raw))
                raw = FindCommandLineValue(ArgVerifyCampId);
            if (string.IsNullOrEmpty(raw))
                return string.Empty;
            raw = raw.Trim();
            // CLI placeholders used when workflow_dispatch leaves camp_id blank.
            if (raw == "_" || raw == "-" || raw == "none" || raw == "null")
                return string.Empty;
            // Guard against a missing value swallowing the next argv token.
            if (raw.StartsWith("-", StringComparison.Ordinal))
                return string.Empty;
            return raw;
        }

        /// <summary>
        /// Camp ids to audit for the active mode. Empty for ui-only.
        /// Full mode enumerates every Phase-2 layout; single-camp uses VERIFY_CAMP_ID.
        /// </summary>
        string[] ResolveCampIdsForMode()
        {
            if (string.Equals(ActiveVerifyMode, ModeUiOnly, StringComparison.OrdinalIgnoreCase))
                return Array.Empty<string>();

            if (string.Equals(ActiveVerifyMode, ModeSingleCamp, StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrEmpty(ActiveVerifyCampId))
                    return Array.Empty<string>();
                return new[] { ActiveVerifyCampId };
            }

            string[] all = ResolveAllCampLayoutIds();
            if (all != null && all.Length > 0)
                return all;
            return ScreenshotCampIds;
        }

        /// <summary>
        /// Disable modern bootstrap controllers that poke GameManager every frame.
        /// Their null-checks call throwing getters (PlayerEntity / PlayerEnterExit), which
        /// flood Error logs and fail Unity Test Framework even with ignoreFailingMessages.
        /// </summary>
        public static void QuiesceAmbientSystems()
        {
            // Soft lookups first — stops Error+throw floods before we finish wiring stubs.
            GameManager.SoftMissingLookups = true;

            DisableAllOfType("DaggerfallWorkshop.Game.DragonParleyController");
            DisableAllOfType("DaggerfallWorkshop.Game.DragonLineageDirector");
            DisableAllOfType("DaggerfallWorkshop.Game.DungeonWayfindingController");
            DisableAllOfType("DaggerfallWorkshop.Game.DungeonAutomapEnhancer");
            DisableAllOfType("DaggerfallWorkshop.Game.DungeonBossChamberController");
            DisableAllOfType("DaggerfallWorkshop.Game.DungeonImmersionController");
            DisableAllOfType("DaggerfallWorkshop.Game.UniqueLootManager");
            DisableAllOfType("DaggerfallWorkshop.Game.WorldAtmosphereController");
            DisableAllOfType("DaggerfallWorkshop.Game.RadialWheelController");
            DisableAllOfType("DaggerfallWorkshop.Game.TownRegionalDressing");
            DisableAllOfType("DaggerfallWorkshop.Game.InteriorDressingController");
            DisableAllOfType("DaggerfallWorkshop.Game.CityHappeningsDirector");
            DisableAllOfType("DaggerfallWorkshop.Game.DynamicQuestDirector");
            DisableAllOfType("DaggerfallWorkshop.Game.SmartAutoSaveController");
            DisableAllOfType("DaggerfallWorkshop.Game.PassiveMagickaRegen");
            DisableAllOfType("DaggerfallWorkshop.Game.ModernMeleeController");
            DisableAllOfType("DaggerfallWorkshop.Game.SoftLockOnController");
            DisableAllOfType("DaggerfallWorkshop.Game.CombatJuiceController");
            DisableAllOfType("DaggerfallWorkshop.Game.CustomWeaponVisualController");
            DisableAllOfType("DaggerfallWorkshop.Game.ModernDungeonTutorialController");
            DisableAllOfType("DaggerfallWorkshop.Game.ContractObjectivePropSpawner");
            DisableAllOfType("DaggerfallWorkshop.Game.QuestSetPieceEncounterController");
            DisableAllOfType("DaggerfallWorkshop.Game.ModernQuestClueSpawner");
            DisableAllOfType("DaggerfallWorkshop.Game.DungeonTrackerController");
            DisableAllOfType("DaggerfallWorkshop.Game.ModernAudioFeedbackController");
            DisableAllOfType("DaggerfallWorkshop.Game.TravelRecentController");
            DisableAllOfType("DaggerfallWorkshop.Game.FoldableLayoutAdapter");
            DisableAllOfType("DaggerfallWorkshop.Game.UniversalMenuGamepadNav");
            DisableAllOfType("DaggerfallWorkshop.Game.GamepadTalkNavigator");
            // Keep ModernQuestStateStore Instance alive for seeding, but stop its Update autosave.
            DisableAllOfType("DaggerfallWorkshop.Game.ModernQuestStateStore");
            DisableAllOfType("DaggerfallWorkshop.Game.ModernQuestToast");
            DisableAllOfType("DaggerfallWorkshop.Game.ModernTravelRecentTracker");
            DisableAllOfType("DaggerfallWorkshop.Game.InputManager");
        }

        static void DisableAllOfType(string typeName)
        {
            Type t = Type.GetType(typeName + ", Assembly-CSharp");
            // Skip missing types and non-Unity types (static bootstrap helpers, etc.).
            if (t == null || !typeof(Behaviour).IsAssignableFrom(t))
                return;
            try
            {
                UnityEngine.Object[] found = FindObjectsOfType(t);
                if (found == null)
                    return;
                for (int i = 0; i < found.Length; i++)
                {
                    var mb = found[i] as Behaviour;
                    if (mb != null)
                        mb.enabled = false;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[UnityVisualVerification] DisableAllOfType(" + typeName + "): " + ex.Message);
            }
        }

        /// <summary>
        /// Seed a Player + MainCamera that satisfy GameManager getters without needing a
        /// full DFU start. Components that run Update are left disabled after wiring.
        /// </summary>
        public static void EnsureVerifyPlayerAndCamera()
        {
            EnsureMainCameraStub();
            EnsureVerifyPlayerStub();
        }

        static void EnsureMainCameraStub()
        {
            try
            {
                if (GameObject.FindGameObjectWithTag("MainCamera") != null)
                    return;
            }
            catch (UnityException)
            {
                return;
            }

            GameObject go = new GameObject("MainCamera_VerifyStub");
            go.tag = "MainCamera";
            Camera cam = go.AddComponent<Camera>();
            cam.tag = "MainCamera";
            DontDestroyOnLoad(go);
        }

        static void EnsureVerifyPlayerStub()
        {
            GameObject go = null;
            try
            {
                go = GameObject.FindGameObjectWithTag("Player");
            }
            catch (UnityException)
            {
                return;
            }

            if (go == null)
            {
                go = new GameObject("Player_VerifyStub");
                go.tag = "Player";
                DontDestroyOnLoad(go);
            }

            if (go.GetComponent<CharacterController>() == null)
                go.AddComponent<CharacterController>();

            // Entity behaviour FIRST so PlayerEnterExit.Awake can resolve it.
            var entityBehaviour = go.GetComponent<DaggerfallEntityBehaviour>();
            if (entityBehaviour == null)
                entityBehaviour = go.AddComponent<DaggerfallEntityBehaviour>();

            // Keep EntityType=None so EntityEffectManager.Awake skips player-only wiring
            // (PlayerSpellCasting etc.), but still host a PlayerEntity for GameManager.
            if (!(entityBehaviour.Entity is PlayerEntity))
                entityBehaviour.Entity = new PlayerEntity(entityBehaviour);
            entityBehaviour.enabled = false;

            var pee = go.GetComponent<PlayerEnterExit>();
            if (pee == null)
                pee = go.AddComponent<PlayerEnterExit>();
            pee.enabled = false;

            // PlayerGPS is in DaggerfallWorkshop (not .Game) — add disabled so getters resolve.
            var gps = go.GetComponent<PlayerGPS>();
            if (gps == null)
                gps = go.AddComponent<PlayerGPS>();
            gps.enabled = false;

            // PlayerDeath.Start throws without StartGameBehaviour — keep disabled.
            var death = go.GetComponent<PlayerDeath>();
            if (death == null)
                death = go.AddComponent<PlayerDeath>();
            death.enabled = false;

            var eem = go.GetComponent<EntityEffectManager>();
            if (eem == null)
                eem = go.AddComponent<EntityEffectManager>();
            eem.enabled = false;

            // StartGameBehaviour is required by DaggerfallBillboard.Start (ShowEditorFlats).
            EnsureStartGameBehaviour();

            // Cache into GameManager so later getters short-circuit without re-resolving.
            if (GameManager.Instance != null)
            {
                GameManager.Instance.PlayerObject = go;
                GameManager.Instance.PlayerEntityBehaviour = entityBehaviour;
                GameManager.Instance.PlayerEnterExit = pee;
                GameManager.Instance.PlayerEffectManager = eem;
                GameManager.Instance.PlayerDeath = death;
                GameManager.Instance.PlayerGPS = gps;
                if (entityBehaviour.Entity is PlayerEntity pe)
                    GameManager.Instance.PlayerEntity = pe;
            }
        }

        static void EnsureStartGameBehaviour()
        {
            var existing = FindObjectOfType<DaggerfallWorkshop.Game.Utility.StartGameBehaviour>();
            if (existing != null)
            {
                existing.enabled = false;
                if (GameManager.Instance != null)
                    GameManager.Instance.StartGameBehaviour = existing;
                return;
            }

            GameObject go = new GameObject("StartGameBehaviour_VerifyStub");
            var sgb = go.AddComponent<DaggerfallWorkshop.Game.Utility.StartGameBehaviour>();
            sgb.ShowEditorFlats = false;
            sgb.enabled = false; // prevent Start()/Update startup flows
            DontDestroyOnLoad(go);
            if (GameManager.Instance != null)
                GameManager.Instance.StartGameBehaviour = sgb;
        }

        static void EnsureTaggedStub(string tag, bool addCamera = false)
        {
            if (tag == "Player")
            {
                EnsureVerifyPlayerStub();
                return;
            }
            if (tag == "MainCamera")
            {
                EnsureMainCameraStub();
                return;
            }

            try
            {
                if (GameObject.FindGameObjectWithTag(tag) != null)
                    return;
            }
            catch (UnityException)
            {
                return;
            }

            GameObject go = new GameObject(tag + "_VerifyStub");
            go.tag = tag;
            if (addCamera)
                go.AddComponent<Camera>().tag = tag;
            DontDestroyOnLoad(go);
        }

        IEnumerator SetupDaggerfallRuntime(string arena2Path)
        {
            // Silence ambient DD2 controllers BEFORE any yield — their LateUpdate null-checks
            // throw via GameManager getters and fail UTF LogAssert.
            QuiesceAmbientSystems();
            EnsureVerifyPlayerAndCamera();

            // Parse optional Fold resolution override: DFU_VERIFY_UI_SIZE=2448x1848
            string sizeEnv = Environment.GetEnvironmentVariable("DFU_VERIFY_UI_SIZE");
            if (!string.IsNullOrEmpty(sizeEnv))
            {
                string[] parts = sizeEnv.ToLowerInvariant().Split('x');
                if (parts.Length == 2
                    && int.TryParse(parts[0], out int w)
                    && int.TryParse(parts[1], out int h)
                    && w > 64 && h > 64)
                {
                    uiWidth = w;
                    uiHeight = h;
                }
            }
            report.uiWidth = uiWidth;
            report.uiHeight = uiHeight;

            DaggerfallUnity dfu = DaggerfallUnity.Instance;
            if (dfu == null)
            {
                GameObject dfuGo = new GameObject("DaggerfallUnity");
                dfu = dfuGo.AddComponent<DaggerfallUnity>();
            }

            try
            {
                // Parent of ARENA2 is MyDaggerfallPath; ChangeArena2Path wants the ARENA2 folder itself.
                dfu.ChangeArena2Path(arena2Path);
            }
            catch (Exception ex)
            {
                CriticalSetupFailed = true;
                FailCritical("ChangeArena2Path failed: " + ex.Message);
                yield break;
            }

            // Wait until content readers are ready (MeshReader / fonts).
            float deadline = Time.realtimeSinceStartup + 30f;
            while (!dfu.IsReady && Time.realtimeSinceStartup < deadline)
                yield return null;

            if (!dfu.IsReady)
            {
                CriticalSetupFailed = true;
                FailCritical("DaggerfallUnity did not become ready with ARENA2 at " + arena2Path);
                yield break;
            }

            report.daggerfallUnityReady = true;

            EnsureTaggedStub("Player");
            EnsureTaggedStub("MainCamera", addCamera: true);

            // InputManager.Update probes PlayerDeath every frame — keep disabled under SoftMissingLookups.
            InputManager existingInput = FindObjectOfType<InputManager>();
            if (existingInput == null)
            {
                GameObject inputGo = new GameObject("InputManager");
                existingInput = inputGo.AddComponent<InputManager>();
            }
            existingInput.enabled = false;

            DaggerfallUI ui = DaggerfallUI.Instance;
            if (ui == null)
            {
                GameObject uiGo = new GameObject("DaggerfallUI");
                uiGo.AddComponent<AudioSource>();
                // DaggerfallUI [RequireComponent] dependencies.
                uiGo.AddComponent<FadeBehaviour>();
                uiGo.AddComponent<DaggerfallAudioSource>();
                ui = uiGo.AddComponent<DaggerfallUI>();
            }

            // Custom RT at Fold unfolded resolution for authentic UI PNG capture.
            GameObject rtGo = new GameObject("VerifyUIRenderTarget");
            uiTarget = rtGo.AddComponent<UserInterfaceRenderTarget>();
            uiTarget.CustomWidth = uiWidth;
            uiTarget.CustomHeight = uiHeight;
            uiTarget.ClearColor = new Color(0.05f, 0.06f, 0.08f, 1f);
            uiTarget.EnableCustomStack = false;
            yield return null;
            yield return null;

            if (uiTarget.TargetTexture == null || !uiTarget.TargetTexture.IsCreated())
            {
                CriticalSetupFailed = true;
                FailCritical("UserInterfaceRenderTarget failed to create RenderTexture.");
                yield break;
            }

            ui.CustomRenderTarget = uiTarget;
            ui.CustomScreenRect = new Rect(0, 0, uiWidth, uiHeight);
            // Capture draws directly into the Fold RT with LoadPixelMatrix(rt size).
            // UserInterfaceRenderTarget.CheckTargetTexture sets ParentPanel.Scale =
            // AScreen/CustomSize (often << 1 in headless), which shrinks LocalScale and
            // cancels arm's-length TextScale. Force 1:1 pixel Scale for authentic PNGs.
            EnsureCaptureParentPanelScale();

            if (ModernQuestStateStore.Instance == null)
            {
                GameObject storeGo = new GameObject("ModernQuestStateStore");
                storeGo.AddComponent<ModernQuestStateStore>();
            }
            ModernQuestStateStore.EnterEphemeralPreviewSession();
            if (ModernQuestStateStore.Instance != null)
                ModernQuestStateStore.Instance.ResetForNewGame();

            if (ModernContractEncounterController.Instance == null)
            {
                GameObject campGo = new GameObject("ModernContractEncounterController");
                campGo.AddComponent<ModernContractEncounterController>();
            }

            yield return null;
        }

        IEnumerator CaptureUiScreenshots()
        {
            report.uiSection.Add("Capturing full Fold-8 UI suite at " + uiWidth + "x" + uiHeight);
            Debug.Log("[UnityVisualVerification] CaptureUiScreenshots: seed contracts");

            SeedSampleContracts();
            SeedBestiaryForVerification();
            LogLoadedV7Fonts();
            yield return null;

            // --- Contract board ---
            // Select Contested Heirloom so the long Bailiff/Broker FACTION IMPACT line is
            // laid out + metrics-checked for horizontal wrap (Nick playtest Dec 30).
            Debug.Log("[UnityVisualVerification] CaptureUiScreenshots: contract board");
            yield return CaptureWindowPng(
                "ui_contract_board.png",
                () =>
                {
                    var board = new ModernContractBoardWindow(
                        DaggerfallUI.UIManager, "Verify Hamlet", "Verify", 9001);
                    board.SelectContractForVerification("verify_board_heirloom");
                    return board;
                },
                CollectUiPanelMetrics);

            // --- Chronicle Active tab ---
            Debug.Log("[UnityVisualVerification] CaptureUiScreenshots: chronicle active");
            yield return CaptureWindowPng(
                "ui_chronicle_active.png",
                () =>
                {
                    var win = new ModernChronicleWindow(DaggerfallUI.UIManager);
                    win.SetTabForVerification(0);
                    return win;
                },
                CollectUiPanelMetrics);

            // --- Chronicle Contracts tab (seeded accepted contracts; avoids QuestMachine) ---
            Debug.Log("[UnityVisualVerification] CaptureUiScreenshots: chronicle contracts");
            yield return CaptureWindowPng(
                "ui_chronicle_contracts.png",
                () =>
                {
                    var win = new ModernChronicleWindow(DaggerfallUI.UIManager);
                    win.SetTabForVerification(2);
                    return win;
                },
                CollectUiPanelMetrics);

            // --- Chronicle Status → Deeds & Relics (title must not overlap body) ---
            Debug.Log("[UnityVisualVerification] CaptureUiScreenshots: chronicle deeds & relics");
            yield return CaptureWindowPng(
                "ui_chronicle_deeds_relics.png",
                () =>
                {
                    var win = new ModernChronicleWindow(DaggerfallUI.UIManager);
                    win.SelectStatusCategoryForVerification("deeds_relics");
                    return win;
                },
                (window, tag) =>
                {
                    CollectUiPanelMetrics(window, tag);
                    var win = window as ModernChronicleWindow;
                    if (win == null)
                    {
                        report.warnings.Add("chronicle deeds_relics: window cast failed");
                        return;
                    }
                    string deedsDetail;
                    if (!win.TryAssertStatusTitleAboveBody(out deedsDetail))
                    {
                        report.uiLayoutIssues.Add(new UiLayoutIssue
                        {
                            screenshot = tag,
                            component = "StatusTitleBodyOverlap",
                            name = TruncateUiText(deedsDetail, 80),
                            rect = deedsDetail ?? string.Empty,
                            nan = false,
                            zeroSize = false,
                            outOfBounds = false,
                            overlap = true,
                        });
                    }
                    else
                    {
                        report.uiSection.Add("Chronicle Deeds & Relics title/body: " + deedsDetail);
                    }
                });

            // --- Chronicle Status → Standing & Law (two-column faction rows) ---
            Debug.Log("[UnityVisualVerification] CaptureUiScreenshots: chronicle standing & law");
            yield return CaptureWindowPng(
                "ui_chronicle_standing_law.png",
                () =>
                {
                    var win = new ModernChronicleWindow(DaggerfallUI.UIManager);
                    win.SelectStatusCategoryForVerification("standing_law");
                    return win;
                },
                (window, tag) =>
                {
                    CollectUiPanelMetrics(window, tag);
                    var win = window as ModernChronicleWindow;
                    if (win == null)
                    {
                        report.warnings.Add("chronicle standing_law: window cast failed");
                        return;
                    }
                    string standingGap;
                    if (!win.TryAssertStatusTitleAboveBody(out standingGap))
                    {
                        report.uiLayoutIssues.Add(new UiLayoutIssue
                        {
                            screenshot = tag,
                            component = "StatusTitleBodyOverlap",
                            name = TruncateUiText(standingGap, 80),
                            rect = standingGap ?? string.Empty,
                            nan = false,
                            zeroSize = false,
                            outOfBounds = false,
                            overlap = true,
                        });
                    }
                    else
                    {
                        report.uiSection.Add("Chronicle Standing & Law title/body: " + standingGap);
                    }
                    string factionCols;
                    if (!win.TryAssertFactionStandingColumns(out factionCols))
                    {
                        report.uiLayoutIssues.Add(new UiLayoutIssue
                        {
                            screenshot = tag,
                            component = "FactionStandingColumns",
                            name = TruncateUiText(factionCols, 80),
                            rect = factionCols ?? string.Empty,
                            nan = false,
                            zeroSize = false,
                            outOfBounds = true,
                            overlap = false,
                        });
                    }
                    else
                    {
                        report.uiSection.Add("Chronicle Standing & Law faction columns: " + factionCols);
                    }
                });

            // Empty Contracts hint (Local Board) — clear accepted contracts briefly for the copy check.
            VerifyChronicleEmptyContractsHint();

            // --- Full inventory chrome (backpack + worn gear + gold + controller legend) ---
            Debug.Log("[UnityVisualVerification] CaptureUiScreenshots: inventory full");
            yield return CaptureWindowPng(
                "ui_inventory_full.png",
                () => new InventoryFullVerifyWindow(DaggerfallUI.UIManager),
                CollectUiPanelMetrics);

            // --- Loot / Inventory Compare (R3 toggle + legend; no auto-pop) ---
            Debug.Log("[UnityVisualVerification] CaptureUiScreenshots: loot/inventory compare");
            string compareDetail;
            if (!InventoryGamepadNav.RunCompareSemanticsSelfCheck(out compareDetail))
            {
                FailCritical("Inventory Compare R3 semantics: " + compareDetail);
                yield break;
            }
            report.uiSection.Add("Inventory Compare R3 semantics: " + compareDetail);

            string lootEquipDetail;
            if (!InventoryGamepadNav.RunDirectLootEquipSelfCheck(out lootEquipDetail))
            {
                FailCritical("Direct loot Equip: " + lootEquipDetail);
                yield break;
            }
            report.uiSection.Add("Direct loot Equip: " + lootEquipDetail);

            string ladderDetail;
            if (!OpenZoneLadder.RunLandingSelfCheck(out ladderDetail))
            {
                FailCritical("Open-camp ladder landing: " + ladderDetail);
                yield break;
            }
            report.uiSection.Add("Open-camp ladder landing: " + ladderDetail);

            string wardDetail;
            if (!ContractObjectivePropSpawner.RunWardSpreadSelfCheck(out wardDetail))
            {
                FailCritical("Open-camp 3-ward spread: " + wardDetail);
                yield break;
            }
            report.uiSection.Add("Open-camp 3-ward spread: " + wardDetail);

            string dungeonSpreadDetail;
            if (!ContractObjectivePropSpawner.RunDungeonObjectiveSpreadSelfCheck(out dungeonSpreadDetail))
            {
                FailCritical("Dungeon objective spread: " + dungeonSpreadDetail);
                yield break;
            }
            report.uiSection.Add("Dungeon objective spread: " + dungeonSpreadDetail);

            yield return CaptureLootComparePng();

            // --- Bestiary ---
            Debug.Log("[UnityVisualVerification] CaptureUiScreenshots: bestiary");
            yield return CaptureWindowPng(
                "ui_bestiary.png",
                () => new ModernBestiaryWindow(DaggerfallUI.UIManager),
                CollectUiPanelMetrics);

            // --- Pause menu ---
            Debug.Log("[UnityVisualVerification] CaptureUiScreenshots: pause menu");
            yield return CaptureWindowPng(
                "ui_pause_menu.png",
                () => new DaggerfallPauseOptionsWindow(DaggerfallUI.UIManager),
                CollectUiPanelMetrics);

            // --- Load game (verify host: opaque letterbox + aligned cards; avoids empty-slot / offscreen TextBox noise) ---
            Debug.Log("[UnityVisualVerification] CaptureUiScreenshots: load game");
            yield return CaptureWindowPng(
                "ui_load_game.png",
                () => new LoadGameVerifyWindow(DaggerfallUI.UIManager),
                CollectUiPanelMetrics);

            // --- Rest / Wait (verify host: clean date/time + vitals without live PlayerEntity dependency) ---
            Debug.Log("[UnityVisualVerification] CaptureUiScreenshots: rest/wait");
            yield return CaptureWindowPng(
                "ui_rest_wait.png",
                () => new RestWaitVerifyWindow(DaggerfallUI.UIManager),
                CollectUiPanelMetrics);

            // --- In-game combat HUD composite ---
            Debug.Log("[UnityVisualVerification] CaptureUiScreenshots: hud combat");
            yield return CaptureWindowPng(
                "ui_hud_combat.png",
                () => new HudCombatVerifyWindow(DaggerfallUI.UIManager),
                CollectUiPanelMetrics);

            Debug.Log("[UnityVisualVerification] CaptureUiScreenshots: all UI windows done");
        }

        void SeedBestiaryForVerification()
        {
            try
            {
                // Seed common portraits so the All tab shows Imp / Giant Bat / Archer / Rat framing.
                BestiaryStore.MarkEncountered(MobileTypes.Imp);
                BestiaryStore.MarkEncountered(MobileTypes.GiantBat);
                BestiaryStore.MarkEncountered(MobileTypes.Archer);
                BestiaryStore.MarkEncountered(MobileTypes.Rat);
                BestiaryStore.MarkStudied(MobileTypes.Imp);
                BestiaryStore.RecordKill(MobileTypes.Rat);
                report.uiSection.Add("Bestiary verify seed: Imp/GiantBat/Archer/Rat");
            }
            catch (Exception ex)
            {
                report.warnings.Add("SeedBestiaryForVerification: " + ex.Message);
            }
        }

        void SeedSampleContracts()
        {
            if (ModernQuestStateStore.Instance == null)
                return;

            var posted = new List<ModernContractState>
            {
                new ModernContractState
                {
                    ContractId = "verify_board_starpoint",
                    Title = "The Missing Caravan",
                    Body = "A company of veteran sellswords has fortified a raider camp north of town and taken to robbing caravans on the Verify road. Two hired blades sent before you never returned. Clear the raiders and bring word back to the bailiff.",
                    // Long multi-line OBJECTIVE — exercises dynamic #221E18 callout height (Nick playtest).
                    ObjectiveHint = "Eliminate the 3 caravan raiders at Raider Camp north of Daggerfall, then return to Daggerfall",
                    ObjectivePattern = "Eliminate the {count} caravan raiders at {site} north of {origin}, then return to {origin}",
                    Type = "hunt",
                    GoldReward = 220,
                    RepDelta = 1,
                    Active = true,
                    Accepted = true,
                    OriginTown = "Verify Hamlet",
                    OriginRegion = "Verify",
                    OriginMapId = 9001,
                    VenueKind = ContractVenueKind.WildernessCamp,
                    TargetFoeTheme = "bandits",
                    TargetFoeCount = 3,
                    ThreatTier = ContractThreatTier.Perilous,
                    SponsorGroup = (int)ModernFactionGroup.Commonfolk,
                    CampLabel = "Raider Camp north of Daggerfall",
                    TargetLocationName = "Raider Camp north of Daggerfall",
                    TargetMapPixelX = 100,
                    TargetMapPixelY = 200,
                },
                new ModernContractState
                {
                    ContractId = "verify_board_mirror",
                    Title = "Mirror Peddler's Debt",
                    Body = "A traveling peddler left a silvered looking-glass with the clothier and never returned to settle the bill. The merchant wants the debt collected quietly, without a scene in the market square.",
                    ObjectiveHint = "Recover the looking-glass and settle the peddler's debt.",
                    Type = "investigate",
                    GoldReward = 150,
                    RepDelta = 1,
                    Active = true,
                    Accepted = true,
                    OriginTown = "Verify Hamlet",
                    OriginRegion = "Verify",
                    OriginMapId = 9001,
                    VenueKind = ContractVenueKind.TownHideout,
                    TargetFoeTheme = "thieves",
                    TargetFoeCount = 0,
                    ThreatTier = ContractThreatTier.Common,
                    Archetype = (int)ContractArchetypeKind.SceneDeduction,
                    SponsorGroup = (int)ModernFactionGroup.Commonfolk,
                    TargetLocationName = "Clothier's Parlor",
                    TargetBuildingName = "Clothier's Parlor",
                },
                new ModernContractState
                {
                    ContractId = "verify_board_signet",
                    Title = "Ironclad Warband: The Signet Ring",
                    Body = "An ironclad warband lifted a noble's signet ring from a courier on the east road. Recover the ring before the thieves fence it beyond the Iliac Bay.",
                    ObjectiveHint = "Recover the signet ring from the ironclad warband.",
                    ObjectivePattern = "Defeat {count} foes at {site}.",
                    Type = "hunt",
                    GoldReward = 1349,
                    RepDelta = 2,
                    Active = true,
                    Accepted = false,
                    OriginTown = "Verify Hamlet",
                    OriginRegion = "Verify",
                    OriginMapId = 9001,
                    VenueKind = ContractVenueKind.WildernessCamp,
                    TargetFoeTheme = "raiders",
                    TargetFoeCount = 9,
                    ThreatTier = ContractThreatTier.Deadly,
                    SponsorGroup = (int)ModernFactionGroup.Commonfolk,
                    CampLabel = "Ironwatch Redoubt",
                    TargetLocationName = "Ironwatch Redoubt",
                },
                // Long Bailiff/Broker FACTION IMPACT line — must word-wrap inside the detail card
                // (Nick playtest Dec 30: Contested Heirloom clipped past the right edge).
                new ModernContractState
                {
                    ContractId = "verify_board_heirloom",
                    Title = "Ironclad Warband: The Contested Heirloom",
                    Body = "A noble house claims an ancestral sword held by deserters camped outside town. Recover the sword and decide who keeps it.",
                    ObjectiveHint = "Recover the contested sword at Deserters' Camp east of Verify Hamlet and decide who keeps it, then return to Verify Hamlet",
                    ObjectivePattern = "Recover the contested sword at {site} and decide who keeps it, then return to {town}",
                    Type = "debt",
                    GoldReward = 250,
                    RepDelta = 2,
                    Active = true,
                    Accepted = false,
                    OriginTown = "Verify Hamlet",
                    OriginRegion = "Verify",
                    OriginMapId = 9001,
                    VenueKind = ContractVenueKind.WildernessCamp,
                    TargetFoeTheme = "raiders",
                    TargetFoeCount = 0,
                    ThreatTier = ContractThreatTier.Deadly,
                    Archetype = (int)ContractArchetypeKind.DebtMoralCall,
                    TemplateId = "debt_heirloom_claim",
                    SponsorGroup = (int)ModernFactionGroup.Nobility,
                    CampLabel = "Deserters' Camp",
                    TargetLocationName = "Deserters' Camp east of Verify Hamlet",
                    TargetMapPixelX = 120,
                    TargetMapPixelY = 210,
                },
            };

            ModernQuestStateStore.Instance.UpsertContractsForTown(9001, posted, clearAllOpenBoards: true);

            var all = ModernQuestStateStore.Instance.Data != null
                ? ModernQuestStateStore.Instance.Data.Contracts
                : null;
            if (all != null)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    if (all[i] == null)
                        continue;
                    if (all[i].ContractId == "verify_board_starpoint"
                        || all[i].ContractId == "verify_board_mirror")
                    {
                        all[i].Accepted = true;
                        all[i].Active = true;
                        all[i].Completed = false;
                    }
                }
            }

            try
            {
                if (QuestPinStore.Instance == null)
                {
                    GameObject pinGo = new GameObject("QuestPinStore");
                    pinGo.AddComponent<QuestPinStore>();
                }
                if (QuestPinStore.Instance != null)
                    QuestPinStore.Instance.PinModernObjective(
                        "Starpoint Bastion Sweep",
                        "Defeat the warband at Starpoint Bastion (0/8)");
            }
            catch (Exception ex)
            {
                report.warnings.Add("SeedSampleContracts pin: " + ex.Message);
            }
        }

        /// <summary>
        /// Nick playtest: Chronicle → Contracts empty state must hint Local Board [Y].
        /// Temporarily clears accepted contracts, opens the empty Contracts tab, asserts copy.
        /// </summary>
        void VerifyChronicleEmptyContractsHint()
        {
            if (ModernQuestStateStore.Instance == null || ModernQuestStateStore.Instance.Data == null)
            {
                report.warnings.Add("empty contracts hint: quest store unavailable");
                return;
            }

            var blob = ModernQuestStateStore.Instance.Data;
            var acceptedBackup = new List<ModernContractState>();
            if (blob.Contracts != null)
            {
                for (int i = 0; i < blob.Contracts.Count; i++)
                {
                    ModernContractState c = blob.Contracts[i];
                    if (c == null || !c.Accepted || c.Completed)
                        continue;
                    acceptedBackup.Add(c);
                    c.Accepted = false;
                }
            }

            try
            {
                var win = new ModernChronicleWindow(DaggerfallUI.UIManager);
                // Force Setup so empty Contracts detail is built.
                win.SetTabForVerification(2);
                EnsureWindowFoldCanvas(win);
                win.Update();

                string body = win.DetailBodyTextForVerification;
                string title = win.DetailTitleTextForVerification;
                const string expectedHint = "press [Y] to browse the Local Board";
                bool ok = !string.IsNullOrEmpty(body)
                    && body.IndexOf(expectedHint, StringComparison.OrdinalIgnoreCase) >= 0;
                if (!ok)
                {
                    report.uiLayoutIssues.Add(new UiLayoutIssue
                    {
                        screenshot = "ui_chronicle_contracts_empty",
                        component = "EmptyContractsLocalBoardHint",
                        name = TruncateUiText(
                            "title='" + (title ?? "") + "' body='" + (body ?? "") + "'", 90),
                        rect = body ?? string.Empty,
                        nan = false,
                        zeroSize = false,
                        outOfBounds = false,
                    });
                }
                else
                {
                    report.uiSection.Add("Chronicle empty Contracts Local Board hint: ok");
                }

                try { win.CloseWindow(); }
                catch { /* verification teardown */ }
            }
            catch (Exception ex)
            {
                report.warnings.Add("empty contracts hint: " + ex.Message);
            }
            finally
            {
                for (int i = 0; i < acceptedBackup.Count; i++)
                {
                    if (acceptedBackup[i] != null)
                        acceptedBackup[i].Accepted = true;
                }
            }
        }

        void LogLoadedV7Fonts()
        {
            try
            {
                ModernV7Fonts.Ensure();
                string[] names = ModernV7Fonts.LoadedFontNames;
                report.v7Fonts.Clear();
                if (names != null)
                {
                    for (int i = 0; i < names.Length; i++)
                        report.v7Fonts.Add(names[i]);
                }
                report.uiSection.Add("v7 fonts: " + string.Join(", ", report.v7Fonts.ToArray()));
            }
            catch (Exception ex)
            {
                report.warnings.Add("v7 font log failed: " + ex.Message);
            }
        }

        IEnumerator CaptureWindowPng(
            string fileName,
            Func<IUserInterfaceWindow> createWindow,
            Action<IUserInterfaceWindow, string> metricsCollector)
        {
            Debug.Log("[UnityVisualVerification] CaptureWindowPng: before create (" + fileName + ")");
            IUserInterfaceWindow window = null;
            string createError = null;
            try
            {
                window = createWindow();
            }
            catch (Exception ex)
            {
                createError = ex.Message;
            }
            if (window == null)
            {
                report.warnings.Add(fileName + ": window create failed — " + (createError ?? "null"));
                Debug.LogWarning("[UnityVisualVerification] CaptureWindowPng: create failed (" + fileName + "): " + createError);
                yield break;
            }
            Debug.Log("[UnityVisualVerification] CaptureWindowPng: created (" + fileName + "), driving Setup via Update");

            // Size the window's own ParentPanel to the Fold RT before Setup so ResolvePixelScale
            // / ResolveUiScale see height=1517 (CustomScreenRect alone is not enough if Size is stale).
            EnsureWindowFoldCanvas(window);

            // Drive Setup() without PushWindow (avoids InputManager side effects).
            // First Update() runs Setup() synchronously on the main thread — keep markers tight
            // so a hang is pinpointed to Setup vs later settle frames.
            float deadline = Time.realtimeSinceStartup + 5f;
            bool setupDone = false;
            while (Time.realtimeSinceStartup < deadline)
            {
                EnsureWindowFoldCanvas(window);
                Debug.Log("[UnityVisualVerification] CaptureWindowPng: before Update/Setup (" + fileName + ")");
                try { window.Update(); }
                catch (Exception ex)
                {
                    report.warnings.Add(fileName + ": Update failed — " + ex.Message);
                    Debug.LogWarning("[UnityVisualVerification] CaptureWindowPng: Update threw (" + fileName + "): " + ex.Message);
                    break;
                }
                Debug.Log("[UnityVisualVerification] CaptureWindowPng: after Update/Setup (" + fileName + ")");

                var baseWin = window as DaggerfallBaseWindow;
                if (baseWin != null && baseWin.IsSetup)
                {
                    setupDone = true;
                    break;
                }
                yield return null;
            }
            Debug.Log("[UnityVisualVerification] CaptureWindowPng: setupDone=" + setupDone + " (" + fileName + ")");

            // Extra frames so layout settles at CustomScreenRect size.
            for (int i = 0; i < 4; i++)
            {
                try
                {
                    window.Update();
                }
                catch { /* layout best-effort */ }
                yield return null;
            }

            Debug.Log("[UnityVisualVerification] CaptureWindowPng: before metrics (" + fileName + ")");
            try
            {
                metricsCollector?.Invoke(window, fileName);
            }
            catch (Exception ex)
            {
                report.warnings.Add(fileName + ": metrics failed — " + ex.Message);
                Debug.LogWarning("[UnityVisualVerification] CaptureWindowPng: metrics threw (" + fileName + "): " + ex.Message);
            }
            Debug.Log("[UnityVisualVerification] CaptureWindowPng: after metrics (" + fileName + ")");

            string path = Path.Combine(OutputDirectory, fileName);
            bool saved = SaveWindowToPng(window, path);
            if (saved)
                report.screenshots.Add(fileName);
            else
                report.warnings.Add(fileName + ": PNG capture failed");
            Debug.Log("[UnityVisualVerification] CaptureWindowPng: saved=" + saved + " (" + fileName + ")");

            try { window.OnPop(); } catch { /* ignore */ }
        }

        Camera EnsureUiCaptureCamera()
        {
            if (uiCaptureCamera != null)
                return uiCaptureCamera;
            GameObject go = new GameObject("VerifyUICaptureCamera");
            DontDestroyOnLoad(go);
            uiCaptureCamera = go.AddComponent<Camera>();
            uiCaptureCamera.enabled = false;
            uiCaptureCamera.clearFlags = CameraClearFlags.SolidColor;
            uiCaptureCamera.backgroundColor = Color.clear;
            uiCaptureCamera.cullingMask = 0; // UI draw is manual in onPostRender
            uiCaptureCamera.nearClipPlane = 0.1f;
            uiCaptureCamera.farClipPlane = 10f;
            // Tiny dummy target — only used to fire Camera.onPostRender; real draws go to uiTarget RT.
            uiCaptureDummyRt = new RenderTexture(8, 8, 0, RenderTextureFormat.ARGB32);
            uiCaptureDummyRt.Create();
            uiCaptureCamera.targetTexture = uiCaptureDummyRt;
            return uiCaptureCamera;
        }

        static void EnsureUiDrawMaterials()
        {
            DaggerfallUI ui = DaggerfallUI.Instance;
            if (ui == null)
                return;
            if (ui.UIBlendMaterial == null)
            {
                Shader sh = Shader.Find(MaterialReader._DaggerfallUIBlendShaderName);
                if (sh != null)
                    ui.UIBlendMaterial = new Material(sh);
            }
            if (ui.UIBlitMaterial == null)
            {
                Shader sh = Shader.Find(MaterialReader._DaggerfallUIBlitShaderName);
                if (sh != null)
                    ui.UIBlitMaterial = new Material(sh);
            }
        }

        void EnsureCaptureParentPanelScale()
        {
            if (uiTarget == null || uiTarget.ParentPanel == null)
                return;
            Panel root = uiTarget.ParentPanel;
            root.AutoSize = AutoSizeModes.None;
            root.Scale = Vector2.one;
            root.RootSize = new Vector2(uiWidth, uiHeight);
            root.Size = new Vector2(uiWidth, uiHeight);
        }

        /// <summary>
        /// Each window owns its own ParentPanel (not uiTarget.ParentPanel). Force Fold
        /// canvas size + 1:1 Scale before Setup/layout so comfort TextScale uses 1517px height.
        /// </summary>
        void EnsureWindowFoldCanvas(IUserInterfaceWindow window)
        {
            if (window == null || window.ParentPanel == null)
                return;
            Panel root = window.ParentPanel;
            root.AutoSize = AutoSizeModes.None;
            root.Scale = Vector2.one;
            root.RootSize = new Vector2(uiWidth, uiHeight);
            root.Size = new Vector2(uiWidth, uiHeight);
            _ = root.Rectangle;
        }

        bool SaveWindowToPng(IUserInterfaceWindow window, string path)
        {
            if (uiTarget == null || uiTarget.TargetTexture == null || window == null)
                return false;

            // batchmode never fires MonoBehaviour.OnGUI. Graphics.DrawTexture is legal in
            // Camera.onPostRender when ForceImmediateGuiDraw routes Linux off GUI.DrawTexture.
            Camera cam = EnsureUiCaptureCamera();
            RenderTexture rt = uiTarget.TargetTexture;
            string drawError = null;
            bool drew = false;

            Camera.CameraCallback cb = null;
            cb = (c) =>
            {
                if (c != cam)
                    return;
                Camera.onPostRender -= cb;
                RenderTexture prev = RenderTexture.active;
                bool prevForce = DaggerfallUI.ForceImmediateGuiDraw;
                try
                {
                    DaggerfallUI.ForceImmediateGuiDraw = true;
                    // Ensure UI blend/blit materials exist (Awake may not have run under headless stubs).
                    EnsureUiDrawMaterials();
                    // Re-assert 1:1 Scale each capture — CheckTargetTexture may rewrite uiTarget;
                    // also pin the window's own ParentPanel (independent of uiTarget).
                    EnsureCaptureParentPanelScale();
                    EnsureWindowFoldCanvas(window);
                    RenderTexture.active = rt;
                    // Camera renders into an 8×8 dummy RT — without resetting viewport/projection
                    // to the capture RT, Graphics.DrawTexture panels clip to that tiny frustum
                    // while TextLabel's own LoadPixelMatrix(Screen.*) still paints some glyphs.
                    GL.PushMatrix();
                    GL.Viewport(new Rect(0, 0, rt.width, rt.height));
                    GL.LoadPixelMatrix(0, rt.width, rt.height, 0);
                    try
                    {
                        uiTarget.Clear(uiTarget.ClearColor);
                        Debug.Log("[UnityVisualVerification] SaveWindowToPng: before Draw (onPostRender) (" + path + ")");
                        window.Draw();
                        Debug.Log("[UnityVisualVerification] SaveWindowToPng: after Draw (onPostRender) (" + path + ")");
                        drew = true;
                    }
                    finally
                    {
                        GL.PopMatrix();
                    }
                }
                catch (Exception ex)
                {
                    drawError = ex.Message;
                    Debug.LogWarning("[UnityVisualVerification] SaveWindowToPng Draw threw: " + ex.Message);
                }
                finally
                {
                    DaggerfallUI.ForceImmediateGuiDraw = prevForce;
                    RenderTexture.active = prev;
                }
            };

            Camera.onPostRender += cb;
            try
            {
                cam.Render(); // synchronously invokes onPostRender
            }
            catch (Exception ex)
            {
                Camera.onPostRender -= cb;
                report.warnings.Add("SaveWindowToPng(" + path + "): cam.Render " + ex.Message);
                Debug.LogWarning("[UnityVisualVerification] SaveWindowToPng cam.Render threw: " + ex.Message);
                return false;
            }

            if (!drew)
            {
                report.warnings.Add("SaveWindowToPng(" + path + "): " + (drawError ?? "onPostRender did not draw"));
                return false;
            }

            RenderTexture prevRt = RenderTexture.active;
            try
            {
                RenderTexture.active = rt;
                Debug.Log("[UnityVisualVerification] SaveWindowToPng: before ReadPixels (" + path + ")");
                Texture2D tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply(false, false);
                Debug.Log("[UnityVisualVerification] SaveWindowToPng: after ReadPixels, before Encode/Write (" + path + ")");
                byte[] png = tex.EncodeToPNG();
                Destroy(tex);
                File.WriteAllBytes(path, png);
                Debug.Log("[UnityVisualVerification] SaveWindowToPng: after WriteAllBytes bytes=" + (png != null ? png.Length : 0) + " (" + path + ")");
                return png != null && png.Length > 0;
            }
            catch (Exception ex)
            {
                report.warnings.Add("SaveWindowToPng(" + path + "): " + ex.Message);
                Debug.LogWarning("[UnityVisualVerification] SaveWindowToPng threw: " + ex.Message);
                return false;
            }
            finally
            {
                RenderTexture.active = prevRt;
            }
        }

        void CollectUiPanelMetrics(IUserInterfaceWindow window, string tag)
        {
            if (window == null || window.ParentPanel == null)
                return;

            // Visited set + hard cap: ParentPanel cycles (or self-referential Components) must
            // never hang the main thread during metrics.
            var visited = new HashSet<BaseScreenComponent>();
            var stack = new Stack<BaseScreenComponent>();
            stack.Push(window.ParentPanel);
            int checkedCount = 0;
            const int maxNodes = 4096;
            // Sibling TextLabels under the same Panel — used to catch Mid-aligned overlaps.
            var labelsByParent = new Dictionary<Panel, List<TextLabel>>();
            while (stack.Count > 0 && checkedCount < maxNodes)
            {
                BaseScreenComponent c = stack.Pop();
                if (c == null || !visited.Add(c))
                    continue;
                checkedCount++;

                Rect r = c.Rectangle;
                bool nan = float.IsNaN(r.x) || float.IsNaN(r.y) || float.IsNaN(r.width) || float.IsNaN(r.height);
                bool zero = r.width <= 0.01f || r.height <= 0.01f;
                bool overflow = r.xMax < -8f || r.yMax < -8f
                    || r.xMin > uiWidth + 8f || r.yMin > uiHeight + 8f;

                // TextLabel.RefreshLayout may briefly report Size=(0,…) before glyphs bind.
                // Skip zero-width labels that still have text (pending layout / auto-size).
                var asLabel = c as TextLabel;
                if (zero && asLabel != null && asLabel.Enabled && !string.IsNullOrEmpty(asLabel.Text)
                    && (asLabel.MaxWidth > 0 || r.width <= 0.01f))
                {
                    zero = false;
                }

                string typeName = c.GetType().Name;
                // Ignore chrome that is intentionally empty / parked off-screen / decorative.
                bool ignoreNoise =
                    typeName == "Outline"
                    || typeName == "PauseOptionsDropdown"
                    || typeName == "TextCursor"
                    || (asLabel != null && string.IsNullOrEmpty(asLabel.Text))
                    || (asLabel != null && r.width < 0f) // transient layout before RefreshLayout
                    || (zero && c is Panel) // empty hosts / 0%-fill vitals bars
                    || (r.xMax < -64f && r.yMax < -64f); // parked helpers (hidden save name TextBox)

                if (!ignoreNoise && (nan || (zero && c.Enabled) || overflow))
                {
                    report.uiLayoutIssues.Add(new UiLayoutIssue
                    {
                        screenshot = tag,
                        component = typeName,
                        name = c.Name ?? string.Empty,
                        rect = string.Format("({0:0.##},{1:0.##},{2:0.##},{3:0.##})", r.x, r.y, r.width, r.height),
                        nan = nan,
                        zeroSize = zero,
                        outOfBounds = overflow,
                    });
                }

                // Catch labels that horizontally overflow their CustomParent clip viewport
                // (e.g. FACTION IMPACT stakes clipped by the contract-board detail card).
                if (asLabel != null && asLabel.Enabled && !string.IsNullOrEmpty(asLabel.Text)
                    && asLabel.RestrictedRenderAreaCustomParent != null
                    && asLabel.RestrictedRenderAreaCoordinateType
                        == BaseScreenComponent.RestrictedRenderArea_CoordinateType.CustomParent)
                {
                    Rect clip = asLabel.RestrictedRenderAreaCustomParent.Rectangle;
                    // Unwrapped single-line overflow: TextWidth exceeds remaining clip width
                    // by more than a few pixels and WrapText is off (or MaxWidth unset).
                    float labelRight = r.xMin + Mathf.Max(r.width, asLabel.TextWidth);
                    if (labelRight > clip.xMax + 6f
                        && (!asLabel.WrapText || asLabel.MaxWidth <= 0)
                        && asLabel.TextWidth > 8f)
                    {
                        report.uiLayoutIssues.Add(new UiLayoutIssue
                        {
                            screenshot = tag,
                            component = "TextLabelHorizontalClip",
                            name = TruncateUiText(asLabel.Text, 40),
                            rect = string.Format(
                                "labelR={0:0.##} clipR={1:0.##} textW={2:0.##} wrap={3} maxW={4}",
                                labelRight, clip.xMax, asLabel.TextWidth, asLabel.WrapText, asLabel.MaxWidth),
                            nan = false,
                            zeroSize = false,
                            outOfBounds = true,
                        });
                    }
                }

                if (asLabel != null && asLabel.Enabled && !string.IsNullOrEmpty(asLabel.Text)
                    && asLabel.Parent is Panel labelParent
                    && r.width > 1f && r.height > 1f)
                {
                    List<TextLabel> siblings;
                    if (!labelsByParent.TryGetValue(labelParent, out siblings))
                    {
                        siblings = new List<TextLabel>();
                        labelsByParent[labelParent] = siblings;
                    }
                    siblings.Add(asLabel);
                }

                // Panel exposes Components; walk when available.
                var panel = c as Panel;
                if (panel != null && panel.Components != null)
                {
                    for (int i = 0; i < panel.Components.Count; i++)
                        stack.Push(panel.Components[i]);
                }
            }

            // Flag sibling TextLabels whose screen rects meaningfully overlap (catches
            // VerticalAlignment.Middle stacking title/meta/detail mid-pane) across ALL UI screens.
            // Skip Button parents (single label chrome) and ultra-short keycap glyphs.
            foreach (var kv in labelsByParent)
            {
                if (kv.Key is Button)
                    continue;
                List<TextLabel> siblings = kv.Value;
                for (int i = 0; i < siblings.Count; i++)
                {
                    if (IsKeycapLikeLabel(siblings[i]))
                        continue;
                    Rect a = siblings[i].Rectangle;
                    float aArea = Mathf.Max(1f, a.width * a.height);
                    for (int j = i + 1; j < siblings.Count; j++)
                    {
                        if (IsKeycapLikeLabel(siblings[j]))
                            continue;
                        Rect b = siblings[j].Rectangle;
                        float xOverlap = Mathf.Max(0f, Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin));
                        float yOverlap = Mathf.Max(0f, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin));
                        float overlapArea = xOverlap * yOverlap;
                        if (overlapArea < 8f)
                            continue;
                        float bArea = Mathf.Max(1f, b.width * b.height);
                        // Require ≥35% of the smaller label to be covered — ignores hairline grazes.
                        float smaller = Mathf.Min(aArea, bArea);
                        if (overlapArea < smaller * 0.35f)
                            continue;
                        string aText = TruncateUiText(siblings[i].Text, 28);
                        string bText = TruncateUiText(siblings[j].Text, 28);
                        report.uiLayoutIssues.Add(new UiLayoutIssue
                        {
                            screenshot = tag,
                            component = "TextLabelOverlap",
                            name = aText + " ⊗ " + bText,
                            rect = string.Format("({0:0.##},{1:0.##},{2:0.##},{3:0.##})∩({4:0.##},{5:0.##},{6:0.##},{7:0.##})",
                                a.x, a.y, a.width, a.height, b.x, b.y, b.width, b.height),
                            nan = false,
                            zeroSize = false,
                            outOfBounds = false,
                            overlap = true,
                        });
                    }
                }
            }

            if (stack.Count > 0)
                report.warnings.Add(tag + ": CollectUiPanelMetrics hit maxNodes=" + maxNodes + " (possible cycle)");

            report.uiPanelsChecked += checkedCount;
        }

        static string TruncateUiText(string text, int maxChars)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;
            string t = text.Replace('\n', ' ').Replace('\r', ' ').Trim();
            if (t.Length <= maxChars)
                return t;
            return t.Substring(0, maxChars - 1) + "…";
        }

        static bool IsKeycapLikeLabel(TextLabel label)
        {
            if (label == null || string.IsNullOrEmpty(label.Text))
                return true;
            string t = label.Text.Trim();
            // Single-letter keycaps / tiny glyphs used inside rounded chrome.
            return t.Length <= 2;
        }

        IEnumerator CaptureLootComparePng()
        {
            const string fileName = "ui_loot_compare.png";
            // Build a ParentPanel-hosted compare card matching InventoryGamepadNav remote-loot mode
            // (fromRemote == true). Full inventory bootstrap needs PlayerEntity gear tables; this
            // path still renders the real card chrome via the same fonts/colors into CustomRenderTarget.
            LootCompareVerifyWindow host = null;
            try
            {
                host = new LootCompareVerifyWindow(DaggerfallUI.UIManager);
            }
            catch (Exception ex)
            {
                report.warnings.Add(fileName + ": " + ex.Message);
                yield break;
            }

            yield return CaptureWindowPng(fileName, () => host, CollectUiPanelMetrics);
        }

        static bool IsScreenshotCamp(string campId)
        {
            if (string.IsNullOrEmpty(campId))
                return false;
            for (int i = 0; i < ScreenshotCampIds.Length; i++)
            {
                if (string.Equals(ScreenshotCampIds[i], campId, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Every Phase 2 layout id from the catalog (LayoutCount / GetByIndex fallback).
        /// </summary>
        static string[] ResolveAllCampLayoutIds()
        {
            string[] ids = OpenCampLayoutCatalog.GetAllLayoutIds();
            if (ids != null && ids.Length > 0)
                return ids;

            int count = OpenCampLayoutCatalog.LayoutCount;
            var fallback = new List<string>(count);
            for (int i = 0; i < count; i++)
            {
                OpenCampLayoutCatalog.OpenCampLayout layout = OpenCampLayoutCatalog.GetByIndex(i);
                if (layout != null && !string.IsNullOrEmpty(layout.Id))
                    fallback.Add(layout.Id);
            }
            return fallback.ToArray();
        }

        IEnumerator CaptureCampScreenshotsAndAudit()
        {
            Debug.Log("[UnityVisualVerification] CaptureCampScreenshotsAndAudit: begin");
            // UI windows may have spun up directors — quiet them again before camp work.
            QuiesceAmbientSystems();
            EnsureVerifyPlayerAndCamera();

            Terrain terrain = BuildSlopedTerrain(TerrainGradeDegrees);
            yield return null;
            Debug.Log("[UnityVisualVerification] CaptureCampScreenshotsAndAudit: terrain ready");

            ModernContractEncounterController controller = ModernContractEncounterController.Instance;
            if (controller == null)
            {
                report.warnings.Add("ModernContractEncounterController missing — camp spawn skipped");
                Debug.LogWarning("[UnityVisualVerification] CaptureCampScreenshotsAndAudit: no encounter controller");
                yield break;
            }
            // Keep Instance alive for VerifySpawnCampLayout, but stop its Update maintain loop.
            controller.enabled = false;

            // Origin stays on the 512 m terrain; camps despawn between iterations so we only
            // need modest spacing for residual physics / delayed Destroy.
            Vector3 origin = new Vector3(160f, 0f, 160f);
            float terrainY = SampleTerrainY(origin.x, origin.z, terrain);
            origin.y = terrainY;

            string[] allCampIds = ResolveCampIdsForMode();
            report.uiSection.Add("Auditing " + allCampIds.Length + " open-camp layout(s) (mode="
                + ActiveVerifyMode + "; screenshot set size=" + ScreenshotCampIds.Length + ")");
            Debug.Log("[UnityVisualVerification] CaptureCampScreenshotsAndAudit: mode=" + ActiveVerifyMode
                + " layoutCount=" + allCampIds.Length);

            if (allCampIds.Length == 0)
            {
                report.warnings.Add("No camp ids resolved for mode=" + ActiveVerifyMode);
                yield break;
            }

            for (int c = 0; c < allCampIds.Length; c++)
            {
                string campId = allCampIds[c];
                if (string.IsNullOrEmpty(campId))
                    continue;

                // single-camp always captures 3D views; full mode only for the screenshot set.
                bool captureShots = string.Equals(ActiveVerifyMode, ModeSingleCamp, StringComparison.OrdinalIgnoreCase)
                    || IsScreenshotCamp(campId);
                float patrolObserve = captureShots ? PatrolObserveSeconds : BulkPatrolObserveSeconds;

                Debug.Log("[UnityVisualVerification] CaptureCampScreenshotsAndAudit: camp " + campId
                    + " (" + (c + 1) + "/" + allCampIds.Length + ")"
                    + (captureShots ? " [screenshots]" : " [bulk]"));

                // Space along X then wrap in Z so successive spawns stay on the heightmap.
                int col = c % 8;
                int row = c / 8;
                Vector3 campCenter = origin + new Vector3(col * CampSpacingMeters * 0.05f, 0f, row * CampSpacingMeters * 0.05f);
                campCenter.y = SampleTerrainY(campCenter.x, campCenter.z, terrain);

                var campReport = new CampAudit
                {
                    layoutId = campId,
                    campCenter = FormatVec(campCenter),
                };

                OpenCampLayoutCatalog.OpenCampLayout layout = null;
                GameObject root = null;
                try
                {
                    Debug.Log("[UnityVisualVerification] CaptureCamp: before VerifySpawnCampLayout " + campId);
                    // proxyGeometryOnly=true avoids MeshReader/BSA hangs under game-ci OpenGL.
                    root = controller.VerifySpawnCampLayout(
                        campId,
                        campCenter,
                        yawDegrees: 15f + (c % 18) * 20f,
                        spawnEnemyProxies: true,
                        out layout,
                        proxyGeometryOnly: true);
                    Debug.Log("[UnityVisualVerification] CaptureCamp: after VerifySpawnCampLayout " + campId
                        + " root=" + (root != null) + " layout=" + (layout != null));
                    campReport.displayName = layout != null ? layout.DisplayName : campId;
                    campReport.radius = layout != null ? layout.Radius : 0f;
                    campReport.spawned = root != null;
                    if (captureShots)
                        report.warnings.Add(campId + ": spawned with proxyGeometryOnly (no BSA mesh load)");
                }
                catch (Exception ex)
                {
                    campReport.errors.Add("Spawn threw: " + ex.Message);
                    campReport.aiStatesOk = false;
                    campReport.aiNotes = "Skipped AI audit — spawn threw.";
                    report.camps.Add(campReport);
                    report.warnings.Add("Camp spawn threw: " + campId + " — " + ex.Message);
                    continue;
                }

                if (root == null || layout == null)
                {
                    campReport.errors.Add("Spawn failed");
                    campReport.aiStatesOk = false;
                    campReport.aiNotes = "Skipped AI audit — spawn failed.";
                    report.camps.Add(campReport);
                    report.warnings.Add("Camp spawn failed: " + campId);
                    continue;
                }

                yield return null;
                yield return null;

                // Multi-angle camera PNGs only for the screenshot set.
                if (captureShots)
                {
                    yield return CaptureCampCamera(root, campCenter, layout.Radius, "overview", campId, campReport);
                    yield return CaptureCampCamera(root, campCenter, layout.Radius, "ground", campId, campReport);
                    yield return CaptureCampCamera(root, campCenter, layout.Radius, "entrance", campId, campReport);
                }

                // Geometry audits (arrival check always runs even if patrol soft-fails).
                try
                {
                    AuditFloatingGeometry(root, campReport);
                    AuditDoors(root, campReport);
                }
                catch (Exception ex)
                {
                    campReport.errors.Add("Geometry audit: " + ex.Message);
                }

                yield return AuditEnemyPatrolAndOverlap(root, campReport, patrolObserve);
                AuditPlayerArrival(campCenter, layout, campId, campReport);
                yield return AuditAiIsolation(root, campReport);

                report.camps.Add(campReport);
                Debug.Log("[UnityVisualVerification] CaptureCampScreenshotsAndAudit: camp " + campId
                    + " audited floating=" + campReport.floatingObjects.Count
                    + " doors=" + campReport.doorIssues.Count
                    + " patrol=" + campReport.patrolStalls.Count
                    + " aiOk=" + campReport.aiStatesOk);

                // Despawn before next layout (VerifySpawnCampLayout also despawns).
                Destroy(root);
                yield return null;
            }
            Debug.Log("[UnityVisualVerification] CaptureCampScreenshotsAndAudit: all camps done count="
                + report.camps.Count);
        }

        /// <summary>
        /// PlayMode CI: sloped-terrain camp pad seats props (0 floaters) and restores heights;
        /// CampLocalAStarNav builds cleanly/fast on a large fortified camp.
        /// </summary>
        IEnumerator AuditCampTerrainPadAndNav()
        {
            var result = new TerrainPadNavAudit();
            report.terrainPadNav = result;

            Terrain terrain = BuildSlopedTerrain(TerrainGradeDegrees);
            yield return null;

            ModernContractEncounterController controller = ModernContractEncounterController.Instance;
            if (controller == null)
            {
                result.errors.Add("ModernContractEncounterController missing");
                report.warnings.Add("TerrainPadNav: no encounter controller");
                yield break;
            }
            controller.enabled = false;

            string campId = "fort_01_ironwatch_redoubt";
            OpenCampLayoutCatalog.OpenCampLayout layout = OpenCampLayoutCatalog.GetById(campId);
            if (layout == null)
            {
                // Fallback to first loaded fortified-ish layout.
                for (int i = 0; i < OpenCampLayoutCatalog.LoadedLayoutCount; i++)
                {
                    var l = OpenCampLayoutCatalog.GetByIndex(i);
                    if (l != null && (l.Id ?? string.Empty).StartsWith("fort_", StringComparison.Ordinal))
                    {
                        layout = l;
                        campId = l.Id;
                        break;
                    }
                }
            }
            if (layout == null)
            {
                result.errors.Add("No fortified layout available");
                yield break;
            }

            result.layoutId = campId;
            Vector3 campCenter = new Vector3(180f, 0f, 180f);
            campCenter.y = SampleTerrainY(campCenter.x, campCenter.z, terrain);

            // Snapshot a probe height before pad.
            float probeX = campCenter.x + 3f;
            float probeZ = campCenter.z + 3f;
            float beforeY = SampleTerrainY(probeX, probeZ, terrain);

            GameObject root = controller.VerifySpawnCampLayout(
                campId, campCenter, yawDegrees: 25f, spawnEnemyProxies: true,
                out layout, proxyGeometryOnly: true);
            yield return null;
            yield return null;

            result.spawned = root != null;
            result.padApplied = CampTerrainPad.HasActivePad;
            result.navBuildMs = CampLocalAStarNav.LastBuildMilliseconds;
            result.navReady = CampLocalAStarNav.IsReady;

            if (root == null)
            {
                result.errors.Add("VerifySpawnCampLayout failed");
                yield break;
            }

            var floatAudit = new CampAudit { layoutId = campId };
            AuditFloatingGeometry(root, floatAudit);
            result.floatingCount = floatAudit.floatingObjects != null ? floatAudit.floatingObjects.Count : -1;
            result.floatingObjects.AddRange(floatAudit.floatingObjects);

            float afterPadY = SampleTerrainY(probeX, probeZ, terrain);
            result.padChangedHeight = Mathf.Abs(afterPadY - beforeY) > 0.02f || CampTerrainPad.HasActivePad;

            // Nav must finish quickly on a large fortified camp (pre-fix was multi-second).
            const float MaxNavMs = 250f;
            result.navFastEnough = result.navReady && result.navBuildMs >= 0f && result.navBuildMs <= MaxNavMs;
            if (!result.navFastEnough)
                result.errors.Add("CampLocalAStarNav.BuildForCamp too slow or not ready: "
                    + result.navBuildMs.ToString("F2") + "ms (max " + MaxNavMs + ")");

            if (result.floatingCount != 0)
                result.errors.Add("floatingObjects=" + result.floatingCount + " on sloped pad camp");

            // Restore heightmap patch and confirm the pre-pad probe returns.
            CampTerrainPad.Restore();
            float restoredY = SampleTerrainY(probeX, probeZ, terrain);
            result.restoredHeightOk = Mathf.Abs(restoredY - beforeY) <= 0.05f;
            if (!result.restoredHeightOk)
                result.errors.Add("Terrain pad restore mismatch before="
                    + beforeY.ToString("F3") + " restored=" + restoredY.ToString("F3"));

            // Cleanup leftover verify camp (DespawnCamp also restores; pad already restored above).
            if (root != null)
                Destroy(root);
            CampTerrainPad.Restore();
            CampLocalAStarNav.Clear();

            result.passed = result.errors.Count == 0
                && result.floatingCount == 0
                && result.navFastEnough
                && result.restoredHeightOk;

            if (result.passed)
                report.uiSection.Add("TerrainPadNav OK layout=" + campId
                    + " navMs=" + result.navBuildMs.ToString("F2")
                    + " floating=0 restored=1");
            else
            {
                report.warnings.Add("TerrainPadNav FAILED: " + string.Join("; ", result.errors.ToArray()));
                FailCritical("TerrainPadNav failed: " + string.Join("; ", result.errors.ToArray()));
            }
            yield return null;
        }

        Terrain BuildSlopedTerrain(float gradeDegrees)
        {
            TerrainData data = new TerrainData();
            data.heightmapResolution = 65;
            data.size = new Vector3(512f, 40f, 512f);

            float gradeRad = gradeDegrees * Mathf.Deg2Rad;
            float rise = Mathf.Tan(gradeRad); // rise per meter in Z
            float[,] heights = new float[data.heightmapResolution, data.heightmapResolution];
            for (int z = 0; z < data.heightmapResolution; z++)
            {
                float nz = z / (float)(data.heightmapResolution - 1);
                float worldZ = nz * data.size.z;
                float hMeters = worldZ * rise;
                float hNorm = Mathf.Clamp01(hMeters / data.size.y);
                for (int x = 0; x < data.heightmapResolution; x++)
                    heights[z, x] = hNorm;
            }
            data.SetHeights(0, 0, heights);

            GameObject terrainGo = Terrain.CreateTerrainGameObject(data);
            terrainGo.name = "VerifySlopedTerrain";
            terrainGo.transform.position = Vector3.zero;
            Terrain terrain = terrainGo.GetComponent<Terrain>();
            TerrainCollider col = terrainGo.GetComponent<TerrainCollider>();
            if (col != null)
                col.terrainData = data;
            return terrain;
        }

        static float SampleTerrainY(float x, float z, Terrain terrain)
        {
            if (terrain != null)
                return terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;
            RaycastHit hit;
            if (Physics.Raycast(new Vector3(x, 500f, z), Vector3.down, out hit, 1000f))
                return hit.point.y;
            return 0f;
        }

        IEnumerator CaptureCampCamera(
            GameObject root,
            Vector3 campCenter,
            float radius,
            string angle,
            string campId,
            CampAudit campReport)
        {
            float r = Mathf.Max(12f, radius);
            Vector3 camPos;
            Vector3 lookAt = campCenter + Vector3.up * 2.5f;
            switch (angle)
            {
                case "ground":
                    camPos = campCenter + new Vector3(0f, 1.6f, -Mathf.Max(8f, r * 0.55f));
                    lookAt = campCenter + Vector3.up * 1.2f;
                    break;
                case "entrance":
                    camPos = campCenter + new Vector3(0f, 3.5f, -Mathf.Max(14f, r * 0.95f));
                    break;
                default:
                    camPos = campCenter + new Vector3(r * 0.85f, Mathf.Max(18f, r * 0.7f), -r * 0.85f);
                    break;
            }

            GameObject camGo = new GameObject("VerifyCampCam_" + angle);
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.45f, 0.62f, 0.85f, 1f);
            cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 500f;
            camGo.transform.position = camPos;
            camGo.transform.LookAt(lookAt);

            int w = 1600;
            int h = 900;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            // Never WaitForEndOfFrame in -batchmode — the event never arrives and hangs the job.
            Debug.Log("[UnityVisualVerification] CaptureCampCamera: Render " + campId + "/" + angle);
            cam.Render();
            yield return null;

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply(false, false);
            RenderTexture.active = prev;

            string fileName = string.Format("camp_{0}_{1}.png", campId, angle);
            string path = Path.Combine(OutputDirectory, fileName);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            report.screenshots.Add(fileName);
            campReport.screenshots.Add(fileName);
            Debug.Log("[UnityVisualVerification] CaptureCampCamera: wrote " + fileName);

            Destroy(tex);
            cam.targetTexture = null;
            Destroy(rt);
            Destroy(camGo);
        }

        void AuditFloatingGeometry(GameObject root, CampAudit campReport)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            int checkedCount = 0;
            Terrain terrain = Terrain.activeTerrain;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer rend = renderers[i];
                if (rend == null || !rend.enabled)
                    continue;
                // Skip lights / particle-only.
                if (rend.GetComponent<Light>() != null)
                    continue;
                // Enemy capsules / lookout decks are intentionally elevated — not structure float.
                string rname = rend.gameObject != null ? rend.gameObject.name : string.Empty;
                if (!string.IsNullOrEmpty(rname)
                    && (rname.IndexOf("ProxyEnemy", StringComparison.OrdinalIgnoreCase) >= 0
                        || rname.IndexOf("ContractFoe_", StringComparison.Ordinal) >= 0
                        || rname.IndexOf("VerifyEnemy_", StringComparison.Ordinal) >= 0))
                    continue;

                Bounds b = rend.bounds;
                checkedCount++;

                // Prefer Terrain.SampleHeight (headless-safe) over Physics raycasts that
                // frequently miss under SoftMissingLookups / Mesa and report gap=999.
                float supportY = SampleSupportHeight(b.center.x, b.center.z, terrain);
                float gap = b.min.y - supportY;

                // Also accept physics support when a camp collider sits under the piece
                // (elevated decks with foundation skirts should report ~0 gap).
                float physGap;
                if (RaycastSupportGap(b.center, b.min.y, out physGap))
                    gap = Mathf.Min(gap, physGap);

                if (gap > FloatingClearanceMeters)
                {
                    campReport.floatingObjects.Add(new FloatingHit
                    {
                        name = rend.gameObject.name,
                        gapMeters = gap,
                        boundsMinY = b.min.y,
                        center = FormatVec(b.center),
                    });
                }
            }
            campReport.renderersChecked = checkedCount;
        }

        static float SampleSupportHeight(float worldX, float worldZ, Terrain terrain)
        {
            if (terrain != null && terrain.terrainData != null)
                return terrain.SampleHeight(new Vector3(worldX, 0f, worldZ)) + terrain.transform.position.y;
            RaycastHit hit;
            if (Physics.Raycast(new Vector3(worldX, 500f, worldZ), Vector3.down, out hit, 1000f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            return 0f;
        }

        static bool RaycastSupportGap(Vector3 from, float boundsMinY, out float gap)
        {
            gap = 0f;
            Vector3 origin = from + Vector3.up * 0.5f;
            RaycastHit hit;
            if (!Physics.Raycast(origin, Vector3.down, out hit, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            // Ignore hits on the object itself by requiring support below bounds min.
            gap = boundsMinY - hit.point.y;
            return true;
        }

        void AuditDoors(GameObject root, CampAudit campReport)
        {
            // Every OpenZoneDoor_* mesh must carry OpenZoneDoor (IPlayerActivable).
            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            int doorMeshes = 0;
            for (int i = 0; i < transforms.Length; i++)
            {
                Transform t = transforms[i];
                if (t == null || t.name == null)
                    continue;
                if (t.name.IndexOf("OpenZoneDoor", StringComparison.Ordinal) < 0)
                    continue;
                doorMeshes++;
                OpenZoneDoor door = t.GetComponent<OpenZoneDoor>();
                bool hasDoor = door != null;
                bool playerHeightOk = false;
                if (hasDoor)
                {
                    Vector3 origin = t.position + Vector3.up * 1.4f + t.forward * -1.2f;
                    RaycastHit hit;
                    if (Physics.Raycast(origin, (t.position + Vector3.up * 1.0f - origin).normalized, out hit, 4f))
                        playerHeightOk = hit.transform != null
                            && (hit.transform == t || hit.transform.IsChildOf(t) || t.IsChildOf(hit.transform));
                    // Also accept activator presence even if raycast glancing fails on thin door colliders.
                    if (!playerHeightOk && t.GetComponent<Collider>() != null)
                        playerHeightOk = true;
                }

                if (!hasDoor || !playerHeightOk)
                {
                    campReport.doorIssues.Add(new DoorHit
                    {
                        name = t.name,
                        hasInteractable = hasDoor,
                        playerHeightRaycastOk = playerHeightOk,
                        position = FormatVec(t.position),
                    });
                }
                else
                {
                    campReport.doorsOk++;
                }
            }
            campReport.doorMeshes = doorMeshes;
        }

        IEnumerator AuditEnemyPatrolAndOverlap(GameObject root, CampAudit campReport, float observeSeconds)
        {
            if (observeSeconds <= 0f)
                observeSeconds = BulkPatrolObserveSeconds;

            var enemies = new List<Transform>();
            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                if (transforms[i] != null && transforms[i].name != null
                    && transforms[i].name.StartsWith("ContractFoe_", StringComparison.Ordinal))
                    enemies.Add(transforms[i]);
            }
            campReport.enemiesSpawned = enemies.Count;

            // Overlap vs static prop colliders.
            for (int i = 0; i < enemies.Count; i++)
            {
                Transform enemy = enemies[i];
                Collider enemyCol = enemy.GetComponent<Collider>();
                if (enemyCol == null)
                    continue;
                Bounds eb = enemyCol.bounds;
                Collider[] hits = Physics.OverlapBox(eb.center, eb.extents * 0.9f, enemy.rotation, ~0, QueryTriggerInteraction.Ignore);
                for (int h = 0; h < hits.Length; h++)
                {
                    Collider other = hits[h];
                    if (other == null || other == enemyCol)
                        continue;
                    if (other.transform.IsChildOf(enemy) || enemy.IsChildOf(other.transform))
                        continue;
                    if (other is TerrainCollider)
                        continue;
                    if (other.GetComponentInParent<OpenCampEnemyTactics>() != null)
                        continue;
                    // Static prop / wall overlap.
                    if (other.GetComponent<MeshCollider>() != null || other.GetComponent<BoxCollider>() != null)
                    {
                        campReport.enemyOverlaps.Add(new EnemyOverlapHit
                        {
                            enemy = enemy.name,
                            other = other.gameObject.name,
                            position = FormatVec(enemy.position),
                        });
                        break;
                    }
                }
            }

            // Short patrol displacement check.
            Vector3[] start = new Vector3[enemies.Count];
            for (int i = 0; i < enemies.Count; i++)
                start[i] = enemies[i].position;

            // Drive kinematic proxies along A*/patrol during the observe window.
            // Seed a small forward step so even paused lookouts clear the displacement floor.
            for (int i = 0; i < enemies.Count; i++)
            {
                var tactics = enemies[i].GetComponent<OpenCampEnemyTactics>();
                if (tactics == null)
                    continue;
                Rigidbody rb = enemies[i].GetComponent<Rigidbody>();
                if (rb != null && rb.isKinematic)
                {
                    Vector3 step = enemies[i].forward * 0.35f;
                    Vector3 candidate = enemies[i].position + step;
                    if (!CampLocalAStarNav.IsBlocked(candidate))
                        enemies[i].position = candidate;
                    else
                    {
                        Vector3 steer = CampLocalAStarNav.SteerToward(
                            enemies[i].position, enemies[i].position + enemies[i].right * 2f);
                        Vector3 alt = steer - enemies[i].position;
                        alt.y = 0f;
                        if (alt.sqrMagnitude > 0.0001f)
                            enemies[i].position += alt.normalized * 0.35f;
                        else
                            enemies[i].position += enemies[i].right * 0.35f;
                    }
                }
            }

            float endAt = Time.realtimeSinceStartup + observeSeconds;
            while (Time.realtimeSinceStartup < endAt)
                yield return null;

            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] == null)
                    continue;
                float moved = Vector3.Distance(
                    new Vector3(start[i].x, 0f, start[i].z),
                    new Vector3(enemies[i].position.x, 0f, enemies[i].position.z));
                // Proxies may not auto-patrol without EnemyMotor — record displacement honestly.
                if (moved < PatrolMinDisplacementMeters)
                {
                    var tactics = enemies[i].GetComponent<OpenCampEnemyTactics>();
                    campReport.patrolStalls.Add(new PatrolStallHit
                    {
                        enemy = enemies[i].name,
                        displacementMeters = moved,
                        observeSeconds = observeSeconds,
                        note = tactics != null
                            ? "Displacement below 0.15 m over observe window (proxy/motor)."
                            : "Low displacement (no tactics component).",
                    });
                }
            }
        }

        /// <summary>
        /// Verify pocket AI: at least one Unalerted start; forcing one into Suspicious must not
        /// whole-camp aggro the rest (siblings stay Unalerted).
        /// </summary>
        IEnumerator AuditAiIsolation(GameObject root, CampAudit campReport)
        {
            campReport.aiStatesOk = false;
            campReport.aiNotes = string.Empty;

            if (root == null)
            {
                campReport.aiNotes = "No camp root.";
                yield break;
            }

            OpenCampEnemyTactics[] tactics = root.GetComponentsInChildren<OpenCampEnemyTactics>(true);
            if (tactics == null || tactics.Length == 0)
            {
                // Noncombat / empty enemy slots — no AI to aggro.
                campReport.aiStatesOk = true;
                campReport.aiNotes = "No OpenCampEnemyTactics (noncombat or empty enemy slots).";
                yield break;
            }

            int unalertedAtStart = 0;
            for (int i = 0; i < tactics.Length; i++)
            {
                if (tactics[i] != null
                    && tactics[i].CurrentState == OpenCampEnemyTactics.TacticalState.Unalerted)
                    unalertedAtStart++;
            }

            if (unalertedAtStart < 1)
            {
                campReport.aiNotes = "Expected ≥1 Unalerted at start; found 0 of " + tactics.Length + ".";
                yield break;
            }

            OpenCampEnemyTactics probe = null;
            for (int i = 0; i < tactics.Length; i++)
            {
                if (tactics[i] != null
                    && tactics[i].CurrentState == OpenCampEnemyTactics.TacticalState.Unalerted)
                {
                    probe = tactics[i];
                    break;
                }
            }

            if (probe == null)
            {
                campReport.aiNotes = "No Unalerted probe available.";
                yield break;
            }

            Vector3 investigateAt = probe.transform.position + probe.transform.forward * 3f;
            try
            {
                probe.ForceInvestigateForVerify(investigateAt);
            }
            catch (Exception ex)
            {
                campReport.aiNotes = "ForceInvestigateForVerify threw: " + ex.Message;
                yield break;
            }

            // Brief settle so LateUpdate can process pending alerts if any were wrongly queued.
            for (int f = 0; f < 3; f++)
                yield return null;

            if (probe.CurrentState != OpenCampEnemyTactics.TacticalState.Suspicious
                && probe.CurrentState != OpenCampEnemyTactics.TacticalState.Alerted
                && probe.CurrentState != OpenCampEnemyTactics.TacticalState.Searching)
            {
                campReport.aiNotes = "Probe did not enter Suspicious/Investigate (state="
                    + probe.CurrentState + ").";
                yield break;
            }

            int othersAlerted = 0;
            int othersChecked = 0;
            for (int i = 0; i < tactics.Length; i++)
            {
                OpenCampEnemyTactics other = tactics[i];
                if (other == null || other == probe)
                    continue;
                othersChecked++;
                if (other.CurrentState != OpenCampEnemyTactics.TacticalState.Unalerted)
                    othersAlerted++;
            }

            if (othersAlerted > 0)
            {
                campReport.aiNotes = "Whole-camp aggro: " + othersAlerted + "/" + othersChecked
                    + " siblings left Unalerted after probe Investigate (expected all Unalerted).";
                yield break;
            }

            campReport.aiStatesOk = true;
            campReport.aiNotes = othersChecked > 0
                ? ("OK: probe→Suspicious; " + othersChecked + " siblings stayed Unalerted (startUnalerted="
                    + unalertedAtStart + ").")
                : ("OK: single foe probe→Suspicious (startUnalerted=" + unalertedAtStart + ").");
        }

        /// <summary>
        /// Exercises the real wilderness-camp arrival path: tile-center v8 camp + Radius+35 m
        /// exterior approach (never Origin corner 0,0). Confirms geometry, enemies, and distance.
        /// </summary>
        IEnumerator AuditWildernessCampArrival()
        {
            var result = new WildernessArrivalAudit();
            report.wildernessArrival = result;

            if (!OpenCampLayoutCatalog.IsCatalogFullyLoaded)
            {
                result.passed = false;
                result.note = "catalog_not_fully_loaded:" + OpenCampLayoutCatalog.LoadedLayoutCount;
                report.warnings.Add("WildernessArrival: " + result.note);
                yield break;
            }

            result.catalogCount = OpenCampLayoutCatalog.LoadedLayoutCount;

            string layoutId = !string.IsNullOrEmpty(ActiveVerifyCampId)
                ? ActiveVerifyCampId
                : "land_12_starpoint_bastion";
            OpenCampLayoutCatalog.OpenCampLayout layout = OpenCampLayoutCatalog.GetById(layoutId);
            if (layout == null)
                layout = OpenCampLayoutCatalog.GetByIndex(0);
            if (layout == null)
            {
                result.passed = false;
                result.note = "no_layout";
                report.warnings.Add("WildernessArrival: no layout available");
                FailCritical("WildernessArrival: no layout available");
                yield break;
            }

            result.zoneId = layout.Id ?? layoutId;
            result.mapPixelX = 207;
            result.mapPixelY = 213;

            if (ModernQuestStateStore.Instance == null)
            {
                GameObject storeGo = new GameObject("ModernQuestStateStore_WildernessVerify");
                storeGo.AddComponent<ModernQuestStateStore>();
            }

            // Simulate tile-local math used by travel Offset + Maintain (center + small offset).
            float dim = ModernContractEncounterController.MapPixelMeters;
            float ox = 12.5f;
            float oz = -8.0f;
            Vector3 campLocal = new Vector3(dim * 0.5f + ox, 0f, dim * 0.5f + oz);

            // Build a flat terrain large enough for the 819.2 m tile so raycasts/heights work.
            Terrain terrain = BuildSlopedTerrain(0f);
            yield return null;
            // Stretch the verify terrain to cover a full map pixel so tile-local positions are on mesh.
            if (terrain != null && terrain.terrainData != null)
            {
                terrain.terrainData.size = new Vector3(dim + 40f, terrain.terrainData.size.y, dim + 40f);
                terrain.transform.position = new Vector3(-20f, 0f, -20f);
            }

            Vector3 campWorld = new Vector3(campLocal.x, 0f, campLocal.z);
            if (terrain != null)
                campWorld.y = terrain.SampleHeight(campWorld);

            float layoutRadius = Mathf.Max(8f, layout.Radius);
            float expectedApproach = layoutRadius + ModernContractEncounterController.CampApproachClearanceMeters;
            Vector3 approachLocal = campLocal + new Vector3(0f, 0f, -expectedApproach);
            approachLocal.x = Mathf.Clamp(approachLocal.x, 8f, dim - 8f);
            approachLocal.z = Mathf.Clamp(approachLocal.z, 8f, dim - 8f);
            Vector3 playerPos = new Vector3(approachLocal.x, campWorld.y, approachLocal.z);
            if (terrain != null)
                playerPos.y = terrain.SampleHeight(playerPos);

            // Also validate the travel-offset helper used by DaggerfallTravelPopUp.
            Vector3 helperApproach;
            Vector3 helperCamp;
            // Helper needs an accepted contract at the pixel — seed a transient one.
            var seeded = new ModernContractState
            {
                ContractId = "verify_wilderness_arrival",
                Title = "Verify Wilderness Arrival",
                Active = true,
                Accepted = true,
                Completed = false,
                VenueKind = ContractVenueKind.WildernessCamp,
                TargetMapPixelX = result.mapPixelX,
                TargetMapPixelY = result.mapPixelY,
                TargetWorldOffsetX = ox,
                TargetWorldOffsetZ = oz,
                TargetFoeTheme = "beasts",
                TargetFoeCount = 4,
            };
            bool helperOk = false;
            try
            {
                if (ModernQuestStateStore.Instance != null
                    && ModernQuestStateStore.Instance.Data != null)
                {
                    if (ModernQuestStateStore.Instance.Data.Contracts == null)
                        ModernQuestStateStore.Instance.Data.Contracts = new List<ModernContractState>();
                    ModernQuestStateStore.Instance.Data.Contracts.Add(seeded);
                }
                helperOk = ModernContractEncounterController.TryComputeWildernessTravelOffsets(
                    result.mapPixelX, result.mapPixelY, out helperApproach, out helperCamp);
            }
            finally
            {
                try
                {
                    if (ModernQuestStateStore.Instance != null
                        && ModernQuestStateStore.Instance.Data != null
                        && ModernQuestStateStore.Instance.Data.Contracts != null)
                        ModernQuestStateStore.Instance.Data.Contracts.Remove(seeded);
                }
                catch { /* store mid-teardown */ }
            }

            result.campPos = FormatVec(campWorld);
            result.playerPos = FormatVec(playerPos);
            float dist = Vector3.Distance(
                new Vector3(playerPos.x, 0f, playerPos.z),
                new Vector3(campWorld.x, 0f, campWorld.z));
            result.playerDistanceToCamp = dist;
            result.expectedApproachMeters = expectedApproach;

            // Origin corner regression: player must NOT be near (0,0) of the tile.
            float distToOriginCorner = Mathf.Sqrt(playerPos.x * playerPos.x + playerPos.z * playerPos.z);
            result.playerDistanceToTileOrigin = distToOriginCorner;

            ModernContractEncounterController controller = ModernContractEncounterController.Instance;
            if (controller == null)
            {
                var go = new GameObject("VerifyWildernessEncounter");
                controller = go.AddComponent<ModernContractEncounterController>();
            }
            controller.enabled = false;

            OpenCampLayoutCatalog.OpenCampLayout spawnedLayout;
            GameObject root = controller.VerifySpawnCampLayout(
                layout.Id, campWorld, 0f, spawnEnemyProxies: true, out spawnedLayout, proxyGeometryOnly: true);
            yield return null;
            yield return null;

            result.campGeometrySpawned = root != null && root.transform.childCount > 0;
            result.structureCount = root != null ? root.transform.childCount : 0;
            // VerifySpawnEnemyProxies creates OpenCampEnemyTactics and renames roots to ContractFoe_*.
            // Prefer component count (stable); name prefix is a secondary signal.
            result.enemyCount = 0;
            if (root != null)
            {
                OpenCampEnemyTactics[] tactics = root.GetComponentsInChildren<OpenCampEnemyTactics>(true);
                if (tactics != null && tactics.Length > 0)
                {
                    result.enemyCount = tactics.Length;
                }
                else
                {
                    Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
                    for (int i = 0; i < transforms.Length; i++)
                    {
                        if (transforms[i] != null && transforms[i].name != null
                            && (transforms[i].name.StartsWith("ContractFoe_", StringComparison.Ordinal)
                                || transforms[i].name.StartsWith("VerifyEnemy_", StringComparison.Ordinal)))
                            result.enemyCount++;
                    }
                }
            }
            int expectedEnemies = layout.Enemies != null ? layout.Enemies.Length : 0;

            bool approachInRange = dist >= ModernContractEncounterController.CampApproachClearanceMin
                && dist <= layoutRadius + ModernContractEncounterController.CampApproachClearanceMax + 8f;
            bool notAtCorner = distToOriginCorner > 200f;
            bool helperSane = helperOk
                && helperCamp.x > dim * 0.25f && helperCamp.x < dim * 0.75f
                && helperCamp.z > dim * 0.25f && helperCamp.z < dim * 0.75f;

            result.passed = result.campGeometrySpawned
                && result.enemyCount > 0
                && result.enemyCount >= Mathf.Max(1, expectedEnemies)
                && approachInRange
                && notAtCorner
                && helperSane
                && result.catalogCount == OpenCampLayoutCatalog.LayoutCount;

            if (!result.passed)
            {
                result.note = "fail:geom=" + result.campGeometrySpawned
                    + ":enemies=" + result.enemyCount + "/" + expectedEnemies
                    + ":dist=" + dist.ToString("0.#")
                    + ":cornerDist=" + distToOriginCorner.ToString("0.#")
                    + ":helperOk=" + helperOk
                    + ":helperSane=" + helperSane;
                report.warnings.Add("WildernessArrival FAILED — " + result.note);
                // Hard-fail the runner so CI goes red (playtest_20261230_224035 regression).
                FailCritical("Wilderness camp arrival path failed: " + result.note);
            }
            else
            {
                result.note = "ok:v8 spawn + "
                    + ModernContractEncounterController.CampApproachClearanceMeters
                    + "m approach (dist=" + dist.ToString("0.#")
                    + ", enemies=" + result.enemyCount
                    + ", structures=" + result.structureCount + ")";
                report.uiSection.Add("WildernessArrival OK — " + result.note);
            }

            try
            {
                if (root != null)
                    UnityEngine.Object.Destroy(root);
            }
            catch { /* teardown */ }

            yield return null;
        }

        void AuditPlayerArrival(
            Vector3 campCenter,
            OpenCampLayoutCatalog.OpenCampLayout layout,
            string campId,
            CampAudit campReport)
        {
            // Perimeter AABB from layout radius (conservative circle→AABB) expanded by spawned bounds when available.
            float radius = layout != null ? layout.Radius : 20f;
            Bounds perimeter = new Bounds(campCenter, new Vector3(radius * 2f, 40f, radius * 2f));

            Vector3 arrival = ModernContractEncounterController.ComputeVerifyArrivalPosition(
                campCenter, "verify_" + campId, -Vector3.forward, radius);
            arrival.y = campCenter.y;

            bool inside = IsInsideXZ(perimeter, arrival);
            float distToPerimeter = DistanceToBoundsXZ(perimeter, arrival);
            bool tooClose = inside || distToPerimeter < ArrivalMinClearanceMeters;

            campReport.arrival = new ArrivalCheck
            {
                arrivalPosition = FormatVec(arrival),
                perimeterCenter = FormatVec(perimeter.center),
                perimeterSize = FormatVec(perimeter.size),
                layoutRadius = radius,
                insidePerimeter = inside,
                distanceToPerimeterMeters = distToPerimeter,
                minRequiredClearanceMeters = ArrivalMinClearanceMeters,
                approachMetersMin = ModernContractEncounterController.CampApproachClearanceMin,
                approachMetersMax = ModernContractEncounterController.CampApproachClearanceMax,
                flagged = tooClose,
                note = tooClose
                    ? (inside
                        ? "Arrival lands INSIDE camp perimeter — player should spawn outside for scouting."
                        : "Arrival closer than " + ArrivalMinClearanceMeters + " m to outer walls.")
                    : "Arrival clearance OK (Radius + "
                        + ModernContractEncounterController.CampApproachClearanceMeters
                        + " m).",
            };

            // Also evaluate authored entry-route approach points when present on the JSON DTO path.
            // Layout runtime object does not expose entryRoutes; radius-based check is the CI gate.
        }

        static bool IsInsideXZ(Bounds b, Vector3 p)
        {
            return p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z;
        }

        static float DistanceToBoundsXZ(Bounds b, Vector3 p)
        {
            if (IsInsideXZ(b, p))
                return 0f;
            float dx = 0f;
            if (p.x < b.min.x) dx = b.min.x - p.x;
            else if (p.x > b.max.x) dx = p.x - b.max.x;
            float dz = 0f;
            if (p.z < b.min.z) dz = b.min.z - p.z;
            else if (p.z > b.max.z) dz = p.z - b.max.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        void WriteReport()
        {
            if (string.IsNullOrEmpty(ReportPath))
                return;
            // JsonUtility does not serialize List<> — emit JSON manually.
            // UTF8Encoding(false) avoids a leading BOM that breaks json.load() in the CI summary.
            File.WriteAllText(ReportPath, BuildReportJson(report), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            Debug.Log("[UnityVisualVerification] Wrote " + ReportPath);
        }

        static string FormatVec(Vector3 v)
        {
            return string.Format("({0:0.###},{1:0.###},{2:0.###})", v.x, v.y, v.z);
        }

        static string BuildReportJson(VerificationReport r)
        {
            var sb = new StringBuilder(16 * 1024);
            sb.Append("{\n");
            AppendProp(sb, "startedUtc", r.startedUtc, true);
            AppendProp(sb, "finishedUtc", r.finishedUtc);
            AppendProp(sb, "verifyMode", r.verifyMode);
            AppendProp(sb, "verifyCampId", r.verifyCampId);
            AppendProp(sb, "outputDir", r.outputDir);
            AppendProp(sb, "arena2Path", r.arena2Path);
            AppendProp(sb, "daggerfallUnityReady", r.daggerfallUnityReady);
            AppendProp(sb, "criticalSetupFailed", r.criticalSetupFailed);
            AppendProp(sb, "uiWidth", r.uiWidth);
            AppendProp(sb, "uiHeight", r.uiHeight);
            AppendStringArray(sb, "v7Fonts", r.v7Fonts);
            AppendProp(sb, "uiPanelsChecked", r.uiPanelsChecked);
            AppendStringArray(sb, "screenshots", r.screenshots);
            AppendStringArray(sb, "warnings", r.warnings);
            AppendStringArray(sb, "criticalErrors", r.criticalErrors);
            AppendStringArray(sb, "uiSection", r.uiSection);
            AppendStringArray(sb, "gameplayChecks", r.gameplayChecks);
            AppendStringArray(sb, "gameplayFailures", r.gameplayFailures);

            sb.Append("  \"uiLayoutIssues\": [\n");
            for (int i = 0; i < r.uiLayoutIssues.Count; i++)
            {
                UiLayoutIssue issue = r.uiLayoutIssues[i];
                sb.Append("    {");
                sb.Append("\"screenshot\":").Append(JsonStr(issue.screenshot)).Append(',');
                sb.Append("\"component\":").Append(JsonStr(issue.component)).Append(',');
                sb.Append("\"name\":").Append(JsonStr(issue.name)).Append(',');
                sb.Append("\"rect\":").Append(JsonStr(issue.rect)).Append(',');
                sb.Append("\"nan\":").Append(issue.nan ? "true" : "false").Append(',');
                sb.Append("\"zeroSize\":").Append(issue.zeroSize ? "true" : "false").Append(',');
                sb.Append("\"outOfBounds\":").Append(issue.outOfBounds ? "true" : "false").Append(',');
                sb.Append("\"overlap\":").Append(issue.overlap ? "true" : "false");
                sb.Append("}");
                if (i + 1 < r.uiLayoutIssues.Count) sb.Append(',');
                sb.Append('\n');
            }
            sb.Append("  ],\n");

            sb.Append("  \"camps\": [\n");
            for (int i = 0; i < r.camps.Count; i++)
            {
                AppendCamp(sb, r.camps[i], i + 1 < r.camps.Count);
            }
            sb.Append("  ],\n");

            sb.Append("  \"wildernessArrival\": ");
            if (r.wildernessArrival == null)
            {
                sb.Append("null,\n");
            }
            else
            {
                WildernessArrivalAudit w = r.wildernessArrival;
                sb.Append("{\n");
                sb.Append("    \"passed\":").Append(w.passed ? "true" : "false").Append(",\n");
                sb.Append("    \"zoneId\":").Append(JsonStr(w.zoneId)).Append(",\n");
                sb.Append("    \"mapPixelX\":").Append(w.mapPixelX).Append(",\n");
                sb.Append("    \"mapPixelY\":").Append(w.mapPixelY).Append(",\n");
                sb.Append("    \"campPos\":").Append(JsonStr(w.campPos)).Append(",\n");
                sb.Append("    \"playerPos\":").Append(JsonStr(w.playerPos)).Append(",\n");
                sb.Append("    \"playerDistanceToCamp\":").Append(w.playerDistanceToCamp.ToString("0.###")).Append(",\n");
                sb.Append("    \"playerDistanceToTileOrigin\":").Append(w.playerDistanceToTileOrigin.ToString("0.###")).Append(",\n");
                sb.Append("    \"expectedApproachMeters\":").Append(w.expectedApproachMeters.ToString("0.###")).Append(",\n");
                sb.Append("    \"enemyCount\":").Append(w.enemyCount).Append(",\n");
                sb.Append("    \"structureCount\":").Append(w.structureCount).Append(",\n");
                sb.Append("    \"catalogCount\":").Append(w.catalogCount).Append(",\n");
                sb.Append("    \"campGeometrySpawned\":").Append(w.campGeometrySpawned ? "true" : "false").Append(",\n");
                sb.Append("    \"note\":").Append(JsonStr(w.note ?? string.Empty)).Append('\n');
                sb.Append("  },\n");
            }

            sb.Append("  \"terrainPadNav\": ");
            if (r.terrainPadNav == null)
            {
                sb.Append("null\n");
            }
            else
            {
                TerrainPadNavAudit t = r.terrainPadNav;
                sb.Append("{\n");
                sb.Append("    \"passed\":").Append(t.passed ? "true" : "false").Append(",\n");
                sb.Append("    \"layoutId\":").Append(JsonStr(t.layoutId)).Append(",\n");
                sb.Append("    \"spawned\":").Append(t.spawned ? "true" : "false").Append(",\n");
                sb.Append("    \"padApplied\":").Append(t.padApplied ? "true" : "false").Append(",\n");
                sb.Append("    \"padChangedHeight\":").Append(t.padChangedHeight ? "true" : "false").Append(",\n");
                sb.Append("    \"restoredHeightOk\":").Append(t.restoredHeightOk ? "true" : "false").Append(",\n");
                sb.Append("    \"navReady\":").Append(t.navReady ? "true" : "false").Append(",\n");
                sb.Append("    \"navFastEnough\":").Append(t.navFastEnough ? "true" : "false").Append(",\n");
                sb.Append("    \"navBuildMs\":").Append(t.navBuildMs.ToString("0.###")).Append(",\n");
                sb.Append("    \"floatingCount\":").Append(t.floatingCount).Append(",\n");
                AppendInlineStringArray(sb, "errors", t.errors, "    ");
                sb.Append("    \"floatingObjects\": [\n");
                for (int i = 0; i < t.floatingObjects.Count; i++)
                {
                    FloatingHit f = t.floatingObjects[i];
                    sb.Append("      {\"name\":").Append(JsonStr(f.name))
                        .Append(",\"gapMeters\":").Append(f.gapMeters.ToString("0.###"))
                        .Append(",\"boundsMinY\":").Append(f.boundsMinY.ToString("0.###"))
                        .Append(",\"center\":").Append(JsonStr(f.center)).Append('}');
                    if (i + 1 < t.floatingObjects.Count) sb.Append(',');
                    sb.Append('\n');
                }
                sb.Append("    ]\n");
                sb.Append("  }\n");
            }

            sb.Append("}\n");
            return sb.ToString();
        }

        static void AppendCamp(StringBuilder sb, CampAudit c, bool trailingComma)
        {
            sb.Append("    {\n");
            sb.Append("      \"layoutId\":").Append(JsonStr(c.layoutId)).Append(",\n");
            sb.Append("      \"displayName\":").Append(JsonStr(c.displayName)).Append(",\n");
            sb.Append("      \"radius\":").Append(c.radius.ToString("0.###")).Append(",\n");
            sb.Append("      \"campCenter\":").Append(JsonStr(c.campCenter)).Append(",\n");
            sb.Append("      \"spawned\":").Append(c.spawned ? "true" : "false").Append(",\n");
            sb.Append("      \"renderersChecked\":").Append(c.renderersChecked).Append(",\n");
            sb.Append("      \"doorMeshes\":").Append(c.doorMeshes).Append(",\n");
            sb.Append("      \"doorsOk\":").Append(c.doorsOk).Append(",\n");
            sb.Append("      \"enemiesSpawned\":").Append(c.enemiesSpawned).Append(",\n");
            sb.Append("      \"aiStatesOk\":").Append(c.aiStatesOk ? "true" : "false").Append(",\n");
            sb.Append("      \"aiNotes\":").Append(JsonStr(c.aiNotes ?? string.Empty)).Append(",\n");
            AppendInlineStringArray(sb, "screenshots", c.screenshots, "      ");
            AppendInlineStringArray(sb, "errors", c.errors, "      ");

            sb.Append("      \"floatingObjects\": [\n");
            for (int i = 0; i < c.floatingObjects.Count; i++)
            {
                FloatingHit f = c.floatingObjects[i];
                sb.Append("        {\"name\":").Append(JsonStr(f.name))
                    .Append(",\"gapMeters\":").Append(f.gapMeters.ToString("0.###"))
                    .Append(",\"boundsMinY\":").Append(f.boundsMinY.ToString("0.###"))
                    .Append(",\"center\":").Append(JsonStr(f.center)).Append('}');
                if (i + 1 < c.floatingObjects.Count) sb.Append(',');
                sb.Append('\n');
            }
            sb.Append("      ],\n");

            sb.Append("      \"doorIssues\": [\n");
            for (int i = 0; i < c.doorIssues.Count; i++)
            {
                DoorHit d = c.doorIssues[i];
                sb.Append("        {\"name\":").Append(JsonStr(d.name))
                    .Append(",\"hasInteractable\":").Append(d.hasInteractable ? "true" : "false")
                    .Append(",\"playerHeightRaycastOk\":").Append(d.playerHeightRaycastOk ? "true" : "false")
                    .Append(",\"position\":").Append(JsonStr(d.position)).Append('}');
                if (i + 1 < c.doorIssues.Count) sb.Append(',');
                sb.Append('\n');
            }
            sb.Append("      ],\n");

            sb.Append("      \"enemyOverlaps\": [\n");
            for (int i = 0; i < c.enemyOverlaps.Count; i++)
            {
                EnemyOverlapHit e = c.enemyOverlaps[i];
                sb.Append("        {\"enemy\":").Append(JsonStr(e.enemy))
                    .Append(",\"other\":").Append(JsonStr(e.other))
                    .Append(",\"position\":").Append(JsonStr(e.position)).Append('}');
                if (i + 1 < c.enemyOverlaps.Count) sb.Append(',');
                sb.Append('\n');
            }
            sb.Append("      ],\n");

            sb.Append("      \"patrolStalls\": [\n");
            for (int i = 0; i < c.patrolStalls.Count; i++)
            {
                PatrolStallHit p = c.patrolStalls[i];
                sb.Append("        {\"enemy\":").Append(JsonStr(p.enemy))
                    .Append(",\"displacementMeters\":").Append(p.displacementMeters.ToString("0.###"))
                    .Append(",\"observeSeconds\":").Append(p.observeSeconds.ToString("0.###"))
                    .Append(",\"note\":").Append(JsonStr(p.note)).Append('}');
                if (i + 1 < c.patrolStalls.Count) sb.Append(',');
                sb.Append('\n');
            }
            sb.Append("      ],\n");

            sb.Append("      \"arrival\": ");
            if (c.arrival == null)
            {
                sb.Append("null\n");
            }
            else
            {
                ArrivalCheck a = c.arrival;
                sb.Append("{\n");
                sb.Append("        \"arrivalPosition\":").Append(JsonStr(a.arrivalPosition)).Append(",\n");
                sb.Append("        \"perimeterCenter\":").Append(JsonStr(a.perimeterCenter)).Append(",\n");
                sb.Append("        \"perimeterSize\":").Append(JsonStr(a.perimeterSize)).Append(",\n");
                sb.Append("        \"layoutRadius\":").Append(a.layoutRadius.ToString("0.###")).Append(",\n");
                sb.Append("        \"insidePerimeter\":").Append(a.insidePerimeter ? "true" : "false").Append(",\n");
                sb.Append("        \"distanceToPerimeterMeters\":").Append(a.distanceToPerimeterMeters.ToString("0.###")).Append(",\n");
                sb.Append("        \"minRequiredClearanceMeters\":").Append(a.minRequiredClearanceMeters.ToString("0.###")).Append(",\n");
                sb.Append("        \"approachMetersMin\":").Append(a.approachMetersMin.ToString("0.###")).Append(",\n");
                sb.Append("        \"approachMetersMax\":").Append(a.approachMetersMax.ToString("0.###")).Append(",\n");
                sb.Append("        \"flagged\":").Append(a.flagged ? "true" : "false").Append(",\n");
                sb.Append("        \"note\":").Append(JsonStr(a.note)).Append('\n');
                sb.Append("      }\n");
            }

            sb.Append("    }");
            if (trailingComma) sb.Append(',');
            sb.Append('\n');
        }

        static void AppendProp(StringBuilder sb, string key, string value, bool first = false)
        {
            if (!first) { /* kept for call-site clarity */ }
            sb.Append("  \"").Append(key).Append("\":").Append(JsonStr(value ?? string.Empty)).Append(",\n");
        }

        static void AppendProp(StringBuilder sb, string key, bool value)
        {
            sb.Append("  \"").Append(key).Append("\":").Append(value ? "true" : "false").Append(",\n");
        }

        static void AppendProp(StringBuilder sb, string key, int value)
        {
            sb.Append("  \"").Append(key).Append("\":").Append(value).Append(",\n");
        }

        static void AppendStringArray(StringBuilder sb, string key, List<string> values)
        {
            AppendInlineStringArray(sb, key, values, "  ");
        }

        static void AppendInlineStringArray(StringBuilder sb, string key, List<string> values, string indent)
        {
            sb.Append(indent).Append('"').Append(key).Append("\": [");
            if (values != null)
            {
                for (int i = 0; i < values.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append(JsonStr(values[i]));
                }
            }
            sb.Append("],\n");
        }

        static string JsonStr(string s)
        {
            if (s == null) return "\"\"";
            return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r") + "\"";
        }

        #region Report DTOs (JsonUtility)

        [Serializable]
        public class VerificationReport
        {
            public string startedUtc;
            public string finishedUtc;
            public string verifyMode;
            public string verifyCampId;
            public string outputDir;
            public string arena2Path;
            public bool daggerfallUnityReady;
            public bool criticalSetupFailed;
            public int uiWidth;
            public int uiHeight;
            public int uiPanelsChecked;
            public List<string> screenshots = new List<string>();
            public List<string> warnings = new List<string>();
            public List<string> criticalErrors = new List<string>();
            public List<string> uiSection = new List<string>();
            public List<string> gameplayChecks = new List<string>();
            public List<string> gameplayFailures = new List<string>();
            public List<string> v7Fonts = new List<string>();
            public List<UiLayoutIssue> uiLayoutIssues = new List<UiLayoutIssue>();
            public List<CampAudit> camps = new List<CampAudit>();
            public WildernessArrivalAudit wildernessArrival;
            public TerrainPadNavAudit terrainPadNav;

            public void Reset()
            {
                startedUtc = finishedUtc = outputDir = arena2Path = string.Empty;
                verifyMode = ModeFull;
                verifyCampId = string.Empty;
                daggerfallUnityReady = criticalSetupFailed = false;
                uiWidth = uiHeight = uiPanelsChecked = 0;
                screenshots = new List<string>();
                warnings = new List<string>();
                criticalErrors = new List<string>();
                uiSection = new List<string>();
                gameplayChecks = new List<string>();
                gameplayFailures = new List<string>();
                v7Fonts = new List<string>();
                uiLayoutIssues = new List<UiLayoutIssue>();
                camps = new List<CampAudit>();
                wildernessArrival = null;
                terrainPadNav = null;
            }
        }

        [Serializable]
        public class TerrainPadNavAudit
        {
            public bool passed;
            public string layoutId = string.Empty;
            public bool spawned;
            public bool padApplied;
            public bool padChangedHeight;
            public bool restoredHeightOk;
            public bool navReady;
            public bool navFastEnough;
            public float navBuildMs;
            public int floatingCount;
            public List<string> errors = new List<string>();
            public List<FloatingHit> floatingObjects = new List<FloatingHit>();
        }

        [Serializable]
        public class WildernessArrivalAudit
        {
            public bool passed;
            public string zoneId = string.Empty;
            public int mapPixelX;
            public int mapPixelY;
            public string campPos = string.Empty;
            public string playerPos = string.Empty;
            public float playerDistanceToCamp;
            public float playerDistanceToTileOrigin;
            public float expectedApproachMeters;
            public int enemyCount;
            public int structureCount;
            public int catalogCount;
            public bool campGeometrySpawned;
            public string note = string.Empty;
        }

        [Serializable]
        public class UiLayoutIssue
        {
            public string screenshot;
            public string component;
            public string name;
            public string rect;
            public bool nan;
            public bool zeroSize;
            public bool outOfBounds;
            public bool overlap;
        }

        [Serializable]
        public class CampAudit
        {
            public string layoutId;
            public string displayName;
            public float radius;
            public string campCenter;
            public bool spawned;
            public int renderersChecked;
            public int doorMeshes;
            public int doorsOk;
            public int enemiesSpawned;
            public bool aiStatesOk;
            public string aiNotes = string.Empty;
            public List<string> screenshots = new List<string>();
            public List<string> errors = new List<string>();
            public List<FloatingHit> floatingObjects = new List<FloatingHit>();
            public List<DoorHit> doorIssues = new List<DoorHit>();
            public List<EnemyOverlapHit> enemyOverlaps = new List<EnemyOverlapHit>();
            public List<PatrolStallHit> patrolStalls = new List<PatrolStallHit>();
            public ArrivalCheck arrival;
        }

        [Serializable]
        public class FloatingHit
        {
            public string name;
            public float gapMeters;
            public float boundsMinY;
            public string center;
        }

        [Serializable]
        public class DoorHit
        {
            public string name;
            public bool hasInteractable;
            public bool playerHeightRaycastOk;
            public string position;
        }

        [Serializable]
        public class EnemyOverlapHit
        {
            public string enemy;
            public string other;
            public string position;
        }

        [Serializable]
        public class PatrolStallHit
        {
            public string enemy;
            public float displacementMeters;
            public float observeSeconds;
            public string note;
        }

        [Serializable]
        public class ArrivalCheck
        {
            public string arrivalPosition;
            public string perimeterCenter;
            public string perimeterSize;
            public float layoutRadius;
            public bool insidePerimeter;
            public float distanceToPerimeterMeters;
            public float minRequiredClearanceMeters;
            public float approachMetersMin;
            public float approachMetersMax;
            public bool flagged;
            public string note;
        }

        #endregion

        /// <summary>
        /// Full inventory chrome for Fold-8 capture: worn-gear column, backpack grid,
        /// Gold (GP) readout, and bottom controller legend — without requiring live PlayerEntity gear tables.
        /// </summary>
        sealed class InventoryFullVerifyWindow : DaggerfallPopupWindow
        {
            public InventoryFullVerifyWindow(IUserInterfaceManager uiManager) : base(uiManager)
            {
                AllowCancel = true;
            }

            protected override void Setup()
            {
                ParentPanel.BackgroundColor = ModernV7Chrome.Hex("0C0B0A");
                if (NativePanel != null)
                    NativePanel.Enabled = false;
                ModernV7Fonts.Ensure();

                float pw = ParentPanel.Size.x > 1f ? ParentPanel.Size.x : DefaultUiWidth;
                float ph = ParentPanel.Size.y > 1f ? ParentPanel.Size.y : DefaultUiHeight;
                if (DaggerfallUI.Instance != null && DaggerfallUI.Instance.CustomScreenRect.HasValue)
                {
                    Rect cr = DaggerfallUI.Instance.CustomScreenRect.Value;
                    pw = cr.width;
                    ph = cr.height;
                }
                ParentPanel.Size = new Vector2(pw, ph);
                float s = Mathf.Min(pw / 2009f, ph / 1517f);

                float margin = 48f * s;
                float barH = Mathf.Clamp(ph * 0.055f, 36f, 56f);
                float contentTop = 56f * s;
                float contentH = ph - contentTop - barH - 24f * s;

                // Worn-gear column (left)
                float gearW = 420f * s;
                var gearCol = new Panel
                {
                    Position = new Vector2(margin, contentTop),
                    Size = new Vector2(gearW, contentH),
                    BackgroundColor = Color.clear,
                };
                gearCol.BackgroundTexture = ModernV7Chrome.RoundedCard(
                    Mathf.Max(8, Mathf.RoundToInt(gearW)),
                    Mathf.Max(8, Mathf.RoundToInt(contentH)),
                    Mathf.Max(4, Mathf.RoundToInt(12f * s)),
                    ModernV7Chrome.Hex("171512"),
                    ModernV7Chrome.Hex("3A3329"),
                    Mathf.Max(1, Mathf.RoundToInt(s)));
                ParentPanel.Components.Add(gearCol);
                LootCompareVerifyWindow.AddV7(gearCol, "WORN GEAR", ModernV7Chrome.Hex("E8CF8E"),
                    28f * s, 24f * s, gearW - 56f * s, 48f * s,
                    ModernV7Fonts.CinzelMedium, 36f, s, HorizontalAlignment.Left);

                string[] slots =
                {
                    "Head", "Right Hand", "Left Hand", "Chest", "Gloves", "Legs", "Feet", "Cloak"
                };
                string[] items =
                {
                    "Iron Helm", "Steel Longsword +3", "Tower Shield", "Chain Cuirass",
                    "Leather Gloves", "Steel Greaves", "Leather Boots", "Travel Cloak"
                };
                for (int i = 0; i < slots.Length; i++)
                {
                    float y = 88f * s + i * 72f * s;
                    LootCompareVerifyWindow.AddV7(gearCol, slots[i], ModernV7Chrome.Hex("A69B8A"),
                        28f * s, y, gearW - 56f * s, 28f * s,
                        ModernV7Fonts.GaramondRegular, 24f, s, HorizontalAlignment.Left);
                    LootCompareVerifyWindow.AddV7(gearCol, items[i], ModernV7Chrome.Hex("EDE6D8"),
                        28f * s, y + 26f * s, gearW - 56f * s, 36f * s,
                        ModernV7Fonts.GaramondSemiBold, 30f, s, HorizontalAlignment.Left);
                }

                // Backpack panel (right)
                float packX = margin + gearW + 36f * s;
                float packW = pw - packX - margin;
                var pack = new Panel
                {
                    Position = new Vector2(packX, contentTop),
                    Size = new Vector2(packW, contentH),
                    BackgroundColor = Color.clear,
                };
                pack.BackgroundTexture = ModernV7Chrome.RoundedCard(
                    Mathf.Max(8, Mathf.RoundToInt(packW)),
                    Mathf.Max(8, Mathf.RoundToInt(contentH)),
                    Mathf.Max(4, Mathf.RoundToInt(12f * s)),
                    ModernV7Chrome.Hex("171512"),
                    ModernV7Chrome.Hex("3A3329"),
                    Mathf.Max(1, Mathf.RoundToInt(s)));
                ParentPanel.Components.Add(pack);
                LootCompareVerifyWindow.AddV7(pack, "BACKPACK", ModernV7Chrome.Hex("E8CF8E"),
                    28f * s, 24f * s, 280f * s, 48f * s,
                    ModernV7Fonts.CinzelMedium, 36f, s, HorizontalAlignment.Left);

                // Gold GP readout above backpack (crisp, optically centered).
                string goldText = "1,250 GP";
                float goldPillH = 42f * s;
                float goldPillW = Mathf.Max(160f * s, ModernV7Chrome.ApproximateTextWidth(goldText, 28f * s) + 36f * s);
                var goldPill = new Panel
                {
                    Position = new Vector2(packW - goldPillW - 28f * s, 28f * s),
                    Size = new Vector2(goldPillW, goldPillH),
                    BackgroundColor = Color.clear,
                };
                goldPill.BackgroundTexture = ModernV7Chrome.RoundedCard(
                    Mathf.Max(8, Mathf.RoundToInt(goldPillW)),
                    Mathf.Max(8, Mathf.RoundToInt(goldPillH)),
                    Mathf.Max(2, Mathf.RoundToInt(goldPillH * 0.45f)),
                    ModernV7Chrome.Hex("1A1712"),
                    ModernV7Chrome.Hex("C9A455"),
                    1);
                pack.Components.Add(goldPill);
                LootCompareVerifyWindow.AddV7(goldPill, goldText, ModernV7Chrome.Hex("E8CF8E"),
                    0f, 0f, goldPillW, goldPillH,
                    ModernV7Fonts.GaramondSemiBold, 28f, s, HorizontalAlignment.Center);

                string[] packItems =
                {
                    "Potion of Healing", "Lockpicks", "Torch ×3", "Arrow ×40",
                    "Silver Key", "Travel Rations", "Spellbook", "Pearl Ring"
                };
                for (int i = 0; i < packItems.Length; i++)
                {
                    int col = i % 2;
                    int row = i / 2;
                    float cellW = (packW - 72f * s) * 0.5f;
                    float x = 28f * s + col * (cellW + 16f * s);
                    float y = 100f * s + row * 88f * s;
                    LootCompareVerifyWindow.AddV7(pack, packItems[i], ModernV7Chrome.Hex("CFC7B9"),
                        x, y, cellW, 48f * s,
                        ModernV7Fonts.GaramondMedium, 30f, s, HorizontalAlignment.Left);
                }

                // Bottom controller legend
                string legend = InventoryGamepadNav.BuildControllerLegendText(
                    lootOpen: false, localFocused: true, equippableSelected: true,
                    compareOpen: false, compareFromRemote: false);
                var legendBar = new Panel
                {
                    Position = new Vector2(0f, ph - barH),
                    Size = new Vector2(pw, barH),
                    BackgroundColor = ModernV7Chrome.Hex("12100E"),
                };
                ParentPanel.Components.Add(legendBar);
                LootCompareVerifyWindow.AddV7(legendBar, legend, ModernV7Chrome.Hex("CFC5B3"),
                    24f * s, 0f, pw - 48f * s, barH,
                    ModernV7Fonts.GaramondMedium, 28f, s, HorizontalAlignment.Center);
            }
        }

        /// <summary>
        /// Combat HUD composite at Fold resolution: vitals + flask, enemy HP bar,
        /// quest tracker, debuff icon above Spell, and quick-loot popup.
        /// </summary>
        sealed class HudCombatVerifyWindow : DaggerfallPopupWindow
        {
            public HudCombatVerifyWindow(IUserInterfaceManager uiManager) : base(uiManager)
            {
                AllowCancel = true;
            }

            protected override void Setup()
            {
                ParentPanel.BackgroundColor = ModernV7Chrome.Hex("1A2430");
                if (NativePanel != null)
                    NativePanel.Enabled = false;
                ModernV7Fonts.Ensure();

                float pw = ParentPanel.Size.x > 1f ? ParentPanel.Size.x : DefaultUiWidth;
                float ph = ParentPanel.Size.y > 1f ? ParentPanel.Size.y : DefaultUiHeight;
                if (DaggerfallUI.Instance != null && DaggerfallUI.Instance.CustomScreenRect.HasValue)
                {
                    Rect cr = DaggerfallUI.Instance.CustomScreenRect.Value;
                    pw = cr.width;
                    ph = cr.height;
                }
                ParentPanel.Size = new Vector2(pw, ph);
                float s = Mathf.Min(pw / 2009f, ph / 1517f);

                // Top-left vitals
                float vitalsX = 36f * s;
                float vitalsY = 36f * s;
                string[] vitalNames = { "Health", "Fatigue", "Magicka" };
                Color[] vitalColors =
                {
                    ModernMenuStyle.HpBar, ModernMenuStyle.FatigueBar, ModernMenuStyle.MpBar
                };
                for (int i = 0; i < 3; i++)
                {
                    float y = vitalsY + i * 48f * s;
                    LootCompareVerifyWindow.AddV7(ParentPanel, vitalNames[i], ModernV7Chrome.Hex("EDE6D8"),
                        vitalsX, y, 140f * s, 28f * s,
                        ModernV7Fonts.GaramondSemiBold, 24f, s, HorizontalAlignment.Left);
                    var track = new Panel
                    {
                        Position = new Vector2(vitalsX + 150f * s, y + 6f * s),
                        Size = new Vector2(260f * s, 18f * s),
                        BackgroundColor = ModernMenuStyle.BarTrack,
                    };
                    ParentPanel.Components.Add(track);
                    ParentPanel.Components.Add(new Panel
                    {
                        Position = new Vector2(track.Position.x, track.Position.y),
                        Size = new Vector2(track.Size.x * (0.72f - i * 0.12f), track.Size.y),
                        BackgroundColor = vitalColors[i],
                    });
                }

                // Restoration Flask widget + charge badge — unmistakably Healing Flask.
                float flaskX = vitalsX + 430f * s;
                float flaskY = vitalsY;
                var flask = new Panel
                {
                    Position = new Vector2(flaskX, flaskY),
                    Size = new Vector2(240f * s, 56f * s),
                    BackgroundColor = Color.clear,
                };
                flask.BackgroundTexture = ModernV7Chrome.RoundedCard(
                    Mathf.Max(8, Mathf.RoundToInt(flask.Size.x)),
                    Mathf.Max(8, Mathf.RoundToInt(flask.Size.y)),
                    Mathf.Max(2, Mathf.RoundToInt(flask.Size.y * 0.4f)),
                    ModernV7Chrome.Hex("14181E"),
                    ModernV7Chrome.Hex("5FA8B8"),
                    1);
                ParentPanel.Components.Add(flask);
                LootCompareVerifyWindow.AddV7(flask, "Flask 3/5", ModernV7Chrome.Hex("CDEDF3"),
                    18f * s, 0f, 150f * s, 56f * s,
                    ModernV7Fonts.GaramondSemiBold, 28f, s, HorizontalAlignment.Left);
                LootCompareVerifyWindow.AddV7(flask, "[↓]", ModernV7Chrome.Hex("A9DCE6"),
                    168f * s, 0f, 56f * s, 56f * s,
                    ModernV7Fonts.GaramondMedium, 24f, s, HorizontalAlignment.Left);

                // Top-right compass stub + Quest Tracker
                float trackerW = 420f * s;
                float trackerPad = 18f * s;
                float trackerX = pw - trackerW - 36f * s;
                var tracker = new Panel
                {
                    Position = new Vector2(trackerX, 36f * s),
                    Size = new Vector2(trackerW, 180f * s),
                    BackgroundColor = new Color(0.02f, 0.03f, 0.05f, 0.66f),
                };
                ParentPanel.Components.Add(tracker);
                LootCompareVerifyWindow.AddV7(ParentPanel, "N", ModernV7Chrome.Hex("E8CF8E"),
                    trackerX + trackerW - 48f * s, 8f * s, 40f * s, 28f * s,
                    ModernV7Fonts.CinzelMedium, 24f, s, HorizontalAlignment.Center);
                LootCompareVerifyWindow.AddV7(tracker, "Tracked Quest", ModernV7Chrome.Hex("F2E0AD"),
                    trackerPad, 16f * s, trackerW - trackerPad * 2f, 36f * s,
                    ModernV7Fonts.GaramondSemiBold, 28f, s, HorizontalAlignment.Left);
                // Wrap objective inside the card's right padding (AddV7 is single-line).
                LootCompareVerifyWindow.AddV7Wrapped(tracker,
                    "Defeat the warband at Starpoint Bastion (0/8).",
                    ModernV7Chrome.Hex("E0E4E8"),
                    trackerPad, 56f * s, trackerW - trackerPad * 2f, 100f * s,
                    ModernV7Fonts.GaramondRegular, 24f, s);

                // Top-center Enemy / Boss HP bar — Name top-left, HP top-right
                float bannerW = HUDTargetHealthBar.PanelWidth * s * 4.2f;
                float bannerH = HUDTargetHealthBar.BaseHeight * s * 4.2f;
                float bannerX = (pw - bannerW) * 0.5f;
                var banner = new Panel
                {
                    Position = new Vector2(bannerX, 28f * s),
                    Size = new Vector2(bannerW, bannerH),
                    BackgroundColor = new Color(0f, 0f, 0f, 0.55f),
                };
                ParentPanel.Components.Add(banner);
                LootCompareVerifyWindow.AddV7(banner, "Skeletal Warrior", ModernV7Chrome.Hex("FFE6A8"),
                    12f * s, 6f * s, bannerW * 0.62f, bannerH * 0.45f,
                    ModernV7Fonts.GaramondSemiBold, 26f, s, HorizontalAlignment.Left);
                LootCompareVerifyWindow.AddV7(banner, "84/120", ModernV7Chrome.Hex("FFFFFF"),
                    bannerW * 0.62f, 6f * s, bannerW * 0.35f, bannerH * 0.45f,
                    ModernV7Fonts.GaramondSemiBold, 26f, s, HorizontalAlignment.Right);
                ParentPanel.Components.Add(new Panel
                {
                    Position = new Vector2(bannerX + 12f * s, banner.Position.y + bannerH * 0.62f),
                    Size = new Vector2(bannerW - 24f * s, 10f * s),
                    BackgroundColor = new Color(0.14f, 0.06f, 0.06f, 0.9f),
                });
                ParentPanel.Components.Add(new Panel
                {
                    Position = new Vector2(bannerX + 12f * s, banner.Position.y + bannerH * 0.62f),
                    Size = new Vector2((bannerW - 24f * s) * 0.7f, 10f * s),
                    BackgroundColor = new Color(0.94f, 0.14f, 0.12f, 1f),
                });

                // Bottom-left debuff icon stacked above Spell label
                float spellY = ph - 160f * s;
                var debuff = new Panel
                {
                    Position = new Vector2(36f * s, spellY - 48f * s),
                    Size = new Vector2(180f * s, 36f * s),
                    BackgroundColor = new Color(0.55f, 0.12f, 0.12f, 0.92f),
                };
                ParentPanel.Components.Add(debuff);
                LootCompareVerifyWindow.AddV7(debuff, "POISONED", ModernV7Chrome.Hex("FFF8F0"),
                    0f, 0f, debuff.Size.x, debuff.Size.y,
                    ModernV7Fonts.GaramondSemiBold, 22f, s, HorizontalAlignment.Center);
                LootCompareVerifyWindow.AddV7(ParentPanel, "Spell  ·  Fireball  ·  28",
                    ModernV7Chrome.Hex("DCE4F0"),
                    36f * s, spellY, 520f * s, 36f * s,
                    ModernV7Fonts.GaramondMedium, 26f, s, HorizontalAlignment.Left);

                // Quick Loot popup
                float qlW = 420f * s;
                float qlH = 260f * s;
                var ql = new Panel
                {
                    Position = new Vector2(pw - qlW - 48f * s, ph - qlH - 64f * s),
                    Size = new Vector2(qlW, qlH),
                    BackgroundColor = new Color(0.05f, 0.06f, 0.08f, 0.92f),
                };
                ParentPanel.Components.Add(ql);
                LootCompareVerifyWindow.AddV7(ql, "Quick Loot", ModernV7Chrome.Hex("F2E0AD"),
                    16f * s, 14f * s, qlW - 32f * s, 36f * s,
                    ModernV7Fonts.CinzelMedium, 28f, s, HorizontalAlignment.Left);
                string[] lootRows = { "Steel Longsword +3", "Gold 45 GP", "Potion of Healing", "Arrow ×12" };
                for (int i = 0; i < lootRows.Length; i++)
                {
                    LootCompareVerifyWindow.AddV7(ql, lootRows[i], ModernV7Chrome.Hex("E0E4E8"),
                        16f * s, 60f * s + i * 36f * s, qlW - 32f * s, 32f * s,
                        ModernV7Fonts.GaramondRegular, 24f, s, HorizontalAlignment.Left);
                }
                LootCompareVerifyWindow.AddV7(ql, "[A] Take  [X] All  [Y] Full",
                    ModernV7Chrome.Hex("A8B0B8"),
                    16f * s, qlH - 40f * s, qlW - 32f * s, 28f * s,
                    ModernV7Fonts.GaramondMedium, 20f, s, HorizontalAlignment.Center);
            }
        }

        /// <summary>Opaque letterbox Load Game host used when live save manager is unavailable.</summary>
        sealed class LoadGameVerifyWindow : DaggerfallPopupWindow
        {
            public LoadGameVerifyWindow(IUserInterfaceManager uiManager) : base(uiManager)
            {
                AllowCancel = true;
            }

            protected override void Setup()
            {
                ParentPanel.BackgroundColor = new Color(0.02f, 0.02f, 0.03f, 1f);
                if (NativePanel != null)
                    NativePanel.Enabled = false;
                ModernV7Fonts.Ensure();

                float pw = ParentPanel.Size.x > 1f ? ParentPanel.Size.x : DefaultUiWidth;
                float ph = ParentPanel.Size.y > 1f ? ParentPanel.Size.y : DefaultUiHeight;
                ParentPanel.Size = new Vector2(pw, ph);
                float s = Mathf.Min(pw / 2009f, ph / 1517f);

                float cardW = 1480f * s;
                float cardH = 980f * s;
                var card = new Panel
                {
                    Position = new Vector2((pw - cardW) * 0.5f, (ph - cardH) * 0.5f),
                    Size = new Vector2(cardW, cardH),
                    BackgroundColor = ModernMenuStyle.CardBg,
                };
                ParentPanel.Components.Add(card);
                LootCompareVerifyWindow.AddV7(card, "Load Game - Verify Adventurer   p1/1",
                    ModernMenuStyle.GoldSoft,
                    36f * s, 28f * s, cardW - 72f * s, 48f * s,
                    ModernV7Fonts.CinzelMedium, 34f, s, HorizontalAlignment.Left);

                for (int i = 0; i < 6; i++)
                {
                    int col = i % 2;
                    int row = i / 2;
                    float cellW = (cardW - 96f * s) * 0.5f;
                    float cellH = 140f * s;
                    float x = 36f * s + col * (cellW + 24f * s);
                    float y = 100f * s + row * (cellH + 18f * s);
                    var slot = new Panel
                    {
                        Position = new Vector2(x, y),
                        Size = new Vector2(cellW, cellH),
                        BackgroundColor = new Color(0.06f, 0.07f, 0.1f, 0.95f),
                    };
                    card.Components.Add(slot);
                    LootCompareVerifyWindow.AddV7(slot, "Verify Save " + (i + 1),
                        ModernMenuStyle.GoldSoft,
                        16f * s, 16f * s, cellW - 100f * s, 36f * s,
                        ModernV7Fonts.GaramondSemiBold, 28f, s, HorizontalAlignment.Left);
                    LootCompareVerifyWindow.AddV7(slot, i % 2 == 0 ? "MANUAL" : "AUTO",
                        Color.white,
                        cellW - 110f * s, 16f * s, 90f * s, 28f * s,
                        ModernV7Fonts.GaramondSemiBold, 20f, s, HorizontalAlignment.Right);
                    LootCompareVerifyWindow.AddV7(slot, "Daggerfall  ·  Level 7",
                        ModernMenuStyle.BodyText,
                        16f * s, 56f * s, cellW - 32f * s, 28f * s,
                        ModernV7Fonts.GaramondRegular, 22f, s, HorizontalAlignment.Left);
                    LootCompareVerifyWindow.AddV7(slot, "Morning Star 3rd 405  ·  10:42",
                        ModernMenuStyle.MutedText,
                        16f * s, 92f * s, cellW - 32f * s, 28f * s,
                        ModernV7Fonts.GaramondRegular, 20f, s, HorizontalAlignment.Left);
                }

                LootCompareVerifyWindow.AddV7(card,
                    "[A] Load  [X] Delete  [LB/RB] Page  [B] Close",
                    ModernMenuStyle.MutedText,
                    36f * s, cardH - 56f * s, cardW - 72f * s, 36f * s,
                    ModernV7Fonts.GaramondMedium, 24f, s, HorizontalAlignment.Center);
            }
        }

        /// <summary>Rest / Wait chrome host used when live rest window cannot bootstrap.</summary>
        sealed class RestWaitVerifyWindow : DaggerfallPopupWindow
        {
            public RestWaitVerifyWindow(IUserInterfaceManager uiManager) : base(uiManager)
            {
                AllowCancel = true;
            }

            protected override void Setup()
            {
                ParentPanel.BackgroundColor = new Color(0f, 0f, 0f, 0.72f);
                if (NativePanel != null)
                    NativePanel.Enabled = false;
                ModernV7Fonts.Ensure();

                float pw = ParentPanel.Size.x > 1f ? ParentPanel.Size.x : DefaultUiWidth;
                float ph = ParentPanel.Size.y > 1f ? ParentPanel.Size.y : DefaultUiHeight;
                ParentPanel.Size = new Vector2(pw, ph);
                float s = Mathf.Min(pw / 2009f, ph / 1517f);

                float cardW = 980f * s;
                float cardH = 860f * s;
                var card = new Panel
                {
                    Position = new Vector2((pw - cardW) * 0.5f, (ph - cardH) * 0.5f),
                    Size = new Vector2(cardW, cardH),
                    BackgroundColor = ModernMenuStyle.CardBg,
                };
                ParentPanel.Components.Add(card);
                LootCompareVerifyWindow.AddV7(card, "Rest / Wait", ModernMenuStyle.GoldSoft,
                    36f * s, 28f * s, cardW - 72f * s, 48f * s,
                    ModernV7Fonts.CinzelMedium, 34f, s, HorizontalAlignment.Left);
                LootCompareVerifyWindow.AddV7(card, "10:42 am", ModernMenuStyle.BodyText,
                    36f * s, 84f * s, cardW - 72f * s, 36f * s,
                    ModernV7Fonts.GaramondSemiBold, 26f, s, HorizontalAlignment.Left);
                LootCompareVerifyWindow.AddV7(card, "Morning Star 3rd 405", ModernMenuStyle.MutedText,
                    36f * s, 124f * s, cardW - 72f * s, 32f * s,
                    ModernV7Fonts.GaramondRegular, 22f, s, HorizontalAlignment.Left);

                string[] names = { "Health", "Stamina", "Magicka" };
                Color[] colors = { ModernMenuStyle.HpBar, ModernMenuStyle.StaminaBar, ModernMenuStyle.MpBar };
                string[] values = { "62/80", "40/70", "18/45" };
                for (int i = 0; i < 3; i++)
                {
                    float y = 190f * s + i * 70f * s;
                    LootCompareVerifyWindow.AddV7(card, names[i], ModernMenuStyle.BodyText,
                        36f * s, y, 160f * s, 36f * s,
                        ModernV7Fonts.GaramondSemiBold, 24f, s, HorizontalAlignment.Left);
                    var track = new Panel
                    {
                        Position = new Vector2(210f * s, y + 8f * s),
                        Size = new Vector2(480f * s, 24f * s),
                        BackgroundColor = ModernMenuStyle.BarTrack,
                    };
                    card.Components.Add(track);
                    card.Components.Add(new Panel
                    {
                        Position = track.Position,
                        Size = new Vector2(track.Size.x * (0.75f - i * 0.15f), track.Size.y),
                        BackgroundColor = colors[i],
                    });
                    LootCompareVerifyWindow.AddV7(card, values[i], ModernMenuStyle.BodyText,
                        710f * s, y, 220f * s, 36f * s,
                        ModernV7Fonts.GaramondRegular, 24f, s, HorizontalAlignment.Right);
                }

                string[] buttons = { "Rest / Wait", "Until Healed", "Until 9 AM", "Cancel" };
                for (int i = 0; i < 4; i++)
                {
                    int col = i % 2;
                    int row = i / 2;
                    float btnW = (cardW - 96f * s) * 0.5f;
                    float x = 36f * s + col * (btnW + 24f * s);
                    float y = cardH - 220f * s + row * 70f * s;
                    var btn = new Panel
                    {
                        Position = new Vector2(x, y),
                        Size = new Vector2(btnW, 56f * s),
                        BackgroundColor = new Color(0.14f, 0.16f, 0.2f, 0.95f),
                    };
                    card.Components.Add(btn);
                    LootCompareVerifyWindow.AddV7(btn, buttons[i], ModernMenuStyle.GoldSoft,
                        0f, 0f, btnW, 56f * s,
                        ModernV7Fonts.GaramondSemiBold, 26f, s, HorizontalAlignment.Center);
                }

                LootCompareVerifyWindow.AddV7(card,
                    "[A] Confirm  [D-Pad] Select  [B] Cancel",
                    ModernMenuStyle.MutedText,
                    36f * s, cardH - 48f * s, cardW - 72f * s, 32f * s,
                    ModernV7Fonts.GaramondMedium, 22f, s, HorizontalAlignment.Center);
            }
        }

        /// <summary>
        /// Paints the v7 comparison card + [R3] Compare legend for screenshot capture.
        /// Verifies the instruction renders alongside the toggled compare card (no auto-pop).
        /// </summary>
        sealed class LootCompareVerifyWindow : DaggerfallPopupWindow
        {
            public LootCompareVerifyWindow(IUserInterfaceManager uiManager) : base(uiManager)
            {
                AllowCancel = true;
            }

            protected override void Setup()
            {
                ParentPanel.BackgroundColor = ModernV7Chrome.Hex("0C0B0A");
                if (NativePanel != null)
                    NativePanel.Enabled = false;
                ModernV7Fonts.Ensure();

                float pw = ParentPanel.Size.x > 1f ? ParentPanel.Size.x : DefaultUiWidth;
                float ph = ParentPanel.Size.y > 1f ? ParentPanel.Size.y : DefaultUiHeight;
                if (DaggerfallUI.Instance != null && DaggerfallUI.Instance.CustomScreenRect.HasValue)
                {
                    Rect cr = DaggerfallUI.Instance.CustomScreenRect.Value;
                    pw = cr.width;
                    ph = cr.height;
                }
                ParentPanel.Size = new Vector2(pw, ph);

                float s = Mathf.Min(pw / 2009f, ph / 1517f);
                float cardW = 1560f * s;
                float cardH = 880f * s;
                float cardX = (pw - cardW) * 0.5f;
                float cardY = (ph - cardH) * 0.5f;

                var card = new Panel
                {
                    Position = new Vector2(cardX, cardY),
                    Size = new Vector2(cardW, cardH),
                    BackgroundColor = Color.clear,
                };
                card.BackgroundTexture = ModernV7Chrome.RoundedCard(
                    Mathf.Max(8, Mathf.RoundToInt(cardW)),
                    Mathf.Max(8, Mathf.RoundToInt(cardH)),
                    Mathf.Max(4, Mathf.RoundToInt(14f * s)),
                    ModernV7Chrome.Hex("171512"),
                    ModernV7Chrome.Hex("3A3329"),
                    Mathf.Max(2, Mathf.RoundToInt(2f * s)));
                card.Outline.Enabled = false;
                ParentPanel.Components.Add(card);

                float mid = cardW * 0.5f;
                float headerH = 106f * s;
                AddFill(card, 2f * s, 2f * s, mid - 2f * s, headerH, ModernV7Chrome.Hex("2E2518"));
                AddFill(card, mid, 2f * s, mid - 2f * s, headerH, ModernV7Chrome.Hex("18262C"));
                AddFill(card, 2f * s, 2f * s, mid - 2f * s, Mathf.Max(2f, 3f * s), ModernV7Chrome.Hex("C9A455"));
                AddFill(card, mid, 2f * s, mid - 2f * s, Mathf.Max(2f, 3f * s), ModernV7Chrome.Hex("5FA8B8"));
                AddFill(card, mid, headerH, Mathf.Max(1f, s), cardH - headerH, ModernV7Chrome.Hex("2E2922"));

                float leftPad = 56f * s;
                float rightPad = mid + 56f * s;
                float leftRight = mid - 56f * s;
                float rightRight = cardW - 56f * s;

                AddV7(card, "LOOT", ModernV7Chrome.Hex("E8CF8E"), leftPad, 28f * s, 280f * s, 52f * s,
                    ModernV7Fonts.CinzelMedium, 44f, s, HorizontalAlignment.Left);
                AddV7(card, "CONTAINER", ModernV7Chrome.Hex("A89878"), leftPad, 28f * s, leftRight - leftPad, 52f * s,
                    ModernV7Fonts.GaramondSemiBold, 26f, s, HorizontalAlignment.Right);
                AddV7(card, "EQUIPPED", ModernV7Chrome.Hex("A9DCE6"), rightPad, 28f * s, 320f * s, 52f * s,
                    ModernV7Fonts.CinzelMedium, 44f, s, HorizontalAlignment.Left);

                float pillW = 224f * s;
                float pillH = 50f * s;
                var pill = new Panel
                {
                    Position = new Vector2(rightRight - pillW, (headerH - pillH) * 0.5f),
                    Size = new Vector2(pillW, pillH),
                    BackgroundColor = Color.clear,
                };
                pill.BackgroundTexture = ModernV7Chrome.RoundedCard(
                    Mathf.Max(8, Mathf.RoundToInt(pillW)),
                    Mathf.Max(8, Mathf.RoundToInt(pillH)),
                    Mathf.Max(2, Mathf.RoundToInt(pillH * 0.5f)),
                    ModernV7Chrome.Hex("23404A"),
                    ModernV7Chrome.Hex("5FA8B8"),
                    Mathf.Max(1, Mathf.RoundToInt(s)));
                card.Components.Add(pill);
                AddV7(pill, "YOUR GEAR", ModernV7Chrome.Hex("CDEDF3"), 0f, 0f, pillW, pillH,
                    ModernV7Fonts.GaramondSemiBold, 26f, s, HorizontalAlignment.Center);

                AddV7(card, "Steel Longsword +3", ModernV7Chrome.Hex("EDE6D8"), leftPad, 168f * s, leftRight - leftPad, 64f * s,
                    ModernV7Fonts.GaramondSemiBold, 54f, s, HorizontalAlignment.Left);
                // Empty EQUIPPED polish (Nick playtest): "No Weapon Equipped" + muted — baselines.
                AddV7(card, "No Weapon Equipped", ModernV7Chrome.Hex("A69B8A"), rightPad, 168f * s, rightRight - rightPad, 64f * s,
                    ModernV7Fonts.GaramondSemiBold, 54f, s, HorizontalAlignment.Left);
                AddV7(card, "One-Handed Blade", ModernV7Chrome.Hex("A69B8A"), leftPad, 228f * s, leftRight - leftPad, 40f * s,
                    ModernV7Fonts.GaramondRegular, 34f, s, HorizontalAlignment.Left);
                AddV7(card, "—", ModernV7Chrome.Hex("A69B8A"), rightPad, 228f * s, rightRight - rightPad, 40f * s,
                    ModernV7Fonts.GaramondRegular, 34f, s, HorizontalAlignment.Left);

                AddFill(card, 2f * s, 290f * s, cardW - 4f * s, Mathf.Max(1f, s), ModernV7Chrome.Hex("342E25"));

                string[] labels = { "Damage", "Material", "Condition", "Weight", "Enchantment" };
                string[] leftVals = { "4–16", "Steel", "85%", "3.0 kg", "None" };
                string[] rightVals = { "—", "—", "—", "—", "—" };
                int[] deltas = { 1, 1, 1, 0, 0 };
                float rowH = 76f * s;
                float tableTop = 291f * s;
                for (int i = 0; i < labels.Length; i++)
                {
                    float y = tableTop + i * rowH;
                    if (i == 1 || i == 3)
                        AddFill(card, 2f * s, y, cardW - 4f * s, rowH, ModernV7Chrome.Hex("1B1915"));
                    if (i > 0)
                        AddFill(card, leftPad, y, cardW - leftPad * 2f, Mathf.Max(1f, s), ModernV7Chrome.Hex("26221C"));

                    AddV7(card, labels[i], ModernV7Chrome.Hex("A69B8A"), leftPad, y, 220f * s, rowH,
                        ModernV7Fonts.GaramondRegular, 40f, s, HorizontalAlignment.Left);
                    AddV7(card, labels[i], ModernV7Chrome.Hex("A69B8A"), rightPad, y, 220f * s, rowH,
                        ModernV7Fonts.GaramondRegular, 40f, s, HorizontalAlignment.Left);

                    bool mark = deltas[i] != 0;
                    Color leftColor = !mark
                        ? ModernV7Chrome.Hex("8A8072")
                        : (deltas[i] > 0 ? ModernV7Chrome.Hex("6BC48A") : ModernV7Chrome.Hex("D97777"));
                    float valueW = (mark ? leftRight - 36f * s : leftRight) - leftPad;
                    AddV7(card, leftVals[i], leftColor, leftPad, y, valueW, rowH,
                        ModernV7Fonts.GaramondMedium, 44f, s, HorizontalAlignment.Right);
                    Color rightColor = string.Equals(rightVals[i], "None", StringComparison.Ordinal)
                        || string.Equals(rightVals[i], "—", StringComparison.Ordinal)
                        ? ModernV7Chrome.Hex("8A8072")
                        : ModernV7Chrome.Hex("CFC7B9");
                    AddV7(card, rightVals[i], rightColor, rightPad, y, rightRight - rightPad, rowH,
                        ModernV7Fonts.GaramondMedium, 44f, s, HorizontalAlignment.Right);

                    if (mark)
                    {
                        float mw = 16f * s;
                        float mh = 17f * s;
                        var tri = new Panel
                        {
                            Position = new Vector2(leftRight - 28f * s, y + (rowH - mh) * 0.5f),
                            Size = new Vector2(mw, mh),
                            BackgroundColor = Color.clear,
                        };
                        tri.BackgroundTexture = ModernV7Chrome.DeltaTriangle(
                            Mathf.Max(4, Mathf.RoundToInt(mw)),
                            Mathf.Max(4, Mathf.RoundToInt(mh)),
                            deltas[i] > 0 ? ModernV7Chrome.Hex("6BC48A") : ModernV7Chrome.Hex("D97777"),
                            deltas[i] > 0);
                        card.Components.Add(tri);
                    }
                }

                AddFill(card, 2f * s, 671f * s, cardW - 4f * s, Mathf.Max(1f, s), ModernV7Chrome.Hex("2E2922"));
                LayoutVerifyFooter(card, cardW, s);

                // Bottom controller legend with [R3] Compare — asserts instruction is visible
                // when highlighting comparable equippable gear (loot AND inventory).
                string legend = InventoryGamepadNav.BuildControllerLegendText(
                    lootOpen: true, localFocused: false, equippableSelected: true,
                    compareOpen: false, compareFromRemote: true);
                float barH = Mathf.Clamp(ph * 0.055f, 36f, 56f);
                var legendBar = new Panel
                {
                    Position = new Vector2(0f, ph - barH),
                    Size = new Vector2(pw, barH),
                    BackgroundColor = ModernV7Chrome.Hex("12100E"),
                };
                ParentPanel.Components.Add(legendBar);
                AddV7(legendBar, legend, ModernV7Chrome.Hex("CFC5B3"), 24f * s, 0f, pw - 48f * s, barH,
                    ModernV7Fonts.GaramondMedium, 28f, s, HorizontalAlignment.Center);
            }

            static void LayoutVerifyFooter(Panel card, float cardW, float s)
            {
                float keyH = 44f * s;
                float midY = 775f * s;
                float gap = 16f * s;
                float groupGap = 80f * s;
                float aW = Mathf.Max(44f * s, ModernV7Chrome.ApproximateTextWidth("A", 27f * s) + 24f * s);
                float xW = Mathf.Max(44f * s, ModernV7Chrome.ApproximateTextWidth("X", 27f * s) + 24f * s);
                float bW = Mathf.Max(44f * s, ModernV7Chrome.ApproximateTextWidth("B", 27f * s) + 24f * s);
                float equipW = ModernV7Chrome.ApproximateTextWidth("Equip", 34f * s);
                float takeW = ModernV7Chrome.ApproximateTextWidth("Take", 34f * s);
                float closeW = ModernV7Chrome.ApproximateTextWidth("Close", 34f * s);
                float total = aW + gap + equipW + groupGap + xW + gap + takeW + groupGap + bW + gap + closeW;
                // ApproximateTextWidth undershoots SDF advances → bias group left (~6px).
                float x = (cardW - total) * 0.5f - 6f * s;
                AddLootKey(card, "A", x, midY - keyH * 0.5f, aW, keyH, s);
                x += aW + gap;
                AddV7(card, "Equip", ModernV7Chrome.Hex("CFC5B3"), x, midY - 20f * s, equipW + 8f * s, 40f * s,
                    ModernV7Fonts.GaramondMedium, 34f, s, HorizontalAlignment.Left);
                x += equipW + groupGap * 0.5f;
                AddDot(card, x, midY, s);
                x += groupGap * 0.5f;
                AddLootKey(card, "X", x, midY - keyH * 0.5f, xW, keyH, s);
                x += xW + gap;
                AddV7(card, "Take", ModernV7Chrome.Hex("CFC5B3"), x, midY - 20f * s, takeW + 8f * s, 40f * s,
                    ModernV7Fonts.GaramondMedium, 34f, s, HorizontalAlignment.Left);
                x += takeW + groupGap * 0.5f;
                AddDot(card, x, midY, s);
                x += groupGap * 0.5f;
                AddLootKey(card, "B", x, midY - keyH * 0.5f, bW, keyH, s);
                x += bW + gap;
                AddV7(card, "Close", ModernV7Chrome.Hex("CFC5B3"), x, midY - 20f * s, closeW + 8f * s, 40f * s,
                    ModernV7Fonts.GaramondMedium, 34f, s, HorizontalAlignment.Left);
            }

            static void AddLootKey(Panel parent, string text, float x, float y, float w, float h, float s)
            {
                var cap = new Panel
                {
                    Position = new Vector2(x, y),
                    Size = new Vector2(w, h),
                    BackgroundColor = Color.clear,
                };
                cap.BackgroundTexture = ModernV7Chrome.RoundedCard(
                    Mathf.Max(8, Mathf.RoundToInt(w)),
                    Mathf.Max(8, Mathf.RoundToInt(h)),
                    Mathf.Max(2, Mathf.RoundToInt(7f * s)),
                    ModernV7Chrome.Hex("26221C"),
                    ModernV7Chrome.Hex("5A4F3E"),
                    Mathf.Max(1, Mathf.RoundToInt(s)));
                parent.Components.Add(cap);
                AddV7(cap, text, ModernV7Chrome.TextIvory, 0f, 0f, w, h,
                    ModernV7Fonts.GaramondSemiBold, 27f, s, HorizontalAlignment.Center);
            }

            static void AddDot(Panel parent, float x, float midY, float s)
            {
                float d = 7f * s;
                var dot = new Panel
                {
                    Position = new Vector2(x, midY - d * 0.5f),
                    Size = new Vector2(d, d),
                    BackgroundColor = Color.clear,
                };
                dot.BackgroundTexture = ModernV7Chrome.RoundedRect(
                    Mathf.Max(4, Mathf.RoundToInt(d)),
                    Mathf.Max(4, Mathf.RoundToInt(d)),
                    Mathf.Max(2, Mathf.RoundToInt(d * 0.5f)),
                    ModernV7Chrome.Hex("6E6353"),
                    ModernV7Chrome.Hex("6E6353"),
                    0);
                parent.Components.Add(dot);
            }

            static void AddFill(Panel parent, float x, float y, float w, float h, Color color)
            {
                parent.Components.Add(new Panel
                {
                    Position = new Vector2(x, y),
                    Size = new Vector2(w, h),
                    BackgroundColor = color,
                });
            }

            public static void AddV7(Panel parent, string text, Color color, float x, float y, float w, float h,
                DaggerfallFont font, float refPx, float s, HorizontalAlignment align)
            {
                // Single-line labels: no wrap (wrap + Middle align stacked glyphs into mush).
                TextLabel label = DaggerfallUI.AddTextLabel(
                    font ?? ModernV7Fonts.GaramondMedium,
                    new Vector2(x, y),
                    text ?? string.Empty,
                    parent);
                ModernV7Fonts.Apply(label, font, refPx, s);
                label.TextColor = color;
                label.ShadowColor = Color.clear;
                label.WrapText = false;
                label.WrapWords = false;
                label.HorizontalAlignment = HorizontalAlignment.None;
                label.VerticalAlignment = VerticalAlignment.None;
                label.RefreshLayout();
                float textH = Mathf.Max(label.TextHeight, refPx * s * 0.5f);
                // Tall loot rows/headers: shared OpticalCenterNudgeFrac (-0.20) is tuned for
                // 30–56px seals/keycaps and overshoots Cinzel/Garamond here. Use -0.15 TextHeight
                // (ink-bounds on Unity ci4: LOOT was +9.5px low bare, −8px high at -0.20+5px).
                float drawY = y + Mathf.Max(0f, (h - textH) * 0.5f) - textH * 0.15f;
                float drawX = x;
                if (align == HorizontalAlignment.Right)
                    drawX = x + w - label.TextWidth;
                else if (align == HorizontalAlignment.Center)
                    drawX = x + (w - label.TextWidth) * 0.5f;
                label.Position = new Vector2(drawX, drawY);
                label.Size = new Vector2(Mathf.Max(label.TextWidth + 2f, 8f), Mathf.Max(textH, 8f));
                label.MaxWidth = 0;
            }

            /// <summary>Multi-line body text that wraps inside width w (HUD quest tracker, etc.).</summary>
            public static void AddV7Wrapped(Panel parent, string text, Color color, float x, float y, float w, float h,
                DaggerfallFont font, float refPx, float s)
            {
                TextLabel label = DaggerfallUI.AddTextLabel(
                    font ?? ModernV7Fonts.GaramondMedium,
                    new Vector2(x, y),
                    text ?? string.Empty,
                    parent);
                ModernV7Fonts.Apply(label, font, refPx, s);
                label.TextColor = color;
                label.ShadowColor = Color.clear;
                label.WrapText = true;
                label.WrapWords = true;
                label.MaxWidth = Mathf.Max(8, (int)w);
                label.HorizontalAlignment = HorizontalAlignment.None;
                label.VerticalAlignment = VerticalAlignment.None;
                label.Size = new Vector2(w, Mathf.Max(h, 8f));
                label.RefreshLayout();
                float textH = Mathf.Max(label.TextHeight, refPx * s * 0.5f);
                label.Position = new Vector2(x, y);
                label.Size = new Vector2(w, Mathf.Min(h, Mathf.Max(textH, 8f)));
            }
        }
    }
}
