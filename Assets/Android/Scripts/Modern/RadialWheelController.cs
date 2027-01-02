// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    public enum RadialSlotKind
    {
        Empty = 0,
        Weapon = 1,
        Spell = 2,
        Potion = 3,
        Light = 4,
        Waymark = 5,
    }

    public struct RadialSlot
    {
        public RadialSlotKind Kind;
        public string Label;
        public ulong ItemUid;
        public int SpellIndex;
    }

    /// <summary>
    /// Hold-Select/Back radial quick-slot wheel with soft time-slow.
    /// LB is Sprint-only (zero conflict). Short-tap Select/Back opens the Journal.
    /// Runs after InputManager so AndroidXboxGamepadAdapter button state is fresh.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class RadialWheelController : MonoBehaviour
    {
        public const int SlotCount = 8;
        public const float SlowScale = 0.25f;
        public const float StickSelectThreshold = 0.45f;
        /// <summary>Hold Select/Back at least this long before the radial opens; shorter releases open Journal.</summary>
        public const float HoldOpenSeconds = 0.35f;

        public static RadialWheelController Instance { get; private set; }
        public static bool IsOpen { get; private set; }
        public static int SelectedIndex { get; private set; }
        public static RadialSlot[] Slots { get; private set; }

        float savedTimeScale = 1f;
        bool slowed;
        bool populated;
        bool holdWasDown;
        bool openedThisHold;
        bool selectionMovedThisOpen;
        bool stickWasNeutralThisOpen;
        float holdSeconds;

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

        /// <summary>
        /// True while Select/Back is held for the radial/journal tap (or wheel is open) so NoteBook is suppressed.
        /// Owns Select whether or not the radial wheel setting is enabled — short tap opens Journal.
        /// D-Pad Down is flask / Rest — Select/Back is the conflict-free radial binding.
        /// </summary>
        public static bool SuppressNoteBookFromBack
        {
            get
            {
                return IsOpen
                    || AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxBack)
                    || (Instance != null && Instance.holdWasDown);
            }
        }

        /// <summary>Legacy alias — LB no longer opens the radial; always false so Sprint stays clean.</summary>
        public static bool SuppressRunFromLB
        {
            get { return false; }
        }

        void Update()
        {
            // Always watch Select/Back for short-tap Journal, even if radial wheel is disabled.
            bool radialEnabled = DaggerfallUnity.Settings != null
                && DaggerfallUnity.Settings.EnableRadialWheel;

            if (!radialEnabled)
            {
                CloseWheel(activate: false);
                // Fall through — short-tap Journal still works without the wheel.
            }

            // While a menu is open, don't steal Select — but finish a pending short-tap
            // release if the press began in gameplay.
            bool uiBlocking = GameManager.IsGamePaused
                || (DaggerfallUI.UIManager != null
                    && DaggerfallUI.UIManager.WindowCount > 0
                    && !(DaggerfallUI.UIManager.TopWindow is DaggerfallHUD));

            if (!populated && GameManager.Instance != null && GameManager.Instance.PlayerEntity != null)
            {
                AutoPopulate();
                populated = true;
            }

            // Hold Select/Back — LB is Sprint-only with zero radial conflict
            bool held = AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxBack)
                || AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxBack);
            if (held && !uiBlocking)
            {
                if (!holdWasDown)
                {
                    holdWasDown = true;
                    holdSeconds = 0f;
                    openedThisHold = false;
                }

                holdSeconds += Time.unscaledDeltaTime;
                if (radialEnabled && !IsOpen && !openedThisHold && holdSeconds >= HoldOpenSeconds)
                {
                    OpenWheel();
                    openedThisHold = true;
                }

                if (IsOpen)
                    UpdateSelectionFromStick();
            }
            else
            {
                if (holdWasDown)
                {
                    if (IsOpen)
                    {
                        // Only activate if the stick actually moved onto a slice this hold
                        CloseWheel(activate: selectionMovedThisOpen);
                    }
                    else if (!openedThisHold && !uiBlocking)
                    {
                        // Short tap: open Journal (NoteBook was suppressed while Back held)
                        OpenJournalFromTap();
                    }
                }

                holdWasDown = false;
                openedThisHold = false;
                holdSeconds = 0f;
            }
        }

        void OpenJournalFromTap()
        {
            if (DaggerfallUI.UIManager == null)
                return;
            // Consume so map Flip / classic NoteBook cannot race the same Select edge.
            AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxBack);
            DaggerfallUI.UIManager.PushWindow(new ModernChronicleWindow(DaggerfallUI.UIManager));
        }

        void OpenWheel()
        {
            IsOpen = true;
            selectionMovedThisOpen = false;
            float threshSq = StickSelectThreshold * StickSelectThreshold;
            stickWasNeutralThisOpen =
                AndroidXboxGamepadAdapter.RightStick.sqrMagnitude < threshSq
                && AndroidXboxGamepadAdapter.LeftStick.sqrMagnitude < threshSq;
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
            float threshSq = StickSelectThreshold * StickSelectThreshold;

            Vector2 right = AndroidXboxGamepadAdapter.RightStick;
            Vector2 left = AndroidXboxGamepadAdapter.LeftStick;
            bool rightActive = right.sqrMagnitude >= threshSq;
            bool leftActive = left.sqrMagnitude >= threshSq;

            if (!rightActive && !leftActive)
            {
                stickWasNeutralThisOpen = true;
                return;
            }

            Vector2 stick;
            if (rightActive)
            {
                stick = right;
            }
            else if (stickWasNeutralThisOpen)
            {
                stick = left;
            }
            else
            {
                return;
            }

            float angle = Mathf.Atan2(stick.x, stick.y);
            if (angle < 0f) angle += Mathf.PI * 2f;
            int index = Mathf.FloorToInt((angle / (Mathf.PI * 2f)) * SlotCount + 0.5f) % SlotCount;
            SelectedIndex = index;
            selectionMovedThisOpen = true;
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
                        }
                        break;
                    }
                case RadialSlotKind.Spell:
                    {
                        EffectBundleSettings[] spells = player.GetSpells();
                        if (spells != null && slot.SpellIndex >= 0 && slot.SpellIndex < spells.Length && effects != null)
                        {
                            effects.SetEquippedSpellFromSettings(spells[slot.SpellIndex]);
                            if (GameManager.Instance.PlayerSpellCasting == null
                                || !GameManager.Instance.PlayerSpellCasting.IsPlayingAnim)
                            {
                                effects.TryInstantCastEquippedSpell();
                            }
                        }
                        break;
                    }
                case RadialSlotKind.Potion:
                    {
                        DaggerfallUnityItem potion = FindItemByUid(player.Items, slot.ItemUid);
                        if (potion != null && potion.IsPotion && effects != null)
                        {
                            if (CombatPotionPolicy.TryBlock(potion, false))
                                return;
                            effects.DrinkPotion(potion);
                            player.Items.RemoveOne(potion);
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
                        }
                        break;
                    }
                case RadialSlotKind.Waymark:
                    {
                        if (DungeonWayfindingController.Instance != null)
                            DungeonWayfindingController.Instance.TryPlaceMarker();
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
                if (slot >= 3) break;
            }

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

            if (slot < SlotCount
                && GameManager.Instance != null
                && GameManager.Instance.IsPlayerInsideDungeon
                && DungeonWayfindingController.IsFeatureEnabled())
            {
                Slots[slot++] = new RadialSlot
                {
                    Kind = RadialSlotKind.Waymark,
                    Label = "Floor Mark",
                };
            }
        }

        void RefreshLabels()
        {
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

        public bool PinSpell(int spellIndex, out int slotIndex)
        {
            slotIndex = -1;
            var player = GameManager.Instance != null ? GameManager.Instance.PlayerEntity : null;
            if (player == null || Slots == null)
                return false;

            EffectBundleSettings[] spells = player.GetSpells();
            if (spells == null || spellIndex < 0 || spellIndex >= spells.Length)
                return false;

            int target = -1;
            for (int i = 0; i < SlotCount; i++)
            {
                if (Slots[i].Kind == RadialSlotKind.Empty)
                {
                    target = i;
                    break;
                }
            }
            if (target < 0 && SelectedIndex >= 0 && SelectedIndex < SlotCount)
                target = SelectedIndex;
            if (target < 0)
            {
                for (int i = 0; i < SlotCount; i++)
                {
                    if (Slots[i].Kind == RadialSlotKind.Spell)
                    {
                        target = i;
                        break;
                    }
                }
            }
            if (target < 0)
                target = 0;

            Slots[target] = new RadialSlot
            {
                Kind = RadialSlotKind.Spell,
                Label = spells[spellIndex].Name,
                SpellIndex = spellIndex,
            };
            slotIndex = target;
            SelectedIndex = target;
            return true;
        }
    }
}
