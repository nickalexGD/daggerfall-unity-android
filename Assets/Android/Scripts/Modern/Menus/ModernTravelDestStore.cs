// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    [Serializable]
    public class ModernTravelDestEntry
    {
        public string RegionName;
        public string LocationName;
        public int MapId;
        /// <summary>Quest display name when sourced from an active quest site (Quests tab).</summary>
        public string QuestTitle;
        /// <summary>True when this is a WildernessCamp map-pixel destination (no MAPS.BSA location).</summary>
        public bool IsCampPixel;
        /// <summary>Wilderness camp map pixel X; -1 when unused.</summary>
        public int MapPixelX = -1;
        /// <summary>Wilderness camp map pixel Y; -1 when unused.</summary>
        public int MapPixelY = -1;
    }

    [Serializable]
    class ModernTravelDestList
    {
        public List<ModernTravelDestEntry> Items = new List<ModernTravelDestEntry>();
    }

    /// <summary>
    /// PlayerPrefs persistence for travel Recent / Favorites lists.
    /// Recent is scoped per character so Playtest Lab / other saves never leak unvisited locations.
    /// </summary>
    public static class ModernTravelDestStore
    {
        const string LegacyRecentKey = "dfu_android_travel_recent_v1";
        const string RecentKeyPrefix = "dfu_android_travel_recent_v2_";
        const string FavoritesKey = "dfu_android_travel_favorites_v1";
        const int RecentMax = 8;

        static List<ModernTravelDestEntry> ephemeralRecent;
        static bool ephemeralMode;
        static bool clearedLegacy;

        /// <summary>Visual Preview / Playtest Lab: clean in-memory Recent, no PlayerPrefs I/O.</summary>
        public static void EnterEphemeralMode()
        {
            ephemeralMode = true;
            ephemeralRecent = new List<ModernTravelDestEntry>();
        }

        public static void ExitEphemeralMode()
        {
            if (!ephemeralMode)
                return;
            ephemeralMode = false;
            ephemeralRecent = null;
        }

        /// <summary>Wipe Recent for a fresh New Game / character switch into empty slate.</summary>
        public static void ClearRecentForNewGame()
        {
            if (ephemeralMode)
            {
                ephemeralRecent = new List<ModernTravelDestEntry>();
                return;
            }
            ClearLegacyGlobalRecent();
            string key = RecentPrefsKey();
            if (!string.IsNullOrEmpty(key))
            {
                PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
        }

        public static List<ModernTravelDestEntry> LoadRecent()
        {
            ClearLegacyGlobalRecent();
            if (ephemeralMode)
                return new List<ModernTravelDestEntry>(ephemeralRecent ?? new List<ModernTravelDestEntry>());
            return Load(RecentPrefsKey());
        }

        public static List<ModernTravelDestEntry> LoadFavorites()
        {
            return Load(FavoritesKey);
        }

        public static void RecordRecent(string region, string location, int mapId)
        {
            if (string.IsNullOrEmpty(location))
                return;

            if (ephemeralMode)
            {
                if (ephemeralRecent == null)
                    ephemeralRecent = new List<ModernTravelDestEntry>();
                RemoveMatch(ephemeralRecent, region, location, mapId);
                ephemeralRecent.Insert(0, new ModernTravelDestEntry
                {
                    RegionName = region ?? string.Empty,
                    LocationName = location,
                    MapId = mapId
                });
                while (ephemeralRecent.Count > RecentMax)
                    ephemeralRecent.RemoveAt(ephemeralRecent.Count - 1);
                return;
            }

            string key = RecentPrefsKey();
            if (string.IsNullOrEmpty(key))
                return;

            List<ModernTravelDestEntry> list = Load(key);
            RemoveMatch(list, region, location, mapId);
            list.Insert(0, new ModernTravelDestEntry
            {
                RegionName = region ?? string.Empty,
                LocationName = location,
                MapId = mapId
            });
            while (list.Count > RecentMax)
                list.RemoveAt(list.Count - 1);
            Save(key, list);
        }

        public static bool IsFavorite(string region, string location, int mapId)
        {
            List<ModernTravelDestEntry> list = LoadFavorites();
            return FindIndex(list, region, location, mapId) >= 0;
        }

        public static bool ToggleFavorite(string region, string location, int mapId)
        {
            List<ModernTravelDestEntry> list = LoadFavorites();
            int idx = FindIndex(list, region, location, mapId);
            if (idx >= 0)
            {
                list.RemoveAt(idx);
                Save(FavoritesKey, list);
                return false;
            }
            list.Insert(0, new ModernTravelDestEntry
            {
                RegionName = region ?? string.Empty,
                LocationName = location,
                MapId = mapId
            });
            Save(FavoritesKey, list);
            return true;
        }

        static string RecentPrefsKey()
        {
            string name = null;
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerEntity != null)
                    name = GameManager.Instance.PlayerEntity.Name;
            }
            catch { /* entity unavailable */ }
            if (string.IsNullOrEmpty(name) || name == "Unknown")
                return null;
            // Sanitize so PlayerPrefs key stays stable/safe.
            char[] chars = name.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                char c = chars[i];
                if (!(char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == ' '))
                    chars[i] = '_';
            }
            return RecentKeyPrefix + new string(chars).Replace(' ', '_');
        }

        static void ClearLegacyGlobalRecent()
        {
            if (clearedLegacy)
                return;
            clearedLegacy = true;
            if (PlayerPrefs.HasKey(LegacyRecentKey))
            {
                PlayerPrefs.DeleteKey(LegacyRecentKey);
                PlayerPrefs.Save();
            }
        }

        static List<ModernTravelDestEntry> Load(string key)
        {
            if (string.IsNullOrEmpty(key))
                return new List<ModernTravelDestEntry>();
            try
            {
                string json = PlayerPrefs.GetString(key, string.Empty);
                if (string.IsNullOrEmpty(json))
                    return new List<ModernTravelDestEntry>();
                ModernTravelDestList blob = JsonUtility.FromJson<ModernTravelDestList>(json);
                if (blob == null || blob.Items == null)
                    return new List<ModernTravelDestEntry>();
                return blob.Items;
            }
            catch
            {
                return new List<ModernTravelDestEntry>();
            }
        }

        static void Save(string key, List<ModernTravelDestEntry> items)
        {
            if (string.IsNullOrEmpty(key))
                return;
            var blob = new ModernTravelDestList { Items = items ?? new List<ModernTravelDestEntry>() };
            PlayerPrefs.SetString(key, JsonUtility.ToJson(blob));
            PlayerPrefs.Save();
        }

        static void RemoveMatch(List<ModernTravelDestEntry> list, string region, string location, int mapId)
        {
            int idx = FindIndex(list, region, location, mapId);
            if (idx >= 0)
                list.RemoveAt(idx);
        }

        static int FindIndex(List<ModernTravelDestEntry> list, string region, string location, int mapId)
        {
            if (list == null)
                return -1;
            for (int i = 0; i < list.Count; i++)
            {
                ModernTravelDestEntry e = list[i];
                if (e == null)
                    continue;
                if (mapId != 0 && e.MapId == mapId)
                    return i;
                if (string.Equals(e.LocationName, location, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(e.RegionName ?? string.Empty, region ?? string.Empty, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }
    }
}
