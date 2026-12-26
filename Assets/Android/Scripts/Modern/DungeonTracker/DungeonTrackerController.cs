// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Utility;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Hooks dungeon enter/exit, boss death, and quest success into DungeonTrackerStore.
    /// Self-bootstrapped; never depends on Modern Bestiary at compile time.
    /// </summary>
    public class DungeonTrackerController : MonoBehaviour
    {
        public static DungeonTrackerController Instance { get; private set; }

        const float LowHpRetreatThreshold = 0.35f;

        const float BannerProximityPollInterval = 0.25f;

        /// <summary>Show banner when within this distance of the exterior dungeon entrance.</summary>
        const float BannerShowDistanceMeters = 18f;

        /// <summary>Hide / re-arm once beyond this distance (hysteresis above show radius).</summary>
        const float BannerHideDistanceMeters = 22f;

        /// <summary>Auto-fade the outdoor entrance banner after this many seconds.</summary>
        const float BannerAutoHideSeconds = 6f;

        // Active dungeon run identity (cached — exit args do not carry DaggerfallDungeon)
        bool inDungeonRun;
        int runRegionIndex = -1;
        string runRegionName = string.Empty;
        string runLocationName = string.Empty;
        int runMapId;
        bool runCleared;
        int runBlockingEnemyId = -1;
        string runBlockingEnemyName = string.Empty;
        /// <summary>True if the visit's immune/blocking foe was killed — never re-mark as blocked by it.</summary>
        bool runBlockingResolvedThisVisit;
        DaggerfallEntityBehaviour trackedBoss;
        int lastSeenImmunePrefs = -1;
        float nextBannerProximityCheck;
        /// <summary>UnscaledTime when the current outdoor banner session should fade out.</summary>
        float bannerAutoHideAt;
        /// <summary>True after a banner session has auto-faded; re-arm only after leaving &gt;22 m.</summary>
        bool bannerSessionSpent;

        // Cached exterior dungeon-entrance anchor for tight proximity (not whole location rect)
        int cachedDoorRegionIndex = -1;
        string cachedDoorLocationName = string.Empty;
        Vector3 cachedDoorWorldPos;
        bool hasCachedDoorPos;
        bool bannerProximityLatched;
        // Exit-position fallback (kept across door-cache invalidation for the same location)
        int fallbackRegionIndex = -1;
        string fallbackLocationName = string.Empty;
        Vector3 fallbackExitAnchor;
        bool hasFallbackExitAnchor;
        // Cache StaticDoors hierarchy walk per location GameObject instance.
        // Only lock the cache once a DoorTypes.DungeonEntrance is present — StreamingWorld
        // can yield mid-build with other static doors but not the entrance yet.
        GameObject cachedDoorsLocationObject;
        DaggerfallStaticDoors[] cachedStaticDoors;
        bool cachedStaticDoorsHasEntrance;

        void Awake()
        {
            Instance = this;
        }

        void OnEnable()
        {
            PlayerEnterExit.OnTransitionDungeonInterior += OnEnterDungeon;
            PlayerEnterExit.OnTransitionDungeonExterior += OnLeaveDungeonExterior;
            PlayerEnterExit.OnTransitionExterior += OnLeaveAnyExterior;
            // Match DungeonBossChamberController: some leave paths only raise interior/exterior
            PlayerEnterExit.OnTransitionInterior += OnLeaveAnyExterior;
            QuestMachine.OnQuestEnded += OnQuestEnded;
            EnemyDeath.OnEnemyDeath += OnEnemyDeath;
            PlayerGPS.OnEnterLocationRect += OnEnterLocationRect;
            PlayerGPS.OnExitLocationRect += OnExitLocationRect;
        }

        void OnDisable()
        {
            PlayerEnterExit.OnTransitionDungeonInterior -= OnEnterDungeon;
            PlayerEnterExit.OnTransitionDungeonExterior -= OnLeaveDungeonExterior;
            PlayerEnterExit.OnTransitionExterior -= OnLeaveAnyExterior;
            PlayerEnterExit.OnTransitionInterior -= OnLeaveAnyExterior;
            QuestMachine.OnQuestEnded -= OnQuestEnded;
            EnemyDeath.OnEnemyDeath -= OnEnemyDeath;
            PlayerGPS.OnEnterLocationRect -= OnEnterLocationRect;
            PlayerGPS.OnExitLocationRect -= OnExitLocationRect;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        void Update()
        {
            if (GameManager.Instance == null || !GameManager.Instance.IsPlayingGame())
            {
                if (Time.unscaledTime >= nextBannerProximityCheck)
                {
                    nextBannerProximityCheck = Time.unscaledTime + BannerProximityPollInterval;
                    ClearBanner();
                }
                return;
            }

            // Lightweight proximity poll: keep banner visible at tracked dungeon exteriors
            if (Time.unscaledTime >= nextBannerProximityCheck)
            {
                nextBannerProximityCheck = Time.unscaledTime + BannerProximityPollInterval;
                RefreshBannerProximity();
            }

            if (!inDungeonRun || runCleared)
                return;

            // Watch Bestiary immune bounce (PlayerPrefs) — scoped to this visit only.
            // Never re-arm a blocker the player already killed during this run.
            if (!runBlockingResolvedThisVisit)
            {
                int immune = DungeonTrackerStore.GetLastImmuneEnemyId();
                if (immune >= 0 && immune != lastSeenImmunePrefs)
                {
                    lastSeenImmunePrefs = immune;
                    runBlockingEnemyId = immune;
                    runBlockingEnemyName = DungeonTrackerStore.ResolveEnemyName(immune);
                }
            }

            // Track boss chamber guardian while nearby
            TryTrackBoss();
        }

        /// <summary>
        /// Outdoor proximity: show the entrance banner for <see cref="BannerAutoHideSeconds"/>
        /// when the player approaches (or exits) a tracked dungeon, then fade out.
        /// Re-arms only after leaving &gt;22 m or entering/exiting the dungeon again.
        /// </summary>
        void RefreshBannerProximity()
        {
            if (DungeonEntranceScrollBanner.Instance == null)
                return;

            try
            {
                var pee = GameManager.Instance != null ? GameManager.Instance.PlayerEnterExit : null;
                var gps = GameManager.Instance != null ? GameManager.Instance.PlayerGPS : null;
                if (pee == null || gps == null)
                {
                    ClearBanner();
                    return;
                }

                // Hide while inside any interior (dungeon/building)
                if (pee.IsPlayerInside)
                {
                    ClearBanner();
                    return;
                }

                if (!gps.IsPlayerInLocationRect || !gps.HasCurrentLocation)
                {
                    InvalidateDoorCache();
                    ReArmBannerSession();
                    ClearBanner();
                    return;
                }

                DFLocation loc = gps.CurrentLocation;
                if (!loc.Loaded || !loc.HasDungeon)
                {
                    InvalidateDoorCache();
                    ReArmBannerSession();
                    ClearBanner();
                    return;
                }

                DungeonTrackEntry entry = DungeonTrackerStore.Get(loc.RegionIndex, loc.Name);
                if (entry == null)
                    entry = DungeonTrackerStore.GetByMapId(loc.MapTableData.MapId);
                if (entry == null)
                {
                    ClearBanner();
                    return;
                }

                Vector3 anchor;
                if (!TryGetBannerAnchor(loc, out anchor))
                {
                    // No door and no exit fallback yet — keep hidden rather than whole-rect show
                    ClearBanner();
                    return;
                }

                Transform playerTransform = GameManager.Instance.PlayerObject != null
                    ? GameManager.Instance.PlayerObject.transform
                    : null;
                if (playerTransform == null)
                {
                    ClearBanner();
                    return;
                }

                float distance = Vector3.Distance(playerTransform.position, anchor);

                // Left the hysteresis radius → re-arm for a future approach
                if (distance > BannerHideDistanceMeters)
                {
                    bannerProximityLatched = false;
                    ReArmBannerSession();
                    ClearBannerKeepRearm();
                    return;
                }

                // Still inside radius but this approach session already auto-faded
                if (bannerSessionSpent)
                {
                    if (DungeonEntranceScrollBanner.Instance.IsVisible)
                        DungeonEntranceScrollBanner.Instance.SetActiveEntry(null);
                    return;
                }

                // Not yet latched — only trigger a new show when entering the show radius
                if (!bannerProximityLatched)
                {
                    if (distance > BannerShowDistanceMeters)
                    {
                        ClearBannerKeepRearm();
                        return;
                    }

                    bannerProximityLatched = true;
                    bannerAutoHideAt = Time.unscaledTime + BannerAutoHideSeconds;
                    bannerSessionSpent = false;
                }

                // Auto-fade after 6 seconds while still near the entrance
                if (Time.unscaledTime >= bannerAutoHideAt)
                {
                    bannerSessionSpent = true;
                    DungeonEntranceScrollBanner.Instance.SetActiveEntry(null);
                    return;
                }

                DungeonEntranceScrollBanner.Instance.SetActiveEntry(entry);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("DungeonTrackerController RefreshBannerProximity: " + ex.Message);
                ClearBanner();
            }
        }

        void ReArmBannerSession()
        {
            bannerSessionSpent = false;
            bannerAutoHideAt = 0f;
        }

        /// <summary>Hide banner without spending / re-arming the approach session.</summary>
        void ClearBannerKeepRearm()
        {
            if (DungeonEntranceScrollBanner.Instance != null)
                DungeonEntranceScrollBanner.Instance.SetActiveEntry(null);
        }

        /// <summary>
        /// Resolves the exterior dungeon entrance world position for the current location,
        /// caching by (regionIndex, locationName). Falls back to the last dungeon-exit
        /// player position when no DoorTypes.DungeonEntrance static door is found.
        /// </summary>
        bool TryGetBannerAnchor(DFLocation loc, out Vector3 anchor)
        {
            anchor = Vector3.zero;
            int regionIndex = loc.RegionIndex;
            string locationName = loc.Name ?? string.Empty;

            bool cacheMatches = hasCachedDoorPos
                && cachedDoorRegionIndex == regionIndex
                && string.Equals(cachedDoorLocationName, locationName, StringComparison.Ordinal);

            if (cacheMatches)
            {
                anchor = cachedDoorWorldPos;
                return true;
            }

            // Cache miss / stale — try to resolve the lowest ground-level dungeon entrance
            Vector3 doorPos;
            if (TryFindDungeonEntranceDoor(out doorPos))
            {
                cachedDoorRegionIndex = regionIndex;
                cachedDoorLocationName = locationName;
                cachedDoorWorldPos = doorPos;
                hasCachedDoorPos = true;
                anchor = doorPos;
                return true;
            }

            // Rare layouts with no DungeonEntrance door: use exit/entry fallback for this location
            if (hasFallbackExitAnchor
                && fallbackRegionIndex == regionIndex
                && string.Equals(fallbackLocationName, locationName, StringComparison.Ordinal))
            {
                cachedDoorRegionIndex = regionIndex;
                cachedDoorLocationName = locationName;
                cachedDoorWorldPos = fallbackExitAnchor;
                hasCachedDoorPos = true;
                anchor = fallbackExitAnchor;
                return true;
            }

            // Keep trying next poll (doors may stream in); do not latch a bad whole-rect show
            return false;
        }

        /// <summary>
        /// Lowest ground-level DoorTypes.DungeonEntrance — same heuristic as StreamingWorld /
        /// TownRegionalDressing. Uses CurrentPlayerLocationObject; no FindObjectsOfType per tick.
        /// Caches DaggerfallStaticDoors[] per location GameObject so 0.25s poll misses never
        /// re-walk the hierarchy.
        /// </summary>
        bool TryFindDungeonEntranceDoor(out Vector3 worldPos)
        {
            worldPos = Vector3.zero;
            try
            {
                StreamingWorld sw = GameManager.Instance != null ? GameManager.Instance.StreamingWorld : null;
                DaggerfallLocation dfLoc = sw != null ? sw.CurrentPlayerLocationObject : null;
                if (dfLoc == null)
                    return false;

                DaggerfallStaticDoors[] doors = GetCachedStaticDoors(dfLoc);
                if (doors == null || doors.Length == 0)
                    return false;

                int foundIndex = -1;
                float lowestHeight = float.MaxValue;
                DaggerfallStaticDoors foundCollection = null;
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

                if (foundCollection == null || foundIndex < 0)
                    return false;

                worldPos = foundCollection.GetDoorPosition(foundIndex);
                return true;
            }
            catch
            {
                return false;
            }
        }

        DaggerfallStaticDoors[] GetCachedStaticDoors(DaggerfallLocation dfLoc)
        {
            if (dfLoc == null)
                return null;

            GameObject go = dfLoc.gameObject;
            // Only reuse a cache that already contains a DungeonEntrance. A non-empty partial
            // list from mid-stream location builds must be re-queried until the entrance appears.
            if (cachedDoorsLocationObject == go
                && cachedStaticDoors != null
                && cachedStaticDoorsHasEntrance)
                return cachedStaticDoors;

            DaggerfallStaticDoors[] doors = dfLoc.StaticDoorCollections;
            if (doors == null || doors.Length == 0)
                doors = dfLoc.GetComponentsInChildren<DaggerfallStaticDoors>(true);

            cachedDoorsLocationObject = go;
            cachedStaticDoors = doors;
            cachedStaticDoorsHasEntrance = ContainsDungeonEntrance(doors);
            return cachedStaticDoors;
        }

        static bool ContainsDungeonEntrance(DaggerfallStaticDoors[] doors)
        {
            if (doors == null || doors.Length == 0)
                return false;

            for (int s = 0; s < doors.Length; s++)
            {
                DaggerfallStaticDoors collection = doors[s];
                if (collection == null || collection.Doors == null)
                    continue;
                for (int i = 0; i < collection.Doors.Length; i++)
                {
                    if (collection.Doors[i].doorType == DoorTypes.DungeonEntrance)
                        return true;
                }
            }
            return false;
        }

        void InvalidateDoorCache()
        {
            hasCachedDoorPos = false;
            cachedDoorRegionIndex = -1;
            cachedDoorLocationName = string.Empty;
            bannerProximityLatched = false;
            cachedDoorsLocationObject = null;
            cachedStaticDoors = null;
            cachedStaticDoorsHasEntrance = false;
        }

        void ClearBanner()
        {
            bannerProximityLatched = false;
            if (DungeonEntranceScrollBanner.Instance != null)
                DungeonEntranceScrollBanner.Instance.SetActiveEntry(null);
        }

        void OnEnterDungeon(PlayerEnterExit.TransitionEventArgs args)
        {
            try
            {
                DaggerfallDungeon dungeon = null;
                if (args != null)
                    dungeon = args.DaggerfallDungeon;
                if (dungeon == null && GameManager.Instance != null && GameManager.Instance.PlayerEnterExit != null)
                    dungeon = GameManager.Instance.PlayerEnterExit.Dungeon;
                if (dungeon == null)
                    return;

                DaggerfallDungeon.DungeonSummary summary = dungeon.Summary;
                int regionIndex = summary.LocationData.Loaded
                    ? summary.LocationData.RegionIndex
                    : ResolveRegionIndex(summary.RegionName);
                string locationName = summary.LocationName;
                string regionName = summary.RegionName;
                int mapId = summary.ID;

                if (string.IsNullOrEmpty(locationName))
                    return;

                inDungeonRun = true;
                runRegionIndex = regionIndex;
                runRegionName = regionName ?? string.Empty;
                runLocationName = locationName;
                runMapId = mapId;
                runCleared = false;
                runBlockingEnemyId = -1;
                runBlockingEnemyName = string.Empty;
                runBlockingResolvedThisVisit = false;
                trackedBoss = null;
                // Snapshot current immune prefs so only NEW immune events during this visit count
                lastSeenImmunePrefs = DungeonTrackerStore.GetLastImmuneEnemyId();

                DungeonTrackerStore.UpsertVisited(regionIndex, regionName, locationName, mapId);

                // Entering dungeon — hide entrance scroll; re-arm so exit can show again
                ReArmBannerSession();
                ClearBanner();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("DungeonTrackerController OnEnterDungeon: " + ex.Message);
            }
        }

        void OnLeaveDungeonExterior(PlayerEnterExit.TransitionEventArgs args)
        {
            HandleDungeonExit();
        }

        void OnLeaveAnyExterior(PlayerEnterExit.TransitionEventArgs args)
        {
            // Safety: if we somehow leave to exterior without dungeon-exterior event
            if (inDungeonRun)
                HandleDungeonExit();
        }

        void HandleDungeonExit()
        {
            if (!inDungeonRun)
                return;

            try
            {
                int regionIndex = runRegionIndex;
                string regionName = runRegionName;
                string locationName = runLocationName;
                int mapId = runMapId;
                bool cleared = runCleared;
                int blockId = runBlockingEnemyId;
                string blockName = runBlockingEnemyName;

                // Record exit position as fallback proximity anchor when no static door exists
                RecordExitFallbackAnchor(regionIndex, locationName);

                if (!cleared && !string.IsNullOrEmpty(locationName))
                {
                    DungeonTrackEntry existing = DungeonTrackerStore.Get(regionIndex, locationName);
                    bool alreadyCleared = existing != null && existing.TrackStatus == DungeonTrackStatus.Cleared;
                    if (!alreadyCleared)
                    {
                        // Prefer Bestiary last-immune if still set at exit — but never if
                        // the player already killed that foe during this same visit.
                        if (!runBlockingResolvedThisVisit)
                        {
                            int immune = DungeonTrackerStore.GetLastImmuneEnemyId();
                            if (immune >= 0)
                            {
                                blockId = immune;
                                blockName = DungeonTrackerStore.ResolveEnemyName(immune);
                            }
                        }
                        else
                        {
                            blockId = -1;
                            blockName = string.Empty;
                        }

                        bool lowHp = false;
                        try
                        {
                            if (GameManager.Instance != null && GameManager.Instance.PlayerEntity != null)
                                lowHp = GameManager.Instance.PlayerEntity.CurrentHealthPercent < LowHpRetreatThreshold;
                        }
                        catch
                        {
                            lowHp = false;
                        }

                        if (blockId >= 0 || lowHp)
                        {
                            DungeonTrackerStore.MarkRetreated(
                                regionIndex, regionName, locationName, mapId, blockId, blockName);
                        }
                    }

                    // Proximity poll will pick up the entry once exterior + near entrance door
                }

                // Exiting outdoors — re-arm so the 6s entrance banner can show once
                ReArmBannerSession();
                ClearRunState(showBanner: false);
                nextBannerProximityCheck = 0f; // force immediate proximity refresh
            }
            catch (Exception ex)
            {
                Debug.LogWarning("DungeonTrackerController HandleDungeonExit: " + ex.Message);
                ClearRunState(showBanner: false);
            }
        }

        void RecordExitFallbackAnchor(int regionIndex, string locationName)
        {
            try
            {
                if (string.IsNullOrEmpty(locationName))
                    return;
                Transform playerTransform = GameManager.Instance != null && GameManager.Instance.PlayerObject != null
                    ? GameManager.Instance.PlayerObject.transform
                    : null;
                if (playerTransform == null)
                    return;

                fallbackExitAnchor = playerTransform.position;
                fallbackRegionIndex = regionIndex;
                fallbackLocationName = locationName ?? string.Empty;
                hasFallbackExitAnchor = true;
                cachedDoorRegionIndex = regionIndex;
                cachedDoorLocationName = locationName ?? string.Empty;
                // Prefer a real door if present; otherwise seed cache with exit position now
                Vector3 doorPos;
                if (TryFindDungeonEntranceDoor(out doorPos))
                {
                    cachedDoorWorldPos = doorPos;
                    hasCachedDoorPos = true;
                }
                else
                {
                    cachedDoorWorldPos = fallbackExitAnchor;
                    hasCachedDoorPos = true;
                }
                bannerProximityLatched = false;
            }
            catch
            {
                // Non-fatal — proximity poll can still resolve later
            }
        }

        void OnEnemyDeath(object sender, EventArgs e)
        {
            if (!inDungeonRun)
                return;

            try
            {
                EnemyDeath death = sender as EnemyDeath;
                if (death == null)
                    return;
                DaggerfallEntityBehaviour beh = death.GetComponent<DaggerfallEntityBehaviour>();
                if (beh == null)
                    return;

                // Clear blocking / immune record when that foe is killed during this visit
                EnemyEntity slain = beh.Entity as EnemyEntity;
                if (slain != null)
                {
                    int slainId = slain.MobileEnemy.ID;
                    int lastImmune = DungeonTrackerStore.GetLastImmuneEnemyId();
                    bool matchesRunBlocker = runBlockingEnemyId >= 0 && slainId == runBlockingEnemyId;
                    bool matchesStoredBlocker = false;
                    bool matchesLastImmune = lastImmune >= 0 && slainId == lastImmune;

                    DungeonTrackEntry tracked = null;
                    if (!string.IsNullOrEmpty(runLocationName))
                    {
                        tracked = DungeonTrackerStore.Get(runRegionIndex, runLocationName);
                        if (tracked == null && runMapId != 0)
                            tracked = DungeonTrackerStore.GetByMapId(runMapId);
                        if (tracked != null && tracked.BlockingEnemyId >= 0 && tracked.BlockingEnemyId == slainId)
                            matchesStoredBlocker = true;
                    }

                    if (matchesRunBlocker || matchesStoredBlocker || matchesLastImmune)
                    {
                        runBlockingEnemyId = -1;
                        runBlockingEnemyName = string.Empty;
                        runBlockingResolvedThisVisit = true;
                        if (matchesLastImmune)
                            lastSeenImmunePrefs = lastImmune;
                        DungeonTrackerStore.ClearBlockingEnemy(runRegionIndex, runLocationName, slainId);
                    }
                }

                if (runCleared)
                    return;

                bool isTrackedBoss = trackedBoss != null && beh == trackedBoss;
                bool isCurrentBoss = false;
                if (DungeonBossChamberController.Instance != null
                    && DungeonBossChamberController.Instance.CurrentBoss != null
                    && DungeonBossChamberController.Instance.CurrentBoss == beh)
                {
                    isCurrentBoss = true;
                }

                if (!isTrackedBoss && !isCurrentBoss && !IsBossCandidate(beh))
                    return;

                // Only clear if this looks like the chamber guardian (tracked/current) or high-tier quest foe we were tracking
                if (!isTrackedBoss && !isCurrentBoss)
                {
                    // Quest foe guardians always count while inside this dungeon run
                    QuestResourceBehaviour qrb = beh.GetComponent<QuestResourceBehaviour>();
                    if (qrb == null || !(qrb.TargetResource is Foe))
                        return;
                }

                MarkCurrentCleared();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("DungeonTrackerController OnEnemyDeath: " + ex.Message);
            }
        }

        void OnQuestEnded(Quest quest)
        {
            try
            {
                if (quest == null || !quest.QuestSuccess)
                    return;

                // Quest objective completed while inside this dungeon → Cleared
                if (inDungeonRun && !string.IsNullOrEmpty(runLocationName))
                {
                    MarkCurrentCleared();
                    return;
                }

                // Or a dungeon-site quest completed matching a tracked dungeon
                if (QuestMachine.Instance == null)
                    return;

                // After tombstone, GetAllActiveQuestSites won't include this quest.
                // If player is at a dungeon location matching a tracked entry, mark it.
                if (GameManager.Instance == null || GameManager.Instance.PlayerGPS == null)
                    return;
                if (!GameManager.Instance.PlayerGPS.HasCurrentLocation)
                    return;

                DFLocation loc = GameManager.Instance.PlayerGPS.CurrentLocation;
                if (!loc.Loaded || !loc.HasDungeon)
                    return;

                DungeonTrackEntry tracked = DungeonTrackerStore.Get(loc.RegionIndex, loc.Name);
                if (tracked == null)
                    tracked = DungeonTrackerStore.GetByMapId(loc.MapTableData.MapId);
                if (tracked != null && tracked.TrackStatus != DungeonTrackStatus.Cleared)
                {
                    DungeonTrackerStore.MarkCleared(loc.RegionIndex, loc.RegionName, loc.Name, loc.MapTableData.MapId);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("DungeonTrackerController OnQuestEnded: " + ex.Message);
            }
        }

        void OnEnterLocationRect(DFLocation location)
        {
            // Immediate refresh — don't wait for the next poll tick
            nextBannerProximityCheck = 0f;
            RefreshBannerProximity();
        }

        void OnExitLocationRect()
        {
            InvalidateDoorCache();
            ClearBanner();
            nextBannerProximityCheck = Time.unscaledTime + BannerProximityPollInterval;
        }

        /// <summary>Called after leaving a dungeon so the exit-site banner can unfurl.</summary>
        public void NotifyArrivedAtTrackedDungeon(DungeonTrackEntry entry)
        {
            if (entry == null || DungeonEntranceScrollBanner.Instance == null)
                return;
            DungeonEntranceScrollBanner.Instance.SetActiveEntry(entry);
        }

        void TryTrackBoss()
        {
            if (DungeonBossChamberController.Instance == null)
                return;
            DaggerfallEntityBehaviour boss = DungeonBossChamberController.Instance.CurrentBoss;
            if (boss != null && boss.Entity != null && boss.Entity.CurrentHealth > 0)
                trackedBoss = boss;
            else if (trackedBoss != null
                     && (trackedBoss.Entity == null || trackedBoss.Entity.CurrentHealth <= 0))
            {
                // Boss died between death-event and poll — clear if not already
                MarkCurrentCleared();
                trackedBoss = null;
            }
        }

        void MarkCurrentCleared()
        {
            if (!inDungeonRun || runCleared || string.IsNullOrEmpty(runLocationName))
                return;
            runCleared = true;
            DungeonTrackerStore.MarkCleared(runRegionIndex, runRegionName, runLocationName, runMapId);
            if (ModernQuestToast.Instance != null)
                ModernQuestToast.Show(string.Format("Dungeon cleared: {0}", runLocationName), 3.5f);
        }

        void ClearRunState(bool showBanner = true)
        {
            // Banner visibility is proximity-driven; optional show is a no-op hint
            if (showBanner && !runCleared && !string.IsNullOrEmpty(runLocationName))
                nextBannerProximityCheck = 0f;

            inDungeonRun = false;
            runRegionIndex = -1;
            runRegionName = string.Empty;
            runLocationName = string.Empty;
            runMapId = 0;
            runCleared = false;
            runBlockingEnemyId = -1;
            runBlockingEnemyName = string.Empty;
            runBlockingResolvedThisVisit = false;
            trackedBoss = null;
            lastSeenImmunePrefs = -1;
        }

        static int ResolveRegionIndex(string regionName)
        {
            if (string.IsNullOrEmpty(regionName) || DaggerfallUnity.Instance == null
                || DaggerfallUnity.Instance.ContentReader == null
                || DaggerfallUnity.Instance.ContentReader.MapFileReader == null)
                return -1;
            try
            {
                return DaggerfallUnity.Instance.ContentReader.MapFileReader.GetRegionIndex(regionName);
            }
            catch
            {
                return -1;
            }
        }

        /// <summary>Mirrors DungeonBossChamberController.IsBossCandidate without modifying that file.</summary>
        static bool IsBossCandidate(DaggerfallEntityBehaviour behaviour)
        {
            if (behaviour == null || behaviour.Entity == null)
                return false;

            QuestResourceBehaviour qrb = behaviour.GetComponent<QuestResourceBehaviour>();
            if (qrb != null && qrb.TargetResource is Foe)
                return true;

            EnemyEntity enemy = behaviour.Entity as EnemyEntity;
            if (enemy == null)
                return false;
            if (enemy.MaxHealth >= 90)
                return true;

            MobileEnemy mobile = enemy.MobileEnemy;
            switch ((MonsterCareers)mobile.ID)
            {
                case MonsterCareers.Lich:
                case MonsterCareers.AncientLich:
                case MonsterCareers.DaedraLord:
                case MonsterCareers.VampireAncient:
                case MonsterCareers.Vampire:
                case MonsterCareers.DaedraSeducer:
                case MonsterCareers.Daedroth:
                case MonsterCareers.FireDaedra:
                case MonsterCareers.FrostDaedra:
                case MonsterCareers.Dragonling_Alternate:
                case MonsterCareers.OrcWarlord:
                case MonsterCareers.Gargoyle:
                case MonsterCareers.Wraith:
                case MonsterCareers.Mummy:
                    return true;
                default:
                    return false;
            }
        }
    }
}
