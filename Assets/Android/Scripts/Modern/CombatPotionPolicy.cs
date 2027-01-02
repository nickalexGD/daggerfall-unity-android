// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Health potions cannot be drunk mid-fight; the Restoration Flask covers that role.
    /// Every other potion stays usable.
    /// </summary>
    public static class CombatPotionPolicy
    {
        public const string BlockedMessage =
            "Cannot drink healing potions in combat — use your Restoration Flask.";

        /// <summary>
        /// True when any effect of the potion restores health. Checked by effect rather than name
        /// so Purification (which also heals) and modded recipes are covered.
        /// </summary>
        public static bool IsHealingPotion(DaggerfallUnityItem item)
        {
            if (item == null || !item.IsPotion || item.PotionRecipeKey == 0
                || GameManager.Instance == null || GameManager.Instance.EntityEffectBroker == null)
                return false;

            EntityEffectBroker broker = GameManager.Instance.EntityEffectBroker;
            PotionRecipe recipe = broker.GetPotionRecipe(item.PotionRecipeKey);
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

        public static bool IsHealingPotionBlockedInCombat(bool isHealingPotion, bool inCombat)
        {
            return isHealingPotion && inCombat;
        }

        public static bool IsHealingPotionBlockedInCombat(DaggerfallUnityItem item, bool inCombat)
        {
            return inCombat && IsHealingPotion(item);
        }

        /// <summary>
        /// Call before drinking. Returns true, after telling the player why, when the potion must
        /// not be drunk or consumed.
        /// </summary>
        /// <param name="item">Potion about to be used.</param>
        /// <param name="inMenu">Use a message box: HUD text is hidden behind an open window.</param>
        public static bool TryBlock(DaggerfallUnityItem item, bool inMenu)
        {
            if (!IsHealingPotionBlockedInCombat(item, PlayerCombatState.IsInCombat))
                return false;

            if (inMenu)
                DaggerfallUI.MessageBox(BlockedMessage, true);
            else
                DaggerfallUI.AddHUDText(BlockedMessage);
            return true;
        }

        /// <summary>True for effects that restore health, directly or over time.</summary>
        public static bool IsHealingEffectKey(string effectKey)
        {
            return effectKey == HealHealth.EffectKey || effectKey == Regenerate.EffectKey;
        }
    }
}
