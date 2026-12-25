// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Quick "Send to Wagon" for inventory — moves the highlighted non-equipped item
    /// into PlayerEntity.WagonItems when the player owns a Small_cart and wagon access is allowed.
    /// </summary>
    public static class WagonQuickTransfer
    {
        public static bool OwnsWagon(PlayerEntity pe)
        {
            return pe != null && pe.Items != null
                && pe.Items.Contains(ItemGroups.Transportation, (int)Transportation.Small_cart);
        }

        public static bool CanAccessWagon(DaggerfallInventoryWindow window)
        {
            if (window == null || GameManager.Instance == null)
                return false;
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            if (!OwnsWagon(pe))
                return false;

            // Mirror DaggerfallInventoryWindow.WagonButton_OnMouseClick restrictions.
            if (GameManager.Instance.PlayerEnterExit != null
                && GameManager.Instance.PlayerEnterExit.IsPlayerInsideDungeon
                && !window.ModernDungeonWagonAccessAllowed)
                return false;

            return true;
        }

        /// <summary>
        /// Attempts to send a local inventory item to the wagon.
        /// Returns false with a toast/message when blocked.
        /// </summary>
        public static bool TrySendToWagon(DaggerfallInventoryWindow window, DaggerfallUnityItem item)
        {
            if (window == null || item == null)
                return false;

            PlayerEntity pe = GameManager.Instance != null ? GameManager.Instance.PlayerEntity : null;
            if (pe == null)
                return false;

            if (!OwnsWagon(pe))
            {
                DaggerfallUI.MessageBox(TextManager.Instance.GetLocalizedText("noWagon"));
                return false;
            }

            if (GameManager.Instance.PlayerEnterExit != null
                && GameManager.Instance.PlayerEnterExit.IsPlayerInsideDungeon
                && !window.ModernDungeonWagonAccessAllowed)
            {
                DaggerfallUI.MessageBox(TextManager.Instance.GetLocalizedText("exitTooFar"));
                return false;
            }

            if (item.IsEquipped)
            {
                ModernQuestToast.Show("Unequip item before sending to Wagon");
                return false;
            }

            if (item.ItemGroup == ItemGroups.Transportation)
            {
                ModernQuestToast.Show("Cannot send horse or cart to Wagon");
                return false;
            }

            if (item.IsSummoned)
            {
                DaggerfallUI.MessageBox(TextManager.Instance.GetLocalizedText("cannotRemoveItem"));
                return false;
            }

            return window.ModernTrySendToWagon(item);
        }
    }
}
