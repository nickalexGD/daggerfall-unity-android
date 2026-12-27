// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity
// Original Author: Gavin Clayton (interkarma@dfworkshop.net)
// Contributors:
//
// Notes:
// Android: flat Graphics.DrawTexture sky replaced with a world-locked 3D
// cylinder/dome so yaw tracks real angular FOV (no screen-space whipping).
//

using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Utility.AssetInjection;

namespace DaggerfallWorkshop
{
    /// <summary>
    /// Implementation of Daggerfall's sky backgrounds. Works in both forward and deferred rendering paths.
    /// Renders a world-locked 3D sky cylinder via a dedicated sky camera (depth before MainCamera).
    /// Sets own camera depth to MainCamera.depth-3 so sky is drawn first.
    ///
    /// DO NOT ATTACH THIS SCRIPT TO MAINCAMERA GAMEOBJECT.
    /// Attach to an empty GameObject or use the prefab provided.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class DaggerfallSky : MonoBehaviour
    {
        #region Fields

        // Maximum timescale supported by SetByWorldTime()
        public static float MaxTimeScale = 2000;

        public bool AutoCameraSetup = true;                                 // Automatically setup camera on enable/disable
        public PlayerGPS LocalPlayerGPS;                                    // Set to local PlayerGPS
        [Range(0, 31)]
        public int SkyIndex = 16;                                           // Sky index for daytime skies
        [Range(0, 63)]
        public int SkyFrame = 31;                                           // Sky frame for daytime skies
        public bool IsNight = false;                                        // Swaps sky to night variant based on index
        public bool ShowStars = true;                                       // Draw stars onto night skies
        public Color SkyTintColor = new Color(0.5f, 0.5f, 0.5f, 1.0f);      // Modulates output texture colour
        public float SkyColorScale = 1.0f;                                  // Scales sky color brighter or darker
        public AnimationCurve SkyCurve;                                     // Animation curve of sky
        public WeatherStyle WeatherStyle = WeatherStyle.Normal;             // Style of weather for texture changes

        const int myCameraDepth = -3;           // Relative camera depth to main camera
        const int skyNativeWidth = 512;         // Native image width of sky image
        const int skyNativeHalfWidth = 256;     // Half native image width
        const int skyNativeHeight = 220;        // Native image height

        // World-locked cylinder: radius only needs to sit inside the sky camera frustum.
        // Keep well inside near/far so ±90° pitch never clips the dome against clip planes.
        const float skyCylinderRadius = 64f;
        // Classic 512×220 art covers roughly horizon → ~55° elevation when pitch=0 puts
        // the horizon on the view axis (matches legacy baseScrollY layout).
        const float skyBandPitchDegrees = 55f;
        // Dense enough that polar rings stay round under Fold FOV; shader de-pinches UVs.
        // Extra rings keep the upper dome silhouette smooth once the zenith cap takes over.
        const int skyCylinderSegments = 96;
        const int skyCylinderRings = 32;
        const string skyLayerName = "SkyLayer";
        const string skyShaderName = "Daggerfall/SkyCylinder";

        DaggerfallUnity dfUnity;
        public ImgFile imgFile;
        Camera mainCamera;
        Camera myCamera;
        Texture2D westTexture;
        Texture2D eastTexture;
        Color cameraClearColor;
        Color horizonFogColor = new Color(0.3f, 0.3f, 0.35f, 1f);
        Color zenithColor = new Color(0.2f, 0.3f, 0.5f, 1f);
        int lastSkyIndex = -1;
        int lastSkyFrame = -1;
        bool lastNightFlag = false;
        System.Random random = new System.Random(0);
        bool showNightSky = true;
        int skyPixelWidth;
        int skyPixelHeight;

        GameObject skyDomeRoot;
        MeshFilter skyMeshFilter;
        MeshRenderer skyMeshRenderer;
        Material skyMaterial;
        int skyLayer = -1;
        bool mainCameraMaskSynced;

        public SkyColors skyColors = new SkyColors();
        float starChance = 0.004f;
        byte[] starColorIndices = new byte[] { 16, 32, 74, 105, 112, 120 };     // Some random sky colour indices

        public struct SkyColors
        {
            public Color32[] west;
            public Color32[] east;
            public Color clearColor;
            public Color horizonColor;
            public Color zenithColor;
            public Vector2Int imageSize;
        }

        #endregion

        public Camera SkyCamera
        {
            get { return myCamera; }
        }

        public Color CameraClearColor
        {
            get { return cameraClearColor; }
        }

        /// <summary>
        /// Horizon-band color sampled from the live sky textures (bottom rows).
        /// WorldAtmosphereController matches outdoor fog to this so distant terrain
        /// fades into the sky dome without a harsh horizontal seam.
        /// </summary>
        public Color HorizonFogColor
        {
            get { return horizonFogColor; }
        }

        /// <summary>
        /// Invalidate cached sky index/frame so the next Update reloads textures and
        /// re-syncs zenith/horizon material params. Used by Visual Showcase weather toggles.
        /// </summary>
        public void ForceRefresh()
        {
            lastSkyIndex = -1;
            lastSkyFrame = -1;
        }

        void Start()
        {
            dfUnity = DaggerfallUnity.Instance;

            // Try to find local player GPS if not set
            if (LocalPlayerGPS == null)
            {
                GameObject player = GameObject.FindGameObjectWithTag("Player");
                if (player)
                {
                    LocalPlayerGPS = player.GetComponent<PlayerGPS>();
                }
            }

            // Find main camera gameobject
            GameObject go = GameObject.FindGameObjectWithTag("MainCamera");
            if (go)
            {
                mainCamera = go.GetComponent<Camera>();
            }

            // Check main camera component
            if (!mainCamera)
            {
                DaggerfallUnity.LogMessage("DaggerfallSky could not find MainCamera object. Disabling sky.", true);
                gameObject.SetActive(false);
                return;
            }

            // Get my camera
            myCamera = GetComponent<Camera>();
            if (!myCamera)
            {
                DaggerfallUnity.LogMessage("DaggerfallSky could not find local camera. Disabling sky.", true);
                gameObject.SetActive(false);
                return;
            }

            // My camera must not be on the same GameObject as MainCamera
            if (myCamera == mainCamera)
            {
                DaggerfallUnity.LogMessage("DaggerfallSky must not be attached to same GameObject as MainCamera. Disabling sky.", true);
                gameObject.SetActive(false);
                return;
            }

            // Setup cameras + 3D sky shell
            SetupCameras();
            EnsureSkyDome();
        }

        void OnEnable()
        {
            SetupCameras();
            EnsureSkyDome();
        }

        void OnDisable()
        {
            // Restore main camera mask bit if we cleared it (avoid leaking across domain reload).
            if (mainCamera && skyLayer >= 0 && mainCameraMaskSynced)
            {
                mainCamera.cullingMask |= (1 << skyLayer);
                mainCameraMaskSynced = false;
            }
        }

        void OnDestroy()
        {
            if (skyDomeRoot != null)
                Destroy(skyDomeRoot);
            if (skyMaterial != null)
                Destroy(skyMaterial);
            if (westTexture != null)
                Destroy(westTexture);
            if (eastTexture != null)
                Destroy(eastTexture);
        }

        void Update()
        {
            // Do nothing if not ready
            if (!ReadyCheck())
                return;

            // Automate time of day updates
            if (dfUnity.Option_AutomateSky && LocalPlayerGPS)
                ApplyTimeAndSpace();

            // Update sky textures if index or frame changed
            if ((lastSkyIndex != SkyIndex || lastSkyFrame != SkyFrame || lastNightFlag != IsNight))
            {
                // Get target frame index based on am/pm
                int targetFrame = SkyFrame;
                bool flip = false;
                if (!IsNight && SkyFrame >= 32)
                {
                    targetFrame = 63 - SkyFrame;
                    flip = true;
                }

                LoadCurrentSky(targetFrame);
                PromoteToTexture(skyColors, flip);
                lastSkyIndex = SkyIndex;
                lastSkyFrame = SkyFrame;
                lastNightFlag = IsNight;
            }

            SyncSkyDomeTransform();
            SyncSkyMaterialParams();
        }

        void OnPreCull()
        {
            // Sync viewport BEFORE the sky camera clears. Doing this only in OnPostRender left
            // the previous frame's (or default) rect for clear — on odd Android widths that
            // can leave an uncleared right-edge column the main Depth-clear camera preserves.
            SyncSkyCameraViewport();
            SyncSkyCameraFrustum();
            SyncSkyDomeTransform();
        }

        void OnPostRender()
        {
            // 3D sky mesh is drawn by myCamera culling SkyLayer — no screen-space blit.
            // Keep this hook so viewport stays correct if something else triggers a late change.
            SyncSkyCameraViewport();
        }

        #region Private Methods

        private void SyncSkyCameraViewport()
        {
            if (!mainCamera || !myCamera)
                return;

            // Sky must clear/fill the full backbuffer; never inherit a scissored main rect.
            myCamera.rect = new Rect(0f, 0f, 1f, 1f);

            // Prefer the sky camera's real pixel size so layout matches the clear target.
            // Fall back to AScreen when the camera has not allocated a pixel rect yet.
            int pw = myCamera.pixelWidth > 0 ? myCamera.pixelWidth : AScreen.width;
            int ph = myCamera.pixelHeight > 0 ? myCamera.pixelHeight : AScreen.height;
            skyPixelWidth = Mathf.Max(1, pw);
            skyPixelHeight = Mathf.Max(1, ph);
        }

        private void SyncSkyCameraFrustum()
        {
            if (!mainCamera || !myCamera)
                return;

            myCamera.fieldOfView = mainCamera.fieldOfView;
            myCamera.aspect = mainCamera.aspect;
            // Dome sits at radius 64; keep generous near/far margins at every pitch.
            myCamera.nearClipPlane = Mathf.Min(mainCamera.nearClipPlane, 0.15f);
            myCamera.farClipPlane = Mathf.Max(mainCamera.farClipPlane, skyCylinderRadius * 3f);
            myCamera.transform.rotation = mainCamera.transform.rotation;
            myCamera.transform.position = mainCamera.transform.position;
        }

        private void EnsureSkyDome()
        {
            if (skyDomeRoot != null && skyMaterial != null)
                return;

            skyLayer = LayerMask.NameToLayer(skyLayerName);
            if (skyLayer < 0)
            {
                DaggerfallUnity.LogMessage("DaggerfallSky: SkyLayer missing — 3D sky dome disabled.", true);
                return;
            }

            Shader shader = Shader.Find(skyShaderName);
            if (shader == null)
            {
                DaggerfallUnity.LogMessage("DaggerfallSky: shader '" + skyShaderName + "' not found.", true);
                return;
            }

            if (skyMaterial == null)
            {
                skyMaterial = new Material(shader);
                skyMaterial.name = "DaggerfallSkyCylinderMaterial";
                skyMaterial.hideFlags = HideFlags.DontSave;
            }

            if (skyDomeRoot == null)
            {
                skyDomeRoot = new GameObject("DaggerfallSkyDome");
                skyDomeRoot.hideFlags = HideFlags.DontSave;
                skyDomeRoot.layer = skyLayer;

                skyMeshFilter = skyDomeRoot.AddComponent<MeshFilter>();
                skyMeshFilter.sharedMesh = BuildSkyCylinderMesh(skyCylinderRadius, skyCylinderSegments, skyCylinderRings);

                skyMeshRenderer = skyDomeRoot.AddComponent<MeshRenderer>();
                skyMeshRenderer.sharedMaterial = skyMaterial;
                skyMeshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                skyMeshRenderer.receiveShadows = false;
                skyMeshRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                skyMeshRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                skyMeshRenderer.allowOcclusionWhenDynamic = false;
            }

            SetupCameras();
            SyncSkyMaterialParams();
        }

        private static Mesh BuildSkyCylinderMesh(float radius, int segments, int rings)
        {
            // Full closed sphere-ish shell so ±90° pitch never shows a hole.
            // Shader owns UVs from world direction; denser rings keep the zenith round.
            segments = Mathf.Max(16, segments);
            rings = Mathf.Max(12, rings);

            var verts = new List<Vector3>((rings + 1) * (segments + 1));
            var tris = new List<int>(rings * segments * 6);

            for (int y = 0; y <= rings; y++)
            {
                // Map rings from -90° to +90° elevation so the shell is a full dome.
                float elev = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, y / (float)rings);
                float yPos = Mathf.Sin(elev) * radius;
                float ringR = Mathf.Cos(elev) * radius;
                // Keep a tiny ring radius at poles to avoid degenerate tris.
                ringR = Mathf.Max(ringR, radius * 0.0005f);

                for (int x = 0; x <= segments; x++)
                {
                    float ang = (x / (float)segments) * Mathf.PI * 2f;
                    // ang 0 → +Z to match Unity yaw / classic sky seam.
                    float xf = Mathf.Sin(ang) * ringR;
                    float zf = Mathf.Cos(ang) * ringR;
                    verts.Add(new Vector3(xf, yPos, zf));
                }
            }

            int stride = segments + 1;
            for (int y = 0; y < rings; y++)
            {
                for (int x = 0; x < segments; x++)
                {
                    int i0 = y * stride + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;
                    // Inward-facing optional — Cull Off in shader, either winding is fine.
                    tris.Add(i0);
                    tris.Add(i2);
                    tris.Add(i1);
                    tris.Add(i1);
                    tris.Add(i2);
                    tris.Add(i3);
                }
            }

            var mesh = new Mesh();
            mesh.name = "DaggerfallSkyDomeMesh";
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            // No normals/UVs needed — fragment uses world direction from camera.
            return mesh;
        }

