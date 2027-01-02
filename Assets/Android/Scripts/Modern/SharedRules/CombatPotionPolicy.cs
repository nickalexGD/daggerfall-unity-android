// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Healing potions are an out-of-combat tool; the Restoration Flask covers combat healing.
    /// Cure, fatigue, magicka and buff potions are never blocked.
    /// </summary>
    public static class CombatPotionPolicy
    {
        public const string BlockedMessage = "You cannot drink healing potions in combat.";

        public static bool IsHealingPotionBlockedInCombat(bool isHealingPotion, bool inCombat)
        {
            return isHealingPotion && inCombat;
        }

        public static bool IsHealingPotionBlockedInCombat(DaggerfallUnityItem item, bool inCombat)
        {
            return inCombat && IsHealingPotion(item);
        }

        /// <summary>True for effects that restore health, directly or over time.</summary>
        public static bool IsHealingEffectKey(string effectKey)
        {
            return effectKey == HealHealth.EffectKey || effectKey == Regenerate.EffectKey;
        }

        public static bool IsHealingPotion(DaggerfallUnityItem item)
        {
            if (item == null || !item.IsPotion || item.PotionRecipeKey == 0 || GameManager.Instance == null)
                return false;

            EntityEffectBroker broker = GameManager.Instance.EntityEffectBroker;
            PotionRecipe recipe = broker != null ? broker.GetPotionRecipe(item.PotionRecipeKey) : null;
            if (recipe == null)
                return false;

            IEntityEffect main = broker.GetPotionRecipeEffect(recipe);
            if (main != null && IsHealingEffectKey(main.Key))
                return true;

            if (recipe.SecondaryEffects != null)
            {
                for (int i = 0; i < recipe.SecondaryEffects.Count; i++)
                {
                    if (IsHealingEffectKey(recipe.SecondaryEffects[i]))
                        return true;
                }
            }
            return false;
        }
    }
}
