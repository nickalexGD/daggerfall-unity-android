// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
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

        /// <summary>True on the frame X is released while grid nav is using X for an inventory action.</summary>
        public static bool OwnsInventoryButtonRelease
        {
            get
            {
                return SuppressVirtualCursor
                    && AndroidXboxGamepadAdapter.GetButtonUp(AndroidXboxGamepadAdapter.IdxX);
            }
        }

        const float StickRepeatDelay = 0.28f;
        const float StickRepeatRate = 0.09f;
        const float StickDeadzone = 0.55f;
        const float TriggerEdge = 0.45f;

        static readonly Color FocusGold = new Color(0.98f, 0.82f, 0.22f, 1f);
        static readonly Color LegendBg = new Color(0.07f, 0.07f, 0.09f, 1.0f);
        static readonly Color LegendGold = new Color(0.85f, 0.68f, 0.25f, 0.85f);
        static readonly Color LegendText = new Color(0.95f, 0.92f, 0.78f, 1f);
        static readonly Color HeaderText = new Color(0.96f, 0.93f, 0.82f, 1f);
        static readonly Color CompareBetter = new Color(0.420f, 0.769f, 0.541f, 1f);
        static readonly Color CompareWorse = new Color(0.851f, 0.467f, 0.467f, 1f);
        static readonly Color CompareNeutral = new Color(0.929f, 0.902f, 0.847f, 1f);
        static readonly Color CompareHeader = new Color(0.910f, 0.812f, 0.557f, 1f);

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
        /// <summary>0 = local list, 1 = remote loot list, 2 = right action column, 3 = worn gear (paper doll side).</summary>
        static int focusColumn;
        const int EquippedColumn = 3;
        static int actionFocusIndex;
        static int equippedFocusIndex;
        static readonly List<DaggerfallUnityItem> equippedItems = new List<DaggerfallUnityItem>(27);
        static bool compareToggledOn;
        static DaggerfallUnityItem comparePinnedItem;
        static bool comparePinnedFromRemote;
        static Button sendToWagonBtn;
        static Button equipFromLootBtn;
        static Panel goldReadoutBar;
        static TextLabel goldReadoutLabel;
        static Panel actionColumnHighlight;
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

        // Side-by-side equip comparison card. R3 toggles for loot AND inventory gear
        // (never auto-pops while scrolling).
        const int CompareStatRows = 5;
        const float CompareRefW = 2009f;
        const float CompareRefH = 1517f;
        const float CompareCardRefW = 1560f;
        const float CompareCardRefH = 880f;

        static Panel compareBackdrop;
        static Panel compareCard;
        static Panel compareLeftHeaderStrip;
        static Panel compareRightHeaderStrip;
        static Panel compareLeftTopRule;
        static Panel compareRightTopRule;
        static Panel compareColumnDivider;
        static Panel compareTableDivider;
        static Panel compareFooterDivider;
        static TextLabel compareLeftRole;
        static TextLabel compareLeftTag;
        static TextLabel compareLeftName;
        static TextLabel compareLeftType;
        static TextLabel compareRightRole;
        static Panel compareRightPill;
        static TextLabel compareRightPillLabel;
        static TextLabel compareRightName;
        static TextLabel compareRightType;
        static readonly TextLabel[] compareLeftLabels = new TextLabel[CompareStatRows];
        static readonly TextLabel[] compareLeftValues = new TextLabel[CompareStatRows];
        static readonly TextLabel[] compareRightLabels = new TextLabel[CompareStatRows];
        static readonly TextLabel[] compareRightValues = new TextLabel[CompareStatRows];
        static readonly Panel[] compareMarkers = new Panel[CompareStatRows];
        static readonly Panel[] compareZebra = new Panel[CompareStatRows];
        static readonly Panel[] compareRowRules = new Panel[CompareStatRows];
        static Panel compareFooterA;
        static TextLabel compareFooterALabel;
        static TextLabel compareFooterAText;
        static Panel compareFooterX;
        static TextLabel compareFooterXLabel;
        static TextLabel compareFooterXText;
        static Panel compareFooterB;
        static TextLabel compareFooterBLabel;
        static TextLabel compareFooterBText;
        static Panel compareFooterDot1;
        static Panel compareFooterDot2;
        static bool compareCardBuilt;

        struct CompareStat
        {
            public string Label;
            public string Left;
            public string Right;
            public int Delta; // 1 better, -1 worse, 0 none
            public bool MutedRight;
        }

        static readonly CompareStat[] compareStats = new CompareStat[CompareStatRows];

        static readonly Color CompareLootHeaderText = HexColor("E8CF8E");
        static readonly Color CompareLootHeaderBg = HexColor("2E2518");
        static readonly Color CompareLootTopRule = HexColor("C9A455");
        static readonly Color CompareContainerTag = HexColor("A89878");
        static readonly Color CompareEquipHeaderText = HexColor("A9DCE6");
        static readonly Color CompareEquipHeaderBg = HexColor("18262C");
        static readonly Color CompareEquipTopRule = HexColor("5FA8B8");
        static readonly Color CompareGearPillFill = HexColor("23404A");
        static readonly Color CompareGearPillText = HexColor("CDEDF3");
        static readonly Color CompareCardBg = HexColor("171512");
        static readonly Color CompareCardBorder = HexColor("3A3329");
        static readonly Color CompareBackdrop = new Color(0x0C / 255f, 0x0B / 255f, 0x0A / 255f, 0.92f);
        static readonly Color CompareBetterBright = HexColor("6BC48A");
        static readonly Color CompareWorseBright = HexColor("D97777");
        static readonly Color CompareNeutralBright = HexColor("EDE6D8");
        static readonly Color CompareMuted = HexColor("A69B8A");
        static readonly Color CompareEquippedValue = HexColor("CFC7B9");
        static readonly Color CompareMutedNone = HexColor("8A8072");
        static readonly Color CompareZebra = HexColor("1B1915");
        static readonly Color CompareRowLine = HexColor("26221C");
        static readonly Color CompareColumnLine = HexColor("2E2922");
        static readonly Color CompareItemRight = HexColor("DCD5C8");
        static readonly Color CompareLegendText = HexColor("CFC5B3");
        static readonly Color CompareDot = HexColor("6E6353");

        static Color HexColor(string hex)
        {
            Color c;
            if (ColorUtility.TryParseHtmlString("#" + hex, out c))
                return c;
            return Color.magenta;
        }

        public static void Tick(DaggerfallInventoryWindow window)
        {
            if (window == null || DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableInventoryGridNav)
            {
                SuppressVirtualCursor = false;
                HideCompareCard();
                return;
            }

            bool gamepadActive = AndroidXboxGamepadAdapter.IsGamepadConnected
                || AndroidXboxGamepadAdapter.HasRecentGamepadActivity;

            ItemListScroller local = window.ModernLocalScroller;
            ItemListScroller remote = window.ModernRemoteScroller;

            if (boundWindow != window)
            {
                boundWindow = window;
                seededForBoundWindow = false;
                focusRemote = window.ModernHasRemoteItems && remote != null && remote.Items != null && remote.Items.Count > 0;
                focusColumn = focusRemote ? 1 : 0;
                actionFocusIndex = 0;
                equippedFocusIndex = 0;
                compareToggledOn = false;
                comparePinnedItem = null;
                comparePinnedFromRemote = false;
                TearDownLegend();
            }

            // Touch taps still work for scrolling/clicking, but when a pad is connected (or was
            // recently used) keep selection highlights, tab badges, and the letterbox legend on.
            if (!gamepadActive)
            {
                SuppressVirtualCursor = false;
                HideGamepadOverlays();
                if (local != null)
                    local.SelectionHighlightEnabled = false;
                if (remote != null)
                    remote.SelectionHighlightEnabled = false;
                UpdateSendToWagonButton(window, local != null ? local.SelectedItem : null, true);
                UpdateGoldReadout(window);

                // Touch: no auto-pop compare while browsing — only show when an equippable
                // remote item is the active SelectedItem (explicit tap), never while scrolling lists.
                HideCompareCard();
                return;
            }

            if (local == null)
            {
                SuppressVirtualCursor = false;
                HideCompareCard();
                return;
            }

            SuppressVirtualCursor = true;

            // Seed SelectedIndex=0 on the focused pane as soon as Inventory opens
            if (!seededForBoundWindow)
            {
                if (local.Items != null && local.Items.Count > 0)
                    local.SelectedIndex = 0;
                if (remote != null && remote.Items != null && remote.Items.Count > 0)
                    remote.SelectedIndex = 0;
                seededForBoundWindow = true;
            }

            RefreshEquippedItems(window);

            // Ensure a valid selection exists on the focused pane
            ItemListScroller focused = GetFocused(window, local, remote);
            if (focused != null && focused.SelectedIndex < 0 && focused.Items != null && focused.Items.Count > 0)
                focused.SelectedIndex = 0;

            // Highlight only the focused pane so the gold block reads clearly
            bool onListColumn = focusColumn < 2;
            local.SelectionHighlightEnabled = onListColumn && focused == local;
            if (remote != null)
                remote.SelectionHighlightEnabled = onListColumn && focused == remote;

            HandleColumnSwitch(window, local, remote);
            HandleTabCycle(window);
            if (focusColumn == 2)
                HandleActionColumnNavigate(window);
            else if (focusColumn == EquippedColumn)
                HandleEquippedNavigate(local);
            else
                HandleGridNavigate(window, local, remote, focused);
            HandleCompareToggle(window, local, remote, focused);
            HandleActions(window, local, remote, focused);
            RefreshEquippedItems(window);
            DaggerfallUnityItem listItem = focused != null ? focused.SelectedItem : null;
            bool onEquipped = focusColumn == EquippedColumn;
            UpdateSendToWagonButton(window, onEquipped ? null : listItem, focused == local);
            UpdateTabAndPaneHighlights(window, focused == local);
            UpdateTopHeader(window, onEquipped ? SelectedEquippedItem : listItem);
            UpdateLegend(window, focused == local);
            UpdateTradeReadout(window);
            UpdateGoldReadout(window);
            UpdateActionColumnHighlight(window);

            // R3 toggle only — never auto-pop while scrolling (Nick playtest).
            if (compareToggledOn && comparePinnedItem != null)
                UpdateCompareCard(window, comparePinnedItem, comparePinnedFromRemote, true);
            else
                HideCompareCard();
        }

        static void ResolveCompareItem(
            DaggerfallInventoryWindow window,
            ItemListScroller local,
            ItemListScroller remote,
            ItemListScroller focused,
            out DaggerfallUnityItem item,
            out bool fromRemote)
        {
            item = null;
            fromRemote = false;

            if (focused != null)
            {
                item = focused.SelectedItem;
                fromRemote = focused == remote;
                if (item != null)
                    return;
            }

            // Touch / fallback: prefer scroller SelectedItem, then ModernHoverItem.
            if (remote != null && remote.SelectedItem != null && window.ModernHasRemoteItems
                && remote.SelectedIndex >= 0)
            {
                item = remote.SelectedItem;
                fromRemote = true;
                return;
            }
            if (local != null && local.SelectedItem != null && local.SelectedIndex >= 0)
            {
                item = local.SelectedItem;
                fromRemote = false;
                return;
            }
            if (window.ModernHoverItem != null)
            {
                item = window.ModernHoverItem;
                fromRemote = window.ModernHoverFromRemote;
            }
        }

        public static void OnWindowClose()
        {
            SuppressVirtualCursor = false;
            focusRemote = false;
            focusColumn = 0;
            actionFocusIndex = 0;
            equippedFocusIndex = 0;
            equippedItems.Clear();
            compareToggledOn = false;
            comparePinnedItem = null;
            comparePinnedFromRemote = false;
            nextNavTime = 0f;
            heldDx = heldDy = 0;
            prevLeftTrigger = prevRightTrigger = false;
            boundWindow = null;
            seededForBoundWindow = false;
            if (sendToWagonBtn != null)
                sendToWagonBtn.Enabled = false;
            if (equipFromLootBtn != null)
                equipFromLootBtn.Enabled = false;
            if (goldReadoutBar != null)
                goldReadoutBar.Enabled = false;
            if (actionColumnHighlight != null)
                actionColumnHighlight.Enabled = false;
            HideGamepadOverlays();
            HideCompareCard();
            TearDownLegend();
        }

        static ItemListScroller GetFocused(DaggerfallInventoryWindow window, ItemListScroller local, ItemListScroller remote)
        {
            bool remoteOk = remote != null && remote.Enabled && remote.Items != null && window.ModernHasRemoteItems;
            if (!remoteOk && focusColumn == 1)
                focusColumn = 0;
            focusRemote = focusColumn == 1 && remoteOk;
            if (focusColumn == 2)
                return focusRemote && remoteOk ? remote : local;
            return (focusRemote && remoteOk) ? remote : local;
        }

        static DaggerfallUnityItem SelectedEquippedItem
        {
            get { return equippedItems.Count > 0 ? equippedItems[equippedFocusIndex] : null; }
        }

        /// <summary>Re-read worn gear and keep the equipped cursor valid. Trade windows have no worn-gear column.</summary>
        static void RefreshEquippedItems(DaggerfallInventoryWindow window)
        {
            if (window is DaggerfallTradeWindow)
                equippedItems.Clear();
            else
                window.ModernGetEquippedItems(equippedItems);

            equippedFocusIndex = Mathf.Clamp(equippedFocusIndex, 0, Mathf.Max(0, equippedItems.Count - 1));
            if (equippedItems.Count == 0 && focusColumn == EquippedColumn)
                focusColumn = 0;
        }

        static void HandleColumnSwitch(DaggerfallInventoryWindow window, ItemListScroller local, ItemListScroller remote)
        {
            bool remoteOk = remote != null && remote.Enabled && window.ModernHasRemoteItems
                && remote.Items != null && remote.Items.Count > 0;
            bool equippedOk = equippedItems.Count > 0;
            // LB/RB: jump between worn gear / local / remote / action column.
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxLB))
            {
                if (focusColumn == 2)
                    focusColumn = remoteOk ? 1 : 0;
                else if (focusColumn == 1)
                    focusColumn = 0;
                else if (focusColumn == 0 && equippedOk)
                    focusColumn = EquippedColumn;
                else
                    focusColumn = 2; // wrap to action column
                SyncFocusFromColumn(local, remote, remoteOk);
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB))
            {
                if (focusColumn == 0 && remoteOk)
                    focusColumn = 1;
                else if (focusColumn == 0 || focusColumn == 1)
                    focusColumn = 2;
                else if (focusColumn == 2 && equippedOk)
                    focusColumn = EquippedColumn;
                else
                    focusColumn = 0;
                SyncFocusFromColumn(local, remote, remoteOk);
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
        }

        static void SyncFocusFromColumn(ItemListScroller local, ItemListScroller remote, bool remoteOk)
        {
            focusRemote = focusColumn == 1 && remoteOk;
            if (focusColumn == 0)
            {
                if (local != null && local.SelectedIndex < 0 && local.Items != null && local.Items.Count > 0)
                    local.SelectedIndex = 0;
            }
            else if (focusColumn == 1 && remoteOk)
            {
                if (remote.SelectedIndex < 0)
                    remote.SelectedIndex = 0;
            }
            else if (focusColumn == 2)
                actionFocusIndex = Mathf.Clamp(actionFocusIndex, 0, 5);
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
                    // Cross from player inventory into loot/ground / action column at the grid edge
                    bool remoteOk = remote != null && remote.Enabled && window.ModernHasRemoteItems
                        && remote.Items != null && remote.Items.Count > 0;
                    if (dx > 0 && focused == local && remoteOk)
                    {
                        focusColumn = 1;
                        focusRemote = true;
                        if (remote.SelectedIndex < 0)
                            remote.SelectedIndex = 0;
                        DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                    }
                    else if (dx > 0 && (focused == remote || (!remoteOk && focused == local)))
                    {
                        focusColumn = 2;
                        actionFocusIndex = 0;
                        DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                    }
                    else if (dx < 0 && focused == local && equippedItems.Count > 0)
                    {
                        focusColumn = EquippedColumn;
                        DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                    }
                    else if (dx < 0 && focused == remote)
                    {
                        focusColumn = 0;
                        focusRemote = false;
                        if (local.SelectedIndex < 0 && local.Items != null && local.Items.Count > 0)
                            local.SelectedIndex = 0;
                        DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                    }
                }
            }
        }

        /// <summary>Up / down steps through worn gear, right returns to the backpack list.</summary>
        static void HandleEquippedNavigate(ItemListScroller local)
        {
            int dx, dy;
            ReadColumnNavigation(out dx, out dy);
            if (dx > 0)
            {
                focusColumn = 0;
                SyncFocusFromColumn(local, null, false);
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
            else if (dy != 0)
            {
                int next = Mathf.Clamp(equippedFocusIndex + dy, 0, Mathf.Max(0, equippedItems.Count - 1));
                if (next != equippedFocusIndex)
                {
                    equippedFocusIndex = next;
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                }
            }
        }

        static void HandleActionColumnNavigate(DaggerfallInventoryWindow window)
        {
            int dx, dy;
            ReadColumnNavigation(out dx, out dy);

            if (dx < 0)
            {
                // Leave action column back to remote (if open) or local inventory.
                bool remoteOk = window.ModernHasRemoteItems
                    && window.ModernRemoteScroller != null
                    && window.ModernRemoteScroller.Items != null
                    && window.ModernRemoteScroller.Items.Count > 0;
                focusColumn = remoteOk ? 1 : 0;
                focusRemote = focusColumn == 1;
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                return;
            }

            if (dy != 0)
            {
                actionFocusIndex = Mathf.Clamp(actionFocusIndex + dy, 0, 5);
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
        }

        /// <summary>D-pad / left stick step with hold-to-repeat for the single-column panes.</summary>
        static void ReadColumnNavigation(out int dx, out int dy)
        {
            dx = 0;
            dy = 0;
            int rawDy = 0;
            int rawDx = 0;
            if (AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadUp)) rawDy = -1;
            else if (AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadDown)) rawDy = 1;
            if (AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadLeft)) rawDx = -1;
            else if (AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadRight)) rawDx = 1;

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
        }

        static void HandleCompareToggle(
            DaggerfallInventoryWindow window,
            ItemListScroller local,
            ItemListScroller remote,
            ItemListScroller focused)
        {
            if (!AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxR3))
                return;
            AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxR3);

            // Close compare card with R3 when already open.
            if (compareToggledOn && compareCard != null && compareCard.Enabled)
            {
                compareToggledOn = false;
                comparePinnedItem = null;
                HideCompareCard();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                return;
            }

            if (focusColumn == EquippedColumn)
                return;

            DaggerfallUnityItem item;
            bool fromRemote;
            ResolveCompareItem(window, local, remote, focused, out item, out fromRemote);
            // Comparable equippable gear in loot containers AND while browsing Inventory.
            if (item == null || !IsEquippableGear(item))
                return;

            compareToggledOn = true;
            comparePinnedItem = item;
            comparePinnedFromRemote = fromRemote;
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        static void HandleActions(DaggerfallInventoryWindow window, ItemListScroller local, ItemListScroller remote, ItemListScroller focused)
        {
            bool compareOpen = compareToggledOn && compareCard != null && compareCard.Enabled;

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxB);
                if (InputManager.Instance != null)
                    InputManager.Instance.ConsumeBackButton();
                if (compareOpen)
                {
                    compareToggledOn = false;
                    comparePinnedItem = null;
                    HideCompareCard();
                    return;
                }
                window.ModernCloseWindow();
                return;
            }

            // Compare card owns A / X while open — Equip / Take (loot only) then close cleanly.
            if (compareOpen)
            {
                DaggerfallUnityItem pinned = comparePinnedItem;
                if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA) && pinned != null)
                {
                    AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxA);
                    window.ModernSelectActionMode(DaggerfallInventoryWindow.ActionModes.Equip);
                    window.ModernActivateItem(pinned, !comparePinnedFromRemote);
                    compareToggledOn = false;
                    comparePinnedItem = null;
                    HideCompareCard();
                    return;
                }
                if (comparePinnedFromRemote
                    && AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxX)
                    && pinned != null)
                {
                    AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxX);
                    // Take into inventory without equipping (loot / remote pane only).
                    window.ModernSelectActionMode(DaggerfallInventoryWindow.ActionModes.Remove);
                    window.ModernActivateItem(pinned, false);
                    compareToggledOn = false;
                    comparePinnedItem = null;
                    HideCompareCard();
                    return;
                }
                return;
            }

            // Worn gear: A takes the highlighted piece off.
            if (focusColumn == EquippedColumn)
            {
                if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
                {
                    AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxA);
                    window.ModernUnequip(SelectedEquippedItem);
                }
                return;
            }

            // Action column: A activates Wagon / Info / Equip / Remove / Use / Gold.
            if (focusColumn == 2)
            {
                if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
                {
                    AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxA);
                    ActivateActionColumnButton(window, actionFocusIndex);
                }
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
                // Remote loot stays Take on A; Equip is on X when the item is equippable.
                if (!isLocal)
                    window.ModernSelectActionMode(DaggerfallInventoryWindow.ActionModes.Remove);

                if (trade == null && isLocal && LocalActionEquips(window, item))
                    window.ModernEquipLocal(item);
                else
                    window.ModernActivateItem(item, isLocal);
            }
            else if (trade == null && AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxX))
            {
                // Inventory only -- trade remaps X to confirm above.
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxX);
                if (!isLocal)
                {
                    // Equippable loot gear: one-step Equip from corpse/chest/wagon.
                    // Non-equippable (or empty highlight): Loot All.
                    if (item != null && IsEquippableGear(item))
                        window.ModernEquipFromRemote(item);
                    else
                        window.ModernLootAll();
                }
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

        /// <summary>
        /// A on backpack gear equips it, even when looting has left the window in Remove mode (X drops).
        /// An explicitly chosen Info or Use mode still wins.
        /// </summary>
        static bool LocalActionEquips(DaggerfallInventoryWindow window, DaggerfallUnityItem item)
        {
            return IsEquippableGear(item)
                && window.ModernSelectedActionMode != DaggerfallInventoryWindow.ActionModes.Info
                && window.ModernSelectedActionMode != DaggerfallInventoryWindow.ActionModes.Use;
        }

        static string LocalActionVerb(DaggerfallInventoryWindow window, DaggerfallUnityItem item)
        {
            if (LocalActionEquips(window, item))
                return "Equip";
            switch (window.ModernSelectedActionMode)
            {
                case DaggerfallInventoryWindow.ActionModes.Info: return "Info";
                case DaggerfallInventoryWindow.ActionModes.Use: return "Use";
                case DaggerfallInventoryWindow.ActionModes.Remove: return "Drop";
                default: return "Select";
            }
        }

        static void ActivateActionColumnButton(DaggerfallInventoryWindow window, int index)
        {
            if (window == null)
                return;
            Button btn = null;
            switch (index)
            {
                case 0: btn = window.ModernWagonButton; break;
                case 1: btn = window.ModernInfoButton; break;
                case 2: btn = window.ModernEquipButton; break;
                case 3: btn = window.ModernRemoveButton; break;
                case 4: btn = window.ModernUseButton; break;
                case 5: btn = window.ModernGoldButton; break;
            }
            if (btn != null && btn.Enabled)
                btn.TriggerMouseClick();
        }

        static void UpdateSendToWagonButton(DaggerfallInventoryWindow window, DaggerfallUnityItem item, bool isLocal)
        {
            EnsureSendToWagonButton(window);
            EnsureEquipFromLootButton(window);
            if (sendToWagonBtn != null)
            {
                bool showWagon = WagonQuickTransfer.CanAccessWagon(window)
                    && isLocal
                    && item != null
                    && !item.IsEquipped
                    && item.ItemGroup != ItemGroups.Transportation;
                sendToWagonBtn.Enabled = showWagon;
            }

            if (equipFromLootBtn != null)
            {
                bool showEquip = !isLocal
                    && window != null
                    && window.ModernHasRemoteItems
                    && item != null
                    && IsEquippableGear(item);
                equipFromLootBtn.Enabled = showEquip;
            }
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

        /// <summary>Touch parity for one-step Equip from remote loot (corpse / chest / wagon).</summary>
        static void EnsureEquipFromLootButton(DaggerfallInventoryWindow window)
        {
            if (equipFromLootBtn != null || window == null || window.ModernNativePanel == null)
                return;

            equipFromLootBtn = DaggerfallUI.AddButton(new Rect(216, 162, 100, 12), window.ModernNativePanel);
            equipFromLootBtn.BackgroundColor = new Color(0.12f, 0.14f, 0.1f, 0.9f);
            equipFromLootBtn.Outline.Enabled = true;
            equipFromLootBtn.Outline.Color = new Color(0xC9 / 255f, 0xA4 / 255f, 0x5C / 255f, 1f);
            equipFromLootBtn.Label.Text = "Equip";
            equipFromLootBtn.Label.TextColor = new Color(0.98f, 0.9f, 0.55f, 1f);
            equipFromLootBtn.Label.ShadowColor = Color.clear;
            equipFromLootBtn.Label.TextScale = 0.6f;
            equipFromLootBtn.OnMouseClick += (s, p) =>
            {
                ItemListScroller remote = window.ModernRemoteScroller;
                DaggerfallUnityItem selected = remote != null ? remote.SelectedItem : null;
                if (selected != null && IsEquippableGear(selected))
                    window.ModernEquipFromRemote(selected);
            };
            equipFromLootBtn.Enabled = false;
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
            if (focusColumn == EquippedColumn)
                paneRect = window.ModernGetEquippedRect(SelectedEquippedItem);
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
            if (item.IsEquipped)
                sb.Append("Equipped (").Append(FormatEquipSlotName(item.EquipSlot)).Append("): ");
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
            if (actionColumnHighlight != null) actionColumnHighlight.Enabled = false;
            // Touch mode: restore the (Android-enlarged) classic info panel unless compare card owns the letterbox.
            if (boundWindow != null && boundWindow.ModernItemInfoPanel != null
                && (compareCard == null || !compareCard.Enabled))
                boundWindow.ModernItemInfoPanel.Enabled = true;
        }

        static void HideCompareCard()
        {
            if (compareCard != null)
                compareCard.Enabled = false;
            if (compareBackdrop != null)
                compareBackdrop.Enabled = false;
        }

        /// <summary>
        /// Weapons, armor/shields, clothing, and jewellery/accessories that can be equipped.
        /// </summary>
        public static bool IsEquippableGear(DaggerfallUnityItem item)
        {
            if (item == null)
                return false;
            switch (item.ItemGroup)
            {
                case ItemGroups.Weapons:
                case ItemGroups.Armor:
                case ItemGroups.MensClothing:
                case ItemGroups.WomensClothing:
                case ItemGroups.Jewellery:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Pure legend / toggle semantics for Unity Visual Verification (no auto-pop).
        /// </summary>
        public static bool RunCompareSemanticsSelfCheck(out string detail)
        {
            // Equippable loot AND inventory must advertise [R3] Compare.
            string lootHint = FormatCompareLegendHint(true);
            string invHint = FormatCompareLegendHint(true);
            string noneHint = FormatCompareLegendHint(false);
            if (lootHint.IndexOf("[R3] Compare", System.StringComparison.Ordinal) < 0
                || invHint.IndexOf("[R3] Compare", System.StringComparison.Ordinal) < 0)
            {
                detail = "Missing [R3] Compare legend hint for equippable gear";
                return false;
            }
            if (!string.IsNullOrEmpty(noneHint))
            {
                detail = "Non-equippable gear must not show [R3] Compare";
                return false;
            }

            string lootLegend = BuildControllerLegendText(
                lootOpen: true, localFocused: false, equippableSelected: true,
                compareOpen: false, compareFromRemote: true);
            string invLegend = BuildControllerLegendText(
                lootOpen: false, localFocused: true, equippableSelected: true,
                compareOpen: false, compareFromRemote: false);
            if (lootLegend.IndexOf("[R3] Compare", System.StringComparison.Ordinal) < 0
                || invLegend.IndexOf("[R3] Compare", System.StringComparison.Ordinal) < 0)
            {
                detail = "Controller legend missing [R3] Compare (loot='" + lootLegend
                    + "' inv='" + invLegend + "')";
                return false;
            }
            if (lootLegend.IndexOf("[X] Equip", System.StringComparison.Ordinal) < 0
                || lootLegend.IndexOf("[A] Take", System.StringComparison.Ordinal) < 0)
            {
                detail = "Loot legend must advertise [A] Take and [X] Equip for equippable gear: "
                    + lootLegend;
                return false;
            }

            // Toggle-off state: compare must not auto-pop.
            bool wasToggled = compareToggledOn;
            DaggerfallUnityItem wasPinned = comparePinnedItem;
            bool wasRemote = comparePinnedFromRemote;
            compareToggledOn = false;
            comparePinnedItem = null;
            bool autoHidden = !compareToggledOn && comparePinnedItem == null;
            compareToggledOn = wasToggled;
            comparePinnedItem = wasPinned;
            comparePinnedFromRemote = wasRemote;
            if (!autoHidden)
            {
                detail = "Compare must stay closed until R3 toggle (no auto-pop)";
                return false;
            }

            detail = "OK: [R3] Compare + direct loot [X] Equip; no auto-pop";
            return true;
        }

        /// <summary>PlayMode / CI: direct loot-equip legend must not collide with Take / Compare.</summary>
        public static bool RunDirectLootEquipSelfCheck(out string detail)
        {
            string equippable = BuildControllerLegendText(
                lootOpen: true, localFocused: false, equippableSelected: true,
                compareOpen: false, compareFromRemote: true);
            string nonEquip = BuildControllerLegendText(
                lootOpen: true, localFocused: false, equippableSelected: false,
                compareOpen: false, compareFromRemote: true);
            if (equippable.IndexOf("[X] Equip", System.StringComparison.Ordinal) < 0)
            {
                detail = "Equippable remote loot must show [X] Equip: " + equippable;
                return false;
            }
            if (equippable.IndexOf("[A] Take", System.StringComparison.Ordinal) < 0)
            {
                detail = "Equippable remote loot must keep [A] Take: " + equippable;
                return false;
            }
            if (nonEquip.IndexOf("[X] Loot All", System.StringComparison.Ordinal) < 0)
            {
                detail = "Non-equippable remote loot must keep [X] Loot All: " + nonEquip;
                return false;
            }
            detail = "OK: remote loot [A] Take / [X] Equip (gear) or Loot All";
            return true;
        }

        public static string FormatCompareLegendHint(bool equippableSelected)
        {
            return equippableSelected ? "    [R3] Compare" : string.Empty;
        }

        public static string BuildControllerLegendText(
            bool lootOpen,
            bool localFocused,
            bool equippableSelected,
            bool compareOpen,
            bool compareFromRemote,
            string localAction = null)
        {
            if (compareOpen)
            {
                if (compareFromRemote)
                    return "[A] Equip    [X] Take    [B]/R3] Close";
                return "[A] Equip    [B]/R3] Close";
            }

            string r3Part = equippableSelected ? FormatCompareLegendHint(true) : string.Empty;
            // Inventory gear (local) and loot (remote) both advertise Compare when equippable.
            if (!equippableSelected)
                r3Part = string.Empty;
            else if (localFocused || lootOpen)
                r3Part = FormatCompareLegendHint(true);

            if (lootOpen && !localFocused)
            {
                // Nick: equip straight from corpse/chest without Take → exit → Inventory.
                string xAction = equippableSelected ? "Equip" : "Loot All";
                return "[D-Pad] Move    [LT/RT] Tabs    [LB/RB] Column    [A] Take    [X] "
                    + xAction + r3Part + "    [B] Close";
            }

            string localX = "Drop";
            string localA = localAction ?? (equippableSelected ? "Equip" : "Select");
            return "[D-Pad] Move    [LT/RT] Tabs    [LB/RB] Column    [A] " + localA + "    [X] "
                + localX + r3Part + "    [B] Close";
        }

        static EquipSlots ResolveCompareSlot(DaggerfallUnityItem item, ItemEquipTable table)
        {
            if (item == null || table == null)
                return EquipSlots.None;

            // Prefer DFU item/table resolution (armor body slots, shields → LeftHand, weapons → hands).
            EquipSlots slot = item.GetEquipSlot();
            if (slot == EquipSlots.None)
                slot = table.GetEquipSlot(item);

            if (item.ItemGroup == ItemGroups.Weapons)
            {
                ItemHands hands = ItemEquipTable.GetItemHands(item);
                if (hands == ItemHands.LeftOnly)
                    return EquipSlots.LeftHand;
                // Two-handed / right-hand / either → compare against RightHand (shields stay LeftHand).
                if (slot == EquipSlots.None || slot == EquipSlots.RightHand || hands == ItemHands.Both
                    || hands == ItemHands.RightOnly || hands == ItemHands.Either)
                    return EquipSlots.RightHand;
            }

            if (item.IsShield)
                return EquipSlots.LeftHand;

            return slot;
        }

        static string FormatEquipSlotName(EquipSlots slot)
        {
            switch (slot)
            {
                case EquipSlots.Head: return "Head";
                case EquipSlots.RightArm: return "Right Arm";
                case EquipSlots.LeftArm: return "Left Arm";
                case EquipSlots.ChestArmor: return "Chest";
                case EquipSlots.Gloves: return "Gloves";
                case EquipSlots.LegsArmor: return "Legs";
                case EquipSlots.Feet: return "Feet";
                case EquipSlots.RightHand: return "Right Hand";
                case EquipSlots.LeftHand: return "Left Hand";
                case EquipSlots.Cloak1: return "Cloak";
                case EquipSlots.Cloak2: return "Cloak";
                case EquipSlots.ChestClothes: return "Torso";
                case EquipSlots.LegsClothes: return "Lower Body";
                default:
                    if (slot == EquipSlots.None)
                        return "Slot";
                    // Paired accessory slots are named Ring0 / Ring1, Amulet0 / Amulet1 and so on.
                    return slot.ToString().TrimEnd('0', '1');
            }
        }

        /// <summary>
        /// Empty EQUIPPED subtitle — e.g. "No Helm Equipped" / "No Weapon Equipped".
        /// </summary>
        static string FormatEmptyEquippedLabel(EquipSlots slot, DaggerfallUnityItem lootItem)
        {
            string noun;
            switch (slot)
            {
                case EquipSlots.Head: noun = "Helm"; break;
                case EquipSlots.RightArm: noun = "Right Arm"; break;
                case EquipSlots.LeftArm: noun = "Left Arm"; break;
                case EquipSlots.ChestArmor: noun = "Chest Armor"; break;
                case EquipSlots.Gloves: noun = "Gloves"; break;
                case EquipSlots.LegsArmor: noun = "Leg Armor"; break;
                case EquipSlots.Feet: noun = "Boots"; break;
                case EquipSlots.RightHand:
                case EquipSlots.LeftHand:
                    if (lootItem != null && lootItem.IsShield)
                        noun = "Shield";
                    else if (lootItem != null && lootItem.ItemGroup == ItemGroups.Weapons)
                        noun = "Weapon";
                    else
                        noun = slot == EquipSlots.LeftHand ? "Off-Hand" : "Weapon";
                    break;
                case EquipSlots.Cloak1:
                case EquipSlots.Cloak2:
                    noun = "Cloak";
                    break;
                default:
                    if (lootItem != null && lootItem.ItemGroup == ItemGroups.Weapons)
                        noun = "Weapon";
                    else if (lootItem != null && lootItem.ItemGroup == ItemGroups.Armor)
                        noun = "Armor";
                    else
                        noun = FormatEquipSlotName(slot);
                    break;
            }
            return "No " + noun + " Equipped";
        }

        static void UpdateCompareCard(
            DaggerfallInventoryWindow window,
            DaggerfallUnityItem item,
            bool fromRemote,
            bool gamepadChrome)
        {
            // Loot containers AND Inventory gear — R3 toggle only (never auto-pop).
            if (item == null || window == null || window.ParentPanel == null)
            {
                HideCompareCard();
                if (!gamepadChrome && window != null && window.ModernItemInfoPanel != null)
                    window.ModernItemInfoPanel.Enabled = true;
                return;
            }

            if (!IsEquippableGear(item)
                || GameManager.Instance == null
                || GameManager.Instance.PlayerEntity == null
                || GameManager.Instance.PlayerEntity.ItemEquipTable == null)
            {
                HideCompareCard();
                // Touch mode: restore classic info panel when comparison is not applicable.
                if (!gamepadChrome && window.ModernItemInfoPanel != null)
                    window.ModernItemInfoPanel.Enabled = true;
                return;
            }

            EnsureCompareCard(window);
            if (compareCard == null)
                return;

            var table = GameManager.Instance.PlayerEntity.ItemEquipTable;
            EquipSlots slot = ResolveCompareSlot(item, table);
            DaggerfallUnityItem equipped = slot != EquipSlots.None ? table.GetItem(slot) : null;
            // When browsing own Inventory, skip self-vs-self if the selected item is already equipped.
            if (!fromRemote && equipped != null && ReferenceEquals(equipped, item))
                equipped = item;

            if (fromRemote)
            {
                compareLeftRole.Text = "LOOT";
                compareLeftRole.TextColor = CompareLootHeaderText;
                if (compareLeftTag != null)
                    compareLeftTag.Text = "CONTAINER";
            }
            else
            {
                compareLeftRole.Text = "SELECTED";
                compareLeftRole.TextColor = CompareLootHeaderText;
                if (compareLeftTag != null)
                    compareLeftTag.Text = "INVENTORY";
            }
            compareLeftName.Text = DisplayItemName(item);
            if (compareLeftType != null)
                compareLeftType.Text = ItemTypeLabel(item);
            compareRightRole.Text = "EQUIPPED";
            compareRightRole.TextColor = CompareEquipHeaderText;
            if (equipped != null)
            {
                compareRightName.Text = DisplayItemName(equipped);
                compareRightName.TextColor = CompareItemRight;
                if (compareRightType != null)
                    compareRightType.Text = ItemTypeLabel(equipped);
            }
            else
            {
                // Polish empty EQUIPPED side so every selected/loot stat reads as a clear ▲ upgrade.
                compareRightName.Text = FormatEmptyEquippedLabel(slot, item);
                compareRightName.TextColor = CompareMuted;
                if (compareRightType != null)
                    compareRightType.Text = "—";
            }

            // Fill stats before layout so card height matches active row count (v6).
            FillCompareStats(item, equipped);
            ApplyCompareCardLayout(window, gamepadChrome);

            compareCard.Enabled = true;
            if (window.ModernItemInfoPanel != null)
                window.ModernItemInfoPanel.Enabled = false;

            // Compare card owns the letterbox readout — hide the single-line header to avoid overlap.
            if (headerBar != null)
                headerBar.Enabled = false;
        }

        static void EnsureCompareCard(DaggerfallInventoryWindow window)
        {
            if (window == null || window.ParentPanel == null)
                return;

            if (compareCard != null && compareCard.Parent == window.ParentPanel && compareCardBuilt)
                return;

            RemoveFromParent(compareBackdrop);
            RemoveFromParent(compareCard);
            compareBackdrop = null;
            compareCard = null;
            compareLeftHeaderStrip = null;
            compareRightHeaderStrip = null;
            compareLeftRole = null;
            compareLeftName = null;
            compareRightRole = null;
            compareRightName = null;
            for (int i = 0; i < CompareStatRows; i++)
            {
                compareLeftLabels[i] = null;
                compareLeftValues[i] = null;
                compareRightLabels[i] = null;
                compareRightValues[i] = null;
                compareMarkers[i] = null;
                compareZebra[i] = null;
                compareRowRules[i] = null;
            }
            compareCardBuilt = false;

            compareBackdrop = new Panel
            {
                BackgroundColor = CompareBackdrop,
                Enabled = false,
                HorizontalAlignment = HorizontalAlignment.None,
                VerticalAlignment = VerticalAlignment.None
            };
            window.ParentPanel.Components.Add(compareBackdrop);

            compareCard = new Panel
            {
                BackgroundColor = Color.clear,
                Enabled = false,
                HorizontalAlignment = HorizontalAlignment.None,
                VerticalAlignment = VerticalAlignment.None
            };
            compareCard.Outline.Enabled = false;
            window.ParentPanel.Components.Add(compareCard);

            compareLeftHeaderStrip = new Panel { BackgroundColor = CompareLootHeaderBg };
            compareRightHeaderStrip = new Panel { BackgroundColor = CompareEquipHeaderBg };
            compareLeftTopRule = new Panel { BackgroundColor = CompareLootTopRule };
            compareRightTopRule = new Panel { BackgroundColor = CompareEquipTopRule };
            compareColumnDivider = new Panel { BackgroundColor = CompareColumnLine };
            compareTableDivider = new Panel { BackgroundColor = HexColor("342E25") };
            compareFooterDivider = new Panel { BackgroundColor = CompareColumnLine };
            compareCard.Components.Add(compareLeftHeaderStrip);
            compareCard.Components.Add(compareRightHeaderStrip);
            compareCard.Components.Add(compareLeftTopRule);
            compareCard.Components.Add(compareRightTopRule);
            compareCard.Components.Add(compareColumnDivider);
            compareCard.Components.Add(compareTableDivider);
            compareCard.Components.Add(compareFooterDivider);

            compareLeftRole = MakeV7Label(CompareLootHeaderText, ModernV7Fonts.CinzelMedium, 44f);
            compareLeftTag = MakeV7Label(CompareContainerTag, ModernV7Fonts.GaramondSemiBold, 26f);
            compareLeftTag.HorizontalAlignment = HorizontalAlignment.Right;
            compareLeftName = MakeV7Label(CompareNeutralBright, ModernV7Fonts.GaramondSemiBold, 54f);
            compareLeftType = MakeV7Label(CompareMuted, ModernV7Fonts.GaramondRegular, 34f);
            compareRightRole = MakeV7Label(CompareEquipHeaderText, ModernV7Fonts.CinzelMedium, 44f);
            compareRightName = MakeV7Label(CompareItemRight, ModernV7Fonts.GaramondSemiBold, 54f);
            compareRightType = MakeV7Label(CompareMuted, ModernV7Fonts.GaramondRegular, 34f);
            compareCard.Components.Add(compareLeftRole);
            compareCard.Components.Add(compareLeftTag);
            compareCard.Components.Add(compareLeftName);
            compareCard.Components.Add(compareLeftType);
            compareCard.Components.Add(compareRightRole);
            compareCard.Components.Add(compareRightName);
            compareCard.Components.Add(compareRightType);

            compareRightPill = new Panel { BackgroundColor = Color.clear };
            compareCard.Components.Add(compareRightPill);
            compareRightPillLabel = MakeV7Label(CompareGearPillText, ModernV7Fonts.GaramondSemiBold, 26f);
            compareRightPillLabel.Text = "YOUR GEAR";
            compareRightPill.Components.Add(compareRightPillLabel);

            for (int i = 0; i < CompareStatRows; i++)
            {
                compareZebra[i] = new Panel { BackgroundColor = CompareZebra, Enabled = false };
                compareRowRules[i] = new Panel { BackgroundColor = CompareRowLine, Enabled = false };
                compareCard.Components.Add(compareZebra[i]);
                compareCard.Components.Add(compareRowRules[i]);
                compareLeftLabels[i] = MakeV7Label(CompareMuted, ModernV7Fonts.GaramondRegular, 40f);
                compareLeftValues[i] = MakeV7Label(CompareBetterBright, ModernV7Fonts.GaramondMedium, 44f);
                compareLeftValues[i].HorizontalAlignment = HorizontalAlignment.Right;
                compareRightLabels[i] = MakeV7Label(CompareMuted, ModernV7Fonts.GaramondRegular, 40f);
                compareRightValues[i] = MakeV7Label(CompareEquippedValue, ModernV7Fonts.GaramondMedium, 44f);
                compareRightValues[i].HorizontalAlignment = HorizontalAlignment.Right;
                compareMarkers[i] = new Panel { BackgroundColor = Color.clear, Enabled = false };
                compareCard.Components.Add(compareLeftLabels[i]);
                compareCard.Components.Add(compareLeftValues[i]);
                compareCard.Components.Add(compareRightLabels[i]);
                compareCard.Components.Add(compareRightValues[i]);
                compareCard.Components.Add(compareMarkers[i]);
            }

            compareFooterA = MakeLootKeycap(compareCard, "A", out compareFooterALabel);
            compareFooterAText = MakeV7Label(CompareLegendText, ModernV7Fonts.GaramondMedium, 34f);
            compareFooterAText.Text = "Equip";
            compareFooterX = MakeLootKeycap(compareCard, "X", out compareFooterXLabel);
            compareFooterXText = MakeV7Label(CompareLegendText, ModernV7Fonts.GaramondMedium, 34f);
            compareFooterXText.Text = "Take";
            compareFooterB = MakeLootKeycap(compareCard, "B", out compareFooterBLabel);
            compareFooterBText = MakeV7Label(CompareLegendText, ModernV7Fonts.GaramondMedium, 34f);
            compareFooterBText.Text = "Close";
            compareFooterDot1 = new Panel { BackgroundColor = CompareDot };
            compareFooterDot2 = new Panel { BackgroundColor = CompareDot };
            compareCard.Components.Add(compareFooterAText);
            compareCard.Components.Add(compareFooterXText);
            compareCard.Components.Add(compareFooterBText);
            compareCard.Components.Add(compareFooterDot1);
            compareCard.Components.Add(compareFooterDot2);

            compareCardBuilt = true;
        }

        static TextLabel MakeCompareLabel(Color color, float scale)
        {
            return new TextLabel
            {
                TextColor = color,
                ShadowColor = Color.clear,
                TextScale = scale,
                WrapText = true,
                WrapWords = true,
                HorizontalAlignment = HorizontalAlignment.None,
                VerticalAlignment = VerticalAlignment.None,
                Text = string.Empty
            };
        }

        /// <summary>
        /// v7 loot comparison card: 1560×880, centered, container/corpse only.
        /// </summary>
        static void ApplyCompareCardLayout(DaggerfallInventoryWindow window, bool gamepadChrome)
        {
            if (compareCard == null || window == null || window.ParentPanel == null)
                return;

            float pw = window.ParentPanel.Size.x;
            float ph = window.ParentPanel.Size.y;
            if (pw < 8f || ph < 8f)
            {
                Rect parentR = window.ParentPanel.Rectangle;
                pw = parentR.width;
                ph = parentR.height;
            }

            float s = Mathf.Min(pw / CompareRefW, ph / CompareRefH);
            if (s < 0.35f)
                s = 0.35f;
            float cardW = CompareCardRefW * s;
            float cardH = CompareCardRefH * s;
            float cardX = (pw - cardW) * 0.5f;
            float cardY = (ph - cardH) * 0.5f;

            if (compareBackdrop != null)
            {
                compareBackdrop.Enabled = true;
                compareBackdrop.Position = Vector2.zero;
                compareBackdrop.Size = new Vector2(pw, ph);
                compareBackdrop.BackgroundColor = CompareBackdrop;
            }

            compareCard.Position = new Vector2(cardX, cardY);
            compareCard.Size = new Vector2(cardW, cardH);
            compareCard.BackgroundTexture = ModernV7Chrome.RoundedCard(
                Mathf.Max(8, Mathf.RoundToInt(cardW)),
                Mathf.Max(8, Mathf.RoundToInt(cardH)),
                Mathf.Max(4, Mathf.RoundToInt(14f * s)),
                CompareCardBg, CompareCardBorder, Mathf.Max(2, Mathf.RoundToInt(2f * s)));
            compareCard.BackgroundColor = Color.clear;
            compareCard.Outline.Enabled = false;

            float headerH = 106f * s;
            float mid = cardW * 0.5f;
            float leftPad = 56f * s;
            float rightPad = mid + 56f * s;
            float leftRight = mid - 56f * s;
            float rightRight = cardW - 56f * s;

            if (compareLeftHeaderStrip != null)
            {
                compareLeftHeaderStrip.Position = new Vector2(2f * s, 2f * s);
                compareLeftHeaderStrip.Size = new Vector2(mid - 2f * s, headerH);
                compareLeftHeaderStrip.BackgroundColor = CompareLootHeaderBg;
            }
            if (compareRightHeaderStrip != null)
            {
                compareRightHeaderStrip.Position = new Vector2(mid, 2f * s);
                compareRightHeaderStrip.Size = new Vector2(mid - 2f * s, headerH);
                compareRightHeaderStrip.BackgroundColor = CompareEquipHeaderBg;
            }
            if (compareLeftTopRule != null)
            {
                compareLeftTopRule.Position = new Vector2(2f * s, 2f * s);
                compareLeftTopRule.Size = new Vector2(mid - 2f * s, Mathf.Max(2f, 3f * s));
            }
            if (compareRightTopRule != null)
            {
                compareRightTopRule.Position = new Vector2(mid, 2f * s);
                compareRightTopRule.Size = new Vector2(mid - 2f * s, Mathf.Max(2f, 3f * s));
            }

            if (compareLeftRole != null)
            {
                compareLeftRole.Text = "LOOT";
                compareLeftRole.TextColor = CompareLootHeaderText;
            }
            LayoutV7(compareLeftRole, leftPad, 28f * s, leftRight - leftPad, 52f * s, ModernV7Fonts.CinzelMedium, 44f, s);
            if (compareLeftTag != null)
            {
                compareLeftTag.Text = "CONTAINER";
                compareLeftTag.TextColor = CompareContainerTag;
            }
            LayoutV7Right(compareLeftTag, leftPad, 28f * s, leftRight - leftPad, 52f * s, ModernV7Fonts.GaramondSemiBold, 26f, s);
            if (compareRightRole != null)
            {
                compareRightRole.Text = "EQUIPPED";
                compareRightRole.TextColor = CompareEquipHeaderText;
            }
            LayoutV7(compareRightRole, rightPad, 28f * s, 280f * s, 52f * s, ModernV7Fonts.CinzelMedium, 44f, s);

            float pillW = 224f * s;
            float pillH = 50f * s;
            if (compareRightPill != null)
            {
                compareRightPill.Position = new Vector2(rightRight - pillW, (headerH - pillH) * 0.5f + 2f * s);
                compareRightPill.Size = new Vector2(pillW, pillH);
                compareRightPill.BackgroundTexture = ModernV7Chrome.RoundedCard(
                    Mathf.Max(8, Mathf.RoundToInt(pillW)),
                    Mathf.Max(8, Mathf.RoundToInt(pillH)),
                    Mathf.Max(2, Mathf.RoundToInt(pillH * 0.5f)),
                    CompareGearPillFill, CompareEquipTopRule, Mathf.Max(1, Mathf.RoundToInt(s)));
                compareRightPill.BackgroundColor = Color.clear;
            }
            if (compareRightPillLabel != null)
            {
                compareRightPillLabel.Text = "YOUR GEAR";
                compareRightPillLabel.TextColor = CompareGearPillText;
                ModernV7Fonts.Apply(compareRightPillLabel, ModernV7Fonts.GaramondSemiBold, 26f, s);
                // Match LootCompareVerifyWindow: -0.15 TextHeight (shared -0.20 overshoots 50px pill).
                ModernV7Chrome.CenterLabelInBox(compareRightPillLabel, pillW, pillH, opticalNudge: false);
                float pTh = Mathf.Max(1f, compareRightPillLabel.TextHeight);
                compareRightPillLabel.Position = new Vector2(
                    compareRightPillLabel.Position.x,
                    Mathf.Round((pillH - pTh) * 0.5f - pTh * 0.15f));
            }

            LayoutV7(compareLeftName, leftPad, 168f * s, leftRight - leftPad, 64f * s, ModernV7Fonts.GaramondSemiBold, 54f, s);
            LayoutV7(compareRightName, rightPad, 168f * s, rightRight - rightPad, 64f * s, ModernV7Fonts.GaramondSemiBold, 54f, s);
            if (compareLeftType != null) compareLeftType.TextColor = CompareMuted;
            if (compareRightType != null) compareRightType.TextColor = CompareMuted;
            LayoutV7(compareLeftType, leftPad, 228f * s, leftRight - leftPad, 40f * s, ModernV7Fonts.GaramondRegular, 34f, s);
            LayoutV7(compareRightType, rightPad, 228f * s, rightRight - rightPad, 40f * s, ModernV7Fonts.GaramondRegular, 34f, s);

            if (compareTableDivider != null)
            {
                compareTableDivider.Position = new Vector2(2f * s, 290f * s);
                compareTableDivider.Size = new Vector2(cardW - 4f * s, Mathf.Max(1f, s));
            }
            if (compareColumnDivider != null)
            {
                compareColumnDivider.Position = new Vector2(mid, 106f * s);
                compareColumnDivider.Size = new Vector2(Mathf.Max(1f, s), cardH - 106f * s);
            }

            float rowH = 76f * s;
            float tableTop = 291f * s;
            for (int i = 0; i < CompareStatRows; i++)
            {
                bool active = !string.IsNullOrEmpty(compareStats[i].Label);
                float rowY = tableTop + i * rowH;
                if (compareZebra[i] != null)
                {
                    compareZebra[i].Enabled = active && (i == 1 || i == 3);
                    compareZebra[i].Position = new Vector2(2f * s, rowY);
                    compareZebra[i].Size = new Vector2(cardW - 4f * s, rowH);
                }
                if (compareRowRules[i] != null)
                {
                    compareRowRules[i].Enabled = active && i > 0;
                    compareRowRules[i].Position = new Vector2(leftPad, rowY);
                    compareRowRules[i].Size = new Vector2(cardW - leftPad * 2f, Mathf.Max(1f, s));
                }
                if (compareLeftLabels[i] != null) compareLeftLabels[i].Enabled = active;
                if (compareLeftValues[i] != null) compareLeftValues[i].Enabled = active;
                if (compareRightLabels[i] != null) compareRightLabels[i].Enabled = active;
                if (compareRightValues[i] != null) compareRightValues[i].Enabled = active;
                if (compareMarkers[i] != null) compareMarkers[i].Enabled = false;
                if (!active)
                    continue;

                CompareStat st = compareStats[i];
                if (compareLeftLabels[i] != null)
                {
                    compareLeftLabels[i].Text = st.Label;
                    compareLeftLabels[i].TextColor = CompareMuted;
                }
                if (compareRightLabels[i] != null)
                {
                    compareRightLabels[i].Text = st.Label;
                    compareRightLabels[i].TextColor = CompareMuted;
                }
                LayoutV7(compareLeftLabels[i], leftPad, rowY, 220f * s, rowH, ModernV7Fonts.GaramondRegular, 40f, s);
                LayoutV7(compareRightLabels[i], rightPad, rowY, 220f * s, rowH, ModernV7Fonts.GaramondRegular, 40f, s);

                bool hasMark = st.Delta != 0;
                float valueRight = hasMark ? (leftRight - 36f * s) : leftRight;
                if (compareLeftValues[i] != null)
                {
                    compareLeftValues[i].Text = st.Left ?? string.Empty;
                    compareLeftValues[i].TextColor = hasMark
                        ? (st.Delta > 0 ? CompareBetterBright : CompareWorseBright)
                        : (IsNoneValue(st.Left) ? CompareMutedNone : CompareNeutralBright);
                }
                if (compareRightValues[i] != null)
                {
                    compareRightValues[i].Text = st.Right ?? string.Empty;
                    compareRightValues[i].TextColor = st.MutedRight || IsNoneValue(st.Right)
                        ? CompareMutedNone
                        : CompareEquippedValue;
                }
                LayoutV7Right(compareLeftValues[i], leftPad, rowY, valueRight - leftPad, rowH, ModernV7Fonts.GaramondMedium, 44f, s);
                LayoutV7Right(compareRightValues[i], rightPad, rowY, rightRight - rightPad, rowH, ModernV7Fonts.GaramondMedium, 44f, s);
                if (hasMark && compareMarkers[i] != null)
                {
                    float mw = 16f * s;
                    float mh = 17f * s;
                    compareMarkers[i].Enabled = true;
                    compareMarkers[i].Position = new Vector2(leftRight - 28f * s, rowY + (rowH - mh) * 0.5f);
                    compareMarkers[i].Size = new Vector2(mw, mh);
                    compareMarkers[i].BackgroundTexture = ModernV7Chrome.DeltaTriangle(
                        Mathf.Max(4, Mathf.RoundToInt(mw)),
                        Mathf.Max(4, Mathf.RoundToInt(mh)),
                        st.Delta > 0 ? CompareBetterBright : CompareWorseBright,
                        st.Delta > 0);
                    compareMarkers[i].BackgroundColor = Color.clear;
                }
            }

            if (compareFooterDivider != null)
            {
                compareFooterDivider.Position = new Vector2(2f * s, 671f * s);
                compareFooterDivider.Size = new Vector2(cardW - 4f * s, Mathf.Max(1f, s));
            }

            LayoutLootFooter(cardW, s, comparePinnedFromRemote);
            _ = gamepadChrome;
        }

        static void LayoutLootFooter(float cardW, float s, bool showTake)
        {
            float keyH = 44f * s;
            float midY = 775f * s;
            float gap = 16f * s;
            float groupGap = 80f * s;
            float aW = LootKeycapWidth("A", s);
            float xW = LootKeycapWidth("X", s);
            float bW = LootKeycapWidth("B", s);
            float equipW = ModernV7Chrome.ApproximateTextWidth("Equip", 34f * s);
            float takeW = ModernV7Chrome.ApproximateTextWidth("Take", 34f * s);
            float closeW = ModernV7Chrome.ApproximateTextWidth("Close", 34f * s);
            float total = showTake
                ? aW + gap + equipW + groupGap + xW + gap + takeW + groupGap + bW + gap + closeW
                : aW + gap + equipW + groupGap + bW + gap + closeW;
            // ApproximateTextWidth undershoots SDF advances → group sits ~6px right; bias left.
            float x = (cardW - total) * 0.5f - 6f * s;
            LayoutLootKeycap(compareFooterA, compareFooterALabel, x, midY - keyH * 0.5f, "A", s);
            x += aW + gap;
            if (compareFooterAText != null)
            {
                compareFooterAText.Text = "Equip";
                compareFooterAText.TextColor = CompareLegendText;
                ModernV7Fonts.Apply(compareFooterAText, ModernV7Fonts.GaramondMedium, 34f, s);
                ModernV7Chrome.PlaceLabelCenteredAt(compareFooterAText, x + equipW * 0.5f, midY, opticalNudge: false);
                float aTh = Mathf.Max(1f, compareFooterAText.TextHeight);
                compareFooterAText.Position = new Vector2(
                    compareFooterAText.Position.x,
                    Mathf.Round(midY - aTh * 0.5f - aTh * 0.15f));
            }
            x += equipW + groupGap * 0.5f;
            if (showTake)
            {
                PlaceDot(compareFooterDot1, x, midY, s);
                x += groupGap * 0.5f;
                if (compareFooterX != null) compareFooterX.Enabled = true;
                if (compareFooterXText != null) compareFooterXText.Enabled = true;
                LayoutLootKeycap(compareFooterX, compareFooterXLabel, x, midY - keyH * 0.5f, "X", s);
                x += xW + gap;
                if (compareFooterXText != null)
                {
                    compareFooterXText.Text = "Take";
                    compareFooterXText.TextColor = CompareLegendText;
                    ModernV7Fonts.Apply(compareFooterXText, ModernV7Fonts.GaramondMedium, 34f, s);
                    ModernV7Chrome.PlaceLabelCenteredAt(compareFooterXText, x + takeW * 0.5f, midY, opticalNudge: false);
                    float tTh = Mathf.Max(1f, compareFooterXText.TextHeight);
                    compareFooterXText.Position = new Vector2(
                        compareFooterXText.Position.x,
                        Mathf.Round(midY - tTh * 0.5f - tTh * 0.15f));
                }
                x += takeW + groupGap * 0.5f;
                PlaceDot(compareFooterDot2, x, midY, s);
                x += groupGap * 0.5f;
            }
            else
            {
                if (compareFooterX != null) compareFooterX.Enabled = false;
                if (compareFooterXText != null) compareFooterXText.Enabled = false;
                if (compareFooterDot1 != null) compareFooterDot1.Enabled = false;
                PlaceDot(compareFooterDot2, x, midY, s);
                x += groupGap * 0.5f;
            }
            LayoutLootKeycap(compareFooterB, compareFooterBLabel, x, midY - keyH * 0.5f, "B", s);
            x += bW + gap;
            if (compareFooterBText != null)
            {
                compareFooterBText.Text = "Close";
                compareFooterBText.TextColor = CompareLegendText;
                ModernV7Fonts.Apply(compareFooterBText, ModernV7Fonts.GaramondMedium, 34f, s);
                ModernV7Chrome.PlaceLabelCenteredAt(compareFooterBText, x + closeW * 0.5f, midY, opticalNudge: false);
                float cTh = Mathf.Max(1f, compareFooterBText.TextHeight);
                compareFooterBText.Position = new Vector2(
                    compareFooterBText.Position.x,
                    Mathf.Round(midY - cTh * 0.5f - cTh * 0.15f));
            }
        }

        static void FillCompareStats(DaggerfallUnityItem selected, DaggerfallUnityItem equipped)
        {
            for (int i = 0; i < CompareStatRows; i++)
                compareStats[i] = default(CompareStat);

            int row = 0;
            bool isWeapon = selected.ItemGroup == ItemGroups.Weapons;
            if (isWeapon)
            {
                int sMin = selected.GetBaseDamageMin() + selected.GetWeaponMaterialModifier();
                int sMax = selected.GetBaseDamageMax() + selected.GetWeaponMaterialModifier();
                string left = sMin + "–" + sMax;
                string right = "—";
                int delta = 0;
                if (equipped != null && equipped.ItemGroup == ItemGroups.Weapons)
                {
                    int eMin = equipped.GetBaseDamageMin() + equipped.GetWeaponMaterialModifier();
                    int eMax = equipped.GetBaseDamageMax() + equipped.GetWeaponMaterialModifier();
                    right = eMin + "–" + eMax;
                    delta = DeltaSign((sMin + sMax) - (eMin + eMax));
                }
                else if (equipped == null)
                    delta = 1;
                SetCompareStat(row++, "Damage", left, right, delta, equipped == null);
            }
            else
            {
                int sAr = selected.GetMaterialArmorValue();
                string right = "—";
                int delta = 0;
                if (equipped != null && (equipped.ItemGroup == ItemGroups.Armor || equipped.IsShield))
                {
                    int eAr = equipped.GetMaterialArmorValue();
                    right = eAr.ToString();
                    delta = DeltaSign(sAr - eAr);
                }
                else if (equipped == null)
                    delta = 1;
                SetCompareStat(row++, "Armor Rating", sAr.ToString(), right, delta, equipped == null);
            }

            string sMat = GetMaterialName(selected);
            string eMat = equipped != null ? GetMaterialName(equipped) : string.Empty;
            int matDelta = 0;
            if (equipped != null)
                matDelta = DeltaSign(MaterialRank(selected) - MaterialRank(equipped));
            else if (!string.IsNullOrEmpty(sMat))
                matDelta = 1; // Empty slot → any material is an upgrade.
            SetCompareStat(row++, "Material",
                string.IsNullOrEmpty(sMat) ? "None" : sMat,
                equipped == null ? "—" : (string.IsNullOrEmpty(eMat) ? "None" : eMat),
                matDelta, equipped == null || string.IsNullOrEmpty(eMat));

            string leftCond = selected.maxCondition > 0 ? selected.ConditionPercentage + "%" : "None";
            string rightCond = equipped != null && equipped.maxCondition > 0 ? equipped.ConditionPercentage + "%" : "—";
            int condDelta = 0;
            if (equipped != null && selected.maxCondition > 0 && equipped.maxCondition > 0)
                condDelta = DeltaSign(selected.ConditionPercentage - equipped.ConditionPercentage);
            else if (equipped == null && selected.maxCondition > 0)
                condDelta = 1;
            SetCompareStat(row++, "Condition", leftCond, rightCond, condDelta, equipped == null);

            float sWt = selected.weightInKg * Mathf.Max(1, selected.stackCount);
            string rightWt = "—";
            int wtDelta = 0;
            if (equipped != null)
            {
                float eWt = equipped.weightInKg * Mathf.Max(1, equipped.stackCount);
                rightWt = FormatWeight(eWt) + " kg";
                wtDelta = DeltaSign(eWt - sWt); // lighter loot = better
            }
            // Empty slot: weight is informational only (no green/red mark).
            SetCompareStat(row++, "Weight", FormatWeight(sWt) + " kg", rightWt, wtDelta, equipped == null);

            string leftEnc = EnchantLabel(selected);
            string rightEnc = equipped != null ? EnchantLabel(equipped) : "—";
            int encDelta = 0;
            if (selected.IsEnchanted && (equipped == null || !equipped.IsEnchanted))
                encDelta = 1;
            else if (!selected.IsEnchanted && equipped != null && equipped.IsEnchanted)
                encDelta = -1;
            SetCompareStat(row, "Enchantment", leftEnc, rightEnc, encDelta, IsNoneValue(rightEnc));
        }

        static void SetCompareStat(int row, string label, string left, string right, int delta, bool mutedRight)
        {
            if (row < 0 || row >= CompareStatRows)
                return;
            compareStats[row] = new CompareStat
            {
                Label = label,
                Left = left,
                Right = right,
                Delta = delta,
                MutedRight = mutedRight
            };
        }

        static TextLabel MakeV7Label(Color color, DaggerfallFont font, float refPx)
        {
            var label = new TextLabel
            {
                TextColor = color,
                ShadowColor = Color.clear,
                WrapText = true,
                WrapWords = true,
                HorizontalAlignment = HorizontalAlignment.None,
                VerticalAlignment = VerticalAlignment.None,
                Text = string.Empty
            };
            ModernV7Fonts.Apply(label, font, refPx, 1f);
            return label;
        }

        static void LayoutV7(TextLabel label, float x, float y, float w, float h, DaggerfallFont font, float refPx, float s)
        {
            if (label == null)
                return;
            ModernV7Fonts.Apply(label, font, refPx, s);
            label.WrapText = false;
            label.WrapWords = false;
            label.MaxWidth = 0;
            label.HorizontalAlignment = HorizontalAlignment.None;
            label.VerticalAlignment = VerticalAlignment.None;
            label.RefreshLayout();
            float textH = Mathf.Max(label.TextHeight, refPx * s * 0.45f);
            // Tall loot rows/headers: shared OpticalCenterNudgeFrac (-0.20) overshoots here.
            // Match LootCompareVerifyWindow: -0.15 TextHeight (Unity ink-bounds).
            float drawY = y + Mathf.Max(0f, (h - textH) * 0.5f) - textH * 0.15f;
            label.Position = new Vector2(x, drawY);
            label.Size = new Vector2(Mathf.Max(8f, Mathf.Min(w, label.TextWidth + 4f * s)), Mathf.Max(8f, textH));
        }

        static void LayoutV7Right(TextLabel label, float x, float y, float w, float h, DaggerfallFont font, float refPx, float s)
        {
            if (label == null)
                return;
            ModernV7Fonts.Apply(label, font, refPx, s);
            label.WrapText = false;
            label.WrapWords = false;
            label.MaxWidth = 0;
            label.HorizontalAlignment = HorizontalAlignment.None;
            label.VerticalAlignment = VerticalAlignment.None;
            label.RefreshLayout();
            float textH = Mathf.Max(label.TextHeight, refPx * s * 0.45f);
            float drawY = y + Mathf.Max(0f, (h - textH) * 0.5f) - textH * 0.15f;
            float drawX = x + w - label.TextWidth;
            label.Position = new Vector2(drawX, drawY);
            label.Size = new Vector2(Mathf.Max(8f, label.TextWidth + 4f * s), Mathf.Max(8f, textH));
        }

        static Panel MakeLootKeycap(Panel parent, string text, out TextLabel label)
        {
            var cap = new Panel { BackgroundColor = Color.clear };
            parent.Components.Add(cap);
            label = MakeV7Label(CompareNeutralBright, ModernV7Fonts.GaramondSemiBold, 27f);
            label.Text = text;
            cap.Components.Add(label);
            return cap;
        }

        static float LootKeycapWidth(string text, float s)
        {
            return Mathf.Max(44f * s, ModernV7Chrome.ApproximateTextWidth(text, 27f * s) + 24f * s);
        }

        static void LayoutLootKeycap(Panel cap, TextLabel label, float x, float y, string text, float s)
        {
            if (cap == null)
                return;
            float w = LootKeycapWidth(text, s);
            float h = 44f * s;
            cap.Position = new Vector2(x, y);
            cap.Size = new Vector2(w, h);
            cap.BackgroundTexture = ModernV7Chrome.RoundedCard(
                Mathf.Max(8, Mathf.RoundToInt(w)),
                Mathf.Max(8, Mathf.RoundToInt(h)),
                Mathf.Max(2, Mathf.RoundToInt(7f * s)),
                HexColor("26221C"), HexColor("5A4F3E"), Mathf.Max(1, Mathf.RoundToInt(s)));
            cap.BackgroundColor = Color.clear;
            if (label != null)
            {
                label.Text = text;
                ModernV7Fonts.Apply(label, ModernV7Fonts.GaramondSemiBold, 27f, s);
                // Match harness AddV7: -0.15 TextHeight (shared -0.20 + fixed lifts overshot).
                ModernV7Chrome.CenterLabelInBox(label, w, h, opticalNudge: false);
                float th = Mathf.Max(1f, label.TextHeight);
                label.Position = new Vector2(
                    label.Position.x,
                    Mathf.Round((h - th) * 0.5f - th * 0.15f));
            }
        }

        static void PlaceDot(Panel dot, float x, float midY, float s)
        {
            if (dot == null)
                return;
            float d = 7f * s;
            dot.Enabled = true;
            dot.Position = new Vector2(x, midY - d * 0.5f);
            dot.Size = new Vector2(d, d);
            dot.BackgroundTexture = ModernV7Chrome.RoundedRect(
                Mathf.Max(4, Mathf.RoundToInt(d)),
                Mathf.Max(4, Mathf.RoundToInt(d)),
                Mathf.Max(2, Mathf.RoundToInt(d * 0.5f)),
                CompareDot, CompareDot, 0);
            dot.BackgroundColor = Color.clear;
        }

        static string DisplayItemName(DaggerfallUnityItem item)
        {
            if (item == null)
                return "Item";
            string name = item.LongName ?? item.shortName ?? "Item";
            return name;
        }

        static string ItemTypeLabel(DaggerfallUnityItem item)
        {
            if (item == null)
                return string.Empty;
            if (item.ItemGroup == ItemGroups.Weapons)
            {
                ItemHands hands = ItemEquipTable.GetItemHands(item);
                int template = item.TemplateIndex;
                if (template == (int)Weapons.Short_Bow || template == (int)Weapons.Long_Bow)
                    return "Bow";
                if (hands == ItemHands.Both)
                    return "Two-Handed Blade";
                return "One-Handed Blade";
            }
            if (item.IsShield)
                return "Shield";
            if (item.ItemGroup == ItemGroups.Armor)
                return "Armor";
            return item.ItemGroup.ToString();
        }

        static string EnchantLabel(DaggerfallUnityItem item)
        {
            if (item == null || !item.IsEnchanted)
                return "None";
            EnchantmentSettings[] settings = item.GetCombinedEnchantmentSettings();
            if (settings == null || settings.Length == 0)
                return "Enchanted";
            string key = settings[0].PrimaryDisplayName;
            if (string.IsNullOrEmpty(key))
                key = settings[0].EffectKey;
            if (string.IsNullOrEmpty(key))
                return "Enchanted";
            return key.Replace('_', ' ');
        }

        static int MaterialRank(DaggerfallUnityItem item)
        {
            if (item == null)
                return 0;
            return item.NativeMaterialValue;
        }

        static int DeltaSign(float score)
        {
            if (Mathf.Abs(score) < 0.001f)
                return 0;
            return score > 0f ? 1 : -1;
        }

        static bool IsNoneValue(string value)
        {
            return string.IsNullOrEmpty(value)
                || string.Equals(value, "None", System.StringComparison.OrdinalIgnoreCase)
                || value == "—";
        }

        static Color ColorForDelta(float score, bool higherIsBetter)
        {
            float shown = higherIsBetter ? score : -score;
            if (Mathf.Abs(shown) < 0.001f)
                return CompareNeutralBright;
            return shown > 0f ? CompareBetterBright : CompareWorseBright;
        }

        static string FormatDeltaSuffix(float score, bool higherIsBetter)
        {
            float shown = higherIsBetter ? score : -score;
            if (Mathf.Abs(shown) < 0.001f)
                return string.Empty;
            string num = Mathf.Abs(shown - Mathf.Round(shown)) < 0.001f
                ? Mathf.RoundToInt(Mathf.Abs(shown)).ToString()
                : FormatWeight(Mathf.Abs(shown));
            if (shown > 0f)
                return " (^ +" + num + ")";
            return " (v -" + num + ")";
        }

        static string FormatWeight(float kg)
        {
            return kg.ToString(kg % 1f == 0f ? "0" : "0.##");
        }

        static string FormatConditionStat(DaggerfallUnityItem item)
        {
            if (item == null || item.maxCondition <= 0)
                return "Condition —";
            return string.Format("Condition {0}%", item.ConditionPercentage);
        }

        static string FormatEnchantStat(DaggerfallUnityItem item)
        {
            if (item == null || !item.IsEnchanted)
                return "Enchantments None";
            // Prefer a short readable summary; never truncate with ellipsis.
            EnchantmentSettings[] settings = item.GetCombinedEnchantmentSettings();
            if (settings == null || settings.Length == 0)
                return "Enchantments Yes";
            var sb = new StringBuilder("Enchantments ");
            int shown = 0;
            for (int i = 0; i < settings.Length && shown < 3; i++)
            {
                string key = settings[i].PrimaryDisplayName;
                if (string.IsNullOrEmpty(key))
                    key = settings[i].EffectKey;
                if (string.IsNullOrEmpty(key))
                    continue;
                if (shown > 0)
                    sb.Append(", ");
                sb.Append(key.Replace('_', ' '));
                shown++;
            }
            if (shown == 0)
                return "Enchantments Yes";
            return sb.ToString();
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
            else if (compareToggledOn && compareCard != null && compareCard.Enabled)
            {
                legendLabel.Text = comparePinnedFromRemote
                    ? "[A] Equip    [X] Take    [B]/R3] Close"
                    : "[A] Equip    [B]/R3] Close";
            }
            else if (focusColumn == 2)
            {
                legendLabel.Text = "[D-Pad] Actions    [A] Select    [LB/RB] Column    [B] Close";
            }
            else if (focusColumn == EquippedColumn)
            {
                legendLabel.Text = "[D-Pad] Worn Gear    [A] Unequip    [LB/RB] Column    [B] Close";
            }
            else
            {
                bool lootOpen = window.ModernHasRemoteItems;
                bool wagon = WagonQuickTransfer.CanAccessWagon(window);
                // [R3] Compare for equippable gear in loot AND while browsing Inventory.
                ItemListScroller focusedScroller = localFocused
                    ? window.ModernLocalScroller
                    : window.ModernRemoteScroller;
                DaggerfallUnityItem sel = focusedScroller != null ? focusedScroller.SelectedItem : null;
                bool equippable = sel != null && IsEquippableGear(sel);
                string baseLegend = BuildControllerLegendText(
                    lootOpen, localFocused, equippable, compareOpen: false, compareFromRemote: !localFocused,
                    localAction: LocalActionVerb(window, sel));
                if (localFocused && equippedItems.Count > 0)
                    baseLegend = baseLegend.Replace("[LB/RB] Column", "[LB] Unequip    [RB] Column");
                if (wagon && localFocused)
                    baseLegend = baseLegend.Replace("    [B] Close", "    [Y] Wagon    [B] Close");
                legendLabel.Text = baseLegend;
            }

            // Layout after text so width-fit uses the live legend string.
            ApplyLegendLayout(window);
        }

        static void UpdateGoldReadout(DaggerfallInventoryWindow window)
        {
            if (window == null || window.ParentPanel == null)
                return;

            // Skip trade windows — they already show Cost / Your Gold in the trade strip.
            if (window is DaggerfallTradeWindow)
            {
                if (goldReadoutBar != null)
                    goldReadoutBar.Enabled = false;
                return;
            }

            EnsureGoldReadout(window);
            if (goldReadoutBar == null || goldReadoutLabel == null)
                return;

            int gold = window.ModernPlayerGoldAmount;
            goldReadoutLabel.Text = string.Format("{0:N0} GP", gold);
            goldReadoutBar.Enabled = true;
            ApplyGoldReadoutLayout(window);
        }

        static void EnsureGoldReadout(DaggerfallInventoryWindow window)
        {
            if (window == null || window.ParentPanel == null)
                return;

            if (goldReadoutBar != null && goldReadoutBar.Parent == window.ParentPanel)
                return;

            RemoveFromParent(goldReadoutBar);
            goldReadoutBar = null;
            goldReadoutLabel = null;

            goldReadoutBar = new Panel
            {
                BackgroundColor = Color.clear,
                HorizontalAlignment = HorizontalAlignment.None,
                VerticalAlignment = VerticalAlignment.None,
                Position = Vector2.zero,
                Enabled = true
            };
            goldReadoutLabel = new TextLabel
            {
                TextColor = LegendGold,
                ShadowColor = Color.clear,
                HorizontalAlignment = HorizontalAlignment.None,
                VerticalAlignment = VerticalAlignment.None,
                Position = Vector2.zero,
                Text = "0 GP"
            };
            goldReadoutBar.Components.Add(goldReadoutLabel);
            window.ParentPanel.Components.Add(goldReadoutBar);
        }

        /// <summary>
        /// Gold pill near the inventory Gold button so Nick can check wealth without
        /// tapping Gold and opening the drop-amount Android keyboard.
        /// </summary>
        static void ApplyGoldReadoutLayout(DaggerfallInventoryWindow window)
        {
            if (goldReadoutBar == null || goldReadoutLabel == null || window == null || window.ParentPanel == null)
                return;

            Rect parentR = window.ParentPanel.Rectangle;
            float parentW = window.ParentPanel.Size.x;
            if (parentW < 8f)
                parentW = parentR.width;

            Button goldBtn = window.ModernGoldButton;
            // ParentPanel is raw screen pixels. Size from the native scale so the pill fills the 9-unit gap
            // above the Gold button and the 39-unit column between the two item lists on any display.
            float scale = Mathf.Max(1f, GetNativeScreenScale(window).x);
            float pillH = 8.5f * scale;
            float textPx = pillH * 0.82f;
            ModernV7Fonts.Apply(goldReadoutLabel, ModernV7Fonts.GaramondSemiBold, textPx);
            goldReadoutLabel.TextColor = LegendText;
            // Grow the pill to fit large "N0 GP" readouts instead of shrinking glyphs unreadably.
            float pillW = Mathf.Max(38f * scale, goldReadoutLabel.TextWidth + 10f * scale);
            float pillX;
            float pillY;
            if (goldBtn != null && goldBtn.Enabled)
            {
                Rect g = goldBtn.Rectangle;
                // Cap width so the pill never spills past the Gold button column.
                pillW = Mathf.Min(pillW, Mathf.Max(38f * scale, g.width + 8f * scale));
                // Sit just above the Gold button in parent-panel space.
                pillX = (g.xMin - parentR.xMin) + (g.width - pillW) * 0.5f;
                pillY = (g.yMin - parentR.yMin) - pillH - 0.25f * scale;
                if (pillY < 2f)
                    pillY = (g.yMax - parentR.yMin) + 0.25f * scale;
            }
            else
            {
                // Fallback: top-right inventory chrome.
                pillX = parentW - pillW - 12f;
                pillY = Mathf.Max(4f, GetLetterboxAboveNative(window) * 0.15f);
            }

            goldReadoutBar.Position = new Vector2(Mathf.Max(2f, pillX), Mathf.Max(2f, pillY));
            goldReadoutBar.Size = new Vector2(pillW, pillH);
            goldReadoutBar.BackgroundTexture = ModernV7Chrome.RoundedCard(
                Mathf.Max(8, Mathf.RoundToInt(pillW)),
                Mathf.Max(8, Mathf.RoundToInt(pillH)),
                Mathf.Max(2, Mathf.RoundToInt(pillH * 0.45f)),
                new Color(0.10f, 0.09f, 0.07f, 0.92f),
                LegendGold,
                1);
            goldReadoutBar.BackgroundColor = Color.clear;

            float maxTextW = pillW - 4f * scale;
            if (goldReadoutLabel.TextWidth > maxTextW && goldReadoutLabel.TextWidth > 0.01f)
                ModernV7Fonts.Apply(goldReadoutLabel, ModernV7Fonts.GaramondSemiBold,
                    textPx * maxTextW / goldReadoutLabel.TextWidth);
            // Same optical nudge as LayoutV7: Garamond sits low in its line box.
            float textH = goldReadoutLabel.TextHeight;
            goldReadoutLabel.Position = new Vector2(
                (pillW - goldReadoutLabel.TextWidth) * 0.5f,
                (pillH - textH) * 0.5f - textH * 0.15f);
        }

        static void UpdateActionColumnHighlight(DaggerfallInventoryWindow window)
        {
            if (window == null || window.ModernNativePanel == null)
            {
                if (actionColumnHighlight != null)
                    actionColumnHighlight.Enabled = false;
                return;
            }

            if (focusColumn != 2)
            {
                if (actionColumnHighlight != null)
                    actionColumnHighlight.Enabled = false;
                return;
            }

            Button btn = null;
            switch (actionFocusIndex)
            {
                case 0: btn = window.ModernWagonButton; break;
                case 1: btn = window.ModernInfoButton; break;
                case 2: btn = window.ModernEquipButton; break;
                case 3: btn = window.ModernRemoveButton; break;
                case 4: btn = window.ModernUseButton; break;
                case 5: btn = window.ModernGoldButton; break;
            }
            if (btn == null || !btn.Enabled)
            {
                if (actionColumnHighlight != null)
                    actionColumnHighlight.Enabled = false;
                return;
            }

            EnsureActionColumnHighlight(window);
            if (actionColumnHighlight == null)
                return;

            // Highlight lives on NativePanel so it tracks classic inventory button rects.
            Rect nativeR = window.ModernNativePanel.Rectangle;
            Rect btnR = btn.Rectangle;
            float x = btnR.xMin - nativeR.xMin;
            float y = btnR.yMin - nativeR.yMin;
            // Buttons report screen-ish rects; fall back to Position/Size when needed.
            if (btnR.width < 2f || btnR.height < 2f)
            {
                x = btn.Position.x;
                y = btn.Position.y;
                actionColumnHighlight.Position = new Vector2(x - 2f, y - 2f);
                actionColumnHighlight.Size = new Vector2(btn.Size.x + 4f, btn.Size.y + 4f);
            }
            else
            {
                // Convert from screen pixels into native panel local units via LocalScale.
                Vector2 ls = window.ModernNativePanel.LocalScale;
                float sx = Mathf.Max(0.01f, ls.x);
                float sy = Mathf.Max(0.01f, ls.y);
                actionColumnHighlight.Position = new Vector2(x / sx - 2f, y / sy - 2f);
                actionColumnHighlight.Size = new Vector2(btnR.width / sx + 4f, btnR.height / sy + 4f);
            }
            actionColumnHighlight.BackgroundColor = new Color(FocusGold.r, FocusGold.g, FocusGold.b, 0.28f);
            actionColumnHighlight.Enabled = true;
        }

        static void EnsureActionColumnHighlight(DaggerfallInventoryWindow window)
        {
            if (window == null || window.ModernNativePanel == null)
                return;

            if (actionColumnHighlight != null && actionColumnHighlight.Parent == window.ModernNativePanel)
                return;

            RemoveFromParent(actionColumnHighlight);
            actionColumnHighlight = new Panel
            {
                BackgroundColor = new Color(FocusGold.r, FocusGold.g, FocusGold.b, 0.28f),
                HorizontalAlignment = HorizontalAlignment.None,
                VerticalAlignment = VerticalAlignment.None,
                Position = Vector2.zero,
                Enabled = false
            };
            window.ModernNativePanel.Components.Add(actionColumnHighlight);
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
                Text = "[D-Pad] Move    [LT/RT] Tabs    [LB/RB] Column    [A] Equip    [X] Drop    [B] Close"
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

            // Center in the bar; optical nudge keeps long "[R3] Compare" strings optically centered.
            legendLabel.HorizontalAlignment = HorizontalAlignment.Center;
            legendLabel.VerticalAlignment = VerticalAlignment.None;
            float legendTextH = Mathf.Max(1f, legendLabel.TextHeight);
            legendLabel.Position = new Vector2(
                0f,
                accentH + (barH - accentH - legendTextH) * 0.5f - legendTextH * 0.08f);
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

            RemoveFromParent(compareBackdrop);
            RemoveFromParent(compareCard);
            compareBackdrop = null;
            compareCard = null;
            compareLeftRole = null;
            compareLeftName = null;
            compareRightRole = null;
            compareRightName = null;
            compareCardBuilt = false;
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
