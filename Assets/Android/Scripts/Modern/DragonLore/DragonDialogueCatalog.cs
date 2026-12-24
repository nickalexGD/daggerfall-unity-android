// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

namespace DaggerfallWorkshop.Game
{
    public enum DragonPersonality
    {
        Ancient = 0,
        Proud = 1,
        Wary = 2,
        Curious = 3,
        Bitter = 4,
    }

    /// <summary>
    /// Multi-turn Dragonling parley trees. Short, punchy beats (2–4 sentences).
    /// Stage Ids are local to a personality session; EndingId values are action tags
    /// consumed by DragonParleyController (not Chronicle arc endings).
    /// </summary>
    public static class DragonDialogueCatalog
    {
        public static DragonPersonality PickPersonality(int seed, bool lineageActive, bool sidedAshborn, bool sidedKeepers)
        {
            // Quest progress warps the brood's mood.
            if (sidedAshborn && (seed % 5) < 2)
                return DragonPersonality.Bitter;
            if (sidedKeepers && (seed % 5) < 2)
                return DragonPersonality.Ancient;
            if (lineageActive && (seed % 7) == 0)
                return DragonPersonality.Curious;

            int idx = System.Math.Abs(seed) % 5;
            return (DragonPersonality)idx;
        }

        public static string PersonalityTitle(DragonPersonality p)
        {
            switch (p)
            {
                case DragonPersonality.Ancient: return "Ancient Dragonling";
                case DragonPersonality.Proud: return "Proud Dragonling";
                case DragonPersonality.Wary: return "Wary Dragonling";
                case DragonPersonality.Curious: return "Curious Dragonling";
                case DragonPersonality.Bitter: return "Bitter Dragonling";
                default: return "Dragonling";
            }
        }

        public static bool TryGetStage(DragonPersonality personality, string stageId, out ModernQuestStage stage)
        {
            ModernQuestStage[] stages = GetTree(personality);
            for (int i = 0; i < stages.Length; i++)
            {
                if (stages[i].Id == stageId)
                {
                    stage = stages[i];
                    return true;
                }
            }
            stage = default(ModernQuestStage);
            return false;
        }

        public static string IntroStageId { get { return "open"; } }

        static ModernQuestStage[] GetTree(DragonPersonality p)
        {
            switch (p)
            {
                case DragonPersonality.Ancient: return AncientTree();
                case DragonPersonality.Proud: return ProudTree();
                case DragonPersonality.Wary: return WaryTree();
                case DragonPersonality.Curious: return CuriousTree();
                default: return BitterTree();
            }
        }

        static ModernQuestChoice C(string id, string label, string tone, string next, string ending = null)
        {
            return new ModernQuestChoice
            {
                Id = id,
                Label = label,
                Tone = tone,
                NextStage = next,
                EndingId = ending,
            };
        }

        static ModernQuestStage S(string id, string title, string body, ModernQuestChoice[] choices)
        {
            return new ModernQuestStage
            {
                Id = id,
                Title = title,
                Body = body,
                PinText = string.Empty,
                Choices = choices,
            };
        }

        #region Trees

        static ModernQuestStage[] AncientTree()
        {
            return new[]
            {
                S("open", "Ancient Dragonling",
                    "Smoke-gold eyes regard you without blink. \"Hatchling of Vincent blood,\" it rumbles in the old tongue. \"The Circle still smells your ancestor's oath on your bones.\"",
                    new[]
                    {
                        C("lore", "Ask what sleeps deeper here", "Press for Truth", "lore"),
                        C("oath", "Invoke the bloodline oath", "Oath", "oath"),
                        C("bargain", "Offer a bargain", "Pragmatic", "bargain"),
                        C("break", "Break the truce — draw steel", "Defiance", "done", ending: "break_truce"),
                    }),
                S("lore", "Ancient Dragonling",
                    "\"Below, a hunter-mage cages brood-memory in iron. Kill them, or they will bottle our names.\" Heat rolls off its scales. \"The stone remembers either way.\"",
                    new[]
                    {
                        C("thanks", "Thank it — leave in peace", "Mercy", "done", ending: "peace_lore"),
                        C("oath2", "Swear the oath anyway", "Oath", "oath"),
                        C("break2", "Decide it lies — attack", "Defiance", "done", ending: "break_truce"),
                    }),
                S("oath", "Ancient Dragonling",
                    "You speak the Vincent cadence. The dragonling's crest lowers. \"So the tongue is not dead. Carry this warmth — and remember: oaths cut both ways.\"",
                    new[]
                    {
                        C("accept", "Accept the blessing", "Mercy", "done", ending: "oath_bless"),
                        C("ask_line", "Ask how the pact truly broke", "Press for Truth", "done", ending: "oath_lead"),
                        C("betray", "Mock the oath — strike", "Defiance", "done", ending: "break_truce"),
                    }),
                S("bargain", "Ancient Dragonling",
                    "\"Spare the nest above the black water,\" it says. \"In trade: coin-hoard scrap… or a word that wakes sleeping blood. Choose.\"",
                    new[]
                    {
                        C("gold", "Take the hoard scrap", "Pragmatic", "done", ending: "bargain_gold"),
                        C("lead", "Take the waking word", "Oath", "done", ending: "bargain_lead"),
                        C("refuse", "Refuse — leave wary", "Mercy", "done", ending: "peace_cool"),
                        C("lie", "Promise, then plan betrayal", "Defiance", "done", ending: "bargain_lie"),
                    }),
            };
        }

