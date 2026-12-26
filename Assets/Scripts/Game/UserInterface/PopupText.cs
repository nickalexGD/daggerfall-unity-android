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

using System.Diagnostics;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect.Arena2;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Popup text for notifications, etc.
    /// </summary>
    public class PopupText : Panel
    {
        const float textSpacing = 2f;
        const float minLineHeight = 10f;

        const float popDelay = 1.0f;
        const int maxRows = 7;

        const float rubberbandFactor = 0.8f;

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

            // Draw text with guaranteed vertical spacing so rows never overlap
            int count = 0;
            float y = 4f + ComputeTopHudClearance();
            if (textRows.Count > 0 && timer < 0)
                y += (Mathf.Max(textRows.First.Value.TextHeight, minLineHeight) + textSpacing) * timer / popDelay;
            int maxCount = (textRows.Count > maxRows) ? maxRows : textRows.Count;
            IEnumerator enumerator = textRows.GetEnumerator();
            while (enumerator.MoveNext())
            {
                TextLabel label = enumerator.Current as TextLabel;
                if (label != null)
                {
                    label.Position = new Vector2(0, y);
                    label.Draw();
                    float lineH = Mathf.Max(label.TextHeight, minLineHeight);
                    y += lineH + textSpacing;
                }
                if (++count >= maxCount)
                    break;
            }
        }

        /// <summary>
        /// Shift popup lines below the compass bar, dungeon entrance banner, and target HP
        /// so yellow HUD text never overlaps those top-center elements.
        /// </summary>
        static float ComputeTopHudClearance()
        {
            float clearance = 0f;
            try
            {
                if (DaggerfallUI.Instance == null || DaggerfallUI.Instance.DaggerfallHUD == null)
                    return 0f;

                var hud = DaggerfallUI.Instance.DaggerfallHUD;
                if (hud.CompassBar != null && hud.CompassBar.IsShowing)
                    clearance = Mathf.Max(clearance, hud.CompassBar.Position.y + hud.CompassBar.Size.y + 2f);

                if (DaggerfallUnity.Settings != null && DaggerfallUnity.Settings.HUDGoesOnTop
                    && hud.HUDCompass != null && hud.HUDCompass.Enabled)
                    clearance = Mathf.Max(clearance, hud.HUDCompass.Size.y + 2f);

                if (hud.TargetHealthBar != null && hud.TargetHealthBar.IsShowing)
                    clearance = Mathf.Max(clearance, hud.TargetHealthBar.Position.y + hud.TargetHealthBar.Size.y + 3f);

                if (hud.BossHealthBanner != null && hud.BossHealthBanner.IsShowing)
                    clearance = Mathf.Max(clearance, hud.BossHealthBanner.Position.y + hud.BossHealthBanner.Size.y + 3f);

                if (IsDungeonEntranceBannerVisible())
                {
                    float bannerBottom = clearance + 28f;
                    if (DaggerfallUnity.Settings != null && DaggerfallUnity.Settings.EnableCompassBar)
                        bannerBottom = Mathf.Max(bannerBottom, 46f);
                    else
                        bannerBottom = Mathf.Max(bannerBottom, 32f);
                    clearance = Mathf.Max(clearance, bannerBottom);
                }
            }
            catch
            {
                return clearance;
            }
            return clearance;
        }

        static bool IsDungeonEntranceBannerVisible()
        {
            DaggerfallWorkshop.Game.DungeonEntranceScrollBanner banner = DaggerfallWorkshop.Game.DungeonEntranceScrollBanner.Instance;
            if (banner == null)
                return false;

            System.Reflection.FieldInfo alphaField = typeof(DaggerfallWorkshop.Game.DungeonEntranceScrollBanner).GetField(
                "alpha", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (alphaField == null)
                return false;
            object raw = alphaField.GetValue(banner);
            if (raw is float)
                return (float)raw > 0.05f;
            return false;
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
            label.HorizontalAlignment = HorizontalAlignment.Center;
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
