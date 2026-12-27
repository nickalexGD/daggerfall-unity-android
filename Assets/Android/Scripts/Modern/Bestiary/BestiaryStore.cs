// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Witcher-style bestiary discovery store: Unseen → Encountered → Studied,
    /// with progressive EncounterCount / KillCount combat intel across four earned tiers.
    /// </summary>
    public static class BestiaryStore
    {
        public enum CreatureState
        {
            Unseen = 0,
            Encountered = 1,
            Studied = 2,
        }

        /// <summary>Progressive combat knowledge unlocked by fighting the creature.</summary>
        public enum CombatIntelTier
        {
            Tier0 = 0, // Encountered — name / family / field impression only
            Tier1 = 1, // Vital Signs — Level + HP (+ HUD cur/max)
            Tier2 = 2, // Combat Lethality — damage ranges + special hazards
            Tier3 = 3, // Studied — defenses, MinMetalToHit, immunities/resists/weaknesses
            Tier4 = 4, // Mastered — habitat / loot / soul / veteran tactics
        }

        public const int KillsToTier1 = 3;
        public const int EncountersToTier1 = 6;
        public const int KillsToTier2 = 7;
        public const int EncountersToTier2 = 12;
        public const int KillsToStudy = 12;
        public const int EncountersToStudy = 20;
        public const int KillsToMaster = 20;

        // Legacy aliases kept so older call sites / overlays still compile.
        public const int KillsToAutoStudy = KillsToStudy;
        public const int EncountersToAutoStudy = EncountersToStudy;
        public const int ScholarFeeGold = 50;

        /// <summary>Same enemy instance won't bump EncounterCount again within this window.</summary>
        const float EncounterInstanceCooldownSeconds = 180f;

        const string StoreKey = "ModernBestiary_Store_v2";
        const string StoreKeyLegacy = "ModernBestiary_Store_v1";
        const string StudiedKeyPrefix = "ModernBestiary_Studied_";
        public const string LastImmuneEnemyKey = "ModernBestiary_LastImmuneEnemy";
        public const string LastImmuneTimeKey = "ModernBestiary_LastImmuneTime";

        [Serializable]
        public class CreatureRecord
        {
            public int mobileType;
            public int state;
            public int kills;       // KillCount
            public int encounters;  // EncounterCount (throttled per instance)
        }

        [Serializable]
        class StoreBlob
        {
            public List<CreatureRecord> entries = new List<CreatureRecord>();
        }

        static readonly Dictionary<int, CreatureRecord> records = new Dictionary<int, CreatureRecord>();
        static readonly Dictionary<int, float> recentEncounterInstances = new Dictionary<int, float>();
        static bool loaded;
        static bool ephemeralMode;

        public static event Action OnChanged;

        /// <summary>Visual Preview: clean in-memory slate, no PlayerPrefs I/O.</summary>
        public static void EnterEphemeralMode()
        {
            ephemeralMode = true;
            loaded = true;
            records.Clear();
            recentEncounterInstances.Clear();
            if (OnChanged != null)
                OnChanged();
        }

        /// <summary>Leave Visual Preview; next EnsureLoaded reads persistent data again.</summary>
        public static void ExitEphemeralMode()
        {
            if (!ephemeralMode)
                return;
            ephemeralMode = false;
            loaded = false;
            records.Clear();
            recentEncounterInstances.Clear();
        }

        public static void EnsureLoaded()
        {
            if (loaded)
                return;
            loaded = true;
            records.Clear();

            // Visual Preview never reads the player's persistent bestiary.
            if (ephemeralMode || ModernQuestStateStore.IsEphemeralPreviewSession)
            {
                ephemeralMode = true;
                return;
            }

            string json = PlayerPrefs.GetString(StoreKey, string.Empty);
            if (string.IsNullOrEmpty(json))
                json = PlayerPrefs.GetString(StoreKeyLegacy, string.Empty);

            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    StoreBlob blob = JsonUtility.FromJson<StoreBlob>(json);
                    if (blob != null && blob.entries != null)
                    {
                        bool pruned = false;
                        for (int i = 0; i < blob.entries.Count; i++)
                        {
                            CreatureRecord r = blob.entries[i];
                            if (r == null)
                                continue;
                            // Drop foes that no longer qualify (e.g. Resistant-only entries).
                            MobileTypes type = (MobileTypes)r.mobileType;
                            if (!IsBestiaryEligible(type))
                            {
                                pruned = true;
                                continue;
                            }
                            // Legacy v1 rows had no encounters field (defaults 0).
                            if (r.state >= (int)CreatureState.Encountered && r.encounters < 1)
                                r.encounters = 1;
                            records[r.mobileType] = r;
                        }
                        if (pruned)
                            Save();
                    }
                }
                catch (Exception)
                {
                    records.Clear();
                }
            }
        }

        static void Save()
        {
            EnsureLoaded();
            if (OnChanged != null)
                OnChanged();
            // Never write PlayerPrefs during Visual Preview.
            if (ephemeralMode || ModernQuestStateStore.IsEphemeralPreviewSession)
                return;
            StoreBlob blob = new StoreBlob();
            foreach (var kv in records)
            {
                if (kv.Value == null)
                    continue;
                if (!IsBestiaryEligible((MobileTypes)kv.Value.mobileType))
                    continue;
                blob.entries.Add(kv.Value);
            }
            PlayerPrefs.SetString(StoreKey, JsonUtility.ToJson(blob));
            PlayerPrefs.Save();
        }

        public static CreatureRecord GetOrCreate(MobileTypes type)
        {
            EnsureLoaded();
            int id = (int)type;
            CreatureRecord r;
            if (!records.TryGetValue(id, out r) || r == null)
            {
                r = new CreatureRecord
                {
                    mobileType = id,
                    state = (int)CreatureState.Unseen,
                    kills = 0,
                    encounters = 0,
                };
                records[id] = r;
            }
            return r;
        }

        public static CreatureState GetState(MobileTypes type)
        {
            EnsureLoaded();
            CreatureRecord r;
            if (!records.TryGetValue((int)type, out r) || r == null)
                return CreatureState.Unseen;
            return (CreatureState)r.state;
        }

        public static int GetKills(MobileTypes type)
        {
            return GetOrCreate(type).kills;
        }

        public static int GetEncounters(MobileTypes type)
        {
            return GetOrCreate(type).encounters;
        }

        public static bool IsStudied(MobileTypes type)
        {
            return GetState(type) == CreatureState.Studied;
        }

        public static bool IsMastered(MobileTypes type)
        {
            return GetKills(type) >= KillsToMaster;
        }

        public static bool IsEncounteredOrStudied(MobileTypes type)
        {
            CreatureState s = GetState(type);
            return s == CreatureState.Encountered || s == CreatureState.Studied;
        }

        public static CombatIntelTier GetCombatIntelTier(MobileTypes type)
        {
            int enc = GetEncounters(type);
            int kills = GetKills(type);
            bool studied = GetState(type) == CreatureState.Studied;

            if (kills >= KillsToMaster)
                return CombatIntelTier.Tier4;
            if (studied || kills >= KillsToStudy || enc >= EncountersToStudy)
                return CombatIntelTier.Tier3;
            if (kills >= KillsToTier2 || enc >= EncountersToTier2)
                return CombatIntelTier.Tier2;
            if (kills >= KillsToTier1 || enc >= EncountersToTier1)
                return CombatIntelTier.Tier1;
            return CombatIntelTier.Tier0;
        }

        /// <summary>
        /// Qualitative Field Notes label — never exposes numeric kill/encounter counts.
        /// </summary>
        public static string GetFieldNotesLabel(MobileTypes type)
        {
            switch (GetCombatIntelTier(type))
            {
                case CombatIntelTier.Tier4:
                    return "Field Notes: Mastered";
                case CombatIntelTier.Tier3:
                    return "Field Notes: Studied";
                case CombatIntelTier.Tier2:
                    return "Field Notes: Lethality";
                case CombatIntelTier.Tier1:
                    return "Field Notes: Vitals";
                default:
                    return "Field Notes: Early";
            }
        }

        public static string StudiedPrefsKey(MobileTypes type)
        {
            return StudiedKeyPrefix + ((int)type).ToString();
        }

        static void SyncStudiedPrefs(MobileTypes type, bool studied)
        {
            PlayerPrefs.SetInt(StudiedPrefsKey(type), studied ? 1 : 0);
        }

        public static bool IsBestiaryEligible(MobileTypes type)
        {
            return BestiaryEnemyData.IsBestiaryEligible(type);
        }

        /// <summary>
        /// Increments EncounterCount at most once per unique enemy instance (cooldown),
        /// marks Encountered, and may auto-Study at Tier 2.
        /// Toast fires only when a true-immunity foe is first added.
        /// </summary>
        public static void RecordEncounter(MobileTypes type, int instanceId)
        {
            if (!IsBestiaryEligible(type))
                return;

            CreatureRecord r = GetOrCreate(type);
            bool wasUnseen = r.state < (int)CreatureState.Encountered;
            bool increment = false;

            if (instanceId != 0)
            {
                float now = Time.unscaledTime;
                float last;
                if (!recentEncounterInstances.TryGetValue(instanceId, out last)
                    || (now - last) >= EncounterInstanceCooldownSeconds)
                {
                    recentEncounterInstances[instanceId] = now;
                    increment = true;
                }
            }
            else
            {
                // Non-instanced callers (e.g. MarkEncountered): count only the first sighting.
                increment = r.encounters < 1;
            }

            // Prune stale instance keys occasionally.
            if (recentEncounterInstances.Count > 64)
                PruneEncounterInstances();

            bool changed = false;

            if (wasUnseen)
            {
                r.state = (int)CreatureState.Encountered;
                changed = true;
                // Only true immunities announce — resist/weakness foes log quietly.
                if (BestiaryEnemyData.HasTrueImmunity(type))
                {
                    string name = BestiaryData.GetDisplayName(type);
                    ShowToast(string.Format(
                        "Bestiary: {0} added — has immunities. Research at a town scholar.",
                        name));
                }
            }

            if (increment)
            {
                r.encounters = Mathf.Max(0, r.encounters) + 1;
                changed = true;
            }
            else if (r.encounters < 1)
            {
                r.encounters = 1;
                changed = true;
            }

            if (TryAutoStudyFromProgress(r, type))
                changed = true;

            if (changed)
                Save();
        }

        static void PruneEncounterInstances()
        {
            float now = Time.unscaledTime;
            List<int> stale = new List<int>();
            foreach (var kv in recentEncounterInstances)
            {
                if (now - kv.Value >= EncounterInstanceCooldownSeconds)
                    stale.Add(kv.Key);
            }
            for (int i = 0; i < stale.Count; i++)
                recentEncounterInstances.Remove(stale[i]);
        }

        public static void MarkEncountered(MobileTypes type)
        {
            // Non-instanced path (e.g. scholar context) — bump once if never seen.
            RecordEncounter(type, 0);
        }

        public static void MarkStudied(MobileTypes type)
        {
            if (!IsBestiaryEligible(type))
                return;

            CreatureRecord r = GetOrCreate(type);
            if (r.state < (int)CreatureState.Encountered)
                r.state = (int)CreatureState.Encountered;
            if (r.encounters < 1)
                r.encounters = 1;
            if (r.state == (int)CreatureState.Studied)
            {
                SyncStudiedPrefs(type, true);
                return;
            }

            r.state = (int)CreatureState.Studied;
            SyncStudiedPrefs(type, true);
            Save();
        }

        public static void RecordKill(MobileTypes type)
        {
            if (!IsBestiaryEligible(type))
                return;

            CreatureRecord r = GetOrCreate(type);
            bool wasUnseen = r.state < (int)CreatureState.Encountered;
            if (wasUnseen)
            {
                r.state = (int)CreatureState.Encountered;
                if (BestiaryEnemyData.HasTrueImmunity(type))
                {
                    string name = BestiaryData.GetDisplayName(type);
                    ShowToast(string.Format(
                        "Bestiary: {0} added — has immunities. Research at a town scholar.",
                        name));
                }
            }
            if (r.encounters < 1)
                r.encounters = 1;
            r.kills = Mathf.Max(0, r.kills) + 1;

            TryAutoStudyFromProgress(r, type);
            Save();
        }

        /// <summary>
        /// Tier 3 progress auto-unlocks Studied (defenses / material / elemental profile).
        /// Mastery (Tier 4) still requires KillsToMaster kills — never announced with kill counts.
        /// </summary>
        static bool TryAutoStudyFromProgress(CreatureRecord r, MobileTypes type)
        {
            if (r == null || r.state >= (int)CreatureState.Studied)
                return false;

            if (r.encounters < EncountersToStudy && r.kills < KillsToStudy)
                return false;

            r.state = (int)CreatureState.Studied;
            SyncStudiedPrefs(type, true);
            string name = BestiaryData.GetDisplayName(type);
            string weapon = BestiaryData.GetWeaponTierLabel(type);
            ShowToast(string.Format("Studied: {0} — Requires {1}", name, weapon));
            return true;
        }

        static void ShowToast(string text)
        {
            if (string.IsNullOrEmpty(text))
                return;
            if (ModernQuestToast.Instance != null)
                ModernQuestToast.Show(text, 3.4f);
            else
                DaggerfallUI.AddHUDText(text);
        }

        public static void RecordImmuneHit(MobileTypes type, int instanceId = 0)
        {
            if (!IsBestiaryEligible(type))
                return;

            RecordEncounter(type, instanceId);
            PlayerPrefs.SetInt(LastImmuneEnemyKey, (int)type);
            PlayerPrefs.SetString(LastImmuneTimeKey, DateTime.UtcNow.Ticks.ToString());
            PlayerPrefs.Save();
        }

        public static void NotifyEnemyEngaged(DaggerfallEntityBehaviour enemyBehaviour)
        {
            if (enemyBehaviour == null)
                return;
            EnemyEntity enemy = enemyBehaviour.Entity as EnemyEntity;
            if (enemy == null)
                return;
            RecordEncounter((MobileTypes)enemy.MobileEnemy.ID, enemyBehaviour.GetInstanceID());
        }

        public static void NotifyImmuneAgainst(DaggerfallEntityBehaviour enemyBehaviour)
        {
            if (enemyBehaviour == null)
                return;
            EnemyEntity enemy = enemyBehaviour.Entity as EnemyEntity;
            if (enemy == null)
                return;
            RecordImmuneHit((MobileTypes)enemy.MobileEnemy.ID, enemyBehaviour.GetInstanceID());
        }

        public static List<MobileTypes> GetVisibleCreatures()
        {
            EnsureLoaded();
            List<MobileTypes> list = new List<MobileTypes>();
            foreach (var kv in records)
            {
                if (kv.Value == null || kv.Value.state <= (int)CreatureState.Unseen)
                    continue;
                MobileTypes type = (MobileTypes)kv.Value.mobileType;
                if (!IsBestiaryEligible(type))
                    continue;
                list.Add(type);
            }
            list.Sort((a, b) => string.Compare(BestiaryData.GetDisplayName(a), BestiaryData.GetDisplayName(b), StringComparison.OrdinalIgnoreCase));
            return list;
        }

        public static List<MobileTypes> GetUnstudiedEncountered()
        {
            List<MobileTypes> all = GetVisibleCreatures();
            List<MobileTypes> result = new List<MobileTypes>();
            for (int i = 0; i < all.Count; i++)
            {
                if (GetState(all[i]) == CreatureState.Encountered)
                    result.Add(all[i]);
            }
            return result;
        }

        public static int CountStudied()
        {
            EnsureLoaded();
            int n = 0;
            foreach (var kv in records)
            {
                if (kv.Value == null || kv.Value.state != (int)CreatureState.Studied)
                    continue;
                if (!IsBestiaryEligible((MobileTypes)kv.Value.mobileType))
                    continue;
                n++;
            }
            return n;
        }

        public static int CountEncounteredOrStudied()
        {
            EnsureLoaded();
            int n = 0;
            foreach (var kv in records)
            {
                if (kv.Value == null || kv.Value.state < (int)CreatureState.Encountered)
                    continue;
                if (!IsBestiaryEligible((MobileTypes)kv.Value.mobileType))
                    continue;
                n++;
            }
            return n;
        }

        public static int CountUnstudied()
        {
            return GetUnstudiedEncountered().Count;
        }

        public static bool TryResearch(MobileTypes type, bool freeForMember, out string toast)
        {
            toast = string.Empty;
            if (GetState(type) != CreatureState.Encountered)
            {
                toast = "Nothing new to research.";
                return false;
            }

            int fee = freeForMember ? 0 : ScholarFeeGold;
            PlayerEntity player = GameManager.Instance != null ? GameManager.Instance.PlayerEntity : null;
            if (player == null)
            {
                toast = "No traveler present.";
                return false;
            }

            if (fee > 0)
            {
                if (player.GetGoldAmount() < fee)
                {
                    toast = string.Format("Need {0} gp to research.", fee);
                    return false;
                }
                int unpaid = player.DeductGoldAmount(fee);
                if (unpaid > 0)
                {
                    toast = string.Format("Need {0} gp to research.", fee);
                    return false;
                }
            }

            MarkStudied(type);
            string name = BestiaryData.GetDisplayName(type);
            string weapon = BestiaryData.GetWeaponTierLabel(type);
            toast = string.Format("Studied: {0} — Requires {1}", name, weapon);
            return true;
        }

        public static int TryResearchAll(bool freeForMember, out string toast)
        {
            List<MobileTypes> pending = GetUnstudiedEncountered();
            int done = 0;
            string last = string.Empty;
            for (int i = 0; i < pending.Count; i++)
            {
                string t;
                if (TryResearch(pending[i], freeForMember, out t))
                {
                    done++;
                    last = t;
                }
                else if (done == 0)
                {
                    toast = t;
                    return 0;
                }
                else
                {
                    break;
                }
            }

            if (done == 0)
            {
                toast = "No unstudied creatures to research.";
                return 0;
            }

            toast = done == 1 ? last : string.Format("Studied {0} creatures.", done);
            return done;
        }
    }
}
