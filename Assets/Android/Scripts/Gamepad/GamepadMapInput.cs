// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Shared helpers for smooth gamepad pan/zoom inside map windows.
    /// </summary>
    public static class GamepadMapInput
    {
        public const float PanSpeed = 420f;
        public const float ZoomSpeed = 1.35f;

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

        public static Vector2 GetPanDelta()
        {
            Vector2 stick = AndroidXboxGamepadAdapter.LeftStick;
            if (stick.sqrMagnitude < 0.0001f)
                return Vector2.zero;
            // Comfortable acceleration near center
            float mag = stick.magnitude;
            float curved = Mathf.Pow(mag, 1.4f);
            Vector2 dir = stick / mag * curved;
            return dir * PanSpeed * Time.unscaledDeltaTime;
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

        public static bool FlipMapPressed
        {
            get
            {
                return AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY)
                    || AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxBack);
            }
        }

        public const string FlipToWorldHint = "[Y] World Map";
        public const string FlipToLocalHint = "[Y] Local Map";
    }
}
