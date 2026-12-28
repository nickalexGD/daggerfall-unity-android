// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Town-scholar Book Knowledge overlay: capped research (never Tier 3/4 mastery),
    /// tiered pricing, live gold, and controller-friendly chrome.
    /// </summary>
    public class BestiaryScholarOverlay : DaggerfallPopupWindow
    {
        const float RowHeight = 16f;
        const float RowGap = 3f;
        const int MaxRows = 4;

        static readonly Color CardBg = new Color(16f / 255f, 18f / 255f, 24f / 255f, 0.95f);
        static readonly Color Gold = new Color(0xC9 / 255f, 0xA4 / 255f, 0x5C / 255f, 1f);
        static readonly Color WarmGoldText = new Color(0.98f, 0.86f, 0.42f, 1f);
        static readonly Color RowBg = new Color(0.1f, 0.11f, 0.15f, 0.95f);
        static readonly Color RowFocus = new Color(0.85f, 0.65f, 0.15f, 0.28f);
        static readonly Color RowUnaffordable = new Color(0.08f, 0.08f, 0.1f, 0.72f);
        static readonly Color DimText = new Color(0.45f, 0.48f, 0.52f, 0.9f);

        readonly bool freeForMember;
        readonly string scholarTitle;

        Panel card;
        TextLabel titleLabel;
        TextLabel goldLabel;
        TextLabel feeLabel;
        TextLabel promptLabel;
        TextLabel emptyLabel;
        TextLabel rangeLabel;
        Button closeBtn;
        Button scrollUpBtn;
        Button scrollDownBtn;
        Button researchAllBtn;
        readonly List<Button> rowButtons = new List<Button>();
        readonly List<MobileTypes> pending = new List<MobileTypes>();
        int focusIndex;
        int listOffset;
        bool built;
        float cardWidth;
        float cardHeight;

        public BestiaryScholarOverlay(IUserInterfaceManager uiManager, bool freeForMember, string scholarTitle = "Town Scholar")
            : base(uiManager)
        {
            AllowCancel = true;
            this.freeForMember = freeForMember;
            this.scholarTitle = scholarTitle;
        }

        protected override void Setup()
        {
            ParentPanel.BackgroundColor = new Color(0f, 0f, 0f, 0.55f);

            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            cardWidth = unfolded ? 300f : 286f;
            // Tall enough for gold + 4 book rows + Research All without colliding with the prompt.
            cardHeight = unfolded ? 176f : 168f;

            card = new Panel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Middle,
                Size = new Vector2(cardWidth, cardHeight),
                BackgroundColor = CardBg,
            };
            card.Outline.Enabled = true;
            card.Outline.Color = Gold;
            NativePanel.Components.Add(card);

            titleLabel = ModernMenuStyle.Label(card, new Vector2(10, 4), "Research Bestiary", ModernMenuStyle.GoldSoft, 1.0f);
            titleLabel.Size = new Vector2(cardWidth - 70, 13);

            closeBtn = ModernMenuStyle.MakeButton(
                card,
                new Rect(cardWidth - 52, 3, 46, 13),
                "X Close",
                new Color(0.22f, 0.1f, 0.1f, 0.95f));
            closeBtn.Label.TextScale = 0.62f;
            closeBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                CloseWindow();
            };
            closeBtn.Enabled = !IsControllerUiActive();

            goldLabel = ModernMenuStyle.Label(card, new Vector2(10, 18), string.Empty, WarmGoldText, 0.88f);
            goldLabel.Size = new Vector2(cardWidth - 20, 12);

            feeLabel = ModernMenuStyle.Label(card, new Vector2(10, 30), string.Empty, ModernMenuStyle.MutedText, 0.72f);
            feeLabel.Size = new Vector2(cardWidth - 20, 12);
            feeLabel.WrapText = true;
            feeLabel.WrapWords = true;
            feeLabel.MaxWidth = (int)(cardWidth - 20);

            rangeLabel = ModernMenuStyle.Label(card, new Vector2(10, 42), string.Empty, ModernMenuStyle.MutedText, 0.62f);
            rangeLabel.Size = new Vector2(cardWidth - 52, 10);

            scrollUpBtn = ModernMenuStyle.MakeButton(
                card,
                new Rect(cardWidth - 40, 41, 13, 11),
                "^",
                new Color(0.12f, 0.14f, 0.18f, 0.95f));
            scrollUpBtn.Label.TextScale = 0.62f;
            scrollUpBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                ScrollList(-1);
            };

            scrollDownBtn = ModernMenuStyle.MakeButton(
                card,
                new Rect(cardWidth - 25, 41, 13, 11),
                "v",
                new Color(0.12f, 0.14f, 0.18f, 0.95f));
            scrollDownBtn.Label.TextScale = 0.62f;
            scrollDownBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                ScrollList(1);
            };

            promptLabel = ModernMenuStyle.Label(card, new Vector2(8, cardHeight - 13), string.Empty, ModernMenuStyle.MutedText, 0.62f);
            promptLabel.Size = new Vector2(cardWidth - 16, 11);

            emptyLabel = ModernMenuStyle.Label(card, new Vector2(10, 58), string.Empty, ModernMenuStyle.BodyText, 0.82f);
            emptyLabel.Size = new Vector2(cardWidth - 20, 48);
            emptyLabel.WrapText = true;
            emptyLabel.WrapWords = true;
            emptyLabel.MaxWidth = (int)(cardWidth - 20);
            emptyLabel.Enabled = false;

            built = true;
            Rebuild();
        }

        public override void OnPush()
        {
            base.OnPush();
            if (built)
                Rebuild();
        }

        public override void Update()
        {
            base.Update();
            if (!built)
                return;

            if (closeBtn != null)
                closeBtn.Enabled = !IsControllerUiActive();

            RefreshGoldLabel();
            RefreshFooter();

            if (AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity)
            {
                if (InputManager.Instance != null && InputManager.Instance.GetBackButtonUp())
                {
                    ModernMenuStyle.ConsumeBAndBack();
                    CloseWindow();
                }
                return;
            }

            int dy = 0;
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp)) dy = -1;
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown)) dy = 1;
            if (dy != 0 && pending.Count > 0)
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp);
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown);
                int next = Mathf.Clamp(focusIndex + dy, 0, pending.Count - 1);
                if (next != focusIndex)
                {
                    int previousOffset = listOffset;
                    focusIndex = next;
                    EnsureFocusVisible();
                    if (listOffset != previousOffset)
                        RebuildRows();
                    else
                        RefreshFocus();
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                }
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
            {
                ModernMenuStyle.ConsumeA();
                ResearchSelected();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY))
            {
                ModernMenuStyle.ConsumeY();
                ResearchAll();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                     || (InputManager.Instance != null && InputManager.Instance.GetBackButtonDown()))
            {
                ModernMenuStyle.ConsumeBAndBack();
                CloseWindow();
            }
        }

        static bool IsControllerUiActive()
        {
            return GamepadMapInput.IsActive
                || (AndroidXboxGamepadAdapter.IsGamepadMode && !AndroidXboxGamepadAdapter.HasRecentTouchActivity);
        }

        void Rebuild()
        {
            pending.Clear();
            pending.AddRange(BestiaryStore.GetUnstudiedEncountered());
            if (focusIndex >= pending.Count)
                focusIndex = Mathf.Max(0, pending.Count - 1);
            EnsureFocusVisible();

            string feeText = freeForMember
                ? string.Format("{0} - guild courtesy: FREE Book Knowledge", scholarTitle)
                : string.Format("{0} - Book Knowledge only (never full mastery)", scholarTitle);
            feeLabel.Text = feeText;

            RefreshGoldLabel();
            RefreshFooter();
            RebuildRows();
        }

        void RefreshGoldLabel()
        {
            if (goldLabel == null)
                return;
            int gold = GetPlayerGold();
            goldLabel.Text = string.Format("Your Gold: {0} gp", gold);
            goldLabel.TextColor = WarmGoldText;
        }

        static int GetPlayerGold()
        {
            PlayerEntity player = GameManager.Instance != null ? GameManager.Instance.PlayerEntity : null;
            if (player == null)
                return 0;
            return player.GetGoldAmount();
        }

        void RefreshFooter()
        {
            if (promptLabel == null)
                return;
            promptLabel.Text = ModernMenuStyle.GamepadPrompt(
                "A Research - Y Research All - B Close",
                "Tap Research - Research All - ^/v Scroll - Close");
        }

        void ScrollList(int delta)
        {
            if (pending.Count <= MaxRows)
                return;
            int maxOffset = Mathf.Max(0, pending.Count - MaxRows);
            int next = Mathf.Clamp(listOffset + delta, 0, maxOffset);
            if (next == listOffset)
                return;
            listOffset = next;
            if (focusIndex < listOffset)
                focusIndex = listOffset;
            if (focusIndex >= listOffset + MaxRows)
                focusIndex = listOffset + MaxRows - 1;
            RebuildRows();
        }

        void EnsureFocusVisible()
        {
            if (pending.Count == 0)
            {
                listOffset = 0;
                return;
            }
            if (focusIndex < listOffset)
                listOffset = focusIndex;
            if (focusIndex >= listOffset + MaxRows)
                listOffset = focusIndex - MaxRows + 1;
            listOffset = Mathf.Clamp(listOffset, 0, Mathf.Max(0, pending.Count - MaxRows));
        }

        void RebuildRows()
        {
            for (int i = 0; i < rowButtons.Count; i++)
                card.Components.Remove(rowButtons[i]);
            rowButtons.Clear();
            if (researchAllBtn != null)
            {
                card.Components.Remove(researchAllBtn);
                researchAllBtn = null;
            }

            float width = card.Size.x;
            RefreshScrollChrome();
            if (pending.Count == 0)
            {
                if (emptyLabel != null)
                {
                    emptyLabel.Enabled = true;
                    emptyLabel.Text = "No Book Knowledge left to buy. Hunt new foes, or finish field study yourself.";
                }
                return;
            }

            if (emptyLabel != null)
            {
                emptyLabel.Enabled = false;
                emptyLabel.Text = string.Empty;
            }

            int playerGold = GetPlayerGold();
            int end = Mathf.Min(pending.Count, listOffset + MaxRows);
            for (int i = listOffset; i < end; i++)
            {
                MobileTypes type = pending[i];
                int captured = i;
                float y = 54f + (i - listOffset) * (RowHeight + RowGap);
                int price = BestiaryStore.GetScholarResearchPrice(type);
                bool canAfford = freeForMember || playerGold >= price;
                string name = BestiaryData.Truncate(BestiaryData.GetDisplayName(type), 18);
                string feePart = freeForMember ? "FREE" : (price + " gp");
                string label = name + " - " + feePart + " (Book Knowledge)";

                Button btn = ModernMenuStyle.MakeButton(
                    card,
                    new Rect(10, y, width - 20, RowHeight),
                    label,
                    canAfford ? RowBg : RowUnaffordable);
                btn.Label.TextScale = 0.82f;
                btn.Label.TextColor = canAfford ? ModernMenuStyle.GoldSoft : DimText;
                btn.OnMouseClick += (s, p) =>
                {
                    focusIndex = captured;
                    RefreshFocus();
                    ResearchSelected();
                };
                rowButtons.Add(btn);
            }

            float allY = 54f + MaxRows * (RowHeight + RowGap) + 2f;
            if (allY + 15f < card.Size.y - 14f)
            {
                int total = freeForMember ? 0 : BestiaryStore.GetScholarResearchAllPrice();
                bool canAffordAll = freeForMember || playerGold >= total;
                string allLabel = freeForMember
                    ? "Y Research All (FREE)"
                    : string.Format("Y Research All ({0} gp)", total);
                researchAllBtn = ModernMenuStyle.MakeButton(
                    card,
                    new Rect(10, allY, width - 20, 15),
                    allLabel,
                    canAffordAll
                        ? new Color(0.22f, 0.18f, 0.08f, 0.95f)
                        : RowUnaffordable);
                researchAllBtn.Label.TextScale = 0.82f;
                researchAllBtn.Label.TextColor = canAffordAll ? ModernMenuStyle.GoldSoft : DimText;
                researchAllBtn.OnMouseClick += (s, p) => ResearchAll();
            }

            RefreshFocus();
        }

        void RefreshScrollChrome()
        {
            bool canScroll = pending.Count > MaxRows;
            bool canUp = canScroll && listOffset > 0;
            bool canDown = canScroll && listOffset + MaxRows < pending.Count;
            SetScrollButtonState(scrollUpBtn, canUp, canScroll);
            SetScrollButtonState(scrollDownBtn, canDown, canScroll);
            if (rangeLabel != null)
            {
                if (pending.Count == 0)
                    rangeLabel.Text = string.Empty;
                else if (canScroll)
                {
                    int start = listOffset + 1;
                    int end = Mathf.Min(pending.Count, listOffset + MaxRows);
                    rangeLabel.Text = string.Format("{0}-{1} of {2}", start, end, pending.Count);
                }
                else
                    rangeLabel.Text = string.Format("{0} waiting", pending.Count);
            }
        }

        static void SetScrollButtonState(Button button, bool active, bool visibleBtn)
        {
            if (button == null)
                return;
            button.Enabled = visibleBtn;
            if (!visibleBtn)
                return;
            button.BackgroundColor = active
                ? new Color(0.12f, 0.14f, 0.18f, 0.95f)
                : new Color(0.08f, 0.09f, 0.12f, 0.55f);
            button.Label.TextColor = active ? ModernMenuStyle.GoldSoft : ModernMenuStyle.MutedText;
            button.Outline.Color = active ? Gold : new Color(0.35f, 0.38f, 0.42f, 0.45f);
        }

        void RefreshFocus()
        {
            int rowCount = Mathf.Min(pending.Count, MaxRows);
            int playerGold = GetPlayerGold();
            for (int i = 0; i < rowCount && i < rowButtons.Count; i++)
            {
                int absolute = listOffset + i;
                bool focused = absolute == focusIndex;
                bool canAfford = true;
                if (!freeForMember && absolute >= 0 && absolute < pending.Count)
                    canAfford = playerGold >= BestiaryStore.GetScholarResearchPrice(pending[absolute]);

                if (focused)
                    rowButtons[i].BackgroundColor = RowFocus;
                else
                    rowButtons[i].BackgroundColor = canAfford ? RowBg : RowUnaffordable;
            }
        }

        void ResearchSelected()
        {
            if (pending.Count == 0 || focusIndex < 0 || focusIndex >= pending.Count)
                return;

            MobileTypes type = pending[focusIndex];
            if (!freeForMember)
            {
                int fee = BestiaryStore.GetScholarResearchPrice(type);
                if (GetPlayerGold() < fee)
                {
                    PlayDenied();
                    ShowToast(string.Format("Need {0} gp for Book Knowledge.", fee));
                    RefreshGoldLabel();
                    RefreshFocus();
                    return;
                }
            }

            string toast;
            bool ok = BestiaryStore.TryResearch(type, freeForMember, out toast);
            ShowToast(toast);
            if (ok)
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.SpellImpactMagic);
                Rebuild();
            }
            else
            {
                PlayDenied();
                RefreshGoldLabel();
                RebuildRows();
            }
        }

        void ResearchAll()
        {
            if (pending.Count == 0)
                return;

            if (!freeForMember)
            {
                int total = BestiaryStore.GetScholarResearchAllPrice();
                if (GetPlayerGold() < total)
                {
                    // Still allow partial Research All when at least the cheapest is affordable.
                    int cheapest = int.MaxValue;
                    for (int i = 0; i < pending.Count; i++)
                    {
                        int p = BestiaryStore.GetScholarResearchPrice(pending[i]);
                        if (p < cheapest)
                            cheapest = p;
                    }
                    if (cheapest == int.MaxValue || GetPlayerGold() < cheapest)
                    {
                        PlayDenied();
                        ShowToast(string.Format("Need {0} gp for Book Knowledge.", total));
                        RefreshGoldLabel();
                        RebuildRows();
                        return;
                    }
                }
            }

            string toast;
            int done = BestiaryStore.TryResearchAll(freeForMember, out toast);
            ShowToast(toast);
            if (done > 0)
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.SpellImpactMagic);
                Rebuild();
            }
            else
            {
                PlayDenied();
                RefreshGoldLabel();
                RebuildRows();
            }
        }

        static void PlayDenied()
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.Parry1);
        }

        static void ShowToast(string text)
        {
            if (string.IsNullOrEmpty(text))
                return;
            if (ModernQuestToast.Instance != null)
                ModernQuestToast.Show(text, 3.4f);
            else
                DaggerfallUI.AddHUDText(text);
        }
    }
}
