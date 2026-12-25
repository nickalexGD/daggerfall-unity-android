// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Chronicle hub — two-column Fold 8 layout with touch tabs, detail panel,
    /// and inline actions (no yellow HUDText spam).
    /// </summary>
    public class ModernChronicleWindow : DaggerfallPopupWindow
    {
        const int MaxVisibleRows = 6;
        const int TabCount = 4;

        enum Tab { Stories, Town, Status, Contracts }

        struct StoryRow
        {
            public string ArcId;
            public string Title;
            public string TierTag;
            public string StatusBadge;
            public bool Completed;
            public bool ObjectiveReady;
            public bool ObjectiveBlocked;
            public bool Active;
            public string Progress;
            public string StageTitle;
            public string StageBody;
            public string PinText;
            public ModernQuestTier Tier;
        }

        struct ListEntry
        {
            public string Id;
            public string Label;
            public string StatusBadge;
            public string TierTag;
            public Color? LabelColor;
            public System.Action OnSelect;
        }

        static readonly Color CardBg = new Color(16f / 255f, 18f / 255f, 24f / 255f, 0.97f);
        static readonly Color ColumnBg = new Color(0.07f, 0.08f, 0.11f, 0.96f);
        static readonly Color RowBg = new Color(0.1f, 0.11f, 0.15f, 0.95f);
        static readonly Color RowFocus = new Color(0.85f, 0.65f, 0.15f, 0.28f);
        static readonly Color Gold = new Color(0xC9 / 255f, 0xA4 / 255f, 0x5C / 255f, 1f);
        static readonly Color GoldSoft = new Color(0.98f, 0.9f, 0.55f, 1f);
        static readonly Color ReadyGold = new Color(1f, 0.84f, 0.28f, 1f);
        static readonly Color ActiveBlue = new Color(0.72f, 0.82f, 0.95f, 1f);
        static readonly Color DoneSage = new Color(0.7f, 0.9f, 0.72f, 1f);
        static readonly Color ChipIdle = new Color(0.12f, 0.13f, 0.17f, 0.95f);
        static readonly Color ChipActive = new Color(0.32f, 0.26f, 0.12f, 0.95f);
        static readonly Color ActionGold = new Color(0.28f, 0.22f, 0.08f, 0.98f);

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
        readonly List<Button> rowButtons = new List<Button>();
        readonly List<ListEntry> listEntries = new List<ListEntry>();
        readonly List<StoryRow> storyRows = new List<StoryRow>();

        Panel detailPanel;
        TextLabel detailTitleLabel;
        TextLabel detailMetaLabel;
        TextLabel detailStageLabel;
        TextLabel detailBodyLabel;
        TextLabel detailObjectiveLabel;
        TextLabel detailStatusLine;
        Button primaryActionBtn;
        Button secondaryActionBtn;
        System.Action primaryAction;
        System.Action secondaryAction;

        Tab tab = Tab.Stories;
        int focusIndex;
        int listOffset;
        int selectedStoryIndex = -1;
        string inlineStatus = string.Empty;

        public ModernChronicleWindow(IUserInterfaceManager uiManager)
            : base(uiManager)
        {
            AllowCancel = true;
        }

        protected override void Setup()
        {
            ParentPanel.BackgroundColor = new Color(0f, 0f, 0f, 0.62f);
            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            float width = unfolded ? 318f : 304f;
            float height = unfolded ? 178f : 170f;

            panel = new Panel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Middle,
                Size = new Vector2(width, height),
                BackgroundColor = CardBg
            };
            panel.Outline.Enabled = true;
            panel.Outline.Color = Gold;
            NativePanel.Components.Add(panel);

            titleLabel = ModernMenuStyle.Label(panel, new Vector2(8, 3), "Chronicle - Story Quests", GoldSoft, 0.82f);
            titleLabel.Size = new Vector2(width - 62, 10);
            subtitleLabel = ModernMenuStyle.Label(panel, new Vector2(8, 13),
                "Branching Iliac Bay storylines. Open Journal for guild and main quests.",
                ModernMenuStyle.MutedText, 0.52f);
            subtitleLabel.Size = new Vector2(width - 16, 10);
            subtitleLabel.WrapText = true;
            subtitleLabel.WrapWords = true;

            closeBtn = ModernMenuStyle.MakeButton(
                panel,
                new Rect(width - 50, 3, 46, 12),
                "Close",
                new Color(0.22f, 0.1f, 0.1f, 0.95f));
            closeBtn.Label.TextScale = 0.52f;
            closeBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                CloseWindow();
            };

            BuildTabBar(width);

            float contentTop = 36f;
            float contentBottom = height - 14f;
            float contentH = contentBottom - contentTop;
            float leftW = Mathf.Floor(width * 0.42f) - 6f;
            float rightW = width - leftW - 20f;

            leftColumn = new Panel
            {
                Position = new Vector2(8, contentTop),
                Size = new Vector2(leftW, contentH),
                BackgroundColor = ColumnBg,
            };
            leftColumn.Outline.Enabled = true;
            leftColumn.Outline.Color = new Color(Gold.r, Gold.g, Gold.b, 0.45f);
            panel.Components.Add(leftColumn);

            pageLabel = ModernMenuStyle.Label(leftColumn, new Vector2(4, 2), string.Empty, GoldSoft, 0.82f);
            pageLabel.Size = new Vector2(leftW - 36, 8);

            scrollUpBtn = ModernMenuStyle.MakeButton(
                leftColumn,
                new Rect(leftW - 30, 1, 13, 10),
                "▲",
                new Color(0.12f, 0.14f, 0.18f, 0.95f));
            scrollUpBtn.Label.TextScale = 0.55f;
            scrollUpBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                ScrollList(-1);
            };

            scrollDownBtn = ModernMenuStyle.MakeButton(
                leftColumn,
                new Rect(leftW - 15, 1, 13, 10),
                "▼",
                new Color(0.12f, 0.14f, 0.18f, 0.95f));
            scrollDownBtn.Label.TextScale = 0.55f;
            scrollDownBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                ScrollList(1);
            };

            listHost = new Panel
            {
                Position = new Vector2(0, 12),
                Size = new Vector2(leftW, contentH - 12),
                BackgroundColor = Color.clear,
            };
            leftColumn.Components.Add(listHost);

            detailPanel = new Panel
            {
                Position = new Vector2(12 + leftW, contentTop),
                Size = new Vector2(rightW, contentH),
                BackgroundColor = ColumnBg,
            };
            detailPanel.Outline.Enabled = true;
            detailPanel.Outline.Color = new Color(Gold.r, Gold.g, Gold.b, 0.45f);
            panel.Components.Add(detailPanel);

            BuildDetailPanel(rightW);

            footerLabel = ModernMenuStyle.Label(panel, new Vector2(8, height - 11), string.Empty, ModernMenuStyle.MutedText, 0.72f);
            footerLabel.Size = new Vector2(width - 16, 10);
            RefreshFooter();

            RebuildTab();
        }

        void BuildTabBar(float width)
        {
            string[] labels = { "Stories", "Town", "Status", "Contracts" };
            float gap = 3f;
            float tabW = (width - 16f - gap * 3f) / 4f;
            for (int i = 0; i < TabCount; i++)
            {
                int captured = i;
                float x = 8f + i * (tabW + gap);
                Button chip = ModernMenuStyle.MakeButton(
                    panel,
                    new Rect(x, 23, tabW, 11),
                    labels[i],
                    ChipIdle);
                chip.Label.TextScale = 0.52f;
                chip.OnMouseClick += (s, p) =>
                {
                    tab = (Tab)captured;
                    listOffset = 0;
                    focusIndex = 0;
                    selectedStoryIndex = -1;
                    inlineStatus = string.Empty;
                    RebuildTab();
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                };
                tabButtons[i] = chip;

                Panel underline = new Panel
                {
                    Position = new Vector2(x + 4f, 33.5f),
                    Size = new Vector2(tabW - 8f, 1.5f),
                    BackgroundColor = Gold,
                };
                underline.Enabled = false;
                panel.Components.Add(underline);
                tabUnderlines[i] = underline;
            }
        }

        void BuildDetailPanel(float rightW)
        {
            detailTitleLabel = ModernMenuStyle.Label(detailPanel, new Vector2(6, 4), string.Empty, GoldSoft, 0.7f);
            detailTitleLabel.Size = new Vector2(rightW - 12, 12);
            detailTitleLabel.WrapText = true;
            detailTitleLabel.WrapWords = true;

            detailMetaLabel = ModernMenuStyle.Label(detailPanel, new Vector2(6, 16), string.Empty, ReadyGold, 0.5f);
            detailMetaLabel.Size = new Vector2(rightW - 12, 9);

            detailStageLabel = ModernMenuStyle.Label(detailPanel, new Vector2(6, 28), string.Empty, ModernMenuStyle.BodyText, 0.52f);
            detailStageLabel.Size = new Vector2(rightW - 12, 10);
            detailStageLabel.WrapText = true;
            detailStageLabel.WrapWords = true;

            detailBodyLabel = ModernMenuStyle.Label(detailPanel, new Vector2(6, 40), string.Empty, ModernMenuStyle.MutedText, 0.62f);
            detailBodyLabel.Size = new Vector2(rightW - 12, 36);
            detailBodyLabel.WrapText = true;
            detailBodyLabel.WrapWords = true;

            detailObjectiveLabel = ModernMenuStyle.Label(detailPanel, new Vector2(6, 78), string.Empty, ActiveBlue, 0.6f);
            detailObjectiveLabel.Size = new Vector2(rightW - 12, 22);
            detailObjectiveLabel.WrapText = true;
            detailObjectiveLabel.WrapWords = true;

            detailStatusLine = ModernMenuStyle.Label(detailPanel, new Vector2(6, 100), string.Empty, DoneSage, 0.48f);
            detailStatusLine.Size = new Vector2(rightW - 12, 10);

            float btnY = detailPanel.Size.y - 28f;
            float btnW = (rightW - 18f) * 0.5f;
            primaryActionBtn = ModernMenuStyle.MakeButton(
                detailPanel,
                new Rect(6, btnY, btnW, 14),
                string.Empty,
                ActionGold);
            primaryActionBtn.Label.TextScale = 0.52f;
            primaryActionBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                if (primaryAction != null)
                    primaryAction();
            };
            primaryActionBtn.Enabled = false;

            secondaryActionBtn = ModernMenuStyle.MakeButton(
                detailPanel,
                new Rect(10 + btnW, btnY, btnW, 14),
                string.Empty,
                ChipIdle);
            secondaryActionBtn.Label.TextScale = 0.5f;
            secondaryActionBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                if (secondaryAction != null)
                    secondaryAction();
            };
            secondaryActionBtn.Enabled = false;
        }

        public override void Update()
        {
            base.Update();
            RefreshFooter();

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxLB))
            {
                tab = (Tab)(((int)tab + TabCount - 1) % TabCount);
                listOffset = 0;
                focusIndex = 0;
                selectedStoryIndex = -1;
                inlineStatus = string.Empty;
                RebuildTab();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB))
            {
                tab = (Tab)(((int)tab + 1) % TabCount);
                listOffset = 0;
                focusIndex = 0;
                selectedStoryIndex = -1;
                inlineStatus = string.Empty;
                RebuildTab();
            }

            if (tab == Tab.Stories || listEntries.Count > MaxVisibleRows)
            {
                if (AndroidXboxGamepadAdapter.LeftTriggerDown)
                    ScrollList(-1);
                else if (AndroidXboxGamepadAdapter.RightTriggerDown)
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

            // A = primary detail action when a decision is ready / contracts, else select
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxA);
                if (primaryActionBtn != null && primaryActionBtn.Enabled && primaryAction != null)
                    primaryAction();
                else
                    SelectFocusedEntry();
            }

            // X = secondary (track) when available
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxX))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxX);
                if (secondaryActionBtn != null && secondaryActionBtn.Enabled && secondaryAction != null)
                    secondaryAction();
            }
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
                    subtitleLabel.Text = "Tavern notices you can accept and track.";
                    break;
                default:
                    subtitleLabel.Text = "Branching Iliac Bay storylines. Open Journal for guild and main quests.";
                    break;
            }
        }

        void RebuildTab()
        {
            for (int i = 0; i < TabCount; i++)
            {
                bool on = i == (int)tab;
                if (tabButtons[i] != null)
                {
                    tabButtons[i].BackgroundColor = on ? ChipActive : ChipIdle;
                    tabButtons[i].Outline.Color = on ? Gold : new Color(0.45f, 0.5f, 0.55f, 0.7f);
                    tabButtons[i].Label.TextColor = on ? GoldSoft : ModernMenuStyle.MutedText;
                }
                if (tabUnderlines[i] != null)
                    tabUnderlines[i].Enabled = on;
            }

            RefreshTabDescription();
            listEntries.Clear();
            storyRows.Clear();
            selectedStoryIndex = -1;
            ClearDetail();

            switch (tab)
            {
                case Tab.Stories:
                    BuildStoriesEntries();
                    break;
                case Tab.Town:
                    BuildTownEntries();
                    break;
                case Tab.Status:
                    BuildStatusEntries();
                    break;
                case Tab.Contracts:
                    EnsureContractsPopulated();
                    BuildContractEntries();
                    break;
            }

            if (listOffset >= listEntries.Count)
                listOffset = Mathf.Max(0, listEntries.Count - MaxVisibleRows);
            if (focusIndex >= listEntries.Count)
                focusIndex = Mathf.Max(0, listEntries.Count - 1);

            RebuildListRows();
            if (listEntries.Count > 0)
                SelectFocusedEntry();
            else
                ShowEmptyDetail();
            RefreshFooter();
        }

        void BuildStoriesEntries()
        {
            CollectStoryRows();
            for (int i = 0; i < storyRows.Count; i++)
            {
                StoryRow row = storyRows[i];
                int captured = i;
                Color? color = null;
                if (row.Completed)
                    color = DoneSage;
                else if (row.ObjectiveReady)
                    color = ReadyGold;
                else if (row.ObjectiveBlocked || row.Active)
                    color = ActiveBlue;

                string label = row.Title;
                listEntries.Add(new ListEntry
                {
                    Id = row.ArcId,
                    Label = label,
                    StatusBadge = row.StatusBadge,
                    TierTag = row.TierTag,
                    LabelColor = color,
                    OnSelect = () =>
                    {
                        selectedStoryIndex = captured;
                        ShowStoryDetail(storyRows[captured]);
                    }
                });
            }
        }

        void CollectStoryRows()
        {
            storyRows.Clear();
            if (ModernQuestStateStore.Instance == null)
                return;

            for (int i = 0; i < ModernQuestCatalog.Arcs.Length; i++)
            {
                ModernQuestArc arc = ModernQuestCatalog.Arcs[i];
                var state = ModernQuestStateStore.Instance.GetOrCreateArc(arc.Id);
                if (state.StageId == "locked")
                    continue;

                StoryRow row = new StoryRow
                {
                    ArcId = arc.Id,
                    Title = arc.Title,
                    Tier = arc.Tier,
                    TierTag = TierShort(arc.Tier),
                    Completed = state.Completed,
                };

                if (state.Completed)
                {
                    row.StatusBadge = "DONE";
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
                        if (DynamicQuestDirector.StageHasGameplayObjective(stage))
                        {
                            row.Progress = DynamicQuestDirector.FormatStageObjectiveProgress(state, stage);
                            row.ObjectiveReady = DynamicQuestDirector.IsStageObjectiveMet(state, stage);
                            row.ObjectiveBlocked = !row.ObjectiveReady;
                        }
                        else
                        {
                            row.ObjectiveReady = true;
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

        static string TierShort(ModernQuestTier tier)
        {
            switch (tier)
            {
                case ModernQuestTier.Epic: return "Epic";
                case ModernQuestTier.Medium: return "Side";
                case ModernQuestTier.Small: return "Short";
                default: return string.Empty;
            }
        }

        void BuildTownEntries()
        {
            CityHappening h;
            bool quiet;
            string townName = "this town";
            if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null
                && GameManager.Instance.PlayerGPS.HasCurrentLocation)
                townName = GameManager.Instance.PlayerGPS.CurrentLocation.Name;

            if (CityHappeningsDirector.Instance == null
                || !CityHappeningsDirector.Instance.TryGetCurrentHappening(out h, out quiet)
                || quiet)
            {
                listEntries.Add(new ListEntry
                {
                    Id = "quiet",
                    Label = "Quiet streets",
                    StatusBadge = "Idle",
                    TierTag = "Town",
                    OnSelect = () => ShowGenericDetail(
                        townName,
                        "Town",
                        "Idle",
                        "Nothing unusual is stirring here.",
                        "Ask locals later via Talk → Local Leads (X).",
                        null, null, null, null)
                });
                return;
            }

            bool hasQuest = !string.IsNullOrEmpty(h.LinkedArcId);
            string capturedArc = h.LinkedArcId;
            listEntries.Add(new ListEntry
            {
                Id = h.Id ?? "happening",
                Label = h.Title,
                StatusBadge = hasQuest ? "Lead" : "News",
                TierTag = "Town",
                LabelColor = ReadyGold,
                OnSelect = () =>
                {
                    ShowGenericDetail(
                        h.Title,
                        "Town",
                        hasQuest ? "Lead" : "News",
                        h.Bulletin,
                        hasQuest ? "A Chronicle story is tied to this happening." : "Look into it around town.",
                        "Investigate",
                        () =>
                        {
                            if (CityHappeningsDirector.Instance != null)
                                CityHappeningsDirector.Instance.InvestigateCurrent();
                            inlineStatus = "Investigating. Check Stories for progress.";
                            detailStatusLine.Text = inlineStatus;
                            RebuildTab();
                        },
                        hasQuest ? "Pin Story" : null,
                        hasQuest
                            ? (System.Action)(() =>
                            {
                                if (QuestPinStore.Instance != null)
                                    QuestPinStore.Instance.PinModernArc(capturedArc);
                                inlineStatus = "Pinned to compass.";
                                detailStatusLine.Text = inlineStatus;
                                RefreshSecondaryTrackLabel(capturedArc);
                            })
                            : null);
                }
            });
        }

        void BuildStatusEntries()
        {
            listEntries.Add(new ListEntry
            {
                Id = "status",
                Label = "World Status",
                StatusBadge = "Info",
                TierTag = "Status",
                OnSelect = () => ShowStatusDetail()
            });
            listEntries.Add(new ListEntry
            {
                Id = "pin",
                Label = "Pin Active Story",
                StatusBadge = "Action",
                TierTag = "Status",
                LabelColor = ReadyGold,
                OnSelect = () =>
                {
                    ShowGenericDetail(
                        "Pin Active Story to Compass",
                        "Status",
                        "Action",
                        "Pins the first active Chronicle story (or contract) to the compass HUD.",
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

        void EnsureContractsPopulated()
        {
            if (DynamicQuestDirector.Instance == null)
                return;
            if (ModernQuestStateStore.Instance != null
                && ModernQuestStateStore.Instance.GetActiveContracts().Count > 0)
                return;
            DynamicQuestDirector.Instance.RefreshTavernContracts();
        }

        void AcceptContract(ModernContractState contract)
        {
            if (contract == null)
                return;
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.PinModernObjective(contract.Title, contract.ObjectiveHint);
            inlineStatus = "Accepted: " + contract.Title + ". Tracked on compass.";
            if (detailStatusLine != null)
                detailStatusLine.Text = inlineStatus;
            if (ModernQuestToast.Instance != null)
                ModernQuestToast.Show(inlineStatus, 3.2f);
            else
                DaggerfallUI.AddHUDText(inlineStatus);
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        void BuildContractEntries()
        {
            listEntries.Add(new ListEntry
            {
                Id = "board",
                Label = "Open Contract Board",
                StatusBadge = "Board",
                TierTag = "Contract",
                LabelColor = ReadyGold,
                OnSelect = () =>
                {
                    ShowGenericDetail(
                        "Tavern Contract Board",
                        "Contract",
                        "Board",
                        "Read posted notices and accept work from any tavern board.",
                        "Opens the contract board.",
                        "Open Board  [A]",
                        () => uiManager.PushWindow(new ModernContractBoardWindow(uiManager)),
                        null, null);
                }
            });
            if (DynamicQuestDirector.Instance != null)
            {
                listEntries.Add(new ListEntry
                {
                    Id = "refresh",
                    Label = "Refresh Board",
                    StatusBadge = "Action",
                    TierTag = "Contract",
                    OnSelect = () =>
                    {
                        ShowGenericDetail(
                            "Refresh Contract Board",
                            "Contract",
                            "Action",
                            "Posts a fresh set of tavern contracts.",
                            "Completed contracts stay in your history.",
                            "Refresh  [A]",
                            () =>
                            {
                                DynamicQuestDirector.Instance.RefreshTavernContracts();
                                inlineStatus = "Contract board refreshed.";
                                detailStatusLine.Text = inlineStatus;
                                RebuildTab();
                            },
                            null, null);
                    }
                });
            }

            if (ModernQuestStateStore.Instance != null)
            {
                var active = ModernQuestStateStore.Instance.GetActiveContracts();
                for (int i = 0; i < active.Count; i++)
                {
                    ModernContractState c = active[i];
                    ModernContractState captured = c;
                    listEntries.Add(new ListEntry
                    {
                        Id = c.ContractId,
                        Label = c.Title,
                        StatusBadge = "Active",
                        TierTag = string.IsNullOrEmpty(c.Type) ? "Contract" : FriendlyContractType(c.Type),
                        LabelColor = ActiveBlue,
                        OnSelect = () =>
                        {
                            ShowGenericDetail(
                                captured.Title,
                                FriendlyContractType(captured.Type),
                                "Active",
                                captured.Body,
                                string.IsNullOrEmpty(captured.ObjectiveHint) ? "See the tavern board for details." : captured.ObjectiveHint,
                                "Accept  [A]",
                                () => AcceptContract(captured),
                                "Track  [X]",
                                () => AcceptContract(captured));
                        }
                    });
                }
            }
        }

        static string FriendlyContractType(string type)
        {
            if (string.IsNullOrEmpty(type))
                return "Contract";
            if (type == "hunt")
                return "Hunt";
            if (type == "investigate")
                return "Investigate";
            if (type == "bounty")
                return "Bounty";
            return "Contract";
        }

        void RebuildListRows()
        {
            for (int i = 0; i < rowButtons.Count; i++)
                listHost.Components.Remove(rowButtons[i]);
            rowButtons.Clear();

            if (pageLabel != null)
            {
                if (listEntries.Count == 0)
                    pageLabel.Text = "Empty";
                else if (listEntries.Count > MaxVisibleRows)
                {
                    int start = listOffset + 1;
                    int end = Mathf.Min(listEntries.Count, listOffset + MaxVisibleRows);
                    pageLabel.Text = string.Format("{0}-{1} of {2}", start, end, listEntries.Count);
                }
                else
                    pageLabel.Text = string.Format("{0}", listEntries.Count);
            }
            RefreshScrollButtons();

            float y = 2f;
            float rowW = listHost.Size.x - 8f;
            int shown = 0;
            for (int i = listOffset; i < listEntries.Count && shown < MaxVisibleRows; i++, shown++)
            {
                ListEntry entry = listEntries[i];
                int capturedIndex = i;
                Button b = DaggerfallUI.AddButton(new Vector2(4, y), new Vector2(rowW, 16), listHost);
                string badge = string.IsNullOrEmpty(entry.StatusBadge) ? string.Empty : ("  -  " + entry.StatusBadge);
                b.Label.Text = entry.Label + badge;
                b.Label.TextScale = 0.62f;
                b.Label.TextColor = entry.LabelColor.HasValue ? entry.LabelColor.Value : ModernMenuStyle.BodyText;
                b.Label.ShadowColor = Color.clear;
                b.Label.HorizontalAlignment = HorizontalAlignment.Left;
                b.BackgroundColor = RowBg;
                b.Outline.Enabled = true;
                b.Outline.Color = new Color(0.45f, 0.5f, 0.55f, 0.7f);
                b.OnMouseClick += (s, p) =>
                {
                    focusIndex = capturedIndex;
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                    RefreshListFocus();
                    SelectFocusedEntry();
                };
                rowButtons.Add(b);
                y += 18f;
            }
            RefreshListFocus();
        }

        void RefreshScrollButtons()
        {
            bool canScroll = listEntries.Count > MaxVisibleRows;
            bool canUp = canScroll && listOffset > 0;
            bool canDown = canScroll && listOffset + MaxVisibleRows < listEntries.Count;
            SetScrollButtonState(scrollUpBtn, canUp, canScroll);
            SetScrollButtonState(scrollDownBtn, canDown, canScroll);
        }

        static void SetScrollButtonState(Button button, bool active, bool visible)
        {
            if (button == null)
                return;
            button.Enabled = visible;
            if (!visible)
                return;
            button.BackgroundColor = active
                ? new Color(0.12f, 0.14f, 0.18f, 0.95f)
                : new Color(0.08f, 0.09f, 0.12f, 0.55f);
            button.Label.TextColor = active ? GoldSoft : ModernMenuStyle.MutedText;
            button.Outline.Color = active ? Gold : new Color(0.35f, 0.38f, 0.42f, 0.45f);
        }

        void RefreshListFocus()
        {
            for (int i = 0; i < rowButtons.Count; i++)
            {
                int absolute = listOffset + i;
                bool on = absolute == focusIndex;
                rowButtons[i].BackgroundColor = on ? RowFocus : RowBg;
                rowButtons[i].Outline.Color = on ? Gold : new Color(0.45f, 0.5f, 0.55f, 0.7f);
            }
        }

        void SelectFocusedEntry()
        {
            if (focusIndex < 0 || focusIndex >= listEntries.Count)
                return;
            ListEntry entry = listEntries[focusIndex];
            if (entry.OnSelect != null)
                entry.OnSelect();
        }

        void ClearDetail()
        {
            primaryAction = null;
            secondaryAction = null;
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
            if (detailStatusLine != null)
                detailStatusLine.Text = inlineStatus ?? string.Empty;
        }

        void ShowEmptyDetail()
        {
            ClearDetail();
            detailTitleLabel.Text = tab == Tab.Stories ? "No active stories" : "Nothing here";
            detailMetaLabel.Text = string.Empty;
            detailStageLabel.Text = string.Empty;
            detailBodyLabel.Text = tab == Tab.Stories
                ? "Explore, talk, rest, and delve. Chronicle hooks are missable. Vanilla guild and main quests live in Journal."
                : "Select an entry on the left.";
            detailObjectiveLabel.Text = string.Empty;
            detailStatusLine.Text = inlineStatus ?? string.Empty;
        }

        void ShowStoryDetail(StoryRow row)
        {
            ClearDetail();
            detailTitleLabel.Text = row.Title;
            detailMetaLabel.Text = string.Format("{0}  -  {1}", row.TierTag, row.StatusBadge);
            detailMetaLabel.TextColor = row.Completed ? DoneSage : (row.ObjectiveReady ? ReadyGold : ActiveBlue);

            if (row.Completed)
            {
                detailStageLabel.Text = "Story completed";
                detailBodyLabel.Text = "This chronicle page is finished.";
                detailObjectiveLabel.Text = string.Empty;
                detailStatusLine.Text = string.IsNullOrEmpty(inlineStatus) ? "Story completed." : inlineStatus;
                return;
            }

            detailStageLabel.Text = string.IsNullOrEmpty(row.StageTitle)
                ? "Current Stage"
                : ("Stage: " + row.StageTitle);
            detailBodyLabel.Text = string.IsNullOrEmpty(row.StageBody)
                ? "Continue this storyline through exploration and choices."
                : row.StageBody;

            if (row.ObjectiveBlocked)
            {
                string obj = !string.IsNullOrEmpty(row.Progress) ? row.Progress : "Finish the current objective first.";
                if (!string.IsNullOrEmpty(row.PinText))
                    obj = obj + "\n" + row.PinText;
                detailObjectiveLabel.Text = "Objective: " + obj;
            }
            else if (row.ObjectiveReady)
            {
                detailObjectiveLabel.Text = "A decision is ready. Choose your path.";
            }
            else
            {
                detailObjectiveLabel.Text = string.IsNullOrEmpty(row.PinText)
                    ? "Continue this storyline."
                    : ("Objective: " + row.PinText);
            }

            detailStatusLine.Text = inlineStatus ?? string.Empty;

            if (row.ObjectiveReady && !row.Completed)
            {
                SetPrimaryAction("Make Decision  [A]", () =>
                {
                    CloseWindow();
                    if (DynamicQuestDirector.Instance != null)
                        DynamicQuestDirector.Instance.OpenCurrentBeat(row.ArcId);
                });
            }

            // Track toggle for any active (non-done) story
            bool pinned = QuestPinStore.Instance != null && QuestPinStore.Instance.IsModernArcPinned(row.ArcId);
            SetSecondaryAction(pinned ? "Tracking  [X]" : "Track on Compass  [X]", () =>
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
                detailStatusLine.Text = inlineStatus;
                RefreshSecondaryTrackLabel(row.ArcId);
            });
        }

        void RefreshSecondaryTrackLabel(string arcId)
        {
            if (secondaryActionBtn == null || !secondaryActionBtn.Enabled)
                return;
            bool pinned = QuestPinStore.Instance != null && QuestPinStore.Instance.IsModernArcPinned(arcId);
            secondaryActionBtn.Label.Text = pinned ? "Tracking  [X]" : "Track on Compass  [X]";
            secondaryActionBtn.BackgroundColor = pinned ? ChipActive : ChipIdle;
        }

        void ShowStatusDetail()
        {
            ClearDetail();
            var sb = new StringBuilder();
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

            int epicDone = 0, sideDone = 0, shortDone = 0, active = 0;
            int happenings = 0, relics = 0;
            if (ModernQuestStateStore.Instance != null)
            {
                var data = ModernQuestStateStore.Instance.Data;
                for (int i = 0; i < ModernQuestCatalog.Arcs.Length; i++)
                {
                    var arc = ModernQuestCatalog.Arcs[i];
                    var st = ModernQuestStateStore.Instance.GetOrCreateArc(arc.Id);
                    if (st.Completed)
                    {
                        if (arc.Tier == ModernQuestTier.Epic) epicDone++;
                        else if (arc.Tier == ModernQuestTier.Medium) sideDone++;
                        else shortDone++;
                    }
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

                sb.AppendFormat("Region: {0}   Legal Rep: {1}\n", region, legalRep);
                sb.AppendFormat("Closed - Epic {0}  Side {1}  Short {2}   Active {3}\n",
                    epicDone, sideDone, shortDone, active);
                sb.AppendFormat("Happenings: {0}   Relics: {1}\n", happenings, relics);
                sb.AppendFormat("Contracts done: {0}   Foes felled: {1}\n", data.ContractsCompleted, data.EnemiesSlain);

                if (data.WorldTitles != null && data.WorldTitles.Count > 0)
                {
                    sb.Append("Titles: ");
                    for (int i = 0; i < data.WorldTitles.Count; i++)
                    {
                        if (i > 0) sb.Append(", ");
                        sb.Append(data.WorldTitles[i]);
                    }
                }
                else
                    sb.Append("Titles: (none yet)");
            }
            else
            {
                sb.AppendFormat("Region: {0}   Legal Rep: {1}\nNo chronicle data yet.", region, legalRep);
            }

            detailTitleLabel.Text = "World Status & Reputation";
            detailMetaLabel.Text = "STATUS";
            detailMetaLabel.TextColor = GoldSoft;
            detailStageLabel.Text = string.Empty;
            detailBodyLabel.Text = sb.ToString();
            detailObjectiveLabel.Text = "Vanilla guild & main quests remain in Journal.";
            detailStatusLine.Text = inlineStatus ?? string.Empty;
        }

        void ShowGenericDetail(
            string title,
            string tier,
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
            detailMetaLabel.Text = string.Format("{0}  -  {1}", tier, status);
            detailMetaLabel.TextColor = ReadyGold;
            detailStageLabel.Text = string.Empty;
            detailBodyLabel.Text = body ?? string.Empty;
            detailObjectiveLabel.Text = objective ?? string.Empty;
            detailStatusLine.Text = inlineStatus ?? string.Empty;
            if (!string.IsNullOrEmpty(primaryLabel) && primary != null)
                SetPrimaryAction(primaryLabel, primary);
            if (!string.IsNullOrEmpty(secondaryLabel) && secondary != null)
                SetSecondaryAction(secondaryLabel, secondary);
        }

        void SetPrimaryAction(string label, System.Action action)
        {
            primaryAction = action;
            primaryActionBtn.Enabled = true;
            primaryActionBtn.Label.Text = label;
            primaryActionBtn.BackgroundColor = ActionGold;
            primaryActionBtn.Outline.Color = Gold;
        }

        void SetSecondaryAction(string label, System.Action action)
        {
            secondaryAction = action;
            secondaryActionBtn.Enabled = true;
            secondaryActionBtn.Label.Text = label;
        }

        void RefreshFooter()
        {
            if (footerLabel == null)
                return;
            footerLabel.Text = ModernMenuStyle.GamepadPrompt(
                "D-Pad: Select  |  LB/RB: Tabs  |  LT/RT: Page  |  A: Action  |  X: Track  |  B: Exit",
                "Tap row / tabs   Page   Close");
        }
    }
}