        private void SyncSkyDomeTransform()
        {
            if (skyDomeRoot == null || mainCamera == null)
                return;

            // Follow camera translation only — world rotation stays identity so the
            // panorama is locked to compass headings (true distant horizon parallax).
            skyDomeRoot.transform.position = mainCamera.transform.position;
            skyDomeRoot.transform.rotation = Quaternion.identity;
            skyDomeRoot.transform.localScale = Vector3.one;
        }

        private void SyncSkyMaterialParams()
        {
            if (skyMaterial == null)
                return;

            if (westTexture != null)
                skyMaterial.SetTexture("_WestTex", westTexture);
            if (eastTexture != null)
                skyMaterial.SetTexture("_EastTex", eastTexture);

            skyMaterial.SetColor("_Tint", SkyTintColor);
            skyMaterial.SetFloat("_ColorScale", SkyColorScale);
            skyMaterial.SetColor("_ZenithColor", zenithColor);
            skyMaterial.SetColor("_HorizonColor", horizonFogColor);
            skyMaterial.SetFloat("_BandPitchDeg", skyBandPitchDegrees);

            float uInset = 0.5f / Mathf.Max(1, skyNativeWidth);
            if (westTexture != null)
                uInset = 0.5f / Mathf.Max(1, westTexture.width);
            skyMaterial.SetFloat("_UvInset", uInset);
        }

