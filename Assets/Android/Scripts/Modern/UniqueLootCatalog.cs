// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using DaggerfallWorkshop.Game.Items;
using ItemWeapons = DaggerfallWorkshop.Game.Items.Weapons;

namespace DaggerfallWorkshop.Game
{
    public enum UniqueWeaponEffect
    {
        None = 0,
        FrostbiteEdge,
        CinderBrand,
        SpellweaverReturn,
        DesertWind,
        Gravebreaker,
        DawnsMercy,
        ArterialCut,
        BloodDebt,
        NoblesWhisper,
        StormArc,
    }

    public enum UniqueArmorBonus
    {
        None = 0,
        SpellResistance,
        FatigueRegen,
        MagickaPool,
        FireResist,
        FrostResist,
        ShockResist,
        UndeadWard,
        CritStrike,
        MoveSpeed,
        HealthRegen,
        PoisonResist,
        Stealth,
        ReputationFavor,
        CarryWeight,
        MagicAbsorb,
        NightSight,
        ShieldBash,
        Bargain,
        StaminaBurst,
        ArcaneFocus,
        BladeWard,
        DesertStride,
        TideLuck,
        Oathbound,
    }

    public struct UniqueWeaponDef
    {
        public string Id;
        public string DisplayName;
        public string Flavor;
        public Weapons Template;
        public WeaponMaterialTypes Material;
        public UniqueWeaponEffect Effect;
        public string SpriteResource; // Resources path without extension
        public float ParticleR, ParticleG, ParticleB;
    }

    public struct UniqueArmorDef
    {
        public string Id;
        public string DisplayName;
        public string Flavor;
        public ItemGroups Group;
        public int TemplateIndex;
        public ArmorMaterialTypes ArmorMaterial; // ignored for jewellery/clothing
        public UniqueArmorBonus Bonus;
        public int BonusMagnitude;
    }

    /// <summary>
    /// Static catalog of Phase 3 legendary long blades and named armor/trinkets.
    /// All ten blades use Long Blade skill templates so Expertise in Long Blade applies.
    /// </summary>
    public static class UniqueLootCatalog
    {
        public const string EnchantKey = "ModernUniqueLoot";

        public static readonly UniqueWeaponDef[] Weapons = new UniqueWeaponDef[]
        {
            W("winters_oath", "Winter's Oath", "Frostbite Edge: cold bite and a brief chill.",
                ItemWeapons.Longsword, WeaponMaterialTypes.Silver, UniqueWeaponEffect.FrostbiteEdge, 0.55f, 0.82f, 1f),
            W("ashblade_of_wayrest", "Ashblade of Wayrest", "Cinder Brand: a short burning DoT.",
                ItemWeapons.Broadsword, WeaponMaterialTypes.Dwarven, UniqueWeaponEffect.CinderBrand, 1f, 0.45f, 0.15f),
            W("vespers_edge", "Vesper's Edge", "Spellweaver's Return: modest Magicka on hit.",
                ItemWeapons.Longsword, WeaponMaterialTypes.Mithril, UniqueWeaponEffect.SpellweaverReturn, 0.7f, 0.35f, 0.95f),
            W("siroccos_bite", "Sirocco's Bite", "Desert Wind: snappier cadence and Fatigue on hit.",
                ItemWeapons.Saber, WeaponMaterialTypes.Dwarven, UniqueWeaponEffect.DesertWind, 0.95f, 0.75f, 0.35f),
            W("barrow_warden", "Barrow-Warden", "Gravebreaker: stagger plus undead bane.",
                ItemWeapons.Claymore, WeaponMaterialTypes.Mithril, UniqueWeaponEffect.Gravebreaker, 0.75f, 0.85f, 0.7f),
            W("vigil_of_saint_pelin", "Vigil of Saint Pelin", "Dawn's Mercy: undead bane; heal on kill.",
                ItemWeapons.Longsword, WeaponMaterialTypes.Adamantium, UniqueWeaponEffect.DawnsMercy, 1f, 0.92f, 0.55f),
            W("crimson_vow", "Crimson Vow", "Arterial cut: crit chance and bleed DoT.",
                ItemWeapons.Katana, WeaponMaterialTypes.Adamantium, UniqueWeaponEffect.ArterialCut, 0.95f, 0.2f, 0.25f),
            W("oathbreaker", "Oathbreaker", "Blood Debt: life-siphon with fatigue cost.",
                ItemWeapons.Claymore, WeaponMaterialTypes.Ebony, UniqueWeaponEffect.BloodDebt, 0.45f, 0.15f, 0.2f),
            W("court_of_venom", "Court of Venom", "Noble's Whisper: brisk thrusts and poison DoT.",
                ItemWeapons.Longsword, WeaponMaterialTypes.Mithril, UniqueWeaponEffect.NoblesWhisper, 0.45f, 0.9f, 0.35f),
            W("tempests_reckoning", "Tempest's Reckoning", "Storm Arc: charged swings shock nearby foes.",
                ItemWeapons.Broadsword, WeaponMaterialTypes.Ebony, UniqueWeaponEffect.StormArc, 0.35f, 0.85f, 1f),
        };

