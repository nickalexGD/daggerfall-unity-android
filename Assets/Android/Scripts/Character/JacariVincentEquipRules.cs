// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using DaggerfallConnect;
using DaggerfallWorkshop.Game.Items;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Jacari Vincent's 1H-swords-only duelist package cannot be expressed with
    /// <see cref="DFCareer.ProficiencyFlags"/> alone (Long Blade includes claymores /
    /// dai-katanas). This helper closes that gap at equip time.
    /// </summary>
    public static class JacariVincentEquipRules
    {
        public static bool MatchesOneHandedSwordsOnlyCareer(DFCareer career)
        {
            if (career == null)
                return false;

            bool forbidsAxes = career.IsProficiencyForbidden(DFCareer.ProficiencyFlags.Axes)
                || career.Axes == DFCareer.Proficiency.Forbidden;
            bool forbidsBlunt = career.IsProficiencyForbidden(DFCareer.ProficiencyFlags.BluntWeapons)
                || career.BluntWeapons == DFCareer.Proficiency.Forbidden;
            bool forbidsMissile = career.IsProficiencyForbidden(DFCareer.ProficiencyFlags.MissileWeapons)
                || career.MissileWeapons == DFCareer.Proficiency.Forbidden;
            bool allowsLongBlade = !career.IsProficiencyForbidden(DFCareer.ProficiencyFlags.LongBlades);
            bool forbidsPlate = (career.ForbiddenArmors & DFCareer.ArmorFlags.Plate) == DFCareer.ArmorFlags.Plate;
            bool forbidsAllShields =
                career.IsShieldForbidden(DFCareer.ShieldFlags.Buckler)
                && career.IsShieldForbidden(DFCareer.ShieldFlags.RoundShield)
                && career.IsShieldForbidden(DFCareer.ShieldFlags.KiteShield)
                && career.IsShieldForbidden(DFCareer.ShieldFlags.TowerShield);

            return forbidsAxes && forbidsBlunt && forbidsMissile && allowsLongBlade
                && forbidsPlate && forbidsAllShields;
        }

        public static bool IsTwoHandedLongBlade(DaggerfallUnityItem item)
        {
            if (item == null || item.ItemGroup != ItemGroups.Weapons)
                return false;

            int template = item.TemplateIndex;
            return template == (int)Weapons.Claymore || template == (int)Weapons.Dai_Katana;
        }

        /// <summary>
        /// True when this career forbids the item beyond classic proficiency/armor flags
        /// (currently: two-handed long blades for Jacari's 1H-swords-only package).
        /// </summary>
        public static bool IsExtraForbidden(DFCareer career, DaggerfallUnityItem item)
        {
            if (!MatchesOneHandedSwordsOnlyCareer(career))
                return false;
            return IsTwoHandedLongBlade(item);
        }

        public static bool IsLegalOneHandedBlade(DaggerfallUnityItem item)
        {
            if (item == null || item.ItemGroup != ItemGroups.Weapons)
                return false;
            if (ItemEquipTable.GetItemHands(item) == ItemHands.Both)
                return false;

            int skill = item.GetWeaponSkillUsed();
            return skill == (int)DFCareer.ProficiencyFlags.LongBlades
                || skill == (int)DFCareer.ProficiencyFlags.ShortBlades;
        }
    }
}
