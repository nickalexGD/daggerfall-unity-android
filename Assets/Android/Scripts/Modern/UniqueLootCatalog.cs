// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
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
        // Wave 2 — 10 new unique blades
        HollowLament,
        Wyrmdream,
        Starfall,
        Shrinebreaker,
        HeirsLegacy,
        DirenniArcana,
        BladesDiscipline,
        GlassCut,
        KingsRequiem,
        Moonclaw,
        // Dragon-Speaker Lineage climax blade
        Oathscale,
        // Vincent Dragon-Pact — 1H Oathblade (legal for Jacari's 1H-swords-only package)
        Oathblade,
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
        // Vincent Dragon-Pact — Chain/Leather spellsword cuirass (legal for No-Plate)
        VincentOathMail,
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

            // Quest rewards (5)
            W("lament_of_the_hollow_king", "Lament of the Hollow King",
                "Hollow Lament: +25% damage vs undead; killing an undead restores 4 Magicka.",
                ItemWeapons.Longsword, WeaponMaterialTypes.Ebony, UniqueWeaponEffect.HollowLament, 0.55f, 0.45f, 0.7f),
            W("wyrmdream_fang", "Wyrmdream Fang",
                "Wyrmdream: frost DoT 2/tick for 3 s and 20% chance to stagger.",
                ItemWeapons.Katana, WeaponMaterialTypes.Mithril, UniqueWeaponEffect.Wyrmdream, 0.55f, 0.82f, 1f),
            W("starfall_saber", "Starfall Saber",
                "Starfall: 15% chance on hit to release a star burst (5-10 shock).",
                ItemWeapons.Saber, WeaponMaterialTypes.Elven, UniqueWeaponEffect.Starfall, 0.85f, 0.95f, 0.55f),
            W("shrinebreakers_broadsword", "Shrinebreaker's Broadsword",
                "Shrinebreaker: +20% damage vs Daedra/cult casters; kills restore 6 Fatigue.",
                ItemWeapons.Broadsword, WeaponMaterialTypes.Dwarven, UniqueWeaponEffect.Shrinebreaker, 0.95f, 0.78f, 0.52f),
            W("heirs_legacy", "Heir's Legacy",
                "Heir's Legacy: +5% crit chance; +1 damage per 3 player levels (cap +6).",
                ItemWeapons.Longsword, WeaponMaterialTypes.Steel, UniqueWeaponEffect.HeirsLegacy, 0.9f, 0.9f, 0.92f),

            // Fixed dungeon finds (5) — excluded from random drop pool
            W("direnni_thorn", "Direnni Thorn",
                "Direnni Arcana: hits restore 2-5 Magicka; +5% spell absorption while equipped.",
                ItemWeapons.Longsword, WeaponMaterialTypes.Elven, UniqueWeaponEffect.DirenniArcana, 0.72f, 0.9f, 0.55f),
            W("sentinel_of_the_blades", "Sentinel of the Blades",
                "Blades' Discipline: +10% swing speed; +8% crit chance.",
                ItemWeapons.Katana, WeaponMaterialTypes.Adamantium, UniqueWeaponEffect.BladesDiscipline, 0.9f, 0.95f, 0.78f),
            W("glass_court_fang", "Glass Court Fang",
                "Glass Cut: ignores a portion of armour; 10% chance to cause bleeding.",
                ItemWeapons.Katana, WeaponMaterialTypes.Mithril, UniqueWeaponEffect.GlassCut, 0.75f, 0.9f, 1f),
            W("requiem_of_lysandus", "Requiem of Lysandus",
                "King's Requiem: +20% damage vs undead; on kill, 25% chance to fear nearby undead.",
                ItemWeapons.Broadsword, WeaponMaterialTypes.Adamantium, UniqueWeaponEffect.KingsRequiem, 0.85f, 0.9f, 0.7f),
            W("khajiit_moonclaw", "Khajiiti Moonclaw",
                "Moonclaw: at night +15% damage and hits restore 3 Fatigue.",
                ItemWeapons.Saber, WeaponMaterialTypes.Dwarven, UniqueWeaponEffect.Moonclaw, 0.95f, 0.75f, 0.4f),

            // Dragon-Speaker Lineage climax — one-handed Long Blade only
            W("oathscale_edge", "Oathscale Edge",
                "Oathscale: hits restore 2-4 Magicka; +15% damage vs Dragonlings; brief cinder DoT.",
                ItemWeapons.Longsword, WeaponMaterialTypes.Ebony, UniqueWeaponEffect.Oathscale, 0.95f, 0.55f, 0.2f),

            // Vincent Dragon-Pact — 1H duelist longsword (Katana template stays one-handed)
            W("oathblade_of_house_vincent", "Oathblade of House Vincent",
                "Oathblade: refined dueling cadence; covenant fire on hit; Magicka return.",
                ItemWeapons.Katana, WeaponMaterialTypes.Mithril, UniqueWeaponEffect.Oathblade, 0.95f, 0.45f, 0.18f),
        };

        /// <summary>Ids that must only come from quests or fixed dungeons — never the 4% random pool.</summary>
        public static readonly string[] ExclusiveSourceWeaponIds = new string[]
        {
            "lament_of_the_hollow_king", "wyrmdream_fang", "starfall_saber",
            "shrinebreakers_broadsword", "heirs_legacy",
            "direnni_thorn", "sentinel_of_the_blades", "glass_court_fang",
            "requiem_of_lysandus", "khajiit_moonclaw",
            "oathscale_edge",
            "oathblade_of_house_vincent",
        };

        public static bool IsExclusiveSourceWeapon(string id)
        {
            if (string.IsNullOrEmpty(id))
                return false;
            for (int i = 0; i < ExclusiveSourceWeaponIds.Length; i++)
            {
                if (ExclusiveSourceWeaponIds[i] == id)
                    return true;
            }
            return false;
        }

        /// <summary>Resources path for animated base-class long blades (non-unique).</summary>
        public static bool TryGetBaseWeaponSprite(Weapons template, out string resourcePath)
        {
            switch (template)
            {
                case ItemWeapons.Broadsword:
                    resourcePath = "CustomWeapons/base_broadsword";
                    return true;
                case ItemWeapons.Longsword:
                    resourcePath = "CustomWeapons/base_longsword";
                    return true;
                case ItemWeapons.Saber:
                    resourcePath = "CustomWeapons/base_saber";
                    return true;
                case ItemWeapons.Katana:
                    resourcePath = "CustomWeapons/base_katana";
                    return true;
                default:
                    resourcePath = null;
                    return false;
            }
        }

        public static Color GetMaterialTint(WeaponMaterialTypes material)
        {
            switch (material)
            {
                case WeaponMaterialTypes.Iron: return new Color(0.70f, 0.68f, 0.66f, 1f);
                case WeaponMaterialTypes.Steel: return Color.white;
                case WeaponMaterialTypes.Silver: return new Color(0.93f, 0.97f, 1.00f, 1f);
                case WeaponMaterialTypes.Elven: return new Color(0.80f, 0.92f, 0.74f, 1f);
                case WeaponMaterialTypes.Dwarven: return new Color(0.95f, 0.78f, 0.52f, 1f);
                case WeaponMaterialTypes.Mithril: return new Color(0.72f, 0.84f, 1.00f, 1f);
                case WeaponMaterialTypes.Adamantium: return new Color(0.90f, 0.95f, 0.78f, 1f);
                case WeaponMaterialTypes.Ebony: return new Color(0.42f, 0.40f, 0.48f, 1f);
                case WeaponMaterialTypes.Orcish: return new Color(0.62f, 0.72f, 0.56f, 1f);
                case WeaponMaterialTypes.Daedric: return new Color(0.85f, 0.42f, 0.38f, 1f);
                default: return Color.white;
            }
        }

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
            // Vincent Dragon-Pact — Chain cuirass (no Plate; legal for Jacari)
            A("vincent_oath_mail", "Vincent Oath-Mail",
                "Arcane ward woven into Chain — Scale-Ward's twin for a shieldless spellsword.",
                ItemGroups.Armor, (int)Armor.Cuirass, ArmorMaterialTypes.Chain, UniqueArmorBonus.VincentOathMail, 10),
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
