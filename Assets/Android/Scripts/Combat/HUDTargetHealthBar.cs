// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Compact 2-row top-center HUD target health pill for the enemy under reticle / recently engaged.
    /// Row 1: name (left) + HP numbers (right, Tier 1+ only). Row 2: slim red fill bar.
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

        // Wide enough for full DFU names like "Skeletal Warrior" / "Daedra Seducer" at 0.70 scale.
        public const float PanelWidth = 156f;
        public const float BaseHeight = 18f;
        const float EdgePad = 4f;
        const float BarX = 4f;
        const float BarY = 11f;
        const float BarWidth = 148f;
        const float BarHeight = 4f;
        const float FillInset = 0.5f;
        const float HpSlotWidth = 44f;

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

            backPanel.Position = new Vector2(0, 0);
            backPanel.Size = new Vector2(PanelWidth, BaseHeight);
            backPanel.BackgroundColor = PanelBg;
            backPanel.Outline.Enabled = true;
            backPanel.Outline.Color = PanelBorder;
            backPanel.Outline.Thickness = 1;
            contentPanel.Components.Add(backPanel);

            // Row 1 — enemy name left-aligned (4f left margin); no char-cap / ellipses.
            nameLabel.Position = new Vector2(EdgePad, 2f);
            nameLabel.Size = new Vector2(PanelWidth - HpSlotWidth - EdgePad * 2f, 8f);
            nameLabel.HorizontalAlignment = HorizontalAlignment.None;
            nameLabel.TextColor = new Color(1f, 0.96f, 0.82f, 1f);
            nameLabel.ShadowColor = new Color(0, 0, 0, 0.85f);
            nameLabel.ShadowPosition = new Vector2(0.5f, 0.5f);
            nameLabel.TextScale = 0.70f;
            // DFU TextLabel: -1 = unlimited. 0 truncates every name to "" (empty combat HUD).
            nameLabel.MaxCharacters = -1;
            contentPanel.Components.Add(nameLabel);

            // Row 1 — numerical HP, placed against the right edge by LayoutRightAligned once its text is known.
            hpLabel.HorizontalAlignment = HorizontalAlignment.None;
            hpLabel.TextColor = new Color(1f, 1f, 1f, 0.95f);
            hpLabel.ShadowColor = new Color(0, 0, 0, 0.85f);
            hpLabel.ShadowPosition = new Vector2(0.4f, 0.4f);
            hpLabel.TextScale = 0.70f;
            contentPanel.Components.Add(hpLabel);

            // Row 2 — full-width slim red HP track + fill (completely below Row 1)
            barTrack.Position = new Vector2(BarX, BarY);
            barTrack.Size = new Vector2(BarWidth, BarHeight);
            barTrack.BackgroundColor = TrackColor;
            barTrack.Outline.Enabled = false;
            contentPanel.Components.Add(barTrack);

            barFill.Position = new Vector2(BarX + FillInset, BarY + FillInset);
            barFill.Size = new Vector2(BarWidth - FillInset * 2f, BarHeight - FillInset * 2f);
            barFill.BackgroundColor = FillColor;
            contentPanel.Components.Add(barFill);

            contentPanel.Enabled = false;
        }

        /// <summary>
        /// Ends a single-line label at <paramref name="right"/>, shrinking it if it is wider than the slot.
        /// TextLabel's own Right alignment is a no-op for unwrapped text, so the label has to be positioned.
        /// </summary>
        public static void LayoutRightAligned(TextLabel label, float right, float y, float maxWidth, float baseScale)
        {
            label.TextScale = baseScale;
            label.RefreshLayout();
            float textW = label.TextWidth > 0.01f ? label.TextWidth : label.Size.x;
            if (textW > maxWidth && maxWidth > 0.01f)
            {
                label.TextScale = baseScale * maxWidth / textW;
                label.RefreshLayout();
                textW = label.TextWidth > 0.01f ? label.TextWidth : maxWidth;
            }
            label.Position = new Vector2(right - textW, y);
        }

        public void NotifyDamaged(DaggerfallEntityBehaviour enemy)
        {
            if (enemy == null || enemy.Entity == null || enemy.Entity.CurrentHealth <= 0)
                return;
            currentTarget = enemy;
            lingerUntil = Time.unscaledTime + LingerSeconds;
            visible = true;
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

            bool hideForCursor = GameManager.Instance.PlayerMouseLook != null
                && GameManager.Instance.PlayerMouseLook.cursorActive
                && AndroidXboxGamepadAdapter.IsTouchMode;
            if (hideForCursor)
            {
                SetContentVisible(false);
                return;
            }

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

            // Full name — no ellipses. When HP digits are hidden, let the name use the full width.
            nameLabel.Text = name ?? string.Empty;
            nameLabel.TextScale = 0.70f;

            // Exact cur/max is earned at Bestiary Tier 1+ (vitals). Below that: name + bar only.
            bool showExactHp = false;
            if (enemy != null)
            {
                MobileTypes mobileType = (MobileTypes)enemy.MobileEnemy.ID;
                showExactHp = BestiaryStore.GetCombatIntelTier(mobileType)
                    >= BestiaryStore.CombatIntelTier.Tier1;
            }

            if (showExactHp)
            {
                hpLabel.Enabled = true;
                hpLabel.Text = string.Format("{0}/{1}", cur, max);
                LayoutRightAligned(hpLabel, PanelWidth - EdgePad, 2f, HpSlotWidth, 0.70f);
                nameLabel.Size = new Vector2(PanelWidth - HpSlotWidth - EdgePad * 2f, 8f);
            }
            else
            {
                hpLabel.Enabled = false;
                hpLabel.Text = string.Empty;
                nameLabel.Size = new Vector2(PanelWidth - EdgePad * 2f, 8f);
            }

            // Gently scale down only if an unusually long name still exceeds the slot.
            float nameBudget = nameLabel.Size.x;
            if (nameBudget > 4f && !string.IsNullOrEmpty(nameLabel.Text))
            {
                nameLabel.TextScale = 0.70f;
                if (nameLabel.TextWidth > nameBudget)
                {
                    float fit = 0.70f * (nameBudget / Mathf.Max(1f, nameLabel.TextWidth));
                    nameLabel.TextScale = Mathf.Clamp(fit, 0.52f, 0.70f);
                }
            }

            float fillW = Mathf.Max(1f, (BarWidth - FillInset * 2f) * pct);
            barFill.Size = new Vector2(fillW, BarHeight - FillInset * 2f);
        }
    }
}
