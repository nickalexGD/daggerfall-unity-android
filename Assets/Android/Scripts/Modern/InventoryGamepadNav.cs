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

        static readonly Color FocusGold = new Color(0.98f, 0.82f, 0.22f, 1f);
        static readonly Color LegendBg = new Color(0.02f, 0.03f, 0.06f, 0.92f);
        static readonly Color LegendText = new Color(0.95f, 0.92f, 0.78f, 1f);
        static readonly Color BadgeBg = new Color(0.04f, 0.05f, 0.08f, 0.92f);

        // Native 320x200 rects matching DaggerfallInventoryWindow tab / list layout
        static readonly Rect WeaponsArmorRect = new Rect(0, 0, 92, 10);
        static readonly Rect MagicItemsRect = new Rect(93, 0, 69, 10);
        static readonly Rect ClothingMiscRect = new Rect(163, 0, 91, 10);
        static readonly Rect IngredientsRect = new Rect(255, 0, 65, 10);
        static readonly Rect LocalListRect = new Rect(163, 48, 59, 152);
        static readonly Rect RemoteListRect = new Rect(261, 48, 59, 152);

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
        static Panel tabHighlight;
        static Panel paneHighlight;
        static Panel ltBadge;
        static TextLabel ltBadgeLabel;
        static Panel rtBadge;
        static TextLabel rtBadgeLabel;
        static DaggerfallInventoryWindow boundWindow;
        static bool seededForBoundWindow;

        public static void Tick(DaggerfallInventoryWindow window)
        {
            if (window == null || DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableInventoryGridNav)
            {
                SuppressVirtualCursor = false;
                return;
            }

            bool gamepadActive = AndroidXboxGamepadAdapter.IsGamepadConnected
                || AndroidXboxGamepadAdapter.HasRecentGamepadActivity;

            // Touch taps still work for scrolling/clicking, but when a pad is connected (or was
            // recently used) keep selection highlights, tab badges, and the letterbox legend on.
            if (!gamepadActive)
            {
                SuppressVirtualCursor = false;
                HideCompare(window);
                HideGamepadOverlays();
                ItemListScroller touchLocal = window.ModernLocalScroller;
                ItemListScroller touchRemote = window.ModernRemoteScroller;
                if (touchLocal != null)
                    touchLocal.SelectionHighlightEnabled = false;
                if (touchRemote != null)
                    touchRemote.SelectionHighlightEnabled = false;
                UpdateSendToWagonButton(window, touchLocal != null ? touchLocal.SelectedItem : null, true);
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

            if (boundWindow != window)
            {
                boundWindow = window;
                seededForBoundWindow = false;
                focusRemote = window.ModernHasRemoteItems && remote != null && remote.Items != null && remote.Items.Count > 0;
                TearDownLegend();
            }

            // Seed SelectedIndex=0 on the focused pane as soon as Inventory opens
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

            // Highlight only the focused pane so the gold block reads clearly
            local.SelectionHighlightEnabled = focused == local;
            if (remote != null)
                remote.SelectionHighlightEnabled = focused == remote;

            HandleColumnSwitch(window, local, remote);
            HandleTabCycle(window);
            HandleGridNavigate(window, local, remote, focused);
            HandleActions(window, local, remote, focused);
            UpdateCompareStrip(window, focused != null ? focused.SelectedItem : null);
            UpdateSendToWagonButton(window, focused != null ? focused.SelectedItem : null, focused == local);
            UpdateTabAndPaneHighlights(window, focused == local);
            UpdateTabBadges(window);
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
            HideGamepadOverlays();
            TearDownLegend();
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

        static void UpdateTabAndPaneHighlights(DaggerfallInventoryWindow window, bool localFocused)
        {
            EnsureNativeOverlays(window);
            if (tabHighlight == null || paneHighlight == null || window.ModernNativePanel == null)
                return;

            Rect tabRect = GetActiveTabRect(window.ModernSelectedTabPage);
            tabHighlight.Enabled = true;
            tabHighlight.Position = new Vector2(tabRect.x, tabRect.y);
            tabHighlight.Size = new Vector2(tabRect.width, tabRect.height);

            Rect paneRect = localFocused ? LocalListRect : RemoteListRect;
            paneHighlight.Enabled = true;
            paneHighlight.Position = new Vector2(paneRect.x - 1f, paneRect.y - 1f);
            paneHighlight.Size = new Vector2(paneRect.width + 2f, paneRect.height + 2f);
        }

        static Rect GetActiveTabRect(DaggerfallInventoryWindow.TabPages tab)
        {
            switch (tab)
            {
                case DaggerfallInventoryWindow.TabPages.MagicItems: return MagicItemsRect;
                case DaggerfallInventoryWindow.TabPages.ClothingAndMisc: return ClothingMiscRect;
                case DaggerfallInventoryWindow.TabPages.Ingredients: return IngredientsRect;
                default: return WeaponsArmorRect;
            }
        }

        static void UpdateTabBadges(DaggerfallInventoryWindow window)
        {
            EnsureNativeOverlays(window);
            EnsureLetterboxBadges(window);
            ApplyLetterboxBadgeLayout(window);
        }

        static void EnsureNativeOverlays(DaggerfallInventoryWindow window)
        {
            if (window == null || window.ModernNativePanel == null)
                return;

            if (tabHighlight == null)
            {
                tabHighlight = new Panel
                {
                    BackgroundColor = Color.clear,
                    Enabled = false
                };
                tabHighlight.Outline.Enabled = true;
                tabHighlight.Outline.Color = FocusGold;
                tabHighlight.Outline.Thickness = 2;
                window.ModernNativePanel.Components.Add(tabHighlight);
            }

            if (paneHighlight == null)
            {
                paneHighlight = new Panel
                {
                    BackgroundColor = Color.clear,
                    Enabled = false
                };
                paneHighlight.Outline.Enabled = true;
                paneHighlight.Outline.Color = FocusGold;
                paneHighlight.Outline.Thickness = 2;
                window.ModernNativePanel.Components.Add(paneHighlight);
            }
        }

        static void EnsureLetterboxBadges(DaggerfallInventoryWindow window)
        {
            if (window == null || window.ParentPanel == null)
                return;

            // Badges live on ParentPanel in the top letterbox — recreate if parent changed.
            if (ltBadge != null && ltBadge.Parent == window.ParentPanel
                && rtBadge != null && rtBadge.Parent == window.ParentPanel)
                return;

            RemoveFromParent(ltBadge);
            RemoveFromParent(rtBadge);
            ltBadge = null;
            ltBadgeLabel = null;
            rtBadge = null;
            rtBadgeLabel = null;

            ltBadge = new Panel
            {
                BackgroundColor = BadgeBg,
                Enabled = false
            };
            ltBadge.Outline.Enabled = true;
            ltBadge.Outline.Color = FocusGold;
            ltBadgeLabel = new TextLabel
            {
                Position = Vector2.zero,
                TextScale = 0.7f,
                TextColor = FocusGold,
                ShadowColor = Color.clear,
                HorizontalAlignment = HorizontalAlignment.Center,
                Text = "[LT]"
            };
            ltBadge.Components.Add(ltBadgeLabel);
            window.ParentPanel.Components.Add(ltBadge);

            rtBadge = new Panel
            {
                BackgroundColor = BadgeBg,
                Enabled = false
            };
            rtBadge.Outline.Enabled = true;
            rtBadge.Outline.Color = FocusGold;
            rtBadgeLabel = new TextLabel
            {
                Position = Vector2.zero,
                TextScale = 0.7f,
                TextColor = FocusGold,
                ShadowColor = Color.clear,
                HorizontalAlignment = HorizontalAlignment.Center,
                Text = "[RT]"
            };
            rtBadge.Components.Add(rtBadgeLabel);
            window.ParentPanel.Components.Add(rtBadge);
        }

        /// <summary>
        /// Place [LT]/[RT] in the top letterbox strip just above NativePanel,
        /// aligned to its left/right edges. Hide when there is no top letterbox
        /// (folded 16:10 fills the screen) so badges never cover accessory slots.
        /// </summary>
        static void ApplyLetterboxBadgeLayout(DaggerfallInventoryWindow window)
        {
            if (ltBadge == null || rtBadge == null || window == null
                || window.ParentPanel == null || window.ModernNativePanel == null)
                return;

            float letterboxAbove = GetLetterboxAboveNative(window);
            const float minTopLetterbox = 14f;
            if (letterboxAbove < minTopLetterbox)
            {
                ltBadge.Enabled = false;
                rtBadge.Enabled = false;
                return;
            }

            Vector2 nativeScale = GetNativeScreenScale(window);
            float sx = Mathf.Max(1f, nativeScale.x);
            float sy = Mathf.Max(1f, nativeScale.y);

            float badgeW = Mathf.Clamp(28f * sx * 0.55f, 36f, 72f);
            float badgeH = Mathf.Clamp(10f * sy * 0.7f, 14f, 28f);
            if (badgeH + 2f > letterboxAbove)
                badgeH = Mathf.Max(12f, letterboxAbove - 2f);

            float textScale = Mathf.Clamp(0.7f * sx * 0.55f, 0.85f, 1.6f);

            Rect parentR = window.ParentPanel.Rectangle;
            Rect nativeR = window.ModernNativePanel.Rectangle;
            float leftX = nativeR.xMin - parentR.xMin;
            float rightX = nativeR.xMax - parentR.xMin - badgeW;
            float y = (nativeR.yMin - parentR.yMin) - badgeH - 1f;
            if (y < 0f)
                y = Mathf.Max(0f, (letterboxAbove - badgeH) * 0.5f);

            ltBadge.Enabled = true;
            ltBadge.HorizontalAlignment = HorizontalAlignment.None;
            ltBadge.VerticalAlignment = VerticalAlignment.None;
            ltBadge.Position = new Vector2(leftX, y);
            ltBadge.Size = new Vector2(badgeW, badgeH);
            ltBadgeLabel.Text = "[LT]";
            ltBadgeLabel.Position = Vector2.zero;
            ltBadgeLabel.Size = ltBadge.Size;
            ltBadgeLabel.TextScale = textScale;

            rtBadge.Enabled = true;
            rtBadge.HorizontalAlignment = HorizontalAlignment.None;
            rtBadge.VerticalAlignment = VerticalAlignment.None;
            rtBadge.Position = new Vector2(rightX, y);
            rtBadge.Size = new Vector2(badgeW, badgeH);
            rtBadgeLabel.Text = "[RT]";
            rtBadgeLabel.Position = Vector2.zero;
            rtBadgeLabel.Size = rtBadge.Size;
            rtBadgeLabel.TextScale = textScale;
        }

        static void HideGamepadOverlays()
        {
            if (tabHighlight != null) tabHighlight.Enabled = false;
            if (paneHighlight != null) paneHighlight.Enabled = false;
            if (ltBadge != null) ltBadge.Enabled = false;
            if (rtBadge != null) rtBadge.Enabled = false;
            if (legendBar != null) legendBar.Enabled = false;
        }

        static void UpdateLegend(DaggerfallInventoryWindow window, bool localFocused)
        {
            EnsureLegend(window);
            if (legendBar == null || legendLabel == null)
                return;

            ApplyLegendLayout(window);
            if (legendBar == null || !legendBar.Enabled)
                return;

            bool lootOpen = window.ModernHasRemoteItems;
            string xAction = (!lootOpen || localFocused) ? "X Drop" : "X Loot All";
            bool wagon = WagonQuickTransfer.CanAccessWagon(window);
            string yPart = wagon ? " | Y Wagon" : string.Empty;
            legendLabel.Text = "D-Pad Move | LT/RT Tabs | LB/RB Column | A Equip/Take | "
                + xAction + yPart + " | B Close";
        }

        static void EnsureLegend(DaggerfallInventoryWindow window)
        {
            if (window == null || window.ParentPanel == null)
                return;

            // Legend lives on ParentPanel (letterbox) — recreate if parent changed
            if (legendBar != null && legendBar.Parent == window.ParentPanel)
            {
                ApplyLegendLayout(window);
                return;
            }

            TearDownLegend();

            legendBar = new Panel
            {
                BackgroundColor = LegendBg,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Position = Vector2.zero
            };
            legendBar.Outline.Enabled = true;
            legendBar.Outline.Color = new Color(0.85f, 0.72f, 0.28f, 0.9f);
            legendLabel = new TextLabel
            {
                TextColor = LegendText,
                ShadowColor = Color.clear,
                HorizontalAlignment = HorizontalAlignment.Center,
                Text = "D-Pad Move | LT/RT Tabs | LB/RB Column | A Equip/Take | X Drop | B Close"
            };
            legendBar.Components.Add(legendLabel);
            window.ParentPanel.Components.Add(legendBar);
            ApplyLegendLayout(window);
        }

        /// <summary>
        /// ParentPanel is screen pixels; NativePanel is 320x200 with ScaleToFit.
        /// Bake NativePanel.LocalScale into Size/TextScale (PR #57 UniversalMenuGamepadNav pattern)
        /// and prefer the vertical letterbox under NativePanel so the bar never covers items.
        /// </summary>
        static void ApplyLegendLayout(DaggerfallInventoryWindow window)
        {
            if (legendBar == null || legendLabel == null || window == null || window.ParentPanel == null)
                return;

            float letterboxBelow = GetLetterboxBelowNative(window);
            // Folded 16:10 has no bottom letterbox — never cover the item grid / Exit button.
            const float minBottomLetterbox = 18f;
            if (letterboxBelow < minBottomLetterbox)
            {
                legendBar.Enabled = false;
                return;
            }

            Vector2 nativeScale = GetNativeScreenScale(window);
            float sx = Mathf.Max(1f, nativeScale.x);
            float sy = Mathf.Max(1f, nativeScale.y);

            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            float nativeH = unfolded ? 14f : 12f;
            float nativeW = unfolded ? 300f : 310f;
            float nativeTextScale = unfolded ? 0.72f : 0.64f;

            float barH = nativeH * sy;
            float barW = nativeW * sx;
            float textScale = nativeTextScale * sx;

            const float letterboxPad = 4f;
            if (letterboxBelow < barH + letterboxPad)
            {
                float compactH = Mathf.Min(barH, letterboxBelow - letterboxPad);
                compactH = Mathf.Clamp(compactH, 14f, barH);
                float shrink = compactH / Mathf.Max(1f, barH);
                barH = compactH;
                textScale *= Mathf.Clamp(shrink, 0.45f, 1f);
            }

            float parentW = window.ParentPanel.Size.x;
            if (parentW > 8f)
                barW = Mathf.Min(barW, parentW - 8f);

            float padX = Mathf.Max(4f, 4f * sx * 0.4f);
            float padY = Mathf.Max(2f, barH * 0.12f);

            legendBar.Enabled = true;
            legendBar.Size = new Vector2(barW, barH);
            legendBar.HorizontalAlignment = HorizontalAlignment.Center;
            legendBar.VerticalAlignment = VerticalAlignment.Bottom;
            legendBar.Position = Vector2.zero;

            legendLabel.Position = new Vector2(padX, padY);
            legendLabel.Size = new Vector2(Mathf.Max(8f, barW - padX * 2f), Mathf.Max(8f, barH - padY * 2f));
            legendLabel.TextScale = textScale;
        }

        static Vector2 GetNativeScreenScale(DaggerfallInventoryWindow window)
        {
            if (window.ModernNativePanel != null)
            {
                _ = window.ModernNativePanel.Rectangle;
                Vector2 scale = window.ModernNativePanel.LocalScale;
                if (scale.x >= 1.05f && scale.y >= 1.05f)
                    return scale;
            }

            if (window.ParentPanel != null)
            {
                _ = window.ParentPanel.Rectangle;
                float pw = window.ParentPanel.Size.x;
                float ph = window.ParentPanel.Size.y;
                if (pw > 1f && ph > 1f)
                {
                    float scale = pw > ph ? ph / 200f : pw / 320f;
                    if (320f * scale > pw)
                        scale = pw / 320f;
                    if (scale >= 1.05f)
                        return new Vector2(scale, scale);
                }
            }

            return Vector2.one;
        }

        static float GetLetterboxBelowNative(DaggerfallInventoryWindow window)
        {
            if (window.ModernNativePanel == null || window.ParentPanel == null)
                return 0f;

            Rect parentR = window.ParentPanel.Rectangle;
            Rect nativeR = window.ModernNativePanel.Rectangle;
            return Mathf.Max(0f, parentR.yMax - nativeR.yMax);
        }

        static float GetLetterboxAboveNative(DaggerfallInventoryWindow window)
        {
            if (window.ModernNativePanel == null || window.ParentPanel == null)
                return 0f;

            Rect parentR = window.ParentPanel.Rectangle;
            Rect nativeR = window.ModernNativePanel.Rectangle;
            return Mathf.Max(0f, nativeR.yMin - parentR.yMin);
        }

        static void RemoveFromParent(Panel panel)
        {
            if (panel == null || panel.Parent == null)
                return;
            Panel p = panel.Parent as Panel;
            if (p != null)
                p.Components.Remove(panel);
        }

        static void TearDownLegend()
        {
            RemoveFromParent(legendBar);
            legendBar = null;
            legendLabel = null;

            // Native overlays are tied to a specific inventory NativePanel — drop them on close
            // so the next open recreates them on the live panel.
            RemoveFromParent(tabHighlight);
            RemoveFromParent(paneHighlight);
            RemoveFromParent(ltBadge);
            RemoveFromParent(rtBadge);
            tabHighlight = null;
            paneHighlight = null;
            ltBadge = null;
            ltBadgeLabel = null;
            rtBadge = null;
            rtBadgeLabel = null;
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
