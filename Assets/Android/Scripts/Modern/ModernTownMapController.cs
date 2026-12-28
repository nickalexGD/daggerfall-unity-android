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

        static readonly Color[] CategoryColors =
        {
            new Color(0.95f, 0.9f, 0.75f),
            new Color(0.55f, 0.85f, 0.45f),
            new Color(0.95f, 0.82f, 0.45f),
            new Color(0.75f, 0.55f, 1f),
            new Color(0.55f, 0.75f, 1f),
            new Color(1f, 0.85f, 0.35f),
            new Color(1f, 0.7f, 0.55f),
            new Color(0.85f, 0.78f, 0.65f),
        };

        // Compact left panel — max ~26% of the 320-wide NativePanel so the map stays visible on Fold 8.
        // PanelY + PanelH = 168 ends cleanly above nativeY=169 (bottom controller bar).
        const float PanelW = 82f;
        const float PanelX = 2f;
        const float PanelY = 16f;
        const float PanelH = 152f;
        const float HeaderH = 12f;
        const float ListTop = 14f;
        const float ListBottomReserve = 52f; // hint + legend + status
        const float TextScale = 0.62f;
        const float RowPad = 2.5f;
        const float CubeSize = 5f;
        const int MaxVisibleRows = 8;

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

        struct LegendRow
        {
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
        static TextLabel hintLabel;
        static TextLabel statusLabel;
        static Panel highlightMarker;
        static Panel legendPanel;
        static readonly List<RowWidgets> rowWidgets = new List<RowWidgets>(16);
        static readonly List<LegendRow> legendRows = new List<LegendRow>(4);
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
        }

        public static void OnWindowClose()
        {
            ExteriorAutomap automap = ExteriorAutomap.instance;
            if (automap != null)
                automap.ClearBuildingFilter(refreshTexture: false);
            Teardown();
        }

        static void Bind(DaggerfallExteriorAutomapWindow window)
        {
            boundWindow = window;
            category = TownCategory.All;
            selectedIndex = -1;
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

            BuildRowPool();

            float afterList = ListTop + listH + 2f;
            hintLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(3, afterList),
                "D-Pad List · A Pin · X Clear", directoryPanel);
            hintLabel.TextColor = new Color(0.75f, 0.8f, 0.85f);
            hintLabel.ShadowColor = Color.clear;
            hintLabel.TextScale = 0.52f;

            // Compact 2-column legend with explicit row metrics (cube centered on label).
            legendPanel = new Panel
            {
                Position = new Vector2(2f, afterList + 10f),
                Size = new Vector2(PanelW - 4f, 22f),
                BackgroundColor = new Color(0.05f, 0.07f, 0.13f, 1f)
            };
            directoryPanel.Components.Add(legendPanel);
            BuildLegend();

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
            // Top strip to the right of Focus on Me (x≈3..75).
            const float barX = 118f;
            const float barY = 2f;
            const float barH = 14f;
            const float barW = 200f;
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
                btn.Label.TextScale = 0.48f;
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
                case TownCategory.Taverns:
                    return DaggerfallUnity.Settings.AutomapTavernColor;
                case TownCategory.Shops:
                case TownCategory.Banks:
                    return DaggerfallUnity.Settings.AutomapShopColor;
                case TownCategory.Guilds:
                case TownCategory.Temples:
                    return DaggerfallUnity.Settings.AutomapTempleColor;
                case TownCategory.Palaces:
                case TownCategory.Houses:
                    return DaggerfallUnity.Settings.AutomapHouseColor;
                default:
                    return CategoryColors[0];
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

        static void BuildLegend()
        {
            legendRows.Clear();
            legendPanel.Components.Clear();

            // Two columns × two rows, metrics driven so cubes never drift from labels.
            string[] labels = { "Tavern", "Shop", "Guild", "House" };
            Color[] colors =
            {
                DaggerfallUnity.Settings.AutomapTavernColor,
                DaggerfallUnity.Settings.AutomapShopColor,
                DaggerfallUnity.Settings.AutomapTempleColor,
                DaggerfallUnity.Settings.AutomapHouseColor
            };

            DaggerfallFont font = DaggerfallUI.DefaultFont;
            float glyphH = font != null ? font.GlyphHeight : 8f;
            float legendScale = 0.5f;
            float textH = glyphH * legendScale;
            float rowH = textH + 3f;
            float colW = legendPanel.Size.x * 0.5f;

            for (int i = 0; i < 4; i++)
            {
                int col = i % 2;
                int row = i / 2;
                float rowY = 1f + row * rowH;
                float colX = 2f + col * colW;
                float cubeY = rowY + (rowH - CubeSize) * 0.5f;

                Panel cube = new Panel
                {
                    Position = new Vector2(colX, cubeY),
                    Size = new Vector2(CubeSize, CubeSize),
                    BackgroundColor = colors[i]
                };
                legendPanel.Components.Add(cube);

                TextLabel label = DaggerfallUI.AddTextLabel(
                    DaggerfallUI.DefaultFont,
                    new Vector2(colX + CubeSize + 2f, rowY + (rowH - textH) * 0.5f),
                    labels[i],
                    legendPanel);
                label.TextColor = new Color(0.85f, 0.85f, 0.8f);
                label.ShadowColor = Color.clear;
                label.TextScale = legendScale;
                label.VerticalAlignment = VerticalAlignment.None;

                legendRows.Add(new LegendRow { Cube = cube, Label = label });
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
            hintLabel = null;
            statusLabel = null;
            legendPanel = null;
            highlightMarker = null;
            boundWindow = null;
            rowWidgets.Clear();
            legendRows.Clear();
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
                PinSelected();
            }
            else if (GamepadMapInput.FindPressed)
            {
                if (TownWaypointStore.Instance != null)
                {
                    TownWaypointStore.Instance.Clear();
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                    RefreshStatus();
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
            scrollOffset = 0;

            if (GameManager.Instance == null || GameManager.Instance.StreamingWorld == null)
            {
                RefreshVisibleRows();
                UpdateHighlightMarker();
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

                    Vector3 world = loc.transform.TransformPoint(b.Position);
                    entries.Add(new DirEntry
                    {
                        Summary = b,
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

                string line = e.Name;
                if (string.IsNullOrEmpty(line))
                    line = e.TypeLabel;
                float maxLabelW = Mathf.Max(4f, listViewport.Size.x - (CubeSize + 7f));
                line = TruncateToPixelWidth(line, maxLabelW, TextScale);

                rw.Label.Text = line;
                rw.Label.TextScale = TextScale;
                float textH = DaggerfallUI.DefaultFont.GlyphHeight * TextScale;
                rw.Label.Position = new Vector2(CubeSize + 5f, (cachedRowH - textH) * 0.5f);
            }
        }

        /// <summary>
        /// Pixel-width-aware truncation matching ModernWorldMapSidebar — use full row width
        /// instead of a hardcoded character cutoff that left half the sidebar empty.
        /// </summary>
        static string TruncateToPixelWidth(string text, float maxWidth, float textScale)
        {
            if (string.IsNullOrEmpty(text))
                return text ?? string.Empty;
            if (maxWidth < 4f)
                return string.Empty;

            DaggerfallFont font = DaggerfallUI.DefaultFont;
            if (font == null)
                return text;

            Vector2 scale = new Vector2(textScale, textScale);
            if (font.CalculateTextWidth(text, scale) <= maxWidth)
                return text;

            const string ellipsis = "..";
            float ellipsisW = font.CalculateTextWidth(ellipsis, scale);
            if (ellipsisW >= maxWidth)
                return ellipsis;

            float budget = maxWidth - ellipsisW;
            int lo = 0;
            int hi = text.Length;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                float w = font.CalculateTextWidth(text.Substring(0, mid), scale);
                if (w <= budget)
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
            if (selectedIndex < 0 || selectedIndex >= entries.Count || TownWaypointStore.Instance == null)
                return;

            DirEntry e = entries[selectedIndex];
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

            TownWaypointStore.Instance.SetWaypoint(e.Summary, e.Name, e.TypeLabel, e.WorldPos, locId, locName);
            CenterOnSelected();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            RefreshStatus();
        }

        static void CenterOnSelected()
        {
            if (boundWindow == null || selectedIndex < 0 || selectedIndex >= entries.Count)
                return;
            boundWindow.ModernCenterOnWorldPosition(entries[selectedIndex].WorldPos);
            UpdateHighlightMarker();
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
                wp = string.Format("Pin: {0}  {1:0}m", label, dist);
            }
            statusLabel.Text = string.Format("[LB/RB] {0}  {1}", CategoryLabels[(int)category], wp);
        }

        static Color ColorForBuildingType(DFLocation.BuildingTypes type)
        {
            switch (type)
            {
                case DFLocation.BuildingTypes.Tavern:
                    return DaggerfallUnity.Settings.AutomapTavernColor;
                case DFLocation.BuildingTypes.GuildHall:
                case DFLocation.BuildingTypes.Temple:
                    return DaggerfallUnity.Settings.AutomapTempleColor;
                case DFLocation.BuildingTypes.Palace:
                case DFLocation.BuildingTypes.HouseForSale:
                case DFLocation.BuildingTypes.House1:
                case DFLocation.BuildingTypes.House2:
                case DFLocation.BuildingTypes.House3:
                case DFLocation.BuildingTypes.House4:
                case DFLocation.BuildingTypes.House5:
                case DFLocation.BuildingTypes.House6:
                    return DaggerfallUnity.Settings.AutomapHouseColor;
                default:
                    // Shops / banks / libraries share the shop paint.
                    return DaggerfallUnity.Settings.AutomapShopColor;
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
