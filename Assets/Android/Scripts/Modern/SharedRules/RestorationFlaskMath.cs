// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Restoration Flask charge / potency rules and the out-of-combat health regen cap.
    /// Pure integer math with no scene or settings access.
    /// </summary>
    public static class RestorationFlaskMath
    {
        public const int BaseMaxCharges = 3;
        public const int MaxChargeUpgrades = 5;
        public const int BaseHealPercent = 30;
        public const int HealPercentPerPotency = 5;
        public const int MaxPotencyUpgrades = 6;
        public const int OutOfCombatRegenCapPercent = 50;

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

        static int Clamp(int value, int min, int max)
        {
            return value < min ? min : (value > max ? max : value);
        }
    }
}
