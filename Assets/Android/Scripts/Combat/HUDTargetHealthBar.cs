// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Fixed top-center HUD target health bar for the enemy under reticle / recently engaged.
    /// High-contrast charcoal panel with dark track + bright red fill; Fold 8 readable (~280 wide).
    /// Outer panel stays Enabled so Update() always runs; visibility is toggled on contentPanel.
    /// </summary>
    public class HUDTargetHealthBar : Panel
    {
        public const float LingerSeconds = 4.5f;

        readonly Panel contentPanel = new Panel();
        readonly Panel backPanel = new Panel();
        readonly Panel crimsonFrame = new Panel();
        readonly Panel barTrack = new Panel();
        readonly Panel barFill = new Panel();
        readonly TextLabel nameLabel = new TextLabel();
        readonly TextLabel hpLabel = new TextLabel();
        readonly TextLabel studiedLabel = new TextLabel();

        DaggerfallEntityBehaviour currentTarget;
        float lingerUntil;
        bool visible;

        /// <summary>True when the health bar content is actually drawn (outer panel stays Enabled).</summary>
        public bool IsShowing { get { return contentPanel != null && contentPanel.Enabled; } }

        static readonly Color PanelBg = new Color(0.03f, 0.03f, 0.05f, 0.96f);
        static readonly Color PanelBorder = new Color(0.98f, 0.82f, 0.28f, 1f);
        static readonly Color CrimsonBorder = new Color(0.86f, 0.16f, 0.18f, 0.98f);
        static readonly Color TrackColor = new Color(0.14f, 0.06f, 0.06f, 0.98f);
        static readonly Color FillColor = new Color(0.94f, 0.14f, 0.12f, 1f);
        static readonly Color StudiedTagColor = new Color(0.86f, 0.92f, 0.98f, 0.95f);

        const float PanelWidth = 280f;
        const float BaseHeight = 46f;
        const float StudiedExtraHeight = 13f;
        const float BarX = 12f;
        const float BarY = 28f;
        const float BarWidth = 256f;
        const float BarHeight = 13f;
        const float FillInset = 1f;
        const float StudiedLabelY = 44f;

        public HUDTargetHealthBar()
        {
            // Outer panel must stay Enabled — Panel.Update skips disabled children, so
            // setting this.Enabled = false would permanently deadlock visibility toggles.
            Enabled = true;
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.None;
            Position = new Vector2(0, 18);
            Size = new Vector2(PanelWidth, BaseHeight);
            BackgroundColor = Color.clear;

            contentPanel.Position = Vector2.zero;
            contentPanel.Size = new Vector2(PanelWidth, BaseHeight);
            contentPanel.BackgroundColor = Color.clear;
            Components.Add(contentPanel);

            // Charcoal backing panel with visible border
            backPanel.Position = new Vector2(0, 0);
            backPanel.Size = new Vector2(PanelWidth, BaseHeight);
            backPanel.BackgroundColor = PanelBg;
            backPanel.Outline.Enabled = true;
            backPanel.Outline.Color = PanelBorder;
            backPanel.Outline.Thickness = 2;
            contentPanel.Components.Add(backPanel);

            crimsonFrame.Position = new Vector2(2, 2);
            crimsonFrame.Size = new Vector2(PanelWidth - 4f, BaseHeight - 4f);
            crimsonFrame.BackgroundColor = Color.clear;
            crimsonFrame.Outline.Enabled = true;
            crimsonFrame.Outline.Color = CrimsonBorder;
            crimsonFrame.Outline.Thickness = 1;
            contentPanel.Components.Add(crimsonFrame);

            nameLabel.Position = new Vector2(0, 3);
            nameLabel.Size = new Vector2(PanelWidth, 13);
            nameLabel.HorizontalAlignment = HorizontalAlignment.Center;
            nameLabel.TextColor = new Color(1f, 0.96f, 0.82f, 1f);
            nameLabel.ShadowColor = new Color(0, 0, 0, 0.9f);
            nameLabel.ShadowPosition = new Vector2(0.7f, 0.7f);
            nameLabel.TextScale = 1.0f;
            contentPanel.Components.Add(nameLabel);

            // HP text above the bar — never over the fill
            hpLabel.Position = new Vector2(0, 16);
            hpLabel.Size = new Vector2(PanelWidth, 11);
            hpLabel.HorizontalAlignment = HorizontalAlignment.Center;
            hpLabel.TextColor = new Color(1f, 1f, 1f, 1f);
            hpLabel.ShadowColor = new Color(0, 0, 0, 0.9f);
            hpLabel.ShadowPosition = new Vector2(0.6f, 0.6f);
            hpLabel.TextScale = 0.88f;
            contentPanel.Components.Add(hpLabel);

            // Dark-red empty track behind bright fill — missing HP is obvious at a glance
            barTrack.Position = new Vector2(BarX, BarY);
            barTrack.Size = new Vector2(BarWidth, BarHeight);
            barTrack.BackgroundColor = TrackColor;
            barTrack.Outline.Enabled = true;
            barTrack.Outline.Color = new Color(0.05f, 0.04f, 0.04f, 0.9f);
            contentPanel.Components.Add(barTrack);

            barFill.Position = new Vector2(BarX + FillInset, BarY + FillInset);
            barFill.Size = new Vector2(BarWidth - FillInset * 2f, BarHeight - FillInset * 2f);
            barFill.BackgroundColor = FillColor;
            contentPanel.Components.Add(barFill);

            studiedLabel.Position = new Vector2(0, StudiedLabelY);
            studiedLabel.Size = new Vector2(PanelWidth, 10);
            studiedLabel.HorizontalAlignment = HorizontalAlignment.Center;
            studiedLabel.TextColor = StudiedTagColor;
            studiedLabel.ShadowColor = new Color(0, 0, 0, 0.65f);
            studiedLabel.ShadowPosition = new Vector2(0.4f, 0.4f);
            studiedLabel.TextScale = 0.74f;
            studiedLabel.Enabled = false;
            contentPanel.Components.Add(studiedLabel);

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

            // Sit just under the dungeon compass banner (top-center), never overlapping it
            float y = (DaggerfallUnity.Settings != null && DaggerfallUnity.Settings.EnableCompassBar) ? 22f : 8f;
            Position = new Vector2(0, y);
            HorizontalAlignment = HorizontalAlignment.Center;

            SetContentVisible(true);
            EnemyEntity enemy = currentTarget.Entity as EnemyEntity;
            string name = enemy != null
                ? TextManager.Instance.GetLocalizedEnemyName(enemy.MobileEnemy.ID)
                : currentTarget.Entity.Name;

            int cur = currentTarget.Entity.CurrentHealth;
            int max = Mathf.Max(1, currentTarget.Entity.MaxHealth);
            float pct = Mathf.Clamp01(cur / (float)max);

            nameLabel.Text = name;
            hpLabel.Text = string.Format("{0} / {1}", cur, max);
            float fillW = Mathf.Max(1f, (BarWidth - FillInset * 2f) * pct);
            barFill.Size = new Vector2(fillW, BarHeight - FillInset * 2f);

            bool showStudied = false;
            if (enemy != null)
            {
                MobileTypes mobileType = (MobileTypes)enemy.MobileEnemy.ID;
                if (BestiaryStore.IsStudied(mobileType))
                {
                    studiedLabel.Text = BestiaryData.BuildTargetBarTag(mobileType);
                    showStudied = !string.IsNullOrEmpty(studiedLabel.Text);
                }
            }

            studiedLabel.Enabled = showStudied;
            float h = showStudied ? BaseHeight + StudiedExtraHeight : BaseHeight;
            Size = new Vector2(PanelWidth, h);
            contentPanel.Size = new Vector2(PanelWidth, h);
            backPanel.Size = new Vector2(PanelWidth, h);
            crimsonFrame.Size = new Vector2(PanelWidth - 4f, h - 4f);
        }
    }
}