        public static readonly UniqueArmorDef[] Armors = new UniqueArmorDef[]
        {
            A("helm_of_iliac_watch", "Helm of the Iliac Watch", "+Spell Resistance", ItemGroups.Armor, (int)Armor.Helm, ArmorMaterialTypes.Steel, UniqueArmorBonus.SpellResistance, 8),
            A("cuirass_of_wayrest_debt", "Cuirass of Wayrest Debt", "+Fire Resist", ItemGroups.Armor, (int)Armor.Cuirass, ArmorMaterialTypes.Dwarven, UniqueArmorBonus.FireResist, 12),
            A("gauntlets_of_quiet_knives", "Gauntlets of Quiet Knives", "+Crit Strike", ItemGroups.Armor, (int)Armor.Gauntlets, ArmorMaterialTypes.Elven, UniqueArmorBonus.CritStrike, 6),
            A("greaves_of_the_long_road", "Greaves of the Long Road", "+Move Speed", ItemGroups.Armor, (int)Armor.Greaves, ArmorMaterialTypes.Steel, UniqueArmorBonus.MoveSpeed, 5),
            A("boots_of_salt_and_sand", "Boots of Salt and Sand", "Desert stride — fatigue while running", ItemGroups.Armor, (int)Armor.Boots, ArmorMaterialTypes.Mithril, UniqueArmorBonus.DesertStride, 8),
            A("buckler_of_broken_oaths", "Buckler of Broken Oaths", "Shield bash stagger", ItemGroups.Armor, (int)Armor.Buckler, ArmorMaterialTypes.Adamantium, UniqueArmorBonus.ShieldBash, 10),
            A("round_of_saint_pelin", "Round of Saint Pelin", "+Undead Ward", ItemGroups.Armor, (int)Armor.Round_Shield, ArmorMaterialTypes.Silver, UniqueArmorBonus.UndeadWard, 10),
            A("kite_of_the_pale_ledger", "Kite of the Pale Ledger", "+Blade Ward", ItemGroups.Armor, (int)Armor.Kite_Shield, ArmorMaterialTypes.Ebony, UniqueArmorBonus.BladeWard, 8),
            A("cloak_of_harbor_fog", "Cloak of Harbor Fog", "+Stealth", ItemGroups.MensClothing, (int)MensClothing.Casual_cloak, ArmorMaterialTypes.None, UniqueArmorBonus.Stealth, 7),
            A("formal_cloak_of_venom_court", "Cloak of the Venom Court", "+Poison Resist", ItemGroups.MensClothing, (int)MensClothing.Formal_cloak, ArmorMaterialTypes.None, UniqueArmorBonus.PoisonResist, 12),
            A("ring_of_vesper_ink", "Ring of Vesper Ink", "+Magicka Pool", ItemGroups.Jewellery, (int)Jewellery.Ring, ArmorMaterialTypes.None, UniqueArmorBonus.MagickaPool, 15),
            A("ring_of_crimson_pact", "Ring of the Crimson Pact", "+Health Regen", ItemGroups.Jewellery, (int)Jewellery.Ring, ArmorMaterialTypes.None, UniqueArmorBonus.HealthRegen, 4),
            A("amulet_of_ash_crowned", "Amulet of the Ash-Crowned", "+Fire Resist", ItemGroups.Jewellery, (int)Jewellery.Amulet, ArmorMaterialTypes.None, UniqueArmorBonus.FireResist, 10),
            A("amulet_of_hollow_vigil", "Amulet of the Hollow Vigil", "+Undead Ward", ItemGroups.Jewellery, (int)Jewellery.Amulet, ArmorMaterialTypes.None, UniqueArmorBonus.UndeadWard, 8),
            A("torc_of_tempest_claim", "Torc of Tempest Claim", "+Shock Resist", ItemGroups.Jewellery, (int)Jewellery.Torc, ArmorMaterialTypes.None, UniqueArmorBonus.ShockResist, 12),
            A("bracer_of_barrow_dust", "Bracer of Barrow Dust", "+Frost Resist", ItemGroups.Jewellery, (int)Jewellery.Bracer, ArmorMaterialTypes.None, UniqueArmorBonus.FrostResist, 10),
            A("bracelet_of_red_pact", "Bracelet of the Red Pact", "+Stamina Burst", ItemGroups.Jewellery, (int)Jewellery.Bracelet, ArmorMaterialTypes.None, UniqueArmorBonus.StaminaBurst, 6),
            A("mark_of_silent_spire", "Mark of the Silent Spire", "+Arcane Focus", ItemGroups.Jewellery, (int)Jewellery.Mark, ArmorMaterialTypes.None, UniqueArmorBonus.ArcaneFocus, 8),
            A("cloth_amulet_of_tide_luck", "Cloth Amulet of Tide Luck", "+Tide Luck (gold finds)", ItemGroups.Jewellery, (int)Jewellery.Cloth_amulet, ArmorMaterialTypes.None, UniqueArmorBonus.TideLuck, 5),
            A("pauldron_left_oathbound", "Left Pauldron, Oathbound", "+Oathbound resolve", ItemGroups.Armor, (int)Armor.Left_Pauldron, ArmorMaterialTypes.Adamantium, UniqueArmorBonus.Oathbound, 6),
            A("pauldron_right_ledger", "Right Pauldron of the Ledger", "+Reputation Favor", ItemGroups.Armor, (int)Armor.Right_Pauldron, ArmorMaterialTypes.Mithril, UniqueArmorBonus.ReputationFavor, 5),
            A("helm_of_night_courier", "Helm of the Night Courier", "+Night Sight", ItemGroups.Armor, (int)Armor.Helm, ArmorMaterialTypes.Elven, UniqueArmorBonus.NightSight, 1),
            A("cuirass_of_carry_toll", "Cuirass of the Carry Toll", "+Carry Weight", ItemGroups.Armor, (int)Armor.Cuirass, ArmorMaterialTypes.Steel, UniqueArmorBonus.CarryWeight, 20),
            A("gauntlets_of_fair_coin", "Gauntlets of Fair Coin", "+Bargain", ItemGroups.Armor, (int)Armor.Gauntlets, ArmorMaterialTypes.Silver, UniqueArmorBonus.Bargain, 8),
        };

