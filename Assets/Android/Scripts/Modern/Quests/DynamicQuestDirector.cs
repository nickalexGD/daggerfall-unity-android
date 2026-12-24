// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Serialization;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Low-frequency Phase 3 quest trigger engine. Uses DFU lifecycle events + a slow poll —
    /// never per-frame heavy work.
    /// </summary>
    public class DynamicQuestDirector : MonoBehaviour
    {
        public static DynamicQuestDirector Instance { get; private set; }

        const float PollSeconds = 2.5f;
        const float ArcHookCooldownSeconds = 90f;

        float nextPoll;
        bool tavernHintShown;
        float sessionStart;
        float lastArcHookRealtime = -999f;

        void Awake()
        {
            Instance = this;
            sessionStart = Time.unscaledTime;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        void OnEnable()
        {
            PlayerGPS.OnEnterLocationRect += PlayerGPS_OnEnterLocationRect;
            PlayerEnterExit.OnTransitionInterior += PlayerEnterExit_OnTransitionInterior;
            PlayerEnterExit.OnTransitionDungeonInterior += PlayerEnterExit_OnTransitionDungeonInterior;
            DaggerfallRestWindow.OnRestFinished += DaggerfallRestWindow_OnRestFinished;
            EnemyDeath.OnEnemyDeath += EnemyDeath_OnEnemyDeath;
            SaveLoadManager.OnLoad += SaveLoadManager_OnLoad;
        }

        void OnDisable()
        {
            PlayerGPS.OnEnterLocationRect -= PlayerGPS_OnEnterLocationRect;
            PlayerEnterExit.OnTransitionInterior -= PlayerEnterExit_OnTransitionInterior;
            PlayerEnterExit.OnTransitionDungeonInterior -= PlayerEnterExit_OnTransitionDungeonInterior;
            DaggerfallRestWindow.OnRestFinished -= DaggerfallRestWindow_OnRestFinished;
            EnemyDeath.OnEnemyDeath -= EnemyDeath_OnEnemyDeath;
            SaveLoadManager.OnLoad -= SaveLoadManager_OnLoad;
        }

        void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return;
            if (ModernQuestStateStore.Instance == null)
                return;
            if (DaggerfallUnity.Settings != null && !DaggerfallUnity.Settings.EnableModernChronicleQuests)
                return;
            if (Time.unscaledTime < nextPoll)
                return;
            nextPoll = Time.unscaledTime + PollSeconds;

            EnsureStoreBound();
            EvaluateStageObjectives();

            TryTavernRumorHook();
            TryReputationMilestoneHook();
            TryCombatMilestoneHook();
            TryRareDiscoveryHook();
            TryHighFantasyHooks();
            MaybeRefreshContractBoard();
        }

        void EnsureStoreBound()
        {
            if (string.IsNullOrEmpty(ModernQuestStateStore.Instance.Data.CharacterName)
                || ModernQuestStateStore.Instance.Data.CharacterName == "Unknown")
            {
                ModernQuestStateStore.Instance.ReloadForCharacter();
            }
        }

        #region Objective gating

        public static bool StageHasGameplayObjective(ModernQuestStage stage)
        {
            return stage.RequiresDungeon || stage.RequiredFoes > 0;
        }

        public static bool IsStageObjectiveMet(ModernQuestArcState arcState, ModernQuestStage stage)
        {
            if (arcState == null)
                return false;
            if (!StageHasGameplayObjective(stage))
                return true;

            if (stage.RequiresDungeon && !arcState.StageDungeonMet)
                return false;

            if (stage.RequiredFoes > 0)
            {
                int slain = 0;
                if (ModernQuestStateStore.Instance != null)
                    slain = ModernQuestStateStore.Instance.Data.EnemiesSlain;
                if ((slain - arcState.StageFoesBaseline) < stage.RequiredFoes)
                    return false;
            }

            return true;
        }

        public static string FormatStageObjectiveProgress(ModernQuestArcState arcState, ModernQuestStage stage)
        {
            if (!StageHasGameplayObjective(stage))
                return string.Empty;

            if (IsStageObjectiveMet(arcState, stage))
                return "[Ready]";

            int slain = 0;
            if (ModernQuestStateStore.Instance != null)
                slain = ModernQuestStateStore.Instance.Data.EnemiesSlain;
            int foesProgress = Mathf.Max(0, slain - arcState.StageFoesBaseline);

            if (stage.RequiresDungeon && stage.RequiredFoes > 0)
            {
                string delve = arcState.StageDungeonMet ? "Dungeon ✓" : "Enter a dungeon";
                return string.Format("[Delve] {0} & slay {1}/{2} foes", delve, Mathf.Min(foesProgress, stage.RequiredFoes), stage.RequiredFoes);
            }
            if (stage.RequiresDungeon)
                return arcState.StageDungeonMet ? "[Ready]" : "[Delve] Enter a dungeon";
            return string.Format("[Hunt] Slay {0}/{1} foes", Mathf.Min(foesProgress, stage.RequiredFoes), stage.RequiredFoes);
        }

        void EvaluateStageObjectives()
        {
            if (ModernQuestStateStore.Instance == null)
                return;

            bool insideDungeon = GameManager.Instance != null && GameManager.Instance.IsPlayerInsideDungeon;
            var arcs = ModernQuestStateStore.Instance.Data.Arcs;
            if (arcs == null)
                return;

            bool dirty = false;
            for (int i = 0; i < arcs.Count; i++)
            {
                ModernQuestArcState arcState = arcs[i];
                if (arcState == null || arcState.Completed)
                    continue;
                if (string.IsNullOrEmpty(arcState.StageId) || arcState.StageId == "locked" || arcState.StageId == "done")
                    continue;

                ModernQuestArc def;
                if (!ModernQuestCatalog.TryGetArc(arcState.ArcId, out def))
                    continue;
                ModernQuestStage stage;
                if (!ModernQuestCatalog.TryGetStage(def, arcState.StageId, out stage))
                    continue;
                if (!StageHasGameplayObjective(stage))
                    continue;

                if (insideDungeon && !arcState.StageDungeonMet)
                {
                    arcState.StageDungeonMet = true;
                    dirty = true;
                }

                if (IsStageObjectiveMet(arcState, stage) && !arcState.ObjectiveToastShown)
                {
                    arcState.ObjectiveToastShown = true;
                    dirty = true;
                    string toast = !string.IsNullOrEmpty(stage.ObjectiveReadyToast)
                        ? stage.ObjectiveReadyToast
                        : ("Chronicle updated: " + def.Title);
                    ModernQuestToast.Show(toast);
                }
            }

            if (dirty)
                ModernQuestStateStore.Instance.Save();
        }

        void ResetStageObjectiveTracking(ModernQuestArcState arcState)
        {
            if (arcState == null || ModernQuestStateStore.Instance == null)
                return;
            arcState.StageFoesBaseline = ModernQuestStateStore.Instance.Data.EnemiesSlain;
            arcState.StageDungeonMet = false;
            arcState.ObjectiveToastShown = false;
            if (GameManager.Instance != null && GameManager.Instance.IsPlayerInsideDungeon)
                arcState.StageDungeonMet = true;
        }

        /// <summary>Alias used by choice windows — advances the arc after a branching pick.</summary>
        public void ChooseOption(string arcId, ModernQuestChoice choice)
        {
            ApplyChoice(arcId, choice);
        }

        #endregion

        #region Hooks

        bool CanFireNewArcHook()
        {
            return (Time.unscaledTime - lastArcHookRealtime) >= ArcHookCooldownSeconds;
        }

        void TryTavernRumorHook()
        {
            // Arc 1 — tavern rumor after ~2 minutes or first tavern visit
            if (IsArcStartedOrDone("ash_crowned"))
                return;

            bool inTavern = GameManager.Instance.PlayerEnterExit != null
                && GameManager.Instance.PlayerEnterExit.IsPlayerInsideTavern;
            float play = ModernQuestStateStore.Instance.Data.PlaySeconds;
            bool timeOk = play >= 120f || (Time.unscaledTime - sessionStart) >= 120f;

            if (inTavern)
                ModernQuestStateStore.Instance.Data.FirstTavernVisited = true;

            if ((inTavern && (timeOk || ModernQuestStateStore.Instance.Data.FirstTavernVisited))
                || (timeOk && ModernQuestStateStore.Instance.Data.FirstTavernVisited))
            {
                BeginArc("ash_crowned");
            }
        }

        void TryItemDiscoveryHook()
        {
            if (IsArcStartedOrDone("hollow_vigil"))
                return;
            if (!BeginArc("hollow_vigil"))
                return;
            ModernQuestToast.Show("You found a Cracked Monastic Seal. Open Chronicle to read its call.");
        }

        void TryReputationMilestoneHook()
        {
            if (IsArcStartedOrDone("pale_sovereign"))
                return;

            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            int level = pe.Level;
            int slain = ModernQuestStateStore.Instance.Data.EnemiesSlain;
            int contracts = ModernQuestStateStore.Instance.Data.ContractsCompleted;

            if (level >= 2 || slain >= 5 || contracts >= 1)
                BeginArc("pale_sovereign");
        }

        void TryRareDiscoveryHook()
        {
            if (IsArcStartedOrDone("silent_spire"))
                return;

            bool night = DaggerfallUnity.Instance != null && DaggerfallUnity.Instance.WorldTime != null
                && DaggerfallUnity.Instance.WorldTime.Now.IsNight;
            bool deepDungeon = GameManager.Instance.IsPlayerInsideDungeon;
            int contracts = ModernQuestStateStore.Instance.Data.ContractsCompleted;
            float play = ModernQuestStateStore.Instance.Data.PlaySeconds;

            // Rarer — needs night travel, deep delve, or 2+ contracts, and some playtime
            if (play < 180f)
                return;

            if ((night && !GameManager.Instance.IsPlayerInside && Random.value < 0.08f)
                || (deepDungeon && Random.value < 0.06f)
                || contracts >= 2)
            {
                BeginArc("silent_spire");
            }
        }

        void TryCombatMilestoneHook()
        {
            if (IsArcStartedOrDone("red_pact"))
                return;

            int slain = ModernQuestStateStore.Instance.Data.EnemiesSlain;
            int level = GameManager.Instance.PlayerEntity.Level;
            if (slain >= 8 || level >= 3 || ModernQuestStateStore.Instance.Data.ContractsCompleted >= 2)
                BeginArc("red_pact");
        }

        /// <summary>
        /// Organic, staggered hooks for arcs 6–15. One attempt path per poll; global 90s anti-spam.
        /// </summary>
        void TryHighFantasyHooks()
        {
            if (!CanFireNewArcHook())
                return;

            var data = ModernQuestStateStore.Instance.Data;
            float play = data.PlaySeconds;
            int slain = data.EnemiesSlain;
            int level = GameManager.Instance.PlayerEntity.Level;
            int contracts = data.ContractsCompleted;
            bool night = DaggerfallUnity.Instance != null && DaggerfallUnity.Instance.WorldTime != null
                && DaggerfallUnity.Instance.WorldTime.Now.IsNight;
            bool inDungeon = GameManager.Instance.IsPlayerInsideDungeon;
            bool inTavern = GameManager.Instance.PlayerEnterExit != null
                && GameManager.Instance.PlayerEnterExit.IsPlayerInsideTavern;
            bool outdoors = !GameManager.Instance.IsPlayerInside;

            // Arc 6 — dungeon delve after early combat footing
            if (!IsArcStartedOrDone("cinder_wyrm") && play >= 200f
                && (inDungeon || slain >= 6) && (level >= 2 || slain >= 4))
            {
                if (BeginArc("cinder_wyrm")) return;
            }

            // Arc 7 — coastal night / tavern murmur
            if (!IsArcStartedOrDone("drowned_choir") && play >= 240f
                && ((night && outdoors) || (inTavern && night) || slain >= 9))
            {
                if (BeginArc("drowned_choir")) return;
            }

            // Arc 8 — conspiracy after contracts or mid play
            if (!IsArcStartedOrDone("glass_conspiracy") && play >= 300f
                && (contracts >= 1 || slain >= 10 || level >= 3))
            {
                if (BeginArc("glass_conspiracy")) return;
            }

            // Arc 9 — deep ruin awakening
            if (!IsArcStartedOrDone("brass_heart") && play >= 280f && inDungeon
                && (slain >= 7 || level >= 2))
            {
                if (BeginArc("brass_heart")) return;
            }

            // Arc 10 — moonlit night travel / rest aftermath
            if (!IsArcStartedOrDone("moonlit_pack") && play >= 260f
                && (night || slain >= 8) && (level >= 2 || contracts >= 1))
            {
                if (BeginArc("moonlit_pack")) return;
            }

            // Arc 11 — sealed reliquary in the dark
            if (!IsArcStartedOrDone("whispering_blade") && play >= 320f
                && (inDungeon || slain >= 11) && Random.value < 0.35f)
            {
                if (BeginArc("whispering_blade")) return;
            }

            // Arc 12 — midnight Wyrd court
            if (!IsArcStartedOrDone("court_of_crows") && play >= 340f
                && night && (outdoors || inTavern || Random.value < 0.2f))
            {
                if (BeginArc("court_of_crows")) return;
            }

            // Arc 13 — lich barrows
            if (!IsArcStartedOrDone("lich_elegy") && play >= 360f
                && (inDungeon || slain >= 12) && (level >= 3 || contracts >= 2))
            {
                if (BeginArc("lich_elegy")) return;
            }

            // Arc 14 — star-vault expedition
            if (!IsArcStartedOrDone("starfall_observatory") && play >= 400f
                && ((night && inDungeon) || contracts >= 3 || slain >= 14))
            {
                if (BeginArc("starfall_observatory")) return;
            }

            // Arc 15 — bronze wing oath
            if (!IsArcStartedOrDone("oath_of_the_sky") && play >= 420f
                && (slain >= 12 || level >= 4 || contracts >= 2))
            {
                BeginArc("oath_of_the_sky");
            }
        }

        #endregion

        #region Arc lifecycle

        public bool IsArcStartedOrDone(string arcId)
        {
            if (ModernQuestStateStore.Instance == null)
                return true;
            var arc = ModernQuestStateStore.Instance.GetOrCreateArc(arcId);
            if (arc.Completed)
                return true;
            if (string.IsNullOrEmpty(arc.StageId) || arc.StageId == "locked")
                return false;
            return true;
        }

        static bool IsHighFantasyArcId(string arcId)
        {
            switch (arcId)
            {
                case "cinder_wyrm":
                case "drowned_choir":
                case "glass_conspiracy":
                case "brass_heart":
                case "moonlit_pack":
                case "whispering_blade":
                case "court_of_crows":
                case "lich_elegy":
                case "starfall_observatory":
                case "oath_of_the_sky":
                    return true;
                default:
                    return false;
            }
        }

        /// <returns>True if the arc was newly begun.</returns>
        public bool BeginArc(string arcId)
        {
            if (ModernQuestStateStore.Instance == null)
                return false;
            if (IsArcStartedOrDone(arcId))
                return false;

            // Original arcs 1–5 keep their existing trigger timing; high-fantasy arcs respect the global 90s anti-spam.
            bool highFantasy = IsHighFantasyArcId(arcId);
            if (highFantasy && !CanFireNewArcHook())
                return false;

            ModernQuestArc def;
            if (!ModernQuestCatalog.TryGetArc(arcId, out def))
                return false;

            var state = ModernQuestStateStore.Instance.GetOrCreateArc(arcId);
            state.StageId = def.IntroStageId;
            ResetStageObjectiveTracking(state);
            ModernQuestStateStore.Instance.MarkHook(arcId);
            ModernQuestStateStore.Instance.Save();
            lastArcHookRealtime = Time.unscaledTime;

            ModernQuestToast.Show(def.HookToast);
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.PinModernObjective(def.Title, ModernQuestCatalog.DescribePin(arcId, def.IntroStageId));

            // If intro already has an objective and player is mid-dungeon, evaluate immediately
            EvaluateStageObjectives();
            return true;
        }

        public void OpenCurrentBeat(string arcId)
        {
            if (DaggerfallUI.UIManager == null || ModernQuestStateStore.Instance == null)
                return;
            var state = ModernQuestStateStore.Instance.GetOrCreateArc(arcId);
            if (state.Completed || state.StageId == "locked" || state.StageId == "done")
                return;

            ModernQuestArc def;
            ModernQuestStage stage;
            if (!ModernQuestCatalog.TryGetArc(arcId, out def))
                return;
            if (!ModernQuestCatalog.TryGetStage(def, state.StageId, out stage))
                return;

            if (StageHasGameplayObjective(stage) && !IsStageObjectiveMet(state, stage))
            {
                string progress = FormatStageObjectiveProgress(state, stage);
                string msg = stage.Title + " — " + (string.IsNullOrEmpty(stage.PinText) ? stage.Body : stage.PinText);
                if (!string.IsNullOrEmpty(progress))
                    msg += "  " + progress;
                DaggerfallUI.AddHUDText(msg);
                ModernQuestToast.Show(progress + " before the next chronicle beat.");
                return;
            }

            DaggerfallUI.UIManager.PushWindow(new ModernBranchingChoiceWindow(DaggerfallUI.UIManager, arcId, stage));
        }

        public void ApplyChoice(string arcId, ModernQuestChoice choice)
        {
            if (ModernQuestStateStore.Instance == null || string.IsNullOrEmpty(choice.Id))
                return;

            if (!string.IsNullOrEmpty(choice.EndingId))
            {
                if (!string.IsNullOrEmpty(choice.RewardWeaponId) && UniqueLootManager.Instance != null)
                    UniqueLootManager.Instance.GrantWeaponToPlayer(choice.RewardWeaponId);
                if (!string.IsNullOrEmpty(choice.RewardArmorId) && UniqueLootManager.Instance != null)
                    UniqueLootManager.Instance.GrantArmorToPlayer(choice.RewardArmorId);
                if (!string.IsNullOrEmpty(choice.WorldTitle))
                    ModernQuestStateStore.Instance.AddWorldTitle(choice.WorldTitle);
                ApplyRep(choice.RepDelta);
                ModernQuestStateStore.Instance.CompleteArc(arcId, choice.EndingId);
                ModernQuestToast.Show("Chronicle closed on this story — but the Bay remembers.");
                if (QuestPinStore.Instance != null)
                    QuestPinStore.Instance.ClearModernPin();
                return;
            }

            ModernQuestStateStore.Instance.RecordChoice(arcId, choice.Id, choice.NextStage);
            var arcState = ModernQuestStateStore.Instance.GetOrCreateArc(arcId);
            ResetStageObjectiveTracking(arcState);
            ModernQuestStateStore.Instance.Save();
            ApplyRep(choice.RepDelta);

            ModernQuestArc def;
            if (ModernQuestCatalog.TryGetArc(arcId, out def))
            {
                string pin = ModernQuestCatalog.DescribePin(arcId, choice.NextStage);
                if (QuestPinStore.Instance != null)
                    QuestPinStore.Instance.PinModernObjective(def.Title, pin);

                ModernQuestStage nextStage;
                if (ModernQuestCatalog.TryGetStage(def, choice.NextStage, out nextStage)
                    && StageHasGameplayObjective(nextStage)
                    && IsStageObjectiveMet(arcState, nextStage)
                    && !arcState.ObjectiveToastShown)
                {
                    // Already satisfied (e.g. still inside dungeon) — toast immediately
                    arcState.ObjectiveToastShown = true;
                    ModernQuestStateStore.Instance.Save();
                    string toast = !string.IsNullOrEmpty(nextStage.ObjectiveReadyToast)
                        ? nextStage.ObjectiveReadyToast
                        : ("Chronicle updated: " + def.Title);
                    ModernQuestToast.Show(toast);
                }
            }
        }

        static void ApplyRep(int delta)
        {
            if (delta == 0 || GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return;
            // Generic regional reputation nudge via People of Daggerfall / region people
            try
            {
                GameManager.Instance.PlayerEntity.FactionData.ChangeReputation(
                    (int)FactionFile.FactionIDs.Generic_Knightly_Order, delta, false);
            }
            catch { /* faction table may omit id in some installs */ }
        }

        #endregion

        #region Contracts

        void MaybeRefreshContractBoard()
        {
            if (GameManager.Instance.PlayerEnterExit == null || !GameManager.Instance.PlayerEnterExit.IsPlayerInsideTavern)
                return;

            var active = ModernQuestStateStore.Instance.GetActiveContracts();
            if (active.Count >= 3)
                return;

            // Refresh board when empty / stale
            if (active.Count == 0 || Random.value < 0.15f)
                RefreshTavernContracts();
        }

        public void RefreshTavernContracts()
        {
            if (ModernQuestStateStore.Instance == null)
                return;

            var list = new List<ModernContractState>(3);
            list.Add(MakeContract("hunt", "Monster in the Outer Walls",
                "A beast took a watchman past the east gate. Bring proof — or a better story.",
                "Search wilderness / dungeon near town", 180, 3));
            list.Add(MakeContract("investigate", "Missing Caravan",
                "Silk and salt vanished on the coast road. Find the wagons — and who paid for silence.",
                "Ask around docks / check nearby dungeon", 220, 4));
            list.Add(MakeContract("bounty", "Rogue Mage Bounty",
                "A hedge wizard sells storms to bandits. Alive preferred. Quiet preferred more.",
                "Track magical residue into a lair", 260, 5));

            // Chance of unique armor on one contract
            int armored = Random.Range(0, 3);
            if (UniqueLootManager.Instance != null)
            {
                string aid = UniqueLootManager.Instance.PickRandomUndiscoveredArmorId();
                if (!string.IsNullOrEmpty(aid))
                    list[armored].ArmorRewardId = aid;
            }

            ModernQuestStateStore.Instance.UpsertContracts(list);
            if (!tavernHintShown && GameManager.Instance.PlayerEnterExit.IsPlayerInsideTavern)
            {
                tavernHintShown = true;
                ModernQuestToast.Show("Tavern board updated — open Chronicle & Contracts (Pause).");
            }
        }

        ModernContractState MakeContract(string type, string title, string body, string objective, int gold, int rep)
        {
            return new ModernContractState
            {
                ContractId = type + "_" + System.Guid.NewGuid().ToString("N").Substring(0, 8),
                Title = title,
                Body = body,
                ObjectiveHint = objective,
                Type = type,
                GoldReward = gold + Random.Range(0, 80),
                RepDelta = rep,
                Active = true,
                Completed = false,
                IssuedAtRealtime = Time.unscaledTime,
            };
        }

        public void TurnInContract(ModernContractState contract, bool spareTwist)
        {
            if (contract == null || ModernQuestStateStore.Instance == null)
                return;

            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            int gold = spareTwist ? contract.GoldReward / 2 : contract.GoldReward;
            int rep = spareTwist ? contract.RepDelta + 2 : contract.RepDelta;
            pe.GoldPieces += gold;
            ApplyRep(rep);

            string twist = spareTwist ? "spare_tip" : "full_bounty";
            if (spareTwist)
                ModernQuestToast.Show("You take the quieter path — a tip for later, less coin now.");
            else
                ModernQuestToast.Show("Bounty claimed in full. Word travels.");

            if (!string.IsNullOrEmpty(contract.ArmorRewardId) && UniqueLootManager.Instance != null
                && Random.value < (spareTwist ? 0.55f : 0.35f))
            {
                UniqueLootManager.Instance.GrantArmorToPlayer(contract.ArmorRewardId);
            }

            ModernQuestStateStore.Instance.CompleteContract(contract.ContractId, twist);
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.ClearModernPin();

            // Contract turn-in can organically surface high-fantasy hooks next poll
            nextPoll = Time.unscaledTime + 0.4f;
        }

        #endregion

        #region Event handlers

        void PlayerGPS_OnEnterLocationRect(DaggerfallConnect.DFLocation location)
        {
            nextPoll = Time.unscaledTime + 0.5f;
        }

        void PlayerEnterExit_OnTransitionInterior(PlayerEnterExit.TransitionEventArgs args)
        {
            if (ModernQuestStateStore.Instance == null)
                return;

            if (GameManager.Instance.PlayerEnterExit != null && GameManager.Instance.PlayerEnterExit.IsPlayerInsideTavern)
            {
                ModernQuestStateStore.Instance.Data.FirstTavernVisited = true;
                nextPoll = Time.unscaledTime + 0.2f;
            }

            // Dungeon loot injection chance when entering dungeon interiors
            if (GameManager.Instance.IsPlayerInsideDungeon && UniqueLootManager.Instance != null
                && Random.value < 0.2f)
            {
                // Soft hook for hollow vigil item discovery
                if (!IsArcStartedOrDone("hollow_vigil") && ModernQuestStateStore.Instance.Data.EnemiesSlain >= 1)
                    TryItemDiscoveryHook();
            }

            EvaluateStageObjectives();
        }

        void PlayerEnterExit_OnTransitionDungeonInterior(PlayerEnterExit.TransitionEventArgs args)
        {
            EvaluateStageObjectives();
            nextPoll = Time.unscaledTime + 0.3f;
        }

        void DaggerfallRestWindow_OnRestFinished()
        {
            nextPoll = Time.unscaledTime + 0.5f;
            // Resting in city can surface tavern rumor
            if (!IsArcStartedOrDone("ash_crowned") && ModernQuestStateStore.Instance.Data.PlaySeconds >= 90f)
            {
                if (GameManager.Instance.PlayerGPS != null && GameManager.Instance.PlayerGPS.IsPlayerInTown())
                    ModernQuestStateStore.Instance.Data.FirstTavernVisited = true;
            }
            EvaluateStageObjectives();
        }

        void EnemyDeath_OnEnemyDeath(object sender, System.EventArgs e)
        {
            if (ModernQuestStateStore.Instance == null)
                return;
            ModernQuestStateStore.Instance.Data.EnemiesSlain++;

            // Occasional seal drop for Hollow Vigil
            if (!IsArcStartedOrDone("hollow_vigil") && ModernQuestStateStore.Instance.Data.EnemiesSlain >= 2
                && Random.value < 0.12f)
            {
                TryItemDiscoveryHook();
            }

            // Rare dungeon weapon vault drop
            if (GameManager.Instance.IsPlayerInsideDungeon && UniqueLootManager.Instance != null
                && Random.value < 0.04f)
            {
                string wid = UniqueLootManager.Instance.PickRandomUndiscoveredWeaponId();
                if (!string.IsNullOrEmpty(wid) && UniqueLootManager.Instance.GrantWeaponToPlayer(wid))
                    ModernQuestToast.Show("A vault-cache yields a legendary long blade.");
            }

            EvaluateStageObjectives();
        }

        void SaveLoadManager_OnLoad(SaveData_v1 saveData)
        {
            if (ModernQuestStateStore.Instance != null)
                ModernQuestStateStore.Instance.ReloadForCharacter();
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.RefreshModernPin();
        }

        #endregion
    }
}
