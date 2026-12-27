// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Compact town-scholar research overlay: pick unstudied creatures, pay fee (or free if guild member).
    /// </summary>
    public class BestiaryScholarOverlay : DaggerfallPopupWindow
    {
        const float RowHeight = 15f;
        const float RowGap = 3f;
        const int MaxRows = 5;

        static readonly Color CardBg = new Color(16f / 255f, 18f / 255f, 24f / 255f, 0.95f);
        static readonly Color Gold = new Color(0xC9 / 255f, 0xA4 / 255f, 0x5C / 255f, 1f);
        static readonly Color RowBg = new Color(0.1f, 0.11f, 0.15f, 0.95f);
        static readonly Color RowFocus = new Color(0.85f, 0.65f, 0.15f, 0.28f);

        readonly bool freeForMember;
        readonly string scholarTitle;

        Panel card;
        TextLabel titleLabel;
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
            float width = unfolded ? 280f : 268f;
            float height = unfolded ? 168f : 160f;

            card = new Panel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Middle,
                Size = new Vector2(width, height),
                BackgroundColor = CardBg,
            };
            card.Outline.Enabled = true;
            card.Outline.Color = Gold;
            NativePanel.Components.Add(card);

            titleLabel = ModernMenuStyle.Label(card, new Vector2(10, 5), "Research Bestiary", ModernMenuStyle.GoldSoft, 0.8f);
            titleLabel.Size = new Vector2(width - 62, 12);

            closeBtn = ModernMenuStyle.MakeButton(
                card,
                new Rect(width - 50, 3, 46, 12),
                "X Close",
                new Color(0.22f, 0.1f, 0.1f, 0.95f));
            closeBtn.Label.TextScale = 0.52f;
            closeBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                CloseWindow();
            };

            feeLabel = ModernMenuStyle.Label(card, new Vector2(10, 18), string.Empty, ModernMenuStyle.MutedText, 0.55f);
            feeLabel.Size = new Vector2(width - 20, 12);
            feeLabel.WrapText = true;
            feeLabel.WrapWords = true;
            feeLabel.MaxWidth = (int)(width - 20);

            rangeLabel = ModernMenuStyle.Label(card, new Vector2(10, 30), string.Empty, ModernMenuStyle.MutedText, 0.45f);
            rangeLabel.Size = new Vector2(width - 52, 10);

            scrollUpBtn = ModernMenuStyle.MakeButton(
                card,
                new Rect(width - 40, 29, 13, 10),
                "^",
                new Color(0.12f, 0.14f, 0.18f, 0.95f));
            scrollUpBtn.Label.TextScale = 0.55f;
            scrollUpBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                ScrollList(-1);
            };

            scrollDownBtn = ModernMenuStyle.MakeButton(
                card,
                new Rect(width - 25, 29, 13, 10),
                "v",
                new Color(0.12f, 0.14f, 0.18f, 0.95f));
            scrollDownBtn.Label.TextScale = 0.55f;
            scrollDownBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                ScrollList(1);
            };

            promptLabel = ModernMenuStyle.Label(card, new Vector2(8, height - 12), string.Empty, ModernMenuStyle.MutedText, 0.5f);
            promptLabel.Size = new Vector2(width - 16, 10);

            emptyLabel = ModernMenuStyle.Label(card, new Vector2(10, 46), string.Empty, ModernMenuStyle.BodyText, 0.55f);
            emptyLabel.Size = new Vector2(width - 20, 40);
            emptyLabel.WrapText = true;
            emptyLabel.WrapWords = true;
            emptyLabel.MaxWidth = (int)(width - 20);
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

        void Rebuild()
        {
            pending.Clear();
            pending.AddRange(BestiaryStore.GetUnstudiedEncountered());
            if (focusIndex >= pending.Count)
                focusIndex = Mathf.Max(0, pending.Count - 1);
            EnsureFocusVisible();

            string feeText = freeForMember
                ? string.Format("{0} - guild courtesy: FREE research", scholarTitle)
                : string.Format("{0} - {1} gp per creature", scholarTitle, BestiaryStore.ScholarFeeGold);
            feeLabel.Text = feeText;

            RefreshFooter();
            RebuildRows();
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
                    emptyLabel.Text = "No unstudied creatures. Hunt first, then return.";
                }
                return;
            }

            if (emptyLabel != null)
            {
                emptyLabel.Enabled = false;
                emptyLabel.Text = string.Empty;
            }

            int end = Mathf.Min(pending.Count, listOffset + MaxRows);
            for (int i = listOffset; i < end; i++)
            {
                MobileTypes type = pending[i];
                int captured = i;
                float y = 42f + (i - listOffset) * (RowHeight + RowGap);
                string name = BestiaryData.Truncate(BestiaryData.GetDisplayName(type), 22);
                string fee = freeForMember ? "FREE" : (BestiaryStore.ScholarFeeGold + " gp");
                string label = name + "  -  " + fee;

                Button btn = ModernMenuStyle.MakeButton(
                    card,
                    new Rect(10, y, width - 20, RowHeight),
                    label,
                    RowBg);
                btn.Label.TextScale = 0.55f;
                btn.OnMouseClick += (s, p) =>
                {
                    focusIndex = captured;
                    RefreshFocus();
                    ResearchSelected();
                };
                rowButtons.Add(btn);
            }

            float allY = 42f + MaxRows * (RowHeight + RowGap) + 2f;
            if (allY + 14f < card.Size.y - 14f)
            {
                researchAllBtn = ModernMenuStyle.MakeButton(
                    card,
                    new Rect(10, allY, width - 20, 14),
                    "Y  Research All",
                    new Color(0.22f, 0.18f, 0.08f, 0.95f));
                researchAllBtn.Label.TextScale = 0.55f;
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
            for (int i = 0; i < rowCount && i < rowButtons.Count; i++)
            {
                int absolute = listOffset + i;
                rowButtons[i].BackgroundColor = absolute == focusIndex ? RowFocus : RowBg;
            }
        }

        void ResearchSelected()
        {
            if (pending.Count == 0 || focusIndex < 0 || focusIndex >= pending.Count)
                return;

            string toast;
            bool ok = BestiaryStore.TryResearch(pending[focusIndex], freeForMember, out toast);
            ShowToast(toast);
            if (ok)
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.SpellImpactMagic);
                Rebuild();
            }
            else
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
        }

        void ResearchAll()
        {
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
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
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
