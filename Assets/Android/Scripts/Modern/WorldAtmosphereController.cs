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

            // Respect VisualPresetApplier mood — but never inflate clear/overcast
            // fog enough to turn distant mountains into solid color slabs (Moody was 1.35×).
            float presetMul = EvaluatePresetFogMultiplier(weather);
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
            // Base TOD palette — aligned with DaggerfallDateTime.DawnHour (6) / DuskHour (18).
            // At 18:00 the skybox is already dark starry night (IsNight); fog must never stay
            // on warm bright tan against that dome (v1.0.94 playtest washout).
            Color dawn = new Color(0.48f, 0.54f, 0.68f);      // cool blue-violet
            Color midday = new Color(0.50f, 0.58f, 0.68f);    // muted atmospheric slate
            Color mutedDusk = new Color(0.58f, 0.50f, 0.48f); // muted warm dusk (never bright tan)
            Color night = new Color(0.26f, 0.32f, 0.46f);     // deep slate-blue

            Color todColor;
            float todDensityBoost;
            float todEnd;
            // Gentle Exp²: fogFactor = exp(-(density * dist)^2).
            // Sunny ~0.00018 → mid trees keep light haze; 1200–2500m mountains keep silhouette.
            // Aligned with DaggerfallDateTime: night starts at DuskHour (18), not 20:00.
            if (hour < 5f || hour >= 18f)
            {
                // Night — matches starry skybox from 18:00 onward
                todColor = night;
                todDensityBoost = 0.00022f;
                todEnd = 4800f;
            }
            else if (hour < 7f)
            {
                // Dawn 05:00–07:00: night → dawn → midday
                float t = (hour - 5f) / 2f;
                if (t < 0.5f)
                    todColor = Color.Lerp(night, dawn, t * 2f);
                else
                    todColor = Color.Lerp(dawn, midday, (t - 0.5f) * 2f);
                todDensityBoost = Mathf.Lerp(0.00022f, 0.00018f, t);
                todEnd = Mathf.Lerp(4800f, 5200f, t);
            }
            else if (hour < 15.5f)
            {
                // Day 07:00–15:30: cool muted midday atmospheric slate
                todColor = midday;
                todDensityBoost = 0.00018f;
                todEnd = 5200f;
            }
            else
            {
                // Sunset/dusk 15:30–18:00: midday → muted warm dusk → night.
                // At 18:00 todColor is already full night (never bright tan vs starry sky).
                float t = (hour - 15.5f) / 2.5f;
                if (t < 0.5f)
                    todColor = Color.Lerp(midday, mutedDusk, t * 2f);
                else
                    todColor = Color.Lerp(mutedDusk, night, (t - 0.5f) * 2f);
                todDensityBoost = Mathf.Lerp(0.00018f, 0.00022f, t);
                todEnd = Mathf.Lerp(5200f, 4800f, t);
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

            // Weather — always gentle Exp² outdoors so far terrain never becomes a solid wall.
            mode = FogMode.ExponentialSquared;
            density = todDensityBoost;
            start = 0f;
            end = todEnd;
            color = todColor;
            bool clearOrOvercast = false;

            switch (weather)
            {
                case WeatherType.Overcast:
                case WeatherType.Cloudy:
                    // Soft overcast haze — denser than sunny but still silhouette-friendly.
                    density = Mathf.Clamp(density, 0.00024f, 0.00028f);
                    end = Mathf.Max(end, 4800f);
                    color = Color.Lerp(color, new Color(0.46f, 0.50f, 0.56f), 0.28f);
                    clearOrOvercast = true;
                    break;
                case WeatherType.Rain:
                    // Exp²: clearer near/mid trees, thicker only at far range.
                    density = Mathf.Max(0.0009f, density * 1.35f);
                    color = Color.Lerp(color, new Color(0.40f, 0.44f, 0.50f), 0.35f);
                    break;
                case WeatherType.Thunder:
                    density = Mathf.Max(0.0011f, density * 1.55f);
                    color = Color.Lerp(color, new Color(0.30f, 0.33f, 0.40f), 0.45f);
                    break;
                case WeatherType.Fog:
                    // Dense weather fog is intentional, but still avoid near-white tint.
                    density = Mathf.Max(0.0045f, density * 3.5f);
                    {
                        float dayFogGrey = 1f - GetSmoothNightAmount();
                        if (dayFogGrey > 0.05f)
                            color = Color.Lerp(color, new Color(0.46f, 0.50f, 0.56f), 0.30f * dayFogGrey);
                    }
                    break;
                case WeatherType.Snow:
                    // ~0.00090 Exp² → ~99% fog by ~2400m (before far-clip 2600), killing the
                    // hard terrain/sky seam without raising camera far plane / draw cost.
                    density = Mathf.Max(0.00090f, density * 1.55f);
                    color = Color.Lerp(color, new Color(0.58f, 0.64f, 0.72f), 0.28f);
                    break;
                default:
                    // Sunny / clear: slightly denser distance haze so far terrain blends into
                    // the sky dome before far-clip without washing out mid-range pines.
                    if (hour < 5f || hour >= 18f)
                        density = Mathf.Clamp(density, 0.00024f, 0.00028f);
                    else
                        density = Mathf.Clamp(density, 0.00020f, 0.00024f);
                    end = Mathf.Max(end, 4800f);
                    clearOrOvercast = true;
                    break;
            }

            // Softly harmonize fog with the live skybox horizon so distant terrain never
            // fights the dome (clear/overcast/snow — never bright white).
            if (clearOrOvercast || weather == WeatherType.Snow)
                color = SoftBlendTowardSkyHorizon(color);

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
        /// Soft 40% blend toward live sky HorizonFogColor, clamped away from bright white.
        /// </summary>
        static Color SoftBlendTowardSkyHorizon(Color fogColor)
        {
            DaggerfallSky sky = ResolveLiveSky();
            if (sky == null)
                return fogColor;

            Color horizon = sky.HorizonFogColor;
            if (horizon.a <= 0f || (horizon.r + horizon.g + horizon.b) < 0.001f)
                horizon = sky.CameraClearColor;
            horizon.a = 1f;

            // Never pull fog toward near-white / over-bright sky samples.
            float maxChannel = Mathf.Max(horizon.r, Mathf.Max(horizon.g, horizon.b));
            if (maxChannel > 0.72f)
            {
                float scale = 0.72f / maxChannel;
                horizon.r *= scale;
                horizon.g *= scale;
                horizon.b *= scale;
            }

            return Color.Lerp(fogColor, horizon, 0.40f);
        }

        static DaggerfallSky ResolveLiveSky()
        {
            DaggerfallSky sky = null;
            WeatherManager weatherManager = GameManager.Instance != null
                ? GameManager.Instance.WeatherManager
                : null;
            if (weatherManager != null)
                sky = weatherManager.DaggerfallSky;
            if (sky == null && GameManager.Instance != null)
                sky = GameManager.Instance.SkyRig;
            return sky;
        }

        /// <summary>
        /// 1 at night (18:00–05:00, matching DuskHour), 0 during day (07:00–15:30),
        /// SmoothStep ramps at dusk/dawn.
        /// </summary>
        static float GetSmoothNightAmount()
        {
            if (DaggerfallUnity.Instance == null || DaggerfallUnity.Instance.WorldTime == null)
                return 0f;

            DaggerfallDateTime now = DaggerfallUnity.Instance.WorldTime.Now;
            if (now == null)
                return 0f;

            float hourFloat = now.Hour + now.Minute / 60f;
            // Match DaggerfallDateTime.DuskHour (18) / dawn window starting at 05:00.
            if (hourFloat >= 18f || hourFloat < 5f)
                return 1f;
            if (hourFloat >= 7f && hourFloat < 15.5f)
                return 0f;
            if (hourFloat >= 15.5f)
                return Mathf.SmoothStep(0f, 1f, (hourFloat - 15.5f) / 2.5f);
            // 05:00–07:00
            return Mathf.SmoothStep(1f, 0f, (hourFloat - 5f) / 2f);
        }

        static Color ResolveNightFogTarget(WeatherType weather)
        {
            // Match the live sky HORIZON band (not a capped night-blue that sits darker/lighter
            // than the panorama rim). Capping below the sky created the harsh brown→fog seam.
            Color fallback = new Color(0.04f, 0.05f, 0.09f, 1f);

            DaggerfallSky sky = ResolveLiveSky();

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

        static float EvaluatePresetFogMultiplier(WeatherType weather)
        {
            var s = DaggerfallUnity.Settings;
            if (s == null)
                return 1f;
            // Classic DOS — lighter fog
            if (s.RetroRenderingMode > 0)
                return 0.55f;

            float mul = 0.9f; // Crisp default
            // Moody — richer haze (vignette + strong bloom)
            if (s.VignetteEnable && s.BloomEnable && s.BloomIntensity >= 1.2f)
                mul = 1.35f;

            // Cap clear/Sunny/Overcast so Moody cannot recreate white/tan mountain slabs.
            bool nonPrecipitation =
                weather == WeatherType.Sunny ||
                weather == WeatherType.Cloudy ||
                weather == WeatherType.Overcast;
            if (nonPrecipitation)
                mul = Mathf.Min(mul, 1.05f);

            return mul;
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
