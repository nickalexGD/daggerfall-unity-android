// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Compact pinned quest objective box (top-right) with remaining-time badge for timed quests.
    /// Right-aligned under the compass; wraps long titles/bodies at word boundaries (no ellipses)
    /// and sizes the dark backing panel to fully enclose every line with even padding.
    /// Hold LB (>= 0.35s) toggles visibility without untracking the quest.
    /// Multi-line bodies from QuestPinStore (\n) render as stacked wrapped labels -- TextLabel ignores \n.
    /// </summary>
    public class HUDQuestTracker : Panel
    {
        const float MinTrackerWidth = 69f;
        const float MaxTrackerWidth = 118f;
        const float MaxTrackerHeight = 168f;
        const float TitleScale = 0.78f;
        const float BodyScale = 0.72f;
        const float TimerScale = 0.64f;
        const float PadX = 4f;
        const float PadY = 4f;
        const int MaxBodyLines = 12;
        const float ObjectiveItemGap = 2f;
        const float RightScreenMargin = 2f;

        readonly Panel bg = new Panel();
        readonly Panel topAccent = new Panel();
        readonly TextLabel titleLabel = new TextLabel();
        readonly List<TextLabel> bodyLineLabels = new List<TextLabel>(MaxBodyLines);
        readonly TextLabel timerBadge = new TextLabel();

        /// <summary>Player hide via hold-LB. Tracked quest stays pinned; content stays hidden until shown again.</summary>
        bool userHidden;
        string lastTitle = string.Empty;
        string lastBody = string.Empty;
        int activeBodyLines;
        float contentWidth = MinTrackerWidth - PadX * 2f;

        public bool IsUserHidden { get { return userHidden; } }

        public HUDQuestTracker()
        {
            HorizontalAlignment = HorizontalAlignment.Right;
            VerticalAlignment = VerticalAlignment.None;
            // 3px below compass (compass occupies native y 0..17)
            Position = new Vector2(RightScreenMargin, 20);
            Size = new Vector2(MinTrackerWidth, 40);
            BackgroundColor = Color.clear;

            bg.Position = Vector2.zero;
            bg.Size = Size;
            bg.BackgroundColor = new Color(0.02f, 0.03f, 0.05f, 0.42f);
            Components.Add(bg);

            topAccent.Position = Vector2.zero;
            topAccent.Size = new Vector2(MinTrackerWidth, 1f);
            topAccent.BackgroundColor = new Color(0.85f, 0.68f, 0.25f, 0.35f);
            Components.Add(topAccent);

            // ShadowPosition must be zero in addition to clear ShadowColor -- MultiCall fallback
            // otherwise draws a gold (1,1) offset ghost of the same glyphs.
            titleLabel.Position = new Vector2(PadX, PadY);
            titleLabel.Size = new Vector2(contentWidth, 10);
            titleLabel.TextScale = TitleScale;
            titleLabel.TextColor = new Color(0.95f, 0.88f, 0.68f, 0.95f);
            titleLabel.ShadowColor = Color.clear;
            titleLabel.ShadowPosition = Vector2.zero;
            titleLabel.WrapText = true;
            titleLabel.WrapWords = true;
            titleLabel.MaxWidth = (int)contentWidth;
            titleLabel.Text = "Tracked Quest";
            Components.Add(titleLabel);

            for (int i = 0; i < MaxBodyLines; i++)
            {
                TextLabel line = new TextLabel();
                line.Position = new Vector2(PadX, 14);
                line.Size = new Vector2(contentWidth, 8);
                line.TextScale = BodyScale;
                line.TextColor = new Color(0.88f, 0.90f, 0.92f, 0.92f);
                line.ShadowColor = Color.clear;
                line.ShadowPosition = Vector2.zero;
                line.WrapText = true;
                line.WrapWords = true;
                line.MaxWidth = (int)contentWidth;
                line.Text = string.Empty;
                line.Enabled = false;
                Components.Add(line);
                bodyLineLabels.Add(line);
            }

            timerBadge.Position = new Vector2(PadX, 30);
            timerBadge.Size = new Vector2(contentWidth, 8);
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
            for (int i = 0; i < bodyLineLabels.Count; i++)
                bodyLineLabels[i].Enabled = show && i < activeBodyLines;
            timerBadge.Enabled = show && !string.IsNullOrEmpty(timerBadge.Text);
        }

        public override void Update()
        {
            base.Update();

            // Own layout: always right-aligned under the compass (FoldableLayoutAdapter must not
            // force a left/oversized slot -- that caused offset ghosting of wrapped text).
            HorizontalAlignment = HorizontalAlignment.Right;

            // Keep clear of the town-waypoint / quest-contract name pill when the compass is top-aligned.
            float trackerY = 20f;
            bool topCompass = DaggerfallUnity.Settings != null && DaggerfallUnity.Settings.HUDGoesOnTop;
            bool hasTownWaypoint = TownWaypointStore.Instance != null && TownWaypointStore.Instance.HasWaypoint;
            // Cheap boolean -- never call TryGetContractMapBearing just for layout offset.
            bool hasContractBearing = !hasTownWaypoint
                && QuestPinStore.Instance != null
                && QuestPinStore.Instance.HasActiveOutdoorContractMarker;
            if (topCompass && (hasTownWaypoint || hasContractBearing))
                trackerY = 20f + HUDCompass.TownWaypointLabelNativeReserve;
            if (Mathf.Abs(Position.y - trackerY) > 0.1f || Position.x != RightScreenMargin)
                Position = new Vector2(RightScreenMargin, trackerY);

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

            // Never ellipsis-truncate — wrap at word boundaries inside the panel.
            string nextTitle = NormalizeSingleLine(StripTierPrefix(title));
            string nextBody = body ?? string.Empty;
            // Only assign Text when content changes -- TextLabel.RefreshLayout rebuilds glyph
            // layout every set, and redundant sets can leave a faint offset ghost on bright BG.
            if (!string.Equals(nextTitle, lastTitle, StringComparison.Ordinal))
            {
                titleLabel.Text = nextTitle;
                lastTitle = nextTitle;
            }
            if (!string.Equals(nextBody, lastBody, StringComparison.Ordinal))
            {
                ApplyBodyLines(nextBody);
                lastBody = nextBody;
            }

            LayoutContent();
        }

        void ApplyBodyLines(string body)
        {
            // TextLabel ignores '\n' -- split explicit lines from QuestPinStore and stack labels.
            string[] parts = SplitBodyLines(body);
            activeBodyLines = Mathf.Min(parts.Length, MaxBodyLines);
            for (int i = 0; i < bodyLineLabels.Count; i++)
            {
                if (i < activeBodyLines)
                {
                    string line = parts[i] ?? string.Empty;
                    if (!string.Equals(bodyLineLabels[i].Text, line, StringComparison.Ordinal))
                        bodyLineLabels[i].Text = line;
                    bodyLineLabels[i].Enabled = true;
                }
                else
                {
                    if (!string.IsNullOrEmpty(bodyLineLabels[i].Text))
                        bodyLineLabels[i].Text = string.Empty;
                    bodyLineLabels[i].Enabled = false;
                }
            }
        }

        static string[] SplitBodyLines(string body)
        {
            if (string.IsNullOrEmpty(body))
                return new string[] { string.Empty };

            // Normalize newlines; keep each objective / instruction as its own visual line.
            string normalized = body.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] raw = normalized.Split('\n');
            var lines = new List<string>(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                string t = raw[i] != null ? raw[i].TrimEnd() : string.Empty;
                // Keep blank lines out; leading "- " objectives stay intact.
                if (t.Length == 0)
                    continue;
                lines.Add(t);
            }
            if (lines.Count == 0)
                lines.Add(string.Empty);
            return lines.ToArray();
        }

        void LayoutContent()
        {
            // Grow width to fit the longest wrapped need, clamped to the right screen margin.
            float needed = EstimateNeededWidth();
            float trackerW = Mathf.Clamp(needed + PadX * 2f, MinTrackerWidth, MaxTrackerWidth);
            contentWidth = trackerW - PadX * 2f;
            int maxW = Mathf.Max(8, (int)contentWidth);

            titleLabel.MaxWidth = maxW;
            titleLabel.WrapText = true;
            titleLabel.WrapWords = true;
            for (int i = 0; i < bodyLineLabels.Count; i++)
            {
                bodyLineLabels[i].MaxWidth = maxW;
                bodyLineLabels[i].WrapText = true;
                bodyLineLabels[i].WrapWords = true;
            }
            timerBadge.MaxWidth = maxW;

            float titleHeight = Mathf.Max(8f, titleLabel.TextHeight);
            titleLabel.Position = new Vector2(PadX, PadY);
            titleLabel.Size = new Vector2(contentWidth, titleHeight);

            float nextY = PadY + titleHeight + 2f;

            // Small vertical gap between "- " objective items when 2+ objectives are shown.
            int objectiveCount = 0;
            for (int i = 0; i < activeBodyLines; i++)
            {
                string t = bodyLineLabels[i].Text;
                if (!string.IsNullOrEmpty(t) && t.StartsWith("- ", StringComparison.Ordinal))
                    objectiveCount++;
            }
            bool multiObjectives = objectiveCount >= 2;

            for (int i = 0; i < activeBodyLines; i++)
            {
                TextLabel line = bodyLineLabels[i];
                bool isObjective = !string.IsNullOrEmpty(line.Text)
                    && line.Text.StartsWith("- ", StringComparison.Ordinal);
                if (multiObjectives && isObjective && i > 0)
                    nextY += ObjectiveItemGap;

                float lineHeight = Mathf.Max(6f, line.TextHeight);
                line.Position = new Vector2(PadX, nextY);
                line.Size = new Vector2(contentWidth, lineHeight);
                nextY += lineHeight + 1f;
            }

            bool hasTimer = RefreshTimerBadge(nextY + 1f);
            if (hasTimer)
                nextY = timerBadge.Position.y + Mathf.Max(8f, timerBadge.TextHeight);

            float height = Mathf.Min(MaxTrackerHeight, nextY + PadY);
            Size = new Vector2(trackerW, height);
            bg.Position = Vector2.zero;
            bg.Size = Size;
            topAccent.Position = Vector2.zero;
            topAccent.Size = new Vector2(trackerW, 1f);
        }

        float EstimateNeededWidth()
        {
            // Prefer keeping the classic compass-aligned width; only grow when a line is long.
            float best = MinTrackerWidth - PadX * 2f;
            DaggerfallFont font = DaggerfallUI.DefaultFont;
            if (font == null)
                return best;

            Vector2 titleScale = new Vector2(TitleScale, TitleScale);
            Vector2 bodyScale = new Vector2(BodyScale, BodyScale);
            float titleW = string.IsNullOrEmpty(titleLabel.Text)
                ? 0f
                : font.CalculateTextWidth(titleLabel.Text, titleScale);
            if (titleW > best)
                best = titleW;

            for (int i = 0; i < activeBodyLines; i++)
            {
                string t = bodyLineLabels[i].Text;
                if (string.IsNullOrEmpty(t))
                    continue;
                float w = font.CalculateTextWidth(t, bodyScale);
                // Soft wrap preference: grow up to ~1.6x a single short line before wrapping.
                float prefer = Mathf.Min(w, (MaxTrackerWidth - PadX * 2f));
                if (prefer > best)
                    best = prefer;
            }
            return best;
        }

        bool RefreshTimerBadge(float y)
        {
            ulong uid = QuestPinStore.Instance.PinnedQuestUid;
            // Modern Chronicle / Contract Board pins use sentinel uid 1 -- never scan vanilla clocks.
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
                timerBadge.Position = new Vector2(PadX, y);
                timerBadge.Size = new Vector2(contentWidth, Mathf.Max(8f, timerBadge.TextHeight));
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

        static string NormalizeSingleLine(string s)
        {
            if (string.IsNullOrEmpty(s))
                return string.Empty;
            return s.Replace('\n', ' ').Replace('\r', ' ').Trim();
        }
    }
}
