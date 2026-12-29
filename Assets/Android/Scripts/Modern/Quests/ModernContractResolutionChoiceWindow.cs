// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Two-choice turn-in / in-world resolution card for creative contracts.
    /// Gamepad: D-Pad/Stick navigate, A confirm, B back.
    /// </summary>
    public class ModernContractResolutionChoiceWindow : DaggerfallPopupWindow
    {
        readonly string prompt;
        readonly string standardLabel;
        readonly string alternateLabel;
        readonly string standardStakes;
        readonly string alternateStakes;
        readonly Action<string> onChosen;

        Panel panel;
        TextLabel promptLabel;
        TextLabel hintLabel;
        Button standardBtn;
        Button alternateBtn;
        TextLabel standardStakesLabel;
        TextLabel alternateStakesLabel;
        Button closeBtn;
        int focusIndex;
        float nextStick;
        float panelWidth;
        float panelHeight;

        static readonly Color Gold = new Color(0.98f, 0.9f, 0.55f);
        static readonly Color GoldOutline = new Color(1f, 0.82f, 0.28f, 0.95f);
        static readonly Color DimOutline = new Color(0.45f, 0.5f, 0.55f, 0.7f);
        static readonly Color FocusFill = new Color(0.16f, 0.14f, 0.08f, 0.95f);
        static readonly Color IdleFill = new Color(0.1f, 0.12f, 0.18f, 0.92f);
        static readonly Color StakesColor = new Color(0.96f, 0.88f, 0.62f);

        public ModernContractResolutionChoiceWindow(
            IUserInterfaceManager uiManager,
            ModernContractState contract,
            Action<string> onChosen)
            : base(uiManager)
        {
            this.onChosen = onChosen;
            AllowCancel = true;

            string turnIn = "How do you settle this contract?";
            string std = "Standard";
            string alt = "Alternate";
            string stdStake = string.Empty;
            string altStake = string.Empty;

            if (contract != null)
            {
                DynamicQuestDirector.ContractTemplate t;
                if (DynamicQuestDirector.TryGetTemplateForContract(contract, out t))
                {
                    if (!string.IsNullOrEmpty(t.TurnInPrompt))
                        turnIn = t.TurnInPrompt;
                    if (!string.IsNullOrEmpty(t.StandardLabel))
                        std = t.StandardLabel;
                    if (!string.IsNullOrEmpty(t.AlternateLabel))
                        alt = t.AlternateLabel;
                    SplitStakes(t, contract, out stdStake, out altStake);
                }
                else
                {
                    ContractArchetypeContent.ResolutionCopy copy;
                    if (ContractArchetypeContent.TryGetResolution(contract.TemplateId, out copy))
                    {
                        if (!string.IsNullOrEmpty(copy.TurnInPrompt))
                            turnIn = copy.TurnInPrompt;
                        if (!string.IsNullOrEmpty(copy.StandardLabel))
                            std = copy.StandardLabel;
                        if (!string.IsNullOrEmpty(copy.AlternateLabel))
                            alt = copy.AlternateLabel;
                        SplitBoardStakes(copy.BoardStakesLine, out stdStake, out altStake);
                    }
                }
            }

            prompt = turnIn;
            standardLabel = std;
            alternateLabel = alt;
            standardStakes = stdStake;
            alternateStakes = altStake;
        }

        /// <summary>In-world debt / moral choice. Callback receives "standard" or "alternate".</summary>
        public ModernContractResolutionChoiceWindow(
            IUserInterfaceManager uiManager,
            string prompt,
            string optionA,
            string optionB,
            Action<string> onChosen)
            : base(uiManager)
        {
            this.prompt = prompt ?? string.Empty;
            this.standardLabel = optionA ?? "Yes";
            this.alternateLabel = optionB ?? "No";
            this.standardStakes = string.Empty;
            this.alternateStakes = string.Empty;
            this.onChosen = onChosen;
            AllowCancel = true;
        }

        static void SplitStakes(
            DynamicQuestDirector.ContractTemplate t,
            ModernContractState contract,
            out string standard,
            out string alternate)
        {
            standard = string.Empty;
            alternate = string.Empty;
            string line = DynamicQuestDirector.FormatContractStakesLine(contract);
            if (!string.IsNullOrEmpty(t.BoardStakesLine))
                SplitBoardStakes(t.BoardStakesLine, out standard, out alternate);
            else
                SplitBoardStakes(line, out standard, out alternate);
        }

        static void SplitBoardStakes(string line, out string standard, out string alternate)
        {
            standard = line ?? string.Empty;
            alternate = string.Empty;
            if (string.IsNullOrEmpty(line))
                return;
            int alt = line.IndexOf(" | Alt:", StringComparison.Ordinal);
            if (alt < 0)
                alt = line.IndexOf("| Alt:", StringComparison.Ordinal);
            if (alt >= 0)
            {
                standard = line.Substring(0, alt).Trim();
                alternate = line.Substring(alt).Trim().TrimStart('|').Trim();
                return;
            }
            int slash = line.IndexOf(" / ", StringComparison.Ordinal);
            if (slash >= 0)
            {
                standard = line.Trim();
                alternate = line.Trim();
            }
        }

        static bool IsControllerUiActive()
        {
            return GamepadMapInput.IsActive
                || (AndroidXboxGamepadAdapter.IsGamepadMode && !AndroidXboxGamepadAdapter.HasRecentTouchActivity);
        }

        protected override void Setup()
        {
            ParentPanel.BackgroundColor = ScreenDimColor;
            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            panelWidth = unfolded ? 312f : 300f;
            panelHeight = unfolded ? 188f : 178f;

            panel = new Panel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Middle,
                Size = new Vector2(panelWidth, panelHeight),
                BackgroundColor = new Color(0.04f, 0.05f, 0.09f, 0.96f)
            };
            panel.Outline.Enabled = true;
            panel.Outline.Color = new Color(0.9f, 0.75f, 0.3f, 0.85f);
            NativePanel.Components.Add(panel);

            promptLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, 6), prompt, panel);
            promptLabel.TextColor = Gold;
            promptLabel.ShadowColor = Color.clear;
            promptLabel.TextScale = 0.82f;
            promptLabel.WrapText = true;
            promptLabel.WrapWords = true;
            promptLabel.MaxWidth = (int)(panelWidth - 62);
            promptLabel.RefreshLayout();
            float promptH = Mathf.Clamp(promptLabel.TextHeight + 2f, 14f, 36f);
            promptLabel.Size = new Vector2(panelWidth - 62f, promptH);

            closeBtn = ModernMenuStyle.MakeButton(
                panel,
                new Rect(panelWidth - 50, 3, 46, 12),
                "X Close",
                new Color(0.22f, 0.1f, 0.1f, 0.95f));
            closeBtn.Label.TextScale = 0.72f;
            closeBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                CloseWindow();
            };

            float y = 8f + promptH + 6f;
            standardBtn = MakeChoiceButton(y, standardLabel, () => Confirm("standard"));
            y += standardBtn.Size.y + 2f;
            standardStakesLabel = MakeStakesLabel(y, standardStakes);
            y += string.IsNullOrEmpty(standardStakes) ? 4f : (standardStakesLabel.Size.y + 6f);

            alternateBtn = MakeChoiceButton(y, alternateLabel, () => Confirm("alternate"));
            y += alternateBtn.Size.y + 2f;
            alternateStakesLabel = MakeStakesLabel(y, alternateStakes);
            y += string.IsNullOrEmpty(alternateStakes) ? 4f : (alternateStakesLabel.Size.y + 8f);

            float needed = y + 16f;
            if (needed > panelHeight)
            {
                panelHeight = Mathf.Min(needed, 210f);
                panel.Size = new Vector2(panelWidth, panelHeight);
            }

            hintLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, panelHeight - 12),
                string.Empty, panel);
            hintLabel.TextColor = new Color(0.65f, 0.7f, 0.75f);
            hintLabel.ShadowColor = Color.clear;
            hintLabel.TextScale = 0.72f;
            hintLabel.Size = new Vector2(panelWidth - 16, 10);
            RefreshFooter();
            RefreshFocus();
        }

        Button MakeChoiceButton(float y, string label, Action onClick)
        {
            Button b = DaggerfallUI.AddButton(
                new Vector2(10, y),
                new Vector2(panelWidth - 20, 28f),
                panel);
            b.Label.Text = label ?? string.Empty;
            b.Label.TextScale = 0.72f;
            b.Label.TextColor = new Color(0.95f, 0.93f, 0.85f);
            b.Label.ShadowColor = Color.clear;
            b.Label.WrapText = true;
            b.Label.WrapWords = true;
            b.Label.MaxWidth = (int)(panelWidth - 28);
            b.Label.HorizontalAlignment = HorizontalAlignment.None;
            b.Label.VerticalAlignment = VerticalAlignment.Middle;
            b.Label.RefreshLayout();
            float rowH = Mathf.Clamp(b.Label.TextHeight + 8f, 22f, 36f);
            b.Size = new Vector2(panelWidth - 20f, rowH);
            b.BackgroundColor = IdleFill;
            b.Outline.Enabled = true;
            b.Outline.Color = DimOutline;
            b.OnMouseClick += (s, p) => onClick();
            return b;
        }

        TextLabel MakeStakesLabel(float y, string text)
        {
            TextLabel label = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(14, y),
                text ?? string.Empty, panel);
            label.TextColor = StakesColor;
            label.ShadowColor = Color.clear;
            label.TextScale = 0.68f;
            label.WrapText = true;
            label.WrapWords = true;
            label.MaxWidth = (int)(panelWidth - 28);
            label.RefreshLayout();
            float h = string.IsNullOrEmpty(text) ? 0f : Mathf.Max(10f, label.TextHeight);
            label.Size = new Vector2(panelWidth - 28f, h);
            label.Enabled = !string.IsNullOrEmpty(text);
            return label;
        }

        public override void Update()
        {
            base.Update();
            if (closeBtn != null)
                closeBtn.Enabled = !IsControllerUiActive();
            RefreshFooter();

            int dy = 0;
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp)) dy = -1;
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown)) dy = 1;
            else
            {
                Vector2 stick = AndroidXboxGamepadAdapter.LeftStick;
                if (Time.unscaledTime >= nextStick)
                {
                    if (stick.y >= 0.55f) { dy = -1; nextStick = Time.unscaledTime + 0.22f; }
                    else if (stick.y <= -0.55f) { dy = 1; nextStick = Time.unscaledTime + 0.22f; }
                }
            }

            if (dy != 0)
            {
                focusIndex = (focusIndex + dy + 2) % 2;
                RefreshFocus();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA)
                || Input.GetKeyDown(KeyCode.Return))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxA);
                Confirm(focusIndex == 0 ? "standard" : "alternate");
            }
        }

        void RefreshFooter()
        {
            if (hintLabel == null)
                return;
            hintLabel.Text = ModernMenuStyle.GamepadPrompt(
                "D-Pad/Stick Navigate   A Confirm   B Back",
                "Tap choice  -  Close");
        }

        void RefreshFocus()
        {
            ApplyFocus(standardBtn, focusIndex == 0);
            ApplyFocus(alternateBtn, focusIndex == 1);
        }

        static void ApplyFocus(Button b, bool on)
        {
            if (b == null)
                return;
            b.Outline.Color = on ? GoldOutline : DimOutline;
            b.BackgroundColor = on ? FocusFill : IdleFill;
        }

        void Confirm(string resolutionId)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            Action<string> cb = onChosen;
            CloseWindow();
            if (cb != null)
                cb(resolutionId ?? "standard");
        }
    }
}
