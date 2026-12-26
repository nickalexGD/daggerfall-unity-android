// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;

namespace DaggerfallWorkshop.Game
{
    public struct CityHappening
    {
        public string Id;
        public string Title;
        public string Bulletin;
        public string ToastHint;
        public string RumorLine;
        public string LinkedArcId;
        public int FlavorGold;
        public int FlavorRep;
        public string FlavorOutcome;
    }

    /// <summary>
    /// Living city happenings — Wave 1 (24) + Wave 2 (32) = 56 total.
    /// ~22 quest-linked, ~34 atmospheric depth across a long playthrough.
    /// </summary>
    public static class CityHappeningsCatalog
    {
        public static readonly CityHappening[] All = Build();

        public static CityHappening GetByIndex(int index)
        {
            if (All == null || All.Length == 0)
                return default(CityHappening);
            int i = index % All.Length;
            if (i < 0) i += All.Length;
            return All[i];
        }

        static CityHappening H(string id, string title, string bulletin, string toast, string rumor,
            string linkedArc = null, int gold = 0, int rep = 0, string outcome = null)
        {
            return new CityHappening
            {
                Id = id,
                Title = title,
                Bulletin = bulletin,
                ToastHint = toast,
                RumorLine = rumor,
                LinkedArcId = linkedArc,
                FlavorGold = gold,
                FlavorRep = rep,
                FlavorOutcome = outcome,
            };
        }

        static CityHappening[] Build()
        {
            var list = new List<CityHappening>(56);
            list.AddRange(BuildWave1());
            CityHappeningsCatalogWave2.AppendWave2(list);
            return list.ToArray();
        }

