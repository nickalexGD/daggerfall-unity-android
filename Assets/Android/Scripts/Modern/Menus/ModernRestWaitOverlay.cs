// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Skyrim-style Rest/Wait modal. Delegates resting/loitering ticks to DaggerfallRestWindow.
    /// Vitals: label left, dark track + colored fill, crisp numeric readout to the right.
    /// Two-row gamepad focus: hours selector, then Rest / Until Healed / Until 9 AM / Cancel.
    /// </summary>
    public class ModernRestWaitOverlay : DaggerfallRestWindow
    {
        static readonly Color VitalLabelColor = new Color(0.92f, 0.93f, 0.95f, 1f);
        static readonly Color VitalValueColor = new Color(0.98f, 0.96f, 0.88f, 1f);
        static readonly Color GainColor = new Color(0.55f, 0.9f, 0.6f, 1f);

        Panel card;
        TextLabel headerTime;
        TextLabel headerDate;
        TextLabel hoursLabel;
        TextLabel wakeLabel;
        TextLabel questWarningLabel;
        TextLabel promptLabel;

        TextLabel hpNameLabel, hpValueLabel;
        TextLabel stamNameLabel, stamValueLabel;
        TextLabel mpNameLabel, mpValueLabel;
        Panel hpTrack, hpFill, stamTrack, stamFill, mpTrack, mpFill;

        Button restBtn, healBtn, shopsBtn, cancelBtn;
        Button hoursMinusBtn, hoursPlusBtn;
        readonly List<Button> actionButtons = new List<Button>();
        int hours = 8;
        bool modernBuilt;
        bool warnedIllegal;
        bool warnedQuestTimer;
        /// <summary>0 = hours row, 1 = action buttons.</summary>
        int focusRow = 1;
        int focusCol;
        readonly GamepadMenuNavigator navigator = new GamepadMenuNavigator();
        bool waitForNavRelease;

        public ModernRestWaitOverlay(IUserInterfaceManager uiManager, bool ignoreAllocatedBed = false)
            : base(uiManager, ignoreAllocatedBed)
        {
        }

        public override void OnPush()
        {
            base.OnPush();
            warnedQuestTimer = false;
            warnedIllegal = false;
            focusRow = 1;
            focusCol = 0;
            navigator.Reset();
            waitForNavRelease = true;
        }

        protected override void Setup()
        {
            // Keep base textures/counter for mid-rest status, but hide classic selection panel.
            base.Setup();
            if (mainPanel != null)
                mainPanel.Enabled = false;

            ParentPanel.BackgroundColor = new Color(0, 0, 0, 0.72f);

            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            float width = unfolded ? 248f : 228f;
            // Extra height so the bottom prompt does not crowd Until 9 AM / Cancel.
            float height = unfolded ? 196f : 188f;

            card = ModernMenuStyle.MakeCard(new Vector2(width, height));
            NativePanel.Components.Add(card);

            TextLabel restTitle = ModernMenuStyle.Label(card, new Vector2(8, 4), "Rest / Wait", ModernMenuStyle.GoldSoft, ModernMenuStyle.TitleScale);
            ModernV7Fonts.Apply(restTitle, ModernV7Fonts.CinzelMedium, 30f);
            headerTime = ModernMenuStyle.Label(card, new Vector2(8, 16), string.Empty, ModernMenuStyle.BodyText, 0.82f);
            ModernV7Fonts.Apply(headerTime, ModernV7Fonts.GaramondSemiBold, 22f);
            headerDate = ModernMenuStyle.Label(card, new Vector2(8, 28), string.Empty, ModernMenuStyle.MutedText, 0.74f);
            ModernV7Fonts.Apply(headerDate, ModernV7Fonts.GaramondRegular, 18f);

            // Vitals rows: Label | Colored Bar | Current/Max
            float rowW = width - 16f;
            float labelW = 52f;
            float valueW = 78f;
            float barW = rowW - labelW - valueW - 8f;
            float barX = 8f + labelW + 2f;
            float valueX = barX + barW + 4f;

            BuildVitalRow(card, 42f, labelW, barX, barW, valueX, valueW,
                "Health", ModernMenuStyle.HpBar,
                out hpNameLabel, out hpTrack, out hpFill, out hpValueLabel);
            BuildVitalRow(card, 57f, labelW, barX, barW, valueX, valueW,
                "Stamina", ModernMenuStyle.StaminaBar,
                out stamNameLabel, out stamTrack, out stamFill, out stamValueLabel);
            BuildVitalRow(card, 72f, labelW, barX, barW, valueX, valueW,
                "Magicka", ModernMenuStyle.MpBar,
                out mpNameLabel, out mpTrack, out mpFill, out mpValueLabel);

            hoursLabel = ModernMenuStyle.Label(card, new Vector2(8, 88), "Hours: 8", ModernMenuStyle.GoldSoft, 0.82f);
            hoursMinusBtn = ModernMenuStyle.MakeButton(card, new Rect(width - 54, 86, 20, 14), "-", new Color(0.12f, 0.14f, 0.18f, 0.95f));
            hoursMinusBtn.Label.TextScale = 0.8f;
            hoursMinusBtn.OnMouseClick += (s, p) => AdjustHours(-1);
            hoursPlusBtn = ModernMenuStyle.MakeButton(card, new Rect(width - 30, 86, 20, 14), "+", new Color(0.12f, 0.14f, 0.18f, 0.95f));
            hoursPlusBtn.Label.TextScale = 0.8f;
            hoursPlusBtn.OnMouseClick += (s, p) => AdjustHours(1);
            wakeLabel = ModernMenuStyle.Label(card, new Vector2(8, 102), string.Empty, ModernMenuStyle.BodyText, 0.74f);
            questWarningLabel = ModernMenuStyle.Label(card, new Vector2(8, 114), string.Empty, QuestTimerSafetyHelper.Amber, 0.72f);
            questWarningLabel.WrapText = true;
            questWarningLabel.WrapWords = true;
            questWarningLabel.MaxWidth = (int)(width - 16);

            float btnY = height - 54;
            float btnW = (width - 20) / 2f;
            float btnH = 16f;
            restBtn = ModernMenuStyle.MakeButton(card, new Rect(8, btnY, btnW - 2, btnH), "Rest / Wait", new Color(0.15f, 0.2f, 0.12f, 0.95f));
            restBtn.OnMouseClick += (s, p) => StartTimedRest();
            healBtn = ModernMenuStyle.MakeButton(card, new Rect(10 + btnW, btnY, btnW - 2, btnH), "Until Healed", new Color(0.12f, 0.15f, 0.22f, 0.95f));
            healBtn.OnMouseClick += (s, p) => StartUntilHealed();

            shopsBtn = ModernMenuStyle.MakeButton(card, new Rect(8, btnY + 18, btnW - 2, btnH), "Until 9 AM", new Color(0.18f, 0.14f, 0.1f, 0.95f));
            shopsBtn.OnMouseClick += (s, p) => WaitUntilShopsOpen();
            cancelBtn = ModernMenuStyle.MakeButton(card, new Rect(10 + btnW, btnY + 18, btnW - 2, btnH), "Cancel", new Color(0.22f, 0.1f, 0.1f, 0.95f));
            cancelBtn.OnMouseClick += (s, p) => CancelModern();

            actionButtons.Clear();
            actionButtons.Add(restBtn);
            actionButtons.Add(healBtn);
            actionButtons.Add(shopsBtn);
            actionButtons.Add(cancelBtn);

            promptLabel = ModernMenuStyle.Label(card, new Vector2(6, height - 10), string.Empty, ModernMenuStyle.MutedText, 0.68f);
            promptLabel.HorizontalAlignment = HorizontalAlignment.Center;
            promptLabel.Size = new Vector2(width - 12, 10);
            ModernV7Fonts.Apply(promptLabel, ModernV7Fonts.GaramondMedium, 17f);
            modernBuilt = true;
            focusRow = 1;
            focusCol = 0;
            ApplyFocus();
            RefreshHeader();
            RefreshPrompt();
        }

        static void BuildVitalRow(
            Panel parent,
            float y,
            float labelW,
            float barX,
            float barW,
            float valueX,
            float valueW,
            string name,
            Color fillColor,
            out TextLabel nameLabel,
            out Panel track,
            out Panel fill,
            out TextLabel valueLabel)
        {
            const float rowH = 12f;
            const float barH = 8f;
            float barY = y + (rowH - barH) * 0.5f;

            nameLabel = ModernMenuStyle.Label(parent, new Vector2(8, barY), name, VitalLabelColor, 0.74f);
            nameLabel.Size = new Vector2(labelW, rowH);

            track = new Panel
            {
                Position = new Vector2(barX, barY),
                Size = new Vector2(barW, barH),
                BackgroundColor = ModernMenuStyle.BarTrack
            };
            track.Outline.Enabled = true;
            track.Outline.Color = new Color(0.22f, 0.24f, 0.28f, 0.85f);
            parent.Components.Add(track);

            fill = new Panel
            {
                Position = Vector2.zero,
                Size = new Vector2(barW, barH),
                BackgroundColor = fillColor
            };
            track.Components.Add(fill);

            valueLabel = ModernMenuStyle.Label(parent, new Vector2(valueX, barY), string.Empty, VitalValueColor, 0.74f);
            valueLabel.Size = new Vector2(valueW, rowH);
            valueLabel.MaxWidth = (int)valueW;
            // Keep "123/456 +12" on one line — wrap was splitting mid-token on Fold.
            valueLabel.WrapText = false;
            valueLabel.WrapWords = false;
            valueLabel.HorizontalAlignment = HorizontalAlignment.None;
            valueLabel.HorizontalTextAlignment = TextLabel.HorizontalTextAlignmentSetting.Right;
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

            if (waitForNavRelease)
            {
                if (!IsNavHeld())
                    waitForNavRelease = false;
            }

            int dx, dy;
            if (!waitForNavRelease && navigator.TryGetNavigationStep(out dx, out dy))
            {
                if (dy != 0)
                {
                    // 0 = hours, 1 = Rest/Until Healed, 2 = Until 9 AM / Cancel
                    focusRow = Mathf.Clamp(focusRow + dy, 0, 2);
                    if (focusRow > 0)
                        focusCol = Mathf.Clamp(focusCol, 0, 1);
                    ApplyFocus();
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                }
                else if (dx != 0)
                {
                    if (focusRow == 0)
                    {
                        hours = Mathf.Clamp(hours + dx, 1, 24);
                        RefreshHeader();
                        ApplyFocus();
                        DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                    }
                    else
                    {
                        focusCol = Mathf.Clamp(focusCol + dx, 0, 1);
                        ApplyFocus();
                        DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                    }
                }
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
            {
                ModernMenuStyle.ConsumeA();
                ActivateFocused();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                     || (InputManager.Instance != null && InputManager.Instance.GetBackButtonDown()))
            {
                ModernMenuStyle.ConsumeBAndBack();
                CancelModern();
            }
        }

        void ActivateFocused()
        {
            if (focusRow == 0)
            {
                StartTimedRest();
                return;
            }

            int index = FocusedActionIndex();
            if (index < 0 || index >= actionButtons.Count || actionButtons[index] == null)
                return;
            actionButtons[index].TriggerMouseClick();
        }

        int FocusedActionIndex()
        {
            if (focusRow <= 0)
                return -1;
            int col = Mathf.Clamp(focusCol, 0, 1);
            return (focusRow - 1) * 2 + col;
        }

        static bool IsNavHeld()
        {
            if (AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadLeft)
                || AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadRight)
                || AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadUp)
                || AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadDown))
                return true;
            Vector2 stick = AndroidXboxGamepadAdapter.LeftStick;
            return stick.sqrMagnitude >= GamepadMenuNavigator.StickDeadzone * GamepadMenuNavigator.StickDeadzone;
        }

        void ApplyFocus()
        {
            if (!modernBuilt)
                return;

            if (hoursLabel != null)
                hoursLabel.TextColor = focusRow == 0 ? ModernMenuStyle.FocusGold : ModernMenuStyle.GoldSoft;
            HighlightHoursButton(hoursMinusBtn, focusRow == 0);
            HighlightHoursButton(hoursPlusBtn, focusRow == 0);

            int focusedAction = FocusedActionIndex();
            for (int i = 0; i < actionButtons.Count; i++)
            {
                Button b = actionButtons[i];
                if (b == null)
                    continue;
                bool on = i == focusedAction;
                b.Outline.Enabled = true;
                b.Outline.Color = on ? ModernMenuStyle.FocusGold : ModernMenuStyle.Gold;
                Color baseBg = i == 0 ? new Color(0.15f, 0.2f, 0.12f, 0.95f)
                    : i == 1 ? new Color(0.12f, 0.15f, 0.22f, 0.95f)
                    : i == 2 ? new Color(0.18f, 0.14f, 0.1f, 0.95f)
                    : new Color(0.22f, 0.1f, 0.1f, 0.95f);
                b.BackgroundColor = on ? ModernMenuStyle.FocusFill : baseBg;
                if (b.Label != null)
                    b.Label.TextColor = on ? ModernMenuStyle.FocusGold : ModernMenuStyle.GoldSoft;
            }
        }

        static void HighlightHoursButton(Button button, bool on)
        {
            if (button == null)
                return;
            button.Outline.Enabled = true;
            button.Outline.Color = on ? ModernMenuStyle.FocusGold : ModernMenuStyle.Gold;
            button.BackgroundColor = on ? ModernMenuStyle.FocusFill : new Color(0.12f, 0.14f, 0.18f, 0.95f);
        }

        void RefreshHeader()
        {
            if (!modernBuilt)
                return;

            DaggerfallDateTime now = DaggerfallUnity.Instance.WorldTime.Now;
            headerTime.Text = now.MinTimeString();
            headerDate.Text = now.DateString();

            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            RefreshVital(hpTrack, hpFill, hpValueLabel,
                pe.CurrentHealth, pe.MaxHealth,
                FormulaHelper.CalculateHealthRecoveryRate(pe) * hours);
            RefreshVital(stamTrack, stamFill, stamValueLabel,
                pe.CurrentFatigue, pe.MaxFatigue,
                FormulaHelper.CalculateFatigueRecoveryRate(pe.MaxFatigue) * hours);
            int mpGain = pe.Career != null && pe.Career.NoRegenSpellPoints
                ? 0
                : FormulaHelper.CalculateSpellPointRecoveryRate(pe) * hours;
            RefreshVital(mpTrack, mpFill, mpValueLabel,
                pe.CurrentMagicka, pe.MaxMagicka, mpGain);

            hoursLabel.Text = string.Format("Hours: {0}", hours);

            DaggerfallDateTime wake = new DaggerfallDateTime();
            wake.FromClassicDaggerfallTime(now.ToClassicDaggerfallTime());
            wake.RaiseTime(hours * 3600);
            wakeLabel.Text = string.Format("Wake: {0}", wake.MinTimeString());

            RefreshQuestWarning(hours * DaggerfallDateTime.SecondsPerHour, hours);
        }

        static void RefreshVital(Panel track, Panel fill, TextLabel valueLabel, int current, int max, int projectedGain)
        {
            float ratio = max > 0 ? Mathf.Clamp01(current / (float)max) : 0f;
            ModernMenuStyle.DrawBar(track, fill, ratio);

            int cappedGain = 0;
            if (max > 0 && projectedGain > 0)
                cappedGain = Mathf.Min(projectedGain, Mathf.Max(0, max - current));

            if (cappedGain > 0)
                valueLabel.Text = string.Format("{0}/{1} +{2}", current, max, cappedGain);
            else
                valueLabel.Text = string.Format("{0}/{1}", current, max);

            valueLabel.TextColor = cappedGain > 0 ? GainColor : VitalValueColor;
            // Single-line fit: shrink rather than wrap mid-token.
            if (valueLabel.MaxWidth > 0 && valueLabel.TextWidth > valueLabel.MaxWidth)
            {
                float fit = valueLabel.TextScale * (valueLabel.MaxWidth / Mathf.Max(1f, valueLabel.TextWidth));
                valueLabel.TextScale = Mathf.Max(0.58f, fit);
            }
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
                "Up/Down Row  |  Left/Right Hours/Buttons  |  A Confirm  |  B Cancel",
                "Hours -/+  |  Rest  |  Healed  |  9AM  |  Cancel");
        }

        void AdjustHours(int delta)
        {
            hours = Mathf.Clamp(hours + delta, 1, 24);
            RefreshHeader();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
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
            // Vanilla DFU: town streets allow Wait/Loiter, not sleeping (illegal without inn/house/ship).
            // Match that cleanly — outdoors in town, Rest/Wait loiters instead of camping.
            if (IsTownStreetRestRestricted())
            {
                if (MaybeWarnQuestTimer(hours, () => ModernBeginLoiter(hours)))
                    return;
                ModernBeginLoiter(hours);
                return;
            }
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

        static bool IsTownStreetRestRestricted()
        {
            try
            {
                if (GameManager.Instance == null || GameManager.Instance.PlayerGPS == null)
                    return false;
                if (GameManager.Instance.PlayerEnterExit != null
                    && GameManager.Instance.PlayerEnterExit.IsPlayerInside)
                    return false;
                return GameManager.Instance.PlayerGPS.IsPlayerInTown(true, true);
            }
            catch
            {
                return false;
            }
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
