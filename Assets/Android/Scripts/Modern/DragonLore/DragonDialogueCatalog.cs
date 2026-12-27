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
    /// Multi-turn Dragonling parley trees. Short, punchy beats (2 to 4 sentences).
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
                    "Smoke-gold eyes fix on you without blinking. \"Child of Vincent blood,\" it rumbles in the old cadence. \"The Circle still catches the scent of your ancestor's vow on your bones.\"",
                    new[]
                    {
                        C("lore", "Ask what sleeps deeper in these halls", "Press for Truth", "lore"),
                        C("oath", "Invoke the bloodline oath", "Oath", "oath"),
                        C("bargain", "Offer a bargain", "Pragmatic", "bargain"),
                        C("break", "Break the truce and draw steel", "Defiance", "done", ending: "break_truce"),
                    }),
                S("lore", "Ancient Dragonling",
                    "\"Deeper down, a hunter-mage cages brood-memories in cold iron. End them before they bottle our names.\" Dry heat rolls off its scales. \"The stone will remember what you do.\"",
                    new[]
                    {
                        C("thanks", "Thank it and leave in peace", "Mercy", "done", ending: "peace_lore"),
                        C("oath2", "Swear the oath anyway", "Oath", "oath"),
                        C("break2", "Call it a lie and strike", "Defiance", "done", ending: "break_truce"),
                    }),
                S("oath", "Ancient Dragonling",
                    "You answer in the low Vincent cadence. The dragonling's crest lowers a fraction. \"Then the old tongue still breathes. Carry this warmth, and remember that every oath has two edges.\"",
                    new[]
                    {
                        C("accept", "Accept the blessing", "Mercy", "done", ending: "oath_bless"),
                        C("ask_line", "Ask how the pact truly broke", "Press for Truth", "done", ending: "oath_lead"),
                        C("betray", "Mock the oath and strike", "Defiance", "done", ending: "break_truce"),
                    }),
                S("bargain", "Ancient Dragonling",
                    "\"Leave the roost above the black water untouched,\" it murmurs. \"In return, take scavenged coin from the hoard, or a waking word that stirs sleeping blood. Choose.\"",
                    new[]
                    {
                        C("gold", "Take the scavenged coin", "Pragmatic", "done", ending: "bargain_gold"),
                        C("lead", "Take the waking word", "Oath", "done", ending: "bargain_lead"),
                        C("refuse", "Refuse and withdraw warily", "Mercy", "done", ending: "peace_cool"),
                        C("lie", "Agree now and plan betrayal", "Defiance", "done", ending: "bargain_lie"),
                    }),
            };
        }

        static ModernQuestStage[] ProudTree()
        {
            return new[]
            {
                S("open", "Proud Dragonling",
                    "It snaps its wings wide like a war banner. \"Mind your tongue, soft-skin, or prove you are true Vincent and not another grave-robber with a borrowed accent.\"",
                    new[]
                    {
                        C("lore", "Demand the dungeon's secret", "Defiance", "lore"),
                        C("oath", "Speak the bloodline oath", "Oath", "oath"),
                        C("bargain", "Propose a warrior's trade", "Pragmatic", "bargain"),
                        C("break", "Answer pride with steel", "Defiance", "done", ending: "break_truce"),
                    }),
                S("lore", "Proud Dragonling",
                    "\"A knight-captain below wears shed dragon-scale as if he earned it. Cut him down and the lower halls will open to you.\" It snorts a curl of soot. \"Or die on his spear.\"",
                    new[]
                    {
                        C("ok", "Take the warning and move on", "Pragmatic", "done", ending: "peace_lore"),
                        C("oath2", "Invoke the oath anyway", "Oath", "oath"),
                        C("break2", "Call it a coward and attack", "Defiance", "done", ending: "break_truce"),
                    }),
                S("oath", "Proud Dragonling",
                    "The old cadence lands like an iron gauntlet. Its bristle eases into grudging respect. \"Vincent steel, then. Take a spark of my heat for the fight ahead, and earn the rest.\"",
                    new[]
                    {
                        C("fire", "Accept the fire-gift", "Mercy", "done", ending: "oath_bless"),
                        C("line", "Ask who still honors the Circle", "Press for Truth", "done", ending: "oath_lead"),
                        C("break2", "Spit on its pride and attack", "Defiance", "done", ending: "break_truce"),
                    }),
                S("bargain", "Proud Dragonling",
                    "\"Keep your steel off my clutch-mates,\" it says. \"I offer loose gold from the floor, or a token marking the Speaker's trail. No third offer.\"",
                    new[]
                    {
                        C("gold", "Take the gold", "Pragmatic", "done", ending: "bargain_gold"),
                        C("lead", "Take the Speaker's token", "Oath", "done", ending: "bargain_lead"),
                        C("refuse", "Walk away empty-handed", "Mercy", "done", ending: "peace_cool"),
                        C("lie", "Agree while planning slaughter", "Defiance", "done", ending: "bargain_lie"),
                    }),
            };
        }

        static ModernQuestStage[] WaryTree()
        {
            return new[]
            {
                S("open", "Wary Dragonling",
                    "It coils tight against the damp stone, voice a dry hiss. \"Words first, steel after, if we must. Speak the old tongue clearly, or I will assume you came to skin me.\"",
                    new[]
                    {
                        C("lore", "Ask what it fears down here", "Press for Truth", "lore"),
                        C("oath", "Gently invoke the oath", "Oath", "oath"),
                        C("bargain", "Offer mutual survival", "Pragmatic", "bargain"),
                        C("break", "Lunge while it hesitates", "Defiance", "done", ending: "break_truce"),
                    }),
                S("lore", "Wary Dragonling",
                    "\"Alchemists work the lower vaults. They boil tongue-root into draughts that strip dragon-kin of their own names.\" Its slits narrow. \"Put them down, or walk past like the rest.\"",
                    new[]
                    {
                        C("soft", "Promise to leave its nest alone", "Mercy", "done", ending: "peace_lore"),
                        C("oath2", "Swear protection in the old tongue", "Oath", "oath"),
                        C("break2", "Judge its fear as weakness and strike", "Defiance", "done", ending: "break_truce"),
                    }),
                S("oath", "Wary Dragonling",
                    "At the Vincent cadence, its tail uncurls by an inch. \"Blood-friend, then. Take a quiet spark for your veins, and do not make me regret trusting a mortal.\"",
                    new[]
                    {
                        C("accept", "Accept the spark", "Mercy", "done", ending: "oath_bless"),
                        C("lead", "Ask where the Circle hides", "Press for Truth", "done", ending: "oath_lead"),
                        C("break2", "Betray the truce and strike", "Defiance", "done", ending: "break_truce"),
                    }),
                S("bargain", "Wary Dragonling",
                    "\"Pass through without hunting my kin. I can spare stray coin, or whisper where a scale-marked courier drinks in the Bay. Choose carefully.\"",
                    new[]
                    {
                        C("gold", "Take the coin", "Pragmatic", "done", ending: "bargain_gold"),
                        C("lead", "Take the courier rumor", "Oath", "done", ending: "bargain_lead"),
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
                    "It cocks its horned head, testing the air around your cloak. \"Vincent-scented, and sharp around the edges. Do your kind still keep the Speaker's bargain, or only tell tavern tales about it?\"",
                    new[]
                    {
                        C("lore", "Ask what it has overheard", "Press for Truth", "lore"),
                        C("oath", "Answer with the bloodline oath", "Oath", "oath"),
                        C("bargain", "Trade questions for favors", "Pragmatic", "bargain"),
                        C("break", "End the chatter with steel", "Defiance", "done", ending: "break_truce"),
                    }),
                S("lore", "Curious Dragonling",
                    "\"A sealed sanctum below hums like an egg about to split. Whatever sits behind that stone remembers the night the Circle broke.\" It chirps softly. \"I want to see it opened, and so should you.\"",
                    new[]
                    {
                        C("go", "Keep the sanctum in mind", "Pragmatic", "done", ending: "peace_lore"),
                        C("oath2", "Bind yourself with the oath", "Oath", "oath"),
                        C("break2", "Cut the chatter short and attack", "Defiance", "done", ending: "break_truce"),
                    }),
                S("oath", "Curious Dragonling",
                    "The old syllables delight it. \"Words that still taste like hearth-fire! Take a blessing, and a quiet nudge toward the Speaker's unfinished debt.\"",
                    new[]
                    {
                        C("gift", "Accept both gift and lead", "Mercy", "done", ending: "oath_lead"),
                        C("bless", "Accept only the blessing", "Oath", "done", ending: "oath_bless"),
                        C("break2", "Turn on it while it lowers its guard", "Defiance", "done", ending: "break_truce"),
                    }),
                S("bargain", "Curious Dragonling",
                    "\"Keep your blade away from my nestmates. I will pay in bright scraps from the floor, or tell you where a scale-omen is turning heads in town. Fair trade?\"",
                    new[]
                    {
                        C("gold", "Take the bright scraps", "Pragmatic", "done", ending: "bargain_gold"),
                        C("lead", "Take the town omen", "Oath", "done", ending: "bargain_lead"),
                        C("refuse", "Decline and move on", "Mercy", "done", ending: "peace_cool"),
                        C("lie", "Agree with no intent to keep it", "Defiance", "done", ending: "bargain_lie"),
                    }),
            };
        }

        static ModernQuestStage[] BitterTree()
        {
            return new[]
            {
                S("open", "Bitter Dragonling",
                    "Scarred jaws pull back over blackened teeth. \"Vincent. The family that traded eggs for court favors. Speak fast, oath-thief, before I decide your tongue tastes better roasted.\"",
                    new[]
                    {
                        C("lore", "Ask what wound it carries", "Press for Truth", "lore"),
                        C("oath", "Invoke the oath anyway", "Oath", "oath"),
                        C("bargain", "Offer blood-price amends", "Pragmatic", "bargain"),
                        C("break", "Answer hatred with steel", "Defiance", "done", ending: "break_truce"),
                    }),
                S("lore", "Bitter Dragonling",
                    "\"Nobles in the deep rooms bottle our blood for vanity elixirs. Your kind, always your kind.\" Cinders hiss between its fangs. \"Burn their glassware, or crawl back to them.\"",
                    new[]
                    {
                        C("vow", "Vow to wreck their lab", "Mercy", "done", ending: "peace_lore"),
                        C("oath2", "Claim the Speaker's duty anyway", "Oath", "oath"),
                        C("break2", "Refuse its guilt and attack", "Defiance", "done", ending: "break_truce"),
                    }),
                S("oath", "Bitter Dragonling",
                    "The old cadence lands like a slap. For a long heartbeat neither of you breathes. \"Prove it later,\" it mutters. \"Take a bitter edge for now, enough to bleed those who bled us.\"",
                    new[]
                    {
                        C("gift", "Accept the bitter edge", "Pragmatic", "done", ending: "oath_bless"),
                        C("lead", "Ask who leads the Ashborn", "Press for Truth", "done", ending: "oath_lead"),
                        C("break2", "Reject it and strike", "Defiance", "done", ending: "break_truce"),
                    }),
                S("bargain", "Bitter Dragonling",
                    "\"Leave my kin breathing. Take silver stripped from dead hunters, or take a name: Skor-Morn of the Ashborn. He keeps a long ledger of Vincent debts.\"",
                    new[]
                    {
                        C("gold", "Take the hunters' silver", "Pragmatic", "done", ending: "bargain_gold"),
                        C("lead", "Take Skor-Morn's name", "Oath", "done", ending: "bargain_lead"),
                        C("refuse", "Refuse tainted gifts", "Mercy", "done", ending: "peace_cool"),
                        C("lie", "Promise peace while planning slaughter", "Defiance", "done", ending: "bargain_lie"),
                    }),
            };
        }

        #endregion

        /// <summary>Dungeon-flavor lore line keyed by a simple hash (dungeon name / map id).</summary>
        public static string DungeonLoreLine(int seed)
        {
            string[] lines =
            {
                "Somewhere deeper in, a hunter-mage cages brood-memories in cold iron.",
                "A knight-captain below wears shed dragon-scale like stolen war spoils.",
                "Alchemists in the lower vaults boil tongue-root into forgetting draughts.",
                "A sealed sanctum below hums like an egg about to split.",
                "Noble patrons bottle dragon blood for longevity in a hidden cellar lab.",
                "Something old and patient lies coiled near the dungeon heart.",
            };
            int i = System.Math.Abs(seed) % lines.Length;
            return lines[i];
        }
    }
}
