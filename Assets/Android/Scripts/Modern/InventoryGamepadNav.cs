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
    /// Cursor-free inventory / shop grid navigation for Xbox-style gamepads.
    /// Driven from DaggerfallInventoryWindow.Update via a thin hook.
    /// </summary>
    public static class InventoryGamepadNav
    {
        public static bool SuppressVirtualCursor { get; private set; }

        const float StickRepeatDelay = 0.28f;
        const float StickRepeatRate = 0.09f;
        const float StickDeadzone = 0.55f;
        const float TriggerEdge = 0.45f;

        static float nextNavTime;
        static int heldDx;
        static int heldDy;
        static bool prevLeftTrigger;
        static bool prevRightTrigger;
        static bool focusRemote;
        static Panel compareStrip;
        static TextLabel compareLabel;
        static Button sendToWagonBtn;
        static Panel legendBar;
        static TextLabel legendLabel;
        static DaggerfallInventoryWindow boundWindow;
        static bool seededForBoundWindow;

        public static void Tick(DaggerfallInventoryWindow window)
        {
            if (window == null || DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableInventoryGridNav)
            {
                SuppressVirtualCursor = false;
                return;
            }

            // Touch mode: let direct taps scroll/click without gamepad focus fighting
            if (AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity)
            {
                SuppressVirtualCursor = false;
                HideCompare(window);
                // Still show SystemsQoL Send-to-Wagon for touch users.
                ItemListScroller touchLocal = window.ModernLocalScroller;
                UpdateSendToWagonButton(window, touchLocal != null ? touchLocal.SelectedItem : null, true);
                return;
            }

            if (!AndroidXboxGamepadAdapter.IsGamepadConnected && !AndroidXboxGamepadAdapter.HasRecentGamepadActivity)
            {
                SuppressVirtualCursor = false;
                HideCompare(window);
                ItemListScroller idleLocal = window.ModernLocalScroller;
                UpdateSendToWagonButton(window, idleLocal != null ? idleLocal.SelectedItem : null, true);
                return;
            }

            ItemListScroller local = window.ModernLocalScroller;
            ItemListScroller remote = window.ModernRemoteScroller;
            if (local == null)
            {
                SuppressVirtualCursor = false;
                return;
            }

            SuppressVirtualCursor = true;
            local.SelectionHighlightEnabled = true;
            if (remote != null)
                remote.SelectionHighlightEnabled = true;

            if (boundWindow != window)
            {
                boundWindow = window;
                seededForBoundWindow = false;
                focusRemote = window.ModernHasRemoteItems && remote != null && remote.Items != null && remote.Items.Count > 0;
            }

            // Seed SelectedIndex=0 on push when grid nav is on
            if (!seededForBoundWindow)
            {
                if (local.Items != null && local.Items.Count > 0)
                    local.SelectedIndex = 0;
                if (remote != null && remote.Items != null && remote.Items.Count > 0)
                    remote.SelectedIndex = 0;
                seededForBoundWindow = true;
            }

            // Ensure a valid selection exists on the focused pane
            ItemListScroller focused = GetFocused(window, local, remote);
            if (focused.SelectedIndex < 0 && focused.Items != null && focused.Items.Count > 0)
                focused.SelectedIndex = 0;

            HandleColumnSwitch(window, local, remote);
            HandleTabCycle(window);
            HandleGridNavigate(window, local, remote, focused);
            HandleActions(window, local, remote, focused);
            UpdateCompareStrip(window, focused != null ? focused.SelectedItem : null);
            UpdateSendToWagonButton(window, focused != null ? focused.SelectedItem : null, focused == local);
            UpdateLegend(window, focused == local);
        }

        public static void OnWindowClose()
        {
            SuppressVirtualCursor = false;
            focusRemote = false;
            nextNavTime = 0f;
            heldDx = heldDy = 0;
            prevLeftTrigger = prevRightTrigger = false;
            boundWindow = null;
            seededForBoundWindow = false;
            if (compareStrip != null)
                compareStrip.Enabled = false;
            if (sendToWagonBtn != null)
                sendToWagonBtn.Enabled = false;
            if (legendBar != null)
                legendBar.Enabled = false;
            legendBar = null;
            legendLabel = null;
        }

        static ItemListScroller GetFocused(DaggerfallInventoryWindow window, ItemListScroller local, ItemListScroller remote)
        {
            bool remoteOk = remote != null && remote.Enabled && remote.Items != null && window.ModernHasRemoteItems;
            if (!remoteOk)
                focusRemote = false;
            return (focusRemote && remoteOk) ? remote : local;
        }

        static void HandleColumnSwitch(DaggerfallInventoryWindow window, ItemListScroller local, ItemListScroller remote)
        {
            bool remoteOk = remote != null && remote.Enabled && window.ModernHasRemoteItems;
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxLB))
            {
                focusRemote = false;
                if (local.SelectedIndex < 0 && local.Items != null && local.Items.Count > 0)
                    local.SelectedIndex = 0;
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB) && remoteOk)
            {
                focusRemote = true;
                if (remote.SelectedIndex < 0 && remote.Items != null && remote.Items.Count > 0)
                    remote.SelectedIndex = 0;
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
        }

        static void HandleTabCycle(DaggerfallInventoryWindow window)
        {
            bool lt = AndroidXboxGamepadAdapter.LeftTrigger >= TriggerEdge;
            bool rt = AndroidXboxGamepadAdapter.RightTrigger >= TriggerEdge;

            if (lt && !prevLeftTrigger)
            {
                window.ModernCycleTab(-1);
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
            else if (rt && !prevRightTrigger)
            {
                window.ModernCycleTab(1);
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }

            prevLeftTrigger = lt;
            prevRightTrigger = rt;
        }

        static void HandleGridNavigate(DaggerfallInventoryWindow window, ItemListScroller local, ItemListScroller remote, ItemListScroller focused)
        {
            if (focused == null)
                return;

            int dx = 0;
            int dy = 0;

            // D-pad and stick share the same initial-delay + repeat-rate hold-to-repeat path.
            // ItemListScroller.Navigate: positive dy moves down a row — stick up must be dy = -1.
            int rawDx = 0;
            int rawDy = 0;
            if (AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadLeft)) rawDx = -1;
            else if (AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadRight)) rawDx = 1;
            if (AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadUp)) rawDy = -1;
            else if (AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadDown)) rawDy = 1;

            Vector2 stick = AndroidXboxGamepadAdapter.LeftStick;
            if (rawDx == 0)
            {
                if (stick.x <= -StickDeadzone) rawDx = -1;
                else if (stick.x >= StickDeadzone) rawDx = 1;
            }
            if (rawDy == 0)
            {
                if (stick.y >= StickDeadzone) rawDy = -1;
                else if (stick.y <= -StickDeadzone) rawDy = 1;
            }

            float now = Time.unscaledTime;
            if (rawDx != 0 || rawDy != 0)
            {
                if (rawDx != heldDx || rawDy != heldDy)
                {
                    heldDx = rawDx;
                    heldDy = rawDy;
                    nextNavTime = now + StickRepeatDelay;
                    dx = rawDx;
                    dy = rawDy;
                }
                else if (now >= nextNavTime)
                {
                    nextNavTime = now + StickRepeatRate;
                    dx = rawDx;
                    dy = rawDy;
                }
            }
            else
            {
                heldDx = heldDy = 0;
            }

            if (dx != 0 || dy != 0)
            {
                if (focused.Navigate(dx, dy))
                {
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                }
                else if (dx != 0)
                {
                    // Cross from player inventory into loot/ground (and back) at the grid edge
                    bool remoteOk = remote != null && remote.Enabled && window.ModernHasRemoteItems
                        && remote.Items != null && remote.Items.Count > 0;
                    if (dx > 0 && focused == local && remoteOk)
                    {
                        focusRemote = true;
                        if (remote.SelectedIndex < 0)
                            remote.SelectedIndex = 0;
                        DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                    }
                    else if (dx < 0 && focused == remote)
                    {
                        focusRemote = false;
                        if (local.SelectedIndex < 0 && local.Items != null && local.Items.Count > 0)
                            local.SelectedIndex = 0;
                        DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                    }
                }
            }
        }

        static void HandleActions(DaggerfallInventoryWindow window, ItemListScroller local, ItemListScroller remote, ItemListScroller focused)
        {
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB))
            {
                // AllowCancel is false on inventory; one B path closes and consumes so Escape/back cannot double-fire.
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxB);
                if (InputManager.Instance != null)
                    InputManager.Instance.ConsumeBackButton();
                window.ModernCloseWindow();
                return;
            }

            DaggerfallUnityItem item = focused != null ? focused.SelectedItem : null;
            bool isLocal = focused == local;

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA) && item != null)
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxA);
                window.ModernActivateItem(item, isLocal);
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxX))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxX);
                if (!isLocal)
                    window.ModernLootAll();
                else if (item != null)
                    window.ModernDropItem(item);
            }

            // Sell Junk (Y) — trade sell mode only
            var trade = window as DaggerfallTradeWindow;
            if (trade != null && AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY))
            {
                trade.ModernSellJunk();
                return;
            }

            // Send to Wagon (Y) — inventory only, when player owns a cart and access is allowed
            if (trade == null
                && AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY)
                && item != null
                && isLocal)
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxY);
                WagonQuickTransfer.TrySendToWagon(window, item);
            }
        }

        static void UpdateCompareStrip(DaggerfallInventoryWindow window, DaggerfallUnityItem highlighted)
        {
            if (!DaggerfallUnity.Settings.EnableGearStatCompare)
            {
                HideCompare(window);
                return;
            }

            EnsureCompareStrip(window);

            string text;
            Color tint;
            if (!InventoryGearCompare.TryBuildCompareText(highlighted, out text, out tint))
            {
                compareStrip.Enabled = false;
                return;
            }

            compareStrip.Enabled = true;
            compareLabel.Text = text;
            compareLabel.TextColor = tint;
        }

        static void EnsureCompareStrip(DaggerfallInventoryWindow window)
        {
            if (compareStrip != null)
                return;

            compareStrip = new Panel
            {
                Position = new Vector2(4, 176),
                Size = new Vector2(210, 12),
                BackgroundColor = new Color(0.02f, 0.04f, 0.08f, 0.82f)
            };
            compareLabel = new TextLabel
            {
                Position = new Vector2(3, 1),
                Size = new Vector2(204, 10),
                TextScale = 0.65f,
                TextColor = new Color(0.92f, 0.94f, 0.88f),
                ShadowColor = Color.clear,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            compareStrip.Components.Add(compareLabel);
            window.ModernNativePanel.Components.Add(compareStrip);
            compareStrip.Enabled = false;
        }

        static void HideCompare(DaggerfallInventoryWindow window)
        {
            if (compareStrip != null)
                compareStrip.Enabled = false;
        }

        static void UpdateSendToWagonButton(DaggerfallInventoryWindow window, DaggerfallUnityItem item, bool isLocal)
        {
            EnsureSendToWagonButton(window);
            if (sendToWagonBtn == null)
                return;

            bool show = WagonQuickTransfer.CanAccessWagon(window)
                && isLocal
                && item != null
                && !item.IsEquipped
                && item.ItemGroup != ItemGroups.Transportation;
            sendToWagonBtn.Enabled = show;
        }

        static void EnsureSendToWagonButton(DaggerfallInventoryWindow window)
        {
            if (sendToWagonBtn != null || window == null || window.ModernNativePanel == null)
                return;

            sendToWagonBtn = DaggerfallUI.AddButton(new Rect(216, 176, 100, 12), window.ModernNativePanel);
            sendToWagonBtn.BackgroundColor = new Color(0.12f, 0.14f, 0.1f, 0.9f);
            sendToWagonBtn.Outline.Enabled = true;
            sendToWagonBtn.Outline.Color = new Color(0xC9 / 255f, 0xA4 / 255f, 0x5C / 255f, 1f);
            sendToWagonBtn.Label.Text = "Send to Wagon";
            sendToWagonBtn.Label.TextColor = new Color(0.98f, 0.9f, 0.55f, 1f);
            sendToWagonBtn.Label.ShadowColor = Color.clear;
            sendToWagonBtn.Label.TextScale = 0.6f;
            sendToWagonBtn.OnMouseClick += (s, p) =>
            {
                ItemListScroller local = window.ModernLocalScroller;
                DaggerfallUnityItem selected = local != null ? local.SelectedItem : null;
                if (selected != null)
                    WagonQuickTransfer.TrySendToWagon(window, selected);
            };
            sendToWagonBtn.Enabled = false;
        }

        static void UpdateLegend(DaggerfallInventoryWindow window, bool localFocused)
        {
            EnsureLegend(window);
            if (legendBar == null || legendLabel == null)
                return;

            legendBar.Enabled = true;
            bool lootOpen = window.ModernHasRemoteItems;
            string xAction = localFocused ? "X Drop" : "X Loot All";
            if (!lootOpen && localFocused)
                xAction = "X Drop";
            legendLabel.Text = "LB/RB Switch Column  |  LT/RT Category Tabs  |  A Take/Equip  |  " + xAction + "  |  B Close";
        }

        static void EnsureLegend(DaggerfallInventoryWindow window)
        {
            if (legendBar != null || window == null || window.ModernNativePanel == null)
                return;

            legendBar = new Panel
            {
                Position = new Vector2(2, 182),
                Size = new Vector2(316, 16),
                BackgroundColor = new Color(0.02f, 0.03f, 0.06f, 0.92f)
            };
            legendBar.Outline.Enabled = true;
            legendBar.Outline.Color = new Color(0.85f, 0.72f, 0.28f, 0.9f);
            legendLabel = new TextLabel
            {
                Position = new Vector2(4, 2),
                Size = new Vector2(308, 12),
                TextScale = 0.82f,
                TextColor = new Color(0.95f, 0.92f, 0.78f, 1f),
                ShadowColor = Color.clear,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            legendBar.Components.Add(legendLabel);
            window.ModernNativePanel.Components.Add(legendBar);
        }
    }

    /// <summary>Inline weapon/armor comparison against currently equipped gear.</summary>
    public static class InventoryGearCompare
    {
        static readonly Color BetterColor = new Color(0.4f, 0.9f, 0.45f);
        static readonly Color WorseColor = new Color(0.95f, 0.4f, 0.4f);
        static readonly Color NeutralColor = new Color(0.92f, 0.94f, 0.88f);

        public static bool TryBuildCompareText(DaggerfallUnityItem item, out string text, out Color tint)
        {
            text = null;
            tint = NeutralColor;
            if (item == null || GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return false;

            var player = GameManager.Instance.PlayerEntity;
            var table = player.ItemEquipTable;
            if (table == null)
                return false;

            if (item.ItemGroup == ItemGroups.Weapons)
            {
                text = CompareWeapon(item, table.GetItem(table.GetEquipSlot(item)), out tint);
                return !string.IsNullOrEmpty(text);
            }

            if (item.ItemGroup == ItemGroups.Armor)
            {
                text = CompareArmor(item, table.GetItem(table.GetEquipSlot(item)), out tint);
                return !string.IsNullOrEmpty(text);
            }

            return false;
        }

        static string CompareWeapon(DaggerfallUnityItem candidate, DaggerfallUnityItem equipped, out Color tint)
        {
            int cMin = candidate.GetBaseDamageMin() + candidate.GetWeaponMaterialModifier();
            int cMax = candidate.GetBaseDamageMax() + candidate.GetWeaponMaterialModifier();

            string delta;
            int score;
            if (equipped == null || equipped.ItemGroup != ItemGroups.Weapons)
            {
                delta = string.Format("+{0}-{1}", cMin, cMax);
                score = 1;
            }
            else
            {
                int eMin = equipped.GetBaseDamageMin() + equipped.GetWeaponMaterialModifier();
                int eMax = equipped.GetBaseDamageMax() + equipped.GetWeaponMaterialModifier();
                int dMin = cMin - eMin;
                int dMax = cMax - eMax;
                delta = FormatSignedPair(dMin, dMax);
                score = dMin + dMax;
            }

            tint = score > 0 ? BetterColor : (score < 0 ? WorseColor : NeutralColor);
            string notes = BuildNotes(candidate);
            return string.Format("DMG {0}  Wt {1:0.##}kg{2}", delta, candidate.weightInKg * Mathf.Max(1, candidate.stackCount), notes);
        }

        static string CompareArmor(DaggerfallUnityItem candidate, DaggerfallUnityItem equipped, out Color tint)
        {
            int cAr = candidate.GetMaterialArmorValue();
            string delta;
            int score;
            if (equipped == null || equipped.ItemGroup != ItemGroups.Armor)
            {
                delta = string.Format("+{0}", cAr);
                score = 1;
            }
            else
            {
                score = cAr - equipped.GetMaterialArmorValue();
                delta = FormatSigned(score);
            }

            tint = score > 0 ? BetterColor : (score < 0 ? WorseColor : NeutralColor);
            string notes = BuildNotes(candidate);
            return string.Format("AR {0}  Wt {1:0.##}kg{2}", delta, candidate.weightInKg * Mathf.Max(1, candidate.stackCount), notes);
        }

        static string BuildNotes(DaggerfallUnityItem item)
        {
            string mat = string.Empty;
            try
            {
                if (item.ItemGroup == ItemGroups.Weapons)
                    mat = ((WeaponMaterialTypes)item.NativeMaterialValue).ToString().Replace('_', ' ');
                else if (item.ItemGroup == ItemGroups.Armor)
                    mat = ((ArmorMaterialTypes)item.NativeMaterialValue).ToString().Replace('_', ' ');
            }
            catch
            {
                mat = string.Empty;
            }

            string enchant = item.IsEnchanted ? "  Enchanted" : string.Empty;
            if (!string.IsNullOrEmpty(mat))
                return string.Format("  | {0}{1}", mat, enchant);
            return enchant;
        }

        static string FormatSigned(int v)
        {
            if (v > 0) return string.Format("+{0}", v);
            return v.ToString();
        }

        static string FormatSignedPair(int a, int b)
        {
            return string.Format("{0}/{1}", FormatSigned(a), FormatSigned(b));
        }
    }
}
