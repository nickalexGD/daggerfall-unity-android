// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Dedicated gamepad navigator for DaggerfallTalkWindow.
    /// Owns talk when TopWindow is the talk UI — UniversalMenuGamepadNav yields to this.
    /// </summary>
    public class GamepadTalkNavigator : MonoBehaviour
    {
        public static GamepadTalkNavigator Instance { get; private set; }
        public static bool SuppressVirtualCursor { get; private set; }

        const float StickDeadzone = 0.55f;
        const float StickRepeatDelay = 0.28f;
        const float StickRepeatRate = 0.11f;
        const string FooterHints = "D-Pad Navigate  |  A Ask  |  LB/RB Category  |  Y Tone  |  B Leave";
        const string TouchFooterHints = "Tap topic  |  Ask  |  Category  |  Tone  |  Leave";

        float nextNavTime;
        int heldDy;
        int categoryMode;
        bool bound;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            SuppressVirtualCursor = false;
        }

        void Update()
        {
            // Keep SuppressVirtualCursor sticky while bound so ListBox does not also step D-Pad.

            if (DaggerfallUI.UIManager == null)
            {
                bound = false;
                SuppressVirtualCursor = false;
                return;
            }

            DaggerfallTalkWindow talk = DaggerfallUI.UIManager.TopWindow as DaggerfallTalkWindow;
            if (talk == null)
            {
                bound = false;
                SuppressVirtualCursor = false;
                return;
            }

            if (AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity)
            {
                bound = false;
                SuppressVirtualCursor = false;
                talk.GamepadSetHints(TouchFooterHints);
                return;
            }

            if (!AndroidXboxGamepadAdapter.IsGamepadConnected && !AndroidXboxGamepadAdapter.HasRecentGamepadActivity)
            {
                bound = false;
                SuppressVirtualCursor = false;
                talk.GamepadSetHints(string.Empty);
                return;
            }

            // Yield if player is driving the virtual stick-cursor
            Vector2 rightStick = AndroidXboxGamepadAdapter.RightStick;
            if (rightStick.sqrMagnitude > 0.35f * 0.35f)
            {
                bound = false;
                SuppressVirtualCursor = false;
                talk.GamepadSetHints(string.Empty);
                return;
            }

            if (!bound)
            {
                categoryMode = talk.GamepadCategoryModeIndex;
                bound = true;
            }

            SuppressVirtualCursor = true;
            GamepadMapInput.SuppressVirtualCursor();

            talk.GamepadApplyGoldHighlight();
            talk.GamepadSetHints(FooterHints);

            HandleTopicNavigate(talk);
            HandleActions(talk);
        }

        void HandleTopicNavigate(DaggerfallTalkWindow talk)
        {
            int dy = 0;
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp)) dy = -1;
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown)) dy = 1;

            Vector2 stick = AndroidXboxGamepadAdapter.LeftStick;
            int sdy = 0;
            // Stick up (positive Y) → previous topic
            if (stick.y >= StickDeadzone) sdy = -1;
            else if (stick.y <= -StickDeadzone) sdy = 1;

            float now = Time.unscaledTime;
            if (sdy != 0)
            {
                if (sdy != heldDy)
                {
                    heldDy = sdy;
                    nextNavTime = now + StickRepeatDelay;
                    if (dy == 0) dy = sdy;
                }
                else if (now >= nextNavTime)
                {
                    nextNavTime = now + StickRepeatRate;
                    if (dy == 0) dy = sdy;
                }
            }
            else
            {
                heldDy = 0;
            }

            if (dy != 0)
            {
                talk.GamepadMoveTopic(dy);
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
        }

        void HandleActions(DaggerfallTalkWindow talk)
        {
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxLB))
            {
                categoryMode = (categoryMode + 4) % 5;
                talk.GamepadSetCategoryMode(categoryMode);
                return;
            }
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB))
            {
                categoryMode = (categoryMode + 1) % 5;
                talk.GamepadSetCategoryMode(categoryMode);
                return;
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
            {
                talk.GamepadAskSelectedTopic();
                return;
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY))
            {
                talk.GamepadCycleTone();
                DaggerfallUI.AddHUDText("Tone: " + talk.GamepadToneLabel);
                return;
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB))
            {
                talk.GamepadLeaveOrBack();
                if (InputManager.Instance != null)
                    InputManager.Instance.ConsumeBackButton();
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxB);
            }
        }

        void LateUpdate()
        {
            if (DaggerfallUI.UIManager == null)
                return;
            DaggerfallTalkWindow talk = DaggerfallUI.UIManager.TopWindow as DaggerfallTalkWindow;
            if (talk == null)
                return;

            bool touch = AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity;
            if (touch)
                talk.GamepadSetHints(TouchFooterHints);
            else if (AndroidXboxGamepadAdapter.IsGamepadConnected || AndroidXboxGamepadAdapter.HasRecentGamepadActivity)
                talk.GamepadSetHints(FooterHints);
        }
    }
}
