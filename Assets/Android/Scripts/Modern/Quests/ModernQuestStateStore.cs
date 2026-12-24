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
        public float IssuedAtRealtime;
    }

    [Serializable]
    public class ModernQuestSaveBlob
    {
        public string CharacterName;
        public List<ModernQuestArcState> Arcs = new List<ModernQuestArcState>();
        public List<ModernContractState> Contracts = new List<ModernContractState>();
        public List<string> DiscoveredLootIds = new List<string>();
        public List<string> WorldTitles = new List<string>();
        public List<string> TriggeredHooks = new List<string>();
        public float PlaySeconds;
        public int ContractsCompleted;
        public int EnemiesSlain;
        public bool FirstTavernVisited;
    }

    /// <summary>
    /// JSON persistence for Phase 3 questlines / contracts / loot discovery.
    /// Lives beside vanilla saves — never mutates DFU .sav binaries.
    /// </summary>
    public class ModernQuestStateStore : MonoBehaviour
    {
        public static ModernQuestStateStore Instance { get; private set; }

        ModernQuestSaveBlob blob = new ModernQuestSaveBlob();
        float nextAutosave;
        string boundCharacter = string.Empty;

        public ModernQuestSaveBlob Data { get { return blob; } }

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            Save();
        }

        void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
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
            string name = GameManager.Instance != null && GameManager.Instance.PlayerEntity != null
                ? GameManager.Instance.PlayerEntity.Name
                : "Unknown";
            boundCharacter = name;
            blob = LoadBlob(name) ?? new ModernQuestSaveBlob { CharacterName = name };
            if (string.IsNullOrEmpty(blob.CharacterName))
                blob.CharacterName = name;
        }

        public void Save()
        {
            if (blob == null)
                return;
            try
            {
                string path = GetPath(blob.CharacterName);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, JsonUtility.ToJson(blob, true));
            }
            catch (Exception ex)
            {
                Debug.LogWarning("ModernQuestStateStore save failed: " + ex.Message);
            }
        }

        static ModernQuestSaveBlob LoadBlob(string characterName)
        {
            try
            {
                string path = GetPath(characterName);
                if (!File.Exists(path))
                {
                    // Fallback: try generic
                    string fallback = GetPath("_shared");
                    if (File.Exists(fallback))
                        path = fallback;
                    else
                        return null;
                }
                return JsonUtility.FromJson<ModernQuestSaveBlob>(File.ReadAllText(path));
            }
            catch (Exception ex)
            {
                Debug.LogWarning("ModernQuestStateStore load failed: " + ex.Message);
                return null;
            }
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

        public void CompleteArc(string arcId, string endingId)
        {
            var arc = GetOrCreateArc(arcId);
            arc.Completed = true;
            arc.EndingId = endingId;
            arc.StageId = "done";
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
            if (blob.Contracts == null)
                blob.Contracts = new List<ModernContractState>();
            // Keep completed history, replace inactive board slots
            blob.Contracts.RemoveAll(c => c.Active && !c.Completed);
            blob.Contracts.AddRange(fresh);
            Save();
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
