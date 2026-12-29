// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Bootstraps modern controller-first Android menus without touching ModernUXBootstrap.
    /// Registers DFU window replacements and keeps travel/inventory companion overlays alive.
    /// </summary>
    public static class ModernMenusBootstrap
    {
        static bool registeredWindows;
        static bool spawnedOverlays;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            var go = new GameObject("ModernMenusBootstrap");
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
                    // Replace persistent + factory-created windows with modern Android variants.
                    // Buy-mode spellbook / leveling character sheet fall back to classic Setup.
                    UIWindowFactory.RegisterCustomUIWindow(UIWindowType.SpellBook, typeof(ModernSpellbookOverlay));
                    UIWindowFactory.RegisterCustomUIWindow(UIWindowType.SpellMaker, typeof(ModernSpellmakerOverlay));
                    UIWindowFactory.RegisterCustomUIWindow(UIWindowType.Rest, typeof(ModernRestWaitOverlay));
                    UIWindowFactory.RegisterCustomUIWindow(UIWindowType.CharacterSheet, typeof(ModernCharacterStatusWindow));
                    UIWindowFactory.RegisterCustomUIWindow(UIWindowType.UnitySaveGame, typeof(ModernSaveLoadOverlay));
                    registeredWindows = true;
                }

                if (!spawnedOverlays)
                {
                    Ensure<ModernWorldMapSidebar>("ModernWorldMapSidebar");
                    // ModernItemComparisonPanel stays a no-op stub; InventoryGamepadNav owns the
                    // Phase 1 side-by-side LOOT/SELECTED vs EQUIPPED comparison card in the letterbox.
                    Ensure<ModernTravelRecentTracker>("ModernTravelRecentTracker");
                    spawnedOverlays = true;
                }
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
}
