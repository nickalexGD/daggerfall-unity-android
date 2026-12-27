// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using DaggerfallConnect;
using DaggerfallWorkshop.Game.Weather;
using DaggerfallWorkshop.Utility;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Lightweight player-anchored ambient particle rig.
    /// Modes adapt to biome, time of day, weather, and indoor/outdoor state.
    /// Uses a soft radial procedural sprite — no missing-shader pink boxes.
    /// </summary>
    public class AmbientParticleRig : MonoBehaviour
    {
        public enum ParticleMode
        {
            Off = 0,
            Fireflies,
            LeavesDust,
            SandDust,
            SnowFlurry,
            InteriorDust,
            HearthEmbers,
            DungeonMist,
        }

        ParticleSystem ps;
        ParticleSystem.MainModule main;
        ParticleSystem.EmissionModule emission;
        ParticleSystem.ShapeModule shape;
        ParticleSystem.VelocityOverLifetimeModule velocity;
        ParticleSystem.ColorOverLifetimeModule colorOverLifetime;
        ParticleMode currentMode = ParticleMode.Off;
        Material particleMat;
        Texture2D softCircle;
        Transform followTarget;
        Color hearthTint = new Color(1f, 0.55f, 0.25f, 0.65f);

        public ParticleMode CurrentMode { get { return currentMode; } }

        public static AmbientParticleRig Create(Transform parent)
        {
            var go = new GameObject("AmbientParticleRig");
            if (parent != null)
                go.transform.SetParent(parent, false);
            return go.AddComponent<AmbientParticleRig>();
        }

        void Awake()
        {
            BuildMaterial();
            BuildParticleSystem();
            SetMode(ParticleMode.Off);
        }

        void OnDestroy()
        {
            if (particleMat != null)
                Destroy(particleMat);
            if (softCircle != null)
                Destroy(softCircle);
        }

        void LateUpdate()
        {
            if (followTarget == null)
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerObject != null)
                    followTarget = GameManager.Instance.PlayerObject.transform;
                else
                    return;
            }

            // Anchor slightly above player; no per-frame allocations
            Vector3 p = followTarget.position;
            transform.position = new Vector3(p.x, p.y + 1.2f, p.z);
        }

        public void SetFollowTarget(Transform target)
        {
            followTarget = target;
        }

        public void SetHearthTint(Color tint)
        {
            hearthTint = tint;
            if (currentMode == ParticleMode.HearthEmbers)
                ApplyModeVisuals(ParticleMode.HearthEmbers);
        }

        public void SetMode(ParticleMode mode)
        {
            if (ps == null)
                return;

            if (mode == currentMode)
            {
                // Keep emission state in sync even if mode unchanged (e.g. toggle off)
                bool wantOn = mode != ParticleMode.Off;
                if (ps.isPlaying != wantOn)
                {
                    if (wantOn) ps.Play(true);
                    else { ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); }
                }
                return;
            }

            currentMode = mode;
            ApplyModeVisuals(mode);

            if (mode == ParticleMode.Off)
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            else if (!ps.isPlaying)
            {
                ps.Play(true);
            }
        }

        /// <summary>
        /// Pick a mode from world context. Safe with null managers.
        /// </summary>
        public void UpdateFromWorldContext(
            bool indoors,
            bool inDungeon,
            bool isNight,
            WeatherType weather,
            ClimateNatureSets nature,
            DFLocation.ClimateBaseType climateBase,
            DFLocation.BuildingTypes buildingType)
        {
            if (DaggerfallUnity.Settings != null && !DaggerfallUnity.Settings.EnableWorldAtmosphere)
            {
                SetMode(ParticleMode.Off);
                return;
            }

            if (inDungeon)
            {
                SetMode(ParticleMode.DungeonMist);
                return;
            }

            if (indoors)
            {
                if (buildingType == DFLocation.BuildingTypes.Tavern ||
                    buildingType == DFLocation.BuildingTypes.WeaponSmith ||
                    buildingType == DFLocation.BuildingTypes.Armorer ||
                    buildingType == DFLocation.BuildingTypes.Temple)
                {
                    SetMode(ParticleMode.HearthEmbers);
                }
                else
                {
                    SetMode(ParticleMode.InteriorDust);
                }
                return;
            }

            // Outdoor
            if (weather == WeatherType.Snow)
            {
                SetMode(ParticleMode.SnowFlurry);
                return;
            }

            if (climateBase == DFLocation.ClimateBaseType.Desert ||
                nature == ClimateNatureSets.Desert ||
                nature == ClimateNatureSets.SubTropical)
            {
                SetMode(ParticleMode.SandDust);
                return;
            }

            if (nature == ClimateNatureSets.Mountains ||
                climateBase == DFLocation.ClimateBaseType.Mountain)
            {
                // Snowy mountains get flurries at night / overcast; otherwise crisp dust
                if (weather == WeatherType.Overcast || weather == WeatherType.Fog || isNight)
                    SetMode(ParticleMode.SnowFlurry);
                else
                    SetMode(ParticleMode.SandDust);
                return;
            }

            if (isNight &&
                (nature == ClimateNatureSets.TemperateWoodland ||
                 nature == ClimateNatureSets.WoodlandHills ||
                 nature == ClimateNatureSets.RainForest ||
                 nature == ClimateNatureSets.HauntedWoodlands ||
                 climateBase == DFLocation.ClimateBaseType.Temperate ||
                 climateBase == DFLocation.ClimateBaseType.Swamp))
            {
                SetMode(ParticleMode.Fireflies);
                return;
            }

            if (weather == WeatherType.Overcast ||
                weather == WeatherType.Cloudy ||
                weather == WeatherType.Fog ||
                weather == WeatherType.Rain ||
                weather == WeatherType.Thunder)
            {
                SetMode(ParticleMode.LeavesDust);
                return;
            }

            // Quiet daytime temperate: sparse dust motes
            SetMode(ParticleMode.LeavesDust);
        }

        void BuildMaterial()
        {
            softCircle = CreateSoftCircleTexture(64);
            // SoftParticle is AlwaysIncludedShaders (depth-tested). Fall back for editor/desktop.
            Shader shader = Shader.Find("Daggerfall/SoftParticle");
            if (shader == null)
                shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null)
                shader = Shader.Find("Legacy Shaders/Particles/Additive");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            if (shader == null)
                shader = Shader.Find("Unlit/Transparent");

            particleMat = new Material(shader);
            particleMat.mainTexture = softCircle;
            particleMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            if (particleMat.HasProperty("_Color"))
                particleMat.SetColor("_Color", Color.white);
            if (particleMat.HasProperty("_TintColor"))
                particleMat.SetColor("_TintColor", new Color(1f, 1f, 1f, 0.5f));
        }

        void BuildParticleSystem()
        {
            ps = gameObject.AddComponent<ParticleSystem>();
            var renderer = gameObject.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.material = particleMat;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 48;
            main.startSpeed = 0.15f;
            main.startSize = 0.08f;
            main.startLifetime = 4f;
            main.gravityModifier = 0f;
            main.scalingMode = ParticleSystemScalingMode.Local;

            emission = ps.emission;
            emission.rateOverTime = 0f;

            shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(10f, 4f, 10f);

            velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;

            colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = false;
        }

        void ApplyModeVisuals(ParticleMode mode)
        {
            main = ps.main;
            emission = ps.emission;
            shape = ps.shape;
            velocity = ps.velocityOverLifetime;
            colorOverLifetime = ps.colorOverLifetime;

            switch (mode)
            {
                case ParticleMode.Fireflies:
                    main.maxParticles = 36;
                    main.startLifetime = 5f;
                    main.startSize = 0.06f;
                    main.startSpeed = 0.05f;
                    main.startColor = new Color(1f, 0.85f, 0.35f, 0.7f);
                    main.gravityModifier = 0f;
                    emission.rateOverTime = 6f;
                    shape.scale = new Vector3(12f, 3f, 12f);
                    velocity.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
                    velocity.y = new ParticleSystem.MinMaxCurve(-0.05f, 0.12f);
                    velocity.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
                    colorOverLifetime.color = new ParticleSystem.MinMaxGradient(
                        new Gradient
                        {
                            colorKeys = new[]
                            {
                                new GradientColorKey(new Color(1f, 0.9f, 0.4f), 0f),
                                new GradientColorKey(new Color(1f, 0.7f, 0.2f), 1f),
                            },
                            alphaKeys = new[]
                            {
                                new GradientAlphaKey(0f, 0f),
                                new GradientAlphaKey(0.75f, 0.3f),
                                new GradientAlphaKey(0f, 1f),
                            }
                        });
                    break;

                case ParticleMode.LeavesDust:
                    main.maxParticles = 28;
                    main.startLifetime = 6f;
                    main.startSize = 0.1f;
                    main.startSpeed = 0.4f;
                    main.startColor = new Color(0.55f, 0.4f, 0.2f, 0.45f);
                    main.gravityModifier = 0.02f;
                    emission.rateOverTime = 4f;
                    shape.scale = new Vector3(14f, 5f, 14f);
                    velocity.x = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
                    velocity.y = new ParticleSystem.MinMaxCurve(-0.3f, 0.05f);
                    velocity.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
                    colorOverLifetime.color = FadeGradient(new Color(0.6f, 0.45f, 0.25f));
                    break;

                case ParticleMode.SandDust:
                    main.maxParticles = 32;
                    main.startLifetime = 3.5f;
                    main.startSize = 0.07f;
                    main.startSpeed = 0.9f;
                    main.startColor = new Color(0.85f, 0.72f, 0.45f, 0.35f);
                    main.gravityModifier = 0.01f;
                    emission.rateOverTime = 7f;
                    shape.scale = new Vector3(16f, 3f, 16f);
                    velocity.x = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
                    velocity.y = new ParticleSystem.MinMaxCurve(-0.1f, 0.15f);
                    velocity.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
                    colorOverLifetime.color = FadeGradient(new Color(0.9f, 0.75f, 0.5f));
                    break;

                case ParticleMode.SnowFlurry:
                    main.maxParticles = 40;
                    main.startLifetime = 5f;
                    main.startSize = 0.05f;
                    main.startSpeed = 0.35f;
                    main.startColor = new Color(0.9f, 0.95f, 1f, 0.55f);
                    main.gravityModifier = 0.05f;
                    emission.rateOverTime = 8f;
                    shape.scale = new Vector3(14f, 6f, 14f);
                    velocity.x = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
                    velocity.y = new ParticleSystem.MinMaxCurve(-0.6f, -0.2f);
                    velocity.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
                    colorOverLifetime.color = FadeGradient(Color.white);
                    break;

                case ParticleMode.InteriorDust:
                    main.maxParticles = 22;
                    main.startLifetime = 7f;
                    main.startSize = 0.04f;
                    main.startSpeed = 0.03f;
                    main.startColor = new Color(0.85f, 0.8f, 0.7f, 0.3f);
                    main.gravityModifier = 0f;
                    emission.rateOverTime = 3f;
                    shape.scale = new Vector3(5f, 2.5f, 5f);
                    velocity.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
                    velocity.y = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
                    velocity.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
                    colorOverLifetime.color = FadeGradient(new Color(0.9f, 0.85f, 0.75f));
                    break;

                case ParticleMode.HearthEmbers:
                    main.maxParticles = 24;
                    main.startLifetime = 2.5f;
                    main.startSize = 0.04f;
                    main.startSpeed = 0.2f;
                    main.startColor = hearthTint;
                    main.gravityModifier = -0.02f;
                    emission.rateOverTime = 5f;
                    shape.scale = new Vector3(3f, 2f, 3f);
                    velocity.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
                    velocity.y = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
                    velocity.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
                    colorOverLifetime.color = FadeGradient(hearthTint);
                    break;

                case ParticleMode.DungeonMist:
                    main.maxParticles = 20;
                    main.startLifetime = 8f;
                    main.startSize = 0.35f;
                    main.startSpeed = 0.04f;
                    main.startColor = new Color(0.55f, 0.65f, 0.7f, 0.18f);
                    main.gravityModifier = 0f;
                    emission.rateOverTime = 2.5f;
                    shape.scale = new Vector3(8f, 2f, 8f);
                    velocity.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
                    velocity.y = new ParticleSystem.MinMaxCurve(-0.02f, 0.04f);
                    velocity.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
                    colorOverLifetime.color = FadeGradient(new Color(0.6f, 0.7f, 0.75f));
                    break;

                default:
                    emission.rateOverTime = 0f;
                    break;
            }
        }

        static ParticleSystem.MinMaxGradient FadeGradient(Color c)
        {
            return new ParticleSystem.MinMaxGradient(new Gradient
            {
                colorKeys = new[]
                {
                    new GradientColorKey(c, 0f),
                    new GradientColorKey(c, 1f),
                },
                alphaKeys = new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(c.a, 0.25f),
                    new GradientAlphaKey(0f, 1f),
                }
            });
        }

        static Texture2D CreateSoftCircleTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "AmbientSoftCircle";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a; // soft falloff
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply(false, true);
            return tex;
        }
    }
}
