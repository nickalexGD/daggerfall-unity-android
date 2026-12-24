// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Weather;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Controller-friendly visual playtest / showcase menu:
    /// instant location teleports, live time-of-day, and weather toggles.
    /// </summary>
    public class VisualShowcaseWindow : DaggerfallPopupWindow
    {
        static readonly Color FocusGold = new Color(1f, 0.82f, 0.28f, 0.98f);
        static readonly Color FocusFill = new Color(1f, 0.82f, 0.28f, 0.22f);
        static readonly Color ButtonIdleBg = new Color(0.1f, 0.12f, 0.18f, 0.9f);
        static readonly Color ButtonIdleOutline = new Color(0.45f, 0.5f, 0.55f, 0.7f);

        Panel panel;
        TextLabel titleLabel;
        TextLabel statusLabel;
        TextLabel hintLabel;
        readonly System.Collections.Generic.List<Button> focusButtons = new System.Collections.Generic.List<Button>();
        readonly System.Collections.Generic.List<BaseScreenComponent> focusables = new System.Collections.Generic.List<BaseScreenComponent>();
        readonly GamepadMenuNavigator navigator = new GamepadMenuNavigator();
        int focusIndex;
        bool gamepadFocusActive;

        public VisualShowcaseWindow(IUserInterfaceManager uiManager)
            : base(uiManager)
        {
            AllowCancel = true;
        }

        protected override void Setup()
        {
            ParentPanel.BackgroundColor = ScreenDimColor;

            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            float width = unfolded ? 300f : 292f;
            float height = unfolded ? 182f : 180f;

            panel = new Panel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Middle,
                Size = new Vector2(width, height),
                BackgroundColor = new Color(0.04f, 0.05f, 0.09f, 0.95f)
            };
            panel.Outline.Enabled = true;
            panel.Outline.Color = new Color(0.9f, 0.75f, 0.3f, 0.85f);
            NativePanel.Components.Add(panel);

            titleLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, 4), "Visual Showcase / Playtest", panel);
            titleLabel.TextColor = new Color(0.98f, 0.9f, 0.55f);
            titleLabel.ShadowColor = Color.clear;

            // Section A — Instant Location Teleports
            AddSectionHeader(8, 18, "A — Instant Location Teleports");
            AddActionButton(10, 30, 90, 14, "Large City — Daggerfall", () => TeleportToLocation("Daggerfall", "Daggerfall", false));
            AddActionButton(104, 30, 90, 14, "Town — Gothway", () => TeleportToLocation("Daggerfall", "Gothway Garden", false));
            AddActionButton(198, 30, 90, 14, "Town Terrain", () => TeleportToTownTerrainPreview());
            AddActionButton(10, 46, 78, 14, "Dungeon Entrance", () => TeleportToDungeonEntrance());
            AddActionButton(90, 46, 72, 14, "Cycle Entrance", () => CycleDungeonEntranceStyle());
            AddActionButton(164, 46, 58, 14, "Enter Dungeon", () => TeleportToLocation("Daggerfall", "Privateer's Hold", true));
            AddActionButton(224, 46, 63, 14, "City Tavern", () => TeleportToTavernInterior());

            // Section B — Time of Day
            AddSectionHeader(8, 66, "B — Live Time of Day");
            AddActionButton(10, 78, 66, 14, "Dawn 06:00", () => SetTimeOfDay(6, 0));
            AddActionButton(80, 78, 66, 14, "Noon 12:00", () => SetTimeOfDay(12, 0));
            AddActionButton(150, 78, 66, 14, "Sunset 18:30", () => SetTimeOfDay(18, 30));
            AddActionButton(220, 78, 66, 14, "Night 23:00", () => SetTimeOfDay(23, 0));

            // Section C — Weather
            AddSectionHeader(8, 98, "C — Live Weather");
            AddActionButton(10, 110, 44, 14, "Sunny", () => SetWeather(WeatherType.Sunny));
            AddActionButton(56, 110, 52, 14, "Overcast", () => SetWeather(WeatherType.Overcast));
            AddActionButton(110, 110, 40, 14, "Fog", () => SetWeather(WeatherType.Fog));
            AddActionButton(152, 110, 40, 14, "Rain", () => SetWeather(WeatherType.Rain));
            AddActionButton(194, 110, 48, 14, "Thunder", () => SetWeather(WeatherType.Thunder));
            AddActionButton(244, 110, 40, 14, "Snow", () => SetWeather(WeatherType.Snow));

            // Phase 3 — Armory & Story Preview (compact, optional)
            AddSectionHeader(8, 128, "D — Phase 3 Armory & Story Preview");
            AddActionButton(10, 140, 100, 12, "Equip Next Retro Blade", () =>
            {
                if (UniqueLootManager.Instance != null)
                    UniqueLootManager.Instance.EquipPreviewNextBlade();
                else
                    DaggerfallUI.AddHUDText("Unique loot not ready.");
            });
            AddActionButton(114, 140, 108, 12, "Open Chronicle & Contracts", () =>
            {
                uiManager.PushWindow(new ModernChronicleWindow(uiManager));
            });
            // Explicit close — always focusable so D-pad can reach it
            AddActionButton(226, 140, 61, 12, "Close", () => CloseWindow());

            statusLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, 154), string.Empty, panel);
            statusLabel.TextColor = new Color(0.75f, 0.88f, 1f);
            statusLabel.ShadowColor = Color.clear;
            statusLabel.TextScale = 0.65f;
            statusLabel.WrapText = true;
            statusLabel.WrapWords = true;
            statusLabel.MaxWidth = (int)(width - 16);

            hintLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, height - 12),
                "A Activate   B Back   D-Pad/Stick Navigate   Touch taps work", panel);
            hintLabel.TextColor = new Color(0.65f, 0.7f, 0.75f);
            hintLabel.ShadowColor = Color.clear;
            hintLabel.TextScale = 0.65f;

            focusables.Clear();
            for (int i = 0; i < focusButtons.Count; i++)
                focusables.Add(focusButtons[i]);

            focusIndex = 0;
            gamepadFocusActive = false;
            navigator.Reset();
            ApplyFocusHighlight();
            RefreshStatus();
        }

        void AddSectionHeader(float x, float y, string text)
        {
            TextLabel h = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(x, y), text, panel);
            h.TextColor = new Color(0.7f, 0.85f, 1f);
            h.ShadowColor = Color.clear;
            h.TextScale = 0.75f;
        }

        void AddActionButton(float x, float y, float w, float h, string label, System.Action action)
        {
            Button b = DaggerfallUI.AddButton(new Vector2(x, y), new Vector2(w, h), panel);
            b.Label.Text = label;
            b.Label.TextScale = 0.65f;
            b.Label.TextColor = new Color(0.95f, 0.93f, 0.85f);
            b.Label.ShadowColor = Color.clear;
            b.BackgroundColor = ButtonIdleBg;
            b.Outline.Enabled = true;
            b.Outline.Color = ButtonIdleOutline;
            b.UseFocus = true;
            b.HasFocusOutlineColor = FocusGold;
            b.LostFocusOutlineColor = ButtonIdleOutline;
            System.Action captured = action;
            int buttonIndex = focusButtons.Count;
            b.OnMouseClick += (s, p) =>
            {
                // Direct touch / mouse — select this button and fire without fighting gamepad focus
                focusIndex = buttonIndex;
                gamepadFocusActive = AndroidXboxGamepadAdapter.IsGamepadMode;
                ApplyFocusHighlight();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                if (captured != null)
                    captured();
                RefreshStatus();
            };
            focusButtons.Add(b);
        }

        public override void Update()
        {
            base.Update();
            HandleGamepadNavigation();
            RefreshStatus();
        }

        void HandleGamepadNavigation()
        {
            if (focusButtons.Count == 0)
                return;

            // Touch mode: clear gamepad highlight so direct taps aren't visually contested
            if (AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity)
            {
                if (gamepadFocusActive)
                {
                    gamepadFocusActive = false;
                    ClearFocusHighlight();
                }
                return;
            }

            if (!AndroidXboxGamepadAdapter.IsGamepadConnected && !AndroidXboxGamepadAdapter.HasRecentGamepadActivity)
                return;

            if (!gamepadFocusActive)
            {
                gamepadFocusActive = true;
                if (focusIndex < 0 || focusIndex >= focusButtons.Count)
                    focusIndex = 0;
                ApplyFocusHighlight();
                navigator.Reset();
            }

            GamepadMapInput.SuppressVirtualCursor();

            int dx, dy;
            if (navigator.TryGetNavigationStep(out dx, out dy))
            {
                int next = GamepadMenuNavigator.FindNextIndex(focusables, focusIndex, dx, dy, wrap: true);
                if (next != focusIndex)
                {
                    focusIndex = next;
                    ApplyFocusHighlight();
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                }
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
            {
                if (focusIndex >= 0 && focusIndex < focusButtons.Count && focusButtons[focusIndex] != null)
                {
                    focusButtons[focusIndex].TriggerMouseClick();
                }
            }
        }

        void ApplyFocusHighlight()
        {
            for (int i = 0; i < focusButtons.Count; i++)
            {
                Button b = focusButtons[i];
                if (b == null)
                    continue;
                bool on = gamepadFocusActive && i == focusIndex;
                b.Outline.Enabled = true;
                b.Outline.Color = on ? FocusGold : ButtonIdleOutline;
                b.BackgroundColor = on ? FocusFill : ButtonIdleBg;
                if (on)
                    SetFocus(b);
            }
        }

        void ClearFocusHighlight()
        {
            for (int i = 0; i < focusButtons.Count; i++)
            {
                Button b = focusButtons[i];
                if (b == null)
                    continue;
                b.Outline.Color = ButtonIdleOutline;
                b.BackgroundColor = ButtonIdleBg;
            }
        }

        void RefreshStatus()
        {
            if (statusLabel == null)
                return;

            string loc = "(no location)";
            if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
            {
                if (GameManager.Instance.PlayerGPS.HasCurrentLocation)
                    loc = GameManager.Instance.PlayerGPS.CurrentLocalizedLocationName;
                else
                    loc = string.Format("Wilderness ({0},{1})",
                        GameManager.Instance.PlayerGPS.CurrentMapPixel.X,
                        GameManager.Instance.PlayerGPS.CurrentMapPixel.Y);
            }

            string time = "--:--";
            if (DaggerfallUnity.Instance != null && DaggerfallUnity.Instance.WorldTime != null)
            {
                var now = DaggerfallUnity.Instance.WorldTime.Now;
                time = string.Format("{0:00}:{1:00}", now.Hour, now.Minute);
            }

            string weather = "Unknown";
            if (GameManager.Instance != null && GameManager.Instance.WeatherManager != null
                && GameManager.Instance.WeatherManager.PlayerWeather != null)
            {
                weather = GameManager.Instance.WeatherManager.PlayerWeather.WeatherType.ToString();
            }

            statusLabel.Text = string.Format("Location: {0}   Time: {1}   Weather: {2}", loc, time, weather);
        }

        void SetTimeOfDay(int hour, int minute)
        {
            if (DaggerfallUnity.Instance == null || DaggerfallUnity.Instance.WorldTime == null)
                return;

            DaggerfallDateTime now = DaggerfallUnity.Instance.WorldTime.Now;
            now.Hour = hour;
            now.Minute = minute;
            now.Second = 0;
            DaggerfallUI.AddHUDText(string.Format("Time set to {0:00}:{1:00}", hour, minute));
            // Phase 2: immediately refresh fog / night lights / particles
            if (WorldAtmosphereController.Instance != null)
                WorldAtmosphereController.Instance.ForceRefresh();
        }

        void SetWeather(WeatherType type)
        {
            if (GameManager.Instance == null || GameManager.Instance.WeatherManager == null)
                return;
            GameManager.Instance.WeatherManager.SetWeather(type);
            DaggerfallUI.AddHUDText("Weather: " + type);
            if (WorldAtmosphereController.Instance != null)
                WorldAtmosphereController.Instance.ForceRefresh();
        }

        void TeleportToLocation(string regionName, string locationName, bool enterDungeonIfPresent)
        {
            if (GameManager.Instance == null || GameManager.Instance.StreamingWorld == null)
                return;

            DFLocation location;
            if (!DaggerfallUnity.Instance.ContentReader.GetLocation(regionName, locationName, out location)
                || !location.Loaded)
            {
                DaggerfallUI.AddHUDText(string.Format("Location not found: {0}/{1}", regionName, locationName));
                return;
            }

            // Leave interior/dungeon first
            EnsureExterior();

            DFPosition mapPixel = MapsFile.LongitudeLatitudeToMapPixel(
                location.MapTableData.Longitude, location.MapTableData.Latitude);

            StreamingWorld world = GameManager.Instance.StreamingWorld;
            GameManager.Instance.PlayerEnterExit.EnableExteriorParent();

            if (enterDungeonIfPresent && location.HasDungeon)
            {
                world.TeleportToCoordinates(mapPixel.X, mapPixel.Y, StreamingWorld.RepositionMethods.None);
                GameManager.Instance.PlayerEnterExit.StartDungeonInterior(location);
            }
            else
            {
                world.TeleportToCoordinates(mapPixel.X, mapPixel.Y, StreamingWorld.RepositionMethods.RandomStartMarker);
            }

            // Discover location so nameplates / directory populate
            if (GameManager.Instance.PlayerGPS != null)
                GameManager.Instance.PlayerGPS.DiscoverLocation(regionName, locationName);

            DaggerfallUI.AddHUDText(string.Format("Teleported to {0}", locationName));
            CloseAndReturnToHud();
        }

        void TeleportToTavernInterior()
        {
            if (GameManager.Instance == null)
                return;

            var host = new GameObject("VisualShowcaseTeleport");
            Object.DontDestroyOnLoad(host);
            host.AddComponent<TeleportRunner>().Begin(TeleportToTavernRoutine(host));
        }

        void TeleportToDungeonEntrance()
        {
            if (GameManager.Instance == null)
                return;

            // Fresh teleport always starts on the authentic Privateer's Hold gatehouse.
            TownRegionalDressing.ClearShowcaseArchetypeOverride();

            var host = new GameObject("VisualShowcaseDungeonEntrance");
            Object.DontDestroyOnLoad(host);
            host.AddComponent<TeleportRunner>().Begin(TeleportToDungeonEntranceRoutine(host));
        }

        void TeleportToTownTerrainPreview()
        {
            if (GameManager.Instance == null)
                return;

            var host = new GameObject("VisualShowcaseTownTerrain");
            Object.DontDestroyOnLoad(host);
            host.AddComponent<TeleportRunner>().Begin(TeleportToTownTerrainRoutine(host));
        }

        /// <summary>
        /// Scenic hillside overlook of Gothway Garden: stands outside the RMB footprint on
        /// framing wilderness terrain looking back at terraced districts. Showcases both
        /// flat-pad district rises and the tightened surrounding-hills collar.
        /// </summary>
        static IEnumerator TeleportToTownTerrainRoutine(GameObject host)
        {
            const string regionName = "Daggerfall";
            const string locationName = "Gothway Garden";
            // Stand-off from the location centre toward the SW wilderness (~1.35 RMB blocks)
            const float standOffMeters = RMBLayout.RMBSide * 1.35f;

            DFLocation location;
            if (!DaggerfallUnity.Instance.ContentReader.GetLocation(regionName, locationName, out location)
                || !location.Loaded)
            {
                DaggerfallUI.AddHUDText(string.Format("Location not found: {0}/{1}", regionName, locationName));
                Object.Destroy(host);
                yield break;
            }

            EnsureExterior();
            DFPosition mapPixel = MapsFile.LongitudeLatitudeToMapPixel(
                location.MapTableData.Longitude, location.MapTableData.Latitude);
            StreamingWorld world = GameManager.Instance.StreamingWorld;
            GameManager.Instance.PlayerEnterExit.EnableExteriorParent();
            world.TeleportToCoordinates(mapPixel.X, mapPixel.Y, StreamingWorld.RepositionMethods.RandomStartMarker);

            if (GameManager.Instance.PlayerGPS != null)
                GameManager.Instance.PlayerGPS.DiscoverLocation(regionName, locationName);

            CloseAndReturnToHud();

            // Wait until streaming world is ready and the exterior location has loaded.
            float timeout = 10f;
            while (timeout > 0f
                && (world.IsInit
                    || !world.IsReady
                    || world.CurrentPlayerLocationObject == null))
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            DaggerfallLocation locObj = world.CurrentPlayerLocationObject;
            if (locObj == null)
            {
                DaggerfallUI.AddHUDText("Teleported near Gothway Garden (location not ready yet).");
                Object.Destroy(host);
                yield break;
            }

            int width = location.Exterior.ExteriorData.Width;
            int height = location.Exterior.ExteriorData.Height;
            DFPosition tilePos = TerrainHelper.GetLocationTerrainTileOrigin(location);
            Vector3 localCentre = new Vector3(
                (tilePos.X + width * RMBLayout.RMBTilesPerBlock * 0.5f) * RMBLayout.RMBTileSide,
                0f,
                (tilePos.Y + height * RMBLayout.RMBTilesPerBlock * 0.5f) * RMBLayout.RMBTileSide);
            Vector3 townCentre = locObj.transform.TransformPoint(localCentre);

            Vector3 away = new Vector3(-0.75f, 0f, -0.65f).normalized;
            Vector3 standPos = townCentre + away * standOffMeters;

            // Ground safely onto terrain / collision so the player never clips underground.
            RaycastHit hit;
            Vector3 rayOrigin = standPos + Vector3.up * 80f;
            if (Physics.Raycast(rayOrigin, Vector3.down, out hit, 250f))
                standPos.y = hit.point.y + 0.1f;
            else
                standPos.y = townCentre.y + 2f;

            GameObject player = GameManager.Instance.PlayerObject;
            if (player != null)
            {
                CharacterController cc = player.GetComponent<CharacterController>();
                if (cc != null)
                {
                    standPos.y += cc.height * 0.5f;
                    cc.enabled = false;
                }
                player.transform.position = standPos;
                if (cc != null)
                    cc.enabled = true;
            }

            // Face the town centre so terraced districts and framing hills read immediately.
            Vector3 lookDir = townCentre - standPos;
            lookDir.y = 0f;
            if (lookDir.sqrMagnitude > 0.01f)
            {
                PlayerMouseLook mouseLook = GameManager.Instance.PlayerMouseLook;
                if (mouseLook != null)
                    mouseLook.SetHorizontalFacing(lookDir.normalized);
            }

            if (WorldAtmosphereController.Instance != null)
                WorldAtmosphereController.Instance.ForceRefresh();

            yield return null;
            yield return null;

            // Re-snap after streaming/collision settle (avoids brief float then drop).
            if (player != null)
            {
                Vector3 p = player.transform.position;
                Vector3 reRay = p + Vector3.up * 50f;
                if (Physics.Raycast(reRay, Vector3.down, out hit, 200f))
                {
                    CharacterController cc = player.GetComponent<CharacterController>();
                    float y = hit.point.y + 0.1f;
                    if (cc != null)
                    {
                        y += cc.height * 0.5f;
                        cc.enabled = false;
                    }
                    p.y = y;
                    player.transform.position = p;
                    if (cc != null)
                        cc.enabled = true;
                }
            }

            DaggerfallUI.AddHUDText("Town Terrain — Gothway Garden hillside overlook.");
            Object.Destroy(host);
        }

        /// <summary>
        /// Live-cycles all 8 dungeon entrance archetypes on the current exterior (Privateer's Hold
        /// after a Dungeon Entrance teleport) with a HUD toast — no extra travel required.
        /// </summary>
        void CycleDungeonEntranceStyle()
        {
            if (GameManager.Instance == null)
                return;

            if (DaggerfallUnity.Settings != null && !DaggerfallUnity.Settings.EnableTownRegionalDressing)
            {
                DaggerfallUI.AddHUDText("Enable Town Regional Dressing in settings to preview entrances.");
                return;
            }

            TownRegionalDressing dressing = TownRegionalDressing.EnsureInstance();
            if (dressing == null)
            {
                DaggerfallUI.AddHUDText("Entrance dressing unavailable.");
                return;
            }

            // If we're not already at a dungeon exterior, teleport first then cycle.
            if (GameManager.Instance.StreamingWorld == null
                || GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject == null
                || GameManager.Instance.PlayerEnterExit == null
                || GameManager.Instance.PlayerEnterExit.IsPlayerInside)
            {
                DaggerfallUI.AddHUDText("Use Dungeon Entrance first, then Cycle Entrance Style.");
                TeleportToDungeonEntrance();
                return;
            }

            string style = dressing.CycleShowcaseEntranceStyle();
            DaggerfallUI.AddHUDText("Entrance style: " + style);
            if (statusLabel != null)
                statusLabel.Text = "Cycling entrance → " + style;
        }

        /// <summary>
        /// Teleport to Privateer's Hold exterior entrance: stand ~11.5m in front of the
        /// dungeon door so the towering gatehouse, braziers, flames, and doorway frame.
        /// </summary>
        static IEnumerator TeleportToDungeonEntranceRoutine(GameObject host)
        {
            const float standOffMeters = 11.5f;
            const string regionName = "Daggerfall";
            const string locationName = "Privateer's Hold";

            DFLocation location;
            if (!DaggerfallUnity.Instance.ContentReader.GetLocation(regionName, locationName, out location)
                || !location.Loaded)
            {
                DaggerfallUI.AddHUDText(string.Format("Location not found: {0}/{1}", regionName, locationName));
                Object.Destroy(host);
                yield break;
            }

            EnsureExterior();
            DFPosition mapPixel = MapsFile.LongitudeLatitudeToMapPixel(
                location.MapTableData.Longitude, location.MapTableData.Latitude);
            StreamingWorld world = GameManager.Instance.StreamingWorld;
            GameManager.Instance.PlayerEnterExit.EnableExteriorParent();
            world.TeleportToCoordinates(mapPixel.X, mapPixel.Y, StreamingWorld.RepositionMethods.RandomStartMarker);

            if (GameManager.Instance.PlayerGPS != null)
                GameManager.Instance.PlayerGPS.DiscoverLocation(regionName, locationName);

            CloseAndReturnToHud();

            // Wait until streaming world is ready and the exterior location has loaded.
            float timeout = 10f;
            while (timeout > 0f
                && (world.IsInit
                    || !world.IsReady
                    || world.CurrentPlayerLocationObject == null))
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            DaggerfallLocation locObj = world.CurrentPlayerLocationObject;
            if (locObj == null)
            {
                DaggerfallUI.AddHUDText("Teleported near Privateer's Hold (entrance not ready yet).");
                Object.Destroy(host);
                yield break;
            }

            // Find lowest (ground-level) dungeon entrance — same heuristic as StreamingWorld.PositionPlayerToDungeonExit.
            int foundIndex = -1;
            float lowestHeight = float.MaxValue;
            DaggerfallStaticDoors foundCollection = null;
            Vector3 foundDoorNormal = Vector3.forward;
            DaggerfallStaticDoors[] doorSets = locObj.StaticDoorCollections;
            if (doorSets != null)
            {
                for (int s = 0; s < doorSets.Length; s++)
                {
                    DaggerfallStaticDoors collection = doorSets[s];
                    if (collection == null || collection.Doors == null)
                        continue;
                    for (int i = 0; i < collection.Doors.Length; i++)
                    {
                        if (collection.Doors[i].doorType != DoorTypes.DungeonEntrance)
                            continue;
                        Vector3 pos = collection.GetDoorPosition(i);
                        if (pos.y < lowestHeight)
                        {
                            lowestHeight = pos.y;
                            foundCollection = collection;
                            foundDoorNormal = collection.GetDoorNormal(i);
                            foundIndex = i;
                        }
                    }
                }
            }

            if (foundCollection == null || foundIndex < 0)
            {
                DaggerfallUI.AddHUDText("At Privateer's Hold (no dungeon entrance door found).");
                if (WorldAtmosphereController.Instance != null)
                    WorldAtmosphereController.Instance.ForceRefresh();
                Object.Destroy(host);
                yield break;
            }

            Vector3 doorPos = foundCollection.GetDoorPosition(foundIndex);
            Vector3 standPos = doorPos + foundDoorNormal.normalized * standOffMeters;

            // Ground safely onto terrain / collision so the player never clips underground.
            RaycastHit hit;
            Vector3 rayOrigin = standPos + Vector3.up * 50f;
            if (Physics.Raycast(rayOrigin, Vector3.down, out hit, 200f))
                standPos.y = hit.point.y + 0.1f;
            else
                standPos.y = doorPos.y;

            GameObject player = GameManager.Instance.PlayerObject;
            if (player != null)
            {
                CharacterController cc = player.GetComponent<CharacterController>();
                if (cc != null)
                {
                    standPos.y += cc.height * 0.5f;
                    cc.enabled = false;
                }
                player.transform.position = standPos;
                if (cc != null)
                    cc.enabled = true;
            }

            // Face straight at the entrance (inward = opposite of outward door normal).
            PlayerMouseLook mouseLook = GameManager.Instance.PlayerMouseLook;
            if (mouseLook != null)
                mouseLook.SetHorizontalFacing(-foundDoorNormal.normalized);

            if (WorldAtmosphereController.Instance != null)
                WorldAtmosphereController.Instance.ForceRefresh();

            // A few frames after positioning so streaming/collision settle, then dress.
            yield return null;
            yield return null;

            if (DaggerfallUnity.Settings != null && !DaggerfallUnity.Settings.EnableTownRegionalDressing)
            {
                DaggerfallUI.AddHUDText("Enable Town Regional Dressing in settings to see entrance props.");
                DaggerfallUI.AddHUDText("At Privateer's Hold dungeon entrance.");
                Object.Destroy(host);
                yield break;
            }

            // Guarantee dressing exists even if Visual Showcase ran before ModernUXBootstrap.
            TownRegionalDressing dressing = TownRegionalDressing.EnsureInstance();
            string dressStatus = dressing != null ? dressing.ForceRefreshCurrentLocation() : null;

            // If doors streamed a beat late, retry once more.
            if (dressing != null
                && (dressStatus == "no entrance door yet"
                    || (dressStatus != null && dressStatus.Contains("(0 props)"))))
            {
                yield return new WaitForSecondsRealtime(0.35f);
                dressStatus = dressing.ForceRefreshCurrentLocation();
            }

            if (!string.IsNullOrEmpty(dressStatus)
                && dressStatus != "no streaming world"
                && dressStatus != "no location object"
                && dressStatus != "no entrance door yet")
            {
                // e.g. "Privateer's Hold — Fortress Bastion (24 props)"
                DaggerfallUI.AddHUDText(string.Format("Privateer's Hold — {0}", dressStatus));
            }
            else
            {
                DaggerfallUI.AddHUDText(string.Format("Privateer's Hold dungeon entrance ({0}).",
                    string.IsNullOrEmpty(dressStatus) ? "dressing unavailable" : dressStatus));
            }
            Object.Destroy(host);
        }

        static IEnumerator TeleportToTavernRoutine(GameObject host)
        {
            DFLocation location;
            if (!DaggerfallUnity.Instance.ContentReader.GetLocation("Daggerfall", "Daggerfall", out location)
                || !location.Loaded)
            {
                DaggerfallUI.AddHUDText("Could not load Daggerfall City.");
                Object.Destroy(host);
                yield break;
            }

            EnsureExterior();
            DFPosition mapPixel = MapsFile.LongitudeLatitudeToMapPixel(
                location.MapTableData.Longitude, location.MapTableData.Latitude);
            StreamingWorld world = GameManager.Instance.StreamingWorld;
            GameManager.Instance.PlayerEnterExit.EnableExteriorParent();
            world.TeleportToCoordinates(mapPixel.X, mapPixel.Y, StreamingWorld.RepositionMethods.RandomStartMarker);

            CloseAndReturnToHud();

            // Wait for streaming world + location object
            float timeout = 8f;
            while (timeout > 0f
                && (world.IsInit
                    || world.CurrentPlayerLocationObject == null
                    || world.GetCurrentBuildingDirectory() == null))
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            BuildingDirectory dir = world.GetCurrentBuildingDirectory();
            DaggerfallLocation locObj = world.CurrentPlayerLocationObject;
            if (dir == null || locObj == null)
            {
                DaggerfallUI.AddHUDText("Teleported to Daggerfall City (no tavern door found yet).");
                Object.Destroy(host);
                yield break;
            }

            var taverns = dir.GetBuildingsOfType(DFLocation.BuildingTypes.Tavern);
            if (taverns == null || taverns.Count == 0)
            {
                DaggerfallUI.AddHUDText("No tavern found in Daggerfall City.");
                Object.Destroy(host);
                yield break;
            }

            BuildingSummary tavern = taverns[0];
            Vector3 worldPos = locObj.transform.TransformPoint(tavern.Position);
            if (GameManager.Instance.PlayerObject != null)
            {
                CharacterController cc = GameManager.Instance.PlayerObject.GetComponent<CharacterController>();
                Vector3 pos = worldPos;
                pos.y = GameManager.Instance.PlayerObject.transform.position.y;
                if (cc != null)
                    cc.enabled = false;
                GameManager.Instance.PlayerObject.transform.position = pos;
                if (cc != null)
                    cc.enabled = true;
            }

            // Find matching StaticDoor by buildingKey
            bool entered = false;
            DaggerfallStaticDoors[] doorSets = locObj.GetComponentsInChildren<DaggerfallStaticDoors>(true);
            for (int s = 0; s < doorSets.Length && !entered; s++)
            {
                StaticDoor[] doors = doorSets[s].Doors;
                if (doors == null)
                    continue;
                for (int d = 0; d < doors.Length; d++)
                {
                    if (doors[d].buildingKey == tavern.buildingKey)
                    {
                        GameManager.Instance.PlayerEnterExit.StartBuildingInterior(location, doors[d]);
                        entered = true;
                        DaggerfallUI.AddHUDText("Entered tavern interior.");
                        break;
                    }
                }
            }

            if (!entered)
                DaggerfallUI.AddHUDText("Moved to tavern exterior (door not ready — walk in with A).");

            Object.Destroy(host);
        }

        static void CloseAndReturnToHud()
        {
            if (DaggerfallUI.UIManager != null)
            {
                var top = DaggerfallUI.UIManager.TopWindow as UserInterfaceWindow;
                if (top is VisualShowcaseWindow)
                    top.CloseWindow();
            }
            if (DaggerfallUI.Instance != null)
                DaggerfallUI.Instance.PopToHUD();
        }

        class TeleportRunner : MonoBehaviour
        {
            public void Begin(IEnumerator routine)
            {
                StartCoroutine(routine);
            }
        }

        static void EnsureExterior()
        {
            var pee = GameManager.Instance.PlayerEnterExit;
            if (pee == null)
                return;
            if (pee.IsPlayerInsideDungeon)
            {
                // Respawn-style exit to exterior of current map pixel
                pee.EnableExteriorParent();
            }
            else if (pee.IsPlayerInside)
            {
                pee.EnableExteriorParent();
            }

            // EnableExteriorParent does not fire OnTransitionToExterior, so ExteriorAutomap
            // can remain inactive outdoors after Showcase teleports — reactivate it here.
            ExteriorAutomap.EnsureExteriorAutomapActive();
        }
    }

    /// <summary>
    /// Starts a Jacari Vincent showcase session from the title screen without touching save slots.
    /// </summary>
    public static class VisualShowcaseLauncher
    {
        public static bool OpenShowcaseAfterSpawn { get; set; }

        public static void StartJacariShowcaseSession()
        {
            if (GameManager.Instance == null || GameManager.Instance.StartGameBehaviour == null)
            {
                DaggerfallUI.AddHUDText("Cannot start showcase session.");
                return;
            }

            OpenShowcaseAfterSpawn = true;
            var start = GameManager.Instance.StartGameBehaviour;
            start.CharacterDocument = JacariVincentPreset.Build();
            start.StartMethod = StartGameBehaviour.StartMethods.NewCharacter;
        }

        public static void OpenShowcaseWindow()
        {
            if (DaggerfallUI.UIManager == null)
                return;
            DaggerfallUI.UIManager.PushWindow(new VisualShowcaseWindow(DaggerfallUI.UIManager));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void WatchForSpawn()
        {
            var go = new GameObject("VisualShowcaseLauncher");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<Watcher>();
        }

        class Watcher : MonoBehaviour
        {
            void Update()
            {
                if (!OpenShowcaseAfterSpawn)
                    return;
                if (GameManager.Instance == null || !GameManager.Instance.IsPlayingGame())
                    return;
                if (DaggerfallUI.UIManager == null || DaggerfallUI.UIManager.TopWindow == null)
                    return;
                if (!(DaggerfallUI.UIManager.TopWindow is DaggerfallHUD))
                    return;

                OpenShowcaseAfterSpawn = false;
                OpenShowcaseWindow();
            }
        }
    }
}
