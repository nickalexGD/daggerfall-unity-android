// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DaggerfallWorkshop.Game.Tests.PlayMode
{
    /// <summary>
    /// PlayMode entry points for CI visual verification.
    /// Lives in a TestAssemblies asmdef and bridges into Assembly-CSharp via reflection
    /// so the suite compiles without requiring a game-code asmdef refactor.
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

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator VisualVerification_ProducesScreenshotsAndReport()
        {
            LogAssert.ignoreFailingMessages = true;
            InvokeRunnerStatic("QuiesceAmbientSystems");
            InvokeRunnerStatic("EnsureVerifyPlayerAndCamera");

            Type runnerType = Type.GetType(RunnerTypeName);
            Assert.IsNotNull(runnerType, "UnityVisualVerificationRunner missing from Assembly-CSharp");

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

            string[] expectedUi =
            {
                "ui_contract_board.png",
                "ui_chronicle_journal.png",
                "ui_loot_compare.png",
            };
            for (int i = 0; i < expectedUi.Length; i++)
            {
                Assert.IsTrue(
                    File.Exists(Path.Combine(outputDir, expectedUi[i])),
                    "Missing UI screenshot: " + expectedUi[i]);
            }

            string reportText = File.ReadAllText(reportPath);
            Assert.IsTrue(reportText.Contains("\"arrival\""), "Report missing arrival checks");
            Assert.IsTrue(reportText.Contains("floatingObjects"), "Report missing floatingObjects");
            Assert.IsTrue(reportText.Contains("doorIssues"), "Report missing doorIssues");
            Assert.IsTrue(reportText.Contains("patrolStalls"), "Report missing patrolStalls");

            // Hard gates — must match verification_report.json acceptance criteria.
            Assert.IsFalse(
                reportText.Contains("\"criticalSetupFailed\": true")
                || reportText.Contains("\"criticalSetupFailed\":true"),
                "criticalSetupFailed must be false");

            int uiLayoutIssues = CountJsonArrayItems(reportText, "uiLayoutIssues");
            Assert.AreEqual(0, uiLayoutIssues, "uiLayoutIssues must be 0");

            string[] camps =
            {
                "land_12_starpoint_bastion",
                "compact_04_diamond_toll_redoubt",
                "fort_01_ironwatch_redoubt",
            };
            for (int c = 0; c < camps.Length; c++)
            {
                string campBlock = ExtractCampBlock(reportText, camps[c]);
                Assert.IsFalse(string.IsNullOrEmpty(campBlock), "Missing camp audit: " + camps[c]);
                Assert.AreEqual(0, CountJsonArrayItems(campBlock, "floatingObjects"),
                    camps[c] + ": floatingObjects must be 0");
                Assert.AreEqual(0, CountJsonArrayItems(campBlock, "doorIssues"),
                    camps[c] + ": doorIssues must be 0");
                Assert.AreEqual(0, CountJsonArrayItems(campBlock, "patrolStalls"),
                    camps[c] + ": patrolStalls must be 0");
                Assert.IsFalse(
                    campBlock.Contains("\"flagged\": true") || campBlock.Contains("\"flagged\":true"),
                    camps[c] + ": arrival.flagged must be false");
            }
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
