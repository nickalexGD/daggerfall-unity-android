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
    /// <summary>
    /// A joystick (or dpad) that can be added to the screen similarly to other buttons
    /// </summary>
    public class StaticTouchscreenJoystickOrDPad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IBeginDragHandler
    {
        public RectTransform background;
        public RectTransform knob;

        [Header("Input Settings")]
        public InputManager.AxisActions horizontalAxisAction = InputManager.AxisActions.MovementHorizontal;
        public InputManager.AxisActions verticalAxisAction = InputManager.AxisActions.MovementVertical;
        public float deadzone = 0.08f;
        public bool isDPad;
        public bool hideKnobWhenUntouched = true;

        public Vector2 TouchStartPos {get; private set;}

        private Vector2 inputVector;
        private float joystickRadius;
        private bool isTouching = false;
        private Camera myCam;
        private TouchscreenButton myButton;
        
        private int myTouchFingerID = -1;

        static readonly List<StaticTouchscreenJoystickOrDPad> liveJoysticks = new List<StaticTouchscreenJoystickOrDPad>(4);

        /// <summary>True while any movement StaticTouchscreenJoystickOrDPad is being dragged.</summary>
        public static bool IsMovementJoystickTouching
        {
            get
            {
                for (int i = 0; i < liveJoysticks.Count; i++)
                {
                    StaticTouchscreenJoystickOrDPad j = liveJoysticks[i];
                    if (j != null && j.enabled && j.isTouching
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
                StaticTouchscreenJoystickOrDPad j = liveJoysticks[i];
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

        private void Start()
        {
            // get refs
            myCam = ResolveCamera();
            myButton = GetComponent<TouchscreenButton>();
            if (myButton != null)
                myButton.Resized += SetJoystickRadius;
            
            // set vars
            SetJoystickRadius();
            if(hideKnobWhenUntouched)
                knob.gameObject.SetActive(false);

            ResetKnobToCenter();

            AndroidScreenManager.ScreenResolutionChanged += AndroidScreenManager_ScreenResolutionChanged;
        }
        void OnDestroy()
        {
            liveJoysticks.Remove(this);
            if(myButton)
                myButton.Resized -= SetJoystickRadius;
            AndroidScreenManager.ScreenResolutionChanged -= AndroidScreenManager_ScreenResolutionChanged;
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
            if (TouchscreenInputManager.Instance != null && TouchscreenInputManager.Instance.IsEditingControls)
                return;
            // Never block touch controls on mobile based on software cursor visibility.
            if (Cursor.visible && !Application.isMobilePlatform)
                return;

            myCam = ResolveCamera(eventData);
            TouchStartPos = eventData.position;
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

            knob.gameObject.SetActive(true);
            ResetKnobToCenter();
            isTouching = true;
            OnDrag(eventData);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (isTouching)
                OnDrag(eventData);
        }
        
        public void OnPointerUp(PointerEventData eventData)
        {
            if(hideKnobWhenUntouched && knob != null)
                knob.gameObject.SetActive(false);
            ResetKnobToCenter();
            inputVector = Vector2.zero;
            UpdateVirtualAxes(Vector2.zero);
            isTouching = false;
            myTouchFingerID = -1;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!isTouching || background == null || knob == null)
                return;
            if (TouchscreenInputManager.Instance != null && TouchscreenInputManager.Instance.IsEditingControls)
                return;

            Camera cam = ResolveCamera(eventData);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(background, eventData.position, cam, out Vector2 localPoint))
                return;

            Vector2 center = background.rect.center;
            float bgMin = Mathf.Min(background.rect.width, background.rect.height);
            float knobMin = Mathf.Min(knob.rect.width, knob.rect.height);
            float localRadius = (bgMin - knobMin) * 0.5f;
            if (localRadius < 1f)
                localRadius = Mathf.Max(1f, bgMin * 0.35f);

            Vector2 direction = localPoint - center;
            Vector2 touchVector = Vector2.ClampMagnitude(direction / localRadius, 1f);
            inputVector = isDPad ? SnapTo8Directions(touchVector) : SnapSoftlyTo8Directions(touchVector);

            if (float.IsNaN(inputVector.x) || float.IsInfinity(inputVector.x))
                inputVector.x = 0f;
            if (float.IsNaN(inputVector.y) || float.IsInfinity(inputVector.y))
                inputVector.y = 0f;

            Vector2 knobLocal = center + (isDPad ? inputVector : touchVector) * localRadius;
            if (knob.parent == background)
                knob.localPosition = new Vector3(knobLocal.x, knobLocal.y, knob.localPosition.z);
            else
                knob.position = background.TransformPoint(new Vector3(knobLocal.x, knobLocal.y, 0f));

            UpdateVirtualAxes(inputVector);
        }
        private Vector2 SnapSoftlyTo8Directions(Vector2 input)
        {
            if (Mathf.Abs(input.y) > 0.0001f && Mathf.Abs(input.x) / Mathf.Abs(input.y) > 2.4142f)
                input.y = 0;
            else if (Mathf.Abs(input.x) > 0.0001f && Mathf.Abs(input.y) / Mathf.Abs(input.x) > 2.4142f)
                input.x = 0;
            return input;
        }
        private Vector2 SnapTo8Directions(Vector2 input)
        {
            if (input.magnitude <  deadzone)
                return Vector2.zero;

            float angle = Mathf.Atan2(input.y, input.x);
            angle = Mathf.Round(angle / (Mathf.PI / 4)) * (Mathf.PI / 4);

            Vector2 snappedInput = new(Mathf.Cos(angle), Mathf.Sin(angle));
            if(Mathf.Abs(snappedInput.x) < .01f)
                snappedInput.x = 0;
            if(Mathf.Abs(snappedInput.y) < .01f)
                snappedInput.y = 0;

            return snappedInput;
        }
        private void SetJoystickRadius()
        {
            if (background == null || knob == null)
                return;
            myCam = ResolveCamera();
            knob.sizeDelta = background.sizeDelta * 0.6f;
            Rect joystickRect = UnityUIUtils.GetScreenspaceRect(background, myCam);
            Rect knobRect = UnityUIUtils.GetScreenspaceRect(knob, myCam);
            joystickRadius = joystickRect.width / 2f - knobRect.width / 2f;
            if (joystickRadius <= 1f)
                joystickRadius = Mathf.Max(40f, Screen.height * 0.08f);
        }
        private void ResetKnobToCenter()
        {
            if (background == null || knob == null)
                return;
            Vector2 center = background.rect.center;
            if (knob.parent == background)
                knob.localPosition = new Vector3(center.x, center.y, knob.localPosition.z);
            else
                knob.position = background.TransformPoint(new Vector3(center.x, center.y, 0f));
        }
        private void UpdateVirtualAxes(Vector2 inputVec)
        {
            float sensitivityH = myButton ? myButton.JoystickSensitivityHorizontal : 1f;
            float sensitivityV = myButton ? myButton.JoystickSensitivityVertical : 1f;
            TouchscreenInputManager.SetAxis(horizontalAxisAction, inputVec.x * sensitivityH);
            TouchscreenInputManager.SetAxis(verticalAxisAction, inputVec.y * sensitivityV);
        }
        void AndroidScreenManager_ScreenResolutionChanged(Resolution newResolution)
        {
            SetJoystickRadius();
        }
    }
}
