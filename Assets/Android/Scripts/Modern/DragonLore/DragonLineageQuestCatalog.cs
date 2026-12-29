// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using DaggerfallConnect;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Six-chapter Dragon-Speaker Lineage arc for Jacari Vincent: morally gray choices,
    /// persistent flags via ModernQuestArcState.Choices, climax one-hand Long Blade reward.
    /// </summary>
    public static class DragonLineageQuestCatalog
    {
        public const string ArcId = "dragon_speaker_lineage";
        public const string RewardWeaponId = "oathscale_edge";

        public static ModernQuestArc BuildArc()
        {
            return new ModernQuestArc
            {
                Id = ArcId,
                Title = "The Dragon-Speaker's Oath",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.RareDiscovery,
                HookToast = "A low, furnace-warm syllable settles behind your eyes. Vincent blood still remembers the old tongue.",
                IntroStageId = "dsl1",
                Stages = new ModernQuestStage[]
                {
                    // Chapter 1
                    S("dsl1", "Ash on the Tongue",
                        "A hooded stranger with faint scale-scars along their collarbone stops you in the wind, speaking in a cadence that makes the hair on your arms lift. \"Vincent blood,\" they rasp. \"The Circle is splitting down the middle. The Keepers want the old oath renewed; the Ashborn want it burned to cinders. Both will come looking for you.\"",
                        "Weigh the Speaker's call",
                        new[]
                        {
                            C("accept_call", "Answer the call and uncover the truth", "Oath", "dsl2"),
                            C("demand_proof", "Demand proof before pledging anything", "Press for Truth", "dsl2"),
                            C("keep_distance", "Keep your distance and watch both factions", "Pragmatic", "dsl2"),
                        }),

                    // Chapter 2
                    S("dsl2", "Ledgers of Scale",
                        "Dusty municipal rolls and guarded guild rumors agree on one ugly entry: your ancestors swore to shelter dragon-kin across the Bay, then traded hatchling safety for royal favor. The Circle fractured the night the first clutch disappeared from its stone roost.",
                        "Investigate the Vincent pact at a Library",
                        new[]
                        {
                            C("seek_keepers", "Seek the Keepers to mend the oath", "Mercy", "dsl3"),
                            C("seek_ashborn", "Seek the Ashborn to burn the old lie", "Defiance", "dsl3"),
                            C("play_both", "Play both factions for leverage", "Pragmatic", "dsl3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Library,
                        requireTalkNpc: true,
                        objectiveReadyToast: "The old fracture is clear on the parchment. Decide whose truth you carry into the dark."),

                    // Chapter 3
                    S("dsl3", "The Blood Price",
                        "Deep in a soot-blackened vault you unearth a warm shard of Pact-Stone beside a water-stained ledger. One margin note is written in an unmistakable Vincent hand: \"One clutch spared the blade; three promised to the Mages Guild.\" Neither side ever walked away clean.",
                        "Recover the Pact-Stone shard in a dungeon",
                        new[]
                        {
                            C("confess_shame", "Confess your family's shame aloud", "Mercy", "dsl4_confess", factions: FD(3, 0, -3, 3, -2)),
                            C("justify_bargain", "Defend the bargain as hard survival", "Pragmatic", "dsl4_justify", factions: FD(0, 0, 3, -2, 2)),
                            C("hide_ledger", "Conceal the ledger and keep the shard", "Defiance", "dsl4_hide", factions: FD(-2, 2, 0, -3, 4)),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "The shard warms against your palm. The Circle will know what you chose before dawn."),

                    // Chapter 4 variants (prior choice reshapes the Twin Voices)
                    S("dsl4_confess", "Twin Voices: After Confession",
                        "Vaelith lowers his hood, voice quieter than before. \"Shame is the first honest coin a mortal spends.\" Skor-Morn spits into the dust, calling guilt without fire cheap theater. Your confession warms the Keepers toward you, yet the Ashborn still hold out a harsher reckoning.",
                        "Meet the Twin Voices after nightfall",
                        new[]
                        {
                            C("side_keepers", "Stand with Vaelith and the Keepers", "Mercy", "dsl5_keepers", factions: FD(2, 0, 2, 4, -2)),
                            C("side_ashborn", "Stand with Skor-Morn and the Ashborn", "Defiance", "dsl5_ash", factions: FD(2, 0, -4, -2, 4)),
                            C("third_path", "Refuse both Circles and walk alone", "Pragmatic", "dsl5_third", factions: FD(3, 2, 0, 2, 0)),
                        },
                        requireTalkNpc: true, requireNight: true,
                        objectiveReadyToast: "The night air tastes of woodsmoke and ozone. The Twin Voices wait for your word."),
                    S("dsl4_justify", "Twin Voices: After Justification",
                        "Skor-Morn barks a dry laugh. \"Survival. Always the favorite word of thieves and kings.\" Vaelith looks at you as though measuring a merchant in a Speaker's coat. Your defense buys grudging respect from the Ashborn while turning the Keepers cold.",
                        "Meet the Twin Voices after nightfall",
                        new[]
                        {
                            C("side_keepers", "Stand with Vaelith and the Keepers", "Mercy", "dsl5_keepers", factions: FD(2, 0, 2, 4, -2)),
                            C("side_ashborn", "Stand with Skor-Morn and the Ashborn", "Defiance", "dsl5_ash", factions: FD(2, 0, -4, -2, 4)),
                            C("third_path", "Refuse both Circles and walk alone", "Pragmatic", "dsl5_third", factions: FD(3, 2, 0, 2, 0)),
                        },
                        requireTalkNpc: true, requireNight: true,
                        objectiveReadyToast: "The night air tastes of woodsmoke and ozone. The Twin Voices wait for your word."),
                    S("dsl4_hide", "Twin Voices: After the Hidden Ledger",
                        "Neither envoy trusts your silence. Vaelith's courtesy turns brittle, and Skor-Morn's smile sharpens like a whetstone. Someone already copied the pages you tucked away, which means the traitor inside the Circle is a step ahead of you.",
                        "Meet the Twin Voices after nightfall",
                        new[]
                        {
                            C("side_keepers", "Stand with Vaelith anyway", "Mercy", "dsl5_keepers", factions: FD(2, 0, 2, 4, -2)),
                            C("side_ashborn", "Stand with Skor-Morn anyway", "Defiance", "dsl5_ash", factions: FD(2, 0, -4, -2, 4)),
                            C("third_path", "Refuse both and hunt the copyist", "Pragmatic", "dsl5_third", factions: FD(3, 2, 0, 2, 0)),
                        },
                        requireTalkNpc: true, requireNight: true,
                        objectiveReadyToast: "The night air tastes of woodsmoke and ozone. The Twin Voices wait for your word."),

                    // Chapter 5 variants
                    S("dsl5_keepers", "Rot in the Nest",
                        "You catch Vaelith's own lieutenant trading nest coordinates to noble trophy-hunters in exchange for a landed title. The Keepers' fragile peace was rotting from inside. The turncoat kneels among shed scales, bruised, guilty, and still full of names.",
                        "Clear the nest and judge the Keeper traitor",
                        new[]
                        {
                            C("spare_traitor", "Spare them and bind them to make amends", "Mercy", "dsl6_keepers"),
                            C("execute_traitor", "Execute them and cut out the rot", "Defiance", "dsl6_keepers"),
                            C("use_traitor", "Use them as bait to draw out the hunters", "Pragmatic", "dsl6_keepers"),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 4,
                        objectiveReadyToast: "Blood and cracked scales stain the cavern floor. The traitor's fate rests with you."),
                    S("dsl5_ash", "Ashes for Sale",
                        "Skor-Morn's own torch-bearer sold brood roosts to the very lords the Ashborn swore to topple. Even revolution keeps a price list. The traitor kneels in gray soot, waiting to see whether your justice runs hotter than theirs.",
                        "Clear the camp and judge the Ashborn traitor",
                        new[]
                        {
                            C("spare_traitor", "Spare them and bind them to make amends", "Mercy", "dsl6_ash"),
                            C("execute_traitor", "Execute them and cut out the rot", "Defiance", "dsl6_ash"),
                            C("use_traitor", "Use them as bait to draw out the hunters", "Pragmatic", "dsl6_ash"),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 4,
                        objectiveReadyToast: "Blood and cracked scales stain the cavern floor. The traitor's fate rests with you."),
                    S("dsl5_third", "The Messenger's Mask",
                        "The scale-marked courier who first hailed you on the road was playing both Keepers and Ashborn for silver from outside buyers. Every ambush was staged. They kneel at blade-point now, smiling like someone who still expects to bargain.",
                        "Corner and judge the double agent",
                        new[]
                        {
                            C("spare_traitor", "Spare them and wring out every buyer's name", "Mercy", "dsl6_third"),
                            C("execute_traitor", "Execute them and sever the strings", "Defiance", "dsl6_third"),
                            C("use_traitor", "Use them as bait to corner both Circles", "Pragmatic", "dsl6_third"),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 4,
                        objectiveReadyToast: "Blood and cracked scales stain the cavern floor. The traitor's fate rests with you."),

                    // Chapter 6 climax variants
                    S("dsl6_keepers", "Oathscale Forge: Keeper Path",
                        "Vaelith braces the ancient heart-forge open while hunters hammer at the sanctum doors. Renew the Vincent oath and Oathscale is tempered in steady flame, or seize the hearth for yourself and become everything your line feared.",
                        "Decide the pact's fate and claim Oathscale",
                        new[]
                        {
                            C("end_renew", "Renew the oath and forge Oathscale in peace", "Mercy", "done",
                                ending: "oath_renewed", weapon: RewardWeaponId, title: "Dragon-Speaker of the Bay", rep: 12, factions: FD(8, 2, 8, 10, -6, true)),
                            C("end_broker", "Split the stone to broker a harder truce", "Pragmatic", "done",
                                ending: "scales_between", weapon: RewardWeaponId, title: "Scales-Between", rep: 5, factions: FD(6, 4, 4, 4, 2, true)),
                            C("end_dark", "Seize the forge and break Vaelith's trust", "Defiance", "done",
                                ending: "blood_betrayed", weapon: RewardWeaponId, title: "Oath-Thief", rep: -12, factions: FD(-8, 2, -8, -10, 12, true)),
                        }),
                    S("dsl6_ash", "Oathscale Forge: Ashborn Path",
                        "Skor-Morn feeds shattered Pact-Stone into the coals until the chamber roars white-hot. Burn the old hypocrisy to the roots and carry ash as honesty, or pull back toward a truce the Ashborn will never forgive.",
                        "Decide the pact's fate and claim Oathscale",
                        new[]
                        {
                            C("end_ash", "Burn the pact and forge Oathscale in ash", "Defiance", "done",
                                ending: "ash_covenant", weapon: RewardWeaponId, title: "Ash-Tongued Vincent", rep: -4, factions: FD(4, -2, -8, -6, 8, true)),
                            C("end_broker", "Split the stone and force a ceasefire", "Pragmatic", "done",
                                ending: "scales_between", weapon: RewardWeaponId, title: "Scales-Between", rep: 5, factions: FD(6, 2, 2, 4, 2, true)),
                            C("end_dark", "Seize the forge and betray the Ashborn too", "Defiance", "done",
                                ending: "blood_betrayed", weapon: RewardWeaponId, title: "Oath-Thief", rep: -12, factions: FD(-8, 2, -8, -10, 12, true)),
                        }),
                    S("dsl6_third", "Oathscale Forge: Third Path",
                        "Both Circles pour into the forge chamber with steel bared. You stand between them holding a stolen ledger and a turncoat's map. Split the Pact-Stone into a Speaker's blade, or claim the hearth alone and let the Bay choke on its own myths.",
                        "Decide the pact's fate and claim Oathscale",
                        new[]
                        {
                            C("end_broker", "Split the stone and bind both Circles to truce", "Pragmatic", "done",
                                ending: "scales_between", weapon: RewardWeaponId, title: "Scales-Between", rep: 6, factions: FD(8, 4, 4, 6, 0, true)),
                            C("end_renew", "Force a renewed oath on your own terms", "Mercy", "done",
                                ending: "oath_renewed", weapon: RewardWeaponId, title: "Dragon-Speaker of the Bay", rep: 8, factions: FD(6, 2, 6, 8, -3, true)),
                            C("end_ash", "Let the Ashborn burn what remains", "Defiance", "done",
                                ending: "ash_covenant", weapon: RewardWeaponId, title: "Ash-Tongued Vincent", rep: -2, factions: FD(-4, 0, 4, -4, 4, true)),
                            C("end_dark", "Seize the forge for yourself alone", "Defiance", "done",
                                ending: "blood_betrayed", weapon: RewardWeaponId, title: "Oath-Thief", rep: -12, factions: FD(-8, 2, -8, -10, 12, true)),
                        }),
                }
            };
        }

        static ModernQuestChoice C(string id, string label, string tone, string next, string ending = null, string weapon = null, string title = null, int rep = 0, FactionRepProfile factions = default(FactionRepProfile))
        {
            return new ModernQuestChoice
            {
                Id = id,
                Label = label,
                Tone = tone,
                NextStage = next,
                EndingId = ending,
                RewardWeaponId = weapon,
                WorldTitle = title,
                RepDelta = rep,
                FactionDeltas = factions,
            };
        }

        /// <summary>Shorthand for authored (C, M, N, S, U) faction tradeoffs.</summary>
        static FactionRepProfile FD(int c, int m, int n, int s, int u, bool bayWide = false)
        {
            return ModernFactionStanding.Profile(c, m, n, s, u, bayWide);
        }

        static ModernQuestStage S(
            string id,
            string title,
            string body,
            string pin,
            ModernQuestChoice[] choices,
            bool combat = false,
            bool requiresDungeon = false,
            int requiredFoes = 0,
            string objectiveReadyToast = null,
            DFLocation.BuildingTypes requiredBuilding = DFLocation.BuildingTypes.None,
            bool requireTalkNpc = false,
            bool requireNight = false)
        {
            return new ModernQuestStage
            {
                Id = id,
                Title = title,
                Body = body,
                PinText = pin,
                Choices = choices,
                IsCombatHint = combat,
                IsDungeonHint = requiresDungeon,
                RequiresDungeon = requiresDungeon,
                RequiredFoes = requiredFoes,
                ObjectiveReadyToast = objectiveReadyToast,
                RequiredBuilding = requiredBuilding,
                RequireTalkNpc = requireTalkNpc,
                RequireNight = requireNight,
            };
        }
    }
}
