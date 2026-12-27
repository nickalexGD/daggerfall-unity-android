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
    /// Living city happenings: Wave 1 (24) + Wave 2 (32) = 56 total.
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
                // Quest-linked (10)
                H("rival_stills", "Bitter Stills",
                    "Two apothecaries share one narrow lane and hate each other like blood feuds. Green residue stains the cobbles between their doors, and neighbors lay wagers on which roof blows first.",
                    "A feud between rival alchemists is boiling over.",
                    "Folks down the alley are taking bets on the green smoke.",
                    linkedArc: "alchemist_feud"),
                H("empty_boots", "Empty Boots by the Well",
                    "Pairs of muddy boots and tarnished rings turn up beside the fountain after the twelfth bell. No tracks lead away, and every shutter on the square slams shut the moment you glance up.",
                    "People have been vanishing after midnight.",
                    "Someone disappears every twelfth bell, leaving only their boots.",
                    linkedArc: "midnight_taken"),
                H("ghost_deed", "Dead Man's Signature",
                    "A land deed bearing a dead lord's wax seal is making the rounds at the bank. The smiling newcomer claiming to be his heir buys rounds for anyone who questions the ink.",
                    "Bank clerks are whispering over a dubious inheritance.",
                    "They say the old lord signed a deed three months after his funeral.",
                    linkedArc: "forged_heir"),
                H("brine_fog", "Salt and Incense",
                    "Harbor fog rolls inland smelling of bilge water and temple myrrh. Unmarked crates hum softly behind the stalls after dusk, and a shuttered townhouse nearby never shows a lantern.",
                    "Strange freight is moving through the night fog.",
                    "Those crates off the quay hum when nobody is looking.",
                    linkedArc: "smugglers_cellar"),
                H("forge_hymn", "The Singing Anvil",
                    "A smithy's anvil rings out in slow, mourning notes long after the coals go cold. The master smith swears someone stole a bar of soul-iron, and the iron left behind will not keep quiet.",
                    "A local forge hums on its own after dark.",
                    "The smith's anvil has been singing since his lock was picked.",
                    linkedArc: "singing_anvil"),
                H("widow_case", "Locket Behind Glass",
                    "A painted silver locket sits in a pawnbroker's front case. Across the cobbles, a widow in faded wool watches the door with red eyes and empty hands.",
                    "A widow's heirloom is sitting in a pawnshop window.",
                    "That painted locket in the pawn case belongs to the woman outside.",
                    linkedArc: "lost_locket"),
                H("vault_whisper", "The Talking Crown",
                    "Tellers at the bank refuse to touch one blackened gold piece that mutters strangers' debts when held too long. An acolyte wants to sanctify it; a junior clerk wants to split it.",
                    "A cursed coin is unsettling the bank tellers.",
                    "Hold that vault coin too long and it starts naming what you owe.",
                    linkedArc: "cursed_ledger"),
                H("self_tolling", "The Twelfth Rope",
                    "The temple belfry tolls at midnight with nobody on the stairs. Priests leave bread and tallow on the loft landing and lock the tower door before dusk.",
                    "The temple bell rings alone at midnight.",
                    "The old bell-ringer died in winter, yet the rope still swings.",
                    linkedArc: "sleepwalker_bell"),
                H("cistern_glow", "Sick Water",
                    "A pale green film clings to the stone rim of the town cistern. Children who taste it complain their tongues feel like dry wool, and the well-wardens refuse to drink from their own buckets.",
                    "Something wrong is glowing in the town cistern.",
                    "The cistern water turned bitter after the last rain.",
                    linkedArc: "poisoned_well"),
                H("bones_sixes", "Warm Ivory",
                    "A gaunt gambler in the taproom throws nothing but sixes once the candles burn low. Men who touch his dice swear the bone feels fever-hot against their palms.",
                    "Loaded luck is bleeding the tavern tables dry.",
                    "Never wager against a man whose dice stay warm in winter.",
                    linkedArc: "lucky_dice"),

                // Atmospheric (14)
                H("dragon_panic", "Wings Over the Ridge",
                    "A hill shepherd ran into market swearing a winged shadow blotted out the sunset. Watchmen doubled the gate torches and peddlers tripled the price of iron charms before dusk.",
                    "Rumors of a winged shadow have spooked the square.",
                    "Charms are selling briskly since the shepherd's tale.",
                    gold: 0, rep: 1, outcome: "You talk down a panicking stallholder before the crowd turns ugly. A few merchants remember the steadiness."),
                H("haunted_guild", "Drafts in the East Wing",
                    "Junior clerks will not set foot in the guildhall's east corridor after midnight. Chalk circles keep reappearing on the floorboards, though the steward insists it is only damp timber.",
                    "Apprentices are avoiding the guildhall's east wing.",
                    "Strange drafts that draw their own chalk lines.",
                    gold: 15, rep: 0, outcome: "A nervous apprentice presses silver into your palm just to walk the corridor once with a lantern."),
                H("rigged_tourney", "Bitter Water",
                    "The street bouts looked honest enough until two favored swordsmen stumbled in the opening pass. Up close, the pit boss's water buckets smell faintly of crushed nightshade.",
                    "The street tourney smells of fixed odds.",
                    "Watch who fills the fighters' cups, not who swings the blade.",
                    gold: 20, rep: -1, outcome: "You read the tell, place a quiet wager, and walk off heavier in the purse and lighter in conscience."),
                H("tax_revolt", "Torn Notices",
                    "Fresh harbor-tithe proclamations are shredded before sunrise. A magistrate's runner limped back to the keep with a bruised jaw and an empty satchel.",
                    "Dockworkers are tearing down the new tax notices.",
                    "That tithe board will be kindling by morning.",
                    gold: 0, rep: 2, outcome: "You keep your mouth shut when the watch asks who tore the wax. Stevedores nod your way for the rest of the day."),
                H("weeping_statue", "Salt on Marble",
                    "A weathered saint in the temple yard glistens with damp streaks every noon. Pilgrims drop copper at its base while tired priests mutter about sea air and porous stone.",
                    "Pilgrims are crowding around a weeping statue.",
                    "Tastes like harbor salt, not miracle water.",
                    gold: 8, rep: 1, outcome: "You leave a modest offering and earn a quiet blessing from an exhausted acolyte."),
                H("talking_crow", "The Informer's Crow",
                    "A ragged crow perched above the fruit stalls calls out pickpockets in a child's thin voice. Shopkeepers toss it dried pork and wonder who taught it their names.",
                    "A crow in the square is naming cutpurses aloud.",
                    "Careful what you mutter; the bird repeats everything.",
                    gold: 5, rep: 0, outcome: "You trade a strip of jerky for a rasped warning about a loose purse-strap."),
                H("plague_doctor", "Vinegar and Rumor",
                    "Someone spotted a waxed leather mask near the laundry steps. No fever has been declared, yet apothecaries have already sold out of garlic, vinegar, and quiet reassurances.",
                    "Talk of a masked healer has unsettled the lanes.",
                    "Nothing sells sour vinegar faster than a whispered cough.",
                    gold: 0, rep: 1, outcome: "You shut down a wild rumor before the square empties; a local midwife thanks you under her breath."),
                H("elopement", "Silk on the Balcony",
                    "A knotted silk sash still dangles from an upper manor window. Two noble houses are shouting about stolen honor, and tavern singers already have three contradictory verses.",
                    "A midnight elopement has two local houses at each other's throats.",
                    "She climbed down on silk, not hemp. Hardly looks like a kidnapping.",
                    gold: 12, rep: 0, outcome: "A sharp-eared minstrel pays coin for a version of the scandal that will not get him flogged."),
                H("cursed_fountain", "Backward Current",
                    "At sundown the plaza fountain briefly pulls water down its own spout. Copper tossed in at noon turns up damp in beggars' bowls by evening, sometimes crusted with rust.",
                    "The square fountain runs strangely at dusk.",
                    "Do not drink from the basin once the sun touches the roofs.",
                    gold: 10, rep: 0, outcome: "A tarnished coin rolls back against your boot, warmer than the evening air."),
                H("daedric_peddler", "Yesterday's Glass",
                    "A lean peddler with a velvet hood hawks hand-mirrors that show your face as it looked a day ago. The town watch walks past with eyes fixed firmly on the cobbles.",
                    "An unsettling peddler is selling strange mirrors in the square.",
                    "A glance at yesterday costs more than silver.",
                    gold: 0, rep: -1, outcome: "You refuse his wares. The peddler smiles too wide and bows as though you signed something anyway."),
                H("missing_magistrate", "The Empty Bench",
                    "Morning hearings were adjourned without notice. The magistrate's oak chair sits turned toward the plaster wall while clerks shuffle parchment as if neat ink could summon him back.",
                    "The town magistrate failed to appear at court.",
                    "His chamber was locked from the inside, yet his boots are gone.",
                    gold: 0, rep: 2, outcome: "You point a watch sergeant toward a smear of river clay on the sill. He marks you down for a favor."),
                H("blood_market", "Linen in the Stall",
                    "Two butchers are shouting over a parcel wrapped in bleached temple linen. The priests swear no altar cloth went missing, though the blowflies seem less convinced.",
                    "A butcher's stall is arguing over stolen temple cloth.",
                    "Do not ask which shrine that linen came from.",
                    gold: 0, rep: 1, outcome: "You fetch a passing curate before the parcel changes hands. Quiet gratitude follows."),
                H("mirror_rain", "Wrong Sky",
                    "Rainwater puddles reflect a field of midnight stars under a bright noon sun. A boy who splashed through one stood up with a streak of gray at his temple, and mothers bolted their doors.",
                    "Noon puddles are reflecting a night sky.",
                    "Step around the standing water until the wind breaks it.",
                    gold: 0, rep: 0, outcome: "You kick mud into the clearest puddle until the stars vanish. A watching mother exhales and shuts her shutter."),
                H("silent_watch", "Mute Patrol",
                    "The eastern wall patrol came off shift unable to speak above a dry rasp. They chalk their reports on slate and refuse to take another turn near the corner bastion.",
                    "The night watch returned from the east wall without voices.",
                    "Whatever brushed past the battlements left them writing on slate.",
                    gold: 18, rep: 2, outcome: "You walk the bastion length alone until dawn. By breakfast, the watch captain slides silver under your door."),
            };
        }
    }
}