        private void PromoteToTexture(SkyColors colors, bool flip = false)
        {
            // Destroy old textures
            Destroy(westTexture);
            Destroy(eastTexture);

            // Create new textures
            westTexture = new Texture2D(colors.imageSize.x, colors.imageSize.y, TextureFormat.ARGB32, false);
            eastTexture = new Texture2D(colors.imageSize.x, colors.imageSize.y, TextureFormat.ARGB32, false);

            Color32[] westPixels;
            Color32[] eastPixels;

            // Set pixels, flipping hemisphere if required
            if (!flip)
            {
                westPixels = colors.west;
                eastPixels = colors.east;
            }
            else
            {
                westPixels = colors.east;
                eastPixels = colors.west;
            }

            westTexture.SetPixels32(westPixels);
            eastTexture.SetPixels32(eastPixels);

            // Set wrap mode — Clamp avoids UV-1 edge bleed wrapping to the opposite texel.
            eastTexture.wrapMode = TextureWrapMode.Clamp;
            westTexture.wrapMode = TextureWrapMode.Clamp;

            // Set filter mode
            westTexture.filterMode = dfUnity.MaterialReader.SkyFilterMode;
            eastTexture.filterMode = dfUnity.MaterialReader.SkyFilterMode;

            // Sample horizon / zenith from both hemispheres so the shader zenith cap
            // matches the full 360° upper sky (sun-side east vs cooler west, night, weather).
            SampleSkyBandColors(westPixels, eastPixels, colors.imageSize.x, colors.imageSize.y,
                out horizonFogColor, out zenithColor);
            colors.horizonColor = horizonFogColor;
            colors.zenithColor = zenithColor;

            // Compress sky textures
            if (dfUnity.MaterialReader.CompressSkyTextures)
            {
                westTexture.Compress(true);
                eastTexture.Compress(true);
            }

            // Apply changes (makeNonReadable — sample colors BEFORE this)
            westTexture.Apply(false, true);
            eastTexture.Apply(false, true);

            SetSkyFogColor(colors);
            SyncSkyMaterialParams();
        }

