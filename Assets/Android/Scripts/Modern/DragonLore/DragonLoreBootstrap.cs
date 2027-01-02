// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Self-boots Dragon-Speaker parley + lineage directors without touching ModernUXBootstrap
    /// (keeps parallel Modern Spell Maker / Menus PRs conflict-free).
    /// </summary>
    public static class DragonLoreBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            // Quest store / toast / loot may already exist via ModernUXBootstrap — ensure defensively.
            Ensure<ModernQuestStateStore>("ModernQuestStateStore");
            Ensure<ModernQuestToast>("ModernQuestToast");
            Ensure<UniqueLootManager>("UniqueLootManager");

            Ensure<DragonParleyController>("DragonParleyController");
            Ensure<DragonLineageDirector>("DragonLineageDirector");
            Ensure<VincentDragonPactDirector>("VincentDragonPactDirector");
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
