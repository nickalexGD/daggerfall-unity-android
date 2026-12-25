// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Self-bootstraps Systems QoL window replacements without touching ModernMenusBootstrap.
    /// Registers ModernBankingOverlay for UIWindowType.Banking.
    /// </summary>
    public static class ModernSystemsQoLBootstrap
    {
        static bool registeredWindows;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            var go = new GameObject("ModernSystemsQoLBootstrap");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<Runner>();
        }

        class Runner : MonoBehaviour
        {
            void Update()
            {
                if (DaggerfallUI.Instance == null || DaggerfallUI.UIManager == null)
                    return;

                if (!registeredWindows)
                {
                    UIWindowFactory.RegisterCustomUIWindow(UIWindowType.Banking, typeof(ModernBankingOverlay));
                    registeredWindows = true;
                }
            }
        }
    }
}
