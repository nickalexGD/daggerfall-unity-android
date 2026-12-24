// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using DaggerfallConnect;

namespace DaggerfallWorkshop.Game
{
    public enum ModernQuestHookKind
    {
        TavernRumor,
        ItemDiscovery,
        ReputationMilestone,
        RareDiscovery,
        CombatMilestone,
        CityHappening,
        BuildingVisit,
        NightWalk,
        RestDiscovery,
        RelicDrop,
    }

    public enum ModernQuestTier
    {
        Epic = 0,
        Medium = 1,
        Small = 2,
    }

    public struct ModernQuestChoice
    {
        public string Id;
        public string Label;
        public string Tone; // Mercy / Defiance / Pragmatic / Press for Truth
        public string NextStage;
        public string RewardWeaponId; // optional, granted when reaching this choice's ending
        public string RewardWeaponId2; // optional second blade (epic endings that already grant one)
        public string RewardArmorId;
        public string WorldTitle;
        public int RepDelta;
        public string EndingId; // if set, completes arc
    }

    public struct ModernQuestStage
    {
        public string Id;
        public string Title;
        public string Body; // 2–4 punchy sentences
        public string PinText;
        public ModernQuestChoice[] Choices;
        public bool IsCombatHint;
        public bool IsDungeonHint;
        /// <summary>Player must enter a dungeon while on this stage before choices unlock.</summary>
        public bool RequiresDungeon;
        /// <summary>Player must slay this many additional foes since reaching the stage.</summary>
        public int RequiredFoes;
        /// <summary>Toast shown the first time the stage objective is completed.</summary>
        public string ObjectiveReadyToast;
        /// <summary>Enter a building of this type (default None = off).</summary>
        public DFLocation.BuildingTypes RequiredBuilding;
        /// <summary>Enter any House1–House6 or HouseForSale.</summary>
        public bool RequireAnyHouse;
        /// <summary>Stage objective must be met at night (WorldTime.Now.IsNight).</summary>
        public bool RequireNight;
        /// <summary>Open talk / rumor dialogue with an NPC.</summary>
        public bool RequireTalkNpc;
        /// <summary>Finish a rest (DaggerfallRestWindow.OnRestFinished).</summary>
        public bool RequireRest;
    }

    public struct ModernQuestArc
    {
        public string Id;
        public string Title;
        public ModernQuestHookKind Hook;
        public string HookToast;
        public string IntroStageId;
        public ModernQuestStage[] Stages;
        public ModernQuestTier Tier;
    }

    /// <summary>
    /// Punchy, phone-readable branching quest content for signature arcs.
    /// Spoilers kept structural — twists live in stage text.
    /// High-fantasy arcs 6–15 live in ModernQuestCatalogHighFantasy.cs (partial).
    /// </summary>
    public static partial class ModernQuestCatalog
    {
        public static readonly ModernQuestArc[] Arcs = BuildArcs();

        public static bool TryGetArc(string id, out ModernQuestArc arc)
        {
            for (int i = 0; i < Arcs.Length; i++)
            {
                if (Arcs[i].Id == id)
                {
                    arc = Arcs[i];
                    return true;
                }
            }
            arc = default(ModernQuestArc);
            return false;
        }

        public static bool TryGetStage(ModernQuestArc arc, string stageId, out ModernQuestStage stage)
        {
            if (arc.Stages != null)
            {
                for (int i = 0; i < arc.Stages.Length; i++)
                {
                    if (arc.Stages[i].Id == stageId)
                    {
                        stage = arc.Stages[i];
                        return true;
                    }
                }
            }
            stage = default(ModernQuestStage);
            return false;
        }

        static ModernQuestArc[] BuildArcs()
        {
            var list = new List<ModernQuestArc>(60);
            list.Add(BuildAshCrowned());
            list.Add(BuildHollowVigil());
            list.Add(BuildPaleSovereign());
            list.Add(BuildSilentSpire());
            list.Add(BuildRedPact());
            AppendHighFantasyArcs(list);
            AppendExpandedArcs(list);
            AppendWave2Arcs(list);
            // Dragon-Speaker Lineage (DragonLore/) — Jacari Vincent epic arc
            list.Add(DragonLineageQuestCatalog.BuildArc());
            return list.ToArray();
        }

        public static string TierBadge(ModernQuestTier tier)
        {
            switch (tier)
            {
                case ModernQuestTier.Epic: return "[Epic]";
                case ModernQuestTier.Medium: return "[Side]";
                case ModernQuestTier.Small: return "[Short]";
                default: return string.Empty;
            }
        }

