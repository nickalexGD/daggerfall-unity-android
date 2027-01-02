// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Phase 2 open-world zone catalog loaded from Resources JSON via JsonUtility.
    /// Local XZ meters; rot = Y degrees; dy = groundOffsetY.
    /// </summary>
    public static class OpenCampLayoutCatalog
    {
        public const int LayoutCount = 64;
        public const uint ClimbableStairsModelId = 21027;

        public const string ThemeRuinedStoneOutpost = "ruined_stone_outpost";
        public const string ThemeWagonAmbush = "wagon_ambush";
        public const string ThemeTimberPalisadeCamp = "timber_palisade_camp";
        public const string ThemeCultistShrineRing = "cultist_shrine_ring";
        public const string ThemeHillsideWatchtower = "hillside_watchtower";
        public const string ThemeRockyBeastDen = "rocky_beast_den";

        public const string ThemeTagBanditRaider = "bandit_raider";
        public const string ThemeTagMercenary = "mercenary";
        public const string ThemeTagCultistArcane = "cultist_arcane";
        public const string ThemeTagNecromancer = "necromancer";
        public const string ThemeTagUndeadBarrow = "undead_barrow";
        public const string ThemeTagSyndicateThief = "syndicate_thief";
        public const string ThemeTagSmuggler = "smuggler";
        public const string ThemeTagNobleKnight = "noble_knight";
        public const string ThemeTagBorderFort = "border_fort";
        public const string ThemeTagWildBeast = "wild_beast";
        public const string ThemeTagHunter = "hunter";
        public const string ThemeTagNoncombatSocial = "noncombat_social";
        public const string ThemeTagInvestigation = "investigation";

        public const string RoleTagSmallCamp = "small_camp";
        public const string RoleTagFortifiedOutpost = "fortified_outpost";
        public const string RoleTagTallLandmarkBoss = "tall_landmark_boss";
        public const string RoleTagNoncombatSite = "noncombat_site";

        public const string ZoneClassFortifiedCompound = "fortified_compound";
        public const string ZoneClassTemporaryCamp = "temporary_camp";
        public const string ZoneClassNoncombatHybrid = "noncombat_hybrid";

        const string ResourceName = "open_world_zones_v8.min";
        const string VisitCountsKey = "OpenZone_VisitCounts_v3";
        const string RecentRingKey = "OpenZone_RecentRing_v3";
        const int RecentRingCap = 36;
        const int RecentExcludeWindow = 32;
        const int DefaultPickSalt = 41;

        public enum EnemyRole
        {
            FireGuard = 0,
            Lookout = 1,
            Patrol = 2,
            Commander = 3,
        }

        public struct CampPlacement
        {
            public uint ModelId;
            public float LocalX;
            public float LocalZ;
            public float RotYDegrees;
            public float GroundOffsetY;
            public string Tag;
            public string Category;
            public string Tier;

            public CampPlacement(uint modelId, float localX, float localZ, float rotYDegrees, float groundOffsetY)
            {
                ModelId = modelId;
                LocalX = localX;
                LocalZ = localZ;
                RotYDegrees = rotYDegrees;
                GroundOffsetY = groundOffsetY;
                Tag = string.Empty;
                Category = string.Empty;
                Tier = string.Empty;
            }

            public CampPlacement(
                uint modelId,
                float localX,
                float localZ,
                float rotYDegrees,
                float groundOffsetY,
                string tag,
                string category,
                string tier = null)
            {
                ModelId = modelId;
                LocalX = localX;
                LocalZ = localZ;
                RotYDegrees = rotYDegrees;
                GroundOffsetY = groundOffsetY;
                Tag = tag ?? string.Empty;
                Category = category ?? string.Empty;
                Tier = tier ?? string.Empty;
            }
        }

        public struct CampEnemySlot
        {
            public EnemyRole Role;
            public float LocalX;
            public float LocalZ;
            public Vector2[] Waypoints;
            public float YOffset;
            public float FacingYaw;
            /// <summary>Encounter pocket id for same-pocket alert shouts (defaults to pocket_a).</summary>
            public readonly string PocketId;

            public CampEnemySlot(EnemyRole role, float localX, float localZ, Vector2[] waypoints)
            {
                Role = role;
                LocalX = localX;
                LocalZ = localZ;
                Waypoints = waypoints ?? Array.Empty<Vector2>();
                YOffset = 0f;
                FacingYaw = 0f;
                PocketId = "pocket_a";
            }

            public CampEnemySlot(
                EnemyRole role,
                float localX,
                float localZ,
                Vector2[] waypoints,
                float yOffset,
                float facingYaw)
            {
                Role = role;
                LocalX = localX;
                LocalZ = localZ;
                Waypoints = waypoints ?? Array.Empty<Vector2>();
                YOffset = yOffset;
                FacingYaw = facingYaw;
                PocketId = "pocket_a";
            }

            public CampEnemySlot(
                EnemyRole role,
                float localX,
                float localZ,
                Vector2[] waypoints,
                float yOffset,
                float facingYaw,
                string pocketId)
            {
                Role = role;
                LocalX = localX;
                LocalZ = localZ;
                Waypoints = waypoints ?? Array.Empty<Vector2>();
                YOffset = yOffset;
                FacingYaw = facingYaw;
                PocketId = string.IsNullOrEmpty(pocketId) ? "pocket_a" : pocketId;
            }
        }

        public struct CampDoor
        {
            public uint ModelId;
            public float LocalX;
            public float LocalZ;
            public float RotYDegrees;
            public float GroundOffsetY;
            public string Category;
            public string Tag;
            public bool Locked;
            public int LockpickingDC;
            public string HingeSide;
        }

        public struct CampLadder
        {
            public uint ModelId;
            public float LocalX;
            public float LocalZ;
            public float RotYDegrees;
            public float GroundOffsetY;
            public string Category;
            public string Tag;
            public float TopX;
            public float TopZ;
            public float TopY;
            public float BaseY;
        }

        public struct CampNote
        {
            public string Title;
            public string Text;
            public float LocalX;
            public float LocalZ;
            public float YOffset;
            public uint SurfaceModelId;
        }

        public struct CampVaultProp
        {
            public uint ModelId;
            public float LocalX;
            public float LocalZ;
            public float RotYDegrees;
            public string Tag;
        }

        public sealed class CampCellar
        {
            public uint RoomModelId;
            public float DepthOffsetY;
            public string Title;
            public string NoteTitle;
            public string NoteText;
            public bool HasGuardian;
            public string GuardianRole;
            public uint ReturnLadderModelId;
            public CampVaultProp[] VaultProps;
        }

        public sealed class CampCellarHatch
        {
            public uint ModelId;
            public float LocalX;
            public float LocalZ;
            public float RotYDegrees;
            public float GroundOffsetY;
            public string Category;
            public string Tag;
            public CampCellar Cellar;
        }

        public sealed class CampQuestLead
        {
            public string ObjectLabel;
            public string RumorText;
            public string HookCategory;
            public uint PropModelId;
            public float LocalX;
            public float LocalZ;
            public float YOffset;
        }

        public sealed class OpenCampLayout
        {
            public string Id;
            public string Theme;
            public string[] ThemeTags;
            public string RoleTag;
            public string DisplayName;
            public string ZoneClass;
            public float Radius;
            public float MaxLandmarkHeightM;
            public bool IsTallLandmark;
            public float[] ElevatedLevels;
            public Vector2 FireLocalXZ;
            public CampPlacement[] Structures;
            public CampPlacement[] Props;
            public CampDoor[] Doors;
            public CampLadder[] Ladders;
            public CampPlacement[] Chests;
            public CampPlacement[] Loot;
            public CampNote[] Notes;
            public CampCellarHatch CellarHatch;
            public CampQuestLead QuestLead;
            public CampEnemySlot[] Enemies;
        }

        #region JsonUtility DTOs (field names match JSON camelCase exactly)

        [Serializable]
        public class OpenWorldZoneDatabase
        {
            public string version;
            public int zoneCount;
            public OpenWorldZoneDto[] zones;
        }

        [Serializable]
        public class OpenWorldZoneDto
        {
            public string id;
            public string displayName;
            public string zoneClass;
            public string theme;
            public string[] themeTags;
            public string roleTag;
            public string footprint;
            public float radius;
            public float maxLandmarkHeightM;
            public bool isTallLandmark;
            public float[] elevatedLevels;
            public OpenWorldVec2Dto fireLocalXZ;
            public OpenWorldEntryRouteDto[] entryRoutes;
            public OpenWorldPlacementDto[] structures;
            public OpenWorldPlacementDto[] props;
            public OpenWorldDoorDto[] doors;
            public OpenWorldLadderDto[] ladders;
            public OpenWorldChestDto[] chests;
            public OpenWorldNoteDto[] notes;
            public OpenWorldCellarHatchDto cellarHatch;
            public OpenWorldQuestLeadDto questLead;
            public OpenWorldEnemyDto[] enemies;
            public OpenWorldZoneStatsDto stats;
        }

        [Serializable]
        public class OpenWorldVec2Dto
        {
            public float x;
            public float y;
        }

        [Serializable]
        public class OpenWorldEntryRouteDto
        {
            public string type;
            public string label;
            public float x;
            public float z;
            public float approachX;
            public float approachZ;
        }

        [Serializable]
        public class OpenWorldPlacementDto
        {
            public int modelId;
            public float x;
            public float z;
            public float rotY;
            public float groundOffsetY;
            public string category;
            public string tag;
        }

        [Serializable]
        public class OpenWorldDoorDto
        {
            public int modelId;
            public float x;
            public float z;
            public float rotY;
            public float groundOffsetY;
            public string category;
            public string tag;
            public bool locked;
            public int lockpickingDC;
            public string hingeSide;
        }

        [Serializable]
        public class OpenWorldLadderDto
        {
            public int modelId;
            public float x;
            public float z;
            public float rotY;
            public float groundOffsetY;
            public string category;
            public string tag;
            public float topX;
            public float topZ;
            public float topY;
            public float baseY;
        }

        [Serializable]
        public class OpenWorldChestDto
        {
            public int modelId;
            public float x;
            public float z;
            public float rotY;
            public float groundOffsetY;
            public string category;
            public string tag;
            public string tier;
        }

        [Serializable]
        public class OpenWorldNoteDto
        {
            public string title;
            /// <summary>Primary readable body (v8 catalogs populate both text and body).</summary>
            public string text;
            /// <summary>Alias for text — prefer coalescing so C# notes[].Text is never blank.</summary>
            public string body;
            public float x;
            public float z;
            public float yOffset;
            public int surfaceModelId;
        }

        [Serializable]
        public class OpenWorldCellarHatchDto
        {
            public int modelId;
            public float x;
            public float z;
            public float rotY;
            public float groundOffsetY;
            public string category;
            public string tag;
            public OpenWorldCellarDto cellar;
        }

        [Serializable]
        public class OpenWorldCellarDto
        {
            public int roomModelId;
            public float depthOffsetY;
            public string title;
            public string noteTitle;
            public string noteText;
            public bool hasGuardian;
            public string guardianRole;
            public int returnLadderModelId;
            public OpenWorldVaultPropDto[] vaultProps;
        }

        [Serializable]
        public class OpenWorldVaultPropDto
        {
            public int modelId;
            public float localX;
            public float localZ;
            public float rotY;
            public string tag;
        }

        [Serializable]
        public class OpenWorldQuestLeadDto
        {
            public string objectLabel;
            public string rumorText;
            public string hookCategory;
            public int propModelId;
            public float x;
            public float z;
            public float yOffset;
        }

        [Serializable]
        public class OpenWorldEnemyDto
        {
            public string role;
            public float x;
            public float z;
            public float yOffset;
            public float facingYaw;
            public OpenWorldVec2Dto[] waypoints;
            public string pocketId;
        }

        [Serializable]
        public class OpenWorldZoneStatsDto
        {
            public int structureCount;
            public int propCount;
            public int totalObjects;
            public int enemySlots;
        }

        #endregion

        static readonly OpenCampLayout[] Layouts;
        static readonly OpenWorldZoneDto[] ZoneDtos;
        static readonly Dictionary<string, List<int>> ThemeIndexCache;
        static readonly Dictionary<string, List<int>> ThemeTagIndexCache;
        static readonly Dictionary<string, List<int>> RoleTagIndexCache;

        static OpenCampLayoutCatalog()
        {
            OpenWorldZoneDto[] dtos;
            Layouts = LoadLayoutsFromResources(out dtos);
            ZoneDtos = dtos ?? Array.Empty<OpenWorldZoneDto>();
            ThemeIndexCache = new Dictionary<string, List<int>>();
            ThemeTagIndexCache = new Dictionary<string, List<int>>();
            RoleTagIndexCache = new Dictionary<string, List<int>>();
            if (Layouts == null)
            {
                Debug.LogError("[OpenCampLayoutCatalog] Layouts null after load — open camps will be empty.");
                return;
            }

            if (Layouts.Length != LayoutCount)
            {
                Debug.LogError("[OpenCampLayoutCatalog] Expected " + LayoutCount
                    + " v8 zones, loaded " + Layouts.Length
                    + ". Refusing silent fallback — open-camp spawns require a complete catalog.");
            }
            else
            {
                Debug.Log("[OpenCampLayoutCatalog] Loaded " + Layouts.Length
                    + " open_world_zones_v8 zones (zero fallback).");
            }

            for (int i = 0; i < Layouts.Length; i++)
            {
                OpenCampLayout layout = Layouts[i];
                if (layout == null)
                    continue;

                if (!string.IsNullOrEmpty(layout.Theme))
                    AddIndex(ThemeIndexCache, layout.Theme, i);

                if (layout.ThemeTags != null)
                {
                    for (int t = 0; t < layout.ThemeTags.Length; t++)
                    {
                        if (!string.IsNullOrEmpty(layout.ThemeTags[t]))
                            AddIndex(ThemeTagIndexCache, layout.ThemeTags[t], i);
                    }
                }

                if (!string.IsNullOrEmpty(layout.RoleTag))
                    AddIndex(RoleTagIndexCache, layout.RoleTag, i);
            }
        }

        /// <summary>
        /// True when Resources/<see cref="ResourceName"/> loaded exactly <see cref="LayoutCount"/> zones.
        /// Used by CI / runtime asserts — never treat a partial or empty catalog as success.
        /// </summary>
        public static bool IsCatalogFullyLoaded
        {
            get { return Layouts != null && Layouts.Length == LayoutCount; }
        }

        /// <summary>Number of layouts currently loaded (0 when Resources JSON failed).</summary>
        public static int LoadedLayoutCount
        {
            get { return Layouts != null ? Layouts.Length : 0; }
        }

        /// <summary>Expected note count across the cleaned v8 64-camp catalog.</summary>
        public const int ExpectedTotalNoteCount = 185;

        /// <summary>Sum of authored notes across all loaded zones (0 if catalog empty).</summary>
        public static int TotalNoteCount
        {
            get
            {
                if (Layouts == null)
                    return 0;
                int total = 0;
                for (int i = 0; i < Layouts.Length; i++)
                {
                    if (Layouts[i] != null && Layouts[i].Notes != null)
                        total += Layouts[i].Notes.Length;
                }
                return total;
            }
        }

        static void AddIndex(Dictionary<string, List<int>> cache, string key, int index)
        {
            List<int> list;
            if (!cache.TryGetValue(key, out list))
            {
                list = new List<int>(4);
                cache[key] = list;
            }
            list.Add(index);
        }

        /// <summary>
        /// Open-zone JSON uses Json-array vec2s ([x,y]) for fireLocalXZ / waypoints.
        /// Unity JsonUtility only deserializes object vec2s ({x,y}) — rewrite in-memory
        /// without mutating the authored Resources asset on disk.
        /// v8 also ships optional maze metadata (interiorSections / interiorDoorways /
        /// interiorDensity) that JsonUtility cannot map; strip those nested values before
        /// FromJson so unknown object-arrays cannot trip the serializer.
        /// </summary>
        static string NormalizeJsonUtilityVec2Arrays(string json)
        {
            if (string.IsNullOrEmpty(json))
                return json;

            json = StripUnsupportedV8Metadata(json);

            // "fireLocalXZ":[x,y] -> {"x":x,"y":y}
            json = Regex.Replace(
                json,
                "\"fireLocalXZ\"\\s*:\\s*\\[\\s*([-+0-9.eE]+)\\s*,\\s*([-+0-9.eE]+)\\s*\\]",
                "\"fireLocalXZ\":{\"x\":$1,\"y\":$2}");

            // "waypoints":[[x,z],...] -> [{"x":x,"y":z},...]
            json = Regex.Replace(
                json,
                "\"waypoints\"\\s*:\\s*\\[(?<body>(?:\\s*\\[[^\\]]+\\]\\s*,?)*)\\]",
                m =>
                {
                    string body = m.Groups["body"].Value;
                    string converted = Regex.Replace(
                        body,
                        "\\[\\s*([-+0-9.eE]+)\\s*,\\s*([-+0-9.eE]+)\\s*\\]",
                        "{\"x\":$1,\"y\":$2}");
                    return "\"waypoints\":[" + converted + "]";
                });

            return json;
        }

        /// <summary>
        /// Remove v8-only metadata keys (nested arrays/objects + density string) in-memory.
        /// Authored Resources JSON is left untouched on disk.
        /// </summary>
        static string StripUnsupportedV8Metadata(string json)
        {
            if (string.IsNullOrEmpty(json))
                return json;

            json = StripJsonProperty(json, "interiorSections");
            json = StripJsonProperty(json, "interiorDoorways");
            json = StripJsonProperty(json, "interiorDensity");
            return json;
        }

        static string StripJsonProperty(string json, string propertyName)
        {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(propertyName))
                return json;

            string needle = "\"" + propertyName + "\"";
            var sb = new StringBuilder(json.Length);
            int i = 0;
            while (i < json.Length)
            {
                int hit = json.IndexOf(needle, i, StringComparison.Ordinal);
                if (hit < 0)
                {
                    sb.Append(json, i, json.Length - i);
                    break;
                }

                sb.Append(json, i, hit - i);
                int cursor = hit + needle.Length;
                while (cursor < json.Length && char.IsWhiteSpace(json[cursor]))
                    cursor++;
                if (cursor >= json.Length || json[cursor] != ':')
                {
                    // Not a property assignment — keep the matched text and continue.
                    sb.Append(json, hit, cursor - hit);
                    i = cursor;
                    continue;
                }

                cursor++; // skip ':'
                while (cursor < json.Length && char.IsWhiteSpace(json[cursor]))
                    cursor++;
                cursor = SkipJsonValue(json, cursor);
                while (cursor < json.Length && char.IsWhiteSpace(json[cursor]))
                    cursor++;
                if (cursor < json.Length && json[cursor] == ',')
                    cursor++;
                else
                {
                    // Value was last in its object — drop a preceding comma if we left one.
                    int trimmed = sb.Length;
                    while (trimmed > 0 && char.IsWhiteSpace(sb[trimmed - 1]))
                        trimmed--;
                    if (trimmed > 0 && sb[trimmed - 1] == ',')
                        sb.Length = trimmed - 1;
                }

                i = cursor;
            }

            return sb.ToString();
        }

        static int SkipJsonValue(string json, int index)
        {
            if (index >= json.Length)
                return index;

            char c = json[index];
            if (c == '"')
            {
                index++;
                while (index < json.Length)
                {
                    char ch = json[index++];
                    if (ch == '\\' && index < json.Length)
                    {
                        index++;
                        continue;
                    }
                    if (ch == '"')
                        break;
                }
                return index;
            }

            if (c == '{' || c == '[')
            {
                char open = c;
                char close = c == '{' ? '}' : ']';
                int depth = 1;
                index++;
                while (index < json.Length && depth > 0)
                {
                    char ch = json[index++];
                    if (ch == '"')
                    {
                        while (index < json.Length)
                        {
                            char s = json[index++];
                            if (s == '\\' && index < json.Length)
                            {
                                index++;
                                continue;
                            }
                            if (s == '"')
                                break;
                        }
                        continue;
                    }
                    if (ch == open)
                        depth++;
                    else if (ch == close)
                        depth--;
                }
                return index;
            }

            // number / true / false / null / bare token
            while (index < json.Length)
            {
                char ch = json[index];
                if (ch == ',' || ch == '}' || ch == ']' || char.IsWhiteSpace(ch))
                    break;
                index++;
            }
            return index;
        }

        static OpenCampLayout[] LoadLayoutsFromResources(out OpenWorldZoneDto[] dtos)
        {
            dtos = Array.Empty<OpenWorldZoneDto>();
            try
            {
                TextAsset asset = Resources.Load<TextAsset>(ResourceName);
                if (asset == null || string.IsNullOrEmpty(asset.text))
                {
                    Debug.LogError("[OpenCampLayoutCatalog] Failed to load Resources/" + ResourceName);
                    return Array.Empty<OpenCampLayout>();
                }

                string normalized = NormalizeJsonUtilityVec2Arrays(asset.text);
                OpenWorldZoneDatabase db = JsonUtility.FromJson<OpenWorldZoneDatabase>(normalized);
                if (db == null || db.zones == null || db.zones.Length == 0)
                {
                    Debug.LogError("[OpenCampLayoutCatalog] open_world_zones_v8.min JSON parsed empty.");
                    return Array.Empty<OpenCampLayout>();
                }

                if (db.zones.Length != LayoutCount)
                {
                    Debug.LogError("[OpenCampLayoutCatalog] open_world_zones_v8.min parsed "
                        + db.zones.Length + " zones; expected " + LayoutCount
                        + ". Returning empty so callers cannot silently use a partial catalog.");
                    dtos = Array.Empty<OpenWorldZoneDto>();
                    return Array.Empty<OpenCampLayout>();
                }

                dtos = db.zones;
                var layouts = new OpenCampLayout[db.zones.Length];
                for (int i = 0; i < db.zones.Length; i++)
                    layouts[i] = ConvertZone(db.zones[i]);
                return layouts;
            }
            catch (Exception ex)
            {
                Debug.LogError("[OpenCampLayoutCatalog] Exception loading Phase 2 zones: " + ex.Message);
                return Array.Empty<OpenCampLayout>();
            }
        }

        static OpenCampLayout ConvertZone(OpenWorldZoneDto dto)
        {
            if (dto == null)
                return null;

            CampPlacement[] chests = ConvertChests(dto.chests);
            return new OpenCampLayout
            {
                Id = dto.id ?? string.Empty,
                Theme = dto.theme ?? string.Empty,
                ThemeTags = dto.themeTags != null ? (string[])dto.themeTags.Clone() : Array.Empty<string>(),
                RoleTag = dto.roleTag ?? string.Empty,
                DisplayName = dto.displayName ?? string.Empty,
                ZoneClass = dto.zoneClass ?? string.Empty,
                Radius = dto.radius,
                MaxLandmarkHeightM = dto.maxLandmarkHeightM,
                IsTallLandmark = dto.isTallLandmark,
                ElevatedLevels = dto.elevatedLevels != null
                    ? (float[])dto.elevatedLevels.Clone()
                    : Array.Empty<float>(),
                FireLocalXZ = dto.fireLocalXZ != null
                    ? new Vector2(dto.fireLocalXZ.x, dto.fireLocalXZ.y)
                    : Vector2.zero,
                Structures = ConvertPlacements(dto.structures),
                Props = ConvertPlacements(dto.props),
                Doors = ConvertDoors(dto.doors),
                Ladders = ConvertLadders(dto.ladders),
                Chests = chests,
                Loot = chests,
                Notes = ConvertNotes(dto.notes),
                CellarHatch = ConvertCellarHatch(dto.cellarHatch),
                QuestLead = ConvertQuestLead(dto.questLead),
                Enemies = ConvertEnemies(dto.enemies),
            };
        }

        static CampPlacement[] ConvertPlacements(OpenWorldPlacementDto[] src)
        {
            if (src == null || src.Length == 0)
                return Array.Empty<CampPlacement>();
            var dst = new CampPlacement[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                OpenWorldPlacementDto p = src[i];
                if (p == null)
                    continue;
                dst[i] = new CampPlacement(
                    (uint)Mathf.Max(0, p.modelId),
                    p.x,
                    p.z,
                    p.rotY,
                    p.groundOffsetY,
                    p.tag,
                    p.category);
            }
            return dst;
        }

        static CampPlacement[] ConvertChests(OpenWorldChestDto[] src)
        {
            if (src == null || src.Length == 0)
                return Array.Empty<CampPlacement>();
            var dst = new CampPlacement[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                OpenWorldChestDto p = src[i];
                if (p == null)
                    continue;
                dst[i] = new CampPlacement(
                    (uint)Mathf.Max(0, p.modelId),
                    p.x,
                    p.z,
                    p.rotY,
                    p.groundOffsetY,
                    p.tag,
                    p.category,
                    p.tier);
            }
            return dst;
        }

        static CampDoor[] ConvertDoors(OpenWorldDoorDto[] src)
        {
            if (src == null || src.Length == 0)
                return Array.Empty<CampDoor>();
            var dst = new CampDoor[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                OpenWorldDoorDto p = src[i];
                if (p == null)
                    continue;
                dst[i] = new CampDoor
                {
                    ModelId = (uint)Mathf.Max(0, p.modelId),
                    LocalX = p.x,
                    LocalZ = p.z,
                    RotYDegrees = p.rotY,
                    GroundOffsetY = p.groundOffsetY,
                    Category = p.category ?? string.Empty,
                    Tag = p.tag ?? string.Empty,
                    Locked = p.locked,
                    LockpickingDC = p.lockpickingDC,
                    HingeSide = p.hingeSide ?? string.Empty,
                };
            }
            return dst;
        }

        static CampLadder[] ConvertLadders(OpenWorldLadderDto[] src)
        {
            if (src == null || src.Length == 0)
                return Array.Empty<CampLadder>();
            var dst = new CampLadder[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                OpenWorldLadderDto p = src[i];
                if (p == null)
                    continue;
                dst[i] = new CampLadder
                {
                    ModelId = (uint)Mathf.Max(0, p.modelId),
                    LocalX = p.x,
                    LocalZ = p.z,
                    RotYDegrees = p.rotY,
                    GroundOffsetY = p.groundOffsetY,
                    Category = p.category ?? string.Empty,
                    Tag = p.tag ?? string.Empty,
                    TopX = p.topX,
                    TopZ = p.topZ,
                    TopY = p.topY,
                    BaseY = p.baseY,
                };
            }
            return dst;
        }

        static CampNote[] ConvertNotes(OpenWorldNoteDto[] src)
        {
            if (src == null || src.Length == 0)
                return Array.Empty<CampNote>();
            var dst = new CampNote[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                OpenWorldNoteDto n = src[i];
                if (n == null)
                    continue;
                // v8 catalogs populate BOTH text and body; either may be the only populated field
                // on older catalogs — never leave CampNote.Text blank when body is present.
                string body = !string.IsNullOrEmpty(n.text) ? n.text
                    : (!string.IsNullOrEmpty(n.body) ? n.body : string.Empty);
                dst[i] = new CampNote
                {
                    Title = n.title ?? string.Empty,
                    Text = body,
                    LocalX = n.x,
                    LocalZ = n.z,
                    YOffset = n.yOffset,
                    SurfaceModelId = (uint)Mathf.Max(0, n.surfaceModelId),
                };
            }
            return dst;
        }

        static CampCellarHatch ConvertCellarHatch(OpenWorldCellarHatchDto src)
        {
            if (src == null)
                return null;

            CampVaultProp[] vault = Array.Empty<CampVaultProp>();
            CampCellar cellar = null;
            if (src.cellar != null)
            {
                if (src.cellar.vaultProps != null && src.cellar.vaultProps.Length > 0)
                {
                    vault = new CampVaultProp[src.cellar.vaultProps.Length];
                    for (int i = 0; i < src.cellar.vaultProps.Length; i++)
                    {
                        OpenWorldVaultPropDto v = src.cellar.vaultProps[i];
                        if (v == null)
                            continue;
                        vault[i] = new CampVaultProp
                        {
                            ModelId = (uint)Mathf.Max(0, v.modelId),
                            LocalX = v.localX,
                            LocalZ = v.localZ,
                            RotYDegrees = v.rotY,
                            Tag = v.tag ?? string.Empty,
                        };
                    }
                }

                cellar = new CampCellar
                {
                    RoomModelId = (uint)Mathf.Max(0, src.cellar.roomModelId),
                    DepthOffsetY = src.cellar.depthOffsetY,
                    Title = src.cellar.title ?? string.Empty,
                    NoteTitle = src.cellar.noteTitle ?? string.Empty,
                    NoteText = src.cellar.noteText ?? string.Empty,
                    HasGuardian = src.cellar.hasGuardian,
                    GuardianRole = src.cellar.guardianRole ?? string.Empty,
                    ReturnLadderModelId = (uint)Mathf.Max(0, src.cellar.returnLadderModelId),
                    VaultProps = vault,
                };
            }

            return new CampCellarHatch
            {
                ModelId = (uint)Mathf.Max(0, src.modelId),
                LocalX = src.x,
                LocalZ = src.z,
                RotYDegrees = src.rotY,
                GroundOffsetY = src.groundOffsetY,
                Category = src.category ?? string.Empty,
                Tag = src.tag ?? string.Empty,
                Cellar = cellar,
            };
        }

        static CampQuestLead ConvertQuestLead(OpenWorldQuestLeadDto src)
        {
            if (src == null)
                return null;
            return new CampQuestLead
            {
                ObjectLabel = src.objectLabel ?? string.Empty,
                RumorText = src.rumorText ?? string.Empty,
                HookCategory = src.hookCategory ?? string.Empty,
                PropModelId = (uint)Mathf.Max(0, src.propModelId),
                LocalX = src.x,
                LocalZ = src.z,
                YOffset = src.yOffset,
            };
        }

        static CampEnemySlot[] ConvertEnemies(OpenWorldEnemyDto[] src)
        {
            if (src == null || src.Length == 0)
                return Array.Empty<CampEnemySlot>();
            var dst = new CampEnemySlot[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                OpenWorldEnemyDto e = src[i];
                if (e == null)
                    continue;
                dst[i] = new CampEnemySlot(
                    ParseRole(e.role),
                    e.x,
                    e.z,
                    ConvertWaypoints(e.waypoints),
                    e.yOffset,
                    e.facingYaw,
                    e.pocketId);
            }
            return dst;
        }

        static Vector2[] ConvertWaypoints(OpenWorldVec2Dto[] src)
        {
            if (src == null || src.Length == 0)
                return Array.Empty<Vector2>();
            var dst = new Vector2[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                if (src[i] == null)
                    continue;
                dst[i] = new Vector2(src[i].x, src[i].y);
            }
            return dst;
        }

        /// <summary>
        /// Touch the static catalog so the ~1 MB Phase 2 JSON parse happens at boot,
        /// not on the first contract accept / camp resolve frame (snowy-town hitch).
        /// </summary>
        public static string[] GetAllLayoutIds()
        {
            if (Layouts == null || Layouts.Length == 0)
                return Array.Empty<string>();
            var ids = new string[Layouts.Length];
            for (int i = 0; i < Layouts.Length; i++)
                ids[i] = Layouts[i] != null ? (Layouts[i].Id ?? string.Empty) : string.Empty;
            return ids;
        }

        public static void Warm()
        {
            // Accessing Layouts forces the static constructor.
            int _ = Layouts != null ? Layouts.Length : 0;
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
                if (Layouts[i] != null && Layouts[i].Id == layoutId)
                    return Layouts[i];
            }
            return null;
        }

        /// <summary>
        /// Primary Phase 2 layout pick with anti-repeat visit tracking.
        /// Two-arg callers bind here (preferNonCombat / preferredZoneClass defaults).
        /// </summary>
        public static OpenCampLayout PickLayout(
            string seedId,
            string foeTheme,
            bool preferNonCombat = false,
            string preferredZoneClass = null)
        {
            return PickLayoutInternal(seedId, foeTheme, preferNonCombat, preferredZoneClass, DefaultPickSalt);
        }

        /// <summary>
        /// Legacy salt overload. No default on <paramref name="salt"/> so two-arg calls
        /// bind to the bool-overload primary API instead.
        /// </summary>
        public static OpenCampLayout PickLayout(string seedId, string foeTheme, int salt)
        {
            return PickLayoutInternal(seedId, foeTheme, false, null, salt);
        }

        /// <summary>
        /// Deterministic open-zone pick for Chronicle quest stages (shared 50-hour anti-repeat ring).
        /// Selection: theme+role → theme+class → role → lowest visit counts outside recent window.
        /// </summary>
        public static OpenWorldZoneDto PickZoneForQuestStage(
            string arcId,
            string stageId,
            string primaryThemeTag,
            string preferredRoleTag,
            bool preferNonCombat)
        {
            if (Layouts == null || Layouts.Length == 0 || ZoneDtos == null || ZoneDtos.Length == 0)
                return null;

            string saveSalt = string.Empty;
            try
            {
                if (ModernQuestStateStore.Instance != null
                    && ModernQuestStateStore.Instance.Data != null)
                    saveSalt = ModernQuestStateStore.Instance.Data.CharacterName ?? string.Empty;
            }
            catch { /* store mid-reload */ }

            string seedId = (arcId ?? string.Empty) + ":" + (stageId ?? string.Empty) + ":" + saveSalt;
            string roleTag = preferNonCombat
                ? RoleTagNoncombatSite
                : (preferredRoleTag ?? RoleTagFortifiedOutpost);

            List<int> candidates = BuildQuestStageCandidates(primaryThemeTag, roleTag, preferNonCombat);
            if (candidates.Count == 0)
            {
                for (int i = 0; i < Layouts.Length; i++)
                    candidates.Add(i);
            }

            Dictionary<string, int> visits = LoadVisitCounts();
            List<string> recent = LoadRecentRing();
            List<int> filtered = ExcludeRecent(candidates, recent, RecentExcludeWindow);
            if (filtered.Count > 0)
                candidates = filtered;

            int minVisits = int.MaxValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                OpenCampLayout layout = Layouts[candidates[i]];
                string id = layout != null ? layout.Id : string.Empty;
                int count = 0;
                if (!string.IsNullOrEmpty(id))
                    visits.TryGetValue(id, out count);
                if (count < minVisits)
                    minVisits = count;
            }

            List<int> lowest = new List<int>(candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
            {
                OpenCampLayout layout = Layouts[candidates[i]];
                string id = layout != null ? layout.Id : string.Empty;
                int count = 0;
                if (!string.IsNullOrEmpty(id))
                    visits.TryGetValue(id, out count);
                if (count == minVisits)
                    lowest.Add(candidates[i]);
            }

            if (lowest.Count == 0)
                lowest = candidates;

            int pick = HashPick(seedId, DefaultPickSalt) % lowest.Count;
            int idx = lowest[pick];
            if (idx < 0 || idx >= ZoneDtos.Length)
                return null;
            return ZoneDtos[idx];
        }

        static List<int> BuildQuestStageCandidates(
            string primaryThemeTag,
            string preferredRoleTag,
            bool preferNonCombat)
        {
            var candidates = new List<int>(Layouts.Length);

            // Priority 1: themeTags match AND preferredRoleTag (or noncombat_hybrid when preferNonCombat).
            CollectQuestCandidates(candidates, primaryThemeTag, preferredRoleTag, preferNonCombat, requireTheme: true, requireRole: true);
            if (candidates.Count > 0)
                return candidates;

            // Fallback 1: themeTags match with compatible zoneClass.
            CollectQuestCandidates(candidates, primaryThemeTag, preferredRoleTag, preferNonCombat, requireTheme: true, requireRole: false);
            if (candidates.Count > 0)
                return candidates;

            // Fallback 2: preferredRoleTag only.
            CollectQuestCandidates(candidates, primaryThemeTag, preferredRoleTag, preferNonCombat, requireTheme: false, requireRole: true);
            return candidates;
        }

        static void CollectQuestCandidates(
            List<int> dst,
            string primaryThemeTag,
            string preferredRoleTag,
            bool preferNonCombat,
            bool requireTheme,
            bool requireRole)
        {
            dst.Clear();
            for (int i = 0; i < Layouts.Length; i++)
            {
                OpenCampLayout layout = Layouts[i];
                if (layout == null)
                    continue;

                if (requireTheme && !ZoneHasThemeTag(layout, primaryThemeTag))
                    continue;

                if (requireRole)
                {
                    if (preferNonCombat)
                    {
                        if (layout.RoleTag != RoleTagNoncombatSite
                            && layout.ZoneClass != ZoneClassNoncombatHybrid)
                            continue;
                    }
                    else if (!string.IsNullOrEmpty(preferredRoleTag)
                        && layout.RoleTag != preferredRoleTag)
                    {
                        continue;
                    }
                }
                else if (requireTheme)
                {
                    // Theme match with compatible zoneClass for combat vs noncombat.
                    if (preferNonCombat)
                    {
                        if (layout.ZoneClass != ZoneClassNoncombatHybrid
                            && layout.RoleTag != RoleTagNoncombatSite)
                            continue;
                    }
                    else if (!IsPrimaryCombatZoneClass(layout.ZoneClass)
                        && layout.RoleTag != RoleTagTallLandmarkBoss)
                    {
                        // Allow tall landmarks even when zoneClass is fortified.
                        if (layout.ZoneClass == ZoneClassNoncombatHybrid)
                            continue;
                    }
                }

                dst.Add(i);
            }
        }

        public static bool ZoneHasThemeTag(OpenCampLayout layout, string themeTag)
        {
            if (layout == null || string.IsNullOrEmpty(themeTag) || layout.ThemeTags == null)
                return false;
            for (int i = 0; i < layout.ThemeTags.Length; i++)
            {
                if (string.Equals(layout.ThemeTags[i], themeTag, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public static OpenWorldZoneDto GetZoneDtoById(string zoneId)
        {
            if (string.IsNullOrEmpty(zoneId) || ZoneDtos == null)
                return null;
            for (int i = 0; i < ZoneDtos.Length; i++)
            {
                if (ZoneDtos[i] != null && ZoneDtos[i].id == zoneId)
                    return ZoneDtos[i];
            }
            return null;
        }

        static OpenCampLayout PickLayoutInternal(
            string seedId,
            string foeTheme,
            bool preferNonCombat,
            string preferredZoneClass,
            int salt)
        {
            if (Layouts == null || Layouts.Length == 0)
                return null;

            List<int> candidates = BuildCandidateIndices(foeTheme, preferNonCombat, preferredZoneClass);
            if (candidates.Count == 0)
            {
                for (int i = 0; i < Layouts.Length; i++)
                    candidates.Add(i);
            }

            Dictionary<string, int> visits = LoadVisitCounts();
            List<string> recent = LoadRecentRing();
            List<int> filtered = ExcludeRecent(candidates, recent, RecentExcludeWindow);
            if (filtered.Count > 0)
                candidates = filtered;

            int minVisits = int.MaxValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                OpenCampLayout layout = Layouts[candidates[i]];
                string id = layout != null ? layout.Id : string.Empty;
                int count = 0;
                if (!string.IsNullOrEmpty(id))
                    visits.TryGetValue(id, out count);
                if (count < minVisits)
                    minVisits = count;
            }

            List<int> lowest = new List<int>(candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
            {
                OpenCampLayout layout = Layouts[candidates[i]];
                string id = layout != null ? layout.Id : string.Empty;
                int count = 0;
                if (!string.IsNullOrEmpty(id))
                    visits.TryGetValue(id, out count);
                if (count == minVisits)
                    lowest.Add(candidates[i]);
            }

            if (lowest.Count == 0)
                lowest = candidates;

            int pick = HashPick(seedId, salt) % lowest.Count;
            return Layouts[lowest[pick]];
        }

        static List<int> BuildCandidateIndices(string foeTheme, bool preferNonCombat, string preferredZoneClass)
        {
            var candidates = new List<int>(Layouts.Length);

            if (preferNonCombat)
            {
                for (int i = 0; i < Layouts.Length; i++)
                {
                    if (Layouts[i] != null && Layouts[i].ZoneClass == ZoneClassNoncombatHybrid)
                        candidates.Add(i);
                }
                return candidates;
            }

            if (!string.IsNullOrEmpty(preferredZoneClass))
            {
                for (int i = 0; i < Layouts.Length; i++)
                {
                    if (Layouts[i] != null && Layouts[i].ZoneClass == preferredZoneClass)
                        candidates.Add(i);
                }
                return candidates;
            }

            string[] themes = ResolveThemePool(foeTheme);
            if (themes != null)
            {
                for (int t = 0; t < themes.Length; t++)
                {
                    List<int> idxs;
                    if (!ThemeIndexCache.TryGetValue(themes[t], out idxs) || idxs == null)
                        continue;
                    for (int j = 0; j < idxs.Count; j++)
                    {
                        int idx = idxs[j];
                        OpenCampLayout layout = Layouts[idx];
                        if (layout == null)
                            continue;
                        // Combat primary: fortified + temporary. Hybrid only via fallback.
                        if (IsPrimaryCombatZoneClass(layout.ZoneClass))
                            candidates.Add(idx);
                    }
                }

                // Theme match without class filter (allows hybrid when appropriate).
                if (candidates.Count == 0)
                {
                    for (int t = 0; t < themes.Length; t++)
                    {
                        List<int> idxs;
                        if (ThemeIndexCache.TryGetValue(themes[t], out idxs) && idxs != null)
                            candidates.AddRange(idxs);
                    }
                }
            }

            if (candidates.Count == 0)
            {
                for (int i = 0; i < Layouts.Length; i++)
                {
                    if (Layouts[i] != null && IsPrimaryCombatZoneClass(Layouts[i].ZoneClass))
                        candidates.Add(i);
                }
            }

            if (candidates.Count == 0)
            {
                for (int i = 0; i < Layouts.Length; i++)
                    candidates.Add(i);
            }

            return candidates;
        }

        static bool IsPrimaryCombatZoneClass(string zoneClass)
        {
            return zoneClass == ZoneClassFortifiedCompound
                || zoneClass == ZoneClassTemporaryCamp;
        }

        static List<int> ExcludeRecent(List<int> candidates, List<string> recent, int window)
        {
            if (candidates == null || candidates.Count == 0 || recent == null || recent.Count == 0)
                return candidates;

            var excluded = new HashSet<string>();
            int start = Mathf.Max(0, recent.Count - window);
            for (int i = start; i < recent.Count; i++)
            {
                if (!string.IsNullOrEmpty(recent[i]))
                    excluded.Add(recent[i]);
            }

            if (excluded.Count == 0)
                return candidates;

            var kept = new List<int>(candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
            {
                OpenCampLayout layout = Layouts[candidates[i]];
                string id = layout != null ? layout.Id : null;
                if (string.IsNullOrEmpty(id) || !excluded.Contains(id))
                    kept.Add(candidates[i]);
            }
            return kept;
        }

        public static void RecordZoneVisited(string layoutId)
        {
            if (string.IsNullOrEmpty(layoutId))
                return;

            Dictionary<string, int> visits = LoadVisitCounts();
            int count;
            visits.TryGetValue(layoutId, out count);
            visits[layoutId] = count + 1;
            SaveVisitCounts(visits);

            List<string> recent = LoadRecentRing();
            recent.Add(layoutId);
            while (recent.Count > RecentRingCap)
                recent.RemoveAt(0);
            SaveRecentRing(recent);
        }

        public static bool IsPhase2Layout(OpenCampLayout layout)
        {
            if (layout == null || string.IsNullOrEmpty(layout.ZoneClass))
                return false;
            return layout.ZoneClass == ZoneClassFortifiedCompound
                || layout.ZoneClass == ZoneClassTemporaryCamp
                || layout.ZoneClass == ZoneClassNoncombatHybrid;
        }

        /// <summary>
        /// Adapts a Phase 2 open-world zone into a QuestSetPieceLayout for catalog fallback.
        /// </summary>
        public static QuestSetPieceLayout TryAdaptAsSetPiece(string zoneId)
        {
            OpenCampLayout camp = GetById(zoneId);
            if (camp == null || !IsPhase2Layout(camp))
                return null;
            return AdaptAsSetPiece(camp);
        }

        public static QuestSetPieceLayout AdaptAsSetPiece(OpenCampLayout camp)
        {
            if (camp == null)
                return null;

            bool hasCommander = false;
            Vector2 bossPos = Vector2.zero;
            if (camp.Enemies != null)
            {
                for (int i = 0; i < camp.Enemies.Length; i++)
                {
                    if (camp.Enemies[i].Role == EnemyRole.Commander)
                    {
                        hasCommander = true;
                        bossPos = new Vector2(camp.Enemies[i].LocalX, camp.Enemies[i].LocalZ);
                        break;
                    }
                }
            }

            bool hasEnemies = camp.Enemies != null && camp.Enemies.Length > 0;
            QuestSetPieceKind kind = (hasEnemies || hasCommander)
                ? QuestSetPieceKind.StrongholdBoss
                : QuestSetPieceKind.SocialInvestigation;

            int structCount = camp.Structures != null ? camp.Structures.Length : 0;
            int propCount = camp.Props != null ? camp.Props.Length : 0;
            var structures = new QuestSetPiecePlacement[structCount + propCount];
            int w = 0;
            if (camp.Structures != null)
            {
                for (int i = 0; i < camp.Structures.Length; i++)
                    structures[w++] = ToSetPiecePlacement(camp.Structures[i]);
            }
            if (camp.Props != null)
            {
                for (int i = 0; i < camp.Props.Length; i++)
                    structures[w++] = ToSetPiecePlacement(camp.Props[i]);
            }

            CampPlacement[] chestSrc = camp.Chests ?? camp.Loot;
            QuestSetPiecePlacement[] loot = Array.Empty<QuestSetPiecePlacement>();
            if (chestSrc != null && chestSrc.Length > 0)
            {
                loot = new QuestSetPiecePlacement[chestSrc.Length];
                for (int i = 0; i < chestSrc.Length; i++)
                    loot[i] = ToSetPiecePlacement(chestSrc[i]);
            }

            QuestSetPieceEnemyPost[] enemies = Array.Empty<QuestSetPieceEnemyPost>();
            if (camp.Enemies != null && camp.Enemies.Length > 0)
            {
                enemies = new QuestSetPieceEnemyPost[camp.Enemies.Length];
                for (int i = 0; i < camp.Enemies.Length; i++)
                {
                    CampEnemySlot slot = camp.Enemies[i];
                    enemies[i] = new QuestSetPieceEnemyPost(
                        slot.Role.ToString(),
                        slot.LocalX,
                        slot.LocalZ,
                        slot.Waypoints);
                }
            }

            return new QuestSetPieceLayout
            {
                Id = camp.Id,
                Kind = kind,
                DisplayName = camp.DisplayName,
                Theme = camp.Theme,
                HalfX = camp.Radius,
                HalfZ = camp.Radius,
                Fires = new[] { camp.FireLocalXZ },
                Structures = structures,
                Npcs = Array.Empty<QuestSetPieceNpcPost>(),
                Activities = Array.Empty<QuestSetPieceActivityPost>(),
                Loot = loot,
                Enemies = enemies,
                HasBoss = hasCommander,
                DefaultBossLabel = hasCommander ? "Commander" : null,
                BossPos = bossPos,
            };
        }

        static QuestSetPiecePlacement ToSetPiecePlacement(CampPlacement p)
        {
            return new QuestSetPiecePlacement(
                (int)p.ModelId,
                p.LocalX,
                p.LocalZ,
                p.RotYDegrees,
                p.GroundOffsetY);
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
            if (string.IsNullOrEmpty(role))
                return EnemyRole.FireGuard;
            string r = role.Trim().ToLowerInvariant();
            if (r == "lookout")
                return EnemyRole.Lookout;
            if (r == "patrol")
                return EnemyRole.Patrol;
            if (r == "commander")
                return EnemyRole.Commander;
            return EnemyRole.FireGuard;
        }

        static Dictionary<string, int> LoadVisitCounts()
        {
            var map = new Dictionary<string, int>();
            string raw = PlayerPrefs.GetString(VisitCountsKey, string.Empty);
            if (string.IsNullOrEmpty(raw))
                return map;

            // v3 CSV uses commas; accept legacy '|' separators for migration.
            char sep = raw.IndexOf('|') >= 0 ? '|' : ',';
            string[] entries = raw.Split(sep);
            for (int i = 0; i < entries.Length; i++)
            {
                if (string.IsNullOrEmpty(entries[i]))
                    continue;
                int colon = entries[i].IndexOf(':');
                if (colon <= 0 || colon >= entries[i].Length - 1)
                    continue;
                string id = entries[i].Substring(0, colon).Trim();
                int count;
                if (int.TryParse(entries[i].Substring(colon + 1).Trim(), out count) && count > 0)
                    map[id] = count;
            }
            return map;
        }

        static void SaveVisitCounts(Dictionary<string, int> map)
        {
            if (map == null || map.Count == 0)
            {
                PlayerPrefs.SetString(VisitCountsKey, string.Empty);
                return;
            }

            var parts = new List<string>(map.Count);
            foreach (KeyValuePair<string, int> kv in map)
            {
                if (!string.IsNullOrEmpty(kv.Key) && kv.Value > 0)
                    parts.Add(kv.Key + ":" + kv.Value);
            }
            PlayerPrefs.SetString(VisitCountsKey, string.Join(",", parts.ToArray()));
        }

        static List<string> LoadRecentRing()
        {
            var ring = new List<string>(RecentRingCap);
            string raw = PlayerPrefs.GetString(RecentRingKey, string.Empty);
            if (string.IsNullOrEmpty(raw))
                return ring;

            string[] parts = raw.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                if (!string.IsNullOrEmpty(parts[i]))
                    ring.Add(parts[i]);
            }
            return ring;
        }

        static void SaveRecentRing(List<string> ring)
        {
            if (ring == null || ring.Count == 0)
            {
                PlayerPrefs.SetString(RecentRingKey, string.Empty);
                return;
            }
            PlayerPrefs.SetString(RecentRingKey, string.Join(",", ring.ToArray()));
        }
    }
}
