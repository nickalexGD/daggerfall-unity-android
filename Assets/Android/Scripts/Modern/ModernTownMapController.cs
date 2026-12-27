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
    /// category filter tabs (LB/RB), side town directory, pin/clear waypoint (A/X),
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

        struct DirEntry
        {
            public BuildingSummary Summary;
            public string Name;
            public string TypeLabel;
            public Vector3 WorldPos;
        }

        static DaggerfallExteriorAutomapWindow boundWindow;
        static Panel overlayRoot;
        static Panel directoryPanel;
        static ListBox directoryList;
        static TextLabel tabLabel;
        static TextLabel hintLabel;
        static TextLabel statusLabel;
        static TownCategory category = TownCategory.All;
        static readonly List<DirEntry> entries = new List<DirEntry>(64);
        static int selectedIndex;
        static Panel highlightMarker;
        static Panel legendPanel;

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
            // Touch mode keeps the full map clear of the left-side panel.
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

            // Left stick / D-Pad → directory; right stick → pan (window); LT/RT → zoom; R3 → Focus on Me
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
        }

        public static void OnWindowClose()
        {
            Teardown();
        }

        static void Bind(DaggerfallExteriorAutomapWindow window)
        {
            boundWindow = window;
            category = TownCategory.All;
            selectedIndex = 0;

            overlayRoot = new Panel
            {
                Position = Vector2.zero,
                Size = new Vector2(320, 200),
                BackgroundColor = Color.clear
            };
            window.NativePanel.Components.Add(overlayRoot);

            // Side directory — room for list + hint + 2-row legend + filter status.
            directoryPanel = new Panel
            {
                Position = new Vector2(2, 18),
                Size = new Vector2(118, 150),
                BackgroundColor = new Color(0.02f, 0.04f, 0.08f, 0.88f)
            };
            directoryPanel.Outline.Enabled = true;
            directoryPanel.Outline.Color = new Color(0.85f, 0.7f, 0.3f, 0.7f);
            overlayRoot.Components.Add(directoryPanel);

            tabLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(4, 3), "All", directoryPanel);
            tabLabel.TextColor = CategoryColors[0];
            tabLabel.ShadowColor = Color.clear;
            tabLabel.TextScale = 0.8f;

            // Fewer visible rows + larger spacing so glyphs never stack on top of each other.
            directoryList = new ListBox
            {
                Position = new Vector2(3, 15),
                Size = new Vector2(112, 88),
                RowsDisplayed = 6,
                RowSpacing = 4,
                TextScale = 0.68f,
                SelectedTextColor = new Color(1f, 0.9f, 0.45f),
                ShadowColor = Color.clear
                // Navigation is owned by ModernTownMapController (not ListBox D-Pad)
            };
            directoryPanel.Components.Add(directoryList);

            hintLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(4, 105),
                "D-Pad List · A Pin · X Clear", directoryPanel);
            hintLabel.TextColor = new Color(0.75f, 0.8f, 0.85f);
            hintLabel.ShadowColor = Color.clear;
            hintLabel.TextScale = 0.62f;

            // Compact building color legend matching DFU exterior automap paints.
            // Two rows so "Tavern" / "Guild" spell out fully and align with color cubes.
            legendPanel = new Panel
            {
                Position = new Vector2(3, 116),
                Size = new Vector2(110, 22),
                BackgroundColor = new Color(0.04f, 0.05f, 0.07f, 0.55f)
            };
            directoryPanel.Components.Add(legendPanel);
            AddLegendSwatch(legendPanel, 2, 2, DaggerfallUnity.Settings.AutomapTavernColor, "Tavern");
            AddLegendSwatch(legendPanel, 56, 2, DaggerfallUnity.Settings.AutomapShopColor, "Shop");
            AddLegendSwatch(legendPanel, 2, 12, DaggerfallUnity.Settings.AutomapTempleColor, "Guild");
            AddLegendSwatch(legendPanel, 56, 12, DaggerfallUnity.Settings.AutomapHouseColor, "House");

            // Status lives inside the directory panel (not the chrome caption row) so it
            // never stacks under the unified opaque bottom controller bar / compass.
            statusLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(3, 140),
                string.Empty, directoryPanel);
            statusLabel.TextColor = new Color(0.9f, 0.85f, 0.6f);
            statusLabel.ShadowColor = Color.clear;
            statusLabel.TextScale = 0.55f;

            highlightMarker = new Panel
            {
                Size = new Vector2(10, 10),
                BackgroundColor = new Color(1f, 0.82f, 0.28f, 0.35f),
                Enabled = false
            };
            highlightMarker.Outline.Enabled = true;
            highlightMarker.Outline.Color = new Color(1f, 0.82f, 0.28f, 0.95f);
            overlayRoot.Components.Add(highlightMarker);

            RebuildDirectory();
        }

        static void AddLegendSwatch(Panel parent, float x, float y, Color color, string label)
        {
            // Vertically align the 5px cube with the label on the Fold 8.
            Panel swatch = new Panel
            {
                Position = new Vector2(x, y + 2),
                Size = new Vector2(5, 5),
                BackgroundColor = color
            };
            parent.Components.Add(swatch);
            TextLabel lbl = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(x + 7, y), label, parent);
            lbl.TextColor = new Color(0.85f, 0.85f, 0.8f);
            lbl.ShadowColor = Color.clear;
            lbl.TextScale = 0.55f;
            lbl.VerticalAlignment = VerticalAlignment.None;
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
            directoryList = null;
            tabLabel = null;
            hintLabel = null;
            statusLabel = null;
            legendPanel = null;
            highlightMarker = null;
            boundWindow = null;
            entries.Clear();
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
            if (directoryList == null || entries.Count == 0)
                return;

            int dy = GamepadMapInput.GetCycleDeltaVertical();
            if (dy != 0)
            {
                selectedIndex = Mathf.Clamp(selectedIndex + dy, 0, entries.Count - 1);
                directoryList.SelectIndex(selectedIndex);
                directoryList.ScrollToSelected();
                CenterOnSelected();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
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
            // Right stick pans (left stick reserved for directory). Window still handles left-stick
            // pan when no directory focus — suppress duplicate by only adding right-stick delta here.
            // Actual camera access is through window.ModernPanCamera if exposed.
            window.ModernPanWithRightStick();
        }

        static void RebuildDirectory()
        {
            entries.Clear();
            if (directoryList != null)
                directoryList.ClearItems();

            // Tab caption updated after entries are built so All (17) reflects building count.

            if (GameManager.Instance == null || GameManager.Instance.StreamingWorld == null)
                return;

            DaggerfallLocation loc = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
            BuildingDirectory dir = GameManager.Instance.StreamingWorld.GetCurrentBuildingDirectory();
            if (loc == null || dir == null || dir.BuildingCount == 0)
            {
                if (directoryList != null)
                    directoryList.AddItem("(no buildings)");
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
                        WorldPos = world
                    });
                }
            }

            entries.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));

            for (int i = 0; i < entries.Count; i++)
            {
                // Prefer the building name alone; type is implied by category / legend.
                string line = entries[i].Name;
                if (string.IsNullOrEmpty(line))
                    line = entries[i].TypeLabel;
                if (line.Length > 22)
                    line = line.Substring(0, 21) + "..";
                directoryList.AddItem(line);
            }

            if (entries.Count == 0)
                directoryList.AddItem("(none in category)");

            if (tabLabel != null)
            {
                tabLabel.Text = string.Format("{0} ({1})",
                    CategoryLabels[(int)category], entries.Count);
                tabLabel.TextColor = CategoryColors[(int)category];
            }

            // Keep the map centered on the player when first opened / category rebuilt.
            // Only pan to a directory entry when the user actually navigates (HandleDirectoryNav).
            selectedIndex = -1;
            if (directoryList != null)
                directoryList.SelectNone();
            if (highlightMarker != null)
                highlightMarker.Enabled = false;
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
            if (highlightMarker == null || boundWindow == null)
                return;
            if (selectedIndex < 0 || selectedIndex >= entries.Count)
            {
                highlightMarker.Enabled = false;
                return;
            }

            // Position the gold box over the selected directory row (not a stray 10×10 at origin).
            if (directoryPanel != null && directoryList != null)
            {
                float rowH = directoryList.Size.y / Mathf.Max(1, directoryList.RowsDisplayed);
                int visualIndex = selectedIndex;
                if (directoryList.ScrollIndex > 0)
                    visualIndex = selectedIndex - directoryList.ScrollIndex;
                if (visualIndex < 0 || visualIndex >= directoryList.RowsDisplayed)
                {
                    highlightMarker.Enabled = false;
                    return;
                }

                highlightMarker.Enabled = true;
                highlightMarker.Position = new Vector2(
                    directoryPanel.Position.x + 1f,
                    directoryPanel.Position.y + 14f + visualIndex * rowH);
                highlightMarker.Size = new Vector2(directoryPanel.Size.x - 2f, Mathf.Max(8f, rowH));
            }
            else
            {
                highlightMarker.Enabled = false;
            }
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
            statusLabel.Text = string.Format("[LB/RB] {0}   {1}", CategoryLabels[(int)category], wp);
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
