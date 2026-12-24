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
    /// Left travel-map sidebar: Quests / Recent / Favorites → fast-travel confirmation.
    /// </summary>
    public class ModernWorldMapSidebar : MonoBehaviour
    {
        enum Tab { Quests, Recent, Favorites }

        DaggerfallTravelMapWindow bound;
        Panel root;
        Panel sidebar;
        Panel collapsedTab;
        TextLabel headerLabel;
        TextLabel tabLabel;
        TextLabel hintLabel;
        readonly List<Button> rows = new List<Button>();
        readonly List<ModernTravelDestEntry> entries = new List<ModernTravelDestEntry>();
        readonly GamepadMenuNavigator navigator = new GamepadMenuNavigator();
        Tab tab = Tab.Quests;
        int focusIndex;
        bool expanded = true;
        bool sidebarOwnsInput;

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

            if (sidebar != null)
                sidebar.Enabled = expanded;
            if (collapsedTab != null)
                collapsedTab.Enabled = !expanded;

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxLB)
                || AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB))
            {
                // LB/RB cycle tabs when expanded; when collapsed, expand
                if (!expanded)
                {
                    expanded = true;
                    RebuildList();
                }
                else
                {
                    int delta = AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB) ? 1 : -1;
                    tab = (Tab)(((int)tab + 3 + delta) % 3);
                    focusIndex = 0;
                    RebuildList();
                }
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxLB);
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxRB);
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }

            if (!expanded)
                return;

            RefreshTabLabel();

            if (!sidebarOwnsInput)
                return;

            GamepadMapInput.SuppressVirtualCursor();

            int dx, dy;
            if (navigator.TryGetNavigationStep(out dx, out dy) && dy != 0 && entries.Count > 0)
            {
                focusIndex = (focusIndex + dy + entries.Count) % entries.Count;
                RefreshFocus();
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA) && entries.Count > 0)
            {
                ModernMenuStyle.ConsumeA();
                TravelTo(entries[focusIndex]);
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY))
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

            root = new Panel
            {
                Position = Vector2.zero,
                Size = new Vector2(320, 200),
                BackgroundColor = Color.clear
            };
            map.NativePanel.Components.Add(root);

            float sideW = 90f; // ~28% of 320
            sidebar = new Panel
            {
                Position = new Vector2(2, 14),
                Size = new Vector2(sideW, 170),
                BackgroundColor = ModernMenuStyle.SidebarBg
            };
            sidebar.Outline.Enabled = true;
            sidebar.Outline.Color = ModernMenuStyle.Gold;
            root.Components.Add(sidebar);

            headerLabel = ModernMenuStyle.Label(sidebar, new Vector2(4, 3), "Destinations", ModernMenuStyle.GoldSoft, 0.7f);
            tabLabel = ModernMenuStyle.Label(sidebar, new Vector2(4, 14), string.Empty, ModernMenuStyle.BodyText, 0.6f);
            hintLabel = ModernMenuStyle.Label(sidebar, new Vector2(3, 158), "A Travel  Y ★  B Hide", ModernMenuStyle.MutedText, 0.55f);

            collapsedTab = ModernMenuStyle.MakeButton(root, new Rect(2, 80, 16, 40), "▸", ModernMenuStyle.SidebarBg);
            collapsedTab.OnMouseClick += (s, p) =>
            {
                expanded = true;
                RebuildList();
            };
            collapsedTab.Enabled = false;

            Button collapseBtn = ModernMenuStyle.MakeButton(sidebar, new Rect(sideW - 16, 2, 12, 10), "◂", Color.clear);
            collapseBtn.OnMouseClick += (s, p) => { expanded = false; };

            for (int i = 0; i < 12; i++)
            {
                float y = 26 + i * 10.5f;
                Button row = DaggerfallUI.AddButton(new Rect(3, y, sideW - 6, 10), sidebar);
                row.BackgroundColor = Color.clear;
                int captured = i;
                row.OnMouseClick += (s, p) =>
                {
                    if (captured < entries.Count)
                    {
                        focusIndex = captured;
                        RefreshFocus();
                        TravelTo(entries[focusIndex]);
                    }
                };
                TextLabel label = ModernMenuStyle.Label(row, new Vector2(1, 1), string.Empty, ModernMenuStyle.BodyText, 0.55f);
                row.Tag = label;
                rows.Add(row);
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
            tabLabel = null;
            hintLabel = null;
            rows.Clear();
            entries.Clear();
            bound = null;
            sidebarOwnsInput = false;
        }

        void RebuildList()
        {
            entries.Clear();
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
            }
            if (focusIndex >= entries.Count)
                focusIndex = Mathf.Max(0, entries.Count - 1);
            RefreshTabLabel();
            RefreshFocus();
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

        void RefreshTabLabel()
        {
            if (tabLabel == null)
                return;
            string name = tab == Tab.Quests ? "Quests" : (tab == Tab.Recent ? "Recent" : "Favorites");
            tabLabel.Text = string.Format("{0}  ({1})", name, entries.Count);
        }

        void RefreshFocus()
        {
            for (int i = 0; i < rows.Count; i++)
            {
                Button row = rows[i];
                TextLabel label = row.Tag as TextLabel;
                if (i >= entries.Count)
                {
                    row.Enabled = false;
                    continue;
                }
                row.Enabled = true;
                ModernTravelDestEntry e = entries[i];
                string text = string.IsNullOrEmpty(e.RegionName)
                    ? e.LocationName
                    : string.Format("{0}, {1}", e.LocationName, e.RegionName);
                if (text.Length > 22)
                    text = text.Substring(0, 21) + "…";
                if (label != null)
                {
                    label.Text = text;
                    label.TextColor = i == focusIndex ? ModernMenuStyle.FocusGold : ModernMenuStyle.BodyText;
                }
                row.BackgroundColor = i == focusIndex ? ModernMenuStyle.FocusFill : Color.clear;
            }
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
