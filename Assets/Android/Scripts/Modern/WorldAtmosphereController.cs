// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Weather;
using DaggerfallWorkshop.Utility;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Phase 2 atmosphere: dynamic engine fog, pooled night town lighting, and ambient particles.
    /// Hooks alongside WeatherManager / WorldTime without fighting indoor/dungeon fog.
    /// Responds live to Visual Showcase time-of-day and weather changes.
    /// </summary>
    public class WorldAtmosphereController : MonoBehaviour
    {
        public static WorldAtmosphereController Instance { get; private set; }

        const int LightPoolSize = 16;
        const int MaxActiveRealtimeLights = 7;
        const float LightCullDistance = 42f;
        const float LightRefreshInterval = 0.35f;

        static readonly Color WarmAmber = new Color(1f, 0.678f, 0.361f); // #FFAD5C

        AmbientParticleRig particleRig;
        readonly List<Light> lightPool = new List<Light>(LightPoolSize);
        readonly List<Transform> lightAnchors = new List<Transform>(64);
        readonly List<LightCandidate> candidates = new List<LightCandidate>(64);

        float lightRefreshTimer;
        Color currentFogColor = Color.gray;
        float currentFogDensity;
        float currentFogStart;
        float currentFogEnd;
        FogMode currentFogMode = FogMode.Linear;
        bool fogInitialized;
        bool lightsOn;

        struct LightCandidate
        {
            public Vector3 position;
            public float priority;
        }

        void Awake()
        {
            Instance = this;
            particleRig = AmbientParticleRig.Create(transform);
            BuildLightPool();

            WeatherManager.OnWeatherChange += OnWeatherChange;
            WorldTime.OnNewHour += OnTimePulse;
            WorldTime.OnDawn += OnTimePulse;
            WorldTime.OnDusk += OnTimePulse;
            WorldTime.OnCityLightsOn += OnCityLightsOn;
            WorldTime.OnCityLightsOff += OnCityLightsOff;
            PlayerEnterExit.OnTransitionInterior += OnTransitionInterior;
            PlayerEnterExit.OnTransitionExterior += OnTransitionExterior;
            PlayerEnterExit.OnTransitionDungeonInterior += OnTransitionDungeon;
            PlayerEnterExit.OnTransitionDungeonExterior += OnTransitionExterior;
            PlayerGPS.OnEnterLocationRect += OnEnterLocation;
            PlayerGPS.OnExitLocationRect += OnExitLocation;
            StreamingWorld.OnUpdateLocationGameObject += OnLocationUpdated;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            WeatherManager.OnWeatherChange -= OnWeatherChange;
            WorldTime.OnNewHour -= OnTimePulse;
            WorldTime.OnDawn -= OnTimePulse;
            WorldTime.OnDusk -= OnTimePulse;
            WorldTime.OnCityLightsOn -= OnCityLightsOn;
            WorldTime.OnCityLightsOff -= OnCityLightsOff;
            PlayerEnterExit.OnTransitionInterior -= OnTransitionInterior;
            PlayerEnterExit.OnTransitionExterior -= OnTransitionExterior;
            PlayerEnterExit.OnTransitionDungeonInterior -= OnTransitionDungeon;
            PlayerEnterExit.OnTransitionDungeonExterior -= OnTransitionExterior;
            PlayerGPS.OnEnterLocationRect -= OnEnterLocation;
            PlayerGPS.OnExitLocationRect -= OnExitLocation;
            StreamingWorld.OnUpdateLocationGameObject -= OnLocationUpdated;
        }

        void Start()
        {
            SyncLightsFlagFromWorld();
            ForceRefresh();
        }

        void LateUpdate()
        {
            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableWorldAtmosphere)
            {
                if (particleRig != null)
                    particleRig.SetMode(AmbientParticleRig.ParticleMode.Off);
                DisableAllPoolLights();
                return;
            }

            UpdateFog();
            UpdateParticles();
            UpdateNightLights();
        }

        /// <summary>Call after Visual Showcase time/weather changes if needed — LateUpdate already polls live state.</summary>
        public void ForceRefresh()
        {
            fogInitialized = false;
            lightRefreshTimer = 0f;
            CollectLightAnchors();
            SyncLightsFlagFromWorld();
        }

        #region Fog

        void UpdateFog()
        {
            var pee = GameManager.Instance != null ? GameManager.Instance.PlayerEnterExit : null;
            if (pee != null && pee.IsPlayerInside)
            {
                // Leave WeatherManager interior/dungeon fog alone
                return;
            }

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || dfUnity.WorldTime == null)
                return;

            DaggerfallDateTime now = dfUnity.WorldTime.Now;
            WeatherType weather = WeatherType.Sunny;
            if (GameManager.Instance != null &&
                GameManager.Instance.WeatherManager != null &&
                GameManager.Instance.WeatherManager.PlayerWeather != null)
            {
                weather = GameManager.Instance.WeatherManager.PlayerWeather.WeatherType;
            }

            DFLocation.ClimateBaseType climate = DFLocation.ClimateBaseType.Temperate;
            if (GameManager.Instance != null &&
                GameManager.Instance.PlayerGPS != null)
            {
                climate = GameManager.Instance.PlayerGPS.ClimateSettings.ClimateType;
            }

            float tod = EvaluateTimeOfDayFactor(now.Hour, now.Minute);
            EvaluateFogTarget(tod, climate, weather, out FogMode mode, out float density, out float start, out float end, out Color color);

            // Respect VisualPresetApplier mood
            float presetMul = EvaluatePresetFogMultiplier();
            density *= presetMul;
            if (mode == FogMode.Linear)
            {
                // Richer haze → shorter end distance
                end = Mathf.Lerp(end, end * 0.72f, Mathf.Clamp01(presetMul - 1f));
            }

            if (!fogInitialized)
            {
                currentFogMode = mode;
                currentFogDensity = density;
                currentFogStart = start;
                currentFogEnd = end;
                currentFogColor = color;
                fogInitialized = true;
            }
            else
            {
                float t = 1f - Mathf.Exp(-3.5f * Time.deltaTime);
                // Mode switches instantly when weather changes dramatically
                if (mode != currentFogMode)
                {
                    currentFogMode = mode;
                    currentFogDensity = density;
                    currentFogStart = start;
                    currentFogEnd = end;
                }
                else
                {
                    currentFogDensity = Mathf.Lerp(currentFogDensity, density, t);
                    currentFogStart = Mathf.Lerp(currentFogStart, start, t);
                    currentFogEnd = Mathf.Lerp(currentFogEnd, end, t);
                }
                currentFogColor = Color.Lerp(currentFogColor, color, t);
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = currentFogMode;
            RenderSettings.fogDensity = currentFogDensity;
            RenderSettings.fogStartDistance = currentFogStart;
            RenderSettings.fogEndDistance = currentFogEnd;
            // currentFogColor already eases toward targetFogColor above; do not re-lerp
            // against RenderSettings.fogColor (that self-feeds and discards sky color).
            RenderSettings.fogColor = currentFogColor;
        }

        static float EvaluateTimeOfDayFactor(int hour, int minute)
        {
            // 0=dawn, 0.33=midday, 0.66=sunset, 1=night — piecewise for color blending
            float h = hour + minute / 60f;
            return h;
        }

        void EvaluateFogTarget(
            float hour,
            DFLocation.ClimateBaseType climate,
            WeatherType weather,
            out FogMode mode,
            out float density,
            out float start,
            out float end,
            out Color color)
        {
            // Base TOD palette — keep daytime fog a cooler atmospheric slate (not pale white)
            // so distant mountain silhouettes retain shaded rock/snow instead of washing out.
            Color dawn = new Color(0.52f, 0.56f, 0.74f);      // cool blue-violet
            Color midday = new Color(0.56f, 0.62f, 0.72f);    // crisp atmospheric slate
            Color sunset = new Color(0.88f, 0.64f, 0.40f);    // warm golden-amber
            Color night = new Color(0.26f, 0.32f, 0.46f);     // deep slate-blue

            Color todColor;
            float todDensityBoost;
            float todEnd;
            // Clear-night exteriors previously used Linear fog ending at 850m. With deferred
            // excludeSkybox that fully fogged terrain into a flat fog-colored slab under an
            // unfogged 2D sky — the "blocky fog planes" look. Prefer ExponentialSquared-style
            // smooth distance fog at night; keep Linear with long ends for daytime depth.
            //
            // Exp² math: fogFactor = exp(-(density * dist)^2). At density 0.0017 and
            // mountain range ~1500m → exp(-6.5) ≈ 0.0015 → 99.85% solid fog color (flat
            // white silhouette). Target ~0.0005–0.0008 so mid trees (~200–350m) keep light
            // haze while mountains (~1200–1800m) only reach ~50–75% haze.
            bool preferNightExponential = false;
            if (hour >= 5f && hour < 8f)
            {
                float t = (hour - 5f) / 3f;
                todColor = Color.Lerp(night, dawn, t);
                todDensityBoost = Mathf.Lerp(0.00055f, 0.0007f, t);
                todEnd = Mathf.Lerp(2200f, 1800f, t);
                preferNightExponential = t < 0.45f;
            }
            else if (hour >= 8f && hour < 16f)
            {
                float t = (hour - 8f) / 8f;
                todColor = Color.Lerp(dawn, midday, Mathf.Clamp01(t * 2f));
                if (t > 0.5f)
                    todColor = Color.Lerp(midday, midday, 1f);
                todDensityBoost = 0.0005f;
                todEnd = 2400f;
            }
            else if (hour >= 16f && hour < 20f)
            {
                float t = (hour - 16f) / 4f;
                todColor = Color.Lerp(midday, sunset, Mathf.Clamp01(t * 1.4f));
                if (t > 0.55f)
                    todColor = Color.Lerp(sunset, night, (t - 0.55f) / 0.45f);
                todDensityBoost = Mathf.Lerp(0.00055f, 0.0006f, t);
                todEnd = Mathf.Lerp(2200f, 2300f, t);
                preferNightExponential = t > 0.55f;
            }
            else
            {
                todColor = night;
                todDensityBoost = 0.00055f;
                todEnd = 2400f;
                preferNightExponential = true;
            }

            // Climate modulation
            switch (climate)
            {
                case DFLocation.ClimateBaseType.Desert:
                    todColor = Color.Lerp(todColor, new Color(0.9f, 0.78f, 0.55f), 0.35f);
                    todDensityBoost *= 1.15f;
                    todEnd *= 0.9f;
                    break;
                case DFLocation.ClimateBaseType.Swamp:
                    todColor = Color.Lerp(todColor, new Color(0.5f, 0.62f, 0.55f), 0.3f);
                    todDensityBoost *= 1.45f;
                    todEnd *= 0.75f;
                    break;
                case DFLocation.ClimateBaseType.Mountain:
                    // Mild cool lift only — strong pale lerp flattened distant ridges to white.
                    todColor = Color.Lerp(todColor, new Color(0.68f, 0.74f, 0.82f), 0.15f);
                    todDensityBoost *= 0.9f;
                    todEnd *= 1.12f;
                    break;
            }

            // Weather
            mode = preferNightExponential ? FogMode.ExponentialSquared : FogMode.Linear;
            density = todDensityBoost;
            start = 0f;
            end = todEnd;
            color = todColor;

            switch (weather)
            {
                case WeatherType.Overcast:
                case WeatherType.Cloudy:
                    // Soft mid-range haze. Day stays Linear with a long end so mountains
                    // keep shaded silhouettes. Night Exp² uses a gentle density floor —
                    // 0.0016 still hit ~98% haze at 1200m (flat slab).
                    density = Mathf.Max(density, 0.00065f);
                    end = Mathf.Max(end * 0.98f, 2100f);
                    color = Color.Lerp(color, new Color(0.48f, 0.52f, 0.58f), 0.30f);
                    if (preferNightExponential)
                        mode = FogMode.ExponentialSquared;
                    break;
                case WeatherType.Rain:
                    // Exp²: clearer near/mid trees, thicker only at far range.
                    // 0.0024 → 98%+ haze by 1200m; 0.0009 keeps mountain form visible.
                    mode = FogMode.ExponentialSquared;
                    density = Mathf.Max(0.0009f, density * 1.35f);
                    color = Color.Lerp(color, new Color(0.40f, 0.44f, 0.50f), 0.35f);
                    break;
                case WeatherType.Thunder:
                    mode = FogMode.ExponentialSquared;
                    density = Mathf.Max(0.0011f, density * 1.55f);
                    color = Color.Lerp(color, new Color(0.30f, 0.33f, 0.40f), 0.45f);
                    break;
                case WeatherType.Fog:
                    // Dense weather fog is intentional, but still avoid near-white tint.
                    // ExponentialSquared eases into the sky dome without a hard horizon slab.
                    mode = FogMode.ExponentialSquared;
                    density = Mathf.Max(0.0045f, density * 3.5f);
                    {
                        float dayFogGrey = 1f - GetSmoothNightAmount();
                        if (dayFogGrey > 0.05f)
                            color = Color.Lerp(color, new Color(0.46f, 0.50f, 0.56f), 0.30f * dayFogGrey);
                    }
                    break;
                case WeatherType.Snow:
                    // Playtest v1.0.86: Exp² @ 0.0017 still gave exp(-(0.0017*1500)^2)≈0.0015
                    // → 99.85% solid fog = flat white mountain silhouettes. Mid pines at
                    // ~200–350m looked fine (~11–30% haze). Drop to ~0.00065 so 1200–1800m
                    // mountains land at ~45–75% haze with cool slate tint (not near-white).
                    mode = FogMode.ExponentialSquared;
                    density = Mathf.Max(0.00065f, density * 1.15f);
                    color = Color.Lerp(color, new Color(0.58f, 0.64f, 0.72f), 0.28f);
                    break;
                default:
                    // Sunny day: linear atmospheric depth. Clear night: smooth exp² haze.
                    mode = preferNightExponential ? FogMode.ExponentialSquared : FogMode.Linear;
                    break;
            }

            // After all climate/weather tints: pull night fog toward the live sky clear color
            // so distant terrain never forms a bright pale band under the dark sky dome.
            float nightAmount = GetSmoothNightAmount();
            if (nightAmount > 0f)
            {
                Color nightTarget = ResolveNightFogTarget(weather);
                color = Color.Lerp(color, nightTarget, nightAmount);
            }
        }

        /// <summary>
        /// 1 at night (20:00–05:00), 0 during day (07:00–17:00), SmoothStep ramps at dusk/dawn.
        /// </summary>
        static float GetSmoothNightAmount()
        {
            if (DaggerfallUnity.Instance == null || DaggerfallUnity.Instance.WorldTime == null)
                return 0f;

            DaggerfallDateTime now = DaggerfallUnity.Instance.WorldTime.Now;
            if (now == null)
                return 0f;

            float hourFloat = now.Hour + now.Minute / 60f;
            if (hourFloat >= 20f || hourFloat < 5f)
                return 1f;
            if (hourFloat >= 7f && hourFloat < 17f)
                return 0f;
            if (hourFloat >= 17f)
                return Mathf.SmoothStep(0f, 1f, (hourFloat - 17f) / 3f);
            // 05:00–07:00
            return Mathf.SmoothStep(1f, 0f, (hourFloat - 5f) / 2f);
        }

        static Color ResolveNightFogTarget(WeatherType weather)
        {
            // Match the live sky HORIZON band (not a capped night-blue that sits darker/lighter
            // than the panorama rim). Capping below the sky created the harsh brown→fog seam.
            Color fallback = new Color(0.04f, 0.05f, 0.09f, 1f);

            DaggerfallSky sky = null;
            WeatherManager weatherManager = GameManager.Instance != null
                ? GameManager.Instance.WeatherManager
                : null;
            if (weatherManager != null)
                sky = weatherManager.DaggerfallSky;
            if (sky == null && GameManager.Instance != null)
                sky = GameManager.Instance.SkyRig;

            Color nightTarget = fallback;
            if (sky != null)
            {
                // Prefer averaged horizon rows from the 3D sky textures.
                Color horizon = sky.HorizonFogColor;
                if (horizon.a <= 0f || (horizon.r + horizon.g + horizon.b) < 0.001f)
                    horizon = sky.CameraClearColor;
                horizon.a = 1f;

                float maxChannel = Mathf.Max(horizon.r, Mathf.Max(horizon.g, horizon.b));
                // Accept any plausible night/dusk horizon (sky art, not daytime mid-greys).
                if (maxChannel > 0.001f && maxChannel <= 0.55f)
                    nightTarget = horizon;
            }

            nightTarget.a = 1f;

            // Fog/snow: tiny lift so particles/terrain don't silhouette harsher than the dome,
            // but stay locked to the sky hue — do not clamp below the horizon sample.
            if (weather == WeatherType.Snow || weather == WeatherType.Fog)
            {
                nightTarget.r = Mathf.Clamp01(nightTarget.r + 0.01f);
                nightTarget.g = Mathf.Clamp01(nightTarget.g + 0.012f);
                nightTarget.b = Mathf.Clamp01(nightTarget.b + 0.015f);
            }

            return nightTarget;
        }

        static float EvaluatePresetFogMultiplier()
        {
            var s = DaggerfallUnity.Settings;
            if (s == null)
                return 1f;
            // Classic DOS — lighter fog
            if (s.RetroRenderingMode > 0)
                return 0.55f;
            // Moody — richer haze (vignette + strong bloom)
            if (s.VignetteEnable && s.BloomEnable && s.BloomIntensity >= 1.2f)
                return 1.35f;
            // Crisp — subtle
            return 0.9f;
        }

        #endregion

        #region Particles

        void UpdateParticles()
        {
            if (particleRig == null)
                return;

            var gm = GameManager.Instance;
            if (gm == null)
                return;

            bool indoors = gm.IsPlayerInside;
            bool inDungeon = gm.IsPlayerInsideDungeon;
            bool isNight = false;
            if (DaggerfallUnity.Instance != null && DaggerfallUnity.Instance.WorldTime != null)
                isNight = DaggerfallUnity.Instance.WorldTime.Now.IsNight;

            WeatherType weather = WeatherType.Sunny;
            if (gm.WeatherManager != null && gm.WeatherManager.PlayerWeather != null)
                weather = gm.WeatherManager.PlayerWeather.WeatherType;

            ClimateNatureSets nature = ClimateNatureSets.TemperateWoodland;
            DFLocation.ClimateBaseType climate = DFLocation.ClimateBaseType.Temperate;
            if (gm.PlayerGPS != null)
            {
                climate = gm.PlayerGPS.ClimateSettings.ClimateType;
                nature = ClimateSwaps.FromAPITextureSet(gm.PlayerGPS.ClimateSettings.NatureSet);
            }

            DFLocation.BuildingTypes buildingType = DFLocation.BuildingTypes.None;
            if (indoors && gm.PlayerEnterExit != null)
                buildingType = gm.PlayerEnterExit.BuildingType;

            particleRig.UpdateFromWorldContext(indoors, inDungeon, isNight, weather, nature, climate, buildingType);
        }

        #endregion

        #region Night Lights

        void BuildLightPool()
        {
            for (int i = 0; i < LightPoolSize; i++)
            {
                var go = new GameObject("AtmosphereLight_" + i);
                go.transform.SetParent(transform, false);
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = WarmAmber;
                light.range = 9f;
                light.intensity = 0f;
                light.shadows = LightShadows.None;
                light.renderMode = LightRenderMode.ForcePixel;
                light.enabled = false;
                lightPool.Add(light);
            }
        }

        void OnCityLightsOn()
        {
            lightsOn = true;
            lightRefreshTimer = 0f;
        }

        void OnCityLightsOff()
        {
            lightsOn = false;
            DisableAllPoolLights();
        }

        void SyncLightsFlagFromWorld()
        {
            if (DaggerfallUnity.Instance != null && DaggerfallUnity.Instance.WorldTime != null)
                lightsOn = DaggerfallUnity.Instance.WorldTime.Now.IsCityLightsOn;
        }

        void UpdateNightLights()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.PlayerObject == null)
                return;
            if (gm.IsPlayerInside)
            {
                DisableAllPoolLights();
                return;
            }

            // Also light during gloomy weather in towns
            bool gloomy = false;
            if (gm.WeatherManager != null && gm.WeatherManager.PlayerWeather != null)
            {
                var w = gm.WeatherManager.PlayerWeather.WeatherType;
                gloomy = w == WeatherType.Fog || w == WeatherType.Thunder || w == WeatherType.Rain || w == WeatherType.Overcast;
            }

            bool wantLights = lightsOn || (gloomy && gm.PlayerGPS != null && gm.PlayerGPS.IsPlayerInLocationRect);
            if (!wantLights || (DaggerfallUnity.Settings != null && !DaggerfallUnity.Settings.EnableNightTownLighting))
            {
                DisableAllPoolLights();
                return;
            }

            lightRefreshTimer -= Time.deltaTime;
            if (lightRefreshTimer <= 0f)
            {
                lightRefreshTimer = LightRefreshInterval;
                AssignClosestLights(gm.PlayerObject.transform.position);
            }

            // Organic flicker — no allocations
            float time = Time.time;
            for (int i = 0; i < lightPool.Count; i++)
            {
                Light L = lightPool[i];
                if (!L.enabled)
                    continue;
                float flicker = 1f + 0.08f * Mathf.Sin(time * 6.2f + i * 1.7f) + 0.05f * Mathf.Sin(time * 13.1f + i * 3.3f);
                L.intensity = 1.15f * flicker;
            }
        }

        void AssignClosestLights(Vector3 playerPos)
        {
            candidates.Clear();
            for (int i = 0; i < lightAnchors.Count; i++)
            {
                Transform t = lightAnchors[i];
                if (t == null)
                    continue;
                float dist = Vector3.Distance(playerPos, t.position);
                if (dist > LightCullDistance)
                    continue;
                candidates.Add(new LightCandidate
                {
                    position = t.position + Vector3.up * 1.6f,
                    priority = dist,
                });
            }

            // Sort by distance (insertion — small N)
            for (int i = 1; i < candidates.Count; i++)
            {
                var key = candidates[i];
                int j = i - 1;
                while (j >= 0 && candidates[j].priority > key.priority)
                {
                    candidates[j + 1] = candidates[j];
                    j--;
                }
                candidates[j + 1] = key;
            }

            int active = Mathf.Min(MaxActiveRealtimeLights, Mathf.Min(candidates.Count, lightPool.Count));
            for (int i = 0; i < lightPool.Count; i++)
            {
                Light L = lightPool[i];
                if (i < active)
                {
                    L.transform.position = candidates[i].position;
                    L.color = WarmAmber;
                    L.range = 8.5f;
                    L.intensity = 1.15f;
                    L.enabled = true;
                }
                else
                {
                    L.enabled = false;
                    L.intensity = 0f;
                }
            }
        }

        void DisableAllPoolLights()
        {
            for (int i = 0; i < lightPool.Count; i++)
            {
                if (lightPool[i] != null)
                {
                    lightPool[i].enabled = false;
                    lightPool[i].intensity = 0f;
                }
            }
        }

        void CollectLightAnchors()
        {
            lightAnchors.Clear();
            var gm = GameManager.Instance;
            if (gm == null || gm.StreamingWorld == null)
                return;

            DaggerfallLocation loc = gm.StreamingWorld.CurrentPlayerLocationObject;
            if (loc == null)
                return;

            // Native city lights live under Lights nodes / DaggerfallLight
            DaggerfallLight[] existing = loc.GetComponentsInChildren<DaggerfallLight>(true);
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null)
                    lightAnchors.Add(existing[i].transform);
            }

            // Also pick exterior light billboards (archive 210) as anchors when present as standalone
            Billboard[] bills = loc.GetComponentsInChildren<Billboard>(true);
            for (int i = 0; i < bills.Length; i++)
            {
                var db = bills[i] as DaggerfallBillboard;
                if (db == null)
                    continue;
                if (db.Summary.Archive == TextureReader.LightsTextureArchive)
                    lightAnchors.Add(db.transform);
            }
        }

        #endregion

        #region Event Handlers

        void OnWeatherChange(WeatherType weather)
        {
            fogInitialized = false;
            lightRefreshTimer = 0f;
        }

        void OnTimePulse()
        {
            SyncLightsFlagFromWorld();
            lightRefreshTimer = 0f;
        }

        void OnTransitionInterior(PlayerEnterExit.TransitionEventArgs args)
        {
            DisableAllPoolLights();
        }

        void OnTransitionDungeon(PlayerEnterExit.TransitionEventArgs args)
        {
            DisableAllPoolLights();
        }

        void OnTransitionExterior(PlayerEnterExit.TransitionEventArgs args)
        {
            fogInitialized = false;
            CollectLightAnchors();
            lightRefreshTimer = 0f;
        }

        void OnEnterLocation(DFLocation location)
        {
            CollectLightAnchors();
            lightRefreshTimer = 0f;
        }

        void OnExitLocation()
        {
            lightAnchors.Clear();
            DisableAllPoolLights();
        }

        void OnLocationUpdated(GameObject locationObject, bool allowYield)
        {
            CollectLightAnchors();
            lightRefreshTimer = 0f;
        }

        #endregion
    }
}
