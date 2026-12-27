// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity
// Original Author: Gavin Clayton (interkarma@dfworkshop.net)
// Contributors:    
// 
// Notes:
//

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect.Arena2;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Popup text for notifications, etc.
    /// Fixed bottom-left stack — max 3 visible, fade/remove after ~4s, no upward scroll drift.
    /// </summary>
    public class PopupText : Panel
    {
        const float textSpacing = 2f;
        const float minLineHeight = 8f;
        const float lifetimeSeconds = 4.0f;
        const int maxRows = 3;

        /// <summary>Left-side x in native 320x200 HUD space.</summary>
        const float LeftX = 6f;
        /// <summary>Pinned bottom of the toast stack in native 320x200 space.</summary>
        const float BottomY = 168f;
        /// <summary>Max native width so lines stay left of the center crosshair.</summary>
        const int LineMaxWidth = 115;
        const float LineTextScale = 0.72f;

        /// <summary>Raised for every new HUD popup line (playtest telemetry hook).</summary>
        public static event System.Action<string> OnTextAdded;

        struct Row
        {
            public TextLabel Label;
            public float ExpiresAt;
        }

        readonly List<Row> textRows = new List<Row>(maxRows + 2);

        public PopupText()
            : base()
        {
        }

        public override void Update()
        {
            base.Update();

            float now = Time.unscaledTime;
            for (int i = textRows.Count - 1; i >= 0; i--)
            {
                if (now >= textRows[i].ExpiresAt)
                    textRows.RemoveAt(i);
            }
        }

        public override void Draw()
        {
            base.Draw();

            if (textRows.Count == 0)
                return;

            // Fixed bottom-left stack: newest nearest the bottom anchor, older above — no scroll offset.
            float totalH = 0f;
            for (int i = 0; i < textRows.Count; i++)
            {
                TextLabel label = textRows[i].Label;
                if (label != null)
                    totalH += Mathf.Max(label.TextHeight, minLineHeight) + textSpacing;
            }

            float y = BottomY - totalH;
            if (y < 4f)
                y = 4f;

            float now = Time.unscaledTime;
            for (int i = 0; i < textRows.Count; i++)
            {
                TextLabel label = textRows[i].Label;
                if (label == null)
                    continue;

                float remaining = textRows[i].ExpiresAt - now;
                float alpha = remaining < 0.6f ? Mathf.Clamp01(remaining / 0.6f) : 1f;
                Color c = label.TextColor;
                c.a = alpha;
                label.TextColor = c;

                label.Position = new Vector2(LeftX, y);
                label.Draw();
                float lineH = Mathf.Max(label.TextHeight, minLineHeight);
                y += lineH + textSpacing;
            }
        }

        /// <summary>
        /// Adds text with custom delay.
        /// Identical active messages refresh their timer instead of stacking a duplicate on the same line.
        /// </summary>
        public void AddText(string text, float delayInSeconds = lifetimeSeconds)
        {
            if (string.IsNullOrEmpty(text))
                return;

            float life = Mathf.Max(1.5f, delayInSeconds);

            for (int i = 0; i < textRows.Count; i++)
            {
                if (textRows[i].Label != null && textRows[i].Label.Text == text)
                {
                    Row refreshed = textRows[i];
                    refreshed.ExpiresAt = Time.unscaledTime + life;
                    textRows[i] = refreshed;
                    return;
                }
            }

            TextLabel label = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, Vector2.zero, text);
            label.HorizontalAlignment = HorizontalAlignment.None;
            label.TextScale = LineTextScale;
            label.MaxWidth = LineMaxWidth;
            label.WrapText = true;
            label.WrapWords = true;
            label.Parent = Parent;
            textRows.Add(new Row
            {
                Label = label,
                ExpiresAt = Time.unscaledTime + life
            });

            while (textRows.Count > maxRows)
                textRows.RemoveAt(0);

            GameManager.Instance.PlayerEntity.Notebook.AddMessage(text);
            if (OnTextAdded != null)
                OnTextAdded(text);
        }

        /// <summary>
        /// Add text from tokens with a custom delay.
        /// </summary>
        public void AddText(TextFile.Token[] tokens, float delayInSeconds)
        {
            string[] lines = TextFile.GetTokenLines(tokens);
            if (lines != null && lines.Length > 0)
            {
                foreach (string line in lines)
                {
                    AddText(line, delayInSeconds);
                }
            }
        }
    }
}
