// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Compact pinned quest objective box (top-right) with remaining-time badge for timed quests.
    /// </summary>
    public class HUDQuestTracker : Panel
    {
        readonly Panel bg = new Panel();
        readonly TextLabel titleLabel = new TextLabel();
        readonly TextLabel bodyLabel = new TextLabel();
        readonly TextLabel timerBadge = new TextLabel();

        public HUDQuestTracker()
        {
            HorizontalAlignment = HorizontalAlignment.Right;
            VerticalAlignment = VerticalAlignment.None;
            Position = new Vector2(0, 24);
            Size = new Vector2(120, 52);
            BackgroundColor = Color.clear;

            bg.Position = Vector2.zero;
            bg.Size = Size;
            bg.BackgroundColor = new Color(0.02f, 0.04f, 0.07f, 0.72f);
            Components.Add(bg);

            titleLabel.Position = new Vector2(4, 2);
            titleLabel.Size = new Vector2(112, 10);
            titleLabel.TextScale = 0.7f;
            titleLabel.TextColor = new Color(0.7f, 0.9f, 1f);
            titleLabel.ShadowColor = Color.clear;
            titleLabel.Text = "Tracked Quest";
            Components.Add(titleLabel);

            bodyLabel.Position = new Vector2(4, 13);
            bodyLabel.Size = new Vector2(112, 26);
            bodyLabel.TextScale = 0.65f;
            bodyLabel.TextColor = new Color(0.92f, 0.92f, 0.9f);
            bodyLabel.ShadowColor = Color.clear;
            bodyLabel.WrapText = true;
            bodyLabel.WrapWords = true;
            bodyLabel.MaxWidth = 112;
            Components.Add(bodyLabel);

            timerBadge.Position = new Vector2(4, 40);
            timerBadge.Size = new Vector2(112, 10);
            timerBadge.TextScale = 0.6f;
            timerBadge.TextColor = QuestTimerSafetyHelper.GoldWarm;
            timerBadge.ShadowColor = Color.clear;
            timerBadge.Text = string.Empty;
            Components.Add(timerBadge);

            // Outer panel stays Enabled so Update() always runs; hide via children.
            Enabled = true;
            SetContentVisible(false);
        }

        void SetContentVisible(bool show)
        {
            bg.Enabled = show;
            titleLabel.Enabled = show;
            bodyLabel.Enabled = show;
            timerBadge.Enabled = show;
        }

        public override void Update()
        {
            base.Update();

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
                if (top != null && !(top is UserInterfaceWindows.DaggerfallHUD))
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

            SetContentVisible(true);
            titleLabel.Text = Truncate(title, 22);
            bodyLabel.Text = Truncate(body, 90);

            RefreshTimerBadge();
        }

        void RefreshTimerBadge()
        {
            ulong uid = QuestPinStore.Instance.PinnedQuestUid;
            QuestTimerSafetyHelper.TimedQuestInfo info;
            if (uid != 0 && QuestTimerSafetyHelper.TryGetTimedQuest(uid, out info))
            {
                timerBadge.Text = QuestTimerSafetyHelper.FormatCompactRemaining(info.RemainingSeconds);
                timerBadge.TextColor = QuestTimerSafetyHelper.ColorForRemaining(info.RemainingSeconds);
                Size = new Vector2(120, 52);
                bg.Size = Size;
            }
            else
            {
                timerBadge.Text = string.Empty;
                Size = new Vector2(120, 42);
                bg.Size = Size;
            }
        }

        static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            s = s.Replace('\n', ' ').Replace('\r', ' ');
            return s.Length <= max ? s : s.Substring(0, max - 1) + "…";
        }
    }
}
