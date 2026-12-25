// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Compact bottom-right input pill for screen recordings.
    /// Visible only when <see cref="PlaytestTelemetryLogger.ShowOnScreenOverlay"/> is true.
    /// </summary>
    public class PlaytestInputOverlay : MonoBehaviour
    {
        GUIStyle style;
        Texture2D pixel;
        int styleForWidth;
        int styleForHeight;

        void Awake()
        {
            pixel = Texture2D.whiteTexture;
        }

        void OnGUI()
        {
            if (!PlaytestTelemetryLogger.ShowOnScreenOverlay)
                return;
            if (Event.current.type != EventType.Repaint && Event.current.type != EventType.Layout)
                return;

            if (style == null || styleForWidth != Screen.width || styleForHeight != Screen.height)
            {
                float dpi = Screen.dpi > 1f ? Screen.dpi : 160f;
                float fromDpi = dpi * 0.14f;
                float fromHeight = Screen.height / 42f;
                style = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.RoundToInt(Mathf.Clamp(Mathf.Max(fromDpi, fromHeight), 16f, 38f)),
                    alignment = TextAnchor.MiddleLeft,
                    wordWrap = false,
                    clipping = TextClipping.Overflow,
                    richText = false,
                };
                style.normal.textColor = new Color(0.95f, 0.93f, 0.85f, 0.95f);
                styleForWidth = Screen.width;
                styleForHeight = Screen.height;
            }

            float elapsed = PlaytestTelemetryLogger.SessionElapsedSeconds;
            int mins = Mathf.FloorToInt(elapsed / 60f);
            int secs = Mathf.FloorToInt(elapsed % 60f);
            string rec = PlaytestTelemetryLogger.IsRecording
                ? string.Format("REC {0:00}:{1:00}", mins, secs)
                : "LOG OFF";

            string mode = PlaytestTelemetryLogger.LiveModeLabel;
            string window = PlaytestTelemetryLogger.LiveWindowShortName;
            string pressed = PlaytestTelemetryLogger.LivePressedButtons;
            string trail = PlaytestTelemetryLogger.LivePressTrail;

            string line1 = string.Format("{0}  [{1}]  {2}", rec, mode, window);
            string line2 = string.IsNullOrEmpty(trail)
                ? pressed
                : string.Format("{0}  |  {1}", pressed, trail);

            Vector2 s1 = style.CalcSize(new GUIContent(line1));
            Vector2 s2 = style.CalcSize(new GUIContent(line2));
            float padX = 20f;
            float padY = 14f;
            float w = Mathf.Max(s1.x, s2.x) + padX * 2f;
            float h = s1.y + s2.y + padY * 2f + 4f;

            float margin = Mathf.Max(16f, Screen.dpi > 1f ? Screen.dpi * 0.08f : 16f);
            float x = Screen.width - w - margin;
            float y = Screen.height - h - margin;

            // Dark semi-transparent pill
            Color prev = GUI.color;
            GUI.color = new Color(0.04f, 0.05f, 0.08f, 0.78f);
            GUI.DrawTexture(new Rect(x, y, w, h), pixel);
            // Gold edge
            GUI.color = new Color(0.78f, 0.64f, 0.36f, 0.55f);
            GUI.DrawTexture(new Rect(x, y, w, 1f), pixel);
            GUI.DrawTexture(new Rect(x, y + h - 1f, w, 1f), pixel);
            GUI.DrawTexture(new Rect(x, y, 1f, h), pixel);
            GUI.DrawTexture(new Rect(x + w - 1f, y, 1f, h), pixel);

            GUI.color = prev;
            if (PlaytestTelemetryLogger.IsRecording)
                style.normal.textColor = new Color(1f, 0.45f, 0.4f, 0.95f);
            else
                style.normal.textColor = new Color(0.75f, 0.78f, 0.8f, 0.9f);

            GUI.Label(new Rect(x + padX, y + padY, w - padX * 2f, s1.y), line1, style);
            style.normal.textColor = new Color(0.95f, 0.93f, 0.85f, 0.95f);
            GUI.Label(new Rect(x + padX, y + padY + s1.y + 4f, w - padX * 2f, s2.y), line2, style);
        }
    }
}
