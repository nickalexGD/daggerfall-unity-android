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
    /// Gameplay rule regressions that need no ARENA2 data. Assertions live in
    /// GameplayRegressionChecks (Assembly-CSharp), which this asmdef can only reach by reflection.
    /// </summary>
    public class GameplayRegressionTests
    {
        const string ChecksTypeName = "DaggerfallWorkshop.Game.GameplayRegressionChecks, Assembly-CSharp";
        const string LoggerTypeName = "DaggerfallWorkshop.Game.PlaytestTelemetryLogger, Assembly-CSharp";
        const string RunnerTypeName = "DaggerfallWorkshop.Game.UnityVisualVerificationRunner, Assembly-CSharp";

        [UnitySetUp]
        public IEnumerator UnitySetUp()
        {
            LogAssert.ignoreFailingMessages = true;
            Invoke(RunnerTypeName, "QuiesceAmbientSystems");
            Invoke(RunnerTypeName, "EnsureVerifyPlayerAndCamera");
            yield return null;
            LogAssert.ignoreFailingMessages = true;
        }

        [TestCase("flask_math")]
        [TestCase("regen_cap")]
        [TestCase("combat_potion_block")]
        [TestCase("quest_tracker_policy")]
        [TestCase("bestiary_blank")]
        [TestCase("telemetry_background")]
        [TestCase("jacari_quickstart_preset")]
        [TestCase("vincent_dragon_pact_catalog")]
        public void GameplayRule(string checkId)
        {
            LogAssert.ignoreFailingMessages = true;
            var result = (string)Invoke(ChecksTypeName, "Run", checkId);
            if (result.StartsWith("PENDING", StringComparison.Ordinal))
                Assert.Ignore(result);
            StringAssert.StartsWith("PASS", result);
        }

        [UnityTest]
        public IEnumerator Telemetry_RotatesToNewFileWhenFull()
        {
            LogAssert.ignoreFailingMessages = true;
            Invoke(LoggerTypeName, "StopRecording", true);
            Invoke(LoggerTypeName, "StartBackgroundRecording", "ci_rotation");
            string firstPath = CurrentLogPath();
            string secondPath = null;
            try
            {
                Invoke(LoggerTypeName, "DropMarker", new string('x', 1600 * 1024));
                yield return null;
                yield return null;
                secondPath = CurrentLogPath();
                Assert.AreNotEqual(firstPath, secondPath, "A full log must continue in a new file");
                StringAssert.Contains("_part2", Path.GetFileName(secondPath));
                Assert.IsTrue(File.Exists(firstPath), "Rotation must keep the full log");
                Assert.IsTrue(File.Exists(secondPath), "Rotation must open the next log");
            }
            finally
            {
                Invoke(LoggerTypeName, "StopRecording", true);
                DeleteIfPresent(firstPath);
                DeleteIfPresent(secondPath);
            }
        }

        static string CurrentLogPath()
        {
            return (string)Resolve(LoggerTypeName).GetProperty("CurrentLogPath").GetValue(null, null);
        }

        static void DeleteIfPresent(string path)
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
                File.Delete(path);
        }

        static Type Resolve(string typeName)
        {
            Type type = Type.GetType(typeName);
            Assert.IsNotNull(type, typeName + " not found");
            return type;
        }

        static object Invoke(string typeName, string method, params object[] args)
        {
            MethodInfo info = Resolve(typeName).GetMethod(method, BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(info, method + " not found on " + typeName);
            return info.Invoke(null, args);
        }
    }
}
