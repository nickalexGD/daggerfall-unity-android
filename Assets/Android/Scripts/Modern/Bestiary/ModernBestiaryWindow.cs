// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Witcher-style Bestiary browser — charcoal/gold, Z Fold 8 friendly, zero overlap.
    /// Portrait sprites, immunity-focused list, and touch/gamepad search.
    /// </summary>
    public class ModernBestiaryWindow : DaggerfallPopupWindow
    {
        enum FilterTab { All = 0, Unstudied = 1, Studied = 2 }

        const int TabCount = 3;
        const float RowHeight = 16f;
        const float RowGap = 3f;
        const int MaxVisibleRows = 4;
        const float PortraitFrameSize = 72f;
        const float PortraitPad = 1f;
        const float IntelBlockH = 28f;
        const float CardBottomPad = 3f;
        const float PromptH = 11f;

        static readonly Color CardBg = new Color(16f / 255f, 18f / 255f, 24f / 255f, 0.95f);
        static readonly Color Gold = new Color(0xC9 / 255f, 0xA4 / 255f, 0x5C / 255f, 1f);
        static readonly Color DetailBg = new Color(0.07f, 0.08f, 0.11f, 0.92f);
        static readonly Color RowBg = new Color(0.1f, 0.11f, 0.15f, 0.95f);
        static readonly Color RowFocus = new Color(0.85f, 0.65f, 0.15f, 0.28f);
        static readonly Color ChipIdle = new Color(0.12f, 0.13f, 0.17f, 0.95f);
        static readonly Color ChipActive = new Color(0.32f, 0.26f, 0.12f, 0.95f);
        static readonly Color SearchBg = new Color(0.05f, 0.06f, 0.09f, 0.96f);
        static readonly Color PortraitRecess = new Color(0.04f, 0.045f, 0.06f, 0.98f);
        static readonly Color AmberText = new Color(0.95f, 0.82f, 0.45f, 1f);
        static readonly Color SageText = new Color(0.7f, 0.9f, 0.72f, 1f);
        static readonly Color ImmunePillColor = new Color(0.95f, 0.55f, 0.35f, 1f);
        static readonly Color ResistPillColor = new Color(0.55f, 0.75f, 0.95f, 1f);
        static readonly Color WeakPillColor = new Color(0.55f, 0.88f, 0.55f, 1f);

        Panel card;
        Panel headerPanel;
        TextLabel titleLabel;
        TextLabel subtitleLabel;
        TextLabel progressLabel;
        TextLabel promptLabel;
        TextLabel immunityPillLabel;

        Panel leftColumn;
        readonly Button[] filterChips = new Button[TabCount];
        TextBox searchBox;
        Button clearSearchBtn;
        Button closeBtn;
        Button scrollUpBtn;
        Button scrollDownBtn;
        TextLabel rangeLabel;
        Panel listHost;
        readonly List<Button> rowButtons = new List<Button>();

        Panel detailPanel;
        Panel portraitFrame;
        Panel portraitImage;
        TextLabel detailNameLabel;
        TextLabel detailBadgeLabel;
        TextLabel detailTallyLabel;
        TextLabel detailBodyLabel;
        TextLabel detailTierLabel;
        TextLabel detailImmuneLine;
        TextLabel detailResistLine;
        TextLabel detailWeakLine;
        TextLabel detailResistsLabel;
        TextLabel detailNotesLabel;
        TextLabel combatIntelHeader;
        TextLabel combatIntelLine1;
        TextLabel combatIntelLine2;
        TextLabel combatIntelLine3;

        readonly List<MobileTypes> visible = new List<MobileTypes>();

        FilterTab filter = FilterTab.All;
        int focusIndex;
        int listOffset;
        bool built;
        bool searchFocused;
        string lastSearchText = string.Empty;

        public ModernBestiaryWindow(IUserInterfaceManager uiManager)
            : base(uiManager)
        {
            AllowCancel = false;
        }

        protected override void Setup()
        {
            ParentPanel.BackgroundColor = new Color(0f, 0f, 0f, 0.55f);

            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            float width = unfolded ? 314f : 304f;
            float height = unfolded ? 184f : 176f;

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

            headerPanel = new Panel
            {
                Position = new Vector2(4, 3),
                Size = new Vector2(width - 8, 22),
                BackgroundColor = new Color(0.08f, 0.09f, 0.13f, 0.98f),
            };
            headerPanel.Outline.Enabled = true;
            headerPanel.Outline.Color = new Color(Gold.r, Gold.g, Gold.b, 0.55f);
            card.Components.Add(headerPanel);

            titleLabel = ModernMenuStyle.Label(headerPanel, new Vector2(6, 2), "Bestiary", ModernMenuStyle.GoldSoft, 0.95f);
            titleLabel.Size = new Vector2(72, 11);
            progressLabel = ModernMenuStyle.Label(headerPanel, new Vector2(80, 3), string.Empty, ModernMenuStyle.MutedText, 0.72f);
            progressLabel.Size = new Vector2(width - 152, 11);
            subtitleLabel = ModernMenuStyle.Label(headerPanel, new Vector2(6, 12),
                "Field Guide - Book Knowledge from scholars; mastery earned in combat.",
                ModernMenuStyle.MutedText, 0.52f);
            subtitleLabel.Size = new Vector2(width - 70, 9);
            subtitleLabel.WrapText = true;
            subtitleLabel.WrapWords = true;

            closeBtn = ModernMenuStyle.MakeButton(
                headerPanel,
                new Rect(width - 62, 4, 46, 13),
                "Close",
                new Color(0.22f, 0.1f, 0.1f, 0.95f));
            closeBtn.Label.TextScale = 0.62f;
            closeBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                if (searchFocused)
                    ExitSearchFocus(clearText: false);
                CloseWindow();
            };

            float contentTop = 26f;
            float contentBottom = height - PromptH - CardBottomPad;
            float contentH = contentBottom - contentTop;
            float leftW = Mathf.Floor(width * 0.40f) - 6f;
            float rightW = width - leftW - 20f;

            leftColumn = new Panel
            {
                Position = new Vector2(8, contentTop),
                Size = new Vector2(leftW, contentH),
                BackgroundColor = DetailBg,
            };
            leftColumn.Outline.Enabled = true;
            leftColumn.Outline.Color = new Color(Gold.r, Gold.g, Gold.b, 0.45f);
            card.Components.Add(leftColumn);

            BuildFilterChips(leftW);
            BuildSearchBar(leftW);

            float listTop = 36f;
            float scrollRowH = 11f;
            listHost = new Panel
            {
                Position = new Vector2(0, listTop),
                Size = new Vector2(leftW, Mathf.Max(40f, contentH - listTop - scrollRowH)),
                BackgroundColor = Color.clear,
            };
            leftColumn.Components.Add(listHost);

            rangeLabel = ModernMenuStyle.Label(leftColumn, new Vector2(4, contentH - 10), string.Empty, ModernMenuStyle.MutedText, 0.52f);
            rangeLabel.Size = new Vector2(leftW - 36, 10);

            scrollUpBtn = ModernMenuStyle.MakeButton(
                leftColumn,
                new Rect(leftW - 30, contentH - 11, 13, 10),
                "^",
                new Color(0.12f, 0.14f, 0.18f, 0.95f));
            scrollUpBtn.Label.TextScale = 0.55f;
            scrollUpBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                ScrollList(-1);
            };

            scrollDownBtn = ModernMenuStyle.MakeButton(
                leftColumn,
                new Rect(leftW - 15, contentH - 11, 13, 10),
                "v",
                new Color(0.12f, 0.14f, 0.18f, 0.95f));
            scrollDownBtn.Label.TextScale = 0.55f;
            scrollDownBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                ScrollList(1);
            };

            detailPanel = new Panel
            {
                Position = new Vector2(12 + leftW, contentTop),
                Size = new Vector2(rightW, contentH),
                BackgroundColor = DetailBg,
            };
            detailPanel.Outline.Enabled = true;
            detailPanel.Outline.Color = new Color(Gold.r, Gold.g, Gold.b, 0.45f);
            card.Components.Add(detailPanel);

            BuildDetailHeader(rightW, contentH);

            promptLabel = ModernMenuStyle.Label(card, new Vector2(8, contentBottom + 1f), string.Empty, ModernMenuStyle.MutedText, 0.5f);
            promptLabel.Size = new Vector2(width - 16, PromptH);

            built = true;
            Rebuild();
        }

        void BuildFilterChips(float leftW)
        {
            string[] labels = { "All", "Unstud.", "Studied" };
            float gap = 3f;
            float chipW = (leftW - 8f - gap * 2f) / 3f;
            for (int i = 0; i < TabCount; i++)
            {
                int captured = i;
                float x = 4f + i * (chipW + gap);
                Button chip = ModernMenuStyle.MakeButton(
                    leftColumn,
                    new Rect(x, 3, chipW, 12),
                    labels[i],
                    ChipIdle);
                chip.Label.TextScale = 0.7f;
                chip.OnMouseClick += (s, p) =>
                {
                    filter = (FilterTab)captured;
                    focusIndex = 0;
                    listOffset = 0;
                    Rebuild();
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                };
                filterChips[i] = chip;
            }
        }

        void BuildSearchBar(float leftW)
        {
            Panel searchHost = new Panel
            {
                Position = new Vector2(4, 18),
                Size = new Vector2(leftW - 8, 16),
                BackgroundColor = SearchBg,
            };
            searchHost.Outline.Enabled = true;
            searchHost.Outline.Color = new Color(Gold.r, Gold.g, Gold.b, 0.35f);
            leftColumn.Components.Add(searchHost);

            searchBox = new TextBox
            {
                Position = new Vector2(3, 2),
                Size = new Vector2(leftW - 30, 12),
                BackgroundColor = Color.clear,
                MaxCharacters = 24,
                DefaultText = "Search...",
                DefaultTextColor = new Color(0.55f, 0.58f, 0.62f, 0.85f),
                UseFocus = true,
            };
            searchBox.FixedSize = true;
            searchHost.Components.Add(searchBox);
            // Tap opens Android keyboard via TouchscreenKeyboardManager registration in TextBox ctor.
            searchBox.OnMouseClick += (s, p) => EnterSearchFocus();

            clearSearchBtn = ModernMenuStyle.MakeButton(
                searchHost,
                new Rect(leftW - 26, 1, 14, 14),
                "X",
                new Color(0.2f, 0.12f, 0.1f, 0.95f));
            clearSearchBtn.Label.TextScale = 0.7f;
            clearSearchBtn.Label.TextColor = AmberText;
            clearSearchBtn.OnMouseClick += (s, p) => ClearSearch();
            clearSearchBtn.Enabled = false;
        }

        void BuildDetailHeader(float rightW, float contentH)
        {
            float nameWidth = rightW - PortraitFrameSize - 14f;

            detailNameLabel = ModernMenuStyle.Label(detailPanel, new Vector2(6, 3), string.Empty, ModernMenuStyle.GoldSoft, 0.78f);
            detailNameLabel.Size = new Vector2(nameWidth, 11);

            immunityPillLabel = ModernMenuStyle.Label(detailPanel, new Vector2(6, 14), string.Empty, AmberText, 0.54f);
            immunityPillLabel.Size = new Vector2(nameWidth, 9);

            detailBadgeLabel = ModernMenuStyle.Label(detailPanel, new Vector2(6, 23), string.Empty, AmberText, 0.52f);
            detailBadgeLabel.Size = new Vector2(nameWidth, 8);

            detailTallyLabel = ModernMenuStyle.Label(detailPanel, new Vector2(6, 31), string.Empty, ModernMenuStyle.MutedText, 0.5f);
            detailTallyLabel.Size = new Vector2(nameWidth, 8);
            detailTallyLabel.WrapText = true;
            detailTallyLabel.WrapWords = true;
            detailTallyLabel.MaxWidth = (int)nameWidth;

            // Portrait fills its gold frame: larger recess, 1px pad, ScaleToFit (never stretched).
            portraitFrame = new Panel
            {
                Position = new Vector2(rightW - PortraitFrameSize - 4f, 3f),
                Size = new Vector2(PortraitFrameSize, PortraitFrameSize),
                BackgroundColor = PortraitRecess,
            };
            portraitFrame.Outline.Enabled = true;
            portraitFrame.Outline.Color = Gold;
            detailPanel.Components.Add(portraitFrame);

            portraitImage = new Panel
            {
                Position = new Vector2(PortraitPad, PortraitPad),
                Size = new Vector2(PortraitFrameSize - PortraitPad * 2f, PortraitFrameSize - PortraitPad * 2f),
                BackgroundColor = Color.clear,
                BackgroundTextureLayout = BackgroundLayout.ScaleToFit,
            };
            portraitFrame.Components.Add(portraitImage);

            // Weapon sits left of the portrait so the block below can stay short.
            detailTierLabel = ModernMenuStyle.Label(detailPanel, new Vector2(6, 40), string.Empty, ModernMenuStyle.GoldSoft, 0.54f);
            detailTierLabel.Size = new Vector2(nameWidth, 9);

            // Reserve Combat Intel at the bottom of the card; never push it past contentH.
            float intelTop = contentH - IntelBlockH - 2f;
            if (intelTop < 0f)
                intelTop = 0f;

            float bodyTop = PortraitFrameSize + 5f;
            float midBudget = Mathf.Max(0f, intelTop - bodyTop - 2f);
            float pillH = 8f;
            float notesY = bodyTop + pillH * 3f;
            float notesH = Mathf.Max(0f, intelTop - notesY - 2f);

            detailImmuneLine = ModernMenuStyle.Label(detailPanel, new Vector2(6, bodyTop), string.Empty, ImmunePillColor, 0.52f);
            detailImmuneLine.Size = new Vector2(rightW - 12, pillH);

            detailResistLine = ModernMenuStyle.Label(detailPanel, new Vector2(6, bodyTop + pillH), string.Empty, ResistPillColor, 0.52f);
            detailResistLine.Size = new Vector2(rightW - 12, pillH);

            detailWeakLine = ModernMenuStyle.Label(detailPanel, new Vector2(6, bodyTop + pillH * 2f), string.Empty, WeakPillColor, 0.52f);
            detailWeakLine.Size = new Vector2(rightW - 12, pillH);

            // Legacy combined chip line kept disabled - replaced by colored Imm/Resist/Weak pills.
            detailResistsLabel = ModernMenuStyle.Label(detailPanel, new Vector2(6, bodyTop), string.Empty, ModernMenuStyle.BodyText, 0.52f);
            detailResistsLabel.Size = new Vector2(rightW - 12, 10);
            detailResistsLabel.Enabled = false;

            detailNotesLabel = ModernMenuStyle.Label(detailPanel, new Vector2(6, notesY), string.Empty, ModernMenuStyle.BodyText, 0.5f);
            detailNotesLabel.Size = new Vector2(rightW - 12, Mathf.Max(1f, notesH));
            detailNotesLabel.WrapText = notesH >= 8f;
            detailNotesLabel.WrapWords = notesH >= 8f;
            detailNotesLabel.MaxWidth = (int)(rightW - 12);
            detailNotesLabel.Enabled = notesH >= 8f;

            detailBodyLabel = ModernMenuStyle.Label(detailPanel, new Vector2(6, bodyTop), string.Empty, ModernMenuStyle.BodyText, 0.54f);
            detailBodyLabel.Size = new Vector2(rightW - 12, Mathf.Max(8f, midBudget));
            detailBodyLabel.WrapText = true;
            detailBodyLabel.WrapWords = true;
            detailBodyLabel.MaxWidth = (int)(rightW - 12);

            combatIntelHeader = ModernMenuStyle.Label(detailPanel, new Vector2(6, intelTop), "Combat Intel", ModernMenuStyle.GoldSoft, 0.58f);
            combatIntelHeader.Size = new Vector2(rightW - 12, 7);

            combatIntelLine1 = ModernMenuStyle.Label(detailPanel, new Vector2(6, intelTop + 7), string.Empty, ModernMenuStyle.BodyText, 0.5f);
            combatIntelLine1.Size = new Vector2(rightW - 12, 7);

            combatIntelLine2 = ModernMenuStyle.Label(detailPanel, new Vector2(6, intelTop + 14), string.Empty, ModernMenuStyle.BodyText, 0.5f);
            combatIntelLine2.Size = new Vector2(rightW - 12, 7);

            combatIntelLine3 = ModernMenuStyle.Label(detailPanel, new Vector2(6, intelTop + 21), string.Empty, ModernMenuStyle.MutedText, 0.46f);
            combatIntelLine3.Size = new Vector2(rightW - 12, 7);
            combatIntelLine3.WrapText = false;
            combatIntelLine3.MaxWidth = (int)(rightW - 12);
        }

        public override void OnPush()
        {
            base.OnPush();
            BestiaryStore.EnsureLoaded();
            searchFocused = false;
            if (built)
                Rebuild();
        }

        public override void OnPop()
        {
            ExitSearchFocus(clearText: false);
            base.OnPop();
        }

        public override void Update()
        {
            base.Update();
            if (!built)
                return;

            // Live search filter without per-frame list rebuild spam.
            string currentSearch = searchBox != null ? (searchBox.Text ?? string.Empty) : string.Empty;
            if (currentSearch != lastSearchText)
            {
                lastSearchText = currentSearch;
                focusIndex = 0;
                listOffset = 0;
                RebuildListOnly();
            }

            if (clearSearchBtn != null)
                clearSearchBtn.Enabled = !string.IsNullOrEmpty(currentSearch);

            // Keep searchFocused in sync with TextBox focus (touch may set it).
            if (searchBox != null && searchBox.HasFocus())
                searchFocused = true;

            RefreshPrompt();

            bool touch = AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity;
            bool backDown = AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                || (InputManager.Instance != null && InputManager.Instance.GetBackButtonDown());
            bool backUp = touch && InputManager.Instance != null && InputManager.Instance.GetBackButtonUp();
            if (backDown || backUp)
            {
                ModernMenuStyle.ConsumeBAndBack();
                if (searchFocused)
                    ExitSearchFocus(clearText: false);
                else
                    CloseWindow();
                return;
            }

            if (touch)
                return;

            // Y focuses Search and opens the keyboard.
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY))
            {
                ModernMenuStyle.ConsumeY();
                EnterSearchFocus();
                return;
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxLB))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxLB);
                if (!searchFocused)
                    CycleFilter(-1);
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxRB);
                if (!searchFocused)
                    CycleFilter(1);
            }

            // D-Pad only navigates the list when search is not focused.
            // D-Pad Up from the top of the list focuses Search and opens the keyboard.
            if (!searchFocused)
            {
                int dy = 0;
                if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp)) dy = -1;
                else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown)) dy = 1;
                if (dy != 0)
                {
                    AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp);
                    AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown);
                    if (dy < 0 && (visible.Count == 0 || (focusIndex <= 0 && listOffset <= 0)))
                    {
                        EnterSearchFocus();
                    }
                    else if (visible.Count > 0)
                    {
                        int next = Mathf.Clamp(focusIndex + dy, 0, visible.Count - 1);
                        if (next != focusIndex)
                        {
                            int previousOffset = listOffset;
                            focusIndex = next;
                            EnsureFocusVisible();
                            if (listOffset != previousOffset)
                                RebuildListRows();
                            else
                                RefreshListFocus();
                            RefreshDetail();
                            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                        }
                    }
                }
            }
        }

        void EnterSearchFocus()
        {
            searchFocused = true;
            if (searchBox != null)
            {
                searchBox.SetFocus();
#if UNITY_ANDROID
                if (TouchscreenKeyboardManager.Instance != null)
                    TouchscreenKeyboardManager.Instance.ToggleKeyboardOn(searchBox);
#endif
            }
            RefreshPrompt();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        void ExitSearchFocus(bool clearText)
        {
            searchFocused = false;
            if (clearText)
                ClearSearchText();
#if UNITY_ANDROID
            if (TouchscreenKeyboardManager.Instance != null)
                TouchscreenKeyboardManager.Instance.ToggleKeyboardOff();
#endif
            SetFocus(null);
            RefreshPrompt();
        }

        void ClearSearch()
        {
            ClearSearchText();
            focusIndex = 0;
            listOffset = 0;
            RebuildListOnly();
            RefreshPrompt();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        void ClearSearchText()
        {
            if (searchBox != null)
                searchBox.Text = string.Empty;
            lastSearchText = string.Empty;
            if (clearSearchBtn != null)
                clearSearchBtn.Enabled = false;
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
            RebuildListOnly();
            RefreshFilterChips();
            progressLabel.Text = string.Format("Studied: {0} / {1} Encountered",
                BestiaryStore.CountStudied(), BestiaryStore.CountEncounteredOrStudied());
            RefreshPrompt();
            RefreshDetail();
        }

        void RebuildListOnly()
        {
            visible.Clear();
            string query = searchBox != null ? (searchBox.Text ?? string.Empty) : string.Empty;
            List<MobileTypes> all = BestiaryStore.GetVisibleCreatures();
            for (int i = 0; i < all.Count; i++)
            {
                BestiaryStore.CreatureState state = BestiaryStore.GetState(all[i]);
                if (filter == FilterTab.Unstudied && state != BestiaryStore.CreatureState.Encountered)
                    continue;
                if (filter == FilterTab.Studied && state != BestiaryStore.CreatureState.Studied)
                    continue;
                if (!BestiaryEnemyData.MatchesSearch(all[i], query))
                    continue;
                visible.Add(all[i]);
            }

            if (focusIndex >= visible.Count)
                focusIndex = Mathf.Max(0, visible.Count - 1);
            EnsureFocusVisible();
            RebuildListRows();
            RefreshDetail();
            RefreshPrompt();
        }

        void ScrollList(int delta)
        {
            if (visible.Count <= MaxVisibleRows)
                return;
            int maxOffset = Mathf.Max(0, visible.Count - MaxVisibleRows);
            int next = Mathf.Clamp(listOffset + delta, 0, maxOffset);
            if (next == listOffset)
                return;
            listOffset = next;
            if (focusIndex < listOffset)
                focusIndex = listOffset;
            if (focusIndex >= listOffset + MaxVisibleRows)
                focusIndex = listOffset + MaxVisibleRows - 1;
            RebuildListRows();
            RefreshDetail();
        }

        void RefreshPrompt()
        {
            if (searchFocused)
            {
                promptLabel.Text = ModernMenuStyle.GamepadPrompt(
                    "Typing...  Y Search  B Exit Search",
                    "Type to filter  X Clear  Close");
            }
            else
            {
                promptLabel.Text = ModernMenuStyle.GamepadPrompt(
                    "LB/RB Filter  D-Pad Browse  Up/Y Search  B Close",
                    "Tap chips / search / row   Scroll   Close");
            }
        }

        void RefreshFilterChips()
        {
            for (int i = 0; i < TabCount; i++)
            {
                if (filterChips[i] == null)
                    continue;
                bool active = (int)filter == i;
                filterChips[i].BackgroundColor = active ? ChipActive : ChipIdle;
                filterChips[i].Label.TextColor = active ? ModernMenuStyle.GoldSoft : ModernMenuStyle.MutedText;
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
                listHost.Components.Remove(rowButtons[i]);
            rowButtons.Clear();

            float listW = listHost.Size.x;
            int end = Mathf.Min(visible.Count, listOffset + MaxVisibleRows);
            for (int i = listOffset; i < end; i++)
            {
                MobileTypes type = visible[i];
                int captured = i;
                float y = 2f + (i - listOffset) * (RowHeight + RowGap);
                BestiaryStore.CreatureState state = BestiaryStore.GetState(type);
                BestiaryStore.CombatIntelTier rowTier = BestiaryStore.GetCombatIntelTier(type);
                string name = BestiaryData.Truncate(BestiaryData.GetDisplayName(type), 11);
                string badge;
                if (rowTier >= BestiaryStore.CombatIntelTier.Tier4)
                    badge = "Master";
                else if (rowTier >= BestiaryStore.CombatIntelTier.Tier3)
                    badge = "Field";
                else if (BestiaryStore.HasBookKnowledge(type))
                    badge = "Book";
                else
                    badge = "New";
                string label = name + " [" + badge + "]";

                Button btn = ModernMenuStyle.MakeButton(
                    listHost,
                    new Rect(3, y, listW - 6, RowHeight),
                    label,
                    RowBg);
                btn.Label.TextScale = 0.72f;
                btn.Label.TextColor = (state == BestiaryStore.CreatureState.Studied
                    || rowTier >= BestiaryStore.CombatIntelTier.Tier3)
                    ? SageText
                    : AmberText;
                btn.OnMouseClick += (s, p) =>
                {
                    if (searchFocused)
                        ExitSearchFocus(clearText: false);
                    focusIndex = captured;
                    RefreshListFocus();
                    RefreshDetail();
                };
                rowButtons.Add(btn);
            }

            RefreshListFocus();
            RefreshScrollChrome();
        }

        void RefreshScrollChrome()
        {
            bool canScroll = visible.Count > MaxVisibleRows;
            bool canUp = canScroll && listOffset > 0;
            bool canDown = canScroll && listOffset + MaxVisibleRows < visible.Count;
            SetScrollButtonState(scrollUpBtn, canUp, canScroll);
            SetScrollButtonState(scrollDownBtn, canDown, canScroll);
            if (rangeLabel != null)
            {
                if (visible.Count == 0)
                    rangeLabel.Text = "Empty";
                else if (canScroll)
                {
                    int start = listOffset + 1;
                    int end = Mathf.Min(visible.Count, listOffset + MaxVisibleRows);
                    rangeLabel.Text = string.Format("{0}-{1} of {2}", start, end, visible.Count);
                }
                else
                    rangeLabel.Text = string.Format("{0}", visible.Count);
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

        void RefreshListFocus()
        {
            for (int i = 0; i < rowButtons.Count; i++)
            {
                int absolute = listOffset + i;
                rowButtons[i].BackgroundColor = absolute == focusIndex ? RowFocus : RowBg;
            }
        }

        void RefreshDetail()
        {
            if (visible.Count == 0)
            {
                detailNameLabel.Text = "No matching foes";
                if (immunityPillLabel != null)
                    immunityPillLabel.Text = string.Empty;
                detailBadgeLabel.Text = string.Empty;
                detailTallyLabel.Text = string.Empty;
                detailTierLabel.Text = string.Empty;
                detailResistsLabel.Text = string.Empty;
                detailNotesLabel.Text = string.Empty;
                detailBodyLabel.Enabled = true;
                detailTierLabel.Enabled = false;
                detailResistsLabel.Enabled = false;
                detailNotesLabel.Enabled = false;
                detailBodyLabel.Text =
                    "Creatures you encounter in the field appear here. Buy Book Knowledge from a scholar, then earn full weaknesses and combat profile through repeated fights.";
                ClearTolerancePills();
                SetCombatIntel(string.Empty, string.Empty, string.Empty, false);
                SetPortrait(null);
                return;
            }

            MobileTypes type = visible[focusIndex];
            BestiaryStore.CombatIntelTier intelTier = BestiaryStore.GetCombatIntelTier(type);
            bool mastered = intelTier >= BestiaryStore.CombatIntelTier.Tier4;
            bool fieldStudied = intelTier >= BestiaryStore.CombatIntelTier.Tier3;
            bool bookKnowledge = BestiaryStore.HasBookKnowledge(type);

            float nameWidth = detailPanel.Size.x - PortraitFrameSize - 14f;
            // Fixed-width title left of portrait - truncate so names never touch the frame.
            int maxChars = Mathf.Max(8, Mathf.FloorToInt(nameWidth / 4.2f));
            string title = BestiaryData.Truncate(BestiaryData.GetDisplayName(type), mastered ? maxChars - 4 : maxChars);
            if (mastered)
                title = BestiaryData.Truncate(title, maxChars - 10) + "  MASTERED";
            detailNameLabel.Text = title;
            detailNameLabel.TextColor = ModernMenuStyle.GoldSoft;

            if (immunityPillLabel != null)
            {
                // Exact immunity pill only once field combat reaches Tier 3+.
                // Book Knowledge shows a softer weapon warning on the tiers line instead.
                if (fieldStudied && BestiaryEnemyData.HasTrueImmunity(type))
                {
                    immunityPillLabel.Text = BestiaryData.Truncate(BestiaryData.BuildImmunityPill(type), maxChars);
                    immunityPillLabel.TextColor = ImmunePillColor;
                }
                else if (bookKnowledge)
                {
                    immunityPillLabel.Text = BestiaryData.Truncate(BestiaryData.GetWeaponMaterialWarning(type), maxChars);
                    immunityPillLabel.TextColor = AmberText;
                }
                else
                {
                    immunityPillLabel.Text = string.Empty;
                }
            }

            if (mastered)
            {
                detailBadgeLabel.Text = "MASTERED";
                detailBadgeLabel.TextColor = ModernMenuStyle.GoldSoft;
            }
            else if (fieldStudied)
            {
                detailBadgeLabel.Text = "FIELD STUDIED";
                detailBadgeLabel.TextColor = SageText;
            }
            else if (bookKnowledge)
            {
                detailBadgeLabel.Text = "BOOK KNOWLEDGE";
                detailBadgeLabel.TextColor = SageText;
            }
            else
            {
                detailBadgeLabel.Text = "UNSTUDIED";
                detailBadgeLabel.TextColor = AmberText;
            }

            // Qualitative progress only - never numeric kill counters.
            detailTallyLabel.Text = BestiaryStore.GetFieldNotesLabel(type);

            // Portrait stays visible for Unstudied - you've seen them in the field.
            SetPortrait(BestiaryEnemyData.GetPortrait(type));

            // Progressive Combat Intel (always shown for listed creatures).
            string c1, c2, c3;
            BestiaryData.BuildCombatIntelLines(type, intelTier, out c1, out c2, out c3);
            SetCombatIntel(c1, c2, c3, true);

            int noteCap = detailNotesLabel != null
                ? Mathf.Max(28, Mathf.FloorToInt(detailNotesLabel.Size.x / 3.2f) * 2)
                : 56;

            if (!bookKnowledge && !fieldStudied)
            {
                detailBodyLabel.Enabled = true;
                detailTierLabel.Enabled = false;
                detailResistsLabel.Enabled = false;
                detailNotesLabel.Enabled = false;
                ClearTolerancePills();
                detailTierLabel.Text = string.Empty;
                detailNotesLabel.Text = string.Empty;
                detailBodyLabel.Text = string.Format(
                    "{0}. Book Knowledge locked - ask a Mages Guild, Temple, or Bookshop scholar. {1}.",
                    BestiaryData.GetFamilyLabel(type),
                    BestiaryData.GetCombatMasteryLockedHint());
                return;
            }

            // Book Knowledge: Nature & Habitat, weapon warning, one broad hazard hint.
            detailBodyLabel.Enabled = true;
            detailTierLabel.Enabled = true;
            detailResistsLabel.Enabled = false;
            detailNotesLabel.Enabled = detailNotesLabel.Size.y >= 8f;

            detailTierLabel.Text = BestiaryData.Truncate(BestiaryData.GetWeaponMaterialWarning(type), maxChars);

            string nature = BestiaryData.GetNatureAndHabitatBlurb(type);
            string hazard = BestiaryData.GetBroadHazardHint(type);
            detailBodyLabel.Text = BestiaryData.Truncate(nature + " Hazard: " + hazard + ".", 96);

            if (fieldStudied)
            {
                // Exact weaknesses / resists / immunities - combat Tier 3+ only.
                ApplyTolerancePills(type);
            }
            else
            {
                ClearTolerancePills();
                if (detailImmuneLine != null)
                {
                    detailImmuneLine.Enabled = true;
                    detailImmuneLine.Text = BestiaryData.Truncate(BestiaryData.GetCombatMasteryLockedHint(), 52);
                    detailImmuneLine.TextColor = ModernMenuStyle.MutedText;
                }
            }

            if (mastered)
            {
                // Tier 4: tactical counterplay and loot.
                string loot = BestiaryData.GetLootSoulSummary(type);
                string tactics = BestiaryData.BuildTacticalNotes(type);
                string masteredNotes = tactics;
                if (!string.IsNullOrEmpty(loot))
                    masteredNotes = string.IsNullOrEmpty(tactics) ? loot : (tactics + " " + loot);
                detailNotesLabel.Text = BestiaryData.Truncate(masteredNotes, noteCap);
            }
            else if (fieldStudied)
            {
                detailNotesLabel.Text = BestiaryData.Truncate(
                    "Combat profile unlocked. Master this foe in the field for tactics and loot.",
                    noteCap);
            }
            else
            {
                detailNotesLabel.Text = BestiaryData.Truncate(BestiaryData.GetCombatMasteryLockedHint(), noteCap);
            }
        }

        void ClearTolerancePills()
        {
            if (detailImmuneLine != null)
            {
                detailImmuneLine.Enabled = false;
                detailImmuneLine.Text = string.Empty;
            }
            if (detailResistLine != null)
            {
                detailResistLine.Enabled = false;
                detailResistLine.Text = string.Empty;
            }
            if (detailWeakLine != null)
            {
                detailWeakLine.Enabled = false;
                detailWeakLine.Text = string.Empty;
            }
        }

        void ApplyTolerancePills(MobileTypes type)
        {
            string immune = BestiaryData.FormatNamedList("Immune", BestiaryData.GetImmunityLabels(type));
            WeaponMaterialTypes metal = BestiaryData.GetMinMetal(type);
            if (metal > WeaponMaterialTypes.Iron)
            {
                string req = "Requires " + BestiaryData.FormatWeaponTier(metal);
                immune = string.IsNullOrEmpty(immune) ? req : (req + "  " + immune);
            }

            string resist = BestiaryData.FormatNamedList("Resist", BestiaryData.GetResistanceLabels(type));
            string weak = BestiaryData.FormatNamedList("Weak", BestiaryData.GetWeaknessLabels(type));

            if (detailImmuneLine != null)
            {
                detailImmuneLine.Enabled = !string.IsNullOrEmpty(immune);
                detailImmuneLine.Text = immune;
                detailImmuneLine.TextColor = ImmunePillColor;
            }
            if (detailResistLine != null)
            {
                detailResistLine.Enabled = !string.IsNullOrEmpty(resist);
                detailResistLine.Text = resist;
                detailResistLine.TextColor = ResistPillColor;
            }
            if (detailWeakLine != null)
            {
                detailWeakLine.Enabled = !string.IsNullOrEmpty(weak);
                detailWeakLine.Text = weak;
                detailWeakLine.TextColor = WeakPillColor;
            }
        }

        void SetCombatIntel(string line1, string line2, string line3, bool visibleIntel)
        {
            if (combatIntelHeader != null)
                combatIntelHeader.Enabled = visibleIntel;
            if (combatIntelLine1 != null)
            {
                combatIntelLine1.Enabled = visibleIntel;
                combatIntelLine1.Text = line1 ?? string.Empty;
            }
            if (combatIntelLine2 != null)
            {
                combatIntelLine2.Enabled = visibleIntel;
                combatIntelLine2.Text = line2 ?? string.Empty;
            }
            if (combatIntelLine3 != null)
            {
                string clipped = BestiaryData.Truncate(line3 ?? string.Empty, 42);
                combatIntelLine3.Enabled = visibleIntel && !string.IsNullOrEmpty(clipped);
                combatIntelLine3.Text = clipped;
            }
        }

        void SetPortrait(Texture2D tex)
        {
            if (portraitImage == null)
                return;
            portraitImage.BackgroundTexture = tex;
            portraitFrame.Enabled = true;
        }
    }
}
