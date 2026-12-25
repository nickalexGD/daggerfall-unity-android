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
    /// Portrait sprites, immunity-focused list, and touch/gamepad search.
    /// </summary>
    public class ModernBestiaryWindow : DaggerfallPopupWindow
    {
        enum FilterTab { All = 0, Unstudied = 1, Studied = 2 }

        const int TabCount = 3;
        const float RowHeight = 15f;
        const float RowGap = 3f;
        const int MaxVisibleRows = 5;
        const float PortraitFrameSize = 40f;
        const float PortraitPad = 3f;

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

        Panel card;
        TextLabel titleLabel;
        TextLabel progressLabel;
        TextLabel promptLabel;

        Panel leftColumn;
        readonly Button[] filterChips = new Button[TabCount];
        TextBox searchBox;
        Button clearSearchBtn;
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
            AllowCancel = true;
        }

        protected override void Setup()
        {
            ParentPanel.BackgroundColor = new Color(0f, 0f, 0f, 0.55f);

            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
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

            titleLabel = ModernMenuStyle.Label(card, new Vector2(10, 4), "Bestiary", ModernMenuStyle.GoldSoft, 0.85f);
            progressLabel = ModernMenuStyle.Label(card, new Vector2(72, 5), string.Empty, ModernMenuStyle.MutedText, 0.5f);
            progressLabel.Size = new Vector2(width - 82, 10);

            float contentTop = 18f;
            float contentBottom = height - 14f;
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

            float listTop = 38f;
            listHost = new Panel
            {
                Position = new Vector2(0, listTop),
                Size = new Vector2(leftW, contentH - listTop),
                BackgroundColor = Color.clear,
            };
            leftColumn.Components.Add(listHost);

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

            promptLabel = ModernMenuStyle.Label(card, new Vector2(8, height - 11), string.Empty, ModernMenuStyle.MutedText, 0.48f);
            promptLabel.Size = new Vector2(width - 16, 10);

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
                chip.Label.TextScale = 0.48f;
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
                DefaultText = "Search…",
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
            clearSearchBtn.Label.TextScale = 0.55f;
            clearSearchBtn.Label.TextColor = AmberText;
            clearSearchBtn.OnMouseClick += (s, p) => ClearSearch();
            clearSearchBtn.Enabled = false;
        }

        void BuildDetailHeader(float rightW, float contentH)
        {
            float nameWidth = rightW - PortraitFrameSize - 18f;

            detailNameLabel = ModernMenuStyle.Label(detailPanel, new Vector2(8, 5), string.Empty, ModernMenuStyle.GoldSoft, 0.7f);
            detailNameLabel.Size = new Vector2(nameWidth, 11);

            detailBadgeLabel = ModernMenuStyle.Label(detailPanel, new Vector2(8, 16), string.Empty, AmberText, 0.48f);
            detailBadgeLabel.Size = new Vector2(nameWidth, 9);

            detailTallyLabel = ModernMenuStyle.Label(detailPanel, new Vector2(8, 26), string.Empty, ModernMenuStyle.MutedText, 0.48f);
            detailTallyLabel.Size = new Vector2(nameWidth, 9);

            // Portrait frame — top-right charcoal recess, gold border, ScaleToFit (never stretched).
            portraitFrame = new Panel
            {
                Position = new Vector2(rightW - PortraitFrameSize - 6f, 5f),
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

            // Weakness / body block sits below the portrait with a clear gap.
            float bodyTop = PortraitFrameSize + 10f;

            detailTierLabel = ModernMenuStyle.Label(detailPanel, new Vector2(8, bodyTop), string.Empty, ModernMenuStyle.GoldSoft, 0.52f);
            detailTierLabel.Size = new Vector2(rightW - 16, 10);

            detailResistsLabel = ModernMenuStyle.Label(detailPanel, new Vector2(8, bodyTop + 11), string.Empty, ModernMenuStyle.BodyText, 0.48f);
            detailResistsLabel.Size = new Vector2(rightW - 16, 18);
            detailResistsLabel.WrapText = true;
            detailResistsLabel.WrapWords = true;
            detailResistsLabel.MaxWidth = (int)(rightW - 16);

            detailNotesLabel = ModernMenuStyle.Label(detailPanel, new Vector2(8, bodyTop + 30), string.Empty, ModernMenuStyle.BodyText, 0.48f);
            detailNotesLabel.Size = new Vector2(rightW - 16, 16);
            detailNotesLabel.WrapText = true;
            detailNotesLabel.WrapWords = true;
            detailNotesLabel.MaxWidth = (int)(rightW - 16);

            detailBodyLabel = ModernMenuStyle.Label(detailPanel, new Vector2(8, bodyTop), string.Empty, ModernMenuStyle.BodyText, 0.48f);
            detailBodyLabel.Size = new Vector2(rightW - 16, 28);
            detailBodyLabel.WrapText = true;
            detailBodyLabel.WrapWords = true;
            detailBodyLabel.MaxWidth = (int)(rightW - 16);

            // Combat Intel — 2–3 spaced lines below weakness/mystery block (never crowds portrait).
            float intelTop = contentH - 42f;
            if (intelTop < bodyTop + 48f)
                intelTop = bodyTop + 48f;

            combatIntelHeader = ModernMenuStyle.Label(detailPanel, new Vector2(8, intelTop), "Combat Intel", ModernMenuStyle.GoldSoft, 0.5f);
            combatIntelHeader.Size = new Vector2(rightW - 16, 9);

            combatIntelLine1 = ModernMenuStyle.Label(detailPanel, new Vector2(8, intelTop + 10), string.Empty, ModernMenuStyle.BodyText, 0.48f);
            combatIntelLine1.Size = new Vector2(rightW - 16, 9);

            combatIntelLine2 = ModernMenuStyle.Label(detailPanel, new Vector2(8, intelTop + 20), string.Empty, ModernMenuStyle.BodyText, 0.48f);
            combatIntelLine2.Size = new Vector2(rightW - 16, 9);

            combatIntelLine3 = ModernMenuStyle.Label(detailPanel, new Vector2(8, intelTop + 30), string.Empty, ModernMenuStyle.MutedText, 0.45f);
            combatIntelLine3.Size = new Vector2(rightW - 16, 10);
            combatIntelLine3.WrapText = true;
            combatIntelLine3.WrapWords = true;
            combatIntelLine3.MaxWidth = (int)(rightW - 16);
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

            if (AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity)
            {
                if (InputManager.Instance != null && InputManager.Instance.GetBackButtonUp())
                {
                    ModernMenuStyle.ConsumeBAndBack();
                    if (searchFocused)
                        ExitSearchFocus(clearText: false);
                    else
                        CloseWindow();
                }
                return;
            }

            // Y: enter search when empty / unfocused; clear when query present.
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY))
            {
                ModernMenuStyle.ConsumeY();
                if (!string.IsNullOrEmpty(currentSearch) && !searchFocused)
                    ClearSearch();
                else if (searchFocused && !string.IsNullOrEmpty(currentSearch))
                    ClearSearch();
                else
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
            if (!searchFocused)
            {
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
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                || (InputManager.Instance != null && InputManager.Instance.GetBackButtonDown()))
            {
                ModernMenuStyle.ConsumeBAndBack();
                if (searchFocused)
                    ExitSearchFocus(clearText: false);
                else
                    CloseWindow();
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
        }

        void RefreshPrompt()
        {
            if (searchFocused)
            {
                promptLabel.Text = ModernMenuStyle.GamepadPrompt(
                    "Typing… · Y Clear · B Exit Search",
                    "Type to filter · X Clear · Back Exit Search");
            }
            else
            {
                promptLabel.Text = ModernMenuStyle.GamepadPrompt(
                    "LB/RB Filter · D-Pad Browse · Y Search · B Close",
                    "Tap chips / search / row · Back Close");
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
                string name = BestiaryData.Truncate(BestiaryData.GetDisplayName(type), 12);
                string pill = state == BestiaryStore.CreatureState.Studied ? "OK" : "…";
                string label = name + "  " + pill;

                Button btn = ModernMenuStyle.MakeButton(
                    listHost,
                    new Rect(3, y, listW - 6, RowHeight),
                    label,
                    RowBg);
                btn.Label.TextScale = 0.5f;
                btn.Label.TextColor = state == BestiaryStore.CreatureState.Studied ? SageText : AmberText;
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
                    "Only foes with special weapon tiers or immunities appear here. Engage them, then research with a town scholar—or defeat three of a kind.";
                SetCombatIntel(string.Empty, string.Empty, string.Empty, false);
                SetPortrait(null);
                return;
            }

            MobileTypes type = visible[focusIndex];
            BestiaryStore.CreatureState state = BestiaryStore.GetState(type);
            BestiaryStore.CombatIntelTier intelTier = BestiaryStore.GetCombatIntelTier(type);
            int enc = BestiaryStore.GetEncounters(type);
            int kills = BestiaryStore.GetKills(type);
            bool mastered = BestiaryStore.IsMastered(type);

            float nameWidth = detailPanel.Size.x - PortraitFrameSize - 18f;
            // Fixed-width title left of portrait — truncate so names never touch the frame.
            int maxChars = Mathf.Max(8, Mathf.FloorToInt(nameWidth / 4.2f));
            string title = BestiaryData.Truncate(BestiaryData.GetDisplayName(type), mastered ? maxChars - 4 : maxChars);
            if (mastered)
                title = BestiaryData.Truncate(title, maxChars - 10) + "  MASTERED";
            detailNameLabel.Text = title;
            detailNameLabel.TextColor = mastered ? ModernMenuStyle.GoldSoft : ModernMenuStyle.GoldSoft;

            if (mastered)
            {
                detailBadgeLabel.Text = "MASTERED · STUDIED";
                detailBadgeLabel.TextColor = ModernMenuStyle.GoldSoft;
            }
            else if (state == BestiaryStore.CreatureState.Studied)
            {
                detailBadgeLabel.Text = "STUDIED";
                detailBadgeLabel.TextColor = SageText;
            }
            else
            {
                detailBadgeLabel.Text = "UNSTUDIED";
                detailBadgeLabel.TextColor = AmberText;
            }

            detailTallyLabel.Text = string.Format("Encounters: {0} · Slain: {1}", enc, kills);

            // Portrait stays visible for Unstudied — you've seen them in the field.
            SetPortrait(BestiaryEnemyData.GetPortrait(type));

            // Progressive Combat Intel (always shown for listed creatures).
            string c1, c2, c3;
            BestiaryData.BuildCombatIntelLines(type, intelTier, out c1, out c2, out c3);
            SetCombatIntel(c1, c2, c3, true);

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
                    "Encountered in the field. Visit a Mages Guild, Temple, or Bookshop scholar—or fight until combat intel unlocks weaknesses.";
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
                ? BestiaryData.Truncate(string.Join(" · ", chips.ToArray()), 72)
                : "No special immunities recorded.";

            // Keep tactical notes short so Combat Intel below stays uncrowded.
            detailNotesLabel.Text = BestiaryData.Truncate(BestiaryData.BuildTacticalNotes(type), 110);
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
                combatIntelLine3.Enabled = visibleIntel && !string.IsNullOrEmpty(line3);
                combatIntelLine3.Text = line3 ?? string.Empty;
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
