// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Compact pinned quest objective box (top-right) with remaining-time badge for timed quests.
    /// Matches compass width (69 native px) and right-alignment under the compass.
    /// Hold LB (>= 0.35s) toggles visibility without untracking the quest.
    /// </summary>
    public class HUDQuestTracker : Panel
    {
        const float TrackerWidth = 69f;
        const float MaxTrackerHeight = 136f;
        const float TitleMaxChars = 80f;
        const float BodyMaxChars = 160f;
        const float TitleScale = 0.78f;
        const float BodyScale = 0.72f;
        const float TimerScale = 0.64f;

        readonly Panel bg = new Panel();
        readonly Panel topAccent = new Panel();
        readonly TextLabel titleLabel = new TextLabel();
        readonly TextLabel bodyLabel = new TextLabel();
        readonly TextLabel timerBadge = new TextLabel();

        /// <summary>Player hide via hold-LB. Tracked quest stays pinned; content stays hidden until shown again.</summary>
        bool userHidden;
        string lastTitle = string.Empty;
        string lastBody = string.Empty;

        public bool IsUserHidden { get { return userHidden; } }

        public HUDQuestTracker()
        {
            HorizontalAlignment = HorizontalAlignment.Right;
            VerticalAlignment = VerticalAlignment.None;
            // 3px below compass (compass occupies native y 0..17)
            Position = new Vector2(0, 20);
            Size = new Vector2(TrackerWidth, 40);
            BackgroundColor = Color.clear;

            bg.Position = Vector2.zero;
            bg.Size = Size;
            bg.BackgroundColor = new Color(0.02f, 0.03f, 0.05f, 0.36f);
            Components.Add(bg);

            topAccent.Position = Vector2.zero;
            topAccent.Size = new Vector2(TrackerWidth, 1f);
            topAccent.BackgroundColor = new Color(0.85f, 0.68f, 0.25f, 0.35f);
            Components.Add(topAccent);

            // ShadowPosition must be zero in addition to clear ShadowColor — MultiCall fallback
            // otherwise draws a gold (1,1) offset ghost of the same glyphs.
            titleLabel.Position = new Vector2(3, 3);
            titleLabel.Size = new Vector2(63, 10);
            titleLabel.TextScale = TitleScale;
            titleLabel.TextColor = new Color(0.95f, 0.88f, 0.68f, 0.95f);
            titleLabel.ShadowColor = Color.clear;
            titleLabel.ShadowPosition = Vector2.zero;
            titleLabel.WrapText = true;
            titleLabel.WrapWords = true;
            titleLabel.MaxWidth = 63;
            titleLabel.Text = "Tracked Quest";
            Components.Add(titleLabel);

            bodyLabel.Position = new Vector2(3, 14);
            bodyLabel.Size = new Vector2(63, 20);
            bodyLabel.TextScale = BodyScale;
            bodyLabel.TextColor = new Color(0.88f, 0.90f, 0.92f, 0.92f);
            bodyLabel.ShadowColor = Color.clear;
            bodyLabel.ShadowPosition = Vector2.zero;
            bodyLabel.WrapText = true;
            bodyLabel.WrapWords = true;
            bodyLabel.MaxWidth = 63;
            Components.Add(bodyLabel);

            timerBadge.Position = new Vector2(3, 30);
            timerBadge.Size = new Vector2(63, 8);
            timerBadge.TextScale = TimerScale;
            timerBadge.TextColor = QuestTimerSafetyHelper.GoldWarm;
            timerBadge.ShadowColor = Color.clear;
            timerBadge.ShadowPosition = Vector2.zero;
            timerBadge.Text = string.Empty;
            Components.Add(timerBadge);

            // Outer panel stays Enabled so Update() always runs; hide via children.
            Enabled = true;
            SetContentVisible(false);
        }

        /// <summary>Toggle player-driven hide/show. Does not untrack the active quest.</summary>
        public bool ToggleUserHidden()
        {
            userHidden = !userHidden;
            if (userHidden)
                SetContentVisible(false);
            return userHidden;
        }

        public void SetUserHidden(bool hidden)
        {
            userHidden = hidden;
            if (userHidden)
                SetContentVisible(false);
        }

        void SetContentVisible(bool show)
        {
            bg.Enabled = show;
            topAccent.Enabled = show;
            titleLabel.Enabled = show;
            bodyLabel.Enabled = show;
            timerBadge.Enabled = show;
        }

        public override void Update()
        {
            base.Update();

            // Own layout: always right-aligned under the compass (FoldableLayoutAdapter must not
            // force a left/oversized slot — that caused offset ghosting of wrapped text).
            HorizontalAlignment = HorizontalAlignment.Right;

            // Keep clear of the town-waypoint / quest-contract name pill when the compass is top-aligned.
            float trackerY = 20f;
            bool topCompass = DaggerfallUnity.Settings != null && DaggerfallUnity.Settings.HUDGoesOnTop;
            bool hasTownWaypoint = TownWaypointStore.Instance != null && TownWaypointStore.Instance.HasWaypoint;
            // Cheap boolean — never call TryGetContractMapBearing just for layout offset.
            bool hasContractBearing = !hasTownWaypoint
                && QuestPinStore.Instance != null
                && QuestPinStore.Instance.HasActiveOutdoorContractMarker;
            if (topCompass && (hasTownWaypoint || hasContractBearing))
                trackerY = 20f + HUDCompass.TownWaypointLabelNativeReserve;
            if (Mathf.Abs(Position.y - trackerY) > 0.1f || Position.x != 0f)
                Position = new Vector2(0, trackerY);

            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableQuestTracker)
            {
                SetContentVisible(false);
                return;
            }

            if (GameManager.IsGamePaused || QuestPinStore.Instance == null)
            {
                SetContentVisible(false);
                return;
            }

            if (DaggerfallUI.UIManager != null)
            {
                var top = DaggerfallUI.UIManager.TopWindow;
                if (top != null && !(top is DaggerfallHUD))
                {
                    SetContentVisible(false);
                    return;
                }
            }

            string title, body;
            if (!QuestPinStore.Instance.TryGetPinnedText(out title, out body))
            {
                SetContentVisible(false);
                return;
            }

            if (userHidden)
            {
                SetContentVisible(false);
                return;
            }

            SetContentVisible(true);

            string nextTitle = Truncate(StripTierPrefix(title), (int)TitleMaxChars);
            string nextBody = Truncate(body, (int)BodyMaxChars);
            // Only assign Text when content changes — TextLabel.RefreshLayout rebuilds glyph
            // layout every set, and redundant sets can leave a faint offset ghost on bright BG.
            if (!string.Equals(nextTitle, lastTitle, StringComparison.Ordinal))
            {
                titleLabel.Text = nextTitle;
                lastTitle = nextTitle;
            }
            if (!string.Equals(nextBody, lastBody, StringComparison.Ordinal))
            {
                bodyLabel.Text = nextBody;
                lastBody = nextBody;
            }

            LayoutContent();
        }

        void LayoutContent()
        {
            const float titleX = 3f;
            const float titleY = 3f;
            const float contentWidth = 63f;
            const float bottomPad = 4f;

            float titleHeight = Mathf.Max(8f, titleLabel.TextHeight);
            titleLabel.Position = new Vector2(titleX, titleY);
            titleLabel.Size = new Vector2(contentWidth, titleHeight);

            float bodyY = titleY + titleHeight + 2f;
            float bodyHeight = Mathf.Max(8f, bodyLabel.TextHeight);
            bodyLabel.Position = new Vector2(titleX, bodyY);
            bodyLabel.Size = new Vector2(contentWidth, bodyHeight);

            float nextY = bodyY + bodyHeight;

            bool hasTimer = RefreshTimerBadge(nextY + 2f);
            if (hasTimer)
                nextY = timerBadge.Position.y + Mathf.Max(8f, timerBadge.TextHeight);

            float height = Mathf.Min(MaxTrackerHeight, nextY + bottomPad);
            Size = new Vector2(TrackerWidth, height);
            bg.Size = Size;
            topAccent.Size = new Vector2(TrackerWidth, 1f);
        }

        bool RefreshTimerBadge(float y)
        {
            ulong uid = QuestPinStore.Instance.PinnedQuestUid;
            // Modern Chronicle / Contract Board pins use sentinel uid 1 — never scan vanilla clocks.
            if (uid == 0 || uid == 1 || QuestPinStore.Instance.IsModernPinActive)
            {
                if (!string.IsNullOrEmpty(timerBadge.Text))
                    timerBadge.Text = string.Empty;
                timerBadge.Enabled = false;
                return false;
            }

            QuestTimerSafetyHelper.TimedQuestInfo info;
            if (QuestTimerSafetyHelper.TryGetTimedQuest(uid, out info))
            {
                string next = QuestTimerSafetyHelper.FormatCompactRemaining(info.RemainingSeconds);
                timerBadge.Enabled = true;
                if (!string.Equals(timerBadge.Text, next, StringComparison.Ordinal))
                    timerBadge.Text = next;
                timerBadge.TextColor = QuestTimerSafetyHelper.ColorForRemaining(info.RemainingSeconds);
                timerBadge.TextScale = TimerScale;
                timerBadge.ShadowColor = Color.clear;
                timerBadge.ShadowPosition = Vector2.zero;
                timerBadge.Position = new Vector2(3f, y);
                timerBadge.Size = new Vector2(63f, Mathf.Max(8f, timerBadge.TextHeight));
                return true;
            }

            if (!string.IsNullOrEmpty(timerBadge.Text))
                timerBadge.Text = string.Empty;
            timerBadge.Enabled = false;
            return false;
        }

        /// <summary>Strip legacy [Epic]/[Side]/[Short] prefixes from saved pins.</summary>
        static string StripTierPrefix(string s)
        {
            if (string.IsNullOrEmpty(s))
                return string.Empty;

            s = s.TrimStart();
            if (s.StartsWith("[Epic]", StringComparison.OrdinalIgnoreCase))
                s = s.Substring(6).TrimStart();
            else if (s.StartsWith("[Side]", StringComparison.OrdinalIgnoreCase))
                s = s.Substring(6).TrimStart();
            else if (s.StartsWith("[Short]", StringComparison.OrdinalIgnoreCase))
                s = s.Substring(7).TrimStart();
            return s;
        }

        static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            s = s.Replace('\n', ' ').Replace('\r', ' ');
            if (s.Length <= max)
                return s;
            int cut = max - 2;
            if (cut <= 0)
                return "..";
            string head = s.Substring(0, cut);
            int lastSpace = head.LastIndexOf(' ');
            if (lastSpace > 0)
                head = head.Substring(0, lastSpace);
            return head.TrimEnd() + "..";
        }
    }
}
