// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Self-boots Dungeon Tracker store hooks + entrance scroll banner.
    /// Kept separate from ModernUXBootstrap / Menus bootstrap to avoid parallel-PR conflicts
    /// (Bestiary lives elsewhere; we only read ModernBestiary_* PlayerPrefs).
    /// </summary>
    public static class DungeonTrackerBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            Ensure<DungeonTrackerController>("DungeonTrackerController");
            Ensure<DungeonEntranceScrollBanner>("DungeonEntranceScrollBanner");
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
