// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Restoration Flask charge / potency / pacing rules and the out-of-combat health regen cap.
    /// Pure math with no scene or settings access.
    /// </summary>
    public static class RestorationFlaskMath
    {
        public const int BaseMaxCharges = 3;
        public const int MaxChargeUpgrades = 5;
        public const int BaseHealPercent = 35;
        public const int HealPercentPerPotency = 10;
        public const int MaxPotencyUpgrades = 5;
        public const int MaxTotalUpgrades = MaxChargeUpgrades + MaxPotencyUpgrades;
        public const int OutOfCombatRegenCapPercent = 50;

        /// <summary>D-Pad Down held at least this long opens Rest on release; shorter releases drink.</summary>
        public const float RestHoldSeconds = 0.35f;

        /// <summary>First player level at which upgrades may appear; one more unlocks per level after it.</summary>
        public const int FirstUpgradeLevel = 4;

        public const float DungeonChestUpgradeChance = 0.006f;
        public const float BossUpgradeChance = 0.06f;
        public const float MajorQuestUpgradeChance = 0.5f;

        public static int GetMaxCharges(int chargeUpgrades)
        {
            return BaseMaxCharges + Clamp(chargeUpgrades, 0, MaxChargeUpgrades);
        }

        public static int GetHealPercent(int potencyUpgrades)
        {
            return BaseHealPercent + HealPercentPerPotency * Clamp(potencyUpgrades, 0, MaxPotencyUpgrades);
        }

        /// <summary>Health restored by one sip, never past max health and at least 1 when hurt.</summary>
        public static int GetHealAmount(int currentHealth, int maxHealth, int potencyUpgrades)
        {
            if (maxHealth <= 0 || currentHealth <= 0 || currentHealth >= maxHealth)
                return 0;
            int heal = Math.Max(1, maxHealth * GetHealPercent(potencyUpgrades) / 100);
            return Math.Min(heal, maxHealth - currentHealth);
        }

        /// <summary>A sip is refused, keeping the charge, when empty, dead or already at full health.</summary>
        public static bool TryConsumeCharge(ref int charges, int currentHealth, int maxHealth)
        {
            if (charges <= 0 || currentHealth <= 0 || currentHealth >= maxHealth)
                return false;
            charges--;
            return true;
        }

        public static int AddCharges(int charges, int amount, int chargeUpgrades)
        {
            return Clamp(charges + Math.Max(0, amount), 0, GetMaxCharges(chargeUpgrades));
        }

        public static int GetOutOfCombatRegenCap(int maxHealth)
        {
            return Math.Max(0, maxHealth) * OutOfCombatRegenCapPercent / 100;
        }

        /// <summary>
        /// Health after a passive regen tick. Stops at the cap, never lowers health already above
        /// it, and does nothing in combat or when dead.
        /// </summary>
        public static int ApplyOutOfCombatRegen(int currentHealth, int maxHealth, int amount, bool inCombat)
        {
            int cap = GetOutOfCombatRegenCap(maxHealth);
            if (inCombat || amount <= 0 || currentHealth <= 0 || currentHealth >= cap)
                return currentHealth;
            return Math.Min(cap, currentHealth + amount);
        }

        /// <summary>
        /// Total upgrades a character of this level may have found. Level 4 unlocks the first and
        /// level 13 the last, so both tracks finish around level 12-15.
        /// </summary>
        public static int GetUpgradeAllowance(int playerLevel)
        {
            return Clamp(playerLevel - FirstUpgradeLevel + 1, 0, MaxTotalUpgrades);
        }

        /// <summary>Upgrade chance for a turned-in contract; Tier I-II never award one.</summary>
        public static float GetContractUpgradeChance(int threatTier)
        {
            if (threatTier >= ContractThreatTier.Legendary) return 0.25f;
            if (threatTier == ContractThreatTier.Deadly) return 0.18f;
            if (threatTier == ContractThreatTier.Perilous) return 0.12f;
            return 0f;
        }

        public static bool IsRestHold(float heldSeconds)
        {
            return heldSeconds >= RestHoldSeconds;
        }

        static int Clamp(int value, int min, int max)
        {
            return value < min ? min : (value > max ? max : value);
        }
    }
}
