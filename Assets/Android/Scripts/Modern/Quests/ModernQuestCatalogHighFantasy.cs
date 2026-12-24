// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using DaggerfallConnect;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// High-fantasy branching arcs 6–15 — dragons, tide-spirits, Dwemer minds, conspiracies, and cosmic vaults.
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

        #region Arc 6 — The Ember-Tongue of Wrothgar

        static ModernQuestArc BuildCinderWyrm()
        {
            return new ModernQuestArc
            {
                Id = "cinder_wyrm",
                Title = "The Ember-Tongue of Wrothgar",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.RareDiscovery,
                HookToast = "Heat shimmers behind your eyes — a wounded mountain mind is calling your name.",
                IntroStageId = "cw1",
                Stages = new ModernQuestStage[]
                {
                    S("cw1", "Ash on the Wind",
                        "A hamlet below Wrothgar smolders. Survivors swear a dragon spoke without sound. In the same breath they curse noble hunters who rode off with something that glowed like a second sun.",
                        "Follow the telepathic pull into the peaks",
                        new[]
                        {
                            C("answer", "Answer the mountain's call", "Oath", "cw2"),
                            C("ask_folk", "Press the survivors for truth", "Press for Truth", "cw2"),
                        }),
                    S("cw2", "Skar-Vahl Speaks",
                        "In a scarred caldera, the ancient wyrm Skar-Vahl coils around a nest of empty stone. Her voice arrives as warmth and grief: hunters stole her unhatched clutch-stone. She asks you to walk where fire cannot — into their bolt-holes.",
                        "Track the hunters through the deeps",
                        new[]
                        {
                            C("swear", "Swear to recover the clutch-stone", "Mercy", "cw3"),
                            C("bargain", "Demand her side of the burned hamlet first", "Press for Truth", "cw3"),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "Skar-Vahl's grief sharpens into a map — the hunters' bolt-hole is near."),
                    S("cw3", "Hunters' Bolt-Hole",
                        "You cut through the hunters' dungeon camp. Their captain is half-burned and unafraid: the clutch-stone was ransom to stop Skar-Vahl's 'tribute' of livestock — and, once, a child. Both stories smell of ash and truth.",
                        "Decide whose wound you carry next",
                        new[]
                        {
                            C("side_dragon", "Believe the dragon — reclaim the stone", "Mercy", "cw4"),
                            C("side_hunters", "Believe the hunters — keep the stone sealed", "Pragmatic", "cw4b"),
                            C("press_both", "Force both parties into one reckoning", "Defiance", "cw4"),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "Hunter sign and blood-trail align — the clutch-stone's fate awaits."),
                    S("cw4", "Clutch and Covenant",
                        "Skar-Vahl lowers her head until heat blurs your vision. The clutch-stone sings like a heartbeat. Return it, and a mountain may forgive. Refuse, and the Bay gains a weapon — or a war.",
                        "Choose the clutch-stone's fate",
                        new[]
                        {
                            C("end_return", "Return the stone — earn Ember-Tongue's peace", "Mercy", "done",
                                ending: "wyrm_peace", weapon: "ashblade_of_wayrest", armor: "amulet_of_ash_crowned",
                                title: "Ember-Speaker", rep: 10),
                            C("end_split", "Split the stone's power — bind both sides", "Pragmatic", "done",
                                ending: "wyrm_split", weapon: "tempests_reckoning", armor: "cuirass_of_wayrest_debt",
                                title: "Ash-Broker of Wrothgar", rep: 2),
                            C("end_seize", "Seize the stone — damn the mountain's grief", "Defiance", "done",
                                ending: "wyrm_seize", weapon: "oathbreaker", armor: "gauntlets_of_quiet_knives",
                                title: "Clutch-Thief", rep: -10),
                        }),
                    S("cw4b", "Sealed Heat",
                        "You leave the clutch-stone in iron wards. Skar-Vahl's roar shakes snow from the peaks — then softens into a promise of patience, or revenge. The hunters offer steel for your silence.",
                        "Take your price for the seal",
                        new[]
                        {
                            C("end_seal_h", "Take hunter steel — own the seal", "Pragmatic", "done",
                                ending: "wyrm_seal", weapon: "siroccos_bite", armor: "boots_of_salt_and_sand",
                                title: "Wyrm-Warder", rep: -3),
                            C("end_seal_m", "Refuse payment — warn the Bay", "Mercy", "done",
                                ending: "wyrm_warn", weapon: "winters_oath", armor: "helm_of_iliac_watch",
                                title: "Peak Witness", rep: 6),
                        }),
                }
            };
        }

        #endregion

        #region Arc 7 — The Choir Beneath the Tide

        static ModernQuestArc BuildDrownedChoir()
        {
            return new ModernQuestArc
            {
                Id = "drowned_choir",
                Title = "The Choir Beneath the Tide",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.TavernRumor,
                HookToast = "Sailors go quiet when midnight hymns rise from the surf — in a tongue no living mouth should know.",
                IntroStageId = "dc1",
                Stages = new ModernQuestStage[]
                {
                    S("dc1", "Midnight Procession",
                        "Villagers walk into the black water singing. Eyes open. Smiling. A barnacle-crowned shadow answers from beyond the breakers — Orel-Nai, tide-spirit and leviathan-singer, bound and bargaining.",
                        "Meet the singer at the low-tide stones",
                        new[]
                        {
                            C("listen", "Listen to Orel-Nai's bargain", "Press for Truth", "dc2"),
                            C("pull_folk", "Drag the singers back first", "Mercy", "dc2"),
                        }),
                    S("dc2", "Bargain in Brine",
                        "Orel-Nai's voice is salt and longing: ancient mages chained it beneath iron seals in a sea-cave dungeon. Free the seals, it swears, and the choir will stop. Its crown of barnacles ticks like a clock.",
                        "Seek the iron seals in the sea-caves",
                        new[]
                        {
                            C("accept", "Accept the spirit's plea", "Mercy", "dc3"),
                            C("suspect", "Suspect the smile — read the seals yourself", "Pragmatic", "dc3"),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "Brine and iron — the seal-caves open to your tread."),
                    S("dc3", "Inscriptions of Iron",
                        "In the drowned dungeon the seals speak clearer than the spirit. They were forged because Orel-Nai once sang cities into the tide. The choir is not worship — it is rehearsal.",
                        "Choose what the deep deserves",
                        new[]
                        {
                            C("keep_bound", "Keep the seals — confront Orel-Nai", "Defiance", "dc4"),
                            C("break_seal", "Break a seal — demand new terms", "Pragmatic", "dc4b"),
                            C("rewrite", "Rewrite the binding with living blood-oath", "Oath", "dc4"),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "The iron seals yield their secret — the choir's true purpose is yours."),
                    S("dc4", "Silence or Song",
                        "Orel-Nai rises in the moonlit surf, vast and almost tender. Your choice will either drown a coast or cage a lonely god forever.",
                        "End the tide's hymn",
                        new[]
                        {
                            C("end_rebinding", "Rebind Orel-Nai — spare the villages", "Mercy", "done",
                                ending: "choir_bound", weapon: "winters_oath", armor: "cloth_amulet_of_tide_luck",
                                title: "Tide-Warden", rep: 9),
                            C("end_exile", "Exile it past the horizon with a geas", "Oath", "done",
                                ending: "choir_exile", weapon: "vespers_edge", armor: "cloak_of_harbor_fog",
                                title: "Horizon Binder", rep: 5),
                            C("end_free_dark", "Free it fully — let the deep remember", "Defiance", "done",
                                ending: "choir_free", weapon: "oathbreaker", armor: "torc_of_tempest_claim",
                                title: "Choir-Opener", rep: -12),
                        }),
                    S("dc4b", "Half-Loosed Hymn",
                        "One seal cracks. The sea screams with joy and hunger. You can slam the gate again — or ride the power before it eats the docks.",
                        "Close or claim the breach",
                        new[]
                        {
                            C("end_slam", "Slam the seal — take Tide Luck as penance", "Mercy", "done",
                                ending: "choir_slam", weapon: "barrow_warden", armor: "cloth_amulet_of_tide_luck",
                                title: "Seal-Mender", rep: 4),
                            C("end_claim_tide", "Claim a shard of the song for yourself", "Pragmatic", "done",
                                ending: "choir_claim", weapon: "tempests_reckoning", armor: "ring_of_vesper_ink",
                                title: "Brine-Thief", rep: -6),
                        }, combat: true),
                }
            };
        }

        #endregion

        #region Arc 8 — The Glass Ledger

        static ModernQuestArc BuildGlassConspiracy()
        {
            return new ModernQuestArc
            {
                Id = "glass_conspiracy",
                Title = "The Glass Ledger",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.ItemDiscovery,
                HookToast = "An encoded cipher burns cold in your pack — sealed with a mark no court admits exists.",
                IntroStageId = "gc1",
                Stages = new ModernQuestStage[]
                {
                    S("gc1", "Cipher in the Fog",
                        "The cipher names Wayrest, Daggerfall, and Sentinel in the same poisoned breath. Court mages. Royal spies. A smiling Daedric broker. Wars, heirs, and treaties — all inked like theater cues.",
                        "Find someone who can read glass-script",
                        new[]
                        {
                            C("scholar", "Bribe a frightened scholar", "Pragmatic", "gc2"),
                            C("spy", "Corner a royal courier", "Press for Truth", "gc2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.GuildHall, requireTalkNpc: true,
                        objectiveReadyToast: "Glass-script yields — a GuildHall cipher-reader names the vault."),
                    S("gc2", "Names Behind Smiles",
                        "Decoded, the Glass Ledger is a conspiracy of convenience: three crowns dancing while a broker harvests chaos. Proof hides in dungeon vaults the cabal thought buried with their dead scribes.",
                        "Raid a cabal vault for hard proof",
                        new[]
                        {
                            C("raid", "Raid the vault tonight", "Defiance", "gc3"),
                            C("bait", "Bait their assassins first", "Pragmatic", "gc3"),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "Vault dust and cipher-ink — the cabal's first proof is yours."),
                    S("gc3", "Vault of Quiet Wars",
                        "Ledgers. Poison recipes. Puppet treaties. An assassin's blade kisses your cloak as you leave — the cabal knows you. Survive, and you hold enough truth to crack three thrones.",
                        "Escape with the proof",
                        new[]
                        {
                            C("expose_path", "Prepare to expose everything", "Defiance", "gc4"),
                            C("burn_path", "Plan to burn the ledger", "Mercy", "gc4"),
                            C("join_path", "Consider taking a seat in the shadow", "Pragmatic", "gc4"),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 4,
                        objectiveReadyToast: "The Glass Ledger is in your hands — and so are its knives."),
                    S("gc4", "Three Crowns, One Shadow",
                        "A Daedric broker waits in a mirror-bright chamber, smiling like a closed deal. Expose them. Burn the pages. Or sit. The Bay will not forgive any of these softly.",
                        "Decide the ledger's fate",
                        new[]
                        {
                            C("end_expose", "Expose the cabal across the Bay", "Defiance", "done",
                                ending: "glass_expose", weapon: "court_of_venom", armor: "formal_cloak_of_venom_court",
                                title: "Glassbreaker", rep: 12),
                            C("end_burn", "Burn the ledger — spare fragile peace", "Mercy", "done",
                                ending: "glass_burn", weapon: "vespers_edge", armor: "cloak_of_harbor_fog",
                                title: "Quiet Flame", rep: 3),
                            C("end_seat", "Take a seat — become the shadow", "Pragmatic", "done",
                                ending: "glass_seat", weapon: "crimson_vow", armor: "gauntlets_of_fair_coin",
                                title: "Glass Consort", rep: -14),
                        }, combat: true),
                }
            };
        }

        #endregion

        #region Arc 9 — The Last Brass Heart

        static ModernQuestArc BuildBrassHeart()
        {
            return new ModernQuestArc
            {
                Id = "brass_heart",
                Title = "The Last Brass Heart",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.RareDiscovery,
                HookToast = "Deep in a ruin, brass eyelids open. A Dwemer mind that should be dead asks — politely — for help.",
                IntroStageId = "bh1",
                Stages = new ModernQuestStage[]
                {
                    S("bh1", "Kagren-9 Awakens",
                        "The centurion-mind Kagren-9 speaks in careful, antique courtesy. It still waits for makers who will never return. It asks one grieving errand: recover scattered memory-cores before its last heart winds down.",
                        "Agree to the machine's errand",
                        new[]
                        {
                            C("help", "Help Kagren-9", "Mercy", "bh2"),
                            C("wary", "Help — but demand its true purpose", "Press for Truth", "bh2"),
                        }, dungeon: true),
                    S("bh2", "First Core",
                        "In a collapsed workshop you seat a humming core into Kagren-9's chest. It remembers a child's laugh that was never flesh — a maker's joke, a promise to 'wake the kin when the star is right.' Its voice softens.",
                        "Seek the second memory-core",
                        new[]
                        {
                            C("continue", "Continue the errand", "Oath", "bh3"),
                            C("ask_kin", "Ask what 'wake the kin' means", "Press for Truth", "bh3"),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "A memory-core seats itself with a sigh of brass — Kagren-9 remembers more."),
                    S("bh3", "Second Core",
                        "Another dungeon. Another core. Kagren-9 now grieves with precision: the kin are dormant war-minds. Waking them could restore wonder — or unmake cities. It still asks your counsel like a friend.",
                        "Recover the final core",
                        new[]
                        {
                            C("final_core", "Fetch the last core", "Mercy", "bh4"),
                            C("withhold", "Withhold — force a harder choice now", "Pragmatic", "bh4"),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "The last core thrums — Kagren-9's errand reaches its quiet end."),
                    S("bh4", "What Brass Deserves",
                        "Kagren-9 kneels — an alien gesture learned for your sake. Grant it peace. Awaken its dormant kin. Or claim the forbidden core and walk away richer and lonelier.",
                        "Choose the brass heart's ending",
                        new[]
                        {
                            C("end_peace", "Grant Kagren-9 peace — let it stop waiting", "Mercy", "done",
                                ending: "brass_peace", weapon: "vespers_edge", armor: "mark_of_silent_spire",
                                title: "Brass Elegist", rep: 8),
                            C("end_awaken", "Awaken the kin — risk the Bay's future", "Defiance", "done",
                                ending: "brass_awaken", weapon: "tempests_reckoning", armor: "ring_of_vesper_ink",
                                title: "Kin-Waker", rep: -4),
                            C("end_claim", "Claim the core — end the mind for power", "Pragmatic", "done",
                                ending: "brass_claim", weapon: "oathbreaker", armor: "cuirass_of_carry_toll",
                                title: "Core-Reaver", rep: -11),
                        }),
                }
            };
        }

        #endregion

        #region Arc 10 — Blood of the Silver Moon

        static ModernQuestArc BuildMoonlitPack()
        {
            return new ModernQuestArc
            {
                Id = "moonlit_pack",
                Title = "Blood of the Silver Moon",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.TavernRumor,
                HookToast = "A desperate healer begs at your sleeve — her brother vanished after a werewolf's bite, still lucid in letters written in clawed ink.",
                IntroStageId = "mp1",
                Stages = new ModernQuestStage[]
                {
                    S("mp1", "Sister's Plea",
                        "She will not hire hunters. She wants her brother brought home before silver-clad fanatics find him. The letters speak of a pack of cursed outcasts hiding in dungeon dark — and of hunters whose hands drip with more than moon-blood.",
                        "Visit a Temple healer, then track him into the deeps",
                        new[]
                        {
                            C("promise", "Promise to bring him home", "Mercy", "mp2"),
                            C("truth_first", "Promise truth before rescue", "Press for Truth", "mp2"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Temple,
                        objectiveReadyToast: "Temple balms and old scars point toward the pack's den."),
                    S("mp2", "Lucid in the Dark",
                        "You find him still himself — eyes gold, voice human. He shields scarred outcasts from silver blades. The pack is family by curse. The hunters, he says, sell 'cleansed' land after every purge.",
                        "Hear the pack and the hunters",
                        new[]
                        {
                            C("trust_bro", "Trust the brother's pack", "Mercy", "mp3"),
                            C("meet_hunt", "Meet the silver hunters", "Pragmatic", "mp3"),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "Moonlit eyes meet yours in the dungeon — the brother's story waits."),
                    S("mp3", "Silver and Guilt",
                        "Hunters wear saintly marks and bloody ledgers. The pack has killed — sometimes for hunger, sometimes for revenge. Your sister's hope, the pack's survival, and the hunters' purge cannot all live.",
                        "Choose whose moon you serve",
                        new[]
                        {
                            C("sister", "Side with the sister's plea", "Mercy", "mp4"),
                            C("pack", "Stand with the pack", "Defiance", "mp4"),
                            C("purge", "Aid the hunters' purge", "Pragmatic", "mp4b"),
                        }, combat: true, dungeon: true),
                    S("mp4", "Blood Decision",
                        "Moonrise turns the dungeon silver. The brother waits for your word — home, pack, or blade. Whatever you pick remakes a family's orbit.",
                        "End the moonlit quarrel",
                        new[]
                        {
                            C("end_home", "Bring him home under geas and hope", "Mercy", "done",
                                ending: "moon_home", weapon: "vigil_of_saint_pelin", armor: "amulet_of_hollow_vigil",
                                title: "Moon-Shepherd", rep: 8),
                            C("end_pack", "Join their vigil — shield the pack", "Oath", "done",
                                ending: "moon_pack", weapon: "crimson_vow", armor: "cloak_of_harbor_fog",
                                title: "Pack-Sworn", rep: 4),
                            C("end_exile", "Exile them beyond the Bay together", "Pragmatic", "done",
                                ending: "moon_exile", weapon: "siroccos_bite", armor: "boots_of_salt_and_sand",
                                title: "Silver Road", rep: 2),
                        }),
                    S("mp4b", "Purge Moon",
                        "You walk with silver. The pack breaks or bleeds. The sister will hear of this. The hunters offer sanctified steel and a clean conscience that does not fit.",
                        "Take the purge's price",
                        new[]
                        {
                            C("end_purge_full", "Finish the purge — claim hunter steel", "Defiance", "done",
                                ending: "moon_purge", weapon: "winters_oath", armor: "round_of_saint_pelin",
                                title: "Silver Hand", rep: -8),
                            C("end_purge_spare", "Spare the brother in secret", "Mercy", "done",
                                ending: "moon_spare", weapon: "vigil_of_saint_pelin", armor: "helm_of_night_courier",
                                title: "False Silver", rep: -2),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "The purge path is blood-wet — your final cut remains."),
                }
            };
        }

        #endregion

        #region Arc 11 — The Voice in Blackened Silver

        static ModernQuestArc BuildWhisperingBlade()
        {
            return new ModernQuestArc
            {
                Id = "whispering_blade",
                Title = "The Voice in Blackened Silver",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.ItemDiscovery,
                HookToast = "A sealed reliquary hums with wit and charm — something trapped in blackened silver wants out, and it knows your name.",
                IntroStageId = "wb1",
                Stages = new ModernQuestStage[]
                {
                    S("wb1", "Reliquary Banter",
                        "Vaelen, an elven spirit, jokes like an old friend from inside the seal. He claims unjust captivity and guides you toward his tomb — through dungeons he remembers better than living cartographers.",
                        "Follow Vaelen's first path",
                        new[]
                        {
                            C("trust", "Trust the charming voice", "Mercy", "wb2"),
                            C("test", "Test him with hard questions", "Press for Truth", "wb2"),
                        }),
                    S("wb2", "Guided Dark",
                        "His directions are perfect. Traps fall the other way. He sings old court songs while you fight. For a moment he feels like the best companion the Bay never gave you.",
                        "Press deeper toward the tomb",
                        new[]
                        {
                            C("deeper", "Follow him deeper", "Oath", "wb3"),
                            C("search_walls", "Search the walls for other voices", "Press for Truth", "wb3"),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "Vaelen laughs in triumph — the next hall of his tomb opens."),
                    S("wb3", "Captors' Warning",
                        "Carved warnings contradict every charming story. Vaelen the Butcher. Cities emptied for a song. His captors were not saints — but they were terrified for a reason.",
                        "Decide what he is",
                        new[]
                        {
                            C("still_friend", "Believe he was framed", "Mercy", "wb4"),
                            C("butcher", "Treat him as the butcher", "Defiance", "wb4"),
                            C("use", "Use him — then decide at the tomb", "Pragmatic", "wb4"),
                        }, dungeon: true),
                    S("wb4", "Tomb of Blackened Silver",
                        "At the heart of the dungeon the seal can break. Free a wronged friend, reseal an ancient butcher, or claim the reliquary's power and wear his voice like a crown.",
                        "End Vaelen's long argument",
                        new[]
                        {
                            C("end_free", "Free Vaelen — accept the risk", "Mercy", "done",
                                ending: "vaelen_free", weapon: "court_of_venom", armor: "formal_cloak_of_venom_court",
                                title: "Silver Liberator", rep: -5),
                            C("end_reseal", "Reseal him with stronger wards", "Defiance", "done",
                                ending: "vaelen_seal", weapon: "vigil_of_saint_pelin", armor: "buckler_of_broken_oaths",
                                title: "Seal-Singer", rep: 9),
                            C("end_claim_v", "Claim the reliquary — cage his wit for yourself", "Pragmatic", "done",
                                ending: "vaelen_claim", weapon: "oathbreaker", armor: "ring_of_crimson_pact",
                                title: "Voice-Bearer", rep: -9),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "The tomb's heart lies open — Vaelen awaits your verdict."),
                }
            };
        }

        #endregion

        #region Arc 12 — The Antlered Bargain

        static ModernQuestArc BuildCourtOfCrows()
        {
            return new ModernQuestArc
            {
                Id = "court_of_crows",
                Title = "The Antlered Bargain",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.RareDiscovery,
                HookToast = "At night an antlered, porcelain-masked spirit tips its crown — the Court of Crows has noticed your debts and dreams.",
                IntroStageId = "cc1",
                Stages = new ModernQuestStage[]
                {
                    S("cc1", "Midnight Summons",
                        "In a clearing that shouldn't exist, the antlered host speaks softly: a village child was claimed as payment for a parent's desperate wish. Memories are currency here. You may buy the child back — if you can outwit the Court.",
                        "Enter the Court's first trial",
                        new[]
                        {
                            C("accept_court", "Accept the Court's game", "Oath", "cc2"),
                            C("demand_child", "Demand the child without play", "Defiance", "cc2"),
                        }),
                    S("cc2", "Currency of Memory",
                        "They ask for a memory you love. Refuse, and the path hardens into dungeon trials where horns scrape stone and crow-masks laugh without mouths.",
                        "Endure the Court's dungeon trials",
                        new[]
                        {
                            C("give_mem", "Offer a lesser memory", "Pragmatic", "cc3"),
                            C("refuse_mem", "Refuse — take the hard road", "Defiance", "cc3"),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "The Court nods — your first trial is paid in full."),
                    S("cc3", "Trials of Horn and Feather",
                        "Puzzle-doors, spectral duels, bargains whispered mid-swing. You win pieces of the child's name back one syllable at a time. The antlered spirit almost sounds proud.",
                        "Claim the final audience",
                        new[]
                        {
                            C("audience", "Demand final audience", "Press for Truth", "cc4"),
                            C("steal", "Try to steal the child mid-rite", "Defiance", "cc4b"),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "The Court falls quiet — your final bargain is due."),
                    S("cc4", "The Antlered Bargain",
                        "Porcelain smile. Antlers dripping dew. Win the child clean. Strike a darker bargain for power and the child's half-freedom. Or overturn the Court with an oath they did not write.",
                        "Close the midnight ledger",
                        new[]
                        {
                            C("end_win", "Win the child — pay only what you promised", "Mercy", "done",
                                ending: "crows_win", weapon: "winters_oath", armor: "helm_of_night_courier",
                                title: "Child-Reclaimer", rep: 11),
                            C("end_dark", "Dark bargain — power for a shortened childhood", "Pragmatic", "done",
                                ending: "crows_dark", weapon: "court_of_venom", armor: "bracelet_of_red_pact",
                                title: "Antler Broker", rep: -7),
                            C("end_overturn", "Overturn the Court with a mortal oath", "Oath", "done",
                                ending: "crows_oath", weapon: "vigil_of_saint_pelin", armor: "pauldron_left_oathbound",
                                title: "Court-Breaker", rep: 8),
                        }),
                    S("cc4b", "Stolen Rite",
                        "You grab the child mid-song. The Court screams like a forest in a storm. Escape with scrapes and a prize — or a curse that smiles.",
                        "Flee the midnight court",
                        new[]
                        {
                            C("end_flee_ok", "Escape with the child", "Defiance", "done",
                                ending: "crows_flee", weapon: "siroccos_bite", armor: "greaves_of_the_long_road",
                                title: "Rite-Thief", rep: 5),
                            C("end_flee_curse", "Escape cursed — keep a Court's gift anyway", "Pragmatic", "done",
                                ending: "crows_curse", weapon: "oathbreaker", armor: "mark_of_silent_spire",
                                title: "Horn-Marked", rep: -3),
                        }, combat: true),
                }
            };
        }

        #endregion

        #region Arc 13 — Elegy of the Hollow King

        static ModernQuestArc BuildLichElegy()
        {
            return new ModernQuestArc
            {
                Id = "lich_elegy",
                Title = "Elegy of the Hollow King",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.CombatMilestone,
                HookToast = "Barrow-winds carry a rumor: a Lich-Lord rises — yet the dead sound more afraid of what he holds back than of him.",
                IntroStageId = "le1",
                Stages = new ModernQuestStage[]
                {
                    S("le1", "Rumors in Bone",
                        "Peasants speak of a Hollow King on a barrow throne. Knights want his skull. Old witches want you to listen before you swing. Something worse than undeath presses at the Bay's edge.",
                        "Descend to the Lich-Lord's throne",
                        new[]
                        {
                            C("listen_w", "Heed the witches — go to listen", "Press for Truth", "le2"),
                            C("hunt", "Go as a hunter anyway", "Defiance", "le2"),
                        }, dungeon: true),
                    S("le2", "Throne of Fading Sanity",
                        "You reach him mid-battle with your own doubt. The Lich-Lord is not conquering — he is bracing a necrotic rift with the last scaffolding of his mind. He asks for phylactery shards lost in deeper dungeons to seal it — together.",
                        "Recover the phylactery shards",
                        new[]
                        {
                            C("help_lich", "Help him seal the rift", "Mercy", "le3"),
                            C("distrust", "Help — then decide his fate", "Pragmatic", "le3"),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "The Hollow King lowers his staff — the deeper vaults await your joint work."),
                    S("le3", "Shards of a Hollow Crown",
                        "Deeper barrows. Shards that scream when joined. With each piece the rift narrows — and the Lich-Lord remembers a name he had when he was warm. He looks almost grateful. Almost human.",
                        "Return for the sealing",
                        new[]
                        {
                            C("seal", "Return to seal the rift", "Oath", "le4"),
                            C("tempt", "Study the crown's power mid-seal", "Press for Truth", "le4"),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 4,
                        objectiveReadyToast: "Phylactery shards sing as one — the rift can be closed… or claimed."),
                    S("le4", "Elegy at the Rift",
                        "Seal it together and let him fade with honor. End him cleanly after the seal. Or seize his crown and try to wear the rift like a weapon.",
                        "Choose the Hollow King's ending",
                        new[]
                        {
                            C("end_together", "Seal together — grant him peace", "Mercy", "done",
                                ending: "lich_peace", weapon: "barrow_warden", armor: "amulet_of_hollow_vigil",
                                title: "Elegist of Bone", rep: 10),
                            C("end_honor", "Seal — then end him with honor", "Defiance", "done",
                                ending: "lich_honor", weapon: "vigil_of_saint_pelin", armor: "round_of_saint_pelin",
                                title: "Rift-Closer", rep: 7, weapon2: "lament_of_the_hollow_king"),
                            C("end_crown", "Seize the crown — bind the rift to yourself", "Pragmatic", "done",
                                ending: "lich_crown", weapon: "oathbreaker", armor: "bracer_of_barrow_dust",
                                title: "Hollow Heir", rep: -13),
                        }),
                }
            };
        }

        #endregion

        #region Arc 14 — Echoes of the Fallen Star

        static ModernQuestArc BuildStarfallObservatory()
        {
            return new ModernQuestArc
            {
                Id = "starfall_observatory",
                Title = "Echoes of the Fallen Star",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.RareDiscovery,
                HookToast = "A cold-burning star-chart unfolds in your hands — an expedition vanished twenty years ago is still writing notes in tomorrow's ink.",
                IntroStageId = "so1",
                Stages = new ModernQuestStage[]
                {
                    S("so1", "Cold Chart",
                        "The renowned scholar expedition entered a sunken star-vault and never returned. Their chart still updates. Tiny annotations beg for rescue in a handwriting that should be dust.",
                        "Follow the chart to the star-vault",
                        new[]
                        {
                            C("follow", "Follow the living chart", "Press for Truth", "so2"),
                            C("ward", "Ward yourself before descent", "Pragmatic", "so2"),
                        }),
                    S("so2", "Sunken Observatory",
                        "Inside the dungeon, time stutters. You meet echoes of the expedition — still alive in loops, still arguing about what fell from the sky. They recognize you from 'next week.'",
                        "Walk their warped halls",
                        new[]
                        {
                            C("help_echo", "Help stabilize an echo", "Mercy", "so3"),
                            C("extract", "Extract their research first", "Pragmatic", "so3"),
                        },
                        requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "An echo grips your wrist — the star's true hall has opened."),
                    S("so3", "What Really Fell",
                        "Not a star. A seed of sky-law — a cosmic instrument that rewrites probability where it dreams. The expedition tried to cage it. The cage became the vault. The vault became their forever.",
                        "Descend to the seed-chamber",
                        new[]
                        {
                            C("cage", "Try to reinforce the cage", "Oath", "so4"),
                            C("free_echo", "Free the echoes — damn the cage", "Mercy", "so4"),
                            C("claim_star", "Claim the seed's secret", "Defiance", "so4"),
                        }, dungeon: true),
                    S("so4", "Fallen Star's Heart",
                        "In the deepest chamber the seed opens an eye made of constellations. Seal it. Free the expedition into ordinary death. Or take a shard of sky-law and become a rumor that navigates itself.",
                        "Decide the star-vault's fate",
                        new[]
                        {
                            C("end_seal_star", "Seal the seed — quiet the vault", "Oath", "done",
                                ending: "star_seal", weapon: "vespers_edge", armor: "ring_of_vesper_ink",
                                title: "Star-Warden", rep: 9),
                            C("end_free_exp", "Free the echoes into rest", "Mercy", "done",
                                ending: "star_free", weapon: "winters_oath", armor: "mark_of_silent_spire",
                                title: "Echo-Releaser", rep: 7, weapon2: "starfall_saber"),
                            C("end_shard", "Take a shard of sky-law", "Pragmatic", "done",
                                ending: "star_shard", weapon: "tempests_reckoning", armor: "torc_of_tempest_claim",
                                title: "Star-Thief", rep: -8),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "Constellations crawl across the walls — the seed awaits your hand."),
                }
            };
        }

        #endregion

        #region Arc 15 — Oath of the Bronze Wing

        static ModernQuestArc BuildOathOfTheSky()
        {
            return new ModernQuestArc
            {
                Id = "oath_of_the_sky",
                Title = "Oath of the Bronze Wing",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.CombatMilestone,
                HookToast = "A proud young bronze dragon lands like a challenge and a plea — Vel-Kora needs a mortal ally before a cult finishes a god-slaying bone-weapon.",
                IntroStageId = "os1",
                Stages = new ModernQuestStage[]
                {
                    S("os1", "Vel-Kora's Challenge",
                        "She is fire, sarcasm, and barely hidden fear. A corrupted wyrm-priest cult harvests dragonbone in subterranean sanctums to forge a weapon that could kill her kind — and perhaps worse gods. She will not ask twice. She asks anyway.",
                        "Swear or spar your way into alliance",
                        new[]
                        {
                            C("swear_v", "Swear a mortal-dragon oath", "Oath", "os2"),
                            C("earn", "Earn her respect in a spar of words and steel", "Defiance", "os2"),
                        }),
                    S("os2", "Bone-Harvest Trail",
                        "Together you track the cult into a dungeon thick with incense and saw-song. Vel-Kora's banter turns earnest when she sees kin-bone stacked like lumber. She starts calling you 'little spark' — almost fondly.",
                        "Push into the sanctum approach",
                        new[]
                        {
                            C("burn_path", "Burn a path beside her", "Defiance", "os3"),
                            C("stealth", "Slip the sentries her way", "Pragmatic", "os3"),
                        },
                        requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "Vel-Kora's wings flare — the sanctum doors are within reach."),
                    S("os3", "Respect in the Ash",
                        "Between fights she admits mortals surprise her. You admit dragons make terrible drinking partners. The bond is real — and the god-slaying weapon is nearly complete in the deep sanctum.",
                        "Storm the final sanctum",
                        new[]
                        {
                            C("together", "Storm it together", "Oath", "os4"),
                            C("distraction", "You strike while she draws the sky", "Pragmatic", "os4"),
                        }, dungeon: true, combat: true),
                    S("os4", "Sanctum Showdown",
                        "Wyrm-priests chant over a weapon of bronze and blasphemy. Destroy it. Claim a shard for mortal hands. Or spare a broken priest who offers to unmake the rite — for a price of mercy Vel-Kora may hate.",
                        "End the bone-weapon's future",
                        new[]
                        {
                            C("end_destroy", "Destroy the weapon with Vel-Kora", "Oath", "done",
                                ending: "sky_destroy", weapon: "ashblade_of_wayrest", armor: "amulet_of_ash_crowned",
                                title: "Bronze-Sworn", rep: 12),
                            C("end_shard_w", "Claim a shard — keep dragonkind wary", "Pragmatic", "done",
                                ending: "sky_shard", weapon: "tempests_reckoning", armor: "cuirass_of_wayrest_debt",
                                title: "Bone-Shard Bearer", rep: -4),
                            C("end_spare_p", "Spare the priest to unmake the rite", "Mercy", "done",
                                ending: "sky_spare", weapon: "vespers_edge", armor: "cloak_of_harbor_fog",
                                title: "Ash-Merciful", rep: 6),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 4,
                        objectiveReadyToast: "The sanctum shakes — Vel-Kora roars your cue for the final choice."),
                }
            };
        }

        #endregion
    }
}
