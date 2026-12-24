// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Enhances the cursor-free 3D Dungeon Map: current elevation band highlight,
    /// stronger dimming of floors above/below, and cooler tint for unvisited geometry.
    /// Drives shader globals consumed by DaggerfallAutomap.shader (all variants).
    /// </summary>
    public class DungeonAutomapEnhancer : MonoBehaviour
    {
        public static DungeonAutomapEnhancer Instance { get; private set; }

        /// <summary>Half-height of the bright "current floor" band in meters.</summary>
        public const float FloorBandHalfHeight = 2.6f;
        /// <summary>Extra brightness inside the current floor band.</summary>
        public const float FloorBandBoost = 1.35f;
        /// <summary>How quickly brightness falls off outside the band (meters).</summary>
        public const float FloorFalloffMeters = 12f;
        /// <summary>Maximum dimming outside the band (0..1, where 1 = fully dimmed to MinBrightness).</summary>
        public const float FloorDimAmount = 0.72f;
        /// <summary>Floor brightness floor so geometry stays readable.</summary>
        public const float MinBrightness = 0.28f;

        // Cool blue-gray for unvisited (grayscale keyword path)
        static readonly Color UnvisitedTint = new Color(0.55f, 0.62f, 0.78f, 1f);
        // Warm parchment for visited this run
        static readonly Color VisitedTint = new Color(1.05f, 1.0f, 0.88f, 1f);

        bool globalsEnabled;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            ClearGlobals();
        }

        void LateUpdate()
        {
            if (!IsFeatureEnabled())
            {
                if (globalsEnabled)
                    ClearGlobals();
                return;
            }

            Automap automap = Automap.instance;
            bool mapOpen = automap != null && IsAutomapWindowOpen();
            bool inDungeon = GameManager.Instance != null
                && (GameManager.Instance.IsPlayerInsideDungeon || GameManager.Instance.IsPlayerInsideCastle);

            if (!mapOpen || !inDungeon)
            {
                if (globalsEnabled)
                    ClearGlobals();
                return;
            }

            float centerY = ResolvePlayerElevation();
            Shader.SetGlobalFloat("_DFFloorBandCenterY", centerY);
            Shader.SetGlobalFloat("_DFFloorBandHalfHeight", FloorBandHalfHeight);
            Shader.SetGlobalFloat("_DFFloorBandBoost", FloorBandBoost);
            Shader.SetGlobalFloat("_DFFloorFalloffMeters", FloorFalloffMeters);
            Shader.SetGlobalFloat("_DFFloorDimAmount", FloorDimAmount);
            Shader.SetGlobalFloat("_DFFloorMinBrightness", MinBrightness);
            Shader.SetGlobalColor("_DFAutomapUnvisitedTint", UnvisitedTint);
            Shader.SetGlobalColor("_DFAutomapVisitedTint", VisitedTint);
            Shader.SetGlobalFloat("_DFAutomapEnhance", 1f);
            globalsEnabled = true;

            // Keep Modern Feel breadcrumbs synced while the 3D dungeon map is open
            if (DungeonBreadcrumbTrail.Instance != null)
                DungeonBreadcrumbTrail.Instance.NotifyAutomapOpen();
        }

        static bool IsFeatureEnabled()
        {
            return DaggerfallUnity.Settings != null && DaggerfallUnity.Settings.EnableDungeonImmersion;
        }

        static bool IsAutomapWindowOpen()
        {
            if (DaggerfallUI.UIManager == null)
                return false;
            var top = DaggerfallUI.UIManager.TopWindow;
            return top is UserInterfaceWindows.DaggerfallAutomapWindow;
        }

        static float ResolvePlayerElevation()
        {
            if (GameManager.Instance != null && GameManager.Instance.PlayerObject != null)
            {
                float y = GameManager.Instance.PlayerObject.transform.position.y;
                if (GameManager.Instance.MainCamera != null)
                    y += GameManager.Instance.MainCamera.transform.localPosition.y * 0.5f;
                return y;
            }
            return 0f;
        }

        void ClearGlobals()
        {
            Shader.SetGlobalFloat("_DFAutomapEnhance", 0f);
            globalsEnabled = false;
        }
    }
}
