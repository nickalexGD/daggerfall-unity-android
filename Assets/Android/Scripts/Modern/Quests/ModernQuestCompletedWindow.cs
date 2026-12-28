// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Atmospheric Quest Completed summary overlay for custom story arcs.
    /// Arm's-length fonts (header 0.88, body/rewards 0.78, bottom bar 0.74) with clipped scroll.
    /// </summary>
    public class ModernQuestCompletedWindow : DaggerfallPopupWindow
    {
        const float HeaderScale = 0.88f;
        const float BodyScale = 0.78f;
        const float BarScale = 0.74f;

        readonly ModernQuestCompletionSummary summary;

        Panel card;
        Panel contentViewport;
        Panel bottomBar;
        TextLabel headerLabel;
        TextLabel titleLabel;
        TextLabel closeBtnLabel;
        Button closeBtn;
        Button continueBtn;
        TextLabel bottomPrompt;
        readonly List<TextLabel> scrollLabels = new List<TextLabel>();
        float scrollY;
        float contentHeight;
        float viewportH;
        float nextStick;
        float panelWidth;
        float panelHeight;

        static readonly Color Gold = new Color(0.98f, 0.9f, 0.55f);
        static readonly Color GoldOutline = new Color(1f, 0.82f, 0.28f, 0.95f);

        public ModernQuestCompletedWindow(IUserInterfaceManager uiManager, ModernQuestCompletionSummary summary)
            : base(uiManager)
        {
            this.summary = summary ?? new ModernQuestCompletionSummary();
            AllowCancel = true;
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
            panelHeight = unfolded ? 178f : 168f;

            card = new Panel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Middle,
                Size = new Vector2(panelWidth, panelHeight),
                BackgroundColor = new Color(0.04f, 0.05f, 0.09f, 0.96f)
            };
            card.Outline.Enabled = true;
            card.Outline.Color = new Color(0.9f, 0.75f, 0.3f, 0.85f);
            NativePanel.Components.Add(card);

            headerLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, 4), "QUEST COMPLETED", card);
            headerLabel.TextColor = Gold;
            headerLabel.ShadowColor = Color.clear;
            headerLabel.TextScale = HeaderScale;

            closeBtn = ModernMenuStyle.MakeButton(
                card,
                new Rect(panelWidth - 50, 3, 46, 12),
                "X Close",
                new Color(0.22f, 0.1f, 0.1f, 0.95f));
            closeBtn.Label.TextScale = 0.72f;
            closeBtnLabel = closeBtn.Label;
            closeBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                CloseWindow();
            };

            titleLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, 16), string.Empty, card);
            titleLabel.TextColor = new Color(0.95f, 0.93f, 0.85f);
            titleLabel.ShadowColor = Color.clear;
            titleLabel.TextScale = BodyScale;
            titleLabel.WrapText = true;
            titleLabel.WrapWords = true;
            titleLabel.MaxWidth = (int)(panelWidth - 16);
            titleLabel.Text = string.IsNullOrEmpty(summary.QuestTitle) ? "Quest" : summary.QuestTitle;
            titleLabel.RefreshLayout();
            float titleH = Mathf.Max(10f, titleLabel.TextHeight);
            titleLabel.Size = new Vector2(panelWidth - 16f, titleH);

            float dividerY = 16f + titleH + 3f;
            var divider = new Panel
            {
                Position = new Vector2(8, dividerY),
                Size = new Vector2(panelWidth - 16, 1),
                BackgroundColor = new Color(0.85f, 0.7f, 0.3f, 0.55f)
            };
            card.Components.Add(divider);

            float barH = 16f;
            float viewportTop = dividerY + 4f;
            viewportH = Mathf.Max(24f, panelHeight - viewportTop - barH - 2f);
            contentViewport = new Panel
            {
                Position = new Vector2(8, viewportTop),
                Size = new Vector2(panelWidth - 16, viewportH),
                BackgroundColor = Color.clear
            };
            card.Components.Add(contentViewport);

            bottomBar = new Panel
            {
                Position = new Vector2(0, panelHeight - barH),
                Size = new Vector2(panelWidth, barH),
                BackgroundColor = ModernMenuStyle.PromptBg
            };
            card.Components.Add(bottomBar);

            continueBtn = DaggerfallUI.AddButton(new Vector2(0, 0), new Vector2(panelWidth, barH), bottomBar);
            continueBtn.BackgroundColor = Color.clear;
            continueBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                CloseWindow();
            };

            bottomPrompt = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(6, 3), string.Empty, bottomBar);
            bottomPrompt.TextColor = ModernMenuStyle.MutedText;
            bottomPrompt.ShadowColor = Color.clear;
            bottomPrompt.TextScale = BarScale;
            bottomPrompt.HorizontalAlignment = HorizontalAlignment.Center;

            BuildScrollContent();
            RefreshChrome();
        }

        void BuildScrollContent()
        {
            for (int i = 0; i < scrollLabels.Count; i++)
                contentViewport.Components.Remove(scrollLabels[i]);
            scrollLabels.Clear();
            scrollY = 0f;

            int wrapW = Mathf.Max(40, (int)(panelWidth - 20));
            float contentW = panelWidth - 16f;
            float y = 0f;
            const float gap = 4f;

            string ending = string.IsNullOrEmpty(summary.EndingText) ? "Quest completed." : summary.EndingText;
            y = AddWrappedLabel(ending, ModernMenuStyle.BodyText, BodyScale, wrapW, contentW, y, gap);

            if (summary.HasOutcomeLines())
            {
                y = AddWrappedLabel("OUTCOME & REWARDS", Gold, BodyScale, wrapW, contentW, y, gap);
                var lines = new List<string>(8);
                if (summary.GoldGranted > 0)
                    lines.Add("- Gold: +" + summary.GoldGranted + " gold");
                for (int i = 0; i < summary.ItemNames.Count; i++)
                {
                    if (!string.IsNullOrEmpty(summary.ItemNames[i]))
                        lines.Add("- Item: " + summary.ItemNames[i]);
                }
                if (!string.IsNullOrEmpty(summary.WorldTitle))
                    lines.Add("- Title Earned: " + summary.WorldTitle);
                for (int i = 0; i < summary.ReputationLines.Count; i++)
                {
                    if (!string.IsNullOrEmpty(summary.ReputationLines[i]))
                        lines.Add(summary.ReputationLines[i]);
                }
                for (int i = 0; i < lines.Count; i++)
                    y = AddWrappedLabel(lines[i], ModernMenuStyle.BodyText, BodyScale, wrapW, contentW, y, gap);
            }

            contentHeight = y;
            ApplyScrollPositions();
        }

        float AddWrappedLabel(string text, Color color, float scale, int wrapW, float contentW, float y, float gap)
        {
            TextLabel label = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(0, y), text ?? string.Empty, contentViewport);
            label.TextColor = color;
            label.ShadowColor = Color.clear;
            label.TextScale = scale;
            label.WrapText = true;
            label.WrapWords = true;
            label.MaxWidth = wrapW;
            label.RestrictedRenderAreaCoordinateType = BaseScreenComponent.RestrictedRenderArea_CoordinateType.CustomParent;
            label.RestrictedRenderAreaCustomParent = contentViewport;
            label.RefreshLayout();
            float h = Mathf.Max(10f, label.TextHeight);
            label.Size = new Vector2(contentW, h);
            scrollLabels.Add(label);
            return y + h + gap;
        }

        void ApplyScrollPositions()
        {
            float maxScroll = Mathf.Max(0f, contentHeight - viewportH);
            scrollY = Mathf.Clamp(scrollY, 0f, maxScroll);
            float cursor = -scrollY;
            const float gap = 4f;
            for (int i = 0; i < scrollLabels.Count; i++)
            {
                TextLabel label = scrollLabels[i];
                label.Position = new Vector2(0f, cursor);
                cursor += label.Size.y + gap;
            }
        }

        void RefreshChrome()
        {
            if (closeBtn != null)
                closeBtn.Enabled = !IsControllerUiActive();
            if (bottomPrompt != null)
            {
                bottomPrompt.Text = ModernMenuStyle.GamepadPrompt(
                    "A Continue",
                    "Tap Continue");
            }
        }

        public override void Update()
        {
            base.Update();
            RefreshChrome();

            float dy = 0f;
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp)) dy = -12f;
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown)) dy = 12f;
            else
            {
                Vector2 stick = AndroidXboxGamepadAdapter.RightStick;
                if (Mathf.Abs(stick.y) < 0.2f)
                    stick = AndroidXboxGamepadAdapter.LeftStick;
                if (Time.unscaledTime >= nextStick && Mathf.Abs(stick.y) >= 0.45f)
                {
                    dy = stick.y > 0f ? -14f : 14f;
                    nextStick = Time.unscaledTime + 0.12f;
                }
            }
            if (dy != 0f && contentHeight > viewportH + 1f)
            {
                scrollY += dy;
                ApplyScrollPositions();
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA)
                || AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                || AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxStart)
                || Input.GetKeyDown(KeyCode.Return)
                || Input.GetKeyDown(KeyCode.Escape))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxA);
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxB);
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxStart);
                ModernMenuStyle.ConsumeBAndBack();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                CloseWindow();
            }
        }
    }
}
