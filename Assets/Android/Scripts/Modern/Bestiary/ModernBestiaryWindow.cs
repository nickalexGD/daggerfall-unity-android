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
    /// Right-pane info uses arm's-length fonts with a clipped scroll viewport.
    /// </summary>
    public class ModernBestiaryWindow : DaggerfallPopupWindow
    {
        enum FilterTab { All = 0, Unstudied = 1, Studied = 2 }

        enum DetailScrollKind
        {
            Section,
            Body,
            Line,
            PillImmune,
            PillResist,
            PillWeak,
            Notes,
        }

        struct DetailScrollItem
        {
            public DetailScrollKind Kind;
            public string Text;
            public Color Color;
            public float Scale;
            public float Height;
        }

        const int TabCount = 3;
        const float RowHeight = 14f;
        const float RowGap = 2f;
        const int MaxVisibleRows = 6;
        const float PortraitFrameSize = 64f;
        const float PortraitPad = 3f;
        const float CardBottomPad = 3f;
        const float PromptH = 11f;
        const float DetailPadX = 6f;
        const float DetailSectionGap = 5f;

        // Native-panel V7 refPx (small — NativePanel already scales 320→Fold).
        const float DetailTitleRefPx = 13f;
        const float DetailStatusRefPx = 10f;
        const float DetailFieldNotesRefPx = 9.5f;
        const float DetailSectionRefPx = 11f;
        const float DetailBodyRefPx = 10f;
        const float DetailLineRefPx = 9.5f;

        // Match Chronicle / Contract Board: deep obsidian + antique-gold hairlines.
        static readonly Color CardBg = ModernV7Chrome.BgDeep;
        static readonly Color Gold = ModernV7Chrome.GoldSoft;
        static readonly Color GoldHairline = ModernV7Chrome.GoldDim;
        static readonly Color DetailBg = ModernV7Chrome.BgPanel;
        static readonly Color RowBg = ModernV7Chrome.BgCard;
        static readonly Color RowFocus = ModernV7Chrome.BgCardHover;
        static readonly Color ChipIdle = ModernV7Chrome.BgCard;
        static readonly Color ChipActive = ModernV7Chrome.Hex("221E17");
        static readonly Color SearchBg = ModernV7Chrome.BgInset;
        static readonly Color PortraitRecess = ModernV7Chrome.BgInset;
        static readonly Color AmberText = ModernV7Chrome.TitleGold;
        static readonly Color SageText = ModernV7Chrome.Better;
        static readonly Color ImmunePillColor = ModernV7Chrome.AccentDanger;
        static readonly Color ResistPillColor = ModernV7Chrome.AccentTeal;
        static readonly Color WeakPillColor = ModernV7Chrome.AccentOk;
        static readonly Color ScrollTrackColor = ModernV7Chrome.Hairline;
        static readonly Color ScrollThumbColor = new Color(Gold.r, Gold.g, Gold.b, 0.85f);
        static readonly Color TextIvory = ModernV7Chrome.TextIvory;
        static readonly Color TextBody = ModernV7Chrome.TextBody;
        static readonly Color TextMuted = ModernV7Chrome.TextMuted;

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
        TextLabel searchPlaceholder;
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

        // Clipped scroll viewport for the right-pane body (Chronicle-style).
        Panel detailViewport;
        Panel detailScrollTrack;
        Panel detailScrollThumb;
        Button detailScrollUpBtn;
        Button detailScrollDownBtn;
        TextLabel detailScrollHintLabel;
        readonly List<TextLabel> detailScrollLabels = new List<TextLabel>();
        readonly List<DetailScrollItem> detailScrollItems = new List<DetailScrollItem>();

        float detailScrollY;
        float detailContentHeight;
        float detailViewportTop;
        float detailViewportBottom;
        bool detailCanScroll;
        Vector2 detailDragLast;
        bool detailDragging;
        MobileTypes lastDetailType = MobileTypes.None;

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
            ModernV7Fonts.Ensure();
            ParentPanel.BackgroundColor = ModernV7Chrome.DimBackdrop;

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
            card.Outline.Color = GoldHairline;
            NativePanel.Components.Add(card);

            headerPanel = new Panel
            {
                Position = new Vector2(4, 3),
                Size = new Vector2(width - 8, 22),
                BackgroundColor = ModernV7Chrome.HeaderBar,
            };
            headerPanel.Outline.Enabled = true;
            headerPanel.Outline.Color = ModernV7Chrome.HeaderHairline;
            card.Components.Add(headerPanel);

            titleLabel = ModernMenuStyle.Label(headerPanel, new Vector2(6, 2), "Bestiary", ModernV7Chrome.TitleGold, 0.95f);
            titleLabel.Size = new Vector2(72, 11);
            ApplyTitleFont(titleLabel, 13f);
            progressLabel = ModernMenuStyle.Label(headerPanel, new Vector2(80, 3), string.Empty, TextMuted, 0.72f);
            progressLabel.Size = new Vector2(width - 152, 11);
            // Right-align progress so it never crowds the title on Fold.
            progressLabel.HorizontalAlignment = HorizontalAlignment.None;
            ApplyBodyFont(progressLabel, 9f);
            subtitleLabel = ModernMenuStyle.Label(headerPanel, new Vector2(6, 12),
                "Field Guide - Book Knowledge from scholars; mastery earned in combat.",
                TextMuted, 0.52f);
            subtitleLabel.Size = new Vector2(width - 70, 9);
            subtitleLabel.WrapText = true;
            subtitleLabel.WrapWords = true;
            ApplyBodyFont(subtitleLabel, 8f);

            closeBtn = ModernMenuStyle.MakeButton(
                headerPanel,
                new Rect(width - 62, 4, 46, 13),
                "Close",
                ModernV7Chrome.CloseFill);
            closeBtn.Outline.Color = ModernV7Chrome.CloseBorder;
            ApplyBodyFont(closeBtn.Label, 9f);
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
            // Slightly wider left column so creature names like "Skeletal Warrior" fit without ellipses.
            float leftW = Mathf.Floor(width * 0.44f) - 6f;
            float rightW = width - leftW - 20f;

            leftColumn = new Panel
            {
                Position = new Vector2(8, contentTop),
                Size = new Vector2(leftW, contentH),
                BackgroundColor = DetailBg,
            };
            leftColumn.Outline.Enabled = true;
            leftColumn.Outline.Color = GoldHairline;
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

            // Range count used to float a stray "4" in the bottom-left — keep hidden.
            rangeLabel = ModernMenuStyle.Label(leftColumn, new Vector2(4, contentH - 10), string.Empty, TextMuted, 0.52f);
            rangeLabel.Size = new Vector2(leftW - 36, 10);
            rangeLabel.Enabled = false;

            scrollUpBtn = ModernMenuStyle.MakeButton(
                leftColumn,
                new Rect(leftW - 30, contentH - 11, 13, 10),
                "^",
                ModernV7Chrome.BgCard);
            ApplyBodyFont(scrollUpBtn.Label, 8f);
            scrollUpBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                ScrollList(-1);
            };

            scrollDownBtn = ModernMenuStyle.MakeButton(
                leftColumn,
                new Rect(leftW - 15, contentH - 11, 13, 10),
                "v",
                ModernV7Chrome.BgCard);
            ApplyBodyFont(scrollDownBtn.Label, 8f);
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
            detailPanel.Outline.Color = GoldHairline;
            card.Components.Add(detailPanel);

            BuildDetailPane(rightW, contentH);

            promptLabel = ModernMenuStyle.Label(card, new Vector2(8, contentBottom + 1f), string.Empty, TextBody, 0.62f);
            promptLabel.Size = new Vector2(width - 16, PromptH);
            promptLabel.HorizontalAlignment = HorizontalAlignment.None;
            ApplyBodyFont(promptLabel, 9f);

            built = true;
            Rebuild();
        }

        void BuildFilterChips(float leftW)
        {
            string[] labels = { "All", "Unstudied", "Studied" };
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
                chip.Outline.Color = ModernV7Chrome.Hairline;
                // "Unstudied" is the longest chip — shrink slightly so all three stay centered.
                ApplyBodyFont(chip.Label, labels[i].Length > 7 ? 8f : 9f);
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
            searchHost.Outline.Color = GoldHairline;
            leftColumn.Components.Add(searchHost);

            // TextBox.Draw uses font.DrawText at LocalScale (no TextScale / label scissor).
            // Never put V7 SDF or DefaultText on TextBox — oversized glyphs bleed behind the list.
            // Placeholder is a classic-scaled TextLabel (NativePanel already multiplies LocalScale;
            // V7 Apply(refPx) overshoots here). TextBox stays empty until the player types.
            searchBox = new TextBox
            {
                Position = new Vector2(3, 2),
                Size = new Vector2(leftW - 30, 12),
                BackgroundColor = Color.clear,
                MaxCharacters = 24,
                DefaultText = string.Empty,
                UseFocus = true,
            };
            searchBox.FixedSize = true;
            searchBox.Font = DaggerfallUI.DefaultFont;
            searchHost.Components.Add(searchBox);
            // Tap opens Android keyboard via TouchscreenKeyboardManager registration in TextBox ctor.
            searchBox.OnMouseClick += (s, p) => EnterSearchFocus();

            // Classic TextScale — do NOT ModernV7Fonts.Apply on NativePanel search chrome.
            searchPlaceholder = ModernMenuStyle.Label(
                searchHost,
                new Vector2(4, 2),
                "Search...",
                TextMuted,
                0.55f);
            searchPlaceholder.Size = new Vector2(leftW - 34, 12);
            searchPlaceholder.MaxWidth = Mathf.Max(8, (int)(leftW - 34));
            searchPlaceholder.WrapText = false;
            searchPlaceholder.RestrictedRenderAreaCoordinateType =
                BaseScreenComponent.RestrictedRenderArea_CoordinateType.CustomParent;
            searchPlaceholder.RestrictedRenderAreaCustomParent = searchHost;

            clearSearchBtn = ModernMenuStyle.MakeButton(
                searchHost,
                new Rect(leftW - 26, 1, 14, 14),
                "X",
                ModernV7Chrome.CloseFill);
            clearSearchBtn.Outline.Color = ModernV7Chrome.CloseBorder;
            ApplyBodyFont(clearSearchBtn.Label, 9f);
            clearSearchBtn.Label.TextColor = AmberText;
            clearSearchBtn.OnMouseClick += (s, p) => ClearSearch();
            clearSearchBtn.Enabled = false;
            RefreshSearchPlaceholder();
        }

        void RefreshSearchPlaceholder()
        {
            if (searchPlaceholder == null)
                return;
            bool show = searchBox == null
                || (string.IsNullOrEmpty(searchBox.Text) && !searchBox.HasFocus() && !searchFocused);
            searchPlaceholder.Enabled = show;
        }

        void BuildDetailPane(float rightW, float contentH)
        {
            float nameWidth = rightW - PortraitFrameSize - 14f;

            // Pinned header: title / status / field notes + portrait (never scrolls).
            detailNameLabel = ModernMenuStyle.Label(detailPanel, new Vector2(DetailPadX, 3), string.Empty, ModernV7Chrome.TitleGold, 1f);
            detailNameLabel.Size = new Vector2(nameWidth, 14);
            ApplyTitleFont(detailNameLabel, DetailTitleRefPx);

            immunityPillLabel = ModernMenuStyle.Label(detailPanel, new Vector2(DetailPadX, 17), string.Empty, AmberText, 1f);
            immunityPillLabel.Size = new Vector2(nameWidth, 10);
            ApplyBodyFont(immunityPillLabel, DetailStatusRefPx);

            detailBadgeLabel = ModernMenuStyle.Label(detailPanel, new Vector2(DetailPadX, 28), string.Empty, AmberText, 1f);
            detailBadgeLabel.Size = new Vector2(nameWidth, 10);
            ApplyBodyFont(detailBadgeLabel, DetailStatusRefPx);

            detailTallyLabel = ModernMenuStyle.Label(detailPanel, new Vector2(DetailPadX, 39), string.Empty, TextMuted, 1f);
            detailTallyLabel.Size = new Vector2(nameWidth, 10);
            detailTallyLabel.WrapText = true;
            detailTallyLabel.WrapWords = true;
            detailTallyLabel.MaxWidth = (int)nameWidth;
            ApplyBodyFont(detailTallyLabel, DetailFieldNotesRefPx);

            portraitFrame = new Panel
            {
                Position = new Vector2(rightW - PortraitFrameSize - 4f, 3f),
                Size = new Vector2(PortraitFrameSize, PortraitFrameSize),
                BackgroundColor = PortraitRecess,
            };
            portraitFrame.Outline.Enabled = true;
            portraitFrame.Outline.Color = GoldHairline;
            detailPanel.Components.Add(portraitFrame);

            portraitImage = new Panel
            {
                Position = new Vector2(PortraitPad, PortraitPad),
                Size = new Vector2(PortraitFrameSize - PortraitPad * 2f, PortraitFrameSize - PortraitPad * 2f),
                BackgroundColor = Color.clear,
                BackgroundTextureLayout = BackgroundLayout.ScaleToFit,
            };
            portraitFrame.Components.Add(portraitImage);

            // Scroll viewport sits below the pinned header / portrait.
            // Extra chrome keeps Combat Intel lines from slicing against "v More".
            float headerBottom = Mathf.Max(PortraitFrameSize + 6f, 52f);
            float chromeH = 16f;
            detailViewportTop = headerBottom;
            detailViewportBottom = contentH - chromeH - 2f;
            float viewportH = Mathf.Max(16f, detailViewportBottom - detailViewportTop);

            detailViewport = new Panel
            {
                Position = new Vector2(DetailPadX, detailViewportTop),
                Size = new Vector2(rightW - DetailPadX * 2f - 8f, viewportH),
                BackgroundColor = Color.clear,
            };
            detailPanel.Components.Add(detailViewport);

            // Slim gold scrollbar track + thumb along the right edge of the viewport.
            detailScrollTrack = new Panel
            {
                Position = new Vector2(rightW - 8f, detailViewportTop),
                Size = new Vector2(3f, viewportH),
                BackgroundColor = ScrollTrackColor,
            };
            detailPanel.Components.Add(detailScrollTrack);

            detailScrollThumb = new Panel
            {
                Position = new Vector2(rightW - 8f, detailViewportTop),
                Size = new Vector2(3f, 12f),
                BackgroundColor = ScrollThumbColor,
            };
            detailPanel.Components.Add(detailScrollThumb);

            detailScrollUpBtn = ModernMenuStyle.MakeButton(
                detailPanel,
                new Rect(rightW - 22f, contentH - 11f, 10f, 9f),
                "^",
                ModernV7Chrome.BgCard);
            ApplyBodyFont(detailScrollUpBtn.Label, 7f);
            detailScrollUpBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                ScrollDetail(-18f);
            };

            detailScrollDownBtn = ModernMenuStyle.MakeButton(
                detailPanel,
                new Rect(rightW - 11f, contentH - 11f, 10f, 9f),
                "v",
                ModernV7Chrome.BgCard);
            ApplyBodyFont(detailScrollDownBtn.Label, 7f);
            detailScrollDownBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                ScrollDetail(18f);
            };

            detailScrollHintLabel = ModernMenuStyle.Label(
                detailPanel,
                new Vector2(DetailPadX, contentH - 11f),
                string.Empty,
                TextMuted,
                0.5f);
            detailScrollHintLabel.Size = new Vector2(rightW - 28f, 9f);
            detailScrollHintLabel.Enabled = false;
            ApplyBodyFont(detailScrollHintLabel, 8f);
        }

        static void ApplyTitleFont(TextLabel label, float refPx)
        {
            if (label == null)
                return;
            ModernV7Fonts.Apply(label, ModernV7Fonts.CinzelMedium, refPx);
        }

        static void ApplyBodyFont(TextLabel label, float refPx)
        {
            if (label == null)
                return;
            ModernV7Fonts.Apply(label, ModernV7Fonts.GaramondMedium, refPx);
        }

        static void ApplySectionFont(TextLabel label, float refPx)
        {
            if (label == null)
                return;
            ModernV7Fonts.Apply(label, ModernV7Fonts.GaramondSemiBold, refPx);
        }

        float DetailRefPxFor(DetailScrollKind kind)
        {
            switch (kind)
            {
                case DetailScrollKind.Section:
                    return DetailSectionRefPx;
                case DetailScrollKind.Body:
                case DetailScrollKind.Notes:
                    return DetailBodyRefPx;
                default:
                    return DetailLineRefPx;
            }
        }

        public override void OnPush()
        {
            base.OnPush();
            BestiaryStore.EnsureLoaded();
            searchFocused = false;
            ResetDetailScroll();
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
            RefreshSearchPlaceholder();

            UpdateDetailScrolling();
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
            RefreshSearchPlaceholder();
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
            RefreshSearchPlaceholder();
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
            RefreshSearchPlaceholder();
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
            if (promptLabel == null)
                return;

            if (searchFocused)
            {
                promptLabel.Text = ModernMenuStyle.GamepadPrompt(
                    "[Y] Search    [B] Exit Search",
                    "Type to filter    [X] Clear    Close");
            }
            else
            {
                // Clean centered controller legend (matches Contract Board / Chronicle chrome).
                promptLabel.Text = "[LB/RB] Filter    [D-Pad] Select    [R-Stick] Scroll    [B] Close";
            }

            ApplyBodyFont(promptLabel, 9f);
            promptLabel.RefreshLayout();
            float cardW = card != null ? card.Size.x : promptLabel.Size.x;
            float y = promptLabel.Position.y;
            promptLabel.Position = new Vector2(
                Mathf.Max(4f, (cardW - promptLabel.TextWidth) * 0.5f),
                y);
        }

        void RefreshFilterChips()
        {
            for (int i = 0; i < TabCount; i++)
            {
                if (filterChips[i] == null)
                    continue;
                bool active = (int)filter == i;
                filterChips[i].BackgroundColor = active ? ChipActive : ChipIdle;
                filterChips[i].Label.TextColor = active ? ModernV7Chrome.TitleGold : TextMuted;
                filterChips[i].Outline.Color = active ? GoldHairline : ModernV7Chrome.Hairline;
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

        static string BuildRowBadge(MobileTypes type)
        {
            BestiaryStore.CombatIntelTier rowTier = BestiaryStore.GetCombatIntelTier(type);
            if (rowTier >= BestiaryStore.CombatIntelTier.Tier4)
                return "Master";
            if (rowTier >= BestiaryStore.CombatIntelTier.Tier3)
                return "Field";
            if (BestiaryStore.HasBookKnowledge(type))
                return "Book";
            if (BestiaryStore.IsNew(type))
                return "New";
            return string.Empty;
        }

        /// <summary>
        /// Fit a bestiary list row: full creature name first (no ellipses); append badge when it fits;
        /// gently scale down only if an unusually long name still exceeds the row width.
        /// </summary>
        static void FitBestiaryRowLabel(TextLabel label, string name, string badge, float maxWidth)
        {
            if (label == null)
                return;
            name = name ?? string.Empty;
            badge = badge ?? string.Empty;
            const float baseRefPx = 9.5f;
            const float minRefPx = 7.5f;

            ApplyBodyFont(label, baseRefPx);
            string withBadge = string.IsNullOrEmpty(badge) ? name : (name + " [" + badge + "]");
            label.Text = withBadge;
            label.RefreshLayout();
            if (maxWidth < 4f)
                return;

            if (label.TextWidth <= maxWidth)
                return;

            // Drop badge if the full name alone fits.
            label.Text = name;
            label.RefreshLayout();
            if (label.TextWidth <= maxWidth)
                return;

            float fit = baseRefPx * (maxWidth / Mathf.Max(1f, label.TextWidth));
            ApplyBodyFont(label, Mathf.Clamp(fit, minRefPx, baseRefPx));
            label.RefreshLayout();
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
                string name = BestiaryData.GetDisplayName(type) ?? string.Empty;
                string badge = BuildRowBadge(type);
                // Prefer full name; append a short badge only when it still fits the row.
                string label = name;

                Button btn = ModernMenuStyle.MakeButton(
                    listHost,
                    new Rect(3, y, listW - 6, RowHeight),
                    label,
                    RowBg);
                btn.Outline.Color = GoldHairline;
                btn.Label.MaxCharacters = -1;
                FitBestiaryRowLabel(btn.Label, name, badge, listW - 10f);
                btn.Label.TextColor = (state == BestiaryStore.CreatureState.Studied
                    || rowTier >= BestiaryStore.CombatIntelTier.Tier3)
                    ? SageText
                    : TextIvory;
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
                rangeLabel.Enabled = false;
                rangeLabel.Text = string.Empty;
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
                ? ModernV7Chrome.BgCardHover
                : ModernV7Chrome.BgCard;
            button.Label.TextColor = active ? ModernV7Chrome.TitleGold : TextMuted;
            button.Outline.Color = active ? GoldHairline : ModernV7Chrome.Hairline;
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
                lastDetailType = MobileTypes.None;
                detailNameLabel.Text = "No matching foes";
                ApplyTitleFont(detailNameLabel, DetailTitleRefPx);
                if (immunityPillLabel != null)
                    immunityPillLabel.Text = string.Empty;
                detailBadgeLabel.Text = string.Empty;
                detailTallyLabel.Text = string.Empty;
                SetPortrait(null);
                detailScrollItems.Clear();
                detailScrollItems.Add(new DetailScrollItem
                {
                    Kind = DetailScrollKind.Body,
                    Text = "Creatures you encounter in the field appear here. Buy Book Knowledge from a scholar, then earn full weaknesses and combat profile through repeated fights.",
                    Color = TextBody,
                    Scale = DetailBodyRefPx,
                });
                ResetDetailScroll();
                RelayoutDetailScroll();
                return;
            }

            MobileTypes type = visible[focusIndex];
            if (type != lastDetailType)
            {
                ResetDetailScroll();
                lastDetailType = type;
            }

            // Selecting / viewing an entry clears [New] immediately and persists.
            bool wasNew = BestiaryStore.IsNew(type);
            BestiaryStore.MarkViewed(type);
            if (wasNew)
                RebuildListRows();

            BestiaryStore.CombatIntelTier intelTier = BestiaryStore.GetCombatIntelTier(type);
            bool mastered = intelTier >= BestiaryStore.CombatIntelTier.Tier4;
            bool fieldStudied = intelTier >= BestiaryStore.CombatIntelTier.Tier3;
            bool bookKnowledge = BestiaryStore.HasBookKnowledge(type);

            float nameWidth = detailPanel.Size.x - PortraitFrameSize - 14f;
            int wrapW = Mathf.Max(40, (int)nameWidth);
            string title = BestiaryData.GetDisplayName(type) ?? string.Empty;
            if (mastered)
                title = string.IsNullOrEmpty(title) ? "MASTERED" : (title + "  MASTERED");
            detailNameLabel.Text = title;
            detailNameLabel.TextColor = ModernV7Chrome.TitleGold;
            ApplyTitleFont(detailNameLabel, DetailTitleRefPx);
            detailNameLabel.WrapText = true;
            detailNameLabel.WrapWords = true;
            detailNameLabel.MaxWidth = wrapW;
            detailNameLabel.RefreshLayout();
            float titleH = Mathf.Max(12f, detailNameLabel.TextHeight);
            detailNameLabel.Size = new Vector2(nameWidth, titleH);

            if (immunityPillLabel != null)
            {
                // Exact immunity pill only once field combat reaches Tier 3+.
                // Book Knowledge shows a softer weapon warning on the status line instead.
                // Wrap cleanly -- never truncate with "...".
                if (fieldStudied && BestiaryEnemyData.HasTrueImmunity(type))
                {
                    immunityPillLabel.Text = BestiaryData.BuildImmunityPill(type) ?? string.Empty;
                    immunityPillLabel.TextColor = ImmunePillColor;
                }
                else if (bookKnowledge)
                {
                    immunityPillLabel.Text = BestiaryData.GetWeaponMaterialWarning(type) ?? string.Empty;
                    immunityPillLabel.TextColor = AmberText;
                }
                else
                {
                    immunityPillLabel.Text = string.Empty;
                }
                ApplyBodyFont(immunityPillLabel, DetailStatusRefPx);
                immunityPillLabel.WrapText = true;
                immunityPillLabel.WrapWords = true;
                immunityPillLabel.MaxWidth = wrapW;
                immunityPillLabel.RefreshLayout();
                float pillH = string.IsNullOrEmpty(immunityPillLabel.Text)
                    ? 0f
                    : Mathf.Max(10f, immunityPillLabel.TextHeight);
                immunityPillLabel.Size = new Vector2(nameWidth, Mathf.Max(1f, pillH));
                immunityPillLabel.Position = new Vector2(DetailPadX, detailNameLabel.Position.y + titleH + 2f);
            }

            if (mastered)
            {
                detailBadgeLabel.Text = "MASTERED";
                detailBadgeLabel.TextColor = ModernV7Chrome.TitleGold;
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
            // Stack badge + field notes under the wrapped title / immunity pill.
            float headerCursorY = detailNameLabel.Position.y + detailNameLabel.Size.y + 2f;
            if (immunityPillLabel != null && !string.IsNullOrEmpty(immunityPillLabel.Text))
                headerCursorY = immunityPillLabel.Position.y + immunityPillLabel.Size.y + 2f;

            ApplyBodyFont(detailBadgeLabel, DetailStatusRefPx);
            detailBadgeLabel.Position = new Vector2(DetailPadX, headerCursorY);
            detailBadgeLabel.Size = new Vector2(nameWidth, 10f);
            headerCursorY += 11f;

            detailTallyLabel.Text = BestiaryStore.GetFieldNotesLabel(type);
            ApplyBodyFont(detailTallyLabel, DetailFieldNotesRefPx);
            detailTallyLabel.WrapText = true;
            detailTallyLabel.WrapWords = true;
            detailTallyLabel.MaxWidth = Mathf.Max(40, (int)nameWidth);
            detailTallyLabel.Position = new Vector2(DetailPadX, headerCursorY);
            detailTallyLabel.RefreshLayout();
            float tallyH = Mathf.Max(10f, detailTallyLabel.TextHeight);
            detailTallyLabel.Size = new Vector2(nameWidth, tallyH);
            headerCursorY += tallyH + 4f;

            // Keep the clipped scroll viewport below the pinned wrapped header + portrait.
            float headerBottom = Mathf.Max(PortraitFrameSize + 6f, headerCursorY);
            detailViewportTop = headerBottom;
            if (detailViewport != null)
            {
                float chromeH = 16f;
                detailViewportBottom = detailPanel.Size.y - chromeH - 2f;
                float viewportH = Mathf.Max(16f, detailViewportBottom - detailViewportTop);
                detailViewport.Position = new Vector2(DetailPadX, detailViewportTop);
                detailViewport.Size = new Vector2(detailViewport.Size.x, viewportH);
                if (detailScrollTrack != null)
                {
                    detailScrollTrack.Position = new Vector2(detailScrollTrack.Position.x, detailViewportTop);
                    detailScrollTrack.Size = new Vector2(detailScrollTrack.Size.x, viewportH);
                }
            }

            SetPortrait(BestiaryEnemyData.GetPortrait(type));
            BuildDetailScrollItems(type, intelTier, mastered, fieldStudied, bookKnowledge);
            RelayoutDetailScroll();
        }

        void BuildDetailScrollItems(
            MobileTypes type,
            BestiaryStore.CombatIntelTier intelTier,
            bool mastered,
            bool fieldStudied,
            bool bookKnowledge)
        {
            detailScrollItems.Clear();

            if (!bookKnowledge && !fieldStudied)
            {
                detailScrollItems.Add(new DetailScrollItem
                {
                    Kind = DetailScrollKind.Body,
                    Text = string.Format(
                        "{0}. Book Knowledge locked - ask a Mages Guild, Temple, or Bookshop scholar. {1}.",
                        BestiaryData.GetFamilyLabel(type),
                        BestiaryData.GetCombatMasteryLockedHint()),
                    Color = TextBody,
                    Scale = DetailBodyRefPx,
                });
            }
            else
            {
                detailScrollItems.Add(new DetailScrollItem
                {
                    Kind = DetailScrollKind.Section,
                    Text = "Book Knowledge",
                    Color = ModernV7Chrome.TitleGold,
                    Scale = DetailSectionRefPx,
                });

                string nature = BestiaryData.GetNatureAndHabitatBlurb(type);
                string hazard = BestiaryData.GetBroadHazardHint(type);
                detailScrollItems.Add(new DetailScrollItem
                {
                    Kind = DetailScrollKind.Body,
                    Text = nature + " Hazard: " + hazard + ".",
                    Color = TextBody,
                    Scale = DetailBodyRefPx,
                });

                string weapon = BestiaryData.GetWeaponMaterialWarning(type);
                if (!string.IsNullOrEmpty(weapon))
                {
                    detailScrollItems.Add(new DetailScrollItem
                    {
                        Kind = DetailScrollKind.Line,
                        Text = weapon,
                        Color = ModernV7Chrome.TitleGold,
                        Scale = DetailLineRefPx,
                    });
                }
            }

            // Combat Intel section (progressive tiers).
            string c1, c2, c3;
            BestiaryData.BuildCombatIntelLines(type, intelTier, out c1, out c2, out c3);
            detailScrollItems.Add(new DetailScrollItem
            {
                Kind = DetailScrollKind.Section,
                Text = "Combat Intel",
                Color = ModernV7Chrome.TitleGold,
                Scale = DetailSectionRefPx,
            });
            if (!string.IsNullOrEmpty(c1))
            {
                detailScrollItems.Add(new DetailScrollItem
                {
                    Kind = DetailScrollKind.Line,
                    Text = c1,
                    Color = TextBody,
                    Scale = DetailLineRefPx,
                });
            }
            if (!string.IsNullOrEmpty(c2))
            {
                detailScrollItems.Add(new DetailScrollItem
                {
                    Kind = DetailScrollKind.Line,
                    Text = c2,
                    Color = TextBody,
                    Scale = DetailLineRefPx,
                });
            }
            if (!string.IsNullOrEmpty(c3))
            {
                detailScrollItems.Add(new DetailScrollItem
                {
                    Kind = DetailScrollKind.Line,
                    Text = c3,
                    Color = TextMuted,
                    Scale = DetailLineRefPx,
                });
            }

            if (fieldStudied)
            {
                detailScrollItems.Add(new DetailScrollItem
                {
                    Kind = DetailScrollKind.Section,
                    Text = mastered ? "Field Mastery" : "Field Study",
                    Color = ModernV7Chrome.TitleGold,
                    Scale = DetailSectionRefPx,
                });

                string immune = BestiaryData.FormatNamedList("Immune", BestiaryData.GetImmunityLabels(type));
                WeaponMaterialTypes metal = BestiaryData.GetMinMetal(type);
                if (metal > WeaponMaterialTypes.Iron)
                {
                    string req = "Requires " + BestiaryData.FormatWeaponTier(metal);
                    immune = string.IsNullOrEmpty(immune) ? req : (req + "  " + immune);
                }
                string resist = BestiaryData.FormatNamedList("Resist", BestiaryData.GetResistanceLabels(type));
                string weak = BestiaryData.FormatNamedList("Weak", BestiaryData.GetWeaknessLabels(type));

                if (!string.IsNullOrEmpty(immune))
                {
                    detailScrollItems.Add(new DetailScrollItem
                    {
                        Kind = DetailScrollKind.PillImmune,
                        Text = immune,
                        Color = ImmunePillColor,
                        Scale = DetailLineRefPx,
                    });
                }
                if (!string.IsNullOrEmpty(resist))
                {
                    detailScrollItems.Add(new DetailScrollItem
                    {
                        Kind = DetailScrollKind.PillResist,
                        Text = resist,
                        Color = ResistPillColor,
                        Scale = DetailLineRefPx,
                    });
                }
                if (!string.IsNullOrEmpty(weak))
                {
                    detailScrollItems.Add(new DetailScrollItem
                    {
                        Kind = DetailScrollKind.PillWeak,
                        Text = weak,
                        Color = WeakPillColor,
                        Scale = DetailLineRefPx,
                    });
                }

                if (mastered)
                {
                    string loot = BestiaryData.GetLootSoulSummary(type);
                    string tactics = BestiaryData.BuildTacticalNotes(type);
                    string masteredNotes = tactics;
                    if (!string.IsNullOrEmpty(loot))
                        masteredNotes = string.IsNullOrEmpty(tactics) ? loot : (tactics + " " + loot);
                    if (!string.IsNullOrEmpty(masteredNotes))
                    {
                        detailScrollItems.Add(new DetailScrollItem
                        {
                            Kind = DetailScrollKind.Notes,
                            Text = masteredNotes,
                            Color = TextBody,
                            Scale = DetailBodyRefPx,
                        });
                    }
                }
                else
                {
                    detailScrollItems.Add(new DetailScrollItem
                    {
                        Kind = DetailScrollKind.Notes,
                        Text = "Combat profile unlocked. Master this foe in the field for tactics and loot.",
                        Color = TextBody,
                        Scale = DetailBodyRefPx,
                    });
                }
            }
            else if (bookKnowledge)
            {
                detailScrollItems.Add(new DetailScrollItem
                {
                    Kind = DetailScrollKind.Notes,
                    Text = BestiaryData.GetCombatMasteryLockedHint(),
                    Color = TextMuted,
                    Scale = DetailLineRefPx,
                });
            }
        }

        void ClearDetailScrollLabels()
        {
            for (int i = 0; i < detailScrollLabels.Count; i++)
            {
                if (detailScrollLabels[i] != null && detailPanel != null)
                    detailPanel.Components.Remove(detailScrollLabels[i]);
            }
            detailScrollLabels.Clear();
        }

        float MeasureDetailLabelHeight(string text, float contentW, int wrapW, DetailScrollKind kind, float minH)
        {
            TextLabel probe = ModernMenuStyle.Label(
                detailPanel,
                new Vector2(-1000f, -1000f),
                text,
                TextBody,
                1f);
            float refPx = DetailRefPxFor(kind);
            if (kind == DetailScrollKind.Section)
                ApplySectionFont(probe, refPx);
            else
                ApplyBodyFont(probe, refPx);
            probe.Size = new Vector2(contentW, 200f);
            probe.MaxWidth = wrapW;
            probe.WrapText = true;
            probe.WrapWords = true;
            probe.RefreshLayout();
            float h = Mathf.Max(minH, probe.TextHeight);
            if (detailPanel != null)
                detailPanel.Components.Remove(probe);
            return h;
        }

        void RelayoutDetailScroll()
        {
            if (detailPanel == null || detailViewport == null)
                return;

            ClearDetailScrollLabels();

            float contentW = detailViewport.Size.x;
            int wrapW = Mathf.Max(40, (int)contentW);
            float viewportH = Mathf.Max(12f, detailViewport.Size.y);

            // Measure stack.
            detailContentHeight = 0f;
            for (int i = 0; i < detailScrollItems.Count; i++)
            {
                DetailScrollItem item = detailScrollItems[i];
                float minH = item.Kind == DetailScrollKind.Section ? 11f : 10f;
                float h = MeasureDetailLabelHeight(item.Text ?? string.Empty, contentW, wrapW, item.Kind, minH);
                item.Height = h;
                detailScrollItems[i] = item;
                detailContentHeight += h + (i + 1 < detailScrollItems.Count ? DetailSectionGap : 0f);
            }

            detailCanScroll = detailContentHeight > viewportH + 1f;
            float maxScroll = Mathf.Max(0f, detailContentHeight - viewportH);
            detailScrollY = Mathf.Clamp(detailScrollY, 0f, maxScroll);

            // Only fully-inside lines — never slice mid-glyph at the viewport edge.
            const float clipPad = 1.5f;
            float cursorY = detailViewportTop - detailScrollY;
            for (int i = 0; i < detailScrollItems.Count; i++)
            {
                DetailScrollItem item = detailScrollItems[i];
                float itemTop = cursorY;
                float itemBottom = cursorY + item.Height;
                bool visibleItem = itemTop >= detailViewportTop - 0.25f
                    && itemBottom <= detailViewportBottom - clipPad;

                TextLabel label = ModernMenuStyle.Label(
                    detailPanel,
                    new Vector2(DetailPadX, itemTop),
                    item.Text ?? string.Empty,
                    item.Color,
                    1f);
                float refPx = DetailRefPxFor(item.Kind);
                if (item.Kind == DetailScrollKind.Section)
                    ApplySectionFont(label, refPx);
                else
                    ApplyBodyFont(label, refPx);
                label.Size = new Vector2(contentW, item.Height);
                label.MaxWidth = wrapW;
                label.WrapText = true;
                label.WrapWords = true;
                label.HorizontalAlignment = HorizontalAlignment.None;
                // Clip against the viewport so larger fonts never bleed into the header / chrome.
                label.RestrictedRenderAreaCoordinateType = BaseScreenComponent.RestrictedRenderArea_CoordinateType.CustomParent;
                label.RestrictedRenderAreaCustomParent = detailViewport;
                label.Enabled = visibleItem;
                detailScrollLabels.Add(label);

                cursorY += item.Height + DetailSectionGap;
            }

            RefreshDetailScrollChrome(maxScroll, viewportH);
        }

        void RefreshDetailScrollChrome(float maxScroll, float viewportH)
        {
            bool showChrome = detailCanScroll;
            if (detailScrollTrack != null)
                detailScrollTrack.Enabled = showChrome;
            if (detailScrollThumb != null)
            {
                detailScrollThumb.Enabled = showChrome;
                if (showChrome && maxScroll > 0.01f && detailContentHeight > 0.01f)
                {
                    float thumbH = Mathf.Clamp(viewportH * (viewportH / detailContentHeight), 10f, viewportH);
                    float travel = Mathf.Max(0f, viewportH - thumbH);
                    float t = maxScroll > 0.01f ? (detailScrollY / maxScroll) : 0f;
                    detailScrollThumb.Size = new Vector2(detailScrollThumb.Size.x, thumbH);
                    detailScrollThumb.Position = new Vector2(detailScrollThumb.Position.x, detailViewportTop + travel * t);
                }
            }

            bool canUp = showChrome && detailScrollY > 0.5f;
            bool canDown = showChrome && detailScrollY < maxScroll - 0.5f;
            SetScrollButtonState(detailScrollUpBtn, canUp, showChrome);
            SetScrollButtonState(detailScrollDownBtn, canDown, showChrome);

            if (detailScrollHintLabel != null)
            {
                if (showChrome)
                {
                    detailScrollHintLabel.Enabled = true;
                    detailScrollHintLabel.Text = canDown ? "v More  |  R-Stick Scroll" : "R-Stick Scroll";
                }
                else
                {
                    detailScrollHintLabel.Enabled = false;
                    detailScrollHintLabel.Text = string.Empty;
                }
            }
        }

        void ResetDetailScroll()
        {
            detailScrollY = 0f;
            detailDragging = false;
        }

        void ScrollDetail(float delta)
        {
            if (!detailCanScroll || Mathf.Abs(delta) < 0.01f)
                return;
            float viewportH = detailViewport != null ? Mathf.Max(12f, detailViewport.Size.y) : 12f;
            float maxScroll = Mathf.Max(0f, detailContentHeight - viewportH);
            float next = Mathf.Clamp(detailScrollY + delta, 0f, maxScroll);
            if (Mathf.Abs(next - detailScrollY) < 0.01f)
                return;
            detailScrollY = next;
            RelayoutDetailScroll();
        }

        void UpdateDetailScrolling()
        {
            if (!detailCanScroll)
                return;

            // Right Stick Y — invert so up stick scrolls content up (reveal lower text).
            Vector2 rightStick = AndroidXboxGamepadAdapter.RightStick;
            if (Mathf.Abs(rightStick.y) > 0.25f)
                ScrollDetail(-rightStick.y * 48f * Time.unscaledDeltaTime);

            float wheel = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(wheel) > 0.01f)
                ScrollDetail(-wheel * 40f);

            if (detailPanel == null || detailViewport == null)
                return;
            Vector2 mouse = new Vector2(Input.mousePosition.x, Input.mousePosition.y);
            if (Input.GetMouseButtonDown(0))
            {
                Rect screen = detailViewport.Rectangle;
                if (screen.Contains(mouse))
                {
                    detailDragging = true;
                    detailDragLast = mouse;
                }
            }
            else if (Input.GetMouseButton(0) && detailDragging)
            {
                float dy = mouse.y - detailDragLast.y;
                float nativeScale = NativePanel != null ? Mathf.Max(1f, NativePanel.LocalScale.y) : 1f;
                ScrollDetail(dy / nativeScale);
                detailDragLast = mouse;
            }
            else if (Input.GetMouseButtonUp(0))
            {
                detailDragging = false;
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
