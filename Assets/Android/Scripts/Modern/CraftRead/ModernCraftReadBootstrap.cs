// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Self-boots modern Enchanting / Potion Maker / Book Reader overlays without touching
    /// ModernMenusBootstrap (keeps parallel Quest Timers / Banking / Guild Rank PRs conflict-free).
    /// </summary>
    public static class ModernCraftReadBootstrap
    {
        static bool registered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            var go = new GameObject("ModernCraftReadBootstrap");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<Runner>();
        }

        class Runner : MonoBehaviour
        {
            void Update()
            {
                if (registered)
                    return;
                if (DaggerfallUI.Instance == null || DaggerfallUI.UIManager == null)
                    return;

                UIWindowFactory.RegisterCustomUIWindow(UIWindowType.ItemMaker, typeof(ModernItemMakerOverlay));
                UIWindowFactory.RegisterCustomUIWindow(UIWindowType.PotionMaker, typeof(ModernPotionMakerOverlay));
                UIWindowFactory.RegisterCustomUIWindow(UIWindowType.BookReader, typeof(ModernBookReaderOverlay));
                registered = true;
            }
        }
    }
}
