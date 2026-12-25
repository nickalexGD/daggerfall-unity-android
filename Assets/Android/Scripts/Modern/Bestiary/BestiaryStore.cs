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
    /// Witcher-style bestiary discovery store: Unseen → Encountered → Studied.
    /// Persists a full JSON blob plus per-creature PlayerPrefs keys for Dungeon Tracker.
    /// </summary>
    public static class BestiaryStore
    {
        public enum CreatureState
        {
            Unseen = 0,
            Encountered = 1,
            Studied = 2,
        }

        public const int KillsToAutoStudy = 3;
        public const int ScholarFeeGold = 50;

        const string StoreKey = "ModernBestiary_Store_v1";
        const string StudiedKeyPrefix = "ModernBestiary_Studied_";
        public const string LastImmuneEnemyKey = "ModernBestiary_LastImmuneEnemy";
        public const string LastImmuneTimeKey = "ModernBestiary_LastImmuneTime";

        [Serializable]
        public class CreatureRecord
        {
            public int mobileType;
            public int state;
            public int kills;
        }

        [Serializable]
        class StoreBlob
        {
            public List<CreatureRecord> entries = new List<CreatureRecord>();
        }

        static readonly Dictionary<int, CreatureRecord> records = new Dictionary<int, CreatureRecord>();
        static bool loaded;

        public static event Action OnChanged;

        public static void EnsureLoaded()
        {
            if (loaded)
                return;
            loaded = true;
            records.Clear();
            string json = PlayerPrefs.GetString(StoreKey, string.Empty);
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    StoreBlob blob = JsonUtility.FromJson<StoreBlob>(json);
                    if (blob != null && blob.entries != null)
                    {
                        for (int i = 0; i < blob.entries.Count; i++)
                        {
                            CreatureRecord r = blob.entries[i];
                            if (r == null)
                                continue;
                            records[r.mobileType] = r;
                        }
                    }
                }
                catch (Exception)
                {
                    // Corrupt prefs — start fresh rather than crash.
                    records.Clear();
                }
            }
        }

        static void Save()
        {
            EnsureLoaded();
            StoreBlob blob = new StoreBlob();
            foreach (var kv in records)
                blob.entries.Add(kv.Value);
            PlayerPrefs.SetString(StoreKey, JsonUtility.ToJson(blob));
            PlayerPrefs.Save();
            if (OnChanged != null)
                OnChanged();
        }

        public static CreatureRecord GetOrCreate(MobileTypes type)
        {
            EnsureLoaded();
            int id = (int)type;
            CreatureRecord r;
            if (!records.TryGetValue(id, out r) || r == null)
            {
                r = new CreatureRecord { mobileType = id, state = (int)CreatureState.Unseen, kills = 0 };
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

        public static bool IsStudied(MobileTypes type)
        {
            return GetState(type) == CreatureState.Studied;
        }

        public static bool IsEncounteredOrStudied(MobileTypes type)
        {
            CreatureState s = GetState(type);
            return s == CreatureState.Encountered || s == CreatureState.Studied;
        }

        /// <summary>Standardized key so Dungeon Tracker can detect researched monsters.</summary>
        public static string StudiedPrefsKey(MobileTypes type)
        {
            return StudiedKeyPrefix + ((int)type).ToString();
        }

        static void SyncStudiedPrefs(MobileTypes type, bool studied)
        {
            PlayerPrefs.SetInt(StudiedPrefsKey(type), studied ? 1 : 0);
        }

        public static void MarkEncountered(MobileTypes type)
        {
            if (type == MobileTypes.None || type == MobileTypes.Horse_Invalid)
                return;

            CreatureRecord r = GetOrCreate(type);
            if (r.state >= (int)CreatureState.Encountered)
                return;

            r.state = (int)CreatureState.Encountered;
            Save();
        }

        public static void MarkStudied(MobileTypes type)
        {
            if (type == MobileTypes.None || type == MobileTypes.Horse_Invalid)
                return;

            CreatureRecord r = GetOrCreate(type);
            if (r.state < (int)CreatureState.Encountered)
                r.state = (int)CreatureState.Encountered;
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
            if (type == MobileTypes.None || type == MobileTypes.Horse_Invalid)
                return;

            CreatureRecord r = GetOrCreate(type);
            if (r.state < (int)CreatureState.Encountered)
                r.state = (int)CreatureState.Encountered;
            r.kills = Mathf.Max(0, r.kills) + 1;

            if (r.state < (int)CreatureState.Studied && r.kills >= KillsToAutoStudy)
            {
                r.state = (int)CreatureState.Studied;
                SyncStudiedPrefs(type, true);
                string name = BestiaryData.GetDisplayName(type);
                string tier = BestiaryData.GetWeaponTierLabel(type);
                ShowToast(string.Format("Studied: {0} — Requires {1}", name, tier));
            }

            Save();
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

        public static void RecordImmuneHit(MobileTypes type)
        {
            if (type == MobileTypes.None || type == MobileTypes.Horse_Invalid)
                return;

            MarkEncountered(type);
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
            MarkEncountered((MobileTypes)enemy.MobileEnemy.ID);
        }

        public static void NotifyImmuneAgainst(DaggerfallEntityBehaviour enemyBehaviour)
        {
            if (enemyBehaviour == null)
                return;
            EnemyEntity enemy = enemyBehaviour.Entity as EnemyEntity;
            if (enemy == null)
                return;
            RecordImmuneHit((MobileTypes)enemy.MobileEnemy.ID);
        }

        public static List<MobileTypes> GetVisibleCreatures()
        {
            EnsureLoaded();
            List<MobileTypes> list = new List<MobileTypes>();
            foreach (var kv in records)
            {
                if (kv.Value == null || kv.Value.state <= (int)CreatureState.Unseen)
                    continue;
                list.Add((MobileTypes)kv.Value.mobileType);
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
                if (kv.Value != null && kv.Value.state == (int)CreatureState.Studied)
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
                if (kv.Value != null && kv.Value.state >= (int)CreatureState.Encountered)
                    n++;
            }
            return n;
        }

        public static int CountUnstudied()
        {
            return GetUnstudiedEncountered().Count;
        }

        /// <summary>Research one creature; returns false if gold insufficient (when fee applies).</summary>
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
            string tier = BestiaryData.GetWeaponTierLabel(type);
            toast = string.Format("Studied: {0} — Requires {1}", name, tier);
            return true;
        }

        /// <summary>Research every unstudied encountered creature. Returns how many succeeded.</summary>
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
