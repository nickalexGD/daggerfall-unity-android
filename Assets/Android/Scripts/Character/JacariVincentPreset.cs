// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Builds the optimized "Jacari Vincent" Spellsword CharacterDocument for one-click New Game.
    /// </summary>
    public static class JacariVincentPreset
    {
        public const string DisplayName = "Jacari Vincent";

        public static CharacterDocument Build()
        {
            CharacterDocument doc = new CharacterDocument();
            doc.name = DisplayName;
            doc.gender = Genders.Male;
            doc.raceTemplate = CharacterDocument.GetRaceTemplate(Races.Breton);
            doc.reflexes = PlayerReflexes.Average;
            doc.faceIndex = 3;
            doc.isCustom = true;
            doc.classIndex = (int)ClassCareers.Spellsword; // starting gear/spells use Spellsword set
            doc.biographyIndex = 0;
            doc.biographyEffects = new List<string>();
            doc.backStory = new List<string>
            {
                "Jacari Vincent was born of Breton sorcerer blood, tempered by the steel of a long blade.",
                "He walks the path of the Spellsword — one hand for fire, the other for the killing edge.",
                "An older hush lives in his lineage: the Vincent blood once spoke with dragons, and the tongue still answers."
            };

            DFCareer career = BuildSpellswordCareer();
            doc.career = career;

            // Attributes
            DaggerfallStats stats = new DaggerfallStats();
            stats.SetPermanentStatValue(DFCareer.Stats.Intelligence, 72);
            stats.SetPermanentStatValue(DFCareer.Stats.Speed, 68);
            stats.SetPermanentStatValue(DFCareer.Stats.Strength, 62);
            stats.SetPermanentStatValue(DFCareer.Stats.Endurance, 60);
            stats.SetPermanentStatValue(DFCareer.Stats.Agility, 55);
            stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 55);
            stats.SetPermanentStatValue(DFCareer.Stats.Personality, 50);
            stats.SetPermanentStatValue(DFCareer.Stats.Luck, 50);
            doc.startingStats.Copy(stats);
            doc.workingStats.Copy(stats);

            // Skills — base mins, then weight bonus points into Long Blade + Destruction
            DaggerfallSkills starting = new DaggerfallSkills();
            DaggerfallSkills working = new DaggerfallSkills();
            starting.SetDefaults();
            working.SetDefaults();

            // Primary base ~28-31, Major ~18-21, Minor ~13-16
            SetSkill(starting, working, DFCareer.Skills.LongBlade, 30, 36);      // +6 bonus weight
            SetSkill(starting, working, DFCareer.Skills.Destruction, 30, 36);    // +6 bonus weight
            SetSkill(starting, working, DFCareer.Skills.Restoration, 29, 31);

            SetSkill(starting, working, DFCareer.Skills.Thaumaturgy, 19, 21);
            SetSkill(starting, working, DFCareer.Skills.Mysticism, 19, 21);
            SetSkill(starting, working, DFCareer.Skills.CriticalStrike, 20, 22);

            SetSkill(starting, working, DFCareer.Skills.Running, 14, 16);
            SetSkill(starting, working, DFCareer.Skills.Dodging, 14, 16);
            SetSkill(starting, working, DFCareer.Skills.Alteration, 14, 15);
            SetSkill(starting, working, DFCareer.Skills.Illusion, 14, 15);
            SetSkill(starting, working, DFCareer.Skills.Mercantile, 13, 14);
            // Innate Dragonish baseline — modest spark of House Vincent lineage (not fluent).
            SetSkill(starting, working, DFCareer.Skills.Dragonish, 18, 19);

            doc.startingSkills.Copy(starting);
            doc.workingSkills.Copy(working);

            doc.skillUses = new short[DaggerfallSkills.Count];
            for (int i = 0; i < doc.armorValues.Length; i++)
                doc.armorValues[i] = 100;

            // Vitals filled by AssignCharacter / FillVitalSigns
            doc.maxHealth = 0;
            doc.currentHealth = 0;
            doc.currentSpellPoints = 0;
            doc.currentFatigue = 0;

            return doc;
        }

        static void SetSkill(DaggerfallSkills starting, DaggerfallSkills working, DFCareer.Skills skill, int startVal, int workVal)
        {
            starting.SetPermanentSkillValue(skill, (short)startVal);
            working.SetPermanentSkillValue(skill, (short)workVal);
        }

        static DFCareer BuildSpellswordCareer()
        {
            DFCareer c = new DFCareer();
            c.Name = "Spellsword";
            c.HitPointsPerLevel = 20;
            c.AdvancementMultiplier = 1.0f;

            // Class attribute baselines (character sheet overrides with working stats)
            c.Strength = 50;
            c.Intelligence = 50;
            c.Willpower = 50;
            c.Agility = 50;
            c.Endurance = 50;
            c.Personality = 50;
            c.Speed = 50;
            c.Luck = 50;

            // Primary / Major / Minor
            c.PrimarySkill1 = DFCareer.Skills.LongBlade;
            c.PrimarySkill2 = DFCareer.Skills.Destruction;
            c.PrimarySkill3 = DFCareer.Skills.Restoration;

            c.MajorSkill1 = DFCareer.Skills.Thaumaturgy;
            c.MajorSkill2 = DFCareer.Skills.Mysticism;
            c.MajorSkill3 = DFCareer.Skills.CriticalStrike;

            c.MinorSkill1 = DFCareer.Skills.Running;
            c.MinorSkill2 = DFCareer.Skills.Dodging;
            c.MinorSkill3 = DFCareer.Skills.Alteration;
            c.MinorSkill4 = DFCareer.Skills.Illusion;
            c.MinorSkill5 = DFCareer.Skills.Mercantile;
            c.MinorSkill6 = DFCareer.Skills.Dragonish;

            // Advantages — Increased Magery (3× INT), Long Blade Expertise, General Spell Absorption.
            c.SpellPointMultiplier = DFCareer.SpellPointMultipliers.Times_3_00;
            c.SpellPointMultiplierValue = 3f;
            c.LongBlades = DFCareer.Proficiency.Expert;
            c.ExpertProficiencies = DFCareer.ProficiencyFlags.LongBlades;
            c.SpellAbsorption = DFCareer.SpellAbsorptionFlags.Always;

            // Disadvantages — 1H swords only (ShortBlade + 1H LongBlade via equip rules),
            // no shields, no plate (Leather & Chain only). Axes / Blunt / Missile forbidden.
            // ProficiencyFlags has no handedness bit — claymore / dai-katana blocked in
            // JacariVincentEquipRules at equip time.
            c.Axes = DFCareer.Proficiency.Forbidden;
            c.BluntWeapons = DFCareer.Proficiency.Forbidden;
            c.MissileWeapons = DFCareer.Proficiency.Forbidden;
            c.ForbiddenProficiencies =
                DFCareer.ProficiencyFlags.Axes |
                DFCareer.ProficiencyFlags.BluntWeapons |
                DFCareer.ProficiencyFlags.MissileWeapons;
            c.ForbiddenShields =
                DFCareer.ShieldFlags.Buckler |
                DFCareer.ShieldFlags.RoundShield |
                DFCareer.ShieldFlags.KiteShield |
                DFCareer.ShieldFlags.TowerShield;
            c.ForbiddenArmors = DFCareer.ArmorFlags.Plate;

            return c;
        }
    }
}