        /// <summary>
        /// Unity Color32 arrays are bottom-left origin. Bottom rows ≈ classic sky horizon;
        /// top rows ≈ zenith / clear sky. Averaging a few rows avoids single-texel noise.
        /// Dual-hemisphere average keeps the zenith cap seamless across east/west art —
        /// day, night, dawn/dusk, and every weather sky texture uses this same path.
        /// Wider zenith average preserves night star-dust luminance in the solid pole cap
        /// so looking straight up never shows a pinched starburst or an empty black hole.
        /// </summary>
        static void SampleSkyBandColors(Color32[] west, Color32[] east, int width, int height, out Color horizon, out Color zenith)
        {
            Color hWest, zWest, hEast, zEast;
            SampleSkyBandColorsSingle(west, width, height, out hWest, out zWest);
            SampleSkyBandColorsSingle(east, width, height, out hEast, out zEast);
            horizon = Color.Lerp(hWest, hEast, 0.5f);
            zenith = Color.Lerp(zWest, zEast, 0.5f);
        }

        static void SampleSkyBandColorsSingle(Color32[] pixels, int width, int height, out Color horizon, out Color zenith)
        {
            horizon = AverageRows(pixels, width, height, 0, Mathf.Min(3, height));
            // Wider top average softens mottled overcast cloud bands that otherwise
            // bake a dark grey swirl into the solid zenith cap. Still stays near the
            // true pole so mid-band weather art does not flood the look-up color.
            int zenithRows = Mathf.Clamp(height / 16, 8, 14);
            zenith = AverageRows(pixels, width, height, Mathf.Max(0, height - zenithRows), height);
            // Mild lift toward mean luminance kills residual dark vortex feel without
            // washing the pole into a flat white disk.
            float mean = (zenith.r + zenith.g + zenith.b) * (1f / 3f);
            zenith = Color.Lerp(zenith, new Color(mean, mean, mean, 1f), 0.22f);
            zenith.a = 1f;
        }

