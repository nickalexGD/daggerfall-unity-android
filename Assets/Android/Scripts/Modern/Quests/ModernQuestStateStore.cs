// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    [Serializable]
    public class ModernQuestArcState
    {
        public string ArcId;
        public string StageId;
        public List<string> Choices = new List<string>();
        public bool Completed;
        public string EndingId;
        /// <summary>
        /// Atmospheric ending / epilogue prose for the branch taken.
        /// Empty on older saves -- Chronicle falls back to stage summary or "Quest completed."
        /// </summary>
        public string EndingText;
        /// <summary>
        /// Compact outcome / reward lines (each already prefixed with "- "), joined by newlines.
        /// Empty on older saves that completed before Wave 2 ending persistence.
        /// </summary>
        public string OutcomeSummary;
        /// <summary>EnemiesSlain snapshot when the current stage began (objective gating).</summary>
        public int StageFoesBaseline;
        /// <summary>True once the player entered a dungeon while on the current stage.</summary>
        public bool StageDungeonMet;
        /// <summary>True once a matching building / house interior was entered for this stage.</summary>
        public bool StageBuildingMet;
        /// <summary>True once the player opened talk / rumor dialogue for this stage.</summary>
        public bool StageTalkMet;
        /// <summary>True once the player finished resting for this stage.</summary>
        public bool StageRestMet;
        /// <summary>True once a night-time objective window was satisfied for this stage.</summary>
        public bool StageNightMet;
        /// <summary>True once the objective-ready toast was shown for this stage.</summary>
        public bool ObjectiveToastShown;
        /// <summary>
        /// Region name of the dungeon assigned for this arc (Travel Map discovery).
        /// Empty on older saves — assigned lazily when a dungeon stage begins.
        /// </summary>
        public string AssignedDungeonRegion;
        /// <summary>
        /// Location name of the dungeon assigned for this arc (Travel Map discovery).
        /// Empty on older saves — assigned lazily when a dungeon stage begins.
        /// </summary>
        public string AssignedDungeonName;
        /// <summary>
        /// Region name for the outdoor Quest Set-Piece assigned to the current stage.
        /// Empty on older saves — assigned lazily when a set-piece stage begins.
        /// </summary>
        public string AssignedSetPieceRegion;
        /// <summary>Display name of the outdoor Quest Set-Piece site (Travel Map / Pin / Chronicle).</summary>
        public string AssignedSetPieceName;
        /// <summary>Wilderness map pixel X for the set-piece; -1 when unused / older saves.</summary>
        public int AssignedSetPiecePixelX = -1;
        /// <summary>Wilderness map pixel Y for the set-piece; -1 when unused / older saves.</summary>
        public int AssignedSetPiecePixelY = -1;
        /// <summary>Deterministic world offset within the set-piece map pixel.</summary>
        public float AssignedSetPieceOffsetX;
        /// <summary>Deterministic world offset within the set-piece map pixel.</summary>
        public float AssignedSetPieceOffsetZ;
        /// <summary>
        /// Phase 2 v3 open-world zone id assigned for this outdoor stage.
        /// Empty on older saves — resolved lazily alongside AssignedSetPiecePixelX/Y.
        /// </summary>
        public string AssignedOpenZoneId;
        /// <summary>Count of outdoor set-piece activities completed on the current stage.</summary>
        public int StageSetPieceActivitiesDone;
        /// <summary>True once the player spoke with the set-piece camp NPC on this stage.</summary>
        public bool StageSetPieceNpcMet;
        /// <summary>True once the set-piece stronghold boss was slain on this stage.</summary>
        public bool StageSetPieceBossSlain;
        /// <summary>True once Zone 2 activities weakened the set-piece boss on this stage.</summary>
        public bool StageSetPieceBossWeakened;
    }

    /// <summary>
    /// Where a Local Contract Board posting is carried out.
    /// Saved as int via JsonUtility — older saves omit the field and deserialize as <see cref="Dungeon"/> (0).
    /// </summary>
    public enum ContractVenueKind
    {
        Dungeon = 0,
        TownHideout = 1,
        WildernessCamp = 2,
    }

    /// <summary>
    /// Creative contract board archetype. Saved as int via JsonUtility —
    /// older saves omit the field and deserialize as <see cref="ClassicKill"/> (0).
    /// </summary>
    public enum ContractArchetypeKind
    {
        ClassicKill = 0,
        SceneDeduction = 1,
        NightfallStakeout = 2,
        CaptiveRescue = 3,
        WardCleansing = 4,
        RuinSurvey = 5,
        DebtMoralCall = 6,
        SpecialistJob = 7,
    }

    [Serializable]
    public class ModernContractState
    {
        public string ContractId;
        public string Title;
        public string Body;
        public string ObjectiveHint;
        public string Type; // hunt / investigate / bounty
        public int GoldReward;
        public int RepDelta;
        public string ArmorRewardId;
        public bool Active;
        public bool Completed;
        public string TwistChoice;
        /// <summary>
        /// After accept: legacy EnemiesSlain baseline (kept for older saves). Before accept: unscaled time at issue.
        /// Kill progress now uses <see cref="KillsCompleted"/> (venue-scoped).
        /// </summary>
        public float IssuedAtRealtime;
        public bool Accepted;
        public string OriginTown;
        public string OriginRegion;
        public int OriginMapId;
        public double IssuedAtGameSeconds;
        public double DeadlineGameSeconds;
        /// <summary>
        /// Real nearby dungeon / cave / ruin / crypt, or open-camp display name.
        /// Empty on older saves — assigned lazily on accept or board refresh.
        /// </summary>
        public string TargetLocationName;
        /// <summary>Region index for <see cref="TargetLocationName"/> (-1 / 0 when unset on older saves).</summary>
        public int TargetRegionIndex;
        /// <summary>DFU map id for the target dungeon (0 when unset on older saves).</summary>
        public int TargetMapId;
        /// <summary>
        /// Kills credited for this contract's venue (dungeon / hideout / camp).
        /// 0 on older saves — progress initializes cleanly (no credit until new matching kills).
        /// </summary>
        public int KillsCompleted;
        /// <summary>
        /// Venue for this posting. Defaults to <see cref="ContractVenueKind.Dungeon"/> on older saves (missing field = 0).
        /// </summary>
        public ContractVenueKind VenueKind = ContractVenueKind.Dungeon;
        /// <summary>Town building key for <see cref="ContractVenueKind.TownHideout"/>; 0 when unused.</summary>
        public int TargetBuildingKey;
        /// <summary>Display name of the hideout building (e.g. "Northside Residence").</summary>
        public string TargetBuildingName;
        /// <summary>Wilderness camp map pixel X; -1 when unused.</summary>
        public int TargetMapPixelX = -1;
        /// <summary>Wilderness camp map pixel Y; -1 when unused.</summary>
        public int TargetMapPixelY = -1;
        /// <summary>Deterministic world offset within the wilderness pixel so the camp respawns consistently.</summary>
        public float TargetWorldOffsetX;
        /// <summary>Deterministic world offset within the wilderness pixel so the camp respawns consistently.</summary>
        public float TargetWorldOffsetZ;
        /// <summary>Foe theme string: bandits, thieves, cultists, beasts, undead, raiders.</summary>
        public string TargetFoeTheme;
        /// <summary>
        /// Template objective with <c>{site}</c> / <c>{town}</c> placeholders. Empty on older saves —
        /// objective formatting falls back to legacy "defeat N foes" phrasing.
        /// </summary>
        public string ObjectivePattern;
        /// <summary>
        /// Preferred open-camp display label (e.g. "Highwaymen's Camp"). Empty when unused / older saves.
        /// </summary>
        public string CampLabel;
        /// <summary>
        /// Sponsor social group for standing / payout scaling.
        /// Stored as <see cref="ModernFactionGroup"/> int. Older saves default to Commonfolk (0).
        /// </summary>
        public int SponsorGroup;
        /// <summary>
        /// 0 = normal, 1 = High-Stakes, 2 = Apex Bounty. Older saves default to 0.
        /// </summary>
        public int ContractStakeTier;
        /// <summary>Extra foes required beyond the venue baseline (High-Stakes / Apex).</summary>
        public int ExtraKillBonus;
        /// <summary>
        /// Stable template id (e.g. "ded_ink_ledger"). Empty on older saves —
        /// title matching with stake prefixes stripped is used as fallback.
        /// </summary>
        public string TemplateId;
        /// <summary>
        /// <see cref="ContractArchetypeKind"/> as int. Older saves default to ClassicKill (0).
        /// </summary>
        public int Archetype;
        /// <summary>Clues read / wards broken / cairns surveyed / stakeout step.</summary>
        public int ObjectiveProgress;
        /// <summary>Bitmask of which clue/ward/cairn indices are done.</summary>
        public int ObjectiveFlags;
        /// <summary>Archetype completion flag for non-kill contracts.</summary>
        public bool ObjectiveComplete;
        /// <summary>Nightfall stakeout: named night target/drop crew has been spawned.</summary>
        public bool NightTargetSpawned;
        /// <summary>Captive rescue: captive has been freed.</summary>
        public bool CaptiveFreed;
        /// <summary>Specialist: target taken with no guard killed.</summary>
        public bool QuietSuccess;
        /// <summary>Guards killed for this contract (specialist / stakeout escorts).</summary>
        public int GuardsKilled;
        /// <summary>Resolution id: "" | "standard" | "alternate" | "quiet" | "force".</summary>
        public string ResolutionId;
        /// <summary>Moral call already made at the physical object/NPC in the world.</summary>
        public bool ResolutionChosenInWorld;
        /// <summary>Stakeout/specialist: drop crate or target item was seized/recovered.</summary>
        public bool ItemRecovered;
        /// <summary>
        /// Fixed world-objective threat seal (1 Common / 2 Dangerous / 3 Perilous / 4 Deadly / 5 Legendary).
        /// Legacy names Local/Seasoned/Veteran/Apex remain as aliases. Older saves default to 0 —
        /// clamp via <see cref="DynamicQuestDirector.GetEffectiveThreatTier"/>.
        /// </summary>
        public int ThreatTier = 1;
        /// <summary>
        /// Kill / atmospheric foe count for this posting's tier. 0 on older saves —
        /// <see cref="DynamicQuestDirector.GetContractKillTarget"/> falls back to venue baselines.
        /// </summary>
        public int TargetFoeCount;
    }

    /// <summary>Fixed world-objective contract threat seals (saved as int on <see cref="ModernContractState.ThreatTier"/>).</summary>
    public static class ContractThreatTier
    {
        public const int Common = 1;
        public const int Dangerous = 2;
        public const int Perilous = 3;
        public const int Deadly = 4;
        public const int Legendary = 5;

        // Backward-compatible aliases so older saves and references compile cleanly.
        public const int Local = Common;
        public const int Seasoned = Dangerous;
        public const int Veteran = Perilous;
        public const int Apex = Deadly;
    }

    [Serializable]
    public class TownBoardStamp
    {
        public int MapId;
        public double LastRefreshGameSeconds;
        /// <summary>
        /// In-game world seconds when this town's board may next restock (top up).
        /// 0 on older saves / never-rolled towns — treated as "no restock schedule yet".
        /// </summary>
        public double NextRestockGameSeconds;
    }

    /// <summary>
    /// Per-town board restock schedule. Kept as a dedicated serializable entry so older
    /// saves that only have <see cref="TownBoardStamp"/> remain valid; new fields are
    /// also mirrored onto <see cref="TownBoardStamp.NextRestockGameSeconds"/>.
    /// </summary>
    [Serializable]
    public class TownBoardRestockStamp
    {
        /// <summary>Town scope key — DFU map id (same as contract OriginMapId).</summary>
        public int TownScopeKey;
        /// <summary>World clock seconds (DaggerfallDateTime.ToSeconds) when restock is allowed.</summary>
        public double NextRestockWorldSeconds;
    }

    [Serializable]
    public class ModernQuestSaveBlob
    {
        public string CharacterName;
        public List<ModernQuestArcState> Arcs = new List<ModernQuestArcState>();
        public List<ModernContractState> Contracts = new List<ModernContractState>();
        public List<TownBoardStamp> BoardStamps = new List<TownBoardStamp>();
        /// <summary>
        /// Per-town next-restock timestamps. Older saves omit this list — treat as empty
        /// and fall back to <see cref="TownBoardStamp.NextRestockGameSeconds"/>.
        /// </summary>
        public List<TownBoardRestockStamp> BoardRestockStamps = new List<TownBoardRestockStamp>();
        public List<string> DiscoveredLootIds = new List<string>();
        public List<string> WorldTitles = new List<string>();
        public List<string> TriggeredHooks = new List<string>();
        /// <summary>
        /// Arc ids the player heard about in Talk (follow-up details) but has not yet
        /// begun via in-world discovery. Older saves omit this list — treat as empty.
        /// Does not appear in the Quest Journal until BeginArcFromWorldDiscovery.
        /// </summary>
        public List<string> HeardRumorArcIds = new List<string>();
        public float PlaySeconds;
        public int ContractsCompleted;
        public int EnemiesSlain;
        public bool FirstTavernVisited;
        /// <summary>
        /// Per-region non-binary faction standings. Older saves omit this list — treat as empty.
        /// </summary>
        public List<RegionFactionEntry> RegionFactionStandings = new List<RegionFactionEntry>();
        /// <summary>
        /// Bay-wide ripple standing from Epic climaxes / key mid-quest turns.
        /// Older saves omit this field — treat as all zeros.
        /// </summary>
        public RegionFactionEntry BayWideStanding = new RegionFactionEntry { RegionIndex = -1 };
        /// <summary>
        /// Arc the player is tracking on the HUD. Empty means untracked, which must survive save / load.
        /// </summary>
        public string TrackedArcId = string.Empty;
        /// <summary>Title of the tracked contract when no arc is tracked.</summary>
        public string TrackedObjectiveTitle = string.Empty;
    }

    /// <summary>
    /// JSON persistence for Phase 3 questlines / contracts / loot discovery.
    /// Lives beside vanilla saves — never mutates DFU .sav binaries.
    /// Visual Preview uses an ephemeral in-memory slate that never touches disk.
    /// </summary>
    public class ModernQuestStateStore : MonoBehaviour
    {
        public static ModernQuestStateStore Instance { get; private set; }

        /// <summary>
        /// When true (Visual Showcase / Jacari preview), quest/bestiary/dungeon-tracker
        /// state stays in memory only — never load or overwrite the player's persistent files.
        /// </summary>
        public static bool IsEphemeralPreviewSession { get; private set; }

        /// <summary>
        /// Set by EnterEphemeralPreviewSession; consumed by the next OnNewGame so only the
        /// Showcase NewCharacter keeps ephemeral mode (title / real NG / death clear it).
        /// </summary>
        static bool pendingEphemeralNewGame;

        ModernQuestSaveBlob blob = new ModernQuestSaveBlob();
        float nextAutosave;
        string boundCharacter = string.Empty;
        bool eventsHooked;
        // OnNewGame fires before the new character is assigned (and also for the title menu). Until OnStartGame
        // names the character, the slate must not be reloaded from, or saved over, a same-named character's file.
        bool awaitingNewCharacter;

        public ModernQuestSaveBlob Data { get { return blob; } }

        void Awake()
        {
            Instance = this;
            HookLifecycleEvents();
        }

        void OnDestroy()
        {
            UnhookLifecycleEvents();
            if (Instance == this)
                Instance = null;
            Save();
        }

        void HookLifecycleEvents()
        {
            if (eventsHooked)
                return;
            eventsHooked = true;
            DaggerfallWorkshop.Game.Utility.StartGameBehaviour.OnNewGame += OnNewGame;
            DaggerfallWorkshop.Game.Utility.StartGameBehaviour.OnStartGame += OnStartGame;
            DaggerfallWorkshop.Game.Serialization.SaveLoadManager.OnSave += OnSave;
            DaggerfallWorkshop.Game.Serialization.SaveLoadManager.OnLoad += OnSaveLoad;
        }

        void UnhookLifecycleEvents()
        {
            if (!eventsHooked)
                return;
            eventsHooked = false;
            DaggerfallWorkshop.Game.Utility.StartGameBehaviour.OnNewGame -= OnNewGame;
            DaggerfallWorkshop.Game.Utility.StartGameBehaviour.OnStartGame -= OnStartGame;
            DaggerfallWorkshop.Game.Serialization.SaveLoadManager.OnSave -= OnSave;
            DaggerfallWorkshop.Game.Serialization.SaveLoadManager.OnLoad -= OnSaveLoad;
        }

        void OnNewGame()
        {
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.ClearAllPins();

            // Showcase path: EnterEphemeral ran just before NewCharacter.
            if (pendingEphemeralNewGame)
            {
                pendingEphemeralNewGame = false;
                IsEphemeralPreviewSession = true;
                UseCleanInMemorySlate();
                BestiaryStore.EnterEphemeralMode();
                DungeonTrackerStore.EnterEphemeralMode();
                ModernTravelDestStore.EnterEphemeralMode();
                return;
            }

            // Title menu, death return, or genuine New Game — never stay in preview mode.
            ExitEphemeralPreviewSession();
            UseCleanInMemorySlate();
            boundCharacter = string.Empty;
            blob.CharacterName = string.Empty;
            awaitingNewCharacter = true;
            ModernTravelDestStore.ClearRecentForNewGame();
        }

        /// <summary>The new character now exists — bind the blank slate to it instead of loading an old file.</summary>
        void OnStartGame(object sender, EventArgs e)
        {
            if (!awaitingNewCharacter)
                return;
            awaitingNewCharacter = false;

            string name = GameManager.Instance != null && GameManager.Instance.PlayerEntity != null
                ? GameManager.Instance.PlayerEntity.Name
                : string.Empty;
            boundCharacter = name ?? string.Empty;
            blob.CharacterName = boundCharacter;
            ArchivePreviousPlaythrough(boundCharacter);
            Save();
        }

        /// <summary>Store quest state inside the save folder so same-named characters never share progress.</summary>
        void OnSave(DaggerfallWorkshop.Game.Serialization.SaveData_v1 saveData)
        {
            if (blob != null)
                ModernSaveSidecar.Write(
                    DaggerfallWorkshop.Game.Serialization.SaveLoadManager.ModernQuestsFilename,
                    JsonUtility.ToJson(blob, false));
        }

        void OnSaveLoad(DaggerfallWorkshop.Game.Serialization.SaveData_v1 saveData)
        {
            // Loading a real save always ends preview mode and reloads from disk.
            pendingEphemeralNewGame = false;
            ExitEphemeralPreviewSession();
            awaitingNewCharacter = false;
            LoadForSave();
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.RestoreTrackedPin(blob.TrackedArcId, blob.TrackedObjectiveTitle);
        }

        void LoadForSave()
        {
            string name = GameManager.Instance.PlayerEntity.Name;
            ModernQuestSaveBlob loaded = ParseBlob(ModernSaveSidecar.Read(
                DaggerfallWorkshop.Game.Serialization.SaveLoadManager.ModernQuestsFilename));

            // Older saves have no quest file of their own. If a same-named character was started since,
            // the shared file now belongs to that playthrough and the archive holds the older one.
            if (loaded == null)
                loaded = LoadBlobFile(GetArchivePath(name)) ?? LoadBlob(name);

            boundCharacter = name;
            blob = loaded ?? new ModernQuestSaveBlob();
            blob.CharacterName = name;
            NormalizeBlob();
            // Later ReloadForCharacter calls read the shared file, so keep it in step with this save.
            Save();
        }

        /// <summary>
        /// Enter Visual Preview mode: clean in-memory slate, no disk I/O for quests
        /// (and matching bestiary / dungeon-tracker stores).
        /// </summary>
        public static void EnterEphemeralPreviewSession()
        {
            IsEphemeralPreviewSession = true;
            pendingEphemeralNewGame = true;
            if (Instance != null)
                Instance.UseCleanInMemorySlate();
            BestiaryStore.EnterEphemeralMode();
            DungeonTrackerStore.EnterEphemeralMode();
            ModernTravelDestStore.EnterEphemeralMode();
        }

        /// <summary>Leave Visual Preview and allow normal disk persistence again.</summary>
        public static void ExitEphemeralPreviewSession()
        {
            pendingEphemeralNewGame = false;
            // Always clear playtest intro-skip so a later real New Game keeps the wake-up scroll.
            UserInterfaceWindows.PlaytestLabLauncher.SuppressPrivateersHoldIntroOnce = false;
            if (!IsEphemeralPreviewSession)
                return;
            IsEphemeralPreviewSession = false;
            BestiaryStore.ExitEphemeralMode();
            DungeonTrackerStore.ExitEphemeralMode();
            ModernTravelDestStore.ExitEphemeralMode();
        }

        /// <summary>
        /// Genuine New Game: wipe custom quest state so the playthrough matches vanilla
        /// (0 Chronicle arcs). Does not run when loading an existing save.
        /// </summary>
        public void ResetForNewGame()
        {
            ExitEphemeralPreviewSession();
            UseCleanInMemorySlate();
            ModernTravelDestStore.ClearRecentForNewGame();
        }

        void UseCleanInMemorySlate()
        {
            DynamicQuestDirector.ClearContractMapPixelCache();
            string name = GameManager.Instance != null && GameManager.Instance.PlayerEntity != null
                ? GameManager.Instance.PlayerEntity.Name
                : string.Empty;
            boundCharacter = name ?? string.Empty;
            blob = new ModernQuestSaveBlob { CharacterName = boundCharacter };
            nextAutosave = Time.unscaledTime + 20f;
        }

        void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return;

            if (awaitingNewCharacter)
                return;

            string name = GameManager.Instance.PlayerEntity.Name;
            if (!string.IsNullOrEmpty(name) && name != boundCharacter)
                ReloadForCharacter();

            blob.PlaySeconds += Time.unscaledDeltaTime;
            if (Time.unscaledTime >= nextAutosave)
            {
                nextAutosave = Time.unscaledTime + 20f;
                Save();
            }
        }

        public void ReloadForCharacter()
        {
            if (awaitingNewCharacter)
                return;

            string name = GameManager.Instance != null && GameManager.Instance.PlayerEntity != null
                ? GameManager.Instance.PlayerEntity.Name
                : "Unknown";
            boundCharacter = name;

            // Visual Preview must never reload Jacari's prior quest JSON.
            if (IsEphemeralPreviewSession)
            {
                blob = new ModernQuestSaveBlob { CharacterName = name };
                return;
            }

            blob = LoadBlob(name) ?? new ModernQuestSaveBlob { CharacterName = name };
            if (string.IsNullOrEmpty(blob.CharacterName))
                blob.CharacterName = name;
            NormalizeBlob();
        }

        /// <summary>Older saves omit non-binary standing fields — normalize so callers never see null.</summary>
        void NormalizeBlob()
        {
            if (blob.RegionFactionStandings == null)
                blob.RegionFactionStandings = new List<RegionFactionEntry>();
            if (blob.BayWideStanding == null)
                blob.BayWideStanding = new RegionFactionEntry { RegionIndex = -1 };
            if (blob.HeardRumorArcIds == null)
                blob.HeardRumorArcIds = new List<string>();
        }

        public void Save()
        {
            if (blob == null)
                return;
            // Never pollute the player's persistent quest files during Visual Preview.
            if (IsEphemeralPreviewSession)
                return;
            // Skip disk write when no character is bound (title menu wipe, etc.).
            if (string.IsNullOrEmpty(blob.CharacterName) || blob.CharacterName == "Unknown")
                return;
            try
            {
                string path = GetPath(blob.CharacterName);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                // Compact JSON — pretty-print doubled write cost and hitch frames after accept.
                File.WriteAllText(path, JsonUtility.ToJson(blob, false));
            }
            catch (Exception ex)
            {
                Debug.LogWarning("ModernQuestStateStore save failed: " + ex.Message);
            }
        }

        /// <summary>True while the player is inside Privateer's Hold (starter dungeon).</summary>
        public static bool IsInPrivateersHold()
        {
            try
            {
                if (GameManager.Instance == null)
                    return false;
                var pee = GameManager.Instance.PlayerEnterExit;
                if (pee != null && pee.IsPlayerInsideDungeon && pee.Dungeon != null
                    && !string.IsNullOrEmpty(pee.Dungeon.Summary.LocationName))
                {
                    string n = pee.Dungeon.Summary.LocationName;
                    if (n.IndexOf("Privateer", StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                }
                if (GameManager.Instance.PlayerGPS != null && GameManager.Instance.PlayerGPS.HasCurrentLocation)
                {
                    string loc = GameManager.Instance.PlayerGPS.CurrentLocation.Name;
                    if (!string.IsNullOrEmpty(loc)
                        && loc.IndexOf("Privateer", StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                }
            }
            catch
            {
                // Mid-transition dungeon summary may be unavailable.
            }
            return false;
        }

        static ModernQuestSaveBlob LoadBlob(string characterName)
        {
            string path = GetPath(characterName);
            return LoadBlobFile(File.Exists(path) ? path : GetPath("_shared"));
        }

        static ModernQuestSaveBlob LoadBlobFile(string path)
        {
            try
            {
                return File.Exists(path) ? ParseBlob(File.ReadAllText(path)) : null;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("ModernQuestStateStore load failed: " + ex.Message);
                return null;
            }
        }

        static ModernQuestSaveBlob ParseBlob(string json)
        {
            if (string.IsNullOrEmpty(json))
                return null;
            try
            {
                return JsonUtility.FromJson<ModernQuestSaveBlob>(json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("ModernQuestStateStore parse failed: " + ex.Message);
                return null;
            }
        }

        /// <summary>
        /// Starting a second character with the same name would overwrite the first one's shared file, which
        /// is the only quest state its older saves have. Keep the first such file for LoadForSave.
        /// </summary>
        static void ArchivePreviousPlaythrough(string characterName)
        {
            if (IsEphemeralPreviewSession || string.IsNullOrEmpty(characterName))
                return;
            try
            {
                string path = GetPath(characterName);
                string archive = GetArchivePath(characterName);
                if (File.Exists(path) && !File.Exists(archive))
                    File.Copy(path, archive);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("ModernQuestStateStore archive failed: " + ex.Message);
            }
        }

        static string GetArchivePath(string characterName)
        {
            return Path.ChangeExtension(GetPath(characterName), ".previous.json");
        }

        static string GetPath(string characterName)
        {
            string safe = string.IsNullOrEmpty(characterName) ? "_shared" : Sanitize(characterName);
            return Path.Combine(Application.persistentDataPath, "ModernQuests", safe + ".json");
        }

        static string Sanitize(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                s = s.Replace(c, '_');
            return s;
        }

        public ModernQuestArcState GetOrCreateArc(string arcId)
        {
            for (int i = 0; i < blob.Arcs.Count; i++)
            {
                if (blob.Arcs[i].ArcId == arcId)
                    return blob.Arcs[i];
            }
            var a = new ModernQuestArcState { ArcId = arcId, StageId = "locked" };
            blob.Arcs.Add(a);
            return a;
        }

        public bool HasTriggeredHook(string hookId)
        {
            return blob.TriggeredHooks != null && blob.TriggeredHooks.Contains(hookId);
        }

        public void MarkHook(string hookId)
        {
            if (blob.TriggeredHooks == null)
                blob.TriggeredHooks = new List<string>();
            if (!blob.TriggeredHooks.Contains(hookId))
                blob.TriggeredHooks.Add(hookId);
        }

        public bool HasHeardRumor(string arcId)
        {
            return !string.IsNullOrEmpty(arcId)
                && blob.HeardRumorArcIds != null
                && blob.HeardRumorArcIds.Contains(arcId);
        }

        public void MarkHeardRumor(string arcId)
        {
            if (string.IsNullOrEmpty(arcId))
                return;
            if (blob.HeardRumorArcIds == null)
                blob.HeardRumorArcIds = new List<string>();
            if (!blob.HeardRumorArcIds.Contains(arcId))
                blob.HeardRumorArcIds.Add(arcId);
        }

        public void ClearHeardRumor(string arcId)
        {
            if (string.IsNullOrEmpty(arcId) || blob.HeardRumorArcIds == null)
                return;
            blob.HeardRumorArcIds.Remove(arcId);
        }

        public bool HasDiscoveredLoot(string id)
        {
            return blob.DiscoveredLootIds != null && blob.DiscoveredLootIds.Contains(id);
        }

        public void MarkLootDiscovered(string id)
        {
            if (blob.DiscoveredLootIds == null)
                blob.DiscoveredLootIds = new List<string>();
            if (!blob.DiscoveredLootIds.Contains(id))
                blob.DiscoveredLootIds.Add(id);
        }

        public void AddWorldTitle(string title)
        {
            if (blob.WorldTitles == null)
                blob.WorldTitles = new List<string>();
            if (!blob.WorldTitles.Contains(title))
                blob.WorldTitles.Add(title);
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.RefreshModernPin();
        }

        public void RecordChoice(string arcId, string choiceId, string nextStage)
        {
            var arc = GetOrCreateArc(arcId);
            if (arc.Choices == null)
                arc.Choices = new List<string>();
            arc.Choices.Add(choiceId);
            arc.StageId = nextStage;
            Save();
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.RefreshModernPin();
        }

        public void CompleteArc(string arcId, string endingId, string endingText = null, string outcomeSummary = null)
        {
            var arc = GetOrCreateArc(arcId);
            arc.Completed = true;
            arc.EndingId = endingId;
            arc.StageId = "done";
            // Persist ending prose + compact rewards for Chronicle / Quest Completed overlay.
            // Older saves omit these fields -- leave null/empty and let UI fall back.
            if (!string.IsNullOrEmpty(endingText))
                arc.EndingText = endingText;
            if (!string.IsNullOrEmpty(outcomeSummary))
                arc.OutcomeSummary = outcomeSummary;
            Save();
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.RefreshModernPin();
        }

        public List<ModernContractState> GetActiveContracts()
        {
            var list = new List<ModernContractState>();
            if (blob.Contracts == null)
                return list;
            for (int i = 0; i < blob.Contracts.Count; i++)
            {
                if (blob.Contracts[i].Active && !blob.Contracts[i].Completed)
                    list.Add(blob.Contracts[i]);
            }
            return list;
        }

        public void UpsertContracts(List<ModernContractState> fresh)
        {
            UpsertContractsForTown(0, fresh, clearAllOpenBoards: true);
        }

        /// <summary>
        /// Replace open (unaccepted) notices for one town only. Never touches accepted contracts.
        /// </summary>
        public void UpsertContractsForTown(int mapId, List<ModernContractState> fresh, bool clearAllOpenBoards = false)
        {
            if (blob.Contracts == null)
                blob.Contracts = new List<ModernContractState>();

            if (clearAllOpenBoards)
                blob.Contracts.RemoveAll(c => c != null && c.Active && !c.Completed && !c.Accepted);
            else
                blob.Contracts.RemoveAll(c => c != null && c.Active && !c.Completed && !c.Accepted && c.OriginMapId == mapId);

            if (fresh != null)
            {
                for (int i = 0; i < fresh.Count; i++)
                {
                    ModernContractState incoming = fresh[i];
                    if (incoming == null)
                        continue;
                    bool keepAccepted = false;
                    for (int j = 0; j < blob.Contracts.Count; j++)
                    {
                        ModernContractState existing = blob.Contracts[j];
                        if (existing == null || !existing.Accepted)
                            continue;
                        if (existing.ContractId == incoming.ContractId)
                        {
                            keepAccepted = true;
                            break;
                        }
                    }
                    if (!keepAccepted)
                        blob.Contracts.Add(incoming);
                }
            }
            Save();
        }

        public List<ModernContractState> GetAcceptedContracts()
        {
            var list = new List<ModernContractState>();
            if (blob.Contracts == null)
                return list;
            for (int i = 0; i < blob.Contracts.Count; i++)
            {
                ModernContractState c = blob.Contracts[i];
                if (c != null && c.Accepted && c.Active && !c.Completed)
                    list.Add(c);
            }
            return list;
        }

        /// <summary>
        /// Zero-allocation lookup of an accepted (active, incomplete) contract by title.
        /// Prefer this on hot paths instead of <see cref="GetAcceptedContracts"/>.
        /// </summary>
        public ModernContractState FindAcceptedContractByTitle(string title)
        {
            if (blob.Contracts == null || string.IsNullOrEmpty(title))
                return null;
            for (int i = 0; i < blob.Contracts.Count; i++)
            {
                ModernContractState c = blob.Contracts[i];
                if (c == null || !c.Accepted || !c.Active || c.Completed)
                    continue;
                if (string.Equals(c.Title, title, System.StringComparison.Ordinal))
                    return c;
            }
            return null;
        }

        /// <summary>
        /// Zero-allocation lookup: accepted contract by title first, then any active posted notice.
        /// Prefer this on hot paths instead of allocating via GetAccepted/GetActiveContracts.
        /// </summary>
        public ModernContractState FindActiveContractByTitle(string title)
        {
            if (blob.Contracts == null || string.IsNullOrEmpty(title))
                return null;

            ModernContractState posted = null;
            for (int i = 0; i < blob.Contracts.Count; i++)
            {
                ModernContractState c = blob.Contracts[i];
                if (c == null || !c.Active || c.Completed)
                    continue;
                if (!string.Equals(c.Title, title, System.StringComparison.Ordinal))
                    continue;
                if (c.Accepted)
                    return c;
                if (posted == null)
                    posted = c;
            }
            return posted;
        }

        public List<ModernContractState> GetPostedContractsForTown(int mapId)
        {
            var list = new List<ModernContractState>();
            if (blob.Contracts == null)
                return list;
            for (int i = 0; i < blob.Contracts.Count; i++)
            {
                ModernContractState c = blob.Contracts[i];
                if (c == null || !c.Active || c.Completed)
                    continue;
                if (c.OriginMapId == mapId)
                    list.Add(c);
            }
            return list;
        }

        /// <summary>
        /// Removes unaccepted, incomplete board postings for a town that have expired on the in-game clock.
        /// Never removes accepted contracts (they keep their own completion deadline).
        /// </summary>
        public int RemoveExpiredUnacceptedForTown(int mapId, double nowGameSeconds)
        {
            if (blob.Contracts == null || mapId <= 0 || nowGameSeconds <= 0)
                return 0;
            int before = blob.Contracts.Count;
            blob.Contracts.RemoveAll(c =>
                c != null
                && c.OriginMapId == mapId
                && c.Active
                && !c.Completed
                && !c.Accepted
                && c.DeadlineGameSeconds > 0
                && nowGameSeconds >= c.DeadlineGameSeconds);
            int removed = before - blob.Contracts.Count;
            if (removed > 0)
                Save();
            return removed;
        }

        /// <summary>
        /// Removes unaccepted, incomplete board postings whose ContractId is in
        /// <paramref name="contractIds"/>. Never removes accepted contracts.
        /// </summary>
        public int RemoveUnacceptedContractsById(IEnumerable<string> contractIds)
        {
            if (blob.Contracts == null || contractIds == null)
                return 0;
            var ids = new HashSet<string>(contractIds, System.StringComparer.Ordinal);
            if (ids.Count == 0)
                return 0;
            int before = blob.Contracts.Count;
            blob.Contracts.RemoveAll(c =>
                c != null
                && !c.Accepted
                && !c.Completed
                && !string.IsNullOrEmpty(c.ContractId)
                && ids.Contains(c.ContractId));
            int removed = before - blob.Contracts.Count;
            if (removed > 0)
                Save();
            return removed;
        }

        /// <summary>
        /// Append open (unaccepted) notices for a town without clearing existing open postings.
        /// Skips any incoming id that matches an already-accepted contract.
        /// </summary>
        public void AppendContractsForTown(int mapId, List<ModernContractState> fresh)
        {
            if (blob.Contracts == null)
                blob.Contracts = new List<ModernContractState>();
            if (fresh == null || fresh.Count == 0)
                return;

            for (int i = 0; i < fresh.Count; i++)
            {
                ModernContractState incoming = fresh[i];
                if (incoming == null)
                    continue;
                if (mapId > 0)
                    incoming.OriginMapId = mapId;

                bool keepAccepted = false;
                for (int j = 0; j < blob.Contracts.Count; j++)
                {
                    ModernContractState existing = blob.Contracts[j];
                    if (existing == null || !existing.Accepted)
                        continue;
                    if (existing.ContractId == incoming.ContractId)
                    {
                        keepAccepted = true;
                        break;
                    }
                }
                if (!keepAccepted)
                    blob.Contracts.Add(incoming);
            }
            Save();
        }

        public double GetBoardLastRefreshSeconds(int mapId)
        {
            if (blob.BoardStamps == null)
                return 0;
            for (int i = 0; i < blob.BoardStamps.Count; i++)
            {
                if (blob.BoardStamps[i] != null && blob.BoardStamps[i].MapId == mapId)
                    return blob.BoardStamps[i].LastRefreshGameSeconds;
            }
            return 0;
        }

        public void SetBoardLastRefreshSeconds(int mapId, double gameSeconds)
        {
            if (blob.BoardStamps == null)
                blob.BoardStamps = new List<TownBoardStamp>();
            for (int i = 0; i < blob.BoardStamps.Count; i++)
            {
                if (blob.BoardStamps[i] != null && blob.BoardStamps[i].MapId == mapId)
                {
                    blob.BoardStamps[i].LastRefreshGameSeconds = gameSeconds;
                    return;
                }
            }
            blob.BoardStamps.Add(new TownBoardStamp
            {
                MapId = mapId,
                LastRefreshGameSeconds = gameSeconds
            });
        }

        /// <summary>
        /// Next in-game restock time for a town board, or 0 when never scheduled (older saves /
        /// first visit). Prefers <see cref="ModernQuestSaveBlob.BoardRestockStamps"/>, then
        /// falls back to <see cref="TownBoardStamp.NextRestockGameSeconds"/>.
        /// </summary>
        public double GetBoardNextRestockSeconds(int mapId)
        {
            if (mapId <= 0)
                return 0;
            if (blob.BoardRestockStamps != null)
            {
                for (int i = 0; i < blob.BoardRestockStamps.Count; i++)
                {
                    TownBoardRestockStamp stamp = blob.BoardRestockStamps[i];
                    if (stamp != null && stamp.TownScopeKey == mapId)
                        return stamp.NextRestockWorldSeconds;
                }
            }
            if (blob.BoardStamps != null)
            {
                for (int i = 0; i < blob.BoardStamps.Count; i++)
                {
                    TownBoardStamp stamp = blob.BoardStamps[i];
                    if (stamp != null && stamp.MapId == mapId)
                        return stamp.NextRestockGameSeconds;
                }
            }
            return 0;
        }

        /// <summary>
        /// Persists the next restock time for a town board on both stamp lists so older and
        /// newer save readers stay in sync.
        /// </summary>
        public void SetBoardNextRestockSeconds(int mapId, double worldSeconds)
        {
            if (mapId <= 0)
                return;

            if (blob.BoardRestockStamps == null)
                blob.BoardRestockStamps = new List<TownBoardRestockStamp>();
            bool foundRestock = false;
            for (int i = 0; i < blob.BoardRestockStamps.Count; i++)
            {
                if (blob.BoardRestockStamps[i] != null && blob.BoardRestockStamps[i].TownScopeKey == mapId)
                {
                    blob.BoardRestockStamps[i].NextRestockWorldSeconds = worldSeconds;
                    foundRestock = true;
                    break;
                }
            }
            if (!foundRestock)
            {
                blob.BoardRestockStamps.Add(new TownBoardRestockStamp
                {
                    TownScopeKey = mapId,
                    NextRestockWorldSeconds = worldSeconds
                });
            }

            if (blob.BoardStamps == null)
                blob.BoardStamps = new List<TownBoardStamp>();
            for (int i = 0; i < blob.BoardStamps.Count; i++)
            {
                if (blob.BoardStamps[i] != null && blob.BoardStamps[i].MapId == mapId)
                {
                    blob.BoardStamps[i].NextRestockGameSeconds = worldSeconds;
                    return;
                }
            }
            blob.BoardStamps.Add(new TownBoardStamp
            {
                MapId = mapId,
                NextRestockGameSeconds = worldSeconds
            });
        }

        /// <summary>
        /// Contract id most recently accepted this session — Chronicle consumes it on OnReturn
        /// to highlight the new Contracts-tab row after closing the Local Board.
        /// </summary>
        public static string LastAcceptedContractId { get; set; }

        public bool TryAcceptContract(string contractId)
        {
            if (string.IsNullOrEmpty(contractId) || blob.Contracts == null)
                return false;
            for (int i = 0; i < blob.Contracts.Count; i++)
            {
                if (blob.Contracts[i].ContractId != contractId || blob.Contracts[i].Completed)
                    continue;
                blob.Contracts[i].Accepted = true;
                // Legacy baseline retained for older tooling; live progress uses KillsCompleted.
                blob.Contracts[i].IssuedAtRealtime = blob.EnemiesSlain;
                blob.Contracts[i].KillsCompleted = 0;
                LastAcceptedContractId = contractId;

                // 7-day deadline starts at acceptance, not board-posting time, so a freshly
                // accepted notice can never immediately read "overdue".
                double nowSeconds = 0;
                try
                {
                    if (DaggerfallUnity.Instance != null && DaggerfallUnity.Instance.WorldTime != null)
                        nowSeconds = DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.ToSeconds();
                }
                catch { /* world clock unavailable */ }
                if (nowSeconds > 0)
                {
                    const double weekSeconds = 7 * 86400.0;
                    blob.Contracts[i].IssuedAtGameSeconds = nowSeconds;
                    blob.Contracts[i].DeadlineGameSeconds = nowSeconds + weekSeconds;
                }

                // Assign + discover a real venue target for older saves / fresh accepts.
                // saveAfter:false — we Save() once below to avoid a double disk flush hitch.
                if (DynamicQuestDirector.Instance != null)
                    DynamicQuestDirector.Instance.EnsureContractTargetAndDiscover(blob.Contracts[i], false);

                Save();
                return true;
            }
            return false;
        }

        public void CompleteContract(string contractId, string twist)
        {
            if (blob.Contracts == null)
                return;
            for (int i = 0; i < blob.Contracts.Count; i++)
            {
                if (blob.Contracts[i].ContractId == contractId)
                {
                    blob.Contracts[i].Completed = true;
                    blob.Contracts[i].Active = false;
                    blob.Contracts[i].TwistChoice = twist;
                    blob.ContractsCompleted++;
                    Save();
                    return;
                }
            }
        }
    }
}
