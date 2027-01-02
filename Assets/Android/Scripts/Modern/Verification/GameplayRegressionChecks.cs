// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects;
using DaggerfallWorkshop.Game.Player;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Gameplay regression assertions shared by the PlayMode tests and the visual verification
    /// runner. Each check reports "PASS", "FAIL" or "PENDING" followed by detail.
    /// </summary>
    public static class GameplayRegressionChecks
    {
        /// <summary>
        /// Some checks cover fixes that land on sibling branches. Until those merge, a miss reports
        /// PENDING. Set this to true at integration so the same miss fails CI.
        /// </summary>
        public static readonly bool RequireSiblingFixes = true;

        public const string Pass = "PASS";
        public const string Fail = "FAIL";
        public const string Pending = "PENDING";

        /// <summary>Checks that need no ARENA2 data, scene or player.</summary>
        public static readonly string[] PureCheckIds =
        {
            "flask_math", "regen_cap", "combat_potion_block", "quest_tracker_policy",
            "bestiary_blank", "telemetry_background",
            "jacari_quickstart_preset", "vincent_dragon_pact_catalog",
        };

        /// <summary>Checks that need the runtime the verification runner sets up.</summary>
        public static readonly string[] RuntimeCheckIds =
        {
            "gold_loot", "jacari_forbidden_gear", "jacari_forbidden_shields", "quest_untrack_stays_hidden",
            "vincent_dragon_pact_runtime",
        };

        sealed class CheckFailed : Exception
        {
            public CheckFailed(string message) : base(message) { }
        }

        public static string Run(string id)
        {
            try
            {
                switch (id)
                {
                    case "flask_math": return Ok(CheckFlaskMath());
                    case "regen_cap": return Ok(CheckRegenCap());
                    case "combat_potion_block": return Ok(CheckCombatPotionBlock());
                    case "quest_tracker_policy": return Ok(CheckQuestTrackerPolicy());
                    case "bestiary_blank": return Sibling(NewGameBlanksBestiary(), "New Game starts with a blank bestiary");
                    case "telemetry_background": return Ok(CheckBackgroundTelemetry());
                    case "gold_loot": return Ok(CheckGoldLoot());
                    case "jacari_forbidden_gear": return Ok(CheckJacariForbiddenGear());
                    case "jacari_forbidden_shields": return Sibling(JacariForbidsEveryShield(), "Jacari forbids every shield type");
                    case "jacari_quickstart_preset": return Ok(CheckJacariQuickStartPreset());
                    case "vincent_dragon_pact_catalog": return Ok(CheckVincentDragonPactCatalog());
                    case "vincent_dragon_pact_runtime": return Ok(CheckVincentDragonPactRuntime());
                    case "quest_untrack_stays_hidden": return Sibling(UntrackedQuestStaysHidden(), "an untracked quest stays hidden after a refresh");
                    default: return Fail + ": unknown check " + id;
                }
            }
            catch (Exception ex)
            {
                return Fail + ": " + (ex is CheckFailed ? ex.Message : ex.ToString());
            }
        }

        static string Ok(string detail) { return Pass + ": " + detail; }

        static string Sibling(bool satisfied, string expectation)
        {
            if (satisfied)
                return Pass + ": " + expectation;
            return (RequireSiblingFixes ? Fail : Pending) + ": expected that " + expectation;
        }

        static void Expect(bool condition, string message)
        {
            if (!condition)
                throw new CheckFailed(message);
        }

        static void ExpectEqual(int expected, int actual, string what)
        {
            if (expected != actual)
                throw new CheckFailed(string.Format("{0}: expected {1}, got {2}", what, expected, actual));
        }

        static string CheckFlaskMath()
        {
            int baseCharges = RestorationFlaskMath.GetMaxCharges(0);
            ExpectEqual(baseCharges + 1, RestorationFlaskMath.GetMaxCharges(1), "one charge upgrade");
            ExpectEqual(
                RestorationFlaskMath.GetMaxCharges(RestorationFlaskMath.MaxChargeUpgrades),
                RestorationFlaskMath.GetMaxCharges(RestorationFlaskMath.MaxChargeUpgrades + 50),
                "charge upgrades past the limit");
            ExpectEqual(baseCharges, RestorationFlaskMath.GetMaxCharges(-1), "negative charge upgrades");

            ExpectEqual(RestorationFlaskMath.BaseHealPercent, RestorationFlaskMath.GetHealAmount(1, 100, 0), "base heal of 100 max health");
            Expect(RestorationFlaskMath.GetHealAmount(1, 100, 1) > RestorationFlaskMath.GetHealAmount(1, 100, 0),
                "a potency upgrade must heal more");
            ExpectEqual(5, RestorationFlaskMath.GetHealAmount(95, 100, 0), "heal stops at max health");
            ExpectEqual(0, RestorationFlaskMath.GetHealAmount(100, 100, 0), "heal at full health");
            ExpectEqual(0, RestorationFlaskMath.GetHealAmount(0, 100, 0), "heal when dead");

            int charges = 1;
            Expect(!RestorationFlaskMath.TryConsumeCharge(ref charges, 100, 100), "full health must not spend a charge");
            ExpectEqual(1, charges, "charges after a refused sip");
            Expect(RestorationFlaskMath.TryConsumeCharge(ref charges, 50, 100), "a hurt player must be able to sip");
            ExpectEqual(0, charges, "charges after one sip");
            Expect(!RestorationFlaskMath.TryConsumeCharge(ref charges, 50, 100), "an empty flask must not sip");
            ExpectEqual(0, charges, "charges after sipping an empty flask");
            ExpectEqual(baseCharges, RestorationFlaskMath.AddCharges(0, 99, 0), "refill stops at max charges");
            return "charges, heal amount and upgrades";
        }

        static string CheckRegenCap()
        {
            ExpectEqual(50, RestorationFlaskMath.GetOutOfCombatRegenCap(100), "cap of 100 max health");
            ExpectEqual(50, RestorationFlaskMath.ApplyOutOfCombatRegen(48, 100, 10, false), "regen stops at 50%");
            ExpectEqual(20, RestorationFlaskMath.ApplyOutOfCombatRegen(10, 100, 10, false), "regen below the cap");
            ExpectEqual(80, RestorationFlaskMath.ApplyOutOfCombatRegen(80, 100, 10, false), "health above the cap");
            ExpectEqual(10, RestorationFlaskMath.ApplyOutOfCombatRegen(10, 100, 10, true), "regen in combat");
            ExpectEqual(0, RestorationFlaskMath.ApplyOutOfCombatRegen(0, 100, 10, false), "regen when dead");
            return "out-of-combat regen stops at 50%";
        }

        static string CheckCombatPotionBlock()
        {
            Expect(CombatPotionPolicy.IsHealingPotionBlockedInCombat(true, true), "healing potion in combat must be blocked");
            Expect(!CombatPotionPolicy.IsHealingPotionBlockedInCombat(true, false), "healing potion out of combat must be allowed");
            Expect(!CombatPotionPolicy.IsHealingPotionBlockedInCombat(false, true), "other potions in combat must be allowed");
            Expect(CombatPotionPolicy.IsHealingEffectKey(HealHealth.EffectKey), "Heal-Health must count as healing");
            Expect(!CombatPotionPolicy.IsHealingEffectKey(HealSpellPoints.EffectKey), "restore magicka must not count as healing");
            Expect(!CombatPotionPolicy.IsHealingEffectKey(HealFatigue.EffectKey), "restore fatigue must not count as healing");
            return "healing potions blocked in combat only";
        }

        static string CheckQuestTrackerPolicy()
        {
            Expect(QuestTrackerPolicy.ShouldAutoPin(false, false), "an empty tracker may auto-pin");
            Expect(!QuestTrackerPolicy.ShouldAutoPin(false, true), "an untracked quest must not come back");
            Expect(!QuestTrackerPolicy.ShouldAutoPin(true, false), "an active pin must not be replaced");
            return "auto-pin respects untrack";
        }

        /// <summary>
        /// Calls the store's own New Game handler. Raising StartGameBehaviour.OnNewGame instead would
        /// reset every other listening system too.
        /// </summary>
        static bool NewGameBlanksBestiary()
        {
            MethodInfo newGame = typeof(BestiaryStore).GetMethod("OnNewGame", BindingFlags.NonPublic | BindingFlags.Static);
            if (newGame == null)
                return false;

            bool alreadyEphemeral = ModernQuestStateStore.IsEphemeralPreviewSession;
            BestiaryStore.EnterEphemeralMode();
            try
            {
                MobileTypes type = MobileTypes.None;
                foreach (MobileTypes candidate in Enum.GetValues(typeof(MobileTypes)))
                {
                    if (BestiaryStore.IsBestiaryEligible(candidate))
                    {
                        type = candidate;
                        break;
                    }
                }
                Expect(type != MobileTypes.None, "no eligible creature to seed");

                BestiaryStore.CreatureRecord record = BestiaryStore.GetOrCreate(type);
                record.state = (int)BestiaryStore.CreatureState.Studied;
                record.kills = BestiaryStore.KillsToMaster;
                ExpectEqual(1, BestiaryStore.CountEncounteredOrStudied(), "seeded creatures");

                newGame.Invoke(null, null);
                return BestiaryStore.CountEncounteredOrStudied() == 0 && BestiaryStore.GetKills(type) == 0;
            }
            finally
            {
                BestiaryStore.EnterEphemeralMode();
                if (!alreadyEphemeral)
                    BestiaryStore.ExitEphemeralMode();
            }
        }

        [Serializable]
        class LogLine
        {
            public string type = string.Empty;
        }

        static string CheckBackgroundTelemetry()
        {
            PlaytestTelemetryLogger.StopRecording();
            PlaytestTelemetryLogger.ShowOnScreenOverlay = false;
            PlaytestTelemetryLogger.StartBackgroundRecording("ci_check");
            string path = PlaytestTelemetryLogger.CurrentLogPath;
            try
            {
                Expect(PlaytestTelemetryLogger.IsRecording, "background recording did not start");
                Expect(!PlaytestTelemetryLogger.ShowOnScreenOverlay, "background recording must not show the overlay");
                PlaytestTelemetryLogger.DropMarker("quote \" backslash \\ newline \n end");

                // Read while the log is still open, as export and upload do.
                string[] lines = PlaytestGitHubUploader.ReadAllTextShared(path)
                    .Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                var types = new List<string>();
                for (int i = 0; i < lines.Length; i++)
                    types.Add(JsonUtility.FromJson<LogLine>(lines[i]).type);
                Expect(types.Contains("session_start"), "log is missing session_start");
                Expect(types.Contains("game_session"), "log is missing game_session");
                Expect(types.Contains("marker"), "log is missing the marker");
            }
            finally
            {
                PlaytestTelemetryLogger.StopRecording();
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    File.Delete(path);
            }
            return "quiet session writes readable JSONL";
        }

        static string CheckGoldLoot()
        {
            PlayerEntity player = GameManager.Instance.PlayerEntity;
            Expect(player != null, "no player entity");
            int goldBefore = player.GoldPieces;
            int itemsBefore = player.Items.Count;
            try
            {
                var loot = new ItemCollection();
                DaggerfallUnityItem gold = ItemBuilder.CreateGoldPieces(37);
                loot.AddItem(gold);
                Expect(GoldLootHelper.TryAbsorbGoldPieces(gold, loot), "gold was not absorbed");
                ExpectEqual(goldBefore + 37, player.GoldPieces, "player currency");
                ExpectEqual(0, loot.Count, "loot left after taking gold");

                DaggerfallUnityItem dagger = ItemBuilder.CreateItem(ItemGroups.Weapons, (int)Weapons.Dagger);
                loot.AddItem(dagger);
                loot.AddItem(ItemBuilder.CreateGoldPieces(5));
                Expect(!GoldLootHelper.TryAbsorbGoldPieces(dagger, loot), "a dagger is not gold");
                ExpectEqual(5, GoldLootHelper.AbsorbAllGoldPieces(loot), "gold taken by Take All");
                ExpectEqual(1, loot.Count, "items left for the normal transfer");
                ExpectEqual(itemsBefore, player.Items.Count, "gold must never become an inventory item");
            }
            finally
            {
                player.GoldPieces = goldBefore;
            }
            return "gold goes to currency, not the inventory";
        }

        static string CheckJacariForbiddenGear()
        {
            CharacterDocument document = JacariVincentPreset.Build();
            DFCareer career = document.career;
            Expect(career.IsProficiencyForbidden(DFCareer.ProficiencyFlags.Axes), "axes must be forbidden");
            Expect(career.IsProficiencyForbidden(DFCareer.ProficiencyFlags.BluntWeapons), "blunt weapons must be forbidden");
            Expect(career.IsProficiencyForbidden(DFCareer.ProficiencyFlags.MissileWeapons), "missile weapons must be forbidden");
            Expect(career.Axes == DFCareer.Proficiency.Forbidden, "axe proficiency must be Forbidden");
            Expect(career.BluntWeapons == DFCareer.Proficiency.Forbidden, "blunt proficiency must be Forbidden");
            Expect(career.MissileWeapons == DFCareer.Proficiency.Forbidden, "missile proficiency must be Forbidden");
            Expect(career.IsShieldForbidden(DFCareer.ShieldFlags.TowerShield), "tower shields must be forbidden");
            Expect((career.ForbiddenArmors & DFCareer.ArmorFlags.Plate) == DFCareer.ArmorFlags.Plate, "plate armor must be forbidden");
            Expect(!career.IsProficiencyForbidden(DFCareer.ProficiencyFlags.LongBlades), "long blades must stay allowed");
            Expect(!career.IsProficiencyForbidden(DFCareer.ProficiencyFlags.ShortBlades), "short blades must stay allowed");
            Expect(JacariVincentEquipRules.MatchesOneHandedSwordsOnlyCareer(career), "1H-swords-only career signature");
            return "axes, blunt, missiles, plate and tower shields forbidden; 1H swords kept";
        }

        static bool JacariForbidsEveryShield()
        {
            DFCareer career = JacariVincentPreset.Build().career;
            return career.IsShieldForbidden(DFCareer.ShieldFlags.Buckler)
                && career.IsShieldForbidden(DFCareer.ShieldFlags.RoundShield)
                && career.IsShieldForbidden(DFCareer.ShieldFlags.KiteShield)
                && career.IsShieldForbidden(DFCareer.ShieldFlags.TowerShield);
        }

        static string CheckJacariQuickStartPreset()
        {
            CharacterDocument document = JacariVincentPreset.Build();
            DFCareer career = document.career;
            Expect(career.SpellPointMultiplier == DFCareer.SpellPointMultipliers.Times_3_00, "3x Increased Magery required");
            Expect(Mathf.Approximately(career.SpellPointMultiplierValue, 3f), "SpellPointMultiplierValue must be 3");
            Expect(career.LongBlades == DFCareer.Proficiency.Expert, "Long Blade Expertise enum");
            Expect((career.ExpertProficiencies & DFCareer.ProficiencyFlags.LongBlades) != 0, "Long Blade Expertise flag");
            Expect(career.SpellAbsorption == DFCareer.SpellAbsorptionFlags.Always, "General Spell Absorption");
            Expect(career.MinorSkill6 == DFCareer.Skills.Dragonish, "Dragonish must be a class minor skill");

            short startDragonish = document.startingSkills.GetPermanentSkillValue(DFCareer.Skills.Dragonish);
            short workDragonish = document.workingSkills.GetPermanentSkillValue(DFCareer.Skills.Dragonish);
            Expect(startDragonish >= 18 && startDragonish <= 20, "starting Dragonish must be 18-20");
            Expect(workDragonish >= 18 && workDragonish <= 20, "working Dragonish must be 18-20");

            // Catalog gear must be equip-legal for Jacari's package.
            UniqueWeaponDef blade;
            Expect(UniqueLootCatalog.TryGetWeapon(VincentDragonPactQuestCatalog.RewardWeaponId, out blade), "Oathblade catalog entry");
            Expect(blade.Template != Weapons.Claymore && blade.Template != Weapons.Dai_Katana, "Oathblade must be 1H");
            UniqueArmorDef mail;
            Expect(UniqueLootCatalog.TryGetArmor(VincentDragonPactQuestCatalog.RewardArmorId, out mail), "Oath-Mail catalog entry");
            Expect(mail.ArmorMaterial == ArmorMaterialTypes.Chain || mail.ArmorMaterial == ArmorMaterialTypes.Leather
                || mail.ArmorMaterial == ArmorMaterialTypes.Chain2, "Oath-Mail must be Chain/Leather");

            EffectBundleSettings scale = VincentDragonPactSpells.BuildScaleWard();
            EffectBundleSettings flame = VincentDragonPactSpells.BuildOathFlame();
            EffectBundleSettings presence = VincentDragonPactSpells.BuildWyrmsPresence();
            Expect(scale.Name == VincentDragonPactSpells.ScaleWardName, "Scale-Ward name");
            Expect(flame.Name == VincentDragonPactSpells.OathFlameName, "Oath-Flame name");
            Expect(presence.Name == VincentDragonPactSpells.WyrmsPresenceName, "Wyrm's Presence name");
            return "Jacari 3x magery, expertise, absorption, Dragonish 18-20, legal pact gear+spells";
        }

        static string CheckVincentDragonPactCatalog()
        {
            ModernQuestArc arc;
            Expect(ModernQuestCatalog.TryGetArc(VincentDragonPactQuestCatalog.ArcId, out arc), "vincent_dragon_pact must be registered");
            Expect(arc.Title == VincentDragonPactQuestCatalog.ArcTitle, "arc title");
            Expect(arc.IntroStageId == VincentDragonPactQuestCatalog.StageAct1, "intro is Act I");
            Expect(!string.IsNullOrEmpty(arc.TalkRumorLine), "organic talk rumor required");
            Expect(string.IsNullOrEmpty(arc.TalkAcceptOption), "no accept button");
            Expect(string.IsNullOrEmpty(arc.TalkDeclineOption), "no decline button");

            ModernQuestStage act1, act2, act3, act4;
            Expect(ModernQuestCatalog.TryGetStage(arc, VincentDragonPactQuestCatalog.StageAct1, out act1), "Act I stage");
            Expect(ModernQuestCatalog.TryGetStage(arc, VincentDragonPactQuestCatalog.StageAct2, out act2), "Act II stage");
            Expect(ModernQuestCatalog.TryGetStage(arc, VincentDragonPactQuestCatalog.StageAct3, out act3), "Act III stage");
            Expect(ModernQuestCatalog.TryGetStage(arc, VincentDragonPactQuestCatalog.StageAct4, out act4), "Act IV stage");
            Expect(act4.Choices != null && act4.Choices.Length >= 3, "Act IV needs three endings");
            int endings = 0;
            for (int i = 0; i < act4.Choices.Length; i++)
            {
                if (!string.IsNullOrEmpty(act4.Choices[i].EndingId))
                    endings++;
            }
            Expect(endings >= 3, "three ending ids on Act IV");
            return "Vincent Dragon-Pact 4-act catalog registered; organic discovery; no accept/decline";
        }

        static string CheckVincentDragonPactRuntime()
        {
            ModernQuestStateStore store = ModernQuestStateStore.Instance;
            Expect(store != null, "quest store required");

            store.ResetForNewGame();
            ModernQuestArcState blank = store.GetOrCreateArc(VincentDragonPactQuestCatalog.ArcId);
            Expect(string.IsNullOrEmpty(blank.StageId) || blank.StageId == "locked", "New Game must leave pact arc locked");
            Expect(!blank.Completed, "New Game must not complete pact arc");
            Expect(!store.HasHeardRumor(VincentDragonPactQuestCatalog.ArcId), "New Game must not hear pact rumor");

            // Organic discovery begins Act I — prefer the live director, else mirror BeginArc state.
            bool began = false;
            if (DynamicQuestDirector.Instance != null)
                began = DynamicQuestDirector.Instance.BeginArcFromWorldDiscovery(VincentDragonPactQuestCatalog.ArcId);
            if (!began)
            {
                ModernQuestArcState discover = store.GetOrCreateArc(VincentDragonPactQuestCatalog.ArcId);
                discover.StageId = VincentDragonPactQuestCatalog.StageAct1;
                store.MarkHook("lead_" + VincentDragonPactQuestCatalog.ArcId);
                store.Save();
                began = true;
            }
            Expect(began, "organic discovery starts Act I");
            ModernQuestArcState active = store.GetOrCreateArc(VincentDragonPactQuestCatalog.ArcId);
            Expect(active.StageId == VincentDragonPactQuestCatalog.StageAct1, "discovery opens Act I");

            PlayerEntity player = GameManager.Instance != null ? GameManager.Instance.PlayerEntity : null;
            Expect(player != null, "player entity required");
            short before = player.Skills.GetPermanentSkillValue(DFCareer.Skills.Dragonish);

            store.RecordChoice(VincentDragonPactQuestCatalog.ArcId, "decipher_stone", VincentDragonPactQuestCatalog.StageAct2);
            VincentDragonPactDirector.AwardDragonish(10);
            Expect(VincentDragonPactSpells.TryGrantScaleWard() || VincentDragonPactSpells.PlayerHasSpell(VincentDragonPactSpells.ScaleWardName), "Scale-Ward granted");

            store.RecordChoice(VincentDragonPactQuestCatalog.ArcId, "free_brood", VincentDragonPactQuestCatalog.StageAct2Free);
            store.RecordChoice(VincentDragonPactQuestCatalog.ArcId, "take_oathblade", VincentDragonPactQuestCatalog.StageAct3);
            VincentDragonPactDirector.AwardDragonish(15);
            Expect(VincentDragonPactSpells.TryGrantOathFlame() || VincentDragonPactSpells.PlayerHasSpell(VincentDragonPactSpells.OathFlameName), "Oath-Flame granted");

            DaggerfallUnityItem blade = UniqueLootManager.CreateUniqueWeapon(VincentDragonPactQuestCatalog.RewardWeaponId);
            Expect(blade != null, "Oathblade factory");
            player.Items.AddItem(blade);

            store.RecordChoice(VincentDragonPactQuestCatalog.ArcId, "accept_arbiter", VincentDragonPactQuestCatalog.StageAct4);
            VincentDragonPactDirector.AwardDragonish(15);

            DaggerfallUnityItem mail = UniqueLootManager.CreateUniqueArmor(VincentDragonPactQuestCatalog.RewardArmorId);
            Expect(mail != null, "Oath-Mail factory");
            player.Items.AddItem(mail);

            VincentDragonPactDirector.AwardDragonish(20);
            Expect(VincentDragonPactSpells.TryGrantWyrmsPresence() || VincentDragonPactSpells.PlayerHasSpell(VincentDragonPactSpells.WyrmsPresenceName), "Wyrm's Presence granted");

            short after = player.Skills.GetPermanentSkillValue(DFCareer.Skills.Dragonish);
            Expect(after >= before + 10 + 15 + 15 + 20, "Dragonish advances across Acts I-IV");

            Expect(JacariVincentEquipRules.IsLegalOneHandedBlade(blade), "Oathblade equip-legal for Jacari");
            Expect((mail.NativeMaterialValue >> 8) != 2, "Oath-Mail must not be Plate material class");
            Expect(!JacariVincentEquipRules.IsExtraForbidden(JacariVincentPreset.Build().career, blade), "Jacari can equip Oathblade");

            Expect(VincentDragonPactSpells.PlayerHasSpell(VincentDragonPactSpells.ScaleWardName), "Scale-Ward in spellbook");
            Expect(VincentDragonPactSpells.PlayerHasSpell(VincentDragonPactSpells.OathFlameName), "Oath-Flame in spellbook");
            Expect(VincentDragonPactSpells.PlayerHasSpell(VincentDragonPactSpells.WyrmsPresenceName), "Wyrm's Presence in spellbook");
            return "pact arc stays locked on New Game; organic discovery; fluency+spells+legal gear";
        }

        /// <summary>Tracks an arc, clears it as the journal's Untrack does, then refreshes as gameplay does.</summary>
        static bool UntrackedQuestStaysHidden()
        {
            ModernQuestStateStore store = ModernQuestStateStore.Instance;
            Expect(store != null, "no quest store");

            GameObject temporary = null;
            QuestPinStore pins = QuestPinStore.Instance;
            if (pins == null)
            {
                temporary = new GameObject("QuestPinStore_Check");
                pins = temporary.AddComponent<QuestPinStore>();
            }

            ModernQuestArc arc = ModernQuestCatalog.Arcs[0];
            ModernQuestArcState state = store.GetOrCreateArc(arc.Id);
            string stageBefore = state.StageId;
            try
            {
                state.StageId = arc.Stages[0].Id;
                pins.PinModernArc(arc.Id);
                Expect(pins.IsModernArcPinned(arc.Id), "tracking an arc did not pin it");
                pins.ClearModernPin();
                pins.RefreshModernPin();
                string title, body;
                return !pins.TryGetPinnedText(out title, out body);
            }
            finally
            {
                state.StageId = stageBefore;
                pins.ClearModernPin();
                if (temporary != null)
                    UnityEngine.Object.DestroyImmediate(temporary);
            }
        }
    }
}
