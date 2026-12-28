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
        const int ClutterArchive = 200;

        static readonly int[] LightBrazierRecords = { 1, 3, 5, 8, 11 };
        static readonly int[] MiscCrateBarrelRecords = { 7, 8, 9, 10 };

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
            // If already inside a hideout target after load, spawn on next interior check.
            nextCampPoll = Time.unscaledTime + 0.4f;
            TrySpawnHideoutIfInsideTarget();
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
                    // Fallback: create a short-range interior foe spawner.
                    GameObjectHelper.CreateFoeSpawner(
                        lineOfSightCheck: true,
                        foeType: foe,
                        spawnCount: 1,
                        minDistance: InteriorDoorClearance,
                        maxDistance: 14f,
                        parent: interior.transform);
                    // Tag will be applied when we create direct foes; for spawner fallback,
                    // also emit one tagged foe near a safe offset so kill tracking still works.
                    Vector3 fallback = playerPos + interior.transform.forward * (InteriorDoorClearance + 1.5f + i);
                    fallback.y = playerPos.y;
                    if (!TryPlaceTaggedFoe(fallback, foe, contract.ContractId))
                        continue;
                    placed++;
                    continue;
                }

                if (TryPlaceTaggedFoe(pos, foe, contract.ContractId))
                    placed++;
            }

            if (placed == 0)
            {
                MobileTypes foe = pool[0];
                GameObjectHelper.CreateFoeSpawner(
                    true, foe, Mathf.Clamp(count, 1, 3),
                    InteriorDoorClearance, 16f, interior.transform);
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

            int seed = unchecked((contractId != null ? contractId.GetHashCode() : 0) * 397) ^ (index * 7919);
            System.Random rng = new System.Random(seed);
            for (int attempt = 0; attempt < 14; attempt++)
            {
                float u = (float)rng.NextDouble();
                float v = (float)rng.NextDouble();
                float x = Mathf.Lerp(bounds.min.x, bounds.max.x, u);
                float z = Mathf.Lerp(bounds.min.z, bounds.max.z, v);
                Vector3 top = new Vector3(x, bounds.max.y + 1.5f, z);
                RaycastHit hit;
                if (!Physics.Raycast(top, Vector3.down, out hit, bounds.size.y + 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    continue;

                Vector3 cand = hit.point;
                Vector3 flatDelta = cand - playerPos;
                flatDelta.y = 0f;
                if (flatDelta.magnitude < InteriorDoorClearance)
                    continue;

                Vector3 sphereCenter = cand + Vector3.up * 0.9f;
                if (Physics.CheckSphere(sphereCenter, 0.45f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    continue;

                result = cand;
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
                DespawnCamp();
                return;
            }

            Vector3 campWorld;
            if (!TryResolveCampWorldPosition(camp, out campWorld))
            {
                DespawnCamp();
                return;
            }

            Vector3 playerPos = GameManager.Instance.PlayerObject.transform.position;
            float dist = HorizontalDistance(playerPos, campWorld);

            if (campSpawned && activeCampContractId == camp.ContractId)
            {
                if (dist > CampLeaveMeters)
                    DespawnCamp();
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

        static bool TryResolveCampWorldPosition(ModernContractState camp, out Vector3 worldPos)
        {
            worldPos = Vector3.zero;
            if (camp == null || camp.TargetMapPixelX < 0 || camp.TargetMapPixelY < 0)
                return false;
            if (GameManager.Instance == null || GameManager.Instance.PlayerObject == null
                || GameManager.Instance.PlayerGPS == null)
                return false;

            DFPosition playerPixel = GameManager.Instance.PlayerGPS.CurrentMapPixel;
            Vector3 playerPos = GameManager.Instance.PlayerObject.transform.position;

            // Approximate: offset from player by map-pixel delta, then apply stored world offsets.
            // When in the same pixel, use player terrain as base + deterministic offset.
            float east = (camp.TargetMapPixelX - playerPixel.X) * MapsFile.WorldMapTerrainDim * MeshReader.GlobalScale;
            float north = (playerPixel.Y - camp.TargetMapPixelY) * MapsFile.WorldMapTerrainDim * MeshReader.GlobalScale;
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

            Vector3 firePos;
            if (!TryFindFlatCampGround(approximateWorld, contract, out firePos))
                firePos = approximateWorld;

            activeCampRoot = new GameObject("ModernContractCamp_" + (contract.ContractId ?? "x"));
            activeCampRoot.transform.position = firePos;
            activeCampContractId = contract.ContractId ?? string.Empty;
            activeCampWorldPos = firePos;
            campSpawned = true;

            // Campfire billboard (native lights archive).
            int fireRec = LightBrazierRecords[HashPick(contract.ContractId, 3) % LightBrazierRecords.Length];
            try
            {
                GameObject fire = GameObjectHelper.CreateDaggerfallBillboardGameObject(
                    TextureReader.LightsTextureArchive, fireRec, activeCampRoot.transform);
                if (fire != null)
                {
                    fire.transform.position = firePos;
                    SnapBillboardToGround(fire);
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("ModernContractEncounterController: campfire spawn failed — " + ex.Message);
            }

            // Warm point light with gentle flicker driven from Update.
            GameObject lightGo = new GameObject("CampfireLight");
            lightGo.transform.SetParent(activeCampRoot.transform, false);
            lightGo.transform.position = firePos + Vector3.up * 1.1f;
            campfireLight = lightGo.AddComponent<Light>();
            campfireLight.type = LightType.Point;
            campfireLight.range = 10f;
            campfireLight.intensity = 0.85f;
            campfireLight.color = new Color(1f, 0.55f, 0.22f, 1f);
            campLightPhase = HashPick(contract.ContractId, 9) * 0.17f;

            // Native clutter ring (archive 200 crates/barrels/sacks).
            int clutterCount = 4 + (HashPick(contract.ContractId, 5) % 3); // 4-6
            for (int i = 0; i < clutterCount; i++)
            {
                float angle = (-40f + i * (160f / Mathf.Max(1, clutterCount - 1))) * Mathf.Deg2Rad;
                float radius = 2.5f + (HashPick(contract.ContractId, 20 + i) % 31) * 0.1f; // 2.5-5.5
                Vector3 local = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                Vector3 propPos = firePos + local;
                RaycastHit hit;
                if (Physics.Raycast(propPos + Vector3.up * 40f, Vector3.down, out hit, 80f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    propPos = hit.point;

                int rec = MiscCrateBarrelRecords[HashPick(contract.ContractId, 40 + i) % MiscCrateBarrelRecords.Length];
                try
                {
                    GameObject prop = GameObjectHelper.CreateDaggerfallBillboardGameObject(
                        ClutterArchive, rec, activeCampRoot.transform);
                    if (prop != null)
                    {
                        prop.transform.position = propPos;
                        SnapBillboardToGround(prop);
                    }
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning("ModernContractEncounterController: clutter spawn failed — " + ex.Message);
                }
            }

            // Camp enemies around the fire.
            int target = DynamicQuestDirector.GetContractKillTarget(contract);
            int remaining = target - DynamicQuestDirector.GetContractKillProgress(contract);
            if (remaining > 0)
            {
                MobileTypes[] pool = PickCampFoePool(contract.TargetFoeTheme);
                for (int i = 0; i < remaining; i++)
                {
                    float angle = (i * (360f / remaining) + HashPick(contract.ContractId, 70) * 13f) * Mathf.Deg2Rad;
                    float radius = 4f + (HashPick(contract.ContractId, 80 + i) % 51) * 0.1f; // 4-9
                    Vector3 foePos = firePos + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                    RaycastHit hit;
                    if (Physics.Raycast(foePos + Vector3.up * 40f, Vector3.down, out hit, 80f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        foePos = hit.point;

                    MobileTypes foe = pool[HashPick(contract.ContractId, 90 + i) % pool.Length];
                    TryPlaceTaggedFoe(foePos, foe, contract.ContractId);
                }
            }
        }

        bool TryFindFlatCampGround(Vector3 approx, ModernContractState contract, out Vector3 result)
        {
            result = approx;
            int seed = unchecked((contract.ContractId != null ? contract.ContractId.GetHashCode() : 0));
            System.Random rng = new System.Random(seed ^ 0x5f3759df);
            for (int attempt = 0; attempt < 16; attempt++)
            {
                float ox = ((float)rng.NextDouble() - 0.5f) * 24f + contract.TargetWorldOffsetX * 0.15f;
                float oz = ((float)rng.NextDouble() - 0.5f) * 24f + contract.TargetWorldOffsetZ * 0.15f;
                Vector3 probe = approx + new Vector3(ox, 0f, oz);
                RaycastHit hit;
                if (!Physics.Raycast(probe + Vector3.up * 60f, Vector3.down, out hit, 140f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    continue;
                if (hit.normal.y < 0.88f)
                    continue;

                int overlaps = Physics.OverlapSphereNonAlloc(
                    hit.point + Vector3.up * 0.6f, 1.1f, overlapScratch,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                bool blocked = false;
                for (int i = 0; i < overlaps; i++)
                {
                    Collider col = overlapScratch[i];
                    if (col == null)
                        continue;
                    // Allow terrain; reject buildings / dense props with non-terrain colliders above ground.
                    if (col is TerrainCollider)
                        continue;
                    if (col.gameObject == null)
                        continue;
                    string n = col.gameObject.name ?? string.Empty;
                    if (n.IndexOf("Terrain", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;
                    blocked = true;
                    break;
                }
                if (blocked)
                    continue;

                result = hit.point;
                return true;
            }
            return false;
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
        }

        #endregion

        #region Shared helpers

        bool TryPlaceTaggedFoe(Vector3 position, MobileTypes foeType, string contractId)
        {
            try
            {
                GameObject[] foes = GameObjectHelper.CreateFoeGameObjects(position, foeType, 1);
                if (foes == null || foes.Length == 0 || foes[0] == null)
                    return false;
                GameObject go = foes[0];
                go.transform.position = position;
                ModernContractTargetTag tag = go.AddComponent<ModernContractTargetTag>();
                tag.Bind(contractId);
                go.SetActive(true);
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("ModernContractEncounterController: foe spawn failed — " + ex.Message);
                return false;
            }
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
            if (Physics.Raycast(p + Vector3.up * 20f, Vector3.down, out hit, 40f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                go.transform.position = hit.point;
            }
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
