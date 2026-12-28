// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.Banking;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Controller-first banking overlay replacing DaggerfallBankingWindow.
    /// Dark charcoal + warm gold, Z Fold 8 friendly, full gamepad + touch.
    /// </summary>
    public class ModernBankingOverlay : DaggerfallBankingWindow
    {
        const int PocketGoldReserve = 100;
        const int LocMinimum = 100;
        const int LoanDueWarnDays = 10;
        const float HeaderScale = 0.85f;
        const float TabScale = 0.75f;
        const float BodyScale = 0.78f;
        const float ButtonScale = 0.72f;
        const float PromptH = 16f;
        const float ActionBtnH = 14f;
        const float TabH = 14f;
        const float ConvertH = 16f;

        enum BankTab { Deposit, Withdraw, Loans, Property }
        enum BankFocusRow { Convert, Tabs, Amount, Actions }

        Panel card;
        Panel bodyViewport;
        Panel promptBar;
        TextLabel titleLabel;
        TextLabel goldLabel;
        TextLabel balanceLabel;
        TextLabel loanLabel;
        TextLabel loanDueLabel;
        TextLabel bodyLabel;
        TextLabel amountLabel;
        TextLabel promptLabel;
        Button convertLocBtn;
        Button closeActionBtn;
        readonly List<Button> tabButtons = new List<Button>();
        readonly List<Button> amountButtons = new List<Button>();
        readonly List<Button> actionButtons = new List<Button>();
        readonly GamepadMenuNavigator navigator = new GamepadMenuNavigator();

        BankTab tab = BankTab.Deposit;
        BankFocusRow focusRow = BankFocusRow.Actions;
        int focusCol;
        int amount = 100;
        bool modernBuilt;
        float cardWidth;
        float cardHeight;
        float bodyScrollY;
        float bodyContentH;
        float bodyViewportH;
        bool bodyDragging;
        Vector2 bodyDragLast;
        float convertY;
        float tabY;
        float bodyY;
        float amountY;
        float actionY;

        static readonly Color Amber = new Color(0.95f, 0.7f, 0.2f, 1f);

        public ModernBankingOverlay(IUserInterfaceManager uiManager, DaggerfallBaseWindow previous = null)
            : base(uiManager, previous)
        {
        }

        static bool IsControllerUiActive()
        {
            return GamepadMapInput.IsActive
                || (AndroidXboxGamepadAdapter.IsGamepadMode && !AndroidXboxGamepadAdapter.HasRecentTouchActivity);
        }

        static void ClipTo(BaseScreenComponent component, Panel viewport)
        {
            if (component == null || viewport == null)
                return;
            component.RestrictedRenderAreaCoordinateType = BaseScreenComponent.RestrictedRenderArea_CoordinateType.CustomParent;
            component.RestrictedRenderAreaCustomParent = viewport;
        }

        int ActionFocusMax()
        {
            return IsControllerUiActive() ? 1 : 2;
        }

        public override void OnPush()
        {
            base.OnPush();
            tab = BankTab.Deposit;
            amount = 100;
            focusRow = BankFocusRow.Actions;
            focusCol = 0;
            bodyScrollY = 0f;
            if (modernBuilt)
                RefreshAll();
        }

        protected override void Setup()
        {
            // Build classic controls so GeneratePopup / house-ship purchase still work,
            // then cover them with modern chrome.
            base.Setup();
            AllowCancel = false;

            if (mainPanel != null)
                mainPanel.Enabled = false;

            ParentPanel.BackgroundColor = ScreenDimColor;
            NativePanel.BackgroundColor = Color.clear;
            NativePanel.BackgroundTexture = null;

            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            cardWidth = unfolded ? 310f : 300f;
            cardHeight = unfolded ? 175f : 168f;
            float width = cardWidth;
            float height = cardHeight;

            card = ModernMenuStyle.MakeCard(new Vector2(width, height));
            NativePanel.Components.Add(card);

            titleLabel = ModernMenuStyle.Label(card, new Vector2(8, 3), "Banking", ModernMenuStyle.GoldSoft, HeaderScale);
            titleLabel.Size = new Vector2(width - 16, 12);

            goldLabel = ModernMenuStyle.Label(card, new Vector2(8, 16), string.Empty, ModernMenuStyle.BodyText, BodyScale);
            goldLabel.WrapText = true;
            goldLabel.WrapWords = true;
            goldLabel.MaxWidth = (int)(width - 16);
            balanceLabel = ModernMenuStyle.Label(card, new Vector2(8, 27), string.Empty, ModernMenuStyle.BodyText, BodyScale);
            balanceLabel.WrapText = true;
            balanceLabel.WrapWords = true;
            balanceLabel.MaxWidth = (int)(width - 16);
            loanLabel = ModernMenuStyle.Label(card, new Vector2(8, 38), string.Empty, ModernMenuStyle.BodyText, BodyScale);
            loanDueLabel = ModernMenuStyle.Label(card, new Vector2(160, 38), string.Empty, ModernMenuStyle.MutedText, BodyScale);

            convertLocBtn = ModernMenuStyle.MakeButton(
                card,
                new Rect(8, 50, width - 16, ConvertH),
                "Y  Convert Heavy Gold to Letter of Credit",
                new Color(0.22f, 0.18f, 0.08f, 0.95f));
            convertLocBtn.Label.TextScale = ButtonScale;
            convertLocBtn.Label.WrapText = true;
            convertLocBtn.Label.WrapWords = true;
            convertLocBtn.Label.MaxWidth = (int)(width - 22);
            convertLocBtn.OnMouseClick += (s, p) => ConvertHeavyGoldToLoc();

            string[] tabNames = { "Deposit", "Withdraw", "Loans", "Property" };
            float tabPad = 8f;
            float tabGap = 2f;
            float tabW = (width - tabPad * 2f - tabGap * 3f) / 4f;
            tabButtons.Clear();
            for (int i = 0; i < tabNames.Length; i++)
            {
                float x = tabPad + i * (tabW + tabGap);
                Button tb = ModernMenuStyle.MakeButton(
                    card,
                    new Rect(x, 67, tabW, TabH),
                    tabNames[i],
                    new Color(0.12f, 0.14f, 0.18f, 0.95f));
                tb.Label.TextScale = TabScale;
                BankTab captured = (BankTab)i;
                tb.OnMouseClick += (s, p) => SelectTab(captured);
                tabButtons.Add(tb);
            }

            bodyViewport = new Panel
            {
                Position = new Vector2(8, 83),
                Size = new Vector2(width - 16, 32),
                BackgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.45f)
            };
            card.Components.Add(bodyViewport);

            bodyLabel = ModernMenuStyle.Label(bodyViewport, new Vector2(2, 1), string.Empty, ModernMenuStyle.BodyText, BodyScale);
            bodyLabel.WrapText = true;
            bodyLabel.WrapWords = true;
            bodyLabel.MaxWidth = (int)(width - 20);
            ClipTo(bodyLabel, bodyViewport);

            amountLabel = ModernMenuStyle.Label(card, new Vector2(8, 118), string.Empty, ModernMenuStyle.GoldSoft, 0.88f);

            amountButtons.Clear();
            float adjW = 38f;
            float adjH = 13f;
            float adjStart = width - 8f - adjW * 4f - 6f;
            amountButtons.Add(MakeAmountAdjust(card, new Rect(adjStart, 117f, adjW, adjH), "-1000", -1000));
            amountButtons.Add(MakeAmountAdjust(card, new Rect(adjStart + adjW + 2f, 117f, adjW, adjH), "-100", -100));
            amountButtons.Add(MakeAmountAdjust(card, new Rect(adjStart + (adjW + 2f) * 2f, 117f, adjW, adjH), "+100", 100));
            amountButtons.Add(MakeAmountAdjust(card, new Rect(adjStart + (adjW + 2f) * 3f, 117f, adjW, adjH), "+1000", 1000));

            actionButtons.Clear();
            actionButtons.Add(MakeAction(card, new Rect(8, 134, 90, ActionBtnH), "Primary", () => DoPrimaryAction()));
            actionButtons.Add(MakeAction(card, new Rect(102, 134, 90, ActionBtnH), "Secondary", () => DoSecondaryAction()));
            closeActionBtn = MakeAction(card, new Rect(196, 134, 90, ActionBtnH), "X Close", () => CloseModern());
            actionButtons.Add(closeActionBtn);

            promptBar = new Panel
            {
                Position = new Vector2(0, height - PromptH),
                Size = new Vector2(width, PromptH),
                BackgroundColor = new Color(0.02f, 0.03f, 0.06f, 1f)
            };
            card.Components.Add(promptBar);
            promptLabel = ModernMenuStyle.Label(promptBar, new Vector2(6, 3), string.Empty, ModernMenuStyle.MutedText, ButtonScale);
            promptLabel.MaxWidth = (int)(width - 12);

            modernBuilt = true;
            regionIndex = GameManager.Instance.PlayerGPS.CurrentRegionIndex;
            LayoutChrome();
            RefreshAll();
        }

        void LayoutChrome()
        {
            if (!modernBuilt && card == null)
                return;

            float width = cardWidth;
            float height = cardHeight;

            titleLabel.Position = new Vector2(8, 3);
            titleLabel.TextScale = HeaderScale;

            float y = 16f;
            goldLabel.Position = new Vector2(8, y);
            goldLabel.TextScale = BodyScale;
            goldLabel.MaxWidth = (int)(width - 16);
            goldLabel.WrapText = true;
            goldLabel.WrapWords = true;
            goldLabel.RefreshLayout();
            float goldH = Mathf.Max(10f, goldLabel.TextHeight);
            goldLabel.Size = new Vector2(width - 16f, goldH);
            y += goldH + 1f;

            balanceLabel.Position = new Vector2(8, y);
            balanceLabel.TextScale = BodyScale;
            balanceLabel.MaxWidth = (int)(width - 16);
            balanceLabel.WrapText = true;
            balanceLabel.WrapWords = true;
            balanceLabel.RefreshLayout();
            float balH = Mathf.Max(10f, balanceLabel.TextHeight);
            balanceLabel.Size = new Vector2(width - 16f, balH);
            y += balH + 1f;

            loanLabel.Position = new Vector2(8, y);
            loanLabel.TextScale = BodyScale;
            loanLabel.RefreshLayout();
            float loanH = Mathf.Max(10f, loanLabel.TextHeight);
            loanLabel.Size = new Vector2(Mathf.Max(40f, loanLabel.TextWidth + 4f), loanH);
            loanDueLabel.TextScale = BodyScale;
            loanDueLabel.RefreshLayout();
            float dueX = 8f + loanLabel.Size.x + 8f;
            loanDueLabel.Position = new Vector2(dueX, y);
            loanDueLabel.Size = new Vector2(Mathf.Max(20f, width - dueX - 8f), loanH);
            y += loanH + 2f;

            convertY = y;
            convertLocBtn.Position = new Vector2(8, convertY);
            convertLocBtn.Label.TextScale = ButtonScale;
            convertLocBtn.Label.WrapText = true;
            convertLocBtn.Label.WrapWords = true;
            convertLocBtn.Label.MaxWidth = (int)(width - 22);
            convertLocBtn.Label.RefreshLayout();
            float convertH = Mathf.Max(ConvertH, convertLocBtn.Label.TextHeight + 4f);
            convertLocBtn.Size = new Vector2(width - 16f, convertH);
            y += convertH + 2f;

            tabY = y;
            float tabPad = 8f;
            float tabGap = 2f;
            float tabW = (width - tabPad * 2f - tabGap * 3f) / 4f;
            for (int i = 0; i < tabButtons.Count; i++)
            {
                Button tb = tabButtons[i];
                if (tb == null)
                    continue;
                tb.Position = new Vector2(tabPad + i * (tabW + tabGap), tabY);
                tb.Size = new Vector2(tabW, TabH);
                tb.Label.TextScale = TabScale;
            }
            y += TabH + 2f;

            actionY = height - PromptH - ActionBtnH - 2f;
            amountY = actionY - 15f;
            bodyY = y;
            bodyViewportH = Mathf.Max(22f, amountY - bodyY - 2f);

            bodyViewport.Position = new Vector2(8, bodyY);
            bodyViewport.Size = new Vector2(width - 16f, bodyViewportH);
            if (bodyLabel != null)
            {
                bodyLabel.TextScale = BodyScale;
                bodyLabel.MaxWidth = (int)(width - 20);
                bodyLabel.WrapText = true;
                bodyLabel.WrapWords = true;
                ClipTo(bodyLabel, bodyViewport);
            }

            amountLabel.Position = new Vector2(8, amountY + 1f);
            amountLabel.MaxWidth = (int)Mathf.Max(40f, width - 8f - 38f * 4f - 6f - 16f);
            float adjW = 38f;
            float adjH = 13f;
            float adjStart = width - 8f - adjW * 4f - 6f;
            for (int i = 0; i < amountButtons.Count; i++)
            {
                Button btn = amountButtons[i];
                if (btn == null)
                    continue;
                btn.Position = new Vector2(adjStart + (adjW + 2f) * i, amountY);
                btn.Size = new Vector2(adjW, adjH);
                btn.Label.TextScale = ButtonScale;
            }

            bool showClose = !IsControllerUiActive();
            int actionCount = showClose ? 3 : 2;
            float btnGap = 4f;
            float btnW = (width - 16f - btnGap * (actionCount - 1)) / actionCount;
            int slot = 0;
            for (int i = 0; i < actionButtons.Count; i++)
            {
                Button btn = actionButtons[i];
                if (btn == null)
                    continue;
                bool isClose = btn == closeActionBtn;
                if (isClose && !showClose)
                {
                    btn.Enabled = false;
                    continue;
                }
                btn.Enabled = true;
                btn.Position = new Vector2(8f + slot * (btnW + btnGap), actionY);
                btn.Size = new Vector2(btnW, ActionBtnH);
                btn.Label.TextScale = ButtonScale;
                slot++;
            }

            promptBar.Position = new Vector2(0, height - PromptH);
            promptBar.Size = new Vector2(width, PromptH);
            promptLabel.TextScale = ButtonScale;
            promptLabel.MaxWidth = (int)(width - 12);

            ApplyBodyScroll();
        }

        static Button MakeAction(Panel parent, Rect rect, string text, System.Action onClick)
        {
            Button btn = ModernMenuStyle.MakeButton(parent, rect, text, new Color(0.12f, 0.14f, 0.18f, 0.95f));
            btn.Label.TextScale = ButtonScale;
            btn.OnMouseClick += (s, p) => onClick();
            return btn;
        }

        Button MakeAmountAdjust(Panel parent, Rect rect, string text, int delta)
        {
            Button btn = ModernMenuStyle.MakeButton(parent, rect, text, new Color(0.12f, 0.14f, 0.18f, 0.95f));
            btn.Label.TextScale = ButtonScale;
            btn.OnMouseClick += (s, p) => AdjustAmount(delta);
            return btn;
        }

        void AdjustAmount(int delta)
        {
            if (tab == BankTab.Property)
                return;
            amount = Mathf.Max(1, amount + delta);
            RefreshAll();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        void SelectTab(BankTab next)
        {
            tab = next;
            bodyScrollY = 0f;
            RefreshAll();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        public override void Update()
        {
            if (!IsSetup)
            {
                base.Update();
                return;
            }

            if (mainPanel != null)
                mainPanel.Enabled = false;
            if (card != null)
                card.Enabled = true;

            // Keep classic transaction popups working via base path when a message box is top.
            ParentPanel.Update();
            RefreshSummary();
            LayoutChrome();
            RefreshCloseVisibility();
            UpdateBodyScrolling();

            if (AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity)
            {
                if (InputManager.Instance != null && InputManager.Instance.GetBackButtonUp())
                    CloseModern();
                return;
            }

            int dx, dy;
            if (navigator.TryGetNavigationStep(out dx, out dy))
            {
                if (dy != 0)
                {
                    MoveFocusRow(dy);
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                }
                else if (dx != 0)
                {
                    bool amountAdjust = focusRow == BankFocusRow.Amount && tab != BankTab.Property;
                    HandleFocusHorizontal(dx);
                    if (!amountAdjust)
                        DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                }
            }

            if (focusRow == BankFocusRow.Amount && tab != BankTab.Property)
            {
                if (AndroidXboxGamepadAdapter.LeftTriggerDown)
                {
                    AdjustAmount(-1000);
                }
                else if (AndroidXboxGamepadAdapter.RightTriggerDown)
                {
                    AdjustAmount(1000);
                }
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxLB))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxLB);
                CycleTab(-1);
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxRB);
                CycleTab(1);
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY))
            {
                ModernMenuStyle.ConsumeY();
                ConvertHeavyGoldToLoc();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
            {
                ModernMenuStyle.ConsumeA();
                ActivateFocused();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxX))
            {
                ModernMenuStyle.ConsumeX();
                DoSecondaryAction();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                     || (InputManager.Instance != null && InputManager.Instance.GetBackButtonDown()))
            {
                ModernMenuStyle.ConsumeBAndBack();
                CloseModern();
            }
        }

        void RefreshCloseVisibility()
        {
            bool showClose = !IsControllerUiActive();
            if (closeActionBtn != null)
                closeActionBtn.Enabled = showClose;
            if (!showClose && focusCol > 1)
                focusCol = 1;
        }

        void ApplyBodyScroll()
        {
            if (bodyLabel == null || bodyViewport == null)
                return;
            bodyLabel.RefreshLayout();
            bodyContentH = Mathf.Max(10f, bodyLabel.TextHeight + 2f);
            bodyLabel.Size = new Vector2(bodyViewport.Size.x - 4f, bodyContentH);
            float maxScroll = Mathf.Max(0f, bodyContentH - bodyViewportH);
            bodyScrollY = Mathf.Clamp(bodyScrollY, 0f, maxScroll);
            bodyLabel.Position = new Vector2(2f, 1f - bodyScrollY);
        }

        void ScrollBody(float delta)
        {
            float maxScroll = Mathf.Max(0f, bodyContentH - bodyViewportH);
            if (maxScroll <= 0.5f)
                return;
            float next = Mathf.Clamp(bodyScrollY + delta, 0f, maxScroll);
            if (Mathf.Abs(next - bodyScrollY) < 0.01f)
                return;
            bodyScrollY = next;
            ApplyBodyScroll();
        }

        void UpdateBodyScrolling()
        {
            if (bodyViewport == null)
                return;

            float maxScroll = Mathf.Max(0f, bodyContentH - bodyViewportH);
            bool canScroll = maxScroll > 0.5f;

            Vector2 rightStick = AndroidXboxGamepadAdapter.RightStick;
            if (canScroll && Mathf.Abs(rightStick.y) > 0.25f)
                ScrollBody(-rightStick.y * 48f * Time.unscaledDeltaTime);

            float wheel = Input.GetAxis("Mouse ScrollWheel");
            if (canScroll && Mathf.Abs(wheel) > 0.01f)
                ScrollBody(-wheel * 40f);

            Vector2 mouse = new Vector2(Input.mousePosition.x, AScreen.height - Input.mousePosition.y);
            if (Input.GetMouseButtonDown(0))
            {
                Rect screen = bodyViewport.Rectangle;
                if (screen.Contains(mouse))
                {
                    bodyDragging = true;
                    bodyDragLast = mouse;
                }
            }
            else if (Input.GetMouseButton(0) && bodyDragging)
            {
                float dy = mouse.y - bodyDragLast.y;
                float nativeScale = NativePanel != null ? Mathf.Max(1f, NativePanel.LocalScale.y) : 1f;
                if (canScroll)
                    ScrollBody(-dy / nativeScale);
                bodyDragLast = mouse;
            }
            else if (Input.GetMouseButtonUp(0))
            {
                bodyDragging = false;
            }
        }

        void MoveFocusRow(int dy)
        {
            int r = (int)focusRow + dy;
            r = Mathf.Clamp(r, 0, (int)BankFocusRow.Actions);
            if (tab == BankTab.Property && r == (int)BankFocusRow.Amount)
                r += dy > 0 ? 1 : -1;
            r = Mathf.Clamp(r, 0, (int)BankFocusRow.Actions);
            focusRow = (BankFocusRow)r;
            if (focusRow == BankFocusRow.Tabs)
                focusCol = (int)tab;
            else if (focusRow == BankFocusRow.Actions)
                focusCol = Mathf.Clamp(focusCol, 0, ActionFocusMax());
            ApplyFocus();
            RefreshPrompt();
        }

        void HandleFocusHorizontal(int dx)
        {
            switch (focusRow)
            {
                case BankFocusRow.Tabs:
                    CycleTab(dx);
                    focusCol = (int)tab;
                    ApplyFocus();
                    break;
                case BankFocusRow.Amount:
                    if (tab != BankTab.Property)
                        AdjustAmount(dx * 100);
                    break;
                case BankFocusRow.Actions:
                    focusCol = Mathf.Clamp(focusCol + dx, 0, ActionFocusMax());
                    ApplyFocus();
                    RefreshPrompt();
                    break;
            }
        }

        void ActivateFocused()
        {
            switch (focusRow)
            {
                case BankFocusRow.Convert:
                    ConvertHeavyGoldToLoc();
                    break;
                case BankFocusRow.Amount:
                    DoPrimaryAction();
                    break;
                case BankFocusRow.Actions:
                    if (focusCol == 0)
                        DoPrimaryAction();
                    else if (focusCol == 1)
                        DoSecondaryAction();
                    else if (!IsControllerUiActive())
                        CloseModern();
                    break;
                default:
                    break;
            }
        }

        void ApplyFocus()
        {
            if (!modernBuilt)
                return;

            HighlightButton(convertLocBtn, focusRow == BankFocusRow.Convert, new Color(0.22f, 0.18f, 0.08f, 0.95f));

            for (int i = 0; i < tabButtons.Count; i++)
            {
                Button tb = tabButtons[i];
                if (tb == null)
                    continue;
                bool selected = (int)tab == i;
                bool focused = focusRow == BankFocusRow.Tabs && selected;
                tb.BackgroundColor = selected ? ModernMenuStyle.FocusFill : new Color(0.12f, 0.14f, 0.18f, 0.95f);
                tb.Label.TextColor = selected ? ModernMenuStyle.FocusGold : ModernMenuStyle.MutedText;
                tb.Outline.Color = focused || selected ? ModernMenuStyle.FocusGold : ModernMenuStyle.Gold;
            }

            bool amountOn = focusRow == BankFocusRow.Amount && tab != BankTab.Property;
            if (amountLabel != null)
            {
                amountLabel.TextColor = amountOn ? ModernMenuStyle.FocusGold : ModernMenuStyle.GoldSoft;
                if (amountLabel.Enabled)
                {
                    amountLabel.Text = amountOn
                        ? string.Format("< {0:N0} >", amount)
                        : string.Format("Amount: {0:N0}", amount);
                }
            }
            for (int i = 0; i < amountButtons.Count; i++)
                HighlightButton(amountButtons[i], amountOn, new Color(0.12f, 0.14f, 0.18f, 0.95f));

            for (int i = 0; i < actionButtons.Count; i++)
            {
                bool on = focusRow == BankFocusRow.Actions && i == focusCol;
                HighlightButton(actionButtons[i], on, new Color(0.12f, 0.14f, 0.18f, 0.95f));
            }
        }

        static void HighlightButton(Button button, bool on, Color baseBg)
        {
            if (button == null)
                return;
            button.Outline.Enabled = true;
            button.Outline.Color = on ? ModernMenuStyle.FocusGold : ModernMenuStyle.Gold;
            button.BackgroundColor = on ? ModernMenuStyle.FocusFill : baseBg;
            if (button.Label != null)
                button.Label.TextColor = on ? ModernMenuStyle.FocusGold : ModernMenuStyle.GoldSoft;
        }

        void CycleTab(int delta)
        {
            int count = System.Enum.GetValues(typeof(BankTab)).Length;
            int next = ((int)tab + delta) % count;
            if (next < 0) next += count;
            tab = (BankTab)next;
            bodyScrollY = 0f;
            RefreshAll();
        }

        void RefreshAll()
        {
            if (!modernBuilt)
                return;
            if (tab == BankTab.Property && focusRow == BankFocusRow.Amount)
                focusRow = BankFocusRow.Actions;
            RefreshSummary();
            RefreshTabBody();
            LayoutChrome();
            ApplyFocus();
            RefreshPrompt();
        }

        void RefreshSummary()
        {
            if (!modernBuilt || GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return;

            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            regionIndex = GameManager.Instance.PlayerGPS.CurrentRegionIndex;

            float goldKg = pe.GoldPieces * DaggerfallBankManager.goldUnitWeightInKg;
            goldLabel.Text = string.Format("Carried Gold: {0:N0} gp  ({1:0.###} kg)", pe.GoldPieces, goldKg);
            balanceLabel.Text = string.Format("Bank Balance: {0:N0} gp", DaggerfallBankManager.GetAccountTotal(regionIndex));

            long loan = DaggerfallBankManager.GetLoanedTotal(regionIndex);
            if (loan > 0)
            {
                loanLabel.Text = string.Format("Loan: {0:N0} gp", loan);
                int daysLeft = GetLoanDaysRemaining(regionIndex);
                if (daysLeft < 0)
                {
                    loanDueLabel.Text = "OVERDUE!";
                    loanDueLabel.TextColor = ModernMenuStyle.Crimson;
                }
                else
                {
                    loanDueLabel.Text = string.Format("Due in {0}d", daysLeft);
                    loanDueLabel.TextColor = daysLeft <= LoanDueWarnDays ? Amber : ModernMenuStyle.MutedText;
                }
            }
            else
            {
                loanLabel.Text = "Loan: none";
                loanDueLabel.Text = string.Empty;
            }

            int excess = pe.GoldPieces - PocketGoldReserve;
            convertLocBtn.Label.Text = excess >= LocMinimum
                ? string.Format("Y  Convert {0:N0} gp to Letter of Credit (keep {1})", excess, PocketGoldReserve)
                : string.Format("Y  Convert Heavy Gold to LOC (need {0}+ above reserve)", LocMinimum);
        }

        void RefreshTabBody()
        {
            RefreshTabButtons();
            bool showAmount = tab != BankTab.Property;
            if (amountLabel != null)
                amountLabel.Enabled = showAmount;
            for (int i = 0; i < amountButtons.Count; i++)
            {
                if (amountButtons[i] != null)
                    amountButtons[i].Enabled = showAmount;
            }

            switch (tab)
            {
                case BankTab.Deposit:
                    bodyLabel.Text = "Deposit gold into this region's bank account. A Deposit  |  X Deposit all Letters of Credit";
                    amountLabel.Text = string.Format("Amount: {0:N0}", amount);
                    SetActionLabels("Deposit", "Deposit LOC", "X Close");
                    break;
                case BankTab.Withdraw:
                    bodyLabel.Text = "Withdraw gold (weight applies) or buy a Letter of Credit from account (1% fee, min 100). A Withdraw Gold  |  X Withdraw LOC";
                    amountLabel.Text = string.Format("Amount: {0:N0}", amount);
                    SetActionLabels("Withdraw", "Withdraw LOC", "X Close");
                    break;
                case BankTab.Loans:
                    bodyLabel.Text = string.Format(
                        "Borrow up to {0:N0} gp (10% interest, 1 year). A Borrow  |  X Repay loan from gold",
                        FormulaHelper.CalculateMaxBankLoan());
                    amountLabel.Text = string.Format("Amount: {0:N0}", amount);
                    SetActionLabels("Borrow", "Repay", "X Close");
                    break;
                case BankTab.Property:
                    bodyLabel.Text = "Buy or sell a house in this town, or a ship in a port town. A House  |  X Ship";
                    amountLabel.Text = string.Empty;
                    SetActionLabels("House", "Ship", "X Close");
                    break;
            }
            ApplyBodyScroll();
        }

        void RefreshTabButtons()
        {
            for (int i = 0; i < tabButtons.Count; i++)
            {
                Button tb = tabButtons[i];
                bool active = (int)tab == i;
                tb.BackgroundColor = active ? ModernMenuStyle.FocusFill : new Color(0.12f, 0.14f, 0.18f, 0.95f);
                tb.Label.TextColor = active ? ModernMenuStyle.FocusGold : ModernMenuStyle.MutedText;
                tb.Outline.Color = active ? ModernMenuStyle.FocusGold : ModernMenuStyle.Gold;
            }
        }

        void SetActionLabels(string a, string x, string b)
        {
            if (actionButtons.Count < 3)
                return;
            actionButtons[0].Label.Text = a;
            actionButtons[1].Label.Text = x;
            actionButtons[2].Label.Text = b;
        }

        void RefreshPrompt()
        {
            if (promptLabel == null)
                return;
            string gamepad;
            switch (focusRow)
            {
                case BankFocusRow.Convert:
                    gamepad = "A Convert to LOC  |  Up/Down Focus  |  B Close";
                    break;
                case BankFocusRow.Tabs:
                    gamepad = "Left/Right Tab  |  Up/Down Focus  |  B Close";
                    break;
                case BankFocusRow.Amount:
                    gamepad = "[Left/Right] or [LT/RT] Adjust  |  A Confirm  |  B Close";
                    break;
                default:
                    gamepad = "Left/Right Select  |  A Confirm  |  B Close";
                    break;
            }
            promptLabel.Text = ModernMenuStyle.GamepadPrompt(
                gamepad,
                "Tabs  |  Amount  |  Actions  |  Convert LOC  |  Close");
        }

        void DoPrimaryAction()
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            switch (tab)
            {
                case BankTab.Deposit:
                    DaggerfallBankManager.MakeTransaction(TransactionType.Depositing_gold, amount, regionIndex);
                    break;
                case BankTab.Withdraw:
                    DaggerfallBankManager.MakeTransaction(TransactionType.Withdrawing_gold, amount, regionIndex);
                    break;
                case BankTab.Loans:
                    if (DaggerfallBankManager.HasDefaulted(regionIndex))
                        GeneratePopup(TransactionResult.ALREADY_DEFAULTED);
                    else if (DaggerfallBankManager.HasLoan(regionIndex))
                        GeneratePopup(TransactionResult.ALREADY_HAVE_LOAN);
                    else
                        DaggerfallBankManager.MakeTransaction(TransactionType.Borrowing_loan, amount, regionIndex);
                    break;
                case BankTab.Property:
                    TryBuyOrSellHouse();
                    break;
            }
            RefreshAll();
        }

        void DoSecondaryAction()
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            switch (tab)
            {
                case BankTab.Deposit:
                    GeneratePopup(TransactionResult.DEPOSIT_LOC);
                    break;
                case BankTab.Withdraw:
                    DaggerfallBankManager.MakeTransaction(TransactionType.Withdrawing_Letter, amount, regionIndex);
                    break;
                case BankTab.Loans:
                    if (DaggerfallBankManager.HasLoan(regionIndex))
                        DaggerfallBankManager.MakeTransaction(TransactionType.Repaying_loan, amount, regionIndex);
                    else
                        ModernQuestToast.Show("No active loan in this region");
                    break;
                case BankTab.Property:
                    TryBuyOrSellShip();
                    break;
            }
            RefreshAll();
        }

        void ConvertHeavyGoldToLoc()
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            if (pe == null)
                return;

            int excess = pe.GoldPieces - PocketGoldReserve;
            if (excess < LocMinimum)
            {
                ModernQuestToast.Show(string.Format(
                    "Need at least {0} gp above the {1} gp pocket reserve", LocMinimum, PocketGoldReserve));
                return;
            }

            // Convert carried gold -> weightless LOC (same construction path as bank Withdraw_LOC / trade overweight).
            pe.GoldPieces -= excess;
            DaggerfallUnityItem loc = ItemBuilder.CreateItem(ItemGroups.MiscItems, (int)MiscItems.Letter_of_credit);
            loc.value = excess;
            pe.Items.AddItem(loc, ItemCollection.AddPosition.Front);

            float savedKg = excess * DaggerfallBankManager.goldUnitWeightInKg;
            ModernQuestToast.Show(string.Format(
                "Converted {0:N0} gp to Letter of Credit (-{1:0.###} kg)", excess, savedKg));
            DaggerfallUI.Instance.PlayOneShot(SoundClips.GoldPieces);
            RefreshAll();
        }

        void TryBuyOrSellHouse()
        {
            if (DaggerfallBankManager.OwnsHouse)
            {
                // Sell path -- reuse classic sell offer popup.
                BuildingDirectory buildingDirectory = GameManager.Instance.StreamingWorld.GetCurrentBuildingDirectory();
                if (buildingDirectory)
                {
                    BuildingSummary house;
                    if (buildingDirectory.GetBuildingSummary(DaggerfallBankManager.OwnedHouseKey, out house))
                        GeneratePopup(TransactionResult.SELL_HOUSE_OFFER, DaggerfallBankManager.GetHouseSellPrice(house));
                }
            }
            else
            {
                BuildingDirectory buildingDirectory = GameManager.Instance.StreamingWorld.GetCurrentBuildingDirectory();
                if (buildingDirectory)
                {
                    List<BuildingSummary> housesForSale = buildingDirectory.GetHousesForSale();
                    if (housesForSale.Count > 0)
                        uiManager.PushWindow(UIWindowFactory.GetInstanceWithArgs(UIWindowType.BankPurchasePopup, new object[] { uiManager, this, housesForSale }));
                    else
                        GeneratePopup(TransactionResult.NO_HOUSES_FOR_SALE);
                }
                else
                    GeneratePopup(TransactionResult.NO_HOUSES_FOR_SALE);
            }
        }

        void TryBuyOrSellShip()
        {
            if (DaggerfallBankManager.OwnsShip)
            {
                GeneratePopup(TransactionResult.SELL_SHIP_OFFER, DaggerfallBankManager.GetShipSellPrice(DaggerfallBankManager.OwnedShip));
            }
            else if (GameManager.Instance.PlayerGPS.CurrentLocation.Exterior.ExteriorData.PortTownAndUnknown == 0)
            {
                GeneratePopup(TransactionResult.NOT_PORT_TOWN);
            }
            else
            {
                uiManager.PushWindow(UIWindowFactory.GetInstanceWithArgs(UIWindowType.BankPurchasePopup, new object[] { uiManager, this, null }));
            }
        }

        static int GetLoanDaysRemaining(int regionIndex)
        {
            long due = DaggerfallBankManager.GetLoanDueDate(regionIndex);
            if (due == 0)
                return int.MaxValue;
            uint now = DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.ToClassicDaggerfallTime();
            long remainingMinutes = due - now;
            if (remainingMinutes < 0)
                return -1;
            return Mathf.CeilToInt(remainingMinutes / (float)DaggerfallDateTime.MinutesPerDay);
        }

        void CloseModern()
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            CloseWindow();
        }
    }
}
