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
    /// Left-side compact stack — clears top HUD, crosshair, and right-side touch buttons.
    /// </summary>
    public class PopupText : Panel
    {
        const float textSpacing = 2f;
        const float minLineHeight = 8f;

        const float popDelay = 1.0f;
        const int maxRows = 7;

        const float rubberbandFactor = 0.8f;

        /// <summary>Left-side x in native 320x200 HUD space.</summary>
        const float LeftX = 6f;
        /// <summary>Start y in the open band between left touch buttons and virtual joystick.</summary>
        const float StartY = 92f;
        /// <summary>Max native width so lines stay left of the center crosshair.</summary>
        const int LineMaxWidth = 115;
        const float LineTextScale = 0.72f;

        /// <summary>Raised for every new HUD popup line (playtest telemetry hook).</summary>
        public static event System.Action<string> OnTextAdded;

        LinkedList<TextLabel> textRows = new LinkedList<TextLabel>();
        // Text scrolls away when timer becomes negative
        float timer;
        float nextPopDelay = popDelay;

        public PopupText()
            : base()
        {
        }

        public override void Update()
        {
            base.Update();

            if (textRows.Count > 0)
            {
                int rowsLate = textRows.Count - maxRows;
                if (rowsLate > 0)
                {
                    // Accelerate to keep up
                    float speedup = 1f + rubberbandFactor * rowsLate;
                    timer -= Time.deltaTime * speedup;
                }
                else
                    timer -= Time.deltaTime;

                while (timer < -popDelay)
                {
                    timer += nextPopDelay;
                    // Remove item from front of list
                    textRows.RemoveFirst();

                    // Reset pop delay to default
                    nextPopDelay = popDelay;
                }

            }
        }

        public override void Draw()
        {
            base.Draw();

            // Left-aligned compact stack — no centering, no broken top-HUD clearance offset
            int count = 0;
            float y = StartY;
            if (textRows.Count > 0 && timer < 0)
                y += (Mathf.Max(textRows.First.Value.TextHeight, minLineHeight) + textSpacing) * timer / popDelay;
            int maxCount = (textRows.Count > maxRows) ? maxRows : textRows.Count;
            IEnumerator enumerator = textRows.GetEnumerator();
            while (enumerator.MoveNext())
            {
                TextLabel label = enumerator.Current as TextLabel;
                if (label != null)
                {
                    label.Position = new Vector2(LeftX, y);
                    label.Draw();
                    float lineH = Mathf.Max(label.TextHeight, minLineHeight);
                    y += lineH + textSpacing;
                }
                if (++count >= maxCount)
                    break;
            }
        }

        /// <summary>
        /// Adds text with custom delay.
        /// Identical active messages refresh their timer instead of stacking a duplicate on the same line.
        /// </summary>
        /// <param name="text">Text to display.</param>
        /// <param name="delayInSeconds">Time in seconds before removing text.</param>
        public void AddText(string text, float delayInSeconds = popDelay)
        {
            if (string.IsNullOrEmpty(text))
                return;

            // Deduplicate: refresh timer on matching active row instead of stacking illegible overlap
            for (LinkedListNode<TextLabel> node = textRows.First; node != null; node = node.Next)
            {
                if (node.Value != null && node.Value.Text == text)
                {
                    if (textRows.Count == 1 || node == textRows.First)
                        timer = Mathf.Max(timer, delayInSeconds);
                    else
                        nextPopDelay = Mathf.Max(nextPopDelay, delayInSeconds);
                    // Move refreshed line to end so newest-looking order stays readable
                    textRows.Remove(node);
                    textRows.AddLast(node);
                    return;
                }
            }

            if (textRows.Count == 0)
                // set no-scroll delay
                timer = delayInSeconds;
            else if (timer >= 0)
                // retrigger no-scroll delay
                timer = Mathf.Max(timer, delayInSeconds);
            else
                // set next no-scroll delay
                nextPopDelay = Mathf.Max(nextPopDelay, delayInSeconds);
            TextLabel label = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, Vector2.zero, text);
            label.HorizontalAlignment = HorizontalAlignment.None;
            label.TextScale = LineTextScale;
            label.MaxWidth = LineMaxWidth;
            label.WrapText = true;
            label.WrapWords = true;
            label.Parent = Parent;
            textRows.AddLast(label);
            GameManager.Instance.PlayerEntity.Notebook.AddMessage(text);
            if (OnTextAdded != null)
                OnTextAdded(text);
        }

        /// <summary>
        /// Add text from tokens with a custom delay.
        /// </summary>
        /// <param name="tokens">Tokens. One line added per text token.</param>
        /// <param name="delayInSeconds">Delay per line.</param>
        public void AddText(TextFile.Token[] tokens, float delayInSeconds)
        {
            string[] lines = TextFile.GetTokenLines(tokens);
            if (lines != null && lines.Length > 0)
            {
                foreach(string line in lines)
                {
                    AddText(line, delayInSeconds);
                }
            }
        }
    }
}
