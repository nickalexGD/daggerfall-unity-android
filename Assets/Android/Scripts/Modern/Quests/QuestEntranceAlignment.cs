// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Text;
using DaggerfallConnect;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Spoiler-light helpers that map Living Iliac Bay quest phrasing, unique-blade
    /// dungeon sites, location names, and vanilla <see cref="DFRegion.DungeonTypes"/>
    /// onto <see cref="TownRegionalDressing.EntranceArchetype"/> so exterior entrances
    /// always match the narrative theme the player was sent to.
    /// </summary>
    public static class QuestEntranceAlignment
    {
        public enum EntranceTheme
        {
            None = 0,
            Fortress,
            Cave,
            Mine,
            Crypt,
            Barrow,
            ForestShrine,
            Arcane,
            Ruin,
        }

        /// <summary>
        /// Infer a dungeon theme from free-form quest / location text (titles, pins, bodies).
        /// More specific keywords win over broad ones (mine before cave, barrow before crypt, etc.).
        /// </summary>
        public static EntranceTheme InferThemeFromText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return EntranceTheme.None;

            string t = text.ToLowerInvariant();

            // Specific first
            if (ContainsAny(t, "mine", "shaft", "quarry", "ore tunnel", "bandit tunnel", "smuggler shaft"))
                return EntranceTheme.Mine;
            if (ContainsAny(t, "barrow", "cairn", "burial mound", "hilltop mound", "forgotten king", "phylactery", "hollow crown"))
                return EntranceTheme.Barrow;
            if (ContainsAny(t, "grove", "glade", "forest shrine", "woodland", "coven", "witch", "druid", "sacred wood", "shrine"))
                return EntranceTheme.ForestShrine;
            if (ContainsAny(t, "laboratory", "wizard", "mage tower", "arcane", "necromancer", "daedr", "cultist",
                "ritual sanctum", "sanctum", "memory-core", "memory core", "star-vault", "seed-chamber",
                "brass nest", "dwemer", "kagren", "observatory"))
                return EntranceTheme.Arcane;
            if (ContainsAny(t, "crypt", "tomb", "catacomb", "mausoleum", "graveyard", "cemetery",
                "desecrated temple", "grave ", "chapel", "oracle"))
                return EntranceTheme.Crypt;
            if (ContainsAny(t, "fort", "keep", "castle", "stronghold", "garrison", "prison", "outpost",
                "gatehouse", "privateer's hold", "vault", "herald"))
                return EntranceTheme.Fortress;
            if (ContainsAny(t, "cave", "cavern", "grotto", "den", "lair", "dragon", "volcanic",
                "bolt-hole", "deeps", "nest", "sea-cave", "frost-wyrm", "wyrm"))
                return EntranceTheme.Cave;
            if (ContainsAny(t, "ruin", "ruined", "citadel", "labyrinth", "sunken observatory", "crumbled", "sunken"))
                return EntranceTheme.Ruin;
            if (ContainsAny(t, "tower", "lab ", "mage", "cult", "ritual", "court's", "midnight summons"))
                return EntranceTheme.Arcane;
            if (ContainsAny(t, "temple"))
                return EntranceTheme.Crypt;
            if (ContainsAny(t, "wood", "forest"))
                return EntranceTheme.ForestShrine;

            // Generic "dungeon" / "delve" words intentionally return None so any site satisfies.
            return EntranceTheme.None;
        }

        public static TownRegionalDressing.EntranceArchetype ThemeToArchetype(EntranceTheme theme)
        {
            switch (theme)
            {
                case EntranceTheme.Fortress: return TownRegionalDressing.EntranceArchetype.FortressGatehouse;
                case EntranceTheme.Cave: return TownRegionalDressing.EntranceArchetype.RockyCaveMouth;
                case EntranceTheme.Mine: return TownRegionalDressing.EntranceArchetype.TimberMineShaft;
                case EntranceTheme.Crypt: return TownRegionalDressing.EntranceArchetype.CryptSanctum;
                case EntranceTheme.Barrow: return TownRegionalDressing.EntranceArchetype.SunkenBarrowMound;
                case EntranceTheme.ForestShrine: return TownRegionalDressing.EntranceArchetype.AncientForestShrine;
                case EntranceTheme.Arcane: return TownRegionalDressing.EntranceArchetype.ArcaneSanctum;
                case EntranceTheme.Ruin: return TownRegionalDressing.EntranceArchetype.RuinedBastion;
                default: return TownRegionalDressing.EntranceArchetype.RockyCaveMouth;
            }
        }

        /// <summary>
        /// Vanilla dungeon types that satisfy a narrative theme. Empty = any dungeon OK.
        /// </summary>
        public static DFRegion.DungeonTypes[] PreferredDungeonTypesForTheme(EntranceTheme theme)
        {
            switch (theme)
            {
                case EntranceTheme.Fortress:
                    return new[]
                    {
                        DFRegion.DungeonTypes.HumanStronghold,
                        DFRegion.DungeonTypes.OrcStronghold,
                        DFRegion.DungeonTypes.Prison,
                        DFRegion.DungeonTypes.RuinedCastle,
                    };
                case EntranceTheme.Cave:
                    return new[]
                    {
                        DFRegion.DungeonTypes.NaturalCave,
                        DFRegion.DungeonTypes.DragonsDen,
                        DFRegion.DungeonTypes.GiantStronghold,
                        DFRegion.DungeonTypes.HarpyNest,
                        DFRegion.DungeonTypes.SpiderNest,
                        DFRegion.DungeonTypes.ScorpionNest,
                        DFRegion.DungeonTypes.VolcanicCaves,
                    };
                case EntranceTheme.Mine:
                    return new[] { DFRegion.DungeonTypes.Mine };
                case EntranceTheme.Crypt:
                    return new[]
                    {
                        DFRegion.DungeonTypes.Crypt,
                        DFRegion.DungeonTypes.Cemetery,
                        DFRegion.DungeonTypes.DesecratedTemple,
                        DFRegion.DungeonTypes.VampireHaunt,
                    };
                case EntranceTheme.Barrow:
                    return new[]
                    {
                        DFRegion.DungeonTypes.BarbarianStronghold,
                        DFRegion.DungeonTypes.Crypt,
                        DFRegion.DungeonTypes.Cemetery,
                    };
                case EntranceTheme.ForestShrine:
                    return new[]
                    {
                        DFRegion.DungeonTypes.Coven,
                        DFRegion.DungeonTypes.NaturalCave,
                        DFRegion.DungeonTypes.RuinedCastle,
                    };
                case EntranceTheme.Arcane:
                    return new[]
                    {
                        DFRegion.DungeonTypes.Laboratory,
                        DFRegion.DungeonTypes.VampireHaunt,
                        DFRegion.DungeonTypes.DesecratedTemple,
                    };
                case EntranceTheme.Ruin:
                    return new[]
                    {
                        DFRegion.DungeonTypes.RuinedCastle,
                        DFRegion.DungeonTypes.HumanStronghold,
                        DFRegion.DungeonTypes.OrcStronghold,
                    };
                default:
                    return new DFRegion.DungeonTypes[0];
            }
        }

        public static string ThemeObjectiveLabel(EntranceTheme theme)
        {
            switch (theme)
            {
                case EntranceTheme.Fortress: return "Enter a fort / stronghold";
                case EntranceTheme.Cave: return "Enter a cave / lair";
                case EntranceTheme.Mine: return "Enter a mine / shaft";
                case EntranceTheme.Crypt: return "Enter a crypt / tomb";
                case EntranceTheme.Barrow: return "Enter a barrow / cairn";
                case EntranceTheme.ForestShrine: return "Enter a woodland shrine / coven";
                case EntranceTheme.Arcane: return "Enter an arcane sanctum / laboratory";
                case EntranceTheme.Ruin: return "Enter a ruin / citadel";
                default: return "Enter a dungeon";
            }
        }

        /// <summary>
        /// Theme inferred from an active stage's title, pin, and body.
        /// </summary>
        public static EntranceTheme InferThemeFromStage(ModernQuestStage stage)
        {
            var sb = new StringBuilder(256);
            if (!string.IsNullOrEmpty(stage.Title)) sb.Append(stage.Title).Append(' ');
            if (!string.IsNullOrEmpty(stage.PinText)) sb.Append(stage.PinText).Append(' ');
            if (!string.IsNullOrEmpty(stage.Body)) sb.Append(stage.Body);
            return InferThemeFromText(sb.ToString());
        }

        /// <summary>
        /// Theme from active Living Iliac Bay arcs that currently require a dungeon delve.
        /// Returns None when no dungeon-gated stage is active.
        /// </summary>
        public static EntranceTheme GetActiveQuestDungeonTheme()
        {
            if (ModernQuestStateStore.Instance == null || ModernQuestStateStore.Instance.Data == null)
                return EntranceTheme.None;

            var arcs = ModernQuestStateStore.Instance.Data.Arcs;
            if (arcs == null)
                return EntranceTheme.None;

            EntranceTheme best = EntranceTheme.None;
            for (int i = 0; i < arcs.Count; i++)
            {
                ModernQuestArcState state = arcs[i];
                if (state == null || state.Completed)
                    continue;
                if (string.IsNullOrEmpty(state.StageId) || state.StageId == "locked" || state.StageId == "done")
                    continue;
                ModernQuestArc def;
                if (!ModernQuestCatalog.TryGetArc(state.ArcId, out def))
                    continue;
                ModernQuestStage stage;
                if (!ModernQuestCatalog.TryGetStage(def, state.StageId, out stage))
                    continue;
                if (!stage.RequiresDungeon && !stage.IsDungeonHint)
                    continue;

                EntranceTheme theme = InferThemeFromStage(stage);
                if (theme == EntranceTheme.None)
                {
                    // Fall back to whole-arc title + hook toast for thin stage text.
                    theme = InferThemeFromText(def.Title + " " + def.HookToast);
                }
                if (theme != EntranceTheme.None)
                    best = theme; // last active dungeon stage wins (player's current focus)
            }

            // Active tavern contracts with dungeon-flavored objectives.
            var contracts = ModernQuestStateStore.Instance.GetActiveContracts();
            if (contracts != null)
            {
                for (int c = 0; c < contracts.Count; c++)
                {
                    ModernContractState contract = contracts[c];
                    if (contract == null || !contract.Active || contract.Completed)
                        continue;
                    EntranceTheme theme = InferThemeFromText(
                        (contract.Title ?? string.Empty) + " " +
                        (contract.Body ?? string.Empty) + " " +
                        (contract.ObjectiveHint ?? string.Empty));
                    if (theme != EntranceTheme.None)
                        best = theme;
                }
            }

            return best;
        }

        /// <summary>
        /// True when the player's current dungeon matches the stage's inferred preferred types
        /// (or the stage has no preferred filter).
        /// </summary>
        public static bool LocationMatchesStageTheme(DFLocation location, ModernQuestStage stage)
        {
            EntranceTheme theme = InferThemeFromStage(stage);
            if (theme == EntranceTheme.None)
                return true;
            return LocationMatchesQuestTheme(location, theme);
        }

        public static bool LocationMatchesQuestTheme(DFLocation location, EntranceTheme theme)
        {
            if (theme == EntranceTheme.None)
                return true;

            // Name keywords always allow a match (e.g. "Lysandus' Tomb" for crypt quests).
            EntranceTheme nameTheme = InferThemeFromText(location.Name);
            if (nameTheme == theme)
                return true;

            DFRegion.DungeonTypes[] preferred = PreferredDungeonTypesForTheme(theme);
            if (preferred == null || preferred.Length == 0)
                return true;

            DFRegion.DungeonTypes dungType = location.MapTableData.DungeonType;
            for (int i = 0; i < preferred.Length; i++)
            {
                if (preferred[i] == dungType)
                    return true;
            }

            // Keep / graveyard / coven location shells.
            DFRegion.LocationTypes locType = location.MapTableData.LocationType;
            if (theme == EntranceTheme.Fortress && locType == DFRegion.LocationTypes.DungeonKeep)
                return true;
            if (theme == EntranceTheme.Crypt && locType == DFRegion.LocationTypes.Graveyard)
                return true;
            if (theme == EntranceTheme.ForestShrine && locType == DFRegion.LocationTypes.Coven)
                return true;
            if (theme == EntranceTheme.Ruin &&
                (locType == DFRegion.LocationTypes.DungeonRuin || locType == DFRegion.LocationTypes.DungeonLabyrinth))
                return true;

            return false;
        }

        /// <summary>
        /// Unique-blade fixed sites → forced entrance theme (by location name substring).
        /// </summary>
        public static bool TryGetUniqueDungeonTheme(string locationName, out EntranceTheme theme)
        {
            theme = EntranceTheme.None;
            if (string.IsNullOrEmpty(locationName))
                return false;

            string n = locationName.ToLowerInvariant();
            if (n.Contains("privateer"))
            {
                theme = EntranceTheme.Fortress;
                return true;
            }
            if (n.Contains("direnni"))
            {
                theme = EntranceTheme.Arcane;
                return true;
            }
            if (n.Contains("llugwych"))
            {
                theme = EntranceTheme.Fortress;
                return true;
            }
            if (n.Contains("shedungent"))
            {
                theme = EntranceTheme.Arcane;
                return true;
            }
            if (n.Contains("lysandus"))
            {
                theme = EntranceTheme.Crypt;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Priority resolver used by TownRegionalDressing:
        /// 1) unique / named quest dungeons
        /// 2) active quest theme when this location matches that theme
        /// 3) location name keywords
        /// 4) location type shell
        /// 5) vanilla dungeon type (+ light climate nuance)
        /// </summary>
        public static TownRegionalDressing.EntranceArchetype ResolveEntranceArchetype(DFLocation location)
        {
            // Showcase override cycles all 8 styles live on Privateer's Hold.
            if (TownRegionalDressing.ShowcaseArchetypeOverride.HasValue)
                return TownRegionalDressing.ShowcaseArchetypeOverride.Value;

            EntranceTheme uniqueTheme;
            if (TryGetUniqueDungeonTheme(location.Name, out uniqueTheme))
                return ThemeToArchetype(uniqueTheme);

            // Active quest: only force archetype when this site actually matches the quest theme.
            EntranceTheme questTheme = GetActiveQuestDungeonTheme();
            if (questTheme != EntranceTheme.None && LocationMatchesQuestTheme(location, questTheme))
                return ThemeToArchetype(questTheme);

            // Location name keywords (Privateer's Hold already handled above).
            EntranceTheme fromName = InferThemeFromText(location.Name);
            if (fromName != EntranceTheme.None)
                return ThemeToArchetype(fromName);

            DFRegion.LocationTypes shell = location.MapTableData.LocationType;
            if (shell == DFRegion.LocationTypes.DungeonKeep)
                return TownRegionalDressing.EntranceArchetype.FortressGatehouse;
            if (shell == DFRegion.LocationTypes.Graveyard)
                return TownRegionalDressing.EntranceArchetype.CryptSanctum;
            if (shell == DFRegion.LocationTypes.Coven)
                return TownRegionalDressing.EntranceArchetype.AncientForestShrine;
            if (shell == DFRegion.LocationTypes.DungeonRuin || shell == DFRegion.LocationTypes.DungeonLabyrinth)
                return TownRegionalDressing.EntranceArchetype.RuinedBastion;

            ClimateNatureSets nature = ClimateNatureSets.TemperateWoodland;
            try
            {
                nature = ClimateSwaps.FromAPITextureSet(location.Climate.NatureSet);
            }
            catch (System.Exception)
            {
                nature = ClimateNatureSets.TemperateWoodland;
            }
            bool woodland = nature == ClimateNatureSets.TemperateWoodland
                || nature == ClimateNatureSets.HauntedWoodlands
                || nature == ClimateNatureSets.WoodlandHills;
            bool mountain = nature == ClimateNatureSets.Mountains || nature == ClimateNatureSets.WoodlandHills;

            switch (location.MapTableData.DungeonType)
            {
                case DFRegion.DungeonTypes.HumanStronghold:
                case DFRegion.DungeonTypes.OrcStronghold:
                case DFRegion.DungeonTypes.Prison:
                    return TownRegionalDressing.EntranceArchetype.FortressGatehouse;

                case DFRegion.DungeonTypes.NaturalCave:
                case DFRegion.DungeonTypes.DragonsDen:
                case DFRegion.DungeonTypes.GiantStronghold:
                case DFRegion.DungeonTypes.HarpyNest:
                case DFRegion.DungeonTypes.SpiderNest:
                case DFRegion.DungeonTypes.ScorpionNest:
                case DFRegion.DungeonTypes.VolcanicCaves:
                    // Woodland caves can read as forest shrines when climate fits.
                    if (woodland && location.MapTableData.DungeonType == DFRegion.DungeonTypes.NaturalCave)
                        return TownRegionalDressing.EntranceArchetype.AncientForestShrine;
                    return TownRegionalDressing.EntranceArchetype.RockyCaveMouth;

                case DFRegion.DungeonTypes.Mine:
                    return TownRegionalDressing.EntranceArchetype.TimberMineShaft;

                case DFRegion.DungeonTypes.Crypt:
                case DFRegion.DungeonTypes.Cemetery:
                case DFRegion.DungeonTypes.DesecratedTemple:
                case DFRegion.DungeonTypes.VampireHaunt:
                    return TownRegionalDressing.EntranceArchetype.CryptSanctum;

                case DFRegion.DungeonTypes.BarbarianStronghold:
                    return mountain
                        ? TownRegionalDressing.EntranceArchetype.RockyCaveMouth
                        : TownRegionalDressing.EntranceArchetype.SunkenBarrowMound;

                case DFRegion.DungeonTypes.Coven:
                    return TownRegionalDressing.EntranceArchetype.AncientForestShrine;

                case DFRegion.DungeonTypes.Laboratory:
                    return TownRegionalDressing.EntranceArchetype.ArcaneSanctum;

                case DFRegion.DungeonTypes.RuinedCastle:
                    return woodland
                        ? TownRegionalDressing.EntranceArchetype.AncientForestShrine
                        : TownRegionalDressing.EntranceArchetype.RuinedBastion;

                default:
                    // Prison already handled; NoDungeon / unknown — stable mapId pick across 8 styles.
                    int mapId = location.MapTableData.MapId;
                    return (TownRegionalDressing.EntranceArchetype)(System.Math.Abs(mapId) % 8);
            }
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
    }
}
