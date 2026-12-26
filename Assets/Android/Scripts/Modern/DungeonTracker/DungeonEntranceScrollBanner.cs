// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Compact parchment entrance scroll for previously visited dungeons.
    /// Driven by DungeonTrackerController: shown for ~6 seconds on approach / exit,
    /// then smoothly fades out (re-armed after leaving &gt;22 m or re-entering the dungeon).
    /// Also fades on menus / combat HUD overlays.
    /// Sized from Screen.height font metrics (no dpiScale-on-Screen.height stacking)
    /// so Fold 8 4:3 never clips glyph tops/bottoms.
    /// </summary>
    public class DungeonEntranceScrollBanner : MonoBehaviour
    {
        public static DungeonEntranceScrollBanner Instance { get; private set; }

        const float FadeDuration = 0.25f;

        static readonly Color CardBody = new Color(0.09f, 0.08f, 0.07f, 0.86f);
        static readonly Color GoldAccent = new Color(0.82f, 0.68f, 0.34f, 0.92f);
        static readonly Color SideBorder = new Color(0.55f, 0.45f, 0.28f, 0.55f);
        static readonly Color IvoryGold = new Color(0.98f, 0.92f, 0.72f, 1f);
        static readonly Color Shadow = new Color(0f, 0f, 0f, 0.45f);

        float targetAlpha;
        float alpha;
        float slide;
        string titleText = string.Empty;
        string subtitleText = string.Empty;
        Color subtitleColor = IvoryGold;
        string activeKey = string.Empty;
        DungeonTrackEntry activeEntry;
        int lastSubtitleStatus = int.MinValue;
        int lastSubtitleBlockingId = int.MinValue;

        GUIStyle titleStyle;
        GUIStyle subtitleStyle;
        readonly GUIContent titleContent = new GUIContent();
        readonly GUIContent subtitleContent = new GUIContent();
        Texture2D pixel;

        /// <summary>True while the banner is fading in or fully visible.</summary>
        public bool IsVisible { get { return alpha > 0.01f; } }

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
        /// Drive continuous proximity visibility. Pass a tracked entry to show/keep
        /// visible, or null to fade out. Replaces the old timed TryShow hold/cooldown.
        /// </summary>
        public void SetActiveEntry(DungeonTrackEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.LocationName))
            {
                activeEntry = null;
                activeKey = string.Empty;
                lastSubtitleStatus = int.MinValue;
                lastSubtitleBlockingId = int.MinValue;
                targetAlpha = 0f;
                return;
            }

            string key = entry.Key;
            bool changed = key != activeKey || activeEntry == null;
            activeEntry = entry;
            activeKey = key;
            ApplyEntryTexts(entry);

            if (ShouldForceHide())
            {
                targetAlpha = 0f;
                return;
            }

            targetAlpha = 1f;
            if (changed && alpha < 0.05f)
                slide = -12f;
        }

        /// <summary>Compatibility shim — continuous proximity should prefer SetActiveEntry.</summary>
        public void TryShow(DungeonTrackEntry entry)
        {
            SetActiveEntry(entry);
        }

        public void HideImmediate()
        {
            activeEntry = null;
            activeKey = string.Empty;
            lastSubtitleStatus = int.MinValue;
            lastSubtitleBlockingId = int.MinValue;
            targetAlpha = 0f;
            alpha = 0f;
            slide = 0f;
        }

        void Update()
        {
            if (ShouldForceHide())
                targetAlpha = 0f;
            else if (activeEntry != null)
            {
                targetAlpha = 1f;
                // Only re-resolve subtitle when status / studied state actually changes
                RefreshSubtitleIfChanged();
            }

            if (alpha <= 0.001f && targetAlpha <= 0f)
            {
                alpha = 0f;
                slide = 0f;
                return;
            }

            float dt = Time.unscaledDeltaTime;
            float step = dt / FadeDuration;
            if (targetAlpha > alpha)
            {
                alpha = Mathf.Min(1f, alpha + step);
                slide = Mathf.Lerp(slide, 0f, Mathf.Clamp01(step * 4f));
            }
            else if (targetAlpha < alpha)
            {
                alpha = Mathf.Max(0f, alpha - step);
                slide = Mathf.Lerp(slide, -8f, Mathf.Clamp01(step * 3f));
            }

            if (alpha <= 0.001f && targetAlpha <= 0f)
            {
                alpha = 0f;
                slide = 0f;
            }
        }

        void OnGUI()
        {
            if (alpha <= 0.01f)
                return;
            if (ShouldForceHide())
                return;
            if (string.IsNullOrEmpty(titleText))
                return;

            EnsureStyles();

            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            float safeY = FoldableLayoutAdapter.SafeInsets.y;

            // Font sizes from Screen.height only — never multiply dpiScale on top.
            titleStyle.fontSize = Mathf.Clamp(
                Mathf.RoundToInt(Screen.height * (unfolded ? 0.021f : 0.024f)), 18, 42);
            subtitleStyle.fontSize = Mathf.Clamp(
                Mathf.RoundToInt(Screen.height * (unfolded ? 0.014f : 0.016f)), 13, 28);

            titleContent.text = titleText;
            subtitleContent.text = subtitleText;
            Vector2 titleSz = titleStyle.CalcSize(titleContent);
            Vector2 subSz = subtitleStyle.CalcSize(subtitleContent);

            float padY = Mathf.Clamp(Screen.height * 0.008f, 8f, 18f);
            float padX = Mathf.Clamp(Screen.width * 0.018f, 18f, 44f);
            float lineGap = Mathf.Clamp(Screen.height * 0.003f, 2f, 8f);

            float bannerH = titleSz.y + subSz.y + lineGap + padY * 2f;
            float bannerW = Mathf.Clamp(
                Mathf.Max(titleSz.x, subSz.x) + padX * 2f,
                Screen.width * 0.22f,
                Screen.width * 0.44f);

            float topFrac = unfolded ? 0.024f : 0.020f;

            float topY = Screen.height * topFrac
                         + safeY * (Screen.height / 200f) * 0.15f
                         + slide;
            float left = (Screen.width - bannerW) * 0.5f;

            Rect banner = new Rect(left, topY, bannerW, bannerH);

            Color prev = GUI.color;
            float a = alpha;

            // Soft drop shadow
            GUI.color = new Color(Shadow.r, Shadow.g, Shadow.b, Shadow.a * a);
            GUI.DrawTexture(new Rect(banner.x + 2f, banner.y + 3f, banner.width, banner.height), pixel);

            // Dark charcoal / obsidian parchment card
            GUI.color = new Color(CardBody.r, CardBody.g, CardBody.b, CardBody.a * a);
            GUI.DrawTexture(banner, pixel);

            // Warm antique gold top & bottom accents
            GUI.color = new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, GoldAccent.a * a);
            GUI.DrawTexture(new Rect(banner.x, banner.y, banner.width, 2f), pixel);
            GUI.DrawTexture(new Rect(banner.x, banner.yMax - 2f, banner.width, 2f), pixel);

            // Subtle side borders
            GUI.color = new Color(SideBorder.r, SideBorder.g, SideBorder.b, SideBorder.a * a);
            GUI.DrawTexture(new Rect(banner.x, banner.y, 1.5f, banner.height), pixel);
            GUI.DrawTexture(new Rect(banner.xMax - 1.5f, banner.y, 1.5f, banner.height), pixel);

            // Inner highlight
            GUI.color = new Color(1f, 0.95f, 0.8f, 0.10f * a);
            GUI.DrawTexture(new Rect(banner.x + 2f, banner.y + 2f, banner.width - 4f, 1f), pixel);

            GUI.color = new Color(1f, 1f, 1f, a);

            Rect titleRect = new Rect(
                banner.x + padX,
                banner.y + padY,
                banner.width - padX * 2f,
                titleSz.y + 4f);
            Rect subRect = new Rect(
                banner.x + padX,
                banner.y + padY + titleSz.y + lineGap,
                banner.width - padX * 2f,
                subSz.y + 4f);

            Color titleCol = IvoryGold;
            titleCol.a = a;
            titleStyle.normal.textColor = titleCol;
            GUI.Label(titleRect, titleContent, titleStyle);

            Color subCol = subtitleColor;
            subCol.a = a;
            subtitleStyle.normal.textColor = subCol;
            GUI.Label(subRect, subtitleContent, subtitleStyle);

            GUI.color = prev;
        }

        void ApplyEntryTexts(DungeonTrackEntry entry)
        {
            titleText = DungeonTrackerStore.TruncateEllipsis(entry.LocationName, 36);
            subtitleText = DungeonTrackerStore.TruncateEllipsis(
                DungeonTrackerStore.GetReadinessSubtitle(entry), 48);
            subtitleColor = DungeonTrackerStore.GetStatusColor(entry);
            lastSubtitleStatus = entry.Status;
            lastSubtitleBlockingId = entry.BlockingEnemyId;
        }

        void RefreshSubtitleIfChanged()
        {
            if (activeEntry == null)
                return;

            // Cheap local check first — avoid store lookups / string work every frame
            if (activeEntry.Status == lastSubtitleStatus
                && activeEntry.BlockingEnemyId == lastSubtitleBlockingId)
                return;

            DungeonTrackEntry fresh = DungeonTrackerStore.Get(
                activeEntry.RegionIndex, activeEntry.LocationName);
            if (fresh == null && activeEntry.MapId != 0)
                fresh = DungeonTrackerStore.GetByMapId(activeEntry.MapId);
            if (fresh == null)
                fresh = activeEntry;

            if (fresh.Status == lastSubtitleStatus
                && fresh.BlockingEnemyId == lastSubtitleBlockingId)
            {
                activeEntry = fresh;
                return;
            }

            activeEntry = fresh;
            ApplyEntryTexts(fresh);
        }

        bool ShouldForceHide()
        {
            if (GameManager.Instance == null || !GameManager.Instance.IsPlayingGame())
                return true;
            if (GameManager.IsGamePaused)
                return true;

            // Yield while a quest toast banner is showing — never stack two custom banners.
            if (ModernQuestToast.IsShowing)
                return true;

            // Any menu / popup above HUD
            if (DaggerfallUI.UIManager != null)
            {
                var top = DaggerfallUI.UIManager.TopWindow;
                if (top != null && !(top is DaggerfallHUD))
                    return true;
            }

            // Combat target health bar / boss bar — never overlap
            try
            {
                var hud = DaggerfallUI.Instance != null ? DaggerfallUI.Instance.DaggerfallHUD : null;
                if (hud != null && hud.TargetHealthBar != null && hud.TargetHealthBar.IsShowing)
                    return true;
                if (hud != null && hud.BossHealthBanner != null && hud.BossHealthBanner.IsShowing)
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
                titleStyle.clipping = TextClipping.Overflow;
            }
            if (subtitleStyle == null)
            {
                subtitleStyle = new GUIStyle(GUI.skin.label);
                subtitleStyle.alignment = TextAnchor.MiddleCenter;
                subtitleStyle.fontStyle = FontStyle.Normal;
                subtitleStyle.wordWrap = false;
                subtitleStyle.clipping = TextClipping.Overflow;
            }
        }
    }
}
