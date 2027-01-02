// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop;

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
        public string Tone; // Mercy / Defiance / Pragmatic / Press for Truth (data only; never shown in UI)
        public string NextStage;
        public string RewardWeaponId; // optional, granted when reaching this choice's ending
        public string RewardWeaponId2; // optional second blade (epic endings that already grant one)
        public string RewardArmorId;
        public string WorldTitle;
        public int RepDelta;
        public string EndingId; // if set, completes arc
        /// <summary>
        /// Non-binary faction tradeoffs. When unset, Apply falls back to <see cref="RepDelta"/> mapping.
        /// </summary>
        public FactionRepProfile FactionDeltas;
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
        /// <summary>Ask an NPC a topic and receive an answer.</summary>
        public bool RequireTalkNpc;
        /// <summary>Finish a rest (DaggerfallRestWindow.OnRestFinished).</summary>
        public bool RequireRest;
        public string SetPieceId;
        public string SetPieceSiteName;
        public string SetPieceNpcName;
        public string SetPieceNpcLine;
        public string[] SetPieceClueLines;
        public string SetPieceBossName;
        public MobileTypes SetPieceBossType;
        public MobileTypes SetPieceGuardType;
        public string SetPiecePreBossToast;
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

        // Optional organic Talk discovery script (verbatim creative writing).
        public string TalkRumorLine;
        public string TalkTopicCaption;
        public string TalkFollowUpReply;
        public string TalkAcceptOption;
        public string TalkAcceptReply;
        public string TalkDeclineOption;
        public string TalkDeclineReply;
        public OrganicTalkBucket[] TalkBuckets;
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
            // Vincent Dragon-Pact (DragonLore/) — Covenant of the Ember-Word; organic discovery only
            list.Add(VincentDragonPactQuestCatalog.BuildArc());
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

        static ModernQuestChoice C(string id, string label, string tone, string next, string ending = null, string weapon = null, string armor = null, string title = null, int rep = 0, string weapon2 = null, FactionRepProfile factions = default(FactionRepProfile))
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
            bool dungeon = false,
            bool requiresDungeon = false,
            int requiredFoes = 0,
            string objectiveReadyToast = null,
            DFLocation.BuildingTypes requiredBuilding = DFLocation.BuildingTypes.None,
            bool requireAnyHouse = false,
            bool requireNight = false,
            bool requireTalkNpc = false,
            bool requireRest = false,
            string setPieceId = null,
            string setPieceSiteName = null,
            string setPieceNpcName = null,
            string setPieceNpcLine = null,
            string[] setPieceClueLines = null,
            string setPieceBossName = null,
            MobileTypes setPieceBossType = 0,
            MobileTypes setPieceGuardType = 0,
            string setPiecePreBossToast = null)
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
                SetPieceId = setPieceId,
                SetPieceSiteName = setPieceSiteName,
                SetPieceNpcName = setPieceNpcName,
                SetPieceNpcLine = setPieceNpcLine,
                SetPieceClueLines = setPieceClueLines,
                SetPieceBossName = setPieceBossName,
                SetPieceBossType = setPieceBossType,
                SetPieceGuardType = setPieceGuardType,
                SetPiecePreBossToast = setPiecePreBossToast,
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
                HookToast = "",
                IntroStageId = "a1",
                TalkRumorLine = "Word around the taproom is a Wayrest clerk has been buying sour wine for anyone who'll listen. Keeps muttering about House Vayne and collectors arriving at dawn.",
                TalkTopicCaption = "The Wayrest clerk",
                TalkFollowUpReply = "Poor man looked like he hadn't slept in a week. Said House Vayne owes the Ash-Crowned Company more than coin, and that the men coming to collect don't settle debts with ink. If someone doesn't step in before morning, it'll get ugly.",
                TalkAcceptOption = "I'll look into House Vayne.",
                TalkAcceptReply = "Keep your hand near your hilt, then. Start by asking around town about Vayne.",
                TalkDeclineOption = "Noble debts aren't my problem.",
                TalkDeclineReply = "Smart. Folks who meddle in Wayrest ledgers rarely keep their fingers.",
                TalkBuckets = new[] { OrganicTalkBucket.Tavern, OrganicTalkBucket.CourtOrWealth },
                Stages = new ModernQuestStage[]
                {
                    S("a1", "Embers in the Cup",
                        "A clerk from Wayrest spoke in hushed tones about House Vayne. Their creditors, the Ash-Crowned Company, have sent armed men to collect by dawn. Ask around town to learn what the Company is really after before blood settles the ledger.",
                        "Ask locals about House Vayne",
                        new[]
                        {
                            C("listen", "Meet the collectors and hear their terms", "Pragmatic", "a2"),
                            C("hide", "Get the clerk out of sight first", "Mercy", "a2b"),
                        },
                        requireTalkNpc: true,
                        objectiveReadyToast: ""),
                    S("a2", "Ash at the Gate",
                        "Three sellswords in soot-dark cloaks wait near the lane. Their captain speaks plainly: Vayne's debt isn't measured in gold, and they'll pay well if you slip into the family residence tonight and open the vault from the inside.",
                        "Meet the Ash-Crowned Company captain at their Parley Bivouac outside town and inspect their requisition crates.",
                        new[]
                        {
                            C("side_company", "Open the vault for the Company", "Pragmatic", "a3_company", factions: FD(0, 4, -3, 0, 2)),
                            C("side_vayne", "Refuse them and warn House Vayne", "Defiance", "a3_vayne", factions: FD(0, -3, 4, 0, 0)),
                            C("press", "Demand to know what is inside the vault", "Press for Truth", "a3_truth", factions: FD(2, 0, 0, 2, 0)),
                        },
                        objectiveReadyToast: "Parley concluded. Open your Chronicle to choose your side.",
                        setPieceId: "qsp_parley_bivouac",
                        setPieceSiteName: "Ash-Crowned Parley Bivouac",
                        setPieceNpcName: "Captain Varek of the Ash-Crowned",
                        setPieceNpcLine: "No drawn steel under truce banners, traveler. Read our requisition manifest if you want proof that House Vayne owes more than coin.",
                        setPieceClueLines: new[] {
                            "Requisition Manifest: Lists six frontier grain shipments diverted into Vayne private vaults.",
                            "Banner Truce Writ: Stamped with Wayrest wax, authorizing seizure at dawn if Vayne defaults."
                        }),
                    S("a2b", "Cellar Shadows",
                        "You move the clerk to a quiet back room. Once the door is barred, he admits the truth: the Company never wanted coin. They are hunting a relic blade smuggled out of Wayrest, and they already know you've been asking questions.",
                        "Check a quiet house for Vayne's contact",
                        new[]
                        {
                            C("warn_vayne", "Carry the warning to House Vayne", "Mercy", "a3_vayne"),
                            C("steal_first", "Go after the relic yourself", "Pragmatic", "a3_truth"),
                        },
                        requireAnyHouse: true,
                        objectiveReadyToast: ""),
                    S("a3_company", "Soot Ledger",
                        "Inside the vault, steel flashes before a word is spoken. Once the room goes quiet, the Company captain lays bare a secret war-debt signed by the heir's own brother. The heir stands cornered beside the open strongbox, waiting to see what you do.",
                        "Fight through the vault guard (2 foes)",
                        new[]
                        {
                            C("end_company", "Take the vault blade and leave them to settle it", "Pragmatic", "done",
                                ending: "ash_company", weapon: "ashblade_of_wayrest", armor: "cuirass_of_wayrest_debt",
                                title: "Ash-Broker", rep: -5, factions: FD(-4, 8, -6, 0, 6, true)),
                            C("end_spare", "Let the heir walk and take the court blade instead", "Mercy", "done",
                                ending: "ash_spare", weapon: "court_of_venom", armor: "formal_cloak_of_venom_court",
                                title: "Quiet Arbiter", rep: 5, factions: FD(2, 6, 3, 0, -3, true)),
                        }, combat: true, requiredFoes: 2, objectiveReadyToast: ""),
                    S("a3_vayne", "House of Cinders",
                        "You hold the threshold until the collectors break. With his last breath, the captain laughs and drops a sealed deed: Vayne's own kin forged the debt to invite an occupation, and the heir knew all along. The relic was hush money.",
                        "Defeat the Company's men (2 foes)",
                        new[]
                        {
                            C("end_justice", "Expose the heir and seize the relic for the Bay", "Defiance", "done",
                                ending: "ash_justice", weapon: "ashblade_of_wayrest", armor: "buckler_of_broken_oaths",
                                title: "Debtbreaker", rep: 8, factions: FD(10, -4, -5, 4, -4, true)),
                            C("end_mercy_v", "Burn the forged deed and bury the scandal", "Mercy", "done",
                                ending: "ash_mercy", weapon: "court_of_venom", armor: "cloak_of_harbor_fog",
                                title: "Ash-Silent", rep: 2, factions: FD(-3, 3, 8, -2, 3, true)),
                        }, combat: true, requiredFoes: 2, objectiveReadyToast: ""),
                    S("a3_truth", "What Fire Remembers",
                        "Beside the steel sits a ledger listing half a dozen towns marked for quiet collection. House Vayne and the Ash-Crowned Company drew up the list together. With both sides exposed, the pages are yours to spend.",
                        "Visit a Palace or Bank with the ledger",
                        new[]
                        {
                            C("end_publish", "Hand the list to the magistrates", "Defiance", "done",
                                ending: "ash_truth", weapon: "ashblade_of_wayrest", armor: "helm_of_iliac_watch",
                                title: "Witness of Ash", rep: 10, factions: FD(6, -4, 10, 3, -8, true)),
                            C("end_sell", "Sell your silence to both houses", "Pragmatic", "done",
                                ending: "ash_sell", weapon: "court_of_venom", armor: "gauntlets_of_fair_coin",
                                title: "Two-Faced Broker", rep: -8, factions: FD(-6, 5, 4, -3, 12, true)),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Palace,
                        objectiveReadyToast: ""),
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
                HookToast = "",
                IntroStageId = "h1",
                TalkRumorLine = "Strange thing, someone left a cracked monastic seal on the chapel steps this morning. Old Pelin markings, still dark with dried blood.",
                TalkTopicCaption = "The cracked monastic seal",
                TalkFollowUpReply = "The Vigil of Saint Pelin swore to watch a barrow and never leave their post. That was generations ago, yet travellers swear armoured figures still patrol the stones after dark. The priests won't touch the seal.",
                TalkAcceptOption = "I'll see what the priests know.",
                TalkAcceptReply = "Best bring silver or steel if you go near that crypt.",
                TalkDeclineOption = "Leave old oaths to the dead.",
                TalkDeclineReply = "Wise enough. Some doors were barred for a reason.",
                TalkBuckets = new[] { OrganicTalkBucket.Temple, OrganicTalkBucket.GuildOrScholar },
                Stages = new ModernQuestStage[]
                {
                    S("h1", "Seal of Dust",
                        "The cracked seal bears the crest of the Vigil of Saint Pelin, an order that vanished guarding a sealed barrow. Visit a temple to learn what the clergy still remember before you go looking for the crypt.",
                        "Visit a Temple to ask about the Vigil",
                        new[]
                        {
                            C("enter", "Head straight for the barrow", "Defiance", "h2"),
                            C("ask", "Press the youngest acolyte for the truth", "Press for Truth", "h2b"),
                        }, dungeon: true,
                        requiredBuilding: DFLocation.BuildingTypes.Temple,
                        objectiveReadyToast: ""),
                    S("h2", "Oath in the Dark",
                        "Deep inside the barrow, an armoured knight bars the inner gate. Its voice is dry as parchment, yet clear: something hungrier sleeps beneath the crypt, and the order's vow is failing. It asks you to destroy the saint's heart before the seal breaks.",
                        "Delve into a dungeon and cut through the dead (2 foes)",
                        new[]
                        {
                            C("trust", "Hear the knight out and descend deeper", "Mercy", "h3_warden"),
                            C("strike", "Cut the knight down", "Defiance", "h3_strike"),
                        }, combat: true, dungeon: true, requiresDungeon: true, requiredFoes: 2, objectiveReadyToast: ""),
                    S("h2b", "Last Candle",
                        "Away from the elders, the acolyte confesses. The Vigil bound a living saint inside the barrow to starve something far worse. The creature the knights warn outsiders about is actually the lock holding the crypt shut.",
                        "Enter a dungeon to reach the barrow's seal",
                        new[]
                        {
                            C("keep_lock", "Leave the lock intact and end the hunt", "Mercy", "h3_warden"),
                            C("break_lock", "Break the seal and claim what lies beneath", "Pragmatic", "h3_strike"),
                        }, dungeon: true, requiresDungeon: true, objectiveReadyToast: ""),
                    S("h3_warden", "Dawn Below",
                        "Together you mend the ward stones until the hum beneath the floor goes still. Before returning to the dark, the knight lays two old blades across the altar and asks only to be remembered as a soldier, not a ghost.",
                        "Rest to let the ward settle",
                        new[]
                        {
                            C("end_vigil", "Take the knight's ceremonial blade", "Mercy", "done",
                                ending: "vigil_kept", weapon: "vigil_of_saint_pelin", armor: "amulet_of_hollow_vigil",
                                title: "Oathkeeper", rep: 6, factions: FD(4, 0, 5, 8, -4, true)),
                            C("end_barrow", "Take the heavy barrow steel", "Pragmatic", "done",
                                ending: "barrow_kept", weapon: "barrow_warden", armor: "bracer_of_barrow_dust",
                                title: "Barrow Ally", rep: 3, factions: FD(6, 0, -2, 4, 2, true)),
                        },
                        requireRest: true, objectiveReadyToast: ""),
                    S("h3_strike", "Hollow Victory",
                        "When the warden falls, the air in the crypt turns bitter and cold. Something ancient slips past the broken stones into the night. You walk out alive with the barrow's relics, though the coast will pay for what escaped.",
                        "Fight your way out of the dark (3 foes)",
                        new[]
                        {
                            C("end_ruin_v", "Claim the order's blade and bear the blame", "Defiance", "done",
                                ending: "vigil_broken", weapon: "vigil_of_saint_pelin", armor: "round_of_saint_pelin",
                                title: "Vow-Slayer", rep: -6, factions: FD(-2, 0, -6, -6, 6, true)),
                            C("end_ruin_b", "Claim the barrow blade and embrace what woke", "Pragmatic", "done",
                                ending: "barrow_broken", weapon: "barrow_warden", armor: "pauldron_left_oathbound",
                                title: "Hollow Heir", rep: -10, factions: FD(-8, 0, -8, -10, 10, true)),
                        }, combat: true, dungeon: true, requiredFoes: 3, objectiveReadyToast: ""),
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
                HookToast = "",
                IntroStageId = "p1",
                TalkRumorLine = "If someone hands you a letter sealed in pale wax, don't open it. Folks who get named in the Pale Ledger tend to vanish before the week is out.",
                TalkTopicCaption = "The Pale Ledger",
                TalkFollowUpReply = "They're debt-breakers, of a sort. They erase a debt by erasing the person who owes it, and their inquisitor, the Sovereign, never drops a trail. Word is someone in town already gave them a fresh name matching your description.",
                TalkAcceptOption = "I'd rather meet them on my own terms.",
                TalkAcceptReply = "Then watch your back on the roads. Their hunters don't announce themselves.",
                TalkDeclineOption = "Sounds like tavern gossip.",
                TalkDeclineReply = "Hope you're right. Still, check the locks tonight.",
                TalkBuckets = new[] { OrganicTalkBucket.CourtOrWealth, OrganicTalkBucket.Tavern },
                Stages = new ModernQuestStage[]
                {
                    S("p1", "Ink Without Mercy",
                        "The Pale Ledger has put a mark on your trail, and someone in town sold your route to their hunters. Clear out the thugs shadowing you before you decide whether to stand your ground or slip away.",
                        "Survive the hunters on your trail (2 foes)",
                        new[]
                        {
                            C("stand", "Hunt down whoever gave them your name", "Defiance", "p2"),
                            C("vanish", "Go quiet and trace their safehouse", "Pragmatic", "p2b"),
                        }, combat: true, requiredFoes: 2, objectiveReadyToast: ""),
                    S("p2", "Names on Pale Paper",
                        "One of the hunters carried a folded route slip naming a local tipster. Ask around town until you pin down who sold you out, then decide what to do with them.",
                        "Ask locals to track down the tipster",
                        new[]
                        {
                            C("execute", "Put an end to the tipster", "Defiance", "p3", factions: FD(-2, 0, 3, 0, 4)),
                            C("use", "Force them to lure the Sovereign out", "Pragmatic", "p3", factions: FD(0, 2, 0, 0, 3)),
                            C("forgive", "Let them go and find another angle", "Mercy", "p3b", factions: FD(4, 0, -2, 2, -2)),
                        },
                        requireTalkNpc: true,
                        objectiveReadyToast: ""),
                    S("p2b", "Cold Trail",
                        "Staying out of sight pays off. Behind a locked warehouse door you find holding cells and a ledger mapping the Sovereign's next sweep, with your own inn circled in ink. Get some rest and decide how to spring the counter.",
                        "Rest and prepare your move",
                        new[]
                        {
                            C("free", "Break the cells open and force a fight", "Mercy", "p3"),
                            C("trap", "Rig the warehouse as an ambush", "Pragmatic", "p3"),
                        },
                        requireRest: true,
                        objectiveReadyToast: ""),
                    S("p3", "Against the Ledger",
                        "The Sovereign arrives after dark with hired steel at their heels. There is no talking your way out of the Ledger once your name is written. Cut through their retinue and settle the score.",
                        "Infiltrate the Pale Sovereign Toll Fortress, sabotage their courtyard ledgers and supply crates, and defeat the Pale Sovereign in the inner keep.",
                        new[]
                        {
                            C("end_winter", "Take the frost-etched blade from the Sovereign", "Defiance", "done",
                                ending: "pale_winter", weapon: "winters_oath", armor: "kite_of_the_pale_ledger",
                                title: "Ledger-Bane", rep: 12, factions: FD(10, 4, 6, 4, -8, true)),
                            C("end_tempest", "Take the storm-forged blade as your trophy", "Pragmatic", "done",
                                ending: "pale_tempest", weapon: "tempests_reckoning", armor: "torc_of_tempest_claim",
                                title: "Storm Debtor", rep: 8, factions: FD(6, 2, 8, 2, -4, true)),
                        },
                        objectiveReadyToast: "The Pale Sovereign is down. Settle the fate of the Pale Ledger.",
                        setPieceId: "qsp_fort_syndicate_depot",
                        setPieceSiteName: "Pale Sovereign Toll Fortress",
                        setPieceClueLines: new[] {
                            "Toll Ledger Strongbox torched -- hired blades scatter without their pay tally.",
                            "Powder Crate sabotaged -- smoke blinds the upper pavilion.",
                            "Signal Cart disabled -- the inner keep is cut off from reserves!"
                        },
                        setPieceBossName: "The Pale Sovereign",
                        setPieceBossType: MobileTypes.Assassin,
                        setPieceGuardType: MobileTypes.Rogue,
                        setPiecePreBossToast: "Depot sabotaged! The Pale Sovereign inner guard is rattled (-25% Boss HP)."),
                    S("p3b", "Borrowed Dawn",
                        "Sparing the tipster buys you a quiet route under the piers. The Sovereign still tracks you down, but with fewer blades at their back and no surprise left. Finish the fight beneath the docks.",
                        "Win the final fight (2 foes)",
                        new[]
                        {
                            C("end_winter_m", "Claim the frost-etched blade", "Mercy", "done",
                                ending: "pale_winter_m", weapon: "winters_oath", armor: "helm_of_night_courier",
                                title: "Pale Defiant", rep: 10, factions: FD(8, 6, 4, 3, -6, true)),
                            C("end_tempest_m", "Claim the storm-forged blade", "Defiance", "done",
                                ending: "pale_tempest_m", weapon: "tempests_reckoning", armor: "pauldron_right_ledger",
                                title: "Unfiled", rep: 9, factions: FD(4, 4, 6, 2, 4, true)),
                        }, combat: true, requiredFoes: 2, objectiveReadyToast: ""),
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
                HookToast = "",
                IntroStageId = "s1",
                TalkRumorLine = "A mage-archivist came through here looking pale as chalk. Said their apprentice went down into a buried spire and hasn't come back up.",
                TalkTopicCaption = "The missing apprentice",
                TalkFollowUpReply = "They left half their notes at the local library. Talked about standing stones that drink sound right out of the air, and an apprentice's journal that stops mid-sentence. Nobody in the guild wants to go looking.",
                TalkAcceptOption = "I'll check the library for those notes.",
                TalkAcceptReply = "If the air goes dead quiet down there, turn around.",
                TalkDeclineOption = "Mages can clean up their own messes.",
                TalkDeclineReply = "Can't blame you. Half their expeditions end in smoke.",
                TalkBuckets = new[] { OrganicTalkBucket.GuildOrScholar, OrganicTalkBucket.Temple },
                Stages = new ModernQuestStage[]
                {
                    S("s1", "Quiet Geometry",
                        "The archivist left sketches and partial notes behind in town. Visit a library or bookseller to piece together where the buried spire lies, then decide whose trail to trust.",
                        "Visit a Library or Bookseller for the spire notes",
                        new[]
                        {
                            C("follow_notes", "Follow the apprentice's margin notes", "Press for Truth", "s2"),
                            C("trust_arch", "Follow the archivist's official map", "Pragmatic", "s2b"),
                        }, dungeon: true,
                        requiredBuilding: DFLocation.BuildingTypes.Library,
                        objectiveReadyToast: ""),
                    S("s2", "Echo Without Voice",
                        "In the buried halls you find the apprentice still breathing, though their lips move without sound and their words echo inside your skull. They claim the archivist built this vault to bottle an ancient power of silence, and they beg you to break it open.",
                        "Explore a dungeon to reach the lower vault",
                        new[]
                        {
                            C("believe_app", "Trust the apprentice and break the vault", "Defiance", "s3_open"),
                            C("believe_arch", "Refuse and drag the apprentice back", "Pragmatic", "s3_seal"),
                        }, dungeon: true, requiresDungeon: true, objectiveReadyToast: ""),
                    S("s2b", "Archivist's Gift",
                        "The archivist's map leads straight to a warm ritual circle where the apprentice sits bound in silver wire. The archivist turns calmly from the brazier: the vault needs a living voice to stay sealed, and the rite is nearly done.",
                        "Reach a dungeon chamber and fight the guards (2 foes)",
                        new[]
                        {
                            C("stop_rite", "Cut the apprentice free and seal the vault yourself", "Mercy", "s3_seal"),
                            C("finish_rite", "Let the archivist finish the binding", "Pragmatic", "s3_open"),
                        }, combat: true, dungeon: true, requiresDungeon: true, requiredFoes: 2, objectiveReadyToast: ""),
                    S("s3_seal", "Sealed Hymn",
                        "With the last ward pressed shut, normal sound rushes back into the stone corridor. The archivist's work lies broken on the floor, leaving two old relics resting beside the cold brazier.",
                        "Rest and let the ringing in your ears fade",
                        new[]
                        {
                            C("end_vesper", "Take the violet-edged blade", "Mercy", "done",
                                ending: "spire_vesper", weapon: "vespers_edge", armor: "ring_of_vesper_ink",
                                title: "Spire-Warden", rep: 7, factions: FD(4, 0, 4, 10, -4, true)),
                            C("end_oath_s", "Take the dark heavy blade", "Defiance", "done",
                                ending: "spire_oath", weapon: "oathbreaker", armor: "mark_of_silent_spire",
                                title: "Silence-Sworn", rep: 4, factions: FD(6, 0, 0, 6, 0, true)),
                        },
                        requireRest: true, objectiveReadyToast: ""),
                    S("s3_open", "The Throat Opens",
                        "Sound dies across the stone passages in a single breathless wave. Something slips free into the dark while the vault's wards shatter around you. Fight clear of the ruins and claim what was left behind.",
                        "Fight clear of the collapsing wards (2 foes)",
                        new[]
                        {
                            C("end_vesper_o", "Take the violet-edged blade", "Pragmatic", "done",
                                ending: "spire_open_v", weapon: "vespers_edge", armor: "amulet_of_ash_crowned",
                                title: "Last Echo", rep: -4, factions: FD(3, 3, -4, -8, 6, true)),
                            C("end_oath_o", "Take the dark heavy blade", "Defiance", "done",
                                ending: "spire_open_o", weapon: "oathbreaker", armor: "ring_of_crimson_pact",
                                title: "Throat-Opener", rep: -12, factions: FD(-6, 0, -6, -12, 10, true)),
                        }, combat: true, requiredFoes: 2, objectiveReadyToast: ""),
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
                HookToast = "",
                IntroStageId = "r1",
                TalkRumorLine = "Heard a coastal magistrate bought himself another year of life by trading names to the Red Pact. Desert killers don't forget a contract.",
                TalkTopicCaption = "The Red Pact",
                TalkFollowUpReply = "They tie a strip of red thread to a mark's belongings before they strike. Word is the judge handed over a fresh list of troublesome outsiders, and a hunter from the dunes was seen asking around the gates this morning.",
                TalkAcceptOption = "I'll keep my eyes open for this hunter.",
                TalkAcceptReply = "Don't wait for the second arrow. Their scouts work in pairs.",
                TalkDeclineOption = "Desert politics don't concern me.",
                TalkDeclineReply = "Just hope your name wasn't on that magistrate's parchment.",
                TalkBuckets = new[] { OrganicTalkBucket.CourtOrWealth, OrganicTalkBucket.Tavern, OrganicTalkBucket.GuildOrScholar },
                Stages = new ModernQuestStage[]
                {
                    S("r1", "Thread on the Blade",
                        "A corrupt coastal magistrate sold your name to the Red Pact to buy himself more time. Their hunters are already in the region. Deal with their scouts before deciding whether to confront the hunter head-on or trace them back to camp.",
                        "Defeat the Pact's scouts (2 foes)",
                        new[]
                        {
                            C("fight_h", "Force a meeting with the hunter", "Defiance", "r2"),
                            C("track_h", "Follow their trail back to camp", "Press for Truth", "r2b"),
                        }, combat: true, requiredFoes: 2, objectiveReadyToast: ""),
                    S("r2", "Sand and Sentence",
                        "Wounded and cornered, the hunter makes an offer: expose the magistrate at court and the Pact will cancel your contract, provided you also silence a witness who can link the Pact to the palace.",
                        "Visit a Palace or Bank to check the magistrate's records",
                        new[]
                        {
                            C("expose", "Expose the magistrate and protect the witness", "Mercy", "r3", factions: FD(4, 0, -4, 0, -3)),
                            C("kill_w", "Silence the witness to buy peace", "Pragmatic", "r3b", factions: FD(-5, 0, 4, 0, 5)),
                            C("refuse", "Refuse the deal and finish the hunter", "Defiance", "r3c", factions: FD(2, 0, 0, 2, 0)),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Palace,
                        objectiveReadyToast: ""),
                    S("r2b", "Camp of Red Thread",
                        "Outside town, the Pact's coastal camp sits stocked with the magistrate's own silver chests. The hunter steps out of the brush with a tight smile: you walked straight into the trap, and now steel decides who leaves.",
                        "Meet the Red Pact hunter at their Coastal River-Cove and inspect the magistrate silver manifest.",
                        new[]
                        {
                            C("burn_camp", "Burn the camp and free the marked prisoners", "Defiance", "r3"),
                            C("deal_camp", "Strike a deal: the magistrate falls, you walk", "Pragmatic", "r3b"),
                        },
                        objectiveReadyToast: "Cove ledger inspected. Decide how to settle the Red Pact.",
                        setPieceId: "qsp_smuggler_rendezvous",
                        setPieceSiteName: "Pact Coastal River-Cove",
                        setPieceNpcName: "Red Pact Hunter Zafir",
                        setPieceNpcLine: "Look around the cove -- the magistrate own silver chests sit right under our arches. Check the shipping manifest, then decide if we settle this with ink or steel.",
                        setPieceClueLines: new[] {
                            "Shipping Manifest: Lists harbor bribes paid directly from the magistrate court treasury.",
                            "Marked Silver Strongbox: Stamped with the coastal magistrate seal and tied with red thread."
                        }),
                    S("r3", "Clear Horizon",
                        "Once the magistrate's ledgers hit the harbor, the judge flees before sundown and the Pact pulls its blades back to the dunes. A fine desert weapon lies wrapped in red cloth outside your door, half apology and half warning.",
                        "Rest and let the harbor settle",
                        new[]
                        {
                            C("end_sirocco", "Claim the curved desert saber", "Mercy", "done",
                                ending: "pact_sirocco", weapon: "siroccos_bite", armor: "boots_of_salt_and_sand",
                                title: "Sand-Cleared", rep: 9, factions: FD(10, 2, -6, 4, -8, true)),
                            C("end_crimson", "Claim the crimson-wrapped katana", "Defiance", "done",
                                ending: "pact_crimson", weapon: "crimson_vow", armor: "bracelet_of_red_pact",
                                title: "Thread-Cutter", rep: 6, factions: FD(8, 0, -4, 2, -6, true)),
                        },
                        requireRest: true, objectiveReadyToast: ""),
                    S("r3b", "Bought Quiet",
                        "The witness is gone, and the Pact keeps its word. Your name is struck from their parchment, and a wrapped weapon waits at the crossroads as payment for a job nobody will speak of aloud.",
                        "Rest after closing the contract",
                        new[]
                        {
                            C("end_sirocco_b", "Take the curved saber and ride on", "Pragmatic", "done",
                                ending: "pact_buy_s", weapon: "siroccos_bite", armor: "cloth_amulet_of_tide_luck",
                                title: "Red Quiet", rep: -5, factions: FD(-6, 3, 6, -2, 10, true)),
                            C("end_crimson_b", "Take the crimson katana and own the bargain", "Pragmatic", "done",
                                ending: "pact_buy_c", weapon: "crimson_vow", armor: "gauntlets_of_quiet_knives",
                                title: "Pact-Touched", rep: -7, factions: FD(-8, 2, 4, -3, 12, true)),
                        },
                        requireRest: true, objectiveReadyToast: ""),
                    S("r3c", "Hunter Hunted",
                        "No bargains and no middlemen. When the dust settles after the final clash, the Pact's best hunter is down and the magistrate's debt is dead with them. Take your pick from what they carried.",
                        "Finish the hunter's last guards (3 foes)",
                        new[]
                        {
                            C("end_sirocco_c", "Take the curved desert saber", "Defiance", "done",
                                ending: "pact_duel_s", weapon: "siroccos_bite", armor: "greaves_of_the_long_road",
                                title: "Dune Duelist", rep: 5, factions: FD(4, 2, 2, 3, -2, true)),
                            C("end_crimson_c", "Take the crimson katana", "Defiance", "done",
                                ending: "pact_duel_c", weapon: "crimson_vow", armor: "cuirass_of_carry_toll",
                                title: "Red Victor", rep: 5, factions: FD(4, 2, 2, 3, -2, true)),
                        }, combat: true, requiredFoes: 3, objectiveReadyToast: ""),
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
