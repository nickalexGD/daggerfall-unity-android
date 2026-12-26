// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Questing;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Skyrim-style top compass bar. NO dungeon exit markers (explicit requirement).
    /// Stacks above HUDTargetHealthBar.
    /// </summary>
    public class HUDCompassBar : Panel
    {
        public const float BarHeight = 14f;
        public const float VisibleHalfDegrees = 90f;

        readonly Panel bg = new Panel();
        readonly List<TextLabel> tickLabels = new List<TextLabel>(16);
        readonly List<TextLabel> markerLabels = new List<TextLabel>(24);
        readonly TextLabel headingLabel = new TextLabel();

        static readonly string[] Cardinals = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
        static readonly float[] CardinalAngles = { 0, 45, 90, 135, 180, 225, 270, 315 };

        static readonly DFLocation.BuildingTypes[] TownMarkers =
        {
            DFLocation.BuildingTypes.Tavern,
            DFLocation.BuildingTypes.GeneralStore,
            DFLocation.BuildingTypes.WeaponSmith,
            DFLocation.BuildingTypes.Armorer,
            DFLocation.BuildingTypes.Alchemist,
            DFLocation.BuildingTypes.Bank,
            DFLocation.BuildingTypes.Temple,
            DFLocation.BuildingTypes.GuildHall,
            DFLocation.BuildingTypes.Library,
            DFLocation.BuildingTypes.PawnShop,
            DFLocation.BuildingTypes.ClothingStore,
            DFLocation.BuildingTypes.Bookseller,
            DFLocation.BuildingTypes.GemStore,
        };

        public HUDCompassBar()
        {
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.None;
            Position = new Vector2(0, 2);
            Size = new Vector2(220, BarHeight);
            BackgroundColor = Color.clear;

            bg.Position = Vector2.zero;
            bg.Size = Size;
            bg.BackgroundColor = new Color(0.02f, 0.03f, 0.05f, 0.55f);
            Components.Add(bg);

            for (int i = 0; i < 12; i++)
            {
                var t = MakeLabel(0.7f, new Color(0.85f, 0.88f, 0.9f, 0.9f));
                tickLabels.Add(t);
                Components.Add(t);
            }

            for (int i = 0; i < 16; i++)
            {
                var m = MakeLabel(0.65f, new Color(0.95f, 0.82f, 0.45f, 0.95f));
                markerLabels.Add(m);
                Components.Add(m);
            }

            headingLabel.Position = new Vector2(95, 1);
            headingLabel.Size = new Vector2(30, 12);
            headingLabel.HorizontalAlignment = HorizontalAlignment.Center;
            headingLabel.TextScale = 0.7f;
            headingLabel.TextColor = new Color(1f, 0.95f, 0.75f);
            headingLabel.ShadowColor = new Color(0, 0, 0, 0.75f);
            headingLabel.ShadowPosition = new Vector2(0.4f, 0.4f);
            Components.Add(headingLabel);

            // Outer panel stays Enabled so Update() always runs; hide via children.
            Enabled = true;
            SetContentVisible(false);
        }

        /// <summary>True when the compass content is actually drawn (outer panel stays Enabled).</summary>
        public bool IsShowing { get { return bg != null && bg.Enabled; } }

        void SetContentVisible(bool show)
        {
            bg.Enabled = show;
            headingLabel.Enabled = show;
            for (int i = 0; i < tickLabels.Count; i++)
                tickLabels[i].Enabled = show;
            for (int i = 0; i < markerLabels.Count; i++)
                markerLabels[i].Enabled = show;
        }

        static TextLabel MakeLabel(float scale, Color color)
        {
            var l = new TextLabel();
            l.TextScale = scale;
            l.TextColor = color;
            l.ShadowColor = new Color(0, 0, 0, 0.7f);
            l.ShadowPosition = new Vector2(0.35f, 0.35f);
            l.HorizontalAlignment = HorizontalAlignment.None;
            return l;
        }

        public override void Update()
        {
            base.Update();

            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableCompassBar)
            {
                SetContentVisible(false);
                return;
            }

            if (GameManager.IsGamePaused || GameManager.Instance == null || GameManager.Instance.MainCamera == null)
            {
                SetContentVisible(false);
                return;
            }

            if (DaggerfallUI.UIManager != null)
            {
                var top = DaggerfallUI.UIManager.TopWindow;
                if (top != null && !(top is UserInterfaceWindows.DaggerfallHUD))
                {
                    SetContentVisible(false);
                    return;
                }
            }

            SetContentVisible(true);
            float yaw = GameManager.Instance.MainCamera.transform.eulerAngles.y;
            headingLabel.Text = Cardinals[Mathf.RoundToInt(yaw / 45f) % 8];

            for (int i = 0; i < tickLabels.Count; i++)
                tickLabels[i].Text = string.Empty;
            for (int i = 0; i < markerLabels.Count; i++)
                markerLabels[i].Text = string.Empty;

            int tickIdx = 0;
            for (int i = 0; i < Cardinals.Length && tickIdx < tickLabels.Count; i++)
            {
                float x;
                if (!TryProject(yaw, CardinalAngles[i], out x))
                    continue;
                tickLabels[tickIdx].Text = Cardinals[i];
                tickLabels[tickIdx].Position = new Vector2(x - 6f, 2f);
                tickIdx++;
            }

            int markerIdx = 0;
            // Town buildings (never dungeon exits)
            if (!GameManager.Instance.IsPlayerInsideDungeon && GameManager.Instance.PlayerGPS != null
                && GameManager.Instance.PlayerGPS.IsPlayerInTown())
            {
                var loc = GameManager.Instance.StreamingWorld != null
                    ? GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject
                    : null;
                var dir = GameManager.Instance.StreamingWorld != null
                    ? GameManager.Instance.StreamingWorld.GetCurrentBuildingDirectory()
                    : null;
                if (loc != null && dir != null)
                {
                    Vector3 playerPos = GameManager.Instance.PlayerObject.transform.position;
                    foreach (var type in TownMarkers)
                    {
                        var buildings = dir.GetBuildingsOfType(type);
                        for (int b = 0; b < buildings.Count && markerIdx < markerLabels.Count; b++)
                        {
                            Vector3 world = loc.transform.TransformPoint(buildings[b].Position);
                            Vector3 delta = world - playerPos;
                            delta.y = 0f;
                            if (delta.sqrMagnitude < 1f || delta.magnitude > 120f)
                                continue;
                            float bearing = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
                            if (bearing < 0f) bearing += 360f;
                            float x;
                            if (!TryProject(yaw, bearing, out x))
                                continue;
                            markerLabels[markerIdx].Text = ShortBuilding(type);
                            markerLabels[markerIdx].TextColor = BuildingColor(type);
                            markerLabels[markerIdx].Position = new Vector2(x - 6f, 2f);
                            markerIdx++;
                        }
                    }
                }
            }

            // Pinned Chronicle building guidance / quest destination (NEVER dungeon exits)
            if (!GameManager.Instance.IsPlayerInsideDungeon && QuestPinStore.Instance != null
                && markerIdx < markerLabels.Count)
            {
                Vector3 questPos;
                string questLabel;
                bool guided = QuestPinStore.Instance.TryGetModernBuildingGuidance(out questPos, out questLabel)
                    || QuestPinStore.Instance.TryGetPinnedDestination(out questPos, out questLabel);
                if (guided)
                {
                    Vector3 delta = questPos - GameManager.Instance.PlayerObject.transform.position;
                    delta.y = 0f;
                    if (delta.sqrMagnitude > 1f)
                    {
                        float bearing = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
                        if (bearing < 0f) bearing += 360f;
                        float x;
                        if (TryProject(yaw, bearing, out x))
                        {
                            bool diamond = !string.IsNullOrEmpty(questLabel) && questLabel.IndexOf('◆') >= 0;
                            markerLabels[markerIdx].Text = string.IsNullOrEmpty(questLabel) ? "!" : questLabel;
                            markerLabels[markerIdx].TextColor = diamond
                                ? new Color(1f, 0.82f, 0.28f, 0.98f)
                                : new Color(0.55f, 0.95f, 1f);
                            markerLabels[markerIdx].Position = new Vector2(x - (diamond ? 8f : 6f), 2f);
                            markerIdx++;
                        }
                    }
                }
            }

            // Active town waypoint (gold pin + live distance) — never dungeon exits
            if (!GameManager.Instance.IsPlayerInsideDungeon && TownWaypointStore.Instance != null
                && TownWaypointStore.Instance.TryGetWaypoint(out Vector3 wpPos, out string wpLabel, out float wpDist)
                && markerIdx < markerLabels.Count)
            {
                Vector3 delta = wpPos - GameManager.Instance.PlayerObject.transform.position;
                delta.y = 0f;
                if (delta.sqrMagnitude > 0.25f)
                {
                    float bearing = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
                    if (bearing < 0f) bearing += 360f;
                    float x;
                    if (TryProject(yaw, bearing, out x))
                    {
                        string pin = string.Format("◆{0:0}m", wpDist);
                        markerLabels[markerIdx].Text = pin;
                        markerLabels[markerIdx].TextColor = new Color(1f, 0.82f, 0.28f, 0.98f);
                        markerLabels[markerIdx].Position = new Vector2(x - 10f, 2f);
                        markerIdx++;
                    }
                }
            }
        }

        bool TryProject(float yaw, float bearing, out float x)
        {
            float delta = Mathf.DeltaAngle(yaw, bearing);
            if (Mathf.Abs(delta) > VisibleHalfDegrees)
            {
                x = 0f;
                return false;
            }
            x = (Size.x * 0.5f) + (delta / VisibleHalfDegrees) * (Size.x * 0.5f - 8f);
            return true;
        }

        static string ShortBuilding(DFLocation.BuildingTypes type)
        {
            switch (type)
            {
                case DFLocation.BuildingTypes.Tavern: return "Inn";
                case DFLocation.BuildingTypes.GeneralStore: return "Shop";
                case DFLocation.BuildingTypes.WeaponSmith: return "Weap";
                case DFLocation.BuildingTypes.Armorer: return "Arm";
                case DFLocation.BuildingTypes.Alchemist: return "Alc";
                case DFLocation.BuildingTypes.Bank: return "Bank";
                case DFLocation.BuildingTypes.Temple: return "Tmpl";
                case DFLocation.BuildingTypes.GuildHall: return "Guild";
                case DFLocation.BuildingTypes.Library: return "Lib";
                case DFLocation.BuildingTypes.PawnShop: return "Pawn";
                case DFLocation.BuildingTypes.ClothingStore: return "Cloth";
                case DFLocation.BuildingTypes.Bookseller: return "Book";
                case DFLocation.BuildingTypes.GemStore: return "Gem";
                default: return "•";
            }
        }

        static Color BuildingColor(DFLocation.BuildingTypes type)
        {
            switch (type)
            {
                case DFLocation.BuildingTypes.Temple: return new Color(0.55f, 0.75f, 1f);
                case DFLocation.BuildingTypes.GuildHall: return new Color(0.75f, 0.55f, 1f);
                case DFLocation.BuildingTypes.Tavern: return new Color(0.55f, 0.85f, 0.45f);
                case DFLocation.BuildingTypes.Bank: return new Color(1f, 0.85f, 0.35f);
                default: return new Color(0.95f, 0.82f, 0.45f);
            }
        }
    }
}
