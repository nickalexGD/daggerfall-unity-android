// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity
// Original Author: Michael Rauter (a.k.a. Nystul)
// Contributors:    
// 
// Notes:
//

using UnityEngine;
using System;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Implements indoor and dungeon automap window window.
    /// </summary>
    public class DaggerfallExteriorAutomapWindow : DaggerfallPopupWindow
    {
        const int toolTipDelay = 1; // delay in seconds before button tooltips are shown        

        const float minTextScaleNameplates = 1.4f; // minimum text scale for nameplates
        const float textScaleNameplates = 60.0f; // text scale factor to specify how large in general nameplates' text is rendered (text size is also affected by zoom level)

        const float scrollLeftRightSpeed = 100.0f; // left mouse on button arrow left/right makes geometry move with this speed
        const float scrollUpDownSpeed = 100.0f; // left mouse on button arrow up/down makes geometry move with this speed
        const float moveUpstairsDownstairsSpeed = 500.0f; // left mouse on button upstairs/downstairs makes geometry move with this speed
        const float rotateSpeed = 150.0f; // left mouse on button rotate left/rotate right makes geometry rotate around the rotation pivot axis with this speed
        const float zoomSpeed = 50.0f; // zoom with this speed when keyboard hotkey is pressed        
        const float zoomSpeedMouseWheel = 2.0f; // mouse wheel inside main area of the automap window will zoom with this speed
        const float dragSpeed = 0.00345f; //= 0.002f; // hold left mouse button down and move mouse to move geometry with this speed
        const float dragRotateSpeed = 5.0f; // hold right mouse button down and move left/right to rotate geometry with this speed        
        //const float dragZoomSpeed = 0.007f; // hold right mouse button down and move up/down to zoom in/out

        const float maxZoom = 25.0f; // the minimum external automap camera height
        const float minZoom = 250.0f; // the maximum external automap camera height
        // button definitions
        protected Button gridButton;
        protected Button forwardButton;
        protected Button backwardButton;
        protected Button leftButton;
        protected Button rightButton;
        protected Button rotateLeftButton;
        protected Button rotateRightButton;
        protected Button upstairsButton;
        protected Button downstairsButton;

        // Handle toggle closing
        KeyCode automapBinding = KeyCode.None;
        bool isCloseWindowDeferred = false;
        readonly KeyCode fallbackKey = KeyCode.Home;

        // definitions of hotkey sequences
        HotkeySequence HotkeySequence_FocusPlayerPosition;
        HotkeySequence HotkeySequence_ResetView;      
        HotkeySequence HotkeySequence_SwitchToNextExteriorAutomapViewMode;
        HotkeySequence HotkeySequence_SwitchToExteriorAutomapViewModeOriginal;
        HotkeySequence HotkeySequence_SwitchToExteriorAutomapViewModeExtra;
        HotkeySequence HotkeySequence_SwitchToExteriorAutomapViewModeAll;
        HotkeySequence HotkeySequence_SwitchToExteriorAutomapBackgroundOriginal;
        HotkeySequence HotkeySequence_SwitchToExteriorAutomapBackgroundAlternative1;
        HotkeySequence HotkeySequence_SwitchToExteriorAutomapBackgroundAlternative2;
        HotkeySequence HotkeySequence_SwitchToExteriorAutomapBackgroundAlternative3;
        HotkeySequence HotkeySequence_MoveLeft;
        HotkeySequence HotkeySequence_MoveRight;
        HotkeySequence HotkeySequence_MoveForward;
        HotkeySequence HotkeySequence_MoveBackward;
        HotkeySequence HotkeySequence_MoveToWestLocationBorder;
        HotkeySequence HotkeySequence_MoveToEastLocationBorder;
        HotkeySequence HotkeySequence_MoveToNorthLocationBorder;
        HotkeySequence HotkeySequence_MoveToSouthLocationBorder;
        HotkeySequence HotkeySequence_RotateLeft;
        HotkeySequence HotkeySequence_RotateRight;
        HotkeySequence HotkeySequence_RotateAroundPlayerPosLeft;
        HotkeySequence HotkeySequence_RotateAroundPlayerPosRight;
        HotkeySequence HotkeySequence_Upstairs;
        HotkeySequence HotkeySequence_Downstairs;
        HotkeySequence HotkeySequence_ZoomIn;
        HotkeySequence HotkeySequence_ZoomOut;
        HotkeySequence HotkeySequence_MaxZoom1;
        HotkeySequence HotkeySequence_MinZoom1;
        HotkeySequence HotkeySequence_MinZoom2;
        HotkeySequence HotkeySequence_MaxZoom2;

        const string nativeImgName = "AMAP00I0.IMG";
        const string nativeImgNameCaption = "TOWN00I0.IMG";

        ExteriorAutomap exteriorAutomap = null; // used to communicate with ExteriorAutomap class

        GameObject gameobjectExteriorAutomap = null; // used to hold reference to instance of GameObject "ExteriorAutomap" (which has script Game/ExteriorAutomap.cs attached)

        Camera cameraExteriorAutomap = null; // camera for exterior automap camera

        //float locationSizeBasedStartZoomMultiplier = 10.0f; // the zoom multiplier based on location size used as starting zoom
        float startZoomMultiplier; // the default zoom level multiplier
        bool resetZoomLevelOnNewLocation; // flag to indicate if zoom level should be reset on changing location/when a new location is loaded

        float zoomLevel = -1.0f; // the camera zoom level, -1.0 indicates uninitialized

        Panel dummyPanelAutomap = null; // used to determine correct render panel position
        Panel panelRenderAutomap = null; // level geometry is rendered into this panel
        Rect oldPositionNativePanel;
        Vector2 oldMousePosition; // old mouse position used to determine offset of mouse movement since last time used for for drag and drop functionality
        Rect? oldCustomScreenRect = null;

        Panel dummyPanelCompass = null; // used to determine correct compass position

        Panel panelCaption = null; // used to place and show caption label

        ToolTip buttonToolTip = null;

        protected Panel panelTempleColor;
        protected Panel panelShopColor;
        protected Panel panelTavernColor;
        protected Panel panelHouseColor;

        // Gamepad mode: opaque cover over classic mouse chrome + ParentPanel letterbox legend.
        Panel controllerChromeCover;
        TextLabel controllerChromeLabel;
        Panel controllerLegendBar;
        Panel controllerLegendAccent;
        TextLabel controllerLegendRow1;
        TextLabel controllerLegendRow2;
        bool controllerLegendAdded;
        bool lastControllerChromeGamepad;

        // Top overlay on ParentPanel (after panelRenderAutomap) so sidebar / filter chips
        // always draw above map building geometry.
        Panel modernTopOverlay;

        /// <summary>
        /// ScaleToFit overlay matching NativePanel, drawn above the automap render panel.
        /// ModernTownMapController parents directory + filter chips here.
        /// </summary>
        public Panel ModernTopOverlay
        {
            get { return modernTopOverlay; }
        }

        // these boolean flags are used to indicate which mouse button was pressed over which gui button/element - these are set in the event callbacks
        bool leftMouseDownOnPanelAutomap = false;
        bool rightMouseDownOnPanelAutomap = false;
        bool leftMouseDownOnForwardButton = false;
        bool rightMouseDownOnForwardButton = false;
        bool leftMouseDownOnBackwardButton = false;
        bool rightMouseDownOnBackwardButton = false;
        bool leftMouseDownOnLeftButton = false;
        bool rightMouseDownOnLeftButton = false;
        bool leftMouseDownOnRightButton = false;
        bool rightMouseDownOnRightButton = false;
        bool leftMouseDownOnRotateLeftButton = false;
        bool rightMouseDownOnRotateLeftButton = false;
        bool leftMouseDownOnRotateRightButton = false;
        bool rightMouseDownOnRotateRightButton = false;
        bool leftMouseDownOnUpstairsButton = false;
        bool leftMouseDownOnDownstairsButton = false;
        bool rightMouseDownOnUpstairsButton = false;
        bool rightMouseDownOnDownstairsButton = false;
        bool alreadyInMouseDown = false;
        bool alreadyInRightMouseDown = false;
        bool InDragMode() { return leftMouseDownOnPanelAutomap || rightMouseDownOnPanelAutomap; }

        Texture2D nativeTexture; // background image will be stored in this Texture2D

        Color[] backgroundOriginal; // texture with orignial background will be stored in here
        Color[] backgroundAlternative1; // texture with first alternative background will be stored in here
        Color[] backgroundAlternative2; // texture with second alternative background will be stored in here
        Color[] backgroundAlternative3; // texture with third alternative background will be stored in here

        HUDCompass compass = null;

        RenderTexture renderTextureExteriorAutomap = null; // render texture in which exterior automap camera will render into
        Texture2D textureExteriorAutomap = null; // unused: panel draws RenderTexture via BackgroundTextureOverride (kept for cleanup safety)

        Texture2D textureBackgroundAlternative1;
        Texture2D textureBackgroundAlternative2;
        Texture2D textureBackgroundAlternative3;

        int renderTextureExteriorAutomapDepth = 16;
        int oldRenderTextureExteriorAutomapWidth; // used to store previous width of exterior automap render texture to react to changes to NativePanel's size and react accordingly by setting texture up with new widht and height again
        int oldRenderTextureExteriorAutomapHeight; // used to store previous height of exterior automap render texture to react to changes to NativePanel's size and react accordingly by setting texture up with new widht and height again

        ToolTip nameplateToolTip = null; // used for tooltip when hovering over building nameplates

        int nameplateOffsetFrameCounter = 0; // throttle ComputeNameplateOffsets during active drag/pan
        bool wasActivelyDraggingOrPanning = false; // detect drag/stick release for a final clean nameplate pass

        bool isSetup = false;        

        public Panel PanelRenderAutomap
        {
            get { return panelRenderAutomap; }
        }        

        public DaggerfallExteriorAutomapWindow(IUserInterfaceManager uiManager)
            : base(uiManager)
        {
            // Prevent duplicate close calls with base class's exitKey (Escape)
            AllowCancel = false;
        }

        /// <summary>
        /// sets up hotkey sequences (tests for automap open key and uses fallback key for actions that are assigned to the same key)
        /// </summary>
        private void SetupHotkeySequences()
        {
            HotkeySequence_FocusPlayerPosition = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapFocusPlayerPosition);
            HotkeySequence_ResetView = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapResetView);
            HotkeySequence_SwitchToNextExteriorAutomapViewMode = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapSwitchToNextExteriorAutomapViewMode);
            HotkeySequence_SwitchToExteriorAutomapViewModeOriginal = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapSwitchToExteriorAutomapViewModeOriginal);
            HotkeySequence_SwitchToExteriorAutomapViewModeExtra = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapSwitchToExteriorAutomapViewModeExtra);
            HotkeySequence_SwitchToExteriorAutomapViewModeAll = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapSwitchToExteriorAutomapViewModeAll);
            HotkeySequence_SwitchToExteriorAutomapBackgroundOriginal = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapSwitchToExteriorAutomapBackgroundOriginal);
            HotkeySequence_SwitchToExteriorAutomapBackgroundAlternative1 = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapSwitchToExteriorAutomapBackgroundAlternative1);
            HotkeySequence_SwitchToExteriorAutomapBackgroundAlternative2 = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapSwitchToExteriorAutomapBackgroundAlternative2);
            HotkeySequence_SwitchToExteriorAutomapBackgroundAlternative3 = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapSwitchToExteriorAutomapBackgroundAlternative3);
            HotkeySequence_MoveLeft = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapMoveLeft);
            HotkeySequence_MoveRight = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapMoveRight);
            HotkeySequence_MoveForward = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapMoveForward);
            HotkeySequence_MoveBackward = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapMoveBackward);
            HotkeySequence_MoveToWestLocationBorder = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapMoveToWestLocationBorder);
            HotkeySequence_MoveToEastLocationBorder = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapMoveToEastLocationBorder);
            HotkeySequence_MoveToNorthLocationBorder = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapMoveToNorthLocationBorder);
            HotkeySequence_MoveToSouthLocationBorder = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapMoveToSouthLocationBorder);
            HotkeySequence_RotateLeft = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapRotateLeft);
            HotkeySequence_RotateRight = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapRotateRight);
            HotkeySequence_RotateAroundPlayerPosLeft = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapRotateAroundPlayerPosLeft);
            HotkeySequence_RotateAroundPlayerPosRight = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapRotateAroundPlayerPosRight);
            HotkeySequence_Upstairs = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapUpstairs);
            HotkeySequence_Downstairs = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapDownstairs);
            HotkeySequence_ZoomIn = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapZoomIn);
            HotkeySequence_ZoomOut = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapZoomOut);
            HotkeySequence_MaxZoom1 = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapMaxZoom1);
            HotkeySequence_MinZoom1 = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapMinZoom1);
            HotkeySequence_MinZoom2 = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapMinZoom2);
            HotkeySequence_MaxZoom2 = ShortcutOrFallback(DaggerfallShortcut.Buttons.ExtAutomapMaxZoom2);
        }

        private HotkeySequence ShortcutOrFallback(DaggerfallShortcut.Buttons button)
        {
            HotkeySequence hotkeySequence = DaggerfallShortcut.GetBinding(button);
            if (hotkeySequence.IsSameKeyCode(automapBinding))
                return hotkeySequence.WithKeyCode(fallbackKey);
            else
                return hotkeySequence;
        }

        /// <summary>
        /// updates button tool tip texts (with dynamic hotkey mappings)
        /// </summary>
        private void UpdateButtonToolTipsText()
        {
            gridButton.ToolTipText = String.Format(TextManager.Instance.GetLocalizedText("exteriorAutomapToolTipTextGridButton"), HotkeySequence_SwitchToNextExteriorAutomapViewMode, HotkeySequence_SwitchToExteriorAutomapViewModeOriginal, HotkeySequence_SwitchToExteriorAutomapViewModeExtra, HotkeySequence_SwitchToExteriorAutomapViewModeAll, HotkeySequence_SwitchToExteriorAutomapBackgroundOriginal, HotkeySequence_SwitchToExteriorAutomapBackgroundAlternative1, HotkeySequence_SwitchToExteriorAutomapBackgroundAlternative2, HotkeySequence_SwitchToExteriorAutomapBackgroundAlternative3);
            forwardButton.ToolTipText = String.Format(TextManager.Instance.GetLocalizedText("exteriorAutomapToolTipForwardButton"), HotkeySequence_MoveForward, HotkeySequence_MoveToNorthLocationBorder);
            backwardButton.ToolTipText = String.Format(TextManager.Instance.GetLocalizedText("exteriorAutomapToolTipBackwardButton"), HotkeySequence_MoveBackward, HotkeySequence_MoveToSouthLocationBorder);
            leftButton.ToolTipText = String.Format(TextManager.Instance.GetLocalizedText("exteriorAutomapToolTipLeftButton"), HotkeySequence_MoveLeft, HotkeySequence_MoveToWestLocationBorder);
            rightButton.ToolTipText = String.Format(TextManager.Instance.GetLocalizedText("exteriorAutomapToolTipRightButton"), HotkeySequence_MoveRight, HotkeySequence_MoveToEastLocationBorder);
            rotateLeftButton.ToolTipText = String.Format(TextManager.Instance.GetLocalizedText("exteriorAutomapToolTipRotateLeftButton"), HotkeySequence_RotateLeft, HotkeySequence_RotateAroundPlayerPosLeft);
            rotateRightButton.ToolTipText = String.Format(TextManager.Instance.GetLocalizedText("exteriorAutomapToolTipRotateRightButton"), HotkeySequence_RotateRight, HotkeySequence_RotateAroundPlayerPosRight);
            upstairsButton.ToolTipText = String.Format(TextManager.Instance.GetLocalizedText("exteriorAutomapToolTipUpstairsButton"), HotkeySequence_ZoomIn);
            downstairsButton.ToolTipText = String.Format(TextManager.Instance.GetLocalizedText("exteriorAutomapToolTipDownstairsButton"), HotkeySequence_ZoomOut);
            dummyPanelCompass.ToolTipText = String.Format(TextManager.Instance.GetLocalizedText("exteriorAutomapToolTipPanelCompass"), HotkeySequence_FocusPlayerPosition, HotkeySequence_ResetView);
        }

        /// <summary>
        /// initial window setup of the automap window
        /// </summary>
        protected override void Setup()
        {           
            //ImgFile imgFile = null;
            //DFBitmap bitmap = null;

            if (isSetup) // don't setup twice!
                return;

            InitGlobalResources(); // initialize gameobjectAutomap, daggerfallExteriorAutomap and layerAutomap

            // set transform of gameobjectExteriorAutomap to zero so that all camera dependent actions in its future camera child work correctly
            // (null-guard: still create Exit button / UI below even if ExteriorAutomap is missing)
            if (gameobjectExteriorAutomap != null)
            {
                gameobjectExteriorAutomap.transform.position = Vector3.zero;
                gameobjectExteriorAutomap.transform.rotation = Quaternion.Euler(Vector3.zero);
            }

            // Load native texture
            nativeTexture = DaggerfallUI.GetTextureFromImg(nativeImgName, TextureFormat.ARGB32, false);
            nativeTexture.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            if (!nativeTexture)
                throw new Exception("DaggerfallExteriorAutomapWindow: Could not load native texture (AMAP00I0.IMG).");

            // Load caption line
            Texture2D nativeTextureCaption = DaggerfallUI.GetTextureFromImg(nativeImgNameCaption, TextureFormat.ARGB32, true);
            nativeTextureCaption.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            if (!nativeTextureCaption)
                throw new Exception("DaggerfallExteriorAutomapWindow: Could not load native texture (TOWN00I0.IMG).");

            Rect rectPanelCaption = new Rect();
            rectPanelCaption.position = new Vector2(0, 200 - 10);
            rectPanelCaption.size = new Vector2(320, 10);
            panelCaption = DaggerfallUI.AddPanel(rectPanelCaption, NativePanel);

            SetupCaptionColors(nativeTextureCaption);

            // set caption line in bottom part of exterior automap window background image texture
            panelCaption.BackgroundTexture = nativeTextureCaption;

            // store background graphics from from background image            
            int width = (int)(320 * (nativeTexture.width / 320f));
            int height = (int)((200 - 29) * (nativeTexture.height / 200f));
            backgroundOriginal = nativeTexture.GetPixels((int)(0 * (nativeTexture.width / 320f)), (int)(29 * (nativeTexture.height / 200f)), width, height);

            backgroundAlternative1 = new Color[backgroundOriginal.Length];
            for (int i = 0; i < backgroundOriginal.Length; ++i)
            {
                backgroundAlternative1[i].r = 0.0f;
                backgroundAlternative1[i].g = 0.0f;
                backgroundAlternative1[i].b = 0.0f;
                backgroundAlternative1[i].a = 1.0f;
            }
            textureBackgroundAlternative1 = new Texture2D(width, height, TextureFormat.ARGB32, false);
            textureBackgroundAlternative1.SetPixels(backgroundAlternative1);
            textureBackgroundAlternative1.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureBackgroundAlternative1.Apply(false, true);

            backgroundAlternative2 = new Color[backgroundOriginal.Length];
            for (int i = 0; i < backgroundOriginal.Length; ++i)
            {
                backgroundAlternative2[i].r = 0.2f;
                backgroundAlternative2[i].g = 0.1f;
                backgroundAlternative2[i].b = 0.3f;
                backgroundAlternative2[i].a = 1.0f;
            }
            textureBackgroundAlternative2 = new Texture2D(width, height, TextureFormat.ARGB32, false);
            textureBackgroundAlternative2.SetPixels(backgroundAlternative2);
            textureBackgroundAlternative2.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureBackgroundAlternative2.Apply(false, true);

            backgroundAlternative3 = new Color[backgroundOriginal.Length];
            for (int i = 0; i < backgroundOriginal.Length; ++i)
            {
                backgroundAlternative3[i].r = 0.7f;
                backgroundAlternative3[i].g = 0.52f;
                backgroundAlternative3[i].b = 0.18f;
                backgroundAlternative3[i].a = 1.0f;
            }
            textureBackgroundAlternative3 = new Texture2D(width, height, TextureFormat.ARGB32, false);
            textureBackgroundAlternative3.SetPixels(backgroundAlternative3);
            textureBackgroundAlternative3.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureBackgroundAlternative3.Apply(false, true);

            // Always dim background
            ParentPanel.BackgroundColor = ScreenDimColor;

            // Setup native panel background
            NativePanel.BackgroundTexture = nativeTexture;

            oldPositionNativePanel = NativePanel.Rectangle;

            // dummyPanelAutomap is used to get correct size for panelRenderAutomap
            Rect rectDummyPanelAutomap = new Rect();
            rectDummyPanelAutomap.position = new Vector2(1, 1);
            rectDummyPanelAutomap.size = new Vector2(318, 169);

            dummyPanelAutomap = DaggerfallUI.AddPanel(rectDummyPanelAutomap, NativePanel);

            // Setup automap render panel (into this the level geometry is rendered) - use dummyPanelAutomap to get size
            Rect positionPanelRenderAutomap = dummyPanelAutomap.Rectangle;            
            panelRenderAutomap = DaggerfallUI.AddPanel(positionPanelRenderAutomap, ParentPanel);
            panelRenderAutomap.AutoSize = AutoSizeModes.None;
            
            panelRenderAutomap.OnMouseScrollUp += PanelAutomap_OnMouseScrollUp;
            panelRenderAutomap.OnMouseScrollDown += PanelAutomap_OnMouseScrollDown;
            panelRenderAutomap.OnMouseDown += PanelAutomap_OnMouseDown;
            panelRenderAutomap.OnMouseUp += PanelAutomap_OnMouseUp;
            panelRenderAutomap.OnRightMouseDown += PanelAutomap_OnRightMouseDown;
            panelRenderAutomap.OnRightMouseUp += PanelAutomap_OnRightMouseUp;

            // Top overlay sits on ParentPanel AFTER panelRenderAutomap so UI never gets covered
            // by map buildings. Matches NativePanel scale/centering (320×200 ScaleToFit).
            modernTopOverlay = new Panel
            {
                Size = new Vector2(320, 200),
                BackgroundColor = Color.clear,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Middle,
                AutoSize = AutoSizeModes.ScaleToFit
            };
            ParentPanel.Components.Add(modernTopOverlay);

            buttonToolTip = defaultToolTip;
            if (buttonToolTip != null)
                buttonToolTip.Parent = NativePanel; // attach to native panel - in daggerfall's native resolution (320x200) - whole panel used as reference (buttonToolTip is used for button elements)

            // Grid button (toggle 2D <-> 3D view)
            gridButton = DaggerfallUI.AddButton(new Rect(78, 171, 27, 19), NativePanel);
            gridButton.OnMouseClick += GridButton_OnMouseClick;
            gridButton.OnRightMouseClick += GridButton_OnRightMouseClick;
            gridButton.ToolTip = buttonToolTip;

            // forward button
            forwardButton = DaggerfallUI.AddButton(new Rect(105, 171, 21, 19), NativePanel);
            forwardButton.OnMouseDown += ForwardButton_OnMouseDown;
            forwardButton.OnMouseUp += ForwardButton_OnMouseUp;
            forwardButton.OnRightMouseDown += ForwardButton_OnRightMouseDown;
            forwardButton.OnRightMouseUp += ForwardButton_OnRightMouseUp;
            forwardButton.ToolTip = buttonToolTip;

            // backward button
            backwardButton = DaggerfallUI.AddButton(new Rect(126, 171, 21, 19), NativePanel);
            backwardButton.OnMouseDown += BackwardButton_OnMouseDown;
            backwardButton.OnMouseUp += BackwardButton_OnMouseUp;
            backwardButton.OnRightMouseDown += BackwardButton_OnRightMouseDown;
            backwardButton.OnRightMouseUp += BackwardButton_OnRightMouseUp;
            backwardButton.ToolTip = buttonToolTip;

            // left button
            leftButton = DaggerfallUI.AddButton(new Rect(149, 171, 21, 19), NativePanel);
            leftButton.OnMouseDown += LeftButton_OnMouseDown;
            leftButton.OnMouseUp += LeftButton_OnMouseUp;
            leftButton.OnRightMouseDown += LeftButton_OnRightMouseDown;
            leftButton.OnRightMouseUp += LeftButton_OnRightMouseUp;
            leftButton.ToolTip = buttonToolTip;

            // right button
            rightButton = DaggerfallUI.AddButton(new Rect(170, 171, 21, 19), NativePanel);
            rightButton.OnMouseDown += RightButton_OnMouseDown;
            rightButton.OnMouseUp += RightButton_OnMouseUp;
            rightButton.OnRightMouseDown += RightButton_OnRightMouseDown;
            rightButton.OnRightMouseUp += RightButton_OnRightMouseUp;
            rightButton.ToolTip = buttonToolTip;

            // rotate left button
            rotateLeftButton = DaggerfallUI.AddButton(new Rect(193, 171, 21, 19), NativePanel);
            rotateLeftButton.OnMouseDown += RotateLeftButton_OnMouseDown;
            rotateLeftButton.OnMouseUp += RotateLeftButton_OnMouseUp;
            rotateLeftButton.OnRightMouseDown += RotateLeftButton_OnRightMouseDown;
            rotateLeftButton.OnRightMouseUp += RotateLeftButton_OnRightMouseUp;
            rotateLeftButton.ToolTip = buttonToolTip;

            // rotate right button
            rotateRightButton = DaggerfallUI.AddButton(new Rect(214, 171, 21, 19), NativePanel);
            rotateRightButton.OnMouseDown += RotateRightButton_OnMouseDown;
            rotateRightButton.OnMouseUp += RotateRightButton_OnMouseUp;
            rotateRightButton.OnRightMouseDown += RotateRightButton_OnRightMouseDown;
            rotateRightButton.OnRightMouseUp += RotateRightButton_OnRightMouseUp;
            rotateRightButton.ToolTip = buttonToolTip;

            // upstairs button
            upstairsButton = DaggerfallUI.AddButton(new Rect(237, 171, 21, 19), NativePanel);
            upstairsButton.OnMouseDown += UpstairsButton_OnMouseDown;
            upstairsButton.OnMouseUp += UpstairsButton_OnMouseUp;
            upstairsButton.OnRightMouseDown += UpstairsButton_OnRightMouseDown;
            upstairsButton.OnRightMouseUp += UpstairsButton_OnRightMouseUp;
            upstairsButton.ToolTip = buttonToolTip;

            // downstairs button
            downstairsButton = DaggerfallUI.AddButton(new Rect(258, 171, 21, 19), NativePanel);
            downstairsButton.OnMouseDown += DownstairsButton_OnMouseDown;
            downstairsButton.OnMouseUp += DownstairsButton_OnMouseUp;
            downstairsButton.OnRightMouseDown += DownstairsButton_OnRightMouseDown;
            downstairsButton.OnRightMouseUp += DownstairsButton_OnRightMouseUp;
            downstairsButton.ToolTip = buttonToolTip;

            // Exit button
            Button exitButton = DaggerfallUI.AddButton(new Rect(281, 171, 28, 19), NativePanel);
            exitButton.OnMouseClick += ExitButton_OnMouseClick;

            // Cover classic 1996 mouse chrome in gamepad mode. Prompts live on the single
            // ParentPanel letterbox bar below — this cover is solid charcoal with no text so
            // we never stack two overlapping controller bars / tiny LB-RB captions.
            controllerChromeCover = DaggerfallUI.AddPanel(new Rect(0, 170, 320, 30), NativePanel);
            controllerChromeCover.BackgroundColor = new Color(0.07f, 0.07f, 0.09f, 1f);
            controllerChromeCover.Enabled = false;
            controllerChromeLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(4, 8),
                string.Empty, controllerChromeCover);
            controllerChromeLabel.Enabled = false;
            controllerChromeLabel.TextColor = new Color(0.95f, 0.92f, 0.78f, 1f);
            controllerChromeLabel.TextScale = 0.62f;
            controllerChromeLabel.ShadowColor = Color.clear;
            controllerChromeLabel.HorizontalAlignment = HorizontalAlignment.Center;
            controllerChromeLabel.MaxWidth = 312;

            // Focus on player stays on R3 / FocusOnPlayer() — top "Focus on Me" button removed
            // (redundant with bottom controller bar [R3] Focus).

            // dummyPanelCompass is used to get correct size for compass
            Rect rectDummyPanelCompass = new Rect();
            rectDummyPanelCompass.position = new Vector2(3, 172);
            rectDummyPanelCompass.size = new Vector2(76, 17);
            dummyPanelCompass = DaggerfallUI.AddPanel(rectDummyPanelCompass, NativePanel);
            dummyPanelCompass.OnMouseClick += Compass_OnMouseClick;
            dummyPanelCompass.OnRightMouseClick += Compass_OnRightMouseClick;
            dummyPanelCompass.ToolTip = buttonToolTip;

            if (buttonToolTip != null)
            {
                gridButton.ToolTip.ToolTipDelay = toolTipDelay;
                forwardButton.ToolTip.ToolTipDelay = toolTipDelay;
                backwardButton.ToolTip.ToolTipDelay = toolTipDelay;
                leftButton.ToolTip.ToolTipDelay = toolTipDelay;
                rightButton.ToolTip.ToolTipDelay = toolTipDelay;
                rotateLeftButton.ToolTip.ToolTipDelay = toolTipDelay;
                rotateRightButton.ToolTip.ToolTipDelay = toolTipDelay;
                upstairsButton.ToolTip.ToolTipDelay = toolTipDelay;
                downstairsButton.ToolTip.ToolTipDelay = toolTipDelay;
                dummyPanelCompass.ToolTip.ToolTipDelay = toolTipDelay;
            }

            // compass            
            compass = new HUDCompass();
            Vector2 scale = NativePanel.LocalScale;
            compass.Position = dummyPanelCompass.Rectangle.position;
            compass.Scale = scale;
            NativePanel.Components.Add(compass);

            startZoomMultiplier = DaggerfallUnity.Settings.ExteriorMapDefaultZoomLevel;
            resetZoomLevelOnNewLocation = DaggerfallUnity.Settings.ExteriorMapResetZoomLevelOnNewLocation;

            isSetup = true;
        }

        protected virtual void SetupCaptionColors(Texture2D textureCaption)
        {
            panelTempleColor = DaggerfallUI.AddPanel(new Rect(new Vector2(97, 2), new Vector2(5, 5)), panelCaption);
            panelTempleColor.BackgroundColor = DaggerfallUnity.Settings.AutomapTempleColor;

            panelShopColor = DaggerfallUI.AddPanel(new Rect(new Vector2(141, 2), new Vector2(5, 5)), panelCaption);
            panelShopColor.BackgroundColor = DaggerfallUnity.Settings.AutomapShopColor;

            panelTavernColor = DaggerfallUI.AddPanel(new Rect(new Vector2(183, 2), new Vector2(5, 5)), panelCaption);
            panelTavernColor.BackgroundColor = DaggerfallUnity.Settings.AutomapTavernColor;

            // Residences/houses swatch (matches ExteriorAutomap house paint color).
            panelHouseColor = DaggerfallUI.AddPanel(new Rect(new Vector2(225, 2), new Vector2(5, 5)), panelCaption);
            panelHouseColor.BackgroundColor = DaggerfallUnity.Settings.AutomapHouseColor;
        }

        /// <summary>
        /// called when automap window is pushed - resets automap settings to default settings and signals ExteriorAutomap class
        /// </summary>
        public override void OnPush()
        {
            InitGlobalResources(); // initialize gameobjectExteriorAutomap, daggerfallExteriorAutomap and layerAutomap

            if (!isSetup) // if Setup() has not run, run it now (creates Exit button even if automap resources failed)
                Setup();

            // check if global automap open/close hotkey has changed
            if (InputManager.Instance.GetBinding(InputManager.Actions.AutoMap) != automapBinding)
            {
                automapBinding = InputManager.Instance.GetBinding(InputManager.Actions.AutoMap);

                // update hotkey sequences taking current toggleClosedBinding into account
                SetupHotkeySequences();
                // update button tool tip texts - since hotkeys changed
                UpdateButtonToolTipsText();
            }

            // Never throw from OnPush — Exit / Back / Gamepad B must remain able to close a paused window
            if (exteriorAutomap == null)
                return;

            exteriorAutomap.UpdateAutomapStateOnWindowPush(); // signal ExteriorAutomap script that exterior automap window was closed and that it should update its state (updates player marker arrow)

            // get automap camera
            cameraExteriorAutomap = exteriorAutomap.CameraExteriorAutomap;
            if (cameraExteriorAutomap == null)
                return;

            // create automap render texture and Texture2D used in conjuction with automap camera to render automap level geometry and display it in panel
            Rect positionPanelRenderAutomap = dummyPanelAutomap.Rectangle;
            CreateExteriorAutomapTextures((int)positionPanelRenderAutomap.width, (int)positionPanelRenderAutomap.height);

            if (compass != null)
            {
                compass.CompassCamera = cameraExteriorAutomap;
            }

            if (exteriorAutomap.ResetAutomapSettingsSignalForExternalScript == true) // signaled to reset automap settings
            {
                // reset values to default whenever player enters new location
                ResetCameraPosition();

                if (resetZoomLevelOnNewLocation)
                {
                    zoomLevel = ComputeZoom();
                }

                exteriorAutomap.ResetAutomapSettingsSignalForExternalScript = false; // indicate the settings were reset
            }

            // compute the zoom level if required
            if (zoomLevel == -1.0f)
            {
                zoomLevel = ComputeZoom();
            }

            // now set camera zoom level (either set the newly computed value or the old value (stored from last map close))
            cameraExteriorAutomap.orthographicSize = zoomLevel;

            // focus player position on exterior automap
            ActionFocusPlayerPosition();

            // and update the automap view
            UpdateAutomapView();
        }

        /// <summary>
        /// called when automap window is popped - destroys resources and signals ExteriorAutomap class
        /// </summary>
        public override void OnPop()
        {
            ModernTownMapController.OnWindowClose();

            // Null-guard so closing ALWAYS completes and UserInterfaceManager can PauseGame(false)
            if (panelRenderAutomap != null)
                panelRenderAutomap.BackgroundTextureOverride = null;

            if (cameraExteriorAutomap != null)
            {
                // store the current camera zoom level (so we can reuse it when reopening map)
                zoomLevel = cameraExteriorAutomap.orthographicSize;

                // destroy the other gameobjects as well so they don't use system resources
                cameraExteriorAutomap.targetTexture = null;
            }

            if (renderTextureExteriorAutomap != null)
            {
                UnityEngine.Object.Destroy(renderTextureExteriorAutomap);
                renderTextureExteriorAutomap = null;
            }

            if (textureExteriorAutomap != null)
            {
                UnityEngine.Object.Destroy(textureExteriorAutomap);
                textureExteriorAutomap = null;
            }

            // Restore classic render bounds if we expanded for gamepad mode.
            ApplyAutomapRenderBounds(gamepad: false);
            lastControllerChromeGamepad = false;

            if (exteriorAutomap != null)
            {
                exteriorAutomap.ClearBuildingFilter(refreshTexture: false);
                exteriorAutomap.UpdateAutomapStateOnWindowPop(); // signal ExteriorAutomap script that exterior automap window was closed
            }

            // Hide letterbox legend; keep modernTopOverlay alive (Setup runs once per window instance).
            if (controllerLegendBar != null)
                controllerLegendBar.Enabled = false;
        }

        /// <summary>
        /// Center exterior automap camera over a Daggerfall world-space position,
        /// converted into automap-plane coords and offset so the target sits in the
        /// visible map area (right of the sidebar / below the filter bar).
        /// </summary>
        public void ModernCenterOnWorldPosition(Vector3 worldPos)
        {
            ModernCenterOnBuilding(-1, worldPos);
        }

        /// <summary>
        /// Center on a building footprint (preferred) or world-position fallback, offset into the visible map area.
        /// </summary>
        public void ModernCenterOnBuilding(int buildingKey, Vector3 worldPos)
        {
            if (cameraExteriorAutomap == null || exteriorAutomap == null)
                return;

            Vector3 automapPos;
            if (buildingKey > 0 && exteriorAutomap.TryGetBuildingAutomapPosition(buildingKey, out automapPos))
            {
                // Exact footprint center from CreateExteriorLayoutTexture.
            }
            else
            {
                automapPos = exteriorAutomap.WorldToAutomapPosition(worldPos);
            }

            // Visible map area in native 320x200 coords:
            // map render x=1..319, y=1..169; sidebar x=2..106; filter bar y=2..16.
            // Visible center = (212.5, 92.5) vs full map center (160, 85) → +52.5x / +7.5y.
            const float dxFrac = 52.5f / 318f;
            const float dyFrac = 7.5f / 169f;
            float halfH = cameraExteriorAutomap.orthographicSize;
            float halfW = halfH * cameraExteriorAutomap.aspect;
            float worldDx = dxFrac * (2f * halfW);
            float worldDy = dyFrac * (2f * halfH);

            // Shift camera left (negative right) and up so the building appears in the visible center.
            Vector3 camPos = automapPos
                - cameraExteriorAutomap.transform.right * worldDx
                + cameraExteriorAutomap.transform.up * worldDy;
            cameraExteriorAutomap.transform.position = new Vector3(
                camPos.x,
                cameraExteriorAutomap.transform.position.y,
                camPos.z);
            UpdateAutomapView();
        }

        /// <summary>Extra right-stick pan hook used by ModernTownMapController (no-op; pan handled in Update).</summary>
        public void ModernPanWithRightStick()
        {
            // Pan is applied in Update() so directory D-Pad is not stolen by left-stick pan.
        }

        void ApplyAutomapRenderBounds(bool gamepad)
        {
            if (dummyPanelAutomap == null)
                return;

            // Keep map render area at y=1..169 in both modes so the vanilla bottom
            // control strip (nativeY 170..200) is never drawn over by buildings.
            // Gamepad mode covers that strip with a single ParentPanel legend bar instead.
            dummyPanelAutomap.Position = new Vector2(1f, 1f);
            dummyPanelAutomap.Size = new Vector2(318f, 169f);

            // Force ResizeGUIelementsOnDemand to resync panelRenderAutomap + render texture.
            oldPositionNativePanel = new Rect(0, 0, -1, -1);
        }

        void RefreshExteriorControllerChrome()
        {
            bool gamepad = AndroidXboxGamepadAdapter.IsGamepadMode
                && !AndroidXboxGamepadAdapter.HasRecentTouchActivity
                && GamepadMapInput.IsActive;

            if (gamepad != lastControllerChromeGamepad)
            {
                ApplyAutomapRenderBounds(gamepad);
                lastControllerChromeGamepad = gamepad;
            }

            // Never enable the NativePanel chrome cover — that stacked a second gray bar
            // with the letterbox legend and left a gold line through the middle.
            if (controllerChromeCover != null)
                controllerChromeCover.Enabled = false;
            if (dummyPanelCompass != null)
                dummyPanelCompass.Enabled = !gamepad;
            if (compass != null)
                compass.Enabled = !gamepad;

            if (!gamepad)
            {
                if (controllerLegendBar != null)
                    controllerLegendBar.Enabled = false;
                return;
            }

            if (!controllerLegendAdded)
            {
                controllerLegendBar = new Panel
                {
                    BackgroundColor = new Color(0.07f, 0.07f, 0.09f, 1f),
                    HorizontalAlignment = HorizontalAlignment.None,
                    VerticalAlignment = VerticalAlignment.None,
                    Enabled = false
                };
                controllerLegendAccent = new Panel
                {
                    BackgroundColor = new Color(0.98f, 0.82f, 0.35f, 1f),
                    HorizontalAlignment = HorizontalAlignment.None,
                    VerticalAlignment = VerticalAlignment.None
                };
                controllerLegendBar.Components.Add(controllerLegendAccent);

                Color promptColor = new Color(0.95f, 0.92f, 0.78f, 1f);
                controllerLegendRow1 = new TextLabel
                {
                    TextColor = promptColor,
                    ShadowColor = Color.clear,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.None,
                    Position = Vector2.zero
                };
                controllerLegendRow2 = new TextLabel
                {
                    TextColor = promptColor,
                    ShadowColor = Color.clear,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.None,
                    Position = Vector2.zero
                };
                controllerLegendBar.Components.Add(controllerLegendRow1);
                controllerLegendBar.Components.Add(controllerLegendRow2);
                ParentPanel.Components.Add(controllerLegendBar);
                controllerLegendAdded = true;
            }

            if (controllerLegendBar == null || controllerLegendRow1 == null || controllerLegendRow2 == null || ParentPanel == null)
                return;

            Rect parentR = ParentPanel.Rectangle;
            Rect nativeR = parentR;
            if (NativePanel != null)
            {
                _ = NativePanel.Rectangle;
                nativeR = NativePanel.Rectangle;
            }

            float parentW = ParentPanel.Size.x;
            if (parentW < 8f)
                parentW = parentR.width;

            // Single seamless bar: top edge aligns with nativeY=170, extends to ParentPanel bottom.
            // Covers vanilla 1996 buttons + GUILDS/SHOPS/TAVERNS strip as one dark charcoal panel.
            float nativeTop170 = nativeR.yMin + (170f / 200f) * nativeR.height;
            float barY = nativeTop170 - parentR.yMin;
            float barH = Mathf.Max(24f, parentR.yMax - nativeTop170);
            const float accentH = 2f;

            controllerLegendBar.Enabled = true;
            controllerLegendBar.BackgroundColor = new Color(0.07f, 0.07f, 0.09f, 1f);
            controllerLegendBar.HorizontalAlignment = HorizontalAlignment.None;
            controllerLegendBar.VerticalAlignment = VerticalAlignment.None;
            controllerLegendBar.Position = new Vector2(0f, barY);
            controllerLegendBar.Size = new Vector2(parentW, barH);
            if (controllerLegendAccent != null)
            {
                // Gold accent strictly along the top edge — no second line mid-bar.
                controllerLegendAccent.Position = Vector2.zero;
                controllerLegendAccent.Size = new Vector2(parentW, accentH);
                controllerLegendAccent.BackgroundColor = new Color(0.98f, 0.82f, 0.35f, 1f);
            }

            // Keep #94 prompt content (incl. [Select] World); enlarge with #95 height target.
            const string row1Text =
                "[D-Pad] List     [R-Stick] Pan     [LT/RT] Zoom     [LB/RB] Filter";
            const string row2Text =
                "[A] Pin     [X] Clear     [R3] Focus     [Select] World     [B] Back";

            float contentH = Mathf.Max(8f, barH - accentH);
            float maxW = Mathf.Max(8f, parentW - 24f);
            float maxScaleForHeight = Mathf.Max(1.1f, (contentH * 0.40f) / 7f);
            float textScale = Mathf.Clamp(maxScaleForHeight, 1.3f, 4.8f);

            // Fit both rows inside maxW — do NOT force Size.x = parentW so Center works.
            DaggerfallFont font = DaggerfallUI.DefaultFont;
            Vector2 scaleVec = new Vector2(textScale, textScale);
            for (int pass = 0; pass < 4; pass++)
            {
                float w1 = font != null
                    ? font.CalculateTextWidth(row1Text, scaleVec)
                    : row1Text.Length * 5.5f * textScale;
                float w2 = font != null
                    ? font.CalculateTextWidth(row2Text, scaleVec)
                    : row2Text.Length * 5.5f * textScale;
                float widest = Mathf.Max(w1, w2);
                if (widest <= maxW || widest < 0.01f)
                    break;
                textScale *= maxW / widest;
                if (textScale < 1.0f)
                    textScale = 1.0f;
                scaleVec = new Vector2(textScale, textScale);
            }

            Color promptTextColor = new Color(0.95f, 0.92f, 0.78f, 1f);
            float glyphH = font != null ? font.GlyphHeight * textScale : 7f * textScale;
            // Row centers at ~30% / ~72% of content area for balanced breathing room.
            float row1Y = accentH + contentH * 0.30f - glyphH * 0.5f;
            float row2Y = accentH + contentH * 0.72f - glyphH * 0.5f;

            controllerLegendRow1.TextColor = promptTextColor;
            controllerLegendRow1.ShadowColor = Color.clear;
            controllerLegendRow1.TextScale = textScale;
            controllerLegendRow1.Text = row1Text;
            controllerLegendRow1.HorizontalAlignment = HorizontalAlignment.Center;
            controllerLegendRow1.VerticalAlignment = VerticalAlignment.None;
            controllerLegendRow1.Position = new Vector2(0f, row1Y);

            controllerLegendRow2.TextColor = promptTextColor;
            controllerLegendRow2.ShadowColor = Color.clear;
            controllerLegendRow2.TextScale = textScale;
            controllerLegendRow2.Text = row2Text;
            controllerLegendRow2.HorizontalAlignment = HorizontalAlignment.Center;
            controllerLegendRow2.VerticalAlignment = VerticalAlignment.None;
            controllerLegendRow2.Position = new Vector2(0f, row2Y);

            // Keep legend above the modern top overlay in draw order.
            if (controllerLegendBar.Parent != null)
            {
                ParentPanel.Components.Remove(controllerLegendBar);
                ParentPanel.Components.Add(controllerLegendBar);
            }
        }

        public override void Draw()
        {
            base.Draw();

            // Draw nameplate tooltip last
            if (nameplateToolTip != null)
                nameplateToolTip.Draw();
        }

        /// <summary>
        /// reacts on left/right mouse button down states over different automap buttons and other GUI elements
        /// handles resizing of NativePanel as well
        /// </summary>
        public override void Update()
        {
            base.Update();

            // Close inputs FIRST — before ResizeGUIelementsOnDemand / camera access — so a failed
            // ExteriorAutomap init can never softlock touchscreen (Back) or gamepad (B / Back).
            if (GamepadMapInput.IsActive)
            {
                if (GamepadMapInput.BackPressed)
                {
                    CloseWindow();
                    InputManager.Instance.ConsumeBackButton();
                    return;
                }

                // Back / View flips to world map (Y is recenter)
                if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxBack))
                {
                    CloseWindow();
                    DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiOpenTravelMapWindow);
                    return;
                }
            }

            if (InputManager.Instance.GetBackButtonDown() ||
                // Toggle window closed with same hotkey used to open it
                InputManager.Instance.GetKeyDown(automapBinding))
                isCloseWindowDeferred = true;
            else if ((InputManager.Instance.GetBackButtonUp() ||
                // Toggle window closed with same hotkey used to open it
                InputManager.Instance.GetKeyUp(automapBinding)) && isCloseWindowDeferred)
            {
                isCloseWindowDeferred = false;
                CloseWindow();
                return;
            }

            // Without camera / ExteriorAutomap, only closing is safe (Exit button still works via UI events)
            if (cameraExteriorAutomap == null || exteriorAutomap == null)
                return;

            ResizeGUIelementsOnDemand();

            RefreshExteriorControllerChrome();

            // Always tick so filter chips stay available in touch mode; directory/gamepad
            // actions remain gated inside ModernTownMapController.
            ModernTownMapController.Tick(this);

            if (GamepadMapInput.IsActive)
            {
                GamepadMapInput.SuppressVirtualCursor();

                // Pan with right stick (quadratic curve). Normalize against a reference ortho
                // size so zoomed-out views don't scale pan speed into an uncontrollable fly-by.
                // Left stick / D-Pad drive the town directory when the overlay is active.
                Vector2 pan = GamepadMapInput.GetLocalMapPanStick();
                if (pan.sqrMagnitude > 0.0001f)
                {
                    const float refOrtho = 80f;
                    float ortho = Mathf.Max(1f, cameraExteriorAutomap.orthographicSize);
                    // Mild ortho influence keeps motion readable without exploding when zoomed out.
                    float orthoFactor = Mathf.Sqrt(ortho / refOrtho);
                    float speed = 18f * orthoFactor * Time.unscaledDeltaTime;
                    cameraExteriorAutomap.transform.position += new Vector3(pan.x * speed, 0f, pan.y * speed);
                    UpdateAutomapView();
                }

                float zoomDelta = GamepadMapInput.GetZoomDelta();
                if (Mathf.Abs(zoomDelta) > 0.0001f)
                    ActionZoom(-zoomDelta * 55f); // RT zoom in (smaller ortho size); damped in GamepadMapInput

                if (GamepadMapInput.RecenterPressed)
                {
                    FocusOnPlayer();
                }
            }

            HotkeySequence.KeyModifiers keyModifiers = HotkeySequence.GetKeyboardKeyModifiers();

            // check hotkeys and assign actions
            if (HotkeySequence_FocusPlayerPosition.IsDownWith(keyModifiers))
            {
                ActionFocusPlayerPosition();
            }
            if (HotkeySequence_ResetView.IsDownWith(keyModifiers))
            {
                ActionResetView();
            }

            if (HotkeySequence_SwitchToNextExteriorAutomapViewMode.IsDownWith(keyModifiers))
            {
                ActionSwitchToNextExteriorAutomapViewMode();
            }
            if (HotkeySequence_SwitchToExteriorAutomapViewModeOriginal.IsDownWith(keyModifiers))
            {
                ActionSwitchToExteriorAutomapViewModeOriginal();
            }
            if (HotkeySequence_SwitchToExteriorAutomapViewModeExtra.IsDownWith(keyModifiers))
            {
                ActionSwitchToExteriorAutomapViewModeExtra();
            }
            if (HotkeySequence_SwitchToExteriorAutomapViewModeAll.IsDownWith(keyModifiers))
            {
                ActionSwitchToExteriorAutomapViewModeAll();
            }

            if (HotkeySequence_SwitchToExteriorAutomapBackgroundOriginal.IsDownWith(keyModifiers))
            {
                ActionSwitchToExteriorAutomapBackgroundOriginal();
            }
            if (HotkeySequence_SwitchToExteriorAutomapBackgroundAlternative1.IsDownWith(keyModifiers))
            {
                ActionSwitchToExteriorAutomapBackgroundAlternative1();
            }
            if (HotkeySequence_SwitchToExteriorAutomapBackgroundAlternative2.IsDownWith(keyModifiers))
            {
                ActionSwitchToExteriorAutomapBackgroundAlternative2();
            }
            if (HotkeySequence_SwitchToExteriorAutomapBackgroundAlternative3.IsDownWith(keyModifiers))
            {
                ActionSwitchToExteriorAutomapBackgroundAlternative3();
            }

            if (HotkeySequence_MoveForward.IsPressedWith(keyModifiers))
            {
                ActionMoveForward();
            }
            if (HotkeySequence_MoveBackward.IsPressedWith(keyModifiers))
            {
                ActionMoveBackward();
            }
            if (HotkeySequence_MoveLeft.IsPressedWith(keyModifiers))
            {
                ActionMoveLeft();
            }
            if (HotkeySequence_MoveRight.IsPressedWith(keyModifiers))
            {
                ActionMoveRight();
            }

            if (HotkeySequence_MoveToNorthLocationBorder.IsPressedWith(keyModifiers))
            {
                ActionMoveToNorthLocationBorder();
            }
            if (HotkeySequence_MoveToSouthLocationBorder.IsPressedWith(keyModifiers))
            {
                ActionMoveToSouthLocationBorder();
            }
            if (HotkeySequence_MoveToWestLocationBorder.IsPressedWith(keyModifiers))
            {
                ActionMoveToWestLocationBorder();
            }
            if (HotkeySequence_MoveToEastLocationBorder.IsPressedWith(keyModifiers))
            {
                ActionMoveToEastLocationBorder();
            }        

            if (HotkeySequence_RotateLeft.IsPressedWith(keyModifiers))
            {
                ActionRotateLeft();
            }
            if (HotkeySequence_RotateRight.IsPressedWith(keyModifiers))
            {
                ActionRotateRight();
            }
            if (HotkeySequence_RotateAroundPlayerPosLeft.IsPressedWith(keyModifiers))
            {
                ActionRotateAroundPlayerPosLeft();
            }
            if (HotkeySequence_RotateAroundPlayerPosRight.IsPressedWith(keyModifiers))
            {
                ActionRotateAroundPlayerPosRight();
            }

            if (HotkeySequence_Upstairs.IsPressedWith(keyModifiers))
            {
                ActionMoveUpstairs();
            }
            if (HotkeySequence_Downstairs.IsPressedWith(keyModifiers))
            {
                ActionMoveDownstairs();
            }
            if (HotkeySequence_ZoomIn.IsPressedWith(keyModifiers))
            {             
                ActionZoom(-zoomSpeed * Time.unscaledDeltaTime);
            }
            if (HotkeySequence_ZoomOut.IsPressedWith(keyModifiers))
            {                
                ActionZoom(zoomSpeed * Time.unscaledDeltaTime);
            }

            if (HotkeySequence_MaxZoom1.IsPressedWith(keyModifiers))
            {
                ActionApplyMaxZoom();
            }
            if (HotkeySequence_MinZoom1.IsPressedWith(keyModifiers))
            {
                ActionApplyMinZoom();
            }
            if (HotkeySequence_MinZoom2.IsPressedWith(keyModifiers))
            {
                ActionApplyMinZoom();
            }
            if (HotkeySequence_MaxZoom2.IsPressedWith(keyModifiers))
            {
                ActionApplyMaxZoom();
            }            

            // check mouse input and assign actions
            if (leftMouseDownOnPanelAutomap && cameraExteriorAutomap != null)
            {
                Vector2 mousePosition = new Vector2(InputManager.Instance.MousePosition.x, AScreen.height - InputManager.Instance.MousePosition.y);

                float dragSpeedCompensated;
                dragSpeedCompensated = dragSpeed * cameraExteriorAutomap.orthographicSize; // * cameraExteriorAutomap.transform.position.y;
                Vector2 bias = mousePosition - oldMousePosition;
                // Skip re-render while finger/cursor is held still (bias == 0 was a major Android stall source)
                if (bias.sqrMagnitude > 0.0001f)
                {
                    Vector3 translation = -cameraExteriorAutomap.transform.right * dragSpeedCompensated * bias.x + cameraExteriorAutomap.transform.up * dragSpeedCompensated * bias.y;
                    cameraExteriorAutomap.transform.position += translation;
                    UpdateAutomapView();
                }
                oldMousePosition = mousePosition;
            }

            if (rightMouseDownOnPanelAutomap)
            {
                Vector2 mousePosition = new Vector2(InputManager.Instance.MousePosition.x, AScreen.height - InputManager.Instance.MousePosition.y);

                Vector2 bias = mousePosition - oldMousePosition;

                if (bias.sqrMagnitude > 0.0001f)
                {
                    ActionRotate(dragRotateSpeed * bias.x);

                    //float zoomSpeedCompensated = dragZoomSpeed * exteriorAutomap.LayoutMultiplier;
                    //ActionZoomOut(zoomSpeedCompensated * bias.y);

                    UpdateAutomapView();
                }
                oldMousePosition = mousePosition;
            }

            // When drag/stick pan ends, run one final view+nameplate pass so labels settle cleanly
            bool stickPanning = GamepadMapInput.IsActive && AndroidXboxGamepadAdapter.RightStick.sqrMagnitude > 0.04f;
            bool activelyDraggingOrPanning = InDragMode() || stickPanning;
            if (wasActivelyDraggingOrPanning && !activelyDraggingOrPanning)
                UpdateAutomapView();
            wasActivelyDraggingOrPanning = activelyDraggingOrPanning;

            if (leftMouseDownOnForwardButton)
            {
                ActionMoveForward();
            }

            if (rightMouseDownOnForwardButton)
            {
                ActionMoveToNorthLocationBorder();
            }

            if (leftMouseDownOnBackwardButton)
            {
                ActionMoveBackward();
            }

            if (rightMouseDownOnBackwardButton)
            {
                ActionMoveToSouthLocationBorder();
            }

            if (leftMouseDownOnLeftButton)
            {
                ActionMoveLeft();
            }

            if (rightMouseDownOnLeftButton)
            {
                ActionMoveToWestLocationBorder();
            }

            if (leftMouseDownOnRightButton)
            {
                ActionMoveRight();
            }

            if (rightMouseDownOnRightButton)
            {
                ActionMoveToEastLocationBorder();
            }


            if (leftMouseDownOnRotateLeftButton)
            {
                ActionRotateLeft();
            }

            if (leftMouseDownOnRotateRightButton)
            {
                ActionRotateRight();
            }

            if (rightMouseDownOnRotateLeftButton)
            {
                ActionRotateAroundPlayerPosLeft();
            }

            if (rightMouseDownOnRotateRightButton)
            {
                ActionRotateAroundPlayerPosRight();
            }

            if (leftMouseDownOnUpstairsButton)
            {
                ActionMoveUpstairs();
            }

            if (leftMouseDownOnDownstairsButton)
            {
                ActionMoveDownstairs();
            }

            if (rightMouseDownOnUpstairsButton)
            {
                ActionApplyMaxZoom();
            }

            if (rightMouseDownOnDownstairsButton)
            {
                ActionApplyMinZoom();
            }
        }

        /// <summary>
        /// updates the automap view - renders the automap level geometry afterwards into the automap render panel
        /// </summary>
        public void UpdateAutomapView()
        {
            //exteriorAutomap.forceUpdate();

            if ((!cameraExteriorAutomap) || (!renderTextureExteriorAutomap) || exteriorAutomap == null || exteriorAutomap.buildingNameplates == null)
                return;

            // Zero-copy: keep the camera's RenderTexture on the GPU and draw it directly
            cameraExteriorAutomap.Render();
            panelRenderAutomap.BackgroundTextureOverride = renderTextureExteriorAutomap;

            // During active drag/stick pan, keep label screen positions snappy but only run the
            // expensive ComputeNameplateOffsets collision pass every ~3 frames (final pass on release).
            bool stickPanning = GamepadMapInput.IsActive && AndroidXboxGamepadAdapter.RightStick.sqrMagnitude > 0.04f;
            bool activelyDraggingOrPanning = InDragMode() || stickPanning;
            bool runNameplateOffsets = true;
            if (activelyDraggingOrPanning)
            {
                nameplateOffsetFrameCounter++;
                runNameplateOffsets = (nameplateOffsetFrameCounter % 3) == 0;
            }
            else
            {
                nameplateOffsetFrameCounter = 0;
            }

            Rect restrictionRect = panelRenderAutomap.Rectangle;

            // Fast path while dragging: only update screen positions; keep last collision offsets.
            if (!runNameplateOffsets)
            {
                for (int i = 0; i < exteriorAutomap.buildingNameplates.Length; i++)
                {
                    float posX = exteriorAutomap.buildingNameplates[i].anchorPoint.x - exteriorAutomap.LocationWidth * exteriorAutomap.BlockSizeWidth * 0.5f;
                    float posY = exteriorAutomap.buildingNameplates[i].anchorPoint.y - exteriorAutomap.LocationHeight * exteriorAutomap.BlockSizeHeight * 0.5f;
                    Vector3 transformedPosition = exteriorAutomap.CameraExteriorAutomap.WorldToScreenPoint(new Vector3(posX, 0, posY));
                    exteriorAutomap.buildingNameplates[i].textLabel.TextScale = Math.Max(minTextScaleNameplates, textScaleNameplates / cameraExteriorAutomap.orthographicSize * dummyPanelAutomap.LocalScale.x);
                    Vector2 basePos = new Vector2(transformedPosition.x, dummyPanelAutomap.InteriorHeight * dummyPanelAutomap.LocalScale.y - transformedPosition.y - exteriorAutomap.buildingNameplates[i].textLabel.TextHeight * 0.5f);
                    exteriorAutomap.buildingNameplates[i].textLabel.Position = basePos + exteriorAutomap.buildingNameplates[i].offset;
                    exteriorAutomap.buildingNameplates[i].textLabel.RectRestrictedRenderArea = restrictionRect;
                }
                return;
            }

            panelRenderAutomap.Components.Clear();

            for (int i=0; i < exteriorAutomap.buildingNameplates.Length; i++)
            {
                float posX = exteriorAutomap.buildingNameplates[i].anchorPoint.x - exteriorAutomap.LocationWidth * exteriorAutomap.BlockSizeWidth * 0.5f;
                float posY = exteriorAutomap.buildingNameplates[i].anchorPoint.y - exteriorAutomap.LocationHeight * exteriorAutomap.BlockSizeHeight * 0.5f;
                Vector3 transformedPosition = exteriorAutomap.CameraExteriorAutomap.WorldToScreenPoint(new Vector3(posX, 0, posY));
                exteriorAutomap.buildingNameplates[i].textLabel.TextScale = Math.Max(minTextScaleNameplates, textScaleNameplates / cameraExteriorAutomap.orthographicSize * dummyPanelAutomap.LocalScale.x);
                exteriorAutomap.buildingNameplates[i].textLabel.Position = new Vector2(transformedPosition.x, dummyPanelAutomap.InteriorHeight * dummyPanelAutomap.LocalScale.y - transformedPosition.y - exteriorAutomap.buildingNameplates[i].textLabel.TextHeight * 0.5f);
                exteriorAutomap.buildingNameplates[i].textLabel.RectRestrictedRenderArea = restrictionRect;
                exteriorAutomap.buildingNameplates[i].textLabel.RestrictedRenderAreaCoordinateType = TextLabel.RestrictedRenderArea_CoordinateType.ScreenCoordinates;
                if (nameplateToolTip == null)
                    nameplateToolTip = new ToolTip();
                exteriorAutomap.buildingNameplates[i].textLabel.ToolTip = nameplateToolTip;
                exteriorAutomap.buildingNameplates[i].textLabel.ToolTip.ToolTipDelay = 0;
                exteriorAutomap.buildingNameplates[i].textLabel.ToolTip.BackgroundColor = DaggerfallUnity.Settings.ToolTipBackgroundColor;
                exteriorAutomap.buildingNameplates[i].textLabel.ToolTip.TextColor = DaggerfallUnity.Settings.ToolTipTextColor;                
                exteriorAutomap.buildingNameplates[i].textLabel.ToolTip.Parent = dummyPanelAutomap; // use dummyPanelAutomap (the render panel in native daggerfall resolution)
                exteriorAutomap.buildingNameplates[i].textLabel.ToolTip.Position /= dummyPanelAutomap.LocalScale;                
                exteriorAutomap.buildingNameplates[i].textLabel.ToolTipText = exteriorAutomap.buildingNameplates[i].name;
                panelRenderAutomap.Components.Add(exteriorAutomap.buildingNameplates[i].textLabel);

                // use long name or custom name for nameplate label
                string displayName = !string.IsNullOrEmpty(exteriorAutomap.buildingNameplates[i].customName) ? exteriorAutomap.buildingNameplates[i].customName : exteriorAutomap.buildingNameplates[i].name;

                exteriorAutomap.buildingNameplates[i].gameObject.name = String.Format("building name plate for [{0}]+", exteriorAutomap.buildingNameplates[i].name);
                exteriorAutomap.buildingNameplates[i].textLabel.Text = displayName;
                exteriorAutomap.buildingNameplates[i].width = exteriorAutomap.buildingNameplates[i].textLabel.TextWidth;
                exteriorAutomap.buildingNameplates[i].height = exteriorAutomap.buildingNameplates[i].textLabel.TextHeight;
                exteriorAutomap.buildingNameplates[i].offset = Vector2.zero;
                exteriorAutomap.buildingNameplates[i].upperLeftCorner = exteriorAutomap.buildingNameplates[i].textLabel.Position + new Vector2(0.0f, -exteriorAutomap.buildingNameplates[i].height * 0.5f);
                exteriorAutomap.buildingNameplates[i].upperRightCorner = exteriorAutomap.buildingNameplates[i].textLabel.Position + new Vector2(exteriorAutomap.buildingNameplates[i].width, -exteriorAutomap.buildingNameplates[i].height * 0.5f);
                exteriorAutomap.buildingNameplates[i].lowerLeftCorner = exteriorAutomap.buildingNameplates[i].textLabel.Position + new Vector2(0.0f, +exteriorAutomap.buildingNameplates[i].height * 0.5f);
                exteriorAutomap.buildingNameplates[i].lowerRightCorner = exteriorAutomap.buildingNameplates[i].textLabel.Position + new Vector2(exteriorAutomap.buildingNameplates[i].width, +exteriorAutomap.buildingNameplates[i].height * 0.5f);
                exteriorAutomap.buildingNameplates[i].placed = false;
                exteriorAutomap.buildingNameplates[i].nameplateReplaced = false;
                exteriorAutomap.buildingNameplates[i].numCollisionsDetected = 0;
            }

            exteriorAutomap.ComputeNameplateOffsets();

            for (int i = 0; i < exteriorAutomap.buildingNameplates.Length; i++)
            {
                if (exteriorAutomap.buildingNameplates[i].nameplateReplaced) // if not replaced
                {
                    exteriorAutomap.buildingNameplates[i].textLabel.Text = "*"; // else use "*"
                    exteriorAutomap.buildingNameplates[i].gameObject.name = exteriorAutomap.buildingNameplates[i].gameObject.name.Substring(0, exteriorAutomap.buildingNameplates[i].gameObject.name.Length - 1) + "*";
                }

                exteriorAutomap.buildingNameplates[i].textLabel.Position += exteriorAutomap.buildingNameplates[i].offset;
                exteriorAutomap.buildingNameplates[i].upperLeftCorner = exteriorAutomap.buildingNameplates[i].textLabel.Position + new Vector2(0.0f, -exteriorAutomap.buildingNameplates[i].height * 0.5f);
                exteriorAutomap.buildingNameplates[i].upperRightCorner = exteriorAutomap.buildingNameplates[i].textLabel.Position + new Vector2(exteriorAutomap.buildingNameplates[i].width, -exteriorAutomap.buildingNameplates[i].height * 0.5f);
                exteriorAutomap.buildingNameplates[i].lowerLeftCorner = exteriorAutomap.buildingNameplates[i].textLabel.Position + new Vector2(0.0f, +exteriorAutomap.buildingNameplates[i].height * 0.5f);
                exteriorAutomap.buildingNameplates[i].lowerRightCorner = exteriorAutomap.buildingNameplates[i].textLabel.Position + new Vector2(exteriorAutomap.buildingNameplates[i].width, +exteriorAutomap.buildingNameplates[i].height * 0.5f);
                //exteriorAutomap.buildingNameplates[i].textLabel.Update();
            }
        }

        #region Private Methods

        /// <summary>
        /// tests for availability and initializes class resources like GameObject for automap, ExteriorAutomap class and layerAutomap.
        /// Does not rely solely on GameObject.Find (which skips inactive objects). Falls back to finding the scene
        /// ExteriorAutomap even when inactive and reactivates it outdoors via EnsureExteriorAutomapActive.
        /// Never throws — null-guards all dereferences so OnPush/Setup cannot softlock.
        /// </summary>
        private void InitGlobalResources()
        {
            if (!gameobjectExteriorAutomap)
            {
                // GameObject.Find skips inactive objects — ExteriorAutomap is deactivated indoors
                // and may stay inactive after Showcase EnableExteriorParent() teleports.
                gameobjectExteriorAutomap = GameObject.Find("Automap/ExteriorAutomap");
            }

            if (!exteriorAutomap)
            {
                if (gameobjectExteriorAutomap != null)
                    exteriorAutomap = gameobjectExteriorAutomap.GetComponent<ExteriorAutomap>();
            }

            // Fallback: locate inactive scene ExteriorAutomap and reactivate if outdoors
            if (exteriorAutomap == null || gameobjectExteriorAutomap == null || !gameobjectExteriorAutomap.activeInHierarchy)
            {
                ExteriorAutomap ensured = ExteriorAutomap.EnsureExteriorAutomapActive();
                if (ensured != null)
                {
                    exteriorAutomap = ensured;
                    gameobjectExteriorAutomap = ensured.gameObject;
                }
            }

            if (gameobjectExteriorAutomap == null)
            {
                DaggerfallUnity.LogMessage("GameObject \"Automap/ExteriorAutomap\" missing! Create a GameObject called \"Automap\" in root of hierarchy and add a GameObject \"ExteriorAutomap\" to it, to this add script Game/ExteriorAutomap!\"", true);
                return;
            }

            if (exteriorAutomap == null)
            {
                exteriorAutomap = gameobjectExteriorAutomap.GetComponent<ExteriorAutomap>();
                if (exteriorAutomap == null)
                {
                    DaggerfallUnity.LogMessage("Script DafferfallAutomap is missing in GameObject \"ExteriorAutomap\"! GameObject \"ExteriorAutomap\" must have script Game/ExteriorAutomap attached!\"", true);
                }
            }
        }

        /// <summary>
        /// resizes GUI elements automap render panel (and the needed RenderTexture and Texture2D) and compass
        /// </summary>
        private void ResizeGUIelementsOnDemand()
        {
            if (dummyPanelAutomap == null || panelRenderAutomap == null)
                return;

            if (oldPositionNativePanel != NativePanel.Rectangle || oldCustomScreenRect != DaggerfallUI.Instance.CustomScreenRect)
            {
                // get panelRenderAutomap position and size from dummyPanelAutomap rectangle
                if (DaggerfallUI.Instance.CustomScreenRect == null)
                    panelRenderAutomap.Position = dummyPanelAutomap.Rectangle.position;
                else
                    panelRenderAutomap.Position = dummyPanelAutomap.ScreenToLocal(dummyPanelAutomap.Rectangle.position);
                //panelRenderAutomap.Size = new Vector2(dummyPanelAutomap.InteriorWidth, dummyPanelAutomap.InteriorHeight);
                panelRenderAutomap.Size = new Vector2(dummyPanelAutomap.Rectangle.width, dummyPanelAutomap.Rectangle.height);

                //Debug.Log(String.Format("dummy panel size: {0}, {1}; {2}, {3}; {4}, {5}; {6}, {7}\n", NativePanel.InteriorWidth, NativePanel.InteriorHeight, ParentPanel.InteriorWidth, ParentPanel.InteriorHeight, dummyPanelAutomap.InteriorWidth, dummyPanelAutomap.InteriorHeight, parentPanel.InteriorWidth, parentPanel.InteriorHeight));
                //Debug.Log(String.Format("dummy panel pos: {0}, {1}; {2}, {3}; {4}, {5}; {6}, {7}\n", NativePanel.Rectangle.xMin, NativePanel.Rectangle.yMin, ParentPanel.Rectangle.xMin, ParentPanel.Rectangle.yMin, dummyPanelAutomap.Rectangle.xMin, dummyPanelAutomap.Rectangle.yMin, parentPanel.Rectangle.xMin, parentPanel.Rectangle.yMin));
                //Vector2 positionPanelRenderAutomap = new Vector2(dummyPanelAutomap.InteriorWidth, dummyPanelAutomap.InteriorHeight);
                Vector2 positionPanelRenderAutomap = new Vector2(dummyPanelAutomap.Rectangle.width, dummyPanelAutomap.Rectangle.height);
                CreateExteriorAutomapTextures((int)positionPanelRenderAutomap.x, (int)positionPanelRenderAutomap.y);
                UpdateAutomapView();

                // get compass position from dummyPanelCompass rectangle
                if (compass != null && dummyPanelCompass != null)
                {
                    Vector2 scale = NativePanel.LocalScale;
                    compass.Position = dummyPanelCompass.Rectangle.position;
                    compass.Scale = scale;
                }

                oldPositionNativePanel = NativePanel.Rectangle;
                oldCustomScreenRect = DaggerfallUI.Instance.CustomScreenRect;
            }
        }

        /// <summary>
        /// creates RenderTexture with the required size if it is not present or its old size differs from the expected size.
        /// Size must match the panel's native pixel dimensions so WorldToScreenPoint nameplate coords stay exact.
        /// </summary>
        /// <param name="width"> the expected width of the RenderTexture </param>
        /// <param name="height"> the expected height of the RenderTexture </param>
        private void CreateExteriorAutomapTextures(int width, int height)
        {
            if (cameraExteriorAutomap == null)
                return;

            if ((!renderTextureExteriorAutomap) || (oldRenderTextureExteriorAutomapWidth != width) || (oldRenderTextureExteriorAutomapHeight != height))
            {
                cameraExteriorAutomap.targetTexture = null;
                if (renderTextureExteriorAutomap)
                    UnityEngine.Object.Destroy(renderTextureExteriorAutomap);
                if (textureExteriorAutomap)
                {
                    UnityEngine.Object.Destroy(textureExteriorAutomap);
                    textureExteriorAutomap = null;
                }

                renderTextureExteriorAutomap = new RenderTexture(width, height, renderTextureExteriorAutomapDepth);
                renderTextureExteriorAutomap.filterMode = FilterMode.Bilinear;
                renderTextureExteriorAutomap.antiAliasing = 1;
                cameraExteriorAutomap.targetTexture = renderTextureExteriorAutomap;

                oldRenderTextureExteriorAutomapWidth = width;
                oldRenderTextureExteriorAutomapHeight = height;
            }
        }

        /// <summary>
        /// computes the camera zoom (but does not apply it to the camera)
        /// </summary>
        /// <returns>the camera zoom</returns>
        private float ComputeZoom()
        {
            float zoom;

            // old behaviour - make zoom dependent on location size
            //zoom = locationSizeBasedStartZoomMultiplier * Math.Max(exteriorAutomap.LocationWidth, exteriorAutomap.LocationHeight) * exteriorAutomap.LayoutMultiplier;
            // new behaviour - fixed zoom for all locations
            zoom = startZoomMultiplier * Math.Max(exteriorAutomap.NumMaxBlocksX, exteriorAutomap.NumMaxBlocksY) * exteriorAutomap.LayoutMultiplier;

            return Math.Min(minZoom * exteriorAutomap.LayoutMultiplier, Math.Max(maxZoom * exteriorAutomap.LayoutMultiplier, zoom));
        }

        /// <summary>
        /// resets the automap camera position for active view mode
        /// </summary>
        private void ResetCameraPosition()
        {
            // then set camera transform according to grid-button (view mode) setting
            ResetCameraTransform();
        }

        /// <summary>
        /// resets the camera transform of the 2D view mode
        /// </summary>
        private void ResetCameraTransform()
        {            
            cameraExteriorAutomap.transform.position = exteriorAutomap.GameobjectPlayerMarkerArrow.transform.position + new Vector3(0.0f, 10.0f, 0.0f); //Vector3.zero + Vector3.up * cameraHeight;
            cameraExteriorAutomap.transform.rotation = Quaternion.Euler(90.0f, 0.0f, 0.0f);
            //cameraExteriorAutomap.transform.LookAt(Vector3.zero);            
        }

        #endregion

        #region Actions (Callbacks for Mouse Events and Hotkeys)

        /// <summary>
        /// action for move forward
        /// </summary>
        private void ActionMoveForward()
        {
            Vector3 translation;
            translation = cameraExteriorAutomap.transform.up * scrollUpDownSpeed * Time.unscaledDeltaTime * exteriorAutomap.LayoutMultiplier;
            translation.y = 0.0f; // comment this out for movement along camera optical axis
            cameraExteriorAutomap.transform.position += translation;
            UpdateAutomapView();
        }

        /// <summary>
        /// action for move backward
        /// </summary>
        private void ActionMoveBackward()
        {
            Vector3 translation;
            translation = -cameraExteriorAutomap.transform.up * scrollUpDownSpeed * Time.unscaledDeltaTime * exteriorAutomap.LayoutMultiplier;
            translation.y = 0.0f; // comment this out for movement along camera optical axis
            cameraExteriorAutomap.transform.position += translation;
            UpdateAutomapView();
        }

        /// <summary>
        /// action for move left
        /// </summary>
        private void ActionMoveLeft()
        {
            Vector3 translation = -cameraExteriorAutomap.transform.right * scrollLeftRightSpeed * Time.unscaledDeltaTime * exteriorAutomap.LayoutMultiplier;
            translation.y = 0.0f; // comment this out for movement perpendicular to camera optical axis and up vector
            cameraExteriorAutomap.transform.position += translation;
            UpdateAutomapView();
        }

        /// <summary>
        /// action for move right
        /// </summary>
        private void ActionMoveRight()
        {
            Vector3 translation = cameraExteriorAutomap.transform.right * scrollLeftRightSpeed * Time.unscaledDeltaTime * exteriorAutomap.LayoutMultiplier;
            translation.y = 0.0f; // comment this out for movement perpendicular to camera optical axis and up vector
            cameraExteriorAutomap.transform.position += translation;
            UpdateAutomapView();
        }

        /// <summary>
        /// action for rotating map to the left
        /// </summary>
        private void ActionRotateLeft()
        {
            ActionRotate(+rotateSpeed);
        }

        /// <summary>
        /// action for rotating map to the right
        /// </summary>
        private void ActionRotateRight()
        {
            ActionRotate(-rotateSpeed);
        }

        private void ActionRotate(float rotationAmount)
        {
            cameraExteriorAutomap.transform.RotateAround(cameraExteriorAutomap.transform.position, -Vector3.up, -rotationAmount * Time.unscaledDeltaTime);
            exteriorAutomap.RotateBuildingNameplates(rotationAmount * Time.unscaledDeltaTime);
            UpdateAutomapView();
        }

        /// <summary>
        /// action for rotating around player pos to the left
        /// </summary>
        private void ActionRotateAroundPlayerPosLeft()
        {
            ActionRotateAroundPlayerPos(+rotateSpeed);
        }

        /// <summary>
        /// action for rotating around player pos to the right
        /// </summary>
        private void ActionRotateAroundPlayerPosRight()
        {
            ActionRotateAroundPlayerPos(-rotateSpeed);
        }

        private void ActionRotateAroundPlayerPos(float rotationAmount)
        {
            cameraExteriorAutomap.transform.RotateAround(exteriorAutomap.GameobjectPlayerMarkerArrow.transform.position, -Vector3.up, -rotationAmount * Time.unscaledDeltaTime);
            exteriorAutomap.RotateBuildingNameplates(rotationAmount * Time.unscaledDeltaTime);
            UpdateAutomapView();
        }

        /// <summary>
        /// action for moving upstairs
        /// </summary>
        private void ActionMoveUpstairs()
        {
            //cameraExteriorAutomap.transform.position += Vector3.up * moveUpstairsDownstairsSpeed * Time.unscaledDeltaTime;
            ActionZoom(-zoomSpeed * Time.unscaledDeltaTime);
            UpdateAutomapView();
        }

        /// <summary>
        /// action for moving downstairs
        /// </summary>
        private void ActionMoveDownstairs()
        {
            //cameraExteriorAutomap.transform.position += Vector3.down * moveUpstairsDownstairsSpeed * Time.unscaledDeltaTime;
            ActionZoom(zoomSpeed * Time.unscaledDeltaTime);
            UpdateAutomapView();
        }

        /// <summary>
        /// action for zooming in/out
        /// </summary>
        private void ActionZoom(float speed)
        {
            float zoomSpeedCompensated = speed * exteriorAutomap.LayoutMultiplier; // * cameraExteriorAutomap.transform.position.y * exteriorAutomap.LayoutMultiplier;
            //Vector3 translation = cameraExteriorAutomap.transform.forward * zoomSpeedCompensated;
            //cameraExteriorAutomap.transform.position += translation;
            //cameraExteriorAutomap.transform.position = new Vector3(cameraExteriorAutomap.transform.position.x, Math.Max(maxZoom, cameraExteriorAutomap.transform.position.y), cameraExteriorAutomap.transform.position.z);
            cameraExteriorAutomap.orthographicSize += zoomSpeedCompensated;
            cameraExteriorAutomap.orthographicSize = Math.Min(minZoom * exteriorAutomap.LayoutMultiplier, (Math.Max(maxZoom * exteriorAutomap.LayoutMultiplier, cameraExteriorAutomap.orthographicSize)));
            UpdateAutomapView();
        }

        /// <summary>
        /// action for applying minimum zoom
        /// </summary>
        private void ActionApplyMinZoom()
        {
            cameraExteriorAutomap.orthographicSize = minZoom * exteriorAutomap.LayoutMultiplier;
            UpdateAutomapView();
        }

        /// <summary>
        /// action for applying maximum zoom
        /// </summary>
        public void ActionApplyMaxZoom()
        {
            cameraExteriorAutomap.orthographicSize = maxZoom * exteriorAutomap.LayoutMultiplier;
            UpdateAutomapView();
        }

        /// <summary>
        /// action for moving camera to the left border of the current location
        /// </summary>
        private void ActionMoveToWestLocationBorder()
        {
            Vector3 pos = exteriorAutomap.GetLocationBorderPos(ExteriorAutomap.LocationBorder.Left);
            cameraExteriorAutomap.transform.position = new Vector3(pos.x, cameraExteriorAutomap.transform.position.y, cameraExteriorAutomap.transform.position.z);
            UpdateAutomapView();
        }

        /// <summary>
        /// action for moving camera to the right border of the current location
        /// </summary>
        private void ActionMoveToEastLocationBorder()
        {
            Vector3 pos = exteriorAutomap.GetLocationBorderPos(ExteriorAutomap.LocationBorder.Right);
            cameraExteriorAutomap.transform.position = new Vector3(pos.x, cameraExteriorAutomap.transform.position.y, cameraExteriorAutomap.transform.position.z);
            UpdateAutomapView();
        }

        /// <summary>
        /// action for moving camera to the top border of the current location
        /// </summary>
        private void ActionMoveToNorthLocationBorder()
        {
            Vector3 pos = exteriorAutomap.GetLocationBorderPos(ExteriorAutomap.LocationBorder.Top);
            cameraExteriorAutomap.transform.position = new Vector3(cameraExteriorAutomap.transform.position.x, cameraExteriorAutomap.transform.position.y, pos.z);
            UpdateAutomapView();
        }

        /// <summary>
        /// action for moving camera to the bottom border of the current location
        /// </summary>
        private void ActionMoveToSouthLocationBorder()
        {
            Vector3 pos = exteriorAutomap.GetLocationBorderPos(ExteriorAutomap.LocationBorder.Bottom);
            cameraExteriorAutomap.transform.position = new Vector3(cameraExteriorAutomap.transform.position.x, cameraExteriorAutomap.transform.position.y, pos.z);
            UpdateAutomapView();
        }

        /// <summary>
        /// action for switching to next exterior automap view mode
        /// </summary>
        private void ActionSwitchToNextExteriorAutomapViewMode()
        {
            exteriorAutomap.SwitchToNextExteriorAutomapViewMode();
            UpdateAutomapView();
        }

        /// <summary>
        /// action for switching to exterior automap view mode "original"
        /// </summary>
        private void ActionSwitchToExteriorAutomapViewModeOriginal()
        {
            exteriorAutomap.SwitchToExteriorAutomapViewModeOriginal();
            UpdateAutomapView();
        }

        /// <summary>
        /// action for switching to exterior automap view mode "extra"
        /// </summary>
        private void ActionSwitchToExteriorAutomapViewModeExtra()
        {
            exteriorAutomap.SwitchToExteriorAutomapViewModeExtra();
            UpdateAutomapView();
        }

        /// <summary>
        /// action for switching to exterior automap view mode "all"
        /// </summary>
        private void ActionSwitchToExteriorAutomapViewModeAll()
        {
            exteriorAutomap.SwitchToExteriorAutomapViewModeAll();
            UpdateAutomapView();
        }

        /// <summary>
        /// action for switching to automap background to original background
        /// </summary>
        private void ActionSwitchToExteriorAutomapBackgroundOriginal()
        {
            dummyPanelAutomap.BackgroundTexture = null;
            UpdateAutomapView();
        }

        /// <summary>
        /// action for switching to automap background to background alternative 1
        /// </summary>
        private void ActionSwitchToExteriorAutomapBackgroundAlternative1()
        {
            dummyPanelAutomap.BackgroundTexture = textureBackgroundAlternative1;
            UpdateAutomapView();
        }

        /// <summary>
        /// action for switching to automap background to background alternative 2
        /// </summary>
        private void ActionSwitchToExteriorAutomapBackgroundAlternative2()
        {
            dummyPanelAutomap.BackgroundTexture = textureBackgroundAlternative2;
            UpdateAutomapView();
        }

        /// <summary>
        /// action for switching to automap background to background alternative 3
        /// </summary>
        private void ActionSwitchToExteriorAutomapBackgroundAlternative3()
        {
            dummyPanelAutomap.BackgroundTexture = textureBackgroundAlternative3;
            UpdateAutomapView();
        }

        /// <summary>
        /// action for focusing player position
        /// </summary>
        private void ActionFocusPlayerPosition()
        {
            // focus player position (set camera to player position)
            cameraExteriorAutomap.transform.position = exteriorAutomap.GameobjectPlayerMarkerArrow.transform.position + new Vector3(0.0f, 10.0f, 0.0f);
            UpdateAutomapView();
        }

        /// <summary>Public Focus on Me — centers the local/town map on the player (R3 / button).</summary>
        public void FocusOnPlayer()
        {
            if (cameraExteriorAutomap == null || exteriorAutomap == null)
                return;
            ActionFocusPlayerPosition();
            // Zoom to a comfortable close-up so the player marker is immediately readable.
            // maxZoom (25) = closest, minZoom (250) = farthest.
            const float focusOrtho = 55f;
            float layout = exteriorAutomap != null ? exteriorAutomap.LayoutMultiplier : 1f;
            if (layout <= 0f)
                layout = 1f;
            cameraExteriorAutomap.orthographicSize = Mathf.Clamp(
                focusOrtho * layout,
                maxZoom * layout,
                minZoom * layout);
            zoomLevel = cameraExteriorAutomap.orthographicSize;
            UpdateAutomapView();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        /// <summary>
        /// action for reset view
        /// </summary>
        private void ActionResetView()
        {
            // reset values to default
            ResetCameraPosition();
            zoomLevel = ComputeZoom();
            cameraExteriorAutomap.orthographicSize = zoomLevel;
            exteriorAutomap.ResetRotationBuildingNameplates();            
            UpdateAutomapView();
        }

        #endregion

        #region Event Handlers

        private void PanelAutomap_OnMouseScrollUp(BaseScreenComponent sender)
        {
            ActionZoom(-zoomSpeedMouseWheel);
        }

        private void PanelAutomap_OnMouseScrollDown(BaseScreenComponent sender)
        {
            ActionZoom(zoomSpeedMouseWheel);
        }

        private void PanelAutomap_OnMouseDown(BaseScreenComponent sender, Vector2 position)
        {
            if (alreadyInMouseDown)
                return;

            Vector2 mousePosition = new Vector2(InputManager.Instance.MousePosition.x, AScreen.height - InputManager.Instance.MousePosition.y);
            oldMousePosition = mousePosition;
            leftMouseDownOnPanelAutomap = true;
            alreadyInMouseDown = true;
        }

        private void PanelAutomap_OnMouseUp(BaseScreenComponent sender, Vector2 position)
        {
            leftMouseDownOnPanelAutomap = false;
            alreadyInMouseDown = false;
        }

        private void PanelAutomap_OnRightMouseDown(BaseScreenComponent sender, Vector2 position)
        {
            if (alreadyInRightMouseDown)
                return;

            Vector2 mousePosition = new Vector2(InputManager.Instance.MousePosition.x, AScreen.height - InputManager.Instance.MousePosition.y);
            oldMousePosition = mousePosition;
            rightMouseDownOnPanelAutomap = true;
            alreadyInRightMouseDown = true;
        }

        private void PanelAutomap_OnRightMouseUp(BaseScreenComponent sender, Vector2 position)
        {
            rightMouseDownOnPanelAutomap = false;
            alreadyInRightMouseDown = false;
        }

        private void GridButton_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            if (InDragMode())
                return;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            ActionSwitchToNextExteriorAutomapViewMode();
        }

        private void GridButton_OnRightMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            if (InDragMode())
                return;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        private void ForwardButton_OnMouseDown(BaseScreenComponent sender, Vector2 position)
        {
            if (InDragMode() || alreadyInMouseDown)
                return;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            forwardButton.SuppressToolTip = true;

            leftMouseDownOnForwardButton = true;
            alreadyInMouseDown = true;
        }

        private void ForwardButton_OnMouseUp(BaseScreenComponent sender, Vector2 position)
        {
            forwardButton.SuppressToolTip = false;

            leftMouseDownOnForwardButton = false;
            alreadyInMouseDown = false;
        }

        private void ForwardButton_OnRightMouseDown(BaseScreenComponent sender, Vector2 position)
        {
            if (InDragMode() || alreadyInRightMouseDown)
                return;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            forwardButton.SuppressToolTip = true;

            rightMouseDownOnForwardButton = true;
            alreadyInRightMouseDown = true;
        }

        private void ForwardButton_OnRightMouseUp(BaseScreenComponent sender, Vector2 position)
        {
            forwardButton.SuppressToolTip = false;

            rightMouseDownOnForwardButton = false;
            alreadyInRightMouseDown = false;
        }

        private void BackwardButton_OnMouseDown(BaseScreenComponent sender, Vector2 position)
        {
            if (InDragMode() || alreadyInMouseDown)
                return;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            backwardButton.SuppressToolTip = true;

            leftMouseDownOnBackwardButton = true;
            alreadyInMouseDown = true;
        }

        private void BackwardButton_OnMouseUp(BaseScreenComponent sender, Vector2 position)
        {
            backwardButton.SuppressToolTip = false;

            leftMouseDownOnBackwardButton = false;
            alreadyInMouseDown = false;
        }

        private void BackwardButton_OnRightMouseDown(BaseScreenComponent sender, Vector2 position)
        {
            if (InDragMode() || alreadyInRightMouseDown)
                return;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            backwardButton.SuppressToolTip = true;

            rightMouseDownOnBackwardButton = true;
            alreadyInRightMouseDown = true;
        }

        private void BackwardButton_OnRightMouseUp(BaseScreenComponent sender, Vector2 position)
        {
            backwardButton.SuppressToolTip = false;

            rightMouseDownOnBackwardButton = false;
            alreadyInRightMouseDown = false;
        }

        private void LeftButton_OnMouseDown(BaseScreenComponent sender, Vector2 position)
        {
            if (InDragMode() || alreadyInMouseDown)
                return;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            leftButton.SuppressToolTip = true;

            leftMouseDownOnLeftButton = true;
            alreadyInMouseDown = true;
        }

        private void LeftButton_OnMouseUp(BaseScreenComponent sender, Vector2 position)
        {
            leftButton.SuppressToolTip = false;

            leftMouseDownOnLeftButton = false;
            alreadyInMouseDown = false;
        }

        private void LeftButton_OnRightMouseDown(BaseScreenComponent sender, Vector2 position)
        {
            if (InDragMode() || alreadyInRightMouseDown)
                return;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            leftButton.SuppressToolTip = true;

            rightMouseDownOnLeftButton = true;
            alreadyInRightMouseDown = true;
        }

        private void LeftButton_OnRightMouseUp(BaseScreenComponent sender, Vector2 position)
        {
            leftButton.SuppressToolTip = false;

            rightMouseDownOnLeftButton = false;
            alreadyInRightMouseDown = false;
        }

        private void RightButton_OnMouseDown(BaseScreenComponent sender, Vector2 position)
        {
            if (InDragMode() || alreadyInMouseDown)
                return;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            rightButton.SuppressToolTip = true;

            leftMouseDownOnRightButton = true;
            alreadyInMouseDown = true;
        }

        private void RightButton_OnMouseUp(BaseScreenComponent sender, Vector2 position)
        {
            rightButton.SuppressToolTip = false;

            leftMouseDownOnRightButton = false;
            alreadyInMouseDown = false;
        }

        private void RightButton_OnRightMouseDown(BaseScreenComponent sender, Vector2 position)
        {
            if (InDragMode() || alreadyInRightMouseDown)
                return;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            rightButton.SuppressToolTip = true;

            rightMouseDownOnRightButton = true;
            alreadyInRightMouseDown = true;
        }

        private void RightButton_OnRightMouseUp(BaseScreenComponent sender, Vector2 position)
        {
            rightButton.SuppressToolTip = false;

            rightMouseDownOnRightButton = false;
            alreadyInRightMouseDown = false;
        }

        private void RotateLeftButton_OnMouseDown(BaseScreenComponent sender, Vector2 position)
        {
            if (InDragMode() || alreadyInMouseDown)
                return;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            rotateLeftButton.SuppressToolTip = true;

            leftMouseDownOnRotateLeftButton = true;
            alreadyInMouseDown = true;
        }

        private void RotateLeftButton_OnMouseUp(BaseScreenComponent sender, Vector2 position)
        {
            rotateLeftButton.SuppressToolTip = false;

            leftMouseDownOnRotateLeftButton = false;
            alreadyInMouseDown = false;
        }

        private void RotateLeftButton_OnRightMouseDown(BaseScreenComponent sender, Vector2 position)
        {
            if (InDragMode() || alreadyInMouseDown)
                return;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            rotateLeftButton.SuppressToolTip = true;

            rightMouseDownOnRotateLeftButton = true;
            alreadyInMouseDown = true;
        }

        private void RotateLeftButton_OnRightMouseUp(BaseScreenComponent sender, Vector2 position)
        {
            rotateLeftButton.SuppressToolTip = false;

            rightMouseDownOnRotateLeftButton = false;
            alreadyInMouseDown = false;
        }

        private void RotateRightButton_OnMouseDown(BaseScreenComponent sender, Vector2 position)
        {
            if (InDragMode() || alreadyInMouseDown)
                return;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            rotateRightButton.SuppressToolTip = true;

            leftMouseDownOnRotateRightButton = true;
            alreadyInMouseDown = true;
        }

        private void RotateRightButton_OnMouseUp(BaseScreenComponent sender, Vector2 position)
        {
            rotateRightButton.SuppressToolTip = false;

            leftMouseDownOnRotateRightButton = false;
            alreadyInMouseDown = false;
        }

        private void RotateRightButton_OnRightMouseDown(BaseScreenComponent sender, Vector2 position)
        {
            if (InDragMode() || alreadyInMouseDown)
                return;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            rotateRightButton.SuppressToolTip = true;

            rightMouseDownOnRotateRightButton = true;
            alreadyInMouseDown = true;
        }

        private void RotateRightButton_OnRightMouseUp(BaseScreenComponent sender, Vector2 position)
        {
            rotateRightButton.SuppressToolTip = false;

            rightMouseDownOnRotateRightButton = false;
            alreadyInMouseDown = false;
        }

        private void UpstairsButton_OnMouseDown(BaseScreenComponent sender, Vector2 position)
        {
            if (InDragMode() || alreadyInMouseDown)
                return;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            upstairsButton.SuppressToolTip = true;

            leftMouseDownOnUpstairsButton = true;
            alreadyInMouseDown = true;
        }

        private void UpstairsButton_OnMouseUp(BaseScreenComponent sender, Vector2 position)
        {
            upstairsButton.SuppressToolTip = false;

            leftMouseDownOnUpstairsButton = false;
            alreadyInMouseDown = false;
        }


        private void DownstairsButton_OnMouseDown(BaseScreenComponent sender, Vector2 position)
        {
            if (InDragMode() || alreadyInMouseDown)
                return;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            downstairsButton.SuppressToolTip = true;

            leftMouseDownOnDownstairsButton = true;
            alreadyInMouseDown = true;
        }

        private void DownstairsButton_OnMouseUp(BaseScreenComponent sender, Vector2 position)
        {
            downstairsButton.SuppressToolTip = false;

            leftMouseDownOnDownstairsButton = false;
            alreadyInMouseDown = false;
        }

        private void UpstairsButton_OnRightMouseDown(BaseScreenComponent sender, Vector2 position)
        {
            if (InDragMode() || alreadyInRightMouseDown)
                return;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            upstairsButton.SuppressToolTip = true;

            rightMouseDownOnUpstairsButton = true;
            alreadyInRightMouseDown = true;
        }

        private void UpstairsButton_OnRightMouseUp(BaseScreenComponent sender, Vector2 position)
        {
            upstairsButton.SuppressToolTip = false;

            rightMouseDownOnUpstairsButton = false;
            alreadyInRightMouseDown = false;
        }


        private void DownstairsButton_OnRightMouseDown(BaseScreenComponent sender, Vector2 position)
        {
            if (InDragMode() || alreadyInRightMouseDown)
                return;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            downstairsButton.SuppressToolTip = true;

            rightMouseDownOnDownstairsButton = true;
            alreadyInRightMouseDown = true;
        }

        private void DownstairsButton_OnRightMouseUp(BaseScreenComponent sender, Vector2 position)
        {
            downstairsButton.SuppressToolTip = false;

            rightMouseDownOnDownstairsButton = false;
            alreadyInRightMouseDown = false;
        }

        private void ExitButton_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            if (InDragMode())
                return;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            CloseWindow();
        }

        private void Compass_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            if (InDragMode())
                return;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            ActionFocusPlayerPosition();
        }

        private void Compass_OnRightMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            if (InDragMode())
                return;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            ActionResetView();
        }

        #endregion
    }
}