        static ModernQuestChoice C(string id, string label, string tone, string next, string ending = null, string weapon = null, string armor = null, string title = null, int rep = 0, string weapon2 = null)
        {
            return new ModernQuestChoice
            {
                Id = id,
                Label = label,
                Tone = tone,
                NextStage = next,
                EndingId = ending,
                RewardWeaponId = weapon,
                RewardWeaponId2 = weapon2,
                RewardArmorId = armor,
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
            bool dungeon = false,
            bool requiresDungeon = false,
            int requiredFoes = 0,
            string objectiveReadyToast = null,
            DFLocation.BuildingTypes requiredBuilding = DFLocation.BuildingTypes.None,
            bool requireAnyHouse = false,
            bool requireNight = false,
            bool requireTalkNpc = false,
            bool requireRest = false)
        {
            return new ModernQuestStage
            {
                Id = id,
                Title = title,
                Body = body,
                PinText = pin,
                Choices = choices,
                IsCombatHint = combat,
                IsDungeonHint = dungeon || requiresDungeon,
                RequiresDungeon = requiresDungeon,
                RequiredFoes = requiredFoes,
                ObjectiveReadyToast = objectiveReadyToast,
                RequiredBuilding = requiredBuilding,
                RequireAnyHouse = requireAnyHouse,
                RequireNight = requireNight,
                RequireTalkNpc = requireTalkNpc,
                RequireRest = requireRest,
            };
        }

        #region Arc 1 — The Ash-Crowned Debt

        static ModernQuestArc BuildAshCrowned()
        {
            return new ModernQuestArc
            {
                Id = "ash_crowned",
                Title = "The Ash-Crowned Debt",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.TavernRumor,
                HookToast = "In the tavern haze, a courier's whisper finds you — a noble house drowning in ash and debt.",
                IntroStageId = "a1",
                Stages = new ModernQuestStage[]
                {
                    S("a1", "Embers in the Cup",
                        "A Wayrest ledger-man buys your silence with sour wine. House Vayne owes the Ash-Crowned Company — and the collectors arrive at dawn. He begs you to find what they truly want before blood answers numbers.",
                        "Talk to townsfolk about House Vayne",
                        new[]
                        {
                            C("listen", "Hear the collectors out", "Pragmatic", "a2"),
                            C("hide", "Hide the ledger-man first", "Mercy", "a2b"),
                        },
                        requireTalkNpc: true,
                        objectiveReadyToast: "Rumors name House Vayne — the collectors are already at the gate."),
                    S("a2", "Ash at the Gate",
                        "Three sellswords in soot-black cloaks. Their captain smiles without warmth: the debt is a blade, not a purse. They offer you a cut if you open Vayne's vault tonight.",
                        "Enter a noble house at night",
                        new[]
                        {
                            C("side_company", "Take the Company's gold", "Pragmatic", "a3_company"),
                            C("side_vayne", "Stand with House Vayne", "Defiance", "a3_vayne"),
                            C("press", "Ask what the vault really holds", "Press for Truth", "a3_truth"),
                        },
                        requireAnyHouse: true, requireNight: true,
                        objectiveReadyToast: "Night hush settles on the residence — the vault wait ends."),
                    S("a2b", "Cellar Shadows",
                        "You stash the ledger-man beneath a tannery. He confesses: the Ash-Crowned don't want coin — they want a relic blade smuggled from Wayrest's ashes. The Company already knows your name.",
                        "Slip into an unsuspecting house cellar",
                        new[]
                        {
                            C("warn_vayne", "Warn House Vayne", "Mercy", "a3_vayne"),
                            C("steal_first", "Take the relic yourself", "Pragmatic", "a3_truth"),
                        },
                        requireAnyHouse: true,
                        objectiveReadyToast: "The cellar door yields — ash and debt wait upstairs."),
                    S("a3_company", "Soot Ledger",
                        "You walk the Company into the vault. Lady Vayne's heir draws steel — then falters when the captain names her brother's secret war-debt. Betrayal cuts both ways. The relic waits. So does a choice.",
                        "Claim or refuse the Ashblade",
                        new[]
                        {
                            C("end_company", "Claim Ashblade — leave them to their war", "Pragmatic", "done",
                                ending: "ash_company", weapon: "ashblade_of_wayrest", armor: "cuirass_of_wayrest_debt",
                                title: "Ash-Broker", rep: -5),
                            C("end_spare", "Spare the heir — take Court of Venom instead", "Mercy", "done",
                                ending: "ash_spare", weapon: "court_of_venom", armor: "formal_cloak_of_venom_court",
                                title: "Quiet Arbiter", rep: 5),
                        }, combat: true),
                    S("a3_vayne", "House of Cinders",
                        "You bar the gate with Vayne steel. The captain laughs — then reveals their 'debt' was forged by Vayne's own kin to invite conquest. The heir knew. The relic is payment for silence.",
                        "Face the heir's truth",
                        new[]
                        {
                            C("end_justice", "Expose the heir — seize Ashblade for the Bay", "Defiance", "done",
                                ending: "ash_justice", weapon: "ashblade_of_wayrest", armor: "buckler_of_broken_oaths",
                                title: "Debtbreaker", rep: 8),
                            C("end_mercy_v", "Burn the ledger — keep Court of Venom hidden", "Mercy", "done",
                                ending: "ash_mercy", weapon: "court_of_venom", armor: "cloak_of_harbor_fog",
                                title: "Ash-Silent", rep: 2),
                        }, combat: true),
                    S("a3_truth", "What Fire Remembers",
                        "The vault holds more than steel: names of towns marked for 'collection.' The Company and Vayne wrote the list together. You alone hold the pages now.",
                        "Choose who inherits the ash",
                        new[]
                        {
                            C("end_publish", "Publish the list — take Ashblade as proof", "Defiance", "done",
                                ending: "ash_truth", weapon: "ashblade_of_wayrest", armor: "helm_of_iliac_watch",
                                title: "Witness of Ash", rep: 10),
                            C("end_sell", "Sell silence to both — keep Venom close", "Pragmatic", "done",
                                ending: "ash_sell", weapon: "court_of_venom", armor: "gauntlets_of_fair_coin",
                                title: "Two-Faced Broker", rep: -8),
                        }),
                }
            };
        }

        #endregion

        #region Arc 2 — The Hollow Vigil

        static ModernQuestArc BuildHollowVigil()
        {
            return new ModernQuestArc
            {
                Id = "hollow_vigil",
                Title = "The Hollow Vigil",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.ItemDiscovery,
                HookToast = "You find a cracked monastic seal — blood still dark in the grooves. A hollow order is calling.",
                IntroStageId = "h1",
                Stages = new ModernQuestStage[]
                {
                    S("h1", "Seal of Dust",
                        "The seal names the Vigil of Saint Pelin — knights who swore to watch a barrow and never leave. Locals say the watch still walks. Something in the crypt answers when the seal is warm.",
                        "Consult a Temple, then seek the barrow",
                        new[]
                        {
                            C("enter", "Enter the barrow at dusk", "Defiance", "h2"),
                            C("ask", "Ask the chapel's last acolyte", "Press for Truth", "h2b"),
                        }, dungeon: true,
                        requiredBuilding: DFLocation.BuildingTypes.Temple,
                        objectiveReadyToast: "Temple incense clings to the seal — the barrow path is clear."),
                    S("h2", "Oath in the Dark",
                        "A helmeted figure bars the inner gate — not mindless. It speaks of a broken vow and a hunger sealed beneath. It begs you to kill the 'saint's heart' before the order rises wrong.",
                        "Choose the knight's plea",
                        new[]
                        {
                            C("trust", "Trust the warden — descend deeper", "Mercy", "h3_warden"),
                            C("strike", "Strike the warden down", "Defiance", "h3_strike"),
                        }, combat: true, dungeon: true),
                    S("h2b", "Last Candle",
                        "The acolyte admits the Vigil bound a living saint to starve a worse thing. The 'monster' is the lock. Break it, and the barrow empties into the Bay.",
                        "Return to the barrow with open eyes",
                        new[]
                        {
                            C("keep_lock", "Keep the lock — end the false hunt", "Mercy", "h3_warden"),
                            C("break_lock", "Break the lock for power", "Pragmatic", "h3_strike"),
                        }),
                    S("h3_warden", "Dawn Below",
                        "Together you reinforce the seal. The warden offers the Vigil's blade — or the barrow's heavier steel — then asks to be forgotten as a knight, not a beast.",
                        "Accept a relic of the Vigil",
                        new[]
                        {
                            C("end_vigil", "Take Vigil of Saint Pelin", "Mercy", "done",
                                ending: "vigil_kept", weapon: "vigil_of_saint_pelin", armor: "amulet_of_hollow_vigil",
                                title: "Oathkeeper", rep: 6),
                            C("end_barrow", "Take Barrow-Warden", "Pragmatic", "done",
                                ending: "barrow_kept", weapon: "barrow_warden", armor: "bracer_of_barrow_dust",
                                title: "Barrow Ally", rep: 3),
                        }),
                    S("h3_strike", "Hollow Victory",
                        "The warden falls. Something older uncoils. You survive — barely — and the barrow's prizes are yours. The Bay will feel the leak for years.",
                        "Claim what the dark leaves",
                        new[]
                        {
                            C("end_ruin_v", "Claim Vigil — wear the guilt", "Defiance", "done",
                                ending: "vigil_broken", weapon: "vigil_of_saint_pelin", armor: "round_of_saint_pelin",
                                title: "Vow-Slayer", rep: -6),
                            C("end_ruin_b", "Claim Barrow-Warden — own the hunger", "Pragmatic", "done",
                                ending: "barrow_broken", weapon: "barrow_warden", armor: "pauldron_left_oathbound",
                                title: "Hollow Heir", rep: -10),
                        }, combat: true, dungeon: true),
                }
            };
        }

        #endregion

        #region Arc 3 — The Pale Sovereign

        static ModernQuestArc BuildPaleSovereign()
        {
            return new ModernQuestArc
            {
                Id = "pale_sovereign",
                Title = "The Pale Sovereign",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.ReputationMilestone,
                HookToast = "A courier presses a wax-pale letter into your hand. The Ledger has noticed you.",
                IntroStageId = "p1",
                Stages = new ModernQuestStage[]
                {
                    S("p1", "Ink Without Mercy",
                        "The Pale Ledger erases debts by erasing debtors. Their inquisitor — the Sovereign — never loses a hunt. Your 'allies' in town already sold your route. Stand, or be filed under ash.",
                        "Survive the first Ledger ambush",
                        new[]
                        {
                            C("stand", "Stand and fight the hunters", "Defiance", "p2"),
                            C("vanish", "Vanish into the alleys", "Pragmatic", "p2b"),
                        }, combat: true),
                    S("p2", "Names on Pale Paper",
                        "You break the ambush. A dying hunter names your contact as the tipster. The Sovereign wants a winter-bound blade — or a storm-forged one — from your corpse either way.",
                        "Ask around town, then confront the tipster",
                        new[]
                        {
                            C("execute", "End the tipster", "Defiance", "p3"),
                            C("use", "Force them to bait the Sovereign", "Pragmatic", "p3"),
                            C("forgive", "Spare them — find another way", "Mercy", "p3b"),
                        },
                        requireTalkNpc: true,
                        objectiveReadyToast: "A nervous tipster's name surfaces — the Ledger's ink runs toward you."),
                    S("p2b", "Cold Trail",
                        "You slip the net. In a rain-slick warehouse you find cages of 'ledgered' folk and a map of the Sovereign's next purge. Your tipster's handwriting marks your inn.",
                        "Rest at an inn, then turn the hunt",
                        new[]
                        {
                            C("free", "Free the caged — announce war", "Mercy", "p3"),
                            C("trap", "Turn the warehouse into a trap", "Pragmatic", "p3"),
                        },
                        requireRest: true,
                        objectiveReadyToast: "Dawn after restless sleep — the warehouse map burns in your mind."),
                    S("p3", "Against the Ledger",
                        "The Sovereign arrives like winter given a voice. Allies scatter. You are the only name left unchecked. The duel decides which blade leaves the field.",
                        "Finish the Sovereign",
                        new[]
                        {
                            C("end_winter", "Break them — claim Winter's Oath", "Defiance", "done",
                                ending: "pale_winter", weapon: "winters_oath", armor: "kite_of_the_pale_ledger",
                                title: "Ledger-Bane", rep: 12),
                            C("end_tempest", "Outlast them — claim Tempest's Reckoning", "Pragmatic", "done",
                                ending: "pale_tempest", weapon: "tempests_reckoning", armor: "torc_of_tempest_claim",
                                title: "Storm Debtor", rep: 8),
                        }, combat: true),
                    S("p3b", "Borrowed Dawn",
                        "Mercy buys a hidden route under the docks. The Sovereign still comes — fewer blades at your back, cleaner conscience. Choose your answer in steel.",
                        "Final stand beneath the piers",
                        new[]
                        {
                            C("end_winter_m", "Winter's Oath — mercy remembered", "Mercy", "done",
                                ending: "pale_winter_m", weapon: "winters_oath", armor: "helm_of_night_courier",
                                title: "Pale Defiant", rep: 10),
                            C("end_tempest_m", "Tempest's Reckoning — no more running", "Defiance", "done",
                                ending: "pale_tempest_m", weapon: "tempests_reckoning", armor: "pauldron_right_ledger",
                                title: "Unfiled", rep: 9),
                        }, combat: true),
                }
            };
        }

        #endregion

        #region Arc 4 — The Silence Beneath the Spire

        static ModernQuestArc BuildSilentSpire()
        {
            return new ModernQuestArc
            {
                Id = "silent_spire",
                Title = "The Silence Beneath the Spire",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.RareDiscovery,
                HookToast = "Night air thins. A spire-shaped silence settles over the road — something below is listening.",
                IntroStageId = "s1",
                Stages = new ModernQuestStage[]
                {
                    S("s1", "Quiet Geometry",
                        "Waystones hum when you pass. A mage-archivist claims a buried spire eats sound — and secrets. Their apprentice already went down. The notes stop mid-sentence.",
                        "Visit a Library or Bookseller, then find the spire",
                        new[]
                        {
                            C("follow_notes", "Follow the apprentice's notes", "Press for Truth", "s2"),
                            C("trust_arch", "Trust the archivist's map", "Pragmatic", "s2b"),
                        }, dungeon: true,
                        requiredBuilding: DFLocation.BuildingTypes.Library,
                        objectiveReadyToast: "Dusty shelves yield a spire sketch — the silence has an address."),
                    S("s2", "Echo Without Voice",
                        "Below, you find the apprentice alive — and wrong. They mouth words you hear in your skull: the archivist built the spire to bottle a god of silence. The apprentice wants it opened.",
                        "Believe whom?",
                        new[]
                        {
                            C("believe_app", "Side with the apprentice", "Defiance", "s3_open"),
                            C("believe_arch", "Drag them back to the archivist", "Pragmatic", "s3_seal"),
                        }, dungeon: true),
                    S("s2b", "Archivist's Gift",
                        "The map leads true — into a ritual circle still warm. The archivist waits above a chained figure that looks like the apprentice. 'Silence must have a throat,' they say.",
                        "Interrupt the rite",
                        new[]
                        {
                            C("stop_rite", "Stop the rite", "Mercy", "s3_seal"),
                            C("finish_rite", "Finish what they started", "Pragmatic", "s3_open"),
                        }, combat: true, dungeon: true),
                    S("s3_seal", "Sealed Hymn",
                        "You bind the spire shut. The archivist either flees or falls. A violet-edged blade — or a darker claymore — answers the quiet you kept.",
                        "Choose the spire's gift",
                        new[]
                        {
                            C("end_vesper", "Claim Vesper's Edge", "Mercy", "done",
                                ending: "spire_vesper", weapon: "vespers_edge", armor: "ring_of_vesper_ink",
                                title: "Spire-Warden", rep: 7),
                            C("end_oath_s", "Claim Oathbreaker", "Defiance", "done",
                                ending: "spire_oath", weapon: "oathbreaker", armor: "mark_of_silent_spire",
                                title: "Silence-Sworn", rep: 4),
                        }),
                    S("s3_open", "The Throat Opens",
                        "Sound dies across a mile of night. You live. The Bay will whisper of what you freed. The blades left behind are payment — or warning.",
                        "Take a relic from the open throat",
                        new[]
                        {
                            C("end_vesper_o", "Vesper's Edge — keep one voice", "Pragmatic", "done",
                                ending: "spire_open_v", weapon: "vespers_edge", armor: "amulet_of_ash_crowned",
                                title: "Last Echo", rep: -4),
                            C("end_oath_o", "Oathbreaker — wear the quiet crime", "Defiance", "done",
                                ending: "spire_open_o", weapon: "oathbreaker", armor: "ring_of_crimson_pact",
                                title: "Throat-Opener", rep: -12),
                        }, combat: true),
                }
            };
        }

        #endregion

        #region Arc 5 — Sands of the Red Pact

        static ModernQuestArc BuildRedPact()
        {
            return new ModernQuestArc
            {
                Id = "red_pact",
                Title = "Sands of the Red Pact",
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.CombatMilestone,
                HookToast = "A red-thread token appears among your spoils. The Pact has begun hunting you.",
                IntroStageId = "r1",
                Stages = new ModernQuestStage[]
                {
                    S("r1", "Thread on the Blade",
                        "Desert assassins of the Red Pact mark magistrates and mercenaries alike. A corrupt coast judge sold your name to buy another year of life. Their hunter does not miss twice.",
                        "Survive the hunter's first pass",
                        new[]
                        {
                            C("fight_h", "Face the hunter now", "Defiance", "r2"),
                            C("track_h", "Track them back to the Pact", "Press for Truth", "r2b"),
                        }, combat: true),
                    S("r2", "Sand and Sentence",
                        "You wound the hunter. They offer a pact of their own: expose the magistrate, and the Red Pact calls off the hunt — if you also kill a witness who can hang them all.",
                        "Visit the Palace or Bank, then answer the hunter",
                        new[]
                        {
                            C("expose", "Expose the magistrate — spare the witness", "Mercy", "r3"),
                            C("kill_w", "Kill the witness — buy the Pact's peace", "Pragmatic", "r3b"),
                            C("refuse", "Refuse both — finish the hunter", "Defiance", "r3c"),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Palace,
                        objectiveReadyToast: "Palace clerks whisper the magistrate's route — the Pact waits on your answer."),
                    S("r2b", "Camp of Red Thread",
                        "You find the Pact's coastal camp. The magistrate's gold chests sit open. The hunter returns smiling: you walked into the second half of the trap on purpose — theirs, or yours?",
                        "Flip the hunt",
                        new[]
                        {
                            C("burn_camp", "Burn the camp — free the marked", "Defiance", "r3"),
                            C("deal_camp", "Deal: magistrate dies, you walk", "Pragmatic", "r3b"),
                        }, combat: true),
                    S("r3", "Clear Horizon",
                        "Truth spills into the harbor. The Pact loses face; the magistrate flees. Their saber — or a crimson katana — is left as apology or challenge.",
                        "Claim the desert's answer",
                        new[]
                        {
                            C("end_sirocco", "Claim Sirocco's Bite", "Mercy", "done",
                                ending: "pact_sirocco", weapon: "siroccos_bite", armor: "boots_of_salt_and_sand",
                                title: "Sand-Cleared", rep: 9),
                            C("end_crimson", "Claim Crimson Vow", "Defiance", "done",
                                ending: "pact_crimson", weapon: "crimson_vow", armor: "bracelet_of_red_pact",
                                title: "Thread-Cutter", rep: 6),
                        }),
                    S("r3b", "Bought Quiet",
                        "The witness falls. The Pact honors the coin of blood. You gain a legendary edge — and a rumor that never dries.",
                        "Take the Pact's price",
                        new[]
                        {
                            C("end_sirocco_b", "Sirocco's Bite — ride out", "Pragmatic", "done",
                                ending: "pact_buy_s", weapon: "siroccos_bite", armor: "cloth_amulet_of_tide_luck",
                                title: "Red Quiet", rep: -5),
                            C("end_crimson_b", "Crimson Vow — keep the stain", "Pragmatic", "done",
                                ending: "pact_buy_c", weapon: "crimson_vow", armor: "gauntlets_of_quiet_knives",
                                title: "Pact-Touched", rep: -7),
                        }),
                    S("r3c", "Hunter Hunted",
                        "No deals. Steel in the dunes. When it ends, only one hunter still breathes — and the magistrate still owes someone. You choose which trophy sings of it.",
                        "Claim victory steel",
                        new[]
                        {
                            C("end_sirocco_c", "Sirocco's Bite", "Defiance", "done",
                                ending: "pact_duel_s", weapon: "siroccos_bite", armor: "greaves_of_the_long_road",
                                title: "Dune Duelist", rep: 5),
                            C("end_crimson_c", "Crimson Vow", "Defiance", "done",
                                ending: "pact_duel_c", weapon: "crimson_vow", armor: "cuirass_of_carry_toll",
                                title: "Red Victor", rep: 5),
                        }, combat: true),
                }
            };
        }

        #endregion

        public static string DescribePin(string arcId, string stageId)
        {
            ModernQuestArc arc;
            if (!TryGetArc(arcId, out arc))
                return string.Empty;
            ModernQuestStage stage;
            if (!TryGetStage(arc, stageId, out stage))
                return arc.Title;
            return string.IsNullOrEmpty(stage.PinText) ? stage.Title : stage.PinText;
        }
    }
}
