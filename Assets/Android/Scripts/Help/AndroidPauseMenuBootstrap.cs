// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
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

                DaggerfallUI.Instance.RegisterPauseOptionToDropdown("Quick Save", () =>
                {
                    if (SaveLoadManager.Instance == null || !SaveLoadManager.Instance.IsReady())
                        return;
                    if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                        return;
                    if (SaveLoadManager.Instance.IsSavingPrevented)
                    {
                        DaggerfallUI.MessageBox(TextManager.Instance.GetLocalizedText("cannotSaveNow"));
                        return;
                    }
                    SaveLoadManager.Instance.QuickSave();
                    if (ModernQuestToast.Instance != null)
                        ModernQuestToast.Show("Game Saved", 3.2f);
                    else
                        DaggerfallUI.AddHUDText("Game Saved");
                });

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

                DaggerfallUI.Instance.RegisterPauseOptionToDropdown("Bestiary", () =>
                {
                    DaggerfallUI.UIManager.PushWindow(new ModernBestiaryWindow(DaggerfallUI.UIManager));
                });

                registered = true;
                Destroy(gameObject);
            }
        }
    }
}
