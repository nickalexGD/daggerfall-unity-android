// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Modern Xbox / 8BitDo gamepad adapter using Unity Input System (Gamepad.current),
// with legacy Input Manager fallback. Filters Android phantom keyboard events and
// feeds sticks / buttons into Daggerfall Unity's InputManager pipeline.

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Unified sticky input mode for seamless Controller ↔ Touch switching.
    /// </summary>
    public enum ActiveInputMode
    {
        Touch,
        Gamepad
    }

    /// <summary>
    /// Bridges Unity's modern Input System gamepad API into DFU actions and axes.
    /// </summary>
    public static class AndroidXboxGamepadAdapter
    {
        public const float DefaultRadialDeadzone = 0.15f;
        public const float TriggerPressThreshold = 0.45f;
        public const float LookResponsePower = 1.75f;

        static float lastGamepadActivityTime = -1000f;
        static float lastTouchActivityTime = -1000f;
        static ActiveInputMode activeMode = ActiveInputMode.Touch;
        static bool gamepadConnected;
        static Vector2 leftStick;
        static Vector2 rightStick;
        static float leftTrigger;
        static float rightTrigger;

        static readonly bool[] buttonHeld = new bool[14];
        static readonly bool[] buttonDown = new bool[14];
        static readonly bool[] buttonUp = new bool[14];
        static readonly bool[] prevButtonHeld = new bool[14];

        // Indices into buttonHeld for Xbox controls
        public const int IdxA = 0;
        public const int IdxB = 1;
        public const int IdxX = 2;
        public const int IdxY = 3;
        public const int IdxLB = 4;
        public const int IdxRB = 5;
        public const int IdxBack = 6;
        public const int IdxStart = 7;
        public const int IdxL3 = 8;
        public const int IdxR3 = 9;
        public const int IdxDpadUp = 10;
        public const int IdxDpadDown = 11;
        public const int IdxDpadLeft = 12;
        public const int IdxDpadRight = 13;

        static int cachedLeftTriggerAxis = -1;
        static int cachedRightTriggerAxis = -1;

        public static bool IsGamepadConnected { get { return gamepadConnected; } }
        /// <summary>Sticky active input mode — Gamepad until a screen touch, Touch until real gamepad input.</summary>
        public static ActiveInputMode ActiveMode { get { return activeMode; } }
        public static bool IsGamepadMode { get { return activeMode == ActiveInputMode.Gamepad; } }
        public static bool IsTouchMode { get { return activeMode == ActiveInputMode.Touch; } }
        public static bool HasRecentGamepadActivity
        {
            get { return Time.unscaledTime - lastGamepadActivityTime < 0.35f; }
        }
        public static bool HasRecentTouchActivity
        {
            get { return Time.unscaledTime - lastTouchActivityTime < 0.35f; }
        }
        public static Vector2 LeftStick { get { return leftStick; } }
        public static Vector2 RightStick { get { return rightStick; } }
        public static float LeftTrigger { get { return leftTrigger; } }
        public static float RightTrigger { get { return rightTrigger; } }

        public static bool IsLeftTriggerAxis(int axisNumber)
        {
            return cachedLeftTriggerAxis > 0 && axisNumber == cachedLeftTriggerAxis;
        }

        public static bool IsRightTriggerAxis(int axisNumber)
        {
            return cachedRightTriggerAxis > 0 && axisNumber == cachedRightTriggerAxis;
        }

        /// <summary>
        /// Call once per frame from InputManager before polling keys / axes.
        /// </summary>
        public static void Update()
        {
            for (int i = 0; i < buttonHeld.Length; i++)
            {
                prevButtonHeld[i] = buttonHeld[i];
                buttonHeld[i] = false;
                buttonDown[i] = false;
                buttonUp[i] = false;
            }

            leftStick = Vector2.zero;
            rightStick = Vector2.zero;
            leftTrigger = 0f;
            rightTrigger = 0f;
            gamepadConnected = false;

#if ENABLE_INPUT_SYSTEM
            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                gamepadConnected = true;
                leftStick = ApplyRadialDeadzone(pad.leftStick.ReadValue(), DefaultRadialDeadzone);
                rightStick = ApplyRadialDeadzone(pad.rightStick.ReadValue(), DefaultRadialDeadzone);
                leftTrigger = Mathf.Clamp01(pad.leftTrigger.ReadValue());
                rightTrigger = Mathf.Clamp01(pad.rightTrigger.ReadValue());

                SetButton(IdxA, pad.buttonSouth.isPressed);
                SetButton(IdxB, pad.buttonEast.isPressed);
                SetButton(IdxX, pad.buttonWest.isPressed);
                SetButton(IdxY, pad.buttonNorth.isPressed);
                SetButton(IdxLB, pad.leftShoulder.isPressed);
                SetButton(IdxRB, pad.rightShoulder.isPressed);
                SetButton(IdxBack, pad.selectButton.isPressed);
                SetButton(IdxStart, pad.startButton.isPressed);
                SetButton(IdxL3, pad.leftStickButton.isPressed);
                SetButton(IdxR3, pad.rightStickButton.isPressed);
                SetButton(IdxDpadUp, pad.dpad.up.isPressed);
                SetButton(IdxDpadDown, pad.dpad.down.isPressed);
                SetButton(IdxDpadLeft, pad.dpad.left.isPressed);
                SetButton(IdxDpadRight, pad.dpad.right.isPressed);
            }
            else
#endif
            {
                // Legacy fallback: read configured axes + JoystickButtons
                if (!InputManager.Instance || !InputManager.Instance.EnableController)
                {
                    FinalizeFrame();
                    return;
                }

                string moveH = InputManager.Instance.GetAxisBinding(InputManager.AxisActions.MovementHorizontal);
                string moveV = InputManager.Instance.GetAxisBinding(InputManager.AxisActions.MovementVertical);
                string camH = InputManager.Instance.GetAxisBinding(InputManager.AxisActions.CameraHorizontal);
                string camV = InputManager.Instance.GetAxisBinding(InputManager.AxisActions.CameraVertical);

                if (!string.IsNullOrEmpty(moveH) && !string.IsNullOrEmpty(moveV))
                {
                    Vector2 ls = new Vector2(Input.GetAxisRaw(moveH), Input.GetAxisRaw(moveV));
                    if (InputManager.Instance.GetAxisActionInversion(InputManager.AxisActions.MovementHorizontal)) ls.x *= -1f;
                    if (InputManager.Instance.GetAxisActionInversion(InputManager.AxisActions.MovementVertical)) ls.y *= -1f;
                    leftStick = ApplyRadialDeadzone(ls, Mathf.Max(DefaultRadialDeadzone, InputManager.Instance.JoystickDeadzone));
                    if (leftStick.sqrMagnitude > 0.0001f)
                        gamepadConnected = true;
                }

                if (!string.IsNullOrEmpty(camH) && !string.IsNullOrEmpty(camV))
                {
                    Vector2 rs = new Vector2(Input.GetAxisRaw(camH), Input.GetAxisRaw(camV));
                    if (InputManager.Instance.GetAxisActionInversion(InputManager.AxisActions.CameraHorizontal)) rs.x *= -1f;
                    if (InputManager.Instance.GetAxisActionInversion(InputManager.AxisActions.CameraVertical)) rs.y *= -1f;
                    rightStick = ApplyRadialDeadzone(rs, Mathf.Max(DefaultRadialDeadzone, InputManager.Instance.JoystickDeadzone));
                    if (rightStick.sqrMagnitude > 0.0001f)
                        gamepadConnected = true;
                }

                // Probe common trigger axes (Axis9 / Axis10 on many Android mappings; also 7/8)
                ProbeLegacyTriggers();

                SetButton(IdxA, Input.GetKey(KeyCode.JoystickButton0));
                SetButton(IdxB, Input.GetKey(KeyCode.JoystickButton1));
                SetButton(IdxX, Input.GetKey(KeyCode.JoystickButton2));
                SetButton(IdxY, Input.GetKey(KeyCode.JoystickButton3));
                SetButton(IdxLB, Input.GetKey(KeyCode.JoystickButton4));
                SetButton(IdxRB, Input.GetKey(KeyCode.JoystickButton5));
                SetButton(IdxBack, Input.GetKey(KeyCode.JoystickButton6));
                SetButton(IdxStart, Input.GetKey(KeyCode.JoystickButton7));
                SetButton(IdxL3, Input.GetKey(KeyCode.JoystickButton8));
                SetButton(IdxR3, Input.GetKey(KeyCode.JoystickButton9));
                SetButton(IdxDpadUp, Input.GetKey(KeyCode.JoystickButton10));
                SetButton(IdxDpadDown, Input.GetKey(KeyCode.JoystickButton11));
                SetButton(IdxDpadLeft, Input.GetKey(KeyCode.JoystickButton12));
                SetButton(IdxDpadRight, Input.GetKey(KeyCode.JoystickButton13));

                for (int i = 0; i < buttonHeld.Length; i++)
                {
                    if (buttonHeld[i])
                        gamepadConnected = true;
                }
            }

            FinalizeFrame();
        }

        static void FinalizeFrame()
        {

            // Edge detection
            for (int i = 0; i < buttonHeld.Length; i++)
            {
                buttonDown[i] = buttonHeld[i] && !prevButtonHeld[i];
                buttonUp[i] = !buttonHeld[i] && prevButtonHeld[i];
            }

            UpdateTriggerEdges(leftTrigger >= TriggerPressThreshold, rightTrigger >= TriggerPressThreshold);

            bool gamepadInput = AnySignificantInput();
            if (gamepadInput)
                lastGamepadActivityTime = Time.unscaledTime;

            // Real screen touch / pointer (not phantom stick drift)
            bool touchInput = Input.touchCount > 0
                || (Application.isEditor && Input.GetMouseButton(0) && TouchscreenInputManager.IsTouchscreenInputEnabled);

            if (touchInput)
                lastTouchActivityTime = Time.unscaledTime;

            // Sticky mode: touch always wins while a finger is down; otherwise real gamepad input switches to Gamepad
            if (touchInput)
            {
                if (activeMode != ActiveInputMode.Touch)
                {
                    activeMode = ActiveInputMode.Touch;
                    if (InputManager.Instance != null)
                        InputManager.Instance.ForceReleaseControllerCursor();
                }
            }
            else if (gamepadInput)
            {
                if (activeMode != ActiveInputMode.Gamepad)
                {
                    activeMode = ActiveInputMode.Gamepad;
                    // Drop stale virtual-joystick axes so phantom values never fight the pad
                    TouchscreenInputManager.ClearAllAxesAndKeys();
                    VirtualJoystick.CancelAllTouches();
                    StaticTouchscreenJoystickOrDPad.CancelAllTouches();
                }
            }
        }

        static bool ltWasHeld;
        static bool rtWasHeld;
        public static bool LeftTriggerDown { get; private set; }
        public static bool LeftTriggerHeld { get; private set; }
        public static bool LeftTriggerUp { get; private set; }
        public static bool RightTriggerDown { get; private set; }
        public static bool RightTriggerHeld { get; private set; }
        public static bool RightTriggerUp { get; private set; }

        static void UpdateTriggerEdges(bool ltHeld, bool rtHeld)
        {
            LeftTriggerDown = ltHeld && !ltWasHeld;
            LeftTriggerHeld = ltHeld;
            LeftTriggerUp = !ltHeld && ltWasHeld;
            RightTriggerDown = rtHeld && !rtWasHeld;
            RightTriggerHeld = rtHeld;
            RightTriggerUp = !rtHeld && rtWasHeld;
            ltWasHeld = ltHeld;
            rtWasHeld = rtHeld;
        }

        static void ProbeLegacyTriggers()
        {
            // Prefer previously discovered axes
            int[] candidates = { 9, 10, 7, 8, 6, 5 };
            float bestLt = 0f, bestRt = 0f;
            int bestLtAxis = cachedLeftTriggerAxis > 0 ? cachedLeftTriggerAxis : -1;
            int bestRtAxis = cachedRightTriggerAxis > 0 ? cachedRightTriggerAxis : -1;

            if (bestLtAxis > 0)
                bestLt = Mathf.Clamp01(Input.GetAxisRaw("Axis" + bestLtAxis));
            if (bestRtAxis > 0)
                bestRt = Mathf.Clamp01(Input.GetAxisRaw("Axis" + bestRtAxis));

            if (bestLtAxis < 0 || bestRtAxis < 0)
            {
                foreach (int n in candidates)
                {
                    float v = Input.GetAxisRaw("Axis" + n);
                    if (v > 0.2f)
                    {
                        if (bestLtAxis < 0)
                        {
                            bestLtAxis = n;
                            bestLt = Mathf.Clamp01(v);
                        }
                        else if (bestRtAxis < 0 && n != bestLtAxis)
                        {
                            bestRtAxis = n;
                            bestRt = Mathf.Clamp01(v);
                        }
                    }
                }
            }

            cachedLeftTriggerAxis = bestLtAxis;
            cachedRightTriggerAxis = bestRtAxis;
            leftTrigger = bestLt;
            rightTrigger = bestRt;
            if (leftTrigger > 0.2f || rightTrigger > 0.2f)
                gamepadConnected = true;
        }

        static void SetButton(int index, bool held)
        {
            if (held)
                buttonHeld[index] = true;
        }

        static bool AnySignificantInput()
        {
            if (leftStick.sqrMagnitude > 0.01f || rightStick.sqrMagnitude > 0.01f)
                return true;
            if (leftTrigger > 0.2f || rightTrigger > 0.2f)
                return true;
            for (int i = 0; i < buttonHeld.Length; i++)
            {
                if (buttonHeld[i] || buttonDown[i])
                    return true;
            }
            return false;
        }

        public static bool GetButton(int index)
        {
            return index >= 0 && index < buttonHeld.Length && buttonHeld[index];
        }

        public static bool GetButtonDown(int index)
        {
            if (index < 0 || index >= buttonDown.Length || !buttonDown[index])
                return false;
            // Cascade-close guard: after PopWindow, swallow B-down for ~150ms
            if (index == IdxB
                && InputManager.Instance != null
                && InputManager.Instance.IsBackButtonSuppressed)
                return false;
            return true;
        }

        public static bool GetButtonUp(int index)
        {
            return index >= 0 && index < buttonUp.Length && buttonUp[index];
        }

        /// <summary>
        /// Clear a button-down edge for the rest of this frame so an underlying UI window
        /// does not also see the same A/B press after a menu closes or confirms.
        /// </summary>
        public static void ConsumeButtonDown(int index)
        {
            if (index >= 0 && index < buttonDown.Length)
                buttonDown[index] = false;
        }

        /// <summary>
        /// Whether a KeyCode is an Android phantom keyboard event that should be ignored while a gamepad is active.
        /// Only filters when the corresponding gamepad control is (or was just) pressed, so a real keyboard still works.
        /// </summary>
        public static bool ShouldFilterPhantomKey(KeyCode key)
        {
            if (!gamepadConnected && !HasRecentGamepadActivity)
                return false;

            // LB → LeftShift, RB → RightShift
            if (key == KeyCode.LeftShift && (GetButton(IdxLB) || GetButtonDown(IdxLB) || GetButtonUp(IdxLB)))
                return true;
            if (key == KeyCode.RightShift && (GetButton(IdxRB) || GetButtonDown(IdxRB) || GetButtonUp(IdxRB)))
                return true;

            // Select/Back → Pause
            if (key == KeyCode.Pause && (GetButton(IdxBack) || GetButtonDown(IdxBack) || GetButtonUp(IdxBack)))
                return true;

            // Start → Return / KeypadEnter
            if ((key == KeyCode.Return || key == KeyCode.KeypadEnter) &&
                (GetButton(IdxStart) || GetButtonDown(IdxStart) || GetButtonUp(IdxStart)))
                return true;

            return false;
        }

        /// <summary>
        /// Synthesize JoystickButton KeyCode state from the modern gamepad so secondary bindings work reliably.
        /// </summary>
        public static bool GetJoystickButton(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.JoystickButton0: return GetButton(IdxA);
                case KeyCode.JoystickButton1: return GetButton(IdxB);
                case KeyCode.JoystickButton2: return GetButton(IdxX);
                case KeyCode.JoystickButton3: return GetButton(IdxY);
                case KeyCode.JoystickButton4: return GetButton(IdxLB);
                case KeyCode.JoystickButton5: return GetButton(IdxRB);
                case KeyCode.JoystickButton6: return GetButton(IdxBack);
                case KeyCode.JoystickButton7: return GetButton(IdxStart);
                case KeyCode.JoystickButton8: return GetButton(IdxL3);
                case KeyCode.JoystickButton9: return GetButton(IdxR3);
                case KeyCode.JoystickButton10: return GetButton(IdxDpadUp);
                case KeyCode.JoystickButton11: return GetButton(IdxDpadDown);
                case KeyCode.JoystickButton12: return GetButton(IdxDpadLeft);
                case KeyCode.JoystickButton13: return GetButton(IdxDpadRight);
                default: return false;
            }
        }

        public static bool TryGetJoystickButtonState(KeyCode key, out bool held)
        {
            held = false;
            if (key < KeyCode.JoystickButton0 || key > KeyCode.JoystickButton19)
                return false;
            if (!gamepadConnected)
                return false;
            held = GetJoystickButton(key);
            return true;
        }

        /// <summary>
        /// Applies circular radial deadzone and rescales remaining range to 0..1.
        /// </summary>
        public static Vector2 ApplyRadialDeadzone(Vector2 stick, float deadzone)
        {
            float mag = stick.magnitude;
            if (mag <= deadzone || mag < 0.0001f)
                return Vector2.zero;

            float rescaled = Mathf.Clamp01((mag - deadzone) / (1f - deadzone));
            return stick * (rescaled / mag);
        }

        /// <summary>
        /// Non-linear look response: fine near center, stronger near full tilt.
        /// </summary>
        public static Vector2 ApplyLookResponseCurve(Vector2 stick, float power = LookResponsePower)
        {
            float mag = stick.magnitude;
            if (mag < 0.0001f)
                return Vector2.zero;
            float curved = Mathf.Pow(Mathf.Clamp01(mag), power);
            return stick * (curved / mag);
        }

        /// <summary>
        /// Injects default Xbox layout actions that are not covered by KeyCode secondary binds
        /// (triggers, d-pad spell/map actions) into InputManager's current action list.
        /// </summary>
        public static void InjectSpecialActions(List<InputManager.Actions> currentActions)
        {
            if (!gamepadConnected || currentActions == null)
                return;

            if (LeftTriggerHeld)
                AddUnique(currentActions, InputManager.Actions.InstantCastSpell);

            // Modern melee owns RT (tap/hold); do not spam SwingWeapon every held frame
            if (RightTriggerHeld && !ModernMeleeController.SuppressTriggerSwingInjection)
                AddUnique(currentActions, InputManager.Actions.SwingWeapon);

            bool quickLootBlocksDpad = HUDQuickLoot.SuppressMapRestActive;

            // Don't cycle spells while LT is casting
            if (!LeftTriggerHeld)
            {
                if (GetButton(IdxDpadLeft))
                    AddUnique(currentActions, InputManager.Actions.PreviousSpell);
                if (GetButton(IdxDpadRight))
                    AddUnique(currentActions, InputManager.Actions.NextSpell);
            }
            if (GetButton(IdxDpadUp) && !quickLootBlocksDpad)
                AddUnique(currentActions, InputManager.Actions.SmartMap);
            // D-Pad Down belongs to RestorationFlaskController: tap drinks, hold-release opens Rest.
        }

        /// <summary>
        /// Removes actions that conflict with modern UX (radial Back hold, RT vs sheath, soft-lock R3, quick loot).
        /// </summary>
        public static void FilterConflictingActions(List<InputManager.Actions> currentActions)
        {
            if (currentActions == null)
                return;

            SuppressMovementTogglesWhileCasting(currentActions);
            if (currentActions.Count == 0)
                return;

            // Hold Select/Back opens radial — never fire NoteBook while held / wheel open
            if (RadialWheelController.SuppressNoteBookFromBack)
                currentActions.RemoveAll(a => a == InputManager.Actions.NoteBook);

            // RT attack must never fight RB ReadyWeapon / ToggleSheath
            if (RightTriggerHeld || RightTriggerDown || ModernMeleeController.HasPendingSwing)
                currentActions.RemoveAll(a => a == InputManager.Actions.ReadyWeapon);

            // Soft-lock toggle moved to LB (R3 is Sneak). Suppress Run if anything still maps LB→Run.
            if (SoftLockOnController.SuppressCenterView && GetButton(IdxLB))
                currentActions.RemoveAll(a => a == InputManager.Actions.Run);

            // The secondary Rest bind on D-Pad Down would otherwise open Rest on every flask tap.
            // Keyboard / touch Rest still works because this only applies while the pad key is down.
            if (GetButton(IdxDpadDown))
                currentActions.RemoveAll(a => a == InputManager.Actions.Rest);

            if (HUDQuickLoot.SuppressMapRestActive)
            {
                currentActions.RemoveAll(a =>
                    a == InputManager.Actions.Rest || a == InputManager.Actions.SmartMap);
            }

            if (HUDQuickLoot.IsVisible)
            {
                // A/X/Y are consumed by quick loot — suppress Activate / Inventory / Jump this frame
                if (GetButtonDown(IdxA) || GetButton(IdxA))
                    currentActions.RemoveAll(a => a == InputManager.Actions.ActivateCenterObject);
                if (GetButtonDown(IdxX) || GetButton(IdxX))
                    currentActions.RemoveAll(a => a == InputManager.Actions.Inventory);
                if (GetButtonDown(IdxY) || GetButton(IdxY))
                    currentActions.RemoveAll(a => a == InputManager.Actions.Jump);
            }

            if (HUDQuickLoot.SuppressActivateAfterTake)
                currentActions.RemoveAll(a => a == InputManager.Actions.ActivateCenterObject);
            if (HUDQuickLoot.SuppressInventoryAfterTake)
                currentActions.RemoveAll(a => a == InputManager.Actions.Inventory);
        }

        // Stays set after LT is released until ToggleRun / Sneak are released too, otherwise a button that
        // was masked during the cast would register as a fresh press on the frame LT comes up.
        static bool castMovementToggleLatch;

        /// <summary>LT only casts — it must never change the player's walk / run / sneak state.</summary>
        static void SuppressMovementTogglesWhileCasting(List<InputManager.Actions> currentActions)
        {
            if (LeftTriggerHeld || LeftTriggerDown)
                castMovementToggleLatch = true;
            if (!castMovementToggleLatch)
                return;

            int removed = currentActions.RemoveAll(a =>
                a == InputManager.Actions.ToggleRun || a == InputManager.Actions.Sneak);
            if (removed == 0 && !LeftTriggerHeld)
                castMovementToggleLatch = false;
        }

        static void AddUnique(List<InputManager.Actions> list, InputManager.Actions action)
        {
            if (!list.Contains(action))
                list.Add(action);
        }

        /// <summary>
        /// Default secondary KeyCode bindings for the Xbox layout (face / bumpers / sticks / start).
        /// Triggers and D-pad spell/map actions are injected by InjectSpecialActions.
        /// </summary>
        /// <summary>
        /// Preferred Xbox layout (Fold 8 playtest):
        /// Y=Jump, B=Crouch (Cancel in menus), L3=Sprint, R3=Sneak, X=Inventory,
        /// RB=Draw/Sheathe, RT=Attack, LT=Cast. LB = Soft-Lock toggle (not Sprint).
        /// Hold Select/Back = Quick-Slot Radial (D-Pad Down: tap = Restoration Flask, hold = Rest).
        /// Short-tap Select/Back = Journal (NoteBook). On maps, R3 still Focus on Me via GamepadMapInput.
        /// </summary>
        public static readonly Dictionary<int, int> DefaultXboxSecondaryBindings = new Dictionary<int, int>()
        {
            { (int)InputManager.Actions.ActivateCenterObject, (int)KeyCode.JoystickButton0 }, // A
            { (int)InputManager.Actions.Crouch, (int)KeyCode.JoystickButton1 },               // B
            { (int)InputManager.Actions.Inventory, (int)KeyCode.JoystickButton2 },            // X
            { (int)InputManager.Actions.Jump, (int)KeyCode.JoystickButton3 },                 // Y
            // LB intentionally unbound for Run — SoftLockOnController owns LB; Sprint is L3 only
            { (int)InputManager.Actions.ReadyWeapon, (int)KeyCode.JoystickButton5 },          // RB
            { (int)InputManager.Actions.NoteBook, (int)KeyCode.JoystickButton6 },             // Back — short tap journal; hold = radial
            { (int)InputManager.Actions.Escape, (int)KeyCode.JoystickButton7 },               // Start
            { (int)InputManager.Actions.ToggleRun, (int)KeyCode.JoystickButton8 },            // L3 — Sprint toggle
            { (int)InputManager.Actions.Sneak, (int)KeyCode.JoystickButton9 },                // R3 — Sneak toggle (ToggleSneak)
            // D-pad also bound so Controls UI can show names; injection still handles held state
            { (int)InputManager.Actions.SmartMap, (int)KeyCode.JoystickButton10 },
            { (int)InputManager.Actions.Rest, (int)KeyCode.JoystickButton11 },
            { (int)InputManager.Actions.PreviousSpell, (int)KeyCode.JoystickButton12 },
            { (int)InputManager.Actions.NextSpell, (int)KeyCode.JoystickButton13 },
        };

        public static string GetLiveTesterText()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder(256);
            sb.AppendLine(gamepadConnected ? "Gamepad: Connected" : "Gamepad: —");
            sb.AppendFormat("LS {0:F2},{1:F2}  RS {2:F2},{3:F2}\n", leftStick.x, leftStick.y, rightStick.x, rightStick.y);
            sb.AppendFormat("LT {0:F2}  RT {1:F2}\n", leftTrigger, rightTrigger);

            AppendBtn(sb, "A", IdxA);
            AppendBtn(sb, "B", IdxB);
            AppendBtn(sb, "X", IdxX);
            AppendBtn(sb, "Y", IdxY);
            AppendBtn(sb, "LB", IdxLB);
            AppendBtn(sb, "RB", IdxRB);
            sb.AppendLine();
            AppendBtn(sb, "Back", IdxBack);
            AppendBtn(sb, "Start", IdxStart);
            AppendBtn(sb, "L3", IdxL3);
            AppendBtn(sb, "R3", IdxR3);
            sb.AppendLine();
            AppendBtn(sb, "DUp", IdxDpadUp);
            AppendBtn(sb, "DDn", IdxDpadDown);
            AppendBtn(sb, "DLt", IdxDpadLeft);
            AppendBtn(sb, "DRt", IdxDpadRight);
            return sb.ToString();
        }

        static void AppendBtn(System.Text.StringBuilder sb, string name, int idx)
        {
            if (GetButton(idx))
                sb.Append('[').Append(name).Append("] ");
            else
                sb.Append(name).Append(' ');
        }
    }
}
