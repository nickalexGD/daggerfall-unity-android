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
            public string MetaLine;
            public Color? LabelColor;
            public System.Action OnSelect;
            /// <summary>Vanilla quest UID to match against QuestPinStore, or 0.</summary>
            public ulong TrackVanillaUid;
            /// <summary>Living Iliac Bay arc id for modern pin matching.</summary>
            public string TrackArcId;
            /// <summary>Contract / freeform modern objective title for pin matching.</summary>
            public string TrackObjectiveTitle;
            public ModernContractState Contract;
        }

        const float RefW = 2009f;
        const float RefH = 1517f;

        static readonly Color CardBg = ModernV7Chrome.BgDeep;
        static readonly Color EdgeWhisper = ModernV7Chrome.HeaderHairline;
        static readonly Color ColumnBg = ModernV7Chrome.BgPanel;
        static readonly Color DetailBg = ModernV7Chrome.BgPanel;
        static readonly Color RowBg = ModernV7Chrome.BgCard;
        static readonly Color RowFocus = ModernV7Chrome.BgCardHover;
        static readonly Color RowFocusBorder = ModernV7Chrome.BgCardHover;
        static readonly Color RowFocusText = ModernV7Chrome.TextIvory;
        static readonly Color RowIdleBorder = new Color(0f, 0f, 0f, 0f);
        static readonly Color Gold = ModernV7Chrome.Gold;
        static readonly Color GoldSoft = ModernV7Chrome.GoldSoft;
        static readonly Color ReadyGold = ModernV7Chrome.Hex("C9B27A");
        static readonly Color ActiveBlue = ModernV7Chrome.Hex("CFC3AC");
        static readonly Color DoneSage = ModernV7Chrome.Hex("6BC48A");
        static readonly Color ChipIdle = new Color(0.12f, 0.13f, 0.17f, 0.0f);
        static readonly Color ChipActive = ModernV7Chrome.Hex("221E17");
        static readonly Color ActionGold = ModernV7Chrome.Hex("3A2F1B");
        static readonly Color ActionMapBg = ModernV7Chrome.Hex("1B2A2E");
        static readonly Color ActionMapText = ModernV7Chrome.Hex("CFE3E6");
        static readonly Color ActionAbandonBg = ModernV7Chrome.Hex("221E19");
        static readonly Color ActionAbandonText = ModernV7Chrome.TextIvory;
        static readonly Color StatusPillBg = ModernV7Chrome.Hex("2A2419");
        static readonly Color ObjectiveStripBg = ModernV7Chrome.Hex("221E18");
        static readonly Color TabActiveFill = ModernV7Chrome.Hex("221E17");
        static readonly Color TextPrimary = ModernV7Chrome.TextIvory;
        static readonly Color TextCardUnselected = ModernV7Chrome.Hex("DDD4C4");
        static readonly Color TextBody = ModernV7Chrome.Hex("E4DCCE");
        static readonly Color TextMuted = ModernV7Chrome.TextStone;
        static readonly Color TextMeta = ModernV7Chrome.Hex("B9AE9C");
        static readonly Color TextMetaDetail = ModernV7Chrome.Hex("BDB2A0");
        static readonly Color GoldReward = ModernV7Chrome.Hex("DCC58C");
        static readonly Color Hairline = ModernV7Chrome.Hex("342E25");
        static readonly Color ThreatLabelColor = ModernV7Chrome.Hex("D5DCE4");
        static readonly Color PillFill = ModernV7Chrome.Hex("2A2419");
        static readonly Color PillBorder = ModernV7Chrome.Hex("5A4B2C");
        static readonly Color PillText = ModernV7Chrome.Hex("D9C48E");
        static readonly Color PillActiveFill = ModernV7Chrome.Hex("2A251D");
        static readonly Color PillActiveBorder = ModernV7Chrome.Hex("4A4133");
        static readonly Color PillActiveText = ModernV7Chrome.Hex("CFC3AC");
        static readonly Color PillTrackedFill = ModernV7Chrome.Gold;
        static readonly Color PillTrackedText = ModernV7Chrome.Hex("1A160F");
        static readonly Color KeycapFill = ModernV7Chrome.KeycapFill;
        static readonly Color KeycapBorder = ModernV7Chrome.Hex("5A4F3E");
        static readonly Color ButtonPrimaryBorder = ModernV7Chrome.Hex("8A7239");
        static readonly Color ButtonPrimaryText = ModernV7Chrome.Hex("F1DDA6");
        static readonly Color ButtonSecondaryBorder = ModernV7Chrome.Hex("3E5A61");
        static readonly Color CloseFill = ModernV7Chrome.Hex("221E19");
        static readonly Color CloseBorder = ModernV7Chrome.Hex("443C30");
        static readonly Color CalloutSurface = ModernV7Chrome.Hex("221E18");
        static readonly Color BetterGreen = ModernV7Chrome.Hex("6BC48A");

        static readonly Color ControllerLegendBg = ModernV7Chrome.LegendBar;
        static readonly Color ControllerLegendGold = ModernV7Chrome.HeaderHairline;
        static readonly Color ControllerLegendText = ModernV7Chrome.LegendText;

        static readonly Color TrackedGold = ModernV7Chrome.Gold;
        static readonly Color TrackedTitleGold = ModernV7Chrome.TextIvory;
        static readonly Color TrackedBadgeBg = ModernV7Chrome.Gold;
        static readonly Color TrackedBadgeText = ModernV7Chrome.Hex("1A160F");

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

        Panel headerBar;
        Panel headerHairline;
        Panel tabBar;
        Panel tabBarHairline;
        Panel lbKeycap;
        TextLabel lbKeycapLabel;
        Panel rbKeycap;
        TextLabel rbKeycapLabel;
        readonly Panel[] tabActiveFills = new Panel[TabCount];
        Panel closeKeycap;
        TextLabel closeKeycapLabel;
        TextLabel listCountLabel;
        Panel listHeadingRule;
        Panel leftColumn;
        Panel listHost;
        readonly List<Panel> rowShells = new List<Panel>();
        readonly List<Panel> rowAccentBars = new List<Panel>();
        readonly List<Button> rowButtons = new List<Button>();
        readonly List<TextLabel> rowTitleLabels = new List<TextLabel>();
        readonly List<TextLabel> rowMetaLabels = new List<TextLabel>();
        readonly List<Panel> rowTrackedPills = new List<Panel>();
        readonly List<Panel> rowActivePills = new List<Panel>();
        Panel listScrollTrack;
        Panel listScrollThumb;
        bool listDragging;
        Vector2 listDragLast;
        readonly List<ListEntry> listEntries = new List<ListEntry>();
        readonly List<StoryRow> storyRows = new List<StoryRow>();
        readonly List<UnifiedRow> unifiedRows = new List<UnifiedRow>();
        readonly List<TextFile.Token[]> finishedVanillaQuests = new List<TextFile.Token[]>();
        readonly List<TextLabel> statusStatLabels = new List<TextLabel>();
        /// <summary>Parallel to statusStatLabels — right-column standing text for faction rows (null otherwise).</summary>
        readonly List<TextLabel> statusStatValueLabels = new List<TextLabel>();
        /// <summary>Subtle hairline under each two-column faction row.</summary>
        readonly List<Panel> statusStatRowRules = new List<Panel>();
        readonly List<TextLabel> detailBodyParagraphLabels = new List<TextLabel>();
        // Cached Status-tab category payloads keyed by list entry Id.
        readonly Dictionary<string, string[]> statusCategoryLines = new Dictionary<string, string[]>();
        int contentListCount;
        /// <summary>Encoded Status-tab faction row marker (name + standing columns).</summary>
        const string FactionRowMarker = "\u001FFACTION\u001F";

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
        Panel detailHairline;
        Panel detailThreatSeal;
        TextLabel detailThreatGlyph;
        TextLabel detailThreatName;
        TextLabel detailThreatTier;
        Panel detailFactionRule;
        TextLabel detailFactionLabel;
        TextLabel detailFactionText;
        Panel detailFooterRule;
        Panel primaryKeycap;
        TextLabel primaryKeycapLabel;
        Panel secondaryKeycap;
        TextLabel secondaryKeycapLabel;
        ModernContractState detailContract;
        float layoutOx;
        float layoutOy;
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
        /// <summary>Deferred Status category id for CI selection before Setup completes.</summary>
        string pendingStatusCategoryForVerification;
        bool showFinishedQuests;
        bool isSelectingEntry;
        float uiScale = 1f;
        float v7Scale = 1f;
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
            ParentPanel.BackgroundColor = CardBg;
            // v7 chrome lives on ParentPanel at 1:1 screen pixels. Never Petrock / IM Fell.
            if (NativePanel != null)
                NativePanel.Enabled = false;
            ModernV7Fonts.Ensure();
            ResolveUiScale();

            panel = new Panel
            {
                HorizontalAlignment = HorizontalAlignment.None,
                VerticalAlignment = VerticalAlignment.None,
                BackgroundColor = CardBg
            };
            panel.Outline.Enabled = false;
            ParentPanel.Components.Add(panel);

            headerBar = new Panel { BackgroundColor = ModernV7Chrome.HeaderBar };
            panel.Components.Add(headerBar);
            headerHairline = new Panel { BackgroundColor = ModernV7Chrome.HeaderHairline };
            panel.Components.Add(headerHairline);

            titleLabel = MakeHeaderLabel(panel, Vector2.zero, "Chronicle", ModernV7Chrome.TitleGold, 42f);
            subtitleLabel = MakeBodyLabel(panel, Vector2.zero,
                "Quest Journal · Accepted contracts trackable anywhere",
                TextMuted, 24f);
            subtitleLabel.WrapText = true;
            subtitleLabel.WrapWords = true;

            closeBtn = MakeFlatButton(panel, new Rect(0, 0, 46, 12), "Close", CloseFill);
            closeBtn.Label.TextColor = TextPrimary;
            closeBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                CloseWindow();
            };
            closeKeycap = MakeKeycap(panel, "B", out closeKeycapLabel);

            tabBar = new Panel { BackgroundColor = ModernV7Chrome.HeaderBar };
            panel.Components.Add(tabBar);
            tabBarHairline = new Panel { BackgroundColor = ModernV7Chrome.HeaderHairline };
            panel.Components.Add(tabBarHairline);
            lbKeycap = MakeKeycap(panel, "LB", out lbKeycapLabel);
            rbKeycap = MakeKeycap(panel, "RB", out rbKeycapLabel);

            BuildTabBar();

            leftColumn = new Panel
            {
                BackgroundColor = ColumnBg,
            };
            leftColumn.Outline.Enabled = false;
            panel.Components.Add(leftColumn);

            pageLabel = MakeBodyLabel(leftColumn, Vector2.zero, "CONTRACTS", GoldSoft, 20f);
            ModernV7Fonts.Apply(pageLabel, ModernV7Fonts.GaramondSemiBold, 20f, v7Scale);
            listCountLabel = MakeBodyLabel(leftColumn, Vector2.zero, string.Empty, TextMuted, 22f);
            listCountLabel.HorizontalAlignment = HorizontalAlignment.None;
            listCountLabel.VerticalAlignment = VerticalAlignment.None;
            listHeadingRule = new Panel { BackgroundColor = Hairline };
            leftColumn.Components.Add(listHeadingRule);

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

            footerLabel = MakeBodyLabel(panel, Vector2.zero, string.Empty, TextMuted, 21f);
            footerLabel.Enabled = false;

            chromeBuilt = true;
            Debug.Log("[UnityVisualVerification] ModernChronicleWindow.Setup: chrome built, applying layout");
            ApplyParentPanelChromeLayout();
            EnsureControllerLegend();
            RefreshFooter();
            Debug.Log("[UnityVisualVerification] ModernChronicleWindow.Setup: RebuildTab begin (tab=" + tab + ")");
            RebuildTab();
            Debug.Log("[UnityVisualVerification] ModernChronicleWindow.Setup: RebuildTab done, entries=" + listEntries.Count);
        }

        /// <summary>CI helper: current detail title text (empty-state / status checks).</summary>
        public string DetailTitleTextForVerification
        {
            get { return detailTitleLabel != null ? (detailTitleLabel.Text ?? string.Empty) : string.Empty; }
        }

        /// <summary>CI helper: current detail body text (empty-state Local Board hint).</summary>
        public string DetailBodyTextForVerification
        {
            get
            {
                if (!string.IsNullOrEmpty(currentDetailBodyText))
                    return currentDetailBodyText;
                return detailBodyLabel != null ? (detailBodyLabel.Text ?? string.Empty) : string.Empty;
            }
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

        /// <summary>
        /// CI helper: open Status and select a category by id suffix
        /// (e.g. "deeds_relics", "standing_law") or full "status_…" id.
        /// Safe to call before Setup — selection applies on the next RebuildTab.
        /// </summary>
        public bool SelectStatusCategoryForVerification(string categoryKey)
        {
            if (string.IsNullOrEmpty(categoryKey))
                return false;
            string id = categoryKey.StartsWith("status_", System.StringComparison.Ordinal)
                ? categoryKey
                : "status_" + categoryKey;
            pendingStatusCategoryForVerification = id;
            SetTabForVerification(3);
            if (chromeBuilt)
                return ApplyPendingStatusCategoryForVerification();
            return true;
        }

        bool ApplyPendingStatusCategoryForVerification()
        {
            if (string.IsNullOrEmpty(pendingStatusCategoryForVerification))
                return false;
            string id = pendingStatusCategoryForVerification;
            pendingStatusCategoryForVerification = null;
            for (int i = 0; i < listEntries.Count; i++)
            {
                if (!string.Equals(listEntries[i].Id, id, System.StringComparison.Ordinal))
                    continue;
                focusIndex = i;
                if (focusIndex < listOffset)
                    listOffset = focusIndex;
                if (focusIndex >= listOffset + MaxVisibleRows)
                    listOffset = Mathf.Max(0, focusIndex - MaxVisibleRows + 1);
                RebuildListRows();
                SelectFocusedEntry();
                return true;
            }
            return false;
        }

        /// <summary>
        /// CI helper: Status title bottom must sit strictly above the first body row
        /// (Nick playtest: DEEDS &amp; RELICS overlapping "Foes Defeated").
        /// </summary>
        public bool TryAssertStatusTitleAboveBody(out string detail)
        {
            detail = string.Empty;
            if (detailTitleLabel == null || !detailTitleLabel.Enabled
                || string.IsNullOrEmpty(detailTitleLabel.Text))
            {
                detail = "detail title missing";
                return false;
            }
            if (statusStatLabels == null || statusStatLabels.Count == 0 || statusStatLabels[0] == null)
            {
                detail = "status body rows missing";
                return false;
            }

            detailTitleLabel.RefreshLayout();
            statusStatLabels[0].RefreshLayout();
            float titleH = Mathf.Max(detailTitleLabel.Size.y, detailTitleLabel.TextHeight, Ui(44f));
            float titleBottom = detailTitleLabel.Position.y + titleH;
            float bodyTop = detailViewportTop + statusStatLabels[0].Position.y;
            float gap = bodyTop - titleBottom;
            if (gap < -0.5f)
            {
                detail = string.Format(
                    "title/body overlap: titleBottom={0:0.##} bodyTop={1:0.##} gap={2:0.##} title='{3}' body='{4}'",
                    titleBottom, bodyTop, gap,
                    TruncateVerifyText(detailTitleLabel.Text, 32),
                    TruncateVerifyText(statusStatLabels[0].Text, 32));
                return false;
            }
            detail = string.Format(
                "ok titleBottom={0:0.##} bodyTop={1:0.##} gap={2:0.##}",
                titleBottom, bodyTop, gap);
            return true;
        }

        /// <summary>
        /// CI helper: Standing &amp; Law faction rows must be two-column (name left, status fixed-X).
        /// </summary>
        public bool TryAssertFactionStandingColumns(out string detail)
        {
            detail = string.Empty;
            int factionRows = 0;
            float statusColX = -1f;
            for (int i = 0; i < statusStatLabels.Count; i++)
            {
                TextLabel nameLbl = statusStatLabels[i];
                TextLabel valueLbl = i < statusStatValueLabels.Count ? statusStatValueLabels[i] : null;
                if (nameLbl == null || valueLbl == null || !valueLbl.Enabled)
                    continue;
                factionRows++;
                nameLbl.RefreshLayout();
                valueLbl.RefreshLayout();
                if (string.IsNullOrEmpty(nameLbl.Text) || string.IsNullOrEmpty(valueLbl.Text))
                {
                    detail = "faction row missing name/status text";
                    return false;
                }
                // Name must not embed the standing blob (old single-line format).
                if (nameLbl.Text.IndexOf(':') >= 0 || nameLbl.Text.IndexOf('(') >= 0)
                {
                    detail = "faction name column still combined: " + TruncateVerifyText(nameLbl.Text, 40);
                    return false;
                }
                if (statusColX < 0f)
                    statusColX = valueLbl.Position.x;
                else if (Mathf.Abs(valueLbl.Position.x - statusColX) > 1.5f)
                {
                    detail = string.Format(
                        "status column X drift: expected {0:0.##} got {1:0.##} for '{2}'",
                        statusColX, valueLbl.Position.x, TruncateVerifyText(nameLbl.Text, 24));
                    return false;
                }
                // Zero horizontal clipping / ellipsis.
                if (valueLbl.Text.IndexOf('…') >= 0 || valueLbl.Text.IndexOf("...") >= 0)
                {
                    detail = "status column truncated: " + TruncateVerifyText(valueLbl.Text, 40);
                    return false;
                }
                float nameRight = nameLbl.Position.x + Mathf.Max(nameLbl.TextWidth, nameLbl.Size.x * 0.25f);
                // Only flag when TextWidth is known (glyphs bound); skip soft zero-width probes.
                if (nameLbl.TextWidth > 8f && nameRight > valueLbl.Position.x - 2f)
                {
                    detail = string.Format(
                        "name overlaps status column: '{0}' nameR={1:0.##} statusX={2:0.##}",
                        TruncateVerifyText(nameLbl.Text, 24),
                        nameRight,
                        valueLbl.Position.x);
                    return false;
                }
            }
            if (factionRows < 5)
            {
                detail = "expected ≥5 two-column faction rows, got " + factionRows;
                return false;
            }
            detail = string.Format("ok factionRows={0} statusColX={1:0.##}", factionRows, statusColX);
            return true;
        }

        static string TruncateVerifyText(string text, int maxChars)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;
            string t = text.Replace('\n', ' ').Trim();
            if (t.Length <= maxChars)
                return t;
            return t.Substring(0, maxChars - 1) + "…";
        }

        void BuildTabBar()
        {
            string[] labels = { "Active", "Town", "Contracts", "Status" };
            for (int i = 0; i < TabCount; i++)
            {
                int captured = i;
                Panel fill = new Panel { BackgroundColor = TabActiveFill, Enabled = false };
                panel.Components.Add(fill);
                tabActiveFills[i] = fill;

                Button chip = MakeFlatButton(panel, new Rect(0, 0, 40, 11), labels[i], Color.clear);
                chip.Label.TextColor = TextMuted;
                ModernV7Fonts.Apply(chip, ModernV7Fonts.GaramondMedium, 30f, v7Scale);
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
            detailTitleLabel = MakeHeaderLabel(detailPanel, Vector2.zero, string.Empty, ModernV7Chrome.DetailTitleGold, 44f);
            detailTitleLabel.WrapText = true;
            detailTitleLabel.WrapWords = true;

            detailStatusPill = new Panel
            {
                BackgroundColor = PillFill,
                Enabled = false,
            };
            detailStatusPill.Outline.Enabled = true;
            detailStatusPill.Outline.Color = PillBorder;
            detailPanel.Components.Add(detailStatusPill);

            detailMetaLabel = MakeBodyLabel(detailPanel, Vector2.zero, string.Empty, PillText, 19f);
            // Alignment is applied after reparenting into detailStatusPill (Middle is safe there).
            detailMetaLabel.HorizontalAlignment = HorizontalAlignment.None;
            detailMetaLabel.VerticalAlignment = VerticalAlignment.None;

            detailStageLabel = MakeBodyLabel(detailPanel, Vector2.zero, string.Empty, TextMetaDetail, 27f);
            detailStageLabel.WrapText = true;
            detailStageLabel.WrapWords = true;

            // Separate venue/location line — DFU TextLabel ignores "\n", so Due + Location
            // must never share one label (they would mash as "Due: 7d leftLocation: ...").
            detailVenueLabel = MakeBodyLabel(detailPanel, Vector2.zero, string.Empty, TextMetaDetail, 27f);
            detailVenueLabel.WrapText = true;
            detailVenueLabel.WrapWords = true;
            detailVenueLabel.Enabled = false;

            detailContractStakesLabel = MakeBodyLabel(detailPanel, Vector2.zero, string.Empty,
                TextMetaDetail, 27f);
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
            detailBodyLabel = MakeBodyLabel(detailViewportPanel, Vector2.zero, string.Empty, TextBody, 31f);
            detailBodyLabel.WrapText = true;
            detailBodyLabel.WrapWords = true;
            ApplyDetailLabelClip(detailBodyLabel);

            // Do not ApplyPanelClip textured panels — CustomParent clip zeros Panel.BackgroundTexture
            // the same way ClipTo wiped the Contract Board detail seal. Labels use ApplyDetailLabelClip.
            detailObjectiveStrip = new Panel
            {
                BackgroundColor = Color.clear,
                Enabled = false,
            };
            detailObjectiveStrip.Outline.Enabled = false;
            detailViewportPanel.Components.Add(detailObjectiveStrip);

            detailObjectiveAccent = new Panel
            {
                BackgroundColor = Gold,
                Enabled = false,
            };
            detailViewportPanel.Components.Add(detailObjectiveAccent);

            detailObjectiveHeader = MakeBodyLabel(detailViewportPanel, Vector2.zero, "CURRENT OBJECTIVE", GoldSoft, 20f);
            ModernV7Fonts.Apply(detailObjectiveHeader, ModernV7Fonts.GaramondSemiBold, 20f, v7Scale);
            detailObjectiveHeader.Enabled = false;
            ApplyDetailLabelClip(detailObjectiveHeader);

            detailObjectiveLabel = MakeBodyLabel(detailViewportPanel, Vector2.zero, string.Empty, TextPrimary, 32f);
            ModernV7Fonts.Apply(detailObjectiveLabel, ModernV7Fonts.GaramondMedium, 32f, v7Scale);
            detailObjectiveLabel.WrapText = true;
            detailObjectiveLabel.WrapWords = true;
            ApplyDetailLabelClip(detailObjectiveLabel);

            // Pinned below the clipped scroll viewport so "Tracking: ..." is never half-sliced.
            detailStatusLine = MakeBodyLabel(detailPanel, Vector2.zero, string.Empty, DoneSage, 22f);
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
                TextMuted,
                21f);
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
                Text = "TRACKED",
                TextColor = TrackedBadgeText,
                ShadowColor = Color.clear,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Middle,
                Position = Vector2.zero,
            };
            ModernV7Fonts.Apply(detailTrackedBadgeLabel, ModernV7Fonts.GaramondSemiBold, 19f, v7Scale);
            detailTrackedBadge.Components.Add(detailTrackedBadgeLabel);

            detailHairline = new Panel { BackgroundColor = Hairline, Enabled = false };
            detailPanel.Components.Add(detailHairline);
            detailThreatSeal = new Panel { BackgroundColor = Color.clear, Enabled = false };
            detailPanel.Components.Add(detailThreatSeal);
            detailThreatGlyph = MakeBodyLabel(detailThreatSeal, Vector2.zero, "III", ModernV7Chrome.SealSilver, 22f);
            ModernV7Fonts.Apply(detailThreatGlyph, ModernV7Fonts.GaramondSemiBold, 22f, v7Scale);
            detailThreatGlyph.HorizontalAlignment = HorizontalAlignment.None;
            detailThreatGlyph.VerticalAlignment = VerticalAlignment.None;
            detailThreatName = MakeBodyLabel(detailPanel, Vector2.zero, string.Empty, ThreatLabelColor, 28f);
            ModernV7Fonts.Apply(detailThreatName, ModernV7Fonts.GaramondSemiBold, 28f, v7Scale);
            detailThreatName.Enabled = false;
            detailThreatTier = MakeBodyLabel(detailPanel, Vector2.zero, string.Empty, TextMuted, 23f);
            detailThreatTier.Enabled = false;
            detailFactionRule = new Panel { BackgroundColor = Hairline, Enabled = false };
            detailPanel.Components.Add(detailFactionRule);
            detailFactionLabel = MakeBodyLabel(detailPanel, Vector2.zero, "FACTION IMPACT", GoldSoft, 20f);
            ModernV7Fonts.Apply(detailFactionLabel, ModernV7Fonts.GaramondSemiBold, 20f, v7Scale);
            detailFactionLabel.Enabled = false;
            detailFactionText = MakeBodyLabel(detailPanel, Vector2.zero, string.Empty, TextMetaDetail, 27f);
            detailFactionText.Enabled = false;
            detailFooterRule = new Panel { BackgroundColor = Hairline };
            detailPanel.Components.Add(detailFooterRule);
            primaryKeycap = MakeKeycap(detailPanel, "A", out primaryKeycapLabel);
            secondaryKeycap = MakeKeycap(detailPanel, "X", out secondaryKeycapLabel);
        }

        float Ui(float native)
        {
            return native * v7Scale;
        }

        float Ts(float nativeScale)
        {
            return nativeScale * v7Scale;
        }

        float Rx(float refX)
        {
            return layoutOx + refX * v7Scale;
        }

        float Ry(float refY)
        {
            return layoutOy + refY * v7Scale;
        }

        void ResolveUiScale()
        {
            float ws = 2009f;
            float hs = 1517f;
            if (ParentPanel != null)
            {
                if (ParentPanel.Size.x > 8f)
                    ws = ParentPanel.Size.x;
                if (ParentPanel.Size.y > 8f)
                    hs = ParentPanel.Size.y;
            }
            v7Scale = Mathf.Min(ws / RefW, hs / RefH);
            if (v7Scale < 0.35f)
                v7Scale = 0.35f;
            uiScale = v7Scale;
            layoutOx = (ws - RefW * v7Scale) * 0.5f;
            layoutOy = (hs - RefH * v7Scale) * 0.5f;
            ListRowHeight = Ui(126f);
            ListRowPitch = Ui(142f);
            DetailButtonReserve = Ui(88f);
            DetailPadX = Ui(48f);
            DetailScrollBarW = Mathf.Max(3f, Ui(4f));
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

            float s = v7Scale;
            float hair = Mathf.Max(1f, Mathf.Round(1f * s));

            panel.HorizontalAlignment = HorizontalAlignment.None;
            panel.VerticalAlignment = VerticalAlignment.None;
            panel.Position = Vector2.zero;
            panel.Size = new Vector2(parentW, parentH);
            panel.BackgroundColor = CardBg;
            panel.Outline.Enabled = false;
            ParentPanel.BackgroundColor = CardBg;

            if (headerBar != null)
            {
                headerBar.Position = new Vector2(0f, 0f);
                headerBar.Size = new Vector2(parentW, Mathf.Max(Ui(84f), Ry(84f)));
                headerBar.BackgroundColor = ModernV7Chrome.HeaderBar;
            }
            if (headerHairline != null)
            {
                headerHairline.Position = new Vector2(0f, Ry(84f) - hair);
                headerHairline.Size = new Vector2(parentW, hair);
            }

            if (titleLabel != null)
            {
                // Parent is full-screen `panel` at (0,0) — use Ui() only (not Rx/Ry) for children.
                ModernV7Fonts.Apply(titleLabel, ModernV7Fonts.CinzelMedium, 42f, s);
                titleLabel.TextColor = ModernV7Chrome.TitleGold;
                titleLabel.Text = "Chronicle";
                titleLabel.WrapText = false;
                titleLabel.VerticalAlignment = VerticalAlignment.None;
                titleLabel.HorizontalAlignment = HorizontalAlignment.None;
                titleLabel.RefreshLayout();
                float titleH = Mathf.Max(titleLabel.TextHeight, Ui(32f));
                titleLabel.Size = new Vector2(Ui(900f), titleH);
                titleLabel.Position = new Vector2(
                    Ui(48f),
                    Ui(84f * 0.5f - 17f) - titleH * 0.5f + ModernV7Chrome.OpticalCenterNudgeY(titleH));
            }
            if (subtitleLabel != null)
            {
                ModernV7Fonts.Apply(subtitleLabel, ModernV7Fonts.GaramondRegular, 24f, s);
                subtitleLabel.TextColor = TextMuted;
                subtitleLabel.WrapText = false;
                subtitleLabel.VerticalAlignment = VerticalAlignment.None;
                subtitleLabel.HorizontalAlignment = HorizontalAlignment.None;
                subtitleLabel.RefreshLayout();
                float subH = Mathf.Max(subtitleLabel.TextHeight, Ui(20f));
                subtitleLabel.Size = new Vector2(Ui(1100f), subH);
                subtitleLabel.MaxWidth = Mathf.Max(40, (int)Ui(1100f));
                subtitleLabel.Position = new Vector2(
                    Ui(49f),
                    Ui(84f * 0.5f + 25f) - subH * 0.5f + ModernV7Chrome.OpticalCenterNudgeY(subH));
            }
            if (closeBtn != null)
            {
                float closeW = Ui(140f);
                float closeH = Ui(54f);
                float closeX = Rx(1961f) - closeW;
                float closeY = (Ry(84f) - closeH) * 0.5f;
                closeBtn.Position = new Vector2(closeX, closeY);
                closeBtn.Size = new Vector2(closeW, closeH);
                closeBtn.BackgroundColor = Color.clear;
                closeBtn.BackgroundTexture = ModernV7Chrome.RoundedCard(
                    Mathf.Max(8, Mathf.RoundToInt(closeW)),
                    Mathf.Max(8, Mathf.RoundToInt(closeH)),
                    Mathf.Max(2, Mathf.RoundToInt(6f * s)),
                    CloseFill, CloseBorder, Mathf.Max(1, Mathf.RoundToInt(hair)));
                closeBtn.Label.Text = "Close";
                closeBtn.Label.TextColor = TextPrimary;
                ModernV7Fonts.Apply(closeBtn, ModernV7Fonts.GaramondSemiBold, 25f, s);
                closeBtn.Label.RefreshLayout();
                float closeLblH = Mathf.Max(closeBtn.Label.TextHeight, Ui(24f));
                closeBtn.Label.HorizontalAlignment = HorizontalAlignment.None;
                closeBtn.Label.VerticalAlignment = VerticalAlignment.None;
                closeBtn.Label.Position = new Vector2(
                    Ui(22f),
                    (closeH - closeLblH) * 0.5f + ModernV7Chrome.OpticalCenterNudgeY(closeLblH));
                LayoutKeycap(closeKeycap, closeKeycapLabel, closeX + Ui(92f), closeY + (closeH - Ui(30f)) * 0.5f, "B", s);
            }

            if (tabBar != null)
            {
                tabBar.Position = new Vector2(0f, Ry(84f));
                tabBar.Size = new Vector2(parentW, Ui(56f));
                tabBar.BackgroundColor = ModernV7Chrome.HeaderBar;
            }
            // Keep the tab strip flush under a full-width header even when letterboxed.
            if (tabBarHairline != null)
            {
                tabBarHairline.Position = new Vector2(0f, Ry(140f) - hair);
                tabBarHairline.Size = new Vector2(parentW, hair);
            }
            LayoutKeycap(lbKeycap, lbKeycapLabel, Rx(48f), Ry(112f) - Ui(15f), "LB", s);
            float rbW = KeycapWidth("RB", s);
            LayoutKeycap(rbKeycap, rbKeycapLabel, Rx(1961f) - rbW, Ry(112f) - Ui(15f), "RB", s);

            float tabSlot0 = 150f;
            float tabSlotW = (1859f - 150f) / 4f;
            for (int i = 0; i < TabCount; i++)
            {
                float slotCenter = tabSlot0 + tabSlotW * (i + 0.5f);
                string tabText = tabButtons[i] != null && tabButtons[i].Label != null
                    ? tabButtons[i].Label.Text : string.Empty;
                float textW = ModernV7Chrome.ApproximateTextWidth(tabText, 30f * s);
                float fillW = textW + Ui(68f);
                float fillX = Rx(slotCenter) - fillW * 0.5f;
                if (tabActiveFills[i] != null)
                {
                    tabActiveFills[i].Position = new Vector2(fillX, Ry(90f));
                    tabActiveFills[i].Size = new Vector2(fillW, Ui(44f));
                    tabActiveFills[i].BackgroundTexture = ModernV7Chrome.RoundedRect(
                        Mathf.Max(8, Mathf.RoundToInt(fillW)),
                        Mathf.Max(8, Mathf.RoundToInt(Ui(44f))),
                        Mathf.Max(2, Mathf.RoundToInt(6f * s)),
                        TabActiveFill, TabActiveFill, 0);
                    tabActiveFills[i].BackgroundColor = Color.clear;
                }
                if (tabButtons[i] != null)
                {
                    tabButtons[i].Position = new Vector2(Rx(slotCenter) - Ui(tabSlotW * 0.5f), Ry(84f));
                    tabButtons[i].Size = new Vector2(Ui(tabSlotW), Ui(56f));
                    tabButtons[i].Label.HorizontalAlignment = HorizontalAlignment.Center;
                    tabButtons[i].Label.VerticalAlignment = VerticalAlignment.Middle;
                    bool on = i == (int)tab;
                    ModernV7Fonts.Apply(tabButtons[i],
                        on ? ModernV7Fonts.GaramondSemiBold : ModernV7Fonts.GaramondMedium,
                        30f, s);
                    tabButtons[i].Label.TextColor = on ? ModernV7Chrome.DetailTitleGold : TextMuted;
                }
                if (tabUnderlines[i] != null)
                {
                    float underW = textW + Ui(20f);
                    tabUnderlines[i].Position = new Vector2(Rx(slotCenter) - underW * 0.5f, Ry(137f));
                    tabUnderlines[i].Size = new Vector2(underW, Mathf.Max(2f, Ui(3f)));
                    tabUnderlines[i].BackgroundColor = Gold;
                }
            }

            float contentTop = Ry(168f);
            float contentH = Ui(1433f - 168f);
            float leftX = Rx(36f);
            float leftW = Ui(727f);
            float rightX = Rx(787f);
            float rightW = Ui(1186f);

            ApplyRoundedPane(leftColumn, leftX, contentTop, leftW, contentH, s);
            ApplyRoundedPane(detailPanel, rightX, contentTop, rightW, contentH, s);
            detailPanelW = rightW;
            detailPanelH = contentH;

            LayoutListHeading(leftW, s);
            if (listHeadingRule != null)
            {
                listHeadingRule.Position = new Vector2(Ui(28f), Ui(72f));
                listHeadingRule.Size = new Vector2(leftW - Ui(56f), hair);
            }

            float listTop = Ui(96f);
            if (listHost != null)
            {
                listHost.Position = new Vector2(0f, listTop);
                listHost.Size = new Vector2(leftW, contentH - listTop);
            }
            if (listScrollTrack != null)
            {
                listScrollTrack.Position = new Vector2(leftW - Ui(10f), listTop);
                listScrollTrack.Size = new Vector2(DetailScrollBarW, contentH - listTop);
            }
            if (listScrollThumb != null)
            {
                listScrollThumb.Position = new Vector2(leftW - Ui(10f), listTop);
                listScrollThumb.Size = new Vector2(DetailScrollBarW, Ui(24f));
            }

            MaxVisibleRows = Mathf.Max(4, Mathf.FloorToInt((contentH - listTop - Ui(8f)) / ListRowPitch));

            if (finishedToggleBtn != null)
            {
                finishedToggleBtn.Position = new Vector2(rightW - Ui(160f), Ui(12f));
                finishedToggleBtn.Size = new Vector2(Ui(140f), Ui(36f));
                ModernV7Fonts.Apply(finishedToggleBtn, ModernV7Fonts.GaramondMedium, 22f, s);
            }

            LayoutDetailActionButtons(rightW, contentH, s);

            if (footerLabel != null)
                footerLabel.Enabled = false;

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

        TextLabel MakeHeaderLabel(Panel parent, Vector2 pos, string text, Color color, float refPx)
        {
            TextLabel label = ModernMenuStyle.Label(parent, pos, text, color, 1f);
            ModernV7Fonts.Apply(label, ModernV7Fonts.CinzelMedium, refPx, v7Scale);
            label.TextColor = color;
            label.HorizontalAlignment = HorizontalAlignment.None;
            label.VerticalAlignment = VerticalAlignment.None;
            return label;
        }

        TextLabel MakeBodyLabel(Panel parent, Vector2 pos, string text, Color color, float refPx)
        {
            TextLabel label = ModernMenuStyle.Label(parent, pos, text, color, 1f);
            ModernV7Fonts.Apply(label, ModernV7Fonts.GaramondRegular, refPx, v7Scale);
            label.TextColor = color;
            // DFU Middle/Right align against the parent rect, not Size — pin None and
            // place with explicit Position (PlaceLm / PlaceRm).
            label.HorizontalAlignment = HorizontalAlignment.None;
            label.VerticalAlignment = VerticalAlignment.None;
            return label;
        }

        Button MakeFlatButton(Panel parent, Rect rect, string text, Color bg)
        {
            Button button = ModernMenuStyle.MakeButton(parent, rect, text, bg);
            button.Outline.Enabled = false;
            button.BackgroundColor = bg;
            ModernV7Fonts.Apply(button, ModernV7Fonts.GaramondSemiBold, 27f, v7Scale);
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

            float sectionGap = Ui(16f);
            int wrapW = Mathf.Max(40, (int)(rightW - DetailPadX * 2f - DetailScrollBarW - 2f));
            float contentW = Mathf.Max(40f, rightW - DetailPadX * 2f - DetailScrollBarW - 2f);
            float fullContentW = rightW - DetailPadX * 2f;
            LayoutDetailActionButtons(rightW, panelH, v7Scale);
            float btnH = Ui(64f);
            float btnY = panelH - Ui(24f) - btnH;

            // Pinned header: title + ACTIVE pill, metadata, threat/faction (never scrolls).
            float headerCursorY = Ui(40f);
            float pillReserve = 0f;
            if (detailMetaLabel != null && !string.IsNullOrEmpty(detailMetaLabel.Text))
            {
                ApplyV7Semi(detailMetaLabel, 19f);
                detailMetaLabel.RefreshLayout();
                pillReserve = Mathf.Max(Ui(96f), detailMetaLabel.TextWidth + Ui(36f)) + Ui(16f);
            }
            if (detailTitleLabel != null)
            {
                detailTitleLabel.Position = new Vector2(DetailPadX, headerCursorY);
                ApplyV7Title(detailTitleLabel, 44f);
                detailTitleLabel.TextColor = ModernV7Chrome.DetailTitleGold;
                detailTitleLabel.MaxWidth = Mathf.Max(40, (int)(fullContentW - pillReserve));
                detailTitleLabel.WrapText = true;
                detailTitleLabel.WrapWords = true;
                detailTitleLabel.RefreshLayout();
                float titleH = Mathf.Max(Ui(44f), detailTitleLabel.TextHeight);
                detailTitleLabel.Size = new Vector2(Mathf.Max(40f, fullContentW - pillReserve), titleH);
                // Never Middle — DFU centers Middle labels in the parent panel.
                // Spec §5: title center y 230 (pane top 168 → relative 62).
                PlaceLm(detailTitleLabel, DetailPadX, headerCursorY + titleH * 0.5f);
                headerCursorY += titleH + Ui(16f);
            }
            if (detailMetaLabel != null)
            {
                bool hasMeta = !string.IsNullOrEmpty(detailMetaLabel.Text);
                float pillH = Ui(40f);
                ApplyV7Semi(detailMetaLabel, 19f);
                detailMetaLabel.RefreshLayout();
                float pillW = hasMeta
                    ? Mathf.Max(Ui(96f), detailMetaLabel.TextWidth + Ui(36f))
                    : 0f;
                if (detailStatusPill != null)
                {
                    detailStatusPill.Enabled = hasMeta;
                    if (hasMeta)
                    {
                        float pillX = rightW - DetailPadX - pillW;
                        float pillY = Ui(42f);
                        detailStatusPill.Position = new Vector2(pillX, pillY);
                        detailStatusPill.Size = new Vector2(pillW, pillH);
                        detailStatusPill.BackgroundTexture = ModernV7Chrome.RoundedCard(
                            Mathf.Max(8, Mathf.RoundToInt(pillW)),
                            Mathf.Max(8, Mathf.RoundToInt(pillH)),
                            Mathf.Max(2, Mathf.RoundToInt(pillH * 0.5f)),
                            PillFill, PillBorder, Mathf.Max(1, Mathf.RoundToInt(v7Scale)));
                        detailStatusPill.BackgroundColor = Color.clear;
                        detailStatusPill.Outline.Enabled = false;
                    }
                }
                detailMetaLabel.Enabled = hasMeta;
                if (hasMeta && detailStatusPill != null)
                {
                    // detailMetaLabel is the ACTIVE pill caption. The gold metadata line
                    // under the title is detailStageLabel (220 gp · town · site).
                    detailMetaLabel.TextColor = PillText;
                    // Parent pill so the label sits inside the rounded chip.
                    if (detailMetaLabel.Parent != detailStatusPill)
                    {
                        if (detailMetaLabel.Parent is Panel oldParent)
                            oldParent.Components.Remove(detailMetaLabel);
                        detailStatusPill.Components.Add(detailMetaLabel);
                    }
                    ModernV7Chrome.CenterLabelInBox(detailMetaLabel, pillW, pillH);
                }

                if (detailTrackedBadge != null)
                    detailTrackedBadge.Enabled = false;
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
                    detailStageLabel.HorizontalAlignment = HorizontalAlignment.None;
                    detailStageLabel.VerticalAlignment = VerticalAlignment.None;
                    ApplyV7Body(detailStageLabel, 27f);
                    detailStageLabel.TextColor = tab == Tab.Contracts ? GoldReward : TextMetaDetail;
                    detailStageLabel.MaxWidth = wrapW;
                    detailStageLabel.WrapText = true;
                    detailStageLabel.WrapWords = true;
                    detailStageLabel.RefreshLayout();
                    float stageH = Mathf.Max(Ui(27f), detailStageLabel.TextHeight);
                    detailStageLabel.Size = new Vector2(fullContentW, stageH);
                    headerCursorY += stageH + Ui(16f);
                }
            }
            if (detailVenueLabel != null)
            {
                bool hasVenue = !string.IsNullOrEmpty(detailVenueLabel.Text);
                detailVenueLabel.Enabled = hasVenue;
                if (hasVenue)
                {
                    detailVenueLabel.Position = new Vector2(DetailPadX, headerCursorY);
                    ApplyV7Body(detailVenueLabel, 27f);
                    detailVenueLabel.TextColor = TextMetaDetail;
                    detailVenueLabel.MaxWidth = wrapW;
                    detailVenueLabel.WrapText = true;
                    detailVenueLabel.WrapWords = true;
                    detailVenueLabel.RefreshLayout();
                    float venueH = Mathf.Max(Ui(27f), detailVenueLabel.TextHeight);
                    detailVenueLabel.Size = new Vector2(fullContentW, venueH);
                    headerCursorY += venueH + sectionGap;
                }
            }
            if (detailHairline != null)
            {
                bool showRule = tab == Tab.Contracts && detailContract != null;
                detailHairline.Enabled = showRule;
                if (showRule)
                {
                    detailHairline.Position = new Vector2(DetailPadX, headerCursorY);
                    detailHairline.Size = new Vector2(fullContentW, Mathf.Max(1f, v7Scale));
                    headerCursorY += Ui(22f);
                }
            }
            headerCursorY = LayoutContractThreatRow(headerCursorY, fullContentW);
            if (detailContractStakesLabel != null)
            {
                bool hasStakes = tab != Tab.Contracts && !string.IsNullOrEmpty(detailContractStakesLabel.Text);
                detailContractStakesLabel.Enabled = hasStakes;
                if (hasStakes)
                {
                    detailContractStakesLabel.Position = new Vector2(DetailPadX, headerCursorY);
                    ApplyV7Body(detailContractStakesLabel, 27f);
                    detailContractStakesLabel.TextColor = TextMetaDetail;
                    detailContractStakesLabel.MaxWidth = wrapW;
                    detailContractStakesLabel.WrapText = true;
                    detailContractStakesLabel.WrapWords = true;
                    detailContractStakesLabel.RefreshLayout();
                    float stakesH = Mathf.Max(Ui(27f), detailContractStakesLabel.TextHeight);
                    detailContractStakesLabel.Size = new Vector2(fullContentW, stakesH);
                    headerCursorY += stakesH + sectionGap;
                }
            }

            detailViewportTop = headerCursorY;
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
                ApplyV7Body(detailScrollHintLabel);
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
                        TextBody,
                        31f);
                    paraLabel.Size = new Vector2(contentW, item.Height);
                    paraLabel.MaxWidth = wrapW;
                    paraLabel.WrapText = true;
                    paraLabel.WrapWords = true;
                    paraLabel.HorizontalAlignment = HorizontalAlignment.None;
                    paraLabel.TextColor = TextBody;
                    ApplyV7Body(paraLabel, 31f);
                    ApplyDetailLabelClip(paraLabel);
                    detailBodyParagraphLabels.Add(paraLabel);
                }
                else if (item.Kind == ScrollItemKind.BodySingle)
                {
                    hasBodySingle = true;
                    if (detailBodyLabel != null)
                    {
                        detailBodyLabel.Text = item.Text;
                        ApplyV7Body(detailBodyLabel, 31f);
                        detailBodyLabel.TextColor = TextBody;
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
                        ApplyV7Medium(detailObjectiveLabel, 32f);
                        detailObjectiveLabel.TextColor = TextPrimary;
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
                    float headerH = Ui(28f);
                    float accentW = Mathf.Max(3f, Ui(3f));
                    float inset = Ui(28f);
                    float bodyH = Mathf.Max(Ui(32f), item.Height - headerH - Ui(16f));
                    detailObjectiveLabel.Enabled = true;
                    detailObjectiveLabel.Position = new Vector2(inset, itemTop + headerH + Ui(8f));
                    detailObjectiveLabel.Size = new Vector2(Mathf.Max(20f, contentW - inset - Ui(16f)), bodyH);
                    ApplyV7Medium(detailObjectiveLabel, 32f);
                    if (detailObjectiveStrip != null)
                    {
                        detailObjectiveStrip.Enabled = true;
                        detailObjectiveStrip.Position = new Vector2(0f, itemTop);
                        detailObjectiveStrip.Size = new Vector2(contentW, item.Height);
                        detailObjectiveStrip.BackgroundTexture = ModernV7Chrome.RoundedRect(
                            Mathf.Max(8, Mathf.RoundToInt(contentW)),
                            Mathf.Max(8, Mathf.RoundToInt(item.Height)),
                            Mathf.Max(2, Mathf.RoundToInt(6f * v7Scale)),
                            CalloutSurface, CalloutSurface, 0);
                        detailObjectiveStrip.BackgroundColor = Color.clear;
                    }
                    if (detailObjectiveAccent != null)
                    {
                        detailObjectiveAccent.Enabled = true;
                        detailObjectiveAccent.Position = new Vector2(0f, itemTop + Ui(8f));
                        detailObjectiveAccent.Size = new Vector2(accentW, Mathf.Max(Ui(16f), item.Height - Ui(16f)));
                        detailObjectiveAccent.BackgroundColor = Gold;
                    }
                    if (detailObjectiveHeader != null)
                    {
                        detailObjectiveHeader.Enabled = true;
                        detailObjectiveHeader.Text = "CURRENT OBJECTIVE";
                        ApplyV7Semi(detailObjectiveHeader, 20f);
                        detailObjectiveHeader.TextColor = GoldSoft;
                        // Match Contract Board OBJECTIVE: optically center header in the top band.
                        PlaceLm(detailObjectiveHeader, inset, itemTop + Ui(24f));
                        detailObjectiveHeader.Size = new Vector2(
                            Mathf.Max(20f, contentW - inset),
                            Mathf.Max(headerH, detailObjectiveHeader.TextHeight));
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

        enum ScrollItemKind { BodySingle, BodyParagraph, Objective, Status, FactionRow }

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
                        float h = MeasureLabelHeight(para, wrapW, contentW, 31f, Ui(46f));
                        dest.Add(new ScrollItem { Kind = ScrollItemKind.BodyParagraph, Text = para, Height = h });
                    }
                }
                else
                {
                    if (detailBodyLabel != null)
                    {
                        detailBodyLabel.Text = bodyText;
                        ApplyV7Body(detailBodyLabel, 31f);
                        detailBodyLabel.MaxWidth = wrapW;
                        detailBodyLabel.WrapText = true;
                        detailBodyLabel.WrapWords = true;
                        detailBodyLabel.RefreshLayout();
                        float h = Mathf.Max(Ui(46f), detailBodyLabel.TextHeight);
                        dest.Add(new ScrollItem { Kind = ScrollItemKind.BodySingle, Text = bodyText, Height = h });
                    }
                    else
                    {
                        float h = MeasureLabelHeight(bodyText, wrapW, contentW, 31f, Ui(46f));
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
                    ApplyV7Medium(detailObjectiveLabel, 32f);
                    detailObjectiveLabel.MaxWidth = Mathf.Max(20, wrapW - (int)Ui(28f));
                    detailObjectiveLabel.WrapText = true;
                    detailObjectiveLabel.WrapWords = true;
                    detailObjectiveLabel.RefreshLayout();
                    objH = Mathf.Max(Ui(132f), Ui(36f) + detailObjectiveLabel.TextHeight + Ui(28f));
                }
                else
                {
                    objH = MeasureLabelHeight(objectiveText, wrapW, contentW, 32f, Ui(32f)) + Ui(48f);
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
            ApplyV7Body(detailStatusLine, 22f);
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
            ApplyV7Body(detailStatusLine, 22f);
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
                scale);
            ApplyV7Body(probe, scale);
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
            // v7 keeps Travel Map / Track visible in the detail footer on every input mode.
            if (secondaryActionBtn != null && secondaryAction != null)
                secondaryActionBtn.Enabled = true;
            if (primaryActionBtn != null && primaryAction != null)
                primaryActionBtn.Enabled = true;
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
            ApplyV7Body(finishedToggleBtn);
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
            subtitleLabel.Text = "Quest Journal · Accepted contracts trackable anywhere";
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
                    tabButtons[i].Label.TextColor = on ? ModernV7Chrome.DetailTitleGold : TextMuted;
                    ModernV7Fonts.Apply(tabButtons[i],
                        on ? ModernV7Fonts.GaramondSemiBold : ModernV7Fonts.GaramondMedium,
                        30f, v7Scale);
                }
                if (tabActiveFills[i] != null)
                    tabActiveFills[i].Enabled = on;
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
            if (!string.IsNullOrEmpty(pendingStatusCategoryForVerification) && tab == Tab.Status)
            {
                if (ApplyPendingStatusCategoryForVerification())
                {
                    RefreshFooter();
                    return;
                }
            }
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
            standingLines.Add(EncodeFactionStandingRow(ModernFactionGroup.Commonfolk));
            standingLines.Add(EncodeFactionStandingRow(ModernFactionGroup.Merchants));
            standingLines.Add(EncodeFactionStandingRow(ModernFactionGroup.Nobility));
            standingLines.Add(EncodeFactionStandingRow(ModernFactionGroup.Scholars));
            standingLines.Add(EncodeFactionStandingRow(ModernFactionGroup.Underworld));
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

            AddStatusCategory(
                "restoration_flask",
                "Restoration Flask",
                new[]
                {
                    "Charges: " + RestorationFlaskStore.Charges + " / " + RestorationFlaskStore.MaxCharges,
                    "Potency: " + RestorationFlaskStore.PotencyPercent + "% HP per drink",
                    "Flask Vessels: " + RestorationFlaskStore.CapacityUpgrades
                        + " / " + RestorationFlaskMath.MaxChargeUpgrades,
                    "Alchemical Essences: " + RestorationFlaskStore.PotencyUpgrades
                        + " / " + RestorationFlaskMath.MaxPotencyUpgrades,
                    "Refills when you rest at a town inn or home.",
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
                                    QuestPinStore.Instance.PinActiveStory();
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
            string name;
            string status;
            EncodeFactionStandingParts(group, out name, out status);
            return name + ": " + status;
        }

        static string EncodeFactionStandingRow(ModernFactionGroup group)
        {
            string name;
            string status;
            EncodeFactionStandingParts(group, out name, out status);
            return FactionRowMarker + name + "\u001F" + status;
        }

        static void EncodeFactionStandingParts(ModernFactionGroup group, out string name, out string status)
        {
            int score = ModernFactionStanding.GetEffectiveStanding(group);
            string tier = ModernFactionStanding.GetFactionTierTitle(group, score);
            string perk = ModernFactionStanding.GetActivePerkSummary(group, score);
            name = ModernFactionStanding.GroupDisplayName(group);
            // Two-column Standing & Law: "Unknown (0) · Baseline"
            status = tier + " (" + score + ") · " + perk;
        }

        static bool TryParseFactionStandingRow(string line, out string name, out string status)
        {
            name = null;
            status = null;
            if (string.IsNullOrEmpty(line)
                || !line.StartsWith(FactionRowMarker, System.StringComparison.Ordinal))
                return false;
            string rest = line.Substring(FactionRowMarker.Length);
            int sep = rest.IndexOf('\u001F');
            if (sep <= 0 || sep >= rest.Length - 1)
                return false;
            name = rest.Substring(0, sep);
            status = rest.Substring(sep + 1);
            return !string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(status);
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
                detailTitleLabel.Text = string.IsNullOrEmpty(categoryLabel) ? "World Status" : categoryLabel;
                ApplyV7Title(detailTitleLabel);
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

            // Start below the pinned detail title — never collide with "DEEDS & RELICS" etc.
            // RelayoutDetailContent already advanced detailViewportTop past the title; honor it,
            // and always re-measure from the live title rect so Mid-aligned titles cannot overlap.
            // Extra gap covers Cinzel optical overflow below measured TextHeight on Fold 8.
            float statusCursorY = Mathf.Max(Ui(40f), detailViewportTop);
            if (detailTitleLabel != null && detailTitleLabel.Enabled
                && !string.IsNullOrEmpty(detailTitleLabel.Text))
            {
                float titleH = Mathf.Max(detailTitleLabel.Size.y, detailTitleLabel.TextHeight, Ui(44f));
                float titleBottom = detailTitleLabel.Position.y + titleH;
                statusCursorY = Mathf.Max(statusCursorY, titleBottom + Ui(36f));
            }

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
                // Fixed-X status column for Standing & Law faction rows (Fold 8 readable).
                // Name column sized for the longest label ("Scholars & Temples") so the status
                // column never visually drifts right on longer names.
                float factionNameColW = Mathf.Max(Ui(320f), contentW * 0.38f);
                float factionStatusColX = factionNameColW + Ui(24f);
                // Keep status column wide enough for "Unknown (0) · Baseline" without wrapping under the name.
                float factionStatusColW = Mathf.Max(Ui(280f), contentW - factionStatusColX);

                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i] ?? string.Empty;
                    string factionName;
                    string factionStatus;
                    bool isFactionRow = TryParseFactionStandingRow(line, out factionName, out factionStatus);
                    bool isExplanation = !isFactionRow && i > 0 && !line.Contains(":");
                    float scale = standingLaw
                        ? (isFactionRow ? 27f : (isExplanation ? 25f : 28f))
                        : (isExplanation ? 23f : 26f);

                    float h;
                    if (isFactionRow)
                    {
                        float nameH = MeasureLabelHeight(
                            factionName, (int)factionNameColW, factionNameColW, scale, lineH);
                        float statusH = MeasureLabelHeight(
                            factionStatus, (int)factionStatusColW, factionStatusColW, scale, lineH);
                        h = Mathf.Max(nameH, statusH) + Ui(14f);
                    }
                    else
                    {
                        h = MeasureLabelHeight(line, (int)contentW, contentW, scale, lineH);
                    }

                    cachedDetailScrollItems.Add(new ScrollItem
                    {
                        Kind = isFactionRow
                            ? ScrollItemKind.FactionRow
                            : (isExplanation ? ScrollItemKind.Status : ScrollItemKind.Objective),
                        Text = isFactionRow ? factionName : line,
                        Height = h
                    });
                    statusContentH += h + (isFactionRow ? Ui(2f) : Ui(4f));

                    if (isFactionRow)
                    {
                        TextLabel nameLabel = MakeBodyLabel(
                            host,
                            new Vector2(0f, 0f),
                            factionName,
                            TextPrimary,
                            scale);
                        ApplyV7Body(nameLabel, scale);
                        nameLabel.Size = new Vector2(factionNameColW, h);
                        nameLabel.MaxWidth = (int)factionNameColW;
                        nameLabel.WrapText = true;
                        nameLabel.WrapWords = true;
                        nameLabel.HorizontalAlignment = HorizontalAlignment.None;
                        nameLabel.VerticalAlignment = VerticalAlignment.None;
                        ApplyDetailLabelClip(nameLabel);
                        statusStatLabels.Add(nameLabel);

                        TextLabel valueLabel = MakeBodyLabel(
                            host,
                            new Vector2(factionStatusColX, 0f),
                            factionStatus,
                            TextMetaDetail,
                            scale);
                        ApplyV7Body(valueLabel, scale);
                        valueLabel.Size = new Vector2(factionStatusColW, h);
                        valueLabel.MaxWidth = (int)factionStatusColW;
                        valueLabel.WrapText = true;
                        valueLabel.WrapWords = true;
                        valueLabel.HorizontalAlignment = HorizontalAlignment.None;
                        valueLabel.VerticalAlignment = VerticalAlignment.None;
                        ApplyDetailLabelClip(valueLabel);
                        statusStatValueLabels.Add(valueLabel);

                        Panel rule = new Panel
                        {
                            BackgroundColor = Hairline,
                            Enabled = true,
                        };
                        rule.Outline.Enabled = false;
                        host.Components.Add(rule);
                        statusStatRowRules.Add(rule);
                    }
                    else
                    {
                        TextLabel rowLabel = MakeBodyLabel(
                            host,
                            new Vector2(0f, 0f),
                            line,
                            isExplanation ? TextMuted : TextPrimary,
                            scale);
                        ApplyV7Body(rowLabel, scale);
                        rowLabel.Size = new Vector2(contentW, h);
                        rowLabel.MaxWidth = (int)contentW;
                        rowLabel.WrapText = true;
                        rowLabel.WrapWords = true;
                        rowLabel.HorizontalAlignment = HorizontalAlignment.None;
                        rowLabel.VerticalAlignment = VerticalAlignment.None;
                        ApplyDetailLabelClip(rowLabel);
                        statusStatLabels.Add(rowLabel);
                        statusStatValueLabels.Add(null);
                        statusStatRowRules.Add(null);
                    }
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

            float contentW = detailViewportPanel != null
                ? detailViewportPanel.Size.x
                : Mathf.Max(40f, (detailPanelW > 0f ? detailPanelW : detailPanel.Size.x)
                    - DetailPadX * 2f - DetailScrollBarW - 2f);
            float factionNameColW = Mathf.Max(Ui(320f), contentW * 0.38f);
            float factionStatusColX = factionNameColW + Ui(24f);
            float factionStatusColW = Mathf.Max(Ui(280f), contentW - factionStatusColX);

            float drawY = -detailScrollY;
            int count = Mathf.Min(statusStatLabels.Count, cachedDetailScrollItems.Count);
            for (int i = 0; i < count; i++)
            {
                ScrollItem item = cachedDetailScrollItems[i];
                TextLabel rowLabel = statusStatLabels[i];
                if (rowLabel == null)
                    continue;
                rowLabel.Enabled = true;
                bool isFaction = item.Kind == ScrollItemKind.FactionRow;
                rowLabel.Position = new Vector2(0f, drawY);
                rowLabel.Size = new Vector2(isFaction ? factionNameColW : contentW, item.Height);

                TextLabel valueLabel = i < statusStatValueLabels.Count ? statusStatValueLabels[i] : null;
                if (valueLabel != null)
                {
                    valueLabel.Enabled = isFaction;
                    if (isFaction)
                    {
                        valueLabel.Position = new Vector2(factionStatusColX, drawY);
                        valueLabel.Size = new Vector2(factionStatusColW, item.Height);
                    }
                }

                Panel rule = i < statusStatRowRules.Count ? statusStatRowRules[i] : null;
                if (rule != null)
                {
                    rule.Enabled = isFaction;
                    if (isFaction)
                    {
                        float ruleY = drawY + item.Height - Mathf.Max(1f, v7Scale);
                        rule.Position = new Vector2(0f, ruleY);
                        rule.Size = new Vector2(contentW, Mathf.Max(1f, v7Scale));
                    }
                }

                drawY += item.Height + (isFaction ? Ui(2f) : Ui(4f));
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
            for (int i = 0; i < statusStatValueLabels.Count; i++)
            {
                if (statusStatValueLabels[i] != null && host != null)
                    host.Components.Remove(statusStatValueLabels[i]);
            }
            statusStatValueLabels.Clear();
            for (int i = 0; i < statusStatRowRules.Count; i++)
            {
                if (statusStatRowRules[i] != null && host != null)
                    host.Components.Remove(statusStatRowRules[i]);
            }
            statusStatRowRules.Clear();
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
                    Label = CleanListTitle(c.Title),
                    StatusBadge = badge,
                    MetaLine = FormatChronicleListMeta(c),
                    LabelColor = ready && atOrigin ? ReadyGold : ActiveBlue,
                    TrackObjectiveTitle = c.Title,
                    Contract = captured,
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
            if (!TryResolveLocalBoardScope(out town, out region, out mapId))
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

        /// <summary>
        /// Resolve Local Board town scope. Prefer the strict settlement check, then fall back
        /// for Playtest Lab / post-teleport frames where GPS still reports a town location type
        /// but the player is briefly outside LocationRect after Spawn: Town.
        /// </summary>
        static bool TryResolveLocalBoardScope(out string town, out string region, out int mapId)
        {
            if (DynamicQuestDirector.TryGetCurrentTownScope(out town, out region, out mapId))
                return true;

            town = string.Empty;
            region = "the Bay";
            mapId = 0;
            try
            {
                if (GameManager.Instance == null || GameManager.Instance.PlayerGPS == null)
                    return false;
                if (GameManager.Instance.IsPlayerInsideDungeon)
                    return false;
                PlayerGPS gps = GameManager.Instance.PlayerGPS;
                if (!gps.HasCurrentLocation || !gps.CurrentLocation.Loaded)
                    return false;
                if (!DynamicQuestDirector.IsSettlementLocationType(gps.CurrentLocationType))
                    return false;
                town = gps.CurrentLocation.Name;
                string rn = gps.CurrentLocation.RegionName;
                if (!string.IsNullOrEmpty(rn))
                    region = rn;
                mapId = gps.CurrentMapID;
                return mapId > 0 && !string.IsNullOrEmpty(town);
            }
            catch
            {
                return false;
            }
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

            detailContract = c;
            detailTitleLabel.Text = CleanListTitle(c.Title ?? "Contract");
            detailMetaLabel.Text = "ACTIVE";
            detailMetaLabel.TextColor = PillText;

            detailStageLabel.Text = FormatChronicleDetailMeta(c);
            detailStageLabel.TextColor = TextMetaDetail;
            if (detailVenueLabel != null)
            {
                detailVenueLabel.Text = string.Empty;
                detailVenueLabel.Enabled = false;
            }
            if (detailContractStakesLabel != null)
            {
                detailContractStakesLabel.Text = string.Empty;
                detailContractStakesLabel.Enabled = false;
            }
            ApplyContractThreatChrome(c);

            // Body: clean contract story only — never ObjectiveHint / Reward / From / Due.
            detailBodyLabel.Text = NormalizeDetailBody(c.Body ?? string.Empty);

            bool objectiveMet = DynamicQuestDirector.IsContractObjectiveMet(c);
            bool atOrigin = DynamicQuestDirector.IsPlayerAtContractOrigin(c);
            string originName = string.IsNullOrEmpty(c.OriginTown) ? "the origin town" : c.OriginTown;

            string objLine = DynamicQuestDirector.FormatContractObjectiveLine(c) ?? string.Empty;
            if (objLine.StartsWith("Objective:", System.StringComparison.OrdinalIgnoreCase))
                objLine = objLine.Substring("Objective:".Length).TrimStart();
            if (!string.IsNullOrEmpty(c.ObjectiveHint)
                && c.Accepted
                && !DynamicQuestDirector.IsContractObjectiveMet(c)
                && c.TargetFoeCount > 0)
            {
                objLine = c.ObjectiveHint.Trim();
                int current = Mathf.Min(DynamicQuestDirector.GetContractKillProgress(c), c.TargetFoeCount);
                if (objLine.IndexOf('/') < 0)
                    objLine += " (" + current + "/" + c.TargetFoeCount + ")";
            }
            // Collapse leftover double spaces from board patterns ("Defeat  foes").
            detailObjectiveLabel.Text = NormalizeDetailBody(objLine);
            detailObjectiveLabel.TextColor = TextPrimary;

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
            else if (objectiveMet && !atOrigin)
            {
                // Ready to turn in — open Travel Map focused on the turn-in town (Nick playtest).
                ModernContractState turnInTarget = c;
                string turnInTown = !string.IsNullOrEmpty(originName) ? originName : "town";
                string travelLabel = "Travel to Turn-In [A]";
                if (("Fast Travel to " + turnInTown).Length <= 28)
                    travelLabel = "Travel to " + turnInTown + " [A]";
                SetPrimaryAction(travelLabel, () =>
                {
                    CloseWindow();
                    QuestPinStore.DismissModernQuestUiWindows();
                    string regionName = turnInTarget.OriginRegion;
                    if (string.IsNullOrEmpty(regionName)
                        && GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                        regionName = GameManager.Instance.PlayerGPS.CurrentRegionName;
                    QuestPinStore.OpenTravelMapFocused(
                        -1, regionName, turnInTarget.OriginMapId, turnInTarget.OriginTown,
                        turnInTarget.Title);
                });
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
                SetPrimaryAction("Travel Map", () =>
                {
                    CloseWindow();
                    QuestPinStore.DismissModernQuestUiWindows();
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
            rowTitleLabels.Clear();
            rowMetaLabels.Clear();
            rowTrackedPills.Clear();
            rowActivePills.Clear();

            contentListCount = CountContentEntries();
            RefreshListHeading();
            RefreshTabCountLabels(contentListCount);
            RefreshScrollButtons();

            float RowLeftPad = Ui(16f);
            float rowY = Ui(0f);
            float rowW = Mathf.Max(20f, (listHost != null ? listHost.Size.x : Ui(727f)) - Ui(32f));
            int shown = 0;
            for (int i = listOffset; i < listEntries.Count && shown < MaxVisibleRows; i++, shown++)
            {
                ListEntry entry = listEntries[i];
                int capturedIndex = i;
                bool tracked = IsListEntryTracked(entry);
                string title = CleanListTitle(entry.Label);

                Panel shell = new Panel
                {
                    Position = new Vector2(RowLeftPad, rowY),
                    Size = new Vector2(rowW, ListRowHeight),
                    BackgroundColor = RowBg,
                };
                ApplyRoundedCard(shell, rowW, ListRowHeight, 6f, RowBg, RowBg);
                listHost.Components.Add(shell);
                rowShells.Add(shell);

                Panel accent = new Panel
                {
                    Position = new Vector2(0f, Ui(10f)),
                    Size = new Vector2(Mathf.Max(3f, Ui(3f)), ListRowHeight - Ui(20f)),
                    BackgroundColor = Gold,
                    Enabled = false,
                };
                shell.Components.Add(accent);
                rowAccentBars.Add(accent);

                float pillH = Ui(34f);
                float pillsRight = rowW - Ui(22f);
                Panel activePill = null;
                Panel trackedPill = null;
                float pillsW = 0f;
                bool showActive = tab == Tab.Contracts || string.Equals(entry.StatusBadge, "Active", System.StringComparison.OrdinalIgnoreCase)
                    || string.Equals(entry.StatusBadge, "Ready", System.StringComparison.OrdinalIgnoreCase)
                    || string.Equals(entry.StatusBadge, "Return", System.StringComparison.OrdinalIgnoreCase);
                if (showActive)
                {
                    string activeText = string.IsNullOrEmpty(entry.StatusBadge) ? "Active" : entry.StatusBadge;
                    if (string.Equals(activeText, "Ready", System.StringComparison.OrdinalIgnoreCase)
                        || string.Equals(activeText, "Return", System.StringComparison.OrdinalIgnoreCase))
                        activeText = entry.StatusBadge;
                    else
                        activeText = "Active";
                    float activeW = Mathf.Max(Ui(72f), ModernV7Chrome.ApproximateTextWidth(activeText, 19f * v7Scale) + Ui(26f));
                    activePill = MakeStatusPill(shell, activeText, activeW, pillH, PillActiveFill, PillActiveBorder, PillActiveText);
                    activePill.Position = new Vector2(pillsRight - activeW, Ui(27f));
                    pillsW += activeW;
                    pillsRight -= activeW + Ui(10f);
                }
                if (tracked)
                {
                    float trackedW = Mathf.Max(Ui(84f), ModernV7Chrome.ApproximateTextWidth("Tracked", 19f * v7Scale) + Ui(26f));
                    trackedPill = MakeStatusPill(shell, "Tracked", trackedW, pillH, PillTrackedFill, PillTrackedFill, PillTrackedText);
                    trackedPill.Position = new Vector2(pillsRight - trackedW, Ui(27f));
                    pillsW += trackedW + Ui(10f);
                }
                rowTrackedPills.Add(trackedPill);
                rowActivePills.Add(activePill);

                float titleX = Ui(28f);
                float titleMax = Mathf.Max(40f, rowW - titleX - pillsW - Ui(28f));
                TextLabel titleLbl = MakeBodyLabel(shell, new Vector2(titleX, Ui(18f)), title, TextCardUnselected, 33f);
                ApplyV7Medium(titleLbl, 33f);
                titleLbl.Size = new Vector2(titleMax, Ui(40f));
                titleLbl.MaxWidth = (int)titleMax;
                titleLbl.WrapText = true;
                titleLbl.WrapWords = true;
                // Spec §5: title center y = cardTop+44. Never Middle (centers in the full card).
                PlaceLm(titleLbl, titleX, Ui(44f));
                rowTitleLabels.Add(titleLbl);

                string meta = !string.IsNullOrEmpty(entry.MetaLine)
                    ? entry.MetaLine
                    : (entry.StatusBadge ?? string.Empty);
                Color metaColor = TextMeta;
                if (tab == Tab.Contracts && meta.IndexOf(" gp", System.StringComparison.Ordinal) >= 0)
                    metaColor = ReadyGold;
                TextLabel metaLbl = MakeBodyLabel(shell, new Vector2(titleX, Ui(68f)), meta, metaColor, 25f);
                // Status categories (and other badge-less rows) have no meta line — keep the
                // label disabled with a non-zero size so CI zero-size metrics stay clean.
                float metaW = Mathf.Max(8f, rowW - titleX - Ui(16f));
                metaLbl.Size = new Vector2(metaW, Ui(32f));
                if (string.IsNullOrEmpty(meta))
                {
                    metaLbl.Enabled = false;
                }
                else
                {
                    // Spec §5: metadata center y = cardTop+88 — never the same Y as the title.
                    PlaceLm(metaLbl, titleX, Ui(88f));
                }
                rowMetaLabels.Add(metaLbl);

                Button b = DaggerfallUI.AddButton(
                    new Vector2(0f, 0f),
                    new Vector2(rowW, ListRowHeight),
                    shell);
                b.Label.Text = string.Empty;
                b.BackgroundColor = Color.clear;
                b.Outline.Enabled = false;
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
                    rowButtons[i].BackgroundColor = Color.clear;
                if (i < rowTitleLabels.Count && rowTitleLabels[i] != null)
                    rowTitleLabels[i].TextColor = on ? TextPrimary : TextCardUnselected;
                if (i < rowShells.Count && rowShells[i] != null)
                {
                    rowShells[i].Enabled = true;
                    Color fill = on ? RowFocus : RowBg;
                    ApplyRoundedCard(rowShells[i], rowShells[i].Size.x, rowShells[i].Size.y, 6f, fill, fill);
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
            detailContract = null;
            HideContractThreatChrome();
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
                ApplyV7Title(detailTitleLabel);
            }
            if (detailBodyLabel != null)
            {
                detailBodyLabel.Text = string.Empty;
                detailBodyLabel.Enabled = true;
                ApplyV7Body(detailBodyLabel);
                if (detailPanelW > 0)
                    detailBodyLabel.MaxWidth = Mathf.Max(40, (int)(detailPanelW - DetailPadX * 2f - DetailScrollBarW - 2f));
            }
            if (detailObjectiveLabel != null)
            {
                detailObjectiveLabel.Text = string.Empty;
                detailObjectiveLabel.Enabled = true;
                detailObjectiveLabel.TextColor = ActiveBlue;
                ApplyV7Body(detailObjectiveLabel);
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
                detailStageLabel.TextColor = TextMetaDetail;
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
                        "No active contracts yet — press [Y] to browse the Local Board.");
                    detailObjectiveLabel.Text = "Accepted contracts appear here and stay trackable anywhere.";
                    {
                        string town;
                        string region;
                        int mapId;
                        if (TryResolveLocalBoardScope(out town, out region, out mapId))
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
            detailObjectiveLabel.Text = NormalizeDetailBody(objective ?? string.Empty);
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
            string text = StripActionHint(label);
            button.Label.Text = text;
            ModernV7Fonts.Apply(button, ModernV7Fonts.GaramondSemiBold, 27f, v7Scale);
            Color fill;
            Color border;
            Color textColor;
            if (text.IndexOf("Abandon", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                fill = ActionAbandonBg;
                border = CloseBorder;
                textColor = ActionAbandonText;
            }
            else if (text.IndexOf("Map", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                fill = ActionMapBg;
                border = ButtonSecondaryBorder;
                textColor = ActionMapText;
            }
            else if (text.IndexOf("Untrack", System.StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("Track", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                fill = ActionGold;
                border = ButtonPrimaryBorder;
                textColor = ButtonPrimaryText;
            }
            else
            {
                fill = CloseFill;
                border = CloseBorder;
                textColor = TextPrimary;
            }
            button.BackgroundColor = fill;
            button.Label.TextColor = textColor;
            ApplyRoundedCard(button, button.Size.x, button.Size.y, 6f, fill, border);
            // Optical vertical center only here; LayoutDetailActionButtons places the
            // label+keycap pair as a horizontally centered group (matches Contract Board).
            if (button.Size.x > 1f && button.Size.y > 1f && button.Label != null)
            {
                button.Label.RefreshLayout();
                float th = Mathf.Max(button.Label.TextHeight, Ui(24f));
                button.Label.HorizontalAlignment = HorizontalAlignment.None;
                button.Label.VerticalAlignment = VerticalAlignment.None;
                button.Label.Size = new Vector2(Mathf.Max(button.Label.TextWidth, Ui(8f)), th);
                button.Label.Position = new Vector2(
                    button.Label.Position.x,
                    (button.Size.y - th) * 0.5f + ModernV7Chrome.OpticalCenterNudgeY(th));
            }
        }

        static string TrackActionLabel(bool pinned)
        {
            return pinned ? "Untrack" : "Track";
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
            if (!controllerLegendAdded)
            {
                controllerLegendBar = new Panel
                {
                    BackgroundColor = ControllerLegendBg,
                    HorizontalAlignment = HorizontalAlignment.None,
                    VerticalAlignment = VerticalAlignment.None,
                    Enabled = false
                };
                ParentPanel.Components.Add(controllerLegendBar);
                controllerLegendAdded = true;
            }
        }

        void ApplyControllerLegendLayout()
        {
            if (controllerLegendBar == null || ParentPanel == null)
                return;

            float parentW = ParentPanel.Size.x;
            float parentH = ParentPanel.Size.y;
            if (parentW < 8f || parentH < 8f)
            {
                Rect parentR = ParentPanel.Rectangle;
                if (parentW < 8f) parentW = parentR.width;
                if (parentH < 8f) parentH = parentR.height;
            }

            float s = v7Scale;
            float barH = 56f * s;
            float barY = parentH - barH;
            if (footerLabel != null)
                footerLabel.Enabled = false;

            string promptKey = tab + "|" + (secondaryIsTrackAction && IsDetailCurrentlyTracked() ? "U" : "T")
                + "|" + parentW.ToString("0") + "|" + parentH.ToString("0");
            bool layoutUnchanged =
                string.Equals(promptKey, lastLegendPromptText, System.StringComparison.Ordinal)
                && Mathf.Abs(parentW - lastLegendParentW) < 0.05f
                && Mathf.Abs(barH - lastLegendBarH) < 0.05f
                && controllerLegendBar.Components.Count > 0;

            controllerLegendBar.Enabled = true;
            controllerLegendBar.BackgroundColor = ControllerLegendBg;
            controllerLegendBar.HorizontalAlignment = HorizontalAlignment.None;
            controllerLegendBar.VerticalAlignment = VerticalAlignment.None;
            controllerLegendBar.Position = new Vector2(0f, barY);
            controllerLegendBar.Size = new Vector2(parentW, barH);

            if (!layoutUnchanged)
            {
                lastLegendPromptText = promptKey;
                lastLegendParentW = parentW;
                lastLegendBarH = barH;
                lastLegendTextScale = 21f * s;
                RebuildV7LegendContents(parentW, barH, s);
            }
        }

        void RebuildV7LegendContents(float barW, float barH, float s)
        {
            string trackLabel = secondaryIsTrackAction && IsDetailCurrentlyTracked() ? "Untrack" : "Track";
            var entries = new List<ModernV7Chrome.LegendEntry>
            {
                new ModernV7Chrome.LegendEntry("LB / RB", "Switch Tab"),
                new ModernV7Chrome.LegendEntry("D-Pad", "Select Quest"),
                new ModernV7Chrome.LegendEntry("A", tab == Tab.Contracts ? "Travel Map" : "Action"),
                new ModernV7Chrome.LegendEntry("X", trackLabel),
                new ModernV7Chrome.LegendEntry("B", "Close"),
            };
            // Rebuild into the existing bar using chrome's centered layout.
            controllerLegendBar.Components.Clear();
            controllerLegendBar.Size = new Vector2(barW, barH);
            controllerLegendBar.BackgroundColor = ModernV7Chrome.LegendBar;
            var built = ModernV7Chrome.BuildLegendBar(null, barW, barH, s, entries);
            // Steal children from the throwaway bar so we keep our existing panel reference.
            var moved = new List<BaseScreenComponent>();
            foreach (BaseScreenComponent child in built.Components)
                moved.Add(child);
            for (int i = 0; i < moved.Count; i++)
            {
                built.Components.Remove(moved[i]);
                controllerLegendBar.Components.Add(moved[i]);
            }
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

        #region v7 chrome helpers

        void ApplyV7Title(TextLabel label)
        {
            ApplyV7Title(label, 44f);
        }

        void ApplyV7Title(TextLabel label, float refPx)
        {
            ModernV7Fonts.Apply(label, ModernV7Fonts.CinzelMedium, refPx, v7Scale);
        }

        void ApplyV7Title(Button button)
        {
            ModernV7Fonts.Apply(button, ModernV7Fonts.GaramondSemiBold, 30f, v7Scale);
        }

        void ApplyV7Body(TextLabel label)
        {
            ApplyV7Body(label, 27f);
        }

        void ApplyV7Body(TextLabel label, float refPx)
        {
            ModernV7Fonts.Apply(label, ModernV7Fonts.GaramondRegular, refPx, v7Scale);
        }

        void ApplyV7Body(Button button)
        {
            ModernV7Fonts.Apply(button, ModernV7Fonts.GaramondMedium, 25f, v7Scale);
        }

        void ApplyV7Medium(TextLabel label, float refPx)
        {
            ModernV7Fonts.Apply(label, ModernV7Fonts.GaramondMedium, refPx, v7Scale);
        }

        void ApplyV7Semi(TextLabel label, float refPx)
        {
            ModernV7Fonts.Apply(label, ModernV7Fonts.GaramondSemiBold, refPx, v7Scale);
        }

        /// <summary>
        /// DFU VerticalAlignment.Middle / HorizontalAlignment.Right are parent-relative
        /// and ignore Position. Pin None and place from the text box top-left.
        /// </summary>
        void PinLabel(TextLabel label)
        {
            if (label == null)
                return;
            label.HorizontalAlignment = HorizontalAlignment.None;
            label.VerticalAlignment = VerticalAlignment.None;
        }

        void PlaceLm(TextLabel label, float x, float centerY)
        {
            if (label == null)
                return;
            PinLabel(label);
            label.RefreshLayout();
            float h = label.TextHeight > 0.5f ? label.TextHeight : Mathf.Max(1f, label.Size.y);
            label.Position = new Vector2(x, centerY - h * 0.5f + ModernV7Chrome.OpticalCenterNudgeY(h));
        }

        void PlaceRm(TextLabel label, float right, float centerY)
        {
            if (label == null)
                return;
            PinLabel(label);
            label.RefreshLayout();
            float w = label.TextWidth > 0.5f ? label.TextWidth : Mathf.Max(1f, label.Size.x);
            float h = label.TextHeight > 0.5f ? label.TextHeight : Mathf.Max(1f, label.Size.y);
            label.Size = new Vector2(Mathf.Max(w, Ui(8f)), Mathf.Max(h, Ui(16f)));
            label.Position = new Vector2(right - w, centerY - h * 0.5f + ModernV7Chrome.OpticalCenterNudgeY(h));
        }

        void LayoutListHeading(float leftW, float s)
        {
            // Spec §5: CONTRACTS x 64, center y 208; "2 accepted" right edge 735.
            // Left pane is x 36..763, y 168 → relative x 28, center y 40, right 699.
            float headingCenterY = Ui(40f);
            if (pageLabel != null)
            {
                pageLabel.Enabled = true;
                ModernV7Fonts.Apply(pageLabel, ModernV7Fonts.GaramondSemiBold, 20f, s);
                pageLabel.TextColor = GoldSoft;
                pageLabel.Size = new Vector2(Mathf.Max(Ui(80f), leftW - Ui(200f)), Ui(24f));
                PlaceLm(pageLabel, Ui(28f), headingCenterY);
            }
            if (listCountLabel != null)
            {
                ModernV7Fonts.Apply(listCountLabel, ModernV7Fonts.GaramondRegular, 22f, s);
                listCountLabel.TextColor = TextMuted;
                PlaceRm(listCountLabel, leftW - Ui(28f), headingCenterY);
            }
        }

        void ApplyRoundedPane(Panel pane, float x, float y, float w, float h, float s)
        {
            if (pane == null)
                return;
            pane.Position = new Vector2(x, y);
            pane.Size = new Vector2(w, h);
            pane.BackgroundColor = Color.clear;
            pane.BackgroundTexture = ModernV7Chrome.RoundedRect(
                Mathf.Max(8, Mathf.RoundToInt(w)),
                Mathf.Max(8, Mathf.RoundToInt(h)),
                Mathf.Max(2, Mathf.RoundToInt(8f * s)),
                ColumnBg, ColumnBg, 0);
            pane.Outline.Enabled = false;
        }

        void ApplyRoundedCard(BaseScreenComponent target, float w, float h, float radiusRef, Color fill, Color border)
        {
            if (target == null)
                return;
            int iw = Mathf.Max(8, Mathf.RoundToInt(w));
            int ih = Mathf.Max(8, Mathf.RoundToInt(h));
            int radius = Mathf.Max(2, Mathf.RoundToInt(radiusRef * v7Scale));
            int borderPx = fill == border ? 0 : Mathf.Max(1, Mathf.RoundToInt(v7Scale));
            target.BackgroundTexture = borderPx > 0
                ? ModernV7Chrome.RoundedCard(iw, ih, radius, fill, border, borderPx)
                : ModernV7Chrome.RoundedRect(iw, ih, radius, fill, fill, 0);
            target.BackgroundColor = Color.clear;
        }

        Panel MakeKeycap(Panel parent, string text, out TextLabel label)
        {
            var cap = new Panel { BackgroundColor = Color.clear };
            parent.Components.Add(cap);
            label = DaggerfallUI.AddTextLabel(
                ModernV7Fonts.GaramondSemiBold,
                Vector2.zero,
                text ?? string.Empty,
                cap);
            label.HorizontalAlignment = HorizontalAlignment.None;
            label.VerticalAlignment = VerticalAlignment.None;
            label.TextColor = TextPrimary;
            label.ShadowColor = Color.clear;
            ModernV7Fonts.Apply(label, ModernV7Fonts.GaramondSemiBold, 19f, v7Scale);
            return cap;
        }

        float KeycapWidth(string text, float s)
        {
            return Mathf.Max(31f * s, ModernV7Chrome.ApproximateTextWidth(text, 19f * s) + 16f * s);
        }

        void LayoutKeycap(Panel cap, TextLabel label, float x, float y, string text, float s)
        {
            LayoutKeycap(cap, label, x, y, text, s, KeycapFill, KeycapBorder, TextPrimary);
        }

        void LayoutKeycap(Panel cap, TextLabel label, float x, float y, string text, float s,
            Color fill, Color border, Color textColor)
        {
            if (cap == null)
                return;
            float w = KeycapWidth(text, s);
            float h = 30f * s;
            cap.Position = new Vector2(Mathf.Round(x), Mathf.Round(y));
            cap.Size = new Vector2(Mathf.Round(w), Mathf.Round(h));
            cap.BackgroundTexture = ModernV7Chrome.RoundedCard(
                Mathf.Max(8, Mathf.RoundToInt(w)),
                Mathf.Max(8, Mathf.RoundToInt(h)),
                Mathf.Max(2, Mathf.RoundToInt(5f * s)),
                fill, border, Mathf.Max(1, Mathf.RoundToInt(s)));
            cap.BackgroundColor = Color.clear;
            cap.Enabled = true;
            if (label != null)
            {
                label.Text = text ?? string.Empty;
                label.TextColor = textColor;
                ModernV7Fonts.Apply(label, ModernV7Fonts.GaramondSemiBold, 19f, s);
                ModernV7Chrome.CenterLabelInBox(label, w, h);
            }
        }

        Panel MakeStatusPill(Panel parent, string text, float w, float h, Color fill, Color border, Color textColor)
        {
            var pill = new Panel();
            parent.Components.Add(pill);
            pill.Size = new Vector2(w, h);
            pill.BackgroundTexture = ModernV7Chrome.RoundedCard(
                Mathf.Max(8, Mathf.RoundToInt(w)),
                Mathf.Max(8, Mathf.RoundToInt(h)),
                Mathf.Max(2, Mathf.RoundToInt(h * 0.5f)),
                fill, border, Mathf.Max(1, Mathf.RoundToInt(v7Scale)));
            pill.BackgroundColor = Color.clear;
            var lbl = DaggerfallUI.AddTextLabel(
                ModernV7Fonts.GaramondSemiBold,
                Vector2.zero,
                text ?? string.Empty,
                pill);
            lbl.TextColor = textColor;
            lbl.ShadowColor = Color.clear;
            ModernV7Fonts.Apply(lbl, ModernV7Fonts.GaramondSemiBold, 19f, v7Scale);
            ModernV7Chrome.CenterLabelInBox(lbl, w, h);
            return pill;
        }

        void LayoutDetailActionButtons(float rightW, float panelH, float s)
        {
            float btnH = 64f * s;
            float btnY = panelH - 24f * s - btnH;
            float trackW = 300f * s;
            float mapW = 300f * s;
            float gap = 20f * s;
            float trackX = rightW - 48f * s - trackW;
            float mapX = trackX - gap - mapW;
            if (detailFooterRule != null)
            {
                detailFooterRule.Position = new Vector2(0f, panelH - 88f * s);
                detailFooterRule.Size = new Vector2(rightW, Mathf.Max(1f, s));
                detailFooterRule.BackgroundColor = Hairline;
            }
            if (primaryActionBtn != null)
            {
                primaryActionBtn.Position = new Vector2(mapX, btnY);
                primaryActionBtn.Size = new Vector2(mapW, btnH);
            }
            if (secondaryActionBtn != null)
            {
                secondaryActionBtn.Position = new Vector2(trackX, btnY);
                secondaryActionBtn.Size = new Vector2(trackW, btnH);
            }
            bool primaryOn = primaryActionBtn != null && primaryActionBtn.Enabled;
            bool secondaryOn = secondaryActionBtn != null && secondaryActionBtn.Enabled;
            if (primaryKeycap != null)
                primaryKeycap.Enabled = primaryOn;
            if (secondaryKeycap != null)
                secondaryKeycap.Enabled = secondaryOn;
            if (primaryActionBtn != null && primaryActionBtn.Enabled)
                StyleActionButton(primaryActionBtn, primaryActionBtn.Label != null ? primaryActionBtn.Label.Text : string.Empty);
            if (secondaryActionBtn != null && secondaryActionBtn.Enabled)
                StyleActionButton(secondaryActionBtn, secondaryActionBtn.Label != null ? secondaryActionBtn.Label.Text : string.Empty);
            if (primaryOn)
            {
                string key = primaryIsLocalBoardAction ? "Y" : "A";
                float kw = KeycapWidth(key, s);
                bool map = primaryActionBtn != null && primaryActionBtn.Label != null
                    && primaryActionBtn.Label.Text.IndexOf("Map", System.StringComparison.OrdinalIgnoreCase) >= 0;
                float labelW = primaryActionBtn.Label != null ? primaryActionBtn.Label.TextWidth : 0f;
                float pairW = labelW + 16f * s + kw;
                float x0 = (mapW - pairW) * 0.5f;
                if (primaryActionBtn.Label != null)
                {
                    float th = Mathf.Max(primaryActionBtn.Label.TextHeight, Ui(24f));
                    primaryActionBtn.Label.Position = new Vector2(
                        x0,
                        (btnH - th) * 0.5f + ModernV7Chrome.OpticalCenterNudgeY(th));
                }
                LayoutKeycap(primaryKeycap, primaryKeycapLabel,
                    mapX + x0 + labelW + 16f * s, btnY + (btnH - 30f * s) * 0.5f, key, s,
                    Color.clear,
                    map ? ModernV7Chrome.ButtonSecondaryKeyBorder : ModernV7Chrome.ButtonPrimaryKeyBorder,
                    map ? ActionMapText : ButtonPrimaryText);
            }
            if (secondaryOn)
            {
                float kw = KeycapWidth("X", s);
                float labelW = secondaryActionBtn.Label != null ? secondaryActionBtn.Label.TextWidth : 0f;
                float pairW = labelW + 16f * s + kw;
                float x0 = (trackW - pairW) * 0.5f;
                if (secondaryActionBtn.Label != null)
                {
                    float th = Mathf.Max(secondaryActionBtn.Label.TextHeight, Ui(24f));
                    secondaryActionBtn.Label.Position = new Vector2(
                        x0,
                        (btnH - th) * 0.5f + ModernV7Chrome.OpticalCenterNudgeY(th));
                }
                LayoutKeycap(secondaryKeycap, secondaryKeycapLabel,
                    trackX + x0 + labelW + 16f * s, btnY + (btnH - 30f * s) * 0.5f, "X", s,
                    Color.clear, ModernV7Chrome.ButtonPrimaryKeyBorder, ButtonPrimaryText);
            }
        }

        void RefreshListHeading()
        {
            string heading;
            string countText = string.Empty;
            switch (tab)
            {
                case Tab.Town:
                    heading = "TOWN";
                    break;
                case Tab.Status:
                    heading = "STATUS";
                    break;
                case Tab.Contracts:
                    heading = "CONTRACTS";
                    countText = listEntries.Count == 1 ? "1 accepted" : listEntries.Count + " accepted";
                    break;
                default:
                    heading = "ACTIVE";
                    countText = listEntries.Count == 1 ? "1 quest" : listEntries.Count + " quests";
                    break;
            }
            if (pageLabel != null)
            {
                pageLabel.Enabled = true;
                pageLabel.Text = heading;
            }
            if (listCountLabel != null)
                listCountLabel.Text = countText;
            float leftW = leftColumn != null && leftColumn.Size.x > 8f ? leftColumn.Size.x : Ui(727f);
            LayoutListHeading(leftW, v7Scale);
        }

        static string CleanListTitle(string title)
        {
            if (string.IsNullOrEmpty(title))
                return string.Empty;
            string t = title.Trim();
            string[] prefixes =
            {
                "ACTIVE — ", "ACTIVE - ", "Active — ", "Active - ",
                "Story — ", "Story - ", "Tier I — ", "Tier II — ", "Tier III — ",
                "Tier IV — ", "Tier V — ", "Non-Combat — "
            };
            for (int i = 0; i < prefixes.Length; i++)
            {
                if (t.StartsWith(prefixes[i], System.StringComparison.OrdinalIgnoreCase))
                {
                    t = t.Substring(prefixes[i].Length).Trim();
                    break;
                }
            }
            string[] suffixes = { " — ACTIVE", " - ACTIVE", " — Active", " - Active", "- Active" };
            for (int i = 0; i < suffixes.Length; i++)
            {
                if (t.EndsWith(suffixes[i], System.StringComparison.OrdinalIgnoreCase))
                {
                    t = t.Substring(0, t.Length - suffixes[i].Length).Trim();
                    break;
                }
            }
            return t;
        }

        static string FormatChronicleListMeta(ModernContractState c)
        {
            if (c == null)
                return string.Empty;
            string gold = c.GoldReward > 0 ? c.GoldReward + " gp" : string.Empty;
            string venue;
            if (c.VenueKind == ContractVenueKind.TownHideout)
                venue = "Story";
            else if (c.VenueKind == ContractVenueKind.WildernessCamp)
                venue = "Open Camp";
            else
                venue = "Dungeon";
            if (string.IsNullOrEmpty(gold))
                return venue;
            return gold + "  ·  " + venue;
        }

        static string FormatChronicleDetailMeta(ModernContractState c)
        {
            if (c == null)
                return string.Empty;
            var parts = new List<string>(3);
            if (c.GoldReward > 0)
                parts.Add(c.GoldReward + " gp");
            if (!string.IsNullOrEmpty(c.OriginTown))
                parts.Add(c.OriginTown);
            string site = !string.IsNullOrEmpty(c.TargetLocationName)
                ? c.TargetLocationName
                : (!string.IsNullOrEmpty(c.CampLabel) ? c.CampLabel : string.Empty);
            if (!string.IsNullOrEmpty(site))
                parts.Add(site);
            return string.Join("  ·  ", parts.ToArray());
        }

        void ApplyContractThreatChrome(ModernContractState c)
        {
            detailContract = c;
            if (c == null)
            {
                HideContractThreatChrome();
                return;
            }
            Color tier = ModernV7Chrome.SealColorForContract(c);
            string glyph = ModernV7Chrome.SealGlyph(c);
            if (detailThreatSeal != null)
            {
                detailThreatSeal.Enabled = true;
                int d = Mathf.Max(16, Mathf.RoundToInt(52f * v7Scale));
                detailThreatSeal.Size = new Vector2(d + 8f * v7Scale, d + 8f * v7Scale);
                detailThreatSeal.BackgroundTexture = ModernV7Chrome.WaxSeal(d, tier);
                detailThreatSeal.BackgroundColor = Color.clear;
            }
            if (detailThreatGlyph != null)
            {
                detailThreatGlyph.Enabled = true;
                detailThreatGlyph.Text = glyph;
                detailThreatGlyph.TextColor = tier;
                ApplyV7Semi(detailThreatGlyph, glyph.Length > 3 ? 20f : 22f);
                if (detailThreatSeal != null)
                    ModernV7Chrome.CenterLabelInBox(detailThreatGlyph, detailThreatSeal.Size.x, detailThreatSeal.Size.y);
            }
            if (detailThreatName != null)
            {
                detailThreatName.Enabled = true;
                detailThreatName.Text = ThreatNameFor(c);
                detailThreatName.TextColor = ThreatLabelColor;
            }
            if (detailThreatTier != null)
            {
                // Chronicle §5 keeps the threat word on the seal row; tier caption stays hidden.
                detailThreatTier.Enabled = false;
                detailThreatTier.Text = "Tier " + ModernV7Chrome.SealGlyph(c);
            }
            if (detailFactionLabel != null)
            {
                detailFactionLabel.Enabled = true;
                detailFactionLabel.Text = "FACTION IMPACT";
            }
            if (detailFactionText != null)
            {
                detailFactionText.Enabled = true;
                detailFactionText.Text = FormatFactionImpact(c);
            }
            if (detailFactionRule != null)
                detailFactionRule.Enabled = true;
        }

        void HideContractThreatChrome()
        {
            if (detailThreatSeal != null) detailThreatSeal.Enabled = false;
            if (detailThreatGlyph != null) detailThreatGlyph.Enabled = false;
            if (detailThreatName != null) detailThreatName.Enabled = false;
            if (detailThreatTier != null) detailThreatTier.Enabled = false;
            if (detailFactionRule != null) detailFactionRule.Enabled = false;
            if (detailFactionLabel != null) detailFactionLabel.Enabled = false;
            if (detailFactionText != null) detailFactionText.Enabled = false;
            if (detailHairline != null) detailHairline.Enabled = false;
        }

        float LayoutContractThreatRow(float y, float contentW)
        {
            if (detailContract == null || tab != Tab.Contracts)
            {
                HideContractThreatChrome();
                return y;
            }
            float seal = Ui(52f);
            if (detailThreatSeal != null)
            {
                detailThreatSeal.Enabled = true;
                detailThreatSeal.Position = new Vector2(DetailPadX - Ui(4f), y);
                detailThreatSeal.Size = new Vector2(seal + Ui(8f), seal + Ui(8f));
            }
            if (detailThreatGlyph != null && detailThreatSeal != null)
                ModernV7Chrome.CenterLabelInBox(detailThreatGlyph, detailThreatSeal.Size.x, detailThreatSeal.Size.y);
            float textX = DetailPadX + seal + Ui(12f);
            float rowCenterY = y + seal * 0.5f;
            float nameW = Ui(80f);
            if (detailThreatName != null)
            {
                detailThreatName.Enabled = true;
                ApplyV7Semi(detailThreatName, 28f);
                PlaceLm(detailThreatName, textX, rowCenterY);
                nameW = Mathf.Max(Ui(40f), detailThreatName.TextWidth);
            }
            // Spec §5: hairline after the threat word, then FACTION IMPACT, then impact text.
            float ruleX = Mathf.Max(DetailPadX + Ui(200f), textX + nameW + Ui(16f));
            float factionLabelX = ruleX + Ui(16f);
            if (detailFactionRule != null)
            {
                detailFactionRule.Enabled = true;
                detailFactionRule.Position = new Vector2(ruleX, y + Ui(10f));
                detailFactionRule.Size = new Vector2(Mathf.Max(1f, v7Scale), Ui(36f));
            }
            float factionLabelW = Ui(160f);
            if (detailFactionLabel != null)
            {
                detailFactionLabel.Enabled = true;
                ApplyV7Semi(detailFactionLabel, 20f);
                PlaceLm(detailFactionLabel, factionLabelX, rowCenterY);
                factionLabelW = Mathf.Max(Ui(40f), detailFactionLabel.TextWidth);
            }
            if (detailFactionText != null)
            {
                float factionTextX = factionLabelX + factionLabelW + Ui(22f);
                detailFactionText.Enabled = true;
                ApplyV7Body(detailFactionText, 27f);
                detailFactionText.MaxWidth = Mathf.Max(40, (int)(contentW - (factionTextX - DetailPadX)));
                detailFactionText.WrapText = true;
                detailFactionText.WrapWords = true;
                PlaceLm(detailFactionText, factionTextX, rowCenterY);
            }
            return y + seal + Ui(28f);
        }

        static string ThreatNameFor(ModernContractState c)
        {
            if (DynamicQuestDirector.IsNonCombatContract(c))
                return "Non-Combat";
            switch (DynamicQuestDirector.GetEffectiveThreatTier(c))
            {
                case 2: return "Dangerous";
                case 3: return "Perilous";
                case 4: return "Deadly";
                case 5: return "Legendary";
                default: return "Common";
            }
        }

        static string FormatFactionImpact(ModernContractState c)
        {
            if (c == null)
                return string.Empty;
            int grant = Mathf.Max(1, c.RepDelta);
            return "Standard turn-in (Bailiff)  ·  Commonfolk +" + grant;
        }

        static string StripActionHint(string label)
        {
            if (string.IsNullOrEmpty(label))
                return string.Empty;
            string t = label.Trim();
            int bracket = t.LastIndexOf('[');
            if (bracket > 0)
                t = t.Substring(0, bracket).Trim();
            return t;
        }

        #endregion
    }
}