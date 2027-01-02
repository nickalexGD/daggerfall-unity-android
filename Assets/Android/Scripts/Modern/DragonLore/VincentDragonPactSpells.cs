// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Three Oath-Bound Draconic spells for the Vincent Dragon-Pact questline.
    /// Built from classic effect keys so they sit cleanly in Daggerfall's spellbook.
    /// Scaled lightly by live Dragonish skill when granted / refreshed.
    /// </summary>
    public static class VincentDragonPactSpells
    {
        public const string ScaleWardName = "Scale-Ward";
        public const string OathFlameName = "Oath-Flame";
        public const string WyrmsPresenceName = "Wyrm's Presence";
        public const string AshenOathFlameName = "Ashen Oath-Flame";

        public const int ScaleWardDragonishGate = 25;
        public const int OathFlameDragonishGate = 40;
        public const int WyrmsPresenceDragonishGate = 60;

        public static bool PlayerHasSpell(string spellName)
        {
            PlayerEntity pe = GameManager.Instance != null ? GameManager.Instance.PlayerEntity : null;
            if (pe == null || pe.SpellbookCount() == 0 || string.IsNullOrEmpty(spellName))
                return false;
            for (int i = 0; i < pe.SpellbookCount(); i++)
            {
                EffectBundleSettings spell;
                if (!pe.GetSpell(i, out spell))
                    continue;
                if (string.Equals(spell.Name, spellName, System.StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public static bool TryGrantScaleWard()
        {
            return TryGrantNamedSpell(ScaleWardName, BuildScaleWard);
        }

        public static bool TryGrantOathFlame(bool ashen = false)
        {
            return TryGrantNamedSpell(ashen ? AshenOathFlameName : OathFlameName,
                ashen ? (System.Func<EffectBundleSettings>)BuildAshenOathFlame : BuildOathFlame);
        }

        public static bool TryGrantWyrmsPresence()
        {
            return TryGrantNamedSpell(WyrmsPresenceName, BuildWyrmsPresence);
        }

        static bool TryGrantNamedSpell(string name, System.Func<EffectBundleSettings> builder)
        {
            PlayerEntity pe = GameManager.Instance != null ? GameManager.Instance.PlayerEntity : null;
            if (pe == null || builder == null)
                return false;
            if (PlayerHasSpell(name))
                return false;

            EffectBundleSettings bundle = builder();
            pe.AddSpell(bundle);
            return true;
        }

        public static EffectBundleSettings BuildScaleWard()
        {
            int dragonish = LiveDragonish();
            int magBoost = dragonish / 20;
            return new EffectBundleSettings
            {
                Version = EntityEffectBroker.CurrentSpellVersion,
                BundleType = BundleTypes.Spell,
                TargetType = TargetTypes.CasterOnly,
                ElementType = ElementTypes.Magic,
                Name = ScaleWardName,
                IconIndex = 12,
                Icon = new SpellIcon { index = 12 },
                Tag = "vincent_dragon_pact",
                Effects = new EffectEntry[]
                {
                    new EffectEntry(Shield.EffectKey, Settings(
                        durationBase: 3 + magBoost, durationPlus: 3, durationPerLevel: 1,
                        magMin: 8 + magBoost, magMax: 14 + magBoost, magPlusMin: 2, magPlusMax: 4, magPerLevel: 1)),
                    new EffectEntry("ElementalResistance-Fire", Settings(
                        durationBase: 3 + magBoost, durationPlus: 3, durationPerLevel: 1,
                        chanceBase: 40 + magBoost * 5, chancePlus: 5, chancePerLevel: 1)),
                    new EffectEntry("ElementalResistance-Magicka", Settings(
                        durationBase: 3 + magBoost, durationPlus: 3, durationPerLevel: 1,
                        chanceBase: 30 + magBoost * 4, chancePlus: 4, chancePerLevel: 1)),
                }
            };
        }

        public static EffectBundleSettings BuildOathFlame()
        {
            int dragonish = LiveDragonish();
            int magBoost = dragonish / 15;
            return new EffectBundleSettings
            {
                Version = EntityEffectBroker.CurrentSpellVersion,
                BundleType = BundleTypes.Spell,
                TargetType = TargetTypes.AreaAtRange,
                ElementType = ElementTypes.Fire,
                Name = OathFlameName,
                IconIndex = 5,
                Icon = new SpellIcon { index = 5 },
                Tag = "vincent_dragon_pact",
                Effects = new EffectEntry[]
                {
                    new EffectEntry(DamageHealth.EffectKey, Settings(
                        magMin: 6 + magBoost, magMax: 12 + magBoost,
                        magPlusMin: 2, magPlusMax: 5, magPerLevel: 1)),
                }
            };
        }

        public static EffectBundleSettings BuildAshenOathFlame()
        {
            int dragonish = LiveDragonish();
            int magBoost = dragonish / 12;
            return new EffectBundleSettings
            {
                Version = EntityEffectBroker.CurrentSpellVersion,
                BundleType = BundleTypes.Spell,
                TargetType = TargetTypes.AreaAtRange,
                ElementType = ElementTypes.Fire,
                Name = AshenOathFlameName,
                IconIndex = 5,
                Icon = new SpellIcon { index = 5 },
                Tag = "vincent_dragon_pact",
                Effects = new EffectEntry[]
                {
                    new EffectEntry(DamageHealth.EffectKey, Settings(
                        magMin: 10 + magBoost, magMax: 18 + magBoost,
                        magPlusMin: 3, magPlusMax: 7, magPerLevel: 1)),
                    new EffectEntry(ContinuousDamageHealth.EffectKey, Settings(
                        durationBase: 2, durationPlus: 1, durationPerLevel: 2,
                        magMin: 2, magMax: 4, magPlusMin: 1, magPlusMax: 2, magPerLevel: 2)),
                }
            };
        }

        public static EffectBundleSettings BuildWyrmsPresence()
        {
            int dragonish = LiveDragonish();
            int magBoost = dragonish / 20;
            return new EffectBundleSettings
            {
                Version = EntityEffectBroker.CurrentSpellVersion,
                BundleType = BundleTypes.Spell,
                TargetType = TargetTypes.AreaAroundCaster,
                ElementType = ElementTypes.Magic,
                Name = WyrmsPresenceName,
                IconIndex = 18,
                Icon = new SpellIcon { index = 18 },
                Tag = "vincent_dragon_pact",
                Effects = new EffectEntry[]
                {
                    new EffectEntry(CharmEffect.EffectKey, Settings(
                        durationBase: 2 + magBoost, durationPlus: 1, durationPerLevel: 2,
                        chanceBase: 35 + magBoost * 4, chancePlus: 4, chancePerLevel: 1)),
                    new EffectEntry(FortifyStrength.EffectKey, Settings(
                        durationBase: 2 + magBoost, durationPlus: 2, durationPerLevel: 1,
                        magMin: 4 + magBoost, magMax: 8 + magBoost, magPlusMin: 1, magPlusMax: 2, magPerLevel: 2)),
                }
            };
        }

        static int LiveDragonish()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return 20;
            return GameManager.Instance.PlayerEntity.Skills.GetLiveSkillValue(DFCareer.Skills.Dragonish);
        }

        static EffectSettings Settings(
            int durationBase = 0, int durationPlus = 0, int durationPerLevel = 1,
            int chanceBase = 0, int chancePlus = 0, int chancePerLevel = 1,
            int magMin = 0, int magMax = 0, int magPlusMin = 0, int magPlusMax = 0, int magPerLevel = 1)
        {
            return new EffectSettings
            {
                DurationBase = durationBase,
                DurationPlus = durationPlus,
                DurationPerLevel = durationPerLevel <= 0 ? 1 : durationPerLevel,
                ChanceBase = chanceBase,
                ChancePlus = chancePlus,
                ChancePerLevel = chancePerLevel <= 0 ? 1 : chancePerLevel,
                MagnitudeBaseMin = magMin,
                MagnitudeBaseMax = magMax,
                MagnitudePlusMin = magPlusMin,
                MagnitudePlusMax = magPlusMax,
                MagnitudePerLevel = magPerLevel <= 0 ? 1 : magPerLevel,
            };
        }
    }
}