        static Color AverageRows(Color32[] pixels, int width, int height, int y0, int y1)
        {
            if (pixels == null || width <= 0 || height <= 0)
                return Color.gray;

            y0 = Mathf.Clamp(y0, 0, height);
            y1 = Mathf.Clamp(y1, 0, height);
            if (y1 <= y0)
                y1 = Mathf.Min(height, y0 + 1);

            double r = 0, g = 0, b = 0;
            int count = 0;
            // Stride sample horizontally — full 512 average is fine and cheap at load time.
            for (int y = y0; y < y1; y++)
            {
                int row = y * width;
                for (int x = 0; x < width; x++)
                {
                    Color32 c = pixels[row + x];
                    r += c.r;
                    g += c.g;
                    b += c.b;
                    count++;
                }
            }

            if (count == 0)
                return Color.gray;

            const float inv = 1f / 255f;
            return new Color((float)(r / count) * inv, (float)(g / count) * inv, (float)(b / count) * inv, 1f);
        }

        public void SetSkyFogColor(SkyColors colors)
        {
            // Prefer averaged horizon/zenith bands from PromoteToTexture / FillSkyBandColors.
            // Legacy clearColor was west[0] (Unity bottom-left = horizon texel).
            if (colors.horizonColor.a > 0f)
                horizonFogColor = colors.horizonColor;
            if (colors.zenithColor.a > 0f)
                zenithColor = colors.zenithColor;

            cameraClearColor = horizonFogColor.a > 0f ? horizonFogColor : colors.clearColor;

            if (myCamera)
                myCamera.backgroundColor = ((cameraClearColor * SkyTintColor) * 2f) * SkyColorScale;

            // Always drive outdoor fog from the live sky horizon color. Flat Color.gray under
            // dense exponential weather created a bright horizon band / card against night skies.
            // WorldAtmosphereController LateUpdate owns density/mode; we only keep color matched.
            RenderSettings.fogColor = cameraClearColor;
        }

