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
    /// Organic discovery + Dragonish / spell rewards for the Vincent Dragon-Pact arc.
    /// Never auto-adds the arc on New Game. Discovery is missive / chronicler / talk only.
    /// </summary>
    public class VincentDragonPactDirector : MonoBehaviour
    {
        public static VincentDragonPactDirector Instance { get; private set; }

        const string HookMissiveRead = "vdp_missive_read";
        const string HookChroniclerSpoken = "vdp_chronicler_spoken";
        const string HookAct1Reward = "vdp_reward_act1";
        const string HookAct2Reward = "vdp_reward_act2";
        const string HookAct3Reward = "vdp_reward_act3";
        const string HookAct4Reward = "vdp_reward_act4";

        string lastSeenStage = "locked";
        bool dungeonMissiveChecked;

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
            PlayerEnterExit.OnTransitionDungeonInterior += PlayerEnterExit_OnTransitionDungeonInterior;
            SaveLoadManager.OnLoad += SaveLoadManager_OnLoad;
        }

        void OnDisable()
        {
            PlayerEnterExit.OnTransitionDungeonInterior -= PlayerEnterExit_OnTransitionDungeonInterior;
            SaveLoadManager.OnLoad -= SaveLoadManager_OnLoad;
        }

        void SaveLoadManager_OnLoad(SaveData_v1 saveData)
        {
            dungeonMissiveChecked = false;
            SyncLastSeenStage();
        }

        void PlayerEnterExit_OnTransitionDungeonInterior(PlayerEnterExit.TransitionEventArgs args)
        {
            dungeonMissiveChecked = false;
        }

        void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return;
            if (ModernQuestStateStore.Instance == null)
                return;
            if (DaggerfallUnity.Settings != null && !DaggerfallUnity.Settings.EnableModernChronicleQuests)
                return;

            // Organic dungeon missive: sealed Pale Reliquary courier note mid-delve.
            if (!dungeonMissiveChecked
                && GameManager.Instance.IsPlayerInsideDungeon
                && !IsArcStartedOrDone()
                && IsJacariOrDragonAffined())
            {
                TryDungeonMissiveHook();
            }

            // Talk rumor lead (chronicler) → begin Act I in Chronicle without accept/decline UI.
            if (!IsArcStartedOrDone()
                && ModernQuestStateStore.Instance.HasHeardRumor(VincentDragonPactQuestCatalog.ArcId)
                && IsJacariOrDragonAffined())
            {
                DiscoverFromChronicler();
            }

            TrackStageRewards();
        }

        void TryDungeonMissiveHook()
        {
            if (ModernQuestStateStore.IsInPrivateersHold())
            {
                dungeonMissiveChecked = false;
                return;
            }

            dungeonMissiveChecked = true;
            int slain = ModernQuestStateStore.Instance.Data.EnemiesSlain;
            if (slain < 3)
            {
                dungeonMissiveChecked = false;
                return;
            }

            // Diegetic sealed note — reading it begins the arc.
            DiscoverFromMissive();
        }

        /// <summary>Public entry for clue / inspectable Vincent signet interactions.</summary>
        public bool DiscoverFromMissive()
        {
            if (IsArcStartedOrDone())
                return false;
            if (!IsJacariOrDragonAffined())
                return false;

            ModernQuestStateStore.Instance.MarkHook(HookMissiveRead);
            ModernQuestToast.Show("The sealed Reliquary note names House Vincent — and a treaty-stone still warm.");
            return BeginArcOrganic("missive");
        }

        public bool DiscoverFromChronicler()
        {
            if (IsArcStartedOrDone())
                return false;
            if (!IsJacariOrDragonAffined())
                return false;

            ModernQuestStateStore.Instance.MarkHook(HookChroniclerSpoken);
            return BeginArcOrganic("chronicler");
        }

        bool BeginArcOrganic(string reason)
        {
            if (DynamicQuestDirector.Instance == null)
                return false;

            bool began = DynamicQuestDirector.Instance.BeginArcFromWorldDiscovery(VincentDragonPactQuestCatalog.ArcId);
            if (began)
            {
                lastSeenStage = VincentDragonPactQuestCatalog.StageAct1;
                ModernQuestStateStore.Instance.MarkHook("vdp_discovered_" + reason);
                ModernQuestStateStore.Instance.Save();
            }
            return began;
        }

        void TrackStageRewards()
        {
            var state = ModernQuestStateStore.Instance.GetOrCreateArc(VincentDragonPactQuestCatalog.ArcId);
            string stage = string.IsNullOrEmpty(state.StageId) ? "locked" : state.StageId;
            if (stage == lastSeenStage && !state.Completed)
                return;

            string previous = lastSeenStage;
            lastSeenStage = stage;

            // Act I complete → entering Act II
            if (stage == VincentDragonPactQuestCatalog.StageAct2
                && !ModernQuestStateStore.Instance.HasTriggeredHook(HookAct1Reward))
            {
                AwardDragonish(10);
                if (VincentDragonPactSpells.TryGrantScaleWard())
                    ModernQuestToast.Show("Spell learned: Scale-Ward");
                ModernQuestStateStore.Instance.MarkHook(HookAct1Reward);
                ModernQuestStateStore.Instance.Save();
            }

            // Act II free path — reclaim the Oathblade (mid-quest RewardWeaponId is not auto-granted).
            if (stage == VincentDragonPactQuestCatalog.StageAct2Free
                && !ModernQuestStateStore.Instance.HasTriggeredHook("vdp_oathblade_granted"))
            {
                TryGrantGear(VincentDragonPactQuestCatalog.RewardWeaponId, armor: false);
                ModernQuestStateStore.Instance.MarkHook("vdp_oathblade_granted");
                ModernQuestStateStore.Instance.Save();
            }

            // Act II branch complete → entering Act III
            if (stage == VincentDragonPactQuestCatalog.StageAct3
                && !ModernQuestStateStore.Instance.HasTriggeredHook(HookAct2Reward))
            {
                AwardDragonish(15);
                if (VincentDragonPactSpells.TryGrantOathFlame())
                    ModernQuestToast.Show("Spell learned: Oath-Flame");
                // Bargain path recovers the heirloom later from the mail-chest.
                if (!ModernQuestStateStore.Instance.HasTriggeredHook("vdp_oathblade_granted"))
                {
                    TryGrantGear(VincentDragonPactQuestCatalog.RewardWeaponId, armor: false);
                    ModernQuestStateStore.Instance.MarkHook("vdp_oathblade_granted");
                }
                ModernQuestStateStore.Instance.MarkHook(HookAct2Reward);
                ModernQuestStateStore.Instance.Save();
            }

            // Act III complete → entering Act IV
            if (stage == VincentDragonPactQuestCatalog.StageAct4
                && !ModernQuestStateStore.Instance.HasTriggeredHook(HookAct3Reward))
            {
                AwardDragonish(15);
                TryGrantGear(VincentDragonPactQuestCatalog.RewardArmorId, armor: true);
                ModernQuestStateStore.Instance.MarkHook(HookAct3Reward);
                ModernQuestStateStore.Instance.Save();
            }

            // Act IV endings
            if (state.Completed && !ModernQuestStateStore.Instance.HasTriggeredHook(HookAct4Reward))
            {
                ApplyEndingRewards(state);
                ModernQuestStateStore.Instance.MarkHook(HookAct4Reward);
                ModernQuestStateStore.Instance.Save();
            }

            // Intermediate Act II free/bargain stages still count as Act II progress for pin sync.
            if (previous != stage
                && (stage == VincentDragonPactQuestCatalog.StageAct2Free
                    || stage == VincentDragonPactQuestCatalog.StageAct2Bargain)
                && QuestPinStore.Instance != null)
            {
                QuestPinStore.Instance.RefreshModernPin();
            }
        }

        void ApplyEndingRewards(ModernQuestArcState state)
        {
            string ending = state != null ? state.EndingId : null;
            AwardDragonish(20);

            if (string.Equals(ending, "reliquary_dominion", System.StringComparison.OrdinalIgnoreCase))
            {
                if (VincentDragonPactSpells.TryGrantOathFlame(ashen: true))
                    ModernQuestToast.Show("Spell learned: Ashen Oath-Flame");
            }

            if (VincentDragonPactSpells.TryGrantWyrmsPresence())
                ModernQuestToast.Show("Spell learned: Wyrm's Presence");
        }

        public static void AwardDragonish(int amount)
        {
            if (amount <= 0)
                return;
            if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return;

            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            short current = pe.Skills.GetPermanentSkillValue(DFCareer.Skills.Dragonish);
            short next = (short)Mathf.Clamp(current + amount, 0, 100);
            pe.Skills.SetPermanentSkillValue(DFCareer.Skills.Dragonish, next);
            ModernQuestToast.Show("Dragonish fluency deepened");
        }

        static void TryGrantGear(string id, bool armor)
        {
            if (string.IsNullOrEmpty(id))
                return;
            if (UniqueLootManager.Instance != null)
            {
                if (armor)
                    UniqueLootManager.Instance.GrantArmorToPlayer(id);
                else
                    UniqueLootManager.Instance.GrantWeaponToPlayer(id);
                return;
            }

            // Fallback when UniqueLootManager is quiesced (CI) — still put the item in inventory.
            if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return;
            DaggerfallWorkshop.Game.Items.DaggerfallUnityItem item = armor
                ? UniqueLootManager.CreateUniqueArmor(id)
                : UniqueLootManager.CreateUniqueWeapon(id);
            if (item != null)
                GameManager.Instance.PlayerEntity.Items.AddItem(item);
        }

        void SyncLastSeenStage()
        {
            if (ModernQuestStateStore.Instance == null)
            {
                lastSeenStage = "locked";
                return;
            }
            var state = ModernQuestStateStore.Instance.GetOrCreateArc(VincentDragonPactQuestCatalog.ArcId);
            lastSeenStage = string.IsNullOrEmpty(state.StageId) ? "locked" : state.StageId;
        }

        public bool IsArcStartedOrDone()
        {
            if (DynamicQuestDirector.Instance != null)
                return DynamicQuestDirector.Instance.IsArcStartedOrDone(VincentDragonPactQuestCatalog.ArcId);

            if (ModernQuestStateStore.Instance == null)
                return true;
            var arc = ModernQuestStateStore.Instance.GetOrCreateArc(VincentDragonPactQuestCatalog.ArcId);
            if (arc.Completed)
                return true;
            if (string.IsNullOrEmpty(arc.StageId) || arc.StageId == "locked")
                return false;
            return true;
        }

        public static bool IsJacariOrDragonAffined()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return false;
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            if (!string.IsNullOrEmpty(pe.Name)
                && string.Equals(pe.Name, JacariVincentPreset.DisplayName, System.StringComparison.OrdinalIgnoreCase))
                return true;
            if (pe.Skills.GetLiveSkillValue(DFCareer.Skills.Dragonish) >= 8)
                return true;
            return false;
        }

        /// <summary>
        /// Pure helper for CI: simulate Act I→IV reward grants against a live player entity.
        /// </summary>
        public static void DebugGrantAllActRewardsForTests()
        {
            AwardDragonish(10);
            VincentDragonPactSpells.TryGrantScaleWard();
            AwardDragonish(15);
            VincentDragonPactSpells.TryGrantOathFlame();
            AwardDragonish(15);
            AwardDragonish(20);
            VincentDragonPactSpells.TryGrantWyrmsPresence();
        }
    }
}
