// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Compact climactic boss health banner — same top-center geometry as HUDTargetHealthBar
    /// (156×18 at y=4) with Name top-left and HP top-right. Replaces the target bar while showing.
    /// </summary>
    public class HUDBossHealthBanner : Panel
    {
        readonly Panel contentPanel = new Panel();
        readonly Panel backPanel = new Panel();
        readonly Panel barTrack = new Panel();
        readonly Panel barFill = new Panel();
        readonly TextLabel nameLabel = new TextLabel();
        readonly TextLabel hpLabel = new TextLabel();

        DaggerfallEntityBehaviour currentBoss;
        bool visible;
        bool contentVisible;

        /// <summary>True when the boss banner content is actually drawn (outer panel stays Enabled).</summary>
        public bool IsShowing { get { return contentVisible; } }

        static readonly Color PanelBg = new Color(0f, 0f, 0f, 0.55f);
        static readonly Color PanelBorder = new Color(0.55f, 0.35f, 0.12f, 0.65f);
        static readonly Color TrackColor = new Color(0.14f, 0.06f, 0.06f, 0.90f);
        static readonly Color FillColor = new Color(0.72f, 0.12f, 0.1f, 0.96f);
        static readonly Color FillLowColor = new Color(0.9f, 0.35f, 0.1f, 0.96f);

        // Match HUDTargetHealthBar so Name/HP stay symmetrically aligned across combat HUD states.
        public const float BannerWidth = 156f;
        public const float BannerHeight = 18f;
        const float EdgePad = 4f;
        const float BarX = 4f;
        const float BarY = 11f;
        const float BarWidth = 148f;
        const float BarHeight = 4f;
        const float FillInset = 0.5f;
        const float HpSlotWidth = 44f;

        public HUDBossHealthBanner()
        {
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.None;
            Position = new Vector2(0, 4f);
            Size = new Vector2(BannerWidth, BannerHeight);
            BackgroundColor = Color.clear;

            contentPanel.Position = Vector2.zero;
            contentPanel.Size = new Vector2(BannerWidth, BannerHeight);
            contentPanel.BackgroundColor = Color.clear;
            Components.Add(contentPanel);

            backPanel.Position = Vector2.zero;
            backPanel.Size = new Vector2(BannerWidth, BannerHeight);
            backPanel.BackgroundColor = PanelBg;
            backPanel.Outline.Enabled = true;
            backPanel.Outline.Color = PanelBorder;
            backPanel.Outline.Thickness = 1;
            contentPanel.Components.Add(backPanel);

            nameLabel.Position = new Vector2(EdgePad, 2f);
            nameLabel.Size = new Vector2(BannerWidth - HpSlotWidth - EdgePad * 2f, 8f);
            nameLabel.HorizontalAlignment = HorizontalAlignment.None;
            nameLabel.TextColor = new Color(1f, 0.88f, 0.55f, 0.98f);
            nameLabel.ShadowColor = new Color(0, 0, 0, 0.85f);
            nameLabel.ShadowPosition = new Vector2(0.5f, 0.5f);
            nameLabel.TextScale = 0.70f;
            nameLabel.MaxCharacters = -1;
            contentPanel.Components.Add(nameLabel);

            hpLabel.HorizontalAlignment = HorizontalAlignment.None;
            hpLabel.TextColor = new Color(1f, 1f, 1f, 0.95f);
            hpLabel.ShadowColor = new Color(0, 0, 0, 0.85f);
            hpLabel.ShadowPosition = new Vector2(0.4f, 0.4f);
            hpLabel.TextScale = 0.70f;
            contentPanel.Components.Add(hpLabel);

            barTrack.Position = new Vector2(BarX, BarY);
            barTrack.Size = new Vector2(BarWidth, BarHeight);
            barTrack.BackgroundColor = TrackColor;
            barTrack.Outline.Enabled = false;
            contentPanel.Components.Add(barTrack);

            barFill.Position = new Vector2(BarX + FillInset, BarY + FillInset);
            barFill.Size = new Vector2(BarWidth - FillInset * 2f, BarHeight - FillInset * 2f);
            barFill.BackgroundColor = FillColor;
            contentPanel.Components.Add(barFill);

            // Outer panel stays Enabled so Update() always runs; hide via children.
            Enabled = true;
            SetContentVisible(false);
        }

        void SetContentVisible(bool show)
        {
            contentVisible = show;
            contentPanel.Enabled = show;
        }

        public void ShowBoss(DaggerfallEntityBehaviour boss)
        {
            currentBoss = boss;
            visible = boss != null;
            if (visible)
                SetContentVisible(true);
        }

        public void Clear()
        {
            currentBoss = null;
            visible = false;
            SetContentVisible(false);
        }

        public override void Update()
        {
            base.Update();

            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableDungeonImmersion
                || !DaggerfallUnity.Settings.ShowEnemyHealthBars)
            {
                SetContentVisible(false);
                return;
            }

            if (DaggerfallUI.Instance != null && DaggerfallUI.UIManager != null)
            {
                var top = DaggerfallUI.UIManager.TopWindow;
                if (top != null && !(top is DaggerfallWorkshop.Game.UserInterfaceWindows.DaggerfallHUD))
                {
                    SetContentVisible(false);
                    return;
                }
            }

            if (!visible || currentBoss == null || currentBoss.Entity == null
                || currentBoss.Entity.CurrentHealth <= 0)
            {
                SetContentVisible(false);
                return;
            }

            // Same top-center safe slot as HUDTargetHealthBar (y=4, bottom clears F1–F5)
            Position = new Vector2(0, 4f);
            HorizontalAlignment = HorizontalAlignment.Center;
            Size = new Vector2(BannerWidth, BannerHeight);
            contentPanel.Size = new Vector2(BannerWidth, BannerHeight);
            backPanel.Size = new Vector2(BannerWidth, BannerHeight);

            SetContentVisible(true);

            EnemyEntity enemy = currentBoss.Entity as EnemyEntity;
            string name = enemy != null
                ? TextManager.Instance.GetLocalizedEnemyName(enemy.MobileEnemy.ID)
                : currentBoss.Entity.Name;

            int cur = currentBoss.Entity.CurrentHealth;
            int max = Mathf.Max(1, currentBoss.Entity.MaxHealth);
            float pct = Mathf.Clamp01(cur / (float)max);

            nameLabel.Text = name ?? string.Empty;
            nameLabel.TextScale = 0.70f;
            nameLabel.Size = new Vector2(BannerWidth - HpSlotWidth - EdgePad * 2f, 8f);

            hpLabel.Enabled = true;
            hpLabel.Text = string.Format("{0}/{1}", cur, max);
            HUDTargetHealthBar.LayoutRightAligned(hpLabel, BannerWidth - EdgePad, 2f, HpSlotWidth, 0.70f);

            float nameBudget = nameLabel.Size.x;
            if (nameBudget > 4f && !string.IsNullOrEmpty(nameLabel.Text) && nameLabel.TextWidth > nameBudget)
            {
                float fit = 0.70f * (nameBudget / Mathf.Max(1f, nameLabel.TextWidth));
                nameLabel.TextScale = Mathf.Clamp(fit, 0.52f, 0.70f);
            }

            barFill.Size = new Vector2(Mathf.Max(1f, (BarWidth - FillInset * 2f) * pct), BarHeight - FillInset * 2f);
            barFill.BackgroundColor = Color.Lerp(FillLowColor, FillColor, pct);
        }
    }
}
