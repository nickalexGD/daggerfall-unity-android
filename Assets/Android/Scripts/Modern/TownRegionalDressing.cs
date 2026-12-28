// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections;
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
        const float LazyDressRetryMaxInterval = 4f;
        const int LazyDressMaxAttemptsPerLocation = 4;

        readonly HashSet<int> dressedMapIds = new HashSet<int>();
        GameObject activeDressingRoot;
        /// <summary>Location GameObject currently holding a valid dressed root (instance identity).</summary>
        GameObject dressedLocationObject;
        float lazyDressRetryInterval = LazyDressRetryInterval;
        int lazyDressAttempts;
        int lazyDressAttemptMapId = int.MinValue;
        /// <summary>Spreads settlement prop spawns across frames to avoid town-arrival hitch.</summary>
        Coroutine settlementDressCoroutine;
        int settlementDressGeneration;
        static readonly RaycastHit[] groundHitsBuffer = new RaycastHit[32];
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
        float dungeonTorchBaseIntensity = 0.65f;
        float torchFlickerPhase;
        float lazyDressTimer;
        string lastDressResult;
        Material mistMat;
        Material brazierIronMat;
        Material brazierStoneMat;
        Material brazierEmberMat;
        Material brazierColdEmberMat;
        Material brazierVioletEmberMat;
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
        readonly List<Material> generatedMats = new List<Material>(16);
        Texture2D softCircle;
        Texture2D stonePixelTex;
        Texture2D ironPixelTex;
        const float BrazierLightIntensity = 0.65f;
        const float BrazierLightRange = 5.5f;
        const float MinLateralClear = 4.5f;
        /// <summary>Doorway keep-clear half-width (lateral −1.1..+1.1). Nothing solid may enter.</summary>
        const float DoorCorridorHalfWidth = 1.1f;
        /// <summary>Cached world AABB of vanilla exterior meshes (excludes terrain + dressing root).</summary>
        Bounds vanillaExteriorBounds;
        bool hasVanillaExteriorBounds;
        /// <summary>Push direction for resolving prop ↔ vanilla exterior overlaps (door right axis).</summary>
        Vector3 dressingPushRight = Vector3.right;
        /// <summary>World-space meters per UV repeat for walls / rocks / enclosures.</summary>
        const float UvWalls = 2.2f;
        /// <summary>World-space meters per UV repeat for pillars, arches, and trim.</summary>
        const float UvTrim = 1.4f;
        /// <summary>World-space meters per UV repeat for timber framing.</summary>
        const float UvTimber = 1.5f;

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
            // Pre-warm procedural textures/materials so the first dungeon approach never
            // stalls the main thread on SetPixel/Apply.
            PrewarmEntranceAssets();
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
            if (brazierVioletEmberMat != null) Destroy(brazierVioletEmberMat);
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
            ResetLazyDressBackoff();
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
            // Cap retries with exponential backoff so a missing door never hitch-stutters at 0.5s forever.
            if (DaggerfallUnity.Settings != null && DaggerfallUnity.Settings.EnableTownRegionalDressing
                && GameManager.Instance != null
                && GameManager.Instance.PlayerEnterExit != null
                && !GameManager.Instance.PlayerEnterExit.IsPlayerInside
                && GameManager.Instance.StreamingWorld != null
                && GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject != null)
            {
                DaggerfallLocation current = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
                int mapId = current.Summary.MapID;
                bool rootValid = activeDressingRoot != null
                    && activeDressingRoot.transform.childCount > 0
                    && activeDressingRoot.activeInHierarchy
                    && activeDressingRoot.transform.parent == current.transform;

                if (rootValid)
                {
                    dressedLocationObject = current.gameObject;
                    ResetLazyDressBackoff();
                }
                else
                {
                    if (lazyDressAttemptMapId != mapId)
                    {
                        lazyDressAttemptMapId = mapId;
                        lazyDressAttempts = 0;
                        lazyDressRetryInterval = LazyDressRetryInterval;
                        lazyDressTimer = 0f;
                    }

                    if (lazyDressAttempts < LazyDressMaxAttemptsPerLocation)
                    {
                        lazyDressTimer += Time.unscaledDeltaTime;
                        if (lazyDressTimer >= lazyDressRetryInterval)
                        {
                            lazyDressTimer = 0f;
                            lazyDressAttempts++;
                            lazyDressRetryInterval = Mathf.Min(
                                lazyDressRetryInterval * 2f, LazyDressRetryMaxInterval);
                            dressedMapIds.Remove(mapId);
                            TryDressLocation(current.Summary.LegacyLocation, current.transform, force: true);
                        }
                    }
                }
            }
            else
            {
                ResetLazyDressBackoff();
            }

            if (dungeonTorchLeft == null && dungeonTorchRight == null)
                return;

            torchFlickerPhase += Time.unscaledDeltaTime;
            float flicker = 1f + 0.12f * Mathf.Sin(torchFlickerPhase * 7.3f)
                + 0.08f * Mathf.Sin(torchFlickerPhase * 13.1f + 1.7f);
            if (dungeonTorchLeft != null && dungeonTorchLeft.enabled)
                dungeonTorchLeft.intensity = dungeonTorchBaseIntensity * flicker;
            if (dungeonTorchRight != null && dungeonTorchRight.enabled)
                dungeonTorchRight.intensity = dungeonTorchBaseIntensity * (1f + 0.12f * Mathf.Sin(torchFlickerPhase * 7.3f + 0.9f)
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

            int mapId = dfLoc.Summary.MapID;
            // Skip rebuild when this map is already dressed under the same live location object.
            bool alreadyDressed = dressedMapIds.Contains(mapId)
                && activeDressingRoot != null
                && activeDressingRoot.activeInHierarchy
                && activeDressingRoot.transform.childCount > 0
                && activeDressingRoot.transform.parent == locationObject.transform
                && dressedLocationObject == locationObject;
            if (alreadyDressed)
                return;

            // Location GameObject was replaced or never dressed — rebuild under the new root
            TryDressLocation(dfLoc.Summary.LegacyLocation, locationObject.transform, force: true);
        }

        void TryDressLocation(DFLocation location, Transform locationTransform = null, bool force = false)
        {
            if (!location.Loaded)
                return;

            int mapId = location.MapTableData.MapId;
            if (!force
                && dressedMapIds.Contains(mapId)
                && activeDressingRoot != null
                && activeDressingRoot.activeInHierarchy
                && activeDressingRoot.transform.childCount > 0
                && (locationTransform == null || activeDressingRoot.transform.parent == locationTransform))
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
            {
                dressedMapIds.Add(mapId);
                dressedLocationObject = locationTransform != null ? locationTransform.gameObject : null;
                ResetLazyDressBackoff();
            }
            else
            {
                CleanupDressing();
            }
        }

        void ResetLazyDressBackoff()
        {
            lazyDressTimer = 0f;
            lazyDressRetryInterval = LazyDressRetryInterval;
            lazyDressAttempts = 0;
            lazyDressAttemptMapId = int.MinValue;
        }

        void PrewarmEntranceAssets()
        {
            try
            {
                EnsureEntranceMaterials();
                EnsureSoftParticleMaterial();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("TownRegionalDressing: PrewarmEntranceAssets — " + ex.Message);
            }
        }

        struct PendingSettlementProp
        {
            public int Archive;
            public int Record;
            public Vector3 LocalPos;
        }

        void DressSettlement(DFLocation location, Transform locationTransform)
        {
            // Cancel any in-flight staggered spawn from a previous town arrival.
            StopSettlementDressCoroutine();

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

            var pending = new List<PendingSettlementProp>(propBudget + 16);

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
                pending.Add(new PendingSettlementProp { Archive = archive, Record = record, LocalPos = localPos });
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
                    {
                        pending.Add(new PendingSettlementProp
                        {
                            Archive = TextureReader.LightsTextureArchive,
                            Record = LightBrazierRecords[rng.Next(0, LightBrazierRecords.Length)],
                            LocalPos = lp
                        });
                    }
                    else
                    {
                        pending.Add(new PendingSettlementProp { Archive = 200, Record = rec, LocalPos = lp });
                    }
                }
            }

            if (pending.Count == 0)
                return;

            // Spawn a small first batch synchronously so TryDressLocation sees children and
            // locks the mapId; remaining props stream in over subsequent frames.
            const int firstBatch = 4;
            int spawned = 0;
            for (int i = 0; i < pending.Count && spawned < firstBatch; i++)
            {
                PendingSettlementProp p = pending[i];
                SpawnFlat(p.Archive, p.Record, p.LocalPos, locationTransform);
                spawned++;
            }

            if (spawned >= pending.Count)
                return;

            var remainder = pending.GetRange(spawned, pending.Count - spawned);
            int generation = ++settlementDressGeneration;
            Transform capturedTransform = locationTransform;
            settlementDressCoroutine = StartCoroutine(DressSettlementSpread(remainder, capturedTransform, generation));
        }

        IEnumerator DressSettlementSpread(List<PendingSettlementProp> props, Transform locationTransform, int generation)
        {
            const int perFrame = 4;
            int index = 0;
            while (index < props.Count)
            {
                // Abort if a newer dress started, root was cleaned up, or location changed.
                if (generation != settlementDressGeneration
                    || activeDressingRoot == null
                    || locationTransform == null
                    || activeDressingRoot.transform.parent != locationTransform)
                {
                    settlementDressCoroutine = null;
                    yield break;
                }

                int batchEnd = Mathf.Min(index + perFrame, props.Count);
                for (int i = index; i < batchEnd; i++)
                {
                    if (activeDressingRoot == null)
                    {
                        settlementDressCoroutine = null;
                        yield break;
                    }
                    PendingSettlementProp p = props[i];
                    SpawnFlat(p.Archive, p.Record, p.LocalPos, locationTransform);
                }
                index = batchEnd;
                yield return null;
            }

            settlementDressCoroutine = null;
        }

        void StopSettlementDressCoroutine()
        {
            settlementDressGeneration++;
            if (settlementDressCoroutine != null)
            {
                StopCoroutine(settlementDressCoroutine);
                settlementDressCoroutine = null;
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
            dressingPushRight = right;
            float doorRefY = doorPos.y;
            float groundY = ResolveEntranceGroundY(doorPos, doorRefY);

            // Cache vanilla exterior mesh bounds so Watchtower/walls/rocks never clip through
            // wide tree/grove exteriors (e.g. The Gathering of Evelyna).
            CacheVanillaExteriorBounds(locationTransform);

            EnsureEntranceMaterials();
            LoadClimateEntranceMaterials(location);
            EntranceArchetype archetype = ResolveQuestEntranceArchetype(location);
            lastDressResult = GetArchetypeDisplayName(archetype);
            Transform parent = activeDressingRoot.transform;

            switch (archetype)
            {
                case EntranceArchetype.FortressGatehouse:
                    BuildFortressGatehouse(doorPos, doorNormal, right, doorRefY, groundY, rng, parent);
                    break;
                case EntranceArchetype.RockyCaveMouth:
                    BuildRockyCaveMouth(doorPos, doorNormal, right, doorRefY, groundY, rng, parent);
                    break;
                case EntranceArchetype.CryptSanctum:
                    BuildCryptSanctum(doorPos, doorNormal, right, doorRefY, groundY, rng, parent);
                    break;
                case EntranceArchetype.AncientForestShrine:
                    BuildAncientForestShrine(doorPos, doorNormal, right, doorRefY, groundY, rng, parent, location, locationTransform);
                    break;
                case EntranceArchetype.TimberMineShaft:
                    BuildTimberMineShaft(doorPos, doorNormal, right, doorRefY, groundY, rng, parent);
                    break;
                case EntranceArchetype.SunkenBarrowMound:
                    BuildSunkenBarrowMound(doorPos, doorNormal, right, doorRefY, groundY, rng, parent);
                    break;
                case EntranceArchetype.ArcaneSanctum:
                    BuildArcaneSanctum(doorPos, doorNormal, right, doorRefY, groundY, rng, parent);
                    break;
                default:
                    BuildRuinedBastion(doorPos, doorNormal, right, doorRefY, groundY, rng, parent);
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
        /// True yard ground under the door. Never treats door mid-height as ground —
        /// that previously spawned floating slabs and underground arches.
        /// </summary>
        static float ResolveEntranceGroundY(Vector3 doorPos, float doorRefY)
        {
            Vector3 sample = GroundWorldPosNear(doorPos, doorRefY);
            float groundY = sample.y;
            // Door centre sits ~0.97–1.12m above the mound base; reject door-height pins.
            if (groundY > doorRefY - 0.45f)
                groundY = doorRefY - 0.97f;
            return groundY;
        }

        /// <summary>
        /// Twin square flanking towers + overhead lintel outside the vanilla mound wings.
        /// No keep enclosure — that previously clipped through the mound/door.
        /// </summary>
        void BuildFortressGatehouse(Vector3 doorPos, Vector3 doorNormal, Vector3 right,
            float doorRefY, float groundY, System.Random rng, Transform parent)
        {
            Material wallMat = FirstMat(matCastle, matCityWalls, matRuins, matFallback, brazierStoneMat);
            Material roofMat = FirstMat(matRoofs, matCastle, matFallback, brazierStoneMat);

            const float towerW = 1.6f;
            const float towerH = 5.2f;
            const float towerLat = 4.6f;
            const float towerAlong = 3.2f;

            // Square flanking towers outside mound wings (lateral ±4.6, along +3.2).
            SpawnMeshBox(parent, "TowerL",
                DoorFramePos(doorPos, doorNormal, right, along: towerAlong, lateral: -towerLat, y: groundY + towerH * 0.5f),
                new Vector3(towerW, towerH, towerW), doorNormal, wallMat, UvWalls);
            SpawnMeshBox(parent, "TowerR",
                DoorFramePos(doorPos, doorNormal, right, along: towerAlong, lateral: towerLat, y: groundY + towerH * 0.5f),
                new Vector3(towerW, towerH, towerW), doorNormal, wallMat, UvWalls);

            // Cone caps — radius matches tower half-width so no underside overhang ring.
            float capR = towerW * 0.5f;
            SpawnMeshConeRoof(parent, "TowerCapL",
                DoorFramePos(doorPos, doorNormal, right, along: towerAlong, lateral: -towerLat, y: groundY + towerH),
                radius: capR, height: 1.6f, doorNormal, roofMat, UvTrim);
            SpawnMeshConeRoof(parent, "TowerCapR",
                DoorFramePos(doorPos, doorNormal, right, along: towerAlong, lateral: towerLat, y: groundY + towerH),
                radius: capR, height: 1.6f, doorNormal, roofMat, UvTrim);

            // Stone lintel spanning towers — underside at groundY + 2.9m (clears door + mound crest).
            const float lintelThick = 0.5f;
            const float lintelUnderside = 2.9f;
            float lintelSpan = towerLat * 2f - towerW + 0.2f;
            SpawnMeshBox(parent, "GateLintel",
                DoorFramePos(doorPos, doorNormal, right, along: towerAlong, lateral: 0f,
                    y: groundY + lintelUnderside + lintelThick * 0.5f),
                new Vector3(lintelSpan, lintelThick, 0.7f), doorNormal, wallMat, UvTrim);
            SpawnMeshBox(parent, "GateCornice",
                DoorFramePos(doorPos, doorNormal, right, along: towerAlong, lateral: 0f,
                    y: groundY + 3.25f),
                new Vector3(lintelSpan + 0.3f, 0.3f, 0.8f), doorNormal, wallMat, UvTrim);

            // Low flanking wing walls outside lateral ±4.2, height <= 1.2m.
            SpawnMeshBox(parent, "WingWallL",
                DoorFramePos(doorPos, doorNormal, right, along: 3.0f, lateral: -5.3f, y: groundY + 0.6f),
                new Vector3(1.4f, 1.2f, 0.55f), doorNormal, wallMat, UvWalls);
            SpawnMeshBox(parent, "WingWallR",
                DoorFramePos(doorPos, doorNormal, right, along: 3.0f, lateral: 5.3f, y: groundY + 0.6f),
                new Vector3(1.4f, 1.2f, 0.55f), doorNormal, wallMat, UvWalls);

            PlaceTwinBraziers(doorPos, doorNormal, right, doorRefY, groundY, parent,
                forward: 3.5f, lateralOff: 5.4f, brazierHeight: 1.4f,
                fireStyle: EntranceFireStyle.Warm, mistAlong: 3.6f, mistThick: false);
        }

        /// <summary>
        /// Rocky cliff backdrop behind the mound + timber framing outside the wings.
        /// </summary>
        void BuildRockyCaveMouth(Vector3 doorPos, Vector3 doorNormal, Vector3 right,
            float doorRefY, float groundY, System.Random rng, Transform parent)
        {
            Material rockMat = FirstMat(matRuins, matCastle, matFallback, brazierStoneMat);
            Material snowMat = FirstMat(matSnowCap, matRoofs, rockMat);
            Material timberMat = FirstMat(matDoors, brazierIronMat, matFallback);
            bool winter = IsWinterSeason();
            int seed = rng.Next();

            // Cliff backdrop strictly behind along −4.5 (centre −6.6, radii capped).
            // Faceted rocks flatten at center.y − 0.35 — seat the center below groundY so nothing floats.
            SpawnMeshRock(parent, "CliffHill",
                DoorFramePos(doorPos, doorNormal, right, along: -6.6f, lateral: 0f, y: groundY - 0.55f),
                new Vector3(5.0f, 3.5f, 2.0f), seed, doorNormal, rockMat, UvWalls);

            if (winter)
            {
                // Same −2.15m delta as CliffHill (was +4.2, now +2.05) so the cap stays on the crest.
                SpawnMeshRock(parent, "SnowCap",
                    DoorFramePos(doorPos, doorNormal, right, along: -6.6f, lateral: 0f, y: groundY + 2.05f),
                    new Vector3(2.4f, 1.0f, 1.2f), seed ^ 0xABC, doorNormal, snowMat, UvWalls);
            }

            // Side buttress rocks outside lateral ±4.2, never into keep-clear.
            SpawnMeshRock(parent, "ButtressL",
                DoorFramePos(doorPos, doorNormal, right, along: -1.5f, lateral: -5.0f, y: groundY - 0.10f),
                new Vector3(1.5f, 1.8f, 1.3f), seed + 17, doorNormal, rockMat, UvWalls);
            SpawnMeshRock(parent, "ButtressR",
                DoorFramePos(doorPos, doorNormal, right, along: -1.5f, lateral: 5.0f, y: groundY - 0.10f),
                new Vector3(1.5f, 1.7f, 1.3f), seed + 31, doorNormal, rockMat, UvWalls);

            // Timber framing posts outside mound wings.
            const float postH = 3.1f;
            SpawnMeshBox(parent, "TimberPostL",
                DoorFramePos(doorPos, doorNormal, right, along: 3.2f, lateral: -3.9f, y: groundY + postH * 0.5f),
                new Vector3(0.32f, postH, 0.32f), doorNormal, timberMat, UvTimber);
            SpawnMeshBox(parent, "TimberPostR",
                DoorFramePos(doorPos, doorNormal, right, along: 3.2f, lateral: 3.9f, y: groundY + postH * 0.5f),
                new Vector3(0.32f, postH, 0.32f), doorNormal, timberMat, UvTimber);
            // Overhead beam — underside at groundY + 2.9m.
            const float beamThick = 0.32f;
            SpawnMeshBox(parent, "TimberBeam",
                DoorFramePos(doorPos, doorNormal, right, along: 3.2f, lateral: 0f, y: groundY + 2.9f + beamThick * 0.5f),
                new Vector3(8.0f, beamThick, 0.32f), doorNormal, timberMat, UvTimber);

            PlaceTwinBraziers(doorPos, doorNormal, right, doorRefY, groundY, parent,
                forward: 3.5f, lateralOff: 4.8f, brazierHeight: 1.4f,
                fireStyle: EntranceFireStyle.Warm, mistAlong: 3.6f, mistThick: false);
        }

        /// <summary>
        /// Rear crypt mass behind the mound + front pilasters/pediment outside the wings.
        /// </summary>
        void BuildCryptSanctum(Vector3 doorPos, Vector3 doorNormal, Vector3 right,
            float doorRefY, float groundY, System.Random rng, Transform parent)
        {
            // Keep exterior masonry/roof textures + 1.4–2.2m UV scale, tinted frosted slate-blue.
            Material stoneMat = CreateTintedEntranceMaterial(
                FirstMat(matRuins, matCastle, matCityWalls, matFallback, brazierStoneMat),
                new Color(0.66f, 0.76f, 0.90f));
            Material roofMat = CreateTintedEntranceMaterial(
                FirstMat(matRuins, matCastle, matRoofs, matFallback, brazierStoneMat),
                new Color(0.48f, 0.62f, 0.80f));
            Material iceTrimMat = CreateTintedEntranceMaterial(
                FirstMat(matSnowCap, matRoofs, stoneMat, brazierStoneMat),
                new Color(0.82f, 0.90f, 0.98f));

            // Split rear crypt blocks — front faces strictly behind along −4.6.
            const float massH = 3.2f;
            const float massDepth = 2.4f;
            float massAlong = -4.6f - massDepth * 0.5f; // front face at −4.6
            SpawnMeshBox(parent, "MausoleumL",
                DoorFramePos(doorPos, doorNormal, right, along: massAlong, lateral: -2.4f, y: groundY + massH * 0.5f),
                new Vector3(3.2f, massH, massDepth), doorNormal, stoneMat, UvWalls);
            SpawnMeshBox(parent, "MausoleumR",
                DoorFramePos(doorPos, doorNormal, right, along: massAlong, lateral: 2.4f, y: groundY + massH * 0.5f),
                new Vector3(3.2f, massH, massDepth), doorNormal, stoneMat, UvWalls);

            // Pitched roof over rear mass only — front eaves behind along −4.4.
            float roofAlong = -4.6f - massDepth * 0.5f;
            float roofDepth = massDepth + 0.3f;
            SpawnMeshPitchedRoof(parent, "MausoleumRoof",
                DoorFramePos(doorPos, doorNormal, right, along: roofAlong, lateral: 0f, y: groundY + massH),
                width: 8.2f, height: 1.6f, depth: roofDepth, doorNormal, roofMat, UvTrim);

            // Pale-ice ridge cap along the pitched roof crest.
            SpawnMeshBox(parent, "IceRidgeCap",
                DoorFramePos(doorPos, doorNormal, right, along: roofAlong, lateral: 0f, y: groundY + massH + 1.55f),
                new Vector3(1.2f, 0.18f, roofDepth * 0.85f), doorNormal, iceTrimMat, UvTrim);

            // Front pilasters outside mound wings.
            const float pilasterH = 3.0f;
            SpawnMeshBox(parent, "PilasterL",
                DoorFramePos(doorPos, doorNormal, right, along: 3.2f, lateral: -3.9f, y: groundY + pilasterH * 0.5f),
                new Vector3(0.45f, pilasterH, 0.5f), doorNormal, stoneMat, UvTrim);
            SpawnMeshBox(parent, "PilasterR",
                DoorFramePos(doorPos, doorNormal, right, along: 3.2f, lateral: 3.9f, y: groundY + pilasterH * 0.5f),
                new Vector3(0.45f, pilasterH, 0.5f), doorNormal, stoneMat, UvTrim);

            // Subtle pale-ice trim caps on the pilasters.
            SpawnMeshBox(parent, "IceCapL",
                DoorFramePos(doorPos, doorNormal, right, along: 3.2f, lateral: -3.9f, y: groundY + pilasterH + 0.08f),
                new Vector3(0.52f, 0.14f, 0.56f), doorNormal, iceTrimMat, UvTrim);
            SpawnMeshBox(parent, "IceCapR",
                DoorFramePos(doorPos, doorNormal, right, along: 3.2f, lateral: 3.9f, y: groundY + pilasterH + 0.08f),
                new Vector3(0.52f, 0.14f, 0.56f), doorNormal, iceTrimMat, UvTrim);

            // Stone pediment / lintel — underside at groundY + 2.8m+.
            const float pedimentThick = 0.4f;
            SpawnMeshBox(parent, "CryptLintel",
                DoorFramePos(doorPos, doorNormal, right, along: 3.2f, lateral: 0f,
                    y: groundY + 2.8f + pedimentThick * 0.5f),
                new Vector3(8.0f, pedimentThick, 0.55f), doorNormal, stoneMat, UvTrim);
            SpawnMeshBox(parent, "CryptPediment",
                DoorFramePos(doorPos, doorNormal, right, along: 3.2f, lateral: 0f, y: groundY + 3.25f),
                new Vector3(3.2f, 0.55f, 0.5f), doorNormal, stoneMat, UvTrim);

            // Optional flush threshold well outside the door (along +3.4+), never midair.
            SpawnMeshBox(parent, "Threshold",
                DoorFramePos(doorPos, doorNormal, right, along: 3.5f, lateral: 0f, y: groundY + 0.03f),
                new Vector3(2.4f, 0.06f, 0.6f), doorNormal, stoneMat, UvWalls);

            PlaceTwinBraziers(doorPos, doorNormal, right, doorRefY, groundY, parent,
                forward: 3.6f, lateralOff: 4.8f, brazierHeight: 1.4f,
                fireStyle: EntranceFireStyle.ColdBlue, mistAlong: 3.5f, mistThick: true);
        }

        /// <summary>
        /// Watchtower outside the mound + weathered broken wall segments + high ruined arch.
        /// </summary>
        void BuildRuinedBastion(Vector3 doorPos, Vector3 doorNormal, Vector3 right,
            float doorRefY, float groundY, System.Random rng, Transform parent)
        {
            Material stoneMat = FirstMat(matRuins, matCastle, matCityWalls, matFallback, brazierStoneMat);
            Material rockMat = FirstMat(matRuins, matCastle, matFallback, brazierStoneMat);
            int seed = rng.Next();

            // Watchtower outside lateral −4.8.
            const float towerH = 5.6f;
            SpawnMeshCylinder(parent, "Watchtower",
                DoorFramePos(doorPos, doorNormal, right, along: -0.5f, lateral: -5.2f, y: groundY),
                bottomRadius: 1.15f, topRadius: 1.0f, height: towerH, doorNormal, stoneMat, UvTrim);

            for (int m = 0; m < 4; m++)
            {
                float ang = (m / 4f) * Mathf.PI * 2f + 0.4f;
                float lat = -5.2f + Mathf.Cos(ang) * 0.85f;
                float along = -0.5f + Mathf.Sin(ang) * 0.85f;
                SpawnMeshBox(parent, "TowerMerlon" + m,
                    DoorFramePos(doorPos, doorNormal, right, along: along, lateral: lat, y: groundY + towerH + 0.2f),
                    new Vector3(0.35f, 0.45f, 0.35f), doorNormal, stoneMat, UvTrim);
            }

            // 3–4 weathered broken wall segments — outside ±4.0, behind along 0, varied height/yaw.
            float[] segLat = { -4.4f, -5.1f, 4.3f, 5.0f };
            float[] segH = { 2.8f, 2.1f, 3.0f, 1.6f };
            float[] segAlong = { -0.8f, -1.6f, -0.4f, -1.2f };
            float[] segYaw = { -8f, 12f, 7f, -11f };
            for (int i = 0; i < segLat.Length; i++)
            {
                SpawnMeshBox(parent, "RuinSeg" + i,
                    DoorFramePos(doorPos, doorNormal, right, along: segAlong[i], lateral: segLat[i],
                        y: groundY + segH[i] * 0.5f),
                    new Vector3(1.3f, segH[i], 0.55f), doorNormal, stoneMat, UvWalls, segYaw[i]);
            }

            // Weathered stone piers under the arch — ends of RuinLintel/RuinArch rest solidly
            // on these with zero gap. Lateral ±3.9 keeps the doorway keep-clear fully open.
            const float pierTop = 2.75f;
            const float pierBottom = -0.35f;
            const float pierH = pierTop - pierBottom; // 3.1m
            SpawnMeshCylinder(parent, "RuinPierL",
                DoorFramePos(doorPos, doorNormal, right, along: 3.2f, lateral: -3.9f, y: groundY + pierBottom),
                bottomRadius: 0.52f, topRadius: 0.46f, height: pierH, doorNormal, stoneMat, UvTrim);
            SpawnMeshCylinder(parent, "RuinPierR",
                DoorFramePos(doorPos, doorNormal, right, along: 3.2f, lateral: 3.9f, y: groundY + pierBottom),
                bottomRadius: 0.52f, topRadius: 0.46f, height: pierH, doorNormal, stoneMat, UvTrim);

            // Overhead ruined arch / lintel — underside at groundY + 2.75m (seated on pier tops).
            const float archThick = 0.4f;
            SpawnMeshBox(parent, "RuinLintel",
                DoorFramePos(doorPos, doorNormal, right, along: 3.2f, lateral: 0f,
                    y: groundY + pierTop + archThick * 0.5f),
                new Vector3(8.2f, archThick, 0.6f), doorNormal, stoneMat, UvTrim);
            SpawnMeshArch(parent, "RuinArch",
                DoorFramePos(doorPos, doorNormal, right, along: 3.25f, lateral: 0f, y: groundY + pierTop),
                innerRadius: 1.5f, outerRadius: 2.0f, depth: 0.7f, doorNormal, stoneMat, UvTrim);

            // Fallen masonry chunks outside keep-clear / mound envelope.
            for (int r = 0; r < 4; r++)
            {
                float lat = (r % 2 == 0 ? -1f : 1f) * (4.4f + (float)rng.NextDouble() * 1.2f);
                float along = -0.5f - (float)rng.NextDouble() * 1.8f;
                float rs = 0.35f + (float)rng.NextDouble() * 0.4f;
                Vector3 ground = GroundWorldPosNear(doorPos + doorNormal * along + right * lat, doorRefY);
                ground.y = Mathf.Min(ground.y, groundY);
                SpawnMeshRock(parent, "FallenChunk" + r,
                    new Vector3(ground.x, groundY + rs * 0.2f, ground.z),
                    new Vector3(rs * 1.3f, rs * 0.8f, rs * 1.1f), seed + r * 13, doorNormal, rockMat, UvWalls);
            }

            PlaceTwinBraziers(doorPos, doorNormal, right, doorRefY, groundY, parent,
                forward: 3.5f, lateralOff: 5.0f, brazierHeight: 1.4f,
                fireStyle: EntranceFireStyle.Warm, mistAlong: 3.6f, mistThick: false);
        }

        /// <summary>
        /// Forest shrine — rear mass optional/behind mound, timber+stone frame, no floating steps.
        /// </summary>
        void BuildAncientForestShrine(Vector3 doorPos, Vector3 doorNormal, Vector3 right,
            float doorRefY, float groundY, System.Random rng, Transform parent,
            DFLocation location, Transform locationTransform)
        {
            Material stoneMat = FirstMat(matRuins, matCastle, matFallback, brazierStoneMat);
            Material timberMat = FirstMat(matDoors, brazierIronMat, matFallback);
            Material rockMat = FirstMat(matRuins, matCastle, matFallback, brazierStoneMat);
            int seed = rng.Next();

            // Optional rear shrine mass — front face behind along −4.6.
            const float massH = 2.6f;
            const float massDepth = 2.2f;
            float massAlong = -4.6f - massDepth * 0.5f;
            SpawnMeshBox(parent, "ShrineRear",
                DoorFramePos(doorPos, doorNormal, right, along: massAlong, lateral: 0f, y: groundY + massH * 0.5f),
                new Vector3(5.5f, massH, massDepth), doorNormal, stoneMat, UvWalls);

            // Stone/timber pillars at lateral ±3.9, along +3.2.
            const float pillarH = 3.2f;
            SpawnMeshBox(parent, "ShrinePillarL",
                DoorFramePos(doorPos, doorNormal, right, along: 3.2f, lateral: -3.9f, y: groundY + pillarH * 0.5f),
                new Vector3(0.4f, pillarH, 0.4f), doorNormal, timberMat, UvTimber);
            SpawnMeshBox(parent, "ShrinePillarR",
                DoorFramePos(doorPos, doorNormal, right, along: 3.2f, lateral: 3.9f, y: groundY + pillarH * 0.5f),
                new Vector3(0.4f, pillarH, 0.4f), doorNormal, timberMat, UvTimber);
            // Overhead beam — underside at groundY + 3.0m.
            const float beamThick = 0.3f;
            SpawnMeshBox(parent, "ShrineBeam",
                DoorFramePos(doorPos, doorNormal, right, along: 3.2f, lateral: 0f,
                    y: groundY + 3.0f + beamThick * 0.5f),
                new Vector3(8.0f, beamThick, 0.3f), doorNormal, timberMat, UvTimber);

            // Mossy boulders outside lateral ±4.2 — seated so flattened bottoms sit below groundY.
            SpawnMeshRock(parent, "ShrineRockL",
                DoorFramePos(doorPos, doorNormal, right, along: 0.5f, lateral: -4.6f, y: groundY - 0.10f),
                new Vector3(1.3f, 1.0f, 1.1f), seed, doorNormal, rockMat, UvWalls);
            SpawnMeshRock(parent, "ShrineRockR",
                DoorFramePos(doorPos, doorNormal, right, along: 0.6f, lateral: 4.7f, y: groundY - 0.10f),
                new Vector3(1.4f, 0.95f, 1.2f), seed ^ 0x3F, doorNormal, rockMat, UvWalls);

            ClimateNatureSets nature = ClimateSwaps.FromAPITextureSet(location.Climate.NatureSet);
            int natureArchive = ClimateSwaps.GetNatureArchive(nature,
                IsWinterSeason() ? ClimateSeason.Winter : ClimateSeason.Summer);
            float[] treeLat = { -5.2f, -6.0f, 5.2f, 6.0f };
            float[] treeAlong = { 2.4f, 3.8f, 2.4f, 3.8f };
            for (int t = 0; t < treeLat.Length; t++)
            {
                Vector3 world = GroundWorldPosNear(
                    doorPos + doorNormal * treeAlong[t] + right * treeLat[t], doorRefY);
                world.y = Mathf.Min(world.y, groundY + 0.05f);
                if (world.y > doorRefY - 0.45f)
                    world.y = groundY;
                Vector3 lp = locationTransform.InverseTransformPoint(world);
                int record = (t % 2 == 0)
                    ? NatureTreeRecords[rng.Next(0, NatureTreeRecords.Length)]
                    : NatureShrubRecords[rng.Next(0, NatureShrubRecords.Length)];
                SpawnFlat(natureArchive, record, lp, locationTransform, doorRefY);
            }

            PlaceTwinBraziers(doorPos, doorNormal, right, doorRefY, groundY, parent,
                forward: 3.6f, lateralOff: 4.9f, brazierHeight: 1.4f,
                fireStyle: EntranceFireStyle.ForestEmerald, mistAlong: 3.5f, mistThick: true);
        }

        /// <summary>
        /// Timber minehead — backdrop behind mound, posts/header/canopy clear of the door.
        /// </summary>
        void BuildTimberMineShaft(Vector3 doorPos, Vector3 doorNormal, Vector3 right,
            float doorRefY, float groundY, System.Random rng, Transform parent)
        {
            Material rockMat = FirstMat(matRuins, matCastle, matFallback, brazierStoneMat);
            Material timberMat = FirstMat(matDoors, matRoofs, brazierIronMat, matFallback);
            int seed = rng.Next();

            // Backdrop hill behind along −4.6 — center below groundY so the flat rock base beds in.
            SpawnMeshRock(parent, "MineHill",
                DoorFramePos(doorPos, doorNormal, right, along: -6.4f, lateral: 0f, y: groundY - 0.55f),
                new Vector3(4.5f, 2.6f, 2.0f), seed, doorNormal, rockMat, UvWalls);

            // Timber posts at lateral ±3.9, along +3.2.
            const float postH = 3.1f;
            SpawnMeshBox(parent, "MinePostL",
                DoorFramePos(doorPos, doorNormal, right, along: 3.2f, lateral: -3.9f, y: groundY + postH * 0.5f),
                new Vector3(0.32f, postH, 0.32f), doorNormal, timberMat, UvTimber);
            SpawnMeshBox(parent, "MinePostR",
                DoorFramePos(doorPos, doorNormal, right, along: 3.2f, lateral: 3.9f, y: groundY + postH * 0.5f),
                new Vector3(0.32f, postH, 0.32f), doorNormal, timberMat, UvTimber);

            // Header beam — underside at groundY + 2.9m.
            const float headerThick = 0.3f;
            SpawnMeshBox(parent, "MineHeader",
                DoorFramePos(doorPos, doorNormal, right, along: 3.2f, lateral: 0f,
                    y: groundY + 2.9f + headerThick * 0.5f),
                new Vector3(8.0f, headerThick, 0.3f), doorNormal, timberMat, UvTimber);

            // Canopy strictly behind posts (toward mound); eaves underside >= groundY + 2.9m.
            SpawnMeshPitchedRoof(parent, "MineCanopy",
                DoorFramePos(doorPos, doorNormal, right, along: 2.4f, lateral: 0f, y: groundY + 2.9f),
                width: 7.5f, height: 1.1f, depth: 1.4f, doorNormal, timberMat, UvTimber);

            // Timber stacks outside keep-clear.
            for (int s = 0; s < 3; s++)
            {
                float y = groundY + 0.2f + s * 0.28f;
                SpawnMeshBox(parent, "TimberStackL" + s,
                    DoorFramePos(doorPos, doorNormal, right, along: 3.6f, lateral: -5.0f, y: y),
                    new Vector3(1.0f, 0.22f, 0.22f), doorNormal, timberMat, UvTimber);
                SpawnMeshBox(parent, "TimberStackR" + s,
                    DoorFramePos(doorPos, doorNormal, right, along: 3.6f, lateral: 5.0f, y: y),
                    new Vector3(1.0f, 0.22f, 0.22f), doorNormal, timberMat, UvTimber);
            }

            SpawnMeshRock(parent, "OrePileL",
                DoorFramePos(doorPos, doorNormal, right, along: 2.0f, lateral: -5.0f, y: groundY + 0.4f),
                new Vector3(1.0f, 0.6f, 0.9f), seed + 11, doorNormal, rockMat, UvWalls);
            SpawnMeshRock(parent, "OrePileR",
                DoorFramePos(doorPos, doorNormal, right, along: 2.1f, lateral: 5.1f, y: groundY + 0.35f),
                new Vector3(1.05f, 0.55f, 0.95f), seed + 29, doorNormal, rockMat, UvWalls);

            PlaceTwinBraziers(doorPos, doorNormal, right, doorRefY, groundY, parent,
                forward: 3.6f, lateralOff: 4.9f, brazierHeight: 1.4f,
                fireStyle: EntranceFireStyle.Warm, mistAlong: 3.5f, mistThick: false);
        }

        /// <summary>
        /// Megalith portal framing outside the wings; optional rear barrow behind the mound.
        /// </summary>
        void BuildSunkenBarrowMound(Vector3 doorPos, Vector3 doorNormal, Vector3 right,
            float doorRefY, float groundY, System.Random rng, Transform parent)
        {
            Material earthMat = FirstMat(matRuins, matSnowCap, matFallback, brazierStoneMat);
            Material stoneMat = FirstMat(matRuins, matCastle, matFallback, brazierStoneMat);
            Material capMat = FirstMat(matSnowCap, matRoofs, earthMat);
            int seed = rng.Next();
            bool winter = IsWinterSeason();

            // Optional low backdrop behind the vanilla barrow (front behind −4.6).
            SpawnMeshRock(parent, "BarrowDome",
                DoorFramePos(doorPos, doorNormal, right, along: -7.0f, lateral: 0f, y: groundY + 0.9f),
                new Vector3(4.5f, 1.8f, 2.2f), seed, doorNormal, earthMat, UvWalls);
            if (winter)
            {
                SpawnMeshRock(parent, "BarrowSnowCap",
                    DoorFramePos(doorPos, doorNormal, right, along: -7.0f, lateral: 0f, y: groundY + 2.2f),
                    new Vector3(2.6f, 0.7f, 1.4f), seed ^ 0x91, doorNormal, capMat, UvWalls);
            }

            // Megalith standing jambs at ±3.9, along +3.1.
            const float jambH = 3.0f;
            SpawnMeshBox(parent, "MegalithJambL",
                DoorFramePos(doorPos, doorNormal, right, along: 3.1f, lateral: -3.9f, y: groundY + jambH * 0.5f),
                new Vector3(0.6f, jambH, 0.7f), doorNormal, stoneMat, UvTrim);
            SpawnMeshBox(parent, "MegalithJambR",
                DoorFramePos(doorPos, doorNormal, right, along: 3.1f, lateral: 3.9f, y: groundY + jambH * 0.5f),
                new Vector3(0.6f, jambH, 0.7f), doorNormal, stoneMat, UvTrim);

            // Heavy stone lintel — underside groundY + 2.8..3.2.
            const float lintelThick = 0.5f;
            SpawnMeshBox(parent, "MegalithLintel",
                DoorFramePos(doorPos, doorNormal, right, along: 3.1f, lateral: 0f,
                    y: groundY + 2.8f + lintelThick * 0.5f),
                new Vector3(8.0f, lintelThick, 0.8f), doorNormal, stoneMat, UvTrim);
            SpawnMeshBox(parent, "MegalithCornice",
                DoorFramePos(doorPos, doorNormal, right, along: 3.05f, lateral: 0f, y: groundY + 3.2f),
                new Vector3(8.3f, 0.3f, 0.9f), doorNormal, stoneMat, UvTrim);

            // Low retaining walls (<=1.0m) outside lateral ±4.0.
            float[] wallLat = { -4.5f, -5.3f, 4.5f, 5.3f };
            float[] wallH = { 1.0f, 0.75f, 1.0f, 0.75f };
            float[] wallAlong = { 1.5f, 2.2f, 1.5f, 2.2f };
            for (int i = 0; i < wallLat.Length; i++)
            {
                SpawnMeshBox(parent, "RetainWall" + i,
                    DoorFramePos(doorPos, doorNormal, right, along: wallAlong[i], lateral: wallLat[i],
                        y: groundY + wallH[i] * 0.5f),
                    new Vector3(1.1f, wallH[i], 0.5f), doorNormal, stoneMat, UvWalls);
            }

            PlaceTwinBraziers(doorPos, doorNormal, right, doorRefY, groundY, parent,
                forward: 3.5f, lateralOff: 4.9f, brazierHeight: 1.4f,
                fireStyle: EntranceFireStyle.ColdBlue, mistAlong: 3.5f, mistThick: true);
        }

        /// <summary>
        /// Arcane keep behind the mound + flanking spires/arch outside the wings. No plinth.
        /// </summary>
        void BuildArcaneSanctum(Vector3 doorPos, Vector3 doorNormal, Vector3 right,
            float doorRefY, float groundY, System.Random rng, Transform parent)
        {
            // Weathered dark-amethyst masonry + darker violet-slate roof (textures + UV scale preserved).
            Material stoneMat = CreateTintedEntranceMaterial(
                FirstMat(matCastle, matRuins, matCityWalls, matFallback, brazierStoneMat),
                new Color(0.52f, 0.42f, 0.66f));
            Material roofMat = CreateTintedEntranceMaterial(
                FirstMat(matRuins, matCastle, matRoofs, matFallback, brazierStoneMat),
                new Color(0.36f, 0.28f, 0.50f));
            Material crystalMat = CreateEntranceMaterial(null, new Color(0.72f, 0.48f, 1.0f));
            if (crystalMat != null)
                generatedMats.Add(crystalMat);

            // ArcaneKeep behind along −4.6 (centre −6.6, depth 2.6 → front ≈ −5.3, still clear of mound).
            const float keepH = 4.4f;
            const float keepDepth = 2.6f;
            const float keepAlong = -6.6f;
            SpawnMeshBox(parent, "ArcaneKeep",
                DoorFramePos(doorPos, doorNormal, right, along: keepAlong, lateral: 0f, y: groundY + keepH * 0.5f),
                new Vector3(5.5f, keepH, keepDepth), doorNormal, stoneMat, UvWalls);

            // Flanking spires at ±4.2, along +3.2 — cone radius <= top radius.
            BuildArcaneSpire(parent, doorPos, doorNormal, right, groundY, -4.2f, 3.2f, stoneMat, roofMat, crystalMat);
            BuildArcaneSpire(parent, doorPos, doorNormal, right, groundY, 4.2f, 3.2f, stoneMat, roofMat, crystalMat);

            // Overhead arch / lintel — underside at groundY + 2.75m.
            // Width 9.0 seats ends into the ±4.2 spires (half-width 4.5 embeds past the spire centers).
            const float lintelThick = 0.4f;
            SpawnMeshBox(parent, "ArcaneLintel",
                DoorFramePos(doorPos, doorNormal, right, along: 3.2f, lateral: 0f,
                    y: groundY + 2.75f + lintelThick * 0.5f),
                new Vector3(9.0f, lintelThick, 0.6f), doorNormal, stoneMat, UvTrim);
            SpawnMeshArch(parent, "ArcaneArch",
                DoorFramePos(doorPos, doorNormal, right, along: 3.25f, lateral: 0f, y: groundY + 2.75f),
                innerRadius: 1.45f, outerRadius: 1.95f, depth: 0.7f, doorNormal, stoneMat, UvTrim);

            PlaceTwinBraziers(doorPos, doorNormal, right, doorRefY, groundY, parent,
                forward: 3.6f, lateralOff: 5.0f, brazierHeight: 1.4f,
                fireStyle: EntranceFireStyle.ArcaneViolet, mistAlong: 3.5f, mistThick: true,
                intensityScale: 0.6f / BrazierLightIntensity);
        }

        void BuildArcaneSpire(Transform parent, Vector3 doorPos, Vector3 doorNormal, Vector3 right,
            float groundY, float lateral, float along, Material stoneMat, Material roofMat, Material crystalMat)
        {
            const float spireH = 5.4f;
            const float topR = 0.55f;
            const float capH = 1.8f;
            string side = lateral < 0 ? "L" : "R";
            SpawnMeshCylinder(parent, "ArcaneSpire" + side,
                DoorFramePos(doorPos, doorNormal, right, along: along, lateral: lateral, y: groundY),
                bottomRadius: 0.68f, topRadius: topR, height: spireH, doorNormal, stoneMat, UvTrim);

            // Cap radius clamped to top radius — no overhanging cone underside.
            SpawnMeshConeRoof(parent, "ArcaneSpireCap" + side,
                DoorFramePos(doorPos, doorNormal, right, along: along, lateral: lateral, y: groundY + spireH),
                radius: topR, height: capH, doorNormal, roofMat, UvTrim);

            // Small faceted amethyst crystal / finial on the spire tip.
            if (crystalMat != null)
            {
                SpawnMeshRock(parent, "AmethystFinial" + side,
                    DoorFramePos(doorPos, doorNormal, right, along: along, lateral: lateral,
                        y: groundY + spireH + capH + 0.05f),
                    new Vector3(0.18f, 0.32f, 0.18f), (int)(lateral * 100f) ^ 0xA7, doorNormal, crystalMat, UvTrim);
            }
        }

        enum EntranceFireStyle
        {
            Warm,
            ColdBlue,
            ForestEmerald,
            ArcaneViolet,
        }

        void PlaceTwinBraziers(
            Vector3 doorPos, Vector3 doorNormal, Vector3 right, float doorRefY, float groundY, Transform parent,
            float forward, float lateralOff, float brazierHeight,
            EntranceFireStyle fireStyle, float mistAlong, bool mistThick,
            float intensityScale = 1f)
        {
            // Keep braziers outside framing pillars and the doorway keep-clear box.
            lateralOff = Mathf.Max(lateralOff, Mathf.Max(MinLateralClear, DoorCorridorHalfWidth + 3.4f));
            Vector3 leftWorld = GroundWorldPosNear(doorPos + doorNormal * forward - right * lateralOff, doorRefY);
            Vector3 rightWorld = GroundWorldPosNear(doorPos + doorNormal * forward + right * lateralOff, doorRefY);
            leftWorld.y = groundY;
            rightWorld.y = groundY;

            Material stoneMat = FirstMat(matCastle, matRuins, brazierStoneMat, matFallback);
            GameObject leftBrazier = SpawnStandingBrazier(leftWorld, parent, stoneMat, brazierHeight, fireStyle);
            GameObject rightBrazier = SpawnStandingBrazier(rightWorld, parent, stoneMat, brazierHeight, fireStyle);
            if (leftBrazier != null) leftWorld = leftBrazier.transform.position;
            if (rightBrazier != null) rightWorld = rightBrazier.transform.position;

            // Lights sit high on the torch pillars (~groundY + 2.3), never low over snow.
            Vector3 leftLight = new Vector3(leftWorld.x, groundY + 2.3f, leftWorld.z);
            Vector3 rightLight = new Vector3(rightWorld.x, groundY + 2.3f, rightWorld.z);
            float emberY = brazierHeight + 0.15f;
            Color lightColor = FireStyleLightColor(fireStyle);
            float intensity = BrazierLightIntensity * Mathf.Clamp(intensityScale, 0.4f, 1.25f);
            dungeonTorchBaseIntensity = intensity;
            EnsureDungeonTorch(ref dungeonTorchLeft, "DungeonEntranceTorchL", leftLight, lightColor, intensity);
            EnsureDungeonTorch(ref dungeonTorchRight, "DungeonEntranceTorchR", rightLight, lightColor, intensity);
            EnsureBrazierEmbers(ref brazierEmbersLeft, "DungeonEntranceEmbersL", leftWorld + Vector3.up * emberY, fireStyle);
            EnsureBrazierEmbers(ref brazierEmbersRight, "DungeonEntranceEmbersR", rightWorld + Vector3.up * emberY, fireStyle);

            // Keep mist fully in the yard in front of the mound. Emitter center must sit far
            // enough out that near box face (half of 2.2 depth) + half billboard never reaches
            // the wooden door / threshold band (~3.5 along the outward normal).
            float along = mistThick ? Mathf.Max(mistAlong, 5.4f) : Mathf.Max(mistAlong, 5.2f);
            Vector3 mistWorld = GroundWorldPosNear(doorPos + doorNormal * along, doorRefY);
            mistWorld.y = groundY + (mistThick ? 0.55f : 0.45f);
            if (activeDressingRoot != null)
            {
                EnsureDungeonMist(
                    activeDressingRoot.transform.InverseTransformPoint(mistWorld),
                    activeDressingRoot.transform.InverseTransformDirection(doorNormal),
                    mistThick);
            }
        }

        static Color FireStyleLightColor(EntranceFireStyle style)
        {
            switch (style)
            {
                case EntranceFireStyle.ColdBlue: return new Color(0.58f, 0.78f, 1.0f);
                case EntranceFireStyle.ForestEmerald: return new Color(0.78f, 0.94f, 0.78f);
                case EntranceFireStyle.ArcaneViolet: return new Color(0.74f, 0.52f, 1.0f);
                default: return new Color(1.0f, 0.74f, 0.46f);
            }
        }

        /// <summary>
        /// Weathered stone torch pillar (~0.45m square, ~1.4m tall) with dark-iron fire bowl
        /// and a recessed glowing ember bed. Visible flame comes from EnsureBrazierEmbers particles.
        /// </summary>
        GameObject SpawnStandingBrazier(Vector3 worldPos, Transform parent, Material stoneMat,
            float height, EntranceFireStyle fireStyle)
        {
            if (parent == null)
                return null;

            EnsureEntranceMaterials();
            stoneMat = FirstMat(stoneMat, matCastle, matRuins, brazierStoneMat, matFallback);
            Material ironMat = FirstMat(brazierIronMat, matDoors, matFallback);

            float pillarH = Mathf.Clamp(height, 1.15f, 1.6f);
            float pillarW = 0.45f;
            float bowlH = 0.18f;

            var root = new GameObject("StandingBrazier");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = parent.InverseTransformPoint(worldPos);

            // Weathered stone pedestal/pillar — castle/ruins stone, not near-black iron.
            var pillar = CreateDressingPart(root.transform, PrimitiveType.Cube, "StonePillar",
                new Vector3(pillarW, pillarH, pillarW), stoneMat);
            if (pillar != null) pillar.transform.localPosition = new Vector3(0f, pillarH * 0.5f, 0f);

            // Small dark-iron fire bowl on the rim.
            var bowl = CreateDressingPart(root.transform, PrimitiveType.Cylinder, "FireBowl",
                new Vector3(0.38f, bowlH * 0.5f, 0.38f), ironMat);
            if (bowl != null) bowl.transform.localPosition = new Vector3(0f, pillarH + bowlH * 0.35f, 0f);

            // Recessed glowing ember bed just inside the bowl rim — no solid rectangular flame sticks.
            Material emberMat = FireStyleEmberMaterial(fireStyle);
            var ember = CreateDressingPart(root.transform, PrimitiveType.Cylinder, "EmberCore",
                new Vector3(0.26f, 0.05f, 0.26f), emberMat);
            if (ember != null) ember.transform.localPosition = new Vector3(0f, pillarH + bowlH * 0.42f, 0f);

            return root;
        }

        Material FireStyleEmberMaterial(EntranceFireStyle style)
        {
            switch (style)
            {
                case EntranceFireStyle.ColdBlue:
                    return brazierColdEmberMat;
                case EntranceFireStyle.ArcaneViolet:
                    return FirstMat(brazierVioletEmberMat, brazierColdEmberMat, brazierEmberMat);
                default:
                    return brazierEmberMat;
            }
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

            // Exterior-only ARENA2 sets so winter climate swaps to snow cleanly.
            // Never use Interior_CryptA / Interior_Mines on exterior entrances — Mines record 0
            // is carved square floor panels that produced the tiled turtle-shell look.
            matCastle = LoadArena2Material(DFLocation.ClimateTextureSet.Exterior_Castle, 0, climate, season);
            matCityWalls = LoadArena2Material(DFLocation.ClimateTextureSet.Exterior_CityWalls, 0, climate, season);
            matRuins = LoadArena2Material(DFLocation.ClimateTextureSet.Exterior_Ruins, 3, climate, season);
            if (matRuins == null)
                matRuins = LoadArena2Material(DFLocation.ClimateTextureSet.Exterior_Ruins, 0, climate, season);
            matRoofs = LoadArena2Material(DFLocation.ClimateTextureSet.Exterior_Roofs, 0, climate, season);
            matDoors = LoadArena2Material(DFLocation.ClimateTextureSet.Exterior_Doors, 0, climate, season);
            if (matDoors == null)
                matDoors = LoadArena2Material(DFLocation.ClimateTextureSet.Exterior_Doors, 3, climate, season);
            matSnowCap = LoadArena2Material(DFLocation.ClimateTextureSet.Exterior_Terrain, 0, climate, season);
            // Keep aliases for any residual callers — both point at exterior masonry.
            matCrypt = matRuins;
            matMines = matCastle;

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

        void SpawnMeshBox(Transform parent, string name, Vector3 worldCenter, Vector3 size, Vector3 faceDir, Material mat,
            float uvScale = UvWalls, float yawOffsetDeg = 0f)
        {
            Mesh mesh = DungeonEntranceMeshBuilder.CreateBoxMesh(size, uvScale);
            SpawnProceduralMesh(parent, name, worldCenter, faceDir, mesh, mat, yawOffsetDeg);
        }

        void SpawnMeshCylinder(Transform parent, string name, Vector3 worldBase, float bottomRadius, float topRadius,
            float height, Vector3 faceDir, Material mat, float uvScale = UvTrim)
        {
            Mesh mesh = DungeonEntranceMeshBuilder.CreateOctagonalCylinderMesh(bottomRadius, topRadius, height, 8, uvScale);
            // Cylinder mesh origin is at base (y=0); yaw-only so the shaft stays upright.
            SpawnProceduralMesh(parent, name, worldBase, faceDir, mesh, mat);
        }

        void SpawnMeshConeRoof(Transform parent, string name, Vector3 worldBase, float radius, float height,
            Vector3 faceDir, Material mat, float uvScale = UvTrim)
        {
            Mesh mesh = DungeonEntranceMeshBuilder.CreateConicalRoofMesh(radius, height, 8, uvScale);
            SpawnProceduralMesh(parent, name, worldBase, faceDir, mesh, mat);
        }

        void SpawnMeshArch(Transform parent, string name, Vector3 worldSpringerCenter, float innerRadius,
            float outerRadius, float depth, Vector3 faceDir, Material mat, float uvScale = UvTrim)
        {
            Mesh mesh = DungeonEntranceMeshBuilder.CreateCurvedArchMesh(innerRadius, outerRadius, depth, 9, uvScale);
            SpawnProceduralMesh(parent, name, worldSpringerCenter, faceDir, mesh, mat);
        }

        void SpawnMeshPitchedRoof(Transform parent, string name, Vector3 worldEavesCenter, float width, float height,
            float depth, Vector3 faceDir, Material mat, float uvScale = UvTrim)
        {
            Mesh mesh = DungeonEntranceMeshBuilder.CreatePitchedRoofMesh(width, height, depth, uvScale);
            SpawnProceduralMesh(parent, name, worldEavesCenter, faceDir, mesh, mat);
        }

        void SpawnMeshRock(Transform parent, string name, Vector3 worldCenter, Vector3 radii, int seed,
            Vector3 faceDir, Material mat, float uvScale = UvWalls)
        {
            Mesh mesh = DungeonEntranceMeshBuilder.CreateFacetedRockMesh(radii, seed, uvScale);
            SpawnProceduralMesh(parent, name, worldCenter, faceDir, mesh, mat);
        }

        /// <summary>
        /// Collect world AABB of vanilla location exterior MeshRenderers / Colliders,
        /// excluding Terrain, ground planes, and the dressing root itself.
        /// </summary>
        void CacheVanillaExteriorBounds(Transform locationTransform)
        {
            hasVanillaExteriorBounds = false;
            if (locationTransform == null)
                return;

            bool any = false;
            Bounds combined = new Bounds(locationTransform.position, Vector3.zero);

            var renderers = locationTransform.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer mr = renderers[i];
                if (mr == null || !mr.enabled)
                    continue;
                if (activeDressingRoot != null && mr.transform.IsChildOf(activeDressingRoot.transform))
                    continue;
                if (IsGroundOrTerrainObject(mr.gameObject))
                    continue;
                // Tiny billboards / particles are not solid exterior volume.
                Vector3 e = mr.bounds.extents;
                if (e.x + e.z < 0.4f && e.y < 0.6f)
                    continue;

                if (!any)
                {
                    combined = mr.bounds;
                    any = true;
                }
                else
                {
                    combined.Encapsulate(mr.bounds);
                }
            }

            var colliders = locationTransform.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider col = colliders[i];
                if (col == null || !col.enabled)
                    continue;
                if (activeDressingRoot != null && col.transform.IsChildOf(activeDressingRoot.transform))
                    continue;
                if (IsGroundOrTerrainObject(col.gameObject))
                    continue;
                Vector3 e = col.bounds.extents;
                if (e.x + e.z < 0.4f && e.y < 0.6f)
                    continue;

                if (!any)
                {
                    combined = col.bounds;
                    any = true;
                }
                else
                {
                    combined.Encapsulate(col.bounds);
                }
            }

            if (!any)
                return;

            // Slightly expand so we clear bark/branch volume that sits outside the AABB.
            combined.Expand(0.35f);
            vanillaExteriorBounds = combined;
            hasVanillaExteriorBounds = true;
        }

        static bool IsGroundOrTerrainObject(GameObject go)
        {
            if (go == null)
                return true;
            if (go.GetComponent<Terrain>() != null)
                return true;
            string n = go.name;
            if (string.IsNullOrEmpty(n))
                return false;
            // Common DFU outdoor ground / tile names — never treat as solid exterior volume.
            if (n.IndexOf("Terrain", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (n.IndexOf("Ground", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (n.IndexOf("Tilemap", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (n.IndexOf("Climate", System.StringComparison.OrdinalIgnoreCase) >= 0
                && n.IndexOf("Terrain", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            return false;
        }

        /// <summary>
        /// If the proposed prop AABB intersects vanilla exterior volume, push it laterally
        /// outside (preserving Y / ground contact) or return false to skip spawning.
        /// </summary>
        bool ResolvePropAgainstVanillaExterior(ref Vector3 worldPos, Vector3 approxExtents)
        {
            if (!hasVanillaExteriorBounds)
                return true;

            Bounds prop = new Bounds(worldPos + Vector3.up * approxExtents.y * 0.5f, approxExtents * 2f);
            if (!prop.Intersects(vanillaExteriorBounds))
                return true;

            // Push along door-right, away from the exterior center, up to 4 attempts.
            Vector3 away = worldPos - vanillaExteriorBounds.center;
            away.y = 0f;
            if (away.sqrMagnitude < 0.0001f)
                away = dressingPushRight;
            away.Normalize();

            // Prefer the door lateral axis so props stay in the yard composition.
            float side = Vector3.Dot(away, dressingPushRight);
            Vector3 pushDir = (Mathf.Abs(side) > 0.2f)
                ? (side >= 0f ? dressingPushRight : -dressingPushRight)
                : away;

            const float step = 0.85f;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                worldPos += pushDir * step;
                // Preserve ground contact — keep original Y (caller already resolved ground).
                prop = new Bounds(worldPos + Vector3.up * approxExtents.y * 0.5f, approxExtents * 2f);
                if (!prop.Intersects(vanillaExteriorBounds))
                    return true;
            }

            // Still intersecting after push — skip this conflicting prop.
            return false;
        }

        static Vector3 ApproxExtentsForMesh(Mesh mesh)
        {
            if (mesh == null)
                return new Vector3(0.6f, 0.6f, 0.6f);
            Vector3 e = mesh.bounds.extents;
            // Floor tiny extents so flat lintels still collide sanely in XZ.
            return new Vector3(Mathf.Max(0.35f, e.x), Mathf.Max(0.35f, e.y), Mathf.Max(0.35f, e.z));
        }

        /// <summary>
        /// Spawns a collider-free procedural mesh part. Meshes are tracked for CleanupDressing disposal.
        /// Skips or laterally pushes props that would clip through vanilla exterior volume.
        /// </summary>
        void SpawnProceduralMesh(Transform parent, string name, Vector3 worldPos, Vector3 faceDir, Mesh mesh,
            Material mat, float yawOffsetDeg = 0f)
        {
            if (parent == null || mesh == null)
            {
                if (mesh != null)
                    Object.Destroy(mesh);
                return;
            }

            Vector3 extents = ApproxExtentsForMesh(mesh);
            float groundY = worldPos.y;
            if (!ResolvePropAgainstVanillaExterior(ref worldPos, extents))
            {
                Object.Destroy(mesh);
                return;
            }
            // Keep ground contact after any lateral push.
            worldPos.y = groundY;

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
            Quaternion yaw = Quaternion.LookRotation(faceDir, Vector3.up);
            if (Mathf.Abs(yawOffsetDeg) > 0.01f)
                yaw = Quaternion.AngleAxis(yawOffsetDeg, Vector3.up) * yaw;
            go.transform.rotation = yaw;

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
                brazierEmberMat = CreateEntranceMaterial(null, new Color(1f, 0.55f, 0.18f));
            if (brazierColdEmberMat == null)
                // Richer icy-blue ember bed for CryptSanctum cold braziers.
                brazierColdEmberMat = CreateEntranceMaterial(null, new Color(0.58f, 0.78f, 1f));
            if (brazierVioletEmberMat == null)
                brazierVioletEmberMat = CreateEntranceMaterial(null, new Color(0.74f, 0.52f, 1f));
        }

        /// <summary>
        /// Clone an ARENA2 / entrance source material's texture into a tinted Daggerfall/Default
        /// instance so climate masonry keeps its UV look while reading as icy or arcane stone.
        /// MaterialReader-owned sources are never mutated. Caller-owned results are tracked.
        /// </summary>
        Material CreateTintedEntranceMaterial(Material source, Color tint)
        {
            Texture2D tex = null;
            if (source != null)
            {
                tex = source.mainTexture as Texture2D;
                if (tex == null && source.HasProperty("_MainTex"))
                    tex = source.GetTexture("_MainTex") as Texture2D;
            }

            Material mat = CreateEntranceMaterial(tex, tint);
            if (mat != null)
                generatedMats.Add(mat);
            return mat ?? source;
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

        void EnsureDungeonTorch(ref Light torch, string name, Vector3 worldPos, Color color, float intensity = -1f)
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
            torch.range = BrazierLightRange;
            torch.intensity = intensity > 0f ? intensity : BrazierLightIntensity;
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
                main.maxParticles = 42;
                // Slightly larger / longer / faster upward plume — reads as a lively flame
                // above the bowl without any solid rectangular stick.
                main.startLifetime = 1.05f;
                main.startSize = 0.56f;
                main.startSpeed = 1.05f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.gravityModifier = -0.22f;

                var emission = embers.emission;
                emission.rateOverTime = 26f;

                var shape = embers.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 10f;
                shape.radius = 0.10f;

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
                    // Richer icy-blue — reads as a crypt soulfire without blowing out snow.
                    start = new Color(0.58f, 0.78f, 1f, 0.88f);
                    c0 = new Color(0.7f, 0.86f, 1f);
                    c1 = new Color(0.38f, 0.58f, 0.88f);
                    c2 = new Color(0.08f, 0.16f, 0.34f);
                    break;
                case EntranceFireStyle.ForestEmerald:
                    start = new Color(0.78f, 0.94f, 0.78f, 0.85f);
                    c0 = new Color(0.85f, 0.95f, 0.7f);
                    c1 = new Color(0.4f, 0.7f, 0.4f);
                    c2 = new Color(0.08f, 0.22f, 0.1f);
                    break;
                case EntranceFireStyle.ArcaneViolet:
                    // Soft violet matching ArcaneViolet light — zero neon-pink snow blowout.
                    start = new Color(0.74f, 0.52f, 1f, 0.88f);
                    c0 = new Color(0.82f, 0.62f, 1f);
                    c1 = new Color(0.5f, 0.32f, 0.78f);
                    c2 = new Color(0.14f, 0.06f, 0.28f);
                    break;
                default:
                    start = new Color(1f, 0.65f, 0.18f, 0.95f);
                    c0 = new Color(1f, 0.95f, 0.45f);
                    c1 = new Color(1f, 0.55f, 0.12f);
                    c2 = new Color(0.35f, 0.10f, 0.02f);
                    break;
            }
        }

        void EnsureDungeonMist(Vector3 localPos, Vector3 localDoorForward, bool thick = false)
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
                    // After opaque mound geometry so depth-tested mist never paints through it.
                    rend.sortingFudge = 0f;
                }
                var main = dungeonMist.main;
                main.loop = true;
                main.playOnAwake = true;
                main.startLifetime = 7f;
                main.startSpeed = 0.08f;
                // Cool slate tint reads against white winter snow and dark summer ground.
                main.startColor = new Color(0.28f, 0.34f, 0.42f, 0.42f);
                // Local space tracks floating-origin shifts with the dressing root / mound.
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                var shape = dungeonMist.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                // Wide along the door face, shallow along the outward normal — stays in the yard.
                shape.scale = new Vector3(5.5f, 1.2f, 1.6f);
            }

            {
                var main = dungeonMist.main;
                main.maxParticles = thick ? 40 : 24;
                // Tight billboards so yard-centered particles never reach the wooden door plane.
                main.startSize = thick ? 1.2f : 1.0f;
                var emission = dungeonMist.emission;
                emission.rateOverTime = thick ? 8f : 5f;
                if (thick)
                    main.startColor = new Color(0.24f, 0.30f, 0.38f, 0.5f);
                else
                    main.startColor = new Color(0.28f, 0.34f, 0.42f, 0.4f);
            }

            dungeonMist.transform.localPosition = localPos;
            localDoorForward.y = 0f;
            if (localDoorForward.sqrMagnitude > 0.0001f)
                dungeonMist.transform.localRotation = Quaternion.LookRotation(localDoorForward.normalized, Vector3.up);
            else
                dungeonMist.transform.localRotation = Quaternion.identity;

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

            // Prefer depth-tested soft particle shader (AlwaysIncludedShaders) so mist is
            // occluded by the mound. Fall back to always-present UI/sprite shaders.
            Shader shader = Shader.Find("Daggerfall/SoftParticle");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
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
            mistMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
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
            int hitCount = Physics.RaycastNonAlloc(origin, Vector3.down, groundHitsBuffer, 12f);
            // Prefer lowest valid hit so keep walls/ledges above the yard aren't chosen.
            float bestY = float.PositiveInfinity;
            Vector3 bestPoint = new Vector3(worldPos.x, refY, worldPos.z);
            bool found = false;
            for (int i = 0; i < hitCount; i++)
            {
                float y = groundHitsBuffer[i].point.y;
                if (y < refY - 5f || y > refY + 1.0f)
                    continue;
                if (y < bestY)
                {
                    bestY = y;
                    bestPoint = groundHitsBuffer[i].point;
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
            StopSettlementDressCoroutine();
            if (activeDressingRoot != null)
            {
                Destroy(activeDressingRoot);
                activeDressingRoot = null;
            }
            dressedLocationObject = null;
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

            // Dispose tinted entrance materials created for icy / arcane themes.
            for (int i = 0; i < generatedMats.Count; i++)
            {
                if (generatedMats[i] != null)
                    Destroy(generatedMats[i]);
            }
            generatedMats.Clear();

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
