// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using DaggerfallConnect;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Living Iliac Bay Wave 2 — 5 epic + 10 medium + 15 small handcrafted arcs (30 total).
    /// Partial of ModernQuestCatalog so C/S helpers stay shared. Bring catalog to 60 arcs.
    /// </summary>
    public static partial class ModernQuestCatalog
    {
        static void AppendWave2Arcs(List<ModernQuestArc> list)
        {
            // 5 Epic
            list.Add(BuildFrostWyrm());
            list.Add(BuildDoppelMagistrate());
            list.Add(BuildSpiritForge());
            list.Add(BuildHeraldWar());
            list.Add(BuildBlindSeers());
            // 10 Medium
            list.Add(BuildVampireBoutique());
            list.Add(BuildHauntedLighthouse());
            list.Add(BuildCursedPortrait());
            list.Add(BuildBankGargoyle());
            list.Add(BuildUndergroundPit());
            list.Add(BuildDwemerSpider());
            list.Add(BuildPlagueCrow());
            list.Add(BuildOrcBanner());
            list.Add(BuildMemoryThief());
            list.Add(BuildWerewolfJudge());
            // 15 Small
            list.Add(BuildSingingSword());
            list.Add(BuildFairyRing());
            list.Add(BuildHauntedStrongbox());
            list.Add(BuildRunawayNoble());
            list.Add(BuildCursedWeddingRing());
            list.Add(BuildGhostLoveLetter());
            list.Add(BuildGiantHeirloom());
            list.Add(BuildEscapedSlime());
            list.Add(BuildMuteOracle());
            list.Add(BuildTalkingSkull());
            list.Add(BuildMidnightDuel());
            list.Add(BuildCounterfeitPress());
            list.Add(BuildFrostCourier());
            list.Add(BuildCursedMirror());
            list.Add(BuildMimicChest());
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
                                title: "Salt Warden", rep: 7, weapon2: "wyrmdream_fang"),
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
                IntroStageId = "so1",
                Stages = new ModernQuestStage[]
                {
                    S("so1", "House That Hums",
                        "An unsuspecting residence vibrates at night. The landlord calls it settling stone. You feel otherwise: under the floorboards, an Ayleid spirit-forge still breathes, minting souls into enchanted gold that buys silence and obedience.",
                        "Enter the humming house",
                        new[]
                        {
                            C("knock", "Knock as a concerned neighbor — then hunt GemStore buyers", "Mercy", "sf2"),
                            C("force", "Force the cellar latch — then lean on the PawnShop", "Defiance", "sf2b"),
                        },
                        requireAnyHouse: true,
                        objectiveReadyToast: "Floorboards thrum like a mint-press — the house will admit you."),
                    S("so2", "Gold With a Pulse",
                        "A GemStore clerk pales when you slide a humming coin across velvet. Nobles buy 'lucky' gold that makes debtors forget their names. The clerk's buyer list points downward — the forge feeds the city's quiet commerce.",
                        "Trace soul-gold at the GemStore",
                        new[]
                        {
                            C("gem", "Press the GemStore for the full buyer list", "Press for Truth", "sf3"),
                            C("gem_soft", "Buy one coin and follow its pull", "Pragmatic", "sf3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.GemStore, requireTalkNpc: true,
                        objectiveReadyToast: "Soul-gold sings on the counter — the forge's buyers have names."),
                    S("so2b", "Pawned Pulse",
                        "A PawnShop fence swears the humming coins pawn themselves back when their owners sleep. He maps a stair under the same residence you left — payment for silence, stamped in stolen souls.",
                        "Shake the PawnShop fence for a map",
                        new[]
                        {
                            C("pawn", "Take the map and pay his hush-price", "Pragmatic", "sf3"),
                            C("pawn_threat", "Threaten him into marking the stair", "Defiance", "sf3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.PawnShop, requireTalkNpc: true,
                        objectiveReadyToast: "Pawn tickets curl like burnt prayers — the spirit-forge stair is marked."),
                    S("so3", "Stairs Into the Mint",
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
                    S("so4", "Coin or Conscience",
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
                    S("so4b", "Dies Under Hammer",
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

        #region Medium — Velvet Fang Boutique

        static ModernQuestArc BuildVampireBoutique()
        {
            return new ModernQuestArc
            {
                Id = "vampire_boutique",
                Title = "The Velvet Fang Boutique",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.NightWalk,
                HookToast = "A clothing boutique stays lit after midnight — mannequins smile with too many teeth.",
                IntroStageId = "vb1",
                Stages = new ModernQuestStage[]
                {
                    S("vb1", "After-Hours Fitting",
                        "The ClothingStore never locks. Night customers leave paler. The tailor offers free alterations that last forever — if you never see the sun again. A regular whispers of a house cellar where 'models' sleep standing up.",
                        "Visit the ClothingStore at night",
                        new[]
                        {
                            C("try", "Accept a 'fitting'", "Pragmatic", "vb2"),
                            C("probe", "Probe the tailor without skin on the line", "Press for Truth", "vb2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.ClothingStore, requireNight: true,
                        objectiveReadyToast: "Velvet and cold breath — the boutique's true hours are yours."),
                    S("vb2", "Standing Sleepers",
                        "An ordinary house hides a rack of thralls in evening wear. One still mouthes a family name. The tailor's ledger lists noble blood by sleeve length.",
                        "Enter the boutique's house cellar",
                        new[]
                        {
                            C("free", "Wake and free the thralls", "Mercy", "vb3"),
                            C("bait", "Use a thrall as bait for the master", "Pragmatic", "vb3"),
                        },
                        requireAnyHouse: true, requireTalkNpc: true,
                        objectiveReadyToast: "Evening wear twitches — the crypt under the boutique awaits."),
                    S("vb3", "Crypt Couture",
                        "A dungeon crypt doubles as a showroom. The vampire-couturier offers immortality stitched in silk — or a clean death for the shop's secret.",
                        "End the velvet hunt",
                        new[]
                        {
                            C("end_stake", "Stake the couturier — burn the rack", "Defiance", "done",
                                ending: "vb_stake", weapon: "vigil_of_saint_pelin", title: "Silk-Staker", rep: 8),
                            C("end_deal", "Take a cloak and walk — keep the secret", "Pragmatic", "done",
                                ending: "vb_deal", armor: "cloak_of_harbor_fog", title: "Night Client", rep: -5),
                            C("end_cure", "Force a cure on the thralls — spare the master bound", "Mercy", "done",
                                ending: "vb_cure", title: "Thread-Redeemer", rep: 6),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "Crypt silk stills — the boutique's master waits on your cut."),
                }
            };
        }

        #endregion

        #region Medium — Ghost Ship Lamp

        static ModernQuestArc BuildHauntedLighthouse()
        {
            return new ModernQuestArc
            {
                Id = "haunted_lighthouse",
                Title = "The Lamp That Calls Ships",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.TavernRumor,
                HookToast = "Tavern talk of a harbor ghost-ship and a lighthouse that lights itself — then goes dark when help arrives.",
                IntroStageId = "hl1",
                Stages = new ModernQuestStage[]
                {
                    S("hl1", "Foam Stories",
                        "Sailors swear a phantom cog rides the fog when the old lamp blinks wrong. The Tavern keeps a drowned logbook nobody will open. Someone wants the wreck's cargo more than the dead want rest.",
                        "Collect harbor rumors at a Tavern",
                        new[]
                        {
                            C("log", "Open the drowned logbook", "Press for Truth", "hl2"),
                            C("bribe", "Buy a pilot's true bearing", "Pragmatic", "hl2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Tavern, requireTalkNpc: true,
                        objectiveReadyToast: "Salt pages name a Library chart — and a drowned light."),
                    S("hl2", "Chart of the Wrong Light",
                        "Library charts show the lighthouse marked twice: once in ink, once in tide-stain. The second mark leads to a sea-cave dungeon under the rocks.",
                        "Confirm the chart in a Library",
                        new[]
                        {
                            C("descend", "Follow the tide-stain into the caves", "Defiance", "hl3"),
                            C("bless", "Ask priests for a ward before descending", "Mercy", "hl3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Library,
                        objectiveReadyToast: "Tide-stain glows — the ghost-ship's cave mouth opens."),
                    S("hl3", "Crew That Won't Dock",
                        "Below, the ghost crew still loads crates that bleed seawater. Their captain offers the cargo if you quench the false lamp forever — or keep it burning for a cut of every wreck.",
                        "Settle the ghost-ship's bargain",
                        new[]
                        {
                            C("end_quench", "Quench the false lamp — free the crew", "Mercy", "done",
                                ending: "hl_quench", armor: "cloth_amulet_of_tide_luck", title: "Lamp-Quieter", rep: 7),
                            C("end_burn", "Keep the lamp — take the wrecker's cut", "Pragmatic", "done",
                                ending: "hl_burn", weapon: "siroccos_bite", title: "Fog Broker", rep: -6),
                            C("end_sink", "Sink ship and lamp together", "Defiance", "done",
                                ending: "hl_sink", title: "Harbor Closer", rep: 4),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "Phantom ropes go slack — the captain waits on your word."),
                }
            };
        }

        #endregion

        #region Medium — Cursed Portrait

        static ModernQuestArc BuildCursedPortrait()
        {
            return new ModernQuestArc
            {
                Id = "cursed_portrait",
                Title = "The Portrait That Watches Back",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A noble house hangs a portrait whose eyes follow — and whose subject has been missing for a season.",
                IntroStageId = "cp1",
                Stages = new ModernQuestStage[]
                {
                    S("cp1", "Oils That Breathe",
                        "In a fine residence the painted heir blinks when candles gutter. Servants swear the real heir walked into the frame during a feast. The paint smells of temple incense gone sour.",
                        "Inspect the portrait in a noble house",
                        new[]
                        {
                            C("touch", "Touch the canvas", "Defiance", "cp2"),
                            C("ask", "Interview the servants first", "Press for Truth", "cp2"),
                        },
                        requireAnyHouse: true,
                        objectiveReadyToast: "Painted eyes track you — the Temple may know this curse."),
                    S("cp2", "Blessing or Binding",
                        "Temple priests recognize a soul-trap glaze once used to hide scandals. They can reverse it — or a PawnShop already sold a twin portrait to someone who wants the heir quiet forever.",
                        "Seek Temple counsel, then check the PawnShop trail",
                        new[]
                        {
                            C("temple", "Take the Temple's reverse rite", "Mercy", "cp3"),
                            C("pawn", "Chase the twin portrait to the fence", "Pragmatic", "cp3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Temple, requireTalkNpc: true,
                        objectiveReadyToast: "Incense and pawn tickets agree — the heir's soul has an address."),
                    S("cp3", "Frame and Flesh",
                        "Whether by rite or by recovering the twin, you stand between canvas and captive. Free the heir and ruin a house's secret, keep them painted for gold, or wear the frame's power yourself.",
                        "Decide the portrait's fate",
                        new[]
                        {
                            C("end_free", "Free the heir — burn both frames", "Mercy", "done",
                                ending: "cp_free", title: "Frame-Breaker", rep: 8),
                            C("end_sell", "Sell silence to the house", "Pragmatic", "done",
                                ending: "cp_sell", armor: "gauntlets_of_fair_coin", title: "Oil Broker", rep: -4),
                            C("end_wear", "Step into the frame's power", "Defiance", "done",
                                ending: "cp_wear", weapon: "vespers_edge", title: "Painted Sovereign", rep: -7),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.PawnShop,
                        objectiveReadyToast: "Twin oils face each other — your choice finishes the sitting."),
                }
            };
        }

        #endregion

        #region Medium — Bank Gargoyle

        static ModernQuestArc BuildBankGargoyle()
        {
            return new ModernQuestArc
            {
                Id = "bank_gargoyle",
                Title = "The Vault Gargoyle",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "Bank clerks hear stone wings at night — a talking gargoyle perched above the vault wants a word.",
                IntroStageId = "bgv1",
                Stages = new ModernQuestStage[]
                {
                    S("bgv1", "Stone That Counts Coin",
                        "The Bank's upper ledge holds a gargoyle that names depositors who cheat widows. It offers a deal: free it from the vault binding, and it will sing every embezzler's name. The manager wants it chiselled silent.",
                        "Speak with clerks at the Bank",
                        new[]
                        {
                            C("listen", "Climb to hear the gargoyle", "Press for Truth", "bgv2"),
                            C("manager", "Hear the manager's offer first", "Pragmatic", "bgv2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Bank, requireTalkNpc: true,
                        objectiveReadyToast: "Stone lips crack — the vault gargoyle will bargain."),
                    S("bgv2", "Binding Under Ledger",
                        "Night in the vault: runes glow under coin sacks. The gargoyle's heart is a stolen keystone. Freeing it may flood the street with truth — or with a hungry guardian.",
                        "Enter the vault trail at night",
                        new[]
                        {
                            C("free", "Prepare to free the keystone", "Mercy", "bgv3"),
                            C("rebind", "Prepare a tighter binding", "Pragmatic", "bgv3"),
                        },
                        requireNight: true, requiredBuilding: DFLocation.BuildingTypes.Bank,
                        objectiveReadyToast: "Vault runes pulse — the keystone's fate is in reach."),
                    S("bgv3", "Wing and Ledger",
                        "The gargoyle stretches. Names pour out like gravel. Choose: liberate and ally, silence for the bank's gold, or shatter it and keep the keystone's ward for yourself.",
                        "Decide the gargoyle's oath",
                        new[]
                        {
                            C("end_ally", "Free it as town ally", "Mercy", "done",
                                ending: "bgv_ally", armor: "buckler_of_broken_oaths", title: "Stone-Friend", rep: 7),
                            C("end_quiet", "Silence it for bank gold", "Pragmatic", "done",
                                ending: "bgv_quiet", title: "Ledger Mute", rep: -3),
                            C("end_ward", "Shatter and claim the ward", "Defiance", "done",
                                ending: "bgv_ward", weapon: "barrow_warden", title: "Keystone Thief", rep: -5),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "Stone dust settles — the vault waits on your oath."),
                }
            };
        }

        #endregion

        #region Medium — Underground Pit

        static ModernQuestArc BuildUndergroundPit()
        {
            return new ModernQuestArc
            {
                Id = "underground_pit",
                Title = "The House With a Pit",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.CityHappening,
                HookToast = "Cheers rise from under an ordinary house after dark — something fights for coin beneath the floorboards.",
                IntroStageId = "up1",
                Stages = new ModernQuestStage[]
                {
                    S("up1", "Cheers Below",
                        "An unsuspecting house hosts polite dinners upstairs. Below, a monster-fighting pit takes bets in blood and brass. A neighbor begs you to find their missing apprentice who 'took a night job.'",
                        "Investigate the quiet house",
                        new[]
                        {
                            C("infil", "Buy a seat at the pit", "Pragmatic", "up2"),
                            C("raid", "Force the cellar door", "Defiance", "up2"),
                        },
                        requireAnyHouse: true,
                        objectiveReadyToast: "Floorboards boom with a crowd — the pit is real."),
                    S("up2", "Blood Odds",
                        "The pitmaster offers you a cut to fight, free the beasts, or tip the watch. Cages hold more than animals. A tunnel mouth smells of dungeon air.",
                        "Choose how to break the pit",
                        new[]
                        {
                            C("fight", "Fight for the keys", "Defiance", "up3"),
                            C("open", "Open cages during the bout", "Mercy", "up3"),
                        },
                        requireTalkNpc: true, requireNight: true,
                        objectiveReadyToast: "Keys and blood — the tunnel under the pit yawns."),
                    S("up3", "Beneath the Sand",
                        "The tunnel is a dungeon breeding den. End the ring, claim the purse, or crown yourself pitmaster of something worse.",
                        "Finish the underground games",
                        new[]
                        {
                            C("end_end", "End the ring — free captives", "Mercy", "done",
                                ending: "up_end", title: "Pit-Closer", rep: 9),
                            C("end_purse", "Take the purse and walk", "Pragmatic", "done",
                                ending: "up_purse", armor: "cuirass_of_carry_toll", title: "Sand Gambler", rep: -4),
                            C("end_crown", "Crown yourself pitmaster", "Defiance", "done",
                                ending: "up_crown", weapon: "crimson_vow", title: "Under-King", rep: -8),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 4,
                        objectiveReadyToast: "Cage doors hang open — the den waits on your verdict."),
                }
            };
        }

        #endregion

        #region Medium — Dwemer Spider

        static ModernQuestArc BuildDwemerSpider()
        {
            return new ModernQuestArc
            {
                Id = "dwemer_spider",
                Title = "The Brass That Skitters",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "An Armorer swears a brass spider stole a customer's helm and vanished into the cellar gears.",
                IntroStageId = "ds1",
                Stages = new ModernQuestStage[]
                {
                    S("ds1", "Click in the Cellar",
                        "WeaponSmith and Armorer share a wall — and a crawlspace of ticking legs. A rogue Dwemer spider-construct maps the town through stolen metal. The smiths want it scrap. It wants a queen-core lost in a nearby dungeon.",
                        "Inspect Armorer or WeaponSmith cellars",
                        new[]
                        {
                            C("track", "Track the brass trail", "Press for Truth", "ds2"),
                            C("bait", "Bait it with polished steel", "Pragmatic", "ds2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Armorer, requireTalkNpc: true,
                        objectiveReadyToast: "Brass dust leads under the forge — the spider still hunts."),
                    S("ds2", "Smith's Bargain",
                        "You corner a drone. It projects a map in sparks: the queen-core sleeps in a ruin. Help it reunite, and it stops stealing. Smash it, and the swarm goes berserk tonight.",
                        "Answer the construct at the WeaponSmith",
                        new[]
                        {
                            C("help", "Help recover the queen-core", "Mercy", "ds3"),
                            C("smash", "Smash the drone — hunt the nest", "Defiance", "ds3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.WeaponSmith,
                        objectiveReadyToast: "Sparks sketch a dungeon mouth — the nest is named."),
                    S("ds3", "Nest of Gears",
                        "In the dungeon the queen-core dreams of cities of brass. Reunite, scrap the swarm, or claim the core as a ticking familiar.",
                        "Settle the brass nest",
                        new[]
                        {
                            C("end_reunite", "Reunite core and swarm — spare the town", "Mercy", "done",
                                ending: "ds_reunite", armor: "mark_of_silent_spire", title: "Gear-Shepherd", rep: 6),
                            C("end_scrap", "Scrap the nest for smiths' gold", "Pragmatic", "done",
                                ending: "ds_scrap", title: "Brass Scrapper", rep: 3),
                            C("end_claim", "Claim the queen-core", "Defiance", "done",
                                ending: "ds_claim", weapon: "tempests_reckoning", title: "Core-Thief", rep: -6),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "Gears still — the queen-core waits on your hand."),
                }
            };
        }

        #endregion

        #region Medium — Plague Crow

        static ModernQuestArc BuildPlagueCrow()
        {
            return new ModernQuestArc
            {
                Id = "plague_crow",
                Title = "The Crow on the Scales",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.CityHappening,
                HookToast = "A prophetic plague-crow perches on the GeneralStore scales and names who will sicken next.",
                IntroStageId = "pc1",
                Stages = new ModernQuestStage[]
                {
                    S("pc1", "Black Prophecy",
                        "The GeneralStore's crow speaks in a fevered child's voice. Grain prices spike with each name. The shopkeep feeds it corn and terror. Locals beg you to silence it — or believe it.",
                        "Confront the crow at the GeneralStore",
                        new[]
                        {
                            C("believe", "Believe the prophecy — ask who sent it", "Press for Truth", "pc2"),
                            C("cage", "Try to cage the crow", "Defiance", "pc2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.GeneralStore, requireTalkNpc: true,
                        objectiveReadyToast: "The crow names a house and a crypt — the plague has an author."),
                    S("pc2", "Author of Fevers",
                        "A night walk leads to a cultist house where plague is inked on bird-bones. The crow was a warning stolen from a sealed dungeon shrine.",
                        "Raid the cultist's house at night",
                        new[]
                        {
                            C("seize", "Seize the bone-ink", "Pragmatic", "pc3"),
                            C("burn", "Burn the script first", "Mercy", "pc3"),
                        },
                        requireAnyHouse: true, requireNight: true,
                        objectiveReadyToast: "Bone-ink smokes — the shrine under town is open."),
                    S("pc3", "Shrine of Names",
                        "In the dungeon shrine you can break the prophecy, weaponize it, or bind the crow as a truthful familiar.",
                        "End the plague-song",
                        new[]
                        {
                            C("end_break", "Break the shrine — free the named", "Mercy", "done",
                                ending: "pc_break", weapon: "shrinebreakers_broadsword",
                                title: "Name-Breaker", rep: 8),
                            C("end_weapon", "Weaponize the prophecy for hire", "Pragmatic", "done",
                                ending: "pc_weapon", armor: "ring_of_vesper_ink", title: "Fever Broker", rep: -7),
                            C("end_bind", "Bind the crow as familiar", "Defiance", "done",
                                ending: "pc_bind", title: "Crow-Binder", rep: 1),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "Feathers and ash — the shrine waits on your verdict."),
                }
            };
        }

        #endregion

        #region Medium — Orc Banner

        static ModernQuestArc BuildOrcBanner()
        {
            return new ModernQuestArc
            {
                Id = "orc_banner",
                Title = "The Exiled Banner",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "An exiled orc chieftain waits by an Armorer's rack — his ancestral banner was sold as a 'novelty tapestry.'",
                IntroStageId = "ob1",
                Stages = new ModernQuestStage[]
                {
                    S("ob1", "Threads of a People",
                        "The Armorer admits selling a blood-red banner to a collector who laughed. The chieftain will not leave town without it. Honor, not gold, hangs in the weave.",
                        "Speak with the Armorer and the exile",
                        new[]
                        {
                            C("honor", "Swear to recover the banner", "Oath", "ob2"),
                            C("pay", "Offer to buy the collector's trail", "Pragmatic", "ob2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Armorer, requireTalkNpc: true,
                        objectiveReadyToast: "A buyer's receipt smells of dungeon mold — the banner is below."),
                    S("ob2", "Collector's Hole",
                        "The trail ends in a dungeon trophy-hall. Bandits guard the banner as a luck-charm. The chieftain will follow your lead — or your betrayal.",
                        "Recover the banner from the deep",
                        new[]
                        {
                            C("end_return", "Return the banner with honor", "Mercy", "done",
                                ending: "ob_return", armor: "pauldron_left_oathbound", title: "Banner-Friend", rep: 9),
                            C("end_split", "Split: chieftain gets cloth, you keep the charm-thread", "Pragmatic", "done",
                                ending: "ob_split", title: "Thread-Splitter", rep: 2),
                            C("end_keep", "Keep the banner for yourself", "Defiance", "done",
                                ending: "ob_keep", weapon: "ashblade_of_wayrest", title: "Banner-Thief", rep: -8),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "Trophy ropes fall — the ancestral banner is in reach."),
                }
            };
        }

        #endregion

        #region Medium — Memory Thief

        static ModernQuestArc BuildMemoryThief()
        {
            return new ModernQuestArc
            {
                Id = "memory_thief",
                Title = "The Bookseller of Blank Hours",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A Bookseller sells journals with missing days — customers leave smiling and unsure why they came.",
                IntroStageId = "mtb1",
                Stages = new ModernQuestStage[]
                {
                    S("mtb1", "Pages That Forget You",
                        "Shelves smell of lavender and ozone. The Bookseller offers to 'edit' painful memories for a fee. A regular cannot recall their child's name. Behind the counter, a house key hangs on a hook labeled 'Archive.'",
                        "Investigate the Bookseller",
                        new[]
                        {
                            C("buy", "Buy a blank day to study", "Pragmatic", "mtb2"),
                            C("accuse", "Accuse them outright", "Defiance", "mtb2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Bookseller, requireTalkNpc: true,
                        objectiveReadyToast: "Lavender and ozone — the Archive key points to a quiet house."),
                    S("mtb2", "Archive House",
                        "An ordinary house holds bottles of stolen hours. Night is when the thief pours new ones. Victims sleep on shelves like unread volumes.",
                        "Enter the Archive house at night",
                        new[]
                        {
                            C("wake", "Wake the shelved victims", "Mercy", "mtb3"),
                            C("steal", "Steal a bottle of useful skill", "Pragmatic", "mtb3"),
                        },
                        requireAnyHouse: true, requireNight: true,
                        objectiveReadyToast: "Bottled hours clink — the thief's dungeon vault is near."),
                    S("mtb3", "Vault of Hours",
                        "A dungeon vault stores years. Smash the trade, become the new editor, or return every hour and take nothing.",
                        "End the memory trade",
                        new[]
                        {
                            C("end_return", "Return every hour", "Mercy", "done",
                                ending: "mtb_return", title: "Hour-Restorer", rep: 10),
                            C("end_editor", "Become the new editor", "Pragmatic", "done",
                                ending: "mtb_editor", armor: "ring_of_vesper_ink", title: "Blank Editor", rep: -9),
                            C("end_smash", "Smash the vault", "Defiance", "done",
                                ending: "mtb_smash", weapon: "oathbreaker", title: "Shelf-Breaker", rep: 4),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "Glass years shiver — the vault waits on your edit."),
                }
            };
        }

        #endregion

        #region Medium — Werewolf Judge

        static ModernQuestArc BuildWerewolfJudge()
        {
            return new ModernQuestArc
            {
                Id = "werewolf_judge",
                Title = "The Moonlit Bench",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.NightWalk,
                HookToast = "Palace courts run long after dark — the judge's eyes catch moonlight wrong, and sentences smell of iron.",
                IntroStageId = "wj1",
                Stages = new ModernQuestStage[]
                {
                    S("wj1", "Howl in the Gavel",
                        "At the Palace, night sessions end with the condemned vanishing before dawn. Clerks say the judge walks the walls under the full moon. A prisoner begs you to follow the howl.",
                        "Attend a Palace night session",
                        new[]
                        {
                            C("watch", "Watch the judge without blinking", "Press for Truth", "wj2"),
                            C("aid", "Aid the prisoner's escape first", "Mercy", "wj2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Palace, requireNight: true, requireTalkNpc: true,
                        objectiveReadyToast: "Gavel and claw-marks agree — the hunt leaves the Palace."),
                    S("wj2", "Walls Under Moon",
                        "Night on the town wall: the judge sheds the robe. A pack answers. Their den is a dungeon under the old gallows.",
                        "Track the pack at night",
                        new[]
                        {
                            C("hunt", "Hunt them to the den", "Defiance", "wj3"),
                            C("parley", "Call a parley under truce-flag", "Pragmatic", "wj3"),
                        },
                        requireNight: true,
                        objectiveReadyToast: "Moonlit tracks end at a dungeon mouth — the bench still sits below."),
                    S("wj3", "Sentence of the Pack",
                        "In the den the werewolf judge offers a bargain: spare the pack and reform the court, expose them and hang the robe, or take the curse as your own law.",
                        "Pass judgment on the judge",
                        new[]
                        {
                            C("end_reform", "Reform the court — spare the pack bound", "Mercy", "done",
                                ending: "wj_reform", armor: "helm_of_iliac_watch", title: "Moon Arbiter", rep: 8),
                            C("end_expose", "Expose and end the pack", "Defiance", "done",
                                ending: "wj_expose", weapon: "winters_oath", title: "Gavel-Hunter", rep: 5),
                            C("end_curse", "Take the curse as your law", "Pragmatic", "done",
                                ending: "wj_curse", weapon: "crimson_vow", title: "Bench-Wolf", rep: -6),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "Howls fall quiet — your sentence is the last."),
                }
            };
        }

        #endregion

        #region Small — Singing Sword

        static ModernQuestArc BuildSingingSword()
        {
            return new ModernQuestArc
            {
                Id = "singing_sword",
                Title = "The Hearth-Stuck Songblade",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A WeaponSmith's hearth holds a singing sword that will not come free for cowards — or for kings.",
                IntroStageId = "ss1",
                Stages = new ModernQuestStage[]
                {
                    S("ss1", "Song in the Coals",
                        "The blade hums a dead champion's last vow. Pull it for glory, leave it as a town charm, or quench its song for quiet coin from rivals.",
                        "Face the sword in a WeaponSmith hearth",
                        new[]
                        {
                            C("end_pull", "Pull the singing sword", "Defiance", "done",
                                ending: "ss_pull", weapon: "vespers_edge", title: "Hearth-Drawer", rep: 4),
                            C("end_leave", "Leave it — bless the forge", "Mercy", "done",
                                ending: "ss_leave", title: "Song Warden", rep: 5),
                            C("end_quench", "Quench the song for rival coin", "Pragmatic", "done",
                                ending: "ss_quench", title: "Song-Quieter", rep: -3),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.WeaponSmith,
                        objectiveReadyToast: "Coals brighten — the songblade waits on your grip."),
                }
            };
        }

        #endregion

        #region Small — Fairy Ring

        static ModernQuestArc BuildFairyRing()
        {
            return new ModernQuestArc
            {
                Id = "fairy_ring",
                Title = "The Ring Outside Town",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.NightWalk,
                HookToast = "Outside the walls at night, a fairy-ring bargains in mushroom light — one favor, one price.",
                IntroStageId = "fr1",
                Stages = new ModernQuestStage[]
                {
                    S("fr1", "Cap and Bargain",
                        "Tiny voices offer luck, a lost name, or a night of forgotten rest. Pay with a memory, a vow, or a refusal that still costs pride.",
                        "Step to the fairy-ring at night",
                        new[]
                        {
                            C("end_luck", "Trade a memory for luck", "Pragmatic", "done",
                                ending: "fr_luck", armor: "cloth_amulet_of_tide_luck", title: "Ring-Lucky", rep: 0),
                            C("end_vow", "Swear a vow for a true name restored", "Oath", "done",
                                ending: "fr_vow", title: "Name-Returned", rep: 3),
                            C("end_refuse", "Refuse — scatter the caps", "Defiance", "done",
                                ending: "fr_refuse", title: "Ring-Breaker", rep: 2),
                        },
                        requireNight: true,
                        objectiveReadyToast: "Mushroom light flares — the bargain is open."),
                }
            };
        }

        #endregion

        #region Small — Haunted Strongbox

        static ModernQuestArc BuildHauntedStrongbox()
        {
            return new ModernQuestArc
            {
                Id = "haunted_strongbox",
                Title = "The Debt-Collector's Box",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A Bank strongbox knocks from inside — a dead collector still counting what the living owe.",
                IntroStageId = "hs1",
                Stages = new ModernQuestStage[]
                {
                    S("hs1", "Knock From Within",
                        "Clerks fear the box that names debts aloud. Pay the ghost's last ledger, smash it, or hire the spirit as your own collector.",
                        "Open the matter at the Bank",
                        new[]
                        {
                            C("end_pay", "Pay the ghost's last debts", "Mercy", "done",
                                ending: "hs_pay", title: "Ledger-Quieter", rep: 5),
                            C("end_smash", "Smash the strongbox", "Defiance", "done",
                                ending: "hs_smash", title: "Box-Breaker", rep: 1),
                            C("end_hire", "Hire the spirit", "Pragmatic", "done",
                                ending: "hs_hire", armor: "gauntlets_of_fair_coin", title: "Ghost Collector", rep: -2),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Bank,
                        objectiveReadyToast: "The box goes still — your answer binds the debt."),
                }
            };
        }

        #endregion

        #region Small — Runaway Noble

        static ModernQuestArc BuildRunawayNoble()
        {
            return new ModernQuestArc
            {
                Id = "runaway_noble",
                Title = "The Noble in Apron Strings",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.TavernRumor,
                HookToast = "A runaway noble washes cups in a Tavern — two houses offer gold for a quiet return.",
                IntroStageId = "rn1",
                Stages = new ModernQuestStage[]
                {
                    S("rn1", "Soap and Coronet",
                        "The 'scullion' has court manners and ink-stained fingers. Return them for favor, help them vanish, or sell both houses a different story.",
                        "Find the runaway at a Tavern",
                        new[]
                        {
                            C("end_return", "Return them safely", "Mercy", "done",
                                ending: "rn_return", title: "Quiet Escort", rep: 4),
                            C("end_vanish", "Help them vanish", "Defiance", "done",
                                ending: "rn_vanish", armor: "cloak_of_harbor_fog", title: "Apron Ally", rep: 3),
                            C("end_sell", "Sell both houses a false trail", "Pragmatic", "done",
                                ending: "rn_sell", title: "Two-House Liar", rep: -4),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Tavern, requireTalkNpc: true,
                        objectiveReadyToast: "Soap-water stills — the noble waits on your word."),
                }
            };
        }

        #endregion

        #region Small — Cursed Wedding Ring

        static ModernQuestArc BuildCursedWeddingRing()
        {
            return new ModernQuestArc
            {
                Id = "cursed_wedding_ring",
                Title = "The Ring That Widows",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A GemStore ring promises forever — every buyer buried a spouse within a season.",
                IntroStageId = "cw1",
                Stages = new ModernQuestStage[]
                {
                    S("cw1", "Forever in Gold",
                        "The jeweler sweats. The ring whispers vows in a dead voice. Break the curse, sell it onward, or wear it and dare the season.",
                        "Handle the ring at a GemStore",
                        new[]
                        {
                            C("end_break", "Break the curse", "Mercy", "done",
                                ending: "cw_break", title: "Vow-Breaker", rep: 5),
                            C("end_sell", "Sell it to a rival house", "Pragmatic", "done",
                                ending: "cw_sell", title: "Widow Broker", rep: -5),
                            C("end_wear", "Wear it", "Defiance", "done",
                                ending: "cw_wear", armor: "ring_of_crimson_pact", title: "Season-Daring", rep: -1),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.GemStore,
                        objectiveReadyToast: "Gold cools — the ring accepts your choice."),
                }
            };
        }

        #endregion

        #region Small — Ghost Love Letter

        static ModernQuestArc BuildGhostLoveLetter()
        {
            return new ModernQuestArc
            {
                Id = "ghost_love_letter",
                Title = "Letters From a Dead Hand",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A Bookseller finds love letters still arriving — signed by a spouse buried last spring.",
                IntroStageId = "gl1",
                Stages = new ModernQuestStage[]
                {
                    S("gl1", "Ink After Burial",
                        "The living recipient wants peace or a reunion. Deliver a final goodbye, burn the channel, or keep the ghost writing for coin.",
                        "Settle the letters at a Bookseller",
                        new[]
                        {
                            C("end_goodbye", "Help write a final goodbye", "Mercy", "done",
                                ending: "gl_bye", title: "Last Courier", rep: 4),
                            C("end_burn", "Burn the channel", "Defiance", "done",
                                ending: "gl_burn", title: "Ink-Burner", rep: 2),
                            C("end_keep", "Keep the ghost writing for coin", "Pragmatic", "done",
                                ending: "gl_keep", title: "Ghost Ghostwriter", rep: -3),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Bookseller, requireTalkNpc: true,
                        objectiveReadyToast: "Fresh ink dries — the dead hand waits on your reply."),
                }
            };
        }

        #endregion

        #region Small — Giant Heirloom

        static ModernQuestArc BuildGiantHeirloom()
        {
            return new ModernQuestArc
            {
                Id = "giant_heirloom",
                Title = "The Drunk Giant's Thumb-Ring",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A GeneralStore displays a 'decorative hoop' — a drunk giant's lost thumb-ring, still warm.",
                IntroStageId = "gh1",
                Stages = new ModernQuestStage[]
                {
                    S("gh1", "Too Large for a Door",
                        "The giant sobs outside town for the ring. The store wants it sold. A cave nearby holds the rest of the giant's 'small' treasures — and tempers.",
                        "Trace the ring at a GeneralStore",
                        new[]
                        {
                            C("ask", "Ask who sold it", "Press for Truth", "gh2"),
                            C("buy", "Buy it to return", "Mercy", "gh2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.GeneralStore,
                        objectiveReadyToast: "A cave map comes free with the hoop — the giant's den waits."),
                    S("gh2", "Cave of Small Things",
                        "Return the ring, keep a 'pebble' of gold, or pick a fight with a weeping mountain.",
                        "Face the giant in the cave",
                        new[]
                        {
                            C("end_return", "Return the thumb-ring", "Mercy", "done",
                                ending: "gh_return", title: "Giant's Friend", rep: 6),
                            C("end_pebble", "Return ring, keep a gold pebble", "Pragmatic", "done",
                                ending: "gh_pebble", title: "Pebble Trader", rep: 2),
                            C("end_fight", "Fight for the whole hoard", "Defiance", "done",
                                ending: "gh_fight", weapon: "barrow_warden", title: "Hoard-Raider", rep: -4),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "The cave stills — the giant waits on your hands."),
                }
            };
        }

        #endregion

        #region Small — Escaped Slime

        static ModernQuestArc BuildEscapedSlime()
        {
            return new ModernQuestArc
            {
                Id = "escaped_slime",
                Title = "The Alchemist's Soft Mistake",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "An alchemist's escaped slime is eating floorboards in a neighbor's house cellar — politely, then not.",
                IntroStageId = "es1",
                Stages = new ModernQuestStage[]
                {
                    S("es1", "Polite Corrosion",
                        "Track the shimmer into an unsuspecting house. Bottle it for study, dissolve it, or set it on a rival's doorstep.",
                        "Hunt the slime in a house cellar",
                        new[]
                        {
                            C("end_bottle", "Bottle it for the alchemist", "Pragmatic", "done",
                                ending: "es_bottle", title: "Slime-Catcher", rep: 3),
                            C("end_dissolve", "Dissolve it safely", "Mercy", "done",
                                ending: "es_dissolve", title: "Floor-Saver", rep: 5),
                            C("end_rival", "Redirect it to a rival", "Defiance", "done",
                                ending: "es_rival", title: "Soft Saboteur", rep: -4),
                        },
                        requireAnyHouse: true, requiredBuilding: DFLocation.BuildingTypes.Alchemist,
                        objectiveReadyToast: "The shimmer slows — your jar, salt, or spite decides."),
                }
            };
        }

        #endregion

        #region Small — Mute Oracle

        static ModernQuestArc BuildMuteOracle()
        {
            return new ModernQuestArc
            {
                Id = "mute_oracle",
                Title = "The Oracle Who Will Not Speak",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A Temple oracle is mute — except in riddles scratched on slate that answer questions you have not asked.",
                IntroStageId = "mo1",
                Stages = new ModernQuestStage[]
                {
                    S("mo1", "Slate and Silence",
                        "Solve the riddle for a true warning, pay priests to silence the slate, or steal a riddle that names your next enemy.",
                        "Sit with the mute oracle at a Temple",
                        new[]
                        {
                            C("end_solve", "Solve the riddle — take the warning", "Press for Truth", "done",
                                ending: "mo_solve", title: "Riddle-Guest", rep: 4),
                            C("end_silence", "Pay to silence the slate", "Pragmatic", "done",
                                ending: "mo_silence", title: "Quiet Donor", rep: 1),
                            C("end_steal", "Steal the enemy-naming riddle", "Defiance", "done",
                                ending: "mo_steal", armor: "mark_of_silent_spire", title: "Slate-Thief", rep: -3),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Temple, requireTalkNpc: true,
                        objectiveReadyToast: "Chalk dust settles — the oracle's slate accepts your answer."),
                }
            };
        }

        #endregion

        #region Small — Talking Skull

        static ModernQuestArc BuildTalkingSkull()
        {
            return new ModernQuestArc
            {
                Id = "talking_skull",
                Title = "Skull on the Pawn Shelf",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A PawnShop sells a talking skull that insults customers — and occasionally tells the truth.",
                IntroStageId = "ts1",
                Stages = new ModernQuestStage[]
                {
                    S("ts1", "Jaw of Brass Opinions",
                        "Buy it as a companion, bury it with rites, or smash it when it names your secrets aloud.",
                        "Deal with the skull at a PawnShop",
                        new[]
                        {
                            C("end_buy", "Buy the skull", "Pragmatic", "done",
                                ending: "ts_buy", title: "Skull-Keeper", rep: 0),
                            C("end_bury", "Bury it with rites", "Mercy", "done",
                                ending: "ts_bury", title: "Bone-Quieter", rep: 4),
                            C("end_smash", "Smash it", "Defiance", "done",
                                ending: "ts_smash", title: "Jaw-Breaker", rep: 1),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.PawnShop,
                        objectiveReadyToast: "The jaw clicks once — your decision sticks."),
                }
            };
        }

        #endregion

        #region Small — Midnight Duel

        static ModernQuestArc BuildMidnightDuel()
        {
            return new ModernQuestArc
            {
                Id = "midnight_duel",
                Title = "Challenge at the Guild Doors",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.NightWalk,
                HookToast = "A midnight duel challenge is pinned to the GuildHall — your name is already on one side.",
                IntroStageId = "md1",
                Stages = new ModernQuestStage[]
                {
                    S("md1", "Ink and Honor",
                        "Accept and fight, expose the challenger as a fraud, or pay a second to take your place and owe them forever.",
                        "Answer the challenge at the GuildHall at night",
                        new[]
                        {
                            C("end_fight", "Fight the duel", "Defiance", "done",
                                ending: "md_fight", weapon: "siroccos_bite", title: "Midnight Blade", rep: 3),
                            C("end_expose", "Expose the fraud", "Press for Truth", "done",
                                ending: "md_expose", title: "Challenge Witness", rep: 5),
                            C("end_second", "Hire a second — owe a favor", "Pragmatic", "done",
                                ending: "md_second", title: "Favor Debtor", rep: -1),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.GuildHall, requireNight: true,
                        objectiveReadyToast: "Torchlight and steel — the challenge is yours to answer."),
                }
            };
        }

        #endregion

        #region Small — Counterfeit Press

        static ModernQuestArc BuildCounterfeitPress()
        {
            return new ModernQuestArc
            {
                Id = "counterfeit_press",
                Title = "Press Under the Hearth",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A loose hearthstone shifts beneath your boot, revealing a soot-blackened coin press and a handful of freshly stamped gold pieces still warm to the touch. Whoever lives here is running a quiet counterfeiting ring right under the watch's nose.",
                IntroStageId = "cf1",
                Stages = new ModernQuestStage[]
                {
                    S("cf1", "Almost Gold",
                        "Smash the press, take a cut to look away, or mark every false coin for the watch.",
                        "Find the press in a house",
                        new[]
                        {
                            C("end_smash", "Smash the press", "Defiance", "done",
                                ending: "cf_smash", title: "Press-Breaker", rep: 6),
                            C("end_cut", "Take a cut to look away", "Pragmatic", "done",
                                ending: "cf_cut", title: "Quiet Partner", rep: -5),
                            C("end_mark", "Mark the coins for the watch", "Mercy", "done",
                                ending: "cf_mark", title: "Coin-Marker", rep: 4),
                        },
                        requireAnyHouse: true,
                        objectiveReadyToast: "The press cools — your choice stamps the ending."),
                }
            };
        }

        #endregion

        #region Small — Frost Courier

        static ModernQuestArc BuildFrostCourier()
        {
            return new ModernQuestArc
            {
                Id = "frost_courier",
                Title = "The Courier's Last Breath",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.NightWalk,
                HookToast = "A frost-bitten courier collapses in a Tavern doorway at night — the message must still move.",
                IntroStageId = "fc1",
                Stages = new ModernQuestStage[]
                {
                    S("fc1", "Blue Lips, Sealed Words",
                        "Deliver the message true, sell it to the highest foe, or burn it and invent kinder news.",
                        "Take the dying message at a Tavern at night",
                        new[]
                        {
                            C("end_true", "Deliver it true", "Oath", "done",
                                ending: "fc_true", armor: "helm_of_night_courier", title: "Last Rider", rep: 6),
                            C("end_sell", "Sell the message", "Pragmatic", "done",
                                ending: "fc_sell", title: "Cold Broker", rep: -5),
                            C("end_burn", "Burn it — invent kinder news", "Mercy", "done",
                                ending: "fc_burn", title: "Kind Liar", rep: 1),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Tavern, requireNight: true, requireTalkNpc: true,
                        objectiveReadyToast: "Frost melts from the seal — the message is yours to finish."),
                }
            };
        }

        #endregion

        #region Small — Cursed Mirror

        static ModernQuestArc BuildCursedMirror()
        {
            return new ModernQuestArc
            {
                Id = "cursed_mirror",
                Title = "Fitting-Room Mirror",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A ClothingStore mirror shows customers as they will die — sales have never been better, or worse.",
                IntroStageId = "cm1",
                Stages = new ModernQuestStage[]
                {
                    S("cm1", "Future in Glass",
                        "Shatter it, buy it for yourself, or leave it and warn the next customer.",
                        "Face the mirror in a ClothingStore",
                        new[]
                        {
                            C("end_shatter", "Shatter the mirror", "Defiance", "done",
                                ending: "cm_shatter", title: "Glass-Breaker", rep: 3),
                            C("end_buy", "Buy it for yourself", "Pragmatic", "done",
                                ending: "cm_buy", armor: "formal_cloak_of_venom_court", title: "Future-Watcher", rep: -2),
                            C("end_warn", "Leave it — warn the next customer", "Mercy", "done",
                                ending: "cm_warn", title: "Fitting Witness", rep: 4),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.ClothingStore,
                        objectiveReadyToast: "The glass dims — your choice is the last reflection."),
                }
            };
        }

        #endregion

        #region Small — Mimic Chest

        static ModernQuestArc BuildMimicChest()
        {
            return new ModernQuestArc
            {
                Id = "mimic_chest",
                Title = "The Chest That Grins",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.RelicDrop,
                HookToast = "A dungeon rumor sticks to a found key: a mimic chest that bargains instead of biting — sometimes.",
                IntroStageId = "mc1",
                Stages = new ModernQuestStage[]
                {
                    S("mc1", "Teeth and Terms",
                        "In the dungeon the chest grins. Feed it a secret for loot, kill it for the hoard, or befriend it as a traveling vault.",
                        "Find the grinning chest in a dungeon",
                        new[]
                        {
                            C("end_feed", "Feed it a secret for loot", "Pragmatic", "done",
                                ending: "mc_feed", armor: "cuirass_of_carry_toll", title: "Secret Feeder", rep: 0),
                            C("end_kill", "Kill it for the hoard", "Defiance", "done",
                                ending: "mc_kill", weapon: "ashblade_of_wayrest", title: "Mimic-Slayer", rep: 2),
                            C("end_friend", "Befriend it as a vault", "Mercy", "done",
                                ending: "mc_friend", title: "Chest-Friend", rep: 3),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "The grin widens — bargain, blade, or friendship."),
                }
            };
        }

        #endregion
    }
}
