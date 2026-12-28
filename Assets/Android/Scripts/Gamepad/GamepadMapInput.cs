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
        /// <summary>Light trigger touches below this deadzone are ignored (stops micro-jitter).</summary>
        public const float ZoomTriggerDeadzone = 0.12f;
        /// <summary>Exponential smoothing factor for zoom velocity (higher = snappier).</summary>
        public const float ZoomSmoothHz = 9f;
        /// <summary>
        /// Degrees/sec at full right-stick tilt. Callers (ActionRotateCamera etc.) multiply by
        /// unscaledDeltaTime — do not pre-scale here or orbit becomes framerate-squared slow.
        /// </summary>
        public const float OrbitSpeed = 130f;
        public const float StickRepeatDelay = 0.28f;
        public const float StickRepeatRate = 0.12f;

        static float nextRepeatTime;
        static int lastCycleDir;
        static float smoothedZoomAxis;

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

            // Slightly softer curve/scale so Travel Map pan feels controlled after cursor-ownership fix.
            return ApplyPrecisionStickCurve(stick, dpad ? 0f : 0.16f, 1.85f, 0.30f);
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

        /// <summary>
        /// Positive = zoom in, negative = zoom out.
        /// Larger trigger deadzone + exponential damping keep micro-touches from jittering
        /// integer crop / ortho-size steps on the Fold 8.
        /// </summary>
        public static float GetZoomDelta()
        {
            float lt = AndroidXboxGamepadAdapter.LeftTrigger;
            float rt = AndroidXboxGamepadAdapter.RightTrigger;
            float axis = rt - lt;
            if (Mathf.Abs(axis) < ZoomTriggerDeadzone)
                axis = 0f;
            else
            {
                // Renormalize past deadzone so full pull still reaches 1.0.
                float sign = Mathf.Sign(axis);
                float mag = Mathf.Clamp01((Mathf.Abs(axis) - ZoomTriggerDeadzone) / Mathf.Max(0.0001f, 1f - ZoomTriggerDeadzone));
                // Gentle exponential response: small nudges precise, full pull brisk.
                axis = sign * Mathf.Pow(mag, 1.35f);
            }

            float dt = Mathf.Max(0.0001f, Time.unscaledDeltaTime);
            float blend = 1f - Mathf.Exp(-ZoomSmoothHz * dt);
            smoothedZoomAxis = Mathf.Lerp(smoothedZoomAxis, axis, blend);
            if (Mathf.Abs(smoothedZoomAxis) < 0.01f && axis == 0f)
                smoothedZoomAxis = 0f;

            if (Mathf.Abs(smoothedZoomAxis) < 0.01f)
                return 0f;
            return smoothedZoomAxis * ZoomSpeed * dt;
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
