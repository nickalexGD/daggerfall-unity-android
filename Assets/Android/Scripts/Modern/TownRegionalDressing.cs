// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Utility;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Deterministic per-location dressing pass using only native ARENA2 billboard flats.
    /// Places tasteful, collision-safe scatter around plazas, street edges, outskirts,
    /// and atmospheric dungeon entrances. Never blocks doors or roads.
    /// </summary>
    public class TownRegionalDressing : MonoBehaviour
    {
        public static TownRegionalDressing Instance { get; private set; }

        const string DressingRootName = "TownRegionalDressing";
        const float DoorClearRadius = 2.4f;
        const float PropSpacing = 3.2f;
        const float LazyDressRetryInterval = 0.5f;

        readonly HashSet<int> dressedMapIds = new HashSet<int>();
        GameObject activeDressingRoot;
        /// <summary>
        /// Local-space door/plaza anchor under the location transform. Used by OnExitLocation
        /// so distance checks compare against the dressed dungeon door — not the tile origin
        /// (activeDressingRoot sits at locationTransform.position, which can be &gt;45m from the door).
        /// </summary>
        Vector3 dressedAnchorLocalPos;
        bool hasDressedAnchor;
        ParticleSystem dungeonMist;
        ParticleSystem brazierEmbersLeft;
        ParticleSystem brazierEmbersRight;
        Light dungeonTorchLeft;
        Light dungeonTorchRight;
        float torchFlickerPhase;
        float lazyDressTimer;
        string lastDressResult;
        Material mistMat;
        Material brazierIronMat;
        Material brazierStoneMat;
        Material brazierEmberMat;
        Material brazierColdEmberMat;
        Material bannerMat;
        // Climate-matched ARENA2 materials (MaterialReader-owned — never Destroy these).
        Material matCastle;
        Material matCityWalls;
        Material matRuins;
        Material matCrypt;
        Material matMines;
        Material matRoofs;
        Material matDoors;
        Material matSnowCap;
        Material matFallback;
        readonly List<Mesh> generatedMeshes = new List<Mesh>(64);
        Texture2D softCircle;
        Texture2D stonePixelTex;
        Texture2D ironPixelTex;
        const float BrazierLightIntensity = 2.8f;
        const float MinLateralClear = 2.15f;
        /// <summary>Doorway walk corridor half-width — keep |lateral| below this clear.</summary>
        const float DoorCorridorHalfWidth = 1.35f;
        /// <summary>Sink base structures below doorRefY so slopes never leave floating gaps.</summary>
        const float BaseSink = 0.8f;

        public enum EntranceArchetype
        {
            FortressGatehouse = 0,
            RockyCaveMouth = 1,
            CryptSanctum = 2,
            RuinedBastion = 3,
            AncientForestShrine = 4,
            TimberMineShaft = 5,
            SunkenBarrowMound = 6,
            ArcaneSanctum = 7,
        }

        public const int EntranceArchetypeCount = 8;

        /// <summary>
        /// Visual Showcase override — when set, the current exterior uses this archetype
        /// instead of the quest/location resolver. Persists across ForceRefresh until cleared.
        /// </summary>
        public static EntranceArchetype? ShowcaseArchetypeOverride { get; private set; }

        // Conservative native flat records (nature archives vary by climate — record indices are typical shrubs/trees/rocks)
        static readonly int[] NatureTreeRecords = { 0, 1, 2, 3, 4, 5 };
        static readonly int[] NatureShrubRecords = { 10, 11, 12, 13, 14 };
        static readonly int[] NatureRockRecords = { 20, 21, 22, 23 };
        static readonly int[] LightBrazierRecords = { 1, 3, 5, 8, 11 };
        // Exterior clutter flats commonly present in ARENA2
        static readonly int[] MiscCrateBarrelRecords = { 7, 8, 9, 10 }; // archive 200 subset used as clutter when available

        void Awake()
        {
            Instance = this;
            StreamingWorld.OnUpdateLocationGameObject += OnLocationUpdated;
            StreamingWorld.OnInitWorld += OnInitWorld;
            PlayerGPS.OnEnterLocationRect += OnEnterLocation;
            PlayerGPS.OnExitLocationRect += OnExitLocation;
            PlayerEnterExit.OnTransitionExterior += OnTransitionExterior;
            PlayerEnterExit.OnTransitionDungeonExterior += OnTransitionExterior;
            SaveLoadManager.OnLoad += OnSaveLoad;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            StreamingWorld.OnUpdateLocationGameObject -= OnLocationUpdated;
            StreamingWorld.OnInitWorld -= OnInitWorld;
            PlayerGPS.OnEnterLocationRect -= OnEnterLocation;
            PlayerGPS.OnExitLocationRect -= OnExitLocation;
            PlayerEnterExit.OnTransitionExterior -= OnTransitionExterior;
            PlayerEnterExit.OnTransitionDungeonExterior -= OnTransitionExterior;
            SaveLoadManager.OnLoad -= OnSaveLoad;
            CleanupDressing();
            if (mistMat != null) Destroy(mistMat);
            if (brazierIronMat != null) Destroy(brazierIronMat);
            if (brazierStoneMat != null) Destroy(brazierStoneMat);
            if (brazierEmberMat != null) Destroy(brazierEmberMat);
            if (brazierColdEmberMat != null) Destroy(brazierColdEmberMat);
            if (bannerMat != null) Destroy(bannerMat);
            if (matFallback != null) Destroy(matFallback);
            if (softCircle != null) Destroy(softCircle);
            if (stonePixelTex != null) Destroy(stonePixelTex);
            if (ironPixelTex != null) Destroy(ironPixelTex);
            // MaterialReader-owned climate mats are not destroyed here.
            matCastle = matCityWalls = matRuins = matCrypt = matMines = matRoofs = matDoors = matSnowCap = null;
        }

        void OnInitWorld()
        {
            dressedMapIds.Clear();
            CleanupDressing();
        }

        void OnExitLocation()
        {
            // Standing ~11.5m in front of a dungeon door can sit on/near the LocationRect
            // edge — only wipe dressing when the player is truly gone from the dressed site.
            if (activeDressingRoot == null)
            {
                CleanupDressing();
                return;
            }

            // Still parented under the streamed player location — keep dressing even if
            // LocationRect flickered (common when standing just outside a small keep rect).
            if (GameManager.Instance != null && GameManager.Instance.StreamingWorld != null)
            {
                DaggerfallLocation current = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
                if (current != null && activeDressingRoot.transform.parent == current.transform)
                    return;
            }

            GameObject player = GameManager.Instance != null ? GameManager.Instance.PlayerObject : null;
            if (player == null)
            {
                CleanupDressing();
                return;
            }

            // Compare against the dressed door/anchor world position — NOT the tile origin.
            // On a 128m×128m tile the dungeon door is often >45m from locationTransform.position.
            Vector3 anchorWorld = GetDressedAnchorWorldPos();
            float dist = Vector3.Distance(player.transform.position, anchorWorld);
            if (dist > 90f)
                CleanupDressing();
        }

        void OnEnterLocation(DFLocation location)
        {
            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableTownRegionalDressing)
                return;
            // Ignore stale/neighbor enter events that don't match the streamed player location.
            if (GameManager.Instance != null && GameManager.Instance.StreamingWorld != null)
            {
                DaggerfallLocation current = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
                if (current != null && current.Summary.MapID != location.MapTableData.MapId)
                    return;
            }
            TryDressLocation(location);
        }

        void OnTransitionExterior(PlayerEnterExit.TransitionEventArgs args)
        {
            TryDressCurrentExteriorLocation();
        }

        void OnSaveLoad(SaveData_v1 saveData)
        {
            // Clear stale map locks so exterior loads after dungeon exits can retry once doors stream in.
            dressedMapIds.Clear();
            CleanupDressing();
            lazyDressTimer = 0f;
            TryDressCurrentExteriorLocation();
        }

        void TryDressCurrentExteriorLocation()
        {
            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableTownRegionalDressing)
                return;
            if (GameManager.Instance == null || GameManager.Instance.PlayerEnterExit == null)
                return;
            if (GameManager.Instance.PlayerEnterExit.IsPlayerInside)
                return;
            if (GameManager.Instance.StreamingWorld == null)
                return;
            DaggerfallLocation current = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
            if (current == null)
                return;
            TryDressLocation(current.Summary.LegacyLocation, current.transform);
        }

        /// <summary>
        /// Re-apply dressing for the current streamed location (used by Visual Showcase).
        /// Returns a short status string for HUD feedback (archetype name + prop count on success).
        /// </summary>
        public string ForceRefreshCurrentLocation()
        {
            lastDressResult = null;
            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableTownRegionalDressing)
                return null;
            if (GameManager.Instance == null || GameManager.Instance.StreamingWorld == null)
                return "no streaming world";
            DaggerfallLocation current = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
            if (current == null)
                return "no location object";
            TryDressLocation(current.Summary.LegacyLocation, current.transform, force: true);
            if (activeDressingRoot != null && activeDressingRoot.transform.childCount > 0)
            {
                string archetype = !string.IsNullOrEmpty(lastDressResult) ? lastDressResult : "dressed";
                return string.Format("{0} ({1} props)", archetype, activeDressingRoot.transform.childCount);
            }
            if (!string.IsNullOrEmpty(lastDressResult))
                return lastDressResult + " (0 props)";
            return "no entrance door yet";
        }

        /// <summary>
        /// Ensures a live TownRegionalDressing singleton exists (Visual Showcase may run
        /// before ModernUXBootstrap has spawned one after Quick Start).
        /// </summary>
        public static TownRegionalDressing EnsureInstance()
        {
            if (Instance != null)
                return Instance;
            var go = new GameObject("TownRegionalDressing");
            Object.DontDestroyOnLoad(go);
            return go.AddComponent<TownRegionalDressing>();
        }

        public static string GetArchetypeDisplayName(EntranceArchetype archetype)
        {
            switch (archetype)
            {
                case EntranceArchetype.FortressGatehouse: return "Fortress Gatehouse";
                case EntranceArchetype.RockyCaveMouth: return "Rocky Cave Mouth";
                case EntranceArchetype.CryptSanctum: return "Crypt Sanctum";
                case EntranceArchetype.RuinedBastion: return "Ruined Bastion";
                case EntranceArchetype.AncientForestShrine: return "Ancient Forest Shrine";
                case EntranceArchetype.TimberMineShaft: return "Timber Mine Shaft";
                case EntranceArchetype.SunkenBarrowMound: return "Sunken Barrow Mound";
                case EntranceArchetype.ArcaneSanctum: return "Arcane Sanctum";
                default: return "Dungeon Entrance";
            }
        }

        /// <summary>
        /// Cycles Visual Showcase entrance override through all 8 archetypes and re-dresses
        /// the current exterior. Returns the display name of the style now showing.
        /// </summary>
        public string CycleShowcaseEntranceStyle()
        {
            int next = ShowcaseArchetypeOverride.HasValue
                ? (((int)ShowcaseArchetypeOverride.Value + 1) % EntranceArchetypeCount)
                : 0;
            ShowcaseArchetypeOverride = (EntranceArchetype)next;
            string name = GetArchetypeDisplayName(ShowcaseArchetypeOverride.Value);
            string status = ForceRefreshCurrentLocation();
            if (!string.IsNullOrEmpty(status))
                lastDressResult = name;
            return name;
        }

        public static void ClearShowcaseArchetypeOverride()
        {
            ShowcaseArchetypeOverride = null;
        }

        /// <summary>
        /// Public resolver for quest/location → entrance archetype (used by tests & tooling).
        /// </summary>
        public static EntranceArchetype ResolveQuestEntranceArchetype(DFLocation location)
        {
            return QuestEntranceAlignment.ResolveEntranceArchetype(location);
        }

        void Update()
        {
            // Lazy retry / self-heal: OnEnterLocationRect / transition can fire before
            // StreamingWorld finishes instantiating DaggerfallStaticDoors children, and a
            // neighbor OnUpdateLocationGameObject used to steal activeDressingRoot onto the
            // wrong parent — detect missing, empty, inactive, or mis-parented roots and re-dress.
            if (DaggerfallUnity.Settings != null && DaggerfallUnity.Settings.EnableTownRegionalDressing
                && GameManager.Instance != null
                && GameManager.Instance.PlayerEnterExit != null
                && !GameManager.Instance.PlayerEnterExit.IsPlayerInside
                && GameManager.Instance.StreamingWorld != null
                && GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject != null)
            {
                DaggerfallLocation current = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
                bool needsRedress = activeDressingRoot == null
                    || activeDressingRoot.transform.childCount == 0
                    || !activeDressingRoot.activeInHierarchy
                    || activeDressingRoot.transform.parent != current.transform;

                if (needsRedress)
                {
                    lazyDressTimer += Time.unscaledDeltaTime;
                    if (lazyDressTimer >= LazyDressRetryInterval)
                    {
                        lazyDressTimer = 0f;
                        dressedMapIds.Remove(current.Summary.MapID);
                        TryDressLocation(current.Summary.LegacyLocation, current.transform, force: true);
                    }
                }
                else
                {
                    lazyDressTimer = 0f;
                }
            }
            else
            {
                lazyDressTimer = 0f;
            }

            if (dungeonTorchLeft == null && dungeonTorchRight == null)
                return;

            torchFlickerPhase += Time.unscaledDeltaTime;
            float flicker = 1f + 0.12f * Mathf.Sin(torchFlickerPhase * 7.3f)
                + 0.08f * Mathf.Sin(torchFlickerPhase * 13.1f + 1.7f);
            if (dungeonTorchLeft != null && dungeonTorchLeft.enabled)
                dungeonTorchLeft.intensity = BrazierLightIntensity * flicker;
            if (dungeonTorchRight != null && dungeonTorchRight.enabled)
                dungeonTorchRight.intensity = BrazierLightIntensity * (1f + 0.12f * Mathf.Sin(torchFlickerPhase * 7.3f + 0.9f)
                    + 0.08f * Mathf.Sin(torchFlickerPhase * 13.1f + 2.4f));
        }

        void OnLocationUpdated(GameObject locationObject, bool allowYield)
        {
            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableTownRegionalDressing)
                return;
            if (locationObject == null)
                return;
            DaggerfallLocation dfLoc = locationObject.GetComponent<DaggerfallLocation>();
            if (dfLoc == null)
                return;
            // Neighbor tiles also raise OnUpdateLocationGameObject while streaming. Blindly
            // re-dressing them calls CleanupDressing() and destroys the player's entrance props.
            if (GameManager.Instance == null || GameManager.Instance.StreamingWorld == null)
                return;
            DaggerfallLocation current = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
            if (current == null)
                return;
            if (locationObject != current.gameObject && dfLoc.Summary.MapID != current.Summary.MapID)
                return;
            // Current player location GameObject was (re)built — re-apply under the new root
            TryDressLocation(dfLoc.Summary.LegacyLocation, locationObject.transform, force: true);
        }

        void TryDressLocation(DFLocation location, Transform locationTransform = null, bool force = false)
        {
            if (!location.Loaded)
                return;

            int mapId = location.MapTableData.MapId;
            if (!force && dressedMapIds.Contains(mapId) && activeDressingRoot != null)
                return;

            if (locationTransform == null)
            {
                if (GameManager.Instance == null || GameManager.Instance.StreamingWorld == null)
                    return;
                DaggerfallLocation current = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
                if (current == null || current.Summary.MapID != mapId)
                    return;
                locationTransform = current.transform;
            }

            CleanupDressing();
            activeDressingRoot = new GameObject(DressingRootName);
            activeDressingRoot.transform.SetParent(locationTransform, false);

            var type = location.MapTableData.LocationType;
            bool dungeonDressing = IsDungeonExterior(type)
                || (location.HasDungeon && !IsSettlement(type))
                || type == DFRegion.LocationTypes.Graveyard
                || type == DFRegion.LocationTypes.Coven;
            if (dungeonDressing)
            {
                // Doors may not be instantiated yet — fail soft so lazy Update() can retry.
                if (!DressDungeonEntrance(location, locationTransform))
                {
                    CleanupDressing();
                    return;
                }
            }
            else if (IsSettlement(type))
            {
                DressSettlement(location, locationTransform);
            }

            // Only lock the mapId once geometry actually exists. An empty root must not
            // permanently block retries when DaggerfallStaticDoors spawn a moment later.
            if (activeDressingRoot != null && activeDressingRoot.transform.childCount > 0)
                dressedMapIds.Add(mapId);
            else
                CleanupDressing();
        }

        void DressSettlement(DFLocation location, Transform locationTransform)
        {
            int seed = location.MapTableData.MapId;
            var rng = new System.Random(seed);
            ClimateNatureSets nature = ClimateSwaps.FromAPITextureSet(location.Climate.NatureSet);
            int natureArchive = ClimateSwaps.GetNatureArchive(nature,
                DaggerfallUnity.Instance != null && DaggerfallUnity.Instance.WorldTime != null &&
                DaggerfallUnity.Instance.WorldTime.Now.SeasonValue == DaggerfallDateTime.Seasons.Winter
                    ? ClimateSeason.Winter : ClimateSeason.Summer);

            bool desert = nature == ClimateNatureSets.Desert || nature == ClimateNatureSets.SubTropical;
            bool mountain = nature == ClimateNatureSets.Mountains || nature == ClimateNatureSets.WoodlandHills;
            bool swamp = nature == ClimateNatureSets.Swamp || nature == ClimateNatureSets.HauntedWoodlands;
            bool wealthy = location.MapTableData.LocationType == DFRegion.LocationTypes.TownCity ||
                           location.MapTableData.LocationType == DFRegion.LocationTypes.HomeWealthy ||
                           location.MapTableData.LocationType == DFRegion.LocationTypes.ReligionTemple;

            int width = location.Exterior.ExteriorData.Width;
            int height = location.Exterior.ExteriorData.Height;
            DFPosition tilePos = TerrainHelper.GetLocationTerrainTileOrigin(location);
            Vector3 origin = new Vector3(tilePos.X * RMBLayout.RMBTileSide, 0f, tilePos.Y * RMBLayout.RMBTileSide);

            // Collect door positions (local to location) for clearance
            List<Vector3> doorPositions = CollectDoorPositions(locationTransform);

            int propBudget = wealthy ? 28 : (desert || mountain || swamp ? 18 : 22);
            propBudget = Mathf.Min(propBudget, 36);

            for (int i = 0; i < propBudget; i++)
            {
                int bx = rng.Next(0, Mathf.Max(1, width));
                int by = rng.Next(0, Mathf.Max(1, height));

                // Prefer edges / plazas: bias toward block margins
                float edge = (float)rng.NextDouble();
                float lx, lz;
                if (edge < 0.55f)
                {
                    // Street-edge of a block
                    bool alongX = rng.Next(0, 2) == 0;
                    if (alongX)
                    {
                        lx = origin.x + bx * RMBLayout.RMBSide + (float)rng.NextDouble() * RMBLayout.RMBSide;
                        lz = origin.z + by * RMBLayout.RMBSide + (rng.Next(0, 2) == 0 ? 1.2f : RMBLayout.RMBSide - 1.2f);
                    }
                    else
                    {
                        lx = origin.x + bx * RMBLayout.RMBSide + (rng.Next(0, 2) == 0 ? 1.2f : RMBLayout.RMBSide - 1.2f);
                        lz = origin.z + by * RMBLayout.RMBSide + (float)rng.NextDouble() * RMBLayout.RMBSide;
                    }
                }
                else
                {
                    // Outskirts ring just outside block grid
                    float side = rng.Next(0, 4);
                    if (side == 0) { lx = origin.x - 2.5f - (float)rng.NextDouble() * 4f; lz = origin.z + (float)rng.NextDouble() * height * RMBLayout.RMBSide; }
                    else if (side == 1) { lx = origin.x + width * RMBLayout.RMBSide + 2.5f + (float)rng.NextDouble() * 4f; lz = origin.z + (float)rng.NextDouble() * height * RMBLayout.RMBSide; }
                    else if (side == 2) { lx = origin.x + (float)rng.NextDouble() * width * RMBLayout.RMBSide; lz = origin.z - 2.5f - (float)rng.NextDouble() * 4f; }
                    else { lx = origin.x + (float)rng.NextDouble() * width * RMBLayout.RMBSide; lz = origin.z + height * RMBLayout.RMBSide + 2.5f + (float)rng.NextDouble() * 4f; }
                }

                Vector3 localPos = new Vector3(lx, 0f, lz);
                if (IsNearDoor(localPos, doorPositions, DoorClearRadius))
                    continue;

                int archive;
                int record;
                PickSettlementProp(rng, desert, mountain, swamp, wealthy, natureArchive, out archive, out record);
                SpawnFlat(archive, record, localPos, locationTransform);
            }

            // Market / tavern block clutter — small crate/barrel/lantern clusters near building edges
            int marketClusters = wealthy ? 4 : 2;
            for (int c = 0; c < marketClusters; c++)
            {
                int bx = rng.Next(0, Mathf.Max(1, width));
                int by = rng.Next(0, Mathf.Max(1, height));
                float baseX = origin.x + bx * RMBLayout.RMBSide + RMBLayout.RMBSide * 0.5f;
                float baseZ = origin.z + by * RMBLayout.RMBSide + RMBLayout.RMBSide * 0.5f;
                for (int k = 0; k < 3; k++)
                {
                    Vector3 lp = new Vector3(
                        baseX + ((float)rng.NextDouble() - 0.5f) * 6f,
                        0f,
                        baseZ + ((float)rng.NextDouble() - 0.5f) * 6f);
                    if (IsNearDoor(lp, doorPositions, DoorClearRadius + 0.5f))
                        continue;
                    int rec = MiscCrateBarrelRecords[rng.Next(0, MiscCrateBarrelRecords.Length)];
                    // Prefer lights archive lanterns mixed with misc clutter
                    if (k == 2)
                        SpawnFlat(TextureReader.LightsTextureArchive, LightBrazierRecords[rng.Next(0, LightBrazierRecords.Length)], lp, locationTransform);
                    else
                        SpawnFlat(200, rec, lp, locationTransform);
                }
            }
        }

        /// <summary>
        /// Spawns monumental dungeon-entrance dressing. Returns true only when a real
        /// DungeonEntrance door was found and geometry was parented under the dressing root.
        /// </summary>
        bool DressDungeonEntrance(DFLocation location, Transform locationTransform)
        {
            int seed = location.MapTableData.MapId ^ 0x5f3759df;
            var rng = new System.Random(seed);

            Vector3 doorPos;
            Vector3 doorNormal;
            // Require a true DungeonEntrance door — never fall back to an arbitrary door
            // or empty root, or dressedMapIds would permanently lock out retries.
            if (!FindDungeonEntranceDoor(locationTransform, out doorPos, out doorNormal))
                return false;

            // Remember door in location-local space for OnExitLocation distance checks
            // (survives floating-origin shifts; world pos of the tile origin is useless here).
            dressedAnchorLocalPos = locationTransform.InverseTransformPoint(doorPos);
            hasDressedAnchor = true;

            doorNormal = EnsureOutwardDoorNormal(doorPos, doorNormal, locationTransform);
            Vector3 right = Vector3.Cross(Vector3.up, doorNormal).normalized;
            float doorRefY = doorPos.y;

            EnsureEntranceMaterials();
            LoadClimateEntranceMaterials(location);
            EntranceArchetype archetype = ResolveQuestEntranceArchetype(location);
            lastDressResult = GetArchetypeDisplayName(archetype);
            Transform parent = activeDressingRoot.transform;

            switch (archetype)
            {
                case EntranceArchetype.FortressGatehouse:
                    BuildFortressGatehouse(doorPos, doorNormal, right, doorRefY, rng, parent);
                    break;
                case EntranceArchetype.RockyCaveMouth:
                    BuildRockyCaveMouth(doorPos, doorNormal, right, doorRefY, rng, parent);
                    break;
                case EntranceArchetype.CryptSanctum:
                    BuildCryptSanctum(doorPos, doorNormal, right, doorRefY, rng, parent);
                    break;
                case EntranceArchetype.AncientForestShrine:
                    BuildAncientForestShrine(doorPos, doorNormal, right, doorRefY, rng, parent, location, locationTransform);
                    break;
                case EntranceArchetype.TimberMineShaft:
                    BuildTimberMineShaft(doorPos, doorNormal, right, doorRefY, rng, parent);
                    break;
                case EntranceArchetype.SunkenBarrowMound:
                    BuildSunkenBarrowMound(doorPos, doorNormal, right, doorRefY, rng, parent);
                    break;
                case EntranceArchetype.ArcaneSanctum:
                    BuildArcaneSanctum(doorPos, doorNormal, right, doorRefY, rng, parent);
                    break;
                default:
                    BuildRuinedBastion(doorPos, doorNormal, right, doorRefY, rng, parent);
                    break;
            }

            // Distant framing nature flats — well outside the monumental dressing.
            ClimateNatureSets nature = ClimateSwaps.FromAPITextureSet(location.Climate.NatureSet);
            int natureArchive = ClimateSwaps.GetNatureArchive(nature, ClimateSeason.Summer);
            List<Vector3> doorLocals = CollectDoorPositions(locationTransform);
            for (int i = 0; i < 6; i++)
            {
                float side = (i % 2 == 0) ? -1f : 1f;
                float along = 10.5f + (i / 2) * 1.6f + (float)rng.NextDouble() * 1.2f;
                float lateral = 7.5f + (float)rng.NextDouble() * 3.5f;
                Vector3 world = GroundWorldPosNear(doorPos + doorNormal * along + right * (side * lateral), doorRefY);
                Vector3 lp = locationTransform.InverseTransformPoint(world);
                if (IsNearDoor(lp, doorLocals, DoorClearRadius + 1f))
                    continue;
                bool rock = rng.NextDouble() < 0.45;
                int record = rock
                    ? NatureRockRecords[rng.Next(0, NatureRockRecords.Length)]
                    : NatureTreeRecords[rng.Next(0, NatureTreeRecords.Length)];
                SpawnFlat(natureArchive, record, lp, locationTransform, doorRefY);
            }

            return activeDressingRoot != null && activeDressingRoot.transform.childCount > 0;
        }

        /// <summary>
        /// DFU's GetDoorNormal points away from the door into open ground (StreamingWorld /
        /// VisualShowcase place the player at door + normal * stand-off). NEVER flip that
        /// normal into the mound — averaging all MeshRenderer bounds across the location
        /// (terrain + blocks) was flipping Privateer's Hold dressing behind the door.
        /// Prefer the exterior player's yard side, then a short raycast into the mound.
        /// </summary>
        static Vector3 EnsureOutwardDoorNormal(Vector3 doorPos, Vector3 doorNormal, Transform locationTransform)
        {
            doorNormal.y = 0f;
            if (doorNormal.sqrMagnitude < 0.0001f)
                doorNormal = Vector3.forward;
            doorNormal.Normalize();

            // Visual Showcase / exit placement already stands the player in the yard at
            // doorPos + foundDoorNormal * N. Keep normal pointing toward that yard.
            if (GameManager.Instance != null
                && GameManager.Instance.PlayerObject != null
                && GameManager.Instance.PlayerEnterExit != null
                && !GameManager.Instance.PlayerEnterExit.IsPlayerInside)
            {
                Vector3 toPlayer = GameManager.Instance.PlayerObject.transform.position - doorPos;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 1f)
                {
                    if (Vector3.Dot(doorNormal, toPlayer.normalized) < 0f)
                        doorNormal = -doorNormal;
                    return doorNormal.normalized;
                }
            }

            // No reliable player cue — probe: mound/keep should be behind the door (-normal).
            // If the ahead probe hits solid and the behind probe does not, flip into the yard.
            const float probeDist = 4.5f;
            Vector3 origin = doorPos + Vector3.up * 1.25f;
            bool hitBehind = Physics.Raycast(origin, -doorNormal, probeDist);
            bool hitAhead = Physics.Raycast(origin, doorNormal, probeDist);
            if (hitAhead && !hitBehind)
                doorNormal = -doorNormal;

            return doorNormal.normalized;
        }

        // Archetype selection lives in QuestEntranceAlignment.ResolveEntranceArchetype
        // (quest theme → unique sites → name keywords → dungeon type → climate).

        /// <summary>
        /// Enclosed medieval stone gatehouse wrapping the vanilla mound (Privateer's Hold showcase).
        /// </summary>
        void BuildFortressGatehouse(Vector3 doorPos, Vector3 doorNormal, Vector3 right, float doorRefY, System.Random rng, Transform parent)
        {
            Material wallMat = FirstMat(matCastle, matCityWalls, matRuins, matFallback, brazierStoneMat);
            Material roofMat = FirstMat(matRoofs, matCastle, matFallback, brazierStoneMat);
            Material ironMat = FirstMat(matDoors, brazierIronMat, matFallback);

            float baseY = doorRefY - BaseSink;

            // Back stone keep enclosure — wraps mound from behind & above.
            SpawnMeshBox(parent, "KeepEnclosure",
                DoorFramePos(doorPos, doorNormal, right, along: -2.4f, lateral: 0f, y: baseY + 4.7f * 0.5f),
                new Vector3(7.6f, 4.7f + BaseSink, 4.4f), doorNormal, wallMat);

            // Left & right front masonry jamb walls — snug 2.8m portal.
            SpawnMeshBox(parent, "JambL",
                DoorFramePos(doorPos, doorNormal, right, along: 0.45f, lateral: -2.45f, y: baseY + 4.7f * 0.5f),
                new Vector3(2.1f, 4.7f + BaseSink, 1.5f), doorNormal, wallMat);
            SpawnMeshBox(parent, "JambR",
                DoorFramePos(doorPos, doorNormal, right, along: 0.45f, lateral: 2.45f, y: baseY + 4.7f * 0.5f),
                new Vector3(2.1f, 4.7f + BaseSink, 1.5f), doorNormal, wallMat);

            // Upper spandrel above portal (bottom at z=3.2m).
            SpawnMeshBox(parent, "Spandrel",
                DoorFramePos(doorPos, doorNormal, right, along: 0.45f, lateral: 0f, y: 3.2f + 1.5f * 0.5f),
                new Vector3(2.8f, 1.5f, 1.5f), doorNormal, wallMat);

            // True curved stone archway — springing at 1.9m, crown at 3.3m.
            SpawnMeshArch(parent, "GateArch",
                DoorFramePos(doorPos, doorNormal, right, along: 0.55f, lateral: 0f, y: 1.9f),
                innerRadius: 1.4f, outerRadius: 1.9f, depth: 1.35f, doorNormal, wallMat);

            // Iron portcullis spikes peeking 0.55m beneath the upper arch.
            for (int t = 0; t < 5; t++)
            {
                float u = (t / 4f) * 2f - 1f;
                float lat = u * 1.05f;
                SpawnMeshBox(parent, "Portcullis" + t,
                    DoorFramePos(doorPos, doorNormal, right, along: 0.7f, lateral: lat, y: 3.05f - 0.55f * 0.5f),
                    new Vector3(0.1f, 0.55f, 0.1f), doorNormal, ironMat);
            }
            SpawnMeshBox(parent, "PortcullisTie",
                DoorFramePos(doorPos, doorNormal, right, along: 0.7f, lateral: 0f, y: 3.05f),
                new Vector3(2.2f, 0.08f, 0.08f), doorNormal, ironMat);

            // 6 battlement merlons across the top parapet (z = 4.7..5.4).
            for (int m = 0; m < 6; m++)
            {
                float lat = -2.75f + m * 1.1f;
                SpawnMeshBox(parent, "Merlon" + m,
                    DoorFramePos(doorPos, doorNormal, right, along: 0.35f, lateral: lat, y: 4.7f + 0.7f * 0.5f),
                    new Vector3(0.55f, 0.7f, 0.7f), doorNormal, wallMat);
            }

            // Twin flanking 8-sided stone turrets + conical roofs.
            BuildGatehouseTurret(parent, doorPos, doorNormal, right, baseY, -3.85f, wallMat, roofMat);
            BuildGatehouseTurret(parent, doorPos, doorNormal, right, baseY, 3.85f, wallMat, roofMat);

            PlaceTwinBraziers(doorPos, doorNormal, right, doorRefY, parent,
                forward: 1.85f, lateralOff: 2.05f, brazierHeight: 1.55f,
                fireStyle: EntranceFireStyle.Warm, mistAlong: 1.2f, mistThick: false);
        }

        void BuildGatehouseTurret(Transform parent, Vector3 doorPos, Vector3 doorNormal, Vector3 right,
            float baseY, float lateral, Material wallMat, Material roofMat)
        {
            float turretH = 5.4f + BaseSink;
            Vector3 turretBase = DoorFramePos(doorPos, doorNormal, right, along: 0.35f, lateral: lateral, y: baseY);
            SpawnMeshCylinder(parent, "Turret" + (lateral < 0 ? "L" : "R"),
                turretBase, bottomRadius: 1.48f, topRadius: 1.35f, height: turretH, doorNormal, wallMat);

            // Stepped stone collar
            SpawnMeshCylinder(parent, "TurretCollar" + (lateral < 0 ? "L" : "R"),
                DoorFramePos(doorPos, doorNormal, right, along: 0.35f, lateral: lateral, y: baseY + turretH - 0.15f),
                bottomRadius: 1.55f, topRadius: 1.55f, height: 0.35f, doorNormal, wallMat);

            // Conical snow-dusted roof (Exterior_Roofs)
            SpawnMeshConeRoof(parent, "TurretRoof" + (lateral < 0 ? "L" : "R"),
                DoorFramePos(doorPos, doorNormal, right, along: 0.35f, lateral: lateral, y: baseY + turretH + 0.15f),
                radius: 1.65f, height: 2.25f, doorNormal, roofMat);
        }

        /// <summary>
        /// Sculpted rocky cave mouth with timber mine portal framing the recessed door.
        /// </summary>
        void BuildRockyCaveMouth(Vector3 doorPos, Vector3 doorNormal, Vector3 right, float doorRefY, System.Random rng, Transform parent)
        {
            Material rockMat = FirstMat(matMines, matRuins, matCrypt, matFallback, brazierStoneMat);
            Material snowMat = FirstMat(matSnowCap, matRoofs, rockMat);
            Material timberMat = FirstMat(matDoors, brazierIronMat, matFallback);
            float baseY = doorRefY - BaseSink;
            bool winter = IsWinterSeason();
            int seed = rng.Next();

            // Massive sculpted cliff hill behind & above the mound.
            SpawnMeshRock(parent, "CliffHill",
                DoorFramePos(doorPos, doorNormal, right, along: -2.6f, lateral: 0f, y: baseY + 1.4f),
                new Vector3(4.5f, 3.2f, 3.0f), seed, doorNormal, rockMat);

            if (winter)
            {
                SpawnMeshRock(parent, "SnowCap",
                    DoorFramePos(doorPos, doorNormal, right, along: -2.6f, lateral: 0f, y: baseY + 3.6f),
                    new Vector3(2.2f, 1.1f, 1.6f), seed ^ 0xABC, doorNormal, snowMat);
            }

            // Overhanging rocky crag brow strictly above z = 3.05m.
            SpawnMeshRock(parent, "CragBrow",
                DoorFramePos(doorPos, doorNormal, right, along: 0.2f, lateral: 0f, y: 3.05f + 1.1f),
                new Vector3(3.2f, 1.4f, 1.8f), seed ^ 0x55, doorNormal, rockMat);

            // Layered left & right rocky cliff buttresses tapering to ground boulders.
            float[] laterals = { 3.0f, 4.5f, 5.6f };
            float[] radiiScale = { 1.0f, 0.78f, 0.55f };
            for (int i = 0; i < laterals.Length; i++)
            {
                float scale = radiiScale[i];
                float h = 2.8f * scale + 0.6f;
                SpawnMeshRock(parent, "ButtressL" + i,
                    DoorFramePos(doorPos, doorNormal, right, along: 0.1f - i * 0.35f, lateral: -laterals[i], y: baseY + h * 0.35f),
                    new Vector3(1.6f * scale, h * 0.55f, 1.4f * scale), seed + i * 17, doorNormal, rockMat);
                SpawnMeshRock(parent, "ButtressR" + i,
                    DoorFramePos(doorPos, doorNormal, right, along: 0.1f - i * 0.35f, lateral: laterals[i], y: baseY + h * 0.35f),
                    new Vector3(1.6f * scale, h * 0.55f, 1.4f * scale), seed + i * 31, doorNormal, rockMat);
            }

            // Dark heavy timber cave/mine portal frame — keeps door corridor clear.
            SpawnMeshBox(parent, "TimberPostL",
                DoorFramePos(doorPos, doorNormal, right, along: 0.85f, lateral: -1.50f, y: baseY + 3.0f * 0.5f),
                new Vector3(0.28f, 3.0f + BaseSink, 0.28f), doorNormal, timberMat);
            SpawnMeshBox(parent, "TimberPostR",
                DoorFramePos(doorPos, doorNormal, right, along: 0.85f, lateral: 1.50f, y: baseY + 3.0f * 0.5f),
                new Vector3(0.28f, 3.0f + BaseSink, 0.28f), doorNormal, timberMat);
            SpawnMeshBox(parent, "TimberBeam",
                DoorFramePos(doorPos, doorNormal, right, along: 0.85f, lateral: 0f, y: 3.02f),
                new Vector3(3.2f, 0.32f, 0.32f), doorNormal, timberMat);

            PlaceTwinBraziers(doorPos, doorNormal, right, doorRefY, parent,
                forward: 1.85f, lateralOff: 2.15f, brazierHeight: 1.45f,
                fireStyle: EntranceFireStyle.Warm, mistAlong: 1.0f, mistThick: false);
        }

        /// <summary>
        /// Enclosed stone mausoleum with pitched roof, curved archway, and cold soulfire.
        /// </summary>
        void BuildCryptSanctum(Vector3 doorPos, Vector3 doorNormal, Vector3 right, float doorRefY, System.Random rng, Transform parent)
        {
            Material stoneMat = FirstMat(matCrypt, matRuins, matCastle, matFallback, brazierStoneMat);
            Material roofMat = FirstMat(matRoofs, matCrypt, matFallback, brazierStoneMat);
            float baseY = doorRefY - BaseSink;

            // Solid enclosed stone mausoleum wrapping the mound.
            SpawnMeshBox(parent, "Mausoleum",
                DoorFramePos(doorPos, doorNormal, right, along: -2.2f, lateral: 0f, y: baseY + 4.4f * 0.5f),
                new Vector3(7.6f, 4.4f + BaseSink, 5.2f), doorNormal, stoneMat);

            // Pitched stone roof + triangular front pediment (snow-covered in winter via Exterior_Roofs).
            SpawnMeshPitchedRoof(parent, "MausoleumRoof",
                DoorFramePos(doorPos, doorNormal, right, along: -2.0f, lateral: 0f, y: baseY + 4.4f),
                width: 8.0f, height: 2.4f, depth: 5.6f, doorNormal, roofMat);

            // 4 engaged stone pilasters flanking the portal.
            float[] pilasterLat = { -2.0f, -1.55f, 1.55f, 2.0f };
            for (int i = 0; i < pilasterLat.Length; i++)
            {
                SpawnMeshBox(parent, "Pilaster" + i,
                    DoorFramePos(doorPos, doorNormal, right, along: 0.55f, lateral: pilasterLat[i], y: baseY + 3.6f * 0.5f),
                    new Vector3(0.38f, 3.6f + BaseSink, 0.42f), doorNormal, stoneMat);
            }

            // Snug 2.8m curved stone archway over the doorway.
            SpawnMeshArch(parent, "CryptArch",
                DoorFramePos(doorPos, doorNormal, right, along: 0.65f, lateral: 0f, y: 1.9f),
                innerRadius: 1.4f, outerRadius: 1.85f, depth: 1.2f, doorNormal, stoneMat);

            // Stepped stone threshold (outside corridor height band so walk stays clear).
            SpawnMeshBox(parent, "Threshold",
                DoorFramePos(doorPos, doorNormal, right, along: 0.95f, lateral: 0f, y: doorRefY - 0.12f),
                new Vector3(2.6f, 0.22f, 0.7f), doorNormal, stoneMat);

            // Twin stone fire bowls with eerie cold-blue soulfire & thick ground mist.
            PlaceTwinBraziers(doorPos, doorNormal, right, doorRefY, parent,
                forward: 1.9f, lateralOff: 2.2f, brazierHeight: 1.35f,
                fireStyle: EntranceFireStyle.ColdBlue, mistAlong: 0.9f, mistThick: true);
        }

        /// <summary>
        /// Intact octagonal watchtower + curtain wall + collapsed ruin flank with fallen masonry.
        /// </summary>
        void BuildRuinedBastion(Vector3 doorPos, Vector3 doorNormal, Vector3 right, float doorRefY, System.Random rng, Transform parent)
        {
            Material stoneMat = FirstMat(matRuins, matCastle, matCityWalls, matFallback, brazierStoneMat);
            Material rockMat = FirstMat(matMines, matRuins, matFallback, brazierStoneMat);
            float baseY = doorRefY - BaseSink;
            int seed = rng.Next();

            // Tall intact octagonal stone watchtower on the left flank.
            float towerH = 6.2f + BaseSink;
            SpawnMeshCylinder(parent, "Watchtower",
                DoorFramePos(doorPos, doorNormal, right, along: 0.2f, lateral: -3.7f, y: baseY),
                bottomRadius: 1.35f, topRadius: 1.2f, height: towerH, doorNormal, stoneMat);

            // Crenellated top
            for (int m = 0; m < 4; m++)
            {
                float ang = (m / 4f) * Mathf.PI * 2f + 0.4f;
                float lat = -3.7f + Mathf.Cos(ang) * 0.95f;
                float along = 0.2f + Mathf.Sin(ang) * 0.95f;
                SpawnMeshBox(parent, "TowerMerlon" + m,
                    DoorFramePos(doorPos, doorNormal, right, along: along, lateral: lat, y: baseY + towerH + 0.25f),
                    new Vector3(0.4f, 0.55f, 0.4f), doorNormal, stoneMat);
            }

            // Solid curtain wall connecting tower to arch (left of portal only).
            SpawnMeshBox(parent, "CurtainWall",
                DoorFramePos(doorPos, doorNormal, right, along: 0.35f, lateral: -2.4f, y: baseY + 3.8f * 0.5f),
                new Vector3(2.0f, 3.8f + BaseSink, 1.4f), doorNormal, stoneMat);

            // Curved stone archway over the doorway.
            SpawnMeshArch(parent, "RuinArch",
                DoorFramePos(doorPos, doorNormal, right, along: 0.55f, lateral: 0f, y: 1.85f),
                innerRadius: 1.4f, outerRadius: 1.9f, depth: 1.3f, doorNormal, stoneMat);

            // Spandrel / keystone block above arch.
            SpawnMeshBox(parent, "RuinSpandrel",
                DoorFramePos(doorPos, doorNormal, right, along: 0.45f, lateral: 0f, y: 3.4f),
                new Vector3(2.9f, 1.1f, 1.3f), doorNormal, stoneMat);

            // Jaggedly collapsed stepped ruin wall on the right flank.
            float[] stepLat = { 2.5f, 3.2f, 3.8f, 4.2f };
            float[] stepH = { 3.6f, 2.7f, 1.8f, 1.1f };
            for (int i = 0; i < stepLat.Length; i++)
            {
                SpawnMeshBox(parent, "CollapseStep" + i,
                    DoorFramePos(doorPos, doorNormal, right, along: 0.3f - i * 0.15f, lateral: stepLat[i],
                        y: baseY + stepH[i] * 0.5f),
                    new Vector3(1.1f - i * 0.12f, stepH[i] + BaseSink, 1.3f), doorNormal, stoneMat);
            }

            // Faceted fallen boulders / masonry chunks on the collapsed side.
            for (int r = 0; r < 5; r++)
            {
                float lat = 2.8f + (float)rng.NextDouble() * 2.4f;
                float along = 0.8f + (float)rng.NextDouble() * 2.2f;
                float rs = 0.35f + (float)rng.NextDouble() * 0.55f;
                Vector3 ground = GroundWorldPosNear(
                    doorPos + doorNormal * along + right * lat, doorRefY);
                ground.y = Mathf.Min(ground.y, doorRefY) - 0.15f;
                SpawnMeshRock(parent, "FallenChunk" + r,
                    ground + Vector3.up * (rs * 0.25f),
                    new Vector3(rs * 1.4f, rs * 0.9f, rs * 1.2f), seed + r * 13, doorNormal, rockMat);
            }

            PlaceTwinBraziers(doorPos, doorNormal, right, doorRefY, parent,
                forward: 1.9f, lateralOff: 2.2f, brazierHeight: 1.5f,
                fireStyle: EntranceFireStyle.Warm, mistAlong: 1.1f, mistThick: false);
        }

        /// <summary>
        /// Forest/woodland shrine — mossy ruin enclosure, curved stone arch, timber pillars,
        /// flanking nature flats outside the approach corridor, soft emerald lantern glow.
        /// </summary>
        void BuildAncientForestShrine(Vector3 doorPos, Vector3 doorNormal, Vector3 right, float doorRefY,
            System.Random rng, Transform parent, DFLocation location, Transform locationTransform)
        {
            Material stoneMat = FirstMat(matRuins, matCrypt, matCastle, matFallback, brazierStoneMat);
            Material timberMat = FirstMat(matDoors, brazierIronMat, matFallback);
            Material rockMat = FirstMat(matMines, matRuins, matFallback, brazierStoneMat);
            float baseY = doorRefY - BaseSink;
            int seed = rng.Next();

            // Low mossy sanctuary enclosure wrapping the mound.
            SpawnMeshBox(parent, "ShrineEnclosure",
                DoorFramePos(doorPos, doorNormal, right, along: -2.3f, lateral: 0f, y: baseY + 3.4f * 0.5f),
                new Vector3(7.2f, 3.4f + BaseSink, 4.6f), doorNormal, stoneMat);

            // Curved weathered stone archway.
            SpawnMeshArch(parent, "ShrineArch",
                DoorFramePos(doorPos, doorNormal, right, along: 0.55f, lateral: 0f, y: 1.85f),
                innerRadius: 1.4f, outerRadius: 1.85f, depth: 1.15f, doorNormal, stoneMat);

            // 4 heavy dark-timber shrine pillars flanking the portal (outside corridor).
            float[] pillarLat = { -2.35f, -1.75f, 1.75f, 2.35f };
            for (int i = 0; i < pillarLat.Length; i++)
            {
                SpawnMeshBox(parent, "ShrinePillar" + i,
                    DoorFramePos(doorPos, doorNormal, right, along: 0.95f, lateral: pillarLat[i],
                        y: baseY + 3.2f * 0.5f),
                    new Vector3(0.34f, 3.2f + BaseSink, 0.34f), doorNormal, timberMat);
            }

            // Stepped stone altar-threshold (low — stays under walk height band).
            SpawnMeshBox(parent, "AltarStep0",
                DoorFramePos(doorPos, doorNormal, right, along: 1.05f, lateral: 0f, y: doorRefY - 0.18f),
                new Vector3(2.5f, 0.2f, 0.75f), doorNormal, stoneMat);
            SpawnMeshBox(parent, "AltarStep1",
                DoorFramePos(doorPos, doorNormal, right, along: 1.45f, lateral: 0f, y: doorRefY - 0.32f),
                new Vector3(2.9f, 0.18f, 0.55f), doorNormal, stoneMat);

            // Natural framing boulders nestled into left/right flanks.
            SpawnMeshRock(parent, "ShrineRockL",
                DoorFramePos(doorPos, doorNormal, right, along: 0.2f, lateral: -3.6f, y: baseY + 0.9f),
                new Vector3(1.5f, 1.2f, 1.3f), seed, doorNormal, rockMat);
            SpawnMeshRock(parent, "ShrineRockR",
                DoorFramePos(doorPos, doorNormal, right, along: 0.35f, lateral: 3.7f, y: baseY + 0.85f),
                new Vector3(1.6f, 1.15f, 1.4f), seed ^ 0x3F, doorNormal, rockMat);

            // Climate-matched woodland trees/shrubs — outside |lateral| <= 2.4m clear approach.
            ClimateNatureSets nature = ClimateSwaps.FromAPITextureSet(location.Climate.NatureSet);
            int natureArchive = ClimateSwaps.GetNatureArchive(nature,
                IsWinterSeason() ? ClimateSeason.Winter : ClimateSeason.Summer);
            float[] treeLat = { -3.4f, -4.6f, 3.4f, 4.6f };
            float[] treeAlong = { 2.2f, 3.6f, 2.2f, 3.6f };
            for (int t = 0; t < treeLat.Length; t++)
            {
                Vector3 world = GroundWorldPosNear(
                    doorPos + doorNormal * treeAlong[t] + right * treeLat[t], doorRefY);
                Vector3 lp = locationTransform.InverseTransformPoint(world);
                int record = (t % 2 == 0)
                    ? NatureTreeRecords[rng.Next(0, NatureTreeRecords.Length)]
                    : NatureShrubRecords[rng.Next(0, NatureShrubRecords.Length)];
                SpawnFlat(natureArchive, record, lp, locationTransform, doorRefY);
            }

            PlaceTwinBraziers(doorPos, doorNormal, right, doorRefY, parent,
                forward: 1.95f, lateralOff: 2.35f, brazierHeight: 1.4f,
                fireStyle: EntranceFireStyle.ForestEmerald, mistAlong: 1.0f, mistThick: true);
        }

        /// <summary>
        /// Timber minehead — rocky hillside, dark-timber frame at ±1.55m, knee braces,
        /// sloped plank canopy, ore piles, warm torch braziers.
        /// </summary>
        void BuildTimberMineShaft(Vector3 doorPos, Vector3 doorNormal, Vector3 right, float doorRefY,
            System.Random rng, Transform parent)
        {
            Material rockMat = FirstMat(matMines, matRuins, matFallback, brazierStoneMat);
            Material timberMat = FirstMat(matDoors, matRoofs, brazierIronMat, matFallback);
            Material roofMat = FirstMat(matRoofs, timberMat, matFallback);
            float baseY = doorRefY - BaseSink;
            int seed = rng.Next();

            // Sculpted rocky hillside enclosure behind the mound.
            SpawnMeshRock(parent, "MineHill",
                DoorFramePos(doorPos, doorNormal, right, along: -2.5f, lateral: 0f, y: baseY + 1.5f),
                new Vector3(4.2f, 2.8f, 3.2f), seed, doorNormal, rockMat);

            // Heavy vertical timber posts at ±1.55m (straight — corridor clear).
            SpawnMeshBox(parent, "MinePostL",
                DoorFramePos(doorPos, doorNormal, right, along: 0.75f, lateral: -1.55f, y: baseY + 3.1f * 0.5f),
                new Vector3(0.32f, 3.1f + BaseSink, 0.32f), doorNormal, timberMat);
            SpawnMeshBox(parent, "MinePostR",
                DoorFramePos(doorPos, doorNormal, right, along: 0.75f, lateral: 1.55f, y: baseY + 3.1f * 0.5f),
                new Vector3(0.32f, 3.1f + BaseSink, 0.32f), doorNormal, timberMat);

            // Header beam across posts.
            SpawnMeshBox(parent, "MineHeader",
                DoorFramePos(doorPos, doorNormal, right, along: 0.75f, lateral: 0f, y: 3.05f),
                new Vector3(3.3f, 0.3f, 0.3f), doorNormal, timberMat);

            // Angled knee-braces (far enough laterally that the lean never clips the corridor).
            SpawnMeshBox(parent, "KneeBraceL",
                DoorFramePos(doorPos, doorNormal, right, along: 1.15f, lateral: -1.95f, y: baseY + 1.4f),
                new Vector3(0.22f, 1.6f, 0.22f), doorNormal, timberMat);
            SpawnMeshBox(parent, "KneeBraceR",
                DoorFramePos(doorPos, doorNormal, right, along: 1.15f, lateral: 1.95f, y: baseY + 1.4f),
                new Vector3(0.22f, 1.6f, 0.22f), doorNormal, timberMat);

            // Sloped timber plank roof / mine shed canopy protecting the shaft mouth.
            SpawnMeshPitchedRoof(parent, "MineCanopy",
                DoorFramePos(doorPos, doorNormal, right, along: 0.55f, lateral: 0f, y: 3.15f),
                width: 4.6f, height: 1.35f, depth: 2.4f, doorNormal, roofMat);

            // Stacked timber support beams beside the entrance.
            for (int s = 0; s < 3; s++)
            {
                float y = doorRefY + 0.15f + s * 0.28f;
                SpawnMeshBox(parent, "TimberStackL" + s,
                    DoorFramePos(doorPos, doorNormal, right, along: 1.6f, lateral: -2.55f, y: y),
                    new Vector3(1.1f, 0.22f, 0.22f), doorNormal, timberMat);
                SpawnMeshBox(parent, "TimberStackR" + s,
                    DoorFramePos(doorPos, doorNormal, right, along: 1.6f, lateral: 2.55f, y: y),
                    new Vector3(1.1f, 0.22f, 0.22f), doorNormal, timberMat);
            }

            // Low faceted ore-rock piles on the flanks.
            SpawnMeshRock(parent, "OrePileL",
                DoorFramePos(doorPos, doorNormal, right, along: 1.9f, lateral: -3.3f, y: baseY + 0.45f),
                new Vector3(1.1f, 0.7f, 0.95f), seed + 11, doorNormal, rockMat);
            SpawnMeshRock(parent, "OrePileR",
                DoorFramePos(doorPos, doorNormal, right, along: 2.0f, lateral: 3.4f, y: baseY + 0.4f),
                new Vector3(1.15f, 0.65f, 1.0f), seed + 29, doorNormal, rockMat);

            PlaceTwinBraziers(doorPos, doorNormal, right, doorRefY, parent,
                forward: 2.0f, lateralOff: 2.25f, brazierHeight: 1.35f,
                fireStyle: EntranceFireStyle.Warm, mistAlong: 0.95f, mistThick: false);
        }

        /// <summary>
        /// Wide low turf/earth-and-stone burial mound with recessed megalithic portal,
        /// upright jambs at ±1.55m, stepped lintel, cold mist + twin low fire bowls.
        /// </summary>
        void BuildSunkenBarrowMound(Vector3 doorPos, Vector3 doorNormal, Vector3 right, float doorRefY,
            System.Random rng, Transform parent)
        {
            Material earthMat = FirstMat(matRuins, matMines, matSnowCap, matFallback, brazierStoneMat);
            Material stoneMat = FirstMat(matCrypt, matRuins, matCastle, matFallback, brazierStoneMat);
            Material capMat = FirstMat(matSnowCap, matRoofs, earthMat);
            float baseY = doorRefY - BaseSink;
            int seed = rng.Next();
            bool winter = IsWinterSeason();

            // Broad low faceted hill dome enclosing the vanilla mound.
            SpawnMeshRock(parent, "BarrowDome",
                DoorFramePos(doorPos, doorNormal, right, along: -2.2f, lateral: 0f, y: baseY + 1.1f),
                new Vector3(5.5f, 2.2f, 4.2f), seed, doorNormal, earthMat);
            if (winter)
            {
                SpawnMeshRock(parent, "BarrowSnowCap",
                    DoorFramePos(doorPos, doorNormal, right, along: -2.2f, lateral: 0f, y: baseY + 2.6f),
                    new Vector3(3.2f, 0.9f, 2.6f), seed ^ 0x91, doorNormal, capMat);
            }

            // Heavy recessed cut-stone megalithic portal — upright squared jambs at ±1.55m.
            SpawnMeshBox(parent, "MegalithJambL",
                DoorFramePos(doorPos, doorNormal, right, along: 0.5f, lateral: -1.55f, y: baseY + 3.0f * 0.5f),
                new Vector3(0.55f, 3.0f + BaseSink, 0.7f), doorNormal, stoneMat);
            SpawnMeshBox(parent, "MegalithJambR",
                DoorFramePos(doorPos, doorNormal, right, along: 0.5f, lateral: 1.55f, y: baseY + 3.0f * 0.5f),
                new Vector3(0.55f, 3.0f + BaseSink, 0.7f), doorNormal, stoneMat);

            // Thick stepped stone lintel & carved cornice at z = 2.9m..3.7m.
            SpawnMeshBox(parent, "MegalithLintel",
                DoorFramePos(doorPos, doorNormal, right, along: 0.5f, lateral: 0f, y: 2.95f),
                new Vector3(3.5f, 0.45f, 0.85f), doorNormal, stoneMat);
            SpawnMeshBox(parent, "MegalithCornice",
                DoorFramePos(doorPos, doorNormal, right, along: 0.45f, lateral: 0f, y: 3.45f),
                new Vector3(3.8f, 0.35f, 0.95f), doorNormal, stoneMat);
            SpawnMeshBox(parent, "MegalithCrown",
                DoorFramePos(doorPos, doorNormal, right, along: 0.4f, lateral: 0f, y: 3.75f),
                new Vector3(3.2f, 0.25f, 0.7f), doorNormal, stoneMat);

            // Low flanking stone retaining walls curving outward into the hillside.
            float[] wallLat = { -2.6f, -3.4f, -4.1f, 2.6f, 3.4f, 4.1f };
            float[] wallH = { 1.8f, 1.35f, 0.9f, 1.8f, 1.35f, 0.9f };
            float[] wallAlong = { 0.3f, 0.55f, 0.9f, 0.3f, 0.55f, 0.9f };
            for (int i = 0; i < wallLat.Length; i++)
            {
                SpawnMeshBox(parent, "RetainWall" + i,
                    DoorFramePos(doorPos, doorNormal, right, along: wallAlong[i], lateral: wallLat[i],
                        y: baseY + wallH[i] * 0.5f),
                    new Vector3(1.0f, wallH[i] + BaseSink, 0.55f), doorNormal, stoneMat);
            }

            PlaceTwinBraziers(doorPos, doorNormal, right, doorRefY, parent,
                forward: 1.85f, lateralOff: 2.3f, brazierHeight: 1.05f,
                fireStyle: EntranceFireStyle.ColdBlue, mistAlong: 0.85f, mistThick: true);
        }

        /// <summary>
        /// Tall narrow stepped dark-stone arcane gatehouse with twin slender octagonal spires,
        /// high arched portal, and violet/indigo arcane flame braziers.
        /// </summary>
        void BuildArcaneSanctum(Vector3 doorPos, Vector3 doorNormal, Vector3 right, float doorRefY,
            System.Random rng, Transform parent)
        {
            Material stoneMat = FirstMat(matCrypt, matCastle, matRuins, matFallback, brazierStoneMat);
            Material roofMat = FirstMat(matRoofs, matCrypt, matFallback, brazierStoneMat);
            float baseY = doorRefY - BaseSink;

            // Tall narrow stepped dark-stone gatehouse wrapping the mound.
            SpawnMeshBox(parent, "ArcaneKeep",
                DoorFramePos(doorPos, doorNormal, right, along: -2.35f, lateral: 0f, y: baseY + 5.2f * 0.5f),
                new Vector3(6.4f, 5.2f + BaseSink, 4.0f), doorNormal, stoneMat);

            // Stepped stone plinths under the facade.
            SpawnMeshBox(parent, "ArcanePlinth",
                DoorFramePos(doorPos, doorNormal, right, along: 0.35f, lateral: 0f, y: baseY + 0.55f),
                new Vector3(6.8f, 1.1f + BaseSink, 1.6f), doorNormal, stoneMat);

            // Twin slender octagonal spire pylons at ±2.6m, height 6.4m + pointed caps.
            BuildArcaneSpire(parent, doorPos, doorNormal, right, baseY, -2.6f, stoneMat, roofMat);
            BuildArcaneSpire(parent, doorPos, doorNormal, right, baseY, 2.6f, stoneMat, roofMat);

            // High pointed/arched stone portal with recessed keystone.
            SpawnMeshArch(parent, "ArcaneArch",
                DoorFramePos(doorPos, doorNormal, right, along: 0.6f, lateral: 0f, y: 2.05f),
                innerRadius: 1.35f, outerRadius: 1.85f, depth: 1.25f, doorNormal, stoneMat);
            SpawnMeshBox(parent, "ArcaneKeystone",
                DoorFramePos(doorPos, doorNormal, right, along: 0.55f, lateral: 0f, y: 3.55f),
                new Vector3(0.55f, 0.55f, 1.15f), doorNormal, stoneMat);
            SpawnMeshBox(parent, "ArcaneSpandrel",
                DoorFramePos(doorPos, doorNormal, right, along: 0.5f, lateral: 0f, y: 4.15f),
                new Vector3(2.9f, 1.2f, 1.2f), doorNormal, stoneMat);

            // Stepped side jambs (outside corridor).
            SpawnMeshBox(parent, "ArcaneJambL",
                DoorFramePos(doorPos, doorNormal, right, along: 0.55f, lateral: -2.15f, y: baseY + 4.4f * 0.5f),
                new Vector3(1.4f, 4.4f + BaseSink, 1.2f), doorNormal, stoneMat);
            SpawnMeshBox(parent, "ArcaneJambR",
                DoorFramePos(doorPos, doorNormal, right, along: 0.55f, lateral: 2.15f, y: baseY + 4.4f * 0.5f),
                new Vector3(1.4f, 4.4f + BaseSink, 1.2f), doorNormal, stoneMat);

            PlaceTwinBraziers(doorPos, doorNormal, right, doorRefY, parent,
                forward: 1.9f, lateralOff: 2.4f, brazierHeight: 1.55f,
                fireStyle: EntranceFireStyle.ArcaneViolet, mistAlong: 1.05f, mistThick: true);
        }

        void BuildArcaneSpire(Transform parent, Vector3 doorPos, Vector3 doorNormal, Vector3 right,
            float baseY, float lateral, Material stoneMat, Material roofMat)
        {
            const float spireH = 6.4f;
            float totalH = spireH + BaseSink;
            SpawnMeshCylinder(parent, "ArcaneSpire" + (lateral < 0 ? "L" : "R"),
                DoorFramePos(doorPos, doorNormal, right, along: 0.25f, lateral: lateral, y: baseY),
                bottomRadius: 0.72f, topRadius: 0.58f, height: totalH, doorNormal, stoneMat);

            // Steep pointed stone spire cap.
            SpawnMeshConeRoof(parent, "ArcaneSpireCap" + (lateral < 0 ? "L" : "R"),
                DoorFramePos(doorPos, doorNormal, right, along: 0.25f, lateral: lateral, y: baseY + totalH),
                radius: 0.85f, height: 2.4f, doorNormal, roofMat);
        }

        enum EntranceFireStyle
        {
            Warm,
            ColdBlue,
            ForestEmerald,
            ArcaneViolet,
        }

        void PlaceTwinBraziers(
            Vector3 doorPos, Vector3 doorNormal, Vector3 right, float doorRefY, Transform parent,
            float forward, float lateralOff, float brazierHeight,
            EntranceFireStyle fireStyle, float mistAlong, bool mistThick)
        {
            // Keep braziers outside the doorway walk corridor (|lateral| <= DoorCorridorHalfWidth).
            lateralOff = Mathf.Max(lateralOff, Mathf.Max(MinLateralClear, DoorCorridorHalfWidth + 0.7f));
            Vector3 leftWorld = GroundWorldPosNear(doorPos + doorNormal * forward - right * lateralOff, doorRefY);
            Vector3 rightWorld = GroundWorldPosNear(doorPos + doorNormal * forward + right * lateralOff, doorRefY);

            bool warmCore = fireStyle == EntranceFireStyle.Warm || fireStyle == EntranceFireStyle.ForestEmerald;
            GameObject leftBrazier = SpawnStandingBrazier(leftWorld, parent, brazierHeight, warmCore);
            GameObject rightBrazier = SpawnStandingBrazier(rightWorld, parent, brazierHeight, warmCore);
            if (leftBrazier != null) leftWorld = leftBrazier.transform.position;
            if (rightBrazier != null) rightWorld = rightBrazier.transform.position;

            float lightY = brazierHeight + 0.2f;
            float emberY = brazierHeight - 0.2f;
            Color lightColor = FireStyleLightColor(fireStyle);
            EnsureDungeonTorch(ref dungeonTorchLeft, "DungeonEntranceTorchL", leftWorld + Vector3.up * lightY, lightColor);
            EnsureDungeonTorch(ref dungeonTorchRight, "DungeonEntranceTorchR", rightWorld + Vector3.up * lightY, lightColor);
            EnsureBrazierEmbers(ref brazierEmbersLeft, "DungeonEntranceEmbersL", leftWorld + Vector3.up * emberY, fireStyle);
            EnsureBrazierEmbers(ref brazierEmbersRight, "DungeonEntranceEmbersR", rightWorld + Vector3.up * emberY, fireStyle);

            Vector3 mistWorld = GroundWorldPosNear(doorPos + doorNormal * mistAlong, doorRefY);
            mistWorld.y += mistThick ? 0.55f : 0.45f;
            if (activeDressingRoot != null)
                EnsureDungeonMist(activeDressingRoot.transform.InverseTransformPoint(mistWorld), mistThick);
        }

        static Color FireStyleLightColor(EntranceFireStyle style)
        {
            switch (style)
            {
                case EntranceFireStyle.ColdBlue: return new Color(0.35f, 0.85f, 0.95f);
                case EntranceFireStyle.ForestEmerald: return new Color(0.45f, 0.95f, 0.55f);
                case EntranceFireStyle.ArcaneViolet: return new Color(0.55f, 0.28f, 0.95f);
                default: return new Color(1f, 0.55f, 0.22f);
            }
        }

        /// <summary>
        /// Collider-free standing iron fire brazier (~height meters) with unlit ember core.
        /// </summary>
        GameObject SpawnStandingBrazier(Vector3 worldPos, Transform parent, float height = 1.85f, bool warmFire = true)
        {
            if (parent == null)
                return null;

            EnsureEntranceMaterials();

            float plinthH = 0.32f;
            float bowlH = 0.30f;
            float standH = Mathf.Max(0.7f, height - plinthH - bowlH);
            float bowlY = plinthH + standH + bowlH * 0.5f;

            var root = new GameObject("StandingBrazier");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = parent.InverseTransformPoint(worldPos);

            var plinth = CreateDressingPart(root.transform, PrimitiveType.Cube, "Plinth",
                new Vector3(0.78f, plinthH, 0.78f), brazierStoneMat);
            if (plinth != null) plinth.transform.localPosition = new Vector3(0f, plinthH * 0.5f, 0f);
            var stand = CreateDressingPart(root.transform, PrimitiveType.Cylinder, "Stand",
                new Vector3(0.24f, standH * 0.5f, 0.24f), brazierIronMat);
            if (stand != null) stand.transform.localPosition = new Vector3(0f, plinthH + standH * 0.5f, 0f);
            var bowl = CreateDressingPart(root.transform, PrimitiveType.Cylinder, "Bowl",
                new Vector3(0.82f, bowlH * 0.5f, 0.82f), brazierIronMat);
            if (bowl != null) bowl.transform.localPosition = new Vector3(0f, bowlY, 0f);
            Material emberMat = warmFire ? brazierEmberMat : brazierColdEmberMat;
            var ember = CreateDressingPart(root.transform, PrimitiveType.Cylinder, "EmberCore",
                new Vector3(0.56f, 0.09f, 0.56f), emberMat);
            if (ember != null) ember.transform.localPosition = new Vector3(0f, bowlY + 0.04f, 0f);

            return root;
        }

        /// <summary>
        /// Door-relative world position. along=+doorNormal (toward player), lateral=right, y=absolute world Y.
        /// </summary>
        static Vector3 DoorFramePos(Vector3 doorPos, Vector3 doorNormal, Vector3 right, float along, float lateral, float y)
        {
            Vector3 p = doorPos + doorNormal * along + right * lateral;
            p.y = y;
            return p;
        }

        static bool IsWinterSeason()
        {
            try
            {
                if (DaggerfallUnity.Instance != null && DaggerfallUnity.Instance.WorldTime != null)
                    return DaggerfallUnity.Instance.WorldTime.Now.SeasonValue == DaggerfallDateTime.Seasons.Winter;
            }
            catch (System.Exception)
            {
                // Fall through
            }
            return false;
        }

        static Material FirstMat(params Material[] mats)
        {
            if (mats == null)
                return null;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null)
                    return mats[i];
            }
            return null;
        }

        void LoadClimateEntranceMaterials(DFLocation location)
        {
            ClimateBases climate = ClimateBases.Temperate;
            try
            {
                climate = ClimateSwaps.FromAPIClimateBase(location.Climate.ClimateType);
            }
            catch (System.Exception)
            {
                climate = ClimateBases.Temperate;
            }

            ClimateSeason season = IsWinterSeason() ? ClimateSeason.Winter : ClimateSeason.Summer;

            matCastle = LoadArena2Material(DFLocation.ClimateTextureSet.Exterior_Castle, 0, climate, season);
            matCityWalls = LoadArena2Material(DFLocation.ClimateTextureSet.Exterior_CityWalls, 0, climate, season);
            matRuins = LoadArena2Material(DFLocation.ClimateTextureSet.Exterior_Ruins, 0, climate, season);
            matCrypt = LoadArena2Material(DFLocation.ClimateTextureSet.Interior_CryptA, 0, climate, season);
            matMines = LoadArena2Material(DFLocation.ClimateTextureSet.Interior_Mines, 0, climate, season);
            matRoofs = LoadArena2Material(DFLocation.ClimateTextureSet.Exterior_Roofs, 0, climate, season);
            matDoors = LoadArena2Material(DFLocation.ClimateTextureSet.Exterior_Doors, 0, climate, season);
            matSnowCap = LoadArena2Material(DFLocation.ClimateTextureSet.Exterior_Terrain, 0, climate, season);

            if (matFallback == null)
            {
                try
                {
                    matFallback = MaterialReader.CreateDefaultMaterial();
                    if (matFallback != null)
                        matFallback.color = new Color(0.35f, 0.32f, 0.28f);
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning("TownRegionalDressing: fallback material failed — " + ex.Message);
                }
            }
        }

        /// <summary>
        /// Climate-swapped ARENA2 material via MaterialReader. Never returns pink/null — falls back cleanly.
        /// MaterialReader owns the returned material (do not Destroy).
        /// </summary>
        Material LoadArena2Material(DFLocation.ClimateTextureSet textureSet, int record, ClimateBases climate, ClimateSeason season)
        {
            try
            {
                if (DaggerfallUnity.Instance == null || DaggerfallUnity.Instance.MaterialReader == null)
                    return null;

                int archive = (int)textureSet;
                archive = ClimateSwaps.ApplyClimate(archive, record, climate, season);
                Material mat = DaggerfallUnity.Instance.MaterialReader.GetMaterial(archive, record);
                if (mat != null)
                    return mat;

                // Retry without climate swap (interior archives often lack climate variants).
                mat = DaggerfallUnity.Instance.MaterialReader.GetMaterial((int)textureSet, record);
                return mat;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("TownRegionalDressing: GetMaterial " + textureSet + "/" + record + " failed — " + ex.Message);
                return null;
            }
        }

        void SpawnMeshBox(Transform parent, string name, Vector3 worldCenter, Vector3 size, Vector3 faceDir, Material mat)
        {
            Mesh mesh = DungeonEntranceMeshBuilder.CreateBoxMesh(size);
            SpawnProceduralMesh(parent, name, worldCenter, faceDir, mesh, mat);
        }

        void SpawnMeshCylinder(Transform parent, string name, Vector3 worldBase, float bottomRadius, float topRadius, float height, Vector3 faceDir, Material mat)
        {
            Mesh mesh = DungeonEntranceMeshBuilder.CreateOctagonalCylinderMesh(bottomRadius, topRadius, height);
            // Cylinder mesh origin is at base (y=0); yaw-only so the shaft stays upright.
            SpawnProceduralMesh(parent, name, worldBase, faceDir, mesh, mat);
        }

        void SpawnMeshConeRoof(Transform parent, string name, Vector3 worldBase, float radius, float height, Vector3 faceDir, Material mat)
        {
            Mesh mesh = DungeonEntranceMeshBuilder.CreateConicalRoofMesh(radius, height);
            SpawnProceduralMesh(parent, name, worldBase, faceDir, mesh, mat);
        }

        void SpawnMeshArch(Transform parent, string name, Vector3 worldSpringerCenter, float innerRadius, float outerRadius, float depth, Vector3 faceDir, Material mat)
        {
            Mesh mesh = DungeonEntranceMeshBuilder.CreateCurvedArchMesh(innerRadius, outerRadius, depth);
            SpawnProceduralMesh(parent, name, worldSpringerCenter, faceDir, mesh, mat);
        }

        void SpawnMeshPitchedRoof(Transform parent, string name, Vector3 worldEavesCenter, float width, float height, float depth, Vector3 faceDir, Material mat)
        {
            Mesh mesh = DungeonEntranceMeshBuilder.CreatePitchedRoofMesh(width, height, depth);
            SpawnProceduralMesh(parent, name, worldEavesCenter, faceDir, mesh, mat);
        }

        void SpawnMeshRock(Transform parent, string name, Vector3 worldCenter, Vector3 radii, int seed, Vector3 faceDir, Material mat)
        {
            Mesh mesh = DungeonEntranceMeshBuilder.CreateFacetedRockMesh(radii, seed);
            SpawnProceduralMesh(parent, name, worldCenter, faceDir, mesh, mat);
        }

        /// <summary>
        /// Spawns a collider-free procedural mesh part. Meshes are tracked for CleanupDressing disposal.
        /// </summary>
        void SpawnProceduralMesh(Transform parent, string name, Vector3 worldPos, Vector3 faceDir, Mesh mesh, Material mat)
        {
            if (parent == null || mesh == null)
            {
                if (mesh != null)
                    Object.Destroy(mesh);
                return;
            }

            generatedMeshes.Add(mesh);

            var go = new GameObject(name);
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = parent.InverseTransformPoint(worldPos);

            faceDir.y = 0f;
            if (faceDir.sqrMagnitude < 0.0001f)
                faceDir = Vector3.forward;
            faceDir.Normalize();
            // Keep Y-up for towers/rocks/roofs; yaw only to face the door normal.
            go.transform.rotation = Quaternion.LookRotation(faceDir, Vector3.up);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (mat != null)
            {
                mr.sharedMaterial = mat;
                mr.enabled = true;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            // CRITICAL: no MeshCollider — decorative only; never block the dungeon door corridor.
            go.SetActive(true);
        }

        /// <summary>
        /// Parent is activeDressingRoot under the location transform. Convert world door-yard
        /// coordinates to localPosition so we never double-apply locationTransform.
        /// </summary>
        static void PlaceDressingPartWorld(Transform part, Transform parent, Vector3 worldCenter, Vector3 faceDir)
        {
            if (part == null || parent == null)
                return;
            part.localPosition = parent.InverseTransformPoint(worldCenter);
            faceDir.y = 0f;
            if (faceDir.sqrMagnitude > 0.0001f)
                part.rotation = Quaternion.LookRotation(faceDir.normalized, Vector3.up);
        }

        static GameObject CreateDressingPart(Transform parent, PrimitiveType type, string name, Vector3 localScale, Material mat)
        {
            if (parent == null)
                return null;

            // Negative scale flips triangle winding in Unity and inverts backface culling.
            // Entrance dressing must never mirror via scale — use absolute extents only.
            localScale = new Vector3(Mathf.Abs(localScale.x), Mathf.Abs(localScale.y), Mathf.Abs(localScale.z));

            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            // Match location layer so exterior culling / cameras see the dressing.
            part.layer = parent.gameObject.layer;
            // worldPositionStays=false: start at parent origin in local space; callers set localPosition.
            part.transform.SetParent(parent, false);
            part.transform.localPosition = Vector3.zero;
            part.transform.localScale = localScale;
            part.transform.localRotation = Quaternion.identity;
            part.SetActive(true);

            Collider col = part.GetComponent<Collider>();
            if (col != null)
                Object.Destroy(col);

            Renderer rend = part.GetComponent<Renderer>();
            if (rend != null && mat != null)
            {
                rend.sharedMaterial = mat;
                rend.enabled = true;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }
            return part;
        }

        void EnsureEntranceMaterials()
        {
            if (stonePixelTex == null)
                stonePixelTex = CreatePixelStoneTexture(64);
            if (ironPixelTex == null)
                ironPixelTex = CreatePixelIronTexture(64);

            // Exterior buildings use MaterialReader.CreateDefaultMaterial() → Daggerfall/Default.
            // That shader ships in Assets/Shaders and is never stripped on Android. Do NOT use
            // Shader.Find("Unlit/Texture") / "Standard" — they are absent from AlwaysIncludedShaders.
            if (brazierStoneMat == null)
            {
                brazierStoneMat = CreateEntranceMaterial(stonePixelTex, Color.white);
                if (brazierStoneMat != null)
                    brazierStoneMat.mainTextureScale = new Vector2(2f, 3f);
            }

            if (brazierIronMat == null)
            {
                brazierIronMat = CreateEntranceMaterial(ironPixelTex, Color.white);
                if (brazierIronMat != null)
                    brazierIronMat.mainTextureScale = new Vector2(2f, 2f);
            }

            if (bannerMat == null)
                bannerMat = CreateEntranceMaterial(ironPixelTex, new Color(0.22f, 0.05f, 0.06f));

            if (brazierEmberMat == null)
                brazierEmberMat = CreateEntranceMaterial(null, new Color(1f, 0.44f, 0.08f));
            if (brazierColdEmberMat == null)
                brazierColdEmberMat = CreateEntranceMaterial(null, new Color(0.45f, 0.95f, 1f));
        }

        /// <summary>
        /// Same material path as every exterior RMB building (Daggerfall/Default + Point filter).
        /// </summary>
        static Material CreateEntranceMaterial(Texture2D tex, Color tint)
        {
            Material mat = null;
            try
            {
                mat = MaterialReader.CreateDefaultMaterial();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("TownRegionalDressing: CreateDefaultMaterial failed — " + ex.Message);
            }

            if (mat == null)
            {
                Shader fallback = Shader.Find(MaterialReader._DaggerfallDefaultShaderName);
                if (fallback == null)
                    fallback = Shader.Find("Sprites/Default");
                if (fallback == null)
                {
                    Debug.LogWarning("TownRegionalDressing: Daggerfall/Default unavailable — entrance meshes will not render.");
                    return null;
                }
                mat = new Material(fallback);
            }

            if (tex != null)
            {
                tex.filterMode = FilterMode.Point;
                mat.mainTexture = tex;
                if (mat.HasProperty("_MainTex"))
                    mat.SetTexture("_MainTex", tex);
                if (mat.mainTexture != null)
                    mat.mainTexture.filterMode = FilterMode.Point;
            }

            mat.color = tint;
            if (mat.HasProperty("_Color"))
                mat.SetColor("_Color", tint);
            return mat;
        }

        void EnsureDungeonTorch(ref Light torch, string name, Vector3 worldPos, Color color)
        {
            if (torch == null)
            {
                var go = new GameObject(name);
                go.transform.SetParent(activeDressingRoot != null ? activeDressingRoot.transform : transform, false);
                torch = go.AddComponent<Light>();
                torch.type = LightType.Point;
                torch.shadows = LightShadows.None;
            }
            // Force pixel lights so Android Forward rendering doesn't drop firelight to vertex.
            torch.renderMode = LightRenderMode.ForcePixel;
            torch.range = 16f;
            torch.intensity = BrazierLightIntensity;
            torch.color = color;
            torch.transform.position = worldPos;
            torch.enabled = true;
        }

        void EnsureBrazierEmbers(ref ParticleSystem embers, string name, Vector3 worldPos, EntranceFireStyle fireStyle)
        {
            if (activeDressingRoot == null)
                return;

            EnsureSoftParticleMaterial();
            if (mistMat == null)
                return;

            if (embers == null)
            {
                var go = new GameObject(name);
                go.transform.SetParent(activeDressingRoot.transform, false);
                embers = go.AddComponent<ParticleSystem>();
                var rend = go.GetComponent<ParticleSystemRenderer>();
                if (rend != null)
                {
                    rend.sharedMaterial = mistMat;
                    rend.renderMode = ParticleSystemRenderMode.Billboard;
                    rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                }

                var main = embers.main;
                main.loop = true;
                main.playOnAwake = true;
                main.maxParticles = 36;
                main.startLifetime = 0.85f;
                main.startSize = 0.48f;
                main.startSpeed = 0.85f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.gravityModifier = -0.15f;

                var emission = embers.emission;
                emission.rateOverTime = 22f;

                var shape = embers.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 12f;
                shape.radius = 0.12f;

                var sizeOverLifetime = embers.sizeOverLifetime;
                sizeOverLifetime.enabled = true;
                sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.15f));
            }

            {
                var main = embers.main;
                Color c0, c1, c2;
                Color start;
                FireStyleEmberColors(fireStyle, out start, out c0, out c1, out c2);
                main.startColor = start;

                var colorOverLifetime = embers.colorOverLifetime;
                colorOverLifetime.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[]
                    {
                        new GradientColorKey(c0, 0f),
                        new GradientColorKey(c1, 0.45f),
                        new GradientColorKey(c2, 1f),
                    },
                    new[]
                    {
                        new GradientAlphaKey(1f, 0f),
                        new GradientAlphaKey(0.85f, 0.35f),
                        new GradientAlphaKey(0f, 1f),
                    });
                colorOverLifetime.color = grad;
            }

            embers.transform.position = worldPos;
            if (!embers.isPlaying)
                embers.Play(true);
        }

        static void FireStyleEmberColors(EntranceFireStyle style,
            out Color start, out Color c0, out Color c1, out Color c2)
        {
            switch (style)
            {
                case EntranceFireStyle.ColdBlue:
                    start = new Color(0.55f, 0.95f, 1f, 0.92f);
                    c0 = new Color(0.85f, 1f, 1f);
                    c1 = new Color(0.25f, 0.75f, 0.95f);
                    c2 = new Color(0.05f, 0.2f, 0.35f);
                    break;
                case EntranceFireStyle.ForestEmerald:
                    start = new Color(0.55f, 1f, 0.45f, 0.92f);
                    c0 = new Color(0.85f, 1f, 0.55f);
                    c1 = new Color(0.25f, 0.85f, 0.35f);
                    c2 = new Color(0.05f, 0.25f, 0.08f);
                    break;
                case EntranceFireStyle.ArcaneViolet:
                    start = new Color(0.75f, 0.45f, 1f, 0.95f);
                    c0 = new Color(0.9f, 0.75f, 1f);
                    c1 = new Color(0.45f, 0.2f, 0.95f);
                    c2 = new Color(0.12f, 0.02f, 0.28f);
                    break;
                default:
                    start = new Color(1f, 0.65f, 0.18f, 0.95f);
                    c0 = new Color(1f, 0.95f, 0.45f);
                    c1 = new Color(1f, 0.55f, 0.12f);
                    c2 = new Color(0.35f, 0.10f, 0.02f);
                    break;
            }
        }

        void EnsureDungeonMist(Vector3 localPos, bool thick = false)
        {
            if (activeDressingRoot == null)
                return;

            EnsureSoftParticleMaterial();
            if (mistMat == null)
                return;

            if (dungeonMist == null)
            {
                var go = new GameObject("DungeonEntranceMist");
                go.transform.SetParent(activeDressingRoot.transform, false);
                dungeonMist = go.AddComponent<ParticleSystem>();
                var rend = go.GetComponent<ParticleSystemRenderer>();
                if (rend != null)
                {
                    rend.sharedMaterial = mistMat;
                    rend.renderMode = ParticleSystemRenderMode.Billboard;
                    rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                }
                var main = dungeonMist.main;
                main.loop = true;
                main.playOnAwake = true;
                main.startLifetime = 7f;
                main.startSpeed = 0.08f;
                // Cool slate tint reads against white winter snow and dark summer ground.
                main.startColor = new Color(0.28f, 0.34f, 0.42f, 0.42f);
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var shape = dungeonMist.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(7f, 1.4f, 7f);
            }

            {
                var main = dungeonMist.main;
                main.maxParticles = thick ? 48 : 28;
                main.startSize = thick ? 2.4f : 1.8f;
                var emission = dungeonMist.emission;
                emission.rateOverTime = thick ? 9f : 5f;
                if (thick)
                    main.startColor = new Color(0.24f, 0.30f, 0.38f, 0.55f);
                else
                    main.startColor = new Color(0.28f, 0.34f, 0.42f, 0.42f);
            }

            dungeonMist.transform.localPosition = localPos;
            if (!dungeonMist.isPlaying)
                dungeonMist.Play(true);
        }

        static Texture2D CreatePixelStoneTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Repeat;
            const int brickW = 8;
            const int brickH = 4;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int row = y / brickH;
                    int xOff = (row % 2 == 0) ? 0 : brickW / 2;
                    int bx = (x + xOff) % brickW;
                    int by = y % brickH;
                    bool mortar = bx == 0 || by == 0;

                    float n = ((x * 37 + y * 17) & 7) / 7f; // subtle dither
                    Color c;
                    if (mortar)
                    {
                        c = new Color(0.12f + n * 0.04f, 0.11f + n * 0.03f, 0.10f + n * 0.03f);
                    }
                    else
                    {
                        // Dark weathered stone with soot / moss variance
                        float moss = ((x * 13 + y * 29) & 15) == 0 ? 0.04f : 0f;
                        float soot = ((x + y * 3) & 11) == 0 ? -0.05f : 0f;
                        float baseTone = 0.22f + n * 0.08f + soot;
                        c = new Color(baseTone * 0.95f, baseTone * 0.92f + moss, baseTone * 0.88f + moss * 0.5f);
                    }
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D CreatePixelIronTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Repeat;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float n = ((x * 41 + y * 19) & 7) / 7f;
                    bool rivet = (x % 8 == 3 || x % 8 == 4) && (y % 8 == 3 || y % 8 == 4);
                    bool seam = x % 16 == 0 || y % 16 == 0;
                    float tone = 0.10f + n * 0.06f;
                    if (seam) tone *= 0.7f;
                    if (rivet) tone = 0.28f + n * 0.05f;
                    tex.SetPixel(x, y, new Color(tone, tone * 0.98f, tone * 1.05f));
                }
            }
            tex.Apply(false, true);
            return tex;
        }

        void EnsureSoftParticleMaterial()
        {
            if (softCircle == null)
                softCircle = CreateSoftCircle(48);
            if (mistMat != null)
                return;

            // Prefer shaders always present in Android IL2CPP builds (see GraphicsSettings
            // m_AlwaysIncludedShaders). Particles/Standard Unlit is stripped otherwise.
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
                shader = Shader.Find("UI/Default");
            if (shader == null)
                shader = Shader.Find("Unlit/Transparent");
            if (shader == null)
            {
                Debug.LogWarning("TownRegionalDressing: no soft particle shader available.");
                return;
            }

            mistMat = new Material(shader);
            mistMat.mainTexture = softCircle;
            if (mistMat.HasProperty("_Color"))
                mistMat.SetColor("_Color", Color.white);
            if (mistMat.HasProperty("_TintColor"))
                mistMat.SetColor("_TintColor", new Color(1f, 1f, 1f, 0.5f));
        }

        void PickSettlementProp(System.Random rng, bool desert, bool mountain, bool swamp, bool wealthy, int natureArchive, out int archive, out int record)
        {
            archive = natureArchive;
            if (desert || mountain)
            {
                record = NatureRockRecords[rng.Next(0, NatureRockRecords.Length)];
                if (rng.NextDouble() < 0.35)
                    record = NatureShrubRecords[rng.Next(0, NatureShrubRecords.Length)];
            }
            else if (swamp)
            {
                record = NatureTreeRecords[rng.Next(0, NatureTreeRecords.Length)];
                if (rng.NextDouble() < 0.3)
                    record = NatureShrubRecords[rng.Next(0, NatureShrubRecords.Length)];
            }
            else if (wealthy)
            {
                double roll = rng.NextDouble();
                if (roll < 0.55)
                    record = NatureTreeRecords[rng.Next(0, NatureTreeRecords.Length)];
                else if (roll < 0.85)
                    record = NatureShrubRecords[rng.Next(0, NatureShrubRecords.Length)];
                else
                {
                    archive = TextureReader.LightsTextureArchive;
                    record = LightBrazierRecords[rng.Next(0, LightBrazierRecords.Length)];
                }
            }
            else
            {
                record = rng.NextDouble() < 0.6
                    ? NatureShrubRecords[rng.Next(0, NatureShrubRecords.Length)]
                    : NatureTreeRecords[rng.Next(0, NatureTreeRecords.Length)];
            }
        }

        GameObject SpawnFlat(int archive, int record, Vector3 localPos, Transform locationTransform, float groundRefY = float.NaN)
        {
            if (activeDressingRoot == null || locationTransform == null)
                return null;
            try
            {
                // Snap to terrain. When groundRefY is supplied (dungeon entrances), stay in the
                // doorway height band so fortress roofs/walls are never chosen.
                Vector3 world = locationTransform.TransformPoint(localPos);
                if (!float.IsNaN(groundRefY))
                    world = GroundWorldPosNear(world, groundRefY);
                else
                    world = GroundWorldPos(world);
                localPos = locationTransform.InverseTransformPoint(world);

                GameObject go = GameObjectHelper.CreateDaggerfallBillboardGameObject(archive, record, activeDressingRoot.transform);
                if (go == null)
                    return null;
                go.transform.localPosition = localPos;
                var billboard = go.GetComponent<DaggerfallBillboard>();
                if (billboard != null)
                    billboard.AlignToBase();

                // No collider blocking — ensure any collider is trigger or removed for safety
                var col = go.GetComponent<Collider>();
                if (col != null)
                    col.enabled = false;

                return go;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("TownRegionalDressing: failed to spawn flat " + archive + "/" + record + " — " + ex.Message);
                return null;
            }
        }

        /// <summary>
        /// Raycast down onto terrain/collision so props sit flush on the surface.
        /// Prefer GroundWorldPosNear near tall dungeon keeps — a high cast hits roofs.
        /// </summary>
        static Vector3 GroundWorldPos(Vector3 worldPos)
        {
            RaycastHit hit;
            Vector3 origin = new Vector3(worldPos.x, worldPos.y + 60f, worldPos.z);
            if (Physics.Raycast(origin, Vector3.down, out hit, 200f))
                return hit.point;
            return worldPos;
        }

        /// <summary>
        /// Ground near a reference doorway height. Casts from refY + 3.5f and picks the
        /// lowest hit within [refY - 5, refY + 1.0] (true yard ground — not keep ledges).
        /// Falls back to door-height Y so pylons never sink underground at Privateer's Hold.
        /// </summary>
        static Vector3 GroundWorldPosNear(Vector3 worldPos, float refY)
        {
            Vector3 origin = new Vector3(worldPos.x, refY + 3.5f, worldPos.z);
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 12f);
            // Prefer lowest valid hit so keep walls/ledges above the yard aren't chosen.
            float bestY = float.PositiveInfinity;
            Vector3 bestPoint = new Vector3(worldPos.x, refY, worldPos.z);
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                float y = hits[i].point.y;
                if (y < refY - 5f || y > refY + 1.0f)
                    continue;
                if (y < bestY)
                {
                    bestY = y;
                    bestPoint = hits[i].point;
                    found = true;
                }
            }

            if (found)
                return bestPoint;

            RaycastHit hit;
            if (Physics.Raycast(origin, Vector3.down, out hit, 12f)
                && hit.point.y >= refY - 5f
                && hit.point.y <= refY + 1.0f)
            {
                return hit.point;
            }

            // No collider under the yard sample — pin to door height (never sink / float away).
            return new Vector3(worldPos.x, refY, worldPos.z);
        }

        /// <summary>
        /// Lowest ground-level dungeon entrance — same heuristic as VisualShowcase / StreamingWorld.
        /// Prefer DaggerfallLocation.StaticDoorCollections (exact collection Visual Showcase uses),
        /// then fall back to GetComponentsInChildren including inactive.
        /// </summary>
        static bool FindDungeonEntranceDoor(Transform locationTransform, out Vector3 worldPos, out Vector3 worldNormal)
        {
            worldPos = Vector3.zero;
            worldNormal = Vector3.forward;
            if (locationTransform == null)
                return false;

            DaggerfallStaticDoors[] doors = null;
            DaggerfallLocation dfLoc = locationTransform.GetComponent<DaggerfallLocation>();
            if (dfLoc != null)
                doors = dfLoc.StaticDoorCollections;
            if (doors == null || doors.Length == 0)
                doors = locationTransform.GetComponentsInChildren<DaggerfallStaticDoors>(true);

            int foundIndex = -1;
            float lowestHeight = float.MaxValue;
            DaggerfallStaticDoors foundCollection = null;
            if (doors != null)
            {
                for (int s = 0; s < doors.Length; s++)
                {
                    DaggerfallStaticDoors collection = doors[s];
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
                            foundIndex = i;
                        }
                    }
                }
            }

            if (foundCollection == null || foundIndex < 0)
                return false;

            worldPos = foundCollection.GetDoorPosition(foundIndex);
            worldNormal = foundCollection.GetDoorNormal(foundIndex);
            return true;
        }

        static List<Vector3> CollectDoorPositions(Transform locationTransform)
        {
            var list = new List<Vector3>(32);
            if (locationTransform == null)
                return list;

            DaggerfallStaticDoors[] doors = locationTransform.GetComponentsInChildren<DaggerfallStaticDoors>(true);
            for (int i = 0; i < doors.Length; i++)
            {
                if (doors[i] == null || doors[i].Doors == null)
                    continue;
                for (int d = 0; d < doors[i].Doors.Length; d++)
                {
                    // Instance GetDoorPosition returns true world space (static overload needs owner* set).
                    Vector3 world = doors[i].GetDoorPosition(d);
                    list.Add(locationTransform.InverseTransformPoint(world));
                }
            }
            return list;
        }

        static bool IsNearDoor(Vector3 localPos, List<Vector3> doors, float radius)
        {
            float r2 = radius * radius;
            for (int i = 0; i < doors.Count; i++)
            {
                Vector3 d = doors[i] - localPos;
                d.y = 0f;
                if (d.sqrMagnitude < r2)
                    return true;
            }
            return false;
        }

        static bool IsDungeonExterior(DFRegion.LocationTypes type)
        {
            return type == DFRegion.LocationTypes.DungeonKeep ||
                   type == DFRegion.LocationTypes.DungeonRuin ||
                   type == DFRegion.LocationTypes.DungeonLabyrinth;
        }

        static bool IsSettlement(DFRegion.LocationTypes type)
        {
            switch (type)
            {
                case DFRegion.LocationTypes.TownCity:
                case DFRegion.LocationTypes.TownHamlet:
                case DFRegion.LocationTypes.TownVillage:
                case DFRegion.LocationTypes.HomeFarms:
                case DFRegion.LocationTypes.HomeWealthy:
                case DFRegion.LocationTypes.HomePoor:
                case DFRegion.LocationTypes.ReligionTemple:
                case DFRegion.LocationTypes.ReligionCult:
                case DFRegion.LocationTypes.Tavern:
                    return true;
                default:
                    return false;
            }
        }

        Vector3 GetDressedAnchorWorldPos()
        {
            if (hasDressedAnchor && activeDressingRoot != null && activeDressingRoot.transform.parent != null)
                return activeDressingRoot.transform.parent.TransformPoint(dressedAnchorLocalPos);
            if (activeDressingRoot != null)
                return activeDressingRoot.transform.position;
            return Vector3.zero;
        }

        void CleanupDressing()
        {
            if (activeDressingRoot != null)
            {
                Destroy(activeDressingRoot);
                activeDressingRoot = null;
            }
            hasDressedAnchor = false;
            dressedAnchorLocalPos = Vector3.zero;
            dungeonMist = null;
            brazierEmbersLeft = null;
            brazierEmbersRight = null;
            dungeonTorchLeft = null;
            dungeonTorchRight = null;

            // Dispose procedural meshes so they never leak across location re-dresses.
            for (int i = 0; i < generatedMeshes.Count; i++)
            {
                if (generatedMeshes[i] != null)
                    Destroy(generatedMeshes[i]);
            }
            generatedMeshes.Clear();

            // Drop MaterialReader references (do not Destroy — reader owns the cache).
            matCastle = matCityWalls = matRuins = matCrypt = matMines = matRoofs = matDoors = matSnowCap = null;
        }

        static Texture2D CreateSoftCircle(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    a *= a;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply(false, true);
            return tex;
        }
    }
}
