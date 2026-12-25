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

        // Active dungeon run identity (cached — exit args do not carry DaggerfallDungeon)
        bool inDungeonRun;
        int runRegionIndex = -1;
        string runRegionName = string.Empty;
        string runLocationName = string.Empty;
        int runMapId;
        bool runCleared;
        int runBlockingEnemyId = -1;
        string runBlockingEnemyName = string.Empty;
        DaggerfallEntityBehaviour trackedBoss;
        int lastSeenImmunePrefs = -1;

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
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        void Update()
        {
            if (!inDungeonRun || runCleared)
                return;
            if (GameManager.Instance == null || !GameManager.Instance.IsPlayingGame())
                return;

            // Watch Bestiary immune bounce (PlayerPrefs written by parallel Bestiary PR)
            int immune = DungeonTrackerStore.GetLastImmuneEnemyId();
            if (immune >= 0 && immune != lastSeenImmunePrefs)
            {
                lastSeenImmunePrefs = immune;
                runBlockingEnemyId = immune;
                runBlockingEnemyName = DungeonTrackerStore.ResolveEnemyName(immune);
            }

            // Track boss chamber guardian while nearby
            TryTrackBoss();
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
                trackedBoss = null;
                lastSeenImmunePrefs = DungeonTrackerStore.GetLastImmuneEnemyId();

                DungeonTrackerStore.UpsertVisited(regionIndex, regionName, locationName, mapId);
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

                if (!cleared && !string.IsNullOrEmpty(locationName))
                {
                    DungeonTrackEntry existing = DungeonTrackerStore.Get(regionIndex, locationName);
                    bool alreadyCleared = existing != null && existing.TrackStatus == DungeonTrackStatus.Cleared;
                    if (!alreadyCleared)
                    {
                        // Prefer Bestiary last-immune if still set at exit
                        int immune = DungeonTrackerStore.GetLastImmuneEnemyId();
                        if (immune >= 0)
                        {
                            blockId = immune;
                            blockName = DungeonTrackerStore.ResolveEnemyName(immune);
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

                    // Banner after status is finalized so readiness text is accurate
                    DungeonTrackEntry entry = DungeonTrackerStore.Get(regionIndex, locationName);
                    if (entry != null && DungeonEntranceScrollBanner.Instance != null)
                        DungeonEntranceScrollBanner.Instance.TryShow(entry);
                }

                ClearRunState(showBanner: false);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("DungeonTrackerController HandleDungeonExit: " + ex.Message);
                ClearRunState(showBanner: false);
            }
        }

        void OnEnemyDeath(object sender, EventArgs e)
        {
            if (!inDungeonRun || runCleared)
                return;

            try
            {
                EnemyDeath death = sender as EnemyDeath;
                if (death == null)
                    return;
                DaggerfallEntityBehaviour beh = death.GetComponent<DaggerfallEntityBehaviour>();
                if (beh == null)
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
            try
            {
                if (!location.Loaded || !location.HasDungeon)
                    return;
                if (GameManager.Instance != null && GameManager.Instance.IsPlayerInsideDungeon)
                    return;

                DungeonTrackEntry entry = DungeonTrackerStore.Get(location.RegionIndex, location.Name);
                if (entry == null)
                    entry = DungeonTrackerStore.GetByMapId(location.MapTableData.MapId);
                if (entry == null)
                    return; // Only banner already-visited dungeons

                if (DungeonEntranceScrollBanner.Instance != null)
                    DungeonEntranceScrollBanner.Instance.TryShow(entry);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("DungeonTrackerController OnEnterLocationRect: " + ex.Message);
            }
        }

        /// <summary>Called after leaving a dungeon so the exit-site banner can unfurl.</summary>
        public void NotifyArrivedAtTrackedDungeon(DungeonTrackEntry entry)
        {
            if (entry == null || DungeonEntranceScrollBanner.Instance == null)
                return;
            DungeonEntranceScrollBanner.Instance.TryShow(entry);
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
            if (showBanner && !runCleared && !string.IsNullOrEmpty(runLocationName))
            {
                DungeonTrackEntry entry = DungeonTrackerStore.Get(runRegionIndex, runLocationName);
                if (entry != null && DungeonEntranceScrollBanner.Instance != null)
                    DungeonEntranceScrollBanner.Instance.TryShow(entry);
            }

            inDungeonRun = false;
            runRegionIndex = -1;
            runRegionName = string.Empty;
            runLocationName = string.Empty;
            runMapId = 0;
            runCleared = false;
            runBlockingEnemyId = -1;
            runBlockingEnemyName = string.Empty;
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
