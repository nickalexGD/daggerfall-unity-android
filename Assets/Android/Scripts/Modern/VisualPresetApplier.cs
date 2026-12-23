// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// One-tap visual presets that write settings.ini and redeploy post-processing live.
    /// Also owns Android thermal / FPS profiles that keep Fold-class devices cool.
    /// </summary>
    public static class VisualPresetApplier
    {
        public enum Preset
        {
            MoodyDarkFantasy = 0,
            CrispModern = 1,
            ClassicDos = 2,
        }

        /// <summary>
        /// 0 = Cool (30 FPS), 1 = Balanced (45 FPS, default), 2 = Max Visuals (60 FPS).
        /// </summary>
        public enum ThermalMode
        {
            Cool = 0,
            Balanced = 1,
            Max = 2,
        }

        public static readonly string[] ThermalModeLabels =
        {
            "Cool 30fps",
            "Balanced 45fps",
            "Max 60fps",
        };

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
                    // Keep mobile-safe: no interior/dungeon point-light shadows, no SSAO.
                    s.DungeonLightShadows = false;
                    s.InteriorLightShadows = false;
                    s.ExteriorLightShadows = true;
                    s.AmbientLitInteriors = false;
                    s.BloomEnable = true;
                    s.BloomIntensity = 1.4f;
                    s.BloomThreshold = 0.9f;
                    s.BloomDiffusion = 5.5f;
                    s.AmbientOcclusionEnable = false;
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
                    s.DungeonLightShadows = false;
                    s.InteriorLightShadows = false;
                    s.ExteriorLightShadows = true;
                    s.AmbientLitInteriors = true;
                    s.BloomEnable = true;
                    s.BloomIntensity = 0.55f;
                    s.BloomThreshold = 1.1f;
                    s.BloomDiffusion = 4.0f;
                    s.AmbientOcclusionEnable = false;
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

        /// <summary>
        /// Applies a thermal / FPS profile using QualitySettings + targetFrameRate only
        /// (no ScalableBufferManager / resolution rescale — UI stays sharp).
        /// </summary>
        public static void ApplyThermalProfile(int mode)
        {
            var s = DaggerfallUnity.Settings;
            if (s == null)
                return;

            if (mode < 0) mode = 0;
            if (mode > 2) mode = 2;
            s.AndroidThermalMode = mode;

            switch ((ThermalMode)mode)
            {
                case ThermalMode.Cool:
                    s.TargetFrameRate = 30;
                    s.QualityLevel = 1;
                    s.TerrainDistance = 2;
                    s.ExteriorLightShadows = false;
                    s.AmbientOcclusionEnable = false;
                    s.InteriorLightShadows = false;
                    s.DungeonLightShadows = false;
                    s.ShadowResolutionMode = 0;
                    break;

                case ThermalMode.Balanced:
                default:
                    s.TargetFrameRate = 45;
                    s.QualityLevel = 2;
                    s.TerrainDistance = 2;
                    s.ExteriorLightShadows = true;
                    s.ShadowResolutionMode = 0;
                    s.ExteriorShadowDistance = 55f;
                    s.AmbientOcclusionEnable = false;
                    s.InteriorLightShadows = false;
                    s.DungeonLightShadows = false;
                    break;

                case ThermalMode.Max:
                    s.TargetFrameRate = 60;
                    s.QualityLevel = 3;
                    s.TerrainDistance = 3;
                    s.ExteriorLightShadows = true;
                    s.ShadowResolutionMode = 1;
                    s.ExteriorShadowDistance = 80f;
                    s.AmbientOcclusionEnable = false;
                    break;
            }

            // Live apply — safe for Android UI (no buffer/resolution rescale).
            try
            {
                QualitySettings.SetQualityLevel(s.QualityLevel, true);
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = s.TargetFrameRate > 0 ? s.TargetFrameRate : 45;
                GameManager.UpdateShadowResolution();
                if (GameManager.Instance != null && GameManager.Instance.PlayerEnterExit != null)
                    GameManager.UpdateShadowDistance();
                else
                    QualitySettings.shadowDistance = s.ExteriorShadowDistance;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("VisualPresetApplier.ApplyThermalProfile: " + ex.Message);
            }

            RedeployLiveEffects();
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

        public static string ThermalModeLabel(int mode)
        {
            if (mode < 0 || mode >= ThermalModeLabels.Length)
                return ThermalModeLabels[1];
            return ThermalModeLabels[mode];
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
