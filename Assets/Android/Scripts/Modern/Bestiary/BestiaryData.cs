// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using System.Text;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Utility;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Read-only helpers that pull real DFU enemy tables (EnemyBasics / DFCareer) — zero fabricated stats.
    /// Tactical notes are concise summaries derived only from those verified fields.
    /// </summary>
    public static class BestiaryData
    {
        static readonly Dictionary<int, DFCareer> careerCache = new Dictionary<int, DFCareer>();

        public static string GetDisplayName(MobileTypes type)
        {
            if (type == MobileTypes.None)
                return "Unknown";
            try
            {
                if (TextManager.Instance != null)
                    return TextManager.Instance.GetLocalizedEnemyName((int)type);
            }
            catch
            {
                // Fall through to enum name.
            }
            return type.ToString().Replace('_', ' ');
        }

        public static bool TryGetMobile(MobileTypes type, out MobileEnemy mobile)
        {
            return EnemyBasics.GetEnemy(type, out mobile);
        }

        public static WeaponMaterialTypes GetMinMetal(MobileTypes type)
        {
            MobileEnemy mobile;
            if (TryGetMobile(type, out mobile))
                return mobile.MinMetalToHit;
            return WeaponMaterialTypes.None;
        }

        public static MobileAffinity GetAffinity(MobileTypes type)
        {
            MobileEnemy mobile;
            if (TryGetMobile(type, out mobile))
                return mobile.Affinity;
            return MobileAffinity.None;
        }

        public static DFCareer.EnemyGroups GetEnemyGroup(MobileTypes type)
        {
            // Mirrors FormulaHelper.GetEnemyEntityEnemyGroup (CareerIndex == monster ID).
            switch (type)
            {
                case MobileTypes.Rat:
                case MobileTypes.GiantBat:
                case MobileTypes.GrizzlyBear:
                case MobileTypes.SabertoothTiger:
                case MobileTypes.Spider:
                case MobileTypes.Slaughterfish:
                case MobileTypes.GiantScorpion:
                case MobileTypes.Dragonling:
                case MobileTypes.Horse_Invalid:
                case MobileTypes.Dragonling_Alternate:
                    return DFCareer.EnemyGroups.Animals;

                case MobileTypes.Imp:
                case MobileTypes.Spriggan:
                case MobileTypes.Orc:
                case MobileTypes.Centaur:
                case MobileTypes.Werewolf:
                case MobileTypes.Nymph:
                case MobileTypes.OrcSergeant:
                case MobileTypes.Harpy:
                case MobileTypes.Wereboar:
                case MobileTypes.Giant:
                case MobileTypes.OrcShaman:
                case MobileTypes.Gargoyle:
                case MobileTypes.OrcWarlord:
                case MobileTypes.Dreugh:
                case MobileTypes.Lamia:
                    return DFCareer.EnemyGroups.Humanoid;

                case MobileTypes.SkeletalWarrior:
                case MobileTypes.Zombie:
                case MobileTypes.Ghost:
                case MobileTypes.Mummy:
                case MobileTypes.Wraith:
                case MobileTypes.Vampire:
                case MobileTypes.VampireAncient:
                case MobileTypes.Lich:
                case MobileTypes.AncientLich:
                    return DFCareer.EnemyGroups.Undead;

                case MobileTypes.FrostDaedra:
                case MobileTypes.FireDaedra:
                case MobileTypes.Daedroth:
                case MobileTypes.DaedraSeducer:
                case MobileTypes.DaedraLord:
                    return DFCareer.EnemyGroups.Daedra;

                case MobileTypes.FireAtronach:
                case MobileTypes.IronAtronach:
                case MobileTypes.FleshAtronach:
                case MobileTypes.IceAtronach:
                    return DFCareer.EnemyGroups.None;

                default:
                    // Class enemies (128+) — same language/group treatment as humanoids in combat formulas.
                    if ((int)type >= 128 && (int)type <= (int)MobileTypes.Knight_CityWatch)
                        return DFCareer.EnemyGroups.Humanoid;
                    return DFCareer.EnemyGroups.None;
            }
        }

        public static DFCareer TryGetCareer(MobileTypes type)
        {
            int id = (int)type;
            DFCareer cached;
            if (careerCache.TryGetValue(id, out cached))
                return cached;

            DFCareer career = null;
            try
            {
                career = DaggerfallEntity.GetCustomCareerTemplate(id);
                if (career == null)
                {
                    if (id >= 0 && id <= (int)MonsterCareers.Lamia)
                        career = DaggerfallEntity.GetMonsterCareerTemplate((MonsterCareers)id);
                    else if (id >= 128 && id <= (int)MobileTypes.Knight_CityWatch)
                    {
                        // Knight_CityWatch shares CLASS17 (Knight); ClassCareers tops out at Knight=17.
                        int classIndex = id - 128;
                        if (classIndex > (int)ClassCareers.Knight)
                            classIndex = (int)ClassCareers.Knight;
                        career = DaggerfallEntity.GetClassCareerTemplate((ClassCareers)classIndex);
                    }
                }
            }
            catch
            {
                career = null;
            }

            careerCache[id] = career;
            return career;
        }

        public static string GetWeaponTierLabel(MobileTypes type)
        {
            return FormatWeaponTier(GetMinMetal(type));
        }

        public static string FormatWeaponTier(WeaponMaterialTypes minMetal)
        {
            switch (minMetal)
            {
                case WeaponMaterialTypes.None:
                case WeaponMaterialTypes.Iron:
                    return "Any Weapon";
                case WeaponMaterialTypes.Steel:
                    return "Steel+";
                case WeaponMaterialTypes.Silver:
                    return "Silver+";
                case WeaponMaterialTypes.Elven:
                    return "Elven+";
                case WeaponMaterialTypes.Dwarven:
                    return "Dwarven+";
                case WeaponMaterialTypes.Mithril:
                    return "Mithril+";
                case WeaponMaterialTypes.Adamantium:
                    return "Adamantium+";
                case WeaponMaterialTypes.Ebony:
                    return "Ebony+";
                case WeaponMaterialTypes.Orcish:
                    return "Orcish+";
                case WeaponMaterialTypes.Daedric:
                    return "Daedric";
                default:
                    return "Any Weapon";
            }
        }

        /// <summary>
        /// Book Knowledge weapon-material warning (ASCII). Examples:
        /// "Requires Silver or better", "Normal weapons harm it".
        /// </summary>
        public static string GetWeaponMaterialWarning(MobileTypes type)
        {
            return FormatWeaponMaterialWarning(GetMinMetal(type));
        }

        public static string FormatWeaponMaterialWarning(WeaponMaterialTypes minMetal)
        {
            switch (minMetal)
            {
                case WeaponMaterialTypes.None:
                case WeaponMaterialTypes.Iron:
                    return "Normal weapons harm it";
                case WeaponMaterialTypes.Steel:
                    return "Requires Steel or better";
                case WeaponMaterialTypes.Silver:
                    return "Requires Silver or better";
                case WeaponMaterialTypes.Elven:
                    return "Requires Elven or better";
                case WeaponMaterialTypes.Dwarven:
                    return "Requires Dwarven or better";
                case WeaponMaterialTypes.Mithril:
                    return "Requires Mithril or better";
                case WeaponMaterialTypes.Adamantium:
                    return "Requires Adamantium or better";
                case WeaponMaterialTypes.Ebony:
                    return "Requires Ebony or better";
                case WeaponMaterialTypes.Orcish:
                    return "Requires Orcish or better";
                case WeaponMaterialTypes.Daedric:
                    return "Requires Daedric weapons";
                default:
                    return "Normal weapons harm it";
            }
        }

        /// <summary>
        /// One broad Book Knowledge hazard hint derived from the live profile (never exact resists).
        /// </summary>
        public static string GetBroadHazardHint(MobileTypes type)
        {
            MobileEnemy mobile;
            if (!TryGetMobile(type, out mobile))
                return "Relies on physical ambush";

            if (mobile.CastsMagic || mobile.HasSpellAnimation)
                return "Casts elemental spells";

            DFCareer career = TryGetCareer(type);
            if (career != null)
            {
                if (career.Paralysis == DFCareer.Tolerance.Immune
                    && (mobile.Affinity == MobileAffinity.Undead || GetEnemyGroup(type) == DFCareer.EnemyGroups.Undead))
                    return "Uses paralysis";
                if (career.Disease == DFCareer.Tolerance.Immune
                    && (mobile.Affinity == MobileAffinity.Undead || GetEnemyGroup(type) == DFCareer.EnemyGroups.Undead))
                    return "Known to carry disease";
                if (career.Poison == DFCareer.Tolerance.Immune
                    && (type == MobileTypes.Spider || type == MobileTypes.GiantScorpion || type == MobileTypes.Lamia))
                    return "Known to carry poison";
            }

            switch (type)
            {
                case MobileTypes.Werewolf:
                case MobileTypes.Wereboar:
                    return "Known to carry disease";
                case MobileTypes.Spider:
                case MobileTypes.GiantScorpion:
                case MobileTypes.Lamia:
                    return "Known to carry poison";
                case MobileTypes.Ghost:
                case MobileTypes.Wraith:
                case MobileTypes.Mummy:
                    return "Uses paralysis";
                case MobileTypes.Zombie:
                case MobileTypes.Vampire:
                case MobileTypes.VampireAncient:
                    return "Known to carry disease";
            }

            if (mobile.HasRangedAttack1 || mobile.HasRangedAttack2 || mobile.PrefersRanged)
                return "Attacks from range";
            if (mobile.Behaviour == MobileBehaviour.Flying)
                return "Strikes from the air";

            List<string> specials = GetCombatSpecialNotes(type);
            if (specials.Count > 0)
            {
                if (specials.Contains("Spellcaster"))
                    return "Casts elemental spells";
                if (specials.Contains("Lycanthrope"))
                    return "Known to carry disease";
            }

            return "Relies on physical ambush";
        }

        /// <summary>Short Book Knowledge nature + habitat blurb (ASCII).</summary>
        public static string GetNatureAndHabitatBlurb(MobileTypes type)
        {
            string family = GetFamilyLabel(type);
            string habitat = GetHabitatSummary(type);
            MobileAffinity affinity = GetAffinity(type);
            if (affinity != MobileAffinity.None && affinity != MobileAffinity.Animal)
            {
                return Truncate(
                    string.Format("{0} ({1}). Commonly found: {2}.", family, affinity.ToString(), habitat),
                    72);
            }
            return Truncate(string.Format("{0}. Commonly found: {1}.", family, habitat), 72);
        }

        /// <summary>Locked-combat atmospheric hint — never shows numeric kill counts.</summary>
        public static string GetCombatMasteryLockedHint()
        {
            return "Fight more of these foes to uncover full weaknesses and combat profile";
        }

        public static List<string> GetImmunityLabels(MobileTypes type)
        {
            return CollectToleranceLabels(type, DFCareer.Tolerance.Immune, "Immune");
        }

        public static List<string> GetResistanceLabels(MobileTypes type)
        {
            return CollectToleranceLabels(type, DFCareer.Tolerance.Resistant, "Resist");
        }

        /// <summary>LowTolerance + CriticalWeakness element names (no prefix).</summary>
        public static List<string> GetWeaknessLabels(MobileTypes type)
        {
            List<string> list = new List<string>();
            DFCareer career = TryGetCareer(type);
            if (career == null)
                return list;

            AppendWeak(list, "Fire", career.Fire);
            AppendWeak(list, "Frost", career.Frost);
            AppendWeak(list, "Shock", career.Shock);
            AppendWeak(list, "Poison", career.Poison);
            AppendWeak(list, "Magic", career.Magic);
            AppendWeak(list, "Paralysis", career.Paralysis);
            AppendWeak(list, "Disease", career.Disease);
            return list;
        }

        static List<string> CollectToleranceLabels(MobileTypes type, DFCareer.Tolerance match, string prefix)
        {
            List<string> list = new List<string>();
            DFCareer career = TryGetCareer(type);
            if (career == null)
                return list;

            AppendTol(list, prefix, "Fire", career.Fire, match);
            AppendTol(list, prefix, "Frost", career.Frost, match);
            AppendTol(list, prefix, "Shock", career.Shock, match);
            AppendTol(list, prefix, "Poison", career.Poison, match);
            AppendTol(list, prefix, "Magic", career.Magic, match);
            AppendTol(list, prefix, "Paralysis", career.Paralysis, match);
            AppendTol(list, prefix, "Disease", career.Disease, match);
            return list;
        }

        static void AppendTol(List<string> list, string prefix, string name, DFCareer.Tolerance value, DFCareer.Tolerance match)
        {
            if (value == match)
                list.Add(prefix + ": " + name);
        }

        static void AppendWeak(List<string> list, string name, DFCareer.Tolerance value)
        {
            if (value == DFCareer.Tolerance.LowTolerance || value == DFCareer.Tolerance.CriticalWeakness)
                list.Add(name);
        }

        /// <summary>Format "Immune: Fire, Poison" / "Resist: Magic" / "Weak: Shock" style chips.</summary>
        public static string FormatNamedList(string prefix, List<string> names, int maxLen = 48)
        {
            if (names == null || names.Count == 0)
                return string.Empty;
            StringBuilder parts = new StringBuilder();
            for (int i = 0; i < names.Count; i++)
            {
                string n = names[i] ?? string.Empty;
                // Strip "Immune: "/"Resist: " prefixes if present.
                int colon = n.IndexOf(':');
                if (colon >= 0 && colon + 1 < n.Length)
                    n = n.Substring(colon + 1).Trim();
                if (string.IsNullOrEmpty(n))
                    continue;
                if (parts.Length > 0)
                    parts.Append(", ");
                parts.Append(n);
            }
            if (parts.Length == 0)
                return string.Empty;
            return Truncate(prefix + ": " + parts, maxLen);
        }

        /// <summary>
        /// Compact mid-fight recall tag, max ~34 chars. Example: "Steel+ / Immune: Magic"
        /// </summary>
        public static string BuildTargetBarTag(MobileTypes type)
        {
            StringBuilder sb = new StringBuilder(36);
            sb.Append(GetWeaponTierLabel(type));

            List<string> immunes = GetImmunityLabels(type);
            if (immunes.Count > 0)
            {
                // Prefer a single crisp immune chip.
                string chip = immunes[0];
                if (chip.StartsWith("Immune: "))
                    chip = "Immune: " + chip.Substring("Immune: ".Length);
                string candidate = sb.ToString() + " / " + chip;
                if (candidate.Length <= 34)
                {
                    sb.Append(" / ").Append(chip);
                }
                else
                {
                    // Fall back to shorter form.
                    string shortChip = chip.Replace("Immune: ", "Imm:");
                    candidate = sb.ToString() + " / " + shortChip;
                    if (candidate.Length <= 34)
                        sb.Append(" / ").Append(shortChip);
                }
            }

            string result = sb.ToString();
            if (result.Length > 34)
                result = Truncate(result, 34);
            return result;
        }

        /// <summary>
        /// Prominent Bestiary detail pill, e.g. "Requires Silver+" or "Immune: Poison, Disease".
        /// </summary>
        public static string BuildImmunityPill(MobileTypes type)
        {
            WeaponMaterialTypes metal = GetMinMetal(type);
            List<string> immunes = GetImmunityLabels(type);

            string metalPart = string.Empty;
            if (metal > WeaponMaterialTypes.Iron)
                metalPart = "Requires " + FormatWeaponTier(metal);

            string immunePart = string.Empty;
            if (immunes.Count > 0)
            {
                StringBuilder names = new StringBuilder();
                for (int i = 0; i < immunes.Count; i++)
                {
                    string chip = immunes[i] ?? string.Empty;
                    if (chip.StartsWith("Immune: "))
                        chip = chip.Substring("Immune: ".Length);
                    if (string.IsNullOrEmpty(chip))
                        continue;
                    if (names.Length > 0)
                        names.Append(", ");
                    names.Append(chip);
                }
                if (names.Length > 0)
                    immunePart = "Immune: " + names;
            }

            if (!string.IsNullOrEmpty(metalPart) && !string.IsNullOrEmpty(immunePart))
                return metalPart + " / " + immunePart;
            if (!string.IsNullOrEmpty(metalPart))
                return metalPart;
            if (!string.IsNullOrEmpty(immunePart))
                return immunePart;
            return "Special immunities";
        }

        /// <summary>1–2 sentence tactical note built only from verified DFU fields.</summary>
        public static string BuildTacticalNotes(MobileTypes type)
        {
            string name = GetDisplayName(type);
            WeaponMaterialTypes metal = GetMinMetal(type);
            DFCareer.EnemyGroups group = GetEnemyGroup(type);
            MobileAffinity affinity = GetAffinity(type);

            StringBuilder sb = new StringBuilder(180);
            sb.Append(name);
            sb.Append(" is catalogued among ");
            sb.Append(FormatGroup(group));
            if (affinity != MobileAffinity.None)
            {
                sb.Append(" (");
                sb.Append(affinity.ToString().ToLowerInvariant());
                sb.Append(" affinity)");
            }
            sb.Append(". ");

            if (metal == WeaponMaterialTypes.None || metal == WeaponMaterialTypes.Iron)
                sb.Append("Common arms will wound it.");
            else
                sb.Append("Bring ").Append(FormatWeaponTier(metal)).Append(" weapons - lesser metal glances away.");

            List<string> immunes = GetImmunityLabels(type);
            List<string> resists = GetResistanceLabels(type);
            if (immunes.Count > 0 || resists.Count > 0)
            {
                sb.Append(' ');
                if (immunes.Count > 0)
                {
                    sb.Append("Immune to ");
                    sb.Append(JoinShort(immunes, "Immune: "));
                    sb.Append('.');
                }
                if (resists.Count > 0)
                {
                    if (immunes.Count > 0)
                        sb.Append(' ');
                    sb.Append("Resists ");
                    sb.Append(JoinShort(resists, "Resist: "));
                    sb.Append('.');
                }
            }

            return sb.ToString();
        }

        static string JoinShort(List<string> labels, string stripPrefix)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < labels.Count; i++)
            {
                if (i > 0)
                    sb.Append(i == labels.Count - 1 ? " and " : ", ");
                string s = labels[i];
                if (!string.IsNullOrEmpty(stripPrefix) && s.StartsWith(stripPrefix))
                    s = s.Substring(stripPrefix.Length);
                sb.Append(s);
            }
            return sb.ToString();
        }

        static string FormatGroup(DFCareer.EnemyGroups group)
        {
            switch (group)
            {
                case DFCareer.EnemyGroups.Animals: return "beasts";
                case DFCareer.EnemyGroups.Humanoid: return "humanoids and kindred";
                case DFCareer.EnemyGroups.Undead: return "the undead";
                case DFCareer.EnemyGroups.Daedra: return "daedra";
                default: return "rare foes";
            }
        }

        public static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= max)
                return s ?? string.Empty;
            if (max <= 3)
                return new string('.', Mathf.Max(1, max));
            return s.Substring(0, max - 3) + "...";
        }

        // Progressive Combat Intel (real MobileEnemy / EnemyEntity fields)

        public static bool IsClassEnemy(MobileTypes type)
        {
            int id = (int)type;
            return id >= 128 && id <= (int)MobileTypes.Knight_CityWatch;
        }

        /// <summary>
        /// Exact in-game HP range matching EnemyEntity.SetEnemyCareer:
        /// monsters → Random.Range(MinHealth, MaxHealth+1); class foes →
        /// FormulaHelper.RollEnemyClassMaxHealth (base 10 + level * 1..HitPointsPerLevel).
        /// </summary>
        public static bool TryGetHealthRange(MobileTypes type, out int minHp, out int maxHp, out string scaleNote)
        {
            minHp = 0;
            maxHp = 0;
            scaleNote = null;
            MobileEnemy mobile;
            if (!TryGetMobile(type, out mobile))
                return false;

            if (IsClassEnemy(type))
            {
                // Mirror FormulaHelper.RollEnemyClassMaxHealth theoretical bounds at the
                // current player level (city watch gets +3..+6 — surface the base band).
                int level = 1;
                if (GameManager.Instance != null && GameManager.Instance.PlayerEntity != null)
                    level = Mathf.Max(1, GameManager.Instance.PlayerEntity.Level);

                DFCareer career = TryGetCareer(type);
                int hpp = career != null ? Mathf.Max(1, career.HitPointsPerLevel) : 8;
                const int baseHealth = 10;
                minHp = baseHealth + level;          // every level rolls at least 1
                maxHp = baseHealth + level * hpp;    // every level rolls HitPointsPerLevel
                scaleNote = "scales";
                return true;
            }

            // Monster path — identical to EnemyEntity.SetEnemyCareer Random.Range inclusive max.
            if (mobile.MinHealth <= 0 && mobile.MaxHealth <= 0)
                return false;

            minHp = mobile.MinHealth;
            maxHp = Mathf.Max(mobile.MinHealth, mobile.MaxHealth);
            return true;
        }

        public static bool TryGetLevel(MobileTypes type, out int level, out bool scalesWithPlayer)
        {
            level = 0;
            scalesWithPlayer = false;
            MobileEnemy mobile;
            if (!TryGetMobile(type, out mobile))
                return false;

            if (IsClassEnemy(type))
            {
                scalesWithPlayer = true;
                return true;
            }

            level = mobile.Level;
            return level > 0;
        }

        /// <summary>
        /// Overall min–max across non-zero MobileEnemy attack ranges
        /// (MinDamage/MaxDamage, MinDamage2/MaxDamage2, MinDamage3/MaxDamage3).
        /// </summary>
        public static bool TryGetDamageRange(MobileTypes type, out int minDmg, out int maxDmg)
        {
            minDmg = int.MaxValue;
            maxDmg = 0;
            MobileEnemy mobile;
            if (!TryGetMobile(type, out mobile))
                return false;

            AccumulateDamage(mobile.MinDamage, mobile.MaxDamage, ref minDmg, ref maxDmg);
            AccumulateDamage(mobile.MinDamage2, mobile.MaxDamage2, ref minDmg, ref maxDmg);
            AccumulateDamage(mobile.MinDamage3, mobile.MaxDamage3, ref minDmg, ref maxDmg);

            if (maxDmg <= 0 || minDmg == int.MaxValue)
            {
                minDmg = 0;
                maxDmg = 0;
                return false;
            }
            return true;
        }

        /// <summary>Per-slot attack damage strings from live MobileEnemy fields.</summary>
        public static string FormatAttackDamageSlots(MobileTypes type)
        {
            MobileEnemy mobile;
            if (!TryGetMobile(type, out mobile))
                return string.Empty;

            var parts = new List<string>(3);
            AppendAttackSlot(parts, mobile.MinDamage, mobile.MaxDamage);
            AppendAttackSlot(parts, mobile.MinDamage2, mobile.MaxDamage2);
            AppendAttackSlot(parts, mobile.MinDamage3, mobile.MaxDamage3);
            if (parts.Count == 0)
                return IsClassEnemy(type) ? "DMG (weapon)" : string.Empty;
            if (parts.Count == 1)
                return "DMG " + parts[0];
            return "DMG " + string.Join(" / ", parts.ToArray());
        }

        static void AppendAttackSlot(List<string> parts, int min, int max)
        {
            if (max <= 0 && min <= 0)
                return;
            parts.Add(string.Format("{0}-{1}", min, Mathf.Max(min, max)));
        }

        static void AccumulateDamage(int min, int max, ref int minOut, ref int maxOut)
        {
            if (max <= 0 && min <= 0)
                return;
            if (min < minOut)
                minOut = min;
            if (max > maxOut)
                maxOut = max;
        }

        public static List<string> GetCombatSpecialNotes(MobileTypes type)
        {
            List<string> notes = new List<string>();
            MobileEnemy mobile;
            if (!TryGetMobile(type, out mobile))
                return notes;

            if (mobile.CastsMagic || mobile.HasSpellAnimation)
                notes.Add("Spellcaster");
            if (mobile.HasRangedAttack1 || mobile.HasRangedAttack2 || mobile.PrefersRanged)
                notes.Add("Ranged");
            if (mobile.Behaviour == MobileBehaviour.Flying)
                notes.Add("Flight");

            switch (mobile.Affinity)
            {
                case MobileAffinity.Undead:
                    notes.Add("Undead");
                    break;
                case MobileAffinity.Daedra:
                    notes.Add("Daedra");
                    break;
                case MobileAffinity.Animal:
                    // Affinity alone is family context — skip as a "hazard".
                    break;
            }

            switch (type)
            {
                case MobileTypes.Werewolf:
                case MobileTypes.Wereboar:
                    notes.Add("Lycanthrope");
                    break;
            }

            DFCareer career = TryGetCareer(type);
            if (career != null)
            {
                // Offensive-leaning status: only surface when the foe itself is strongly tied
                // to poison / disease / paralysis via career flags (defensive CriticalWeakness
                // means THEY are vulnerable — not that they inflict it).
                if (career.Poison == DFCareer.Tolerance.Immune && career.Disease == DFCareer.Tolerance.Immune)
                {
                    // Many undead are immune to both; already tagged via Affinity.
                }
            }

            return notes;
        }

        public static string GetFamilyLabel(MobileTypes type)
        {
            DFCareer.EnemyGroups group = GetEnemyGroup(type);
            switch (group)
            {
                case DFCareer.EnemyGroups.Animals: return "Animals";
                case DFCareer.EnemyGroups.Humanoid: return "Humanoids";
                case DFCareer.EnemyGroups.Undead: return "Undead";
                case DFCareer.EnemyGroups.Daedra: return "Daedra";
                default:
                    if (IsClassEnemy(type))
                        return "Humanoids";
                    return "Creatures";
            }
        }

        public static string GetHabitatSummary(MobileTypes type)
        {
            MobileEnemy mobile;
            if (!TryGetMobile(type, out mobile))
                return "Habitat unknown";

            DFCareer.EnemyGroups group = GetEnemyGroup(type);
            switch (group)
            {
                case DFCareer.EnemyGroups.Animals:
                    return mobile.Behaviour == MobileBehaviour.Flying
                        ? "Wilderness skies and caves"
                        : "Wilderness, ruins, and sewers";
                case DFCareer.EnemyGroups.Undead:
                    return "Crypts, graveyards, and haunted halls";
                case DFCareer.EnemyGroups.Daedra:
                    return "Daedric sites and high-risk dungeons";
                case DFCareer.EnemyGroups.Humanoid:
                    return mobile.Behaviour == MobileBehaviour.Flying
                        ? "Open wilds and lofty lairs"
                        : "Towns, strongholds, and dungeons";
                default:
                    if (IsClassEnemy(type))
                        return "Settlements, roads, and hired posts";
                    return "Iliac Bay wilds and dungeons";
            }
        }

        public static string GetLootSoulSummary(MobileTypes type)
        {
            MobileEnemy mobile;
            if (!TryGetMobile(type, out mobile))
                return string.Empty;

            var parts = new List<string>(3);
            if (!string.IsNullOrEmpty(mobile.LootTableKey))
                parts.Add("Loot " + mobile.LootTableKey);
            if (mobile.SoulPts > 0)
                parts.Add("Soul " + mobile.SoulPts);
            if (mobile.MapChance > 0)
                parts.Add("May carry map");
            if (parts.Count == 0)
                parts.Add("Meagre corpse spoils");
            return string.Join(" / ", parts.ToArray());
        }

        /// <summary>
        /// Builds the 2-3 Combat Intel lines for the detail card based on progressive tier.
        /// </summary>
        public static void BuildCombatIntelLines(
            MobileTypes type,
            BestiaryStore.CombatIntelTier tier,
            out string line1,
            out string line2,
            out string line3)
        {
            line1 = string.Empty;
            line2 = string.Empty;
            line3 = string.Empty;

            if (tier == BestiaryStore.CombatIntelTier.Tier0)
            {
                line1 = GetFamilyLabel(type) + " / Field impression only";
                line2 = "Level: ???   HP: ???";
                line3 = "Vital signs locked - fight on";
                return;
            }

            // Tier 1+: Level + HP (exact DFU MinHealth–MaxHealth / class roll band)
            string levelPart;
            int level;
            bool levelScales;
            if (TryGetLevel(type, out level, out levelScales))
                levelPart = levelScales ? "Lv ~you" : ("Lv " + level);
            else
                levelPart = "Lv ???";

            string hpPart;
            int minHp, maxHp;
            string hpScale;
            if (TryGetHealthRange(type, out minHp, out maxHp, out hpScale))
            {
                if (hpScale != null)
                    hpPart = string.Format("HP {0}-{1} (scales)", minHp, maxHp);
                else
                    hpPart = string.Format("HP {0}-{1}", minHp, maxHp);
            }
            else
            {
                hpPart = "HP ???";
            }

            line1 = levelPart + " / " + hpPart;

            if (tier == BestiaryStore.CombatIntelTier.Tier1)
            {
                line2 = "Damage: ???";
                line3 = "Lethality still unknown";
                return;
            }

            // Tier 2+: Damage slots + special hazards
            string dmg = FormatAttackDamageSlots(type);
            line2 = string.IsNullOrEmpty(dmg)
                ? (IsClassEnemy(type) ? "DMG (weapon)" : "DMG ???")
                : dmg;

            List<string> specials = GetCombatSpecialNotes(type);
            if (specials.Count > 0)
                line3 = "Hazards: " + string.Join(", ", specials.ToArray());
            else if (tier >= BestiaryStore.CombatIntelTier.Tier4)
                line3 = GetHabitatSummary(type);
            else
                line3 = string.Empty;

            // Tier 4 mastery adds loot / soul / tactics on the third line when hazards fit.
            if (tier >= BestiaryStore.CombatIntelTier.Tier4)
            {
                string loot = GetLootSoulSummary(type);
                if (!string.IsNullOrEmpty(loot))
                {
                    if (string.IsNullOrEmpty(line3))
                        line3 = loot;
                    else
                        line3 = Truncate(line3 + " / " + loot, 56);
                }
            }
        }
    }
}
