// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Living Iliac Bay Wave 2: 5 epic + 10 medium + 15 small handcrafted arcs (30 total).
    /// Partial of ModernQuestCatalog so C/S helpers stay shared. Brings catalog to 60 arcs.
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

        #region Arc: The Dreaming Frost-Wyrm

        static ModernQuestArc BuildFrostWyrm()
        {
            return new ModernQuestArc
            {
                Id = "frost_wyrm",
                Title = "The Dreaming Frost-Wyrm",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.RareDiscovery,
                HookToast = "Salt-rimed frost blooms along your cuff. Something ancient under a sea ruin is dreaming your name.",
                IntroStageId = "fw1",
                Stages = new ModernQuestStage[]
                {
                    S("fw1", "Harbor That Won't Thaw",
                        "Dockhands swear the harbor crust freezes from beneath the pilings rather than the wind. Fishermen wake from shared dreams of a pale eye wider than a war galley. A water-stained chapel chronicle names a frost-wyrm pinned under the coastal ruins, asleep yet still thinking.",
                        "Check library records for the coastal seal",
                        new[]
                        {
                            C("read", "Search the library archives for the seal", "Press for Truth", "fw2"),
                            C("dock", "Walk the frozen quays with the dockhands first", "Mercy", "fw2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Library,
                        objectiveReadyToast: "A frost-stiff folio names the sunken ruin and the wyrm sleeping below."),
                    S("fw2", "Temple of Salt and Ice",
                        "Local priests admit they have been holding quiet vigils against 'the white sleep.' Their censers gutter out and rime climbs the stone font. They plead with you to face the sealed mind before it locks every harbor on the coast in dead ice.",
                        "Seek counsel at a temple",
                        new[]
                        {
                            C("bless", "Accept their salt blessing and head down", "Oath", "fw3"),
                            C("doubt", "Press them on what the temple hid about the seal", "Press for Truth", "fw3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Temple, requireTalkNpc: true,
                        objectiveReadyToast: "The temple bell cracks with cold. The coastal ruin lies open to you."),
                    S("fw3", "Eye Beneath the Chapel",
                        "Deep in the drowned vault, the frost-wyrm coils through blue glacier stone like a fallen spire. Its voice arrives as heavy winter pressure: wake me cleanly, bargain for a truce, or shatter the dream-heart turning the bay to glass. Its pale eye never blinks.",
                        "Confront the dreaming wyrm in a dungeon",
                        new[]
                        {
                            C("wake", "Offer to wake it gently", "Mercy", "fw4"),
                            C("bargain", "Negotiate a binding truce for the coast", "Pragmatic", "fw4"),
                            C("threat", "Raise steel against the dream-heart", "Defiance", "fw4b"),
                        },
                        requiresDungeon: true, requiredFoes: 2, requireTalkNpc: true,
                        objectiveReadyToast: "Cracked ice parts before the pale eye. The frost-wyrm is listening."),
                    S("fw4", "Covenant of Thaw",
                        "The wyrm's dream-heart beats like a cold moon trapped in quartz. Wake it as an ally and the coast trades warmth for a fierce guardian; bargain and keep it half-slumbering; shatter the heart and end the dream, even if its dying gale batters every pier.",
                        "Decide the dream-heart's fate",
                        new[]
                        {
                            C("end_wake", "Wake the wyrm and bind it as coastal guardian", "Mercy", "done",
                                ending: "frost_wake", weapon: "winters_oath", armor: "cloak_of_harbor_fog",
                                title: "Frost-Speaker", rep: 10, factions: FD(10, 4, 4, 6, -4, true)),
                            C("end_bargain", "Strike a bargain to keep it half-asleep", "Pragmatic", "done",
                                ending: "frost_bargain", weapon: "tempests_reckoning", armor: "torc_of_tempest_claim",
                                title: "Harbor Broker", rep: 3, factions: FD(2, 4, 2, -2, 4, true)),
                            C("end_shatter", "Shatter the dream-heart and end it", "Defiance", "done",
                                ending: "frost_shatter", weapon: "oathbreaker", armor: "amulet_of_ash_crowned",
                                title: "Dream-Breaker", rep: -8, factions: FD(-6, -2, 4, -8, 6, true)),
                        }, combat: true),
                    S("fw4b", "Heart of Glass",
                        "Your blade touches the cold crystal and the wyrm's grief erupts into a shrieking indoor squall. Drive the strike home now, or pull back and lay the temple's fresh wards before the bay pays for your pride.",
                        "Finish or reseal the dream-heart in the dungeon",
                        new[]
                        {
                            C("end_kill", "Shatter the heart and claim Winter's Oath", "Defiance", "done",
                                ending: "frost_kill", weapon: "winters_oath", armor: "helm_of_iliac_watch",
                                title: "Ice-Reaver", rep: -6, factions: FD(-4, 2, 6, -6, 4, true)),
                            C("end_relent", "Hold back and reseal it with temple rites", "Mercy", "done",
                                ending: "frost_reseal", weapon: "vigil_of_saint_pelin", armor: "round_of_saint_pelin",
                                title: "Salt Warden", rep: 7, weapon2: "wyrmdream_fang", factions: FD(6, 2, 2, 10, -4, true)),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "Fractures spiderweb across the dream-heart. Steel or mercy must finish it."),
                }
            };
        }

        #endregion

        #region Arc: The Magistrate's Second Face

        static ModernQuestArc BuildDoppelMagistrate()
        {
            return new ModernQuestArc
            {
                Id = "doppel_magistrate",
                Title = "The Magistrate's Second Face",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A palace footman drops his tray, swearing the magistrate just exited through opposite wings at once.",
                IntroStageId = "dm1",
                Stages = new ModernQuestStage[]
                {
                    S("dm1", "Two Shadows, One Chair",
                        "Courtiers laugh too brightly while two contradictory writs arrive before noon under the same signet. A pale steward corners you behind a pillar: one man is flesh and blood, and the other is a changeling wearing noble habits like borrowed gloves.",
                        "Investigate the rumor inside a palace",
                        new[]
                        {
                            C("follow", "Shadow the magistrate's appointments", "Press for Truth", "dm2"),
                            C("steward", "Shield the steward who tipped you off", "Mercy", "dm2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Palace, requireTalkNpc: true,
                        objectiveReadyToast: "Whispered schedules confirm it: one title, two sets of muddy boots."),
                    S("dm2", "Gold That Remembers Faces",
                        "Bank registers show heavy withdrawals signed in the magistrate's hand beside a twin signature whose final loop turns slightly wrong. The gold leads toward a planar factor who buys mortal likenesses like cattle, and the tellers refuse to meet your eyes.",
                        "Trace the forged withdrawals at a bank",
                        new[]
                        {
                            C("ledger", "Force both ledgers out onto the counter", "Defiance", "dm3"),
                            C("bribe", "Pay a frightened teller for the quiet truth", "Pragmatic", "dm3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Bank,
                        objectiveReadyToast: "The ink curls faintly wrong on the page. The changeling's trail runs deep."),
                    S("dm3", "Vault of Borrowed Blood",
                        "Beneath the town sits a subterranean gallery lined with breathing silver mirrors. The changeling waits beside one frame while the real magistrate hangs half-conscious inside another. Through the glass, their planar patron whispers easy terms.",
                        "Confront the changeling in a dungeon",
                        new[]
                        {
                            C("free", "Pull the true magistrate free first", "Mercy", "dm4"),
                            C("parley", "Hear out the changeling's offer", "Pragmatic", "dm4"),
                            C("patron", "Demand the planar patron step out of the glass", "Press for Truth", "dm4b"),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "Silver mist parts across the gallery. The vault of borrowed blood lies open."),
                    S("dm4", "Which Face Rules",
                        "Two identical men kneel on the flagstones. One weeps salt tears; the other smiles with one tooth too many. The crown will accept whichever man walks upstairs with you, and the Bay will live under your choice.",
                        "Decide which magistrate returns to court",
                        new[]
                        {
                            C("end_true", "Restore the true magistrate and break the mask", "Mercy", "done",
                                ending: "doppel_true", weapon: "court_of_venom", armor: "formal_cloak_of_venom_court",
                                title: "Facebreaker", rep: 11, factions: FD(6, 4, 10, 4, -8, true)),
                            C("end_mask", "Keep the changeling on a quiet leash", "Pragmatic", "done",
                                ending: "doppel_leash", weapon: "vespers_edge", armor: "kite_of_the_pale_ledger",
                                title: "Mask-Broker", rep: -4, factions: FD(-4, 6, -4, -2, 10, true)),
                            C("end_wear", "Claim the stolen likeness and the chair", "Defiance", "done",
                                ending: "doppel_wear", weapon: "oathbreaker", armor: "gauntlets_of_quiet_knives",
                                title: "Second Magistrate", rep: -14, factions: FD(-8, 6, -8, -6, 14, true)),
                        }, combat: true),
                    S("dm4b", "Patron in the Silver",
                        "The planar factor steps out of the mirror like ink spreading in water: a polite creditor of stolen names. It offers titles, clean steel, and a painless erasure of the old line. Refuse and draw steel, or accept and become its favored silhouette.",
                        "Answer the patron of faces in the dungeon",
                        new[]
                        {
                            C("end_refuse", "Refuse and shatter every mirror in the room", "Defiance", "done",
                                ending: "doppel_refuse", weapon: "crimson_vow", armor: "buckler_of_broken_oaths",
                                title: "Mirror-Slayer", rep: 8, factions: FD(8, 2, 6, 6, -6, true)),
                            C("end_accept", "Accept the patron's silhouette", "Pragmatic", "done",
                                ending: "doppel_accept", weapon: "court_of_venom", armor: "ring_of_vesper_ink",
                                title: "Silhouette Consort", rep: -12, factions: FD(-8, 4, -6, -8, 12, true)),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 4,
                        objectiveReadyToast: "The silver glass fogs with cold breath. The patron waits for your answer."),
                }
            };
        }

        #endregion


        #region Arc: The Soul-Minted Coin

        static ModernQuestArc BuildSpiritForge()
        {
            return new ModernQuestArc
            {
                Id = "spirit_forge",
                Title = "The Soul-Minted Coin",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.CityHappening,
                HookToast = "Whispered coins are making the rounds, humming softly near sleeping folk, struck beneath an ordinary roof.",
                IntroStageId = "so1",
                Stages = new ModernQuestStage[]
                {
                    S("so1", "House That Hums",
                        "An ordinary townhouse vibrates softly after dusk. The landlord blames settling masonry, yet the floorboards buzz against your soles: deep under the hearth, an ancient Ayleid spirit-forge still breathes, pressing mortal souls into gold that buys quiet obedience.",
                        "Enter a local residence",
                        new[]
                        {
                            C("knock", "Knock as a neighbor, then trace gem-shop buyers", "Mercy", "so2"),
                            C("force", "Pry the cellar latch, then lean on the pawnshop", "Defiance", "so2b"),
                        },
                        requireAnyHouse: true,
                        objectiveReadyToast: "The floorboards thrum like a minting press. The house will let you in."),
                    S("so2", "Gold With a Pulse",
                        "A jeweler's clerk goes chalk-white when you slide one humming crown across his velvet tray. Wealthy patrons pay double for 'lucky' gold that leaves debtors strangely compliant. His ledger points straight back beneath the town.",
                        "Trace the soul-gold at a gem shop",
                        new[]
                        {
                            C("gem", "Demand the clerk's full list of buyers", "Press for Truth", "so3"),
                            C("gem_soft", "Buy a single coin and follow its pull", "Pragmatic", "so3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.GemStore, requireTalkNpc: true,
                        objectiveReadyToast: "The gold hums against the velvet. The forge's buyers now have names."),
                    S("so2b", "Pawned Pulse",
                        "A sweating pawnbroker swears the humming crowns keep finding their way back into his tray while their owners sleep. He sketches a hidden stair under the same townhouse you left, paid for in quiet hush-money.",
                        "Press a pawnbroker for the cellar map",
                        new[]
                        {
                            C("pawn", "Pay his hush-price and take the sketch", "Pragmatic", "so3"),
                            C("pawn_threat", "Lean across the counter until he marks the stair", "Defiance", "so3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.PawnShop, requireTalkNpc: true,
                        objectiveReadyToast: "Curled pawn tickets mark the stair. The spirit-forge lies below."),
                    S("so3", "Stairs Into the Mint",
                        "Beneath the townhouse, dressed Ayleid steps drop into a ringing vault of hot molds and weeping half-souls clung to iron dies. The forge's bound mind offers you a partnership: feed it only the guilty and enrich the worthy, or smash the dies and starve every buyer upstairs.",
                        "Descend into the spirit-forge in a dungeon",
                        new[]
                        {
                            C("partner", "Hear out the forge's terms", "Pragmatic", "so4"),
                            C("free", "Release the trapped half-souls first", "Mercy", "so4"),
                            C("smash", "Prepare to shatter the coin-dies", "Defiance", "so4b"),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "The Ayleid stair unseals. The soul-mint waits beneath the hearth."),
                    S("so4", "Coin or Conscience",
                        "Three glowing coin-dies hover above the anvil like caged stars. Strike only fair gold from willing oaths, melt every die to free the dead, or take the forge's stamp for yourself and carry its pulse in your purse.",
                        "Decide the soul-mint's fate",
                        new[]
                        {
                            C("end_righteous", "Bind the mint to willing oaths alone", "Mercy", "done",
                                ending: "forge_fair", weapon: "vespers_edge", armor: "gauntlets_of_fair_coin",
                                title: "Fair-Mint Warden", rep: 9, factions: FD(8, 4, 4, 6, -4, true)),
                            C("end_melt", "Melt the dies and release every stamped soul", "Defiance", "done",
                                ending: "forge_melt", weapon: "barrow_warden", armor: "bracer_of_barrow_dust",
                                title: "Die-Breaker", rep: 6, factions: FD(8, -6, 2, 6, -6, true)),
                            C("end_claim", "Claim the mint and keep its pulse", "Pragmatic", "done",
                                ending: "forge_claim", weapon: "crimson_vow", armor: "ring_of_crimson_pact",
                                title: "Soul-Mint Heir", rep: -10, factions: FD(-8, 8, -4, -6, 12, true)),
                        }, combat: true),
                    S("so4b", "Dies Under Hammer",
                        "Your first blow cracks the master die, and every humming coin upstairs shrieks in unison. Finish breaking the press while the forge-spirit claws for your name, or pull back and seal the stair before the beams give way on sleeping tenants.",
                        "Smash or seal the mint in the dungeon",
                        new[]
                        {
                            C("end_smash", "Finish smashing the dies and bear the cost", "Defiance", "done",
                                ending: "forge_smash", weapon: "barrow_warden", armor: "boots_of_salt_and_sand",
                                title: "House-Unmaker", rep: 4, factions: FD(6, -4, 2, 4, -4, true)),
                            C("end_spare", "Spare the press and brick up the stair", "Mercy", "done",
                                ending: "forge_seal", weapon: "winters_oath", armor: "cuirass_of_carry_toll",
                                title: "Stair-Sealer", rep: 2, factions: FD(2, 2, 2, 0, 2, true)),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 4,
                        objectiveReadyToast: "The dies ring like cracked bells. Your hammer or your mercy must finish it."),
                }
            };
        }

        #endregion

        #region Arc: Heralds of the Twin Thrones

        static ModernQuestArc BuildHeraldWar()
        {
            return new ModernQuestArc
            {
                Id = "herald_war",
                Title = "Heralds of the Twin Thrones",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.NightWalk,
                HookToast = "Two calm voices trade moves over the dark rooftops, treating this town like a wagered square.",
                IntroStageId = "hw1",
                Stages = new ModernQuestStage[]
                {
                    S("hw1", "Pieces on the Street",
                        "Past midnight, tavern dice settle into rigid ranks that defy chance. Two ageless heralds, one wearing silver and one wearing matte black, are shifting townsfolk like carved pieces. A barmaid swears she saw phantom banners hanging over the square before they vanished.",
                        "Watch for herald signs at a tavern after nightfall",
                        new[]
                        {
                            C("watch", "Study the dice without flinching", "Press for Truth", "hw2"),
                            C("warn", "Urge the patrons to step off the board", "Mercy", "hw2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Tavern, requireNight: true, requireTalkNpc: true,
                        objectiveReadyToast: "The bone dice stall mid-tumble. Both heralds know you are watching."),
                    S("hw2", "Temple as Neutral File",
                        "Priests admit both envoys once knelt in this nave as rival messengers. Their surviving relics clash even in storage: one preaches order through conquest, the other peace through erasure. The clergy beg you to stay neutral, then beg you to pick a side before the roofs catch fire.",
                        "Parley with the rival envoys at the Twin-Throne Truce Bivouac and examine their sealed dispatches.",
                        new[]
                        {
                            C("silver", "Examine the silver herald's doctrine", "Oath", "hw3"),
                            C("black", "Examine the black herald's doctrine", "Pragmatic", "hw3"),
                            C("neither", "Reject both banners and seek a third move", "Defiance", "hw3"),
                        },
                        objectiveReadyToast: "Envoy writs examined. Decide how to play the next move.",
                        setPieceId: "qsp_parley_bivouac",
                        setPieceSiteName: "Twin-Throne Truce Bivouac",
                        setPieceNpcName: "Herald Envoy Darian",
                        setPieceNpcLine: "Both thrones agreed to camp outside the walls until a third hand reads the tally. Inspect the writs on the crates and tell us which court broke truce first.",
                        setPieceClueLines: new[] {
                            "Sealed Requisition: Troop rations signed three days before the truce was even declared.",
                            "Banner Truce Writ: Clauses rewritten in fresh ink to strip the town neutral charter."
                        }),
                    S("hw3", "Vault of Captured Moves",
                        "Deep in a subterranean vault, chalk maps redraw the town's lanes on their own, rubbing out names and swapping allegiances overnight. Twin silhouettes step out of the torch-smoke, offering you a piece's rank or daring you to flip the whole table.",
                        "Confront the heralds in a dungeon vault",
                        new[]
                        {
                            C("silver_side", "Stand behind the silver banner", "Mercy", "hw4"),
                            C("black_side", "Stand behind the black banner", "Defiance", "hw4"),
                            C("overturn", "Kick over the board altogether", "Pragmatic", "hw4b"),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "The chalk maps shift beneath your boots. The Twin Thrones await your move."),
                    S("hw4", "Check Against the Town",
                        "Your chosen envoy crowns your shoulder with cold light. Strike down the rival herald, bind both under a strict truce, or turn on your patron and strip both courts bare while the sleeping town upstairs never guesses how close it came.",
                        "End the heralds' wager",
                        new[]
                        {
                            C("end_finish", "Cut down the rival herald", "Defiance", "done",
                                ending: "herald_finish", weapon: "tempests_reckoning", armor: "pauldron_left_oathbound",
                                title: "Throne-Finisher", rep: -5, factions: FD(-4, 0, 6, -4, 4, true)),
                            C("end_geas", "Bind both envoys under a peace-geas", "Mercy", "done",
                                ending: "herald_geas", weapon: "vigil_of_saint_pelin", armor: "amulet_of_hollow_vigil",
                                title: "Board-Peacemaker", rep: 10, factions: FD(10, 4, 6, 8, -6, true)),
                            C("end_leftover", "Betray your color and loot both courts", "Pragmatic", "done",
                                ending: "herald_loot", weapon: "court_of_venom", armor: "formal_cloak_of_venom_court",
                                title: "Twin-Thief", rep: -11, factions: FD(-6, 6, -10, -6, 12, true)),
                        }, combat: true),
                    S("hw4b", "Board Broken",
                        "You scatter the living maps across the floor. Both heralds shriek like split bronze. Without their rules they will turn crueler unless you lock them in this vault, banish them beyond mortal towns, or claim the board as the sole player left.",
                        "Cage, exile, or claim the game in the dungeon",
                        new[]
                        {
                            C("end_cage", "Lock both heralds inside the vault", "Mercy", "done",
                                ending: "herald_cage", weapon: "winters_oath", armor: "helm_of_night_courier",
                                title: "Board-Jailer", rep: 7, factions: FD(6, 2, 2, 6, -3, true)),
                            C("end_exile", "Exile both beyond mortal borders", "Oath", "done",
                                ending: "herald_exile", weapon: "vespers_edge", armor: "cloak_of_harbor_fog",
                                title: "Horizon Herald", rep: 5, factions: FD(6, 2, 4, 4, -2, true)),
                            C("end_player", "Claim the board as the only player", "Defiance", "done",
                                ending: "herald_player", weapon: "oathbreaker", armor: "mark_of_silent_spire",
                                title: "Lone Piece", rep: -9, factions: FD(-6, 4, -6, -6, 10, true)),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 4,
                        objectiveReadyToast: "The chalk board shatters. Cage, exile, or claim them before they redraw the town."),
                }
            };
        }

        #endregion


        #region Arc: The Last Blind Oracle

        static ModernQuestArc BuildBlindSeers()
        {
            return new ModernQuestArc
            {
                Id = "blind_seers",
                Title = "The Last Blind Oracle",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.ItemDiscovery,
                HookToast = "A strip of silk-bound vellum carries the lost seal of the Blind Seers, naming a betrayal by your own hands.",
                IntroStageId = "bs1",
                Stages = new ModernQuestStage[]
                {
                    S("bs1", "Prophecy in Blind Ink",
                        "The vellum describes you without writing your name: the traveler who will betray the final oracle. A bookseller takes one look at the wax seal and drains of color. The Order was buried on purpose, yet its last crypt still listens beneath the guilds.",
                        "Consult a bookseller about the Blind Seer script",
                        new[]
                        {
                            C("buy", "Buy the companion folio from under the counter", "Pragmatic", "bs2"),
                            C("press", "Press the bookseller on who erased the Order", "Press for Truth", "bs2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Bookseller,
                        objectiveReadyToast: "The raised ink yields its cipher. The bookseller names the Order's last door."),
                    S("bs2", "Guild That Looked Away",
                        "At the guildhall, two senior elders admit their predecessors helped brick up the Blind Seers after an oracle prophesied a guildmaster's treason. The last seer still breathes down in the sealed vaults, and she has already dreamed your betrayal to the last syllable.",
                        "Confront the elders at a guildhall",
                        new[]
                        {
                            C("shame", "Shame them into handing over the vault key", "Defiance", "bs3"),
                            C("bargain", "Trade silence for a guide and coin", "Pragmatic", "bs3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.GuildHall, requireTalkNpc: true,
                        objectiveReadyToast: "Heavy iron keys turn in old oil. The crypt of the Blind Seers stands unbarred."),
                    S("bs3", "Night Above the Crypt",
                        "The crypt door only yields after sundown. Cold night wind carries the faint shuffle of blindfolded processions long turned to dust. Her voice arrives ahead of the stairs: I have already seen you sell me, spare me, and replace me. Decide which vision you mean to break.",
                        "Visit the Abbey Ruins Above the Crypt, speak with the blind acolyte, and trace the three carved visions.",
                        new[]
                        {
                            C("enter", "Step inside before dawn breaks", "Oath", "bs4"),
                            C("delay", "Wait and look for an unwritten fourth path", "Press for Truth", "bs4b"),
                        },
                        objectiveReadyToast: "Carved visions traced. Ready to decide your path below.",
                        setPieceId: "qsp_scholar_digsite",
                        setPieceSiteName: "Abbey Ruins Above the Crypt",
                        setPieceNpcName: "Acolyte Maren",
                        setPieceNpcLine: "We carved the visions in stone outside the crypt so no guild censor could burn them. Trace all three, then decide whose sight you trust.",
                        setPieceClueLines: new[] {
                            "First Carving: Three empty chairs around a sealed well, dated the winter the guild looked away.",
                            "Second Carving: Hands pressing wax over an open eye, signed with an old magistrate cipher.",
                            "Third Carving: A lantern held at the crypt stair, lighting two different doors."
                        }),
                    S("bs4", "Eyes That Never Opened",
                        "In the deep chamber, the last Blind Oracle sits motionless among sightless stone busts. She lays out three futures without anger: free her and carry her quiet vigil, silence her to protect the guilds' fragile peace, or take her sight and wear the Order's ruin as power.",
                        "Face the Blind Oracle in a dungeon",
                        new[]
                        {
                            C("end_free", "Free her and accept the hollow vigil's grace", "Mercy", "done",
                                ending: "seer_free", weapon: "vigil_of_saint_pelin", armor: "amulet_of_hollow_vigil",
                                title: "Oracle's Witness", rep: 12, factions: FD(10, -4, -4, 10, -4, true)),
                            C("end_silence", "Silence her to spare the guilds", "Pragmatic", "done",
                                ending: "seer_silence", weapon: "vespers_edge", armor: "gauntlets_of_quiet_knives",
                                title: "Quiet Eraser", rep: -3, factions: FD(-4, 8, 6, -6, 4, true)),
                            C("end_steal", "Take her sight and claim the Order's legacy", "Defiance", "done",
                                ending: "seer_steal", weapon: "oathbreaker", armor: "mark_of_silent_spire",
                                title: "Blind Heir", rep: -13, factions: FD(-8, 0, -6, -12, 12, true)),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "Dust settles across the flagstones. The last Blind Oracle waits for your answer."),
                    S("bs4b", "Fourth Vision",
                        "She gives a dry, sightless laugh: there is one road the silk never recorded. Walk out and torch every copy of the prophecy so no one owns tomorrow, or stay and let her strike your name from the ledger so the betrayal has nowhere to land.",
                        "Choose the unwritten path",
                        new[]
                        {
                            C("end_burn", "Burn every copy and leave her free", "Mercy", "done",
                                ending: "seer_burn", weapon: "winters_oath", armor: "helm_of_iliac_watch",
                                title: "Prophecy-Burner", rep: 8, factions: FD(6, 2, 4, 6, -4, true)),
                            C("end_rewrite", "Let her rewrite your name from the silk", "Pragmatic", "done",
                                ending: "seer_rewrite", weapon: "crimson_vow", armor: "ring_of_vesper_ink",
                                title: "Unwritten", rep: 1, factions: FD(0, 2, -2, -2, 6, true)),
                        }),
                }
            };
        }

        #endregion

        #region Medium: Velvet Fang Boutique

        static ModernQuestArc BuildVampireBoutique()
        {
            return new ModernQuestArc
            {
                Id = "vampire_boutique",
                Title = "The Velvet Fang Boutique",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.NightWalk,
                HookToast = "A clothier's shop keeps its brass lamp burning past midnight, and the mannequins grin too wide.",
                IntroStageId = "vb1",
                Stages = new ModernQuestStage[]
                {
                    S("vb1", "After-Hours Fitting",
                        "The clothier never bolts his door after sundown. Late customers leave unsteady and chalk-pale while the tailor promises bespoke alterations that last forever, provided you give up daylight. A nervous regular whispers about a nearby cellar where 'models' sleep standing up.",
                        "Visit a clothing shop after nightfall",
                        new[]
                        {
                            C("try", "Play along and accept a midnight fitting", "Pragmatic", "vb2"),
                            C("probe", "Question the tailor without stepping behind the curtain", "Press for Truth", "vb2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.ClothingStore, requireNight: true,
                        objectiveReadyToast: "Rosewater and cold breath linger on the velvet. The shop's real trade is clear."),
                    S("vb2", "Standing Sleepers",
                        "Inside an ordinary townhouse cellar, half a dozen pale thralls stand propped in fine evening wear. One still whispers a family name through dry lips, and the tailor's swatch book records noble bloodlines by sleeve length.",
                        "Question locals and inspect a residence cellar",
                        new[]
                        {
                            C("free", "Rouse the thralls and cut them loose", "Mercy", "vb3"),
                            C("bait", "Use a thrall's scent to draw out the master", "Pragmatic", "vb3"),
                        },
                        requireAnyHouse: true, requireTalkNpc: true,
                        objectiveReadyToast: "Silk rustles in the dark. The crypt beneath the boutique lies ahead."),
                    S("vb3", "Crypt Couture",
                        "A damp dungeon crypt serves as the master's private showroom. The vampire-couturier lowers his shears and offers immortality tailored in fine silk, or a swift fight to keep his ledger buried.",
                        "End the velvet hunt in a dungeon",
                        new[]
                        {
                            C("end_stake", "Stake the couturier and torch the racks", "Defiance", "done",
                                ending: "vb_stake", weapon: "vigil_of_saint_pelin", title: "Silk-Staker", rep: 8),
                            C("end_deal", "Take a fine cloak and keep the shop's secret", "Pragmatic", "done",
                                ending: "vb_deal", armor: "cloak_of_harbor_fog", title: "Night Client", rep: -5),
                            C("end_cure", "Force a cure for the thralls and bind the master", "Mercy", "done",
                                ending: "vb_cure", title: "Thread-Redeemer", rep: 6),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "The showroom falls silent. The boutique's master waits on your final cut."),
                }
            };
        }

        #endregion

        #region Medium: Ghost Ship Lamp

        static ModernQuestArc BuildHauntedLighthouse()
        {
            return new ModernQuestArc
            {
                Id = "haunted_lighthouse",
                Title = "The Lamp That Calls Ships",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.TavernRumor,
                HookToast = "Sailors mutter about a phantom cog and a harbor beacon that flares on its own, then dies when rescue rows out.",
                IntroStageId = "hl1",
                Stages = new ModernQuestStage[]
                {
                    S("hl1", "Foam Stories",
                        "Deckhands swear a waterlogged cog rides the shoal fog whenever the old harbor lamp blinks off-beat. Behind the tavern bar sits a salt-buckled logbook no local will open. Someone in town values the wreck's cargo more than the dead value rest.",
                        "Gather harbor rumors at a tavern",
                        new[]
                        {
                            C("log", "Pry open the salt-ruined logbook", "Press for Truth", "hl2"),
                            C("bribe", "Buy an old harbor pilot's true bearings", "Pragmatic", "hl2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Tavern, requireTalkNpc: true,
                        objectiveReadyToast: "Salt-stained pages point to a library chart and a drowned beacon."),
                    S("hl2", "Chart of the Wrong Light",
                        "The library's harbor chart marks the lighthouse twice: once in neat survey ink, and once in a dark ring of dried tide-stain. The second mark lines up with a flooded sea-cave cut straight beneath the shoals.",
                        "Check the harbor charts at a library",
                        new[]
                        {
                            C("descend", "Follow the tide-stain straight into the caves", "Defiance", "hl3"),
                            C("bless", "Carry a salt ward down into the dark", "Mercy", "hl3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Library,
                        objectiveReadyToast: "The tide-stain aligns with the rocks. The ghost-ship's sea-cave lies open."),
                    S("hl3", "Crew That Won't Dock",
                        "Inside the cavern, drowned sailors haul crates that drip black seawater onto the stone. Their captain offers you the salvage if you quench the false beacon for good, or hints at a steadier income if you leave the lamp lit for future wrecks.",
                        "Ascend the Shattered Cliffside Watch-Fort, extinguish the false beacon on the mid-terrace, and defeat the Spectral Captain beneath the tall watch-keep.",
                        new[]
                        {
                            C("end_quench", "Quench the false beacon and free the crew", "Mercy", "done",
                                ending: "hl_quench", armor: "cloth_amulet_of_tide_luck", title: "Lamp-Quieter", rep: 7),
                            C("end_burn", "Leave the lamp lit and take a wrecker's cut", "Pragmatic", "done",
                                ending: "hl_burn", weapon: "siroccos_bite", title: "Fog Broker", rep: -6),
                            C("end_sink", "Scuttle the phantom hull and smash the lamp", "Defiance", "done",
                                ending: "hl_sink", title: "Harbor Closer", rep: 4),
                        },
                        objectiveReadyToast: "Spectral Captain laid to rest. Resolve the watch-fort legacy.",
                        setPieceId: "qsp_fort_coastal_watch",
                        setPieceSiteName: "Shattered Cliffside Watch-Fort",
                        setPieceClueLines: new[] {
                            "False Lighthouse Beacon doused -- the phantom fog thins around the keep!",
                            "Stranded Sailor freed -- they point out the Captain anchor-post by the redoubt."
                        },
                        setPieceBossName: "Captain of the Drowned Watch",
                        setPieceBossType: MobileTypes.Ghost,
                        setPieceGuardType: MobileTypes.Zombie,
                        setPiecePreBossToast: "False beacon extinguished! The Spectral Captain fog-ward breaks (-25% Boss HP)."),
                }
            };
        }

        #endregion


        #region Medium: Cursed Portrait

        static ModernQuestArc BuildCursedPortrait()
        {
            return new ModernQuestArc
            {
                Id = "cursed_portrait",
                Title = "The Portrait That Watches Back",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A painted heir in a local manor seems to blink when the candles dip, and the living heir has been missing a season.",
                IntroStageId = "cp1",
                Stages = new ModernQuestStage[]
                {
                    S("cp1", "Oils That Breathe",
                        "Inside a quiet residence, an oil portrait tracks every footstep across the boards. Scullery hands swear the young heir walked straight into the varnish during an autumn supper, and the frame still smells of soured temple myrrh.",
                        "Inspect the portrait inside a residence",
                        new[]
                        {
                            C("touch", "Lay a bare hand against the painted glass", "Defiance", "cp2"),
                            C("ask", "Question the frightened servants first", "Press for Truth", "cp2"),
                        },
                        requireAnyHouse: true,
                        objectiveReadyToast: "Painted eyes follow your cloak. A temple priest may recognize this glaze."),
                    S("cp2", "Blessing or Binding",
                        "A temple curator identifies the varnish as an old soul-trap once commissioned to hush up noble scandals. He offers a counter-rite, though he warns a matching twin frame was recently pawned to someone eager to keep the heir silent forever.",
                        "Seek counsel at a temple",
                        new[]
                        {
                            C("temple", "Take the temple's reversal rite", "Mercy", "cp3"),
                            C("pawn", "Chase the twin portrait to the pawnshop", "Pragmatic", "cp3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Temple, requireTalkNpc: true,
                        objectiveReadyToast: "Incense and pawn marks agree. The trapped heir has an address."),
                    S("cp3", "Frame and Flesh",
                        "Standing beside the matching canvas at the pawnshop, you hold the whole scandal in your hands. Pull the heir back into living air and ruin a proud house, take hush-money to leave the paint dry, or claim the glaze's binding power yourself.",
                        "Settle the portrait's fate at a pawnshop",
                        new[]
                        {
                            C("end_free", "Free the heir and burn both frames", "Mercy", "done",
                                ending: "cp_free", title: "Frame-Breaker", rep: 8),
                            C("end_sell", "Sell your silence to the estate", "Pragmatic", "done",
                                ending: "cp_sell", armor: "gauntlets_of_fair_coin", title: "Oil Broker", rep: -4),
                            C("end_wear", "Claim the binding glaze for yourself", "Defiance", "done",
                                ending: "cp_wear", weapon: "vespers_edge", title: "Painted Sovereign", rep: -7),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.PawnShop,
                        objectiveReadyToast: "Twin canvases face each other across the counter. Your word ends the sitting."),
                }
            };
        }

        #endregion

        #region Medium: Bank Gargoyle

        static ModernQuestArc BuildBankGargoyle()
        {
            return new ModernQuestArc
            {
                Id = "bank_gargoyle",
                Title = "The Vault Gargoyle",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "Clerks hear stone wings scraping above the strongroom after dusk. A gargoyle on the cornice wants to talk.",
                IntroStageId = "bgv1",
                Stages = new ModernQuestStage[]
                {
                    S("bgv1", "Stone That Counts Coin",
                        "Perched above the bank's upper sill, a weathered gargoyle rasps out the names of depositors who cheat widows. It offers a straight trade: break its vault binding and it will recite every embezzler in town. Downstairs, the manager offers silver to chisel its jaw shut.",
                        "Speak with the tellers at a bank",
                        new[]
                        {
                            C("listen", "Climb to the cornice and hear the gargoyle out", "Press for Truth", "bgv2"),
                            C("manager", "Hear the bank manager's price first", "Pragmatic", "bgv2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Bank, requireTalkNpc: true,
                        objectiveReadyToast: "Weathered stone shifts above the sill. The gargoyle is ready to deal."),
                    S("bgv2", "Binding Under Ledger",
                        "After closing, faint runes glow beneath the bullion sacks. The gargoyle's heart is an old stolen keystone built into the foundation. Pry it loose and truth floods the street, along with a hungry stone sentinel.",
                        "Return to the bank after nightfall",
                        new[]
                        {
                            C("free", "Prepare to pry the keystone free", "Mercy", "bgv3"),
                            C("rebind", "Prepare a tighter ward over the stone", "Pragmatic", "bgv3"),
                        },
                        requireNight: true, requiredBuilding: DFLocation.BuildingTypes.Bank,
                        objectiveReadyToast: "Vault runes pulse beneath the sacks. The keystone's trail runs deeper."),
                    S("bgv3", "Wing and Ledger",
                        "Deep in the foundation vault, the gargoyle spreads its cramped wings as guilty names rattle out like gravel. Turn it loose as an ally of the street, silence it for the bank's gold, or shatter it and keep the keystone's ward.",
                        "Decide the gargoyle's fate in a dungeon",
                        new[]
                        {
                            C("end_ally", "Free the gargoyle as an ally of the town", "Mercy", "done",
                                ending: "bgv_ally", armor: "buckler_of_broken_oaths", title: "Stone-Friend", rep: 7),
                            C("end_quiet", "Silence it and take the bank's retainer", "Pragmatic", "done",
                                ending: "bgv_quiet", title: "Ledger Mute", rep: -3),
                            C("end_ward", "Shatter the stone and take the ward", "Defiance", "done",
                                ending: "bgv_ward", weapon: "barrow_warden", title: "Keystone Thief", rep: -5),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "Chalk and granite dust settle. The vault waits on your verdict."),
                }
            };
        }

        #endregion

        #region Medium: Underground Pit

        static ModernQuestArc BuildUndergroundPit()
        {
            return new ModernQuestArc
            {
                Id = "underground_pit",
                Title = "The House With a Pit",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.CityHappening,
                HookToast = "Muffled cheering shakes the wine racks beneath a quiet townhouse after dark.",
                IntroStageId = "up1",
                Stages = new ModernQuestStage[]
                {
                    S("up1", "Cheers Below",
                        "Upstairs, a polite townhouse hosts quiet suppers. Below the cellar hatch, an illicit fighting pit takes wagers in silver and blood. A worried neighbor begs you to look for a smith's apprentice who took a 'night shift' there and never came back.",
                        "Investigate a quiet residence",
                        new[]
                        {
                            C("infil", "Pay the door fee and take a seat ringside", "Pragmatic", "up2"),
                            C("raid", "Kick the cellar latch off its pins", "Defiance", "up2"),
                        },
                        requireAnyHouse: true,
                        objectiveReadyToast: "Shouts rumble through the oak boards. The pit is very real."),
                    S("up2", "Blood Odds",
                        "The pitmaster grins through a broken nose, offering you a share of the purse if you step into the sand. Behind him, iron cages hold more than wild beasts, and an unbarred tunnel at the back reeks of dungeon damp.",
                        "Talk to witnesses and return after nightfall",
                        new[]
                        {
                            C("fight", "Fight your way to the cage keys", "Defiance", "up3"),
                            C("open", "Spring the locks during the main bout", "Mercy", "up3"),
                        },
                        requireTalkNpc: true, requireNight: true,
                        objectiveReadyToast: "Keys clink over blood-wet sand. The tunnel behind the pit stands open."),
                    S("up3", "Beneath the Sand",
                        "The back tunnel opens into a subterranean breeding den packed with hired thugs and bolted pens. Shut the ring down for good, pocket the night's purse and walk, or take the pitmaster's chair for yourself.",
                        "Clear the breeding den in a dungeon",
                        new[]
                        {
                            C("end_end", "Break the ring and free the captives", "Mercy", "done",
                                ending: "up_end", title: "Pit-Closer", rep: 9),
                            C("end_purse", "Claim the wager purse and walk away", "Pragmatic", "done",
                                ending: "up_purse", armor: "cuirass_of_carry_toll", title: "Sand Gambler", rep: -4),
                            C("end_crown", "Take the pitmaster's seat yourself", "Defiance", "done",
                                ending: "up_crown", weapon: "crimson_vow", title: "Under-King", rep: -8),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 4,
                        objectiveReadyToast: "Empty iron cages swing wide. The den awaits your verdict."),
                }
            };
        }

        #endregion

        #region Medium: Dwemer Spider

        static ModernQuestArc BuildDwemerSpider()
        {
            return new ModernQuestArc
            {
                Id = "dwemer_spider",
                Title = "The Brass That Skitters",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A local armorer swears a brass spider dragged a customer's steel helm straight down the coal chute.",
                IntroStageId = "ds1",
                Stages = new ModernQuestStage[]
                {
                    S("ds1", "Click in the Cellar",
                        "The armorer and the weaponsmith share a stone wall and a crawlspace full of dry metallic ticking. A stray Dwemer spider-construct has been scavenging forged iron across town. The smiths want it hammered flat; the construct seems to be searching for a queen-core lost in a nearby ruin.",
                        "Speak with an armorer about the thefts",
                        new[]
                        {
                            C("track", "Follow the brass filings under the hearth", "Press for Truth", "ds2"),
                            C("bait", "Lay out polished steel to draw it into view", "Pragmatic", "ds2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Armorer, requireTalkNpc: true,
                        objectiveReadyToast: "Fine brass dust leads under the forge wall. The construct is close."),
                    S("ds2", "Smith's Bargain",
                        "You pin a small scout-drone beneath your boot. Its lens projects a trembling spark-map of a nearby ruin where its queen-core sleeps. Reunite them and the thefts stop; crush the drone and the rest of the swarm will tear through the forges tonight.",
                        "Follow the trail to a weaponsmith",
                        new[]
                        {
                            C("help", "Agree to recover the dormant queen-core", "Mercy", "ds3"),
                            C("smash", "Crush the drone and hunt the nest down", "Defiance", "ds3"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.WeaponSmith,
                        objectiveReadyToast: "Sparks sketch a dungeon entrance. The brass nest has a name."),
                    S("ds3", "Nest of Gears",
                        "Inside the ruin, the queen-core hums softly among piles of scavenged helms and hinges, dreaming of vanished cities. Reunite it with its swarm so they leave town in peace, break the nest down for the smiths' bounty, or pocket the ticking core for yourself.",
                        "Settle the brass nest in a dungeon",
                        new[]
                        {
                            C("end_reunite", "Reunite the core and swarm to spare the town", "Mercy", "done",
                                ending: "ds_reunite", armor: "mark_of_silent_spire", title: "Gear-Shepherd", rep: 6),
                            C("end_scrap", "Scrap the nest and collect the smiths' coin", "Pragmatic", "done",
                                ending: "ds_scrap", title: "Brass Scrapper", rep: 3),
                            C("end_claim", "Claim the queen-core for yourself", "Defiance", "done",
                                ending: "ds_claim", weapon: "tempests_reckoning", title: "Core-Thief", rep: -6),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "The ticking gears fall quiet. The queen-core waits in your reach."),
                }
            };
        }

        #endregion


        #region Medium: Plague Crow

        static ModernQuestArc BuildPlagueCrow()
        {
            return new ModernQuestArc
            {
                Id = "plague_crow",
                Title = "The Crow on the Scales",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.CityHappening,
                HookToast = "A ragged crow perched on the general merchant's scales is croaking out who will sicken next.",
                IntroStageId = "pc1",
                Stages = new ModernQuestStage[]
                {
                    S("pc1", "Black Prophecy",
                        "From the brass beam of the general store scales, the crow calls out names in a feverish child's voice. Grain prices climb with every croak while the frightened merchant keeps tossing it corn. Neighbors beg you to silence it, or find out if it is telling the truth.",
                        "Confront the crow at a general store",
                        new[]
                        {
                            C("believe", "Listen closely and ask who sent the bird", "Press for Truth", "pc2"),
                            C("cage", "Throw a sack over the bird and cage it", "Defiance", "pc2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.GeneralStore, requireTalkNpc: true,
                        objectiveReadyToast: "The crow rasps out an address and a crypt. This fever has an author."),
                    S("pc2", "Author of Fevers",
                        "After nightfall, the bird's trail leads to a shuttered townhouse where a zealot scribes fever-curses onto hollow bird-bones. The crow itself was a stolen warning from a sealed subterranean shrine.",
                        "Raid the cultist's house after nightfall",
                        new[]
                        {
                            C("seize", "Confiscate the bone-ink and ledgers", "Pragmatic", "pc3"),
                            C("burn", "Throw the cursed bone-scripts into the hearth", "Mercy", "pc3"),
                        },
                        requireAnyHouse: true, requireNight: true,
                        objectiveReadyToast: "Scorched bone-ink curls in the grate. The shrine below lies open."),
                    S("pc3", "Shrine of Names",
                        "Inside the damp dungeon shrine, dozens of carved names hang over a shallow basin of black oil. Smash the basin to spare everyone listed, sell the fever-script to a ruthless buyer, or bind the truthful crow to your own shoulder.",
                        "Travel to the Wayshrine of the Plague Names, tend the three ritual braziers, and confront the shrine keeper.",
                        new[]
                        {
                            C("end_break", "Shatter the shrine and free every name", "Mercy", "done",
                                ending: "pc_break", weapon: "shrinebreakers_broadsword",
                                title: "Name-Breaker", rep: 8),
                            C("end_weapon", "Keep the fever-script for whoever pays", "Pragmatic", "done",
                                ending: "pc_weapon", armor: "ring_of_vesper_ink", title: "Fever Broker", rep: -7),
                            C("end_bind", "Bind the crow as your own watcher", "Defiance", "done",
                                ending: "pc_bind", title: "Crow-Binder", rep: 1),
                        },
                        objectiveReadyToast: "Shrine braziers tended. Ready to pass final judgment.",
                        setPieceId: "qsp_pilgrim_wayshrine",
                        setPieceSiteName: "Wayshrine of the Plague Names",
                        setPieceNpcName: "Sister Orla of the Scales",
                        setPieceNpcLine: "Every name carved on these stones was spared when the fever passed. Tend the braziers so the air clears, then tell me whether this ledger deserves mercy or fire.",
                        setPieceClueLines: new[] {
                            "West Brazier: Dried sage flares cleanly, cutting the bitter smell of old poultices.",
                            "East Brazier: A list of quarantine dates is etched around the iron rim.",
                            "North Sanctum Brazier: The flame reveals who paid to keep the fever quiet."
                        }),
                }
            };
        }

        #endregion

        #region Medium: Orc Banner

        static ModernQuestArc BuildOrcBanner()
        {
            return new ModernQuestArc
            {
                Id = "orc_banner",
                Title = "The Exiled Banner",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "An exiled Orc chieftain stands stiff beside an armorer's rack; his clan's banner was sold as a parlor curiosity.",
                IntroStageId = "ob1",
                Stages = new ModernQuestStage[]
                {
                    S("ob1", "Threads of a People",
                        "The armorer admits he unloaded a blood-dyed war banner to a laughing collector last week. Outside, the scarred chieftain refuses to leave town until the cloth is back in his fist. Honor, not silver, is stitched into every thread.",
                        "Speak with the armorer and the exiled chieftain",
                        new[]
                        {
                            C("honor", "Swear to bring the clan banner back whole", "Oath", "ob2"),
                            C("pay", "Buy the collector's trail from the armorer", "Pragmatic", "ob2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Armorer, requireTalkNpc: true,
                        objectiveReadyToast: "A smudged receipt smells of cellar mold. The banner sits underground."),
                    S("ob2", "Collector's Hole",
                        "The trail ends in a bandit-held trophy vault where cutthroats have nailed the clan standard over a card table as a lucky rag. Fight it free and decide whether honor outweighs what the woven wards are worth.",
                        "Storm the War-Collector Ruined Keep, free the bound banner-bearer in the mid-courtyard, and defeat the War-Collector in the inner redoubt.",
                        new[]
                        {
                            C("end_return", "Return the banner whole with full honor", "Mercy", "done",
                                ending: "ob_return", armor: "pauldron_left_oathbound", title: "Banner-Friend", rep: 9),
                            C("end_split", "Return the cloth while keeping its warded trim", "Pragmatic", "done",
                                ending: "ob_split", title: "Thread-Splitter", rep: 2),
                            C("end_keep", "Claim the war banner for yourself", "Defiance", "done",
                                ending: "ob_keep", weapon: "ashblade_of_wayrest", title: "Banner-Thief", rep: -8),
                        },
                        objectiveReadyToast: "War-Collector Ghorak defeated! Decide the fate of the exiled banner.",
                        setPieceId: "qsp_fort_warlord_keep",
                        setPieceSiteName: "War-Collector Ruined Keep",
                        setPieceClueLines: new[] {
                            "Bound Banner-Bearer freed! They shout the War-Collector weak flank as they rally.",
                            "War-Horn Signal Brazier toppled! No outer reinforcements will answer the inner keep."
                        },
                        setPieceBossName: "War-Collector Ghorak",
                        setPieceBossType: MobileTypes.OrcWarlord,
                        setPieceGuardType: MobileTypes.OrcSergeant,
                        setPiecePreBossToast: "Mid-courtyard disrupted! War-Collector Ghorak guard is broken (-25% Boss HP)."),
                }
            };
        }

        #endregion

        #region Medium: Memory Thief

        static ModernQuestArc BuildMemoryThief()
        {
            return new ModernQuestArc
            {
                Id = "memory_thief",
                Title = "The Bookseller of Blank Hours",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A quiet bookseller hawks journals missing entire weeks, and patrons walk out smiling without knowing why.",
                IntroStageId = "mtb1",
                Stages = new ModernQuestStage[]
                {
                    S("mtb1", "Pages That Forget You",
                        "The shop smells of dried lavender and hot wax. For a modest fee, the bookseller offers to 'trim' bitter memories out of a client's head. One regular stands by the door unable to recall his daughter's face, while behind the counter a brass key hangs on a peg marked 'Archive.'",
                        "Investigate the trade at a bookseller",
                        new[]
                        {
                            C("buy", "Buy a blank day to inspect the ink", "Pragmatic", "mtb2"),
                            C("accuse", "Confront the bookseller across the counter", "Defiance", "mtb2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Bookseller, requireTalkNpc: true,
                        objectiveReadyToast: "Lavender and ozone cling to the brass key. It fits a quiet house nearby."),
                    S("mtb2", "Archive House",
                        "Inside a dark townhouse, glass phials of distilled hours line the pantry shelves. Past midnight is when the thief decants fresh ones, leaving hollow-eyed donors propped in chairs like unread folios.",
                        "Enter the archive house after nightfall",
                        new[]
                        {
                            C("wake", "Rouse the dazed donors from their chairs", "Mercy", "mtb3"),
                            C("steal", "Pocket a phial of borrowed skill first", "Pragmatic", "mtb3"),
                        },
                        requireAnyHouse: true, requireNight: true,
                        objectiveReadyToast: "Glass phials clink in the dark. The thief's deeper vault lies below."),
                    S("mtb3", "Vault of Hours",
                        "Below ground sits a vault stacked with years of stolen life, labeled by grief and trade. Return every hour to its owner, step into the editor's apron yourself, or smash the racks so no one owns another's mind.",
                        "End the memory trade in a dungeon",
                        new[]
                        {
                            C("end_return", "Unstopper every phial and return the hours", "Mercy", "done",
                                ending: "mtb_return", title: "Hour-Restorer", rep: 10),
                            C("end_editor", "Take over the trade as the new editor", "Pragmatic", "done",
                                ending: "mtb_editor", armor: "ring_of_vesper_ink", title: "Blank Editor", rep: -9),
                            C("end_smash", "Shatter the vault and burn the ledgers", "Defiance", "done",
                                ending: "mtb_smash", weapon: "oathbreaker", title: "Shelf-Breaker", rep: 4),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "Bottled years tremble on the shelves. The vault awaits your final edit."),
                }
            };
        }

        #endregion

        #region Medium: Werewolf Judge

        static ModernQuestArc BuildWerewolfJudge()
        {
            return new ModernQuestArc
            {
                Id = "werewolf_judge",
                Title = "The Moonlit Bench",
                Tier = ModernQuestTier.Medium,
                Hook = ModernQuestHookKind.NightWalk,
                HookToast = "Palace hearings drag past midnight, and the magistrate's eyes catch torchlight like a hound's.",
                IntroStageId = "wj1",
                Stages = new ModernQuestStage[]
                {
                    S("wj1", "Howl in the Gavel",
                        "Late-night hearings at the palace keep ending with condemned prisoners vanishing from their cells before sunrise. Clerks whisper that the judge patrols the battlements under the full moon, and a shackled debtor begs you to follow the howl.",
                        "Attend a palace hearing after nightfall",
                        new[]
                        {
                            C("watch", "Keep your eyes locked on the judge's hands", "Press for Truth", "wj2"),
                            C("aid", "Slip the prisoner a lockpick first", "Mercy", "wj2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Palace, requireNight: true, requireTalkNpc: true,
                        objectiveReadyToast: "Claw-scores on the oak rail confirm it. The trail leads out of the palace."),
                    S("wj2", "Walls Under Moon",
                        "On the cold outer wall, the scarlet judicial robe lies folded neatly beside muddy pawprints. An answering howl rolls up from the old gallows yard, where a drainage grate drops straight into a dungeon den.",
                        "Follow the moonlit trail after nightfall",
                        new[]
                        {
                            C("hunt", "Track the pack straight into their den", "Defiance", "wj3"),
                            C("parley", "Approach under a cold truce to hear them out", "Pragmatic", "wj3"),
                        },
                        requireNight: true,
                        objectiveReadyToast: "Pawprints vanish down a stone throat. The moonlit bench still sits below."),
                    S("wj3", "Sentence of the Pack",
                        "In the blood-scented cavern, the judge faces you half-shifted, offering a grim bargain: bind the pack to hunt only true murderers and reform the court, expose them and hang the robe for good, or claim their feral law as your own.",
                        "Pass judgment on the pack in a dungeon",
                        new[]
                        {
                            C("end_reform", "Bind the pack and reform the night court", "Mercy", "done",
                                ending: "wj_reform", armor: "helm_of_iliac_watch", title: "Moon Arbiter", rep: 8),
                            C("end_expose", "Cut down the pack and expose the bench", "Defiance", "done",
                                ending: "wj_expose", weapon: "winters_oath", title: "Gavel-Hunter", rep: 5),
                            C("end_curse", "Embrace the pack's bloody law", "Pragmatic", "done",
                                ending: "wj_curse", weapon: "crimson_vow", title: "Bench-Wolf", rep: -6),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "The snarling dies down across the cavern. Your sentence is final."),
                }
            };
        }

        #endregion


        #region Small: Singing Sword

        static ModernQuestArc BuildSingingSword()
        {
            return new ModernQuestArc
            {
                Id = "singing_sword",
                Title = "The Hearth-Stuck Songblade",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A blade wedged in a weaponsmith's coals hums softly and refuses to budge for boastful hands.",
                IntroStageId = "ss1",
                Stages = new ModernQuestStage[]
                {
                    S("ss1", "Song in the Coals",
                        "Wedged straight through the forge brick, the sword hums a dead champion's final oath. Draw it free for yourself, leave it as a ward over the smithy, or let a rival pay you to quench its iron cold.",
                        "Examine the blade at a weaponsmith",
                        new[]
                        {
                            C("end_pull", "Draw the singing blade from the coals", "Defiance", "done",
                                ending: "ss_pull", weapon: "vespers_edge", title: "Hearth-Drawer", rep: 4),
                            C("end_leave", "Leave it planted as a blessing on the forge", "Mercy", "done",
                                ending: "ss_leave", title: "Song Warden", rep: 5),
                            C("end_quench", "Quench its song for a rival's silver", "Pragmatic", "done",
                                ending: "ss_quench", title: "Song-Quieter", rep: -3),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.WeaponSmith,
                        objectiveReadyToast: "The banked coals brighten. The hilt waits on your grip."),
                }
            };
        }

        #endregion

        #region Small: Fairy Ring

        static ModernQuestArc BuildFairyRing()
        {
            return new ModernQuestArc
            {
                Id = "fairy_ring",
                Title = "The Ring Outside Town",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.NightWalk,
                HookToast = "Pale mushrooms glow beyond the town wall after dusk, humming with quick, sharp offers.",
                IntroStageId = "fr1",
                Stages = new ModernQuestStage[]
                {
                    S("fr1", "Cap and Bargain",
                        "Thin voices rise from the damp ring, offering a streak of luck, a forgotten true name, or a night of dreamless sleep. Nothing in the grass comes free: pay in memory, swear a binding favor, or kick the ring apart and take your chances.",
                        "Approach the fairy-ring after nightfall",
                        new[]
                        {
                            C("end_luck", "Trade a spare memory for borrowed luck", "Pragmatic", "done",
                                ending: "fr_luck", armor: "cloth_amulet_of_tide_luck", title: "Ring-Lucky", rep: 0),
                            C("end_vow", "Swear a quiet vow to restore a lost name", "Oath", "done",
                                ending: "fr_vow", title: "Name-Returned", rep: 3),
                            C("end_refuse", "Refuse the bargain and kick the caps apart", "Defiance", "done",
                                ending: "fr_refuse", title: "Ring-Breaker", rep: 2),
                        },
                        requireNight: true,
                        objectiveReadyToast: "Pale spores flare in the grass. The ring is open for trade."),
                }
            };
        }

        #endregion

        #region Small: Haunted Strongbox

        static ModernQuestArc BuildHauntedStrongbox()
        {
            return new ModernQuestArc
            {
                Id = "haunted_strongbox",
                Title = "The Debt-Collector's Box",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "An iron strongbox at the bank keeps rapping from the inside, tallying unpaid debts aloud.",
                IntroStageId = "hs1",
                Stages = new ModernQuestStage[]
                {
                    S("hs1", "Knock From Within",
                        "The clerks refuse to walk past the strongbox since it started calling out old balances in a dead collector's rasp. Settle the last entry in his ledger to give him peace, crack the lock with a hammer, or bind the sharp-tongued shade to work for you.",
                        "Inspect the strongbox at a bank",
                        new[]
                        {
                            C("end_pay", "Settle the shade's final ledger entry", "Mercy", "done",
                                ending: "hs_pay", title: "Ledger-Quieter", rep: 5),
                            C("end_smash", "Shatter the iron box and scatter the ash", "Defiance", "done",
                                ending: "hs_smash", title: "Box-Breaker", rep: 1),
                            C("end_hire", "Bind the dead collector to your own purse", "Pragmatic", "done",
                                ending: "hs_hire", armor: "gauntlets_of_fair_coin", title: "Ghost Collector", rep: -2),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Bank,
                        objectiveReadyToast: "The knocking stops abruptly. The shade waits on your terms."),
                }
            };
        }

        #endregion

        #region Small: Runaway Noble

        static ModernQuestArc BuildRunawayNoble()
        {
            return new ModernQuestArc
            {
                Id = "runaway_noble",
                Title = "The Noble in Apron Strings",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.TavernRumor,
                HookToast = "A missing noble heir is scrubbing tankards in a tavern kitchen while two houses bid for their return.",
                IntroStageId = "rn1",
                Stages = new ModernQuestStage[]
                {
                    S("rn1", "Soap and Coronet",
                        "The new kitchen hand has spotless court diction and fingers stained with fine ink rather than lye. Escort them home for noble favor, slip them out the back lane with a cloak, or sell both rival houses a different false trail.",
                        "Find the runaway noble at the Roadside Wayfarer Camp, check their belongings, and decide how to handle their flight.",
                        new[]
                        {
                            C("end_return", "Escort the heir safely back to their house", "Mercy", "done",
                                ending: "rn_return", title: "Quiet Escort", rep: 4),
                            C("end_vanish", "Help them slip out of town unseen", "Defiance", "done",
                                ending: "rn_vanish", armor: "cloak_of_harbor_fog", title: "Apron Ally", rep: 3),
                            C("end_sell", "Sell false leads to both houses for coin", "Pragmatic", "done",
                                ending: "rn_sell", title: "Two-House Liar", rep: -4),
                        },
                        objectiveReadyToast: "You have the full story. Decide how to settle the runaway fate.",
                        setPieceId: "qsp_refugee_caravan",
                        setPieceSiteName: "Roadside Wayfarer Camp",
                        setPieceNpcName: "Corin in Scullery Disguise",
                        setPieceNpcLine: "Keep your voice down. If my uncle riders find me before the caravan moves at dawn, I will be wed by week end. Check my satchel if you doubt who I am.",
                        setPieceClueLines: new[] {
                            "Torn Travel Writ: A forged scullery contract folded around a genuine silver signet.",
                            "Bootprint Ledger: Scuff marks show hired riders already scouted this bend in the road."
                        }),
                }
            };
        }

        #endregion

        #region Small: Cursed Wedding Ring

        static ModernQuestArc BuildCursedWeddingRing()
        {
            return new ModernQuestArc
            {
                Id = "cursed_wedding_ring",
                Title = "The Ring That Widows",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A gold wedding band in a jeweler's case has buried three buyers' spouses within a single season.",
                IntroStageId = "cw1",
                Stages = new ModernQuestStage[]
                {
                    S("cw1", "Forever in Gold",
                        "The jeweler wipes sweat from his brow as the gold band murmurs wedding vows in a dry, dead voice. Break the bitter hex on the velvet, broker it quietly to a rival noble family, or slip it onto your own hand and dare the season.",
                        "Examine the cursed band at a gem shop",
                        new[]
                        {
                            C("end_break", "Unmake the hex and quiet the band", "Mercy", "done",
                                ending: "cw_break", title: "Vow-Breaker", rep: 5),
                            C("end_sell", "Pass it quietly to a rival house", "Pragmatic", "done",
                                ending: "cw_sell", title: "Widow Broker", rep: -5),
                            C("end_wear", "Slip the band onto your own finger", "Defiance", "done",
                                ending: "cw_wear", armor: "ring_of_crimson_pact", title: "Season-Daring", rep: -1),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.GemStore,
                        objectiveReadyToast: "The gold cools against the velvet. The band accepts your verdict."),
                }
            };
        }

        #endregion

        #region Small: Ghost Love Letter

        static ModernQuestArc BuildGhostLoveLetter()
        {
            return new ModernQuestArc
            {
                Id = "ghost_love_letter",
                Title = "Letters From a Dead Hand",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "Fresh love letters keep turning up at a bookshop, signed by a spouse buried last spring.",
                IntroStageId = "gl1",
                Stages = new ModernQuestStage[]
                {
                    S("gl1", "Ink After Burial",
                        "Each letter arrives folded in damp linen, ink still glossy, driving the grieving widow half out of her wits. Help her write a clean farewell that lays the shade to rest, burn the desk channel shut, or keep the spectral letters coming for a price.",
                        "Settle the matter at a bookseller",
                        new[]
                        {
                            C("end_goodbye", "Help compose a final goodbye to lay it to rest", "Mercy", "done",
                                ending: "gl_bye", title: "Last Courier", rep: 4),
                            C("end_burn", "Burn the channel shut at once", "Defiance", "done",
                                ending: "gl_burn", title: "Ink-Burner", rep: 2),
                            C("end_keep", "Keep the dead hand writing for steady coin", "Pragmatic", "done",
                                ending: "gl_keep", title: "Ghost Ghostwriter", rep: -3),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Bookseller, requireTalkNpc: true,
                        objectiveReadyToast: "Wet ink dries across the blotter. The dead hand waits on your reply."),
                }
            };
        }

        #endregion

        #region Small: Giant Heirloom

        static ModernQuestArc BuildGiantHeirloom()
        {
            return new ModernQuestArc
            {
                Id = "giant_heirloom",
                Title = "The Drunk Giant's Thumb-Ring",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A general merchant has hung a massive brass 'chandelier hoop' that is actually a weeping giant's lost ring.",
                IntroStageId = "gh1",
                Stages = new ModernQuestStage[]
                {
                    S("gh1", "Too Large for a Door",
                        "Beyond the town wall, a miserable giant sits clutching his swollen thumb while the shopkeeper inside tries to sell the hammered brass hoop as an ornament. The trail leads to a nearby cave stacked with his other 'small' keepsakes.",
                        "Ask about the hoop at a general store",
                        new[]
                        {
                            C("ask", "Press the merchant on who hauled it in", "Press for Truth", "gh2"),
                            C("buy", "Buy the hoop outright to return it", "Mercy", "gh2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.GeneralStore,
                        objectiveReadyToast: "A rough cave sketch comes with the brass hoop. The giant's den lies ahead."),
                    S("gh2", "Cave of Small Things",
                        "Inside the cavern, the giant watches you with wet, suspicious eyes beside a pile of battered salvage. Hand back the thumb-ring cleanly, trade it for one 'pebble' of raw gold, or test your steel against a weeping mountain.",
                        "Meet the giant inside a dungeon",
                        new[]
                        {
                            C("end_return", "Return the thumb-ring without asking a price", "Mercy", "done",
                                ending: "gh_return", title: "Giant's Friend", rep: 6),
                            C("end_pebble", "Return the ring and accept a nugget of gold", "Pragmatic", "done",
                                ending: "gh_pebble", title: "Pebble Trader", rep: 2),
                            C("end_fight", "Fight for the entire cave hoard", "Defiance", "done",
                                ending: "gh_fight", weapon: "barrow_warden", title: "Hoard-Raider", rep: -4),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "The cavern falls quiet. The giant watches your hands."),
                }
            };
        }

        #endregion


        #region Small: Escaped Slime

        static ModernQuestArc BuildEscapedSlime()
        {
            return new ModernQuestArc
            {
                Id = "escaped_slime",
                Title = "The Alchemist's Soft Mistake",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "An alchemist's stray gelatinous ooze has slipped into a neighbor's cellar and is quietly digesting the oak joists.",
                IntroStageId = "es1",
                Stages = new ModernQuestStage[]
                {
                    S("es1", "Polite Corrosion",
                        "A faint, sweet-sour shimmer puddles along the cellar stairs, leaving clean grooves in the timber. Scoop it back into a stoppered jar for the embarrassed alchemist, salt it down safely, or guide it straight onto a rival merchant's doorstep.",
                        "Consult an alchemist and track the slime in a house",
                        new[]
                        {
                            C("end_bottle", "Bottle it whole for the alchemist", "Pragmatic", "done",
                                ending: "es_bottle", title: "Slime-Catcher", rep: 3),
                            C("end_dissolve", "Dissolve it cleanly before the floor drops", "Mercy", "done",
                                ending: "es_dissolve", title: "Floor-Saver", rep: 5),
                            C("end_rival", "Herd it onto a rival's threshold", "Defiance", "done",
                                ending: "es_rival", title: "Soft Saboteur", rep: -4),
                        },
                        requireAnyHouse: true, requiredBuilding: DFLocation.BuildingTypes.Alchemist,
                        objectiveReadyToast: "The glistening mass pauses against the joists. Jar, salt, or spite decides."),
                }
            };
        }

        #endregion

        #region Small: Mute Oracle

        static ModernQuestArc BuildMuteOracle()
        {
            return new ModernQuestArc
            {
                Id = "mute_oracle",
                Title = "The Oracle Who Will Not Speak",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A silent temple seer scratches sharp riddles on slate, answering questions nobody has voiced yet.",
                IntroStageId = "mo1",
                Stages = new ModernQuestStage[]
                {
                    S("mo1", "Slate and Silence",
                        "Without looking up, the mute acolyte scrapes a chalk riddle across her slate that cuts uncomfortably close to your own road. Work out the answer for a genuine warning, donate coin to have the priests wipe the board clean, or pocket the tablet naming your next foe.",
                        "Sit with the mute oracle at a temple",
                        new[]
                        {
                            C("end_solve", "Solve the riddle and heed the warning", "Press for Truth", "done",
                                ending: "mo_solve", title: "Riddle-Guest", rep: 4),
                            C("end_silence", "Pay the clergy to scrub the slate quiet", "Pragmatic", "done",
                                ending: "mo_silence", title: "Quiet Donor", rep: 1),
                            C("end_steal", "Slip away with the enemy-naming slate", "Defiance", "done",
                                ending: "mo_steal", armor: "mark_of_silent_spire", title: "Slate-Thief", rep: -3),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Temple, requireTalkNpc: true,
                        objectiveReadyToast: "Chalk dust drifts off the rim. The oracle's slate accepts your reply."),
                }
            };
        }

        #endregion

        #region Small: Talking Skull

        static ModernQuestArc BuildTalkingSkull()
        {
            return new ModernQuestArc
            {
                Id = "talking_skull",
                Title = "Skull on the Pawn Shelf",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A tarnished skull on a pawnbroker's shelf heckles every customer and occasionally blurts an ugly truth.",
                IntroStageId = "ts1",
                Stages = new ModernQuestStage[]
                {
                    S("ts1", "Jaw of Brass Opinions",
                        "Wedged between pewter candlesticks, the chattering skull mocks the broker's scales and drops half a name you would rather keep buried. Buy it for a sharp-tongued companion, carry it out for proper burial, or bring a pommel down before it says another word.",
                        "Deal with the talking skull at a pawnshop",
                        new[]
                        {
                            C("end_buy", "Pay the broker and keep the skull", "Pragmatic", "done",
                                ending: "ts_buy", title: "Skull-Keeper", rep: 0),
                            C("end_bury", "Take it out for a proper burial", "Mercy", "done",
                                ending: "ts_bury", title: "Bone-Quieter", rep: 4),
                            C("end_smash", "Smash the jaw before it speaks again", "Defiance", "done",
                                ending: "ts_smash", title: "Jaw-Breaker", rep: 1),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.PawnShop,
                        objectiveReadyToast: "The brass-hinged jaw clicks shut once. Your choice stands."),
                }
            };
        }

        #endregion

        #region Small: Midnight Duel

        static ModernQuestArc BuildMidnightDuel()
        {
            return new ModernQuestArc
            {
                Id = "midnight_duel",
                Title = "Challenge at the Guild Doors",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.NightWalk,
                HookToast = "A wax-sealed duel notice is pinned to the guildhall timber with a dagger, and your name is already inked on it.",
                IntroStageId = "md1",
                Stages = new ModernQuestStage[]
                {
                    S("md1", "Ink and Honor",
                        "A swaggering braggart waits under the guildhall lantern, counting on spectators and a borrowed reputation. Step up and settle it with steel, expose the forged pedigree behind his name, or pay a hired second to take the bout and owe them a quiet debt.",
                        "Answer the challenge at a guildhall after nightfall",
                        new[]
                        {
                            C("end_fight", "Draw steel and fight the midnight duel", "Defiance", "done",
                                ending: "md_fight", weapon: "siroccos_bite", title: "Midnight Blade", rep: 3),
                            C("end_expose", "Expose the challenger's forged name aloud", "Press for Truth", "done",
                                ending: "md_expose", title: "Challenge Witness", rep: 5),
                            C("end_second", "Hire a second and carry the favor", "Pragmatic", "done",
                                ending: "md_second", title: "Favor Debtor", rep: -1),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.GuildHall, requireNight: true,
                        objectiveReadyToast: "Lantern light glints on bare steel. The challenge is yours to answer."),
                }
            };
        }

        #endregion

        #region Small: Counterfeit Press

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
                        "Lead-core blanks sit stacked beside a heavy iron screw-press stamped with royal dies. Wreck the mechanism on the spot, pocket a hush-cut to walk out blind, or nick a hidden mark into the false coins so the watch can trace the whole ring.",
                        "Deal with the coin press inside a residence",
                        new[]
                        {
                            C("end_smash", "Wreck the iron press and scatter the dies", "Defiance", "done",
                                ending: "cf_smash", title: "Press-Breaker", rep: 6),
                            C("end_cut", "Take a quiet share and walk away", "Pragmatic", "done",
                                ending: "cf_cut", title: "Quiet Partner", rep: -5),
                            C("end_mark", "Mark the false coins for the watch to trace", "Mercy", "done",
                                ending: "cf_mark", title: "Coin-Marker", rep: 4),
                        },
                        requireAnyHouse: true,
                        objectiveReadyToast: "The iron press cools in the soot. Your decision stamps the end of it."),
                }
            };
        }

        #endregion

        #region Small: Frost Courier

        static ModernQuestArc BuildFrostCourier()
        {
            return new ModernQuestArc
            {
                Id = "frost_courier",
                Title = "The Courier's Last Breath",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.NightWalk,
                HookToast = "A frost-bitten dispatch rider collapses across a tavern threshold after dusk, clutching a wax-sealed pouch.",
                IntroStageId = "fc1",
                Stages = new ModernQuestStage[]
                {
                    S("fc1", "Blue Lips, Sealed Words",
                        "With blackened fingers, the dying courier presses a cold leather pouch into your palm and whispers an urgent recipient. Carry the dispatch faithfully, sell its contents to the rival waiting in the shadows, or burn the grim news and write something kinder.",
                        "Inspect the Frost-Bitten Roadside Ambush to learn who intercepted the dying courier before deciding who receives the pouch.",
                        new[]
                        {
                            C("end_true", "Deliver the sealed dispatch faithfully", "Oath", "done",
                                ending: "fc_true", armor: "helm_of_night_courier", title: "Last Rider", rep: 6),
                            C("end_sell", "Sell the dispatch to the highest bidder", "Pragmatic", "done",
                                ending: "fc_sell", title: "Cold Broker", rep: -5),
                            C("end_burn", "Burn the harsh news and send a kinder lie", "Mercy", "done",
                                ending: "fc_burn", title: "Kind Liar", rep: 1),
                        },
                        objectiveReadyToast: "Ambush evidence gathered. Decide where the sealed dispatch belongs.",
                        setPieceId: "qsp_ambush_forensics",
                        setPieceSiteName: "Frost-Bitten Roadside Ambush",
                        setPieceClueLines: new[] {
                            "Frost-Rimed Fletching: Pale-feathered bolts tipped with alchemical rime-salt.",
                            "Shattered Satchel Clasp: Cut cleanly with a thin stiletto rather than a roadman blade.",
                            "Wax Signet Fragment: Matches a rival merchant house bidding for the same winter contract.",
                            "Bootprints in Sleet: Riders doubled back toward town after leaving the courier for dead."
                        }),
                }
            };
        }

        #endregion

        #region Small: Cursed Mirror

        static ModernQuestArc BuildCursedMirror()
        {
            return new ModernQuestArc
            {
                Id = "cursed_mirror",
                Title = "Fitting-Room Mirror",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.BuildingVisit,
                HookToast = "A tall dressing mirror in a clothier's parlor reflects patrons as they will die, and trade has turned morbid.",
                IntroStageId = "cm1",
                Stages = new ModernQuestStage[]
                {
                    S("cm1", "Future in Glass",
                        "Standing before the gilt frame, the silvered glass shows your own cloak torn and soaked in dark rain. Smash the cursed glass before another shopper breaks down, buy it out of the parlor for yourself, or drape a cloth over it and warn the next patron.",
                        "Face the mirror inside a clothing shop",
                        new[]
                        {
                            C("end_shatter", "Shatter the silvered glass", "Defiance", "done",
                                ending: "cm_shatter", title: "Glass-Breaker", rep: 3),
                            C("end_buy", "Buy the mirror for your own purposes", "Pragmatic", "done",
                                ending: "cm_buy", armor: "formal_cloak_of_venom_court", title: "Future-Watcher", rep: -2),
                            C("end_warn", "Cover the frame and warn the next patron", "Mercy", "done",
                                ending: "cm_warn", title: "Fitting Witness", rep: 4),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.ClothingStore,
                        objectiveReadyToast: "The silvered glass clouds over. Your choice is the last reflection."),
                }
            };
        }

        #endregion

        #region Small: Mimic Chest

        static ModernQuestArc BuildMimicChest()
        {
            return new ModernQuestArc
            {
                Id = "mimic_chest",
                Title = "The Chest That Grins",
                Tier = ModernQuestTier.Small,
                Hook = ModernQuestHookKind.RelicDrop,
                HookToast = "A tarnished key brings back a dungeoneer's whisper: a mimic chest below that prefers trading secrets to biting.",
                IntroStageId = "mc1",
                Stages = new ModernQuestStage[]
                {
                    S("mc1", "Teeth and Terms",
                        "In a damp corner of the vault, a banded oak coffer cracks its lid wide enough to show two neat rows of ivory teeth and a glint of gold behind them. Trade it an honest secret for salvage, put steel through its hinges for the whole hoard, or strike an unlikely truce.",
                        "Find the grinning chest in a dungeon",
                        new[]
                        {
                            C("end_feed", "Trade it a real secret for its loot", "Pragmatic", "done",
                                ending: "mc_feed", armor: "cuirass_of_carry_toll", title: "Secret Feeder", rep: 0),
                            C("end_kill", "Cut the mimic down and take the hoard", "Defiance", "done",
                                ending: "mc_kill", weapon: "ashblade_of_wayrest", title: "Mimic-Slayer", rep: 2),
                            C("end_friend", "Strike a truce and befriend the odd vault", "Mercy", "done",
                                ending: "mc_friend", title: "Chest-Friend", rep: 3),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "The oak lid creaks wider. Bargain, blade, or truce."),
                }
            };
        }

        #endregion
    }
}
