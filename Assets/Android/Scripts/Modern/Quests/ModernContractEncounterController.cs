// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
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
        const float CampLeaveMeters = 180f;
        const float InteriorDoorClearance = 4.0f;
        const float CampPollSeconds = 0.55f;
        /// <summary>TEXTURE.205 — grounded outdoor clutter (bags, chests, baskets, wheelbarrows).</summary>
        const int ClutterArchive = 205;
        /// <summary>Unified team for all contract camp/hideout foes so mixed careers never infight.</summary>
        const MobileTeams ContractFoeTeam = MobileTeams.Criminals;

        // TEXTURE.210 grounded outdoor fire props ONLY: 0 = standing brazier, 1 = campfire.
        // Do NOT include 3 (candle), 8/11 (hanging lanterns / "floating cauldron"), etc.
        static readonly int[] LightBrazierRecords = { 0, 1 };
        // TEXTURE.205 ground-resting outdoor clutter — baskets 8-10, grain bags 17-20,
        // chests 21-26, wheelbarrows 27-28, buckets 29-30.
        // NEVER TEXTURE.200 records 7-10 (hanging chain lanterns).
        static readonly int[] MiscCrateBarrelRecords = { 8, 9, 10, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30 };
        static readonly int[] NatureRockRecords = { 20, 21, 22, 23 };
        static readonly int[] NatureShrubRecords = { 10, 11, 12, 13 };

        static readonly MobileTypes[] HideoutThiefFoes =
        {
            MobileTypes.Thief, MobileTypes.Burglar, MobileTypes.Rogue,
            MobileTypes.Nightblade, MobileTypes.Assassin, MobileTypes.Acrobat
        };
        static readonly MobileTypes[] HideoutCultFoes =
        {
            MobileTypes.Mage, MobileTypes.Nightblade, MobileTypes.Vampire, MobileTypes.GiantBat
        };
        static readonly MobileTypes[] HideoutBeastFoes =
        {
            MobileTypes.Rat, MobileTypes.GiantBat, MobileTypes.Spider
        };
        static readonly MobileTypes[] CampBanditFoes =
        {
            MobileTypes.Thief, MobileTypes.Rogue, MobileTypes.Archer,
            MobileTypes.Warrior, MobileTypes.Barbarian, MobileTypes.Mage
        };
        static readonly MobileTypes[] CampBeastFoes =
        {
            MobileTypes.SabertoothTiger, MobileTypes.GrizzlyBear, MobileTypes.Spider,
            MobileTypes.Spriggan, MobileTypes.Orc, MobileTypes.Centaur
        };
        static readonly MobileTypes[] CampCultFoes =
        {
            MobileTypes.Mage, MobileTypes.Nightblade, MobileTypes.Battlemage,
            MobileTypes.Healer, MobileTypes.Assassin
        };
        static readonly MobileTypes[] CampThiefFoes =
        {
            MobileTypes.Thief, MobileTypes.Burglar, MobileTypes.Rogue,
            MobileTypes.Acrobat, MobileTypes.Assassin, MobileTypes.Archer
        };
        static readonly MobileTypes[] CampUndeadFoes =
        {
            MobileTypes.SkeletalWarrior, MobileTypes.Zombie, MobileTypes.Ghost,
            MobileTypes.Wraith, MobileTypes.Vampire
        };

        // Reused buffers — never allocate per Update tick.
        readonly Collider[] overlapScratch = new Collider[12];

        GameObject activeCampRoot;
        string activeCampContractId = string.Empty;
        Vector3 activeCampWorldPos;
        bool campSpawned;
        Light campfireLight;
        float nextCampPoll;
        float campLightPhase;
        int campResolveFailStreak;
        const int CampResolveFailTolerance = 3;
        // Fast-travel approach: land this far from the camp center, facing inward.
        public const float CampApproachMetersMin = 45f;
        public const float CampApproachMetersMax = 55f;
        /// <summary>Sticky camp world position after a stealth-approach landing (overrides player-relative resolve once).</summary>
        Vector3 pendingApproachCampWorld;
        bool hasPendingApproachCamp;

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
            hasPendingApproachCamp = false;
            // If already inside a hideout target after load, spawn on next interior check.
            nextCampPoll = Time.unscaledTime + 0.4f;
            TrySpawnHideoutIfInsideTarget();
        }

        /// <summary>
        /// After fast-travel onto a WildernessCamp pixel, land ~50m out on dry ground facing the camp
        /// so the blaze/clearing reads from afar and the player can stealth or charge.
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
                ModernContractState camp = null;
                var accepted = ModernQuestStateStore.Instance.GetAcceptedContracts();
                if (accepted == null)
                    return;
                for (int i = 0; i < accepted.Count; i++)
                {
                    ModernContractState c = accepted[i];
                    if (c == null || c.VenueKind != ContractVenueKind.WildernessCamp)
                        continue;
                    if (DynamicQuestDirector.IsContractObjectiveMet(c))
                        continue;
                    if (c.TargetMapPixelX == playerPixel.X && c.TargetMapPixelY == playerPixel.Y)
                    {
                        camp = c;
                        break;
                    }
                }
                if (camp == null)
                    return;

                Vector3 playerPos = GameManager.Instance.PlayerObject.transform.position;
                // Camp sits at a deterministic offset from the map-pixel landing.
                Vector3 campApprox = playerPos + new Vector3(camp.TargetWorldOffsetX, 0f, camp.TargetWorldOffsetZ);
                Vector3 campWorld;
                if (!TryFindFlatCampGround(campApprox, camp, out campWorld))
                {
                    if (!TryFindDryGroundNear(campApprox, 24f, 16, out campWorld))
                        campWorld = campApprox;
                }

                float approach = Mathf.Lerp(
                    CampApproachMetersMin,
                    CampApproachMetersMax,
                    (HashPick(camp.ContractId, 101) % 100) / 99f);

                // Prefer approach from the opposite side of the travel facing when possible.
                Vector3 away = playerPos - campWorld;
                away.y = 0f;
                if (away.sqrMagnitude < 0.25f)
                {
                    float ang = (HashPick(camp.ContractId, 102) % 360) * Mathf.Deg2Rad;
                    away = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                }
                away.Normalize();

                Vector3 approachApprox = campWorld + away * approach;
                Vector3 approachPos;
                if (!TryFindDryGroundNear(approachApprox, 14f, 18, out approachPos))
                    return;

                CharacterController cc = GameManager.Instance.PlayerObject.GetComponent<CharacterController>();
                if (cc != null)
                {
                    // Lift slightly then snap so the capsule isn't buried.
                    Vector3 place = approachPos + Vector3.up * 0.15f;
                    GameManager.Instance.PlayerObject.transform.position = place;
                    GameObjectHelper.AlignControllerToGround(cc);
                }
                else
                {
                    GameManager.Instance.PlayerObject.transform.position = approachPos;
                }

                // Face the camp clearing.
                Vector3 look = campWorld - GameManager.Instance.PlayerObject.transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                {
                    PlayerMouseLook mouseLook = GameManager.Instance.PlayerMouseLook;
                    if (mouseLook != null)
                        mouseLook.SetHorizontalFacing(look.normalized);
                }

                pendingApproachCampWorld = campWorld;
                hasPendingApproachCamp = true;
                // Force a camp maintain poll soon so the clearing appears while still visible from afar.
                nextCampPoll = Time.unscaledTime + 0.15f;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("ModernContractEncounterController: camp approach failed - " + ex.Message);
            }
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

            int target = DynamicQuestDirector.GetContractKillTarget(match);
            int remaining = target - DynamicQuestDirector.GetContractKillProgress(match);
            if (remaining <= 0)
                return;

            int alive = CountLivingTaggedFoes(match.ContractId);
            int toSpawn = remaining - alive;
            if (toSpawn <= 0)
            {
                activeHideoutContractId = match.ContractId ?? string.Empty;
                activeHideoutBuildingKey = buildingKey;
                hideoutSpawned = true;
                return;
            }

            SpawnHideoutFoes(match, interior, toSpawn);
            activeHideoutContractId = match.ContractId ?? string.Empty;
            activeHideoutBuildingKey = buildingKey;
            hideoutSpawned = true;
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

            MobileTypes[] pool = PickHideoutFoePool(contract.TargetFoeTheme);
            int placed = 0;
            for (int i = 0; i < count; i++)
            {
                MobileTypes foe = pool[HashPick(contract.ContractId, i + 17) % pool.Length];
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
                    if (!TryPlaceTaggedFoe(fallback, foe, contract.ContractId))
                        continue;
                    placed++;
                    continue;
                }

                if (TryPlaceTaggedFoe(pos, foe, contract.ContractId))
                    placed++;
            }

            // Last-chance placements if floor sampling failed entirely.
            for (int i = placed; i < count; i++)
            {
                MobileTypes foe = pool[HashPick(contract.ContractId, 200 + i) % pool.Length];
                float ang = (i * 72f) * Mathf.Deg2Rad;
                Vector3 fallback = playerPos
                    + new Vector3(Mathf.Cos(ang) * (InteriorDoorClearance + 2.5f), 0f, Mathf.Sin(ang) * (InteriorDoorClearance + 2.5f));
                fallback.y = playerPos.y;
                if (TryPlaceTaggedFoe(fallback, foe, contract.ContractId))
                    placed++;
            }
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
                if (DynamicQuestDirector.IsContractObjectiveMet(c))
                    continue;
                if (c.TargetMapPixelX < 0 || c.TargetMapPixelY < 0)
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

            // Sticky approach landing: camp stays put after we offset the player ~50m out.
            if (hasPendingApproachCamp && !campSpawned)
            {
                DFPosition playerPixel = GameManager.Instance.PlayerGPS.CurrentMapPixel;
                if (camp.TargetMapPixelX == playerPixel.X && camp.TargetMapPixelY == playerPixel.Y)
                {
                    worldPos = pendingApproachCampWorld;
                    return true;
                }
            }

            if (campSpawned && activeCampContractId == camp.ContractId && activeCampRoot != null)
            {
                worldPos = activeCampRoot.transform.position;
                return true;
            }

            DFPosition px = GameManager.Instance.PlayerGPS.CurrentMapPixel;
            Vector3 playerPos = GameManager.Instance.PlayerObject.transform.position;

            // Approximate: offset from player by map-pixel delta, then apply stored world offsets.
            // When in the same pixel, use player terrain as base + deterministic offset.
            float east = (camp.TargetMapPixelX - px.X) * MapsFile.WorldMapTerrainDim * MeshReader.GlobalScale;
            float north = (px.Y - camp.TargetMapPixelY) * MapsFile.WorldMapTerrainDim * MeshReader.GlobalScale;
            worldPos = playerPos + new Vector3(east + camp.TargetWorldOffsetX, 0f, north + camp.TargetWorldOffsetZ);

            // Snap Y to terrain when possible.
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

            Vector3 firePos = approximateWorld;
            if (hasPendingApproachCamp)
            {
                firePos = pendingApproachCampWorld;
                hasPendingApproachCamp = false;
            }
            else if (!TryFindFlatCampGround(approximateWorld, contract, out firePos))
            {
                // Last resort: still refuse water — search a wider dry ring around the approx.
                if (!TryFindDryGroundNear(approximateWorld, 48f, 28, out firePos))
                    return; // Never plant a camp in/on water.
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

            SpawnCampProps(contract, firePos);
            SpawnCampEnemies(contract, firePos, "initial");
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

            int target = DynamicQuestDirector.GetContractKillTarget(contract);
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
        /// Spawn remaining camp foes on a ring around the fire. Falls back to a guaranteed
        /// 5–12 m dry ring when the first 12 random samples fail so camps are never empty.
        /// </summary>
        void SpawnCampEnemies(ModernContractState contract, Vector3 firePos, string reasonTag)
        {
            if (contract == null)
                return;

            int target = DynamicQuestDirector.GetContractKillTarget(contract);
            int remaining = target - DynamicQuestDirector.GetContractKillProgress(contract);
            if (remaining <= 0)
            {
                PlaytestTelemetryLogger.LogCampSpawn(0, 0, reasonTag + ":no_kills_remaining");
                return;
            }

            MobileTypes[] pool = PickCampFoePool(contract.TargetFoeTheme);
            int spawned = 0;
            string skipReason = null;
            bool usedFallback = false;

            for (int i = 0; i < remaining; i++)
            {
                float angle = (i * (360f / remaining) + HashPick(contract.ContractId, 70) * 13f) * Mathf.Deg2Rad;
                float radius = 4f + (HashPick(contract.ContractId, 80 + i) % 51) * 0.1f; // 4-9
                Vector3 foeApprox = firePos + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                Vector3 foePos;
                if (!TryFindDryGroundNear(foeApprox, 10f, 12, out foePos))
                {
                    // Guaranteed fallback ring 5–12 m around the campfire on valid terrain.
                    if (!TryFallbackCampFoeRing(firePos, i, remaining, out foePos))
                    {
                        skipReason = "dry_spot_and_fallback_failed";
                        continue;
                    }
                    usedFallback = true;
                }

                MobileTypes foe = pool[HashPick(contract.ContractId, 90 + i) % pool.Length];
                if (TryPlaceTaggedFoe(foePos, foe, contract.ContractId))
                    spawned++;
                else
                    skipReason = "place_failed";
            }

            string reason = reasonTag ?? "spawn";
            if (usedFallback)
                reason += ":fallback_ring";
            if (spawned < remaining && !string.IsNullOrEmpty(skipReason))
                reason += ":" + skipReason;
            else if (spawned >= remaining)
                reason += ":ok";

            PlaytestTelemetryLogger.LogCampSpawn(remaining, spawned, reason);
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

        /// <summary>
        /// Authentic DFU billboard camp cluster: campfire/brazier + warm light, crates/barrels/sacks,
        /// and a few nature rocks/shrubs. Never Unity primitives. Cleaned up via DespawnCamp.
        /// </summary>
        void SpawnCampProps(ModernContractState contract, Vector3 firePos)
        {
            if (contract == null || activeCampRoot == null)
                return;

            // Campfire / brazier billboard (TEXTURE.210 lights archive).
            int fireRec = LightBrazierRecords[HashPick(contract.ContractId, 3) % LightBrazierRecords.Length];
            TrySpawnGroundedBillboard(
                TextureReader.LightsTextureArchive, fireRec, firePos, activeCampRoot.transform);

            // Warm point light with gentle flicker driven from Update.
            GameObject lightGo = new GameObject("CampfireLight");
            lightGo.transform.SetParent(activeCampRoot.transform, false);
            lightGo.transform.position = firePos + Vector3.up * 1.15f;
            campfireLight = lightGo.AddComponent<Light>();
            campfireLight.type = LightType.Point;
            // Long range so the blaze reads from the ~50m stealth approach distance.
            campfireLight.range = 48f;
            campfireLight.intensity = 1.15f;
            campfireLight.color = new Color(1f, 0.55f, 0.22f, 1f);
            campLightPhase = HashPick(contract.ContractId, 9) * 0.17f;

            bool beastLair = IsBeastLairTheme(contract.TargetFoeTheme);
            // Native clutter ring (archive 200 crates/barrels/sacks) — denser for human camps.
            int clutterCount = beastLair
                ? (3 + (HashPick(contract.ContractId, 5) % 3))   // 3-5 (sparse loot scraps)
                : (8 + (HashPick(contract.ContractId, 5) % 4));  // 8-11 (wagon-camp clutter)
            for (int i = 0; i < clutterCount; i++)
            {
                float angle = (i * (360f / clutterCount) + HashPick(contract.ContractId, 17) * 7f) * Mathf.Deg2Rad;
                float radius = 2.2f + (HashPick(contract.ContractId, 20 + i) % 36) * 0.1f; // 2.2-5.7
                Vector3 approx = firePos + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                Vector3 propPos;
                if (!TryFindDryGroundNear(approx, 6f, 8, out propPos))
                    continue;

                int rec = MiscCrateBarrelRecords[HashPick(contract.ContractId, 40 + i) % MiscCrateBarrelRecords.Length];
                TrySpawnGroundedBillboard(ClutterArchive, rec, propPos, activeCampRoot.transform);
            }

            // Nature rocks / shrubs as a living camp edge (climate nature archive when available).
            // Beast lairs lean heavier on rocks/brush so the clearing reads as a den from afar.
            int natureArchive = ResolveNatureArchiveNearPlayer();
            if (natureArchive > 0)
            {
                int natureCount = beastLair
                    ? (6 + (HashPick(contract.ContractId, 11) % 4))  // 6-9
                    : (3 + (HashPick(contract.ContractId, 11) % 3)); // 3-5
                for (int i = 0; i < natureCount; i++)
                {
                    float angle = (55f + i * (beastLair ? 42f : 70f) + HashPick(contract.ContractId, 33) * 5f) * Mathf.Deg2Rad;
                    float radius = 5.5f + (HashPick(contract.ContractId, 50 + i) % 25) * 0.1f;
                    Vector3 approx = firePos + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                    Vector3 propPos;
                    if (!TryFindDryGroundNear(approx, 8f, 8, out propPos))
                        continue;

                    bool rock = beastLair
                        ? (HashPick(contract.ContractId, 60 + i) % 3) != 0  // mostly rocks
                        : (HashPick(contract.ContractId, 60 + i) % 2) == 0;
                    int[] pool = rock ? NatureRockRecords : NatureShrubRecords;
                    int rec = pool[HashPick(contract.ContractId, 70 + i) % pool.Length];
                    TrySpawnGroundedBillboard(natureArchive, rec, propPos, activeCampRoot.transform);
                }
            }

            // Extra torch / lantern opposite the fire so the camp reads as occupied at night.
            float torchAngle = (HashPick(contract.ContractId, 88) % 360) * Mathf.Deg2Rad;
            Vector3 torchApprox = firePos + new Vector3(Mathf.Cos(torchAngle) * 3.4f, 0f, Mathf.Sin(torchAngle) * 3.4f);
            Vector3 torchPos;
            if (TryFindDryGroundNear(torchApprox, 5f, 6, out torchPos))
            {
                int torchRec = LightBrazierRecords[HashPick(contract.ContractId, 91) % LightBrazierRecords.Length];
                TrySpawnGroundedBillboard(
                    TextureReader.LightsTextureArchive, torchRec, torchPos, activeCampRoot.transform);
            }
        }

        static int ResolveNatureArchiveNearPlayer()
        {
            try
            {
                if (GameManager.Instance == null || GameManager.Instance.PlayerGPS == null)
                    return (int)DFLocation.ClimateTextureSet.Nature_TemperateWoodland;
                int climate = GameManager.Instance.PlayerGPS.CurrentClimateIndex;
                var settings = MapsFile.GetWorldClimateSettings(climate);
                return settings.NatureArchive;
            }
            catch
            {
                return (int)DFLocation.ClimateTextureSet.Nature_TemperateWoodland;
            }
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

        static bool IsBeastLairTheme(string theme)
        {
            string t = theme != null ? theme.ToLowerInvariant() : string.Empty;
            return t.Contains("beast") || t.Contains("creature") || t.Contains("wildlife")
                || t.Contains("lair");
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
            if (!string.IsNullOrEmpty(activeCampContractId))
                DestroyTaggedFoes(activeCampContractId);

            if (activeCampRoot != null)
            {
                Destroy(activeCampRoot);
                activeCampRoot = null;
            }
            campfireLight = null;
            activeCampContractId = string.Empty;
            activeCampWorldPos = Vector3.zero;
            campSpawned = false;
            campResolveFailStreak = 0;
        }

        #endregion

        #region Shared helpers

        bool TryPlaceTaggedFoe(Vector3 position, MobileTypes foeType, string contractId)
        {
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
                GameObject go = foes[0];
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
                tag.Bind(contractId);
                go.SetActive(true);
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("ModernContractEncounterController: foe spawn failed - " + ex.Message);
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

        static MobileTypes[] PickHideoutFoePool(string theme)
        {
            string t = theme != null ? theme.ToLowerInvariant() : string.Empty;
            if (t.Contains("cult") || t.Contains("saboteur"))
                return HideoutCultFoes;
            if (t.Contains("undead"))
                return HideoutCultFoes;
            if (t.Contains("beast"))
                return HideoutBeastFoes;
            // thieves / raiders / default — humanoid infiltrators fit in-town hideouts.
            return HideoutThiefFoes;
        }

        static MobileTypes[] PickCampFoePool(string theme)
        {
            string t = theme != null ? theme.ToLowerInvariant() : string.Empty;
            if (t.Contains("beast") || t.Contains("creature") || t.Contains("wildlife"))
                return CampBeastFoes;
            if (t.Contains("cult") || t.Contains("saboteur"))
                return CampCultFoes;
            if (t.Contains("undead"))
                return CampUndeadFoes;
            if (t.Contains("thieves") || t.Contains("thief"))
                return CampThiefFoes;
            // raiders / bandits / default
            return CampBanditFoes;
        }

        #endregion
    }
}
