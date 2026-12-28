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
    /// FIFO diegetic toast banner — top-center pill/card, never overlaps compass/health chrome.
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

            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label);
                style.wordWrap = true;
                style.alignment = TextAnchor.MiddleCenter;
                style.normal.textColor = new Color(0.98f, 0.94f, 0.82f, 1f);
                style.fontStyle = FontStyle.Bold;
                style.clipping = TextClipping.Overflow;
            }
            style.fontSize = Mathf.RoundToInt(Screen.height * (unfolded ? 0.017f : 0.02f) * Mathf.Min(dpiScale, 1.55f));
            style.wordWrap = true;
            style.clipping = TextClipping.Overflow;

            string text = current.Text ?? string.Empty;
            // Compact pill: size to content, clamp to a readable mid-band (never full-bleed corner tuck).
            float maxW = Screen.width * (unfolded ? 0.48f : 0.62f);
            float minW = Screen.width * (unfolded ? 0.28f : 0.34f);
            Vector2 rawSize = style.CalcSize(new GUIContent(text));
            float padX = Mathf.Max(18f, 14f * dpiScale);
            float padY = Mathf.Max(10f, 8f * dpiScale);
            float innerMax = maxW - padX * 2f;
            float textW = Mathf.Min(rawSize.x, innerMax);
            float textH = rawSize.x > innerMax
                ? style.CalcHeight(new GUIContent(text), innerMax)
                : rawSize.y;
            float w = Mathf.Clamp(textW + padX * 2f, minW, maxW);
            float h = Mathf.Max(textH + padY * 2f, style.fontSize * 2.2f);

            // Top-center, below compass / health chrome — clear of top-right tracker and top-left vitals.
            float topY = Screen.height * (unfolded ? 0.07f : 0.085f);
            Rect r = new Rect((Screen.width - w) * 0.5f, topY, w, h);

            float border = Mathf.Max(1.5f, 1.75f * dpiScale);
            Color prev = GUI.color;

            // Soft outer gold border
            GUI.color = new Color(0.88f, 0.72f, 0.32f, 0.92f);
            GUI.DrawTexture(new Rect(r.x - border, r.y - border, r.width + border * 2f, r.height + border * 2f), pixel);

            // Dark slate fill
            GUI.color = new Color(0.05f, 0.07f, 0.10f, 0.94f);
            GUI.DrawTexture(r, pixel);

            // Subtle top hairline accent
            GUI.color = new Color(1f, 0.86f, 0.42f, 0.75f);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, border), pixel);

            GUI.color = prev;
            GUI.Label(new Rect(r.x + padX * 0.65f, r.y + padY * 0.55f, r.width - padX * 1.3f, r.height - padY * 1.1f), text, style);
        }
    }
}
