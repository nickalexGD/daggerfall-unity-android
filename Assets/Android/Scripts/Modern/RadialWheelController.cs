// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.Entity;

namespace DaggerfallWorkshop.Game
{
    public enum RadialSlotKind
    {
        Empty = 0,
        Weapon = 1,
        Spell = 2,
        Potion = 3,
        Light = 4,
    }

    public struct RadialSlot
    {
        public RadialSlotKind Kind;
        public string Label;
        public ulong ItemUid;
        public int SpellIndex;
    }

    /// <summary>
    /// Hold-LB radial quick-slot wheel with soft time-slow.
    /// </summary>
    public class RadialWheelController : MonoBehaviour
    {
        public const int SlotCount = 8;
        public const float SlowScale = 0.25f;
        public const float StickSelectThreshold = 0.45f;

        public static RadialWheelController Instance { get; private set; }
        public static bool IsOpen { get; private set; }
        public static int SelectedIndex { get; private set; }
        public static RadialSlot[] Slots { get; private set; }

        float savedTimeScale = 1f;
        bool slowed;
        bool populated;

        void Awake()
        {
            Instance = this;
            Slots = new RadialSlot[SlotCount];
            SelectedIndex = 0;
        }

        void OnDestroy()
        {
            CloseWheel(activate: false);
            if (Instance == this)
                Instance = null;
        }

        public static bool SuppressRunFromLB
        {
            get
            {
                return DaggerfallUnity.Settings != null
                    && DaggerfallUnity.Settings.EnableRadialWheel
                    && (IsOpen || AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxLB));
            }
        }

        void Update()
        {
            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableRadialWheel)
            {
                CloseWheel(activate: false);
                return;
            }

            if (GameManager.IsGamePaused)
            {
                CloseWheel(activate: false);
                return;
            }

            if (!populated && GameManager.Instance != null && GameManager.Instance.PlayerEntity != null)
            {
                AutoPopulate();
                populated = true;
            }

