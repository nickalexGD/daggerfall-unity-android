// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Shared helpers for cursor-free gamepad navigation inside map windows.
    /// </summary>
    public static class GamepadMapInput
    {
        // ~4.3x PR #51 dungeon pan (was 420). 3D scale is also boosted in AutomapWindow.
        public const float PanSpeed = 1800f;
        /// <summary>Local/Town map pan multiplier — kept low so right-stick nudges feel controllable.</summary>
        public const float LocalMapPanSpeedScale = 0.42f;
        /// <summary>~45% slower than prior 2.4 so dungeon 3D zoom stays smooth on Fold 8.</summary>
        public const float ZoomSpeed = 1.3f;
        /// <summary>
        /// Degrees/sec at full right-stick tilt. Callers (ActionRotateCamera etc.) multiply by
        /// unscaledDeltaTime — do not pre-scale here or orbit becomes framerate-squared slow.
        /// </summary>
        public const float OrbitSpeed = 130f;
        public const float StickRepeatDelay = 0.28f;
        public const float StickRepeatRate = 0.12f;

        static float nextRepeatTime;
        static int lastCycleDir;

        public static bool IsActive
        {
            get
            {
                return InputManager.Instance != null
                    && InputManager.Instance.EnableController
                    && (AndroidXboxGamepadAdapter.IsGamepadConnected
                        || AndroidXboxGamepadAdapter.HasRecentGamepadActivity);
            }
        }

        /// <summary>Hide virtual cursor while direct gamepad map nav is active (re-show on touch).</summary>
        public static void SuppressVirtualCursor()
        {
            if (!IsActive || InputManager.Instance == null)
                return;
            if (AndroidXboxGamepadAdapter.HasRecentTouchActivity)
                return;
            InputManager.Instance.CursorVisible = false;
        }

        public static Vector2 GetPanDelta()
        {
            Vector2 stick = AndroidXboxGamepadAdapter.LeftStick;
            if (stick.sqrMagnitude < 0.0001f)
                return Vector2.zero;
            float mag = stick.magnitude;
            float curved = Mathf.Pow(mag, 1.4f);
            Vector2 dir = stick / mag * curved;
            return dir * PanSpeed * Time.unscaledDeltaTime;
        }

        /// <summary>
        /// Travel-map pan from Left Stick + D-Pad as a continuous Vector2.
        /// Deadzone 0.14 + cubic-ish response (pow 2.2) for buttery micro-adjustments
        /// between packed towns/dungeons without overshoot.
        /// </summary>
        public static Vector2 GetTravelMapPanStick()
        {
            Vector2 stick = AndroidXboxGamepadAdapter.LeftStick;
            bool dpad = false;
            if (AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadLeft))
            { stick.x = -1f; dpad = true; }
            else if (AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadRight))
            { stick.x = 1f; dpad = true; }
            if (AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadUp))
            { stick.y = 1f; dpad = true; }
            else if (AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadDown))
            { stick.y = -1f; dpad = true; }

            return ApplyPrecisionStickCurve(stick, dpad ? 0f : 0.14f, 2.2f, 0.38f);
        }

        /// <summary>
        /// Shared precision stick curve: deadzone → renormalize → sign*pow(mag, curve).
        /// </summary>
        public static Vector2 ApplyPrecisionStickCurve(Vector2 stick, float deadzone, float curve, float scale)
        {
            float mag = stick.magnitude;
            if (mag < deadzone || mag < 0.0001f)
                return Vector2.zero;

            float norm = Mathf.Clamp01((mag - deadzone) / Mathf.Max(0.0001f, 1f - deadzone));
            float curved = Mathf.Pow(norm, curve);
            return (stick / mag) * curved * scale;
        }

        /// <summary>Clear discrete cycle repeat state (call when map ownership changes).</summary>
        public static void ResetCycleRepeat()
        {
            nextRepeatTime = 0f;
            lastCycleDir = 0;
        }

        /// <summary>
        /// Local/Town map pan stick (Right Stick): deadzone + pow 2.2 curve for smooth control.
        /// Left Stick stays directory.
        /// </summary>
        public static Vector2 GetLocalMapPanStick()
        {
            return ApplyPrecisionStickCurve(AndroidXboxGamepadAdapter.RightStick, 0.14f, 2.2f, LocalMapPanSpeedScale);
        }

        /// <summary>
        /// Right-stick orbit rates in degrees/sec (curved). Not pre-multiplied by deltaTime —
        /// ActionRotateCamera / ActionrotateCameraOnCameraYZplaneAroundObject apply that.
        /// </summary>
        public static Vector2 GetRightStickDelta()
        {
            Vector2 stick = AndroidXboxGamepadAdapter.RightStick;
            if (stick.sqrMagnitude < 0.0001f)
                return Vector2.zero;
            float mag = stick.magnitude;
            float curved = Mathf.Pow(mag, 1.35f);
            return (stick / mag * curved) * OrbitSpeed;
        }

        /// <summary>Positive = zoom in, negative = zoom out.</summary>
        public static float GetZoomDelta()
        {
            float lt = AndroidXboxGamepadAdapter.LeftTrigger;
            float rt = AndroidXboxGamepadAdapter.RightTrigger;
            float axis = rt - lt;
            if (Mathf.Abs(axis) < 0.05f)
                return 0f;
            return axis * ZoomSpeed * Time.unscaledDeltaTime;
        }

        public static bool SelectPressed
        {
            get { return AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA); }
        }

        public static bool BackPressed
        {
            get
            {
                return AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                    || InputManager.Instance.GetBackButtonDown();
            }
        }

        /// <summary>
        /// Select/Back flips World ↔ Local map. Y is reserved on the Travel Map for
        /// expanding the Quick-Travel drawer (see ModernWorldMapSidebar.RequestExpand).
        /// </summary>
        public static bool FlipMapPressed
        {
            get
            {
                return AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxBack);
            }
        }

        /// <summary>Y — open Quick-Travel destination list on the Travel Map.</summary>
        public static bool OpenListPressed
        {
            get { return AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY); }
        }

        public static bool FindPressed
        {
            get { return AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxX); }
        }

        public static bool FilterPrevPressed
        {
            get { return AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxLB); }
        }

        public static bool FilterNextPressed
        {
            get { return AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB); }
        }

        /// <summary>R3 — Focus on Me / recenter map on the player.</summary>
        public static bool RecenterPressed
        {
            get { return AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxR3); }
        }

        /// <summary>
        /// Discrete cycle direction from D-pad or stick flick: -1 / 0 / +1.
        /// Uses repeat delay so holding stick advances at a readable rate.
        /// </summary>
        public static int GetCycleDeltaHorizontal()
        {
            int dir = 0;
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadLeft))
                dir = -1;
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadRight))
                dir = 1;
            else
            {
                float x = AndroidXboxGamepadAdapter.LeftStick.x;
                if (x < -0.55f) dir = -1;
                else if (x > 0.55f) dir = 1;
            }
            return ApplyRepeat(dir);
        }

        public static int GetCycleDeltaVertical()
        {
            int dir = 0;
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp))
                dir = -1;
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown))
                dir = 1;
            else
            {
                float y = AndroidXboxGamepadAdapter.LeftStick.y;
                if (y > 0.55f) dir = -1;
                else if (y < -0.55f) dir = 1;
            }
            return ApplyRepeat(dir);
        }

        static int ApplyRepeat(int dir)
        {
            if (dir == 0)
            {
                lastCycleDir = 0;
                return 0;
            }

            float now = Time.unscaledTime;
            if (dir != lastCycleDir)
            {
                lastCycleDir = dir;
                nextRepeatTime = now + StickRepeatDelay;
                return dir;
            }

            if (now >= nextRepeatTime)
            {
                nextRepeatTime = now + StickRepeatRate;
                return dir;
            }
            return 0;
        }

        public const string FlipToWorldHint = "[Select] World Map";
        public const string FlipToLocalHint = "[Select] Local Map";
        public const string FocusOnMeHint = "[R3] Focus on Me";
        public const string AutomapControllerHint = "X: 2D/3D View - R3: Focus on Me";
    }
}
