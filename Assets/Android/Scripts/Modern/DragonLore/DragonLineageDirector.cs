// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Serialization;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Organic discovery + light staging for the Dragon-Speaker Lineage arc.
    /// Uses ModernQuestStateStore / DynamicQuestDirector / Chronicle / HUD pins —
    /// never forces a popup on frame one.
    /// </summary>
    public class DragonLineageDirector : MonoBehaviour
    {
        public static DragonLineageDirector Instance { get; private set; }

        const float OmenCooldownSeconds = 120f;
        float lastOmenRealtime = -999f;
        bool dungeonSanctumChecked;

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
            PlayerEnterExit.OnTransitionDungeonInterior += PlayerEnterExit_OnTransitionDungeonInterior;
            SaveLoadManager.OnLoad += SaveLoadManager_OnLoad;
        }

        void OnDisable()
        {
            PlayerGPS.OnEnterLocationRect -= PlayerGPS_OnEnterLocationRect;
            PlayerEnterExit.OnTransitionDungeonInterior -= PlayerEnterExit_OnTransitionDungeonInterior;
            SaveLoadManager.OnLoad -= SaveLoadManager_OnLoad;
        }

        void SaveLoadManager_OnLoad(SaveData_v1 saveData)
        {
            dungeonSanctumChecked = false;
        }

        void PlayerGPS_OnEnterLocationRect(DFLocation location)
        {
            if (!location.Loaded)
                return;
            if (GameManager.Instance == null || GameManager.Instance.PlayerGPS == null)
                return;
            if (!GameManager.Instance.PlayerGPS.IsPlayerInTown())
                return;
            if (!IsJacariOrDragonAffined())
                return;
            if (IsArcStartedOrDone())
                return;
            if ((Time.unscaledTime - lastOmenRealtime) < OmenCooldownSeconds)
                return;

            // ~18% chance of a scale-omen messenger on town entry for eligible characters.
            int mapId = location.MapTableData.MapId;
            uint hash = unchecked((uint)(mapId * 2654435761u) ^ (uint)GameManager.Instance.PlayerEntity.Name.GetHashCode());
            if ((hash % 100u) >= 18u)
                return;

            lastOmenRealtime = Time.unscaledTime;
            ModernQuestToast.Show("A scale-marked courier watches you from an alley — Chronicle heat stirs.");
            TryBeginLineage("omen");
        }

        void PlayerEnterExit_OnTransitionDungeonInterior(PlayerEnterExit.TransitionEventArgs args)
        {
            dungeonSanctumChecked = false;
        }

        void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return;
            if (ModernQuestStateStore.Instance == null)
                return;
            if (DaggerfallUnity.Settings != null && !DaggerfallUnity.Settings.EnableModernChronicleQuests)
                return;

            // Sanctum discovery: deep enough into a DragonsDen / long delve.
            if (!dungeonSanctumChecked
                && GameManager.Instance.IsPlayerInsideDungeon
                && !IsArcStartedOrDone()
                && IsJacariOrDragonAffined())
            {
                TryDungeonSanctumHook();
            }
        }

        void TryDungeonSanctumHook()
        {
            // Starter dungeon: suppress kill-count / sanctum auto-start so Privateer's Hold
            // is not bombarded with Chronicle arcs in the first minutes.
            if (ModernQuestStateStore.IsInPrivateersHold())
            {
                dungeonSanctumChecked = false;
                return;
            }

            dungeonSanctumChecked = true;
            bool dragonsDen = false;
            try
            {
                if (GameManager.Instance.PlayerEnterExit != null
                    && GameManager.Instance.PlayerEnterExit.Dungeon != null)
                {
                    dragonsDen = GameManager.Instance.PlayerEnterExit.Dungeon.Summary.DungeonType
                        == DFRegion.DungeonTypes.DragonsDen;
                }
            }
            catch { /* dungeon summary may be unavailable */ }

            // Always allow DragonsDen; otherwise require a few kills first as "sanctum reach".
            int slain = ModernQuestStateStore.Instance.Data.EnemiesSlain;
            if (!dragonsDen && slain < 4)
            {
                dungeonSanctumChecked = false;
                return;
            }

            ModernQuestToast.Show("A sanctum of shed scales hums your name — the Speaker's trail opens.");
            TryBeginLineage("sanctum");
        }

        public void NotifyFirstParley()
        {
            if (IsArcStartedOrDone())
                return;
            if (!IsJacariOrDragonAffined())
                return;
            ModernQuestToast.Show("The dragonling's word hooks something old in your blood.");
            TryBeginLineage("parley");
        }

        public void NotifyOathInvoked(bool forceStart = false)
        {
            if (ModernQuestStateStore.Instance != null)
            {
                ModernQuestStateStore.Instance.MarkHook("dragon_oath_invoked");
                ModernQuestStateStore.Instance.Save();
            }

            if (IsArcStartedOrDone())
            {
                // Nudge pin / toast if mid-arc
                if (QuestPinStore.Instance != null)
                    QuestPinStore.Instance.RefreshModernPin();
                return;
            }

            if (forceStart || IsJacariOrDragonAffined())
                TryBeginLineage("oath");
        }

        public void NotifyBargainLead()
        {
            if (IsArcStartedOrDone())
            {
                ModernQuestToast.Show("The bargain's token points deeper into your Chronicle.");
                return;
            }
            TryBeginLineage("bargain");
        }

        bool TryBeginLineage(string reason)
        {
            if (ModernQuestStateStore.Instance == null)
                return false;
            if (IsArcStartedOrDone())
                return false;

            // Prefer DynamicQuestDirector so Chronicle / pins / objectives stay unified.
            if (DynamicQuestDirector.Instance != null)
            {
                if (DynamicQuestDirector.Instance.BeginArc(DragonLineageQuestCatalog.ArcId))
                    return true;

                // Cooldown may block — force-start once for organic dragon hooks.
                return ForceBeginArc();
            }

            return ForceBeginArc();
        }

        bool ForceBeginArc()
        {
            if (ModernQuestStateStore.Instance == null)
                return false;
            if (IsArcStartedOrDone())
                return false;

            // Arc must live in ModernQuestCatalog for Chronicle / OpenCurrentBeat.
            ModernQuestArc catalogDef;
            if (!ModernQuestCatalog.TryGetArc(DragonLineageQuestCatalog.ArcId, out catalogDef))
                return false;

            var state = ModernQuestStateStore.Instance.GetOrCreateArc(DragonLineageQuestCatalog.ArcId);
            state.StageId = catalogDef.IntroStageId;
            state.StageFoesBaseline = ModernQuestStateStore.Instance.Data.EnemiesSlain;
            state.StageDungeonMet = false;
            state.StageBuildingMet = false;
            state.StageTalkMet = false;
            state.StageRestMet = false;
            state.StageNightMet = false;
            state.ObjectiveToastShown = false;
            state.Completed = false;
            ModernQuestStateStore.Instance.MarkHook(DragonLineageQuestCatalog.ArcId);
            ModernQuestStateStore.Instance.MarkHook("dragon_lineage_force_" + Time.frameCount);
            ModernQuestStateStore.Instance.Save();

            ModernQuestToast.Show(catalogDef.HookToast);
            if (QuestPinStore.Instance != null)
            {
                QuestPinStore.Instance.PinModernObjective(
                    ModernQuestCatalog.TierBadge(catalogDef.Tier) + " " + catalogDef.Title,
                    DynamicQuestDirector.FormatLivePin(DragonLineageQuestCatalog.ArcId, state, catalogDef));
            }
            return true;
        }

        public bool IsArcStartedOrDone()
        {
            if (DynamicQuestDirector.Instance != null)
                return DynamicQuestDirector.Instance.IsArcStartedOrDone(DragonLineageQuestCatalog.ArcId);

            if (ModernQuestStateStore.Instance == null)
                return true;
            var arc = ModernQuestStateStore.Instance.GetOrCreateArc(DragonLineageQuestCatalog.ArcId);
            if (arc.Completed)
                return true;
            if (string.IsNullOrEmpty(arc.StageId) || arc.StageId == "locked")
                return false;
            return true;
        }

        public static bool HasChoice(ModernQuestArcState arc, string choiceId)
        {
            if (arc == null || arc.Choices == null || string.IsNullOrEmpty(choiceId))
                return false;
            for (int i = 0; i < arc.Choices.Count; i++)
            {
                if (arc.Choices[i] == choiceId)
                    return true;
            }
            return false;
        }

        bool IsJacariOrDragonAffined()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return false;
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            if (!string.IsNullOrEmpty(pe.Name)
                && string.Equals(pe.Name, DragonParleyController.JacariName, System.StringComparison.OrdinalIgnoreCase))
                return true;
            if (pe.Skills.GetLiveSkillValue(DFCareer.Skills.Dragonish) >= DragonParleyController.MinDragonishForParley)
                return true;
            return false;
        }
    }
}
