// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Compact weapon/armor comparison card for inventory & shop windows.
    /// </summary>
    public class ModernItemComparisonPanel : MonoBehaviour
    {
        DaggerfallInventoryWindow bound;
        Panel card;
        TextLabel titleLabel;
        TextLabel bodyLabel;
        DaggerfallUnityItem lastItem;

        void Update()
        {
            if (DaggerfallUI.UIManager == null)
            {
                Teardown();
                return;
            }

            DaggerfallInventoryWindow inv = DaggerfallUI.UIManager.TopWindow as DaggerfallInventoryWindow;
            if (inv == null)
            {
                Teardown();
                return;
            }

            if (bound != inv)
            {
                Teardown();
                Bind(inv);
            }

            DaggerfallUnityItem item = GetHighlighted(inv);
            if (item == lastItem && card != null)
                return;
            lastItem = item;
            Refresh(item);
        }

        void Bind(DaggerfallInventoryWindow window)
        {
            bound = window;
            if (window.ModernNativePanel == null)
                return;

            card = new Panel
            {
                Position = new Vector2(218, 28),
                Size = new Vector2(98, 78),
                BackgroundColor = ModernMenuStyle.CardBg,
                Enabled = false
            };
            card.Outline.Enabled = true;
            card.Outline.Color = ModernMenuStyle.Gold;
            window.ModernNativePanel.Components.Add(card);

            titleLabel = ModernMenuStyle.Label(card, new Vector2(3, 2), "Compare", ModernMenuStyle.GoldSoft, 0.65f);
            bodyLabel = ModernMenuStyle.Label(card, new Vector2(3, 12), string.Empty, ModernMenuStyle.BodyText, 0.58f);
            bodyLabel.WrapText = true;
            bodyLabel.WrapWords = true;
            bodyLabel.MaxWidth = 92;
        }

        void Teardown()
        {
            if (card != null && bound != null && bound.ModernNativePanel != null)
                bound.ModernNativePanel.Components.Remove(card);
            card = null;
            titleLabel = null;
            bodyLabel = null;
            bound = null;
            lastItem = null;
        }

        static DaggerfallUnityItem GetHighlighted(DaggerfallInventoryWindow window)
        {
            ItemListScroller local = window.ModernLocalScroller;
            ItemListScroller remote = window.ModernRemoteScroller;
            if (remote != null && remote.Enabled && remote.SelectedItem != null && window.ModernHasRemoteItems)
            {
                // Prefer remote when it has a selection and is active
                if (remote.SelectedIndex >= 0)
                    return remote.SelectedItem;
            }
            if (local != null && local.SelectedItem != null)
                return local.SelectedItem;
            return null;
        }

        void Refresh(DaggerfallUnityItem item)
        {
            if (card == null)
                return;

            if (item == null
                || (item.ItemGroup != ItemGroups.Weapons && item.ItemGroup != ItemGroups.Armor))
            {
                card.Enabled = false;
                return;
            }

            var player = GameManager.Instance.PlayerEntity;
            if (player == null || player.ItemEquipTable == null)
            {
                card.Enabled = false;
                return;
            }

            EquipSlots slot = player.ItemEquipTable.GetEquipSlot(item);
            DaggerfallUnityItem equipped = player.ItemEquipTable.GetItem(slot);

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            titleLabel.Text = Truncate(item.LongName, 16);

            if (equipped == null)
                sb.AppendLine("vs Slot Empty");
            else
                sb.AppendLine("vs " + Truncate(equipped.LongName, 14));

            if (item.ItemGroup == ItemGroups.Weapons)
            {
                int cMin = item.GetBaseDamageMin() + item.GetWeaponMaterialModifier();
                int cMax = item.GetBaseDamageMax() + item.GetWeaponMaterialModifier();
                if (equipped != null && equipped.ItemGroup == ItemGroups.Weapons)
                {
                    int eMin = equipped.GetBaseDamageMin() + equipped.GetWeaponMaterialModifier();
                    int eMax = equipped.GetBaseDamageMax() + equipped.GetWeaponMaterialModifier();
                    sb.AppendLine(string.Format("Dmg {0}-{1} ({2})", cMin, cMax, DeltaPair(cMin - eMin, cMax - eMax)));
                }
                else
                {
                    sb.AppendLine(string.Format("Dmg {0}-{1} (+new)", cMin, cMax));
                }
            }
            else
            {
                int cAr = item.GetMaterialArmorValue();
                if (equipped != null && equipped.ItemGroup == ItemGroups.Armor)
                {
                    int eAr = equipped.GetMaterialArmorValue();
                    sb.AppendLine(string.Format("Armor {0} ({1})", cAr, Delta(cAr - eAr, true)));
                }
                else
                {
                    sb.AppendLine(string.Format("Armor {0} (+new)", cAr));
                }
            }

            float cWt = item.weightInKg * Mathf.Max(1, item.stackCount);
            if (equipped != null)
            {
                float eWt = equipped.weightInKg * Mathf.Max(1, equipped.stackCount);
                // Lower weight is better
                sb.AppendLine(string.Format("Wt {0:0.##}kg ({1})", cWt, Delta(eWt - cWt, true)));
            }
            else
            {
                sb.AppendLine(string.Format("Wt {0:0.##}kg", cWt));
            }

            if (equipped != null)
                sb.AppendLine(string.Format("Value {0} ({1})", item.value, Delta(item.value - equipped.value, true)));
            else
                sb.AppendLine(string.Format("Value {0}", item.value));

            string mat = MaterialName(item);
            if (!string.IsNullOrEmpty(mat))
                sb.AppendLine(mat);
            if (item.IsEnchanted)
                sb.AppendLine("* Enchanted");

            bodyLabel.Text = sb.ToString();
            // Tint body by overall score hint
            bodyLabel.TextColor = ModernMenuStyle.BodyText;
            card.Enabled = true;
        }

        static string MaterialName(DaggerfallUnityItem item)
        {
            try
            {
                if (item.ItemGroup == ItemGroups.Weapons)
                    return ((WeaponMaterialTypes)item.NativeMaterialValue).ToString().Replace('_', ' ');
                if (item.ItemGroup == ItemGroups.Armor)
                    return ((ArmorMaterialTypes)item.NativeMaterialValue).ToString().Replace('_', ' ');
            }
            catch { }
            return string.Empty;
        }

        static string Delta(float v, bool higherIsBetter)
        {
            float shown = higherIsBetter ? v : -v;
            if (Mathf.Abs(shown) < 0.001f)
                return "=";
            if (shown > 0)
                return string.Format("+{0:0.##}", shown);
            return string.Format("{0:0.##}", shown);
        }

        static string DeltaPair(int a, int b)
        {
            return string.Format("{0}/{1}", FormatSigned(a), FormatSigned(b));
        }

        static string FormatSigned(int v)
        {
            if (v > 0) return "+" + v;
            if (v < 0) return v.ToString();
            return "=";
        }

        static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s))
                return string.Empty;
            return s.Length <= max ? s : s.Substring(0, max - 1) + "...";
        }
    }
}
