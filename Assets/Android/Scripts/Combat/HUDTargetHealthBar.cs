// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Fixed top-center HUD target health bar for the enemy under reticle / recently hit.
    /// Inherits Panel so Components.Add works on Unity 2022.3.
    /// </summary>
    public class HUDTargetHealthBar : Panel
    {
        public const float LingerSeconds = 2.5f;

        readonly Panel barBackground = new Panel();
        readonly Panel barFill = new Panel();
        readonly TextLabel nameLabel = new TextLabel();
        readonly TextLabel hpLabel = new TextLabel();
        readonly TextLabel studiedLabel = new TextLabel();

        DaggerfallEntityBehaviour currentTarget;
        float lingerUntil;
        bool visible;

        static readonly Color BgColor = new Color(0f, 0f, 0f, 0.62f);
        static readonly Color FillColor = new Color(0.82f, 0.14f, 0.12f, 0.95f);
        static readonly Color FrameColor = new Color(0.9f, 0.9f, 0.85f, 0.35f);
        // Muted gold/ice — studied recall only; never overlaps bar (dedicated margin below y≈20)
        static readonly Color StudiedTagColor = new Color(0.78f, 0.86f, 0.92f, 0.82f);

        const float BaseHeight = 22f;
        const float StudiedExtraHeight = 10f;
        const float StudiedLabelY = 22f;

        public HUDTargetHealthBar()
        {
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.None;
            // Default under compass bar (y≈2+14); Update() nudges when compass is off
            Position = new Vector2(0, 18);
            Size = new Vector2(160, BaseHeight);
            BackgroundColor = Color.clear;

            barBackground.Position = new Vector2(8, 12);
            barBackground.Size = new Vector2(144, 7);
            barBackground.BackgroundColor = BgColor;
            Components.Add(barBackground);

            // Thin frame outline via slightly larger behind-panel
            Panel frame = new Panel();
            frame.Position = new Vector2(7, 11);
            frame.Size = new Vector2(146, 9);
            frame.BackgroundColor = FrameColor;
            Components.Add(frame);
            // Keep fill above frame by re-adding after
            Components.Remove(barBackground);
            Components.Add(barBackground);

            barFill.Position = new Vector2(9, 13);
            barFill.Size = new Vector2(142, 5);
            barFill.BackgroundColor = FillColor;
            Components.Add(barFill);

            nameLabel.Position = new Vector2(0, 1);
            nameLabel.Size = new Vector2(160, 10);
            nameLabel.HorizontalAlignment = HorizontalAlignment.Center;
            nameLabel.TextColor = new Color(1f, 0.95f, 0.85f, 0.95f);
            nameLabel.ShadowColor = new Color(0, 0, 0, 0.75f);
            nameLabel.ShadowPosition = new Vector2(0.5f, 0.5f);
            nameLabel.TextScale = 0.85f;
            Components.Add(nameLabel);

            hpLabel.Position = new Vector2(0, 12);
            hpLabel.Size = new Vector2(160, 8);
            hpLabel.HorizontalAlignment = HorizontalAlignment.Center;
            hpLabel.TextColor = new Color(1f, 1f, 1f, 0.9f);
            hpLabel.ShadowColor = new Color(0, 0, 0, 0.7f);
            hpLabel.ShadowPosition = new Vector2(0.4f, 0.4f);
            hpLabel.TextScale = 0.7f;
            Components.Add(hpLabel);

            // Single-line studied recall — tucked beneath bar with vertical margin (never touches HP bar)
            studiedLabel.Position = new Vector2(0, StudiedLabelY);
            studiedLabel.Size = new Vector2(160, 8);
            studiedLabel.HorizontalAlignment = HorizontalAlignment.Center;
            studiedLabel.TextColor = StudiedTagColor;
            studiedLabel.ShadowColor = new Color(0, 0, 0, 0.65f);
            studiedLabel.ShadowPosition = new Vector2(0.4f, 0.4f);
            studiedLabel.TextScale = 0.58f;
            studiedLabel.Enabled = false;
            Components.Add(studiedLabel);

            Enabled = false;
        }

        public void NotifyDamaged(DaggerfallEntityBehaviour enemy)
        {
            if (enemy == null || enemy.Entity == null || enemy.Entity.CurrentHealth <= 0)
                return;
            currentTarget = enemy;
            lingerUntil = Time.unscaledTime + LingerSeconds;
            visible = true;
        }

        public override void Update()
        {
            base.Update();

            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.ShowEnemyHealthBars)
            {
                Enabled = false;
                return;
            }

            // Hide when any UI other than HUD is on top, or game paused for menus
            if (DaggerfallUI.Instance != null && DaggerfallUI.UIManager != null)
            {
                var top = DaggerfallUI.UIManager.TopWindow;
                if (top != null && !(top is DaggerfallWorkshop.Game.UserInterfaceWindows.DaggerfallHUD))
                {
                    Enabled = false;
                    return;
                }
            }

            if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null
                || GameManager.Instance.PlayerEntity.CurrentHealth <= 0)
            {
                Enabled = false;
                return;
            }

            if (GameManager.Instance.PlayerMouseLook != null && GameManager.Instance.PlayerMouseLook.cursorActive)
            {
                Enabled = false;
                return;
            }

            // Prefer live reticle target; otherwise keep lingering last target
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
                Enabled = false;
                return;
            }

            // Stack under compass bar when enabled
            float y = (DaggerfallUnity.Settings != null && DaggerfallUnity.Settings.EnableCompassBar) ? 18f : 8f;
            Position = new Vector2(0, y);

            Enabled = true;
            EnemyEntity enemy = currentTarget.Entity as EnemyEntity;
            string name = enemy != null
                ? TextManager.Instance.GetLocalizedEnemyName(enemy.MobileEnemy.ID)
                : currentTarget.Entity.Name;

            int cur = currentTarget.Entity.CurrentHealth;
            int max = Mathf.Max(1, currentTarget.Entity.MaxHealth);
            float pct = Mathf.Clamp01(cur / (float)max);

            nameLabel.Text = name;
            hpLabel.Text = string.Format("{0} / {1}", cur, max);
            barFill.Size = new Vector2(Mathf.Max(1f, 142f * pct), 5f);

            // Studied recall: only when researched — keep Unstudied targets clean (no spoiler tag)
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
            Size = new Vector2(160, showStudied ? BaseHeight + StudiedExtraHeight : BaseHeight);
        }
    }
}
