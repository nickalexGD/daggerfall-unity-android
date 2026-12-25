// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Parchment-and-gold entrance scroll for previously visited dungeons.
    /// Unfurls below compass + target health bars; hides for menus and active combat target bar.
    /// Uses FoldableLayoutAdapter safe margins for Z Fold 8 4:3 / 16:10.
    /// </summary>
    public class DungeonEntranceScrollBanner : MonoBehaviour
    {
        public static DungeonEntranceScrollBanner Instance { get; private set; }

        const float FadeInDuration = 0.35f;
        const float HoldDuration = 4.5f;
        const float FadeOutDuration = 0.4f;
        const float CooldownSeconds = 12f;

        static readonly Color Parchment = new Color(0.42f, 0.32f, 0.18f, 0.88f);
        static readonly Color ParchmentEdge = new Color(0.72f, 0.58f, 0.32f, 0.95f);
        static readonly Color IvoryGold = new Color(0.98f, 0.92f, 0.72f, 1f);
        static readonly Color Shadow = new Color(0f, 0f, 0f, 0.45f);

        enum Phase { Hidden, FadeIn, Hold, FadeOut }

        Phase phase = Phase.Hidden;
        float phaseT;
        float alpha;
        float slide;
        float cooldownUntil;
        string titleText = string.Empty;
        string subtitleText = string.Empty;
        Color subtitleColor = IvoryGold;
        string lastKey = string.Empty;

        GUIStyle titleStyle;
        GUIStyle subtitleStyle;
        Texture2D pixel;

        void Awake()
        {
            Instance = this;
            pixel = Texture2D.whiteTexture;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        /// <summary>
        /// Show status scroll for an already-tracked dungeon (Visited / Retreated / Cleared).
        /// Throttled: once per arrival key with cooldown. Never spam.
        /// </summary>
        public void TryShow(DungeonTrackEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.LocationName))
                return;

            string key = entry.Key;
            if (Time.unscaledTime < cooldownUntil && key == lastKey)
                return;
            if (phase != Phase.Hidden && key == lastKey)
                return;

            lastKey = key;
            cooldownUntil = Time.unscaledTime + CooldownSeconds;
            titleText = DungeonTrackerStore.TruncateEllipsis(entry.LocationName, 36);
            subtitleText = DungeonTrackerStore.TruncateEllipsis(
                DungeonTrackerStore.GetReadinessSubtitle(entry), 48);
            subtitleColor = DungeonTrackerStore.GetStatusColor(entry);

            phase = Phase.FadeIn;
            phaseT = 0f;
            alpha = 0f;
            slide = -18f;
        }

        public void HideImmediate()
        {
            phase = Phase.Hidden;
            alpha = 0f;
            slide = 0f;
        }

        void Update()
        {
            if (phase == Phase.Hidden)
                return;

            if (ShouldForceHide())
            {
                HideImmediate();
                return;
            }

            // Live-refresh readiness subtitle (Bestiary study may flip mid-hold)
            RefreshSubtitleFromStore();

            float dt = Time.unscaledDeltaTime;
            phaseT += dt;

            switch (phase)
            {
                case Phase.FadeIn:
                {
                    float u = Mathf.Clamp01(phaseT / FadeInDuration);
                    float e = EaseOutCubic(u);
                    alpha = e;
                    slide = Mathf.Lerp(-18f, 0f, e);
                    if (u >= 1f)
                    {
                        phase = Phase.Hold;
                        phaseT = 0f;
                        alpha = 1f;
                        slide = 0f;
                    }
                    break;
                }
                case Phase.Hold:
                    alpha = 1f;
                    slide = 0f;
                    if (phaseT >= HoldDuration)
                    {
                        phase = Phase.FadeOut;
                        phaseT = 0f;
                    }
                    break;
                case Phase.FadeOut:
                {
                    float u = Mathf.Clamp01(phaseT / FadeOutDuration);
                    alpha = 1f - u;
                    slide = Mathf.Lerp(0f, -8f, u);
                    if (u >= 1f)
                        HideImmediate();
                    break;
                }
            }
        }

        void OnGUI()
        {
            if (phase == Phase.Hidden || alpha <= 0.01f)
                return;
            if (ShouldForceHide())
                return;

            EnsureStyles();

            float dpiScale = Mathf.Clamp(Screen.dpi > 1f ? Screen.dpi / 160f : 1f, 0.85f, 2.2f);
            float hudScale = FoldableLayoutAdapter.HudScale;
            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            float safeY = FoldableLayoutAdapter.SafeInsets.y;

            // Below compass (~top 5–8%) and target HP bar (~under compass to ~20% native).
            // Status pills sit top-left; quest tracker sits left/right — we stay center upper-middle.
            float topFrac = unfolded ? 0.22f : 0.245f;
            float topY = Screen.height * topFrac
                         + safeY * (Screen.height / 200f) * 0.2f
                         + slide * dpiScale * hudScale;

            float bannerH = Mathf.Max(52f, Screen.height * (unfolded ? 0.055f : 0.062f) * hudScale);
            float bannerW = Mathf.Clamp(Screen.width * (unfolded ? 0.42f : 0.52f), 280f, Screen.width * 0.72f);
            float left = (Screen.width - bannerW) * 0.5f;

            // Generous padding — airy 2-line layout
            float padX = 18f * dpiScale * hudScale;
            float padY = 10f * dpiScale * hudScale;

            titleStyle.fontSize = Mathf.RoundToInt(Screen.height * (unfolded ? 0.018f : 0.02f) * Mathf.Min(dpiScale, 1.5f) * hudScale);
            subtitleStyle.fontSize = Mathf.RoundToInt(Screen.height * (unfolded ? 0.013f : 0.015f) * Mathf.Min(dpiScale, 1.5f) * hudScale);

            Rect banner = new Rect(left, topY, bannerW, bannerH);

            Color prev = GUI.color;
            float a = alpha;

            // Soft drop shadow
            GUI.color = new Color(Shadow.r, Shadow.g, Shadow.b, Shadow.a * a);
            GUI.DrawTexture(new Rect(banner.x + 2f, banner.y + 3f, banner.width, banner.height), pixel);

            // Parchment body
            GUI.color = new Color(Parchment.r, Parchment.g, Parchment.b, Parchment.a * a);
            GUI.DrawTexture(banner, pixel);

            // Gold edge hairlines
            GUI.color = new Color(ParchmentEdge.r, ParchmentEdge.g, ParchmentEdge.b, ParchmentEdge.a * a);
            GUI.DrawTexture(new Rect(banner.x, banner.y, banner.width, 2f), pixel);
            GUI.DrawTexture(new Rect(banner.x, banner.yMax - 2f, banner.width, 2f), pixel);
            GUI.DrawTexture(new Rect(banner.x, banner.y, 2f, banner.height), pixel);
            GUI.DrawTexture(new Rect(banner.xMax - 2f, banner.y, 2f, banner.height), pixel);

            // Inner highlight
            GUI.color = new Color(1f, 0.95f, 0.8f, 0.12f * a);
            GUI.DrawTexture(new Rect(banner.x + 2f, banner.y + 2f, banner.width - 4f, 1f), pixel);

            GUI.color = new Color(1f, 1f, 1f, a);

            float lineH = (bannerH - padY * 2f) * 0.5f;
            Rect titleRect = new Rect(banner.x + padX, banner.y + padY, banner.width - padX * 2f, lineH);
            Rect subRect = new Rect(banner.x + padX, banner.y + padY + lineH, banner.width - padX * 2f, lineH);

            Color titleCol = IvoryGold;
            titleCol.a = a;
            titleStyle.normal.textColor = titleCol;
            GUI.Label(titleRect, titleText, titleStyle);

            Color subCol = subtitleColor;
            subCol.a = a;
            subtitleStyle.normal.textColor = subCol;
            GUI.Label(subRect, subtitleText, subtitleStyle);

            GUI.color = prev;
        }

        void RefreshSubtitleFromStore()
        {
            if (string.IsNullOrEmpty(lastKey))
                return;
            // Parse key "regionIndex:locationName"
            int colon = lastKey.IndexOf(':');
            if (colon < 0)
                return;
            int regionIndex;
            if (!int.TryParse(lastKey.Substring(0, colon), out regionIndex))
                return;
            string loc = lastKey.Substring(colon + 1);
            DungeonTrackEntry entry = DungeonTrackerStore.Get(regionIndex, loc);
            if (entry == null)
                return;
            subtitleText = DungeonTrackerStore.TruncateEllipsis(
                DungeonTrackerStore.GetReadinessSubtitle(entry), 48);
            subtitleColor = DungeonTrackerStore.GetStatusColor(entry);
        }

        bool ShouldForceHide()
        {
            if (GameManager.Instance == null || !GameManager.Instance.IsPlayingGame())
                return true;
            if (GameManager.IsGamePaused)
                return true;

            // Any menu / popup above HUD
            if (DaggerfallUI.UIManager != null)
            {
                var top = DaggerfallUI.UIManager.TopWindow;
                if (top != null && !(top is DaggerfallHUD))
                    return true;
            }

            // Combat target health bar active — never overlap
            try
            {
                var hud = DaggerfallUI.Instance != null ? DaggerfallUI.Instance.DaggerfallHUD : null;
                if (hud != null && hud.TargetHealthBar != null && hud.TargetHealthBar.Enabled)
                    return true;
                if (hud != null && hud.BossHealthBanner != null && hud.BossHealthBanner.Enabled)
                    return true;
            }
            catch
            {
                // HUD may not be ready
            }

            return false;
        }

        void EnsureStyles()
        {
            if (titleStyle == null)
            {
                titleStyle = new GUIStyle(GUI.skin.label);
                titleStyle.alignment = TextAnchor.MiddleCenter;
                titleStyle.fontStyle = FontStyle.Bold;
                titleStyle.wordWrap = false;
                titleStyle.clipping = TextClipping.Clip;
            }
            if (subtitleStyle == null)
            {
                subtitleStyle = new GUIStyle(GUI.skin.label);
                subtitleStyle.alignment = TextAnchor.MiddleCenter;
                subtitleStyle.fontStyle = FontStyle.Normal;
                subtitleStyle.wordWrap = false;
                subtitleStyle.clipping = TextClipping.Clip;
            }
        }

        static float EaseOutCubic(float t)
        {
            float u = 1f - t;
            return 1f - u * u * u;
        }
    }
}
