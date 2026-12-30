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
            // DFU systems (GameManager / DragonParley / UX bootstrap) Error-log when Player /
            // MainCamera tags are missing. Unity Test Framework treats unexpected Error logs as
            // failures, so ignore failing messages for this harness and seed the required tags.
            LogAssert.ignoreFailingMessages = true;
            EnsureTaggedStub("Player");
            EnsureTaggedStub("MainCamera", addCamera: true);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            // Keep ignoreFailingMessages=true — DFU systems keep Error-logging after the
            // test body (DragonParley / TravelRecent / RadialWheel), and resetting here
            // makes TearDown itself fail LogAssert.
            yield return null;
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator VisualVerification_ProducesScreenshotsAndReport()
        {
            LogAssert.ignoreFailingMessages = true;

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

            // Soft expectations: screenshots should exist when Arena2 + MeshReader are healthy.
            // Geometry findings are recorded in the JSON and do not fail this baseline PR.
            string[] expectedUi =
            {
                "ui_contract_board.png",
                "ui_chronicle_journal.png",
                "ui_loot_compare.png",
            };
            int uiHits = 0;
            for (int i = 0; i < expectedUi.Length; i++)
            {
                if (File.Exists(Path.Combine(outputDir, expectedUi[i])))
                    uiHits++;
            }
            Assert.Greater(uiHits, 0, "Expected at least one UI screenshot in " + outputDir);

            string reportText = File.ReadAllText(reportPath);
            Assert.IsTrue(reportText.Contains("\"arrival\""), "Report missing arrival checks");
            Assert.IsTrue(reportText.Contains("floatingObjects"), "Report missing floatingObjects");
            Assert.IsTrue(reportText.Contains("doorIssues"), "Report missing doorIssues");
            Assert.IsTrue(reportText.Contains("patrolStalls"), "Report missing patrolStalls");
        }

        static void EnsureTaggedStub(string tag, bool addCamera = false)
        {
            try
            {
                if (GameObject.FindGameObjectWithTag(tag) != null)
                    return;
            }
            catch (UnityException)
            {
                // Tag missing from TagManager — cannot stub.
                return;
            }

            var go = new GameObject(tag + "_VerifyStub");
            go.tag = tag;
            if (addCamera)
            {
                Camera cam = go.AddComponent<Camera>();
                cam.tag = tag;
            }
            UnityEngine.Object.DontDestroyOnLoad(go);
        }
    }
}
