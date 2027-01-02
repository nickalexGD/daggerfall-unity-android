// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Gold piece items must always become PlayerEntity.GoldPieces, never a backpack item.
    /// </summary>
    public static class GoldLootHelper
    {
        public static bool IsGoldPieces(DaggerfallUnityItem item)
        {
            return item != null && item.IsOfTemplate(ItemGroups.Currency, (int)Currency.Gold_pieces);
        }

        /// <summary>
        /// Adds a gold piece stack to the player's purse and removes it from its source collection.
        /// </summary>
        /// <returns>True if the item was gold and has been absorbed; false leaves the item untouched.</returns>
        public static bool TryAbsorbGoldPieces(DaggerfallUnityItem item, ItemCollection from)
        {
            if (!IsGoldPieces(item) || from == null || !from.Contains(item))
                return false;

            PlayerEntity player = GameManager.Instance != null ? GameManager.Instance.PlayerEntity : null;
            if (player == null)
                return false;

            player.GoldPieces += item.stackCount;
            from.RemoveItem(item);
            return true;
        }

        /// <summary>Absorbs every gold piece stack in a collection. Returns the total gold gained.</summary>
        public static int AbsorbAllGoldPieces(ItemCollection from)
        {
            if (from == null)
                return 0;

            int total = 0;
            for (int i = from.Count - 1; i >= 0; i--)
            {
                DaggerfallUnityItem item = from.GetItem(i);
                int amount = item != null ? item.stackCount : 0;
                if (TryAbsorbGoldPieces(item, from))
                    total += amount;
            }
            return total;
        }
    }
}
