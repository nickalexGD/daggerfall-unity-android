// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Compact Restoration Flask readout beside the vitals bars: bottle fill, charges and the
    /// D-Pad glyph. Tapping it drinks, so touch players have the same access as the pad.
    /// Parented to the HUD's ParentPanel like HUDVitals, so layout is in screen pixels using Scale.
    /// </summary>
    public class HUDRestorationFlask : Panel
    {
        // Native units. Height stays above the active-spell icon row, which starts at y=16.
        const float PillHeight = 12f;
        const float PadX = 3f;
        const float LabelX = 13f;
        const float GlyphGap = 4f;
        const float ChargeTextScale = 0.8f;
        const float GlyphTextScale = 0.62f;

        static readonly Color PillColor = new Color(0.03f, 0.04f, 0.07f, 0.62f);
        static readonly Color PillBorder = new Color(0.79f, 0.64f, 0.36f, 0.65f);
        static readonly Color GlassColor = new Color(0.75f, 0.82f, 0.88f, 0.35f);
        static readonly Color LiquidColor = new Color(0.86f, 0.16f, 0.14f, 0.95f);
        static readonly Color ChargeColor = new Color(1f, 0.92f, 0.70f, 1f);
        static readonly Color EmptyColor = new Color(0.62f, 0.60f, 0.58f, 0.9f);
        static readonly Color GlyphColor = new Color(0.72f, 0.77f, 0.82f, 0.9f);

        readonly Panel neck = new Panel();
        readonly Panel body = new Panel();
        readonly Panel liquid = new Panel();
        readonly TextLabel chargeLabel = new TextLabel();
        readonly TextLabel glyphLabel = new TextLabel();

        static HUDRestorationFlask instance;

        public HUDRestorationFlask()
        {
            instance = this;
            BackgroundColor = PillColor;
            Outline.Enabled = true;
            Outline.Color = PillBorder;

            neck.BackgroundColor = GlassColor;
            body.BackgroundColor = GlassColor;
            liquid.BackgroundColor = LiquidColor;
            Components.Add(neck);
            Components.Add(body);
            Components.Add(liquid);

            SetupLabel(chargeLabel);
            SetupLabel(glyphLabel);
            glyphLabel.TextColor = GlyphColor;

            OnMouseClick += Flask_OnMouseClick;
        }

        void SetupLabel(TextLabel label)
        {
            label.HorizontalAlignment = HorizontalAlignment.None;
            label.ShadowPosition = Vector2.zero;
            label.ShadowColor = Color.clear;
            Components.Add(label);
        }

        /// <summary>
        /// True when a screen point (origin bottom-left) is on the visible widget. Lets the touch
        /// look area ignore a flask tap instead of also activating the centre object.
        /// </summary>
        public static bool ContainsScreenPoint(Vector2 point)
        {
            return instance != null && instance.Enabled
                && instance.Rectangle.Contains(new Vector2(point.x, AScreen.height - point.y));
        }

        /// <summary>Place beside the vitals bars, or in the free top-left corner without them.</summary>
        /// <param name="vitalsShown">False while the large HUD replaces the bars.</param>
        /// <param name="iconWidth">Width in pixels of an interaction icon already beside the bars.</param>
        public void UpdateLayout(bool vitalsShown, float iconWidth)
        {
            const float border = HUDVitals.borderSize;
            float x = border;
            bool top = true;
            if (vitalsShown)
            {
                x = HUDVitals.nativeBarWidth * 5 * Scale.x + border * 2f;
                if (iconWidth > 0f)
                    x += iconWidth + border;
                top = DaggerfallUnity.Settings.HUDGoesOnTop;
            }

            LayoutContents();
            float y = top ? border : AScreen.height - border - Size.y;
            Position = new Vector2(x, y);
        }

        void LayoutContents()
        {
            int charges = RestorationFlaskStore.Charges;
            int max = RestorationFlaskStore.MaxCharges;

            chargeLabel.TextScale = ChargeTextScale * Scale.x;
            chargeLabel.Text = charges + "/" + max;
            chargeLabel.TextColor = charges > 0 ? ChargeColor : EmptyColor;

            bool restReady = RestorationFlaskController.Instance != null
                && RestorationFlaskController.Instance.IsRestHoldReady;
            glyphLabel.TextScale = GlyphTextScale * Scale.x;
            // Short glyph keeps the flask pill from widening into vitals / interaction icons.
            glyphLabel.Text = restReady
                ? "Rest"
                : (AndroidXboxGamepadAdapter.IsGamepadMode ? "[" + XboxButtonNames.DPadDown + "]" : "Tap");

            float height = PillHeight * Scale.y;
            float labelX = LabelX * Scale.x;
            float glyphX = labelX + chargeLabel.TextWidth + GlyphGap * Scale.x;
            float width = glyphX + glyphLabel.TextWidth + PadX * Scale.x;
            // Cap extreme widths; stack the glyph under charges when the pill would otherwise spill.
            float maxW = 90f * Scale.x;
            if (width > maxW && glyphLabel.TextWidth > 8f)
            {
                glyphX = labelX;
                float stackedH = height + glyphLabel.TextHeight + 2f * Scale.y;
                Size = new Vector2(
                    Mathf.Max(chargeLabel.TextWidth, glyphLabel.TextWidth) + labelX + PadX * Scale.x,
                    stackedH);
                chargeLabel.Position = new Vector2(labelX, 1f * Scale.y);
                glyphLabel.Position = new Vector2(glyphX, chargeLabel.Position.y + chargeLabel.TextHeight + 1f * Scale.y);
            }
            else
            {
                Size = new Vector2(width, height);
                float th = chargeLabel.TextHeight;
                chargeLabel.Position = new Vector2(labelX, (height - th) * 0.5f - th * 0.12f);
                float gh = glyphLabel.TextHeight;
                glyphLabel.Position = new Vector2(glyphX, (height - gh) * 0.5f - gh * 0.12f);
            }

            const float bodyX = PadX, bodyY = 4f, bodyW = 7f, bodyH = 6.5f;
            Place(neck, bodyX + 2.25f, 1.5f, 2.5f, 2.5f);
            Place(body, bodyX, bodyY, bodyW, bodyH);
            float fill = max > 0 ? Mathf.Clamp01(charges / (float)max) : 0f;
            liquid.Enabled = fill > 0f;
            Place(liquid, bodyX, bodyY + bodyH * (1f - fill), bodyW, bodyH * fill);
        }

        void Place(Panel panel, float x, float y, float width, float height)
        {
            panel.Position = new Vector2(x * Scale.x, y * Scale.y);
            panel.Size = new Vector2(width * Scale.x, height * Scale.y);
        }

        void Flask_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            // Pad A also synthesizes left clicks at the hidden cursor; only accept a real pointer.
            if (Input.touchCount == 0 && !Input.GetMouseButton(0))
                return;
            if (RestorationFlaskController.Instance != null)
                RestorationFlaskController.Instance.TryDrink();
        }
    }
}
