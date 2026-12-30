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
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Living Iliac Bay quest director — organic discovery, multi-objective stages,
    /// Meridia-style relic drops, and real regional reputation. No idle auto-handouts.
    /// </summary>
    public class DynamicQuestDirector : MonoBehaviour
    {
        public static DynamicQuestDirector Instance { get; private set; }

        const float PollSeconds = 2.5f;
        const float ArcHookCooldownSeconds = 45f;
        const float RelicDropCooldownSeconds = 120f;
        const float RelicDropChanceMin = 0.12f;
        const float RelicDropChanceMax = 0.18f;

        float nextPoll;
        bool tavernHintShown;
        float lastArcHookRealtime = -999f;
        float lastRelicDropRealtime = -999f;
        struct RelicHook
        {
            public string ArcId;
            public string RelicName;
        }

        static readonly RelicHook[] RelicHooks =
        {
            new RelicHook { ArcId = "hollow_vigil", RelicName = "Cracked Monastic Seal" },
            new RelicHook { ArcId = "silent_spire", RelicName = "Mute Waystone Shard" },
            new RelicHook { ArcId = "cinder_wyrm", RelicName = "Ember-Tongue Scale" },
            new RelicHook { ArcId = "brass_heart", RelicName = "Ticking Brass Heart" },
            new RelicHook { ArcId = "whispering_blade", RelicName = "Blackened Silver Filament" },
            new RelicHook { ArcId = "lich_elegy", RelicName = "Hollow King's Fingerbone" },
            new RelicHook { ArcId = "starfall_observatory", RelicName = "Fallen-Star Lens" },
            new RelicHook { ArcId = "clockwork_bird", RelicName = "Brass Songbird" },
            new RelicHook { ArcId = "singing_anvil", RelicName = "Soul-Iron Sliver" },
            new RelicHook { ArcId = "forged_heir", RelicName = "Ghost-Signed Deed Fragment" },
            // Wave 2
            new RelicHook { ArcId = "frost_wyrm", RelicName = "Salt-Rimed Wyrm Scale" },
            new RelicHook { ArcId = "blind_seers", RelicName = "Silk-Bound Blind Prophecy" },
            new RelicHook { ArcId = "spirit_forge", RelicName = "Humming Soul-Die" },
            new RelicHook { ArcId = "mimic_chest", RelicName = "Grinning Chest Key" },
            new RelicHook { ArcId = "herald_war", RelicName = "Twin-Throne Chess Shard" },
        };

        void Awake()
        {
            Instance = this;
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

            EnsureStoreBound();

            if (Time.unscaledTime < nextPoll)
                return;
            nextPoll = Time.unscaledTime + PollSeconds;

            EvaluateStageObjectives();
            // Night-walk auto-offers disabled — quests only via Talk / intentional note interaction.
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

        /// <summary>
        /// Combat-hint stages with no other gameplay requirement implicitly need foes (or a dungeon).
        /// </summary>
        public static void GetEffectiveCombatRequirements(ModernQuestStage stage, out int requiredFoes, out bool requiresDungeon)
        {
            requiredFoes = stage.RequiredFoes;
            requiresDungeon = stage.RequiresDungeon;

            // Outdoor Quest Set-Pieces own their stage objective — never auto-infer combat foes.
            if (!string.IsNullOrEmpty(stage.SetPieceId))
                return;

            bool hasOther = stage.RequiresDungeon
                || stage.RequiredFoes > 0
                || stage.RequiredBuilding != DFLocation.BuildingTypes.None
                || stage.RequireAnyHouse
                || stage.RequireTalkNpc
                || stage.RequireRest;

            if (stage.IsCombatHint && !hasOther)
            {
                if (stage.IsDungeonHint)
                    requiresDungeon = true;
                else
                    requiredFoes = Mathf.Max(requiredFoes, 2);
            }
        }

        public static bool StageHasGameplayObjective(ModernQuestStage stage)
        {
            if (!string.IsNullOrEmpty(stage.SetPieceId))
                return true;

            int requiredFoes;
            bool requiresDungeon;
            GetEffectiveCombatRequirements(stage, out requiredFoes, out requiresDungeon);

            return requiresDungeon
                || requiredFoes > 0
                || stage.RequiredBuilding != DFLocation.BuildingTypes.None
                || stage.RequireAnyHouse
                || stage.RequireNight
                || stage.RequireTalkNpc
                || stage.RequireRest
                || stage.IsCombatHint;
        }

        /// <summary>True when this stage is gated by an outdoor Quest Set-Piece.</summary>
        public static bool StageUsesSetPiece(ModernQuestStage stage)
        {
            return !string.IsNullOrEmpty(stage.SetPieceId);
        }

        /// <summary>
        /// Outdoor combat/ambush Chronicle stages that should resolve a Phase 2 open-world zone
        /// (no dungeon / building / house gate, combat implied).
        /// </summary>
        public static bool StageUsesOpenWorldZone(ModernQuestStage stage)
        {
            if (stage.RequiresDungeon)
                return false;
            if (stage.RequiredBuilding != DFLocation.BuildingTypes.None)
                return false;
            if (stage.RequireAnyHouse)
                return false;
            if (!string.IsNullOrEmpty(stage.SetPieceId))
                return true;
            return stage.RequiredFoes > 0 || stage.IsCombatHint;
        }

        /// <summary>
        /// Outdoor set-piece completion gates. Social camps need NPC talk + activities;
        /// forensic scenes need clue inspections; strongholds need the named boss slain.
        /// </summary>
        public static bool IsSetPieceObjectiveMet(ModernQuestArcState arcState, ModernQuestStage stage)
        {
            if (arcState == null || string.IsNullOrEmpty(stage.SetPieceId))
                return false;

            QuestSetPieceLayout layout;
            if (!QuestSetPieceCatalog.TryGet(stage.SetPieceId, out layout) || layout == null)
                return false;

            if (layout.Kind == QuestSetPieceKind.StrongholdBoss)
                return arcState.StageSetPieceBossSlain;

            int activityCount = layout.Activities != null ? layout.Activities.Length : 0;
            int npcCount = layout.Npcs != null ? layout.Npcs.Length : 0;
            if (npcCount > 0)
            {
                int need = Mathf.Min(2, activityCount);
                return arcState.StageSetPieceNpcMet && arcState.StageSetPieceActivitiesDone >= need;
            }

            // Forensic scenes (no friendly NPC): require more clue inspections.
            int forensicNeed = Mathf.Min(3, activityCount);
            return arcState.StageSetPieceActivitiesDone >= forensicNeed;
        }

        /// <summary>
        /// True when the stage needs real-world action (authored gates or implicit physical triggers
        /// for formerly menu-only exploration beats).
        /// </summary>
        public static bool StageRequiresWorldAction(ModernQuestStage stage, ModernQuestArc arc)
        {
            if (StageHasGameplayObjective(stage))
                return true;
            if (StageUsesPhysicalActionBranching(stage, arc))
                return true;
            if (HasPlayableChoices(stage) && !StageChoicesAreAllEndings(stage))
                return true;
            return false;
        }

        public static bool IsStageObjectiveMet(ModernQuestArcState arcState, ModernQuestStage stage)
        {
            ModernQuestArc def = default(ModernQuestArc);
            if (arcState != null && !string.IsNullOrEmpty(arcState.ArcId))
                ModernQuestCatalog.TryGetArc(arcState.ArcId, out def);
            return IsStageObjectiveMet(arcState, stage, def);
        }

        public static bool IsStageObjectiveMet(ModernQuestArcState arcState, ModernQuestStage stage, ModernQuestArc arc)
        {
            if (arcState == null)
                return false;

            // Physical-action branches advance by world actions, never via the choice menu.
            if (StageUsesPhysicalActionBranching(stage, arc))
                return false;

            // Outdoor Quest Set-Pieces own the stage gate when authored.
            if (StageUsesSetPiece(stage))
                return IsSetPieceObjectiveMet(arcState, stage);

            if (!StageRequiresWorldAction(stage, arc))
                return true;

            int requiredFoes;
            bool requiresDungeon;
            DFLocation.BuildingTypes needBuilding;
            bool needHouse;
            bool needTalk;
            bool needRest;
            GetEffectiveRequirements(stage, arc, out requiredFoes, out requiresDungeon,
                out needBuilding, out needHouse, out needTalk, out needRest);

            if (requiresDungeon && !arcState.StageDungeonMet)
                return false;

            if (requiredFoes > 0)
            {
                int slain = ModernQuestStateStore.Instance != null
                    ? ModernQuestStateStore.Instance.Data.EnemiesSlain
                    : 0;
                if ((slain - arcState.StageFoesBaseline) < requiredFoes)
                    return false;
            }

            bool needsBuilding = needBuilding != DFLocation.BuildingTypes.None || needHouse;
            if (needsBuilding && !arcState.StageBuildingMet)
                return false;
            if (needTalk && !arcState.StageTalkMet)
                return false;
            if ((needRest || stage.RequireRest) && !arcState.StageRestMet)
                return false;
            if (stage.RequireNight && !arcState.StageNightMet)
                return false;

            return true;
        }

        /// <summary>
        /// Effective gates for a stage, including implicit building/talk/dungeon triggers for
        /// formerly menu-only exploration intros so they cannot silently dead-end.
        /// </summary>
        public static void GetEffectiveRequirements(
            ModernQuestStage stage,
            ModernQuestArc arc,
            out int requiredFoes,
            out bool requiresDungeon,
            out DFLocation.BuildingTypes requiredBuilding,
            out bool requireAnyHouse,
            out bool requireTalkNpc,
            out bool requireRest)
        {
            GetEffectiveCombatRequirements(stage, out requiredFoes, out requiresDungeon);
            requiredBuilding = stage.RequiredBuilding;
            requireAnyHouse = stage.RequireAnyHouse;
            requireTalkNpc = stage.RequireTalkNpc;
            requireRest = stage.RequireRest;

            // Set-piece stages never infer building/talk/dungeon fillers — the outdoor site is the gate.
            if (StageUsesSetPiece(stage))
                return;

            if (StageHasGameplayObjective(stage))
                return;

            // Menu-only non-ending stages get a grounded world trigger.
            if (!HasPlayableChoices(stage) || StageChoicesAreAllEndings(stage))
                return;

            if (stage.IsDungeonHint || requiresDungeon)
            {
                requiresDungeon = true;
                return;
            }

            // Prefer a role-appropriate building from the arc's talk buckets, plus conversation.
            DFLocation.BuildingTypes inferred = InferBuildingFromArc(arc);
            if (inferred != DFLocation.BuildingTypes.None)
                requiredBuilding = inferred;
            requireTalkNpc = true;
        }

        public static DFLocation.BuildingTypes InferBuildingFromArc(ModernQuestArc arc)
        {
            if (arc.TalkBuckets == null || arc.TalkBuckets.Length == 0)
                return DFLocation.BuildingTypes.Tavern;

            for (int i = 0; i < arc.TalkBuckets.Length; i++)
            {
                switch (arc.TalkBuckets[i])
                {
                    case OrganicTalkBucket.Temple:
                        return DFLocation.BuildingTypes.Temple;
                    case OrganicTalkBucket.GuildOrScholar:
                        return DFLocation.BuildingTypes.GuildHall;
                    case OrganicTalkBucket.CourtOrWealth:
                        return DFLocation.BuildingTypes.Palace;
                    case OrganicTalkBucket.Tavern:
                        return DFLocation.BuildingTypes.Tavern;
                }
            }
            return DFLocation.BuildingTypes.Tavern;
        }

        public static bool BuildingsSoftMatch(DFLocation.BuildingTypes required, DFLocation.BuildingTypes actual)
        {
            if (required == DFLocation.BuildingTypes.None || actual == DFLocation.BuildingTypes.None)
                return false;
            if (required == actual)
                return true;
            if ((required == DFLocation.BuildingTypes.Library && actual == DFLocation.BuildingTypes.Bookseller)
                || (required == DFLocation.BuildingTypes.Bookseller && actual == DFLocation.BuildingTypes.Library))
                return true;
            if ((required == DFLocation.BuildingTypes.WeaponSmith && actual == DFLocation.BuildingTypes.Armorer)
                || (required == DFLocation.BuildingTypes.Armorer && actual == DFLocation.BuildingTypes.WeaponSmith))
                return true;
            if ((required == DFLocation.BuildingTypes.Palace && actual == DFLocation.BuildingTypes.Bank)
                || (required == DFLocation.BuildingTypes.Bank && actual == DFLocation.BuildingTypes.Palace))
                return true;
            if ((required == DFLocation.BuildingTypes.PawnShop && actual == DFLocation.BuildingTypes.GeneralStore)
                || (required == DFLocation.BuildingTypes.GeneralStore && actual == DFLocation.BuildingTypes.PawnShop))
                return true;
            if ((required == DFLocation.BuildingTypes.GuildHall && actual == DFLocation.BuildingTypes.Library)
                || (required == DFLocation.BuildingTypes.GuildHall && actual == DFLocation.BuildingTypes.Bookseller))
                return true;
            return false;
        }

        public static bool HasPlayableChoices(ModernQuestStage stage)
        {
            return stage.Choices != null && stage.Choices.Length > 0;
        }

        public static bool StageChoicesAreAllEndings(ModernQuestStage stage)
        {
            if (!HasPlayableChoices(stage))
                return false;
            for (int i = 0; i < stage.Choices.Length; i++)
            {
                if (string.IsNullOrEmpty(stage.Choices[i].EndingId))
                    return false;
            }
            return true;
        }

        public static bool StageHasAnyEndingChoice(ModernQuestStage stage)
        {
            if (!HasPlayableChoices(stage))
                return false;
            for (int i = 0; i < stage.Choices.Length; i++)
            {
                if (!string.IsNullOrEmpty(stage.Choices[i].EndingId))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Investigation vs direct-dungeon branches that both stay live in the world (e.g. Hollow Vigil h1).
        /// Requires a local investigation context on the CURRENT stage plus a dungeon path.
        /// These never open the Make Decision menu.
        /// </summary>
        public static bool StageUsesPhysicalActionBranching(ModernQuestStage stage, ModernQuestArc arc)
        {
            if (!HasPlayableChoices(stage) || stage.Choices.Length < 2)
                return false;
            if (StageHasAnyEndingChoice(stage))
                return false;

            // Current stage must offer a local investigation context (building / talk / house).
            bool localInvestigate = stage.RequiredBuilding != DFLocation.BuildingTypes.None
                || stage.RequireAnyHouse
                || stage.RequireTalkNpc;
            if (!localInvestigate && !StageHasGameplayObjective(stage))
            {
                // Implicit menu-only intros can still expose both a town clue and a dungeon path.
                localInvestigate = InferBuildingFromArc(arc) != DFLocation.BuildingTypes.None;
            }
            if (!localInvestigate)
                return false;

            bool hasDungeonBranch = HasDungeonBranchChoice(stage, arc)
                || stage.IsDungeonHint
                || stage.RequiresDungeon;
            bool hasInvestigateBranch = HasInvestigationBranchChoice(stage, arc);
            if (!hasDungeonBranch || !hasInvestigateBranch)
                return false;

            // Diverging next stages required (same-next moral beats use the choice window).
            string firstNext = stage.Choices[0].NextStage ?? string.Empty;
            for (int i = 1; i < stage.Choices.Length; i++)
            {
                if (!string.Equals(firstNext, stage.Choices[i].NextStage ?? string.Empty, System.StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Genuine moral / roleplay dilemma that should open ModernBranchingChoiceWindow
        /// once world objectives are met (endings and mid-quest verdicts).
        /// Two-choice converging intros (flavor only) auto-advance instead.
        /// </summary>
        public static bool StageIsMoralDilemma(ModernQuestStage stage, ModernQuestArc arc)
        {
            if (!HasPlayableChoices(stage))
                return false;
            if (StageUsesPhysicalActionBranching(stage, arc))
                return false;
            if (StageHasAnyEndingChoice(stage))
                return true;

            string firstNext = stage.Choices[0].NextStage ?? string.Empty;
            bool allSameNext = true;
            for (int i = 1; i < stage.Choices.Length; i++)
            {
                if (!string.Equals(firstNext, stage.Choices[i].NextStage ?? string.Empty, System.StringComparison.Ordinal))
                {
                    allSameNext = false;
                    break;
                }
            }

            // Three-plus converging choices (e.g. wb3 / so3) are roleplay verdicts after a world gate.
            if (allSameNext)
                return stage.Choices.Length >= 3;

            // Diverging mid-quest paths without a dungeon/investigate split need a verdict UI.
            return true;
        }

        public static bool HasDungeonBranchChoice(ModernQuestStage stage, ModernQuestArc arc)
        {
            if (!HasPlayableChoices(stage))
                return stage.IsDungeonHint || stage.RequiresDungeon;
            for (int i = 0; i < stage.Choices.Length; i++)
            {
                if (ChoiceLooksLikeDungeonBranch(stage.Choices[i], arc))
                    return true;
            }
            return stage.IsDungeonHint || stage.RequiresDungeon;
        }

        public static bool HasInvestigationBranchChoice(ModernQuestStage stage, ModernQuestArc arc)
        {
            if (!HasPlayableChoices(stage))
                return true;
            for (int i = 0; i < stage.Choices.Length; i++)
            {
                if (!ChoiceLooksLikeDungeonBranch(stage.Choices[i], arc))
                    return true;
            }
            return false;
        }

        static bool ChoiceLooksLikeDungeonBranch(ModernQuestChoice choice, ModernQuestArc arc)
        {
            if (!string.IsNullOrEmpty(choice.NextStage) && !string.IsNullOrEmpty(arc.Id))
            {
                ModernQuestStage next;
                if (ModernQuestCatalog.TryGetStage(arc, choice.NextStage, out next))
                {
                    if (next.RequiresDungeon || next.IsDungeonHint)
                        return true;
                }
            }

            string label = (choice.Label ?? string.Empty) + " " + (choice.Id ?? string.Empty);
            string lower = label.ToLowerInvariant();
            return lower.Contains("barrow")
                || lower.Contains("crypt")
                || lower.Contains("dungeon")
                || lower.Contains("straight")
                || lower.Contains("head for")
                || lower.Contains("descend")
                || lower.Contains("hunt")
                || lower.Contains("delve")
                || lower.Contains("enter the");
        }

        public static ModernQuestChoice FindInvestigationChoice(ModernQuestStage stage, ModernQuestArc arc)
        {
            if (!HasPlayableChoices(stage))
                return default(ModernQuestChoice);
            for (int i = 0; i < stage.Choices.Length; i++)
            {
                if (!ChoiceLooksLikeDungeonBranch(stage.Choices[i], arc))
                    return stage.Choices[i];
            }
            return stage.Choices[0];
        }

        public static ModernQuestChoice FindDungeonBranchChoice(ModernQuestStage stage, ModernQuestArc arc)
        {
            if (!HasPlayableChoices(stage))
                return default(ModernQuestChoice);
            for (int i = 0; i < stage.Choices.Length; i++)
            {
                if (ChoiceLooksLikeDungeonBranch(stage.Choices[i], arc))
                    return stage.Choices[i];
            }
            return stage.Choices[0];
        }

        public static string FormatStageObjectiveProgress(ModernQuestArcState arcState, ModernQuestStage stage)
        {
            ModernQuestArc def = default(ModernQuestArc);
            if (arcState != null && !string.IsNullOrEmpty(arcState.ArcId))
                ModernQuestCatalog.TryGetArc(arcState.ArcId, out def);
            return FormatStageObjectiveProgress(arcState, stage, def);
        }

        public static string FormatStageObjectiveProgress(ModernQuestArcState arcState, ModernQuestStage stage, ModernQuestArc arc)
        {
            if (!StageRequiresWorldAction(stage, arc))
                return string.Empty;

            // Physical-action branches never flip to "ready" — keep the live world objective.
            if (StageUsesPhysicalActionBranching(stage, arc))
                return GetContextAwareObjectiveText(arc, stage, arcState);

            // When the objective is met, HUD shows the stage PinText via FormatLivePin.
            if (IsStageObjectiveMet(arcState, stage, arc))
                return string.Empty;

            // Outdoor Quest Set-Piece progress / travel hint.
            if (StageUsesSetPiece(stage))
            {
                string site = !string.IsNullOrEmpty(stage.SetPieceSiteName)
                    ? stage.SetPieceSiteName
                    : (!string.IsNullOrEmpty(arcState.AssignedSetPieceName) ? arcState.AssignedSetPieceName : "the outdoor site");
                if (arcState.AssignedSetPiecePixelX >= 0 && arcState.AssignedSetPiecePixelY >= 0
                    && GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                {
                    try
                    {
                        DFPosition playerPixel = GameManager.Instance.PlayerGPS.CurrentMapPixel;
                        DFPosition targetPixel = new DFPosition(arcState.AssignedSetPiecePixelX, arcState.AssignedSetPiecePixelY);
                        string travel = FormatTravelTimeHint(playerPixel, targetPixel);
                        if (!string.IsNullOrEmpty(travel))
                            return "Travel to " + site + " (" + travel + ")";
                    }
                    catch { /* GPS mid-transition */ }
                }
                if (!string.IsNullOrEmpty(stage.PinText))
                    return stage.PinText;
                return "Travel to " + site;
            }

            // Prefer world-aware wording for building / dungeon targeting.
            string context = GetContextAwareObjectiveText(arc, stage, arcState);
            if (!string.IsNullOrEmpty(context))
            {
                int requiredFoes;
                bool requiresDungeon;
                GetEffectiveRequirements(stage, arc, out requiredFoes, out requiresDungeon,
                    out _, out _, out _, out _);
                if (requiredFoes <= 0 && !stage.RequireRest && !stage.RequireNight)
                    return context;
            }

            int foesNeeded;
            bool needsDungeon;
            DFLocation.BuildingTypes needBuilding;
            bool needHouse;
            bool needTalk;
            bool needRest;
            GetEffectiveRequirements(stage, arc, out foesNeeded, out needsDungeon,
                out needBuilding, out needHouse, out needTalk, out needRest);

            var parts = new List<string>(4);

            if (stage.RequireNight && !arcState.StageNightMet)
                parts.Add("Wait until night");

            if (needHouse && !arcState.StageBuildingMet)
                parts.Add("A quiet town house may hold the next thread");
            else if (needBuilding != DFLocation.BuildingTypes.None && !arcState.StageBuildingMet)
                parts.Add(GetContextAwareObjectiveText(arc, stage, arcState));

            if (needTalk && !arcState.StageTalkMet)
                parts.Add("Ask someone who might know more");
            if ((needRest || stage.RequireRest) && !arcState.StageRestMet)
                parts.Add("Rest");

            if (needsDungeon || foesNeeded > 0)
            {
                int slain = ModernQuestStateStore.Instance != null
                    ? ModernQuestStateStore.Instance.Data.EnemiesSlain
                    : 0;
                int foesProgress = Mathf.Max(0, slain - arcState.StageFoesBaseline);
                string dungeonLabel = GetAssignedOrThemeDungeonLabel(arcState, stage, arc, outside: true);
                if (needsDungeon && foesNeeded > 0)
                {
                    string delve = arcState.StageDungeonMet
                        ? "Dungeon entered"
                        : dungeonLabel;
                    parts.Add(string.Format("{0} and defeat {1}/{2} foes", delve, Mathf.Min(foesProgress, foesNeeded), foesNeeded));
                }
                else if (needsDungeon && !arcState.StageDungeonMet)
                {
                    parts.Add(dungeonLabel);
                }
                else if (foesNeeded > 0)
                    parts.Add(string.Format("Defeat {0}/{1} foes", Mathf.Min(foesProgress, foesNeeded), foesNeeded));
            }

            if (parts.Count == 0)
            {
                if (!string.IsNullOrEmpty(context))
                    return context;
                return "Follow the next thread of this matter";
            }
            return string.Join("  ", parts.ToArray());
        }

        /// <summary>
        /// World-aware objective copy for the journal and HUD tracker.
        /// Vague-but-actionable atmosphere: kind of place / crowd / lead, never meta markers or spoilers.
        /// Never tells the player to "Visit a Temple" while already standing in one.
        /// </summary>
        public static string GetContextAwareObjectiveText(ModernQuestArc arc, ModernQuestStage stage, ModernQuestArcState arcState = null)
        {
            PlayerEnterExit pee = GameManager.Instance != null ? GameManager.Instance.PlayerEnterExit : null;
            bool insideBuilding = pee != null && pee.IsPlayerInsideBuilding;
            bool insideDungeon = GameManager.Instance != null && GameManager.Instance.IsPlayerInsideDungeon;

            DFLocation.BuildingTypes needBuilding;
            bool needHouse;
            bool needTalk;
            bool needRest;
            int foesNeeded;
            bool needsDungeon;
            GetEffectiveRequirements(stage, arc, out foesNeeded, out needsDungeon,
                out needBuilding, out needHouse, out needTalk, out needRest);

            bool branching = StageUsesPhysicalActionBranching(stage, arc) && HasDungeonBranchChoice(stage, arc);
            string dungeonName = arcState != null ? arcState.AssignedDungeonName : null;

            // Assigned / theme dungeon targeting.
            if (needsDungeon || stage.IsDungeonHint || StageUsesPhysicalActionBranching(stage, arc))
            {
                if (insideDungeon)
                {
                    bool match = CurrentDungeonMatchesStage(stage, arc, arcState);
                    if (match || needsDungeon || stage.IsDungeonHint)
                    {
                        if (!string.IsNullOrEmpty(dungeonName))
                            return "A quieter alcove in " + dungeonName + " may hold what was left behind.";
                        return "A quieter corridor or alcove here may hold what was left behind.";
                    }
                }
                else if (branching)
                {
                    // Weave both town investigation and the darker road so the player knows either path exists.
                    DFLocation.BuildingTypes seek = needBuilding;
                    if (seek == DFLocation.BuildingTypes.None && !needHouse)
                        seek = InferBuildingFromArc(arc);
                    string townBit = AtmosphericBuildingSeek(seek, needHouse);
                    string roadBit = !string.IsNullOrEmpty(dungeonName)
                        ? "the road toward " + dungeonName
                        : QuestEntranceAlignment.ThemeObjectiveLabel(InferStageDungeonTheme(stage, arc));
                    return townBit + ", or " + roadBit + ".";
                }
                else if (needsDungeon || stage.IsDungeonHint)
                {
                    if (!string.IsNullOrEmpty(dungeonName))
                        return "Word and road alike lean toward " + dungeonName + ".";
                    return GetAssignedOrThemeDungeonLabel(arcState, stage, arc, outside: true);
                }
            }

            // Building investigation — never say "Visit a Temple" while already inside one.
            if (needBuilding != DFLocation.BuildingTypes.None || needHouse)
            {
                DFLocation.BuildingTypes here = DFLocation.BuildingTypes.None;
                if (insideBuilding)
                {
                    try { here = pee.BuildingType; }
                    catch { here = DFLocation.BuildingTypes.None; }
                }

                bool matchingHere = false;
                if (insideBuilding)
                {
                    if (needHouse && (IsHouseBuilding(here) || pee.IsPlayerInsideResidence))
                        matchingHere = true;
                    else if (needBuilding != DFLocation.BuildingTypes.None && BuildingsSoftMatch(needBuilding, here))
                        matchingHere = true;
                }

                if (matchingHere)
                {
                    DFLocation.BuildingTypes placeType = needHouse
                        ? DFLocation.BuildingTypes.None
                        : (here != DFLocation.BuildingTypes.None ? here : needBuilding);
                    if (branching)
                    {
                        string roadBit = !string.IsNullOrEmpty(dungeonName)
                            ? "the road toward " + dungeonName
                            : QuestEntranceAlignment.ThemeObjectiveLabel(InferStageDungeonTheme(stage, arc));
                        return AtmosphericBuildingInside(placeType, needHouse)
                            + " Someone here may also know more, or " + roadBit + ".";
                    }
                    if (needTalk)
                        return AtmosphericBuildingInside(placeType, needHouse) + " Someone here may also know more.";
                    return AtmosphericBuildingInside(placeType, needHouse);
                }

                return AtmosphericBuildingSeek(needBuilding, needHouse) + ".";
            }

            if (needTalk)
                return insideBuilding
                    ? "Quiet questions here may loosen what the street keeps closed."
                    : "Ask around town - someone close to this matter may tip a hand.";

            if (!string.IsNullOrEmpty(stage.PinText))
                return stage.PinText;
            return stage.Title ?? "Follow the next thread of this matter";
        }

        /// <summary>Atmospheric lead for seeking a building type in town (no meta tutorial language).</summary>
        public static string AtmosphericBuildingSeek(DFLocation.BuildingTypes type, bool house)
        {
            if (house)
                return "A quiet town house may hold what the street will not say";
            switch (type)
            {
                case DFLocation.BuildingTypes.Tavern:
                    return "A quiet tavern corner or inn common-room may repay a careful look";
                case DFLocation.BuildingTypes.Temple:
                    return "A temple shrine or chapel alcove may hold the next thread";
                case DFLocation.BuildingTypes.GuildHall:
                    return "A guild study or hall desk may repay a careful look";
                case DFLocation.BuildingTypes.Library:
                case DFLocation.BuildingTypes.Bookseller:
                    return "A library shelf or scholar's desk may hold the next thread";
                case DFLocation.BuildingTypes.Palace:
                case DFLocation.BuildingTypes.Bank:
                    return "A quieter corner of the palace or counting-house may repay a careful look";
                case DFLocation.BuildingTypes.Alchemist:
                    return "An alchemist's workbench may hold the next thread";
                case DFLocation.BuildingTypes.PawnShop:
                case DFLocation.BuildingTypes.GeneralStore:
                    return "A pawn counter or shop back-room may repay a careful look";
                case DFLocation.BuildingTypes.Armorer:
                case DFLocation.BuildingTypes.WeaponSmith:
                    return "A smith's forge or armory bench may hold the next thread";
                default:
                    return "Somewhere fitting in town may hold the next thread";
            }
        }

        /// <summary>Atmospheric lead once the player is already inside the matching place.</summary>
        public static string AtmosphericBuildingInside(DFLocation.BuildingTypes type, bool house)
        {
            if (house)
                return "Something left in a quiet room of this house may repay a closer look.";
            switch (type)
            {
                case DFLocation.BuildingTypes.Tavern:
                    return "Something left on a quiet table or corner here may repay a closer look.";
                case DFLocation.BuildingTypes.Temple:
                    return "Something left near a shrine or alcove here may repay a closer look.";
                case DFLocation.BuildingTypes.GuildHall:
                    return "Something left on a study desk or hall table here may repay a closer look.";
                case DFLocation.BuildingTypes.Library:
                case DFLocation.BuildingTypes.Bookseller:
                    return "Something left among the shelves or desks here may repay a closer look.";
                case DFLocation.BuildingTypes.Palace:
                case DFLocation.BuildingTypes.Bank:
                    return "Something left in a quieter corner here may repay a closer look.";
                case DFLocation.BuildingTypes.Alchemist:
                    return "Something left near the workbench here may repay a closer look.";
                default:
                    return "Something left in a quieter spot here may repay a closer look.";
            }
        }

        static string GetAssignedOrThemeDungeonLabel(ModernQuestArcState arcState, ModernQuestStage stage, ModernQuestArc arc, bool outside)
        {
            if (arcState != null && !string.IsNullOrEmpty(arcState.AssignedDungeonName))
            {
                return outside
                    ? "Word and road alike lean toward " + arcState.AssignedDungeonName + "."
                    : "A quieter alcove in " + arcState.AssignedDungeonName + " may hold what was left behind.";
            }
            // ThemeObjectiveLabel is a mid-sentence phrase; capitalize for standalone journal/HUD use.
            return CapitalizeAscii(QuestEntranceAlignment.ThemeObjectiveLabel(InferStageDungeonTheme(stage, arc))) + ".";
        }

        static string CapitalizeAscii(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;
            char c = text[0];
            if (c >= 'a' && c <= 'z')
                return (char)(c - 32) + text.Substring(1);
            return text;
        }

        public static string FriendlyBuildingName(DFLocation.BuildingTypes type)
        {
            switch (type)
            {
                case DFLocation.BuildingTypes.Alchemist: return "Alchemist";
                case DFLocation.BuildingTypes.Armorer: return "Armorer";
                case DFLocation.BuildingTypes.Bank: return "Bank";
                case DFLocation.BuildingTypes.Bookseller: return "Bookseller";
                case DFLocation.BuildingTypes.GemStore: return "Gem Store";
                case DFLocation.BuildingTypes.GeneralStore: return "General Store";
                case DFLocation.BuildingTypes.GuildHall: return "GuildHall";
                case DFLocation.BuildingTypes.Library: return "Library";
                case DFLocation.BuildingTypes.Palace: return "Palace";
                case DFLocation.BuildingTypes.PawnShop: return "PawnShop";
                case DFLocation.BuildingTypes.Temple: return "Temple";
                case DFLocation.BuildingTypes.Tavern: return "Tavern";
                case DFLocation.BuildingTypes.WeaponSmith: return "WeaponSmith";
                default: return type.ToString();
            }
        }

        public static bool IsHouseBuilding(DFLocation.BuildingTypes type)
        {
            return type == DFLocation.BuildingTypes.HouseForSale
                || (type >= DFLocation.BuildingTypes.House1 && type <= DFLocation.BuildingTypes.House6);
        }

        void EvaluateStageObjectives()
        {
            if (ModernQuestStateStore.Instance == null)
                return;

            bool insideDungeon = GameManager.Instance != null && GameManager.Instance.IsPlayerInsideDungeon;
            bool night = IsNightNow();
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
                if (!StageRequiresWorldAction(stage, def))
                    continue;

                EnsureAssignedDungeon(arcState, stage, def);
                EnsureAssignedSetPiece(arcState, stage, def);

                // Always re-check building presence during polling (not only on BeginArc / transition).
                if (!arcState.StageBuildingMet)
                {
                    bool before = arcState.StageBuildingMet;
                    TrySatisfyBuildingRequirementIfAlreadyInside(arcState, stage, def);
                    if (arcState.StageBuildingMet && !before)
                        dirty = true;
                }

                if (insideDungeon && CurrentDungeonMatchesStage(stage, def, arcState))
                {
                    // Physical-action stages: entering a matching dungeon takes the direct branch.
                    if (StageUsesPhysicalActionBranching(stage, def))
                    {
                        if (TryApplyDungeonBranch(arcState.ArcId, stage, def))
                        {
                            dirty = true;
                            continue;
                        }
                    }

                    if (!arcState.StageDungeonMet)
                    {
                        arcState.StageDungeonMet = true;
                        dirty = true;
                    }
                }

                // Night-only stages: being in town/exterior/building at night counts
                if (stage.RequireNight && night && !arcState.StageNightMet)
                {
                    bool contextOk = insideDungeon
                        || (GameManager.Instance.PlayerGPS != null && GameManager.Instance.PlayerGPS.IsPlayerInTown())
                        || (GameManager.Instance.PlayerEnterExit != null && GameManager.Instance.PlayerEnterExit.IsPlayerInside)
                        || !GameManager.Instance.IsPlayerInside;
                    bool paired = stage.RequiredBuilding != DFLocation.BuildingTypes.None
                        || stage.RequireAnyHouse
                        || stage.RequireTalkNpc
                        || stage.RequireRest
                        || stage.RequiresDungeon
                        || stage.RequiredFoes > 0;
                    if (!paired && contextOk)
                    {
                        arcState.StageNightMet = true;
                        dirty = true;
                    }
                }

                // Converging exploration stages: once the world gate is met, auto-advance (no menu).
                if (!StageUsesPhysicalActionBranching(stage, def)
                    && !StageIsMoralDilemma(stage, def)
                    && IsStageObjectiveMet(arcState, stage, def)
                    && HasPlayableChoices(stage)
                    && !StageHasAnyEndingChoice(stage))
                {
                    if (TryAutoAdvanceConvergingStage(arcState.ArcId, stage, def))
                    {
                        dirty = true;
                        continue;
                    }
                }

                if (IsStageObjectiveMet(arcState, stage, def) && !arcState.ObjectiveToastShown)
                {
                    arcState.ObjectiveToastShown = true;
                    dirty = true;
                    if (!string.IsNullOrEmpty(stage.ObjectiveReadyToast))
                        ModernQuestToast.Show(stage.ObjectiveReadyToast);
                    if (QuestPinStore.Instance != null)
                        QuestPinStore.Instance.RefreshModernPin();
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
            arcState.StageBuildingMet = false;
            arcState.StageTalkMet = false;
            arcState.StageRestMet = false;
            arcState.StageNightMet = false;
            arcState.ObjectiveToastShown = false;
            // Outdoor Quest Set-Piece progress resets on every stage advance.
            arcState.StageSetPieceActivitiesDone = 0;
            arcState.StageSetPieceNpcMet = false;
            arcState.StageSetPieceBossSlain = false;
            arcState.StageSetPieceBossWeakened = false;
            arcState.AssignedSetPiecePixelX = -1;
            arcState.AssignedSetPiecePixelY = -1;
            arcState.AssignedSetPieceOffsetX = 0f;
            arcState.AssignedSetPieceOffsetZ = 0f;
            arcState.AssignedSetPieceRegion = string.Empty;
            arcState.AssignedSetPieceName = string.Empty;
            arcState.AssignedOpenZoneId = string.Empty;

            ModernQuestStage stage = default(ModernQuestStage);
            bool haveStage = false;
            ModernQuestArc def;
            if (ModernQuestCatalog.TryGetArc(arcState.ArcId, out def)
                && ModernQuestCatalog.TryGetStage(def, arcState.StageId, out stage))
                haveStage = true;

            if (GameManager.Instance != null && GameManager.Instance.IsPlayerInsideDungeon
                && (!haveStage || CurrentDungeonMatchesStage(stage, def, arcState)))
                arcState.StageDungeonMet = true;

            // If the player is already inside a matching house/building when the stage starts,
            // satisfy the entry requirement immediately so HUD never says "Enter a Town House"
            // while standing inside that house.
            if (haveStage)
            {
                TrySatisfyBuildingRequirementIfAlreadyInside(arcState, stage, def);
                EnsureAssignedDungeon(arcState, stage, def);
                EnsureAssignedSetPiece(arcState, stage, def);
            }
        }

        /// <summary>
        /// When a stage requires a house or specific building and the player is already inside
        /// a matching interior, mark StageBuildingMet (and night if required and it is night).
        /// </summary>
        void TrySatisfyBuildingRequirementIfAlreadyInside(ModernQuestArcState arcState, ModernQuestStage stage)
        {
            ModernQuestArc def = default(ModernQuestArc);
            if (arcState != null && !string.IsNullOrEmpty(arcState.ArcId))
                ModernQuestCatalog.TryGetArc(arcState.ArcId, out def);
            TrySatisfyBuildingRequirementIfAlreadyInside(arcState, stage, def);
        }

        void TrySatisfyBuildingRequirementIfAlreadyInside(ModernQuestArcState arcState, ModernQuestStage stage, ModernQuestArc arc)
        {
            if (arcState == null)
                return;

            int foes;
            bool needsDungeon;
            DFLocation.BuildingTypes needBuilding;
            bool needHouse;
            bool needTalk;
            bool needRest;
            GetEffectiveRequirements(stage, arc, out foes, out needsDungeon,
                out needBuilding, out needHouse, out needTalk, out needRest);

            bool needsBuilding = needHouse || needBuilding != DFLocation.BuildingTypes.None;
            if (!needsBuilding || arcState.StageBuildingMet)
                return;

            PlayerEnterExit pee = GameManager.Instance != null ? GameManager.Instance.PlayerEnterExit : null;
            if (pee == null || !pee.IsPlayerInsideBuilding)
                return;

            DFLocation.BuildingTypes buildingType = DFLocation.BuildingTypes.None;
            try
            {
                buildingType = pee.BuildingType;
            }
            catch
            {
                return;
            }

            bool buildingMatch = false;
            if (needHouse && (IsHouseBuilding(buildingType) || pee.IsPlayerInsideResidence))
                buildingMatch = true;
            else if (needBuilding != DFLocation.BuildingTypes.None
                && BuildingsSoftMatch(needBuilding, buildingType))
                buildingMatch = true;

            if (!buildingMatch)
                return;

            if (stage.RequireNight && !IsNightNow())
                return;

            arcState.StageBuildingMet = true;
            if (stage.RequireNight)
                arcState.StageNightMet = true;
        }

        /// <summary>
        /// Assigned-dungeon or theme-aware gate. Accepts the specifically assigned site OR any
        /// theme-matched dungeon so the player is never soft-locked by stumbling into another crypt.
        /// </summary>
        static bool CurrentDungeonMatchesStage(ModernQuestStage stage, ModernQuestArc arc)
        {
            return CurrentDungeonMatchesStage(stage, arc, null);
        }

        static bool CurrentDungeonMatchesStage(ModernQuestStage stage, ModernQuestArc arc, ModernQuestArcState arcState)
        {
            int foes;
            bool needsDungeon;
            GetEffectiveRequirements(stage, arc, out foes, out needsDungeon, out _, out _, out _, out _);
            if (!needsDungeon && !stage.IsDungeonHint && !StageUsesPhysicalActionBranching(stage, arc))
                return true;

            try
            {
                if (GameManager.Instance == null || GameManager.Instance.PlayerGPS == null)
                    return true;
                if (!GameManager.Instance.PlayerGPS.HasCurrentLocation)
                    return true;

                DFLocation location = GameManager.Instance.PlayerGPS.CurrentLocation;

                // Prefer exact assigned dungeon match.
                if (arcState != null
                    && !string.IsNullOrEmpty(arcState.AssignedDungeonName)
                    && !string.IsNullOrEmpty(location.Name)
                    && string.Equals(location.Name, arcState.AssignedDungeonName, System.StringComparison.OrdinalIgnoreCase))
                    return true;

                var theme = InferStageDungeonTheme(stage, arc);
                if (theme == QuestEntranceAlignment.EntranceTheme.None)
                    return true;
                return QuestEntranceAlignment.LocationMatchesQuestTheme(location, theme);
            }
            catch (System.Exception)
            {
                return true;
            }
        }

        /// <summary>
        /// Lazily assign a deterministic open-wilderness map pixel and Phase 2 v3 open-world zone
        /// for outdoor Set-Piece stages and outdoor combat/ambush Chronicle stages.
        /// Town/building and dungeon stages are left untouched.
        /// </summary>
        void EnsureAssignedSetPiece(ModernQuestArcState arcState, ModernQuestStage stage, ModernQuestArc arc)
        {
            if (arcState == null || !StageUsesOpenWorldZone(stage))
                return;

            bool needPixel = arcState.AssignedSetPiecePixelX < 0 || arcState.AssignedSetPiecePixelY < 0;
            bool needZone = string.IsNullOrEmpty(arcState.AssignedOpenZoneId);

            if (!needPixel && !needZone)
            {
                if (string.IsNullOrEmpty(arcState.AssignedSetPieceName)
                    && !string.IsNullOrEmpty(stage.SetPieceSiteName))
                    arcState.AssignedSetPieceName = stage.SetPieceSiteName;
                return;
            }

            if (needPixel)
            {
                DFPosition originPixel = new DFPosition(0, 0);
                try
                {
                    if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                        originPixel = GameManager.Instance.PlayerGPS.CurrentMapPixel;
                }
                catch { /* GPS mid-transition */ }

                string seedKey = (arcState.ArcId ?? string.Empty) + ":" + (stage.Id ?? string.Empty)
                    + ":" + (stage.SetPieceId ?? string.Empty);
                DFPosition campPixel;
                string cardinal;
                if (!TryPickWildernessCampPixel(originPixel, seedKey, null, out campPixel, out cardinal))
                    return;

                arcState.AssignedSetPiecePixelX = campPixel.X;
                arcState.AssignedSetPiecePixelY = campPixel.Y;
                int h = unchecked(seedKey.GetHashCode());
                arcState.AssignedSetPieceOffsetX = ((h & 0xFF) / 255f - 0.5f) * 70f;
                arcState.AssignedSetPieceOffsetZ = (((h >> 8) & 0xFF) / 255f - 0.5f) * 70f;
                arcState.AssignedSetPieceName = !string.IsNullOrEmpty(stage.SetPieceSiteName)
                    ? stage.SetPieceSiteName
                    : stage.Title;

                try
                {
                    if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                        arcState.AssignedSetPieceRegion = GameManager.Instance.PlayerGPS.CurrentRegionName;
                }
                catch
                {
                    arcState.AssignedSetPieceRegion = string.Empty;
                }
            }
            else if (string.IsNullOrEmpty(arcState.AssignedSetPieceName)
                && !string.IsNullOrEmpty(stage.SetPieceSiteName))
            {
                arcState.AssignedSetPieceName = stage.SetPieceSiteName;
            }

            if (needZone)
                EnsureAssignedOpenZone(arcState, stage, arc);

            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.RefreshModernPin();
        }

        /// <summary>
        /// Resolve and persist <see cref="ModernQuestArcState.AssignedOpenZoneId"/> via
        /// thematic role/theme selection against the unified 64-zone library.
        /// </summary>
        void EnsureAssignedOpenZone(ModernQuestArcState arcState, ModernQuestStage stage, ModernQuestArc arc)
        {
            if (arcState == null || !string.IsNullOrEmpty(arcState.AssignedOpenZoneId))
                return;

            int stageIndex = 0;
            if (arc.Stages != null)
            {
                for (int i = 0; i < arc.Stages.Length; i++)
                {
                    if (arc.Stages[i].Id == stage.Id)
                    {
                        stageIndex = i;
                        break;
                    }
                }
            }

            bool preferNonCombat = InferPreferNonCombat(stage);
            string themeTag = InferQuestThemeTag(arc, stage);
            string roleTag = InferQuestRoleTag(arc, stage, stageIndex, preferNonCombat);

            OpenCampLayoutCatalog.OpenWorldZoneDto zone = OpenCampLayoutCatalog.PickZoneForQuestStage(
                arcState.ArcId,
                stage.Id,
                themeTag,
                roleTag,
                preferNonCombat);
            if (zone == null || string.IsNullOrEmpty(zone.id))
                return;

            arcState.AssignedOpenZoneId = zone.id;
            OpenCampLayoutCatalog.RecordZoneVisited(zone.id);

            if (string.IsNullOrEmpty(arcState.AssignedSetPieceName)
                && !string.IsNullOrEmpty(zone.displayName))
                arcState.AssignedSetPieceName = zone.displayName;
        }

        static bool InferPreferNonCombat(ModernQuestStage stage)
        {
            if (stage.RequiredFoes > 0)
                return false;
            if (!string.IsNullOrEmpty(stage.SetPieceId))
            {
                QuestSetPieceLayout layout;
                if (QuestSetPieceCatalog.TryGet(stage.SetPieceId, out layout) && layout != null)
                {
                    if (layout.Kind == QuestSetPieceKind.SocialInvestigation)
                        return true;
                    if (layout.Kind == QuestSetPieceKind.StrongholdBoss)
                        return false;
                }
            }
            return stage.RequireTalkNpc && stage.RequiredFoes == 0 && !stage.IsCombatHint;
        }

        /// <summary>
        /// Map arc/stage structural keywords onto a canonical open-zone theme tag (zero spoilers).
        /// </summary>
        public static string InferQuestThemeTag(ModernQuestArc arc, ModernQuestStage stage)
        {
            if (InferPreferNonCombat(stage))
                return OpenCampLayoutCatalog.ThemeTagNoncombatSocial;

            string hay = ((arc.Id ?? string.Empty) + " "
                + (arc.Title ?? string.Empty) + " "
                + (stage.Title ?? string.Empty) + " "
                + (stage.Body ?? string.Empty)).ToLowerInvariant();

            if (ContainsAnyKeyword(hay,
                "spire", "vigil", "pact", "coven", "seer", "starfall", "ward", "ritual",
                "cult", "arcane", "shrine", "prophecy", "oracle"))
            {
                return ContainsAnyKeyword(hay, "lich", "pale", "necromanc", "bone", "grave")
                    ? OpenCampLayoutCatalog.ThemeTagNecromancer
                    : OpenCampLayoutCatalog.ThemeTagCultistArcane;
            }

            if (ContainsAnyKeyword(hay,
                "lich", "pale", "ghost", "barrow", "crypt", "hollow", "ash", "elegy",
                "grave", "wraith", "bone"))
                return OpenCampLayoutCatalog.ThemeTagUndeadBarrow;

            if (ContainsAnyKeyword(hay,
                "forged", "heist", "smuggl", "mimic", "guild", "debt", "coin", "broker",
                "whispering", "shadow", "ledger", "toll"))
            {
                return ContainsAnyKeyword(hay, "smuggl", "toll", "ledger", "broker")
                    ? OpenCampLayoutCatalog.ThemeTagSmuggler
                    : OpenCampLayoutCatalog.ThemeTagSyndicateThief;
            }

            if (ContainsAnyKeyword(hay,
                "crown", "heir", "throne", "herald", "banner", "knight", "order", "watch",
                "garrison", "dragon", "lineage", "citadel"))
            {
                return ContainsAnyKeyword(hay, "watch", "garrison", "border", "citadel")
                    ? OpenCampLayoutCatalog.ThemeTagBorderFort
                    : OpenCampLayoutCatalog.ThemeTagNobleKnight;
            }

            if (ContainsAnyKeyword(hay,
                "wyrm", "frost", "cinder", "beast", "hound", "hunt", "fang", "claw", "wild", "crag"))
            {
                return ContainsAnyKeyword(hay, "hunt", "hound", "hunter")
                    ? OpenCampLayoutCatalog.ThemeTagHunter
                    : OpenCampLayoutCatalog.ThemeTagWildBeast;
            }

            return OpenCampLayoutCatalog.ThemeTagBanditRaider;
        }

        /// <summary>
        /// Select preferred open-zone role for a quest stage (camp / outpost / tall landmark / noncombat).
        /// </summary>
        public static string InferQuestRoleTag(
            ModernQuestArc arc,
            ModernQuestStage stage,
            int stageIndex,
            bool preferNonCombat)
        {
            if (preferNonCombat)
                return OpenCampLayoutCatalog.RoleTagNoncombatSite;

            bool stronghold = false;
            if (!string.IsNullOrEmpty(stage.SetPieceId))
            {
                QuestSetPieceLayout layout;
                if (QuestSetPieceCatalog.TryGet(stage.SetPieceId, out layout) && layout != null)
                    stronghold = layout.Kind == QuestSetPieceKind.StrongholdBoss;
            }

            bool climax = false;
            if (arc.Stages != null && arc.Stages.Length > 0)
                climax = stageIndex >= arc.Stages.Length - 1;

            if (stronghold
                || (arc.Tier == ModernQuestTier.Epic && stageIndex >= 1)
                || climax)
                return OpenCampLayoutCatalog.RoleTagTallLandmarkBoss;

            if (stageIndex == 0 && arc.Tier == ModernQuestTier.Small)
                return OpenCampLayoutCatalog.RoleTagSmallCamp;

            return OpenCampLayoutCatalog.RoleTagFortifiedOutpost;
        }

        static bool ContainsAnyKeyword(string haystack, params string[] needles)
        {
            if (string.IsNullOrEmpty(haystack) || needles == null)
                return false;
            for (int i = 0; i < needles.Length; i++)
            {
                if (!string.IsNullOrEmpty(needles[i]) && haystack.Contains(needles[i]))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Pick a real nearby dungeon in the current region and reveal it on the Travel Map.
        /// Backwards compatible — older saves simply get an assignment the next time a dungeon stage begins.
        /// </summary>
        void EnsureAssignedDungeon(ModernQuestArcState arcState, ModernQuestStage stage, ModernQuestArc arc)
        {
            if (arcState == null)
                return;
            if (!string.IsNullOrEmpty(arcState.AssignedDungeonName))
                return;

            int foes;
            bool needsDungeon;
            GetEffectiveRequirements(stage, arc, out foes, out needsDungeon, out _, out _, out _, out _);
            bool wantsDungeon = needsDungeon
                || stage.IsDungeonHint
                || StageUsesPhysicalActionBranching(stage, arc);
            if (!wantsDungeon)
                return;

            string regionName;
            string dungeonName;
            if (!TryPickNearbyDungeon(stage, arc, out regionName, out dungeonName))
                return;

            arcState.AssignedDungeonRegion = regionName;
            arcState.AssignedDungeonName = dungeonName;

            try
            {
                if (GameManager.Instance != null
                    && GameManager.Instance.PlayerGPS != null
                    && !string.IsNullOrEmpty(regionName)
                    && !string.IsNullOrEmpty(dungeonName))
                {
                    GameManager.Instance.PlayerGPS.DiscoverLocation(regionName, dungeonName);
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("DynamicQuestDirector: DiscoverLocation failed — " + ex.Message);
            }

            if (ModernQuestStateStore.Instance != null)
                ModernQuestStateStore.Instance.Save();
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.RefreshModernPin();
        }

        static bool TryPickNearbyDungeon(
            ModernQuestStage stage,
            ModernQuestArc arc,
            out string regionName,
            out string dungeonName)
        {
            int unusedMapId;
            int unusedRegionIndex;
            var theme = InferStageDungeonTheme(stage, arc);
            DFPosition nearPixel = default(DFPosition);
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                    nearPixel = GameManager.Instance.PlayerGPS.CurrentMapPixel;
            }
            catch { /* GPS mid-transition */ }

            int regionIndex = 0;
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                    regionIndex = GameManager.Instance.PlayerGPS.CurrentRegionIndex;
            }
            catch { /* GPS mid-transition */ }

            return TryPickNearbyDungeon(
                regionIndex, null, theme, nearPixel,
                out regionName, out dungeonName, out unusedMapId, out unusedRegionIndex);
        }

        /// <summary>
        /// Pick a real nearby dungeon/cave/ruin/crypt in a region, preferring theme-matched sites
        /// closest to <paramref name="nearPixel"/> (Living Iliac Bay / contract board shared picker).
        /// </summary>
        static bool TryPickNearbyDungeon(
            int regionIndex,
            string preferredRegionName,
            QuestEntranceAlignment.EntranceTheme theme,
            DFPosition nearPixel,
            out string regionName,
            out string dungeonName,
            out int dungeonMapId,
            out int resolvedRegionIndex)
        {
            regionName = null;
            dungeonName = null;
            dungeonMapId = 0;
            resolvedRegionIndex = regionIndex;
            try
            {
                if (DaggerfallUnity.Instance == null || DaggerfallUnity.Instance.ContentReader == null)
                    return false;

                DFRegion region = DaggerfallUnity.Instance.ContentReader.MapFileReader.GetRegion(regionIndex);
                if (region.LocationCount <= 0 || region.MapTable == null || region.MapNames == null)
                    return false;

                regionName = preferredRegionName;
                if (string.IsNullOrEmpty(regionName))
                {
                    try
                    {
                        if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                            regionName = GameManager.Instance.PlayerGPS.CurrentRegionName;
                    }
                    catch { /* GPS mid-transition */ }
                }
                if (string.IsNullOrEmpty(regionName))
                    regionName = region.Name;

                DFRegion.DungeonTypes[] preferred = QuestEntranceAlignment.PreferredDungeonTypesForTheme(theme);

                int bestIndex = -1;
                int fallbackIndex = -1;

                for (int i = 0; i < region.LocationCount; i++)
                {
                    DFRegion.LocationTypes locType = region.MapTable[i].LocationType;
                    if (locType != DFRegion.LocationTypes.DungeonKeep
                        && locType != DFRegion.LocationTypes.DungeonLabyrinth
                        && locType != DFRegion.LocationTypes.DungeonRuin
                        && locType != DFRegion.LocationTypes.Graveyard)
                        continue;

                    if (fallbackIndex < 0)
                        fallbackIndex = i;

                    bool typeOk = preferred == null || preferred.Length == 0;
                    if (!typeOk)
                    {
                        DFRegion.DungeonTypes dungType = region.MapTable[i].DungeonType;
                        for (int p = 0; p < preferred.Length; p++)
                        {
                            if (preferred[p] == dungType)
                            {
                                typeOk = true;
                                break;
                            }
                        }
                    }
                    if (!typeOk)
                        continue;

                    // Prefer closer sites when map pixels are available.
                    if (bestIndex < 0)
                    {
                        bestIndex = i;
                        continue;
                    }

                    try
                    {
                        DFPosition cand = MapsFile.LongitudeLatitudeToMapPixel(
                            region.MapTable[i].Longitude, region.MapTable[i].Latitude);
                        DFPosition bestPos = MapsFile.LongitudeLatitudeToMapPixel(
                            region.MapTable[bestIndex].Longitude, region.MapTable[bestIndex].Latitude);
                        int candDist = (cand.X - nearPixel.X) * (cand.X - nearPixel.X)
                            + (cand.Y - nearPixel.Y) * (cand.Y - nearPixel.Y);
                        int bestDist = (bestPos.X - nearPixel.X) * (bestPos.X - nearPixel.X)
                            + (bestPos.Y - nearPixel.Y) * (bestPos.Y - nearPixel.Y);
                        if (candDist < bestDist)
                            bestIndex = i;
                    }
                    catch
                    {
                        // Keep current best.
                    }
                }

                int pick = bestIndex >= 0 ? bestIndex : fallbackIndex;
                if (pick < 0 || pick >= region.MapNames.Length)
                    return false;

                dungeonName = region.MapNames[pick];
                dungeonMapId = region.MapTable[pick].MapId;
                resolvedRegionIndex = regionIndex;
                return !string.IsNullOrEmpty(dungeonName);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("DynamicQuestDirector: TryPickNearbyDungeon failed — " + ex.Message);
                return false;
            }
        }

        static QuestEntranceAlignment.EntranceTheme InferStageDungeonTheme(ModernQuestStage stage)
        {
            return InferStageDungeonTheme(stage, default(ModernQuestArc));
        }

        static QuestEntranceAlignment.EntranceTheme InferStageDungeonTheme(ModernQuestStage stage, ModernQuestArc arc)
        {
            var theme = QuestEntranceAlignment.InferThemeFromStage(stage);
            if (theme != QuestEntranceAlignment.EntranceTheme.None)
                return theme;
            if (!string.IsNullOrEmpty(arc.Title) || !string.IsNullOrEmpty(arc.HookToast))
            {
                theme = QuestEntranceAlignment.InferThemeFromText(
                    (arc.Title ?? string.Empty) + " " + (arc.HookToast ?? string.Empty));
            }
            return theme;
        }

        public void ChooseOption(string arcId, ModernQuestChoice choice)
        {
            ApplyChoice(arcId, choice);
        }

        /// <summary>
        /// Push the Quest Completed overlay after the caller has closed any choice UI.
        /// Safe to call with null (no-op).
        /// </summary>
        public static void ShowQuestCompletedOverlay(ModernQuestCompletionSummary summary)
        {
            if (summary == null || DaggerfallUI.UIManager == null)
                return;
            DaggerfallUI.UIManager.PushWindow(
                new ModernQuestCompletedWindow(DaggerfallUI.UIManager, summary));
        }

        static bool IsNightNow()
        {
            return DaggerfallUnity.Instance != null
                && DaggerfallUnity.Instance.WorldTime != null
                && DaggerfallUnity.Instance.WorldTime.Now.IsNight;
        }

        #endregion

        #region Discovery (organic, missable)

        bool CanFireNewArcHook()
        {
            return (Time.unscaledTime - lastArcHookRealtime) >= ArcHookCooldownSeconds;
        }

        /// <summary>Public entry for diegetic world-find discovery prompts.</summary>
        public bool TryDiscoverArc(string arcId, string discoveryToast = null)
        {
            string prompt = discoveryToast;
            if (string.IsNullOrEmpty(prompt))
            {
                ModernQuestArc def;
                if (ModernQuestCatalog.TryGetArc(arcId, out def) && !string.IsNullOrEmpty(def.HookToast))
                    prompt = def.HookToast;
                if (string.IsNullOrEmpty(prompt) && ModernQuestCatalog.TryGetArc(arcId, out def))
                    prompt = def.Title;
            }
            return OfferArcDiscovery(arcId, prompt);
        }

        /// <summary>
        /// Opens an explicit accept/decline discovery note — never silently starts an arc,
        /// never adds to the Quest Journal until the player accepts.
        /// </summary>
        public bool OfferArcDiscovery(string arcId, string promptBody)
        {
            if (ModernQuestStateStore.Instance == null || string.IsNullOrEmpty(arcId))
                return false;
            if (IsArcStartedOrDone(arcId))
                return false;
            if (ModernQuestStateStore.Instance.HasTriggeredHook("declined_" + arcId))
                return false;
            if (ModernQuestStateStore.Instance.HasTriggeredHook("offered_" + arcId))
                return false;
            if (!CanFireNewArcHook())
                return false;

            ModernQuestArc def;
            if (!ModernQuestCatalog.TryGetArc(arcId, out def))
                return false;

            // Mark offered only — lead_ / journal entry happens on explicit accept (BeginArc).
            ModernQuestStateStore.Instance.MarkHook("offered_" + arcId);
            ModernQuestStateStore.Instance.Save();
            lastArcHookRealtime = Time.unscaledTime;

            string body = !string.IsNullOrEmpty(promptBody) ? promptBody : def.HookToast;
            if (string.IsNullOrEmpty(body))
                body = !string.IsNullOrEmpty(def.TalkRumorLine) ? def.TalkRumorLine : def.Title;
            if (string.IsNullOrEmpty(body))
                body = "Something in the Iliac Bay tugs at your attention.";

            if (DaggerfallUI.UIManager != null)
                DaggerfallUI.UIManager.PushWindow(new ModernDiscoveryOfferWindow(DaggerfallUI.UIManager, arcId, body));
            return true;
        }

        void TryNightWalkDiscovery()
        {
            if (!CanFireNewArcHook() || !IsNightNow())
                return;
            if (GameManager.Instance.PlayerGPS == null || !GameManager.Instance.PlayerGPS.IsPlayerInTown())
                return;
            if (GameManager.Instance.IsPlayerInside)
                return;

            // Missable night prowls — only if player is actually walking town at night
            if (!IsArcStartedOrDone("midnight_taken") && Random.value < 0.12f)
            {
                OfferArcDiscovery("midnight_taken", null);
                return;
            }
            if (!IsArcStartedOrDone("sleepwalker_bell") && Random.value < 0.10f)
            {
                OfferArcDiscovery("sleepwalker_bell", null);
                return;
            }
            if (!IsArcStartedOrDone("lucky_dice") && Random.value < 0.08f)
            {
                OfferArcDiscovery("lucky_dice", null);
                return;
            }
            if (!IsArcStartedOrDone("court_of_crows") && Random.value < 0.06f)
            {
                OfferArcDiscovery("court_of_crows", null);
                return;
            }
            if (!IsArcStartedOrDone("silent_spire") && Random.value < 0.05f)
            {
                OfferArcDiscovery("silent_spire", null);
                return;
            }
            // Wave 2 night hooks
            if (!IsArcStartedOrDone("herald_war") && Random.value < 0.07f)
            {
                OfferArcDiscovery("herald_war", null);
                return;
            }
            if (!IsArcStartedOrDone("vampire_boutique") && Random.value < 0.08f)
            {
                OfferArcDiscovery("vampire_boutique", null);
                return;
            }
            if (!IsArcStartedOrDone("werewolf_judge") && Random.value < 0.06f)
            {
                OfferArcDiscovery("werewolf_judge", null);
                return;
            }
            if (!IsArcStartedOrDone("fairy_ring") && Random.value < 0.09f)
            {
                OfferArcDiscovery("fairy_ring", null);
                return;
            }
            if (!IsArcStartedOrDone("frost_courier") && Random.value < 0.07f)
            {
                OfferArcDiscovery("frost_courier", null);
                return;
            }
            if (!IsArcStartedOrDone("midnight_duel") && Random.value < 0.06f)
                OfferArcDiscovery("midnight_duel", null);
        }

        void TryBuildingDiscovery(DFLocation.BuildingTypes buildingType)
        {
            if (!CanFireNewArcHook())
                return;

            switch (buildingType)
            {
                case DFLocation.BuildingTypes.Tavern:
                    ModernQuestStateStore.Instance.Data.FirstTavernVisited = true;
                    if (!IsArcStartedOrDone("ash_crowned"))
                    { OfferArcDiscovery("ash_crowned", null); return; }
                    if (!IsArcStartedOrDone("rigged_brawl") && Random.value < 0.35f)
                    { OfferArcDiscovery("rigged_brawl", null); return; }
                    if (!IsArcStartedOrDone("moonlit_pack") && Random.value < 0.2f)
                    { OfferArcDiscovery("moonlit_pack", null); return; }
                    if (!IsArcStartedOrDone("haunted_lighthouse") && Random.value < 0.22f)
                    { OfferArcDiscovery("haunted_lighthouse", null); return; }
                    if (!IsArcStartedOrDone("runaway_noble") && Random.value < 0.2f)
                    { OfferArcDiscovery("runaway_noble", null); return; }
                    if (!IsArcStartedOrDone("frost_courier") && IsNightNow() && Random.value < 0.25f)
                    { OfferArcDiscovery("frost_courier", null); return; }
                    break;
                case DFLocation.BuildingTypes.Alchemist:
                    if (!IsArcStartedOrDone("alchemist_feud"))
                    { OfferArcDiscovery("alchemist_feud", null); return; }
                    if (!IsArcStartedOrDone("poisoned_well") && Random.value < 0.4f)
                    { OfferArcDiscovery("poisoned_well", null); return; }
                    if (!IsArcStartedOrDone("escaped_slime") && Random.value < 0.3f)
                    { OfferArcDiscovery("escaped_slime", null); return; }
                    break;
                case DFLocation.BuildingTypes.Temple:
                    if (!IsArcStartedOrDone("hollow_vigil") && Random.value < 0.25f)
                    { OfferArcDiscovery("hollow_vigil", null); return; }
                    if (!IsArcStartedOrDone("singing_anvil") && Random.value < 0.3f)
                    { OfferArcDiscovery("singing_anvil", null); return; }
                    if (!IsArcStartedOrDone("sleepwalker_bell") && IsNightNow())
                    { OfferArcDiscovery("sleepwalker_bell", null); return; }
                    if (!IsArcStartedOrDone("frost_wyrm") && Random.value < 0.18f)
                    { OfferArcDiscovery("frost_wyrm", null); return; }
                    if (!IsArcStartedOrDone("mute_oracle") && Random.value < 0.28f)
                    { OfferArcDiscovery("mute_oracle", null); return; }
                    if (!IsArcStartedOrDone("herald_war") && Random.value < 0.15f)
                    { OfferArcDiscovery("herald_war", null); return; }
                    break;
                case DFLocation.BuildingTypes.Library:
                case DFLocation.BuildingTypes.Bookseller:
                    if (!IsArcStartedOrDone("silent_spire") && Random.value < 0.35f)
                    { OfferArcDiscovery("silent_spire", null); return; }
                    if (!IsArcStartedOrDone("forged_heir"))
                    { OfferArcDiscovery("forged_heir", null); return; }
                    if (!IsArcStartedOrDone("clockwork_bird") && ModernQuestStateStore.Instance.HasTriggeredHook("relic_clockwork_bird"))
                    { OfferArcDiscovery("clockwork_bird", null); return; }
                    if (!IsArcStartedOrDone("blind_seers") && Random.value < 0.22f)
                    { OfferArcDiscovery("blind_seers", null); return; }
                    if (!IsArcStartedOrDone("memory_thief") && Random.value < 0.25f)
                    { OfferArcDiscovery("memory_thief", null); return; }
                    if (!IsArcStartedOrDone("ghost_love_letter") && Random.value < 0.22f)
                    { OfferArcDiscovery("ghost_love_letter", null); return; }
                    if (!IsArcStartedOrDone("frost_wyrm") && Random.value < 0.15f)
                    { OfferArcDiscovery("frost_wyrm", null); return; }
                    break;
                case DFLocation.BuildingTypes.GuildHall:
                    if (!IsArcStartedOrDone("stray_familiar"))
                    { OfferArcDiscovery("stray_familiar", null); return; }
                    if (!IsArcStartedOrDone("stolen_grimoire") && Random.value < 0.4f)
                    { OfferArcDiscovery("stolen_grimoire", null); return; }
                    if (!IsArcStartedOrDone("glass_conspiracy") && Random.value < 0.25f)
                    { OfferArcDiscovery("glass_conspiracy", null); return; }
                    if (!IsArcStartedOrDone("blind_seers") && Random.value < 0.2f)
                    { OfferArcDiscovery("blind_seers", null); return; }
                    if (!IsArcStartedOrDone("midnight_duel") && IsNightNow() && Random.value < 0.3f)
                    { OfferArcDiscovery("midnight_duel", null); return; }
                    break;
                case DFLocation.BuildingTypes.Bank:
                case DFLocation.BuildingTypes.Palace:
                    if (!IsArcStartedOrDone("forged_heir") && Random.value < 0.4f)
                    { OfferArcDiscovery("forged_heir", null); return; }
                    if (!IsArcStartedOrDone("cursed_ledger"))
                    { OfferArcDiscovery("cursed_ledger", null); return; }
                    if (!IsArcStartedOrDone("pale_sovereign") && Random.value < 0.3f)
                    { OfferArcDiscovery("pale_sovereign", null); return; }
                    if (!IsArcStartedOrDone("doppel_magistrate") && Random.value < 0.28f)
                    { OfferArcDiscovery("doppel_magistrate", null); return; }
                    if (!IsArcStartedOrDone("bank_gargoyle") && buildingType == DFLocation.BuildingTypes.Bank)
                    { OfferArcDiscovery("bank_gargoyle", null); return; }
                    if (!IsArcStartedOrDone("haunted_strongbox") && buildingType == DFLocation.BuildingTypes.Bank && Random.value < 0.3f)
                    { OfferArcDiscovery("haunted_strongbox", null); return; }
                    if (!IsArcStartedOrDone("werewolf_judge") && buildingType == DFLocation.BuildingTypes.Palace && IsNightNow())
                    { OfferArcDiscovery("werewolf_judge", null); return; }
                    break;
                case DFLocation.BuildingTypes.PawnShop:
                    if (!IsArcStartedOrDone("lost_locket"))
                    { OfferArcDiscovery("lost_locket", null); return; }
                    if (!IsArcStartedOrDone("smugglers_cellar") && Random.value < 0.35f)
                    { OfferArcDiscovery("smugglers_cellar", null); return; }
                    if (!IsArcStartedOrDone("spirit_forge") && Random.value < 0.2f)
                    { OfferArcDiscovery("spirit_forge", null); return; }
                    if (!IsArcStartedOrDone("talking_skull") && Random.value < 0.28f)
                    { OfferArcDiscovery("talking_skull", null); return; }
                    break;
                case DFLocation.BuildingTypes.GemStore:
                    if (!IsArcStartedOrDone("spirit_forge") && Random.value < 0.3f)
                    { OfferArcDiscovery("spirit_forge", null); return; }
                    if (!IsArcStartedOrDone("cursed_wedding_ring"))
                    { OfferArcDiscovery("cursed_wedding_ring", null); return; }
                    break;
                case DFLocation.BuildingTypes.ClothingStore:
                    if (!IsArcStartedOrDone("vampire_boutique") && IsNightNow())
                    { OfferArcDiscovery("vampire_boutique", null); return; }
                    if (!IsArcStartedOrDone("cursed_mirror") && Random.value < 0.35f)
                    { OfferArcDiscovery("cursed_mirror", null); return; }
                    break;
                case DFLocation.BuildingTypes.WeaponSmith:
                case DFLocation.BuildingTypes.Armorer:
                    if (!IsArcStartedOrDone("singing_anvil"))
                    { OfferArcDiscovery("singing_anvil", null); return; }
                    if (!IsArcStartedOrDone("singing_sword") && buildingType == DFLocation.BuildingTypes.WeaponSmith)
                    { OfferArcDiscovery("singing_sword", null); return; }
                    if (!IsArcStartedOrDone("dwemer_spider") && Random.value < 0.3f)
                    { OfferArcDiscovery("dwemer_spider", null); return; }
                    if (!IsArcStartedOrDone("orc_banner") && buildingType == DFLocation.BuildingTypes.Armorer && Random.value < 0.28f)
                    { OfferArcDiscovery("orc_banner", null); return; }
                    break;
                case DFLocation.BuildingTypes.GeneralStore:
                    if (!IsArcStartedOrDone("smugglers_cellar") && Random.value < 0.25f)
                    { OfferArcDiscovery("smugglers_cellar", null); return; }
                    if (!IsArcStartedOrDone("plague_crow") && Random.value < 0.28f)
                    { OfferArcDiscovery("plague_crow", null); return; }
                    if (!IsArcStartedOrDone("giant_heirloom") && Random.value < 0.22f)
                    { OfferArcDiscovery("giant_heirloom", null); return; }
                    break;
            }

            if (IsHouseBuilding(buildingType))
            {
                // Occasional unsuspecting interior finds (~12%), long cooldown via CanFireNewArcHook.
                if (Random.value > 0.12f)
                    return;

                string[] houseLeads =
                {
                    "hollow_vigil",
                    "stolen_grimoire",
                    "spirit_forge",
                    "underground_pit",
                    "cursed_portrait",
                    "counterfeit_press",
                    "escaped_slime",
                };
                List<string> available = new List<string>(houseLeads.Length);
                for (int i = 0; i < houseLeads.Length; i++)
                {
                    if (!IsArcStartedOrDone(houseLeads[i])
                        && !ModernQuestStateStore.Instance.HasTriggeredHook("declined_" + houseLeads[i]))
                        available.Add(houseLeads[i]);
                }
                if (available.Count == 0)
                    return;

                string pick = available[Random.Range(0, available.Count)];
                string prompt = null;
                ModernQuestArc def;
                if (ModernQuestCatalog.TryGetArc(pick, out def))
                {
                    if (!string.IsNullOrEmpty(def.TalkRumorLine))
                        prompt = def.TalkRumorLine;
                    else if (!string.IsNullOrEmpty(def.HookToast))
                        prompt = def.HookToast;
                    else
                        prompt = "A quiet house holds something unfinished: " + def.Title + ".";
                }
                OfferArcDiscovery(pick, prompt);
            }
        }

        void TryRestDiscovery()
        {
            if (!CanFireNewArcHook())
                return;
            bool inTown = GameManager.Instance.PlayerGPS != null && GameManager.Instance.PlayerGPS.IsPlayerInTown();
            bool inTavern = GameManager.Instance.PlayerEnterExit != null && GameManager.Instance.PlayerEnterExit.IsPlayerInsideTavern;
            if (!inTown && !inTavern)
                return;

            // Rest discoveries stay rare atmospheric finds — epic Talk arcs are conversation-first.
            if (!IsArcStartedOrDone("moonlit_pack") && Random.value < 0.12f)
            {
                OfferArcDiscovery("moonlit_pack", null);
                return;
            }
            if (!IsArcStartedOrDone("oath_of_the_sky") && Random.value < 0.08f)
                OfferArcDiscovery("oath_of_the_sky", null);
        }

        void TryRelicDropDiscovery()
        {
            if (!GameManager.Instance.IsPlayerInsideDungeon)
                return;
            // Starter dungeon: never flood the player with random relic quests.
            if (ModernQuestStateStore.IsInPrivateersHold())
                return;
            if ((Time.unscaledTime - lastRelicDropRealtime) < RelicDropCooldownSeconds)
                return;
            if (!CanFireNewArcHook())
                return;

            float chance = Random.Range(RelicDropChanceMin, RelicDropChanceMax);
            if (Random.value > chance)
                return;

            // Pick a not-yet-started relic hook
            var candidates = new List<RelicHook>(RelicHooks.Length);
            for (int i = 0; i < RelicHooks.Length; i++)
            {
                if (!IsArcStartedOrDone(RelicHooks[i].ArcId))
                    candidates.Add(RelicHooks[i]);
            }
            if (candidates.Count == 0)
                return;

            RelicHook pick = candidates[Random.Range(0, candidates.Count)];
            lastRelicDropRealtime = Time.unscaledTime;
            ModernQuestStateStore.Instance.MarkHook("relic_" + pick.ArcId);
            string relicPrompt = string.Format(
                "Among the spoils lies a {0}. Its markings tug at something unfinished.",
                pick.RelicName);
            // Diegetic discovery note only — no HUD toast spam.
            OfferArcDiscovery(pick.ArcId, relicPrompt);
        }

        void ApplyBuildingToActiveStages(DFLocation.BuildingTypes buildingType)
        {
            if (ModernQuestStateStore.Instance == null)
                return;
            bool night = IsNightNow();
            bool dirty = false;
            var arcs = ModernQuestStateStore.Instance.Data.Arcs;
            if (arcs == null)
                return;

            for (int i = 0; i < arcs.Count; i++)
            {
                ModernQuestArcState state = arcs[i];
                if (state == null || state.Completed)
                    continue;
                if (string.IsNullOrEmpty(state.StageId) || state.StageId == "locked" || state.StageId == "done")
                    continue;

                ModernQuestArc def;
                ModernQuestStage stage;
                if (!ModernQuestCatalog.TryGetArc(state.ArcId, out def))
                    continue;
                if (!ModernQuestCatalog.TryGetStage(def, state.StageId, out stage))
                    continue;

                int foes;
                bool needsDungeon;
                DFLocation.BuildingTypes needBuilding;
                bool needHouse;
                bool needTalk;
                bool needRest;
                GetEffectiveRequirements(stage, def, out foes, out needsDungeon,
                    out needBuilding, out needHouse, out needTalk, out needRest);

                bool buildingMatch = false;
                if (needHouse && (IsHouseBuilding(buildingType)
                    || (GameManager.Instance.PlayerEnterExit != null && GameManager.Instance.PlayerEnterExit.IsPlayerInsideResidence)))
                    buildingMatch = true;
                else if (needBuilding != DFLocation.BuildingTypes.None
                    && BuildingsSoftMatch(needBuilding, buildingType))
                    buildingMatch = true;

                if (!buildingMatch)
                    continue;

                if (stage.RequireNight && !night)
                    continue;

                if (!state.StageBuildingMet)
                {
                    state.StageBuildingMet = true;
                    dirty = true;
                }
                if (stage.RequireNight && !state.StageNightMet)
                {
                    state.StageNightMet = true;
                    dirty = true;
                }
            }

            if (dirty)
            {
                ModernQuestStateStore.Instance.Save();
                EvaluateStageObjectives();
                if (QuestPinStore.Instance != null)
                    QuestPinStore.Instance.RefreshModernPin();
            }
        }

        /// <summary>
        /// Satisfy RequireTalkNpc only after the player asks a topic and receives an answer.
        /// Role-filtered: building/role context must match the stage when a preferred building is set.
        /// </summary>
        public void NotifyNpcTalkAnswered()
        {
            ApplyTalkToActiveStages();
        }

        void ApplyTalkToActiveStages()
        {
            if (ModernQuestStateStore.Instance == null)
                return;
            bool night = IsNightNow();
            bool dirty = false;
            var arcs = ModernQuestStateStore.Instance.Data.Arcs;
            if (arcs == null)
                return;

            OrganicTalkBucket bucket = OrganicTalkDiscovery.ResolveContextBucket();

            for (int i = 0; i < arcs.Count; i++)
            {
                ModernQuestArcState state = arcs[i];
                if (state == null || state.Completed)
                    continue;
                if (string.IsNullOrEmpty(state.StageId) || state.StageId == "locked" || state.StageId == "done")
                    continue;

                ModernQuestArc def;
                ModernQuestStage stage;
                if (!ModernQuestCatalog.TryGetArc(state.ArcId, out def))
                    continue;
                if (!ModernQuestCatalog.TryGetStage(def, state.StageId, out stage))
                    continue;

                int foes;
                bool needsDungeon;
                DFLocation.BuildingTypes needBuilding;
                bool needHouse;
                bool needTalk;
                bool needRest;
                GetEffectiveRequirements(stage, def, out foes, out needsDungeon,
                    out needBuilding, out needHouse, out needTalk, out needRest);

                // Physical-action investigation branch: role-matching talk advances immediately.
                if (StageUsesPhysicalActionBranching(stage, def))
                {
                    if (!TalkContextMatchesStage(stage, def, needBuilding, needHouse, bucket))
                        continue;
                    if (stage.RequireNight && !night)
                        continue;
                    if (TryApplyInvestigationBranch(state.ArcId, stage, def))
                    {
                        dirty = true;
                        continue;
                    }
                }

                if (!needTalk && !stage.RequireTalkNpc)
                    continue;
                if (stage.RequireNight && !night)
                    continue;
                if (!TalkContextMatchesStage(stage, def, needBuilding, needHouse, bucket))
                    continue;

                if (!state.StageTalkMet)
                {
                    state.StageTalkMet = true;
                    dirty = true;
                }
                if (stage.RequireNight && !state.StageNightMet)
                {
                    state.StageNightMet = true;
                    dirty = true;
                }
            }

            if (dirty)
            {
                ModernQuestStateStore.Instance.Save();
                EvaluateStageObjectives();
                if (QuestPinStore.Instance != null)
                    QuestPinStore.Instance.RefreshModernPin();
            }
        }

        static bool TalkContextMatchesStage(
            ModernQuestStage stage,
            ModernQuestArc arc,
            DFLocation.BuildingTypes needBuilding,
            bool needHouse,
            OrganicTalkBucket bucket)
        {
            // No preferred building — any answered talk counts (legacy).
            if (needBuilding == DFLocation.BuildingTypes.None && !needHouse)
                return true;

            PlayerEnterExit pee = GameManager.Instance != null ? GameManager.Instance.PlayerEnterExit : null;
            if (pee != null && pee.IsPlayerInsideBuilding)
            {
                DFLocation.BuildingTypes here = DFLocation.BuildingTypes.None;
                try { here = pee.BuildingType; }
                catch { here = DFLocation.BuildingTypes.None; }

                if (needHouse && (IsHouseBuilding(here) || pee.IsPlayerInsideResidence))
                    return true;
                if (needBuilding != DFLocation.BuildingTypes.None && BuildingsSoftMatch(needBuilding, here))
                    return true;
            }

            // Faction / bucket soft match when not inside the exact building.
            if (needBuilding == DFLocation.BuildingTypes.Temple)
                return bucket == OrganicTalkBucket.Temple;
            if (needBuilding == DFLocation.BuildingTypes.GuildHall
                || needBuilding == DFLocation.BuildingTypes.Library
                || needBuilding == DFLocation.BuildingTypes.Bookseller)
                return bucket == OrganicTalkBucket.GuildOrScholar;
            if (needBuilding == DFLocation.BuildingTypes.Palace
                || needBuilding == DFLocation.BuildingTypes.Bank)
                return bucket == OrganicTalkBucket.CourtOrWealth;
            if (needBuilding == DFLocation.BuildingTypes.Tavern)
                return bucket == OrganicTalkBucket.Tavern || bucket == OrganicTalkBucket.StreetLocal;

            if (arc.TalkBuckets != null)
            {
                for (int i = 0; i < arc.TalkBuckets.Length; i++)
                {
                    if (arc.TalkBuckets[i] == bucket)
                        return true;
                }
            }
            return bucket == OrganicTalkBucket.StreetLocal;
        }

        /// <summary>
        /// Called when the player presses A on a spawned physical quest clue.
        /// If the arc is still only a Heard Rumor, organically begins it first.
        /// Advances investigation branches or marks building/talk gates as met.
        /// </summary>
        /// <summary>Mark the outdoor set-piece camp NPC as spoken-to and re-evaluate stage gates.</summary>
        public void NotifySetPieceNpcMet(string arcId, string stageId)
        {
            if (ModernQuestStateStore.Instance == null || string.IsNullOrEmpty(arcId))
                return;
            var state = ModernQuestStateStore.Instance.GetOrCreateArc(arcId);
            if (state.Completed || state.StageId != stageId)
                return;
            if (state.StageSetPieceNpcMet)
                return;
            state.StageSetPieceNpcMet = true;
            ModernQuestStateStore.Instance.Save();
            EvaluateStageObjectives();
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.RefreshModernPin();
        }

        /// <summary>Increment outdoor set-piece activity progress and re-evaluate stage gates.</summary>
        public void NotifySetPieceActivityDone(string arcId, string stageId)
        {
            if (ModernQuestStateStore.Instance == null || string.IsNullOrEmpty(arcId))
                return;
            var state = ModernQuestStateStore.Instance.GetOrCreateArc(arcId);
            if (state.Completed || state.StageId != stageId)
                return;
            state.StageSetPieceActivitiesDone++;
            ModernQuestStateStore.Instance.Save();
            EvaluateStageObjectives();
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.RefreshModernPin();
        }

        /// <summary>Mark the outdoor set-piece boss slain and unlock the stage completion flow.</summary>
        public void NotifySetPieceBossSlain(string arcId, string stageId)
        {
            if (ModernQuestStateStore.Instance == null || string.IsNullOrEmpty(arcId))
                return;
            var state = ModernQuestStateStore.Instance.GetOrCreateArc(arcId);
            if (state.Completed || state.StageId != stageId)
                return;
            if (state.StageSetPieceBossSlain)
                return;
            state.StageSetPieceBossSlain = true;
            ModernQuestStateStore.Instance.Save();
            EvaluateStageObjectives();
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.RefreshModernPin();
        }

        /// <summary>Find the first active arc stage that uses an outdoor Quest Set-Piece.</summary>
        public static bool TryGetActiveSetPieceStage(
            out ModernQuestArcState arcState,
            out ModernQuestArc arc,
            out ModernQuestStage stage)
        {
            arcState = null;
            arc = default(ModernQuestArc);
            stage = default(ModernQuestStage);
            if (ModernQuestStateStore.Instance == null || ModernQuestStateStore.Instance.Data.Arcs == null)
                return false;
            var arcs = ModernQuestStateStore.Instance.Data.Arcs;
            for (int i = 0; i < arcs.Count; i++)
            {
                ModernQuestArcState state = arcs[i];
                if (state == null || state.Completed)
                    continue;
                if (string.IsNullOrEmpty(state.StageId) || state.StageId == "locked" || state.StageId == "done")
                    continue;
                if (state.AssignedSetPiecePixelX < 0 || state.AssignedSetPiecePixelY < 0)
                    continue;
                ModernQuestArc def;
                ModernQuestStage st;
                if (!ModernQuestCatalog.TryGetArc(state.ArcId, out def))
                    continue;
                if (!ModernQuestCatalog.TryGetStage(def, state.StageId, out st))
                    continue;
                // Classic Set-Piece stages OR outdoor combat stages with an assigned open-world zone.
                if (string.IsNullOrEmpty(st.SetPieceId)
                    && string.IsNullOrEmpty(state.AssignedOpenZoneId))
                    continue;
                if (!StageUsesOpenWorldZone(st) && string.IsNullOrEmpty(st.SetPieceId))
                    continue;
                arcState = state;
                arc = def;
                stage = st;
                return true;
            }
            return false;
        }

        public void NotifyPhysicalClueInspected(string arcId, string stageId)
        {
            if (ModernQuestStateStore.Instance == null || string.IsNullOrEmpty(arcId))
                return;

            ModernQuestArc def;
            ModernQuestStage stage;
            if (!ModernQuestCatalog.TryGetArc(arcId, out def))
                return;

            // World discovery: reading a clue while the rumor is only "heard" starts the Journal entry.
            bool startedFromHeard = false;
            if (ModernQuestStateStore.Instance.HasHeardRumor(arcId))
            {
                startedFromHeard = BeginArcFromWorldDiscovery(arcId);
            }
            else
            {
                ModernQuestArcState earlyState = ModernQuestStateStore.Instance.GetOrCreateArc(arcId);
                if (!earlyState.Completed
                    && (string.IsNullOrEmpty(earlyState.StageId) || earlyState.StageId == "locked"))
                {
                    startedFromHeard = BeginArcFromWorldDiscovery(arcId);
                }
            }

            var state = ModernQuestStateStore.Instance.GetOrCreateArc(arcId);
            if (state.Completed || state.StageId != stageId)
                return;
            if (!ModernQuestCatalog.TryGetStage(def, stageId, out stage))
                return;

            if (StageUsesPhysicalActionBranching(stage, def))
            {
                TryApplyInvestigationBranch(arcId, stage, def);
                return;
            }

            if (!state.StageBuildingMet)
                state.StageBuildingMet = true;
            if (!state.StageTalkMet)
                state.StageTalkMet = true;
            ModernQuestStateStore.Instance.Save();
            if (!startedFromHeard)
                ShowJournalUpdatedToast(def.Title);
            EvaluateStageObjectives();
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.RefreshModernPin();
        }

        /// <summary>
        /// Quietly assign a Travel Map dungeon for a Heard Rumor when its intro stage is dungeon-led.
        /// Does not BeginArc or touch the Quest Journal.
        /// </summary>
        public void QuietlyPrepareHeardRumor(string arcId)
        {
            if (ModernQuestStateStore.Instance == null || string.IsNullOrEmpty(arcId))
                return;
            if (IsArcStartedOrDone(arcId))
                return;

            ModernQuestArc def;
            if (!ModernQuestCatalog.TryGetArc(arcId, out def))
                return;
            ModernQuestStage stage;
            if (!ModernQuestCatalog.TryGetStage(def, def.IntroStageId, out stage))
                return;

            int foes;
            bool needsDungeon;
            DFLocation.BuildingTypes needBuilding;
            bool needHouse;
            GetEffectiveRequirements(stage, def, out foes, out needsDungeon,
                out needBuilding, out needHouse, out _, out _);

            // Only pre-discover when the rumor points straight at a dungeon (no building clue first).
            bool dungeonFirst = needsDungeon
                || (stage.IsDungeonHint && needBuilding == DFLocation.BuildingTypes.None && !needHouse);
            if (!dungeonFirst)
                return;

            var state = ModernQuestStateStore.Instance.GetOrCreateArc(arcId);
            EnsureAssignedDungeon(state, stage, def);
        }

        /// <summary>
        /// Begin an arc from in-world discovery (clue read / matching dungeon entry).
        /// Clears the Heard Rumor flag and shows a Journal Updated toast.
        /// </summary>
        /// <returns>True if the arc was newly begun.</returns>
        public bool BeginArcFromWorldDiscovery(string arcId)
        {
            if (ModernQuestStateStore.Instance == null || string.IsNullOrEmpty(arcId))
                return false;

            ModernQuestStateStore.Instance.ClearHeardRumor(arcId);

            bool began = BeginArc(arcId, respectHookCooldown: false);
            if (!began)
                return false;

            ModernQuestArc def;
            if (ModernQuestCatalog.TryGetArc(arcId, out def))
                ShowJournalUpdatedToast(def.Title);
            // BeginArc already tries to spawn a matching physical clue for the new stage.
            return true;
        }

        /// <summary>
        /// If the player enters a dungeon matching a Heard Rumor whose first stage is dungeon-led,
        /// organically start that arc in the Journal.
        /// </summary>
        void TryBeginHeardRumorsForCurrentDungeon()
        {
            if (ModernQuestStateStore.Instance == null || ModernQuestStateStore.Instance.Data == null)
                return;
            List<string> heard = ModernQuestStateStore.Instance.Data.HeardRumorArcIds;
            if (heard == null || heard.Count == 0)
                return;

            // Copy — BeginArcFromWorldDiscovery mutates the list.
            string[] snapshot = heard.ToArray();
            for (int i = 0; i < snapshot.Length; i++)
            {
                string arcId = snapshot[i];
                if (string.IsNullOrEmpty(arcId) || IsArcStartedOrDone(arcId))
                    continue;

                ModernQuestArc def;
                ModernQuestStage stage;
                if (!ModernQuestCatalog.TryGetArc(arcId, out def))
                    continue;
                if (!ModernQuestCatalog.TryGetStage(def, def.IntroStageId, out stage))
                    continue;

                int foes;
                bool needsDungeon;
                DFLocation.BuildingTypes needBuilding;
                bool needHouse;
                GetEffectiveRequirements(stage, def, out foes, out needsDungeon,
                    out needBuilding, out needHouse, out _, out _);

                bool dungeonFirst = needsDungeon
                    || stage.IsDungeonHint
                    || StageUsesPhysicalActionBranching(stage, def);
                // Prefer building-first leads: don't auto-start library/temple rumors on any dungeon.
                if (needBuilding != DFLocation.BuildingTypes.None || needHouse)
                    dungeonFirst = needsDungeon && needBuilding == DFLocation.BuildingTypes.None && !needHouse;
                if (!dungeonFirst)
                    continue;

                var provisional = ModernQuestStateStore.Instance.GetOrCreateArc(arcId);
                if (!DungeonMatchesStage(stage, def, provisional))
                    continue;

                if (BeginArcFromWorldDiscovery(arcId))
                {
                    var state = ModernQuestStateStore.Instance.GetOrCreateArc(arcId);
                    state.StageDungeonMet = true;
                    ModernQuestStateStore.Instance.Save();
                }
            }
        }

        static bool DungeonMatchesStage(ModernQuestStage stage, ModernQuestArc arc, ModernQuestArcState state)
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

        bool TryApplyInvestigationBranch(string arcId, ModernQuestStage stage, ModernQuestArc def)
        {
            ModernQuestChoice choice = FindInvestigationChoice(stage, def);
            if (string.IsNullOrEmpty(choice.Id))
                return false;
            ModernQuestCompletionSummary completion = ApplyChoice(arcId, choice);
            NotifyBranchProgress(def.Title, completion);
            return true;
        }

        bool TryApplyDungeonBranch(string arcId, ModernQuestStage stage, ModernQuestArc def)
        {
            ModernQuestChoice choice = FindDungeonBranchChoice(stage, def);
            if (string.IsNullOrEmpty(choice.Id))
                return false;
            ModernQuestCompletionSummary completion = ApplyChoice(arcId, choice);
            NotifyBranchProgress(def.Title, completion);
            return true;
        }

        bool TryAutoAdvanceConvergingStage(string arcId, ModernQuestStage stage, ModernQuestArc def)
        {
            if (!HasPlayableChoices(stage))
                return false;
            // Only auto-advance when every choice shares the same next stage (no roleplay fork).
            string next = stage.Choices[0].NextStage ?? string.Empty;
            for (int i = 1; i < stage.Choices.Length; i++)
            {
                if (!string.Equals(next, stage.Choices[i].NextStage ?? string.Empty, System.StringComparison.Ordinal))
                    return false;
            }
            ModernQuestCompletionSummary completion = ApplyChoice(arcId, stage.Choices[0]);
            NotifyBranchProgress(def.Title, completion);
            return true;
        }

        /// <summary>
        /// Physical clue / dungeon / auto-advance feedback. Completions use "Completed:" toast
        /// plus the Quest Completed overlay; mid-quest advances keep "Journal Updated:".
        /// </summary>
        static void NotifyBranchProgress(string arcTitle, ModernQuestCompletionSummary completion)
        {
            string title = string.IsNullOrEmpty(arcTitle) ? "Quest" : arcTitle;
            if (completion != null)
            {
                ModernQuestToast.Show("Completed: " + title);
                ShowQuestCompletedOverlay(completion);
                return;
            }
            ModernQuestToast.Show("Journal Updated: " + title);
        }

        static void ShowJournalUpdatedToast(string arcTitle)
        {
            string title = string.IsNullOrEmpty(arcTitle) ? "Quest" : arcTitle;
            ModernQuestToast.Show("Journal Updated: " + title);
        }

        void ApplyRestToActiveStages()
        {
            if (ModernQuestStateStore.Instance == null)
                return;
            bool night = IsNightNow();
            bool dirty = false;
            var arcs = ModernQuestStateStore.Instance.Data.Arcs;
            if (arcs == null)
                return;

            for (int i = 0; i < arcs.Count; i++)
            {
                ModernQuestArcState state = arcs[i];
                if (state == null || state.Completed)
                    continue;
                if (string.IsNullOrEmpty(state.StageId) || state.StageId == "locked" || state.StageId == "done")
                    continue;

                ModernQuestArc def;
                ModernQuestStage stage;
                if (!ModernQuestCatalog.TryGetArc(state.ArcId, out def))
                    continue;
                if (!ModernQuestCatalog.TryGetStage(def, state.StageId, out stage))
                    continue;
                if (!stage.RequireRest)
                    continue;
                if (stage.RequireNight && !night)
                    continue;

                if (!state.StageRestMet)
                {
                    state.StageRestMet = true;
                    dirty = true;
                }
                if (stage.RequireNight && !state.StageNightMet)
                {
                    state.StageNightMet = true;
                    dirty = true;
                }
            }

            if (dirty)
            {
                ModernQuestStateStore.Instance.Save();
                EvaluateStageObjectives();
                if (QuestPinStore.Instance != null)
                    QuestPinStore.Instance.RefreshModernPin();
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

        /// <returns>True if the arc was newly begun.</returns>
        public bool BeginArc(string arcId, bool respectHookCooldown = true)
        {
            if (ModernQuestStateStore.Instance == null)
                return false;
            if (IsArcStartedOrDone(arcId))
                return false;
            if (respectHookCooldown && !CanFireNewArcHook())
                return false;

            ModernQuestArc def;
            if (!ModernQuestCatalog.TryGetArc(arcId, out def))
                return false;

            var state = ModernQuestStateStore.Instance.GetOrCreateArc(arcId);
            state.StageId = def.IntroStageId;
            ResetStageObjectiveTracking(state);
            ModernQuestStateStore.Instance.MarkHook(arcId);
            ModernQuestStateStore.Instance.MarkHook("lead_" + arcId);
            ModernQuestStateStore.Instance.Save();
            lastArcHookRealtime = Time.unscaledTime;

            // Silent start — player already accepted in Talk or a discovery note.
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.PinModernObjective(
                    def.Title,
                    FormatLivePin(arcId, state, def));

            EvaluateStageObjectives();
            if (ModernQuestClueSpawner.Instance != null)
                ModernQuestClueSpawner.Instance.TrySpawnForCurrentInterior();
            return true;
        }

        public static string FormatLivePin(string arcId, ModernQuestArcState state, ModernQuestArc def)
        {
            ModernQuestStage stage;
            if (!ModernQuestCatalog.TryGetStage(def, state.StageId, out stage))
                return ModernQuestCatalog.DescribePin(arcId, state.StageId);

            if (StageRequiresWorldAction(stage, def))
            {
                string progress = FormatStageObjectiveProgress(state, stage, def);
                if (!string.IsNullOrEmpty(progress))
                    return progress;
                string context = GetContextAwareObjectiveText(def, stage, state);
                if (!string.IsNullOrEmpty(context))
                    return context;
            }
            return string.IsNullOrEmpty(stage.PinText) ? stage.Title : stage.PinText;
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

            // Physical-action exploration never opens a decision menu.
            if (StageUsesPhysicalActionBranching(stage, def))
            {
                string progress = GetContextAwareObjectiveText(def, stage, state);
                if (!string.IsNullOrEmpty(progress))
                    ModernQuestToast.Show(progress);
                return;
            }

            if (StageRequiresWorldAction(stage, def) && !IsStageObjectiveMet(state, stage, def))
            {
                string progress = FormatStageObjectiveProgress(state, stage, def);
                if (!string.IsNullOrEmpty(progress))
                    ModernQuestToast.Show(progress);
                else if (!string.IsNullOrEmpty(stage.PinText))
                    ModernQuestToast.Show(stage.PinText);
                return;
            }

            // Only genuine moral / roleplay dilemmas open the branching choice window.
            if (!StageIsMoralDilemma(stage, def) && !StageHasAnyEndingChoice(stage))
            {
                if (TryAutoAdvanceConvergingStage(arcId, stage, def))
                    return;
                string progress = GetContextAwareObjectiveText(def, stage, state);
                if (!string.IsNullOrEmpty(progress))
                    ModernQuestToast.Show(progress);
                return;
            }

            DaggerfallUI.UIManager.PushWindow(new ModernBranchingChoiceWindow(DaggerfallUI.UIManager, arcId, stage));
        }

        /// <summary>
        /// Apply a quest choice. When the choice completes the arc, returns a completion
        /// summary the caller should present (overlay / Completed toast) after closing any
        /// active choice UI. Mid-quest choices return null.
        /// </summary>
        public ModernQuestCompletionSummary ApplyChoice(string arcId, ModernQuestChoice choice)
        {
            if (ModernQuestStateStore.Instance == null || string.IsNullOrEmpty(choice.Id))
                return null;

            if (!string.IsNullOrEmpty(choice.EndingId))
            {
                ModernQuestCompletionSummary summary = BuildCompletionSummary(arcId, choice);

                if (!string.IsNullOrEmpty(choice.RewardWeaponId) && UniqueLootManager.Instance != null)
                    UniqueLootManager.Instance.GrantWeaponToPlayer(choice.RewardWeaponId);
                if (!string.IsNullOrEmpty(choice.RewardWeaponId2) && UniqueLootManager.Instance != null)
                    UniqueLootManager.Instance.GrantWeaponToPlayer(choice.RewardWeaponId2);
                if (!string.IsNullOrEmpty(choice.RewardArmorId) && UniqueLootManager.Instance != null)
                    UniqueLootManager.Instance.GrantArmorToPlayer(choice.RewardArmorId);
                if (!string.IsNullOrEmpty(choice.WorldTitle))
                    ModernQuestStateStore.Instance.AddWorldTitle(choice.WorldTitle);
                ApplyFactionRep(choice);

                ModernQuestStateStore.Instance.CompleteArc(
                    arcId,
                    choice.EndingId,
                    summary.EndingText,
                    summary.BuildOutcomeSummary());
                if (QuestPinStore.Instance != null)
                    QuestPinStore.Instance.ClearModernPin();
                return summary;
            }

            ModernQuestStateStore.Instance.RecordChoice(arcId, choice.Id, choice.NextStage);
            var arcState = ModernQuestStateStore.Instance.GetOrCreateArc(arcId);
            ResetStageObjectiveTracking(arcState);
            ModernQuestStateStore.Instance.Save();
            ApplyFactionRep(choice);

            ModernQuestArc def;
            if (ModernQuestCatalog.TryGetArc(arcId, out def))
            {
                ModernQuestStage nextStage;
                if (ModernQuestCatalog.TryGetStage(def, choice.NextStage, out nextStage))
                {
                    EnsureAssignedDungeon(arcState, nextStage, def);
                    EnsureAssignedSetPiece(arcState, nextStage, def);
                }

                if (QuestPinStore.Instance != null)
                {
                    QuestPinStore.Instance.PinModernObjective(
                        def.Title,
                        FormatLivePin(arcId, arcState, def));
                }

                if (ModernQuestCatalog.TryGetStage(def, choice.NextStage, out nextStage)
                    && StageRequiresWorldAction(nextStage, def)
                    && IsStageObjectiveMet(arcState, nextStage, def)
                    && !arcState.ObjectiveToastShown)
                {
                    arcState.ObjectiveToastShown = true;
                    ModernQuestStateStore.Instance.Save();
                    if (!string.IsNullOrEmpty(nextStage.ObjectiveReadyToast))
                        ModernQuestToast.Show(nextStage.ObjectiveReadyToast);
                }

                if (ModernQuestClueSpawner.Instance != null)
                    ModernQuestClueSpawner.Instance.TrySpawnForCurrentInterior();
            }
            return null;
        }

        ModernQuestCompletionSummary BuildCompletionSummary(string arcId, ModernQuestChoice choice)
        {
            var summary = new ModernQuestCompletionSummary();
            ModernQuestArc def;
            ModernQuestStage stage = default(ModernQuestStage);
            bool haveStage = false;
            if (ModernQuestCatalog.TryGetArc(arcId, out def))
            {
                summary.QuestTitle = def.Title ?? string.Empty;
                var state = ModernQuestStateStore.Instance != null
                    ? ModernQuestStateStore.Instance.GetOrCreateArc(arcId)
                    : null;
                if (state != null
                    && !string.IsNullOrEmpty(state.StageId)
                    && ModernQuestCatalog.TryGetStage(def, state.StageId, out stage))
                {
                    haveStage = true;
                }
            }

            // Ending prose: climax stage body the player just resolved, else the choice label.
            if (haveStage && !string.IsNullOrEmpty(stage.Body))
                summary.EndingText = stage.Body;
            else if (!string.IsNullOrEmpty(choice.Label))
                summary.EndingText = choice.Label;
            else
                summary.EndingText = "Quest completed.";

            AddRewardItemName(summary, choice.RewardWeaponId, true);
            AddRewardItemName(summary, choice.RewardWeaponId2, true);
            AddRewardItemName(summary, choice.RewardArmorId, false);

            if (!string.IsNullOrEmpty(choice.WorldTitle))
                summary.WorldTitle = choice.WorldTitle;

            // Preview the faction lines that ApplyFactionRep will write (without mutating state).
            FactionRepProfile profile = ModernFactionStanding.ResolveChoiceProfile(choice);
            if (profile.IsSet && profile.HasAnyDelta)
            {
                AppendFactionPreviewLines(summary, profile);
            }
            else if (choice.RepDelta != 0)
            {
                string delta = FormatRepDelta(choice.RepDelta);
                string region = ResolveCurrentRegionName();
                if (!string.IsNullOrEmpty(region))
                    summary.ReputationLines.Add("- Reputation: " + region + " " + delta);
                summary.ReputationLines.Add("- Reputation: Knightly Order " + delta);
            }

            return summary;
        }

        static void AppendFactionPreviewLines(ModernQuestCompletionSummary summary, FactionRepProfile profile)
        {
            if (summary == null || !profile.HasAnyDelta)
                return;
            AppendOneFactionLine(summary, ModernFactionGroup.Commonfolk, profile.Commonfolk, profile.IsBayWide);
            AppendOneFactionLine(summary, ModernFactionGroup.Merchants, profile.Merchants, profile.IsBayWide);
            AppendOneFactionLine(summary, ModernFactionGroup.Nobility, profile.Nobility, profile.IsBayWide);
            AppendOneFactionLine(summary, ModernFactionGroup.Scholars, profile.Scholars, profile.IsBayWide);
            AppendOneFactionLine(summary, ModernFactionGroup.Underworld, profile.Underworld, profile.IsBayWide);
        }

        static void AppendOneFactionLine(ModernQuestCompletionSummary summary, ModernFactionGroup group, int delta, bool bayWide)
        {
            if (delta == 0 || summary == null)
                return;
            string line = "- " + ModernFactionStanding.GroupDisplayName(group) + ": "
                + ModernFactionStanding.FormatDelta(delta);
            if (bayWide)
                line += " (Bay-wide ripple)";
            summary.ReputationLines.Add(line);
        }

        static void AddRewardItemName(ModernQuestCompletionSummary summary, string lootId, bool weapon)
        {
            if (summary == null || string.IsNullOrEmpty(lootId))
                return;
            string name = ResolveLootDisplayName(lootId, weapon);
            if (!string.IsNullOrEmpty(name))
                summary.ItemNames.Add(name);
        }

        static string ResolveLootDisplayName(string lootId, bool weapon)
        {
            if (weapon)
            {
                UniqueWeaponDef w;
                if (UniqueLootCatalog.TryGetWeapon(lootId, out w) && !string.IsNullOrEmpty(w.DisplayName))
                    return w.DisplayName;
            }
            else
            {
                UniqueArmorDef a;
                if (UniqueLootCatalog.TryGetArmor(lootId, out a) && !string.IsNullOrEmpty(a.DisplayName))
                    return a.DisplayName;
            }
            return lootId.Replace('_', ' ');
        }

        static string FormatRepDelta(int delta)
        {
            if (delta > 0)
                return "+" + delta;
            return delta.ToString();
        }

        static string ResolveCurrentRegionName()
        {
            try
            {
                if (GameManager.Instance == null || GameManager.Instance.PlayerGPS == null)
                    return string.Empty;
                string name = GameManager.Instance.PlayerGPS.CurrentRegionName;
                return string.IsNullOrEmpty(name) ? string.Empty : name;
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// Legacy scalar rep helper — routes through the non-binary faction standing mapper
        /// (positive → Commonfolk / Nobility, negative → Underworld / civic hit).
        /// </summary>
        public static void ApplyRep(int delta)
        {
            if (delta == 0)
                return;
            bool unused;
            ModernFactionStanding.Apply(
                ModernFactionStanding.FromLegacyRepDelta(delta, false),
                out unused);
        }

        /// <summary>Apply authored FactionDeltas, or fall back to scalar RepDelta mapping.</summary>
        public static void ApplyFactionRep(ModernQuestChoice choice)
        {
            FactionRepProfile profile = ModernFactionStanding.ResolveChoiceProfile(choice);
            if (!profile.IsSet || !profile.HasAnyDelta)
                return;
            bool unused;
            ModernFactionStanding.Apply(profile, out unused);
        }

        #endregion

        #region Contracts

        const int BoardTargetPostings = 3;
        const double BoardPostingMinDays = 2.0;
        const double BoardPostingMaxDays = 5.0;
        /// <summary>Inclusive min restock delay in in-game days (Unity int Range max is exclusive).</summary>
        const int BoardRestockMinDays = 5;
        /// <summary>Exclusive max for <see cref="UnityEngine.Random.Range(int,int)"/> → 5–10 days inclusive.</summary>
        const int BoardRestockMaxDaysExclusive = 11;

        enum BoardTownSize
        {
            Small = 0,
            Medium = 1,
            Major = 2,
        }

        void MaybeRefreshContractBoard()
        {
            // Poll / time-advance: purge expired unaccepted postings; restock only when due.
            if (!TryGetCurrentTownScope(out string town, out string region, out int mapId))
                return;
            RefreshBoardContractsForTown(town, region, mapId, force: false);
        }

        public void RefreshTavernContracts()
        {
            if (!TryGetCurrentTownScope(out string town, out string region, out int mapId))
                return;
            RefreshBoardContractsForTown(town, region, mapId, force: true);
        }

        /// <summary>
        /// Refreshes a town's contract board. Playtest Lab always keeps a 1/1/1 venue mix.
        /// Normal gameplay uses town-size scarcity and a 5–10 day restock cooldown — completing,
        /// abandoning, or expiring a contract never instantly refills empty slots.
        /// </summary>
        public void RefreshBoardContractsForTown(string townName, string regionName, int mapId, bool force = false)
        {
            if (ModernQuestStateStore.Instance == null || mapId <= 0)
                return;

            double now = GetWorldSeconds();
            bool playtestLab = ModernQuestStateStore.IsEphemeralPreviewSession;

            // Playtest Lab: bypass scarcity and restock cooldowns entirely.
            if (playtestLab)
            {
                RefreshPlaytestLabBoardContracts(townName, regionName, mapId, force, now);
                return;
            }

            bool purged = PurgeExpiredUnacceptedPostingsForTown(mapId, now);
            int open = CountOpenPostedForTown(mapId);
            double nextRestock = ModernQuestStateStore.Instance.GetBoardNextRestockSeconds(mapId);

            // First visit / older save with no restock stamp: roll initial scarce count and schedule.
            if (nextRestock <= 0)
            {
                int target = RollScarceBoardTargetCount(ClassifyCurrentTownSize());
                int needed = Mathf.Clamp(target, 0, BoardTargetPostings) - open;
                if (needed > 0)
                    TopUpBoardContractsForScope(townName, regionName, mapId, needed);
                else
                    BackfillMissingContractTargetsForTown(mapId);
                ScheduleBoardRestock(mapId, now);
                if (now > 0)
                {
                    ModernQuestStateStore.Instance.SetBoardLastRefreshSeconds(mapId, now);
                    ModernQuestStateStore.Instance.Save();
                }
                return;
            }

            // Still on cooldown, or world clock unavailable: purge only — never top up empty slots.
            if (now <= 0 || now < nextRestock)
            {
                BackfillMissingContractTargetsForTown(mapId);
                if (purged && now > 0)
                {
                    ModernQuestStateStore.Instance.SetBoardLastRefreshSeconds(mapId, now);
                    ModernQuestStateStore.Instance.Save();
                }
                return;
            }

            // Restock window reached: roll a fresh target, top up only the shortfall, advance cooldown.
            {
                int target = RollScarceBoardTargetCount(ClassifyCurrentTownSize());
                int needed = Mathf.Clamp(target, 0, BoardTargetPostings) - open;
                if (needed > 0)
                    TopUpBoardContractsForScope(townName, regionName, mapId, needed);
                else
                    BackfillMissingContractTargetsForTown(mapId);
                ScheduleBoardRestock(mapId, now);
                ModernQuestStateStore.Instance.SetBoardLastRefreshSeconds(mapId, now);
                ModernQuestStateStore.Instance.Save();
            }
        }

        /// <summary>
        /// Playtest Lab board path: always guarantee 1 Town Hideout + 1 Open Camp + 1 Dungeon.
        /// </summary>
        void RefreshPlaytestLabBoardContracts(
            string townName, string regionName, int mapId, bool force, double now)
        {
            bool purged = PurgeExpiredUnacceptedPostingsForTown(mapId, now);
            int open = CountOpenPostedForTown(mapId);
            int needed = BoardTargetPostings - open;

            bool fullRebuild = force && open == 0;
            if (!fullRebuild && needed <= 0 && !purged)
            {
                BackfillMissingContractTargetsForTown(mapId);
                EnsurePlaytestLabVenueMix(townName, regionName, mapId);
                return;
            }

            if (fullRebuild)
                UpsertPlaytestLabContractsForScope(townName, regionName, mapId);
            else if (needed > 0)
                EnsurePlaytestLabVenueMix(townName, regionName, mapId);

            EnsurePlaytestLabVenueMix(townName, regionName, mapId);

            if (now > 0)
            {
                ModernQuestStateStore.Instance.SetBoardLastRefreshSeconds(mapId, now);
                ModernQuestStateStore.Instance.Save();
            }
        }

        /// <summary>
        /// Classifies the player's current settlement for board scarcity.
        /// TownCity → Major, TownHamlet → Medium, Village / other settlements → Small.
        /// Falls back to Medium when GPS / location data is unavailable.
        /// </summary>
        static BoardTownSize ClassifyCurrentTownSize()
        {
            try
            {
                if (GameManager.Instance == null || GameManager.Instance.PlayerGPS == null)
                    return BoardTownSize.Medium;
                PlayerGPS gps = GameManager.Instance.PlayerGPS;
                if (!gps.HasCurrentLocation || !gps.CurrentLocation.Loaded)
                    return BoardTownSize.Medium;

                DFRegion.LocationTypes locType = gps.CurrentLocation.MapTableData.LocationType;
                switch (locType)
                {
                    case DFRegion.LocationTypes.TownCity:
                        return BoardTownSize.Major;
                    case DFRegion.LocationTypes.TownHamlet:
                        // DFU "Town" tier (medium settlement). Spec's TownTown maps here.
                        return BoardTownSize.Medium;
                    case DFRegion.LocationTypes.TownVillage:
                    case DFRegion.LocationTypes.HomeFarms:
                    case DFRegion.LocationTypes.HomeWealthy:
                    case DFRegion.LocationTypes.HomePoor:
                    case DFRegion.LocationTypes.ReligionTemple:
                    case DFRegion.LocationTypes.ReligionCult:
                    case DFRegion.LocationTypes.Tavern:
                        return BoardTownSize.Small;
                    default:
                        return BoardTownSize.Small;
                }
            }
            catch
            {
                return BoardTownSize.Medium;
            }
        }

        /// <summary>
        /// Rolls a scarce board posting target (0–3) from the town-size distribution.
        /// Venue selection among the rolled count stays fully random (no forced 1/1/1 split).
        /// </summary>
        static int RollScarceBoardTargetCount(BoardTownSize size)
        {
            float roll = Random.value;
            switch (size)
            {
                case BoardTownSize.Major:
                    // 30% → 1, 50% → 2, 20% → 3
                    if (roll < 0.30f) return 1;
                    if (roll < 0.80f) return 2;
                    return 3;
                case BoardTownSize.Medium:
                    // 15% → 0, 50% → 1, 35% → 2
                    if (roll < 0.15f) return 0;
                    if (roll < 0.65f) return 1;
                    return 2;
                case BoardTownSize.Small:
                default:
                    // 40% → 0, 45% → 1, 15% → 2
                    if (roll < 0.40f) return 0;
                    if (roll < 0.85f) return 1;
                    return 2;
            }
        }

        /// <summary>
        /// Schedules the next board restock 5–10 in-game days from <paramref name="nowSeconds"/>.
        /// No-ops when the world clock is unavailable.
        /// </summary>
        static void ScheduleBoardRestock(int mapId, double nowSeconds)
        {
            if (ModernQuestStateStore.Instance == null || mapId <= 0 || nowSeconds <= 0)
                return;
            int days = Random.Range(BoardRestockMinDays, BoardRestockMaxDaysExclusive);
            double next = nowSeconds + days * (double)DaggerfallDateTime.SecondsPerDay;
            ModernQuestStateStore.Instance.SetBoardNextRestockSeconds(mapId, next);
        }

        /// <summary>
        /// Removes unaccepted board postings whose board-expiry clock has elapsed.
        /// Accepted contracts keep their own 7-day completion deadline and are never purged here.
        /// </summary>
        bool PurgeExpiredUnacceptedPostingsForTown(int mapId, double nowSeconds)
        {
            if (ModernQuestStateStore.Instance == null || nowSeconds <= 0 || mapId <= 0)
                return false;
            return ModernQuestStateStore.Instance.RemoveExpiredUnacceptedForTown(mapId, nowSeconds) > 0;
        }

        void BackfillMissingContractTargetsForTown(int mapId)
        {
            if (ModernQuestStateStore.Instance == null)
                return;
            var posted = ModernQuestStateStore.Instance.GetPostedContractsForTown(mapId);
            if (posted == null || posted.Count == 0)
                return;

            var usedTargets = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            bool dirty = false;
            for (int i = 0; i < posted.Count; i++)
            {
                ModernContractState c = posted[i];
                if (c == null || c.Accepted || c.Completed)
                    continue;
                if (!string.IsNullOrEmpty(c.TargetLocationName))
                {
                    usedTargets.Add(c.TargetLocationName);
                    continue;
                }
                AssignContractTargetDungeon(c, usedTargets);
                dirty = true;
            }
            if (dirty)
                ModernQuestStateStore.Instance.Save();
        }

        static int CountOpenPostedForTown(int mapId)
        {
            if (ModernQuestStateStore.Instance == null)
                return 0;
            int open = 0;
            var posted = ModernQuestStateStore.Instance.GetPostedContractsForTown(mapId);
            for (int i = 0; i < posted.Count; i++)
            {
                if (posted[i] != null && !posted[i].Accepted)
                    open++;
            }
            return open;
        }

        void UpsertFreshContractsForScope(string townName, string regionName, int mapId, int count)
        {
            if (ModernQuestStateStore.Instance == null || count <= 0)
                return;

            var list = BuildRandomBoardContracts(townName, regionName, mapId, count, null);
            ModernQuestStateStore.Instance.UpsertContractsForTown(mapId, list);
        }

        /// <summary>
        /// Playtest Lab only: replace open board postings with one Town Hideout, one Open Camp,
        /// and one Dungeon (random template within each venue). Normal gameplay stays fully random.
        /// </summary>
        void UpsertPlaytestLabContractsForScope(string townName, string regionName, int mapId)
        {
            if (ModernQuestStateStore.Instance == null)
                return;

            var list = BuildPlaytestLabBoardContracts(townName, regionName, mapId, null, null);
            ModernQuestStateStore.Instance.UpsertContractsForTown(mapId, list);
        }

        static readonly ContractVenueKind[] PlaytestLabVenueOrder =
        {
            ContractVenueKind.TownHideout,
            ContractVenueKind.WildernessCamp,
            ContractVenueKind.Dungeon,
        };

        /// <summary>
        /// Ensures the 3 unaccepted Playtest Lab board postings cover all 3 venues.
        /// Replaces duplicate-venue unaccepted slots with missing venues. Respects actual
        /// VenueKind after AssignContractVenueTarget (fallbacks) and skips venues that
        /// cannot be placed to avoid infinite repair loops.
        /// </summary>
        void EnsurePlaytestLabVenueMix(string townName, string regionName, int mapId)
        {
            if (!ModernQuestStateStore.IsEphemeralPreviewSession
                || ModernQuestStateStore.Instance == null
                || mapId <= 0)
                return;

            var posted = ModernQuestStateStore.Instance.GetPostedContractsForTown(mapId);
            var unaccepted = new List<ModernContractState>(BoardTargetPostings);
            for (int i = 0; i < posted.Count; i++)
            {
                ModernContractState c = posted[i];
                if (c != null && !c.Accepted && !c.Completed && c.Active)
                    unaccepted.Add(c);
            }

            var present = new HashSet<ContractVenueKind>();
            var venueCounts = new Dictionary<ContractVenueKind, int>();
            for (int i = 0; i < unaccepted.Count; i++)
            {
                ContractVenueKind v = unaccepted[i].VenueKind;
                present.Add(v);
                int n;
                venueCounts.TryGetValue(v, out n);
                venueCounts[v] = n + 1;
            }

            var missing = new List<ContractVenueKind>(3);
            for (int i = 0; i < PlaytestLabVenueOrder.Length; i++)
            {
                if (!present.Contains(PlaytestLabVenueOrder[i]))
                    missing.Add(PlaytestLabVenueOrder[i]);
            }
            if (missing.Count == 0 && unaccepted.Count >= BoardTargetPostings)
                return;

            // Prefer replacing duplicate-venue unaccepted postings; otherwise top up empty slots.
            var toRemove = new List<string>();
            for (int i = 0; i < unaccepted.Count && toRemove.Count < missing.Count; i++)
            {
                ContractVenueKind v = unaccepted[i].VenueKind;
                int n;
                if (!venueCounts.TryGetValue(v, out n) || n <= 1)
                    continue;
                toRemove.Add(unaccepted[i].ContractId);
                venueCounts[v] = n - 1;
            }

            int slotsToFill = missing.Count;
            if (slotsToFill <= 0 && unaccepted.Count < BoardTargetPostings)
            {
                // Board under-filled: top up with whatever venues are still missing after counts.
                for (int i = 0; i < PlaytestLabVenueOrder.Length; i++)
                {
                    ContractVenueKind v = PlaytestLabVenueOrder[i];
                    int n;
                    venueCounts.TryGetValue(v, out n);
                    if (n <= 0)
                        missing.Add(v);
                }
                slotsToFill = missing.Count;
            }

            if (slotsToFill <= 0 && toRemove.Count == 0)
                return;

            var usedTitles = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            var usedTargets = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < posted.Count; i++)
            {
                ModernContractState c = posted[i];
                if (c == null)
                    continue;
                if (toRemove.Contains(c.ContractId))
                    continue;
                if (!string.IsNullOrEmpty(c.Title))
                    usedTitles.Add(c.Title);
                CollectUsedVenueTargets(c, usedTargets);
            }

            if (toRemove.Count > 0)
                ModernQuestStateStore.Instance.RemoveUnacceptedContractsById(toRemove);

            var replacements = BuildPlaytestLabBoardContracts(
                townName, regionName, mapId, usedTitles, usedTargets, missing);
            if (replacements.Count > 0)
                ModernQuestStateStore.Instance.AppendContractsForTown(mapId, replacements);
        }

        static void CollectUsedVenueTargets(ModernContractState c, HashSet<string> usedTargets)
        {
            if (c == null || usedTargets == null)
                return;
            if (!string.IsNullOrEmpty(c.TargetLocationName))
                usedTargets.Add(c.TargetLocationName);
            if (c.VenueKind == ContractVenueKind.TownHideout && c.TargetBuildingKey != 0)
                usedTargets.Add("hideout:" + c.TargetBuildingKey);
            if (c.VenueKind == ContractVenueKind.WildernessCamp
                && c.TargetMapPixelX >= 0 && c.TargetMapPixelY >= 0)
                usedTargets.Add("camp:" + c.TargetMapPixelX + "," + c.TargetMapPixelY);
        }

        /// <summary>
        /// Builds one contract per requested venue (default: all three). Skips a venue if no
        /// template remains or AssignContractVenueTarget cannot place it (fallback changed kind).
        /// </summary>
        List<ModernContractState> BuildPlaytestLabBoardContracts(
            string townName,
            string regionName,
            int mapId,
            HashSet<string> excludeTitles,
            HashSet<string> seedUsedTargets,
            List<ContractVenueKind> venues = null)
        {
            var list = new List<ModernContractState>(3);
            var pool = BuildContractPool(string.IsNullOrEmpty(regionName) ? "the Bay" : regionName);
            var usedTitles = excludeTitles ?? new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            var usedTargets = seedUsedTargets
                ?? new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            var venueList = venues ?? new List<ContractVenueKind>(PlaytestLabVenueOrder);

            for (int v = 0; v < venueList.Count; v++)
            {
                ContractVenueKind want = venueList[v];
                var candidates = new List<int>();
                for (int i = 0; i < pool.Count; i++)
                {
                    if (pool[i].PreferredVenue != want)
                        continue;
                    if (usedTitles.Contains(pool[i].Title))
                        continue;
                    candidates.Add(i);
                }
                if (candidates.Count == 0)
                    continue;

                int pick = PickWeightedVenueCandidateIndex(pool, candidates);
                if (pick < 0)
                    continue;
                ContractTemplate t = pool[pick];
                usedTitles.Add(t.Title);

                ModernContractState contract = MakeContract(t, townName, regionName, mapId);
                AssignContractVenueTarget(contract, want, usedTargets);
                // Fallbacks may downgrade venue — still post what we got, but do not retry forever.
                CollectUsedVenueTargets(contract, usedTargets);
                list.Add(contract);
            }

            // Keep Playtest Lab's 1 Town / 1 Camp / 1 Dungeon mix; still allow one High-Stakes / Apex.
            ApplyContractStakeTiers(list);
            AssignBoardArmorRewards(list);
            return list;
        }

        /// <summary>
        /// Appends fresh random postings until the board reaches its target open count.
        /// Skips templates already shown on this town's board (by title).
        /// </summary>
        void TopUpBoardContractsForScope(string townName, string regionName, int mapId, int count)
        {
            if (ModernQuestStateStore.Instance == null || count <= 0)
                return;

            var usedTitles = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            var usedTargets = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            var existing = ModernQuestStateStore.Instance.GetPostedContractsForTown(mapId);
            for (int i = 0; i < existing.Count; i++)
            {
                ModernContractState c = existing[i];
                if (c == null)
                    continue;
                if (!string.IsNullOrEmpty(c.Title))
                    usedTitles.Add(c.Title);
                if (!string.IsNullOrEmpty(c.TargetLocationName))
                    usedTargets.Add(c.TargetLocationName);
                if (c.VenueKind == ContractVenueKind.TownHideout && c.TargetBuildingKey != 0)
                    usedTargets.Add("hideout:" + c.TargetBuildingKey);
                if (c.VenueKind == ContractVenueKind.WildernessCamp
                    && c.TargetMapPixelX >= 0 && c.TargetMapPixelY >= 0)
                    usedTargets.Add("camp:" + c.TargetMapPixelX + "," + c.TargetMapPixelY);
            }

            var list = BuildRandomBoardContracts(townName, regionName, mapId, count, usedTitles, usedTargets);
            if (list.Count > 0)
                ModernQuestStateStore.Instance.AppendContractsForTown(mapId, list);
        }

        /// <summary>
        /// Picks <paramref name="count"/> contracts from the template pool (no forced venue split).
        /// ~12% chance per slot to pick a SpecialistJob when one remains; otherwise uniform among
        /// non-specialist templates. Never duplicates the same template title on one board.
        /// </summary>
        List<ModernContractState> BuildRandomBoardContracts(
            string townName,
            string regionName,
            int mapId,
            int count,
            HashSet<string> excludeTitles,
            HashSet<string> seedUsedTargets = null)
        {
            var list = new List<ModernContractState>(Mathf.Max(0, count));
            if (count <= 0)
                return list;

            string region = string.IsNullOrEmpty(regionName) ? "the Bay" : regionName;
            var pool = BuildContractPool(region);
            var used = new HashSet<int>();
            var usedTargets = seedUsedTargets
                ?? new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);

            // Pre-mark excluded titles so top-ups never reshuffle the same story onto the board.
            if (excludeTitles != null)
            {
                for (int i = 0; i < pool.Count; i++)
                {
                    if (excludeTitles.Contains(pool[i].Title))
                        used.Add(i);
                }
            }

            for (int n = 0; n < count && used.Count < pool.Count; n++)
            {
                int idx = PickWeightedBoardTemplateIndex(pool, used);
                if (idx < 0)
                    break;
                used.Add(idx);

                ContractTemplate t = pool[idx];
                ModernContractState contract = MakeContract(t, townName, regionName, mapId);
                // Honor the template's natural PreferredVenue — no forced 1/1/1 venue split.
                AssignContractVenueTarget(contract, t.PreferredVenue, usedTargets);
                list.Add(contract);
            }

            ApplyContractStakeTiers(list);
            AssignBoardArmorRewards(list);
            return list;
        }

        /// <summary>
        /// With probability 0.12 pick an unused SpecialistJob; otherwise uniform among unused
        /// non-specialists. Falls back to any unused template if the preferred bucket is empty.
        /// </summary>
        static int PickWeightedBoardTemplateIndex(List<ContractTemplate> pool, HashSet<int> used)
        {
            if (pool == null || pool.Count == 0)
                return -1;

            var specialists = new List<int>(4);
            var nonSpecialists = new List<int>(32);
            for (int i = 0; i < pool.Count; i++)
            {
                if (used != null && used.Contains(i))
                    continue;
                if (pool[i].Specialist || pool[i].Archetype == ContractArchetypeKind.SpecialistJob)
                    specialists.Add(i);
                else
                    nonSpecialists.Add(i);
            }

            if (specialists.Count > 0 && Random.value < 0.12f)
                return specialists[Random.Range(0, specialists.Count)];
            if (nonSpecialists.Count > 0)
                return nonSpecialists[Random.Range(0, nonSpecialists.Count)];
            if (specialists.Count > 0)
                return specialists[Random.Range(0, specialists.Count)];
            return -1;
        }

        /// <summary>
        /// Within a venue's candidates, ~12% chance to pick a specialist when one is available;
        /// otherwise uniform. Never changes the venue.
        /// </summary>
        static int PickWeightedVenueCandidateIndex(List<ContractTemplate> pool, List<int> candidates)
        {
            if (candidates == null || candidates.Count == 0 || pool == null)
                return -1;

            var specialists = new List<int>(4);
            var nonSpecialists = new List<int>(16);
            for (int i = 0; i < candidates.Count; i++)
            {
                int idx = candidates[i];
                if (idx < 0 || idx >= pool.Count)
                    continue;
                if (pool[idx].Specialist || pool[idx].Archetype == ContractArchetypeKind.SpecialistJob)
                    specialists.Add(idx);
                else
                    nonSpecialists.Add(idx);
            }

            if (specialists.Count > 0 && Random.value < 0.12f)
                return specialists[Random.Range(0, specialists.Count)];
            if (nonSpecialists.Count > 0)
                return nonSpecialists[Random.Range(0, nonSpecialists.Count)];
            if (specialists.Count > 0)
                return specialists[Random.Range(0, specialists.Count)];
            return candidates[Random.Range(0, candidates.Count)];
        }

        /// <summary>
        /// High-Stakes (Nobility/Renown 25+) and Apex Bounty (80+) — at most one elevated slot.
        /// Playtest Lab's 1 Town / 1 Camp / 1 Dungeon venue mix is preserved elsewhere.
        /// </summary>
        void ApplyContractStakeTiers(List<ModernContractState> list)
        {
            if (list == null || list.Count == 0)
                return;

            int nobility = ModernFactionStanding.GetEffectiveStanding(ModernFactionGroup.Nobility);
            int renown = ModernFactionStanding.GetRegionalRenownScore();
            int gate = Mathf.Max(nobility, renown);

            int stakeSlot = Random.Range(0, list.Count);
            ModernContractState elevated = list[stakeSlot];
            if (elevated == null)
                return;

            if (gate >= 80)
            {
                elevated.ContractStakeTier = 2; // Apex
                int extra = Random.Range(2, 4); // +2..3
                elevated.ExtraKillBonus = ResolveStakeExtraForArchetype(elevated, extra);
                elevated.GoldReward = Mathf.Max(1, Mathf.RoundToInt(elevated.GoldReward * 1.75f));
                if (!string.IsNullOrEmpty(elevated.Title)
                    && elevated.Title.IndexOf("Apex", System.StringComparison.OrdinalIgnoreCase) < 0)
                    elevated.Title = "Apex Bounty: " + elevated.Title;
            }
            else if (gate >= 25)
            {
                elevated.ContractStakeTier = 1; // High-Stakes
                int extra = Random.Range(1, 3); // +1..2
                elevated.ExtraKillBonus = ResolveStakeExtraForArchetype(elevated, extra);
                elevated.GoldReward = Mathf.Max(1, Mathf.RoundToInt(elevated.GoldReward * 1.35f));
                if (!string.IsNullOrEmpty(elevated.Title)
                    && elevated.Title.IndexOf("High-Stakes", System.StringComparison.OrdinalIgnoreCase) < 0)
                    elevated.Title = "High-Stakes: " + elevated.Title;
            }
        }

        /// <summary>
        /// Non-kill archetypes ignore ExtraKillBonus for completion. CaptiveRescue / NightfallStakeout
        /// may use it as extra guards (capped +2).
        /// </summary>
        static int ResolveStakeExtraForArchetype(ModernContractState c, int rawExtra)
        {
            if (c == null || rawExtra <= 0)
                return 0;
            ContractArchetypeKind kind = GetContractArchetype(c);
            if (kind == ContractArchetypeKind.ClassicKill)
                return rawExtra;
            if (kind == ContractArchetypeKind.CaptiveRescue || kind == ContractArchetypeKind.NightfallStakeout)
                return Mathf.Min(2, rawExtra);
            return 0;
        }

        void AssignBoardArmorRewards(List<ModernContractState> list)
        {
            if (list == null || list.Count == 0 || UniqueLootManager.Instance == null)
                return;

            // Prefer elevating the High-Stakes / Apex slot when present.
            int armored = -1;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].ContractStakeTier > 0)
                {
                    armored = i;
                    break;
                }
            }
            if (armored < 0)
                armored = Random.Range(0, list.Count);

            string aid = UniqueLootManager.Instance.PickRandomUndiscoveredArmorId();
            if (!string.IsNullOrEmpty(aid))
                list[armored].ArmorRewardId = aid;
        }

        /// <summary>
        /// Ensure a contract has a real venue target and reveal it on the Travel Map when applicable.
        /// Safe for older saves that predate TargetLocationName / VenueKind.
        /// </summary>
        public void EnsureContractTargetAndDiscover(ModernContractState contract, bool saveAfter = true)
        {
            if (contract == null)
                return;
            // Older saves: VenueKind defaults to Dungeon (0) — keep dungeon assignment path.
            if (contract.VenueKind == ContractVenueKind.TownHideout
                || contract.VenueKind == ContractVenueKind.WildernessCamp)
                AssignContractVenueTarget(contract, contract.VenueKind, null);
            else
                AssignContractTargetDungeon(contract, null);
            DiscoverContractTarget(contract);
            // TryAcceptContract passes saveAfter:false then Saves once — avoids a double
            // synchronous JSON flush on the accept hot path (snowy-town hitch).
            if (saveAfter && ModernQuestStateStore.Instance != null)
                ModernQuestStateStore.Instance.Save();
        }

        static bool ContainsAny(string haystack, params string[] needles)
        {
            if (string.IsNullOrEmpty(haystack) || needles == null)
                return false;
            for (int i = 0; i < needles.Length; i++)
            {
                if (!string.IsNullOrEmpty(needles[i]) && haystack.IndexOf(needles[i], System.StringComparison.Ordinal) >= 0)
                    return true;
            }
            return false;
        }

        void AssignContractVenueTarget(ModernContractState contract, ContractVenueKind venue, HashSet<string> usedTargets)
        {
            if (contract == null)
                return;

            contract.VenueKind = venue;
            if (venue == ContractVenueKind.TownHideout)
            {
                if (contract.TargetBuildingKey == 0)
                    AssignContractTargetHideout(contract, usedTargets);
                contract.ObjectiveHint = BuildContractObjectiveHint(contract);
                return;
            }
            if (venue == ContractVenueKind.WildernessCamp)
            {
                if (contract.TargetMapPixelX < 0 || contract.TargetMapPixelY < 0)
                    AssignContractTargetWildernessCamp(contract, usedTargets);
                contract.ObjectiveHint = BuildContractObjectiveHint(contract);
                return;
            }

            AssignContractTargetDungeon(contract, usedTargets);
        }

        void AssignContractTargetHideout(ModernContractState contract, HashSet<string> usedTargets)
        {
            if (contract == null)
                return;

            contract.VenueKind = ContractVenueKind.TownHideout;
            if (string.IsNullOrEmpty(contract.TargetFoeTheme))
                contract.TargetFoeTheme = InferFoeTheme(contract, ContractVenueKind.TownHideout);

            int buildingKey;
            string buildingName;
            if (TryPickTownHideoutBuilding(contract, usedTargets, out buildingKey, out buildingName))
            {
                contract.TargetBuildingKey = buildingKey;
                contract.TargetBuildingName = buildingName;
                contract.TargetLocationName = !string.IsNullOrEmpty(buildingName)
                    ? buildingName
                    : (!string.IsNullOrEmpty(contract.OriginTown) ? contract.OriginTown : "Residence");
                contract.TargetMapId = contract.OriginMapId;
                contract.TargetMapPixelX = -1;
                contract.TargetMapPixelY = -1;
                if (usedTargets != null && !string.IsNullOrEmpty(buildingName))
                    usedTargets.Add("hideout:" + buildingKey);
            }
            else
            {
                // No suitable house — fall back to a wilderness camp so the board stays playable.
                AssignContractTargetWildernessCamp(contract, usedTargets);
            }
        }

        void AssignContractTargetWildernessCamp(ModernContractState contract, HashSet<string> usedTargets)
        {
            if (contract == null)
                return;

            contract.VenueKind = ContractVenueKind.WildernessCamp;
            if (string.IsNullOrEmpty(contract.TargetFoeTheme))
                contract.TargetFoeTheme = InferFoeTheme(contract, ContractVenueKind.WildernessCamp);
            contract.TargetBuildingKey = 0;
            contract.TargetBuildingName = string.Empty;

            DFPosition originPixel;
            if (!TryGetContractOriginMapPixel(contract, out originPixel))
            {
                try
                {
                    if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                        originPixel = GameManager.Instance.PlayerGPS.CurrentMapPixel;
                }
                catch { /* GPS mid-transition */ }
            }

            DFPosition campPixel;
            string cardinal;
            if (TryPickWildernessCampPixel(originPixel, contract.ContractId, usedTargets, out campPixel, out cardinal))
            {
                contract.TargetMapPixelX = campPixel.X;
                contract.TargetMapPixelY = campPixel.Y;
                contract.TargetRegionIndex = ResolveRegionIndexNear(contract, campPixel);
                ApplyDeterministicCampOffset(contract);
                string town = ResolveContractTownLabel(contract);
                string label = BuildCampDisplayName(contract.TargetFoeTheme, cardinal, town, contract.CampLabel);
                contract.TargetLocationName = label;
                if (usedTargets != null)
                    usedTargets.Add("camp:" + campPixel.X + "," + campPixel.Y);
            }
            else
            {
                // Sparse map — fall back to dungeon.
                contract.VenueKind = ContractVenueKind.Dungeon;
                AssignContractTargetDungeon(contract, usedTargets);
            }
        }

        static string InferFoeTheme(ModernContractState contract, ContractVenueKind venue)
        {
            string blob = ((contract != null ? contract.Title : null) ?? string.Empty) + " "
                + ((contract != null ? contract.Body : null) ?? string.Empty);
            blob = blob.ToLowerInvariant();
            if (ContainsAny(blob, "undead", "crypt", "lich", "idol"))
                return "undead";
            if (ContainsAny(blob, "beast", "claw", "scuttler", "pit", "spider", "creature", "prowler", "pack"))
                return "beasts";
            if (ContainsAny(blob, "cult", "coven", "whisper", "mage", "storm", "saboteur"))
                return "cultists";
            // Match "thieves" / "thief" explicitly (substring "thief" alone is fine for both).
            if (ContainsAny(blob, "thieves", "thief", "armorer", "ledger", "forged", "bookseller", "smuggler", "seal", "debtor", "plate"))
                return "thieves";
            if (ContainsAny(blob, "highway", "highwaymen", "road", "caravan", "bandit", "raider"))
                return "raiders";
            if (venue == ContractVenueKind.WildernessCamp && ContainsAny(blob, "beast", "gate", "tide"))
                return "beasts";
            return venue == ContractVenueKind.TownHideout ? "thieves" : "raiders";
        }

        /// <summary>
        /// Open-camp display name. Prefers the template <paramref name="campLabel"/> when set
        /// (e.g. "Highwaymen's Camp", "Saboteurs' Camp"); otherwise derives from foe theme.
        /// Explicitly matches "thieves" so the theme never falls through to "Bandit Camp".
        /// </summary>
        static string BuildCampDisplayName(string theme, string cardinal, string town, string campLabel = null)
        {
            string dir = string.IsNullOrEmpty(cardinal) ? "near" : cardinal.ToLowerInvariant() + " of";
            string place = string.IsNullOrEmpty(town) ? "town" : town;
            if (!string.IsNullOrEmpty(campLabel))
                return campLabel + " " + dir + " " + place;

            string t = theme != null ? theme.ToLowerInvariant() : string.Empty;
            if (t.Contains("beast"))
                return "Beast Lair " + dir + " " + place;
            if (t.Contains("cult") || t.Contains("saboteur"))
                return "Cult Camp " + dir + " " + place;
            if (t.Contains("raider"))
                return "Raider Camp " + dir + " " + place;
            // "thieves".Contains("thief") is true, but match "thieves" first for clarity / future-proofing.
            if (t.Contains("thieves") || t.Contains("thief"))
                return "Thieves' Camp " + dir + " " + place;
            if (t.Contains("undead"))
                return "Crypt Camp " + dir + " " + place;
            return "Bandit Camp " + dir + " " + place;
        }

        /// <summary>Town label for {town}: OriginTown, else OriginRegion, else "the Bay".</summary>
        static string ResolveContractTownLabel(ModernContractState contract)
        {
            if (contract == null)
                return "the Bay";
            if (!string.IsNullOrEmpty(contract.OriginTown))
                return contract.OriginTown;
            if (!string.IsNullOrEmpty(contract.OriginRegion))
                return contract.OriginRegion;
            return "the Bay";
        }

        static void ApplyDeterministicCampOffset(ModernContractState contract)
        {
            if (contract == null)
                return;
            int h = unchecked((contract.ContractId != null ? contract.ContractId.GetHashCode() : 0));
            // Small deterministic offset within the pixel (~+/- 35m).
            contract.TargetWorldOffsetX = ((h & 0xFF) / 255f - 0.5f) * 70f;
            contract.TargetWorldOffsetZ = (((h >> 8) & 0xFF) / 255f - 0.5f) * 70f;
        }

        static int ResolveRegionIndexNear(ModernContractState contract, DFPosition pixel)
        {
            try
            {
                if (DaggerfallUnity.Instance != null && DaggerfallUnity.Instance.ContentReader != null
                    && DaggerfallUnity.Instance.ContentReader.MapFileReader != null)
                {
                    int politic = DaggerfallUnity.Instance.ContentReader.MapFileReader.GetPoliticIndex(pixel.X, pixel.Y);
                    int region = politic - 128;
                    if (region >= 0)
                        return region;
                }
            }
            catch { /* politic lookup failed */ }
            if (contract != null && contract.TargetRegionIndex >= 0)
                return contract.TargetRegionIndex;
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                    return GameManager.Instance.PlayerGPS.CurrentRegionIndex;
            }
            catch { /* GPS mid-transition */ }
            return 0;
        }

        static bool TryPickWildernessCampPixel(
            DFPosition origin,
            string contractId,
            HashSet<string> usedTargets,
            out DFPosition campPixel,
            out string cardinal)
        {
            campPixel = origin;
            cardinal = "east";
            try
            {
                if (DaggerfallUnity.Instance == null || DaggerfallUnity.Instance.ContentReader == null
                    || DaggerfallUnity.Instance.ContentReader.MapFileReader == null)
                    return false;

                MapsFile maps = DaggerfallUnity.Instance.ContentReader.MapFileReader;
                ContentReader reader = DaggerfallUnity.Instance.ContentReader;
                WoodsFile woods = DaggerfallUnity.Instance.ContentReader.WoodsFileReader;
                int seed = unchecked((contractId != null ? contractId.GetHashCode() : 0) ^ 0x2c1b3);
                System.Random rng = new System.Random(seed);

                // ~70%: prefer empty wilderness; ~30%: allow dry rural/farm/tavern outskirts.
                bool preferEmptyWilderness = rng.Next(0, 100) < 70;

                // Prefer 2-6 map pixels away in a clear cardinal direction.
                int[] dists = { 3, 4, 2, 5, 6 };
                int[][] dirs =
                {
                    new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, -1 }, new[] { 0, 1 },
                    new[] { 1, -1 }, new[] { -1, -1 }, new[] { 1, 1 }, new[] { -1, 1 }
                };
                string[] dirNames = { "east", "west", "north", "south", "northeast", "northwest", "southeast", "southwest" };

                // Pass 0: inland dry land (no ocean climate / low height / ocean neighbors).
                // Pass 1: any dry land pixel (still never Ocean / submerged height).
                // When preferEmptyWilderness: Pass 0a/1a empty-only, then Pass 0b/1b rural outskirts.
                DFPosition fallbackPixel = origin;
                string fallbackCardinal = "east";
                bool haveFallback = false;
                DFPosition emptyFallback = origin;
                string emptyFallbackCardinal = "east";
                bool haveEmptyFallback = false;

                int startDir = rng.Next(0, dirs.Length);
                for (int pass = 0; pass < 2; pass++)
                {
                    // Sub-pass 0: empty wilderness only (when preferred). Sub-pass 1: allow rural.
                    int subPassMax = preferEmptyWilderness ? 2 : 1;
                    for (int sub = 0; sub < subPassMax; sub++)
                    {
                        bool emptyOnly = preferEmptyWilderness && sub == 0;
                        for (int d = 0; d < dists.Length; d++)
                        {
                            int dist = dists[d];
                            for (int i = 0; i < dirs.Length; i++)
                            {
                                int di = (startDir + i) % dirs.Length;
                                int x = origin.X + dirs[di][0] * dist;
                                int y = origin.Y + dirs[di][1] * dist;
                                if (x < 1 || y < 1 || x >= MapsFile.MaxMapPixelX - 1 || y >= MapsFile.MaxMapPixelY - 1)
                                    continue;

                                if (!IsDryCampMapPixel(maps, woods, x, y))
                                    continue;

                                ContentReader.MapSummary summary;
                                bool hasLoc = reader.HasLocation(x, y, out summary);
                                if (hasLoc)
                                {
                                    DFRegion.LocationTypes lt = summary.LocationType;
                                    if (lt == DFRegion.LocationTypes.DungeonKeep
                                        || lt == DFRegion.LocationTypes.DungeonLabyrinth
                                        || lt == DFRegion.LocationTypes.DungeonRuin
                                        || lt == DFRegion.LocationTypes.Graveyard)
                                        continue;
                                    // Avoid dense towns for open camps; rural/tavern/farm outskirts OK.
                                    if (lt == DFRegion.LocationTypes.TownCity)
                                        continue;
                                    if (emptyOnly)
                                        continue; // prefer pure empty wilderness this sub-pass
                                }

                                string key = "camp:" + x + "," + y;
                                if (usedTargets != null && usedTargets.Contains(key))
                                    continue;

                                bool inland = IsInlandFromOcean(maps, woods, x, y);
                                if (pass == 0 && !inland)
                                {
                                    if (!hasLoc && !haveEmptyFallback)
                                    {
                                        emptyFallback = new DFPosition(x, y);
                                        emptyFallbackCardinal = dirNames[di];
                                        haveEmptyFallback = true;
                                    }
                                    if (!haveFallback)
                                    {
                                        fallbackPixel = new DFPosition(x, y);
                                        fallbackCardinal = dirNames[di];
                                        haveFallback = true;
                                    }
                                    continue;
                                }

                                campPixel = new DFPosition(x, y);
                                cardinal = dirNames[di];
                                return true;
                            }
                        }
                    }

                    // After inland pass fails, accept the best dry coastal-adjacent fallback.
                    if (pass == 0)
                    {
                        if (preferEmptyWilderness && haveEmptyFallback)
                        {
                            campPixel = emptyFallback;
                            cardinal = emptyFallbackCardinal;
                            return true;
                        }
                        if (haveFallback)
                        {
                            campPixel = fallbackPixel;
                            cardinal = fallbackCardinal;
                            return true;
                        }
                    }
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("DynamicQuestDirector: TryPickWildernessCampPixel failed - " + ex.Message);
            }
            return false;
        }

        /// <summary>
        /// Reject Ocean climate and low WOODS.WDB height samples that sit at/under sea level.
        /// Classic ocean cells are height 0; keep a small margin so shoreline flats stay dry.
        /// </summary>
        static bool IsDryCampMapPixel(MapsFile maps, WoodsFile woods, int x, int y)
        {
            if (maps == null)
                return false;
            int climate = maps.GetClimateIndex(x, y);
            if (climate == (int)MapsFile.Climates.Ocean)
                return false;
            if (woods != null)
            {
                // Height 0 = ocean; 1-2 is often flooded beach that still puts camps in water.
                byte height = woods.GetHeightMapValue(x, y);
                if (height <= 2)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Prefer pixels whose orthogonal neighbors are also dry land (at least 1 pixel inland).
        /// </summary>
        static bool IsInlandFromOcean(MapsFile maps, WoodsFile woods, int x, int y)
        {
            if (!IsDryCampMapPixel(maps, woods, x, y))
                return false;
            return IsDryCampMapPixel(maps, woods, x + 1, y)
                && IsDryCampMapPixel(maps, woods, x - 1, y)
                && IsDryCampMapPixel(maps, woods, x, y + 1)
                && IsDryCampMapPixel(maps, woods, x, y - 1);
        }

        static bool TryPickTownHideoutBuilding(
            ModernContractState contract,
            HashSet<string> usedTargets,
            out int buildingKey,
            out string buildingName)
        {
            buildingKey = 0;
            buildingName = string.Empty;
            try
            {
                // Prefer live BuildingDirectory when the player is already in the origin town.
                if (GameManager.Instance != null
                    && GameManager.Instance.StreamingWorld != null
                    && GameManager.Instance.PlayerGPS != null
                    && IsPlayerAtContractOrigin(contract))
                {
                    BuildingDirectory dir = GameManager.Instance.StreamingWorld.GetCurrentBuildingDirectory();
                    DaggerfallLocation loc = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
                    if (dir != null && loc != null
                        && TryPickHouseFromDirectory(dir, loc, contract, usedTargets, out buildingKey, out buildingName))
                        return true;
                }

                // Offline: load origin location exterior buildings.
                DFLocation location;
                if (!TryResolveOriginLocation(contract, out location) || !location.Loaded)
                    return false;

                DFBlock[] blocks = RMBLayout.GetLocationBuildingData(location);
                if (blocks == null || blocks.Length == 0)
                    return false;

                int width = location.Exterior.ExteriorData.Width;
                int height = location.Exterior.ExteriorData.Height;
                var candidates = new List<BuildingSummary>(24);
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        int index = y * width + x;
                        if (index < 0 || index >= blocks.Length)
                            continue;
                        BuildingSummary[] buildings = RMBLayout.GetBuildingData(blocks[index], x, y);
                        if (buildings == null)
                            continue;
                        for (int i = 0; i < buildings.Length; i++)
                        {
                            if (IsHideoutBuildingType(buildings[i].BuildingType))
                                candidates.Add(buildings[i]);
                        }
                    }
                }
                if (candidates.Count == 0)
                    return false;

                int seed = unchecked((contract.ContractId != null ? contract.ContractId.GetHashCode() : 0));
                for (int n = 0; n < candidates.Count; n++)
                {
                    int idx = (seed + n * 17) % candidates.Count;
                    if (idx < 0)
                        idx = -idx;
                    BuildingSummary pick = candidates[idx];
                    string usedKey = "hideout:" + pick.buildingKey;
                    if (usedTargets != null && usedTargets.Contains(usedKey))
                        continue;
                    buildingKey = pick.buildingKey;
                    buildingName = BuildingNames.GetName(
                        pick.NameSeed, pick.BuildingType, pick.FactionId,
                        location.Name, location.RegionName);
                    if (string.IsNullOrEmpty(buildingName))
                        buildingName = "Residence";
                    return true;
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("DynamicQuestDirector: TryPickTownHideoutBuilding failed — " + ex.Message);
            }
            return false;
        }

        static bool TryPickHouseFromDirectory(
            BuildingDirectory dir,
            DaggerfallLocation loc,
            ModernContractState contract,
            HashSet<string> usedTargets,
            out int buildingKey,
            out string buildingName)
        {
            buildingKey = 0;
            buildingName = string.Empty;
            DFLocation.BuildingTypes[] types =
            {
                DFLocation.BuildingTypes.House1, DFLocation.BuildingTypes.House2,
                DFLocation.BuildingTypes.House3, DFLocation.BuildingTypes.House4,
                DFLocation.BuildingTypes.House5, DFLocation.BuildingTypes.House6,
                DFLocation.BuildingTypes.HouseForSale
            };

            var candidates = new List<BuildingSummary>(24);
            for (int t = 0; t < types.Length; t++)
            {
                List<BuildingSummary> list = dir.GetBuildingsOfType(types[t]);
                if (list == null)
                    continue;
                for (int i = 0; i < list.Count; i++)
                    candidates.Add(list[i]);
            }
            if (candidates.Count == 0)
                return false;

            string locName = loc.Summary.LocationName;
            string regionName = contract.OriginRegion;
            int seed = unchecked((contract.ContractId != null ? contract.ContractId.GetHashCode() : 0));
            for (int n = 0; n < candidates.Count; n++)
            {
                int idx = (seed + n * 13) % candidates.Count;
                if (idx < 0)
                    idx = -idx;
                BuildingSummary pick = candidates[idx];
                string usedKey = "hideout:" + pick.buildingKey;
                if (usedTargets != null && usedTargets.Contains(usedKey))
                    continue;
                buildingKey = pick.buildingKey;
                buildingName = BuildingNames.GetName(
                    pick.NameSeed, pick.BuildingType, pick.FactionId, locName, regionName);
                if (string.IsNullOrEmpty(buildingName))
                    buildingName = "Residence";
                return true;
            }
            return false;
        }

        static bool IsHideoutBuildingType(DFLocation.BuildingTypes type)
        {
            return type == DFLocation.BuildingTypes.House1
                || type == DFLocation.BuildingTypes.House2
                || type == DFLocation.BuildingTypes.House3
                || type == DFLocation.BuildingTypes.House4
                || type == DFLocation.BuildingTypes.House5
                || type == DFLocation.BuildingTypes.House6
                || type == DFLocation.BuildingTypes.HouseForSale;
        }

        static bool TryResolveOriginLocation(ModernContractState contract, out DFLocation location)
        {
            location = new DFLocation();
            if (contract == null || DaggerfallUnity.Instance == null || DaggerfallUnity.Instance.ContentReader == null)
                return false;
            try
            {
                string regionName = contract.OriginRegion;
                string town = contract.OriginTown;
                if (!string.IsNullOrEmpty(regionName) && !string.IsNullOrEmpty(town)
                    && DaggerfallUnity.Instance.ContentReader.GetLocation(regionName, town, out location))
                    return true;
            }
            catch { /* location lookup failed */ }
            return false;
        }

        void AssignContractTargetDungeon(ModernContractState contract, HashSet<string> usedTargets)
        {
            if (contract == null)
                return;

            contract.VenueKind = ContractVenueKind.Dungeon;
            contract.TargetBuildingKey = 0;
            contract.TargetBuildingName = string.Empty;
            contract.TargetMapPixelX = -1;
            contract.TargetMapPixelY = -1;
            if (string.IsNullOrEmpty(contract.TargetFoeTheme))
                contract.TargetFoeTheme = InferFoeTheme(contract, ContractVenueKind.Dungeon);

            if (!string.IsNullOrEmpty(contract.TargetLocationName))
            {
                // Keep objective text in sync with the assigned site (older saves / stale templates).
                contract.ObjectiveHint = BuildContractObjectiveHint(contract);
                return;
            }

            int regionIndex = 0;
            string regionName = contract.OriginRegion;
            DFPosition nearPixel = default(DFPosition);
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                {
                    regionIndex = GameManager.Instance.PlayerGPS.CurrentRegionIndex;
                    nearPixel = GameManager.Instance.PlayerGPS.CurrentMapPixel;
                    if (string.IsNullOrEmpty(regionName))
                        regionName = GameManager.Instance.PlayerGPS.CurrentRegionName;
                }
            }
            catch { /* GPS mid-transition */ }

            var theme = QuestEntranceAlignment.InferThemeFromText(
                (contract.Title ?? string.Empty) + " " + (contract.Body ?? string.Empty));

            string dungeonName;
            string resolvedRegion;
            int dungeonMapId;
            int resolvedRegionIndex;

            // Prefer an unused nearby site so a board of contracts does not all point at one cave.
            if (TryPickNearbyDungeonExcluding(
                regionIndex, regionName, theme, nearPixel, usedTargets,
                out resolvedRegion, out dungeonName, out dungeonMapId, out resolvedRegionIndex))
            {
                contract.TargetLocationName = dungeonName;
                contract.TargetRegionIndex = resolvedRegionIndex;
                contract.TargetMapId = dungeonMapId;
                if (!string.IsNullOrEmpty(resolvedRegion) && string.IsNullOrEmpty(contract.OriginRegion))
                    contract.OriginRegion = resolvedRegion;
                if (usedTargets != null && !string.IsNullOrEmpty(dungeonName))
                    usedTargets.Add(dungeonName);
            }

            contract.ObjectiveHint = BuildContractObjectiveHint(contract);
        }

        /// <summary>
        /// Like TryPickNearbyDungeon, but skips names already claimed by sibling board contracts.
        /// Falls back to the closest site (even if used) when the region is sparse.
        /// </summary>
        static bool TryPickNearbyDungeonExcluding(
            int regionIndex,
            string preferredRegionName,
            QuestEntranceAlignment.EntranceTheme theme,
            DFPosition nearPixel,
            HashSet<string> excludeNames,
            out string regionName,
            out string dungeonName,
            out int dungeonMapId,
            out int resolvedRegionIndex)
        {
            regionName = null;
            dungeonName = null;
            dungeonMapId = 0;
            resolvedRegionIndex = regionIndex;
            try
            {
                if (DaggerfallUnity.Instance == null || DaggerfallUnity.Instance.ContentReader == null)
                    return false;

                DFRegion region = DaggerfallUnity.Instance.ContentReader.MapFileReader.GetRegion(regionIndex);
                if (region.LocationCount <= 0 || region.MapTable == null || region.MapNames == null)
                    return false;

                regionName = preferredRegionName;
                if (string.IsNullOrEmpty(regionName))
                {
                    try
                    {
                        if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                            regionName = GameManager.Instance.PlayerGPS.CurrentRegionName;
                    }
                    catch { /* GPS mid-transition */ }
                }
                if (string.IsNullOrEmpty(regionName))
                    regionName = region.Name;

                DFRegion.DungeonTypes[] preferred = QuestEntranceAlignment.PreferredDungeonTypesForTheme(theme);

                // Prefer theme-matching sites close to the origin town first (local contracts
                // like an armorer robbery should stay near town). Expand only if none nearby.
                const int localRadius = 18; // map pixels
                const int localRadiusSq = localRadius * localRadius;
                const int midRadius = 40;
                const int midRadiusSq = midRadius * midRadius;

                int bestLocalUnused = -1, bestLocalUnusedDist = int.MaxValue;
                int bestLocalAny = -1, bestLocalAnyDist = int.MaxValue;
                int bestMidUnused = -1, bestMidUnusedDist = int.MaxValue;
                int bestMidAny = -1, bestMidAnyDist = int.MaxValue;
                int bestUnused = -1, bestUnusedDist = int.MaxValue;
                int bestAny = -1, bestAnyDist = int.MaxValue;
                int fallbackIndex = -1;

                for (int i = 0; i < region.LocationCount; i++)
                {
                    DFRegion.LocationTypes locType = region.MapTable[i].LocationType;
                    if (locType != DFRegion.LocationTypes.DungeonKeep
                        && locType != DFRegion.LocationTypes.DungeonLabyrinth
                        && locType != DFRegion.LocationTypes.DungeonRuin
                        && locType != DFRegion.LocationTypes.Graveyard)
                        continue;

                    if (fallbackIndex < 0)
                        fallbackIndex = i;

                    bool typeOk = preferred == null || preferred.Length == 0;
                    if (!typeOk)
                    {
                        DFRegion.DungeonTypes dungType = region.MapTable[i].DungeonType;
                        for (int p = 0; p < preferred.Length; p++)
                        {
                            if (preferred[p] == dungType)
                            {
                                typeOk = true;
                                break;
                            }
                        }
                    }

                    int dist = int.MaxValue / 4;
                    try
                    {
                        DFPosition cand = MapsFile.LongitudeLatitudeToMapPixel(
                            region.MapTable[i].Longitude, region.MapTable[i].Latitude);
                        dist = (cand.X - nearPixel.X) * (cand.X - nearPixel.X)
                            + (cand.Y - nearPixel.Y) * (cand.Y - nearPixel.Y);
                    }
                    catch { /* keep large dist */ }

                    bool excluded = excludeNames != null
                        && i < region.MapNames.Length
                        && excludeNames.Contains(region.MapNames[i]);

                    if (!typeOk)
                        continue;

                    if (!excluded && dist <= localRadiusSq && dist < bestLocalUnusedDist)
                    {
                        bestLocalUnusedDist = dist;
                        bestLocalUnused = i;
                    }
                    if (dist <= localRadiusSq && dist < bestLocalAnyDist)
                    {
                        bestLocalAnyDist = dist;
                        bestLocalAny = i;
                    }
                    if (!excluded && dist <= midRadiusSq && dist < bestMidUnusedDist)
                    {
                        bestMidUnusedDist = dist;
                        bestMidUnused = i;
                    }
                    if (dist <= midRadiusSq && dist < bestMidAnyDist)
                    {
                        bestMidAnyDist = dist;
                        bestMidAny = i;
                    }
                    if (!excluded && dist < bestUnusedDist)
                    {
                        bestUnusedDist = dist;
                        bestUnused = i;
                    }
                    if (dist < bestAnyDist)
                    {
                        bestAnyDist = dist;
                        bestAny = i;
                    }
                }

                int pick = bestLocalUnused >= 0 ? bestLocalUnused
                    : (bestLocalAny >= 0 ? bestLocalAny
                    : (bestMidUnused >= 0 ? bestMidUnused
                    : (bestMidAny >= 0 ? bestMidAny
                    : (bestUnused >= 0 ? bestUnused
                    : (bestAny >= 0 ? bestAny : fallbackIndex)))));
                if (pick < 0 || pick >= region.MapNames.Length)
                    return false;

                dungeonName = region.MapNames[pick];
                dungeonMapId = region.MapTable[pick].MapId;
                resolvedRegionIndex = regionIndex;
                return !string.IsNullOrEmpty(dungeonName);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("DynamicQuestDirector: TryPickNearbyDungeonExcluding failed — " + ex.Message);
                return false;
            }
        }

        static void DiscoverContractTarget(ModernContractState contract)
        {
            if (contract == null)
                return;
            // Wilderness camps are open map pixels — nothing to DiscoverLocation.
            if (contract.VenueKind == ContractVenueKind.WildernessCamp)
                return;
            // Town hideouts: discover the origin town (and building when possible).
            if (contract.VenueKind == ContractVenueKind.TownHideout)
            {
                try
                {
                    if (GameManager.Instance == null || GameManager.Instance.PlayerGPS == null)
                        return;
                    string regionName = contract.OriginRegion;
                    if (string.IsNullOrEmpty(regionName))
                        regionName = GameManager.Instance.PlayerGPS.CurrentRegionName;
                    if (!string.IsNullOrEmpty(regionName) && !string.IsNullOrEmpty(contract.OriginTown))
                        GameManager.Instance.PlayerGPS.DiscoverLocation(regionName, contract.OriginTown);
                    if (contract.TargetBuildingKey != 0
                        && IsPlayerAtContractOrigin(contract))
                        GameManager.Instance.PlayerGPS.DiscoverBuilding(contract.TargetBuildingKey);
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning("DynamicQuestDirector: hideout Discover failed — " + ex.Message);
                }
                return;
            }

            if (string.IsNullOrEmpty(contract.TargetLocationName))
                return;
            try
            {
                if (GameManager.Instance == null || GameManager.Instance.PlayerGPS == null)
                    return;
                string regionName = contract.OriginRegion;
                if (string.IsNullOrEmpty(regionName))
                    regionName = GameManager.Instance.PlayerGPS.CurrentRegionName;
                if (string.IsNullOrEmpty(regionName))
                    return;
                GameManager.Instance.PlayerGPS.DiscoverLocation(regionName, contract.TargetLocationName);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("DynamicQuestDirector: contract DiscoverLocation failed — " + ex.Message);
            }
        }

        static string BuildContractObjectiveHint(ModernContractState contract)
        {
            if (contract == null)
                return string.Empty;

            string town = ResolveContractTownLabel(contract);
            string patterned = TryFormatObjectiveFromPattern(contract, town);
            if (!string.IsNullOrEmpty(patterned))
                return patterned;

            // Legacy fallback for older saves without ObjectivePattern — keep kill-count phrasing.
            int target = GetContractKillTarget(contract);
            if (contract.VenueKind == ContractVenueKind.TownHideout)
            {
                string building = !string.IsNullOrEmpty(contract.TargetBuildingName)
                    ? contract.TargetBuildingName
                    : "the marked residence";
                return string.Format(
                    "Raid {0} in {1}: defeat {2} foes, then return to turn in",
                    building, town, target);
            }
            if (contract.VenueKind == ContractVenueKind.WildernessCamp)
            {
                string site = !string.IsNullOrEmpty(contract.TargetLocationName)
                    ? contract.TargetLocationName
                    : "the open camp";
                return string.Format(
                    "Clear {0}: defeat {1} foes, then return to {2}",
                    site, target, town);
            }

            string dungeon = FormatContractSiteWithDirection(contract);
            return string.Format(
                "Defeat {0} hostile foes inside {1}, then return to {2}",
                target, dungeon, town);
        }

        /// <summary>
        /// Substitute <c>{site}</c> / <c>{town}</c> in <see cref="ModernContractState.ObjectivePattern"/>.
        /// Adapts "inside"/"at" prepositions when a genuine map fallback changed the venue.
        /// </summary>
        static string TryFormatObjectiveFromPattern(ModernContractState contract, string town)
        {
            if (contract == null || string.IsNullOrEmpty(contract.ObjectivePattern))
                return null;

            string pattern = AdaptObjectivePatternToVenue(contract.ObjectivePattern, contract.VenueKind);
            string site = ResolveContractSiteLabel(contract);
            int count = GetContractKillTarget(contract);
            string countText = count > 0 ? count.ToString() : string.Empty;
            string result = pattern
                .Replace("{count}", countText)
                .Replace("{site}", site)
                .Replace("{town}", string.IsNullOrEmpty(town) ? "the Bay" : town);
            // Strip leftover tokens, then collapse whitespace left by empty {count}.
            result = SanitizeContractTemplateText(result);
            while (result.IndexOf("  ", System.StringComparison.Ordinal) >= 0)
                result = result.Replace("  ", " ");
            return result.Trim();
        }

        /// <summary>
        /// When a hideout falls back to Open Camp (or a camp to Dungeon), rewrite venue prepositions
        /// so the objective still reads cleanly for the actual site.
        /// </summary>
        static string AdaptObjectivePatternToVenue(string pattern, ContractVenueKind venue)
        {
            if (string.IsNullOrEmpty(pattern))
                return pattern;

            if (venue == ContractVenueKind.WildernessCamp)
            {
                // Hideout copy ("inside {site} in {town}") -> open-camp ("at {site}").
                pattern = pattern.Replace("inside {site} in {town}", "at {site}");
                pattern = pattern.Replace("inside {site}", "at {site}");
            }
            else if (venue == ContractVenueKind.Dungeon)
            {
                // Camp copy ("at {site}") -> dungeon ("inside {site}");
                // also collapse hideout "inside {site} in {town}" when the board fell through to a delve.
                pattern = pattern.Replace("inside {site} in {town}", "inside {site}");
                pattern = pattern.Replace("at {site}", "inside {site}");
            }
            return pattern;
        }

        static string ResolveContractSiteLabel(ModernContractState contract)
        {
            if (contract == null)
                return "the marked site";

            if (contract.VenueKind == ContractVenueKind.TownHideout)
            {
                if (!string.IsNullOrEmpty(contract.TargetBuildingName))
                    return contract.TargetBuildingName;
                if (!string.IsNullOrEmpty(contract.TargetLocationName))
                    return contract.TargetLocationName;
                return "the marked residence";
            }
            if (contract.VenueKind == ContractVenueKind.WildernessCamp)
            {
                if (!string.IsNullOrEmpty(contract.TargetLocationName))
                    return contract.TargetLocationName;
                return "the open camp";
            }

            return FormatContractSiteWithDirection(contract);
        }

        /// <summary>
        /// Site name with real 8-way cardinal from origin town, e.g. "The Gathering of Evelyna (NW of Daggerfall)".
        /// </summary>
        public static string FormatContractSiteWithDirection(ModernContractState contract)
        {
            if (contract == null)
                return "a nearby dungeon";
            string site = !string.IsNullOrEmpty(contract.TargetLocationName)
                ? contract.TargetLocationName
                : "a nearby dungeon";
            string relative = FormatContractCardinalFromOrigin(contract);
            if (string.IsNullOrEmpty(relative))
                return site;
            return site + " (" + relative + ")";
        }

        /// <summary>
        /// "NW of Daggerfall, ~2h on foot" from MapTable coords of OriginTown -> TargetLocationName. ASCII-only.
        /// </summary>
        public static string FormatContractCardinalFromOrigin(ModernContractState contract)
        {
            if (contract == null || string.IsNullOrEmpty(contract.OriginTown))
                return string.Empty;
            if (contract.VenueKind == ContractVenueKind.TownHideout)
                return string.Empty;
            if (string.IsNullOrEmpty(contract.TargetLocationName)
                && !(contract.VenueKind == ContractVenueKind.WildernessCamp
                    && contract.TargetMapPixelX >= 0))
                return string.Empty;

            DFPosition originPixel;
            DFPosition targetPixel;
            if (!TryGetContractOriginMapPixel(contract, out originPixel)
                || !TryGetContractTargetMapPixel(contract, out targetPixel))
                return string.Empty;

            string cardinal = CardinalFromMapDelta(
                targetPixel.X - originPixel.X,
                originPixel.Y - targetPixel.Y);
            if (string.IsNullOrEmpty(cardinal))
                return string.Empty;

            string baseTag = cardinal + " of " + contract.OriginTown;
            string travel = FormatTravelTimeHint(originPixel, targetPixel);
            if (string.IsNullOrEmpty(travel))
                return baseTag;
            return baseTag + ", " + travel;
        }

        /// <summary>
        /// Concise on-foot travel-scale hint using DFU TravelTimeCalculator (ASCII-only),
        /// e.g. "~2h on foot" or "~1d travel". Empty when pixels coincide.
        /// </summary>
        public static string FormatTravelTimeHint(DFPosition fromPixel, DFPosition toPixel)
        {
            if (fromPixel.X == toPixel.X && fromPixel.Y == toPixel.Y)
                return string.Empty;

            try
            {
                // TravelTimeCalculator always starts from the player. When fromPixel is the
                // player, use it directly; otherwise walk the classic Bresenham foot path.
                int minutes;
                DFPosition playerPos = TravelTimeCalculator.GetPlayerTravelPosition();
                if (fromPixel.X == playerPos.X && fromPixel.Y == playerPos.Y)
                {
                    var calc = new TravelTimeCalculator();
                    minutes = calc.CalculateTravelTime(
                        toPixel,
                        speedCautious: false,
                        sleepModeInn: false,
                        travelShip: false,
                        hasHorse: false,
                        hasCart: false);
                }
                else
                {
                    minutes = EstimateTravelMinutesBetween(fromPixel, toPixel);
                }

                if (minutes <= 0)
                    return string.Empty;

                if (minutes < 60)
                    return "~1h on foot";

                int hours = (minutes + 30) / 60; // round to nearest hour
                if (hours < 24)
                    return "~" + hours + "h on foot";

                int days = Mathf.Max(1, (hours + 12) / 24);
                return "~" + days + "d travel";
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// Foot / reckless / camping travel minutes between two map pixels (classic terrain scale).
        /// Mirrors TravelTimeCalculator.CalculateTravelTime without requiring the player to be at fromPixel.
        /// </summary>
        static int EstimateTravelMinutesBetween(DFPosition fromPixel, DFPosition toPixel)
        {
            const int transportModifier = 256; // on foot
            int dx = toPixel.X - fromPixel.X;
            int dy = toPixel.Y - fromPixel.Y;
            int absX = Mathf.Abs(dx);
            int absY = Mathf.Abs(dy);
            int furthest = absX >= absY ? absX : absY;
            if (furthest <= 0)
                return 0;

            int xDir = dx >= 0 ? 1 : -1;
            int yDir = dy >= 0 ? 1 : -1;
            int x = fromPixel.X;
            int y = fromPixel.Y;
            int shorterInc = 0;
            int total = 0;
            byte[] terrainMods = { 240, 220, 200, 200, 230, 250 };
            MapsFile mapsFile = DaggerfallUnity.Instance.ContentReader.MapFileReader;

            for (int n = 0; n < furthest; n++)
            {
                if (furthest == absX)
                {
                    x += xDir;
                    shorterInc += absY;
                    if (shorterInc > absX)
                    {
                        shorterInc -= absX;
                        y += yDir;
                    }
                }
                else
                {
                    y += yDir;
                    shorterInc += absX;
                    if (shorterInc > absY)
                    {
                        shorterInc -= absY;
                        x += xDir;
                    }
                }

                int terrain = mapsFile.GetClimateIndex(x, y);
                int minutesThis;
                if (terrain == (int)MapsFile.Climates.Ocean)
                {
                    minutesThis = 255; // swimming / no ship
                }
                else
                {
                    int climateOffset = terrain - (int)MapsFile.Climates.Ocean;
                    if (climateOffset < 0)
                        climateOffset = 0;
                    if (climateOffset >= TravelTimeCalculator.climateIndices.Length)
                        climateOffset = TravelTimeCalculator.climateIndices.Length - 1;
                    int idx = TravelTimeCalculator.climateIndices[climateOffset];
                    if (idx < 0) idx = 0;
                    if (idx >= terrainMods.Length) idx = terrainMods.Length - 1;
                    minutesThis = (((102 * transportModifier) >> 8)
                        * (256 - terrainMods[idx] + 256)) >> 8;
                }
                // Camping (not inn): classic 300/256 scale-up
                minutesThis = (300 * minutesThis) >> 8;
                total += minutesThis;
            }

            // Reckless = half time
            return total >> 1;
        }

        /// <summary>Travel-time hint from the player to a contract target (on foot).</summary>
        public static string FormatContractTravelTimeFromPlayer(ModernContractState contract)
        {
            if (contract == null)
                return string.Empty;
            DFPosition targetPixel;
            if (!TryGetContractTargetMapPixel(contract, out targetPixel))
                return string.Empty;
            DFPosition playerPixel = TravelTimeCalculator.GetPlayerTravelPosition();
            return FormatTravelTimeHint(playerPixel, targetPixel);
        }

        /// <summary>
        /// Short 8-way bearing from the player's current map pixel toward the contract target ("NW").
        /// </summary>
        public static string FormatContractBearingFromPlayer(ModernContractState contract)
        {
            if (contract == null || string.IsNullOrEmpty(contract.TargetLocationName))
                return string.Empty;
            if (GameManager.Instance == null || GameManager.Instance.PlayerGPS == null)
                return string.Empty;

            DFPosition targetPixel;
            if (!TryGetContractTargetMapPixel(contract, out targetPixel))
                return string.Empty;

            DFPosition playerPixel = GameManager.Instance.PlayerGPS.CurrentMapPixel;
            return CardinalFromMapDelta(
                targetPixel.X - playerPixel.X,
                playerPixel.Y - targetPixel.Y);
        }

        /// <summary>
        /// Convert map-pixel east/north deltas into an ASCII 8-way cardinal (N, NE, E, SE, S, SW, W, NW).
        /// </summary>
        public static string CardinalFromMapDelta(int eastDelta, int northDelta)
        {
            if (eastDelta == 0 && northDelta == 0)
                return string.Empty;

            // 8-way from atan2(east, north) — 0 = N, 90 = E.
            float angle = Mathf.Atan2(eastDelta, northDelta) * Mathf.Rad2Deg;
            if (angle < 0f)
                angle += 360f;

            if (angle >= 337.5f || angle < 22.5f) return "N";
            if (angle < 67.5f) return "NE";
            if (angle < 112.5f) return "E";
            if (angle < 157.5f) return "SE";
            if (angle < 202.5f) return "S";
            if (angle < 247.5f) return "SW";
            if (angle < 292.5f) return "W";
            return "NW";
        }

        /// <summary>
        /// Session cache of resolved location map pixels. Avoids re-reading MAPS.BSA
        /// (BinaryReader/MemoryStream + building/block arrays) on every HUD frame.
        /// Keyed by region + location name; locations never move within a session.
        /// </summary>
        static readonly Dictionary<string, DFPosition> contractMapPixelCache = new Dictionary<string, DFPosition>(64);

        /// <summary>Clear location map-pixel cache (new game / load game).</summary>
        public static void ClearContractMapPixelCache()
        {
            contractMapPixelCache.Clear();
        }

        static string ContractMapPixelCacheKey(string regionName, int regionIndex, string locationName)
        {
            if (!string.IsNullOrEmpty(regionName))
                return regionName + "|" + locationName;
            return "#" + regionIndex + "|" + locationName;
        }

        static bool TryGetCachedMapPixel(string key, out DFPosition mapPixel)
        {
            mapPixel = new DFPosition(0, 0);
            if (string.IsNullOrEmpty(key))
                return false;
            DFPosition cached;
            if (!contractMapPixelCache.TryGetValue(key, out cached))
                return false;
            mapPixel = cached;
            return true;
        }

        static void CacheMapPixel(string key, DFPosition mapPixel)
        {
            if (string.IsNullOrEmpty(key))
                return;
            contractMapPixelCache[key] = mapPixel;
        }

        public static bool TryGetContractTargetMapPixel(ModernContractState contract, out DFPosition mapPixel)
        {
            mapPixel = new DFPosition(0, 0);
            if (contract == null)
                return false;

            // Wilderness camps store the pixel directly — zero MAPS.BSA.
            if (contract.VenueKind == ContractVenueKind.WildernessCamp
                && contract.TargetMapPixelX >= 0 && contract.TargetMapPixelY >= 0)
            {
                string campKey = "campxy|" + contract.TargetMapPixelX + "|" + contract.TargetMapPixelY;
                if (TryGetCachedMapPixel(campKey, out mapPixel))
                    return true;
                mapPixel = new DFPosition(contract.TargetMapPixelX, contract.TargetMapPixelY);
                CacheMapPixel(campKey, mapPixel);
                return true;
            }

            // Town hideouts navigate to the origin town pixel when away from town.
            if (contract.VenueKind == ContractVenueKind.TownHideout)
                return TryGetContractOriginMapPixel(contract, out mapPixel);

            if (string.IsNullOrEmpty(contract.TargetLocationName))
                return false;

            string regionName = contract.OriginRegion;
            if (string.IsNullOrEmpty(regionName)
                && GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                regionName = GameManager.Instance.PlayerGPS.CurrentRegionName;
            int regionIndex = contract.TargetRegionIndex;
            if (regionIndex < 0 && GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                regionIndex = GameManager.Instance.PlayerGPS.CurrentRegionIndex;

            string key = ContractMapPixelCacheKey(regionName, regionIndex, contract.TargetLocationName);
            if (TryGetCachedMapPixel(key, out mapPixel))
                return true;

            // Prefer MapTable lookup (no MAPS.BSA dungeon/building reload) when region index is known.
            if (TryGetLocationMapPixelFromMapTable(regionIndex, contract.TargetLocationName, out mapPixel))
            {
                CacheMapPixel(key, mapPixel);
                return true;
            }

            DFLocation location;
            if (TryResolveContractTargetLocation(contract, out location))
            {
                mapPixel = MapsFile.LongitudeLatitudeToMapPixel(
                    (int)location.MapTableData.Longitude, location.MapTableData.Latitude);
                CacheMapPixel(key, mapPixel);
                // Also cache under the resolved location's own region name when available.
                if (location.Loaded && !string.IsNullOrEmpty(location.RegionName)
                    && !string.Equals(location.RegionName, regionName, System.StringComparison.Ordinal))
                {
                    CacheMapPixel(
                        ContractMapPixelCacheKey(location.RegionName, location.RegionIndex, contract.TargetLocationName),
                        mapPixel);
                }
                return true;
            }
            return false;
        }

        /// <summary>
        /// Resolve a location's map pixel from region MapTable metadata only — no GetLocation / MAPS.BSA reload.
        /// </summary>
        static bool TryGetLocationMapPixelFromMapTable(int regionIndex, string locationName, out DFPosition mapPixel)
        {
            mapPixel = new DFPosition(0, 0);
            if (regionIndex < 0 || string.IsNullOrEmpty(locationName))
                return false;
            try
            {
                if (DaggerfallUnity.Instance == null || DaggerfallUnity.Instance.ContentReader == null
                    || DaggerfallUnity.Instance.ContentReader.MapFileReader == null)
                    return false;

                DFRegion region = DaggerfallUnity.Instance.ContentReader.MapFileReader.GetRegion(regionIndex);
                if (region.MapNames == null || region.MapTable == null || region.MapNameLookup == null)
                    return false;
                if (!region.MapNameLookup.ContainsKey(locationName))
                    return false;
                int idx = region.MapNameLookup[locationName];
                if (idx < 0 || idx >= region.MapTable.Length)
                    return false;
                mapPixel = MapsFile.LongitudeLatitudeToMapPixel(
                    (int)region.MapTable[idx].Longitude, region.MapTable[idx].Latitude);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Session-cached origin-town map pixel for turn-in navigation.
        /// Prefer OriginMapId (zero MAPS.BSA); else OriginTown in OriginRegion / current region.
        /// Same cache as <see cref="TryGetContractTargetMapPixel"/>.
        /// </summary>
        public static bool TryGetContractOriginMapPixel(ModernContractState contract, out DFPosition mapPixel)
        {
            mapPixel = new DFPosition(0, 0);
            if (contract == null)
                return false;

            try
            {
                // OriginMapId encodes world pixel in the low 20 bits -- no MAPS.BSA needed.
                if (contract.OriginMapId != 0)
                {
                    string idKey = "mapid|" + contract.OriginMapId;
                    if (TryGetCachedMapPixel(idKey, out mapPixel))
                        return true;
                    mapPixel = MapsFile.GetPixelFromPixelID(contract.OriginMapId & 0x000fffff);
                    CacheMapPixel(idKey, mapPixel);
                    return true;
                }

                if (string.IsNullOrEmpty(contract.OriginTown))
                    return false;
                if (DaggerfallUnity.Instance == null || DaggerfallUnity.Instance.ContentReader == null)
                    return false;

                string regionName = contract.OriginRegion;
                if (string.IsNullOrEmpty(regionName)
                    && GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                    regionName = GameManager.Instance.PlayerGPS.CurrentRegionName;

                int regionIndex = -1;
                if (!string.IsNullOrEmpty(regionName)
                    && DaggerfallUnity.Instance.ContentReader.MapFileReader != null)
                {
                    try
                    {
                        regionIndex = DaggerfallUnity.Instance.ContentReader.MapFileReader.GetRegionIndex(regionName);
                    }
                    catch { /* region name unknown */ }
                }
                if (regionIndex < 0 && GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                    regionIndex = GameManager.Instance.PlayerGPS.CurrentRegionIndex;

                string key = ContractMapPixelCacheKey(regionName, regionIndex, contract.OriginTown);
                if (TryGetCachedMapPixel(key, out mapPixel))
                    return true;

                // Prefer MapTable (no MAPS.BSA reload) before GetLocation.
                if (TryGetLocationMapPixelFromMapTable(regionIndex, contract.OriginTown, out mapPixel))
                {
                    CacheMapPixel(key, mapPixel);
                    return true;
                }

                DFLocation location;
                if (!string.IsNullOrEmpty(regionName)
                    && DaggerfallUnity.Instance.ContentReader.GetLocation(regionName, contract.OriginTown, out location))
                {
                    mapPixel = MapsFile.LongitudeLatitudeToMapPixel(
                        (int)location.MapTableData.Longitude, location.MapTableData.Latitude);
                    CacheMapPixel(key, mapPixel);
                    return true;
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        public static bool TryResolveContractTargetLocation(ModernContractState contract, out DFLocation location)
        {
            location = new DFLocation();
            if (contract == null || string.IsNullOrEmpty(contract.TargetLocationName))
                return false;
            try
            {
                if (DaggerfallUnity.Instance == null || DaggerfallUnity.Instance.ContentReader == null)
                    return false;

                string regionName = contract.OriginRegion;
                if (string.IsNullOrEmpty(regionName)
                    && GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                    regionName = GameManager.Instance.PlayerGPS.CurrentRegionName;

                if (!string.IsNullOrEmpty(regionName)
                    && DaggerfallUnity.Instance.ContentReader.GetLocation(
                        regionName, contract.TargetLocationName, out location))
                    return true;

                int regionIndex = contract.TargetRegionIndex;
                if (regionIndex < 0 && GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                    regionIndex = GameManager.Instance.PlayerGPS.CurrentRegionIndex;
                if (regionIndex < 0)
                    return false;

                DFRegion region = DaggerfallUnity.Instance.ContentReader.MapFileReader.GetRegion(regionIndex);
                if (region.MapNames == null || region.MapNameLookup == null)
                    return false;
                if (!region.MapNameLookup.ContainsKey(contract.TargetLocationName))
                    return false;
                int idx = region.MapNameLookup[contract.TargetLocationName];
                return DaggerfallUnity.Instance.ContentReader.GetLocation(regionIndex, idx, out location);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Approximate Unity-world point in the direction of the contract target (for HUDCompass lerp).
        /// </summary>
        public static bool TryGetContractTargetWorldHint(ModernContractState contract, out Vector3 worldPos)
        {
            worldPos = Vector3.zero;
            if (contract == null || GameManager.Instance == null || GameManager.Instance.PlayerObject == null)
                return false;

            DFPosition targetPixel;
            if (!TryGetContractTargetMapPixel(contract, out targetPixel))
                return false;
            return TryGetWorldHintFromMapPixel(targetPixel, out worldPos);
        }

        /// <summary>
        /// Cheap world-hint from an already-resolved target map pixel + live player position.
        /// No MAPS.BSA access, no allocations.
        /// </summary>
        public static bool TryGetWorldHintFromMapPixel(DFPosition targetPixel, out Vector3 worldPos)
        {
            worldPos = Vector3.zero;
            if (GameManager.Instance == null || GameManager.Instance.PlayerObject == null
                || GameManager.Instance.PlayerGPS == null)
                return false;

            DFPosition playerPixel = GameManager.Instance.PlayerGPS.CurrentMapPixel;
            float east = targetPixel.X - playerPixel.X;
            float north = playerPixel.Y - targetPixel.Y;
            if (Mathf.Abs(east) < 0.01f && Mathf.Abs(north) < 0.01f)
                return false;

            Vector3 playerPos = GameManager.Instance.PlayerObject.transform.position;
            // Unit-scale offset is enough for compass bearing; map Y grows south so north = -dY.
            worldPos = playerPos + new Vector3(east, 0f, north);
            return true;
        }

        public static bool IsPlayerAtTownSettlement()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerGPS == null)
                return false;
            if (GameManager.Instance.IsPlayerInsideDungeon)
                return false;
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (!gps.HasCurrentLocation || !gps.CurrentLocation.Loaded)
                return false;
            if (!IsSettlementLocationType(gps.CurrentLocationType))
                return false;
            // Exterior inside the settlement rect, or interior of a building in that settlement.
            if (gps.IsPlayerInLocationRect)
                return true;
            if (GameManager.Instance.IsPlayerInside && !GameManager.Instance.IsPlayerInsideDungeon)
                return true;
            return false;
        }

        public static bool IsSettlementLocationType(DFRegion.LocationTypes type)
        {
            switch (type)
            {
                case DFRegion.LocationTypes.TownCity:
                case DFRegion.LocationTypes.TownHamlet:
                case DFRegion.LocationTypes.TownVillage:
                case DFRegion.LocationTypes.HomeFarms:
                case DFRegion.LocationTypes.HomeWealthy:
                case DFRegion.LocationTypes.HomePoor:
                case DFRegion.LocationTypes.ReligionTemple:
                case DFRegion.LocationTypes.ReligionCult:
                case DFRegion.LocationTypes.Tavern:
                    return true;
                default:
                    return false;
            }
        }

        public static bool TryGetCurrentTownScope(out string town, out string region, out int mapId)
        {
            town = string.Empty;
            region = "the Bay";
            mapId = 0;
            if (!IsPlayerAtTownSettlement())
                return false;
            try
            {
                PlayerGPS gps = GameManager.Instance.PlayerGPS;
                town = gps.CurrentLocation.Name;
                string rn = gps.CurrentLocation.RegionName;
                if (!string.IsNullOrEmpty(rn))
                    region = rn;
                mapId = gps.CurrentMapID;
                return mapId > 0 && !string.IsNullOrEmpty(town);
            }
            catch
            {
                return false;
            }
        }

        public static bool IsPlayerAtContractOrigin(ModernContractState c)
        {
            if (c == null || !IsPlayerAtTownSettlement())
                return false;
            try
            {
                PlayerGPS gps = GameManager.Instance.PlayerGPS;
                // Exact MapId match when known -- never fall through to a same-name town elsewhere.
                if (c.OriginMapId != 0)
                    return gps.CurrentMapID == c.OriginMapId;
                if (!string.IsNullOrEmpty(c.OriginTown)
                    && string.Equals(c.OriginTown, gps.CurrentLocation.Name, System.StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            catch { /* GPS mid-transition */ }
            return false;
        }

        /// <summary>
        /// True when the player is inside a dungeon that matches this contract's target location.
        /// Wilderness / town / unrelated-dungeon kills must not count.
        /// </summary>
        public static bool IsPlayerInContractTargetDungeon(ModernContractState c)
        {
            if (c == null || GameManager.Instance == null)
                return false;
            if (GameManager.Instance.PlayerEnterExit == null
                || !GameManager.Instance.PlayerEnterExit.IsPlayerInsideDungeon)
                return false;
            if (GameManager.Instance.PlayerGPS == null || !GameManager.Instance.PlayerGPS.HasCurrentLocation)
                return false;

            try
            {
                DFLocation loc = GameManager.Instance.PlayerGPS.CurrentLocation;
                if (!loc.Loaded)
                    return false;
                if (c.TargetMapId != 0)
                    return loc.MapTableData.MapId == c.TargetMapId;
                if (!string.IsNullOrEmpty(c.TargetLocationName))
                {
                    return string.Equals(
                        c.TargetLocationName,
                        loc.Name,
                        System.StringComparison.OrdinalIgnoreCase);
                }
            }
            catch { /* GPS / interior mid-transition */ }
            return false;
        }

        public static int GetContractKillTarget(ModernContractState c)
        {
            if (c == null)
                return 3;

            // Non-combat open-camp archetypes intentionally author TargetFoeCount=0.
            // Honor that zero — do not fall back to legacy 3–5 hostile spawns.
            ContractArchetypeKind kind = GetContractArchetype(c);
            if (c.TargetFoeCount <= 0
                && (kind == ContractArchetypeKind.SceneDeduction
                    || kind == ContractArchetypeKind.DebtMoralCall
                    || kind == ContractArchetypeKind.RuinSurvey
                    || kind == ContractArchetypeKind.WardCleansing))
            {
                return 0;
            }

            int baseline;
            // Prefer tier-authored TargetFoeCount when present (Phase 2B).
            if (c.TargetFoeCount > 0)
            {
                baseline = c.TargetFoeCount;
            }
            else if (c.VenueKind == ContractVenueKind.TownHideout)
            {
                // 2-3 foes — snappy indoor raid. Prefer investigate=2, others=3.
                // Legacy fallback for ClassicKill / combat-required archetypes only.
                baseline = c.Type == "investigate" ? 2 : 3;
            }
            else if (c.VenueKind == ContractVenueKind.WildernessCamp)
            {
                // 3-5 foes — open-air skirmish.
                if (c.Type == "investigate")
                    baseline = 3;
                else if (c.Type == "hunt")
                    baseline = 5;
                else
                    baseline = 4;
            }
            else if (c.Type == "hunt")
                baseline = 6;
            else if (c.Type == "investigate")
                baseline = 2;
            else if (c.Type == "bounty")
                baseline = 4;
            else
                baseline = 3;

            int extra = c.ExtraKillBonus > 0 ? c.ExtraKillBonus : 0;
            return baseline + extra;
        }

        /// <summary>ASCII venue location line for board / chronicle detail.</summary>
        public static string FormatContractVenueLocationLine(ModernContractState c)
        {
            if (c == null)
                return string.Empty;
            if (c.VenueKind == ContractVenueKind.TownHideout)
            {
                string building = !string.IsNullOrEmpty(c.TargetBuildingName)
                    ? c.TargetBuildingName
                    : (!string.IsNullOrEmpty(c.TargetLocationName) ? c.TargetLocationName : "Residence");
                return "Location: " + building + " (In Town)";
            }
            if (c.VenueKind == ContractVenueKind.WildernessCamp)
            {
                string site = !string.IsNullOrEmpty(c.TargetLocationName) ? c.TargetLocationName : "Open Camp";
                return "Location: " + site + " (Open Camp)";
            }
            string dungeon = !string.IsNullOrEmpty(c.TargetLocationName) ? c.TargetLocationName : "a nearby dungeon";
            return "Location: " + dungeon + " (Dungeon)";
        }

        public static int GetContractKillProgress(ModernContractState c)
        {
            if (c == null || !c.Accepted || c.Completed)
                return 0;
            // Per-contract dungeon kills only (never global EnemiesSlain / wilderness).
            return c.KillsCompleted < 0 ? 0 : c.KillsCompleted;
        }

        public static bool IsContractObjectiveMet(ModernContractState c)
        {
            if (c == null || !c.Accepted || c.Completed || ModernQuestStateStore.Instance == null)
                return false;
            if (GetContractArchetype(c) == ContractArchetypeKind.ClassicKill)
                return GetContractKillProgress(c) >= GetContractKillTarget(c);
            return c.ObjectiveComplete;
        }

        public static bool CanTurnInContract(ModernContractState c)
        {
            return IsContractObjectiveMet(c) && IsPlayerAtContractOrigin(c);
        }

        public static int GetContractObjectiveCount(ModernContractState c)
        {
            ContractTemplate t;
            if (TryGetTemplateForContract(c, out t) && t.ObjectiveCount > 0)
                return t.ObjectiveCount;
            ContractArchetypeKind kind = GetContractArchetype(c);
            if (kind == ContractArchetypeKind.SceneDeduction
                || kind == ContractArchetypeKind.WardCleansing
                || kind == ContractArchetypeKind.RuinSurvey)
                return 3;
            return 1;
        }

        /// <summary>
        /// Single crisp header line: Reward / From / Due (ASCII, warm gold on the journal stage row).
        /// </summary>
        public static string FormatContractMetaLine(ModernContractState c)
        {
            if (c == null)
                return string.Empty;

            var parts = new System.Collections.Generic.List<string>(3);
            if (c.GoldReward > 0)
                parts.Add("Reward: " + c.GoldReward + " gp");
            if (!string.IsNullOrEmpty(c.OriginTown))
                parts.Add("From: " + c.OriginTown);
            string due = FormatContractDueShort(c);
            if (!string.IsNullOrEmpty(due))
                parts.Add(due);

            if (parts.Count == 0)
                return string.Empty;
            return string.Join("  |  ", parts.ToArray());
        }

        /// <summary>
        /// Live objective line for journal / board detail (includes kill progress when accepted).
        /// </summary>
        public static string FormatContractObjectiveLine(ModernContractState c)
        {
            if (c == null)
                return "Complete the contract objective.";

            string origin = string.IsNullOrEmpty(c.OriginTown) ? "the origin town" : c.OriginTown;
            if (c.Accepted && IsContractObjectiveMet(c))
            {
                if (IsPlayerAtContractOrigin(c))
                    return "Ready to turn in here. Open Journal or Board.";
                return "Objective complete. Return to " + origin + " to turn in.";
            }

            // Prefer a fresh directional hint so older ObjectiveHint text without cardinals stays current.
            string hint = BuildContractObjectiveHint(c);
            if (string.IsNullOrEmpty(hint))
                hint = !string.IsNullOrEmpty(c.ObjectiveHint)
                    ? c.ObjectiveHint
                    : "Complete the contract objective.";

            // Callers that show an "OBJECTIVE" section header should strip any residual prefix;
            // prefer bare hint text so the header is never duplicated.
            if (!c.Accepted)
                return hint;

            ContractArchetypeKind kind = GetContractArchetype(c);
            if (kind == ContractArchetypeKind.ClassicKill)
            {
                int target = GetContractKillTarget(c);
                int current = Mathf.Min(GetContractKillProgress(c), target);
                // Parentheses keep "1/6" glued so the hyphen never wraps alone onto a new line.
                return hint + " (" + current + "/" + target + ")";
            }

            string line = hint;
            int objCount = GetContractObjectiveCount(c);
            if (objCount > 1)
            {
                int progress = Mathf.Clamp(c.ObjectiveProgress, 0, objCount);
                line += " (" + progress + "/" + objCount + ")";
            }
            string suffix = FormatArchetypeObjectiveSuffix(c);
            if (!string.IsNullOrEmpty(suffix))
                line += " " + suffix;
            return line;
        }

        /// <summary>Authored status suffixes for nightfall stakeouts and similar.</summary>
        public static string FormatArchetypeObjectiveSuffix(ModernContractState c)
        {
            if (c == null || !c.Accepted || c.ObjectiveComplete)
                return string.Empty;
            if (GetContractArchetype(c) != ContractArchetypeKind.NightfallStakeout)
                return string.Empty;

            ContractArchetypeContent.StakeoutContent stake;
            if (!ContractArchetypeContent.TryGetStakeout(c.TemplateId, out stake))
                return string.Empty;

            if (IsNightfallWindow())
                return c.NightTargetSpawned ? stake.NightSuffix : stake.NightSuffix;
            return stake.DaySuffix;
        }

        public static bool IsNightfallWindow()
        {
            try
            {
                if (DaggerfallUnity.Instance == null || DaggerfallUnity.Instance.WorldTime == null)
                    return false;
                int hour = DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.Hour;
                return hour >= 20 || hour < 5;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Compact HUD / pin body for a tracked contract — live progress + direction, never stale.
        /// Outdoors: "The Gathering of Evelyna (NW, ~2h on foot) (0/4)". Otherwise includes "NW of Town".
        /// When the kill goal is met: return-to-origin guidance, or ready-to-turn-in instructions at origin.
        /// </summary>
        public static string FormatContractLivePin(ModernContractState c)
        {
            if (c == null)
                return string.Empty;

            string origin = string.IsNullOrEmpty(c.OriginTown) ? "town" : c.OriginTown;
            if (IsContractObjectiveMet(c))
            {
                if (IsPlayerAtContractOrigin(c))
                    return "Ready to turn in here\nOpen Journal or Board";

                bool outdoors = GameManager.Instance != null
                    && !GameManager.Instance.IsPlayerInside
                    && !GameManager.Instance.IsPlayerInsideDungeon;
                if (outdoors)
                {
                    string travel = FormatContractOriginTravelTimeFromPlayer(c);
                    if (!string.IsNullOrEmpty(travel))
                        return "Return to " + origin + " to turn in (" + travel + ")";
                }
                return "Return to " + origin + " to turn in";
            }

            ContractArchetypeKind pinKind = GetContractArchetype(c);
            int target;
            int current;
            if (pinKind == ContractArchetypeKind.ClassicKill)
            {
                target = GetContractKillTarget(c);
                current = Mathf.Min(GetContractKillProgress(c), target);
            }
            else
            {
                target = GetContractObjectiveCount(c);
                current = Mathf.Clamp(c.ObjectiveProgress, 0, target);
            }

            // Town hideout: "Raid <Building> (k/t)" (+ "In <OriginTown>" when away).
            if (c.VenueKind == ContractVenueKind.TownHideout)
            {
                string building = !string.IsNullOrEmpty(c.TargetBuildingName)
                    ? c.TargetBuildingName
                    : (!string.IsNullOrEmpty(c.TargetLocationName) ? c.TargetLocationName : "Residence");
                string verb = pinKind == ContractArchetypeKind.ClassicKill ? "Raid " : "Investigate ";
                string line = verb + building;
                if (target > 1 || pinKind == ContractArchetypeKind.ClassicKill)
                    line += " (" + current + "/" + target + ")";
                string suffix = FormatArchetypeObjectiveSuffix(c);
                if (!string.IsNullOrEmpty(suffix))
                    line += "\n" + suffix;
                if (!IsPlayerAtContractOrigin(c) && !string.IsNullOrEmpty(c.OriginTown))
                    line += "\nIn " + c.OriginTown;
                return line;
            }

            // Wilderness camp: "Clear <Camp> (k/t)" + travel cue outdoors.
            if (c.VenueKind == ContractVenueKind.WildernessCamp)
            {
                string site = !string.IsNullOrEmpty(c.TargetLocationName)
                    ? c.TargetLocationName
                    : "Open Camp";
                string verb = pinKind == ContractArchetypeKind.ClassicKill ? "Clear " : "Reach ";
                string line = verb + site;
                if (target > 1 || pinKind == ContractArchetypeKind.ClassicKill)
                    line += " (" + current + "/" + target + ")";
                string suffix = FormatArchetypeObjectiveSuffix(c);
                if (!string.IsNullOrEmpty(suffix))
                    line += "\n" + suffix;
                bool outdoorsCamp = GameManager.Instance != null
                    && !GameManager.Instance.IsPlayerInside
                    && !GameManager.Instance.IsPlayerInsideDungeon;
                if (outdoorsCamp)
                {
                    string travel = FormatContractTravelTimeFromPlayer(c);
                    if (!string.IsNullOrEmpty(travel))
                        line += "\n" + travel;
                }
                return line;
            }

            string dungeonSite = !string.IsNullOrEmpty(c.TargetLocationName)
                ? c.TargetLocationName
                : (!string.IsNullOrEmpty(c.Title) ? c.Title : "Contract");

            string dirTag = string.Empty;
            bool outdoorsKill = GameManager.Instance != null
                && !GameManager.Instance.IsPlayerInside
                && !GameManager.Instance.IsPlayerInsideDungeon;
            if (outdoorsKill)
            {
                string bearing = FormatContractBearingFromPlayer(c);
                string travel = FormatContractTravelTimeFromPlayer(c);
                if (!string.IsNullOrEmpty(bearing) && !string.IsNullOrEmpty(travel))
                    dirTag = " (" + bearing + ", " + travel + ")";
                else if (!string.IsNullOrEmpty(bearing))
                    dirTag = " (" + bearing + ")";
                else if (!string.IsNullOrEmpty(travel))
                    dirTag = " (" + travel + ")";
            }
            if (string.IsNullOrEmpty(dirTag))
            {
                string relative = FormatContractCardinalFromOrigin(c);
                if (!string.IsNullOrEmpty(relative))
                    dirTag = " (" + relative + ")";
            }

            // No leading hyphen — wraps cleanly as "Site (NW) (1/6)" instead of "- 1 / 6".
            if (pinKind == ContractArchetypeKind.ClassicKill || target > 1)
                return dungeonSite + dirTag + " (" + current + "/" + target + ")";
            return dungeonSite + dirTag;
        }

        /// <summary>
        /// Board / chronicle faction stakes line. Authored BoardStakesLine when present;
        /// classic templates derive from sponsor + optional Quiet Cut.
        /// </summary>
        public static int GetEffectiveThreatTier(ModernContractState c)
        {
            if (c == null)
                return ContractThreatTier.Common;
            int tier = c.ThreatTier;
            if (tier <= 0)
                tier = ContractThreatTier.Common;
            return Mathf.Clamp(tier, ContractThreatTier.Common, ContractThreatTier.Legendary);
        }

        /// <summary>True when the posting has no kill target (survey / recovery / non-combat).</summary>
        public static bool IsNonCombatContract(ModernContractState c)
        {
            return c != null && GetContractKillTarget(c) <= 0;
        }

        public static string FormatThreatTierBadge(int threatTier)
        {
            int tier = Mathf.Clamp(threatTier <= 0 ? 1 : threatTier, 1, 5);
            // Clean wax-seal labels — no oversized asterisk trails.
            switch (tier)
            {
                case 2: return "[II · Dangerous]";
                case 3: return "[III · Perilous]";
                case 4: return "[IV · Deadly]";
                case 5: return "[V · Legendary]";
                default: return "[I · Common]";
            }
        }

        public static string FormatThreatTierBadge(ModernContractState c)
        {
            if (IsNonCombatContract(c))
                return "[NON-COMBAT]";
            return FormatThreatTierBadge(GetEffectiveThreatTier(c));
        }

        public static string FormatCompactThreatTag(ModernContractState c)
        {
            if (IsNonCombatContract(c))
                return "[NC]";
            int tier = GetEffectiveThreatTier(c);
            switch (tier)
            {
                case 2: return "[II]";
                case 3: return "[III]";
                case 4: return "[IV]";
                case 5: return "[V]";
                default: return "[I]";
            }
        }

        public static Color GetThreatSealTextColor(ModernContractState c)
        {
            if (IsNonCombatContract(c))
                return new Color(0.85f, 0.78f, 0.62f);
            return GetThreatSealTextColor(GetEffectiveThreatTier(c));
        }

        public static Color GetThreatSealTextColor(int threatTier)
        {
            switch (Mathf.Clamp(threatTier <= 0 ? 1 : threatTier, 1, 5))
            {
                case 2: return new Color(0.72f, 0.77f, 0.83f);
                case 3: return new Color(0.86f, 0.92f, 1.00f);
                case 4: return new Color(0.96f, 0.77f, 0.26f);
                case 5: return new Color(0.91f, 0.27f, 0.27f);
                default: return new Color(0.80f, 0.55f, 0.32f);
            }
        }

        public static Color GetThreatSealBgColor(ModernContractState c)
        {
            if (IsNonCombatContract(c))
                return new Color(0.20f, 0.18f, 0.13f, 0.95f);
            return GetThreatSealBgColor(GetEffectiveThreatTier(c));
        }

        public static Color GetThreatSealBgColor(int threatTier)
        {
            switch (Mathf.Clamp(threatTier <= 0 ? 1 : threatTier, 1, 5))
            {
                case 2: return new Color(0.16f, 0.19f, 0.24f, 0.95f);
                case 3: return new Color(0.14f, 0.20f, 0.30f, 0.95f);
                case 4: return new Color(0.28f, 0.21f, 0.05f, 0.95f);
                case 5: return new Color(0.30f, 0.07f, 0.07f, 0.95f);
                default: return new Color(0.24f, 0.16f, 0.09f, 0.95f);
            }
        }

        public static string FormatContractStakesLine(ModernContractState c)
        {
            if (c == null)
                return string.Empty;

            string badge = FormatThreatTierBadge(c);
            string standing = FormatContractStandingOnly(c);
            if (string.IsNullOrEmpty(standing))
                return badge;
            return badge + " | " + standing;
        }

        static string FormatContractStandingOnly(ModernContractState c)
        {
            ContractTemplate t;
            bool hasTemplate = TryGetTemplateForContract(c, out t);
            bool specialist = hasTemplate && (t.Specialist || t.Archetype == ContractArchetypeKind.SpecialistJob);

            // Prefer numeric profile formatting so board/journal never show "+Nobility +6".
            if (hasTemplate && t.Archetype != ContractArchetypeKind.ClassicKill && t.StandardStakes.IsSet)
            {
                string built = FormatProfileStakesSummary(t);
                if (specialist)
                    return "[Specialist - Stealth or Force]  " + built;
                return built;
            }

            if (hasTemplate && !string.IsNullOrEmpty(t.BoardStakesLine))
            {
                string rewritten = RewriteBoardStakesLine(t.BoardStakesLine, specialist);
                if (specialist)
                    return "[Specialist - Stealth or Force]  " + rewritten;
                return rewritten;
            }

            // Classic: plain-English Bailiff / Broker turn-in stakes (no double signs).
            ModernFactionGroup sponsor = ModernFactionStanding.ResolveSponsorGroup(c.Title);
            if (c.SponsorGroup > 0 && c.SponsorGroup <= 4)
                sponsor = (ModernFactionGroup)c.SponsorGroup;
            int grant = Mathf.Max(1, c.RepDelta);
            string line = "Standard turn-in (Bailiff): "
                + ModernFactionStanding.GroupDisplayName(sponsor) + " +" + grant;
            if (ModernFactionStanding.CanOfferShadyTurnIn(c))
            {
                line += " | Alternate turn-in (Broker): Underworld +4, Nobility -3";
                if (sponsor != ModernFactionGroup.Underworld && sponsor != ModernFactionGroup.Nobility)
                    line += ", " + ModernFactionStanding.GroupDisplayName(sponsor) + " -2";
            }
            return line;
        }

        /// <summary>
        /// Level-weighted Contract Board spawn frequency ONLY.
        /// This table NEVER changes a seal's enemy strength, enemy pool, foe count, or threat tier label.
        /// Lower seals never vanish; a Lv 1 player can still roll a Legendary posting.
        /// </summary>
        public static int RollThreatTierFromPlayerLevel(int playerLevel, System.Random rng)
        {
            int level = Mathf.Max(1, playerLevel);
            int roll = rng != null ? rng.Next(100) : UnityEngine.Random.Range(0, 100);
            if (level <= 3)
            {
                // 55 / 30 / 10 / 4 / 1
                if (roll < 55) return ContractThreatTier.Common;
                if (roll < 85) return ContractThreatTier.Dangerous;
                if (roll < 95) return ContractThreatTier.Perilous;
                if (roll < 99) return ContractThreatTier.Deadly;
                return ContractThreatTier.Legendary;
            }
            if (level <= 7)
            {
                // 25 / 38 / 23 / 10 / 4
                if (roll < 25) return ContractThreatTier.Common;
                if (roll < 63) return ContractThreatTier.Dangerous;
                if (roll < 86) return ContractThreatTier.Perilous;
                if (roll < 96) return ContractThreatTier.Deadly;
                return ContractThreatTier.Legendary;
            }
            if (level <= 12)
            {
                // 12 / 22 / 34 / 22 / 10
                if (roll < 12) return ContractThreatTier.Common;
                if (roll < 34) return ContractThreatTier.Dangerous;
                if (roll < 68) return ContractThreatTier.Perilous;
                if (roll < 90) return ContractThreatTier.Deadly;
                return ContractThreatTier.Legendary;
            }
            if (level <= 17)
            {
                // 6 / 13 / 27 / 34 / 20
                if (roll < 6) return ContractThreatTier.Common;
                if (roll < 19) return ContractThreatTier.Dangerous;
                if (roll < 46) return ContractThreatTier.Perilous;
                if (roll < 80) return ContractThreatTier.Deadly;
                return ContractThreatTier.Legendary;
            }
            // 18+: 3 / 8 / 22 / 35 / 32
            if (roll < 3) return ContractThreatTier.Common;
            if (roll < 11) return ContractThreatTier.Dangerous;
            if (roll < 33) return ContractThreatTier.Perilous;
            if (roll < 68) return ContractThreatTier.Deadly;
            return ContractThreatTier.Legendary;
        }

        /// <summary>Tier foe-count range for camp (or hideout when <paramref name="townHideout"/>).</summary>
        public static int RollTierEnemyCount(int threatTier, bool townHideout, System.Random rng)
        {
            int tier = Mathf.Clamp(threatTier <= 0 ? 1 : threatTier, 1, 5);
            int min;
            int maxExclusive;
            if (townHideout)
            {
                switch (tier)
                {
                    case 2: min = 3; maxExclusive = 5; break; // 3-4
                    case 3: min = 4; maxExclusive = 6; break; // 4-5
                    case 4: min = 4; maxExclusive = 6; break; // 4-5
                    case 5: min = 5; maxExclusive = 6; break; // 5
                    default: min = 2; maxExclusive = 4; break; // 2-3
                }
            }
            else
            {
                switch (tier)
                {
                    case 2: min = 4; maxExclusive = 6; break; // 4-5
                    case 3: min = 5; maxExclusive = 7; break; // 5-6
                    case 4: min = 6; maxExclusive = 8; break; // 6-7
                    case 5: min = 6; maxExclusive = 9; break; // 6-8
                    default: min = 3; maxExclusive = 5; break; // 3-4
                }
            }
            if (rng != null)
                return rng.Next(min, maxExclusive);
            return UnityEngine.Random.Range(min, maxExclusive);
        }

        public static float GetThreatTierGoldMultiplier(int threatTier)
        {
            switch (Mathf.Clamp(threatTier <= 0 ? 1 : threatTier, 1, 5))
            {
                case 2: return 1.8f;
                case 3: return 3.0f;
                case 4: return 4.8f;
                case 5: return 7.5f;
                default: return 1.0f;
            }
        }

        /// <summary>
        /// Deterministic 1-line in-world hazard warning, hashed by ContractId so it stays
        /// consistent across board re-opens. Authored copy is FINAL — do not rewrite.
        /// </summary>
        public static string GetContractHazardNote(ModernContractState contract)
        {
            if (contract == null)
                return string.Empty;

            if (IsNonCombatContract(contract))
            {
                string[] quiet =
                {
                    "No hostiles reported -- survey and recovery only.",
                    "Quiet site per local scouts; keep your eyes open anyway.",
                    "Civilian commission -- no armed resistance expected.",
                };
                return quiet[StableContractHash(contract.ContractId) % quiet.Length];
            }

            int tier = GetEffectiveThreatTier(contract);
            string theme = ContractTierCopyRewriter.NormalizeTheme(contract.TargetFoeTheme);
            if (theme == "raiders")
                theme = "bandits";

            if (tier <= 1)
            {
                if (theme == "bandits")
                {
                    string[] banditCommon =
                    {
                        "Local cutthroats and road-thieves; light leather and iron.",
                        "Unorganized highwaymen working the road edges.",
                    };
                    return banditCommon[StableContractHash(contract.ContractId) % banditCommon.Length];
                }
                if (theme == "thieves") return "Pickpockets and petty burglars; quick feet, thin steel.";
                if (theme == "cultists") return "Stray hedge-mages and novice acolytes spotted after dusk.";
                if (theme == "undead") return "Restless skeletons and shambling dead near the cairns.";
                if (theme == "beasts") return "Packs of hungry wolves and feral beasts prowling the brush.";
                if (theme == "orcs") return "Young orc raiders testing the border farms.";
                return "Local cutthroats and road-thieves; light leather and iron.";
            }
            if (tier == 2)
            {
                if (theme == "bandits")
                {
                    string[] banditDangerous =
                    {
                        "Armed brigands with archers watching the perimeter.",
                        "Drilled outlaw crew holding a fortified camp.",
                    };
                    return banditDangerous[StableContractHash(contract.ContractId) % banditDangerous.Length];
                }
                if (theme == "thieves") return "Guild rogues and roof-archers; expect ambushes in tight corners.";
                if (theme == "cultists") return "Robe-wearing casters and spellswords guarding the ritual ground.";
                if (theme == "undead") return "Plague-ridden zombies and shrieking harpies among the stones.";
                if (theme == "beasts") return "Cave bears and aggressive stalkers; one courier barely escaped.";
                if (theme == "orcs") return "Seasoned orc raiders with heavy axes and shields.";
                return "Armed brigands with archers watching the perimeter.";
            }
            if (tier == 3)
            {
                if (theme == "bandits")
                {
                    string[] banditPerilous =
                    {
                        "Veteran sellswords and battlemages -- two hired blades never returned.",
                        "Heavy steel and arcane support reported behind the walls.",
                    };
                    return banditPerilous[StableContractHash(contract.ContractId) % banditPerilous.Length];
                }
                if (theme == "thieves") return "Contract killers and shadow-blades; bring poison cures.";
                if (theme == "cultists") return "Bound atronachs and battle-sorcerers patrolling the sanctum.";
                if (theme == "undead") return "Wraiths and stone gargoyles; mundane iron will barely scratch them.";
                if (theme == "beasts") return "Lycanthropes and apex predators -- carry silver steel.";
                if (theme == "orcs") return "Orc sergeants and shamans rallying a full warband.";
                return "Veteran sellswords and battlemages -- two hired blades never returned.";
            }
            if (tier == 4)
            {
                if (theme == "thieves") return "Master assassins and nightblades; lethal on the first strike.";
                if (theme == "cultists") return "Lesser daedra summoned openly; heavy spell-wards strongly advised.";
                if (theme == "undead") return "Vampires and elder wraiths stalking the crypts -- prepare paralysis wards.";
                if (theme == "beasts") return "Daedroth and monstrous beasts tearing apart passing patrols.";
                if (theme == "orcs") return "Armored orc warlords and blood-shamans; expect brutal close quarters.";
                return "Notorious warlords and rogue battlemages -- town guard refuses to enter.";
            }

            // Tier 5 Legendary
            if (theme == "thieves") return "Crimson seal: grandmaster killers and arch-mages -- enter only if prepared to die.";
            if (theme == "cultists") return "Crimson seal: Daedra Lords walking in flesh -- only seasoned champions survive.";
            if (theme == "undead") return "Crimson seal: Ancient Lich and elder vampires -- bring your strongest wards and silver.";
            if (theme == "beasts") return "Crimson seal: apex daedric horrors -- the bailiff urges all but masters to stay away.";
            if (theme == "orcs") return "Crimson seal: Orc Warlord host -- a full legion could bleed taking this ground.";
            return "Crimson seal: legendary outlaw warband -- entire garrisons have fallen here.";
        }

        static int StableContractHash(string contractId)
        {
            if (string.IsNullOrEmpty(contractId))
                return 0;
            unchecked
            {
                int h = 23;
                for (int i = 0; i < contractId.Length; i++)
                    h = h * 31 + contractId[i];
                if (h < 0)
                    h = -h;
                if (h < 0)
                    h = 0;
                return h;
            }
        }

        static string FormatProfileStakesSummary(ContractTemplate t)
        {
            if (t.Specialist || t.Archetype == ContractArchetypeKind.SpecialistJob)
            {
                // Quiet = AlternateStakes, Force = StandardStakes (as authored in T2).
                string quiet = FormatProfileDeltasCompact(t.AlternateStakes, null);
                string force = FormatProfileDeltasCompact(t.StandardStakes, null);
                return "Quiet: " + quiet + " | Force: " + force;
            }
            if (t.HasAlternate && t.AlternateStakes.IsSet)
            {
                string std = FormatProfileDeltasCompact(t.StandardStakes, null);
                string alt = FormatProfileDeltasCompact(t.AlternateStakes, null);
                return "Standard turn-in (Bailiff): " + std
                    + " | Alternate turn-in (Broker): " + alt;
            }
            return "Standard turn-in (Bailiff): " + FormatProfileDeltasCompact(t.StandardStakes, null);
        }

        static string FormatProfileDeltasCompact(FactionRepProfile profile, string prefix)
        {
            var parts = new List<string>(5);
            AppendDeltaPart(parts, ModernFactionGroup.Commonfolk, profile.Commonfolk);
            AppendDeltaPart(parts, ModernFactionGroup.Merchants, profile.Merchants);
            AppendDeltaPart(parts, ModernFactionGroup.Nobility, profile.Nobility);
            AppendDeltaPart(parts, ModernFactionGroup.Scholars, profile.Scholars);
            AppendDeltaPart(parts, ModernFactionGroup.Underworld, profile.Underworld);
            string joined = parts.Count == 0 ? "(none)" : string.Join(", ", parts.ToArray());
            if (!string.IsNullOrEmpty(prefix))
                return prefix + joined;
            return joined;
        }

        static void AppendDeltaPart(List<string> parts, ModernFactionGroup group, int delta)
        {
            if (delta == 0 || parts == null)
                return;
            // Plain English: "Nobility +6" / "Underworld -3" — never "+Nobility +6".
            parts.Add(ModernFactionStanding.GroupDisplayName(group) + " "
                + (delta > 0 ? "+" : string.Empty) + delta);
        }

        /// <summary>
        /// Rewrite authored BoardStakesLine copy into plain-English labels without double signs.
        /// </summary>
        static string RewriteBoardStakesLine(string line, bool specialist)
        {
            if (string.IsNullOrEmpty(line))
                return string.Empty;

            string s = line.Trim();
            s = s.Replace("Quiet Cut:", "Alternate turn-in (Broker):");
            s = s.Replace(" | Alt: ", " | Alternate turn-in (Broker): ");
            s = s.Replace("| Alt: ", " | Alternate turn-in (Broker): ");
            if (s.StartsWith("Standing: ", System.StringComparison.Ordinal))
                s = s.Substring("Standing: ".Length);

            // Strip a leading '+' immediately before a faction name ("+Nobility" -> "Nobility").
            var sb = new System.Text.StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (ch == '+' && i + 1 < s.Length && char.IsLetter(s[i + 1]))
                    continue;
                sb.Append(ch);
            }
            s = sb.ToString();

            if (specialist)
            {
                s = s.Replace("Quiet ", "Quiet: ");
                s = s.Replace("Force ", "Force: ");
                s = s.Replace("Quiet: :", "Quiet: ");
                s = s.Replace("Force: :", "Force: ");
                return s.Trim();
            }

            if (s.StartsWith("Standard turn-in", System.StringComparison.Ordinal)
                || s.StartsWith("Alternate turn-in", System.StringComparison.Ordinal))
                return s.Trim();

            return ("Standard turn-in (Bailiff): " + s).Trim();
        }

        /// <summary>Travel-time hint from the player to the contract origin town (on foot).</summary>
        public static string FormatContractOriginTravelTimeFromPlayer(ModernContractState contract)
        {
            if (contract == null)
                return string.Empty;
            DFPosition originPixel;
            if (!TryGetContractOriginMapPixel(contract, out originPixel))
                return string.Empty;
            DFPosition playerPixel = TravelTimeCalculator.GetPlayerTravelPosition();
            return FormatTravelTimeHint(playerPixel, originPixel);
        }

        /// <summary>Short 8-way bearing from the player toward the contract origin town ("NW").</summary>
        public static string FormatContractOriginBearingFromPlayer(ModernContractState contract)
        {
            if (contract == null)
                return string.Empty;
            if (GameManager.Instance == null || GameManager.Instance.PlayerGPS == null)
                return string.Empty;

            DFPosition originPixel;
            if (!TryGetContractOriginMapPixel(contract, out originPixel))
                return string.Empty;

            DFPosition playerPixel = GameManager.Instance.PlayerGPS.CurrentMapPixel;
            return CardinalFromMapDelta(
                originPixel.X - playerPixel.X,
                playerPixel.Y - originPixel.Y);
        }

        /// <summary>ASCII confirmation after a successful contract turn-in.</summary>
        public static string FormatContractTurnInConfirmation(int gold, string bonusArmorName)
        {
            if (gold < 0)
                gold = 0;
            if (!string.IsNullOrEmpty(bonusArmorName))
                return "Turned in! +" + gold + " gold & " + bonusArmorName;
            return "Turned in! +" + gold + " gold";
        }

        /// <summary>Structured payout details from <see cref="TurnInContract"/>.</summary>
        public struct ContractTurnInPayout
        {
            public int Gold;
            public int Rep;
            public string BonusArmorName;
            public string Confirmation;
        }

        public static string FormatContractDueShort(ModernContractState c)
        {
            if (c == null || c.DeadlineGameSeconds <= 0)
                return string.Empty;
            double now = GetWorldSeconds();
            double remaining = c.DeadlineGameSeconds - now;
            if (remaining <= 0)
                return "Due: overdue";
            int days = Mathf.Max(1, Mathf.CeilToInt((float)(remaining / 86400.0)));
            return "Due: " + days + "d left";
        }

        /// <summary>
        /// Credit kills to matching accepted contracts and refresh HUD.
        /// Dungeon: only kills inside the contract's target dungeon.
        /// Hideout / camp: only foes tagged with <see cref="ModernContractTargetTag"/> for that contract.
        /// </summary>
        void NotifyContractKillProgress(string taggedContractId = null)
        {
            if (ModernQuestStateStore.Instance == null)
                return;

            var accepted = ModernQuestStateStore.Instance.GetAcceptedContracts();
            if (accepted == null || accepted.Count == 0)
                return;

            string trackedTitle = null;
            if (QuestPinStore.Instance != null)
            {
                for (int i = 0; i < accepted.Count; i++)
                {
                    ModernContractState c = accepted[i];
                    if (c == null || string.IsNullOrEmpty(c.Title))
                        continue;
                    if (QuestPinStore.Instance.IsModernObjectivePinned(c.Title))
                    {
                        trackedTitle = c.Title;
                        break;
                    }
                }
            }

            bool anyCredited = false;
            ModernContractState toastContract = null;
            for (int i = 0; i < accepted.Count; i++)
            {
                ModernContractState c = accepted[i];
                if (c == null || c.Completed || !c.Accepted)
                    continue;

                bool credit = false;
                if (c.VenueKind == ContractVenueKind.TownHideout
                    || c.VenueKind == ContractVenueKind.WildernessCamp)
                {
                    // Exact tag match — works for hideout raids and open camps.
                    if (!string.IsNullOrEmpty(taggedContractId)
                        && string.Equals(c.ContractId, taggedContractId, System.StringComparison.Ordinal))
                        credit = true;
                }
                else
                {
                    // Dungeon-only matching (legacy + VenueKind.Dungeon).
                    credit = IsPlayerInContractTargetDungeon(c);
                }

                if (!credit)
                    continue;

                ContractArchetypeKind kind = GetContractArchetype(c);
                if (kind != ContractArchetypeKind.ClassicKill)
                {
                    // Creative: track guard kills; named nightfall target completes the objective.
                    c.GuardsKilled++;
                    anyCredited = true;
                    if (kind == ContractArchetypeKind.NightfallStakeout && !c.ObjectiveComplete)
                    {
                        // Named target defeat is also reported via NotifyNamedTargetDefeated;
                        // escort kills alone do not complete the stakeout.
                    }
                    continue;
                }

                c.KillsCompleted++;
                anyCredited = true;

                if (!string.IsNullOrEmpty(trackedTitle))
                {
                    if (string.Equals(c.Title, trackedTitle, System.StringComparison.Ordinal))
                        toastContract = c;
                }
                else if (toastContract == null)
                {
                    toastContract = c;
                }
            }

            if (!anyCredited)
                return;

            ModernQuestStateStore.Instance.Save();

            if (toastContract != null)
            {
                int target = GetContractKillTarget(toastContract);
                int progress = GetContractKillProgress(toastContract);
                // Toast while counting, and once when the objective just becomes ready — not every
                // surplus kill after that.
                if (progress > 0 && progress <= target)
                {
                    bool ready = progress >= target;
                    string title = string.IsNullOrEmpty(toastContract.Title) ? "Contract" : toastContract.Title;
                    string origin = string.IsNullOrEmpty(toastContract.OriginTown) ? "town" : toastContract.OriginTown;
                    string msg = ready
                        ? (title + ": Ready to turn in at " + origin)
                        : (title + ": (" + progress + "/" + target + ")");
                    ModernQuestToast.Show(msg, 2.4f);
                }
            }

            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.RefreshModernPin();
        }

        /// <summary>
        /// Called when a tagged foe dies. Distinguishes named nightfall targets from guards.
        /// </summary>
        public void NotifyContractTaggedFoeKilled(ModernContractTargetTag tag)
        {
            if (tag == null || string.IsNullOrEmpty(tag.ContractId))
            {
                NotifyContractKillProgress(null);
                return;
            }

            ModernContractState c = FindAcceptedContractById(tag.ContractId);
            if (c != null && IsCreativeArchetype(c))
            {
                if (tag.IsNamedTarget && GetContractArchetype(c) == ContractArchetypeKind.NightfallStakeout)
                {
                    NotifyNamedTargetDefeated(tag.ContractId);
                    return;
                }
                if (tag.IsGuard || !tag.IsNamedTarget)
                    c.GuardsKilled++;
                // Debt: killing the debtor (named non-hostile converted) enforces standard.
                if (tag.IsNamedTarget && GetContractArchetype(c) == ContractArchetypeKind.DebtMoralCall
                    && !c.ObjectiveComplete)
                {
                    NotifyContractResolutionChosenInWorld(tag.ContractId, "standard");
                }
                ModernQuestStateStore.Instance.Save();
                if (QuestPinStore.Instance != null)
                    QuestPinStore.Instance.RefreshModernPin();
                return;
            }

            NotifyContractKillProgress(tag.ContractId);
        }

        static double GetWorldSeconds()
        {
            try
            {
                if (DaggerfallUnity.Instance != null && DaggerfallUnity.Instance.WorldTime != null)
                    return DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.ToSeconds();
            }
            catch { /* clock unavailable */ }
            return 0;
        }

        public struct ContractTemplate
        {
            public string Type;
            public string Title;
            public string Body;
            public string ObjectivePattern;
            public int Gold;
            public int Rep;
            public ContractVenueKind PreferredVenue;
            public string FoeTheme;
            public string CampLabel;
            public ModernFactionGroup SponsorGroup;
            public string TemplateId;
            public ContractArchetypeKind Archetype;
            public bool Specialist;
            public FactionRepProfile StandardStakes;
            public FactionRepProfile AlternateStakes;
            public bool HasAlternate;
            public string AlternateLabel;
            public string StandardLabel;
            public string CampLayoutLock;
            public int ObjectiveCount;
            public string BoardStakesLine;
            public string ConfirmationStandard;
            public string ConfirmationAlternate;
            public string TurnInPrompt;
            public int QuietBonusGold;
        }

        static List<ContractTemplate> cachedTemplatePool;

        /// <summary>
        /// Twenty-nine venue-coherent contract templates (15 classic + 14 creative archetypes).
        /// Body / ObjectivePattern use <c>{town}</c> (and <c>{site}</c> in objectives);
        /// substituted when the posting is built / venue assigned.
        /// Creative copy is authored verbatim - do not invent replacements.
        /// </summary>
        static List<ContractTemplate> BuildContractPool(string region)
        {
            // region retained for call-site compatibility; {town} is resolved from origin town at MakeContract.
            _ = region;
            var pool = new List<ContractTemplate>
            {
                // --- In-Town Hideout (classic) ---
                T("bounty", "Stolen Plate from the Armorer",
                    "A crew of local thieves broke into the armorer's cellar in {town} and hauled off five crates of tempered plate. Neighbors traced their boots to a rented house nearby - clear them out and recover the armorer's standing.",
                    "Deal with the 3 plate thieves inside {site} in {town}, then return to turn in",
                    185, 3, ContractVenueKind.TownHideout, "thieves", null, ModernFactionGroup.Merchants),
                T("bounty", "The Bleeding Ledger",
                    "A debtor skipped three banks in {town} and left a clerk bleeding on the steps. Their hired thugs are holed up in a house nearby waiting for the heat to die down.",
                    "Eliminate the 3 hired thugs inside {site} in {town}, then return to turn in",
                    240, 3, ContractVenueKind.TownHideout, "thieves", null, ModernFactionGroup.Merchants),
                T("investigate", "The Forged Guild Seal",
                    "Apprentices swear a counterfeit guild seal is buying quiet favors across {town}. Two rogues are running their press out of a shuttered house - break the ring.",
                    "Take down the 2 seal forgers inside {site} in {town}, then return to turn in",
                    230, 5, ContractVenueKind.TownHideout, "thieves", null, ModernFactionGroup.Nobility),
                T("investigate", "The Bookseller's Lost Hours",
                    "Shoppers leave the bookseller in {town} smiling with whole hours missing from their memory. Two rogue mages are casting mind spells out of a nearby house - put an end to their hold.",
                    "Slay the 2 rogue mages inside {site} in {town}, then return to turn in",
                    215, 5, ContractVenueKind.TownHideout, "cultists", null, ModernFactionGroup.Scholars),
                T("bounty", "A Quiet Political Favor",
                    "A rival's hired assassins slipped into {town} ahead of the council vote. Put them out of commission before they reach their mark, then decide how to settle the ledger on turn-in.",
                    "Eliminate the 3 hired assassins inside {site} in {town}, then return to turn in",
                    280, 2, ContractVenueKind.TownHideout, "thieves", null, ModernFactionGroup.Nobility),

                // --- Open Camp (classic) ---
                T("hunt", "Beast Beyond the Gate",
                    "A watchman vanished past the gate of {town}, leaving only a torn cloak and deep tracks in the mud. Follow the trail to the pack's lair and put the beasts down.",
                    "Slay the 5 wild beasts stalking {town} at {site}, then return to {town}",
                    180, 3, ContractVenueKind.WildernessCamp, "beasts", "Beast Lair", ModernFactionGroup.Commonfolk),
                T("investigate", "The Missing Caravan",
                    "Silk and salt vanished on the {town} road, and the escort guards were paid to look away. The raiders who took the wagons are camped just outside town - flush them out.",
                    "Eliminate the 3 caravan raiders at {site}, then return to {town}",
                    220, 4, ContractVenueKind.WildernessCamp, "raiders", "Raider Camp", ModernFactionGroup.Merchants),
                T("bounty", "The Moonlit Highwaymen",
                    "Masked riders have been taxing travelers along the {town} roads after dusk. They've pitched a camp off the main trail - scatter the crew and make the road safe again.",
                    "Take down the 4 highwaymen at {site}, then return to {town}",
                    250, 4, ContractVenueKind.WildernessCamp, "raiders", "Highwaymen's Camp", ModernFactionGroup.Merchants),
                T("investigate", "Poison in the Market Well",
                    "Livestock fell ill after drinking from the square cistern in {town}. Scouts spotted a camp of dark cultists fouling the upstream spring - end them before the blight spreads.",
                    "Slay the 3 cultists fouling the spring at {site}, then return to {town}",
                    190, 5, ContractVenueKind.WildernessCamp, "cultists", "Saboteurs' Camp", ModernFactionGroup.Commonfolk),
                T("hunt", "Claws on the Night Tide",
                    "Every night tide leaves fresh claw marks along the {town} piers. The dockhands traced the prowlers to a coastal den outside town and want steel between them and the dark.",
                    "Slay the 5 prowling beasts at {site}, then return to {town}",
                    210, 4, ContractVenueKind.WildernessCamp, "beasts", "Beast Lair", ModernFactionGroup.Commonfolk),

                // --- Dungeon (classic) ---
                T("bounty", "The Storm-Selling Mage",
                    "A hedge wizard is selling storm spells to raiders around {town} from a hidden delve. The council wants the mage's circle broken before another caravan burns.",
                    "Slay the 4 rogue mages inside {site}, then return to {town}",
                    260, 5, ContractVenueKind.Dungeon, "cultists", null, ModernFactionGroup.Scholars),
                T("hunt", "Scuttlers Under the Crypts",
                    "Something with too many legs has overrun the old crypts outside {town}. Clear the brood out before pilgrims and mourners wander into the dark.",
                    "Clear the 6 crypt beasts inside {site}, then return to {town}",
                    200, 4, ContractVenueKind.Dungeon, "beasts", null, ModernFactionGroup.Commonfolk),
                T("investigate", "The Whispering Idol",
                    "An illicit auction in {town} moved a humming relic that gives buyers nightmares of drowning. Undead guardians have claimed it inside a nearby ruin - cut them down and end the curse.",
                    "Destroy the 2 undead guardians inside {site}, then return to {town}",
                    270, 6, ContractVenueKind.Dungeon, "undead", null, ModernFactionGroup.Scholars),
                T("hunt", "Pit Under the Ruins",
                    "Illegal fighting beasts escaped an underground ring outside {town} and claimed the lower halls of a nearby ruin. Put the beasts down before they spill onto the road.",
                    "Slay the 6 escaped pit beasts inside {site}, then return to {town}",
                    225, 3, ContractVenueKind.Dungeon, "beasts", null, ModernFactionGroup.Commonfolk),
                T("bounty", "The Two-Faced Magistrate",
                    "Two warrants name the same magistrate in {town}, and only one of them is flesh. The impostor's cabal of dark mages is hiding out in a nearby delve - cut through them and expose the fraud.",
                    "Slay the 4 cabal mages inside {site}, then return to {town}",
                    300, 6, ContractVenueKind.Dungeon, "cultists", null, ModernFactionGroup.Nobility),
            };

            AppendCreativeArchetypeTemplates(pool);
            return pool;
        }

        /// <summary>Fourteen authored creative archetype templates (section 7).</summary>
        static void AppendCreativeArchetypeTemplates(List<ContractTemplate> pool)
        {
            if (pool == null)
                return;

            // 1A Scene Deduction - Town
            pool.Add(T2("ded_ink_ledger", ContractArchetypeKind.SceneDeduction, "deduction",
                "Ink on the Counting-House Floor",
                "The {town} counting-house was ransacked last night, and the clerk who found the mess is accused of it. Search the counting-house and read the three clues left behind.",
                "Inspect the 3 clues inside {site} in {town}, then return to {town}",
                230, ContractVenueKind.TownHideout, "thieves", ModernFactionGroup.Merchants,
                ModernFactionStanding.Profile(0, 5, -3, 0, 0),
                ModernFactionStanding.Profile(-2, -3, 5, 0, 0), true,
                "Give it to the Merchants' Guild", "Give it to Lord Harwick's court",
                null, 3,
                "Standing: Choice (+Merchants / +Nobility)",
                "The Guild clears the clerk. +{gold} gold",
                "The court pays for your discretion. +{gold} gold",
                "Who do you hand the evidence to?"));

            // 1B Scene Deduction - OpenCamp
            pool.Add(T2("ded_cold_campfire", ContractArchetypeKind.SceneDeduction, "deduction",
                "The Cold Campfire on the Ridge",
                "A farmhand from {town} was found dead by a cold campfire on the ridge. The watch blames wolves. His mother does not. Go and see what the camp still holds.",
                "Inspect the 3 clues at {site}, then return to {town}",
                210, ContractVenueKind.WildernessCamp, "raiders", ModernFactionGroup.Commonfolk,
                ModernFactionStanding.Profile(5, -2, -2, 0, 0),
                ModernFactionStanding.Profile(-3, 4, 0, 0, 3), true,
                "Give it to the farmhand's family", "Sell it quietly to Master Ollen",
                null, 3,
                "Standing: Choice (+Commonfolk / +Merchants, +Underworld)",
                "The family knows the truth now. +{gold} gold",
                "Master Ollen pays well for silence. +{gold} gold",
                "Who do you hand the evidence to?",
                campLabel: "Abandoned Ridge Camp"));

            // 2A Nightfall Stakeout - OpenCamp
            pool.Add(T2("night_moon_drop", ContractArchetypeKind.NightfallStakeout, "stakeout",
                "The Moonrise Drop",
                "Smugglers meet a buyer at a wagon camp outside {town} when the moon is high. Be there between dusk and dawn, and make sure the drop never reaches the city.",
                "Between 8 PM and 5 AM, intercept the smugglers' drop at {site}, then return to {town}",
                250, ContractVenueKind.WildernessCamp, "smugglers", ModernFactionGroup.Merchants,
                ModernFactionStanding.Profile(0, 5, 0, 0, -3),
                ModernFactionStanding.Profile(0, -3, 0, 0, 5), true,
                "Return the silk to the Merchants' Guild", "Sell the silk to an Underworld fence",
                null, 1,
                "Standing: +Merchants, -Underworld | Alt: +Underworld, -Merchants",
                "The Guild thanks you. +{gold} gold",
                "The fence pays in quiet coin. +{gold} gold",
                "What do you do with the seized silk?",
                campLabel: "Smugglers' Drop"));

            // 2B Nightfall Stakeout - Town
            pool.Add(T2("night_shrine_vigil", ContractArchetypeKind.NightfallStakeout, "stakeout",
                "Vigil at the Wayside Shrine",
                "Each night, robed figures carry stolen temple relics into a shuttered house in {town}. The temple asks you to keep vigil there after dark and stop the handoff.",
                "Between 8 PM and 5 AM, stop the relic handoff inside {site} in {town}, then return to {town}",
                235, ContractVenueKind.TownHideout, "cultists", ModernFactionGroup.Scholars,
                ModernFactionStanding.Profile(1, 0, 0, 5, -2),
                ModernFactionStanding.Profile(0, 0, 0, -4, 5), true,
                "Return the relics to the temple", "Deliver the relics to the buyer",
                null, 1,
                "Standing: +Scholars & Temples, +Commonfolk, -Underworld | Alt: +Underworld, -Scholars & Temples",
                "The temple restores its relics. +{gold} gold",
                "The buyer pays without a word. +{gold} gold",
                "The broker's buyer left a purse and a note offering more for the relics."));

            // 3A Captive Rescue - OpenCamp
            pool.Add(T2("rescue_salt_merchant", ContractArchetypeKind.CaptiveRescue, "rescue",
                "The Salt Merchant in the Stockade",
                "Bandits dragged a salt merchant off the {town} road and are holding her in their stockade for ransom. Bring her back alive - by blade or by shadow.",
                "Free the captive merchant at {site}, then return to {town}",
                245, ContractVenueKind.WildernessCamp, "bandits", ModernFactionGroup.Merchants,
                ModernFactionStanding.Profile(1, 5, 0, 0, -2),
                default(FactionRepProfile), false,
                null, null, null, 1,
                "Standing: +Merchants, +Commonfolk, -Underworld",
                "Marra is safe. +{gold} gold", null, null,
                campLabel: "Bandit Stockade"));

            // 3B Captive Rescue - Dungeon
            pool.Add(T2("rescue_temple_scholar", ContractArchetypeKind.CaptiveRescue, "rescue",
                "The Scholar Beneath the Chapel",
                "A temple scholar went looking for stolen hymnals and never came back up. Cultists are holding him somewhere in {site}. Find him and bring him out.",
                "Free the captive scholar inside {site}, then return to {town}",
                260, ContractVenueKind.Dungeon, "cultists", ModernFactionGroup.Scholars,
                ModernFactionStanding.Profile(0, 0, 0, 5, -2),
                default(FactionRepProfile), false,
                null, null, null, 1,
                "Standing: +Scholars & Temples, -Underworld",
                "Scholar Edric returns to the temple. +{gold} gold"));

            // 4A Ward Cleansing - OpenCamp (force cultist shrine)
            pool.Add(T2("ward_six_monoliths", ContractArchetypeKind.WardCleansing, "cleansing",
                "The Wards of the Six Stones",
                "Cultists have carved sickly wards into three standing stones outside {town}, and the spring nearby runs black. Break the wards - with steel or spell - and scatter their guardians.",
                "Break the 3 corrupted wards at {site}, then return to {town}",
                270, ContractVenueKind.WildernessCamp, "cultists", ModernFactionGroup.Scholars,
                ModernFactionStanding.Profile(2, 0, 0, 5, -2),
                default(FactionRepProfile), false,
                null, null, "cultist_shrine", 3,
                "Standing: +Scholars & Temples, +Commonfolk, -Underworld",
                "The spring runs clear again. +{gold} gold", null, null,
                campLabel: "Corrupted Shrine Ring"));

            // 4B Ward Cleansing - Dungeon
            pool.Add(T2("ward_drowned_altar", ContractArchetypeKind.WardCleansing, "cleansing",
                "The Drowned Altars",
                "Fishers from {town} say the dead walk up from {site} whenever three altars below begin to hum. Silence the altars and put down whatever rises to defend them.",
                "Break the 3 humming altars inside {site}, then return to {town}",
                255, ContractVenueKind.Dungeon, "undead", ModernFactionGroup.Commonfolk,
                ModernFactionStanding.Profile(5, 1, 0, 2, 0),
                default(FactionRepProfile), false,
                null, null, null, 3,
                "Standing: +Commonfolk, +Scholars & Temples, +Merchants",
                "The fishers sleep easy. +{gold} gold"));

            // 5A Ruin Survey - OpenCamp (force stairs layouts)
            pool.Add(T2("survey_hillside_redoubt", ContractArchetypeKind.RuinSurvey, "survey",
                "Survey of the Hillside Redoubt",
                "The Cartographers' Society wants the old hillside redoubt outside {town} mapped before bandits strip it bare. Mark three survey points, including the high overlook. Fighting is optional.",
                "Survey the 3 marked points at {site}, then return to {town}",
                220, ContractVenueKind.WildernessCamp, "bandits", ModernFactionGroup.Scholars,
                ModernFactionStanding.Profile(0, 1, 0, 5, 0),
                default(FactionRepProfile), false,
                null, null, "stairs_layouts", 3,
                "Standing: +Scholars & Temples, +Merchants",
                "The Society files your survey. +{gold} gold", null, null,
                campLabel: "Hillside Redoubt"));

            // 5B Ruin Survey - Dungeon
            pool.Add(T2("survey_sunken_halls", ContractArchetypeKind.RuinSurvey, "survey",
                "Charting the Sunken Halls",
                "The council plans a road past {site}, but no living map shows what lies beneath it. Chart three landmark halls inside. Deal with the dead if you must, or slip by them.",
                "Survey the 3 landmark halls inside {site}, then return to {town}",
                240, ContractVenueKind.Dungeon, "undead", ModernFactionGroup.Nobility,
                ModernFactionStanding.Profile(0, 0, 4, 3, 0),
                default(FactionRepProfile), false,
                null, null, null, 3,
                "Standing: +Nobility, +Scholars & Temples",
                "The council receives your chart. +{gold} gold"));

            // 6A Debt Moral Call - Town
            pool.Add(T2("debt_widow_ledger", ContractArchetypeKind.DebtMoralCall, "debt",
                "The Widow's Debt",
                "A moneylender in {town} wants the ledger and last coins of a widow who fell behind after the flood. Her cousins are guarding the house where she is hiding. Settle the matter.",
                "Find the widow's ledger inside {site} in {town} and decide how to settle her debt, then return to {town}",
                215, ContractVenueKind.TownHideout, "thieves", ModernFactionGroup.Merchants,
                ModernFactionStanding.Profile(-3, 5, 0, 0, 0),
                ModernFactionStanding.Profile(5, -3, 0, 0, 0), true,
                "The debt is owed. I'll take the ledger.", "Keep your ledger. I'll write the debt off myself.",
                null, 1,
                "Standing: Choice (+Merchants / +Commonfolk)",
                "The moneylender takes the ledger. +{gold} gold",
                "The debt is struck from the books. +{gold} gold"));

            // 6B Debt Moral Call - OpenCamp
            pool.Add(T2("debt_heirloom_claim", ContractArchetypeKind.DebtMoralCall, "debt",
                "The Contested Heirloom",
                "A noble house in {town} claims an ancestral sword held by a band of deserters camped outside town. The deserters say it was pawned to them fairly. Recover the sword and decide who keeps it.",
                "Recover the contested sword at {site} and decide who keeps it, then return to {town}",
                250, ContractVenueKind.WildernessCamp, "raiders", ModernFactionGroup.Nobility,
                ModernFactionStanding.Profile(-3, 0, 5, 0, 0),
                ModernFactionStanding.Profile(4, 0, -3, 0, 1), true,
                "It belongs to the house. I'm taking it back.", "You paid for it. Keep your sword - I'll tell them it was lost.",
                null, 1,
                "Standing: Choice (+Nobility / +Commonfolk)",
                "The house reclaims its sword. +{gold} gold",
                "The deserters keep their blade. +{gold} gold",
                null, campLabel: "Deserters' Camp"));

            // 7A Specialist - Town
            pool.Add(T2("spec_heirloom_quiet", ContractArchetypeKind.SpecialistJob, "specialist",
                "The Signet Ring in the Locked Study",
                "A stolen signet ring sits in a locked study in {town}, watched by hired guards. Bring it back quietly for a bonus, or fight your way in and out.",
                "Recover the signet ring inside {site} in {town}, then return to {town}",
                260, ContractVenueKind.TownHideout, "thieves", ModernFactionGroup.Nobility,
                ModernFactionStanding.Profile(0, 0, 4, 0, -1), // force
                ModernFactionStanding.Profile(0, 2, 2, 0, 3), // quiet stored as Alternate
                true,
                "Quiet path", "Force path",
                null, 1,
                "Standing: Quiet +Nobility, +Underworld, +Merchants | Force +Nobility, -Underworld",
                "The ring is returned. +{gold} gold",
                "Clean work. +{gold} gold (includes quiet bonus)",
                null, specialist: true, quietBonusGold: 60));

            // 7B Specialist - OpenCamp
            pool.Add(T2("spec_sealed_crate", ContractArchetypeKind.SpecialistJob, "specialist",
                "The Sealed Crate at the Toll Camp",
                "Raiders at a toll camp outside {town} hold a sealed Guild crate. Slip in and take it without bloodshed for a bonus, or break the camp open by force.",
                "Recover the sealed Guild crate at {site}, then return to {town}",
                255, ContractVenueKind.WildernessCamp, "raiders", ModernFactionGroup.Merchants,
                ModernFactionStanding.Profile(0, 4, 0, 0, -2), // force
                ModernFactionStanding.Profile(0, 3, 0, 0, 3), // quiet
                true,
                "Quiet path", "Force path",
                null, 1,
                "Standing: Quiet +Merchants, +Underworld | Force +Merchants, -Underworld",
                "The crate is back with the Guild. +{gold} gold",
                "Not a sound made. +{gold} gold (includes quiet bonus)",
                null, campLabel: "Toll Camp", specialist: true, quietBonusGold: 60));
        }

        static ContractTemplate T(
            string type,
            string title,
            string body,
            string objectivePattern,
            int gold,
            int rep,
            ContractVenueKind preferredVenue,
            string foeTheme,
            string campLabel = null,
            ModernFactionGroup sponsorGroup = ModernFactionGroup.Commonfolk)
        {
            return new ContractTemplate
            {
                Type = type,
                Title = title,
                Body = body,
                ObjectivePattern = objectivePattern,
                Gold = gold,
                Rep = rep,
                PreferredVenue = preferredVenue,
                FoeTheme = foeTheme ?? string.Empty,
                CampLabel = campLabel ?? string.Empty,
                SponsorGroup = sponsorGroup,
                TemplateId = string.Empty,
                Archetype = ContractArchetypeKind.ClassicKill,
                Specialist = false,
                ObjectiveCount = 1,
            };
        }

        static ContractTemplate T2(
            string templateId,
            ContractArchetypeKind archetype,
            string type,
            string title,
            string body,
            string objectivePattern,
            int gold,
            ContractVenueKind preferredVenue,
            string foeTheme,
            ModernFactionGroup sponsorGroup,
            FactionRepProfile standardStakes,
            FactionRepProfile alternateStakes,
            bool hasAlternate,
            string standardLabel,
            string alternateLabel,
            string campLayoutLock,
            int objectiveCount,
            string boardStakesLine,
            string confirmationStandard,
            string confirmationAlternate = null,
            string turnInPrompt = null,
            string campLabel = null,
            bool specialist = false,
            int quietBonusGold = 0)
        {
            return new ContractTemplate
            {
                Type = type,
                Title = title,
                Body = body,
                ObjectivePattern = objectivePattern,
                Gold = gold,
                Rep = 0,
                PreferredVenue = preferredVenue,
                FoeTheme = foeTheme ?? string.Empty,
                CampLabel = campLabel ?? string.Empty,
                SponsorGroup = sponsorGroup,
                TemplateId = templateId ?? string.Empty,
                Archetype = archetype,
                Specialist = specialist,
                StandardStakes = standardStakes,
                AlternateStakes = alternateStakes,
                HasAlternate = hasAlternate,
                StandardLabel = standardLabel ?? string.Empty,
                AlternateLabel = alternateLabel ?? string.Empty,
                CampLayoutLock = campLayoutLock ?? string.Empty,
                ObjectiveCount = objectiveCount > 0 ? objectiveCount : 1,
                BoardStakesLine = boardStakesLine ?? string.Empty,
                ConfirmationStandard = confirmationStandard ?? string.Empty,
                ConfirmationAlternate = confirmationAlternate ?? string.Empty,
                TurnInPrompt = turnInPrompt ?? string.Empty,
                QuietBonusGold = quietBonusGold,
            };
        }

        static List<ContractTemplate> GetCachedTemplatePool()
        {
            if (cachedTemplatePool == null)
                cachedTemplatePool = BuildContractPool("the Bay");
            return cachedTemplatePool;
        }

        /// <summary>Lookup a contract template by stable TemplateId.</summary>
        public static bool TryGetTemplate(string templateId, out ContractTemplate template)
        {
            template = default(ContractTemplate);
            if (string.IsNullOrEmpty(templateId))
                return false;
            var pool = GetCachedTemplatePool();
            for (int i = 0; i < pool.Count; i++)
            {
                if (string.Equals(pool[i].TemplateId, templateId, System.StringComparison.Ordinal))
                {
                    template = pool[i];
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Resolve the template for a live contract. Uses TemplateId, then title match
        /// with High-Stakes / Apex Bounty prefixes stripped for older saves.
        /// </summary>
        public static bool TryGetTemplateForContract(ModernContractState c, out ContractTemplate template)
        {
            template = default(ContractTemplate);
            if (c == null)
                return false;
            if (!string.IsNullOrEmpty(c.TemplateId) && TryGetTemplate(c.TemplateId, out template))
                return true;

            string title = StripStakeTitlePrefix(c.Title);
            if (string.IsNullOrEmpty(title))
                return false;
            var pool = GetCachedTemplatePool();
            for (int i = 0; i < pool.Count; i++)
            {
                if (string.Equals(pool[i].Title, title, System.StringComparison.OrdinalIgnoreCase))
                {
                    template = pool[i];
                    return true;
                }
            }
            return false;
        }

        public static string StripStakeTitlePrefix(string title)
        {
            if (string.IsNullOrEmpty(title))
                return title;
            const string high = "High-Stakes: ";
            const string apex = "Apex Bounty: ";
            string result = title;
            if (result.StartsWith(high, System.StringComparison.OrdinalIgnoreCase))
                result = result.Substring(high.Length).TrimStart();
            if (result.StartsWith(apex, System.StringComparison.OrdinalIgnoreCase))
                result = result.Substring(apex.Length).TrimStart();
            // Also strip Phase 2B lore tier prefixes for older-save title matching.
            return ContractTierCopyRewriter.StripTierTitlePrefixes(result);
        }

        public static ContractArchetypeKind GetContractArchetype(ModernContractState c)
        {
            if (c == null)
                return ContractArchetypeKind.ClassicKill;
            if (c.Archetype > 0)
                return (ContractArchetypeKind)c.Archetype;
            // Older saves / missing field: ClassicKill.
            return ContractArchetypeKind.ClassicKill;
        }

        public static bool IsCreativeArchetype(ModernContractState c)
        {
            return GetContractArchetype(c) != ContractArchetypeKind.ClassicKill;
        }

        /// <summary>
        /// Never let raw #alias# or unresolved {token} placeholders reach the contract board UI.
        /// Call after <c>{town}</c> / <c>{site}</c> substitution.
        /// </summary>
        static string SanitizeContractTemplateText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;
            var sb = new System.Text.StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == '#')
                {
                    int end = text.IndexOf('#', i + 1);
                    if (end > i)
                    {
                        i = end;
                        continue;
                    }
                }
                if (ch == '{')
                {
                    int end = text.IndexOf('}', i + 1);
                    if (end > i)
                    {
                        i = end;
                        continue;
                    }
                }
                sb.Append(ch);
            }
            string cleaned = sb.ToString().Trim();
            while (cleaned.IndexOf("  ", System.StringComparison.Ordinal) >= 0)
                cleaned = cleaned.Replace("  ", " ");
            return cleaned;
        }

        static string SubstituteTownToken(string text, string town)
        {
            if (string.IsNullOrEmpty(text))
                return text;
            string t = string.IsNullOrEmpty(town) ? "the Bay" : town;
            return text.Replace("{town}", t);
        }

        ModernContractState MakeContract(ContractTemplate template, string originTown = null, string originRegion = null, int originMapId = 0)
        {
            string town = originTown;
            string region = originRegion;
            int mapId = originMapId;
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null
                    && GameManager.Instance.PlayerGPS.HasCurrentLocation)
                {
                    if (string.IsNullOrEmpty(town))
                        town = GameManager.Instance.PlayerGPS.CurrentLocation.Name;
                    if (string.IsNullOrEmpty(region))
                        region = GameManager.Instance.PlayerGPS.CurrentLocation.RegionName;
                    if (mapId == 0)
                        mapId = GameManager.Instance.PlayerGPS.CurrentMapID;
                }
            }
            catch { /* GPS mid-transition */ }

            // {town} = originTown, else region, else "the Bay".
            string townLabel = !string.IsNullOrEmpty(town)
                ? town
                : (!string.IsNullOrEmpty(region) ? region : "the Bay");

            double issued = 0;
            try
            {
                if (DaggerfallUnity.Instance != null && DaggerfallUnity.Instance.WorldTime != null)
                    issued = DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.ToSeconds();
            }
            catch { /* world clock unavailable */ }

            // Unaccepted board postings expire on a staggered 2–5 in-game day clock so the
            // board rotates naturally. Acceptance resets DeadlineGameSeconds to a fresh 7-day
            // completion window (see ModernQuestStateStore.TryAcceptContract).
            double boardDays = BoardPostingMinDays
                + Random.value * (BoardPostingMaxDays - BoardPostingMinDays);
            double boardExpirySeconds = issued > 0 ? issued + boardDays * 86400.0 : 0;

            string title = SanitizeContractTemplateText(SubstituteTownToken(template.Title, townLabel));
            string body = SanitizeContractTemplateText(SubstituteTownToken(template.Body, townLabel));
            // Keep {site}/{town} in the pattern until venue assignment fills ObjectiveHint.
            string pattern = template.ObjectivePattern ?? string.Empty;

            ModernFactionGroup sponsor = template.SponsorGroup;
            // Older / ad-hoc callers may omit SponsorGroup — infer from title.
            if (sponsor == ModernFactionGroup.Commonfolk
                && !string.IsNullOrEmpty(template.Title)
                && ModernFactionStanding.ResolveSponsorGroup(template.Title) != ModernFactionGroup.Commonfolk)
            {
                sponsor = ModernFactionStanding.ResolveSponsorGroup(template.Title);
            }

            int playerLevel = 1;
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerEntity != null)
                    playerLevel = Mathf.Max(1, GameManager.Instance.PlayerEntity.Level);
            }
            catch { /* player unavailable */ }

            string contractId = template.Type + "_" + System.Guid.NewGuid().ToString("N").Substring(0, 8);
            int seed = unchecked((contractId.GetHashCode() ^ 0x51ed) & 0x7fffffff);
            var rng = new System.Random(seed);
            int threatTier = RollThreatTierFromPlayerLevel(playerLevel, rng);
            bool townHideout = template.PreferredVenue == ContractVenueKind.TownHideout;
            float goldMult = GetThreatTierGoldMultiplier(threatTier);
            int gold = Mathf.Max(1, Mathf.RoundToInt((template.Gold + rng.Next(0, 80)) * goldMult));
            // Tier foe counts for ClassicKill + guard-bearing creative archetypes only.
            // SceneDeduction / WardCleansing / RuinSurvey / SpecialistJob keep TargetFoeCount=0
            // so SyncObjectiveFoeCount never rewrites clue/ward digit counts.
            bool usesKillCount = template.Archetype == ContractArchetypeKind.ClassicKill
                || template.Archetype == ContractArchetypeKind.CaptiveRescue
                || template.Archetype == ContractArchetypeKind.NightfallStakeout;
            int foeCount = usesKillCount
                ? RollTierEnemyCount(threatTier, townHideout, rng)
                : 0;

            var contract = new ModernContractState
            {
                ContractId = contractId,
                Title = title,
                Body = body,
                ObjectiveHint = string.Empty,
                ObjectivePattern = pattern,
                Type = template.Type,
                GoldReward = gold,
                RepDelta = template.Rep,
                Active = true,
                Completed = false,
                Accepted = false,
                OriginTown = town ?? string.Empty,
                OriginRegion = region ?? string.Empty,
                OriginMapId = mapId,
                IssuedAtGameSeconds = issued,
                DeadlineGameSeconds = boardExpirySeconds,
                IssuedAtRealtime = Time.unscaledTime,
                VenueKind = template.PreferredVenue,
                TargetBuildingKey = 0,
                TargetBuildingName = string.Empty,
                TargetMapPixelX = -1,
                TargetMapPixelY = -1,
                TargetFoeTheme = template.FoeTheme ?? string.Empty,
                CampLabel = template.CampLabel ?? string.Empty,
                SponsorGroup = (int)sponsor,
                ContractStakeTier = 0,
                ExtraKillBonus = 0,
                TemplateId = template.TemplateId ?? string.Empty,
                Archetype = (int)template.Archetype,
                ObjectiveProgress = 0,
                ObjectiveFlags = 0,
                ObjectiveComplete = false,
                NightTargetSpawned = false,
                CaptiveFreed = false,
                QuietSuccess = false,
                GuardsKilled = 0,
                ResolutionId = string.Empty,
                ResolutionChosenInWorld = false,
                ItemRecovered = false,
                ThreatTier = threatTier,
                TargetFoeCount = foeCount,
            };

            // Lore-matched tier copy AFTER {town} substitution, BEFORE stake title prefixes.
            ContractTierCopyRewriter.Apply(contract, contract.TargetFoeTheme);
            contract.Title = SanitizeContractTemplateText(contract.Title);
            contract.Body = SanitizeContractTemplateText(contract.Body);
            return contract;
        }

        /// <summary>
        /// Turn in a completed contract. <paramref name="shadyTwist"/> takes the quiet cut
        /// (Underworld payout bonus + Underworld rep / Nobility hit) when available for classic
        /// contracts. Creative archetypes use authored stakes via <paramref name="resolutionId"/>
        /// ("standard" | "alternate" | "quiet" | "force").
        /// </summary>
        public bool TurnInContract(ModernContractState contract, bool shadyTwist, out ContractTurnInPayout payout)
        {
            return TurnInContract(contract, shadyTwist, null, out payout);
        }

        public bool TurnInContract(
            ModernContractState contract,
            bool shadyTwist,
            string resolutionId,
            out ContractTurnInPayout payout)
        {
            payout = new ContractTurnInPayout();
            if (contract == null || ModernQuestStateStore.Instance == null)
                return false;
            if (!CanTurnInContract(contract))
                return false;

            if (IsCreativeArchetype(contract))
                return TurnInCreativeContract(contract, resolutionId, out payout);

            // Prefer title-based sponsor (covers older saves where SponsorGroup defaulted to 0).
            ModernFactionGroup sponsor = ModernFactionStanding.ResolveSponsorGroup(contract.Title);
            if (contract.SponsorGroup > 0 && contract.SponsorGroup <= 4)
                sponsor = (ModernFactionGroup)contract.SponsorGroup;

            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            int baseGold = contract.GoldReward;
            int gold;
            int rep = contract.RepDelta;
            string twist;
            float armorChance;

            if (shadyTwist && ModernFactionStanding.CanOfferShadyTurnIn(contract))
            {
                int underworld = ModernFactionStanding.GetEffectiveStanding(ModernFactionGroup.Underworld);
                float shadyBonus = ModernFactionStanding.GetShadyPayoutBonus(underworld);
                // Morally gray contracts can take the quiet cut even below Underworld 10 (0% bonus).
                gold = Mathf.Max(1, Mathf.RoundToInt(baseGold * (1f + shadyBonus)));
                twist = "shady_cut";
                armorChance = contract.ContractStakeTier >= 2 ? 0.75f
                    : (contract.ContractStakeTier >= 1 ? 0.55f : 0.35f);

                // +Underworld 4, −Nobility 3, and −2 SponsorGroup if different from those.
                ModernFactionStanding.ApplySingleGroup(ModernFactionGroup.Underworld, 4);
                ModernFactionStanding.ApplySingleGroup(ModernFactionGroup.Nobility, -3);
                if (sponsor != ModernFactionGroup.Underworld && sponsor != ModernFactionGroup.Nobility)
                    ModernFactionStanding.ApplySingleGroup(sponsor, -2);
                rep = 4; // reported underworld gain for UI
            }
            else
            {
                int sponsorStanding = ModernFactionStanding.GetEffectiveStanding(sponsor);
                int nobilityStanding = ModernFactionStanding.GetEffectiveStanding(ModernFactionGroup.Nobility);
                float payoutBonus = ModernFactionStanding.GetContractPayoutBonus(sponsorStanding, nobilityStanding);
                gold = Mathf.Max(1, Mathf.RoundToInt(baseGold * (1f + payoutBonus)));
                twist = "full_bounty";
                armorChance = contract.ContractStakeTier >= 2 ? 0.75f
                    : (contract.ContractStakeTier >= 1 ? 0.55f : 0.35f);

                // Standard turn-in grants SponsorGroup rep (+template.Rep).
                int grant = Mathf.Max(1, contract.RepDelta);
                ModernFactionStanding.ApplySingleGroup(sponsor, grant);
                rep = grant;
            }

            pe.GoldPieces += gold;

            string bonusArmorName = GrantContractArmorBonus(contract, armorChance);

            string confirmation = shadyTwist
                ? ("Quiet cut - +" + gold + " gold" + (!string.IsNullOrEmpty(bonusArmorName) ? (" & " + bonusArmorName) : string.Empty))
                : FormatContractTurnInConfirmation(gold, bonusArmorName);

            FinalizeContractTurnIn(contract, twist, gold, rep, bonusArmorName, confirmation, out payout);
            return true;
        }

        bool TurnInCreativeContract(
            ModernContractState contract,
            string resolutionId,
            out ContractTurnInPayout payout)
        {
            payout = new ContractTurnInPayout();
            ContractTemplate t;
            TryGetTemplateForContract(contract, out t);

            string resolved = resolutionId;
            if (string.IsNullOrEmpty(resolved))
                resolved = contract.ResolutionId;
            if (string.IsNullOrEmpty(resolved))
            {
                if (GetContractArchetype(contract) == ContractArchetypeKind.SpecialistJob)
                    resolved = contract.QuietSuccess ? "quiet" : "force";
                else
                    resolved = "standard";
            }

            bool alternate = resolved == "alternate" || resolved == "quiet";
            FactionRepProfile stakes = default(FactionRepProfile);
            if (t.Archetype == ContractArchetypeKind.SpecialistJob)
            {
                // Quiet uses AlternateStakes; force uses StandardStakes.
                stakes = alternate ? t.AlternateStakes : t.StandardStakes;
            }
            else if (alternate && t.HasAlternate && t.AlternateStakes.IsSet)
            {
                stakes = t.AlternateStakes;
            }
            else
            {
                stakes = t.StandardStakes;
            }

            int gold = contract.GoldReward;
            if (resolved == "quiet" && t.QuietBonusGold > 0)
                gold += t.QuietBonusGold;

            ModernFactionGroup sponsor = (ModernFactionGroup)Mathf.Clamp(contract.SponsorGroup, 0, 4);
            int sponsorStanding = ModernFactionStanding.GetEffectiveStanding(sponsor);
            int nobilityStanding = ModernFactionStanding.GetEffectiveStanding(ModernFactionGroup.Nobility);
            float payoutBonus = ModernFactionStanding.GetContractPayoutBonus(sponsorStanding, nobilityStanding);
            gold = Mathf.Max(1, Mathf.RoundToInt(gold * (1f + payoutBonus)));

            if (stakes.IsSet)
            {
                bool bayWide;
                ModernFactionStanding.Apply(stakes, out bayWide);
            }

            float armorChance = contract.ContractStakeTier >= 2 ? 0.75f
                : (contract.ContractStakeTier >= 1 ? 0.55f : 0.35f);
            string bonusArmorName = GrantContractArmorBonus(contract, armorChance);

            string confirmTemplate = alternate
                ? (!string.IsNullOrEmpty(t.ConfirmationAlternate) ? t.ConfirmationAlternate : t.ConfirmationStandard)
                : t.ConfirmationStandard;
            if (string.IsNullOrEmpty(confirmTemplate))
                confirmTemplate = "Turned in! +{gold} gold";
            string confirmation = confirmTemplate.Replace("{gold}", gold.ToString());
            if (!string.IsNullOrEmpty(bonusArmorName))
                confirmation += " & " + bonusArmorName;

            GameManager.Instance.PlayerEntity.GoldPieces += gold;
            contract.ResolutionId = resolved;
            FinalizeContractTurnIn(contract, resolved, gold, 0, bonusArmorName, confirmation, out payout);
            return true;
        }

        string GrantContractArmorBonus(ModernContractState contract, float armorChance)
        {
            if (contract == null || string.IsNullOrEmpty(contract.ArmorRewardId)
                || UniqueLootManager.Instance == null || Random.value >= armorChance)
                return string.Empty;
            if (!UniqueLootManager.Instance.GrantArmorToPlayer(contract.ArmorRewardId))
                return string.Empty;
            UniqueArmorDef def;
            if (UniqueLootCatalog.TryGetArmor(contract.ArmorRewardId, out def)
                && !string.IsNullOrEmpty(def.DisplayName))
                return def.DisplayName;
            return contract.ArmorRewardId;
        }

        void FinalizeContractTurnIn(
            ModernContractState contract,
            string twist,
            int gold,
            int rep,
            string bonusArmorName,
            string confirmation,
            out ContractTurnInPayout payout)
        {
            payout = new ContractTurnInPayout();
            ModernQuestStateStore.Instance.CompleteContract(contract.ContractId, twist);

            if (QuestPinStore.Instance != null
                && QuestPinStore.Instance.IsModernObjectivePinned(contract.Title))
            {
                QuestPinStore.Instance.ClearModernPin();
            }

            payout.Gold = gold;
            payout.Rep = rep;
            payout.BonusArmorName = bonusArmorName;
            payout.Confirmation = confirmation;

            ModernQuestToast.Show(confirmation, 3.2f);
            nextPoll = Time.unscaledTime + 0.4f;
        }

        /// <summary>Convenience overload when callers ignore payout details.</summary>
        public bool TurnInContract(ModernContractState contract, bool shadyTwist)
        {
            ContractTurnInPayout unused;
            return TurnInContract(contract, shadyTwist, out unused);
        }

        /// <summary>Whether the turn-in UI should offer authored alternate / quiet choices.</summary>
        public static bool ContractOffersResolutionChoice(ModernContractState c)
        {
            if (c == null || !IsCreativeArchetype(c))
                return false;
            if (c.ResolutionChosenInWorld)
                return false;
            ContractTemplate t;
            if (!TryGetTemplateForContract(c, out t))
                return false;
            if (t.Archetype == ContractArchetypeKind.SpecialistJob)
                return false; // resolution locked by QuietSuccess
            if (t.Archetype == ContractArchetypeKind.NightfallStakeout)
                return t.HasAlternate && c.ItemRecovered;
            return t.HasAlternate;
        }

        /// <summary>Mark an objective bit (clue/ward/cairn) and toast progress.</summary>
        public void NotifyContractObjectiveFlag(string contractId, int index, string progressToast, string completeToast)
        {
            if (string.IsNullOrEmpty(contractId) || ModernQuestStateStore.Instance == null)
                return;
            ModernContractState c = FindAcceptedContractById(contractId);
            if (c == null || c.Completed || c.ObjectiveComplete)
                return;

            int bit = 1 << Mathf.Clamp(index, 0, 30);
            if ((c.ObjectiveFlags & bit) != 0)
                return;
            c.ObjectiveFlags |= bit;
            c.ObjectiveProgress = CountObjectiveFlags(c.ObjectiveFlags);
            int need = GetContractObjectiveCount(c);
            string town = string.IsNullOrEmpty(c.OriginTown) ? "the Bay" : c.OriginTown;

            if (c.ObjectiveProgress >= need)
            {
                // Scene deduction: show summary once before completing.
                if (GetContractArchetype(c) == ContractArchetypeKind.SceneDeduction)
                {
                    ContractArchetypeContent.DeductionContent ded;
                    if (ContractArchetypeContent.TryGetDeduction(c.TemplateId, out ded)
                        && !string.IsNullOrEmpty(ded.Summary))
                    {
                        ShowContractMessageBox(new[] { "Deduction", new string('-', 9), string.Empty, ded.Summary });
                    }
                }
                c.ObjectiveComplete = true;
                string done = ContractArchetypeContent.SubstituteTown(
                    !string.IsNullOrEmpty(completeToast) ? completeToast : "Objective complete. Return to {town} to turn in.",
                    town);
                ModernQuestToast.Show(done, 2.4f);
            }
            else if (!string.IsNullOrEmpty(progressToast))
            {
                ModernQuestToast.Show(
                    ContractArchetypeContent.FormatProgressToast(progressToast, c.ObjectiveProgress, need),
                    2.4f);
            }

            ModernQuestStateStore.Instance.Save();
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.RefreshModernPin();
        }

        public void NotifyContractObjectiveComplete(string contractId, string toast)
        {
            if (string.IsNullOrEmpty(contractId) || ModernQuestStateStore.Instance == null)
                return;
            ModernContractState c = FindAcceptedContractById(contractId);
            if (c == null || c.Completed || c.ObjectiveComplete)
                return;
            c.ObjectiveComplete = true;
            c.ObjectiveProgress = Mathf.Max(c.ObjectiveProgress, 1);
            string town = string.IsNullOrEmpty(c.OriginTown) ? "the Bay" : c.OriginTown;
            if (!string.IsNullOrEmpty(toast))
                ModernQuestToast.Show(ContractArchetypeContent.SubstituteTown(toast, town), 2.4f);
            ModernQuestStateStore.Instance.Save();
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.RefreshModernPin();
        }

        public void NotifyContractCaptiveFreed(string contractId, string toast)
        {
            ModernContractState c = FindAcceptedContractById(contractId);
            if (c == null)
                return;
            c.CaptiveFreed = true;
            NotifyContractObjectiveComplete(contractId, toast);
        }

        public void NotifyContractItemRecovered(string contractId, bool quietPath, string toastQuiet, string toastForce)
        {
            ModernContractState c = FindAcceptedContractById(contractId);
            if (c == null)
                return;
            c.ItemRecovered = true;
            c.QuietSuccess = quietPath && c.GuardsKilled <= 0;
            if (GetContractArchetype(c) == ContractArchetypeKind.SpecialistJob)
                c.ResolutionId = c.QuietSuccess ? "quiet" : "force";
            string toast = c.QuietSuccess ? toastQuiet : toastForce;
            NotifyContractObjectiveComplete(contractId, toast);
        }

        public void NotifyContractResolutionChosenInWorld(string contractId, string resolutionId)
        {
            ModernContractState c = FindAcceptedContractById(contractId);
            if (c == null)
                return;
            c.ResolutionId = resolutionId ?? "standard";
            c.ResolutionChosenInWorld = true;
            c.ObjectiveComplete = true;
            c.ObjectiveProgress = Mathf.Max(1, c.ObjectiveProgress);
            ModernQuestStateStore.Instance.Save();
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.RefreshModernPin();
            string town = string.IsNullOrEmpty(c.OriginTown) ? "the Bay" : c.OriginTown;
            ModernQuestToast.Show("Decision made. Return to " + town + " to turn in.", 2.4f);
        }

        public void NotifyNamedTargetDefeated(string contractId)
        {
            ModernContractState c = FindAcceptedContractById(contractId);
            if (c == null)
                return;
            ContractArchetypeContent.StakeoutContent stake;
            string toast = "The target is down. Return to {town} to turn in.";
            if (ContractArchetypeContent.TryGetStakeout(c.TemplateId, out stake)
                && !string.IsNullOrEmpty(stake.ToastComplete))
                toast = stake.ToastComplete;
            NotifyContractObjectiveComplete(contractId, toast);
        }

        public ModernContractState FindAcceptedContractById(string contractId)
        {
            if (string.IsNullOrEmpty(contractId) || ModernQuestStateStore.Instance == null)
                return null;
            var accepted = ModernQuestStateStore.Instance.GetAcceptedContracts();
            if (accepted == null)
                return null;
            for (int i = 0; i < accepted.Count; i++)
            {
                ModernContractState c = accepted[i];
                if (c != null && string.Equals(c.ContractId, contractId, System.StringComparison.Ordinal))
                    return c;
            }
            return null;
        }

        static int CountObjectiveFlags(int flags)
        {
            int n = 0;
            while (flags != 0)
            {
                flags &= flags - 1;
                n++;
            }
            return n;
        }

        static void ShowContractMessageBox(string[] lines)
        {
            try
            {
                var box = new DaggerfallWorkshop.Game.UserInterfaceWindows.DaggerfallMessageBox(
                    DaggerfallUI.UIManager, DaggerfallUI.UIManager.TopWindow, true);
                box.EnableVerticalScrolling(100);
                box.SetText(lines);
                box.ClickAnywhereToClose = true;
                box.AllowCancel = true;
                box.Show();
            }
            catch { /* UI unavailable */ }
        }

        /// <summary>Advance world clock to 20:00 (nightfall) using the rest/wait RaiseTime path.</summary>
        public static void AdvanceWorldTimeToNightfall()
        {
            try
            {
                if (DaggerfallUnity.Instance == null || DaggerfallUnity.Instance.WorldTime == null)
                    return;
                var now = DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime;
                int hour = now.Hour;
                int minutes = now.Minute;
                if (hour >= 20 || hour < 5)
                    return; // already in the night window
                // Raise to 20:00 today.
                float secsNow = hour * 3600 + minutes * 60 + now.Second;
                float secsTarget = 20 * 3600;
                float secondsToRaise = secsTarget - secsNow;
                if (secondsToRaise > 0f)
                    now.RaiseTime(secondsToRaise);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("AdvanceWorldTimeToNightfall failed: " + ex.Message);
            }
        }

        #endregion

        #region Event handlers

        void PlayerGPS_OnEnterLocationRect(DFLocation location)
        {
            nextPoll = Time.unscaledTime + 0.5f;
        }

        void PlayerEnterExit_OnTransitionInterior(PlayerEnterExit.TransitionEventArgs args)
        {
            if (ModernQuestStateStore.Instance == null)
                return;

            DFLocation.BuildingTypes buildingType = DFLocation.BuildingTypes.None;
            try
            {
                if (args != null && args.DaggerfallInterior != null)
                    buildingType = args.DaggerfallInterior.BuildingData.BuildingType;
                else if (GameManager.Instance.PlayerEnterExit != null)
                    buildingType = GameManager.Instance.PlayerEnterExit.BuildingType;
            }
            catch { /* interior may not expose building data */ }

            if (buildingType != DFLocation.BuildingTypes.None)
            {
                // Advance already-accepted quest stages only — never auto-offer a new quest
                // just because the player walked into a tavern, house, shop, or town building.
                ApplyBuildingToActiveStages(buildingType);
            }

            EvaluateStageObjectives();
            nextPoll = Time.unscaledTime + 0.25f;
        }

        void PlayerEnterExit_OnTransitionDungeonInterior(PlayerEnterExit.TransitionEventArgs args)
        {
            TryBeginHeardRumorsForCurrentDungeon();
            EvaluateStageObjectives();
            nextPoll = Time.unscaledTime + 0.3f;
        }

        void DaggerfallRestWindow_OnRestFinished()
        {
            nextPoll = Time.unscaledTime + 0.5f;
            ApplyRestToActiveStages();
            TryRestDiscovery();
            EvaluateStageObjectives();
        }

        void EnemyDeath_OnEnemyDeath(object sender, System.EventArgs e)
        {
            if (ModernQuestStateStore.Instance == null)
                return;

            // Player-caused kills only — traps, falls, and spell infighting must not
            // advance EnemiesSlain / contract kill progress (same gate as BestiaryCombatHooks).
            EnemyDeath death = sender as EnemyDeath;
            DaggerfallEntityBehaviour beh = death != null
                ? death.GetComponent<DaggerfallEntityBehaviour>()
                : null;
            if (beh == null || !BestiaryCombatHooks.WasPlayerAttacked(beh.GetInstanceID()))
                return;

            ModernQuestStateStore.Instance.Data.EnemiesSlain++;

            TryRelicDropDiscovery();

            // Scholars 80+: relic vault-cache drop chance doubles (4% → 8%).
            float relicChance = ModernFactionStanding.HasBoostedRelicDropChance() ? 0.08f : 0.04f;
            if (GameManager.Instance.IsPlayerInsideDungeon && UniqueLootManager.Instance != null
                && Random.value < relicChance)
            {
                string wid = UniqueLootManager.Instance.PickRandomUndiscoveredWeaponId();
                if (!string.IsNullOrEmpty(wid) && UniqueLootManager.Instance.GrantWeaponToPlayer(wid))
                    ModernQuestToast.Show("A vault-cache yields a legendary long blade.");
            }

            EvaluateStageObjectives();

            // Hideout / camp: exact ModernContractTargetTag match. Dungeon: location match.
            ModernContractTargetTag tag = death != null
                ? death.GetComponent<ModernContractTargetTag>()
                : null;
            if (tag != null && !string.IsNullOrEmpty(tag.ContractId))
                NotifyContractTaggedFoeKilled(tag);
            else
                NotifyContractKillProgress(null);
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.RefreshModernPin();
        }

        void SaveLoadManager_OnLoad(SaveData_v1 saveData)
        {
            ClearContractMapPixelCache();
            if (ModernQuestStateStore.Instance != null)
                ModernQuestStateStore.Instance.ReloadForCharacter();
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.RefreshModernPin();
        }

        #endregion
    }
}
