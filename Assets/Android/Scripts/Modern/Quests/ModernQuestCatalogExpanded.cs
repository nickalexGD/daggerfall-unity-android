// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using DaggerfallConnect;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Living Iliac Bay expansion: 5 medium regional arcs + 10 small legend-builders.
    /// Partial of ModernQuestCatalog so C/S helpers stay shared.
    /// </summary>
    public static partial class ModernQuestCatalog
    {
        static void AppendExpandedArcs(List<ModernQuestArc> list)
        {
            list.Add(BuildAlchemistFeud());
            list.Add(BuildMidnightTaken());
            list.Add(BuildForgedHeir());
            list.Add(BuildSmugglersCellar());
            list.Add(BuildSingingAnvil());
            list.Add(BuildLostLocket());
            list.Add(BuildCursedLedger());
            list.Add(BuildStrayFamiliar());
            list.Add(BuildRiggedBrawl());
            list.Add(BuildSleepwalkerBell());
            list.Add(BuildPoisonedWell());
            list.Add(BuildClockworkBird());
            list.Add(BuildBountyOnAGhost());
            list.Add(BuildStolenGrimoire());
            list.Add(BuildLuckyDice());
        }

        #region Medium 1: Alchemist Feud

        static ModernQuestArc BuildAlchemistFeud()
        {
            return new ModernQuestArc
            {
                Id = "alchemist_feud",
                Title = "The Emerald Rivalry",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "Two apothecary signs creak across one narrow lane, and the cobbles between them reek of bitter alchemy.",
                IntroStageId = "af1",
                Stages = new ModernQuestStage[]
                {
                    S("af1", "Bitter Phials",
                        "Master Corvin swears his rival Vessa lifted his formula for volatile emerald distillate. Vessa counters that Corvin bribed an apprentice to crack her copper coils. The lane between their doors smells of scorched sugar and sour spite.",
                        "Visit an alchemist shop",
                        new[]
                        {
                            C("hear_c", "Hear Corvin's side of the feud", "Press for Truth", "af2"),
                            C("hear_v", "Hear Vessa's side of the feud", "Press for Truth", "af2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Alchemist,
                        objectiveReadyToast: "Glassware clinks behind the counter as one of the rivals finally speaks."),
                    S("af2", "Street Whispers",
                        "Neighbors saw a hooded porter carrying stoppered jars into an ordinary townhouse past midnight. Both apothecaries deny hiring a runner, though both admit the green distillate can eat through iron locks or human lungs.",
                        "Question locals and check a nearby house",
                        new[]
                        {
                            C("raid", "Break into the cellar yourself", "Defiance", "af3"),
                            C("warn", "Alert the town watch first", "Mercy", "af3"),
                        },
                        requireTalkNpc: true, requireAnyHouse: true,
                        objectiveReadyToast: "A cellar hatch leaks thin green vapor. The sabotage has an address."),
                    S("af3", "Choose the Still",
                        "Inside the cellar sit forged wax labels, twin notebooks, and a third set of ledgers belonging to a local fence who has been skimming both shops for months. Corvin and Vessa arrive breathless behind you, each begging to see the other ruined.",
                        "Settle the apothecaries' feud",
                        new[]
                        {
                            C("end_corvin", "Back Corvin and expose Vessa's shortcuts", "Pragmatic", "done",
                                ending: "af_corvin", title: "Still-Arbiter", rep: 4),
                            C("end_vessa", "Back Vessa and expose Corvin's sabotage", "Mercy", "done",
                                ending: "af_vessa", title: "Phial-Keeper", rep: 4),
                            C("end_expose", "Expose the fence and leave both shops standing", "Defiance", "done",
                                ending: "af_expose", title: "Alley Witness", rep: 7),
                        }),
                }
            };
        }

        #endregion

        #region Medium 2: Midnight Taken

        static ModernQuestArc BuildMidnightTaken()
        {
            return new ModernQuestArc
            {
                Id = "midnight_taken",
                Title = "Taken at the Twelfth Bell",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.NightWalk,
                HookToast = "Empty boots sit neatly beside the plaza well. Something is thinning this town after midnight.",
                IntroStageId = "mt1",
                Stages = new ModernQuestStage[]
                {
                    S("mt1", "Empty Boots",
                        "Night watchmen keep finding boots, wedding bands, and unlatched doors, never a body. Every disappearance happens after the twelfth bell. When you ask in daylight, shopkeepers glance at their shutters and change the subject.",
                        "Walk the town streets after nightfall",
                        new[]
                        {
                            C("patrol", "Patrol the lanes until the twelfth bell", "Defiance", "mt2"),
                            C("ask", "Press nervous locals for what they saw", "Press for Truth", "mt2"),
                        },
                        requireNight: true,
                        objectiveReadyToast: "Midnight settles over the roofs. A single candle flickers in a house that should be dark."),
                    S("mt2", "Soft Knock",
                        "A trembling neighbor finally leans through a crack in the shutter: low chanting rises from beneath an ordinary townhouse down the lane, and the hooded men who enter smell of damp lime and cellar mold.",
                        "Question the fleeing witnesses at the Wayfarer Refugee Caravan and inspect their camp clues.",
                        new[]
                        {
                            C("enter", "Force the cellar latch at once", "Defiance", "mt3"),
                            C("listen", "Listen at the floorboards before going down", "Pragmatic", "mt3"),
                        },
                        objectiveReadyToast: "Caravan testimony gathered. Ready to track the kidnappers.",
                        setPieceId: "qsp_refugee_caravan",
                        setPieceSiteName: "Wayfarer Refugee Caravan",
                        setPieceNpcName: "Caravan Elder Tovin",
                        setPieceNpcLine: "They knocked softly at the twelfth bell and took two of our young drivers. My witness by the cart saw which road their lantern-bearers took.",
                        setPieceClueLines: new[] {
                            "Torn Travel Writ: Waxed with pale tallow that smells of cellar damp and crushed nightshade.",
                            "Bootprint Ledger: Heavy iron-shod tracks leading north from the wagon circle toward old ruins."
                        }),
                    S("mt3", "Cult Below",
                        "The steps drop into a wet subterranean shrine lit by tallow stubs. Bound townsfolk mutter behind an iron grate while a masked celebrant turns, offering you a robe in the circle or a shallow trench beside the missing.",
                        "Clear the cult shrine in a dungeon",
                        new[]
                        {
                            C("end_break", "Shatter the circle and free the captives", "Mercy", "done",
                                ending: "mt_free", title: "Bell-Breaker", rep: 9),
                            C("end_hunt", "Run the celebrant down into the dark", "Defiance", "done",
                                ending: "mt_hunt", weapon: "vespers_edge", title: "Mask-Hunter", rep: 6),
                            C("end_infil", "Take a robe to learn their patron's name", "Pragmatic", "done",
                                ending: "mt_infil", title: "Twelfth Shadow", rep: -2),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "The chanting dies with the cultists. The shrine waits on your judgment."),
                }
            };
        }

        #endregion

        #region Medium 3: Forged Heir

        static ModernQuestArc BuildForgedHeir()
        {
            return new ModernQuestArc
            {
                Id = "forged_heir",
                Title = "The Ghost-Signed Deed",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A land deed bearing a dead nobleman's wax seal is making the rounds, and the true heir is running out of time.",
                IntroStageId = "fh1",
                Stages = new ModernQuestStage[]
                {
                    S("fh1", "Ink From a Grave",
                        "A junior clerk sweats over an estate deed whose flourish matches a buried lord's hand down to the last blot. Meanwhile, a smiling newcomer spends borrowed silver as though the manor were already his. Old local records may still hold the genuine line.",
                        "Search a bookseller's records",
                        new[]
                        {
                            C("books", "Combing through the back-shelf records", "Press for Truth", "fh2"),
                            C("bribe", "Slip coin to a clerk for the original draft", "Pragmatic", "fh2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Bookseller,
                        objectiveReadyToast: "A faded draft names a different heir and marks an old family crypt."),
                    S("fh2", "Countersign",
                        "The bank's vault copy and the court seal do not match. Someone cut the witness leaf out of the binding and glued a fresh one in its place. A vault key and a crypt survey share the same smear of dark red wax.",
                        "Inspect the records at a bank",
                        new[]
                        {
                            C("palace", "Confront the steward over the swapped leaf", "Defiance", "fh3"),
                            C("bank", "Follow the vault seal straight to the crypt", "Pragmatic", "fh3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Bank,
                        objectiveReadyToast: "The ledgers and wax seals align. The last witness waits in the family crypt."),
                    S("fh3", "Crypt Witness",
                        "Inside the damp family vault, a restless ancestor still remembers whose hand held the quill. Before the spirit finishes speaking, the false heir's hired men push down the stairs with torches and oil.",
                        "Defend the crypt and settle the inheritance",
                        new[]
                        {
                            C("end_true", "Restore the estate to the true heir", "Mercy", "done",
                                ending: "fh_true", weapon: "heirs_legacy", title: "Deed-Mender", rep: 8),
                            C("end_sell", "Sell the proof to whoever bids highest", "Pragmatic", "done",
                                ending: "fh_sell", title: "Ink Broker", rep: -6),
                            C("end_ghost", "Let the bound spirit name its own successor", "Press for Truth", "done",
                                ending: "fh_ghost", armor: "amulet_of_hollow_vigil", title: "Crypt Arbiter", rep: 5),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "The hired blades are down. The crypt's verdict is yours to deliver."),
                }
            };
        }

        #endregion

        #region Medium 4: Smugglers' Cellar

        static ModernQuestArc BuildSmugglersCellar()
        {
            return new ModernQuestArc
            {
                Id = "smugglers_cellar",
                Title = "The Quiet House Tunnel",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.CityHappening,
                HookToast = "Harbor fog smells of brine and temple myrrh. Cursed freight is moving through an ordinary cellar.",
                IntroStageId = "sc1",
                Stages = new ModernQuestStage[]
                {
                    S("sc1", "Brine and Incense",
                        "Dockhands mutter about unmarked crates that hum after dark. Both a pawnbroker and a dry-goods merchant recently sold 'lucky' charms that later shrieked in their buyers' pockets. Someone is moving cursed relics straight under the town walls.",
                        "Ask locals and inspect a pawnshop",
                        new[]
                        {
                            C("pawn", "Press the pawnbroker on his supplier", "Press for Truth", "sc2"),
                            C("store", "Trace the freight marks in the shop ledger", "Pragmatic", "sc2"),
                        },
                        requireTalkNpc: true, requiredBuilding: DFLocation.BuildingTypes.PawnShop,
                        objectiveReadyToast: "A smudged ledger entry points to an unmarked residence after dark."),
                    S("sc2", "House After Dark",
                        "By daylight the townhouse looks abandoned. Past sundown, fresh bootprints in spilled flour lead straight to a bolted cellar hatch and the cold salt-stink of a sea tunnel.",
                        "Enter a house after nightfall",
                        new[]
                        {
                            C("drop", "Climb straight down into the tunnel", "Defiance", "sc3"),
                            C("mark", "Chalk the hatch for the watch, then go down", "Mercy", "sc3"),
                        },
                        requireAnyHouse: true, requireNight: true,
                        objectiveReadyToast: "The cellar hatch groans open onto a smugglers' road into the deep."),
                    S("sc3", "Cursed Freight",
                        "The tunnel widens into a subterranean staging room stacked with humming bronze idols, wax-sealed urns, and nervous sellswords. Their captain lowers his blade just enough to offer you a quiet share of the fog trade.",
                        "Track the cursed shipment to the Smuggler Ruined River-Cove, inspect the cargo crates, and parley with the broker.",
                        new[]
                        {
                            C("end_burn", "Torch the cursed freight and spare the porters", "Mercy", "done",
                                ending: "sc_burn", title: "Fog-Cutter", rep: 7),
                            C("end_seize", "Claim a relic from the crates for yourself", "Pragmatic", "done",
                                ending: "sc_seize", weapon: "court_of_venom", title: "Quiet Importer", rep: -4),
                            C("end_crush", "Break the entire ring without mercy", "Defiance", "done",
                                ending: "sc_crush", title: "Tunnel-Breaker", rep: 9),
                        },
                        objectiveReadyToast: "Cursed freight verified. Decide its fate with the broker.",
                        setPieceId: "qsp_smuggler_rendezvous",
                        setPieceSiteName: "Smuggler Ruined River-Cove",
                        setPieceNpcName: "Cove Broker Renn",
                        setPieceNpcLine: "I haul silk and salt, not whispering reliquaries. The crates are humming under the arches -- inspect them yourself and tell me how we get rid of this freight.",
                        setPieceClueLines: new[] {
                            "Waterproof Manifest: Shows the cargo was rerouted three times to hide the temple it came from.",
                            "Cursed Strongbox: Cold brine beads on the iron lock despite the dry air."
                        }),
                }
            };
        }

        #endregion

        #region Medium 5: Singing Anvil

        static ModernQuestArc BuildSingingAnvil()
        {
            return new ModernQuestArc
            {
                Id = "singing_anvil",
                Title = "The Singing Anvil",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A smithy's anvil rings out after closing. Stolen soul-iron still answers the hammer.",
                IntroStageId = "sa1",
                Stages = new ModernQuestStage[]
                {
                    S("sa1", "After-Hours Song",
                        "Long after the coals turn gray, a master smith's anvil hums slow, clear notes no living choir taught it. He swears thieves pried his lockbox for a billet of soul-iron, and the iron left behind will not stop mourning it.",
                        "Speak with a weaponsmith",
                        new[]
                        {
                            C("believe", "Take the smith at his word", "Mercy", "sa2"),
                            C("doubt", "Question him and inspect the lockbox", "Press for Truth", "sa2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.WeaponSmith,
                        objectiveReadyToast: "The anvil's quiet hum points toward a temple and an old bound name."),
                    S("sa2", "Temple Counsel",
                        "A senior priest recognizes the melody at once: a willing guardian spirit was folded into that iron generations ago to watch over a family forge, and cult scavengers stole the billet to twist it into a weapon.",
                        "Seek counsel at a temple",
                        new[]
                        {
                            C("free_path", "Swear to release the bound spirit", "Mercy", "sa3"),
                            C("keep_path", "Plan to preserve the weapon's edge", "Pragmatic", "sa3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Temple,
                        objectiveReadyToast: "Temple chalk marks a scavengers' bolt-hole in the nearby deeps."),
                    S("sa3", "Soul-Iron Recovered",
                        "You pry the humming billet from the scavengers' cache. As the metal cools in your palms, a faint voice resonates through the steel: release it and walk away with a quieter blessing, or keep the binding intact and carry a singing blade.",
                        "Recover the soul-iron in a dungeon",
                        new[]
                        {
                            C("end_free", "Release the spirit and accept a quiet blessing", "Mercy", "done",
                                ending: "sa_free", armor: "amulet_of_hollow_vigil", title: "Anvil-Merciful", rep: 8),
                            C("end_bind", "Keep the spirit bound into the blade", "Pragmatic", "done",
                                ending: "sa_bind", weapon: "oathbreaker", title: "Soul-Smith", rep: 2),
                            C("end_return", "Return the unbound iron to the master smith", "Defiance", "done",
                                ending: "sa_return", title: "Forge Witness", rep: 6),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "The soul-iron cools against your gauntlet. Its hymn waits on your choice."),
                }
            };
        }

        #endregion

        #region Small 6: Lost Locket

        static ModernQuestArc BuildLostLocket()
        {
            return new ModernQuestArc
            {
                Id = "lost_locket",
                Title = "The Widow's Locket",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A painted silver locket sits in a pawnbroker's front case while its owner watches from the street.",
                IntroStageId = "ll1",
                Stages = new ModernQuestStage[]
                {
                    S("ll1", "Case Glass",
                        "The silver locket bears a faded portrait and a fresh dent from a street scuffle. Behind the counter, the pawnbroker shrugs and taps his ledger: honest coin, honest trade. Outside, the widow stands with red eyes and empty hands.",
                        "Confront the broker at a pawnshop",
                        new[]
                        {
                            C("press", "Press him on who pawned the locket", "Press for Truth", "ll2"),
                            C("soft", "Appeal to him on the widow's behalf", "Mercy", "ll2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.PawnShop,
                        objectiveReadyToast: "The case glass catches the widow's gaze through the doorway."),
                    S("ll2", "Fair Coin?",
                        "He admits a local cutpurse traded it for cheap wine an hour past noon. Through the open door, the widow watches your hands. Silver, intimidation, or quiet leverage: decide before he locks the cabinet for the night.",
                        "Decide the locket's fate",
                        new[]
                        {
                            C("end_buy", "Pay the broker and return it to the widow", "Mercy", "done",
                                ending: "ll_buy", title: "Locket-Restorer", rep: 5),
                            C("end_force", "Force the broker to hand it back for nothing", "Defiance", "done",
                                ending: "ll_force", title: "Case-Breaker", rep: 3),
                            C("end_keep", "Pocket the locket as leverage over both", "Pragmatic", "done",
                                ending: "ll_keep", title: "Cold Broker", rep: -4),
                        }),
                }
            };
        }

        #endregion

        #region Small 7: Cursed Ledger

        static ModernQuestArc BuildCursedLedger()
        {
            return new ModernQuestArc
            {
                Id = "cursed_ledger",
                Title = "The Whispering Coin",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A blackened vault coin mutters debts that were never yours, and the tellers want it gone.",
                IntroStageId = "cl1",
                Stages = new ModernQuestStage[]
                {
                    S("cl1", "Interest in the Dark",
                        "None of the tellers will touch the tarnished gold piece. Held in a bare palm, it rasps out the secret debts of everyone within ten paces. A temple acolyte waits to unmake the hex; a sharp-eyed clerk offers a split if you keep it quiet.",
                        "Inspect the cursed coin at a bank",
                        new[]
                        {
                            C("end_break", "Hand the coin over for a temple cleansing", "Mercy", "done",
                                ending: "cl_break", title: "Debt-Silencer", rep: 6),
                            C("end_claim", "Keep the whispering coin for yourself", "Pragmatic", "done",
                                ending: "cl_claim", title: "Whisper-Debtor", rep: -5),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Bank,
                        objectiveReadyToast: "The strongroom air turns chilly. The blackened coin waits on your verdict."),
                }
            };
        }

        #endregion

        #region Small 8: Stray Familiar

        static ModernQuestArc BuildStrayFamiliar()
        {
            return new ModernQuestArc
            {
                Id = "stray_familiar",
                Title = "The Talking Stray",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A ragged cat with unsettlingly steady eyes paws at a guildhall step, begging for help.",
                IntroStageId = "sf1",
                Stages = new ModernQuestStage[]
                {
                    S("sf1", "Paws at the Door",
                        "In a dry, papery whisper, the familiar explains that a binding ward snapped shut when two careless apprentices meddled with an old chalk circle. Its master is still breathing below, if the cold and the dungeon rats have not finished the job.",
                        "Speak with the familiar at a guildhall",
                        new[]
                        {
                            C("rescue", "Promise to pull the mage out alive", "Mercy", "sf2"),
                            C("bargain", "Demand a share of whatever spellwork lies below", "Pragmatic", "sf2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.GuildHall,
                        objectiveReadyToast: "The cat's hackles rise toward the nearest dungeon road."),
                    S("sf2", "Circle Broken",
                        "You find the mage slumped inside a ring of cracked iron and salt, barely conscious. You can break the ward cleanly now, or siphon the raw charge from the circle before it collapses.",
                        "Rescue the trapped mage in a dungeon",
                        new[]
                        {
                            C("end_free", "Break the ward cleanly and free the mage", "Mercy", "done",
                                ending: "sf_free", title: "Familiar's Friend", rep: 5),
                            C("end_siphon", "Siphon the circle's power before freeing them", "Pragmatic", "done",
                                ending: "sf_siphon", title: "Residue Thief", rep: -3),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "Chalk dust settles across the stone. The familiar watches your hands."),
                }
            };
        }

        #endregion

        #region Small 9: Rigged Brawl

        static ModernQuestArc BuildRiggedBrawl()
        {
            return new ModernQuestArc
            {
                Id = "rigged_brawl",
                Title = "Herbs in the Ring",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.TavernRumor,
                HookToast = "Tavern cheers mask the bitter smell of numbing herbs. Someone is fixing the evening bouts.",
                IntroStageId = "rb1",
                Stages = new ModernQuestStage[]
                {
                    S("rb1", "Fixed Odds",
                        "A favored brawler buckles mid-swing without taking a clean hit. Regulars mutter about pale dust stirred into the corner water bucket while the pit boss grins behind a fresh stack of silver.",
                        "Investigate the rigged bouts at a tavern",
                        new[]
                        {
                            C("end_expose", "Expose the spiked water and ruin the fix", "Defiance", "done",
                                ending: "rb_expose", title: "Pit Witness", rep: 6),
                            C("end_bet", "Wager on the fix and pocket your share", "Pragmatic", "done",
                                ending: "rb_bet", title: "Dust Gambler", rep: -4),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Tavern, requireTalkNpc: true,
                        objectiveReadyToast: "Herb-dust on the ladle and a crooked grin. You see how the ring is rigged."),
                }
            };
        }

        #endregion

        #region Small 10: Sleepwalker Bell

        static ModernQuestArc BuildSleepwalkerBell()
        {
            return new ModernQuestArc
            {
                Id = "sleepwalker_bell",
                Title = "The Midnight Bell",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.NightWalk,
                HookToast = "The temple belfry tolls by itself at midnight. Something in the loft will not leave its post.",
                IntroStageId = "sb1",
                Stages = new ModernQuestStage[]
                {
                    S("sb1", "Rope Without Hands",
                        "No novice stands on the belfry stairs, yet the heavy bronze bell swings on the twelfth hour. The priests suspect their old bell-ringer, dead since winter, still paces the timber loft waiting for someone to relieve his watch.",
                        "Investigate a temple after nightfall",
                        new[]
                        {
                            C("end_rest", "Relieve the watch and lay the ringer to rest", "Mercy", "done",
                                ending: "sb_rest", title: "Bell-Quieter", rep: 5),
                            C("end_bind", "Bind the spirit to keep the town's hours", "Pragmatic", "done",
                                ending: "sb_bind", title: "Clock-Binder", rep: -2),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Temple, requireNight: true,
                        objectiveReadyToast: "The bronze falls still in the dark. The loft awaits your word."),
                }
            };
        }

        #endregion

        #region Small 11: Poisoned Well

        static ModernQuestArc BuildPoisonedWell()
        {
            return new ModernQuestArc
            {
                Id = "poisoned_well",
                Title = "Glow in the Cistern",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.CityHappening,
                HookToast = "A sick green film clings to the town cistern, and the water tastes of copper and rot.",
                IntroStageId = "pw1",
                Stages = new ModernQuestStage[]
                {
                    S("pw1", "Wrong Green",
                        "Children scoop luminous scum off the stone lip until their tongues go numb. The local alchemist wants a clean phial for study while the neighbors want someone hanged. Either way, the rot is flowing in from outside the walls.",
                        "Consult an alchemist and question locals",
                        new[]
                        {
                            C("sample", "Bottle a sealed sample first", "Pragmatic", "pw2"),
                            C("calm", "Clear the children away and calm the square", "Mercy", "pw2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Alchemist, requireTalkNpc: true,
                        objectiveReadyToast: "Residue and rumors agree: a cave spring upstream is feeding the cistern."),
                    S("pw2", "Upstream Wound",
                        "Deep in a damp cave, pale green runoff bleeds from a cracked shrine straight into the town's water vein. You can scrub the stone clean, or bottle the luminous muck for an eager buyer.",
                        "Track the tainted spring into a dungeon",
                        new[]
                        {
                            C("end_clean", "Cleanse the shrine and clear the water", "Mercy", "done",
                                ending: "pw_clean", title: "Cistern-Saver", rep: 7),
                            C("end_harvest", "Harvest the glowing slime for sale", "Pragmatic", "done",
                                ending: "pw_harvest", title: "Algae Broker", rep: -5),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "The spring runs slow over cracked stone. Decide what flows back to town."),
                }
            };
        }

        #endregion

        #region Small 12: Clockwork Bird

        static ModernQuestArc BuildClockworkBird()
        {
            return new ModernQuestArc
            {
                Id = "clockwork_bird",
                Title = "The Brass Songbird",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.RelicDrop,
                HookToast = "A tiny brass songbird ticks inside a fallen foe's fist, tuned for a bookshelf rather than war.",
                IntroStageId = "cb1",
                Stages = new ModernQuestStage[]
                {
                    S("cb1", "Wind-Up Secret",
                        "Given half a turn of its key, the brass bird trills a woman's name and an old shelf cipher. A bookseller will recognize the volume it points to, and the undelivered farewell tucked between its leaves.",
                        "Bring the brass bird to a bookseller",
                        new[]
                        {
                            C("end_deliver", "Deliver the hidden letter to its intended hand", "Mercy", "done",
                                ending: "cb_deliver", title: "Songbird Courier", rep: 4),
                            C("end_publish", "Sell the scandalous pages to a printer", "Pragmatic", "done",
                                ending: "cb_publish", title: "Shelf Snitch", rep: -3),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Bookseller,
                        objectiveReadyToast: "The leather binding parts on a trembling farewell. Decide where it goes."),
                }
            };
        }

        #endregion

        #region Small 13: Bounty on a Ghost

        static ModernQuestArc BuildBountyOnAGhost()
        {
            return new ModernQuestArc
            {
                Id = "bounty_on_a_ghost",
                Title = "Bounty on a Ghost",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.TavernRumor,
                HookToast = "A pale nobleman is paying bandit rates for a killer who leaves no footprints, only frost.",
                IntroStageId = "bg1",
                Stages = new ModernQuestStage[]
                {
                    S("bg1", "Cold Contract",
                        "Locals whisper that the 'highwayman' is a tenant farmer the lord had hanged on a trumped-up theft charge. The silver purse is real enough, and so is the chill in the alley. Someone is going to settle this ledger.",
                        "Ask townsfolk about the noble's bounty",
                        new[]
                        {
                            C("believe_folk", "Trust the townsfolk's account", "Mercy", "bg2"),
                            C("believe_coin", "Trust the weight of the noble's silver", "Pragmatic", "bg2"),
                        },
                        requireTalkNpc: true,
                        objectiveReadyToast: "The rumors settle like evening frost. Time to choose who you answer to."),
                    S("bg2", "Who Collects",
                        "The dead man's shade lingers at the mouth of a quiet lane where the puddles have crusted over. Half a street away, the lord's runner waits with a heavier pouch. Both know you have been asking questions.",
                        "Decide whose debt gets paid",
                        new[]
                        {
                            C("end_noble", "Banish the shade and collect the noble's silver", "Pragmatic", "done",
                                ending: "bg_noble", title: "Cold Hunter", rep: -3),
                            C("end_spirit", "Aid the shade and shame the lord publicly", "Mercy", "done",
                                ending: "bg_spirit", title: "Ghost's Advocate", rep: 6),
                            C("end_both", "Bleed both sides for the full truth", "Defiance", "done",
                                ending: "bg_both", title: "Double Collector", rep: 1),
                        }),
                }
            };
        }

        #endregion

        #region Small 14: Stolen Grimoire

        static ModernQuestArc BuildStolenGrimoire()
        {
            return new ModernQuestArc
            {
                Id = "stolen_grimoire",
                Title = "The Apprentice's Grimoire",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A sweating guild apprentice misplaced a restricted tome in a local house before morning inspection.",
                IntroStageId = "sg1",
                Stages = new ModernQuestStage[]
                {
                    S("sg1", "Pages in a Cellar",
                        "The apprentice's knuckles are white: the bound grimoire slipped behind a stranger's hearthstone during a drunken wager. Fetch it before the steward checks the locked shelves, or decide the pages belong in steadier hands.",
                        "Speak at a guildhall and recover the tome from a house",
                        new[]
                        {
                            C("end_return", "Return the tome quietly to the guild", "Mercy", "done",
                                ending: "sg_return", title: "Quiet Retriever", rep: 4),
                            C("end_skim", "Copy a margin spell before handing it back", "Pragmatic", "done",
                                ending: "sg_skim", title: "Margin Thief", rep: -2),
                            C("end_keep", "Keep the restricted grimoire for yourself", "Defiance", "done",
                                ending: "sg_keep", title: "Tome-Lifter", rep: -6),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.GuildHall, requireAnyHouse: true,
                        objectiveReadyToast: "Cold hearth ash hides charred leather and neat ink. The grimoire is within reach."),
                }
            };
        }

        #endregion

        #region Small 15: Lucky Dice

        static ModernQuestArc BuildLuckyDice()
        {
            return new ModernQuestArc
            {
                Id = "lucky_dice",
                Title = "Bones That Roll Sixes",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.NightWalk,
                HookToast = "A gambler's bone dice never miss after dusk, and something unseen is keeping score at his table.",
                IntroStageId = "ld1",
                Stages = new ModernQuestStage[]
                {
                    S("ld1", "Loaded by Moonlight",
                        "Past sundown, the carved dice feel fever-warm against the skin. The gambler offers you a quiet share of the pot, while the minor Daedra grinning behind his shoulder offers a sharper bargain: keep feeding it stakes, or shatter the bones and take the backlash.",
                        "Confront the gambler at a tavern after nightfall",
                        new[]
                        {
                            C("end_break", "Crush the dice under your heel and end the pact", "Defiance", "done",
                                ending: "ld_break", title: "Bone-Breaker", rep: 5),
                            C("end_deal", "Take the Daedra's cut and let the game run", "Pragmatic", "done",
                                ending: "ld_deal", title: "Sixes Partner", rep: -5),
                            C("end_free", "Break the gambler free of the table's debt", "Mercy", "done",
                                ending: "ld_free", title: "Table Redeemer", rep: 6),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Tavern, requireNight: true,
                        objectiveReadyToast: "Tallow light gleams on warm ivory. The table waits on your wager."),
                }
            };
        }

        #endregion
    }
}
