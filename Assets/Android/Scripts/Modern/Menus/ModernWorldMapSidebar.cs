// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Left travel-map sidebar: Quests / Recent / Favorites / Dungeons → fast-travel confirmation.
    /// Sized for 4:3 Fold layouts so it never covers Focus on Me or FIND / I'M AT / filter row.
    /// </summary>
    public class ModernWorldMapSidebar : MonoBehaviour
    {
        enum Tab { Quests, Recent, Favorites, Dungeons }

        const int TabCount = 4;
        /// <summary>Expanded drawer width in 320×200 NativePanel space — widened to reduce truncation.</summary>
        const float SideW = 118f;
        /// <summary>Expanded drawer height — clears Focus on Me (y≤17) and filter row (y≥175).</summary>
        const float SideH = 154f;

        // Row-card layout (native 320×200). On Fold (~3.5–4×) these map to the UX screen-px gaps.
        const float ListPadX = 2f;
        const float ListTopY = 27f;
        const float ScrollColW = 12f;
        const float FavColW = 14f;        // right-side * Fav column on Recent / Favs
        const float CardGap = 2.4f;       // ~7–9 screen-px between cards
        const float CardPadX = 2.5f;      // ~8–10 screen-px left/right
        const float CardPadTop = 1.5f;    // ~5–6 screen-px
        const float CardPadBottom = 1.5f;
        const float TitleSubGap = 1.0f;   // ~3–4 screen-px between title and subtitle
        const float TitleLineH = 6.5f;
        const float SubLineH = 5.0f;
        // Card tall enough for pad + title + gap + subtitle + pad; prefer scroll over shrinking text.
        const float CardH = CardPadTop + TitleLineH + TitleSubGap + SubLineH + CardPadBottom; // ~15.5
        const int VisibleRows = 5;

        /// <summary>Unselected row card — slightly distinct from SidebarBg.</summary>
        static readonly Color RowCardFill = new Color(24f / 255f, 27f / 255f, 36f / 255f, 0.96f);
        /// <summary>Warm muted 1px border for unselected cards (~rgba(180,170,145,0.35) for visibility).</summary>
        static readonly Color RowCardBorder = new Color(180f / 255f, 170f / 255f, 145f / 255f, 0.35f);
        /// <summary>Soft warm-gray / soft-gold subtitle on unselected cards.</summary>
        static readonly Color RowSubMuted = new Color(0.72f, 0.68f, 0.58f, 0.92f);

        DaggerfallTravelMapWindow bound;
        Panel root;
        Panel sidebar;
        Panel collapsedTab;
        TextLabel headerLabel;
        Button statusCycleBtn;
        Button favoriteBtn;
        Button collapseBtn;
        Button scrollUpBtn;
        Button scrollDownBtn;
        readonly List<Button> tabButtons = new List<Button>();
        readonly List<Button> rows = new List<Button>();
        readonly List<TextLabel> rowSubtitles = new List<TextLabel>();
        readonly List<Button> rowFavButtons = new List<Button>();
        readonly List<ModernTravelDestEntry> entries = new List<ModernTravelDestEntry>();
        readonly List<DungeonTrackEntry> dungeonEntries = new List<DungeonTrackEntry>();
        readonly GamepadMenuNavigator navigator = new GamepadMenuNavigator();
        Tab tab = Tab.Quests;
        int focusIndex;
        int scrollOffset;
        bool expanded = true;
        bool sidebarOwnsInput;
        bool hiddenForTravelPopup;

        /// <summary>True while the destinations sidebar owns stick / D-Pad / LB-RB input.</summary>
        public static bool SidebarOwnsInput { get; private set; }

        /// <summary>True while the quick-travel drawer is expanded (may still be hidden under TravelPopUp).</summary>
        public static bool IsExpanded { get; private set; }

        /// <summary>True when the active drawer tab is Dungeons.</summary>
        public static bool IsDungeonsTab { get; private set; }

        /// <summary>True after the drawer consumed B this frame — travel map must not also step back.</summary>
        public static bool ConsumedBackThisFrame { get; private set; }

        static ModernWorldMapSidebar liveInstance;

        // Pending quest-row focus requested when opening Travel Map from Board/Chronicle.
        static string pendingFocusQuestTitle;
        static string pendingFocusLocationName;
        static int pendingFocusMapId;
        static bool pendingFocusCamp;
        static int pendingFocusPixelX = -1;
        static int pendingFocusPixelY = -1;


        /// <summary>
        /// Ask the Quests sidebar to select a specific contract/quest when the Travel Map opens,
        /// instead of defaulting to index 0 (Nick playtest 1.0.153).
        /// </summary>
        public static void RequestFocusQuest(
            string questTitle,
            string locationName,
            int mapId,
            bool isCamp = false,
            int mapPixelX = -1,
            int mapPixelY = -1)
        {
            // Stash only — ApplyPendingFocus runs from Bind/RebuildList when Travel Map opens.
            // Do not clear or apply here; Teardown must also preserve these fields.
            pendingFocusQuestTitle = questTitle ?? string.Empty;
            pendingFocusLocationName = locationName ?? string.Empty;
            pendingFocusMapId = mapId;
            pendingFocusCamp = isCamp;
            pendingFocusPixelX = mapPixelX;
            pendingFocusPixelY = mapPixelY;
        }

        /// <summary>Expand the drawer from map view (Y / LB / RB when collapsed).</summary>
        public static void RequestExpand()
        {
            if (liveInstance == null)
                return;
            if (liveInstance.hiddenForTravelPopup)
                return;
            liveInstance.expanded = true;
            IsExpanded = true;
            liveInstance.RebuildList();
            liveInstance.ApplyChromeVisibility();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        /// <summary>
        /// Hide expanded drawer + collapsed tab immediately when Fast Travel opens from the map
        /// (A on a location). State (tab / scroll / selection) is preserved for restore.
        /// </summary>
        public static void NotifyTravelPopupOpened()
        {
            if (liveInstance == null)
                return;
            liveInstance.HideForTravelPopup();
        }

        /// <summary>Context-aware controller legend text for the ParentPanel bottom bar.</summary>
        public static string GetControllerPromptText(bool regionSelected)
        {
            if (IsExpanded && !IsTravelPopupCovering())
            {
                if (IsDungeonsTab)
                    return "[A] Travel   [X] Status   [LB/RB] Tabs   [R3] Focus   [B] Map";
                if (liveInstance != null && liveInstance.tab == Tab.Quests)
                    return "[A] Travel   [LB/RB] Tabs   [R3] Focus   [B] Map";
                return "[A] Travel   [Y] Fav   [LB/RB] Tabs   [R3] Focus   [B] Map";
            }

            if (!regionSelected)
                return "LS Move  |  A Open Region  |  Y List  |  R3 Focus  |  B Exit";

            return "LS Move  |  LT/RT Zoom  |  R3 Focus  |  A Travel  |  Y List  |  B Back";
        }

        static bool IsTravelPopupCovering()
        {
            return DaggerfallUI.UIManager != null
                && DaggerfallUI.UIManager.TopWindow is DaggerfallTravelPopUp;
        }

        void OnEnable()
        {
            liveInstance = this;
        }

        void OnDisable()
        {
            if (liveInstance == this)
                liveInstance = null;
            SidebarOwnsInput = false;
            IsExpanded = false;
            IsDungeonsTab = false;
            ConsumedBackThisFrame = false;
        }

        void Update()
        {
            ConsumedBackThisFrame = false;

            if (DaggerfallUI.UIManager == null)
            {
                Teardown();
                return;
            }

            IUserInterfaceWindow top = DaggerfallUI.UIManager.TopWindow;
            DaggerfallTravelMapWindow map = top as DaggerfallTravelMapWindow;

            // Keep drawer instance while Fast Travel popup is open — hide chrome, preserve state.
            if (map == null)
            {
                DaggerfallTravelPopUp popUp = top as DaggerfallTravelPopUp;
                if (popUp != null && bound != null && DaggerfallUI.UIManager.ContainsWindow(bound))
                {
                    HideForTravelPopup();
                    return;
                }

                Teardown();
                return;
            }

            if (bound != map)
            {
                Teardown();
                Bind(map);
            }

            // Travel popup closed — restore previous visibility (tab / scroll / selection intact).
            if (hiddenForTravelPopup)
            {
                hiddenForTravelPopup = false;
                ApplyChromeVisibility();
            }

            // Expanded drawer always owns list D-pad/stick in gamepad mode so map region
            // cycling cannot flash unrelated provinces (e.g. Wrothgarian Mountains).
            // Touch taps still work via UI row clicks without needing ownership.
            bool gamepad = AndroidXboxGamepadAdapter.IsGamepadMode
                || AndroidXboxGamepadAdapter.HasRecentGamepadActivity
                || GamepadMapInput.IsActive;
            sidebarOwnsInput = expanded && gamepad && !hiddenForTravelPopup
                && !AndroidXboxGamepadAdapter.IsTouchMode;
            SidebarOwnsInput = sidebarOwnsInput;
            IsExpanded = expanded;
            IsDungeonsTab = tab == Tab.Dungeons;

            ApplyChromeVisibility();

            // R3 Focus while the drawer owns input. When the drawer is collapsed and a region
            // is open, the travel map owns R3 as a quick zoom toggle instead.
            if (GamepadMapInput.RecenterPressed && bound != null)
            {
                bool regionOpen = bound.IsRegionSelected;
                if (expanded || !regionOpen)
                {
                    bound.FocusOnPlayer();
                    AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxR3);
                }
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxLB)
                || AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB))
            {
                // LB/RB: when expanded, cycle tabs; when collapsed, expand (focus switch from map)
                if (!expanded)
                {
                    expanded = true;
                    RebuildList();
                }
                else
                {
                    int delta = AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB) ? 1 : -1;
                    tab = (Tab)(((int)tab + TabCount + delta) % TabCount);
                    focusIndex = 0;
                    scrollOffset = 0;
                    RebuildList();
                }
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxLB);
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxRB);
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }

            if (!expanded)
                return;

            RefreshTabButtons();
            RefreshActionButtons();

            if (!sidebarOwnsInput)
                return;

            GamepadMapInput.SuppressVirtualCursor();

            int listCount = ActiveListCount();
            int dx, dy;
            if (navigator.TryGetNavigationStep(out dx, out dy) && dy != 0 && listCount > 0)
            {
                focusIndex = (focusIndex + dy + listCount) % listCount;
                EnsureVisible();
                RefreshFocus();
                PanMapToFocused();
            }

            // Guard against Select leaking through while a travel/picker popup sits on top.
            bool mapOwnsTop = DaggerfallUI.UIManager == null
                || DaggerfallUI.UIManager.TopWindow == null
                || DaggerfallUI.UIManager.TopWindow == bound;

            if (mapOwnsTop && AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA) && listCount > 0)
            {
                ModernMenuStyle.ConsumeA();
                ActivateFocused();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxX) && tab == Tab.Dungeons && listCount > 0)
            {
                ModernMenuStyle.ConsumeX();
                CycleDungeonStatusFocused();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY)
                     && tab != Tab.Dungeons && tab != Tab.Quests)
            {
                ModernMenuStyle.ConsumeY();
                ToggleFavoriteFocused();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                     || (InputManager.Instance != null && InputManager.Instance.GetBackButtonDown()))
            {
                // Collapse drawer and consume B so travel map does not step region / close.
                expanded = false;
                IsExpanded = false;
                ConsumedBackThisFrame = true;
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxB);
                if (InputManager.Instance != null)
                    InputManager.Instance.ConsumeBackButton();
                ApplyChromeVisibility();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
        }

        void HideForTravelPopup()
        {
            hiddenForTravelPopup = true;
            sidebarOwnsInput = false;
            SidebarOwnsInput = false;
            if (sidebar != null)
                sidebar.Enabled = false;
            if (collapsedTab != null)
                collapsedTab.Enabled = false;
        }

        void ApplyChromeVisibility()
        {
            if (hiddenForTravelPopup)
            {
                if (sidebar != null)
                    sidebar.Enabled = false;
                if (collapsedTab != null)
                    collapsedTab.Enabled = false;
                if (collapseBtn != null)
                    collapseBtn.Enabled = false;
                return;
            }

            if (sidebar != null)
                sidebar.Enabled = expanded;
            if (collapsedTab != null)
                collapsedTab.Enabled = !expanded;
            // Back `<` is touch-only; controller collapses with B.
            if (collapseBtn != null)
                collapseBtn.Enabled = expanded && IsTouchChromePreferred();
        }

        void Bind(DaggerfallTravelMapWindow map)
        {
            bound = map;
            expanded = true;
            hiddenForTravelPopup = false;
            tab = Tab.Quests;
            focusIndex = 0;
            scrollOffset = 0;
            // Pending RequestFocusQuest (from Board/Chronicle) is applied in RebuildList.
            IsExpanded = true;
            IsDungeonsTab = false;

            root = new Panel
            {
                Position = Vector2.zero,
                Size = new Vector2(320, 200),
                BackgroundColor = Color.clear
            };
            map.NativePanel.Components.Add(root);

            // Expanded drawer: (2,18)-(102,172) — clears Focus on Me and bottom filter row
            sidebar = new Panel
            {
                Position = new Vector2(2, 18),
                Size = new Vector2(SideW, SideH),
                BackgroundColor = ModernMenuStyle.SidebarBg
            };
            sidebar.Outline.Enabled = true;
            sidebar.Outline.Color = ModernMenuStyle.Gold;
            root.Components.Add(sidebar);

            headerLabel = ModernMenuStyle.Label(sidebar, new Vector2(3, 2), "Destinations", ModernMenuStyle.GoldSoft, 0.72f);

            // Four equal-width tab chips
            string[] tabNames = { "Quests", "Recent", "Favs", "Dungeons" };
            float tabPad = 2f;
            float tabGap = 1.5f;
            float tabW = (SideW - tabPad * 2f - tabGap * (TabCount - 1)) / TabCount;
            float tabH = 11f;
            float tabY = 13f;
            for (int i = 0; i < TabCount; i++)
            {
                float x = tabPad + i * (tabW + tabGap);
                Button tb = DaggerfallUI.AddButton(new Rect(x, tabY, tabW, tabH), sidebar);
                tb.BackgroundColor = ModernMenuStyle.SidebarBg;
                tb.Outline.Enabled = true;
                tb.Outline.Color = ModernMenuStyle.Gold;
                tb.Label.Text = tabNames[i];
                tb.Label.TextColor = ModernMenuStyle.MutedText;
                tb.Label.ShadowColor = Color.clear;
                tb.Label.TextScale = 0.50f;
                tb.Label.HorizontalAlignment = HorizontalAlignment.Center;
                int capturedTab = i;
                tb.OnMouseClick += (s, p) =>
                {
                    tab = (Tab)capturedTab;
                    focusIndex = 0;
                    scrollOffset = 0;
                    RebuildList();
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                };
                tabButtons.Add(tb);
            }

            // Touch affordance for status cycle on Dungeons tab (gamepad uses X)
            statusCycleBtn = ModernMenuStyle.MakeButton(sidebar, new Rect(50, 138, 28, 12), "Stat", Color.clear);
            statusCycleBtn.Label.TextScale = 0.55f;
            statusCycleBtn.Label.TextColor = ModernMenuStyle.GoldSoft;
            statusCycleBtn.OnMouseClick += (s, p) =>
            {
                if (tab == Tab.Dungeons)
                    CycleDungeonStatusFocused();
            };
            statusCycleBtn.Enabled = false;

            // Bottom * Fav — touch Recent/Favs only; always hidden on controller (Y toggles).
            favoriteBtn = ModernMenuStyle.MakeButton(sidebar, new Rect(3, 138, 44, 12), "* Fav", Color.clear);
            favoriteBtn.Label.TextScale = 0.55f;
            favoriteBtn.Label.TextColor = ModernMenuStyle.GoldSoft;
            favoriteBtn.OnMouseClick += (s, p) => ToggleFavoriteFocused();
            favoriteBtn.Enabled = false;

            // Scroll chips along the right edge of the list area (space reserved only while scrolling).
            float scrollX = SideW - ListPadX - ScrollColW + 0.5f;
            scrollUpBtn = ModernMenuStyle.MakeButton(sidebar, new Rect(scrollX, ListTopY, 11, 11), "^", Color.clear);
            scrollUpBtn.Label.TextScale = 0.55f;
            scrollUpBtn.Label.TextColor = ModernMenuStyle.GoldSoft;
            scrollUpBtn.OnMouseClick += (s, p) => ScrollList(-1);
            scrollUpBtn.Enabled = false;

            float scrollDownY = ListTopY + (VisibleRows - 1) * (CardH + CardGap) + CardH - 11f;
            scrollDownBtn = ModernMenuStyle.MakeButton(sidebar, new Rect(scrollX, scrollDownY, 11, 11), "v", Color.clear);
            scrollDownBtn.Label.TextScale = 0.55f;
            scrollDownBtn.Label.TextColor = ModernMenuStyle.GoldSoft;
            scrollDownBtn.OnMouseClick += (s, p) => ScrollList(1);
            scrollDownBtn.Enabled = false;

            collapsedTab = ModernMenuStyle.MakeButton(root, new Rect(2, 80, 14, 36), ">", ModernMenuStyle.SidebarBg);
            collapsedTab.OnMouseClick += (s, p) =>
            {
                expanded = true;
                RebuildList();
            };
            collapsedTab.Enabled = false;

            collapseBtn = ModernMenuStyle.MakeButton(sidebar, new Rect(SideW - 14, 2, 11, 10), "<", Color.clear);
            collapseBtn.OnMouseClick += (s, p) => { expanded = false; };

            // Card-per-row list between tabs (y≈27) and action chips (y≈138).
            // Title + subtitle grouped tightly inside each card; clear gap between cards.
            float fullRowW = SideW - ListPadX * 2f;
            for (int i = 0; i < VisibleRows; i++)
            {
                float y = ListTopY + i * (CardH + CardGap);
                Button row = DaggerfallUI.AddButton(new Rect(ListPadX, y, fullRowW, CardH), sidebar);
                row.BackgroundColor = RowCardFill;
                row.Outline.Enabled = true;
                row.Outline.Thickness = 1;
                row.Outline.Color = RowCardBorder;
                int captured = i;
                row.OnMouseClick += (s, p) =>
                {
                    int abs = scrollOffset + captured;
                    if (abs < ActiveListCount())
                    {
                        focusIndex = abs;
                        RefreshFocus();
                        PanMapToFocused();
                        ActivateFocused();
                    }
                };

                // Title + subtitle sit near the top of the card (Law of Proximity).
                // MaxCharacters = -1 disables TextLabel's default 80-char truncate (#121).
                TextLabel label = ModernMenuStyle.Label(row, new Vector2(CardPadX, CardPadTop), string.Empty, ModernMenuStyle.BodyText, 0.64f);
                label.MaxCharacters = -1;
                label.WrapText = false;
                label.WrapWords = false;
                float textW = fullRowW - CardPadX * 2f;
                label.MaxWidth = (int)textW;
                label.Size = new Vector2(textW, TitleLineH);
                TextLabel sub = ModernMenuStyle.Label(
                    row,
                    new Vector2(CardPadX, CardPadTop + TitleLineH + TitleSubGap),
                    string.Empty,
                    RowSubMuted,
                    0.52f);
                sub.MaxCharacters = -1;
                row.Tag = label;
                rows.Add(row);
                rowSubtitles.Add(sub);

                // Per-row Fav chip (Recent / Favs only) — right-aligned, never overlaps card text.
                Button rowFav = ModernMenuStyle.MakeButton(
                    sidebar,
                    new Rect(SideW - ListPadX - FavColW, y + (CardH - 11f) * 0.5f, FavColW - 1f, 11f),
                    "*",
                    Color.clear);
                rowFav.Label.TextScale = 0.55f;
                rowFav.Label.TextColor = ModernMenuStyle.GoldSoft;
                rowFav.Outline.Enabled = false;
                int favCaptured = i;
                rowFav.OnMouseClick += (s, p) =>
                {
                    int abs = scrollOffset + favCaptured;
                    if (abs < ActiveListCount())
                    {
                        focusIndex = abs;
                        ToggleFavoriteFocused();
                    }
                };
                rowFav.Enabled = false;
                rowFavButtons.Add(rowFav);
            }

            RebuildList();
            ApplyChromeVisibility();
        }

        void Teardown()
        {
            if (root != null && bound != null && root.Parent != null)
            {
                Panel parent = root.Parent as Panel;
                if (parent != null)
                    parent.Components.Remove(root);
            }
            root = null;
            sidebar = null;
            collapsedTab = null;
            headerLabel = null;
            statusCycleBtn = null;
            favoriteBtn = null;
            collapseBtn = null;
            scrollUpBtn = null;
            scrollDownBtn = null;
            tabButtons.Clear();
            rows.Clear();
            rowSubtitles.Clear();
            rowFavButtons.Clear();
            entries.Clear();
            dungeonEntries.Clear();
            bound = null;
            sidebarOwnsInput = false;
            SidebarOwnsInput = false;
            IsExpanded = false;
            IsDungeonsTab = false;
            ConsumedBackThisFrame = false;
            hiddenForTravelPopup = false;
            scrollOffset = 0;
            focusIndex = 0;
            // Keep pendingFocus* — OpenTravelMapFocused sets them before Travel Map rebinds.
        }

        void RebuildList()
        {
            entries.Clear();
            dungeonEntries.Clear();
            switch (tab)
            {
                case Tab.Quests:
                    CollectQuestDestinations();
                    break;
                case Tab.Recent:
                    entries.AddRange(ModernTravelDestStore.LoadRecent());
                    break;
                case Tab.Favorites:
                    entries.AddRange(ModernTravelDestStore.LoadFavorites());
                    break;
                case Tab.Dungeons:
                    dungeonEntries.AddRange(DungeonTrackerStore.LoadSortedForSidebar());
                    break;
            }
            int count = ActiveListCount();
            if (focusIndex >= count)
                focusIndex = Mathf.Max(0, count - 1);
            EnsureVisible();
            RefreshTabButtons();
            RefreshActionButtons();
            ApplyPendingFocus();
            RefreshFocus();
            IsDungeonsTab = tab == Tab.Dungeons;
        }

        int ActiveListCount()
        {
            return tab == Tab.Dungeons ? dungeonEntries.Count : entries.Count;
        }

        void ApplyPendingFocus()
        {
            bool hasPending = !string.IsNullOrEmpty(pendingFocusQuestTitle)
                || !string.IsNullOrEmpty(pendingFocusLocationName)
                || pendingFocusCamp
                || pendingFocusMapId != 0;
            if (!hasPending || tab != Tab.Quests || entries.Count == 0)
                return;

            int best = -1;
            int titleOnly = -1;
            int locationOnly = -1;
            for (int i = 0; i < entries.Count; i++)
            {
                ModernTravelDestEntry e = entries[i];
                if (e == null)
                    continue;

                bool titleMatch = !string.IsNullOrEmpty(pendingFocusQuestTitle)
                    && string.Equals(e.QuestTitle, pendingFocusQuestTitle, StringComparison.OrdinalIgnoreCase);
                bool locMatch = !string.IsNullOrEmpty(pendingFocusLocationName)
                    && string.Equals(e.LocationName, pendingFocusLocationName, StringComparison.OrdinalIgnoreCase);
                bool mapMatch = pendingFocusMapId != 0 && e.MapId == pendingFocusMapId;
                bool campMatch = pendingFocusCamp && e.IsCampPixel
                    && e.MapPixelX == pendingFocusPixelX
                    && e.MapPixelY == pendingFocusPixelY;

                if (titleMatch && (locMatch || mapMatch || campMatch))
                {
                    best = i;
                    break;
                }
                if (titleOnly < 0 && titleMatch)
                    titleOnly = i;
                if (locationOnly < 0 && (locMatch || campMatch || mapMatch))
                    locationOnly = i;
            }

            if (best < 0)
                best = titleOnly >= 0 ? titleOnly : locationOnly;

            if (best >= 0)
            {
                focusIndex = best;
                EnsureVisible();
                try { PanMapToFocused(); }
                catch { /* map may still be initializing */ }
            }

            // One-shot — clear even on miss so we never stick to a stale request.
            pendingFocusQuestTitle = null;
            pendingFocusLocationName = null;
            pendingFocusMapId = 0;
            pendingFocusCamp = false;
            pendingFocusPixelX = -1;
            pendingFocusPixelY = -1;
        }


        void CollectQuestDestinations()
        {
            var seen = new HashSet<string>();

            // Vanilla QuestMachine sites.
            if (QuestMachine.Instance != null)
            {
                SiteDetails[] sites = QuestMachine.Instance.GetAllActiveQuestSites();
                if (sites != null)
                {
                    // Count sites per quest so multi-site quests (e.g. Lady Brisienna) get distinct row labels.
                    var sitesPerQuest = new Dictionary<ulong, int>();
                    for (int i = 0; i < sites.Length; i++)
                    {
                        if (string.IsNullOrEmpty(sites[i].locationName))
                            continue;
                        ulong uid = sites[i].questUID;
                        int count;
                        sitesPerQuest.TryGetValue(uid, out count);
                        sitesPerQuest[uid] = count + 1;
                    }

                    for (int i = 0; i < sites.Length; i++)
                    {
                        SiteDetails s = sites[i];
                        if (string.IsNullOrEmpty(s.locationName))
                            continue;
                        string dedupeKey = s.questUID.ToString() + ":" + s.mapId;
                        if (!seen.Add(dedupeKey))
                            continue;

                        string questTitle = "Quest";
                        Quest q = QuestMachine.Instance.GetQuest(s.questUID);
                        if (q != null)
                        {
                            if (!string.IsNullOrEmpty(q.DisplayName))
                                questTitle = q.DisplayName;
                            else if (!string.IsNullOrEmpty(q.QuestName))
                                questTitle = q.QuestName;
                        }

                        int siteCount;
                        if (sitesPerQuest.TryGetValue(s.questUID, out siteCount) && siteCount > 1
                            && !string.IsNullOrEmpty(s.locationName))
                        {
                            questTitle = questTitle + " - " + s.locationName;
                        }

                        entries.Add(new ModernTravelDestEntry
                        {
                            RegionName = s.regionName ?? string.Empty,
                            LocationName = s.locationName,
                            MapId = s.mapId,
                            QuestTitle = questTitle
                        });
                    }
                }
            }

            // Accepted modern contracts (dungeon / open camp / hideout origin).
            if (ModernQuestStateStore.Instance != null)
            {
                List<ModernContractState> accepted = ModernQuestStateStore.Instance.GetAcceptedContracts();
                for (int i = 0; i < accepted.Count; i++)
                {
                    ModernContractState c = accepted[i];
                    if (c == null)
                        continue;

                    bool objectiveMet = DynamicQuestDirector.IsContractObjectiveMet(c);
                    if (objectiveMet)
                    {
                        if (string.IsNullOrEmpty(c.OriginTown))
                            continue;
                        string key = "contract-origin:" + (c.ContractId ?? c.Title);
                        if (!seen.Add(key))
                            continue;
                        entries.Add(new ModernTravelDestEntry
                        {
                            RegionName = c.OriginRegion ?? string.Empty,
                            LocationName = c.OriginTown,
                            MapId = c.OriginMapId,
                            QuestTitle = c.Title ?? "Contract"
                        });
                        continue;
                    }

                    if (c.VenueKind == ContractVenueKind.WildernessCamp
                        && c.TargetMapPixelX >= 0 && c.TargetMapPixelY >= 0)
                    {
                        string key = "contract-camp:" + (c.ContractId ?? c.Title);
                        if (!seen.Add(key))
                            continue;
                        string campName = !string.IsNullOrEmpty(c.TargetLocationName)
                            ? c.TargetLocationName
                            : "Open Camp";
                        entries.Add(new ModernTravelDestEntry
                        {
                            RegionName = c.OriginRegion ?? string.Empty,
                            LocationName = campName,
                            MapId = MapsFile.GetMapPixelID(c.TargetMapPixelX, c.TargetMapPixelY),
                            QuestTitle = c.Title ?? "Contract",
                            IsCampPixel = true,
                            MapPixelX = c.TargetMapPixelX,
                            MapPixelY = c.TargetMapPixelY
                        });
                        continue;
                    }

                    if (c.VenueKind == ContractVenueKind.TownHideout)
                    {
                        if (string.IsNullOrEmpty(c.OriginTown))
                            continue;
                        string key = "contract-hideout:" + (c.ContractId ?? c.Title);
                        if (!seen.Add(key))
                            continue;
                        string hideoutName = !string.IsNullOrEmpty(c.TargetBuildingName)
                            ? c.TargetBuildingName
                            : c.OriginTown;
                        entries.Add(new ModernTravelDestEntry
                        {
                            RegionName = c.OriginRegion ?? string.Empty,
                            LocationName = hideoutName,
                            MapId = c.OriginMapId,
                            QuestTitle = c.Title ?? "Contract"
                        });
                        continue;
                    }

                    if (string.IsNullOrEmpty(c.TargetLocationName))
                        continue;
                    string dungeonKey = "contract-dungeon:" + (c.ContractId ?? c.Title);
                    if (!seen.Add(dungeonKey))
                        continue;
                    entries.Add(new ModernTravelDestEntry
                    {
                        RegionName = c.OriginRegion ?? string.Empty,
                        LocationName = c.TargetLocationName,
                        MapId = c.TargetMapId != 0 ? c.TargetMapId : MapsFile.GetMapPixelID(0, 0),
                        QuestTitle = c.Title ?? "Contract"
                    });
                }

                // Living Iliac Bay arcs with an assigned dungeon destination.
                if (ModernQuestCatalog.Arcs != null)
                {
                    for (int i = 0; i < ModernQuestCatalog.Arcs.Length; i++)
                    {
                        ModernQuestArc arc = ModernQuestCatalog.Arcs[i];
                        if (string.IsNullOrEmpty(arc.Id))
                            continue;
                        ModernQuestArcState state = ModernQuestStateStore.Instance.GetOrCreateArc(arc.Id);
                        if (state == null || state.Completed
                            || state.StageId == "locked" || state.StageId == "done"
                            || string.IsNullOrEmpty(state.AssignedDungeonName))
                            continue;
                        string key = "arc:" + arc.Id + ":" + state.AssignedDungeonName;
                        if (!seen.Add(key))
                            continue;
                        entries.Add(new ModernTravelDestEntry
                        {
                            RegionName = state.AssignedDungeonRegion ?? string.Empty,
                            LocationName = state.AssignedDungeonName,
                            MapId = 0,
                            QuestTitle = !string.IsNullOrEmpty(arc.Title) ? arc.Title : arc.Id
                        });
                    }
                }
            }
        }

        void RefreshTabButtons()
        {
            for (int i = 0; i < tabButtons.Count; i++)
            {
                Button tb = tabButtons[i];
                bool active = (int)tab == i;
                tb.BackgroundColor = active ? ModernMenuStyle.FocusFill : ModernMenuStyle.SidebarBg;
                tb.Label.TextColor = active ? ModernMenuStyle.FocusGold : ModernMenuStyle.MutedText;
                tb.Outline.Color = active ? ModernMenuStyle.FocusGold : ModernMenuStyle.Gold;
            }
            if (headerLabel != null)
            {
                string name = TabDisplayName(tab);
                int count = ActiveListCount();
                // Full header — no premature 16-char ellipsis (sidebar is wide enough).
                headerLabel.Text = string.Format("{0} ({1})", name, count);
                headerLabel.MaxCharacters = -1;
            }
        }

        void RefreshActionButtons()
        {
            bool dungeons = tab == Tab.Dungeons;
            bool touch = IsTouchChromePreferred();
            if (statusCycleBtn != null)
                statusCycleBtn.Enabled = dungeons && touch;
            // Nick: hide *Fav and back < on controller across ALL tabs — full-width list rows.
            // Bottom *Fav stays off; Recent/Favs use per-row Fav chips on touch only.
            if (favoriteBtn != null)
                favoriteBtn.Enabled = false;
            if (collapseBtn != null)
                collapseBtn.Enabled = touch && expanded && !hiddenForTravelPopup;
            RefreshScrollButtons();
        }

        /// <summary>True when touch/stylus is preferred over controller for chrome affordances.</summary>
        static bool IsTouchChromePreferred()
        {
            return AndroidXboxGamepadAdapter.IsTouchMode
                || AndroidXboxGamepadAdapter.HasRecentTouchActivity
                || (!AndroidXboxGamepadAdapter.IsGamepadMode
                    && !AndroidXboxGamepadAdapter.HasRecentGamepadActivity
                    && !GamepadMapInput.IsActive);
        }

        /// <summary>
        /// True when Recent / Favs show a right-edge per-row Fav chip (cards shrink to clear it).
        /// Hidden entirely on controller — list uses full width; gamepad Y still toggles favorite.
        /// </summary>
        bool ShowRowFavColumn()
        {
            if (!IsTouchChromePreferred())
                return false;
            return tab == Tab.Recent || tab == Tab.Favorites;
        }

        void RefreshScrollButtons()
        {
            int count = ActiveListCount();
            bool canScroll = count > VisibleRows;
            if (scrollUpBtn != null)
                scrollUpBtn.Enabled = canScroll && scrollOffset > 0;
            if (scrollDownBtn != null)
                scrollDownBtn.Enabled = canScroll && scrollOffset + VisibleRows < count;
        }

        void EnsureVisible()
        {
            int count = ActiveListCount();
            if (focusIndex < scrollOffset)
                scrollOffset = focusIndex;
            if (focusIndex >= scrollOffset + VisibleRows)
                scrollOffset = focusIndex - VisibleRows + 1;
            scrollOffset = Mathf.Clamp(scrollOffset, 0, Mathf.Max(0, count - VisibleRows));
        }

        void ScrollList(int delta)
        {
            int count = ActiveListCount();
            int maxOffset = Mathf.Max(0, count - VisibleRows);
            if (maxOffset <= 0)
                return;
            scrollOffset = Mathf.Clamp(scrollOffset + delta, 0, maxOffset);
            if (focusIndex < scrollOffset)
                focusIndex = scrollOffset;
            if (focusIndex >= scrollOffset + VisibleRows)
                focusIndex = Mathf.Min(count - 1, scrollOffset + VisibleRows - 1);
            RefreshFocus();
            RefreshActionButtons();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        static string TabDisplayName(Tab t)
        {
            switch (t)
            {
                case Tab.Quests: return "Quests";
                case Tab.Recent: return "Recent";
                case Tab.Favorites: return "Favorites";
                case Tab.Dungeons: return "Dungeons";
                default: return "Destinations";
            }
        }

        void RefreshFocus()
        {
            EnsureVisible();
            RefreshScrollButtons();
            ApplyRowGeometry();

            for (int i = 0; i < rows.Count; i++)
            {
                Button row = rows[i];
                TextLabel label = row.Tag as TextLabel;
                TextLabel sub = i < rowSubtitles.Count ? rowSubtitles[i] : null;
                int idx = scrollOffset + i;

                if (idx >= ActiveListCount())
                {
                    row.Enabled = false;
                    if (sub != null)
                        sub.Text = string.Empty;
                    if (i < rowFavButtons.Count && rowFavButtons[i] != null)
                        rowFavButtons[i].Enabled = false;
                    continue;
                }

                row.Enabled = true;
                bool focused = idx == focusIndex;
                ApplyRowCardChrome(row, focused);

                float rowWidth = row.Size.x;
                float maxPrimaryW = Mathf.Max(8f, rowWidth - CardPadX * 2f);
                float maxSubW = maxPrimaryW;

                if (tab == Tab.Dungeons)
                {
                    DungeonTrackEntry d = dungeonEntries[idx];
                    string name = d.LocationName ?? string.Empty;
                    string tag = DungeonTrackerStore.GetStatusTag(d);
                    Color statusCol = DungeonTrackerStore.GetStatusColor(d);
                    if (label != null)
                    {
                        label.WrapText = false;
                        label.TextScale = 0.64f;
                        label.Text = name;
                        FitLabelToWidth(label, maxPrimaryW, 0.64f, 0.50f);
                        label.TextColor = focused ? ModernMenuStyle.FocusGold : ModernMenuStyle.BodyText;
                        label.Position = new Vector2(CardPadX, CardPadTop);
                        label.Size = new Vector2(maxPrimaryW, TitleLineH);
                    }
                    if (sub != null)
                    {
                        string ready = DungeonTrackerStore.GetReadinessSubtitle(d);
                        string line = string.Format("{0} - {1}", tag, ready);
                        float subY = CardPadTop + TitleLineH + TitleSubGap;
                        sub.Position = new Vector2(CardPadX, subY);
                        sub.TextScale = 0.52f;
                        sub.Text = line;
                        FitLabelToWidth(sub, maxSubW, 0.52f, 0.44f);
                        sub.TextColor = focused
                            ? Color.Lerp(statusCol, ModernMenuStyle.FocusGold, 0.35f)
                            : statusCol;
                    }
                }
                else
                {
                    ModernTravelDestEntry e = entries[idx];
                    string text;
                    string subtitle = string.Empty;

                    if (tab == Tab.Quests)
                    {
                        // Full quest title — single-line with gentle scale (keeps subtitle glued under title).
                        text = string.IsNullOrEmpty(e.QuestTitle) ? "Quest" : e.QuestTitle;
                        string dest = e.LocationName ?? string.Empty;
                        if (!string.IsNullOrEmpty(e.RegionName))
                            dest = string.Format("{0}, {1}", e.LocationName, e.RegionName);
                        subtitle = dest;
                    }
                    else
                    {
                        // Prefer location name alone; keep region when it differs from current.
                        text = e.LocationName ?? string.Empty;
                        string currentRegion = null;
                        try
                        {
                            if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                                currentRegion = GameManager.Instance.PlayerGPS.CurrentLocalizedRegionName;
                        }
                        catch { /* GPS unavailable */ }
                        bool sameRegion = !string.IsNullOrEmpty(e.RegionName)
                            && !string.IsNullOrEmpty(currentRegion)
                            && string.Equals(e.RegionName, currentRegion, System.StringComparison.OrdinalIgnoreCase);
                        if (!string.IsNullOrEmpty(e.RegionName) && !sameRegion)
                            text = string.Format("{0}, {1}", e.LocationName, e.RegionName);

                        if (tab == Tab.Recent)
                            subtitle = FormatLocationTypeLabel(ResolveLocationType(e));
                    }

                    if (label != null)
                    {
                        label.TextColor = focused ? ModernMenuStyle.FocusGold : ModernMenuStyle.BodyText;
                        label.TextScale = 0.64f;
                        label.MaxWidth = (int)maxPrimaryW;
                        label.WrapText = false;
                        label.WrapWords = false;
                        label.Position = new Vector2(CardPadX, CardPadTop);
                        label.Size = new Vector2(maxPrimaryW, TitleLineH);
                        label.Text = text;
                        // Gentle scale to fit — never ellipsis; keep single-line so subtitle stays glued.
                        FitLabelToWidth(label, maxPrimaryW, 0.64f, 0.50f);
                    }
                    if (sub != null)
                    {
                        // Keep subtitle immediately under the title (fixes broken proximity).
                        float subY = CardPadTop + TitleLineH + TitleSubGap;
                        sub.Position = new Vector2(CardPadX, subY);
                        sub.TextScale = 0.52f;
                        sub.Text = subtitle;
                        FitLabelToWidth(sub, maxSubW, 0.52f, 0.44f);
                        sub.TextColor = focused ? ModernMenuStyle.GoldSoft : RowSubMuted;
                    }
                }

                RefreshRowFavButton(i, idx, focused);
            }
        }

        void RefreshRowFavButton(int rowSlot, int absoluteIndex, bool focused)
        {
            if (rowSlot < 0 || rowSlot >= rowFavButtons.Count)
                return;
            Button fav = rowFavButtons[rowSlot];
            if (fav == null)
                return;

            bool show = ShowRowFavColumn() && absoluteIndex < ActiveListCount();
            fav.Enabled = show;
            if (!show)
                return;

            ModernTravelDestEntry e = entries[absoluteIndex];
            bool isFav = e != null && ModernTravelDestStore.IsFavorite(e.RegionName, e.LocationName, e.MapId);
            fav.Label.Text = isFav ? "*" : "+";
            fav.Label.TextColor = focused || isFav ? ModernMenuStyle.FocusGold : ModernMenuStyle.GoldSoft;
        }

        /// <summary>
        /// Size/position row cards. Quests / Dungeons (no per-row Fav): cards span the full list
        /// width to the tab-bar right edge. Recent / Favs: reserve a right Fav column so the chip
        /// never collides with card text. Scroll ^/v only reserves a gutter while the list can scroll.
        /// </summary>
        void ApplyRowGeometry()
        {
            bool showRowFav = ShowRowFavColumn();
            bool reserveScroll = ActiveListCount() > VisibleRows;
            float fullW = SideW - ListPadX * 2f;
            float gutter = 0f;
            if (showRowFav)
                gutter += FavColW;
            if (reserveScroll)
                gutter += ScrollColW;
            float rowW = Mathf.Max(40f, fullW - gutter);

            for (int i = 0; i < rows.Count; i++)
            {
                Button row = rows[i];
                if (row == null)
                    continue;
                float y = ListTopY + i * (CardH + CardGap);
                row.Position = new Vector2(ListPadX, y);
                row.Size = new Vector2(rowW, CardH);

                if (i < rowFavButtons.Count && rowFavButtons[i] != null)
                {
                    Button fav = rowFavButtons[i];
                    // Fav sits immediately to the right of the card (never over text).
                    float favX = ListPadX + rowW + 0.5f;
                    fav.Position = new Vector2(favX, y + (CardH - 11f) * 0.5f);
                    fav.Size = new Vector2(Mathf.Max(10f, FavColW - 1f), 11f);
                    fav.Enabled = showRowFav && (scrollOffset + i) < ActiveListCount();
                }
            }

            // Scroll chips trail the Fav column when both gutters are active.
            float scrollX = ListPadX + rowW + (showRowFav ? FavColW : 0f) + 0.5f;
            if (scrollX + 11f > SideW - 1f)
                scrollX = SideW - ListPadX - ScrollColW + 0.5f;
            if (scrollUpBtn != null)
                scrollUpBtn.Position = new Vector2(scrollX, ListTopY);
            if (scrollDownBtn != null)
            {
                float scrollDownY = ListTopY + (VisibleRows - 1) * (CardH + CardGap) + CardH - 11f;
                scrollDownBtn.Position = new Vector2(scrollX, scrollDownY);
            }
        }

        static void ApplyRowCardChrome(Button row, bool focused)
        {
            if (row == null)
                return;
            row.Outline.Enabled = true;
            row.Outline.Thickness = 1;
            if (focused)
            {
                row.BackgroundColor = ModernMenuStyle.FocusFill;
                row.Outline.Color = ModernMenuStyle.FocusGold;
            }
            else
            {
                row.BackgroundColor = RowCardFill;
                row.Outline.Color = RowCardBorder;
            }
        }

        /// <summary>
        /// Gently scale a label down so its rendered TextWidth fits maxWidth — never ellipsis.
        /// Measure via TextLabel.TextWidth after TextScale (not unscaled DaggerfallFont.CalculateTextWidth).
        /// </summary>
        static void FitLabelToWidth(TextLabel label, float maxWidth, float baseScale, float minScale)
        {
            if (label == null || maxWidth < 4f || string.IsNullOrEmpty(label.Text))
                return;
            label.TextScale = baseScale;
            if (label.TextWidth <= maxWidth)
                return;
            float fit = baseScale * (maxWidth / Mathf.Max(1f, label.TextWidth));
            label.TextScale = Mathf.Clamp(fit, minScale, baseScale);
        }

        static DFRegion.LocationTypes ResolveLocationType(ModernTravelDestEntry e)
        {
            if (e == null || e.MapId == 0)
                return DFRegion.LocationTypes.None;
            try
            {
                int pixelId = e.MapId & 0x000fffff;
                DFPosition pos = MapsFile.GetPixelFromPixelID(pixelId);
                ContentReader.MapSummary summary;
                if (DaggerfallUnity.Instance != null
                    && DaggerfallUnity.Instance.ContentReader != null
                    && DaggerfallUnity.Instance.ContentReader.HasLocation(pos.X, pos.Y, out summary))
                    return summary.LocationType;
            }
            catch { /* content unavailable */ }
            return DFRegion.LocationTypes.None;
        }

        static string FormatLocationTypeLabel(DFRegion.LocationTypes type)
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

        void ActivateFocused()
        {
            if (tab == Tab.Dungeons)
            {
                if (focusIndex < 0 || focusIndex >= dungeonEntries.Count)
                    return;
                DungeonTrackEntry d = dungeonEntries[focusIndex];
                TravelTo(new ModernTravelDestEntry
                {
                    RegionName = d.RegionName ?? string.Empty,
                    LocationName = d.LocationName,
                    MapId = d.MapId
                });
            }
            else
            {
                if (focusIndex < 0 || focusIndex >= entries.Count)
                    return;
                TravelTo(entries[focusIndex]);
            }
        }

        /// <summary>
        /// Pan/center the travel map on the focused sidebar destination and highlight it,
        /// so the player can see where the target sits relative to the You marker.
        /// </summary>
        void PanMapToFocused()
        {
            if (bound == null)
                return;

            ModernTravelDestEntry e = null;
            if (tab == Tab.Dungeons)
            {
                if (focusIndex < 0 || focusIndex >= dungeonEntries.Count)
                    return;
                DungeonTrackEntry d = dungeonEntries[focusIndex];
                e = new ModernTravelDestEntry
                {
                    RegionName = d.RegionName ?? string.Empty,
                    LocationName = d.LocationName,
                    MapId = d.MapId
                };
            }
            else
            {
                if (focusIndex < 0 || focusIndex >= entries.Count)
                    return;
                e = entries[focusIndex];
            }
            if (e == null)
                return;

            try
            {
                if (e.IsCampPixel && e.MapPixelX >= 0 && e.MapPixelY >= 0)
                {
                    int regionIndex = -1;
                    try
                    {
                        int politic = DaggerfallUnity.Instance.ContentReader.MapFileReader.GetPoliticIndex(
                            e.MapPixelX, e.MapPixelY);
                        regionIndex = politic - 128;
                    }
                    catch { /* politic unavailable */ }
                    if (regionIndex < 0 && !string.IsNullOrEmpty(e.RegionName))
                    {
                        // Fall back to named region lookup.
                        for (int i = 0; i < DaggerfallUnity.Instance.ContentReader.MapFileReader.RegionCount; i++)
                        {
                            if (string.Equals(DaggerfallUnity.Instance.ContentReader.MapFileReader.GetRegionName(i),
                                    e.RegionName, System.StringComparison.OrdinalIgnoreCase))
                            {
                                regionIndex = i;
                                break;
                            }
                        }
                    }
                    // browseOnly: pan + highlight only — never auto-open travel confirmation.
                    bound.GotoMapPixel(regionIndex, e.RegionName, new DFPosition(e.MapPixelX, e.MapPixelY),
                        e.LocationName ?? "Open Camp", true);
                    return;
                }

                int mapId = e.MapId;
                string locName = e.LocationName ?? string.Empty;
                string regionName = e.RegionName ?? string.Empty;
                int regionIdx = -1;
                if (!string.IsNullOrEmpty(regionName))
                {
                    for (int i = 0; i < DaggerfallUnity.Instance.ContentReader.MapFileReader.RegionCount; i++)
                    {
                        if (string.Equals(DaggerfallUnity.Instance.ContentReader.MapFileReader.GetRegionName(i),
                                regionName, System.StringComparison.OrdinalIgnoreCase))
                        {
                            regionIdx = i;
                            break;
                        }
                    }
                }
                if (string.IsNullOrEmpty(locName) && mapId != 0)
                {
                    // Resolve name from map id when possible.
                    DFPosition pixel = MapsFile.GetPixelFromPixelID(mapId & 0x000fffff);
                    ContentReader.MapSummary summary;
                    if (DaggerfallUnity.Instance.ContentReader.HasLocation(pixel.X, pixel.Y, out summary))
                    {
                        regionIdx = summary.RegionIndex;
                        try
                        {
                            DFLocation loc = DaggerfallUnity.Instance.ContentReader.MapFileReader.GetLocation(
                                summary.RegionIndex, summary.MapIndex);
                            locName = loc.Name;
                            regionName = loc.RegionName;
                        }
                        catch { /* location unavailable */ }
                    }
                }
                // browseOnly: pan + highlight only — never auto-open travel confirmation after flash.
                if (!string.IsNullOrEmpty(locName))
                    bound.GotoLocation(regionIdx, regionName, mapId, locName, true);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("ModernWorldMapSidebar.PanMapToFocused failed: " + ex.Message);
            }
        }

        void CycleDungeonStatusFocused()
        {
            if (focusIndex < 0 || focusIndex >= dungeonEntries.Count)
                return;
            DungeonTrackEntry d = dungeonEntries[focusIndex];
            DungeonTrackerStore.CycleStatus(d);
            string msg = string.Format("{0}: {1}", d.LocationName, DungeonTrackerStore.GetStatusTag(d));
            if (ModernQuestToast.Instance != null)
                ModernQuestToast.Show(msg, 2.8f);
            else
                DaggerfallUI.AddHUDText(msg);
            RebuildList();
        }

        void ToggleFavoriteFocused()
        {
            ModernTravelDestEntry e = null;
            if (entries.Count > 0 && focusIndex >= 0 && focusIndex < entries.Count)
                e = entries[focusIndex];
            else if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null
                     && GameManager.Instance.PlayerGPS.HasCurrentLocation)
            {
                DFLocation loc = GameManager.Instance.PlayerGPS.CurrentLocation;
                e = new ModernTravelDestEntry
                {
                    RegionName = loc.RegionName,
                    LocationName = loc.Name,
                    MapId = loc.MapTableData.MapId
                };
            }
            if (e == null)
                return;

            ModernTravelDestStore.ToggleFavorite(e.RegionName, e.LocationName, e.MapId);
            // No HUD toast banners when toggling favorites on the Travel Map.
            if (tab == Tab.Favorites)
                RebuildList();
            else
                RefreshFocus();
        }

        void TravelTo(ModernTravelDestEntry e)
        {
            if (e == null || bound == null || DaggerfallUI.UIManager == null)
                return;

            // Never stack a second travel popup over an open picker / confirmation / travel window.
            if (DaggerfallUI.UIManager.TopWindow != null && DaggerfallUI.UIManager.TopWindow != bound)
                return;

            DFPosition pos;
            if (e.IsCampPixel && e.MapPixelX >= 0 && e.MapPixelY >= 0)
            {
                pos = new DFPosition(e.MapPixelX, e.MapPixelY);
            }
            else if (e.MapId != 0)
            {
                int pixelId = e.MapId & 0x000fffff;
                pos = MapsFile.GetPixelFromPixelID(pixelId);
            }
            else if (!string.IsNullOrEmpty(e.LocationName))
            {
                // Resolve named location (modern arcs may only store region + dungeon name).
                DFLocation location;
                if (!DaggerfallUnity.Instance.ContentReader.GetLocation(
                        e.RegionName ?? string.Empty, e.LocationName, out location))
                {
                    DaggerfallUI.AddHUDText("Cannot travel there");
                    return;
                }
                pos = MapsFile.LongitudeLatitudeToMapPixel(
                    location.MapTableData.Longitude, location.MapTableData.Latitude);
            }
            else
            {
                DaggerfallUI.AddHUDText("Cannot travel there");
                return;
            }

            try
            {
                // Hide drawer immediately so it never overlaps the Fast Travel popup.
                HideForTravelPopup();

                var popUp = (DaggerfallTravelPopUp)UIWindowFactory.GetInstanceWithArgs(
                    UIWindowType.TravelPopUp,
                    new object[] { DaggerfallUI.UIManager, DaggerfallUI.UIManager.TopWindow, bound });
                if (popUp == null)
                {
                    hiddenForTravelPopup = false;
                    ApplyChromeVisibility();
                    return;
                }
                popUp.EndPos = pos;
                DaggerfallUI.UIManager.PushWindow(popUp);
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
            catch (System.Exception ex)
            {
                hiddenForTravelPopup = false;
                ApplyChromeVisibility();
                Debug.LogWarning("ModernWorldMapSidebar travel failed: " + ex.Message);
                DaggerfallUI.AddHUDText("Cannot travel there");
            }
        }
    }
}
