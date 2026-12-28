// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Crosshair-adjacent prompt like "[A] Talk" for contextual interact.
    /// Outer panel stays Enabled so Update() always runs; visibility is toggled on children.
    /// </summary>
    public class HUDContextPrompt : Panel
    {
        readonly Panel contentPanel = new Panel();
        readonly TextLabel label = new TextLabel();
        string pendingText = string.Empty;

        public HUDContextPrompt()
        {
            // Outer panel must stay Enabled — Panel.Update skips disabled children.
            Enabled = true;
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.None;
            Position = new Vector2(0, 114f);
            Size = new Vector2(320f, 18f);
            BackgroundColor = Color.clear;

            contentPanel.Position = Vector2.zero;
            contentPanel.Size = Size;
            contentPanel.BackgroundColor = Color.clear;
            Components.Add(contentPanel);

            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.TextColor = new Color(0.95f, 0.95f, 0.85f, 0.95f);
            label.ShadowColor = new Color(0, 0, 0, 0.85f);
            label.ShadowPosition = new Vector2(0.8f, 0.8f);
            label.TextScale = 1.0f;
            label.Size = Size;
            contentPanel.Components.Add(label);

            contentPanel.Enabled = false;
        }

        public void SetPrompt(string text)
        {
            pendingText = text ?? string.Empty;
        }

        void SetContentVisible(bool show)
        {
            contentPanel.Enabled = show;
        }

        public override void Update()
        {
            base.Update();

            // Show whenever a pad is connected OR we are in gamepad mode — a stray touch
            // must not permanently hide the prompt while a controller is still in use.
            bool gamepadReady = AndroidXboxGamepadAdapter.IsGamepadConnected
                || AndroidXboxGamepadAdapter.IsGamepadMode;
            if (!gamepadReady)
            {
                SetContentVisible(false);
                return;
            }

            // Only hide for the virtual cursor when genuinely in touch mode
            if (GameManager.Instance != null && GameManager.Instance.PlayerMouseLook != null
                && GameManager.Instance.PlayerMouseLook.cursorActive
                && AndroidXboxGamepadAdapter.IsTouchMode)
            {
                SetContentVisible(false);
                return;
            }

            if (string.IsNullOrEmpty(pendingText)
                || DaggerfallUnity.Settings == null
                || !DaggerfallUnity.Settings.ContextualInteract)
            {
                SetContentVisible(false);
                return;
            }

            // Quick-Loot overlay already owns loot actions — hide redundant "[A] Loot" crosshair prompt.
            if (HUDQuickLoot.IsVisible)
            {
                SetContentVisible(false);
                return;
            }

            SetContentVisible(true);
            label.Text = pendingText;
            // Slightly below native 320x200 center (100) so it sits under the crosshair.
            Position = new Vector2(0, 114f);
            Size = new Vector2(320f, 18f);
            contentPanel.Size = Size;
            label.Size = Size;
            label.TextScale = 1.0f;
        }
    }
}
