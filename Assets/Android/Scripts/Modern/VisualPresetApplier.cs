// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// One-tap visual presets that write settings.ini and redeploy post-processing live.
    /// </summary>
    public static class VisualPresetApplier
    {
        public enum Preset
        {
            MoodyDarkFantasy = 0,
            CrispModern = 1,
            ClassicDos = 2,
        }

        public static void Apply(Preset preset)
        {
            var s = DaggerfallUnity.Settings;
            if (s == null)
                return;

            switch (preset)
            {
                case Preset.MoodyDarkFantasy:
                    s.DungeonAmbientLightScale = 0.55f;
                    s.NightAmbientLightScale = 0.45f;
                    s.PlayerTorchLightScale = 1.0f;
                    s.DungeonLightShadows = true;
                    s.InteriorLightShadows = true;
                    s.ExteriorLightShadows = true;
                    s.AmbientLitInteriors = false;
                    s.BloomEnable = true;
                    s.BloomIntensity = 1.4f;
                    s.BloomThreshold = 0.9f;
                    s.BloomDiffusion = 5.5f;
                    s.AmbientOcclusionEnable = true;
                    s.VignetteEnable = true;
                    s.ColorBoostEnable = true;
                    s.ColorBoostIntensity = 0.35f;
                    s.ColorBoostDungeonScale = 1.4f;
                    s.ColorBoostInteriorScale = 1.1f;
                    s.ColorBoostExteriorScale = 1.0f;
                    s.MainFilterMode = 1; // bilinear
                    s.RetroRenderingMode = 0;
                    break;

                case Preset.CrispModern:
                    s.DungeonAmbientLightScale = 0.85f;
                    s.NightAmbientLightScale = 0.75f;
                    s.PlayerTorchLightScale = 1.0f;
                    s.DungeonLightShadows = true;
                    s.InteriorLightShadows = true;
                    s.ExteriorLightShadows = true;
                    s.AmbientLitInteriors = true;
                    s.BloomEnable = true;
                    s.BloomIntensity = 0.55f;
                    s.BloomThreshold = 1.1f;
                    s.BloomDiffusion = 4.0f;
                    s.AmbientOcclusionEnable = true;
                    s.VignetteEnable = false;
                    s.ColorBoostEnable = false;
                    s.MainFilterMode = 0; // Point — sharp filtering
                    s.RetroRenderingMode = 0;
                    // Prefer native resolution when available
                    try
                    {
                        Resolution native = Screen.currentResolution;
                        if (native.width > 0 && native.height > 0)
                        {
                            s.ResolutionWidth = native.width;
                            s.ResolutionHeight = native.height;
                            SettingsManager.SetScreenResolution(native.width, native.height, s.Fullscreen);
                        }
                    }
                    catch { /* ignore resolution apply failures */ }
                    break;

                case Preset.ClassicDos:
                    s.DungeonAmbientLightScale = 1.0f;
                    s.NightAmbientLightScale = 1.0f;
                    s.PlayerTorchLightScale = 1.0f;
                    s.DungeonLightShadows = false;
                    s.InteriorLightShadows = false;
                    s.ExteriorLightShadows = false;
                    s.AmbientLitInteriors = false;
                    s.BloomEnable = false;
                    s.AmbientOcclusionEnable = false;
                    s.VignetteEnable = false;
                    s.ColorBoostEnable = false;
                    s.MainFilterMode = 0; // point
                    s.RetroRenderingMode = 1;
                    break;
            }

            s.SaveSettings();
            RedeployLiveEffects();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            DaggerfallUI.AddHUDText(PresetLabel(preset) + " applied", 2.5f);
        }

        public static string PresetLabel(Preset preset)
        {
            switch (preset)
            {
                case Preset.MoodyDarkFantasy: return "Moody Dark Fantasy";
                case Preset.CrispModern: return "Crisp Modern";
                case Preset.ClassicDos: return "Classic DOS";
                default: return "Preset";
            }
        }

        static void RedeployLiveEffects()
        {
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.StartGameBehaviour != null)
                {
                    GameManager.Instance.StartGameBehaviour.DeployCoreGameEffectSettings(
                        CoreGameEffectSettingsGroups.Everything);
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("VisualPresetApplier: could not redeploy effects — " + ex.Message);
            }

            // Ambient light scales are consumed by lighting systems each frame / on zone change;
            // nudge player enter/exit refresh if available.
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerEnterExit != null)
                {
                    // Force shadow distance refresh path used by GameManager
                    var gm = GameManager.Instance;
                    // no-op safe: lighting controllers read Settings live
                }
            }
            catch { /* ignore */ }
        }
    }
}
