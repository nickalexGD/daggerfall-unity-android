// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Companion overlay for DaggerfallExteriorAutomapWindow:
    /// category filter chips (touch + LB/RB), compact side town directory, pin/clear waypoint (A/X),
    /// directory nav (D-Pad / left stick), map pan/zoom (right stick + LT/RT).
    /// </summary>
    public static class ModernTownMapController
    {
        public enum TownCategory
        {
            All = 0,
            Taverns,
            Shops,
            Guilds,
            Temples,
            Banks,
            Palaces,
            Houses,
            Count
        }

        static readonly string[] CategoryLabels =
        {
            "All", "Taverns", "Shops", "Guilds", "Temples", "Banks", "Palaces", "Houses"
        };

        static readonly string[] ChipLabels =
        {
            "All", "Tavern", "Shop", "Guild", "Temple", "Bank", "Palace", "House"
        };

        // High-contrast building palette — shared with ExteriorAutomap map tiles 1:1.
        static readonly Color32 ColorTavern = new Color32(72, 198, 92, 255);   // Vivid Emerald
        static readonly Color32 ColorShop = new Color32(238, 138, 42, 255);    // Warm Bright Orange
        static readonly Color32 ColorGuild = new Color32(168, 92, 245, 255);   // Royal Violet
        static readonly Color32 ColorTemple = new Color32(64, 206, 238, 255);  // Crisp Sky Cyan
        static readonly Color32 ColorBank = new Color32(246, 214, 58, 255);    // Bright Coin Gold
        static readonly Color32 ColorPalace = new Color32(226, 68, 86, 255);   // Royal Crimson
        static readonly Color32 ColorHouse = new Color32(132, 126, 118, 255);  // Neutral Warm Taupe-Gray

        static readonly Color[] CategoryColors =
        {
            new Color(0.95f, 0.9f, 0.75f),
            ColorTavern,
            ColorShop,
            ColorGuild,
            ColorTemple,
            ColorBank,
            ColorPalace,
            ColorHouse,
        };

        // Compact left panel — max ~26% of the 320-wide NativePanel so the map stays visible on Fold 8.
        // Ends at y=168, just above the opaque bottom controller bar at nativeY=170.
        const float PanelW = 104f;
        const float PanelX = 2f;
        const float PanelY = 2f;
        const float PanelH = 166f;
        const float HeaderH = 12f;
        const float ListTop = 14f;
        const float ListBottomReserve = 15f; // statusLabel only
        const float TextScale = 0.56f;
        const float RowPad = 2.5f;
        const float CubeSize = 5f;
        const int MaxVisibleRows = 12;

        static readonly Color DirectoryBg = new Color(0.03f, 0.05f, 0.10f, 1f);
        static readonly Color DirectoryOutline = new Color(0.95f, 0.78f, 0.35f, 1f);
        static readonly Color ChipActiveBg = new Color(0.55f, 0.42f, 0.12f, 0.95f);
        static readonly Color ChipActiveBorder = new Color(0.98f, 0.82f, 0.35f, 1f);
        static readonly Color ChipInactiveBg = new Color(0.06f, 0.07f, 0.10f, 0.90f);
        static readonly Color ChipInactiveBorder = new Color(0.35f, 0.38f, 0.42f, 0.75f);
        static readonly Color ChipActiveText = new Color(1f, 0.95f, 0.78f, 1f);
        static readonly Color ChipInactiveText = new Color(0.72f, 0.74f, 0.76f, 0.92f);

        struct DirEntry
        {
            public BuildingSummary Summary;
            public int BuildingKey;
            public string Name;
            public string TypeLabel;
            public Vector3 WorldPos;
            public Color SwatchColor;
        }

        struct RowWidgets
        {
            public Panel Row;
            public Panel Cube;
            public TextLabel Label;
        }

        struct FilterChip
        {
            public Button Button;
            public Panel Swatch;
            public TownCategory Category;
        }

        static DaggerfallExteriorAutomapWindow boundWindow;
        static Panel overlayRoot;
        static Panel directoryPanel;
        static Panel listViewport;
        static Panel filterBar;
        static TextLabel tabLabel;
        static TextLabel statusLabel;
        static Panel highlightMarker;
        /// <summary>Diamond pin marker over the TownWaypointStore building on the map.</summary>
        static Panel mapPinMarker;
        static readonly Panel[] mapPinDiamond = new Panel[2];
        static Vector3 selectedWorldPos;
        static bool hasSelectedWorldPos;
        static readonly List<RowWidgets> rowWidgets = new List<RowWidgets>(16);
        static readonly List<FilterChip> filterChips = new List<FilterChip>(8);
        static TownCategory category = TownCategory.All;
        static readonly List<DirEntry> entries = new List<DirEntry>(64);
        static int selectedIndex;
        static int scrollOffset;
        static float cachedRowH = 12f;
        static int cachedVisibleRows = 6;

        public static void Tick(DaggerfallExteriorAutomapWindow window)
        {
            if (window == null)
            {
                Teardown();
                return;
            }

            if (boundWindow != window)
            {
                Teardown();
                Bind(window);
            }

            // Sticky Touch/Gamepad: directory is controller-mode; filter chips stay visible always.
            bool controllerUi = AndroidXboxGamepadAdapter.IsGamepadMode
                && (GamepadMapInput.IsActive || AndroidXboxGamepadAdapter.HasRecentGamepadActivity)
                && !AndroidXboxGamepadAdapter.IsTouchMode
                && !AndroidXboxGamepadAdapter.HasRecentTouchActivity;

            if (directoryPanel != null)
                directoryPanel.Enabled = controllerUi;
            if (statusLabel != null)
                statusLabel.Enabled = controllerUi;
            if (filterBar != null)
                filterBar.Enabled = true;

            if (!controllerUi)
            {
                if (highlightMarker != null)
                    highlightMarker.Enabled = false;
                UpdateMapPinMarker();
                return;
            }

            EnsureRowMetrics();

            if (GamepadMapInput.RecenterPressed)
            {
                window.FocusOnPlayer();
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxR3);
            }

            HandleCategoryTabs();
            HandleDirectoryNav();
            HandleWaypointActions(window);
            HandleMapPanOverride(window);
            RefreshStatus();
            RefreshVisibleRows();
            UpdateHighlightMarker();
            UpdateMapPinMarker();
        }

        static void BuildMapPinMarker()
        {
            // Compact diamond pin over the TownWaypointStore building (automap-plane coords).
            mapPinMarker = new Panel
            {
                Size = new Vector2(10f, 10f),
                BackgroundColor = Color.clear,
                Enabled = false
            };
            overlayRoot.Components.Add(mapPinMarker);

            Color pin = new Color(1f, 0.92f, 0.35f, 0.98f);
            // Two overlapping rotated squares approximated as crossed bars + filled center.
            Panel diagA = new Panel
            {
                BackgroundColor = pin,
                Size = new Vector2(8f, 2.2f),
                Position = new Vector2(1f, 4f)
            };
            Panel diagB = new Panel
            {
                BackgroundColor = pin,
                Size = new Vector2(2.2f, 8f),
                Position = new Vector2(4f, 1f)
            };
            mapPinMarker.Components.Add(diagA);
            mapPinMarker.Components.Add(diagB);
            mapPinDiamond[0] = diagA;
            mapPinDiamond[1] = diagB;
        }

        static void UpdateMapPinMarker()
        {
            if (mapPinMarker == null || overlayRoot == null)
                return;

            TownWaypointStore store = TownWaypointStore.Instance;
            Vector3 worldPos;
            string label;
            float dist;
            if (store == null || !store.TryGetWaypoint(out worldPos, out label, out dist))
            {
                mapPinMarker.Enabled = false;
                return;
            }

            ExteriorAutomap automap = ExteriorAutomap.instance;
            Camera cam = automap != null ? automap.CameraExteriorAutomap : null;
            if (cam == null || automap == null)
            {
                mapPinMarker.Enabled = false;
                return;
            }

            // Convert real world position into automap-plane space before projecting.
            Vector3 automapPos;
            if (!automap.TryGetBuildingAutomapPosition(store.BuildingKey, out automapPos))
                automapPos = automap.WorldToAutomapPosition(worldPos);
            automapPos.y = 0.5f;

            Vector3 vp = cam.WorldToViewportPoint(automapPos);
            if (vp.z <= 0f || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f)
            {
                mapPinMarker.Enabled = false;
                return;
            }

            const float mapX = 1f;
            const float mapY = 1f;
            const float mapW = 318f;
            const float mapH = 169f;
            float localX = mapX + vp.x * mapW;
            float localY = mapY + (1f - vp.y) * mapH;

            float pulse = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 4.5f);
            float size = 10f * pulse;
            mapPinMarker.Enabled = true;
            mapPinMarker.Size = new Vector2(size, size);
            mapPinMarker.Position = new Vector2(localX - size * 0.5f, localY - size * 0.5f);

            float alpha = 0.82f + 0.18f * Mathf.Sin(Time.unscaledTime * 4.5f);
            Color pin = new Color(1f, 0.92f, 0.35f, alpha);
            for (int i = 0; i < mapPinDiamond.Length; i++)
            {
                if (mapPinDiamond[i] != null)
                    mapPinDiamond[i].BackgroundColor = pin;
            }
        }

        public static void OnWindowClose()
        {
            ExteriorAutomap automap = ExteriorAutomap.instance;
            if (automap != null)
            {
                automap.ClearBuildingFilter(refreshTexture: false);
                automap.SetSelectedBuilding(-1);
            }
            Teardown();
        }

        static void Bind(DaggerfallExteriorAutomapWindow window)
        {
            boundWindow = window;
            category = TownCategory.All;
            selectedIndex = -1;
            hasSelectedWorldPos = false;
            scrollOffset = 0;

            // Parent to ModernTopOverlay (ParentPanel, after map render) so buildings never cover UI.
            Panel host = window.ModernTopOverlay != null ? window.ModernTopOverlay : window.NativePanel;
            overlayRoot = new Panel
            {
                Position = Vector2.zero,
                Size = new Vector2(320, 200),
                BackgroundColor = Color.clear
            };
            host.Components.Add(overlayRoot);

            BuildFilterChips();

            directoryPanel = new Panel
            {
                Position = new Vector2(PanelX, PanelY),
                Size = new Vector2(PanelW, PanelH),
                BackgroundColor = DirectoryBg
            };
            directoryPanel.Outline.Enabled = true;
            directoryPanel.Outline.Color = DirectoryOutline;
            overlayRoot.Components.Add(directoryPanel);

            tabLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(3, 2), "All", directoryPanel);
            tabLabel.TextColor = CategoryColors[0];
            tabLabel.ShadowColor = Color.clear;
            tabLabel.TextScale = 0.72f;

            float listH = Mathf.Max(24f, PanelH - ListTop - ListBottomReserve);
            listViewport = new Panel
            {
                Position = new Vector2(2f, ListTop),
                Size = new Vector2(PanelW - 4f, listH),
                BackgroundColor = Color.clear
            };
            directoryPanel.Components.Add(listViewport);

            EnsureRowMetrics();

            // Selection highlight first so row cubes/labels draw above it.
            highlightMarker = new Panel
            {
                Size = new Vector2(listViewport.Size.x, cachedRowH),
                BackgroundColor = new Color(1f, 0.82f, 0.28f, 0.28f),
                Enabled = false
            };
            highlightMarker.Outline.Enabled = true;
            highlightMarker.Outline.Color = new Color(1f, 0.82f, 0.28f, 0.95f);
            listViewport.Components.Add(highlightMarker);

            BuildMapPinMarker();

            BuildRowPool();

            // Compact waypoint status only — filter chips + bottom controller bar cover the rest.
            statusLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(3, PanelH - 12f),
                string.Empty, directoryPanel);
            statusLabel.TextColor = new Color(0.9f, 0.85f, 0.6f);
            statusLabel.ShadowColor = Color.clear;
            statusLabel.TextScale = 0.5f;

            RebuildDirectory();
            RefreshFilterChips();
            ApplyMapBuildingFilter(category);
        }

        static void BuildFilterChips()
        {
            filterChips.Clear();
            // Top strip to the right of directoryPanel (x=2..106) — room for longer shop names in the list.
            const float barX = 110f;
            const float barY = 2f;
            const float barH = 14f;
            const float barW = 206f;
            filterBar = new Panel
            {
                Position = new Vector2(barX, barY),
                Size = new Vector2(barW, barH),
                BackgroundColor = Color.clear
            };
            overlayRoot.Components.Add(filterBar);

            int count = (int)TownCategory.Count;
            float gap = 1.5f;
            float chipW = (barW - gap * (count - 1)) / count;
            float chipH = barH;

            for (int i = 0; i < count; i++)
            {
                TownCategory cat = (TownCategory)i;
                float x = i * (chipW + gap);
                Button btn = DaggerfallUI.AddButton(new Rect(x, 0f, chipW, chipH), filterBar);
                btn.BackgroundColor = ChipInactiveBg;
                btn.Outline.Enabled = true;
                btn.Outline.Color = ChipInactiveBorder;
                btn.Label.Text = ChipLabels[i];
                btn.Label.TextColor = ChipInactiveText;
                btn.Label.ShadowColor = Color.clear;
                btn.Label.TextScale = 0.52f;
                btn.Label.HorizontalAlignment = HorizontalAlignment.Center;
                btn.Label.VerticalAlignment = VerticalAlignment.Middle;

                Panel swatch = new Panel
                {
                    Position = new Vector2(1.5f, (chipH - 3.5f) * 0.5f),
                    Size = new Vector2(3.5f, 3.5f),
                    BackgroundColor = SwatchColorForCategory(cat),
                    Enabled = cat != TownCategory.All
                };
                btn.Components.Add(swatch);

                TownCategory captured = cat;
                btn.OnMouseClick += (s, p) =>
                {
                    SetCategory(captured);
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                };

                filterChips.Add(new FilterChip { Button = btn, Swatch = swatch, Category = cat });
            }
        }

        static Color SwatchColorForCategory(TownCategory cat)
        {
            switch (cat)
            {
                case TownCategory.Taverns: return ColorTavern;
                case TownCategory.Shops: return ColorShop;
                case TownCategory.Guilds: return ColorGuild;
                case TownCategory.Temples: return ColorTemple;
                case TownCategory.Banks: return ColorBank;
                case TownCategory.Palaces: return ColorPalace;
                case TownCategory.Houses: return ColorHouse;
                default: return CategoryColors[0];
            }
        }

        static void RefreshFilterChips()
        {
            for (int i = 0; i < filterChips.Count; i++)
            {
                FilterChip chip = filterChips[i];
                bool active = chip.Category == category;
                if (chip.Button == null)
                    continue;
                chip.Button.BackgroundColor = active ? ChipActiveBg : ChipInactiveBg;
                chip.Button.Outline.Color = active ? ChipActiveBorder : ChipInactiveBorder;
                chip.Button.Label.TextColor = active ? ChipActiveText : ChipInactiveText;
                if (chip.Swatch != null)
                {
                    // Active chip uses gold highlight; inactive keeps the type color swatch.
                    chip.Swatch.Enabled = !active && chip.Category != TownCategory.All;
                    if (chip.Swatch.Enabled)
                        chip.Swatch.BackgroundColor = SwatchColorForCategory(chip.Category);
                }
            }
        }

        static void SetCategory(TownCategory cat)
        {
            if (cat < TownCategory.All || cat >= TownCategory.Count)
                cat = TownCategory.All;
            if (category == cat)
            {
                RefreshFilterChips();
                return;
            }
            category = cat;
            RebuildDirectory();
            RefreshFilterChips();
            ApplyMapBuildingFilter(category);
        }

        static void ApplyMapBuildingFilter(TownCategory cat)
        {
            ExteriorAutomap automap = ExteriorAutomap.instance;
            if (automap == null)
                return;

            if (cat == TownCategory.All)
            {
                automap.ClearBuildingFilter();
                return;
            }

            TownCategory captured = cat;
            automap.SetBuildingFilter(type => BuildingMatchesCategory(type, captured));
        }

        static bool BuildingMatchesCategory(DFLocation.BuildingTypes type, TownCategory cat)
        {
            if (cat == TownCategory.Houses)
            {
                if (RMBLayout.IsResidence(type))
                    return true;
                if (type == DFLocation.BuildingTypes.HouseForSale)
                    return true;
                if (type >= DFLocation.BuildingTypes.House1 && type <= DFLocation.BuildingTypes.House6)
                    return true;
                return false;
            }

            foreach (DFLocation.BuildingTypes t in TypesForCategory(cat))
            {
                if (t == type)
                    return true;
            }
            return false;
        }

        static void EnsureRowMetrics()
        {
            DaggerfallFont font = DaggerfallUI.DefaultFont;
            float glyphH = font != null ? font.GlyphHeight : 8f;
            float textH = Mathf.Max(6f, glyphH * TextScale);
            cachedRowH = textH + RowPad * 2f;

            float listH = listViewport != null ? listViewport.Size.y : (PanelH - ListTop - ListBottomReserve);
            cachedVisibleRows = Mathf.Clamp(Mathf.FloorToInt(listH / cachedRowH), 1, MaxVisibleRows);
        }

        static void BuildRowPool()
        {
            foreach (RowWidgets rw in rowWidgets)
            {
                if (rw.Row != null && listViewport != null)
                    listViewport.Components.Remove(rw.Row);
            }
            rowWidgets.Clear();

            for (int i = 0; i < MaxVisibleRows; i++)
            {
                float rowY = i * cachedRowH;
                Panel row = new Panel
                {
                    Position = new Vector2(0f, rowY),
                    Size = new Vector2(listViewport.Size.x, cachedRowH),
                    BackgroundColor = Color.clear,
                    Enabled = false
                };
                listViewport.Components.Add(row);

                Panel cube = new Panel
                {
                    Position = new Vector2(2f, (cachedRowH - CubeSize) * 0.5f),
                    Size = new Vector2(CubeSize, CubeSize),
                    BackgroundColor = Color.white
                };
                row.Components.Add(cube);

                TextLabel label = DaggerfallUI.AddTextLabel(
                    DaggerfallUI.DefaultFont,
                    new Vector2(CubeSize + 5f, (cachedRowH - (DaggerfallUI.DefaultFont.GlyphHeight * TextScale)) * 0.5f),
                    string.Empty,
                    row);
                label.TextColor = new Color(0.92f, 0.9f, 0.82f);
                label.ShadowColor = Color.clear;
                label.TextScale = TextScale;
                label.VerticalAlignment = VerticalAlignment.None;

                rowWidgets.Add(new RowWidgets { Row = row, Cube = cube, Label = label });
            }
        }

        static void Teardown()
        {
            if (overlayRoot != null && overlayRoot.Parent != null)
            {
                Panel parent = overlayRoot.Parent as Panel;
                if (parent != null)
                    parent.Components.Remove(overlayRoot);
            }
            overlayRoot = null;
            directoryPanel = null;
            listViewport = null;
            filterBar = null;
            tabLabel = null;
            statusLabel = null;
            highlightMarker = null;
            mapPinMarker = null;
            for (int i = 0; i < mapPinDiamond.Length; i++)
                mapPinDiamond[i] = null;
            hasSelectedWorldPos = false;
            boundWindow = null;
            rowWidgets.Clear();
            filterChips.Clear();
            entries.Clear();
            selectedIndex = -1;
            scrollOffset = 0;
            category = TownCategory.All;
        }

        static void HandleCategoryTabs()
        {
            if (GamepadMapInput.FilterPrevPressed)
            {
                TownCategory next = (TownCategory)(((int)category - 1 + (int)TownCategory.Count) % (int)TownCategory.Count);
                SetCategory(next);
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
            else if (GamepadMapInput.FilterNextPressed)
            {
                TownCategory next = (TownCategory)(((int)category + 1) % (int)TownCategory.Count);
                SetCategory(next);
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
        }

        static void HandleDirectoryNav()
        {
            if (entries.Count == 0)
                return;

            int dy = GamepadMapInput.GetCycleDeltaVertical();
            if (dy == 0)
                return;

            if (selectedIndex < 0)
                selectedIndex = 0;
            else
                selectedIndex = Mathf.Clamp(selectedIndex + dy, 0, entries.Count - 1);

            EnsureSelectionVisible();
            CenterOnSelected();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        static void EnsureSelectionVisible()
        {
            if (selectedIndex < 0)
                return;
            if (selectedIndex < scrollOffset)
                scrollOffset = selectedIndex;
            else if (selectedIndex >= scrollOffset + cachedVisibleRows)
                scrollOffset = selectedIndex - cachedVisibleRows + 1;
            scrollOffset = Mathf.Clamp(scrollOffset, 0, Mathf.Max(0, entries.Count - cachedVisibleRows));
        }

        static void HandleWaypointActions(DaggerfallExteriorAutomapWindow window)
        {
            if (GamepadMapInput.SelectPressed)
            {
                // Ensure A is not left hanging for any other handler this frame.
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxA);
                PinSelected();
            }
            else if (GamepadMapInput.FindPressed)
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxX);
                if (TownWaypointStore.Instance != null && TownWaypointStore.Instance.HasWaypoint)
                {
                    TownWaypointStore.Instance.Clear();
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                    RefreshStatus();
                    RefreshVisibleRows();
                    UpdateMapPinMarker();
                }
            }
        }

        static void HandleMapPanOverride(DaggerfallExteriorAutomapWindow window)
        {
            window.ModernPanWithRightStick();
        }

        static void RebuildDirectory()
        {
            entries.Clear();
            selectedIndex = -1;
            hasSelectedWorldPos = false;
            scrollOffset = 0;
            ExteriorAutomap.instance?.SetSelectedBuilding(-1);

            if (GameManager.Instance == null || GameManager.Instance.StreamingWorld == null)
            {
                RefreshVisibleRows();
                UpdateHighlightMarker();
                UpdateMapPinMarker();
                return;
            }

            DaggerfallLocation loc = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
            BuildingDirectory dir = GameManager.Instance.StreamingWorld.GetCurrentBuildingDirectory();
            if (loc == null || dir == null || dir.BuildingCount == 0)
            {
                if (tabLabel != null)
                {
                    tabLabel.Text = string.Format("{0} (0)", CategoryLabels[(int)category]);
                    tabLabel.TextColor = CategoryColors[(int)category];
                }
                RefreshVisibleRows();
                UpdateHighlightMarker();
                UpdateMapPinMarker();
                return;
            }

            DFLocation locationData = dir.LocationData;
            string locName = TextManager.Instance.GetLocalizedLocationName(locationData.MapTableData.MapId, locationData.Name);
            string regionName = TextManager.Instance.GetLocalizedRegionName(locationData.RegionIndex);

            foreach (DFLocation.BuildingTypes type in TypesForCategory(category))
            {
                List<BuildingSummary> buildings = dir.GetBuildingsOfType(type);
                for (int i = 0; i < buildings.Count; i++)
                {
                    BuildingSummary b = buildings[i];
                    string name;
                    try
                    {
                        name = BuildingNames.GetName(b.NameSeed, b.BuildingType, b.FactionId, locName, regionName);
                    }
                    catch
                    {
                        name = TypeLabel(type);
                    }
                    if (string.IsNullOrEmpty(name))
                        name = TypeLabel(type);

                    Vector3 world = QuestPinStore.GetBuildingWorldPosition(loc, b);
                    entries.Add(new DirEntry
                    {
                        Summary = b,
                        BuildingKey = b.buildingKey,
                        Name = name,
                        TypeLabel = TypeLabel(type),
                        WorldPos = world,
                        SwatchColor = ColorForBuildingType(type)
                    });
                }
            }

            entries.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));

            if (tabLabel != null)
            {
                tabLabel.Text = string.Format("{0} ({1})",
                    CategoryLabels[(int)category], entries.Count);
                tabLabel.TextColor = CategoryColors[(int)category];
            }

            if (highlightMarker != null)
                highlightMarker.Enabled = false;

            RefreshVisibleRows();
            UpdateHighlightMarker();
        }

        static void RefreshVisibleRows()
        {
            EnsureRowMetrics();

            // Clip: only show rows that fit inside the viewport.
            for (int i = 0; i < rowWidgets.Count; i++)
            {
                RowWidgets rw = rowWidgets[i];
                int entryIndex = scrollOffset + i;
                bool show = i < cachedVisibleRows && entryIndex >= 0 && entryIndex < entries.Count;

                // Explicit Y from font metrics — never overlap.
                float rowY = i * cachedRowH;
                if (rowY + cachedRowH > listViewport.Size.y + 0.01f)
                    show = false;

                rw.Row.Enabled = show;
                if (!show)
                    continue;

                rw.Row.Position = new Vector2(0f, rowY);
                rw.Row.Size = new Vector2(listViewport.Size.x, cachedRowH);

                DirEntry e = entries[entryIndex];
                rw.Cube.BackgroundColor = e.SwatchColor;
                rw.Cube.Position = new Vector2(2f, (cachedRowH - CubeSize) * 0.5f);
                rw.Cube.Size = new Vector2(CubeSize, CubeSize);

                bool isPinned = TownWaypointStore.Instance != null
                    && TownWaypointStore.Instance.HasWaypoint
                    && TownWaypointStore.Instance.BuildingKey == e.BuildingKey;

                string line = e.Name;
                if (string.IsNullOrEmpty(line))
                    line = e.TypeLabel;
                if (isPinned)
                    line = "* " + line;

                // Label starts at CubeSize+5; budget uses CubeSize+6 so text keeps a 1px right inset
                // inside listViewport and never draws past directoryPanel's right border.
                float maxLabelW = Mathf.Max(4f, listViewport.Size.x - (CubeSize + 6f));
                rw.Label.TextScale = TextScale;
                line = TruncateToPixelWidth(rw.Label, line, maxLabelW);

                rw.Label.Text = line;
                rw.Label.TextColor = isPinned
                    ? new Color(1f, 0.9f, 0.45f, 1f)
                    : new Color(0.92f, 0.9f, 0.82f);
                float textH = DaggerfallUI.DefaultFont.GlyphHeight * TextScale;
                rw.Label.Position = new Vector2(CubeSize + 5f, (cachedRowH - textH) * 0.5f);
            }
        }

        /// <summary>
        /// Truncate using the label's real rendered <see cref="TextLabel.TextWidth"/> after
        /// <see cref="TextLabel.TextScale"/> / <see cref="TextLabel.RefreshLayout"/>.
        /// <para>
        /// Do NOT pass <c>new Vector2(textScale, textScale)</c> into
        /// <see cref="DaggerfallFont.CalculateTextWidth"/> for this: SDF
        /// <c>GetGlyphWidth</c> multiplies by <c>scale.y</c> then divides by <c>scale.x</c>,
        /// cancelling textScale and returning unscaled advance. Classic glyphs ignore the
        /// scale vector entirely. Either way that over-reports width vs
        /// <c>TextLabel.TextWidth = totalWidth * textScale</c>, which was truncating names
        /// like "Andywyr's Quality Equipment Store" while ~30% of the sidebar stayed empty.
        /// </para>
        /// </summary>
        static string TruncateToPixelWidth(TextLabel label, string text, float maxWidth)
        {
            if (string.IsNullOrEmpty(text))
                return text ?? string.Empty;
            if (maxWidth < 4f)
                return string.Empty;
            if (label == null)
                return text;

            label.Text = text;
            if (label.TextWidth <= maxWidth)
                return text;

            const string ellipsis = "..";
            label.Text = ellipsis;
            float ellipsisW = label.TextWidth;
            if (ellipsisW >= maxWidth)
                return ellipsis;

            float budget = maxWidth - ellipsisW;
            int lo = 0;
            int hi = text.Length;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                label.Text = text.Substring(0, mid);
                if (label.TextWidth <= budget)
                    lo = mid;
                else
                    hi = mid - 1;
            }

            if (lo <= 0)
                return ellipsis;
            return text.Substring(0, lo) + ellipsis;
        }

        static void PinSelected()
        {
            if (entries.Count == 0)
                return;

            // A with no row focused yet — select the first entry so pin always does something.
            if (selectedIndex < 0)
            {
                selectedIndex = 0;
                EnsureSelectionVisible();
            }

            if (selectedIndex < 0 || selectedIndex >= entries.Count)
                return;

            if (TownWaypointStore.Instance == null)
            {
                // Bootstrap may not have run yet — create a store so pin never silently fails.
                GameObject host = new GameObject("TownWaypointStore");
                host.AddComponent<TownWaypointStore>();
            }

            if (TownWaypointStore.Instance == null)
                return;

            DirEntry e = entries[selectedIndex];

            // Pressing A again on the already-pinned building clears it.
            if (TownWaypointStore.Instance.HasWaypoint
                && TownWaypointStore.Instance.BuildingKey == e.BuildingKey)
            {
                TownWaypointStore.Instance.Clear();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                RefreshStatus();
                RefreshVisibleRows();
                UpdateMapPinMarker();
                return;
            }

            uint locId = 0;
            string locName = string.Empty;
            BuildingDirectory dir = GameManager.Instance.StreamingWorld != null
                ? GameManager.Instance.StreamingWorld.GetCurrentBuildingDirectory()
                : null;
            if (dir != null)
            {
                locId = dir.LocationID;
                locName = dir.LocationData.Name;
            }

            // Select + center first so footprint highlight is ready, then pin for compass/HUD.
            CenterOnSelected();
            TownWaypointStore.Instance.SetWaypoint(e.Summary, e.Name, e.TypeLabel, e.WorldPos, locId, locName);
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            RefreshStatus();
            RefreshVisibleRows();
            UpdateMapPinMarker();
        }

        static void CenterOnSelected()
        {
            if (boundWindow == null || selectedIndex < 0 || selectedIndex >= entries.Count)
                return;

            DirEntry e = entries[selectedIndex];
            selectedWorldPos = e.WorldPos;
            hasSelectedWorldPos = true;

            // Texture outline on the exact footprint (lightweight rebuild, no nameplate reset).
            ExteriorAutomap.instance?.SetSelectedBuilding(e.BuildingKey);
            boundWindow.ModernCenterOnBuilding(e.BuildingKey, e.WorldPos);
            UpdateHighlightMarker();
            UpdateMapPinMarker();
        }

        static void UpdateHighlightMarker()
        {
            if (highlightMarker == null || listViewport == null)
                return;

            if (selectedIndex < 0 || selectedIndex >= entries.Count)
            {
                highlightMarker.Enabled = false;
                return;
            }

            int visualIndex = selectedIndex - scrollOffset;
            if (visualIndex < 0 || visualIndex >= cachedVisibleRows)
            {
                highlightMarker.Enabled = false;
                return;
            }

            // Same rowY / rowH as the visible row — zero drift while scrolling.
            float rowY = visualIndex * cachedRowH;
            if (rowY + cachedRowH > listViewport.Size.y + 0.01f)
            {
                highlightMarker.Enabled = false;
                return;
            }

            highlightMarker.Enabled = true;
            highlightMarker.Position = new Vector2(0f, rowY);
            highlightMarker.Size = new Vector2(listViewport.Size.x, cachedRowH);
        }

        static void RefreshStatus()
        {
            if (statusLabel == null)
                return;

            string wp = "No waypoint";
            if (TownWaypointStore.Instance != null
                && TownWaypointStore.Instance.TryGetWaypoint(out _, out string label, out float dist))
            {
                wp = string.Format("Pinned: {0}", label);
            }
            // Keep status inside directoryPanel (PanelW) with a small right inset.
            statusLabel.Text = TruncateToPixelWidth(statusLabel, wp, Mathf.Max(4f, PanelW - 6f));
        }

        static Color ColorForBuildingType(DFLocation.BuildingTypes type)
        {
            switch (type)
            {
                case DFLocation.BuildingTypes.Tavern:
                    return ColorTavern;
                case DFLocation.BuildingTypes.GuildHall:
                    return ColorGuild;
                case DFLocation.BuildingTypes.Temple:
                    return ColorTemple;
                case DFLocation.BuildingTypes.Bank:
                    return ColorBank;
                case DFLocation.BuildingTypes.Palace:
                    return ColorPalace;
                case DFLocation.BuildingTypes.Alchemist:
                case DFLocation.BuildingTypes.Armorer:
                case DFLocation.BuildingTypes.Bookseller:
                case DFLocation.BuildingTypes.ClothingStore:
                case DFLocation.BuildingTypes.FurnitureStore:
                case DFLocation.BuildingTypes.GemStore:
                case DFLocation.BuildingTypes.GeneralStore:
                case DFLocation.BuildingTypes.Library:
                case DFLocation.BuildingTypes.PawnShop:
                case DFLocation.BuildingTypes.WeaponSmith:
                    return ColorShop;
                case DFLocation.BuildingTypes.HouseForSale:
                case DFLocation.BuildingTypes.House1:
                case DFLocation.BuildingTypes.House2:
                case DFLocation.BuildingTypes.House3:
                case DFLocation.BuildingTypes.House4:
                case DFLocation.BuildingTypes.House5:
                case DFLocation.BuildingTypes.House6:
                    return ColorHouse;
                default:
                    return ColorHouse;
            }
        }

        static IEnumerable<DFLocation.BuildingTypes> TypesForCategory(TownCategory cat)
        {
            switch (cat)
            {
                case TownCategory.Shops:
                    yield return DFLocation.BuildingTypes.GeneralStore;
                    yield return DFLocation.BuildingTypes.WeaponSmith;
                    yield return DFLocation.BuildingTypes.Armorer;
                    yield return DFLocation.BuildingTypes.Alchemist;
                    yield return DFLocation.BuildingTypes.Bookseller;
                    yield return DFLocation.BuildingTypes.ClothingStore;
                    yield return DFLocation.BuildingTypes.GemStore;
                    yield return DFLocation.BuildingTypes.PawnShop;
                    yield return DFLocation.BuildingTypes.FurnitureStore;
                    yield return DFLocation.BuildingTypes.Library;
                    break;
                case TownCategory.Taverns:
                    yield return DFLocation.BuildingTypes.Tavern;
                    break;
                case TownCategory.Guilds:
                    yield return DFLocation.BuildingTypes.GuildHall;
                    break;
                case TownCategory.Temples:
                    yield return DFLocation.BuildingTypes.Temple;
                    break;
                case TownCategory.Banks:
                    yield return DFLocation.BuildingTypes.Bank;
                    break;
                case TownCategory.Palaces:
                    yield return DFLocation.BuildingTypes.Palace;
                    break;
                case TownCategory.Houses:
                    yield return DFLocation.BuildingTypes.HouseForSale;
                    yield return DFLocation.BuildingTypes.House1;
                    yield return DFLocation.BuildingTypes.House2;
                    yield return DFLocation.BuildingTypes.House3;
                    yield return DFLocation.BuildingTypes.House4;
                    yield return DFLocation.BuildingTypes.House5;
                    yield return DFLocation.BuildingTypes.House6;
                    break;
                default:
                    yield return DFLocation.BuildingTypes.Tavern;
                    yield return DFLocation.BuildingTypes.GeneralStore;
                    yield return DFLocation.BuildingTypes.WeaponSmith;
                    yield return DFLocation.BuildingTypes.Armorer;
                    yield return DFLocation.BuildingTypes.Alchemist;
                    yield return DFLocation.BuildingTypes.Bank;
                    yield return DFLocation.BuildingTypes.Temple;
                    yield return DFLocation.BuildingTypes.GuildHall;
                    yield return DFLocation.BuildingTypes.Library;
                    yield return DFLocation.BuildingTypes.PawnShop;
                    yield return DFLocation.BuildingTypes.ClothingStore;
                    yield return DFLocation.BuildingTypes.Bookseller;
                    yield return DFLocation.BuildingTypes.GemStore;
                    yield return DFLocation.BuildingTypes.FurnitureStore;
                    yield return DFLocation.BuildingTypes.Palace;
                    break;
            }
        }

        static string TypeLabel(DFLocation.BuildingTypes type)
        {
            switch (type)
            {
                case DFLocation.BuildingTypes.Tavern: return "Tavern";
                case DFLocation.BuildingTypes.GeneralStore: return "General Store";
                case DFLocation.BuildingTypes.WeaponSmith: return "Weapon Smith";
                case DFLocation.BuildingTypes.Armorer: return "Armorer";
                case DFLocation.BuildingTypes.Alchemist: return "Alchemist";
                case DFLocation.BuildingTypes.Bank: return "Bank";
                case DFLocation.BuildingTypes.Temple: return "Temple";
                case DFLocation.BuildingTypes.GuildHall: return "Guild";
                case DFLocation.BuildingTypes.Library: return "Library";
                case DFLocation.BuildingTypes.PawnShop: return "Pawn Shop";
                case DFLocation.BuildingTypes.ClothingStore: return "Clothier";
                case DFLocation.BuildingTypes.Bookseller: return "Bookseller";
                case DFLocation.BuildingTypes.GemStore: return "Gem Store";
                case DFLocation.BuildingTypes.FurnitureStore: return "Furniture";
                case DFLocation.BuildingTypes.Palace: return "Palace";
                case DFLocation.BuildingTypes.HouseForSale: return "House For Sale";
                case DFLocation.BuildingTypes.House1:
                case DFLocation.BuildingTypes.House2:
                case DFLocation.BuildingTypes.House3:
                case DFLocation.BuildingTypes.House4:
                case DFLocation.BuildingTypes.House5:
                case DFLocation.BuildingTypes.House6:
                    return "Residence";
                default: return type.ToString();
            }
        }
    }
}
