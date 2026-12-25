// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using DaggerfallWorkshop.Game.UserInterface;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// One-time migration of modern UX defaults onto existing Android installs that already
    /// have a saved settings.ini (defaults.ini.txt alone would not apply). Guarded by
    /// PlayerPrefs so the user can freely change any setting afterward without overwrite.
    /// </summary>
    public static class ModernUxSettingsMigration
    {
        const string MigrationKey = "ModernUxSettingsMigration_v1";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (PlayerPrefs.GetInt(MigrationKey, 0) != 0)
                return;

            try
            {
                if (DaggerfallUnity.Settings == null)
                    return;

                var settings = DaggerfallUnity.Settings;

                // GUI
                settings.SwapHealthAndFatigueColors = true;
                settings.ShowQuestJournalClocksAsCountdown = true;
                settings.EnableGeographicBackgrounds = true;
                settings.TravelMapLocationsOutline = true;
                // 0 = classic popup, 1 = HUD text (clean on Fold/phone), 2 = hide
                settings.ShopQualityPresentation = 1;

                // Controls
                settings.ToggleSneak = true;
                settings.AllowMagicRepairs = true;
                settings.BowDrawback = true;

                // Map — raise floor to 20 without lowering a higher user value
                settings.AutomapNumberOfDungeons = Math.Max(20, settings.AutomapNumberOfDungeons);
                settings.AutomapRememberSliceLevel = true;

                // Enhancements
                settings.AdvancedClimbing = true;

                settings.SaveSettings();

                // Live HUD refresh if vitals already constructed with pre-migration colors
                try
                {
                    HUDVitals vitals = DaggerfallUI.Instance != null && DaggerfallUI.Instance.DaggerfallHUD != null
                        ? DaggerfallUI.Instance.DaggerfallHUD.HUDVitals
                        : null;
                    if (vitals != null)
                        vitals.RefreshBarColors();
                }
                catch (Exception hudEx)
                {
                    Debug.LogWarning("ModernUxSettingsMigration: HUD refresh skipped — " + hudEx.Message);
                }

                PlayerPrefs.SetInt(MigrationKey, 1);
                PlayerPrefs.Save();
                Debug.Log("ModernUxSettingsMigration: applied modern UX defaults (v1).");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("ModernUxSettingsMigration failed — " + ex.Message);
            }
        }
    }
}
