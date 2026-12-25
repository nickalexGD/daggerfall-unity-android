// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// 8-slice radial quick-slot overlay (NativePanel space).
    /// </summary>
    public class HUDRadialWheel : Panel
    {
        readonly Panel[] slices = new Panel[RadialWheelController.SlotCount];
        readonly TextLabel[] labels = new TextLabel[RadialWheelController.SlotCount];
        readonly TextLabel hintLabel = new TextLabel();
        readonly Panel centerDot = new Panel();

        static readonly Color SliceIdle = new Color(0.05f, 0.06f, 0.09f, 0.72f);
        static readonly Color SliceSelected = new Color(0.55f, 0.42f, 0.18f, 0.88f);

        public HUDRadialWheel()
        {
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.Middle;
            Size = new Vector2(200, 140);
            BackgroundColor = Color.clear;

            centerDot.Size = new Vector2(8, 8);
            centerDot.Position = new Vector2(96, 66);
            centerDot.BackgroundColor = new Color(1f, 0.95f, 0.8f, 0.85f);
            Components.Add(centerDot);

            for (int i = 0; i < RadialWheelController.SlotCount; i++)
            {
                float ang = (i / (float)RadialWheelController.SlotCount) * Mathf.PI * 2f;
                // 0 = top
                float x = 100f + Mathf.Sin(ang) * 62f - 28f;
                float y = 70f - Mathf.Cos(ang) * 48f - 10f;

                slices[i] = new Panel();
                slices[i].Position = new Vector2(x, y);
                slices[i].Size = new Vector2(56, 20);
                slices[i].BackgroundColor = SliceIdle;
                Components.Add(slices[i]);

                labels[i] = new TextLabel();
                labels[i].Position = new Vector2(1, 5);
                labels[i].Size = new Vector2(54, 12);
                labels[i].HorizontalAlignment = HorizontalAlignment.Center;
                labels[i].TextScale = 0.65f;
                labels[i].TextColor = new Color(0.95f, 0.93f, 0.88f);
                labels[i].ShadowColor = new Color(0, 0, 0, 0.7f);
                labels[i].ShadowPosition = new Vector2(0.4f, 0.4f);
                slices[i].Components.Add(labels[i]);
            }

            hintLabel.Position = new Vector2(0, 128);
            hintLabel.Size = new Vector2(200, 10);
            hintLabel.HorizontalAlignment = HorizontalAlignment.Center;
            hintLabel.TextScale = 0.7f;
            hintLabel.TextColor = new Color(0.75f, 0.8f, 0.85f);
            hintLabel.ShadowColor = Color.clear;
            hintLabel.Text = "Hold [Select]  ·  Stick select  ·  Release to use";
            Components.Add(hintLabel);

            Enabled = false;
        }

        public override void Update()
        {
            base.Update();

            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableRadialWheel
                || !RadialWheelController.IsOpen)
            {
                Enabled = false;
                return;
            }

            Enabled = true;
            var slots = RadialWheelController.Slots;
            int sel = RadialWheelController.SelectedIndex;
            for (int i = 0; i < RadialWheelController.SlotCount; i++)
            {
                slices[i].BackgroundColor = (i == sel) ? SliceSelected : SliceIdle;
                string text = (slots != null && i < slots.Length && slots[i].Kind != RadialSlotKind.Empty)
                    ? Truncate(slots[i].Label, 12)
                    : "—";
                labels[i].Text = text;
            }
        }

        static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s))
                return "—";
            return s.Length <= max ? s : s.Substring(0, max - 1) + "…";
        }
    }
}