        static CityHappening[] BuildWave1()
        {
            return new CityHappening[]
            {
                // —— Quest-linked (~10) ——
                H("rival_stills", "Rival Stills",
                    "Two alchemist shops glare across one alley. Their emerald elixir spatters the stones between them. Locals bet on which still explodes first.",
                    "Whispers of rival alchemists stir here — Quest Journal -> Town.",
                    "Ask the alley about the emerald feud.",
                    linkedArc: "alchemist_feud"),
                H("empty_boots", "Empty Boots at Midnight",
                    "Boots and rings appear by the fountain after the twelfth bell. No bodies. Shutters slam when you look up.",
                    "Midnight disappearances haunt this town — Quest Journal -> Town.",
                    "Someone vanishes every twelfth bell.",
                    linkedArc: "midnight_taken"),
                H("ghost_deed", "Ghost-Signed Deed",
                    "A deed bearing a dead lord's flourish is circulating at the bank. The smiling 'heir' buys drinks for anyone who doubts it.",
                    "A forged inheritance whispers through clerks — Quest Journal -> Town.",
                    "The dead lord signed again, they say.",
                    linkedArc: "forged_heir"),
                H("brine_fog", "Smugglers' Fog",
                    "Dock fog smells of brine and incense. Crates hum after dark. A quiet house near the market never shows a candle.",
                    "Cursed freight rides the fog here — Quest Journal -> Town.",
                    "Follow the humming crates to a cellar.",
                    linkedArc: "smugglers_cellar"),
                H("forge_hymn", "Singing Forge",
                    "A smithy's anvil hums hymns after closing. The master swears soul-iron was stolen — and the forge remembers.",
                    "A haunted forge sings after dark — Quest Journal -> Town.",
                    "The anvil wants its soul-iron back.",
                    linkedArc: "singing_anvil"),
                H("widow_case", "Locket in the Case",
                    "A pawnbroker's glass holds a painted locket. Outside, a widow waits with empty hands and a story of a cutpurse.",
                    "A stolen heirloom sits in pawn-glass — Quest Journal -> Town.",
                    "The widow's face matches the locket.",
                    linkedArc: "lost_locket"),
                H("vault_whisper", "Whispering Vault Coin",
                    "Bankers refuse a hexed coin that names strangers' debts aloud. A temple acolyte offers a rite; a clerk offers a cut.",
                    "A cursed coin whispers in the vault — Quest Journal -> Town.",
                    "Don't hold the vault coin too long.",
                    linkedArc: "cursed_ledger"),
                H("self_tolling", "Self-Tolling Bell",
                    "The temple bell rings itself at midnight. No novice pulls the rope. Priests leave offerings in the loft and hurry down.",
                    "A restless bell tolls alone at midnight — Quest Journal -> Town.",
                    "The bell-ringer never left the loft.",
                    linkedArc: "sleepwalker_bell"),
                H("cistern_glow", "Glow in the Cistern",
                    "Wrong-green algae lights the town cistern. Children scoop it until their tongues numb. Someone upstream is feeding the water lies.",
                    "The cistern glows wrong green — Quest Journal -> Town.",
                    "The glow comes from a cave seep.",
                    linkedArc: "poisoned_well"),
                H("bones_sixes", "Bones That Roll Sixes",
                    "A tavern gambler never misses sixes after dark. The dice warm like skin. Something grins behind his luck.",
                    "Daedric dice keep score in the tavern — Quest Journal -> Town.",
                    "Don't bet against the warm bones.",
                    linkedArc: "lucky_dice"),

                // —— Atmospheric (~14) ——
                H("dragon_panic", "Dragon-Sighting Panic",
                    "A shepherd swears a winged shadow crossed the ridge at dusk. The watch doubles torches and sells lucky charms at triple price.",
                    "Dragon panic grips the market — Quest Journal -> Town.",
                    "Buy a charm or laugh at the shepherd.",
                    gold: 0, rep: 1, outcome: "You calm a stall panic with a steady voice. Word spreads."),
                H("haunted_guild", "Haunted Guildhall",
                    "Apprentices refuse the east wing after midnight. Chalk circles redraw themselves. The guildmaster calls it drafts.",
                    "The guildhall's east wing will not stay empty — Quest Journal -> Town.",
                    "Drafts that write their own names.",
                    gold: 15, rep: 0, outcome: "You pocket a scared apprentice's tip for walking the wing once."),
                H("rigged_tourney", "Rigged Tourney",
                    "A street tourney's brackets look fair until the favorites fall in the first pass. The pit boss's sleeves smell of herb dust.",
                    "A tourney smells of fixed odds — Quest Journal -> Town.",
                    "Watch the water buckets, not the blades.",
                    gold: 20, rep: -1, outcome: "You walk away ten coins richer — and slightly dirtier."),
                H("tax_revolt", "Tax Revolt Mutter",
                    "Notices of a new harbor tithe are torn down by morning. A magistrate's runner has a black eye and a thinner purse.",
                    "Tax revolt mutters under market awnings — Quest Journal -> Town.",
                    "The tithe board won't last the night.",
                    gold: 0, rep: 2, outcome: "You refuse to snitch. Dockworkers nod when you pass."),
                H("weeping_statue", "Weeping Statue",
                    "Temple marble sheds salt tears at noon. Pilgrims leave copper. Priests look tired of explaining weather.",
                    "A weeping statue draws pilgrims — Quest Journal -> Town.",
                    "Salt, not holy water.",
                    gold: 8, rep: 1, outcome: "You leave copper and gain a quiet blessing murmur."),
                H("talking_crow", "Talking Crow",
                    "A market crow names purse-cutters in a child's voice. Merchants feed it scraps and ask who watches the watch.",
                    "A talking crow works the market — Quest Journal -> Town.",
                    "The crow knows your name already.",
                    gold: 5, rep: 0, outcome: "The crow trades a tip for dried meat from your pack."),
                H("plague_doctor", "Plague-Doctor Rumor",
                    "A beaked mask was seen near the cistern. No plague has been declared. Healers sell vinegar and silence.",
                    "A plague-doctor rumor walks the lanes — Quest Journal -> Town.",
                    "Vinegar and fear sell well.",
                    gold: 0, rep: 1, outcome: "You dismiss the panic; a healer thanks you quietly."),
                H("elopement", "Noble Elopement Scandal",
                    "A palace balcony rope still hangs. Two houses scream theft of honor. Bards already have three versions.",
                    "A scandalous elopement splits two houses — Quest Journal -> Town.",
                    "The rope was silk, not hemp.",
                    gold: 12, rep: 0, outcome: "A bard pays for your less-cruel version of the tale."),
                H("cursed_fountain", "Cursed Fountain",
                    "The square fountain runs backward at dusk. Coins thrown in reappear in beggars' cups — sometimes stained.",
                    "The square fountain misbehaves at dusk — Quest Journal -> Town.",
                    "Don't drink after the sun slips.",
                    gold: 10, rep: 0, outcome: "A coin returns to your palm warmer than it left."),
                H("daedric_peddler", "Traveling Daedric Peddler",
                    "A smiling stranger sells mirrors that show yesterday. The watch pretends not to see the horns under the hood.",
                    "A Daedric peddler works the square — Quest Journal -> Town.",
                    "Yesterday's face costs tomorrow's favor.",
                    gold: 0, rep: -1, outcome: "You decline a mirror. The peddler bows too deeply."),
                H("missing_magistrate", "Missing Magistrate",
                    "Court is postponed. The magistrate's chair is cold. Clerks file paperwork as if ink could find him.",
                    "The magistrate is missing — Quest Journal -> Town.",
                    "His chair faces the wrong wall now.",
                    gold: 0, rep: 2, outcome: "You tip the watch to a muddy boot print. They owe you a favor."),
                H("blood_market", "Blood-Price Market Day",
                    "Butchers argue over a 'special cut' wrapped in temple cloth. Priests deny everything. Flies disagree.",
                    "Temple cloth in a butcher's stall — Quest Journal -> Town.",
                    "Don't ask which saint.",
                    gold: 0, rep: 1, outcome: "You steer a priest to the stall. Quiet justice follows."),
                H("mirror_rain", "Mirror Rain",
                    "Puddles show stars at noon. Children splash and come up older for a breath. Mothers bar the shutters.",
                    "Noon puddles show the wrong sky — Quest Journal -> Town.",
                    "Don't step in the star-puddles.",
                    gold: 0, rep: 0, outcome: "You stamp a puddle dark again. A child stops aging mid-giggle."),
                H("silent_watch", "Silent Watch Rotation",
                    "The night watch returns without voices. They write needs on slate. Something on the wall took their words.",
                    "The night watch came back mute — Quest Journal -> Town.",
                    "They point at the east wall and shake.",
                    gold: 18, rep: 2, outcome: "You walk the wall once. The watch slides coin under your door."),
            };
        }
    }
}
