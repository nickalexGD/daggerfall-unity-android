// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Stores the currently pinned / tracked quest for HUD + compass.
    /// Modern Chronicle pins expose live objective text and nearest building bearings.
    /// </summary>
    public class QuestPinStore : MonoBehaviour
    {
        public static QuestPinStore Instance { get; private set; }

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

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        void Update()
        {
            if (!modernPinActive || ModernQuestStateStore.Instance == null)
                return;

            // Keep body text live as objectives progress (arcs and contracts).
            if (!string.IsNullOrEmpty(modernArcId))
                RefreshLiveObjectiveText();
            else
                RefreshLiveContractText();

            if (Time.unscaledTime < nextBuildingScan)
                return;
            nextBuildingScan = Time.unscaledTime + 1.25f;
            ScanNearestRequiredBuilding();
        }

        public bool HasPinnedQuest
        {
            get { return pinnedQuestUid != 0; }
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
            ClearContractMapTarget();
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
            ClearContractMapTarget();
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
            ClearContractMapTarget();
            // Infer arc id from active arcs if title matches
            ResolveModernArcFromTitle(title);
            RefreshLiveObjectiveText();
            // Contract pins resolve destination after arc resolve fails.
            if (string.IsNullOrEmpty(modernArcId))
                RefreshLiveContractText();
            ScanNearestRequiredBuilding();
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
            }
            else
            {
                modernRequiredBuilding = DFLocation.BuildingTypes.None;
                modernRequireAnyHouse = false;
            }
        }

        /// <summary>
        /// Refresh a tracked Contract Board pin with live kill progress / turn-in text.
        /// Matches by title against active contracts (accepted preferred; posted still trackable).
        /// </summary>
        void RefreshLiveContractText()
        {
            if (!modernPinActive || !string.IsNullOrEmpty(modernArcId))
                return;
            if (ModernQuestStateStore.Instance == null || string.IsNullOrEmpty(modernPinTitle))
                return;

            ModernContractState match = FindActiveContractByTitle(modernPinTitle);
            if (match == null)
            {
                // Contract turned in or abandoned — drop the pin.
                ClearModernPin();
                return;
            }

            modernPinTitle = match.Title ?? modernPinTitle;
            modernPinBody = DynamicQuestDirector.FormatContractLivePin(match);
            pinnedTitle = modernPinTitle;
            pinnedBody = modernPinBody;

            // Point Travel Map / compass destination at the assigned dungeon when known.
            if (!string.IsNullOrEmpty(match.TargetLocationName))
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
            }
            else
            {
                ClearContractMapTarget();
            }
        }

        void ClearContractMapTarget()
        {
            contractTargetLocationName = string.Empty;
            contractTargetRegionName = string.Empty;
            contractTargetRegionIndex = -1;
            contractTargetMapId = 0;
            hasContractMapTarget = false;
        }

        static ModernContractState FindActiveContractByTitle(string title)
        {
            if (ModernQuestStateStore.Instance == null || string.IsNullOrEmpty(title))
                return null;

            // Prefer accepted contracts (live kill progress).
            var accepted = ModernQuestStateStore.Instance.GetAcceptedContracts();
            if (accepted != null)
            {
                for (int i = 0; i < accepted.Count; i++)
                {
                    ModernContractState c = accepted[i];
                    if (c != null && !c.Completed
                        && string.Equals(c.Title, title, System.StringComparison.Ordinal))
                        return c;
                }
            }

            // Allow tracking a posted (not-yet-accepted) board notice.
            var active = ModernQuestStateStore.Instance.GetActiveContracts();
            if (active != null)
            {
                for (int i = 0; i < active.Count; i++)
                {
                    ModernContractState c = active[i];
                    if (c != null && !c.Completed
                        && string.Equals(c.Title, title, System.StringComparison.Ordinal))
                        return c;
                }
            }

            return null;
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
                Vector3 world = loc.transform.TransformPoint(buildings[i].Position);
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

        public void ClearModernPin()
        {
            if (!modernPinActive)
                return;
            modernPinActive = false;
            modernPinTitle = string.Empty;
            modernPinBody = string.Empty;
            modernArcId = string.Empty;
            hasModernBuildingTarget = false;
            modernRequiredBuilding = DFLocation.BuildingTypes.None;
            modernRequireAnyHouse = false;
            ClearContractMapTarget();
            if (pinnedQuestUid == 1)
                Clear();
        }

        public void RefreshModernPin()
        {
            if (ModernQuestStateStore.Instance == null)
                return;

            // Preserve an explicit pin and refresh its live text (never clobber a tracked contract
            // just because an arc is also active, or wipe progress after a kill).
            if (modernPinActive)
            {
                if (!string.IsNullOrEmpty(modernArcId))
                    RefreshLiveObjectiveText();
                else
                    RefreshLiveContractText();
                return;
            }

            // Nothing pinned yet — auto-pin the first active Living Iliac Bay arc.
            for (int i = 0; i < ModernQuestCatalog.Arcs.Length; i++)
            {
                var arc = ModernQuestCatalog.Arcs[i];
                var state = ModernQuestStateStore.Instance.GetOrCreateArc(arc.Id);
                if (state.Completed || state.StageId == "locked" || state.StageId == "done")
                    continue;
                modernArcId = arc.Id;
                PinModernObjective(
                    arc.Title,
                    DynamicQuestDirector.FormatLivePin(arc.Id, state, arc));
                return;
            }

            // Contracts pin only when the player explicitly tracks them (Track on board / journal).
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

        static string ExtractMessageText(Message message)
        {
            if (message == null)
                return string.Empty;
            var tokens = message.GetTextTokens();
            if (tokens == null || tokens.Length == 0)
                return string.Empty;
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < tokens.Length && i < 8; i++)
            {
                if (!string.IsNullOrEmpty(tokens[i].text))
                {
                    if (sb.Length > 0) sb.Append(' ');
                    sb.Append(tokens[i].text);
                }
            }
            return sb.ToString().Trim();
        }

        static string ExtractBestQuestSummary(Quest quest)
        {
            if (quest == null)
                return string.Empty;

            // Prefer any remaining non-empty log entry (newest first).
            Quest.LogEntry[] logs = quest.GetLogMessages();
            if (logs != null && logs.Length > 0)
            {
                for (int i = logs.Length - 1; i >= 0; i--)
                {
                    Message msg = quest.GetMessage(logs[i].messageID);
                    string text = ExtractMessageText(msg);
                    if (!string.IsNullOrEmpty(text))
                        return text;
                }
            }

            // Fall back to offer / during-quest rumor when step 0 was removed.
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

            string next = ExtractBestQuestSummary(quest);
            if (!string.IsNullOrEmpty(next) && next != "Active objective")
                pinnedBody = next;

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
        /// Outdoor gold quest/contract marker toward TargetLocationName map bearing.
        /// Suppressed when a closer town building waypoint is active, or when inside.
        /// </summary>
        public bool TryGetContractMapBearing(out Vector3 worldPos, out string label)
        {
            worldPos = Vector3.zero;
            label = string.Empty;

            if (!modernPinActive || !hasContractMapTarget
                || string.IsNullOrEmpty(contractTargetLocationName))
                return false;
            if (GameManager.Instance == null)
                return false;
            if (GameManager.Instance.IsPlayerInside || GameManager.Instance.IsPlayerInsideDungeon)
                return false;
            // Prefer closer in-town building guidance when available.
            if (hasModernBuildingTarget)
                return false;
            if (TownWaypointStore.Instance != null && TownWaypointStore.Instance.HasWaypoint)
                return false;

            ModernContractState match = FindActiveContractByTitle(modernPinTitle);
            if (match == null || string.IsNullOrEmpty(match.TargetLocationName))
                return false;
            if (DynamicQuestDirector.IsContractObjectiveMet(match))
                return false;

            if (!DynamicQuestDirector.TryGetContractTargetWorldHint(match, out worldPos))
                return false;

            string bearing = DynamicQuestDirector.FormatContractBearingFromPlayer(match);
            string travel = DynamicQuestDirector.FormatContractTravelTimeFromPlayer(match);
            if (!string.IsNullOrEmpty(bearing) && !string.IsNullOrEmpty(travel))
                label = match.TargetLocationName + " (" + bearing + ", " + travel + ")";
            else if (!string.IsNullOrEmpty(bearing))
                label = match.TargetLocationName + " (" + bearing + ")";
            else if (!string.IsNullOrEmpty(travel))
                label = match.TargetLocationName + " (" + travel + ")";
            else
                label = match.TargetLocationName;
            return true;
        }

        public void ShowOnMap()
        {
            if (string.IsNullOrEmpty(destLocationName) && !hasContractMapTarget)
            {
                DaggerfallUI.AddHUDText("No destination to show on map.");
                return;
            }

            string locName = hasContractMapTarget ? contractTargetLocationName : destLocationName;
            string regionName = hasContractMapTarget ? contractTargetRegionName : destRegionName;
            int regionIndex = hasContractMapTarget ? contractTargetRegionIndex : -1;
            int mapId = hasContractMapTarget ? contractTargetMapId : 0;

            OpenTravelMapFocused(regionIndex, regionName, mapId, locName);
        }

        /// <summary>Open Travel Map focused on a contract target site (region + location find).</summary>
        public static void OpenTravelMapFocused(int regionIndex, string regionName, int mapId, string locationName)
        {
            if (string.IsNullOrEmpty(locationName))
            {
                DaggerfallUI.AddHUDText("No destination to show on map.");
                return;
            }

            if (DaggerfallUI.Instance != null && DaggerfallUI.Instance.DfTravelMapWindow != null)
            {
                DaggerfallUI.Instance.DfTravelMapWindow.GotoLocation(
                    regionIndex, regionName ?? string.Empty, mapId, locationName);
            }

            DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiOpenTravelMapWindow);
            DaggerfallUI.AddHUDText(string.Format("Find: {0}", locationName));
        }

        /// <summary>Open Travel Map focused on an accepted/posted contract target.</summary>
        public static void ShowContractOnTravelMap(ModernContractState contract)
        {
            if (contract == null || string.IsNullOrEmpty(contract.TargetLocationName))
            {
                DaggerfallUI.AddHUDText("No destination to show on map.");
                return;
            }

            // Ensure the site is discovered so Travel Map Find can select it.
            if (DynamicQuestDirector.Instance != null)
                DynamicQuestDirector.Instance.EnsureContractTargetAndDiscover(contract);

            string regionName = contract.OriginRegion;
            if (string.IsNullOrEmpty(regionName)
                && GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                regionName = GameManager.Instance.PlayerGPS.CurrentRegionName;

            OpenTravelMapFocused(
                contract.TargetRegionIndex,
                regionName,
                contract.TargetMapId,
                contract.TargetLocationName);
        }
    }
}
