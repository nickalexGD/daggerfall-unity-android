// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// High-fantasy branching arcs 6 to 15: dragons, tide-spirits, Dwemer minds, conspiracies, and cosmic vaults.
    /// Kept as a partial of ModernQuestCatalog so helpers (C/S) stay shared and BuildArcs stays modular.
    /// </summary>
    public static partial class ModernQuestCatalog
    {
        static void AppendHighFantasyArcs(List<ModernQuestArc> list)
        {
            list.Add(BuildCinderWyrm());
            list.Add(BuildDrownedChoir());
            list.Add(BuildGlassConspiracy());
            list.Add(BuildBrassHeart());
            list.Add(BuildMoonlitPack());
            list.Add(BuildWhisperingBlade());
            list.Add(BuildCourtOfCrows());
            list.Add(BuildLichElegy());
            list.Add(BuildStarfallObservatory());
            list.Add(BuildOathOfTheSky());
        }

        #region Arc 6: The Ember-Tongue of Wrothgar

        static ModernQuestArc BuildCinderWyrm()
        {
            return new ModernQuestArc
            {
                Id = "cinder_wyrm",
                Title = "The Ember-Tongue of Wrothgar",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.RareDiscovery,
                HookToast = "Dry heat shimmers behind your eyes. Something wounded high in the peaks knows your name.",
                IntroStageId = "cw1",
                Stages = new ModernQuestStage[]
                {
                    S("cw1", "Ash on the Wind",
                        "A hill hamlet below Wrothgar lies half in charcoal. Survivors swear a dragon spoke inside their skulls without opening its jaws, yet in the same breath they curse noble trophy-hunters who galloped south carrying a wrapped stone that glowed like a banked furnace.",
                        "Follow the pull into the high country",
                        new[]
                        {
                            C("answer", "Answer the call from the peaks", "Oath", "cw2"),
                            C("ask_folk", "Press the survivors for what really happened", "Press for Truth", "cw2"),
                        }),
                    S("cw2", "Skar-Vahl Speaks",
                        "In a wind-scoured caldera, the ancient wyrm Skar-Vahl coils around a shallow hollow of empty rock. Her voice arrives as hearth-heat and raw grief: hunters pried out her unhatched clutch-stone while she slept. She cannot fit through their tunnels, so she asks you to walk where fire cannot.",
                        "Track the hunters through a dungeon",
                        new[]
                        {
                            C("swear", "Swear to bring the clutch-stone back", "Mercy", "cw3"),
                            C("bargain", "Demand the truth about the burned hamlet first", "Press for Truth", "cw3"),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "Skar-Vahl's grief sharpens into a clear trail. The hunters' bolt-hole lies ahead."),
                    S("cw3", "Hunters' Bolt-Hole",
                        "You fight through the hunters' underground camp until their captain leans bleeding against a crate, half-scorched and unrepentant. The clutch-stone was leverage, he rasps, taken to end Skar-Vahl's yearly tribute of cattle and, three winters ago, a shepherd's boy. Both stories smell of ash and hard truth.",
                        "Fight up the Wyrm-Hunters Boulder Caldera, disable their mid-basin snares from the rocky overlook, and defeat the Hunter-Captain in the crag amphitheater.",
                        new[]
                        {
                            C("side_dragon", "Side with the wyrm and reclaim the stone", "Mercy", "cw4"),
                            C("side_hunters", "Side with the hunters and keep the stone sealed", "Pragmatic", "cw4b"),
                            C("press_both", "Force both sides into a single reckoning", "Defiance", "cw4"),
                        },
                        objectiveReadyToast: "Hunter-Captain defeated. Decide how to answer Skar-Vahl.",
                        setPieceId: "qsp_fort_beast_caldera",
                        setPieceSiteName: "Wyrm-Hunters Boulder Caldera",
                        setPieceClueLines: new[] {
                            "Snare Winch jammed -- the heavy iron chains slacken across the basin.",
                            "Baited Iron Trap sprung safely -- the amphitheater floor is clear.",
                            "Quarry Notes read -- the hunters bolt-hole maps every wyrm roost in Wrothgar."
                        },
                        setPieceBossName: "Iron-Hook Hunter Captain",
                        setPieceBossType: MobileTypes.Warrior,
                        setPieceGuardType: MobileTypes.Archer,
                        setPiecePreBossToast: "Hunter snares disabled! The Captain ambush advantage is gone (-25% Boss HP)."),
                    S("cw4", "Clutch and Covenant",
                        "Skar-Vahl lowers her horned skull until the heat makes the air ripple around your gauntlets. In your pack, the clutch-stone pulses like a slow heartbeat. Hand it back and the mountain may hold its peace; keep it and the Bay inherits either a weapon or a long war.",
                        "Decide the clutch-stone's fate",
                        new[]
                        {
                            C("end_return", "Return the stone and claim Skar-Vahl's peace", "Mercy", "done",
                                ending: "wyrm_peace", weapon: "ashblade_of_wayrest", armor: "amulet_of_ash_crowned",
                                title: "Ember-Speaker", rep: 10, factions: FD(10, 2, -4, 8, -4, true)),
                            C("end_split", "Divide the stone's power to bind both sides", "Pragmatic", "done",
                                ending: "wyrm_split", weapon: "tempests_reckoning", armor: "cuirass_of_wayrest_debt",
                                title: "Ash-Broker of Wrothgar", rep: 2, factions: FD(4, 4, 4, 2, 2, true)),
                            C("end_seize", "Keep the stone and let the mountain grieve", "Defiance", "done",
                                ending: "wyrm_seize", weapon: "oathbreaker", armor: "gauntlets_of_quiet_knives",
                                title: "Clutch-Thief", rep: -10, factions: FD(-8, 4, -4, -8, 10, true)),
                        }),
                    S("cw4b", "Sealed Heat",
                        "You leave the clutch-stone locked inside cold iron wards. High above, Skar-Vahl's roar shakes loose shale across the ridge before dying into a heavy, patient quiet. The surviving hunters lay fresh steel across the table to buy your silence.",
                        "Settle your terms with the hunters",
                        new[]
                        {
                            C("end_seal_h", "Take the hunters' steel and own the seal", "Pragmatic", "done",
                                ending: "wyrm_seal", weapon: "siroccos_bite", armor: "boots_of_salt_and_sand",
                                title: "Wyrm-Warder", rep: -3, factions: FD(-5, 4, 8, -4, 3, true)),
                            C("end_seal_m", "Refuse their coin and warn the valley", "Mercy", "done",
                                ending: "wyrm_warn", weapon: "winters_oath", armor: "helm_of_iliac_watch",
                                title: "Peak Witness", rep: 6, factions: FD(10, -3, -6, 4, -2, true)),
                        }),
                }
            };
        }

        #endregion

        #region Arc 7: The Choir Beneath the Tide

        static ModernQuestArc BuildDrownedChoir()
        {
            return new ModernQuestArc
            {
                Id = "drowned_choir",
                Title = "The Choir Beneath the Tide",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.TavernRumor,
                HookToast = "Sailors hush their mugs when midnight singing drifts off the surf in a tongue no mortal throat should form.",
                IntroStageId = "dc1",
                Stages = new ModernQuestStage[]
                {
                    S("dc1", "Midnight Procession",
                        "Townsfolk wade into the black surf at low tide, singing with wide, dry eyes and gentle smiles. Beyond the breakers, a vast shadow crowned in pale barnacles answers every verse: Orel-Nai, an old tide-spirit bound beneath the bay and eager to bargain.",
                        "Meet the tide-spirit at the water's edge",
                        new[]
                        {
                            C("listen", "Hear out Orel-Nai's offer", "Press for Truth", "dc2"),
                            C("pull_folk", "Drag the waders back to dry shingle first", "Mercy", "dc2"),
                        }),
                    S("dc2", "Bargain in Brine",
                        "Orel-Nai's voice smells of kelp and deep salt: dead mages pinned it beneath iron seals inside a flooded sea-cave. Break the seals, it promises, and the coastal villages will sleep undisturbed. In the dark, its crown of barnacles clicks softly like counting beads.",
                        "Search a dungeon for the iron seals",
                        new[]
                        {
                            C("accept", "Take the spirit's plea at face value", "Mercy", "dc3"),
                            C("suspect", "Distrust the smile and read the seals yourself", "Pragmatic", "dc3"),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "Cold brine and rusted iron: the seal-caves open ahead of you."),
                    S("dc3", "Inscriptions of Iron",
                        "Deep in the drowned vaults, the hammered iron plates tell a plainer story than Orel-Nai did. The seals were laid after the spirit sang three harbor towns straight under the waves. The midnight waders are not worshipers; they are a rehearsal.",
                        "Fight through the drowned vault and weigh the truth",
                        new[]
                        {
                            C("keep_bound", "Leave the seals intact and confront Orel-Nai", "Defiance", "dc4"),
                            C("break_seal", "Crack one seal to force better terms", "Pragmatic", "dc4b"),
                            C("rewrite", "Rewrite the binding with a living blood-oath", "Oath", "dc4"),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "The iron inscriptions yield their warning. The choir's true purpose is clear."),
                    S("dc4", "Silence or Song",
                        "Orel-Nai surfaces in the moonlit swell, immense and eerily tender, water sheeting off its ancient flanks. Your next word will either drown a stretch of coast or lock a lonely sea-god back in the dark forever.",
                        "Breach the Choir Shattered Sanctum, shatter the three tidal ward stones in the courtyard, and defeat the High Cantor on the portico dais.",
                        new[]
                        {
                            C("end_rebinding", "Rebind Orel-Nai and spare the coastal towns", "Mercy", "done",
                                ending: "choir_bound", weapon: "winters_oath", armor: "cloth_amulet_of_tide_luck",
                                title: "Tide-Warden", rep: 9, factions: FD(8, 4, 3, 8, -4, true)),
                            C("end_exile", "Drive it beyond the horizon under a binding geas", "Oath", "done",
                                ending: "choir_exile", weapon: "vespers_edge", armor: "cloak_of_harbor_fog",
                                title: "Horizon Binder", rep: 5, factions: FD(6, 2, 0, 4, 2, true)),
                            C("end_free_dark", "Break every chain and let the deep remember", "Defiance", "done",
                                ending: "choir_free", weapon: "oathbreaker", armor: "torc_of_tempest_claim",
                                title: "Choir-Opener", rep: -12, factions: FD(-10, -6, -6, -10, 10, true)),
                        },
                        objectiveReadyToast: "The High Cantor has fallen. Choose whether to silence or preserve the song.",
                        setPieceId: "qsp_fort_coven_sanctum",
                        setPieceSiteName: "Choir Shattered Sanctum",
                        setPieceClueLines: new[] {
                            "West Tidal Ward shattered -- the salt-hum around the dais falters.",
                            "East Tidal Ward shattered -- the Cantor chorus cracks.",
                            "Center Tidal Ward shattered -- the protective ward over the dais collapses!"
                        },
                        setPieceBossName: "High Cantor of the Brine",
                        setPieceBossType: MobileTypes.Mage,
                        setPieceGuardType: MobileTypes.Spellsword,
                        setPiecePreBossToast: "Tidal wards shattered! The High Cantor arcane shield collapses (-25% Boss HP)."),
                    S("dc4b", "Half-Loosed Hymn",
                        "A single iron band snaps with a sound like a ship's mast giving way. The bay surges with sudden, hungry joy. You have one breath left to slam the ward shut again or siphon the wild tide-power before it swallows the quays.",
                        "Close or claim the breach",
                        new[]
                        {
                            C("end_slam", "Slam the ward shut and take the sea's penance", "Mercy", "done",
                                ending: "choir_slam", weapon: "barrow_warden", armor: "cloth_amulet_of_tide_luck",
                                title: "Seal-Mender", rep: 4, factions: FD(5, 2, 2, 4, -2, true)),
                            C("end_claim_tide", "Siphon a shard of the hymn for yourself", "Pragmatic", "done",
                                ending: "choir_claim", weapon: "tempests_reckoning", armor: "ring_of_vesper_ink",
                                title: "Brine-Thief", rep: -6, factions: FD(-4, 3, -3, -8, 8, true)),
                        }, combat: true),
                }
            };
        }

        #endregion

        #region Arc 8: The Glass Ledger

        static ModernQuestArc BuildGlassConspiracy()
        {
            return new ModernQuestArc
            {
                Id = "glass_conspiracy",
                Title = "The Glass Ledger",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.ItemDiscovery,
                HookToast = "A cold-inked cipher sits in your pack, stamped with a wax signet no court will admit exists.",
                IntroStageId = "gc1",
                Stages = new ModernQuestStage[]
                {
                    S("gc1", "Cipher in the Fog",
                        "Even half-read, the cipher links Wayrest, Daggerfall, and Sentinel in the same poisoned column. Court wizards, royal couriers, and a smiling Daedric factor have been staging border skirmishes, dead heirs, and broken treaties like paid theater.",
                        "Find a cipher-reader at a guildhall",
                        new[]
                        {
                            C("scholar", "Pay a nervous scholar to crack the script", "Pragmatic", "gc2"),
                            C("spy", "Corner a royal courier for the key", "Press for Truth", "gc2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.GuildHall, requireTalkNpc: true,
                        objectiveReadyToast: "The glass-script yields its key. A guildhall scholar names the cabal's vault."),
                    S("gc2", "Names Behind Smiles",
                        "Translated in full, the Glass Ledger maps a partnership of convenience: three rival courts trading staged crises while a Daedric broker skims the chaos. The signed originals sit in subterranean vaults the cabal sealed behind dead clerks.",
                        "Raid a cabal vault in a dungeon",
                        new[]
                        {
                            C("raid", "Hit the vault before word gets out", "Defiance", "gc3"),
                            C("bait", "Draw out their watchers first", "Pragmatic", "gc3"),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "Vault dust and cipher-ink: you hold the cabal's first hard proof."),
                    S("gc3", "Vault of Quiet Wars",
                        "Inside lie ironbound ledgers, poison inventories, and treaty drafts dated three seasons ahead. Steel whistles past your ear as you turn for the stairs; the cabal's knives have found your scent. Fight clear and you hold enough ink to crack three thrones.",
                        "Fight out of the vault with the ledger",
                        new[]
                        {
                            C("expose_path", "Prepare to lay the whole ledger bare", "Defiance", "gc4"),
                            C("burn_path", "Plan to burn the pages before war spreads", "Mercy", "gc4"),
                            C("join_path", "Weigh taking an empty seat at their table", "Pragmatic", "gc4"),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 4,
                        objectiveReadyToast: "The Glass Ledger is yours, along with every blade sworn to bury it."),
                    S("gc4", "Three Crowns, One Shadow",
                        "The Daedric broker waits in a mirror-lined room, calm as a banker closing a clean quarter. Publish the names, torch the book, or pull up a chair. Whichever you choose, the Iliac Bay will remember the taste.",
                        "Decide the ledger's fate",
                        new[]
                        {
                            C("end_expose", "Expose the cabal to every court in the Bay", "Defiance", "done",
                                ending: "glass_expose", weapon: "court_of_venom", armor: "formal_cloak_of_venom_court",
                                title: "Glassbreaker", rep: 12, factions: FD(12, -5, -8, 6, -10, true)),
                            C("end_burn", "Burn the ledger to preserve a fragile peace", "Mercy", "done",
                                ending: "glass_burn", weapon: "vespers_edge", armor: "cloak_of_harbor_fog",
                                title: "Quiet Flame", rep: 3, factions: FD(-3, 6, 8, -2, 4, true)),
                            C("end_seat", "Take a seat and rule from the shadow", "Pragmatic", "done",
                                ending: "glass_seat", weapon: "crimson_vow", armor: "gauntlets_of_fair_coin",
                                title: "Glass Consort", rep: -14, factions: FD(-10, 6, 4, -8, 14, true)),
                        }, combat: true),
                }
            };
        }

        #endregion

        #region Arc 9: The Last Brass Heart

        static ModernQuestArc BuildBrassHeart()
        {
            return new ModernQuestArc
            {
                Id = "brass_heart",
                Title = "The Last Brass Heart",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.RareDiscovery,
                HookToast = "Deep in a ruin, tarnished brass eyelids click open. An ancient Dwemer mind politely asks for your time.",
                IntroStageId = "bh1",
                Stages = new ModernQuestStage[]
                {
                    S("bh1", "Kagren-9 Awakens",
                        "The centurion-mind Kagren-9 speaks with slow, formal courtesy from a cracked chassis. It is still keeping watch for makers who vanished ages ago, and it asks one quiet favor: gather its scattered memory-cores before its last mainspring winds down.",
                        "Answer the construct's request",
                        new[]
                        {
                            C("help", "Agree to recover its memory-cores", "Mercy", "bh2"),
                            C("wary", "Agree, but press it on what it is hiding", "Press for Truth", "bh2"),
                        }, dungeon: true),
                    S("bh2", "First Core",
                        "In a collapsed workshop you slot a humming brass cylinder into Kagren-9's chest. Its optics dim as old recordings play back: an artisan's dry joke, a child's laughter, and a final directive to 'wake the kin when the star aligns.' Its tone softens.",
                        "Recover the second memory-core in a dungeon",
                        new[]
                        {
                            C("continue", "Press on for the remaining cores", "Oath", "bh3"),
                            C("ask_kin", "Demand to know who the dormant kin are", "Press for Truth", "bh3"),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "A memory-core locks in with a soft hiss of steam. Kagren-9 remembers more."),
                    S("bh3", "Second Core",
                        "Another ruin, another core. With its memory nearly whole, Kagren-9 grieves with unsettling precision: the kin are dormant war-automata buried under the Bay. Waking them could restore lost wonders or grind modern towns to gravel. Even so, it asks your judgment like a friend.",
                        "Recover the final core in a dungeon",
                        new[]
                        {
                            C("final_core", "Retrieve the last core and finish the work", "Mercy", "bh4"),
                            C("withhold", "Hold the core back and force the question now", "Pragmatic", "bh4"),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "The final core hums warm in your pack. Kagren-9's long wait is nearly over."),
                    S("bh4", "What Brass Deserves",
                        "Kagren-9 sinks onto one heavy knee, a mortal gesture it practiced for your sake. You can let it rest at last, trigger the signal that wakes its sleeping kin, or rip out the master core and walk away richer and alone.",
                        "Choose the brass heart's ending",
                        new[]
                        {
                            C("end_peace", "Grant Kagren-9 peace and end its watch", "Mercy", "done",
                                ending: "brass_peace", weapon: "vespers_edge", armor: "mark_of_silent_spire",
                                title: "Brass Elegist", rep: 8, factions: FD(8, 0, 2, 8, -3, true)),
                            C("end_awaken", "Wake the dormant kin and accept the fallout", "Defiance", "done",
                                ending: "brass_awaken", weapon: "tempests_reckoning", armor: "ring_of_vesper_ink",
                                title: "Kin-Waker", rep: -4, factions: FD(-6, -4, -4, 8, 4, true)),
                            C("end_claim", "Strip the master core for your own use", "Pragmatic", "done",
                                ending: "brass_claim", weapon: "oathbreaker", armor: "cuirass_of_carry_toll",
                                title: "Core-Reaver", rep: -11, factions: FD(-6, 8, -4, -10, 8, true)),
                        }),
                }
            };
        }

        #endregion

        #region Arc 10: Blood of the Silver Moon

        static ModernQuestArc BuildMoonlitPack()
        {
            return new ModernQuestArc
            {
                Id = "moonlit_pack",
                Title = "Blood of the Silver Moon",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.TavernRumor,
                HookToast = "A trembling healer catches your sleeve: her brother vanished after a werewolf's bite, yet his letters still read like a sane man.",
                IntroStageId = "mp1",
                Stages = new ModernQuestStage[]
                {
                    S("mp1", "Sister's Plea",
                        "She refuses to hire bounty hunters. She wants her brother brought home alive before silver-cloaked zealots run him down. His smudged letters speak of cursed outcasts sheltering in deep caverns, and of hunters whose ledgers reek of more than righteous duty.",
                        "Speak with the healer at a temple",
                        new[]
                        {
                            C("promise", "Swear to bring her brother home", "Mercy", "mp2"),
                            C("truth_first", "Promise her the honest truth before anything else", "Press for Truth", "mp2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Temple,
                        objectiveReadyToast: "Temple salves and old trail notes point toward the pack's refuge."),
                    S("mp2", "Lucid in the Dark",
                        "You find him still himself, eyes amber in the torchlight, voice steady. He stands guard over half a dozen scarred outcasts bound by the same curse. The silver hunters, he warns, buy up 'cleansed' farmsteads for copper after every purge.",
                        "Track the brother into a dungeon",
                        new[]
                        {
                            C("trust_bro", "Stand with the brother and his pack", "Mercy", "mp3"),
                            C("meet_hunt", "Hear out the silver hunters before deciding", "Pragmatic", "mp3"),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "Amber eyes meet yours in the cavern gloom. The brother's story waits."),
                    S("mp3", "Silver and Guilt",
                        "The hunters wear clean saintly medallions over dirty property deeds. Yet the pack's hands are not clean either; blood was spilled in hunger and in spite. The sister's hope, the pack's refuge, and the hunters' purge cannot all survive the night.",
                        "Choose where you stand",
                        new[]
                        {
                            C("sister", "Honor the sister's plea", "Mercy", "mp4"),
                            C("pack", "Defend the pack's refuge", "Defiance", "mp4"),
                            C("purge", "Join the hunters' silver purge", "Pragmatic", "mp4b"),
                        }, combat: true, dungeon: true),
                    S("mp4", "Blood Decision",
                        "Moonlight cuts pale across the cavern mouth. The brother watches your hilt, waiting to learn whether tonight brings him a road home, a lifelong vigil, or exile across the border.",
                        "Settle the moonlit feud",
                        new[]
                        {
                            C("end_home", "Bring him home under a binding ward", "Mercy", "done",
                                ending: "moon_home", weapon: "vigil_of_saint_pelin", armor: "amulet_of_hollow_vigil",
                                title: "Moon-Shepherd", rep: 8, factions: FD(8, 0, 2, 8, -4, true)),
                            C("end_pack", "Swear to shield the pack's hidden refuge", "Oath", "done",
                                ending: "moon_pack", weapon: "crimson_vow", armor: "cloak_of_harbor_fog",
                                title: "Pack-Sworn", rep: 4, factions: FD(4, 0, -6, -3, 6, true)),
                            C("end_exile", "Escort them all into exile beyond the Bay", "Pragmatic", "done",
                                ending: "moon_exile", weapon: "siroccos_bite", armor: "boots_of_salt_and_sand",
                                title: "Silver Road", rep: 2, factions: FD(2, 0, 4, 2, -2, true)),
                        }),
                    S("mp4b", "Purge Moon",
                        "You march with the silver blades. The cavern rings with steel and howling until the pack breaks. His sister will hear what happened here, while the hunters offer blessed iron and a clean conscience that sits crooked on the shoulders.",
                        "Finish the purge in the dungeon",
                        new[]
                        {
                            C("end_purge_full", "Complete the purge and claim hunter steel", "Defiance", "done",
                                ending: "moon_purge", weapon: "winters_oath", armor: "round_of_saint_pelin",
                                title: "Silver Hand", rep: -8, factions: FD(-6, 0, 8, -4, 4, true)),
                            C("end_purge_spare", "Let the brother slip out in the dark", "Mercy", "done",
                                ending: "moon_spare", weapon: "vigil_of_saint_pelin", armor: "helm_of_night_courier",
                                title: "False Silver", rep: -2, factions: FD(2, 0, -3, 2, 3, true)),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "Silver and blood stain the floor. Only the final cut remains."),
                }
            };
        }

        #endregion

        #region Arc 11: The Voice in Blackened Silver

        static ModernQuestArc BuildWhisperingBlade()
        {
            return new ModernQuestArc
            {
                Id = "whispering_blade",
                Title = "The Voice in Blackened Silver",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.ItemDiscovery,
                HookToast = "A sealed silver reliquary hums with dry wit. Something inside knows your name and wants fresh air.",
                IntroStageId = "wb1",
                Stages = new ModernQuestStage[]
                {
                    S("wb1", "Reliquary Banter",
                        "Vaelen, an ancient elven spirit sealed inside blackened silver, banters like a tavern friend who owes you a drink. He claims jealous rivals caged him alive and offers to guide you to his tomb through vaults he remembers better than any map.",
                        "Follow Vaelen's opening lead",
                        new[]
                        {
                            C("trust", "Take the charming voice at its word", "Mercy", "wb2"),
                            C("test", "Press him with sharp questions first", "Press for Truth", "wb2"),
                        }),
                    S("wb2", "Guided Dark",
                        "Every warning he gives is spotless. Pressure plates click harmlessly behind your heel, and he hums half-forgotten court ballads while you clear the corridors. For an hour, he feels like the best ally the Bay ever handed you.",
                        "Push deeper into the dungeon tomb",
                        new[]
                        {
                            C("deeper", "Follow his directions deeper in", "Oath", "wb3"),
                            C("search_walls", "Pause to read the old warnings on the walls", "Press for Truth", "wb3"),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "Vaelen chuckles in triumph as the inner tomb passage opens."),
                    S("wb3", "Captors' Warning",
                        "Chiseled tablets along the lower gallery tell a colder tale: Vaelen the Butcher, who emptied walled towns just to test a new dirge. His jailers were cruel men in their own right, yet the terror in their stone-carved warnings feels entirely real.",
                        "Decide what Vaelen truly is",
                        new[]
                        {
                            C("still_friend", "Believe his enemies smeared his name", "Mercy", "wb4"),
                            C("butcher", "Treat him as the butcher the tablets describe", "Defiance", "wb4"),
                            C("use", "Keep using his guidance until you reach the heart", "Pragmatic", "wb4"),
                        }, dungeon: true),
                    S("wb4", "Tomb of Blackened Silver",
                        "At the center of the sanctum sits the locking plinth. You can crack the silver and turn Vaelen loose on the Bay, reinforce the wards for another thousand years, or siphon the reliquary's power and wear his sharp voice as your own.",
                        "Reach the tomb's heart in the dungeon",
                        new[]
                        {
                            C("end_free", "Break the seal and free Vaelen", "Mercy", "done",
                                ending: "vaelen_free", weapon: "court_of_venom", armor: "formal_cloak_of_venom_court",
                                title: "Silver Liberator", rep: -5, factions: FD(-4, 0, -4, -6, 8, true)),
                            C("end_reseal", "Reseal him behind fresh wards", "Defiance", "done",
                                ending: "vaelen_seal", weapon: "vigil_of_saint_pelin", armor: "buckler_of_broken_oaths",
                                title: "Seal-Singer", rep: 9, factions: FD(6, 0, 4, 10, -5, true)),
                            C("end_claim_v", "Bind the reliquary's power to yourself", "Pragmatic", "done",
                                ending: "vaelen_claim", weapon: "oathbreaker", armor: "ring_of_crimson_pact",
                                title: "Voice-Bearer", rep: -9, factions: FD(-6, 0, -6, -10, 10, true)),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "The inner sanctum lies open. Vaelen waits silently for your verdict."),
                }
            };
        }

        #endregion

        #region Arc 12: The Antlered Bargain

        static ModernQuestArc BuildCourtOfCrows()
        {
            return new ModernQuestArc
            {
                Id = "court_of_crows",
                Title = "The Antlered Bargain",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.RareDiscovery,
                HookToast = "In the night mist, an antlered figure in a cracked porcelain mask tips its crown toward your debts.",
                IntroStageId = "cc1",
                Stages = new ModernQuestStage[]
                {
                    S("cc1", "Midnight Summons",
                        "In a moonlit clearing that never appears on daylight roads, the antlered host speaks with eerie courtesy: a village child was collected as payment for a desperate parent's wish. Here, memories are legal tender. You may buy the child back if you can beat the Court at its own ledger.",
                        "Step into the Court's first trial",
                        new[]
                        {
                            C("accept_court", "Accept the Court's rules and play", "Oath", "cc2"),
                            C("demand_child", "Demand the child without playing games", "Defiance", "cc2"),
                        }),
                    S("cc2", "Currency of Memory",
                        "They ask for a single cherished memory as entry fee. Refuse, and the polite clearing folds into cold subterranean halls where antlers scrape low stone ceilings and crow-masked dancers laugh without moving their lips.",
                        "Visit the Antlered Pilgrim Wayshrine, tend the offering braziers, and parley with the Court keeper.",
                        new[]
                        {
                            C("give_mem", "Surrender a smaller memory to buy passage", "Pragmatic", "cc3"),
                            C("refuse_mem", "Refuse to pay and take the hard road", "Defiance", "cc3"),
                        },
                        objectiveReadyToast: "Wayshrine braziers lit and keeper heard. Choose your bargain.",
                        setPieceId: "qsp_pilgrim_wayshrine",
                        setPieceSiteName: "Antlered Pilgrim Wayshrine",
                        setPieceNpcName: "Keeper of the Antlered Shrine",
                        setPieceNpcLine: "Memory is the only coin that weighs the same for king and beggar. Light the offering braziers to prove you walk awake, then name your bargain.",
                        setPieceClueLines: new[] {
                            "West Brazier: Cedar smoke rises, carrying the faint sound of a childhood bell.",
                            "East Brazier: Pale flame catches, revealing silver coins melted into the stone bowl.",
                            "North Sanctum Brazier: Warm amber light settles across the hex shrine."
                        }),
                    S("cc3", "Trials of Horn and Feather",
                        "Riddle-doors, phantom duels, and half-whispered clauses hissed between sword swings. Piece by piece, you win back the syllables of the child's true name, and the antlered host sounds almost pleased to have a worthy opponent.",
                        "Win the final audience in a dungeon",
                        new[]
                        {
                            C("audience", "Claim your right to the final audience", "Press for Truth", "cc4"),
                            C("steal", "Snatch the child mid-rite and bolt", "Defiance", "cc4b"),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "The crow-masks fall silent. Your final wager is due."),
                    S("cc4", "The Antlered Bargain",
                        "Dew drips from branching bone above a painted porcelain smile. Claim the child cleanly under their own rules, strike a darker side-deal for power at the child's expense, or break the table with a mortal oath they never drafted.",
                        "Close the midnight ledger",
                        new[]
                        {
                            C("end_win", "Claim the child and pay only what was sworn", "Mercy", "done",
                                ending: "crows_win", weapon: "winters_oath", armor: "helm_of_night_courier",
                                title: "Child-Reclaimer", rep: 11, factions: FD(12, 0, 3, 6, -4, true)),
                            C("end_dark", "Strike a darker bargain for power", "Pragmatic", "done",
                                ending: "crows_dark", weapon: "court_of_venom", armor: "bracelet_of_red_pact",
                                title: "Antler Broker", rep: -7, factions: FD(-8, 3, -4, -6, 10, true)),
                            C("end_overturn", "Overturn the Court with a mortal oath", "Oath", "done",
                                ending: "crows_oath", weapon: "vigil_of_saint_pelin", armor: "pauldron_left_oathbound",
                                title: "Court-Breaker", rep: 8, factions: FD(8, 0, 4, 6, -3, true)),
                        }),
                    S("cc4b", "Stolen Rite",
                        "You haul the child out of the chalk circle mid-chant. The clearing erupts like a gale tearing through dry pines. You can break free cleanly with the kid on your back, or snatch one of the Court's own tokens on the way out.",
                        "Break free from the midnight court",
                        new[]
                        {
                            C("end_flee_ok", "Break clear with the child safe", "Defiance", "done",
                                ending: "crows_flee", weapon: "siroccos_bite", armor: "greaves_of_the_long_road",
                                title: "Rite-Thief", rep: 5, factions: FD(6, 0, 0, 3, 2, true)),
                            C("end_flee_curse", "Escape cursed while keeping a Court token", "Pragmatic", "done",
                                ending: "crows_curse", weapon: "oathbreaker", armor: "mark_of_silent_spire",
                                title: "Horn-Marked", rep: -3, factions: FD(-2, 2, -2, -4, 6, true)),
                        }, combat: true),
                }
            };
        }

        #endregion

        #region Arc 13: Elegy of the Hollow King

        static ModernQuestArc BuildLichElegy()
        {
            return new ModernQuestArc
            {
                Id = "lich_elegy",
                Title = "Elegy of the Hollow King",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.CombatMilestone,
                HookToast = "Cold barrow-winds carry talk of a rising Lich-Lord, yet the dead seem more afraid of what he holds back.",
                IntroStageId = "le1",
                Stages = new ModernQuestStage[]
                {
                    S("le1", "Rumors in Bone",
                        "Farmers whisper that the Hollow King has woken on his barrow throne. Local knights want his skull mounted over a hearth, while the hedge-witches urge you to listen before drawing steel. Something hungrier than ordinary undeath is pressing at the Bay's underside.",
                        "Descend toward the Lich-Lord's throne",
                        new[]
                        {
                            C("listen_w", "Heed the witches and hear him out", "Press for Truth", "le2"),
                            C("hunt", "Go down as a hunter with steel ready", "Defiance", "le2"),
                        }, dungeon: true),
                    S("le2", "Throne of Fading Sanity",
                        "He is not raising an army. Slumped on cracked basalt, the Lich-Lord is bracing a tearing necrotic rift with the last fraying threads of his sanity. He asks you to recover shattered phylactery pieces from deeper vaults so the two of you can stitch the breach shut.",
                        "Recover the phylactery shards in a dungeon",
                        new[]
                        {
                            C("help_lich", "Help him gather the shards and seal the rift", "Mercy", "le3"),
                            C("distrust", "Help close the rift, then judge him yourself", "Pragmatic", "le3"),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "The Hollow King lowers his staff. The deeper vaults wait for your return."),
                    S("le3", "Shards of a Hollow Crown",
                        "Deeper barrows hold bone-shards that shriek whenever two edges touch. With each fragment seated, the rift narrows by a handspan, and the Lich-Lord recalls a scrap of the warm name he bore in life. For a moment, he looks almost human.",
                        "Assault the Sunken Barrow Citadel, relight the three sanctifying braziers in the courtyard, and defeat the Crown-Warden at the cloister altar.",
                        new[]
                        {
                            C("seal", "Bring the shards back to seal the breach", "Oath", "le4"),
                            C("tempt", "Study the crown's grip on the rift first", "Press for Truth", "le4"),
                        },
                        objectiveReadyToast: "Crown-Warden vanquished and crown shard claimed!",
                        setPieceId: "qsp_fort_barrow_citadel",
                        setPieceSiteName: "Sunken Barrow Citadel",
                        setPieceClueLines: new[] {
                            "West Sanctifying Brazier lit -- pale frost retreats from the courtyard stones.",
                            "East Sanctifying Brazier lit -- the barrow chill weakens.",
                            "North Sanctifying Brazier lit -- golden light sears the Warden death-ward!"
                        },
                        setPieceBossName: "Warden of the Hollow Crown",
                        setPieceBossType: MobileTypes.Wraith,
                        setPieceGuardType: MobileTypes.SkeletalWarrior,
                        setPiecePreBossToast: "Sanctifying braziers relit! The Crown-Warden death-ward cracks (-25% Boss HP)."),
                    S("le4", "Elegy at the Rift",
                        "With the breach held thin as a razor, three roads open: seal it beside him and let his spirit fade in peace, close it and grant him a warrior's clean end, or wrench the crown from his brow and bind the rift to yourself.",
                        "Choose the Hollow King's ending",
                        new[]
                        {
                            C("end_together", "Seal the rift together and grant him rest", "Mercy", "done",
                                ending: "lich_peace", weapon: "barrow_warden", armor: "amulet_of_hollow_vigil",
                                title: "Elegist of Bone", rep: 10, factions: FD(10, 0, 6, 8, -5, true)),
                            C("end_honor", "Seal the breach, then end him with honor", "Defiance", "done",
                                ending: "lich_honor", weapon: "vigil_of_saint_pelin", armor: "round_of_saint_pelin",
                                title: "Rift-Closer", rep: 7, weapon2: "lament_of_the_hollow_king", factions: FD(6, 0, 8, 4, -3, true)),
                            C("end_crown", "Seize his crown and claim the rift's power", "Pragmatic", "done",
                                ending: "lich_crown", weapon: "oathbreaker", armor: "bracer_of_barrow_dust",
                                title: "Hollow Heir", rep: -13, factions: FD(-10, 0, -8, -10, 12, true)),
                        }),
                }
            };
        }

        #endregion

        #region Arc 14: Echoes of the Fallen Star

        static ModernQuestArc BuildStarfallObservatory()
        {
            return new ModernQuestArc
            {
                Id = "starfall_observatory",
                Title = "Echoes of the Fallen Star",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.RareDiscovery,
                HookToast = "A cold star-chart unfolds in your pack, fresh ink still appearing from an expedition lost twenty years ago.",
                IntroStageId = "so1",
                Stages = new ModernQuestStage[]
                {
                    S("so1", "Cold Chart",
                        "Two decades back, a famed company of scholars descended into a sunken star-vault and vanished without a courier. Yet their brass-bound chart still updates in damp ink, margin notes begging for help in handwriting that should have crumbled to dust.",
                        "Meet the field astronomer at the Ruined Abbey Dig-Site and inspect the fallen star-stone fragments.",
                        new[]
                        {
                            C("follow", "Follow the living chart straight down", "Press for Truth", "so2"),
                            C("ward", "Check your wards before descending", "Pragmatic", "so2"),
                        },
                        objectiveReadyToast: "Star-stone fragments logged. Open your Chronicle to chart your next move.",
                        setPieceId: "qsp_scholar_digsite",
                        setPieceSiteName: "Ruined Abbey Dig-Site",
                        setPieceNpcName: "Astronomer Vaelen",
                        setPieceNpcLine: "The impact shattered our survey lens, but three star-etched slabs still lie among the portico and cloister. Read them before you descend into the sunken observatory.",
                        setPieceClueLines: new[] {
                            "Portico Slab: A brass sighting ring fused into limestone, pointing down toward a drowned vault.",
                            "Cloister Bench: Freshly rubbed charcoal charts showing a second tremor three nights ago.",
                            "Archway Rubric: A warning scratched by an earlier surveyor -- the lens sings when carried underground."
                        }),
                    S("so2", "Sunken Observatory",
                        "Down in the drowned corridors, time skips like a worn gear. You pass translucent echoes of the scholars, still debating what fell from the sky twenty years ago, and one turns to greet you by name from 'next week.'",
                        "Explore the warped observatory in a dungeon",
                        new[]
                        {
                            C("help_echo", "Anchor a flickering scholar's echo", "Mercy", "so3"),
                            C("extract", "Gather their fallen notebooks first", "Pragmatic", "so3"),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "A cold echo catches your sleeve. The inner star-hall has unsealed."),
                    S("so3", "What Really Fell",
                        "It was never an ordinary meteor. Resting in the brass cradle is a seed of sky-law, a stray instrument that bends chance wherever it dreams. The scholars tried to cage it; the cage became the vault, and the vault became their endless Tuesday.",
                        "Descend to the seed-chamber",
                        new[]
                        {
                            C("cage", "Prepare to reinforce the brass cage", "Oath", "so4"),
                            C("free_echo", "Break the loop and free the trapped scholars", "Mercy", "so4"),
                            C("claim_star", "Pry loose the seed's secret for yourself", "Defiance", "so4"),
                        }, dungeon: true),
                    S("so4", "Fallen Star's Heart",
                        "In the deepest dome, the seed opens a calm eye made of drifting constellations. Lock it down to quiet the vault, release the scholars into an honest death, or pocket a splinter of sky-law and let luck bend around your boots.",
                        "Decide the star-vault's fate in the dungeon",
                        new[]
                        {
                            C("end_seal_star", "Reinforce the cage and quiet the vault", "Oath", "done",
                                ending: "star_seal", weapon: "vespers_edge", armor: "ring_of_vesper_ink",
                                title: "Star-Warden", rep: 9, factions: FD(4, 0, 4, 10, -4, true)),
                            C("end_free_exp", "Break the loop and let the scholars rest", "Mercy", "done",
                                ending: "star_free", weapon: "winters_oath", armor: "mark_of_silent_spire",
                                title: "Echo-Releaser", rep: 7, weapon2: "starfall_saber", factions: FD(6, 2, 2, 8, -2, true)),
                            C("end_shard", "Claim a splinter of sky-law", "Pragmatic", "done",
                                ending: "star_shard", weapon: "tempests_reckoning", armor: "torc_of_tempest_claim",
                                title: "Star-Thief", rep: -8, factions: FD(-4, 4, -4, -10, 8, true)),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "Constellations drift across the wet stone. The seed awaits your hand."),
                }
            };
        }

        #endregion

        #region Arc 15: Oath of the Bronze Wing

        static ModernQuestArc BuildOathOfTheSky()
        {
            return new ModernQuestArc
            {
                Id = "oath_of_the_sky",
                Title = "Oath of the Bronze Wing",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.CombatMilestone,
                HookToast = "A young bronze dragon drops onto the ridge with a snap of wings. Vel-Kora needs a mortal blade, though she hates admitting it.",
                IntroStageId = "os1",
                Stages = new ModernQuestStage[]
                {
                    S("os1", "Vel-Kora's Challenge",
                        "She is all dry sarcasm, hot embers, and pride masking real fear. A splinter cult of wyrm-priests has been sawing dragonbone in deep subterranean sanctums to assemble a weapon meant to kill her kind, and perhaps older powers besides. She swears she will not ask twice, then asks anyway.",
                        "Settle your terms with Vel-Kora",
                        new[]
                        {
                            C("swear_v", "Swear an honest mortal-dragon pact", "Oath", "os2"),
                            C("earn", "Match her sharp tongue and earn respect", "Defiance", "os2"),
                        }),
                    S("os2", "Bone-Harvest Trail",
                        "Together you trace the cult into corridors thick with sweet incense and the rasp of iron saws. Vel-Kora's banter dies when she spots kin-bone stacked like cordwood. By the second chamber, she is calling you 'little spark' without much malice left.",
                        "Reconstruct the ambush at the Burned Bone-Harvest Site by examining the physical clues left among the wreckage.",
                        new[]
                        {
                            C("burn_path", "Carve straight through beside her", "Defiance", "os3"),
                            C("stealth", "Flush the sentries toward her waiting fire", "Pragmatic", "os3"),
                        },
                        objectiveReadyToast: "Ambush reconstructed. You know who staged the harvest.",
                        setPieceId: "qsp_ambush_forensics",
                        setPieceSiteName: "Burned Bone-Harvest Ambush",
                        setPieceClueLines: new[] {
                            "Arrow Fletching: Broadhead shafts bound with bronze wire -- poacher work, not local bandits.",
                            "Pry-Bar Marks: Heavy iron levers forced open the relic crate from the inside rim.",
                            "Dropped Wax Signet: Half-melted crest of a disgraced bone-broker from the coast.",
                            "Dragged Boot Trail: Two laden sledges pulled north toward the high crags."
                        }),
                    S("os3", "Respect in the Ash",
                        "Catching breath between waves, she admits mortals are sturdier than her elders claimed, and you admit dragons ruin every quiet camp. Ahead, the chanting swells around a weapon of bronze and marrow that is nearly finished.",
                        "Storm the final sanctum",
                        new[]
                        {
                            C("together", "Break the doors down together", "Oath", "os4"),
                            C("distraction", "Slip in while she draws the cult's gaze", "Pragmatic", "os4"),
                        }, dungeon: true, combat: true),
                    S("os4", "Sanctum Showdown",
                        "Wyrm-priests kneel around a finished bone-blade humming with foul heat. Smash it beside Vel-Kora, pocket a splinter so dragonkind never forgets mortals can bite back, or spare a weeping acolyte who offers to unmake the rite at a price Vel-Kora may resent.",
                        "End the bone-weapon's threat in the dungeon",
                        new[]
                        {
                            C("end_destroy", "Shatter the weapon alongside Vel-Kora", "Oath", "done",
                                ending: "sky_destroy", weapon: "ashblade_of_wayrest", armor: "amulet_of_ash_crowned",
                                title: "Bronze-Sworn", rep: 12, factions: FD(10, 0, 6, 10, -6, true)),
                            C("end_shard_w", "Keep a splinter as insurance against dragons", "Pragmatic", "done",
                                ending: "sky_shard", weapon: "tempests_reckoning", armor: "cuirass_of_wayrest_debt",
                                title: "Bone-Shard Bearer", rep: -4, factions: FD(-3, 3, -2, -6, 6, true)),
                            C("end_spare_p", "Spare the broken priest to unravel the rite", "Mercy", "done",
                                ending: "sky_spare", weapon: "vespers_edge", armor: "cloak_of_harbor_fog",
                                title: "Ash-Merciful", rep: 6, factions: FD(4, 0, -2, 6, 3, true)),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 4,
                        objectiveReadyToast: "Dust rains from the vault ceiling. Vel-Kora roars your cue for the final stroke."),
                }
            };
        }

        #endregion
    }
}
