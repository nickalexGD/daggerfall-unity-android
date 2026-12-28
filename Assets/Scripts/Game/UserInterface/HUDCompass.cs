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

using UnityEngine;
using System.Collections.Generic;
using DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects;
using DaggerfallWorkshop.Utility.AssetInjection;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Compass for HUD.
    /// </summary>
    public class HUDCompass : BaseScreenComponent
    {
        const string compassFilename = "COMPASS.IMG";
        const string compassBoxFilename = "COMPBOX.IMG";
        const string trackingIconFilename = "DetectMarker";

        Camera compassCamera;
        Texture2D compassTexture;
        Vector2 compassSize;
        Texture2D compassBoxTexture;
        Vector2 compassBoxSize;
        float eulerAngle;

        Texture2D defaultTrackingIcon;
        Texture2D townWaypointDiamond;
        Texture2D townWaypointLabelBg;
        List<DetectEffect> registeredDetectors = new List<DetectEffect>();
        List<DetectEffect> expiredDetectors = new List<DetectEffect>();

        /// <summary>
        /// Gets or sets a compass camera to automatically determine compass heading.
        /// </summary>
        public Camera CompassCamera
        {
            get { return compassCamera; }
            set { compassCamera = value; }
        }

        /// <summary>
        /// Gets or a sets a Euler angle to use for compass heading.
        /// This value is only observed when CompassCamera is null.
        /// </summary>
        public float EulerAngle
        {
            get { return eulerAngle; }
            set { eulerAngle = Mathf.Clamp(value, 0f, 360f); }
        }

        public HUDCompass()
            : base()
        {
            compassCamera = Camera.main;
            LoadAssets();

            SaveLoadManager.OnStartLoad += SaveLoadManager_OnStartLoad;
            StartGameBehaviour.OnNewGame += StartGameBehaviour_OnNewGame;
        }

        public HUDCompass(Camera camera)
        {
            compassCamera = camera;
            HorizontalAlignment = HorizontalAlignment.Right;
            VerticalAlignment = VerticalAlignment.Bottom;
            LoadAssets();
        }

        public override void Update()
        {
            if (Enabled)
            {
                base.Update();
                Size = new Vector2(compassBoxSize.x * Scale.x, compassBoxSize.y * Scale.y);
            }
        }

        public override void Draw()
        {
            if (Enabled)
            {
                base.Draw();
                // Reset each frame; DrawTownWaypoint / DrawQuestContractMarker set it when a pill is drawn.
                LastSubtitleNativeHeight = 0f;
                DrawCompass();
                DrawTrackedObjects();
                DrawTownWaypoint();
                DrawQuestContractMarker();
                ClearExpiredDetectors();
            }
        }

        void LoadAssets()
        {
            compassTexture = DaggerfallUI.GetTextureFromImg(compassFilename);
            // Point filtering + float UV scroll: razor-crisp pixel art on high-DPI screens
            // without bilinear smear (Fold 8 ~6.3x native scale).
            if (compassTexture != null)
            {
                compassTexture.filterMode = FilterMode.Point;
                compassTexture.wrapMode = TextureWrapMode.Clamp;
            }
            compassSize = TextureReplacement.GetSize(compassTexture, compassFilename, true);
            compassBoxTexture = DaggerfallUI.GetTextureFromImg(compassBoxFilename);
            if (compassBoxTexture != null)
                compassBoxTexture.filterMode = FilterMode.Point;
            compassBoxSize = TextureReplacement.GetSize(compassBoxTexture, compassBoxFilename, true);

            defaultTrackingIcon = Resources.Load<Texture2D>(trackingIconFilename);
            defaultTrackingIcon.filterMode = (FilterMode)DaggerfallUnity.Settings.GUIFilterMode;

            // High-contrast gold fill with dark outline so the pin pops on the compass strip.
            townWaypointDiamond = CreateDiamondTexture(10, new Color32(255, 220, 72, 255), new Color32(24, 18, 8, 255));
            townWaypointLabelBg = new Texture2D(1, 1, TextureFormat.ARGB32, false);
            townWaypointLabelBg.SetPixel(0, 0, new Color(0.05f, 0.05f, 0.08f, 0.72f));
            townWaypointLabelBg.Apply();
            townWaypointLabelBg.filterMode = FilterMode.Point;
        }

        static Texture2D CreateDiamondTexture(int size, Color32 fill, Color32 edge)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.ARGB32, false);
            tex.filterMode = FilterMode.Point;
            float mid = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float manh = Mathf.Abs(x - mid) + Mathf.Abs(y - mid);
                    if (manh <= mid - 0.5f)
                        tex.SetPixel(x, y, fill);
                    else if (manh <= mid + 0.5f)
                        tex.SetPixel(x, y, edge);
                    else
                        tex.SetPixel(x, y, Color.clear);
                }
            }
            tex.Apply();
            return tex;
        }

        void DrawCompass()
        {
            const int boxOutlineSize = 2;       // Pixel width of box outline
            const int boxInterior = 64;         // Pixel width of box interior
            const int nonWrappedPart = 258;     // Pixel width of non-wrapped part of compass strip

            if (!compassBoxTexture || !compassTexture)
                return;

            // Calculate displacement
            float percent;
            if (compassCamera != null)
                percent = compassCamera.transform.eulerAngles.y / 360f;
            else
                percent = eulerAngle;

            // Calculate scroll offset (float for smooth sub-pixel UV scrolling)
            float scroll = (float)nonWrappedPart * percent;

            // Compass box rect
            Rect compassBoxRect = new Rect();
            compassBoxRect.x = Position.x;
            compassBoxRect.y = Position.y;

            Vector2 boxRectSize = new Vector2(compassBoxSize.x * Scale.x, compassBoxSize.y * Scale.y);
            compassBoxRect.width = boxRectSize.x;
            compassBoxRect.height = boxRectSize.y;

            // Get compassTexture size
            float compassTextureWidth = compassSize.x;
            float compassTextureHeight = compassSize.y;

            // Compass strip source
            Rect compassSrcRect = new Rect();
            compassSrcRect.xMin = scroll / compassTextureWidth;
            compassSrcRect.yMin = 0;
            compassSrcRect.xMax = compassSrcRect.xMin + (float)boxInterior / compassTextureWidth;
            compassSrcRect.yMax = 1;

            // Compass strip destination
            Rect compassDstRect = new Rect();
            compassDstRect.x = compassBoxRect.x + boxOutlineSize * Scale.x;
            compassDstRect.y = compassBoxRect.y + boxOutlineSize * Scale.y;
            compassDstRect.width = compassBoxRect.width - (boxOutlineSize * 2) * Scale.x;
            compassDstRect.height = compassTextureHeight * Scale.y;

            DaggerfallUI.DrawTextureWithTexCoords(compassDstRect, compassTexture, compassSrcRect, false);
            DaggerfallUI.DrawTexture(compassBoxRect, compassBoxTexture, ScaleMode.StretchToFill, true);
        }

        /// <summary>
        /// Register a DetectEffect instance with compass.
        /// </summary>
        /// <param name="detectEffect">DetectEffect to register.</param>
        public void RegisterDetector(DetectEffect detectEffect)
        {
            if (detectEffect != null && !detectEffect.HasEnded)
            {
                registeredDetectors.Add(detectEffect);
                Debug.LogFormat("HUDCompass registered DetectEffect {0}", detectEffect.GetHashCode());
            }
        }

        /// <summary>
        /// Deregister a DetectEffect instance from compass.
        /// Compass will also expire effect once it has ended, but deregistering will remove markers immediately.
        /// </summary>
        /// <param name="detectorEffect"></param>
        public void DeregisterDetector(DetectEffect detectEffect)
        {
            if (detectEffect != null)
            {
                registeredDetectors.Remove(detectEffect);
                Debug.LogFormat("HUDCompass deregistered DetectEffect {0}", detectEffect.GetHashCode());
            }
        }

        void ClearExpiredDetectors()
        {
            if (expiredDetectors.Count > 0)
            {
                foreach (DetectEffect detector in expiredDetectors)
                {
                    registeredDetectors.Remove(detector);
                }
                expiredDetectors.Clear();
            }
        }

        void DrawTrackedObjects()
        {
            foreach (DetectEffect detector in registeredDetectors)
            {
                if (detector.HasEnded)
                {
                    expiredDetectors.Add(detector);
                    continue;
                }

                if (detector.DetectedObjects == null || detector.DetectedObjects.Count == 0)
                    continue;

                foreach(PlayerGPS.NearbyObject no in detector.DetectedObjects)
                {
                    if (no.gameObject != null)
                        DrawMarker(no.gameObject.transform.position);
                }
            }
        }

        void DrawMarker(Vector3 targetPosition)
        {
            if (defaultTrackingIcon == null)
                return;

            float lerp = GetCompassLerp(targetPosition);
            float iconW = defaultTrackingIcon.width * Scale.x;
            float iconH = defaultTrackingIcon.height * Scale.y;
            float boxLeft = Position.x;
            float boxRight = boxLeft + Size.x - iconW;

            Rect markerRect = new Rect()
            {
                x = Mathf.Lerp(boxLeft, boxRight, lerp),
                y = Position.y - iconH,
                width = iconW,
                height = iconH,
            };

            DaggerfallUI.DrawTexture(markerRect, defaultTrackingIcon, ScaleMode.StretchToFill, true);
        }

        /// <summary>
        /// Gold diamond + compact label for the active TownWaypointStore pin.
        /// Uses the same screen-space rect as DrawCompass() (Position + Size).
        /// Top-aligned modern HUD: diamond on the strip, label below.
        /// Bottom-aligned classic HUD: diamond on the strip, label above.
        /// Clamps to compass edges when the target is behind / off-strip.
        /// </summary>
        void DrawTownWaypoint()
        {
            if (townWaypointDiamond == null)
                return;

            TownWaypointStore store = TownWaypointStore.Instance;
            Vector3 targetWorldPos;
            string label;
            float distanceMeters;
            if (store == null || !store.TryGetWaypoint(out targetWorldPos, out label, out distanceMeters))
                return;

            // Match DrawCompass() screen-space box exactly.
            Rect compassBoxRect = new Rect(Position.x, Position.y, Size.x, Size.y);
            bool isTopAligned = Position.y < AScreen.height * 0.5f;

            float lerp = GetCompassLerp(targetWorldPos);
            float iconW = townWaypointDiamond.width * Scale.x * 1.15f;
            float iconH = townWaypointDiamond.height * Scale.y * 1.15f;
            float boxLeft = compassBoxRect.x;
            float boxRight = Mathf.Max(boxLeft, compassBoxRect.xMax - iconW);
            float markerX = Mathf.Lerp(boxLeft, boxRight, Mathf.Clamp01(lerp));

            // Diamond sits on the compass strip (vertically centered) — always on-screen.
            float markerY = compassBoxRect.y + Mathf.Max(0f, (compassBoxRect.height - iconH) * 0.5f);
            Rect markerRect = new Rect()
            {
                x = markerX,
                y = markerY,
                width = iconW,
                height = iconH,
            };
            DaggerfallUI.DrawTexture(markerRect, townWaypointDiamond, ScaleMode.StretchToFill, true);

            string distText = string.Format("{0:0}", Mathf.Round(distanceMeters));
            string primary = string.IsNullOrEmpty(label)
                ? string.Format("{0}m", distText)
                : string.Format("{0} ({1}m)", label, distText);

            // Full name — widen/wrap, never ellipsis-truncate (Nick standing rule).
            DrawCompassSubtitlePill(
                compassBoxRect,
                isTopAligned,
                primary,
                new Color(1f, 0.94f, 0.7f, 0.95f),
                new Color(0f, 0f, 0f, 0.65f),
                0.65f);
        }

        /// <summary>
        /// Native-pixel height reserved below a top-aligned compass when a town waypoint / contract
        /// name pill is shown. Fallback when <see cref="LastSubtitleNativeHeight"/> is unset.
        /// Tall enough for a wrapped 2-line subtitle.
        /// </summary>
        public static float TownWaypointLabelNativeReserve
        {
            get { return 22f; }
        }

        /// <summary>
        /// Actual native-pixel height of the most recently drawn compass subtitle pill
        /// (including a small gap below it). 0 when no pill was drawn this frame.
        /// HUDQuestTracker uses this so it sits cleanly under a 1-, 2-, or 3-line subtitle.
        /// </summary>
        public static float LastSubtitleNativeHeight { get; private set; }

        /// <summary>
        /// Gold quest/contract marker pointing toward a tracked TargetLocationName when outdoors.
        /// Skipped when a town waypoint pill is already drawn (closer local guidance wins).
        /// </summary>
        void DrawQuestContractMarker()
        {
            if (townWaypointDiamond == null)
                return;
            if (TownWaypointStore.Instance != null && TownWaypointStore.Instance.HasWaypoint)
                return;
            if (QuestPinStore.Instance == null)
                return;

            Vector3 targetWorldPos;
            string label;
            if (!QuestPinStore.Instance.TryGetContractMapBearing(out targetWorldPos, out label))
                return;

            Rect compassBoxRect = new Rect(Position.x, Position.y, Size.x, Size.y);
            bool isTopAligned = Position.y < AScreen.height * 0.5f;

            float lerp = GetCompassLerp(targetWorldPos);
            // Subtler guide: ~0.85x scale with softened gold alpha (not overpowering the strip).
            float iconW = townWaypointDiamond.width * Scale.x * 0.85f;
            float iconH = townWaypointDiamond.height * Scale.y * 0.85f;
            float boxLeft = compassBoxRect.x;
            float boxRight = Mathf.Max(boxLeft, compassBoxRect.xMax - iconW);
            float markerX = Mathf.Lerp(boxLeft, boxRight, Mathf.Clamp01(lerp));
            float markerY = compassBoxRect.y + Mathf.Max(0f, (compassBoxRect.height - iconH) * 0.5f);
            Rect markerRect = new Rect()
            {
                x = markerX,
                y = markerY,
                width = iconW,
                height = iconH,
            };
            Color softGold = new Color(1f, 1f, 1f, 180f / 255f);
            DaggerfallUI.DrawTexture(markerRect, townWaypointDiamond, ScaleMode.StretchToFill, true, softGold);

            if (string.IsNullOrEmpty(label))
                return;

            // Full camp/site name — widen/wrap, never "Bandit Camp southwest of D.."
            DrawCompassSubtitlePill(
                compassBoxRect,
                isTopAligned,
                label,
                new Color(1f, 0.9f, 0.45f, 0.78f),
                new Color(0f, 0f, 0f, 0.45f),
                0.62f);
        }

        /// <summary>
        /// Draw a compass subtitle pill under/above the strip, constrained to the compass's
        /// horizontal footprint. Word-wraps at boundaries across up to 3 lines — never truncates
        /// with ellipses. Each line is centered inside the pill.
        /// </summary>
        void DrawCompassSubtitlePill(
            Rect compassBoxRect,
            bool isTopAligned,
            string text,
            Color textColor,
            Color shadowColor,
            float scaleFactor)
        {
            if (string.IsNullOrEmpty(text))
                return;

            DaggerfallFont font = DaggerfallUI.DefaultFont;
            if (font == null)
                return;

            Vector2 textScale = new Vector2(scaleFactor * Scale.x, scaleFactor * Scale.y);
            // CalculateTextWidth returns unscaled glyph widths; DrawText advances by width * textScale.x.
            // Always measure screen-pixel width as CalculateTextWidth(...) * textScale.x.
            float maxPillW = Size.x;
            float padX = 4f * Scale.x;
            float padY = 2.5f * Scale.y;
            float lineGap = 1.5f * Scale.y;
            float maxTextW = Mathf.Max(8f * Scale.x, maxPillW - padX * 2f);

            const int maxLines = 3;
            var lines = WrapSubtitleLines(font, text, textScale, maxTextW, maxLines);
            if (lines.Count == 0)
                return;

            float widestLinePx = 0f;
            float[] lineWidths = new float[lines.Count];
            for (int i = 0; i < lines.Count; i++)
            {
                lineWidths[i] = font.CalculateTextWidth(lines[i], textScale) * textScale.x;
                if (lineWidths[i] > widestLinePx)
                    widestLinePx = lineWidths[i];
            }

            // Multi-line pills align flush with the compass edges; single-line shrinks to content.
            float labelW = lines.Count > 1
                ? maxPillW
                : Mathf.Min(maxPillW, widestLinePx + padX * 2f);
            float lineH = font.GlyphHeight * textScale.y;
            int lineCount = lines.Count;
            float labelH = padY * 2f + lineH * lineCount + (lineCount > 1 ? lineGap * (lineCount - 1) : 0f);

            float labelX = compassBoxRect.x + (Size.x - labelW) * 0.5f;
            float rightMargin = 2f * Scale.x;
            float minX = rightMargin;
            float maxX = AScreen.width - rightMargin - labelW;
            if (maxX < minX)
                maxX = minX;
            labelX = Mathf.Clamp(labelX, minX, maxX);

            float labelY = isTopAligned
                ? compassBoxRect.yMax + 2f * Scale.y
                : compassBoxRect.y - labelH - 2f * Scale.y;

            if (townWaypointLabelBg != null)
            {
                DaggerfallUI.DrawTexture(
                    new Rect(labelX, labelY, labelW, labelH),
                    townWaypointLabelBg,
                    ScaleMode.StretchToFill,
                    true);
            }

            Vector2 shadowOffset = new Vector2(0.55f * Scale.x, 0.55f * Scale.y);
            for (int i = 0; i < lines.Count; i++)
            {
                float linePxW = lineWidths[i];
                float lineX = labelX + (labelW - linePxW) * 0.5f;
                float lineY = labelY + padY + i * (lineH + lineGap);
                font.DrawText(
                    lines[i],
                    new Vector2(lineX, lineY),
                    textScale,
                    textColor,
                    shadowColor,
                    shadowOffset);
            }

            // Native-pixel height of pill + gap, so HUDQuestTracker can sit cleanly below.
            LastSubtitleNativeHeight = (labelH + 4f * Scale.y) / Mathf.Max(0.01f, Scale.y);
        }

        /// <summary>
        /// Word-wrap <paramref name="text"/> into at most <paramref name="maxLines"/> lines that
        /// each fit <paramref name="maxTextW"/> screen pixels. Never truncates with ellipses —
        /// remaining text goes on the last line even if slightly over.
        /// </summary>
        static List<string> WrapSubtitleLines(
            DaggerfallFont font,
            string text,
            Vector2 textScale,
            float maxTextW,
            int maxLines)
        {
            var lines = new List<string>(maxLines);
            string remaining = text != null ? text.Trim() : string.Empty;
            if (remaining.Length == 0)
                return lines;

            while (remaining.Length > 0 && lines.Count < maxLines)
            {
                float fullW = font.CalculateTextWidth(remaining, textScale) * textScale.x;
                bool lastSlot = lines.Count == maxLines - 1;
                if (fullW <= maxTextW || lastSlot)
                {
                    lines.Add(remaining);
                    break;
                }

                int bestSplit = -1;
                for (int i = 1; i < remaining.Length; i++)
                {
                    if (remaining[i] != ' ')
                        continue;
                    string candidate = remaining.Substring(0, i);
                    float candW = font.CalculateTextWidth(candidate, textScale) * textScale.x;
                    if (candW <= maxTextW)
                        bestSplit = i;
                    else
                        break;
                }

                if (bestSplit > 0)
                {
                    lines.Add(remaining.Substring(0, bestSplit).TrimEnd());
                    remaining = remaining.Substring(bestSplit + 1).TrimStart();
                }
                else
                {
                    // No space fits (single long word) — keep intact, never ellipsis-truncate.
                    lines.Add(remaining);
                    break;
                }
            }

            return lines;
        }

        /// <summary>
        /// 0 = left edge of compass, 1 = right edge. Behind-the-player targets clamp to edges
        /// so the player always knows which way to turn.
        /// </summary>
        float GetCompassLerp(Vector3 targetPosition)
        {
            Transform facingSource = null;
            if (compassCamera != null)
                facingSource = compassCamera.transform;
            else if (GameManager.Instance != null && GameManager.Instance.PlayerObject != null)
                facingSource = GameManager.Instance.PlayerObject.transform;

            Vector3 playerPos = (GameManager.Instance != null && GameManager.Instance.PlayerObject != null)
                ? GameManager.Instance.PlayerObject.transform.position
                : Vector3.zero;

            Vector3 targetXZ = new Vector3(targetPosition.x, 0, targetPosition.z);
            Vector3 playerXZ = new Vector3(playerPos.x, 0, playerPos.z);
            Vector3 toTarget = targetXZ - playerXZ;
            if (toTarget.sqrMagnitude < 0.0001f)
                return 0.5f;

            Vector3 targetDirection = toTarget.normalized;
            // Match classic Detect marker convention (player→target inverted in SignedAngle setup).
            Vector3 markerDirection = -targetDirection;

            Vector3 facingXZ = facingSource != null
                ? new Vector3(facingSource.forward.x, 0, facingSource.forward.z)
                : Vector3.forward;
            if (facingXZ.sqrMagnitude < 0.0001f)
                facingXZ = Vector3.forward;
            facingXZ.Normalize();

            float angle = (180f - Vector3.SignedAngle(markerDirection, facingXZ, Vector3.up)) / 360f;

            float lerp;
            if (angle >= 0f && angle < 0.5f)
                lerp = ChangeRange(angle, 0.25f, 0.0f, 1.0f, 0.5f);     // to the right
            else
                lerp = ChangeRange(angle, 1.0f, 0.75f, 0.5f, 0.0f);     // to the left

            // Clamp hard so behind/off-strip markers sit on an edge instead of vanishing.
            return Mathf.Clamp01(lerp);
        }

        float ChangeRange(float value, float oldMin, float oldMax, float newMin, float newMax)
        {
            return (value - oldMin) * (newMax - newMin) / (oldMax - oldMin) + newMin;
        }

        void ResetTrackingState()
        {
            registeredDetectors.Clear();
            expiredDetectors.Clear();
        }

        #region Event Handlers

        private void StartGameBehaviour_OnNewGame()
        {
            ResetTrackingState();
        }

        private void SaveLoadManager_OnStartLoad(SaveData_v1 saveData)
        {
            ResetTrackingState();
        }

        #endregion
    }
}