// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Gold piece stacks belong on <see cref="PlayerEntity.GoldPieces"/>, never in the player's
    /// item collection (where they surface under Clothing &amp; Misc and cannot be spent).
    /// </summary>
    public static class GoldLootHelper
    {
        public static bool IsGoldPieces(DaggerfallUnityItem item)
        {
            return item != null && item.IsOfTemplate(ItemGroups.Currency, (int)Currency.Gold_pieces);
        }

        /// <summary>
        /// Moves a gold stack out of <paramref name="from"/> and into the player's currency.
        /// Returns false, changing nothing, when the item is not gold.
        /// </summary>
        public static bool TryAbsorbGoldPieces(DaggerfallUnityItem item, ItemCollection from, PlayerEntity player, out int amount)
        {
            amount = 0;
            if (player == null || !IsGoldPieces(item))
                return false;

            amount = item.stackCount > 0 ? item.stackCount : 0;
            player.GoldPieces += amount;
            if (from != null)
                from.RemoveItem(item);
            return true;
        }

        /// <summary>Absorbs every gold stack in <paramref name="from"/>; other items are untouched.</summary>
        public static int AbsorbAllGoldPieces(ItemCollection from, PlayerEntity player)
        {
            if (from == null || player == null)
                return 0;

            int total = 0;
            for (int i = from.Count - 1; i >= 0; i--)
            {
                int amount;
                if (TryAbsorbGoldPieces(from.GetItem(i), from, player, out amount))
                    total += amount;
            }
            return total;
        }
    }
}
