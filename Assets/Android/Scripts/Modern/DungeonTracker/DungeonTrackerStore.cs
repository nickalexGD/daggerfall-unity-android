// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game
{
    public enum DungeonTrackStatus
    {
        Visited = 0,
        Retreated = 1,
        Cleared = 2,
    }

    [Serializable]
    public class DungeonTrackEntry
    {
        public int RegionIndex;
        public string RegionName;
        public string LocationName;
        public int MapId;
        /// <summary>DungeonTrackStatus stored as int for JsonUtility.</summary>
        public int Status;
        /// <summary>MobileTypes id of the foe that forced a retreat; -1 if none.</summary>
        public int BlockingEnemyId = -1;
        public string BlockingEnemyName = string.Empty;
        public long LastUpdatedTicks;

        [NonSerialized] string cachedKey;
        [NonSerialized] int cachedKeyRegion = int.MinValue;
        [NonSerialized] string cachedKeyLocation;

        public DungeonTrackStatus TrackStatus
        {
            get { return (DungeonTrackStatus)Status; }
            set { Status = (int)value; }
        }

        public string Key
        {
            get
            {
                if (cachedKey == null
                    || cachedKeyRegion != RegionIndex
                    || !string.Equals(cachedKeyLocation, LocationName, StringComparison.Ordinal))
                {
                    cachedKeyRegion = RegionIndex;
                    cachedKeyLocation = LocationName;
                    cachedKey = DungeonTrackerStore.MakeKey(RegionIndex, LocationName);
                }
                return cachedKey;
            }
        }
    }

    [Serializable]
    class DungeonTrackList
    {
        public List<DungeonTrackEntry> Items = new List<DungeonTrackEntry>();
    }

    /// <summary>
    /// Persist visited / retreated / cleared dungeon progress keyed by regionIndex:locationName.
    /// Readiness subtitles sync with Modern Bestiary via PlayerPrefs (no compile-time dependency).
    /// </summary>
    public static class DungeonTrackerStore
    {
        const string PrefsKey = "dfu_android_dungeon_tracker_v1";
        const string BestiaryStudiedPrefix = "ModernBestiary_Studied_";
        const string BestiaryLastImmuneKey = "ModernBestiary_LastImmuneEnemy";

        static List<DungeonTrackEntry> cache;
        static bool dirty;
        static bool ephemeralMode;

        public static string MakeKey(int regionIndex, string locationName)
        {
            return string.Format("{0}:{1}", regionIndex, locationName ?? string.Empty);
        }

        /// <summary>Visual Preview: clean in-memory slate, no PlayerPrefs I/O.</summary>
        public static void EnterEphemeralMode()
        {
            ephemeralMode = true;
            cache = new List<DungeonTrackEntry>();
            dirty = false;
        }

        /// <summary>Leave Visual Preview; next EnsureCache reads persistent data again.</summary>
        public static void ExitEphemeralMode()
        {
            if (!ephemeralMode)
                return;
            ephemeralMode = false;
            cache = null;
            dirty = false;
        }

        public static List<DungeonTrackEntry> LoadAll()
        {
            EnsureCache();
            return new List<DungeonTrackEntry>(cache);
        }

        /// <summary>
        /// Sorted for the World Map Dungeons tab: Retreated → Visited → Cleared, then by name.
        /// </summary>
        public static List<DungeonTrackEntry> LoadSortedForSidebar()
        {
            List<DungeonTrackEntry> list = LoadAll();
            list.Sort(CompareForSidebar);
            return list;
        }

        public static DungeonTrackEntry Get(int regionIndex, string locationName)
        {
            EnsureCache();
            string key = MakeKey(regionIndex, locationName);
            for (int i = 0; i < cache.Count; i++)
            {
                if (cache[i] != null && cache[i].Key == key)
                    return cache[i];
            }
            return null;
        }

        public static DungeonTrackEntry GetByMapId(int mapId)
        {
            if (mapId == 0)
                return null;
            EnsureCache();
            for (int i = 0; i < cache.Count; i++)
            {
                if (cache[i] != null && cache[i].MapId == mapId)
                    return cache[i];
            }
            return null;
        }

        public static DungeonTrackEntry UpsertVisited(int regionIndex, string regionName, string locationName, int mapId)
        {
            if (string.IsNullOrEmpty(locationName))
                return null;

            EnsureCache();
            DungeonTrackEntry entry = Get(regionIndex, locationName);
            if (entry == null)
            {
                entry = new DungeonTrackEntry
                {
                    RegionIndex = regionIndex,
                    RegionName = regionName ?? string.Empty,
                    LocationName = locationName,
                    MapId = mapId,
                    TrackStatus = DungeonTrackStatus.Visited,
                    BlockingEnemyId = -1,
                    BlockingEnemyName = string.Empty,
                    LastUpdatedTicks = DateTime.UtcNow.Ticks,
                };
                cache.Add(entry);
            }
            else
            {
                if (!string.IsNullOrEmpty(regionName))
                    entry.RegionName = regionName;
                if (mapId != 0)
                    entry.MapId = mapId;
                // Never demote Cleared/Retreated just by re-entering.
                if (entry.TrackStatus != DungeonTrackStatus.Cleared
                    && entry.TrackStatus != DungeonTrackStatus.Retreated)
                {
                    entry.TrackStatus = DungeonTrackStatus.Visited;
                }
                entry.LastUpdatedTicks = DateTime.UtcNow.Ticks;
            }
            dirty = true;
            SaveIfDirty();
            return entry;
        }

        public static DungeonTrackEntry MarkRetreated(int regionIndex, string regionName, string locationName, int mapId,
            int blockingEnemyId, string blockingEnemyName)
        {
            DungeonTrackEntry entry = UpsertVisited(regionIndex, regionName, locationName, mapId);
            if (entry == null)
                return null;
            if (entry.TrackStatus == DungeonTrackStatus.Cleared)
                return entry;

            entry.TrackStatus = DungeonTrackStatus.Retreated;
            if (blockingEnemyId >= 0)
            {
                entry.BlockingEnemyId = blockingEnemyId;
                entry.BlockingEnemyName = string.IsNullOrEmpty(blockingEnemyName)
                    ? ResolveEnemyName(blockingEnemyId)
                    : blockingEnemyName;
            }
            entry.LastUpdatedTicks = DateTime.UtcNow.Ticks;
            dirty = true;
            SaveIfDirty();
            return entry;
        }

        public static DungeonTrackEntry MarkCleared(int regionIndex, string regionName, string locationName, int mapId)
        {
            DungeonTrackEntry entry = UpsertVisited(regionIndex, regionName, locationName, mapId);
            if (entry == null)
                return null;
            entry.TrackStatus = DungeonTrackStatus.Cleared;
            entry.LastUpdatedTicks = DateTime.UtcNow.Ticks;
            dirty = true;
            SaveIfDirty();
            return entry;
        }

        /// <summary>
        /// Clear the recorded blocking/immune enemy so the dungeon is no longer
        /// subtitled "Blocked by Imp (Unstudied)". Status (Visited/Retreated) is kept.
        /// </summary>
        public static DungeonTrackEntry ClearBlockingEnemy(int regionIndex, string locationName, int enemyId = -1)
        {
            if (string.IsNullOrEmpty(locationName))
                return null;
            EnsureCache();
            DungeonTrackEntry entry = Get(regionIndex, locationName);
            if (entry == null)
                return null;
            if (enemyId >= 0 && entry.BlockingEnemyId >= 0 && entry.BlockingEnemyId != enemyId)
                return entry;

            entry.BlockingEnemyId = -1;
            entry.BlockingEnemyName = string.Empty;
            entry.LastUpdatedTicks = DateTime.UtcNow.Ticks;
            dirty = true;
            SaveIfDirty();
            return entry;
        }

        /// <summary>Cycle Visited → Retreated → Cleared → Visited (manual control).</summary>
        public static DungeonTrackEntry CycleStatus(DungeonTrackEntry entry)
        {
            if (entry == null)
                return null;
            EnsureCache();
            switch (entry.TrackStatus)
            {
                case DungeonTrackStatus.Visited:
                    entry.TrackStatus = DungeonTrackStatus.Retreated;
                    break;
                case DungeonTrackStatus.Retreated:
                    entry.TrackStatus = DungeonTrackStatus.Cleared;
                    break;
                default:
                    entry.TrackStatus = DungeonTrackStatus.Visited;
                    break;
            }
            entry.LastUpdatedTicks = DateTime.UtcNow.Ticks;
            dirty = true;
            SaveIfDirty();
            return entry;
        }

        public static bool IsBestiaryStudied(int mobileTypeId)
        {
            if (mobileTypeId < 0)
                return false;
            return PlayerPrefs.GetInt(BestiaryStudiedPrefix + mobileTypeId, 0) == 1;
        }

        public static int GetLastImmuneEnemyId()
        {
            return PlayerPrefs.GetInt(BestiaryLastImmuneKey, -1);
        }

        public static string FormatMinMetalLabel(WeaponMaterialTypes metal)
        {
            switch (metal)
            {
                case WeaponMaterialTypes.None:
                case WeaponMaterialTypes.Iron:
                    return "Iron+";
                case WeaponMaterialTypes.Steel:
                    return "Steel+";
                case WeaponMaterialTypes.Silver:
                    return "Silver+";
                case WeaponMaterialTypes.Elven:
                    return "Elven+";
                case WeaponMaterialTypes.Dwarven:
                    return "Dwarven+";
                case WeaponMaterialTypes.Mithril:
                    return "Mithril+";
                case WeaponMaterialTypes.Adamantium:
                    return "Adamantium+";
                case WeaponMaterialTypes.Ebony:
                    return "Ebony+";
                case WeaponMaterialTypes.Orcish:
                    return "Orcish+";
                case WeaponMaterialTypes.Daedric:
                    return "Daedric+";
                default:
                    return "Steel+";
            }
        }

        public static string ResolveEnemyName(int mobileTypeId)
        {
            if (mobileTypeId < 0)
                return "Unknown";
            try
            {
                if (TextManager.Instance != null)
                {
                    string name = TextManager.Instance.GetLocalizedEnemyName(mobileTypeId);
                    if (!string.IsNullOrEmpty(name))
                        return name;
                }
            }
            catch
            {
                // fall through
            }
            return ((MobileTypes)mobileTypeId).ToString();
        }

        public static WeaponMaterialTypes ResolveMinMetal(int mobileTypeId)
        {
            if (mobileTypeId < 0 || EnemyBasics.Enemies == null)
                return WeaponMaterialTypes.Steel;
            MobileEnemy def;
            if (EnemyBasics.GetEnemy((MobileTypes)mobileTypeId, out def))
                return def.MinMetalToHit;
            return WeaponMaterialTypes.Steel;
        }

        /// <summary>
        /// One-line readiness / status subtitle for HUD banner and sidebar.
        /// Retreated + unstudied → "Retreated · Blocked by Imp (Unstudied)"
        /// Retreated + studied → "Ready · Bring Steel+ (Imp)"
        /// </summary>
        public static string GetReadinessSubtitle(DungeonTrackEntry entry)
        {
            if (entry == null)
                return string.Empty;

            if (entry.TrackStatus == DungeonTrackStatus.Cleared)
                return "Cleared";

            if (entry.TrackStatus == DungeonTrackStatus.Retreated)
            {
                string foe = string.IsNullOrEmpty(entry.BlockingEnemyName)
                    ? (entry.BlockingEnemyId >= 0 ? ResolveEnemyName(entry.BlockingEnemyId) : "foe")
                    : entry.BlockingEnemyName;

                if (entry.BlockingEnemyId >= 0 && IsBestiaryStudied(entry.BlockingEnemyId))
                {
                    string metal = FormatMinMetalLabel(ResolveMinMetal(entry.BlockingEnemyId));
                    return string.Format("Ready · Bring {0} ({1})", metal, foe);
                }

                if (entry.BlockingEnemyId >= 0)
                    return string.Format("Retreated · Blocked by {0} (Unstudied)", foe);

                return "Retreated · Return prepared";
            }

            return "Visited — Not Cleared";
        }

        public static string GetStatusTag(DungeonTrackEntry entry)
        {
            if (entry == null)
                return "VISITED";
            switch (entry.TrackStatus)
            {
                case DungeonTrackStatus.Retreated:
                    return "RETREATED";
                case DungeonTrackStatus.Cleared:
                    return "CLEARED";
                default:
                    return "VISITED";
            }
        }

        public static Color GetStatusColor(DungeonTrackEntry entry)
        {
            if (entry == null)
                return new Color(0.78f, 0.68f, 0.42f, 1f); // muted gold
            switch (entry.TrackStatus)
            {
                case DungeonTrackStatus.Retreated:
                    return new Color(0.92f, 0.62f, 0.22f, 1f); // amber
                case DungeonTrackStatus.Cleared:
                    return new Color(0.55f, 0.72f, 0.48f, 1f); // sage green
                default:
                    return new Color(0.78f, 0.68f, 0.42f, 1f); // muted gold
            }
        }

        public static string TruncateEllipsis(string text, int maxChars)
        {
            if (string.IsNullOrEmpty(text) || maxChars < 2)
                return text ?? string.Empty;
            if (text.Length <= maxChars)
                return text;
            // ASCII ".." — DF pixel fonts lack the Unicode ellipsis glyph (renders as ?)
            if (maxChars <= 2)
                return text.Substring(0, maxChars);
            return text.Substring(0, maxChars - 2) + "..";
        }

        static int CompareForSidebar(DungeonTrackEntry a, DungeonTrackEntry b)
        {
            int ra = Rank(a);
            int rb = Rank(b);
            if (ra != rb)
                return ra.CompareTo(rb);
            string na = a != null ? (a.LocationName ?? string.Empty) : string.Empty;
            string nb = b != null ? (b.LocationName ?? string.Empty) : string.Empty;
            return string.Compare(na, nb, StringComparison.OrdinalIgnoreCase);
        }

        static int Rank(DungeonTrackEntry e)
        {
            if (e == null)
                return 99;
            switch (e.TrackStatus)
            {
                case DungeonTrackStatus.Retreated:
                    return 0;
                case DungeonTrackStatus.Visited:
                    return 1;
                case DungeonTrackStatus.Cleared:
                    return 2;
                default:
                    return 3;
            }
        }

        static void EnsureCache()
        {
            if (cache != null)
                return;
            cache = new List<DungeonTrackEntry>();

            // Visual Preview never reads the player's persistent dungeon tracker.
            if (ephemeralMode || ModernQuestStateStore.IsEphemeralPreviewSession)
            {
                ephemeralMode = true;
                return;
            }

            try
            {
                string json = PlayerPrefs.GetString(PrefsKey, string.Empty);
                if (string.IsNullOrEmpty(json))
                    return;
                DungeonTrackList blob = JsonUtility.FromJson<DungeonTrackList>(json);
                if (blob != null && blob.Items != null)
                {
                    for (int i = 0; i < blob.Items.Count; i++)
                    {
                        if (blob.Items[i] != null && !string.IsNullOrEmpty(blob.Items[i].LocationName))
                            cache.Add(blob.Items[i]);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("DungeonTrackerStore load failed: " + ex.Message);
                cache = new List<DungeonTrackEntry>();
            }
        }

        static void SaveIfDirty()
        {
            if (!dirty)
                return;
            // Never write PlayerPrefs during Visual Preview.
            if (ephemeralMode || ModernQuestStateStore.IsEphemeralPreviewSession)
            {
                dirty = false;
                return;
            }
            try
            {
                var blob = new DungeonTrackList { Items = cache ?? new List<DungeonTrackEntry>() };
                PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(blob));
                PlayerPrefs.Save();
                dirty = false;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("DungeonTrackerStore save failed: " + ex.Message);
            }
        }
    }
}
