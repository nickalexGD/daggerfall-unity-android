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
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Spawns and drives outdoor Quest Set-Pieces for Living Iliac Bay arcs:
    /// Social/Investigation camps and multi-zone Stronghold Boss arenas.
    /// Independent of Contract Board Open Camps (never interferes with Playtest Lab mix).
    /// </summary>
    public class QuestSetPieceEncounterController : MonoBehaviour
    {
        public static QuestSetPieceEncounterController Instance { get; private set; }

        const float ProximityMeters = 140f;
        const float LeaveMeters = 160f;
        const float PollSeconds = 0.55f;
        const float ApproachMetersMin = 55f;
        const float ApproachMetersMax = 75f;
        const float LookoutDeckHeight = 2.55f;
        const float DaisBossHeight = 1.38f;
        const float BossBannerRange = 24f;
        const float BossHpScaleFull = 1.75f;
        const float BossHpScaleWeakened = 1.30f;
        const float BossWeakenFraction = 0.25f;
        const float BossWeakenFloor = 0.40f;
        const uint ClimbableStairsModelId = 21027;
        const uint DaisModelId = 74082;
        const MobileTeams SetPieceFoeTeam = MobileTeams.Criminals;

        // TEXTURE.210 grounded outdoor fire props ONLY: 0 = standing brazier, 1 = campfire.
        static readonly int[] LightBrazierRecords = { 0, 1 };
        // Citizen / traveler billboard archives for talkable NPCs.
        static readonly int[] NpcArchives = { 182, 184, 195 };
        static readonly int[] NpcRecords = { 0, 1, 2, 3, 4, 5 };

        readonly Collider[] overlapScratch = new Collider[12];

        GameObject activeRoot;
        string activeArcId = string.Empty;
        string activeStageId = string.Empty;
        string activeLayoutId = string.Empty;
        Vector3 activeWorldPos;
        float activeYawDegrees;
        bool spawned;
        Light campfireLight;
        float nextPoll;
        float campLightPhase;
        int resolveFailStreak;
        const int ResolveFailTolerance = 3;

        Vector3 pendingApproachWorld;
        bool hasPendingApproach;

        DaggerfallEntityBehaviour liveBoss;
        Light bossRimGlow;
        bool eventsHooked;

        // Activity/NPC state for the live spawn (rebuilt each spawn).
        readonly HashSet<int> consumedActivities = new HashSet<int>();
        bool npcMetThisSpawn;

        void Awake()
        {
            Instance = this;
            HookEvents();
        }

        void OnDestroy()
        {
            UnhookEvents();
            Despawn();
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
            PlayerEnterExit.OnTransitionDungeonInterior += OnTransitionInterior;
            PlayerEnterExit.OnTransitionExterior += OnTransitionExterior;
            PlayerEnterExit.OnTransitionDungeonExterior += OnTransitionExterior;
            SaveLoadManager.OnLoad += OnSaveLoad;
            DaggerfallTravelPopUp.OnPostFastTravel += OnPostFastTravel;
            EnemyDeath.OnEnemyDeath += OnEnemyDeath;
        }

        void UnhookEvents()
        {
            if (!eventsHooked)
                return;
            eventsHooked = false;
            PlayerEnterExit.OnTransitionInterior -= OnTransitionInterior;
            PlayerEnterExit.OnTransitionDungeonInterior -= OnTransitionInterior;
            PlayerEnterExit.OnTransitionExterior -= OnTransitionExterior;
            PlayerEnterExit.OnTransitionDungeonExterior -= OnTransitionExterior;
            SaveLoadManager.OnLoad -= OnSaveLoad;
            DaggerfallTravelPopUp.OnPostFastTravel -= OnPostFastTravel;
            EnemyDeath.OnEnemyDeath -= OnEnemyDeath;
        }

        void Update()
        {
            if (Time.unscaledTime < nextPoll)
            {
                UpdateBossPresentation();
                FlickerCampfire();
                return;
            }
            nextPoll = Time.unscaledTime + PollSeconds;
            TryMaintainSetPiece();
            UpdateBossPresentation();
            FlickerCampfire();
        }

        void FlickerCampfire()
        {
            if (campfireLight == null)
                return;
            campLightPhase += Time.deltaTime;
            float flicker = 1f + 0.08f * Mathf.Sin(campLightPhase * 7.3f)
                + 0.05f * Mathf.Sin(campLightPhase * 13.1f);
            campfireLight.intensity = 1.15f * flicker;
        }

        void OnSaveLoad(SaveData_v1 saveData)
        {
            Despawn();
            nextPoll = Time.unscaledTime + 0.8f;
        }

        void OnTransitionInterior(PlayerEnterExit.TransitionEventArgs args)
        {
            Despawn();
        }

        void OnTransitionExterior(PlayerEnterExit.TransitionEventArgs args)
        {
            nextPoll = Time.unscaledTime + 0.4f;
        }

        /// <summary>
        /// After fast-travel onto the AssignedSetPiece pixel, land ~55-75m out on the +Z approach
        /// axis facing -Z (toward the set-piece) so tall 12-32 m landmarks frame the horizon.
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

                ModernQuestArcState arcState;
                ModernQuestArc arc;
                ModernQuestStage stage;
                if (!DynamicQuestDirector.TryGetActiveSetPieceStage(out arcState, out arc, out stage))
                    return;

                DFPosition playerPixel = GameManager.Instance.PlayerGPS.CurrentMapPixel;
                if (arcState.AssignedSetPiecePixelX != playerPixel.X
                    || arcState.AssignedSetPiecePixelY != playerPixel.Y)
                    return;

                Vector3 playerPos = GameManager.Instance.PlayerObject.transform.position;
                Vector3 siteApprox = playerPos
                    + new Vector3(arcState.AssignedSetPieceOffsetX, 0f, arcState.AssignedSetPieceOffsetZ);
                Vector3 siteWorld;
                if (!TryFindFlatGround(siteApprox, arcState.ArcId + stage.Id, out siteWorld))
                {
                    if (!TryFindDryGroundNear(siteApprox, 24f, 16, out siteWorld))
                        siteWorld = siteApprox;
                }

                float approach = Mathf.Lerp(
                    ApproachMetersMin,
                    ApproachMetersMax,
                    (HashPick(arcState.ArcId + ":" + stage.Id, 101) % 100) / 99f);

                // Prefer +Z approach axis toward the set-piece (player faces -Z into the site).
                Vector3 away = Vector3.forward;
                Vector3 approachApprox = siteWorld + away * approach;
                Vector3 approachPos;
                if (!TryFindDryGroundNear(approachApprox, 14f, 18, out approachPos))
                {
                    // Fall back to any dry ring around the site.
                    away = playerPos - siteWorld;
                    away.y = 0f;
                    if (away.sqrMagnitude < 0.25f)
                        away = Vector3.forward;
                    away.Normalize();
                    approachApprox = siteWorld + away * approach;
                    if (!TryFindDryGroundNear(approachApprox, 14f, 18, out approachPos))
                        return;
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

                Vector3 look = siteWorld - GameManager.Instance.PlayerObject.transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                {
                    PlayerMouseLook mouseLook = GameManager.Instance.PlayerMouseLook;
                    if (mouseLook != null)
                        mouseLook.SetHorizontalFacing(look.normalized);
                }

                pendingApproachWorld = siteWorld;
                hasPendingApproach = true;
                nextPoll = Time.unscaledTime + 0.15f;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("QuestSetPieceEncounterController: approach failed - " + ex.Message);
            }
        }

        void TryMaintainSetPiece()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerObject == null
                || GameManager.Instance.PlayerGPS == null)
                return;
            if (GameManager.Instance.IsPlayerInside || GameManager.Instance.IsPlayerInsideDungeon)
            {
                Despawn();
                return;
            }

            ModernQuestArcState arcState;
            ModernQuestArc arc;
            ModernQuestStage stage;
            if (!DynamicQuestDirector.TryGetActiveSetPieceStage(out arcState, out arc, out stage))
            {
                Despawn();
                return;
            }

                // Already complete - keep props only briefly then despawn when player leaves.
            if (DynamicQuestDirector.IsSetPieceObjectiveMet(arcState, stage) && spawned)
            {
                float distDone = Vector3.Distance(
                    GameManager.Instance.PlayerObject.transform.position, activeWorldPos);
                if (distDone > LeaveMeters)
                    Despawn();
                return;
            }

            DFPosition playerPixel = GameManager.Instance.PlayerGPS.CurrentMapPixel;
            bool onPixel = arcState.AssignedSetPiecePixelX == playerPixel.X
                && arcState.AssignedSetPiecePixelY == playerPixel.Y;

            Vector3 playerPos = GameManager.Instance.PlayerObject.transform.position;
            Vector3 siteApprox;
            if (!TryResolveSiteWorldPosition(arcState, out siteApprox))
            {
                resolveFailStreak++;
                if (resolveFailStreak >= ResolveFailTolerance)
                    Despawn();
                return;
            }

            float dist = Vector3.Distance(playerPos, siteApprox);
            if (spawned)
            {
                if (dist > LeaveMeters && !onPixel)
                {
                    Despawn();
                    return;
                }
                // Keep existing spawn; refresh boss banner only.
                return;
            }

            if (!onPixel && dist > ProximityMeters)
                return;

            if (!IsTerrainReady(siteApprox))
            {
                resolveFailStreak++;
                return;
            }

            SpawnSetPiece(arcState, arc, stage, siteApprox);
        }

        bool TryResolveSiteWorldPosition(ModernQuestArcState arcState, out Vector3 worldPos)
        {
            worldPos = Vector3.zero;
            if (arcState == null || arcState.AssignedSetPiecePixelX < 0 || arcState.AssignedSetPiecePixelY < 0)
                return false;

            try
            {
                DFPosition playerPixel = GameManager.Instance.PlayerGPS.CurrentMapPixel;
                Vector3 playerPos = GameManager.Instance.PlayerObject.transform.position;
                int dx = arcState.AssignedSetPiecePixelX - playerPixel.X;
                int dy = arcState.AssignedSetPiecePixelY - playerPixel.Y;
                float dim = MapsFile.WorldMapTerrainDim * MeshReader.GlobalScale;
                // Map Y grows south in DFU; world +Z is north - flip dy.
                worldPos = playerPos + new Vector3(
                    dx * dim + arcState.AssignedSetPieceOffsetX,
                    0f,
                    -dy * dim + arcState.AssignedSetPieceOffsetZ);
                float y = SampleTerrainHeight(worldPos.x, worldPos.z);
                if (y > float.MinValue * 0.5f)
                    worldPos.y = y;
                return true;
            }
            catch
            {
                return false;
            }
        }

        void SpawnSetPiece(
            ModernQuestArcState arcState,
            ModernQuestArc arc,
            ModernQuestStage stage,
            Vector3 approximateWorld)
        {
            Despawn();

            OpenCampLayoutCatalog.OpenCampLayout openZone = null;
            if (!string.IsNullOrEmpty(arcState.AssignedOpenZoneId))
                openZone = OpenCampLayoutCatalog.GetById(arcState.AssignedOpenZoneId);

            QuestSetPieceLayout layout = null;
            QuestSetPieceLayout authoredLayout = null;
            if (!string.IsNullOrEmpty(stage.SetPieceId))
                QuestSetPieceCatalog.TryGet(stage.SetPieceId, out authoredLayout);

            if (openZone != null && OpenCampLayoutCatalog.IsPhase2Layout(openZone))
            {
                layout = OpenCampLayoutCatalog.AdaptAsSetPiece(openZone);
                // Preserve authored SocialInvestigation kind / non-combat stages so hostiles stay at 0.
                if (authoredLayout != null && authoredLayout.Kind == QuestSetPieceKind.SocialInvestigation)
                    layout.Kind = QuestSetPieceKind.SocialInvestigation;
                else if (stage.RequiredFoes == 0 && !stage.IsCombatHint
                    && (authoredLayout == null || authoredLayout.Kind != QuestSetPieceKind.StrongholdBoss))
                    layout.Kind = QuestSetPieceKind.SocialInvestigation;
                else if (authoredLayout != null && authoredLayout.Kind == QuestSetPieceKind.StrongholdBoss)
                    layout.Kind = QuestSetPieceKind.StrongholdBoss;

                // Carry authored NPC/activity/boss labels onto the adapted open-zone layout.
                if (authoredLayout != null)
                {
                    if (authoredLayout.Npcs != null && authoredLayout.Npcs.Length > 0)
                        layout.Npcs = authoredLayout.Npcs;
                    if (authoredLayout.Activities != null && authoredLayout.Activities.Length > 0)
                        layout.Activities = authoredLayout.Activities;
                    if (!string.IsNullOrEmpty(authoredLayout.DefaultBossLabel))
                        layout.DefaultBossLabel = authoredLayout.DefaultBossLabel;
                }

                // Anchor social NPCs near fireLocalXZ and clues/wards around courtyard / 3.2 m terrace.
                if (layout.Kind == QuestSetPieceKind.SocialInvestigation)
                    AnchorSocialPostsToOpenZone(layout, openZone);
            }
            else
            {
                layout = authoredLayout;
            }

            if (layout == null)
                return;

            Vector3 center = approximateWorld;
            if (hasPendingApproach)
            {
                center = pendingApproachWorld;
                hasPendingApproach = false;
            }
            else if (!TryFindFlatGround(approximateWorld, arcState.ArcId + stage.Id, out center))
            {
                if (!TryFindDryGroundNear(approximateWorld, 48f, 28, out center))
                    return;
            }

            string rootName = !string.IsNullOrEmpty(arcState.AssignedOpenZoneId)
                ? "QuestOpenZone_" + arcState.AssignedOpenZoneId
                : "QuestSetPiece_" + (stage.SetPieceId ?? "x");
            activeRoot = new GameObject(rootName);
            Transform streamParent = null;
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.StreamingTarget != null)
                    streamParent = GameManager.Instance.StreamingTarget.transform;
            }
            catch { /* streaming mid-transition */ }
            if (streamParent != null)
                activeRoot.transform.SetParent(streamParent, true);
            activeRoot.transform.position = center;

            activeArcId = arcState.ArcId ?? string.Empty;
            activeStageId = stage.Id ?? string.Empty;
            activeLayoutId = layout.Id ?? string.Empty;
            activeWorldPos = center;
            spawned = true;
            resolveFailStreak = 0;
            consumedActivities.Clear();
            npcMetThisSpawn = arcState.StageSetPieceNpcMet;

            // Orient toward approach with subtle deterministic yaw jitter (+-12 deg).
            // Prefer +Z approach framing for tall landmarks (player faces -Z into site).
            activeYawDegrees = ComputeYawFacingPlayer(center);
            int jitter = (HashPick(activeArcId + ":" + activeStageId, 77) % 25) - 12;
            activeYawDegrees += jitter;

            if (openZone != null && OpenCampLayoutCatalog.IsPhase2Layout(openZone))
            {
                SpawnOpenZoneGeometry(openZone, center);
                SpawnOpenZoneInteractables(openZone, center);
            }
            else
            {
                SpawnFires(layout, center);
                SpawnStructures(layout, center);
                SpawnLoot(layout, center, arcState);
            }

            bool nonCombat = stage.RequiredFoes == 0
                && layout.Kind == QuestSetPieceKind.SocialInvestigation;

            // Anchor SocialInvestigation NPCs / clues near the courtyard fire & 3.2 m terrace.
            SpawnNpcs(layout, center, arcState, stage, arc);
            SpawnActivities(layout, center, arcState, stage, arc);

            if (nonCombat)
            {
                // Explicitly spawn 0 hostiles (surface + cellar guardians gated elsewhere).
                return;
            }

            if (layout.Kind == QuestSetPieceKind.StrongholdBoss || stage.RequiredFoes > 0)
                SpawnOpenZoneOrStrongholdCombat(openZone, layout, center, arcState, stage);
        }

        static void AnchorSocialPostsToOpenZone(
            QuestSetPieceLayout layout,
            OpenCampLayoutCatalog.OpenCampLayout zone)
        {
            if (layout == null || zone == null)
                return;
            Vector2 fire = zone.FireLocalXZ;
            if (layout.Npcs != null)
            {
                for (int i = 0; i < layout.Npcs.Length; i++)
                {
                    float ang = i * 2.1f;
                    layout.Npcs[i] = new QuestSetPieceNpcPost(
                        layout.Npcs[i].Role,
                        layout.Npcs[i].DefaultLabel,
                        fire.x + Mathf.Cos(ang) * 2.4f,
                        fire.y + Mathf.Sin(ang) * 2.4f);
                }
            }
            if (layout.Activities != null)
            {
                for (int i = 0; i < layout.Activities.Length; i++)
                {
                    float ang = 0.7f + i * 1.35f;
                    // Spread clues between courtyard ring and the 3.2 m terrace radius.
                    float radius = (i % 2 == 0) ? 4.2f : 7.5f;
                    layout.Activities[i] = new QuestSetPieceActivityPost(
                        layout.Activities[i].Kind,
                        layout.Activities[i].DefaultLabel,
                        fire.x + Mathf.Cos(ang) * radius,
                        fire.y + Mathf.Sin(ang) * radius);
                }
            }
        }

        /// <summary>
        /// Spawn full verified open-world zone structures/props/loot using the same grounded
        /// camp seating / terrain-pad path as wilderness contract camps.
        /// </summary>
        void SpawnOpenZoneGeometry(OpenCampLayoutCatalog.OpenCampLayout zone, Vector3 center)
        {
            if (zone == null || activeRoot == null)
                return;

            CampTerrainPad.Apply(center, zone.Radius);
            OpenCampMeshCache.BeginCampSpawn();
            try
            {
                // Courtyard fire at authored fireLocalXZ, seated on local terrain.
                Vector3 fireWorld = TransformLocal(zone.FireLocalXZ.x, zone.FireLocalXZ.y, center);
                float fireY = OpenCampGrounding.SampleTerrainOrFallback(fireWorld.x, fireWorld.z, center.y);
                fireWorld.y = fireY;
                TrySpawnGroundedBillboard(
                    TextureReader.LightsTextureArchive, LightBrazierRecords[1], fireWorld, activeRoot.transform);
                {
                    GameObject lightGo = new GameObject("OpenZoneCampfireLight");
                    lightGo.transform.SetParent(activeRoot.transform, false);
                    lightGo.transform.position = fireWorld + Vector3.up * 1.15f;
                    campfireLight = lightGo.AddComponent<Light>();
                    campfireLight.type = LightType.Point;
                    campfireLight.range = 48f;
                    campfireLight.intensity = 1.15f;
                    campfireLight.color = new Color(1f, 0.55f, 0.22f, 1f);
                    campLightPhase = HashPick(activeLayoutId, 9) * 0.17f;
                }

                if (zone.Structures != null)
                {
                    for (int i = 0; i < zone.Structures.Length; i++)
                        SpawnOpenZoneMesh(zone.Structures[i], center, null);
                }
                if (zone.Props != null)
                {
                    for (int i = 0; i < zone.Props.Length; i++)
                        SpawnOpenZoneMesh(zone.Props[i], center, null);
                }

                OpenCampLayoutCatalog.CampPlacement[] chests = zone.Chests ?? zone.Loot;
                if (chests != null)
                {
                    for (int i = 0; i < chests.Length; i++)
                    {
                        GameObject go = SpawnOpenZoneMesh(chests[i], center, "OpenZoneLoot_" + i);
                        if (go == null)
                            continue;
                        DaggerfallLoot loot = go.GetComponent<DaggerfallLoot>();
                        if (loot == null)
                            loot = go.AddComponent<DaggerfallLoot>();
                        loot.ContainerType = LootContainerTypes.RandomTreasure;
                        loot.ContainerImage = InventoryContainerImages.Chest;
                        loot.customDrop = true;
                        FillLoot(loot, null, i);
                    }
                }
            }
            finally
            {
                OpenCampMeshCache.EndCampSpawn();
            }
        }

        GameObject SpawnOpenZoneMesh(
            OpenCampLayoutCatalog.CampPlacement placement,
            Vector3 center,
            string objectName)
        {
            try
            {
                Vector3 xz = TransformLocal(placement.LocalX, placement.LocalZ, center);
                bool elevated = OpenCampGrounding.IsElevatedPlacement(placement);

                float y;
                if (elevated)
                {
                    float baseTerrainY = OpenCampGrounding.SampleTerrainOrFallback(xz.x, xz.z, center.y);
                    y = baseTerrainY + placement.GroundOffsetY;
                }
                else
                {
                    Vector3 scale = Vector3.one;
                    if (OpenCampGrounding.IsWallCategory(placement.Category))
                        scale = new Vector3(OpenCampGrounding.WallScaleX, 1f, OpenCampGrounding.WallScaleZ);
                    y = OpenCampGrounding.ComputeGroundedCampMeshY(
                        placement, xz, center, activeYawDegrees, 1.6f, 1.6f, Vector3.zero, scale);
                }

                GameObject go = GameObjectHelper.CreateDaggerfallMeshGameObject(
                    placement.ModelId,
                    activeRoot.transform,
                    makeStatic: false,
                    useExistingObject: null,
                    ignoreCollider: false,
                    convexCollider: false);
                if (go == null)
                    return null;

                go.transform.position = new Vector3(xz.x, y, xz.z);
                go.transform.rotation = Quaternion.Euler(0f, activeYawDegrees + placement.RotYDegrees, 0f);
                if (!string.IsNullOrEmpty(objectName))
                    go.name = objectName;

                if (OpenCampGrounding.IsWallCategory(placement.Category))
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
                if (!elevated && mf != null && mf.sharedMesh != null)
                {
                    Vector3 extents = mf.sharedMesh.bounds.extents;
                    float halfW = extents.x > 0.01f ? extents.x : 1.6f;
                    float halfD = extents.z > 0.01f ? extents.z : 1.6f;
                    float supportY = OpenCampGrounding.ComputeGroundedCampMeshY(
                        placement, xz, center, activeYawDegrees, halfW, halfD,
                        mf.sharedMesh.bounds.center, go.transform.lossyScale);
                    y = OpenCampGrounding.ApplyMeshPivotGroundOffset(supportY, mf.sharedMesh, go.transform.lossyScale);
                    go.transform.position = new Vector3(xz.x, y, xz.z);
                }

                return go;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("QuestSetPieceEncounterController: open-zone mesh "
                    + placement.ModelId + " failed - " + ex.Message);
                return null;
            }
        }

        // Compatibility shim for older call sites that still pass baseTerrainY.
        GameObject SpawnOpenZoneMesh(
            OpenCampLayoutCatalog.CampPlacement placement,
            Vector3 center,
            float unusedBaseTerrainY,
            string objectName)
        {
            return SpawnOpenZoneMesh(placement, center, objectName);
        }

        void SpawnOpenZoneInteractables(OpenCampLayoutCatalog.OpenCampLayout zone, Vector3 center)
        {
            if (zone == null || activeRoot == null)
                return;
            float baseTerrainY = center.y;

            if (zone.Doors != null)
            {
                for (int i = 0; i < zone.Doors.Length; i++)
                {
                    OpenCampLayoutCatalog.CampDoor door = zone.Doors[i];
                    var placement = new OpenCampLayoutCatalog.CampPlacement(
                        door.ModelId, door.LocalX, door.LocalZ, door.RotYDegrees, door.GroundOffsetY,
                        door.Tag, door.Category);
                    GameObject go = SpawnOpenZoneMesh(placement, center, baseTerrainY, "OpenZoneDoor_" + i);
                    if (go == null)
                        continue;
                    BoxCollider box = go.GetComponent<BoxCollider>();
                    if (box == null)
                        box = go.AddComponent<BoxCollider>();
                    OpenZoneDoor activable = go.AddComponent<OpenZoneDoor>();
                    activable.Configure(door.Locked, door.LockpickingDC);
                }
            }

            if (zone.Ladders != null)
            {
                for (int i = 0; i < zone.Ladders.Length; i++)
                {
                    OpenCampLayoutCatalog.CampLadder ladder = zone.Ladders[i];
                    var placement = new OpenCampLayoutCatalog.CampPlacement(
                        ladder.ModelId, ladder.LocalX, ladder.LocalZ, ladder.RotYDegrees, ladder.GroundOffsetY,
                        ladder.Tag, ladder.Category);
                    GameObject go = SpawnOpenZoneMesh(placement, center, baseTerrainY, "OpenZoneLadder_" + i);
                    if (go == null)
                        continue;

                    Vector3 baseXz = TransformLocal(ladder.LocalX, ladder.LocalZ, center);
                    Quaternion yaw = Quaternion.Euler(0f, activeYawDegrees + ladder.RotYDegrees, 0f);
                    Vector3 front = yaw * Vector3.forward * 1.1f;
                    Vector3 bottomPos = new Vector3(
                        baseXz.x + front.x,
                        baseTerrainY + ladder.BaseY + 0.10f,
                        baseXz.z + front.z);
                    Vector3 topXz = TransformLocal(ladder.TopX, ladder.TopZ, center);
                    // Deck-surface seed; OpenZoneLadder seats the player with inward step + CC height.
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

            if (zone.Notes != null)
            {
                for (int i = 0; i < zone.Notes.Length; i++)
                {
                    OpenCampLayoutCatalog.CampNote note = zone.Notes[i];
                    Vector3 xz = TransformLocal(note.LocalX, note.LocalZ, center);
                    Vector3 pos = new Vector3(xz.x, baseTerrainY + note.YOffset, xz.z);
                    var go = new GameObject("OpenZoneNote_" + i);
                    go.transform.SetParent(activeRoot.transform, true);
                    go.transform.position = pos;
                    OpenZoneCellarHatch.BuildParchmentVisual(go);
                    SphereCollider col = go.AddComponent<SphereCollider>();
                    col.radius = 0.45f;
                    col.isTrigger = true;
                    OpenZoneNote activable = go.AddComponent<OpenZoneNote>();
                    activable.Configure(note.Title, note.Text);
                }
            }

            if (zone.CellarHatch != null)
            {
                OpenCampLayoutCatalog.CampCellarHatch hatch = zone.CellarHatch;
                var placement = new OpenCampLayoutCatalog.CampPlacement(
                    hatch.ModelId != 0 ? hatch.ModelId : 41704u,
                    hatch.LocalX, hatch.LocalZ, hatch.RotYDegrees, hatch.GroundOffsetY,
                    hatch.Tag, hatch.Category);
                GameObject go = SpawnOpenZoneMesh(placement, center, baseTerrainY, "OpenZoneCellarHatch");
                if (go != null)
                {
                    Vector3 xz = TransformLocal(hatch.LocalX, hatch.LocalZ, center);
                    Vector3 surfaceReturn = new Vector3(xz.x + 1.5f, baseTerrainY + 0.1f, xz.z);
                    BoxCollider box = go.GetComponent<BoxCollider>();
                    if (box == null)
                        box = go.AddComponent<BoxCollider>();
                    box.isTrigger = true;
                    // Pass null contract so cellar guardians stay at 0 for non-combat quests;
                    // combat quests still get surface foes from SpawnOpenZoneOrStrongholdCombat.
                    OpenZoneCellarHatch activable = go.AddComponent<OpenZoneCellarHatch>();
                    activable.Configure(hatch, activeRoot.transform, null, surfaceReturn);
                }
            }
        }

        void SpawnOpenZoneOrStrongholdCombat(
            OpenCampLayoutCatalog.OpenCampLayout openZone,
            QuestSetPieceLayout layout,
            Vector3 center,
            ModernQuestArcState arcState,
            ModernQuestStage stage)
        {
            if (openZone != null && openZone.Enemies != null && openZone.Enemies.Length > 0)
            {
                MobileTypes guardType = stage.SetPieceGuardType != 0
                    ? stage.SetPieceGuardType
                    : MobileTypes.Warrior;
                MobileTypes bossType = stage.SetPieceBossType != 0
                    ? stage.SetPieceBossType
                    : MobileTypes.Warrior;

                // Always spawn every authored open-zone enemy across sections. RequiredFoes only
                // gates set-piece combat completion — never suppresses distributed pocket guards.
                int spawnedFoes = 0;
                for (int i = 0; i < openZone.Enemies.Length; i++)
                {
                    OpenCampLayoutCatalog.CampEnemySlot slot = openZone.Enemies[i];
                    Vector3 xz = TransformLocal(slot.LocalX, slot.LocalZ, center);
                    float baseTerrainY = center.y;
                    Vector3 foePos = new Vector3(xz.x, baseTerrainY, xz.z);
                    float yOff = slot.YOffset;
                    if (yOff >= 2.5f)
                        foePos.y = baseTerrainY + yOff + 0.10f;

                    bool isBoss = slot.Role == OpenCampLayoutCatalog.EnemyRole.Commander
                        && layout.Kind == QuestSetPieceKind.StrongholdBoss;
                    MobileTypes foe = isBoss ? bossType : guardType;

                    Vector3 facing = Quaternion.Euler(0f, slot.FacingYaw + activeYawDegrees, 0f) * Vector3.forward;
                    Vector3[] worldWps = null;
                    if (slot.Waypoints != null && slot.Waypoints.Length >= 2)
                    {
                        worldWps = new Vector3[slot.Waypoints.Length];
                        for (int w = 0; w < slot.Waypoints.Length; w++)
                        {
                            Vector3 wp = TransformLocal(slot.Waypoints[w].x, slot.Waypoints[w].y, center);
                            float gy = yOff >= 2.5f ? baseTerrainY + yOff : baseTerrainY;
                            worldWps[w] = new Vector3(wp.x, gy, wp.z);
                        }
                    }

                    if (TryPlaceFoe(foePos, foe, slot.Role, facing, worldWps, center, isBoss, stage, arcState, yOff))
                        spawnedFoes++;
                }
                return;
            }

            if (layout.Kind == QuestSetPieceKind.StrongholdBoss)
                SpawnStrongholdCombat(layout, center, arcState, stage);
        }

        static float ComputeYawFacingPlayer(Vector3 center)
        {
            Vector3 playerPos = center + Vector3.forward * 40f;
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerObject != null)
                    playerPos = GameManager.Instance.PlayerObject.transform.position;
            }
            catch { /* player mid-transition */ }

            Vector3 towardPlayer = playerPos - center;
            towardPlayer.y = 0f;
            if (towardPlayer.sqrMagnitude < 0.01f)
                towardPlayer = -Vector3.forward;
            towardPlayer.Normalize();
            // Local south (0,0,-1) rotated by yaw Y should equal towardPlayer.
            return Mathf.Atan2(towardPlayer.x, -towardPlayer.z) * Mathf.Rad2Deg;
        }

        Vector3 TransformLocal(float localX, float localZ, Vector3 center)
        {
            Quaternion yaw = Quaternion.Euler(0f, activeYawDegrees, 0f);
            Vector3 offset = yaw * new Vector3(localX, 0f, localZ);
            return center + offset;
        }

        void SpawnFires(QuestSetPieceLayout layout, Vector3 center)
        {
            if (layout.Fires == null || activeRoot == null)
                return;
            for (int i = 0; i < layout.Fires.Length; i++)
            {
                Vector2 f = layout.Fires[i];
                Vector3 fireWorld = TransformLocal(f.x, f.y, center);
                float fireY = SampleTerrainHeight(fireWorld.x, fireWorld.z);
                if (fireY > float.MinValue * 0.5f)
                    fireWorld.y = fireY;
                else
                    fireWorld.y = center.y;

                int fireRec = LightBrazierRecords[HashPick(activeLayoutId, 3 + i) % LightBrazierRecords.Length];
                TrySpawnGroundedBillboard(
                    TextureReader.LightsTextureArchive, fireRec, fireWorld, activeRoot.transform);

                if (i == 0)
                {
                    GameObject lightGo = new GameObject("SetPieceCampfireLight");
                    lightGo.transform.SetParent(activeRoot.transform, false);
                    lightGo.transform.position = fireWorld + Vector3.up * 1.15f;
                    campfireLight = lightGo.AddComponent<Light>();
                    campfireLight.type = LightType.Point;
                    campfireLight.range = 48f;
                    campfireLight.intensity = 1.15f;
                    campfireLight.color = new Color(1f, 0.55f, 0.22f, 1f);
                    campLightPhase = HashPick(activeLayoutId, 9) * 0.17f;
                }
            }
        }

        void SpawnStructures(QuestSetPieceLayout layout, Vector3 center)
        {
            if (layout.Structures == null)
                return;
            for (int i = 0; i < layout.Structures.Length; i++)
                TrySpawnStructure(layout.Structures[i], center);
        }

        bool TrySpawnStructure(QuestSetPiecePlacement placement, Vector3 center)
        {
            try
            {
                Vector3 xz = TransformLocal(placement.X, placement.Z, center);
                float terrainY = SampleTerrainHeight(xz.x, xz.z);
                if (terrainY <= float.MinValue * 0.5f)
                    terrainY = center.y;

                float seat = placement.ModelId == ClimbableStairsModelId ? 0f : 0.08f;
                float y = terrainY + placement.GroundOffsetY - seat;

                GameObject go = GameObjectHelper.CreateDaggerfallMeshGameObject(
                    (uint)placement.ModelId,
                    activeRoot.transform,
                    makeStatic: false,
                    useExistingObject: null,
                    ignoreCollider: false,
                    convexCollider: false);
                if (go == null)
                    return false;

                go.transform.position = new Vector3(xz.x, y, xz.z);
                go.transform.rotation = Quaternion.Euler(0f, activeYawDegrees + placement.RotY, 0f);
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("QuestSetPieceEncounterController: structure "
                    + placement.ModelId + " failed - " + ex.Message);
                return false;
            }
        }

        void SpawnLoot(QuestSetPieceLayout layout, Vector3 center, ModernQuestArcState arcState)
        {
            if (layout.Loot == null)
                return;
            for (int i = 0; i < layout.Loot.Length; i++)
                TrySpawnLoot(layout.Loot[i], center, arcState, i);
        }

        bool TrySpawnLoot(QuestSetPiecePlacement placement, Vector3 center, ModernQuestArcState arcState, int lootIndex)
        {
            try
            {
                Vector3 xz = TransformLocal(placement.X, placement.Z, center);
                float terrainY = SampleTerrainHeight(xz.x, xz.z);
                if (terrainY <= float.MinValue * 0.5f)
                    terrainY = center.y;
                float y = terrainY + placement.GroundOffsetY;

                GameObject go = GameObjectHelper.CreateDaggerfallMeshGameObject(
                    (uint)placement.ModelId,
                    activeRoot.transform,
                    makeStatic: false,
                    useExistingObject: null,
                    ignoreCollider: false,
                    convexCollider: false);
                if (go == null)
                    return false;

                go.transform.position = new Vector3(xz.x, y, xz.z);
                go.transform.rotation = Quaternion.Euler(0f, activeYawDegrees + placement.RotY, 0f);
                go.name = "QuestSetPieceLoot_" + placement.ModelId;

                DaggerfallLoot loot = go.GetComponent<DaggerfallLoot>();
                if (loot == null)
                    loot = go.AddComponent<DaggerfallLoot>();
                loot.ContainerType = LootContainerTypes.RandomTreasure;
                loot.ContainerImage = InventoryContainerImages.Chest;
                loot.customDrop = true;
                FillLoot(loot, arcState, lootIndex);
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("QuestSetPieceEncounterController: loot "
                    + placement.ModelId + " failed - " + ex.Message);
                return false;
            }
        }

        static void FillLoot(DaggerfallLoot loot, ModernQuestArcState arcState, int lootIndex)
        {
            if (loot == null || loot.Items == null)
                return;
            loot.Items.Clear();

            int level = 1;
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerEntity != null)
                    level = Mathf.Max(1, GameManager.Instance.PlayerEntity.Level);
            }
            catch { /* player unavailable */ }

            string seedKey = arcState != null ? (arcState.ArcId + ":" + arcState.StageId) : "qsp";
            int seed = HashPick(seedKey, 200 + lootIndex);
            int gold = 18 + (seed % (24 + level * 9));
            loot.Items.AddItem(ItemBuilder.CreateGoldPieces(gold));

            int extras = 1 + (seed % 2);
            for (int i = 0; i < extras; i++)
            {
                int pick = HashPick(seedKey, 310 + lootIndex * 3 + i) % 3;
                if (pick == 0)
                    loot.Items.AddItem(ItemBuilder.CreateRandomPotion());
                else if (pick == 1)
                    loot.Items.AddItem(ItemBuilder.CreateRandomGem());
                else
                    loot.Items.AddItem(ItemBuilder.CreateRandomIngredient());
            }
        }

        void SpawnNpcs(
            QuestSetPieceLayout layout,
            Vector3 center,
            ModernQuestArcState arcState,
            ModernQuestStage stage,
            ModernQuestArc arc)
        {
            if (layout.Npcs == null)
                return;
            for (int i = 0; i < layout.Npcs.Length; i++)
            {
                QuestSetPieceNpcPost post = layout.Npcs[i];
                Vector3 xz = TransformLocal(post.X, post.Z, center);
                float terrainY = SampleTerrainHeight(xz.x, xz.z);
                if (terrainY <= float.MinValue * 0.5f)
                    terrainY = center.y;
                Vector3 pos = new Vector3(xz.x, terrainY, xz.z);

                int archive = NpcArchives[HashPick(post.Role, 11) % NpcArchives.Length];
                int record = NpcRecords[HashPick(post.Role, 13) % NpcRecords.Length];
                GameObject go = null;
                try
                {
                    go = GameObjectHelper.CreateDaggerfallBillboardGameObject(archive, record, activeRoot.transform);
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning("QuestSetPieceEncounterController: NPC billboard failed - " + ex.Message);
                }
                if (go == null)
                    continue;

                go.transform.position = pos;
                Billboard billboard = go.GetComponent<Billboard>();
                if (billboard != null)
                    billboard.AlignToBase();

                // Disable camera-facing billboard so we face the player body instead.
                if (billboard != null)
                    billboard.enabled = false;

                SphereCollider col = go.GetComponent<SphereCollider>();
                if (col == null)
                    col = go.AddComponent<SphereCollider>();
                col.radius = 0.55f;
                col.center = new Vector3(0f, 0.9f, 0f);
                col.isTrigger = true;

                string displayName = !string.IsNullOrEmpty(stage.SetPieceNpcName) && i == 0
                    ? stage.SetPieceNpcName
                    : post.DefaultLabel;
                string line = !string.IsNullOrEmpty(stage.SetPieceNpcLine)
                    ? stage.SetPieceNpcLine
                    : "Keep your eyes open around this camp.";

                QuestSetPieceNpcActivator act = go.AddComponent<QuestSetPieceNpcActivator>();
                act.Configure(arcState.ArcId, stage.Id, displayName, line, i == 0);

                QuestSetPieceBillboardFacePlayer face = go.AddComponent<QuestSetPieceBillboardFacePlayer>();
                face.Configure();
            }
        }

        void SpawnActivities(
            QuestSetPieceLayout layout,
            Vector3 center,
            ModernQuestArcState arcState,
            ModernQuestStage stage,
            ModernQuestArc arc)
        {
            if (layout.Activities == null)
                return;
            for (int i = 0; i < layout.Activities.Length; i++)
            {
                QuestSetPieceActivityPost post = layout.Activities[i];
                Vector3 xz = TransformLocal(post.X, post.Z, center);
                float terrainY = SampleTerrainHeight(xz.x, xz.z);
                if (terrainY <= float.MinValue * 0.5f)
                    terrainY = center.y;
                Vector3 pos = new Vector3(xz.x, terrainY, xz.z);

                string clueLine = post.DefaultLabel;
                if (stage.SetPieceClueLines != null && i < stage.SetPieceClueLines.Length
                    && !string.IsNullOrEmpty(stage.SetPieceClueLines[i]))
                    clueLine = stage.SetPieceClueLines[i];

                GameObject go = SpawnActivityVisual(post.Kind, pos, post.DefaultLabel, i);
                if (go == null)
                    continue;

                QuestSetPieceActivityActivator act = go.AddComponent<QuestSetPieceActivityActivator>();
                act.Configure(
                    arcState.ArcId,
                    stage.Id,
                    i,
                    post.Kind,
                    post.DefaultLabel,
                    clueLine,
                    layout.Kind == QuestSetPieceKind.StrongholdBoss,
                    layout.Activities.Length);
            }
        }

        GameObject SpawnActivityVisual(QuestSetPieceActivityKind kind, Vector3 pos, string label, int index)
        {
            try
            {
                switch (kind)
                {
                    case QuestSetPieceActivityKind.Clue:
                    {
                        // Subtle grounded parchment - no glowing beams, no ModernQuestClueNote side-effects.
                        GameObject go = new GameObject("SetPieceClue_" + index);
                        go.transform.SetParent(activeRoot.transform, false);
                        go.transform.position = pos + Vector3.up * 0.02f;
                        float yaw = ((HashPick(label, 17) % 50) - 25);
                        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

                        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                        quad.name = "ClueParchment";
                        Object.Destroy(quad.GetComponent<Collider>());
                        quad.transform.SetParent(go.transform, false);
                        quad.transform.localPosition = new Vector3(0f, 0.012f, 0f);
                        quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                        quad.transform.localScale = new Vector3(0.22f, 0.28f, 0.22f);
                        MeshRenderer mr = quad.GetComponent<MeshRenderer>();
                        if (mr != null)
                        {
                            Shader shader = Shader.Find("Daggerfall/Diffuse")
                                ?? Shader.Find("Standard")
                                ?? Shader.Find("Diffuse")
                                ?? Shader.Find("Unlit/Color");
                            if (shader != null)
                            {
                                Material mat = new Material(shader);
                                mat.color = new Color(0.82f, 0.74f, 0.55f, 1f);
                                mr.sharedMaterial = mat;
                            }
                            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                            mr.receiveShadows = true;
                        }

                        SphereCollider col = go.AddComponent<SphereCollider>();
                        col.radius = 0.28f;
                        col.center = new Vector3(0f, 0.08f, 0f);
                        col.isTrigger = true;
                        return go;
                    }
                    case QuestSetPieceActivityKind.Brazier:
                    {
                        GameObject go = new GameObject("SetPieceBrazier_" + index);
                        go.transform.SetParent(activeRoot.transform, false);
                        go.transform.position = pos;
                        TrySpawnGroundedBillboard(
                            TextureReader.LightsTextureArchive, 0, pos, go.transform);
                        SphereCollider col = go.AddComponent<SphereCollider>();
                        col.radius = 0.6f;
                        col.center = new Vector3(0f, 0.5f, 0f);
                        col.isTrigger = true;
                        return go;
                    }
                    case QuestSetPieceActivityKind.Ward:
                    {
                        // Small standing stone mesh as a ward marker.
                        GameObject go = GameObjectHelper.CreateDaggerfallMeshGameObject(
                            41723u, activeRoot.transform, false, null, false, false);
                        if (go == null)
                        {
                            go = new GameObject("SetPieceWard_" + index);
                            go.transform.SetParent(activeRoot.transform, false);
                        }
                        go.transform.position = pos + Vector3.up * 0.05f;
                        go.transform.rotation = Quaternion.Euler(0f, activeYawDegrees, 0f);
                        SphereCollider col = go.GetComponent<SphereCollider>();
                        if (col == null)
                            col = go.AddComponent<SphereCollider>();
                        col.radius = 0.7f;
                        col.center = new Vector3(0f, 0.6f, 0f);
                        col.isTrigger = true;
                        return go;
                    }
                    case QuestSetPieceActivityKind.Captive:
                    {
                        int archive = NpcArchives[HashPick(label, 21) % NpcArchives.Length];
                        int record = NpcRecords[HashPick(label, 23) % NpcRecords.Length];
                        GameObject go = GameObjectHelper.CreateDaggerfallBillboardGameObject(
                            archive, record, activeRoot.transform);
                        if (go == null)
                            return null;
                        go.transform.position = pos;
                        Billboard bb = go.GetComponent<Billboard>();
                        if (bb != null)
                        {
                            bb.AlignToBase();
                            bb.enabled = false;
                        }
                        go.AddComponent<QuestSetPieceBillboardFacePlayer>().Configure();
                        SphereCollider col = go.GetComponent<SphereCollider>();
                        if (col == null)
                            col = go.AddComponent<SphereCollider>();
                        col.radius = 0.55f;
                        col.center = new Vector3(0f, 0.9f, 0f);
                        col.isTrigger = true;
                        return go;
                    }
                    case QuestSetPieceActivityKind.Sabotage:
                    default:
                    {
                        uint modelId = (index % 2 == 0) ? 41827u : 41812u;
                        GameObject go = GameObjectHelper.CreateDaggerfallMeshGameObject(
                            modelId, activeRoot.transform, false, null, false, false);
                        if (go == null)
                        {
                            go = new GameObject("SetPieceSabotage_" + index);
                            go.transform.SetParent(activeRoot.transform, false);
                        }
                        go.transform.position = pos + Vector3.up * 0.05f;
                        go.transform.rotation = Quaternion.Euler(0f, activeYawDegrees + 20f, 0f);
                        SphereCollider col = go.GetComponent<SphereCollider>();
                        if (col == null)
                            col = go.AddComponent<SphereCollider>();
                        col.radius = 0.65f;
                        col.center = new Vector3(0f, 0.4f, 0f);
                        col.isTrigger = true;
                        return go;
                    }
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("QuestSetPieceEncounterController: activity visual failed - " + ex.Message);
                return null;
            }
        }

        void SpawnStrongholdCombat(
            QuestSetPieceLayout layout,
            Vector3 center,
            ModernQuestArcState arcState,
            ModernQuestStage stage)
        {
            MobileTypes guardType = stage.SetPieceGuardType != 0
                ? stage.SetPieceGuardType
                : MobileTypes.Warrior;
            MobileTypes bossType = stage.SetPieceBossType != 0
                ? stage.SetPieceBossType
                : MobileTypes.Warrior;

            if (layout.Enemies != null)
            {
                for (int i = 0; i < layout.Enemies.Length; i++)
                {
                    QuestSetPieceEnemyPost post = layout.Enemies[i];
                    Vector3 xz = TransformLocal(post.X, post.Z, center);
                    Vector3 foePos;
                    if (!TryFindDryGroundNear(xz, 6f, 10, out foePos))
                        foePos = new Vector3(xz.x, center.y, xz.z);

                    bool elevatedLookout = IsLookoutRole(post.Role);
                    if (elevatedLookout)
                        foePos.y += LookoutDeckHeight;

                    OpenCampLayoutCatalog.EnemyRole role = MapEnemyRole(post.Role);
                    Vector3 facing = Vector3.forward;
                    Vector3[] worldWps = null;
                    ResolveEnemyFacingAndWaypoints(post, role, center, out facing, out worldWps);

                    TryPlaceFoe(foePos, guardType, role, facing, worldWps, center, isBoss: false, stage, arcState);
                }
            }

            if (layout.HasBoss)
            {
                Vector3 bossXz = TransformLocal(layout.BossPos.x, layout.BossPos.y, center);
                Vector3 bossPos;
                if (!TryFindDryGroundNear(bossXz, 6f, 10, out bossPos))
                    bossPos = new Vector3(bossXz.x, center.y, bossXz.z);

                if (LayoutHasDais(layout))
                    bossPos.y += DaisBossHeight;

                Vector3 bossFacing = center - bossPos;
                bossFacing.y = 0f;
                if (bossFacing.sqrMagnitude < 0.01f)
                    bossFacing = Vector3.forward;

                TryPlaceFoe(
                    bossPos,
                    bossType,
                    OpenCampLayoutCatalog.EnemyRole.FireGuard,
                    bossFacing.normalized,
                    null,
                    center,
                    isBoss: true,
                    stage,
                    arcState);
            }
        }

        static bool LayoutHasDais(QuestSetPieceLayout layout)
        {
            if (layout == null || layout.Structures == null)
                return false;
            for (int i = 0; i < layout.Structures.Length; i++)
            {
                if (layout.Structures[i].ModelId == (int)DaisModelId)
                    return true;
            }
            return false;
        }

        static bool IsLookoutRole(string role)
        {
            return !string.IsNullOrEmpty(role)
                && role.IndexOf("Lookout", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static bool IsPatrolRole(string role)
        {
            if (string.IsNullOrEmpty(role))
                return false;
            return role.IndexOf("Patrol", System.StringComparison.OrdinalIgnoreCase) >= 0
                || role.IndexOf("GatePatrol", System.StringComparison.OrdinalIgnoreCase) >= 0
                || role.IndexOf("MidPatrol", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static OpenCampLayoutCatalog.EnemyRole MapEnemyRole(string role)
        {
            if (IsLookoutRole(role))
                return OpenCampLayoutCatalog.EnemyRole.Lookout;
            if (IsPatrolRole(role))
                return OpenCampLayoutCatalog.EnemyRole.Patrol;
            if (!string.IsNullOrEmpty(role)
                && role.IndexOf("Commander", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return OpenCampLayoutCatalog.EnemyRole.Commander;
            return OpenCampLayoutCatalog.EnemyRole.FireGuard;
        }

        void ResolveEnemyFacingAndWaypoints(
            QuestSetPieceEnemyPost post,
            OpenCampLayoutCatalog.EnemyRole role,
            Vector3 center,
            out Vector3 facing,
            out Vector3[] worldWps)
        {
            worldWps = null;
            Vector3 slotWorld = TransformLocal(post.X, post.Z, center);
            if (role == OpenCampLayoutCatalog.EnemyRole.Lookout)
            {
                Vector3 outward = slotWorld - center;
                outward.y = 0f;
                facing = outward.sqrMagnitude > 0.01f ? outward.normalized : -Vector3.forward;
            }
            else
            {
                Vector3 inward = center - slotWorld;
                inward.y = 0f;
                facing = inward.sqrMagnitude > 0.01f ? inward.normalized : Vector3.forward;
            }

            if (role == OpenCampLayoutCatalog.EnemyRole.Patrol
                && post.Waypoints != null
                && post.Waypoints.Length >= 2)
            {
                worldWps = new Vector3[post.Waypoints.Length];
                for (int w = 0; w < post.Waypoints.Length; w++)
                {
                    Vector3 wp = TransformLocal(post.Waypoints[w].x, post.Waypoints[w].y, center);
                    float gy = SampleTerrainHeight(wp.x, wp.z);
                    worldWps[w] = new Vector3(wp.x, gy > float.MinValue * 0.5f ? gy : center.y, wp.z);
                }
            }
        }

        bool TryPlaceFoe(
            Vector3 position,
            MobileTypes foeType,
            OpenCampLayoutCatalog.EnemyRole role,
            Vector3 facing,
            Vector3[] worldWaypoints,
            Vector3 campCenter,
            bool isBoss,
            ModernQuestStage stage,
            ModernQuestArcState arcState)
        {
            return TryPlaceFoe(
                position, foeType, role, facing, worldWaypoints, campCenter,
                isBoss, stage, arcState, spawnYOffset: 0f);
        }

        bool TryPlaceFoe(
            Vector3 position,
            MobileTypes foeType,
            OpenCampLayoutCatalog.EnemyRole role,
            Vector3 facing,
            Vector3[] worldWaypoints,
            Vector3 campCenter,
            bool isBoss,
            ModernQuestStage stage,
            ModernQuestArcState arcState,
            float spawnYOffset)
        {
            try
            {
                Vector3 spawnPos = position;
                if (IsAtOrBelowWater(spawnPos))
                {
                    if (!TryFindDryGroundNear(position, 12f, 14, out spawnPos))
                        return false;
                    if (role == OpenCampLayoutCatalog.EnemyRole.Lookout)
                        spawnPos.y += LookoutDeckHeight;
                    if (spawnYOffset >= 2.5f)
                        spawnPos.y = campCenter.y + spawnYOffset + 0.10f;
                }

                GameObject[] foes = GameObjectHelper.CreateFoeGameObjects(spawnPos, foeType, 1);
                if (foes == null || foes.Length == 0 || foes[0] == null)
                    return false;
                GameObject go = foes[0];

                CharacterController cc = go.GetComponent<CharacterController>();
                if (cc != null)
                {
                    Vector3 p = go.transform.position;
                    go.transform.position = new Vector3(spawnPos.x, p.y, spawnPos.z);
                    GameObjectHelper.AlignControllerToGround(cc);
                    if (role == OpenCampLayoutCatalog.EnemyRole.Lookout
                        || spawnYOffset >= 2.5f
                        || (isBoss && LayoutHasDaisFromStage(stage)))
                    {
                        // Preserve elevated lookout / slab / dais height after ground align.
                        Vector3 elevated = go.transform.position;
                        elevated.y = spawnPos.y;
                        go.transform.position = elevated;
                    }
                }

                ApplyFoeTeam(go);

                OpenCampEnemyTactics tactics = go.AddComponent<OpenCampEnemyTactics>();
                tactics.Configure(role, worldWaypoints, facing, campCenter, spawnYOffset);
                if (facing.sqrMagnitude > 0.001f)
                {
                    Vector3 flat = facing;
                    flat.y = 0f;
                    if (flat.sqrMagnitude > 0.001f)
                        go.transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
                }

                if (isBoss)
                {
                    QuestSetPieceBossTag bossTag = go.AddComponent<QuestSetPieceBossTag>();
                    bossTag.Bind(arcState.ArcId, stage.Id);

                    DaggerfallEntityBehaviour beh = go.GetComponent<DaggerfallEntityBehaviour>();
                    if (beh != null && beh.Entity != null)
                    {
                        if (!string.IsNullOrEmpty(stage.SetPieceBossName))
                            beh.Entity.Name = stage.SetPieceBossName;

                        float scale = arcState.StageSetPieceBossWeakened ? BossHpScaleWeakened : BossHpScaleFull;
                        int maxHp = Mathf.Max(1, Mathf.RoundToInt(beh.Entity.MaxHealth * scale));
                        beh.Entity.MaxHealth = maxHp;
                        beh.Entity.CurrentHealth = maxHp;
                        liveBoss = beh;
                        EnsureBossRimGlow();
                    }
                }

                go.SetActive(true);
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("QuestSetPieceEncounterController: foe spawn failed - " + ex.Message);
                return false;
            }
        }

        bool LayoutHasDaisFromStage(ModernQuestStage stage)
        {
            QuestSetPieceLayout layout;
            if (!QuestSetPieceCatalog.TryGet(stage.SetPieceId, out layout))
                return false;
            return LayoutHasDais(layout);
        }

        static void ApplyFoeTeam(GameObject go)
        {
            if (go == null)
                return;
            DaggerfallEntityBehaviour beh = go.GetComponent<DaggerfallEntityBehaviour>();
            if (beh == null)
                return;
            EnemyEntity enemy = beh.Entity as EnemyEntity;
            if (enemy == null)
                return;
            enemy.Team = SetPieceFoeTeam;
            enemy.SuppressInfighting = true;
        }

        void EnsureBossRimGlow()
        {
            if (bossRimGlow != null)
                return;
            if (activeRoot == null)
                return;
            GameObject go = new GameObject("SetPieceBossRimGlow");
            go.transform.SetParent(activeRoot.transform, false);
            bossRimGlow = go.AddComponent<Light>();
            bossRimGlow.type = LightType.Point;
            bossRimGlow.shadows = LightShadows.None;
            bossRimGlow.renderMode = LightRenderMode.ForcePixel;
            bossRimGlow.range = 10f;
            bossRimGlow.intensity = 1.35f;
            bossRimGlow.enabled = false;
        }

        void UpdateBossPresentation()
        {
            var hud = DaggerfallUI.Instance != null ? DaggerfallUI.Instance.DaggerfallHUD : null;
            HUDBossHealthBanner banner = hud != null ? hud.BossHealthBanner : null;

            if (liveBoss == null || liveBoss.Entity == null || liveBoss.Entity.CurrentHealth <= 0)
            {
                if (bossRimGlow != null)
                    bossRimGlow.enabled = false;
                if (banner != null && liveBoss == null)
                    banner.Clear();
                return;
            }

            EnsureBossRimGlow();
            if (bossRimGlow != null)
            {
                bossRimGlow.enabled = true;
                bossRimGlow.transform.position = liveBoss.transform.position + Vector3.up * 1.2f;
                float time = Time.time;
                float pulse = 1f + 0.1f * Mathf.Sin(time * 2.2f) + 0.05f * Mathf.Sin(time * 5.5f);
                bossRimGlow.intensity = 1.35f * pulse;
                bossRimGlow.color = Color.Lerp(
                    new Color(1f, 0.45f, 0.18f),
                    new Color(1f, 0.7f, 0.35f),
                    0.5f + 0.5f * Mathf.Sin(time * 1.4f));
            }

            bool showBanner = false;
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerObject != null)
                {
                    float dist = Vector3.Distance(
                        GameManager.Instance.PlayerObject.transform.position,
                        liveBoss.transform.position);
                    showBanner = dist <= BossBannerRange;
                }
            }
            catch { /* player mid-transition */ }

            // Also show if the boss has taken damage.
            if (!showBanner && liveBoss.Entity.CurrentHealth < liveBoss.Entity.MaxHealth)
                showBanner = true;

            if (banner != null)
            {
                if (showBanner)
                    banner.ShowBoss(liveBoss);
                else
                    banner.Clear();
            }
        }

        void OnEnemyDeath(object sender, System.EventArgs e)
        {
            EnemyDeath death = sender as EnemyDeath;
            if (death == null)
                return;

            QuestSetPieceBossTag tag = death.GetComponent<QuestSetPieceBossTag>();
            if (tag == null || string.IsNullOrEmpty(tag.ArcId))
                return;

            if (liveBoss != null && death.GetComponent<DaggerfallEntityBehaviour>() == liveBoss)
                liveBoss = null;

            if (bossRimGlow != null)
                bossRimGlow.enabled = false;
            try
            {
                var hud = DaggerfallUI.Instance != null ? DaggerfallUI.Instance.DaggerfallHUD : null;
                if (hud != null && hud.BossHealthBanner != null)
                    hud.BossHealthBanner.Clear();
            }
            catch { /* HUD may not exist */ }

            // Modest gold bonus for clearing the stronghold boss.
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerEntity != null)
                {
                    int level = Mathf.Max(1, GameManager.Instance.PlayerEntity.Level);
                    int gold = 40 + level * 12;
                    GameManager.Instance.PlayerEntity.GoldPieces += gold;
                    ModernQuestToast.Show("Claimed " + gold + " gold from the fallen champion.");
                }
            }
            catch { /* player unavailable */ }

            if (DynamicQuestDirector.Instance != null)
                DynamicQuestDirector.Instance.NotifySetPieceBossSlain(tag.ArcId, tag.StageId);
        }

        /// <summary>
        /// Called by activity activators after Zone 2 objectives weaken the live boss.
        /// </summary>
        public void ApplyBossWeakened(string arcId, string stageId)
        {
            if (ModernQuestStateStore.Instance == null)
                return;
            var state = ModernQuestStateStore.Instance.GetOrCreateArc(arcId);
            if (state.Completed || state.StageId != stageId)
                return;
            if (state.StageSetPieceBossWeakened)
                return;

            state.StageSetPieceBossWeakened = true;
            ModernQuestStateStore.Instance.Save();

            ModernQuestArc def;
            ModernQuestStage stage;
            if (ModernQuestCatalog.TryGetArc(arcId, out def)
                && ModernQuestCatalog.TryGetStage(def, stageId, out stage)
                && !string.IsNullOrEmpty(stage.SetPiecePreBossToast))
            {
                ModernQuestToast.Show(stage.SetPiecePreBossToast);
            }

            if (liveBoss != null && liveBoss.Entity != null)
            {
                int maxHp = liveBoss.Entity.MaxHealth;
                int curHp = liveBoss.Entity.CurrentHealth;
                int newMax = Mathf.Max(1, Mathf.RoundToInt(maxHp * (1f - BossWeakenFraction)));
                int floorHp = Mathf.Max(1, Mathf.RoundToInt(maxHp * BossWeakenFloor));
                int newCur = Mathf.Max(floorHp, Mathf.RoundToInt(curHp * (1f - BossWeakenFraction)));
                if (newCur > newMax)
                    newCur = newMax;
                liveBoss.Entity.MaxHealth = newMax;
                liveBoss.Entity.CurrentHealth = newCur;

                // Subtle flash cue.
                if (bossRimGlow != null)
                {
                    bossRimGlow.enabled = true;
                    bossRimGlow.intensity = 2.4f;
                }
                try
                {
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.Hit1);
                }
                catch { /* audio optional */ }
            }
        }

        public bool IsActivityConsumed(int index)
        {
            return consumedActivities.Contains(index);
        }

        public void MarkActivityConsumed(int index)
        {
            consumedActivities.Add(index);
        }

        void Despawn()
        {
            CampTerrainPad.Restore();

            liveBoss = null;
            if (bossRimGlow != null)
            {
                Destroy(bossRimGlow.gameObject);
                bossRimGlow = null;
            }
            try
            {
                var hud = DaggerfallUI.Instance != null ? DaggerfallUI.Instance.DaggerfallHUD : null;
                if (hud != null && hud.BossHealthBanner != null)
                    hud.BossHealthBanner.Clear();
            }
            catch { /* HUD may not exist */ }

            if (activeRoot != null)
            {
                Destroy(activeRoot);
                activeRoot = null;
            }
            campfireLight = null;
            activeArcId = string.Empty;
            activeStageId = string.Empty;
            activeLayoutId = string.Empty;
            activeWorldPos = Vector3.zero;
            spawned = false;
            resolveFailStreak = 0;
            activeYawDegrees = 0f;
            consumedActivities.Clear();
            npcMetThisSpawn = false;
        }

        #region Ground helpers

        static bool IsTerrainReady(Vector3 campCenter)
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
            string n = hit.collider != null && hit.collider.gameObject != null
                ? hit.collider.gameObject.name : string.Empty;
            return !string.IsNullOrEmpty(n)
                && n.IndexOf("Terrain", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        bool TryFindFlatGround(Vector3 approx, string seedKey, out Vector3 result)
        {
            result = approx;
            int seed = unchecked((seedKey != null ? seedKey.GetHashCode() : 0));
            System.Random rng = new System.Random(seed ^ 0x5f3759df);
            for (int attempt = 0; attempt < 24; attempt++)
            {
                float ox = ((float)rng.NextDouble() - 0.5f) * 28f;
                float oz = ((float)rng.NextDouble() - 0.5f) * 28f;
                Vector3 probe = approx + new Vector3(ox, 0f, oz);
                Vector3 dry;
                if (!TrySampleDryGround(probe, out dry))
                    continue;
                if (!IsClearFootprint(dry))
                    continue;
                result = dry;
                return true;
            }
            return false;
        }

        bool TryFindDryGroundNear(Vector3 approx, float radius, int attempts, out Vector3 result)
        {
            result = approx;
            if (TrySampleDryGround(approx, out result) && IsClearFootprint(result))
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
                if (!IsClearFootprint(dry))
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

            float minDry = oceanY + 0.4f;
            if (beachY > oceanY)
                minDry = Mathf.Max(minDry, oceanY + (beachY - oceanY) * 0.35f);
            return worldPos.y <= minDry;
        }

        bool IsClearFootprint(Vector3 ground)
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

        static float SampleTerrainHeight(float worldX, float worldZ)
        {
            RaycastHit hit;
            Vector3 origin = new Vector3(worldX, 5000f, worldZ);
            if (Physics.Raycast(origin, Vector3.down, out hit, 10000f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            origin.y = 200f;
            if (Physics.Raycast(origin, Vector3.down, out hit, 400f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            return float.MinValue;
        }

        static bool TrySpawnGroundedBillboard(int archive, int record, Vector3 groundPos, Transform parent)
        {
            try
            {
                Vector3 snapped = groundPos;
                RaycastHit hit;
                if (Physics.Raycast(groundPos + Vector3.up * 40f, Vector3.down, out hit, 120f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    snapped = hit.point;

                GameObject go = GameObjectHelper.CreateDaggerfallBillboardGameObject(archive, record, parent);
                if (go == null)
                    return false;
                go.transform.position = snapped;
                Billboard billboard = go.GetComponent<Billboard>();
                if (billboard != null)
                    billboard.AlignToBase();
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("QuestSetPieceEncounterController: billboard " + archive + "/" + record
                    + " failed - " + ex.Message);
                return false;
            }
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

        #endregion
    }

    /// <summary>
    /// Forces a billboard NPC to face the player's world position (Y-axis only).
    /// Does NOT track camera yaw - standing still and spinning the camera leaves the sprite still.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class QuestSetPieceBillboardFacePlayer : MonoBehaviour
    {
        public void Configure() { }

        void LateUpdate()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerObject == null)
                return;
            Vector3 playerPos = GameManager.Instance.PlayerObject.transform.position;
            Vector3 toPlayer = playerPos - transform.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude < 0.0001f)
                return;
            transform.rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
        }
    }

    /// <summary>Talkable Quest Set-Piece camp NPC.</summary>
    public class QuestSetPieceNpcActivator : MonoBehaviour, IPlayerActivable
    {
        string arcId;
        string stageId;
        string displayName;
        string dialogueLine;
        bool primaryNpc;

        public void Configure(string arc, string stage, string name, string line, bool primary)
        {
            arcId = arc ?? string.Empty;
            stageId = stage ?? string.Empty;
            displayName = name ?? "Camp Contact";
            dialogueLine = line ?? string.Empty;
            primaryNpc = primary;
        }

        public void Activate(RaycastHit hit)
        {
            if (string.IsNullOrEmpty(dialogueLine))
                return;

            DaggerfallMessageBox box = new DaggerfallMessageBox(
                DaggerfallUI.UIManager, DaggerfallUI.UIManager.TopWindow, true);
            box.EnableVerticalScrolling(100);
            box.SetText(BuildLines(displayName, dialogueLine));
            box.ClickAnywhereToClose = true;
            box.AllowCancel = true;
            box.OnClose += () =>
            {
                if (primaryNpc && DynamicQuestDirector.Instance != null)
                    DynamicQuestDirector.Instance.NotifySetPieceNpcMet(arcId, stageId);

                // If the stage is now complete, nudge the player toward Chronicle choices.
                if (DynamicQuestDirector.Instance != null && ModernQuestStateStore.Instance != null)
                {
                    ModernQuestArc def;
                    ModernQuestStage stage;
                    var state = ModernQuestStateStore.Instance.GetOrCreateArc(arcId);
                    if (ModernQuestCatalog.TryGetArc(arcId, out def)
                        && ModernQuestCatalog.TryGetStage(def, stageId, out stage)
                        && DynamicQuestDirector.IsStageObjectiveMet(state, stage, def))
                    {
                        DynamicQuestDirector.Instance.OpenCurrentBeat(arcId);
                    }
                }
            };
            box.Show();
            try { DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick); }
            catch { /* audio optional */ }
        }

        static string[] BuildLines(string name, string body)
        {
            var lines = new List<string>(10);
            lines.Add(name ?? "Camp Contact");
            lines.Add(new string('-', Mathf.Min(36, (name ?? string.Empty).Length + 2)));
            lines.Add(string.Empty);
            WrapAscii(body, 42, lines);
            return lines.ToArray();
        }

        static void WrapAscii(string text, int width, List<string> lines)
        {
            if (string.IsNullOrEmpty(text))
                return;
            string[] words = text.Split(' ');
            string cur = string.Empty;
            for (int i = 0; i < words.Length; i++)
            {
                string w = words[i];
                if (string.IsNullOrEmpty(cur))
                {
                    cur = w;
                    continue;
                }
                if (cur.Length + 1 + w.Length <= width)
                {
                    cur = cur + " " + w;
                }
                else
                {
                    lines.Add(cur);
                    cur = w;
                }
            }
            if (!string.IsNullOrEmpty(cur))
                lines.Add(cur);
        }
    }

    /// <summary>Inspectable / activatable outdoor Quest Set-Piece activity prop.</summary>
    public class QuestSetPieceActivityActivator : MonoBehaviour, IPlayerActivable
    {
        string arcId;
        string stageId;
        int activityIndex;
        QuestSetPieceActivityKind kind;
        string label;
        string clueLine;
        bool isStronghold;
        int totalActivities;
        bool consumed;

        public void Configure(
            string arc,
            string stage,
            int index,
            QuestSetPieceActivityKind activityKind,
            string defaultLabel,
            string line,
            bool stronghold,
            int activityCount)
        {
            arcId = arc ?? string.Empty;
            stageId = stage ?? string.Empty;
            activityIndex = index;
            kind = activityKind;
            label = defaultLabel ?? "Inspect";
            clueLine = line ?? defaultLabel ?? string.Empty;
            isStronghold = stronghold;
            totalActivities = activityCount;
        }

        public void Activate(RaycastHit hit)
        {
            if (consumed)
                return;
            if (QuestSetPieceEncounterController.Instance != null
                && QuestSetPieceEncounterController.Instance.IsActivityConsumed(activityIndex))
                return;

            consumed = true;
            if (QuestSetPieceEncounterController.Instance != null)
                QuestSetPieceEncounterController.Instance.MarkActivityConsumed(activityIndex);

            ApplyVisualFeedback();

            // Show inspection text.
            if (!string.IsNullOrEmpty(clueLine))
            {
                if (kind == QuestSetPieceActivityKind.Clue)
                {
                    DaggerfallMessageBox box = new DaggerfallMessageBox(
                        DaggerfallUI.UIManager, DaggerfallUI.UIManager.TopWindow, true);
                    box.EnableVerticalScrolling(80);
                    box.SetText(new[] { label, new string('-', Mathf.Min(36, label.Length + 2)), string.Empty, clueLine });
                    box.ClickAnywhereToClose = true;
                    box.AllowCancel = true;
                    box.Show();
                }
                else
                {
                    ModernQuestToast.Show(clueLine);
                }
            }

            try { DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick); }
            catch { /* audio optional */ }

            if (DynamicQuestDirector.Instance != null)
                DynamicQuestDirector.Instance.NotifySetPieceActivityDone(arcId, stageId);

            // Stronghold Zone 2: weaken boss once enough mid-courtyard activities are done.
            if (isStronghold && ModernQuestStateStore.Instance != null)
            {
                var state = ModernQuestStateStore.Instance.GetOrCreateArc(arcId);
                int need = totalActivities >= 3 ? 2 : totalActivities;
                if (!state.StageSetPieceBossWeakened
                    && state.StageSetPieceActivitiesDone >= need
                    && QuestSetPieceEncounterController.Instance != null)
                {
                    QuestSetPieceEncounterController.Instance.ApplyBossWeakened(arcId, stageId);
                }
            }

            // Social camps: if requirements are now met, unlock branching choices.
            if (!isStronghold && DynamicQuestDirector.Instance != null && ModernQuestStateStore.Instance != null)
            {
                ModernQuestArc def;
                ModernQuestStage stage;
                var state = ModernQuestStateStore.Instance.GetOrCreateArc(arcId);
                if (ModernQuestCatalog.TryGetArc(arcId, out def)
                    && ModernQuestCatalog.TryGetStage(def, stageId, out stage)
                    && DynamicQuestDirector.IsStageObjectiveMet(state, stage, def))
                {
                    DynamicQuestDirector.Instance.OpenCurrentBeat(arcId);
                }
            }
        }

        void ApplyVisualFeedback()
        {
            switch (kind)
            {
                case QuestSetPieceActivityKind.Brazier:
                {
                    Light lit = GetComponentInChildren<Light>();
                    if (lit == null)
                    {
                        GameObject lightGo = new GameObject("BrazierIgnite");
                        lightGo.transform.SetParent(transform, false);
                        lightGo.transform.localPosition = Vector3.up * 0.8f;
                        lit = lightGo.AddComponent<Light>();
                        lit.type = LightType.Point;
                        lit.range = 18f;
                        lit.color = new Color(1f, 0.55f, 0.22f, 1f);
                    }
                    lit.intensity = lit.intensity > 0.1f ? 0f : 1.2f;
                    break;
                }
                case QuestSetPieceActivityKind.Ward:
                {
                    // Shatter / disable ward visual.
                    Renderer[] rends = GetComponentsInChildren<Renderer>();
                    for (int i = 0; i < rends.Length; i++)
                    {
                        if (rends[i] != null)
                            rends[i].enabled = false;
                    }
                    break;
                }
                case QuestSetPieceActivityKind.Captive:
                {
                    ModernQuestToast.Show("The captive stands free and thanks you.");
                    break;
                }
                case QuestSetPieceActivityKind.Sabotage:
                {
                    Renderer[] rends = GetComponentsInChildren<Renderer>();
                    for (int i = 0; i < rends.Length; i++)
                    {
                        if (rends[i] != null)
                            rends[i].enabled = false;
                    }
                    break;
                }
                default:
                    gameObject.SetActive(false);
                    break;
            }
        }
    }
}
