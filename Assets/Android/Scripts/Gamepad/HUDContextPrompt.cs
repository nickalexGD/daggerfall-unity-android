// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Crosshair-adjacent prompt like "[A] Talk" for contextual interact.
    /// </summary>
    public class HUDContextPrompt : Panel
    {
        readonly TextLabel label = new TextLabel();
        string pendingText = string.Empty;

        public HUDContextPrompt()
        {
            // Panel (not BaseScreenComponent) owns Components for child labels — same pattern as HUDVitals
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.None;
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.TextColor = new Color(0.95f, 0.95f, 0.85f, 0.95f);
            label.ShadowColor = new Color(0, 0, 0, 0.85f);
            label.ShadowPosition = new Vector2(0.8f, 0.8f);
            label.TextScale = 1.0f;
            Components.Add(label);
            Enabled = false;
        }

        public void SetPrompt(string text)
        {
            pendingText = text ?? string.Empty;
        }

        public override void Update()
        {
            base.Update();

            if (!AndroidXboxGamepadAdapter.IsGamepadMode)
            {
                Enabled = false;
                return;
            }

            if (GameManager.Instance != null && GameManager.Instance.PlayerMouseLook != null
                && GameManager.Instance.PlayerMouseLook.cursorActive)
            {
                Enabled = false;
                return;
            }

            if (string.IsNullOrEmpty(pendingText) || !DaggerfallUnity.Settings.ContextualInteract)
            {
                Enabled = false;
                return;
            }

            Enabled = true;
            label.Text = pendingText;
            // Slightly below native 320x200 center (100) so it sits under the crosshair.
            Position = new Vector2(0, 114f);
            Size = new Vector2(320f, 18f);
            label.Size = Size;
            label.TextScale = 1.0f;
        }
    }
}