        private void ApplyTimeAndSpace()
        {
            // Do nothing if timescale too fast or we'll be thrashing texture loads
            if (dfUnity.WorldTime.TimeScale > MaxTimeScale)
                return;

            // Set sky index by climate, season, and weather
            switch (WeatherStyle)
            {
                case DaggerfallWorkshop.WeatherStyle.Rain1:
                    SkyIndex = LocalPlayerGPS.ClimateSettings.SkyBase + (int)WeatherStyle.Rain1;
                    break;
                case DaggerfallWorkshop.WeatherStyle.Rain2:
                    SkyIndex = LocalPlayerGPS.ClimateSettings.SkyBase + (int)WeatherStyle.Rain2;
                    break;
                case DaggerfallWorkshop.WeatherStyle.Snow1:
                    SkyIndex = LocalPlayerGPS.ClimateSettings.SkyBase + (int)WeatherStyle.Snow1;
                    break;
                case DaggerfallWorkshop.WeatherStyle.Snow2:
                    SkyIndex = LocalPlayerGPS.ClimateSettings.SkyBase + (int)WeatherStyle.Snow2;
                    break;
                default:
                    // Season value enum ordered same as sky indices
                    SkyIndex = LocalPlayerGPS.ClimateSettings.SkyBase + (int)dfUnity.WorldTime.Now.SeasonValue;
                    break;
            }

            // Set night flag
            IsNight = dfUnity.WorldTime.Now.IsNight;

            // Disable clear night sky for bad weather
            if (WeatherStyle != DaggerfallWorkshop.WeatherStyle.Normal)
                showNightSky = false;
            else
                showNightSky = true;

            // Adjust sky frame by time of day curve
            // Classic Daggerfall does not evenly spread frames across the day
            // Morning ramp-up bewteen 6am-8am and afternoon ramp-down between 4pm-6pm happens relatively quickly
            // Sky animation then slows down between 10am-2pm during brightest hours of day
            if (!IsNight)
            {
                // Get value 0-1 for dawn through dusk
                float dawn = DaggerfallDateTime.DawnHour * DaggerfallDateTime.MinutesPerHour;
                float dayRange = DaggerfallDateTime.DuskHour * DaggerfallDateTime.MinutesPerHour - dawn;
                float time = (dfUnity.WorldTime.Now.MinuteOfDay - dawn) / dayRange;

                // Set sky frame based on curve
                SkyFrame = (int)(SkyCurve.Evaluate(time) * 64);
            }
            else
            {
                SkyFrame = 0;
            }
        }

        private void LoadCurrentSky(int targetFrame)
        {
            if (!IsNight || !showNightSky)
                LoadDaySky(targetFrame);
            else
                LoadNightSky(targetFrame);
        }

        private void LoadDaySky(int frame)
        {
            if (DaggerfallUnity.Settings.AssetInjection)
            {
                TryLoadDayTextures(SkyIndex, frame,
                    out Texture2D westTex, out Texture2D eastTex);

                if (westTex && eastTex)
                {
                    skyColors = new SkyColors();
                    skyColors.east = eastTex.GetPixels32();
                    skyColors.west = westTex.GetPixels32();
                    skyColors.imageSize = new Vector2Int(westTex.width, westTex.height);
                    FillSkyBandColors(ref skyColors);
                    return;
                }
            }

            skyColors = LoadVanillaDaySky(SkyIndex, frame);
        }

        private void LoadNightSky(int frame)
        {
            if (DaggerfallUnity.Settings.AssetInjection)
            {
                TryLoadNightSkyTextures(SkyIndex, frame,
                    out Texture2D westTex, out Texture2D eastTex);

                if (westTex && eastTex)
                {
                    skyColors = new SkyColors();
                    skyColors.east = eastTex.GetPixels32();
                    skyColors.west = westTex.GetPixels32();
                    skyColors.imageSize = new Vector2Int(westTex.width, westTex.height);
                    FillSkyBandColors(ref skyColors);
                    return;
                }
            }

            skyColors = LoadVanillaNightSky(SkyIndex);
        }

