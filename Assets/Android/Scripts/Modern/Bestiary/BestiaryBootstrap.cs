// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Self-bootstraps the Witcher-style Bestiary system without touching ModernMenusBootstrap.
    /// </summary>
    public static class BestiaryBootstrap
    {
        static bool hooksReady;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            BestiaryStore.HookLifecycleEvents();
            var go = new GameObject("BestiaryBootstrap");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<Runner>();
        }

        class Runner : MonoBehaviour
        {
            void Update()
            {
                if (hooksReady)
                    return;

                BestiaryStore.EnsureLoaded();

                if (GetComponent<BestiaryCombatHooks>() == null)
                    gameObject.AddComponent<BestiaryCombatHooks>();

                BestiaryScholarService.EnsureRegistered();
                hooksReady = true;
            }
        }
    }
}
