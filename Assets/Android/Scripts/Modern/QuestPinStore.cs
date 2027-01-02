// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Stores the currently pinned / tracked quest for HUD + compass.
    /// Modern Chronicle pins expose live objective text and nearest building bearings.
    /// </summary>
    public class QuestPinStore : MonoBehaviour
    {
        public static QuestPinStore Instance { get; private set; }

        /// <summary>
        /// Occasional dirty-check interval for live contract pin text when nothing obvious changed.
        /// Kill / map-pixel / indoor-outdoor / pin changes always refresh immediately.
        /// </summary>
        const float LiveContractRefreshInterval = 0.75f;

        ulong pinnedQuestUid;
        string pinnedTitle = string.Empty;
        string pinnedBody = string.Empty;
        string destLocationName = string.Empty;
        string destRegionName = string.Empty;
        Vector3 destWorldHint;

        bool modernPinActive;
        string modernPinTitle = string.Empty;
        string modernPinBody = string.Empty;
        string modernArcId = string.Empty;
        DFLocation.BuildingTypes modernRequiredBuilding = DFLocation.BuildingTypes.None;
        bool modernRequireAnyHouse;
        Vector3 modernBuildingWorld;
        bool hasModernBuildingTarget;
        // Contract map destination for outdoor compass bearing + Travel Map focus.
        string contractTargetLocationName = string.Empty;
        string contractTargetRegionName = string.Empty;
        int contractTargetRegionIndex = -1;
        int contractTargetMapId;
        bool hasContractMapTarget;
        float nextBuildingScan;

        // ---- Live contract pin / bearing cache (avoids per-frame MAPS.BSA + List churn) ----
        bool liveContractDirty = true;
        float nextLiveContractRefresh;
        string cachedContractId = string.Empty;
        int cachedKillProgress = int.MinValue;
        int cachedKillTarget = int.MinValue;
        bool cachedOutdoors;
        int cachedPlayerMapX = int.MinValue;
        int cachedPlayerMapY = int.MinValue;
        bool cachedObjectiveMet;
        bool cachedAtOrigin;
        DFPosition cachedTargetMapPixel;
        bool hasCachedTargetMapPixel;
        string cachedBearingLabel = string.Empty;
        // Town hideout building world position (cached once per town load — zero per-frame alloc).
        int cachedHideoutBuildingKey;
        int cachedHideoutMapId;
        Vector3 cachedHideoutBuildingWorld;
        bool hasCachedHideoutBuildingWorld;
        ContractVenueKind cachedVenueKind = ContractVenueKind.Dungeon;
        // Wilderness camp world hint (when streamed in / nearby).
        Vector3 cachedCampWorldHint;
        bool hasCachedCampWorldHint;

        // ---- Vanilla pin dirty keys (avoid rebuilding log text every HUD frame) ----
        ulong cachedVanillaQuestUid;
        int cachedVanillaLogCount = -1;
        int cachedVanillaLatestStepId = int.MinValue;
        int cachedVanillaLatestMessageId = int.MinValue;

        void Awake()
        {
            Instance = this;
            StreamingWorld.OnFloatingOriginChange += StreamingWorld_OnFloatingOriginChange;
        }

        void OnDestroy()
        {
            StreamingWorld.OnFloatingOriginChange -= StreamingWorld_OnFloatingOriginChange;
            if (Instance == this)
                Instance = null;
        }

        void StreamingWorld_OnFloatingOriginChange()
        {
            // World-space pin caches go stale across floating-origin shifts.
            hasCachedHideoutBuildingWorld = false;
            cachedHideoutBuildingWorld = Vector3.zero;
            hasModernBuildingTarget = false;
            modernBuildingWorld = Vector3.zero;
            hasCachedCampWorldHint = false;
            cachedCampWorldHint = Vector3.zero;
        }

        /// <summary>
        /// BuildingSummary.Position is block-local. Convert to world space by adding the RMB block
        /// offset packed into buildingKey, then transforming through the location root
        /// (same axes as <c>DaggerfallLocation</c> block placement).
        /// </summary>
        public static Vector3 GetBuildingWorldPosition(DaggerfallLocation loc, BuildingSummary summary)
        {
            if (loc == null)
                return summary.Position;

            int layoutX, layoutY, recordIndex;
            BuildingDirectory.ReverseBuildingKey(summary.buildingKey, out layoutX, out layoutY, out recordIndex);
            Vector3 locationLocal = summary.Position
                + new Vector3(layoutX * RMBLayout.RMBSide, 0f, layoutY * RMBLayout.RMBSide);
            return loc.transform.TransformPoint(locationLocal);
        }

        void Update()
        {
            if (!modernPinActive || ModernQuestStateStore.Instance == null)
                return;

            // Keep body text live as objectives progress (arcs and contracts).
            // Contracts are dirty-checked / throttled — never rebuild pin text or hit MAPS.BSA every frame.
            if (!string.IsNullOrEmpty(modernArcId))
                RefreshLiveObjectiveText();
            else
                RefreshLiveContractTextIfNeeded();

            if (Time.unscaledTime < nextBuildingScan)
                return;
            nextBuildingScan = Time.unscaledTime + 1.25f;
            ScanNearestRequiredBuilding();
            ScanTrackedHideoutBuilding();
            RefreshCampWorldHintIfNeeded();
        }

        public bool HasPinnedQuest
        {
            get { return pinnedQuestUid != 0; }
        }

        /// <summary>True when a Living Iliac Bay / Contract Board pin is active (not a vanilla quest UID).</summary>
        public bool IsModernPinActive
        {
            get { return modernPinActive; }
        }

        /// <summary>UID of the currently pinned quest, or 0 when none.</summary>
        public ulong PinnedQuestUid
        {
            get { return pinnedQuestUid; }
        }

        public bool IsPinnedQuest(ulong questUid)
        {
            return pinnedQuestUid != 0 && pinnedQuestUid == questUid;
        }

        public void PinQuest(Quest quest, Message logMessage, Place place)
        {
            if (quest == null)
            {
                Clear();
                ClearModernPin();
                return;
            }

            modernPinActive = false;
            modernArcId = string.Empty;
            hasModernBuildingTarget = false;
            modernRequiredBuilding = DFLocation.BuildingTypes.None;
            modernRequireAnyHouse = false;
            ClearLiveContractCache();
            PersistTrackedPin();
            pinnedQuestUid = quest.UID;
            pinnedTitle = quest.DisplayName;
            if (string.IsNullOrEmpty(pinnedTitle))
                pinnedTitle = quest.QuestName;
            pinnedTitle = ModernChronicleWindow.FriendlyVanillaQuestTitle(pinnedTitle);

            pinnedBody = ExtractMessageText(logMessage);
            if (string.IsNullOrEmpty(pinnedBody))
                pinnedBody = ExtractBestQuestSummary(quest);
            if (string.IsNullOrEmpty(pinnedBody))
                pinnedBody = !string.IsNullOrEmpty(pinnedTitle) ? pinnedTitle : "Active objective";

            if (place != null && !string.IsNullOrEmpty(place.SiteDetails.locationName))
            {
                destLocationName = place.SiteDetails.locationName;
                destRegionName = place.SiteDetails.regionName;
                destWorldHint = Vector3.zero;
            }
            else
            {
                destLocationName = string.Empty;
                destRegionName = string.Empty;
            }

            DaggerfallUI.AddHUDText("Quest pinned: " + pinnedTitle);
        }

        public void Clear()
        {
            pinnedQuestUid = 0;
            pinnedTitle = string.Empty;
            pinnedBody = string.Empty;
            destLocationName = string.Empty;
            destRegionName = string.Empty;
            cachedVanillaQuestUid = 0;
            cachedVanillaLogCount = -1;
            cachedVanillaLatestStepId = int.MinValue;
            cachedVanillaLatestMessageId = int.MinValue;
            ClearLiveContractCache();
        }

        public void PinModernObjective(string title, string body)
        {
            modernPinActive = true;
            modernPinTitle = title ?? string.Empty;
            modernPinBody = body ?? string.Empty;
            pinnedQuestUid = 1;
            pinnedTitle = modernPinTitle;
            pinnedBody = modernPinBody;
            // Clear previous arc before resolving so contract pins do not keep a stale arc id.
            modernArcId = string.Empty;
            hasModernBuildingTarget = false;
            modernRequiredBuilding = DFLocation.BuildingTypes.None;
            modernRequireAnyHouse = false;
            ClearLiveContractCache();
            // Infer arc id from active arcs if title matches
            ResolveModernArcFromTitle(title);
            RefreshLiveObjectiveText();
            // Contract pins resolve destination after arc resolve fails.
            if (string.IsNullOrEmpty(modernArcId))
                RefreshLiveContractText();
            ScanNearestRequiredBuilding();
            PersistTrackedPin();
        }

        /// <summary>Save what is tracked (or that nothing is) so the choice survives save / load.</summary>
        void PersistTrackedPin()
        {
            ModernQuestStateStore store = ModernQuestStateStore.Instance;
            if (store == null || store.Data == null)
                return;
            string arcId = modernPinActive ? modernArcId ?? string.Empty : string.Empty;
            string title = modernPinActive && string.IsNullOrEmpty(arcId) ? modernPinTitle ?? string.Empty : string.Empty;
            if (arcId == (store.Data.TrackedArcId ?? string.Empty)
                && title == (store.Data.TrackedObjectiveTitle ?? string.Empty))
                return;
            store.Data.TrackedArcId = arcId;
            store.Data.TrackedObjectiveTitle = title;
            store.Save();
        }

        /// <summary>Drop every pin without recording it as the player's choice (New Game).</summary>
        public void ClearAllPins()
        {
            ResetModernPin();
            Clear();
        }

        /// <summary>
        /// Re-apply the pin stored with a loaded save. An untracked save stays untracked.
        /// </summary>
        public void RestoreTrackedPin(string arcId, string objectiveTitle)
        {
            ResetModernPin();
            if (!string.IsNullOrEmpty(arcId))
                PinModernArc(arcId);
            else if (!string.IsNullOrEmpty(objectiveTitle)
                && ModernQuestStateStore.Instance != null
                && ModernQuestStateStore.Instance.FindActiveContractByTitle(objectiveTitle) != null)
                PinModernObjective(objectiveTitle, string.Empty);
        }

        /// <summary>
        /// True when a modern pin (Living Iliac Bay arc or Contract Board objective) matches this title.
        /// Used by Chronicle Track/Untrack for accepted contracts.
        /// </summary>
        public bool IsModernObjectivePinned(string title)
        {
            if (!modernPinActive || string.IsNullOrEmpty(title))
                return false;
            if (string.Equals(modernPinTitle, title, System.StringComparison.Ordinal))
                return true;
            if (string.Equals(pinnedTitle, title, System.StringComparison.Ordinal))
                return true;
            return false;
        }

        public void PinModernArc(string arcId)
        {
            if (string.IsNullOrEmpty(arcId) || ModernQuestStateStore.Instance == null)
                return;
            ModernQuestArc def;
            if (!ModernQuestCatalog.TryGetArc(arcId, out def))
                return;
            var state = ModernQuestStateStore.Instance.GetOrCreateArc(arcId);
            if (state.Completed || state.StageId == "locked" || state.StageId == "done")
                return;
            PinModernObjective(
                def.Title,
                DynamicQuestDirector.FormatLivePin(arcId, state, def));
            // PinModernObjective clears then resolves by title; force the known arc id.
            modernArcId = arcId;
            PersistTrackedPin();
        }

        /// <summary>True when this Chronicle arc is the active modern compass pin.</summary>
        public bool IsModernArcPinned(string arcId)
        {
            return modernPinActive
                && !string.IsNullOrEmpty(arcId)
                && string.Equals(modernArcId, arcId, System.StringComparison.Ordinal);
        }

        public string ModernPinnedArcId
        {
            get { return modernPinActive ? modernArcId : string.Empty; }
        }

        void ResolveModernArcFromTitle(string title)
        {
            if (ModernQuestStateStore.Instance == null || string.IsNullOrEmpty(title))
                return;
            for (int i = 0; i < ModernQuestCatalog.Arcs.Length; i++)
            {
                var arc = ModernQuestCatalog.Arcs[i];
                string badgeTitle = ModernQuestCatalog.TierBadge(arc.Tier) + " " + arc.Title;
                if (title == arc.Title || title == badgeTitle || title.EndsWith(arc.Title))
                {
                    var state = ModernQuestStateStore.Instance.GetOrCreateArc(arc.Id);
                    if (!state.Completed && state.StageId != "locked" && state.StageId != "done")
                    {
                        modernArcId = arc.Id;
                        return;
                    }
                }
            }
        }

        void RefreshLiveObjectiveText()
        {
            if (string.IsNullOrEmpty(modernArcId) || ModernQuestStateStore.Instance == null)
                return;
            ModernQuestArc def;
            if (!ModernQuestCatalog.TryGetArc(modernArcId, out def))
                return;
            var state = ModernQuestStateStore.Instance.GetOrCreateArc(modernArcId);
            if (state.Completed || state.StageId == "locked" || state.StageId == "done")
            {
                ClearModernPin();
                return;
            }

            modernPinTitle = def.Title;
            modernPinBody = DynamicQuestDirector.FormatLivePin(modernArcId, state, def);
            pinnedTitle = modernPinTitle;
            pinnedBody = modernPinBody;

            ModernQuestStage stage;
            if (ModernQuestCatalog.TryGetStage(def, state.StageId, out stage))
            {
                int foes;
                bool needsDungeon;
                DFLocation.BuildingTypes needBuilding;
                bool needHouse;
                bool needTalk;
                bool needRest;
                DynamicQuestDirector.GetEffectiveRequirements(stage, def, out foes, out needsDungeon,
                    out needBuilding, out needHouse, out needTalk, out needRest);
                modernRequiredBuilding = needBuilding;
                modernRequireAnyHouse = needHouse;

                // Outdoor Quest Set-Piece: cache map pixel so Travel Map / compass can guide there.
                if (!string.IsNullOrEmpty(stage.SetPieceId)
                    && state.AssignedSetPiecePixelX >= 0
                    && state.AssignedSetPiecePixelY >= 0)
                {
                    contractTargetLocationName = !string.IsNullOrEmpty(state.AssignedSetPieceName)
                        ? state.AssignedSetPieceName
                        : (!string.IsNullOrEmpty(stage.SetPieceSiteName) ? stage.SetPieceSiteName : stage.Title);
                    contractTargetRegionName = state.AssignedSetPieceRegion ?? string.Empty;
                    contractTargetRegionIndex = -1;
                    contractTargetMapId = 0;
                    hasContractMapTarget = true;
                    cachedTargetMapPixel = new DFPosition(state.AssignedSetPiecePixelX, state.AssignedSetPiecePixelY);
                    hasCachedTargetMapPixel = true;
                    cachedVenueKind = ContractVenueKind.WildernessCamp;
                    cachedObjectiveMet = DynamicQuestDirector.IsSetPieceObjectiveMet(state, stage);
                    cachedAtOrigin = false;
                    cachedBearingLabel = contractTargetLocationName;
                    // World hint for nearby camping: pixel offset like wilderness contracts.
                    try
                    {
                        if (GameManager.Instance != null
                            && GameManager.Instance.PlayerObject != null
                            && GameManager.Instance.PlayerGPS != null)
                        {
                            DFPosition playerPixel = GameManager.Instance.PlayerGPS.CurrentMapPixel;
                            Vector3 playerPos = GameManager.Instance.PlayerObject.transform.position;
                            int dx = state.AssignedSetPiecePixelX - playerPixel.X;
                            int dy = state.AssignedSetPiecePixelY - playerPixel.Y;
                            float dim = MapsFile.WorldMapTerrainDim * MeshReader.GlobalScale;
                            cachedCampWorldHint = playerPos + new Vector3(
                                dx * dim + state.AssignedSetPieceOffsetX,
                                0f,
                                -dy * dim + state.AssignedSetPieceOffsetZ);
                            hasCachedCampWorldHint = true;
                        }
                    }
                    catch
                    {
                        hasCachedCampWorldHint = false;
                    }
                }
            }
            else
            {
                modernRequiredBuilding = DFLocation.BuildingTypes.None;
                modernRequireAnyHouse = false;
            }
        }

        /// <summary>
        /// Dirty-checked live contract pin refresh. Rebuilds FormatContractLivePin / travel-time
        /// only when kill progress, indoor/outdoor, map pixel, or tracked contract actually changed
        /// (plus a light 0.75s fallback while the HUD is relevant).
        /// </summary>
        void RefreshLiveContractTextIfNeeded()
        {
            if (!modernPinActive || !string.IsNullOrEmpty(modernArcId))
                return;
            if (ModernQuestStateStore.Instance == null || string.IsNullOrEmpty(modernPinTitle))
                return;

            ModernContractState match = ModernQuestStateStore.Instance.FindActiveContractByTitle(modernPinTitle);
            if (match == null)
            {
                // Contract turned in or abandoned — drop the pin.
                ClearModernPin();
                return;
            }

            int killProgress = DynamicQuestDirector.GetContractKillProgress(match);
            int killTarget = DynamicQuestDirector.GetContractKillTarget(match);
            bool outdoors = GameManager.Instance != null
                && !GameManager.Instance.IsPlayerInside
                && !GameManager.Instance.IsPlayerInsideDungeon;
            bool atOrigin = DynamicQuestDirector.IsPlayerAtContractOrigin(match);
            bool objectiveMet = DynamicQuestDirector.IsContractObjectiveMet(match);

            int mapX = int.MinValue;
            int mapY = int.MinValue;
            if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
            {
                DFPosition mp = GameManager.Instance.PlayerGPS.CurrentMapPixel;
                mapX = mp.X;
                mapY = mp.Y;
            }

            string contractId = match.ContractId ?? string.Empty;
            // Destination shown on compass/map flips to origin after the kill goal -- compare the
            // resolved guidance name, not the raw dungeon field (avoids perpetual dirty).
            string guidanceName;
            if (objectiveMet)
                guidanceName = match.OriginTown ?? string.Empty;
            else if (match.VenueKind == ContractVenueKind.TownHideout)
                guidanceName = match.OriginTown ?? string.Empty; // travel guidance is the town
            else
                guidanceName = match.TargetLocationName ?? string.Empty;

            bool hudRelevant = IsHudRelevantForLivePin();
            bool dirty = liveContractDirty
                || killProgress != cachedKillProgress
                || killTarget != cachedKillTarget
                || outdoors != cachedOutdoors
                || atOrigin != cachedAtOrigin
                || objectiveMet != cachedObjectiveMet
                || mapX != cachedPlayerMapX
                || mapY != cachedPlayerMapY
                || match.VenueKind != cachedVenueKind
                || !string.Equals(contractId, cachedContractId, System.StringComparison.Ordinal)
                || !string.Equals(guidanceName, contractTargetLocationName, System.StringComparison.Ordinal)
                || (hudRelevant && Time.unscaledTime >= nextLiveContractRefresh);

            if (!dirty)
                return;

            ApplyLiveContractState(match, killProgress, killTarget, outdoors, atOrigin, mapX, mapY);
        }

        static bool IsHudRelevantForLivePin()
        {
            if (GameManager.IsGamePaused)
                return false;
            if (DaggerfallUI.UIManager != null)
            {
                var top = DaggerfallUI.UIManager.TopWindow;
                if (top != null && !(top is DaggerfallHUD))
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Force-refresh a tracked Contract Board pin with live kill progress / turn-in text.
        /// Called on pin / kill / load — bypasses the dirty throttle.
        /// </summary>
        void RefreshLiveContractText()
        {
            liveContractDirty = true;
            RefreshLiveContractTextIfNeeded();
        }

        void ApplyLiveContractState(
            ModernContractState match,
            int killProgress,
            int killTarget,
            bool outdoors,
            bool atOrigin,
            int mapX,
            int mapY)
        {
            modernPinTitle = match.Title ?? modernPinTitle;
            modernPinBody = DynamicQuestDirector.FormatContractLivePin(match);
            pinnedTitle = modernPinTitle;
            pinnedBody = modernPinBody;

            cachedObjectiveMet = DynamicQuestDirector.IsContractObjectiveMet(match);
            cachedAtOrigin = atOrigin;
            cachedVenueKind = match.VenueKind;

            // After the kill goal: guide back to origin town. Otherwise: venue target.
            if (cachedObjectiveMet)
            {
                string originName = match.OriginTown ?? string.Empty;
                if (!string.IsNullOrEmpty(originName))
                {
                    destLocationName = originName;
                    destRegionName = match.OriginRegion ?? string.Empty;
                    contractTargetLocationName = originName;
                    contractTargetRegionName = destRegionName;
                    contractTargetRegionIndex = -1;
                    contractTargetMapId = match.OriginMapId;
                    hasContractMapTarget = true;
                    hasCachedTargetMapPixel = DynamicQuestDirector.TryGetContractOriginMapPixel(
                        match, out cachedTargetMapPixel);
                }
                else
                {
                    ClearContractMapTarget();
                }
                hasCachedHideoutBuildingWorld = false;
                hasCachedCampWorldHint = false;
            }
            else if (match.VenueKind == ContractVenueKind.WildernessCamp
                && match.TargetMapPixelX >= 0 && match.TargetMapPixelY >= 0)
            {
                destLocationName = match.TargetLocationName ?? string.Empty;
                destRegionName = match.OriginRegion ?? string.Empty;
                contractTargetLocationName = !string.IsNullOrEmpty(match.TargetLocationName)
                    ? match.TargetLocationName
                    : "Open Camp";
                contractTargetRegionName = destRegionName;
                contractTargetRegionIndex = match.TargetRegionIndex;
                contractTargetMapId = 0;
                hasContractMapTarget = true;
                hasCachedTargetMapPixel = DynamicQuestDirector.TryGetContractTargetMapPixel(
                    match, out cachedTargetMapPixel);
                hasCachedHideoutBuildingWorld = false;
            }
            else if (match.VenueKind == ContractVenueKind.TownHideout)
            {
                // Away from town: travel map / compass use origin town pixel.
                // In town: ScanTrackedHideoutBuilding caches the building world pos.
                string originName = match.OriginTown ?? string.Empty;
                destLocationName = !string.IsNullOrEmpty(match.TargetBuildingName)
                    ? match.TargetBuildingName
                    : originName;
                destRegionName = match.OriginRegion ?? string.Empty;
                contractTargetLocationName = originName;
                contractTargetRegionName = destRegionName;
                contractTargetRegionIndex = -1;
                contractTargetMapId = match.OriginMapId;
                hasContractMapTarget = !string.IsNullOrEmpty(originName);
                hasCachedTargetMapPixel = DynamicQuestDirector.TryGetContractOriginMapPixel(
                    match, out cachedTargetMapPixel);
                hasCachedCampWorldHint = false;
            }
            else if (!string.IsNullOrEmpty(match.TargetLocationName))
            {
                destLocationName = match.TargetLocationName;
                destRegionName = match.OriginRegion ?? string.Empty;
                contractTargetLocationName = match.TargetLocationName;
                contractTargetRegionName = !string.IsNullOrEmpty(match.OriginRegion)
                    ? match.OriginRegion
                    : destRegionName;
                contractTargetRegionIndex = match.TargetRegionIndex;
                contractTargetMapId = match.TargetMapId;
                hasContractMapTarget = true;
                hasCachedTargetMapPixel = DynamicQuestDirector.TryGetContractTargetMapPixel(
                    match, out cachedTargetMapPixel);
                hasCachedHideoutBuildingWorld = false;
                hasCachedCampWorldHint = false;
            }
            else
            {
                ClearContractMapTarget();
            }

            if (!hasCachedTargetMapPixel)
                cachedTargetMapPixel = new DFPosition(0, 0);

            cachedContractId = match.ContractId ?? string.Empty;
            cachedKillProgress = killProgress;
            cachedKillTarget = killTarget;
            cachedOutdoors = outdoors;
            cachedPlayerMapX = mapX;
            cachedPlayerMapY = mapY;

            RebuildCachedBearingLabel(match, outdoors);
            liveContractDirty = false;
            nextLiveContractRefresh = Time.unscaledTime + LiveContractRefreshInterval;
        }

        void RebuildCachedBearingLabel(ModernContractState match, bool outdoors)
        {
            if (match == null)
            {
                cachedBearingLabel = string.Empty;
                return;
            }

            // Turn-in guidance: label the origin town once the kill goal is met.
            if (cachedObjectiveMet)
            {
                string origin = !string.IsNullOrEmpty(match.OriginTown)
                    ? match.OriginTown
                    : "town";
                if (cachedAtOrigin || !outdoors || !hasCachedTargetMapPixel)
                {
                    cachedBearingLabel = origin;
                    return;
                }

                string bearing = string.Empty;
                string travel = string.Empty;
                if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                {
                    DFPosition playerPixel = GameManager.Instance.PlayerGPS.CurrentMapPixel;
                    bearing = DynamicQuestDirector.CardinalFromMapDelta(
                        cachedTargetMapPixel.X - playerPixel.X,
                        playerPixel.Y - cachedTargetMapPixel.Y);
                    travel = DynamicQuestDirector.FormatTravelTimeHint(playerPixel, cachedTargetMapPixel);
                }

                if (!string.IsNullOrEmpty(bearing) && !string.IsNullOrEmpty(travel))
                    cachedBearingLabel = origin + " (" + bearing + ", " + travel + ")";
                else if (!string.IsNullOrEmpty(bearing))
                    cachedBearingLabel = origin + " (" + bearing + ")";
                else if (!string.IsNullOrEmpty(travel))
                    cachedBearingLabel = origin + " (" + travel + ")";
                else
                    cachedBearingLabel = origin;
                return;
            }

            if (match.VenueKind == ContractVenueKind.TownHideout)
            {
                string building = !string.IsNullOrEmpty(match.TargetBuildingName)
                    ? match.TargetBuildingName
                    : "Residence";
                cachedBearingLabel = building;
                return;
            }

            string siteName = !string.IsNullOrEmpty(match.TargetLocationName)
                ? match.TargetLocationName
                : string.Empty;
            if (string.IsNullOrEmpty(siteName))
            {
                cachedBearingLabel = string.Empty;
                return;
            }

            if (!outdoors || !hasCachedTargetMapPixel)
            {
                cachedBearingLabel = siteName;
                return;
            }

            string killBearing = string.Empty;
            string killTravel = string.Empty;
            if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
            {
                DFPosition playerPixel = GameManager.Instance.PlayerGPS.CurrentMapPixel;
                killBearing = DynamicQuestDirector.CardinalFromMapDelta(
                    cachedTargetMapPixel.X - playerPixel.X,
                    playerPixel.Y - cachedTargetMapPixel.Y);
                killTravel = DynamicQuestDirector.FormatTravelTimeHint(playerPixel, cachedTargetMapPixel);
            }

            if (!string.IsNullOrEmpty(killBearing) && !string.IsNullOrEmpty(killTravel))
                cachedBearingLabel = siteName + " (" + killBearing + ", " + killTravel + ")";
            else if (!string.IsNullOrEmpty(killBearing))
                cachedBearingLabel = siteName + " (" + killBearing + ")";
            else if (!string.IsNullOrEmpty(killTravel))
                cachedBearingLabel = siteName + " (" + killTravel + ")";
            else
                cachedBearingLabel = siteName;
        }

        void ClearContractMapTarget()
        {
            contractTargetLocationName = string.Empty;
            contractTargetRegionName = string.Empty;
            contractTargetRegionIndex = -1;
            contractTargetMapId = 0;
            hasContractMapTarget = false;
            hasCachedTargetMapPixel = false;
            cachedTargetMapPixel = new DFPosition(0, 0);
            cachedBearingLabel = string.Empty;
            cachedObjectiveMet = false;
            cachedAtOrigin = false;
            cachedVenueKind = ContractVenueKind.Dungeon;
            hasCachedHideoutBuildingWorld = false;
            cachedHideoutBuildingKey = 0;
            cachedHideoutMapId = 0;
            cachedHideoutBuildingWorld = Vector3.zero;
            hasCachedCampWorldHint = false;
            cachedCampWorldHint = Vector3.zero;
        }

        void ClearLiveContractCache()
        {
            liveContractDirty = true;
            nextLiveContractRefresh = 0f;
            cachedContractId = string.Empty;
            cachedKillProgress = int.MinValue;
            cachedKillTarget = int.MinValue;
            cachedOutdoors = false;
            cachedAtOrigin = false;
            cachedPlayerMapX = int.MinValue;
            cachedPlayerMapY = int.MinValue;
            ClearContractMapTarget();
        }

        void ScanNearestRequiredBuilding()
        {
            hasModernBuildingTarget = false;
            if (!modernPinActive)
                return;
            if (modernRequiredBuilding == DFLocation.BuildingTypes.None && !modernRequireAnyHouse)
                return;
            if (GameManager.Instance == null || GameManager.Instance.IsPlayerInsideDungeon)
                return;
            if (GameManager.Instance.PlayerGPS == null || !GameManager.Instance.PlayerGPS.IsPlayerInTown())
                return;
            if (GameManager.Instance.PlayerEnterExit != null && GameManager.Instance.PlayerEnterExit.IsPlayerInside)
                return;
            if (GameManager.Instance.StreamingWorld == null)
                return;

            var loc = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
            var dir = GameManager.Instance.StreamingWorld.GetCurrentBuildingDirectory();
            if (loc == null || dir == null || GameManager.Instance.PlayerObject == null)
                return;

            Vector3 playerPos = GameManager.Instance.PlayerObject.transform.position;
            float bestDist = float.MaxValue;
            Vector3 best = Vector3.zero;
            bool found = false;

            if (modernRequireAnyHouse)
            {
                ScanType(dir, loc, playerPos, DFLocation.BuildingTypes.House1, ref bestDist, ref best, ref found);
                ScanType(dir, loc, playerPos, DFLocation.BuildingTypes.House2, ref bestDist, ref best, ref found);
                ScanType(dir, loc, playerPos, DFLocation.BuildingTypes.House3, ref bestDist, ref best, ref found);
                ScanType(dir, loc, playerPos, DFLocation.BuildingTypes.House4, ref bestDist, ref best, ref found);
                ScanType(dir, loc, playerPos, DFLocation.BuildingTypes.House5, ref bestDist, ref best, ref found);
                ScanType(dir, loc, playerPos, DFLocation.BuildingTypes.House6, ref bestDist, ref best, ref found);
                ScanType(dir, loc, playerPos, DFLocation.BuildingTypes.HouseForSale, ref bestDist, ref best, ref found);
            }
            else
            {
                ScanType(dir, loc, playerPos, modernRequiredBuilding, ref bestDist, ref best, ref found);
                // Soft alternates
                if (modernRequiredBuilding == DFLocation.BuildingTypes.Library)
                    ScanType(dir, loc, playerPos, DFLocation.BuildingTypes.Bookseller, ref bestDist, ref best, ref found);
                else if (modernRequiredBuilding == DFLocation.BuildingTypes.Bookseller)
                    ScanType(dir, loc, playerPos, DFLocation.BuildingTypes.Library, ref bestDist, ref best, ref found);
                else if (modernRequiredBuilding == DFLocation.BuildingTypes.WeaponSmith)
                    ScanType(dir, loc, playerPos, DFLocation.BuildingTypes.Armorer, ref bestDist, ref best, ref found);
                else if (modernRequiredBuilding == DFLocation.BuildingTypes.Armorer)
                    ScanType(dir, loc, playerPos, DFLocation.BuildingTypes.WeaponSmith, ref bestDist, ref best, ref found);
                else if (modernRequiredBuilding == DFLocation.BuildingTypes.Palace)
                    ScanType(dir, loc, playerPos, DFLocation.BuildingTypes.Bank, ref bestDist, ref best, ref found);
                else if (modernRequiredBuilding == DFLocation.BuildingTypes.Bank)
                    ScanType(dir, loc, playerPos, DFLocation.BuildingTypes.Palace, ref bestDist, ref best, ref found);
            }

            if (found)
            {
                modernBuildingWorld = best;
                hasModernBuildingTarget = true;
            }
        }

        static void ScanType(BuildingDirectory dir, DaggerfallLocation loc, Vector3 playerPos,
            DFLocation.BuildingTypes type, ref float bestDist, ref Vector3 best, ref bool found)
        {
            var buildings = dir.GetBuildingsOfType(type);
            if (buildings == null)
                return;
            for (int i = 0; i < buildings.Count; i++)
            {
                Vector3 world = GetBuildingWorldPosition(loc, buildings[i]);
                Vector3 delta = world - playerPos;
                delta.y = 0f;
                float d = delta.magnitude;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = world;
                    found = true;
                }
            }
        }

        /// <summary>
        /// Cache the tracked TownHideout building world position once per town load.
        /// Also highlights the building on ExteriorAutomap via SetSelectedBuilding.
        /// </summary>
        void ScanTrackedHideoutBuilding()
        {
            if (!modernPinActive || !string.IsNullOrEmpty(modernArcId))
                return;
            if (cachedObjectiveMet || cachedVenueKind != ContractVenueKind.TownHideout)
            {
                if (hasCachedHideoutBuildingWorld)
                {
                    hasCachedHideoutBuildingWorld = false;
                    TryClearAutomapHideoutSelection();
                }
                return;
            }
            if (GameManager.Instance == null || GameManager.Instance.IsPlayerInsideDungeon)
                return;
            if (ModernQuestStateStore.Instance == null || string.IsNullOrEmpty(modernPinTitle))
                return;

            ModernContractState match = ModernQuestStateStore.Instance.FindAcceptedContractByTitle(modernPinTitle);
            if (match == null || match.VenueKind != ContractVenueKind.TownHideout || match.TargetBuildingKey == 0)
                return;
            if (!DynamicQuestDirector.IsPlayerAtContractOrigin(match))
            {
                hasCachedHideoutBuildingWorld = false;
                TryClearAutomapHideoutSelection();
                return;
            }
            if (GameManager.Instance.PlayerEnterExit != null && GameManager.Instance.PlayerEnterExit.IsPlayerInside)
                return;
            if (GameManager.Instance.StreamingWorld == null)
                return;

            int mapId = 0;
            try { mapId = GameManager.Instance.PlayerGPS.CurrentMapID; }
            catch { return; }

            // Reuse cache when still in the same town with the same building key.
            if (hasCachedHideoutBuildingWorld
                && cachedHideoutBuildingKey == match.TargetBuildingKey
                && cachedHideoutMapId == mapId)
            {
                TrySelectAutomapHideout(match.TargetBuildingKey);
                return;
            }

            var loc = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
            var dir = GameManager.Instance.StreamingWorld.GetCurrentBuildingDirectory();
            if (loc == null || dir == null)
                return;

            BuildingSummary summary;
            if (!dir.GetBuildingSummary(match.TargetBuildingKey, out summary))
                return;

            cachedHideoutBuildingWorld = GetBuildingWorldPosition(loc, summary);
            cachedHideoutBuildingKey = match.TargetBuildingKey;
            cachedHideoutMapId = mapId;
            hasCachedHideoutBuildingWorld = true;
            TrySelectAutomapHideout(match.TargetBuildingKey);
        }

        static void TrySelectAutomapHideout(int buildingKey)
        {
            try
            {
                if (ExteriorAutomap.instance != null)
                    ExteriorAutomap.instance.SetSelectedBuilding(buildingKey);
            }
            catch { /* automap may be inactive */ }
        }

        static void TryClearAutomapHideoutSelection()
        {
            try
            {
                if (ExteriorAutomap.instance != null)
                    ExteriorAutomap.instance.SetSelectedBuilding(-1);
            }
            catch { /* automap may be inactive */ }
        }

        /// <summary>
        /// Refresh wilderness-camp world hint when the player is near / in the target pixel.
        /// Uses only GPS + arithmetic — zero MAPS.BSA.
        /// </summary>
        void RefreshCampWorldHintIfNeeded()
        {
            hasCachedCampWorldHint = false;
            if (!modernPinActive || !string.IsNullOrEmpty(modernArcId))
                return;
            if (cachedObjectiveMet || cachedVenueKind != ContractVenueKind.WildernessCamp)
                return;
            if (GameManager.Instance == null || GameManager.Instance.PlayerObject == null)
                return;
            if (GameManager.Instance.IsPlayerInside || GameManager.Instance.IsPlayerInsideDungeon)
                return;
            if (!hasCachedTargetMapPixel)
                return;

            // Prefer a precise world hint when already in / near the camp pixel.
            DFPosition playerPixel = GameManager.Instance.PlayerGPS.CurrentMapPixel;
            int dx = cachedTargetMapPixel.X - playerPixel.X;
            int dy = cachedTargetMapPixel.Y - playerPixel.Y;
            if (dx * dx + dy * dy > 4)
            {
                // Far away: TryGetWorldHintFromMapPixel is enough for compass bearing.
                return;
            }

            if (ModernQuestStateStore.Instance == null || string.IsNullOrEmpty(modernPinTitle))
                return;
            ModernContractState match = ModernQuestStateStore.Instance.FindAcceptedContractByTitle(modernPinTitle);
            if (match == null || match.VenueKind != ContractVenueKind.WildernessCamp)
                return;

            Vector3 playerPos = GameManager.Instance.PlayerObject.transform.position;
            float east = dx * MapsFile.WorldMapTerrainDim * MeshReader.GlobalScale;
            float north = -dy * MapsFile.WorldMapTerrainDim * MeshReader.GlobalScale;
            cachedCampWorldHint = playerPos + new Vector3(
                east + match.TargetWorldOffsetX, 0f, north + match.TargetWorldOffsetZ);
            hasCachedCampWorldHint = true;
        }

        public void ClearModernPin()
        {
            if (!modernPinActive)
                return;
            ResetModernPin();
            PersistTrackedPin();
        }

        void ResetModernPin()
        {
            modernPinActive = false;
            modernPinTitle = string.Empty;
            modernPinBody = string.Empty;
            modernArcId = string.Empty;
            hasModernBuildingTarget = false;
            modernRequiredBuilding = DFLocation.BuildingTypes.None;
            modernRequireAnyHouse = false;
            ClearLiveContractCache();
            if (pinnedQuestUid == 1)
                Clear();
        }

        /// <summary>
        /// Refresh the live text of the current pin. Runs after every kill, rest and objective tick, so it must
        /// never pin anything: with nothing tracked the player has chosen to track nothing.
        /// </summary>
        public void RefreshModernPin()
        {
            if (ModernQuestStateStore.Instance == null || !modernPinActive)
                return;

            if (!string.IsNullOrEmpty(modernArcId))
                RefreshLiveObjectiveText();
            else
                RefreshLiveContractText();
        }

        /// <summary>
        /// Explicit "Pin Active Story" action: keep the current pin, or track the first active story arc.
        /// </summary>
        public void PinActiveStory()
        {
            if (ModernQuestStateStore.Instance == null)
                return;
            if (modernPinActive)
            {
                RefreshModernPin();
                return;
            }

            for (int i = 0; i < ModernQuestCatalog.Arcs.Length; i++)
            {
                var arc = ModernQuestCatalog.Arcs[i];
                var state = ModernQuestStateStore.Instance.GetOrCreateArc(arc.Id);
                if (state.Completed || state.StageId == "locked" || state.StageId == "done")
                    continue;
                PinModernArc(arc.Id);
                return;
            }
        }

        public bool TryGetPinnedText(out string title, out string body)
        {
            if (modernPinActive)
            {
                title = modernPinTitle;
                body = modernPinBody;
                return true;
            }

            title = pinnedTitle;
            body = pinnedBody;
            if (pinnedQuestUid == 0)
                return false;

            Quest q = QuestMachine.Instance != null ? QuestMachine.Instance.GetQuest(pinnedQuestUid) : null;
            if (q == null || q.QuestBreak)
            {
                Clear();
                return false;
            }

            // Keep vanilla pin body current as log steps are added/removed (e.g. Lady Brisienna).
            RefreshVanillaPinnedBody(q);
            body = pinnedBody;
            title = pinnedTitle;
            return true;
        }

        /// <summary>
        /// Full message text with internal whitespace collapsed. Never truncates mid-sentence.
        /// </summary>
        static string ExtractMessageText(Message message)
        {
            if (message == null)
                return string.Empty;
            var tokens = message.GetTextTokens();
            if (tokens == null || tokens.Length == 0)
                return string.Empty;
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < tokens.Length; i++)
            {
                if (string.IsNullOrEmpty(tokens[i].text))
                    continue;
                if (sb.Length > 0)
                    sb.Append(' ');
                sb.Append(tokens[i].text);
            }
            return CollapseWhitespace(sb.ToString());
        }

        static string CollapseWhitespace(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;
            System.Text.StringBuilder sb = new System.Text.StringBuilder(text.Length);
            bool prevSpace = false;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == '\r' || ch == '\n' || ch == '\t')
                    ch = ' ';
                if (ch == ' ')
                {
                    if (prevSpace)
                        continue;
                    prevSpace = true;
                    sb.Append(' ');
                    continue;
                }
                prevSpace = false;
                sb.Append(ch);
            }
            return sb.ToString().Trim();
        }

        static string NormalizeObjectiveKey(string text)
        {
            return CollapseWhitespace(text ?? string.Empty).ToLowerInvariant();
        }

        /// <summary>
        /// Collect active log entries. With 2+ distinct entries, format as "- obj\n- obj".
        /// Single entry / rumor fallback stays a clean paragraph (no leading "- ").
        /// </summary>
        static string ExtractBestQuestSummary(Quest quest)
        {
            if (quest == null)
                return string.Empty;

            Quest.LogEntry[] logs = quest.GetLogMessages();
            if (logs != null && logs.Length > 0)
            {
                // Chronological by stepID; dedupe identical normalized strings.
                var ordered = new System.Collections.Generic.List<Quest.LogEntry>(logs.Length);
                for (int i = 0; i < logs.Length; i++)
                    ordered.Add(logs[i]);
                ordered.Sort((a, b) => a.stepID.CompareTo(b.stepID));

                var lines = new System.Collections.Generic.List<string>(ordered.Count);
                var seen = new System.Collections.Generic.HashSet<string>();
                for (int i = 0; i < ordered.Count; i++)
                {
                    Message msg = quest.GetMessage(ordered[i].messageID);
                    string text = ExtractMessageText(msg);
                    if (string.IsNullOrEmpty(text))
                        continue;
                    string key = NormalizeObjectiveKey(text);
                    if (string.IsNullOrEmpty(key) || seen.Contains(key))
                        continue;
                    seen.Add(key);
                    lines.Add(text);
                }

                if (lines.Count >= 2)
                {
                    System.Text.StringBuilder sb = new System.Text.StringBuilder();
                    for (int i = 0; i < lines.Count; i++)
                    {
                        if (i > 0)
                            sb.Append('\n');
                        sb.Append("- ");
                        sb.Append(lines[i]);
                    }
                    return sb.ToString();
                }
                if (lines.Count == 1)
                    return lines[0];
            }

            // Fall back to offer / during-quest rumor when step 0 was removed (single paragraph).
            string offer = ExtractMessageText(quest.GetMessage((int)QuestMachine.QuestMessages.QuestorOffer));
            if (!string.IsNullOrEmpty(offer))
                return offer;
            string rumors = ExtractMessageText(quest.GetMessage((int)QuestMachine.QuestMessages.RumorsDuringQuest));
            if (!string.IsNullOrEmpty(rumors))
                return rumors;
            string accept = ExtractMessageText(quest.GetMessage((int)QuestMachine.QuestMessages.AcceptQuest));
            if (!string.IsNullOrEmpty(accept))
                return accept;

            if (!string.IsNullOrEmpty(quest.DisplayName))
                return quest.DisplayName;
            return quest.QuestName ?? string.Empty;
        }

        void RefreshVanillaPinnedBody(Quest quest)
        {
            if (quest == null || modernPinActive)
                return;

            Quest.LogEntry[] logs = quest.GetLogMessages();
            int logCount = logs != null ? logs.Length : 0;
            int latestStep = int.MinValue;
            int latestMsg = int.MinValue;
            if (logs != null)
            {
                for (int i = 0; i < logs.Length; i++)
                {
                    if (logs[i].stepID >= latestStep)
                    {
                        latestStep = logs[i].stepID;
                        latestMsg = logs[i].messageID;
                    }
                }
            }

            bool dirty = pinnedQuestUid != cachedVanillaQuestUid
                || logCount != cachedVanillaLogCount
                || latestStep != cachedVanillaLatestStepId
                || latestMsg != cachedVanillaLatestMessageId
                || string.IsNullOrEmpty(pinnedBody);

            if (dirty)
            {
                cachedVanillaQuestUid = pinnedQuestUid;
                cachedVanillaLogCount = logCount;
                cachedVanillaLatestStepId = latestStep;
                cachedVanillaLatestMessageId = latestMsg;

                string next = ExtractBestQuestSummary(quest);
                if (!string.IsNullOrEmpty(next) && next != "Active objective")
                    pinnedBody = next;
            }

            if (string.IsNullOrEmpty(pinnedTitle))
            {
                pinnedTitle = quest.DisplayName;
                if (string.IsNullOrEmpty(pinnedTitle))
                    pinnedTitle = quest.QuestName;
            }
            pinnedTitle = ModernChronicleWindow.FriendlyVanillaQuestTitle(pinnedTitle);
        }

        public bool TryGetPinnedDestination(out Vector3 worldPos, out string label)
        {
            worldPos = Vector3.zero;
            label = "!";

            // Prefer modern building guidance diamond (never dungeon exits)
            if (modernPinActive && hasModernBuildingTarget
                && !GameManager.Instance.IsPlayerInsideDungeon)
            {
                worldPos = modernBuildingWorld;
                label = "*";
                return true;
            }

            if (pinnedQuestUid == 0 || string.IsNullOrEmpty(destLocationName))
                return false;

            DaggerfallWorkshop.QuestMarker marker;
            Vector3 buildingOrigin;
            if (QuestMachine.Instance != null
                && QuestMachine.Instance.GetCurrentLocationQuestMarker(out marker, out buildingOrigin)
                && buildingOrigin.sqrMagnitude > 0.01f)
            {
                worldPos = buildingOrigin;
                label = "!";
                return true;
            }

            if (GameManager.Instance.PlayerGPS != null
                && GameManager.Instance.PlayerGPS.HasCurrentLocation
                && GameManager.Instance.PlayerGPS.CurrentLocation.Name == destLocationName)
            {
                worldPos = GameManager.Instance.PlayerObject.transform.position + GameManager.Instance.MainCamera.transform.forward * 20f;
                label = "!";
                return true;
            }

            label = ">";
            return false;
        }

        public bool TryGetModernBuildingGuidance(out Vector3 worldPos, out string label)
        {
            worldPos = modernBuildingWorld;
            label = "*";
            return modernPinActive && hasModernBuildingTarget && !GameManager.Instance.IsPlayerInsideDungeon;
        }

        /// <summary>
        /// Cheap outdoor-marker presence check for HUD layout (no allocations, no MAPS.BSA).
        /// Active while guiding to the target dungeon, or back to origin town after the kill goal.
        /// Clears once the player is already at the origin town ready to turn in.
        /// </summary>
        public bool HasActiveOutdoorContractMarker
        {
            get
            {
                if (!modernPinActive || !hasContractMapTarget || !hasCachedTargetMapPixel)
                    return false;
                if (string.IsNullOrEmpty(contractTargetLocationName))
                    return false;
                if (GameManager.Instance == null)
                    return false;
                if (GameManager.Instance.IsPlayerInside || GameManager.Instance.IsPlayerInsideDungeon)
                    return false;
                if (hasModernBuildingTarget)
                    return false;
                if (TownWaypointStore.Instance != null && TownWaypointStore.Instance.HasWaypoint)
                    return false;
                // At origin with objective met: no outdoor pin -- turn in via Journal / Board.
                if (cachedObjectiveMet && cachedAtOrigin)
                    return false;
                return true;
            }
        }

        /// <summary>Cached objective-met / at-origin flags for Travel Map session cache (zero alloc).</summary>
        public bool TryGetCachedContractTurnInState(out bool objectiveMet, out bool atOrigin)
        {
            objectiveMet = cachedObjectiveMet;
            atOrigin = cachedAtOrigin;
            return modernPinActive && string.IsNullOrEmpty(modernArcId);
        }

        /// <summary>
        /// Cached target map pixel for the tracked contract (Travel Map session cache).
        /// Valid when <paramref name="mapPixel"/> was resolved for the current pin.
        /// </summary>
        public bool TryGetCachedContractTargetMapPixel(out DFPosition mapPixel, out string locationName, out int regionIndex)
        {
            mapPixel = cachedTargetMapPixel;
            locationName = contractTargetLocationName;
            regionIndex = contractTargetRegionIndex;
            return modernPinActive && hasContractMapTarget && hasCachedTargetMapPixel
                && !string.IsNullOrEmpty(contractTargetLocationName);
        }

        /// <summary>
        /// Outdoor gold quest/contract marker toward venue target.
        /// TownHideout in origin town: points at the cached building world position.
        /// WildernessCamp: points at camp world hint when nearby, else map-pixel bearing.
        /// Zero-allocation hot path: uses session caches only (no MAPS.BSA / list allocs).
        /// </summary>
        public bool TryGetContractMapBearing(out Vector3 worldPos, out string label)
        {
            worldPos = Vector3.zero;
            label = string.Empty;

            if (GameManager.Instance == null
                || GameManager.Instance.IsPlayerInside
                || GameManager.Instance.IsPlayerInsideDungeon)
                return false;

            // Town hideout in origin town: point at the cached building world position.
            if (modernPinActive
                && !cachedObjectiveMet
                && cachedVenueKind == ContractVenueKind.TownHideout
                && hasCachedHideoutBuildingWorld
                && cachedAtOrigin)
            {
                worldPos = cachedHideoutBuildingWorld;
                label = cachedBearingLabel;
                return true;
            }

            if (!HasActiveOutdoorContractMarker)
                return false;

            if (cachedVenueKind == ContractVenueKind.WildernessCamp && hasCachedCampWorldHint)
            {
                worldPos = cachedCampWorldHint;
                label = cachedBearingLabel;
                return true;
            }

            if (!DynamicQuestDirector.TryGetWorldHintFromMapPixel(cachedTargetMapPixel, out worldPos))
                return false;

            label = cachedBearingLabel;
            return true;
        }

        /// <summary>True when a tracked TownHideout building should be highlighted on the Town Map.</summary>
        public bool TryGetTrackedHideoutBuildingKey(out int buildingKey)
        {
            buildingKey = cachedHideoutBuildingKey;
            return modernPinActive
                && !cachedObjectiveMet
                && cachedVenueKind == ContractVenueKind.TownHideout
                && hasCachedHideoutBuildingWorld
                && cachedHideoutBuildingKey != 0;
        }

        public void ShowOnMap()
        {
            if (string.IsNullOrEmpty(destLocationName) && !hasContractMapTarget)
            {
                DaggerfallUI.AddHUDText("No destination to show on map.");
                return;
            }

            // Outdoor Quest Set-Piece / wilderness camp: center Travel Map on the map pixel.
            if (hasContractMapTarget
                && hasCachedTargetMapPixel
                && cachedVenueKind == ContractVenueKind.WildernessCamp
                && !string.IsNullOrEmpty(modernArcId))
            {
                string regionName = contractTargetRegionName;
                if (string.IsNullOrEmpty(regionName)
                    && GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                    regionName = GameManager.Instance.PlayerGPS.CurrentRegionName;
                int regionIndex = contractTargetRegionIndex;
                if (regionIndex < 0
                    && GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                    regionIndex = GameManager.Instance.PlayerGPS.CurrentRegionIndex;

                if (DaggerfallUI.Instance != null && DaggerfallUI.Instance.DfTravelMapWindow != null)
                {
                    DaggerfallUI.Instance.DfTravelMapWindow.GotoMapPixel(
                        regionIndex,
                        regionName,
                        cachedTargetMapPixel,
                        contractTargetLocationName,
                        true);
                }
                DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiOpenTravelMapWindow);
                DaggerfallUI.AddHUDText(string.Format("Find: {0}", contractTargetLocationName));
                return;
            }

            string locName = hasContractMapTarget ? contractTargetLocationName : destLocationName;
            string regionName2 = hasContractMapTarget ? contractTargetRegionName : destRegionName;
            int regionIndex2 = hasContractMapTarget ? contractTargetRegionIndex : -1;
            int mapId = hasContractMapTarget ? contractTargetMapId : 0;

            OpenTravelMapFocused(regionIndex2, regionName2, mapId, locName);
        }


        /// <summary>
        /// Pop Contract Board / Chronicle while they are on top of the UI stack so Travel Map
        /// → loading never flashes those windows underneath (Nick playtest 1.0.153).
        /// Safe to call before opening Travel Map and after TravelPopUp closes travel windows.
        /// </summary>
        public static void DismissModernQuestUiWindows()
        {
            IUserInterfaceManager ui = DaggerfallUI.UIManager;
            if (ui == null)
                return;

            int guard = 0;
            while (guard++ < 16)
            {
                IUserInterfaceWindow top = ui.TopWindow;
                if (top is ModernContractBoardWindow || top is ModernChronicleWindow)
                    ui.PopWindow();
                else
                    break;
            }
        }

        /// <summary>Open Travel Map focused on a contract target site (region + location find).</summary>
        public static void OpenTravelMapFocused(int regionIndex, string regionName, int mapId, string locationName)
        {
            OpenTravelMapFocused(regionIndex, regionName, mapId, locationName, null);
        }

        /// <summary>Open Travel Map focused on a location, optionally selecting a quest row by title.</summary>
        public static void OpenTravelMapFocused(int regionIndex, string regionName, int mapId, string locationName, string questTitle)
        {
            if (string.IsNullOrEmpty(locationName))
            {
                DaggerfallUI.AddHUDText("No destination to show on map.");
                return;
            }

            DismissModernQuestUiWindows();
            ModernWorldMapSidebar.RequestFocusQuest(questTitle, locationName, mapId);

            if (DaggerfallUI.Instance != null && DaggerfallUI.Instance.DfTravelMapWindow != null)
            {
                // browseOnly: center + highlight — never auto-trigger fast travel when flash ends.
                DaggerfallUI.Instance.DfTravelMapWindow.GotoLocation(
                    regionIndex, regionName ?? string.Empty, mapId, locationName, true);
            }

            DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiOpenTravelMapWindow);
            DaggerfallUI.AddHUDText(string.Format("Find: {0}", locationName));
        }

        /// <summary>Open Travel Map focused on an accepted/posted contract target.</summary>
        public static void ShowContractOnTravelMap(ModernContractState contract)
        {
            if (contract == null)
            {
                DaggerfallUI.AddHUDText("No destination to show on map.");
                return;
            }

            // In-town hideout: open the Town Map with the house pinned.
            if (contract.VenueKind == ContractVenueKind.TownHideout
                && DynamicQuestDirector.IsPlayerAtContractOrigin(contract))
            {
                ShowHideoutOnTownMap(contract);
                return;
            }

            // Wilderness camp: open Travel Map centered on the camp map pixel.
            if (contract.VenueKind == ContractVenueKind.WildernessCamp
                && contract.TargetMapPixelX >= 0 && contract.TargetMapPixelY >= 0)
            {
                string regionName = contract.OriginRegion;
                if (string.IsNullOrEmpty(regionName)
                    && GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                    regionName = GameManager.Instance.PlayerGPS.CurrentRegionName;

                DismissModernQuestUiWindows();
                string campName = !string.IsNullOrEmpty(contract.TargetLocationName)
                    ? contract.TargetLocationName
                    : "Open Camp";
                ModernWorldMapSidebar.RequestFocusQuest(
                    contract.Title,
                    campName,
                    MapsFile.GetMapPixelID(contract.TargetMapPixelX, contract.TargetMapPixelY),
                    isCamp: true,
                    mapPixelX: contract.TargetMapPixelX,
                    mapPixelY: contract.TargetMapPixelY);

                if (DaggerfallUI.Instance != null && DaggerfallUI.Instance.DfTravelMapWindow != null)
                {
                    // browseOnly: center + highlight — never auto-trigger fast travel.
                    DaggerfallUI.Instance.DfTravelMapWindow.GotoMapPixel(
                        contract.TargetRegionIndex,
                        regionName,
                        new DFPosition(contract.TargetMapPixelX, contract.TargetMapPixelY),
                        "Contract Camp: " + (contract.Title ?? "Contract"),
                        true);
                }
                DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiOpenTravelMapWindow);
                DaggerfallUI.AddHUDText("Find: " + (contract.TargetLocationName ?? "Open Camp"));
                return;
            }

            if (string.IsNullOrEmpty(contract.TargetLocationName)
                && contract.VenueKind != ContractVenueKind.TownHideout)
            {
                DaggerfallUI.AddHUDText("No destination to show on map.");
                return;
            }

            // Ensure the site is discovered so Travel Map Find can select it.
            if (DynamicQuestDirector.Instance != null)
                DynamicQuestDirector.Instance.EnsureContractTargetAndDiscover(contract);

            // Hideout while away from town: focus Travel Map on the origin town.
            if (contract.VenueKind == ContractVenueKind.TownHideout)
            {
                string regionName = contract.OriginRegion;
                if (string.IsNullOrEmpty(regionName)
                    && GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                    regionName = GameManager.Instance.PlayerGPS.CurrentRegionName;
                OpenTravelMapFocused(-1, regionName, contract.OriginMapId, contract.OriginTown, contract.Title);
                return;
            }

            string dungeonRegion = contract.OriginRegion;
            if (string.IsNullOrEmpty(dungeonRegion)
                && GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                dungeonRegion = GameManager.Instance.PlayerGPS.CurrentRegionName;

            OpenTravelMapFocused(
                contract.TargetRegionIndex,
                dungeonRegion,
                contract.TargetMapId,
                contract.TargetLocationName,
                contract.Title);
        }

        /// <summary>Open ExteriorAutomap (Town Map) with the hideout building selected.</summary>
        public static void ShowHideoutOnTownMap(ModernContractState contract)
        {
            if (contract == null || contract.TargetBuildingKey == 0)
            {
                DaggerfallUI.AddHUDText("No hideout marked on the Town Map.");
                return;
            }

            try
            {
                ExteriorAutomap.EnsureExteriorAutomapActive();
                if (ExteriorAutomap.instance != null)
                    ExteriorAutomap.instance.SetSelectedBuilding(contract.TargetBuildingKey);
            }
            catch { /* automap bootstrap may fail mid-transition */ }

            DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiOpenAutomap);
            string name = !string.IsNullOrEmpty(contract.TargetBuildingName)
                ? contract.TargetBuildingName
                : "Hideout";
            DaggerfallUI.AddHUDText("Raid: " + name);
        }
    }
}
