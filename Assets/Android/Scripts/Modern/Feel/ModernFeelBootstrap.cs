// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Boots Modern Feel controllers (HUD warnings, breadcrumbs, haptics, audio)
    /// without touching ModernUXBootstrap / pause-menu bootstrap (parallel menu PR).
    /// </summary>
    public static class ModernFeelBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            Ensure<HUDStatusWarnings>("HUDStatusWarnings");
            Ensure<DungeonBreadcrumbTrail>("DungeonBreadcrumbTrail");
            Ensure<AndroidHapticsController>("AndroidHapticsController");
            Ensure<ModernAudioFeedbackController>("ModernAudioFeedbackController");
        }

        static void Ensure<T>(string name) where T : Component
        {
            if (Object.FindObjectOfType<T>() != null)
                return;
            var go = new GameObject(name);
            Object.DontDestroyOnLoad(go);
            go.AddComponent<T>();
        }
    }
}
