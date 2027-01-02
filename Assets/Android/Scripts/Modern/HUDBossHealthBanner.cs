// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Compact climactic boss health banner — same top-center safe slot as HUDTargetHealthBar
    /// (116x12 at y=4). Replaces the target bar while showing (target bar hides via IsShowing).
    /// </summary>
    public class HUDBossHealthBanner : Panel
    {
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

        public const float BannerWidth = 116f;
        public const float BannerHeight = 12f;
        const float BarX = 42f;
        const float BarY = 4.5f;
        const float BarWidth = 40f;
        const float BarHeight = 3.5f;
        const float FillInset = 0.5f;
        const int NameMaxChars = 9;

        public HUDBossHealthBanner()
        {
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.None;
            Position = new Vector2(0, 4f);
            Size = new Vector2(BannerWidth, BannerHeight);
            BackgroundColor = Color.clear;

            backPanel.Position = Vector2.zero;
            backPanel.Size = new Vector2(BannerWidth, BannerHeight);
            backPanel.BackgroundColor = PanelBg;
            backPanel.Outline.Enabled = true;
            backPanel.Outline.Color = PanelBorder;
            backPanel.Outline.Thickness = 1;
            Components.Add(backPanel);

            nameLabel.Position = new Vector2(2f, 1.5f);
            nameLabel.Size = new Vector2(38f, 9f);
            nameLabel.HorizontalAlignment = HorizontalAlignment.None;
            nameLabel.TextColor = new Color(1f, 0.88f, 0.55f, 0.98f);
            nameLabel.ShadowColor = new Color(0, 0, 0, 0.85f);
            nameLabel.ShadowPosition = new Vector2(0.5f, 0.5f);
            nameLabel.TextScale = 0.72f;
            nameLabel.MaxCharacters = NameMaxChars;
            Components.Add(nameLabel);

            barTrack.Position = new Vector2(BarX, BarY);
            barTrack.Size = new Vector2(BarWidth, BarHeight);
            barTrack.BackgroundColor = TrackColor;
            barTrack.Outline.Enabled = false;
            Components.Add(barTrack);

            barFill.Position = new Vector2(BarX + FillInset, BarY + FillInset);
            barFill.Size = new Vector2(BarWidth - FillInset * 2f, BarHeight - FillInset * 2f);
            barFill.BackgroundColor = FillColor;
            Components.Add(barFill);

            hpLabel.HorizontalAlignment = HorizontalAlignment.None;
            hpLabel.TextColor = new Color(1f, 1f, 1f, 0.95f);
            hpLabel.ShadowColor = new Color(0, 0, 0, 0.85f);
            hpLabel.ShadowPosition = new Vector2(0.4f, 0.4f);
            hpLabel.TextScale = 0.68f;
            Components.Add(hpLabel);

            // Outer panel stays Enabled so Update() always runs; hide via children.
            Enabled = true;
            SetContentVisible(false);
        }

        void SetContentVisible(bool show)
        {
            contentVisible = show;
            backPanel.Enabled = show;
            barTrack.Enabled = show;
            barFill.Enabled = show;
            nameLabel.Enabled = show;
            hpLabel.Enabled = show;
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

            SetContentVisible(true);

            EnemyEntity enemy = currentBoss.Entity as EnemyEntity;
            string name = enemy != null
                ? TextManager.Instance.GetLocalizedEnemyName(enemy.MobileEnemy.ID)
                : currentBoss.Entity.Name;

            int cur = currentBoss.Entity.CurrentHealth;
            int max = Mathf.Max(1, currentBoss.Entity.MaxHealth);
            float pct = Mathf.Clamp01(cur / (float)max);

            nameLabel.Text = TruncateName(name);
            hpLabel.Text = string.Format("{0}/{1}", cur, max);
            float hpRight = BannerWidth - 2f;
            HUDTargetHealthBar.LayoutRightAligned(hpLabel, hpRight, 2f, hpRight - (BarX + BarWidth) - 2f, 0.68f);
            barFill.Size = new Vector2(Mathf.Max(1f, (BarWidth - FillInset * 2f) * pct), BarHeight - FillInset * 2f);
            barFill.BackgroundColor = Color.Lerp(FillLowColor, FillColor, pct);
        }

        static string TruncateName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return string.Empty;
            if (name.Length <= NameMaxChars)
                return name;
            if (NameMaxChars <= 3)
                return name.Substring(0, NameMaxChars);
            return name.Substring(0, NameMaxChars - 3) + "...";
        }
    }
}
