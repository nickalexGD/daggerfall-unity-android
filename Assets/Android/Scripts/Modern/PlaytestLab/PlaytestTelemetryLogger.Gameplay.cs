// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Gameplay half of the playtest log: starts recording on New Game / Load Game and logs quests,
    /// contracts, gold, items, equipment, spellcasts, spawns and deaths.
    /// Inventory-style state has no change events, so it is diffed on a slow timer instead of
    /// hooking every production call site.
    /// </summary>
    public partial class PlaytestTelemetryLogger
    {
        const float GameplaySampleIntervalSeconds = 0.5f;
        const int MaxItemEventsPerSample = 20;

        struct ItemSnapshot
        {
            public string Name;
            public int Stack;
            public int Generation;
        }

        static string pendingSessionKind;
        static bool gameplayActive;
        static bool sessionIsLab;

        float nextGameplaySampleAt;
        bool gameplayBaselineValid;
        int lastGold;
        int itemGeneration;
        string lastTrackerKey = string.Empty;
        DaggerfallUnityItem[] lastEquipped;
        EntityEffectManager hookedEffectManager;
        readonly Dictionary<ulong, ItemSnapshot> lastItems = new Dictionary<ulong, ItemSnapshot>();
        readonly List<ulong> removedItems = new List<ulong>();
        readonly Dictionary<string, int> lastContracts = new Dictionary<string, int>();
        readonly Dictionary<string, string> lastArcStages = new Dictionary<string, string>();

        void SubscribeGameplayEvents()
        {
            StartGameBehaviour.OnNewGame += OnGameStateReset;
            StartGameBehaviour.OnStartGame += OnGameStarted;
            SaveLoadManager.OnLoad += OnGameLoaded;
            GameManager.OnEnemySpawn += OnEnemySpawned;
            EnemyDeath.OnEnemyDeath += OnEnemyDied;
            QuestMachine.OnQuestStarted += OnQuestStarted;
            QuestMachine.OnQuestEnded += OnQuestEnded;
            QuestMachine.OnQuestErrorTermination += OnQuestErrored;
        }

        void UnsubscribeGameplayEvents()
        {
            StartGameBehaviour.OnNewGame -= OnGameStateReset;
            StartGameBehaviour.OnStartGame -= OnGameStarted;
            SaveLoadManager.OnLoad -= OnGameLoaded;
            GameManager.OnEnemySpawn -= OnEnemySpawned;
            EnemyDeath.OnEnemyDeath -= OnEnemyDied;
            QuestMachine.OnQuestStarted -= OnQuestStarted;
            QuestMachine.OnQuestEnded -= OnQuestEnded;
            QuestMachine.OnQuestErrorTermination -= OnQuestErrored;
            HookSpellEvents(null);
        }

        #region Session lifecycle

        // OnNewGame also fires for the title menu, so it only suspends sampling. Recording starts
        // from OnStartGame / OnLoad, which mean a playable game exists.
        void OnGameStateReset()
        {
            gameplayActive = false;
            gameplayBaselineValid = false;
        }

        void OnGameStarted(object sender, EventArgs e)
        {
            var start = sender as StartGameBehaviour;
            pendingSessionKind = start != null && start.LastStartMethod == StartGameBehaviour.StartMethods.LoadClassicSave
                ? "load_classic"
                : "new_game";
        }

        void OnGameLoaded(SaveData_v1 saveData)
        {
            pendingSessionKind = "load_game";
        }

        // Runs on the frame after the event so every other listener has settled first; the lab /
        // real-save flag in particular is cleared by another OnLoad listener.
        void ProcessPendingGameSession()
        {
            if (pendingSessionKind == null)
                return;
            string kind = pendingSessionKind;
            pendingSessionKind = null;
            BeginGameSession(kind);
        }

        /// <summary>
        /// Begins quiet recording for the current game. Lab and real-save play never share a file.
        /// </summary>
        public static void StartBackgroundRecording(string kind)
        {
            EnsureInstance();
            if (Instance != null)
                Instance.BeginGameSession(kind);
        }

        void BeginGameSession(string kind)
        {
            bool lab = ModernQuestStateStore.IsEphemeralPreviewSession;
            if (!lab)
                ShowOnScreenOverlay = false;
            if (IsRecording && sessionIsLab != lab)
                EndSession(flush: true);
            if (!IsRecording)
                BeginSession(enableOverlay: false);

            gameplayActive = true;
            gameplayBaselineValid = false;
            if (!IsRecording)
                return;

            WriteEvent("game_session", sb =>
            {
                AppendField(sb, "kind", kind);
                AppendField(sb, "save", lab ? "playtest_lab" : "real");
                PlayerEntity player = GameManager.Instance != null ? GameManager.Instance.PlayerEntity : null;
                if (player != null)
                {
                    AppendField(sb, "character", player.Name);
                    AppendNumber(sb, "level", player.Level, 0);
                    AppendNumber(sb, "gold", player.GoldPieces, 0);
                }
                AppendLocationFields(sb);
                AppendPlayerVitals(sb);
            });
            WriteEnemyCensus();
            Flush();
        }

        // Dungeon enemies spawn while the game is still loading, before recording begins.
        void WriteEnemyCensus()
        {
            foreach (DaggerfallEntityBehaviour enemy in ActiveGameObjectDatabase.GetActiveEnemyBehaviours())
            {
                if (enemy != null)
                    WriteEnemySpawn(enemy.gameObject, "present_at_start");
            }
        }

        #endregion

        #region Event-driven logging

        void OnEnemySpawned(GameObject enemy)
        {
            if (IsRecording && enemy != null)
                WriteEnemySpawn(enemy, "spawned");
        }

        void WriteEnemySpawn(GameObject enemy, string source)
        {
            WriteEvent("enemy_spawn", sb =>
            {
                AppendField(sb, "enemy", enemy.name);
                AppendField(sb, "source", source);
                AppendPosition(sb, enemy.transform.position);
            });
        }

        void OnEnemyDied(object sender, EventArgs e)
        {
            var death = sender as EnemyDeath;
            if (!IsRecording || death == null)
                return;
            WriteEvent("enemy_death", sb =>
            {
                AppendField(sb, "enemy", death.name);
                var behaviour = death.GetComponent<DaggerfallEntityBehaviour>();
                var enemy = behaviour != null ? behaviour.Entity as EnemyEntity : null;
                if (enemy != null)
                {
                    AppendNumber(sb, "enemyId", enemy.MobileEnemy.ID, 0);
                    AppendNumber(sb, "enemyLevel", enemy.Level, 0);
                }
                AppendPosition(sb, death.transform.position);
                AppendPlayerVitals(sb);
            });
        }

        void OnQuestStarted(Quest quest) { WriteQuestEvent("started", quest); }
        void OnQuestEnded(Quest quest) { WriteQuestEvent("ended", quest); }
        void OnQuestErrored(Quest quest) { WriteQuestEvent("error", quest); }

        void WriteQuestEvent(string action, Quest quest)
        {
            if (!IsRecording || quest == null)
                return;
            WriteEvent("quest_state", sb =>
            {
                AppendField(sb, "action", action);
                AppendField(sb, "quest", quest.QuestName);
                AppendField(sb, "title", quest.DisplayName);
                AppendField(sb, "uid", quest.UID.ToString());
                AppendBool(sb, "success", quest.QuestSuccess);
            });
        }

        void HookSpellEvents(EntityEffectManager manager)
        {
            if (ReferenceEquals(manager, hookedEffectManager))
                return;
            if (!ReferenceEquals(hookedEffectManager, null))
                hookedEffectManager.OnCastReadySpell -= OnSpellCast;
            hookedEffectManager = manager;
            if (!ReferenceEquals(manager, null))
                manager.OnCastReadySpell += OnSpellCast;
        }

        void OnSpellCast(EntityEffectBundle spell)
        {
            if (!IsRecording || spell == null)
                return;
            WriteEvent("spell_cast", sb =>
            {
                AppendField(sb, "spell", spell.Settings.Name);
                AppendField(sb, "target", spell.Settings.TargetType.ToString());
                AppendField(sb, "element", spell.Settings.ElementType.ToString());
                AppendPlayerVitals(sb);
            });
        }

        #endregion

        #region Sampled state

        void SampleGameplayState()
        {
            if (!gameplayActive || Time.unscaledTime < nextGameplaySampleAt)
                return;
            nextGameplaySampleAt = Time.unscaledTime + GameplaySampleIntervalSeconds;

            if (GameManager.Instance == null)
                return;
            if (SaveLoadManager.Instance != null && SaveLoadManager.Instance.LoadInProgress)
            {
                gameplayBaselineValid = false;
                return;
            }
            PlayerEntity player = GameManager.Instance.PlayerEntity;
            if (player == null)
                return;

            HookSpellEvents(GameManager.Instance.PlayerEffectManager);

            // The first pass after a load or start records current state without logging it as change.
            bool baseline = !gameplayBaselineValid;
            if (baseline)
            {
                lastItems.Clear();
                lastContracts.Clear();
                lastArcStages.Clear();
                lastEquipped = null;
                lastTrackerKey = string.Empty;
            }
            SampleGold(player, baseline);
            SampleItems(player, baseline);
            SampleEquipment(player, baseline);
            SampleModernQuests(baseline);
            SampleTrackedQuest();
            gameplayBaselineValid = true;
        }

        void SampleGold(PlayerEntity player, bool baseline)
        {
            int gold = player.GoldPieces;
            int delta = gold - lastGold;
            lastGold = gold;
            if (baseline || delta == 0)
                return;
            WriteEvent("gold", sb =>
            {
                AppendNumber(sb, "delta", delta, 0);
                AppendNumber(sb, "total", gold, 0);
            });
        }

        void SampleItems(PlayerEntity player, bool baseline)
        {
            if (player.Items == null)
                return;

            itemGeneration++;
            int logged = 0;
            int count = player.Items.Count;
            for (int i = 0; i < count; i++)
            {
                DaggerfallUnityItem item = player.Items.GetItem(i);
                if (item == null)
                    continue;

                ItemSnapshot snapshot;
                bool known = lastItems.TryGetValue(item.UID, out snapshot);
                int delta = item.stackCount - (known ? snapshot.Stack : 0);
                if (!known)
                    snapshot.Name = item.LongName;
                snapshot.Stack = item.stackCount;
                snapshot.Generation = itemGeneration;
                lastItems[item.UID] = snapshot;

                if (!baseline && delta != 0)
                    WriteItemEvent(delta > 0 ? "item_gain" : "item_loss", snapshot.Name, Mathf.Abs(delta), item, ref logged);
            }

            if (lastItems.Count > count)
            {
                removedItems.Clear();
                foreach (KeyValuePair<ulong, ItemSnapshot> pair in lastItems)
                {
                    if (pair.Value.Generation != itemGeneration)
                        removedItems.Add(pair.Key);
                }
                for (int i = 0; i < removedItems.Count; i++)
                {
                    ItemSnapshot gone = lastItems[removedItems[i]];
                    lastItems.Remove(removedItems[i]);
                    WriteItemEvent("item_loss", gone.Name, gone.Stack, null, ref logged);
                }
            }

            if (logged > MaxItemEventsPerSample)
            {
                int dropped = logged - MaxItemEventsPerSample;
                WriteEvent("items_truncated", sb => AppendNumber(sb, "count", dropped, 0));
            }
        }

        void WriteItemEvent(string type, string itemName, int amount, DaggerfallUnityItem item, ref int logged)
        {
            logged++;
            if (logged > MaxItemEventsPerSample)
                return;
            WriteEvent(type, sb =>
            {
                AppendField(sb, "item", itemName);
                AppendNumber(sb, "count", amount, 0);
                if (item != null)
                {
                    AppendField(sb, "group", item.ItemGroup.ToString());
                    AppendNumber(sb, "template", item.TemplateIndex, 0);
                }
            });
        }

        void SampleEquipment(PlayerEntity player, bool baseline)
        {
            DaggerfallUnityItem[] equipped = player.ItemEquipTable != null ? player.ItemEquipTable.EquipTable : null;
            if (equipped == null)
                return;
            if (lastEquipped == null || lastEquipped.Length != equipped.Length)
            {
                lastEquipped = new DaggerfallUnityItem[equipped.Length];
                baseline = true;
            }

            for (int i = 0; i < equipped.Length; i++)
            {
                DaggerfallUnityItem before = lastEquipped[i];
                DaggerfallUnityItem after = equipped[i];
                if (ReferenceEquals(before, after))
                    continue;
                lastEquipped[i] = after;
                if (baseline)
                    continue;
                if (before != null)
                    WriteEquipEvent("unequip", (EquipSlots)i, before);
                if (after != null)
                    WriteEquipEvent("equip", (EquipSlots)i, after);
            }
        }

        void WriteEquipEvent(string type, EquipSlots slot, DaggerfallUnityItem item)
        {
            WriteEvent(type, sb =>
            {
                AppendField(sb, "slot", slot.ToString());
                AppendField(sb, "item", item.LongName);
                AppendNumber(sb, "condition", item.ConditionPercentage, 0);
            });
        }

        void SampleModernQuests(bool baseline)
        {
            ModernQuestSaveBlob data = ModernQuestStateStore.Instance != null ? ModernQuestStateStore.Instance.Data : null;
            if (data == null)
                return;

            if (data.Contracts != null)
            {
                for (int i = 0; i < data.Contracts.Count; i++)
                {
                    ModernContractState contract = data.Contracts[i];
                    // Unaccepted board postings churn on every restock and say nothing about the player.
                    if (contract == null || !contract.Accepted || string.IsNullOrEmpty(contract.ContractId))
                        continue;

                    int signature = ContractSignature(contract);
                    int previous;
                    if (lastContracts.TryGetValue(contract.ContractId, out previous) && previous == signature)
                        continue;
                    lastContracts[contract.ContractId] = signature;
                    if (!baseline || (contract.Active && !contract.Completed))
                        WriteContractEvent(contract, baseline);
                }
            }

            if (data.Arcs != null)
            {
                for (int i = 0; i < data.Arcs.Count; i++)
                {
                    ModernQuestArcState arc = data.Arcs[i];
                    if (arc == null || string.IsNullOrEmpty(arc.ArcId))
                        continue;

                    string stage = arc.StageId ?? string.Empty;
                    string previous;
                    bool known = lastArcStages.TryGetValue(arc.ArcId, out previous);
                    if (known && previous == stage)
                        continue;
                    lastArcStages[arc.ArcId] = stage;
                    if (stage == "locked" || (baseline && arc.Completed))
                        continue;
                    WriteEvent("quest_state", sb =>
                    {
                        AppendField(sb, "action", baseline ? "active_at_start" : "stage");
                        AppendField(sb, "quest", arc.ArcId);
                        AppendField(sb, "from", previous);
                        AppendField(sb, "stage", stage);
                        AppendBool(sb, "completed", arc.Completed);
                    });
                }
            }
        }

        static int ContractSignature(ModernContractState contract)
        {
            unchecked
            {
                int hash = contract.KillsCompleted;
                hash = hash * 397 ^ contract.ObjectiveProgress;
                hash = hash * 397 ^ contract.ObjectiveFlags;
                hash = hash * 397 ^ (contract.Active ? 1 : 0);
                hash = hash * 397 ^ (contract.Completed ? 1 : 0);
                hash = hash * 397 ^ (contract.ObjectiveComplete ? 1 : 0);
                return hash;
            }
        }

        void WriteContractEvent(ModernContractState contract, bool baseline)
        {
            WriteEvent("contract_state", sb =>
            {
                AppendField(sb, "action", baseline ? "active_at_start" : "changed");
                AppendField(sb, "contractId", contract.ContractId);
                AppendField(sb, "title", contract.Title);
                AppendField(sb, "venue", contract.VenueKind.ToString());
                AppendBool(sb, "active", contract.Active);
                AppendBool(sb, "completed", contract.Completed);
                AppendBool(sb, "objectiveComplete", contract.ObjectiveComplete);
                AppendNumber(sb, "kills", contract.KillsCompleted, 0);
                AppendNumber(sb, "progress", contract.ObjectiveProgress, 0);
            });
        }

        void SampleTrackedQuest()
        {
            QuestPinStore pins = QuestPinStore.Instance;
            if (pins == null)
                return;

            string key = string.Empty;
            if (pins.IsModernPinActive)
            {
                string body;
                pins.TryGetPinnedText(out key, out body);
            }
            else if (pins.HasPinnedQuest)
            {
                key = pins.PinnedQuestUid.ToString();
            }
            if (key == null)
                key = string.Empty;
            if (key == lastTrackerKey)
                return;

            string from = lastTrackerKey;
            lastTrackerKey = key;
            WriteEvent("quest_tracker", sb =>
            {
                AppendField(sb, "from", from);
                AppendField(sb, "to", key);
            });
        }

        #endregion

        static void AppendPosition(System.Text.StringBuilder sb, Vector3 position)
        {
            AppendNumber(sb, "x", position.x, 2);
            AppendNumber(sb, "y", position.y, 2);
            AppendNumber(sb, "z", position.z, 2);
        }
    }
}
