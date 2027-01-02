// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2024 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity
// Original Author: Vivian V Wing (vwing@multitude.city)
// Contributors:
// 
// Notes:
//

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Collections;

namespace DaggerfallWorkshop.Game
{
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler, IDragHandler
    {
        public RectTransform background;
        public RectTransform knob;

        [Header("Input Settings")]
        public InputManager.AxisActions horizontalAxisAction = InputManager.AxisActions.MovementHorizontal;
        public InputManager.AxisActions verticalAxisAction = InputManager.AxisActions.MovementVertical;
        public Vector2 deadzone = Vector2.zero;
        public bool isInMouseLookMode = false;

        public PointerEventData CurrentPointerEventData {get; private set;}
        public Vector2 TouchStartPos {get; private set;}
        public float TouchStartTime {get; private set;}
        public static VirtualJoystick JoystickThatIsCurrentlyMouseLooking{get; private set;} = null;
        public static bool JoystickTapsShouldActivateCenterObject 
        {
            get{ return PlayerPrefs.GetInt("JoystickTapsShouldActivateCenterObject", 1) == 1; }
            set{ PlayerPrefs.SetInt("JoystickTapsShouldActivateCenterObject", value ? 1 : 0); }
        }

        private Vector2 inputVector;
        private float joystickRadius;
        private bool isTouching = false;
        private Camera myCam;
        private RectTransform rootRectTF;

        private int myTouchFingerID = -1;

        static readonly List<VirtualJoystick> liveJoysticks = new List<VirtualJoystick>(4);

        /// <summary>True while any movement VirtualJoystick is being dragged.</summary>
        public static bool IsMovementJoystickTouching
        {
            get
            {
                for (int i = 0; i < liveJoysticks.Count; i++)
                {
                    VirtualJoystick j = liveJoysticks[i];
                    if (j != null && j.isTouching && !j.isInMouseLookMode
                        && j.verticalAxisAction == InputManager.AxisActions.MovementVertical)
                        return true;
                }
                return false;
            }
        }

        public static void CancelAllTouches()
        {
            for (int i = 0; i < liveJoysticks.Count; i++)
            {
                VirtualJoystick j = liveJoysticks[i];
                if (j != null && j.isTouching)
                    j.OnPointerUp(null);
            }
        }

        Camera ResolveCamera(PointerEventData eventData = null)
        {
            if (eventData != null)
            {
                if (eventData.pressEventCamera != null)
                    return eventData.pressEventCamera;
                if (eventData.enterEventCamera != null)
                    return eventData.enterEventCamera;
            }
            if (TouchscreenInputManager.Instance != null && TouchscreenInputManager.Instance.RenderCamera != null)
                return TouchscreenInputManager.Instance.RenderCamera;

            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                if (canvas.rootCanvas != null && canvas.rootCanvas.worldCamera != null)
                    return canvas.rootCanvas.worldCamera;
                if (canvas.worldCamera != null)
                    return canvas.worldCamera;
            }
            return myCam;
        }

        void EnsureJoystickRadius()
        {
            if (joystickRadius > 1f)
                return;
            myCam = ResolveCamera();
            if (background != null && knob != null)
            {
                Rect joystickRect = UnityUIUtils.GetScreenspaceRect(background, myCam);
                Rect knobRect = UnityUIUtils.GetScreenspaceRect(knob, myCam);
                joystickRadius = joystickRect.width / 2f - knobRect.width / 2f;
            }
            if (joystickRadius <= 1f)
                joystickRadius = Mathf.Max(40f, Screen.height * 0.08f);
        }

        void OnEnable()
        {
            if (!liveJoysticks.Contains(this))
                liveJoysticks.Add(this);
        }

        void OnDisable()
        {
            liveJoysticks.Remove(this);
            if (isTouching)
                OnPointerUp(null);
        }

