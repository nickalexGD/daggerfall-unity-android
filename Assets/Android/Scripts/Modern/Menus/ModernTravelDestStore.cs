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

    /// <summary>PlayerPrefs persistence for travel Recent / Favorites lists.</summary>
    public static class ModernTravelDestStore
    {
        const string RecentKey = "dfu_android_travel_recent_v1";
        const string FavoritesKey = "dfu_android_travel_favorites_v1";
        const int RecentMax = 8;

        public static List<ModernTravelDestEntry> LoadRecent()
        {
            return Load(RecentKey);
        }

        public static List<ModernTravelDestEntry> LoadFavorites()
        {
            return Load(FavoritesKey);
        }

        public static void RecordRecent(string region, string location, int mapId)
        {
            if (string.IsNullOrEmpty(location))
                return;
            List<ModernTravelDestEntry> list = LoadRecent();
            RemoveMatch(list, region, location, mapId);
            list.Insert(0, new ModernTravelDestEntry
            {
                RegionName = region ?? string.Empty,
                LocationName = location,
                MapId = mapId
            });
            while (list.Count > RecentMax)
                list.RemoveAt(list.Count - 1);
            Save(RecentKey, list);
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

        static List<ModernTravelDestEntry> Load(string key)
        {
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
