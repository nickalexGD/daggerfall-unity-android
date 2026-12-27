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
    /// category filter tabs (LB/RB), compact side town directory, pin/clear waypoint (A/X),
    /// directory nav (D-Pad / left stick), map pan/zoom (right stick + LT/RT).
    /// </summary>
    public static class ModernTownMapController
    {
        public enum TownCategory
        {
            All = 0,
            Shops,
            Taverns,
            Guilds,
            Temples,
            Banks,
            Palaces,
            Count
        }

        static readonly string[] CategoryLabels =
        {
            "All", "Shops", "Taverns", "Guilds", "Temples", "Banks", "Palaces"
        };

        static readonly Color[] CategoryColors =
        {
            new Color(0.95f, 0.9f, 0.75f),
            new Color(0.95f, 0.82f, 0.45f),
            new Color(0.55f, 0.85f, 0.45f),
            new Color(0.75f, 0.55f, 1f),
            new Color(0.55f, 0.75f, 1f),
            new Color(1f, 0.85f, 0.35f),
            new Color(1f, 0.7f, 0.55f),
        };

        // Compact left panel — max ~26% of the 320-wide NativePanel so the map stays visible on Fold 8.
        const float PanelW = 82f;
        const float PanelX = 2f;
        const float PanelY = 16f;
        const float PanelH = 154f;
        const float HeaderH = 12f;
        const float ListTop = 14f;
        const float ListBottomReserve = 52f; // hint + legend + status
        const float TextScale = 0.62f;
        const float RowPad = 2.5f;
        const float CubeSize = 5f;
        const int MaxVisibleRows = 8;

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

        static DaggerfallExteriorAutomapWindow boundWindow;
        static Panel overlayRoot;
        static Panel directoryPanel;
        static Panel listViewport;
        static TextLabel tabLabel;
        static TextLabel hintLabel;
        static TextLabel statusLabel;
        static Panel highlightMarker;
        static Panel legendPanel;
        static readonly List<RowWidgets> rowWidgets = new List<RowWidgets>(16);
        static readonly List<LegendRow> legendRows = new List<LegendRow>(4);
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

            // Sticky Touch/Gamepad: only show the directory overlay while actively in controller mode.
            bool controllerUi = AndroidXboxGamepadAdapter.IsGamepadMode
                && (GamepadMapInput.IsActive || AndroidXboxGamepadAdapter.HasRecentGamepadActivity)
                && !AndroidXboxGamepadAdapter.IsTouchMode
                && !AndroidXboxGamepadAdapter.HasRecentTouchActivity;

            if (directoryPanel != null)
                directoryPanel.Enabled = controllerUi;
            if (statusLabel != null)
                statusLabel.Enabled = controllerUi;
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
            Teardown();
        }

        static void Bind(DaggerfallExteriorAutomapWindow window)
        {
            boundWindow = window;
            category = TownCategory.All;
            selectedIndex = -1;
            scrollOffset = 0;

            overlayRoot = new Panel
            {
                Position = Vector2.zero,
                Size = new Vector2(320, 200),
                BackgroundColor = Color.clear
            };
            window.NativePanel.Components.Add(overlayRoot);

            directoryPanel = new Panel
            {
                Position = new Vector2(PanelX, PanelY),
                Size = new Vector2(PanelW, PanelH),
                BackgroundColor = new Color(0.02f, 0.04f, 0.08f, 0.82f)
            };
            directoryPanel.Outline.Enabled = true;
            directoryPanel.Outline.Color = new Color(0.85f, 0.7f, 0.3f, 0.75f);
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
                BackgroundColor = new Color(0.04f, 0.05f, 0.07f, 0.55f)
            };
            directoryPanel.Components.Add(legendPanel);
            BuildLegend();

            statusLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(3, PanelH - 12f),
                string.Empty, directoryPanel);
            statusLabel.TextColor = new Color(0.9f, 0.85f, 0.6f);
            statusLabel.ShadowColor = Color.clear;
            statusLabel.TextScale = 0.5f;

            RebuildDirectory();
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
            if (overlayRoot != null && boundWindow != null && overlayRoot.Parent != null)
            {
                Panel parent = overlayRoot.Parent as Panel;
                if (parent != null)
                    parent.Components.Remove(overlayRoot);
            }
            overlayRoot = null;
            directoryPanel = null;
            listViewport = null;
            tabLabel = null;
            hintLabel = null;
            statusLabel = null;
            legendPanel = null;
            highlightMarker = null;
            boundWindow = null;
            rowWidgets.Clear();
            legendRows.Clear();
            entries.Clear();
            selectedIndex = -1;
            scrollOffset = 0;
        }

        static void HandleCategoryTabs()
        {
            if (GamepadMapInput.FilterPrevPressed)
            {
                category = (TownCategory)(((int)category - 1 + (int)TownCategory.Count) % (int)TownCategory.Count);
                RebuildDirectory();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
            else if (GamepadMapInput.FilterNextPressed)
            {
                category = (TownCategory)(((int)category + 1) % (int)TownCategory.Count);
                RebuildDirectory();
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
                if (line.Length > 14)
                    line = line.Substring(0, 13) + "..";

                rw.Label.Text = line;
                rw.Label.TextScale = TextScale;
                float textH = DaggerfallUI.DefaultFont.GlyphHeight * TextScale;
                rw.Label.Position = new Vector2(CubeSize + 5f, (cachedRowH - textH) * 0.5f);
            }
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
                default: return type.ToString();
            }
        }
    }
}
