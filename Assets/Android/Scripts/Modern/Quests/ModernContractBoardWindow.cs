// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Location-scoped contract board — browse, accept, track, and turn in posted work.
    /// </summary>
    public class ModernContractBoardWindow : DaggerfallPopupWindow
    {
        static readonly Color ControllerLegendBg = new Color(0.07f, 0.07f, 0.09f, 1f);
        static readonly Color ControllerLegendGold = new Color(0.98f, 0.82f, 0.35f, 1f);
        static readonly Color ControllerLegendText = new Color(0.95f, 0.92f, 0.78f, 1f);

        readonly string originTown;
        readonly string originRegion;
        readonly int originMapId;

        Panel panel;
        Panel listPanel;
        Panel detailPanel;
        TextLabel detailTitleLabel;
        TextLabel detailMetaLabel;
        Panel sealBadgePanel;
        TextLabel sealBadgeLabel;
        TextLabel hazardNoteLabel;
        TextLabel detailStakesLabel;
        TextLabel detailBodyLabel;
        TextLabel detailObjectiveLabel;
        readonly List<Button> listButtons = new List<Button>();
        readonly List<TextLabel> listThreatTags = new List<TextLabel>();
        readonly List<Button> actionButtons = new List<Button>();
        readonly List<ModernContractState> contracts = new List<ModernContractState>();
        readonly GamepadMenuNavigator listNav = new GamepadMenuNavigator();
        int focusIndex;
        int selected = -1;
        int detailWrapWidth;
        int detailScrollY;
        int detailContentHeight;
        int scrollOffset;
        int visibleRows = 7;
        float cachedListW;
        float cachedBodyH;
        float cachedRowH = 16f;

        Button acceptBtn;
        Button trackBtn;
        Button turnInBtn;
        Button scrollUpBtn;
        Button scrollDownBtn;
        TextLabel boardStatusLabel;

        Panel controllerLegendBar;
        Panel controllerLegendAccent;
        TextLabel controllerLegendLabel;
        bool controllerLegendAdded;
        string lastLegendPromptText;
        float lastLegendParentW = -1f;
        float lastLegendBarH = -1f;
        float lastLegendTextScale = -1f;

        const int ActionAccept = 0;
        const int ActionTrack = 1;
        const int ActionTurnIn = 2;

        public ModernContractBoardWindow(IUserInterfaceManager uiManager)
            : this(uiManager, null, null, 0)
        {
        }

        public ModernContractBoardWindow(IUserInterfaceManager uiManager, string town, string region, int mapId)
            : base(uiManager)
        {
            AllowCancel = true;
            originTown = town;
            originRegion = region;
            originMapId = mapId;
        }

        protected override void Setup()
        {
            ParentPanel.BackgroundColor = ScreenDimColor;

            ResolveScope(out string town, out string region, out int mapId);

            if (DynamicQuestDirector.Instance != null)
                DynamicQuestDirector.Instance.RefreshBoardContractsForTown(town, region, mapId);

            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            // Keep strictly inside 320×200 NativePanel — unfolded 360 overflowed and clipped the title.
            float width = unfolded ? 312f : 300f;
            float height = unfolded ? 186f : 182f;

            panel = new Panel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Middle,
                Size = new Vector2(width, height),
                BackgroundColor = new Color(0.04f, 0.05f, 0.09f, 0.96f)
            };
            panel.Outline.Enabled = true;
            panel.Outline.Color = new Color(0.9f, 0.75f, 0.3f, 0.85f);
            NativePanel.Components.Add(panel);

            string header = string.IsNullOrEmpty(town) ? "Contract Board" : ("Contract Board - " + town);
            // Balanced top padding; panel now fits NativePanel so the title is never sliced.
            TextLabel title = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(10, 8), header, panel);
            title.TextColor = new Color(0.98f, 0.9f, 0.55f);
            title.ShadowColor = Color.clear;
            title.TextScale = 0.78f;
            title.VerticalAlignment = VerticalAlignment.None;
            title.MaxWidth = (int)(width - 20);

            float listW = width * 0.42f;
            float detailW = width - listW - 18f;
            float bodyTop = 28f;
            float bodyH = height - 60f;

            listPanel = new Panel
            {
                Position = new Vector2(8f, bodyTop),
                Size = new Vector2(listW, bodyH),
                BackgroundColor = new Color(0.06f, 0.07f, 0.11f, 0.92f)
            };
            listPanel.Outline.Enabled = true;
            listPanel.Outline.Color = new Color(0.35f, 0.4f, 0.48f, 0.6f);
            panel.Components.Add(listPanel);

            detailPanel = new Panel
            {
                Position = new Vector2(10f + listW, bodyTop),
                Size = new Vector2(detailW, bodyH - 18f),
                BackgroundColor = new Color(0.05f, 0.06f, 0.1f, 0.94f)
            };
            detailPanel.Outline.Enabled = true;
            detailPanel.Outline.Color = new Color(0.35f, 0.4f, 0.48f, 0.55f);
            panel.Components.Add(detailPanel);

            // Four distinct sections — TextLabel ignores '\n' so each gets its own label.
            const float detailPadX = 12f;
            detailWrapWidth = Mathf.Max(40, (int)(detailW - detailPadX * 2f));
            // Match ModernChronicleWindow arm's-length right-pane scales.
            detailTitleLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(detailPadX, 4), string.Empty, detailPanel);
            detailTitleLabel.TextColor = new Color(0.98f, 0.9f, 0.55f);
            detailTitleLabel.ShadowColor = Color.clear;
            detailTitleLabel.TextScale = 1.05f;
            detailTitleLabel.WrapText = true;
            detailTitleLabel.WrapWords = true;
            detailTitleLabel.MaxWidth = detailWrapWidth;

            detailMetaLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(detailPadX, 18), string.Empty, detailPanel);
            detailMetaLabel.TextColor = new Color(0.78f, 0.76f, 0.68f);
            detailMetaLabel.ShadowColor = Color.clear;
            detailMetaLabel.TextScale = 0.86f;
            detailMetaLabel.WrapText = true;
            detailMetaLabel.WrapWords = true;
            detailMetaLabel.MaxWidth = detailWrapWidth;

            sealBadgePanel = new Panel
            {
                Position = new Vector2(detailPadX, 26),
                Size = new Vector2(detailWrapWidth, 12f),
                BackgroundColor = new Color(0.24f, 0.16f, 0.09f, 0.95f)
            };
            sealBadgePanel.Outline.Enabled = true;
            sealBadgePanel.Outline.Color = new Color(0.80f, 0.55f, 0.32f, 0.85f);
            detailPanel.Components.Add(sealBadgePanel);

            sealBadgeLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(3, 1), string.Empty, sealBadgePanel);
            sealBadgeLabel.TextColor = new Color(0.80f, 0.55f, 0.32f);
            sealBadgeLabel.ShadowColor = Color.clear;
            sealBadgeLabel.TextScale = 0.78f;
            sealBadgeLabel.WrapText = false;
            sealBadgeLabel.MaxWidth = Mathf.Max(20, detailWrapWidth - 6);

            hazardNoteLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(detailPadX, 40), string.Empty, detailPanel);
            hazardNoteLabel.TextColor = new Color(0.93f, 0.85f, 0.68f);
            hazardNoteLabel.ShadowColor = Color.clear;
            hazardNoteLabel.TextScale = 0.82f;
            hazardNoteLabel.WrapText = true;
            hazardNoteLabel.WrapWords = true;
            hazardNoteLabel.MaxWidth = detailWrapWidth;

            detailStakesLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(detailPadX, 28), string.Empty, detailPanel);
            detailStakesLabel.TextColor = new Color(0.96f, 0.88f, 0.62f);
            detailStakesLabel.ShadowColor = Color.clear;
            detailStakesLabel.TextScale = 0.92f;
            detailStakesLabel.WrapText = true;
            detailStakesLabel.WrapWords = true;
            detailStakesLabel.MaxWidth = detailWrapWidth;

            detailBodyLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(detailPadX, 36), string.Empty, detailPanel);
            detailBodyLabel.TextColor = new Color(0.92f, 0.90f, 0.82f);
            detailBodyLabel.ShadowColor = Color.clear;
            detailBodyLabel.TextScale = 1.02f;
            detailBodyLabel.WrapText = true;
            detailBodyLabel.WrapWords = true;
            detailBodyLabel.MaxWidth = detailWrapWidth;

            detailObjectiveLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(detailPadX, 60), string.Empty, detailPanel);
            detailObjectiveLabel.TextColor = new Color(0.98f, 0.82f, 0.42f);
            detailObjectiveLabel.ShadowColor = Color.clear;
            detailObjectiveLabel.TextScale = 0.94f;
            detailObjectiveLabel.WrapText = true;
            detailObjectiveLabel.WrapWords = true;
            detailObjectiveLabel.MaxWidth = detailWrapWidth;

            // Action row sits near the bottom edge so status has breathing room above Track.
            float actionY = bodyTop + bodyH - 10f;
            float actionW = (detailW - 6f) / 3f;
            acceptBtn = ModernMenuStyle.MakeButton(panel, new Rect(10f + listW, actionY, actionW, 13f),
                "Accept", new Color(0.1f, 0.16f, 0.12f, 0.95f));
            acceptBtn.Label.TextScale = 0.52f;
            acceptBtn.OnMouseClick += (s, p) => DoAccept();
            actionButtons.Add(acceptBtn);

            trackBtn = ModernMenuStyle.MakeButton(panel,
                new Rect(12f + listW + actionW, actionY, actionW, 13f),
                "Track", new Color(0.12f, 0.14f, 0.2f, 0.95f));
            trackBtn.Label.TextScale = 0.52f;
            trackBtn.OnMouseClick += (s, p) => DoTrack();
            actionButtons.Add(trackBtn);

            turnInBtn = ModernMenuStyle.MakeButton(panel,
                new Rect(14f + listW + actionW * 2f, actionY, actionW, 13f),
                "Turn In", new Color(0.18f, 0.14f, 0.08f, 0.95f));
            turnInBtn.Label.TextScale = 0.52f;
            turnInBtn.OnMouseClick += (s, p) => DoTurnIn();
            actionButtons.Add(turnInBtn);

            // Centered status line above the action row (matches centered Track), readable + wrapping.
            const float statusPadAboveActions = 16f;
            boardStatusLabel = DaggerfallUI.AddTextLabel(
                DaggerfallUI.DefaultFont,
                new Vector2(10f + listW, actionY - statusPadAboveActions),
                string.Empty,
                panel);
            boardStatusLabel.TextColor = new Color(0.98f, 0.86f, 0.45f);
            boardStatusLabel.ShadowColor = Color.clear;
            boardStatusLabel.TextScale = 0.80f;
            boardStatusLabel.WrapText = true;
            boardStatusLabel.WrapWords = true;
            boardStatusLabel.MaxWidth = (int)detailW;
            boardStatusLabel.HorizontalTextAlignment = TextLabel.HorizontalTextAlignmentSetting.Center;
            boardStatusLabel.Size = new Vector2(detailW, 14f);

            scrollUpBtn = ModernMenuStyle.MakeButton(panel,
                new Rect(listW - 2f, bodyTop + 1f, 10f, 10f),
                "^", Color.clear);
            scrollUpBtn.Label.TextScale = 0.55f;
            scrollUpBtn.Label.TextColor = ModernMenuStyle.GoldSoft;
            scrollUpBtn.OnMouseClick += (s, p) => ScrollList(-1);
            scrollUpBtn.Enabled = false;

            scrollDownBtn = ModernMenuStyle.MakeButton(panel,
                new Rect(listW - 2f, bodyTop + bodyH - 12f, 10f, 10f),
                "v", Color.clear);
            scrollDownBtn.Label.TextScale = 0.55f;
            scrollDownBtn.Label.TextColor = ModernMenuStyle.GoldSoft;
            scrollDownBtn.OnMouseClick += (s, p) => ScrollList(1);
            scrollDownBtn.Enabled = false;

            RebuildContractList(listW, bodyH);
            EnsureControllerLegend();
        }

        void ResolveScope(out string town, out string region, out int mapId)
        {
            town = originTown;
            region = originRegion;
            mapId = originMapId;
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null
                    && GameManager.Instance.PlayerGPS.HasCurrentLocation)
                {
                    if (string.IsNullOrEmpty(town))
                        town = GameManager.Instance.PlayerGPS.CurrentLocation.Name;
                    if (string.IsNullOrEmpty(region))
                        region = GameManager.Instance.PlayerGPS.CurrentLocation.RegionName;
                    if (mapId == 0)
                        mapId = GameManager.Instance.PlayerGPS.CurrentMapID;
                }
            }
            catch { /* GPS unavailable */ }
        }

        void RebuildContractList(float listW, float bodyH)
        {
            cachedListW = listW;
            cachedBodyH = bodyH;
            cachedRowH = 16f;
            visibleRows = Mathf.Max(1, (int)((bodyH - 4f) / cachedRowH));

            for (int i = 0; i < listButtons.Count; i++)
                listPanel.Components.Remove(listButtons[i]);
            listButtons.Clear();
            for (int i = 0; i < listThreatTags.Count; i++)
                listPanel.Components.Remove(listThreatTags[i]);
            listThreatTags.Clear();
            contracts.Clear();

            ResolveScope(out string town, out string region, out int mapId);
            if (ModernQuestStateStore.Instance != null)
                contracts.AddRange(ModernQuestStateStore.Instance.GetPostedContractsForTown(mapId));

            scrollOffset = Mathf.Clamp(scrollOffset, 0, Mathf.Max(0, contracts.Count - visibleRows));
            RebuildVisibleRows();

            if (contracts.Count == 0)
            {
                selected = -1;
                focusIndex = 0;
                RenderEmptyDetail();
                RefreshActionButtons();
                SyncBoardStatusForSelection();
            }
            else
            {
                if (selected < 0 || selected >= contracts.Count)
                    selected = 0;
                EnsureVisibleSelection();
                SelectContract(selected);
                focusIndex = selected - scrollOffset;
            }
            RefreshFocus();
            RefreshScrollButtons();
        }

        void RebuildVisibleRows()
        {
            for (int i = 0; i < listButtons.Count; i++)
                listPanel.Components.Remove(listButtons[i]);
            listButtons.Clear();
            for (int i = 0; i < listThreatTags.Count; i++)
                listPanel.Components.Remove(listThreatTags[i]);
            listThreatTags.Clear();

            float y = 2f;
            int end = Mathf.Min(contracts.Count, scrollOffset + visibleRows);
            const float tagW = 26f;
            for (int i = scrollOffset; i < end; i++)
            {
                ModernContractState c = contracts[i];
                string suffix = c.Accepted ? "  [Accepted]" : string.Empty;
                if (c.Accepted && DynamicQuestDirector.CanTurnInContract(c))
                    suffix = "  [Ready]";
                string compact = DynamicQuestDirector.FormatCompactThreatTag(c);
                string label = string.Format("{0}  ({1}g){2}", c.Title, c.GoldReward, suffix);
                int absIdx = i;
                float rowW = Mathf.Max(8f, cachedListW - 14f);
                Button b = DaggerfallUI.AddButton(
                    new Vector2(2, y),
                    new Vector2(rowW, cachedRowH - 1f),
                    listPanel);
                b.Label.Text = label;
                b.Label.TextScale = 0.7f;
                b.Label.TextColor = new Color(0.95f, 0.93f, 0.85f);
                b.Label.ShadowColor = Color.clear;
                b.Label.MaxWidth = Mathf.Max(8, (int)(rowW - tagW - 4f));
                b.BackgroundColor = new Color(0.1f, 0.12f, 0.18f, 0.92f);
                b.Outline.Enabled = true;
                b.Outline.Color = new Color(0.45f, 0.5f, 0.55f, 0.7f);
                b.OnMouseClick += (s, p) =>
                {
                    SelectContract(absIdx);
                    focusIndex = absIdx - scrollOffset;
                    RefreshFocus();
                };
                listButtons.Add(b);

                // Right-aligned compact seal so the colored tag is never ellipsis-truncated.
                TextLabel tag = DaggerfallUI.AddTextLabel(
                    DaggerfallUI.DefaultFont,
                    new Vector2(2f + rowW - tagW, y + 2f),
                    compact,
                    listPanel);
                tag.TextScale = 0.62f;
                tag.TextColor = DynamicQuestDirector.GetThreatSealTextColor(c);
                tag.ShadowColor = Color.clear;
                tag.MaxWidth = (int)tagW;
                tag.HorizontalAlignment = HorizontalAlignment.Right;
                tag.Size = new Vector2(tagW, cachedRowH - 2f);
                listThreatTags.Add(tag);
                y += cachedRowH;
            }
        }

        void ScrollList(int delta)
        {
            int maxOffset = Mathf.Max(0, contracts.Count - visibleRows);
            int next = Mathf.Clamp(scrollOffset + delta, 0, maxOffset);
            if (next == scrollOffset)
                return;
            scrollOffset = next;
            if (selected < scrollOffset)
                selected = scrollOffset;
            if (selected >= scrollOffset + visibleRows)
                selected = scrollOffset + visibleRows - 1;
            RebuildVisibleRows();
            if (selected >= 0 && selected < contracts.Count)
            {
                focusIndex = selected - scrollOffset;
                RenderContractDetail(contracts[selected]);
                RefreshActionButtons();
                SyncBoardStatusForSelection();
            }
            RefreshFocus();
            RefreshScrollButtons();
        }

        void EnsureVisibleSelection()
        {
            if (selected < 0)
                return;
            if (selected < scrollOffset)
                scrollOffset = selected;
            if (selected >= scrollOffset + visibleRows)
                scrollOffset = selected - visibleRows + 1;
            scrollOffset = Mathf.Clamp(scrollOffset, 0, Mathf.Max(0, contracts.Count - visibleRows));
            RebuildVisibleRows();
        }

        void RefreshScrollButtons()
        {
            bool canScroll = contracts.Count > visibleRows;
            if (scrollUpBtn != null)
                scrollUpBtn.Enabled = canScroll && scrollOffset > 0;
            if (scrollDownBtn != null)
                scrollDownBtn.Enabled = canScroll && scrollOffset + visibleRows < contracts.Count;
        }

        void SelectContract(int idx)
        {
            if (idx < 0 || idx >= contracts.Count)
                return;
            if (idx != selected)
                detailScrollY = 0;
            selected = idx;
            EnsureVisibleSelection();
            focusIndex = selected - scrollOffset;
            RenderContractDetail(contracts[idx]);
            RefreshActionButtons();
            RefreshScrollButtons();
            SyncBoardStatusForSelection();
        }

        void SetBoardStatus(string msg)
        {
            if (boardStatusLabel != null)
                boardStatusLabel.Text = msg ?? string.Empty;
        }

        void RenderEmptyDetail()
        {
            ResolveScope(out string town, out string region, out int mapId);
            _ = region;
            _ = mapId;
            string townName = string.IsNullOrEmpty(town) ? "this town" : town;

            // TextLabel ignores '\n' — split the exact empty-board copy across title + body
            // so both lines wrap cleanly with no ellipsis truncation.
            if (detailTitleLabel != null)
                detailTitleLabel.Text = "No new contracts are posted in " + townName + " right now.";
            if (detailMetaLabel != null)
                detailMetaLabel.Text = string.Empty;
            if (detailStakesLabel != null)
                detailStakesLabel.Text = string.Empty;
            if (sealBadgeLabel != null)
                sealBadgeLabel.Text = string.Empty;
            if (sealBadgePanel != null)
                sealBadgePanel.Enabled = false;
            if (hazardNoteLabel != null)
                hazardNoteLabel.Text = string.Empty;
            if (detailBodyLabel != null)
                detailBodyLabel.Text = "Check back in a few days or try another town.";
            if (detailObjectiveLabel != null)
                detailObjectiveLabel.Text = string.Empty;
            LayoutDetailLabels();
            RefreshActionButtons();
        }

        void RenderContractDetail(ModernContractState c)
        {
            if (c == null)
            {
                RenderEmptyDetail();
                return;
            }

            if (detailTitleLabel != null)
                detailTitleLabel.Text = SanitizeForPixelFont(SanitizeContractText(c.Title)) ?? string.Empty;

            // Structured metadata on its own line — never mashed into the body.
            string meta = DynamicQuestDirector.FormatContractMetaLine(c);
            if (!string.IsNullOrEmpty(c.ArmorRewardId))
                meta = string.IsNullOrEmpty(meta)
                    ? "Bonus: unique armor on turn-in"
                    : (meta + "  |  Bonus: unique armor on turn-in");
            string venueLine = DynamicQuestDirector.FormatContractVenueLocationLine(c);
            if (!string.IsNullOrEmpty(venueLine))
                meta = string.IsNullOrEmpty(meta) ? venueLine : (meta + "  |  " + venueLine);
            if (detailMetaLabel != null)
                detailMetaLabel.Text = SanitizeForPixelFont(meta);

            if (sealBadgeLabel != null)
            {
                string badge = DynamicQuestDirector.FormatThreatTierBadge(c) ?? string.Empty;
                sealBadgeLabel.Text = SanitizeForPixelFont(badge);
                Color fg = DynamicQuestDirector.GetThreatSealTextColor(c);
                Color bg = DynamicQuestDirector.GetThreatSealBgColor(c);
                sealBadgeLabel.TextColor = fg;
                if (sealBadgePanel != null)
                {
                    sealBadgePanel.Enabled = !string.IsNullOrEmpty(sealBadgeLabel.Text);
                    sealBadgePanel.BackgroundColor = bg;
                    sealBadgePanel.Outline.Enabled = true;
                    sealBadgePanel.Outline.Color = new Color(fg.r, fg.g, fg.b, 0.85f);
                }
            }

            if (hazardNoteLabel != null)
            {
                string hazard = DynamicQuestDirector.GetContractHazardNote(c) ?? string.Empty;
                hazardNoteLabel.Text = SanitizeForPixelFont(hazard.Replace('\n', ' ').Replace('\r', ' ').Trim());
                hazardNoteLabel.TextColor = new Color(0.93f, 0.85f, 0.68f);
                hazardNoteLabel.WrapText = true;
                hazardNoteLabel.WrapWords = true;
            }

            if (detailStakesLabel != null)
            {
                // Badge is shown as the wax-seal pill; keep the stakes line as standing only.
                string stakes = DynamicQuestDirector.FormatContractStakesLine(c) ?? string.Empty;
                string badge = DynamicQuestDirector.FormatThreatTierBadge(c) ?? string.Empty;
                stakes = stakes.Replace('\n', ' ').Replace('\r', ' ').Trim();
                if (!string.IsNullOrEmpty(badge) && stakes.StartsWith(badge, System.StringComparison.Ordinal))
                {
                    stakes = stakes.Substring(badge.Length).TrimStart();
                    if (stakes.StartsWith("|", System.StringComparison.Ordinal))
                        stakes = stakes.Substring(1).TrimStart();
                }
                detailStakesLabel.Text = SanitizeForPixelFont(stakes);
            }

            // Story description only — no ObjectiveHint / Reward / From / Due / return notes.
            string body = string.Empty;
            if (!string.IsNullOrEmpty(c.Body))
                body = SanitizeForPixelFont(SanitizeContractText(c.Body)).Replace('\n', ' ').Replace('\r', ' ').Trim();
            if (detailBodyLabel != null)
                detailBodyLabel.Text = body;

            // Concrete objective + live kill progress on its own label (no duplicated hint in body).
            if (detailObjectiveLabel != null)
            {
                string objective = DynamicQuestDirector.FormatContractObjectiveLine(c);
                detailObjectiveLabel.Text = SanitizeForPixelFont(SanitizeContractText(objective))
                    .Replace('\n', ' ').Replace('\r', ' ').Trim();
            }

            LayoutDetailLabels();
        }

        void LayoutDetailLabels()
        {
            float panelW = detailPanel != null ? detailPanel.Size.x : 140f;
            float panelH = detailPanel != null ? detailPanel.Size.y : 100f;
            const float detailPadX = 12f;
            int wrapW = Mathf.Max(40, (int)(panelW - detailPadX * 2f));
            detailWrapWidth = wrapW;

            // Title -> Meta -> Wax-Seal Badge -> Hazard Note -> Stakes -> Story -> Objective.
            const float bottomSafe = 22f;
            float gapTitle = 6f;
            float gapMeta = 8f;
            float gapBadge = 4f;
            float gapHazard = 6f;
            float gapStakes = 8f;
            float gapBody = 10f;

            float Measure()
            {
                float y = 4f;
                if (detailTitleLabel != null)
                {
                    detailTitleLabel.TextScale = 1.05f;
                    detailTitleLabel.MaxWidth = wrapW;
                    detailTitleLabel.WrapText = true;
                    detailTitleLabel.WrapWords = true;
                    detailTitleLabel.RefreshLayout();
                    y += Mathf.Max(12f, detailTitleLabel.TextHeight) + gapTitle;
                }
                if (detailMetaLabel != null)
                {
                    detailMetaLabel.TextScale = 0.86f;
                    detailMetaLabel.MaxWidth = wrapW;
                    detailMetaLabel.WrapText = true;
                    detailMetaLabel.WrapWords = true;
                    detailMetaLabel.RefreshLayout();
                    y += Mathf.Max(9f, detailMetaLabel.TextHeight) + gapMeta;
                }
                if (sealBadgeLabel != null && !string.IsNullOrEmpty(sealBadgeLabel.Text))
                {
                    sealBadgeLabel.TextScale = 0.78f;
                    sealBadgeLabel.MaxWidth = Mathf.Max(20, wrapW - 6);
                    sealBadgeLabel.WrapText = false;
                    sealBadgeLabel.RefreshLayout();
                    float badgeH = Mathf.Max(11f, sealBadgeLabel.TextHeight + 3f);
                    if (sealBadgePanel != null)
                        sealBadgePanel.Size = new Vector2(wrapW, badgeH);
                    y += badgeH + gapBadge;
                }
                if (hazardNoteLabel != null && !string.IsNullOrEmpty(hazardNoteLabel.Text))
                {
                    hazardNoteLabel.TextScale = 0.82f;
                    hazardNoteLabel.MaxWidth = wrapW;
                    hazardNoteLabel.WrapText = true;
                    hazardNoteLabel.WrapWords = true;
                    hazardNoteLabel.RefreshLayout();
                    y += Mathf.Max(9f, hazardNoteLabel.TextHeight) + gapHazard;
                }
                if (detailStakesLabel != null && !string.IsNullOrEmpty(detailStakesLabel.Text))
                {
                    detailStakesLabel.TextScale = 0.92f;
                    detailStakesLabel.MaxWidth = wrapW;
                    detailStakesLabel.WrapText = true;
                    detailStakesLabel.WrapWords = true;
                    detailStakesLabel.RefreshLayout();
                    y += Mathf.Max(9f, detailStakesLabel.TextHeight) + gapStakes;
                }
                if (detailBodyLabel != null)
                {
                    detailBodyLabel.TextScale = 1.02f;
                    detailBodyLabel.MaxWidth = wrapW;
                    detailBodyLabel.WrapText = true;
                    detailBodyLabel.WrapWords = true;
                    detailBodyLabel.RefreshLayout();
                    y += Mathf.Max(12f, detailBodyLabel.TextHeight) + gapBody;
                }
                if (detailObjectiveLabel != null)
                {
                    detailObjectiveLabel.TextScale = 0.94f;
                    detailObjectiveLabel.MaxWidth = wrapW;
                    detailObjectiveLabel.WrapText = true;
                    detailObjectiveLabel.WrapWords = true;
                    detailObjectiveLabel.RefreshLayout();
                    y += Mathf.Max(12f, detailObjectiveLabel.TextHeight);
                }
                return y;
            }

            float contentH = Measure();
            float avail = Mathf.Max(20f, panelH - bottomSafe);
            if (contentH > avail)
            {
                gapTitle = 4f;
                gapMeta = 4f;
                gapBadge = 3f;
                gapHazard = 3f;
                gapStakes = 4f;
                gapBody = 4f;
                contentH = Measure();
            }

            int maxScroll = Mathf.Max(0, Mathf.CeilToInt(contentH - avail));
            detailContentHeight = Mathf.CeilToInt(contentH);
            detailScrollY = Mathf.Clamp(detailScrollY, 0, maxScroll);
            float y = 4f - detailScrollY;

            if (detailTitleLabel != null)
            {
                detailTitleLabel.Position = new Vector2(detailPadX, y);
                y += Mathf.Max(12f, detailTitleLabel.TextHeight) + gapTitle;
            }
            if (detailMetaLabel != null)
            {
                detailMetaLabel.Position = new Vector2(detailPadX, y);
                y += Mathf.Max(9f, detailMetaLabel.TextHeight) + gapMeta;
            }
            if (sealBadgePanel != null)
            {
                bool hasBadge = sealBadgeLabel != null && !string.IsNullOrEmpty(sealBadgeLabel.Text);
                sealBadgePanel.Enabled = hasBadge;
                if (sealBadgeLabel != null)
                    sealBadgeLabel.Enabled = hasBadge;
                if (hasBadge)
                {
                    float badgeH = Mathf.Max(11f, sealBadgeLabel.TextHeight + 3f);
                    sealBadgePanel.Position = new Vector2(detailPadX, y);
                    sealBadgePanel.Size = new Vector2(wrapW, badgeH);
                    sealBadgeLabel.Position = new Vector2(3f, 1f);
                    y += badgeH + gapBadge;
                }
            }
            if (hazardNoteLabel != null)
            {
                bool hasHazard = !string.IsNullOrEmpty(hazardNoteLabel.Text);
                hazardNoteLabel.Enabled = hasHazard;
                if (hasHazard)
                {
                    hazardNoteLabel.Position = new Vector2(detailPadX, y);
                    y += Mathf.Max(9f, hazardNoteLabel.TextHeight) + gapHazard;
                }
            }
            if (detailStakesLabel != null)
            {
                bool hasStakes = !string.IsNullOrEmpty(detailStakesLabel.Text);
                detailStakesLabel.Enabled = hasStakes;
                if (hasStakes)
                {
                    detailStakesLabel.Position = new Vector2(detailPadX, y);
                    y += Mathf.Max(9f, detailStakesLabel.TextHeight) + gapStakes;
                }
            }
            if (detailBodyLabel != null)
            {
                detailBodyLabel.Position = new Vector2(detailPadX, y);
                y += Mathf.Max(12f, detailBodyLabel.TextHeight) + gapBody;
            }
            if (detailObjectiveLabel != null)
            {
                detailObjectiveLabel.Position = new Vector2(detailPadX, y);
                float remainH = Mathf.Max(12f, panelH - (y + detailScrollY) - bottomSafe);
                detailObjectiveLabel.Size = new Vector2(wrapW, remainH);
                detailObjectiveLabel.RefreshLayout();
            }
        }

        /// <summary>Strip any leftover #alias# / {token} placeholders so they never reach the UI.</summary>
        static string SanitizeContractText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;
            var sb = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == '#')
                {
                    int end = text.IndexOf('#', i + 1);
                    if (end > i)
                    {
                        i = end;
                        continue;
                    }
                }
                if (ch == '{')
                {
                    int end = text.IndexOf('}', i + 1);
                    if (end > i)
                    {
                        i = end;
                        continue;
                    }
                }
                sb.Append(ch);
            }
            return sb.ToString().Trim();
        }

        /// <summary>
        /// Normalize punctuation the DFU ASCII pixel font cannot render (avoids '?' glyphs).
        /// </summary>
        static string SanitizeForPixelFont(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;

            var sb = new StringBuilder(text.Length + 8);
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                switch (ch)
                {
                    case '\u2014': // —
                    case '\u2013': // –
                        sb.Append(" - ");
                        break;
                    case '\u2192': // →
                        sb.Append(" -> ");
                        break;
                    case '\u2194': // ↔
                        sb.Append(" <-> ");
                        break;
                    case '\u00B7': // ·
                        sb.Append(" - ");
                        break;
                    case '\u2026': // …
                        sb.Append("...");
                        break;
                    case '\u2018': // ‘
                    case '\u2019': // ’
                    case '\u201A': // ‚
                    case '\u2032': // ′
                        sb.Append('\'');
                        break;
                    case '\u201C': // “
                    case '\u201D': // ”
                    case '\u201E': // „
                    case '\u2033': // ″
                        sb.Append('"');
                        break;
                    default:
                        if (ch > 127)
                            sb.Append(' ');
                        else
                            sb.Append(ch);
                        break;
                }
            }
            return sb.ToString().Trim();
        }

        void DoAccept()
        {
            if (selected < 0 || selected >= contracts.Count || ModernQuestStateStore.Instance == null)
                return;
            ModernContractState c = contracts[selected];
            // Ready contracts turn in via A (same as Y) instead of "Already accepted."
            if (c.Accepted && DynamicQuestDirector.CanTurnInContract(c))
            {
                DoTurnIn();
                return;
            }
            if (c.Accepted)
            {
                ShowStatus("Already accepted.");
                return;
            }
            if (!ModernQuestStateStore.Instance.TryAcceptContract(c.ContractId))
                return;
            // Refresh from store so deadline / venue fields match what TryAcceptContract wrote.
            ModernContractState accepted = ModernQuestStateStore.Instance.FindAcceptedContractByTitle(c.Title);
            if (accepted != null)
                c = accepted;
            else
                c.Accepted = true;
            contracts[selected] = c;

            // Auto-track on accept so HUD Quest Tracker, compass, and Travel Map marker appear immediately.
            if (QuestPinStore.Instance != null)
            {
                QuestPinStore.Instance.PinModernObjective(
                    c.Title,
                    DynamicQuestDirector.FormatContractLivePin(c));
            }

            RebuildVisibleRows();
            focusIndex = selected - scrollOffset;
            RenderContractDetail(c);
            RefreshActionButtons();
            RefreshFocus();
            RefreshScrollButtons();
            ShowStatus("Accepted & tracking: " + c.Title);
        }

        void DoTrack()
        {
            if (selected < 0 || selected >= contracts.Count)
                return;
            detailScrollY = 0;
            ModernContractState c = contracts[selected];
            if (QuestPinStore.Instance != null)
            {
                QuestPinStore.Instance.PinModernObjective(
                    c.Title,
                    DynamicQuestDirector.FormatContractLivePin(c));
            }
            ShowStatus("Tracking: " + c.Title);
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        void DoTurnIn()
        {
            if (selected < 0 || selected >= contracts.Count || DynamicQuestDirector.Instance == null)
                return;
            ModernContractState c = contracts[selected];
            if (!DynamicQuestDirector.CanTurnInContract(c))
            {
                if (DynamicQuestDirector.IsContractObjectiveMet(c)
                    && !DynamicQuestDirector.IsPlayerAtContractOrigin(c))
                {
                    string town = string.IsNullOrEmpty(c.OriginTown) ? "the origin town" : c.OriginTown;
                    ShowStatus("Return to " + town + " to turn in");
                }
                else
                    ShowStatus("Not ready to turn in.");
                return;
            }

            // Creative archetypes: authored resolution choice (never Quiet Cut Yes/No).
            if (DynamicQuestDirector.IsCreativeArchetype(c))
            {
                ModernContractState captured = c;
                if (c.ResolutionChosenInWorld)
                {
                    CompleteTurnIn(captured, false, c.ResolutionId);
                    return;
                }
                if (DynamicQuestDirector.ContractOffersResolutionChoice(c))
                {
                    var win = new ModernContractResolutionChoiceWindow(uiManager, captured, resolutionId =>
                    {
                        CompleteTurnIn(captured, false, resolutionId);
                    });
                    uiManager.PushWindow(win);
                    return;
                }
                CompleteTurnIn(captured, false, c.ResolutionId);
                return;
            }

            // Shady / quiet cut: second turn-in path when Underworld standing or morally gray.
            if (ModernFactionStanding.CanOfferShadyTurnIn(c))
            {
                ModernContractState captured = c;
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
                    if (button == DaggerfallMessageBox.MessageBoxButtons.Yes)
                        CompleteTurnIn(captured, false);
                    else if (button == DaggerfallMessageBox.MessageBoxButtons.No)
                        CompleteTurnIn(captured, true);
                };
                uiManager.PushWindow(box);
                return;
            }

            CompleteTurnIn(c, false);
        }

        void CompleteTurnIn(ModernContractState c, bool shadyTwist)
        {
            CompleteTurnIn(c, shadyTwist, null);
        }

        void CompleteTurnIn(ModernContractState c, bool shadyTwist, string resolutionId)
        {
            if (c == null || DynamicQuestDirector.Instance == null)
                return;

            DynamicQuestDirector.ContractTurnInPayout payout;
            if (!DynamicQuestDirector.Instance.TurnInContract(c, shadyTwist, resolutionId, out payout))
            {
                ShowStatus("Not ready to turn in.");
                return;
            }

            // Banner in the open board; HUD toast already fired from TurnInContract.
            string confirm = payout.Confirmation;
            int keepFocus = Mathf.Clamp(selected, 0, Mathf.Max(0, contracts.Count - 2));
            selected = keepFocus;
            RebuildContractList(cachedListW, cachedBodyH);
            SetBoardStatus(confirm);
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        void ShowStatus(string msg)
        {
            SetBoardStatus(msg);
            if (ModernQuestToast.Instance != null)
                ModernQuestToast.Show(msg, 3f);
            else
                DaggerfallUI.AddHUDText(msg);
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        public override void Update()
        {
            base.Update();
            RefreshActionButtons();
            EnsureControllerLegend();
            ApplyControllerLegendLayout();
            HandleDetailScroll();
            HandleGamepad();
        }

        void HandleDetailScroll()
        {
            int maxScroll = Mathf.Max(0, detailContentHeight - Mathf.CeilToInt(
                (detailPanel != null ? detailPanel.Size.y : 100f) - 22f));
            if (maxScroll <= 0)
                return;

            int dy = 0;
            if (Input.GetKeyDown(KeyCode.PageDown))
                dy = 1;
            else if (Input.GetKeyDown(KeyCode.PageUp))
                dy = -1;
            else
            {
                Vector2 stick = AndroidXboxGamepadAdapter.RightStick;
                if (stick.y <= -0.55f)
                    dy = 1;
                else if (stick.y >= 0.55f)
                    dy = -1;
            }
            if (dy == 0)
                return;
            int next = Mathf.Clamp(detailScrollY + dy * 8, 0, maxScroll);
            if (next == detailScrollY)
                return;
            detailScrollY = next;
            LayoutDetailLabels();
        }

        void HandleGamepad()
        {
            int listCount = listButtons.Count;
            int totalFocus = listCount + actionButtons.Count;
            if (totalFocus == 0)
                return;

            int dx = 0;
            int dy = 0;
            if (listNav.TryGetNavigationStep(out dx, out dy))
            {
                if (dy != 0 && focusIndex < listCount)
                {
                    // Move absolute selection through the full contract list (scroll as needed).
                    int nextAbs = Mathf.Clamp(selected + dy, 0, contracts.Count - 1);
                    if (nextAbs != selected)
                    {
                        SelectContract(nextAbs);
                        focusIndex = selected - scrollOffset;
                        RefreshFocus();
                    }
                    else if (dy < 0 && scrollOffset > 0)
                    {
                        ScrollList(-1);
                    }
                    else if (dy > 0 && scrollOffset + visibleRows < contracts.Count)
                    {
                        ScrollList(1);
                    }
                }
                else if (dy != 0)
                {
                    // On action row: Up returns to list, Down cycles actions.
                    if (dy < 0 && selected >= 0)
                    {
                        focusIndex = selected - scrollOffset;
                        RefreshFocus();
                    }
                    else
                    {
                        focusIndex = (focusIndex + dy + totalFocus) % totalFocus;
                        RefreshFocus();
                    }
                }
                else if (dx != 0)
                {
                    if (dx > 0 && focusIndex < listCount)
                    {
                        ModernContractState c = selected >= 0 && selected < contracts.Count ? contracts[selected] : null;
                        if (c != null && DynamicQuestDirector.CanTurnInContract(c))
                            focusIndex = listCount + ActionTurnIn;
                        else if (acceptBtn != null && acceptBtn.Enabled)
                            focusIndex = listCount + ActionAccept;
                        else
                            focusIndex = listCount + ActionTrack;
                    }
                    else if (dx < 0 && focusIndex >= listCount && selected >= 0)
                        focusIndex = selected - scrollOffset;
                    else
                        focusIndex = (focusIndex + dx + totalFocus) % totalFocus;
                    RefreshFocus();
                }
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxA);
                ModernContractState c = selected >= 0 && selected < contracts.Count ? contracts[selected] : null;
                bool canTurnIn = c != null && DynamicQuestDirector.CanTurnInContract(c);
                // A on a ready row (or Turn In) turns in; otherwise Accept / focused action.
                if (focusIndex < listCount)
                {
                    if (canTurnIn)
                        DoTurnIn();
                    else
                        DoAccept();
                }
                else if (focusIndex == listCount + ActionAccept)
                {
                    if (canTurnIn)
                        DoTurnIn();
                    else
                        DoAccept();
                }
                else if (focusIndex == listCount + ActionTrack)
                    DoTrack();
                else if (focusIndex == listCount + ActionTurnIn)
                    DoTurnIn();
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxX))
            {
                if (focusIndex == listCount + ActionTrack || focusIndex < listCount)
                    DoTrack();
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY))
            {
                if (focusIndex == listCount + ActionTurnIn || focusIndex < listCount)
                    DoTurnIn();
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                || InputManager.Instance.GetBackButtonDown())
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxB);
                CloseWindow();
            }
        }

        void RefreshFocus()
        {
            int listCount = listButtons.Count;
            for (int i = 0; i < listCount; i++)
            {
                bool on = focusIndex < listCount && i == focusIndex;
                // High-contrast selected row: dark-amber fill + bright gold border + warm off-white text.
                listButtons[i].Outline.Color = on
                    ? new Color(0.88f, 0.72f, 0.34f, 1.0f)
                    : new Color(0.45f, 0.5f, 0.55f, 0.7f);
                listButtons[i].BackgroundColor = on
                    ? new Color(0.24f, 0.19f, 0.08f, 0.96f)
                    : new Color(0.1f, 0.12f, 0.18f, 0.92f);
                listButtons[i].Label.TextColor = on
                    ? new Color(0.99f, 0.96f, 0.88f, 1.0f)
                    : new Color(0.95f, 0.93f, 0.85f);
            }
            for (int i = 0; i < actionButtons.Count; i++)
            {
                bool on = focusIndex == listCount + i;
                actionButtons[i].Outline.Enabled = true;
                actionButtons[i].Outline.Color = on
                    ? new Color(1f, 0.82f, 0.28f, 0.95f)
                    : new Color(0.45f, 0.5f, 0.55f, 0.55f);
            }
        }

        void RefreshActionButtons()
        {
            ModernContractState c = selected >= 0 && selected < contracts.Count ? contracts[selected] : null;
            bool has = c != null;
            bool canTurnIn = has && DynamicQuestDirector.CanTurnInContract(c);
            if (acceptBtn != null)
            {
                // Hide Accept / Track / Turn In cleanly when no contract is selected (empty board).
                acceptBtn.Enabled = has && (!c.Accepted || canTurnIn);
                acceptBtn.Label.Text = canTurnIn ? "Turn In" : "Accept";
            }
            if (trackBtn != null)
                trackBtn.Enabled = has;
            if (turnInBtn != null)
            {
                turnInBtn.Enabled = canTurnIn;
                if (has && DynamicQuestDirector.IsContractObjectiveMet(c)
                    && !DynamicQuestDirector.IsPlayerAtContractOrigin(c))
                    turnInBtn.Label.Text = "Return";
                else
                    turnInBtn.Label.Text = "Turn In";
            }
        }

        /// <summary>
        /// Bottom action bar must always mirror the currently selected contract:
        /// accepted → tracking banner; unaccepted → clear banner so Accept/Track show.
        /// </summary>
        void SyncBoardStatusForSelection()
        {
            ModernContractState c = selected >= 0 && selected < contracts.Count ? contracts[selected] : null;
            if (c == null)
            {
                SetBoardStatus(string.Empty);
                return;
            }
            if (c.Accepted)
                SetBoardStatus("Accepted & tracking: " + c.Title);
            else
                SetBoardStatus(string.Empty);
        }

        void EnsureControllerLegend()
        {
            bool show = GamepadMapInput.IsActive
                || (AndroidXboxGamepadAdapter.IsGamepadMode && !AndroidXboxGamepadAdapter.HasRecentTouchActivity);
            if (!show)
            {
                if (controllerLegendBar != null)
                    controllerLegendBar.Enabled = false;
                return;
            }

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

            bool gamepad = GamepadMapInput.IsActive
                || (AndroidXboxGamepadAdapter.IsGamepadMode && !AndroidXboxGamepadAdapter.HasRecentTouchActivity);
            if (!gamepad)
            {
                controllerLegendBar.Enabled = false;
                return;
            }

            float letterboxBelow = 0f;
            Rect parentR = ParentPanel.Rectangle;
            Rect nativeR = parentR;
            if (NativePanel != null)
            {
                _ = NativePanel.Rectangle;
                nativeR = NativePanel.Rectangle;
                letterboxBelow = Mathf.Max(0f, parentR.yMax - nativeR.yMax);
            }

            const float minBottomLetterbox = 18f;
            if (letterboxBelow < minBottomLetterbox)
            {
                controllerLegendBar.Enabled = false;
                return;
            }

            Vector2 nativeScale = Vector2.one;
            if (NativePanel != null)
                nativeScale = NativePanel.LocalScale;
            if (nativeScale.x < 1.05f || nativeScale.y < 1.05f)
            {
                float pw = ParentPanel.Size.x;
                float ph = ParentPanel.Size.y;
                if (pw > 1f && ph > 1f)
                {
                    float scale = pw > ph ? ph / 200f : pw / 320f;
                    if (320f * scale > pw)
                        scale = pw / 320f;
                    if (scale >= 1.05f)
                        nativeScale = new Vector2(scale, scale);
                }
            }

            float parentW = ParentPanel.Size.x;
            if (parentW < 8f)
                parentW = parentR.width;

            float barY = nativeR.yMax - parentR.yMin;
            float barH = letterboxBelow;
            float sx = Mathf.Max(1f, nativeScale.x);
            float accentH = Mathf.Clamp(barH * 0.08f, 1.5f, 2f);

            // One clean opaque full-width bar — matches Quest Journal / Inventory legend style.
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

            string promptText = GetContractBoardControllerPrompt();
            float maxScaleForHeight = Mathf.Max(1.0f, ((barH - accentH) * 0.42f) / 7f);
            float textScale = Mathf.Clamp(0.62f * sx, 1.0f, Mathf.Min(4.2f, maxScaleForHeight));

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

            // Do not force Size — leave TextLabel auto size so Center/Middle alignment works
            // (forcing full-bar Size previously caused overlapping / misformatted prompts).
            controllerLegendLabel.HorizontalAlignment = HorizontalAlignment.Center;
            controllerLegendLabel.VerticalAlignment = VerticalAlignment.Middle;
            controllerLegendLabel.Position = new Vector2(0f, accentH * 0.5f);
        }

        string GetContractBoardControllerPrompt()
        {
            ModernContractState c = selected >= 0 && selected < contracts.Count ? contracts[selected] : null;
            bool canTurnIn = c != null && DynamicQuestDirector.CanTurnInContract(c);
            if (canTurnIn)
            {
                return ModernMenuStyle.GamepadPrompt(
                    "D-Pad Select | A/Y Turn In | X Track | B Close",
                    "Tap row / Turn In / Track   Close");
            }
            return ModernMenuStyle.GamepadPrompt(
                "D-Pad Select | A Accept | X Track | Y Turn In | B Close",
                "Tap row / Accept / Track / Turn In   Close");
        }
    }
}