        static void FillSkyBandColors(ref SkyColors colors)
        {
            SampleSkyBandColors(colors.west, colors.east, colors.imageSize.x, colors.imageSize.y,
                out Color horizon, out Color zenith);
            colors.horizonColor = horizon;
            colors.zenithColor = zenith;
            // Preserve historic clearColor = west[0] semantics (horizon texel) for callers.
            colors.clearColor = colors.west != null && colors.west.Length > 0
                ? (Color)colors.west[0]
                : horizon;
        }

        /// <summary>
        /// Tries loading day sky files from mods and loose files
        /// </summary>
        private bool TryLoadDayTextures(int skyIndex, int frame, out Texture2D westTexture, out Texture2D eastTexture)
        {
            string baseName = string.Format("SKY{0:00}.DAT", skyIndex);

            //In format SKY00_0-0.DAT
            string eastName = Path.GetFileNameWithoutExtension(baseName) + "_0-" + frame + Path.GetExtension(baseName);
            string westName = Path.GetFileNameWithoutExtension(baseName) + "_1-" + frame + Path.GetExtension(baseName);

            TextureReplacement.TryImportTexture(eastName, false, out eastTexture);
            TextureReplacement.TryImportTexture(westName, false, out westTexture);

            if (eastTexture != null && westTexture != null)
                return true;

            return false;
        }

        /// <summary>
        /// Tries loading night sky files from mods and loose files
        /// </summary>
        private bool TryLoadNightSkyTextures(int skyIndex, int frame, out Texture2D westTexture, out Texture2D eastTexture)
        {
            // Get night sky matching sky index
            int vanillaNightSky;
            if (skyIndex >= 0 && skyIndex <= 7)
                vanillaNightSky = 3;
            else if (skyIndex >= 8 && skyIndex <= 15)
                vanillaNightSky = 1;
            else if (skyIndex >= 16 && skyIndex <= 23)
                vanillaNightSky = 2;
            else
                vanillaNightSky = 0;

            //TYPE 1: NIGHTIME VANILLA
            string baseName = string.Format("NITE{0:00}I0.IMG", vanillaNightSky);
            TextureReplacement.TryImportTexture(baseName, false, out westTexture);

            //Vanilla worked!
            if (westTexture != null)
            {
                //Note east is copied from west
                eastTexture = westTexture;
                return true;
            }

            //TYPE 2: FULL NIGHTIME
            baseName = string.Format("NITEFULL{0:00}I0.IMG", skyIndex);
            TextureReplacement.TryImportTexture(baseName, false, out westTexture);

            //Full worked!
            if (westTexture != null)
            {
                //Note east is copied from west
                eastTexture = westTexture;
                return true;
            }

            //TYPE 3: NIGHTIME VANILLA
            baseName = string.Format("NITE{0:00}I0.IMG", vanillaNightSky);
            string eastName = Path.GetFileNameWithoutExtension(baseName) + "-0" + Path.GetExtension(baseName);
            string westName = Path.GetFileNameWithoutExtension(baseName) + "-1" + Path.GetExtension(baseName);

            TextureReplacement.TryImportTexture(eastName, false, out eastTexture);
            TextureReplacement.TryImportTexture(westName, false, out westTexture);

            //Vanilla with east+west worked!
            if (westTexture != null && eastTexture != null)
                return true;

            //TYPE 2: FULL NIGHTIME
            baseName = string.Format("NITEFULL{0:00}I0.IMG", skyIndex);
            eastName = Path.GetFileNameWithoutExtension(baseName) + "-0" + Path.GetExtension(baseName);
            westName = Path.GetFileNameWithoutExtension(baseName) + "-1" + Path.GetExtension(baseName);

            TextureReplacement.TryImportTexture(eastName, false, out eastTexture);
            TextureReplacement.TryImportTexture(westName, false, out westTexture);

            //Full with east+west worked!
            if (westTexture != null && eastTexture != null)
                return true;

            westTexture = null;
            eastTexture = null;
            return false;
        }

