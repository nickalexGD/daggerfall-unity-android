// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Spawns physical, interactable quest clues (parchment notes) inside matching buildings
    /// and dungeons for active Chronicle stages AND Heard Rumors (Talk follow-ups not yet
    /// accepted into the Journal). Reuses the DungeonAdventurerNote visual / IPlayerActivable
    /// pattern so pressing A opens a readable parchment and organically starts / advances
    /// the quest via DynamicQuestDirector.BeginArcFromWorldDiscovery.
    /// </summary>
    public class ModernQuestClueSpawner : MonoBehaviour
    {
        public static ModernQuestClueSpawner Instance { get; private set; }

        const string ClueRootName = "ModernQuestClues";
        const float DoorClearRadius = 2.2f;
        const float MinPlayerDistance = 2.8f;

        GameObject cluesRoot;
        readonly List<GameObject> activeClues = new List<GameObject>(4);
        string activeArcId;
        string activeStageId;
        bool spawnedInBuilding;
        bool spawnedInDungeon;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            ClearClues();
        }

        void OnEnable()
        {
            PlayerEnterExit.OnTransitionInterior += OnTransitionInterior;
            PlayerEnterExit.OnTransitionDungeonInterior += OnTransitionDungeonInterior;
            PlayerEnterExit.OnTransitionExterior += OnTransitionExterior;
            PlayerEnterExit.OnTransitionDungeonExterior += OnTransitionExterior;
        }

        void OnDisable()
        {
            PlayerEnterExit.OnTransitionInterior -= OnTransitionInterior;
            PlayerEnterExit.OnTransitionDungeonInterior -= OnTransitionDungeonInterior;
            PlayerEnterExit.OnTransitionExterior -= OnTransitionExterior;
            PlayerEnterExit.OnTransitionDungeonExterior -= OnTransitionExterior;
        }

        void OnTransitionExterior(PlayerEnterExit.TransitionEventArgs args)
        {
            ClearClues();
            spawnedInBuilding = false;
            spawnedInDungeon = false;
        }

        void OnTransitionInterior(PlayerEnterExit.TransitionEventArgs args)
        {
            ClearClues();
            spawnedInBuilding = false;
            spawnedInDungeon = false;
            TrySpawnForCurrentInterior();
        }

        void OnTransitionDungeonInterior(PlayerEnterExit.TransitionEventArgs args)
        {
            ClearClues();
            spawnedInBuilding = false;
            spawnedInDungeon = false;
            TrySpawnForCurrentInterior();
        }

        /// <summary>True when a physical clue for this arc/stage is currently spawned.</summary>
        public static bool HasActiveClueForStage(string arcId, string stageId)
        {
            if (Instance == null || string.IsNullOrEmpty(arcId) || string.IsNullOrEmpty(stageId))
                return false;
            return Instance.activeClues.Count > 0
                && string.Equals(Instance.activeArcId, arcId, System.StringComparison.Ordinal)
                && string.Equals(Instance.activeStageId, stageId, System.StringComparison.Ordinal);
        }

        /// <summary>
        /// Attempt to spawn a clue if the player is already inside a matching building/dungeon
        /// for an active stage (also called after stage changes while still indoors).
        /// </summary>
        public void TrySpawnForCurrentInterior()
        {
            if (DaggerfallUnity.Settings != null && !DaggerfallUnity.Settings.EnableModernChronicleQuests)
                return;
            if (ModernQuestStateStore.Instance == null || DynamicQuestDirector.Instance == null)
                return;

            PlayerEnterExit pee = GameManager.Instance != null ? GameManager.Instance.PlayerEnterExit : null;
            if (pee == null)
                return;

            if (pee.IsPlayerInsideDungeon)
            {
                TrySpawnDungeonClue();
                return;
            }

            if (pee.IsPlayerInsideBuilding)
                TrySpawnBuildingClue();
        }

        void TrySpawnBuildingClue()
        {
            if (spawnedInBuilding && activeClues.Count > 0)
                return;

            ModernQuestArcState arcState;
            ModernQuestArc def;
            ModernQuestStage stage;
            if (!TryFindActiveBuildingStage(out arcState, out def, out stage))
                return;

            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            Transform parent = null;
            if (pee.Interior != null)
                parent = pee.Interior.transform;
            if (parent == null)
                return;

            Vector3 place;
            if (!TryFindFloorPlacement(parent, out place))
                return;

            string body = BuildClueBody(def, stage);
            SpawnClue(parent, place, def.Id, stage.Id, def.Title, body);
            spawnedInBuilding = true;
        }

        void TrySpawnDungeonClue()
        {
            if (spawnedInDungeon && activeClues.Count > 0)
                return;

            ModernQuestArcState arcState;
            ModernQuestArc def;
            ModernQuestStage stage;
            if (!TryFindActiveDungeonStage(out arcState, out def, out stage))
                return;

            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            Transform parent = null;
            if (pee.Dungeon != null)
                parent = pee.Dungeon.transform;
            if (parent == null)
                return;

            Vector3 place;
            if (!TryFindDungeonFloorPlacement(out place))
                return;

            string body = BuildClueBody(def, stage);
            SpawnClue(parent, place, def.Id, stage.Id, def.Title, body);
            spawnedInDungeon = true;
        }

        bool TryFindActiveBuildingStage(out ModernQuestArcState arcState, out ModernQuestArc def, out ModernQuestStage stage)
        {
            arcState = null;
            def = default(ModernQuestArc);
            stage = default(ModernQuestStage);

            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            DFLocation.BuildingTypes here = DFLocation.BuildingTypes.None;
            try { here = pee.BuildingType; }
            catch { return false; }

            // Prefer already-active journal arcs, then Heard Rumors from Talk.
            if (TryFindBuildingStageInActiveArcs(here, pee, out arcState, out def, out stage))
                return true;
            return TryFindBuildingStageInHeardRumors(here, pee, out arcState, out def, out stage);
        }

        bool TryFindBuildingStageInActiveArcs(
            DFLocation.BuildingTypes here,
            PlayerEnterExit pee,
            out ModernQuestArcState arcState,
            out ModernQuestArc def,
            out ModernQuestStage stage)
        {
            arcState = null;
            def = default(ModernQuestArc);
            stage = default(ModernQuestStage);

            var arcs = ModernQuestStateStore.Instance.Data.Arcs;
            if (arcs == null)
                return false;

            for (int i = 0; i < arcs.Count; i++)
            {
                ModernQuestArcState state = arcs[i];
                if (state == null || state.Completed)
                    continue;
                if (string.IsNullOrEmpty(state.StageId) || state.StageId == "locked" || state.StageId == "done")
                    continue;

                ModernQuestArc arcDef;
                ModernQuestStage arcStage;
                if (!ModernQuestCatalog.TryGetArc(state.ArcId, out arcDef))
                    continue;
                if (!ModernQuestCatalog.TryGetStage(arcDef, state.StageId, out arcStage))
                    continue;
                if (!BuildingStageMatchesInterior(state, arcDef, arcStage, here, pee))
                    continue;

                arcState = state;
                def = arcDef;
                stage = arcStage;
                return true;
            }
            return false;
        }

        bool TryFindBuildingStageInHeardRumors(
            DFLocation.BuildingTypes here,
            PlayerEnterExit pee,
            out ModernQuestArcState arcState,
            out ModernQuestArc def,
            out ModernQuestStage stage)
        {
            arcState = null;
            def = default(ModernQuestArc);
            stage = default(ModernQuestStage);

            List<string> heard = ModernQuestStateStore.Instance.Data.HeardRumorArcIds;
            if (heard == null || heard.Count == 0)
                return false;

            for (int i = 0; i < heard.Count; i++)
            {
                string arcId = heard[i];
                if (string.IsNullOrEmpty(arcId))
                    continue;
                if (DynamicQuestDirector.Instance != null
                    && DynamicQuestDirector.Instance.IsArcStartedOrDone(arcId))
                    continue;

                ModernQuestArc arcDef;
                if (!ModernQuestCatalog.TryGetArc(arcId, out arcDef))
                    continue;
                ModernQuestStage arcStage;
                if (!ModernQuestCatalog.TryGetStage(arcDef, arcDef.IntroStageId, out arcStage))
                    continue;

                // Provisional locked state — clue read will BeginArcFromWorldDiscovery.
                ModernQuestArcState state = ModernQuestStateStore.Instance.GetOrCreateArc(arcId);
                if (state.Completed || (state.StageId != "locked" && !string.IsNullOrEmpty(state.StageId)
                    && state.StageId != "done" && state.StageId != arcDef.IntroStageId))
                {
                    // Already past intro somehow — skip.
                    if (state.StageId != "locked" && state.StageId != arcDef.IntroStageId)
                        continue;
                }

                if (!BuildingStageMatchesInterior(state, arcDef, arcStage, here, pee, ignoreObjectiveMet: true))
                    continue;

                // Leave StageId locked — BeginArcFromWorldDiscovery owns the Journal start.
                // SpawnClue records IntroStageId on the physical note itself.
                arcState = state;
                def = arcDef;
                stage = arcStage;
                return true;
            }
            return false;
        }

        static bool BuildingStageMatchesInterior(
            ModernQuestArcState state,
            ModernQuestArc arcDef,
            ModernQuestStage arcStage,
            DFLocation.BuildingTypes here,
            PlayerEnterExit pee,
            bool ignoreObjectiveMet = false)
        {
            if (!DynamicQuestDirector.StageRequiresWorldAction(arcStage, arcDef))
                return false;
            if (!ignoreObjectiveMet
                && DynamicQuestDirector.IsStageObjectiveMet(state, arcStage, arcDef)
                && !DynamicQuestDirector.StageUsesPhysicalActionBranching(arcStage, arcDef))
                return false;

            int foes;
            bool needsDungeon;
            DFLocation.BuildingTypes needBuilding;
            bool needHouse;
            bool needTalk;
            bool needRest;
            DynamicQuestDirector.GetEffectiveRequirements(arcStage, arcDef, out foes, out needsDungeon,
                out needBuilding, out needHouse, out needTalk, out needRest);

            if (needHouse && (DynamicQuestDirector.IsHouseBuilding(here) || pee.IsPlayerInsideResidence))
                return true;
            if (needBuilding != DFLocation.BuildingTypes.None
                && DynamicQuestDirector.BuildingsSoftMatch(needBuilding, here))
                return true;
            if (DynamicQuestDirector.StageUsesPhysicalActionBranching(arcStage, arcDef)
                && arcStage.RequiredBuilding != DFLocation.BuildingTypes.None
                && DynamicQuestDirector.BuildingsSoftMatch(arcStage.RequiredBuilding, here))
                return true;
            // Implicit talk/building stages also spawn a clue inside matching inferred buildings.
            if (needTalk && needBuilding == DFLocation.BuildingTypes.None && !needHouse && !needsDungeon)
            {
                DFLocation.BuildingTypes inferred = DynamicQuestDirector.InferBuildingFromArc(arcDef);
                if (DynamicQuestDirector.BuildingsSoftMatch(inferred, here))
                    return true;
            }
            return false;
        }

        bool TryFindActiveDungeonStage(out ModernQuestArcState arcState, out ModernQuestArc def, out ModernQuestStage stage)
        {
            arcState = null;
            def = default(ModernQuestArc);
            stage = default(ModernQuestStage);

            if (TryFindDungeonStageInActiveArcs(out arcState, out def, out stage))
                return true;
            return TryFindDungeonStageInHeardRumors(out arcState, out def, out stage);
        }

        bool TryFindDungeonStageInActiveArcs(out ModernQuestArcState arcState, out ModernQuestArc def, out ModernQuestStage stage)
        {
            arcState = null;
            def = default(ModernQuestArc);
            stage = default(ModernQuestStage);

            var arcs = ModernQuestStateStore.Instance.Data.Arcs;
            if (arcs == null)
                return false;

            for (int i = 0; i < arcs.Count; i++)
            {
                ModernQuestArcState state = arcs[i];
                if (state == null || state.Completed)
                    continue;
                if (string.IsNullOrEmpty(state.StageId) || state.StageId == "locked" || state.StageId == "done")
                    continue;

                ModernQuestArc arcDef;
                ModernQuestStage arcStage;
                if (!ModernQuestCatalog.TryGetArc(state.ArcId, out arcDef))
                    continue;
                if (!ModernQuestCatalog.TryGetStage(arcDef, state.StageId, out arcStage))
                    continue;
                if (!DungeonStageMatches(state, arcDef, arcStage, ignoreObjectiveMet: false))
                    continue;

                arcState = state;
                def = arcDef;
                stage = arcStage;
                return true;
            }
            return false;
        }

        bool TryFindDungeonStageInHeardRumors(out ModernQuestArcState arcState, out ModernQuestArc def, out ModernQuestStage stage)
        {
            arcState = null;
            def = default(ModernQuestArc);
            stage = default(ModernQuestStage);

            List<string> heard = ModernQuestStateStore.Instance.Data.HeardRumorArcIds;
            if (heard == null || heard.Count == 0)
                return false;

            for (int i = 0; i < heard.Count; i++)
            {
                string arcId = heard[i];
                if (string.IsNullOrEmpty(arcId))
                    continue;
                if (DynamicQuestDirector.Instance != null
                    && DynamicQuestDirector.Instance.IsArcStartedOrDone(arcId))
                    continue;

                ModernQuestArc arcDef;
                if (!ModernQuestCatalog.TryGetArc(arcId, out arcDef))
                    continue;
                ModernQuestStage arcStage;
                if (!ModernQuestCatalog.TryGetStage(arcDef, arcDef.IntroStageId, out arcStage))
                    continue;

                ModernQuestArcState state = ModernQuestStateStore.Instance.GetOrCreateArc(arcId);
                if (!DungeonStageMatches(state, arcDef, arcStage, ignoreObjectiveMet: true))
                    continue;

                // Building-first rumors should not drop a dungeon clue before the local building lead.
                int foes;
                bool needsDungeon;
                DFLocation.BuildingTypes needBuilding;
                bool needHouse;
                DynamicQuestDirector.GetEffectiveRequirements(arcStage, arcDef, out foes, out needsDungeon,
                    out needBuilding, out needHouse, out _, out _);
                if (needBuilding != DFLocation.BuildingTypes.None || needHouse)
                    continue;

                arcState = state;
                def = arcDef;
                stage = arcStage;
                return true;
            }
            return false;
        }

        static bool DungeonStageMatches(
            ModernQuestArcState state,
            ModernQuestArc arcDef,
            ModernQuestStage arcStage,
            bool ignoreObjectiveMet)
        {
            int foes;
            bool needsDungeon;
            DynamicQuestDirector.GetEffectiveRequirements(arcStage, arcDef, out foes, out needsDungeon,
                out _, out _, out _, out _);
            bool wantsDungeon = needsDungeon
                || arcStage.IsDungeonHint
                || DynamicQuestDirector.StageUsesPhysicalActionBranching(arcStage, arcDef);
            if (!wantsDungeon)
                return false;

            if (!DungeonMatches(arcStage, arcDef, state))
                return false;

            if (!ignoreObjectiveMet
                && DynamicQuestDirector.IsStageObjectiveMet(state, arcStage, arcDef)
                && !DynamicQuestDirector.StageUsesPhysicalActionBranching(arcStage, arcDef)
                && foes <= 0)
                return false;

            return true;
        }

        static bool DungeonMatches(ModernQuestStage stage, ModernQuestArc arc, ModernQuestArcState state)
        {
            try
            {
                if (GameManager.Instance == null || GameManager.Instance.PlayerGPS == null)
                    return true;
                if (!GameManager.Instance.PlayerGPS.HasCurrentLocation)
                    return true;

                DFLocation location = GameManager.Instance.PlayerGPS.CurrentLocation;
                if (state != null
                    && !string.IsNullOrEmpty(state.AssignedDungeonName)
                    && !string.IsNullOrEmpty(location.Name)
                    && string.Equals(location.Name, state.AssignedDungeonName, System.StringComparison.OrdinalIgnoreCase))
                    return true;

                var theme = QuestEntranceAlignment.InferThemeFromStage(stage);
                if (theme == QuestEntranceAlignment.EntranceTheme.None
                    && (!string.IsNullOrEmpty(arc.Title) || !string.IsNullOrEmpty(arc.HookToast)))
                {
                    theme = QuestEntranceAlignment.InferThemeFromText(
                        (arc.Title ?? string.Empty) + " " + (arc.HookToast ?? string.Empty));
                }
                if (theme == QuestEntranceAlignment.EntranceTheme.None)
                    return true;
                return QuestEntranceAlignment.LocationMatchesQuestTheme(location, theme);
            }
            catch
            {
                return true;
            }
        }

        static string BuildClueBody(ModernQuestArc def, ModernQuestStage stage)
        {
            // ASCII only — DaggerfallFont renders non-ASCII as '?'.
            string body = !string.IsNullOrEmpty(stage.Body) ? stage.Body : stage.PinText;
            if (string.IsNullOrEmpty(body))
                body = "A scrap of parchment whispers of unfinished business.";
            string title = !string.IsNullOrEmpty(def.Title) ? def.Title : "Quest Note";
            return body + " - " + title;
        }

        void SpawnClue(Transform parent, Vector3 worldPos, string arcId, string stageId, string arcTitle, string body)
        {
            ClearClues();

            cluesRoot = new GameObject(ClueRootName);
            cluesRoot.transform.SetParent(parent, false);

            GameObject noteGo = ModernQuestClueNote.Create(cluesRoot.transform, worldPos, arcId, stageId, arcTitle, body);
            activeClues.Add(noteGo);
            activeArcId = arcId;
            activeStageId = stageId;
        }

        bool TryFindFloorPlacement(Transform interiorRoot, out Vector3 worldPos)
        {
            worldPos = Vector3.zero;
            if (GameManager.Instance == null || GameManager.Instance.PlayerObject == null)
                return false;

            Vector3 playerPos = GameManager.Instance.PlayerObject.transform.position;
            Bounds localBounds = ComputeLocalBounds(interiorRoot);
            Vector3 centerLocal = localBounds.center;
            Vector3 ext = localBounds.extents;

            Vector3 entryLocal = interiorRoot.InverseTransformPoint(playerPos);
            var rng = new System.Random(unchecked(arcSeed() ^ 0xC1A5));

            for (int attempt = 0; attempt < 10; attempt++)
            {
                float side = attempt % 4;
                Vector3 local;
                if (side == 0)
                    local = new Vector3(centerLocal.x - ext.x * 0.55f, 0.05f, centerLocal.z + ((rng.Next(0, 256) / 255f) - 0.5f) * ext.z * 0.7f);
                else if (side == 1)
                    local = new Vector3(centerLocal.x + ext.x * 0.55f, 0.05f, centerLocal.z + ((rng.Next(0, 256) / 255f) - 0.5f) * ext.z * 0.7f);
                else if (side == 2)
                    local = new Vector3(centerLocal.x + ((rng.Next(0, 256) / 255f) - 0.5f) * ext.x * 0.7f, 0.05f, centerLocal.z - ext.z * 0.55f);
                else
                    local = new Vector3(centerLocal.x + ((rng.Next(0, 256) / 255f) - 0.5f) * ext.x * 0.7f, 0.05f, centerLocal.z + ext.z * 0.55f);

                Vector3 flat = local; flat.y = 0f;
                Vector3 entryFlat = entryLocal; entryFlat.y = 0f;
                if (Vector3.Distance(flat, entryFlat) < DoorClearRadius)
                    continue;

                Vector3 candidate = interiorRoot.TransformPoint(local);
                RaycastHit hit;
                if (Physics.Raycast(candidate + Vector3.up * 2.2f, Vector3.down, out hit, 6f, DFULayerMasks.CorporealMask))
                {
                    Vector3 place = hit.point + Vector3.up * 0.05f;
                    if (Vector3.Distance(place, playerPos) < MinPlayerDistance)
                        continue;
                    worldPos = place;
                    return true;
                }
            }

            // Fallback: a short offset from the player, raycast down.
            Vector3 fallback = playerPos + GameManager.Instance.PlayerObject.transform.forward * 3.2f;
            RaycastHit fallHit;
            if (Physics.Raycast(fallback + Vector3.up * 2f, Vector3.down, out fallHit, 6f, DFULayerMasks.CorporealMask))
            {
                worldPos = fallHit.point + Vector3.up * 0.05f;
                return true;
            }
            return false;
        }

        bool TryFindDungeonFloorPlacement(out Vector3 worldPos)
        {
            worldPos = Vector3.zero;
            if (GameManager.Instance == null || GameManager.Instance.PlayerObject == null)
                return false;

            Vector3 playerPos = GameManager.Instance.PlayerObject.transform.position;
            var rng = new System.Random(unchecked(arcSeed() ^ 0xD00E));

            for (int i = 0; i < 8; i++)
            {
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float dist = 4f + (float)rng.NextDouble() * 8f;
                Vector3 candidate = playerPos + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
                RaycastHit hit;
                if (Physics.Raycast(candidate + Vector3.up * 2f, Vector3.down, out hit, 6f, DFULayerMasks.CorporealMask))
                {
                    Vector3 place = hit.point + Vector3.up * 0.05f;
                    if (Vector3.Distance(place, playerPos) < MinPlayerDistance)
                        continue;
                    worldPos = place;
                    return true;
                }
            }

            Vector3 near = playerPos + GameManager.Instance.PlayerObject.transform.forward * 3.5f;
            RaycastHit nearHit;
            if (Physics.Raycast(near + Vector3.up * 2f, Vector3.down, out nearHit, 6f, DFULayerMasks.CorporealMask))
            {
                worldPos = nearHit.point + Vector3.up * 0.05f;
                return true;
            }
            return false;
        }

        int arcSeed()
        {
            int seed = 12345;
            if (!string.IsNullOrEmpty(activeArcId))
            {
                for (int i = 0; i < activeArcId.Length; i++)
                    seed = (seed * 31) + activeArcId[i];
            }
            if (!string.IsNullOrEmpty(activeStageId))
            {
                for (int i = 0; i < activeStageId.Length; i++)
                    seed = (seed * 37) + activeStageId[i];
            }
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                    seed ^= GameManager.Instance.PlayerGPS.CurrentRegionIndex * 9973;
            }
            catch { /* ignore */ }
            return seed;
        }

        static Bounds ComputeLocalBounds(Transform root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers == null || renderers.Length == 0)
                return new Bounds(Vector3.up, new Vector3(6f, 3f, 6f));

            Bounds b = new Bounds(root.InverseTransformPoint(renderers[0].bounds.center), Vector3.zero);
            for (int i = 0; i < renderers.Length; i++)
            {
                Bounds wb = renderers[i].bounds;
                Vector3 c = root.InverseTransformPoint(wb.center);
                b.Encapsulate(c + Vector3.right * wb.extents.x);
                b.Encapsulate(c - Vector3.right * wb.extents.x);
                b.Encapsulate(c + Vector3.forward * wb.extents.z);
                b.Encapsulate(c - Vector3.forward * wb.extents.z);
                b.Encapsulate(c + Vector3.up * wb.extents.y);
                b.Encapsulate(c - Vector3.up * wb.extents.y);
            }
            return b;
        }

        void ClearClues()
        {
            for (int i = 0; i < activeClues.Count; i++)
            {
                if (activeClues[i] != null)
                    Destroy(activeClues[i]);
            }
            activeClues.Clear();
            if (cluesRoot != null)
            {
                Destroy(cluesRoot);
                cluesRoot = null;
            }
            activeArcId = null;
            activeStageId = null;
        }
    }

    /// <summary>
    /// Physical quest clue — glowing parchment implementing IPlayerActivable for Contextual Interact (A).
    /// </summary>
    public class ModernQuestClueNote : MonoBehaviour, IPlayerActivable
    {
        public string ArcId { get; private set; }
        public string StageId { get; private set; }
        public string ArcTitle { get; private set; }
        public string NoteText { get; private set; }
        bool consumed;

        static Material sharedMat;
        static Texture2D sharedTex;

        public static GameObject Create(
            Transform parent,
            Vector3 position,
            string arcId,
            string stageId,
            string arcTitle,
            string text)
        {
            var go = new GameObject("ModernQuestClue");
            go.transform.SetParent(parent, false);
            go.transform.position = position;

            EnsureSharedVisuals();

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "ClueBillboard";
            Object.Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(go.transform, false);
            quad.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            quad.transform.localScale = new Vector3(0.30f, 0.38f, 0.30f);
            var mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = sharedMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            quad.AddComponent<WaymarkBillboard>();

            var lightGo = new GameObject("ClueGlow");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.82f, 0.45f);
            light.range = 2.0f;
            light.intensity = 0.55f;
            light.shadows = LightShadows.None;

            var col = go.AddComponent<SphereCollider>();
            col.radius = 0.48f;
            col.center = new Vector3(0f, 0.5f, 0f);
            col.isTrigger = true;

            var note = go.AddComponent<ModernQuestClueNote>();
            note.ArcId = arcId;
            note.StageId = stageId;
            note.ArcTitle = arcTitle;
            note.NoteText = text;
            return go;
        }

        public void Activate(RaycastHit hit)
        {
            if (consumed || string.IsNullOrEmpty(NoteText))
                return;
            consumed = true;

            DaggerfallMessageBox box = new DaggerfallMessageBox(DaggerfallUI.UIManager, DaggerfallUI.UIManager.TopWindow, true);
            box.EnableVerticalScrolling(80);
            box.SetText(BuildLetterLines(NoteText));
            box.ClickAnywhereToClose = true;
            box.AllowCancel = true;
            box.OnClose += () =>
            {
                if (DynamicQuestDirector.Instance != null)
                    DynamicQuestDirector.Instance.NotifyPhysicalClueInspected(ArcId, StageId);
            };
            box.Show();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);

            // Hide the note after reading so it cannot be re-triggered.
            gameObject.SetActive(false);
        }

        static string[] BuildLetterLines(string body)
        {
            var lines = new List<string>(12);
            const string heading = "Quest Note";
            lines.Add(heading);
            lines.Add(new string('-', heading.Length));
            lines.Add(string.Empty);

            string mainBody = body;
            string signature = null;
            if (!string.IsNullOrEmpty(body))
            {
                int sep = body.LastIndexOf(" - ", System.StringComparison.Ordinal);
                if (sep >= 0 && sep + 3 < body.Length)
                {
                    mainBody = body.Substring(0, sep).TrimEnd();
                    signature = body.Substring(sep + 3).Trim();
                }
            }

            WrapAscii(mainBody, 42, lines);
            if (!string.IsNullOrEmpty(signature))
            {
                lines.Add(string.Empty);
                string sigLine = "- " + signature;
                if (sigLine.Length <= 42)
                    lines.Add(sigLine);
                else
                    WrapAscii(sigLine, 42, lines);
            }
            return lines.ToArray();
        }

        static void WrapAscii(string text, int width, List<string> dest)
        {
            if (string.IsNullOrEmpty(text))
                return;
            if (width < 8)
                width = 8;

            string[] words = text.Replace('\n', ' ').Split(' ');
            var line = new System.Text.StringBuilder(width + 8);
            for (int i = 0; i < words.Length; i++)
            {
                string word = words[i];
                if (string.IsNullOrEmpty(word))
                    continue;
                while (word.Length > width && line.Length == 0)
                {
                    dest.Add(word.Substring(0, width));
                    word = word.Substring(width);
                }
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
                dest.Add(line.ToString());
                line.Length = 0;
                line.Append(word);
            }
            if (line.Length > 0)
                dest.Add(line.ToString());
        }

        static void EnsureSharedVisuals()
        {
            if (sharedMat != null)
                return;

            sharedTex = new Texture2D(32, 40, TextureFormat.RGBA32, false);
            sharedTex.filterMode = FilterMode.Point;
            sharedTex.wrapMode = TextureWrapMode.Clamp;
            Color parchment = new Color(0.94f, 0.86f, 0.62f, 0.96f);
            Color ink = new Color(0.28f, 0.18f, 0.10f, 0.92f);
            Color edge = new Color(0.60f, 0.42f, 0.22f, 0.95f);
            for (int y = 0; y < 40; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    Color c = parchment;
                    if (x < 2 || x > 29 || y < 2 || y > 37)
                        c = edge;
                    if (y > 8 && y < 34 && x > 6 && x < 26 && (y % 5 == 0) && x % 2 == 0)
                        c = ink;
                    sharedTex.SetPixel(x, y, c);
                }
            }
            sharedTex.Apply(false, true);

            Shader shader = Shader.Find("Unlit/Transparent") ?? Shader.Find("Sprites/Default");
            sharedMat = new Material(shader);
            sharedMat.mainTexture = sharedTex;
            sharedMat.color = Color.white;
        }
    }
}
