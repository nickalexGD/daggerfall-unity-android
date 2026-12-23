// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Diegetic toast banner for Phase 3 quest hooks — never blocks combat input.
    /// </summary>
    public class ModernQuestToast : MonoBehaviour
    {
        public static ModernQuestToast Instance { get; private set; }

        struct Toast
        {
            public string Text;
            public float DiesAt;
        }

        readonly Queue<Toast> queue = new Queue<Toast>(8);
        Toast current;
        bool hasCurrent;
        GUIStyle style;
        Texture2D pixel;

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

        public static void Show(string text, float seconds = 5.5f)
        {
            if (Instance == null || string.IsNullOrEmpty(text))
                return;
            Instance.queue.Enqueue(new Toast { Text = text, DiesAt = Time.unscaledTime + seconds });
            // Also mirror to HUD text for accessibility
            DaggerfallUI.AddHUDText(text.Length > 90 ? text.Substring(0, 87) + "…" : text);
        }

        void Update()
        {
            if (hasCurrent && Time.unscaledTime >= current.DiesAt)
                hasCurrent = false;

            if (!hasCurrent && queue.Count > 0)
            {
                current = queue.Dequeue();
                // Refresh death time from now
                current.DiesAt = Time.unscaledTime + Mathf.Max(3f, current.DiesAt - Time.unscaledTime);
                hasCurrent = true;
            }
        }

        void OnGUI()
        {
            if (!hasCurrent)
                return;
            if (GameManager.Instance == null)
                return;

            // Show over HUD only — never interrupt menus / dialogue
            if (DaggerfallUI.UIManager != null)
            {
                var top = DaggerfallUI.UIManager.TopWindow;
                if (top != null && !(top is DaggerfallHUD))
                    return;
            }

            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label);
                style.fontSize = Mathf.RoundToInt(Screen.height * 0.022f);
                style.wordWrap = true;
                style.alignment = TextAnchor.MiddleCenter;
                style.normal.textColor = new Color(0.98f, 0.92f, 0.7f);
            }

            float w = Screen.width * 0.72f;
            float h = Screen.height * 0.09f;
            Rect r = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.08f, w, h);
            Color prev = GUI.color;
            GUI.color = new Color(0.04f, 0.05f, 0.08f, 0.82f);
            GUI.DrawTexture(r, pixel);
            GUI.color = new Color(0.85f, 0.7f, 0.3f, 0.9f);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, 2f), pixel);
            GUI.DrawTexture(new Rect(r.x, r.yMax - 2f, r.width, 2f), pixel);
            GUI.color = prev;
            GUI.Label(new Rect(r.x + 10, r.y + 6, r.width - 20, r.height - 12), current.Text, style);
        }
    }
}
