// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Fixed bottom-left status toast stack for Playtest Lab upload / lab messages.
    /// Max 3 visible, fade out after ~4 seconds — never drifts upward.
    /// </summary>
    public class PlaytestStatusToast : MonoBehaviour
    {
        public static PlaytestStatusToast Instance { get; private set; }

        const int MaxVisible = 3;
        const float LifetimeSeconds = 4f;
        const float FadeSeconds = 0.6f;

        struct Toast
        {
            public string Text;
            public float ExpiresAt;
        }

        readonly List<Toast> toasts = new List<Toast>(MaxVisible + 2);
        GUIStyle style;
        Texture2D pixel;
        int styleForWidth;
        int styleForHeight;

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

        public static void Show(string text)
        {
            if (Instance == null || string.IsNullOrEmpty(text))
                return;
            Instance.Enqueue(text);
        }

        void Enqueue(string text)
        {
            // Refresh duplicate instead of stacking identical lines forever.
            for (int i = 0; i < toasts.Count; i++)
            {
                if (toasts[i].Text == text)
                {
                    Toast refreshed = toasts[i];
                    refreshed.ExpiresAt = Time.unscaledTime + LifetimeSeconds;
                    toasts[i] = refreshed;
                    return;
                }
            }

            toasts.Add(new Toast
            {
                Text = text,
                ExpiresAt = Time.unscaledTime + LifetimeSeconds
            });

            while (toasts.Count > MaxVisible)
                toasts.RemoveAt(0);
        }

        void Update()
        {
            float now = Time.unscaledTime;
            for (int i = toasts.Count - 1; i >= 0; i--)
            {
                if (now >= toasts[i].ExpiresAt)
                    toasts.RemoveAt(i);
            }
        }

        void OnGUI()
        {
            if (toasts.Count == 0)
                return;
            if (Event.current.type != EventType.Repaint && Event.current.type != EventType.Layout)
                return;

            GUI.depth = -1000;

            if (style == null || styleForWidth != Screen.width || styleForHeight != Screen.height)
            {
                int fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * 0.015f), 13, 22);
                style = new GUIStyle(GUI.skin.label)
                {
                    fontSize = fontSize,
                    alignment = TextAnchor.MiddleLeft,
                    wordWrap = false,
                    clipping = TextClipping.Clip,
                    richText = false,
                };
                style.normal.textColor = new Color(0.95f, 0.93f, 0.85f, 0.95f);
                styleForWidth = Screen.width;
                styleForHeight = Screen.height;
            }

            float margin = Mathf.Max(10f, Screen.dpi > 1f ? Screen.dpi * 0.04f : 10f);
            float bottomClear = Mathf.Max(Screen.height * 0.10f, 48f);
            float padX = 10f;
            float padY = 6f;
            float gap = 6f;
            float rowH = style.lineHeight + padY * 2f;

            // Fixed stack growing upward from a pinned bottom-left origin (no scroll drift).
            float baseY = Screen.height - bottomClear - rowH;
            float now = Time.unscaledTime;

            for (int i = 0; i < toasts.Count; i++)
            {
                Toast t = toasts[i];
                float remaining = t.ExpiresAt - now;
                float alpha = remaining < FadeSeconds
                    ? Mathf.Clamp01(remaining / FadeSeconds)
                    : 1f;

                Vector2 size = style.CalcSize(new GUIContent(t.Text));
                float w = Mathf.Min(size.x + padX * 2f, Screen.width * 0.55f);
                float x = margin;
                // Newest at bottom of the stack; older sit above — positions are fixed slots.
                float y = baseY - (toasts.Count - 1 - i) * (rowH + gap);
                if (y < margin)
                    y = margin;

                Color prev = GUI.color;
                GUI.color = new Color(0.04f, 0.05f, 0.08f, 0.82f * alpha);
                GUI.DrawTexture(new Rect(x, y, w, rowH), pixel);
                GUI.color = new Color(0.78f, 0.64f, 0.36f, 0.55f * alpha);
                GUI.DrawTexture(new Rect(x, y, w, 1f), pixel);
                GUI.DrawTexture(new Rect(x, y + rowH - 1f, w, 1f), pixel);

                style.normal.textColor = new Color(0.75f, 0.88f, 1f, 0.95f * alpha);
                GUI.color = prev;
                GUI.Label(new Rect(x + padX, y, w - padX * 2f, rowH), t.Text, style);
            }
        }
    }
}
