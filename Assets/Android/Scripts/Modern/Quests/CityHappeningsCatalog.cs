// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// A single town/city bulletin entry — quest-linked or pure atmosphere.
    /// </summary>
    [Serializable]
    public struct CityHappening
    {
        public string Id;
        public string Title;
        public string Bulletin;
        public string ToastHint;
        public string LinkedArcId;
        public string RumorLine;
        public int FlavorGold;
        public int FlavorRep;
        public string FlavorOutcome;
    }

    /// <summary>
    /// Static catalog of 24 rich City Happenings for Living Iliac Bay towns.
    /// Selection is deterministic from town MapId (see <see cref="CityHappeningsDirector"/>).
    /// </summary>
    public static class CityHappeningsCatalog
    {
        static readonly CityHappening[] All = BuildAll();

        public static int Count { get { return All.Length; } }

        public static CityHappening GetByIndex(int index)
        {
            if (index < 0 || index >= All.Length)
                return default(CityHappening);
            return All[index];
        }

        public static bool TryGetById(string id, out CityHappening happening)
        {
            happening = default(CityHappening);
            if (string.IsNullOrEmpty(id))
                return false;
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Id == id)
                {
                    happening = All[i];
                    return true;
                }
            }
            return false;
        }

        static CityHappening[] BuildAll()
        {
            return new CityHappening[]
            {
                // ——— Quest-linked (~10) ———
                H(
                    "ch_emerald_rivalry",
                    "Rival Stillfires",
                    "Two alchemist shops face each other like duelists, windows fogged with emerald steam. Couriers slip sealed jars into ordinary houses after midnight, and both rivals swear the other hired them.",
                    "Rival stills hiss across the alley — Chronicle → Town.",
                    "alchemist_feud",
                    "The street between those two alembic shops smells like burnt sugar and a lawsuit waiting to happen."),
                H(
                    "ch_twelfth_bell",
                    "Empty Boots at Midnight",
                    "Boots sit neatly by the fountain with no owner in sight. Watchmen whisper of a cult that thins the town one sleeper at a time when the twelfth bell fades.",
                    "Empty boots by the fountain — Chronicle → Town.",
                    "midnight_taken",
                    "Don't sleep near open windows after the twelfth. Something walks the roofs collecting names."),
                H(
                    "ch_forged_seal",
                    "Seal of a Dead Name",
                    "A notary's clerk found a land deed stamped with a seal belonging to a noble buried twenty years. The ink is still wet. Someone is rewriting inheritance with a dead man's hand.",
                    "A dead seal still presses wet ink — Chronicle → Town.",
                    "forged_heir",
                    "Ask the clerks about the 'old' seal that smells of fresh wax. They go pale when you say it aloud."),
                H(
                    "ch_quiet_hatch",
                    "Brine Under Floorboards",
                    "Fog that smells of brine and temple incense clings to one quiet house. Dockhands swear crates hum when wheeled past, and lucky charms sold last week have started to scream.",
                    "A cellar that breathes salt fog — Chronicle → Town.",
                    "smugglers_cellar",
                    "Follow the flour footprints after dark. The quiet house isn't empty — it's a hatch."),
                H(
                    "ch_anvil_hymn",
                    "Hymn After Closing",
                    "A forge keeps singing after the smith banks the coals — hymns no living throat taught the iron. He claims thieves took a billet of soul-iron; the anvil still answers the debt.",
                    "The anvil sings after closing — Chronicle → Town.",
                    "singing_anvil",
                    "Stand outside the weapon-smith after dark. If you hear a hymn with no choir, the soul-iron is calling."),
                H(
                    "ch_warm_locket",
                    "Glass and Grief",
                    "A widow waits outside the pawnbroker with empty hands. Inside the case, her painted locket sits warm as if a thief only just let go — fair coin, the fence insists, fair find.",
                    "A warm locket in cold glass — Chronicle → Town.",
                    "lost_locket",
                    "The widow by the pawn shop isn't begging. She's counting heartbeats until someone opens that case."),
                H(
                    "ch_whisper_coin",
                    "Debts Never Yours",
                    "A vault coin at the bank whispers ledgers of debts that were never yours. Clerks want it gone. The coin wants a claimant. Either way, the numbers keep rewriting themselves.",
                    "A vault coin that knows your name — Chronicle → Town.",
                    "cursed_ledger",
                    "If a teller slides you a coin that talks, don't pocket it — or do, and own whatever debt it invents."),
                H(
                    "ch_self_tolling",
                    "Rope Without Hands",
                    "The temple bell tolls itself at midnight. No novice pulls the rope. Priests fear a dead ringer pacing the loft, bound to the bronze until someone listens.",
                    "Midnight bronze pulls its own rope — Chronicle → Town.",
                    "sleepwalker_bell",
                    "When the temple rings and the loft is empty, bring a listening ear — not a louder prayer."),
                H(
                    "ch_wrong_green",
                    "Cistern Lies Green",
                    "The town cistern glows a wrong green after dusk, as if something upstream is feeding the water stories that are not true. Children who drink dream of drowning on dry streets.",
                    "Wrong-green water in the cistern — Chronicle → Town.",
                    "poisoned_well",
                    "Don't trust the well after sunset. The glow isn't algae — it's a rumor with teeth."),
                H(
                    "ch_bone_sixes",
                    "Dice That Never Miss",
                    "At a tavern corner table, bone dice warm like skin and land on sixes until the candles lean. A minor Daedra is keeping score; the gambler grins like a man who already sold the cut.",
                    "Bones that roll only sixes — Chronicle → Town.",
                    "lucky_dice",
                    "Watch the corner game after moonrise. If the dice feel warm, walk away — or break them."),

                // ——— Atmospheric (~14) ———
                HAtm(
                    "ch_lantern_census",
                    "Lanterns Counting Heads",
                    "Street lanterns blink in pairs when strangers pass the east gate, as if taking a quiet census. Merchants swear the count matches the tax rolls — then exceeds them by one.",
                    "Lanterns are counting someone — Chronicle → Town.",
                    "They say the east-gate lamps know your name before the guards do.",
                    12, 1,
                    "A watchman slips you a few coins to keep quiet about the extra silhouette."),
                HAtm(
                    "ch_market_echo",
                    "Echo Stall at Noon",
                    "One market stall answers questions a heartbeat before they are asked. The vendor claims it is good hearing. Buyers leave with the exact change they meant to keep.",
                    "A stall that answers first — Chronicle → Town.",
                    "Don't haggle at the echo stall. It already knows your last offer.",
                    8, 0,
                    "You catch a silver that rolled from the stall's shadow — no one claims it."),
                HAtm(
                    "ch_cat_procession",
                    "Cats Toward the Canal",
                    "At dusk, alley cats form a patient line toward the canal and vanish under a boarded warehouse. Fishermen find offerings of fishbones arranged like tiny crowns on the quay.",
                    "Cats keep a schedule — Chronicle → Town.",
                    "Follow the cats if you want luck. Follow them twice if you want trouble.",
                    5, 1,
                    "A fisher presses a few coins into your palm for shooing nothing you could name."),
                HAtm(
                    "ch_ink_rain",
                    "Rain That Writes",
                    "A brief shower leaves letters on flat stones — names of living townsfolk mixed with dates that have not happened. The letters fade by morning, except one that never does.",
                    "Rain wrote a name that stays — Chronicle → Town.",
                    "If the rain writes your name, sleep elsewhere tonight.",
                    15, 1,
                    "A scholar pays for a rubbing of the stubborn stone before dawn."),
                HAtm(
                    "ch_baker_omen",
                    "Loaves With Teeth",
                    "The baker's dawn loaves cool with faint toothmarks already in the crust. He swears the oven is empty when he opens it. Regulars still buy — hunger outranks omen.",
                    "Bread marked before baking — Chronicle → Town.",
                    "Bite carefully. Something else already sampled the crust.",
                    10, 0,
                    "The baker tips you for watching the oven an hour — nothing bites while you stare."),
                HAtm(
                    "ch_mirror_tax",
                    "Glass That Collects Faces",
                    "A looking-glass above the tailor's door shows yesterday's customers standing behind today's. The tailor charges a copper extra for fittings after noon, when the glass grows crowded.",
                    "Mirrors keep last week's faces — Chronicle → Town.",
                    "Don't tip your hat to the glass. Something tips back a day late.",
                    18, 1,
                    "The tailor's apprentice pays you to stand so the glass has a living subject."),
                HAtm(
                    "ch_dock_lullaby",
                    "Hulls That Hum",
                    "Moored hulls hum a cradle song when the tide turns — a tune sailors remember from childhoods they never lived. Anchors lift a finger's width and settle again, satisfied.",
                    "Ships humming cradle songs — Chronicle → Town.",
                    "If a hull sings your mother's voice, check that your mother still breathes.",
                    20, 0,
                    "A dockmaster slips you gold to confirm the song stopped when you boarded."),
                HAtm(
                    "ch_guild_shadow",
                    "Second Signature",
                    "Guild contracts filed this week carry a second signature in pale ink that matches no living member. The steward burns the pale lines; by dusk they rewrite themselves.",
                    "Pale ink signing itself — Chronicle → Town.",
                    "Never leave a blank line on guild paper. Something fills blanks for free — then collects.",
                    14, 2,
                    "A steward thanks you with coin and a nod for noticing the pale hand."),
                HAtm(
                    "ch_fountain_coin",
                    "Wish That Answers Back",
                    "Toss a copper in the plaza fountain and you hear a soft reply naming a place you have not visited. Three townsfolk followed the advice. Two returned richer. One did not return.",
                    "The fountain answers wishes — Chronicle → Town.",
                    "The fountain doesn't grant wishes. It assigns errands.",
                    25, 1,
                    "You fish out a stranger's gold that the fountain spit back, still warm."),
                HAtm(
                    "ch_night_watch_extra",
                    "One Extra Cloak",
                    "The night watch musters one more cloak than names on the roster. The extra marches, salutes, and never speaks. Sergeants pretend not to count past the list.",
                    "An unnamed cloak on watch — Chronicle → Town.",
                    "Salute the quiet one last. He salutes first.",
                    7, 2,
                    "A sergeant pays you to forget you counted correctly."),
                HAtm(
                    "ch_herb_window",
                    "Windowsills Blooming Wrong",
                    "Herb pots on sunny sills sprout nightshade beside mint overnight. Healers say the soil is honest; the moonlight is not. Cats will not sit where the wrong leaves shine.",
                    "Herbs blooming out of season and sense — Chronicle → Town.",
                    "If mint smells of regret by morning, dump the pot — don't brew it.",
                    9, 1,
                    "An herbalist rewards you for uprooting a pot that hummed."),
                HAtm(
                    "ch_carriage_empty",
                    "Carriage With No Driver",
                    "A sealed carriage waits at the south post every third dusk, lanterns lit, reins held by nothing. It departs on time whether or not anyone boards. Tickets appear under doors the morning after.",
                    "An empty carriage keeps schedule — Chronicle → Town.",
                    "If a ticket finds you, either burn it or pack light.",
                    22, 0,
                    "You decline a ride; a passenger who boarded leaves you gold for holding their bag."),
                HAtm(
                    "ch_choir_below",
                    "Singing Under Cobbles",
                    "After rain, choirs seem to rise through the cobbles near the old chapel lot — parts in a language the priests refuse to translate. Puddles vibrate in time until the verse ends.",
                    "Choirs under the street after rain — Chronicle → Town.",
                    "Don't stamp in time. The verse likes company.",
                    11, 1,
                    "A priest pays for your silence about the language you almost understood."),
                HAtm(
                    "ch_red_thread",
                    "Thread Across Rooftops",
                    "A red thread runs rooftop to rooftop after windy nights, tying weathercocks that never used to face the same way. Tailors find matching thread in their shops with no spool sold.",
                    "Red thread stitching the skyline — Chronicle → Town.",
                    "Cut the thread if it touches your eaves. Or follow it, and meet whoever is sewing towns together.",
                    16, 2,
                    "A tailor tips you for returning a spool that was never theirs — warm from the wind."),
            };
        }

        static CityHappening H(
            string id, string title, string bulletin, string toastHint,
            string linkedArcId, string rumorLine)
        {
            return new CityHappening
            {
                Id = id,
                Title = title,
                Bulletin = bulletin,
                ToastHint = toastHint,
                LinkedArcId = linkedArcId,
                RumorLine = rumorLine,
                FlavorGold = 0,
                FlavorRep = 0,
                FlavorOutcome = null,
            };
        }

        static CityHappening HAtm(
            string id, string title, string bulletin, string toastHint,
            string rumorLine, int gold, int rep, string outcome)
        {
            return new CityHappening
            {
                Id = id,
                Title = title,
                Bulletin = bulletin,
                ToastHint = toastHint,
                LinkedArcId = null,
                RumorLine = rumorLine,
                FlavorGold = gold,
                FlavorRep = rep,
                FlavorOutcome = outcome,
            };
        }
    }
}
