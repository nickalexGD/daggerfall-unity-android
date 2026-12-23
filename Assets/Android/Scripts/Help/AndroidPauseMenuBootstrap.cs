// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Registers Adventurer's Guide + Graphics Setup into the pause hamburger dropdown.
    /// </summary>
    public static class AndroidPauseMenuBootstrap
    {
        static bool registered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            // Delay until DaggerfallUI exists
            var go = new GameObject("AndroidPauseMenuBootstrap");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<Runner>();
        }

        class Runner : MonoBehaviour
        {
            void Update()
            {
                if (registered)
                {
                    Destroy(gameObject);
                    return;
                }
                if (DaggerfallUI.Instance == null)
                    return;

                DaggerfallUI.Instance.RegisterPauseOptionToDropdown("Adventurer's Guide", () =>
                {
                    DaggerfallUI.UIManager.PushWindow(new AdventurersGuideWindow(DaggerfallUI.UIManager));
                });

                DaggerfallUI.Instance.RegisterPauseOptionToDropdown("Graphics & Startup Setup", () =>
                {
                    DaggerfallUI.UIManager.PushWindow(new AdvancedSettingsWindow(DaggerfallUI.UIManager));
                });

                DaggerfallUI.Instance.RegisterPauseOptionToDropdown("Visual Showcase", () =>
                {
                    DaggerfallUI.UIManager.PushWindow(new VisualShowcaseWindow(DaggerfallUI.UIManager));
                });

                registered = true;
                Destroy(gameObject);
            }
        }
    }
}
