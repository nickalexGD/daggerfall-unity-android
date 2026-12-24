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
        Texture2D softCircle;
        Texture2D stonePixelTex;
        Texture2D ironPixelTex;
        const float BrazierLightIntensity = 2.8f;
        const float MinArchClearance = 4.6f;
        const float MinLateralClear = 3.4f;

        public enum EntranceArchetype
        {
            FortressBastion,
            AncientBarrow,
            RuinedCitadel,
            CursedMaw,
        }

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
            if (softCircle != null) Destroy(softCircle);
            if (stonePixelTex != null) Destroy(stonePixelTex);
            if (ironPixelTex != null) Destroy(ironPixelTex);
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
                case EntranceArchetype.FortressBastion: return "Fortress Bastion";
                case EntranceArchetype.AncientBarrow: return "Ancient Barrow";
                case EntranceArchetype.RuinedCitadel: return "Ruined Citadel";
                default: return "Cursed Maw";
            }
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
                || (location.HasDungeon && !TownTopographyController.IsTerraceEligible(type))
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
            else if (TownTopographyController.IsTerraceEligible(type))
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
            EntranceArchetype archetype = PickEntranceArchetype(location);
            lastDressResult = GetArchetypeDisplayName(archetype);
            Transform parent = activeDressingRoot.transform;

            switch (archetype)
            {
                case EntranceArchetype.FortressBastion:
                    BuildFortressBastion(doorPos, doorNormal, right, doorRefY, rng, parent);
                    break;
                case EntranceArchetype.AncientBarrow:
                    BuildAncientBarrow(doorPos, doorNormal, right, doorRefY, rng, parent);
                    break;
                case EntranceArchetype.RuinedCitadel:
                    BuildRuinedCitadel(doorPos, doorNormal, right, doorRefY, rng, parent);
                    break;
                default:
                    BuildCursedMaw(doorPos, doorNormal, right, doorRefY, rng, parent);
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

        static EntranceArchetype PickEntranceArchetype(DFLocation location)
        {
            DFRegion.LocationTypes locType = location.MapTableData.LocationType;
            DFRegion.DungeonTypes dungType = location.MapTableData.DungeonType;
            int mapId = location.MapTableData.MapId;

            // Exterior shell location types take priority (Privateer's Hold = DungeonKeep).
            if (locType == DFRegion.LocationTypes.DungeonKeep)
                return EntranceArchetype.FortressBastion;
            if (locType == DFRegion.LocationTypes.Graveyard || locType == DFRegion.LocationTypes.Coven)
                return EntranceArchetype.AncientBarrow;
            if (locType == DFRegion.LocationTypes.DungeonRuin)
                return EntranceArchetype.RuinedCitadel;
            if (locType == DFRegion.LocationTypes.DungeonLabyrinth)
                return EntranceArchetype.CursedMaw;

            switch (dungType)
            {
                case DFRegion.DungeonTypes.OrcStronghold:
                case DFRegion.DungeonTypes.BarbarianStronghold:
                case DFRegion.DungeonTypes.HumanStronghold:
                case DFRegion.DungeonTypes.DesecratedTemple:
                    return EntranceArchetype.FortressBastion;

                case DFRegion.DungeonTypes.Crypt:
                case DFRegion.DungeonTypes.Cemetery:
                case DFRegion.DungeonTypes.VampireHaunt:
                case DFRegion.DungeonTypes.Coven:
                    return EntranceArchetype.AncientBarrow;

                case DFRegion.DungeonTypes.RuinedCastle:
                case DFRegion.DungeonTypes.DragonsDen:
                case DFRegion.DungeonTypes.GiantStronghold:
                case DFRegion.DungeonTypes.HarpyNest:
                    return EntranceArchetype.RuinedCitadel;

                case DFRegion.DungeonTypes.NaturalCave:
                case DFRegion.DungeonTypes.Mine:
                case DFRegion.DungeonTypes.SpiderNest:
                case DFRegion.DungeonTypes.ScorpionNest:
                case DFRegion.DungeonTypes.VolcanicCaves:
                case DFRegion.DungeonTypes.Laboratory:
                    return EntranceArchetype.CursedMaw;

                default:
                    // Prison / NoDungeon / unknown — mapId pick so every dungeon feels distinct.
                    return (EntranceArchetype)(Mathf.Abs(mapId) % 4);
            }
        }

        void BuildFortressBastion(Vector3 doorPos, Vector3 doorNormal, Vector3 right, float doorRefY, System.Random rng, Transform parent)
        {
            float pylonH = 5.8f;
            float pylonW = 1.6f;
            float pylonD = 1.45f;
            float along = 3.6f;
            float lateral = 3.7f;

            Vector3 leftBase = GroundWorldPosNear(doorPos + doorNormal * along - right * lateral, doorRefY);
            Vector3 rightBase = GroundWorldPosNear(doorPos + doorNormal * along + right * lateral, doorRefY);

            SpawnStoneBlock(parent, "GatePylonL", leftBase + Vector3.up * (pylonH * 0.5f), new Vector3(pylonW, pylonH, pylonD), doorNormal);
            SpawnStoneBlock(parent, "GatePylonR", rightBase + Vector3.up * (pylonH * 0.5f), new Vector3(pylonW, pylonH, pylonD), doorNormal);

            // Stepped caps + battlement merlons
            SpawnStoneBlock(parent, "PylonCapL", leftBase + Vector3.up * (pylonH + 0.22f), new Vector3(pylonW + 0.25f, 0.44f, pylonD + 0.2f), doorNormal);
            SpawnStoneBlock(parent, "PylonCapR", rightBase + Vector3.up * (pylonH + 0.22f), new Vector3(pylonW + 0.25f, 0.44f, pylonD + 0.2f), doorNormal);
            for (int m = 0; m < 3; m++)
            {
                float mx = (m - 1) * 0.48f;
                SpawnStoneBlock(parent, "MerlonL" + m,
                    leftBase + Vector3.up * (pylonH + 0.55f) + right * mx,
                    new Vector3(0.32f, 0.38f, 0.38f), doorNormal);
                SpawnStoneBlock(parent, "MerlonR" + m,
                    rightBase + Vector3.up * (pylonH + 0.55f) + right * mx,
                    new Vector3(0.32f, 0.38f, 0.38f), doorNormal);
            }

            // Overhead lintel arch — underside clears doorway by >= 4.6m
            float lintelBottom = MinArchClearance;
            float lintelH = 0.85f;
            float lintelSpan = lateral * 2f + pylonW;
            Vector3 lintelCenter = GroundWorldPosNear(doorPos + doorNormal * along, doorRefY)
                + Vector3.up * (lintelBottom + lintelH * 0.5f);
            SpawnStoneBlock(parent, "GateLintel", lintelCenter, new Vector3(lintelSpan, lintelH, 1.1f), doorNormal);

            // Dark iron portcullis teeth along lintel underside
            int teeth = 7;
            for (int t = 0; t < teeth; t++)
            {
                float u = (t / (float)(teeth - 1)) * 2f - 1f;
                Vector3 toothPos = lintelCenter - Vector3.up * (lintelH * 0.5f + 0.35f) + right * (u * (lintelSpan * 0.38f));
                SpawnIronBlock(parent, "Portcullis" + t, toothPos, new Vector3(0.12f, 0.7f, 0.12f), doorNormal);
            }

            // Iron-mounted banners on pylon fronts
            SpawnBanner(parent, "BannerL", leftBase + doorNormal * (pylonD * 0.55f) + Vector3.up * 3.2f, doorNormal, -1f);
            SpawnBanner(parent, "BannerR", rightBase + doorNormal * (pylonD * 0.55f) + Vector3.up * 3.2f, doorNormal, 1f);

            PlaceTwinBraziers(doorPos, doorNormal, right, doorRefY, parent,
                forward: 5.4f, lateralOff: 3.6f, brazierHeight: 2.0f,
                warmFire: true, mistAlong: 3.4f, mistThick: false);
        }

        void BuildAncientBarrow(Vector3 doorPos, Vector3 doorNormal, Vector3 right, float doorRefY, System.Random rng, Transform parent)
        {
            float[] laterals = { 3.8f, 5.8f };
            for (int i = 0; i < laterals.Length; i++)
            {
                float hL = 4.5f + (float)rng.NextDouble() * 2.0f;
                float hR = 4.5f + (float)rng.NextDouble() * 2.0f;
                float along = 3.2f + i * 0.9f;
                float lean = 6f + (float)rng.NextDouble() * 8f;

                Vector3 leftBase = GroundWorldPosNear(doorPos + doorNormal * along - right * laterals[i], doorRefY);
                Vector3 rightBase = GroundWorldPosNear(doorPos + doorNormal * along + right * laterals[i], doorRefY);

                SpawnLeaningStone(parent, "MegalithL" + i, leftBase, new Vector3(1.15f, hL, 0.85f), doorNormal, lean, inwardRight: true);
                SpawnLeaningStone(parent, "MegalithR" + i, rightBase, new Vector3(1.15f, hR, 0.85f), doorNormal, lean, inwardRight: false);
            }

            float dolmenBottom = MinArchClearance;
            float dolmenH = 0.95f;
            Vector3 dolmenCenter = GroundWorldPosNear(doorPos + doorNormal * 3.4f, doorRefY)
                + Vector3.up * (dolmenBottom + dolmenH * 0.5f);
            SpawnStoneBlock(parent, "DolmenCapstone", dolmenCenter, new Vector3(8.2f, dolmenH, 1.6f), doorNormal);

            PlaceTwinBraziers(doorPos, doorNormal, right, doorRefY, parent,
                forward: 5.0f, lateralOff: 3.5f, brazierHeight: 1.85f,
                warmFire: false, mistAlong: 3.0f, mistThick: true);
        }

        void BuildRuinedCitadel(Vector3 doorPos, Vector3 doorNormal, Vector3 right, float doorRefY, System.Random rng, Transform parent)
        {
            float[] alongs = { 4.2f, 8.5f };
            float lateral = 3.9f;
            for (int i = 0; i < alongs.Length; i++)
            {
                float hL = 4.5f + (float)rng.NextDouble() * 2.3f;
                float hR = 4.5f + (float)rng.NextDouble() * 2.3f;
                // Uneven fractured tops via slightly different heights
                Vector3 leftBase = GroundWorldPosNear(doorPos + doorNormal * alongs[i] - right * lateral, doorRefY);
                Vector3 rightBase = GroundWorldPosNear(doorPos + doorNormal * alongs[i] + right * lateral, doorRefY);
                SpawnStoneBlock(parent, "ColumnL" + i, leftBase + Vector3.up * (hL * 0.5f), new Vector3(1.05f, hL, 1.05f), doorNormal);
                SpawnStoneBlock(parent, "ColumnR" + i, rightBase + Vector3.up * (hR * 0.5f), new Vector3(1.05f, hR, 1.05f), doorNormal);
                // Fractured cap chunks
                SpawnStoneBlock(parent, "ColCapL" + i,
                    leftBase + Vector3.up * (hL + 0.2f) + right * ((float)rng.NextDouble() - 0.5f) * 0.3f,
                    new Vector3(1.2f, 0.35f + (float)rng.NextDouble() * 0.25f, 1.1f), doorNormal);
                SpawnStoneBlock(parent, "ColCapR" + i,
                    rightBase + Vector3.up * (hR + 0.2f) + right * ((float)rng.NextDouble() - 0.5f) * 0.3f,
                    new Vector3(1.2f, 0.35f + (float)rng.NextDouble() * 0.25f, 1.1f), doorNormal);
            }

            // Cracked architrave across inner pair — >= 5.0m clearance
            float archBottom = 5.0f;
            Vector3 archCenter = GroundWorldPosNear(doorPos + doorNormal * 4.2f, doorRefY)
                + Vector3.up * (archBottom + 0.45f);
            SpawnStoneBlock(parent, "Architrave", archCenter, new Vector3(lateral * 2f + 1.2f, 0.9f, 1.15f), doorNormal);

            // Scattered outer rubble
            for (int r = 0; r < 5; r++)
            {
                float side = (r % 2 == 0) ? -1f : 1f;
                float a = 6.5f + (float)rng.NextDouble() * 4f;
                float lat = 5.2f + (float)rng.NextDouble() * 2.5f;
                Vector3 rubble = GroundWorldPosNear(doorPos + doorNormal * a + right * (side * lat), doorRefY);
                float rh = 0.35f + (float)rng.NextDouble() * 0.7f;
                SpawnStoneBlock(parent, "Rubble" + r, rubble + Vector3.up * (rh * 0.5f),
                    new Vector3(0.5f + (float)rng.NextDouble() * 0.7f, rh, 0.45f + (float)rng.NextDouble() * 0.6f), doorNormal);
            }

            PlaceTwinBraziers(doorPos, doorNormal, right, doorRefY, parent,
                forward: 5.2f, lateralOff: 3.6f, brazierHeight: 1.95f,
                warmFire: true, mistAlong: 3.3f, mistThick: false);
        }

        void BuildCursedMaw(Vector3 doorPos, Vector3 doorNormal, Vector3 right, float doorRefY, System.Random rng, Transform parent)
        {
            float[] laterals = { 3.5f, 5.2f };
            for (int i = 0; i < laterals.Length; i++)
            {
                float hL = 4.5f + (float)rng.NextDouble() * 1.7f;
                float hR = 4.5f + (float)rng.NextDouble() * 1.7f;
                float along = 3.0f + i * 1.1f;
                float lean = 12f + (float)rng.NextDouble() * 10f;

                Vector3 leftBase = GroundWorldPosNear(doorPos + doorNormal * along - right * laterals[i], doorRefY);
                Vector3 rightBase = GroundWorldPosNear(doorPos + doorNormal * along + right * laterals[i], doorRefY);

                SpawnLeaningStone(parent, "SpireL" + i, leftBase, new Vector3(1.35f, hL, 1.1f), doorNormal, lean, inwardRight: true);
                SpawnLeaningStone(parent, "SpireR" + i, rightBase, new Vector3(1.35f, hR, 1.1f), doorNormal, lean, inwardRight: false);
            }

            // Heavy dark timber/iron crossbeam — >= 4.5m clearance
            float beamBottom = 4.5f;
            Vector3 beamCenter = GroundWorldPosNear(doorPos + doorNormal * 3.2f, doorRefY)
                + Vector3.up * (beamBottom + 0.28f);
            SpawnIronBlock(parent, "MawCrossbeam", beamCenter, new Vector3(7.4f, 0.55f, 0.7f), doorNormal);
            // Timber cladding strips
            SpawnStoneBlock(parent, "MawTimber", beamCenter + doorNormal * 0.15f,
                new Vector3(7.2f, 0.35f, 0.45f), doorNormal);

            PlaceTwinBraziers(doorPos, doorNormal, right, doorRefY, parent,
                forward: 5.0f, lateralOff: 3.5f, brazierHeight: 1.9f,
                warmFire: true, mistAlong: 3.0f, mistThick: false);
        }

        void PlaceTwinBraziers(
            Vector3 doorPos, Vector3 doorNormal, Vector3 right, float doorRefY, Transform parent,
            float forward, float lateralOff, float brazierHeight,
            bool warmFire, float mistAlong, bool mistThick)
        {
            lateralOff = Mathf.Max(lateralOff, MinLateralClear);
            Vector3 leftWorld = GroundWorldPosNear(doorPos + doorNormal * forward - right * lateralOff, doorRefY);
            Vector3 rightWorld = GroundWorldPosNear(doorPos + doorNormal * forward + right * lateralOff, doorRefY);

            GameObject leftBrazier = SpawnStandingBrazier(leftWorld, parent, brazierHeight, warmFire);
            GameObject rightBrazier = SpawnStandingBrazier(rightWorld, parent, brazierHeight, warmFire);
            if (leftBrazier != null) leftWorld = leftBrazier.transform.position;
            if (rightBrazier != null) rightWorld = rightBrazier.transform.position;

            float lightY = brazierHeight + 0.2f;
            float emberY = brazierHeight - 0.2f;
            Color lightColor = warmFire
                ? new Color(1f, 0.55f, 0.22f)
                : new Color(0.35f, 0.85f, 0.95f);
            EnsureDungeonTorch(ref dungeonTorchLeft, "DungeonEntranceTorchL", leftWorld + Vector3.up * lightY, lightColor);
            EnsureDungeonTorch(ref dungeonTorchRight, "DungeonEntranceTorchR", rightWorld + Vector3.up * lightY, lightColor);
            EnsureBrazierEmbers(ref brazierEmbersLeft, "DungeonEntranceEmbersL", leftWorld + Vector3.up * emberY, warmFire);
            EnsureBrazierEmbers(ref brazierEmbersRight, "DungeonEntranceEmbersR", rightWorld + Vector3.up * emberY, warmFire);

            Vector3 mistWorld = GroundWorldPosNear(doorPos + doorNormal * mistAlong, doorRefY);
            mistWorld.y += mistThick ? 0.55f : 0.45f;
            if (activeDressingRoot != null)
                EnsureDungeonMist(activeDressingRoot.transform.InverseTransformPoint(mistWorld), mistThick);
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

        void SpawnStoneBlock(Transform parent, string name, Vector3 worldCenter, Vector3 size, Vector3 faceDir)
        {
            EnsureEntranceMaterials();
            var go = CreateDressingPart(parent, PrimitiveType.Cube, name, size, brazierStoneMat);
            if (go == null) return;
            PlaceDressingPartWorld(go.transform, parent, worldCenter, faceDir);
        }

        void SpawnIronBlock(Transform parent, string name, Vector3 worldCenter, Vector3 size, Vector3 faceDir)
        {
            EnsureEntranceMaterials();
            var go = CreateDressingPart(parent, PrimitiveType.Cube, name, size, brazierIronMat);
            if (go == null) return;
            PlaceDressingPartWorld(go.transform, parent, worldCenter, faceDir);
        }

        void SpawnLeaningStone(Transform parent, string name, Vector3 basePos, Vector3 size, Vector3 faceDir, float leanDeg, bool inwardRight)
        {
            EnsureEntranceMaterials();
            var go = CreateDressingPart(parent, PrimitiveType.Cube, name, size, brazierStoneMat);
            if (go == null) return;

            faceDir.y = 0f;
            if (faceDir.sqrMagnitude < 0.0001f)
                faceDir = Vector3.forward;
            faceDir.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, faceDir).normalized;
            // Lean inward over the doorway mouth
            float sign = inwardRight ? 1f : -1f;
            Quaternion lean = Quaternion.AngleAxis(sign * leanDeg, faceDir);
            Vector3 worldCenter = basePos + lean * (Vector3.up * (size.y * 0.5f)) + right * (sign * -0.15f);
            // localPosition via InverseTransformPoint — avoids double-applying parent transform.
            go.transform.localPosition = parent.InverseTransformPoint(worldCenter);
            go.transform.rotation = lean * Quaternion.LookRotation(faceDir, Vector3.up);
        }

        void SpawnBanner(Transform parent, string name, Vector3 worldPos, Vector3 faceDir, float sideSign)
        {
            EnsureEntranceMaterials();
            var go = CreateDressingPart(parent, PrimitiveType.Cube, name,
                new Vector3(0.08f, 1.6f, 0.85f), bannerMat != null ? bannerMat : brazierIronMat);
            if (go == null) return;
            faceDir.y = 0f;
            if (faceDir.sqrMagnitude < 0.0001f)
                faceDir = Vector3.forward;
            Vector3 hang = worldPos + faceDir.normalized * 0.05f;
            go.transform.localPosition = parent.InverseTransformPoint(hang);
            go.transform.rotation = Quaternion.LookRotation(faceDir.normalized, Vector3.up);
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

        void EnsureBrazierEmbers(ref ParticleSystem embers, string name, Vector3 worldPos, bool warmFire = true)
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
                main.startColor = warmFire
                    ? new Color(1f, 0.65f, 0.18f, 0.95f)
                    : new Color(0.55f, 0.95f, 1f, 0.92f);

                var colorOverLifetime = embers.colorOverLifetime;
                colorOverLifetime.enabled = true;
                var grad = new Gradient();
                if (warmFire)
                {
                    grad.SetKeys(
                        new[]
                        {
                            new GradientColorKey(new Color(1f, 0.95f, 0.45f), 0f),
                            new GradientColorKey(new Color(1f, 0.55f, 0.12f), 0.45f),
                            new GradientColorKey(new Color(0.35f, 0.10f, 0.02f), 1f),
                        },
                        new[]
                        {
                            new GradientAlphaKey(1f, 0f),
                            new GradientAlphaKey(0.85f, 0.35f),
                            new GradientAlphaKey(0f, 1f),
                        });
                }
                else
                {
                    grad.SetKeys(
                        new[]
                        {
                            new GradientColorKey(new Color(0.85f, 1f, 1f), 0f),
                            new GradientColorKey(new Color(0.25f, 0.75f, 0.95f), 0.45f),
                            new GradientColorKey(new Color(0.05f, 0.2f, 0.35f), 1f),
                        },
                        new[]
                        {
                            new GradientAlphaKey(1f, 0f),
                            new GradientAlphaKey(0.8f, 0.4f),
                            new GradientAlphaKey(0f, 1f),
                        });
                }
                colorOverLifetime.color = grad;
            }

            embers.transform.position = worldPos;
            if (!embers.isPlaying)
                embers.Play(true);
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
