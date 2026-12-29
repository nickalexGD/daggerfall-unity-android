// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Authored prop / clue / captive / toast copy for creative contract archetypes.
    /// Creative strings are FINAL - do not rewrite. Keep ASCII for the DFU pixel font.
    /// </summary>
    public static class ContractArchetypeContent
    {
        public const int ModelTreasureChest = 41812;
        public const int ModelWoodenCrate = 41827;
        public const int ModelSupplyCrateStack = 41834;
        public const int ModelStandingStone = 41723;
        public const int ModelHexRitualShrine = 41220;
        public const int ModelStoneShrineAltar = 41222;
        public const int ModelHeavyWagon = 41239;
        public const int ModelClimbableStairs = 21027;

        public const int SpecialistQuietBonusGold = 60;

        public enum PropKind
        {
            Note = 0,
            MeshActivate = 1,
            Ward = 2,
            SurveyMarker = 3,
            Captive = 4,
            Debtor = 5,
            ContestedObject = 6,
            LockedTarget = 7,
            DropCrate = 8,
            RelicBundle = 9,
            FireMarker = 10,
        }

        public struct PropDef
        {
            public int Index;
            public PropKind Kind;
            public int ModelId;
            public float Scale;
            public string Text;
            public string Name;
            /// <summary>0=floor, 1=near fire, 2=near wagon/crate, 3=stairs landing, 4=entrance, 5=offset cover.</summary>
            public int PlaceHint;
        }

        public struct DeductionContent
        {
            public PropDef[] Clues;
            public string Summary;
            public string ToastProgress;   // "Clue inspected (n/3)"
            public string ToastComplete;   // "All clues read. Return to {town} to turn in."
        }

        public struct StakeoutContent
        {
            public string NamedTarget;
            public int EscortCount;
            public string WaitPrompt;
            public string WaitButton;
            public string DaySuffix;
            public string NightSuffix;
            public string ToastComplete;
            public string SeizeText;
            public int SeizeModelId;
            public bool HasSeizeAlternate;
        }

        public struct RescueContent
        {
            public string CaptiveName;
            public string ThankYou;
            public string ToastComplete;
            public int AnchorModelId;
            /// <summary>Billboard texture archive for civilian flat.</summary>
            public int BillboardArchive;
            public int BillboardRecord;
        }

        public struct WardContent
        {
            public int ModelId;
            public string ToastProgress;
            public string ToastComplete;
            public bool ColdBlueGlow;
        }

        public struct SurveyContent
        {
            public PropDef[] Markers;
            public string ToastProgress;
            public string ToastComplete;
            public bool RequireStairsLanding;
        }

        public struct DebtContent
        {
            public string DebtorName;
            public string SpokenLine;
            public string OptionA;
            public string OptionB;
            public string DeadIsStandardNote;
            public int ObjectModelId;
            public bool ObjectIsSword;
        }

        public struct SpecialistContent
        {
            public string ToastQuiet;
            public string ToastForce;
            public int TargetModelId;
            public bool LockedChest;
            public bool WaxSealTint;
        }

        public struct ResolutionCopy
        {
            public string TurnInPrompt;
            public string StandardLabel;
            public string AlternateLabel;
            public string ConfirmationStandard;
            public string ConfirmationAlternate;
            public string BoardStakesLine;
        }

        static readonly Dictionary<string, DeductionContent> Deductions = BuildDeductions();
        static readonly Dictionary<string, StakeoutContent> Stakeouts = BuildStakeouts();
        static readonly Dictionary<string, RescueContent> Rescues = BuildRescues();
        static readonly Dictionary<string, WardContent> Wards = BuildWards();
        static readonly Dictionary<string, SurveyContent> Surveys = BuildSurveys();
        static readonly Dictionary<string, DebtContent> Debts = BuildDebts();
        static readonly Dictionary<string, SpecialistContent> Specialists = BuildSpecialists();
        static readonly Dictionary<string, ResolutionCopy> Resolutions = BuildResolutions();

        public static bool TryGetDeduction(string templateId, out DeductionContent content)
        {
            return Deductions.TryGetValue(templateId ?? string.Empty, out content);
        }

        public static bool TryGetStakeout(string templateId, out StakeoutContent content)
        {
            return Stakeouts.TryGetValue(templateId ?? string.Empty, out content);
        }

        public static bool TryGetRescue(string templateId, out RescueContent content)
        {
            return Rescues.TryGetValue(templateId ?? string.Empty, out content);
        }

        public static bool TryGetWard(string templateId, out WardContent content)
        {
            return Wards.TryGetValue(templateId ?? string.Empty, out content);
        }

        public static bool TryGetSurvey(string templateId, out SurveyContent content)
        {
            return Surveys.TryGetValue(templateId ?? string.Empty, out content);
        }

        public static bool TryGetDebt(string templateId, out DebtContent content)
        {
            return Debts.TryGetValue(templateId ?? string.Empty, out content);
        }

        public static bool TryGetSpecialist(string templateId, out SpecialistContent content)
        {
            return Specialists.TryGetValue(templateId ?? string.Empty, out content);
        }

        public static bool TryGetResolution(string templateId, out ResolutionCopy content)
        {
            return Resolutions.TryGetValue(templateId ?? string.Empty, out content);
        }

        public static string SubstituteTown(string text, string town)
        {
            if (string.IsNullOrEmpty(text))
                return text;
            string t = string.IsNullOrEmpty(town) ? "the Bay" : town;
            return text.Replace("{town}", t);
        }

        public static string FormatProgressToast(string pattern, int n, int total)
        {
            if (string.IsNullOrEmpty(pattern))
                return string.Empty;
            return pattern.Replace("(n/3)", "(" + n + "/" + total + ")")
                .Replace("{n}", n.ToString())
                .Replace("{total}", total.ToString());
        }

        static Dictionary<string, DeductionContent> BuildDeductions()
        {
            var map = new Dictionary<string, DeductionContent>();
            map["ded_ink_ledger"] = new DeductionContent
            {
                ToastProgress = "Clue inspected (n/3)",
                ToastComplete = "All clues read. Return to {town} to turn in.",
                Summary = "The clerk had no key. Someone from the manor road did. Lord Harwick's steward took the ledger and left the clerk to hang for it.",
                Clues = new[]
                {
                    new PropDef
                    {
                        Index = 0, Kind = PropKind.Note, ModelId = 0, PlaceHint = 0,
                        Text = "...paid in full, says the factor. But the seal is pressed too deep, the way Lord Harwick's steward presses his."
                    },
                    new PropDef
                    {
                        Index = 1, Kind = PropKind.MeshActivate, ModelId = ModelWoodenCrate, PlaceHint = 5,
                        Text = "A silk ribbon in noble blue, snagged on a nail. The mud on the floor is red hill clay - the kind from the manor road, not the docks."
                    },
                    new PropDef
                    {
                        Index = 2, Kind = PropKind.MeshActivate, ModelId = ModelTreasureChest, PlaceHint = 5,
                        Text = "The lock was not picked. It was opened with a key, then smashed afterward to look like a break-in."
                    },
                }
            };
            map["ded_cold_campfire"] = new DeductionContent
            {
                ToastProgress = "Clue inspected (n/3)",
                ToastComplete = "All clues read. Return to {town} to turn in.",
                Summary = "The farmhand saw a toll collector and a merchant splitting smuggled spice. The off-duty guards made sure he told no one.",
                Clues = new[]
                {
                    new PropDef
                    {
                        Index = 0, Kind = PropKind.FireMarker, ModelId = 0, PlaceHint = 1,
                        Text = "Four cups, but only three bedrolls. Someone drank here who did not sleep here."
                    },
                    new PropDef
                    {
                        Index = 1, Kind = PropKind.Note, ModelId = ModelWoodenCrate, PlaceHint = 2,
                        Text = "\"Road toll, paid by the wagon of Master Ollen, spice merchant.\" Dated the night the farmhand died."
                    },
                    new PropDef
                    {
                        Index = 2, Kind = PropKind.MeshActivate, ModelId = ModelHeavyWagon, PlaceHint = 2,
                        Text = "Not a wolf's work. The cudgel is banded in iron, the kind town guards carry when they are off duty."
                    },
                }
            };
            return map;
        }

        static Dictionary<string, StakeoutContent> BuildStakeouts()
        {
            var map = new Dictionary<string, StakeoutContent>();
            map["night_moon_drop"] = new StakeoutContent
            {
                NamedTarget = "Sallow Venn, the Buyer",
                EscortCount = 3,
                WaitPrompt = "The camp is quiet. The drop comes between 8 PM and 5 AM.",
                WaitButton = "Wait until nightfall",
                DaySuffix = "The drop only happens at night (8 PM - 5 AM).",
                NightSuffix = "The drop is underway.",
                ToastComplete = "The buyer is down. Return to {town} to turn in.",
                SeizeText = "Seized goods: bolts of moon-dyed silk, stamped with a merchant's mark that has been filed off.",
                SeizeModelId = ModelWoodenCrate,
                HasSeizeAlternate = true,
            };
            map["night_shrine_vigil"] = new StakeoutContent
            {
                NamedTarget = "Brother Halmund, the Relic Broker",
                EscortCount = 2,
                WaitPrompt = "The house is dark and still. The handoff comes between 8 PM and 5 AM.",
                WaitButton = "Wait until nightfall",
                DaySuffix = "The drop only happens at night (8 PM - 5 AM).",
                NightSuffix = "The handoff is underway.",
                ToastComplete = "The relic broker is down. Return to {town} to turn in.",
                SeizeText = "Temple relics wrapped in oilcloth - a silver censer, two votive cups, and a saint's finger bone in a glass case.",
                SeizeModelId = ModelWoodenCrate,
                HasSeizeAlternate = true,
            };
            return map;
        }

        static Dictionary<string, RescueContent> BuildRescues()
        {
            var map = new Dictionary<string, RescueContent>();
            map["rescue_salt_merchant"] = new RescueContent
            {
                CaptiveName = "Marra, salt merchant",
                ThankYou = "You came for me? Bless you. I thought I'd be counting salt grains in the dark forever. Get me back to {town} and the Guild will hear of this.",
                ToastComplete = "Marra is free. Return to {town} to turn in.",
                AnchorModelId = ModelSupplyCrateStack,
                BillboardArchive = 184,
                BillboardRecord = 0,
            };
            map["rescue_temple_scholar"] = new RescueContent
            {
                CaptiveName = "Scholar Edric",
                ThankYou = "The hymns... they kept me singing them so I wouldn't lose count of the days. Thank you, friend. The temple will want to hear what I learned down here.",
                ToastComplete = "Scholar Edric is free. Return to {town} to turn in.",
                AnchorModelId = ModelWoodenCrate,
                BillboardArchive = 182,
                BillboardRecord = 1,
            };
            return map;
        }

        static Dictionary<string, WardContent> BuildWards()
        {
            var map = new Dictionary<string, WardContent>();
            map["ward_six_monoliths"] = new WardContent
            {
                ModelId = ModelStandingStone,
                ToastProgress = "Ward broken (n/3)",
                ToastComplete = "The shrine is cleansed. Return to {town} to turn in.",
                ColdBlueGlow = false,
            };
            map["ward_drowned_altar"] = new WardContent
            {
                ModelId = ModelStoneShrineAltar,
                ToastProgress = "Altar silenced (n/3)",
                ToastComplete = "The altars are silent. Return to {town} to turn in.",
                ColdBlueGlow = true,
            };
            return map;
        }

        static Dictionary<string, SurveyContent> BuildSurveys()
        {
            var map = new Dictionary<string, SurveyContent>();
            map["survey_hillside_redoubt"] = new SurveyContent
            {
                ToastProgress = "Survey point marked (n/3)",
                ToastComplete = "Survey complete. Return to {town} to turn in.",
                RequireStairsLanding = true,
                Markers = new[]
                {
                    new PropDef { Index = 0, Kind = PropKind.SurveyMarker, ModelId = ModelStandingStone, Scale = 0.6f, PlaceHint = 4 },
                    new PropDef { Index = 1, Kind = PropKind.SurveyMarker, ModelId = ModelWoodenCrate, Scale = 1f, PlaceHint = 1 },
                    new PropDef { Index = 2, Kind = PropKind.SurveyMarker, ModelId = ModelStandingStone, Scale = 0.6f, PlaceHint = 3 },
                }
            };
            map["survey_sunken_halls"] = new SurveyContent
            {
                ToastProgress = "Hall charted (n/3)",
                ToastComplete = "Survey complete. Return to {town} to turn in.",
                RequireStairsLanding = false,
                Markers = new[]
                {
                    new PropDef { Index = 0, Kind = PropKind.SurveyMarker, ModelId = ModelStandingStone, Scale = 0.6f, PlaceHint = 0 },
                    new PropDef { Index = 1, Kind = PropKind.SurveyMarker, ModelId = ModelStandingStone, Scale = 0.6f, PlaceHint = 5 },
                    new PropDef { Index = 2, Kind = PropKind.SurveyMarker, ModelId = ModelStandingStone, Scale = 0.6f, PlaceHint = 5 },
                }
            };
            return map;
        }

        static Dictionary<string, DebtContent> BuildDebts()
        {
            var map = new Dictionary<string, DebtContent>();
            map["debt_widow_ledger"] = new DebtContent
            {
                DebtorName = "Hesta, the widow",
                SpokenLine = "Please. The flood took my husband and half the house. If they take the ledger, they take what's left of us.",
                OptionA = "The debt is owed. I'll take the ledger.",
                OptionB = "Keep your ledger. I'll write the debt off myself.",
                DeadIsStandardNote = string.Empty,
                ObjectModelId = ModelWoodenCrate,
                ObjectIsSword = false,
            };
            map["debt_heirloom_claim"] = new DebtContent
            {
                DebtorName = "Old Corporal Dain",
                SpokenLine = "We paid good coin for that blade when the lord's son gambled it away. Now they want it back for nothing.",
                OptionA = "It belongs to the house. I'm taking it back.",
                OptionB = "You paid for it. Keep your sword - I'll tell them it was lost.",
                DeadIsStandardNote = string.Empty,
                ObjectModelId = ModelTreasureChest,
                ObjectIsSword = true,
            };
            return map;
        }

        static Dictionary<string, SpecialistContent> BuildSpecialists()
        {
            var map = new Dictionary<string, SpecialistContent>();
            map["spec_heirloom_quiet"] = new SpecialistContent
            {
                ToastQuiet = "Ring recovered quietly. Return to {town} to turn in.",
                ToastForce = "Ring recovered. Return to {town} to turn in.",
                TargetModelId = ModelTreasureChest,
                LockedChest = true,
                WaxSealTint = false,
            };
            map["spec_sealed_crate"] = new SpecialistContent
            {
                ToastQuiet = "Crate recovered quietly. Return to {town} to turn in.",
                ToastForce = "Crate recovered. Return to {town} to turn in.",
                TargetModelId = ModelWoodenCrate,
                LockedChest = false,
                WaxSealTint = true,
            };
            return map;
        }

        static Dictionary<string, ResolutionCopy> BuildResolutions()
        {
            var map = new Dictionary<string, ResolutionCopy>();
            map["ded_ink_ledger"] = new ResolutionCopy
            {
                TurnInPrompt = "Who do you hand the evidence to?",
                StandardLabel = "Give it to the Merchants' Guild",
                AlternateLabel = "Give it to Lord Harwick's court",
                ConfirmationStandard = "The Guild clears the clerk. +{gold} gold",
                ConfirmationAlternate = "The court pays for your discretion. +{gold} gold",
                BoardStakesLine = "Standing: Choice (+Merchants / +Nobility)",
            };
            map["ded_cold_campfire"] = new ResolutionCopy
            {
                TurnInPrompt = "Who do you hand the evidence to?",
                StandardLabel = "Give it to the farmhand's family",
                AlternateLabel = "Sell it quietly to Master Ollen",
                ConfirmationStandard = "The family knows the truth now. +{gold} gold",
                ConfirmationAlternate = "Master Ollen pays well for silence. +{gold} gold",
                BoardStakesLine = "Standing: Choice (+Commonfolk / +Merchants, +Underworld)",
            };
            map["night_moon_drop"] = new ResolutionCopy
            {
                TurnInPrompt = "What do you do with the seized silk?",
                StandardLabel = "Return the silk to the Merchants' Guild",
                AlternateLabel = "Sell the silk to an Underworld fence",
                ConfirmationStandard = "The Guild thanks you. +{gold} gold",
                ConfirmationAlternate = "The fence pays in quiet coin. +{gold} gold",
                BoardStakesLine = "Standing: +Merchants, -Underworld | Alt: +Underworld, -Merchants",
            };
            map["night_shrine_vigil"] = new ResolutionCopy
            {
                TurnInPrompt = "The broker's buyer left a purse and a note offering more for the relics.",
                StandardLabel = "Return the relics to the temple",
                AlternateLabel = "Deliver the relics to the buyer",
                ConfirmationStandard = "The temple restores its relics. +{gold} gold",
                ConfirmationAlternate = "The buyer pays without a word. +{gold} gold",
                BoardStakesLine = "Standing: +Scholars & Temples, +Commonfolk, -Underworld | Alt: +Underworld, -Scholars & Temples",
            };
            map["rescue_salt_merchant"] = new ResolutionCopy
            {
                ConfirmationStandard = "Marra is safe. +{gold} gold",
                BoardStakesLine = "Standing: +Merchants, +Commonfolk, -Underworld",
            };
            map["rescue_temple_scholar"] = new ResolutionCopy
            {
                ConfirmationStandard = "Scholar Edric returns to the temple. +{gold} gold",
                BoardStakesLine = "Standing: +Scholars & Temples, -Underworld",
            };
            map["ward_six_monoliths"] = new ResolutionCopy
            {
                ConfirmationStandard = "The spring runs clear again. +{gold} gold",
                BoardStakesLine = "Standing: +Scholars & Temples, +Commonfolk, -Underworld",
            };
            map["ward_drowned_altar"] = new ResolutionCopy
            {
                ConfirmationStandard = "The fishers sleep easy. +{gold} gold",
                BoardStakesLine = "Standing: +Commonfolk, +Scholars & Temples, +Merchants",
            };
            map["survey_hillside_redoubt"] = new ResolutionCopy
            {
                ConfirmationStandard = "The Society files your survey. +{gold} gold",
                BoardStakesLine = "Standing: +Scholars & Temples, +Merchants",
            };
            map["survey_sunken_halls"] = new ResolutionCopy
            {
                ConfirmationStandard = "The council receives your chart. +{gold} gold",
                BoardStakesLine = "Standing: +Nobility, +Scholars & Temples",
            };
            map["debt_widow_ledger"] = new ResolutionCopy
            {
                ConfirmationStandard = "The moneylender takes the ledger. +{gold} gold",
                ConfirmationAlternate = "The debt is struck from the books. +{gold} gold",
                BoardStakesLine = "Standing: Choice (+Merchants / +Commonfolk)",
                StandardLabel = "Enforce the claim",
                AlternateLabel = "Side with the widow",
            };
            map["debt_heirloom_claim"] = new ResolutionCopy
            {
                ConfirmationStandard = "The house reclaims its sword. +{gold} gold",
                ConfirmationAlternate = "The deserters keep their blade. +{gold} gold",
                BoardStakesLine = "Standing: Choice (+Nobility / +Commonfolk)",
                StandardLabel = "Enforce the claim",
                AlternateLabel = "Side with the deserters",
            };
            map["spec_heirloom_quiet"] = new ResolutionCopy
            {
                ConfirmationStandard = "The ring is returned. +{gold} gold",
                ConfirmationAlternate = "Clean work. +{gold} gold (includes quiet bonus)",
                BoardStakesLine = "Standing: Quiet +Nobility, +Underworld, +Merchants | Force +Nobility, -Underworld",
            };
            map["spec_sealed_crate"] = new ResolutionCopy
            {
                ConfirmationStandard = "The crate is back with the Guild. +{gold} gold",
                ConfirmationAlternate = "Not a sound made. +{gold} gold (includes quiet bonus)",
                BoardStakesLine = "Standing: Quiet +Merchants, +Underworld | Force +Merchants, -Underworld",
            };
            return map;
        }

        /// <summary>Cultist shrine layout ids for WardCleansing camp lock.</summary>
        public static readonly string[] CultistShrineLayoutIds =
        {
            "cultist_shrine_01", "cultist_shrine_02", "cultist_shrine_03", "cultist_shrine_04"
        };

        /// <summary>Layouts containing climbable stairs 21027 for RuinSurvey camp lock.</summary>
        public static readonly string[] StairsLayoutIds =
        {
            "ruin_outpost_01", "ruin_outpost_02", "ruin_outpost_03", "ruin_outpost_04",
            "hillside_fort_01", "hillside_fort_02", "hillside_fort_03", "hillside_fort_04",
            "timber_bandit_01", "timber_bandit_03", "cultist_shrine_03",
            "twostory_tollhouse_01", "twostory_signal_keep_02", "twostory_cloister_03",
            "twostory_sawyard_04", "twostory_river_gate_05", "twostory_redoubt_06",
            "twostory_coaching_yard_07", "twostory_barrow_terrace_08"
        };
    }
}
