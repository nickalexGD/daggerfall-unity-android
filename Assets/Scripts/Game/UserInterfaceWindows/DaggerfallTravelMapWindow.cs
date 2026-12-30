// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity
// Original Author: Lypyl (lypyl@dfworkshop.net), Gavin Clayton (interkarma@dfworkshop.net)
// Contributors:    Hazelnut, TheLacus
// 
// Notes:
//

using UnityEngine;
using System;
using System.Linq;
using System.IO;
using DaggerfallConnect;
using DaggerfallConnect.Utility;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Game.UserInterface;
using System.Collections.Generic;
using Wenzil.Console;
using Wenzil.Console.Commands;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Utility.AssetInjection;
using DaggerfallWorkshop.Game.Questing;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Implements Daggerfall's travel map.
    /// </summary>
    public class DaggerfallTravelMapWindow : DaggerfallPopupWindow
    {
        #region Fields

        protected const int betonyIndex = 19;

        protected const string overworldImgName                       = "TRAV0I00.IMG";
        protected const string regionPickerImgName                    = "TRAV0I01.IMG";
        protected const string findAtButtonImgName                    = "TRAV0I03.IMG";
        protected const string locationFilterButtonEnabledImgName     = "TRAV01I0.IMG";
        protected const string locationFilterButtonDisabledImgName    = "TRAV01I1.IMG";
        protected const string downArrowImgName                       = "TRAVAI05.IMG";
        protected const string upArrowImgName                         = "TRAVBI05.IMG";
        protected const string rightArrowImgName                      = "TRAVCI05.IMG";
        protected const string leftArrowImgName                       = "TRAVDI05.IMG";
        protected const string regionBorderImgName                    = "MBRD00I0.IMG";
        protected const string colorPaletteColName                    = "FMAP_PAL.COL";
        protected const int regionPanelOffset                         = 12;
        protected const int identifyFlashCount                        = 4;
        protected const int identifyFlashCountSelected                = 2;
        protected const float identifyFlashInterval                   = 0.5f;
        protected const int dotsOutlineThickness                      = 1;
        protected Color32 dotOutlineColor                             = new Color32(0, 0, 0, 128);
        protected Vector2[] outlineDisplacements =
        {
            new Vector2(-0.5f, -0f),
            new Vector2(0f, -0.5f),
            new Vector2(0f, 0.5f),
            new Vector2(0.5f, 0f)
        };

        protected DaggerfallTravelPopUp popUp;

        protected Dictionary<string, Vector2> offsetLookup = new Dictionary<string, Vector2>();
        protected string[] selectedRegionMapNames;

        protected Place gotoPlace; // Used by journal click-through to fast travel to a specific quest location
        // Lightweight focus target for modern contracts (no Place/Quest resource required).
        protected bool hasGotoLocation;
        /// <summary>
        /// When true, GotoLocation only pans/highlights — StopIdentify must not auto-open
        /// the travel confirmation popup (Quick-Travel drawer browsing / contract Travel Map).
        /// </summary>
        protected bool gotoLocationBrowseOnly;
        protected int gotoLocationRegionIndex = -1;
        protected string gotoLocationRegionName;
        protected int gotoLocationMapId;
        protected string gotoLocationName;
        /// <summary>Browse-only flag for <see cref="GotoMapPixel"/> (open camps).</summary>
        protected bool gotoMapPixelBrowseOnly;

        protected DFBitmap regionPickerBitmap;
        protected DFRegion currentDFRegion;
        protected int currentDFRegionIndex = -1;
        protected int lastQueryLocationIndex = -1;
        protected string lastQueryLocationName;
        protected ContentReader.MapSummary locationSummary;

        protected KeyCode toggleClosedBinding;

        protected Panel borderPanel;
        protected Panel regionTextureOverlayPanel;
        protected Panel[] regionLocationDotsOutlinesOverlayPanel;
        protected Panel regionLocationDotsOverlayPanel;
        protected Panel playerRegionOverlayPanel;
        protected Panel identifyOverlayPanel;

        protected TextLabel regionLabel;

        protected Texture2D overworldTexture;
        protected Texture2D identifyTexture;
        protected Texture2D locationDotsTexture;
        protected Texture2D locationDotsOutlineTexture;
        protected Texture2D findButtonTexture;
        protected Texture2D atButtonTexture;
        protected Texture2D dungeonFilterButtonEnabled;
        protected Texture2D dungeonFilterButtonDisabled;
        protected Texture2D templesFilterButtonEnabled;
        protected Texture2D templesFilterButtonDisabled;
        protected Texture2D homesFilterButtonEnabled;
        protected Texture2D homesFilterButtonDisabled;
        protected Texture2D townsFilterButtonEnabled;
        protected Texture2D townsFilterButtonDisabled;
        protected Texture2D upArrowTexture;
        protected Texture2D downArrowTexture;
        protected Texture2D leftArrowTexture;
        protected Texture2D rightArrowTexture;
        protected Texture2D borderTexture;

        protected Button findButton;
        protected Button atButton;
        protected Button exitButton;
        protected Button horizontalArrowButton    = new Button();
        protected Button verticalArrowButton      = new Button();
        protected Button dungeonsFilterButton     = new Button();
        protected Button templesFilterButton      = new Button();
        protected Button homesFilterButton        = new Button();
        protected Button townsFilterButton        = new Button();

        protected Rect playerRegionOverlayPanelRect   = new Rect(0, 0, 320, 200);
        protected Rect regionTextureOverlayPanelRect  = new Rect(0, regionPanelOffset, 320, 160);
        protected Rect dungeonsFilterButtonSrcRect    = new Rect(0, 0, 99, 11);
        protected Rect templesFilterButtonSrcRect     = new Rect(0, 11, 99, 11);
        protected Rect homesFilterButtonSrcRect       = new Rect(99, 0, 80, 11);
        protected Rect townsFilterButtonSrcRect       = new Rect(99, 11, 80, 11);
        protected Rect findButtonRect                 = new Rect(0, 0, 45, 11);
        protected Rect atButtonRect                   = new Rect(0, 11, 45, 11);

        protected Color32[] identifyPixelBuffer;
        protected Color32[] locationDotsPixelBuffer;
        protected Color32[] locationDotsOutlinePixelBuffer;
        protected Color32[] locationPixelColors;              // Pixel colors for different location types
        protected Color identifyFlashColor;

        protected int zoomfactor                  = 2;
        protected int mouseOverRegion             = -1;
        protected int selectedRegion              = -1;
        protected int mapIndex                    = 0;        // Current index of loaded map from selectedRegionMapNames
        protected float scale                     = 1.0f;
        protected float identifyLastChangeTime    = 0;
        protected float identifyChanges           = 0;

        protected bool identifyState          = false;
        protected bool identifying            = false;
        protected bool locationSelected       = false;
        protected bool findingLocation        = false;
        protected bool zoom                   = false;        // Toggles zoom mode
        protected bool teleportationTravel    = false;        // Indicates travel should be by teleportation
        protected static bool revealUndiscoveredLocations;    // Flag used to indicate cheat/debugging mode for revealing undiscovered locations

        protected bool filterDungeons = false;
        protected bool filterTemples = false;
        protected bool filterHomes = false;
        protected bool filterTowns = false;

        protected Vector2 lastMousePos = Vector2.zero;
        protected Vector2 zoomOffset = Vector2.zero;
        protected Vector2 zoomPosition = Vector2.zero;

        // Cursor-free gamepad focus
        protected int gamepadRegionFocus = -1;
        protected int gamepadLocationFocus = -1;
        protected readonly List<ContentReader.MapSummary> gamepadLocationList = new List<ContentReader.MapSummary>(128);
        protected int gamepadFilterCycle = 0;

        // Full-width opaque controller legend in the ParentPanel bottom letterbox (PR #62 style)
        static readonly Color ControllerLegendBg = new Color(0.07f, 0.07f, 0.09f, 1.0f);
        static readonly Color ControllerLegendGold = new Color(0.85f, 0.68f, 0.25f, 1f);
        static readonly Color ControllerLegendText = new Color(0.95f, 0.92f, 0.78f, 1f);
        Panel controllerLegendBar;
        Panel controllerLegendAccent;
        TextLabel controllerLegendLabel;
        bool controllerLegendAdded;

        // Touch Focus on Me chrome (hidden while controller mode is active)
        Button focusOnMeButton;
        TextLabel focusHint;

        // Modern bottom legend / filter bar (replaces chunky TRAV0I* bitmap buttons)
        Panel modernFilterBar;
        Button modernTownsChip;
        Button modernHomesChip;
        Button modernTemplesChip;
        Button modernDungeonsChip;
        Button modernFindPill;
        Button modernClosePill;
        Panel modernTownsSwatch;
        Panel modernHomesSwatch;
        Panel modernTemplesSwatch;
        Panel modernDungeonsSwatch;
        // Match controller letterbox legend exactly (same opaque shade + thin gold accent).
        static readonly Color FilterBarBg = ControllerLegendBg;
        static readonly Color FilterBarTopGold = ControllerLegendGold;
        Panel modernFilterBarTopAccent;
        static readonly Color SwatchTowns = new Color(227f / 255f, 180f / 255f, 144f / 255f, 1f);
        static readonly Color SwatchHomes = new Color(168f / 255f, 118f / 255f, 148f / 255f, 1f);
        static readonly Color SwatchTemples = new Color(120f / 255f, 168f / 255f, 230f / 255f, 1f);
        static readonly Color SwatchDungeons = new Color(215f / 255f, 119f / 255f, 39f / 255f, 1f);
        static readonly Color ChipLabelOn = new Color(0.96f, 0.94f, 0.88f, 1f);
        static readonly Color ChipLabelOff = new Color(0.55f, 0.52f, 0.45f, 0.85f);
        const float FilterChipTextScale = 0.78f;
        const float FilterActionTextScale = 0.78f;
        // Precision gamepad reticle: compact open-center ticks (ivory idle / gold when snapped).
        Panel gamepadReticle;
        Panel reticleArmN;
        Panel reticleArmS;
        Panel reticleArmW;
        Panel reticleArmE;
        Panel reticleShadowN;
        Panel reticleShadowS;
        Panel reticleShadowW;
        Panel reticleShadowE;
        TextLabel reticleHoverLabel;
        bool gamepadCursorActive;
        bool lastReticleGold;
        static readonly Color ReticleIvory = new Color(0.96f, 0.94f, 0.88f, 0.96f);
        static readonly Color ReticleGold = new Color(0.92f, 0.78f, 0.38f, 0.98f);
        static readonly Color ReticleShadow = new Color(0.05f, 0.04f, 0.03f, 0.75f);
        static readonly Color32 IdentifyReticleIvory = new Color32(245, 240, 224, 235);
        static readonly Color32 IdentifyReticleGold = new Color32(235, 200, 95, 245);
        static readonly Color32 IdentifyReticleOutline = new Color32(12, 10, 8, 200);
        // Region-view identify target — drawn as a fixed screen-space reticle (not zoomed bitmap).
        bool hasRegionIdentifyTarget;
        int identifyTargetRegion = -1;
        int identifyTargetMapPixelX;
        int identifyTargetMapPixelY;
        Texture2D identifyReticlePixel;
        int lastHoveredIdentifyRegion = -1;
        // Local aim offset inside the zoomed viewport (native panel units)
        Vector2 zoomedAimOffset = Vector2.zero;
        // Unconstrained gamepad cursor in map/panel coords (0..width / offset..height).
        // Camera/crop center (zoomPosition) stays clamped; this cursor can reach map edges.
        Vector2 gamepadCursorMapPos = Vector2.zero;
        bool hasGamepadCursorMapPos;

        // Persistent "You" player marker + tracked-contract gold marker (ASCII labels only).
        Panel youMarkerDiamond;
        TextLabel youMarkerLabel;
        Panel contractMarkerDiamond;
        TextLabel contractMarkerLabel;
        Texture2D youMarkerTex;
        Texture2D contractMarkerTex;
        // Session cache for tracked-contract marker — resolve MAPS.BSA once per open/region/pin change.
        string cachedTravelContractId = string.Empty;
        string cachedTravelContractTitle = string.Empty;
        string cachedTravelContractLocation = string.Empty;
        int cachedTravelContractRegionIndex = -1;
        DFPosition cachedTravelContractPixel;
        bool hasCachedTravelContractPixel;
        bool cachedTravelContractObjectiveMet;
        bool cachedTravelContractAtOrigin;
        bool cachedTravelContractIsCamp;
        int cachedTravelMarkerRegion = int.MinValue;
        string lastYouMarkerText = string.Empty;
        string lastContractMarkerText = string.Empty;

        // Wilderness Open Camp destinations are map pixels (not MAPS.BSA locations).
        // When selected, A / fast-travel must target this pixel instead of a nearby dungeon dot.
        protected bool campPixelSelected;
        protected DFPosition selectedCampPixel;
        protected string selectedCampLabel = string.Empty;
        // Durable camp focus from GotoMapPixel — survives UpdateMouseOverLocation clear/reselect.
        protected bool hasFocusCampPixel;
        protected DFPosition focusCampPixel;
        protected string focusCampLabel = string.Empty;

        protected readonly Dictionary<string, Texture2D> regionTextures = new Dictionary<string, Texture2D>();
        protected readonly Dictionary<int, Texture2D> importedOverlays = new Dictionary<int, Texture2D>();

        protected readonly int maxMatchingResults = 1000;
        protected string distanceRegionName = null;
        protected IDistance distance;

        // Populated with localized names whenever player searches or lists inside this region
        // Used to complete search and list on localized names over canonical names
        protected Dictionary<string, int> localizedMapNameLookup = new Dictionary<string, int>();

        #endregion

        #region Properties

        protected string RegionImgName { get; set; }

        protected bool HasMultipleMaps
        {
            get { return (selectedRegionMapNames.Length > 1) ? true : false; }
        }

        protected bool HasVerticalMaps
        {
            get { return (selectedRegionMapNames.Length > 2) ? true : false; }
        }

        protected bool RegionSelected
        {
            get { return selectedRegion != -1; }
        }

        /// <summary>Public region-open check for map helpers (sidebar / gamepad chrome).</summary>
        public bool IsRegionSelected
        {
            get { return RegionSelected; }
        }

        protected bool MouseOverRegion
        {
            get { return mouseOverRegion != -1; }
        }

        protected bool MouseOverOtherRegion
        {
            get { return RegionSelected && (selectedRegion != mouseOverRegion); }
        }

        protected bool FindingLocation
        {
            get { return identifying && findingLocation && RegionSelected; }
        }

        public ContentReader.MapSummary LocationSummary { get => locationSummary; }

        public void ActivateTeleportationTravel()
        {
            teleportationTravel = true;
        }

        public void GotoPlace(Place place)
        {
            gotoPlace = place;
            hasGotoLocation = false;
            gotoLocationBrowseOnly = false;
            gotoLocationName = null;
        }

        /// <summary>
        /// Focus Travel Map on a region + location by name (modern contracts / journal).
        /// Opens the region panel and runs the same Find path as GotoPlace.
        /// </summary>
        /// <param name="browseOnly">
        /// When true (Quick-Travel drawer focus), only pan/highlight — never auto-open
        /// CreateConfirmationPopUp when the identify flash ends. Confirmation requires
        /// an explicit A / click.
        /// </param>
        public void GotoLocation(int regionIndex, string regionName, int mapId, string locationName, bool browseOnly = false)
        {
            gotoPlace = null;
            hasGotoLocation = !string.IsNullOrEmpty(locationName);
            gotoLocationBrowseOnly = browseOnly && hasGotoLocation;
            gotoLocationRegionIndex = regionIndex;
            gotoLocationRegionName = regionName ?? string.Empty;
            gotoLocationMapId = mapId;
            gotoLocationName = locationName ?? string.Empty;
            hasGotoMapPixel = false;
        }

        // Pending focus on a raw map pixel (wilderness contract camps — no named location).
        protected bool hasGotoMapPixel;
        protected DFPosition gotoMapPixel;
        protected int gotoMapPixelRegionIndex = -1;
        protected string gotoMapPixelRegionName = string.Empty;
        protected string gotoMapPixelHoverLabel = string.Empty;

        /// <summary>
        /// Focus Travel Map on a wilderness map pixel (open contract camps).
        /// Opens the region panel and centers/zooms on the pixel so the player can fast-travel.
        /// </summary>
        /// <param name="browseOnly">
        /// When true, only pan/highlight — never auto-open travel confirmation.
        /// Confirmation requires an explicit A / click.
        /// </param>
        public void GotoMapPixel(int regionIndex, string regionName, DFPosition mapPixel, string hoverLabel, bool browseOnly = false)
        {
            gotoPlace = null;
            hasGotoLocation = false;
            gotoLocationBrowseOnly = false;
            gotoLocationName = null;
            hasGotoMapPixel = true;
            gotoMapPixelBrowseOnly = browseOnly;
            gotoMapPixel = mapPixel;
            gotoMapPixelRegionIndex = regionIndex;
            gotoMapPixelRegionName = regionName ?? string.Empty;
            gotoMapPixelHoverLabel = hoverLabel ?? string.Empty;
        }

        /// <summary>
        /// Select a wilderness Open Camp map pixel as the fast-travel destination.
        /// Prefer this over nearby dungeon dots so A travels to the camp itself.
        /// </summary>
        public void SelectCampPixelDestination(DFPosition pixel, string label)
        {
            campPixelSelected = true;
            selectedCampPixel = pixel;
            selectedCampLabel = string.IsNullOrEmpty(label) ? "Open Camp" : label;
            locationSelected = true;
        }

        void ClearCampPixelSelection()
        {
            campPixelSelected = false;
            selectedCampLabel = string.Empty;
        }

        void ClearFocusCampPixel()
        {
            hasFocusCampPixel = false;
            focusCampLabel = string.Empty;
        }

        #endregion

        #region Constructors

        public DaggerfallTravelMapWindow(IUserInterfaceManager uiManager)
            : base(uiManager)
        {
            // Register console commands
            try
            {
                TravelMapConsoleCommands.RegisterCommands();
            }
            catch (Exception ex)
            {
                Debug.LogError(string.Format("Error Registering Travelmap Console commands: {0}", ex.Message));
            }

            // Prevent duplicate close calls with base class's exitKey (Escape)
            AllowCancel = false;
        }

        #endregion

        #region User Interface

        protected override void Setup()
        {
            ParentPanel.BackgroundColor = Color.black;

            // Set location pixel colors and identify flash color from palette file
            DFPalette colors = new DFPalette();
            if (!colors.Load(Path.Combine(DaggerfallUnity.Instance.Arena2Path, colorPaletteColName)))
                throw new Exception("DaggerfallTravelMap: Could not load color palette.");

            locationPixelColors = new Color32[]
            {
                new Color32(colors.GetRed(237), colors.GetGreen(237), colors.GetBlue(237), 255),  //dunglab (R215, G119, B39)
                new Color32(colors.GetRed(240), colors.GetGreen(240), colors.GetBlue(240), 255),  //dungkeep (R191, G87, B27)
                new Color32(colors.GetRed(243), colors.GetGreen(243), colors.GetBlue(243), 255),  //dungruin (R171, G51, B15)
                new Color32(colors.GetRed(246), colors.GetGreen(246), colors.GetBlue(246), 255),  //graveyards (R147, G15, B7)
                new Color32(colors.GetRed(0), colors.GetGreen(0), colors.GetBlue(0), 255),        //coven (R15, G15, B15)
                new Color32(colors.GetRed(53), colors.GetGreen(53), colors.GetBlue(53), 255),     //farms (R155, G105, B106)
                new Color32(colors.GetRed(51), colors.GetGreen(51), colors.GetBlue(51), 255),     //wealthy (R188, G138, B138)
                new Color32(colors.GetRed(55), colors.GetGreen(55), colors.GetBlue(55), 255),     //poor (R126, G81, B89)
                new Color32(colors.GetRed(96), colors.GetGreen(96), colors.GetBlue(96), 255),     //temple (R176, G205, B255)
                new Color32(colors.GetRed(101), colors.GetGreen(101), colors.GetBlue(101), 255),  //cult (R68, G124, B192)
                new Color32(colors.GetRed(39), colors.GetGreen(39), colors.GetBlue(39), 255),     //tavern (R140, G86, B55)
                new Color32(colors.GetRed(33), colors.GetGreen(33), colors.GetBlue(33), 255),     //city (R227, G180, B144)
                new Color32(colors.GetRed(35), colors.GetGreen(35), colors.GetBlue(35), 255),     //hamlet (R193, G133, B100)
                new Color32(colors.GetRed(37), colors.GetGreen(37), colors.GetBlue(37), 255),     //village (R165, G100, B70)
            };

            identifyFlashColor = new Color32(colors.GetRed(244), colors.GetGreen(244), colors.GetBlue(244), 255); // (R163, G39, B15)

            // Populate the offset dict
            PopulateRegionOffsetDict();

            // Load picker colours
            regionPickerBitmap = DaggerfallUI.GetImgBitmap(regionPickerImgName);

            // Add region label
            regionLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(0, 2), string.Empty, NativePanel);
            regionLabel.HorizontalAlignment = HorizontalAlignment.Center;

            // Handle clicks
            NativePanel.OnMouseUp += ClickHandler;

            // Setup buttons for first time
            LoadButtonTextures();
            SetupButtons();
            UpdateSearchButtons();

            // Region overlay panel
            regionTextureOverlayPanel = DaggerfallUI.AddPanel(regionTextureOverlayPanelRect, NativePanel);
            regionTextureOverlayPanel.Enabled = false;

            // Location dots overlay panel
            if (DaggerfallUnity.Settings.TravelMapLocationsOutline)
            {
                regionLocationDotsOutlinesOverlayPanel = new Panel[outlineDisplacements.Length];
                for (int i = 0; i < outlineDisplacements.Length; i++)
                {
                    Rect modifedPanelRect = regionTextureOverlayPanelRect;
                    modifedPanelRect.x += outlineDisplacements[i].x * dotsOutlineThickness / NativePanel.LocalScale.x;
                    modifedPanelRect.y += outlineDisplacements[i].y * dotsOutlineThickness / NativePanel.LocalScale.y;
                    regionLocationDotsOutlinesOverlayPanel[i] = DaggerfallUI.AddPanel(modifedPanelRect, NativePanel);
                    regionLocationDotsOutlinesOverlayPanel[i].Enabled = false;
                }
            }
            regionLocationDotsOverlayPanel = DaggerfallUI.AddPanel(regionTextureOverlayPanelRect, NativePanel);
            regionLocationDotsOverlayPanel.Enabled = false;

            // Current region overlay panel
            playerRegionOverlayPanel = DaggerfallUI.AddPanel(playerRegionOverlayPanelRect, NativePanel);
            playerRegionOverlayPanel.Enabled = false;

            // Overlay for the region panel
            identifyOverlayPanel = DaggerfallUI.AddPanel(regionTextureOverlayPanelRect, NativePanel);
            identifyOverlayPanel.Enabled = false;

            // Borders around the region maps
            borderTexture = DaggerfallUI.GetTextureFromImg(regionBorderImgName);
            borderPanel = DaggerfallUI.AddPanel(new Rect(new Vector2(0, regionTextureOverlayPanelRect.position.y), regionTextureOverlayPanelRect.size), NativePanel);
            borderPanel.BackgroundTexture = borderTexture;
            borderPanel.Enabled = false;

            // Load native overworld texture
            overworldTexture = ImageReader.GetTexture(overworldImgName);
            NativePanel.BackgroundTexture = overworldTexture;

            // Setup pixel buffer and texture for region/location identify
            identifyPixelBuffer = new Color32[(int)regionTextureOverlayPanelRect.width * (int)regionTextureOverlayPanelRect.height];
            identifyTexture = new Texture2D((int)regionTextureOverlayPanelRect.width, (int)regionTextureOverlayPanelRect.height, TextureFormat.ARGB32, false);
            identifyTexture.filterMode = FilterMode.Point;

            // Setup pixel buffer and texture for location dots overlay
            locationDotsOutlinePixelBuffer = new Color32[(int)regionTextureOverlayPanelRect.width * (int)regionTextureOverlayPanelRect.height];
            locationDotsPixelBuffer = new Color32[(int)regionTextureOverlayPanelRect.width * (int)regionTextureOverlayPanelRect.height];
            locationDotsOutlineTexture = new Texture2D((int)regionTextureOverlayPanelRect.width, (int)regionTextureOverlayPanelRect.height, TextureFormat.ARGB32, false);
            locationDotsOutlineTexture.filterMode = FilterMode.Point;
            locationDotsTexture = new Texture2D((int)regionTextureOverlayPanelRect.width, (int)regionTextureOverlayPanelRect.height, TextureFormat.ARGB32, false);
            locationDotsTexture.filterMode = FilterMode.Point;

            // Focus on Me — touch chrome (hidden in controller mode; R3 stays on bottom bar)
            focusOnMeButton = DaggerfallUI.AddButton(new Rect(3, 3, 72, 14), NativePanel);
            focusOnMeButton.BackgroundColor = new Color(0.08f, 0.07f, 0.05f, 0.78f);
            focusOnMeButton.Outline.Enabled = true;
            focusOnMeButton.Outline.Color = new Color(0.85f, 0.72f, 0.35f, 0.85f);
            focusOnMeButton.Label.Text = "Focus on Me";
            focusOnMeButton.Label.TextColor = new Color(0.95f, 0.88f, 0.55f, 0.98f);
            focusOnMeButton.Label.TextScale = 0.72f;
            focusOnMeButton.Label.HorizontalAlignment = HorizontalAlignment.Center;
            focusOnMeButton.OnMouseClick += (s, p) => FocusOnPlayer();

            focusHint = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(78, 5), "R3 Focus", NativePanel);
            focusHint.TextColor = new Color(0.85f, 0.78f, 0.55f, 0.7f);
            focusHint.TextScale = 0.65f;
            focusHint.ShadowColor = Color.clear;

            // Crisp precision reticle: 1–2px arms with a small open center sized for one location dot.
            BuildPrecisionReticle();
            reticleHoverLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(0, 2), string.Empty, NativePanel);
            reticleHoverLabel.HorizontalAlignment = HorizontalAlignment.Center;
            reticleHoverLabel.TextColor = new Color(1f, 0.92f, 0.55f, 0.98f);
            reticleHoverLabel.ShadowColor = Color.clear;
            reticleHoverLabel.TextScale = 0.78f;
            reticleHoverLabel.Enabled = false;

            BuildYouAndContractMarkers();

            // Load map names for player region
            selectedRegionMapNames = GetRegionMapNames(GetPlayerRegion());

            // Identify current region
            StartIdentify();
            UpdateIdentifyTextureForPlayerRegion();
        }

        public override void OnPush()
        {
            base.OnPush();

            toggleClosedBinding = InputManager.Instance.GetBinding(InputManager.Actions.TravelMap);
            InvalidateTravelContractMarkerCache();

            if (IsSetup)
            {
                // Default straight into the player's local region map (not zoomed-out Iliac Bay).
                // Player can still B-back / zoom out to the continent overworld.
                int playerRegion = GetPlayerRegion();
                if (playerRegion >= 0)
                {
                    OpenRegionPanel(playerRegion);
                    FocusOnPlayer();
                }
                else
                {
                    StartIdentify();
                    UpdateIdentifyTextureForPlayerRegion();
                    CloseRegionPanel();
                }
            }
        }

        public override void OnPop()
        {
            base.OnPop();
            teleportationTravel = false;
            findingLocation = false;
            gotoPlace = null;
            hasGotoLocation = false;
            gotoLocationBrowseOnly = false;
            gotoLocationName = null;
            gotoLocationRegionName = null;
            gotoLocationRegionIndex = -1;
            gotoLocationMapId = 0;
            hasGotoMapPixel = false;
            gotoMapPixelBrowseOnly = false;
            gotoMapPixelHoverLabel = string.Empty;
            ClearCampPixelSelection();
            ClearFocusCampPixel();
            ClearRegionIdentifyTarget();
            distanceRegionName = null;
            distance = null;
            InvalidateTravelContractMarkerCache();
        }

        void InvalidateTravelContractMarkerCache()
        {
            cachedTravelContractId = string.Empty;
            cachedTravelContractTitle = string.Empty;
            cachedTravelContractLocation = string.Empty;
            cachedTravelContractRegionIndex = -1;
            cachedTravelContractPixel = new DFPosition(0, 0);
            hasCachedTravelContractPixel = false;
            cachedTravelContractObjectiveMet = false;
            cachedTravelContractAtOrigin = false;
            cachedTravelContractIsCamp = false;
            cachedTravelMarkerRegion = int.MinValue;
        }

        // Smooth gamepad zoom level (1 = fully zoomed out crop factor; higher = closer).
        // Must start at 1 so the first zoom-in scales from 1.0x with no snap to ~2x.
        protected float smoothZoomFactor = 1f;

        public override void Update()
        {
            base.Update();

            EnsureControllerLegend();
            ApplyControllerLegendLayout();
            ApplyFocusOnMeChromeVisibility();
            RefreshModernFilterBarAccentThickness();

            // Picker / confirmation / travel popup owns input — never leak Select into a second popup.
            if (uiManager != null && uiManager.TopWindow != this)
                return;

            // Clean B back-stack (no bleed-through):
            // 1) TravelPopUp owns B while open (handled by that window)
            // 2) Expanded drawer consumes B → collapse only
            // 3) Region view → Continent
            // 4) Continent → close map (+ ConsumeBackButton so Crouch does not fire)
            bool drawerAteBack = ModernWorldMapSidebar.IsExpanded
                || ModernWorldMapSidebar.ConsumedBackThisFrame;
            if (GamepadMapInput.IsActive && GamepadMapInput.BackPressed && !drawerAteBack)
            {
                if (RegionSelected)
                {
                    CloseRegionPanel();
                    InputManager.Instance.ConsumeBackButton();
                    AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxB);
                }
                else
                {
                    CloseWindow();
                    InputManager.Instance.ConsumeBackButton();
                    AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxB);
                }
            }
            else if (!drawerAteBack
                     && (InputManager.Instance.GetKeyUp(toggleClosedBinding) || InputManager.Instance.GetBackButtonUp()))
            {
                if (RegionSelected)
                    CloseRegionPanel();
                else
                    CloseWindow();
            }

            // Cursor-free gamepad navigation (regions, locations, zoom, filters)
            if (GamepadMapInput.IsActive)
            {
                GamepadMapInput.SuppressVirtualCursor();

                // R3 — always Focus on Me (open player region, center on player pixel, close-up zoom).
                // Expanded drawer also routes R3 to Focus (handled in ModernWorldMapSidebar).
                if (GamepadMapInput.RecenterPressed && !ModernWorldMapSidebar.IsExpanded)
                {
                    FocusOnPlayer();
                    AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxR3);
                }

                // Y opens Quick-Travel drawer when map view owns focus
                if (!ModernWorldMapSidebar.IsExpanded && GamepadMapInput.OpenListPressed)
                {
                    ModernWorldMapSidebar.RequestExpand();
                    AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxY);
                    GamepadMapInput.ResetCycleRepeat();
                }

                // Expanded drawer hard-owns stick/D-Pad — never cycle continent regions underneath.
                if (ModernWorldMapSidebar.IsExpanded || ModernWorldMapSidebar.SidebarOwnsInput)
                {
                    // Keep zoom available on triggers even while sidebar has focus
                    float zoomWhileSidebar = GamepadMapInput.GetZoomDelta();
                    if (RegionSelected && Mathf.Abs(zoomWhileSidebar) > 0.0001f)
                    {
                        if (zoom && zoomWhileSidebar < 0f && smoothZoomFactor <= 1.01f)
                        {
                            zoom = false;
                            zoomedAimOffset = Vector2.zero;
                            ZoomMapTextures();
                        }
                        else
                        {
                            if (!zoom)
                            {
                                zoom = true;
                                // Entering zoom from the unzoomed view — start at 1.0x, not a stale 2x.
                                smoothZoomFactor = 1f;
                            }
                            smoothZoomFactor = Mathf.Clamp(smoothZoomFactor + zoomWhileSidebar * 2.4f, 1.0f, 6f);
                            zoomfactor = Mathf.Max(1, Mathf.RoundToInt(smoothZoomFactor));
                            SyncZoomCameraToCursorMapPos();
                            ZoomMapTextures();
                            ApplyGamepadCursorPanelFromMapPos();
                        }
                    }
                    if (gamepadReticle != null)
                        gamepadReticle.Enabled = false;
                    if (reticleHoverLabel != null)
                        reticleHoverLabel.Enabled = false;
                    gamepadCursorActive = false;
                }
                else if (HandleGamepadMapNavigation())
                {
                    return;
                }
            }
            else
            {
                gamepadCursorActive = false;
                if (gamepadReticle != null)
                    gamepadReticle.Enabled = false;
                if (reticleHoverLabel != null)
                    reticleHoverLabel.Enabled = false;
            }

            // Input handling
            HotkeySequence.KeyModifiers keyModifiers = HotkeySequence.GetKeyboardKeyModifiers();
            Vector2 currentMousePos = new Vector2((NativePanel.ScaledMousePosition.x), (NativePanel.ScaledMousePosition.y));
            // Gamepad owns lastMousePos while the stick drives the reticle. Never overwrite it
            // with a stationary ScaledMousePosition / frozen virtual cursor — that rubberbands
            // the reticle toward center and invents invisible edge clamps.
            bool gamepadOwnsCursor = GamepadMapInput.IsActive
                && gamepadCursorActive
                && !AndroidXboxGamepadAdapter.HasRecentTouchActivity
                && !ModernWorldMapSidebar.IsExpanded;
            if (!gamepadOwnsCursor)
            {
                if (currentMousePos != lastMousePos)
                {
                    lastMousePos = currentMousePos;
                    if (RegionSelected == true)
                        UpdateMouseOverLocation();
                    else
                        UpdateMouseOverRegion();
                }
            }

            UpdateRegionLabel();

                if (RegionSelected)
                {
                if (!gamepadOwnsCursor && InputManager.Instance.GetMouseButtonUp(1))
                {
                    // Zoom to mouse position
                    zoomPosition = currentMousePos;
                    zoom = !zoom;
                    ZoomMapTextures();
                }
                else if (!gamepadOwnsCursor
                         && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
                         && zoom && NativePanel.MouseOverComponent)
                {
                    // Scrolling while zoomed in
                    zoomPosition = currentMousePos;
                    ZoomMapTextures();
                }
                // Quick-Travel drawer owns D-Up / D-Down for list navigation — never open the
                // classic regional TravelMapList picker (or Find) while the drawer is focused.
                bool drawerOwnsListKeys = ModernWorldMapSidebar.IsExpanded
                    || ModernWorldMapSidebar.SidebarOwnsInput;
                if (!drawerOwnsListKeys
                    && DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.TravelMapList).IsUpWith(keyModifiers))
                {
                    if (!RegionSelected || currentDFRegion.LocationCount < 1)
                        return;

                    string[] locations = GetCurrentRegionLocalizedMapNames().OrderBy(p => p).ToArray();
                    ShowLocationPicker(locations, true);
                }
                else if (!drawerOwnsListKeys
                         && DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.TravelMapFind).IsUpWith(keyModifiers))
                    FindlocationButtonClickHandler(null, Vector2.zero);
            }
            else
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || TouchscreenKeyboardManager.SubmittedInput)
                {
                    if (identifying)
                        OpenRegionPanel(GetPlayerRegion());
                }
            }

            // Overworld region-highlight flash / soft continent hover only.
            // Region-view identify uses a fixed screen-space reticle in Draw() — never the zoomed bitmap overlay.
            bool softContinentHover = gamepadCursorActive && !RegionSelected && lastHoveredIdentifyRegion >= 0;
            identifyOverlayPanel.Enabled = (!RegionSelected && identifying && identifyState) || softContinentHover;
            AnimateIdentify();
            UpdateYouAndContractMarkers();

            // If a goto location specified, find it and ask if player wants to travel.
            if (gotoPlace != null || hasGotoLocation)
            {
                string localizedGotoPlaceName;
                int regionIndex;
                string regionName;

                if (gotoPlace != null)
                {
                    // Get localized name for search with fallback to canonical name
                    localizedGotoPlaceName = TextManager.Instance.GetLocalizedLocationName(
                        gotoPlace.SiteDetails.mapId, gotoPlace.SiteDetails.locationName);
                    regionIndex = gotoPlace.SiteDetails.regionIndex;
                    regionName = gotoPlace.SiteDetails.regionName;
                }
                else
                {
                    localizedGotoPlaceName = TextManager.Instance.GetLocalizedLocationName(
                        gotoLocationMapId, gotoLocationName);
                    if (string.IsNullOrEmpty(localizedGotoPlaceName))
                        localizedGotoPlaceName = gotoLocationName;
                    regionIndex = gotoLocationRegionIndex;
                    regionName = gotoLocationRegionName;
                }

                // Open region and search for localizedGotoPlaceName
                bool browseOnly = gotoLocationBrowseOnly && gotoPlace == null;
                mouseOverRegion = MapsFile.PatchRegionIndex(regionIndex, regionName);
                OpenRegionPanel(mouseOverRegion);
                UpdateRegionLabel();
                if (browseOnly)
                {
                    // Quick-Travel / Contract Travel Map browse: resolve exact pixel — NEVER fuzzy
                    // FindLocation (which can open DaggerfallListPickerWindow before browseOnly is applied).
                    FocusLocationBrowse(
                        gotoLocationMapId, localizedGotoPlaceName, mouseOverRegion);
                }
                else
                {
                    HandleLocationFindEvent(null, localizedGotoPlaceName);
                }
                gotoPlace = null;
                hasGotoLocation = false;
                gotoLocationBrowseOnly = false;
                gotoLocationName = null;
            }
            else if (hasGotoMapPixel)
            {
                bool browseOnly = gotoMapPixelBrowseOnly;
                int regionIndex = gotoMapPixelRegionIndex;
                string regionName = gotoMapPixelRegionName;
                if (regionIndex < 0)
                {
                    try
                    {
                        int politic = DaggerfallUnity.Instance.ContentReader.MapFileReader.GetPoliticIndex(
                            gotoMapPixel.X, gotoMapPixel.Y);
                        regionIndex = politic - 128;
                    }
                    catch { regionIndex = GetPlayerRegion(); }
                }
                mouseOverRegion = MapsFile.PatchRegionIndex(regionIndex, regionName);
                OpenRegionPanel(mouseOverRegion);
                CenterZoomOnWorldPixel(gotoMapPixel, mouseOverRegion);
                // Browse never sets findingLocation — StopIdentify must not CreateConfirmationPopUp.
                findingLocation = false;
                StartIdentify();
                UpdateIdentifyTextureForPosition(gotoMapPixel, mouseOverRegion);
                // Durable focus + immediate selection so A fast-travels here — not a nearby dungeon.
                string campLabel = !string.IsNullOrEmpty(gotoMapPixelHoverLabel)
                    ? gotoMapPixelHoverLabel
                    : "Open Camp";
                hasFocusCampPixel = true;
                focusCampPixel = gotoMapPixel;
                focusCampLabel = campLabel;
                SelectCampPixelDestination(gotoMapPixel, campLabel);
                if (!string.IsNullOrEmpty(gotoMapPixelHoverLabel))
                    regionLabel.Text = gotoMapPixelHoverLabel;
                else
                    UpdateRegionLabel();
                hasGotoMapPixel = false;
                gotoMapPixelBrowseOnly = false;
                // Explicit: browse-only camp focus never auto-opens travel popups.
                if (browseOnly)
                    findingLocation = false;
            }
        }

        #endregion

        #region Setup

        // Initial button setup
        void SetupButtons()
        {
            // Keep vanilla button instances for gamepad filter cycling / save restore, but hide
            // the chunky TRAV0I* bitmap chrome — replaced by SetupModernFilterBar().
            exitButton = DaggerfallUI.AddButton(new Rect(278, 175, 39, 22), NativePanel);
            exitButton.OnMouseClick += ExitButtonClickHandler;
            exitButton.Enabled = false;

            findButton = DaggerfallUI.AddButton(new Rect(3, 175, findButtonRect.width, findButtonRect.height), NativePanel);
            findButton.BackgroundTexture = findButtonTexture;
            findButton.OnMouseClick += FindlocationButtonClickHandler;
            findButton.Enabled = false;

            atButton = DaggerfallUI.AddButton(new Rect(3, 186, atButtonRect.width, atButtonRect.height), NativePanel);
            atButton.BackgroundTexture = atButtonTexture;
            atButton.OnMouseClick += AtButtonClickHandler;
            atButton.Enabled = false;

            dungeonsFilterButton.Position = new Vector2(50, 175);
            dungeonsFilterButton.Size = new Vector2(dungeonsFilterButtonSrcRect.width, dungeonsFilterButtonSrcRect.height);
            dungeonsFilterButton.Name = "dungeonsFilterButton";
            dungeonsFilterButton.OnMouseClick += FilterButtonClickHandler;
            dungeonsFilterButton.Enabled = false;
            NativePanel.Components.Add(dungeonsFilterButton);

            templesFilterButton.Position = new Vector2(50, 186);
            templesFilterButton.Size = new Vector2(templesFilterButtonSrcRect.width, templesFilterButtonSrcRect.height);
            templesFilterButton.Name = "templesFilterButton";
            templesFilterButton.OnMouseClick += FilterButtonClickHandler;
            templesFilterButton.Enabled = false;
            NativePanel.Components.Add(templesFilterButton);

            homesFilterButton.Position = new Vector2(149, 175);
            homesFilterButton.Size = new Vector2(homesFilterButtonSrcRect.width, homesFilterButtonSrcRect.height);
            homesFilterButton.Name = "homesFilterButton";
            homesFilterButton.OnMouseClick += FilterButtonClickHandler;
            homesFilterButton.Enabled = false;
            NativePanel.Components.Add(homesFilterButton);

            townsFilterButton.Position = new Vector2(149, 186);
            townsFilterButton.Size = new Vector2(townsFilterButtonSrcRect.width, townsFilterButtonSrcRect.height);
            townsFilterButton.Name = "townsFilterButton";
            townsFilterButton.OnMouseClick += FilterButtonClickHandler;
            townsFilterButton.Enabled = false;
            NativePanel.Components.Add(townsFilterButton);

            // Region multi-map arrows — compact, sit above the modern bar's right pills.
            horizontalArrowButton.Position = new Vector2(220, 176);
            horizontalArrowButton.Size = new Vector2(18, 18);
            horizontalArrowButton.Enabled = false;
            NativePanel.Components.Add(horizontalArrowButton);
            horizontalArrowButton.Name = "horizontalArrowButton";
            horizontalArrowButton.OnMouseClick += ArrowButtonClickHandler;

            verticalArrowButton.Position = new Vector2(240, 176);
            verticalArrowButton.Size = new Vector2(18, 18);
            verticalArrowButton.Enabled = false;
            NativePanel.Components.Add(verticalArrowButton);
            verticalArrowButton.Name = "verticalArrowButton";
            verticalArrowButton.OnMouseClick += ArrowButtonClickHandler;

            SetupModernFilterBar();

            // Store toggle closed binding for this window
            toggleClosedBinding = InputManager.Instance.GetBinding(InputManager.Actions.TravelMap);
        }

        void SetupModernFilterBar()
        {
            // Full-width opaque slate bar; gold divider on the TOP edge (separates map from legend).
            modernFilterBar = DaggerfallUI.AddPanel(new Rect(0, 174, 320, 26), NativePanel);
            modernFilterBar.BackgroundColor = FilterBarBg;
            modernFilterBar.Outline.Enabled = false;

            // Thin gold line: 2 screen pixels (same as controller legend accentH), not 2 native units.
            modernFilterBarTopAccent = DaggerfallUI.AddPanel(new Rect(0, 0, 320, FilterBarAccentNativeHeight()), modernFilterBar);
            modernFilterBarTopAccent.BackgroundColor = FilterBarTopGold;

            // Balanced chips across the bar with readable TextScale and swatch-left / label-right layout.
            const float chipY = 5f;
            const float chipH = 18f;
            const float gap = 2f;
            const float leftPad = 3f;
            const float findW = 34f;
            const float closeW = 34f;
            float closeX = 320f - 3f - closeW;
            float findX = closeX - gap - findW;
            float chipsRight = findX - gap;
            float chipsWidth = chipsRight - leftPad;
            float chipW = (chipsWidth - gap * 3f) / 4f;

            modernTownsChip = MakeFilterChip(modernFilterBar, leftPad, chipY, chipW, chipH, "Towns", SwatchTowns, out modernTownsSwatch);
            modernTownsChip.OnMouseClick += (s, p) => ToggleModernFilter("townsFilterButton");
            modernHomesChip = MakeFilterChip(modernFilterBar, leftPad + (chipW + gap), chipY, chipW, chipH, "Homes", SwatchHomes, out modernHomesSwatch);
            modernHomesChip.OnMouseClick += (s, p) => ToggleModernFilter("homesFilterButton");
            modernTemplesChip = MakeFilterChip(modernFilterBar, leftPad + 2f * (chipW + gap), chipY, chipW, chipH, "Temples", SwatchTemples, out modernTemplesSwatch);
            modernTemplesChip.OnMouseClick += (s, p) => ToggleModernFilter("templesFilterButton");
            modernDungeonsChip = MakeFilterChip(modernFilterBar, leftPad + 3f * (chipW + gap), chipY, chipW, chipH, "Dungeons", SwatchDungeons, out modernDungeonsSwatch);
            modernDungeonsChip.OnMouseClick += (s, p) => ToggleModernFilter("dungeonsFilterButton");

            // Right: Find / Close — touch only (controller uses Y Find / B in letterbox bar).
            modernFindPill = ModernMenuStyle.MakeCompactButton(modernFilterBar, new Rect(findX, chipY, findW, chipH), "Find", FilterActionTextScale);
            modernFindPill.Label.HorizontalAlignment = HorizontalAlignment.Center;
            modernFindPill.Label.VerticalAlignment = VerticalAlignment.Middle;
            modernFindPill.OnMouseClick += FindlocationButtonClickHandler;
            modernClosePill = ModernMenuStyle.MakeCompactButton(modernFilterBar, new Rect(closeX, chipY, closeW, chipH), "Close", FilterActionTextScale);
            modernClosePill.BackgroundColor = new Color(0.22f, 0.1f, 0.1f, 1f);
            modernClosePill.Label.HorizontalAlignment = HorizontalAlignment.Center;
            modernClosePill.Label.VerticalAlignment = VerticalAlignment.Middle;
            modernClosePill.OnMouseClick += ExitButtonClickHandler;

            RefreshModernFilterBar();
        }

        static Button MakeFilterChip(Panel parent, float x, float y, float width, float height, string label, Color swatchColor, out Panel swatch)
        {
            Button chip = DaggerfallUI.AddButton(new Rect(x, y, width, height), parent);
            chip.BackgroundColor = new Color(0.12f, 0.13f, 0.17f, 1f);
            chip.Outline.Enabled = true;
            chip.Outline.Color = new Color(180f / 255f, 170f / 255f, 145f / 255f, 0.35f);

            const float swatchSize = 8f;
            const float swatchLeft = 4f;
            const float gapAfterSwatch = 3f;
            float swatchY = (height - swatchSize) * 0.5f;
            swatch = DaggerfallUI.AddPanel(new Rect(swatchLeft, swatchY, swatchSize, swatchSize), chip);
            swatch.BackgroundColor = swatchColor;
            swatch.Outline.Enabled = true;
            swatch.Outline.Color = new Color(0f, 0f, 0f, 0.45f);

            // Explicit label to the RIGHT of the swatch — vertically centered via glyph height / Middle.
            float labelX = swatchLeft + swatchSize + gapAfterSwatch;
            chip.Label.Text = label;
            chip.Label.TextColor = ChipLabelOn;
            chip.Label.ShadowColor = Color.clear;
            chip.Label.ShadowPosition = Vector2.zero;
            chip.Label.TextScale = FilterChipTextScale;
            chip.Label.HorizontalAlignment = HorizontalAlignment.None;
            chip.Label.VerticalAlignment = VerticalAlignment.Middle;
            chip.Label.Position = new Vector2(labelX, 0f);
            return chip;
        }

        float FilterBarAccentNativeHeight()
        {
            // Match controller legend's 2 screen-pixel gold divider, converted to native units.
            float sy = 1f;
            if (NativePanel != null && NativePanel.LocalScale.y > 0.01f)
                sy = NativePanel.LocalScale.y;
            return Mathf.Max(0.5f, 2f / sy);
        }

        void RefreshModernFilterBarAccentThickness()
        {
            if (modernFilterBarTopAccent == null)
                return;
            float h = FilterBarAccentNativeHeight();
            if (Mathf.Abs(modernFilterBarTopAccent.Size.y - h) > 0.01f)
                modernFilterBarTopAccent.Size = new Vector2(modernFilterBarTopAccent.Size.x, h);
            modernFilterBarTopAccent.BackgroundColor = FilterBarTopGold;
            if (modernFilterBar != null)
                modernFilterBar.BackgroundColor = FilterBarBg;
        }

        void ToggleModernFilter(string buttonName)
        {
            BaseScreenComponent sender = townsFilterButton;
            if (buttonName == "dungeonsFilterButton") sender = dungeonsFilterButton;
            else if (buttonName == "templesFilterButton") sender = templesFilterButton;
            else if (buttonName == "homesFilterButton") sender = homesFilterButton;
            else if (buttonName == "townsFilterButton") sender = townsFilterButton;
            FilterButtonClickHandler(sender, Vector2.zero);
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        void RefreshModernFilterBar()
        {
            if (modernFilterBar == null)
                return;

            ApplyFilterChipVisual(modernTownsChip, modernTownsSwatch, SwatchTowns, !filterTowns);
            ApplyFilterChipVisual(modernHomesChip, modernHomesSwatch, SwatchHomes, !filterHomes);
            ApplyFilterChipVisual(modernTemplesChip, modernTemplesSwatch, SwatchTemples, !filterTemples);
            ApplyFilterChipVisual(modernDungeonsChip, modernDungeonsSwatch, SwatchDungeons, !filterDungeons);

            bool controller = GamepadMapInput.IsActive
                && !AndroidXboxGamepadAdapter.HasRecentTouchActivity
                && !AndroidXboxGamepadAdapter.IsTouchMode;
            // Find only useful inside a region; Close always available on touch.
            if (modernFindPill != null)
                modernFindPill.Enabled = !controller && RegionSelected;
            if (modernClosePill != null)
                modernClosePill.Enabled = !controller;
        }

        static void ApplyFilterChipVisual(Button chip, Panel swatch, Color onColor, bool active)
        {
            if (chip == null)
                return;
            chip.Label.TextColor = active ? ChipLabelOn : ChipLabelOff;
            chip.Label.TextScale = FilterChipTextScale;
            chip.Label.HorizontalAlignment = HorizontalAlignment.None;
            chip.Label.VerticalAlignment = VerticalAlignment.Middle;
            const float swatchSize = 8f;
            const float swatchLeft = 4f;
            const float gapAfterSwatch = 3f;
            float labelX = swatchLeft + swatchSize + gapAfterSwatch;
            chip.Label.Position = new Vector2(labelX, 0f);
            chip.BackgroundColor = active
                ? new Color(0.12f, 0.13f, 0.17f, 1f)
                : new Color(0.08f, 0.08f, 0.1f, 1f);
            if (swatch != null)
            {
                Color c = onColor;
                if (!active)
                    c = new Color(onColor.r * 0.45f, onColor.g * 0.45f, onColor.b * 0.45f, 0.55f);
                swatch.BackgroundColor = c;
            }
        }

        protected virtual void SetupArrowButtons()
        {
            // Vertical arrow
            if (selectedRegionMapNames.Length > 2)
            {
                verticalArrowButton.Enabled = true;
                verticalArrowButton.BackgroundTexture = (mapIndex > 1) ? upArrowTexture : downArrowTexture;
            }
            else
                verticalArrowButton.Enabled = false;

            // Horizontal arrow
            if (selectedRegionMapNames.Length > 1)
            {
                horizontalArrowButton.Enabled = true;
                horizontalArrowButton.BackgroundTexture = (mapIndex % 2 == 0) ? rightArrowTexture : leftArrowTexture;
            }
            else
                horizontalArrowButton.Enabled = false;
        }

        // Loads textures for buttons
        void LoadButtonTextures()
        {
            Texture2D baselocationFilterButtonEnabledText = ImageReader.GetTexture(locationFilterButtonEnabledImgName);
            Texture2D baselocationFilterButtonDisabledText = ImageReader.GetTexture(locationFilterButtonDisabledImgName);
            DFSize baseSize = new DFSize(179, 22);

            // Dungeons toggle button
            dungeonFilterButtonEnabled = ImageReader.GetSubTexture(baselocationFilterButtonEnabledText, dungeonsFilterButtonSrcRect, baseSize);
            dungeonFilterButtonDisabled = ImageReader.GetSubTexture(baselocationFilterButtonDisabledText, dungeonsFilterButtonSrcRect, baseSize);

            // Dungeons toggle button
            templesFilterButtonEnabled = ImageReader.GetSubTexture(baselocationFilterButtonEnabledText, templesFilterButtonSrcRect, baseSize);
            templesFilterButtonDisabled = ImageReader.GetSubTexture(baselocationFilterButtonDisabledText, templesFilterButtonSrcRect, baseSize);

            // Homes toggle button
            homesFilterButtonEnabled = ImageReader.GetSubTexture(baselocationFilterButtonEnabledText, homesFilterButtonSrcRect, baseSize);
            homesFilterButtonDisabled = ImageReader.GetSubTexture(baselocationFilterButtonDisabledText, homesFilterButtonSrcRect, baseSize);

            // Towns toggle button
            townsFilterButtonEnabled = ImageReader.GetSubTexture(baselocationFilterButtonEnabledText, townsFilterButtonSrcRect, baseSize);
            townsFilterButtonDisabled = ImageReader.GetSubTexture(baselocationFilterButtonDisabledText, townsFilterButtonSrcRect, baseSize);

            DFSize buttonsFullSize = new DFSize(45, 22);

            findButtonTexture = ImageReader.GetTexture(findAtButtonImgName);
            findButtonTexture = ImageReader.GetSubTexture(findButtonTexture, findButtonRect, buttonsFullSize);

            atButtonTexture = ImageReader.GetTexture(findAtButtonImgName);
            atButtonTexture = ImageReader.GetSubTexture(atButtonTexture, atButtonRect, buttonsFullSize);

            // Arrows
            upArrowTexture = ImageReader.GetTexture(upArrowImgName);
            downArrowTexture = ImageReader.GetTexture(downArrowImgName);
            leftArrowTexture = ImageReader.GetTexture(leftArrowImgName);
            rightArrowTexture = ImageReader.GetTexture(rightArrowImgName);
        }

        // Populates offset dictionary for aligning top-left of map to map pixel coordinates.
        // Most maps have a 1:1 pixel ratio with map cells. A couple of maps have a larger scale.
        void PopulateRegionOffsetDict()
        {
            offsetLookup = new Dictionary<string, Vector2>();
            offsetLookup.Add("FMAPAI00.IMG", new Vector2(212, 340));
            offsetLookup.Add("FMAPBI00.IMG", new Vector2(322, 340));
            offsetLookup.Add("FMAPAI01.IMG", new Vector2(583, 279));
            offsetLookup.Add("FMAPBI01.IMG", new Vector2(680, 279));
            offsetLookup.Add("FMAPCI01.IMG", new Vector2(583, 340));
            offsetLookup.Add("FMAPDI01.IMG", new Vector2(680, 340));
            offsetLookup.Add("FMAP0I05.IMG", new Vector2(381, 4));
            offsetLookup.Add("FMAP0I09.IMG", new Vector2(525, 114));
            offsetLookup.Add("FMAP0I11.IMG", new Vector2(437, 340));
            offsetLookup.Add("FMAPAI16.IMG", new Vector2(578, 0));
            offsetLookup.Add("FMAPBI16.IMG", new Vector2(680, 0));
            offsetLookup.Add("FMAPCI16.IMG", new Vector2(578, 52));
            offsetLookup.Add("FMAPDI16.IMG", new Vector2(680, 52));
            offsetLookup.Add("FMAP0I17.IMG", new Vector2(39, 106));
            offsetLookup.Add("FMAP0I18.IMG", new Vector2(20, 29));
            offsetLookup.Add("FMAP0I19.IMG", new Vector2(80, 123));     // Betony scale different
            offsetLookup.Add("FMAP0I20.IMG", new Vector2(217, 293));
            offsetLookup.Add("FMAP0I21.IMG", new Vector2(263, 79));
            offsetLookup.Add("FMAP0I22.IMG", new Vector2(548, 219));
            offsetLookup.Add("FMAP0I23.IMG", new Vector2(680, 146));
            offsetLookup.Add("FMAP0I26.IMG", new Vector2(680, 80));
            offsetLookup.Add("FMAP0I32.IMG", new Vector2(41, 0));
            offsetLookup.Add("FMAP0I33.IMG", new Vector2(660, 101));
            offsetLookup.Add("FMAP0I34.IMG", new Vector2(578, 40));
            offsetLookup.Add("FMAP0I35.IMG", new Vector2(525, 3));
            offsetLookup.Add("FMAP0I36.IMG", new Vector2(440, 40));
            offsetLookup.Add("FMAP0I37.IMG", new Vector2(448, 0));
            offsetLookup.Add("FMAP0I38.IMG", new Vector2(366, 0));
            offsetLookup.Add("FMAP0I39.IMG", new Vector2(300, 8));
            offsetLookup.Add("FMAP0I40.IMG", new Vector2(202, 0));
            offsetLookup.Add("FMAP0I41.IMG", new Vector2(223, 6));
            offsetLookup.Add("FMAP0I42.IMG", new Vector2(148, 76));
            offsetLookup.Add("FMAP0I43.IMG", new Vector2(15, 340));
            offsetLookup.Add("FMAP0I44.IMG", new Vector2(61, 340));
            offsetLookup.Add("FMAP0I45.IMG", new Vector2(86, 338));
            offsetLookup.Add("FMAP0I46.IMG", new Vector2(132, 340));
            offsetLookup.Add("FMAP0I47.IMG", new Vector2(344, 309));
            offsetLookup.Add("FMAP0I48.IMG", new Vector2(381, 251));
            offsetLookup.Add("FMAP0I49.IMG", new Vector2(553, 255));
            offsetLookup.Add("FMAP0I50.IMG", new Vector2(661, 217));
            offsetLookup.Add("FMAP0I51.IMG", new Vector2(672, 275));
            offsetLookup.Add("FMAP0I52.IMG", new Vector2(680, 256));
            offsetLookup.Add("FMAP0I53.IMG", new Vector2(680, 340));
            offsetLookup.Add("FMAP0I54.IMG", new Vector2(491, 340));
            offsetLookup.Add("FMAP0I55.IMG", new Vector2(293, 340));
            offsetLookup.Add("FMAP0I56.IMG", new Vector2(263, 340));
            offsetLookup.Add("FMAP0I57.IMG", new Vector2(680, 157));
            offsetLookup.Add("FMAP0I58.IMG", new Vector2(17, 53));
            offsetLookup.Add("FMAP0I59.IMG", new Vector2(0, 0));        // Glenumbra Moors correct at 0,0
            offsetLookup.Add("FMAP0I60.IMG", new Vector2(107, 11));
            offsetLookup.Add("FMAP0I61.IMG", new Vector2(255, 275));    // Cybiades
        }

        #endregion

        #region Map Texture Management

        // Called when a region is selected
        protected virtual void UpdateMapTextures()
        {
            // Region must be selected
            if (!RegionSelected)
                return;

            // Cached region texture if not available
            string mapName = selectedRegionMapNames[mapIndex];
            if (!regionTextures.ContainsKey(mapName))
            {
                Texture2D regionTextureOut;
                if (!TextureReplacement.TryImportImage(selectedRegionMapNames[mapIndex], false, out regionTextureOut))
                    regionTextureOut = ImageReader.GetTexture(mapName);
                regionTextures.Add(mapName, regionTextureOut);
            }

            // Present region and locations
            regionTextureOverlayPanel.BackgroundTexture = regionTextures[mapName];
            UpdateMapLocationDotsTexture();
        }

        // Updates location dots
        protected virtual void UpdateMapLocationDotsTexture()
        {
            // Get map and dimensions
            string mapName = selectedRegionMapNames[mapIndex];
            Vector2 origin = offsetLookup[mapName];
            int originX = (int)origin.x;
            int originY = (int)origin.y;
            int width = (int)regionTextureOverlayPanelRect.width;
            int height = (int)regionTextureOverlayPanelRect.height;

            // Plot locations to color array
            scale = GetRegionMapScale(selectedRegion);
            Array.Clear(locationDotsPixelBuffer, 0, locationDotsPixelBuffer.Length);
            Array.Clear(locationDotsOutlinePixelBuffer, 0, locationDotsOutlinePixelBuffer.Length);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int offset = (int)((((height - y - 1) * width) + x) * scale);
                    if (offset >= (width * height))
                        continue;
                    int sampleRegion = DaggerfallUnity.Instance.ContentReader.MapFileReader.GetPoliticIndex(originX + x, originY + y) - 128;

                    // Set location pixel if inside region area
                    if (sampleRegion == selectedRegion)
                    {
                        ContentReader.MapSummary summary;
                        if (DaggerfallUnity.Instance.ContentReader.HasLocation(originX + x, originY + y, out summary))
                        {
                            if (!checkLocationDiscovered(summary))
                                continue;

                            int index = GetPixelColorIndex(summary.LocationType);
                            if (index == -1)
                                continue;
                            else
                            {
                                if (DaggerfallUnity.Settings.TravelMapLocationsOutline)
                                    locationDotsOutlinePixelBuffer[offset] = dotOutlineColor;
                                locationDotsPixelBuffer[offset] = locationPixelColors[index];
                            }
                        }
                    }
                }
            }

            // Apply updated color array to texture
            if (DaggerfallUnity.Settings.TravelMapLocationsOutline)
            {
                locationDotsOutlineTexture.SetPixels32(locationDotsOutlinePixelBuffer);
                locationDotsOutlineTexture.Apply();
            }
            locationDotsTexture.SetPixels32(locationDotsPixelBuffer);
            locationDotsTexture.Apply();

            // Present texture
            if (DaggerfallUnity.Settings.TravelMapLocationsOutline)
                for (int i = 0; i < outlineDisplacements.Length; i++)
                    regionLocationDotsOutlinesOverlayPanel[i].BackgroundTexture = locationDotsOutlineTexture;
            regionLocationDotsOverlayPanel.BackgroundTexture = locationDotsTexture;
        }

        // Zoom and pan region texture
        protected virtual void ZoomMapTextures()
        {
            // Exit cropped rendering
            if (!RegionSelected || !zoom)
            {
                regionTextureOverlayPanel.BackgroundTextureLayout = BackgroundLayout.StretchToFill;
                if (DaggerfallUnity.Settings.TravelMapLocationsOutline)
                    for (int i = 0; i < outlineDisplacements.Length; i++)
                        regionLocationDotsOutlinesOverlayPanel[i].BackgroundTextureLayout = BackgroundLayout.StretchToFill;
                regionLocationDotsOverlayPanel.BackgroundTextureLayout = BackgroundLayout.StretchToFill;
                identifyOverlayPanel.BackgroundTextureLayout = BackgroundLayout.StretchToFill;
                UpdateBorder();
                return;
            }

            // Get current region texture
            Texture2D regionTexture;
            if (!regionTextures.TryGetValue(selectedRegionMapNames[mapIndex], out regionTexture))
                return;

            // Float crop — integer truncation of start/size every frame caused whole-pixel jitter
            // while smoothZoomFactor interpolated continuously.
            float width = regionTextureOverlayPanelRect.width;
            float height = regionTextureOverlayPanelRect.height;
            float z, startX, startY, cropW, cropH;
            ComputeZoomCrop(width, height, out z, out startX, out startY, out cropW, out cropH);
            zoomfactor = Mathf.Max(1, Mathf.RoundToInt(z));
            zoomOffset = new Vector2(startX, startY);

            // Set cropped area in region texture - can be a replacement texture so need to determine ratio compared to classic
            float ratioX = regionTexture.width / width;
            float ratioY = regionTexture.height / height;
            regionTextureOverlayPanel.BackgroundTextureLayout = BackgroundLayout.Cropped;
            regionTextureOverlayPanel.BackgroundCroppedRect = new Rect(startX * ratioX, startY * ratioY, cropW * ratioX, cropH * ratioY);

            // Set cropped area in location dots panel - always at classic dimensions            
            Rect locationDotsNewRect = new Rect(startX, startY, cropW, cropH);
            if (DaggerfallUnity.Settings.TravelMapLocationsOutline)
                for (int i = 0; i < outlineDisplacements.Length; i++)
                {
                    Rect modifiedRect = locationDotsNewRect;
                    modifiedRect.x += outlineDisplacements[i].x * dotsOutlineThickness / NativePanel.LocalScale.x;
                    modifiedRect.y += outlineDisplacements[i].y * dotsOutlineThickness / NativePanel.LocalScale.y;
                    regionLocationDotsOutlinesOverlayPanel[i].BackgroundTextureLayout = BackgroundLayout.Cropped;
                    regionLocationDotsOutlinesOverlayPanel[i].BackgroundCroppedRect = modifiedRect;
                }
            regionLocationDotsOverlayPanel.BackgroundTextureLayout = BackgroundLayout.Cropped;
            regionLocationDotsOverlayPanel.BackgroundCroppedRect = locationDotsNewRect;

            // Set cropped area in identify panel - always at classic dimensions
            // This ensures zoomed crosshair pans with location dots panel
            identifyOverlayPanel.BackgroundTextureLayout = BackgroundLayout.Cropped;
            identifyOverlayPanel.BackgroundCroppedRect = regionLocationDotsOverlayPanel.BackgroundCroppedRect;

            UpdateBorder();
        }

        /// <summary>
        /// Shared float zoom crop used by ZoomMapTextures / TryMapPixelToPanel / GetCoordinates
        /// so markers, hit-tests, and the texture crop stay in lockstep without integer jitter.
        /// </summary>
        void ComputeZoomCrop(float width, float height, out float z, out float startX, out float startY, out float cropW, out float cropH)
        {
            z = Mathf.Max(1.0f, smoothZoomFactor);
            cropW = Mathf.Max(1f, width / z);
            cropH = Mathf.Max(1f, height / z);
            startX = zoomPosition.x - cropW * 0.5f;
            startY = (height - zoomPosition.y + regionPanelOffset) - cropH * 0.5f;

            if (startX < 0f)
                startX = 0f;
            else if (startX + cropW > width)
                startX = Mathf.Max(0f, width - cropW);
            if (startY < 0f)
                startY = 0f;
            else if (startY + cropH > height)
                startY = Mathf.Max(0f, height - cropH);
        }

        // Show/hide map borders based on state
        protected virtual void UpdateBorder()
        {
            borderPanel.Enabled = (RegionSelected && !zoom);
        }

        /// <summary>
        /// Effective <see cref="zoomPosition"/> (camera/crop center) range matching
        /// <see cref="ComputeZoomCrop"/> half-crop math so the viewport never shows black borders.
        /// The gamepad cursor map position is NOT clamped to these limits — see
        /// <see cref="gamepadCursorMapPos"/>.
        /// </summary>
        void GetZoomPanLimits(float z, int width, int height, out float minX, out float maxX, out float minY, out float maxY)
        {
            z = Mathf.Max(1.0f, z);
            float cropW = Mathf.Max(1f, width / z);
            float cropH = Mathf.Max(1f, height / z);
            float halfW = cropW * 0.5f;
            float halfH = cropH * 0.5f;

            // startX = zoomPosition.x - cropW/2, clamped to [0, width - cropW]
            minX = halfW;
            maxX = width - halfW;
            if (maxX < minX)
                minX = maxX = width * 0.5f;

            // startY = (height - zoomPosition.y + regionPanelOffset) - cropH/2
            // ⇒ zoomPosition.y = height + regionPanelOffset - startY - cropH/2
            float yAtStart0 = height + regionPanelOffset - halfH;
            float yAtStartMax = height + regionPanelOffset - (height - cropH) - halfH;
            minY = Mathf.Min(yAtStart0, yAtStartMax);
            maxY = Mathf.Max(yAtStart0, yAtStartMax);
            if (maxY < minY)
                minY = maxY = regionPanelOffset + height * 0.5f;
        }

        void EnsureGamepadCursorMapPos()
        {
            float mapW = regionTextureOverlayPanelRect.width;
            float mapH = regionTextureOverlayPanelRect.height + regionPanelOffset;
            if (!hasGamepadCursorMapPos)
            {
                gamepadCursorMapPos = zoom
                    ? new Vector2(zoomPosition.x, zoomPosition.y)
                    : new Vector2(lastMousePos.x, lastMousePos.y);
                hasGamepadCursorMapPos = true;
            }
            gamepadCursorMapPos.x = Mathf.Clamp(gamepadCursorMapPos.x, 0f, Mathf.Max(0f, mapW - 1f));
            gamepadCursorMapPos.y = Mathf.Clamp(gamepadCursorMapPos.y, regionPanelOffset, Mathf.Max(regionPanelOffset, mapH - 1f));
        }

        void SyncZoomCameraToCursorMapPos()
        {
            EnsureGamepadCursorMapPos();
            float minX, maxX, minY, maxY;
            GetZoomPanLimits(smoothZoomFactor, (int)regionTextureOverlayPanelRect.width,
                (int)regionTextureOverlayPanelRect.height, out minX, out maxX, out minY, out maxY);
            zoomPosition.x = Mathf.Clamp(gamepadCursorMapPos.x, minX, maxX);
            zoomPosition.y = Mathf.Clamp(gamepadCursorMapPos.y, minY, maxY);
        }

        /// <summary>
        /// Place the reticle / hit-test cursor in panel space from the unconstrained map cursor.
        /// When the camera is clamped at a map edge, the reticle walks toward the panel edge.
        /// </summary>
        void ApplyGamepadCursorPanelFromMapPos()
        {
            EnsureGamepadCursorMapPos();
            float mapW = regionTextureOverlayPanelRect.width;
            float mapH = regionTextureOverlayPanelRect.height + regionPanelOffset;
            Vector2 viewCenter = new Vector2(mapW * 0.5f, regionPanelOffset + regionTextureOverlayPanelRect.height * 0.5f);

            if (!zoom)
            {
                lastMousePos = gamepadCursorMapPos;
                return;
            }

            float z = Mathf.Max(1.0f, smoothZoomFactor);
            float dx = gamepadCursorMapPos.x - zoomPosition.x;
            float dy = gamepadCursorMapPos.y - zoomPosition.y;
            lastMousePos.x = Mathf.Clamp(viewCenter.x + dx * z, 0f, mapW - 1f);
            lastMousePos.y = Mathf.Clamp(viewCenter.y + dy * z, regionPanelOffset, mapH - 1f);
        }

        // Set region block for identify overlay
        protected virtual void UpdateIdentifyTextureForPlayerRegion()
        {
            // Only for overworld map
            if (RegionSelected)
                return;

            // Player must be inside a valid region
            int playerRegion = GetPlayerRegion();
            if (playerRegion == -1)
                return;

            // Clear existing pixel buffer
            Array.Clear(identifyPixelBuffer, 0, identifyPixelBuffer.Length);

            // Import custom map overlays named TRAV0I00.IMG-RegionName (e.g. TRAV0I00.IMG-Ilessan Hills) if available
            // Custom image must be based on 320x160 interior snip of TRAV0I00.IMG (so exclude top and bottom bars) but can be a higher resolution like 1600x800
            Texture2D customRegionOverlayTexture;
            if (importedOverlays.TryGetValue(playerRegion, out customRegionOverlayTexture) ||
                TextureReplacement.TryImportImage(string.Format("{0}-{1}", overworldImgName, GetRegionNameForMapReplacement(playerRegion)), false, out customRegionOverlayTexture))
            {
                identifyOverlayPanel.BackgroundTexture = importedOverlays[playerRegion] = customRegionOverlayTexture;
                return;
            }

            // Region shape is filled from picker bitmap, so this has to be open
            if (regionPickerBitmap == null)
                regionPickerBitmap = DaggerfallUI.GetImgBitmap(regionPickerImgName);

            // Create a texture overlay for the region area
            int width = regionPickerBitmap.Width;
            int height = regionPickerBitmap.Height;
            int pickerOverlayPanelHeightDifference = height - (int)regionTextureOverlayPanelRect.height - regionPanelOffset + 1;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int srcOffset = y * width + x;
                    int dstOffset = ((height - y - pickerOverlayPanelHeightDifference) * width) + x;
                    int sampleRegion = regionPickerBitmap.Data[srcOffset] - 128;
                    if (sampleRegion == playerRegion)
                        identifyPixelBuffer[dstOffset] = identifyFlashColor;
                }
            }
            identifyTexture.SetPixels32(identifyPixelBuffer);
            identifyTexture.Apply();
            identifyOverlayPanel.BackgroundTexture = identifyTexture;
        }

        protected virtual void UpdateCrosshair()
        {
            if (!RegionSelected)
                return;

            // Find flash still plots the destination. Idle region view must not park a
            // player-position crosshair on the map — pin selection / gamepad cursor stay.
            if (FindingLocation)
            {
                UpdateIdentifyTextureForPosition(MapsFile.GetPixelFromPixelID(locationSummary.ID), locationSummary.RegionIndex);
                return;
            }

            if (campPixelSelected)
            {
                UpdateIdentifyTextureForPosition(selectedCampPixel, selectedRegion);
                return;
            }

            if (locationSelected)
            {
                UpdateIdentifyTextureForPosition(MapsFile.GetPixelFromPixelID(locationSummary.ID), locationSummary.RegionIndex);
                return;
            }

            ClearRegionIdentifyTarget();
        }

        protected virtual void UpdateIdentifyTextureForPosition(DFPosition pos, int regionIndex = -1)
        {
            if (regionIndex == -1)
                regionIndex = GetPlayerRegion();
            UpdateIdentifyTextureForPosition(pos.X, pos.Y, regionIndex);
        }

        // Store region-view identify target for the fixed screen-space reticle in Draw().
        // Do NOT plot into the low-res identifyPixelBuffer — that bitmap is cropped/magnified when zoomed.
        protected virtual void UpdateIdentifyTextureForPosition(int mapPixelX, int mapPixelY, int regionIndex)
        {
            // Only for regions
            if (!RegionSelected)
                return;

            identifyTargetRegion = regionIndex;
            identifyTargetMapPixelX = mapPixelX;
            identifyTargetMapPixelY = mapPixelY;
            hasRegionIdentifyTarget = true;

            // Keep region-view overlay empty/disabled; overworld flash still owns identifyPixelBuffer.
            Array.Clear(identifyPixelBuffer, 0, identifyPixelBuffer.Length);
            identifyOverlayPanel.Enabled = false;
        }

        void ClearRegionIdentifyTarget()
        {
            hasRegionIdentifyTarget = false;
            identifyTargetRegion = -1;
            identifyTargetMapPixelX = 0;
            identifyTargetMapPixelY = 0;
        }

        void EnsureIdentifyReticlePixel()
        {
            if (identifyReticlePixel != null)
                return;
            identifyReticlePixel = DaggerfallUI.CreateSolidTexture(Color.white, 1);
        }

        /// <summary>
        /// Compact fixed-screen-size open-center reticle for region identify / Focus-on-Me / Find /
        /// Quick-Travel drawer browse. Sized by NativePanel.LocalScale only — never by map zoom.
        /// </summary>
        void DrawRegionIdentifyScreenReticle()
        {
            if (!RegionSelected || !hasRegionIdentifyTarget)
                return;
            if (identifyTargetRegion != selectedRegion)
                return;

            // Hide the idle player-follow / center crosshair. Keep Find flash and
            // browsed location/camp pin highlights. Gamepad cursor is a separate panel.
            bool browseHighlight = locationSelected || campPixelSelected;
            bool findFlash = FindingLocation && identifying && identifyState;
            if (!findFlash && !browseHighlight)
                return;

            // Precision gamepad cursor owns the empty-map cross — but never hide a Find flash
            // or a browsed Quick-Travel / camp highlight just because !FindingLocation.
            if (GamepadMapInput.IsActive && !FindingLocation && !browseHighlight)
                return;

            DFPosition target = new DFPosition(identifyTargetMapPixelX, identifyTargetMapPixelY);
            Vector2 panelPos;
            if (!TryMapPixelToPanel(target, identifyTargetRegion, out panelPos))
                return;

            EnsureIdentifyReticlePixel();

            Rect nativeRect = NativePanel.Rectangle;
            float sx = Mathf.Max(0.001f, NativePanel.LocalScale.x);
            float sy = Mathf.Max(0.001f, NativePanel.LocalScale.y);
            float cx = nativeRect.x + panelPos.x * sx;
            float cy = nativeRect.y + panelPos.y * sy;

            // Skip if outside the visible region map screen rect.
            Rect mapScreen = regionTextureOverlayPanel.Rectangle;
            if (cx < mapScreen.xMin || cx > mapScreen.xMax || cy < mapScreen.yMin || cy > mapScreen.yMax)
                return;

            // Native-pixel proportions → screen pixels via LocalScale (not map zoom).
            float gap = 4.5f * sx;
            float arm = 4.0f * sx;
            float thick = Mathf.Max(1f, 1.1f * sx);
            float outline = Mathf.Max(0.5f, 0.6f * sx);

            bool gold = locationSelected || campPixelSelected || FindingLocation;
            Color fill = gold ? (Color)IdentifyReticleGold : (Color)IdentifyReticleIvory;
            Color outlineColor = IdentifyReticleOutline;

            // N / S vertical ticks
            DrawIdentifyReticleTickScreen(cx - thick * 0.5f, cy - gap - arm, thick, arm, fill, outlineColor, outline);
            DrawIdentifyReticleTickScreen(cx - thick * 0.5f, cy + gap, thick, arm, fill, outlineColor, outline);
            // W / E horizontal ticks
            DrawIdentifyReticleTickScreen(cx - gap - arm, cy - thick * 0.5f, arm, thick, fill, outlineColor, outline);
            DrawIdentifyReticleTickScreen(cx + gap, cy - thick * 0.5f, arm, thick, fill, outlineColor, outline);
        }

        void DrawIdentifyReticleTickScreen(float x, float y, float w, float h, Color fill, Color outlineColor, float outline)
        {
            DaggerfallUI.DrawTexture(
                new Rect(x - outline, y - outline, w + outline * 2f, h + outline * 2f),
                identifyReticlePixel, ScaleMode.StretchToFill, true, outlineColor);
            DaggerfallUI.DrawTexture(
                new Rect(x, y, w, h),
                identifyReticlePixel, ScaleMode.StretchToFill, true, fill);
        }

        public override void Draw()
        {
            base.Draw();
            DrawRegionIdentifyScreenReticle();
        }

        #endregion

        #region Event Handlers

        // Handle clicks on the main panel
        protected virtual void ClickHandler(BaseScreenComponent sender, Vector2 position)
        {
            position.y -= regionPanelOffset;

            // Ensure clicks are inside region texture
            if (position.x < 0 || position.x > regionTextureOverlayPanelRect.width || position.y < 0 || position.y > regionTextureOverlayPanelRect.height)
                return;

            if (RegionSelected == false)
            {
                if (MouseOverRegion)
                    OpenRegionPanel(mouseOverRegion);
            }
            else if (locationSelected)
            {
                if (FindingLocation)
                    StopIdentify(true);
                else
                    CreatePopUpWindow();
            }
            else if (MouseOverOtherRegion)
            {
                // If clicked while mouse over other region & not a location, switch to that region
                OpenRegionPanel(mouseOverRegion);
            }
        }

        protected virtual void ExitButtonClickHandler(BaseScreenComponent sender, Vector2 position)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            CloseTravelWindows();
        }

        protected virtual void AtButtonClickHandler(BaseScreenComponent sender, Vector2 position)
        {
            // Identify region or map location
            findingLocation = false;
            StartIdentify();
            UpdateCrosshair();
        }

        protected virtual void FindlocationButtonClickHandler(BaseScreenComponent sender, Vector2 position)
        {
            // Open find location pop-up
            if (RegionSelected)
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                DaggerfallInputMessageBox findPopUp = new DaggerfallInputMessageBox(uiManager, null, 31, TextManager.Instance.GetLocalizedText("findLocationPrompt"), true, this);
                findPopUp.TextPanelDistanceY = 5;
                findPopUp.TextBox.WidthOverride = 308;
                findPopUp.TextBox.MaxCharacters = 32;
                findPopUp.OnGotUserInput += HandleLocationFindEvent;
                findPopUp.Show();
            }
        }

        /// <summary>
        /// Button handler for travel confirmation pop up. This is a temporary solution until implementing the final pop-up.
        /// </summary>
        protected virtual void ConfirmTravelPopupButtonClick(DaggerfallMessageBox sender, DaggerfallMessageBox.MessageBoxButtons messageBoxButton)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            sender.CloseWindow();
            if (messageBoxButton == DaggerfallMessageBox.MessageBoxButtons.Yes)
                CreatePopUpWindow();
            else
                StopIdentify();
        }

        /// <summary>
        /// Handles click events for the arrow buttons in the region view
        /// </summary>
        protected virtual void ArrowButtonClickHandler(BaseScreenComponent sender, Vector2 position)
        {
            if (RegionSelected == false || !HasMultipleMaps)
                return;
            int newIndex = mapIndex;

            if (sender.Name == "horizontalArrowButton")
            {
                if (newIndex % 2 == 0)
                    newIndex += 1;          // Move right
                else
                    newIndex -= 1;          // Move left
            }
            else if (sender.Name == "verticalArrowButton")
            {
                if (newIndex > 1)
                    newIndex -= 2;          // Move up
                else
                    newIndex += 2;          // Move down
            }
            else
            {
                return;
            }

            mapIndex = newIndex;
            SetupArrowButtons();
            UpdateMapTextures();
            UpdateCrosshair();
        }

        /// <summary>
        /// Cursor-free Xbox navigation for world / region travel map.
        /// Returns true if the Update loop should early-out.
        /// </summary>
        protected virtual bool HandleGamepadMapNavigation()
        {
            // Select/Back flips to local automap (Y opens the Quick-Travel drawer instead)
            if (GamepadMapInput.FlipMapPressed && !RegionSelected)
            {
                CloseWindow();
                DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiOpenAutomap);
                return true;
            }

            // Expanded sidebar must never drive continent/region cycling.
            if (ModernWorldMapSidebar.IsExpanded)
                return false;

            gamepadCursorActive = true;
            EnsureGamepadCursorInitialized();
            EnsureGamepadCursorMapPos();

            float mapW = regionTextureOverlayPanelRect.width;
            float mapH = regionTextureOverlayPanelRect.height + regionPanelOffset;
            Vector2 pan = GamepadMapInput.GetTravelMapPanStick();

            if (RegionSelected && zoom)
            {
                // Zoomed region: stick moves unconstrained cursor; camera/crop center follows
                // but stays clamped so no black borders. Reticle / hit-test use the free cursor.
                zoomedAimOffset = Vector2.zero;
                if (pan.sqrMagnitude > 0.0001f)
                {
                    float z = Mathf.Max(1.0f, smoothZoomFactor);
                    float mag = pan.magnitude;
                    // ~38% slower + gentler low-deflection curve for clean clustered-dot picks.
                    float response = Mathf.Pow(Mathf.Clamp01(mag / 0.65f), 1.45f);
                    float panSpeed = (4.3f + 4.3f * response) / z * Time.unscaledDeltaTime;
                    gamepadCursorMapPos.x = Mathf.Clamp(
                        gamepadCursorMapPos.x + pan.x * panSpeed * mapW, 0f, mapW - 1f);
                    gamepadCursorMapPos.y = Mathf.Clamp(
                        gamepadCursorMapPos.y - pan.y * panSpeed * mapH, regionPanelOffset, mapH - 1f);
                    SyncZoomCameraToCursorMapPos();
                    ZoomMapTextures();
                }
                ApplyGamepadCursorPanelFromMapPos();
            }
            else if (pan.sqrMagnitude > 0.0001f)
            {
                // Unzoomed: free reticle across the full panel (~38% slower, gentler curve).
                float mag = pan.magnitude;
                float response = Mathf.Pow(Mathf.Clamp01(mag / 0.65f), 1.45f);
                float baseSpeed = RegionSelected ? 6.8f : 5.3f;
                float speed = (baseSpeed + baseSpeed * 0.28f * response) * Time.unscaledDeltaTime;
                gamepadCursorMapPos.x = Mathf.Clamp(
                    gamepadCursorMapPos.x + pan.x * speed * mapW, 0f, mapW - 1f);
                gamepadCursorMapPos.y = Mathf.Clamp(
                    gamepadCursorMapPos.y - pan.y * speed * mapH, regionPanelOffset, mapH - 1f);
                lastMousePos = gamepadCursorMapPos;
                zoomedAimOffset = Vector2.zero;
            }

            UpdateGamepadReticlePosition();

            if (!RegionSelected)
            {
                UpdateMouseOverRegion();
                gamepadRegionFocus = mouseOverRegion;
                UpdateRegionLabel();
                HighlightHoveredContinentRegion(mouseOverRegion);
                UpdateReticleHoverLabel(null);

                if (GamepadMapInput.SelectPressed && mouseOverRegion >= 0)
                {
                    OpenRegionPanel(mouseOverRegion);
                    EnsureGamepadCursorInitialized(forceCenter: true);
                    gamepadCursorMapPos = lastMousePos;
                    hasGamepadCursorMapPos = true;
                    zoomedAimOffset = Vector2.zero;
                    return false;
                }
                return false;
            }

            // Inside a region — continuous LT/RT zoom (LB/RB remain filters).
            float zoomDelta = GamepadMapInput.GetZoomDelta();
            if (Mathf.Abs(zoomDelta) > 0.0001f)
            {
                // Smoothly interpolate down to 1.0; only exit crop mode once fully unzoomed
                // so StretchToFill does not jump against a 1.25 floor.
                if (zoom && zoomDelta < 0f && smoothZoomFactor <= 1.01f)
                {
                    zoom = false;
                    zoomedAimOffset = Vector2.zero;
                    gamepadCursorMapPos = lastMousePos;
                    hasGamepadCursorMapPos = true;
                    ZoomMapTextures();
                }
                else
                {
                    if (!zoom)
                    {
                        zoom = true;
                        // First zoom-in from the unzoomed view must start at 1.0x (no snap to 2x).
                        smoothZoomFactor = 1f;
                        EnsureGamepadCursorMapPos();
                        gamepadCursorMapPos = new Vector2(lastMousePos.x, lastMousePos.y);
                        zoomPosition = gamepadCursorMapPos;
                        zoomedAimOffset = Vector2.zero;
                    }
                    smoothZoomFactor = Mathf.Clamp(smoothZoomFactor + zoomDelta * 2.8f, 1.0f, 6f);
                    zoomfactor = Mathf.Max(1, Mathf.RoundToInt(smoothZoomFactor));
                    SyncZoomCameraToCursorMapPos();
                    ZoomMapTextures();
                    ApplyGamepadCursorPanelFromMapPos();
                }
            }

            // Hover / snap — tight radius so only a single location sits under the reticle.
            UpdateMouseOverLocation();
            UpdateRegionLabel();
            string hoverName = null;
            if (campPixelSelected)
                hoverName = selectedCampLabel;
            else if (locationSelected)
                hoverName = GetLocationNameForSummary(locationSummary);
            UpdateReticleHoverLabel(hoverName);
            ApplyReticleHoverColor(locationSelected || campPixelSelected);

            // Keep screen-space identify reticle target in sync for selected destinations
            // (mouse and gamepad) so Quick-Travel browse highlights stay visible.
            if (campPixelSelected)
            {
                UpdateIdentifyTextureForPosition(selectedCampPixel, selectedRegion);
            }
            else if (locationSelected && !campPixelSelected)
            {
                DFPosition pos = MapsFile.GetPixelFromPixelID(locationSummary.ID);
                UpdateIdentifyTextureForPosition(pos, selectedRegion);
            }
            else if (GamepadMapInput.IsActive && identifyOverlayPanel != null && !FindingLocation)
            {
                identifyOverlayPanel.Enabled = false;
            }

            // LB/RB filter cycling only while drawer is collapsed (sidebar owns them when expanded).
            if (GamepadMapInput.FilterPrevPressed || GamepadMapInput.FilterNextPressed)
                CycleGamepadFilter(GamepadMapInput.FilterNextPressed ? 1 : -1);

            if (GamepadMapInput.FindPressed)
            {
                FindlocationButtonClickHandler(null, Vector2.zero);
                return false;
            }

            // Never open travel confirmation while another window already sits on top.
            if (GamepadMapInput.SelectPressed && (locationSelected || campPixelSelected)
                && (uiManager == null || uiManager.TopWindow == this))
            {
                CreatePopUpWindow();
                return false;
            }

            return false;
        }

        void ApplyFocusOnMeChromeVisibility()
        {
            bool controller = GamepadMapInput.IsActive
                && !AndroidXboxGamepadAdapter.HasRecentTouchActivity
                && !AndroidXboxGamepadAdapter.IsTouchMode;
            if (focusOnMeButton != null)
                focusOnMeButton.Enabled = !controller;
            if (focusHint != null)
                focusHint.Enabled = !controller;
            RefreshModernFilterBar();
        }

        void EnsureGamepadCursorInitialized(bool forceCenter = false)
        {
            float mapW = regionTextureOverlayPanelRect.width;
            float mapH = regionTextureOverlayPanelRect.height + regionPanelOffset;
            if (forceCenter || lastMousePos == Vector2.zero
                || lastMousePos.x < 0f || lastMousePos.x > mapW
                || lastMousePos.y < regionPanelOffset || lastMousePos.y > mapH)
            {
                lastMousePos = new Vector2(mapW * 0.5f, mapH * 0.5f);
                gamepadCursorMapPos = lastMousePos;
                hasGamepadCursorMapPos = true;
            }
        }

        void BuildYouAndContractMarkers()
        {
            youMarkerTex = CreateDiamondTexture(9, new Color32(80, 230, 255, 235), new Color32(10, 40, 55, 255));
            contractMarkerTex = CreateDiamondTexture(9, new Color32(255, 210, 70, 200), new Color32(40, 28, 8, 220));

            youMarkerDiamond = new Panel
            {
                Size = new Vector2(7f, 7f),
                BackgroundColor = Color.clear,
                Enabled = false
            };
            youMarkerDiamond.BackgroundTexture = youMarkerTex;
            youMarkerDiamond.BackgroundTextureLayout = BackgroundLayout.StretchToFill;
            NativePanel.Components.Add(youMarkerDiamond);

            youMarkerLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, Vector2.zero, "You", NativePanel);
            youMarkerLabel.TextColor = new Color(0.55f, 0.95f, 1f, 0.95f);
            youMarkerLabel.ShadowColor = Color.clear;
            youMarkerLabel.ShadowPosition = Vector2.zero;
            youMarkerLabel.TextScale = 0.62f;
            youMarkerLabel.Enabled = false;

            contractMarkerDiamond = new Panel
            {
                Size = new Vector2(6f, 6f),
                BackgroundColor = Color.clear,
                Enabled = false
            };
            contractMarkerDiamond.BackgroundTexture = contractMarkerTex;
            contractMarkerDiamond.BackgroundTextureLayout = BackgroundLayout.StretchToFill;
            NativePanel.Components.Add(contractMarkerDiamond);

            contractMarkerLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, Vector2.zero, string.Empty, NativePanel);
            contractMarkerLabel.TextColor = new Color(1f, 0.88f, 0.45f, 0.88f);
            contractMarkerLabel.ShadowColor = Color.clear;
            contractMarkerLabel.ShadowPosition = Vector2.zero;
            contractMarkerLabel.TextScale = 0.58f;
            contractMarkerLabel.Enabled = false;
        }

        static Texture2D CreateDiamondTexture(int size, Color32 fill, Color32 outline)
        {
            var tex = new Texture2D(size, size, TextureFormat.ARGB32, false);
            tex.filterMode = FilterMode.Point;
            float mid = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float manh = Mathf.Abs(x - mid) + Mathf.Abs(y - mid);
                    if (manh <= mid - 0.6f)
                        tex.SetPixel(x, y, fill);
                    else if (manh <= mid + 0.2f)
                        tex.SetPixel(x, y, outline);
                    else
                        tex.SetPixel(x, y, Color.clear);
                }
            }
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// Convert a world map-pixel into NativePanel coords for the current region view.
        /// Exact inverse of <see cref="ZoomMapTextures"/> crop + <see cref="GetCoordinates"/>
        /// so markers lock onto the same pixel the reticle hit-tests at every zoom/edge clamp.
        /// </summary>
        bool TryMapPixelToPanel(DFPosition mapPixel, int region, out Vector2 panelPos)
        {
            panelPos = Vector2.zero;
            if (!RegionSelected || selectedRegionMapNames == null || selectedRegionMapNames.Length == 0
                || mapIndex < 0 || mapIndex >= selectedRegionMapNames.Length)
                return false;

            string mapName = selectedRegionMapNames[mapIndex];
            if (!offsetLookup.ContainsKey(mapName))
                return false;

            Vector2 origin = offsetLookup[mapName];
            float scale = GetRegionMapScale(region);
            int yAdjust = (region == betonyIndex) ? -477 : 0;
            float scaledX = (mapPixel.X - origin.x) * scale;
            float scaledY = (mapPixel.Y - origin.y) * scale + regionPanelOffset + yAdjust;

            if (!zoom)
            {
                panelPos = new Vector2(scaledX, scaledY);
            }
            else
            {
                float width = regionTextureOverlayPanelRect.width;
                float height = regionTextureOverlayPanelRect.height;
                float z, startX, startY, cropW, cropH;
                ComputeZoomCrop(width, height, out z, out startX, out startY, out cropW, out cropH);

                // Inverse of GetCoordinates (zoomed):
                //   results.x = pos.x/z + startX + origin.x
                //   results.y = origin.y + height - startY - height/z + pos.y/z
                // with pos.y = panel.y - regionPanelOffset and scaled local Y = results - origin (+ yAdjust/scale).
                float localY = scaledY - regionPanelOffset;
                float posX = (scaledX - startX) * z;
                float posY = (localY - (height - startY - height / z)) * z;
                panelPos = new Vector2(posX, posY + regionPanelOffset);
            }

            // Keep markers inside the region map panel.
            if (panelPos.x < 2f || panelPos.x > regionTextureOverlayPanelRect.width - 2f)
                return false;
            if (panelPos.y < regionPanelOffset + 2f
                || panelPos.y > regionPanelOffset + regionTextureOverlayPanelRect.height - 2f)
                return false;
            return true;
        }

        void UpdateYouAndContractMarkers()
        {
            bool showYou = false;
            bool showContract = false;

            // Keep You + destination markers visible even while the sidebar is expanded
            // so LB/RB selection can show where the target sits relative to the player.
            if (RegionSelected)
            {
                int playerRegion = GetPlayerRegion();
                if (playerRegion == selectedRegion)
                {
                    DFPosition playerPos = TravelTimeCalculator.GetPlayerTravelPosition();
                    Vector2 panelPos;
                    if (TryMapPixelToPanel(playerPos, playerRegion, out panelPos))
                    {
                        showYou = true;
                        float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 3.2f);
                        float size = 6.5f + 1.2f * pulse;
                        youMarkerDiamond.Size = new Vector2(size, size);
                        youMarkerDiamond.Position = new Vector2(panelPos.x - size * 0.5f, panelPos.y - size * 0.5f);
                        youMarkerDiamond.BackgroundColor = Color.clear;
                        if (!string.Equals(lastYouMarkerText, "You", StringComparison.Ordinal))
                        {
                            youMarkerLabel.Text = "You";
                            lastYouMarkerText = "You";
                        }
                        youMarkerLabel.Position = new Vector2(panelPos.x - 6f, panelPos.y + size * 0.55f + 1f);
                    }
                }

                // Tracked contract gold marker — dungeon target, or origin town when ready to turn in.
                // Also draw durable GotoMapPixel Open Camp focus when pin cache is still cold.
                EnsureTravelContractMarkerCache();
                bool showTurnInMarker = cachedTravelContractObjectiveMet && !cachedTravelContractAtOrigin;
                bool showDungeonMarker = !cachedTravelContractObjectiveMet;
                bool drawFromPin = hasCachedTravelContractPixel
                    && (showDungeonMarker || showTurnInMarker)
                    && !string.IsNullOrEmpty(cachedTravelContractLocation);
                bool drawFromFocusCamp = !drawFromPin && hasFocusCampPixel;
                if (drawFromPin || drawFromFocusCamp)
                {
                    DFPosition targetPixel = drawFromPin ? cachedTravelContractPixel : focusCampPixel;
                    bool isCampMarker = drawFromFocusCamp || cachedTravelContractIsCamp;
                    // Only draw when the target sits in the open region (map-pixel politic).
                    int politic = DaggerfallUnity.Instance.ContentReader.MapFileReader.GetPoliticIndex(targetPixel.X, targetPixel.Y);
                    int targetRegion = politic - 128;
                    if (targetRegion == selectedRegion
                        || cachedTravelContractRegionIndex == selectedRegion
                        || drawFromFocusCamp)
                    {
                        Vector2 cPos;
                        if (TryMapPixelToPanel(targetPixel, selectedRegion, out cPos))
                        {
                            showContract = true;
                            // Compact gold diamond — never huge when zoomed (panel-space size).
                            float cSize = isCampMarker ? 7f : 6f;
                            if (isCampMarker)
                            {
                                float pulse = 0.92f + 0.08f * Mathf.Sin(Time.unscaledTime * 3.5f);
                                cSize *= pulse;
                            }
                            contractMarkerDiamond.Size = new Vector2(cSize, cSize);
                            contractMarkerDiamond.Position = new Vector2(cPos.x - cSize * 0.5f, cPos.y - cSize * 0.5f);
                            // Camps always show a label; other markers when zoomed in.
                            bool labelOk = isCampMarker || (zoom && smoothZoomFactor >= 2.5f);
                            string nextLabel = string.Empty;
                            if (labelOk)
                            {
                                if (drawFromPin && showTurnInMarker)
                                {
                                    // ASCII-only turn-in legend — full town name, no ellipsis truncation.
                                    string town = cachedTravelContractLocation;
                                    nextLabel = string.IsNullOrEmpty(town) ? "Turn in" : ("Turn in " + town);
                                }
                                else if (isCampMarker)
                                {
                                    // Full Open Camp title — never truncate with ellipses.
                                    // Prefer "Location - Quest" (no double colon).
                                    string loc = cachedTravelContractLocation;
                                    string title = drawFromFocusCamp
                                        ? SanitizeMarkerLabel(focusCampLabel)
                                        : SanitizeMarkerLabel(!string.IsNullOrEmpty(cachedTravelContractTitle)
                                            ? cachedTravelContractTitle
                                            : loc);
                                    if (!string.IsNullOrEmpty(loc) && !string.IsNullOrEmpty(title)
                                        && !string.Equals(loc, title, StringComparison.OrdinalIgnoreCase)
                                        && title.IndexOf(loc, StringComparison.OrdinalIgnoreCase) < 0)
                                        nextLabel = loc + " - " + title;
                                    else if (!string.IsNullOrEmpty(title))
                                        nextLabel = title;
                                    else
                                        nextLabel = "Open Camp";
                                }
                                else
                                {
                                    nextLabel = cachedTravelContractLocation ?? string.Empty;
                                }
                                nextLabel = SanitizeMarkerLabel(nextLabel);
                                // Anchor label to the same zoomed/panned pin transform as the diamond.
                                Vector2 labelPos = PlaceMarkerLabelAwayFromYou(cPos, cSize, nextLabel);
                                contractMarkerLabel.Position = labelPos;
                            }
                            nextLabel = SanitizeMarkerLabel(nextLabel);
                            if (!string.Equals(lastContractMarkerText, nextLabel, StringComparison.Ordinal))
                            {
                                contractMarkerLabel.Text = nextLabel;
                                lastContractMarkerText = nextLabel;
                            }
                        }
                    }
                }
            }

            if (youMarkerDiamond != null)
                youMarkerDiamond.Enabled = showYou;
            if (youMarkerLabel != null)
                youMarkerLabel.Enabled = showYou;
            if (contractMarkerDiamond != null)
                contractMarkerDiamond.Enabled = showContract;
            if (contractMarkerLabel != null)
                contractMarkerLabel.Enabled = showContract && !string.IsNullOrEmpty(contractMarkerLabel.Text);
        }

        /// <summary>
        /// Resolve tracked-contract target map pixel once per Travel Map open / region / pin change.
        /// Avoids GetAcceptedContracts + ContentReader.GetLocation on every Update/Draw.
        /// </summary>
        void EnsureTravelContractMarkerCache()
        {
            if (QuestPinStore.Instance == null)
            {
                if (hasCachedTravelContractPixel)
                    InvalidateTravelContractMarkerCache();
                return;
            }

            // Prefer the pin store's already-resolved guidance pixel (dungeon or origin -- zero MAPS.BSA).
            DFPosition pinPixel;
            string pinLocation;
            int pinRegionIndex;
            if (QuestPinStore.Instance.TryGetCachedContractTargetMapPixel(out pinPixel, out pinLocation, out pinRegionIndex))
            {
                string pinTitle, pinBody;
                QuestPinStore.Instance.TryGetPinnedText(out pinTitle, out pinBody);
                bool pinObjectiveMet;
                bool pinAtOrigin;
                QuestPinStore.Instance.TryGetCachedContractTurnInState(out pinObjectiveMet, out pinAtOrigin);

                bool samePin = hasCachedTravelContractPixel
                    && string.Equals(cachedTravelContractLocation, pinLocation, StringComparison.Ordinal)
                    && cachedTravelContractRegionIndex == pinRegionIndex
                    && string.Equals(cachedTravelContractTitle, pinTitle ?? string.Empty, StringComparison.Ordinal)
                    && cachedTravelContractObjectiveMet == pinObjectiveMet
                    && cachedTravelContractAtOrigin == pinAtOrigin
                    && cachedTravelMarkerRegion == selectedRegion;

                if (!samePin)
                {
                    cachedTravelContractTitle = pinTitle ?? string.Empty;
                    cachedTravelContractLocation = pinLocation;
                    cachedTravelContractRegionIndex = pinRegionIndex;
                    cachedTravelContractPixel = pinPixel;
                    hasCachedTravelContractPixel = true;
                    cachedTravelMarkerRegion = selectedRegion;
                    cachedTravelContractId = string.Empty;
                }

                cachedTravelContractObjectiveMet = pinObjectiveMet;
                cachedTravelContractAtOrigin = pinAtOrigin;
                if (ModernQuestStateStore.Instance != null && !string.IsNullOrEmpty(pinTitle))
                {
                    ModernContractState tracked = ModernQuestStateStore.Instance.FindAcceptedContractByTitle(pinTitle);
                    if (tracked != null)
                    {
                        cachedTravelContractId = tracked.ContractId ?? string.Empty;
                        // Live refresh while map is open (player may walk into origin).
                        cachedTravelContractObjectiveMet = DynamicQuestDirector.IsContractObjectiveMet(tracked);
                        cachedTravelContractAtOrigin = DynamicQuestDirector.IsPlayerAtContractOrigin(tracked);
                        cachedTravelContractIsCamp = tracked.VenueKind == ContractVenueKind.WildernessCamp
                            && !cachedTravelContractObjectiveMet;
                    }
                }
                return;
            }

            // Fallback: resolve from accepted contracts if pin store cache is cold.
            if (ModernQuestStateStore.Instance == null)
            {
                InvalidateTravelContractMarkerCache();
                return;
            }

            string title, body;
            if (!QuestPinStore.Instance.TryGetPinnedText(out title, out body) || string.IsNullOrEmpty(title))
            {
                InvalidateTravelContractMarkerCache();
                return;
            }

            ModernContractState match = ModernQuestStateStore.Instance.FindAcceptedContractByTitle(title);
            if (match == null)
            {
                InvalidateTravelContractMarkerCache();
                return;
            }

            bool objectiveMet = DynamicQuestDirector.IsContractObjectiveMet(match);
            bool atOrigin = DynamicQuestDirector.IsPlayerAtContractOrigin(match);
            string guidanceName = objectiveMet
                ? (match.OriginTown ?? string.Empty)
                : (match.TargetLocationName ?? string.Empty);
            if (string.IsNullOrEmpty(guidanceName))
            {
                InvalidateTravelContractMarkerCache();
                return;
            }

            bool unchanged = hasCachedTravelContractPixel
                && string.Equals(cachedTravelContractId, match.ContractId ?? string.Empty, StringComparison.Ordinal)
                && string.Equals(cachedTravelContractLocation, guidanceName, StringComparison.Ordinal)
                && cachedTravelContractObjectiveMet == objectiveMet
                && cachedTravelContractAtOrigin == atOrigin
                && cachedTravelMarkerRegion == selectedRegion;
            if (unchanged)
            {
                cachedTravelContractObjectiveMet = objectiveMet;
                cachedTravelContractAtOrigin = atOrigin;
                return;
            }

            DFPosition targetPixel;
            bool resolved = objectiveMet
                ? DynamicQuestDirector.TryGetContractOriginMapPixel(match, out targetPixel)
                : DynamicQuestDirector.TryGetContractTargetMapPixel(match, out targetPixel);
            if (!resolved)
            {
                InvalidateTravelContractMarkerCache();
                return;
            }

            cachedTravelContractId = match.ContractId ?? string.Empty;
            cachedTravelContractTitle = match.Title ?? title;
            cachedTravelContractLocation = guidanceName;
            cachedTravelContractRegionIndex = objectiveMet ? -1 : match.TargetRegionIndex;
            cachedTravelContractPixel = targetPixel;
            hasCachedTravelContractPixel = true;
            cachedTravelContractObjectiveMet = objectiveMet;
            cachedTravelContractAtOrigin = atOrigin;
            cachedTravelContractIsCamp = !objectiveMet && match.VenueKind == ContractVenueKind.WildernessCamp;
            cachedTravelMarkerRegion = selectedRegion;
        }

        void BuildPrecisionReticle()
        {
            // Compact open-center ticks: thin ivory arms + 1px dark shadow so dots stay readable.
            const float arm = 3.5f;
            const float gap = 2.25f;
            const float thick = 1.1f;
            float size = (arm + gap) * 2f;

            gamepadReticle = new Panel
            {
                Position = new Vector2(156, 96),
                Size = new Vector2(size, size),
                BackgroundColor = Color.clear,
                Enabled = false
            };
            gamepadReticle.Outline.Enabled = false;
            NativePanel.Components.Add(gamepadReticle);

            float mid = size * 0.5f;
            const float shadowPad = 0.55f;

            reticleShadowN = MakeReticleArm(
                new Vector2(mid - thick * 0.5f - shadowPad * 0.25f, -shadowPad * 0.25f),
                new Vector2(thick + shadowPad * 0.5f, arm + shadowPad * 0.5f),
                ReticleShadow);
            reticleShadowS = MakeReticleArm(
                new Vector2(mid - thick * 0.5f - shadowPad * 0.25f, mid + gap - shadowPad * 0.25f),
                new Vector2(thick + shadowPad * 0.5f, arm + shadowPad * 0.5f),
                ReticleShadow);
            reticleShadowW = MakeReticleArm(
                new Vector2(-shadowPad * 0.25f, mid - thick * 0.5f - shadowPad * 0.25f),
                new Vector2(arm + shadowPad * 0.5f, thick + shadowPad * 0.5f),
                ReticleShadow);
            reticleShadowE = MakeReticleArm(
                new Vector2(mid + gap - shadowPad * 0.25f, mid - thick * 0.5f - shadowPad * 0.25f),
                new Vector2(arm + shadowPad * 0.5f, thick + shadowPad * 0.5f),
                ReticleShadow);

            reticleArmN = MakeReticleArm(new Vector2(mid - thick * 0.5f, 0f), new Vector2(thick, arm), ReticleIvory);
            reticleArmS = MakeReticleArm(new Vector2(mid - thick * 0.5f, mid + gap), new Vector2(thick, arm), ReticleIvory);
            reticleArmW = MakeReticleArm(new Vector2(0f, mid - thick * 0.5f), new Vector2(arm, thick), ReticleIvory);
            reticleArmE = MakeReticleArm(new Vector2(mid + gap, mid - thick * 0.5f), new Vector2(arm, thick), ReticleIvory);

            gamepadReticle.Components.Add(reticleShadowN);
            gamepadReticle.Components.Add(reticleShadowS);
            gamepadReticle.Components.Add(reticleShadowW);
            gamepadReticle.Components.Add(reticleShadowE);
            gamepadReticle.Components.Add(reticleArmN);
            gamepadReticle.Components.Add(reticleArmS);
            gamepadReticle.Components.Add(reticleArmW);
            gamepadReticle.Components.Add(reticleArmE);
            lastReticleGold = false;
        }

        static Panel MakeReticleArm(Vector2 pos, Vector2 size, Color color)
        {
            return new Panel
            {
                Position = pos,
                Size = size,
                BackgroundColor = color
            };
        }

        void ApplyReticleHoverColor(bool gold)
        {
            if (lastReticleGold == gold && reticleArmN != null)
                return;
            lastReticleGold = gold;
            Color fill = gold ? ReticleGold : ReticleIvory;
            if (reticleArmN != null) reticleArmN.BackgroundColor = fill;
            if (reticleArmS != null) reticleArmS.BackgroundColor = fill;
            if (reticleArmW != null) reticleArmW.BackgroundColor = fill;
            if (reticleArmE != null) reticleArmE.BackgroundColor = fill;
        }

        void UpdateGamepadReticlePosition()
        {
            if (gamepadReticle == null)
                return;
            gamepadReticle.Enabled = gamepadCursorActive && GamepadMapInput.IsActive
                && !ModernWorldMapSidebar.IsExpanded;
            if (!gamepadReticle.Enabled)
            {
                if (reticleHoverLabel != null)
                    reticleHoverLabel.Enabled = false;
                return;
            }

            float half = gamepadReticle.Size.x * 0.5f;
            gamepadReticle.Position = new Vector2(lastMousePos.x - half, lastMousePos.y - half);
        }

        void UpdateReticleHoverLabel(string locationName)
        {
            if (reticleHoverLabel == null)
                return;

            bool show = gamepadCursorActive && GamepadMapInput.IsActive
                && !ModernWorldMapSidebar.IsExpanded
                && !string.IsNullOrEmpty(locationName);
            reticleHoverLabel.Enabled = show;
            // regionLabel and reticleHoverLabel both sit at (0, 2) — only one visible at a time.
            if (regionLabel != null)
                regionLabel.Enabled = !show;
            if (!show)
                return;

            // Full name — never truncate with ellipses. Anchor near reticle, offset away from You.
            reticleHoverLabel.Text = locationName;
            reticleHoverLabel.HorizontalAlignment = HorizontalAlignment.None;
            Vector2 tip = PlaceMarkerLabelAwayFromYou(lastMousePos, 8f, locationName);
            // Prefer above the reticle when near the bottom of the live map viewport.
            float mapBottom = regionPanelOffset + regionTextureOverlayPanelRect.height;
            if (lastMousePos.y > mapBottom - 22f)
                tip.y = Mathf.Max(regionPanelOffset + 2f, lastMousePos.y - 14f);
            reticleHoverLabel.Position = tip;
        }

        /// <summary>
        /// Place a marker tooltip so it does not sit on top of the You diamond/label.
        /// Prefers below the marker; flips above or sideways when that would collide with You.
        /// </summary>
        Vector2 PlaceMarkerLabelAwayFromYou(Vector2 markerPanelPos, float markerSize, string labelText)
        {
            float approxW = string.IsNullOrEmpty(labelText) ? 40f : Mathf.Min(160f, labelText.Length * 4.2f);
            float labelX = markerPanelPos.x - Mathf.Min(10f, approxW * 0.25f);
            float labelY = markerPanelPos.y + markerSize * 0.55f + 1f;

            if (youMarkerDiamond != null && youMarkerDiamond.Enabled)
            {
                Vector2 youCenter = youMarkerDiamond.Position + youMarkerDiamond.Size * 0.5f;
                float youLabelY = youMarkerLabel != null && youMarkerLabel.Enabled
                    ? youMarkerLabel.Position.y
                    : youCenter.y + 6f;
                // If the default below-label would overlap You, flip above the marker.
                bool overlapsYou = Mathf.Abs(markerPanelPos.x - youCenter.x) < 36f
                    && labelY < youLabelY + 12f
                    && labelY + 10f > youCenter.y - 8f;
                if (overlapsYou)
                {
                    labelY = markerPanelPos.y - markerSize * 0.55f - 10f;
                    // Still overlapping horizontally — nudge sideways away from You.
                    if (markerPanelPos.x >= youCenter.x)
                        labelX = markerPanelPos.x + markerSize * 0.5f + 2f;
                    else
                        labelX = markerPanelPos.x - approxW - 2f;
                }
            }

            // Clamp to the live region map viewport so zoom/pan keep the label on the pin.
            float mapLeft = regionTextureOverlayPanelRect.x;
            float mapTop = regionPanelOffset;
            float mapRight = regionTextureOverlayPanelRect.x + regionTextureOverlayPanelRect.width;
            float mapBottom = regionPanelOffset + regionTextureOverlayPanelRect.height;
            float maxLabelX = mapRight - Mathf.Max(24f, approxW);
            if (maxLabelX < mapLeft + 2f)
                maxLabelX = mapLeft + 2f;
            float maxLabelY = mapBottom - 10f;
            if (maxLabelY < mapTop + 2f)
                maxLabelY = mapTop + 2f;
            labelX = Mathf.Clamp(labelX, mapLeft + 2f, maxLabelX);
            labelY = Mathf.Clamp(labelY, mapTop + 2f, maxLabelY);
            return new Vector2(labelX, labelY);
        }

        static string SanitizeMarkerLabel(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;
            text = text.Replace("::", " - ").Replace(": :", " - ");
            while (text.Contains("  -  - "))
                text = text.Replace("  -  - ", " - ");
            return text.Trim();
        }

        string GetLocationNameForSummary(ContentReader.MapSummary summary)
        {
            string name = GetLocationNameInCurrentRegion(summary.MapIndex, true);
            return string.IsNullOrEmpty(name) ? "Location" : name;
        }

        /// <summary>Soft highlight of the province under the continent reticle (no flash cycle).</summary>
        void HighlightHoveredContinentRegion(int region)
        {
            if (RegionSelected || region < 0)
                return;
            if (region == lastHoveredIdentifyRegion && identifyOverlayPanel != null
                && identifyOverlayPanel.BackgroundTexture == identifyTexture)
                return;
            lastHoveredIdentifyRegion = region;

            Array.Clear(identifyPixelBuffer, 0, identifyPixelBuffer.Length);
            if (regionPickerBitmap == null)
                regionPickerBitmap = DaggerfallUI.GetImgBitmap(regionPickerImgName);
            if (regionPickerBitmap == null)
                return;

            int width = regionPickerBitmap.Width;
            int height = regionPickerBitmap.Height;
            int pickerOverlayPanelHeightDifference = height - (int)regionTextureOverlayPanelRect.height - regionPanelOffset + 1;
            Color32 flash = identifyFlashColor;
            Color32 soft = new Color32(flash.r, flash.g, flash.b, 110);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int srcOffset = y * width + x;
                    int dstOffset = ((height - y - pickerOverlayPanelHeightDifference) * width) + x;
                    if (dstOffset < 0 || dstOffset >= identifyPixelBuffer.Length)
                        continue;
                    int sampleRegion = regionPickerBitmap.Data[srcOffset] - 128;
                    if (sampleRegion == region)
                        identifyPixelBuffer[dstOffset] = soft;
                }
            }
            identifyTexture.SetPixels32(identifyPixelBuffer);
            identifyTexture.Apply();
            identifyOverlayPanel.BackgroundTexture = identifyTexture;
            // Keep overlay visible without the harsh flash animator.
            identifying = false;
            identifyState = true;
            identifyOverlayPanel.Enabled = true;
        }

        void EnsureControllerLegend()
        {
            bool show = GamepadMapInput.IsActive
                || (AndroidXboxGamepadAdapter.IsGamepadMode && !AndroidXboxGamepadAdapter.HasRecentTouchActivity);

            if (!show)
            {
                if (controllerLegendBar != null)
                    controllerLegendBar.Enabled = false;
                return;
            }

            if (!controllerLegendAdded)
            {
                controllerLegendBar = new Panel
                {
                    BackgroundColor = ControllerLegendBg,
                    HorizontalAlignment = HorizontalAlignment.None,
                    VerticalAlignment = VerticalAlignment.None,
                    Enabled = false
                };
                controllerLegendAccent = new Panel
                {
                    BackgroundColor = ControllerLegendGold,
                    HorizontalAlignment = HorizontalAlignment.None,
                    VerticalAlignment = VerticalAlignment.None
                };
                controllerLegendBar.Components.Add(controllerLegendAccent);
                controllerLegendLabel = new TextLabel
                {
                    TextColor = ControllerLegendText,
                    ShadowColor = Color.clear,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Middle,
                    Position = Vector2.zero
                };
                controllerLegendBar.Components.Add(controllerLegendLabel);
                ParentPanel.Components.Add(controllerLegendBar);
                controllerLegendAdded = true;
            }
        }

        /// <summary>
        /// Full-width solid opaque legend in the bottom letterbox band (PR #62 style).
        /// Only shown when gamepad mode is active and letterboxBelow &gt;= 18.
        /// </summary>
        void ApplyControllerLegendLayout()
        {
            if (controllerLegendBar == null || controllerLegendLabel == null || ParentPanel == null)
                return;

            bool gamepad = GamepadMapInput.IsActive
                || (AndroidXboxGamepadAdapter.IsGamepadMode && !AndroidXboxGamepadAdapter.HasRecentTouchActivity);
            if (!gamepad)
            {
                controllerLegendBar.Enabled = false;
                return;
            }

            float letterboxBelow = 0f;
            Rect parentR = ParentPanel.Rectangle;
            Rect nativeR = parentR;
            if (NativePanel != null)
            {
                _ = NativePanel.Rectangle;
                nativeR = NativePanel.Rectangle;
                letterboxBelow = Mathf.Max(0f, parentR.yMax - nativeR.yMax);
            }

            const float minBottomLetterbox = 18f;
            if (letterboxBelow < minBottomLetterbox)
            {
                controllerLegendBar.Enabled = false;
                return;
            }

            Vector2 nativeScale = Vector2.one;
            if (NativePanel != null)
                nativeScale = NativePanel.LocalScale;
            if (nativeScale.x < 1.05f || nativeScale.y < 1.05f)
            {
                float pw = ParentPanel.Size.x;
                float ph = ParentPanel.Size.y;
                if (pw > 1f && ph > 1f)
                {
                    float scale = pw > ph ? ph / 200f : pw / 320f;
                    if (320f * scale > pw)
                        scale = pw / 320f;
                    if (scale >= 1.05f)
                        nativeScale = new Vector2(scale, scale);
                }
            }

            float parentW = ParentPanel.Size.x;
            if (parentW < 8f)
                parentW = parentR.width;

            float barY = nativeR.yMax - parentR.yMin;
            float barH = letterboxBelow;
            float sx = Mathf.Max(1f, nativeScale.x);
            // Thin gold divider along the TOP edge of the opaque letterbox legend.
            const float accentH = 2f;

            controllerLegendBar.Enabled = true;
            controllerLegendBar.BackgroundColor = ControllerLegendBg;
            controllerLegendBar.HorizontalAlignment = HorizontalAlignment.None;
            controllerLegendBar.VerticalAlignment = VerticalAlignment.None;
            controllerLegendBar.Position = new Vector2(0f, barY);
            controllerLegendBar.Size = new Vector2(parentW, barH);

            if (controllerLegendAccent != null)
            {
                controllerLegendAccent.Position = new Vector2(0f, 0f);
                controllerLegendAccent.Size = new Vector2(parentW, accentH);
                controllerLegendAccent.BackgroundColor = ControllerLegendGold;
            }

            string promptText = ModernWorldMapSidebar.GetControllerPromptText(RegionSelected);
            float maxScaleForHeight = Mathf.Max(1.0f, ((barH - accentH) * 0.42f) / 7f);
            float textScale = Mathf.Clamp(0.62f * sx, 1.0f, Mathf.Min(4.2f, maxScaleForHeight));

            controllerLegendLabel.TextColor = ControllerLegendText;
            controllerLegendLabel.TextScale = textScale;
            controllerLegendLabel.Text = promptText;

            float maxW = Mathf.Max(8f, parentW - 24f);
            float textW = controllerLegendLabel.TextWidth > 0
                ? controllerLegendLabel.TextWidth
                : promptText.Length * 5.5f * textScale;
            if (textW > maxW && textW > 0.01f)
            {
                textScale *= maxW / textW;
                controllerLegendLabel.TextScale = textScale;
                controllerLegendLabel.Text = promptText;
            }

            controllerLegendLabel.HorizontalAlignment = HorizontalAlignment.Center;
            controllerLegendLabel.VerticalAlignment = VerticalAlignment.Middle;
            controllerLegendLabel.Position = new Vector2(0f, accentH * 0.5f);
        }

        protected virtual void CycleGamepadRegionFocus(int delta)
        {
            int count = DaggerfallUnity.Instance.ContentReader.MapFileReader.RegionCount;
            if (count <= 0)
                return;

            if (gamepadRegionFocus < 0)
                gamepadRegionFocus = GetPlayerRegion();

            for (int i = 0; i < count; i++)
            {
                gamepadRegionFocus = (gamepadRegionFocus + delta + count) % count;
                string name = GetRegionName(gamepadRegionFocus);
                if (!string.IsNullOrEmpty(name))
                    break;
            }

            mouseOverRegion = gamepadRegionFocus;
            UpdateRegionLabel();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        protected virtual void RebuildGamepadLocationList()
        {
            gamepadLocationList.Clear();
            gamepadLocationFocus = -1;
            if (!RegionSelected || currentDFRegion.LocationCount < 1)
                return;

            for (int i = 0; i < currentDFRegion.MapTable.Length; i++)
            {
                DFRegion.RegionMapTable info = currentDFRegion.MapTable[i];
                if (GetPixelColorIndex(info.LocationType) == -1)
                    continue;

                DFPosition pos = MapsFile.LongitudeLatitudeToMapPixel((int)info.Longitude, (int)info.Latitude);
                ContentReader.MapSummary summary;
                if (!DaggerfallUnity.ContentReader.HasLocation(pos.X, pos.Y, out summary))
                    continue;
                if (!checkLocationDiscovered(summary))
                    continue;

                gamepadLocationList.Add(summary);
            }
        }

        protected virtual void FocusGamepadLocation(int index)
        {
            if (index < 0 || index >= gamepadLocationList.Count)
                return;

            gamepadLocationFocus = index;
            locationSummary = gamepadLocationList[index];
            locationSelected = true;
            mouseOverRegion = selectedRegion;

            DFPosition pos = MapsFile.GetPixelFromPixelID(locationSummary.ID);
            CenterZoomOnWorldPixel(pos, selectedRegion);
            StartIdentify();
            UpdateIdentifyTextureForPosition(pos, selectedRegion);
            UpdateRegionLabel();
        }

        /// <summary>
        /// Focus on Me — open the player's region and center/zoom on their travel position.
        /// </summary>
        public void FocusOnPlayer()
        {
            int region = GetPlayerRegion();
            if (region < 0)
                return;

            if (!RegionSelected || selectedRegion != region)
                OpenRegionPanel(region);

            DFPosition pos = TravelTimeCalculator.GetPlayerTravelPosition();
            CenterZoomOnWorldPixel(pos, region);
            StartIdentify();
            UpdateIdentifyTextureForPosition(pos, region);
            UpdateRegionLabel();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        void CenterZoomOnWorldPixel(DFPosition pos, int region)
        {
            if (selectedRegionMapNames == null || selectedRegionMapNames.Length == 0 || mapIndex < 0
                || mapIndex >= selectedRegionMapNames.Length)
                return;

            string mapName = selectedRegionMapNames[mapIndex];
            if (!offsetLookup.ContainsKey(mapName))
                return;

            Vector2 origin = offsetLookup[mapName];
            float scale = GetRegionMapScale(region);
            int yAdjust = (region == betonyIndex) ? -477 : 0;
            int scaledX = (int)((pos.X - origin.x) * scale);
            int scaledY = (int)((pos.Y - origin.y) * scale) + regionPanelOffset + yAdjust;
            zoomPosition = new Vector2(scaledX, scaledY);
            gamepadCursorMapPos = zoomPosition;
            hasGamepadCursorMapPos = true;
            zoom = true;
            zoomedAimOffset = Vector2.zero;
            // Always pull in to a clear close-up. zoomfactor defaults to 2, so the old
            // `if (zoomfactor < 2)` branch never fired and Focus on Me stayed zoomed out.
            smoothZoomFactor = Mathf.Max(smoothZoomFactor, 4f);
            zoomfactor = Mathf.Max(zoomfactor, 4);
            SyncZoomCameraToCursorMapPos();
            ZoomMapTextures();
            ApplyGamepadCursorPanelFromMapPos();
        }

        protected virtual void CycleGamepadFilter(int delta)
        {
            // 0=dungeons, 1=temples, 2=homes, 3=towns
            gamepadFilterCycle = (gamepadFilterCycle + delta + 4) % 4;
            BaseScreenComponent sender = dungeonsFilterButton;
            switch (gamepadFilterCycle)
            {
                case 0: sender = dungeonsFilterButton; break;
                case 1: sender = templesFilterButton; break;
                case 2: sender = homesFilterButton; break;
                case 3: sender = townsFilterButton; break;
            }
            FilterButtonClickHandler(sender, Vector2.zero);
            RebuildGamepadLocationList();
            if (gamepadLocationList.Count > 0)
                FocusGamepadLocation(0);
            DaggerfallUI.AddHUDText(string.Format("Filter toggled: {0}", sender.Name.Replace("FilterButton", "")));
        }

        /// <summary>
        /// Handles click events for the filter buttons in the region view
        /// </summary>
        protected virtual void FilterButtonClickHandler(BaseScreenComponent sender, Vector2 position)
        {
            if (sender.Name == "dungeonsFilterButton")
            {
                filterDungeons = !filterDungeons;
            }
            else if (sender.Name == "templesFilterButton")
            {
                filterTemples = !filterTemples;
            }
            else if (sender.Name == "homesFilterButton")
            {
                filterHomes = !filterHomes;
            }
            else if (sender.Name == "townsFilterButton")
            {
                filterTowns = !filterTowns;
            }
            else
            {
                return;
            }

            if (filterDungeons)
                dungeonsFilterButton.BackgroundTexture = dungeonFilterButtonDisabled;
            else
                dungeonsFilterButton.BackgroundTexture = dungeonFilterButtonEnabled;
            if (filterTemples)
                templesFilterButton.BackgroundTexture = templesFilterButtonDisabled;
            else
                templesFilterButton.BackgroundTexture = templesFilterButtonEnabled;
            if (filterHomes)
                homesFilterButton.BackgroundTexture = homesFilterButtonDisabled;
            else
                homesFilterButton.BackgroundTexture = homesFilterButtonEnabled;
            if (filterTowns)
                townsFilterButton.BackgroundTexture = townsFilterButtonDisabled;
            else
                townsFilterButton.BackgroundTexture = townsFilterButtonEnabled;

            UpdateMapLocationDotsTexture();
            RefreshModernFilterBar();
        }

        #endregion

        #region Private Methods

        // Set selected region and open region panel
        protected virtual void OpenRegionPanel(int region)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            string[] mapNames = GetRegionMapNames(region);
            if (mapNames == null || mapNames.Length == 0)
                return;

            mapIndex = 0;
            selectedRegion = region;
            selectedRegionMapNames = mapNames;
            regionTextureOverlayPanel.Enabled = true;
            if (DaggerfallUnity.Settings.TravelMapLocationsOutline)
                for (int i = 0; i < outlineDisplacements.Length; i++)
                    regionLocationDotsOutlinesOverlayPanel[i].Enabled = true;
            regionLocationDotsOverlayPanel.Enabled = true;
            findButton.Enabled = false; // modern Find pill owns touch Find
            findingLocation = false;
            currentDFRegion = DaggerfallUnity.ContentReader.MapFileReader.GetRegion(region);
            currentDFRegionIndex = region;
            lastQueryLocationIndex = -1;
            SetupArrowButtons();
            UpdateMapTextures();
            UpdateBorder();
            StartIdentify();
            UpdateCrosshair();
            RefreshModernFilterBar();
        }

        // Close region panel and reset values
        protected virtual void CloseRegionPanel()
        {
            selectedRegion = -1;
            mouseOverRegion = -1;
            locationSelected = false;
            ClearCampPixelSelection();
            ClearFocusCampPixel();
            mapIndex = 0;
            lastHoveredIdentifyRegion = -1;
            GamepadMapInput.ResetCycleRepeat();
            regionTextureOverlayPanel.Enabled = false;
            if (DaggerfallUnity.Settings.TravelMapLocationsOutline)
                for (int i = 0; i < outlineDisplacements.Length; i++)
                    regionLocationDotsOutlinesOverlayPanel[i].Enabled = false;
            regionLocationDotsOverlayPanel.Enabled = false;
            horizontalArrowButton.Enabled = false;
            verticalArrowButton.Enabled = false;
            findButton.Enabled = false;
            zoom = false;
            smoothZoomFactor = 1f;
            zoomedAimOffset = Vector2.zero;
            ClearRegionIdentifyTarget();
            if (reticleHoverLabel != null)
                reticleHoverLabel.Enabled = false;
            ZoomMapTextures();
            StartIdentify();
            UpdateIdentifyTextureForPlayerRegion();
            RefreshModernFilterBar();
        }

        // Check if location with MapSummary summary is already discovered
        protected virtual bool checkLocationDiscovered(ContentReader.MapSummary summary)
        {
            // Check location MapTableData.Discovered flag in world replacement data then cached MAPS.BSA data
            bool discovered = false;
            DFLocation location;
            if (WorldDataReplacement.GetDFLocationReplacementData(summary.RegionIndex, summary.MapIndex, out location))
                discovered = location.MapTableData.Discovered;
            else
                discovered = summary.Discovered;

            return GameManager.Instance.PlayerGPS.HasDiscoveredLocation(summary.ID) || discovered || revealUndiscoveredLocations == true;
        }

        // Check if place is discovered, so it can be found on map.
        public bool CanFindPlace(string regionName, string name)
        {
            DFLocation location;
            if (DaggerfallUnity.Instance.ContentReader.GetLocation(regionName, name, out location))
            {
                DFPosition mapPixel = MapsFile.LongitudeLatitudeToMapPixel(location.MapTableData.Longitude, location.MapTableData.Latitude);
                ContentReader.MapSummary summary;
                if (DaggerfallUnity.Instance.ContentReader.HasLocation(mapPixel.X, mapPixel.Y, out summary))
                    return checkLocationDiscovered(summary);
            }
            return false;
        }

        protected Vector2 GetCoordinates()
        {
            string mapName = selectedRegionMapNames[mapIndex];
            Vector2 origin = offsetLookup[mapName];

            Vector2 results = Vector2.zero;
            // Gamepad drives lastMousePos; mouse uses panel ScaledMousePosition.
            Vector2 pos;
            if (gamepadCursorActive && GamepadMapInput.IsActive)
                pos = new Vector2(lastMousePos.x, lastMousePos.y - regionPanelOffset);
            else
                pos = regionTextureOverlayPanel.ScaledMousePosition;

            float z = zoom ? Mathf.Max(1.0f, smoothZoomFactor) : 1f;
            if (zoom)
            {
                // Exact inverse of ZoomMapTextures float crop (BackgroundCroppedRect, Unity bottom-Y).
                // Use live ComputeZoomCrop so hit-tests track the same rect as the texture.
                float width = regionTextureOverlayPanelRect.width;
                float heightF = regionTextureOverlayPanelRect.height;
                float liveZ, startX, startY, cropW, cropH;
                ComputeZoomCrop(width, heightF, out liveZ, out startX, out startY, out cropW, out cropH);
                z = liveZ;
                results.x = (int)Math.Floor(pos.x / z + startX + origin.x);
                results.y = (int)Math.Floor(origin.y + heightF - startY - heightF / z + pos.y / z);
            }
            else
            {
                results.x = (int)Math.Floor(origin.x + pos.x);
                results.y = (int)Math.Floor(origin.y + pos.y);
            }

            return results;
        }


        // Check if player mouse over valid location while region selected & not finding location
        protected virtual void UpdateMouseOverLocation()
        {
            if (RegionSelected == false || FindingLocation || uiManager.TopWindow != this)
                return;

            locationSelected = false;
            ClearCampPixelSelection();
            mouseOverRegion = selectedRegion;

            if (lastMousePos.x < 0 ||
                lastMousePos.x > regionTextureOverlayPanelRect.width ||
                lastMousePos.y < regionPanelOffset ||
                lastMousePos.y > regionTextureOverlayPanel.Size.y + regionPanelOffset)
            {
                // Keep durable GotoMapPixel / tracked camp focus even when the reticle
                // drifts off the panel — otherwise A snaps to a nearby dungeon
                // (e.g. Privateer's Hold) instead of the open-camp wilderness pixel.
                RestoreDurableCampFocusIfNeeded();
                return;
            }

            float scale = GetRegionMapScale(selectedRegion);
            Vector2 coordinates = GetCoordinates();

            // Prefer Open Camp contract markers over nearby dungeon dots so A never
            // accidentally fast-travels to an unrelated site under the camp reticle.
            if (TrySelectCampUnderCursor(coordinates, scale))
                return;

            // Slightly forgiving gamepad hit radius so stick selection feels responsive.
            int dotSizeOffset = (gamepadCursorActive || GamepadMapInput.IsActive) ? 3 : 0;
            for(int xOffset = -dotSizeOffset; xOffset <= dotSizeOffset; ++xOffset){
                for (int yOffset = -dotSizeOffset; yOffset <= dotSizeOffset; ++yOffset){

                    int x = (int)((coordinates.x + xOffset) / scale);
                    int y = (int)((coordinates.y + yOffset) / scale);

                    if (selectedRegion == betonyIndex)      // Manually correct Betony offset
                    {
                        x += 60;
                        y += 212;
                    }

                    if (selectedRegion == 61)               // Fix for Cybiades zoom-in map. Map is more zoomed in than for other regions but the pixel coordinates are not scaled to match.
                                                            // The upper right corner of Cybiades (about x=440 y=340) is the same for both Cybiades's zoomed-in map and Sentinel's less zoomed in map,
                                                            // so that is being used as the base for this fix.
                    {
                        int xDiff = x - 440;
                        int yDiff = y - 340;
                        xDiff /= 4;
                        yDiff /= 4;
                        x = 440 + xDiff;
                        y = 340 + yDiff;
                    }

                    int sampleRegion = DaggerfallUnity.Instance.ContentReader.MapFileReader.GetPoliticIndex(x, y) - 128;

                    if (sampleRegion != selectedRegion && sampleRegion >= 0 && sampleRegion < DaggerfallUnity.Instance.ContentReader.MapFileReader.RegionCount)
                    {
                        mouseOverRegion = sampleRegion;
                        return;
                    }

                    if (DaggerfallUnity.ContentReader.HasLocation(x, y) && !FindingLocation)
                    {
                        DaggerfallUnity.ContentReader.HasLocation(x, y, out locationSummary);

                        if (locationSummary.MapIndex < 0 || locationSummary.MapIndex >= currentDFRegion.MapNames.Length)
                            continue;
                        else
                        {
                            int index = GetPixelColorIndex(locationSummary.LocationType);
                            if (index == -1)
                                continue;

                            // Only make location selectable if it is already discovered
                            if (!checkLocationDiscovered(locationSummary))
                                continue;

                            locationSelected = true;
                        }
                    }
                }
            }

            // No dungeon/town under the reticle — fall back to durable open-camp focus so
            // confirming travel never silently switches to Privateer's Hold / nearest dungeon.
            if (!locationSelected)
                RestoreDurableCampFocusIfNeeded();
        }

        /// <summary>
        /// Re-select the GotoMapPixel / tracked open-camp destination when the cursor is not
        /// over another discovered location. Prevents UpdateMouseOverLocation from wiping the
        /// camp selection every frame and routing A to a nearby dungeon start marker.
        /// </summary>
        void RestoreDurableCampFocusIfNeeded()
        {
            if (campPixelSelected || locationSelected)
                return;

            DFPosition campPixel;
            string label;
            if (!TryGetSelectableCampPixel(out campPixel, out label))
                return;

            SelectCampPixelDestination(campPixel, label);
        }

        /// <summary>
        /// If the reticle sits on a focused/tracked WildernessCamp pixel, select that camp for travel.
        /// </summary>
        bool TrySelectCampUnderCursor(Vector2 coordinates, float scale)
        {
            DFPosition campPixel;
            string label;
            if (!TryGetSelectableCampPixel(out campPixel, out label))
                return false;

            int x = (int)(coordinates.x / scale);
            int y = (int)(coordinates.y / scale);
            if (selectedRegion == betonyIndex)
            {
                x += 60;
                y += 212;
            }
            if (selectedRegion == 61)
            {
                int xDiff = (x - 440) / 4;
                int yDiff = (y - 340) / 4;
                x = 440 + xDiff;
                y = 340 + yDiff;
            }

            int hit = (gamepadCursorActive || GamepadMapInput.IsActive) ? 4 : 2;
            if (Mathf.Abs(x - campPixel.X) > hit || Mathf.Abs(y - campPixel.Y) > hit)
                return false;

            SelectCampPixelDestination(campPixel, label);
            return true;
        }

        bool TryGetSelectableCampPixel(out DFPosition campPixel, out string label)
        {
            campPixel = new DFPosition(0, 0);
            label = string.Empty;

            // Prefer the durable GotoMapPixel focus (works even before pin cache warms).
            if (hasFocusCampPixel)
            {
                campPixel = focusCampPixel;
                label = !string.IsNullOrEmpty(focusCampLabel) ? focusCampLabel : "Open Camp";
                return true;
            }

            EnsureTravelContractMarkerCache();
            if (!hasCachedTravelContractPixel || !cachedTravelContractIsCamp)
                return false;

            campPixel = cachedTravelContractPixel;
            label = !string.IsNullOrEmpty(cachedTravelContractLocation)
                ? cachedTravelContractLocation
                : (!string.IsNullOrEmpty(cachedTravelContractTitle) ? cachedTravelContractTitle : "Open Camp");
            return true;
        }

        // Check if mouse over a region
        protected virtual void UpdateMouseOverRegion()
        {
            mouseOverRegion = -1;

            int x = 0;
            int y = 0;

            if (zoom)
            {
                var zoomCoords = GetCoordinates();
                x = (int)zoomCoords.x;
                y = (int)zoomCoords.y;
            }
            else
            {
                x = (int)lastMousePos.x;
                y = (int)lastMousePos.y;
            }

            // Get offset into region picker bitmap
            int offset = y * regionPickerBitmap.Width + x;
            if (offset < 0 || offset >= regionPickerBitmap.Data.Length)
                return;

            // Get region from bitmap, if any
            int region = regionPickerBitmap.Data[offset] - 128;
            if (region < 0 || region >= DaggerfallUnity.Instance.ContentReader.MapFileReader.RegionCount)
                return;

            // Store valid region
            mouseOverRegion = region;
        }

        // Updates the text label at top of screen
        protected virtual void UpdateRegionLabel()
        {
            if (regionLabel == null)
                return;

            // Text always refreshes; visibility is owned by UpdateReticleHoverLabel so the two
            // centered (0, 2) headers never draw on top of each other.
            if (RegionSelected == false)
                regionLabel.Text = GetRegionName(mouseOverRegion);
            else if (campPixelSelected)
            {
                regionLabel.Text = string.Format("{0} : {1} (Open Camp)",
                    GetRegionName(mouseOverRegion), selectedCampLabel);
            }
            else if (locationSelected)
            {
                string locName = GetLocationNameInCurrentRegion(locationSummary.MapIndex, true);
                string typeLabel = FormatTravelLocationType(locationSummary.LocationType);
                if (!string.IsNullOrEmpty(typeLabel))
                    regionLabel.Text = string.Format("{0} : {1} ({2})", GetRegionName(mouseOverRegion), locName, typeLabel);
                else
                    regionLabel.Text = string.Format("{0} : {1}", GetRegionName(mouseOverRegion), locName);
            }
            else if (MouseOverOtherRegion)
                regionLabel.Text = string.Format(TextManager.Instance.GetLocalizedText("switchToRegion"), GetRegionName(mouseOverRegion));
            else
                regionLabel.Text = GetRegionName(mouseOverRegion);
        }

        static string FormatTravelLocationType(DFRegion.LocationTypes type)
        {
            switch (type)
            {
                case DFRegion.LocationTypes.TownCity: return "City";
                case DFRegion.LocationTypes.TownHamlet: return "Town";
                case DFRegion.LocationTypes.TownVillage: return "Village";
                case DFRegion.LocationTypes.DungeonLabyrinth:
                case DFRegion.LocationTypes.DungeonKeep:
                case DFRegion.LocationTypes.DungeonRuin: return "Dungeon";
                case DFRegion.LocationTypes.Graveyard: return "Graveyard";
                case DFRegion.LocationTypes.Coven: return "Coven";
                case DFRegion.LocationTypes.HomeFarms:
                case DFRegion.LocationTypes.HomeWealthy:
                case DFRegion.LocationTypes.HomePoor: return "Home";
                case DFRegion.LocationTypes.HomeYourShips: return "Ship";
                case DFRegion.LocationTypes.ReligionTemple: return "Temple";
                case DFRegion.LocationTypes.ReligionCult: return "Cult";
                case DFRegion.LocationTypes.Tavern: return "Tavern";
                default: return string.Empty;
            }
        }

        // Closes windows based on context
        public void CloseTravelWindows(bool forceClose = false)
        {
            if (RegionSelected == false || forceClose)
                CloseWindow();
            else
                CloseRegionPanel();
        }

        // Updates search button toggle state based on current flags
        protected virtual void UpdateSearchButtons()
        {
            // Dungeons
            if (!filterDungeons)
                dungeonsFilterButton.BackgroundTexture = dungeonFilterButtonEnabled;
            else
                dungeonsFilterButton.BackgroundTexture = dungeonFilterButtonDisabled;

            // Temples
            if (!filterTemples)
                templesFilterButton.BackgroundTexture = templesFilterButtonEnabled;
            else
                templesFilterButton.BackgroundTexture = templesFilterButtonDisabled;

            // Homes
            if (!filterHomes)
                homesFilterButton.BackgroundTexture = homesFilterButtonEnabled;
            else
                homesFilterButton.BackgroundTexture = homesFilterButtonDisabled;

            // Towns
            if (!filterTowns)
                townsFilterButton.BackgroundTexture = townsFilterButtonEnabled;
            else
                townsFilterButton.BackgroundTexture = townsFilterButtonDisabled;

            RefreshModernFilterBar();
        }

        public TravelMapSaveData GetTravelMapSaveData()
        {
            TravelMapSaveData data = new TravelMapSaveData();
            data.filterDungeons = filterDungeons;
            data.filterHomes = filterHomes;
            data.filterTemples = filterTemples;
            data.filterTowns = filterTowns;

            if (popUp != null)
            {
                data.sleepInn = popUp.SleepModeInn;
                data.speedCautious = popUp.SpeedCautious;
                data.travelShip = popUp.TravelShip;
            }

            return data;
        }

        public void SetTravelMapFromSaveData(TravelMapSaveData data)
        {
            // If doesn't have save data, use defaults
            if (data == null)
                data = new TravelMapSaveData();

            filterDungeons = data.filterDungeons;
            filterHomes = data.filterHomes;
            filterTemples = data.filterTemples;
            filterTowns = data.filterTowns;

            if (popUp == null)
            {
                popUp = (DaggerfallTravelPopUp)UIWindowFactory.GetInstanceWithArgs(UIWindowType.TravelPopUp, new object[] { uiManager, this, this });
            }

            popUp.SleepModeInn = data.sleepInn;
            popUp.SpeedCautious = data.speedCautious;
            popUp.TravelShip = data.travelShip;

            UpdateSearchButtons();
        }
        #endregion

        #region Helper Methods

        // Get index to locationPixelColor array or -1 if invalid or filtered
        protected virtual int GetPixelColorIndex(DFRegion.LocationTypes locationType)
        {
            int index = -1;
            switch (locationType)
            {
                case DFRegion.LocationTypes.DungeonLabyrinth:
                    index = 0;
                    break;
                case DFRegion.LocationTypes.DungeonKeep:
                    index = 1;
                    break;
                case DFRegion.LocationTypes.DungeonRuin:
                    index = 2;
                    break;
                case DFRegion.LocationTypes.Graveyard:
                    index = 3;
                    break;
                case DFRegion.LocationTypes.Coven:
                    index = 4;
                    break;
                case DFRegion.LocationTypes.HomeFarms:
                    index = 5;
                    break;
                case DFRegion.LocationTypes.HomeWealthy:
                    index = 6;
                    break;
                case DFRegion.LocationTypes.HomePoor:
                    index = 7;
                    break;
                case DFRegion.LocationTypes.HomeYourShips:
                    break;
                case DFRegion.LocationTypes.ReligionTemple:
                    index = 8;
                    break;
                case DFRegion.LocationTypes.ReligionCult:
                    index = 9;
                    break;
                case DFRegion.LocationTypes.Tavern:
                    index = 10;
                    break;
                case DFRegion.LocationTypes.TownCity:
                    index = 11;
                    break;
                case DFRegion.LocationTypes.TownHamlet:
                    index = 12;
                    break;
                case DFRegion.LocationTypes.TownVillage:
                    index = 13;
                    break;
                default:
                    break;
            }
            if (index < 0)
                return index;
            else if (index < 5 && filterDungeons)
                index = -1;
            else if (index > 4 && index < 8 && filterHomes)
                index = -1;
            else if (index > 7 && index < 10 && filterTemples)
                index = -1;
            else if (index > 9 && index < 14 && filterTowns)
                index = -1;
            return index;
        }

        // Handles events from Find Location pop-up.
        protected virtual void HandleLocationFindEvent(DaggerfallInputMessageBox inputMessageBox, string locationName)
        {
            List<DistanceMatch> matching;
            if (FindLocation(locationName, out matching))
            {
                if (matching.Count == 1)
                { //place flashing crosshair over location
                    locationSelected = true;
                    findingLocation = true;
                    DFPosition pos = MapsFile.GetPixelFromPixelID(locationSummary.ID);
                    CenterZoomOnWorldPixel(pos, selectedRegion >= 0 ? selectedRegion : locationSummary.RegionIndex);
                    StartIdentify();
                    UpdateCrosshair();
                }
                else
                {
                    ShowLocationPicker(matching.ConvertAll(match => match.text).ToArray(), false);
                }
            }
            else
            {
                TextFile.Token[] textTokens = DaggerfallUnity.Instance.TextProvider.GetRSCTokens(13);
                DaggerfallMessageBox messageBox = new DaggerfallMessageBox(uiManager, this);
                messageBox.SetTextTokens(textTokens);
                messageBox.ClickAnywhereToClose = true;
                uiManager.PushWindow(messageBox);
                return;
            }
        }

        /// <summary>
        /// Browse/focus a named location by exact mapId (or exact name) — NEVER fuzzy FindLocation,
        /// NEVER open <see cref="DaggerfallListPickerWindow"/>, NEVER set findingLocation
        /// (so StopIdentify cannot CreateConfirmationPopUp / CreatePopUpWindow).
        /// Pans via <see cref="CenterZoomOnWorldPixel"/> and draws the identify reticle.
        /// </summary>
        void FocusLocationBrowse(int mapId, string locationName, int regionIndex)
        {
            findingLocation = false;
            ClearCampPixelSelection();

            ContentReader.MapSummary summary;
            DFPosition pos = new DFPosition(0, 0);
            bool resolved = false;

            // Prefer exact mapId → pixel (works for undiscovered / quest sites the drawer already knows).
            if (mapId != 0)
            {
                pos = MapsFile.GetPixelFromPixelID(mapId & 0x000fffff);
                if (DaggerfallUnity.ContentReader.HasLocation(pos.X, pos.Y, out summary))
                {
                    locationSummary = summary;
                    resolved = true;
                }
            }

            // Exact localized/canonical name in the open region (no fuzzy multi-match picker).
            if (!resolved && !string.IsNullOrEmpty(locationName) && RegionSelected)
            {
                string[] names = GetCurrentRegionLocalizedMapNames();
                for (int i = 0; i < names.Length; i++)
                {
                    if (!string.Equals(names[i], locationName, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (!localizedMapNameLookup.ContainsKey(names[i]))
                        continue;
                    int index = localizedMapNameLookup[names[i]];
                    DFRegion.RegionMapTable locationInfo = currentDFRegion.MapTable[index];
                    pos = MapsFile.LongitudeLatitudeToMapPixel((int)locationInfo.Longitude, (int)locationInfo.Latitude);
                    if (DaggerfallUnity.ContentReader.HasLocation(pos.X, pos.Y, out summary))
                    {
                        locationSummary = summary;
                        resolved = true;
                    }
                    break;
                }
            }

            if (!resolved)
            {
                // Still pan to mapId pixel when known so the drawer always moves the map.
                if (mapId != 0)
                {
                    pos = MapsFile.GetPixelFromPixelID(mapId & 0x000fffff);
                    int region = regionIndex >= 0 ? regionIndex : selectedRegion;
                    CenterZoomOnWorldPixel(pos, region);
                    StartIdentify();
                    UpdateIdentifyTextureForPosition(pos, region);
                }
                return;
            }

            locationSelected = true;
            findingLocation = false; // browse: flash highlight only — no auto travel confirm
            int focusRegion = regionIndex >= 0 ? regionIndex : locationSummary.RegionIndex;
            if (selectedRegion != focusRegion && focusRegion >= 0)
            {
                mouseOverRegion = focusRegion;
                OpenRegionPanel(focusRegion);
            }
            pos = MapsFile.GetPixelFromPixelID(locationSummary.ID);
            CenterZoomOnWorldPixel(pos, selectedRegion >= 0 ? selectedRegion : focusRegion);
            StartIdentify();
            UpdateIdentifyTextureForPosition(pos, selectedRegion >= 0 ? selectedRegion : focusRegion);
            UpdateRegionLabel();
        }

        // Get localized names of all locations in current region with fallback to canonical name
        // Builds a new name lookup dictionary for this region on every call used to complete search
        protected string[] GetCurrentRegionLocalizedMapNames()
        {
            localizedMapNameLookup.Clear();
            List<string> localizedNames = new List<string>(currentDFRegion.MapNames.Length);
            for (int l = 0; l < currentDFRegion.MapNames.Length; l++)
            {
                // Handle duplicate names in same way as Region.MapNameLookup
                string name = TextManager.Instance.GetLocalizedLocationName(currentDFRegion.MapTable[l].MapId, currentDFRegion.MapNames[l]);
                if (!localizedNames.Contains(name))
                {
                    localizedNames.Add(name);
                    localizedMapNameLookup.Add(name, l);
                }
            }
            return localizedNames.ToArray();
        }

        // Find location by name
        protected virtual bool FindLocation(string name, out List<DistanceMatch> matching)
        {
            matching = new List<DistanceMatch>();
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            if (distanceRegionName != currentDFRegion.Name)
            {
                distanceRegionName = currentDFRegion.Name;
                distance = DaggerfallDistance.GetDistance();
                distance.SetDictionary(GetCurrentRegionLocalizedMapNames());
            }

            DistanceMatch[] bestMatches = distance.FindBestMatches(name, maxMatchingResults);

            // Check if selected locations actually exist/are visible
            MatchesCutOff cutoff = null;
            ContentReader.MapSummary findLocationSummary;

            foreach (DistanceMatch match in bestMatches)
            {
                // Must have called GetCurrentRegionLocalizedMapNames() prior to this point
                if (!localizedMapNameLookup.ContainsKey(match.text))
                {
                    Debug.LogWarningFormat("Error: location name '{0}' key not found in localizedMapNameLookup dictionary for this region.", match.text);
                    continue;
                }
                int index = localizedMapNameLookup[match.text];
                DFRegion.RegionMapTable locationInfo = currentDFRegion.MapTable[index];
                DFPosition pos = MapsFile.LongitudeLatitudeToMapPixel((int)locationInfo.Longitude, (int)locationInfo.Latitude);
                if (DaggerfallUnity.ContentReader.HasLocation(pos.X, pos.Y, out findLocationSummary))
                {
                    // only make location searchable if it is already discovered
                    if (!checkLocationDiscovered(findLocationSummary))
                        continue;

                    if (cutoff == null)
                    {
                        cutoff = new MatchesCutOff(match.relevance);

                        // Set locationSummary to first result's MapSummary in case we skip the location list picker step
                        locationSummary = findLocationSummary;
                    }
                    else
                    {
                        if (!cutoff.Keep(match.relevance))
                            break;
                    }
                    matching.Add(match);
                }
            }

            return matching.Count > 0;
        }

        private class MatchesCutOff
        {
            private readonly float threshold;

            public MatchesCutOff(float bestRelevance)
            {
                // If perfect match exists, return all perfect matches only
                // Normally there should be only one perfect match, but if string canonization generates collisions that's no longer guaranteed
                threshold = bestRelevance == 1f ? 1f : bestRelevance * 0.5f;
            }

            public bool Keep(float relevance)
            {
                return relevance >= threshold;
            }
        }

        // Creates a ListPickerWindow with a list of locations from current region
        // Locations displayed will be filtered out depending on the dungeon / town / temple / home button settings
        private void ShowLocationPicker(string[] locations, bool applyFilters)
        {
            // Avoid stacking a second picker / confirmation over an already-open popup.
            if (uiManager != null && uiManager.TopWindow != this)
                return;

            DaggerfallListPickerWindow locationPicker = new DaggerfallListPickerWindow(uiManager, this);
            locationPicker.OnItemPicked += HandleLocationPickEvent;
            locationPicker.ListBox.MaxCharacters = 29;

            for (int i = 0; i < locations.Length; i++)
            {
                if (applyFilters)
                {
                    // Must have called GetCurrentRegionLocalizedMapNames() prior to this point
                    int index = localizedMapNameLookup[locations[i]];
                    if (GetPixelColorIndex(currentDFRegion.MapTable[index].LocationType) == -1)
                        continue;
                }
                locationPicker.ListBox.AddItem(locations[i]);
            }

            uiManager.PushWindow(locationPicker);
        }

        public void HandleLocationPickEvent(int index, string locationName)
        {
            if (!RegionSelected || currentDFRegion.LocationCount < 1)
                return;

            // Pop the picker (stack top) before find / confirmation so parchment never sticks.
            CloseWindow();
            HandleLocationFindEvent(null, locationName);
        }

        // Gets current player region or -1 if player not in any region (e.g. in ocean)
        protected int GetPlayerRegion()
        {
            DFPosition position = TravelTimeCalculator.GetPlayerTravelPosition();
            int region = DaggerfallUnity.Instance.ContentReader.MapFileReader.GetPoliticIndex(position.X, position.Y) - 128;
            if (region < 0 || region >= DaggerfallUnity.Instance.ContentReader.MapFileReader.RegionCount)
                return -1;

            return region;
        }

        // Gets name of region
        protected string GetRegionName(int region)
        {
            return TextManager.Instance.GetLocalizedRegionName(region);
        }
        protected string GetRegionNameForMapReplacement(int region)
        {
            return DaggerfallUnity.Instance.ContentReader.MapFileReader.GetRegionName(region); // Using non-localized name for map replacement path
        }

        // Gets name of location in currently open region - tries world data replacement then falls back to MAPS.BSA
        protected virtual string GetLocationNameInCurrentRegion(int locationIndex, bool cacheName = false)
        {
            // Must have a region open
            if (currentDFRegionIndex == -1)
                return string.Empty;

            // Cache the last location index when requested and only update it when index changes
            if (cacheName && lastQueryLocationIndex == locationIndex)
                return lastQueryLocationName;

            // Localized name has first priority if one exists
            string localizedName = TextManager.Instance.GetLocalizedLocationName(locationSummary.MapID, string.Empty);
            if (!string.IsNullOrEmpty(localizedName))
                return localizedName;

            // Get location name from world data replacement if available or fall back to MAPS.BSA cached names
            DFLocation location;
            if (WorldDataReplacement.GetDFLocationReplacementData(currentDFRegionIndex, locationIndex, out location))
            {
                lastQueryLocationName = location.Name;
                lastQueryLocationIndex = locationIndex;
                return location.Name;
            }
            else
            {
                return currentDFRegion.MapNames[locationSummary.MapIndex];
            }
        }

        // Gets maps for region
        protected string[] GetRegionMapNames(int region)
        {
            // Get map name array with special handling for multi-screen regions
            if (region == 0)
                return new string[] { "FMAPAI00.IMG", "FMAPBI00.IMG" };
            else if (region == 1)
                return new string[] { "FMAPAI01.IMG", "FMAPBI01.IMG", "FMAPCI01.IMG", "FMAPDI01.IMG" };
            else if (region == 16)
                return new string[] { "FMAPAI16.IMG", "FMAPBI16.IMG", "FMAPCI16.IMG", "FMAPDI16.IMG" };
            else
                return new string[] { string.Format("FMAP0I{0:00}.IMG", region) };
        }

        // Gets scale of region map
        protected virtual float GetRegionMapScale(int region)
        {
            if (region == betonyIndex)
                return 4f;
            else
                return 1;
        }

        protected virtual void CreateConfirmationPopUp()
        {
            const int doYouWishToTravelToTextId = 31;

            if (!locationSelected && !campPixelSelected)
                return;

            // Do not stack confirmation under/over an existing picker or message box.
            if (uiManager != null && uiManager.TopWindow != this)
                return;

            // Get text tokens
            TextFile.Token[] textTokens = DaggerfallUnity.Instance.TextProvider.GetRSCTokens(doYouWishToTravelToTextId);

            // Hack to set location name in text token for now
            string destinationName = campPixelSelected
                ? selectedCampLabel
                : TextManager.Instance.GetLocalizedLocationName(
                    locationSummary.MapID, GetLocationNameInCurrentRegion(locationSummary.MapIndex));
            textTokens[2].text = textTokens[2].text.Replace("%tcn", destinationName);

            DaggerfallMessageBox messageBox = new DaggerfallMessageBox(uiManager, this);
            messageBox.SetTextTokens(textTokens);
            messageBox.AddButton(DaggerfallMessageBox.MessageBoxButtons.Yes);
            messageBox.AddButton(DaggerfallMessageBox.MessageBoxButtons.No);
            messageBox.OnButtonClick += ConfirmTravelPopupButtonClick;
            uiManager.PushWindow(messageBox);
        }

        protected virtual void CreatePopUpWindow()
        {
            // Refuse to open a second travel popup while another window owns the stack top.
            if (uiManager != null && uiManager.TopWindow != this)
                return;

            DFPosition pos = campPixelSelected
                ? selectedCampPixel
                : MapsFile.GetPixelFromPixelID(locationSummary.ID);
            if (teleportationTravel)
            {
                DaggerfallTeleportPopUp telePopup = (DaggerfallTeleportPopUp)UIWindowFactory.GetInstanceWithArgs(UIWindowType.TeleportPopUp, new object[] { uiManager, uiManager.TopWindow, this });
                telePopup.DestinationPos = pos;
                telePopup.DestinationName = campPixelSelected
                    ? selectedCampLabel
                    : GetLocationNameInCurrentRegion(locationSummary.MapIndex);
                uiManager.PushWindow(telePopup);
            }
            else
            {
                // Hide Quick-Travel drawer so it never overlaps the Fast Travel popup
                ModernWorldMapSidebar.NotifyTravelPopupOpened();
                if (popUp == null)
                {
                    popUp = (DaggerfallTravelPopUp)UIWindowFactory.GetInstanceWithArgs(UIWindowType.TravelPopUp, new object[] { uiManager, uiManager.TopWindow, this });
                }
                popUp.EndPos = pos;
                uiManager.PushWindow(popUp);
            }
        }

        #endregion


        #region Region Identification

        // Start region identification & location crosshair
        void StartIdentify()
        {
            // Stop animation
            if (identifying)
                StopIdentify(false);

            identifying = true;
            identifyState = false;
            identifyChanges = 0;
            identifyLastChangeTime = 0;
        }

        // Stop region identification & location crosshair
        void StopIdentify(bool createPopUp = true)
        {
            // Only auto-confirm when Find set findingLocation — browse/focus never does.
            if (FindingLocation && createPopUp)
                CreateConfirmationPopUp();

            identifying = false;
            identifyState = false;
            identifyChanges = 0;
            identifyLastChangeTime = 0;
            // Keep browsed/selected destination highlight after the flash ends.
            if (!locationSelected && !campPixelSelected)
                ClearRegionIdentifyTarget();
        }

        // Animate region identification & location crosshair
        void AnimateIdentify()
        {
            if (!identifying)
                return;

            // Check if enough time has elapsed since last flash and toggle state
            bool lastIdentifyState = identifyState;
            float time = Time.realtimeSinceStartup;

            if (time > identifyLastChangeTime + identifyFlashInterval)
            {
                identifyState = !identifyState;
                identifyLastChangeTime = time;
            }

            // Turn off flash after specified number of on states
            if (!lastIdentifyState && identifyState)
            {
                int flashCount = locationSelected ? identifyFlashCountSelected : identifyFlashCount;
                if (++identifyChanges > flashCount)
                {
                    StopIdentify();
                }
            }
        }


        #endregion

        #region console_commands

        public static class TravelMapConsoleCommands
        {
            public static void RegisterCommands()
            {
                try
                {
                    ConsoleCommandsDatabase.RegisterCommand(RevealLocations.name, RevealLocations.description, RevealLocations.usage, RevealLocations.Execute);
                    ConsoleCommandsDatabase.RegisterCommand(HideLocations.name, HideLocations.description, HideLocations.usage, HideLocations.Execute);
                    ConsoleCommandsDatabase.RegisterCommand(RevealLocation.name, RevealLocation.description, RevealLocation.usage, RevealLocation.Execute);
                }
                catch (System.Exception ex)
                {
                    DaggerfallUnity.LogMessage(ex.Message, true);
                }
            }

            private static class RevealLocations
            {
                public static readonly string name = "map_reveallocations";
                public static readonly string description = "Reveals undiscovered locations on travelmap (temporary)";
                public static readonly string usage = "map_reveallocations";


                public static string Execute(params string[] args)
                {
                    if (GameManager.Instance.IsPlayerInside)
                    {
                        return "this command only has an effect when outside";
                    }

                    revealUndiscoveredLocations = true;
                    return "undiscovered locations have been revealed (temporary) on the travelmap";
                }
            }

            private static class HideLocations
            {
                public static readonly string name = "map_hidelocations";
                public static readonly string description = "Hides undiscovered locations on travelmap";
                public static readonly string usage = "map_hidelocations";


                public static string Execute(params string[] args)
                {
                    if (GameManager.Instance.IsPlayerInside)
                    {
                        return "this command only has an effect when outside";
                    }

                    revealUndiscoveredLocations = false;
                    return "undiscovered locations have been hidden on the travelmap again";
                }

            }

            private static class RevealLocation
            {
                public static readonly string name = "map_reveallocation";
                public static readonly string error = "Failed to reveal location with given regionName and locatioName on travelmap";
                public static readonly string description = "Permanently reveals the location with [locationName] in region [regionName] on travelmap";
                public static readonly string usage = "map_reveallocation [regionName] [locationName] - inside the name strings use underscores instead of spaces, e.g Dragontail_Mountains";

                public static string Execute(params string[] args)
                {
                    if (args == null || args.Length < 2)
                    {
                        try
                        {
                            Wenzil.Console.Console.Log("please provide both a region name as well as a location name");
                            return HelpCommand.Execute(RevealLocation.name);
                        }
                        catch
                        {
                            return HelpCommand.Execute(RevealLocation.name);
                        }
                    }
                    else
                    {
                        string regionName = args[0];
                        string locationName = args[1];
                        regionName = regionName.Replace("_", " ");
                        locationName = locationName.Replace("_", " ");
                        try
                        {
                            GameManager.Instance.PlayerGPS.DiscoverLocation(regionName, locationName);
                            return String.Format("revealed location {0} : {1} on the travelmap", regionName, locationName);
                        }
                        catch (Exception ex)
                        {
                            return string.Format("Could not reveal location: {0}", ex.Message);
                        }
                    }
                }
            }
        }

        #endregion
    }
}
