// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Subtle HUD readout of the currently equipped (quick-cast) spell name and magicka cost.
    /// </summary>
    public class HUDEquippedSpell : Panel
    {
        readonly TextLabel label = new TextLabel();

        // Classic large HUD art height in native units (MAIN00I0.IMG).
        const float LargeHudNativeHeight = 46f;
        const float LabelHeight = 14f;

        public HUDEquippedSpell()
        {
            // Panel (not BaseScreenComponent) owns Components for child labels — same pattern as HUDVitals
            HorizontalAlignment = HorizontalAlignment.None;
            VerticalAlignment = VerticalAlignment.None;
            label.HorizontalAlignment = HorizontalAlignment.None;
            label.Position = Vector2.zero;
            label.TextColor = new Color(0.85f, 0.9f, 1f, 0.85f);
            label.ShadowColor = new Color(0, 0, 0, 0.6f);
            label.ShadowPosition = new Vector2(0.5f, 0.5f);
            label.TextScale = 0.85f;
            Components.Add(label);
        }

        public override void Update()
        {
            base.Update();

            EntityEffectManager mgr = GameManager.Instance != null ? GameManager.Instance.PlayerEffectManager : null;
            if (mgr == null || GameManager.Instance.PlayerEntity == null)
            {
                Enabled = false;
                return;
            }

            EffectBundleSettings settings;
            if (!mgr.TryGetEquippedSpellSettings(out settings) || string.IsNullOrEmpty(settings.Name))
            {
                Enabled = false;
                return;
            }

            Enabled = true;
            (int _, int cost) = FormulaHelper.CalculateTotalEffectCosts(settings.Effects, settings.TargetType, null, settings.MinimumCastingCost);
            label.Text = string.Format("{0}  ·  {1}", settings.Name, cost);

            // 10-unit left margin, tucked near the bottom; when large HUD is docked, sit just above it.
            float y = 182f;
            if (DaggerfallUnity.Settings.LargeHUD && DaggerfallUnity.Settings.LargeHUDDocked
                && DaggerfallUI.Instance != null && DaggerfallUI.Instance.DaggerfallHUD != null)
            {
                y = NativeScreenHeight - LargeHudNativeHeight - LabelHeight;
            }

            Position = new Vector2(10f, y);
            float textW = label.TextWidth > 0 ? label.TextWidth : 120f;
            float textH = label.TextHeight > 0 ? label.TextHeight : LabelHeight;
            Size = new Vector2(textW + 2f, Mathf.Max(LabelHeight, textH + 2f));
            label.Position = Vector2.zero;
        }

        float NativeScreenHeight
        {
            get { return 200f; }
        }
    }
}