        static readonly Dictionary<string, UniqueWeaponDef> weaponById = BuildWeaponIndex();
        static readonly Dictionary<string, UniqueArmorDef> armorById = BuildArmorIndex();

        public static bool TryGetWeapon(string id, out UniqueWeaponDef def)
        {
            return weaponById.TryGetValue(id, out def);
        }

        public static bool TryGetArmor(string id, out UniqueArmorDef def)
        {
            return armorById.TryGetValue(id, out def);
        }

        public static string GetWeaponId(DaggerfallUnityItem item)
        {
            if (item == null || item.customMagic == null)
                return null;
            for (int i = 0; i < item.customMagic.Length; i++)
            {
                if (item.customMagic[i].EffectKey == EnchantKey && !string.IsNullOrEmpty(item.customMagic[i].CustomParam)
                    && item.customMagic[i].CustomParam.StartsWith("w:"))
                    return item.customMagic[i].CustomParam.Substring(2);
            }
            return null;
        }

        public static string GetArmorId(DaggerfallUnityItem item)
        {
            if (item == null || item.customMagic == null)
                return null;
            for (int i = 0; i < item.customMagic.Length; i++)
            {
                if (item.customMagic[i].EffectKey == EnchantKey && !string.IsNullOrEmpty(item.customMagic[i].CustomParam)
                    && item.customMagic[i].CustomParam.StartsWith("a:"))
                    return item.customMagic[i].CustomParam.Substring(2);
            }
            return null;
        }

        public static bool IsUniqueWeapon(DaggerfallUnityItem item)
        {
            return !string.IsNullOrEmpty(GetWeaponId(item));
        }

        static UniqueWeaponDef W(string id, string name, string flavor, ItemWeapons template, WeaponMaterialTypes mat, UniqueWeaponEffect effect, float r, float g, float b)
        {
            return new UniqueWeaponDef
            {
                Id = id,
                DisplayName = name,
                Flavor = flavor,
                Template = template,
                Material = mat,
                Effect = effect,
                SpriteResource = "CustomWeapons/" + id,
                ParticleR = r,
                ParticleG = g,
                ParticleB = b,
            };
        }

        static UniqueArmorDef A(string id, string name, string flavor, ItemGroups group, int template, ArmorMaterialTypes mat, UniqueArmorBonus bonus, int mag)
        {
            return new UniqueArmorDef
            {
                Id = id,
                DisplayName = name,
                Flavor = flavor,
                Group = group,
                TemplateIndex = template,
                ArmorMaterial = mat,
                Bonus = bonus,
                BonusMagnitude = mag,
            };
        }

        static Dictionary<string, UniqueWeaponDef> BuildWeaponIndex()
        {
            var d = new Dictionary<string, UniqueWeaponDef>(Weapons.Length);
            for (int i = 0; i < Weapons.Length; i++)
                d[Weapons[i].Id] = Weapons[i];
            return d;
        }

        static Dictionary<string, UniqueArmorDef> BuildArmorIndex()
        {
            var d = new Dictionary<string, UniqueArmorDef>(Armors.Length);
            for (int i = 0; i < Armors.Length; i++)
                d[Armors[i].Id] = Armors[i];
            return d;
        }
    }
}
