// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using DaggerfallConnect;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Sequel Epic arcs — frost-wyrm dreams, doppel magistrates, spirit-forges, twin heralds, blind oracles.
    /// Partial of ModernQuestCatalog so C/S helpers stay shared.
    /// </summary>
    public static partial class ModernQuestCatalog
    {
        static void AppendEpicSequelArcs(List<ModernQuestArc> list)
        {
            list.Add(BuildFrostWyrm());
            list.Add(BuildDoppelMagistrate());
            list.Add(BuildSpiritForge());
            list.Add(BuildHeraldWar());
            list.Add(BuildBlindSeers());
        }

        #region Arc — The Dreaming Frost-Wyrm

        static ModernQuestArc BuildFrostWyrm()
        {
            return new ModernQuestArc
            {
                Id = "frost_wyrm",
                Title = "The Dreaming Frost-Wyrm",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.RareDiscovery,
                HookToast = "Salt-rimed frost blooms on your skin — something ancient under a coastal ruin is dreaming your name.",
                IntroStageId = "fw1",
                Stages = new ModernQuestStage[]
                {
                    S("fw1", "Harbor That Won't Thaw",
                        "Dockworkers swear the harbor skin freezes from below, not wind. Fishermen dream of a white eye larger than a galley. A drowned chapel ledger names a frost-wyrm sealed beneath the coastal ruin — still sleeping, still thinking.",
                        "Consult Library records of the coastal seal",
                        new[]
                        {
                            C("read", "Hunt the ruin in Library tomes", "Press for Truth", "fw2"),
                            C("dock", "Walk the ice with the dockhands first", "Mercy", "fw2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Library,
                        objectiveReadyToast: "A frost-bitten folio names the ruin — and the wyrm dreaming under it."),
                    S("fw2", "Temple of Salt and Ice",
                        "Temple priests admit night prayers against 'the white sleep.' Their incense fails; frost creeps the font. They beg you to speak with the sealed mind before it wakes every harbor along the coast.",
                        "Seek Temple counsel, then approach the ruin",
                        new[]
                        {
                            C("bless", "Take their blessing and descend", "Oath", "fw3"),
                            C("doubt", "Demand what the Temple hid from the seal", "Press for Truth", "fw3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Temple, requireTalkNpc: true,
                        objectiveReadyToast: "Temple bells crack with cold — the ruin's mouth is open to you."),
                    S("fw3", "Eye Beneath the Chapel",
                        "In the drowned dungeon the frost-wyrm coils through ice like a cathedral. Its voice is winter pressure: free me, bargain with me, or shatter the heart that dreams harbors into glass. It watches without blinking.",
                        "Talk to the dreaming frost-wyrm",
                        new[]
                        {
                            C("wake", "Offer to wake it gently", "Mercy", "fw4"),
                            C("bargain", "Bargain for the coast's safety", "Pragmatic", "fw4"),
                            C("threat", "Threaten the dream-heart", "Defiance", "fw4b"),
                        },
                        requiresDungeon: true, requiredFoes: 2, requireTalkNpc: true,
                        objectiveReadyToast: "Ice yields a path to the white eye — the frost-wyrm will hear you."),
                    S("fw4", "Covenant of Thaw",
                        "The wyrm's dream-heart pulses like a trapped moon. Wake it as ally and harbors may live under a colder peace. Bargain and bind it under new terms. Shatter the heart and end the dream — and risk a storm of dying cold.",
                        "Choose the dream-heart's fate",
                        new[]
                        {
                            C("end_wake", "Wake the wyrm — bind it as coastal guardian", "Mercy", "done",
                                ending: "frost_wake", weapon: "winters_oath", armor: "cloak_of_harbor_fog",
                                title: "Frost-Speaker", rep: 10),
                            C("end_bargain", "Bargain — seal it half-asleep for the Bay", "Pragmatic", "done",
                                ending: "frost_bargain", weapon: "tempests_reckoning", armor: "torc_of_tempest_claim",
                                title: "Harbor Broker", rep: 3),
                            C("end_shatter", "Shatter the heart — kill the dream", "Defiance", "done",
                                ending: "frost_shatter", weapon: "oathbreaker", armor: "amulet_of_ash_crowned",
                                title: "Dream-Breaker", rep: -8),
                        }, combat: true),
                    S("fw4b", "Heart of Glass",
                        "You raise steel against the dream-heart. The wyrm's grief becomes a blizzard in the ruin. Finish the kill, or relent and rewrite the seal before the coast pays for your defiance.",
                        "End or remake the frost",
                        new[]
                        {
                            C("end_kill", "Shatter the heart and claim Winter's Oath", "Defiance", "done",
                                ending: "frost_kill", weapon: "winters_oath", armor: "helm_of_iliac_watch",
                                title: "Ice-Reaver", rep: -6),
                            C("end_relent", "Relent — reseal with Temple rites", "Mercy", "done",
                                ending: "frost_reseal", weapon: "vigil_of_saint_pelin", armor: "round_of_saint_pelin",
                                title: "Salt Warden", rep: 7),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "The dream-heart cracks under your threat — steel or mercy must finish it."),
                }
            };
        }

        #endregion

        #region Arc — The Magistrate's Second Face

        static ModernQuestArc BuildDoppelMagistrate()
        {
            return new ModernQuestArc
            {
                Id = "doppel_magistrate",
                Title = "The Magistrate's Second Face",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "In a palace corridor a servant freezes — swears the magistrate just left by the west door and the east at once.",
                IntroStageId = "dm1",
                Stages = new ModernQuestStage[]
                {
                    S("dm1", "Two Shadows, One Chair",
                        "Courtiers laugh too loudly. The royal magistrate signs two contradicting decrees before noon. A steward pulls you aside: one face is flesh, the other a changeling wearing royal bloodline manners like stolen gloves.",
                        "Investigate inside the Palace",
                        new[]
                        {
                            C("follow", "Shadow the magistrate's appointments", "Press for Truth", "dm2"),
                            C("steward", "Protect the steward who spoke", "Mercy", "dm2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Palace, requireTalkNpc: true,
                        objectiveReadyToast: "Palace hush names two magistrates — one schedule, two sets of footprints."),
                    S("dm2", "Gold That Remembers Faces",
                        "Bank ledgers show withdrawals signed in the magistrate's hand — and a second hand that almost matches. Coin trails to a planar patron who buys likenesses like livestock. The tellers will not meet your eyes after dark.",
                        "Trace the false gold at the Bank",
                        new[]
                        {
                            C("ledger", "Force the dual signatures into light", "Defiance", "dm3"),
                            C("bribe", "Buy the teller's quiet truth", "Pragmatic", "dm3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Bank,
                        objectiveReadyToast: "Bank ink gleams wrong — the doppel's gold trail is yours to follow."),
                    S("dm3", "Vault of Borrowed Blood",
                        "A dungeon vault under the city holds mirrors that breathe. The changeling waits in one; the true magistrate hangs half-dreaming in another. Their planar patron whispers offers through silver: serve, expose, or wear the face yourself.",
                        "Confront the doppel in the vault",
                        new[]
                        {
                            C("free", "Free the true magistrate first", "Mercy", "dm4"),
                            C("parley", "Parley with the changeling", "Pragmatic", "dm4"),
                            C("patron", "Demand the planar patron show itself", "Press for Truth", "dm4b"),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "Mirror-fog parts — the vault of borrowed blood opens."),
                    S("dm4", "Which Face Rules",
                        "Both magistrates kneel. One weeps human tears; one smiles with too many teeth. Crown law will believe whoever you present. The Bay's peace hangs on which face you crown — and which you bury.",
                        "Choose the magistrate's face",
                        new[]
                        {
                            C("end_true", "Restore the true magistrate — break the mask", "Mercy", "done",
                                ending: "doppel_true", weapon: "court_of_venom", armor: "formal_cloak_of_venom_court",
                                title: "Facebreaker", rep: 11),
                            C("end_mask", "Keep the changeling — leash it to the court", "Pragmatic", "done",
                                ending: "doppel_leash", weapon: "vespers_edge", armor: "kite_of_the_pale_ledger",
                                title: "Mask-Broker", rep: -4),
                            C("end_wear", "Wear the stolen face — claim the chair", "Defiance", "done",
                                ending: "doppel_wear", weapon: "oathbreaker", armor: "gauntlets_of_quiet_knives",
                                title: "Second Magistrate", rep: -14),
                        }, combat: true),
                    S("dm4b", "Patron in the Silver",
                        "The planar patron unfolds from mirror-glass: a smiling creditor of identities. It offers titles, steel, and a clean erase of the true bloodline. Refuse and fight. Accept and become its preferred silhouette.",
                        "Answer the patron of faces",
                        new[]
                        {
                            C("end_refuse", "Refuse — shatter the patron's mirrors", "Defiance", "done",
                                ending: "doppel_refuse", weapon: "crimson_vow", armor: "buckler_of_broken_oaths",
                                title: "Mirror-Slayer", rep: 8),
                            C("end_accept", "Accept the patron's silhouette", "Pragmatic", "done",
                                ending: "doppel_accept", weapon: "court_of_venom", armor: "ring_of_vesper_ink",
                                title: "Silhouette Consort", rep: -12),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 4,
                        objectiveReadyToast: "Silver breathes — the planar patron waits for your answer."),
                }
            };
        }

        #endregion

        #region Arc — The Soul-Minted Coin

        static ModernQuestArc BuildSpiritForge()
        {
            return new ModernQuestArc
            {
                Id = "spirit_forge",
                Title = "The Soul-Minted Coin",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.CityHappening,
                HookToast = "Town talk turns gold cold — coins that hum when held near sleeping folk, minted under an ordinary roof.",
                IntroStageId = "sf1",
                Stages = new ModernQuestStage[]
                {
                    S("sf1", "House That Hums",
                        "An unsuspecting residence vibrates at night. The landlord calls it settling stone. You feel otherwise: under the floorboards, an Ayleid spirit-forge still breathes, minting souls into enchanted gold that buys silence and obedience.",
                        "Enter the humming house",
                        new[]
                        {
                            C("knock", "Knock as a concerned neighbor — then hunt GemStore buyers", "Mercy", "sf2"),
                            C("force", "Force the cellar latch — then lean on the PawnShop", "Defiance", "sf2b"),
                        },
                        requireAnyHouse: true,
                        objectiveReadyToast: "Floorboards thrum like a mint-press — the house will admit you."),
                    S("sf2", "Gold With a Pulse",
                        "A GemStore clerk pales when you slide a humming coin across velvet. Nobles buy 'lucky' gold that makes debtors forget their names. The clerk's buyer list points downward — the forge feeds the city's quiet commerce.",
                        "Trace soul-gold at the GemStore",
                        new[]
                        {
                            C("gem", "Press the GemStore for the full buyer list", "Press for Truth", "sf3"),
                            C("gem_soft", "Buy one coin and follow its pull", "Pragmatic", "sf3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.GemStore, requireTalkNpc: true,
                        objectiveReadyToast: "Soul-gold sings on the counter — the forge's buyers have names."),
                    S("sf2b", "Pawned Pulse",
                        "A PawnShop fence swears the humming coins pawn themselves back when their owners sleep. He maps a stair under the same residence you left — payment for silence, stamped in stolen souls.",
                        "Shake the PawnShop fence for a map",
                        new[]
                        {
                            C("pawn", "Take the map and pay his hush-price", "Pragmatic", "sf3"),
                            C("pawn_threat", "Threaten him into marking the stair", "Defiance", "sf3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.PawnShop, requireTalkNpc: true,
                        objectiveReadyToast: "Pawn tickets curl like burnt prayers — the spirit-forge stair is marked."),
                    S("sf3", "Stairs Into the Mint",
                        "Beneath the residence a dungeon stair opens into Ayleid geometry and screaming molds. Half-souls cling to coin-dies. The forge-spirit offers partnership: feed it the wicked, enrich the just — or smash the dies and starve every hush-buyer in town.",
                        "Descend into the spirit-forge",
                        new[]
                        {
                            C("partner", "Hear the forge's partnership", "Pragmatic", "sf4"),
                            C("free", "Free the half-souls first", "Mercy", "sf4"),
                            C("smash", "Plan to smash the dies", "Defiance", "sf4b"),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "Ayleid stairs unlock — the soul-mint waits below the hearth."),
                    S("sf4", "Coin or Conscience",
                        "The spirit-forge presents three dies glowing like captive stars. Mint a righteous currency. Melt every coin and free the dead. Or claim the mint and wear its wealth like a second pulse.",
                        "Decide the soul-mint's fate",
                        new[]
                        {
                            C("end_righteous", "Mint only from the willing — bind fair gold", "Mercy", "done",
                                ending: "forge_fair", weapon: "vespers_edge", armor: "gauntlets_of_fair_coin",
                                title: "Fair-Mint Warden", rep: 9),
                            C("end_melt", "Melt the dies — free every stamped soul", "Defiance", "done",
                                ending: "forge_melt", weapon: "barrow_warden", armor: "bracer_of_barrow_dust",
                                title: "Die-Breaker", rep: 6),
                            C("end_claim", "Claim the mint — wear the pulse", "Pragmatic", "done",
                                ending: "forge_claim", weapon: "crimson_vow", armor: "ring_of_crimson_pact",
                                title: "Soul-Mint Heir", rep: -10),
                        }, combat: true),
                    S("sf4b", "Dies Under Hammer",
                        "You swing for the dies. The forge screams in every coin upstairs. Finish the smash while the spirit claws for your name — or stop mid-blow and renegotiate before the house collapses on sleeping tenants.",
                        "Smash or spare the mint",
                        new[]
                        {
                            C("end_smash", "Finish the smash — take Barrow Warden as penance", "Defiance", "done",
                                ending: "forge_smash", weapon: "barrow_warden", armor: "boots_of_salt_and_sand",
                                title: "House-Unmaker", rep: 4),
                            C("end_spare", "Spare the dies — seal the stair instead", "Mercy", "done",
                                ending: "forge_seal", weapon: "winters_oath", armor: "cuirass_of_carry_toll",
                                title: "Stair-Sealer", rep: 2),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 4,
                        objectiveReadyToast: "The dies ring like screams — your hammer or your mercy must answer."),
                }
            };
        }

        #endregion

        #region Arc — Heralds of the Twin Thrones

        static ModernQuestArc BuildHeraldWar()
        {
            return new ModernQuestArc
            {
                Id = "herald_war",
                Title = "Heralds of the Twin Thrones",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.NightWalk,
                HookToast = "At night two voices argue over rooftops — immortal heralds treating your town like a chessboard square.",
                IntroStageId = "hw1",
                Stages = new ModernQuestStage[]
                {
                    S("hw1", "Pieces on the Street",
                        "After dark, tavern dice settle into patterns that are not chance. Two immortal heralds — one of a silver throne, one of a black — move townsfolk like pieces. A barmaid swears she saw banners that never were, hanging over the square.",
                        "Listen for herald signs in a night tavern",
                        new[]
                        {
                            C("watch", "Watch the dice without blinking", "Press for Truth", "hw2"),
                            C("warn", "Warn the patrons to leave the board", "Mercy", "hw2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Tavern, requireNight: true, requireTalkNpc: true,
                        objectiveReadyToast: "Night dice freeze mid-roll — the heralds know you are watching."),
                    S("hw2", "Temple as Neutral File",
                        "Temple priests admit both heralds once knelt here as 'angels of opposing courts.' Their relics contradict: one preaches glory through conquest, the other through erasure. The clergy beg you not to pick a color — then beg you to pick before the town burns.",
                        "Seek Temple relics of the Twin Thrones",
                        new[]
                        {
                            C("silver", "Study the silver herald's gospel", "Oath", "hw3"),
                            C("black", "Study the black herald's gospel", "Pragmatic", "hw3"),
                            C("neither", "Refuse both — demand a third path", "Defiance", "hw3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Temple,
                        objectiveReadyToast: "Temple relics hum in twin keys — the board's next square is named."),
                    S("hw3", "Vault of Captured Moves",
                        "A dungeon vault holds living maps: streets redrawn nightly, names erased, loyalties swapped. The heralds appear as twin silhouettes. They offer you a piece-rank — or dare you to overturn the board entirely.",
                        "Enter the heralds' vault",
                        new[]
                        {
                            C("silver_side", "Stand with the silver throne", "Mercy", "hw4"),
                            C("black_side", "Stand with the black throne", "Defiance", "hw4"),
                            C("overturn", "Overturn the board", "Pragmatic", "hw4b"),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "Vault maps breathe — the Twin Thrones wait for your move."),
                    S("hw4", "Check Against the Town",
                        "Your chosen herald crowns you with cold light. Finish the rival. Spare them under geas. Or betray your color and claim both thrones' leftovers. The town outside does not know it is the stake.",
                        "End the herald war",
                        new[]
                        {
                            C("end_finish", "Finish the rival herald", "Defiance", "done",
                                ending: "herald_finish", weapon: "tempests_reckoning", armor: "pauldron_left_oathbound",
                                title: "Throne-Finisher", rep: -5),
                            C("end_geas", "Bind both under a peace-geas", "Mercy", "done",
                                ending: "herald_geas", weapon: "vigil_of_saint_pelin", armor: "amulet_of_hollow_vigil",
                                title: "Board-Peacemaker", rep: 10),
                            C("end_leftover", "Betray your color — loot both courts", "Pragmatic", "done",
                                ending: "herald_loot", weapon: "court_of_venom", armor: "formal_cloak_of_venom_court",
                                title: "Twin-Thief", rep: -11),
                        }, combat: true),
                    S("hw4b", "Board Broken",
                        "You overturn the living maps. Both heralds scream like cracked bells. Without a board they will invent a crueler game — unless you cage them, exile them, or become the only remaining player.",
                        "Cage, exile, or claim the game",
                        new[]
                        {
                            C("end_cage", "Cage both heralds in the vault", "Mercy", "done",
                                ending: "herald_cage", weapon: "winters_oath", armor: "helm_of_night_courier",
                                title: "Board-Jailer", rep: 7),
                            C("end_exile", "Exile them past mortal towns", "Oath", "done",
                                ending: "herald_exile", weapon: "vespers_edge", armor: "cloak_of_harbor_fog",
                                title: "Horizon Herald", rep: 5),
                            C("end_player", "Become the only player", "Defiance", "done",
                                ending: "herald_player", weapon: "oathbreaker", armor: "mark_of_silent_spire",
                                title: "Lone Piece", rep: -9),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 4,
                        objectiveReadyToast: "The board breaks — cage, exile, or claim before they rewrite the town."),
                }
            };
        }

        #endregion

        #region Arc — The Last Blind Oracle

        static ModernQuestArc BuildBlindSeers()
        {
            return new ModernQuestArc
            {
                Id = "blind_seers",
                Title = "The Last Blind Oracle",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.ItemDiscovery,
                HookToast = "A strip of silk-bound vellum finds you — stamped with the forgotten Order of Blind Seers, predicting a betrayal that wears your hands.",
                IntroStageId = "bs1",
                Stages = new ModernQuestStage[]
                {
                    S("bs1", "Prophecy in Blind Ink",
                        "The vellum names you without naming you: the one who will betray the last oracle. A Bookseller recognizes the seal and goes pale — the Order was erased, not forgotten, and their final crypt still listens under the guilds.",
                        "Ask a Bookseller about Blind Seer script",
                        new[]
                        {
                            C("buy", "Buy the companion folio", "Pragmatic", "bs2"),
                            C("press", "Press them on who erased the Order", "Press for Truth", "bs2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Bookseller,
                        objectiveReadyToast: "Blind ink yields — the Bookseller names the Order's last door."),
                    S("bs2", "Guild That Looked Away",
                        "At the GuildHall, elders admit their predecessors helped bury the Blind Seers after an oracle foresaw a guildmaster's treason. Now the last oracle still breathes in a deep crypt — and has already dreamed your betrayal in perfect detail.",
                        "Confront GuildHall elders about the erasure",
                        new[]
                        {
                            C("shame", "Shame them into opening the path", "Defiance", "bs3"),
                            C("bargain", "Bargain for a guide and hush-gold", "Pragmatic", "bs3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.GuildHall, requireTalkNpc: true,
                        objectiveReadyToast: "Guild keys turn — the crypt of Blind Seers is no longer sealed from you."),
                    S("bs3", "Night Above the Crypt",
                        "You must approach after dark. Night wind carries blindfolded processions that are only memory. The oracle's voice arrives early: I have seen you sell me, spare me, and become me. Choose which vision you will disappoint.",
                        "Approach the crypt mouth at night",
                        new[]
                        {
                            C("enter", "Enter before dawn", "Oath", "bs4"),
                            C("delay", "Delay — hunt the unwritten fourth vision", "Press for Truth", "bs4b"),
                        },
                        requireNight: true,
                        objectiveReadyToast: "Night settles on the crypt mouth — the last oracle is listening."),
                    S("bs4", "Eyes That Never Opened",
                        "In the deep crypt the last Blind Oracle sits among empty sockets of stone. She names three futures: you free her and take her blindness as gift; you silence her to spare the guilds; you steal her sight and wear the Order's end as power.",
                        "Answer the betrayal she already saw",
                        new[]
                        {
                            C("end_free", "Free her — take the hollow vigil's grace", "Mercy", "done",
                                ending: "seer_free", weapon: "vigil_of_saint_pelin", armor: "amulet_of_hollow_vigil",
                                title: "Oracle's Witness", rep: 12),
                            C("end_silence", "Silence her — spare the guilds' peace", "Pragmatic", "done",
                                ending: "seer_silence", weapon: "vespers_edge", armor: "gauntlets_of_quiet_knives",
                                title: "Quiet Eraser", rep: -3),
                            C("end_steal", "Steal her sight — become the last seer", "Defiance", "done",
                                ending: "seer_steal", weapon: "oathbreaker", armor: "mark_of_silent_spire",
                                title: "Blind Heir", rep: -13),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "Crypt dust parts — the last Blind Oracle waits with your three faces."),
                    S("bs4b", "Fourth Vision",
                        "She laughs without eyes: there is a fourth path the silk never wrote. Walk out and burn every copy of the prophecy — or stay and let her rewrite your name so the betrayal never finds a target.",
                        "Take the unwritten path",
                        new[]
                        {
                            C("end_burn", "Burn every prophecy — leave her free", "Mercy", "done",
                                ending: "seer_burn", weapon: "winters_oath", armor: "helm_of_iliac_watch",
                                title: "Prophecy-Burner", rep: 8),
                            C("end_rewrite", "Let her rewrite your name", "Pragmatic", "done",
                                ending: "seer_rewrite", weapon: "crimson_vow", armor: "ring_of_vesper_ink",
                                title: "Unwritten", rep: 1),
                        }),
                }
            };
        }

        #endregion
    }
}
