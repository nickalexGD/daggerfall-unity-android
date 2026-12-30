// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.Text.RegularExpressions;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Lore-matched Tier II-V title prefixes, body addenda, and enemy noun rewrites.
    /// Creative copy is FINAL and authored by Grok Bot - plain ASCII only.
    /// </summary>
    public static class ContractTierCopyRewriter
    {
        /// <summary>
        /// Apply tier title prefix, body addendum, and enemy descriptor rewrites in-place.
        /// Tier 1 leaves copy unchanged except optional foe-count sync in the objective pattern.
        /// </summary>
        public static void Apply(ModernContractState contract, string canonicalTheme)
        {
            if (contract == null)
                return;

            int tier = DynamicQuestDirector.GetEffectiveThreatTier(contract);
            string theme = NormalizeTheme(canonicalTheme ?? contract.TargetFoeTheme);

            if (tier <= ContractThreatTier.Common)
            {
                SyncObjectiveFoeCount(contract);
                return;
            }

            // Title prefix (never stack twice).
            string prefix = ResolveTitlePrefix(theme, tier);
            if (!string.IsNullOrEmpty(prefix)
                && (string.IsNullOrEmpty(contract.Title)
                    || contract.Title.IndexOf(prefix, StringComparison.OrdinalIgnoreCase) < 0))
            {
                contract.Title = prefix + (contract.Title ?? string.Empty);
            }

            string addendum = ResolveBodyAddendum(theme, tier);
            if (!string.IsNullOrEmpty(addendum) && !string.IsNullOrEmpty(contract.Body)
                && contract.Body.IndexOf(addendum.Trim(), StringComparison.OrdinalIgnoreCase) < 0)
            {
                contract.Body = contract.Body.TrimEnd() + addendum;
            }

            ApplyEnemyNounRewrites(contract, theme, tier);
            SyncObjectiveFoeCount(contract);
        }

        public static string NormalizeTheme(string foeTheme)
        {
            string t = foeTheme != null ? foeTheme.ToLowerInvariant() : string.Empty;
            if (t.IndexOf("thief", StringComparison.Ordinal) >= 0)
                return "thieves";
            if (t.IndexOf("cult", StringComparison.Ordinal) >= 0 || t.IndexOf("saboteur", StringComparison.Ordinal) >= 0)
                return "cultists";
            if (t.IndexOf("undead", StringComparison.Ordinal) >= 0 || t.IndexOf("vampire", StringComparison.Ordinal) >= 0
                || t.IndexOf("lich", StringComparison.Ordinal) >= 0)
                return "undead";
            if (t.IndexOf("beast", StringComparison.Ordinal) >= 0 || t.IndexOf("wildlife", StringComparison.Ordinal) >= 0
                || t.IndexOf("creature", StringComparison.Ordinal) >= 0)
                return "beasts";
            if (t.IndexOf("orc", StringComparison.Ordinal) >= 0)
                return "orcs";
            // raiders / bandits / smugglers / default
            return "raiders";
        }

        public static string StripTierTitlePrefixes(string title)
        {
            if (string.IsNullOrEmpty(title))
                return title;

            string[] prefixes =
            {
                "Brigand Job: ",
                "Deserter Company: ",
                "Ironclad Warband: ",
                "Night-Runners: ",
                "Syndicate Contract: ",
                "Shadow-Broker Mark: ",
                "Coven Cell: ",
                "Summoner Circle: ",
                "Daedric Blood-Circle: ",
                "Barrow Curse: ",
                "Wraith & Brood: ",
                "Ancient Lichdom: ",
                "Wilds Predator: ",
                "Orc & Centaur Raid: ",
                "Apex Monster Hunt: ",
                "Orc Raid: ",
                "Orc Warband: ",
                "Orc Warhost: ",
                "Crimson Seal: ",
            };

            string result = title;
            bool changed;
            do
            {
                changed = false;
                for (int i = 0; i < prefixes.Length; i++)
                {
                    if (result.StartsWith(prefixes[i], StringComparison.OrdinalIgnoreCase))
                    {
                        result = result.Substring(prefixes[i].Length).TrimStart();
                        changed = true;
                    }
                }
            } while (changed);
            return result;
        }

        static string ResolveTitlePrefix(string theme, int tier)
        {
            switch (theme)
            {
                case "thieves":
                    if (tier == 2) return "Night-Runners: ";
                    if (tier == 3) return "Syndicate Contract: ";
                    if (tier == 4) return "Shadow-Broker Mark: ";
                    if (tier >= 5) return "Crimson Seal: ";
                    break;
                case "cultists":
                    if (tier == 2) return "Coven Cell: ";
                    if (tier == 3) return "Summoner Circle: ";
                    if (tier == 4) return "Daedric Blood-Circle: ";
                    if (tier >= 5) return "Crimson Seal: ";
                    break;
                case "undead":
                    if (tier == 2) return "Barrow Curse: ";
                    if (tier == 3) return "Wraith & Brood: ";
                    if (tier == 4) return "Ancient Lichdom: ";
                    if (tier >= 5) return "Crimson Seal: ";
                    break;
                case "beasts":
                    if (tier == 2) return "Wilds Predator: ";
                    if (tier == 3) return "Orc & Centaur Raid: ";
                    if (tier == 4) return "Apex Monster Hunt: ";
                    if (tier >= 5) return "Crimson Seal: ";
                    break;
                case "orcs":
                    if (tier == 2) return "Orc Raid: ";
                    if (tier == 3) return "Orc Warband: ";
                    if (tier == 4) return "Orc Warhost: ";
                    if (tier >= 5) return "Crimson Seal: ";
                    break;
                default: // raiders / bandits
                    if (tier == 2) return "Brigand Job: ";
                    if (tier == 3) return "Deserter Company: ";
                    if (tier == 4) return "Ironclad Warband: ";
                    if (tier >= 5) return "Crimson Seal: ";
                    break;
            }
            return string.Empty;
        }

        static string ResolveBodyAddendum(string theme, int tier)
        {
            switch (theme)
            {
                case "thieves":
                    if (tier == 2) return " The crew are guild-trained night-runners who post archers and roof-acrobats at the exits.";
                    if (tier == 3) return " Informants swear this is a ruthless syndicate cell - hired assassins and nightblades who leave no witnesses.";
                    if (tier == 4) return " Rumor ties the job to a master Shadow-Broker: elite assassins and arcane fences armed with battle magic.";
                    if (tier >= 5) return " Crimson seal: grandmaster killers and arch-mages -- enter only if prepared to die.";
                    break;
                case "cultists":
                    if (tier == 2) return " Witnesses saw a full robed coven cell weaving hexes alongside blade-trained spellswords.";
                    if (tier == 3) return " Temple diviners warn this is a summoner circle: sorcerers and battlemages guarded by bound elemental atronachs.";
                    if (tier == 4) return " A High Blood-Circle has torn open a minor rift - expect master sorcerers flanked by bound Daedra.";
                    if (tier >= 5) return " Crimson seal: Daedra Lords walking in flesh -- only seasoned champions survive.";
                    break;
                case "undead":
                    if (tier == 2) return " Barrow-priests warn the dead here are not mere bones - restless ghosts and embalmed mummies walk the dark.";
                    if (tier == 3) return " Hunters fled after seeing shrieking wraiths and a pale vampire brood stalking the ruins.";
                    if (tier == 4) return " The Temple seals this warrant in red wax: ancient vampires and a deathless lich command the site.";
                    if (tier >= 5) return " Crimson seal: Ancient Lich and elder vampires -- bring your strongest wards and silver.";
                    break;
                case "beasts":
                    if (tier == 2) return " Trackers found sabertooth claw-gouges alongside spriggan bark and harpy feathers near the lair.";
                    if (tier == 3) return " Frontier scouts report an orc raiding party with centaurs and giant scorpions holding the ground.";
                    if (tier == 4) return " Guild hunters refused the job: an orc warlord, stone gargoyles, giants, and even a dragonling have been sighted.";
                    if (tier >= 5) return " Crimson seal: apex daedric horrors -- the bailiff urges all but masters to stay away.";
                    break;
                case "orcs":
                    if (tier == 2) return " Seasoned orc raiders with heavy axes and shields.";
                    if (tier == 3) return " Orc sergeants and shamans rallying a full warband.";
                    if (tier == 4) return " Armored orc warlords and blood-shamans; expect brutal close quarters.";
                    if (tier >= 5) return " Crimson seal: Orc Warlord host -- a full legion could bleed taking this ground.";
                    break;
                default: // raiders / bandits
                    if (tier == 2) return " Scouts report an organized brigand crew with bows and heavy steel, led by a seasoned bruiser.";
                    if (tier == 3) return " Watch captains warn these are armored mercenary deserters - rangers, spellswords, and a rogue knight in command.";
                    if (tier == 4) return " Bounty clerks identify them as an Ironclad Free-Company warband backed by knights and a rogue battlemage.";
                    if (tier >= 5) return " Crimson seal: legendary outlaw warband -- entire garrisons have fallen here.";
                    break;
            }
            return string.Empty;
        }

        static void ApplyEnemyNounRewrites(ModernContractState contract, string theme, int tier)
        {
            if (tier < 3)
                return;

            string[] from;
            string[] to;
            GetReplacementPairs(theme, tier, out from, out to);
            if (from == null || to == null)
                return;

            contract.Body = ApplyReplacementPairs(contract.Body, from, to);
            contract.ObjectivePattern = ApplyReplacementPairs(contract.ObjectivePattern, from, to);
            contract.ObjectiveHint = ApplyReplacementPairs(contract.ObjectiveHint, from, to);
        }

        /// <summary>
        /// Longest-first, non-overlapping replacements against the original text so
        /// "dark cultists" is never subsequently rewritten by bare "cultists".
        /// </summary>
        static string ApplyReplacementPairs(string text, string[] from, string[] to)
        {
            if (string.IsNullOrEmpty(text) || from == null || to == null)
                return text;

            int n = Math.Min(from.Length, to.Length);
            int[] order = new int[n];
            for (int i = 0; i < n; i++)
                order[i] = i;
            Array.Sort(order, (a, b) => from[b].Length.CompareTo(from[a].Length));

            var spans = new System.Collections.Generic.List<int[]>(); // [start, end, toIndex]
            for (int oi = 0; oi < n; oi++)
            {
                int i = order[oi];
                if (string.IsNullOrEmpty(from[i]))
                    continue;
                string pattern = @"\b" + Regex.Escape(from[i]) + @"\b";
                foreach (Match m in Regex.Matches(text, pattern, RegexOptions.IgnoreCase))
                {
                    bool overlaps = false;
                    for (int s = 0; s < spans.Count; s++)
                    {
                        if (m.Index < spans[s][1] && m.Index + m.Length > spans[s][0])
                        {
                            overlaps = true;
                            break;
                        }
                    }
                    if (overlaps)
                        continue;
                    spans.Add(new[] { m.Index, m.Index + m.Length, i });
                }
            }

            if (spans.Count == 0)
                return text;

            spans.Sort((a, b) => b[0].CompareTo(a[0])); // apply from end so indices stay valid
            var sb = new System.Text.StringBuilder(text);
            for (int s = 0; s < spans.Count; s++)
            {
                int start = spans[s][0];
                int end = spans[s][1];
                string repl = to[spans[s][2]] ?? string.Empty;
                sb.Remove(start, end - start);
                sb.Insert(start, repl);
            }
            return sb.ToString();
        }

        static void GetReplacementPairs(string theme, int tier, out string[] from, out string[] to)
        {
            from = null;
            to = null;
            if (theme == "raiders")
            {
                if (tier == 3)
                {
                    from = new[] { "highwaymen", "caravan raiders", "bandits", "smugglers" };
                    to = new[] { "armored deserters", "mercenary deserters", "deserter sellswords", "armed deserter smugglers" };
                }
                else if (tier >= 4)
                {
                    from = new[] { "highwaymen", "caravan raiders", "bandits", "smugglers" };
                    to = new[] { "Ironclad Free-Company", "Ironclad war-captains", "Ironclad mercenaries", "Ironclad warband smugglers" };
                }
            }
            else if (theme == "thieves")
            {
                if (tier == 3)
                {
                    from = new[] { "local thieves", "plate thieves", "hired thugs", "seal forgers" };
                    to = new[] { "syndicate blades", "syndicate thieves", "syndicate assassins", "syndicate nightblades" };
                }
                else if (tier >= 4)
                {
                    from = new[] { "local thieves", "plate thieves", "hired thugs", "seal forgers" };
                    to = new[] { "Shadow-Broker killers", "Shadow-Broker operatives", "Shadow-Broker assassins", "arcane syndicate agents" };
                }
            }
            else if (theme == "cultists")
            {
                if (tier == 3)
                {
                    from = new[] { "dark cultists", "rogue mages", "cultists", "cabal mages" };
                    to = new[] { "summoner cultists and bound atronachs", "summoner sorcerers and atronachs", "summoner cultists", "summoner cabal" };
                }
                else if (tier >= 4)
                {
                    from = new[] { "dark cultists", "rogue mages", "cultists", "cabal mages" };
                    to = new[] { "Blood-Circle cultists and bound Daedra", "Blood-Circle sorcerers and Daedra", "Blood-Circle cultists", "Daedra-bound cabal" };
                }
            }
            else if (theme == "undead")
            {
                if (tier == 3)
                {
                    from = new[] { "undead guardians", "the dead" };
                    to = new[] { "wraiths and vampire brood", "wraiths and vampires" };
                }
                else if (tier >= 4)
                {
                    from = new[] { "undead guardians", "the dead" };
                    to = new[] { "ancient vampires and liches", "ancient vampires and liches" };
                }
            }
            else if (theme == "beasts")
            {
                if (tier == 3)
                {
                    from = new[] { "wild beasts", "prowling beasts", "crypt beasts", "escaped pit beasts", "the pack's lair" };
                    to = new[] { "orc raiders and wild centaurs", "orc raiders and scorpions", "orc raiders and giant scorpions", "orc raiders and war-beasts", "the warband's den" };
                }
                else if (tier >= 4)
                {
                    from = new[] { "wild beasts", "prowling beasts", "crypt beasts", "escaped pit beasts", "the pack's lair" };
                    to = new[] { "orc warlords, gargoyles, and dragonlings", "gargoyles and dragonlings", "orc warlords and gargoyles", "giants, gargoyles, and dragonlings", "the apex monster lair" };
                }
            }
        }

        /// <summary>Sync literal foe counts in objective pattern to TargetFoeCount when present.</summary>
        static void SyncObjectiveFoeCount(ModernContractState contract)
        {
            if (contract == null || contract.TargetFoeCount <= 0)
                return;
            if (string.IsNullOrEmpty(contract.ObjectivePattern))
                return;

            // Replace only the first kill-count digit (2-8) so site/token digits stay intact.
            bool replaced = false;
            contract.ObjectivePattern = Regex.Replace(
                contract.ObjectivePattern,
                @"\b([2-8])\b",
                m =>
                {
                    if (replaced)
                        return m.Value;
                    replaced = true;
                    return contract.TargetFoeCount.ToString();
                },
                RegexOptions.None,
                TimeSpan.FromMilliseconds(50));
        }
    }
}