        /// <summary>
        /// Loads day sky from arena files
        /// </summary>
        private SkyColors LoadVanillaDaySky(int skyIndex, int frame)
        {
            SkyFile skyFile = new SkyFile(Path.Combine(dfUnity.Arena2Path, SkyFile.IndexToFileName(skyIndex)), FileUsage.UseMemory, true);
            skyFile.Palette = skyFile.GetDFPalette(frame);

            SkyColors colors = new SkyColors();
            colors.east = skyFile.GetColor32(0, frame);
            colors.west = skyFile.GetColor32(1, frame);
            colors.imageSize = new Vector2Int(512, 220);
            FillSkyBandColors(ref colors);

            return colors;
        }

        /// <summary>
        /// Loads night sky from arena files and adds stars if enabled in settings
        /// </summary>
        private SkyColors LoadVanillaNightSky(int skyIndex)
        {
            const int width = 512;
            const int height = 219;

            // Get night sky matching sky index
            int nightSky;
            if (skyIndex >= 0 && skyIndex <= 7)
                nightSky = 3;
            else if (skyIndex >= 8 && skyIndex <= 15)
                nightSky = 1;
            else if (skyIndex >= 16 && skyIndex <= 23)
                nightSky = 2;
            else
                nightSky = 0;

            string filename = string.Format("NITE{0:00}I0.IMG", nightSky);
            imgFile = new ImgFile(Path.Combine(dfUnity.Arena2Path, filename), FileUsage.UseMemory, true);
            imgFile.Palette.Load(Path.Combine(dfUnity.Arena2Path, imgFile.PaletteName));

            // Get sky bitmap
            DFBitmap dfBitmap = imgFile.GetDFBitmap(0, 0);

            // Draw stars
            if (ShowStars)
            {
                for (int i = 0; i < dfBitmap.Data.Length; i++)
                {
                    // Stars should only be drawn over clear sky indices
                    int index = dfBitmap.Data[i];
                    if (index > 16 && index < 32)
                    {
                        if (random.NextDouble() < starChance)
                            dfBitmap.Data[i] = starColorIndices[random.Next(0, starColorIndices.Length)];
                    }
                }
            }

            // Get sky colour array
            Color32[] colors = imgFile.GetColor32(dfBitmap);

            // Fix left and right edge seams on night skies so UV edge samples never show a
            // bright/static column when a hemisphere edge lands on the screen's right side.
            for (int y = 0; y < height; y++)
            {
                int row = y * width;
                colors[row + width - 1] = colors[row + width - 2];
                colors[row] = colors[row + 1];
            }

            SkyColors skyColors = new SkyColors();

            skyColors.west = colors;
            skyColors.east = colors;
            skyColors.imageSize = new Vector2Int(512, 219);
            FillSkyBandColors(ref skyColors);
            return skyColors;
        }

        private void SetupCameras()
        {
            // Must have both cameras
            if (!mainCamera || !myCamera)
                return;

            if (skyLayer < 0)
                skyLayer = LayerMask.NameToLayer(skyLayerName);

            myCamera.enabled = true;
            myCamera.renderingPath = mainCamera.renderingPath;
            myCamera.clearFlags = CameraClearFlags.SolidColor;
            myCamera.rect = new Rect(0f, 0f, 1f, 1f);

            // Sky camera draws only the dome; main camera must not redraw it.
            if (skyLayer >= 0)
            {
                myCamera.cullingMask = (1 << skyLayer);
                if ((mainCamera.cullingMask & (1 << skyLayer)) != 0)
                {
                    mainCamera.cullingMask &= ~(1 << skyLayer);
                    mainCameraMaskSynced = true;
                }
            }
            else
            {
                myCamera.cullingMask = 0;
            }

            if (AutoCameraSetup)
            {
                myCamera.depth = mainCamera.depth + myCameraDepth;
            }
        }

        private bool ReadyCheck()
        {
            // Must have both world and sky cameras to draw
            if (!mainCamera || !myCamera)
                return false;

            // Do nothing if DaggerfallUnity not ready
            if (!dfUnity.IsReady || !dfUnity.IsPathValidated)
            {
                //DaggerfallUnity.LogMessage("DaggerfallSky: DaggerfallUnity component is not ready. Have you set your Arena2 path?");
                return false;
            }

            return true;
        }

        #endregion
    }
}
