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
using System;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Utility.AssetInjection;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Implements popup window on escape during gameplay.
    /// </summary>
    public class DaggerfallPauseOptionsWindow : DaggerfallPopupWindow
    {
        #region Fields

        protected const string nativeImgName = "OPTN00I0.IMG";
        protected const int strAreYouSure = 1069;
        protected const float barMaxLength = 109.1f;

        protected Texture2D nativeTexture;
        protected Panel optionsPanel = new Panel();
        protected Panel customToolsPanel = new Panel();
        protected Panel fullScreenTick;
        protected Panel headBobbingTick;
        protected Panel musicBar;
        protected Panel soundBar;
        protected Panel detailBar;
        protected DaggerfallHUD hud;
        protected TextLabel versionTextLabel;
        protected PauseOptionsDropdown dropdown;
        protected readonly System.Collections.Generic.List<Button> customToolButtons = new System.Collections.Generic.List<Button>();

        protected readonly Color versionTextColor = new Color(0.75f, 0.75f, 0.75f, 1);
        protected readonly Color versionShadowColor = new Color(0.15f, 0.15f, 0.15f, 1);

        protected bool saveSettings = false;

        protected KeyCode toggleClosedBinding;

        #endregion

        #region Constructors

        public DaggerfallPauseOptionsWindow(IUserInterfaceManager uiManager, IUserInterfaceWindow previousWindow = null)
            : base(uiManager, previousWindow)
        {
            // Prevent duplicate close calls with base class's exitKey (Escape)
            AllowCancel = false;
        }

        #endregion

        #region Overrides

        protected override void Setup()
        {
            // Load native texture
            nativeTexture = DaggerfallUI.GetTextureFromImg(nativeImgName);
            if (!nativeTexture)
                throw new Exception("DaggerfallOptionsWindow: Could not load native texture.");

            // Always dim background
            ParentPanel.BackgroundColor = ScreenDimColor;

            // Native options panel stays at the original texture size so SAVE/LOAD/EXIT
            // hit boxes stay aligned with the vanilla art. Custom tools live in a
            // separate dark panel below the pause box with zero overlap.
            optionsPanel.HorizontalAlignment = HorizontalAlignment.Center;
            optionsPanel.Position = new Vector2(0, 18);
            Vector2 optSize = TextureReplacement.GetSize(nativeTexture, nativeImgName);
            optionsPanel.Size = optSize;
            optionsPanel.BackgroundColor = Color.black;
            optionsPanel.BackgroundTexture = nativeTexture;
            optionsPanel.BackgroundTextureLayout = BackgroundLayout.StretchToFill;
            NativePanel.Components.Add(optionsPanel);

            dropdown = new PauseOptionsDropdown(uiManager);
            ParentPanel.Components.Add(dropdown);
            RepositionPauseHamburger();

            // Exit game
            Button exitButton = DaggerfallUI.AddButton(new Rect(101, 4, 45, 16), optionsPanel);
            exitButton.OnMouseClick += ExitButton_OnMouseClick;
            exitButton.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.OptionsExit);

            // Continue
            Button continueButton = DaggerfallUI.AddButton(new Rect(76, 60, 70, 17), optionsPanel);
            continueButton.OnMouseClick += ContinueButton_OnMouseClick;
            continueButton.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.OptionsContinue);

            // Save game
            Button saveButton = DaggerfallUI.AddButton(new Rect(4, 4, 45, 16), optionsPanel);
            //saveButton.BackgroundColor = DaggerfallUI.DaggerfallUnityNotImplementedColor;
            saveButton.OnMouseClick += SaveButton_OnMouseClick;
            saveButton.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.OptionsSave);

            // Load game
            Button loadButton = DaggerfallUI.AddButton(new Rect(52, 4, 46, 16), optionsPanel);
            //loadButton.BackgroundColor = DaggerfallUI.DaggerfallUnityNotImplementedColor;
            loadButton.OnMouseClick += LoadButton_OnMouseClick;
            loadButton.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.OptionsLoad);

            // Sound Bar
            Button soundPanel = DaggerfallUI.AddButton(new Rect(6.15f, 23.20f, barMaxLength, 5.5f), optionsPanel);
            soundPanel.OnMouseClick += SoundBar_OnMouseClick;
            soundBar = DaggerfallUI.AddPanel(new Rect(0f, 1f, DaggerfallUnity.Settings.SoundVolume * barMaxLength, 3.5f), soundPanel);
            soundBar.BackgroundColor = DaggerfallUI.DaggerfallUnityDefaultCheckboxToggleColor;

            // Music Bar
            Button musicPanel = DaggerfallUI.AddButton(new Rect(6.15f, 30.85f, barMaxLength, 5.5f), optionsPanel);
            musicPanel.OnMouseClick += MusicBar_OnMouseClick;
            musicBar = DaggerfallUI.AddPanel(new Rect(0f, 1f, DaggerfallUnity.Settings.MusicVolume * barMaxLength, 3.5f), musicPanel);
            musicBar.BackgroundColor = DaggerfallUI.DaggerfallUnityDefaultCheckboxToggleColor;

            // Detail level
            Button detailButton = DaggerfallUI.AddButton(new Rect(6.15f, 39f, barMaxLength, 5.5f), optionsPanel);
            detailButton.OnMouseClick += DetailButton_OnMouseClick;
            detailBar = DaggerfallUI.AddPanel(new Rect(0f, 1f, GetDetailBarWidth(QualitySettings.GetQualityLevel()), 3.5f), detailButton);
            detailBar.BackgroundColor = DaggerfallUI.DaggerfallUnityDefaultCheckboxToggleColor;

            // Controls
            Button controlsButton = DaggerfallUI.AddButton(new Rect(5, 60, 70, 17), optionsPanel);
            controlsButton.OnMouseClick += ControlsButton_OnMouseClick;
            controlsButton.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.OptionsControls);

            // Full screen
            Button fullScreenButton = DaggerfallUI.AddButton(new Rect(5, 47, 70, 8), optionsPanel);
            fullScreenButton.OnMouseClick += FullScreenButton_OnMouseClick;
            fullScreenButton.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.OptionsFullScreen);
            fullScreenTick = DaggerfallUI.AddPanel(new Rect(64f, 3.2f, 3.7f, 3.2f), fullScreenButton);
            fullScreenTick.BackgroundColor = DaggerfallUI.DaggerfallUnityDefaultCheckboxToggleColor;
            fullScreenTick.Enabled = !DaggerfallUnity.Settings.LargeHUD;

            // Head bobbing
            Button headBobbingButton = DaggerfallUI.AddButton(new Rect(76, 47, 70, 8), optionsPanel);
            headBobbingButton.OnMouseClick += HeadBobbingButton_OnMouseClick;
            headBobbingButton.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.OptionsHeadBobbing);
            headBobbingTick = DaggerfallUI.AddPanel(new Rect(64f, 3.2f, 3.7f, 3.2f), headBobbingButton);
            headBobbingTick.BackgroundColor = DaggerfallUI.DaggerfallUnityDefaultCheckboxToggleColor;
            headBobbingTick.Enabled = DaggerfallUnity.Settings.HeadBobbing;

            // Set version text
            versionTextLabel = new TextLabel();
            versionTextLabel.Text = string.Format("{0} {1} {2}", VersionInfo.DaggerfallUnityProductName, VersionInfo.DaggerfallUnityStatus, VersionInfo.DaggerfallUnityVersion);
            versionTextLabel.TextColor = versionTextColor;
            versionTextLabel.ShadowColor = versionShadowColor;
            versionTextLabel.ShadowPosition = Vector2.one;
            versionTextLabel.HorizontalAlignment = HorizontalAlignment.Right;
            ParentPanel.Components.Add(versionTextLabel);

            // Dedicated tools column below the vanilla pause box (never covers SAVE/LOAD/EXIT/Continue)
            // Lab mode (ephemeral Playtest Lab session): 3 rows / 6 buttons.
            // Normal New/Load Game: no Visual Showcase or Playtest Lab; row 3 exports / uploads logs.
            bool labMode = AndroidPauseMenuBootstrap.IsPlaytestLabModeActive();
            // 3 rows × 16px buttons with 2px gaps — avoids crowding / clipping on Fold letterbox.
            float toolsH = 64f;
            float btnW = 92f;
            float btnH = 16f;
            float col0 = 4f;
            float col1 = 100f;
            float row0 = 4f;
            float row1 = 22f;
            float row2 = 40f;

            customToolsPanel.HorizontalAlignment = HorizontalAlignment.Center;
            customToolsPanel.Position = new Vector2(0, 18f + optSize.y + 4f);
            customToolsPanel.Size = new Vector2(Mathf.Max(optSize.x, 196f), toolsH);
            customToolsPanel.BackgroundColor = new Color(0.04f, 0.05f, 0.08f, 0.94f);
            customToolsPanel.Outline.Enabled = true;
            customToolsPanel.Outline.Color = new Color(0.75f, 0.65f, 0.3f, 0.9f);
            NativePanel.Components.Add(customToolsPanel);

            customToolButtons.Clear();
            customToolButtons.Add(AddModernPauseButton(new Vector2(col0, row0), new Vector2(btnW, btnH), "Adventurer's Guide", () =>
            {
                uiManager.PushWindow(new AdventurersGuideWindow(uiManager));
            }));
            customToolButtons.Add(AddModernPauseButton(new Vector2(col1, row0), new Vector2(btnW, btnH), "Graphics Setup", () =>
            {
                uiManager.PushWindow(new AdvancedSettingsWindow(uiManager));
            }));

            if (labMode)
            {
                customToolButtons.Add(AddModernPauseButton(new Vector2(col0, row1), new Vector2(btnW, btnH), "Visual Showcase", () =>
                {
                    uiManager.PushWindow(new VisualShowcaseWindow(uiManager));
                }));
                customToolButtons.Add(AddModernPauseButton(new Vector2(col1, row1), new Vector2(btnW, btnH), "Quest Journal", () =>
                {
                    uiManager.PushWindow(new ModernChronicleWindow(uiManager));
                }));
                customToolButtons.Add(AddModernPauseButton(new Vector2(col0, row2), new Vector2(btnW, btnH), "Bestiary", () =>
                {
                    uiManager.PushWindow(new ModernBestiaryWindow(uiManager));
                }));
                customToolButtons.Add(AddModernPauseButton(new Vector2(col1, row2), new Vector2(btnW, btnH), "Playtest Lab", () =>
                {
                    PlaytestLabLauncher.OpenLabFromPauseOrHud();
                }));
            }
            else
            {
                // Normal gameplay: Quest Journal + Bestiary (Auxiliary) on row 2, telemetry Export/Upload on row 3.
                customToolButtons.Add(AddModernPauseButton(new Vector2(col0, row1), new Vector2(btnW, btnH), "Quest Journal", () =>
                {
                    uiManager.PushWindow(new ModernChronicleWindow(uiManager));
                }));
                customToolButtons.Add(AddModernPauseButton(new Vector2(col1, row1), new Vector2(btnW, btnH), "Bestiary", () =>
                {
                    uiManager.PushWindow(new ModernBestiaryWindow(uiManager));
                }));
                customToolButtons.Add(AddModernPauseButton(new Vector2(col0, row2), new Vector2(btnW, btnH), "Export Logs", PlaytestLogActions.Export));
                customToolButtons.Add(AddModernPauseButton(new Vector2(col1, row2), new Vector2(btnW, btnH), "Upload Logs", () =>
                {
                    PlaytestLogActions.Upload(uiManager, this);
                }));
            }
        }

        Button AddModernPauseButton(Vector2 pos, Vector2 size, string label, Action action)
        {
            Button b = DaggerfallUI.AddButton(pos, size, customToolsPanel);
            b.Label.Text = label;
            b.Label.TextColor = new Color(0.95f, 0.9f, 0.7f);
            b.Label.ShadowColor = Color.clear;
            // Match modern UI typography (EB Garamond) — native-panel-sized refPx.
            ModernV7Fonts.Ensure();
            ModernV7Fonts.Apply(b, ModernV7Fonts.GaramondMedium, 10f);
            b.BackgroundColor = new Color(0.08f, 0.1f, 0.16f, 0.92f);
            b.Outline.Enabled = true;
            b.Outline.Color = new Color(0.75f, 0.65f, 0.3f, 0.8f);
            Action captured = action;
            b.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                if (captured != null)
                    captured();
            };
            return b;
        }

        void RepositionPauseHamburger()
        {
            if (dropdown == null)
                return;

            // Keep the hamburger on the far top-left of the screen so it never covers SAVE/LOAD/EXIT.
            dropdown.Position = Vector2.zero;
            for (int i = 0; i < dropdown.Components.Count; i++)
            {
                Button toggle = dropdown.Components[i] as Button;
                if (toggle != null)
                {
                    toggle.Position = new Vector2(4f, 4f);
                    break;
                }
            }
        }

        public override void OnPush()
        {
            base.OnPush();

            toggleClosedBinding = InputManager.Instance.GetBinding(InputManager.Actions.Escape);

            hud = DaggerfallUI.Instance.DaggerfallHUD;
            if (fullScreenTick != null)
                fullScreenTick.Enabled = !DaggerfallUnity.Settings.LargeHUD;
            RepositionPauseHamburger();
        }

        public override void OnReturn()
        {
            base.OnReturn();
            RepositionPauseHamburger();
            if (dropdown != null)
                dropdown.SetDropdownExpand(false);
            if (UniversalMenuGamepadNav.Instance != null)
                UniversalMenuGamepadNav.Instance.RestoreRememberedFocus(this);
        }

        public override void Update()
        {
            base.Update();

            // Update pause-persistent HUD elements. Skip vitals and active-spell
            // icons so they cannot cover SAVE/LOAD/EXIT and the pause hamburger.
            if (hud != null)
            {
                hud.LargeHUD.Update();
                hud.EscortingFaces.Update();
            }

            // Scale version text based on native panel scaling
            versionTextLabel.TextScale = NativePanel.LocalScale.x * 0.75f;
            dropdown.Scale = NativePanel.LocalScale;

            if (DaggerfallUI.Instance.HotkeySequenceProcessed == HotkeySequence.HotkeySequenceProcessStatus.NotFound)
            {
                // Toggle window closed with same hotkey used to open it
                if (InputManager.Instance.GetKeyUp(toggleClosedBinding) || InputManager.Instance.GetBackButtonUp())
                    CloseWindow();
            }
        }

        public override void Draw()
        {
            base.Draw();

            // Draw pause-persistent HUD elements (not vitals / active spells)
            if (hud != null)
            {
                hud.LargeHUD.Draw();
                hud.EscortingFaces.Draw();
            }
        }

        public override void OnPop()
        {
            base.OnPop();

            dropdown.SetDropdownExpand(false);

            if (saveSettings)
                DaggerfallUnity.Settings.SaveSettings();
        }

        #endregion

        #region Private Helpers

        private static float GetDetailBarWidth(int value)
        {
            return Mathf.Lerp(0, barMaxLength, value / (float)(QualitySettings.names.Length - 1));
        }

        #endregion

        #region Event Handlers

        private void SoundBar_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            // make it easier to max out or mute volume
            if ((position.x / barMaxLength) > 0.99f)
                position.x = barMaxLength;
            else if ((position.x / barMaxLength) < 0.01f)
                position.x = 0;
            // resize panel to where user clicked
            soundBar.Size = new Vector2(position.x, 3.5f);
            DaggerfallUnity.Settings.SoundVolume = (float)Math.Round((position.x / barMaxLength), 2);
            if (!saveSettings)
                saveSettings = true;
        }
        private void MusicBar_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            // make it easier to max out or mute volume
            if ((position.x / barMaxLength) > 0.99f)
                position.x = barMaxLength;
            else if ((position.x / barMaxLength) < 0.01f)
                position.x = 0;
            // resize panel to where user clicked
            musicBar.Size = new Vector2(position.x, 3.5f);
            DaggerfallUnity.Settings.MusicVolume = (float)Math.Round((position.x / barMaxLength), 2);
            if (!saveSettings)
                saveSettings = true;
        }

        private void DetailButton_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            int value = Mathf.RoundToInt(Mathf.Lerp(0, QualitySettings.names.Length - 1, position.x / sender.Size.x));
            detailBar.Size = new Vector2(GetDetailBarWidth(value), detailBar.Size.y);
            QualitySettings.SetQualityLevel(DaggerfallUnity.Settings.QualityLevel = value);
            GameManager.UpdateShadowDistance();
            GameManager.UpdateShadowResolution();
            GameManager.UpdateScreenOrientation();
            if (!saveSettings)
                saveSettings = true;
        }

        private void ExitButton_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            DaggerfallMessageBox confirmExitBox = new DaggerfallMessageBox(uiManager, DaggerfallMessageBox.CommonMessageBoxButtons.YesNo, strAreYouSure, this);
            confirmExitBox.OnButtonClick += ConfirmExitBox_OnButtonClick;
            confirmExitBox.Show();
        }

        private void ConfirmExitBox_OnButtonClick(DaggerfallMessageBox sender, DaggerfallMessageBox.MessageBoxButtons messageBoxButton)
        {
            sender.CloseWindow();
            if (messageBoxButton == DaggerfallMessageBox.MessageBoxButtons.Yes)
            {
                if (saveSettings)
                    DaggerfallUnity.Settings.SaveSettings();

                DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiExitGame);
                CancelWindow();
            }
        }

        private void ContinueButton_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            CancelWindow();
        }

        private void SaveButton_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            if (GameManager.Instance.SaveLoadManager.IsSavingPrevented)
                DaggerfallUI.MessageBox(TextManager.Instance.GetLocalizedText("cannotSaveNow"));
            else
                uiManager.PushWindow(UIWindowFactory.GetInstanceWithArgs(UIWindowType.UnitySaveGame, new object[] { uiManager, DaggerfallUnitySaveGameWindow.Modes.SaveGame, this, false }));
        }

        private void LoadButton_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            uiManager.PushWindow(UIWindowFactory.GetInstanceWithArgs(UIWindowType.UnitySaveGame, new object[] { uiManager, DaggerfallUnitySaveGameWindow.Modes.LoadGame, this, false }));
        }

        private void ControlsButton_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            uiManager.PostMessage(DaggerfallUIMessages.dfuiOpenControlsWindow);
        }

        private void FullScreenButton_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);

            // Fullscreen button toggles large HUD setting
            DaggerfallUnity.Settings.LargeHUD = !DaggerfallUnity.Settings.LargeHUD;
            fullScreenTick.Enabled = !DaggerfallUnity.Settings.LargeHUD;

            if (!saveSettings)
                saveSettings = true;
        }

        private void HeadBobbingButton_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            //Debug.Log("Head Bobbing clicked, position: x: " + position.x + ", y: " + position.y);
            DaggerfallUnity.Settings.HeadBobbing = !DaggerfallUnity.Settings.HeadBobbing;
            headBobbingTick.Enabled = DaggerfallUnity.Settings.HeadBobbing;
            if (!saveSettings)
                saveSettings = true;
        }

        #endregion
    }
}
