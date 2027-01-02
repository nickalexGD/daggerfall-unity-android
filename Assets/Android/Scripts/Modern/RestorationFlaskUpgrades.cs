// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;

namespace DaggerfallWorkshop.Game
{
    public enum FlaskUpgradeKind
    {
        /// <summary>Flask Vessel: +1 maximum charge.</summary>
        Capacity = 0,
        /// <summary>Alchemical Essence: +10% max health per drink.</summary>
        Potency = 1,
    }

    /// <summary>
    /// Flask Vessel / Alchemical Essence items and the places they are handed out.
    /// Items are tagged through customMagic like unique loot, so they serialize with vanilla saves.
    /// </summary>
    public static class RestorationFlaskUpgrades
    {
        const string EnchantKey = "ModernFlaskUpgrade";
        const string VesselParam = "vessel";
        const string EssenceParam = "essence";
        const int UpgradeItemValue = 400;

        public static DaggerfallUnityItem CreateItem(FlaskUpgradeKind kind)
        {
            // Never use Glass_Bottle here: DFU treats that template as a drinkable potion.
            bool vessel = kind == FlaskUpgradeKind.Capacity;
            DaggerfallUnityItem item = ItemBuilder.CreateItem(
                ItemGroups.UselessItems1,
                vessel ? (int)UselessItems1.Glass_Jar : (int)UselessItems1.Decanter);
            if (item == null)
                return null;

            item.shortName = vessel ? "Flask Vessel" : "Alchemical Essence";
            item.value = UpgradeItemValue;
            item.customMagic = new CustomEnchantment[]
            {
                new CustomEnchantment { EffectKey = EnchantKey, CustomParam = vessel ? VesselParam : EssenceParam }
            };
            item.IdentifyItem();
            return item;
        }

        public static bool TryGetKind(DaggerfallUnityItem item, out FlaskUpgradeKind kind)
        {
            kind = FlaskUpgradeKind.Capacity;
            if (item == null || item.customMagic == null)
                return false;
            for (int i = 0; i < item.customMagic.Length; i++)
            {
                if (item.customMagic[i].EffectKey != EnchantKey)
                    continue;
                kind = item.customMagic[i].CustomParam == EssenceParam
                    ? FlaskUpgradeKind.Potency
                    : FlaskUpgradeKind.Capacity;
                return true;
            }
            return false;
        }

        /// <summary>Apply an upgrade to the flask and announce it.</summary>
        public static bool Apply(FlaskUpgradeKind kind)
        {
            if (!RestorationFlaskStore.TryUpgrade(kind))
                return false;

            ModernQuestToast.Show(kind == FlaskUpgradeKind.Capacity
                ? "Restoration Flask Upgraded: " + RestorationFlaskStore.MaxCharges + " Charges"
                : "Restoration Flask Potency: " + RestorationFlaskStore.PotencyPercent + "% HP");
            if (DaggerfallUI.Instance != null)
                DaggerfallUI.Instance.PlayOneShot(SoundClips.MakePotion);
            return true;
        }

        /// <summary>
        /// Handle "Use" on an upgrade item. Returns true when the item is an upgrade, whether or
        /// not it could be applied, so the caller stops processing it.
        /// </summary>
        public static bool TryUseItem(DaggerfallUnityItem item, ItemCollection collection)
        {
            FlaskUpgradeKind kind;
            if (!TryGetKind(item, out kind))
                return false;

            if (!RestorationFlaskStore.CanUpgrade(kind))
            {
                DaggerfallUI.MessageBox("Your Restoration Flask cannot be improved this way any further.");
                return true;
            }

            if (collection != null)
                collection.RemoveItem(item);
            Apply(kind);
            return true;
        }

        /// <summary>Consume every applicable upgrade the player is carrying.</summary>
        public static void ApplyCarriedUpgrades(PlayerEntity player)
        {
            if (player == null || player.Items == null)
                return;
            for (int i = player.Items.Count - 1; i >= 0; i--)
            {
                DaggerfallUnityItem item = player.Items.GetItem(i);
                FlaskUpgradeKind kind;
                if (!TryGetKind(item, out kind) || !RestorationFlaskStore.CanUpgrade(kind))
                    continue;
                player.Items.RemoveItem(item);
                Apply(kind);
            }
        }

        /// <summary>Level-gated roll; picks a track that still has room.</summary>
        static bool TryRoll(float chance, out FlaskUpgradeKind kind)
        {
            kind = FlaskUpgradeKind.Capacity;
            if (chance <= 0f || Random.value >= chance)
                return false;

            PlayerEntity player = GameManager.Instance != null ? GameManager.Instance.PlayerEntity : null;
            if (player == null
                || RestorationFlaskStore.TotalUpgrades >= RestorationFlaskMath.GetUpgradeAllowance(player.Level))
                return false;

            bool capacity = RestorationFlaskStore.CanUpgrade(FlaskUpgradeKind.Capacity);
            bool potency = RestorationFlaskStore.CanUpgrade(FlaskUpgradeKind.Potency);
            if (!capacity && !potency)
                return false;
            if (capacity && potency)
                kind = Random.value < 0.5f ? FlaskUpgradeKind.Capacity : FlaskUpgradeKind.Potency;
            else
                kind = capacity ? FlaskUpgradeKind.Capacity : FlaskUpgradeKind.Potency;
            return true;
        }

        static void TryAddToLoot(ItemCollection items, float chance)
        {
            FlaskUpgradeKind kind;
            if (items == null || !TryRoll(chance, out kind))
                return;
            DaggerfallUnityItem item = CreateItem(kind);
            if (item != null)
                items.AddItem(item);
        }

        /// <summary>Called for each random treasure container generated inside a dungeon.</summary>
        public static void OnDungeonTreasureGenerated(ItemCollection items)
        {
            TryAddToLoot(items, RestorationFlaskMath.DungeonChestUpgradeChance);
        }

        /// <summary>Called when a high-tier boss dies, after its corpse container is filled.</summary>
        public static void OnBossSlain(ItemCollection corpseItems)
        {
            TryAddToLoot(corpseItems, RestorationFlaskMath.BossUpgradeChance);
        }

        /// <summary>Bonus upgrade for Tier III-V contract turn-ins, applied immediately.</summary>
        public static void TryGrantContractBonus(int threatTier)
        {
            FlaskUpgradeKind kind;
            if (TryRoll(RestorationFlaskMath.GetContractUpgradeChance(threatTier), out kind))
                Apply(kind);
        }

        /// <summary>Bonus upgrade for custom questline endings that bestow a title, applied immediately.</summary>
        public static void TryGrantMajorQuestBonus()
        {
            FlaskUpgradeKind kind;
            if (TryRoll(RestorationFlaskMath.MajorQuestUpgradeChance, out kind))
                Apply(kind);
        }
    }
}
