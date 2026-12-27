// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Spawns lightweight Playtest Lab host objects after scene load.
    /// Does zero heavy work while telemetry recording is off.
    /// </summary>
    public static class PlaytestLabBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (UnityEngine.Object.FindObjectOfType<PlaytestTelemetryLogger>() != null)
                return;

            var go = new GameObject("PlaytestLabHost");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<PlaytestTelemetryLogger>();
            // Input overlay only draws when ShowOnScreenOverlay is on (lab sessions).
            go.AddComponent<PlaytestInputOverlay>();
            // Fixed bottom-left upload/status toast stack (no upward drift).
            go.AddComponent<PlaytestStatusToast>();
        }
    }
}
