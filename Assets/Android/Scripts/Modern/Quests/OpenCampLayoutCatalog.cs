// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Verified 3D Open Camp tactical layouts extracted from ARCH3D.BSA.
    /// Local XZ meters; rot = Y degrees; dy = groundOffsetY. Geometry-validated:
    /// zero overlaps, corridors &gt;= 2.2 m walkable.
    /// </summary>
    public static class OpenCampLayoutCatalog
    {
        public const int LayoutCount = 32;
        public const uint ClimbableStairsModelId = 21027;

        public const string ThemeRuinedStoneOutpost = "ruined_stone_outpost";
        public const string ThemeWagonAmbush = "wagon_ambush";
        public const string ThemeTimberPalisadeCamp = "timber_palisade_camp";
        public const string ThemeCultistShrineRing = "cultist_shrine_ring";
        public const string ThemeHillsideWatchtower = "hillside_watchtower";
        public const string ThemeRockyBeastDen = "rocky_beast_den";

        public enum EnemyRole
        {
            FireGuard = 0,
            Lookout = 1,
            Patrol = 2,
        }

        public struct CampPlacement
        {
            public uint ModelId;
            public float LocalX;
            public float LocalZ;
            public float RotYDegrees;
            public float GroundOffsetY;

            public CampPlacement(uint modelId, float localX, float localZ, float rotYDegrees, float groundOffsetY)
            {
                ModelId = modelId;
                LocalX = localX;
                LocalZ = localZ;
                RotYDegrees = rotYDegrees;
                GroundOffsetY = groundOffsetY;
            }
        }

        public struct CampEnemySlot
        {
            public EnemyRole Role;
            public float LocalX;
            public float LocalZ;
            public Vector2[] Waypoints;

            public CampEnemySlot(EnemyRole role, float localX, float localZ, Vector2[] waypoints)
            {
                Role = role;
                LocalX = localX;
                LocalZ = localZ;
                Waypoints = waypoints ?? System.Array.Empty<Vector2>();
            }
        }

        public sealed class OpenCampLayout
        {
            public string Id;
            public string Theme;
            public string DisplayName;
            public float Radius;
            public Vector2 FireLocalXZ;
            public CampPlacement[] Structures;
            public CampPlacement[] Loot;
            public CampEnemySlot[] Enemies;
        }

        static readonly OpenCampLayout[] Layouts;
        static readonly Dictionary<string, List<int>> ThemeIndexCache;

        static OpenCampLayoutCatalog()
        {
            Layouts = BuildLayouts();
            ThemeIndexCache = new Dictionary<string, List<int>>();
            for (int i = 0; i < Layouts.Length; i++)
            {
                string theme = Layouts[i].Theme;
                List<int> list;
                if (!ThemeIndexCache.TryGetValue(theme, out list))
                {
                    list = new List<int>(4);
                    ThemeIndexCache[theme] = list;
                }
                list.Add(i);
            }
        }

        public static OpenCampLayout GetByIndex(int index)
        {
            if (Layouts == null || Layouts.Length == 0)
                return null;
            if (index < 0)
                index = 0;
            return Layouts[index % Layouts.Length];
        }

        public static OpenCampLayout GetById(string layoutId)
        {
            if (string.IsNullOrEmpty(layoutId) || Layouts == null)
                return null;
            for (int i = 0; i < Layouts.Length; i++)
            {
                if (Layouts[i].Id == layoutId)
                    return Layouts[i];
            }
            return null;
        }

        /// <summary>
        /// Deterministic layout pick from contract seed, filtered by foe archetype theme.
        /// </summary>
        public static OpenCampLayout PickLayout(string contractId, string foeTheme, int salt = 41)
        {
            string[] themes = ResolveThemePool(foeTheme);
            List<int> pool = new List<int>(8);
            if (themes != null)
            {
                for (int t = 0; t < themes.Length; t++)
                {
                    List<int> idxs;
                    if (ThemeIndexCache.TryGetValue(themes[t], out idxs) && idxs != null)
                        pool.AddRange(idxs);
                }
            }
            if (pool.Count == 0)
            {
                for (int i = 0; i < Layouts.Length; i++)
                    pool.Add(i);
            }
            int pick = HashPick(contractId, salt) % pool.Count;
            return Layouts[pool[pick]];
        }

        public static string[] ResolveThemePool(string foeTheme)
        {
            string t = foeTheme != null ? foeTheme.ToLowerInvariant() : string.Empty;
            if (ContainsAny(t, "cult", "necromanc", "daedra", "undead", "vampire", "lich"))
            {
                return new[] { ThemeCultistShrineRing, ThemeRuinedStoneOutpost, ThemeHillsideWatchtower };
            }
            if (ContainsAny(t, "beast", "spriggan", "creature", "monster", "wildlife", "lair", "giant"))
            {
                return new[] { ThemeRockyBeastDen, ThemeRuinedStoneOutpost };
            }
            if (ContainsAny(t, "bandit", "brigand", "smuggler", "deserter", "mercenar", "raider", "thief", "highway"))
            {
                return new[] { ThemeRuinedStoneOutpost, ThemeWagonAmbush, ThemeTimberPalisadeCamp, ThemeHillsideWatchtower };
            }
            // Fallback: any of the 24 layouts.
            return null;
        }

        static bool ContainsAny(string haystack, params string[] needles)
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

        static int HashPick(string key, int salt)
        {
            unchecked
            {
                int h = (key != null ? key.GetHashCode() : 0) * 397;
                h ^= salt * 73856093;
                if (h < 0)
                    h = -h;
                return h;
            }
        }

        static EnemyRole ParseRole(string role)
        {
            if (role == "lookout") return EnemyRole.Lookout;
            if (role == "patrol") return EnemyRole.Patrol;
            return EnemyRole.FireGuard;
        }

        static OpenCampLayout[] BuildLayouts()
        {
            return new OpenCampLayout[]
            {
                new OpenCampLayout
                {
                    Id = "ruin_outpost_01",
                    Theme = "ruined_stone_outpost",
                    DisplayName = "Watchman's Breach",
                    Radius = 14.5f,
                    FireLocalXZ = new Vector2(0.0f, 0.0f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(43413, -3.5f, -8.2f, 8.0f, 1.6f),
                        new CampPlacement(43413, 4.8f, -8.2f, 350.0f, 1.6f),
                        new CampPlacement(43402, -9.8f, -3.0f, 20.0f, 0.735f),
                        new CampPlacement(43511, -10.5f, 4.2f, 5.0f, 1.359f),
                        new CampPlacement(43514, 0.0f, 9.5f, 90.0f, 1.385f),
                        new CampPlacement(21027, 9.5f, 2.0f, 0.0f, -0.05f),
                        new CampPlacement(43402, 8.5f, 9.5f, 180.0f, 0.735f),
                        new CampPlacement(41834, -6.5f, 6.8f, 15.0f, 0.65f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, -7.2f, 3.8f, 90.0f, 0.32f),
                        new CampPlacement(41827, 5.5f, 7.2f, 20.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, -1.8f, 1.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.FireGuard, 2.2f, -1.4f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, 5.8f, -4.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -5.0f, -4.5f, new Vector2[] { new Vector2(-5.5f, -4.5f), new Vector2(-5.5f, 2.5f), new Vector2(1.5f, 5.5f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "ruin_outpost_02",
                    Theme = "ruined_stone_outpost",
                    DisplayName = "Twin-Courtyard Keep",
                    Radius = 15.5f,
                    FireLocalXZ = new Vector2(0.0f, 3.0f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(43514, 0.0f, -7.5f, 90.0f, 1.385f),
                        new CampPlacement(43511, -8.5f, -5.0f, 25.0f, 1.359f),
                        new CampPlacement(43511, 8.5f, -5.0f, 335.0f, 1.359f),
                        new CampPlacement(21027, -8.5f, 3.5f, 90.0f, -0.05f),
                        new CampPlacement(43413, 9.8f, 4.5f, 90.0f, 1.6f),
                        new CampPlacement(43402, 6.5f, 10.5f, 160.0f, 0.735f),
                        new CampPlacement(43402, -6.5f, 10.5f, 200.0f, 0.735f),
                        new CampPlacement(41834, 5.8f, 6.2f, 340.0f, 0.65f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, 0.0f, 10.2f, 180.0f, 0.32f),
                        new CampPlacement(41827, -4.5f, 8.2f, 45.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, 1.8f, 2.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, -3.5f, -3.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, 4.5f, -2.5f, new Vector2[] { new Vector2(4.5f, -2.5f), new Vector2(4.5f, 4.0f), new Vector2(-1.0f, 7.2f) }),
                        new CampEnemySlot(EnemyRole.Patrol, -4.0f, 4.5f, new Vector2[] { new Vector2(-4.0f, 4.5f), new Vector2(-4.0f, -2.0f), new Vector2(3.5f, -3.0f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "ruin_outpost_03",
                    Theme = "ruined_stone_outpost",
                    DisplayName = "Broken Bastion",
                    Radius = 15.0f,
                    FireLocalXZ = new Vector2(0.5f, -0.5f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(43408, -8.5f, -5.5f, 15.0f, 2.795f),
                        new CampPlacement(43413, 1.5f, -9.2f, 354.0f, 1.6f),
                        new CampPlacement(43512, 9.2f, -5.0f, 325.0f, 1.161f),
                        new CampPlacement(43511, -10.2f, 4.0f, 10.0f, 1.359f),
                        new CampPlacement(21027, 9.0f, 4.5f, 180.0f, -0.05f),
                        new CampPlacement(43413, 0.0f, 10.2f, 0.0f, 1.6f),
                        new CampPlacement(41313, -5.0f, 6.5f, 15.0f, -0.0f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, -8.0f, 7.8f, 45.0f, 0.32f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, 0.0f, 2.2f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, 5.2f, -5.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -4.2f, -3.5f, new Vector2[] { new Vector2(-4.2f, -3.5f), new Vector2(4.5f, -3.5f), new Vector2(4.5f, 3.8f) }),
                        new CampEnemySlot(EnemyRole.Patrol, 0.5f, 5.5f, new Vector2[] { new Vector2(0.5f, 5.5f), new Vector2(5.5f, 5.5f), new Vector2(5.5f, -1.5f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "ruin_outpost_04",
                    Theme = "ruined_stone_outpost",
                    DisplayName = "Sunken Gatehouse",
                    Radius = 15.0f,
                    FireLocalXZ = new Vector2(1.0f, 1.0f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(43512, -2.5f, -8.5f, 90.0f, 1.161f),
                        new CampPlacement(43512, 4.5f, -8.5f, 90.0f, 1.161f),
                        new CampPlacement(21027, -9.8f, -1.5f, 180.0f, -0.05f),
                        new CampPlacement(43511, 9.8f, -2.0f, 10.0f, 1.359f),
                        new CampPlacement(43511, 9.5f, 5.5f, 345.0f, 1.359f),
                        new CampPlacement(43413, 1.0f, 10.5f, 0.0f, 1.6f),
                        new CampPlacement(43402, -7.0f, 8.5f, 270.0f, 0.735f),
                        new CampPlacement(41834, 5.5f, 7.2f, 30.0f, 0.65f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, -3.0f, 8.2f, 170.0f, 0.32f),
                        new CampPlacement(41827, 6.2f, 3.8f, 0.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, 1.5f, -1.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.FireGuard, -1.5f, 2.8f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, 6.0f, -5.2f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -5.0f, -4.5f, new Vector2[] { new Vector2(-5.0f, -4.5f), new Vector2(-5.0f, 4.5f), new Vector2(3.5f, 5.0f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "wagon_ambush_01",
                    Theme = "wagon_ambush",
                    DisplayName = "Crescent Caravan Circle",
                    Radius = 14.0f,
                    FireLocalXZ = new Vector2(0.0f, 0.5f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(41239, -3.8f, -7.8f, 65.0f, 0.905f),
                        new CampPlacement(41239, 4.2f, -7.5f, 300.0f, 0.905f),
                        new CampPlacement(41214, -9.2f, -1.5f, 20.0f, 0.86f),
                        new CampPlacement(41214, 9.2f, -1.0f, 335.0f, 0.86f),
                        new CampPlacement(41200, -7.8f, 5.5f, 45.0f, 0.75f),
                        new CampPlacement(41200, 7.8f, 5.5f, 315.0f, 0.75f),
                        new CampPlacement(41313, 0.0f, 9.0f, 0.0f, -0.0f),
                        new CampPlacement(41834, -4.2f, 7.2f, 15.0f, 0.65f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, 3.8f, 7.8f, 180.0f, 0.32f),
                        new CampPlacement(41827, -5.8f, -3.8f, 30.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, -1.6f, 2.0f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.FireGuard, 2.0f, -0.8f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, 0.0f, -4.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -5.5f, 1.5f, new Vector2[] { new Vector2(-5.5f, 1.5f), new Vector2(0.0f, 5.0f), new Vector2(5.5f, 1.5f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "wagon_ambush_02",
                    Theme = "wagon_ambush",
                    DisplayName = "Crossroad Choke",
                    Radius = 14.5f,
                    FireLocalXZ = new Vector2(-1.0f, 1.5f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(41239, -1.5f, -8.5f, 85.0f, 0.905f),
                        new CampPlacement(41200, 5.5f, -7.5f, 340.0f, 0.75f),
                        new CampPlacement(41200, -8.0f, -5.0f, 35.0f, 0.75f),
                        new CampPlacement(41214, 6.8f, -1.0f, 10.0f, 0.86f),
                        new CampPlacement(41239, -7.5f, 3.5f, 15.0f, 0.905f),
                        new CampPlacement(41313, 4.8f, 7.5f, 345.0f, -0.0f),
                        new CampPlacement(41834, -2.5f, 8.0f, 5.0f, 0.65f),
                        new CampPlacement(41204, 9.8f, 3.5f, 15.0f, 0.891f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, -5.5f, 8.0f, 120.0f, 0.32f),
                        new CampPlacement(41827, 7.2f, 4.2f, 350.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, 1.2f, 1.8f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, -4.5f, -4.0f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, 2.5f, -4.2f, new Vector2[] { new Vector2(2.5f, -4.2f), new Vector2(2.5f, 3.8f), new Vector2(-3.8f, 4.8f) }),
                        new CampEnemySlot(EnemyRole.Patrol, -4.0f, 0.0f, new Vector2[] { new Vector2(-4.0f, 0.0f), new Vector2(1.5f, -3.5f), new Vector2(3.5f, 2.5f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "wagon_ambush_03",
                    Theme = "wagon_ambush",
                    DisplayName = "Overturned Toll-Gate",
                    Radius = 14.5f,
                    FireLocalXZ = new Vector2(0.0f, 1.0f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(41702, 0.0f, -8.5f, 0.0f, 1.65f),
                        new CampPlacement(41239, -6.2f, -7.0f, 35.0f, 0.905f),
                        new CampPlacement(41239, 6.2f, -7.0f, 325.0f, 0.905f),
                        new CampPlacement(41206, -9.8f, 0.0f, 5.0f, 0.947f),
                        new CampPlacement(41206, 9.8f, 0.0f, 355.0f, 0.947f),
                        new CampPlacement(41834, -4.8f, 2.5f, 25.0f, 0.65f),
                        new CampPlacement(41834, 4.8f, 2.5f, 335.0f, 0.65f),
                        new CampPlacement(41214, 0.0f, 9.0f, 90.0f, 0.86f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, -4.2f, 8.2f, 160.0f, 0.32f),
                        new CampPlacement(41827, 4.5f, 8.0f, 15.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, 0.0f, 3.2f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, -3.0f, -4.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, 3.2f, -4.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -7.6f, -1.5f, new Vector2[] { new Vector2(-7.6f, -1.5f), new Vector2(-7.6f, 5.8f), new Vector2(0.0f, 6.2f), new Vector2(7.6f, 5.8f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "wagon_ambush_04",
                    Theme = "wagon_ambush",
                    DisplayName = "Smuggler's Staging Yard",
                    Radius = 15.0f,
                    FireLocalXZ = new Vector2(0.0f, -1.0f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(41200, 0.0f, -9.0f, 0.0f, 0.75f),
                        new CampPlacement(41239, -7.2f, -5.5f, 5.0f, 0.905f),
                        new CampPlacement(41239, 7.2f, -5.5f, 355.0f, 0.905f),
                        new CampPlacement(41214, -7.5f, 3.5f, 350.0f, 0.86f),
                        new CampPlacement(41214, 7.5f, 3.5f, 10.0f, 0.86f),
                        new CampPlacement(41313, 0.0f, 7.8f, 0.0f, -0.0f),
                        new CampPlacement(41834, -4.5f, 8.5f, 20.0f, 0.65f),
                        new CampPlacement(41834, 4.5f, 8.5f, 340.0f, 0.65f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, 0.0f, 11.2f, 180.0f, 0.32f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, -1.8f, -2.0f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.FireGuard, 1.8f, 0.8f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -3.5f, -5.5f, new Vector2[] { new Vector2(-3.5f, -5.5f), new Vector2(-3.5f, 3.8f), new Vector2(3.5f, 3.8f), new Vector2(3.5f, -5.5f) }),
                        new CampEnemySlot(EnemyRole.Lookout, 0.0f, 3.5f, System.Array.Empty<Vector2>()),
                    },
                },
                new OpenCampLayout
                {
                    Id = "timber_bandit_01",
                    Theme = "timber_palisade_camp",
                    DisplayName = "Stockade Clearing",
                    Radius = 15.0f,
                    FireLocalXZ = new Vector2(0.0f, 0.0f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(41702, 0.0f, -9.8f, 0.0f, 1.65f),
                        new CampPlacement(41204, -5.5f, -8.5f, 65.0f, 0.891f),
                        new CampPlacement(41204, 5.5f, -8.5f, 295.0f, 0.891f),
                        new CampPlacement(41204, -9.8f, -2.5f, 10.0f, 0.891f),
                        new CampPlacement(41204, -9.5f, 4.5f, 345.0f, 0.891f),
                        new CampPlacement(41204, -5.0f, 9.2f, 65.0f, 0.891f),
                        new CampPlacement(41204, 5.0f, 9.2f, 295.0f, 0.891f),
                        new CampPlacement(21027, 9.5f, 1.0f, 180.0f, -0.05f),
                        new CampPlacement(41313, -4.8f, 4.2f, 20.0f, -0.0f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, -5.8f, 7.0f, 130.0f, 0.32f),
                        new CampPlacement(41827, 4.8f, 6.2f, 340.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, 1.5f, 1.8f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.FireGuard, -1.8f, -1.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, 4.2f, -5.2f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -5.2f, -4.5f, new Vector2[] { new Vector2(-5.2f, -4.5f), new Vector2(4.5f, -4.5f), new Vector2(5.2f, 3.5f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "timber_bandit_02",
                    Theme = "timber_palisade_camp",
                    DisplayName = "Twin-Gate Raider Hold",
                    Radius = 15.0f,
                    FireLocalXZ = new Vector2(0.0f, -2.5f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(41204, -4.5f, -9.2f, 90.0f, 0.891f),
                        new CampPlacement(41204, 4.5f, -9.2f, 90.0f, 0.891f),
                        new CampPlacement(41702, -9.8f, -1.5f, 90.0f, 1.65f),
                        new CampPlacement(41702, 9.8f, -1.5f, 90.0f, 1.65f),
                        new CampPlacement(41204, -7.8f, 6.5f, 325.0f, 0.891f),
                        new CampPlacement(41204, 7.8f, 6.5f, 35.0f, 0.891f),
                        new CampPlacement(41200, 0.0f, 9.8f, 0.0f, 0.75f),
                        new CampPlacement(41313, 0.0f, 4.5f, 0.0f, -0.0f),
                        new CampPlacement(41834, 5.5f, 2.5f, 345.0f, 0.65f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, -4.5f, 7.5f, 145.0f, 0.32f),
                        new CampPlacement(41827, 4.2f, 7.5f, 30.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, -1.8f, -2.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, 5.8f, -5.2f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, -5.8f, -5.2f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -5.0f, 1.2f, new Vector2[] { new Vector2(-5.0f, 1.2f), new Vector2(0.0f, -6.0f), new Vector2(5.0f, -2.0f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "timber_bandit_03",
                    Theme = "timber_palisade_camp",
                    DisplayName = "Timber Overlook Camp",
                    Radius = 15.0f,
                    FireLocalXZ = new Vector2(0.0f, 0.5f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(41200, -3.5f, -8.5f, 12.0f, 0.75f),
                        new CampPlacement(41200, 3.5f, -8.5f, 348.0f, 0.75f),
                        new CampPlacement(41204, -9.2f, -3.5f, 15.0f, 0.891f),
                        new CampPlacement(41204, -9.2f, 3.5f, 345.0f, 0.891f),
                        new CampPlacement(41206, 9.2f, -3.5f, 345.0f, 0.947f),
                        new CampPlacement(41206, 9.2f, 3.5f, 15.0f, 0.947f),
                        new CampPlacement(21027, 1.8f, 9.8f, 90.0f, -0.05f),
                        new CampPlacement(41313, -6.2f, 6.8f, 20.0f, -0.0f),
                        new CampPlacement(41214, 5.5f, 5.5f, 330.0f, 0.86f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, -6.5f, 3.0f, 90.0f, 0.32f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, 1.5f, 1.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.FireGuard, -1.5f, -1.2f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, 0.0f, -5.0f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -5.2f, -4.0f, new Vector2[] { new Vector2(-5.2f, -4.0f), new Vector2(-5.2f, 1.0f), new Vector2(5.2f, 1.0f), new Vector2(5.2f, -4.0f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "timber_bandit_04",
                    Theme = "timber_palisade_camp",
                    DisplayName = "Highwayman's Compound",
                    Radius = 14.5f,
                    FireLocalXZ = new Vector2(1.0f, 0.0f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(41204, 0.0f, -9.0f, 90.0f, 0.891f),
                        new CampPlacement(41206, -6.8f, -7.2f, 55.0f, 0.947f),
                        new CampPlacement(41206, 6.8f, -7.2f, 305.0f, 0.947f),
                        new CampPlacement(41204, -9.5f, 1.0f, 5.0f, 0.891f),
                        new CampPlacement(41204, 9.5f, 1.0f, 355.0f, 0.891f),
                        new CampPlacement(41200, -4.5f, 8.5f, 15.0f, 0.75f),
                        new CampPlacement(41200, 4.5f, 8.5f, 345.0f, 0.75f),
                        new CampPlacement(41214, -4.8f, 2.5f, 30.0f, 0.86f),
                        new CampPlacement(41834, 5.5f, 4.5f, 340.0f, 0.65f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, -1.0f, 7.8f, 180.0f, 0.32f),
                        new CampPlacement(41827, 5.8f, -2.5f, 10.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, 1.5f, 2.2f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, -4.0f, -4.2f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, 4.5f, -4.0f, new Vector2[] { new Vector2(4.5f, -4.0f), new Vector2(4.5f, 1.5f), new Vector2(-1.0f, 4.8f) }),
                        new CampEnemySlot(EnemyRole.Patrol, -5.8f, -1.8f, new Vector2[] { new Vector2(-5.8f, -1.8f), new Vector2(0.0f, -5.0f), new Vector2(5.5f, -4.2f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "cultist_shrine_01",
                    Theme = "cultist_shrine_ring",
                    DisplayName = "Circle of Six Monoliths",
                    Radius = 15.0f,
                    FireLocalXZ = new Vector2(0.0f, -5.5f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(41220, 0.0f, 1.5f, 0.0f, 0.576f),
                        new CampPlacement(43512, 0.0f, -9.8f, 90.0f, 1.161f),
                        new CampPlacement(43512, 0.0f, 11.2f, 90.0f, 1.161f),
                        new CampPlacement(41723, -8.0f, -4.5f, 15.0f, -0.0f),
                        new CampPlacement(41723, 8.0f, -4.5f, 345.0f, -0.0f),
                        new CampPlacement(41723, -9.5f, 2.5f, 0.0f, -0.0f),
                        new CampPlacement(41723, 9.5f, 2.5f, 0.0f, -0.0f),
                        new CampPlacement(41723, -6.8f, 8.5f, 30.0f, -0.0f),
                        new CampPlacement(41723, 6.8f, 8.5f, 330.0f, -0.0f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, -4.0f, 9.8f, 160.0f, 0.32f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, -2.2f, -5.2f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.FireGuard, 2.2f, -5.2f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, 0.0f, 7.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -5.8f, -1.0f, new Vector2[] { new Vector2(-5.8f, -1.0f), new Vector2(-5.8f, 5.5f), new Vector2(5.8f, 5.5f), new Vector2(5.8f, -1.0f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "cultist_shrine_02",
                    Theme = "cultist_shrine_ring",
                    DisplayName = "Sanctuary of the Breached Arch",
                    Radius = 15.0f,
                    FireLocalXZ = new Vector2(0.0f, -2.5f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(43514, 0.0f, -8.5f, 90.0f, 1.385f),
                        new CampPlacement(41222, 0.0f, 4.0f, 0.0f, 0.662f),
                        new CampPlacement(43402, -9.0f, -3.5f, 25.0f, 0.735f),
                        new CampPlacement(43402, 9.0f, -3.5f, 335.0f, 0.735f),
                        new CampPlacement(41723, -8.2f, 4.5f, 10.0f, -0.0f),
                        new CampPlacement(41723, 8.2f, 4.5f, 350.0f, -0.0f),
                        new CampPlacement(43413, 0.0f, 11.2f, 0.0f, 1.6f),
                        new CampPlacement(41723, -4.8f, 9.2f, 0.0f, -0.0f),
                        new CampPlacement(41723, 4.8f, 9.2f, 0.0f, -0.0f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, 0.0f, 9.2f, 180.0f, 0.32f),
                        new CampPlacement(41827, -6.5f, 7.5f, 35.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, -2.5f, -2.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, 4.8f, -4.8f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -5.2f, 0.5f, new Vector2[] { new Vector2(-5.2f, 0.5f), new Vector2(-5.2f, 7.6f), new Vector2(5.2f, 7.6f), new Vector2(5.2f, 0.5f) }),
                        new CampEnemySlot(EnemyRole.FireGuard, 4.2f, 3.5f, System.Array.Empty<Vector2>()),
                    },
                },
                new OpenCampLayout
                {
                    Id = "cultist_shrine_03",
                    Theme = "cultist_shrine_ring",
                    DisplayName = "Twin-Altar Processional",
                    Radius = 15.5f,
                    FireLocalXZ = new Vector2(0.0f, -3.0f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(43512, 0.0f, -9.5f, 90.0f, 1.161f),
                        new CampPlacement(41723, -5.0f, -7.0f, 0.0f, -0.0f),
                        new CampPlacement(41723, 5.0f, -7.0f, 0.0f, -0.0f),
                        new CampPlacement(41723, -5.5f, -1.0f, 0.0f, -0.0f),
                        new CampPlacement(41723, 5.5f, -1.0f, 0.0f, -0.0f),
                        new CampPlacement(41222, 0.0f, 5.5f, 180.0f, 0.662f),
                        new CampPlacement(21027, -9.8f, 4.0f, 90.0f, -0.05f),
                        new CampPlacement(43511, 9.8f, 4.0f, 0.0f, 1.359f),
                        new CampPlacement(43413, 0.0f, 11.8f, 0.0f, 1.6f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, 6.2f, 8.8f, 225.0f, 0.32f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, -2.0f, -3.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.FireGuard, 2.0f, -3.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, 0.0f, 1.0f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -5.0f, 4.5f, new Vector2[] { new Vector2(-5.0f, 4.5f), new Vector2(-5.0f, 9.5f), new Vector2(4.5f, 9.5f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "cultist_shrine_04",
                    Theme = "cultist_shrine_ring",
                    DisplayName = "Shadowed Cairn Ring",
                    Radius = 15.5f,
                    FireLocalXZ = new Vector2(0.0f, -5.5f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(41220, 0.0f, 1.8f, 30.0f, 0.576f),
                        new CampPlacement(42000, -5.2f, -8.5f, 20.0f, 2.455f),
                        new CampPlacement(42000, 5.2f, -8.5f, 325.0f, 2.455f),
                        new CampPlacement(41723, -9.8f, -1.0f, 0.0f, -0.0f),
                        new CampPlacement(41723, 9.8f, -1.0f, 0.0f, -0.0f),
                        new CampPlacement(42000, -8.2f, 7.5f, 45.0f, 2.455f),
                        new CampPlacement(42000, 8.2f, 7.5f, 315.0f, 2.455f),
                        new CampPlacement(41723, 0.0f, 10.5f, 0.0f, -0.0f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, -3.2f, 9.5f, 150.0f, 0.32f),
                        new CampPlacement(41827, 3.5f, 9.2f, 340.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, 0.0f, -3.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, -6.2f, -3.0f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, 6.2f, -3.0f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -5.8f, 1.2f, new Vector2[] { new Vector2(-5.8f, 1.2f), new Vector2(-4.6f, 4.5f), new Vector2(0.0f, 6.8f), new Vector2(4.6f, 4.5f), new Vector2(5.8f, 1.2f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "hillside_fort_01",
                    Theme = "hillside_watchtower",
                    DisplayName = "Twin-Tower Redoubt",
                    Radius = 16.0f,
                    FireLocalXZ = new Vector2(0.0f, -1.5f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(43408, -8.8f, -7.0f, 15.0f, 2.795f),
                        new CampPlacement(43408, 8.8f, -7.0f, 255.0f, 2.795f),
                        new CampPlacement(43413, 0.0f, -9.8f, 0.0f, 1.6f),
                        new CampPlacement(21027, 0.0f, 6.5f, 0.0f, -0.05f),
                        new CampPlacement(43511, -10.5f, 2.5f, 5.0f, 1.359f),
                        new CampPlacement(43511, 10.5f, 2.5f, 355.0f, 1.359f),
                        new CampPlacement(41834, -6.5f, 8.2f, 20.0f, 0.65f),
                        new CampPlacement(41834, 6.5f, 8.2f, 340.0f, 0.65f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, 0.0f, 11.2f, 180.0f, 0.32f),
                        new CampPlacement(41827, -7.0f, 4.2f, 0.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, -2.0f, -1.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.FireGuard, 2.0f, -1.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, -4.5f, -5.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, 5.0f, -4.5f, new Vector2[] { new Vector2(5.0f, -4.5f), new Vector2(5.5f, 2.5f), new Vector2(-5.5f, 2.5f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "hillside_fort_02",
                    Theme = "hillside_watchtower",
                    DisplayName = "Switchback Rampart",
                    Radius = 15.5f,
                    FireLocalXZ = new Vector2(1.5f, 1.5f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(43413, -2.5f, -9.5f, 5.0f, 1.6f),
                        new CampPlacement(43413, 4.5f, -4.8f, 355.0f, 1.6f),
                        new CampPlacement(21027, -9.5f, -1.5f, 0.0f, -0.05f),
                        new CampPlacement(43408, 9.5f, 4.5f, 175.0f, 2.795f),
                        new CampPlacement(43514, -1.5f, 9.8f, 90.0f, 1.385f),
                        new CampPlacement(41200, 7.5f, -8.5f, 325.0f, 0.75f),
                        new CampPlacement(41313, -5.2f, 5.5f, 10.0f, -0.0f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, 5.2f, 8.2f, 215.0f, 0.32f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, 1.5f, 3.8f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, 3.2f, -7.8f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -4.5f, -5.5f, new Vector2[] { new Vector2(-4.5f, -5.5f), new Vector2(-4.5f, 0.5f), new Vector2(4.5f, 0.5f) }),
                        new CampEnemySlot(EnemyRole.Patrol, 0.5f, 6.2f, new Vector2[] { new Vector2(0.5f, 6.2f), new Vector2(5.2f, 4.5f), new Vector2(5.2f, -1.2f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "hillside_fort_03",
                    Theme = "hillside_watchtower",
                    DisplayName = "Citadel Outpost",
                    Radius = 15.5f,
                    FireLocalXZ = new Vector2(0.0f, 0.0f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(43514, 0.0f, -9.0f, 90.0f, 1.385f),
                        new CampPlacement(43408, -9.2f, -2.5f, 0.0f, 2.795f),
                        new CampPlacement(43511, 9.5f, -3.5f, 345.0f, 1.359f),
                        new CampPlacement(43511, 9.5f, 4.0f, 15.0f, 1.359f),
                        new CampPlacement(21027, 0.0f, 9.8f, 180.0f, -0.05f),
                        new CampPlacement(41313, -5.5f, 6.2f, 20.0f, -0.0f),
                        new CampPlacement(41834, 5.5f, 6.5f, 335.0f, 0.65f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, -5.2f, 9.8f, 160.0f, 0.32f),
                        new CampPlacement(41827, 5.5f, 2.0f, 15.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, 1.8f, -1.2f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.FireGuard, -1.8f, 1.8f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, 5.2f, -5.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -4.5f, -5.0f, new Vector2[] { new Vector2(-4.5f, -5.0f), new Vector2(4.5f, -5.0f), new Vector2(4.5f, 3.5f), new Vector2(-1.0f, 5.2f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "hillside_fort_04",
                    Theme = "hillside_watchtower",
                    DisplayName = "Watchman's Ridge",
                    Radius = 15.5f,
                    FireLocalXZ = new Vector2(-1.0f, 0.0f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(43413, -4.5f, -8.8f, 12.0f, 1.6f),
                        new CampPlacement(43413, 4.5f, -8.8f, 348.0f, 1.6f),
                        new CampPlacement(43402, -9.8f, 0.5f, 10.0f, 0.735f),
                        new CampPlacement(21027, 9.2f, 3.5f, 180.0f, -0.05f),
                        new CampPlacement(43413, -2.0f, 9.8f, 0.0f, 1.6f),
                        new CampPlacement(41214, 4.5f, -2.5f, 340.0f, 0.86f),
                        new CampPlacement(41834, -6.0f, 6.5f, 15.0f, 0.65f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, -2.5f, 7.8f, 175.0f, 0.32f),
                        new CampPlacement(41827, 4.8f, 7.5f, 350.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, -1.5f, 2.2f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, 0.0f, -5.2f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -5.5f, -4.5f, new Vector2[] { new Vector2(-5.5f, -4.5f), new Vector2(-5.5f, 2.5f), new Vector2(3.5f, 4.5f) }),
                        new CampEnemySlot(EnemyRole.Lookout, 4.2f, 2.5f, System.Array.Empty<Vector2>()),
                    },
                },
                new OpenCampLayout
                {
                    Id = "rocky_den_01",
                    Theme = "rocky_beast_den",
                    DisplayName = "Crag Basin",
                    Radius = 15.5f,
                    FireLocalXZ = new Vector2(0.0f, 0.5f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(42000, -4.5f, -8.5f, 15.0f, 2.455f),
                        new CampPlacement(42000, 4.8f, -8.2f, 330.0f, 2.455f),
                        new CampPlacement(41707, -10.0f, 0.0f, 25.0f, -0.0f),
                        new CampPlacement(41707, 10.0f, 0.5f, 340.0f, -0.0f),
                        new CampPlacement(42000, -6.5f, 8.5f, 40.0f, 2.455f),
                        new CampPlacement(42000, 6.5f, 8.5f, 320.0f, 2.455f),
                        new CampPlacement(41723, 0.0f, 10.5f, 0.0f, -0.0f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, 0.0f, 8.2f, 180.0f, 0.32f),
                        new CampPlacement(41827, -3.5f, 6.2f, 35.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, 0.0f, 2.8f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, 0.0f, -4.8f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -3.8f, -2.5f, new Vector2[] { new Vector2(-3.8f, -2.5f), new Vector2(-3.8f, 4.2f), new Vector2(3.8f, 4.2f), new Vector2(3.8f, -2.5f) }),
                        new CampEnemySlot(EnemyRole.FireGuard, 3.2f, -1.5f, System.Array.Empty<Vector2>()),
                    },
                },
                new OpenCampLayout
                {
                    Id = "rocky_den_02",
                    Theme = "rocky_beast_den",
                    DisplayName = "Split-Rock Gorge",
                    Radius = 15.5f,
                    FireLocalXZ = new Vector2(0.5f, 1.0f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(42000, -1.5f, -9.2f, 30.0f, 2.455f),
                        new CampPlacement(41707, -9.5f, -4.5f, 10.0f, -0.0f),
                        new CampPlacement(42000, 8.0f, -5.5f, 340.0f, 2.455f),
                        new CampPlacement(42000, -7.8f, 4.0f, 50.0f, 2.455f),
                        new CampPlacement(41707, 9.5f, 4.5f, 345.0f, -0.0f),
                        new CampPlacement(42000, 0.0f, 10.2f, 15.0f, 2.455f),
                        new CampPlacement(41723, -3.5f, 8.5f, 0.0f, -0.0f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, 4.5f, 8.2f, 210.0f, 0.32f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, 0.5f, 3.2f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, 3.2f, -4.8f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -4.0f, -3.8f, new Vector2[] { new Vector2(-4.0f, -3.8f), new Vector2(3.5f, -1.5f), new Vector2(-2.5f, 4.8f) }),
                        new CampEnemySlot(EnemyRole.Patrol, 4.2f, 1.2f, new Vector2[] { new Vector2(4.2f, 1.2f), new Vector2(4.2f, -3.5f), new Vector2(-3.2f, -3.5f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "rocky_den_03",
                    Theme = "rocky_beast_den",
                    DisplayName = "Collapsed Cairn Hollow",
                    Radius = 15.0f,
                    FireLocalXZ = new Vector2(0.0f, 0.0f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(43402, -4.5f, -8.5f, 20.0f, 0.735f),
                        new CampPlacement(42000, 4.8f, -8.2f, 335.0f, 2.455f),
                        new CampPlacement(42000, -9.2f, 0.5f, 35.0f, 2.455f),
                        new CampPlacement(43402, 9.2f, 1.0f, 210.0f, 0.735f),
                        new CampPlacement(41707, -4.5f, 9.5f, 15.0f, -0.0f),
                        new CampPlacement(42000, 5.5f, 8.5f, 350.0f, 2.455f),
                        new CampPlacement(41723, 0.5f, 6.8f, 0.0f, -0.0f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, -5.0f, 4.5f, 110.0f, 0.32f),
                        new CampPlacement(41827, 5.2f, 3.8f, 330.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, -1.8f, -1.8f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.FireGuard, 2.0f, 1.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, 0.2f, -5.2f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -4.8f, -3.2f, new Vector2[] { new Vector2(-4.8f, -3.2f), new Vector2(4.5f, -3.2f), new Vector2(4.5f, 2.0f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "rocky_den_04",
                    Theme = "rocky_beast_den",
                    DisplayName = "Lair of the Broken Arch",
                    Radius = 15.5f,
                    FireLocalXZ = new Vector2(0.0f, 0.5f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(43512, 0.0f, -9.0f, 90.0f, 1.161f),
                        new CampPlacement(42000, -6.5f, -7.8f, 15.0f, 2.455f),
                        new CampPlacement(42000, 6.5f, -7.8f, 345.0f, 2.455f),
                        new CampPlacement(41707, -9.8f, 2.5f, 20.0f, -0.0f),
                        new CampPlacement(41707, 9.8f, 2.5f, 340.0f, -0.0f),
                        new CampPlacement(42000, -4.5f, 9.8f, 40.0f, 2.455f),
                        new CampPlacement(42000, 4.5f, 9.8f, 320.0f, 2.455f),
                        new CampPlacement(41834, 0.0f, 8.5f, 0.0f, 0.65f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, -3.8f, 5.2f, 130.0f, 0.32f),
                        new CampPlacement(41827, 3.8f, 5.2f, 230.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, -1.5f, 2.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.FireGuard, 1.8f, 2.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, 0.0f, -4.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -3.6f, -1.5f, new Vector2[] { new Vector2(-3.6f, -1.5f), new Vector2(3.6f, -1.5f), new Vector2(3.6f, 2.8f) }),
                    },
                },
                // --- Two-story / balcony camps (verified ARCH3D, stairs 21027 + pavilion/deck) ---
                new OpenCampLayout
                {
                    Id = "twostory_tollhouse_01",
                    Theme = "ruined_stone_outpost",
                    DisplayName = "Abandoned Customs Tollhouse",
                    Radius = 17.0f,
                    FireLocalXZ = new Vector2(0.0f, 2.2f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(21027, -2.6f, -3.5f, 0.0f, -0.05f),
                        new CampPlacement(41313, 0.75f, -6.65f, 0.0f, 0.0f),
                        new CampPlacement(43514, -8.2f, -5.8f, 15.0f, 1.385f),
                        new CampPlacement(43413, 8.6f, -6.5f, 165.0f, 1.6f),
                        new CampPlacement(41214, -7.4f, 4.8f, 35.0f, 0.86f),
                        new CampPlacement(41834, 7.8f, 3.6f, 200.0f, 0.65f),
                        new CampPlacement(43402, 6.2f, 9.5f, 220.0f, 0.735f),
                        new CampPlacement(41206, -5.5f, 10.4f, 85.0f, 0.947f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, 3.8f, -9.5f, 180.0f, 0.32f),
                        new CampPlacement(41827, -4.8f, 4.5f, 40.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, 1.6f, 3.8f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, 0.75f, -6.65f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -3.5f, 1.5f, new Vector2[] { new Vector2(-3.5f, 1.5f), new Vector2(4.2f, 0.5f), new Vector2(4.2f, -2.2f), new Vector2(-2.5f, -0.5f) }),
                        new CampEnemySlot(EnemyRole.Patrol, 4.8f, 5.5f, new Vector2[] { new Vector2(4.8f, 5.5f), new Vector2(-2.8f, 7.2f), new Vector2(1.5f, 8.2f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "twostory_signal_keep_02",
                    Theme = "hillside_watchtower",
                    DisplayName = "Ruined Two-Story Signal Keep",
                    Radius = 17.5f,
                    FireLocalXZ = new Vector2(0.5f, 2.5f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(21027, -3.2f, -2.8f, 0.0f, -0.05f),
                        new CampPlacement(41313, 0.15f, -5.95f, 0.0f, 0.0f),
                        new CampPlacement(43502, 7.4f, -8.8f, 15.0f, 2.795f),
                        new CampPlacement(43511, -8.8f, -3.5f, 20.0f, 1.359f),
                        new CampPlacement(43413, 8.8f, 1.5f, 85.0f, 1.6f),
                        new CampPlacement(43402, -7.4f, 6.8f, 40.0f, 0.735f),
                        new CampPlacement(41834, 5.0f, 8.6f, 170.0f, 0.65f),
                        new CampPlacement(42000, -1.5f, 10.8f, 10.0f, 2.455f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, 4.6f, -4.0f, 210.0f, 0.32f),
                        new CampPlacement(41827, -4.2f, 7.2f, 30.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, 2.2f, 3.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, 0.15f, -5.95f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -4.2f, 2.0f, new Vector2[] { new Vector2(-4.2f, 2.0f), new Vector2(4.5f, 1.5f), new Vector2(4.5f, -1.5f) }),
                        new CampEnemySlot(EnemyRole.Patrol, 2.0f, 6.5f, new Vector2[] { new Vector2(2.0f, 6.5f), new Vector2(-4.5f, 4.5f), new Vector2(-1.0f, 1.0f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "twostory_cloister_03",
                    Theme = "cultist_shrine_ring",
                    DisplayName = "Collapsed Cloister & Upper Gallery",
                    Radius = 18.5f,
                    FireLocalXZ = new Vector2(0.2f, 1.5f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(21027, -4.2f, -3.8f, 0.0f, -0.05f),
                        new CampPlacement(41313, -0.85f, -6.95f, 0.0f, 0.0f),
                        new CampPlacement(43109, 7.4f, -6.2f, 30.0f, 2.22f),
                        new CampPlacement(43202, -16.8f, -1.5f, 0.0f, 0.05f),
                        new CampPlacement(41220, 6.8f, 5.5f, 0.0f, 0.576f),
                        new CampPlacement(41723, 0.8f, 10.5f, 0.0f, 0.0f),
                        new CampPlacement(41723, -4.2f, 11.2f, 25.0f, 0.0f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, 2.8f, -9.8f, 175.0f, 0.32f),
                        new CampPlacement(41827, 2.5f, 7.8f, 330.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, 1.8f, 1.8f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, -0.85f, -6.95f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, 2.2f, -2.5f, new Vector2[] { new Vector2(2.2f, -2.5f), new Vector2(2.2f, 4.5f), new Vector2(-2.5f, 5.5f) }),
                        new CampEnemySlot(EnemyRole.Patrol, -2.0f, 6.5f, new Vector2[] { new Vector2(-2.0f, 6.5f), new Vector2(3.5f, 1.0f), new Vector2(1.5f, -3.5f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "twostory_sawyard_04",
                    Theme = "timber_palisade_camp",
                    DisplayName = "Timber Logging & Sawyard Outpost",
                    Radius = 17.0f,
                    FireLocalXZ = new Vector2(0.0f, 2.5f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(21027, -3.0f, -3.0f, 0.0f, -0.05f),
                        new CampPlacement(41314, 0.7f, -6.15f, 0.0f, 0.0f),
                        new CampPlacement(41702, -8.8f, -5.2f, 20.0f, 1.65f),
                        new CampPlacement(41204, 7.8f, -5.5f, 15.0f, 0.891f),
                        new CampPlacement(41239, 8.0f, 2.8f, 170.0f, 0.905f),
                        new CampPlacement(41834, -7.8f, 3.5f, 15.0f, 0.65f),
                        new CampPlacement(41200, -4.5f, 9.8f, 170.0f, 0.75f),
                        new CampPlacement(41204, 4.8f, 9.5f, 85.0f, 0.891f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, 4.5f, -8.8f, 200.0f, 0.32f),
                        new CampPlacement(41827, -4.8f, 5.2f, 25.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, 1.8f, 3.2f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, 0.7f, -6.15f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -3.5f, 1.5f, new Vector2[] { new Vector2(-3.5f, 1.5f), new Vector2(3.5f, 1.0f), new Vector2(3.5f, -2.5f) }),
                        new CampEnemySlot(EnemyRole.Patrol, 3.2f, 6.2f, new Vector2[] { new Vector2(3.2f, 6.2f), new Vector2(-3.2f, 6.5f), new Vector2(-3.2f, 2.5f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "twostory_river_gate_05",
                    Theme = "wagon_ambush",
                    DisplayName = "Smuggler's Ruined River-Gate",
                    Radius = 17.5f,
                    FireLocalXZ = new Vector2(0.0f, 2.0f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(21027, -2.8f, -3.2f, 0.0f, -0.05f),
                        new CampPlacement(41313, 0.55f, -6.35f, 0.0f, 0.0f),
                        new CampPlacement(43512, -8.6f, -6.2f, 85.0f, 1.161f),
                        new CampPlacement(43512, 7.6f, -6.2f, 95.0f, 1.161f),
                        new CampPlacement(41239, -7.8f, 3.2f, 25.0f, 0.905f),
                        new CampPlacement(41214, 7.6f, 3.8f, 330.0f, 0.86f),
                        new CampPlacement(41834, -4.4f, 9.5f, 10.0f, 0.65f),
                        new CampPlacement(43413, 4.4f, 9.8f, 175.0f, 1.6f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, -8.2f, -9.2f, 145.0f, 0.32f),
                        new CampPlacement(41827, 4.2f, 6.0f, 210.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, 1.6f, 3.0f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, 0.55f, -6.35f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -3.5f, 1.0f, new Vector2[] { new Vector2(-3.5f, 1.0f), new Vector2(3.8f, 1.0f), new Vector2(3.8f, -2.5f) }),
                        new CampEnemySlot(EnemyRole.Patrol, 0.0f, 6.2f, new Vector2[] { new Vector2(0.0f, 6.2f), new Vector2(-4.0f, 5.5f), new Vector2(3.5f, 4.5f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "twostory_redoubt_06",
                    Theme = "hillside_watchtower",
                    DisplayName = "Hilltop Stone Redoubt",
                    Radius = 18.5f,
                    FireLocalXZ = new Vector2(0.0f, 2.2f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(21027, -5.2f, -2.8f, 0.0f, -0.05f),
                        new CampPlacement(41314, -1.5f, -5.95f, 0.0f, 0.0f),
                        new CampPlacement(43508, 8.6f, -4.8f, 220.0f, 0.856f),
                        new CampPlacement(43408, -9.6f, 4.8f, 30.0f, 2.795f),
                        new CampPlacement(43413, -3.2f, 10.5f, 175.0f, 1.6f),
                        new CampPlacement(41707, 8.5f, 7.2f, 20.0f, 0.0f),
                        new CampPlacement(41834, -1.5f, -11.2f, 10.0f, 0.65f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, 8.6f, -4.8f, 180.0f, 0.32f),
                        new CampPlacement(41827, -5.4f, 6.8f, 45.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, 1.6f, 3.0f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, -1.5f, -5.95f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -4.2f, 2.5f, new Vector2[] { new Vector2(-4.2f, 2.5f), new Vector2(2.5f, 1.5f), new Vector2(2.5f, -2.5f) }),
                        new CampEnemySlot(EnemyRole.Patrol, 2.5f, 5.0f, new Vector2[] { new Vector2(2.5f, 5.0f), new Vector2(-3.5f, 5.8f), new Vector2(-1.0f, 1.2f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "twostory_coaching_yard_07",
                    Theme = "wagon_ambush",
                    DisplayName = "Wayfarer's Ruined Coaching Inn Yard",
                    Radius = 17.5f,
                    FireLocalXZ = new Vector2(0.0f, 2.5f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(21027, -3.0f, -3.2f, 0.0f, -0.05f),
                        new CampPlacement(41313, 0.35f, -6.35f, 0.0f, 0.0f),
                        new CampPlacement(43405, 7.4f, -6.4f, 10.0f, 2.795f),
                        new CampPlacement(41239, -8.6f, -1.2f, 15.0f, 0.905f),
                        new CampPlacement(41214, 7.8f, 3.8f, 340.0f, 0.86f),
                        new CampPlacement(41206, -7.6f, 8.2f, 70.0f, 0.947f),
                        new CampPlacement(41206, 4.8f, 9.8f, 95.0f, 0.947f),
                        new CampPlacement(41834, -1.5f, 9.8f, 0.0f, 0.65f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, 3.8f, -9.5f, 195.0f, 0.32f),
                        new CampPlacement(41827, -4.5f, 4.8f, 20.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, 1.6f, 3.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, 0.35f, -6.35f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -3.5f, 1.5f, new Vector2[] { new Vector2(-3.5f, 1.5f), new Vector2(3.8f, 1.5f), new Vector2(3.8f, -2.0f) }),
                        new CampEnemySlot(EnemyRole.Patrol, 2.2f, 6.5f, new Vector2[] { new Vector2(2.2f, 6.5f), new Vector2(-3.8f, 6.2f), new Vector2(-2.0f, 2.0f) }),
                    },
                },
                new OpenCampLayout
                {
                    Id = "twostory_barrow_terrace_08",
                    Theme = "cultist_shrine_ring",
                    DisplayName = "Sunken Barrow Watch-Terrace",
                    Radius = 18.5f,
                    FireLocalXZ = new Vector2(0.0f, 1.8f),
                    Structures = new CampPlacement[]
                    {
                        new CampPlacement(21027, -3.5f, -3.0f, 0.0f, -0.05f),
                        new CampPlacement(41313, -0.15f, -6.15f, 0.0f, 0.0f),
                        new CampPlacement(43509, 9.2f, -6.8f, 25.0f, 4.762f),
                        new CampPlacement(74082, -8.2f, 3.2f, 0.0f, 0.65f),
                        new CampPlacement(43512, 7.8f, 3.8f, 15.0f, 1.161f),
                        new CampPlacement(41723, -3.2f, 9.8f, 0.0f, 0.0f),
                        new CampPlacement(41723, 3.2f, 9.8f, 20.0f, 0.0f),
                        new CampPlacement(42000, -10.5f, -6.2f, 35.0f, 2.455f),
                    },
                    Loot = new CampPlacement[]
                    {
                        new CampPlacement(41812, -8.2f, 7.2f, 120.0f, 0.32f),
                        new CampPlacement(41827, 4.2f, 6.5f, 240.0f, 0.3f),
                    },
                    Enemies = new CampEnemySlot[]
                    {
                        new CampEnemySlot(EnemyRole.FireGuard, 1.6f, 2.5f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Lookout, -0.15f, -6.15f, System.Array.Empty<Vector2>()),
                        new CampEnemySlot(EnemyRole.Patrol, -3.5f, 2.0f, new Vector2[] { new Vector2(-3.5f, 2.0f), new Vector2(3.5f, 1.5f), new Vector2(3.5f, -2.0f) }),
                        new CampEnemySlot(EnemyRole.Patrol, 0.0f, 6.5f, new Vector2[] { new Vector2(0.0f, 6.5f), new Vector2(-4.2f, 5.5f), new Vector2(3.8f, 4.5f) }),
                    },
                }
            };
        }
    }
}
