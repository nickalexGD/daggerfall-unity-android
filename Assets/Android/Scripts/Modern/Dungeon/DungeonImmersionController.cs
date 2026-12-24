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
        readonly List<Light> dungeonLights = new List<Light>(64);
        readonly List<Light> flickerActive = new List<Light>(MaxFlickerLights);
        readonly List<float> flickerBaseIntensity = new List<float>(MaxFlickerLights);
        readonly List<float> flickerBaseRange = new List<float>(MaxFlickerLights);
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
            UpdatePlayerTorchFlicker();
            UpdateBrazierFlicker();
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
            CollectDungeonLights();
            CapturePlayerTorch();
            SetupReverb();
            SetupAmbientAudio();

            active = true;
            lightRefreshTimer = 0f;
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

            RestorePlayerTorch();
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
            // Lift absolute floor so OLED stays readable
            Color a = RenderSettings.ambientLight;
            a.r = Mathf.Max(a.r, 0.06f);
            a.g = Mathf.Max(a.g, 0.06f);
            a.b = Mathf.Max(a.b, 0.07f);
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

        #region Player Torch Flicker

        void CapturePlayerTorch()
        {
            playerTorchCaptured = false;
            playerTorchLight = null;
            try
            {
                var enableTorch = GameManager.Instance != null && GameManager.Instance.PlayerObject != null
                    ? GameManager.Instance.PlayerObject.GetComponent<EnablePlayerTorch>()
                    : null;
                if (enableTorch != null && enableTorch.PlayerTorch != null)
                {
                    playerTorchLight = enableTorch.PlayerTorch.GetComponent<Light>();
                }
                if (playerTorchLight == null && GameManager.Instance != null && GameManager.Instance.PlayerObject != null)
                {
                    // Fallback: any child light named like a torch
                    Light[] lights = GameManager.Instance.PlayerObject.GetComponentsInChildren<Light>(true);
                    for (int i = 0; i < lights.Length; i++)
                    {
                        if (lights[i] != null && lights[i].type == LightType.Point)
                        {
                            playerTorchLight = lights[i];
                            break;
                        }
                    }
                }
                if (playerTorchLight != null)
                {
                    playerTorchBaseIntensity = playerTorchLight.intensity;
                    playerTorchBaseRange = playerTorchLight.range;
                    playerTorchBaseColor = playerTorchLight.color;
                    playerTorchCaptured = true;
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("DungeonImmersion: torch capture failed — " + ex.Message);
            }
        }

        void RestorePlayerTorch()
        {
            if (playerTorchCaptured && playerTorchLight != null)
            {
                // Leave intensity to EnablePlayerTorch; only restore color if we tinted it
                playerTorchLight.color = playerTorchBaseColor;
            }
            playerTorchCaptured = false;
            playerTorchLight = null;
        }

        void UpdatePlayerTorchFlicker()
        {
            if (!playerTorchCaptured || playerTorchLight == null || !playerTorchLight.enabled)
                return;
            if (!playerTorchLight.gameObject.activeInHierarchy)
                return;

            // Organic warm breathing — no strobing. LateUpdate runs after EnablePlayerTorch.Update.
            float time = Time.time;
            float breathe = 1f
                + 0.06f * Mathf.Sin(time * 2.7f)
                + 0.035f * Mathf.Sin(time * 5.1f + 1.3f)
                + 0.02f * Mathf.Sin(time * 9.4f + 0.7f);
            float rangeBreathe = 1f
                + 0.04f * Mathf.Sin(time * 2.1f + 0.4f)
                + 0.025f * Mathf.Sin(time * 4.6f);

            // EnablePlayerTorch already wrote intensity this frame — multiply gently
            playerTorchLight.intensity = playerTorchLight.intensity * breathe;
            playerTorchLight.range = Mathf.Max(1f, playerTorchLight.range * rangeBreathe);

            // Subtle warmth tint toward theme torch color
            playerTorchLight.color = Color.Lerp(playerTorchLight.color, theme.TorchWarmth, 0.35f);
        }

        #endregion

        #region Brazier / Campfire Flicker

        void CollectDungeonLights()
        {
            dungeonLights.Clear();
            var pee = GameManager.Instance != null ? GameManager.Instance.PlayerEnterExit : null;
            if (pee == null || pee.Dungeon == null)
                return;

            Light[] lights = pee.Dungeon.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                Light L = lights[i];
                if (L == null || L.type != LightType.Point)
                    continue;
                // Skip player torch if somehow parented under dungeon
                if (playerTorchLight != null && L == playerTorchLight)
                    continue;
                dungeonLights.Add(L);
            }
        }

        void ClearFlickerLists()
        {
            // Restore base intensity/range on previously flickered lights
            for (int i = 0; i < flickerActive.Count; i++)
            {
                Light L = flickerActive[i];
                if (L == null)
                    continue;
                if (i < flickerBaseIntensity.Count)
                    L.intensity = flickerBaseIntensity[i];
                if (i < flickerBaseRange.Count)
                    L.range = flickerBaseRange[i];
            }
            flickerActive.Clear();
            flickerBaseIntensity.Clear();
            flickerBaseRange.Clear();
            dungeonLights.Clear();
        }

        void UpdateBrazierFlicker()
        {
            // Classic preset — skip brazier flicker for vanilla feel
            if (DaggerfallUnity.Settings != null && DaggerfallUnity.Settings.RetroRenderingMode > 0)
                return;

            lightRefreshTimer -= Time.deltaTime;
            if (lightRefreshTimer <= 0f)
            {
                lightRefreshTimer = LightRefreshInterval;
                RefreshClosestLights();
            }

            float time = Time.time;
            for (int i = 0; i < flickerActive.Count; i++)
            {
                Light L = flickerActive[i];
                if (L == null || !L.enabled)
                    continue;
                float baseI = flickerBaseIntensity[i];
                float baseR = flickerBaseRange[i];
                float flicker = 1f
                    + 0.08f * Mathf.Sin(time * 5.8f + i * 1.9f)
                    + 0.045f * Mathf.Sin(time * 11.2f + i * 2.7f)
                    + 0.02f * Mathf.Sin(time * 17.5f + i);
                L.intensity = baseI * flicker;
                L.range = baseR * (1f + 0.04f * Mathf.Sin(time * 3.3f + i));
                L.color = Color.Lerp(L.color, theme.TorchWarmth, 0.2f);
            }
        }

        void RefreshClosestLights()
        {
            // Restore previous
            for (int i = 0; i < flickerActive.Count; i++)
            {
                Light L = flickerActive[i];
                if (L == null)
                    continue;
                L.intensity = flickerBaseIntensity[i];
                L.range = flickerBaseRange[i];
            }
            flickerActive.Clear();
            flickerBaseIntensity.Clear();
            flickerBaseRange.Clear();

            if (GameManager.Instance == null || GameManager.Instance.PlayerObject == null)
                return;
            Vector3 playerPos = GameManager.Instance.PlayerObject.transform.position;

            // Simple selection of N nearest enabled lights
            for (int n = 0; n < MaxFlickerLights; n++)
            {
                Light best = null;
                float bestDist = LightCullDistance;
                for (int i = 0; i < dungeonLights.Count; i++)
                {
                    Light L = dungeonLights[i];
                    if (L == null || !L.enabled)
                        continue;
                    if (flickerActive.Contains(L))
                        continue;
                    float d = Vector3.Distance(playerPos, L.transform.position);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = L;
                    }
                }
                if (best == null)
                    break;
                flickerActive.Add(best);
                flickerBaseIntensity.Add(best.intensity > 0.01f ? best.intensity : 1f);
                flickerBaseRange.Add(best.range > 0.01f ? best.range : 8f);
            }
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
