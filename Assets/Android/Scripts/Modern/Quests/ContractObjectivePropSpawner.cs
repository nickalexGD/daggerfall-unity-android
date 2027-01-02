// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Spawns and tracks physical objective props for creative contract archetypes
    /// (clues, wards, survey markers, captives, debtors, stakeout night crews).
    /// Native ARCH3D meshes only; parchment notes reuse the ModernQuestClueNote visual.
    /// </summary>
    public class ContractObjectivePropSpawner : MonoBehaviour
    {
        public static ContractObjectivePropSpawner Instance { get; private set; }

        const float PropClearance = 1.2f;
        /// <summary>Minimum inter-objective separation on large forts / compounds (>= ~70 m diameter).</summary>
        public const float CampObjectiveSeparationLargeMeters = 15f;
        /// <summary>Minimum inter-objective separation on compact / temporary camps.</summary>
        public const float CampObjectiveSeparationCompactMeters = 10f;
        /// <summary>Minimum inter-objective separation inside dungeons / hideouts.</summary>
        public const float InteriorObjectiveSeparationMeters = 8f;
        const float NightSiteMeters = 60f;
        const int DungeonPlaceRetries = 18;
        const float FallbackRadius = 3f;

        readonly List<GameObject> activeProps = new List<GameObject>(16);
        readonly List<Vector3> placedPositions = new List<Vector3>(16);

        GameObject propsRoot;
        string activeContractId = string.Empty;
        bool eventsHooked;
        bool waitPromptShown;
        string waitPromptContractId = string.Empty;
        float nextNightPoll;
        Vector3 lastCampCenter;
        Transform lastCampRoot;

        void Awake()
        {
            Instance = this;
            HookEvents();
        }

        void OnDestroy()
        {
            UnhookEvents();
            ClearProps();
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
            PlayerEnterExit.OnTransitionDungeonInterior += OnTransitionDungeonInterior;
            PlayerEnterExit.OnTransitionExterior += OnTransitionExterior;
            PlayerEnterExit.OnTransitionDungeonExterior += OnTransitionDungeonExterior;
        }

        void UnhookEvents()
        {
            if (!eventsHooked)
                return;
            eventsHooked = false;
            PlayerEnterExit.OnTransitionInterior -= OnTransitionInterior;
            PlayerEnterExit.OnTransitionDungeonInterior -= OnTransitionDungeonInterior;
            PlayerEnterExit.OnTransitionExterior -= OnTransitionExterior;
            PlayerEnterExit.OnTransitionDungeonExterior -= OnTransitionDungeonExterior;
        }

        void Update()
        {
            if (GameManager.Instance == null || ModernQuestStateStore.Instance == null)
                return;
            if (DaggerfallUnity.Settings != null && !DaggerfallUnity.Settings.EnableModernChronicleQuests)
                return;
            if (Time.unscaledTime < nextNightPoll)
                return;
            nextNightPoll = Time.unscaledTime + 0.45f;
            TickNightfallStakeouts();
        }

        void OnTransitionInterior(PlayerEnterExit.TransitionEventArgs args)
        {
            ClearInteriorDungeonProps();
            waitPromptShown = false;
            TrySpawnHideoutProps(args != null ? args.DaggerfallInterior : null);
        }

        void OnTransitionDungeonInterior(PlayerEnterExit.TransitionEventArgs args)
        {
            ClearInteriorDungeonProps();
            waitPromptShown = false;
            // Defer custom dungeon objectives until block layout / transition settle (no arrival hitch).
            StartCoroutine(DeferredSpawnDungeonProps());
        }

        System.Collections.IEnumerator DeferredSpawnDungeonProps()
        {
            // Wait until dungeon incremental layout reports ready (or a few frames as fallback).
            int guard = 0;
            while (guard < 90)
            {
                guard++;
                var pee = GameManager.Instance != null ? GameManager.Instance.PlayerEnterExit : null;
                var dungeon = pee != null ? pee.Dungeon : null;
                if (dungeon != null && dungeon.IsLayoutComplete)
                    break;
                yield return null;
            }
            yield return null;
            TrySpawnDungeonProps();
        }

        void OnTransitionExterior(PlayerEnterExit.TransitionEventArgs args)
        {
            ClearInteriorDungeonProps();
            waitPromptShown = false;
        }

        void OnTransitionDungeonExterior(PlayerEnterExit.TransitionEventArgs args)
        {
            ClearInteriorDungeonProps();
            waitPromptShown = false;
        }

        /// <summary>
        /// Locked camp layout for WardCleansing / RuinSurvey templates. Null = caller uses PickLayout.
        /// </summary>
        public static OpenCampLayoutCatalog.OpenCampLayout ResolveLockedLayout(ModernContractState contract)
        {
            if (contract == null)
                return null;
            DynamicQuestDirector.ContractTemplate t;
            if (!DynamicQuestDirector.TryGetTemplateForContract(contract, out t))
                return null;
            string lockId = t.CampLayoutLock ?? string.Empty;
            if (string.IsNullOrEmpty(lockId))
                return null;

            string[] ids = null;
            if (string.Equals(lockId, "cultist_shrine", System.StringComparison.Ordinal))
                ids = ContractArchetypeContent.CultistShrineLayoutIds;
            else if (string.Equals(lockId, "stairs_layouts", System.StringComparison.Ordinal))
                ids = ContractArchetypeContent.StairsLayoutIds;
            if (ids == null || ids.Length == 0)
                return null;

            int hash = HashPick(contract.ContractId, 77);
            for (int n = 0; n < ids.Length; n++)
            {
                int idx = (hash + n) % ids.Length;
                OpenCampLayoutCatalog.OpenCampLayout layout = OpenCampLayoutCatalog.GetById(ids[idx]);
                if (layout != null)
                    return layout;
            }
            return null;
        }

        /// <summary>
        /// Called from ModernContractEncounterController after camp props/foes spawn.
        /// </summary>
        public void SpawnForCamp(
            ModernContractState contract,
            GameObject campRoot,
            Vector3 campCenter,
            float yawDegrees,
            OpenCampLayoutCatalog.OpenCampLayout layout)
        {
            if (contract == null || campRoot == null)
                return;
            if (!contract.Accepted || contract.Completed)
                return;
            if (!DynamicQuestDirector.IsCreativeArchetype(contract))
                return;

            lastCampCenter = campCenter;
            lastCampRoot = campRoot.transform;

            ClearProps();
            propsRoot = new GameObject("ContractObjectiveProps_" + (contract.ContractId ?? "camp"));
            propsRoot.transform.SetParent(campRoot.transform, true);
            propsRoot.transform.position = campCenter;
            activeContractId = contract.ContractId ?? string.Empty;

            SpawnArchetypeProps(contract, PropVenue.Camp, campRoot.transform, campCenter, yawDegrees, layout);

            if (DynamicQuestDirector.GetContractArchetype(contract) == ContractArchetypeKind.NightfallStakeout
                && DynamicQuestDirector.IsNightfallWindow()
                && !contract.ObjectiveComplete)
            {
                TrySpawnNightTargets(contract, campCenter);
            }
        }

        public void SpawnForHideout(ModernContractState contract, DaggerfallInterior interior)
        {
            if (contract == null || interior == null)
                return;
            if (!contract.Accepted || contract.Completed)
                return;
            if (!DynamicQuestDirector.IsCreativeArchetype(contract))
                return;
            if (string.Equals(activeContractId, contract.ContractId, System.StringComparison.Ordinal)
                && propsRoot != null && activeProps.Count > 0)
                return;

            ClearInteriorDungeonProps();
            propsRoot = new GameObject("ContractObjectiveProps_" + (contract.ContractId ?? "hideout"));
            propsRoot.transform.SetParent(interior.transform, true);
            activeContractId = contract.ContractId ?? string.Empty;

            Vector3 origin = GameManager.Instance != null && GameManager.Instance.PlayerObject != null
                ? GameManager.Instance.PlayerObject.transform.position
                : interior.transform.position;
            SpawnArchetypeProps(contract, PropVenue.Hideout, interior.transform, origin, 0f, null);

            if (DynamicQuestDirector.GetContractArchetype(contract) == ContractArchetypeKind.NightfallStakeout
                && DynamicQuestDirector.IsNightfallWindow()
                && !contract.ObjectiveComplete)
            {
                TrySpawnNightTargets(contract, origin);
            }
        }

        void TrySpawnHideoutProps(DaggerfallInterior interior)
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

            ModernContractState match = FindAcceptedHideout(buildingKey);
            if (match == null)
                return;
            SpawnForHideout(match, interior);
        }

        void TrySpawnDungeonProps()
        {
            if (ModernQuestStateStore.Instance == null)
                return;
            var accepted = ModernQuestStateStore.Instance.GetAcceptedContracts();
            if (accepted == null)
                return;

            ModernContractState match = null;
            for (int i = 0; i < accepted.Count; i++)
            {
                ModernContractState c = accepted[i];
                if (c == null || !DynamicQuestDirector.IsCreativeArchetype(c))
                    continue;
                if (c.VenueKind != ContractVenueKind.Dungeon)
                    continue;
                if (!DynamicQuestDirector.IsPlayerInContractTargetDungeon(c))
                    continue;
                match = c;
                break;
            }
            if (match == null)
                return;

            PlayerEnterExit pee = GameManager.Instance != null ? GameManager.Instance.PlayerEnterExit : null;
            Transform parent = pee != null && pee.Dungeon != null ? pee.Dungeon.transform : null;
            if (parent == null)
                return;

            ClearInteriorDungeonProps();
            propsRoot = new GameObject("ContractObjectiveProps_" + (match.ContractId ?? "dungeon"));
            propsRoot.transform.SetParent(parent, true);
            activeContractId = match.ContractId ?? string.Empty;

            Vector3 origin = GameManager.Instance.PlayerObject != null
                ? GameManager.Instance.PlayerObject.transform.position
                : parent.position;
            SpawnArchetypeProps(match, PropVenue.Dungeon, parent, origin, 0f, null);
        }

        public enum PropVenue
        {
            Camp = 0,
            Hideout = 1,
            Dungeon = 2,
        }

        void SpawnArchetypeProps(
            ModernContractState contract,
            PropVenue venue,
            Transform parent,
            Vector3 origin,
            float yawDegrees,
            OpenCampLayoutCatalog.OpenCampLayout layout)
        {
            ContractArchetypeKind kind = DynamicQuestDirector.GetContractArchetype(contract);
            switch (kind)
            {
                case ContractArchetypeKind.SceneDeduction:
                    SpawnDeduction(contract, venue, parent, origin, yawDegrees, layout);
                    break;
                case ContractArchetypeKind.WardCleansing:
                    SpawnWards(contract, venue, parent, origin, yawDegrees, layout);
                    break;
                case ContractArchetypeKind.RuinSurvey:
                    SpawnSurvey(contract, venue, parent, origin, yawDegrees, layout);
                    break;
                case ContractArchetypeKind.CaptiveRescue:
                    SpawnCaptive(contract, venue, parent, origin, yawDegrees, layout);
                    break;
                case ContractArchetypeKind.DebtMoralCall:
                    SpawnDebt(contract, venue, parent, origin, yawDegrees, layout);
                    break;
                case ContractArchetypeKind.SpecialistJob:
                    SpawnSpecialist(contract, venue, parent, origin, yawDegrees, layout);
                    break;
                case ContractArchetypeKind.NightfallStakeout:
                    // Seize crate appears with the night crew.
                    break;
            }
        }

        void SpawnDeduction(
            ModernContractState contract,
            PropVenue venue,
            Transform parent,
            Vector3 origin,
            float yawDegrees,
            OpenCampLayoutCatalog.OpenCampLayout layout)
        {
            ContractArchetypeContent.DeductionContent ded;
            if (!ContractArchetypeContent.TryGetDeduction(contract.TemplateId, out ded) || ded.Clues == null)
                return;

            string town = TownOf(contract);
            string progress = ded.ToastProgress;
            string complete = ContractArchetypeContent.SubstituteTown(ded.ToastComplete, town);

            Vector3[] sectionAnchors = venue == PropVenue.Camp
                ? BuildCampSectionAnchors(origin, yawDegrees, layout, ded.Clues.Length)
                : null;

            for (int i = 0; i < ded.Clues.Length; i++)
            {
                ContractArchetypeContent.PropDef clue = ded.Clues[i];
                if (FlagDone(contract, clue.Index))
                    continue;
                Vector3 pos;
                if (sectionAnchors != null && i < sectionAnchors.Length)
                {
                    if (!TryPlaceNearAnchor(venue, origin, layout, sectionAnchors[i], i, out pos))
                        continue;
                }
                else if (!TryPlaceProp(venue, parent, origin, yawDegrees, layout, clue.PlaceHint >= 0 ? clue.PlaceHint : (10 + i), i, out pos))
                {
                    continue;
                }

                if (clue.Kind == ContractArchetypeContent.PropKind.Note)
                {
                    SpawnNote(parent, pos, contract.ContractId, clue.Index, clue.Text, progress, complete);
                }
                else
                {
                    int model = clue.ModelId > 0 ? clue.ModelId : ContractArchetypeContent.ModelWoodenCrate;
                    SpawnMeshProp(parent, pos, model, 1f, contract.ContractId, clue.Index, clue.Text,
                        ContractObjectiveMeshProp.Mode.ClueRead, progress, complete, false);
                }
            }
        }

        void SpawnWards(
            ModernContractState contract,
            PropVenue venue,
            Transform parent,
            Vector3 origin,
            float yawDegrees,
            OpenCampLayoutCatalog.OpenCampLayout layout)
        {
            ContractArchetypeContent.WardContent ward;
            if (!ContractArchetypeContent.TryGetWard(contract.TemplateId, out ward))
                return;

            string town = TownOf(contract);
            string complete = ContractArchetypeContent.SubstituteTown(ward.ToastComplete, town);
            int need = DynamicQuestDirector.GetContractObjectiveCount(contract);

            if (string.Equals(contract.TemplateId, "ward_six_monoliths", System.StringComparison.Ordinal)
                && venue == PropVenue.Camp && parent != null)
            {
                int tagged = TagExistingMonoliths(parent, contract, ward, complete, need);
                if (tagged >= need)
                {
                    // Even when tagging existing monoliths, enforce spread by relocating clumps.
                    EnforcePlacedSeparation(MinSeparationFor(venue, layout));
                    return;
                }
            }

            Vector3[] sectionAnchors = null;
            if (venue == PropVenue.Camp)
                sectionAnchors = BuildCampSectionAnchors(origin, yawDegrees, layout, need);

            for (int i = 0; i < need; i++)
            {
                if (FlagDone(contract, i))
                    continue;
                Vector3 pos;
                if (sectionAnchors != null && i < sectionAnchors.Length)
                {
                    if (!TryPlaceNearAnchor(venue, origin, layout, sectionAnchors[i], i, out pos))
                        continue;
                }
                else
                {
                    // Distinct placeHints so dungeon/hideout wards fan out instead of stacking.
                    int hint = 10 + i;
                    if (!TryPlaceProp(venue, parent, origin, yawDegrees, layout, hint, i, out pos))
                        continue;
                }
                int model = ward.ModelId > 0 ? ward.ModelId : ContractArchetypeContent.ModelStandingStone;
                SpawnWard(parent, pos, model, contract.ContractId, i, ward.ColdBlueGlow,
                    ward.ToastProgress, complete);
            }
        }

        int TagExistingMonoliths(
            Transform campRoot,
            ModernContractState contract,
            ContractArchetypeContent.WardContent ward,
            string complete,
            int need)
        {
            int tagged = 0;
            Transform[] children = campRoot.GetComponentsInChildren<Transform>(true);
            string stoneName = GameObjectHelper.GetGoModelName((uint)ContractArchetypeContent.ModelStandingStone);
            for (int i = 0; i < children.Length && tagged < need; i++)
            {
                Transform tr = children[i];
                if (tr == null || tr.gameObject == null)
                    continue;
                string n = tr.gameObject.name ?? string.Empty;
                if (n.IndexOf("41723", System.StringComparison.Ordinal) < 0
                    && !string.Equals(n, stoneName, System.StringComparison.Ordinal))
                    continue;
                if (tr.GetComponent<ContractWardProp>() != null)
                    continue;
                if (FlagDone(contract, tagged))
                {
                    tagged++;
                    continue;
                }
                ContractWardProp prop = tr.gameObject.AddComponent<ContractWardProp>();
                prop.Bind(contract.ContractId, tagged, ward.ColdBlueGlow, ward.ToastProgress, complete);
                activeProps.Add(tr.gameObject);
                placedPositions.Add(tr.position);
                tagged++;
            }
            return tagged;
        }

        void SpawnSurvey(
            ModernContractState contract,
            PropVenue venue,
            Transform parent,
            Vector3 origin,
            float yawDegrees,
            OpenCampLayoutCatalog.OpenCampLayout layout)
        {
            ContractArchetypeContent.SurveyContent survey;
            if (!ContractArchetypeContent.TryGetSurvey(contract.TemplateId, out survey) || survey.Markers == null)
                return;

            string town = TownOf(contract);
            string complete = ContractArchetypeContent.SubstituteTown(survey.ToastComplete, town);

            Vector3[] sectionAnchors = venue == PropVenue.Camp
                ? BuildCampSectionAnchors(origin, yawDegrees, layout, survey.Markers.Length)
                : null;

            for (int i = 0; i < survey.Markers.Length; i++)
            {
                ContractArchetypeContent.PropDef marker = survey.Markers[i];
                if (FlagDone(contract, marker.Index))
                    continue;
                Vector3 pos;
                if (sectionAnchors != null && i < sectionAnchors.Length)
                {
                    if (!TryPlaceNearAnchor(venue, origin, layout, sectionAnchors[i], i, out pos))
                        continue;
                }
                else if (!TryPlaceProp(venue, parent, origin, yawDegrees, layout,
                    marker.PlaceHint >= 0 ? marker.PlaceHint : (10 + i), i, out pos))
                {
                    continue;
                }
                int model = marker.ModelId > 0 ? marker.ModelId : ContractArchetypeContent.ModelStandingStone;
                float scale = marker.Scale > 0.01f ? marker.Scale : 1f;
                SpawnSurveyMarker(parent, pos, model, scale, contract.ContractId, marker.Index,
                    survey.ToastProgress, complete);
            }
        }

        void SpawnCaptive(
            ModernContractState contract,
            PropVenue venue,
            Transform parent,
            Vector3 origin,
            float yawDegrees,
            OpenCampLayoutCatalog.OpenCampLayout layout)
        {
            if (contract.CaptiveFreed || contract.ObjectiveComplete)
                return;
            ContractArchetypeContent.RescueContent rescue;
            if (!ContractArchetypeContent.TryGetRescue(contract.TemplateId, out rescue))
                return;

            Vector3 pos;
            if (!TryPlaceProp(venue, parent, origin, yawDegrees, layout, 5, 0, out pos))
                return;

            if (rescue.AnchorModelId > 0)
            {
                Vector3 anchor = pos + new Vector3(0.9f, 0f, 0.4f);
                SpawnStaticMesh(parent, anchor, rescue.AnchorModelId, 1f);
            }

            string town = TownOf(contract);
            string thanks = ContractArchetypeContent.SubstituteTown(rescue.ThankYou, town);
            string complete = ContractArchetypeContent.SubstituteTown(rescue.ToastComplete, town);
            SpawnCaptiveBillboard(parent, pos, rescue.BillboardArchive, rescue.BillboardRecord,
                contract.ContractId, thanks, complete);
        }

        void SpawnDebt(
            ModernContractState contract,
            PropVenue venue,
            Transform parent,
            Vector3 origin,
            float yawDegrees,
            OpenCampLayoutCatalog.OpenCampLayout layout)
        {
            if (contract.ResolutionChosenInWorld || contract.ObjectiveComplete)
                return;
            ContractArchetypeContent.DebtContent debt;
            if (!ContractArchetypeContent.TryGetDebt(contract.TemplateId, out debt))
                return;

            Vector3 pos;
            if (!TryPlaceProp(venue, parent, origin, yawDegrees, layout, 2, 0, out pos))
                return;

            if (debt.ObjectModelId > 0)
            {
                Vector3 objPos = pos + new Vector3(0.85f, 0f, 0.2f);
                SpawnMeshProp(parent, objPos, debt.ObjectModelId, 1f, contract.ContractId, 0,
                    debt.SpokenLine, ContractObjectiveMeshProp.Mode.ContestedObject,
                    string.Empty, string.Empty, false);
            }

            int archive = 182;
            int record = 1;
            SpawnDebtorBillboard(parent, pos, archive, record, contract.ContractId,
                debt.SpokenLine, debt.OptionA, debt.OptionB);
        }

        void SpawnSpecialist(
            ModernContractState contract,
            PropVenue venue,
            Transform parent,
            Vector3 origin,
            float yawDegrees,
            OpenCampLayoutCatalog.OpenCampLayout layout)
        {
            if (contract.ItemRecovered || contract.ObjectiveComplete)
                return;
            ContractArchetypeContent.SpecialistContent spec;
            if (!ContractArchetypeContent.TryGetSpecialist(contract.TemplateId, out spec))
                return;

            Vector3 pos;
            if (!TryPlaceProp(venue, parent, origin, yawDegrees, layout, 5, 0, out pos))
                return;

            int model = spec.TargetModelId > 0 ? spec.TargetModelId : ContractArchetypeContent.ModelTreasureChest;
            ContractObjectiveMeshProp.Mode mode = spec.LockedChest
                ? ContractObjectiveMeshProp.Mode.LockedTarget
                : ContractObjectiveMeshProp.Mode.SpecialistCrate;
            string town = TownOf(contract);
            GameObject go = SpawnMeshProp(parent, pos, model, 1f, contract.ContractId, 0, string.Empty,
                mode,
                ContractArchetypeContent.SubstituteTown(spec.ToastQuiet, town),
                ContractArchetypeContent.SubstituteTown(spec.ToastForce, town),
                spec.LockedChest);
            if (go != null && spec.WaxSealTint)
                TintRenderers(go, new Color(0.72f, 0.18f, 0.16f, 1f));
        }

        void SpawnStakeoutSeize(ModernContractState contract, Transform parent, Vector3 origin)
        {
            if (contract.ItemRecovered)
                return;
            ContractArchetypeContent.StakeoutContent stake;
            if (!ContractArchetypeContent.TryGetStakeout(contract.TemplateId, out stake) || !stake.HasSeizeAlternate)
                return;

            Vector3 pos = origin + new Vector3(1.4f, 0f, 0.6f);
            RaycastHit hit;
            if (Physics.Raycast(pos + Vector3.up * 4f, Vector3.down, out hit, 12f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                pos = hit.point;

            int model = stake.SeizeModelId > 0 ? stake.SeizeModelId : ContractArchetypeContent.ModelWoodenCrate;
            SpawnMeshProp(parent, pos, model, 1f, contract.ContractId, 0, stake.SeizeText,
                ContractObjectiveMeshProp.Mode.SeizeDrop, string.Empty, string.Empty, false);
        }

        #region Placement

        public static float MinSeparationFor(PropVenue venue, OpenCampLayoutCatalog.OpenCampLayout layout)
        {
            if (venue != PropVenue.Camp)
                return InteriorObjectiveSeparationMeters;
            float diameter = layout != null ? layout.Radius * 2f : 0f;
            // Compact / temporary camps stay at 10 m; large forts / compounds get 15 m.
            if (diameter >= 70f
                || (layout != null && string.Equals(layout.ZoneClass,
                    OpenCampLayoutCatalog.ZoneClassFortifiedCompound,
                    System.StringComparison.OrdinalIgnoreCase)))
                return CampObjectiveSeparationLargeMeters;
            return CampObjectiveSeparationCompactMeters;
        }

        /// <summary>
        /// Build widely separated local anchors from authored layout pockets (enemies / chests /
        /// notes / entries) so multi-target objectives force navigation across camp sections.
        /// </summary>
        public static Vector3[] BuildCampSectionAnchors(
            Vector3 origin,
            float yawDegrees,
            OpenCampLayoutCatalog.OpenCampLayout layout,
            int need)
        {
            need = Mathf.Max(1, need);
            var candidates = new List<Vector3>(32);
            if (layout != null)
            {
                if (layout.Enemies != null)
                {
                    for (int i = 0; i < layout.Enemies.Length; i++)
                    {
                        OpenCampLayoutCatalog.CampEnemySlot e = layout.Enemies[i];
                        candidates.Add(TransformCampLocal(e.LocalX, e.LocalZ, origin, yawDegrees));
                    }
                }
                OpenCampLayoutCatalog.CampPlacement[] chests = layout.Chests ?? layout.Loot;
                if (chests != null)
                {
                    for (int i = 0; i < chests.Length; i++)
                        candidates.Add(TransformCampLocal(chests[i].LocalX, chests[i].LocalZ, origin, yawDegrees));
                }
                if (layout.Notes != null)
                {
                    for (int i = 0; i < layout.Notes.Length; i++)
                        candidates.Add(TransformCampLocal(layout.Notes[i].LocalX, layout.Notes[i].LocalZ, origin, yawDegrees));
                }
                if (layout.Doors != null)
                {
                    for (int i = 0; i < layout.Doors.Length; i++)
                        candidates.Add(TransformCampLocal(layout.Doors[i].LocalX, layout.Doors[i].LocalZ, origin, yawDegrees));
                }
            }

            // Fallback ring when the layout has too few authored points.
            float radius = layout != null ? Mathf.Max(8f, layout.Radius * 0.72f) : 10f;
            for (int i = 0; i < need * 4; i++)
            {
                float ang = (i * (360f / Mathf.Max(1, need * 4))) * Mathf.Deg2Rad;
                candidates.Add(origin + new Vector3(Mathf.Cos(ang) * radius, 0f, Mathf.Sin(ang) * radius));
            }

            float minSep = MinSeparationFor(PropVenue.Camp, layout);
            var picked = new List<Vector3>(need);
            for (int i = 0; i < candidates.Count && picked.Count < need; i++)
            {
                Vector3 c = candidates[i];
                bool ok = true;
                for (int p = 0; p < picked.Count; p++)
                {
                    Vector3 d = picked[p] - c;
                    d.y = 0f;
                    if (d.magnitude < minSep)
                    {
                        ok = false;
                        break;
                    }
                }
                if (ok)
                    picked.Add(c);
            }

            // If still short, force cardinal offsets at minSep.
            for (int i = picked.Count; i < need; i++)
            {
                float ang = (i * (360f / need) + 25f) * Mathf.Deg2Rad;
                picked.Add(origin + new Vector3(Mathf.Cos(ang) * minSep, 0f, Mathf.Sin(ang) * minSep));
            }

            return picked.ToArray();
        }

        bool TryPlaceNearAnchor(
            PropVenue venue,
            Vector3 origin,
            OpenCampLayoutCatalog.OpenCampLayout layout,
            Vector3 anchor,
            int index,
            out Vector3 result)
        {
            result = anchor;
            float minSep = MinSeparationFor(venue, layout);
            Vector3 hint = anchor;
            if (venue == PropVenue.Camp)
            {
                float y = SampleTerrainHeight(hint.x, hint.z);
                if (y > float.MinValue * 0.5f)
                    hint.y = y;
            }

            if (HasClearance(hint, minSep))
            {
                result = hint;
                placedPositions.Add(result);
                return true;
            }

            for (int r = 0; r < 12; r++)
            {
                float ang = (r * 30f + index * 19f) * Mathf.Deg2Rad;
                float rad = 1.6f + (r % 4) * 1.2f;
                Vector3 retry = anchor + new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
                if (venue == PropVenue.Camp)
                {
                    float ry = SampleTerrainHeight(retry.x, retry.z);
                    if (ry > float.MinValue * 0.5f)
                        retry.y = ry;
                }
                if (!HasClearance(retry, minSep))
                    continue;
                result = retry;
                placedPositions.Add(result);
                return true;
            }

            result = hint;
            placedPositions.Add(result);
            return true;
        }

        void EnforcePlacedSeparation(float minSep)
        {
            // Soft post-pass: nudge later placements outward when TagExistingMonoliths clumped them.
            for (int i = 1; i < placedPositions.Count; i++)
            {
                Vector3 p = placedPositions[i];
                for (int j = 0; j < i; j++)
                {
                    Vector3 d = p - placedPositions[j];
                    d.y = 0f;
                    float mag = d.magnitude;
                    if (mag >= minSep || mag < 0.01f)
                        continue;
                    Vector3 push = (mag > 0.01f ? d.normalized : Vector3.right) * (minSep - mag + 0.5f);
                    p += push;
                }
                float y = SampleTerrainHeight(p.x, p.z);
                if (y > float.MinValue * 0.5f)
                    p.y = y;
                placedPositions[i] = p;
                if (i < activeProps.Count && activeProps[i] != null)
                    activeProps[i].transform.position = p;
            }
        }

        bool TryPlaceProp(
            PropVenue venue,
            Transform parent,
            Vector3 origin,
            float yawDegrees,
            OpenCampLayoutCatalog.OpenCampLayout layout,
            int placeHint,
            int index,
            out Vector3 result)
        {
            result = origin;
            float minSep = MinSeparationFor(venue, layout);
            Vector3 hint = ResolvePlaceHint(venue, parent, origin, yawDegrees, layout, placeHint, index);

            if (venue == PropVenue.Camp)
            {
                float y = SampleTerrainHeight(hint.x, hint.z);
                if (y > float.MinValue * 0.5f)
                    hint.y = y;
                if (HasClearance(hint, minSep))
                {
                    result = hint;
                    placedPositions.Add(result);
                    return true;
                }
                for (int r = 0; r < 12; r++)
                {
                    float ang = (r * 30f + index * 17f) * Mathf.Deg2Rad;
                    float rad = 1.6f + (r % 5) * 1.5f;
                    Vector3 retry = hint + new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
                    float ry = SampleTerrainHeight(retry.x, retry.z);
                    if (ry > float.MinValue * 0.5f)
                        retry.y = ry;
                    if (!HasClearance(retry, minSep))
                        continue;
                    result = retry;
                    placedPositions.Add(result);
                    return true;
                }
                result = hint;
                placedPositions.Add(result);
                return true;
            }

            Vector3 floor;
            if (venue == PropVenue.Hideout && TrySampleHideoutFloor(hint, origin, index, out floor)
                && HasClearance(floor, minSep))
            {
                result = floor;
                placedPositions.Add(result);
                return true;
            }

            for (int r = 0; r < DungeonPlaceRetries; r++)
            {
                // Fan multi-target dungeon objectives across a wide ring so they are not
                // stacked in a single room tile around the player spawn.
                float ang = (placeHint * 40f + index * 95f + r * 28f) * Mathf.Deg2Rad;
                float rad = 4.5f + index * 3.5f + (r % 5) * 1.6f;
                Vector3 candidate = origin + new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
                Vector3 grounded;
                if (!TryDownwardFloor(candidate, origin, venue == PropVenue.Dungeon, out grounded))
                    continue;
                if (!HasClearance(grounded, minSep))
                    continue;
                result = grounded;
                placedPositions.Add(result);
                return true;
            }

            Vector3 fallback = origin + new Vector3(
                (index + 1) * InteriorObjectiveSeparationMeters * 0.85f,
                0f,
                (index % 2 == 0 ? 1f : -1f) * InteriorObjectiveSeparationMeters * 0.55f);
            Vector3 fallbackFloor;
            if (TryDownwardFloor(fallback, origin, venue == PropVenue.Dungeon, out fallbackFloor))
                result = fallbackFloor;
            else
                result = origin;
            placedPositions.Add(result);
            return true;
        }

        Vector3 ResolvePlaceHint(
            PropVenue venue,
            Transform parent,
            Vector3 origin,
            float yawDegrees,
            OpenCampLayoutCatalog.OpenCampLayout layout,
            int placeHint,
            int index)
        {
            if (venue != PropVenue.Camp)
            {
                // Multi-target dungeon/hideout: start on a wide ring so TryPlaceProp can walk out.
                float ang = (placeHint * 55f + index * 110f) * Mathf.Deg2Rad;
                float rad = 5.5f + index * 3.8f + (placeHint % 5) * 0.6f;
                return origin + new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
            }

            Vector3 fire = origin;
            if (layout != null)
                fire = TransformCampLocal(layout.FireLocalXZ.x, layout.FireLocalXZ.y, origin, yawDegrees);

            switch (placeHint)
            {
                case 1: // near fire
                    return fire + TransformCampLocalOffset(1.3f, 0.6f, yawDegrees);
                case 2: // wagon / crate
                    return origin + TransformCampLocalOffset(3.4f, -2.2f, yawDegrees);
                case 3: // stairs landing
                    {
                        Vector3 stairs;
                        if (TryFindStairsLanding(parent, out stairs))
                            return stairs;
                        return origin + TransformCampLocalOffset(-2.5f, 4.2f, yawDegrees);
                    }
                case 4: // entrance approach
                    return origin + TransformCampLocalOffset(0f, -6.5f, yawDegrees);
                case 5: // cover offset
                    return origin + TransformCampLocalOffset(-3.6f + index * 1.1f, 2.8f, yawDegrees);
                default:
                    // Sectioned multi-target fallback (placeHint >= 10).
                    if (placeHint >= 10)
                    {
                        float minSep = MinSeparationFor(PropVenue.Camp, layout);
                        float ang = ((placeHint - 10) * (360f / 3f) + index * 15f) * Mathf.Deg2Rad;
                        float rad = Mathf.Max(minSep, layout != null ? layout.Radius * 0.55f : minSep);
                        return origin + new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
                    }
                    return origin + TransformCampLocalOffset(1.8f + index, 1.2f, yawDegrees);
            }
        }

        static bool TryFindStairsLanding(Transform parent, out Vector3 landing)
        {
            landing = Vector3.zero;
            if (parent == null)
                return false;
            Transform[] children = parent.GetComponentsInChildren<Transform>(true);
            string stairsName = GameObjectHelper.GetGoModelName(OpenCampLayoutCatalog.ClimbableStairsModelId);
            for (int i = 0; i < children.Length; i++)
            {
                Transform tr = children[i];
                if (tr == null)
                    continue;
                string n = tr.gameObject.name ?? string.Empty;
                bool match = n.IndexOf("21027", System.StringComparison.Ordinal) >= 0
                    || n.IndexOf("Stairs", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || string.Equals(n, stairsName, System.StringComparison.Ordinal);
                if (!match)
                    continue;
                Collider col = tr.GetComponent<Collider>();
                if (col == null)
                    col = tr.GetComponentInChildren<Collider>();
                if (col != null)
                {
                    Bounds b = col.bounds;
                    landing = new Vector3(b.center.x, b.max.y + 0.02f, b.center.z);
                    return true;
                }
                landing = tr.position + Vector3.up * 1.2f;
                return true;
            }
            return false;
        }

        bool TrySampleHideoutFloor(Vector3 hint, Vector3 playerPos, int index, out Vector3 result)
        {
            result = hint;
            if (ModernContractEncounterController.Instance != null
                && ModernContractEncounterController.Instance.TrySampleFloorForProps(
                    hint, playerPos, index, out result))
                return true;
            return TryDownwardFloor(hint, playerPos, false, out result);
        }

        static bool TryDownwardFloor(Vector3 candidate, Vector3 playerPos, bool rejectWater, out Vector3 result)
        {
            // Restrict to terrain + walkable decks — never seat objectives on wall tops / roofs.
            return OpenCampGrounding.TryDownwardWalkableFloor(candidate, playerPos, rejectWater, out result);
        }

        bool HasClearance(Vector3 pos)
        {
            return HasClearance(pos, PropClearance);
        }

        bool HasClearance(Vector3 pos, float minSeparation)
        {
            float need = Mathf.Max(PropClearance, minSeparation);
            for (int i = 0; i < placedPositions.Count; i++)
            {
                Vector3 d = placedPositions[i] - pos;
                d.y = 0f;
                if (d.magnitude < need)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// PlayMode / CI: 3-ward open-camp anchors must land far apart in distinct sections.
        /// </summary>
        public static bool RunWardSpreadSelfCheck(out string detail)
        {
            OpenCampLayoutCatalog.Warm();
            OpenCampLayoutCatalog.OpenCampLayout layout =
                OpenCampLayoutCatalog.GetById("fort_01_ironwatch_redoubt")
                ?? OpenCampLayoutCatalog.GetById("land_12_starpoint_bastion")
                ?? (OpenCampLayoutCatalog.IsCatalogFullyLoaded
                    ? OpenCampLayoutCatalog.GetByIndex(0)
                    : null);
            if (layout == null)
            {
                detail = "No v8 camp layout available for ward-spread check";
                return false;
            }

            Vector3 origin = Vector3.zero;
            Vector3[] anchors = BuildCampSectionAnchors(origin, 0f, layout, 3);
            if (anchors == null || anchors.Length < 3)
            {
                detail = "Ward spread produced fewer than 3 anchors";
                return false;
            }

            float minSep = MinSeparationFor(PropVenue.Camp, layout);
            float observed = float.MaxValue;
            for (int i = 0; i < 3; i++)
            {
                for (int j = i + 1; j < 3; j++)
                {
                    Vector3 d = anchors[i] - anchors[j];
                    d.y = 0f;
                    observed = Mathf.Min(observed, d.magnitude);
                }
            }

            if (observed + 0.05f < minSep)
            {
                detail = "3-ward anchors too close: min=" + observed.ToString("F1")
                    + "m (need >= " + minSep.ToString("F0") + "m) layout=" + layout.Id;
                return false;
            }

            detail = "OK: 3-ward spread min=" + observed.ToString("F1")
                + "m (need >= " + minSep.ToString("F0") + "m) layout=" + layout.Id;
            return true;
        }

        /// <summary>
        /// PlayMode / CI: dungeon multi-target place hints must fan onto a wide ring
        /// (never collapse into a single room tile around the player).
        /// </summary>
        public static bool RunDungeonObjectiveSpreadSelfCheck(out string detail)
        {
            Vector3 origin = Vector3.zero;
            Vector3 a = ResolvePlaceHintPublic(PropVenue.Dungeon, origin, 10, 0);
            Vector3 b = ResolvePlaceHintPublic(PropVenue.Dungeon, origin, 11, 1);
            Vector3 c = ResolvePlaceHintPublic(PropVenue.Dungeon, origin, 12, 2);
            float minSep = InteriorObjectiveSeparationMeters;
            float ab = HorizontalDistance(a, b);
            float ac = HorizontalDistance(a, c);
            float bc = HorizontalDistance(b, c);
            float observed = Mathf.Min(ab, Mathf.Min(ac, bc));
            if (observed + 0.05f < minSep)
            {
                detail = "Dungeon objective hints too close: min=" + observed.ToString("F1")
                    + "m (need >= " + minSep.ToString("F0") + "m)";
                return false;
            }
            detail = "OK: dungeon 3-objective hints min=" + observed.ToString("F1")
                + "m (need >= " + minSep.ToString("F0") + "m)";
            return true;
        }

        static Vector3 ResolvePlaceHintPublic(PropVenue venue, Vector3 origin, int placeHint, int index)
        {
            // Mirror ResolvePlaceHint dungeon branch without needing a live spawner instance.
            if (venue == PropVenue.Camp)
                return origin;
            float ang = (placeHint * 55f + index * 110f) * Mathf.Deg2Rad;
            float rad = 5.5f + index * 3.8f + (placeHint % 5) * 0.6f;
            return origin + new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
        }

        static Vector3 TransformCampLocal(float localX, float localZ, Vector3 campCenter, float yawDegrees)
        {
            Quaternion yaw = Quaternion.Euler(0f, yawDegrees, 0f);
            return campCenter + yaw * new Vector3(localX, 0f, localZ);
        }

        static Vector3 TransformCampLocalOffset(float localX, float localZ, float yawDegrees)
        {
            Quaternion yaw = Quaternion.Euler(0f, yawDegrees, 0f);
            return yaw * new Vector3(localX, 0f, localZ);
        }

        static float SampleTerrainHeight(float worldX, float worldZ)
        {
            return OpenCampGrounding.SampleTerrainHeight(worldX, worldZ);
        }

        static bool IsAtOrBelowWater(Vector3 worldPos)
        {
            float oceanY = 0f;
            try
            {
                if (DaggerfallUnity.Instance != null && DaggerfallUnity.Instance.TerrainSampler != null)
                    oceanY = DaggerfallUnity.Instance.TerrainSampler.OceanElevation;
            }
            catch { /* sampler unavailable */ }
            return worldPos.y <= oceanY + 0.4f;
        }

        #endregion

        #region Spawn helpers

        void SpawnNote(
            Transform parent,
            Vector3 pos,
            string contractId,
            int index,
            string text,
            string progressToast,
            string completeToast)
        {
            GameObject go = ModernQuestClueNote.Create(parent, pos + Vector3.up * 0.02f,
                contractId, "contract", "Contract", text ?? string.Empty);
            if (go == null)
                return;
            ModernQuestClueNote vanilla = go.GetComponent<ModernQuestClueNote>();
            if (vanilla != null)
                DestroyImmediate(vanilla);
            ContractObjectiveNote note = go.AddComponent<ContractObjectiveNote>();
            note.Bind(contractId, index, text, progressToast, completeToast);
            go.name = "ContractObjectiveNote_" + index;
            activeProps.Add(go);
        }

        GameObject SpawnMeshProp(
            Transform parent,
            Vector3 pos,
            int modelId,
            float scale,
            string contractId,
            int index,
            string text,
            ContractObjectiveMeshProp.Mode mode,
            string toastA,
            string toastB,
            bool locked)
        {
            GameObject go = SpawnStaticMesh(parent, pos, modelId, scale);
            if (go == null)
                return null;
            ContractObjectiveMeshProp prop = go.AddComponent<ContractObjectiveMeshProp>();
            prop.Bind(contractId, index, text, mode, toastA, toastB, locked);
            activeProps.Add(go);
            return go;
        }

        GameObject SpawnStaticMesh(Transform parent, Vector3 pos, int modelId, float scale)
        {
            try
            {
                GameObject go = GameObjectHelper.CreateDaggerfallMeshGameObject(
                    (uint)modelId, parent, makeStatic: false, useExistingObject: null,
                    ignoreCollider: false, convexCollider: false);
                if (go == null)
                    return null;
                if (scale > 0.01f && Mathf.Abs(scale - 1f) > 0.01f)
                    go.transform.localScale = Vector3.one * scale;

                // Mesh-pivot grounding: seat bounds.min on the placement point, not the ARCH3D pivot.
                MeshFilter mf = go.GetComponent<MeshFilter>();
                if (mf == null)
                    mf = go.GetComponentInChildren<MeshFilter>();
                float y = pos.y;
                if (mf != null && mf.sharedMesh != null)
                    y = OpenCampGrounding.ApplyMeshPivotGroundOffset(pos.y, mf.sharedMesh, go.transform.lossyScale);
                go.transform.position = new Vector3(pos.x, y, pos.z);
                return go;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("ContractObjectivePropSpawner: mesh " + modelId + " failed - " + ex.Message);
                return null;
            }
        }

        void SpawnWard(
            Transform parent,
            Vector3 pos,
            int modelId,
            string contractId,
            int index,
            bool coldBlue,
            string progressToast,
            string completeToast)
        {
            GameObject go = SpawnStaticMesh(parent, pos, modelId, 1f);
            if (go == null)
                return;
            ContractWardProp ward = go.AddComponent<ContractWardProp>();
            ward.Bind(contractId, index, coldBlue, progressToast, completeToast);
            activeProps.Add(go);
        }

        void SpawnSurveyMarker(
            Transform parent,
            Vector3 pos,
            int modelId,
            float scale,
            string contractId,
            int index,
            string progressToast,
            string completeToast)
        {
            GameObject go = SpawnStaticMesh(parent, pos, modelId, scale);
            if (go == null)
                return;
            ContractSurveyMarker marker = go.AddComponent<ContractSurveyMarker>();
            marker.Bind(contractId, index, progressToast, completeToast);
            activeProps.Add(go);
        }

        void SpawnCaptiveBillboard(
            Transform parent,
            Vector3 pos,
            int archive,
            int record,
            string contractId,
            string thankYou,
            string completeToast)
        {
            GameObject go = CreateGroundedBillboard(parent, pos, archive, record);
            if (go == null)
                return;
            ContractCaptiveProp captive = go.AddComponent<ContractCaptiveProp>();
            captive.Bind(contractId, thankYou, completeToast);
            activeProps.Add(go);
        }

        void SpawnDebtorBillboard(
            Transform parent,
            Vector3 pos,
            int archive,
            int record,
            string contractId,
            string spoken,
            string optionA,
            string optionB)
        {
            GameObject go = CreateGroundedBillboard(parent, pos, archive, record);
            if (go == null)
                return;
            ContractDebtorProp debtor = go.AddComponent<ContractDebtorProp>();
            debtor.Bind(contractId, spoken, optionA, optionB);
            ModernContractTargetTag tag = go.AddComponent<ModernContractTargetTag>();
            tag.Bind(contractId, true, false);
            activeProps.Add(go);
        }

        static GameObject CreateGroundedBillboard(Transform parent, Vector3 pos, int archive, int record)
        {
            try
            {
                GameObject go = GameObjectHelper.CreateDaggerfallBillboardGameObject(archive, record, parent);
                if (go == null)
                    return null;
                go.transform.position = pos;
                Billboard billboard = go.GetComponent<Billboard>();
                if (billboard != null)
                {
                    billboard.AlignToBase();
                    billboard.enabled = false;
                }
                SphereCollider col = go.GetComponent<SphereCollider>();
                if (col == null)
                    col = go.AddComponent<SphereCollider>();
                col.isTrigger = true;
                col.radius = 0.7f;
                return go;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("ContractObjectivePropSpawner: billboard failed - " + ex.Message);
                return null;
            }
        }

        static void TintRenderers(GameObject go, Color color)
        {
            if (go == null)
                return;
            Renderer[] rends = go.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null)
                    continue;
                Material mat = rends[i].material;
                if (mat != null && mat.HasProperty("_Color"))
                    mat.color = Color.Lerp(mat.color, color, 0.45f);
            }
        }

        #endregion

        #region Nightfall

        void TickNightfallStakeouts()
        {
            if (ModernQuestStateStore.Instance == null || GameManager.Instance == null
                || GameManager.Instance.PlayerObject == null)
                return;

            var accepted = ModernQuestStateStore.Instance.GetAcceptedContracts();
            if (accepted == null)
                return;

            Vector3 playerPos = GameManager.Instance.PlayerObject.transform.position;
            bool night = DynamicQuestDirector.IsNightfallWindow();

            for (int i = 0; i < accepted.Count; i++)
            {
                ModernContractState c = accepted[i];
                if (c == null || c.ObjectiveComplete)
                    continue;
                if (DynamicQuestDirector.GetContractArchetype(c) != ContractArchetypeKind.NightfallStakeout)
                    continue;

                Vector3 site;
                if (!TryGetStakeoutSite(c, out site))
                    continue;
                float dist = HorizontalDistance(playerPos, site);
                bool insideHideout = false;
                if (c.VenueKind == ContractVenueKind.TownHideout
                    && GameManager.Instance.IsPlayerInside
                    && GameManager.Instance.PlayerEnterExit != null)
                {
                    try
                    {
                        int key = GameManager.Instance.PlayerEnterExit.BuildingDiscoveryData.buildingKey;
                        insideHideout = key != 0 && key == c.TargetBuildingKey;
                    }
                    catch { /* mid-transition */ }
                }
                if (!insideHideout && dist > NightSiteMeters)
                {
                    if (string.Equals(waitPromptContractId, c.ContractId, System.StringComparison.Ordinal))
                    {
                        waitPromptShown = false;
                        waitPromptContractId = string.Empty;
                    }
                    continue;
                }

                if (!night)
                {
                    MaybeShowWaitPrompt(c);
                    continue;
                }

                if (!HasLivingNamedTarget(c.ContractId))
                    TrySpawnNightTargets(c, site);
            }
        }

        void MaybeShowWaitPrompt(ModernContractState c)
        {
            if (waitPromptShown && string.Equals(waitPromptContractId, c.ContractId, System.StringComparison.Ordinal))
                return;
            if (DaggerfallUI.UIManager == null || DaggerfallUI.UIManager.TopWindow is DaggerfallMessageBox)
                return;

            ContractArchetypeContent.StakeoutContent stake;
            if (!ContractArchetypeContent.TryGetStakeout(c.TemplateId, out stake))
                return;

            waitPromptShown = true;
            waitPromptContractId = c.ContractId ?? string.Empty;

            string prompt = !string.IsNullOrEmpty(stake.WaitPrompt)
                ? stake.WaitPrompt
                : "Wait until nightfall";
            string waitBtn = !string.IsNullOrEmpty(stake.WaitButton)
                ? stake.WaitButton
                : "Wait until nightfall";

            try
            {
                var box = new DaggerfallMessageBox(DaggerfallUI.UIManager, DaggerfallUI.UIManager.TopWindow, true);
                box.SetText(new[] { prompt, string.Empty, waitBtn + "  /  Not now" });
                box.AddButton(DaggerfallMessageBox.MessageBoxButtons.Yes);
                box.AddButton(DaggerfallMessageBox.MessageBoxButtons.No);
                box.AllowCancel = true;
                ModernContractState captured = c;
                box.OnButtonClick += (sender, button) =>
                {
                    sender.CloseWindow();
                    if (button != DaggerfallMessageBox.MessageBoxButtons.Yes)
                        return;
                    DynamicQuestDirector.AdvanceWorldTimeToNightfall();
                    Vector3 site;
                    if (TryGetStakeoutSite(captured, out site))
                        TrySpawnNightTargets(captured, site);
                };
                box.Show();
            }
            catch
            {
                ModernQuestToast.Show(prompt, 2.6f);
            }
        }

        void TrySpawnNightTargets(ModernContractState contract, Vector3 site)
        {
            if (contract == null || contract.ObjectiveComplete)
                return;
            if (!DynamicQuestDirector.IsNightfallWindow())
                return;
            if (HasLivingNamedTarget(contract.ContractId))
                return;

            ContractArchetypeContent.StakeoutContent stake;
            if (!ContractArchetypeContent.TryGetStakeout(contract.TemplateId, out stake))
                return;

            Transform parent = propsRoot != null ? propsRoot.transform : null;
            if (parent == null && lastCampRoot != null)
                parent = lastCampRoot;

            Vector3 namedPos = site + new Vector3(1.6f, 0f, 1.1f);
            SnapSpawnY(ref namedPos);
            GameObject named = SpawnTaggedFoe(namedPos, MobileTypes.Assassin, contract.ContractId, true, false);
            if (named != null && !string.IsNullOrEmpty(stake.NamedTarget))
                named.name = stake.NamedTarget;

            int escorts = Mathf.Max(0, stake.EscortCount) + Mathf.Min(2, Mathf.Max(0, contract.ExtraKillBonus));
            MobileTypes escortType = MobileTypes.Mage;
            for (int i = 0; i < escorts; i++)
            {
                float ang = (i * 110f + 20f) * Mathf.Deg2Rad;
                Vector3 p = site + new Vector3(Mathf.Cos(ang) * 2.6f, 0f, Mathf.Sin(ang) * 2.6f);
                SnapSpawnY(ref p);
                if (i == 1)
                    escortType = MobileTypes.Nightblade;
                else if (i >= 2)
                    escortType = MobileTypes.Rogue;
                SpawnTaggedFoe(p, escortType, contract.ContractId, false, true);
            }

            SpawnStakeoutSeize(contract, parent, site);

            contract.NightTargetSpawned = true;
            if (ModernQuestStateStore.Instance != null)
                ModernQuestStateStore.Instance.Save();
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.RefreshModernPin();
        }

        static GameObject SpawnTaggedFoe(Vector3 position, MobileTypes foeType, string contractId, bool named, bool guard)
        {
            try
            {
                GameObject[] foes = GameObjectHelper.CreateFoeGameObjects(position, foeType, 1);
                if (foes == null || foes.Length == 0 || foes[0] == null)
                    return null;
                GameObject go = foes[0];
                CharacterController cc = go.GetComponent<CharacterController>();
                if (cc != null)
                {
                    Vector3 p = go.transform.position;
                    go.transform.position = new Vector3(position.x, p.y, position.z);
                    GameObjectHelper.AlignControllerToGround(cc);
                }
                DaggerfallEntityBehaviour beh = go.GetComponent<DaggerfallEntityBehaviour>();
                if (beh != null)
                {
                    EnemyEntity enemy = beh.Entity as EnemyEntity;
                    if (enemy != null)
                    {
                        enemy.Team = MobileTeams.Criminals;
                        enemy.SuppressInfighting = true;
                    }
                }
                ModernContractTargetTag tag = go.GetComponent<ModernContractTargetTag>();
                if (tag == null)
                    tag = go.AddComponent<ModernContractTargetTag>();
                tag.Bind(contractId, named, guard);
                go.SetActive(true);
                return go;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("ContractObjectivePropSpawner: night foe failed - " + ex.Message);
                return null;
            }
        }

        static bool HasLivingNamedTarget(string contractId)
        {
            if (string.IsNullOrEmpty(contractId))
                return false;
            ModernContractTargetTag[] all = Object.FindObjectsOfType<ModernContractTargetTag>();
            for (int i = 0; i < all.Length; i++)
            {
                ModernContractTargetTag t = all[i];
                if (t == null || !t.IsNamedTarget)
                    continue;
                if (!string.Equals(t.ContractId, contractId, System.StringComparison.Ordinal))
                    continue;
                if (!t.gameObject.activeInHierarchy)
                    continue;
                DaggerfallEntityBehaviour beh = t.GetComponent<DaggerfallEntityBehaviour>();
                if (beh != null && beh.Entity != null && beh.Entity.CurrentHealth <= 0)
                    continue;
                return true;
            }
            return false;
        }

        bool TryGetStakeoutSite(ModernContractState c, out Vector3 site)
        {
            site = Vector3.zero;
            if (c == null)
                return false;
            if (c.VenueKind == ContractVenueKind.WildernessCamp)
            {
                if (lastCampRoot != null && string.Equals(activeContractId, c.ContractId, System.StringComparison.Ordinal))
                {
                    site = lastCampCenter;
                    return true;
                }
                if (ModernContractEncounterController.Instance != null
                    && DynamicQuestDirector.TryGetContractTargetWorldHint(c, out site))
                    return true;
            }
            if (GameManager.Instance != null && GameManager.Instance.PlayerObject != null)
            {
                if (c.VenueKind == ContractVenueKind.TownHideout && GameManager.Instance.IsPlayerInside)
                {
                    site = GameManager.Instance.PlayerObject.transform.position;
                    return true;
                }
            }
            return DynamicQuestDirector.TryGetContractTargetWorldHint(c, out site);
        }

        static void SnapSpawnY(ref Vector3 pos)
        {
            RaycastHit hit;
            if (Physics.Raycast(pos + Vector3.up * 8f, Vector3.down, out hit, 20f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                pos.y = hit.point.y;
        }

        #endregion

        void ClearInteriorDungeonProps()
        {
            ClearProps();
            lastCampRoot = null;
        }

        public void ClearProps()
        {
            for (int i = 0; i < activeProps.Count; i++)
            {
                GameObject go = activeProps[i];
                if (go == null)
                    continue;
                // Tagged monoliths belong to the camp; only strip the ward component.
                if (go.GetComponent<ContractWardProp>() != null
                    && go.GetComponent<ContractObjectiveNote>() == null
                    && go.GetComponent<ContractObjectiveMeshProp>() == null
                    && go.GetComponent<ContractSurveyMarker>() == null
                    && go.name != null
                    && go.name.IndexOf("DaggerfallMesh", System.StringComparison.Ordinal) >= 0
                    && propsRoot != null
                    && go.transform.parent != propsRoot.transform)
                {
                    ContractWardProp ward = go.GetComponent<ContractWardProp>();
                    if (ward != null)
                        Destroy(ward);
                    continue;
                }
                Destroy(go);
            }
            activeProps.Clear();
            placedPositions.Clear();
            if (propsRoot != null)
            {
                Destroy(propsRoot);
                propsRoot = null;
            }
            activeContractId = string.Empty;
        }

        static ModernContractState FindAcceptedHideout(int buildingKey)
        {
            if (ModernQuestStateStore.Instance == null || ModernQuestStateStore.Instance.Data == null)
                return null;
            var contracts = ModernQuestStateStore.Instance.Data.Contracts;
            if (contracts == null)
                return null;
            for (int i = 0; i < contracts.Count; i++)
            {
                ModernContractState c = contracts[i];
                if (c == null || !c.Accepted || c.Completed || !c.Active)
                    continue;
                if (c.VenueKind != ContractVenueKind.TownHideout)
                    continue;
                if (c.TargetBuildingKey == 0 || c.TargetBuildingKey != buildingKey)
                    continue;
                if (!DynamicQuestDirector.IsCreativeArchetype(c))
                    continue;
                return c;
            }
            return null;
        }

        static bool FlagDone(ModernContractState c, int index)
        {
            if (c == null)
                return false;
            int bit = 1 << Mathf.Clamp(index, 0, 30);
            return (c.ObjectiveFlags & bit) != 0;
        }

        static string TownOf(ModernContractState c)
        {
            if (c == null || string.IsNullOrEmpty(c.OriginTown))
                return "the Bay";
            return c.OriginTown;
        }

        public static bool ContractIsLive(string contractId)
        {
            if (string.IsNullOrEmpty(contractId) || DynamicQuestDirector.Instance == null)
                return false;
            ModernContractState c = DynamicQuestDirector.Instance.FindAcceptedContractById(contractId);
            return c != null && c.Accepted && !c.Completed;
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

        public static void FacePlayerXZ(Transform tr)
        {
            if (tr == null || GameManager.Instance == null || GameManager.Instance.PlayerObject == null)
                return;
            Vector3 target = GameManager.Instance.PlayerObject.transform.position;
            Vector3 flat = target - tr.position;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.0001f)
                return;
            tr.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
        }

        public static void ShowLines(string[] lines)
        {
            try
            {
                var box = new DaggerfallMessageBox(DaggerfallUI.UIManager, DaggerfallUI.UIManager.TopWindow, true);
                box.EnableVerticalScrolling(80);
                box.SetText(lines);
                box.ClickAnywhereToClose = true;
                box.AllowCancel = true;
                box.Show();
            }
            catch { /* UI unavailable */ }
        }

        public static string[] WrapBody(string heading, string body)
        {
            var lines = new List<string>(10);
            if (!string.IsNullOrEmpty(heading))
            {
                lines.Add(heading);
                lines.Add(new string('-', heading.Length));
                lines.Add(string.Empty);
            }
            if (!string.IsNullOrEmpty(body))
            {
                string[] words = body.Replace('\n', ' ').Split(' ');
                var line = new System.Text.StringBuilder(48);
                const int width = 42;
                for (int i = 0; i < words.Length; i++)
                {
                    string word = words[i];
                    if (string.IsNullOrEmpty(word))
                        continue;
                    if (line.Length == 0)
                    {
                        line.Append(word);
                        continue;
                    }
                    if (line.Length + 1 + word.Length <= width)
                    {
                        line.Append(' ');
                        line.Append(word);
                        continue;
                    }
                    lines.Add(line.ToString());
                    line.Length = 0;
                    line.Append(word);
                }
                if (line.Length > 0)
                    lines.Add(line.ToString());
            }
            return lines.ToArray();
        }
    }

    /// <summary>Readable contract clue note. Intercepts the parchment visual from ModernQuestClueNote.</summary>
    public class ContractObjectiveNote : MonoBehaviour, IPlayerActivable
    {
        public string ContractId;
        public int Index;
        public string NoteText;
        public string ProgressToast;
        public string CompleteToast;
        bool consumed;

        public void Bind(string contractId, int index, string text, string progressToast, string completeToast)
        {
            ContractId = contractId ?? string.Empty;
            Index = index;
            NoteText = text ?? string.Empty;
            ProgressToast = progressToast ?? string.Empty;
            CompleteToast = completeToast ?? string.Empty;
        }

        public void Activate(RaycastHit hit)
        {
            if (consumed || !ContractObjectivePropSpawner.ContractIsLive(ContractId))
                return;
            consumed = true;
            ContractObjectivePropSpawner.ShowLines(
                ContractObjectivePropSpawner.WrapBody("Note", NoteText));
            if (DynamicQuestDirector.Instance != null)
                DynamicQuestDirector.Instance.NotifyContractObjectiveFlag(
                    ContractId, Index, ProgressToast, CompleteToast);
            gameObject.SetActive(false);
        }
    }

    /// <summary>Activatable crate / chest / relic / drop / contested / specialist target.</summary>
    public class ContractObjectiveMeshProp : MonoBehaviour, IPlayerActivable
    {
        public enum Mode
        {
            ClueRead = 0,
            SeizeDrop = 1,
            RelicBundle = 2,
            ContestedObject = 3,
            LockedTarget = 4,
            SpecialistCrate = 5,
        }

        public string ContractId;
        public int Index;
        public string Text;
        public Mode PropMode;
        public string ToastQuiet;
        public string ToastForce;
        public bool Locked;
        bool activated;
        bool forcedOpen;

        public void Bind(
            string contractId,
            int index,
            string text,
            Mode mode,
            string toastA,
            string toastB,
            bool locked)
        {
            ContractId = contractId ?? string.Empty;
            Index = index;
            Text = text ?? string.Empty;
            PropMode = mode;
            ToastQuiet = toastA ?? string.Empty;
            ToastForce = toastB ?? string.Empty;
            Locked = locked;
        }

        void Update()
        {
            if (activated || !Locked)
                return;
            if (!ContractObjectivePropSpawner.ContractIsLive(ContractId))
                return;
            if (GameManager.Instance == null || GameManager.Instance.PlayerObject == null)
                return;
            float dist = Vector3.Distance(transform.position, GameManager.Instance.PlayerObject.transform.position);
            if (dist > 2.6f)
                return;
            WeaponManager wm = GameManager.Instance.WeaponManager;
            if (wm != null && wm.ScreenWeapon != null && wm.ScreenWeapon.IsAttacking())
                forcedOpen = true;
        }

        public void Activate(RaycastHit hit)
        {
            if (activated || !ContractObjectivePropSpawner.ContractIsLive(ContractId))
                return;
            activated = true;

            if (DynamicQuestDirector.Instance == null)
                return;

            if (PropMode == Mode.ClueRead)
            {
                if (!string.IsNullOrEmpty(Text))
                    ContractObjectivePropSpawner.ShowLines(
                        ContractObjectivePropSpawner.WrapBody("Clue", Text));
                DynamicQuestDirector.Instance.NotifyContractObjectiveFlag(
                    ContractId, Index, ToastQuiet, ToastForce);
                return;
            }

            if (PropMode == Mode.SeizeDrop || PropMode == Mode.RelicBundle)
            {
                if (!string.IsNullOrEmpty(Text))
                    ContractObjectivePropSpawner.ShowLines(
                        ContractObjectivePropSpawner.WrapBody("Seized", Text));
                DynamicQuestDirector.Instance.NotifyContractItemRecovered(
                    ContractId, false, ToastQuiet, ToastForce);
                gameObject.SetActive(false);
                return;
            }

            if (PropMode == Mode.ContestedObject)
            {
                OpenDebtChoice();
                activated = false;
                return;
            }

            if (PropMode == Mode.LockedTarget || PropMode == Mode.SpecialistCrate)
            {
                ModernContractState c = DynamicQuestDirector.Instance.FindAcceptedContractById(ContractId);
                bool quiet = c != null && c.GuardsKilled <= 0 && !forcedOpen;
                DynamicQuestDirector.Instance.NotifyContractItemRecovered(
                    ContractId, quiet, ToastQuiet, ToastForce);
                gameObject.SetActive(false);
            }
        }

        void OpenDebtChoice()
        {
            ModernContractState c = DynamicQuestDirector.Instance != null
                ? DynamicQuestDirector.Instance.FindAcceptedContractById(ContractId)
                : null;
            if (c == null)
                return;
            ContractArchetypeContent.DebtContent debt;
            if (!ContractArchetypeContent.TryGetDebt(c.TemplateId, out debt))
                return;
            PushDebtChoice(c.ContractId, debt.SpokenLine, debt.OptionA, debt.OptionB);
        }

        public static void PushDebtChoice(string contractId, string prompt, string optionA, string optionB)
        {
            try
            {
                var win = new ModernContractResolutionChoiceWindow(
                    DaggerfallUI.UIManager, prompt, optionA, optionB,
                    choice =>
                    {
                        if (DynamicQuestDirector.Instance != null)
                            DynamicQuestDirector.Instance.NotifyContractResolutionChosenInWorld(contractId, choice);
                    });
                DaggerfallUI.UIManager.PushWindow(win);
            }
            catch
            {
                try
                {
                    var box = new DaggerfallMessageBox(DaggerfallUI.UIManager, DaggerfallUI.UIManager.TopWindow, true);
                    box.SetText(new[] { prompt ?? string.Empty, string.Empty, optionA ?? string.Empty, optionB ?? string.Empty });
                    box.AddButton(DaggerfallMessageBox.MessageBoxButtons.Yes);
                    box.AddButton(DaggerfallMessageBox.MessageBoxButtons.No);
                    box.OnButtonClick += (sender, button) =>
                    {
                        sender.CloseWindow();
                        string id = button == DaggerfallMessageBox.MessageBoxButtons.No ? "alternate" : "standard";
                        if (DynamicQuestDirector.Instance != null)
                            DynamicQuestDirector.Instance.NotifyContractResolutionChosenInWorld(contractId, id);
                    };
                    box.Show();
                }
                catch { /* UI unavailable */ }
            }
        }
    }

    /// <summary>Ward / altar that breaks from Activate, melee, or spell hits.</summary>
    public class ContractWardProp : MonoBehaviour, IPlayerActivable
    {
        public string ContractId;
        public int Index;
        public string ProgressToast;
        public string CompleteToast;
        public bool ColdBlueGlow;
        int hitPoints = 3;
        float nextHitTime;
        bool broken;
        Light glow;

        public void Bind(string contractId, int index, bool coldBlue, string progressToast, string completeToast)
        {
            ContractId = contractId ?? string.Empty;
            Index = index;
            ColdBlueGlow = coldBlue;
            ProgressToast = progressToast ?? string.Empty;
            CompleteToast = completeToast ?? string.Empty;
            hitPoints = 3;
            ApplyGlow();
        }

        void ApplyGlow()
        {
            glow = gameObject.GetComponent<Light>();
            if (glow == null)
                glow = gameObject.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.range = 6.5f;
            glow.intensity = 1.15f;
            glow.color = ColdBlueGlow
                ? new Color(0.35f, 0.62f, 0.95f, 1f)
                : new Color(0.55f, 0.28f, 0.72f, 1f);
            Tint(ColdBlueGlow
                ? new Color(0.35f, 0.62f, 0.95f, 1f)
                : new Color(0.42f, 0.78f, 0.28f, 1f));
        }

        void Tint(Color color)
        {
            Renderer[] rends = GetComponentsInChildren<Renderer>();
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null)
                    continue;
                Material mat = rends[i].material;
                if (mat != null && mat.HasProperty("_Color"))
                    mat.color = Color.Lerp(mat.color, color, 0.4f);
            }
        }

        void Update()
        {
            if (broken || !ContractObjectivePropSpawner.ContractIsLive(ContractId))
                return;
            if (GameManager.Instance == null || GameManager.Instance.PlayerObject == null)
                return;
            if (Time.time < nextHitTime)
                return;
            float dist = Vector3.Distance(transform.position, GameManager.Instance.PlayerObject.transform.position);
            if (dist > 2.5f)
                return;

            bool attacking = false;
            WeaponManager wm = GameManager.Instance.WeaponManager;
            if (wm != null && wm.ScreenWeapon != null && wm.ScreenWeapon.IsAttacking())
                attacking = true;
            if (!attacking && GameManager.Instance.PlayerSpellCasting != null
                && GameManager.Instance.PlayerSpellCasting.IsPlayingAnim)
                attacking = true;
            if (!attacking)
                return;

            nextHitTime = Time.time + 0.4f;
            TakeHit();
        }

        public void Activate(RaycastHit hit)
        {
            if (broken || !ContractObjectivePropSpawner.ContractIsLive(ContractId))
                return;
            BreakWard();
        }

        void TakeHit()
        {
            hitPoints--;
            if (hitPoints <= 0)
                BreakWard();
        }

        void BreakWard()
        {
            if (broken)
                return;
            broken = true;
            if (glow != null)
                glow.enabled = false;
            Tint(new Color(0.35f, 0.35f, 0.35f, 1f));
            if (DynamicQuestDirector.Instance != null)
                DynamicQuestDirector.Instance.NotifyContractObjectiveFlag(
                    ContractId, Index, ProgressToast, CompleteToast);
        }
    }

    /// <summary>Survey cairn / marker. Activate records the point.</summary>
    public class ContractSurveyMarker : MonoBehaviour, IPlayerActivable
    {
        public string ContractId;
        public int Index;
        public string ProgressToast;
        public string CompleteToast;
        bool marked;

        public void Bind(string contractId, int index, string progressToast, string completeToast)
        {
            ContractId = contractId ?? string.Empty;
            Index = index;
            ProgressToast = progressToast ?? string.Empty;
            CompleteToast = completeToast ?? string.Empty;
        }

        public void Activate(RaycastHit hit)
        {
            if (marked || !ContractObjectivePropSpawner.ContractIsLive(ContractId))
                return;
            marked = true;
            if (DynamicQuestDirector.Instance != null)
                DynamicQuestDirector.Instance.NotifyContractObjectiveFlag(
                    ContractId, Index, ProgressToast, CompleteToast);
        }
    }

    /// <summary>Captive billboard that faces the player's position on the XZ plane.</summary>
    public class ContractCaptiveProp : MonoBehaviour, IPlayerActivable
    {
        public string ContractId;
        public string ThankYou;
        public string CompleteToast;
        bool freed;

        public void Bind(string contractId, string thankYou, string completeToast)
        {
            ContractId = contractId ?? string.Empty;
            ThankYou = thankYou ?? string.Empty;
            CompleteToast = completeToast ?? string.Empty;
        }

        void LateUpdate()
        {
            ContractObjectivePropSpawner.FacePlayerXZ(transform);
        }

        public void Activate(RaycastHit hit)
        {
            if (freed || !ContractObjectivePropSpawner.ContractIsLive(ContractId))
                return;
            freed = true;
            ContractObjectivePropSpawner.ShowLines(
                ContractObjectivePropSpawner.WrapBody("Freed", ThankYou));
            if (DynamicQuestDirector.Instance != null)
                DynamicQuestDirector.Instance.NotifyContractCaptiveFreed(ContractId, CompleteToast);
            gameObject.SetActive(false);
        }
    }

    /// <summary>Debtor NPC. Activate opens the in-world moral choice.</summary>
    public class ContractDebtorProp : MonoBehaviour, IPlayerActivable
    {
        public string ContractId;
        public string SpokenLine;
        public string OptionA;
        public string OptionB;
        bool choosing;

        public void Bind(string contractId, string spoken, string optionA, string optionB)
        {
            ContractId = contractId ?? string.Empty;
            SpokenLine = spoken ?? string.Empty;
            OptionA = optionA ?? string.Empty;
            OptionB = optionB ?? string.Empty;
        }

        void LateUpdate()
        {
            ContractObjectivePropSpawner.FacePlayerXZ(transform);
        }

        public void Activate(RaycastHit hit)
        {
            if (!ContractObjectivePropSpawner.ContractIsLive(ContractId))
                return;
            ModernContractState c = DynamicQuestDirector.Instance != null
                ? DynamicQuestDirector.Instance.FindAcceptedContractById(ContractId)
                : null;
            if (c != null && (c.ResolutionChosenInWorld || c.ObjectiveComplete))
                return;
            if (choosing)
                return;
            choosing = true;
            ContractObjectiveMeshProp.PushDebtChoice(ContractId, SpokenLine, OptionA, OptionB);
            choosing = false;
        }
    }
}
