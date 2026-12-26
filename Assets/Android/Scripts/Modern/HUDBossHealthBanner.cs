// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Climactic boss health banner — styled like HUDTargetHealthBar, top-center,
    /// safe on Z Fold 8 4:3 unfolded and 16:10 folded (FoldableLayoutAdapter nudges Y).
    /// </summary>
    public class HUDBossHealthBanner : Panel
    {
        readonly Panel frame = new Panel();
        readonly Panel barBackground = new Panel();
        readonly Panel barFill = new Panel();
        readonly Panel accentLeft = new Panel();
        readonly Panel accentRight = new Panel();
        readonly TextLabel nameLabel = new TextLabel();
        readonly TextLabel hpLabel = new TextLabel();
        readonly TextLabel tagLabel = new TextLabel();

        DaggerfallEntityBehaviour currentBoss;
        bool visible;
        bool contentVisible;

        /// <summary>True when the boss banner content is actually drawn (outer panel stays Enabled).</summary>
        public bool IsShowing { get { return contentVisible; } }

        static readonly Color BgColor = new Color(0.02f, 0.02f, 0.04f, 0.72f);
        static readonly Color FillColor = new Color(0.72f, 0.12f, 0.1f, 0.96f);
        static readonly Color FillLowColor = new Color(0.9f, 0.35f, 0.1f, 0.96f);
        static readonly Color FrameColor = new Color(0.85f, 0.7f, 0.35f, 0.55f);
        static readonly Color AccentColor = new Color(1f, 0.55f, 0.2f, 0.75f);

        public HUDBossHealthBanner()
        {
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.None;
            // Below target HP bar (compass ~18 + target ~22 → start ~42)
            Position = new Vector2(0, 42);
            Size = new Vector2(200, 28);
            BackgroundColor = Color.clear;

            frame.Position = new Vector2(4, 12);
            frame.Size = new Vector2(192, 11);
            frame.BackgroundColor = FrameColor;
            Components.Add(frame);

            barBackground.Position = new Vector2(5, 13);
            barBackground.Size = new Vector2(190, 9);
            barBackground.BackgroundColor = BgColor;
            Components.Add(barBackground);

            barFill.Position = new Vector2(6, 14);
            barFill.Size = new Vector2(188, 7);
            barFill.BackgroundColor = FillColor;
            Components.Add(barFill);

            accentLeft.Position = new Vector2(0, 12);
            accentLeft.Size = new Vector2(3, 11);
            accentLeft.BackgroundColor = AccentColor;
            Components.Add(accentLeft);

            accentRight.Position = new Vector2(197, 12);
            accentRight.Size = new Vector2(3, 11);
            accentRight.BackgroundColor = AccentColor;
            Components.Add(accentRight);

            tagLabel.Position = new Vector2(0, 0);
            tagLabel.Size = new Vector2(200, 10);
            tagLabel.HorizontalAlignment = HorizontalAlignment.Center;
            tagLabel.TextColor = new Color(1f, 0.78f, 0.4f, 0.95f);
            tagLabel.ShadowColor = new Color(0, 0, 0, 0.8f);
            tagLabel.ShadowPosition = new Vector2(0.5f, 0.5f);
            tagLabel.TextScale = 0.7f;
            tagLabel.Text = "FORMIDABLE FOE";
            Components.Add(tagLabel);

            nameLabel.Position = new Vector2(0, 1);
            nameLabel.Size = new Vector2(200, 10);
            nameLabel.HorizontalAlignment = HorizontalAlignment.Center;
            nameLabel.TextColor = new Color(1f, 0.95f, 0.85f, 0.95f);
            nameLabel.ShadowColor = new Color(0, 0, 0, 0.75f);
            nameLabel.ShadowPosition = new Vector2(0.5f, 0.5f);
            nameLabel.TextScale = 0.85f;
            // name sits under tag via Update positioning
            Components.Add(nameLabel);

            hpLabel.Position = new Vector2(0, 14);
            hpLabel.Size = new Vector2(200, 8);
            hpLabel.HorizontalAlignment = HorizontalAlignment.Center;
            hpLabel.TextColor = new Color(1f, 1f, 1f, 0.92f);
            hpLabel.ShadowColor = new Color(0, 0, 0, 0.7f);
            hpLabel.ShadowPosition = new Vector2(0.4f, 0.4f);
            hpLabel.TextScale = 0.7f;
            Components.Add(hpLabel);

            // Outer panel stays Enabled so Update() always runs; hide via children.
            Enabled = true;
            SetContentVisible(false);
        }

        void SetContentVisible(bool show)
        {
            contentVisible = show;
            // Toggle only named content — never the built-in Outline (white by default).
            frame.Enabled = show;
            barBackground.Enabled = show;
            barFill.Enabled = show;
            accentLeft.Enabled = show;
            accentRight.Enabled = show;
            tagLabel.Enabled = show;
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

            // Stack under compass + target bar; FoldableLayoutAdapter may override Position
            float y = 8f;
            if (DaggerfallUnity.Settings.EnableCompassBar)
                y = 18f;
            // Target bar occupies ~22px beneath compass when shown; leave a gap
            y += 24f;
            Position = new Vector2(0, y);

            SetContentVisible(true);

            EnemyEntity enemy = currentBoss.Entity as EnemyEntity;
            string name = enemy != null
                ? TextManager.Instance.GetLocalizedEnemyName(enemy.MobileEnemy.ID)
                : currentBoss.Entity.Name;

            int cur = currentBoss.Entity.CurrentHealth;
            int max = Mathf.Max(1, currentBoss.Entity.MaxHealth);
            float pct = Mathf.Clamp01(cur / (float)max);

            tagLabel.Text = string.Format("FOE  {0}", name);
            nameLabel.Text = string.Empty;
            hpLabel.Text = string.Format("{0} / {1}", cur, max);
            barFill.Size = new Vector2(Mathf.Max(1f, 188f * pct), 7f);
            barFill.BackgroundColor = Color.Lerp(FillLowColor, FillColor, pct);

            // Pulse accents
            float pulse = 0.55f + 0.45f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.5f));
            Color accent = AccentColor;
            accent.a = pulse;
            accentLeft.BackgroundColor = accent;
            accentRight.BackgroundColor = accent;
        }
    }
}
