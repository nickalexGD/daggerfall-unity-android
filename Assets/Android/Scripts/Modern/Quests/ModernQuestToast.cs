// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// FIFO diegetic toast banner — never overlaps/clobbers; high-DPI gold border for Z Fold screens.
    /// </summary>
    public class ModernQuestToast : MonoBehaviour
    {
        public static ModernQuestToast Instance { get; private set; }

        /// <summary>Raised when a toast banner becomes visible (playtest telemetry hook).</summary>
        public static event System.Action<string> OnToastShown;

        /// <summary>True while a toast banner is actively displayed (not merely queued).</summary>
        public static bool IsShowing
        {
            get { return Instance != null && Instance.hasCurrent; }
        }

        struct Toast
        {
            public string Text;
            public float Duration;
        }

        readonly Queue<Toast> queue = new Queue<Toast>(12);
        Toast current;
        bool hasCurrent;
        float remaining;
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
            // Banner IS the notification — never mirror into DFU yellow HUDText.
        }

        static bool IsHudTop()
        {
            if (DaggerfallUI.UIManager == null)
                return true;
            var top = DaggerfallUI.UIManager.TopWindow;
            return top == null || top is DaggerfallHUD;
        }

        void Update()
        {
            bool hudTop = IsHudTop();

            if (hasCurrent)
            {
                if (hudTop)
                {
                    remaining -= Time.unscaledDeltaTime;
                    if (remaining <= 0f)
                    {
                        hasCurrent = false;
                        shownAt = Time.unscaledTime;
                    }
                }
            }

            if (!hasCurrent && hudTop && queue.Count > 0 && Time.unscaledTime >= shownAt + GapSeconds)
            {
                current = queue.Dequeue();
                remaining = current.Duration;
                hasCurrent = true;
                if (OnToastShown != null)
                    OnToastShown(current.Text);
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

            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label);
                style.wordWrap = true;
                style.alignment = TextAnchor.MiddleCenter;
                style.normal.textColor = new Color(0.98f, 0.92f, 0.7f);
                style.fontStyle = FontStyle.Bold;
                style.clipping = TextClipping.Overflow;
            }
            style.fontSize = Mathf.RoundToInt(Screen.height * (unfolded ? 0.018f : 0.022f) * Mathf.Min(dpiScale, 1.6f));
            style.wordWrap = true;
            style.clipping = TextClipping.Overflow;

            float w = Screen.width * widthFrac;
            Vector2 textSize = style.CalcSize(new GUIContent(current.Text ?? string.Empty));
            // Word-wrap estimate: allow up to ~2 lines within banner width.
            float innerW = w - 24f;
            float textH = textSize.x > innerW
                ? style.CalcHeight(new GUIContent(current.Text ?? string.Empty), innerW)
                : textSize.y;
            float h = Mathf.Max(textH + 20f, style.fontSize * 2.4f);

            // Below DFU yellow HUDText (y≈4) and top HUD chrome — never overlap either.
            float topY = Screen.height * 0.135f;
            Rect r = new Rect((Screen.width - w) * 0.5f, topY, w, h);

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
