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
    /// Witcher-style Bestiary browser — charcoal/gold, Z Fold 8 friendly, zero overlap.
    /// Native 320×200 space with FoldableLayoutAdapter-aware sizing.
    /// </summary>
    public class ModernBestiaryWindow : DaggerfallPopupWindow
    {
        enum FilterTab { All = 0, Unstudied = 1, Studied = 2 }

        const int TabCount = 3;
        const float RowHeight = 16f;
        const float RowGap = 3f;
        const int MaxVisibleRows = 6;

        static readonly Color CardBg = new Color(16f / 255f, 18f / 255f, 24f / 255f, 0.95f);
        static readonly Color Gold = new Color(0xC9 / 255f, 0xA4 / 255f, 0x5C / 255f, 1f);
        static readonly Color DetailBg = new Color(0.07f, 0.08f, 0.11f, 0.92f);
        static readonly Color RowBg = new Color(0.1f, 0.11f, 0.15f, 0.95f);
        static readonly Color RowFocus = new Color(0.85f, 0.65f, 0.15f, 0.28f);

        Panel card;
        TextLabel titleLabel;
        TextLabel progressLabel;
        TextLabel filterLabel;
        TextLabel promptLabel;
        Panel listPanel;
        Panel detailPanel;
        TextLabel detailNameLabel;
        TextLabel detailKillsLabel;
        TextLabel detailBodyLabel;
        TextLabel detailTierLabel;
        TextLabel detailResistsLabel;
        TextLabel detailNotesLabel;
        readonly List<Button> rowButtons = new List<Button>();
        readonly List<MobileTypes> visible = new List<MobileTypes>();

        FilterTab filter = FilterTab.All;
        int focusIndex;
        int listOffset;
        bool built;

        public ModernBestiaryWindow(IUserInterfaceManager uiManager)
            : base(uiManager)
        {
            AllowCancel = true;
        }

        protected override void Setup()
        {
            ParentPanel.BackgroundColor = new Color(0f, 0f, 0f, 0.55f);

            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            // ~86% × ~84% of native 320×200 — generous outer margin on both fold states.
            float width = unfolded ? 276f : 268f;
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

            titleLabel = ModernMenuStyle.Label(card, new Vector2(10, 5), "Bestiary", ModernMenuStyle.GoldSoft, 0.85f);

            // Compact progress badge sits after title with clear gap before filter.
            progressLabel = ModernMenuStyle.Label(card, new Vector2(72, 6), string.Empty, ModernMenuStyle.MutedText, 0.52f);
            progressLabel.Size = new Vector2(88, 10);

            float filterX = width - 100;
            filterLabel = ModernMenuStyle.Label(card, new Vector2(filterX, 6), string.Empty, ModernMenuStyle.GoldSoft, 0.52f);
            filterLabel.Size = new Vector2(90, 10);

            // Touch-friendly filter cycle hit target (also mirrors LB/RB)
            Button filterBtn = ModernMenuStyle.MakeButton(
                card,
                new Rect(filterX, 4, 92, 12),
                string.Empty,
                Color.clear);
            filterBtn.Outline.Enabled = false;
            filterBtn.OnMouseClick += (s, p) => CycleFilter(1);

            float contentTop = 20f;
            float contentBottom = height - 16f;
            float contentH = contentBottom - contentTop;
            float leftW = Mathf.Floor(width * 0.40f) - 8f;
            float rightW = width - leftW - 22f;

            listPanel = new Panel
            {
                Position = new Vector2(8, contentTop),
                Size = new Vector2(leftW, contentH),
                BackgroundColor = DetailBg,
            };
            listPanel.Outline.Enabled = true;
            listPanel.Outline.Color = new Color(Gold.r, Gold.g, Gold.b, 0.45f);
            card.Components.Add(listPanel);

            detailPanel = new Panel
            {
                Position = new Vector2(12 + leftW, contentTop),
                Size = new Vector2(rightW, contentH),
                BackgroundColor = DetailBg,
            };
            detailPanel.Outline.Enabled = true;
            detailPanel.Outline.Color = new Color(Gold.r, Gold.g, Gold.b, 0.45f);
            card.Components.Add(detailPanel);

            detailNameLabel = ModernMenuStyle.Label(detailPanel, new Vector2(8, 6), string.Empty, ModernMenuStyle.GoldSoft, 0.75f);
            detailNameLabel.Size = new Vector2(rightW - 16, 12);

            detailKillsLabel = ModernMenuStyle.Label(detailPanel, new Vector2(8, 18), string.Empty, ModernMenuStyle.MutedText, 0.55f);
            detailKillsLabel.Size = new Vector2(rightW - 16, 10);

            detailTierLabel = ModernMenuStyle.Label(detailPanel, new Vector2(8, 32), string.Empty, ModernMenuStyle.GoldSoft, 0.6f);
            detailTierLabel.Size = new Vector2(rightW - 16, 12);

            detailResistsLabel = ModernMenuStyle.Label(detailPanel, new Vector2(8, 46), string.Empty, ModernMenuStyle.BodyText, 0.55f);
            detailResistsLabel.Size = new Vector2(rightW - 16, 24);
            detailResistsLabel.WrapText = true;
            detailResistsLabel.WrapWords = true;
            detailResistsLabel.MaxWidth = (int)(rightW - 16);

            detailNotesLabel = ModernMenuStyle.Label(detailPanel, new Vector2(8, 74), string.Empty, ModernMenuStyle.BodyText, 0.55f);
            detailNotesLabel.Size = new Vector2(rightW - 16, contentH - 82);
            detailNotesLabel.WrapText = true;
            detailNotesLabel.WrapWords = true;
            detailNotesLabel.MaxWidth = (int)(rightW - 16);

            detailBodyLabel = ModernMenuStyle.Label(detailPanel, new Vector2(8, 32), string.Empty, ModernMenuStyle.BodyText, 0.55f);
            detailBodyLabel.Size = new Vector2(rightW - 16, contentH - 42);
            detailBodyLabel.WrapText = true;
            detailBodyLabel.WrapWords = true;
            detailBodyLabel.MaxWidth = (int)(rightW - 16);

            promptLabel = ModernMenuStyle.Label(card, new Vector2(8, height - 12), string.Empty, ModernMenuStyle.MutedText, 0.5f);
            promptLabel.Size = new Vector2(width - 16, 10);

            built = true;
            Rebuild();
        }

        public override void OnPush()
        {
            base.OnPush();
            BestiaryStore.EnsureLoaded();
            if (built)
                Rebuild();
        }

        public override void Update()
        {
            base.Update();
            if (!built)
                return;

            if (AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity)
            {
                if (InputManager.Instance != null && InputManager.Instance.GetBackButtonUp())
                {
                    ModernMenuStyle.ConsumeBAndBack();
                    CloseWindow();
                }
                return;
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxLB))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxLB);
                CycleFilter(-1);
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxRB);
                CycleFilter(1);
            }

            int dy = 0;
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp)) dy = -1;
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown)) dy = 1;
            if (dy != 0 && visible.Count > 0)
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp);
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown);
                int next = Mathf.Clamp(focusIndex + dy, 0, visible.Count - 1);
                if (next != focusIndex)
                {
                    focusIndex = next;
                    EnsureFocusVisible();
                    RefreshListFocus();
                    RefreshDetail();
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                }
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                || (InputManager.Instance != null && InputManager.Instance.GetBackButtonDown()))
            {
                ModernMenuStyle.ConsumeBAndBack();
                CloseWindow();
            }
        }

        void CycleFilter(int delta)
        {
            int next = ((int)filter + delta) % TabCount;
            if (next < 0) next += TabCount;
            filter = (FilterTab)next;
            focusIndex = 0;
            listOffset = 0;
            Rebuild();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        void Rebuild()
        {
            visible.Clear();
            List<MobileTypes> all = BestiaryStore.GetVisibleCreatures();
            for (int i = 0; i < all.Count; i++)
            {
                BestiaryStore.CreatureState state = BestiaryStore.GetState(all[i]);
                if (filter == FilterTab.Unstudied && state != BestiaryStore.CreatureState.Encountered)
                    continue;
                if (filter == FilterTab.Studied && state != BestiaryStore.CreatureState.Studied)
                    continue;
                visible.Add(all[i]);
            }

            if (focusIndex >= visible.Count)
                focusIndex = Mathf.Max(0, visible.Count - 1);
            EnsureFocusVisible();

            progressLabel.Text = string.Format("Studied: {0} / {1} Encountered",
                BestiaryStore.CountStudied(), BestiaryStore.CountEncounteredOrStudied());

            filterLabel.Text = FilterCaption();
            promptLabel.Text = ModernMenuStyle.GamepadPrompt(
                "LB/RB Filter · D-Pad Browse · B Close",
                "Tap filter · Tap row · Back Close");

            RebuildListRows();
            RefreshDetail();
        }

        string FilterCaption()
        {
            switch (filter)
            {
                case FilterTab.Unstudied: return "Filter: Unstudied";
                case FilterTab.Studied: return "Filter: Studied";
                default: return "Filter: All";
            }
        }

        void EnsureFocusVisible()
        {
            if (visible.Count == 0)
            {
                listOffset = 0;
                return;
            }
            if (focusIndex < listOffset)
                listOffset = focusIndex;
            if (focusIndex >= listOffset + MaxVisibleRows)
                listOffset = focusIndex - MaxVisibleRows + 1;
            listOffset = Mathf.Clamp(listOffset, 0, Mathf.Max(0, visible.Count - MaxVisibleRows));
        }

        void RebuildListRows()
        {
            for (int i = 0; i < rowButtons.Count; i++)
                listPanel.Components.Remove(rowButtons[i]);
            rowButtons.Clear();

            float listW = listPanel.Size.x;
            int end = Mathf.Min(visible.Count, listOffset + MaxVisibleRows);
            for (int i = listOffset; i < end; i++)
            {
                MobileTypes type = visible[i];
                int captured = i;
                float y = 4f + (i - listOffset) * (RowHeight + RowGap);
                BestiaryStore.CreatureState state = BestiaryStore.GetState(type);
                string name = BestiaryData.Truncate(BestiaryData.GetDisplayName(type), 14);
                string pill = state == BestiaryStore.CreatureState.Studied ? "STUDIED" : "UNSTUDIED";
                string label = name + "  " + pill;

                Button btn = ModernMenuStyle.MakeButton(
                    listPanel,
                    new Rect(3, y, listW - 6, RowHeight),
                    label,
                    RowBg);
                btn.Label.TextScale = 0.52f;
                btn.Label.TextColor = state == BestiaryStore.CreatureState.Studied
                    ? new Color(0.7f, 0.9f, 0.72f, 1f)
                    : new Color(0.95f, 0.82f, 0.45f, 1f);
                btn.OnMouseClick += (s, p) =>
                {
                    focusIndex = captured;
                    RefreshListFocus();
                    RefreshDetail();
                };
                rowButtons.Add(btn);
            }

            RefreshListFocus();
        }

        void RefreshListFocus()
        {
            for (int i = 0; i < rowButtons.Count; i++)
            {
                int absolute = listOffset + i;
                bool focused = absolute == focusIndex;
                rowButtons[i].BackgroundColor = focused ? RowFocus : RowBg;
            }
        }

        void RefreshDetail()
        {
            if (visible.Count == 0)
            {
                detailNameLabel.Text = "No entries yet";
                detailKillsLabel.Text = string.Empty;
                detailTierLabel.Text = string.Empty;
                detailResistsLabel.Text = string.Empty;
                detailNotesLabel.Text = string.Empty;
                detailBodyLabel.Text = "Engage foes in the field. Unstudied creatures appear here after combat — research them with a town scholar, or defeat three of a kind.";
                detailBodyLabel.Enabled = true;
                detailTierLabel.Enabled = false;
                detailResistsLabel.Enabled = false;
                detailNotesLabel.Enabled = false;
                return;
            }

            MobileTypes type = visible[focusIndex];
            BestiaryStore.CreatureState state = BestiaryStore.GetState(type);
            detailNameLabel.Text = BestiaryData.Truncate(BestiaryData.GetDisplayName(type), 28);
            detailKillsLabel.Text = string.Format("Kills: {0}", BestiaryStore.GetKills(type));

            if (state != BestiaryStore.CreatureState.Studied)
            {
                detailBodyLabel.Enabled = true;
                detailTierLabel.Enabled = false;
                detailResistsLabel.Enabled = false;
                detailNotesLabel.Enabled = false;
                detailTierLabel.Text = string.Empty;
                detailResistsLabel.Text = string.Empty;
                detailNotesLabel.Text = string.Empty;
                detailBodyLabel.Text =
                    "Encountered in the field. Visit a Mages Guild, Temple, or Bookshop scholar to research its weaknesses—or defeat 3 in combat.";
                return;
            }

            detailBodyLabel.Enabled = false;
            detailBodyLabel.Text = string.Empty;
            detailTierLabel.Enabled = true;
            detailResistsLabel.Enabled = true;
            detailNotesLabel.Enabled = true;

            detailTierLabel.Text = "Weapon: " + BestiaryData.GetWeaponTierLabel(type);

            List<string> chips = new List<string>();
            chips.AddRange(BestiaryData.GetImmunityLabels(type));
            chips.AddRange(BestiaryData.GetResistanceLabels(type));
            detailResistsLabel.Text = chips.Count > 0
                ? BestiaryData.Truncate(string.Join(" · ", chips.ToArray()), 90)
                : "No special immunities recorded.";

            detailNotesLabel.Text = BestiaryData.BuildTacticalNotes(type);
        }
    }
}
