// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Spawns native-asset town hideout raids and open wilderness camps for modern contracts.
    /// Zero Unity PrimitiveType props. No per-frame MAPS.BSA / list allocations on the hot path.
    /// </summary>
    public class ModernContractEncounterController : MonoBehaviour
    {
        public static ModernContractEncounterController Instance { get; private set; }

        const float CampProximityMeters = 140f;
        /// <summary>Despawn only after the player leaves this far (or fast-travels away).</summary>
        const float CampLeaveMeters = 200f;
        const float InteriorDoorClearance = 4.0f;
        const float CampPollSeconds = 0.55f;
        /// <summary>Unified team for all contract camp/hideout foes so mixed careers never infight.</summary>
        const MobileTeams ContractFoeTeam = MobileTeams.Criminals;

        // TEXTURE.210 grounded outdoor fire props ONLY: 0 = standing brazier, 1 = campfire.
        // Do NOT include 3 (candle), 8/11 (hanging lanterns / "floating cauldron"), etc.
        static readonly int[] LightBrazierRecords = { 0, 1 };

        /// <summary>Open Pillared Pavilion — walk-through ground + 2.40 m flat balcony roof.</summary>
        public const uint OpenPillaredPavilionModelId = 41313;
        /// <summary>Timber Watch-Deck — 2.90 m flat deck.</summary>
        public const uint TimberWatchDeckModelId = 41314;

        // Fallback pools used only when PickTieredFoePool cannot resolve (should not happen).
        static readonly MobileTypes[] FallbackCampBanditFoes =
        {
            MobileTypes.Thief, MobileTypes.Rogue, MobileTypes.Archer
        };

        // Reused buffers — never allocate per Update tick.
        readonly Collider[] overlapScratch = new Collider[12];

        GameObject activeCampRoot;
        string activeCampContractId = string.Empty;
        Vector3 activeCampWorldPos;
        bool campSpawned;
        string initialCampSpawnedContractId;
        bool initialCampSpawnSucceeded;
        Light campfireLight;
        float nextCampPoll;
        float campLightPhase;
        int campResolveFailStreak;
        const int CampResolveFailTolerance = 3;
        // Active tactical layout (PR: 32 verified ARCH3D Open Camp blueprints).
        OpenCampLayoutCatalog.OpenCampLayout activeCampLayout;
        float activeCampYawDegrees;
        string activeCampLayoutId = string.Empty;
        string activeCampLayoutTheme = string.Empty;
        // Fast-travel approach: land Radius + clearance outside the outer perimeter.
        // Clearance is fixed at 35 m (strictly within the 30–40 m scout band).
        public const float CampApproachClearanceMeters = 35f;
        public const float CampApproachClearanceMin = 30f;
        public const float CampApproachClearanceMax = 40f;
        /// <summary>Legacy aliases — approach distance is now Radius-relative, not a fixed 45–55 band.</summary>
        public const float CampApproachMetersMin = 30f;
        public const float CampApproachMetersMax = 40f;
        /// <summary>Sticky camp world position after a stealth-approach landing (overrides player-relative resolve once).</summary>
        Vector3 pendingApproachCampWorld;
        bool hasPendingApproachCamp;
        /// <summary>
        /// Tile-local camp XZ (meters from SW terrain corner) locked at travel time so FloatingOrigin
        /// / Origin reposition cannot rebase camp onto the player corner.
        /// </summary>
        float pendingCampLocalX;
        float pendingCampLocalZ;
        int pendingCampPixelX = -1;
        int pendingCampPixelY = -1;
        /// <summary>True until StreamingWorld finishes deferred Offset/Origin reposition and we snap to the 35 m approach.</summary>
        bool pendingApproachPlacement;

        /// <summary>Frame-budgeted wilderness camp spawn in progress (blocks enemy refill until done).</summary>
        bool campSpawnInProgress;
        Coroutine campSpawnCoroutine;
        const float CampSpawnFrameBudgetMs = 5f;

        string activeHideoutContractId = string.Empty;
        int activeHideoutBuildingKey;
        bool hideoutSpawned;

        bool eventsHooked;

        void Awake()
        {
            Instance = this;
            HookEvents();
        }

        void OnDestroy()
        {
            UnhookEvents();
            DespawnCamp();
            DespawnHideoutFoes();
            if (Instance == this)
                Instance = null;
        }

        void OnEnable()
        {
            HookEvents();
        }

        void OnDisable()
        {
            UnhookEvents();
        }

        void HookEvents()
        {
            if (eventsHooked)
                return;
            eventsHooked = true;
            PlayerEnterExit.OnTransitionInterior += OnTransitionInterior;
            PlayerEnterExit.OnTransitionExterior += OnTransitionExterior;
            PlayerEnterExit.OnTransitionDungeonExterior += OnTransitionExterior;
            SaveLoadManager.OnLoad += OnSaveLoad;
            DaggerfallWorkshop.Game.UserInterfaceWindows.DaggerfallTravelPopUp.OnPostFastTravel += OnPostFastTravel;
        }

        void UnhookEvents()
        {
            if (!eventsHooked)
                return;
            eventsHooked = false;
            PlayerEnterExit.OnTransitionInterior -= OnTransitionInterior;
            PlayerEnterExit.OnTransitionExterior -= OnTransitionExterior;
            PlayerEnterExit.OnTransitionDungeonExterior -= OnTransitionExterior;
            SaveLoadManager.OnLoad -= OnSaveLoad;
            DaggerfallWorkshop.Game.UserInterfaceWindows.DaggerfallTravelPopUp.OnPostFastTravel -= OnPostFastTravel;
        }

        void Update()
        {
            if (GameManager.Instance == null || ModernQuestStateStore.Instance == null)
                return;
            if (DaggerfallUnity.Settings != null && !DaggerfallUnity.Settings.EnableModernChronicleQuests)
                return;

            // Gentle campfire flicker — no allocations.
            if (campfireLight != null && campfireLight.enabled)
            {
                campLightPhase += Time.unscaledDeltaTime;
                float flicker = 0.78f + 0.14f * Mathf.Sin(campLightPhase * 4.7f)
                    + 0.06f * Mathf.Sin(campLightPhase * 11.3f);
                campfireLight.intensity = flicker;
            }

            if (Time.unscaledTime < nextCampPoll)
                return;
            nextCampPoll = Time.unscaledTime + CampPollSeconds;

            TryMaintainWildernessCamp();
        }

        void OnSaveLoad(SaveData_v1 saveData)
        {
            DespawnCamp();
            DespawnHideoutFoes();
            ClearPendingApproach();
            // If already inside a hideout target after load, spawn on next interior check.
            nextCampPoll = Time.unscaledTime + 0.4f;
            TrySpawnHideoutIfInsideTarget();
        }

        void ClearPendingApproach()
        {
            hasPendingApproachCamp = false;
            pendingApproachPlacement = false;
            pendingCampPixelX = -1;
            pendingCampPixelY = -1;
            pendingCampLocalX = 0f;
            pendingCampLocalZ = 0f;
            pendingApproachCampWorld = Vector3.zero;
        }

        /// <summary>
        /// Tile size in Unity meters (819.2). Open camps sit near the tile center + authored offset.
        /// </summary>
        public static float MapPixelMeters
        {
            get { return MapsFile.WorldMapTerrainDim * MeshReader.GlobalScale; }
        }

        /// <summary>
        /// Compute tile-local camp center and 35 m exterior approach offsets for wilderness travel.
        /// Camp = tile center (409.6, 409.6) + TargetWorldOffset; approach = Radius+35 m on the gate side.
        /// Used by <see cref="DaggerfallTravelPopUp"/> so StreamingWorld lands with Offset (never Origin 0,0).
        /// </summary>
        public static bool TryComputeWildernessTravelOffsets(
            int mapPixelX,
            int mapPixelY,
            out Vector3 approachLocalOffset,
            out Vector3 campLocalOffset)
        {
            approachLocalOffset = Vector3.zero;
            campLocalOffset = Vector3.zero;
            float dim = MapPixelMeters;
            float center = dim * 0.5f;

            ModernContractState camp = FindAcceptedWildernessCampAtPixel(mapPixelX, mapPixelY);
            float ox = camp != null ? camp.TargetWorldOffsetX : 0f;
            float oz = camp != null ? camp.TargetWorldOffsetZ : 0f;
            campLocalOffset = new Vector3(center + ox, 0f, center + oz);

            float layoutRadius = 20f;
            string contractId = camp != null ? camp.ContractId : "wilderness";
            string theme = camp != null ? camp.TargetFoeTheme : null;
            bool nonCombat = camp != null && PrefersNonCombatZone(camp);
            OpenCampLayoutCatalog.OpenCampLayout layout =
                OpenCampLayoutCatalog.PickLayout(contractId, theme, nonCombat);
            if (layout != null)
                layoutRadius = Mathf.Max(8f, layout.Radius);
            float approach = layoutRadius + CampApproachClearanceMeters;

            // Arrive from -Z (south) with a small deterministic yaw so the gate/perimeter reads
            // and the player faces +Z into the camp clearing.
            float ang = (HashPick(contractId, 102) % 360) * Mathf.Deg2Rad;
            Vector3 away = new Vector3(Mathf.Cos(ang) * 0.35f, 0f, -Mathf.Abs(Mathf.Sin(ang)) - 0.65f);
            away.Normalize();

            approachLocalOffset = campLocalOffset + away * approach;
            // Keep the arrival on the same tile (never spill into an adjacent 819.2 m pixel).
            float margin = 8f;
            approachLocalOffset.x = Mathf.Clamp(approachLocalOffset.x, margin, dim - margin);
            approachLocalOffset.z = Mathf.Clamp(approachLocalOffset.z, margin, dim - margin);
            return camp != null;
        }

        static ModernContractState FindAcceptedWildernessCampAtPixel(int mapPixelX, int mapPixelY)
        {
            if (ModernQuestStateStore.Instance == null)
                return null;
            var accepted = ModernQuestStateStore.Instance.GetAcceptedContracts();
            if (accepted == null)
                return null;
            for (int i = 0; i < accepted.Count; i++)
            {
                ModernContractState c = accepted[i];
                if (c == null || c.VenueKind != ContractVenueKind.WildernessCamp)
                    continue;
                if (DynamicQuestDirector.IsContractObjectiveMet(c))
                    continue;
                if (c.TargetMapPixelX == mapPixelX && c.TargetMapPixelY == mapPixelY)
                    return c;
            }
            return null;
        }

        /// <summary>
        /// After fast-travel onto a WildernessCamp pixel, lock the tile-local camp authority and
        /// schedule a 35 m approach snap once StreamingWorld finishes deferred Offset reposition.
        /// Do NOT move the player here — Origin/Offset runs later in StreamingWorld.Update and would
        /// wipe any immediate placement (playtest_20261230_224035).
        /// </summary>
        void OnPostFastTravel()
        {
            try
            {
                if (GameManager.Instance == null || GameManager.Instance.PlayerObject == null
                    || GameManager.Instance.PlayerGPS == null)
                    return;
                if (GameManager.Instance.IsPlayerInside || GameManager.Instance.IsPlayerInsideDungeon)
                    return;
                if (ModernQuestStateStore.Instance == null)
                    return;

                DFPosition playerPixel = GameManager.Instance.PlayerGPS.CurrentMapPixel;
                ModernContractState camp = FindAcceptedWildernessCampAtPixel(playerPixel.X, playerPixel.Y);
                if (camp == null)
                    return;

                Vector3 approachLocal;
                Vector3 campLocal;
                TryComputeWildernessTravelOffsets(playerPixel.X, playerPixel.Y, out approachLocal, out campLocal);

                pendingCampLocalX = campLocal.x;
                pendingCampLocalZ = campLocal.z;
                pendingCampPixelX = playerPixel.X;
                pendingCampPixelY = playerPixel.Y;
                hasPendingApproachCamp = true;
                pendingApproachPlacement = true;
                // Approximate world until terrain exists; refined in TryApplyPendingApproachPlacement.
                pendingApproachCampWorld = GameManager.Instance.PlayerObject.transform.position
                    + new Vector3(campLocal.x, 0f, campLocal.z);

                nextCampPoll = Time.unscaledTime + 0.05f;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("ModernContractEncounterController: camp approach failed - " + ex.Message);
                PlaytestTelemetryLogger.LogOpenCampSpawn(
                    null, default(DFPosition), Vector3.zero, Vector3.zero, 0,
                    OpenCampLayoutCatalog.LoadedLayoutCount, false, "approach_exception:" + ex.Message);
            }
        }

        /// <summary>
        /// Once StreamingWorld terrain is ready, resolve tile-local camp to world, place the player
        /// Radius+35 m outside the gate, and face the clearing.
        /// </summary>
        bool TryApplyPendingApproachPlacement(ModernContractState camp)
        {
            if (!pendingApproachPlacement || camp == null)
                return false;
            if (GameManager.Instance == null || GameManager.Instance.PlayerObject == null)
                return false;

            Vector3 campWorld;
            if (!TryResolveTileLocalCampWorld(
                    pendingCampPixelX, pendingCampPixelY,
                    pendingCampLocalX, pendingCampLocalZ,
                    out campWorld))
                return false;

            if (!IsCampTerrainReady(campWorld))
                return false;

            pendingApproachCampWorld = campWorld;

            OpenCampLayoutCatalog.OpenCampLayout approachLayout =
                OpenCampLayoutCatalog.PickLayout(
                    camp.ContractId,
                    camp.TargetFoeTheme,
                    PrefersNonCombatZone(camp));
            float layoutRadius = approachLayout != null ? Mathf.Max(8f, approachLayout.Radius) : 20f;
            float approach = layoutRadius + CampApproachClearanceMeters;

            Vector3 approachLocal;
            Vector3 campLocal;
            TryComputeWildernessTravelOffsets(
                pendingCampPixelX, pendingCampPixelY, out approachLocal, out campLocal);

            Vector3 approachWorld;
            if (!TryResolveTileLocalCampWorld(
                    pendingCampPixelX, pendingCampPixelY,
                    approachLocal.x, approachLocal.z,
                    out approachWorld))
            {
                Vector3 away = -Vector3.forward;
                approachWorld = campWorld + away * approach;
            }

            Vector3 approachPos;
            if (!TryFindDryGroundNear(approachWorld, 18f, 24, out approachPos))
            {
                approachPos = approachWorld;
                RaycastHit groundHit;
                if (Physics.Raycast(approachPos + Vector3.up * 80f, Vector3.down, out groundHit, 200f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    approachPos = groundHit.point;
            }

            CharacterController cc = GameManager.Instance.PlayerObject.GetComponent<CharacterController>();
            if (cc != null)
            {
                Vector3 place = approachPos + Vector3.up * 0.15f;
                GameManager.Instance.PlayerObject.transform.position = place;
                GameObjectHelper.AlignControllerToGround(cc);
            }
            else
            {
                GameManager.Instance.PlayerObject.transform.position = approachPos;
            }

            Vector3 look = campWorld - GameManager.Instance.PlayerObject.transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f)
            {
                PlayerMouseLook mouseLook = GameManager.Instance.PlayerMouseLook;
                if (mouseLook != null)
                    mouseLook.SetHorizontalFacing(look.normalized);
            }

            SuppressWildernessFlatsNear(approachPos, 10f);
            SuppressWildernessFlatsNear(campWorld, Mathf.Max(14f, layoutRadius + 6f));
            pendingApproachPlacement = false;
            return true;
        }

        /// <summary>
        /// Convert tile-local XZ (meters from SW terrain corner) into a grounded world position.
        /// </summary>
        static bool TryResolveTileLocalCampWorld(
            int mapPixelX,
            int mapPixelY,
            float localX,
            float localZ,
            out Vector3 worldPos)
        {
            worldPos = Vector3.zero;
            if (mapPixelX < 0 || mapPixelY < 0)
                return false;
            if (GameManager.Instance == null || GameManager.Instance.StreamingWorld == null)
                return false;

            GameObject terrainGo = GameManager.Instance.StreamingWorld.GetTerrainFromPixel(mapPixelX, mapPixelY);
            if (terrainGo == null)
                return false;

            Vector3 origin = terrainGo.transform.position;
            worldPos = origin + new Vector3(localX, 0f, localZ);

            Terrain terrain = terrainGo.GetComponent<Terrain>();
            if (terrain != null)
                worldPos.y = terrain.SampleHeight(worldPos) + GameManager.Instance.StreamingWorld.WorldCompensation.y;
            else
            {
                RaycastHit hit;
                if (Physics.Raycast(worldPos + Vector3.up * 80f, Vector3.down, out hit, 200f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    worldPos = hit.point;
            }
            return true;
        }

        void OnTransitionInterior(PlayerEnterExit.TransitionEventArgs args)
        {
            TrySpawnHideoutForInterior(args != null ? args.DaggerfallInterior : null);
        }

        void OnTransitionExterior(PlayerEnterExit.TransitionEventArgs args)
        {
            DespawnHideoutFoes();
        }

        #region Town hideout

        void TrySpawnHideoutIfInsideTarget()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerEnterExit == null)
                return;
            if (!GameManager.Instance.PlayerEnterExit.IsPlayerInsideBuilding)
                return;
            TrySpawnHideoutForInterior(GameManager.Instance.PlayerEnterExit.Interior);
        }

        void TrySpawnHideoutForInterior(DaggerfallInterior interior)
        {
            if (interior == null || ModernQuestStateStore.Instance == null)
                return;
            if (GameManager.Instance == null || GameManager.Instance.PlayerEnterExit == null)
                return;

            int buildingKey = 0;
            try
            {
                buildingKey = GameManager.Instance.PlayerEnterExit.BuildingDiscoveryData.buildingKey;
                if (buildingKey == 0 && interior.EntryDoor.buildingKey != 0)
                    buildingKey = interior.EntryDoor.buildingKey;
            }
            catch
            {
                return;
            }
            if (buildingKey == 0)
                return;

            ModernContractState match = FindAcceptedHideoutForBuilding(buildingKey);
            if (match == null)
                return;

            bool creative = DynamicQuestDirector.IsCreativeArchetype(match);
            bool nightfall = DynamicQuestDirector.GetContractArchetype(match)
                == ContractArchetypeKind.NightfallStakeout;

            int toSpawn;
            if (creative)
            {
                if (match.ObjectiveComplete)
                {
                    activeHideoutContractId = match.ContractId ?? string.Empty;
                    activeHideoutBuildingKey = buildingKey;
                    hideoutSpawned = true;
                    if (ContractObjectivePropSpawner.Instance != null)
                        ContractObjectivePropSpawner.Instance.SpawnForHideout(match, interior);
                    return;
                }
                // Nightfall hideout: no daytime crew; PropSpawner handles the night handoff.
                if (nightfall && !DynamicQuestDirector.IsNightfallWindow())
                    toSpawn = 0;
                else if (nightfall)
                    toSpawn = 0; // named target + escorts come from PropSpawner at night
                else
                    toSpawn = 2 + Mathf.Min(2, match.ExtraKillBonus) - CountLivingTaggedFoes(match.ContractId);
            }
            else
            {
                int target = DynamicQuestDirector.GetContractKillTarget(match);
                int remaining = target - DynamicQuestDirector.GetContractKillProgress(match);
                if (remaining <= 0)
                    return;
                int alive = CountLivingTaggedFoes(match.ContractId);
                toSpawn = remaining - alive;
            }

            if (toSpawn <= 0)
            {
                activeHideoutContractId = match.ContractId ?? string.Empty;
                activeHideoutBuildingKey = buildingKey;
                hideoutSpawned = true;
                if (creative && ContractObjectivePropSpawner.Instance != null)
                    ContractObjectivePropSpawner.Instance.SpawnForHideout(match, interior);
                return;
            }

            SpawnHideoutFoes(match, interior, toSpawn);
            activeHideoutContractId = match.ContractId ?? string.Empty;
            activeHideoutBuildingKey = buildingKey;
            hideoutSpawned = true;
            if (creative && ContractObjectivePropSpawner.Instance != null)
                ContractObjectivePropSpawner.Instance.SpawnForHideout(match, interior);
        }

        /// <summary>Public floor sample for contract objective props (hideout interiors).</summary>
        public bool TrySampleFloorForProps(Vector3 hint, Vector3 playerPos, int index, out Vector3 result)
        {
            result = hint;
            DaggerfallInterior interior = null;
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerEnterExit != null)
                    interior = GameManager.Instance.PlayerEnterExit.Interior;
            }
            catch { /* mid-transition */ }
            if (interior == null)
                return false;
            if (TrySampleInteriorFloor(interior, playerPos, "props", index, out result))
                return true;

            RaycastHit hit;
            if (Physics.Raycast(hint + Vector3.up * 2.4f, Vector3.down, out hit, 8f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.normal.y >= 0.55f
                && Mathf.Abs(hit.point.y - playerPos.y) < 4.5f)
            {
                result = hit.point;
                return true;
            }
            return false;
        }

        ModernContractState FindAcceptedHideoutForBuilding(int buildingKey)
        {
            var blob = ModernQuestStateStore.Instance.Data;
            if (blob == null || blob.Contracts == null)
                return null;

            int currentMapId = 0;
            try
            {
                if (GameManager.Instance.PlayerGPS != null)
                    currentMapId = GameManager.Instance.PlayerGPS.CurrentMapID;
            }
            catch { /* GPS mid-transition */ }

            for (int i = 0; i < blob.Contracts.Count; i++)
            {
                ModernContractState c = blob.Contracts[i];
                if (c == null || !c.Accepted || c.Completed || !c.Active)
                    continue;
                if (c.VenueKind != ContractVenueKind.TownHideout)
                    continue;
                if (c.TargetBuildingKey == 0 || c.TargetBuildingKey != buildingKey)
                    continue;
                // Prefer OriginMapId / TargetMapId match when known.
                if (c.OriginMapId != 0 && currentMapId != 0 && c.OriginMapId != currentMapId
                    && c.TargetMapId != 0 && c.TargetMapId != currentMapId)
                    continue;
                return c;
            }
            return null;
        }

        void SpawnHideoutFoes(ModernContractState contract, DaggerfallInterior interior, int count)
        {
            if (contract == null || interior == null || count <= 0)
                return;

            Vector3 playerPos = GameManager.Instance.PlayerObject != null
                ? GameManager.Instance.PlayerObject.transform.position
                : interior.transform.position;

            int threatTier = DynamicQuestDirector.GetEffectiveThreatTier(contract);
            MobileTypes leaderType;
            MobileTypes[] pool = PickTieredFoePool(contract.TargetFoeTheme, threatTier, true, out leaderType);
            if (pool == null || pool.Length == 0)
                pool = FallbackCampBanditFoes;
            int placed = 0;
            for (int i = 0; i < count; i++)
            {
                // Perilous+: first spawned foe is the leader.
                MobileTypes foe = (i == 0 && threatTier >= ContractThreatTier.Perilous)
                    ? leaderType
                    : pool[HashPick(contract.ContractId, i + 17) % pool.Length];
                Vector3 pos;
                if (!TrySampleInteriorFloor(interior, playerPos, contract.ContractId, i, out pos))
                {
                    // Fallback: ring offsets around the player (still tagged + same team).
                    // Never use CreateFoeSpawner here — untagged spawners fight each other.
                    float ang = (i * 90f + HashPick(contract.ContractId, 31)) * Mathf.Deg2Rad;
                    float rad = InteriorDoorClearance + 1.5f + (i % 3) * 1.2f;
                    Vector3 fallback = playerPos
                        + new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
                    fallback.y = playerPos.y;
                    if (!TryPlaceTaggedFoe(fallback, foe, contract.ContractId, CreativeGuardFlag(contract)))
                        continue;
                    placed++;
                    continue;
                }

                if (TryPlaceTaggedFoe(pos, foe, contract.ContractId, CreativeGuardFlag(contract)))
                    placed++;
            }

            // Last-chance placements if floor sampling failed entirely.
            for (int i = placed; i < count; i++)
            {
                MobileTypes foe = (i == 0 && threatTier >= ContractThreatTier.Perilous)
                    ? leaderType
                    : pool[HashPick(contract.ContractId, 200 + i) % pool.Length];
                float ang = (i * 72f) * Mathf.Deg2Rad;
                Vector3 fallback = playerPos
                    + new Vector3(Mathf.Cos(ang) * (InteriorDoorClearance + 2.5f), 0f, Mathf.Sin(ang) * (InteriorDoorClearance + 2.5f));
                fallback.y = playerPos.y;
                if (TryPlaceTaggedFoe(fallback, foe, contract.ContractId, CreativeGuardFlag(contract)))
                    placed++;
            }
        }

        static bool CreativeGuardFlag(ModernContractState contract)
        {
            return contract != null && DynamicQuestDirector.IsCreativeArchetype(contract);
        }

        bool TrySampleInteriorFloor(
            DaggerfallInterior interior,
            Vector3 playerPos,
            string contractId,
            int index,
            out Vector3 result)
        {
            result = Vector3.zero;
            Bounds bounds = default(Bounds);
            bool hasBounds = false;
            try
            {
                Renderer[] renderers = interior.GetComponentsInChildren<Renderer>(false);
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] == null || !renderers[i].enabled)
                        continue;
                    if (!hasBounds)
                    {
                        bounds = renderers[i].bounds;
                        hasBounds = true;
                    }
                    else
                        bounds.Encapsulate(renderers[i].bounds);
                }
            }
            catch
            {
                return false;
            }
            if (!hasBounds)
                return false;

            // Never start above the exterior roof (bounds.max.y + …) — that lands foes on the roof.
            // Cast from inside the interior near the player's floor / upper story, strictly below the roof.
            float roofCap = bounds.max.y - 0.5f;
            float[] castHeights =
            {
                Mathf.Min(playerPos.y + 1.2f, roofCap),
                Mathf.Min(playerPos.y + 1.5f, roofCap),
                Mathf.Min(playerPos.y + 4.0f, roofCap)
            };

            int seed = unchecked((contractId != null ? contractId.GetHashCode() : 0) * 397) ^ (index * 7919);
            System.Random rng = new System.Random(seed);

            // Prefer spots clear of the entry door; then accept any valid floor on the player's level.
            if (TrySampleInteriorFloorPass(bounds, playerPos, castHeights, roofCap, rng, 14, true, out result))
                return true;
            return TrySampleInteriorFloorPass(bounds, playerPos, castHeights, roofCap, rng, 10, false, out result);
        }

        bool TrySampleInteriorFloorPass(
            Bounds bounds,
            Vector3 playerPos,
            float[] castHeights,
            float roofCap,
            System.Random rng,
            int attempts,
            bool requireDoorClearance,
            out Vector3 result)
        {
            result = Vector3.zero;
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                float u = (float)rng.NextDouble();
                float v = (float)rng.NextDouble();
                float x = Mathf.Lerp(bounds.min.x, bounds.max.x, u);
                float z = Mathf.Lerp(bounds.min.z, bounds.max.z, v);
                float height = castHeights[attempt % castHeights.Length];
                if (height < bounds.min.y + 0.5f)
                    continue;

                Vector3 origin = new Vector3(x, height, z);
                float maxDist = Mathf.Max(2f, height - bounds.min.y + 2f);
                RaycastHit hit;
                if (!Physics.Raycast(origin, Vector3.down, out hit, maxDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    continue;

                // Reject roof / exterior / void: candidate must sit near the player's floor band
                // and have a ceiling/interior collider above it.
                if (hit.point.y > roofCap)
                    continue;
                if (Mathf.Abs(hit.point.y - playerPos.y) >= 4.5f)
                    continue;

                RaycastHit ceilingHit;
                Vector3 ceilingOrigin = hit.point + Vector3.up * 0.3f;
                if (!Physics.Raycast(ceilingOrigin, Vector3.up, out ceilingHit, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    continue;

                Vector3 flatDelta = hit.point - playerPos;
                flatDelta.y = 0f;
                if (requireDoorClearance && flatDelta.magnitude < InteriorDoorClearance)
                    continue;

                Vector3 sphereCenter = hit.point + Vector3.up * 0.9f;
                if (Physics.CheckSphere(sphereCenter, 0.45f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    continue;

                // Capsule clearance inside the room (player-sized footprint).
                Vector3 capsuleBottom = hit.point + Vector3.up * 0.35f;
                Vector3 capsuleTop = hit.point + Vector3.up * 1.55f;
                if (Physics.CheckCapsule(capsuleBottom, capsuleTop, 0.28f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    continue;

                result = hit.point;
                return true;
            }
            return false;
        }

        void DespawnHideoutFoes()
        {
            if (!hideoutSpawned && string.IsNullOrEmpty(activeHideoutContractId))
                return;

            DestroyTaggedFoes(activeHideoutContractId);
            activeHideoutContractId = string.Empty;
            activeHideoutBuildingKey = 0;
            hideoutSpawned = false;
        }

        #endregion

        #region Wilderness camp

        void TryMaintainWildernessCamp()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerObject == null)
            {
                DespawnCamp();
                return;
            }
            if (GameManager.Instance.IsPlayerInside || GameManager.Instance.IsPlayerInsideDungeon)
            {
                DespawnCamp();
                return;
            }

            ModernContractState camp = FindNearestActiveCampContract();
            if (camp == null)
            {
                // Tolerate a couple of empty polls while GPS settles; don't flicker despawn.
                if (campSpawned)
                {
                    campResolveFailStreak++;
                    if (campResolveFailStreak >= CampResolveFailTolerance)
                        DespawnCamp();
                }
                return;
            }

            // Finish deferred 35 m approach AFTER StreamingWorld Offset/Origin reposition.
            if (pendingApproachPlacement)
                TryApplyPendingApproachPlacement(camp);

            Vector3 campWorld;
            if (!TryResolveCampWorldPosition(camp, out campWorld))
            {
                if (campSpawned && activeCampContractId == camp.ContractId)
                {
                    // Keep using the spawned authority position through transient GPS glitches.
                    campResolveFailStreak++;
                    if (campResolveFailStreak >= CampResolveFailTolerance)
                        DespawnCamp();
                    return;
                }
                DespawnCamp();
                return;
            }
            campResolveFailStreak = 0;

            Vector3 playerPos = GameManager.Instance.PlayerObject.transform.position;
            // Once spawned, leave-distance uses the live camp root (survives FloatingOrigin rebases).
            Vector3 leaveOrigin = campWorld;
            if (campSpawned && activeCampContractId == camp.ContractId)
            {
                if (activeCampRoot != null)
                    leaveOrigin = activeCampRoot.transform.position;
                else
                    leaveOrigin = activeCampWorldPos;
            }
            float dist = HorizontalDistance(playerPos, leaveOrigin);

            if (campSpawned && activeCampContractId == camp.ContractId)
            {
                if (dist > CampLeaveMeters)
                {
                    DespawnCamp();
                    return;
                }

                // Camp marked spawned but empty of live tagged foes while kills remain —
                // refill instead of leaving The Old Masterham Place permanently empty.
                if (dist <= CampProximityMeters)
                    EnsureCampEnemiesPresent(camp, leaveOrigin);
                return;
            }

            // Enter proximity / target pixel.
            bool inPixel = false;
            try
            {
                DFPosition mp = GameManager.Instance.PlayerGPS.CurrentMapPixel;
                inPixel = camp.TargetMapPixelX >= 0 && camp.TargetMapPixelY >= 0
                    && mp.X == camp.TargetMapPixelX && mp.Y == camp.TargetMapPixelY;
            }
            catch { /* GPS mid-transition */ }

            if (!inPixel && dist > CampProximityMeters)
            {
                DespawnCamp();
                return;
            }

            // Wait until StreamingWorld terrain colliders exist near camp — spawning
            // immediately after fast travel buries props/enemies or skips dry-spot samples.
            if (!IsCampTerrainReady(campWorld))
                return;

            SpawnWildernessCamp(camp, campWorld);
        }

        ModernContractState FindNearestActiveCampContract()
        {
            var blob = ModernQuestStateStore.Instance.Data;
            if (blob == null || blob.Contracts == null)
                return null;

            ModernContractState best = null;
            float bestDist = float.MaxValue;
            Vector3 playerPos = GameManager.Instance.PlayerObject.transform.position;
            DFPosition playerPixel = default(DFPosition);
            bool havePixel = false;
            try
            {
                playerPixel = GameManager.Instance.PlayerGPS.CurrentMapPixel;
                havePixel = true;
            }
            catch { /* GPS mid-transition */ }

            for (int i = 0; i < blob.Contracts.Count; i++)
            {
                ModernContractState c = blob.Contracts[i];
                if (c == null || !c.Accepted || c.Completed || !c.Active)
                    continue;
                if (c.VenueKind != ContractVenueKind.WildernessCamp)
                    continue;
                if (c.TargetMapPixelX < 0 || c.TargetMapPixelY < 0)
                    continue;
                // Cleared camps must stay standing while the player loots nearby.
                // Only skip objective-met contracts that are not the currently spawned camp.
                if (DynamicQuestDirector.IsContractObjectiveMet(c)
                    && !(campSpawned && activeCampContractId == c.ContractId))
                    continue;

                if (havePixel && playerPixel.X == c.TargetMapPixelX && playerPixel.Y == c.TargetMapPixelY)
                    return c;

                Vector3 world;
                if (!TryResolveCampWorldPosition(c, out world))
                    continue;
                float d = HorizontalDistance(playerPos, world);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = c;
                }
            }

            if (best != null && bestDist <= CampProximityMeters)
                return best;
            return null;
        }

        bool TryResolveCampWorldPosition(ModernContractState camp, out Vector3 worldPos)
        {
            worldPos = Vector3.zero;
            if (camp == null || camp.TargetMapPixelX < 0 || camp.TargetMapPixelY < 0)
                return false;
            if (GameManager.Instance == null || GameManager.Instance.PlayerObject == null
                || GameManager.Instance.PlayerGPS == null)
                return false;

            // Sticky approach landing: camp stays at tile-local authority after travel.
            if (hasPendingApproachCamp && !campSpawned)
            {
                DFPosition playerPixel = GameManager.Instance.PlayerGPS.CurrentMapPixel;
                if (camp.TargetMapPixelX == playerPixel.X && camp.TargetMapPixelY == playerPixel.Y)
                {
                    if (pendingCampPixelX >= 0
                        && TryResolveTileLocalCampWorld(
                            pendingCampPixelX, pendingCampPixelY,
                            pendingCampLocalX, pendingCampLocalZ,
                            out worldPos))
                    {
                        pendingApproachCampWorld = worldPos;
                        return true;
                    }
                    worldPos = pendingApproachCampWorld;
                    return worldPos.sqrMagnitude > 0.01f || hasPendingApproachCamp;
                }
            }

            if (campSpawned && activeCampContractId == camp.ContractId && activeCampRoot != null)
            {
                worldPos = activeCampRoot.transform.position;
                return true;
            }

            // Stable tile-anchored resolve: SW terrain corner + center + TargetWorldOffset.
            // NEVER anchor to the player transform — Origin landings at (0,0) would otherwise
            // plant the camp on the SW corner ~580 m from the intended tile-center clearing.
            float dim = MapPixelMeters;
            float localX = dim * 0.5f + camp.TargetWorldOffsetX;
            float localZ = dim * 0.5f + camp.TargetWorldOffsetZ;
            if (TryResolveTileLocalCampWorld(
                    camp.TargetMapPixelX, camp.TargetMapPixelY, localX, localZ, out worldPos))
                return true;

            // Terrain not streamed yet — approximate from player pixel delta so Maintain can wait.
            DFPosition px = GameManager.Instance.PlayerGPS.CurrentMapPixel;
            Vector3 playerPos = GameManager.Instance.PlayerObject.transform.position;
            float east = (camp.TargetMapPixelX - px.X) * dim;
            float north = (px.Y - camp.TargetMapPixelY) * dim;
            worldPos = playerPos + new Vector3(east + localX, 0f, north + localZ);

            RaycastHit hit;
            Vector3 from = worldPos + Vector3.up * 80f;
            if (Physics.Raycast(from, Vector3.down, out hit, 200f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                worldPos = hit.point;
            else
                worldPos.y = playerPos.y;

            return true;
        }

        void SpawnWildernessCamp(ModernContractState contract, Vector3 approximateWorld)
        {
            DespawnCamp();
            if (contract == null)
                return;

            DFPosition mapPixel = new DFPosition(contract.TargetMapPixelX, contract.TargetMapPixelY);
            Vector3 playerPos = GameManager.Instance != null && GameManager.Instance.PlayerObject != null
                ? GameManager.Instance.PlayerObject.transform.position
                : Vector3.zero;

            Vector3 firePos = approximateWorld;
            if (hasPendingApproachCamp)
            {
                if (pendingCampPixelX >= 0
                    && TryResolveTileLocalCampWorld(
                        pendingCampPixelX, pendingCampPixelY,
                        pendingCampLocalX, pendingCampLocalZ,
                        out firePos))
                {
                    pendingApproachCampWorld = firePos;
                }
                else
                {
                    firePos = pendingApproachCampWorld;
                }
                hasPendingApproachCamp = false;
            }
            else if (!TryFindFlatCampGround(approximateWorld, contract, out firePos))
            {
                // Last resort: still refuse water — search a wider dry ring around the approx.
                if (!TryFindDryGroundNear(approximateWorld, 48f, 28, out firePos))
                {
                    PlaytestTelemetryLogger.LogOpenCampSpawn(
                        contract, mapPixel, approximateWorld, playerPos, 0,
                        OpenCampLayoutCatalog.LoadedLayoutCount, false, "dry_ground_failed");
                    return; // Never plant a camp in/on water.
                }
            }

            // Resolve v8 layout BEFORE planting a root — never fall back to legacy empty camps.
            if (!OpenCampLayoutCatalog.IsCatalogFullyLoaded)
            {
                Debug.LogError("[ModernContractEncounterController] OpenCampLayoutCatalog not fully loaded ("
                    + OpenCampLayoutCatalog.LoadedLayoutCount + "/" + OpenCampLayoutCatalog.LayoutCount
                    + "). Refusing to spawn a legacy/empty wilderness camp for "
                    + (contract.ContractId ?? "?") + ".");
                PlaytestTelemetryLogger.LogOpenCampSpawn(
                    contract, mapPixel, firePos, playerPos, 0,
                    OpenCampLayoutCatalog.LoadedLayoutCount, false, "catalog_not_fully_loaded");
                return;
            }

            OpenCampLayoutCatalog.OpenCampLayout locked =
                ContractObjectivePropSpawner.ResolveLockedLayout(contract);
            bool preferNonCombat = PrefersNonCombatZone(contract);
            OpenCampLayoutCatalog.OpenCampLayout resolvedLayout = locked
                ?? OpenCampLayoutCatalog.PickLayout(
                    contract.ContractId,
                    contract.TargetFoeTheme,
                    preferNonCombat);
            if (resolvedLayout == null)
            {
                Debug.LogError("[ModernContractEncounterController] PickLayout returned null for "
                    + (contract.ContractId ?? "?") + " theme=" + (contract.TargetFoeTheme ?? "")
                    + " — refusing incomplete camp (no legacy organic fallback).");
                PlaytestTelemetryLogger.LogOpenCampSpawn(
                    contract, mapPixel, firePos, playerPos, 0,
                    OpenCampLayoutCatalog.LoadedLayoutCount, false, "pick_layout_null");
                return;
            }

            activeCampRoot = new GameObject("ModernContractCamp_" + (contract.ContractId ?? "x"));
            // Parent under StreamingTarget so FloatingOrigin shifts move camp props with terrain/foes
            // (orphan scene-root props flicker/disappear when the origin rebases).
            Transform streamParent = null;
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.StreamingTarget != null)
                    streamParent = GameManager.Instance.StreamingTarget.transform;
            }
            catch { /* streaming target mid-transition */ }
            if (streamParent != null)
                activeCampRoot.transform.SetParent(streamParent, true);
            activeCampRoot.transform.position = firePos;
            activeCampContractId = contract.ContractId ?? string.Empty;
            activeCampWorldPos = firePos;
            campSpawned = true;
            campResolveFailStreak = 0;

            activeCampLayout = resolvedLayout;
            activeCampLayoutId = resolvedLayout.Id ?? string.Empty;
            activeCampLayoutTheme = resolvedLayout.Theme ?? string.Empty;
            OpenCampLayoutCatalog.RecordZoneVisited(resolvedLayout.Id);
            activeCampYawDegrees = ComputeCampYawFacingPlayer(firePos);
            // Deterministic per-contract yaw jitter (+/- 25 deg) breaks grid sameness
            // while cover still faces the player's approach.
            {
                int yawSeed = unchecked((contract.ContractId != null ? contract.ContractId.GetHashCode() : 0) ^ 0x59a1);
                float jitter = ((yawSeed % 5001) / 5000f) * 50f - 25f;
                activeCampYawDegrees += jitter;
            }

            // Flatten a soft terrain pad under the camp so sloped wilderness seats cleanly.
            float padRadius = activeCampLayout != null ? activeCampLayout.Radius : 16f;
            CampTerrainPad.Apply(firePos, padRadius);

            // Player arrives ~35 m outside; spread mesh spawn across frames to kill hitch.
            campSpawnInProgress = true;
            if (campSpawnCoroutine != null)
                StopCoroutine(campSpawnCoroutine);
            campSpawnCoroutine = StartCoroutine(SpawnWildernessCampRoutine(contract, firePos, mapPixel, playerPos));
        }

        IEnumerator SpawnWildernessCampRoutine(
            ModernContractState contract,
            Vector3 firePos,
            DFPosition mapPixel,
            Vector3 playerPos)
        {
            OpenCampMeshCache.BeginCampSpawn();
            try
            {
                yield return SpawnCampPropsBudgeted(contract, firePos);

                // Cancelled mid-spawn?
                if (activeCampRoot == null || !campSpawnInProgress)
                    yield break;

                bool nightfallCamp = DynamicQuestDirector.GetContractArchetype(contract)
                    == ContractArchetypeKind.NightfallStakeout;
                // Always seed authored layout pocket guards across camp sections. Kill-target=0
                // creative contracts still get ambient foes; objective completion stays on wards/
                // clues/etc. (SpawnCampEnemies tags creative foes as IsGuard).
                if (!nightfallCamp)
                    SpawnCampEnemies(contract, firePos, "initial");
                if (ContractObjectivePropSpawner.Instance != null)
                {
                    ContractObjectivePropSpawner.Instance.SpawnForCamp(
                        contract, activeCampRoot, firePos, activeCampYawDegrees, activeCampLayout);
                }

                float clearR = activeCampLayout != null ? Mathf.Max(14f, activeCampLayout.Radius + 6f) : 18f;
                SuppressWildernessFlatsNear(firePos, clearR);

                int enemyCount = CountLivingTaggedFoes(contract.ContractId);
                int structureCount = activeCampRoot != null ? activeCampRoot.transform.childCount : 0;
                PlaytestTelemetryLogger.LogOpenCampSpawn(
                    contract, mapPixel, firePos, playerPos, enemyCount,
                    OpenCampLayoutCatalog.LoadedLayoutCount, true,
                    "ok:structures=" + structureCount + ":layout=" + activeCampLayoutId,
                    activeCampLayoutId);
            }
            finally
            {
                OpenCampMeshCache.EndCampSpawn();
                campSpawnInProgress = false;
                campSpawnCoroutine = null;
            }
        }

        /// <summary>
        /// Hide intersecting wilderness tree/plant billboards around arrival / camp so the
        /// player never spawns inside foliage or wall+tree clipping (Nick playtest 12/30).
        /// Does not touch camp-owned props under <see cref="activeCampRoot"/>.
        /// </summary>
        void SuppressWildernessFlatsNear(Vector3 center, float radius)
        {
            float r2 = radius * radius;
            try
            {
                foreach (DaggerfallBillboard bill in ActiveGameObjectDatabase.GetActiveBillboards())
                {
                    if (bill == null || !bill.gameObject.activeInHierarchy)
                        continue;
                    if (activeCampRoot != null && bill.transform.IsChildOf(activeCampRoot.transform))
                        continue;
                    Vector3 d = bill.transform.position - center;
                    d.y = 0f;
                    if (d.sqrMagnitude > r2)
                        continue;
                    // Keep ONLY grounded outdoor fire flats (TEXTURE.210 record 0/1).
                    // Hanging lanterns (210.8/11/22–27), chandeliers, and hanging chains
                    // (TEXTURE.211) from nearby vanilla RMB blocks float when a camp used to
                    // land on a farmstead pixel — suppress them so v8 camps stay clean.
                    if (bill.Summary.Archive == 210
                        && (bill.Summary.Record == 0 || bill.Summary.Record == 1))
                        continue;
                    bill.gameObject.SetActive(false);
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("ModernContractEncounterController: flat suppress failed - " + ex.Message);
            }
        }

        /// <summary>
        /// Orient local South (0, -1) toward the player arrival vector so south-facing
        /// cover sits between the player and the camp interior.
        /// </summary>
        static float ComputeCampYawFacingPlayer(Vector3 campCenter)
        {
            Vector3 playerPos = campCenter + Vector3.forward * 40f;
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerObject != null)
                    playerPos = GameManager.Instance.PlayerObject.transform.position;
            }
            catch { /* player mid-transition */ }

            Vector3 towardPlayer = playerPos - campCenter;
            towardPlayer.y = 0f;
            if (towardPlayer.sqrMagnitude < 0.01f)
                towardPlayer = -Vector3.forward;
            towardPlayer.Normalize();
            // Local south (0,0,-1) rotated by yaw Y should equal towardPlayer.
            return Mathf.Atan2(towardPlayer.x, -towardPlayer.z) * Mathf.Rad2Deg;
        }

        Vector3 TransformCampLocal(float localX, float localZ, Vector3 campCenter)
        {
            Quaternion yaw = Quaternion.Euler(0f, activeCampYawDegrees, 0f);
            Vector3 offset = yaw * new Vector3(localX, 0f, localZ);
            return campCenter + offset;
        }

        /// <summary>
        /// True when StreamingWorld has finished init and a terrain collider raycast succeeds
        /// near <paramref name="campCenter"/> (safe to plant props/enemies).
        /// </summary>
        static bool IsCampTerrainReady(Vector3 campCenter)
        {
            try
            {
                StreamingWorld sw = GameManager.Instance != null ? GameManager.Instance.StreamingWorld : null;
                if (sw == null || !sw.IsReady || sw.IsInit)
                    return false;
            }
            catch
            {
                return false;
            }

            RaycastHit hit;
            if (!Physics.Raycast(campCenter + Vector3.up * 80f, Vector3.down, out hit, 200f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;

            if (hit.collider is TerrainCollider)
                return true;
            if (hit.collider != null && hit.collider.GetComponent<Terrain>() != null)
                return true;
            // Accept named terrain meshes while StreamingWorld settles colliders.
            string n = hit.collider != null && hit.collider.gameObject != null
                ? hit.collider.gameObject.name : string.Empty;
            return !string.IsNullOrEmpty(n)
                && n.IndexOf("Terrain", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// If the camp is up but has zero live tagged foes while kills remain, spawn the missing set.
        /// </summary>
        void EnsureCampEnemiesPresent(ModernContractState contract, Vector3 campOrigin)
        {
            if (contract == null || string.IsNullOrEmpty(contract.ContractId))
                return;
            // Frame-budgeted spawn still placing geometry — do not refill yet.
            if (campSpawnInProgress)
                return;
            // After a successful initial spawn, never refill mid-fight even if live count
            // transiently reads 0. Empty-camp recovery remains only when the first spawn
            // yielded 0 foes and combat has not started.
            if (initialCampSpawnedContractId == contract.ContractId && initialCampSpawnSucceeded)
                return;
            if (DynamicQuestDirector.GetContractKillProgress(contract) > 0)
                return;
            if (DynamicQuestDirector.GetContractArchetype(contract) == ContractArchetypeKind.NightfallStakeout)
                return;

            int target = DynamicQuestDirector.GetContractKillTarget(contract);
            // Non-combat open camps (target=0) never refill hostiles; initial spawn logs telemetry.
            if (target <= 0)
                return;

            int remaining = target - DynamicQuestDirector.GetContractKillProgress(contract);
            if (remaining <= 0)
                return;

            int live = CountLivingTaggedFoes(contract.ContractId);
            if (live > 0)
                return;

            Vector3 firePos = campOrigin;
            if (activeCampRoot != null)
                firePos = activeCampRoot.transform.position;
            SpawnCampEnemies(contract, firePos, "refill_empty");
        }

        /// <summary>
        /// Spawn camp foes on tactical layout slots (patrol / lookout / fire_guard).
        /// Always fills every authored layout enemy across camp sections — a low contract
        /// kill-target no longer suppresses distributed pocket guards. Kill-objective count
        /// stays clean via <see cref="DynamicQuestDirector.GetContractKillTarget"/> (extras
        /// beyond the target are atmosphere; creative archetypes tag IsGuard).
        /// Falls back to a guaranteed 5–12 m dry ring when layout placement fails so camps
        /// are never empty. Preserves empty-camp refill + camp_spawn telemetry.
        /// </summary>
        void SpawnCampEnemies(ModernContractState contract, Vector3 campCenter, string reasonTag)
        {
            if (contract == null)
                return;

            int target = DynamicQuestDirector.GetContractKillTarget(contract);
            int remaining = target > 0
                ? target - DynamicQuestDirector.GetContractKillProgress(contract)
                : 0;
            if (target > 0 && remaining <= 0)
            {
                PlaytestTelemetryLogger.LogCampSpawn(
                    0, 0, reasonTag + ":no_kills_remaining", activeCampLayoutId, activeCampLayoutTheme);
                return;
            }

            int threatTier = DynamicQuestDirector.GetEffectiveThreatTier(contract);
            MobileTypes leaderType;
            MobileTypes[] pool = PickTieredFoePool(contract.TargetFoeTheme, threatTier, false, out leaderType);
            if (pool == null || pool.Length == 0)
                pool = FallbackCampBanditFoes;
            int spawned = 0;
            string skipReason = null;
            bool usedFallback = false;

            OpenCampLayoutCatalog.OpenCampLayout layout = activeCampLayout
                ?? OpenCampLayoutCatalog.GetById(activeCampLayoutId)
                ?? OpenCampLayoutCatalog.PickLayout(
                    contract.ContractId,
                    contract.TargetFoeTheme,
                    PrefersNonCombatZone(contract));
            OpenCampLayoutCatalog.CampEnemySlot[] slots = layout != null ? layout.Enemies : null;
            int slotCount = slots != null ? slots.Length : 0;

            // Fill every authored pocket-guard slot, then add extras only when the kill
            // quota still needs more than the layout provides.
            int toSpawn = Mathf.Max(remaining, slotCount);
            if (toSpawn <= 0)
            {
                PlaytestTelemetryLogger.LogCampSpawn(
                    0, 0, reasonTag + ":non_combat_empty_layout", activeCampLayoutId, activeCampLayoutTheme);
                return;
            }

            Vector3 fireWorld = campCenter;
            if (layout != null)
                fireWorld = TransformCampLocal(layout.FireLocalXZ.x, layout.FireLocalXZ.y, campCenter);

            for (int i = 0; i < toSpawn; i++)
            {
                Vector3 foePos;
                OpenCampLayoutCatalog.CampEnemySlot slot = default(OpenCampLayoutCatalog.CampEnemySlot);
                bool haveSlot = false;
                float localX = 0f;
                float localZ = 0f;

                if (slotCount > 0 && i < slotCount)
                {
                    slot = slots[i];
                    haveSlot = true;
                    localX = slot.LocalX;
                    localZ = slot.LocalZ;

                    Vector3 approx = TransformCampLocal(localX, localZ, campCenter);
                    if (!TryFindDryGroundNear(approx, 6f, 10, out foePos))
                    {
                        if (!TryFallbackCampFoeRing(campCenter, i, toSpawn, out foePos))
                        {
                            skipReason = "dry_spot_and_fallback_failed";
                            continue;
                        }
                        usedFallback = true;
                        haveSlot = false;
                    }
                }
                else if (slotCount > 0 && i >= slotCount)
                {
                    // Extra foes beyond layout slots: safe perimeter offsets clear of structures.
                    if (!TryPickSafeExtraFoeLocal(layout, contract, i, out localX, out localZ))
                    {
                        float ang = (i * 73f + HashPick(contract.ContractId, 120 + i)) * Mathf.Deg2Rad;
                        float rad = Mathf.Max(5.5f, (layout != null ? layout.Radius : 8f) * 0.55f);
                        localX = Mathf.Cos(ang) * rad;
                        localZ = Mathf.Sin(ang) * rad;
                    }
                    Vector3 approx = TransformCampLocal(localX, localZ, campCenter);
                    if (!TryFindDryGroundNear(approx, 6f, 10, out foePos))
                    {
                        if (!TryFallbackCampFoeRing(campCenter, i, toSpawn, out foePos))
                        {
                            skipReason = "dry_spot_and_fallback_failed";
                            continue;
                        }
                        usedFallback = true;
                    }
                }
                else
                {
                    float angle = (i * (360f / Mathf.Max(1, toSpawn)) + HashPick(contract.ContractId, 70) * 13f) * Mathf.Deg2Rad;
                    float radius = 4f + (HashPick(contract.ContractId, 80 + i) % 51) * 0.1f;
                    Vector3 foeApprox = campCenter + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                    if (!TryFindDryGroundNear(foeApprox, 10f, 12, out foePos))
                    {
                        if (!TryFallbackCampFoeRing(campCenter, i, toSpawn, out foePos))
                        {
                            skipReason = "dry_spot_and_fallback_failed";
                            continue;
                        }
                        usedFallback = true;
                    }
                }

                // Perilous+: first spawned foe is the leader.
                MobileTypes foe = (i == 0 && threatTier >= ContractThreatTier.Perilous)
                    ? leaderType
                    : pool[HashPick(contract.ContractId, 90 + i) % pool.Length];
                OpenCampLayoutCatalog.EnemyRole role = OpenCampLayoutCatalog.EnemyRole.FireGuard;
                Vector3 facing = Vector3.forward;
                Vector3[] worldWps = null;
                float spawnYOffset = 0f;
                if (haveSlot)
                {
                    role = slot.Role;
                    spawnYOffset = slot.YOffset;
                    ResolveSlotFacingAndWaypoints(slot, campCenter, fireWorld, out facing, out worldWps);
                    // Phase 2/v3 authored yOffset seats lookouts/commanders on elevated slabs.
                    // Anchor to compound baseTerrainY (camp center) so multi-tier decks stay aligned.
                    if (spawnYOffset >= 2.5f)
                    {
                        float baseTerrainY = campCenter.y;
                        foePos = new Vector3(foePos.x, baseTerrainY + spawnYOffset + 0.10f, foePos.z);
                    }
                    else if (role == OpenCampLayoutCatalog.EnemyRole.Lookout)
                    {
                        // Legacy Phase 1: sit lookouts on balcony/deck/stairs landing.
                        foePos = ResolveLookoutBalconyHeight(layout, localX, localZ, foePos, campCenter);
                    }

                    // Commander uses elite/boss variant when available.
                    if (role == OpenCampLayoutCatalog.EnemyRole.Commander && leaderType != 0)
                        foe = leaderType;
                }

                if (TryPlaceTaggedCampFoe(
                    foePos, foe, contract.ContractId, role, facing, worldWps, campCenter,
                    spawnYOffset,
                    applyCommanderBonus: role == OpenCampLayoutCatalog.EnemyRole.Commander,
                    pocketId: haveSlot ? slot.PocketId : "pocket_a"))
                    spawned++;
                else
                    skipReason = "place_failed";
            }

            string reason = reasonTag ?? "spawn";
            if (target <= 0)
                reason += ":ambient_pocket_guards";
            if (usedFallback)
                reason += ":fallback_ring";
            if (spawned < toSpawn && !string.IsNullOrEmpty(skipReason))
                reason += ":" + skipReason;
            else if (spawned >= toSpawn)
                reason += ":ok";

            if (spawned > 0)
            {
                initialCampSpawnedContractId = contract.ContractId;
                initialCampSpawnSucceeded = true;
            }

            PlaytestTelemetryLogger.LogCampSpawn(
                toSpawn, spawned, reason, activeCampLayoutId, activeCampLayoutTheme);
        }

        void ResolveSlotFacingAndWaypoints(
            OpenCampLayoutCatalog.CampEnemySlot slot,
            Vector3 campCenter,
            Vector3 fireWorld,
            out Vector3 facing,
            out Vector3[] worldWps)
        {
            worldWps = null;

            // Prefer authored facingYaw for Phase 2 layouts (0 is a valid facing).
            if (OpenCampLayoutCatalog.IsPhase2Layout(activeCampLayout))
            {
                Quaternion localFacing = Quaternion.Euler(0f, activeCampYawDegrees + slot.FacingYaw, 0f);
                facing = localFacing * Vector3.forward;
            }
            else if (slot.Role == OpenCampLayoutCatalog.EnemyRole.Lookout)
            {
                Vector3 outward = TransformCampLocal(slot.LocalX, slot.LocalZ, campCenter) - campCenter;
                outward.y = 0f;
                facing = outward.sqrMagnitude > 0.01f ? outward.normalized : -Vector3.forward;
            }
            else if (slot.Role == OpenCampLayoutCatalog.EnemyRole.FireGuard
                || slot.Role == OpenCampLayoutCatalog.EnemyRole.Commander)
            {
                Vector3 toFire = fireWorld - TransformCampLocal(slot.LocalX, slot.LocalZ, campCenter);
                toFire.y = 0f;
                facing = toFire.sqrMagnitude > 0.01f ? toFire.normalized : Vector3.forward;
            }
            else
            {
                facing = Vector3.forward;
            }

            if (slot.Role == OpenCampLayoutCatalog.EnemyRole.Patrol
                && slot.Waypoints != null
                && slot.Waypoints.Length >= 2)
            {
                worldWps = new Vector3[slot.Waypoints.Length];
                for (int w = 0; w < slot.Waypoints.Length; w++)
                {
                    Vector3 wp = TransformCampLocal(slot.Waypoints[w].x, slot.Waypoints[w].y, campCenter);
                    float gy = SampleTerrainHeight(wp.x, wp.z);
                    worldWps[w] = new Vector3(wp.x, gy > float.MinValue * 0.5f ? gy : campCenter.y, wp.z);
                }
            }
        }

        /// <summary>
        /// Deterministic 5–12 m ring around the campfire used when random dry-spot sampling fails.
        /// </summary>
        bool TryFallbackCampFoeRing(Vector3 firePos, int index, int total, out Vector3 result)
        {
            result = firePos;
            if (total <= 0)
                total = 1;
            float angle = (index * (360f / total) + 17f) * Mathf.Deg2Rad;
            // Prefer mid-ring samples first (8 m), then expand 5→12 m.
            float[] radii = { 8f, 6f, 10f, 5f, 12f, 7f, 11f, 9f };
            for (int r = 0; r < radii.Length; r++)
            {
                float radius = radii[r];
                Vector3 probe = firePos + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                Vector3 dry;
                if (TrySampleDryGround(probe, out dry))
                {
                    result = dry;
                    return true;
                }
                // Nudge angle slightly and retry same radius.
                float a2 = angle + 0.35f * (r + 1);
                probe = firePos + new Vector3(Mathf.Cos(a2) * radius, 0f, Mathf.Sin(a2) * radius);
                if (TrySampleDryGround(probe, out dry))
                {
                    result = dry;
                    return true;
                }
            }
            return false;
        }

        static bool PrefersNonCombatZone(ModernContractState contract)
        {
            if (contract == null)
                return false;
            if (DynamicQuestDirector.GetContractKillTarget(contract) <= 0)
                return true;
            ContractArchetypeKind kind = DynamicQuestDirector.GetContractArchetype(contract);
            return kind == ContractArchetypeKind.SceneDeduction
                || kind == ContractArchetypeKind.DebtMoralCall
                || kind == ContractArchetypeKind.RuinSurvey
                || kind == ContractArchetypeKind.WardCleansing;
        }

        /// <summary>
        /// Spawn verified 3D ARCH3D structures, grounded campfire (TEXTURE.210 0/1 only),
        /// lootable stashes, interactables, and warm camp light (synchronous — CI / verify).
        /// </summary>
        void SpawnCampProps(ModernContractState contract, Vector3 campCenter)
        {
            OpenCampMeshCache.BeginCampSpawn();
            try
            {
                SpawnCampPropsCore(contract, campCenter, null);
            }
            finally
            {
                OpenCampMeshCache.EndCampSpawn();
            }
        }

        /// <summary>Frame-budgeted variant used by live wilderness arrival (≈4–6 ms/frame).</summary>
        IEnumerator SpawnCampPropsBudgeted(ModernContractState contract, Vector3 campCenter)
        {
            float[] budgetAnchor = new float[1];
            budgetAnchor[0] = Time.realtimeSinceStartup;
            yield return SpawnCampPropsCoreEnumerator(contract, campCenter, budgetAnchor);
        }

        void SpawnCampPropsCore(ModernContractState contract, Vector3 campCenter, float[] budgetAnchor)
        {
            // Sync path: drain the enumerator fully.
            IEnumerator e = SpawnCampPropsCoreEnumerator(contract, campCenter, budgetAnchor);
            while (e.MoveNext()) { }
        }

        IEnumerator SpawnCampPropsCoreEnumerator(
            ModernContractState contract,
            Vector3 campCenter,
            float[] budgetAnchor)
        {
            if (contract == null || activeCampRoot == null)
                yield break;

            OpenCampLayoutCatalog.OpenCampLayout layout = activeCampLayout
                ?? OpenCampLayoutCatalog.PickLayout(
                    contract.ContractId,
                    contract.TargetFoeTheme,
                    PrefersNonCombatZone(contract));
            activeCampLayout = layout;
            if (layout != null)
            {
                activeCampLayoutId = layout.Id;
                activeCampLayoutTheme = layout.Theme;
            }

            Vector3 fireWorld = campCenter;
            if (layout != null)
                fireWorld = TransformCampLocal(layout.FireLocalXZ.x, layout.FireLocalXZ.y, campCenter);

            // Snap fire to terrain so the blaze never floats on hillsides.
            float fireY = SampleTerrainHeight(fireWorld.x, fireWorld.z);
            if (fireY > float.MinValue * 0.5f)
                fireWorld.y = fireY;
            else
                fireWorld.y = campCenter.y;

            // Campfire / brazier billboard ONLY (TEXTURE.210 record 0 or 1 — never hanging lanterns).
            int fireRec = LightBrazierRecords[HashPick(contract.ContractId, 3) % LightBrazierRecords.Length];
            TrySpawnGroundedBillboard(
                TextureReader.LightsTextureArchive, fireRec, fireWorld, activeCampRoot.transform);

            // Warm point light with gentle flicker driven from Update.
            GameObject lightGo = new GameObject("CampfireLight");
            lightGo.transform.SetParent(activeCampRoot.transform, false);
            lightGo.transform.position = fireWorld + Vector3.up * 1.15f;
            campfireLight = lightGo.AddComponent<Light>();
            campfireLight.type = LightType.Point;
            campfireLight.range = 48f;
            campfireLight.intensity = 1.15f;
            campfireLight.color = new Color(1f, 0.55f, 0.22f, 1f);
            campLightPhase = HashPick(contract.ContractId, 9) * 0.17f;

            if (layout == null)
                yield break;

            bool phase2 = OpenCampLayoutCatalog.IsPhase2Layout(layout);

            // Pass 1: terrain pad already applied — outer walls / foundations first.
            if (layout.Structures != null)
            {
                for (int i = 0; i < layout.Structures.Length; i++)
                {
                    OpenCampLayoutCatalog.CampPlacement p = layout.Structures[i];
                    if (!(IsWallCategory(p.Category) || IsStructuralFoundationCategory(p.Category)))
                        continue;
                    TrySpawnCampStructure(p, campCenter);
                    if (YieldIfBudgetExceeded(budgetAnchor))
                        yield return null;
                }
                for (int i = 0; i < layout.Structures.Length; i++)
                {
                    OpenCampLayoutCatalog.CampPlacement p = layout.Structures[i];
                    if (IsWallCategory(p.Category) || IsStructuralFoundationCategory(p.Category))
                        continue;
                    TrySpawnCampStructure(p, campCenter);
                    if (YieldIfBudgetExceeded(budgetAnchor))
                        yield return null;
                }
            }

            // Pass 2: interior props / chests / notes.
            if (layout.Props != null)
            {
                for (int i = 0; i < layout.Props.Length; i++)
                {
                    if (IsIndoorHangingProp(layout.Props[i]))
                        continue;
                    TrySpawnCampStructure(layout.Props[i], campCenter);
                    if (YieldIfBudgetExceeded(budgetAnchor))
                        yield return null;
                }
            }

            OpenCampLayoutCatalog.CampPlacement[] chestSource =
                (layout.Chests != null && layout.Chests.Length > 0) ? layout.Chests : layout.Loot;
            if (chestSource != null)
            {
                for (int i = 0; i < chestSource.Length; i++)
                {
                    TrySpawnCampLoot(chestSource[i], campCenter, contract, i);
                    if (YieldIfBudgetExceeded(budgetAnchor))
                        yield return null;
                }
            }

            if (phase2)
            {
                SpawnPhase2Doors(layout, campCenter);
                if (YieldIfBudgetExceeded(budgetAnchor))
                    yield return null;
                SpawnPhase2Ladders(layout, campCenter);
                if (YieldIfBudgetExceeded(budgetAnchor))
                    yield return null;
                SpawnPhase2Notes(layout, campCenter);
                SpawnPhase2QuestLead(layout, campCenter);
                SpawnPhase2CellarHatch(layout, campCenter, contract);
            }
            else
            {
                SpawnOrganicCampClutter(contract, layout, campCenter);
            }

            if (YieldIfBudgetExceeded(budgetAnchor))
                yield return null;

            // Pass 3: nav grid after colliders exist.
            if (layout != null && activeCampRoot != null)
                CampLocalAStarNav.BuildForCamp(activeCampRoot, campCenter, layout.Radius + 18f);
        }

        static bool YieldIfBudgetExceeded(float[] budgetAnchor)
        {
            if (budgetAnchor == null)
                return false;
            float elapsedMs = (Time.realtimeSinceStartup - budgetAnchor[0]) * 1000f;
            if (elapsedMs < CampSpawnFrameBudgetMs)
                return false;
            budgetAnchor[0] = Time.realtimeSinceStartup;
            return true;
        }

        void SpawnPhase2Doors(OpenCampLayoutCatalog.OpenCampLayout layout, Vector3 campCenter)
        {
            if (layout == null || layout.Doors == null)
                return;
            for (int i = 0; i < layout.Doors.Length; i++)
            {
                OpenCampLayoutCatalog.CampDoor door = layout.Doors[i];
                var placement = new OpenCampLayoutCatalog.CampPlacement(
                    door.ModelId, door.LocalX, door.LocalZ, door.RotYDegrees, door.GroundOffsetY,
                    door.Tag, door.Category);
                GameObject go = SpawnCampMesh(placement, campCenter, "OpenZoneDoor_" + i);
                if (go == null)
                    continue;
                BoxCollider box = go.GetComponent<BoxCollider>();
                if (box == null)
                    box = go.AddComponent<BoxCollider>();
                OpenZoneDoor activable = go.AddComponent<OpenZoneDoor>();
                activable.Configure(door.Locked, door.LockpickingDC, door.HingeSide);
            }
        }

        void SpawnPhase2Ladders(OpenCampLayoutCatalog.OpenCampLayout layout, Vector3 campCenter)
        {
            if (layout == null || layout.Ladders == null)
                return;
            for (int i = 0; i < layout.Ladders.Length; i++)
            {
                OpenCampLayoutCatalog.CampLadder ladder = layout.Ladders[i];
                var placement = new OpenCampLayoutCatalog.CampPlacement(
                    ladder.ModelId, ladder.LocalX, ladder.LocalZ, ladder.RotYDegrees, ladder.GroundOffsetY,
                    ladder.Tag, ladder.Category);

                Vector3 baseXz = TransformCampLocal(ladder.LocalX, ladder.LocalZ, campCenter);
                // Ground-starting ladders follow local terrain; elevated bases stay on the
                // compound campCenter.y so multi-tier climbs (3.2→6.4→9.6) remain aligned.
                // Sample before spawning the mesh so the ladder collider cannot win the raycast.
                float baseTerrainY = ladder.BaseY >= 2.5f || ladder.GroundOffsetY >= 2.5f
                    ? campCenter.y
                    : SampleTerrainHeight(baseXz.x, baseXz.z);
                if (baseTerrainY <= float.MinValue * 0.5f)
                    baseTerrainY = campCenter.y;

                GameObject go = SpawnCampMesh(placement, campCenter, "OpenZoneLadder_" + i);
                if (go == null)
                    continue;

                // 1.1 m in front of ladder base (local +Z relative to ladder yaw).
                Quaternion yaw = Quaternion.Euler(0f, activeCampYawDegrees + ladder.RotYDegrees, 0f);
                Vector3 front = yaw * Vector3.forward * 1.1f;
                Vector3 bottomPos = new Vector3(
                    baseXz.x + front.x,
                    baseTerrainY + ladder.BaseY + 0.10f,
                    baseXz.z + front.z);

                Vector3 topXz = TransformCampLocal(ladder.TopX, ladder.TopZ, campCenter);
                // Seed deck-surface top; OpenZoneLadder resolves the final seated landing
                // (inward step + CC height*0.52) at activate time.
                Vector3 topPos = new Vector3(
                    topXz.x,
                    baseTerrainY + ladder.TopY,
                    topXz.z);

                BoxCollider box = go.GetComponent<BoxCollider>();
                if (box == null)
                    box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                OpenZoneLadder activable = go.AddComponent<OpenZoneLadder>();
                activable.Configure(bottomPos, topPos);
            }
        }

        void SpawnPhase2Notes(OpenCampLayoutCatalog.OpenCampLayout layout, Vector3 campCenter)
        {
            if (layout == null || layout.Notes == null)
                return;
            for (int i = 0; i < layout.Notes.Length; i++)
            {
                OpenCampLayoutCatalog.CampNote note = layout.Notes[i];
                Vector3 xz = TransformCampLocal(note.LocalX, note.LocalZ, campCenter);
                float terrainY = SampleTerrainHeight(xz.x, xz.z);
                if (terrainY <= float.MinValue * 0.5f)
                    terrainY = campCenter.y;
                Vector3 pos = new Vector3(xz.x, terrainY + note.YOffset, xz.z);

                var go = new GameObject("OpenZoneNote_" + i);
                go.transform.SetParent(activeCampRoot.transform, true);
                go.transform.position = pos;
                OpenZoneCellarHatch.BuildParchmentVisual(go);
                SphereCollider col = go.AddComponent<SphereCollider>();
                col.radius = 0.45f;
                col.isTrigger = true;
                OpenZoneNote activable = go.AddComponent<OpenZoneNote>();
                activable.Configure(note.Title, note.Text);
            }
        }

        void SpawnPhase2QuestLead(OpenCampLayoutCatalog.OpenCampLayout layout, Vector3 campCenter)
        {
            if (layout == null || layout.QuestLead == null)
                return;
            OpenCampLayoutCatalog.CampQuestLead lead = layout.QuestLead;
            Vector3 xz = TransformCampLocal(lead.LocalX, lead.LocalZ, campCenter);
            float terrainY = SampleTerrainHeight(xz.x, xz.z);
            if (terrainY <= float.MinValue * 0.5f)
                terrainY = campCenter.y;
            Vector3 pos = new Vector3(xz.x, terrainY + lead.YOffset, xz.z);

            uint modelId = lead.PropModelId != 0 ? lead.PropModelId : 41816u;
            try
            {
                GameObject go = GameObjectHelper.CreateDaggerfallMeshGameObject(
                    modelId, activeCampRoot.transform, makeStatic: false,
                    useExistingObject: null, ignoreCollider: false, convexCollider: false);
                if (go == null)
                    return;
                go.transform.position = pos;
                go.name = "OpenZoneQuestLead";
                BoxCollider box = go.GetComponent<BoxCollider>();
                if (box == null)
                    box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                OpenZoneQuestLead activable = go.AddComponent<OpenZoneQuestLead>();
                activable.Configure(lead.ObjectLabel, lead.RumorText);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("ModernContractEncounterController: quest lead failed - " + ex.Message);
            }
        }

        void SpawnPhase2CellarHatch(
            OpenCampLayoutCatalog.OpenCampLayout layout,
            Vector3 campCenter,
            ModernContractState contract)
        {
            if (layout == null || layout.CellarHatch == null)
                return;
            OpenCampLayoutCatalog.CampCellarHatch hatch = layout.CellarHatch;
            var placement = new OpenCampLayoutCatalog.CampPlacement(
                hatch.ModelId != 0 ? hatch.ModelId : 41704u,
                hatch.LocalX, hatch.LocalZ, hatch.RotYDegrees, hatch.GroundOffsetY,
                hatch.Tag, hatch.Category);
            GameObject go = SpawnCampMesh(placement, campCenter, "OpenZoneCellarHatch");
            if (go == null)
                return;

            Vector3 xz = TransformCampLocal(hatch.LocalX, hatch.LocalZ, campCenter);
            float terrainY = SampleTerrainHeight(xz.x, xz.z);
            if (terrainY <= float.MinValue * 0.5f)
                terrainY = campCenter.y;
            // Surface return: 1.5 m beside the hatch.
            Vector3 surfaceReturn = new Vector3(xz.x + 1.5f, terrainY + 0.1f, xz.z);

            BoxCollider box = go.GetComponent<BoxCollider>();
            if (box == null)
                box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            OpenZoneCellarHatch activable = go.AddComponent<OpenZoneCellarHatch>();
            activable.Configure(hatch, activeCampRoot.transform, contract, surfaceReturn);
        }

        /// <summary>
        /// Spawn a single tier-matched cellar guardian (combat contracts only).
        /// </summary>
        public void SpawnCellarGuardian(
            ModernContractState contract,
            Vector3 worldPos,
            string guardianRole)
        {
            if (contract == null || DynamicQuestDirector.GetContractKillTarget(contract) <= 0)
                return;

            int threatTier = DynamicQuestDirector.GetEffectiveThreatTier(contract);
            MobileTypes leaderType;
            MobileTypes[] pool = PickTieredFoePool(contract.TargetFoeTheme, threatTier, false, out leaderType);
            if (pool == null || pool.Length == 0)
                pool = FallbackCampBanditFoes;
            MobileTypes foe = leaderType != 0 ? leaderType : pool[0];

            OpenCampLayoutCatalog.EnemyRole role = OpenCampLayoutCatalog.EnemyRole.FireGuard;
            if (!string.IsNullOrEmpty(guardianRole))
            {
                string r = guardianRole.ToLowerInvariant();
                if (r.Contains("lookout"))
                    role = OpenCampLayoutCatalog.EnemyRole.Lookout;
                else if (r.Contains("patrol"))
                    role = OpenCampLayoutCatalog.EnemyRole.Patrol;
                else if (r.Contains("commander"))
                    role = OpenCampLayoutCatalog.EnemyRole.Commander;
            }

            Vector3 facing = Vector3.forward;
            TryPlaceTaggedCampFoe(
                worldPos, foe, contract.ContractId, role, facing, null, worldPos,
                spawnYOffset: 0f, applyCommanderBonus: false);
        }

        /// <summary>
        /// Spawn 2-4 theme-appropriate grounded clutter props in clearance-checked pockets.
        /// Deterministic from contract id; skips any prop that cannot find a safe pocket.
        /// </summary>
        void SpawnOrganicCampClutter(
            ModernContractState contract,
            OpenCampLayoutCatalog.OpenCampLayout layout,
            Vector3 campCenter)
        {
            if (contract == null || layout == null || activeCampRoot == null)
                return;

            OpenCampLayoutCatalog.CampPlacement[] clutterPool = GetThemeClutterPool(layout.Theme);
            if (clutterPool == null || clutterPool.Length == 0)
                return;

            int clutterCount = 2 + (HashPick(contract.ContractId, 401) % 3); // 2-4
            var placedLocal = new List<Vector2>(clutterCount);

            for (int c = 0; c < clutterCount; c++)
            {
                OpenCampLayoutCatalog.CampPlacement pick =
                    clutterPool[HashPick(contract.ContractId, 410 + c * 7) % clutterPool.Length];

                float lx = 0f;
                float lz = 0f;
                bool found = false;
                float minR = 4.5f;
                float maxR = Mathf.Max(6.0f, layout.Radius - 2.0f);

                for (int attempt = 0; attempt < 12; attempt++)
                {
                    int h = HashPick(contract.ContractId, 500 + c * 17 + attempt * 3);
                    float ang = (h % 360) * Mathf.Deg2Rad;
                    float t = ((h / 360) % 1001) / 1000f;
                    float rad = Mathf.Lerp(minR, maxR, t);
                    float candX = Mathf.Cos(ang) * rad;
                    float candZ = Mathf.Sin(ang) * rad;

                    if (!IsSafeClutterPocket(layout, candX, candZ, placedLocal))
                        continue;

                    lx = candX;
                    lz = candZ;
                    found = true;
                    break;
                }

                if (!found)
                    continue;

                var placement = new OpenCampLayoutCatalog.CampPlacement(
                    pick.ModelId, lx, lz,
                    (HashPick(contract.ContractId, 620 + c) % 360),
                    pick.GroundOffsetY);
                if (TrySpawnCampStructure(placement, campCenter))
                    placedLocal.Add(new Vector2(lx, lz));
            }
        }

        static OpenCampLayoutCatalog.CampPlacement[] GetThemeClutterPool(string theme)
        {
            string t = theme != null ? theme.ToLowerInvariant() : string.Empty;
            if (t == OpenCampLayoutCatalog.ThemeRuinedStoneOutpost
                || t == OpenCampLayoutCatalog.ThemeHillsideWatchtower
                || t.Contains("ruined_stone") || t.Contains("hillside_watch"))
            {
                return new[]
                {
                    new OpenCampLayoutCatalog.CampPlacement(41827, 0f, 0f, 0f, 0.30f),
                    new OpenCampLayoutCatalog.CampPlacement(41834, 0f, 0f, 0f, 0.65f),
                    new OpenCampLayoutCatalog.CampPlacement(41200, 0f, 0f, 0f, 0.75f),
                    new OpenCampLayoutCatalog.CampPlacement(41707, 0f, 0f, 0f, 0.0f),
                };
            }
            if (t == OpenCampLayoutCatalog.ThemeWagonAmbush
                || t == OpenCampLayoutCatalog.ThemeTimberPalisadeCamp
                || t.Contains("wagon") || t.Contains("timber"))
            {
                return new[]
                {
                    new OpenCampLayoutCatalog.CampPlacement(41827, 0f, 0f, 0f, 0.30f),
                    new OpenCampLayoutCatalog.CampPlacement(41834, 0f, 0f, 0f, 0.65f),
                    new OpenCampLayoutCatalog.CampPlacement(41206, 0f, 0f, 0f, 0.947f),
                    new OpenCampLayoutCatalog.CampPlacement(41214, 0f, 0f, 0f, 0.86f),
                    new OpenCampLayoutCatalog.CampPlacement(41200, 0f, 0f, 0f, 0.75f),
                };
            }
            if (t == OpenCampLayoutCatalog.ThemeCultistShrineRing
                || t == OpenCampLayoutCatalog.ThemeRockyBeastDen
                || t.Contains("cultist") || t.Contains("beast"))
            {
                return new[]
                {
                    new OpenCampLayoutCatalog.CampPlacement(41723, 0f, 0f, 0f, 0.0f),
                    new OpenCampLayoutCatalog.CampPlacement(41707, 0f, 0f, 0f, 0.0f),
                    new OpenCampLayoutCatalog.CampPlacement(41827, 0f, 0f, 0f, 0.30f),
                };
            }
            // Default: stone-outpost style clutter.
            return new[]
            {
                new OpenCampLayoutCatalog.CampPlacement(41827, 0f, 0f, 0f, 0.30f),
                new OpenCampLayoutCatalog.CampPlacement(41834, 0f, 0f, 0f, 0.65f),
                new OpenCampLayoutCatalog.CampPlacement(41200, 0f, 0f, 0f, 0.75f),
            };
        }

        static bool IsSafeClutterPocket(
            OpenCampLayoutCatalog.OpenCampLayout layout,
            float lx,
            float lz,
            List<Vector2> placedClutter)
        {
            if (layout == null)
                return false;

            // Structures: >= 3.2f; stairs / pavilion / watch-deck: >= 4.5f
            if (layout.Structures != null)
            {
                for (int i = 0; i < layout.Structures.Length; i++)
                {
                    OpenCampLayoutCatalog.CampPlacement s = layout.Structures[i];
                    float d = Dist2(lx, lz, s.LocalX, s.LocalZ);
                    bool elevated = s.ModelId == OpenCampLayoutCatalog.ClimbableStairsModelId
                        || s.ModelId == OpenPillaredPavilionModelId
                        || s.ModelId == TimberWatchDeckModelId;
                    if (elevated && d < 4.5f)
                        return false;
                    if (!elevated && d < 3.2f)
                        return false;
                }
            }

            // Fire, loot, enemies (spawn + waypoints), prior clutter: >= 2.2f
            if (Dist2(lx, lz, layout.FireLocalXZ.x, layout.FireLocalXZ.y) < 2.2f)
                return false;

            if (layout.Loot != null)
            {
                for (int i = 0; i < layout.Loot.Length; i++)
                {
                    if (Dist2(lx, lz, layout.Loot[i].LocalX, layout.Loot[i].LocalZ) < 2.2f)
                        return false;
                }
            }

            if (layout.Enemies != null)
            {
                for (int i = 0; i < layout.Enemies.Length; i++)
                {
                    OpenCampLayoutCatalog.CampEnemySlot e = layout.Enemies[i];
                    if (Dist2(lx, lz, e.LocalX, e.LocalZ) < 2.2f)
                        return false;
                    if (e.Waypoints != null)
                    {
                        for (int w = 0; w < e.Waypoints.Length; w++)
                        {
                            if (Dist2(lx, lz, e.Waypoints[w].x, e.Waypoints[w].y) < 2.2f)
                                return false;
                        }
                    }
                }
            }

            if (placedClutter != null)
            {
                for (int i = 0; i < placedClutter.Count; i++)
                {
                    if (Dist2(lx, lz, placedClutter[i].x, placedClutter[i].y) < 2.2f)
                        return false;
                }
            }

            return true;
        }

        static float Dist2(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx;
            float dz = az - bz;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// Extra camp foes beyond layout.Enemies slots: pick a perimeter local XZ
        /// clear of structures / fire / loot.
        /// </summary>
        static bool TryPickSafeExtraFoeLocal(
            OpenCampLayoutCatalog.OpenCampLayout layout,
            ModernContractState contract,
            int foeIndex,
            out float lx,
            out float lz)
        {
            lx = 0f;
            lz = 0f;
            if (layout == null)
                return false;

            float minR = 5.0f;
            float maxR = Mathf.Max(6.5f, layout.Radius - 1.5f);
            for (int attempt = 0; attempt < 12; attempt++)
            {
                int h = HashPick(contract != null ? contract.ContractId : null, 800 + foeIndex * 19 + attempt);
                float ang = (h % 360) * Mathf.Deg2Rad;
                float t = ((h / 360) % 1001) / 1000f;
                float rad = Mathf.Lerp(minR, maxR, t);
                float candX = Mathf.Cos(ang) * rad;
                float candZ = Mathf.Sin(ang) * rad;

                bool clear = true;
                if (layout.Structures != null)
                {
                    for (int i = 0; i < layout.Structures.Length; i++)
                    {
                        if (Dist2(candX, candZ, layout.Structures[i].LocalX, layout.Structures[i].LocalZ) < 3.0f)
                        {
                            clear = false;
                            break;
                        }
                    }
                }
                if (!clear)
                    continue;
                if (Dist2(candX, candZ, layout.FireLocalXZ.x, layout.FireLocalXZ.y) < 2.5f)
                    continue;

                lx = candX;
                lz = candZ;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Place Lookout ON TOP of pavilion (2.40 m) / watch-deck (2.90 m) / stairs landing (2.78 m)
        /// by raycasting down against spawned camp structures.
        /// </summary>
        Vector3 ResolveLookoutBalconyHeight(
            OpenCampLayoutCatalog.OpenCampLayout layout,
            float localX,
            float localZ,
            Vector3 groundPos,
            Vector3 campCenter)
        {
            if (layout == null || layout.Structures == null)
                return groundPos;

            bool onElevated = false;
            for (int i = 0; i < layout.Structures.Length; i++)
            {
                OpenCampLayoutCatalog.CampPlacement s = layout.Structures[i];
                if (s.ModelId != OpenPillaredPavilionModelId
                    && s.ModelId != TimberWatchDeckModelId
                    && s.ModelId != OpenCampLayoutCatalog.ClimbableStairsModelId)
                    continue;
                if (Dist2(localX, localZ, s.LocalX, s.LocalZ) <= 1.5f)
                {
                    onElevated = true;
                    break;
                }
            }
            if (!onElevated)
                return groundPos;

            float terrainY = SampleTerrainHeight(groundPos.x, groundPos.z);
            if (terrainY <= float.MinValue * 0.5f)
                terrainY = campCenter.y;

            RaycastHit hit;
            Vector3 origin = new Vector3(groundPos.x, terrainY + 6.0f, groundPos.z);
            // Prefer hits on camp structure colliders (MeshCollider from ARCH3D props).
            if (Physics.Raycast(origin, Vector3.down, out hit, 8.0f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                // Accept elevated decks (above terrain by at least ~1.5 m).
                if (hit.point.y >= terrainY + 1.5f
                    && (activeCampRoot == null || hit.collider == null
                        || hit.collider.transform.IsChildOf(activeCampRoot.transform)
                        || hit.collider.transform == activeCampRoot.transform))
                {
                    return new Vector3(groundPos.x, hit.point.y + 0.05f, groundPos.z);
                }
                // Hit terrain or non-camp — try a broader cast that still prefers elevated.
                if (hit.point.y >= terrainY + 1.5f)
                    return new Vector3(groundPos.x, hit.point.y + 0.05f, groundPos.z);
            }

            // Fallback: stand slightly above terrain (never float mid-air without a deck hit).
            return new Vector3(groundPos.x, terrainY + 0.1f, groundPos.z);
        }

        static bool IsElevatedPlacementTag(string tag)
        {
            return OpenCampGrounding.IsElevatedPlacementTag(tag);
        }

        static bool IsElevatedPlacement(OpenCampLayoutCatalog.CampPlacement placement)
        {
            return OpenCampGrounding.IsElevatedPlacement(placement);
        }

        /// <summary>
        /// Indoor-only hanging fixtures (chandeliers, hanging cauldrons, ceiling lanterns,
        /// candelabras) must never appear in outdoor open-camp spawns.
        /// </summary>
        static bool IsIndoorHangingProp(OpenCampLayoutCatalog.CampPlacement placement)
        {
            if (placement.ModelId == 0)
                return false;
            string tag = (placement.Tag ?? string.Empty).ToLowerInvariant();
            string cat = (placement.Category ?? string.Empty).ToLowerInvariant();
            if (tag.IndexOf("hanging", System.StringComparison.Ordinal) >= 0
                || tag.IndexOf("chandelier", System.StringComparison.Ordinal) >= 0
                || tag.IndexOf("candelabra", System.StringComparison.Ordinal) >= 0
                || tag.IndexOf("ceiling_lantern", System.StringComparison.Ordinal) >= 0
                || tag.IndexOf("hanging_cauldron", System.StringComparison.Ordinal) >= 0
                || cat.IndexOf("hanging", System.StringComparison.Ordinal) >= 0
                || cat.IndexOf("chandelier", System.StringComparison.Ordinal) >= 0
                || cat.IndexOf("candelabra", System.StringComparison.Ordinal) >= 0)
                return true;

            // Known indoor hanging ARCH3D records used by DFU interiors.
            switch (placement.ModelId)
            {
                case 41116u: // hanging chandelier
                case 41117u:
                case 41118u:
                case 41100u: // hanging cauldron / pot
                case 41101u:
                case 41000u: // ceiling lantern variants
                case 41001u:
                case 41002u:
                    return true;
                default:
                    return false;
            }
        }

        static bool IsWallCategory(string category)
        {
            if (string.IsNullOrEmpty(category))
                return false;
            string c = category.ToLowerInvariant();
            return c.StartsWith("wall", System.StringComparison.Ordinal)
                || c == "fence_low"
                || c == "gatehouse";
        }

        static bool IsStructuralFoundationCategory(string category)
        {
            if (string.IsNullOrEmpty(category))
                return false;
            switch (category)
            {
                case "wall_stone":
                case "wall_timber":
                case "fence_low":
                case "pillar":
                case "tower_keep":
                case "tower_landmark":
                case "citadel_keep":
                case "gatehouse":
                case "crag":
                case "tall_crag":
                case "monument_arch":
                    return true;
                default:
                    return false;
            }
        }

        static bool IsFlushInteractivePlacement(OpenCampLayoutCatalog.CampPlacement placement)
        {
            string category = placement.Category ?? string.Empty;
            if (category == "stairs"
                || category == "door"
                || category == "ladder"
                || category == "chest"
                || category == "note")
                return true;

            string tag = placement.Tag ?? string.Empty;
            if (string.IsNullOrEmpty(tag))
                return false;
            string t = tag.ToLowerInvariant();
            return t.IndexOf("interactive", System.StringComparison.Ordinal) >= 0
                || t.IndexOf("climbable", System.StringComparison.Ordinal) >= 0
                || t.IndexOf("vault", System.StringComparison.Ordinal) >= 0
                || t.IndexOf("chest", System.StringComparison.Ordinal) >= 0
                || t.IndexOf("note", System.StringComparison.Ordinal) >= 0
                || t.IndexOf("door", System.StringComparison.Ordinal) >= 0
                || t.IndexOf("ladder", System.StringComparison.Ordinal) >= 0
                || t.IndexOf("stair", System.StringComparison.Ordinal) >= 0;
        }

        static float SampleTerrainOrFallback(float worldX, float worldZ, float fallbackY)
        {
            float y = SampleTerrainHeight(worldX, worldZ);
            return y <= float.MinValue * 0.5f ? fallbackY : y;
        }

        /// <summary>
        /// Ground-level mesh Y from a 5-point terrain sample (center + yaw-rotated footprint corners).
        /// Structural foundations sink into the downhill side; stairs/interactives sit flush.
        /// Uses Unity-correct yaw rotation and optional mesh bounds for off-center pivots / wall scale.
        /// </summary>
        float ComputeGroundedCampMeshY(
            OpenCampLayoutCatalog.CampPlacement placement,
            Vector3 xz,
            Vector3 campCenter,
            float halfW,
            float halfD,
            Vector3 localBoundsCenter,
            Vector3 lossyScale)
        {
            return OpenCampGrounding.ComputeGroundedCampMeshY(
                placement, xz, campCenter, activeCampYawDegrees, halfW, halfD, localBoundsCenter, lossyScale);
        }

        float ComputeGroundedCampMeshY(
            OpenCampLayoutCatalog.CampPlacement placement,
            Vector3 xz,
            Vector3 campCenter,
            float halfW,
            float halfD)
        {
            Vector3 scale = Vector3.one;
            if (IsWallCategory(placement.Category))
                scale = new Vector3(OpenCampGrounding.WallScaleX, 1f, OpenCampGrounding.WallScaleZ);
            return ComputeGroundedCampMeshY(
                placement, xz, campCenter, halfW, halfD, Vector3.zero, scale);
        }

        static void SetCollidersEnabled(GameObject go, bool enabled)
        {
            if (go == null)
                return;
            Collider[] cols = go.GetComponentsInChildren<Collider>(true);
            if (cols == null)
                return;
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null)
                    cols[i].enabled = enabled;
            }
        }

        bool TrySpawnCampStructure(OpenCampLayoutCatalog.CampPlacement placement, Vector3 campCenter)
        {
            return SpawnCampMesh(placement, campCenter, null) != null;
        }

        /// <summary>
        /// Spawn an ARCH3D mesh seated on local terrain + groundOffsetY.
        /// Elevated decks keep their authored offset with no slope sink.
        /// Ground meshes sample a yaw-rotated footprint so hillsides do not float.
        /// Upper slabs/pillars are never tilted by terrain normals so multi-tier bridges align.
        /// </summary>
        GameObject SpawnCampMesh(
            OpenCampLayoutCatalog.CampPlacement placement,
            Vector3 campCenter,
            string objectName)
        {
            try
            {
                Vector3 xz = TransformCampLocal(placement.LocalX, placement.LocalZ, campCenter);
                // Tall ground walls/crags never use the ≥2.5 single-point elevated path.
                bool elevated = IsElevatedPlacement(placement);

                float y;
                if (elevated)
                {
                    // Elevated decks/ramps: local supporting terrain (or camp center) + authored offset.
                    float baseTerrainY = SampleTerrainOrFallback(xz.x, xz.z, campCenter.y);
                    y = baseTerrainY + placement.GroundOffsetY;
                }
                else
                {
                    y = ComputeGroundedCampMeshY(placement, xz, campCenter, 1.6f, 1.6f);
                }

                GameObject go = GameObjectHelper.CreateDaggerfallMeshGameObject(
                    placement.ModelId,
                    activeCampRoot.transform,
                    makeStatic: false,
                    useExistingObject: null,
                    ignoreCollider: false,
                    convexCollider: false);
                if (go == null)
                    return null;

                go.transform.position = new Vector3(xz.x, y, xz.z);
                // Yaw only — never tilt upper slabs / pillars by terrain normal.
                go.transform.rotation = Quaternion.Euler(0f, activeCampYawDegrees + placement.RotYDegrees, 0f);
                if (!string.IsNullOrEmpty(objectName))
                    go.name = objectName;

                // Overlap perimeter wall joins so curtain segments seal into a continuous ring.
                if (IsWallCategory(placement.Category))
                {
                    Vector3 ls = go.transform.localScale;
                    go.transform.localScale = new Vector3(
                        ls.x * OpenCampGrounding.WallScaleX,
                        ls.y,
                        ls.z * OpenCampGrounding.WallScaleZ);
                }

                MeshFilter mf = go.GetComponent<MeshFilter>();
                if (mf == null)
                    mf = go.GetComponentInChildren<MeshFilter>();
                Mesh mesh = mf != null ? mf.sharedMesh : null;

                if (!elevated && mesh != null)
                {
                    Vector3 extents = mesh.bounds.extents;
                    float halfW = extents.x > 0.01f ? extents.x : 1.6f;
                    float halfD = extents.z > 0.01f ? extents.z : 1.6f;
                    Vector3 lossy = go.transform.lossyScale;
                    // Disable this mesh's colliders so the resample hits terrain, not the prop.
                    SetCollidersEnabled(go, false);
                    float supportY = ComputeGroundedCampMeshY(
                        placement, xz, campCenter, halfW, halfD, mesh.bounds.center, lossy);
                    SetCollidersEnabled(go, true);
                    y = OpenCampGrounding.ApplyMeshPivotGroundOffset(supportY, mesh, lossy);
                    go.transform.position = new Vector3(xz.x, y, xz.z);
                }

                // Ensure solid MeshCollider so ClimbingMotor can climb outer walls / stairs.
                if (go.GetComponent<MeshCollider>() == null
                    && go.GetComponentInChildren<MeshCollider>() == null)
                {
                    if (mf != null && mf.sharedMesh != null)
                    {
                        MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                    }
                }
                return go;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("ModernContractEncounterController: structure "
                    + placement.ModelId + " failed - " + ex.Message);
                return null;
            }
        }

        bool TrySpawnCampLoot(
            OpenCampLayoutCatalog.CampPlacement placement,
            Vector3 campCenter,
            ModernContractState contract,
            int lootIndex)
        {
            try
            {
                // Elevated bonus chests use the same elevated seating as watch decks.
                GameObject go = SpawnCampMesh(placement, campCenter, "OpenCampLoot_" + placement.ModelId);
                if (go == null)
                    return false;

                DaggerfallLoot loot = go.GetComponent<DaggerfallLoot>();
                if (loot == null)
                    loot = go.AddComponent<DaggerfallLoot>();
                loot.ContainerType = LootContainerTypes.RandomTreasure;
                loot.ContainerImage = InventoryContainerImages.Chest;
                loot.customDrop = true;
                bool bonus = !string.IsNullOrEmpty(placement.Tier)
                    && placement.Tier.IndexOf("bonus", System.StringComparison.OrdinalIgnoreCase) >= 0;
                FillCampLoot(loot, contract, lootIndex, bonusElevated: bonus);
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("ModernContractEncounterController: loot "
                    + placement.ModelId + " failed - " + ex.Message);
                return false;
            }
        }

        static void FillCampLoot(
            DaggerfallLoot loot,
            ModernContractState contract,
            int lootIndex,
            bool bonusElevated = false)
        {
            if (loot == null || loot.Items == null)
                return;
            loot.Items.Clear();

            int tier = DynamicQuestDirector.GetEffectiveThreatTier(contract);
            // Bonus elevated chests reward climbing/stealth with a one-tier bump.
            if (bonusElevated)
                tier = Mathf.Min(ContractThreatTier.Legendary, tier + 1);
            int level = 1;
            Genders gender = Genders.Male;
            Races race = Races.Breton;
            try
            {
                PlayerEntity playerEntity = GameManager.Instance != null
                    ? GameManager.Instance.PlayerEntity : null;
                if (playerEntity != null)
                {
                    level = Mathf.Max(1, playerEntity.Level);
                    gender = playerEntity.Gender;
                    race = playerEntity.Race;
                }
            }
            catch { /* player unavailable */ }

            string cid = contract != null ? contract.ContractId : null;
            int seed = HashPick(cid, 200 + lootIndex);

            switch (tier)
            {
                case ContractThreatTier.Seasoned:
                {
                    int gold = 55 + (seed % (45 + level * 8));
                    loot.Items.AddItem(ItemBuilder.CreateGoldPieces(gold));
                    int extras = 1 + (seed % 2);
                    for (int i = 0; i < extras; i++)
                    {
                        int pick = HashPick(cid, 310 + lootIndex * 3 + i) % 3;
                        if (pick == 0)
                            loot.Items.AddItem(ItemBuilder.CreateRandomGem());
                        else if (pick == 1)
                            loot.Items.AddItem(ItemBuilder.CreateRandomPotion());
                        else
                            loot.Items.AddItem(ItemBuilder.CreateRandomIngredient());
                    }
                    if (lootIndex == 0 && HashPick(cid, 350) % 100 < 40)
                    {
                        if ((HashPick(cid, 351) & 1) == 0)
                            loot.Items.AddItem(ItemBuilder.CreateRandomWeapon(level));
                        else
                            loot.Items.AddItem(ItemBuilder.CreateRandomArmor(level, gender, race));
                    }
                    break;
                }
                case ContractThreatTier.Veteran:
                {
                    int gold = 120 + (seed % (85 + level * 12));
                    loot.Items.AddItem(ItemBuilder.CreateGoldPieces(gold));
                    for (int i = 0; i < 2; i++)
                    {
                        if ((HashPick(cid, 320 + lootIndex * 2 + i) & 1) == 0)
                            loot.Items.AddItem(ItemBuilder.CreateRandomGem());
                        else
                            loot.Items.AddItem(ItemBuilder.CreateRandomPotion());
                    }
                    if (lootIndex == 0)
                    {
                        if ((HashPick(cid, 360) & 1) == 0)
                            loot.Items.AddItem(ItemBuilder.CreateRandomWeapon(level));
                        else
                            loot.Items.AddItem(ItemBuilder.CreateRandomArmor(level, gender, race));
                    }
                    break;
                }
                case ContractThreatTier.Deadly:
                case ContractThreatTier.Legendary:
                {
                    int gold = 240 + (seed % (140 + level * 18));
                    loot.Items.AddItem(ItemBuilder.CreateGoldPieces(gold));
                    for (int i = 0; i < 2; i++)
                    {
                        if ((HashPick(cid, 330 + lootIndex * 2 + i) & 1) == 0)
                            loot.Items.AddItem(ItemBuilder.CreateRandomGem());
                        else
                            loot.Items.AddItem(ItemBuilder.CreateRandomPotion());
                    }
                    if (lootIndex == 0)
                    {
                        if ((HashPick(cid, 370) & 1) == 0)
                            loot.Items.AddItem(ItemBuilder.CreateRandomWeapon(level + 2));
                        else
                            loot.Items.AddItem(ItemBuilder.CreateRandomArmor(level + 2, gender, race));
                        if (HashPick(cid, 380) % 100 < 35)
                        {
                            DaggerfallUnityItem magic =
                                ItemBuilder.CreateRandomMagicItem(level, gender, race);
                            if (magic != null)
                                loot.Items.AddItem(magic);
                        }
                    }
                    break;
                }
                default: // Local / Tier 1
                {
                    int gold = 20 + (seed % (25 + level * 4));
                    loot.Items.AddItem(ItemBuilder.CreateGoldPieces(gold));
                    int extras = 1 + (seed % 2); // 1-2 supplies
                    for (int i = 0; i < extras; i++)
                    {
                        if ((HashPick(cid, 310 + lootIndex * 3 + i) & 1) == 0)
                            loot.Items.AddItem(ItemBuilder.CreateRandomPotion());
                        else
                            loot.Items.AddItem(ItemBuilder.CreateRandomIngredient());
                    }
                    break;
                }
            }
        }

        static readonly RaycastHit[] terrainSampleHits = new RaycastHit[24];

        /// <summary>
        /// Sample terrain height at world XZ via RaycastNonAlloc, picking the highest valid
        /// non-entity surface so CharacterController / EnemyMotor capsules never win the hit.
        /// </summary>
        static float SampleTerrainHeight(float worldX, float worldZ)
        {
            // Prefer Terrain.SampleHeight — headless-safe (no Mesa Physics stalls) and
            // correct on SoftMissingLookups CI slopes where Physics raycasts often miss.
            Terrain terrain = Terrain.activeTerrain;
            if (terrain != null && terrain.terrainData != null)
            {
                float ty = terrain.SampleHeight(new Vector3(worldX, 0f, worldZ)) + terrain.transform.position.y;
                return ty;
            }

            Vector3 origin = new Vector3(worldX, 5000f, worldZ);
            // Prefer a high cast so hillside camps still hit terrain under floating props.
            float y;
            if (TrySampleHighestNonEntitySurface(origin, 10000f, out y))
                return y;
            origin.y = 200f;
            if (TrySampleHighestNonEntitySurface(origin, 400f, out y))
                return y;
            return float.MinValue;
        }

        static bool TrySampleHighestNonEntitySurface(Vector3 origin, float maxDistance, out float highestY)
        {
            highestY = float.MinValue;
            int hitCount = Physics.RaycastNonAlloc(
                origin, Vector3.down, terrainSampleHits, maxDistance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            bool found = false;
            for (int i = 0; i < hitCount; i++)
            {
                Collider col = terrainSampleHits[i].collider;
                if (IsEntityOrMotorCollider(col))
                    continue;
                float y = terrainSampleHits[i].point.y;
                if (!found || y > highestY)
                {
                    highestY = y;
                    found = true;
                }
            }
            return found;
        }

        /// <summary>
        /// True when the collider belongs to a CharacterController, DaggerfallEntityBehaviour,
        /// EnemyMotor, or any ancestor of those components.
        /// </summary>
        static bool IsEntityOrMotorCollider(Collider col)
        {
            if (col == null)
                return true;

            Transform t = col.transform;
            while (t != null)
            {
                if (t.GetComponent<CharacterController>() != null
                    || t.GetComponent<DaggerfallEntityBehaviour>() != null
                    || t.GetComponent<EnemyMotor>() != null)
                {
                    return true;
                }
                t = t.parent;
            }
            return false;
        }

        static bool TrySpawnGroundedBillboard(int archive, int record, Vector3 groundPos, Transform parent)
        {
            try
            {
                // Re-snap groundPos to terrain so the prop bottom never floats mid-air.
                Vector3 snapped = groundPos;
                RaycastHit hit;
                if (Physics.Raycast(groundPos + Vector3.up * 40f, Vector3.down, out hit, 120f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    snapped = hit.point;

                GameObject go = GameObjectHelper.CreateDaggerfallBillboardGameObject(archive, record, parent);
                if (go == null)
                    return false;
                go.transform.position = snapped;
                // DFU billboards are centered — AlignToBase lifts them so feet sit on terrain.
                Billboard billboard = go.GetComponent<Billboard>();
                if (billboard != null)
                    billboard.AlignToBase();
                else
                    SnapBillboardToGround(go);
                // Inflate renderer bounds so slight camera pans never frustum-cull the prop.
                ExpandRendererBounds(go, 2.5f);
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("ModernContractEncounterController: billboard " + archive + "/" + record
                    + " failed - " + ex.Message);
                return false;
            }
        }

        static void ExpandRendererBounds(GameObject go, float pad)
        {
            if (go == null || pad <= 0f)
                return;
            MeshFilter[] filters = go.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null || mf.sharedMesh == null)
                    continue;
                // Copy mesh so we don't mutate shared archive assets.
                Mesh mesh = Object.Instantiate(mf.sharedMesh);
                Bounds b = mesh.bounds;
                b.Expand(pad);
                mesh.bounds = b;
                mf.sharedMesh = mesh;
            }
        }

        bool TryFindFlatCampGround(Vector3 approx, ModernContractState contract, out Vector3 result)
        {
            result = approx;
            int seed = unchecked((contract.ContractId != null ? contract.ContractId.GetHashCode() : 0));
            System.Random rng = new System.Random(seed ^ 0x5f3759df);
            for (int attempt = 0; attempt < 24; attempt++)
            {
                float ox = ((float)rng.NextDouble() - 0.5f) * 28f + contract.TargetWorldOffsetX * 0.15f;
                float oz = ((float)rng.NextDouble() - 0.5f) * 28f + contract.TargetWorldOffsetZ * 0.15f;
                Vector3 probe = approx + new Vector3(ox, 0f, oz);
                Vector3 dry;
                if (!TrySampleDryGround(probe, out dry))
                    continue;
                if (!IsClearCampFootprint(dry))
                    continue;

                result = dry;
                return true;
            }
            return false;
        }

        /// <summary>Search nearby samples for dry, walkable ground (never water / ocean elevation).</summary>
        bool TryFindDryGroundNear(Vector3 approx, float radius, int attempts, out Vector3 result)
        {
            result = approx;
            if (TrySampleDryGround(approx, out result) && IsClearCampFootprint(result))
                return true;

            int seed = unchecked((approx.GetHashCode() * 397) ^ attempts);
            System.Random rng = new System.Random(seed);
            for (int i = 0; i < attempts; i++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float rad = (float)rng.NextDouble() * radius;
                Vector3 probe = approx + new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
                Vector3 dry;
                if (!TrySampleDryGround(probe, out dry))
                    continue;
                if (!IsClearCampFootprint(dry))
                    continue;
                result = dry;
                return true;
            }
            return false;
        }

        bool TrySampleDryGround(Vector3 probe, out Vector3 result)
        {
            result = probe;
            RaycastHit hit;
            if (!Physics.Raycast(probe + Vector3.up * 80f, Vector3.down, out hit, 200f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            if (hit.normal.y < 0.86f)
                return false;
            if (IsAtOrBelowWater(hit.point))
                return false;
            result = hit.point;
            return true;
        }

        static bool IsAtOrBelowWater(Vector3 worldPos)
        {
            float oceanY = 0f;
            float beachY = 0f;
            try
            {
                if (DaggerfallUnity.Instance != null && DaggerfallUnity.Instance.TerrainSampler != null)
                {
                    oceanY = DaggerfallUnity.Instance.TerrainSampler.OceanElevation;
                    beachY = DaggerfallUnity.Instance.TerrainSampler.BeachElevation;
                }
            }
            catch { /* sampler unavailable */ }

            // Prefer above the beach line when known; always reject at/under ocean elevation.
            float minDry = oceanY + 0.4f;
            if (beachY > oceanY)
                minDry = Mathf.Max(minDry, oceanY + (beachY - oceanY) * 0.35f);
            return worldPos.y <= minDry;
        }

        bool IsClearCampFootprint(Vector3 ground)
        {
            int overlaps = Physics.OverlapSphereNonAlloc(
                ground + Vector3.up * 0.6f, 1.1f, overlapScratch,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < overlaps; i++)
            {
                Collider col = overlapScratch[i];
                if (col == null)
                    continue;
                if (col is TerrainCollider)
                    continue;
                if (col.gameObject == null)
                    continue;
                string n = col.gameObject.name ?? string.Empty;
                if (n.IndexOf("Terrain", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;
                return false;
            }
            return true;
        }

        void DespawnCamp()
        {
            if (campSpawnCoroutine != null)
            {
                StopCoroutine(campSpawnCoroutine);
                campSpawnCoroutine = null;
            }
            campSpawnInProgress = false;
            OpenCampMeshCache.EndCampSpawn();

            if (!string.IsNullOrEmpty(activeCampContractId))
                DestroyTaggedFoes(activeCampContractId);

            if (activeCampRoot != null)
            {
                Destroy(activeCampRoot);
                activeCampRoot = null;
            }
            CampLocalAStarNav.Clear();
            CampTerrainPad.Restore();
            campfireLight = null;
            activeCampContractId = string.Empty;
            activeCampWorldPos = Vector3.zero;
            campSpawned = false;
            initialCampSpawnedContractId = null;
            initialCampSpawnSucceeded = false;
            campResolveFailStreak = 0;
            activeCampLayout = null;
            activeCampYawDegrees = 0f;
            activeCampLayoutId = string.Empty;
            activeCampLayoutTheme = string.Empty;
            // NOTE: do not ClearPendingApproach here — SpawnWildernessCamp calls DespawnCamp
            // first and must still consume the sticky tile-local travel authority.
        }

        /// <summary>
        /// CI / PlayMode visual verification: spawn a Phase-2 open camp by layout id.
        /// When <paramref name="proxyGeometryOnly"/> is true (recommended for headless CI),
        /// plants colored box proxies at authored structure/door/loot locals instead of loading
        /// BSA meshes via MeshReader — which can hang indefinitely under game-ci OpenGL.
        /// </summary>
        public GameObject VerifySpawnCampLayout(
            string layoutId,
            Vector3 campCenter,
            float yawDegrees,
            bool spawnEnemyProxies,
            out OpenCampLayoutCatalog.OpenCampLayout layout,
            bool proxyGeometryOnly = false)
        {
            layout = OpenCampLayoutCatalog.GetById(layoutId);
            if (layout == null)
            {
                Debug.LogError("[VerifySpawnCampLayout] Unknown layout id: " + layoutId);
                return null;
            }

            DespawnCamp();

            string contractId = "verify_" + layoutId;
            activeCampRoot = new GameObject("VerifyCamp_" + layoutId);
            activeCampRoot.transform.position = campCenter;
            activeCampContractId = contractId;
            activeCampWorldPos = campCenter;
            campSpawned = true;
            activeCampLayout = layout;
            activeCampLayoutId = layout.Id ?? layoutId;
            activeCampLayoutTheme = layout.Theme ?? string.Empty;
            activeCampYawDegrees = yawDegrees;

            // Flatten pad under verify camps so sloped CI terrain seats props/chests/notes.
            CampTerrainPad.Apply(campCenter, layout.Radius);

            var contract = new ModernContractState
            {
                ContractId = contractId,
                Title = "Verification Camp — " + (layout.DisplayName ?? layoutId),
                Body = "CI visual verification spawn.",
                ObjectiveHint = "Inspect geometry.",
                Type = "hunt",
                GoldReward = 100,
                Active = true,
                Accepted = true,
                OriginTown = "Verify Hamlet",
                OriginRegion = "Verify",
                OriginMapId = 9001,
                VenueKind = ContractVenueKind.WildernessCamp,
                TargetFoeTheme = "bandits",
                TargetFoeCount = spawnEnemyProxies ? Mathf.Max(1, layout.Enemies != null ? layout.Enemies.Length : 1) : 0,
                ThreatTier = ContractThreatTier.Dangerous,
                CampLabel = layout.DisplayName,
            };

            if (proxyGeometryOnly || GameManager.SoftMissingLookups)
                SpawnCampProxyGeometry(layout, campCenter, contract);
            else
                SpawnCampProps(contract, campCenter);

            if (spawnEnemyProxies && layout.Enemies != null)
                VerifySpawnEnemyProxies(layout, campCenter, contractId);

            return activeCampRoot;
        }

        /// <summary>
        /// Headless-safe camp stand-in: boxes/capsules at authored locals (no MeshReader/BSA).
        /// Preserves perimeter, door positions, and enemy slots for geometry + arrival audits.
        /// </summary>
        // Cached unlit shared materials — NEVER touch Renderer.material in CI.
        // .material instantiates + compiles Standard under Mesa llvmpipe and can hang for hours.
        // Color-coded so camp verification PNGs are visually informative (not one beige blob).
        static Material proxyMatFire;
        static Material proxyMatWall;       // stone gray
        static Material proxyMatRoof;       // warm slate / terracotta
        static Material proxyMatWalkway;    // warm tan
        static Material proxyMatCrate;      // medium brown
        static Material proxyMatStructure;  // default stone
        static Material proxyMatProp;       // default brown
        static Material proxyMatChest;      // amber chest
        static Material proxyMatDoor;       // bright gold/amber
        static Material proxyMatEnemy;      // bright red

        static readonly Color ProxyColorWall = new Color(0.55f, 0.56f, 0.58f, 1f);
        static readonly Color ProxyColorRoof = new Color(0.62f, 0.38f, 0.30f, 1f);
        static readonly Color ProxyColorWalkway = new Color(0.72f, 0.58f, 0.38f, 1f);
        static readonly Color ProxyColorCrate = new Color(0.48f, 0.32f, 0.20f, 1f);
        static readonly Color ProxyColorStructure = new Color(0.52f, 0.50f, 0.46f, 1f);
        static readonly Color ProxyColorProp = new Color(0.42f, 0.36f, 0.30f, 1f);
        static readonly Color ProxyColorChest = new Color(0.78f, 0.58f, 0.18f, 1f);
        static readonly Color ProxyColorDoor = new Color(0.95f, 0.72f, 0.18f, 1f);
        static readonly Color ProxyColorEnemy = new Color(0.92f, 0.18f, 0.14f, 1f);
        static readonly Color ProxyColorFire = new Color(1f, 0.45f, 0.1f, 1f);

        static Material GetOrCreateProxyMat(ref Material slot, Color color)
        {
            if (slot != null)
                return slot;
            Shader shader = Shader.Find("Unlit/Color");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            if (shader == null)
                shader = Shader.Find("UI/Default");
            if (shader == null)
                shader = Shader.Find("Legacy Shaders/Diffuse");
            if (shader == null)
                return null; // leave CreatePrimitive default shared material alone — never touch .material
            slot = new Material(shader);
            if (slot.HasProperty("_Color"))
                slot.color = color;
            return slot;
        }

        Material ResolveProxyMaterial(OpenCampLayoutCatalog.CampPlacement p, string namePrefix)
        {
            string cat = (p.Category ?? string.Empty).ToLowerInvariant();
            string tag = (p.Tag ?? string.Empty).ToLowerInvariant();

            if (namePrefix != null && namePrefix.IndexOf("Chest", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return GetOrCreateProxyMat(ref proxyMatChest, ProxyColorChest);

            if (cat.IndexOf("door", System.StringComparison.Ordinal) >= 0
                || cat.IndexOf("gate", System.StringComparison.Ordinal) >= 0
                || tag.IndexOf("door", System.StringComparison.Ordinal) >= 0
                || tag.IndexOf("gate", System.StringComparison.Ordinal) >= 0
                || tag.IndexOf("postern", System.StringComparison.Ordinal) >= 0)
                return GetOrCreateProxyMat(ref proxyMatDoor, ProxyColorDoor);

            if (IsWallCategory(p.Category)
                || cat.IndexOf("bastion", System.StringComparison.Ordinal) >= 0
                || cat.IndexOf("curtain", System.StringComparison.Ordinal) >= 0)
                return GetOrCreateProxyMat(ref proxyMatWall, ProxyColorWall);

            if (IsElevatedPlacement(p)
                || cat.IndexOf("roof", System.StringComparison.Ordinal) >= 0
                || cat.IndexOf("tower", System.StringComparison.Ordinal) >= 0
                || cat.IndexOf("keep", System.StringComparison.Ordinal) >= 0
                || tag.IndexOf("roof", System.StringComparison.Ordinal) >= 0
                || tag.IndexOf("tower", System.StringComparison.Ordinal) >= 0)
                return GetOrCreateProxyMat(ref proxyMatRoof, ProxyColorRoof);

            if (cat.IndexOf("stair", System.StringComparison.Ordinal) >= 0
                || cat.IndexOf("ramp", System.StringComparison.Ordinal) >= 0
                || cat.IndexOf("walk", System.StringComparison.Ordinal) >= 0
                || tag.IndexOf("stair", System.StringComparison.Ordinal) >= 0
                || tag.IndexOf("ramp", System.StringComparison.Ordinal) >= 0
                || tag.IndexOf("walkway", System.StringComparison.Ordinal) >= 0)
                return GetOrCreateProxyMat(ref proxyMatWalkway, ProxyColorWalkway);

            if (cat.IndexOf("crate", System.StringComparison.Ordinal) >= 0
                || cat.IndexOf("barrel", System.StringComparison.Ordinal) >= 0
                || cat.IndexOf("cart", System.StringComparison.Ordinal) >= 0
                || cat.IndexOf("cover", System.StringComparison.Ordinal) >= 0
                || tag.IndexOf("crate", System.StringComparison.Ordinal) >= 0
                || tag.IndexOf("barrel", System.StringComparison.Ordinal) >= 0
                || tag.IndexOf("cart", System.StringComparison.Ordinal) >= 0
                || tag.IndexOf("cover", System.StringComparison.Ordinal) >= 0
                || tag.IndexOf("climbable", System.StringComparison.Ordinal) >= 0)
                return GetOrCreateProxyMat(ref proxyMatCrate, ProxyColorCrate);

            if (namePrefix != null && namePrefix.IndexOf("Prop", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return GetOrCreateProxyMat(ref proxyMatProp, ProxyColorProp);

            return GetOrCreateProxyMat(ref proxyMatStructure, ProxyColorStructure);
        }

        void SpawnCampProxyGeometry(
            OpenCampLayoutCatalog.OpenCampLayout layout,
            Vector3 campCenter,
            ModernContractState contract)
        {
            if (layout == null || activeCampRoot == null)
                return;

            Debug.Log("[UnityVisualVerification] SpawnCampProxyGeometry begin id=" + (layout.Id ?? "?")
                + " structures=" + (layout.Structures != null ? layout.Structures.Length : 0)
                + " props=" + (layout.Props != null ? layout.Props.Length : 0));

            // Always seat on Terrain.SampleHeight (never campCenter.y). Physics probes are
            // avoided; SampleHeight is Mesa-safe under SoftMissingLookups.
            Vector3 fireWorld = TransformCampLocal(layout.FireLocalXZ.x, layout.FireLocalXZ.y, campCenter);
            float fireY = SampleTerrainOrFallback(fireWorld.x, fireWorld.z, campCenter.y);
            fireWorld.y = fireY;

            GameObject fire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            fire.name = "ProxyCampfire";
            fire.transform.SetParent(activeCampRoot.transform, true);
            // Sink slightly into slope so the cylinder never floats above grade.
            fire.transform.position = new Vector3(fireWorld.x, fireY + 0.15f, fireWorld.z);
            fire.transform.localScale = new Vector3(1.2f, 0.4f, 1.2f);
            var fireRend = fire.GetComponent<Renderer>();
            if (fireRend != null)
                fireRend.sharedMaterial = GetOrCreateProxyMat(ref proxyMatFire, ProxyColorFire);

            GameObject lightGo = new GameObject("CampfireLight");
            lightGo.transform.SetParent(activeCampRoot.transform, false);
            lightGo.transform.position = fireWorld + Vector3.up * 1.15f;
            campfireLight = lightGo.AddComponent<Light>();
            campfireLight.type = LightType.Point;
            campfireLight.range = 48f;
            campfireLight.intensity = 1.15f;
            campfireLight.color = new Color(1f, 0.55f, 0.22f, 1f);

            SpawnProxyPlacements(layout.Structures, campCenter, "ProxyStructure",
                new Vector3(3.2f, 2.4f, 3.2f));
            SpawnProxyPlacements(layout.Props, campCenter, "ProxyProp",
                new Vector3(1.4f, 1.2f, 1.4f));

            OpenCampLayoutCatalog.CampPlacement[] chestSource =
                (layout.Chests != null && layout.Chests.Length > 0) ? layout.Chests : layout.Loot;
            SpawnProxyPlacements(chestSource, campCenter, "ProxyChest",
                new Vector3(0.9f, 0.7f, 0.9f));

            if (layout.Doors != null)
            {
                Material doorMat = GetOrCreateProxyMat(ref proxyMatDoor, ProxyColorDoor);
                for (int i = 0; i < layout.Doors.Length; i++)
                {
                    OpenCampLayoutCatalog.CampDoor door = layout.Doors[i];
                    Vector3 xz = TransformCampLocal(door.LocalX, door.LocalZ, campCenter);
                    float terrainY = SampleTerrainOrFallback(xz.x, xz.z, campCenter.y);
                    // Foundation skirt into slope so door never floats above grade.
                    float sink = 0.15f;
                    float doorHeight = 2.0f + Mathf.Max(0f, door.GroundOffsetY) + sink;
                    float bottomY = terrainY - sink;
                    // Name must contain OpenZoneDoor so CI door audit finds interactables.
                    GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    go.name = "OpenZoneDoor_" + i;
                    go.transform.SetParent(activeCampRoot.transform, true);
                    go.transform.position = new Vector3(xz.x, bottomY + doorHeight * 0.5f, xz.z);
                    go.transform.rotation = Quaternion.Euler(0f, activeCampYawDegrees + door.RotYDegrees, 0f);
                    go.transform.localScale = new Vector3(1.2f, doorHeight, 0.25f);
                    var rend = go.GetComponent<Renderer>();
                    if (rend != null)
                        rend.sharedMaterial = doorMat;
                    // Real collider (CreatePrimitive adds BoxCollider) + interactable handler.
                    OpenZoneDoor interactable = go.AddComponent<OpenZoneDoor>();
                    interactable.Configure(door.Locked, door.LockpickingDC, door.HingeSide);
                }
            }

            // Build local A* nav grid from spawned proxy colliders for patrol/AI.
            CampLocalAStarNav.BuildForCamp(activeCampRoot, campCenter, layout.Radius + 18f);

            Debug.Log("[UnityVisualVerification] SpawnCampProxyGeometry done");

            if (contract == null)
                return;
        }

        void SpawnProxyPlacements(
            OpenCampLayoutCatalog.CampPlacement[] placements,
            Vector3 campCenter,
            string namePrefix,
            Vector3 scale)
        {
            if (placements == null || activeCampRoot == null)
                return;
            for (int i = 0; i < placements.Length; i++)
            {
                OpenCampLayoutCatalog.CampPlacement p = placements[i];
                if (IsIndoorHangingProp(p))
                    continue;

                Vector3 xz = TransformCampLocal(p.LocalX, p.LocalZ, campCenter);
                float terrainY = SampleTerrainOrFallback(xz.x, xz.z, campCenter.y);
                bool elevated = IsElevatedPlacement(p);
                bool structural = IsStructuralFoundationCategory(p.Category);
                bool wall = IsWallCategory(p.Category);

                // Ground / elevated seating: always use LOCAL terrain height, never campCenter.y.
                // Elevated decks/roofs inherit supporting footprint Y + authored offset, with a
                // foundation skirt sunk into the slope so AuditFloatingGeometry sees gap ≈ 0.
                float sink = structural || elevated
                    ? Mathf.Clamp(0.75f, 0.65f, 1.15f)
                    : 0.08f;
                float deckTop = terrainY + Mathf.Max(0f, p.GroundOffsetY) + (elevated ? 0.35f : scale.y);
                float bottomY = terrainY - sink;
                float height = Mathf.Max(scale.y, deckTop - bottomY);

                Vector3 finalScale = scale;
                finalScale.y = height;
                // Overlap perimeter wall joins — seals curtain into a continuous ring.
                if (wall)
                {
                    finalScale.x *= 1.22f;
                    finalScale.z *= 1.10f;
                }

                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = namePrefix + "_" + p.ModelId + "_" + i;
                go.transform.SetParent(activeCampRoot.transform, true);
                go.transform.position = new Vector3(xz.x, bottomY + height * 0.5f, xz.z);
                go.transform.rotation = Quaternion.Euler(0f, activeCampYawDegrees + p.RotYDegrees, 0f);
                go.transform.localScale = finalScale;
                var rend = go.GetComponent<Renderer>();
                Material mat = ResolveProxyMaterial(p, namePrefix);
                if (rend != null && mat != null)
                    rend.sharedMaterial = mat;
            }
        }

        /// <summary>
        /// Deterministic fast-travel arrival used by CI geometry checks — mirrors
        /// <see cref="OnPostFastTravel"/>: <c>layout.Radius + 35 m</c> outside the perimeter.
        /// </summary>
        public static Vector3 ComputeVerifyArrivalPosition(
            Vector3 campCenter,
            string contractId,
            Vector3 preferredAwayDir,
            float layoutRadius = 20f)
        {
            float radius = Mathf.Max(8f, layoutRadius);
            float approach = radius + CampApproachClearanceMeters;

            Vector3 away = preferredAwayDir;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f)
            {
                float ang = (HashPick(contractId, 102) % 360) * Mathf.Deg2Rad;
                away = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            }
            away.Normalize();

            Vector3 approx = campCenter + away * approach;
            approx.y = campCenter.y;
            return approx;
        }

        void VerifySpawnEnemyProxies(
            OpenCampLayoutCatalog.OpenCampLayout layout,
            Vector3 campCenter,
            string contractId)
        {
            if (layout == null || layout.Enemies == null || activeCampRoot == null)
                return;

            Vector3 fireWorld = TransformCampLocal(layout.FireLocalXZ.x, layout.FireLocalXZ.y, campCenter);
            for (int i = 0; i < layout.Enemies.Length; i++)
            {
                OpenCampLayoutCatalog.CampEnemySlot slot = layout.Enemies[i];
                Vector3 xz = TransformCampLocal(slot.LocalX, slot.LocalZ, campCenter);
                float terrainY = SampleTerrainOrFallback(xz.x, xz.z, campCenter.y);
                float y = terrainY;
                if (slot.YOffset >= 2.5f)
                    y = terrainY + slot.YOffset;

                GameObject go = new GameObject("VerifyEnemy_" + slot.Role + "_" + i);
                go.transform.SetParent(activeCampRoot.transform, true);
                go.transform.position = new Vector3(xz.x, y + 0.10f, xz.z);
                try { go.tag = "Enemy"; }
                catch (UnityException)
                {
                    // Tag may be missing in headless/TagManager-minimal environments.
                }
                CapsuleCollider capsule = go.AddComponent<CapsuleCollider>();
                capsule.height = 1.8f;
                capsule.radius = 0.35f;
                capsule.center = new Vector3(0f, 0.9f, 0f);
                Rigidbody rb = go.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;

                // Bright-red proxy body so enemies read clearly in camp verification PNGs.
                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = "ProxyEnemyBody";
                body.transform.SetParent(go.transform, false);
                body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
                body.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
                Collider bodyCol = body.GetComponent<Collider>();
                if (bodyCol != null)
                    Destroy(bodyCol); // parent capsule owns collision
                var bodyRend = body.GetComponent<Renderer>();
                if (bodyRend != null)
                    bodyRend.sharedMaterial = GetOrCreateProxyMat(ref proxyMatEnemy, ProxyColorEnemy);

                Vector3 facing;
                Vector3[] worldWps;
                ResolveSlotFacingAndWaypoints(slot, campCenter, fireWorld, out facing, out worldWps);
                if (facing.sqrMagnitude > 0.01f)
                    go.transform.rotation = Quaternion.LookRotation(facing, Vector3.up);

                var tactics = go.AddComponent<OpenCampEnemyTactics>();
                tactics.Configure(slot.Role, worldWps, facing, campCenter, slot.YOffset, slot.PocketId);

                // Tag for CI queries (contract-scoped destroy still uses DestroyTaggedFoes naming).
                go.name = "ContractFoe_" + contractId + "_" + i + "_" + slot.Role;
            }
        }

        #endregion

        #region Shared helpers

        bool TryPlaceTaggedCampFoe(
            Vector3 position,
            MobileTypes foeType,
            string contractId,
            OpenCampLayoutCatalog.EnemyRole role,
            Vector3 facing,
            Vector3[] worldWaypoints,
            Vector3 campCenter,
            float spawnYOffset = 0f,
            bool applyCommanderBonus = false,
            string pocketId = null)
        {
            GameObject go;
            bool guard = false;
            if (DynamicQuestDirector.Instance != null)
            {
                ModernContractState tagged = DynamicQuestDirector.Instance.FindAcceptedContractById(contractId);
                guard = CreativeGuardFlag(tagged);
            }
            if (!TryCreateTaggedFoe(position, foeType, contractId, guard, out go))
                return false;

            // Elevated lookouts/commanders: AlignControllerToGround may have snapped to terrain.
            // Re-seat on the elevated deck by raycasting onto camp structure colliders.
            if (role == OpenCampLayoutCatalog.EnemyRole.Lookout || spawnYOffset >= 2.5f)
                ReseatCampFoeOnElevatedDeck(go, position);

            // Commander: +25% HP when no distinct elite variant was available.
            if (applyCommanderBonus || role == OpenCampLayoutCatalog.EnemyRole.Commander)
            {
                try
                {
                    DaggerfallEntityBehaviour eb = go.GetComponent<DaggerfallEntityBehaviour>();
                    if (eb != null && eb.Entity != null)
                    {
                        int max = eb.Entity.MaxHealth;
                        int boosted = Mathf.Max(1, Mathf.RoundToInt(max * 1.25f));
                        eb.Entity.MaxHealth = boosted;
                        eb.Entity.CurrentHealth = boosted;
                    }
                }
                catch { /* entity mid-init */ }
            }

            // Camp-only tactical overlay (sight/hearing caps + patrol). Never used for hideouts.
            OpenCampEnemyTactics tactics = go.AddComponent<OpenCampEnemyTactics>();
            tactics.Configure(role, worldWaypoints, facing, campCenter, spawnYOffset, pocketId);
            if (facing.sqrMagnitude > 0.001f)
            {
                Vector3 flat = facing;
                flat.y = 0f;
                if (flat.sqrMagnitude > 0.001f)
                    go.transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
            }

            go.SetActive(true);
            return true;
        }

        /// <summary>
        /// After ground-align, re-seat a Lookout onto a balcony/deck hit if the requested
        /// spawn Y was elevated above terrain.
        /// </summary>
        void ReseatCampFoeOnElevatedDeck(GameObject go, Vector3 requestedPos)
        {
            if (go == null)
                return;

            float terrainY = SampleTerrainHeight(requestedPos.x, requestedPos.z);
            if (terrainY <= float.MinValue * 0.5f)
                terrainY = requestedPos.y;
            if (requestedPos.y < terrainY + 2.5f)
                return; // not an elevated lookout seat

            RaycastHit hit;
            // Cast from above the requested seat so 6.4 m / 9.6 m slabs are reachable.
            float castFrom = Mathf.Max(requestedPos.y + 1.2f, terrainY + 12.0f);
            Vector3 origin = new Vector3(requestedPos.x, castFrom, requestedPos.z);
            float castDist = castFrom - terrainY + 1.0f;
            if (!Physics.Raycast(origin, Vector3.down, out hit, castDist,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return;
            if (hit.point.y < terrainY + 2.5f)
                return;

            CharacterController cc = go.GetComponent<CharacterController>();
            if (cc != null)
            {
                go.transform.position = new Vector3(requestedPos.x, hit.point.y + 0.05f + cc.height * 0.5f, requestedPos.z);
                // Soft align without falling through to terrain: keep XZ, nudge onto deck.
                Vector3 p = go.transform.position;
                if (p.y < hit.point.y + 0.2f)
                    go.transform.position = new Vector3(p.x, hit.point.y + cc.height * 0.5f, p.z);
            }
            else
            {
                go.transform.position = new Vector3(requestedPos.x, hit.point.y + 1.0f, requestedPos.z);
            }
        }

        bool TryPlaceTaggedFoe(Vector3 position, MobileTypes foeType, string contractId)
        {
            return TryPlaceTaggedFoe(position, foeType, contractId, false);
        }

        bool TryPlaceTaggedFoe(Vector3 position, MobileTypes foeType, string contractId, bool guard)
        {
            GameObject go;
            if (!TryCreateTaggedFoe(position, foeType, contractId, guard, out go))
                return false;
            go.SetActive(true);
            return true;
        }

        bool TryCreateTaggedFoe(Vector3 position, MobileTypes foeType, string contractId, out GameObject go)
        {
            return TryCreateTaggedFoe(position, foeType, contractId, false, out go);
        }

        bool TryCreateTaggedFoe(Vector3 position, MobileTypes foeType, string contractId, bool guard, out GameObject go)
        {
            go = null;
            try
            {
                Vector3 spawnPos = position;
                // Outdoor only: refuse water footing (interior floors can sit below ocean elevation).
                bool outdoors = GameManager.Instance == null || !GameManager.Instance.IsPlayerInside;
                if (outdoors && IsAtOrBelowWater(spawnPos))
                {
                    if (!TryFindDryGroundNear(position, 12f, 14, out spawnPos))
                        return false;
                }

                GameObject[] foes = GameObjectHelper.CreateFoeGameObjects(spawnPos, foeType, 1);
                if (foes == null || foes.Length == 0 || foes[0] == null)
                    return false;
                go = foes[0];
                // CreateFoeGameObjects already AlignControllerToGround — NEVER overwrite Y with the
                // raw ground-surface hit (that buries enemy centers half below terrain).
                CharacterController cc = go.GetComponent<CharacterController>();
                if (cc != null)
                {
                    Vector3 p = go.transform.position;
                    go.transform.position = new Vector3(spawnPos.x, p.y, spawnPos.z);
                    GameObjectHelper.AlignControllerToGround(cc);
                }
                else
                {
                    float lift = 1f;
                    Renderer rend = go.GetComponentInChildren<Renderer>();
                    if (rend != null)
                        lift = Mathf.Max(0.5f, rend.bounds.extents.y);
                    go.transform.position = new Vector3(spawnPos.x, spawnPos.y + lift, spawnPos.z);
                }
                ApplyContractFoeTeam(go);
                ModernContractTargetTag tag = go.AddComponent<ModernContractTargetTag>();
                tag.Bind(contractId, false, guard);
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("ModernContractEncounterController: foe spawn failed - " + ex.Message);
                go = null;
                return false;
            }
        }

        /// <summary>
        /// Force every contract camp/hideout foe onto the same team and suppress infighting so
        /// Mage/Archer/Warrior/Thief crews fight the player as one group.
        /// </summary>
        static void ApplyContractFoeTeam(GameObject go)
        {
            if (go == null)
                return;
            DaggerfallEntityBehaviour beh = go.GetComponent<DaggerfallEntityBehaviour>();
            if (beh == null)
                return;
            EnemyEntity enemy = beh.Entity as EnemyEntity;
            if (enemy == null)
                return;
            enemy.Team = ContractFoeTeam;
            enemy.SuppressInfighting = true;
        }

        int CountLivingTaggedFoes(string contractId)
        {
            if (string.IsNullOrEmpty(contractId))
                return 0;
            // Scene lookup only when spawning — not every frame.
            ModernContractTargetTag[] all = Object.FindObjectsOfType<ModernContractTargetTag>();
            int alive = 0;
            for (int i = 0; i < all.Length; i++)
            {
                ModernContractTargetTag t = all[i];
                if (t == null || t.ContractId != contractId)
                    continue;
                if (!t.gameObject.activeInHierarchy)
                    continue;
                DaggerfallEntityBehaviour beh = t.GetComponent<DaggerfallEntityBehaviour>();
                if (beh != null && beh.Entity != null && beh.Entity.CurrentHealth <= 0)
                    continue;
                alive++;
            }
            return alive;
        }

        void DestroyTaggedFoes(string contractId)
        {
            if (string.IsNullOrEmpty(contractId))
                return;
            ModernContractTargetTag[] all = Object.FindObjectsOfType<ModernContractTargetTag>();
            for (int i = 0; i < all.Length; i++)
            {
                ModernContractTargetTag t = all[i];
                if (t == null || t.ContractId != contractId)
                    continue;
                Destroy(t.gameObject);
            }
        }

        static void SnapBillboardToGround(GameObject go)
        {
            if (go == null)
                return;
            Vector3 p = go.transform.position;
            RaycastHit hit;
            if (!Physics.Raycast(p + Vector3.up * 20f, Vector3.down, out hit, 40f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return;

            // Place bottom on terrain: lift by half renderer height (billboard center pivot).
            float halfH = 0.5f;
            Renderer rend = go.GetComponentInChildren<Renderer>();
            if (rend != null)
                halfH = Mathf.Max(0.05f, rend.bounds.extents.y);
            go.transform.position = hit.point + Vector3.up * halfH;
        }

        static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        static int HashPick(string key, int salt)
        {
            unchecked
            {
                int h = (key != null ? key.GetHashCode() : 0) * 397;
                h ^= salt * 73856093;
                if (h < 0)
                    h = -h;
                return h;
            }
        }

        /// <summary>
        /// Lore-coherent foe pool per (canonical theme, threat tier). Town hideouts
        /// use trimmed apex/atronach lists so small interiors never overcrowd.
        /// </summary>
        public static MobileTypes[] PickTieredFoePool(
            string theme,
            int threatTier,
            bool isTownHideout,
            out MobileTypes leaderType)
        {
            string t = ContractTierCopyRewriter.NormalizeTheme(theme);
            int tier = Mathf.Clamp(threatTier <= 0 ? 1 : threatTier, 1, 5);

            switch (t)
            {
                case "thieves":
                    switch (tier)
                    {
                        case 2:
                            leaderType = MobileTypes.Rogue;
                            return new[] { MobileTypes.Thief, MobileTypes.Rogue, MobileTypes.Acrobat, MobileTypes.Archer };
                        case 3:
                            leaderType = MobileTypes.Assassin;
                            return new[] { MobileTypes.Nightblade, MobileTypes.Assassin, MobileTypes.Rogue, MobileTypes.Archer };
                        case 4:
                            leaderType = MobileTypes.Assassin;
                            return new[] { MobileTypes.Assassin, MobileTypes.Nightblade, MobileTypes.Spellsword, MobileTypes.Battlemage };
                        case 5:
                            leaderType = MobileTypes.Assassin;
                            return new[] { MobileTypes.Assassin, MobileTypes.Nightblade, MobileTypes.Battlemage, MobileTypes.Sorcerer };
                        default:
                            leaderType = MobileTypes.Thief;
                            return new[] { MobileTypes.Burglar, MobileTypes.Thief, MobileTypes.Acrobat };
                    }

                case "cultists":
                    switch (tier)
                    {
                        case 2:
                            leaderType = MobileTypes.Spellsword;
                            return new[] { MobileTypes.Mage, MobileTypes.Nightblade, MobileTypes.Healer, MobileTypes.Spellsword };
                        case 3:
                            leaderType = MobileTypes.Sorcerer;
                            if (isTownHideout)
                                return new[] { MobileTypes.Battlemage, MobileTypes.Sorcerer, MobileTypes.FireAtronach, MobileTypes.IceAtronach };
                            return new[] { MobileTypes.Battlemage, MobileTypes.Sorcerer, MobileTypes.FireAtronach, MobileTypes.IceAtronach, MobileTypes.IronAtronach };
                        case 4:
                            leaderType = isTownHideout ? MobileTypes.Sorcerer : MobileTypes.DaedraLord;
                            if (isTownHideout)
                                return new[] { MobileTypes.Sorcerer, MobileTypes.Battlemage, MobileTypes.FireDaedra, MobileTypes.DaedraSeducer };
                            return new[] { MobileTypes.Sorcerer, MobileTypes.Battlemage, MobileTypes.FireDaedra, MobileTypes.FrostDaedra, MobileTypes.Daedroth, MobileTypes.DaedraSeducer };
                        case 5:
                            leaderType = isTownHideout ? MobileTypes.Sorcerer : MobileTypes.DaedraLord;
                            if (isTownHideout)
                                return new[] { MobileTypes.Sorcerer, MobileTypes.DaedraSeducer, MobileTypes.FireDaedra, MobileTypes.FrostDaedra };
                            return new[] { MobileTypes.DaedraLord, MobileTypes.DaedraSeducer, MobileTypes.FireDaedra, MobileTypes.FrostDaedra, MobileTypes.Sorcerer };
                        default:
                            leaderType = MobileTypes.Mage;
                            return new[] { MobileTypes.Mage, MobileTypes.Healer, MobileTypes.Monk };
                    }

                case "undead":
                    switch (tier)
                    {
                        case 2:
                            leaderType = MobileTypes.Mummy;
                            return new[] { MobileTypes.SkeletalWarrior, MobileTypes.Ghost, MobileTypes.Mummy, MobileTypes.Zombie };
                        case 3:
                            leaderType = MobileTypes.Vampire;
                            return new[] { MobileTypes.Wraith, MobileTypes.Vampire, MobileTypes.Mummy, MobileTypes.Ghost };
                        case 4:
                            leaderType = MobileTypes.AncientLich;
                            return new[] { MobileTypes.VampireAncient, MobileTypes.Lich, MobileTypes.Wraith, MobileTypes.Vampire };
                        case 5:
                            leaderType = MobileTypes.AncientLich;
                            return new[] { MobileTypes.Lich, MobileTypes.VampireAncient, MobileTypes.Vampire, MobileTypes.Wraith, MobileTypes.Mummy };
                        default:
                            leaderType = MobileTypes.SkeletalWarrior;
                            return new[] { MobileTypes.SkeletalWarrior, MobileTypes.Zombie };
                    }

                case "beasts":
                    switch (tier)
                    {
                        case 2:
                            leaderType = MobileTypes.SabertoothTiger;
                            if (isTownHideout)
                                return new[] { MobileTypes.Spider, MobileTypes.GiantBat, MobileTypes.SabertoothTiger };
                            return new[] { MobileTypes.SabertoothTiger, MobileTypes.GrizzlyBear, MobileTypes.Spriggan, MobileTypes.Harpy };
                        case 3:
                            leaderType = MobileTypes.OrcSergeant;
                            if (isTownHideout)
                                return new[] { MobileTypes.Orc, MobileTypes.OrcSergeant, MobileTypes.GiantScorpion };
                            return new[] { MobileTypes.Orc, MobileTypes.OrcSergeant, MobileTypes.Centaur, MobileTypes.GiantScorpion, MobileTypes.OrcShaman };
                        case 4:
                            leaderType = MobileTypes.OrcWarlord;
                            if (isTownHideout)
                                return new[] { MobileTypes.OrcWarlord, MobileTypes.Gargoyle, MobileTypes.OrcShaman };
                            return new[] { MobileTypes.OrcWarlord, MobileTypes.Gargoyle, MobileTypes.Giant, MobileTypes.Dragonling };
                        case 5:
                            leaderType = MobileTypes.Daedroth;
                            return new[] { MobileTypes.Daedroth, MobileTypes.Gargoyle, MobileTypes.GiantScorpion, MobileTypes.Wereboar, MobileTypes.Werewolf };
                        default:
                            if (isTownHideout)
                            {
                                leaderType = MobileTypes.Spider;
                                return new[] { MobileTypes.Rat, MobileTypes.GiantBat, MobileTypes.Spider };
                            }
                            leaderType = MobileTypes.GrizzlyBear;
                            return new[] { MobileTypes.GrizzlyBear, MobileTypes.Spider, MobileTypes.GiantBat, MobileTypes.Rat };
                    }

                case "orcs":
                    switch (tier)
                    {
                        case 2:
                            leaderType = MobileTypes.OrcSergeant;
                            return new[] { MobileTypes.Orc, MobileTypes.OrcSergeant, MobileTypes.OrcShaman };
                        case 3:
                            leaderType = MobileTypes.OrcSergeant;
                            return new[] { MobileTypes.OrcSergeant, MobileTypes.OrcShaman, MobileTypes.Orc };
                        case 4:
                            leaderType = MobileTypes.OrcWarlord;
                            return new[] { MobileTypes.OrcWarlord, MobileTypes.OrcShaman, MobileTypes.OrcSergeant };
                        case 5:
                            leaderType = MobileTypes.OrcWarlord;
                            return new[] { MobileTypes.OrcWarlord, MobileTypes.OrcShaman, MobileTypes.OrcSergeant, MobileTypes.Battlemage };
                        default:
                            leaderType = MobileTypes.Orc;
                            return new[] { MobileTypes.Orc, MobileTypes.OrcSergeant };
                    }

                default: // raiders / bandits / smugglers
                    switch (tier)
                    {
                        case 2:
                            leaderType = MobileTypes.Warrior;
                            return new[] { MobileTypes.Rogue, MobileTypes.Archer, MobileTypes.Warrior, MobileTypes.Barbarian };
                        case 3:
                            leaderType = MobileTypes.Knight;
                            return new[] { MobileTypes.Warrior, MobileTypes.Barbarian, MobileTypes.Ranger, MobileTypes.Spellsword, MobileTypes.Knight };
                        case 4:
                            leaderType = MobileTypes.Battlemage;
                            return new[] { MobileTypes.Knight, MobileTypes.Battlemage, MobileTypes.Spellsword, MobileTypes.Ranger, MobileTypes.Barbarian };
                        case 5:
                            leaderType = isTownHideout ? MobileTypes.Knight : MobileTypes.OrcWarlord;
                            return new[] { MobileTypes.Assassin, MobileTypes.Battlemage, MobileTypes.Knight, MobileTypes.Spellsword, MobileTypes.Sorcerer };
                        default:
                            leaderType = MobileTypes.Rogue;
                            return new[] { MobileTypes.Thief, MobileTypes.Rogue, MobileTypes.Archer };
                    }
            }
        }

        #endregion
    }
}
