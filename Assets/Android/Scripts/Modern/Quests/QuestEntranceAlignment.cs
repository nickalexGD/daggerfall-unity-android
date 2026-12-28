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
        /// More specific keywords win over broad ones (mine before cave, crypt before shrine, etc.).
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
            // Crypt / tomb words before shrine / sanctum so "crypt shrine" and tomb-temples stay Crypt.
            if (ContainsAny(t, "crypt", "tomb", "catacomb", "mausoleum", "graveyard", "cemetery",
                "desecrated temple", "grave", "chapel", "oracle"))
                return EntranceTheme.Crypt;
            if (ContainsAny(t, "grove", "glade", "forest shrine", "woodland", "coven", "witch", "druid", "sacred wood", "shrine"))
                return EntranceTheme.ForestShrine;
            if (ContainsAny(t, "laboratory", "wizard", "mage tower", "arcane", "necromancer", "daedr", "cultist",
                "ritual sanctum", "sanctum", "memory-core", "memory core", "star-vault", "seed-chamber",
                "brass nest", "dwemer", "kagren", "observatory"))
                return EntranceTheme.Arcane;
            // "vault" alone is not Fortress — only when paired with fort/keep/citadel/stronghold words.
            if (ContainsAny(t, "fort", "keep", "castle", "stronghold", "garrison", "prison", "outpost",
                "gatehouse", "privateer's hold", "herald"))
                return EntranceTheme.Fortress;
            if (ContainsAny(t, "vault") && ContainsAny(t, "fort", "keep", "citadel", "stronghold"))
                return EntranceTheme.Fortress;
            // Human-foe / urban crime contracts → Fortress / human-stronghold dungeon types
            // (not spider nests / natural caves).
            if (ContainsAny(t,
                "thief", "thieves", "robber", "robbery", "armorer", "cellar",
                "bandit", "brigand", "highwayman", "smuggler", "raider", "outlaw",
                "mercenary", "cutthroat", "poacher", "deserter", "blades", "rival",
                "caravan", "stolen", "ledger", "vault", "guild"))
                return EntranceTheme.Fortress;
            if (ContainsAny(t, "cave", "cavern", "grotto", "den", "lair", "dragon", "volcanic",
                "bolt-hole", "deeps", "nest", "sea-cave", "frost-wyrm", "wyrm"))
                return EntranceTheme.Cave;
            if (ContainsAny(t, "ruin", "ruined", "citadel", "labyrinth", "sunken observatory", "crumbled", "sunken"))
                return EntranceTheme.Ruin;
            if (ContainsAny(t, "tower", "lab", "mage", "cult", "ritual", "court's", "midnight summons"))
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
        /// Forest shrine no longer claims RuinedCastle; barrow no longer claims plain Crypt/Cemetery
        /// (those still match via location-name keywords in <see cref="LocationMatchesQuestTheme"/>).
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
                    // Barbarian strongholds only — plain crypts match via location name (barrow/cairn/…).
                    return new[]
                    {
                        DFRegion.DungeonTypes.BarbarianStronghold,
                    };
                case EntranceTheme.ForestShrine:
                    // Coven / woodland caves only — ruined castles stay RuinedBastion unless named.
                    return new[]
                    {
                        DFRegion.DungeonTypes.Coven,
                        DFRegion.DungeonTypes.NaturalCave,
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
                case EntranceTheme.Fortress: return "a fort or stronghold beyond town may repay a careful delve";
                case EntranceTheme.Cave: return "a cave or lair on the outskirts may repay a careful delve";
                case EntranceTheme.Mine: return "an old mine or shaft may repay a careful delve";
                case EntranceTheme.Crypt: return "a crypt or tomb beyond the town's edge may repay a careful delve";
                case EntranceTheme.Barrow: return "a barrow or cairn on the hills may repay a careful delve";
                case EntranceTheme.ForestShrine: return "a woodland shrine or coven site may repay a careful delve";
                case EntranceTheme.Arcane: return "an arcane sanctum or laboratory may repay a careful delve";
                case EntranceTheme.Ruin: return "a ruin or fallen citadel may repay a careful delve";
                default: return "a site beyond the town's edge may repay a careful delve";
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
        /// Returns None when no dungeon-gated stage is active. Prefer main arcs over side
        /// contracts; when a location is supplied, prefer quests tied to that site.
        /// </summary>
        public static EntranceTheme GetActiveQuestDungeonTheme()
        {
            return GetActiveQuestDungeonTheme(default(DFLocation), considerLocation: false);
        }

        /// <summary>
        /// Prefer a quest specifically tied to <paramref name="location"/> (name mentioned in
        /// quest text, or theme compatible with the site). Main arcs beat side contracts so a
        /// late tavern contract cannot overwrite every matching dungeon.
        /// </summary>
        public static EntranceTheme GetActiveQuestDungeonTheme(DFLocation location)
        {
            return GetActiveQuestDungeonTheme(location, considerLocation: true);
        }

        static EntranceTheme GetActiveQuestDungeonTheme(DFLocation location, bool considerLocation)
        {
            if (ModernQuestStateStore.Instance == null || ModernQuestStateStore.Instance.Data == null)
                return EntranceTheme.None;

            var arcs = ModernQuestStateStore.Instance.Data.Arcs;
            EntranceTheme bestArc = EntranceTheme.None;
            int bestArcScore = -1;

            if (arcs != null)
            {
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

                    string questText = BuildStageQuestText(stage, def);
                    EntranceTheme theme = InferThemeFromStage(stage);
                    if (theme == EntranceTheme.None)
                        theme = InferThemeFromText(def.Title + " " + def.HookToast);
                    if (theme == EntranceTheme.None)
                        continue;

                    int score = ScoreQuestTheme(theme, questText, location, considerLocation, isMainArc: true, def.Tier);
                    if (score > bestArcScore)
                    {
                        bestArcScore = score;
                        bestArc = theme;
                    }
                }
            }

            EntranceTheme bestContract = EntranceTheme.None;
            int bestContractScore = -1;
            var contracts = ModernQuestStateStore.Instance.GetActiveContracts();
            if (contracts != null)
            {
                for (int c = 0; c < contracts.Count; c++)
                {
                    ModernContractState contract = contracts[c];
                    if (contract == null || !contract.Active || contract.Completed)
                        continue;
                    string questText =
                        (contract.Title ?? string.Empty) + " " +
                        (contract.Body ?? string.Empty) + " " +
                        (contract.ObjectiveHint ?? string.Empty);
                    EntranceTheme theme = InferThemeFromText(questText);
                    if (theme == EntranceTheme.None)
                        continue;

                    int score = ScoreQuestTheme(theme, questText, location, considerLocation, isMainArc: false, ModernQuestTier.Small);
                    if (score > bestContractScore)
                    {
                        bestContractScore = score;
                        bestContract = theme;
                    }
                }
            }

            // Main arcs always beat side contracts when both have a usable score.
            if (bestArcScore >= 0 && (bestArcScore >= bestContractScore || bestContractScore < 0))
                return bestArc;
            if (bestContractScore >= 0)
                return bestContract;
            return EntranceTheme.None;
        }

        static string BuildStageQuestText(ModernQuestStage stage, ModernQuestArc def)
        {
            var sb = new StringBuilder(256);
            if (!string.IsNullOrEmpty(def.Title)) sb.Append(def.Title).Append(' ');
            if (!string.IsNullOrEmpty(def.HookToast)) sb.Append(def.HookToast).Append(' ');
            if (!string.IsNullOrEmpty(stage.Title)) sb.Append(stage.Title).Append(' ');
            if (!string.IsNullOrEmpty(stage.PinText)) sb.Append(stage.PinText).Append(' ');
            if (!string.IsNullOrEmpty(stage.Body)) sb.Append(stage.Body);
            return sb.ToString();
        }

        /// <summary>
        /// Higher is better. Location-tied and main-arc quests outrank generic / contract ones.
        /// When <paramref name="considerLocation"/> is set, incompatible themes score −1 (skipped).
        /// </summary>
        static int ScoreQuestTheme(
            EntranceTheme theme,
            string questText,
            DFLocation location,
            bool considerLocation,
            bool isMainArc,
            ModernQuestTier tier)
        {
            if (theme == EntranceTheme.None)
                return -1;

            int score = isMainArc ? 100 : 10;
            // Epic > Medium > Small among main arcs.
            if (isMainArc)
                score += (2 - (int)tier) * 10;

            if (considerLocation)
            {
                if (!location.Loaded)
                    return score;

                if (!LocationMatchesQuestTheme(location, theme))
                    return -1;

                // Strong boost when the quest text names this dungeon.
                string locName = location.Name;
                if (!string.IsNullOrEmpty(locName) && !string.IsNullOrEmpty(questText))
                {
                    string q = questText.ToLowerInvariant();
                    string n = locName.ToLowerInvariant();
                    if (q.Contains(n))
                        score += 200;
                    else
                    {
                        // Also match significant tokens from the location name (skip tiny words).
                        string[] parts = n.Split(' ', '-', '\'');
                        for (int i = 0; i < parts.Length; i++)
                        {
                            if (parts[i] != null && parts[i].Length >= 4 && ContainsAny(q, parts[i]))
                            {
                                score += 80;
                                break;
                            }
                        }
                    }
                }

                // Compatible site that the player was sent to for this theme.
                score += 40;
            }

            return score;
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

            // Name keywords always allow a match (e.g. "Lysandus' Tomb" for crypt quests,
            // or a crypt named "… Barrow" for barrow quests).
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

            // Active quest: prefer a quest tied to this dungeon (or main arc over contracts).
            EntranceTheme questTheme = GetActiveQuestDungeonTheme(location);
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
                    // Always ruined bastion — woodland climate no longer forces a forest shrine.
                    return TownRegionalDressing.EntranceArchetype.RuinedBastion;

                default:
                    // NoDungeon / unknown — type-appropriate default, not an arbitrary mapId % 8 pick.
                    if (shell == DFRegion.LocationTypes.DungeonRuin
                        || shell == DFRegion.LocationTypes.DungeonLabyrinth
                        || shell == DFRegion.LocationTypes.DungeonKeep)
                        return TownRegionalDressing.EntranceArchetype.RuinedBastion;
                    return TownRegionalDressing.EntranceArchetype.RockyCaveMouth;
            }
        }

        /// <summary>
        /// Whole-word (or whole multi-word phrase) match so "hidden"/"wooden" do not match "den"
        /// and "determine" does not match "mine".
        /// </summary>
        static bool ContainsAny(string haystack, params string[] needles)
        {
            if (string.IsNullOrEmpty(haystack) || needles == null)
                return false;
            for (int i = 0; i < needles.Length; i++)
            {
                if (!string.IsNullOrEmpty(needles[i]) && ContainsWholeWord(haystack, needles[i]))
                    return true;
            }
            return false;
        }

        static bool ContainsWholeWord(string haystack, string needle)
        {
            int start = 0;
            while (true)
            {
                int idx = haystack.IndexOf(needle, start, System.StringComparison.Ordinal);
                if (idx < 0)
                    return false;

                bool leftOk = idx == 0 || !IsWordChar(haystack[idx - 1]);
                int end = idx + needle.Length;
                bool rightOk = end >= haystack.Length || !IsWordChar(haystack[end]);
                if (leftOk && rightOk)
                    return true;

                start = idx + 1;
            }
        }

        static bool IsWordChar(char c)
        {
            return char.IsLetterOrDigit(c) || c == '\'';
        }
    }
}
