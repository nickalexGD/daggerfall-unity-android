// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Xbox / 8BitDo-friendly display names for gamepad KeyCodes and axes.

using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Maps Unity joystick KeyCodes / axis KeyCodes to Xbox controller labels.
    /// </summary>
    public static class XboxButtonNames
    {
        public const string A = "A";
        public const string B = "B";
        public const string X = "X";
        public const string Y = "Y";
        public const string LB = "LB";
        public const string RB = "RB";
        public const string LT = "LT";
        public const string RT = "RT";
        public const string L3 = "L3";
        public const string R3 = "R3";
        public const string Start = "Start";
        public const string Back = "Back";
        public const string DPadUp = "D-Pad Up";
        public const string DPadDown = "D-Pad Down";
        public const string DPadLeft = "D-Pad Left";
        public const string DPadRight = "D-Pad Right";
        public const string LeftStick = "Left Stick";
        public const string RightStick = "Right Stick";

        /// <summary>
        /// Returns an Xbox-style name for a KeyCode when it maps to a standard gamepad control, otherwise null.
        /// </summary>
        public static string GetName(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.JoystickButton0: return A;
                case KeyCode.JoystickButton1: return B;
                case KeyCode.JoystickButton2: return X;
                case KeyCode.JoystickButton3: return Y;
                case KeyCode.JoystickButton4: return LB;
                case KeyCode.JoystickButton5: return RB;
                case KeyCode.JoystickButton6: return Back;
                case KeyCode.JoystickButton7: return Start;
                case KeyCode.JoystickButton8: return L3;
                case KeyCode.JoystickButton9: return R3;
                case KeyCode.JoystickButton10: return DPadUp;
                case KeyCode.JoystickButton11: return DPadDown;
                case KeyCode.JoystickButton12: return DPadLeft;
                case KeyCode.JoystickButton13: return DPadRight;
            }

            // Synthetic axis-as-button KeyCodes (InputManager startingAxisKeyCode = 5000)
            // Even index = positive axis half, odd = negative. Axis9+/Axis10+ commonly map to triggers on Android.
            int code = (int)key;
            if (code >= InputManager.startingAxisKeyCode && code < InputManager.startingComboKeyCode)
            {
                int axisIndex = (code - InputManager.startingAxisKeyCode) / 2; // 0-based Axis1..
                int axisNumber = axisIndex + 1;
                bool positive = (code % 2) == 0;

                // Prefer friendly names for common trigger axes when known via adapter cache
                if (AndroidXboxGamepadAdapter.IsLeftTriggerAxis(axisNumber) && positive)
                    return LT;
                if (AndroidXboxGamepadAdapter.IsRightTriggerAxis(axisNumber) && positive)
                    return RT;

                // Camera / movement sticks
                if (axisNumber == 1 || axisNumber == 2)
                    return LeftStick;
                if (axisNumber == 3 || axisNumber == 4 || axisNumber == 5)
                    return RightStick;
            }

            return null;
        }

        /// <summary>
        /// Formats an on-screen prompt like "[A] Talk".
        /// </summary>
        public static string FormatPrompt(string buttonName, string actionLabel)
        {
            return string.Format("[{0}] {1}", buttonName, actionLabel);
        }
    }
}
