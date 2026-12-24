// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using DaggerfallConnect;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Living Iliac Bay expansion — 5 medium regional arcs + 10 small legend-builders.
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

        #region Medium 1 — Alchemist Feud

        static ModernQuestArc BuildAlchemistFeud()
        {
            return new ModernQuestArc
            {
                Id = "alchemist_feud",
                Title = "The Emerald Rivalry",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "Two shop signs glare across an alley — rival alchemists, one elixir, and a town holding its breath.",
                IntroStageId = "af1",
                Stages = new ModernQuestStage[]
                {
                    S("af1", "Bitter Phials",
                        "Master Corvin swears rival Vessa stole his volatile emerald elixir recipe. Vessa claims Corvin sabotaged her stills. The street between their shops smells of burnt sugar and spite.",
                        "Visit an Alchemist shop",
                        new[]
                        {
                            C("hear_c", "Hear Corvin's side", "Press for Truth", "af2"),
                            C("hear_v", "Hear Vessa's side", "Press for Truth", "af2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Alchemist,
                        objectiveReadyToast: "Glassware rattles — one of the rivals finally talks."),
                    S("af2", "Street Whispers",
                        "Townsfolk saw a courier leave sealed jars at an ordinary house after midnight. Both alchemists deny hiring anyone. The elixir, they admit, can melt locks — or lungs.",
                        "Ask locals, then check an unsuspecting house",
                        new[]
                        {
                            C("raid", "Raid the house cellar", "Defiance", "af3"),
                            C("warn", "Warn the watch first", "Mercy", "af3"),
                        },
                        requireTalkNpc: true, requireAnyHouse: true,
                        objectiveReadyToast: "A cellar door reeks of emerald fog — sabotage has an address."),
                    S("af3", "Choose the Still",
                        "You find forged labels, twin recipes, and a third hand's notes: a fence playing both shops against each other. Corvin and Vessa beg you to crown a winner — or burn the lot.",
                        "Decide the feud's end",
                        new[]
                        {
                            C("end_corvin", "Back Corvin — expose Vessa's cut corners", "Pragmatic", "done",
                                ending: "af_corvin", title: "Still-Arbiter", rep: 4),
                            C("end_vessa", "Back Vessa — expose Corvin's sabotage", "Mercy", "done",
                                ending: "af_vessa", title: "Phial-Keeper", rep: 4),
                            C("end_expose", "Expose the fence — leave both standing", "Defiance", "done",
                                ending: "af_expose", title: "Alley Witness", rep: 7),
                        }),
                }
            };
        }

        #endregion

        #region Medium 2 — Midnight Taken

        static ModernQuestArc BuildMidnightTaken()
        {
            return new ModernQuestArc
            {
                Id = "midnight_taken",
                Title = "Taken at the Twelfth Bell",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.NightWalk,
                HookToast = "Empty boots by a fountain. A midnight cult is thinning this town one sleeper at a time.",
                IntroStageId = "mt1",
                Stages = new ModernQuestStage[]
                {
                    S("mt1", "Empty Boots",
                        "Watchmen find boots, rings, and unanswered doors — never bodies. The disappearances only happen after the twelfth bell. Locals glance at shuttered windows and say nothing.",
                        "Walk the streets at night",
                        new[]
                        {
                            C("patrol", "Patrol until the bell", "Defiance", "mt2"),
                            C("ask", "Shake rumors from the living", "Press for Truth", "mt2"),
                        },
                        requireNight: true,
                        objectiveReadyToast: "Midnight hush — a candle gutters in a house that should be dark."),
                    S("mt2", "Soft Knock",
                        "A neighbor finally whispers: chanting under an ordinary residence, robes that smell of cellar mold. They beg you not to use their name.",
                        "Talk to locals, then enter the house",
                        new[]
                        {
                            C("enter", "Force the cellar door", "Defiance", "mt3"),
                            C("listen", "Listen first, then enter", "Pragmatic", "mt3"),
                        },
                        requireTalkNpc: true, requireAnyHouse: true,
                        objectiveReadyToast: "The house cellar opens on cut stone — not a root cellar."),
                    S("mt3", "Cult Below",
                        "Stairs drop into a dungeon shrine. Captives murmur. A masked celebrant offers you a place in the circle — or a grave beside the missing.",
                        "Clear the cult's den",
                        new[]
                        {
                            C("end_break", "Shatter the circle — free the taken", "Mercy", "done",
                                ending: "mt_free", title: "Bell-Breaker", rep: 9),
                            C("end_hunt", "Hunt the celebrant into the dark", "Defiance", "done",
                                ending: "mt_hunt", weapon: "vespers_edge", title: "Mask-Hunter", rep: 6),
                            C("end_infil", "Wear a robe — learn the patron's name", "Pragmatic", "done",
                                ending: "mt_infil", title: "Twelfth Shadow", rep: -2),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "Cult blades fall quiet — the shrine waits on your judgment."),
                }
            };
        }

        #endregion

        #region Medium 3 — Forged Heir

        static ModernQuestArc BuildForgedHeir()
        {
            return new ModernQuestArc
            {
                Id = "forged_heir",
                Title = "The Ghost-Signed Deed",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A deed signed by a dead hand is circulating — and a living heir is running out of time.",
                IntroStageId = "fh1",
                Stages = new ModernQuestStage[]
                {
                    S("fh1", "Ink From a Grave",
                        "A clerk sweats over a deed that matches a buried lord's flourish too perfectly. The new 'heir' smiles with borrowed gold. Archives and ledgers may still hold the true line.",
                        "Search a Bookseller or Library",
                        new[]
                        {
                            C("books", "Dig the archives", "Press for Truth", "fh2"),
                            C("bribe", "Bribe a clerk for the draft", "Pragmatic", "fh2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Bookseller,
                        objectiveReadyToast: "A faded draft names a different heir — and a crypt."),
                    S("fh2", "Countersign",
                        "Palace and bank seals disagree. Someone swapped the witness page. A vault key and a crypt map share the same wax stain.",
                        "Visit a Palace or Bank",
                        new[]
                        {
                            C("palace", "Confront the palace steward", "Defiance", "fh3"),
                            C("bank", "Follow the vault trail", "Pragmatic", "fh3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Bank,
                        objectiveReadyToast: "Ledgers and seals align — the crypt holds the last witness."),
                    S("fh3", "Crypt Witness",
                        "In the family crypt, a bound spirit still remembers who held the pen. The forged heir's agents arrive with torches and silence in mind.",
                        "Settle the inheritance",
                        new[]
                        {
                            C("end_true", "Restore the true heir", "Mercy", "done",
                                ending: "fh_true", weapon: "heirs_legacy", title: "Deed-Mender", rep: 8),
                            C("end_sell", "Sell the proof to the highest bidder", "Pragmatic", "done",
                                ending: "fh_sell", title: "Ink Broker", rep: -6),
                            C("end_ghost", "Let the spirit choose the living", "Press for Truth", "done",
                                ending: "fh_ghost", armor: "amulet_of_hollow_vigil", title: "Crypt Arbiter", rep: 5),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "Torchlight and steel — the crypt's verdict is ready."),
                }
            };
        }

        #endregion

        #region Medium 4 — Smugglers' Cellar

        static ModernQuestArc BuildSmugglersCellar()
        {
            return new ModernQuestArc
            {
                Id = "smugglers_cellar",
                Title = "The Quiet House Tunnel",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.CityHappening,
                HookToast = "Fog that smells of brine and incense — cursed relics are walking into the Bay through an ordinary cellar.",
                IntroStageId = "sc1",
                Stages = new ModernQuestStage[]
                {
                    S("sc1", "Brine and Incense",
                        "Dockhands mutter about crates that hum. A pawnbroker and a general store both sold 'lucky' charms that later screamed. Someone is piping relics through town.",
                        "Ask locals, then inspect a PawnShop or GeneralStore",
                        new[]
                        {
                            C("pawn", "Shake the pawnbroker", "Press for Truth", "sc2"),
                            C("store", "Trace the general store ledger", "Pragmatic", "sc2"),
                        },
                        requireTalkNpc: true, requiredBuilding: DFLocation.BuildingTypes.PawnShop,
                        objectiveReadyToast: "A ledger line points to a quiet house after dark."),
                    S("sc2", "House After Dark",
                        "The unmarked house looks empty. At night, footprints in flour lead to a cellar hatch and the salt-stink of a tunnel.",
                        "Enter the house at night",
                        new[]
                        {
                            C("drop", "Drop into the tunnel", "Defiance", "sc3"),
                            C("mark", "Mark the hatch for the watch — then go", "Mercy", "sc3"),
                        },
                        requireAnyHouse: true, requireNight: true,
                        objectiveReadyToast: "The hatch yawns — a smugglers' road into the deep."),
                    S("sc3", "Cursed Freight",
                        "The tunnel opens on a dungeon staging vault: singing idols, sealed urns, and hired blades. The ringleader offers you a cut of the fog trade.",
                        "Clear the drop and choose a side",
                        new[]
                        {
                            C("end_burn", "Burn the freight — spare the porters", "Mercy", "done",
                                ending: "sc_burn", title: "Fog-Cutter", rep: 7),
                            C("end_seize", "Seize a relic for yourself", "Pragmatic", "done",
                                ending: "sc_seize", weapon: "court_of_venom", title: "Quiet Importer", rep: -4),
                            C("end_crush", "Crush the ring completely", "Defiance", "done",
                                ending: "sc_crush", title: "Tunnel-Breaker", rep: 9),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "The vault falls quiet — cursed freight waits on your word."),
                }
            };
        }

        #endregion

        #region Medium 5 — Singing Anvil

        static ModernQuestArc BuildSingingAnvil()
        {
            return new ModernQuestArc
            {
                Id = "singing_anvil",
                Title = "The Singing Anvil",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A forge sings after the smith sleeps — soul-iron was stolen, and something still answers the hammer.",
                IntroStageId = "sa1",
                Stages = new ModernQuestStage[]
                {
                    S("sa1", "After-Hours Song",
                        "A master smith's anvil hums hymns no living throat taught it. He says thieves took a billet of soul-iron; the forge remembers the debt.",
                        "Visit a WeaponSmith or Armorer",
                        new[]
                        {
                            C("believe", "Believe the smith", "Mercy", "sa2"),
                            C("doubt", "Doubt — demand proof", "Press for Truth", "sa2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.WeaponSmith,
                        objectiveReadyToast: "The anvil's song points toward a Temple — and a stolen name."),
                    S("sa2", "Temple Counsel",
                        "Priests recognize the hymn: a bound spirit begging release. Soul-iron was hammered around a willing guardian — then stolen by cult scavengers.",
                        "Consult a Temple",
                        new[]
                        {
                            C("free_path", "Seek to free the spirit", "Mercy", "sa3"),
                            C("keep_path", "Seek to keep the weapon whole", "Pragmatic", "sa3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Temple,
                        objectiveReadyToast: "Temple chalk marks a dungeon bolt-hole for the thieves."),
                    S("sa3", "Soul-Iron Recovered",
                        "You reclaim the billet from a dungeon cache. The spirit speaks through cooling metal: free it and lose a legendary edge — or bind it and inherit a singing blade.",
                        "Choose the spirit's fate",
                        new[]
                        {
                            C("end_free", "Free the spirit — take a quieter blessing", "Mercy", "done",
                                ending: "sa_free", armor: "amulet_of_hollow_vigil", title: "Anvil-Merciful", rep: 8),
                            C("end_bind", "Keep the bound weapon", "Pragmatic", "done",
                                ending: "sa_bind", weapon: "oathbreaker", title: "Soul-Smith", rep: 2),
                            C("end_return", "Return both to the smith unbound", "Defiance", "done",
                                ending: "sa_return", title: "Forge Witness", rep: 6),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "Soul-iron cools in your hands — the hymn waits on a choice."),
                }
            };
        }

        #endregion

        #region Small 6 — Lost Locket

        static ModernQuestArc BuildLostLocket()
        {
            return new ModernQuestArc
            {
                Id = "lost_locket",
                Title = "The Widow's Locket",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A grieving widow's heirloom sits in a pawnbroker's case — still warm from a thief's hand.",
                IntroStageId = "ll1",
                Stages = new ModernQuestStage[]
                {
                    S("ll1", "Case Glass",
                        "The locket bears a painted face and a scratch from a street scuffle. The fence shrugs: fair coin, fair find. The widow waits outside with empty hands.",
                        "Confront the fence at a PawnShop",
                        new[]
                        {
                            C("press", "Press him on where he got it", "Press for Truth", "ll2"),
                            C("soft", "Speak softly for the widow", "Mercy", "ll2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.PawnShop,
                        objectiveReadyToast: "Pawn-glass reflects the widow's hope — keep talking."),
                    S("ll2", "Fair Coin?",
                        "He admits a cutpurse sold it for drink. The widow's eyes find yours through the doorway. Coin, steel, or leverage — choose before the fence locks the case.",
                        "Decide the locket's fate",
                        new[]
                        {
                            C("end_buy", "Buy it back for the widow", "Mercy", "done",
                                ending: "ll_buy", title: "Locket-Restorer", rep: 5),
                            C("end_force", "Force the fence to return it", "Defiance", "done",
                                ending: "ll_force", title: "Case-Breaker", rep: 3),
                            C("end_keep", "Keep the locket as leverage", "Pragmatic", "done",
                                ending: "ll_keep", title: "Cold Broker", rep: -4),
                        }),
                }
            };
        }

        #endregion

        #region Small 7 — Cursed Ledger

        static ModernQuestArc BuildCursedLedger()
        {
            return new ModernQuestArc
            {
                Id = "cursed_ledger",
                Title = "The Whispering Coin",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A vault coin whispers debts that were never yours — the bank wants it gone, or claimed.",
                IntroStageId = "cl1",
                Stages = new ModernQuestStage[]
                {
                    S("cl1", "Interest in the Dark",
                        "Bankers won't touch the hexed coin. It names strangers' sins when held. A temple acolyte offers a rite; a clerk offers a cut if you keep it quiet and keep it.",
                        "Visit a Bank or Temple to break or claim it",
                        new[]
                        {
                            C("end_break", "Break the hex at a Temple", "Mercy", "done",
                                ending: "cl_break", title: "Debt-Silencer", rep: 6),
                            C("end_claim", "Claim the coin's power", "Pragmatic", "done",
                                ending: "cl_claim", title: "Whisper-Debtor", rep: -5),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Bank,
                        objectiveReadyToast: "Vault air goes cold — the whispering coin awaits judgment."),
                }
            };
        }

        #endregion

        #region Small 8 — Stray Familiar

        static ModernQuestArc BuildStrayFamiliar()
        {
            return new ModernQuestArc
            {
                Id = "stray_familiar",
                Title = "The Talking Stray",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A cat with too-human eyes begs outside a GuildHall — its mage-master is trapped below.",
                IntroStageId = "sf1",
                Stages = new ModernQuestStage[]
                {
                    S("sf1", "Paws at the Door",
                        "The familiar speaks in a dry whisper: a binding trap snapped when apprentices played with a forbidden circle. The master lives — if the dungeon hasn't finished them.",
                        "Hear the familiar at a GuildHall, then delve",
                        new[]
                        {
                            C("rescue", "Promise a rescue", "Mercy", "sf2"),
                            C("bargain", "Bargain for a share of spell-spoils", "Pragmatic", "sf2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.GuildHall,
                        objectiveReadyToast: "The cat's fur bristles toward a dungeon mouth."),
                    S("sf2", "Circle Broken",
                        "You find the mage half-bound in chalk and iron. Free them cleanly, or harvest the circle's residue before it dies.",
                        "Choose how the rescue ends",
                        new[]
                        {
                            C("end_free", "Free the mage cleanly", "Mercy", "done",
                                ending: "sf_free", title: "Familiar's Friend", rep: 5),
                            C("end_siphon", "Siphon the circle first", "Pragmatic", "done",
                                ending: "sf_siphon", title: "Residue Thief", rep: -3),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "Chalk dust settles — the familiar waits on your mercy."),
                }
            };
        }

        #endregion

        #region Small 9 — Rigged Brawl

        static ModernQuestArc BuildRiggedBrawl()
        {
            return new ModernQuestArc
            {
                Id = "rigged_brawl",
                Title = "Herbs in the Ring",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.TavernRumor,
                HookToast = "Tavern cheers hide paralytic herbs — someone is fixing fights for quiet coin.",
                IntroStageId = "rb1",
                Stages = new ModernQuestStage[]
                {
                    S("rb1", "Fixed Odds",
                        "A fighter drops mid-swing too cleanly. Regulars mutter about 'lucky dust' in the water bucket. The pit boss smiles with too many teeth.",
                        "Visit the Tavern, then an Alchemist",
                        new[]
                        {
                            C("end_expose", "Expose the rig — protect the fighters", "Defiance", "done",
                                ending: "rb_expose", title: "Pit Witness", rep: 6),
                            C("end_bet", "Bet on the fix — take the coin", "Pragmatic", "done",
                                ending: "rb_bet", title: "Dust Gambler", rep: -4),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Tavern, requireTalkNpc: true,
                        objectiveReadyToast: "Herb-dust and tavern noise — you know how the ring is wired."),
                }
            };
        }

        #endregion

        #region Small 10 — Sleepwalker Bell

        static ModernQuestArc BuildSleepwalkerBell()
        {
            return new ModernQuestArc
            {
                Id = "sleepwalker_bell",
                Title = "The Midnight Bell",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.NightWalk,
                HookToast = "The temple bell tolls itself at midnight — a restless ringer wants company.",
                IntroStageId = "sb1",
                Stages = new ModernQuestStage[]
                {
                    S("sb1", "Rope Without Hands",
                        "No novice pulls the rope. The bell still speaks. Priests fear a dead bell-ringer bound to the bronze, pacing the loft until someone listens.",
                        "Investigate the Temple at night",
                        new[]
                        {
                            C("end_rest", "Lay the ringer to rest", "Mercy", "done",
                                ending: "sb_rest", title: "Bell-Quieter", rep: 5),
                            C("end_bind", "Bind the spirit to keep perfect time", "Pragmatic", "done",
                                ending: "sb_bind", title: "Clock-Binder", rep: -2),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Temple, requireNight: true,
                        objectiveReadyToast: "Midnight bronze stills — the loft waits on your word."),
                }
            };
        }

        #endregion

        #region Small 11 — Poisoned Well

        static ModernQuestArc BuildPoisonedWell()
        {
            return new ModernQuestArc
            {
                Id = "poisoned_well",
                Title = "Glow in the Cistern",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.CityHappening,
                HookToast = "The town cistern glows wrong green — something upstream is feeding the water lies.",
                IntroStageId = "pw1",
                Stages = new ModernQuestStage[]
                {
                    S("pw1", "Wrong Green",
                        "Children scoop glowing algae and laugh until their tongues numb. An alchemist wants a sample; locals want blame. The source is not in town.",
                        "Check an Alchemist and talk to locals",
                        new[]
                        {
                            C("sample", "Take a sealed sample", "Pragmatic", "pw2"),
                            C("calm", "Calm the crowd first", "Mercy", "pw2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Alchemist, requireTalkNpc: true,
                        objectiveReadyToast: "Rumors and residue agree — a cave feeds the cistern."),
                    S("pw2", "Upstream Wound",
                        "A cave seep bleeds luminous slime from a cracked shrine. Clear it, claim it, or cork it and walk.",
                        "Track the source into a cave",
                        new[]
                        {
                            C("end_clean", "Cleanse the shrine", "Mercy", "done",
                                ending: "pw_clean", title: "Cistern-Saver", rep: 7),
                            C("end_harvest", "Harvest the glow for sale", "Pragmatic", "done",
                                ending: "pw_harvest", title: "Algae Broker", rep: -5),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "The seep runs clear enough to choose."),
                }
            };
        }

        #endregion

        #region Small 12 — Clockwork Bird

        static ModernQuestArc BuildClockworkBird()
        {
            return new ModernQuestArc
            {
                Id = "clockwork_bird",
                Title = "The Brass Songbird",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.RelicDrop,
                HookToast = "A tiny brass songbird ticks in a fallen foe's fist — it wants a bookshelf, not a battlefield.",
                IntroStageId = "cb1",
                Stages = new ModernQuestStage[]
                {
                    S("cb1", "Wind-Up Secret",
                        "Wound once, the bird sings a name and a shelf mark. A bookseller or librarian will know the coded volume it guards — a last letter never delivered.",
                        "Take the bird to a Bookseller or Library",
                        new[]
                        {
                            C("end_deliver", "Deliver the hidden letter", "Mercy", "done",
                                ending: "cb_deliver", title: "Songbird Courier", rep: 4),
                            C("end_publish", "Publish the secret for coin", "Pragmatic", "done",
                                ending: "cb_publish", title: "Shelf Snitch", rep: -3),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Bookseller,
                        objectiveReadyToast: "Pages open to a trembling farewell — your choice how it ends."),
                }
            };
        }

        #endregion

        #region Small 13 — Bounty on a Ghost

        static ModernQuestArc BuildBountyOnAGhost()
        {
            return new ModernQuestArc
            {
                Id = "bounty_on_a_ghost",
                Title = "Bounty on a Ghost",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.TavernRumor,
                HookToast = "A nervous noble posts bandit-coin for a 'killer' who leaves no footprints — only cold spots.",
                IntroStageId = "bg1",
                Stages = new ModernQuestStage[]
                {
                    S("bg1", "Cold Contract",
                        "Locals say the 'bandit' is a wronged spirit the noble hanged. The purse is real. So is the chill. Someone will pay — the living or the dead.",
                        "Ask townsfolk about the 'bandit'",
                        new[]
                        {
                            C("believe_folk", "Believe the townsfolk", "Mercy", "bg2"),
                            C("believe_coin", "Believe the noble's coin", "Pragmatic", "bg2"),
                        },
                        requireTalkNpc: true,
                        objectiveReadyToast: "Rumors settle like frost — confront the choice."),
                    S("bg2", "Who Collects",
                        "The spirit waits in a cold alley with no footprints. The noble's runner waits with a heavier purse. Both know you asked questions.",
                        "Decide who collects",
                        new[]
                        {
                            C("end_noble", "Take the noble's bounty", "Pragmatic", "done",
                                ending: "bg_noble", title: "Cold Hunter", rep: -3),
                            C("end_spirit", "Aid the spirit — shame the noble", "Mercy", "done",
                                ending: "bg_spirit", title: "Ghost's Advocate", rep: 6),
                            C("end_both", "Bleed both for the truth", "Defiance", "done",
                                ending: "bg_both", title: "Double Collector", rep: 1),
                        }),
                }
            };
        }

        #endregion

        #region Small 14 — Stolen Grimoire

        static ModernQuestArc BuildStolenGrimoire()
        {
            return new ModernQuestArc
            {
                Id = "stolen_grimoire",
                Title = "The Apprentice's Grimoire",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A GuildHall apprentice lost a forbidden tome in a local house — and the Archmage must not know.",
                IntroStageId = "sg1",
                Stages = new ModernQuestStage[]
                {
                    S("sg1", "Pages in a Cellar",
                        "The apprentice sweats: the grimoire slid behind a stranger's hearth during a dare. Retrieve it before dawn inspections, or invent a better story.",
                        "Recover the tome from a house",
                        new[]
                        {
                            C("end_return", "Return it quietly to the Guild", "Mercy", "done",
                                ending: "sg_return", title: "Quiet Retriever", rep: 4),
                            C("end_skim", "Skim a spell before returning it", "Pragmatic", "done",
                                ending: "sg_skim", title: "Margin Thief", rep: -2),
                            C("end_keep", "Keep the grimoire", "Defiance", "done",
                                ending: "sg_keep", title: "Tome-Lifter", rep: -6),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.GuildHall, requireAnyHouse: true,
                        objectiveReadyToast: "Hearth ash hides leather and ink — the grimoire is in reach."),
                }
            };
        }

        #endregion

        #region Small 15 — Lucky Dice

        static ModernQuestArc BuildLuckyDice()
        {
            return new ModernQuestArc
            {
                Id = "lucky_dice",
                Title = "Bones That Roll Sixes",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.NightWalk,
                HookToast = "A gambler's bone dice never miss sixes — a minor Daedra is keeping score at the tavern table.",
                IntroStageId = "ld1",
                Stages = new ModernQuestStage[]
                {
                    S("ld1", "Loaded by Moonlight",
                        "At night the dice warm like skin. The gambler offers you a cut. The Daedra behind the grin offers a bargain: feed it stakes, or break the bones and eat the curse.",
                        "Confront the bargain at a Tavern at night",
                        new[]
                        {
                            C("end_break", "Break the dice — end the bargain", "Defiance", "done",
                                ending: "ld_break", title: "Bone-Breaker", rep: 5),
                            C("end_deal", "Take the Daedra's cut", "Pragmatic", "done",
                                ending: "ld_deal", title: "Sixes Partner", rep: -5),
                            C("end_free", "Free the gambler from the pact", "Mercy", "done",
                                ending: "ld_free", title: "Table Redeemer", rep: 6),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Tavern, requireNight: true,
                        objectiveReadyToast: "Candlelight catches dancing bones — the Daedra waits on your wager."),
                }
            };
        }

        #endregion
    }
}