        static ModernQuestStage[] ProudTree()
        {
            return new[]
            {
                S("open", "Proud Dragonling",
                    "It flares its wings like a banner. \"Kneel your tongue, soft-skin — or prove you are Vincent, not another thief with a pretty accent.\"",
                    new[]
                    {
                        C("lore", "Demand the dungeon's secret", "Defiance", "lore"),
                        C("oath", "Speak the bloodline oath", "Oath", "oath"),
                        C("bargain", "Propose a warrior's trade", "Pragmatic", "bargain"),
                        C("break", "Answer pride with steel", "Defiance", "done", ending: "break_truce"),
                    }),
                S("lore", "Proud Dragonling",
                    "\"A knight-captain below wears dragon-scale like stolen glory. Cut him down and the corridors will open their throats to you.\" It snorts ash. \"Or die trying.\"",
                    new[]
                    {
                        C("ok", "Accept the challenge tip", "Pragmatic", "done", ending: "peace_lore"),
                        C("oath2", "Still invoke the oath", "Oath", "oath"),
                        C("break2", "Call it a coward — attack", "Defiance", "done", ending: "break_truce"),
                    }),
                S("oath", "Proud Dragonling",
                    "The old cadence hits like a gauntlet. Its rage cools into respect. \"Vincent steel, then. Take my fire for a breath — earn the rest.\"",
                    new[]
                    {
                        C("fire", "Accept the fire-gift", "Mercy", "done", ending: "oath_bless"),
                        C("line", "Ask who still honors the Circle", "Press for Truth", "done", ending: "oath_lead"),
                        C("break2", "Spit on pride — attack", "Defiance", "done", ending: "break_truce"),
                    }),
                S("bargain", "Proud Dragonling",
                    "\"Leave my clutch-mates unmarked,\" it bargains. \"I give you gold… or a path-token to the Speaker's trail. No third offers.\"",
                    new[]
                    {
                        C("gold", "Take gold", "Pragmatic", "done", ending: "bargain_gold"),
                        C("lead", "Take the Speaker's token", "Oath", "done", ending: "bargain_lead"),
                        C("refuse", "Walk away", "Mercy", "done", ending: "peace_cool"),
                        C("lie", "Agree, intending slaughter", "Defiance", "done", ending: "bargain_lie"),
                    }),
            };
        }

        static ModernQuestStage[] WaryTree()
        {
            return new[]
            {
                S("open", "Wary Dragonling",
                    "It coils tight, voice a dry hiss. \"Words first, blades later — if you must. Speak Dragonish, or I assume you came for scales.\"",
                    new[]
                    {
                        C("lore", "Ask what it fears here", "Press for Truth", "lore"),
                        C("oath", "Gently invoke the oath", "Oath", "oath"),
                        C("bargain", "Offer mutual survival", "Pragmatic", "bargain"),
                        C("break", "Lunge while it hesitates", "Defiance", "done", ending: "break_truce"),
                    }),
                S("lore", "Wary Dragonling",
                    "\"Alchemists nest in the lower dark. They boil tongue-root for potions that make dragon-kin forget their names.\" Its pupils pin. \"End them, or leave soft.\"",
                    new[]
                    {
                        C("soft", "Promise to avoid the nest", "Mercy", "done", ending: "peace_lore"),
                        C("oath2", "Swear protection in the old tongue", "Oath", "oath"),
                        C("break2", "Decide fear is weakness — attack", "Defiance", "done", ending: "break_truce"),
                    }),
                S("oath", "Wary Dragonling",
                    "Hearing Vincent's cadence, it uncoils a fraction. \"…Blood-friend, then. A spark for your veins. Do not make me regret trust.\"",
                    new[]
                    {
                        C("accept", "Accept the spark", "Mercy", "done", ending: "oath_bless"),
                        C("lead", "Ask where the Circle hides", "Press for Truth", "done", ending: "oath_lead"),
                        C("break2", "Betray the trust", "Defiance", "done", ending: "break_truce"),
                    }),
                S("bargain", "Wary Dragonling",
                    "\"Pass without hunting my kin. I leave coin — or a rumor of a scale-marked messenger in the Bay. Choose carefully.\"",
                    new[]
                    {
                        C("gold", "Take the coin", "Pragmatic", "done", ending: "bargain_gold"),
                        C("lead", "Take the rumor", "Oath", "done", ending: "bargain_lead"),
                        C("refuse", "Decline and depart", "Mercy", "done", ending: "peace_cool"),
                        C("lie", "Swear falsely", "Defiance", "done", ending: "bargain_lie"),
                    }),
            };
        }

