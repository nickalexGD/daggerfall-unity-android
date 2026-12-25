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

        public static List<string> GetImmunityLabels(MobileTypes type)
        {
            return CollectToleranceLabels(type, DFCareer.Tolerance.Immune, "Immune");
        }

        public static List<string> GetResistanceLabels(MobileTypes type)
        {
            return CollectToleranceLabels(type, DFCareer.Tolerance.Resistant, "Resist");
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

        /// <summary>
        /// Compact mid-fight recall tag, max ~34 chars. Example: "Steel+ · Immune: Magic"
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
                string candidate = sb.ToString() + " · " + chip;
                if (candidate.Length <= 34)
                {
                    sb.Append(" · ").Append(chip);
                }
                else
                {
                    // Fall back to shorter form.
                    string shortChip = chip.Replace("Immune: ", "Imm:");
                    candidate = sb.ToString() + " · " + shortChip;
                    if (candidate.Length <= 34)
                        sb.Append(" · ").Append(shortChip);
                }
            }

            string result = sb.ToString();
            if (result.Length > 34)
                result = Truncate(result, 34);
            return result;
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
                sb.Append("Bring ").Append(FormatWeaponTier(metal)).Append(" weapons — lesser metal glances away.");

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
            if (max <= 1)
                return "…";
            return s.Substring(0, max - 1) + "…";
        }
    }
}
