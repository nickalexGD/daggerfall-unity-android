// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// FIFO diegetic toast banner — never overlaps/clobbers; high-DPI gold border for Z Fold screens.
    /// </summary>
    public class ModernQuestToast : MonoBehaviour
    {
        public static ModernQuestToast Instance { get; private set; }

        struct Toast
        {
            public string Text;
            public float Duration;
        }

        readonly Queue<Toast> queue = new Queue<Toast>(12);
        Toast current;
        bool hasCurrent;
        float diesAt;
        float shownAt;
        GUIStyle style;
        Texture2D pixel;

        const float MinSeconds = 3.2f;
        const float DefaultSeconds = 5.2f;
        const float GapSeconds = 0.35f;

        void Awake()
        {
            Instance = this;
            pixel = Texture2D.whiteTexture;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public static void Show(string text, float seconds = DefaultSeconds)
        {
            if (Instance == null || string.IsNullOrEmpty(text))
                return;
            Instance.queue.Enqueue(new Toast
            {
                Text = text,
                Duration = Mathf.Max(MinSeconds, seconds)
            });
            // Mirror short line to HUD for accessibility — never replaces the queue
            string hud = text.Length > 90 ? text.Substring(0, 87) + "…" : text;
            DaggerfallUI.AddHUDText(hud);
        }

        void Update()
        {
            if (hasCurrent && Time.unscaledTime >= diesAt)
            {
                hasCurrent = false;
                shownAt = Time.unscaledTime; // start gap before next
            }

            if (!hasCurrent && queue.Count > 0 && Time.unscaledTime >= shownAt + GapSeconds)
            {
                current = queue.Dequeue();
                diesAt = Time.unscaledTime + current.Duration;
                hasCurrent = true;
            }
        }

        void OnGUI()
        {
            if (!hasCurrent)
                return;
            if (GameManager.Instance == null)
                return;

            if (DaggerfallUI.UIManager != null)
            {
                var top = DaggerfallUI.UIManager.TopWindow;
                if (top != null && !(top is DaggerfallHUD))
                    return;
            }

            float dpiScale = Mathf.Clamp(Screen.dpi > 1f ? Screen.dpi / 160f : 1f, 0.85f, 2.4f);
            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            float widthFrac = unfolded ? 0.62f : 0.78f;
            float heightFrac = unfolded ? 0.075f : 0.09f;

            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label);
                style.wordWrap = true;
                style.alignment = TextAnchor.MiddleCenter;
                style.normal.textColor = new Color(0.98f, 0.92f, 0.7f);
                style.fontStyle = FontStyle.Bold;
            }
            style.fontSize = Mathf.RoundToInt(Screen.height * (unfolded ? 0.018f : 0.022f) * Mathf.Min(dpiScale, 1.6f));

            float w = Screen.width * widthFrac;
            float h = Mathf.Max(Screen.height * heightFrac, style.fontSize * 2.6f);
            Rect r = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.07f, w, h);

            float border = Mathf.Max(2f, 2f * dpiScale);
            Color prev = GUI.color;

            // Outer gold border
            GUI.color = new Color(0.92f, 0.75f, 0.28f, 0.95f);
            GUI.DrawTexture(new Rect(r.x - border, r.y - border, r.width + border * 2f, r.height + border * 2f), pixel);

            // Inner panel
            GUI.color = new Color(0.04f, 0.05f, 0.08f, 0.9f);
            GUI.DrawTexture(r, pixel);

            // Top/bottom hairlines
            GUI.color = new Color(1f, 0.85f, 0.4f, 0.85f);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, border), pixel);
            GUI.DrawTexture(new Rect(r.x, r.yMax - border, r.width, border), pixel);

            GUI.color = prev;
            GUI.Label(new Rect(r.x + 12, r.y + 6, r.width - 24, r.height - 12), current.Text, style);
        }
    }
}
