// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using DaggerfallConnect;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Four-act Vincent Dragon-Pact questline (Jarvis blueprint).
    /// Never auto-starts on New Game — organic discovery only via talk / missive.
    /// </summary>
    public static class VincentDragonPactQuestCatalog
    {
        public const string ArcId = "vincent_dragon_pact";
        public const string ArcTitle = "The Covenant of the Ember-Word";
        public const string RewardWeaponId = "oathblade_of_house_vincent";
        public const string RewardArmorId = "vincent_oath_mail";

        public const string StageAct1 = "vdp1";
        public const string StageAct2 = "vdp2";
        public const string StageAct2Free = "vdp2_free";
        public const string StageAct2Bargain = "vdp2_bargain";
        public const string StageAct3 = "vdp3";
        public const string StageAct4 = "vdp4";

        public static ModernQuestArc BuildArc()
        {
            return new ModernQuestArc
            {
                Id = ArcId,
                Title = ArcTitle,
                Tier = ModernQuestTier.Epic,
                Hook = ModernQuestHookKind.RareDiscovery,
                HookToast = "",
                IntroStageId = StageAct1,
                TalkRumorLine = "A gray-cloaked chronicler at the guild table keeps turning a cracked Vincent signet in the candlelight. Says the Pale Reliquary bought a shattered treaty-stone and are hunting something that still breathes in the Wrothgarian peaks.",
                TalkTopicCaption = "The Vincent chronicler",
                TalkFollowUpReply = "He never asked you to take a side. He only said Ser Corvus Vincent once sheltered an elder wyrm called Veyr-Khaaz, and the blood-word still binds the surname. If you want truth, find the first Pact-Stone where the Bay's old vaults keep their dead.",
                // Personality replies only — no accept/decline buttons (OrganicTalkDiscovery).
                TalkAcceptOption = null,
                TalkDeclineOption = null,
                TalkBuckets = new[] { OrganicTalkBucket.GuildOrScholar, OrganicTalkBucket.Tavern },
                Stages = new ModernQuestStage[]
                {
                    // Act I — Ashes of the Signet
                    S(StageAct1, "Ashes of the Signet",
                        "A shattered Vincent treaty-stone lies in an Iliac Bay ruin vault, its ember-runes still warm. Deciphering the first Pact-Stone stirs Dragonish on your tongue and wraps translucent scales about a shieldless spellsword.",
                        "Trace the shattered Vincent treaty-stone in an old Bay vault",
                        new[]
                        {
                            C("decipher_stone", "Decipher the Pact-Stone and claim Scale-Ward", "Oath", StageAct2),
                            C("copy_runes", "Copy the runes for the chronicler's ledger first", "Pragmatic", StageAct2),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 3,
                        objectiveReadyToast: "The Pact-Stone answers. Your tongue tastes ash and gold."),

                    // Act II — Tongues of the Wrothgar (physical branch)
                    S(StageAct2, "Tongues of the Wrothgar",
                        "Pale Reliquary hunters have cornered Dragonlings near a mountain camp and a hidden Vincent reliquary. Free the brood and reclaim the Oathblade, or cut a quiet bargain with their broker — the Bay will remember either choice.",
                        "Reach the Reliquary camp or find their broker in town",
                        new[]
                        {
                            C("free_brood", "Storm the camp, free the Dragonlings, take the Oathblade", "Mercy", StageAct2Free,
                                factions: FD(2, -2, -4, 4, 6)),
                            C("bargain_broker", "Find the Reliquary broker and strike a quiet bargain", "Pragmatic", StageAct2Bargain,
                                factions: FD(-1, 4, 3, -2, -3)),
                        },
                        requiredBuilding: DFLocation.BuildingTypes.Tavern,
                        requireTalkNpc: true,
                        combat: true, requiresDungeon: true, requiredFoes: 2,
                        objectiveReadyToast: "Camp smoke and guild perfume both lead to the same ledger."),

                    S(StageAct2Free, "Oathblade Reclaimed",
                        "The cages break. A Dragonling presses its brow to your palm and leaves soot-marks like a signature. Inside the Vincent reliquary rests the Oathblade of House Vincent — a one-handed duelist's longsword keyed to ember and oath.",
                        "Claim the Oathblade and press toward the Dragonguard archive",
                        new[]
                        {
                            C("take_oathblade", "Take up the Oathblade and hunt the next ledger", "Mercy", StageAct3,
                                weapon: RewardWeaponId, factions: FD(3, -1, -2, 3, 5)),
                        }),

                    S(StageAct2Bargain, "Quiet Coin, Quiet Fire",
                        "The broker never raises their voice. Coin changes hands; a hatchling's collar is loosened out of sight. They slide you a copy of a Dragonguard ledger page — and the location of a Vincent mail-chest the Reliquary has not yet cracked.",
                        "Follow the broker's ledger toward the archive",
                        new[]
                        {
                            C("take_ledger", "Take the ledger page and walk away clean", "Pragmatic", StageAct3,
                                factions: FD(-2, 3, 4, -1, -2)),
                        }),

                    // Act III — The Dragonguard's Ledger
                    S(StageAct3, "The Dragonguard's Ledger",
                        "In a guarded archive the twist waits in ink: Ser Corvus did not only shelter Veyr-Khaaz. House Vincent swore to act as Arbiter if the elder ever turned on mortals. The price of renewal is written beside a suit of sleek Chain-and-Leather Oath-Mail.",
                        "Recover the Vincent Oath-Mail from the guarded archive",
                        new[]
                        {
                            C("accept_arbiter", "Accept the Arbiter clause and don the Oath-Mail", "Oath", StageAct4,
                                armor: RewardArmorId, factions: FD(2, 0, 2, 4, 2)),
                            C("note_clause", "Copy the hidden clause but wear the mail anyway", "Pragmatic", StageAct4,
                                armor: RewardArmorId, factions: FD(1, 2, 1, 1, 1)),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 4,
                        objectiveReadyToast: "The ledger's final line names you whether you like it or not."),

                    // Act IV — Word of the Elder Wyrm
                    S(StageAct4, "Word of the Elder Wyrm",
                        "At Veyr-Khaaz's mountain sanctum the Pale Reliquary's ritual burns green. Your Dragonish is finally enough to speak. Three paths open in the stone: renew the Covenant as Arbiter, sever the oath with the Blades chronicler, or seize the Reliquary's binding crystal.",
                        "Confront the ritual in Veyr-Khaaz's sanctum",
                        new[]
                        {
                            C("end_renew", "Renew the Covenant as Arbiter and drive out the Reliquary", "Mercy", "done",
                                ending: "covenant_renewed", weapon: RewardWeaponId, title: "Arbiter of the Ember-Word",
                                rep: 10, factions: FD(6, -2, -4, 8, 10, true)),
                            C("end_sever", "Sever the Oath with the Blades chronicler and free the bloodline", "Defiance", "done",
                                ending: "oath_severed", weapon: RewardWeaponId, title: "Unbound Vincent",
                                rep: 6, factions: FD(8, 4, 6, -2, -4, true)),
                            C("end_claim", "Claim the Reliquary's Dominion and seize the binding crystal", "Defiance", "done",
                                ending: "reliquary_dominion", weapon: RewardWeaponId, title: "Ashen Pact-Thief",
                                rep: -10, factions: FD(-8, 6, 4, -8, -6, true)),
                        },
                        combat: true, requiresDungeon: true, requiredFoes: 5,
                        objectiveReadyToast: "The elder wyrm's breath fogs the chamber. Choose with your hands, not a promise."),
                }
            };
        }

        static ModernQuestChoice C(string id, string label, string tone, string next,
            string ending = null, string weapon = null, string armor = null, string title = null,
            int rep = 0, FactionRepProfile factions = default(FactionRepProfile))
        {
            return new ModernQuestChoice
            {
                Id = id,
                Label = label,
                Tone = tone,
                NextStage = next,
                EndingId = ending,
                RewardWeaponId = weapon,
                RewardArmorId = armor,
                WorldTitle = title,
                RepDelta = rep,
                FactionDeltas = factions,
            };
        }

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
