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
    /// v5: full-height ParentPanel canvas, Petrock/Fell fonts, flat list + detail chrome.
    /// </summary>
    public class ModernContractBoardWindow : DaggerfallPopupWindow
    {
        // v6 Jarvis palette (ui_design_spec_v6.md) — flat tonal surfaces, 1px hairlines.
        static readonly Color CanvasBg = Hex(0x0C1119);          // SurfaceShell
        static readonly Color CanvasEdge = Hex(0x263242);         // HairlineDivider
        static readonly Color RailBg = Hex(0x101722);             // SurfaceColumn
        static readonly Color RowBg = Hex(0x131B28);
        static readonly Color RowSelected = Hex(0x192334);        // SurfaceRowSelected
        static readonly Color GoldAccent = Hex(0xDFBA62);         // GoldAccent
        static readonly Color AcceptFill = Hex(0x1A3448);         // ActionPrimaryBg
        static readonly Color TrackFill = Hex(0x3B2E12);          // ActionTrackBg
        static readonly Color TrashFill = Hex(0x2A1A1E);          // CloseBg
        static readonly Color TitleIvory = new Color(0.922f, 0.820f, 0.592f, 1f); // GoldTitle
        static readonly Color BodyIvory = new Color(0.918f, 0.925f, 0.937f, 1f);  // TextPrimary
        static readonly Color MetaMuted = new Color(0.604f, 0.663f, 0.737f, 1f);  // TextMuted
        static readonly Color ScrollTrack = new Color(0.10f, 0.13f, 0.17f, 1f);
        static readonly Color ScrollThumb = new Color(0.38f, 0.44f, 0.52f, 1f);
        static readonly Color SealSoft = new Color(0.102f, 0.137f, 0.196f, 0.98f); // #1A2332

        static readonly Color ControllerLegendBg = new Color(0.035f, 0.051f, 0.078f, 1f); // SurfaceLegendBar
        static readonly Color ControllerLegendGold = new Color(0.294f, 0.243f, 0.133f, 1f); // #4B3E22 hairline
        static readonly Color ControllerLegendText = new Color(0.847f, 0.831f, 0.761f, 1f); // #D8D4C2
        const float RefW = 2009f;
        const float RefH = 1517f;
        const float LegendBarHPx = 51f;

        readonly string originTown;
        readonly string originRegion;
        readonly int originMapId;

        Panel canvas;
        Panel canvasEdge;
        Panel headerBar;
        TextLabel titleLabel;
        TextLabel townLabel;
        Button closeBtn;

        Panel listPanel;
        Panel listDivider;
        Panel listScrollTrack;
        Panel listScrollThumb;
        Panel detailPanel;
        Panel detailViewport;

        TextLabel detailTitleLabel;
        TextLabel detailMetaLabel;
        Panel sealBadgePanel;
        Panel sealAccent;
        TextLabel sealBadgeLabel;
        TextLabel hazardNoteLabel;
        TextLabel detailBodyLabel;
        Panel objectiveStrip;
        Panel objectiveAccent;
        TextLabel objectiveHeaderLabel;
        TextLabel detailObjectiveLabel;
        Panel factionStrip;
        TextLabel factionHeaderLabel;
        TextLabel detailStakesLabel;

        readonly List<Button> listButtons = new List<Button>();
        readonly List<Panel> listAccents = new List<Panel>();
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
        float cachedRowH = 36f;
        float pixelScale = 2f;
        float lastParentW = -1f;
        float lastParentH = -1f;

        Button acceptBtn;
        Button trackBtn;
        Panel acceptAccent;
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
        const int ActionSecondary = 1;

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

        static Color Hex(int rgb, float a = 1f)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a);
        }

        protected override void Setup()
        {
            ParentPanel.BackgroundColor = CanvasBg;
            if (NativePanel != null)
                NativePanel.Enabled = false;

            ResolveScope(out string town, out string region, out int mapId);

            if (DynamicQuestDirector.Instance != null)
                DynamicQuestDirector.Instance.RefreshBoardContractsForTown(town, region, mapId);

            canvas = new Panel
            {
                BackgroundColor = CanvasBg,
                HorizontalAlignment = HorizontalAlignment.None,
                VerticalAlignment = VerticalAlignment.None
            };
            canvas.Outline.Enabled = true;
            canvas.Outline.Color = CanvasEdge;
            ParentPanel.Components.Add(canvas);

            canvasEdge = new Panel { BackgroundColor = CanvasEdge };
            canvas.Components.Add(canvasEdge);

            headerBar = new Panel { BackgroundColor = CanvasBg };
            canvas.Components.Add(headerBar);

            titleLabel = MakeHeaderLabel(headerBar, "CONTRACT BOARD");
            titleLabel.TextColor = GoldAccent;

            townLabel = MakeBodyLabel(headerBar, string.Empty);
            townLabel.TextColor = MetaMuted;

            closeBtn = MakeFlatButton(headerBar, "Close", TrashFill, false);
            closeBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                CloseWindow();
            };

            listPanel = new Panel { BackgroundColor = RailBg };
            canvas.Components.Add(listPanel);
            listPanel.OnMouseScrollUp += (s) => ScrollList(-1);
            listPanel.OnMouseScrollDown += (s) => ScrollList(1);

            listDivider = new Panel { BackgroundColor = CanvasEdge };
            canvas.Components.Add(listDivider);

            listScrollTrack = new Panel { BackgroundColor = ScrollTrack };
            listPanel.Components.Add(listScrollTrack);
            listScrollThumb = new Panel { BackgroundColor = ScrollThumb };
            listScrollTrack.Components.Add(listScrollThumb);

            detailPanel = new Panel { BackgroundColor = CanvasBg };
            canvas.Components.Add(detailPanel);

            detailViewport = new Panel { BackgroundColor = Color.clear };
            detailPanel.Components.Add(detailViewport);

            detailTitleLabel = MakeHeaderLabel(detailViewport, string.Empty);
            detailTitleLabel.TextColor = TitleIvory;
            detailTitleLabel.WrapText = true;
            detailTitleLabel.WrapWords = true;

            detailMetaLabel = MakeBodyLabel(detailViewport, string.Empty);
            detailMetaLabel.TextColor = MetaMuted;
            detailMetaLabel.WrapText = true;
            detailMetaLabel.WrapWords = true;

            sealBadgePanel = new Panel { BackgroundColor = SealSoft };
            sealBadgePanel.Outline.Enabled = false;
            detailViewport.Components.Add(sealBadgePanel);
            sealAccent = new Panel { BackgroundColor = GoldAccent };
            sealBadgePanel.Components.Add(sealAccent);
            sealBadgeLabel = MakeHeaderLabel(sealBadgePanel, string.Empty);
            sealBadgeLabel.WrapText = false;

            hazardNoteLabel = MakeBodyLabel(detailViewport, string.Empty);
            hazardNoteLabel.TextColor = BodyIvory;
            hazardNoteLabel.WrapText = true;
            hazardNoteLabel.WrapWords = true;

            detailBodyLabel = MakeBodyLabel(detailViewport, string.Empty);
            detailBodyLabel.TextColor = BodyIvory;
            detailBodyLabel.WrapText = true;
            detailBodyLabel.WrapWords = true;

            objectiveStrip = new Panel { BackgroundColor = new Color(0.10f, 0.13f, 0.17f, 0.95f) };
            objectiveStrip.Outline.Enabled = false;
            detailViewport.Components.Add(objectiveStrip);
            objectiveAccent = new Panel { BackgroundColor = GoldAccent };
            objectiveStrip.Components.Add(objectiveAccent);
            objectiveHeaderLabel = MakeHeaderLabel(objectiveStrip, "OBJECTIVE");
            objectiveHeaderLabel.TextColor = GoldAccent;
            detailObjectiveLabel = MakeBodyLabel(objectiveStrip, string.Empty);
            detailObjectiveLabel.TextColor = TitleIvory;
            detailObjectiveLabel.WrapText = true;
            detailObjectiveLabel.WrapWords = true;

            factionStrip = new Panel { BackgroundColor = Color.clear };
            detailViewport.Components.Add(factionStrip);
            factionHeaderLabel = MakeHeaderLabel(factionStrip, "FACTION IMPACT");
            factionHeaderLabel.TextColor = GoldAccent;
            detailStakesLabel = MakeBodyLabel(factionStrip, string.Empty);
            detailStakesLabel.TextColor = BodyIvory;
            detailStakesLabel.WrapText = true;
            detailStakesLabel.WrapWords = true;

            acceptBtn = MakeFlatButton(detailPanel, "Accept Contract", AcceptFill, true);
            acceptAccent = FindGoldAccent(acceptBtn);
            acceptBtn.OnMouseClick += (s, p) => DoPrimaryAction();
            actionButtons.Add(acceptBtn);

            trackBtn = MakeFlatButton(detailPanel, "Trash Posting", TrashFill, false);
            trackBtn.OnMouseClick += (s, p) => DoSecondaryAction();
            actionButtons.Add(trackBtn);

            boardStatusLabel = MakeBodyLabel(detailPanel, string.Empty);
            boardStatusLabel.TextColor = GoldAccent;
            boardStatusLabel.WrapText = true;
            boardStatusLabel.WrapWords = true;

            ClipTo(detailTitleLabel, detailViewport);
            ClipTo(detailMetaLabel, detailViewport);
            ClipTo(sealBadgePanel, detailViewport);
            ClipTo(hazardNoteLabel, detailViewport);
            ClipTo(detailBodyLabel, detailViewport);
            ClipTo(objectiveStrip, detailViewport);
            ClipTo(factionStrip, detailViewport);

            ApplyBoardLayout(true);
            EnsureControllerLegend();
        }

        TextLabel MakeHeaderLabel(Panel parent, string text)
        {
            TextLabel label = DaggerfallUI.AddTextLabel(ModernUiFonts.Header, Vector2.zero, text ?? string.Empty, parent);
            label.ShadowColor = Color.clear;
            label.TextColor = TitleIvory;
            ModernUiFonts.ApplyHeader(label);
            return label;
        }

        TextLabel MakeBodyLabel(Panel parent, string text)
        {
            TextLabel label = DaggerfallUI.AddTextLabel(ModernUiFonts.Body, Vector2.zero, text ?? string.Empty, parent);
            label.ShadowColor = Color.clear;
            label.TextColor = BodyIvory;
            ModernUiFonts.ApplyBody(label);
            return label;
        }

        Button MakeFlatButton(Panel parent, string text, Color fill, bool goldBar)
        {
            Button button = DaggerfallUI.AddButton(new Rect(0, 0, 8, 8), parent);
            button.BackgroundColor = fill;
            button.Outline.Enabled = false;
            button.Label.Text = text;
            button.Label.TextColor = goldBar ? GoldAccent : TitleIvory;
            button.Label.ShadowColor = Color.clear;
            ModernUiFonts.ApplyBody(button);
            if (goldBar)
            {
                Panel accent = new Panel
                {
                    BackgroundColor = GoldAccent,
                    Position = Vector2.zero
                };
                button.Components.Add(accent);
            }
            return button;
        }

        static Panel FindGoldAccent(Button button)
        {
            if (button == null)
                return null;
            for (int i = 0; i < button.Components.Count; i++)
            {
                Panel p = button.Components[i] as Panel;
                if (p != null && !(p is Outline))
                    return p;
            }
            return null;
        }

        static void ClipTo(BaseScreenComponent component, Panel viewport)
        {
            if (component == null || viewport == null)
                return;
            component.RestrictedRenderAreaCoordinateType = BaseScreenComponent.RestrictedRenderArea_CoordinateType.CustomParent;
            component.RestrictedRenderAreaCustomParent = viewport;
        }

        float ResolvePixelScale()
        {
            // Classic NativePanel path: LocalScale maps 320×200 → screen.
            // Only when NativePanel is enabled — disabled NativePanel still retains a large
            // LocalScale under CustomRenderTarget and would wrongly cap Fold comfort at 2.4×.
            if (NativePanel != null && NativePanel.Enabled)
            {
                Vector2 ns = NativePanel.LocalScale;
                if (ns.y >= 1.05f)
                    return Mathf.Clamp(ns.y, 1f, 2.4f);
            }

            // ParentPanel-hosted chrome is already in screen pixels (LocalScale ≈ 1).
            // NEVER use ParentPanel.Size.y / 200 — that blows TextScale ~7.5× on Fold.
            // v6: ~18% calmer than pr145-final (ph/560 → ph/680).
            float ph = ParentPanel != null ? ParentPanel.Size.y : 900f;
            if (ph < 8f)
                ph = 900f;
            return Mathf.Clamp(ph / 680f, 1.2f, 2.6f);
        }

        void ApplyBoardLayout(bool force)
        {
            if (ParentPanel == null || canvas == null)
                return;

            float parentW = ParentPanel.Size.x;
            float parentH = ParentPanel.Size.y;
            if (parentW < 8f || parentH < 8f)
            {
                Rect r = ParentPanel.Rectangle;
                parentW = r.width;
                parentH = r.height;
            }
            if (parentW < 8f || parentH < 8f)
                return;

            if (!force
                && Mathf.Abs(parentW - lastParentW) < 0.5f
                && Mathf.Abs(parentH - lastParentH) < 0.5f)
                return;

            lastParentW = parentW;
            lastParentH = parentH;
            pixelScale = ResolvePixelScale();

            // v6 geometry scaled from 2009×1517 reference (ui_design_spec_v6.md).
            float sx = parentW / RefW;
            float sy = parentH / RefH;
            float s = Mathf.Min(sx, sy);

            float side = Mathf.Max(8f, 36f * sx);
            float topMargin = Mathf.Max(8f, 36f * sy);
            float bottomMargin = Mathf.Max(LegendBarHPx * sy + 8f, 51f * sy + 12f);

            canvas.Position = new Vector2(side, topMargin);
            canvas.Size = new Vector2(Mathf.Max(80f, parentW - side * 2f), Mathf.Max(80f, parentH - topMargin - bottomMargin));
            canvas.BackgroundColor = CanvasBg;

            float cw = canvas.Size.x;
            float ch = canvas.Size.y;

            // Header band: 112 px ref — title + town + Close, then 1px divider + 18 px gap.
            float headerH = Mathf.Max(72f, 112f * sy);
            headerBar.Position = new Vector2(0f, 0f);
            headerBar.Size = new Vector2(cw, headerH);
            headerBar.BackgroundColor = Color.clear;

            titleLabel.TextScale = Mathf.Clamp(0.72f * pixelScale, 1.1f, 2.4f);
            titleLabel.Position = new Vector2(28f * sx, 14f * sy);
            titleLabel.MaxWidth = (int)(cw * 0.62f);
            titleLabel.TextColor = TitleIvory;

            townLabel.TextScale = Mathf.Clamp(0.42f * pixelScale, 0.9f, 1.8f);
            townLabel.Position = new Vector2(28f * sx, 64f * sy);
            townLabel.MaxWidth = (int)(cw * 0.62f);
            townLabel.TextColor = MetaMuted;

            // Close: exact 148×50 ref with centered label (>= 32 px horizontal padding).
            float closeW = Mathf.Max(120f, 148f * sx);
            float closeH = Mathf.Max(40f, 50f * sy);
            float closeTextScale = Mathf.Clamp(0.42f * pixelScale, 0.9f, 1.8f);
            closeBtn.Position = new Vector2(cw - closeW - 28f * sx, 18f * sy);
            closeBtn.Size = new Vector2(closeW, closeH);
            closeBtn.BackgroundColor = TrashFill;
            closeBtn.Outline.Enabled = true;
            closeBtn.Outline.Color = Hex(0x5E353D);
            closeBtn.Outline.Thickness = 1;
            closeBtn.Label.TextScale = closeTextScale;
            closeBtn.Label.TextColor = BodyIvory;
            closeBtn.Label.HorizontalAlignment = HorizontalAlignment.Center;
            closeBtn.Label.VerticalAlignment = VerticalAlignment.Middle;
            closeBtn.Label.Position = Vector2.zero;

            if (canvasEdge != null)
            {
                canvasEdge.Position = new Vector2(28f * sx, headerH - 1f);
                canvasEdge.Size = new Vector2(Mathf.Max(8f, cw - 56f * sx), 1f);
                canvasEdge.BackgroundColor = CanvasEdge;
            }

            float bodyTop = headerH + Mathf.Max(14f, 18f * sy); // 26 px clear gap before list
            float bodyH = Mathf.Max(40f, ch - bodyTop - 8f);
            float gutter = Mathf.Max(12f, 24f * sx);
            float railW = Mathf.Floor(cw * 0.392f); // ~760/1937
            float dividerW = 1f;

            listPanel.Position = new Vector2(0f, bodyTop);
            listPanel.Size = new Vector2(railW, bodyH);
            listPanel.BackgroundColor = RailBg;

            listDivider.Position = new Vector2(railW, bodyTop);
            listDivider.Size = new Vector2(dividerW, bodyH);
            listDivider.BackgroundColor = CanvasEdge;

            float scrollW = Mathf.Max(5f, 6f * s);
            listScrollTrack.Position = new Vector2(railW - scrollW - 4f, 6f);
            listScrollTrack.Size = new Vector2(scrollW, Mathf.Max(8f, bodyH - 12f));

            float detailX = railW + gutter;
            float detailW = Mathf.Max(40f, cw - detailX);
            detailPanel.Position = new Vector2(detailX, bodyTop);
            detailPanel.Size = new Vector2(detailW, bodyH);
            detailPanel.BackgroundColor = RailBg;

            float actionH = Mathf.Max(44f, 54f * sy);
            float actionGap = Mathf.Max(10f, 18f * sx);
            float statusH = Mathf.Max(18f, 20f * sy);
            float actionY = bodyH - actionH - 22f * sy;
            float viewportH = Mathf.Max(24f, actionY - statusH - 12f);

            detailViewport.Position = new Vector2(0f, 0f);
            detailViewport.Size = new Vector2(detailW, viewportH);

            // Right-aligned primary action (240×54 ref) + Track beside it.
            float btnW = Mathf.Max(160f, Mathf.Min(240f * sx, (detailW - 64f * sx - actionGap) * 0.5f));
            float actionsRight = detailW - 32f * sx;
            acceptBtn.Position = new Vector2(actionsRight - btnW, actionY);
            acceptBtn.Size = new Vector2(btnW, actionH);
            acceptBtn.BackgroundColor = AcceptFill;
            acceptBtn.Label.TextScale = Mathf.Clamp(0.42f * pixelScale, 0.9f, 1.8f);
            if (acceptAccent != null)
            {
                acceptAccent.Position = Vector2.zero;
                acceptAccent.Size = new Vector2(Mathf.Max(3f, 4f * s), actionH);
                acceptAccent.BackgroundColor = GoldAccent;
            }

            trackBtn.Position = new Vector2(actionsRight - btnW * 2f - actionGap, actionY);
            trackBtn.Size = new Vector2(btnW, actionH);
            trackBtn.BackgroundColor = TrackFill;
            trackBtn.Label.TextScale = Mathf.Clamp(0.42f * pixelScale, 0.9f, 1.8f);

            boardStatusLabel.Position = new Vector2(32f * sx, actionY - statusH - 2f);
            boardStatusLabel.Size = new Vector2(detailW - 64f * sx, statusH);
            boardStatusLabel.MaxWidth = Mathf.Max(40, (int)(detailW - 64f * sx));
            boardStatusLabel.TextScale = Mathf.Clamp(0.38f * pixelScale, 0.8f, 1.6f);

            float detailPadX = 32f * sx;
            detailWrapWidth = Mathf.Max(40, (int)(detailW - detailPadX * 2f));

            cachedListW = railW;
            cachedBodyH = bodyH;
            // v6: rowHeight 114 + rowGap 12 at reference.
            cachedRowH = Mathf.Max(96f, 126f * sy);
            visibleRows = Mathf.Max(1, (int)((bodyH - 8f) / cachedRowH));

            RebuildContractList(railW, bodyH);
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
            if (cachedRowH < 8f)
                cachedRowH = 36f;
            visibleRows = Mathf.Max(1, (int)((bodyH - 8f) / cachedRowH));

            ClearListRows();
            contracts.Clear();

            ResolveScope(out string town, out string region, out int mapId);
            _ = region;
            if (townLabel != null)
                townLabel.Text = string.IsNullOrEmpty(town) ? "Posted work" : town;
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

        void ClearListRows()
        {
            for (int i = 0; i < listButtons.Count; i++)
                listPanel.Components.Remove(listButtons[i]);
            listButtons.Clear();
            listAccents.Clear();
            listThreatTags.Clear();
        }

        void RebuildVisibleRows()
        {
            ClearListRows();

            float sy = lastParentH > 8f ? lastParentH / RefH : 1f;
            float sx = lastParentW > 8f ? lastParentW / RefW : 1f;
            // v6: rowHeight 114 + rowGap 12; badge column 82 + 14 inset.
            float rowGap = Mathf.Max(10f, 12f * sy);
            float y = 16f * sy;
            int end = Mathf.Min(contracts.Count, scrollOffset + visibleRows);
            float tagW = Mathf.Max(72f, 82f * sx);
            float tagPadR = Mathf.Max(12f, 14f * sx);
            float scrollReserve = listScrollTrack != null ? listScrollTrack.Size.x + 10f : 10f;
            float rowW = Mathf.Max(8f, cachedListW - 16f * sx - scrollReserve);
            float accentW = 4f;
            float rowInnerH = Mathf.Max(80f, cachedRowH - rowGap);

            for (int i = scrollOffset; i < end; i++)
            {
                ModernContractState c = contracts[i];
                string suffix = string.Empty;
                if (c.Accepted && DynamicQuestDirector.CanTurnInContract(c))
                    suffix = "  Ready";
                else if (c.Accepted)
                    suffix = "  Accepted";
                string compact = DynamicQuestDirector.FormatCompactThreatTag(c);
                string label = string.Format("{0}  {1}g{2}", c.Title, c.GoldReward, suffix);
                int absIdx = i;

                Button b = DaggerfallUI.AddButton(
                    new Vector2(4f, y),
                    new Vector2(rowW, rowInnerH),
                    listPanel);
                b.Label.Text = label;
                b.Label.TextScale = 0.52f * pixelScale;
                b.Label.TextColor = TitleIvory;
                b.Label.ShadowColor = Color.clear;
                b.Label.MaxWidth = Mathf.Max(8, (int)(rowW - tagW - tagPadR - accentW - 14f));
                b.Label.WrapText = true;
                b.Label.WrapWords = true;
                b.Label.HorizontalAlignment = HorizontalAlignment.None;
                b.Label.VerticalAlignment = VerticalAlignment.Middle;
                b.Label.Position = new Vector2(accentW + 10f, 0f);
                ModernUiFonts.ApplyBody(b);
                b.BackgroundColor = RowBg;
                b.Outline.Enabled = false;
                b.OnMouseClick += (s, p) =>
                {
                    SelectContract(absIdx);
                    focusIndex = absIdx - scrollOffset;
                    RefreshFocus();
                };
                b.OnMouseScrollUp += (s) => ScrollList(-1);
                b.OnMouseScrollDown += (s) => ScrollList(1);

                Panel accent = new Panel
                {
                    Position = Vector2.zero,
                    Size = new Vector2(accentW, rowInnerH),
                    BackgroundColor = Color.clear
                };
                b.Components.Add(accent);
                listAccents.Add(accent);
                listButtons.Add(b);

                TextLabel tag = DaggerfallUI.AddTextLabel(
                    ModernUiFonts.Body,
                    new Vector2(rowW - tagW - tagPadR, 0f),
                    compact,
                    b);
                tag.TextScale = 0.48f * pixelScale;
                tag.TextColor = DynamicQuestDirector.GetThreatSealTextColor(c);
                tag.ShadowColor = Color.clear;
                tag.MaxWidth = (int)tagW;
                tag.HorizontalAlignment = HorizontalAlignment.Right;
                tag.VerticalAlignment = VerticalAlignment.Middle;
                tag.Size = new Vector2(tagW, rowInnerH);
                ModernUiFonts.ApplyBody(tag);
                listThreatTags.Add(tag);
                y += cachedRowH;
            }

            // Keep the slim scrollbar above rebuilt rows.
            if (listScrollTrack != null)
            {
                listPanel.Components.Remove(listScrollTrack);
                listPanel.Components.Add(listScrollTrack);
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
            if (listScrollTrack == null || listScrollThumb == null)
                return;

            bool canScroll = contracts.Count > visibleRows;
            listScrollTrack.Enabled = canScroll;
            listScrollThumb.Enabled = canScroll;
            if (!canScroll)
                return;

            float trackH = listScrollTrack.Size.y;
            float thumbH = Mathf.Max(16f, trackH * visibleRows / Mathf.Max(1, contracts.Count));
            int maxOffset = Mathf.Max(1, contracts.Count - visibleRows);
            float t = scrollOffset / (float)maxOffset;
            listScrollThumb.Size = new Vector2(listScrollTrack.Size.x, thumbH);
            listScrollThumb.Position = new Vector2(0f, t * Mathf.Max(0f, trackH - thumbH));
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
            if (objectiveStrip != null)
                objectiveStrip.Enabled = false;
            if (factionStrip != null)
                factionStrip.Enabled = false;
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
                // v6 wax-seal pill: "III · Perilous" — no raw brackets / ASCII stars.
                string badge = DynamicQuestDirector.FormatThreatTierBadge(c) ?? string.Empty;
                badge = badge.Trim().TrimStart('[').TrimEnd(']').Trim();
                sealBadgeLabel.Text = SanitizeForPixelFont(badge);
                Color fg = DynamicQuestDirector.GetThreatSealTextColor(c);
                Color bg = DynamicQuestDirector.GetThreatSealBgColor(c);
                sealBadgeLabel.TextColor = fg;
                if (sealBadgePanel != null)
                {
                    sealBadgePanel.Enabled = !string.IsNullOrEmpty(sealBadgeLabel.Text);
                    sealBadgePanel.Outline.Enabled = false;
                    sealBadgePanel.BackgroundColor = SoftSealFill(bg);
                    if (sealAccent != null)
                        sealAccent.BackgroundColor = fg;
                }
            }

            if (hazardNoteLabel != null)
            {
                string hazard = DynamicQuestDirector.GetContractHazardNote(c) ?? string.Empty;
                hazardNoteLabel.Text = SanitizeForPixelFont(hazard.Replace('\n', ' ').Replace('\r', ' ').Trim());
                hazardNoteLabel.TextColor = BodyIvory;
                hazardNoteLabel.WrapText = true;
                hazardNoteLabel.WrapWords = true;
            }

            if (detailStakesLabel != null)
            {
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

            string body = string.Empty;
            if (!string.IsNullOrEmpty(c.Body))
                body = SanitizeForPixelFont(SanitizeContractText(c.Body)).Replace('\n', ' ').Replace('\r', ' ').Trim();
            if (detailBodyLabel != null)
                detailBodyLabel.Text = body;

            if (detailObjectiveLabel != null)
            {
                // Section header already says OBJECTIVE — strip duplicate "Objective:" prefix.
                string objective = DynamicQuestDirector.FormatContractObjectiveLine(c) ?? string.Empty;
                objective = SanitizeForPixelFont(SanitizeContractText(objective))
                    .Replace('\n', ' ').Replace('\r', ' ').Trim();
                if (objective.StartsWith("Objective:", System.StringComparison.OrdinalIgnoreCase))
                    objective = objective.Substring("Objective:".Length).TrimStart();
                detailObjectiveLabel.Text = objective;
            }

            LayoutDetailLabels();
        }

        static Color SoftSealFill(Color bg)
        {
            return new Color(bg.r * 0.72f + 0.05f, bg.g * 0.72f + 0.05f, bg.b * 0.72f + 0.06f, 0.88f);
        }

        void LayoutDetailLabels()
        {
            float panelW = detailViewport != null ? detailViewport.Size.x : 140f;
            float panelH = detailViewport != null ? detailViewport.Size.y : 100f;
            const float detailPadX = 16f;
            int wrapW = Mathf.Max(40, (int)(panelW - detailPadX * 2f));
            detailWrapWidth = wrapW;

            float titleScale = 0.86f * pixelScale;
            float metaScale = 0.50f * pixelScale;
            float sealScale = 0.52f * pixelScale;
            float bodyScale = 0.56f * pixelScale;
            float hazardScale = 0.50f * pixelScale;
            float sectionScale = 0.50f * pixelScale;
            float accentW = Mathf.Max(3f, 4f * Mathf.Min(pixelScale, 2.8f));

            // Generous section gaps so title → meta → seal → body → objective → stakes breathe.
            float gapCap = 3.0f;
            float gapTitle = 12f * Mathf.Min(pixelScale, gapCap);
            float gapMeta = 14f * Mathf.Min(pixelScale, gapCap);
            float gapBadge = 12f * Mathf.Min(pixelScale, gapCap);
            float gapHazard = 12f * Mathf.Min(pixelScale, gapCap);
            float gapBody = 16f * Mathf.Min(pixelScale, gapCap);
            float gapSection = 14f * Mathf.Min(pixelScale, gapCap);

            float Measure()
            {
                float y = 8f;
                if (detailTitleLabel != null)
                {
                    detailTitleLabel.TextScale = titleScale;
                    detailTitleLabel.MaxWidth = wrapW;
                    detailTitleLabel.WrapText = true;
                    detailTitleLabel.WrapWords = true;
                    detailTitleLabel.RefreshLayout();
                    y += Mathf.Max(16f, detailTitleLabel.TextHeight) + gapTitle;
                }
                if (detailMetaLabel != null)
                {
                    detailMetaLabel.TextScale = metaScale;
                    detailMetaLabel.MaxWidth = wrapW;
                    detailMetaLabel.WrapText = true;
                    detailMetaLabel.WrapWords = true;
                    detailMetaLabel.RefreshLayout();
                    y += Mathf.Max(12f, detailMetaLabel.TextHeight) + gapMeta;
                }
                if (sealBadgeLabel != null && !string.IsNullOrEmpty(sealBadgeLabel.Text))
                {
                    sealBadgeLabel.TextScale = sealScale;
                    sealBadgeLabel.MaxWidth = Mathf.Max(20, wrapW - 16);
                    sealBadgeLabel.WrapText = false;
                    sealBadgeLabel.RefreshLayout();
                    float badgeH = Mathf.Max(18f, sealBadgeLabel.TextHeight + 8f);
                    if (sealBadgePanel != null)
                        sealBadgePanel.Size = new Vector2(wrapW, badgeH);
                    y += badgeH + gapBadge;
                }
                if (hazardNoteLabel != null && !string.IsNullOrEmpty(hazardNoteLabel.Text))
                {
                    hazardNoteLabel.TextScale = hazardScale;
                    hazardNoteLabel.MaxWidth = wrapW;
                    hazardNoteLabel.WrapText = true;
                    hazardNoteLabel.WrapWords = true;
                    hazardNoteLabel.RefreshLayout();
                    y += Mathf.Max(12f, hazardNoteLabel.TextHeight) + gapHazard;
                }
                if (detailBodyLabel != null)
                {
                    detailBodyLabel.TextScale = bodyScale;
                    detailBodyLabel.MaxWidth = wrapW;
                    detailBodyLabel.WrapText = true;
                    detailBodyLabel.WrapWords = true;
                    detailBodyLabel.RefreshLayout();
                    y += Mathf.Max(14f, detailBodyLabel.TextHeight) + gapBody;
                }
                if (detailObjectiveLabel != null && !string.IsNullOrEmpty(detailObjectiveLabel.Text))
                {
                    objectiveHeaderLabel.TextScale = sectionScale;
                    objectiveHeaderLabel.RefreshLayout();
                    detailObjectiveLabel.TextScale = bodyScale;
                    detailObjectiveLabel.MaxWidth = Mathf.Max(20, wrapW - 16);
                    detailObjectiveLabel.WrapText = true;
                    detailObjectiveLabel.WrapWords = true;
                    detailObjectiveLabel.RefreshLayout();
                    float objH = 10f + objectiveHeaderLabel.TextHeight + 4f + detailObjectiveLabel.TextHeight + 8f;
                    y += objH + gapSection;
                }
                if (detailStakesLabel != null && !string.IsNullOrEmpty(detailStakesLabel.Text))
                {
                    factionHeaderLabel.TextScale = sectionScale;
                    factionHeaderLabel.RefreshLayout();
                    detailStakesLabel.TextScale = metaScale;
                    detailStakesLabel.MaxWidth = wrapW;
                    detailStakesLabel.WrapText = true;
                    detailStakesLabel.WrapWords = true;
                    detailStakesLabel.RefreshLayout();
                    y += factionHeaderLabel.TextHeight + 4f + detailStakesLabel.TextHeight;
                }
                return y;
            }

            float contentH = Measure();
            float avail = Mathf.Max(20f, panelH - 8f);
            if (contentH > avail)
            {
                gapTitle = 4f;
                gapMeta = 5f;
                gapBadge = 4f;
                gapHazard = 4f;
                gapBody = 6f;
                gapSection = 6f;
                contentH = Measure();
            }

            int maxScroll = Mathf.Max(0, Mathf.CeilToInt(contentH - avail));
            detailContentHeight = Mathf.CeilToInt(contentH);
            detailScrollY = Mathf.Clamp(detailScrollY, 0, maxScroll);
            float y = 8f - detailScrollY;

            if (detailTitleLabel != null)
            {
                detailTitleLabel.Position = new Vector2(detailPadX, y);
                y += Mathf.Max(16f, detailTitleLabel.TextHeight) + gapTitle;
            }
            if (detailMetaLabel != null)
            {
                detailMetaLabel.Position = new Vector2(detailPadX, y);
                y += Mathf.Max(12f, detailMetaLabel.TextHeight) + gapMeta;
            }
            if (sealBadgePanel != null)
            {
                bool hasBadge = sealBadgeLabel != null && !string.IsNullOrEmpty(sealBadgeLabel.Text);
                sealBadgePanel.Enabled = hasBadge;
                if (sealBadgeLabel != null)
                    sealBadgeLabel.Enabled = hasBadge;
                if (hasBadge)
                {
                    float badgeH = Mathf.Max(18f, sealBadgeLabel.TextHeight + 8f);
                    sealBadgePanel.Position = new Vector2(detailPadX, y);
                    sealBadgePanel.Size = new Vector2(wrapW, badgeH);
                    if (sealAccent != null)
                    {
                        sealAccent.Position = Vector2.zero;
                        sealAccent.Size = new Vector2(accentW, badgeH);
                    }
                    sealBadgeLabel.Position = new Vector2(accentW + 8f, 4f);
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
                    y += Mathf.Max(12f, hazardNoteLabel.TextHeight) + gapHazard;
                }
            }
            if (detailBodyLabel != null)
            {
                detailBodyLabel.Enabled = !string.IsNullOrEmpty(detailBodyLabel.Text);
                if (detailBodyLabel.Enabled)
                {
                    detailBodyLabel.Position = new Vector2(detailPadX, y);
                    y += Mathf.Max(14f, detailBodyLabel.TextHeight) + gapBody;
                }
            }
            if (objectiveStrip != null)
            {
                bool hasObj = detailObjectiveLabel != null && !string.IsNullOrEmpty(detailObjectiveLabel.Text);
                objectiveStrip.Enabled = hasObj;
                if (hasObj)
                {
                    float objH = 10f + objectiveHeaderLabel.TextHeight + 4f + detailObjectiveLabel.TextHeight + 8f;
                    objectiveStrip.Position = new Vector2(detailPadX, y);
                    objectiveStrip.Size = new Vector2(wrapW, objH);
                    if (objectiveAccent != null)
                    {
                        objectiveAccent.Position = Vector2.zero;
                        objectiveAccent.Size = new Vector2(accentW, objH);
                    }
                    objectiveHeaderLabel.Position = new Vector2(accentW + 8f, 5f);
                    detailObjectiveLabel.Position = new Vector2(accentW + 8f, 7f + objectiveHeaderLabel.TextHeight);
                    y += objH + gapSection;
                }
            }
            if (factionStrip != null)
            {
                bool hasFaction = detailStakesLabel != null && !string.IsNullOrEmpty(detailStakesLabel.Text);
                factionStrip.Enabled = hasFaction;
                if (hasFaction)
                {
                    float facH = factionHeaderLabel.TextHeight + 4f + detailStakesLabel.TextHeight + 4f;
                    factionStrip.Position = new Vector2(detailPadX, y);
                    factionStrip.Size = new Vector2(wrapW, facH);
                    factionHeaderLabel.Position = new Vector2(0f, 0f);
                    detailStakesLabel.Position = new Vector2(0f, factionHeaderLabel.TextHeight + 4f);
                }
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

        void DoPrimaryAction()
        {
            ModernContractState c = selected >= 0 && selected < contracts.Count ? contracts[selected] : null;
            if (c != null && c.Accepted && DynamicQuestDirector.CanTurnInContract(c))
                DoTurnIn();
            else
                DoAccept();
        }

        void DoSecondaryAction()
        {
            ModernContractState c = selected >= 0 && selected < contracts.Count ? contracts[selected] : null;
            if (c == null)
                return;
            if (c.Accepted)
                DoUntrackOrTrack();
            else
                DoTrash();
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
                ShowToast("Already accepted.");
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
            ShowToast("Accepted: " + c.Title);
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
            ShowToast("Tracking: " + c.Title);
            RefreshActionButtons();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        void DoUntrackOrTrack()
        {
            if (selected < 0 || selected >= contracts.Count)
                return;
            ModernContractState c = contracts[selected];
            if (!c.Accepted)
            {
                DoTrash();
                return;
            }
            if (QuestPinStore.Instance != null && QuestPinStore.Instance.IsModernObjectivePinned(c.Title))
            {
                QuestPinStore.Instance.ClearModernPin();
                ShowToast("Untracked: " + c.Title);
                RefreshActionButtons();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                return;
            }
            DoTrack();
        }

        void DoTrash()
        {
            if (selected < 0 || selected >= contracts.Count || ModernQuestStateStore.Instance == null)
                return;
            ModernContractState c = contracts[selected];
            if (c.Accepted)
            {
                ShowToast("Accepted contracts stay on the board.");
                return;
            }
            if (string.IsNullOrEmpty(c.ContractId))
                return;
            ModernQuestStateStore.Instance.RemoveUnacceptedContractsById(new[] { c.ContractId });
            int keep = Mathf.Clamp(selected, 0, Mathf.Max(0, contracts.Count - 2));
            selected = keep;
            RebuildContractList(cachedListW, cachedBodyH);
            ShowToast("Posting removed.");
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
            ShowToast(msg);
        }

        void ShowToast(string msg)
        {
            if (ModernQuestToast.Instance != null)
                ModernQuestToast.Show(msg, 3f);
            else
                DaggerfallUI.AddHUDText(msg);
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        public override void Update()
        {
            base.Update();
            ApplyBoardLayout(false);
            RefreshActionButtons();
            RefreshFocus();
            EnsureControllerLegend();
            ApplyControllerLegendLayout();
            HandleDetailScroll();
            HandleGamepad();
        }

        void HandleDetailScroll()
        {
            float viewH = detailViewport != null ? detailViewport.Size.y : 100f;
            int maxScroll = Mathf.Max(0, detailContentHeight - Mathf.CeilToInt(viewH - 8f));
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
            int step = Mathf.Max(8, Mathf.RoundToInt(10f * pixelScale * 0.45f));
            int next = Mathf.Clamp(detailScrollY + dy * step, 0, maxScroll);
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
                            focusIndex = listCount + ActionAccept;
                        else if (acceptBtn != null && acceptBtn.Enabled)
                            focusIndex = listCount + ActionAccept;
                        else
                            focusIndex = listCount + ActionSecondary;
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
                else if (focusIndex == listCount + ActionSecondary)
                    DoSecondaryAction();
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxX))
            {
                ModernMenuStyle.ConsumeX();
                DoSecondaryAction();
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY))
            {
                if (focusIndex == listCount + ActionAccept || focusIndex < listCount)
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
                bool on = (focusIndex < listCount && i == focusIndex)
                    || (selected - scrollOffset == i);
                listButtons[i].Outline.Enabled = false;
                listButtons[i].BackgroundColor = on ? RowSelected : RowBg;
                listButtons[i].Label.TextColor = on ? TitleIvory : BodyIvory;
                if (i < listAccents.Count && listAccents[i] != null)
                    listAccents[i].BackgroundColor = on ? GoldAccent : Color.clear;
            }
            for (int i = 0; i < actionButtons.Count; i++)
            {
                bool on = focusIndex == listCount + i;
                actionButtons[i].Outline.Enabled = false;
                if (i == ActionAccept)
                    actionButtons[i].BackgroundColor = on ? new Color(0.24f, 0.20f, 0.10f, 1f) : AcceptFill;
                else
                    actionButtons[i].BackgroundColor = on ? RowSelected : TrashFill;
            }
        }

        void RefreshActionButtons()
        {
            ModernContractState c = selected >= 0 && selected < contracts.Count ? contracts[selected] : null;
            bool has = c != null;
            bool canTurnIn = has && DynamicQuestDirector.CanTurnInContract(c);
            bool tracked = has && QuestPinStore.Instance != null
                && QuestPinStore.Instance.IsModernObjectivePinned(c.Title);

            if (acceptBtn != null)
            {
                bool needsReturn = has && c.Accepted
                    && DynamicQuestDirector.IsContractObjectiveMet(c)
                    && !DynamicQuestDirector.IsPlayerAtContractOrigin(c);
                acceptBtn.Enabled = has && (!c.Accepted || canTurnIn || needsReturn);
                if (canTurnIn)
                    acceptBtn.Label.Text = "Turn In";
                else if (needsReturn)
                    acceptBtn.Label.Text = "Return";
                else if (has && c.Accepted)
                {
                    acceptBtn.Label.Text = "Turn In";
                    acceptBtn.Enabled = false;
                }
                else
                    acceptBtn.Label.Text = "Accept Contract";
                acceptBtn.BackgroundColor = AcceptFill;
                acceptBtn.Label.TextColor = GoldAccent;
                if (acceptAccent != null)
                    acceptAccent.BackgroundColor = GoldAccent;
            }
            if (trackBtn != null)
            {
                trackBtn.Enabled = has;
                if (has && c.Accepted)
                    trackBtn.Label.Text = tracked ? "Untrack" : "Track";
                else
                    trackBtn.Label.Text = "Trash Posting";
                trackBtn.BackgroundColor = TrashFill;
                trackBtn.Label.TextColor = TitleIvory;
            }
        }

        /// <summary>
        /// Selection no longer paints an overlapping "Accepted & tracking" banner.
        /// Transient error / turn-in copy still uses boardStatusLabel.
        /// </summary>
        void SyncBoardStatusForSelection()
        {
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
                ModernUiFonts.ApplyBody(controllerLegendLabel);
                controllerLegendBar.Components.Add(controllerLegendLabel);
                ParentPanel.Components.Add(controllerLegendBar);
                controllerLegendAdded = true;
            }
        }

        void ApplyControllerLegendLayout()
        {
            if (controllerLegendBar == null || controllerLegendLabel == null || ParentPanel == null)
                return;

            Rect parentR = ParentPanel.Rectangle;
            float parentW = ParentPanel.Size.x;
            if (parentW < 8f)
                parentW = parentR.width;
            float parentH = ParentPanel.Size.y;
            if (parentH < 8f)
                parentH = parentR.height;

            // v6: always paint full-width opaque 51 px legend bar (gamepad + touch prompts).
            float barH = Mathf.Max(44f, LegendBarHPx * (parentH / RefH));
            float barY = parentH - barH;
            if (NativePanel != null && NativePanel.Enabled)
            {
                Rect nativeR = NativePanel.Rectangle;
                float letterboxBelow = Mathf.Max(0f, parentR.yMax - nativeR.yMax);
                if (letterboxBelow >= 18f)
                {
                    barY = nativeR.yMax - parentR.yMin;
                    barH = Mathf.Max(barH, letterboxBelow);
                }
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

            float sx = Mathf.Max(1f, nativeScale.x);
            float accentH = Mathf.Clamp(barH * 0.08f, 1.5f, 2f);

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

            controllerLegendLabel.HorizontalAlignment = HorizontalAlignment.Center;
            controllerLegendLabel.VerticalAlignment = VerticalAlignment.Middle;
            controllerLegendLabel.Position = new Vector2(0f, accentH * 0.5f);
        }

        string GetContractBoardControllerPrompt()
        {
            ModernContractState c = selected >= 0 && selected < contracts.Count ? contracts[selected] : null;
            bool canTurnIn = c != null && DynamicQuestDirector.CanTurnInContract(c);
            bool accepted = c != null && c.Accepted;
            if (canTurnIn)
            {
                return ModernMenuStyle.GamepadPrompt(
                    "D-Pad Select | A/Y Turn In | X Untrack | B Close",
                    "Tap row / Turn In / Untrack   Close");
            }
            if (accepted)
            {
                return ModernMenuStyle.GamepadPrompt(
                    "D-Pad Select | A Accept | X Untrack | Y Turn In | B Close",
                    "Tap row / Untrack / Turn In   Close");
            }
            return ModernMenuStyle.GamepadPrompt(
                "D-Pad / Tap: Select   |   A: Accept / Track   |   R-Stick: Scroll   |   B: Close",
                "D-Pad / Tap: Select   |   A: Accept / Track   |   R-Stick: Scroll   |   B: Close");
        }
    }
}
