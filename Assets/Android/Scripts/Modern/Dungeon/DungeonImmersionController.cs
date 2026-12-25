// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using DaggerfallConnect;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Per-dungeon lighting, fog, warm torch/brazier flicker, acoustics, and ambient soundscapes.
    /// Restores exterior/interior lighting cleanly on dungeon exit. Respects Visual Presets.
    /// </summary>
    public class DungeonImmersionController : MonoBehaviour
    {
        public static DungeonImmersionController Instance { get; private set; }

        const int MaxFlickerLights = 8;
        const float LightCullDistance = 28f;
        const float LightRefreshInterval = 0.4f;
        const float AmbientMinWait = 6f;
        const float AmbientMaxWait = 22f;

        bool active;
        DungeonThemeProfile theme;
        DFRegion.DungeonTypes dungeonType = DFRegion.DungeonTypes.NoDungeon;

        // Saved exterior state for clean restore
        Color savedFogColor;
        FogMode savedFogMode;
        float savedFogDensity;
        float savedFogStart;
        float savedFogEnd;
        Color savedAmbientLight;
        bool hasSavedState;

        // Live blended fog / ambient
        Color currentFogColor;
        float currentFogDensity;
        Color currentAmbientTint;
        float ambientBaseScale = 1f;

        // Flicker pool (existing dungeon lights — never invents new permanent lights)
        // Base = toned-down working values for modern immersion; Original = vanilla prefab values for clean restore.
        const float FireIntensityScale = 0.68f;
        const float FireRangeScale = 0.65f;
        const float FireIntensityMax = 0.75f;
        const float FireRangeMax = 4.2f;
        const float FireIntensityFallback = 0.55f;
        const float FireRangeFallback = 3.5f;

        readonly List<Light> dungeonLights = new List<Light>(64);
        readonly List<Light> flickerActive = new List<Light>(MaxFlickerLights);
        readonly List<float> flickerBaseIntensity = new List<float>(MaxFlickerLights);
        readonly List<float> flickerBaseRange = new List<float>(MaxFlickerLights);
        readonly List<float> flickerOriginalIntensity = new List<float>(MaxFlickerLights);
        readonly List<float> flickerOriginalRange = new List<float>(MaxFlickerLights);
        float lightRefreshTimer;

        // Player torch
        Light playerTorchLight;
        float playerTorchBaseIntensity = 1f;
        float playerTorchBaseRange = 8f;
        Color playerTorchBaseColor = Color.white;
        bool playerTorchCaptured;

        // Acoustics
        AudioReverbFilter reverb;
        bool reverbOwned;

        // Ambient one-shots
        DaggerfallAudioSource ambientSource;
        AudioSource ambientAudio;
        float ambientWait;
        float ambientTimer;

        void Awake()
        {
            Instance = this;
            PlayerEnterExit.OnTransitionDungeonInterior += OnEnterDungeon;
            PlayerEnterExit.OnTransitionDungeonExterior += OnLeaveDungeon;
            PlayerEnterExit.OnTransitionExterior += OnLeaveDungeon;
            PlayerEnterExit.OnTransitionInterior += OnLeaveDungeon;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            PlayerEnterExit.OnTransitionDungeonInterior -= OnEnterDungeon;
            PlayerEnterExit.OnTransitionDungeonExterior -= OnLeaveDungeon;
            PlayerEnterExit.OnTransitionExterior -= OnLeaveDungeon;
            PlayerEnterExit.OnTransitionInterior -= OnLeaveDungeon;
            TeardownActive();
        }

        void LateUpdate()
        {
            if (!active || !IsFeatureEnabled())
                return;

            if (GameManager.Instance == null || !GameManager.Instance.IsPlayerInsideDungeon)
            {
                TeardownActive();
                return;
            }

            BlendAtmosphere();
            // Player torch + dungeon fire point lights stay vanilla DFU — no range/intensity pulse.
            UpdateAmbientSoundscape();
        }

        public static bool IsFeatureEnabled()
        {
            return DaggerfallUnity.Settings != null && DaggerfallUnity.Settings.EnableDungeonImmersion;
        }

        public DungeonThemeProfile CurrentTheme { get { return theme; } }
        public bool IsActive { get { return active; } }

        void OnEnterDungeon(PlayerEnterExit.TransitionEventArgs args)
        {
            if (!IsFeatureEnabled())
                return;

            TeardownActive();
            CaptureOutdoorState();

            dungeonType = ResolveDungeonType();
            theme = DungeonThemeProfiles.Get(dungeonType);
            DungeonThemeProfiles.ApplyPresetScale(ref theme);

            currentFogColor = theme.FogColor;
            currentFogDensity = theme.FogDensity;
            currentAmbientTint = theme.AmbientTint;
            ambientBaseScale = theme.AmbientScale;

            ApplyFogImmediate();
            ApplyAmbientImmediate();
            // Do not capture/modify player torch or dungeon fire lights — keep vanilla DFU lighting.
            SetupReverb();
            SetupAmbientAudio();

            active = true;
            ambientTimer = 0f;
            ambientWait = Random.Range(AmbientMinWait, AmbientMaxWait);
        }

        void OnLeaveDungeon(PlayerEnterExit.TransitionEventArgs args)
        {
            TeardownActive();
        }

        void TeardownActive()
        {
            if (!active && !hasSavedState)
            {
                DisableReverb();
                return;
            }

            ClearFlickerLists();
            DisableReverb();
            StopAmbientAudio();
            RestoreOutdoorState();
            active = false;
            dungeonType = DFRegion.DungeonTypes.NoDungeon;
        }

        static DFRegion.DungeonTypes ResolveDungeonType()
        {
            try
            {
                var pee = GameManager.Instance != null ? GameManager.Instance.PlayerEnterExit : null;
                if (pee != null && pee.Dungeon != null)
                    return pee.Dungeon.Summary.DungeonType;
            }
            catch { /* ignore */ }
            return DFRegion.DungeonTypes.NoDungeon;
        }

        #region Fog / Ambient

        void CaptureOutdoorState()
        {
            savedFogColor = RenderSettings.fogColor;
            savedFogMode = RenderSettings.fogMode;
            savedFogDensity = RenderSettings.fogDensity;
            savedFogStart = RenderSettings.fogStartDistance;
            savedFogEnd = RenderSettings.fogEndDistance;
            savedAmbientLight = RenderSettings.ambientLight;
            hasSavedState = true;
        }

        void RestoreOutdoorState()
        {
            // WeatherManager / PlayerAmbientLight own the correct outdoor values after transition;
            // we only release our overrides. If still inside a non-dungeon, leave their fog alone.
            hasSavedState = false;
        }

        void ApplyFogImmediate()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = currentFogDensity;
            RenderSettings.fogColor = currentFogColor;
        }

        void ApplyAmbientImmediate()
        {
            var s = DaggerfallUnity.Settings;
            float scale = (s != null ? s.DungeonAmbientLightScale : 1f) * ambientBaseScale;
            // OLED floor — never pitch black
            Color baseAmbient = new Color(0.12f, 0.12f, 0.12f) * scale;
            RenderSettings.ambientLight = Color.Lerp(baseAmbient, baseAmbient * currentAmbientTint, 0.65f);
            // Lift absolute floor so OLED stays readable — high enough that small rooms
            // stay atmospheric without swinging bright ↔ near-black with fire flicker.
            Color a = RenderSettings.ambientLight;
            a.r = Mathf.Max(a.r, 0.095f);
            a.g = Mathf.Max(a.g, 0.095f);
            a.b = Mathf.Max(a.b, 0.105f);
            RenderSettings.ambientLight = a;
        }

        void BlendAtmosphere()
        {
            // Re-apply theme with live preset (user may have switched presets mid-dungeon)
            DungeonThemeProfile live = DungeonThemeProfiles.Get(dungeonType);
            DungeonThemeProfiles.ApplyPresetScale(ref live);

            float t = 1f - Mathf.Exp(-2.5f * Time.deltaTime);
            currentFogColor = Color.Lerp(currentFogColor, live.FogColor, t);
            currentFogDensity = Mathf.Lerp(currentFogDensity, live.FogDensity, t);
            currentAmbientTint = Color.Lerp(currentAmbientTint, live.AmbientTint, t);
            ambientBaseScale = Mathf.Lerp(ambientBaseScale, live.AmbientScale, t);

            // WeatherManager sets black fog on dungeon enter; keep overriding while active
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = currentFogDensity;
            RenderSettings.fogColor = currentFogColor;

            ApplyAmbientImmediate();
        }

        #endregion

        #region Fire / Torch Lights (vanilla DFU — no custom pulse)

        /// <summary>
        /// If a prior build left fire lights scaled, restore them once on teardown.
        /// Immersion no longer overrides player torch or dungeon fire point lights.
        /// </summary>
        void ClearFlickerLists()
        {
            for (int i = 0; i < flickerActive.Count; i++)
            {
                Light L = flickerActive[i];
                if (L == null)
                    continue;
                if (i < flickerOriginalIntensity.Count)
                    L.intensity = flickerOriginalIntensity[i];
                if (i < flickerOriginalRange.Count)
                    L.range = flickerOriginalRange[i];
            }
            flickerActive.Clear();
            flickerBaseIntensity.Clear();
            flickerBaseRange.Clear();
            flickerOriginalIntensity.Clear();
            flickerOriginalRange.Clear();
            dungeonLights.Clear();
            playerTorchCaptured = false;
            playerTorchLight = null;
        }

        #endregion

        #region Acoustics

        void SetupReverb()
        {
            DisableReverb();
            // Classic — no reverb
            if (DaggerfallUnity.Settings != null && DaggerfallUnity.Settings.RetroRenderingMode > 0)
                return;

            Camera cam = GameManager.Instance != null ? GameManager.Instance.MainCamera : Camera.main;
            if (cam == null)
                return;

            reverb = cam.GetComponent<AudioReverbFilter>();
            if (reverb == null)
            {
                reverb = cam.gameObject.AddComponent<AudioReverbFilter>();
                reverbOwned = true;
            }
            else
            {
                reverbOwned = false;
            }

            reverb.enabled = true;
            reverb.reverbPreset = theme.Reverb;

            // Soften defaults — subtle stone hall / cavern, not a cathedral wash
            // dryLevel: 0 = full dry, -10000 = silent dry. Keep mostly dry.
            reverb.dryLevel = Mathf.Lerp(-800f, -200f, theme.ReverbDryLevel);
            reverb.room = Mathf.Lerp(-1000f, -400f, theme.ReverbRoom);
            reverb.roomHF = -800f;
            reverb.decayTime = Mathf.Lerp(1.1f, 2.2f, theme.ReverbRoom);
            reverb.decayHFRatio = 0.7f;
            reverb.reflectionsLevel = -1200f;
            reverb.reflectionsDelay = 0.02f;
            reverb.reverbLevel = Mathf.Lerp(-800f, -200f, theme.ReverbRoom);
            reverb.reverbDelay = 0.03f;
            reverb.diffusion = 80f;
            reverb.density = 85f;
        }

        void DisableReverb()
        {
            if (reverb != null)
            {
                reverb.enabled = false;
                if (reverbOwned)
                {
                    Destroy(reverb);
                    reverbOwned = false;
                }
                reverb = null;
            }
        }

        #endregion

        #region Ambient Soundscape

        void SetupAmbientAudio()
        {
            StopAmbientAudio();
            ambientSource = gameObject.GetComponent<DaggerfallAudioSource>();
            if (ambientSource == null)
                ambientSource = gameObject.AddComponent<DaggerfallAudioSource>();

            ambientAudio = gameObject.GetComponent<AudioSource>();
            if (ambientAudio == null)
                ambientAudio = gameObject.AddComponent<AudioSource>();
            ambientAudio.playOnAwake = false;
            ambientAudio.loop = false;
            ambientAudio.spatialBlend = 0f;
            ambientAudio.volume = DaggerfallUnity.Settings != null ? DaggerfallUnity.Settings.SoundVolume * 0.35f : 0.2f;
        }

        void StopAmbientAudio()
        {
            if (ambientAudio != null && ambientAudio.isPlaying)
                ambientAudio.Stop();
        }

        void UpdateAmbientSoundscape()
        {
            if (theme.AmbientClips == null || theme.AmbientClips.Length == 0)
                return;
            if (ambientSource == null || ambientAudio == null)
                return;

            // Pause cleanly in menus
            if (GameManager.IsGamePaused)
            {
                if (ambientAudio.isPlaying)
                    ambientAudio.Pause();
                return;
            }
            if (!ambientAudio.isPlaying && ambientAudio.time > 0f && ambientAudio.clip != null)
                ambientAudio.UnPause();

            ambientAudio.volume = (DaggerfallUnity.Settings != null ? DaggerfallUnity.Settings.SoundVolume : 0.5f) * 0.32f;

            ambientTimer += Time.unscaledDeltaTime;
            if (ambientTimer < ambientWait)
                return;
            if (ambientAudio.isPlaying)
                return;

            ambientTimer = 0f;
            ambientWait = Random.Range(AmbientMinWait, AmbientMaxWait);

            SoundClips clipId = theme.AmbientClips[Random.Range(0, theme.AmbientClips.Length)];
            AudioClip clip = ambientSource.GetAudioClip((int)clipId);
            if (clip == null)
                return;
            ambientAudio.clip = clip;
            ambientAudio.pitch = Random.Range(0.92f, 1.05f);
            ambientAudio.Play();
        }

        #endregion
    }
}