        static ModernQuestStage[] CuriousTree()
        {
            return new[]
            {
                S("open", "Curious Dragonling",
                    "It tilts its head, tasting your name on the air. \"Jacari-sounding. Vincent-flavored. Do mortals still keep the Speaker's bargain… or only the stories?\"",
                    new[]
                    {
                        C("lore", "Ask what it has overheard", "Press for Truth", "lore"),
                        C("oath", "Answer with the bloodline oath", "Oath", "oath"),
                        C("bargain", "Trade questions for favors", "Pragmatic", "bargain"),
                        C("break", "End curiosity with steel", "Defiance", "done", ending: "break_truce"),
                    }),
                S("lore", "Curious Dragonling",
                    "\"A sealed sanctum below sings like an egg about to crack. Something inside remembers the Circle's fracture.\" It chirps. \"I want to know. So should you.\"",
                    new[]
                    {
                        C("go", "Mark the sanctum in mind", "Pragmatic", "done", ending: "peace_lore"),
                        C("oath2", "Bind yourself with the oath", "Oath", "oath"),
                        C("break2", "Silence the chatter", "Defiance", "done", ending: "break_truce"),
                    }),
                S("oath", "Curious Dragonling",
                    "The oath delights it. \"Words that taste like old fire! Take a gift — and a nudge toward the Speaker's unfinished business.\"",
                    new[]
                    {
                        C("gift", "Accept gift and nudge", "Mercy", "done", ending: "oath_lead"),
                        C("bless", "Accept only the blessing", "Oath", "done", ending: "oath_bless"),
                        C("break2", "Crush its hope", "Defiance", "done", ending: "break_truce"),
                    }),
                S("bargain", "Curious Dragonling",
                    "\"Don't skewer my nestmates. I'll pay in glittering scraps… or tell you where a scale-omen waits in town. Fair?\"",
                    new[]
                    {
                        C("gold", "Take scraps", "Pragmatic", "done", ending: "bargain_gold"),
                        C("lead", "Take the omen tip", "Oath", "done", ending: "bargain_lead"),
                        C("refuse", "Smile and leave", "Mercy", "done", ending: "peace_cool"),
                        C("lie", "Lie sweetly", "Defiance", "done", ending: "bargain_lie"),
                    }),
            };
        }

        static ModernQuestStage[] BitterTree()
        {
            return new[]
            {
                S("open", "Bitter Dragonling",
                    "Scarred lips peel back. \"Vincent. The name that sold eggs for court favor. Speak, oath-thief — before I decide your tongue is better cooked.\"",
                    new[]
                    {
                        C("lore", "Ask what wound it carries", "Press for Truth", "lore"),
                        C("oath", "Invoke the oath anyway", "Oath", "oath"),
                        C("bargain", "Offer blood-price amends", "Pragmatic", "bargain"),
                        C("break", "Meet hate with hate", "Defiance", "done", ending: "break_truce"),
                    }),
                S("lore", "Bitter Dragonling",
                    "\"Nobles below bottle our blood for longevity draughts. Your kind. Always your kind.\" Ash drips from its teeth. \"Burn their lab, or join them.\"",
                    new[]
                    {
                        C("vow", "Vow to burn the lab", "Mercy", "done", ending: "peace_lore"),
                        C("oath2", "Still claim the Speaker's duty", "Oath", "oath"),
                        C("break2", "Refuse the guilt — attack", "Defiance", "done", ending: "break_truce"),
                    }),
                S("oath", "Bitter Dragonling",
                    "The cadence lands like a slap. Silence. Then: \"…Prove it later. For now, a bitter gift — strength enough to hurt those who hurt us.\"",
                    new[]
                    {
                        C("gift", "Accept the bitter gift", "Pragmatic", "done", ending: "oath_bless"),
                        C("lead", "Ask who leads the Ashborn", "Press for Truth", "done", ending: "oath_lead"),
                        C("break2", "Reject and strike", "Defiance", "done", ending: "break_truce"),
                    }),
                S("bargain", "Bitter Dragonling",
                    "\"Leave my kin. I throw you coin stolen from hunters… or a name: Skor-Morn of the Ashborn. He remembers Vincent debts.\"",
                    new[]
                    {
                        C("gold", "Take stolen coin", "Pragmatic", "done", ending: "bargain_gold"),
                        C("lead", "Take Skor-Morn's name", "Oath", "done", ending: "bargain_lead"),
                        C("refuse", "Refuse tainted gifts", "Mercy", "done", ending: "peace_cool"),
                        C("lie", "Promise peace, plan massacre", "Defiance", "done", ending: "bargain_lie"),
                    }),
            };
        }

        #endregion

        /// <summary>Dungeon-flavor lore line keyed by a simple hash (dungeon name / map id).</summary>
        public static string DungeonLoreLine(int seed)
        {
            string[] lines =
            {
                "A hunter-mage cages brood-memory in iron deeper in.",
                "A knight-captain below wears stolen dragon-scale as glory.",
                "Alchemists in the lower dark boil tongue-root for forgetting draughts.",
                "A sealed sanctum sings like an egg about to crack.",
                "Nobles bottle dragon blood for longevity in a hidden lab.",
                "Something old and patient coils near the dungeon heart.",
            };
            int i = System.Math.Abs(seed) % lines.Length;
            return lines[i];
        }
    }
}
