// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Text;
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
        static readonly Color LegendBg = new Color(0.07f, 0.07f, 0.09f, 1.0f);
        static readonly Color LegendGold = new Color(0.85f, 0.68f, 0.25f, 0.85f);
        static readonly Color LegendText = new Color(0.95f, 0.92f, 0.78f, 1f);
        static readonly Color HeaderText = new Color(0.96f, 0.93f, 0.82f, 1f);

        // Native 320x200 rects matching DaggerfallInventoryWindow tab / list layout
        static readonly Rect WeaponsArmorRect = new Rect(0, 0, 92, 10);
        static readonly Rect MagicItemsRect = new Rect(93, 0, 69, 10);
        static readonly Rect ClothingMiscRect = new Rect(163, 0, 91, 10);
        static readonly Rect IngredientsRect = new Rect(255, 0, 65, 10);
        static readonly Rect LocalListRect = new Rect(163, 48, 59, 152);
        static readonly Rect RemoteListRect = new Rect(261, 48, 59, 152);

        // Condition thresholds matching ItemMacroDataSource (%qua).
        static readonly int[] ConditionThresholds = { 1, 5, 15, 40, 60, 75, 91, 101 };
        static readonly string[] ConditionLabels =
        {
            "Broken", "Useless", "Battered", "Worn", "Used", "Slightly Used", "Almost New", "New"
        };

        static float nextNavTime;
        static int heldDx;
        static int heldDy;
        static bool prevLeftTrigger;
        static bool prevRightTrigger;
        static bool focusRemote;
        static Button sendToWagonBtn;
        static Panel legendBar;
        static Panel legendAccent;
        static TextLabel legendLabel;
        static Panel tabHighlight;
        static Panel paneHighlight;
        static Panel headerBar;
        static Panel headerAccent;
        static Panel ltBadge;
        static TextLabel ltBadgeLabel;
        static Panel rtBadge;
        static TextLabel rtBadgeLabel;
        static TextLabel headerItemLabel;
        static Panel tradeReadoutBar;
        static Panel tradeReadoutAccent;
        static TextLabel tradeReadoutLabel;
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
            UpdateSendToWagonButton(window, focused != null ? focused.SelectedItem : null, focused == local);
            UpdateTabAndPaneHighlights(window, focused == local);
            UpdateTopHeader(window, focused != null ? focused.SelectedItem : null);
            UpdateLegend(window, focused == local);
            UpdateTradeReadout(window);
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
            var trade = window as DaggerfallTradeWindow;

            // Trade confirm: X or Start fires Buy/Sell/Repair/Identify when the basket has items.
            if (trade != null
                && trade.ModernCanConfirmTrade
                && (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxX)
                    || AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxStart)))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxX);
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxStart);
                trade.ModernConfirmTrade();
                return;
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA) && item != null)
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxA);
                window.ModernActivateItem(item, isLocal);
            }
            else if (trade == null && AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxX))
            {
                // Inventory only -- trade remaps X to confirm above.
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxX);
                if (!isLocal)
                    window.ModernLootAll();
                else if (item != null)
                    window.ModernDropItem(item);
            }

            // Sell Junk (Y) -- trade sell mode only
            if (trade != null && AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxY);
                trade.ModernSellJunk();
                return;
            }

            // Send to Wagon (Y) -- inventory only, when player owns a cart and access is allowed
            if (trade == null
                && AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY)
                && item != null
                && isLocal)
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxY);
                WagonQuickTransfer.TrySendToWagon(window, item);
            }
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

        static void UpdateTopHeader(DaggerfallInventoryWindow window, DaggerfallUnityItem item)
        {
            EnsureTopHeader(window);
            ApplyTopHeaderLayout(window, item);
        }

        static void EnsureTopHeader(DaggerfallInventoryWindow window)
        {
            if (window == null || window.ParentPanel == null)
                return;

            if (headerBar != null && headerBar.Parent == window.ParentPanel
                && ltBadge != null && ltBadge.Parent == headerBar
                && rtBadge != null && rtBadge.Parent == headerBar
                && headerItemLabel != null)
                return;

            RemoveFromParent(headerBar);
            headerBar = null;
            headerAccent = null;
            ltBadge = null;
            ltBadgeLabel = null;
            rtBadge = null;
            rtBadgeLabel = null;
            headerItemLabel = null;

            headerBar = new Panel
            {
                BackgroundColor = LegendBg,
                Enabled = false,
                HorizontalAlignment = HorizontalAlignment.None,
                VerticalAlignment = VerticalAlignment.None
            };

            headerAccent = new Panel
            {
                BackgroundColor = LegendGold,
                HorizontalAlignment = HorizontalAlignment.None,
                VerticalAlignment = VerticalAlignment.None
            };
            headerBar.Components.Add(headerAccent);

            ltBadge = new Panel
            {
                BackgroundColor = new Color(0.10f, 0.10f, 0.13f, 1f),
                Enabled = true
            };
            ltBadge.Outline.Enabled = true;
            ltBadge.Outline.Color = FocusGold;
            ltBadgeLabel = new TextLabel
            {
                Position = Vector2.zero,
                TextScale = 1.0f,
                TextColor = FocusGold,
                ShadowColor = Color.clear,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Middle,
                Text = "[LT]"
            };
            ltBadge.Components.Add(ltBadgeLabel);
            headerBar.Components.Add(ltBadge);

            rtBadge = new Panel
            {
                BackgroundColor = new Color(0.10f, 0.10f, 0.13f, 1f),
                Enabled = true
            };
            rtBadge.Outline.Enabled = true;
            rtBadge.Outline.Color = FocusGold;
            rtBadgeLabel = new TextLabel
            {
                Position = Vector2.zero,
                TextScale = 1.0f,
                TextColor = FocusGold,
                ShadowColor = Color.clear,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Middle,
                Text = "[RT]"
            };
            rtBadge.Components.Add(rtBadgeLabel);
            headerBar.Components.Add(rtBadge);

            headerItemLabel = new TextLabel
            {
                TextColor = HeaderText,
                ShadowColor = Color.clear,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Middle,
                Position = Vector2.zero,
                TextScale = 1.0f,
                Text = string.Empty
            };
            headerBar.Components.Add(headerItemLabel);

            window.ParentPanel.Components.Add(headerBar);
        }

        /// <summary>
        /// Full-width opaque item readout: [LT] · item · [RT].
        /// Unfolded 4:3 uses the top letterbox. Folded 16:10 docks a compact opaque strip
        /// above the bottom controller legend so the readable (>= 0.75) readout never falls
        /// back to the tiny vanilla 0.43 itemInfoPanel.
        /// </summary>
        static void ApplyTopHeaderLayout(DaggerfallInventoryWindow window, DaggerfallUnityItem item)
        {
            if (headerBar == null || window == null || window.ParentPanel == null)
                return;

            Rect parentR = window.ParentPanel.Rectangle;
            Rect nativeR = window.ModernNativePanel != null
                ? window.ModernNativePanel.Rectangle
                : parentR;

            float parentW = window.ParentPanel.Size.x;
            if (parentW < 8f)
                parentW = parentR.width;
            float parentH = window.ParentPanel.Size.y;
            if (parentH < 8f)
                parentH = parentR.height;

            float letterboxAbove = GetLetterboxAboveNative(window);
            float letterboxBelow = GetLetterboxBelowNative(window);
            const float minTopLetterbox = 14f;

            float barY;
            float barH;
            if (letterboxAbove >= minTopLetterbox)
            {
                // Unfolded: fill the top letterbox.
                barY = 0f;
                barH = letterboxAbove;
            }
            else if (letterboxBelow >= 18f)
            {
                // Folded: dock above the bottom controller legend inside the lower letterbox.
                barH = Mathf.Clamp(letterboxBelow * 0.40f, 16f, 26f);
                float legendY = nativeR.yMax - parentR.yMin;
                barY = Mathf.Max(0f, legendY - barH);
            }
            else
            {
                // Ultra-tight fallback: compact strip at the very top of ParentPanel.
                barH = Mathf.Clamp(parentH * 0.07f, 14f, 22f);
                barY = 0f;
            }

            headerBar.Enabled = true;
            headerBar.HorizontalAlignment = HorizontalAlignment.None;
            headerBar.VerticalAlignment = VerticalAlignment.None;
            headerBar.Position = new Vector2(0f, barY);
            headerBar.Size = new Vector2(parentW, barH);
            headerBar.BackgroundColor = LegendBg;

            // Prefer the arm's-length letterbox / dock strip over the tiny classic info panel.
            if (window.ModernItemInfoPanel != null)
                window.ModernItemInfoPanel.Enabled = false;

            // Subtle 2px warm gold bottom border.
            float accentH = Mathf.Clamp(barH * 0.08f, 1.5f, 2f);
            if (headerAccent != null)
            {
                headerAccent.Position = new Vector2(0f, barH - accentH);
                headerAccent.Size = new Vector2(parentW, accentH);
                headerAccent.BackgroundColor = LegendGold;
            }

            Vector2 nativeScale = GetNativeScreenScale(window);
            float sx = Mathf.Max(1f, nativeScale.x);

            // ParentPanel is raw screen pixels -- size badges/text from NativePanel scale.
            float badgeW = Mathf.Clamp(22f * sx, 64f, 130f);
            float badgeH = Mathf.Clamp(barH * 0.56f, 24f, 56f);
            if (badgeH + 4f > barH)
                badgeH = Mathf.Max(16f, barH - 4f);
            float badgeY = Mathf.Max(2f, (barH - badgeH) * 0.5f);
            float badgePad = Mathf.Max(8f, 10f * sx * 0.2f);

            // Arm's-length: keep item readout >= 0.75 even when folded.
            float headerMaxScale = Mathf.Max(0.75f, ((barH - accentH) * 0.42f) / 7f);
            float badgeTextScale = Mathf.Clamp(0.55f * sx, 0.75f, Mathf.Min(3.6f, headerMaxScale));
            float itemTextScale = Mathf.Clamp(0.75f * sx, 0.75f, Mathf.Min(3.8f, headerMaxScale));

            if (ltBadge != null && ltBadgeLabel != null)
            {
                ltBadge.Position = new Vector2(badgePad, badgeY);
                ltBadge.Size = new Vector2(badgeW, badgeH);
                ltBadgeLabel.HorizontalAlignment = HorizontalAlignment.Center;
                ltBadgeLabel.VerticalAlignment = VerticalAlignment.Middle;
                ltBadgeLabel.Position = Vector2.zero;
                ltBadgeLabel.TextScale = badgeTextScale;
                ltBadgeLabel.Text = "[LT]";
                // Do not force Size — TextLabel.RefreshLayout sizes to glyphs so Middle centers it.
            }

            if (rtBadge != null && rtBadgeLabel != null)
            {
                rtBadge.Position = new Vector2(parentW - badgePad - badgeW, badgeY);
                rtBadge.Size = new Vector2(badgeW, badgeH);
                rtBadgeLabel.HorizontalAlignment = HorizontalAlignment.Center;
                rtBadgeLabel.VerticalAlignment = VerticalAlignment.Middle;
                rtBadgeLabel.Position = Vector2.zero;
                rtBadgeLabel.TextScale = badgeTextScale;
                rtBadgeLabel.Text = "[RT]";
            }

            if (headerItemLabel != null)
            {
                float centerW = Mathf.Max(8f, parentW - (badgePad + badgeW) * 2f - 12f);
                string readout = BuildItemHeaderText(item);
                headerItemLabel.TextColor = HeaderText;
                headerItemLabel.HorizontalAlignment = HorizontalAlignment.Center;
                headerItemLabel.VerticalAlignment = VerticalAlignment.Middle;
                headerItemLabel.Position = Vector2.zero;
                headerItemLabel.TextScale = itemTextScale;
                headerItemLabel.Text = readout;

                float maxItemW = Mathf.Max(8f, centerW - 12f);
                float itemW = headerItemLabel.TextWidth > 0
                    ? headerItemLabel.TextWidth
                    : (readout != null ? readout.Length : 0) * 5.5f * itemTextScale;
                if (itemW > maxItemW && itemW > 0.01f)
                {
                    itemTextScale *= maxItemW / itemW;
                    headerItemLabel.TextScale = itemTextScale;
                    headerItemLabel.Text = readout;
                }
            }
        }

        static string BuildItemHeaderText(DaggerfallUnityItem item)
        {
            if (item == null)
                return string.Empty;

            var sb = new StringBuilder(96);
            string name = item.LongName ?? item.shortName ?? "Item";
            sb.Append(name);

            if (item.ItemGroup == ItemGroups.Weapons)
            {
                int matMod = item.GetWeaponMaterialModifier();
                int dMin = item.GetBaseDamageMin() + matMod;
                int dMax = item.GetBaseDamageMax() + matMod;
                sb.Append("   ·   Dmg ").Append(dMin).Append('-').Append(dMax);
            }
            else if (item.ItemGroup == ItemGroups.Armor)
            {
                sb.Append("   ·   AR ").Append(item.GetMaterialArmorValue());
            }

            float wt = item.weightInKg * Mathf.Max(1, item.stackCount);
            sb.Append("   ·   Wt ").Append(wt.ToString(wt % 1f == 0f ? "0" : "0.##")).Append("kg");

            string mat = GetMaterialName(item);
            if (!string.IsNullOrEmpty(mat))
                sb.Append("   ·   ").Append(mat);

            int gold = item.value * Mathf.Max(1, item.stackCount);
            sb.Append("   ·   ").Append(gold).Append('g');

            string cond = GetConditionLabel(item);
            if (!string.IsNullOrEmpty(cond))
                sb.Append("   ·   ").Append(cond);

            return sb.ToString();
        }

        static string GetMaterialName(DaggerfallUnityItem item)
        {
            if (item == null)
                return string.Empty;
            try
            {
                if (item.ItemGroup == ItemGroups.Weapons)
                {
                    if (DaggerfallUnity.Instance != null && DaggerfallUnity.Instance.TextProvider != null)
                        return DaggerfallUnity.Instance.TextProvider.GetWeaponMaterialName((WeaponMaterialTypes)item.NativeMaterialValue);
                    return ((WeaponMaterialTypes)item.NativeMaterialValue).ToString().Replace('_', ' ');
                }
                if (item.ItemGroup == ItemGroups.Armor)
                {
                    if (DaggerfallUnity.Instance != null && DaggerfallUnity.Instance.TextProvider != null)
                        return DaggerfallUnity.Instance.TextProvider.GetArmorMaterialName((ArmorMaterialTypes)item.NativeMaterialValue);
                    return ((ArmorMaterialTypes)item.NativeMaterialValue).ToString().Replace('_', ' ');
                }
            }
            catch
            {
                return string.Empty;
            }
            return string.Empty;
        }

        static string GetConditionLabel(DaggerfallUnityItem item)
        {
            if (item == null || item.maxCondition <= 0 || item.currentCondition > item.maxCondition)
                return string.Empty;

            int pct = item.ConditionPercentage;
            int i = 0;
            while (i < ConditionThresholds.Length - 1 && pct > ConditionThresholds[i])
                i++;
            if (i >= 0 && i < ConditionLabels.Length)
                return ConditionLabels[i];
            return string.Empty;
        }

        static void HideGamepadOverlays()
        {
            if (tabHighlight != null) tabHighlight.Enabled = false;
            if (paneHighlight != null) paneHighlight.Enabled = false;
            if (headerBar != null) headerBar.Enabled = false;
            if (legendBar != null) legendBar.Enabled = false;
            if (tradeReadoutBar != null) tradeReadoutBar.Enabled = false;
            // Touch mode: restore the (Android-enlarged) classic info panel.
            if (boundWindow != null && boundWindow.ModernItemInfoPanel != null)
                boundWindow.ModernItemInfoPanel.Enabled = true;
        }

        static void UpdateLegend(DaggerfallInventoryWindow window, bool localFocused)
        {
            EnsureLegend(window);
            if (legendBar == null || legendLabel == null)
                return;

            var trade = window as DaggerfallTradeWindow;
            if (trade != null)
            {
                // Exact Wave 1 trade controller-bar copy (mode verb on X).
                string verb = trade.ModernTradeConfirmVerb();
                switch (trade.ModernTradeMode)
                {
                    case DaggerfallTradeWindow.WindowModes.Sell:
                    case DaggerfallTradeWindow.WindowModes.SellMagic:
                        legendLabel.Text = string.Format(
                            "A Move Item   X {0} Basket   Y Sell Junk   B Close", verb);
                        break;
                    default:
                        legendLabel.Text = string.Format(
                            "A Move Item   X {0} Basket   B Close", verb);
                        break;
                }
            }
            else
            {
                bool lootOpen = window.ModernHasRemoteItems;
                string xAction = (!lootOpen || localFocused) ? "Drop" : "Loot All";
                bool wagon = WagonQuickTransfer.CanAccessWagon(window);
                string yPart = wagon ? "    [Y] Wagon" : string.Empty;
                legendLabel.Text = "[D-Pad] Move    [LT/RT] Tabs    [LB/RB] Column    [A] Equip/Take    [X] "
                    + xAction + yPart + "    [B] Close";
            }

            // Layout after text so width-fit uses the live legend string.
            ApplyLegendLayout(window);
        }

        static void UpdateTradeReadout(DaggerfallInventoryWindow window)
        {
            var trade = window as DaggerfallTradeWindow;
            if (trade == null)
            {
                if (tradeReadoutBar != null)
                    tradeReadoutBar.Enabled = false;
                return;
            }

            EnsureTradeReadout(window);
            if (tradeReadoutBar == null || tradeReadoutLabel == null)
                return;

            int gold = 0;
            if (GameManager.Instance != null && GameManager.Instance.PlayerEntity != null)
                gold = GameManager.Instance.PlayerEntity.GetGoldAmount();

            tradeReadoutBar.Enabled = true;
            tradeReadoutLabel.Text = string.Format(
                "Cost: {0}    Your Gold: {1}",
                trade.ModernTradeCost,
                gold);
            ApplyTradeReadoutLayout(window);
        }

        static void EnsureTradeReadout(DaggerfallInventoryWindow window)
        {
            if (window == null || window.ParentPanel == null)
                return;

            if (tradeReadoutBar != null && tradeReadoutBar.Parent == window.ParentPanel)
            {
                ApplyTradeReadoutLayout(window);
                return;
            }

            RemoveFromParent(tradeReadoutBar);
            tradeReadoutBar = null;
            tradeReadoutAccent = null;
            tradeReadoutLabel = null;

            tradeReadoutBar = new Panel
            {
                BackgroundColor = LegendBg,
                HorizontalAlignment = HorizontalAlignment.None,
                VerticalAlignment = VerticalAlignment.None,
                Position = Vector2.zero
            };
            tradeReadoutAccent = new Panel
            {
                BackgroundColor = LegendGold,
                HorizontalAlignment = HorizontalAlignment.None,
                VerticalAlignment = VerticalAlignment.None,
                Position = Vector2.zero
            };
            tradeReadoutBar.Components.Add(tradeReadoutAccent);
            tradeReadoutLabel = new TextLabel
            {
                TextColor = LegendText,
                ShadowColor = Color.clear,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Middle,
                Position = Vector2.zero,
                Text = "Cost: 0    Your Gold: 0"
            };
            tradeReadoutBar.Components.Add(tradeReadoutLabel);
            window.ParentPanel.Components.Add(tradeReadoutBar);
            ApplyTradeReadoutLayout(window);
        }

        /// <summary>
        /// Opaque Cost / Your Gold strip for trade -- arm's-length readable (>= 0.78 scale).
        /// Prefers the top letterbox; falls back to a strip just above the bottom legend.
        /// </summary>
        static void ApplyTradeReadoutLayout(DaggerfallInventoryWindow window)
        {
            if (tradeReadoutBar == null || tradeReadoutLabel == null || window == null || window.ParentPanel == null)
                return;

            Rect parentR = window.ParentPanel.Rectangle;
            Rect nativeR = window.ModernNativePanel != null
                ? window.ModernNativePanel.Rectangle
                : parentR;

            float parentW = window.ParentPanel.Size.x;
            if (parentW < 8f)
                parentW = parentR.width;
            float parentH = window.ParentPanel.Size.y;
            if (parentH < 8f)
                parentH = parentR.height;

            float letterboxAbove = GetLetterboxAboveNative(window);
            float letterboxBelow = GetLetterboxBelowNative(window);
            const float minLetterbox = 16f;
            float barY;
            float barH;
            if (letterboxAbove >= minLetterbox)
            {
                barY = 0f;
                barH = letterboxAbove;
            }
            else if (letterboxBelow >= minLetterbox + 18f)
            {
                // Sit above the bottom controller legend inside the lower letterbox.
                barH = Mathf.Clamp(letterboxBelow * 0.42f, 16f, 28f);
                float legendH = letterboxBelow >= 18f ? letterboxBelow : Mathf.Clamp(parentH * 0.09f, 14f, 22f);
                float legendY = letterboxBelow >= 18f
                    ? nativeR.yMax - parentR.yMin
                    : parentH - legendH;
                barY = Mathf.Max(0f, legendY - barH);
            }
            else
            {
                barH = Mathf.Clamp(parentH * 0.07f, 14f, 22f);
                barY = 0f;
            }

            tradeReadoutBar.Enabled = true;
            tradeReadoutBar.BackgroundColor = LegendBg;
            tradeReadoutBar.Position = new Vector2(0f, barY);
            tradeReadoutBar.Size = new Vector2(parentW, barH);

            float accentH = Mathf.Clamp(barH * 0.08f, 1.5f, 2f);
            if (tradeReadoutAccent != null)
            {
                tradeReadoutAccent.Position = new Vector2(0f, barH - accentH);
                tradeReadoutAccent.Size = new Vector2(parentW, accentH);
                tradeReadoutAccent.BackgroundColor = LegendGold;
            }

            Vector2 nativeScale = GetNativeScreenScale(window);
            float sx = Mathf.Max(1f, nativeScale.x);
            float maxScaleForHeight = Mathf.Max(0.78f, ((barH - accentH) * 0.42f) / 7f);
            float textScale = Mathf.Clamp(0.78f * sx, 0.78f, Mathf.Min(4.2f, maxScaleForHeight));

            string text = tradeReadoutLabel.Text ?? string.Empty;
            tradeReadoutLabel.TextColor = LegendText;
            tradeReadoutLabel.TextScale = textScale;
            tradeReadoutLabel.Text = text;

            float maxW = Mathf.Max(8f, parentW - 24f);
            float textW = tradeReadoutLabel.TextWidth > 0
                ? tradeReadoutLabel.TextWidth
                : text.Length * 5.5f * textScale;
            // Prefer keeping >= 0.78; only shrink if the strip truly cannot fit.
            if (textW > maxW && textW > 0.01f)
            {
                float shrunk = textScale * (maxW / textW);
                textScale = Mathf.Max(0.78f, shrunk);
                tradeReadoutLabel.TextScale = textScale;
                tradeReadoutLabel.Text = text;
            }

            tradeReadoutLabel.HorizontalAlignment = HorizontalAlignment.Center;
            tradeReadoutLabel.VerticalAlignment = VerticalAlignment.Middle;
            tradeReadoutLabel.Position = new Vector2(0f, -accentH * 0.25f);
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

            // Only rebuild the bottom legend strip. Never tear down headerBar / tabHighlight /
            // paneHighlight here — UpdateTopHeader may have just created them this same frame.
            RemoveFromParent(legendBar);
            legendBar = null;
            legendAccent = null;
            legendLabel = null;

            legendBar = new Panel
            {
                BackgroundColor = LegendBg,
                HorizontalAlignment = HorizontalAlignment.None,
                VerticalAlignment = VerticalAlignment.None,
                Position = Vector2.zero
            };
            legendAccent = new Panel
            {
                BackgroundColor = LegendGold,
                HorizontalAlignment = HorizontalAlignment.None,
                VerticalAlignment = VerticalAlignment.None,
                Position = Vector2.zero
            };
            legendBar.Components.Add(legendAccent);
            legendLabel = new TextLabel
            {
                TextColor = LegendText,
                ShadowColor = Color.clear,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Middle,
                Position = Vector2.zero,
                Text = "[D-Pad] Move    [LT/RT] Tabs    [LB/RB] Column    [A] Equip/Take    [X] Drop    [B] Close"
            };
            legendBar.Components.Add(legendLabel);
            window.ParentPanel.Components.Add(legendBar);
            ApplyLegendLayout(window);
        }

        /// <summary>
        /// Fill the entire bottom letterbox edge-to-edge with a solid opaque legend bar.
        /// TextScale is driven by NativePanel scale so bitmap glyphs stay readable in screen pixels.
        /// </summary>
        static void ApplyLegendLayout(DaggerfallInventoryWindow window)
        {
            if (legendBar == null || legendLabel == null || window == null || window.ParentPanel == null)
                return;

            Rect parentR = window.ParentPanel.Rectangle;
            Rect nativeR = window.ModernNativePanel != null
                ? window.ModernNativePanel.Rectangle
                : parentR;

            float parentW = window.ParentPanel.Size.x;
            if (parentW < 8f)
                parentW = parentR.width;
            float parentH = window.ParentPanel.Size.y;
            if (parentH < 8f)
                parentH = parentR.height;

            float letterboxBelow = GetLetterboxBelowNative(window);
            const float minBottomLetterbox = 18f;
            float barY;
            float barH;
            if (letterboxBelow >= minBottomLetterbox)
            {
                barY = nativeR.yMax - parentR.yMin;
                barH = letterboxBelow;
            }
            else
            {
                // Wide/folded fallback: compact opaque strip inside the bottom edge
                // instead of hiding the legend with no replacement.
                barH = Mathf.Clamp(parentH * 0.09f, 14f, 22f);
                barY = parentH - barH;
            }

            legendBar.Enabled = true;
            legendBar.BackgroundColor = LegendBg;
            legendBar.HorizontalAlignment = HorizontalAlignment.None;
            legendBar.VerticalAlignment = VerticalAlignment.None;
            legendBar.Position = new Vector2(0f, barY);
            legendBar.Size = new Vector2(parentW, barH);

            float accentH = Mathf.Clamp(barH * 0.08f, 1.5f, 2f);
            if (legendAccent != null)
            {
                legendAccent.Position = new Vector2(0f, 0f);
                legendAccent.Size = new Vector2(parentW, accentH);
                legendAccent.BackgroundColor = LegendGold;
            }

            Vector2 nativeScale = GetNativeScreenScale(window);
            float sx = Mathf.Max(1f, nativeScale.x);
            bool isTrade = window is DaggerfallTradeWindow;
            // Wave 1: trade controller bar stays >= 0.72; inventory keeps prior letterbox sizing.
            float minScale = isTrade ? 0.72f : 1.0f;
            float baseScale = isTrade ? 0.72f * sx : 0.62f * sx;
            float maxScaleForHeight = Mathf.Max(minScale, ((barH - accentH) * 0.42f) / 7f);
            float textScale = Mathf.Clamp(baseScale, minScale, Mathf.Min(4.2f, maxScaleForHeight));

            string text = legendLabel.Text ?? string.Empty;
            legendLabel.TextColor = LegendText;
            legendLabel.TextScale = textScale;
            legendLabel.Text = text;

            float maxW = Mathf.Max(8f, parentW - 24f);
            float textW = legendLabel.TextWidth > 0
                ? legendLabel.TextWidth
                : text.Length * 5.5f * textScale;
            if (textW > maxW && textW > 0.01f)
            {
                float shrunk = textScale * (maxW / textW);
                // Trade bars must stay arm's-length readable; prefer clipping over tiny glyphs.
                textScale = isTrade ? Mathf.Max(0.72f, shrunk) : shrunk;
                legendLabel.TextScale = textScale;
                legendLabel.Text = text;
            }

            // Center in the bar; nudge down by half the accent so text sits clear of the gold line.
            legendLabel.HorizontalAlignment = HorizontalAlignment.Center;
            legendLabel.VerticalAlignment = VerticalAlignment.Middle;
            legendLabel.Position = new Vector2(0f, accentH * 0.5f);
            // Do not force Size — leave TextLabel auto size from RefreshLayout.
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
            legendAccent = null;
            legendLabel = null;

            RemoveFromParent(tradeReadoutBar);
            tradeReadoutBar = null;
            tradeReadoutAccent = null;
            tradeReadoutLabel = null;

            RemoveFromParent(headerBar);
            headerBar = null;
            headerAccent = null;
            ltBadge = null;
            ltBadgeLabel = null;
            rtBadge = null;
            rtBadgeLabel = null;
            headerItemLabel = null;

            // Native overlays are tied to a specific inventory NativePanel -- drop them on close
            // so the next open recreates them on the live panel.
            RemoveFromParent(tabHighlight);
            RemoveFromParent(paneHighlight);
            tabHighlight = null;
            paneHighlight = null;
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
