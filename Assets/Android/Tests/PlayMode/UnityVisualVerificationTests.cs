// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DaggerfallWorkshop.Game.Tests.PlayMode
{
    /// <summary>
    /// PlayMode entry points for CI visual verification.
    /// Lives in a TestAssemblies asmdef and bridges into Assembly-CSharp via reflection
    /// so the suite compiles without requiring a game-code asmdef refactor.
    /// Supports VERIFY_MODE=full|ui-only|single-camp (and VERIFY_CAMP_ID for single-camp).
    /// </summary>
    public class UnityVisualVerificationTests
    {
        const string RunnerTypeName = "DaggerfallWorkshop.Game.UnityVisualVerificationRunner, Assembly-CSharp";

        [UnitySetUp]
        public IEnumerator UnitySetUp()
        {
            // DFU systems Error-log (and throw) when Player/MainCamera are incomplete.
            // Quiesce ambient bootstraps + seed a complete stub BEFORE any yield so
            // LateUpdate cannot race LogAssert.
            LogAssert.ignoreFailingMessages = true;
            InvokeRunnerStatic("QuiesceAmbientSystems");
            InvokeRunnerStatic("EnsureVerifyPlayerAndCamera");
            yield return null;
            // Re-assert after the first frame — UTF LogScopes can reset the flag.
            LogAssert.ignoreFailingMessages = true;
        }

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            // Keep ambient systems quiet and LogAssert ignored; do not yield a frame
            // (a TearDown yield lets LateUpdate Error-log after the test body).
            LogAssert.ignoreFailingMessages = true;
            InvokeRunnerStatic("QuiesceAmbientSystems");
            yield break;
        }

        // Matches OpenCampLayoutCatalog.LayoutCount / Phase 2 zone catalog size.
        const int ExpectedCampLayoutCount = 64;

        // Screenshot-capture set (overview/ground/entrance PNGs).
        static readonly string[] ScreenshotCampIds =
        {
            "land_01_falcon_crescent",
            "land_12_starpoint_bastion",
            "compact_04_diamond_toll_redoubt",
            "fort_01_ironwatch_redoubt",
        };

        [UnityTest]
        [Timeout(1500000)] // 25 minutes — full 64-camp bulk audit + UI/screenshots
        public IEnumerator VisualVerification_ProducesScreenshotsAndReport()
        {
            LogAssert.ignoreFailingMessages = true;
            InvokeRunnerStatic("QuiesceAmbientSystems");
            InvokeRunnerStatic("EnsureVerifyPlayerAndCamera");

            Type runnerType = Type.GetType(RunnerTypeName);
            Assert.IsNotNull(runnerType, "UnityVisualVerificationRunner missing from Assembly-CSharp");

            string verifyMode = ResolveModeForAssertions();
            bool uiOnly = string.Equals(verifyMode, "ui-only", StringComparison.OrdinalIgnoreCase);
            bool singleCamp = string.Equals(verifyMode, "single-camp", StringComparison.OrdinalIgnoreCase);
            string verifyCampId = Environment.GetEnvironmentVariable("VERIFY_CAMP_ID") ?? string.Empty;
            if (string.IsNullOrEmpty(verifyCampId))
                verifyCampId = FindCommandLineValue("-dfuVerifyCampId") ?? string.Empty;
            if (string.IsNullOrEmpty(verifyCampId) || verifyCampId == "_" || verifyCampId == "none")
                verifyCampId = "land_12_starpoint_bastion";

            string outputDir = Environment.GetEnvironmentVariable("DFU_VERIFY_OUTPUT_DIR");
            if (string.IsNullOrEmpty(outputDir))
                outputDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "verification-artifacts"));
            Directory.CreateDirectory(outputDir);

            var go = new GameObject("UnityVisualVerificationRunner");
            Component runner = go.AddComponent(runnerType);
            Assert.IsNotNull(runner, "Failed to AddComponent UnityVisualVerificationRunner");

            MethodInfo runMethod = runnerType.GetMethod(
                "RunAllCoroutine",
                BindingFlags.Instance | BindingFlags.Public);
            Assert.IsNotNull(runMethod, "RunAllCoroutine not found");

            IEnumerator routine = runMethod.Invoke(runner, new object[] { outputDir }) as IEnumerator;
            Assert.IsNotNull(routine, "RunAllCoroutine did not return IEnumerator");
            yield return routine;

            PropertyInfo statusProp = runnerType.GetProperty("Status");
            PropertyInfo errorProp = runnerType.GetProperty("LastError");
            PropertyInfo criticalProp = runnerType.GetProperty("CriticalSetupFailed");
            PropertyInfo reportProp = runnerType.GetProperty("ReportPath");

            object status = statusProp != null ? statusProp.GetValue(runner, null) : null;
            bool critical = criticalProp != null && (bool)criticalProp.GetValue(runner, null);
            string lastError = errorProp != null ? errorProp.GetValue(runner, null) as string : null;
            string reportPath = reportProp != null ? reportProp.GetValue(runner, null) as string : null;

            Assert.IsFalse(critical, "Critical verification setup failed: " + lastError);
            Assert.IsFalse(
                status != null && status.ToString() == "Failed",
                "Verification runner failed: " + lastError);

            Assert.IsFalse(string.IsNullOrEmpty(reportPath), "ReportPath empty");
            Assert.IsTrue(File.Exists(reportPath), "verification_report.json missing at " + reportPath);

            string reportText = File.ReadAllText(reportPath);
            Assert.IsTrue(
                reportText.Contains("OpenCampLayoutCatalog loaded " + ExpectedCampLayoutCount + " v8 zones"),
                "Report must assert OpenCampLayoutCatalog loaded all " + ExpectedCampLayoutCount
                + " v8 zones with zero fallback");
            Assert.IsTrue(
                reportText.Contains("OpenCampLayoutCatalog notes OK: 185/185")
                || reportText.Contains("notes OK: 185/185"),
                "Report must assert cleaned v8 catalog has 185 notes across 64 zones");

            string[] expectedUi =
            {
                "ui_contract_board.png",
                "ui_chronicle_active.png",
                "ui_chronicle_contracts.png",
                "ui_chronicle_deeds_relics.png",
                "ui_chronicle_standing_law.png",
                "ui_inventory_full.png",
                "ui_loot_compare.png",
                "ui_bestiary.png",
                "ui_pause_menu.png",
                "ui_load_game.png",
                "ui_rest_wait.png",
                "ui_hud_combat.png",
            };
            for (int i = 0; i < expectedUi.Length; i++)
            {
                Assert.IsTrue(
                    File.Exists(Path.Combine(outputDir, expectedUi[i])),
                    "Missing UI screenshot: " + expectedUi[i]);
            }

            Assert.IsTrue(
                reportText.Contains("\"verifyMode\":\"" + verifyMode + "\"")
                || reportText.Contains("\"verifyMode\": \"" + verifyMode + "\""),
                "Report missing verifyMode=" + verifyMode);
            Assert.IsTrue(reportText.Contains("uiPanelsChecked"), "Report missing uiPanelsChecked");
            Assert.IsTrue(reportText.Contains("uiLayoutIssues"), "Report missing uiLayoutIssues");
            Assert.IsTrue(reportText.Contains("v7Fonts"), "Report missing v7Fonts");

            // Nick Chronicle UI: Deeds & Relics title/body gap + Standing & Law two-column factions.
            Assert.IsTrue(
                reportText.Contains("Chronicle Deeds & Relics title/body:"),
                "Report missing Deeds & Relics title/body assertion");
            Assert.IsTrue(
                reportText.Contains("Chronicle Standing & Law title/body:"),
                "Report missing Standing & Law title/body assertion");
            Assert.IsTrue(
                reportText.Contains("Chronicle Standing & Law faction columns:"),
                "Report missing Standing & Law faction column assertion");
            Assert.IsTrue(
                reportText.Contains("Chronicle empty Contracts Local Board hint: ok"),
                "Report missing empty Contracts Local Board hint assertion");

            // Direct loot Equip, ladder landing, and 3-ward section spread (Nick gameplay bundle).
            Assert.IsTrue(
                reportText.Contains("Direct loot Equip:"),
                "Report missing Direct loot Equip assertion");
            Assert.IsTrue(
                reportText.Contains("Open-camp ladder landing:"),
                "Report missing open-camp ladder landing assertion");
            Assert.IsTrue(
                reportText.Contains("Open-camp 3-ward spread:"),
                "Report missing open-camp 3-ward spread assertion");
            Assert.IsTrue(
                reportText.Contains("Dungeon objective spread:"),
                "Report missing dungeon objective spread assertion");

            Assert.IsFalse(
                reportText.Contains("\"criticalSetupFailed\": true")
                || reportText.Contains("\"criticalSetupFailed\":true"),
                "criticalSetupFailed must be false");

            string[] runtimeChecks =
            {
                "gold_loot",
                "jacari_forbidden_gear",
                "jacari_forbidden_shields",
                "jacari_quickstart_preset",
                "vincent_dragon_pact_catalog",
                "vincent_dragon_pact_runtime",
                "quest_untrack_stays_hidden",
                "flask_math",
                "regen_cap",
                "combat_potion_block",
                "quest_tracker_policy",
                "bestiary_blank",
                "telemetry_background",
            };
            for (int i = 0; i < runtimeChecks.Length; i++)
                StringAssert.Contains(runtimeChecks[i] + " PASS", reportText);
            Match gameplayFailures = Regex.Match(reportText, "\"gameplayFailures\"\\s*:\\s*\\[(.*)\\]");
            Assert.IsTrue(gameplayFailures.Success, "Report missing gameplayFailures");
            Assert.AreEqual(string.Empty, gameplayFailures.Groups[1].Value.Trim(), "Gameplay regression checks failed");

            int uiLayoutIssues = CountJsonArrayItems(reportText, "uiLayoutIssues");
            Assert.AreEqual(0, uiLayoutIssues, "uiLayoutIssues must be 0");

            if (uiOnly)
            {
                Match emptyCamps = Regex.Match(reportText, "\"camps\"\\s*:\\s*\\[\\s*\\]");
                Assert.IsTrue(
                    emptyCamps.Success || ExtractAllCampLayoutIds(reportText).Length == 0,
                    "ui-only mode must not audit camps");
                Assert.IsFalse(
                    File.Exists(Path.Combine(outputDir, "camp_land_12_starpoint_bastion_overview.png")),
                    "ui-only must not write camp 3D screenshots");
                yield break;
            }

            // Camp screenshot expectations.
            string[] angles = { "overview", "ground", "entrance" };
            if (singleCamp)
            {
                for (int a = 0; a < angles.Length; a++)
                {
                    string fileName = "camp_" + verifyCampId + "_" + angles[a] + ".png";
                    Assert.IsTrue(
                        File.Exists(Path.Combine(outputDir, fileName)),
                        "Missing single-camp screenshot: " + fileName);
                }
            }
            else
            {
                for (int c = 0; c < ScreenshotCampIds.Length; c++)
                {
                    for (int a = 0; a < angles.Length; a++)
                    {
                        string fileName = "camp_" + ScreenshotCampIds[c] + "_" + angles[a] + ".png";
                        Assert.IsTrue(
                            File.Exists(Path.Combine(outputDir, fileName)),
                            "Missing camp screenshot: " + fileName);
                    }
                }
            }

            Assert.IsTrue(reportText.Contains("\"arrival\""), "Report missing arrival checks");
            Assert.IsTrue(reportText.Contains("floatingObjects"), "Report missing floatingObjects");
            Assert.IsTrue(reportText.Contains("doorIssues"), "Report missing doorIssues");
            Assert.IsTrue(reportText.Contains("patrolStalls"), "Report missing patrolStalls");
            Assert.IsTrue(reportText.Contains("aiStatesOk"), "Report missing aiStatesOk");

            // Wilderness fast-travel arrival path: v8 camp at tile center + 35 m exterior approach
            // (regression for playtest_20261230_224035 empty Beast Lair at Origin 0,0).
            Assert.IsTrue(
                reportText.Contains("\"wildernessArrival\""),
                "Report missing wildernessArrival audit");
            Assert.IsFalse(
                reportText.Contains("\"wildernessArrival\": null")
                || reportText.Contains("\"wildernessArrival\":null"),
                "wildernessArrival must not be null outside ui-only");
            Assert.IsTrue(
                reportText.Contains("\"passed\":true")
                || reportText.Contains("\"passed\": true"),
                "wildernessArrival.passed must be true");
            Assert.IsTrue(
                reportText.Contains("WildernessArrival OK"),
                "uiSection must record WildernessArrival OK");

            // Sloped-terrain pad + fast CampLocalAStarNav on a large fortified camp.
            Assert.IsTrue(
                reportText.Contains("\"terrainPadNav\""),
                "Report missing terrainPadNav audit");
            Assert.IsFalse(
                reportText.Contains("\"terrainPadNav\": null")
                || reportText.Contains("\"terrainPadNav\":null"),
                "terrainPadNav must not be null outside ui-only");
            Assert.IsTrue(
                reportText.Contains("TerrainPadNav OK"),
                "uiSection must record TerrainPadNav OK");
            Assert.IsTrue(
                reportText.Contains("\"restoredHeightOk\":true")
                || reportText.Contains("\"restoredHeightOk\": true"),
                "terrainPadNav.restoredHeightOk must be true");
            Assert.IsTrue(
                reportText.Contains("\"navFastEnough\":true")
                || reportText.Contains("\"navFastEnough\": true"),
                "terrainPadNav.navFastEnough must be true");
            Assert.IsTrue(
                reportText.Contains("\"floatingCount\":0")
                || reportText.Contains("\"floatingCount\": 0"),
                "terrainPadNav.floatingCount must be 0");

            string[] campIds = ExtractAllCampLayoutIds(reportText);
            if (singleCamp)
            {
                Assert.AreEqual(1, campIds.Length, "single-camp mode should audit exactly one camp");
                Assert.AreEqual(verifyCampId, campIds[0], "single-camp audited unexpected layout");
            }
            else
            {
                Assert.GreaterOrEqual(
                    campIds.Length,
                    ExpectedCampLayoutCount,
                    "Expected ≥" + ExpectedCampLayoutCount + " camp audits, got " + campIds.Length);
            }

            for (int c = 0; c < campIds.Length; c++)
            {
                string campId = campIds[c];
                string campBlock = ExtractCampBlock(reportText, campId);
                Assert.IsFalse(string.IsNullOrEmpty(campBlock), "Missing camp audit: " + campId);
                Assert.AreEqual(0, CountJsonArrayItems(campBlock, "floatingObjects"),
                    campId + ": floatingObjects must be 0");
                Assert.AreEqual(0, CountJsonArrayItems(campBlock, "doorIssues"),
                    campId + ": doorIssues must be 0");
                Assert.AreEqual(0, CountJsonArrayItems(campBlock, "patrolStalls"),
                    campId + ": patrolStalls must be 0");
                Assert.IsFalse(
                    campBlock.Contains("\"flagged\": true") || campBlock.Contains("\"flagged\":true"),
                    campId + ": arrival.flagged must be false");
                Assert.IsFalse(
                    campBlock.Contains("\"aiStatesOk\": false") || campBlock.Contains("\"aiStatesOk\":false"),
                    campId + ": aiStatesOk must be true");
            }

            if (!singleCamp)
            {
                for (int c = 0; c < ScreenshotCampIds.Length; c++)
                {
                    Assert.IsFalse(
                        string.IsNullOrEmpty(ExtractCampBlock(reportText, ScreenshotCampIds[c])),
                        "Missing screenshot-set camp audit: " + ScreenshotCampIds[c]);
                }
            }
        }

        static string ResolveModeForAssertions()
        {
            // Prefer env; fall back to -dfuVerifyMode (game-ci Docker may omit env forwarding).
            string raw = Environment.GetEnvironmentVariable("VERIFY_MODE");
            if (string.IsNullOrEmpty(raw))
                raw = FindCommandLineValue("-dfuVerifyMode");
            if (string.IsNullOrEmpty(raw))
                return "full";
            string normalized = raw.Trim().ToLowerInvariant().Replace('_', '-');
            if (normalized == "ui" || normalized == "uionly" || normalized == "ui-only")
                return "ui-only";
            if (normalized == "single" || normalized == "singlecamp" || normalized == "single-camp")
                return "single-camp";
            return "full";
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

        static string[] ExtractAllCampLayoutIds(string json)
        {
            if (string.IsNullOrEmpty(json))
                return Array.Empty<string>();

            var ids = new System.Collections.Generic.List<string>(ExpectedCampLayoutCount);
            const string key = "\"layoutId\"";
            int searchFrom = 0;
            while (searchFrom < json.Length)
            {
                int keyIdx = json.IndexOf(key, searchFrom, StringComparison.Ordinal);
                if (keyIdx < 0)
                    break;
                int colon = json.IndexOf(':', keyIdx + key.Length);
                if (colon < 0)
                    break;
                int q1 = json.IndexOf('"', colon + 1);
                if (q1 < 0)
                    break;
                int q2 = json.IndexOf('"', q1 + 1);
                if (q2 < 0)
                    break;
                string id = json.Substring(q1 + 1, q2 - q1 - 1);
                if (!string.IsNullOrEmpty(id))
                    ids.Add(id);
                searchFrom = q2 + 1;
            }
            return ids.ToArray();
        }

        static int CountJsonArrayItems(string json, string key)
        {
            string needle = "\"" + key + "\"";
            int keyIdx = json.IndexOf(needle, StringComparison.Ordinal);
            if (keyIdx < 0)
                return -1;
            int bracket = json.IndexOf('[', keyIdx);
            if (bracket < 0)
                return -1;
            int depth = 0;
            int items = 0;
            bool inString = false;
            bool escape = false;
            for (int i = bracket; i < json.Length; i++)
            {
                char ch = json[i];
                if (inString)
                {
                    if (escape) escape = false;
                    else if (ch == '\\') escape = true;
                    else if (ch == '"') inString = false;
                    continue;
                }
                if (ch == '"') { inString = true; continue; }
                if (ch == '[')
                {
                    depth++;
                    continue;
                }
                if (ch == ']')
                {
                    depth--;
                    if (depth == 0)
                        return items;
                    continue;
                }
                if (depth == 1 && ch == '{')
                    items++;
            }
            return items;
        }

        static string ExtractCampBlock(string json, string layoutId)
        {
            string needle = "\"layoutId\": \"" + layoutId + "\"";
            int idx = json.IndexOf(needle, StringComparison.Ordinal);
            if (idx < 0)
            {
                needle = "\"layoutId\":\"" + layoutId + "\"";
                idx = json.IndexOf(needle, StringComparison.Ordinal);
            }
            if (idx < 0)
                return null;
            // Walk back to owning '{'
            int start = idx;
            while (start > 0 && json[start] != '{')
                start--;
            int depth = 0;
            for (int i = start; i < json.Length; i++)
            {
                if (json[i] == '{') depth++;
                else if (json[i] == '}')
                {
                    depth--;
                    if (depth == 0)
                        return json.Substring(start, i - start + 1);
                }
            }
            return null;
        }

        static void InvokeRunnerStatic(string methodName)
        {
            try
            {
                Type runnerType = Type.GetType(RunnerTypeName);
                if (runnerType == null)
                    return;
                MethodInfo mi = runnerType.GetMethod(methodName, BindingFlags.Public | BindingFlags.Static);
                if (mi == null)
                    return;
                mi.Invoke(null, null);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[UnityVisualVerificationTests] " + methodName + " failed: " + ex.Message);
            }
        }
    }
}
