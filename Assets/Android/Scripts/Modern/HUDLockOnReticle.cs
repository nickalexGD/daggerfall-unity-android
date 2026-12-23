// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Subtle lock-on bracket drawn near screen center when SoftLockOn is active.
    /// </summary>
    public class HUDLockOnReticle : Panel
    {
        readonly TextLabel bracket = new TextLabel();

        public HUDLockOnReticle()
        {
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.Middle;
            Size = new Vector2(40, 20);
            BackgroundColor = Color.clear;

            bracket.HorizontalAlignment = HorizontalAlignment.Center;
            bracket.Position = new Vector2(0, 4);
            bracket.Size = new Vector2(40, 16);
            bracket.TextScale = 1.1f;
            bracket.TextColor = new Color(0.95f, 0.85f, 0.45f, 0.85f);
            bracket.ShadowColor = new Color(0, 0, 0, 0.6f);
            bracket.ShadowPosition = new Vector2(0.5f, 0.5f);
            bracket.Text = "[  ]";
            Components.Add(bracket);

            Enabled = false;
        }

        public override void Update()
        {
            base.Update();
            Enabled = SoftLockOnController.IsLocked
                && DaggerfallUnity.Settings != null
                && DaggerfallUnity.Settings.EnableSoftLockOn
                && !GameManager.IsGamePaused;
        }
    }
}
