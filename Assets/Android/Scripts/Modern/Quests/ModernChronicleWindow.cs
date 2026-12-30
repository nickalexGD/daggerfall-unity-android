// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Unified quest journal — active vanilla + custom arcs, contracts tracker, town leads, status.
    /// </summary>
    public class ModernChronicleWindow : DaggerfallPopupWindow
    {
        int MaxVisibleRows = 5;
        const int TabCount = 4;
        float DetailButtonReserve = 30f;
        float ListRowHeight = 20f;
        float ListRowPitch = 22f;

        enum Tab { Quests, Town, Contracts, Status }

        enum UnifiedKind { VanillaActive, CustomActive, VanillaFinished, CustomFinished }

        struct StoryRow
        {
            public string ArcId;
            public string Title;
            public string StatusBadge;
            public bool Completed;
            public bool ObjectiveReady;
            public bool ObjectiveBlocked;
            public bool Active;
            public bool IsLead;
            public string Progress;
            public string StageTitle;
            public string StageBody;
            public string PinText;
        }

        struct UnifiedRow
        {
            public UnifiedKind Kind;
            public ulong VanillaUid;
            public int StoryIndex;
            public int FinishedNotebookIndex;
            public string Title;
            public string StatusBadge;
            public bool Completed;
            public bool ObjectiveReady;
            public bool ObjectiveBlocked;
            public string UtilityAction;
        }

        struct ListEntry
        {
            public string Id;
            public string Label;
            public string StatusBadge;
            public Color? LabelColor;
            public System.Action OnSelect;
            /// <summary>Vanilla quest UID to match against QuestPinStore, or 0.</summary>
            public ulong TrackVanillaUid;
            /// <summary>Living Iliac Bay arc id for modern pin matching.</summary>
            public string TrackArcId;
            /// <summary>Contract / freeform modern objective title for pin matching.</summary>
            public string TrackObjectiveTitle;
        }

        static readonly Color CardBg = new Color(0x0D / 255f, 0x11 / 255f, 0x17 / 255f, 0.98f); // #0D1117 canvas
        static readonly Color EdgeWhisper = new Color(0x28 / 255f, 0x32 / 255f, 0x41 / 255f, 1f); // #283241 thin edge
        static readonly Color ColumnBg = new Color(0x12 / 255f, 0x18 / 255f, 0x21 / 255f, 0.98f); // #121821
        static readonly Color DetailBg = new Color(0x15 / 255f, 0x1B / 255f, 0x23 / 255f, 0.98f); // soft slate
        static readonly Color RowBg = new Color(0.08f, 0.10f, 0.14f, 0.0f);
        // Selected row: #1C2430 fill + gold left accent, no full outline box.
        static readonly Color RowFocus = new Color(0x1C / 255f, 0x24 / 255f, 0x30 / 255f, 0.98f);
        static readonly Color RowFocusBorder = new Color(0x1C / 255f, 0x24 / 255f, 0x30 / 255f, 0.98f);
        static readonly Color RowFocusText = new Color(0.99f, 0.96f, 0.88f, 1.0f);
        static readonly Color RowIdleBorder = new Color(0f, 0f, 0f, 0f);
        static readonly Color Gold = new Color(0xC9 / 255f, 0xA4 / 255f, 0x5C / 255f, 1f);
        static readonly Color GoldSoft = new Color(0.98f, 0.9f, 0.55f, 1f);
        static readonly Color ReadyGold = new Color(1f, 0.84f, 0.28f, 1f);
        static readonly Color ActiveBlue = new Color(0.72f, 0.82f, 0.95f, 1f);
        static readonly Color DoneSage = new Color(0.7f, 0.9f, 0.72f, 1f);
        static readonly Color ChipIdle = new Color(0.12f, 0.13f, 0.17f, 0.0f);
        static readonly Color ChipActive = new Color(0.32f, 0.26f, 0.12f, 0.35f);
        static readonly Color ActionGold = new Color(0.28f, 0.22f, 0.08f, 0.98f);
        static readonly Color ActionMapBg = new Color(0x1A / 255f, 0x3A / 255f, 0x4A / 255f, 0.98f);
        static readonly Color ActionMapText = new Color(0.72f, 0.88f, 0.95f, 1f);
        static readonly Color ActionAbandonBg = new Color(0x30 / 255f, 0x17 / 255f, 0x1B / 255f, 0.98f);
        static readonly Color ActionAbandonText = new Color(0xEC / 255f, 0x72 / 255f, 0x72 / 255f, 1f);
        static readonly Color StatusPillBg = new Color(0x1C / 255f, 0x24 / 255f, 0x30 / 255f, 0.92f);
        static readonly Color ObjectiveStripBg = new Color(0x12 / 255f, 0x18 / 255f, 0x21 / 255f, 0.92f);

        static readonly Color ControllerLegendBg = new Color(0.07f, 0.07f, 0.09f, 1.0f);
        static readonly Color ControllerLegendGold = new Color(0.85f, 0.68f, 0.25f, 0.85f);
        static readonly Color ControllerLegendText = new Color(0.95f, 0.92f, 0.78f, 1f);

        // Tracked-quest chrome: distinct from selected-row amber fill.
        static readonly Color TrackedGold = new Color(0.92f, 0.74f, 0.28f, 1f);
        static readonly Color TrackedTitleGold = new Color(0.95f, 0.82f, 0.42f, 1f);
        static readonly Color TrackedBadgeBg = new Color(0.28f, 0.22f, 0.08f, 0.96f);
        static readonly Color TrackedBadgeText = new Color(0.98f, 0.90f, 0.55f, 1f);

        Panel panel;
        TextLabel titleLabel;
        TextLabel subtitleLabel;
        TextLabel footerLabel;
        TextLabel pageLabel;
        Button closeBtn;
        Button scrollUpBtn;
        Button scrollDownBtn;

        readonly Button[] tabButtons = new Button[TabCount];
        readonly Panel[] tabUnderlines = new Panel[TabCount];

        Panel leftColumn;
        Panel listHost;
        readonly List<Panel> rowShells = new List<Panel>();
        readonly List<Panel> rowAccentBars = new List<Panel>();
        readonly List<Button> rowButtons = new List<Button>();
        Panel listScrollTrack;
        Panel listScrollThumb;
        bool listDragging;
        Vector2 listDragLast;
        readonly List<ListEntry> listEntries = new List<ListEntry>();
        readonly List<StoryRow> storyRows = new List<StoryRow>();
        readonly List<UnifiedRow> unifiedRows = new List<UnifiedRow>();
        readonly List<TextFile.Token[]> finishedVanillaQuests = new List<TextFile.Token[]>();
        readonly List<TextLabel> statusStatLabels = new List<TextLabel>();
        readonly List<TextLabel> detailBodyParagraphLabels = new List<TextLabel>();
        // Cached Status-tab category payloads keyed by list entry Id.
        readonly Dictionary<string, string[]> statusCategoryLines = new Dictionary<string, string[]>();
        int contentListCount;

        Panel detailPanel;
        float detailPanelW;
        float detailPanelH;
        TextLabel detailTitleLabel;
        TextLabel detailMetaLabel;
        TextLabel detailStageLabel;
        TextLabel detailVenueLabel;
        TextLabel detailContractStakesLabel;
        TextLabel detailBodyLabel;
        TextLabel detailObjectiveLabel;
        TextLabel detailObjectiveHeader;
        Panel detailObjectiveStrip;
        Panel detailObjectiveAccent;
        Panel detailStatusPill;
        TextLabel detailStatusLine;
        TextLabel detailScrollHintLabel;
        // Clipped body viewport + scroll chrome (track/thumb/arrows).
        Panel detailViewportPanel;
        Panel detailScrollTrack;
        Panel detailScrollThumb;
        TextLabel detailScrollArrowTop;
        TextLabel detailScrollArrowBottom;
        // Source detail text — never cleared during RelayoutDetailContent / scroll ticks.
        string currentDetailBodyText = string.Empty;
        string currentDetailObjectiveText = string.Empty;
        string currentDetailStatusText = string.Empty;
        readonly List<ScrollItem> cachedDetailScrollItems = new List<ScrollItem>();
        string statusLabelsCategoryId;
        Button primaryActionBtn;
        Button secondaryActionBtn;
        Button finishedToggleBtn;
        System.Action primaryAction;
        System.Action secondaryAction;
        bool secondaryIsTrackAction;
        bool primaryIsLocalBoardAction;
        Panel detailTrackedBadge;
        TextLabel detailTrackedBadgeLabel;
        bool detailTrackedVisible;
        // Identity of the quest currently shown in the detail pane (for Track/Untrack refresh).
        ulong detailTrackVanillaUid;
        string detailTrackArcId;
        string detailTrackObjectiveTitle;
        float detailScrollY;
        float detailContentHeight;
        float detailViewportTop;
        float detailViewportBottom;
        bool detailCanScroll;
        Vector2 detailDragLast;
        bool detailDragging;

        Panel controllerLegendBar;
        Panel controllerLegendAccent;
        TextLabel controllerLegendLabel;
        bool controllerLegendAdded;
        string lastLegendPromptText;
        float lastLegendParentW = -1f;
        float lastLegendBarH = -1f;
        float lastLegendTextScale = -1f;

        Tab tab = Tab.Quests;
        int focusIndex;
        int listOffset;
        int selectedUnifiedIndex = -1;
        string inlineStatus = string.Empty;
        bool showFinishedQuests;
        bool isSelectingEntry;
        float uiScale = 1f;
        float lastParentW = -1f;
        float lastParentH = -1f;
        bool chromeBuilt;

        public ModernChronicleWindow(IUserInterfaceManager uiManager)
            : base(uiManager)
        {
            AllowCancel = true;
        }

        protected override void Setup()
        {
            ParentPanel.BackgroundColor = new Color(0f, 0f, 0f, 0.55f);
            // Modern chrome lives on ParentPanel (screen pixels). Disable NativePanel so
            // ResolveUiScale uses Fold comfort (height/520) instead of classic LocalScale.
            if (NativePanel != null)
                NativePanel.Enabled = false;
            ResolveUiScale();

            panel = new Panel
            {
                HorizontalAlignment = HorizontalAlignment.None,
                VerticalAlignment = VerticalAlignment.None,
                BackgroundColor = CardBg
            };
            panel.Outline.Enabled = true;
            panel.Outline.Color = EdgeWhisper;
            ParentPanel.Components.Add(panel);

            titleLabel = MakeHeaderLabel(panel, Vector2.zero, "CHRONICLE — QUEST JOURNAL", GoldSoft, 1.05f);
            subtitleLabel = MakeBodyLabel(panel, Vector2.zero,
                "Active guild, main, and story quests in one list.",
                ModernMenuStyle.MutedText, 0.62f);
            subtitleLabel.WrapText = true;
            subtitleLabel.WrapWords = true;

            closeBtn = MakeFlatButton(panel, new Rect(0, 0, 46, 12), "Close", ActionAbandonBg);
            closeBtn.Label.TextColor = ActionAbandonText;
            closeBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                CloseWindow();
            };

            BuildTabBar();

            leftColumn = new Panel
            {
                BackgroundColor = ColumnBg,
            };
            leftColumn.Outline.Enabled = false;
            panel.Components.Add(leftColumn);

            pageLabel = MakeHeaderLabel(leftColumn, Vector2.zero, string.Empty, GoldSoft, 0.82f);

            // Slim list scrollbar — no ^ / v glyph buttons.
            scrollUpBtn = null;
            scrollDownBtn = null;
            listScrollTrack = new Panel
            {
                BackgroundColor = DetailScrollTrackColor,
                Enabled = false,
            };
            leftColumn.Components.Add(listScrollTrack);
            listScrollThumb = new Panel
            {
                BackgroundColor = DetailScrollThumbColor,
                Enabled = false,
            };
            leftColumn.Components.Add(listScrollThumb);

            // List starts directly under the page header — Y Notebook / Local Board live only in the
            // bottom controller bar (no redundant top utility rows).
            listHost = new Panel
            {
                BackgroundColor = Color.clear,
            };
            leftColumn.Components.Add(listHost);

            detailPanel = new Panel
            {
                BackgroundColor = DetailBg,
            };
            detailPanel.Outline.Enabled = false;
            panel.Components.Add(detailPanel);

            BuildDetailPanel();

            footerLabel = MakeBodyLabel(panel, Vector2.zero, string.Empty, ModernMenuStyle.MutedText, 0.80f);

            chromeBuilt = true;
            Debug.Log("[UnityVisualVerification] ModernChronicleWindow.Setup: chrome built, applying layout");
            ApplyParentPanelChromeLayout();
            EnsureControllerLegend();
            RefreshFooter();
            Debug.Log("[UnityVisualVerification] ModernChronicleWindow.Setup: RebuildTab begin (tab=" + tab + ")");
            RebuildTab();
            Debug.Log("[UnityVisualVerification] ModernChronicleWindow.Setup: RebuildTab done, entries=" + listEntries.Count);
        }

        /// <summary>
        /// CI/visual-verification helper: select a tab before or after Setup without input.
        /// tabIndex: 0=Quests, 1=Town, 2=Contracts, 3=Status.
        /// </summary>
        public void SetTabForVerification(int tabIndex)
        {
            tab = (Tab)Mathf.Clamp(tabIndex, 0, TabCount - 1);
            listOffset = 0;
            focusIndex = 0;
            selectedUnifiedIndex = -1;
            inlineStatus = string.Empty;
            lastLegendPromptText = null;
            ResetDetailScroll();
            if (chromeBuilt)
                RebuildTab();
        }

        void BuildTabBar()
        {
            string[] labels = { "Active", "Town", "Contracts", "Status" };
            for (int i = 0; i < TabCount; i++)
            {
                int captured = i;
                Button chip = MakeFlatButton(panel, new Rect(0, 0, 40, 11), labels[i], Color.clear);
                chip.Label.TextColor = ModernMenuStyle.MutedText;
                ModernUiFonts.ApplyHeader(chip);
                chip.OnMouseClick += (s, p) =>
                {
                    tab = (Tab)captured;
                    listOffset = 0;
                    focusIndex = 0;
                    selectedUnifiedIndex = -1;
                    inlineStatus = string.Empty;
                    lastLegendPromptText = null;
                    ResetDetailScroll();
                    RebuildTab();
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                };
                tabButtons[i] = chip;

                Panel underline = new Panel
                {
                    BackgroundColor = Gold,
                };
                underline.Enabled = false;
                panel.Components.Add(underline);
                tabUnderlines[i] = underline;
            }
        }

        float DetailPadX = 12f;
        float DetailScrollBarW = 3.5f;
        static readonly Color DetailScrollTrackColor = new Color(0.10f, 0.13f, 0.17f, 0.85f);
        static readonly Color DetailScrollThumbColor = new Color(0.82f, 0.68f, 0.32f, 0.92f);

        void BuildDetailPanel()
        {
            detailTitleLabel = MakeHeaderLabel(detailPanel, Vector2.zero, string.Empty, GoldSoft, 1.05f);
            detailTitleLabel.WrapText = true;
            detailTitleLabel.WrapWords = true;

            detailStatusPill = new Panel
            {
                BackgroundColor = StatusPillBg,
                Enabled = false,
            };
            detailStatusPill.Outline.Enabled = false;
            detailPanel.Components.Add(detailStatusPill);

            detailMetaLabel = MakeBodyLabel(detailPanel, Vector2.zero, string.Empty, ReadyGold, 0.78f);

            detailStageLabel = MakeBodyLabel(detailPanel, Vector2.zero, string.Empty, ModernMenuStyle.BodyText, 0.78f);
            detailStageLabel.WrapText = true;
            detailStageLabel.WrapWords = true;

            // Separate venue/location line — DFU TextLabel ignores "\n", so Due + Location
            // must never share one label (they would mash as "Due: 7d leftLocation: ...").
            detailVenueLabel = MakeBodyLabel(detailPanel, Vector2.zero, string.Empty, ReadyGold, 0.78f);
            detailVenueLabel.WrapText = true;
            detailVenueLabel.WrapWords = true;
            detailVenueLabel.Enabled = false;

            detailContractStakesLabel = MakeBodyLabel(detailPanel, Vector2.zero, string.Empty,
                new Color(0.96f, 0.88f, 0.62f), 0.92f);
            detailContractStakesLabel.WrapText = true;
            detailContractStakesLabel.WrapWords = true;
            detailContractStakesLabel.Enabled = false;

            // Clipped scroll viewport — body/objective/paragraphs live here and use
            // DFU RestrictedRenderArea (CustomParent) for pixel-edge scissor clipping.
            // Status is pinned below the viewport so it is never half-clipped.
            detailViewportPanel = new Panel
            {
                BackgroundColor = Color.clear,
            };
            detailPanel.Components.Add(detailViewportPanel);

            // Large body text for Fold 8 arm's-length readability (single + multi-paragraph).
            detailBodyLabel = MakeBodyLabel(detailViewportPanel, Vector2.zero, string.Empty, ModernMenuStyle.BodyText, 1.02f);
            detailBodyLabel.WrapText = true;
            detailBodyLabel.WrapWords = true;
            ApplyDetailLabelClip(detailBodyLabel);

            detailObjectiveStrip = new Panel
            {
                BackgroundColor = ObjectiveStripBg,
                Enabled = false,
            };
            detailObjectiveStrip.Outline.Enabled = false;
            detailViewportPanel.Components.Add(detailObjectiveStrip);
            ApplyPanelClip(detailObjectiveStrip);

            detailObjectiveAccent = new Panel
            {
                BackgroundColor = Gold,
                Enabled = false,
            };
            detailViewportPanel.Components.Add(detailObjectiveAccent);
            ApplyPanelClip(detailObjectiveAccent);

            detailObjectiveHeader = MakeHeaderLabel(detailViewportPanel, Vector2.zero, "CURRENT OBJECTIVE", GoldSoft, 0.72f);
            detailObjectiveHeader.Enabled = false;
            ApplyDetailLabelClip(detailObjectiveHeader);

            detailObjectiveLabel = MakeBodyLabel(detailViewportPanel, Vector2.zero, string.Empty, ActiveBlue, 0.92f);
            detailObjectiveLabel.WrapText = true;
            detailObjectiveLabel.WrapWords = true;
            ApplyDetailLabelClip(detailObjectiveLabel);

            // Pinned below the clipped scroll viewport so "Tracking: ..." is never half-sliced.
            detailStatusLine = MakeBodyLabel(detailPanel, Vector2.zero, string.Empty, DoneSage, 0.72f);
            detailStatusLine.WrapText = true;
            detailStatusLine.WrapWords = true;

            // Slim scrollbar track + proportional gold thumb on the right edge of the body box.
            detailScrollTrack = new Panel
            {
                BackgroundColor = DetailScrollTrackColor,
                Enabled = false,
            };
            detailPanel.Components.Add(detailScrollTrack);

            detailScrollThumb = new Panel
            {
                BackgroundColor = DetailScrollThumbColor,
                Enabled = false,
            };
            detailPanel.Components.Add(detailScrollThumb);

            // Clean track+thumb only — no raw "^"/"v" glyph arrows beside the scrollbar.
            detailScrollArrowTop = null;
            detailScrollArrowBottom = null;

            detailScrollHintLabel = MakeBodyLabel(
                detailPanel,
                Vector2.zero,
                string.Empty,
                ModernMenuStyle.MutedText,
                0.64f);
            detailScrollHintLabel.Enabled = false;

            primaryActionBtn = MakeFlatButton(detailPanel, new Rect(0, 0, 40, 16), string.Empty, ActionGold);
            primaryActionBtn.Label.VerticalAlignment = VerticalAlignment.Middle;
            primaryActionBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                if (primaryAction != null)
                    primaryAction();
            };
            primaryActionBtn.Enabled = false;

            secondaryActionBtn = MakeFlatButton(detailPanel, new Rect(0, 0, 40, 16), string.Empty, ChipIdle);
            secondaryActionBtn.Label.VerticalAlignment = VerticalAlignment.Middle;
            secondaryActionBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                if (secondaryAction != null)
                    secondaryAction();
            };
            secondaryActionBtn.Enabled = false;

            finishedToggleBtn = MakeFlatButton(detailPanel, new Rect(0, 0, 86f, 12f), "Finished", new Color(0.12f, 0.14f, 0.18f, 0.55f));
            finishedToggleBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                ToggleFinishedQuests();
            };
            finishedToggleBtn.Enabled = false;

            // Compact TRACKED pill in the pinned detail header (meta line, right-aligned).
            detailTrackedBadge = new Panel
            {
                BackgroundColor = TrackedBadgeBg,
                Enabled = false,
            };
            detailTrackedBadge.Outline.Enabled = false;
            detailPanel.Components.Add(detailTrackedBadge);
            detailTrackedBadgeLabel = new TextLabel
            {
                Font = ModernUiFonts.Header,
                Text = "TRACKED",
                TextColor = TrackedBadgeText,
                ShadowColor = Color.clear,
                TextScale = Ts(0.58f),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Middle,
                Position = Vector2.zero,
            };
            detailTrackedBadge.Components.Add(detailTrackedBadgeLabel);
        }

        float Ui(float native)
        {
            return native * uiScale;
        }

        float Ts(float nativeScale)
        {
            return nativeScale * uiScale;
        }

        void ResolveUiScale()
        {
            float scale = 1f;
            // Prefer ParentPanel comfort when NativePanel is disabled (modern Fold chrome /
            // CustomRenderTarget). Disabled NativePanel still exposes a large LocalScale that
            // would otherwise wrongly cap arm's-length reading at 2.4×.
            if (NativePanel != null && NativePanel.Enabled && NativePanel.LocalScale.y > 1.05f)
            {
                // Classic NativePanel scale — clamp so SDF Petrock/Fell stay readable.
                scale = Mathf.Clamp(NativePanel.LocalScale.y, 1f, 2.4f);
            }
            else if (ParentPanel != null && ParentPanel.Size.y > 1f)
            {
                // ParentPanel is screen pixels (LocalScale ≈ 1). v6: ~18% calmer than pr145-final.
                scale = Mathf.Clamp(ParentPanel.Size.y / 740f, 1.15f, 2.4f);
            }
            uiScale = Mathf.Max(1f, scale);
            // v6: rowHeight 104 + rowGap 12 at 1517 ref → pitch ~116 native units under Ui().
            ListRowHeight = Ui(28f);
            ListRowPitch = Ui(40f);
            DetailButtonReserve = Ui(56f);
            DetailPadX = Ui(12f);
            DetailScrollBarW = Mathf.Max(3f, Ui(3.5f));
        }

        void ApplyParentPanelChromeLayout()
        {
            if (panel == null || ParentPanel == null)
                return;

            ResolveUiScale();

            float parentW = ParentPanel.Size.x;
            float parentH = ParentPanel.Size.y;
            if (parentW < 8f || parentH < 8f)
            {
                Rect r = ParentPanel.Rectangle;
                parentW = r.width;
                parentH = r.height;
            }

            // Keep outer margins modest so the larger comfort chrome fills the Fold viewport.
            float top = Mathf.Max(36f, Ui(18f));
            float bottom = Mathf.Max(72f, Ui(36f));
            if (parentH - top - bottom < Ui(160f))
            {
                top = Mathf.Max(8f, parentH * 0.05f);
                bottom = Mathf.Max(16f, parentH * 0.10f);
            }
            float side = Mathf.Max(8f, Ui(8f));
            float width = Mathf.Max(Ui(240f), parentW - side * 2f);
            float height = Mathf.Max(Ui(140f), parentH - top - bottom);

            panel.HorizontalAlignment = HorizontalAlignment.None;
            panel.VerticalAlignment = VerticalAlignment.None;
            panel.Position = new Vector2(side, top);
            panel.Size = new Vector2(width, height);
            panel.BackgroundColor = CardBg;
            panel.Outline.Enabled = true;
            panel.Outline.Color = EdgeWhisper;

            if (titleLabel != null)
            {
                titleLabel.Position = new Vector2(Ui(14f), Ui(10f));
                titleLabel.Size = new Vector2(width - Ui(78f), Ui(22f));
                titleLabel.TextScale = Ts(1.05f);
                ModernUiFonts.ApplyHeader(titleLabel);
            }
            if (subtitleLabel != null)
            {
                // Sit below the taller Fold title block — never overlap Petrock glyphs.
                subtitleLabel.Position = new Vector2(Ui(14f), Ui(36f));
                subtitleLabel.Size = new Vector2(width - Ui(28f), Ui(16f));
                subtitleLabel.MaxWidth = Mathf.Max(40, (int)(width - Ui(28f)));
                subtitleLabel.TextScale = Ts(0.62f);
                ModernUiFonts.ApplyBody(subtitleLabel);
            }
            if (closeBtn != null)
            {
                // v6: Close 148×50 with centered label.
                float closeW = Ui(74f);
                float closeH = Ui(25f);
                closeBtn.Position = new Vector2(width - closeW - Ui(14f), Ui(8f));
                closeBtn.Size = new Vector2(closeW, closeH);
                closeBtn.Label.TextScale = Ts(0.58f);
                closeBtn.Label.HorizontalAlignment = HorizontalAlignment.Center;
                closeBtn.Label.VerticalAlignment = VerticalAlignment.Middle;
                ModernUiFonts.ApplyBody(closeBtn);
            }

            float gap = Ui(10f);
            float tabW = (width - Ui(28f) - gap * 3f) / 4f;
            float tabY = Ui(56f);
            float tabH = Ui(20f);
            for (int i = 0; i < TabCount; i++)
            {
                float x = Ui(14f) + i * (tabW + gap);
                if (tabButtons[i] != null)
                {
                    tabButtons[i].Position = new Vector2(x, tabY);
                    tabButtons[i].Size = new Vector2(tabW, tabH);
                    tabButtons[i].Label.TextScale = Ts(0.82f);
                    ModernUiFonts.ApplyHeader(tabButtons[i]);
                }
                if (tabUnderlines[i] != null)
                {
                    tabUnderlines[i].Position = new Vector2(x + Ui(6f), tabY + tabH - Ui(1.5f));
                    tabUnderlines[i].Size = new Vector2(Mathf.Max(Ui(12f), tabW - Ui(12f)), Mathf.Max(2f, Ui(2f)));
                }
            }

            float contentTop = Ui(82f);
            float contentBottom = height - Ui(18f);
            float contentH = Mathf.Max(Ui(80f), contentBottom - contentTop);
            float leftW = Mathf.Floor(width * 0.44f);
            float rightW = width - leftW - Ui(28f);

            if (leftColumn != null)
            {
                leftColumn.Position = new Vector2(Ui(12f), contentTop);
                leftColumn.Size = new Vector2(leftW, contentH);
                leftColumn.BackgroundColor = ColumnBg;
                leftColumn.Outline.Enabled = false;
            }

            float leftPad = Ui(8f);
            if (pageLabel != null)
            {
                pageLabel.Position = new Vector2(leftPad, Ui(4f));
                pageLabel.Size = new Vector2(leftW - Ui(18f) - leftPad, Ui(12f));
                pageLabel.TextScale = Ts(0.82f);
                ModernUiFonts.ApplyHeader(pageLabel);
            }

            // pageLabel is unused (count lives on the tab) — list starts at the top of the column.
            float listTop = Ui(6f);
            if (listHost != null)
            {
                listHost.Position = new Vector2(0f, listTop);
                listHost.Size = new Vector2(leftW - Ui(8f), contentH - listTop);
            }
            if (listScrollTrack != null)
            {
                listScrollTrack.Position = new Vector2(leftW - Ui(6f), listTop);
                listScrollTrack.Size = new Vector2(DetailScrollBarW, contentH - listTop);
            }
            if (listScrollThumb != null)
            {
                listScrollThumb.Position = new Vector2(leftW - Ui(6f), listTop);
                listScrollThumb.Size = new Vector2(DetailScrollBarW, Ui(16f));
            }

            MaxVisibleRows = Mathf.Max(5, Mathf.FloorToInt((contentH - listTop - Ui(4f)) / ListRowPitch));

            if (detailPanel != null)
            {
                detailPanel.Position = new Vector2(Ui(16f) + leftW, contentTop);
                detailPanel.Size = new Vector2(rightW, contentH);
                detailPanel.BackgroundColor = DetailBg;
                detailPanel.Outline.Enabled = false;
            }
            detailPanelW = rightW;
            detailPanelH = contentH;

            if (finishedToggleBtn != null)
            {
                finishedToggleBtn.Position = new Vector2(rightW - Ui(96f), Ui(4f));
                finishedToggleBtn.Size = new Vector2(Ui(88f), Ui(14f));
                finishedToggleBtn.Label.TextScale = Ts(0.72f);
                ModernUiFonts.ApplyBody(finishedToggleBtn);
            }

            // v6: action buttons 54 px tall; reserve >= 22 px clear gap above for R-Stick Scroll.
            float btnH = Ui(27f);
            float btnW = (rightW - DetailPadX * 2f - Ui(9f)) * 0.5f;
            float btnY = contentH - btnH - Ui(8f);
            if (primaryActionBtn != null)
            {
                primaryActionBtn.Position = new Vector2(DetailPadX, btnY);
                primaryActionBtn.Size = new Vector2(btnW, btnH);
                primaryActionBtn.Label.TextScale = Ts(0.76f);
                ModernUiFonts.ApplyBody(primaryActionBtn);
            }
            if (secondaryActionBtn != null)
            {
                secondaryActionBtn.Position = new Vector2(DetailPadX + Ui(6f) + btnW, btnY);
                secondaryActionBtn.Size = new Vector2(btnW, btnH);
                secondaryActionBtn.Label.TextScale = Ts(0.76f);
                ModernUiFonts.ApplyBody(secondaryActionBtn);
            }

            if (footerLabel != null)
            {
                footerLabel.Position = new Vector2(Ui(14f), height - Ui(14f));
                footerLabel.Size = new Vector2(width - Ui(28f), Ui(12f));
                footerLabel.TextScale = Ts(0.72f);
                ModernUiFonts.ApplyBody(footerLabel);
            }

            lastParentW = parentW;
            lastParentH = parentH;
            if (detailPanel != null)
                RelayoutDetailContent(rightW, contentH);
        }

        void EnsureParentPanelChromeLayout()
        {
            if (!chromeBuilt || ParentPanel == null)
                return;
            float parentW = ParentPanel.Size.x;
            float parentH = ParentPanel.Size.y;
            float previousScale = uiScale;
            ResolveUiScale();
            if (Mathf.Abs(parentW - lastParentW) < 0.5f
                && Mathf.Abs(parentH - lastParentH) < 0.5f
                && Mathf.Abs(uiScale - previousScale) < 0.05f)
                return;
            ApplyParentPanelChromeLayout();
            RebuildListRows();
        }

        TextLabel MakeHeaderLabel(Panel parent, Vector2 pos, string text, Color color, float scale)
        {
            TextLabel label = ModernMenuStyle.Label(parent, pos, text, color, Ts(scale));
            ModernUiFonts.ApplyHeader(label);
            return label;
        }

        TextLabel MakeBodyLabel(Panel parent, Vector2 pos, string text, Color color, float scale)
        {
            TextLabel label = ModernMenuStyle.Label(parent, pos, text, color, Ts(scale));
            ModernUiFonts.ApplyBody(label);
            return label;
        }

        Button MakeFlatButton(Panel parent, Rect rect, string text, Color bg)
        {
            Button button = ModernMenuStyle.MakeButton(parent, rect, text, bg);
            button.Outline.Enabled = false;
            button.BackgroundColor = bg;
            ModernUiFonts.ApplyBody(button);
            button.Label.TextScale = Ts(0.76f);
            return button;
        }

        void ApplyPanelClip(Panel child)
        {
            if (child == null || detailViewportPanel == null)
                return;
            child.RestrictedRenderAreaCoordinateType = BaseScreenComponent.RestrictedRenderArea_CoordinateType.CustomParent;
            child.RestrictedRenderAreaCustomParent = detailViewportPanel;
        }

        void ApplyDetailLabelClip(TextLabel label)
        {
            if (label == null || detailViewportPanel == null)
                return;
            label.RestrictedRenderAreaCoordinateType = BaseScreenComponent.RestrictedRenderArea_CoordinateType.CustomParent;
            label.RestrictedRenderAreaCustomParent = detailViewportPanel;
        }

        void LayoutDetailLabels(float rightW, float panelH)
        {
            RelayoutDetailContent(rightW, panelH);
        }

        /// <summary>
        /// Stack detail sections from measured wrapped text heights. Body / objective / status
        /// scroll inside the clipped middle viewport when content overflows (Right Stick / drag / wheel).
        /// Header title/meta/stage and action buttons stay pinned.
        /// Builds paragraph labels once from source text fields; scroll ticks only reposition.
        /// </summary>
        void RelayoutDetailContent(float rightW = -1f, float panelH = -1f)
        {
            if (detailPanel == null)
                return;
            if (rightW <= 0f)
                rightW = detailPanelW > 0f ? detailPanelW : detailPanel.Size.x;
            if (panelH <= 0f)
                panelH = detailPanelH > 0f ? detailPanelH : detailPanel.Size.y;

            // Capture freshly assigned label text into durable source fields (never wipe these
            // during scroll — that was the vanishing-description bug).
            CaptureDetailSourceTexts();

            float sectionGap = Ui(6f);
            int wrapW = Mathf.Max(40, (int)(rightW - DetailPadX * 2f - DetailScrollBarW - 2f));
            float contentW = Mathf.Max(40f, rightW - DetailPadX * 2f - DetailScrollBarW - 2f);
            float fullContentW = rightW - DetailPadX * 2f;
            float btnH = Ui(22f);
            float btnW = (fullContentW - Ui(6f)) * 0.5f;
            float btnY = panelH - btnH - Ui(8f);

            if (primaryActionBtn != null)
            {
                primaryActionBtn.Position = new Vector2(DetailPadX, btnY);
                primaryActionBtn.Size = new Vector2(btnW, btnH);
            }
            if (secondaryActionBtn != null)
            {
                secondaryActionBtn.Position = new Vector2(DetailPadX + Ui(6f) + btnW, btnY);
                secondaryActionBtn.Size = new Vector2(btnW, btnH);
            }

            // Pinned header: title → meta → stage (never scrolls).
            float headerCursorY = Ui(8f);
            if (detailTitleLabel != null)
            {
                detailTitleLabel.Position = new Vector2(DetailPadX, headerCursorY);
                detailTitleLabel.TextScale = Ts(1.05f);
                ModernUiFonts.ApplyHeader(detailTitleLabel);
                detailTitleLabel.MaxWidth = wrapW;
                detailTitleLabel.WrapText = true;
                detailTitleLabel.WrapWords = true;
                detailTitleLabel.RefreshLayout();
                float titleH = Mathf.Max(Ui(12f), detailTitleLabel.TextHeight);
                detailTitleLabel.Size = new Vector2(fullContentW, titleH);
                headerCursorY += titleH + Ui(4f);
            }
            if (detailMetaLabel != null)
            {
                float trackedBadgeW = Ui(52f);
                float trackedBadgeH = Ui(12f);
                float trackedBadgeGap = Ui(4f);
                bool showTracked = detailTrackedVisible && detailTrackedBadge != null;
                bool hasMeta = !string.IsNullOrEmpty(detailMetaLabel.Text);
                float pillPadX = Ui(8f);
                float metaAvailW = showTracked
                    ? Mathf.Max(24f, fullContentW - trackedBadgeW - trackedBadgeGap)
                    : fullContentW;

                detailMetaLabel.TextScale = Ts(0.72f);
                ModernUiFonts.ApplyBody(detailMetaLabel);
                detailMetaLabel.MaxWidth = Mathf.Max(20, (int)(metaAvailW - pillPadX * 2f));
                detailMetaLabel.RefreshLayout();
                float metaH = Mathf.Max(Ui(12f), detailMetaLabel.TextHeight + Ui(4f));
                if (showTracked)
                    metaH = Mathf.Max(metaH, trackedBadgeH);

                float pillW = hasMeta
                    ? Mathf.Min(metaAvailW, Mathf.Max(Ui(36f), detailMetaLabel.TextWidth + pillPadX * 2f))
                    : 0f;
                if (detailStatusPill != null)
                {
                    detailStatusPill.Enabled = hasMeta;
                    if (hasMeta)
                    {
                        detailStatusPill.Position = new Vector2(DetailPadX, headerCursorY);
                        detailStatusPill.Size = new Vector2(pillW, metaH);
                        detailStatusPill.BackgroundColor = StatusPillBg;
                        detailStatusPill.Outline.Enabled = false;
                    }
                }
                detailMetaLabel.Enabled = hasMeta;
                detailMetaLabel.Position = new Vector2(DetailPadX + pillPadX, headerCursorY + Ui(1f));
                detailMetaLabel.Size = new Vector2(Mathf.Max(Ui(20f), pillW - pillPadX * 2f), metaH);

                if (detailTrackedBadge != null)
                {
                    detailTrackedBadge.Enabled = showTracked;
                    if (showTracked)
                    {
                        detailTrackedBadge.Position = new Vector2(
                            rightW - DetailPadX - trackedBadgeW,
                            headerCursorY + Mathf.Max(0f, (metaH - trackedBadgeH) * 0.5f));
                        detailTrackedBadge.Size = new Vector2(trackedBadgeW, trackedBadgeH);
                        detailTrackedBadge.BackgroundColor = TrackedBadgeBg;
                        if (detailTrackedBadge.Outline != null)
                            detailTrackedBadge.Outline.Enabled = false;
                        if (detailTrackedBadgeLabel != null)
                        {
                            detailTrackedBadgeLabel.Text = "TRACKED";
                            detailTrackedBadgeLabel.TextColor = TrackedBadgeText;
                            detailTrackedBadgeLabel.TextScale = Ts(0.58f);
                            ModernUiFonts.ApplyHeader(detailTrackedBadgeLabel);
                        }
                    }
                }

                headerCursorY += metaH + Ui(6f);
            }
            else if (detailTrackedBadge != null)
            {
                detailTrackedBadge.Enabled = false;
            }
            if (detailStageLabel != null)
            {
                bool hasStage = !string.IsNullOrEmpty(detailStageLabel.Text);
                detailStageLabel.Enabled = hasStage;
                if (hasStage)
                {
                    detailStageLabel.Position = new Vector2(DetailPadX, headerCursorY);
                    detailStageLabel.TextScale = Ts(0.78f);
                    ModernUiFonts.ApplyBody(detailStageLabel);
                    detailStageLabel.MaxWidth = wrapW;
                    detailStageLabel.WrapText = true;
                    detailStageLabel.WrapWords = true;
                    detailStageLabel.RefreshLayout();
                    float stageH = Mathf.Max(Ui(10f), detailStageLabel.TextHeight);
                    detailStageLabel.Size = new Vector2(fullContentW, stageH);
                    headerCursorY += stageH + sectionGap;
                }
            }
            if (detailVenueLabel != null)
            {
                bool hasVenue = !string.IsNullOrEmpty(detailVenueLabel.Text);
                detailVenueLabel.Enabled = hasVenue;
                if (hasVenue)
                {
                    detailVenueLabel.Position = new Vector2(DetailPadX, headerCursorY);
                    detailVenueLabel.TextScale = Ts(0.78f);
                    ModernUiFonts.ApplyBody(detailVenueLabel);
                    detailVenueLabel.TextColor = ReadyGold;
                    detailVenueLabel.MaxWidth = wrapW;
                    detailVenueLabel.WrapText = true;
                    detailVenueLabel.WrapWords = true;
                    detailVenueLabel.RefreshLayout();
                    float venueH = Mathf.Max(Ui(10f), detailVenueLabel.TextHeight);
                    detailVenueLabel.Size = new Vector2(fullContentW, venueH);
                    headerCursorY += venueH + sectionGap;
                }
            }
            if (detailContractStakesLabel != null)
            {
                bool hasStakes = !string.IsNullOrEmpty(detailContractStakesLabel.Text);
                detailContractStakesLabel.Enabled = hasStakes;
                if (hasStakes)
                {
                    detailContractStakesLabel.Position = new Vector2(DetailPadX, headerCursorY);
                    detailContractStakesLabel.TextScale = Ts(0.92f);
                    ModernUiFonts.ApplyBody(detailContractStakesLabel);
                    detailContractStakesLabel.TextColor = new Color(0.96f, 0.88f, 0.62f);
                    detailContractStakesLabel.MaxWidth = wrapW;
                    detailContractStakesLabel.WrapText = true;
                    detailContractStakesLabel.WrapWords = true;
                    detailContractStakesLabel.RefreshLayout();
                    float stakesH = Mathf.Max(Ui(10f), detailContractStakesLabel.TextHeight);
                    detailContractStakesLabel.Size = new Vector2(fullContentW, stakesH);
                    headerCursorY += stakesH + sectionGap;
                }
            }

            detailViewportTop = headerCursorY;
            // v6: >= 22 px clear vertical gap between R-Stick Scroll and action buttons.
            float hintReserve = Ui(28f);

            // Measure pinned status first so the clipped viewport never slices it in half.
            float statusH = MeasurePinnedStatusHeight(wrapW, contentW);
            float statusReserve = statusH > 0.5f ? statusH + 4f : 0f;

            detailViewportBottom = btnY - hintReserve - statusReserve - 2f;
            float viewportH = Mathf.Max(12f, detailViewportBottom - detailViewportTop);

            if (detailViewportPanel != null)
            {
                detailViewportPanel.Position = new Vector2(DetailPadX, detailViewportTop);
                detailViewportPanel.Size = new Vector2(contentW, viewportH);
            }

            // Measure from durable source text (not from labels that may be disabled for multi-para).
            ClearDetailBodyParagraphs();
            cachedDetailScrollItems.Clear();
            MeasureScrollableDetail(wrapW, contentW, cachedDetailScrollItems);

            detailContentHeight = 0f;
            for (int i = 0; i < cachedDetailScrollItems.Count; i++)
                detailContentHeight += cachedDetailScrollItems[i].Height
                    + (i + 1 < cachedDetailScrollItems.Count ? sectionGap : 0f);

            detailCanScroll = detailContentHeight > viewportH + 1f;
            float maxScroll = Mathf.Max(0f, detailContentHeight - viewportH);
            detailScrollY = Mathf.Clamp(detailScrollY, 0f, maxScroll);

            // Build paragraph labels ONCE (not every scroll tick).
            BuildDetailScrollLabels(wrapW, contentW);
            ApplyDetailScrollPositions(sectionGap, wrapW, contentW);

            LayoutPinnedStatusLine(wrapW, contentW, statusH, btnY, hintReserve);

            if (detailScrollHintLabel != null)
            {
                detailScrollHintLabel.Position = new Vector2(DetailPadX, btnY - Ui(10f));
                detailScrollHintLabel.Size = new Vector2(fullContentW, Ui(8f));
                detailScrollHintLabel.TextScale = Ts(0.64f);
                ModernUiFonts.ApplyBody(detailScrollHintLabel);
            }
            UpdateDetailScrollChrome(viewportH, maxScroll, btnY);
        }

        /// <summary>
        /// Pull source text from labels when they hold freshly assigned content.
        /// Never overwrite a non-empty source with an empty label (multi-para path disables body).
        /// </summary>
        void CaptureDetailSourceTexts()
        {
            if (detailBodyLabel != null
                && detailBodyLabel.Enabled
                && !string.IsNullOrEmpty(detailBodyLabel.Text))
            {
                currentDetailBodyText = detailBodyLabel.Text;
            }
            if (detailObjectiveLabel != null)
                currentDetailObjectiveText = detailObjectiveLabel.Text ?? string.Empty;
            if (detailStatusLine != null)
                currentDetailStatusText = detailStatusLine.Text ?? string.Empty;
        }

        void BuildDetailScrollLabels(int wrapW, float contentW)
        {
            Panel host = detailViewportPanel != null ? detailViewportPanel : detailPanel;
            if (host == null)
                return;

            bool hasBodySingle = false;
            bool hasObjective = false;

            for (int i = 0; i < cachedDetailScrollItems.Count; i++)
            {
                ScrollItem item = cachedDetailScrollItems[i];
                if (item.Kind == ScrollItemKind.BodyParagraph)
                {
                    TextLabel paraLabel = MakeBodyLabel(
                        host,
                        new Vector2(0f, 0f),
                        item.Text,
                        ModernMenuStyle.BodyText,
                        1.02f);
                    paraLabel.Size = new Vector2(contentW, item.Height);
                    paraLabel.MaxWidth = wrapW;
                    paraLabel.WrapText = true;
                    paraLabel.WrapWords = true;
                    paraLabel.HorizontalAlignment = HorizontalAlignment.None;
                    ApplyDetailLabelClip(paraLabel);
                    detailBodyParagraphLabels.Add(paraLabel);
                }
                else if (item.Kind == ScrollItemKind.BodySingle)
                {
                    hasBodySingle = true;
                    if (detailBodyLabel != null)
                    {
                        detailBodyLabel.Text = item.Text;
                        detailBodyLabel.TextScale = Ts(1.02f);
                        ModernUiFonts.ApplyBody(detailBodyLabel);
                        detailBodyLabel.MaxWidth = wrapW;
                        detailBodyLabel.WrapText = true;
                        detailBodyLabel.WrapWords = true;
                        detailBodyLabel.Size = new Vector2(contentW, item.Height);
                        ApplyDetailLabelClip(detailBodyLabel);
                    }
                }
                else if (item.Kind == ScrollItemKind.Objective)
                {
                    hasObjective = true;
                    if (detailObjectiveLabel != null)
                    {
                        detailObjectiveLabel.Text = item.Text;
                        detailObjectiveLabel.TextScale = Ts(0.92f);
                        ModernUiFonts.ApplyBody(detailObjectiveLabel);
                        detailObjectiveLabel.MaxWidth = Mathf.Max(20, wrapW - (int)Ui(10f));
                        detailObjectiveLabel.WrapText = true;
                        detailObjectiveLabel.WrapWords = true;
                        detailObjectiveLabel.Size = new Vector2(contentW, item.Height);
                        ApplyDetailLabelClip(detailObjectiveLabel);
                    }
                }
            }

            if (detailBodyLabel != null && !hasBodySingle)
                detailBodyLabel.Enabled = false;
            if (detailObjectiveLabel != null && !hasObjective)
                detailObjectiveLabel.Enabled = false;
            SetObjectiveChromeVisible(hasObjective);
        }

        void SetObjectiveChromeVisible(bool visible)
        {
            if (detailObjectiveHeader != null)
                detailObjectiveHeader.Enabled = visible;
            if (detailObjectiveStrip != null)
                detailObjectiveStrip.Enabled = visible;
            if (detailObjectiveAccent != null)
                detailObjectiveAccent.Enabled = visible;
        }

        /// <summary>
        /// Reposition existing scroll child labels from detailScrollY. Zero allocations.
        /// </summary>
        void ApplyDetailScrollPositions(float sectionGap = -1f, int wrapW = -1, float contentW = -1f)
        {
            if (sectionGap < 0f)
                sectionGap = Ui(6f);
            float viewportH = Mathf.Max(12f, detailViewportBottom - detailViewportTop);
            float maxScroll = Mathf.Max(0f, detailContentHeight - viewportH);
            detailScrollY = Mathf.Clamp(detailScrollY, 0f, maxScroll);

            if (wrapW <= 0)
            {
                float rightW = detailPanelW > 0f ? detailPanelW : (detailPanel != null ? detailPanel.Size.x : 160f);
                wrapW = Mathf.Max(40, (int)(rightW - DetailPadX * 2f - DetailScrollBarW - 2f));
                contentW = Mathf.Max(40f, rightW - DetailPadX * 2f - DetailScrollBarW - 2f);
            }

            float contentCursorY = -detailScrollY;
            int paraIndex = 0;
            for (int i = 0; i < cachedDetailScrollItems.Count; i++)
            {
                ScrollItem item = cachedDetailScrollItems[i];
                float itemTop = contentCursorY;

                if (item.Kind == ScrollItemKind.BodySingle && detailBodyLabel != null)
                {
                    detailBodyLabel.Enabled = true;
                    detailBodyLabel.Position = new Vector2(0f, itemTop);
                    detailBodyLabel.Size = new Vector2(contentW, item.Height);
                }
                else if (item.Kind == ScrollItemKind.BodyParagraph)
                {
                    if (paraIndex < detailBodyParagraphLabels.Count && detailBodyParagraphLabels[paraIndex] != null)
                    {
                        TextLabel para = detailBodyParagraphLabels[paraIndex];
                        para.Enabled = true;
                        para.Position = new Vector2(0f, itemTop);
                        para.Size = new Vector2(contentW, item.Height);
                    }
                    paraIndex++;
                }
                else if (item.Kind == ScrollItemKind.Objective && detailObjectiveLabel != null)
                {
                    // Header + body stacked with explicit reserve so Fold glyphs never overlap.
                    float headerH = Ui(16f);
                    float accentW = Mathf.Max(3f, Ui(3.5f));
                    float inset = accentW + Ui(8f);
                    float bodyH = Mathf.Max(Ui(12f), item.Height - headerH - Ui(4f));
                    detailObjectiveLabel.Enabled = true;
                    detailObjectiveLabel.Position = new Vector2(inset, itemTop + headerH);
                    detailObjectiveLabel.Size = new Vector2(Mathf.Max(20f, contentW - inset), bodyH);
                    if (detailObjectiveStrip != null)
                    {
                        detailObjectiveStrip.Enabled = true;
                        detailObjectiveStrip.Position = new Vector2(0f, itemTop);
                        detailObjectiveStrip.Size = new Vector2(contentW, item.Height);
                    }
                    if (detailObjectiveAccent != null)
                    {
                        detailObjectiveAccent.Enabled = true;
                        detailObjectiveAccent.Position = new Vector2(0f, itemTop);
                        detailObjectiveAccent.Size = new Vector2(accentW, item.Height);
                    }
                    if (detailObjectiveHeader != null)
                    {
                        detailObjectiveHeader.Enabled = true;
                        detailObjectiveHeader.Text = "CURRENT OBJECTIVE";
                        detailObjectiveHeader.TextScale = Ts(0.70f);
                        ModernUiFonts.ApplyHeader(detailObjectiveHeader);
                        detailObjectiveHeader.Position = new Vector2(inset, itemTop + Ui(2f));
                        detailObjectiveHeader.Size = new Vector2(Mathf.Max(20f, contentW - inset), headerH - Ui(2f));
                    }
                }

                contentCursorY += item.Height + sectionGap;
            }

            float btnH = Ui(18f);
            UpdateDetailScrollChrome(viewportH, maxScroll, detailPanelH > 0f ? detailPanelH - btnH - Ui(6f) : Ui(140f));
        }

        void UpdateDetailScrollChrome(float viewportH, float maxScroll, float btnY)
        {
            bool show = detailCanScroll;

            if (detailScrollTrack != null && detailViewportPanel != null)
            {
                detailScrollTrack.Enabled = show;
                detailScrollTrack.Position = new Vector2(
                    detailViewportPanel.Position.x + detailViewportPanel.Size.x + Ui(1.5f),
                    detailViewportPanel.Position.y);
                detailScrollTrack.Size = new Vector2(DetailScrollBarW, viewportH);
            }

            if (detailScrollThumb != null && detailScrollTrack != null && detailScrollTrack.Enabled)
            {
                float trackH = detailScrollTrack.Size.y;
                float thumbH = Mathf.Clamp(
                    trackH * (viewportH / Mathf.Max(viewportH, detailContentHeight)),
                    Ui(8f),
                    trackH);
                float travel = Mathf.Max(0f, trackH - thumbH);
                float thumbYOff = maxScroll > 0.01f ? (detailScrollY / maxScroll) * travel : 0f;
                detailScrollThumb.Enabled = true;
                detailScrollThumb.Position = new Vector2(
                    detailScrollTrack.Position.x,
                    detailScrollTrack.Position.y + thumbYOff);
                detailScrollThumb.Size = new Vector2(DetailScrollBarW, thumbH);
            }
            else if (detailScrollThumb != null)
            {
                detailScrollThumb.Enabled = false;
            }

            // Intentionally no "^"/"v" glyph arrows — track + gold thumb only.

            if (detailScrollHintLabel != null)
            {
                // Keep hint above action buttons with crisp vertical gap (never crowds TRAVEL MAP).
                detailScrollHintLabel.Position = new Vector2(DetailPadX, btnY - Ui(22f));
                if (show)
                {
                    detailScrollHintLabel.Enabled = true;
                    detailScrollHintLabel.Text = "R-Stick Scroll";
                }
                else
                {
                    detailScrollHintLabel.Enabled = false;
                    detailScrollHintLabel.Text = string.Empty;
                }
            }
        }

        enum ScrollItemKind { BodySingle, BodyParagraph, Objective, Status }

        struct ScrollItem
        {
            public ScrollItemKind Kind;
            public string Text;
            public float Height;
        }

        void MeasureScrollableDetail(int wrapW, float contentW, List<ScrollItem> dest)
        {
            string bodyText = currentDetailBodyText ?? string.Empty;
            if (!string.IsNullOrEmpty(bodyText))
            {
                if (bodyText.IndexOf('\n') >= 0)
                {
                    string[] paragraphs = bodyText.Split(new[] { '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
                    for (int i = 0; i < paragraphs.Length; i++)
                    {
                        string para = paragraphs[i].Trim();
                        if (string.IsNullOrEmpty(para))
                            continue;
                        float h = MeasureLabelHeight(para, wrapW, contentW, Ts(1.02f), Ui(10f));
                        dest.Add(new ScrollItem { Kind = ScrollItemKind.BodyParagraph, Text = para, Height = h });
                    }
                }
                else
                {
                    if (detailBodyLabel != null)
                    {
                        detailBodyLabel.Text = bodyText;
                        detailBodyLabel.TextScale = Ts(1.02f);
                        ModernUiFonts.ApplyBody(detailBodyLabel);
                        detailBodyLabel.MaxWidth = wrapW;
                        detailBodyLabel.WrapText = true;
                        detailBodyLabel.WrapWords = true;
                        detailBodyLabel.RefreshLayout();
                        float h = Mathf.Max(Ui(12f), detailBodyLabel.TextHeight);
                        dest.Add(new ScrollItem { Kind = ScrollItemKind.BodySingle, Text = bodyText, Height = h });
                    }
                    else
                    {
                        float h = MeasureLabelHeight(bodyText, wrapW, contentW, Ts(1.02f), Ui(12f));
                        dest.Add(new ScrollItem { Kind = ScrollItemKind.BodySingle, Text = bodyText, Height = h });
                    }
                }
            }

            string objectiveText = currentDetailObjectiveText ?? string.Empty;
            if (!string.IsNullOrEmpty(objectiveText))
            {
                objectiveText = NormalizeDetailBody(objectiveText);
                currentDetailObjectiveText = objectiveText;
                float objH;
                if (detailObjectiveLabel != null)
                {
                    detailObjectiveLabel.Text = objectiveText;
                    detailObjectiveLabel.TextScale = Ts(0.92f);
                    ModernUiFonts.ApplyBody(detailObjectiveLabel);
                    detailObjectiveLabel.MaxWidth = Mathf.Max(20, wrapW - (int)Ui(10f));
                    detailObjectiveLabel.WrapText = true;
                    detailObjectiveLabel.WrapWords = true;
                    detailObjectiveLabel.RefreshLayout();
                    // Header reserve (CURRENT OBJECTIVE) + body + padding — no overlap at Fold scale.
                    objH = Mathf.Max(Ui(36f), Ui(16f) + detailObjectiveLabel.TextHeight + Ui(10f));
                }
                else
                {
                    objH = MeasureLabelHeight(objectiveText, wrapW, contentW, Ts(0.92f), Ui(14f)) + Ui(26f);
                }
                dest.Add(new ScrollItem { Kind = ScrollItemKind.Objective, Text = objectiveText, Height = objH });
            }

            // Status is pinned outside the clipped viewport — never part of scroll content.
        }

        float MeasurePinnedStatusHeight(int wrapW, float contentW)
        {
            string statusText = currentDetailStatusText ?? string.Empty;
            if (string.IsNullOrEmpty(statusText) || detailStatusLine == null)
                return 0f;

            detailStatusLine.Text = statusText;
            detailStatusLine.TextScale = Ts(0.72f);
            ModernUiFonts.ApplyBody(detailStatusLine);
            detailStatusLine.MaxWidth = wrapW;
            detailStatusLine.WrapText = true;
            detailStatusLine.WrapWords = true;
            detailStatusLine.Size = new Vector2(contentW, Ui(40f));
            detailStatusLine.RefreshLayout();
            return Mathf.Max(Ui(10f), detailStatusLine.TextHeight + Ui(2f));
        }

        void LayoutPinnedStatusLine(int wrapW, float contentW, float statusH, float btnY, float hintReserve)
        {
            if (detailStatusLine == null)
                return;

            string statusText = currentDetailStatusText ?? string.Empty;
            if (string.IsNullOrEmpty(statusText) || statusH < 0.5f)
            {
                detailStatusLine.Enabled = false;
                return;
            }

            // Sit cleanly between the clipped viewport and the scroll hint / action row.
            float statusY = btnY - hintReserve - statusH;
            if (detailViewportPanel != null)
                statusY = Mathf.Max(statusY, detailViewportPanel.Position.y + detailViewportPanel.Size.y + 2f);

            detailStatusLine.Enabled = true;
            detailStatusLine.Text = statusText;
            detailStatusLine.TextScale = Ts(0.72f);
            ModernUiFonts.ApplyBody(detailStatusLine);
            detailStatusLine.MaxWidth = wrapW;
            detailStatusLine.WrapText = true;
            detailStatusLine.WrapWords = true;
            detailStatusLine.Position = new Vector2(DetailPadX, statusY);
            detailStatusLine.Size = new Vector2(contentW, statusH);
            detailStatusLine.RefreshLayout();
        }

        float MeasureLabelHeight(string text, int wrapW, float contentW, float scale, float minH)
        {
            Panel host = detailPanel != null ? detailPanel : detailViewportPanel;
            if (host == null)
                return minH;
            // Temporary measure label — removed immediately after reading TextHeight.
            TextLabel probe = MakeBodyLabel(
                host,
                new Vector2(-1000f, -1000f),
                text,
                ModernMenuStyle.BodyText,
                scale / Mathf.Max(0.01f, uiScale));
            probe.TextScale = scale;
            probe.Size = new Vector2(contentW, Ui(200f));
            probe.MaxWidth = wrapW;
            probe.WrapText = true;
            probe.WrapWords = true;
            probe.RefreshLayout();
            float h = Mathf.Max(minH, probe.TextHeight);
            host.Components.Remove(probe);
            return h;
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
            float viewportH = Mathf.Max(12f, detailViewportBottom - detailViewportTop);
            float maxScroll = Mathf.Max(0f, detailContentHeight - viewportH);
            float next = Mathf.Clamp(detailScrollY + delta, 0f, maxScroll);
            if (Mathf.Abs(next - detailScrollY) < 0.01f)
                return;
            detailScrollY = next;
            // Scroll ticks only reposition existing labels — never rebuild / reallocate.
            if (tab == Tab.Status)
                ApplyStatusScrollPositions();
            else
                ApplyDetailScrollPositions();
        }

        void UpdateDetailScrolling()
        {
            if (!detailCanScroll)
                return;

            // Right Stick Y — invert so up stick scrolls content up (reveal lower text).
            Vector2 rightStick = AndroidXboxGamepadAdapter.RightStick;
            if (Mathf.Abs(rightStick.y) > 0.25f)
                ScrollDetail(-rightStick.y * Ui(48f) * Time.unscaledDeltaTime);

            // Mouse wheel (editor / desktop testing).
            float wheel = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(wheel) > 0.01f)
                ScrollDetail(-wheel * Ui(40f));

            // Touch / mouse drag inside the clipped body viewport.
            // DFU Rectangle is top-down; Unity Input.mousePosition.y is bottom-up.
            Panel hitPanel = detailViewportPanel != null ? detailViewportPanel : detailPanel;
            if (hitPanel == null)
                return;
            Vector2 mouse = new Vector2(Input.mousePosition.x, AScreen.height - Input.mousePosition.y);
            if (Input.GetMouseButtonDown(0))
            {
                Rect screen = hitPanel.Rectangle;
                if (screen.Contains(mouse))
                {
                    detailDragging = true;
                    detailDragLast = mouse;
                }
            }
            else if (Input.GetMouseButton(0) && detailDragging)
            {
                float dy = mouse.y - detailDragLast.y;
                // ParentPanel local units are screen pixels (LocalScale 1).
                ScrollDetail(-dy);
                detailDragLast = mouse;
            }
            else if (Input.GetMouseButtonUp(0))
            {
                detailDragging = false;
            }
        }

        void ClearDetailBodyParagraphs()
        {
            Panel host = detailViewportPanel != null ? detailViewportPanel : detailPanel;
            for (int i = 0; i < detailBodyParagraphLabels.Count; i++)
            {
                if (detailBodyParagraphLabels[i] != null && host != null)
                    host.Components.Remove(detailBodyParagraphLabels[i]);
            }
            detailBodyParagraphLabels.Clear();
        }

        static bool IsControllerUiActive()
        {
            return GamepadMapInput.IsActive
                || (AndroidXboxGamepadAdapter.IsGamepadMode && !AndroidXboxGamepadAdapter.HasRecentTouchActivity);
        }

        void ApplyInlineActionVisibility()
        {
            bool controller = IsControllerUiActive();
            // Track / Local Board prompts already live on the bottom controller bar.
            if (secondaryActionBtn != null && secondaryIsTrackAction && secondaryAction != null)
                secondaryActionBtn.Enabled = !controller;
            if (primaryActionBtn != null && primaryIsLocalBoardAction && primaryAction != null)
                primaryActionBtn.Enabled = !controller;
        }

        /// <summary>
        /// TextLabel ignores single '\n' as a line break. Preserve paragraph breaks as a single
        /// '\n' so RelayoutDetailContent can split into separate paragraph labels; convert
        /// intra-paragraph newlines to spaces and collapse runs of spaces.
        /// </summary>
        static string NormalizeDetailBody(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            // Normalize line endings, then turn 2+ newlines into a paragraph marker.
            string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
            var sb = new StringBuilder(normalized.Length);
            int newlineRun = 0;
            for (int i = 0; i < normalized.Length; i++)
            {
                char ch = normalized[i];
                if (ch == '\n')
                {
                    newlineRun++;
                    continue;
                }
                if (newlineRun > 0)
                {
                    if (newlineRun >= 2)
                    {
                        // Paragraph break — keep a single newline for later split.
                        if (sb.Length > 0 && sb[sb.Length - 1] != '\n')
                            sb.Append('\n');
                    }
                    else
                    {
                        // Single newline inside a paragraph → one space.
                        if (sb.Length > 0 && sb[sb.Length - 1] != ' ' && sb[sb.Length - 1] != '\n')
                            sb.Append(' ');
                    }
                    newlineRun = 0;
                }
                if (ch == ' ')
                {
                    if (sb.Length == 0 || sb[sb.Length - 1] == ' ' || sb[sb.Length - 1] == '\n')
                        continue;
                    sb.Append(' ');
                    continue;
                }
                sb.Append(ch);
            }

            // Scrub failed clock/macro expansions that previously rendered as "Null left".
            string cleaned = sb.ToString().Trim();
            cleaned = cleaned.Replace("Null left", "No time limit");
            cleaned = cleaned.Replace("null left", "No time limit");
            cleaned = cleaned.Replace("Time: Null", "No time limit");
            cleaned = cleaned.Replace("Time: null", "No time limit");
            return cleaned;
        }

        public override void Update()
        {
            base.Update();
            EnsureParentPanelChromeLayout();
            EnsureControllerLegend();
            ApplyControllerLegendLayout();
            ApplyInlineActionVisibility();
            RefreshFooter();
            UpdateDetailScrolling();
            UpdateListScrolling();

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxLB))
            {
                tab = (Tab)(((int)tab + TabCount - 1) % TabCount);
                listOffset = 0;
                focusIndex = 0;
                selectedUnifiedIndex = -1;
                inlineStatus = string.Empty;
                lastLegendPromptText = null; // force legend refresh for tab-specific actions
                ResetDetailScroll();
                RebuildTab();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB))
            {
                tab = (Tab)(((int)tab + 1) % TabCount);
                listOffset = 0;
                focusIndex = 0;
                selectedUnifiedIndex = -1;
                inlineStatus = string.Empty;
                lastLegendPromptText = null;
                ResetDetailScroll();
                RebuildTab();
            }

            // LT/RT page the list except on Quests, where RT is bound to Show Done / Hide Done.
            if (listEntries.Count > MaxVisibleRows)
            {
                if (AndroidXboxGamepadAdapter.LeftTriggerDown)
                    ScrollList(-1);
                else if (tab != Tab.Quests && AndroidXboxGamepadAdapter.RightTriggerDown)
                    ScrollList(1);
            }

            int dy = 0;
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp)) dy = -1;
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown)) dy = 1;
            if (dy != 0 && listEntries.Count > 0)
            {
                int next = focusIndex + dy;
                if (next < 0)
                {
                    if (listOffset > 0)
                    {
                        listOffset--;
                        focusIndex = 0;
                        RebuildListRows();
                        SelectFocusedEntry();
                    }
                }
                else if (next >= listEntries.Count)
                {
                    // no wrap past end
                }
                else
                {
                    int visibleEnd = listOffset + MaxVisibleRows - 1;
                    if (next > visibleEnd && listOffset + MaxVisibleRows < listEntries.Count)
                    {
                        listOffset++;
                        focusIndex = next;
                        RebuildListRows();
                        SelectFocusedEntry();
                    }
                    else if (next < listOffset)
                    {
                        listOffset = next;
                        focusIndex = next;
                        RebuildListRows();
                        SelectFocusedEntry();
                    }
                    else
                    {
                        focusIndex = next;
                        RefreshListFocus();
                        SelectFocusedEntry();
                    }
                }
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxA);
                if (primaryActionBtn != null && primaryActionBtn.Enabled && primaryAction != null)
                    primaryAction();
                else
                    SelectFocusedEntry();
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxX))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxX);
                // Track/Untrack stays on X even when the touch secondary button is hidden in
                // controller mode (prompt lives on the bottom bar).
                if (secondaryAction != null
                    && (secondaryIsTrackAction
                        || (secondaryActionBtn != null && secondaryActionBtn.Enabled)))
                    secondaryAction();
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxY);
                if (tab == Tab.Contracts)
                    TryOpenLocalBoard();
                else if (tab == Tab.Quests)
                    OpenNotebookFromUtility();
            }

            // Y is Notebook on Quests; RT toggles Show Done / Hide Done (D-pad still scrolls).
            if (tab == Tab.Quests && AndroidXboxGamepadAdapter.RightTriggerDown)
            {
                ToggleFinishedQuests();
                lastLegendPromptText = null; // refresh [RT] Show Done / Hide Done label
            }

            // Hide top-right Close in controller mode — B already closes.
            if (closeBtn != null)
                closeBtn.Enabled = !IsControllerUiActive();
            RefreshFinishedToggleButton();
            RefreshScrollButtons();
        }

        void OpenNotebookFromUtility()
        {
            ShowNotebookUtilityDetail();
            DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiOpenNotebookWindow);
        }

        void ToggleFinishedQuests()
        {
            showFinishedQuests = !showFinishedQuests;
            inlineStatus = showFinishedQuests ? "Showing finished quests." : "Finished quests hidden.";
            RebuildTab();
        }

        void RefreshFinishedToggleButton()
        {
            if (finishedToggleBtn == null)
                return;
            bool onQuests = tab == Tab.Quests;
            // In controller mode the prompt lives on the bottom bar ([RT] Show Done); keep the
            // inline button for touch/mouse only so it does not compete with the letterbox.
            finishedToggleBtn.Enabled = onQuests && !IsControllerUiActive();
            if (!onQuests)
                return;
            finishedToggleBtn.Label.Text = showFinishedQuests ? "Hide Done" : "Show Done";
            finishedToggleBtn.BackgroundColor = showFinishedQuests
                ? new Color(0.28f, 0.22f, 0.08f, 0.85f)
                : new Color(0.12f, 0.14f, 0.18f, 0.55f);
            finishedToggleBtn.Outline.Enabled = false;
            finishedToggleBtn.Label.TextColor = showFinishedQuests ? GoldSoft : ModernMenuStyle.MutedText;
            ModernUiFonts.ApplyBody(finishedToggleBtn);
        }

        void ScrollList(int delta)
        {
            int maxOffset = Mathf.Max(0, listEntries.Count - MaxVisibleRows);
            int next = Mathf.Clamp(listOffset + delta, 0, maxOffset);
            if (next == listOffset)
                return;
            listOffset = next;
            if (focusIndex < listOffset)
                focusIndex = listOffset;
            if (focusIndex >= listOffset + MaxVisibleRows)
                focusIndex = listOffset + MaxVisibleRows - 1;
            RebuildListRows();
            SelectFocusedEntry();
        }

        void RefreshTabDescription()
        {
            if (subtitleLabel == null)
                return;
            switch (tab)
            {
                case Tab.Town:
                    subtitleLabel.Text = "Local news and leads for this town.";
                    break;
                case Tab.Status:
                    subtitleLabel.Text = "Region reputation, titles, and world progress.";
                    break;
                case Tab.Contracts:
                    subtitleLabel.Text = "Local Board in towns. Accepted contracts trackable anywhere.";
                    break;
                default:
                    subtitleLabel.Text = "Guild, main, and Chronicle arcs together.";
                    break;
            }
        }

        void RefreshTabCountLabels(int count = -1)
        {
            if (count < 0)
                count = CountContentEntries();
            string[] bases = { "Active", "Town", "Contracts", "Status" };
            for (int i = 0; i < TabCount; i++)
            {
                if (tabButtons[i] == null || tabButtons[i].Label == null)
                    continue;
                // Only the active list tab shows a count — avoids a stray "2" over the first row.
                if (i == (int)tab && (tab == Tab.Quests || tab == Tab.Contracts) && count >= 0)
                    tabButtons[i].Label.Text = string.Format("{0} ({1})", bases[i], count);
                else
                    tabButtons[i].Label.Text = bases[i];
            }
        }

        void RebuildTab(bool selectFocused = true)
        {
            for (int i = 0; i < TabCount; i++)
            {
                bool on = i == (int)tab;
                if (tabButtons[i] != null)
                {
                    tabButtons[i].BackgroundColor = Color.clear;
                    tabButtons[i].Outline.Enabled = false;
                    tabButtons[i].Label.TextColor = on ? GoldSoft : ModernMenuStyle.MutedText;
                    ModernUiFonts.ApplyHeader(tabButtons[i]);
                }
                if (tabUnderlines[i] != null)
                    tabUnderlines[i].Enabled = on;
            }

            RefreshTabDescription();
            listEntries.Clear();
            storyRows.Clear();
            unifiedRows.Clear();
            finishedVanillaQuests.Clear();
            selectedUnifiedIndex = -1;
            ClearDetail();
            RefreshFinishedToggleButton();

            switch (tab)
            {
                case Tab.Quests:
                    BuildQuestsEntries();
                    break;
                case Tab.Town:
                    BuildTownEntries();
                    break;
                case Tab.Status:
                    BuildStatusEntries();
                    break;
                case Tab.Contracts:
                    BuildContractEntries();
                    break;
            }

            if (listOffset >= listEntries.Count)
                listOffset = Mathf.Max(0, listEntries.Count - MaxVisibleRows);
            if (focusIndex >= listEntries.Count)
                focusIndex = Mathf.Max(0, listEntries.Count - 1);

            RebuildListRows();
            if (listEntries.Count > 0)
            {
                if (selectFocused)
                    SelectFocusedEntry();
            }
            else
                ShowEmptyDetail();
            RefreshFooter();
        }

        #region Quests tab

        void BuildQuestsEntries()
        {
            CollectUnifiedQuestRows();

            // Notebook opens via Y / bottom controller bar — no redundant top utility row.
            for (int i = 0; i < unifiedRows.Count; i++)
            {
                UnifiedRow row = unifiedRows[i];
                if (!showFinishedQuests && row.Completed)
                    continue;
                int captured = i;
                Color? color = null;
                if (row.Completed)
                    color = DoneSage;
                else if (row.StatusBadge == "Lead" || row.ObjectiveReady)
                    color = ReadyGold;
                else if (row.ObjectiveBlocked || row.Kind == UnifiedKind.VanillaActive || row.Kind == UnifiedKind.CustomActive)
                    color = ActiveBlue;

                ulong trackUid = 0;
                string trackArc = null;
                if (row.Kind == UnifiedKind.VanillaActive)
                    trackUid = row.VanillaUid;
                else if (row.Kind == UnifiedKind.CustomActive
                    && row.StoryIndex >= 0 && row.StoryIndex < storyRows.Count)
                    trackArc = storyRows[row.StoryIndex].ArcId;

                listEntries.Add(new ListEntry
                {
                    Id = row.Kind + "_" + i,
                    Label = row.Title,
                    StatusBadge = row.StatusBadge,
                    LabelColor = color,
                    TrackVanillaUid = trackUid,
                    TrackArcId = trackArc,
                    OnSelect = () =>
                    {
                        selectedUnifiedIndex = captured;
                        ShowUnifiedDetail(unifiedRows[captured]);
                    }
                });
            }
        }

        void CollectUnifiedQuestRows()
        {
            unifiedRows.Clear();
            storyRows.Clear();
            Debug.Log("[UnityVisualVerification] ModernChronicleWindow: CollectCustomStoryRows begin");
            CollectCustomStoryRows();
            Debug.Log("[UnityVisualVerification] ModernChronicleWindow: CollectCustomStoryRows done, storyRows=" + storyRows.Count);

            // CRITICAL: use HasInstance — QuestMachine.Instance auto-creates a GameObject and
            // runs Awake (table loads / log I/O) when none exists. In headless CI that path
            // main-thread hangs for hours after "Could not locate QuestMachine…", so NUnit
            // [Timeout] never fires. Only read vanilla quests when a real instance already exists.
            if (QuestMachine.HasInstance)
            {
                Debug.Log("[UnityVisualVerification] ModernChronicleWindow: QuestMachine present, reading active quests");
                ulong[] uids = QuestMachine.Instance.GetAllActiveQuests();
                if (uids != null)
                {
                    for (int i = 0; i < uids.Length; i++)
                    {
                        Quest quest = QuestMachine.Instance.GetQuest(uids[i]);
                        if (quest == null)
                            continue;
                        unifiedRows.Add(new UnifiedRow
                        {
                            Kind = UnifiedKind.VanillaActive,
                            VanillaUid = quest.UID,
                            Title = ResolveVanillaQuestTitle(quest),
                            StatusBadge = "Active",
                            Completed = false,
                        });
                    }
                }
            }
            else
            {
                Debug.Log("[UnityVisualVerification] ModernChronicleWindow: QuestMachine.HasInstance=false — skip vanilla (do not auto-create)");
            }

            for (int i = 0; i < storyRows.Count; i++)
            {
                StoryRow sr = storyRows[i];
                if (sr.Completed)
                    continue;
                unifiedRows.Add(new UnifiedRow
                {
                    Kind = UnifiedKind.CustomActive,
                    StoryIndex = i,
                    Title = sr.Title,
                    StatusBadge = sr.StatusBadge,
                    Completed = false,
                    ObjectiveReady = sr.ObjectiveReady,
                    ObjectiveBlocked = sr.ObjectiveBlocked,
                });
            }

            if (showFinishedQuests)
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerEntity != null)
                {
                    finishedVanillaQuests.Clear();
                    finishedVanillaQuests.AddRange(GameManager.Instance.PlayerEntity.Notebook.GetFinishedQuests());
                    for (int f = 0; f < finishedVanillaQuests.Count; f++)
                    {
                        string title = TokensFirstLineTitle(finishedVanillaQuests[f]);
                        unifiedRows.Add(new UnifiedRow
                        {
                            Kind = UnifiedKind.VanillaFinished,
                            FinishedNotebookIndex = f,
                            Title = title,
                            StatusBadge = "Done",
                            Completed = true,
                        });
                    }
                }

                for (int i = 0; i < storyRows.Count; i++)
                {
                    StoryRow sr = storyRows[i];
                    if (!sr.Completed)
                        continue;
                    unifiedRows.Add(new UnifiedRow
                    {
                        Kind = UnifiedKind.CustomFinished,
                        StoryIndex = i,
                        Title = sr.Title,
                        StatusBadge = "Done",
                        Completed = true,
                    });
                }
            }
        }

        void CollectCustomStoryRows()
        {
            storyRows.Clear();
            if (ModernQuestStateStore.Instance == null)
                return;

            for (int i = 0; i < ModernQuestCatalog.Arcs.Length; i++)
            {
                ModernQuestArc arc = ModernQuestCatalog.Arcs[i];
                var state = ModernQuestStateStore.Instance.GetOrCreateArc(arc.Id);

                // Unaccepted discovery leads (talk / omen / town news) stay locked until Accept.
                if (state.StageId == "locked" || string.IsNullOrEmpty(state.StageId))
                {
                    if (state.Completed)
                        continue;
                    if (!ModernQuestStateStore.Instance.HasTriggeredHook("lead_" + arc.Id))
                        continue;
                    if (ModernQuestStateStore.Instance.HasTriggeredHook("declined_" + arc.Id))
                        continue;

                    storyRows.Add(new StoryRow
                    {
                        ArcId = arc.Id,
                        Title = arc.Title,
                        StatusBadge = "Lead",
                        IsLead = true,
                        StageBody = string.IsNullOrEmpty(arc.HookToast)
                            ? "A lead waits for your word. Take it up, or leave it for now."
                            : arc.HookToast,
                        PinText = "Take this matter up when you are ready, or leave it for another day.",
                    });
                    continue;
                }

                StoryRow row = new StoryRow
                {
                    ArcId = arc.Id,
                    Title = arc.Title,
                    Completed = state.Completed,
                };

                if (state.Completed)
                {
                    row.StatusBadge = "Done";
                }
                else
                {
                    row.Active = true;
                    ModernQuestStage stage;
                    if (ModernQuestCatalog.TryGetStage(arc, state.StageId, out stage))
                    {
                        row.StageTitle = stage.Title;
                        row.StageBody = stage.Body;
                        row.PinText = stage.PinText;
                        if (DynamicQuestDirector.StageUsesPhysicalActionBranching(stage, arc))
                        {
                            row.Progress = DynamicQuestDirector.GetContextAwareObjectiveText(arc, stage, state);
                            row.PinText = row.Progress;
                            row.ObjectiveReady = false;
                            row.ObjectiveBlocked = true;
                        }
                        else if (DynamicQuestDirector.StageRequiresWorldAction(stage, arc))
                        {
                            row.Progress = DynamicQuestDirector.FormatStageObjectiveProgress(state, stage, arc);
                            bool met = DynamicQuestDirector.IsStageObjectiveMet(state, stage, arc);
                            if (DynamicQuestDirector.StageIsMoralDilemma(stage, arc)
                                || DynamicQuestDirector.StageHasAnyEndingChoice(stage))
                            {
                                row.ObjectiveReady = met;
                                row.ObjectiveBlocked = !met;
                            }
                            else
                            {
                                // Converging exploration — advances in the world, never via Make Decision.
                                row.ObjectiveReady = false;
                                row.ObjectiveBlocked = true;
                                if (!string.IsNullOrEmpty(row.Progress))
                                    row.PinText = row.Progress;
                                else
                                    row.PinText = DynamicQuestDirector.GetContextAwareObjectiveText(arc, stage, state);
                            }
                        }
                        else if (DynamicQuestDirector.StageIsMoralDilemma(stage, arc)
                            || DynamicQuestDirector.StageHasAnyEndingChoice(stage))
                        {
                            row.ObjectiveReady = true;
                        }
                        else
                        {
                            row.ObjectiveReady = false;
                            row.ObjectiveBlocked = DynamicQuestDirector.HasPlayableChoices(stage);
                        }
                    }
                    else
                    {
                        row.ObjectiveReady = true;
                    }

                    row.StatusBadge = row.ObjectiveReady ? "Ready" : "Active";
                }

                storyRows.Add(row);
            }
        }

        void ShowNotebookUtilityDetail()
        {
            ClearDetail();
            detailTitleLabel.Text = "Notebook and Messages";
            detailMetaLabel.Text = "Utility";
            detailMetaLabel.TextColor = GoldSoft;
            detailBodyLabel.Text = NormalizeDetailBody("Classic notebook, finished quest log entries, and delivered letters.");
            detailObjectiveLabel.Text = "Open the classic journal to read or edit notes.";
            detailStatusLine.Text = inlineStatus ?? string.Empty;
            SetPrimaryAction("Open Notebook  [A]", () =>
            {
                DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiOpenNotebookWindow);
            });
            SetSecondaryAction("Messages  [X]", () =>
            {
                if (uiManager != null)
                {
                    var journal = (DaggerfallQuestJournalWindow)UIWindowFactory.GetInstance(UIWindowType.QuestJournal, uiManager);
                    journal.DisplayMode = DaggerfallQuestJournalWindow.JournalDisplay.Messages;
                    uiManager.PushWindow(journal);
                }
            });
            RelayoutDetailContent();
        }

        void ShowUnifiedDetail(UnifiedRow row)
        {
            switch (row.Kind)
            {
                case UnifiedKind.VanillaActive:
                case UnifiedKind.VanillaFinished:
                    ShowVanillaQuestDetail(row);
                    break;
                default:
                    ShowStoryDetail(storyRows[row.StoryIndex]);
                    break;
            }
        }

        void ShowVanillaQuestDetail(UnifiedRow row)
        {
            ClearDetail();
            if (row.Kind == UnifiedKind.VanillaFinished)
            {
                detailTitleLabel.Text = row.Title;
                detailMetaLabel.Text = "Done";
                detailMetaLabel.TextColor = DoneSage;
                detailStageLabel.Text = string.Empty;
                detailBodyLabel.Text = NormalizeDetailBody(TokensToPlainText(finishedVanillaQuests[row.FinishedNotebookIndex]));
                detailObjectiveLabel.Text = string.Empty;
                detailStatusLine.Text = inlineStatus ?? string.Empty;
                RelayoutDetailContent();
                return;
            }

            Quest quest = QuestMachine.HasInstance
                ? QuestMachine.Instance.GetQuest(row.VanillaUid)
                : null;
            if (quest == null)
            {
                detailTitleLabel.Text = row.Title;
                detailBodyLabel.Text = NormalizeDetailBody("Quest data unavailable.");
                RelayoutDetailContent();
                return;
            }

            detailTitleLabel.Text = row.Title;
            detailMetaLabel.Text = "Active";
            detailMetaLabel.TextColor = ActiveBlue;

            var sb = new StringBuilder();
            AppendVanillaQuestMeta(quest, sb);
            AppendVanillaQuestLog(quest, sb);

            detailStageLabel.Text = string.Empty;
            detailBodyLabel.Text = NormalizeDetailBody(sb.ToString());

            QuestTimerSafetyHelper.TimedQuestInfo timed;
            if (QuestTimerSafetyHelper.TryGetTimedQuest(quest.UID, out timed)
                && QuestTimerSafetyHelper.HasMeaningfulRemaining(timed.RemainingSeconds))
            {
                detailObjectiveLabel.Text = "Time: " + QuestTimerSafetyHelper.FormatFriendlyRemaining(timed.RemainingSeconds);
                detailObjectiveLabel.TextColor = QuestTimerSafetyHelper.ColorForRemaining(timed.RemainingSeconds);
            }
            else
            {
                // No / unset / infinite clock — omit the broken "Time: Null left" line entirely.
                detailObjectiveLabel.Text = string.Empty;
            }

            detailStatusLine.Text = inlineStatus ?? string.Empty;

            Message pinMessage = GetLatestLogMessage(quest);
            ulong uid = quest.UID;
            SetDetailTrackIdentity(uid, null, null);
            bool pinned = QuestPinStore.Instance != null && QuestPinStore.Instance.IsPinnedQuest(uid);
            SetSecondaryAction(TrackActionLabel(pinned), () => ToggleVanillaPin(quest, pinMessage));
            SetDetailTrackedBadge(pinned);
            RelayoutDetailContent();
        }

        void ToggleVanillaPin(Quest quest, Message pinMessage)
        {
            if (QuestPinStore.Instance == null || quest == null)
                return;
            if (QuestPinStore.Instance.IsPinnedQuest(quest.UID))
            {
                QuestPinStore.Instance.Clear();
                inlineStatus = "Removed from compass.";
            }
            else
            {
                Place place = GetLastPlaceInMessage(pinMessage);
                QuestPinStore.Instance.PinQuest(quest, pinMessage, place);
                inlineStatus = "Pinned to compass.";
            }
            if (detailStatusLine != null)
                detailStatusLine.Text = inlineStatus;
            RefreshAfterTrackToggle();
        }

        void AppendVanillaQuestMeta(Quest quest, StringBuilder sb)
        {
            Symbol[] questors = quest.GetQuestors();
            if (questors != null && questors.Length > 0)
            {
                Person person = quest.GetPerson(questors[0]);
                if (person != null && !string.IsNullOrEmpty(person.DisplayName))
                    sb.AppendLine("Questor: " + person.DisplayName);
            }

            Message latest = GetLatestLogMessage(quest);
            Place place = GetLastPlaceInMessage(latest);
            if (place != null && !string.IsNullOrEmpty(place.SiteDetails.locationName))
            {
                sb.AppendLine("Location: " + place.SiteDetails.locationName);
                if (!string.IsNullOrEmpty(place.SiteDetails.regionName))
                    sb.Append(" (" + place.SiteDetails.regionName + ")");
                sb.AppendLine();
            }

            if (sb.Length > 0)
                sb.AppendLine();
        }

        void AppendVanillaQuestLog(Quest quest, StringBuilder sb)
        {
            Quest.LogEntry[] logs = quest.GetLogMessages();
            if (logs == null || logs.Length == 0)
            {
                string fallback = FriendlyVanillaQuestSummary(quest);
                sb.Append(string.IsNullOrEmpty(fallback)
                    ? "No journal entries yet. Check taverns, courts, and your compass as the story unfolds."
                    : fallback);
                return;
            }

            bool wroteBody = false;
            for (int i = 0; i < logs.Length; i++)
            {
                Message msg = quest.GetMessage(logs[i].messageID);
                if (msg == null)
                    continue;
                string body = MessageToPlainText(msg);
                if (string.IsNullOrEmpty(body))
                    continue;

                string dateStr = logs[i].dateTime != null ? logs[i].dateTime.DateString() : null;
                // Strip a duplicated date prefix already expanded inside the message body.
                if (!string.IsNullOrEmpty(dateStr))
                {
                    if (body.StartsWith(dateStr + ":", System.StringComparison.Ordinal))
                        body = body.Substring(dateStr.Length + 1).TrimStart();
                    else if (body.StartsWith(dateStr, System.StringComparison.Ordinal))
                        body = body.Substring(dateStr.Length).TrimStart(' ', ':');
                }

                if (!string.IsNullOrEmpty(dateStr))
                    sb.AppendLine(dateStr);
                sb.AppendLine(body);
                wroteBody = true;
                if (i < logs.Length - 1)
                    sb.AppendLine();
            }

            if (!wroteBody)
            {
                string fallback = FriendlyVanillaQuestSummary(quest);
                sb.Append(string.IsNullOrEmpty(fallback)
                    ? "No journal entries yet. Check taverns, courts, and your compass as the story unfolds."
                    : fallback);
            }
        }

        static string FriendlyVanillaQuestSummary(Quest quest)
        {
            if (quest == null)
                return string.Empty;
            string id = quest.QuestName ?? string.Empty;
            if (string.Equals(id, "S0000999", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(quest.DisplayName, "Main Quest Backbone", System.StringComparison.OrdinalIgnoreCase))
            {
                return "You carry the emperor's charge to investigate the shade of King Lysandus and the fate of a royal letter. Begin among the powers of the Iliac Bay.";
            }
            if (!string.IsNullOrEmpty(quest.DisplayName))
                return "No journal entries yet. Check taverns, courts, and your compass as the story unfolds.";
            return string.Empty;
        }

        static Message GetLatestLogMessage(Quest quest)
        {
            Quest.LogEntry[] logs = quest.GetLogMessages();
            if (logs == null || logs.Length == 0)
                return null;
            Message best = quest.GetMessage(logs[0].messageID);
            DaggerfallDateTime bestTime = logs[0].dateTime;
            for (int i = 1; i < logs.Length; i++)
            {
                if (logs[i].dateTime == null)
                    continue;
                if (bestTime == null || logs[i].dateTime.ToSeconds() >= bestTime.ToSeconds())
                {
                    bestTime = logs[i].dateTime;
                    best = quest.GetMessage(logs[i].messageID);
                }
            }
            return best;
        }

        static Place GetLastPlaceInMessage(Message message)
        {
            if (message == null)
                return null;
            QuestMacroHelper helper = new QuestMacroHelper();
            QuestResource[] resources = helper.GetMessageResources(message);
            if (resources == null || resources.Length == 0)
                return null;
            Place lastPlace = null;
            for (int i = 0; i < resources.Length; i++)
            {
                if (resources[i] is Place)
                    lastPlace = (Place)resources[i];
            }
            return lastPlace;
        }

        static string ResolveVanillaQuestTitle(Quest quest)
        {
            if (quest == null)
                return "Quest";
            if (!string.IsNullOrEmpty(quest.DisplayName))
                return FriendlyVanillaQuestTitle(quest.DisplayName.Trim());

            Message msg = GetLatestLogMessage(quest);
            if (msg == null)
            {
                Quest.LogEntry[] logs = quest.GetLogMessages();
                if (logs != null && logs.Length > 0)
                    msg = quest.GetMessage(logs[0].messageID);
            }
            string fromLog = MessageToPlainLine(msg);
            if (!string.IsNullOrEmpty(fromLog))
                return fromLog;
            return FriendlyVanillaQuestTitle(QuestTimerSafetyHelper.ResolveQuestName(quest));
        }

        /// <summary>Display rename for known vanilla quests (underlying ID unchanged).</summary>
        public static string FriendlyVanillaQuestTitle(string displayName)
        {
            if (string.IsNullOrEmpty(displayName))
                return displayName;
            if (string.Equals(displayName.Trim(), "Main Quest Backbone", System.StringComparison.OrdinalIgnoreCase))
                return "The Emperor's Commission";
            return displayName;
        }

        static string MessageToPlainLine(Message message)
        {
            string full = MessageToPlainText(message);
            if (string.IsNullOrEmpty(full))
                return string.Empty;
            int nl = full.IndexOf('\n');
            if (nl >= 0)
                full = full.Substring(0, nl);
            return full.Trim();
        }

        /// <summary>Full journal message body (all lines), for the Chronicle detail pane.</summary>
        static string MessageToPlainText(Message message)
        {
            if (message == null)
                return string.Empty;
            TextFile.Token[] tokens = message.GetTextTokens();
            if (tokens == null || tokens.Length == 0)
                return string.Empty;
            var sb = new StringBuilder();
            for (int i = 0; i < tokens.Length; i++)
            {
                if (tokens[i].formatting == TextFile.Formatting.NewLine)
                {
                    sb.AppendLine();
                    continue;
                }
                if ((tokens[i].formatting == TextFile.Formatting.Text
                    || tokens[i].formatting == TextFile.Formatting.TextHighlight
                    || tokens[i].formatting == TextFile.Formatting.TextQuestion)
                    && !string.IsNullOrEmpty(tokens[i].text))
                {
                    string raw = tokens[i].text;
                    string t = raw.Trim();
                    // Skip bare date-macro leftovers when the expanded date is already printed separately.
                    if (t == "%qdt:" || t == "%qdt" || string.IsNullOrEmpty(t))
                        continue;
                    // Leading indent of 3+ spaces marks a new paragraph in classic quest text.
                    int leadingSpaces = 0;
                    while (leadingSpaces < raw.Length && raw[leadingSpaces] == ' ')
                        leadingSpaces++;
                    if (leadingSpaces >= 3 && sb.Length > 0)
                    {
                        if (sb[sb.Length - 1] != '\n')
                            sb.AppendLine();
                        sb.AppendLine();
                    }
                    else if (sb.Length > 0 && sb[sb.Length - 1] != '\n')
                    {
                        sb.Append(' ');
                    }
                    sb.Append(t);
                }
                else if (!string.IsNullOrEmpty(tokens[i].text)
                    && tokens[i].formatting != TextFile.Formatting.NewLine)
                {
                    string t = tokens[i].text.Trim();
                    if (string.IsNullOrEmpty(t))
                        continue;
                    if (sb.Length > 0 && sb[sb.Length - 1] != '\n')
                        sb.Append(' ');
                    sb.Append(t);
                }
            }
            // Collapse accidental multi-space runs while preserving newlines.
            string plain = sb.ToString().Trim();
            var collapsed = new StringBuilder(plain.Length);
            for (int i = 0; i < plain.Length; i++)
            {
                char ch = plain[i];
                if (ch == ' ' && collapsed.Length > 0 && collapsed[collapsed.Length - 1] == ' ')
                    continue;
                collapsed.Append(ch);
            }
            return collapsed.ToString();
        }

        static string TokensFirstLineTitle(TextFile.Token[] tokens)
        {
            if (tokens == null || tokens.Length == 0)
                return "Finished quest";
            var sb = new StringBuilder();
            for (int i = 0; i < tokens.Length; i++)
            {
                if (tokens[i].formatting == TextFile.Formatting.NewLine && sb.Length > 0)
                    break;
                if ((tokens[i].formatting == TextFile.Formatting.Text || tokens[i].formatting == TextFile.Formatting.TextHighlight)
                    && !string.IsNullOrEmpty(tokens[i].text))
                {
                    if (sb.Length > 0) sb.Append(' ');
                    sb.Append(tokens[i].text);
                }
            }
            string t = sb.ToString().Trim();
            return string.IsNullOrEmpty(t) ? "Finished quest" : t;
        }

        static string TokensToPlainText(TextFile.Token[] tokens)
        {
            if (tokens == null)
                return string.Empty;
            var sb = new StringBuilder();
            for (int i = 0; i < tokens.Length; i++)
            {
                if (tokens[i].formatting == TextFile.Formatting.NewLine)
                    sb.AppendLine();
                else if (!string.IsNullOrEmpty(tokens[i].text))
                    sb.Append(tokens[i].text);
            }
            return sb.ToString();
        }

        /// <summary>
        /// Completed custom-arc detail: stored ending prose + OUTCOME AND REWARDS lines.
        /// Older saves without EndingText fall back to the last stage body or "Quest completed."
        /// </summary>
        static string BuildCompletedStoryBody(string arcId, string fallbackStageBody)
        {
            string ending = null;
            string outcome = null;
            if (ModernQuestStateStore.Instance != null && !string.IsNullOrEmpty(arcId))
            {
                ModernQuestArcState state = ModernQuestStateStore.Instance.GetOrCreateArc(arcId);
                if (state != null)
                {
                    ending = state.EndingText;
                    outcome = state.OutcomeSummary;
                }
            }

            if (string.IsNullOrEmpty(ending))
            {
                if (!string.IsNullOrEmpty(fallbackStageBody))
                    ending = fallbackStageBody;
                else
                    ending = "Quest completed.";
            }

            if (string.IsNullOrEmpty(outcome))
                return ending;

            var sb = new StringBuilder(ending.Length + outcome.Length + 32);
            sb.Append(ending);
            sb.Append("\n\n");
            sb.Append("OUTCOME & REWARDS");
            sb.Append('\n');
            sb.Append(outcome);
            return sb.ToString();
        }

        void ShowStoryDetail(StoryRow row)
        {
            ClearDetail();
            detailTitleLabel.Text = row.Title;
            detailMetaLabel.Text = row.StatusBadge ?? string.Empty;
            detailMetaLabel.TextColor = row.Completed
                ? DoneSage
                : (row.IsLead || row.ObjectiveReady ? ReadyGold : ActiveBlue);

            if (row.IsLead)
            {
                detailStageLabel.Text = "Unaccepted lead";
                detailBodyLabel.Text = NormalizeDetailBody(string.IsNullOrEmpty(row.StageBody)
                    ? "A lead waits for your word."
                    : row.StageBody);
                detailObjectiveLabel.Text = string.IsNullOrEmpty(row.PinText)
                    ? "Accept to add this matter to your quest log."
                    : row.PinText;
                detailStatusLine.Text = inlineStatus ?? string.Empty;
                string arcId = row.ArcId;
                SetPrimaryAction("Take up this matter  [A]", () =>
                {
                    if (DynamicQuestDirector.Instance != null)
                        DynamicQuestDirector.Instance.BeginArc(arcId, false);
                    inlineStatus = string.Empty;
                    RebuildTab();
                });
                SetSecondaryAction("Leave it  [X]", () =>
                {
                    if (ModernQuestStateStore.Instance != null)
                    {
                        ModernQuestStateStore.Instance.MarkHook("declined_" + arcId);
                        ModernQuestStateStore.Instance.Save();
                    }
                    inlineStatus = "Left for now.";
                    RebuildTab();
                });
                RelayoutDetailContent();
                return;
            }

            if (row.Completed)
            {
                detailStageLabel.Text = "Completed";
                detailBodyLabel.Text = NormalizeDetailBody(BuildCompletedStoryBody(row.ArcId, row.StageBody));
                detailObjectiveLabel.Text = string.Empty;
                detailStatusLine.Text = string.IsNullOrEmpty(inlineStatus) ? "Completed." : inlineStatus;
                RelayoutDetailContent();
                return;
            }

            detailStageLabel.Text = string.IsNullOrEmpty(row.StageTitle)
                ? "Current stage"
                : ("Stage: " + row.StageTitle);
            detailBodyLabel.Text = NormalizeDetailBody(string.IsNullOrEmpty(row.StageBody)
                ? "Continue this storyline through exploration and choices."
                : row.StageBody);

            bool moralReady = false;
            ModernQuestArc arcDef = default(ModernQuestArc);
            ModernQuestStage stageDef = default(ModernQuestStage);
            bool haveStage = false;
            if (ModernQuestStateStore.Instance != null
                && ModernQuestCatalog.TryGetArc(row.ArcId, out arcDef))
            {
                var st = ModernQuestStateStore.Instance.GetOrCreateArc(row.ArcId);
                if (ModernQuestCatalog.TryGetStage(arcDef, st.StageId, out stageDef))
                    haveStage = true;
            }

            if (row.ObjectiveBlocked)
            {
                string obj = !string.IsNullOrEmpty(row.Progress)
                    ? row.Progress
                    : (!string.IsNullOrEmpty(row.PinText) ? row.PinText : "Follow the next thread of this matter.");
                detailObjectiveLabel.Text = obj;
            }
            else if (row.ObjectiveReady && haveStage
                && (DynamicQuestDirector.StageIsMoralDilemma(stageDef, arcDef)
                    || DynamicQuestDirector.StageHasAnyEndingChoice(stageDef)))
            {
                detailObjectiveLabel.Text = "A choice is ready. Resolve this matter.";
                moralReady = true;
            }
            else if (row.ObjectiveReady)
            {
                detailObjectiveLabel.Text = "A decision is ready. Choose your path.";
                moralReady = true;
            }
            else
            {
                detailObjectiveLabel.Text = string.IsNullOrEmpty(row.PinText)
                    ? "Follow the next thread of this matter."
                    : row.PinText;
            }

            detailStatusLine.Text = inlineStatus ?? string.Empty;

            if (moralReady && !row.Completed)
            {
                SetPrimaryAction("Resolve Choice  [A]", () =>
                {
                    CloseWindow();
                    if (DynamicQuestDirector.Instance != null)
                        DynamicQuestDirector.Instance.OpenCurrentBeat(row.ArcId);
                });
            }

            SetDetailTrackIdentity(0, row.ArcId, null);
            bool pinned = QuestPinStore.Instance != null && QuestPinStore.Instance.IsModernArcPinned(row.ArcId);
            SetSecondaryAction(TrackActionLabel(pinned), () =>
            {
                if (QuestPinStore.Instance == null)
                    return;
                if (QuestPinStore.Instance.IsModernArcPinned(row.ArcId))
                {
                    QuestPinStore.Instance.ClearModernPin();
                    inlineStatus = "Removed from compass.";
                }
                else
                {
                    QuestPinStore.Instance.PinModernArc(row.ArcId);
                    inlineStatus = "Pinned to compass.";
                }
                if (detailStatusLine != null)
                    detailStatusLine.Text = inlineStatus;
                RefreshAfterTrackToggle();
            });
            SetDetailTrackedBadge(pinned);
            RelayoutDetailContent();
        }

        #endregion

        #region Town tab

        void BuildTownEntries()
        {
            // Never treat a dungeon / wilderness as a town — only real settlements.
            string townName;
            string region;
            int mapId;
            bool inTown = DynamicQuestDirector.TryGetCurrentTownScope(out townName, out region, out mapId);
            if (!inTown || string.IsNullOrEmpty(townName))
                townName = "a town";

            if (!inTown)
            {
                // Empty list — no placeholder row / selection box. Detail pane explains why.
                return;
            }

            // Only show town notices the player has actually heard (Talk rumor / investigated),
            // never unsolicited auto-populated leads from simply entering a town.
            CityHappening h = default;
            bool quiet;
            bool heard = false;
            if (CityHappeningsDirector.Instance != null
                && CityHappeningsDirector.Instance.TryGetCurrentHappening(out h, out quiet)
                && !quiet
                && ModernQuestStateStore.Instance != null)
            {
                string id = h.Id ?? string.Empty;
                heard = ModernQuestStateStore.Instance.HasTriggeredHook("lead_happening_" + id)
                    || ModernQuestStateStore.Instance.HasTriggeredHook("heard_happening_" + id)
                    || ModernQuestStateStore.Instance.HasTriggeredHook("happening_done_" + id)
                    || (!string.IsNullOrEmpty(h.LinkedArcId)
                        && ModernQuestStateStore.Instance.HasTriggeredHook("lead_" + h.LinkedArcId));
            }

            if (!heard)
            {
                // Empty list when no rumors yet — avoid a lonely yellow selection box.
                return;
            }

            bool hasQuest = !string.IsNullOrEmpty(h.LinkedArcId);
            string capturedArc = h.LinkedArcId;
            bool arcAlreadyStarted = hasQuest
                && DynamicQuestDirector.Instance != null
                && DynamicQuestDirector.Instance.IsArcStartedOrDone(capturedArc);
            listEntries.Add(new ListEntry
            {
                Id = h.Id ?? "happening",
                Label = h.Title,
                StatusBadge = hasQuest ? "Lead" : "News",
                LabelColor = ReadyGold,
                OnSelect = () =>
                {
                    ShowGenericDetail(
                        h.Title,
                        hasQuest ? "Lead" : "News",
                        h.Bulletin,
                        hasQuest
                            ? "A story lead you heard in town. Explore and talk to locals to pursue it."
                            : "Something you heard while exploring town.",
                        null,
                        null,
                        (hasQuest && arcAlreadyStarted) ? "Track  [X]" : null,
                        (hasQuest && arcAlreadyStarted)
                            ? (System.Action)(() =>
                            {
                                if (QuestPinStore.Instance != null)
                                    QuestPinStore.Instance.PinModernArc(capturedArc);
                                inlineStatus = "Pinned to compass.";
                                detailStatusLine.Text = inlineStatus;
                            })
                            : null);
                }
            });
        }

        #endregion

        #region Status tab

        void BuildStatusEntries()
        {
            statusCategoryLines.Clear();

            string region = "Unknown";
            int legalRep = 0;
            if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
            {
                region = GameManager.Instance.PlayerGPS.CurrentLocalizedRegionName;
                try
                {
                    int idx = GameManager.Instance.PlayerGPS.CurrentRegionIndex;
                    var pe = GameManager.Instance.PlayerEntity;
                    if (pe != null && pe.RegionData != null && idx >= 0 && idx < pe.RegionData.Length)
                        legalRep = pe.RegionData[idx].LegalRep;
                }
                catch { /* region data may be unavailable */ }
            }

            int completed = 0, active = 0;
            int happenings = 0, relics = 0;
            int contractsDone = 0;
            int foesFelled = 0;
            string titles = "(none yet)";
            if (ModernQuestStateStore.Instance != null)
            {
                var data = ModernQuestStateStore.Instance.Data;
                contractsDone = data.ContractsCompleted;
                foesFelled = data.EnemiesSlain;
                for (int i = 0; i < ModernQuestCatalog.Arcs.Length; i++)
                {
                    var arc = ModernQuestCatalog.Arcs[i];
                    var st = ModernQuestStateStore.Instance.GetOrCreateArc(arc.Id);
                    if (st.Completed)
                        completed++;
                    else if (st.StageId != "locked" && st.StageId != "done")
                        active++;
                }

                if (data.TriggeredHooks != null)
                {
                    for (int i = 0; i < data.TriggeredHooks.Count; i++)
                    {
                        string hook = data.TriggeredHooks[i];
                        if (hook != null && hook.StartsWith("happening_invest_"))
                            happenings++;
                        if (hook != null && hook.StartsWith("relic_"))
                            relics++;
                    }
                }

                if (data.WorldTitles != null && data.WorldTitles.Count > 0)
                {
                    var titleSb = new StringBuilder();
                    for (int i = 0; i < data.WorldTitles.Count; i++)
                    {
                        if (i > 0) titleSb.Append(", ");
                        titleSb.Append(data.WorldTitles[i]);
                    }
                    titles = titleSb.ToString();
                }
            }

            string lawStanding = FormatLegalStanding(legalRep);
            string renownTitle = ModernFactionStanding.GetRegionalRenownTitle();
            string infamyTitle = ModernFactionStanding.GetRegionalInfamyTitle();
            int infamyScore = ModernFactionStanding.GetRegionalInfamyScore();

            var standingLines = new List<string>
            {
                "Current Region: " + region,
                "Regional Renown: " + renownTitle,
            };
            if (infamyScore >= 10 && !string.IsNullOrEmpty(infamyTitle))
                standingLines.Add("Regional Infamy: " + infamyTitle);
            standingLines.Add("Regional Law Standing: " + lawStanding);
            standingLines.Add("Faction Standings in " + region + ":");
            standingLines.Add(FormatFactionStandingLine(ModernFactionGroup.Commonfolk));
            standingLines.Add(FormatFactionStandingLine(ModernFactionGroup.Merchants));
            standingLines.Add(FormatFactionStandingLine(ModernFactionGroup.Nobility));
            standingLines.Add(FormatFactionStandingLine(ModernFactionGroup.Scholars));
            standingLines.Add(FormatFactionStandingLine(ModernFactionGroup.Underworld));
            standingLines.Add("Earned Titles: " + titles);

            AddStatusCategory(
                "standing_law",
                "Standing & Law",
                standingLines.ToArray());

            AddStatusCategory(
                "stories_quests",
                "Stories & Quests",
                new[]
                {
                    "Active Stories: " + active,
                    "Completed Stories: " + completed,
                    "Town Rumors Investigated: " + happenings,
                });

            AddStatusCategory(
                "deeds_relics",
                "Deeds & Relics",
                new[]
                {
                    "Contracts Completed: " + contractsDone,
                    "Foes Defeated: " + foesFelled,
                    "Relics Discovered: " + relics,
                });

            // Only offer pin when there is an active custom story arc to track.
            if (active > 0)
            {
                listEntries.Add(new ListEntry
                {
                    Id = "pin",
                    Label = "Pin Active Story",
                    StatusBadge = "Action",
                    LabelColor = ReadyGold,
                    OnSelect = () =>
                    {
                        string activeStory = "None pinned right now.";
                        string title;
                        string body;
                        if (QuestPinStore.Instance != null
                            && QuestPinStore.Instance.TryGetPinnedText(out title, out body)
                            && !string.IsNullOrEmpty(title))
                        {
                            activeStory = "Currently tracked: " + title
                                + (string.IsNullOrEmpty(body) ? string.Empty : (". " + body));
                        }
                        ShowGenericDetail(
                            "Pin Active Story",
                            "Action",
                            "Pins or unpins your current story objective on the top-right HUD tracker. " + activeStory,
                            "Use when you want a live objective reminder while exploring.",
                            "Pin Now  [A]",
                            () =>
                            {
                                if (QuestPinStore.Instance != null)
                                    QuestPinStore.Instance.RefreshModernPin();
                                inlineStatus = "Pinned to compass.";
                                detailStatusLine.Text = inlineStatus;
                            },
                            null, null);
                    }
                });
            }
        }

        void AddStatusCategory(string id, string label, string[] lines)
        {
            string capturedId = "status_" + id;
            statusCategoryLines[capturedId] = lines ?? new string[0];
            listEntries.Add(new ListEntry
            {
                Id = capturedId,
                Label = label,
                StatusBadge = string.Empty,
                OnSelect = () => ShowStatusDetail(capturedId, label)
            });
        }

        /// <summary>Plain-English regional law standing (mirrors MacroHelper %ltn thresholds).</summary>
        static string FormatLegalStanding(int rep)
        {
            string word;
            if (rep > 80) word = "Revered";
            else if (rep > 60) word = "Esteemed";
            else if (rep > 40) word = "Honored";
            else if (rep > 20) word = "Admired";
            else if (rep > 10) word = "Respected";
            else if (rep > 0) word = "Dependable";
            else if (rep == 0) word = "A common citizen";
            else if (rep < -80) word = "Hated";
            else if (rep < -60) word = "Pond scum";
            else if (rep < -40) word = "A villain";
            else if (rep < -20) word = "A criminal";
            else if (rep < -10) word = "A scoundrel";
            else word = "Undependable";
            return word + " (" + rep + ")";
        }

        static string FormatFactionStandingLine(ModernFactionGroup group)
        {
            int score = ModernFactionStanding.GetEffectiveStanding(group);
            string tier = ModernFactionStanding.GetFactionTierTitle(group, score);
            string perk = ModernFactionStanding.GetActivePerkSummary(group, score);
            return ModernFactionStanding.GroupDisplayName(group) + ": " + tier
                + " (" + score + ") — " + perk;
        }

        void FinishChronicleContractTurnIn(ModernContractState captured, bool shady)
        {
            FinishChronicleContractTurnIn(captured, shady, null);
        }

        void FinishChronicleContractTurnIn(ModernContractState captured, bool shady, string resolutionId)
        {
            DynamicQuestDirector.ContractTurnInPayout payout;
            if (DynamicQuestDirector.Instance == null
                || !DynamicQuestDirector.Instance.TurnInContract(captured, shady, resolutionId, out payout))
            {
                inlineStatus = "Not ready to turn in.";
                if (detailStatusLine != null)
                    detailStatusLine.Text = inlineStatus;
                return;
            }
            // Banner in the open journal; HUD toast already fired from TurnInContract.
            inlineStatus = payout.Confirmation;
            if (detailStatusLine != null)
                detailStatusLine.Text = inlineStatus;
            RebuildTab();
        }

        void ShowStatusDetail(string categoryId = null, string categoryLabel = null)
        {
            ClearDetail();

            if (detailTitleLabel != null)
            {
                detailTitleLabel.TextScale = Ts(1.05f);
                ModernUiFonts.ApplyHeader(detailTitleLabel);
                detailTitleLabel.Text = string.IsNullOrEmpty(categoryLabel) ? "World Status" : categoryLabel;
            }
            if (detailMetaLabel != null)
            {
                detailMetaLabel.Text = "World Status";
                detailMetaLabel.TextColor = GoldSoft;
            }
            if (detailStageLabel != null)
                detailStageLabel.Text = string.Empty;
            currentDetailBodyText = string.Empty;
            currentDetailObjectiveText = string.Empty;
            currentDetailStatusText = inlineStatus ?? string.Empty;
            if (detailBodyLabel != null)
            {
                detailBodyLabel.Text = string.Empty;
                detailBodyLabel.Enabled = false;
            }
            if (detailObjectiveLabel != null)
            {
                detailObjectiveLabel.Text = string.Empty;
                detailObjectiveLabel.Enabled = false;
            }
            if (detailStatusLine != null)
            {
                detailStatusLine.Text = currentDetailStatusText;
                detailStatusLine.Enabled = false;
            }

            // Layout pinned header + clipped viewport, then build status rows once.
            RelayoutDetailContent();
            statusLabelsCategoryId = null;
            RebuildStatusStatLabels(categoryId);
        }

        void RebuildStatusStatLabels(string categoryId = null)
        {
            if (detailPanel == null)
                return;

            string[] lines = null;
            if (!string.IsNullOrEmpty(categoryId))
                statusCategoryLines.TryGetValue(categoryId, out lines);
            if (lines == null || lines.Length == 0)
            {
                // Fallback: show the focused list entry's category if selection drifted.
                if (focusIndex >= 0 && focusIndex < listEntries.Count)
                    statusCategoryLines.TryGetValue(listEntries[focusIndex].Id ?? string.Empty, out lines);
            }
            if (lines == null || lines.Length == 0)
            {
                ClearStatusStatLabels();
                statusLabelsCategoryId = null;
                detailCanScroll = false;
                UpdateDetailScrollChrome(1f, 0f, detailPanelH - Ui(18f) - Ui(6f));
                return;
            }

            string resolvedId = categoryId ?? (focusIndex >= 0 && focusIndex < listEntries.Count
                ? listEntries[focusIndex].Id
                : null);

            // Start below the header stack with even vertical rhythm for Fold 8 readability.
            float statusCursorY = Ui(36f);
            if (detailMetaLabel != null && detailMetaLabel.Enabled)
                statusCursorY = Mathf.Max(statusCursorY, detailMetaLabel.Position.y + detailMetaLabel.Size.y + Ui(8f));

            float lineH = Ui(16f);
            float panelW = detailPanelW > 0f ? detailPanelW : detailPanel.Size.x;
            float contentW = Mathf.Max(40f, panelW - DetailPadX * 2f - DetailScrollBarW - 2f);
            float statusMaxY = detailPanelH - DetailButtonReserve - Ui(12f);
            float statusViewportH = Mathf.Max(12f, statusMaxY - statusCursorY);

            detailViewportTop = statusCursorY;
            detailViewportBottom = statusMaxY;
            if (detailViewportPanel != null)
            {
                detailViewportPanel.Position = new Vector2(DetailPadX, statusCursorY);
                detailViewportPanel.Size = new Vector2(contentW, statusViewportH);
            }

            bool needRebuild = statusLabelsCategoryId != resolvedId
                || statusStatLabels.Count == 0
                || cachedDetailScrollItems.Count != lines.Length;

            if (needRebuild)
            {
                ClearStatusStatLabels();
                cachedDetailScrollItems.Clear();
                Panel host = detailViewportPanel != null ? detailViewportPanel : detailPanel;
                float statusContentH = 0f;

                bool standingLaw = resolvedId != null
                    && resolvedId.IndexOf("standing_law", System.StringComparison.Ordinal) >= 0;
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i] ?? string.Empty;
                    bool isExplanation = i > 0 && !line.Contains(":");
                    // Standing & Law: larger readable font, full wrap, no ellipsis truncation.
                    float scale = Ts(standingLaw
                        ? (isExplanation ? 0.84f : 1.0f)
                        : (isExplanation ? 0.72f : 0.86f));
                    float h = MeasureLabelHeight(line, (int)contentW, contentW, scale, lineH);
                    cachedDetailScrollItems.Add(new ScrollItem
                    {
                        Kind = isExplanation ? ScrollItemKind.Status : ScrollItemKind.Objective,
                        Text = line,
                        Height = h
                    });
                    statusContentH += h + Ui(4f);

                    TextLabel rowLabel = MakeBodyLabel(
                        host,
                        new Vector2(0f, 0f),
                        line,
                        isExplanation ? ModernMenuStyle.MutedText : ModernMenuStyle.BodyText,
                        scale / Mathf.Max(0.01f, uiScale));
                    rowLabel.TextScale = scale;
                    rowLabel.Size = new Vector2(contentW, h);
                    rowLabel.MaxWidth = (int)contentW;
                    rowLabel.WrapText = true;
                    rowLabel.WrapWords = true;
                    rowLabel.HorizontalAlignment = HorizontalAlignment.None;
                    ApplyDetailLabelClip(rowLabel);
                    statusStatLabels.Add(rowLabel);
                }

                detailContentHeight = statusContentH;
                statusLabelsCategoryId = resolvedId;
            }

            detailCanScroll = detailContentHeight > statusViewportH + 1f;
            float statusMaxScroll = Mathf.Max(0f, detailContentHeight - statusViewportH);
            detailScrollY = Mathf.Clamp(detailScrollY, 0f, statusMaxScroll);
            ApplyStatusScrollPositions();
        }

        /// <summary>
        /// Reposition existing Status-tab rows from detailScrollY — no label reallocations.
        /// </summary>
        void ApplyStatusScrollPositions()
        {
            float statusViewportH = Mathf.Max(12f, detailViewportBottom - detailViewportTop);
            float statusMaxScroll = Mathf.Max(0f, detailContentHeight - statusViewportH);
            detailScrollY = Mathf.Clamp(detailScrollY, 0f, statusMaxScroll);

            float drawY = -detailScrollY;
            int count = Mathf.Min(statusStatLabels.Count, cachedDetailScrollItems.Count);
            for (int i = 0; i < count; i++)
            {
                ScrollItem item = cachedDetailScrollItems[i];
                TextLabel rowLabel = statusStatLabels[i];
                if (rowLabel == null)
                    continue;
                rowLabel.Enabled = true;
                rowLabel.Position = new Vector2(0f, drawY);
                rowLabel.Size = new Vector2(
                    detailViewportPanel != null ? detailViewportPanel.Size.x : rowLabel.Size.x,
                    item.Height);
                drawY += item.Height + Ui(4f);
            }

            UpdateDetailScrollChrome(statusViewportH, statusMaxScroll, detailPanelH - Ui(18f) - Ui(6f));
        }

        void ClearStatusStatLabels()
        {
            Panel host = detailViewportPanel != null ? detailViewportPanel : detailPanel;
            for (int i = 0; i < statusStatLabels.Count; i++)
            {
                if (statusStatLabels[i] != null && host != null)
                    host.Components.Remove(statusStatLabels[i]);
            }
            statusStatLabels.Clear();
            statusLabelsCategoryId = null;
        }

        #endregion

        #region Contracts tab

        void BuildContractEntries()
        {
            // Local Board opens via Y / bottom controller bar — no redundant top utility row.
            List<ModernContractState> accepted = CollectAcceptedContracts();
            if (accepted.Count == 0)
            {
                // Empty list — no placeholder / selection box. Empty detail explains Local Board.
                return;
            }

            for (int i = 0; i < accepted.Count; i++)
            {
                ModernContractState c = accepted[i];
                ModernContractState captured = c;
                bool ready = DynamicQuestDirector.IsContractObjectiveMet(captured);
                bool atOrigin = DynamicQuestDirector.IsPlayerAtContractOrigin(captured);
                string badge = ready
                    ? (atOrigin ? "Ready" : "Return")
                    : "Active";
                listEntries.Add(new ListEntry
                {
                    Id = c.ContractId,
                    Label = c.Title,
                    StatusBadge = badge,
                    LabelColor = ready && atOrigin ? ReadyGold : ActiveBlue,
                    TrackObjectiveTitle = c.Title,
                    OnSelect = () => ShowContractDetail(captured)
                });
            }
        }

        List<ModernContractState> CollectAcceptedContracts()
        {
            if (ModernQuestStateStore.Instance != null)
                return ModernQuestStateStore.Instance.GetAcceptedContracts();
            return new List<ModernContractState>();
        }

        void TryOpenLocalBoard()
        {
            string town;
            string region;
            int mapId;
            if (!DynamicQuestDirector.TryGetCurrentTownScope(out town, out region, out mapId))
            {
                inlineStatus = "Local Board: Enter a town to view local contracts";
                if (detailStatusLine != null)
                    detailStatusLine.Text = inlineStatus;
                if (ModernQuestToast.Instance != null)
                    ModernQuestToast.Show(inlineStatus, 2.8f);
                return;
            }
            OpenLocalBoard(town, region, mapId);
        }

        void OpenLocalBoard(string town, string region, int mapId)
        {
            if (uiManager == null)
                return;
            uiManager.PushWindow(new ModernContractBoardWindow(uiManager, town, region, mapId));
        }

        /// <summary>
        /// Returning from Local Board (or any nested window) — rebuild so newly accepted
        /// contracts appear immediately and highlight in the Contracts tab.
        /// </summary>
        public override void OnReturn()
        {
            base.OnReturn();
            string highlightId = ModernQuestStateStore.LastAcceptedContractId;
            ModernQuestStateStore.LastAcceptedContractId = null;

            RebuildTab(selectFocused: false);

            if (tab == Tab.Contracts && !string.IsNullOrEmpty(highlightId))
            {
                int match = -1;
                for (int i = 0; i < listEntries.Count; i++)
                {
                    if (string.Equals(listEntries[i].Id, highlightId, System.StringComparison.Ordinal))
                    {
                        match = i;
                        break;
                    }
                }
                if (match >= 0)
                {
                    focusIndex = match;
                    if (focusIndex < listOffset)
                        listOffset = focusIndex;
                    if (focusIndex >= listOffset + MaxVisibleRows)
                        listOffset = Mathf.Max(0, focusIndex - MaxVisibleRows + 1);
                    RebuildListRows();
                    SelectFocusedEntry();
                    inlineStatus = "Accepted: " + (listEntries[match].Label ?? "contract");
                    if (detailStatusLine != null)
                        detailStatusLine.Text = inlineStatus;
                    return;
                }
            }

            if (listEntries.Count > 0)
                SelectFocusedEntry();
            else
                ShowEmptyDetail();
        }

        void ShowContractDetail(ModernContractState c)
        {
            ClearDetail();

            // Older accepted contracts may predate TargetLocationName — assign + discover lazily.
            if (c != null && string.IsNullOrEmpty(c.TargetLocationName)
                && DynamicQuestDirector.Instance != null)
                DynamicQuestDirector.Instance.EnsureContractTargetAndDiscover(c);

            detailTitleLabel.Text = c.Title ?? "Contract";
            detailMetaLabel.Text = "Active";
            detailMetaLabel.TextColor = ActiveBlue;

            // Stage row: structured metadata only (warm gold) — never mashed into the body.
            // Venue/location is a separate label: DFU TextLabel ignores "\n" and would mash Due+Location.
            string meta = DynamicQuestDirector.FormatContractMetaLine(c);
            detailStageLabel.Text = meta ?? string.Empty;
            detailStageLabel.TextColor = ReadyGold;
            if (detailVenueLabel != null)
            {
                detailVenueLabel.Text = DynamicQuestDirector.FormatContractVenueLocationLine(c) ?? string.Empty;
                detailVenueLabel.TextColor = ReadyGold;
            }
            if (detailContractStakesLabel != null)
            {
                string stakes = DynamicQuestDirector.FormatContractStakesLine(c) ?? string.Empty;
                stakes = stakes.Replace('\n', ' ').Replace('\r', ' ').Trim();
                detailContractStakesLabel.Text = stakes;
                detailContractStakesLabel.TextColor = new Color(0.96f, 0.88f, 0.62f);
            }

            // Body: clean contract story only — never ObjectiveHint / Reward / From / Due.
            detailBodyLabel.Text = NormalizeDetailBody(c.Body ?? string.Empty);

            bool objectiveMet = DynamicQuestDirector.IsContractObjectiveMet(c);
            bool atOrigin = DynamicQuestDirector.IsPlayerAtContractOrigin(c);
            string originName = string.IsNullOrEmpty(c.OriginTown) ? "the origin town" : c.OriginTown;

            string objLine = DynamicQuestDirector.FormatContractObjectiveLine(c) ?? string.Empty;
            if (objLine.StartsWith("Objective:", System.StringComparison.OrdinalIgnoreCase))
                objLine = objLine.Substring("Objective:".Length).TrimStart();
            detailObjectiveLabel.Text = objLine;
            detailObjectiveLabel.TextColor = ActiveBlue;

            detailStatusLine.Text = inlineStatus ?? string.Empty;

            if (DynamicQuestDirector.CanTurnInContract(c))
            {
                ModernContractState captured = c;
                SetPrimaryAction("Turn In  [A]", () =>
                {
                    if (DynamicQuestDirector.IsCreativeArchetype(captured))
                    {
                        if (captured.ResolutionChosenInWorld)
                        {
                            FinishChronicleContractTurnIn(captured, false, captured.ResolutionId);
                            return;
                        }
                        if (DynamicQuestDirector.ContractOffersResolutionChoice(captured))
                        {
                            var win = new ModernContractResolutionChoiceWindow(uiManager, captured, resolutionId =>
                            {
                                FinishChronicleContractTurnIn(captured, false, resolutionId);
                            });
                            uiManager.PushWindow(win);
                            return;
                        }
                        FinishChronicleContractTurnIn(captured, false, captured.ResolutionId);
                        return;
                    }
                    if (ModernFactionStanding.CanOfferShadyTurnIn(captured))
                    {
                        var box = new DaggerfallMessageBox(uiManager, this);
                        box.SetText(new[]
                        {
                            "How do you settle this contract?",
                            "Yes = Standard turn-in (Bailiff / sponsor standing).",
                            "No = Alternate turn-in (Broker / extra gold, Underworld favor).",
                        });
                        box.AddButton(DaggerfallMessageBox.MessageBoxButtons.Yes);
                        box.AddButton(DaggerfallMessageBox.MessageBoxButtons.No);
                        box.OnButtonClick += (sender, button) =>
                        {
                            sender.CloseWindow();
                            bool shady = button == DaggerfallMessageBox.MessageBoxButtons.No;
                            if (button == DaggerfallMessageBox.MessageBoxButtons.Yes
                                || button == DaggerfallMessageBox.MessageBoxButtons.No)
                            {
                                FinishChronicleContractTurnIn(captured, shady);
                            }
                        };
                        uiManager.PushWindow(box);
                        return;
                    }
                    FinishChronicleContractTurnIn(captured, false);
                });
            }
            else if (objectiveMet && !atOrigin && primaryActionBtn != null)
            {
                primaryAction = null;
                primaryActionBtn.Enabled = false;
                // Keep the full town name when it fits the button; no forced "..." trim.
                string returnLabel = "Return to " + originName;
                if (returnLabel.Length > 42)
                    returnLabel = "Return to town";
                primaryActionBtn.Label.Text = returnLabel;
                StyleActionButton(primaryActionBtn, returnLabel);
            }
            else if (c.VenueKind == ContractVenueKind.TownHideout && atOrigin)
            {
                // In-town hideout: open Town Map with the house pinned.
                ModernContractState mapTarget = c;
                SetPrimaryAction("Town Map  [A]", () =>
                {
                    CloseWindow();
                    QuestPinStore.ShowHideoutOnTownMap(mapTarget);
                });
            }
            else if (c.VenueKind == ContractVenueKind.WildernessCamp
                || c.VenueKind == ContractVenueKind.Dungeon
                || !string.IsNullOrEmpty(c.TargetLocationName)
                || c.VenueKind == ContractVenueKind.TownHideout)
            {
                // Travel Map focus (dungeon / camp / away-from-town hideout).
                ModernContractState mapTarget = c;
                SetPrimaryAction("Travel Map  [A]", () =>
                {
                    CloseWindow();
                    QuestPinStore.ShowContractOnTravelMap(mapTarget);
                });
            }

            SetDetailTrackIdentity(0, null, c.Title);
            bool pinned = QuestPinStore.Instance != null
                && QuestPinStore.Instance.IsModernObjectivePinned(c.Title);
            ModernContractState trackTarget = c;
            SetSecondaryAction(TrackActionLabel(pinned), () =>
            {
                if (QuestPinStore.Instance == null)
                    return;
                if (QuestPinStore.Instance.IsModernObjectivePinned(trackTarget.Title))
                {
                    QuestPinStore.Instance.ClearModernPin();
                    inlineStatus = "Removed from compass.";
                }
                else
                {
                    QuestPinStore.Instance.PinModernObjective(
                        trackTarget.Title,
                        DynamicQuestDirector.FormatContractLivePin(trackTarget));
                    inlineStatus = "Tracking: " + trackTarget.Title;
                }
                if (detailStatusLine != null)
                    detailStatusLine.Text = inlineStatus;
                if (ModernQuestToast.Instance != null)
                    ModernQuestToast.Show(inlineStatus, 2.8f);
                RefreshAfterTrackToggle();
            });
            SetDetailTrackedBadge(pinned);
            RelayoutDetailContent();
        }

        #endregion

        #region List + detail helpers

        int CountContentEntries()
        {
            // Town/Status never show numeric counts.
            if (tab == Tab.Town || tab == Tab.Status)
                return -1;
            return listEntries.Count;
        }

        void RebuildListRows()
        {
            for (int i = 0; i < rowButtons.Count; i++)
            {
                if (rowButtons[i] != null && rowButtons[i].Parent is Panel parentPanel)
                    parentPanel.Components.Remove(rowButtons[i]);
            }
            for (int i = 0; i < rowShells.Count; i++)
            {
                if (rowShells[i] != null && listHost != null)
                    listHost.Components.Remove(rowShells[i]);
            }
            rowButtons.Clear();
            rowShells.Clear();
            rowAccentBars.Clear();

            contentListCount = CountContentEntries();
            // Count lives in the tab label (e.g. "Contracts (2)") — never as a stray "2" over the list.
            if (pageLabel != null)
            {
                pageLabel.Text = string.Empty;
                pageLabel.Enabled = false;
            }
            RefreshTabCountLabels(contentListCount);
            RefreshScrollButtons();

            float RowLeftPad = Ui(6f);
            float RowRightPad = Ui(6f);
            float TrackBarW = Mathf.Max(3f, Ui(3.5f));
            float TrackPipSize = Ui(4f);
            float rowY = Ui(2f);
            float rowW = Mathf.Max(20f, listHost.Size.x - RowLeftPad - RowRightPad);
            int shown = 0;
            for (int i = listOffset; i < listEntries.Count && shown < MaxVisibleRows; i++, shown++)
            {
                ListEntry entry = listEntries[i];
                int capturedIndex = i;
                bool tracked = IsListEntryTracked(entry);

                Panel shell = new Panel
                {
                    Position = new Vector2(RowLeftPad, rowY),
                    Size = new Vector2(rowW, ListRowHeight),
                    // Subtle row card so generous ListRowPitch reads as clean separation.
                    BackgroundColor = new Color(1f, 1f, 1f, 0.03f),
                };
                listHost.Components.Add(shell);
                rowShells.Add(shell);

                Panel accent = new Panel
                {
                    Position = new Vector2(0f, 0f),
                    Size = new Vector2(TrackBarW, ListRowHeight),
                    BackgroundColor = Gold,
                    Enabled = false,
                };
                shell.Components.Add(accent);
                rowAccentBars.Add(accent);

                Button b = DaggerfallUI.AddButton(
                    new Vector2(0f, 0f),
                    new Vector2(rowW, ListRowHeight),
                    shell);
                string badge = string.IsNullOrEmpty(entry.StatusBadge) ? string.Empty : ("  -  " + entry.StatusBadge);
                b.Label.Text = entry.Label + badge;
                b.Label.TextScale = Ts(0.78f);
                ModernUiFonts.ApplyBody(b);
                b.Label.TextColor = tracked
                    ? TrackedTitleGold
                    : (entry.LabelColor.HasValue ? entry.LabelColor.Value : ModernMenuStyle.BodyText);
                b.Label.ShadowColor = Color.clear;
                // Do NOT use LeftMargin to clear the track bar — DFU shifts ALL children by LeftMargin,
                // which stacked trackBar / trackPip / Label on top of each other.
                b.LeftMargin = 0;
                float labelX = tracked ? Ui(14f) : Ui(8f);
                b.Label.HorizontalAlignment = HorizontalAlignment.None;
                b.Label.VerticalAlignment = VerticalAlignment.Middle;
                b.Label.Position = new Vector2(labelX, 0f);
                float labelMaxW = Mathf.Max(20f, b.Size.x - labelX - Ui(4f));
                b.Label.MaxWidth = (int)labelMaxW;
                b.Label.WrapText = true;
                b.Label.WrapWords = true;
                b.BackgroundColor = Color.clear;
                b.Outline.Enabled = false;

                if (tracked)
                {
                    float innerH = ListRowHeight;
                    Panel trackBar = new Panel
                    {
                        Position = new Vector2(0f, 0f),
                        Size = new Vector2(TrackBarW, innerH),
                        BackgroundColor = TrackedGold,
                    };
                    b.Components.Add(trackBar);

                    Panel trackPip = new Panel
                    {
                        Position = new Vector2(Ui(5.5f), (innerH - TrackPipSize) * 0.5f),
                        Size = new Vector2(TrackPipSize, TrackPipSize),
                        BackgroundColor = TrackedGold,
                    };
                    b.Components.Add(trackPip);
                }

                b.OnMouseClick += (s, p) =>
                {
                    focusIndex = capturedIndex;
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                    RefreshListFocus();
                    SelectFocusedEntry();
                };
                rowButtons.Add(b);
                rowY += ListRowPitch;
            }
            RefreshListFocus();
        }

        void RefreshScrollButtons()
        {
            if (scrollUpBtn != null) scrollUpBtn.Enabled = false;
            if (scrollDownBtn != null) scrollDownBtn.Enabled = false;
            UpdateListScrollChrome();
        }

        void UpdateListScrollChrome()
        {
            bool canScroll = listEntries.Count > MaxVisibleRows;
            if (listScrollTrack != null)
                listScrollTrack.Enabled = canScroll;
            if (listScrollThumb == null)
                return;
            if (!canScroll)
            {
                listScrollThumb.Enabled = false;
                return;
            }

            float trackH = listScrollTrack != null ? listScrollTrack.Size.y : (listHost != null ? listHost.Size.y : Ui(80f));
            float thumbH = Mathf.Clamp(
                trackH * (MaxVisibleRows / (float)Mathf.Max(1, listEntries.Count)),
                Ui(12f),
                trackH);
            int maxOffset = Mathf.Max(1, listEntries.Count - MaxVisibleRows);
            float travel = Mathf.Max(0f, trackH - thumbH);
            float thumbYOff = (listOffset / (float)maxOffset) * travel;
            listScrollThumb.Enabled = true;
            if (listScrollTrack != null)
            {
                listScrollThumb.Position = new Vector2(
                    listScrollTrack.Position.x,
                    listScrollTrack.Position.y + thumbYOff);
            }
            listScrollThumb.Size = new Vector2(DetailScrollBarW, thumbH);
        }

        void UpdateListScrolling()
        {
            if (leftColumn == null || listEntries.Count <= MaxVisibleRows)
            {
                listDragging = false;
                return;
            }

            Vector2 mouse = new Vector2(Input.mousePosition.x, AScreen.height - Input.mousePosition.y);
            if (Input.GetMouseButtonDown(0))
            {
                if (leftColumn.Rectangle.Contains(mouse))
                {
                    listDragging = true;
                    listDragLast = mouse;
                }
            }
            else if (Input.GetMouseButton(0) && listDragging)
            {
                float dy = mouse.y - listDragLast.y;
                if (Mathf.Abs(dy) >= ListRowPitch * 0.55f)
                {
                    ScrollList(dy < 0f ? 1 : -1);
                    listDragLast = mouse;
                }
            }
            else if (Input.GetMouseButtonUp(0))
            {
                listDragging = false;
            }
        }

        void RefreshListFocus()
        {
            // No rows → no selection chrome (avoids empty/squished yellow boxes).
            if (rowButtons.Count == 0 || listEntries.Count == 0)
            {
                for (int i = 0; i < rowShells.Count; i++)
                {
                    if (rowShells[i] != null)
                        rowShells[i].Enabled = false;
                }
                for (int i = 0; i < rowAccentBars.Count; i++)
                {
                    if (rowAccentBars[i] != null)
                        rowAccentBars[i].Enabled = false;
                }
                return;
            }

            for (int i = 0; i < rowButtons.Count; i++)
            {
                int absolute = listOffset + i;
                bool on = absolute == focusIndex;
                bool tracked = absolute >= 0 && absolute < listEntries.Count
                    && IsListEntryTracked(listEntries[absolute]);
                if (rowButtons[i] != null)
                {
                    rowButtons[i].BackgroundColor = on ? RowFocus : Color.clear;
                    Color idleText = ModernMenuStyle.BodyText;
                    if (absolute >= 0 && absolute < listEntries.Count)
                    {
                        if (tracked)
                            idleText = TrackedTitleGold;
                        else if (listEntries[absolute].LabelColor.HasValue)
                            idleText = listEntries[absolute].LabelColor.Value;
                    }
                    // Selected row keeps focus text; tracked gold only on idle rows so selection stays clear.
                    rowButtons[i].Label.TextColor = on ? RowFocusText : idleText;
                }
                if (i < rowShells.Count && rowShells[i] != null)
                {
                    rowShells[i].Enabled = true;
                    rowShells[i].BackgroundColor = on ? RowFocus : Color.clear;
                }
                if (i < rowAccentBars.Count && rowAccentBars[i] != null)
                    rowAccentBars[i].Enabled = on;
            }
        }

        void SelectFocusedEntry()
        {
            if (isSelectingEntry)
                return;
            if (focusIndex < 0 || focusIndex >= listEntries.Count)
                return;
            isSelectingEntry = true;
            try
            {
                ListEntry entry = listEntries[focusIndex];
                if (entry.OnSelect != null)
                    entry.OnSelect();
            }
            finally
            {
                isSelectingEntry = false;
            }
        }

        void ClearDetail()
        {
            primaryAction = null;
            secondaryAction = null;
            secondaryIsTrackAction = false;
            primaryIsLocalBoardAction = false;
            SetDetailTrackIdentity(0, null, null);
            SetDetailTrackedBadge(false);
            ResetDetailScroll();
            ClearStatusStatLabels();
            ClearDetailBodyParagraphs();
            cachedDetailScrollItems.Clear();
            currentDetailBodyText = string.Empty;
            currentDetailObjectiveText = string.Empty;
            currentDetailStatusText = inlineStatus ?? string.Empty;
            if (primaryActionBtn != null)
            {
                primaryActionBtn.Enabled = false;
                primaryActionBtn.Label.Text = string.Empty;
            }
            if (secondaryActionBtn != null)
            {
                secondaryActionBtn.Enabled = false;
                secondaryActionBtn.Label.Text = string.Empty;
            }
            if (detailTitleLabel != null)
            {
                detailTitleLabel.TextScale = Ts(1.05f);
                ModernUiFonts.ApplyHeader(detailTitleLabel);
            }
            if (detailBodyLabel != null)
            {
                detailBodyLabel.Text = string.Empty;
                detailBodyLabel.Enabled = true;
                detailBodyLabel.TextScale = Ts(1.02f);
                ModernUiFonts.ApplyBody(detailBodyLabel);
                if (detailPanelW > 0)
                    detailBodyLabel.MaxWidth = Mathf.Max(40, (int)(detailPanelW - DetailPadX * 2f - DetailScrollBarW - 2f));
            }
            if (detailObjectiveLabel != null)
            {
                detailObjectiveLabel.Text = string.Empty;
                detailObjectiveLabel.Enabled = true;
                detailObjectiveLabel.TextColor = ActiveBlue;
                ModernUiFonts.ApplyBody(detailObjectiveLabel);
            }
            SetObjectiveChromeVisible(false);
            if (detailStatusPill != null)
                detailStatusPill.Enabled = false;
            if (detailStatusLine != null)
            {
                detailStatusLine.Text = currentDetailStatusText;
                detailStatusLine.Enabled = true;
            }
            if (detailStageLabel != null)
            {
                detailStageLabel.Text = string.Empty;
                detailStageLabel.Enabled = true;
                detailStageLabel.TextColor = ModernMenuStyle.BodyText;
            }
            if (detailVenueLabel != null)
            {
                detailVenueLabel.Text = string.Empty;
                detailVenueLabel.Enabled = false;
                detailVenueLabel.TextColor = ReadyGold;
            }
            if (detailContractStakesLabel != null)
            {
                detailContractStakesLabel.Text = string.Empty;
                detailContractStakesLabel.Enabled = false;
            }
            if (detailScrollHintLabel != null)
            {
                detailScrollHintLabel.Enabled = false;
                detailScrollHintLabel.Text = string.Empty;
            }
            if (detailScrollTrack != null)
                detailScrollTrack.Enabled = false;
            if (detailScrollThumb != null)
                detailScrollThumb.Enabled = false;
            if (detailScrollArrowTop != null)
                detailScrollArrowTop.Enabled = false;
            if (detailScrollArrowBottom != null)
                detailScrollArrowBottom.Enabled = false;
        }

        void ShowEmptyDetail()
        {
            ClearDetail();
            switch (tab)
            {
                case Tab.Quests:
                    detailTitleLabel.Text = "No active quests";
                    detailMetaLabel.Text = string.Empty;
                    detailStageLabel.Text = string.Empty;
                    detailBodyLabel.Text = NormalizeDetailBody(
                        "Explore, talk, and delve. Use Y for Notebook, or Show Done to reveal finished quests.");
                    detailObjectiveLabel.Text = string.Empty;
                    SetPrimaryAction("Notebook  [Y]", OpenNotebookFromUtility);
                    break;
                case Tab.Town:
                    detailTitleLabel.Text = "Town News";
                    detailMetaLabel.Text = string.Empty;
                    detailStageLabel.Text = string.Empty;
                    detailBodyLabel.Text = NormalizeDetailBody(
                        "Local town news and happenings appear when you visit a town and talk to locals. Dungeons and wilderness have no town board.");
                    detailObjectiveLabel.Text = string.Empty;
                    break;
                case Tab.Contracts:
                    detailTitleLabel.Text = "No active contracts";
                    detailMetaLabel.Text = string.Empty;
                    detailStageLabel.Text = string.Empty;
                    detailBodyLabel.Text = NormalizeDetailBody(
                        "No active contracts. Enter a town and press Y to open the Local Board.");
                    detailObjectiveLabel.Text = "Accepted contracts appear here and stay trackable anywhere.";
                    {
                        string town;
                        string region;
                        int mapId;
                        if (DynamicQuestDirector.TryGetCurrentTownScope(out town, out region, out mapId))
                        {
                            SetPrimaryAction("Local Board  [Y]", () => OpenLocalBoard(town, region, mapId));
                        }
                    }
                    break;
                default:
                    detailTitleLabel.Text = "Nothing here";
                    detailMetaLabel.Text = string.Empty;
                    detailStageLabel.Text = string.Empty;
                    detailBodyLabel.Text = NormalizeDetailBody("Select an entry on the left.");
                    detailObjectiveLabel.Text = string.Empty;
                    break;
            }
            detailStatusLine.Text = inlineStatus ?? string.Empty;
            RelayoutDetailContent();
        }

        void ShowGenericDetail(
            string title,
            string status,
            string body,
            string objective,
            string primaryLabel,
            System.Action primary,
            string secondaryLabel,
            System.Action secondary)
        {
            ClearDetail();
            detailTitleLabel.Text = title ?? string.Empty;
            detailMetaLabel.Text = status ?? string.Empty;
            detailMetaLabel.TextColor = ReadyGold;
            detailStageLabel.Text = string.Empty;
            detailBodyLabel.Text = NormalizeDetailBody(body ?? string.Empty);
            detailObjectiveLabel.Text = objective ?? string.Empty;
            detailStatusLine.Text = inlineStatus ?? string.Empty;
            if (!string.IsNullOrEmpty(primaryLabel) && primary != null)
                SetPrimaryAction(primaryLabel, primary);
            if (!string.IsNullOrEmpty(secondaryLabel) && secondary != null)
                SetSecondaryAction(secondaryLabel, secondary);
            RelayoutDetailContent();
        }

        void SetPrimaryAction(string label, System.Action action)
        {
            primaryAction = action;
            primaryIsLocalBoardAction = !string.IsNullOrEmpty(label)
                && label.IndexOf("Local Board", System.StringComparison.OrdinalIgnoreCase) >= 0;
            primaryActionBtn.Enabled = true;
            primaryActionBtn.Label.Text = label;
            StyleActionButton(primaryActionBtn, label);
            ApplyInlineActionVisibility();
        }

        void SetSecondaryAction(string label, System.Action action)
        {
            secondaryAction = action;
            secondaryIsTrackAction = !string.IsNullOrEmpty(label)
                && (label.IndexOf("Track", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || label.IndexOf("Tracking", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || label.IndexOf("Untrack", System.StringComparison.OrdinalIgnoreCase) >= 0);
            secondaryActionBtn.Enabled = true;
            secondaryActionBtn.Label.Text = label;
            StyleActionButton(secondaryActionBtn, label);
            ApplyInlineActionVisibility();
        }

        void StyleActionButton(Button button, string label)
        {
            if (button == null)
                return;
            button.Outline.Enabled = false;
            ModernUiFonts.ApplyBody(button);
            button.Label.TextScale = Ts(0.76f);
            string text = label ?? string.Empty;
            if (text.IndexOf("Abandon", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                button.BackgroundColor = ActionAbandonBg;
                button.Label.TextColor = ActionAbandonText;
            }
            else if (text.IndexOf("Map", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                button.BackgroundColor = ActionMapBg;
                button.Label.TextColor = ActionMapText;
            }
            else if (text.IndexOf("Untrack", System.StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("Track", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                button.BackgroundColor = ActionGold;
                button.Label.TextColor = GoldSoft;
            }
            else
            {
                button.BackgroundColor = new Color(0.16f, 0.18f, 0.22f, 0.92f);
                button.Label.TextColor = GoldSoft;
            }
        }

        static string TrackActionLabel(bool pinned)
        {
            return pinned ? "Untrack  [X]" : "Track  [X]";
        }

        void SetDetailTrackIdentity(ulong vanillaUid, string arcId, string objectiveTitle)
        {
            detailTrackVanillaUid = vanillaUid;
            detailTrackArcId = arcId;
            detailTrackObjectiveTitle = objectiveTitle;
        }

        void SetDetailTrackedBadge(bool tracked)
        {
            detailTrackedVisible = tracked;
            if (detailTrackedBadge != null)
                detailTrackedBadge.Enabled = tracked;
        }

        bool IsDetailCurrentlyTracked()
        {
            if (QuestPinStore.Instance == null)
                return false;
            if (detailTrackVanillaUid != 0)
                return QuestPinStore.Instance.IsPinnedQuest(detailTrackVanillaUid);
            if (!string.IsNullOrEmpty(detailTrackArcId))
                return QuestPinStore.Instance.IsModernArcPinned(detailTrackArcId);
            if (!string.IsNullOrEmpty(detailTrackObjectiveTitle))
                return QuestPinStore.Instance.IsModernObjectivePinned(detailTrackObjectiveTitle);
            return false;
        }

        static bool IsListEntryTracked(ListEntry entry)
        {
            if (QuestPinStore.Instance == null)
                return false;
            if (entry.TrackVanillaUid != 0)
                return QuestPinStore.Instance.IsPinnedQuest(entry.TrackVanillaUid);
            if (!string.IsNullOrEmpty(entry.TrackArcId))
                return QuestPinStore.Instance.IsModernArcPinned(entry.TrackArcId);
            if (!string.IsNullOrEmpty(entry.TrackObjectiveTitle))
                return QuestPinStore.Instance.IsModernObjectivePinned(entry.TrackObjectiveTitle);
            return false;
        }

        /// <summary>
        /// After Track/Untrack: refresh list chrome, detail TRACKED badge, secondary label, and bottom bar.
        /// </summary>
        void RefreshAfterTrackToggle()
        {
            bool pinned = IsDetailCurrentlyTracked();
            SetDetailTrackedBadge(pinned);
            if (secondaryAction != null && secondaryIsTrackAction && secondaryActionBtn != null)
            {
                secondaryActionBtn.Label.Text = TrackActionLabel(pinned);
                StyleActionButton(secondaryActionBtn, secondaryActionBtn.Label.Text);
                ApplyInlineActionVisibility();
            }
            RebuildListRows();
            lastLegendPromptText = null;
            EnsureControllerLegend();
            ApplyControllerLegendLayout();
            RelayoutDetailContent();
        }

        #endregion

        #region Controller legend letterbox

        void EnsureControllerLegend()
        {
            // Always keep the bottom legend bar available (gamepad + touch prompts).
            if (!controllerLegendAdded)
            {
                controllerLegendBar = new Panel
                {
                    BackgroundColor = ControllerLegendBg,
                    HorizontalAlignment = HorizontalAlignment.None,
                    VerticalAlignment = VerticalAlignment.None,
                    Enabled = false
                };
                controllerLegendAccent = new Panel
                {
                    BackgroundColor = ControllerLegendGold,
                    HorizontalAlignment = HorizontalAlignment.None,
                    VerticalAlignment = VerticalAlignment.None
                };
                controllerLegendBar.Components.Add(controllerLegendAccent);
                controllerLegendLabel = new TextLabel
                {
                    TextColor = ControllerLegendText,
                    ShadowColor = Color.clear,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Middle,
                    Position = Vector2.zero
                };
                controllerLegendBar.Components.Add(controllerLegendLabel);
                ParentPanel.Components.Add(controllerLegendBar);
                controllerLegendAdded = true;
            }
        }

        void ApplyControllerLegendLayout()
        {
            if (controllerLegendBar == null || controllerLegendLabel == null || ParentPanel == null)
                return;

            // Always paint a clean full-width bottom legend bar (NativePanel letterbox OR
            // the reserved ParentPanel bottom strip when NativePanel is disabled).
            Rect parentR = ParentPanel.Rectangle;
            float parentW = ParentPanel.Size.x;
            float parentH = ParentPanel.Size.y;
            if (parentW < 8f)
                parentW = parentR.width;
            if (parentH < 8f)
                parentH = parentR.height;

            // v6: full-width opaque 51 px legend bar.
            float barH = Mathf.Max(44f, 51f * (parentH / 1517f));
            float barY = parentH - barH;
            if (NativePanel != null && NativePanel.Enabled)
            {
                _ = NativePanel.Rectangle;
                Rect nativeR = NativePanel.Rectangle;
                float letterboxBelow = Mathf.Max(0f, parentR.yMax - nativeR.yMax);
                if (letterboxBelow >= 18f)
                {
                    barY = nativeR.yMax - parentR.yMin;
                    barH = letterboxBelow;
                }
            }

            float sx = Mathf.Max(1f, uiScale);
            float accentH = Mathf.Clamp(barH * 0.10f, 2f, 3f);
            if (footerLabel != null)
                footerLabel.Enabled = false;

            controllerLegendBar.Enabled = true;
            controllerLegendBar.BackgroundColor = ControllerLegendBg;
            controllerLegendBar.HorizontalAlignment = HorizontalAlignment.None;
            controllerLegendBar.VerticalAlignment = VerticalAlignment.None;
            controllerLegendBar.Position = new Vector2(0f, barY);
            controllerLegendBar.Size = new Vector2(parentW, barH);

            if (controllerLegendAccent != null)
            {
                controllerLegendAccent.Position = new Vector2(0f, 0f);
                controllerLegendAccent.Size = new Vector2(parentW, accentH);
                controllerLegendAccent.BackgroundColor = ControllerLegendGold;
            }

            string promptText = GetJournalControllerPrompt();
            float maxScaleForHeight = Mathf.Max(1.0f, ((barH - accentH) * 0.42f) / 7f);
            float textScale = Mathf.Clamp(0.80f * sx, 1.0f, Mathf.Min(4.2f, maxScaleForHeight));

            // Fit-to-width estimate without assigning Text (avoids RefreshLayout GC churn).
            float maxW = Mathf.Max(8f, parentW - 24f);
            float estW = promptText != null ? promptText.Length * 5.5f * textScale : 0f;
            if (estW > maxW && estW > 0.01f)
                textScale *= maxW / estW;

            bool layoutUnchanged =
                string.Equals(promptText, lastLegendPromptText, System.StringComparison.Ordinal)
                && Mathf.Abs(parentW - lastLegendParentW) < 0.05f
                && Mathf.Abs(barH - lastLegendBarH) < 0.05f
                && Mathf.Abs(textScale - lastLegendTextScale) < 0.001f;

            if (!layoutUnchanged)
            {
                lastLegendPromptText = promptText;
                lastLegendParentW = parentW;
                lastLegendBarH = barH;
                lastLegendTextScale = textScale;

                controllerLegendLabel.TextColor = ControllerLegendText;
                controllerLegendLabel.TextScale = textScale;
                controllerLegendLabel.Text = promptText;
            }

            // Center in the bar; nudge by half the accent so text sits clear of the gold line.
            // Do not force Size — leave TextLabel auto size from RefreshLayout so Center/Middle work.
            controllerLegendLabel.HorizontalAlignment = HorizontalAlignment.Center;
            controllerLegendLabel.VerticalAlignment = VerticalAlignment.Middle;
            controllerLegendLabel.Position = new Vector2(0f, accentH * 0.5f);

            if (footerLabel != null)
                footerLabel.Enabled = false;
        }

        void RefreshFooter()
        {
            if (footerLabel == null || (controllerLegendBar != null && controllerLegendBar.Enabled))
                return;
            footerLabel.Text = GetJournalControllerPrompt();
        }

        string GetJournalControllerPrompt()
        {
            string trackBit = secondaryIsTrackAction
                ? (IsDetailCurrentlyTracked() ? " | X Untrack" : " | X Track")
                : string.Empty;
            switch (tab)
            {
                case Tab.Quests:
                {
                    string doneLabel = showFinishedQuests ? "RT Hide Done" : "RT Show Done";
                    string scrollBit = detailCanScroll ? " | R-Stick Scroll" : string.Empty;
                    // Keep Track/Untrack near the middle of the prompt when a quest can be pinned.
                    string trackInline = secondaryIsTrackAction
                        ? (IsDetailCurrentlyTracked() ? "X Untrack" : "X Track")
                        : "X Track";
                    return ModernMenuStyle.GamepadPrompt(
                        "D-Pad Select | LB/RB Tabs | A Action | " + trackInline + " | Y Notebook | " + doneLabel + scrollBit + " | B Close",
                        "Tap row   Finished   Close");
                }
                case Tab.Town:
                    return ModernMenuStyle.GamepadPrompt(
                        "D-Pad Select | LB/RB Tabs" + (detailCanScroll ? " | R-Stick Scroll" : string.Empty) + " | B Close",
                        "Tap row / tabs   Close");
                case Tab.Contracts:
                    return ModernMenuStyle.GamepadPrompt(
                        "Tap Row / D-Pad: Select   |   LB/RB: Tabs   |   A: Travel Map   |   X: Track   |   Y: Local Board   |   B: Close",
                        "Tap Row / D-Pad: Select   |   LB/RB: Tabs   |   A: Travel Map   |   X: Track   |   Y: Local Board   |   B: Close");
                case Tab.Status:
                    return ModernMenuStyle.GamepadPrompt(
                        "D-Pad Select | LB/RB Tabs" + (detailCanScroll ? " | R-Stick Scroll" : string.Empty) + " | B Close",
                        "Tap row / tabs   Close");
                default:
                    return ModernMenuStyle.GamepadPrompt(
                        "D-Pad Select | LB/RB Tabs | B Close",
                        "Tap row / tabs   Close");
            }
        }

        #endregion
    }
}