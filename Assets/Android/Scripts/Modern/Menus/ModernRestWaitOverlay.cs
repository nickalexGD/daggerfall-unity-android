// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Skyrim-style Rest/Wait modal. Delegates resting/loitering ticks to DaggerfallRestWindow.
    /// </summary>
    public class ModernRestWaitOverlay : DaggerfallRestWindow
    {
        Panel card;
        TextLabel headerTime;
        TextLabel headerDate;
        TextLabel hoursLabel;
        TextLabel wakeLabel;
        TextLabel questWarningLabel;
        TextLabel promptLabel;
        Panel hpTrack, hpFill, mpTrack, mpFill, fatTrack, fatFill;
        Button restBtn, healBtn, shopsBtn, cancelBtn;
        int hours = 8;
        bool modernBuilt;
        bool warnedIllegal;
        bool warnedQuestTimer;
        readonly GamepadMenuNavigator navigator = new GamepadMenuNavigator();

        public ModernRestWaitOverlay(IUserInterfaceManager uiManager, bool ignoreAllocatedBed = false)
            : base(uiManager, ignoreAllocatedBed)
        {
        }

        public override void OnPush()
        {
            base.OnPush();
            warnedQuestTimer = false;
            warnedIllegal = false;
        }

        protected override void Setup()
        {
            // Keep base textures/counter for mid-rest status, but hide classic selection panel.
            base.Setup();
            if (mainPanel != null)
                mainPanel.Enabled = false;

            ParentPanel.BackgroundColor = new Color(0, 0, 0, 0.72f);

            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            float width = unfolded ? 210f : 190f; // ~58% of 320 native on 4:3
            float height = unfolded ? 162f : 152f; // room for quest-timer warning banner

            card = ModernMenuStyle.MakeCard(new Vector2(width, height));
            NativePanel.Components.Add(card);

            ModernMenuStyle.Label(card, new Vector2(8, 4), "Rest / Wait", ModernMenuStyle.GoldSoft, 0.85f);
            headerTime = ModernMenuStyle.Label(card, new Vector2(8, 16), string.Empty, ModernMenuStyle.BodyText, 0.75f);
            headerDate = ModernMenuStyle.Label(card, new Vector2(8, 26), string.Empty, ModernMenuStyle.MutedText, 0.6f);

            hpTrack = MakeTrack(card, new Vector2(8, 40), width - 16);
            hpFill = MakeFill(hpTrack, ModernMenuStyle.HpBar);
            mpTrack = MakeTrack(card, new Vector2(8, 50), width - 16);
            mpFill = MakeFill(mpTrack, ModernMenuStyle.MpBar);
            fatTrack = MakeTrack(card, new Vector2(8, 60), width - 16);
            fatFill = MakeFill(fatTrack, ModernMenuStyle.FatigueBar);
            ModernMenuStyle.Label(card, new Vector2(8, 40), "HP", ModernMenuStyle.MutedText, 0.55f);
            ModernMenuStyle.Label(card, new Vector2(8, 50), "MP", ModernMenuStyle.MutedText, 0.55f);
            ModernMenuStyle.Label(card, new Vector2(8, 60), "FT", ModernMenuStyle.MutedText, 0.55f);

            hoursLabel = ModernMenuStyle.Label(card, new Vector2(8, 74), "Hours: 8", ModernMenuStyle.GoldSoft, 0.75f);
            wakeLabel = ModernMenuStyle.Label(card, new Vector2(8, 86), string.Empty, ModernMenuStyle.BodyText, 0.65f);
            questWarningLabel = ModernMenuStyle.Label(card, new Vector2(8, 96), string.Empty, QuestTimerSafetyHelper.Amber, 0.55f);
            questWarningLabel.WrapText = true;
            questWarningLabel.WrapWords = true;
            questWarningLabel.MaxWidth = (int)(width - 16);

            float btnY = height - 42;
            float btnW = (width - 20) / 2f;
            restBtn = ModernMenuStyle.MakeButton(card, new Rect(8, btnY, btnW - 2, 14), "Rest / Wait", new Color(0.15f, 0.2f, 0.12f, 0.95f));
            restBtn.OnMouseClick += (s, p) => StartTimedRest();
            healBtn = ModernMenuStyle.MakeButton(card, new Rect(10 + btnW, btnY, btnW - 2, 14), "Until Healed", new Color(0.12f, 0.15f, 0.22f, 0.95f));
            healBtn.OnMouseClick += (s, p) => StartUntilHealed();

            shopsBtn = ModernMenuStyle.MakeButton(card, new Rect(8, btnY + 16, btnW - 2, 14), "Until 9 AM", new Color(0.18f, 0.14f, 0.1f, 0.95f));
            shopsBtn.OnMouseClick += (s, p) => WaitUntilShopsOpen();
            cancelBtn = ModernMenuStyle.MakeButton(card, new Rect(10 + btnW, btnY + 16, btnW - 2, 14), "Cancel", new Color(0.22f, 0.1f, 0.1f, 0.95f));
            cancelBtn.OnMouseClick += (s, p) => CancelModern();

            promptLabel = ModernMenuStyle.Label(card, new Vector2(6, height - 12), string.Empty, ModernMenuStyle.MutedText, 0.55f);
            modernBuilt = true;
            RefreshHeader();
            RefreshPrompt();
        }

        static Panel MakeTrack(Panel parent, Vector2 pos, float width)
        {
            var track = new Panel
            {
                Position = pos,
                Size = new Vector2(width, 6),
                BackgroundColor = ModernMenuStyle.BarTrack
            };
            parent.Components.Add(track);
            return track;
        }

        static Panel MakeFill(Panel track, Color color)
        {
            var fill = new Panel
            {
                Position = Vector2.zero,
                Size = new Vector2(track.Size.x, track.Size.y),
                BackgroundColor = color
            };
            track.Components.Add(fill);
            return fill;
        }

        public override void Update()
        {
            // Ensure Setup() runs via base on first tick
            if (!IsSetup)
            {
                base.Update();
                return;
            }

            // While resting/loitering, use base tick logic and hide the selection card.
            if (!ModernIsSelecting)
            {
                if (card != null)
                    card.Enabled = false;
                if (mainPanel != null)
                    mainPanel.Enabled = false;
                if (counterPanel != null)
                    counterPanel.Enabled = true;
                base.Update();
                return;
            }

            if (card != null)
                card.Enabled = true;
            if (counterPanel != null)
                counterPanel.Enabled = false;
            if (mainPanel != null)
                mainPanel.Enabled = false;

            ParentPanel.Update();
            RefreshHeader();
            RefreshPrompt();

            if (AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity)
            {
                if (InputManager.Instance != null && InputManager.Instance.GetBackButtonUp())
                    CancelModern();
                return;
            }

            int dx, dy;
            if (navigator.TryGetNavigationStep(out dx, out dy))
            {
                if (dx != 0)
                {
                    hours = Mathf.Clamp(hours + dx, 1, 24);
                    RefreshHeader();
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                }
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
            {
                ModernMenuStyle.ConsumeA();
                StartTimedRest();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxX))
            {
                ModernMenuStyle.ConsumeX();
                StartUntilHealed();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY))
            {
                ModernMenuStyle.ConsumeY();
                WaitUntilShopsOpen();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                     || (InputManager.Instance != null && InputManager.Instance.GetBackButtonDown()))
            {
                ModernMenuStyle.ConsumeBAndBack();
                CancelModern();
            }
        }

        void RefreshHeader()
        {
            if (!modernBuilt)
                return;

            DaggerfallDateTime now = DaggerfallUnity.Instance.WorldTime.Now;
            headerTime.Text = now.MinTimeString();
            headerDate.Text = now.DateString();

            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            ModernMenuStyle.DrawBar(hpTrack, hpFill, pe.MaxHealth > 0 ? (float)pe.CurrentHealth / pe.MaxHealth : 0f);
            ModernMenuStyle.DrawBar(mpTrack, mpFill, pe.MaxMagicka > 0 ? (float)pe.CurrentMagicka / pe.MaxMagicka : 0f);
            ModernMenuStyle.DrawBar(fatTrack, fatFill, pe.MaxFatigue > 0 ? (float)pe.CurrentFatigue / pe.MaxFatigue : 0f);

            hoursLabel.Text = string.Format("Hours: {0}   ◂ ▸", hours);

            DaggerfallDateTime wake = new DaggerfallDateTime();
            wake.FromClassicDaggerfallTime(now.ToClassicDaggerfallTime());
            wake.RaiseTime(hours * 3600);
            wakeLabel.Text = string.Format("Wake: {0}", wake.MinTimeString());

            RefreshQuestWarning(hours * DaggerfallDateTime.SecondsPerHour, hours);
        }

        void RefreshQuestWarning(int plannedSeconds, int restHours)
        {
            if (questWarningLabel == null)
                return;

            QuestTimerSafetyHelper.TimedQuestInfo info;
            if (QuestTimerSafetyHelper.TryGetExpiringQuest(plannedSeconds, out info))
            {
                questWarningLabel.Text = QuestTimerSafetyHelper.BuildRestWarning(restHours, info);
                questWarningLabel.TextColor = QuestTimerSafetyHelper.ColorForRemaining(info.RemainingSeconds);
            }
            else
            {
                questWarningLabel.Text = string.Empty;
            }
        }

        void RefreshPrompt()
        {
            if (promptLabel == null)
                return;
            promptLabel.Text = ModernMenuStyle.GamepadPrompt(
                "A Rest  ·  X Until Healed  ·  Y Until 9AM  ·  B Cancel",
                "Rest  ·  Healed  ·  9AM  ·  Cancel");
        }

        bool MaybeWarnIllegal(System.Action proceed)
        {
            if (!warnedIllegal
                && DaggerfallUnity.Settings.IllegalRestWarning
                && GameManager.Instance.PlayerGPS.IsPlayerInTown(true, true))
            {
                warnedIllegal = true;
                DaggerfallMessageBox mb = DaggerfallUI.MessageBox(TextManager.Instance.GetLocalizedText("illegalRestWarning"));
                mb.AddButton(DaggerfallMessageBox.MessageBoxButtons.Yes);
                mb.AddButton(DaggerfallMessageBox.MessageBoxButtons.No);
                mb.OnButtonClick += (sender, button) =>
                {
                    sender.CloseWindow();
                    if (button == DaggerfallMessageBox.MessageBoxButtons.Yes)
                        proceed();
                    else
                        warnedIllegal = false;
                };
                return true;
            }
            return false;
        }

        void StartTimedRest()
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            if (MaybeWarnQuestTimer(hours, () => StartTimedRestAfterQuestWarn()))
                return;
            StartTimedRestAfterQuestWarn();
        }

        void StartTimedRestAfterQuestWarn()
        {
            if (MaybeWarnIllegal(() => ModernBeginTimedRest(hours, true)))
                return;
            ModernBeginTimedRest(hours, false);
        }

        void StartUntilHealed()
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            // Until Healed has unknown duration — warn if any timed quest is under 24h.
            QuestTimerSafetyHelper.TimedQuestInfo info;
            if (!warnedQuestTimer
                && QuestTimerSafetyHelper.TryGetExpiringQuest(DaggerfallDateTime.SecondsPerDay, out info))
            {
                warnedQuestTimer = true;
                ShowQuestTimerConfirm(
                    string.Format(
                        "Warning: Resting until healed may expire [{0}] ({1}). Continue?",
                        QuestTimerSafetyHelper.Truncate(info.DisplayName, 28),
                        QuestTimerSafetyHelper.FormatFriendlyRemaining(info.RemainingSeconds)),
                    () => StartUntilHealedAfterQuestWarn());
                return;
            }
            StartUntilHealedAfterQuestWarn();
        }

        void StartUntilHealedAfterQuestWarn()
        {
            if (MaybeWarnIllegal(() => ModernBeginRestUntilHealed(true)))
                return;
            ModernBeginRestUntilHealed(false);
        }

        void WaitUntilShopsOpen()
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            DaggerfallDateTime now = DaggerfallUnity.Instance.WorldTime.Now;
            // Shops open at 09:00 — compute hours until next 9 AM
            int hour = now.Hour;
            int mins = now.Minute;
            int minutesUntil;
            if (hour < 9)
                minutesUntil = (9 - hour) * 60 - mins;
            else
                minutesUntil = ((24 - hour) + 9) * 60 - mins;
            int waitHours = Mathf.Clamp(Mathf.CeilToInt(minutesUntil / 60f), 1, DaggerfallUnity.Settings.LoiterLimitInHours);
            if (MaybeWarnQuestTimer(waitHours, () => ModernBeginLoiter(waitHours)))
                return;
            // Prefer loiter outdoors / rest indoors — loiter matches "wait"
            ModernBeginLoiter(waitHours);
        }

        bool MaybeWarnQuestTimer(int restHours, System.Action proceed)
        {
            if (warnedQuestTimer)
                return false;

            int plannedSeconds = restHours * DaggerfallDateTime.SecondsPerHour;
            QuestTimerSafetyHelper.TimedQuestInfo info;
            if (!QuestTimerSafetyHelper.TryGetExpiringQuest(plannedSeconds, out info))
                return false;

            warnedQuestTimer = true;
            ShowQuestTimerConfirm(
                QuestTimerSafetyHelper.BuildRestWarning(restHours, info) + " Continue?",
                proceed);
            return true;
        }

        void ShowQuestTimerConfirm(string message, System.Action proceed)
        {
            DaggerfallMessageBox mb = new DaggerfallMessageBox(uiManager, this);
            mb.SetText(message);
            mb.AddButton(DaggerfallMessageBox.MessageBoxButtons.Yes);
            mb.AddButton(DaggerfallMessageBox.MessageBoxButtons.No);
            mb.ClickAnywhereToClose = false;
            mb.OnButtonClick += (sender, button) =>
            {
                sender.CloseWindow();
                if (button == DaggerfallMessageBox.MessageBoxButtons.Yes)
                    proceed();
                else
                    warnedQuestTimer = false;
            };
            mb.Show();
        }

        void CancelModern()
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            CloseWindow();
        }
    }
}
