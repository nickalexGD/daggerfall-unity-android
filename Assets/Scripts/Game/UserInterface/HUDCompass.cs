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
            string text = string.IsNullOrEmpty(label)
                ? string.Format("{0}m", distText)
                : string.Format("{0} ({1}m)", label, distText);

            // Compact label pill, capped to compass width.
            DaggerfallFont font = DaggerfallUI.DefaultFont;
            if (font == null)
                return;

            Vector2 textScale = new Vector2(0.65f * Scale.x, 0.65f * Scale.y);
            float textW = font.CalculateTextWidth(text, textScale);
            float maxW = Size.x;
            if (textW > maxW && text.Length > 8)
            {
                // Truncate name to fit: "The Odd..(42m)"
                string suffix = string.Format(" ({0}m)", distText);
                float suffixW = font.CalculateTextWidth(suffix, textScale);
                float budget = Mathf.Max(8f, maxW - suffixW);
                string name = label ?? string.Empty;
                while (name.Length > 1 && font.CalculateTextWidth(name + "..", textScale) > budget)
                    name = name.Substring(0, name.Length - 1);
                text = name + ".." + suffix;
                textW = font.CalculateTextWidth(text, textScale);
            }

            float padX = 3f * Scale.x;
            float padY = 1.5f * Scale.y;
            float labelW = Mathf.Min(maxW, textW + padX * 2f);
            float labelH = font.GlyphHeight * textScale.y + padY * 2f;
            float labelX = compassBoxRect.x + Mathf.Max(0f, (Size.x - labelW) * 0.5f);
            // Top-aligned (modern Android HUD): label below the compass bar.
            // Bottom-aligned (classic HUD): label above the compass bar.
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

            font.DrawText(
                text,
                new Vector2(labelX + padX, labelY + padY),
                textScale,
                new Color(1f, 0.94f, 0.7f, 0.95f),
                new Color(0f, 0f, 0f, 0.65f),
                new Vector2(0.6f * Scale.x, 0.6f * Scale.y));
        }

        /// <summary>
        /// Native-pixel height reserved below a top-aligned compass when a town waypoint pill is shown.
        /// Used by HUDQuestTracker so it sits cleanly under the waypoint label.
        /// </summary>
        public static float TownWaypointLabelNativeReserve
        {
            get { return 12f; }
        }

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

            DaggerfallFont font = DaggerfallUI.DefaultFont;
            if (font == null)
                return;

            Vector2 textScale = new Vector2(0.62f * Scale.x, 0.62f * Scale.y);
            float textW = font.CalculateTextWidth(label, textScale);
            float maxW = Size.x;
            string text = label;
            if (textW > maxW && text.Length > 8)
            {
                string name = text;
                while (name.Length > 1 && font.CalculateTextWidth(name + "..", textScale) > maxW)
                    name = name.Substring(0, name.Length - 1);
                text = name + "..";
                textW = font.CalculateTextWidth(text, textScale);
            }

            float padX = 3f * Scale.x;
            float padY = 1.5f * Scale.y;
            float labelW = Mathf.Min(maxW, textW + padX * 2f);
            float labelH = font.GlyphHeight * textScale.y + padY * 2f;
            float labelX = compassBoxRect.x + Mathf.Max(0f, (Size.x - labelW) * 0.5f);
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

            font.DrawText(
                text,
                new Vector2(labelX + padX, labelY + padY),
                textScale,
                new Color(1f, 0.9f, 0.45f, 0.78f),
                new Color(0f, 0f, 0f, 0.45f),
                new Vector2(0.5f * Scale.x, 0.5f * Scale.y));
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