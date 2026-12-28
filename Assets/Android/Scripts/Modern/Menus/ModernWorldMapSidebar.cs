// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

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
        readonly List<ModernTravelDestEntry> entries = new List<ModernTravelDestEntry>();
        readonly List<DungeonTrackEntry> dungeonEntries = new List<DungeonTrackEntry>();
        readonly GamepadMenuNavigator navigator = new GamepadMenuNavigator();
        Tab tab = Tab.Quests;
        int focusIndex;
        int scrollOffset;
        const int VisibleRows = 7;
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
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA) && listCount > 0)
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
                return;
            }

            if (sidebar != null)
                sidebar.Enabled = expanded;
            if (collapsedTab != null)
                collapsedTab.Enabled = !expanded;
        }

        void Bind(DaggerfallTravelMapWindow map)
        {
            bound = map;
            expanded = true;
            hiddenForTravelPopup = false;
            tab = Tab.Quests;
            focusIndex = 0;
            scrollOffset = 0;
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

            favoriteBtn = ModernMenuStyle.MakeButton(sidebar, new Rect(3, 138, 44, 12), "* Fav", Color.clear);
            favoriteBtn.Label.TextScale = 0.55f;
            favoriteBtn.Label.TextColor = ModernMenuStyle.GoldSoft;
            favoriteBtn.OnMouseClick += (s, p) => ToggleFavoriteFocused();
            favoriteBtn.Enabled = false;

            // Scroll chips along the right edge of the list area
            scrollUpBtn = ModernMenuStyle.MakeButton(sidebar, new Rect(SideW - 13, 27, 11, 11), "^", Color.clear);
            scrollUpBtn.Label.TextScale = 0.55f;
            scrollUpBtn.Label.TextColor = ModernMenuStyle.GoldSoft;
            scrollUpBtn.OnMouseClick += (s, p) => ScrollList(-1);
            scrollUpBtn.Enabled = false;

            scrollDownBtn = ModernMenuStyle.MakeButton(sidebar, new Rect(SideW - 13, 120, 11, 11), "v", Color.clear);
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

            // List rows between tabs (y≈27) and action chips (y≈138).
            // Tall enough for a 2-line quest title + destination subtitle (no ellipsis clipping).
            const float rowH = 15.5f;
            const float rowStartY = 27f;
            for (int i = 0; i < VisibleRows; i++)
            {
                float y = rowStartY + i * rowH;
                Button row = DaggerfallUI.AddButton(new Rect(2, y, SideW - 16, rowH - 0.5f), sidebar);
                row.BackgroundColor = Color.clear;
                int captured = i;
                row.OnMouseClick += (s, p) =>
                {
                    int abs = scrollOffset + captured;
                    if (abs < ActiveListCount())
                    {
                        focusIndex = abs;
                        RefreshFocus();
                        ActivateFocused();
                    }
                };

                TextLabel label = ModernMenuStyle.Label(row, new Vector2(2, 0.5f), string.Empty, ModernMenuStyle.BodyText, 0.64f);
                label.MaxCharacters = -1;
                label.WrapText = true;
                label.WrapWords = true;
                label.MaxWidth = (int)(SideW - 22f);
                label.Size = new Vector2(SideW - 22f, 10f);
                TextLabel sub = ModernMenuStyle.Label(row, new Vector2(2, 10.5f), string.Empty, ModernMenuStyle.MutedText, 0.52f);
                sub.MaxCharacters = -1;
                row.Tag = label;
                rows.Add(row);
                rowSubtitles.Add(sub);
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
            scrollUpBtn = null;
            scrollDownBtn = null;
            tabButtons.Clear();
            rows.Clear();
            rowSubtitles.Clear();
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
            RefreshFocus();
            IsDungeonsTab = tab == Tab.Dungeons;
        }

        int ActiveListCount()
        {
            return tab == Tab.Dungeons ? dungeonEntries.Count : entries.Count;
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
                        if (arc == null || string.IsNullOrEmpty(arc.Id))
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
            bool quests = tab == Tab.Quests;
            if (statusCycleBtn != null)
                statusCycleBtn.Enabled = dungeons;
            // Fav is clutter on Quests (destinations aren't favorited from this tab).
            if (favoriteBtn != null)
                favoriteBtn.Enabled = !dungeons && !quests;
            // Collapse chip is redundant on Quests — B / gamepad Back already returns to the map.
            if (collapseBtn != null)
                collapseBtn.Enabled = !quests;
            RefreshScrollButtons();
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
                    continue;
                }

                row.Enabled = true;
                bool focused = idx == focusIndex;
                row.BackgroundColor = focused ? ModernMenuStyle.FocusFill : Color.clear;

                float rowWidth = row.Size.x;
                float maxPrimaryW = Mathf.Max(8f, rowWidth - 6f);
                float maxSubW = Mathf.Max(8f, rowWidth - 6f);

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
                        // Single-line primary; keep subtitle slot for status.
                        label.Position = new Vector2(2f, 1f);
                        label.Size = new Vector2(maxPrimaryW, 7f);
                    }
                    if (sub != null)
                    {
                        string ready = DungeonTrackerStore.GetReadinessSubtitle(d);
                        string line = string.Format("{0} - {1}", tag, ready);
                        sub.Position = new Vector2(2f, 8f);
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
                        // Full quest title — wrap onto 2 lines instead of TruncateToPixelWidth ellipses.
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
                        if (tab == Tab.Quests)
                        {
                            label.WrapText = true;
                            label.WrapWords = true;
                            label.Position = new Vector2(2f, 0.4f);
                            label.Size = new Vector2(maxPrimaryW, 10f);
                            label.Text = text;
                            // If wrapping still overflows two lines, gently scale (never ellipsis).
                            if (label.TextHeight > 10f)
                                FitLabelToWidth(label, maxPrimaryW * 1.85f, 0.64f, 0.50f);
                        }
                        else
                        {
                            label.WrapText = false;
                            label.Position = new Vector2(2f, 1f);
                            label.Size = new Vector2(maxPrimaryW, 7f);
                            label.Text = text;
                            FitLabelToWidth(label, maxPrimaryW, 0.64f, 0.50f);
                        }
                    }
                    if (sub != null)
                    {
                        sub.Position = new Vector2(2f, tab == Tab.Quests ? 10.5f : 8f);
                        sub.TextScale = 0.52f;
                        sub.Text = subtitle;
                        FitLabelToWidth(sub, maxSubW, 0.52f, 0.44f);
                        sub.TextColor = focused ? ModernMenuStyle.GoldSoft : ModernMenuStyle.MutedText;
                    }
                }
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
