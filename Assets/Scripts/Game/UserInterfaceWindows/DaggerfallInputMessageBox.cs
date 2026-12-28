// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity
// Original Author: Lypyl (lypyl@dfworkshop.net)
// Contributors:
//
// Notes:
// Format:
//
//     Multiline Text Label (optional)
//      :::                 :::
//      :::TextPanelDistance:::
//      :::                 :::
//     Text Label (prompt):::InputDistance:::Text Input Box

using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.UserInterface;
using UnityEngine;
using System;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// General purpose pop-up window for displaying a message with an input text box.
    /// </summary>
    public class DaggerfallInputMessageBox : DaggerfallPopupWindow
    {
        private Panel messagePanel = new Panel();
        private Panel textPanel = new Panel();
        private MultiFormatTextLabel multiLineLabel = new MultiFormatTextLabel();
        private TextBox textBox = new TextBox();
        private TextLabel textBoxLabel = new TextLabel();
        private Color parentPanelColor = Color.clear;

        private int textPanelDistanceX = 0;             //horizontal distance between the text prompt / input & the multiline label
        private int textPanelDistanceY = 12;            //vertical distance between the text prompt / input & the multiline label  
        private int inputDistanceX = 0;                 //horizontal distance between the input label & input box
        private int inputDistanceY = 0;                 //vertical distance between the input label & input box
        private bool useParchmentStyle = true;          //if true, box will use PopupStyle Parchment background
        private bool clickAnywhereToClose = false;
        private bool showAtTopOfScreen = false;
        private bool allowIME = true;

        // Android Wave 1: opaque controller hint strip on the letterbox ParentPanel.
        private Panel controllerHintBar;
        private Panel controllerHintAccent;
        private TextLabel controllerHintLabel;
        private bool autoOpenedKeyboard;

        IMECompositionMode prevIME;

        static readonly Color HintBg = new Color(0.07f, 0.07f, 0.09f, 1.0f);
        static readonly Color HintGold = new Color(0.85f, 0.68f, 0.25f, 0.85f);
        static readonly Color HintText = new Color(0.95f, 0.92f, 0.78f, 1f);

        public bool ClickAnywhereToClose
        {
            get { return clickAnywhereToClose; }
            set { clickAnywhereToClose = value; }
        }

        public int TextPanelDistanceY
        {
            get { return textPanelDistanceY; }
            set { textPanelDistanceY = value; }
        }

        public int TextPanelDistanceX
        {
            get { return textPanelDistanceX; }
            set { textPanelDistanceX = value; }
        }

        public int InputDistanceX
        {
            get { return inputDistanceX; }
            set { inputDistanceX = value; }
        }

        public int InputDistanceY
        {
            get { return inputDistanceY; }
            set { inputDistanceY = value; }
        }

        public TextBox TextBox
        {
            get { return textBox; }
        }

        public bool AllowIME
        {
            get => allowIME;
            set => allowIME = value;
        }

        //public int MinWidth
        //{
        //    get { return minWidth; }
        //    set { minWidth = value; }
        //}

        public Color ParentPanelColor
        {
            get { return parentPanelColor; }
            set { parentPanelColor = value; this.ParentPanel.BackgroundColor = value; }
        }

        public DaggerfallInputMessageBox(IUserInterfaceManager uiManager, DaggerfallBaseWindow previous = null)
            : base(uiManager, previous)
        {
        }

        public DaggerfallInputMessageBox(
            IUserInterfaceManager uiManager,
            int textId,
            int maxCharacters = 31,
            string textBoxLabel = null,
            bool useParchmentBackGround = true,
            bool showAtTopOfScreen = false,
            UserInterfaceWindow previous = null)
            : base(uiManager, previous)
        {
            this.textBox.MaxCharacters = maxCharacters;
            this.useParchmentStyle = useParchmentBackGround;
            this.SetTextBoxLabel(textBoxLabel);
            this.showAtTopOfScreen = showAtTopOfScreen;
            SetupBox(textId);
        }

        public DaggerfallInputMessageBox(
            IUserInterfaceManager uiManager,
            TextFile.Token[] textTokens,
            int maxCharacters = 31,
            string textBoxLabel = null,
            bool useParchmentBackGround = true,
            UserInterfaceWindow previous = null)
            : base(uiManager, previous)
        {
            this.textBox.MaxCharacters = maxCharacters;
            this.useParchmentStyle = useParchmentBackGround;
            this.SetTextBoxLabel(textBoxLabel);
            SetupBox(textTokens);
        }

        protected override void Setup()
        {
            base.Setup();

            allowFreeScaling = false;

            if (useParchmentStyle)
                DaggerfallUI.Instance.SetDaggerfallPopupStyle(DaggerfallUI.PopupStyle.Parchment, messagePanel);

            messagePanel.HorizontalAlignment = HorizontalAlignment.Center;
            if (showAtTopOfScreen)
                messagePanel.VerticalAlignment = VerticalAlignment.Top;
            else
                messagePanel.VerticalAlignment = VerticalAlignment.Middle;
            messagePanel.OnMouseClick += MessagePanel_OnMouseClick;
            NativePanel.Components.Add(messagePanel);

            multiLineLabel.HorizontalAlignment = HorizontalAlignment.Center;
            if (showAtTopOfScreen)
                multiLineLabel.VerticalAlignment = VerticalAlignment.Top;
            else
                multiLineLabel.VerticalAlignment = VerticalAlignment.Middle;
            messagePanel.Components.Add(multiLineLabel);

            messagePanel.Components.Add(textPanel);
            textPanel.Components.Add(textBoxLabel);
            textPanel.Components.Add(textBox);
            // Tap the text field / prompt area to open the Android touch keyboard even with a pad attached.
            textBox.OnMouseClick += TextBox_OnMouseClick;
            textPanel.OnMouseClick += TextBox_OnMouseClick;
            ParentPanel.BackgroundColor = ParentPanelColor;
            UpdatePanelSizes();
            EnsureControllerHint();
        }

        public override void OnPush()
        {
            base.OnPush();

            if (allowIME)
            {
                // Enable IME composition during input
                prevIME = Input.imeCompositionMode;
                Input.imeCompositionMode = IMECompositionMode.On;
            }

            autoOpenedKeyboard = false;
#if UNITY_ANDROID || UNITY_EDITOR
            // Auto-open the Android touch keyboard when touch/mobile input is available,
            // without blocking later controller A/Start confirm.
            TryAutoOpenTouchKeyboard();
#endif
            EnsureControllerHint();
            RefreshControllerHint();
        }

        public override void OnPop()
        {
            base.OnPop();

            if (allowIME)
            {
                // Restore previous IME composition mode
                Input.imeCompositionMode = prevIME;
            }

#if UNITY_ANDROID || UNITY_EDITOR
            if (TouchscreenKeyboardManager.Instance != null)
                TouchscreenKeyboardManager.Instance.ToggleKeyboardOff();
#endif
            if (controllerHintBar != null)
                controllerHintBar.Enabled = false;
        }

        public void Show()
        {
            uiManager.PushWindow(this);
        }

        public override void Update()
        {
            base.Update();

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || TouchscreenKeyboardManager.SubmittedInput)
            {
                ConfirmInput();
                return;
            }

#if UNITY_ANDROID || UNITY_EDITOR
            HandleAndroidController();
            RefreshControllerHint();
#endif
        }

        void HandleAndroidController()
        {
            bool padActive = AndroidXboxGamepadAdapter.IsGamepadConnected
                || AndroidXboxGamepadAdapter.HasRecentGamepadActivity;
            if (!padActive)
                return;

            // Do not fight the on-screen keyboard while it is actively editing.
            if (TouchscreenKeyboardManager.Instance != null && TouchscreenKeyboardManager.Instance.IsKeyboardActive)
                return;

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA)
                || AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxStart))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxA);
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxStart);
                ConfirmInput();
                return;
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxB);
                if (InputManager.Instance != null)
                    InputManager.Instance.ConsumeBackButton();
                CancelInput();
                return;
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxY);
                OpenTouchKeyboard();
            }
        }

        void ConfirmInput()
        {
            ReturnPlayerInputEvent(this, textBox.Text);
        }

        void CancelInput()
        {
            // Close without raising OnGotUserInput so rename/craft callers keep the prior name.
            CloseWindow();
            DaggerfallUI.Instance.timeClosedInputMessageBox = Time.realtimeSinceStartup;
        }

        void TryAutoOpenTouchKeyboard()
        {
            if (autoOpenedKeyboard)
                return;
            // Open when touch is the active mode OR a touchscreen keyboard manager exists on device.
            bool touchAvailable = AndroidXboxGamepadAdapter.IsTouchMode
                || AndroidXboxGamepadAdapter.HasRecentTouchActivity
                || Application.isMobilePlatform;
            if (!touchAvailable)
                return;
            OpenTouchKeyboard();
            autoOpenedKeyboard = true;
        }

        void OpenTouchKeyboard()
        {
            if (textBox == null)
                return;
            textBox.SetFocus();
#if UNITY_ANDROID || UNITY_EDITOR
            if (TouchscreenKeyboardManager.Instance != null)
                TouchscreenKeyboardManager.Instance.ToggleKeyboardOn(textBox);
#endif
        }

        void EnsureControllerHint()
        {
            if (ParentPanel == null)
                return;

            if (controllerHintBar != null && controllerHintBar.Parent == ParentPanel)
                return;

            if (controllerHintBar != null && controllerHintBar.Parent != null)
            {
                Panel oldParent = controllerHintBar.Parent as Panel;
                if (oldParent != null)
                    oldParent.Components.Remove(controllerHintBar);
            }

            controllerHintBar = new Panel
            {
                BackgroundColor = HintBg,
                HorizontalAlignment = HorizontalAlignment.None,
                VerticalAlignment = VerticalAlignment.None,
                Position = Vector2.zero,
                Enabled = false
            };
            controllerHintAccent = new Panel
            {
                BackgroundColor = HintGold,
                Position = Vector2.zero
            };
            controllerHintBar.Components.Add(controllerHintAccent);
            controllerHintLabel = new TextLabel
            {
                TextColor = HintText,
                ShadowColor = Color.clear,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Middle,
                Text = "A / Start Confirm   Y Keyboard   B Cancel"
            };
            controllerHintBar.Components.Add(controllerHintLabel);
            ParentPanel.Components.Add(controllerHintBar);
        }

        void RefreshControllerHint()
        {
            EnsureControllerHint();
            if (controllerHintBar == null || controllerHintLabel == null || ParentPanel == null)
                return;

            bool controllerUi = (AndroidXboxGamepadAdapter.IsGamepadConnected
                    || AndroidXboxGamepadAdapter.HasRecentGamepadActivity)
                && !AndroidXboxGamepadAdapter.IsTouchMode
                && !AndroidXboxGamepadAdapter.HasRecentTouchActivity;

            if (!controllerUi)
            {
                controllerHintBar.Enabled = false;
                return;
            }

            float parentW = ParentPanel.Size.x;
            float parentH = ParentPanel.Size.y;
            if (parentW < 8f || parentH < 8f)
            {
                Rect r = ParentPanel.Rectangle;
                parentW = r.width;
                parentH = r.height;
            }

            float barH = Mathf.Clamp(parentH * 0.09f, 16f, 28f);
            float barY = parentH - barH;
            controllerHintBar.Enabled = true;
            controllerHintBar.BackgroundColor = HintBg;
            controllerHintBar.Position = new Vector2(0f, barY);
            controllerHintBar.Size = new Vector2(parentW, barH);

            float accentH = Mathf.Clamp(barH * 0.08f, 1.5f, 2f);
            if (controllerHintAccent != null)
            {
                controllerHintAccent.Position = new Vector2(0f, 0f);
                controllerHintAccent.Size = new Vector2(parentW, accentH);
            }

            const string hint = "A / Start Confirm   Y Keyboard   B Cancel";
            float textScale = Mathf.Max(0.75f, 0.75f);
            float maxScaleForHeight = Mathf.Max(0.75f, ((barH - accentH) * 0.42f) / 7f);
            textScale = Mathf.Clamp(textScale, 0.75f, Mathf.Min(3.5f, maxScaleForHeight));

            controllerHintLabel.Text = hint;
            controllerHintLabel.TextScale = textScale;
            float maxW = Mathf.Max(8f, parentW - 24f);
            float textW = controllerHintLabel.TextWidth > 0
                ? controllerHintLabel.TextWidth
                : hint.Length * 5.5f * textScale;
            if (textW > maxW && textW > 0.01f)
            {
                textScale = Mathf.Max(0.75f, textScale * (maxW / textW));
                controllerHintLabel.TextScale = textScale;
                controllerHintLabel.Text = hint;
            }
            controllerHintLabel.Position = new Vector2(0f, accentH * 0.5f);
        }

        private void SetupBox(int textId)
        {
            SetTextTokens(textId);
        }

        private void SetupBox(TextFile.Token[] tokens)
        {
            if (tokens != null)
                SetTextTokens(tokens);
        }

        public void SetTextTokens(TextFile.Token[] tokens, IMacroContextProvider mcp = null)
        {
            MacroHelper.ExpandMacros(ref tokens, mcp);
            multiLineLabel.SetText(tokens);
        }

        public void SetTextTokens(int id, IMacroContextProvider mcp = null)
        {

            TextFile.Token[] tokens = DaggerfallUnity.Instance.TextProvider.GetRSCTokens(id);
            SetTextTokens(tokens, mcp);
        }

        public void SetTextBoxLabel(string label)
        {
            if (label == null)
                return;
            textBoxLabel.Text = label;
        }

        private void UpdatePanelSizes()
        {
            int minimum = 44;

            float width = textBox.WidthOverride;
            if (width <= 0)
                width = (Mathf.Max(multiLineLabel.Size.x + messagePanel.LeftMargin + messagePanel.RightMargin, (textBoxLabel.Size.x + inputDistanceX + textBox.MaxSize.x)));

            if (width > minimum)
                width = (float)Math.Ceiling(width / 22) * 22;
            else
                width = minimum;

            float height = (messagePanel.TopMargin + multiLineLabel.Size.y + textPanelDistanceY + messagePanel.BottomMargin);

            if (height > minimum)
                height = (float)Math.Ceiling(height / 22) * 22;
            else
                height = minimum;

            messagePanel.Size = new Vector2(width, height);
            textBoxLabel.Position = new Vector2(textPanelDistanceX, multiLineLabel.Position.y + multiLineLabel.Size.y + textPanelDistanceY);
            textBox.Position = new Vector2(textBoxLabel.Position.x + textBoxLabel.Size.x + inputDistanceX, textBoxLabel.Position.y + inputDistanceY);
        }

        private void MessagePanel_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            if (clickAnywhereToClose)
            {
                ReturnPlayerInputEvent(this, textBox.Text);
            }
        }

        private void TextBox_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            OpenTouchKeyboard();
        }

        /// <summary>
        /// Handles event from textbox on user finishing entering input.
        /// </summary>
        /// <param name="textBox"></param>
        /// <param name="text"></param>
        public void textBox_OnAcceptUserInputHandler(TextBox textBox, string text)
        {
            ReturnPlayerInputEvent(this, text);
        }

        /// <summary>
        /// Signature for listening to the input received by a <see cref="DaggerfallInputMessageBox"/>.
        /// </summary>
        /// <param name="sender">The instance that received the input.</param>
        /// <param name="input">Content of the input text box.</param>
        public delegate void OnReturnPlayerInputHandler(DaggerfallInputMessageBox sender, string input);

        /// <summary>
        /// Raised when the <see cref="DaggerfallInputMessageBox"/> window is closed.
        /// </summary>
        public event OnReturnPlayerInputHandler OnGotUserInput;

        private void ReturnPlayerInputEvent(DaggerfallInputMessageBox sender, string userInput)
        {
            CloseWindow();
            DaggerfallUI.Instance.timeClosedInputMessageBox = Time.realtimeSinceStartup;
            if (OnGotUserInput != null)
                OnGotUserInput(sender, userInput);
        }
    }
}
