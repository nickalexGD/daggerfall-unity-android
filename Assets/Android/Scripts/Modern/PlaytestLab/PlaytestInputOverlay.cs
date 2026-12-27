// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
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
            // Never show Playtest Lab debug overlays during a normal New/Load Game session
            // (telemetry recording alone is not Lab mode).
            if (!PlaytestTelemetryLogger.ShowOnScreenOverlay)
                return;
            if (!AndroidPauseMenuBootstrap.IsPlaytestLabModeActive())
                return;
            if (Event.current.type != EventType.Repaint && Event.current.type != EventType.Layout)
                return;

            // Draw above DaggerfallUI / Quest Journal (matches GitHubReleaseUpdater).
            GUI.depth = -1000;

            if (style == null || styleForWidth != Screen.width || styleForHeight != Screen.height)
            {
                // Compact readable size — avoid DPI-inflated 38px giants on Fold 8 @ 420 DPI.
                int fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * 0.016f), 14, 24);
                style = new GUIStyle(GUI.skin.label)
                {
                    fontSize = fontSize,
                    alignment = TextAnchor.MiddleLeft,
                    wordWrap = false,
                    clipping = TextClipping.Overflow,
                    richText = false,
                };
                style.normal.textColor = new Color(0.95f, 0.93f, 0.85f, 0.95f);
                styleForWidth = Screen.width;
                styleForHeight = Screen.height;
            }

            string clock = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            string rec = FormatRecordingDuration();
            string mode = PlaytestTelemetryLogger.LiveModeLabel;
            string window = PlaytestTelemetryLogger.LiveWindowShortName;
            string pressed = PlaytestTelemetryLogger.LivePressedButtons;
            string trail = PlaytestTelemetryLogger.LivePressTrail;

            // Compact clock + duration line sits above the input status lines.
            string line0 = string.Format("{0} | {1}", clock, rec);
            string line1 = string.Format("[{0}]  {1}", mode, window);
            string line2 = string.IsNullOrEmpty(trail)
                ? pressed
                : string.Format("{0}  |  {1}", pressed, trail);

            Vector2 s0 = style.CalcSize(new GUIContent(line0));
            Vector2 s1 = style.CalcSize(new GUIContent(line1));
            Vector2 s2 = style.CalcSize(new GUIContent(line2));
            float padX = 12f;
            float padY = 8f;
            float w = Mathf.Max(s0.x, Mathf.Max(s1.x, s2.x)) + padX * 2f;
            float h = s0.y + s1.y + s2.y + padY * 2f + 4f;
            // Cap pill height so it stays a compact ~3-line strip.
            h = Mathf.Min(h, 84f);

            float margin = Mathf.Max(10f, Screen.dpi > 1f ? Screen.dpi * 0.04f : 10f);
            // Clear bottom letterbox (~8-10%) PLUS NativePanel bottom button band
            // ([A] Continue / A Confirm | B Cancel) — ~16% of screen on Fold 8 4:3.
            float bottomClear = Mathf.Max(Screen.height * 0.16f, EstimateLetterboxClearance() + 12f);
            float x = Screen.width - w - margin;
            float y = Screen.height - h - bottomClear;
            if (y < margin)
                y = margin;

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

            float rowY = y + padY;
            GUI.Label(new Rect(x + padX, rowY, w - padX * 2f, s0.y), line0, style);
            rowY += s0.y + 2f;
            style.normal.textColor = new Color(0.95f, 0.93f, 0.85f, 0.95f);
            GUI.Label(new Rect(x + padX, rowY, w - padX * 2f, s1.y), line1, style);
            rowY += s1.y + 2f;
            GUI.Label(new Rect(x + padX, rowY, w - padX * 2f, s2.y), line2, style);
        }

        /// <summary>
        /// Approximate bottom letterbox height in screen pixels for 320x200 native UI.
        /// Fold 8 2009x1517 -> NativePanel ~1256px tall, letterbox ~131px.
        /// </summary>
        static float EstimateLetterboxClearance()
        {
            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 1.6f;
            // Classic DF native aspect is 1.6; taller screens (closer to 4:3 ~1.33) get letterbox.
            if (aspect >= 1.55f)
                return Mathf.Max(16f, Screen.height * 0.06f);
            float nativeH = Screen.width * (200f / 320f);
            float letterbox = Mathf.Max(0f, (Screen.height - nativeH) * 0.5f);
            return Mathf.Max(letterbox, Screen.height * 0.08f);
        }

        static string FormatRecordingDuration()
        {
            if (!PlaytestTelemetryLogger.IsRecording)
                return "LOG OFF";

            float elapsed = PlaytestTelemetryLogger.SessionElapsedSeconds;
            int totalSecs = Mathf.Max(0, Mathf.FloorToInt(elapsed));
            int hours = totalSecs / 3600;
            int mins = (totalSecs % 3600) / 60;
            int secs = totalSecs % 60;
            if (hours > 0)
                return string.Format("REC {0:00}:{1:00}:{2:00}", hours, mins, secs);
            return string.Format("REC {0:00}:{1:00}", mins, secs);
        }
    }
}
