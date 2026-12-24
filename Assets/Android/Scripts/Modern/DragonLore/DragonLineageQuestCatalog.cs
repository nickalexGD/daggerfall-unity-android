// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using DaggerfallConnect;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Six-chapter Dragon-Speaker Lineage arc for Jacari Vincent — Witcher-style gray choices,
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
                HookToast = "A scale-warm word settles behind your eyes — the Vincent blood remembers dragons.",
                IntroStageId = "dsl1",
                Stages = new ModernQuestStage[]
                {
                    // ── Chapter 1 ──────────────────────────────────────────────
                    S("dsl1", "Ash on the Tongue",
                        "A scale-marked stranger finds you — or a dragonling names you first. \"Vincent blood,\" they rasp. \"The Circle is cracking. Keepers want the old oath. Ashborn want it burned. Both will ask for you.\"",
                        "Weigh the Speaker's call",
                        new[]
                        {
                            C("accept_call", "Accept the call — find the truth", "Oath", "dsl2"),
                            C("demand_proof", "Demand proof before any oath", "Press for Truth", "dsl2"),
                            C("keep_distance", "Keep distance — watch both sides", "Pragmatic", "dsl2"),
                        }),

                    // ── Chapter 2 ──────────────────────────────────────────────
                    S("dsl2", "Ledgers of Scale",
                        "Town archives and guild whispers agree on one ugly line: your ancestors swore to shield dragon-kin… then traded hatchling safety for court favor. The Circle split the night the first egg went missing.",
                        "Research the Vincent pact",
                        new[]
                        {
                            C("seek_keepers", "Seek the Keepers — renew the oath", "Mercy", "dsl3"),
                            C("seek_ashborn", "Seek the Ashborn — burn the lie", "Defiance", "dsl3"),
                            C("play_both", "Play both sides for leverage", "Pragmatic", "dsl3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Library,
                        requireTalkNpc: true,
                        objectiveReadyToast: "The pact's fracture is plain — choose whose truth you carry into the deeps."),

                    // ── Chapter 3 ──────────────────────────────────────────────
                    S("dsl3", "The Blood Price",
                        "In a dragon-stained dungeon you find a Pact-Stone shard and a ledger of names. One entry is a Vincent hand: \"One clutch spared the blade — three promised to the Mage's Guild.\" Neither side was ever clean.",
                        "Recover the Pact-Stone shard",
                        new[]
                        {
                            C("confess_shame", "Confess the shame aloud", "Mercy", "dsl4_confess"),
                            C("justify_bargain", "Justify the bargain as survival", "Pragmatic", "dsl4_justify"),
                            C("hide_ledger", "Hide the ledger — keep the shard", "Defiance", "dsl4_hide"),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "The shard hums against your palm — the Circle will smell what you choose next."),

                    // ── Chapter 4 variants (prior choice reshapes the Twin Voices) ──
                    S("dsl4_confess", "Twin Voices — After Confession",
                        "Vaelith softens: \"Shame is a kind of honesty.\" Skor-Morn sneers that guilt without fire is theater. Both know you confessed — trust tilts toward the Keepers, but the Ashborn still offer a harsher absolution.",
                        "Choose a Circle — or neither",
                        new[]
                        {
                            C("side_keepers", "Side with Vaelith / the Keepers", "Mercy", "dsl5_keepers"),
                            C("side_ashborn", "Side with Skor-Morn / the Ashborn", "Defiance", "dsl5_ash"),
                            C("third_path", "Refuse both — walk the third path", "Pragmatic", "dsl5_third"),
                        },
                        requireTalkNpc: true, requireNight: true,
                        objectiveReadyToast: "Night air tastes of ash and ozone — the Twin Voices await your answer."),
                    S("dsl4_justify", "Twin Voices — After Justification",
                        "Skor-Morn laughs without joy: \"Survival. Always the mortal word.\" Vaelith hears a merchant in a Speaker's coat. Your justification makes the Ashborn warmer — and the Keepers colder.",
                        "Choose a Circle — or neither",
                        new[]
                        {
                            C("side_keepers", "Side with Vaelith / the Keepers", "Mercy", "dsl5_keepers"),
                            C("side_ashborn", "Side with Skor-Morn / the Ashborn", "Defiance", "dsl5_ash"),
                            C("third_path", "Refuse both — walk the third path", "Pragmatic", "dsl5_third"),
                        },
                        requireTalkNpc: true, requireNight: true,
                        objectiveReadyToast: "Night air tastes of ash and ozone — the Twin Voices await your answer."),
                    S("dsl4_hide", "Twin Voices — After the Hidden Ledger",
                        "Neither trusts your silence. Vaelith's courtesy thins. Skor-Morn's smile sharpens. Someone already copied the ledger you hid — the traitor is ahead of you.",
                        "Choose a Circle — or neither",
                        new[]
                        {
                            C("side_keepers", "Side with Vaelith anyway", "Mercy", "dsl5_keepers"),
                            C("side_ashborn", "Side with Skor-Morn anyway", "Defiance", "dsl5_ash"),
                            C("third_path", "Refuse both — hunt the copyist", "Pragmatic", "dsl5_third"),
                        },
                        requireTalkNpc: true, requireNight: true,
                        objectiveReadyToast: "Night air tastes of ash and ozone — the Twin Voices await your answer."),

                    // ── Chapter 5 variants ─────────────────────────────────────
                    S("dsl5_keepers", "Betrayal in the Keeper Nest",
                        "Vaelith's lieutenant sells the nest to noble hunters for a title. The Keepers' peace was rotting from within. The traitor kneels in shed scales, still useful, still guilty.",
                        "Judge the Keeper traitor",
                        new[]
                        {
                            C("spare_traitor", "Spare them — bind them to amends", "Mercy", "dsl6_keepers"),
                            C("execute_traitor", "Execute them — end the rot", "Defiance", "dsl6_keepers"),
                            C("use_traitor", "Use them as bait for the hunters", "Pragmatic", "dsl6_keepers"),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 4,
                        objectiveReadyToast: "Blood and broken scales mark the nest — the traitor's fate is yours."),
                    S("dsl5_ash", "Betrayal in the Ashborn Camp",
                        "Skor-Morn's torch-bearer sold brood locations to the same nobles the Ashborn swore to burn. Revolution with a price list. The traitor kneels, ash on their lips.",
                        "Judge the Ashborn traitor",
                        new[]
                        {
                            C("spare_traitor", "Spare them — bind them to amends", "Mercy", "dsl6_ash"),
                            C("execute_traitor", "Execute them — end the rot", "Defiance", "dsl6_ash"),
                            C("use_traitor", "Use them as bait for the hunters", "Pragmatic", "dsl6_ash"),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 4,
                        objectiveReadyToast: "Blood and broken scales mark the nest — the traitor's fate is yours."),
                    S("dsl5_third", "The Messenger's Mask",
                        "The scale-marked messenger who started your trail played Keepers and Ashborn for coin. Both Circles were bait. They kneel now, smiling like someone who still has a buyer.",
                        "Judge the double agent",
                        new[]
                        {
                            C("spare_traitor", "Spare them — squeeze every name", "Mercy", "dsl6_third"),
                            C("execute_traitor", "Execute them — cut the string", "Defiance", "dsl6_third"),
                            C("use_traitor", "Use them as bait for both Circles", "Pragmatic", "dsl6_third"),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 4,
                        objectiveReadyToast: "Blood and broken scales mark the nest — the traitor's fate is yours."),

                    // ── Chapter 6 climax variants ──────────────────────────────
                    S("dsl6_keepers", "Oathscale Forge — Keeper Path",
                        "Vaelith holds the heart-forge open. Hunters crash the sanctum. Renew the oath and Oathscale is born in peace — or seize the fire and become what your ancestors feared.",
                        "Decide the pact's fate — claim Oathscale",
                        new[]
                        {
                            C("end_renew", "Renew the oath — forge Oathscale in peace", "Mercy", "done",
                                ending: "oath_renewed", weapon: RewardWeaponId, title: "Dragon-Speaker of the Bay", rep: 12),
                            C("end_broker", "Split the stone — broker a harder peace", "Pragmatic", "done",
                                ending: "scales_between", weapon: RewardWeaponId, title: "Scales-Between", rep: 5),
                            C("end_dark", "Seize the forge — damn Vaelith's trust", "Defiance", "done",
                                ending: "blood_betrayed", weapon: RewardWeaponId, title: "Oath-Thief", rep: -12),
                        }),
                    S("dsl6_ash", "Oathscale Forge — Ashborn Path",
                        "Skor-Morn feeds the forge with broken Pact-Stone. Burn the lie and wear ash as honesty — or flinch back toward an oath the Ashborn will never forgive.",
                        "Decide the pact's fate — claim Oathscale",
                        new[]
                        {
                            C("end_ash", "Burn the pact — forge Oathscale in ash", "Defiance", "done",
                                ending: "ash_covenant", weapon: RewardWeaponId, title: "Ash-Tongued Vincent", rep: -4),
                            C("end_broker", "Split the stone — force a ceasefire", "Pragmatic", "done",
                                ending: "scales_between", weapon: RewardWeaponId, title: "Scales-Between", rep: 5),
                            C("end_dark", "Seize the forge — betray the Ashborn too", "Defiance", "done",
                                ending: "blood_betrayed", weapon: RewardWeaponId, title: "Oath-Thief", rep: -12),
                        }),
                    S("dsl6_third", "Oathscale Forge — Third Path",
                        "Both Circles arrive armed. You stand between them with a stolen ledger and a traitor’s map. Split the stone into a Speaker's edge — or take the forge alone and let the Bay burn its own myths.",
                        "Decide the pact's fate — claim Oathscale",
                        new[]
                        {
                            C("end_broker", "Split the stone — broker both Circles", "Pragmatic", "done",
                                ending: "scales_between", weapon: RewardWeaponId, title: "Scales-Between", rep: 6),
                            C("end_renew", "Force a renewed oath anyway", "Mercy", "done",
                                ending: "oath_renewed", weapon: RewardWeaponId, title: "Dragon-Speaker of the Bay", rep: 8),
                            C("end_ash", "Let the Ashborn burn the rest", "Defiance", "done",
                                ending: "ash_covenant", weapon: RewardWeaponId, title: "Ash-Tongued Vincent", rep: -2),
                            C("end_dark", "Seize the forge alone", "Defiance", "done",
                                ending: "blood_betrayed", weapon: RewardWeaponId, title: "Oath-Thief", rep: -12),
                        }),
                }
            };
        }

        static ModernQuestChoice C(string id, string label, string tone, string next, string ending = null, string weapon = null, string title = null, int rep = 0)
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
            };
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