            bool lb = AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxLB);
            if (lb && !IsOpen)
                OpenWheel();
            else if (!lb && IsOpen)
                CloseWheel(activate: true);

            if (!IsOpen)
                return;

            UpdateSelectionFromStick();
        }

        void OpenWheel()
        {
            IsOpen = true;
            if (!slowed && !GameManager.IsGamePaused)
            {
                savedTimeScale = Time.timeScale > 0.001f ? Time.timeScale : 1f;
                Time.timeScale = SlowScale;
                slowed = true;
            }
            RefreshLabels();
        }

        void CloseWheel(bool activate)
        {
            if (IsOpen && activate)
                ActivateSelected();

            IsOpen = false;
            if (slowed)
            {
                slowed = false;
                if (!GameManager.IsGamePaused)
                    Time.timeScale = savedTimeScale > 0.001f ? savedTimeScale : 1f;
            }
        }

        void UpdateSelectionFromStick()
        {
            Vector2 stick = AndroidXboxGamepadAdapter.RightStick;
            if (stick.sqrMagnitude < StickSelectThreshold * StickSelectThreshold)
                stick = AndroidXboxGamepadAdapter.LeftStick;
            if (stick.sqrMagnitude < StickSelectThreshold * StickSelectThreshold)
                return;

            float angle = Mathf.Atan2(stick.x, stick.y); // 0 = up
            if (angle < 0f) angle += Mathf.PI * 2f;
            // Map to 8 slices (0 at top, clockwise)
            int index = Mathf.FloorToInt((angle / (Mathf.PI * 2f)) * SlotCount + 0.5f) % SlotCount;
            SelectedIndex = index;
        }

        void ActivateSelected()
        {
            if (SelectedIndex < 0 || SelectedIndex >= SlotCount)
                return;
            RadialSlot slot = Slots[SelectedIndex];
            if (slot.Kind == RadialSlotKind.Empty)
                return;

            var player = GameManager.Instance.PlayerEntity;
            var effects = GameManager.Instance.PlayerEffectManager;
            if (player == null)
                return;

            switch (slot.Kind)
            {
                case RadialSlotKind.Weapon:
                    {
                        DaggerfallUnityItem item = FindItemByUid(player.Items, slot.ItemUid);
                        if (item != null)
                        {
                            player.ItemEquipTable.EquipItem(item, true);
                            if (GameManager.Instance.WeaponManager != null && GameManager.Instance.WeaponManager.Sheathed)
                                GameManager.Instance.WeaponManager.ToggleSheath();
                            DaggerfallUI.AddHUDText(item.LongName);
                        }
                        break;
                    }
                case RadialSlotKind.Spell:
                    {
                        EffectBundleSettings[] spells = player.GetSpells();
                        if (spells != null && slot.SpellIndex >= 0 && slot.SpellIndex < spells.Length && effects != null)
                        {
                            effects.SetEquippedSpellFromSettings(spells[slot.SpellIndex]);
                            var bundle = new EntityEffectBundle(spells[slot.SpellIndex], GameManager.Instance.PlayerEntityBehaviour);
                            effects.SetReadySpell(bundle);
                            DaggerfallUI.AddHUDText(spells[slot.SpellIndex].Name);
                        }
                        break;
                    }
                case RadialSlotKind.Potion:
                    {
                        DaggerfallUnityItem potion = FindItemByUid(player.Items, slot.ItemUid);
                        if (potion != null && potion.IsPotion && effects != null)
                        {
                            effects.DrinkPotion(potion);
                            player.Items.RemoveOne(potion);
                            DaggerfallUI.AddHUDText("Potion used");
                            AutoPopulate();
                        }
                        break;
                    }
                case RadialSlotKind.Light:
                    {
                        DaggerfallUnityItem light = FindItemByUid(player.Items, slot.ItemUid);
                        if (light != null && light.IsLightSource)
                        {
                            if (player.LightSource != null && player.LightSource.UID == light.UID)
                                player.LightSource = null;
                            else
                                player.LightSource = light;
                            DaggerfallUI.AddHUDText(player.LightSource != null ? light.LongName : "Light extinguished");
                        }
                        break;
                    }
            }

            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        static DaggerfallUnityItem FindItemByUid(ItemCollection items, ulong uid)
        {
            if (items == null || uid == 0)
                return null;
            for (int i = 0; i < items.Count; i++)
            {
                DaggerfallUnityItem item = items.GetItem(i);
                if (item != null && item.UID == uid)
                    return item;
            }
            return null;
        }

        public void AutoPopulate()
        {
            for (int i = 0; i < SlotCount; i++)
                Slots[i] = default(RadialSlot);

            var player = GameManager.Instance != null ? GameManager.Instance.PlayerEntity : null;
            if (player == null)
                return;

            int slot = 0;

            // Equipped / inventory weapons
            DaggerfallUnityItem right = player.ItemEquipTable.GetItem(EquipSlots.RightHand);
            if (right != null && right.ItemGroup == ItemGroups.Weapons && slot < SlotCount)
                Slots[slot++] = MakeWeapon(right);

            DaggerfallUnityItem left = player.ItemEquipTable.GetItem(EquipSlots.LeftHand);
            if (left != null && left.ItemGroup == ItemGroups.Weapons && slot < SlotCount)
                Slots[slot++] = MakeWeapon(left);

            for (int i = 0; i < player.Items.Count && slot < SlotCount; i++)
            {
                DaggerfallUnityItem item = player.Items.GetItem(i);
                if (item == null || item.ItemGroup != ItemGroups.Weapons)
                    continue;
                if (right != null && item.UID == right.UID) continue;
                if (left != null && item.UID == left.UID) continue;
                if (item.IsOfTemplate(ItemGroups.Weapons, (int)Weapons.Arrow)) continue;
                Slots[slot++] = MakeWeapon(item);
                if (slot >= 3) break; // leave room for spells/potions/light
            }

            // Spells
            EffectBundleSettings[] spells = player.GetSpells();
            if (spells != null)
            {
                for (int i = 0; i < spells.Length && slot < SlotCount; i++)
                {
                    Slots[slot++] = new RadialSlot
                    {
                        Kind = RadialSlotKind.Spell,
                        Label = spells[i].Name,
                        SpellIndex = i,
                    };
                    if (i >= 2) break;
                }
            }

            // Potions
            for (int i = 0; i < player.Items.Count && slot < SlotCount; i++)
            {
                DaggerfallUnityItem item = player.Items.GetItem(i);
                if (item != null && item.IsPotion)
                {
                    Slots[slot++] = new RadialSlot
                    {
                        Kind = RadialSlotKind.Potion,
                        Label = item.LongName,
                        ItemUid = item.UID,
                    };
                    break;
                }
            }

            // Light source
            for (int i = 0; i < player.Items.Count && slot < SlotCount; i++)
            {
                DaggerfallUnityItem item = player.Items.GetItem(i);
                if (item != null && item.IsLightSource && item.currentCondition > 0)
                {
                    Slots[slot++] = new RadialSlot
                    {
                        Kind = RadialSlotKind.Light,
                        Label = item.LongName,
                        ItemUid = item.UID,
                    };
                    break;
                }
            }
        }

        void RefreshLabels()
        {
            // Labels already stored; re-resolve missing items
            AutoPopulate();
        }

        static RadialSlot MakeWeapon(DaggerfallUnityItem item)
        {
            return new RadialSlot
            {
                Kind = RadialSlotKind.Weapon,
                Label = item.LongName,
                ItemUid = item.UID,
            };
        }
    }
}