        void Start()
        {
            // get refs
            myCam = ResolveCamera();
            rootRectTF = transform as RectTransform;
            while (rootRectTF.parent is RectTransform)
                rootRectTF = rootRectTF.parent as RectTransform;

            // set size to half of the screen area
            UpdateSizeOfRectTF(rootRectTF.rect.width);

            // set vars
            EnsureJoystickRadius();

            // Initially invisible
            SetJoystickVisibility(false);

            AndroidScreenManager.ScreenResolutionChanged += AndroidScreenManager_ScreenResolutionChanged;
        }
        void OnDestroy()
        {
            liveJoysticks.Remove(this);
            AndroidScreenManager.ScreenResolutionChanged -= AndroidScreenManager_ScreenResolutionChanged;
        }
        // set size to half of the screen area
        private void UpdateSizeOfRectTF(float screenWidth)
        {
            Debug.Log("VirtualJoystick: Updating size of rect tf");
            (transform as RectTransform).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, screenWidth / 2f);
        }
        private void LateUpdate()
        {
            if (!isTouching || myTouchFingerID < 0)
                return;
            if (!Application.isMobilePlatform || !Input.touchSupported)
                return;

            bool stillTouching = false;
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                if (t.fingerId == myTouchFingerID)
                {
                    if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                        stillTouching = false;
                    else
                        stillTouching = true;
                    break;
                }
            }
            if (!stillTouching)
                OnPointerUp(null);
        }
        public void OnPointerDown(PointerEventData eventData)
        {
            // Never block touch joysticks on mobile based on software cursor visibility.
            // Desktop editor mouse-look still respects Cursor.visible.
            if (Cursor.visible && !Application.isMobilePlatform)
                return;
            CurrentPointerEventData = eventData;
            myCam = ResolveCamera(eventData);
            EnsureJoystickRadius();
            TouchStartPos = eventData.position;
            TouchStartTime = Time.time;
            myTouchFingerID = eventData.pointerId >= 0 ? eventData.pointerId : -1;
            if (myTouchFingerID < 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    if (Vector2.Distance(Input.GetTouch(i).position, TouchStartPos) < 30f)
                    {
                        myTouchFingerID = Input.GetTouch(i).fingerId;
                        break;
                    }
                }
            }
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(background.parent as RectTransform, TouchStartPos, myCam, out Vector2 backgroundPos))
            {
                background.localPosition = backgroundPos;
            }
            knob.position = background.position;
            SetJoystickVisibility(true);
            isTouching = true;
            OnDrag(eventData);
            if (isInMouseLookMode && !JoystickThatIsCurrentlyMouseLooking)
                JoystickThatIsCurrentlyMouseLooking = this;
        }
        
        public void OnPointerUp(PointerEventData eventData)
        {
            SetJoystickVisibility(false);
            inputVector = Vector2.zero;
            UpdateVirtualAxes(Vector2.zero);
            isTouching = false;
            if (JoystickThatIsCurrentlyMouseLooking == this)
                JoystickThatIsCurrentlyMouseLooking = null;
            myTouchFingerID = -1;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!isTouching)
                return;

            myCam = ResolveCamera(eventData);
            EnsureJoystickRadius();

            Vector2 direction = eventData.position - TouchStartPos;
            inputVector = Vector2.ClampMagnitude(direction / joystickRadius, 1f);
            if (float.IsNaN(inputVector.x) || float.IsInfinity(inputVector.x))
                inputVector.x = 0f;
            if (float.IsNaN(inputVector.y) || float.IsInfinity(inputVector.y))
                inputVector.y = 0f;
            Vector2 knobPosScreenSpace = TouchStartPos + inputVector * joystickRadius;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(knob.parent as RectTransform, knobPosScreenSpace, myCam, out Vector2 knobPos))
                knob.localPosition = knobPos;
            bool isMovementJoystick = verticalAxisAction == InputManager.AxisActions.MovementVertical;
            if (Mathf.Abs(inputVector.x) < deadzone.x && Mathf.Abs(inputVector.y) < deadzone.y)
                inputVector = Vector2.zero;
            // Soft cardinal snap is touch-only; skip when sticky mode is Gamepad
            else if (isMovementJoystick
                && !AndroidXboxGamepadAdapter.IsGamepadMode
                && Mathf.Abs(inputVector.y) > 0.0001f
                && Mathf.Abs(inputVector.x) / Mathf.Abs(inputVector.y) > 2.4142f)
                inputVector.y = 0;
            else if (isMovementJoystick
                && !AndroidXboxGamepadAdapter.IsGamepadMode
                && Mathf.Abs(inputVector.x) > 0.0001f
                && Mathf.Abs(inputVector.y) / Mathf.Abs(inputVector.x) > 2.4142f)
                inputVector.x = 0;
            UpdateVirtualAxes(inputVector);
        }

        private void UpdateVirtualAxes(Vector2 inputVec)
        {
            if (isInMouseLookMode)
            {
                return;
            }
            TouchscreenInputManager.SetAxis(horizontalAxisAction, inputVec.x);
            TouchscreenInputManager.SetAxis(verticalAxisAction, inputVec.y);
        }

        private void SetJoystickVisibility(bool isVisible)
        {
            background.gameObject.SetActive(isVisible && !isInMouseLookMode);
            knob.gameObject.SetActive(isVisible && !isInMouseLookMode);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (UserInterface.HUDRestorationFlask.ContainsScreenPoint(eventData.position))
                return;
            Vector2 deltaPos = TouchStartPos - eventData.position;
            bool isWithinDeadzone = Mathf.Abs(deltaPos.x) < joystickRadius * 0.1f && Mathf.Abs(deltaPos.y) < joystickRadius * 0.1f;
            if (JoystickTapsShouldActivateCenterObject && isWithinDeadzone && Time.time-TouchStartTime < .5f)
                TouchscreenInputManager.TriggerAction(InputManager.Actions.ActivateCenterObject);
        }
        void AndroidScreenManager_ScreenResolutionChanged(Resolution newResolution)
        {
            // UpdateSizeOfRectTF(newResolution.width);
            // UpdateSizeOfRectTF(rootRectTF.rect.width);
            StartCoroutine(UpdateSizeOfRectTFCoroutine());
        }

        private IEnumerator UpdateSizeOfRectTFCoroutine()
        {
            for(int i = 0; i < 5; ++i) // one of those
            {
                UpdateSizeOfRectTF(rootRectTF.rect.width);
                yield return new WaitForEndOfFrame();
            }
            // Force radius recompute after fold/unfold resize settles
            joystickRadius = 0f;
            EnsureJoystickRadius();
        }
    }
}
