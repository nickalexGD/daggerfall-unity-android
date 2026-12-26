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
    /// have a saved settings.ini / KeyBinds.txt (defaults alone would not apply). Guarded by
    /// PlayerPrefs so the user can freely change any setting afterward without overwrite.
    /// </summary>
    public static class ModernUxSettingsMigration
    {
        // v1 = GUI/controls/map/climbing defaults
        // v2 = snappier look sensitivity + Xbox layout rewrite (Y Jump, L3 Sprint, R3 Sneak)
        // v3 = L3=ToggleRun, look polarity (stick up = look up), InvertMouseVertical=false
        // v4 = EnableInventoryGridNav (+ EnableQuickLoot) for existing settings.ini installs
        const string MigrationKey = "ModernUxSettingsMigration_v4";
        const string MigrationKeyV3 = "ModernUxSettingsMigration_v3";
        const string MigrationKeyV2 = "ModernUxSettingsMigration_v2";
        const string MigrationKeyV1 = "ModernUxSettingsMigration_v1";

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
                bool alreadyDidV1 = PlayerPrefs.GetInt(MigrationKeyV1, 0) != 0;
                bool alreadyDidV2 = PlayerPrefs.GetInt(MigrationKeyV2, 0) != 0;
                bool alreadyDidV3 = PlayerPrefs.GetInt(MigrationKeyV3, 0) != 0;

                if (!alreadyDidV1)
                {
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
                }

                if (!alreadyDidV2)
                {
                    // v2: snappier controller look (~1.9x prior default of 0.85)
                    settings.JoystickLookSensitivity = 1.65f;
                }

                if (!alreadyDidV3)
                {
                    // v3: Right-Stick Up = Look Up. InvertMouseVertical remains the user-facing toggle.
                    // Do not overwrite if the player already flipped Invert Look in settings after v2 —
                    // only force false on first v3 migration from the known-bad default.
                    settings.InvertMouseVertical = false;
                    settings.ToggleSneak = true;
                }

                // v4: inventory grid nav + quick loot for existing installs (defaults.ini alone
                // does not rewrite a saved settings.ini).
                settings.EnableInventoryGridNav = true;
                settings.EnableQuickLoot = true;

                // AO intentionally NOT enabled here — VisualPresetApplier / thermal profiles force
                // AmbientOcclusionEnable=false on Android for GLES3/Vulkan thermals. See PR notes.

                settings.SaveSettings();

                // Live look scale / invert if PlayerMouseLook already applied the old value
                try
                {
                    if (GameManager.Instance != null && GameManager.Instance.PlayerMouseLook != null)
                    {
                        GameManager.Instance.PlayerMouseLook.joystickSensitivityScale = settings.JoystickLookSensitivity;
                        GameManager.Instance.PlayerMouseLook.invertMouseY = settings.InvertMouseVertical;
                    }
                }
                catch (Exception lookEx)
                {
                    Debug.LogWarning("ModernUxSettingsMigration: look scale skipped — " + lookEx.Message);
                }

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

                // Rewrite Xbox secondary KeyBinds so Phase-1 Y=Crouch / B=Jump / L3=ToggleRun installs
                // pick up Y=Jump, L3=ToggleRun (sprint toggle), R3=Sneak (ResetDefaults autofill will not overwrite).
                // Only rewrite when v3 bindings have not already been applied.
                if (!alreadyDidV3)
                {
                    try
                    {
                        MigrateXboxSecondaryBindings();
                    }
                    catch (Exception bindEx)
                    {
                        Debug.LogWarning("ModernUxSettingsMigration: keybind rewrite skipped — " + bindEx.Message);
                    }
                }

                PlayerPrefs.SetInt(MigrationKeyV1, 1);
                PlayerPrefs.SetInt(MigrationKeyV2, 1);
                PlayerPrefs.SetInt(MigrationKeyV3, 1);
                PlayerPrefs.SetInt(MigrationKey, 1);
                PlayerPrefs.Save();
                Debug.Log("ModernUxSettingsMigration: applied modern UX defaults (v4).");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("ModernUxSettingsMigration failed — " + ex.Message);
            }
        }

        /// <summary>
        /// Force-apply DefaultXboxSecondaryBindings onto secondary KeyBinds and clear stale
        /// Phase-1 mappings (Jump on B, Crouch on Y, Run on LB, ToggleRun/Sneak on L3, CenterView on R3).
        /// </summary>
        static void MigrateXboxSecondaryBindings()
        {
            if (InputManager.Instance == null)
                return;

            InputManager im = InputManager.Instance;

            // Clear secondary bindings for joystick face/stick buttons we own, then re-apply defaults.
            KeyCode[] xboxButtons =
            {
                KeyCode.JoystickButton0, // A
                KeyCode.JoystickButton1, // B
                KeyCode.JoystickButton2, // X
                KeyCode.JoystickButton3, // Y
                KeyCode.JoystickButton4, // LB — leave unbound for Run (soft-lock owns it)
                KeyCode.JoystickButton5, // RB
                KeyCode.JoystickButton6, // Back
                KeyCode.JoystickButton7, // Start
                KeyCode.JoystickButton8, // L3
                KeyCode.JoystickButton9, // R3
            };

            foreach (KeyCode code in xboxButtons)
                im.ClearBinding(code, false);

            // Also clear secondary action slots that may sit on wrong keys (ToggleRun leftover)
            im.ClearBinding(InputManager.Actions.Jump, false);
            im.ClearBinding(InputManager.Actions.Crouch, false);
            im.ClearBinding(InputManager.Actions.Run, false);
            im.ClearBinding(InputManager.Actions.Sneak, false);
            im.ClearBinding(InputManager.Actions.CenterView, false);
            im.ClearBinding(InputManager.Actions.ToggleRun, false);

            foreach (var kvp in AndroidXboxGamepadAdapter.DefaultXboxSecondaryBindings)
                im.SetBinding((KeyCode)kvp.Value, (InputManager.Actions)kvp.Key, false);

            im.SaveKeyBinds();
            Debug.Log("ModernUxSettingsMigration: Xbox secondary bindings rewritten (Y=Jump, L3=ToggleRun, R3=Sneak).");
        }
    }
}
