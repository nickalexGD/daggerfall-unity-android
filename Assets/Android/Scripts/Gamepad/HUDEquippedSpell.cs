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

        public HUDEquippedSpell()
        {
            // Panel (not BaseScreenComponent) owns Components for child labels — same pattern as HUDVitals
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.None;
            label.HorizontalAlignment = HorizontalAlignment.Center;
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

            // Sit just above the bottom vitals / compass area
            float y = NativeScreenHeight * 0.78f;
            if (DaggerfallUnity.Settings.LargeHUD && DaggerfallUnity.Settings.LargeHUDDocked
                && DaggerfallUI.Instance.DaggerfallHUD != null)
            {
                y = NativeScreenHeight * 0.62f;
            }
            Position = new Vector2(0, y);
            Size = new Vector2(NativeScreenWidth, 16);
            label.Size = Size;
        }

        float NativeScreenWidth
        {
            get { return 320f; }
        }

        float NativeScreenHeight
        {
            get { return 200f; }
        }
    }
}
