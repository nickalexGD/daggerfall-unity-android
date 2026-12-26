// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Compact top-center HUD target health bar for the enemy under reticle / recently engaged.
    /// Single-row 112x11 bar centered at y=4 — clears F1–F5 (y≥16.1) and right-side Quick Save/Load & Compass.
    /// Outer panel stays Enabled so Update() always runs; visibility is toggled on contentPanel.
    /// </summary>
    public class HUDTargetHealthBar : Panel
    {
        public const float LingerSeconds = 4.5f;

        readonly Panel contentPanel = new Panel();
        readonly Panel backPanel = new Panel();
        readonly Panel barTrack = new Panel();
        readonly Panel barFill = new Panel();
        readonly TextLabel nameLabel = new TextLabel();
        readonly TextLabel hpLabel = new TextLabel();

        DaggerfallEntityBehaviour currentTarget;
        float lingerUntil;
        bool visible;

        /// <summary>True when the health bar content is actually drawn (outer panel stays Enabled).</summary>
        public bool IsShowing { get { return contentPanel != null && contentPanel.Enabled; } }

        static readonly Color PanelBg = new Color(0f, 0f, 0f, 0.50f);
        static readonly Color PanelBorder = new Color(0.12f, 0.12f, 0.14f, 0.70f);
        static readonly Color TrackColor = new Color(0.14f, 0.06f, 0.06f, 0.90f);
        static readonly Color FillColor = new Color(0.94f, 0.14f, 0.12f, 1f);

        public const float PanelWidth = 112f;
        public const float BaseHeight = 11f;
        const float BarX = 40f;
        const float BarY = 4f;
        const float BarWidth = 40f;
        const float BarHeight = 3.5f;
        const float FillInset = 0.5f;
        const int NameMaxChars = 9;

        public HUDTargetHealthBar()
        {
            // Outer panel must stay Enabled — Panel.Update skips disabled children, so
            // setting this.Enabled = false would permanently deadlock visibility toggles.
            Enabled = true;
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.None;
            Position = new Vector2(0, 4f);
            Size = new Vector2(PanelWidth, BaseHeight);
            BackgroundColor = Color.clear;

            contentPanel.Position = Vector2.zero;
            contentPanel.Size = new Vector2(PanelWidth, BaseHeight);
            contentPanel.BackgroundColor = Color.clear;
            Components.Add(contentPanel);

            // Subtle translucent dark backdrop with thin 1px border (no chunky gold/crimson frames)
            backPanel.Position = new Vector2(0, 0);
            backPanel.Size = new Vector2(PanelWidth, BaseHeight);
            backPanel.BackgroundColor = PanelBg;
            backPanel.Outline.Enabled = true;
            backPanel.Outline.Color = PanelBorder;
            backPanel.Outline.Thickness = 1;
            contentPanel.Components.Add(backPanel);

            // Compact enemy name on the left
            nameLabel.Position = new Vector2(2f, 1f);
            nameLabel.Size = new Vector2(36f, 9f);
            nameLabel.HorizontalAlignment = HorizontalAlignment.None;
            nameLabel.TextColor = new Color(1f, 0.96f, 0.82f, 1f);
            nameLabel.ShadowColor = new Color(0, 0, 0, 0.85f);
            nameLabel.ShadowPosition = new Vector2(0.5f, 0.5f);
            nameLabel.TextScale = 0.72f;
            nameLabel.MaxCharacters = NameMaxChars;
            contentPanel.Components.Add(nameLabel);

            // Slim red HP bar in the middle
            barTrack.Position = new Vector2(BarX, BarY);
            barTrack.Size = new Vector2(BarWidth, BarHeight);
            barTrack.BackgroundColor = TrackColor;
            barTrack.Outline.Enabled = false;
            contentPanel.Components.Add(barTrack);

            barFill.Position = new Vector2(BarX + FillInset, BarY + FillInset);
            barFill.Size = new Vector2(BarWidth - FillInset * 2f, BarHeight - FillInset * 2f);
            barFill.BackgroundColor = FillColor;
            contentPanel.Components.Add(barFill);

            // Compact HP text on the right
            hpLabel.Position = new Vector2(82f, 1.5f);
            hpLabel.Size = new Vector2(28f, 8f);
            hpLabel.HorizontalAlignment = HorizontalAlignment.None;
            hpLabel.TextColor = new Color(1f, 1f, 1f, 0.95f);
            hpLabel.ShadowColor = new Color(0, 0, 0, 0.85f);
            hpLabel.ShadowPosition = new Vector2(0.4f, 0.4f);
            hpLabel.TextScale = 0.68f;
            contentPanel.Components.Add(hpLabel);

            contentPanel.Enabled = false;
        }

        public void NotifyDamaged(DaggerfallEntityBehaviour enemy)
        {
            if (enemy == null || enemy.Entity == null || enemy.Entity.CurrentHealth <= 0)
                return;
            currentTarget = enemy;
            lingerUntil = Time.unscaledTime + LingerSeconds;
            visible = true;
            // Make bar visible immediately — do not wait for next Update()
            contentPanel.Enabled = true;
        }

        void SetContentVisible(bool show)
        {
            contentPanel.Enabled = show;
        }

        public override void Update()
        {
            base.Update();

            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.ShowEnemyHealthBars)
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

            // Boss banner occupies the same top-center slot — hide target bar while it shows
            if (DaggerfallUI.Instance != null
                && DaggerfallUI.Instance.DaggerfallHUD != null
                && DaggerfallUI.Instance.DaggerfallHUD.BossHealthBanner != null
                && DaggerfallUI.Instance.DaggerfallHUD.BossHealthBanner.IsShowing)
            {
                SetContentVisible(false);
                return;
            }

            if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null
                || GameManager.Instance.PlayerEntity.CurrentHealth <= 0)
            {
                SetContentVisible(false);
                return;
            }

            // Virtual cursor / ActivateCursor must not hide the bar during gamepad combat —
            // Android often leaves cursorActive sticky after UI closes.
            bool hideForCursor = GameManager.Instance.PlayerMouseLook != null
                && GameManager.Instance.PlayerMouseLook.cursorActive
                && AndroidXboxGamepadAdapter.IsTouchMode;
            if (hideForCursor)
            {
                SetContentVisible(false);
                return;
            }

            // Prefer live reticle target; otherwise keep lingering last engaged target
            DaggerfallEntityBehaviour reticle = CombatFeedback.ReticleTarget;
            if (reticle != null && reticle.Entity != null && reticle.Entity.CurrentHealth > 0)
            {
                currentTarget = reticle;
                lingerUntil = Time.unscaledTime + LingerSeconds;
                visible = true;
            }
            else if (currentTarget != null && CombatFeedback.WasRecentlyDamaged(currentTarget))
            {
                lingerUntil = Mathf.Max(lingerUntil, Time.unscaledTime + 0.1f);
                visible = true;
            }

            if (!visible || currentTarget == null || currentTarget.Entity == null
                || currentTarget.Entity.CurrentHealth <= 0
                || Time.unscaledTime > lingerUntil)
            {
                visible = false;
                currentTarget = null;
                SetContentVisible(false);
                return;
            }

            // Fixed top-center slot: y=4 → bottom at 15, clears F1–F5 at y≥16.1
            Position = new Vector2(0, 4f);
            HorizontalAlignment = HorizontalAlignment.Center;
            Size = new Vector2(PanelWidth, BaseHeight);
            contentPanel.Size = new Vector2(PanelWidth, BaseHeight);
            backPanel.Size = new Vector2(PanelWidth, BaseHeight);

            SetContentVisible(true);
            EnemyEntity enemy = currentTarget.Entity as EnemyEntity;
            string name = enemy != null
                ? TextManager.Instance.GetLocalizedEnemyName(enemy.MobileEnemy.ID)
                : currentTarget.Entity.Name;

            int cur = currentTarget.Entity.CurrentHealth;
            int max = Mathf.Max(1, currentTarget.Entity.MaxHealth);
            float pct = Mathf.Clamp01(cur / (float)max);

            nameLabel.Text = TruncateName(name);
            hpLabel.Text = string.Format("{0}/{1}", cur, max);
            float fillW = Mathf.Max(1f, (BarWidth - FillInset * 2f) * pct);
            barFill.Size = new Vector2(fillW, BarHeight - FillInset * 2f);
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
