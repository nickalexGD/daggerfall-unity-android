// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Explicit accept/decline gate before a custom Chronicle arc enters the quest log.
    /// </summary>
    public class ModernDiscoveryOfferWindow : DaggerfallPopupWindow
    {
        readonly string arcId;
        readonly string promptBody;

        Panel panel;
        Panel divider;
        TextLabel speakerLabel;
        TextLabel bodyLabel;
        TextLabel hintLabel;
        Button closeBtn;
        Button acceptBtn;
        Button declineBtn;
        int focusIndex;
        float nextStick;
        float panelWidth;
        float panelHeight;

        static readonly Color Gold = new Color(0.98f, 0.9f, 0.55f);
        static readonly Color GoldOutline = new Color(1f, 0.82f, 0.28f, 0.95f);
        static readonly Color DimOutline = new Color(0.45f, 0.5f, 0.55f, 0.7f);
        static readonly Color FocusFill = new Color(0.16f, 0.14f, 0.08f, 0.95f);
        static readonly Color IdleFill = new Color(0.1f, 0.12f, 0.18f, 0.92f);

        public ModernDiscoveryOfferWindow(IUserInterfaceManager uiManager, string arcId, string promptBody)
            : base(uiManager)
        {
            this.arcId = arcId;
            this.promptBody = promptBody ?? string.Empty;
            AllowCancel = true;
        }

        protected override void Setup()
        {
            ParentPanel.BackgroundColor = ScreenDimColor;
            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            panelWidth = unfolded ? 312f : 300f;
            panelHeight = unfolded ? 172f : 162f;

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

            speakerLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, 4), string.Empty, panel);
            speakerLabel.TextColor = Gold;
            speakerLabel.ShadowColor = Color.clear;
            speakerLabel.TextScale = 0.85f;
            speakerLabel.MaxWidth = (int)(panelWidth - 62);

            closeBtn = ModernMenuStyle.MakeButton(
                panel,
                new Rect(panelWidth - 50, 3, 46, 12),
                "Close",
                new Color(0.22f, 0.1f, 0.1f, 0.95f));
            closeBtn.Label.TextScale = 0.52f;
            closeBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                Decline();
            };

            divider = new Panel
            {
                Position = new Vector2(8, 16),
                Size = new Vector2(panelWidth - 16, 1),
                BackgroundColor = new Color(0.85f, 0.7f, 0.3f, 0.55f)
            };
            panel.Components.Add(divider);

            bodyLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, 20), string.Empty, panel);
            bodyLabel.TextColor = new Color(0.88f, 0.9f, 0.92f);
            bodyLabel.ShadowColor = Color.clear;
            bodyLabel.TextScale = 0.7f;
            bodyLabel.WrapText = true;
            bodyLabel.WrapWords = true;
            bodyLabel.MaxWidth = (int)(panelWidth - 16);

            // Footer sits under the choices; leave a clear gap so buttons never cover prompts.
            const float footerH = 12f;
            const float choiceH = 16f;
            const float choiceGap = 4f;
            float footerY = panelHeight - footerH - 2f;
            float declineY = footerY - choiceH - 4f;
            float acceptY = declineY - choiceH - choiceGap;

            hintLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, footerY),
                string.Empty, panel);
            hintLabel.TextColor = new Color(0.65f, 0.7f, 0.75f);
            hintLabel.ShadowColor = Color.clear;
            hintLabel.TextScale = 0.62f;
            hintLabel.Size = new Vector2(panelWidth - 16, footerH);

            string title = arcId;
            ModernQuestArc def;
            if (ModernQuestCatalog.TryGetArc(arcId, out def) && !string.IsNullOrEmpty(def.Title))
                title = def.Title;
            speakerLabel.Text = Truncate(title, 42);
            bodyLabel.Text = promptBody;
            bodyLabel.Size = new Vector2(panelWidth - 16, Mathf.Max(24f, acceptY - 24f));

            acceptBtn = DaggerfallUI.AddButton(new Vector2(10, acceptY), new Vector2(panelWidth - 20, choiceH), panel);
            acceptBtn.Label.Text = Truncate("Take up this matter", 52);
            acceptBtn.Label.TextScale = 0.68f;
            acceptBtn.Label.TextColor = new Color(0.95f, 0.93f, 0.85f);
            acceptBtn.Label.ShadowColor = Color.clear;
            acceptBtn.BackgroundColor = IdleFill;
            acceptBtn.Outline.Enabled = true;
            acceptBtn.Outline.Color = DimOutline;
            acceptBtn.OnMouseClick += (s, p) => Accept();

            declineBtn = DaggerfallUI.AddButton(new Vector2(10, declineY), new Vector2(panelWidth - 20, choiceH), panel);
            declineBtn.Label.Text = Truncate("Leave it for now", 52);
            declineBtn.Label.TextScale = 0.68f;
            declineBtn.Label.TextColor = new Color(0.95f, 0.93f, 0.85f);
            declineBtn.Label.ShadowColor = Color.clear;
            declineBtn.BackgroundColor = IdleFill;
            declineBtn.Outline.Enabled = true;
            declineBtn.Outline.Color = DimOutline;
            declineBtn.OnMouseClick += (s, p) => Decline();

            focusIndex = 0;
            RefreshFocus();
            RefreshFooter();
        }

        public override void Update()
        {
            base.Update();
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
                if (focusIndex == 0)
                    Accept();
                else
                    Decline();
            }
        }

        void RefreshFooter()
        {
            if (hintLabel == null)
                return;
            hintLabel.Text = ModernMenuStyle.GamepadPrompt(
                "D-Pad/Stick Navigate   A Confirm   B Back",
                "Tap choice  |  Close");
        }

        void RefreshFocus()
        {
            if (acceptBtn == null || declineBtn == null)
                return;
            acceptBtn.Outline.Color = focusIndex == 0 ? GoldOutline : DimOutline;
            acceptBtn.BackgroundColor = focusIndex == 0 ? FocusFill : IdleFill;
            declineBtn.Outline.Color = focusIndex == 1 ? GoldOutline : DimOutline;
            declineBtn.BackgroundColor = focusIndex == 1 ? FocusFill : IdleFill;
        }

        void Accept()
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            if (DynamicQuestDirector.Instance != null)
                DynamicQuestDirector.Instance.BeginArc(arcId, respectHookCooldown: false);
            CloseWindow();
        }

        void Decline()
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            if (ModernQuestStateStore.Instance != null)
            {
                ModernQuestStateStore.Instance.MarkHook("declined_" + arcId);
                ModernQuestStateStore.Instance.Save();
            }
            CloseWindow();
        }

        static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= max)
                return s;
            return s.Substring(0, max - 2) + "..";
        }
    }
}