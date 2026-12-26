// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Lightweight runtime monitor for foldable devices (e.g. Galaxy Z Fold 8).
    /// Watches resolution/aspect changes and retunes HUD scale, safe margins, and FOV.
    /// </summary>
    public class FoldableLayoutAdapter : MonoBehaviour
    {
        public static FoldableLayoutAdapter Instance { get; private set; }

        /// <summary>1.0 on reference folded aspect; scales up slightly on taller/unfolded 4:3.</summary>
        public static float HudScale { get; private set; } = 1f;

        /// <summary>Extra native-space inset from screen edges (x = horizontal, y = vertical).</summary>
        public static Vector2 SafeInsets { get; private set; } = Vector2.zero;

        /// <summary>Current width/height aspect.</summary>
        public static float Aspect { get; private set; } = 1.6f;

        /// <summary>True when aspect is closer to unfolded ~4:3 than folded ~16:10.</summary>
        public static bool IsUnfolded { get; private set; }

        const float FoldedAspect = 16f / 10f;     // ~1.60 (cover)
        const float UnfoldedAspect = 4f / 3f;     // ~1.33 (inner)
        const float RefVerticalFov = 65f;

        int lastW = -1;
        int lastH = -1;
        float appliedFov = -1f;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        void Update()
        {
            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableFoldableLayoutAdapter)
                return;

#if !UNITY_ANDROID
            // Still useful in editor for aspect testing, but only force when resolution moves.
#endif
            int w = AScreen.width;
            int h = AScreen.height;
            if (w <= 0 || h <= 0)
                return;

            if (w == lastW && h == lastH)
            {
                ApplyFovIfNeeded();
                return;
            }

            lastW = w;
            lastH = h;
            Recalculate(w, h);
            ApplyFovIfNeeded();
            ApplyHudLayout();
        }

        void Recalculate(int w, int h)
        {
            Aspect = w / (float)h;
            // Closer to 4:3 than 16:10 ⇒ unfolded
            float distFolded = Mathf.Abs(Aspect - FoldedAspect);
            float distUnfolded = Mathf.Abs(Aspect - UnfoldedAspect);
            IsUnfolded = distUnfolded <= distFolded;

            // Unfolded (taller relative) → slightly smaller HUD elements so they don't crowd
            // Folded (wider) → slightly larger for readability on cover display
            float t = Mathf.InverseLerp(UnfoldedAspect, FoldedAspect, Aspect);
            HudScale = Mathf.Lerp(0.92f, 1.06f, t);

            // Safe-area style margins in native 320×200 space
            float safeX = IsUnfolded ? 2f : 6f;
            float safeY = IsUnfolded ? 4f : 2f;

            // Prefer Unity safe area when available (notches / hinge)
            try
            {
                Rect sa = Screen.safeArea;
                if (sa.width > 0 && sa.height > 0)
                {
                    float leftFrac = sa.xMin / Mathf.Max(1, Screen.width);
                    float rightFrac = 1f - (sa.xMax / Mathf.Max(1, Screen.width));
                    float topFrac = 1f - (sa.yMax / Mathf.Max(1, Screen.height));
                    float botFrac = sa.yMin / Mathf.Max(1, Screen.height);
                    safeX = Mathf.Max(safeX, Mathf.Max(leftFrac, rightFrac) * 320f);
                    safeY = Mathf.Max(safeY, Mathf.Max(topFrac, botFrac) * 200f);
                }
            }
            catch { /* ignore */ }

            SafeInsets = new Vector2(safeX, safeY);
        }

        void ApplyFovIfNeeded()
        {
            if (GameManager.Instance == null || GameManager.Instance.MainCamera == null)
                return;

            // Keep horizontal FOV roughly stable across aspect changes relative to folded reference
            float baseFov = DaggerfallUnity.Settings.FieldOfView;
            if (baseFov < 40) baseFov = RefVerticalFov;

            float hFovRad = 2f * Mathf.Atan(Mathf.Tan(baseFov * Mathf.Deg2Rad * 0.5f) * FoldedAspect);
            float vFov = 2f * Mathf.Atan(Mathf.Tan(hFovRad * 0.5f) / Mathf.Max(0.1f, Aspect)) * Mathf.Rad2Deg;
            vFov = Mathf.Clamp(vFov, 45f, 110f);

            if (Mathf.Abs(vFov - appliedFov) < 0.05f)
                return;

            appliedFov = vFov;
            GameManager.Instance.MainCamera.fieldOfView = vFov;
        }

        void ApplyHudLayout()
        {
            var hud = DaggerfallUI.Instance != null ? DaggerfallUI.Instance.DaggerfallHUD : null;
            if (hud == null)
                return;

            float sx = HudScale;
            Vector2 inset = SafeInsets;

            Layout(hud.CompassBar, new Vector2(0, inset.y + 2f), new Vector2(220f * sx, HUDCompassBar.BarHeight * sx), HorizontalAlignment.Center);
            float targetY = (DaggerfallUnity.Settings.EnableCompassBar ? inset.y + 18f : inset.y + 8f);
            // Keep the target bar at its internal 280x46 layout (never shrink below) so it stays centered.
            float targetScale = Mathf.Max(1f, sx);
            Layout(hud.TargetHealthBar, new Vector2(0, targetY), new Vector2(280f * targetScale, 46f * targetScale), HorizontalAlignment.Center);
            float bossY = targetY + 46f * targetScale + 2f;
            Layout(hud.BossHealthBanner, new Vector2(0, bossY), new Vector2(200f * sx, 28f * sx), HorizontalAlignment.Center);

            Layout(hud.QuickLoot, new Vector2(175f - inset.x * 0.25f, 70f), new Vector2(130f * sx, 90f * sx), HorizontalAlignment.None);
            Layout(hud.QuestTracker, new Vector2(inset.x + 4f, inset.y + 28f), new Vector2(120f * sx, 42f * sx), HorizontalAlignment.None);

            if (hud.RadialWheel != null)
            {
                // Radial wheel is typically centered; nudge scale via Size if exposed
                hud.RadialWheel.Size = new Vector2(200f * sx, 200f * sx);
            }

            if (hud.EquippedSpellHud != null)
            {
                // Equipped spell repositions itself; give it a scale cue via Size width
                hud.EquippedSpellHud.Size = new Vector2(320f, 16f * sx);
            }

            if (hud.ContextPrompt != null)
            {
                hud.ContextPrompt.Position = new Vector2(0, 114f);
                hud.ContextPrompt.Size = new Vector2(320f, 18f * sx);
            }
        }

        static void Layout(Panel panel, Vector2 pos, Vector2 size, HorizontalAlignment align)
        {
            if (panel == null)
                return;
            panel.HorizontalAlignment = align;
            panel.Position = pos;
            panel.Size = size;
        }
    }
}
