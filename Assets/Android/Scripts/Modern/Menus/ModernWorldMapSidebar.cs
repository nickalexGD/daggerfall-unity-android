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
    /// Dungeons tab reads DungeonTrackerStore (Retreated → Visited → Cleared) with readiness subtitles.
    /// </summary>
    public class ModernWorldMapSidebar : MonoBehaviour
    {
        enum Tab { Quests, Recent, Favorites, Dungeons }

        const int TabCount = 4;
        const float SideW = 104f; // widened for 4 clean tab buttons (Z Fold 8 native 320×200)

        DaggerfallTravelMapWindow bound;
        Panel root;
        Panel sidebar;
        Panel collapsedTab;
        TextLabel headerLabel;
        TextLabel hintLabel;
        Button statusCycleBtn;
        Button favoriteBtn;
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

        /// <summary>True while the destinations sidebar owns stick / D-Pad / LB-RB input.</summary>
        public static bool SidebarOwnsInput { get; private set; }

        void Update()
        {
            if (DaggerfallUI.UIManager == null)
            {
                Teardown();
                return;
            }

            DaggerfallTravelMapWindow map = DaggerfallUI.UIManager.TopWindow as DaggerfallTravelMapWindow;
            if (map == null)
            {
                Teardown();
                return;
            }

            if (bound != map)
            {
                Teardown();
                Bind(map);
            }

            bool touch = AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity;
            sidebarOwnsInput = expanded && !touch && AndroidXboxGamepadAdapter.IsGamepadMode;
            SidebarOwnsInput = sidebarOwnsInput;

            if (sidebar != null)
                sidebar.Enabled = expanded;
            if (collapsedTab != null)
                collapsedTab.Enabled = !expanded;

            // R3 Focus on Me works even while sidebar owns input
            if (GamepadMapInput.RecenterPressed && bound != null)
            {
                bound.FocusOnPlayer();
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxR3);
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
            RefreshHint();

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
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY) && tab != Tab.Dungeons)
            {
                ModernMenuStyle.ConsumeY();
                ToggleFavoriteFocused();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB))
            {
                // Collapse sidebar instead of closing map — leave map B to travel window
                expanded = false;
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxB);
            }
        }

        void Bind(DaggerfallTravelMapWindow map)
        {
            bound = map;
            expanded = true;
            tab = Tab.Quests;
            focusIndex = 0;
            scrollOffset = 0;

            root = new Panel
            {
                Position = Vector2.zero,
                Size = new Vector2(320, 200),
                BackgroundColor = Color.clear
            };
            map.NativePanel.Components.Add(root);

            sidebar = new Panel
            {
                Position = new Vector2(2, 14),
                Size = new Vector2(SideW, 170),
                BackgroundColor = ModernMenuStyle.SidebarBg
            };
            sidebar.Outline.Enabled = true;
            sidebar.Outline.Color = ModernMenuStyle.Gold;
            root.Components.Add(sidebar);

            headerLabel = ModernMenuStyle.Label(sidebar, new Vector2(4, 2), "Destinations", ModernMenuStyle.GoldSoft, 0.78f);

            // Four equal-width tab chips — zero clipping on 4:3 and 16:10 native space
            string[] tabNames = { "Qsts", "Rec", "Favs", "Dngs" };
            float tabPad = 3f;
            float tabGap = 2f;
            float tabW = (SideW - tabPad * 2f - tabGap * (TabCount - 1)) / TabCount;
            float tabH = 12f;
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
                tb.Label.TextScale = 0.62f;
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

            hintLabel = ModernMenuStyle.Label(sidebar, new Vector2(3, 158), string.Empty, ModernMenuStyle.MutedText, 0.62f);

            // Touch Focus on Me (also R3) — below list rows, above hint
            Button focusMeBtn = ModernMenuStyle.MakeButton(sidebar, new Rect(3, 144, SideW - 40, 12), "Focus on Me", new Color(0.12f, 0.1f, 0.08f, 0.9f));
            focusMeBtn.Label.TextScale = 0.65f;
            focusMeBtn.OnMouseClick += (s, p) =>
            {
                if (bound != null)
                    bound.FocusOnPlayer();
            };

            // Touch affordance for status cycle on Dungeons tab (gamepad uses X)
            statusCycleBtn = ModernMenuStyle.MakeButton(sidebar, new Rect(SideW - 36, 144, 32, 12), "Stat", Color.clear);
            statusCycleBtn.Label.TextScale = 0.58f;
            statusCycleBtn.Label.TextColor = ModernMenuStyle.GoldSoft;
            statusCycleBtn.OnMouseClick += (s, p) =>
            {
                if (tab == Tab.Dungeons)
                    CycleDungeonStatusFocused();
            };
            statusCycleBtn.Enabled = false;

            favoriteBtn = ModernMenuStyle.MakeButton(sidebar, new Rect(SideW - 52, 156, 48, 12), "★ Favorite", Color.clear);
            favoriteBtn.Label.TextScale = 0.42f;
            favoriteBtn.Label.TextColor = ModernMenuStyle.GoldSoft;
            favoriteBtn.OnMouseClick += (s, p) => ToggleFavoriteFocused();
            favoriteBtn.Enabled = false;

            scrollUpBtn = ModernMenuStyle.MakeButton(sidebar, new Rect(SideW - 14, 27, 11, 12), "▲", Color.clear);
            scrollUpBtn.Label.TextScale = 0.5f;
            scrollUpBtn.Label.TextColor = ModernMenuStyle.GoldSoft;
            scrollUpBtn.OnMouseClick += (s, p) => ScrollList(-1);
            scrollUpBtn.Enabled = false;

            scrollDownBtn = ModernMenuStyle.MakeButton(sidebar, new Rect(SideW - 14, 27 + (VisibleRows - 1) * 15.5f, 11, 12), "▼", Color.clear);
            scrollDownBtn.Label.TextScale = 0.5f;
            scrollDownBtn.Label.TextColor = ModernMenuStyle.GoldSoft;
            scrollDownBtn.OnMouseClick += (s, p) => ScrollList(1);
            scrollDownBtn.Enabled = false;

            collapsedTab = ModernMenuStyle.MakeButton(root, new Rect(2, 80, 16, 40), "▸", ModernMenuStyle.SidebarBg);
            collapsedTab.OnMouseClick += (s, p) =>
            {
                expanded = true;
                RebuildList();
            };
            collapsedTab.Enabled = false;

            Button collapseBtn = ModernMenuStyle.MakeButton(sidebar, new Rect(SideW - 16, 2, 12, 10), "◂", Color.clear);
            collapseBtn.OnMouseClick += (s, p) => { expanded = false; };

            // Rows start below tab chips; leave room for Focus on Me at y=144 (dungeon rows use subtitle line)
            for (int i = 0; i < VisibleRows; i++)
            {
                float y = 27f + i * 15.5f;
                Button row = DaggerfallUI.AddButton(new Rect(3, y, SideW - 18, 14.5f), sidebar);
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

                TextLabel label = ModernMenuStyle.Label(row, new Vector2(2, 1), string.Empty, ModernMenuStyle.BodyText, 0.68f);
                TextLabel sub = ModernMenuStyle.Label(row, new Vector2(2, 7.5f), string.Empty, ModernMenuStyle.MutedText, 0.58f);
                row.Tag = label;
                rows.Add(row);
                rowSubtitles.Add(sub);
            }

            RebuildList();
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
            hintLabel = null;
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
            RefreshHint();
            RefreshFocus();
        }

        int ActiveListCount()
        {
            return tab == Tab.Dungeons ? dungeonEntries.Count : entries.Count;
        }

        void CollectQuestDestinations()
        {
            if (QuestMachine.Instance == null)
                return;
            SiteDetails[] sites = QuestMachine.Instance.GetAllActiveQuestSites();
            if (sites == null)
                return;
            var seen = new HashSet<int>();
            for (int i = 0; i < sites.Length; i++)
            {
                SiteDetails s = sites[i];
                if (string.IsNullOrEmpty(s.locationName))
                    continue;
                if (s.mapId != 0 && !seen.Add(s.mapId))
                    continue;
                entries.Add(new ModernTravelDestEntry
                {
                    RegionName = s.regionName ?? string.Empty,
                    LocationName = s.locationName,
                    MapId = s.mapId
                });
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
                headerLabel.Text = DungeonTrackerStore.TruncateEllipsis(
                    string.Format("{0} ({1})", name, count), 18);
            }
        }

        void RefreshHint()
        {
            if (hintLabel == null)
                return;
            bool dungeons = tab == Tab.Dungeons;
            if (statusCycleBtn != null)
                statusCycleBtn.Enabled = dungeons;
            if (favoriteBtn != null)
                favoriteBtn.Enabled = !dungeons;
            RefreshScrollButtons();
            if (dungeons)
            {
                // Keep hint short so it never collides with the Status chip on the right
                hintLabel.Text = ModernMenuStyle.GamepadPrompt("A Travel  X  B Hide", "Tap · Stat");
            }
            else
            {
                hintLabel.Text = ModernMenuStyle.GamepadPrompt("A Travel  Y ★  B Hide", "Tap · ★ Fav");
            }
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
            RefreshHint();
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

                if (tab == Tab.Dungeons)
                {
                    DungeonTrackEntry d = dungeonEntries[idx];
                    string name = DungeonTrackerStore.TruncateEllipsis(d.LocationName ?? string.Empty, 18);
                    string tag = DungeonTrackerStore.GetStatusTag(d);
                    Color statusCol = DungeonTrackerStore.GetStatusColor(d);
                    if (label != null)
                    {
                        label.Text = name;
                        label.TextColor = focused ? ModernMenuStyle.FocusGold : ModernMenuStyle.BodyText;
                    }
                    if (sub != null)
                    {
                        string ready = DungeonTrackerStore.GetReadinessSubtitle(d);
                        // Tag + readiness on one subtitle line, truncated cleanly
                        string line = string.Format("{0} · {1}", tag, ready);
                        sub.Text = DungeonTrackerStore.TruncateEllipsis(line, 26);
                        sub.TextColor = focused
                            ? Color.Lerp(statusCol, ModernMenuStyle.FocusGold, 0.35f)
                            : statusCol;
                    }
                }
                else
                {
                    ModernTravelDestEntry e = entries[idx];
                    string text = string.IsNullOrEmpty(e.RegionName)
                        ? e.LocationName
                        : string.Format("{0}, {1}", e.LocationName, e.RegionName);
                    text = DungeonTrackerStore.TruncateEllipsis(text, 22);
                    if (label != null)
                    {
                        label.Text = text;
                        label.TextColor = focused ? ModernMenuStyle.FocusGold : ModernMenuStyle.BodyText;
                    }
                    if (sub != null)
                    {
                        sub.Text = string.Empty;
                    }
                }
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

            bool nowFav = ModernTravelDestStore.ToggleFavorite(e.RegionName, e.LocationName, e.MapId);
            string msg = nowFav
                ? string.Format("★ Favorited {0}", e.LocationName)
                : string.Format("Removed {0}", e.LocationName);
            if (ModernQuestToast.Instance != null)
                ModernQuestToast.Show(msg, 3.2f);
            else
                DaggerfallUI.AddHUDText(msg);
            if (tab == Tab.Favorites)
                RebuildList();
        }

        void TravelTo(ModernTravelDestEntry e)
        {
            if (e == null || bound == null || DaggerfallUI.UIManager == null)
                return;

            int pixelId = e.MapId & 0x000fffff;
            DFPosition pos = MapsFile.GetPixelFromPixelID(pixelId);
            try
            {
                var popUp = (DaggerfallTravelPopUp)UIWindowFactory.GetInstanceWithArgs(
                    UIWindowType.TravelPopUp,
                    new object[] { DaggerfallUI.UIManager, DaggerfallUI.UIManager.TopWindow, bound });
                if (popUp == null)
                    return;
                popUp.EndPos = pos;
                DaggerfallUI.UIManager.PushWindow(popUp);
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("ModernWorldMapSidebar travel failed: " + ex.Message);
                DaggerfallUI.AddHUDText("Cannot travel there");
            }
        }
    }
}
