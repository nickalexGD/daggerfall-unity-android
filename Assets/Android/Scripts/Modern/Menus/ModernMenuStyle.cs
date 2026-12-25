// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>Shared charcoal/gold visual tokens for modern Android menus (Z Fold 8 friendly).</summary>
    public static class ModernMenuStyle
    {
        public static readonly Color CardBg = new Color(16f / 255f, 18f / 255f, 24f / 255f, 0.94f);
        public static readonly Color SidebarBg = new Color(18f / 255f, 20f / 255f, 27f / 255f, 0.92f);
        public static readonly Color Gold = new Color(0xC9 / 255f, 0xA4 / 255f, 0x5C / 255f, 1f);
        public static readonly Color GoldSoft = new Color(0.98f, 0.9f, 0.55f, 1f);
        public static readonly Color FocusGold = new Color(1f, 0.82f, 0.28f, 0.95f);
        public static readonly Color FocusFill = new Color(0.85f, 0.65f, 0.15f, 0.28f);
        public static readonly Color BodyText = new Color(0.88f, 0.9f, 0.92f, 1f);
        public static readonly Color MutedText = new Color(0.65f, 0.7f, 0.75f, 1f);
        public static readonly Color MagickaPill = new Color(0.35f, 0.55f, 0.95f, 0.9f);
        public static readonly Color Better = new Color(0.4f, 0.9f, 0.45f, 1f);
        public static readonly Color Worse = new Color(0.95f, 0.4f, 0.4f, 1f);
        public static readonly Color Equal = new Color(0.75f, 0.78f, 0.8f, 1f);
        public static readonly Color Crimson = new Color(0.9f, 0.25f, 0.28f, 1f);
        public static readonly Color PromptBg = new Color(0.02f, 0.03f, 0.06f, 0.88f);
        public static readonly Color HpBar = new Color(0.78f, 0.18f, 0.2f, 0.96f);       // rich red — Health
        public static readonly Color MpBar = new Color(0.28f, 0.48f, 0.92f, 0.96f);       // blue — Magicka
        public static readonly Color FatigueBar = new Color(0.28f, 0.72f, 0.38f, 0.96f);  // green — Stamina
        public static readonly Color StaminaBar = FatigueBar;
        public static readonly Color BarTrack = new Color(0.08f, 0.09f, 0.12f, 0.95f);
        public static readonly Color AutoPill = new Color(0.35f, 0.55f, 0.85f, 0.9f);
        public static readonly Color ManualPill = new Color(0.55f, 0.7f, 0.4f, 0.9f);

        // Fold 8 readability defaults — larger than classic 0.7 body text
        public const float TitleScale = 0.95f;
        public const float BodyScale = 0.85f;
        public const float MutedScale = 0.72f;
        public const float ButtonScale = 0.8f;

        public static Panel MakeCard(Vector2 size, bool centered = true)
        {
            var panel = new Panel
            {
                Size = size,
                BackgroundColor = CardBg,
            };
            if (centered)
            {
                panel.HorizontalAlignment = HorizontalAlignment.Center;
                panel.VerticalAlignment = VerticalAlignment.Middle;
            }
            panel.Outline.Enabled = true;
            panel.Outline.Color = Gold;
            return panel;
        }

        public static TextLabel Label(Panel parent, Vector2 pos, string text, Color color, float scale = BodyScale)
        {
            TextLabel label = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, pos, text, parent);
            label.TextColor = color;
            label.ShadowColor = Color.clear;
            label.TextScale = scale;
            return label;
        }

        public static Button MakeButton(Panel parent, Rect rect, string text, Color bg)
        {
            Button button = DaggerfallUI.AddButton(rect, parent);
            button.BackgroundColor = bg;
            button.Outline.Enabled = true;
            button.Outline.Color = Gold;
            button.Label.Text = text;
            button.Label.TextColor = GoldSoft;
            button.Label.ShadowColor = Color.clear;
            button.Label.TextScale = ButtonScale;
            return button;
        }

        /// <summary>Compact charcoal/gold action button (touch parity chrome).</summary>
        public static Button MakeCompactButton(Panel parent, Rect rect, string text, float textScale = 0.55f)
        {
            Button button = MakeButton(parent, rect, text, new Color(0.12f, 0.14f, 0.18f, 0.95f));
            button.Label.TextScale = textScale;
            return button;
        }

        /// <summary>Top-right X Close / Back hit target for modern overlays (ASCII for DFU bitmap fonts).</summary>
        public static Button MakeCloseButton(Panel parent, float cardWidth, string label = "X Close")
        {
            float btnW = label != null && label.Length <= 2 ? 16f : 46f;
            Button button = MakeCompactButton(parent, new Rect(cardWidth - btnW - 4f, 3f, btnW, 12f), label, 0.55f);
            button.BackgroundColor = new Color(0.22f, 0.1f, 0.1f, 0.95f);
            return button;
        }

        /// <summary>Small ▲ / ▼ scroll chip. Caller wires OnMouseClick and Enabled/dimming.</summary>
        public static Button MakeScrollButton(Panel parent, Rect rect, string glyph)
        {
            Button button = MakeCompactButton(parent, rect, glyph, 0.6f);
            button.BackgroundColor = new Color(0.1f, 0.12f, 0.16f, 0.95f);
            return button;
        }

        public static void SetButtonDimmed(Button button, bool dimmed)
        {
            if (button == null)
                return;
            button.Enabled = !dimmed;
            if (!dimmed)
            {
                button.BackgroundColor = new Color(0.12f, 0.14f, 0.18f, 0.95f);
                button.Label.TextColor = GoldSoft;
            }
        }

        public static string FormatRange(int offset, int visible, int total)
        {
            if (total <= 0)
                return string.Empty;
            int start = Mathf.Clamp(offset + 1, 1, total);
            int end = Mathf.Clamp(offset + visible, 1, total);
            return string.Format("{0}–{1} of {2}", start, end, total);
        }

        public static void DrawBar(Panel track, Panel fill, float ratio)
        {
            if (track == null || fill == null)
                return;
            ratio = Mathf.Clamp01(ratio);
            fill.Size = new Vector2(track.Size.x * ratio, track.Size.y);
        }

        public static string GamepadPrompt(string gamepad, string touch)
        {
            if (AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity)
                return touch;
            return gamepad;
        }

        public static void ConsumeA()
        {
            AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxA);
        }

        public static void ConsumeBAndBack()
        {
            AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxB);
            if (InputManager.Instance != null)
                InputManager.Instance.ConsumeBackButton();
        }

        public static void ConsumeX()
        {
            AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxX);
        }

        public static void ConsumeY()
        {
            AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxY);
        }
    }
}
