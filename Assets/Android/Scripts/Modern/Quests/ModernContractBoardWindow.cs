// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Location-scoped contract board — browse, accept, track, and turn in posted work.
    /// v7: warm-obsidian chrome, Cinzel + EB Garamond, wax-seal medallions, 56 px legend.
    /// </summary>
    public class ModernContractBoardWindow : DaggerfallPopupWindow
    {
        const float RefW = 2009f;
        const float RefH = 1517f;
        const float HeaderHRef = 96f;
        const float LegendYRef = 1461f;
        const float LegendHRef = 56f;
        const float ContentTopRef = 128f;
        const float ContentBotRef = 1429f;
        const float ListX0Ref = 36f;
        const float ListX1Ref = 801f;
        const float DetailX0Ref = 825f;
        const float DetailX1Ref = 1973f;
        const float CardX0Ref = 52f;
        const float CardX1Ref = 785f;
        const float CardHRef = 126f;
        const float CardGapRef = 16f;
        const float CardFirstYRef = 224f;
        const float DetailPadX0Ref = 873f;
        const float DetailPadX1Ref = 1925f;

        readonly string originTown;
        readonly string originRegion;
        readonly int originMapId;

        Panel headerBar;
        Panel headerHairline;
        TextLabel titleLabel;
        TextLabel townLabel;
        Button closeBtn;
        TextLabel closeLabel;
        Panel closeKey;
        TextLabel closeKeyLabel;

        Panel listPanel;
        TextLabel noticesLabel;
        TextLabel postedCountLabel;
        Panel listHairline;
        Panel listScrollTrack;
        Panel listScrollThumb;

        Panel detailPanel;
        Panel detailViewport;
        TextLabel detailTitleLabel;
        Panel statusPill;
        TextLabel statusPillLabel;
        TextLabel goldMetaLabel;
        Panel metaDot0;
        TextLabel townMetaLabel;
        Panel metaDot1;
        TextLabel venueMetaLabel;
        Panel detailHairline;
        Panel detailSeal;
        TextLabel detailSealGlyph;
        TextLabel threatWordLabel;
        TextLabel threatTierLabel;
        TextLabel hazardNoteLabel;
        readonly List<TextLabel> briefLines = new List<TextLabel>();
        Panel objectiveStrip;
        Panel objectiveAccent;
        TextLabel objectiveHeaderLabel;
        TextLabel detailObjectiveLabel;
        TextLabel factionHeaderLabel;
        TextLabel factionBodyLabel;
        Panel factionDot;
        TextLabel factionDeltaLabel;
        Panel footerDivider;
        TextLabel boardStatusLabel;

        Button travelBtn;
        TextLabel travelLabel;
        Panel travelKey;
        TextLabel travelKeyLabel;
        Button trackBtn;
        TextLabel trackLabel;
        Panel trackKey;
        TextLabel trackKeyLabel;

        Panel legendBar;

        readonly List<ListRow> listRows = new List<ListRow>();
        readonly List<Button> actionButtons = new List<Button>();
        readonly List<ModernContractState> contracts = new List<ModernContractState>();
        readonly GamepadMenuNavigator listNav = new GamepadMenuNavigator();
        int focusIndex;
        int selected = -1;
        int detailScrollY;
        int detailContentHeight;
        int scrollOffset;
        int visibleRows = 7;
        float cachedListW;
        float cachedBodyH;
        float lastParentW = -1f;
        float lastParentH = -1f;
        float uiScale = 1f;
        float originX;
        float originY;

        const int ActionAccept = 0;
        const int ActionSecondary = 1;

        class ListRow
        {
            public Button Card;
            public Panel Accent;
            public Panel Seal;
            public TextLabel SealGlyph;
            public TextLabel Title;
            public TextLabel Status;
            public Panel Dot;
            public TextLabel Gold;
            public int AbsIndex;
        }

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
            ParentPanel.BackgroundColor = ModernV7Chrome.Backdrop;
            if (NativePanel != null)
                NativePanel.Enabled = false;

            ModernV7Fonts.Ensure();

            ResolveScope(out string town, out string region, out int mapId);
            if (DynamicQuestDirector.Instance != null)
                DynamicQuestDirector.Instance.RefreshBoardContractsForTown(town, region, mapId);

            headerBar = new Panel { BackgroundColor = ModernV7Chrome.HeaderBar };
            ParentPanel.Components.Add(headerBar);

            titleLabel = MakeLabel(headerBar, ModernV7Fonts.CinzelMedium, 42f, ModernV7Chrome.TitleGold, "Contract Board");
            townLabel = MakeLabel(headerBar, ModernV7Fonts.GaramondRegular, 24f, ModernV7Chrome.TextMuted, string.Empty);

            closeBtn = DaggerfallUI.AddButton(new Rect(0, 0, 8, 8), headerBar);
            closeBtn.Outline.Enabled = false;
            closeBtn.Label.Text = string.Empty;
            closeBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                CloseWindow();
            };
            closeLabel = MakeLabel(closeBtn, ModernV7Fonts.GaramondSemiBold, 25f, ModernV7Chrome.TextPrimary, "Close");
            closeKey = new Panel();
            closeBtn.Components.Add(closeKey);
            closeKeyLabel = MakeLabel(closeKey, ModernV7Fonts.GaramondSemiBold, 19f, ModernV7Chrome.TextPrimary, "B");
            closeKeyLabel.HorizontalAlignment = HorizontalAlignment.None;
            closeKeyLabel.VerticalAlignment = VerticalAlignment.None;

            headerHairline = new Panel { BackgroundColor = ModernV7Chrome.HeaderHairline };
            ParentPanel.Components.Add(headerHairline);

            listPanel = new Panel { BackgroundColor = Color.clear };
            ParentPanel.Components.Add(listPanel);
            listPanel.OnMouseScrollUp += (s) => ScrollList(-1);
            listPanel.OnMouseScrollDown += (s) => ScrollList(1);

            noticesLabel = MakeLabel(listPanel, ModernV7Fonts.GaramondSemiBold, 20f, ModernV7Chrome.GoldSoft, "NOTICES");
            postedCountLabel = MakeLabel(listPanel, ModernV7Fonts.GaramondRegular, 22f, ModernV7Chrome.TextMuted, string.Empty);
            postedCountLabel.HorizontalAlignment = HorizontalAlignment.Right;
            listHairline = new Panel { BackgroundColor = ModernV7Chrome.Hairline };
            listPanel.Components.Add(listHairline);

            listScrollTrack = new Panel { BackgroundColor = ModernV7Chrome.Hairline };
            listPanel.Components.Add(listScrollTrack);
            listScrollThumb = new Panel { BackgroundColor = ModernV7Chrome.GoldSoft };
            listScrollTrack.Components.Add(listScrollThumb);

            detailPanel = new Panel { BackgroundColor = Color.clear };
            ParentPanel.Components.Add(detailPanel);

            detailViewport = new Panel { BackgroundColor = Color.clear };
            detailPanel.Components.Add(detailViewport);

            detailTitleLabel = MakeLabel(detailViewport, ModernV7Fonts.CinzelMedium, 44f, ModernV7Chrome.DetailTitleGold, string.Empty);
            detailTitleLabel.WrapText = true;
            detailTitleLabel.WrapWords = true;

            statusPill = new Panel();
            detailViewport.Components.Add(statusPill);
            statusPillLabel = MakeLabel(statusPill, ModernV7Fonts.GaramondSemiBold, 19f, ModernV7Chrome.PillText, "ACCEPTED");
            statusPillLabel.HorizontalAlignment = HorizontalAlignment.None;
            statusPillLabel.VerticalAlignment = VerticalAlignment.None;

            goldMetaLabel = MakeLabel(detailViewport, ModernV7Fonts.GaramondRegular, 27f, ModernV7Chrome.GoldReward, string.Empty);
            metaDot0 = MakeDot(detailViewport, 5);
            townMetaLabel = MakeLabel(detailViewport, ModernV7Fonts.GaramondRegular, 27f, ModernV7Chrome.TextMetaDetail, string.Empty);
            metaDot1 = MakeDot(detailViewport, 5);
            venueMetaLabel = MakeLabel(detailViewport, ModernV7Fonts.GaramondRegular, 27f, ModernV7Chrome.TextMetaDetail, string.Empty);

            detailHairline = new Panel { BackgroundColor = ModernV7Chrome.Hairline };
            detailViewport.Components.Add(detailHairline);

            detailSeal = new Panel();
            detailViewport.Components.Add(detailSeal);
            detailSealGlyph = MakeLabel(detailSeal, ModernV7Fonts.GaramondSemiBold, 22f, ModernV7Chrome.SealSilver, string.Empty);
            detailSealGlyph.HorizontalAlignment = HorizontalAlignment.None;
            detailSealGlyph.VerticalAlignment = VerticalAlignment.None;

            threatWordLabel = MakeLabel(detailViewport, ModernV7Fonts.GaramondSemiBold, 28f, ModernV7Chrome.ThreatLabel, string.Empty);
            threatTierLabel = MakeLabel(detailViewport, ModernV7Fonts.GaramondRegular, 23f, ModernV7Chrome.TextMuted, string.Empty);
            hazardNoteLabel = MakeLabel(detailViewport, ModernV7Fonts.GaramondItalic, 27f, ModernV7Chrome.HazardItalic, string.Empty);
            hazardNoteLabel.WrapText = true;
            hazardNoteLabel.WrapWords = true;

            objectiveStrip = new Panel();
            detailViewport.Components.Add(objectiveStrip);
            objectiveAccent = new Panel { BackgroundColor = ModernV7Chrome.GoldAccent };
            objectiveStrip.Components.Add(objectiveAccent);
            objectiveHeaderLabel = MakeLabel(objectiveStrip, ModernV7Fonts.GaramondSemiBold, 20f, ModernV7Chrome.GoldSoft, "OBJECTIVE");
            detailObjectiveLabel = MakeLabel(objectiveStrip, ModernV7Fonts.GaramondMedium, 32f, ModernV7Chrome.TextPrimary, string.Empty);
            detailObjectiveLabel.WrapText = true;
            detailObjectiveLabel.WrapWords = true;

            factionHeaderLabel = MakeLabel(detailViewport, ModernV7Fonts.GaramondSemiBold, 20f, ModernV7Chrome.GoldSoft, "FACTION IMPACT");
            factionBodyLabel = MakeLabel(detailViewport, ModernV7Fonts.GaramondRegular, 28f, ModernV7Chrome.FactionBody, string.Empty);
            factionBodyLabel.WrapText = true;
            factionBodyLabel.WrapWords = true;
            factionDot = MakeDot(detailViewport, 5);
            factionDeltaLabel = MakeLabel(detailViewport, ModernV7Fonts.GaramondRegular, 28f, ModernV7Chrome.Better, string.Empty);
            factionDeltaLabel.WrapText = true;
            factionDeltaLabel.WrapWords = true;

            footerDivider = new Panel { BackgroundColor = ModernV7Chrome.Hairline };
            detailPanel.Components.Add(footerDivider);

            travelBtn = MakeActionButton(detailPanel, false, out travelLabel, out travelKey, out travelKeyLabel);
            travelBtn.OnMouseClick += (s, p) => DoPrimaryAction();
            actionButtons.Add(travelBtn);

            trackBtn = MakeActionButton(detailPanel, true, out trackLabel, out trackKey, out trackKeyLabel);
            trackBtn.OnMouseClick += (s, p) => DoSecondaryAction();
            actionButtons.Add(trackBtn);

            boardStatusLabel = MakeLabel(detailPanel, ModernV7Fonts.GaramondRegular, 22f, ModernV7Chrome.GoldAccent, string.Empty);
            boardStatusLabel.WrapText = true;
            boardStatusLabel.WrapWords = true;

            // Clip TextLabels only. Panel.Draw() uses RectRestrictedRenderArea (unset by ClipTo)
            // and would zero-out BackgroundTexture for seals/pills/objective strips while labels
            // still paint via TextLabel's CustomParent scissor path.
            ClipTo(detailTitleLabel, detailViewport);
            ClipTo(goldMetaLabel, detailViewport);
            ClipTo(townMetaLabel, detailViewport);
            ClipTo(venueMetaLabel, detailViewport);
            ClipTo(threatWordLabel, detailViewport);
            ClipTo(threatTierLabel, detailViewport);
            ClipTo(hazardNoteLabel, detailViewport);
            ClipTo(factionHeaderLabel, detailViewport);
            ClipTo(factionBodyLabel, detailViewport);
            ClipTo(factionDeltaLabel, detailViewport);
            if (statusPillLabel != null) ClipTo(statusPillLabel, detailViewport);
            if (detailSealGlyph != null) ClipTo(detailSealGlyph, detailViewport);
            if (objectiveHeaderLabel != null) ClipTo(objectiveHeaderLabel, detailViewport);
            if (detailObjectiveLabel != null) ClipTo(detailObjectiveLabel, detailViewport);

            ApplyBoardLayout(true);
            // ApplyBoardLayout already EnsureLegend + LayoutLegend. Do not rebuild
            // the legend here without LayoutLegend — that parks it at (0,0) and
            // covers the Cinzel title in the header.
        }

        TextLabel MakeLabel(Panel parent, DaggerfallFont font, float refPx, Color color, string text)
        {
            TextLabel label = DaggerfallUI.AddTextLabel(font, Vector2.zero, text ?? string.Empty, parent);
            label.ShadowColor = Color.clear;
            label.TextColor = color;
            ModernV7Fonts.Apply(label, font, refPx, 1f);
            return label;
        }

        Panel MakeDot(Panel parent, int diameter)
        {
            var dot = new Panel();
            parent.Components.Add(dot);
            int d = Mathf.Max(3, diameter);
            dot.Size = new Vector2(d, d);
            dot.BackgroundTexture = ModernV7Chrome.DotTexture(d, ModernV7Chrome.DotSeparator);
            dot.BackgroundColor = Color.clear;
            return dot;
        }

        Button MakeActionButton(Panel parent, bool primary, out TextLabel label, out Panel key, out TextLabel keyLabel)
        {
            Button button = DaggerfallUI.AddButton(new Rect(0, 0, 8, 8), parent);
            button.Outline.Enabled = false;
            button.Label.Text = string.Empty;
            Color text = primary ? ModernV7Chrome.ButtonPrimaryText : ModernV7Chrome.ButtonSecondaryText;
            label = MakeLabel(button, ModernV7Fonts.GaramondSemiBold, 27f, text, string.Empty);
            key = new Panel();
            button.Components.Add(key);
            keyLabel = MakeLabel(key, ModernV7Fonts.GaramondSemiBold, 19f, text, primary ? "X" : "A");
            keyLabel.HorizontalAlignment = HorizontalAlignment.None;
            keyLabel.VerticalAlignment = VerticalAlignment.None;
            return button;
        }

        static void ClipTo(BaseScreenComponent component, Panel viewport)
        {
            if (component == null || viewport == null)
                return;
            component.RestrictedRenderAreaCoordinateType = BaseScreenComponent.RestrictedRenderArea_CoordinateType.CustomParent;
            component.RestrictedRenderAreaCustomParent = viewport;
        }

        float S(float refPx) { return refPx * uiScale; }
        float X(float refX) { return originX + refX * uiScale; }
        float Y(float refY) { return originY + refY * uiScale; }

        void ApplyBoardLayout(bool force)
        {
            if (ParentPanel == null || headerBar == null)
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
            uiScale = ModernV7Chrome.UniformScale(parentW, parentH);
            originX = (parentW - RefW * uiScale) * 0.5f;
            originY = (parentH - RefH * uiScale) * 0.5f;
            ClearTrackedGlyphs();

            ParentPanel.BackgroundColor = ModernV7Chrome.Backdrop;

            float headerH = S(HeaderHRef);
            headerBar.Position = new Vector2(0f, originY);
            headerBar.Size = new Vector2(parentW, headerH);
            headerBar.BackgroundColor = ModernV7Chrome.HeaderBar;

            // Parent-relative X (headerBar spans full width from 0). Avoid PlaceTracked —
            // per-glyph Cinzel labels were unreliable in Unity captures.
            ApplyFont(titleLabel, ModernV7Fonts.CinzelMedium, 42f, ModernV7Chrome.TitleGold);
            titleLabel.Enabled = true;
            titleLabel.Text = "Contract Board";
            titleLabel.WrapText = false;
            PlaceLm(titleLabel, S(48f), S(HeaderHRef * 0.5f - 17f));

            ResolveScope(out string town, out string region, out int mapId);
            _ = region;
            _ = mapId;
            string subtitle = (string.IsNullOrEmpty(town) ? "Local" : town) + "  ·  Local Notices";
            ApplyFont(townLabel, ModernV7Fonts.GaramondRegular, 24f, ModernV7Chrome.TextMuted);
            townLabel.Text = subtitle;
            PlaceLm(townLabel, X(49f), S(HeaderHRef * 0.5f + 25f));

            LayoutCloseButton();

            headerHairline.Position = new Vector2(0f, originY + headerH - ModernV7Chrome.HairlinePx(uiScale));
            headerHairline.Size = new Vector2(parentW, ModernV7Chrome.HairlinePx(uiScale));
            headerHairline.BackgroundColor = ModernV7Chrome.HeaderHairline;

            float contentTop = Y(ContentTopRef);
            float contentH = S(ContentBotRef - ContentTopRef);
            float listX = X(ListX0Ref);
            float listW = S(ListX1Ref - ListX0Ref);
            listPanel.Position = new Vector2(listX, contentTop);
            listPanel.Size = new Vector2(listW, contentH);
            ModernV7Chrome.ApplyRounded(listPanel, Mathf.Max(1, Mathf.RoundToInt(S(8f))),
                ModernV7Chrome.PanelSurface, ModernV7Chrome.PanelSurface, 0);

            ApplyFont(noticesLabel, ModernV7Fonts.GaramondSemiBold, 20f, ModernV7Chrome.GoldSoft);
            noticesLabel.Text = "NOTICES";
            PlaceTracked(listPanel, noticesLabel, ModernV7Fonts.GaramondSemiBold, "NOTICES", 20f, 3f,
                S(64f - ListX0Ref), S(168f - ContentTopRef), ModernV7Chrome.GoldSoft);

            ApplyFont(postedCountLabel, ModernV7Fonts.GaramondRegular, 22f, ModernV7Chrome.TextMuted);
            postedCountLabel.HorizontalAlignment = HorizontalAlignment.Right;
            postedCountLabel.Size = new Vector2(S(200f), postedCountLabel.TextHeight);
            PlaceRm(postedCountLabel, S(773f - ListX0Ref), S(168f - ContentTopRef));

            listHairline.Position = new Vector2(S(64f - ListX0Ref), S(200f - ContentTopRef));
            listHairline.Size = new Vector2(S(773f - 64f), ModernV7Chrome.HairlinePx(uiScale));

            float scrollW = Mathf.Max(4f, S(6f));
            listScrollTrack.Position = new Vector2(listW - scrollW - S(8f), S(12f));
            listScrollTrack.Size = new Vector2(scrollW, Mathf.Max(8f, contentH - S(24f)));

            float detailX = X(DetailX0Ref);
            float detailW = S(DetailX1Ref - DetailX0Ref);
            detailPanel.Position = new Vector2(detailX, contentTop);
            detailPanel.Size = new Vector2(detailW, contentH);
            ModernV7Chrome.ApplyRounded(detailPanel, Mathf.Max(1, Mathf.RoundToInt(S(8f))),
                ModernV7Chrome.PanelSurface, ModernV7Chrome.PanelSurface, 0);

            float footerTop = S(1317f - ContentTopRef);
            detailViewport.Position = Vector2.zero;
            detailViewport.Size = new Vector2(detailW, Mathf.Max(24f, footerTop - S(8f)));

            footerDivider.Position = new Vector2(S(826f - DetailX0Ref), footerTop);
            footerDivider.Size = new Vector2(S(1972f - 826f), ModernV7Chrome.HairlinePx(uiScale));

            LayoutActionButtons();

            boardStatusLabel.Position = new Vector2(S(DetailPadX0Ref - DetailX0Ref), footerTop - S(28f));
            boardStatusLabel.MaxWidth = Mathf.Max(40, (int)S(DetailPadX1Ref - DetailPadX0Ref));
            ApplyFont(boardStatusLabel, ModernV7Fonts.GaramondRegular, 22f, ModernV7Chrome.GoldAccent);

            cachedListW = listW;
            cachedBodyH = contentH;
            float pitch = S(CardHRef + CardGapRef);
            float listAvail = contentH - S(CardFirstYRef - ContentTopRef) - S(12f);
            visibleRows = Mathf.Max(1, (int)(listAvail / Mathf.Max(8f, pitch)));

            RebuildContractList(listW, contentH);
            EnsureLegend();
            LayoutLegend(parentW, parentH);
        }

        void LayoutCloseButton()
        {
            ApplyFont(closeLabel, ModernV7Fonts.GaramondSemiBold, 25f, ModernV7Chrome.TextPrimary);
            closeLabel.Text = "Close";
            closeLabel.RefreshLayout();
            float keyH = S(30f);
            float keyW = Mathf.Max(S(31f), ModernV7Chrome.MeasureText(ModernV7Fonts.GaramondSemiBold, "B", 19f, uiScale) + S(16f));
            float closeW = S(22f) + closeLabel.TextWidth + S(14f) + keyW + S(18f);
            float closeH = S(54f);
            float closeRight = X(1961f);
            closeBtn.Position = new Vector2(closeRight - closeW, (S(HeaderHRef) - closeH) * 0.5f);
            closeBtn.Size = new Vector2(closeW, closeH);
            ModernV7Chrome.ApplyRounded(closeBtn, Mathf.Max(1, Mathf.RoundToInt(S(6f))),
                ModernV7Chrome.CloseFill, ModernV7Chrome.CloseBorder, 1);

            PlaceLm(closeLabel, S(22f), closeH * 0.5f);
            closeKey.Size = new Vector2(keyW, keyH);
            closeKey.Position = new Vector2(closeW - keyW - S(18f), (closeH - keyH) * 0.5f);
            closeKey.BackgroundTexture = ModernV7Chrome.KeycapTexture(
                Mathf.RoundToInt(keyW), Mathf.RoundToInt(keyH), Mathf.Max(1, Mathf.RoundToInt(S(5f))));
            closeKey.BackgroundColor = Color.clear;
            ApplyFont(closeKeyLabel, ModernV7Fonts.GaramondSemiBold, 19f, ModernV7Chrome.TextPrimary);
            closeKeyLabel.Text = "B";
            ModernV7Chrome.CenterLabelInBox(closeKeyLabel, keyW, keyH);
        }

        void LayoutActionButtons()
        {
            float btnH = S(64f);
            float travelX = S(1245f - DetailX0Ref);
            float travelW = S(1575f - 1245f);
            float trackX = S(1595f - DetailX0Ref);
            float trackW = S(1925f - 1595f);
            float btnY = S(1341f - ContentTopRef);

            travelBtn.Position = new Vector2(travelX, btnY);
            travelBtn.Size = new Vector2(travelW, btnH);
            trackBtn.Position = new Vector2(trackX, btnY);
            trackBtn.Size = new Vector2(trackW, btnH);
            StyleActionButton(travelBtn, travelLabel, travelKey, travelKeyLabel, false);
            StyleActionButton(trackBtn, trackLabel, trackKey, trackKeyLabel, true);
        }

        void StyleActionButton(Button button, TextLabel label, Panel key, TextLabel keyLabel, bool primary)
        {
            Color fill = primary ? ModernV7Chrome.ButtonPrimaryFill : ModernV7Chrome.ButtonSecondaryFill;
            Color border = primary ? ModernV7Chrome.ButtonPrimaryBorder : ModernV7Chrome.ButtonSecondaryBorder;
            Color text = primary ? ModernV7Chrome.ButtonPrimaryText : ModernV7Chrome.ButtonSecondaryText;
            Color keyBorder = primary ? ModernV7Chrome.ButtonPrimaryKeyBorder : ModernV7Chrome.ButtonSecondaryKeyBorder;
            ModernV7Chrome.ApplyRounded(button, Mathf.Max(1, Mathf.RoundToInt(S(6f))), fill, border, 1);

            ApplyFont(label, ModernV7Fonts.GaramondSemiBold, 27f, text);
            label.RefreshLayout();
            float keyH = S(30f);
            string keyText = keyLabel.Text;
            float keyW = Mathf.Max(S(31f), ModernV7Chrome.MeasureText(ModernV7Fonts.GaramondSemiBold, keyText, 19f, uiScale) + S(16f));
            float pairW = label.TextWidth + S(16f) + keyW;
            float x0 = (button.Size.x - pairW) * 0.5f;
            PlaceLm(label, x0, button.Size.y * 0.5f);
            key.Size = new Vector2(keyW, keyH);
            key.Position = new Vector2(x0 + label.TextWidth + S(16f), (button.Size.y - keyH) * 0.5f);
            key.BackgroundTexture = ModernV7Chrome.KeycapTexture(
                Mathf.Max(8, Mathf.RoundToInt(keyW)), Mathf.Max(8, Mathf.RoundToInt(keyH)),
                Mathf.Max(1, Mathf.RoundToInt(S(5f))), Color.clear, keyBorder);
            key.BackgroundColor = Color.clear;
            ApplyFont(keyLabel, ModernV7Fonts.GaramondSemiBold, 19f, text);
            ModernV7Chrome.CenterLabelInBox(keyLabel, keyW, keyH);
        }

        void ApplyFont(TextLabel label, DaggerfallFont font, float refPx, Color color)
        {
            if (label == null)
                return;
            ModernV7Fonts.Apply(label, font, refPx, uiScale);
            label.TextColor = color;
        }

        void PlaceLm(TextLabel label, float x, float centerY)
        {
            if (label == null)
                return;
            label.HorizontalAlignment = HorizontalAlignment.None;
            label.VerticalAlignment = VerticalAlignment.None;
            label.RefreshLayout();
            float th = Mathf.Max(1f, label.TextHeight);
            label.Position = new Vector2(x, centerY - th * 0.5f + ModernV7Chrome.OpticalCenterNudgeY(th));
        }

        void PlaceRm(TextLabel label, float right, float centerY)
        {
            if (label == null)
                return;
            label.HorizontalAlignment = HorizontalAlignment.None;
            label.VerticalAlignment = VerticalAlignment.None;
            label.RefreshLayout();
            float th = Mathf.Max(1f, label.TextHeight);
            label.Position = new Vector2(right - label.TextWidth, centerY - th * 0.5f + ModernV7Chrome.OpticalCenterNudgeY(th));
        }

        float PlaceTracked(Panel parent, TextLabel host, DaggerfallFont font, string text, float refPx,
            float tracking, float x, float centerY, Color color)
        {
            if (host != null)
                host.Enabled = false;
            if (parent == null || string.IsNullOrEmpty(text))
                return 0f;

            // Host stores the string; glyphs are drawn as individual labels for tracking.
            if (host != null)
                host.Text = text;

            float cursor = x;
            float trackPx = tracking * uiScale;
            for (int i = 0; i < text.Length; i++)
            {
                string ch = text[i].ToString();
                TextLabel glyph = DaggerfallUI.AddTextLabel(font, Vector2.zero, ch, parent);
                glyph.ShadowColor = Color.clear;
                glyph.TextColor = color;
                ModernV7Fonts.Apply(glyph, font, refPx, uiScale);
                glyph.RefreshLayout();
                glyph.Position = new Vector2(cursor, centerY - glyph.TextHeight * 0.5f);
                cursor += glyph.TextWidth + (i < text.Length - 1 ? trackPx : 0f);
                trackedGlyphs.Add(glyph);
            }
            return cursor - x;
        }

        readonly List<TextLabel> trackedGlyphs = new List<TextLabel>();

        void ClearTrackedGlyphs()
        {
            for (int i = 0; i < trackedGlyphs.Count; i++)
            {
                TextLabel g = trackedGlyphs[i];
                if (g != null && g.Parent is Panel p)
                    p.Components.Remove(g);
            }
            trackedGlyphs.Clear();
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
            float pitch = S(CardHRef + CardGapRef);
            float listAvail = bodyH - S(CardFirstYRef - ContentTopRef) - S(12f);
            visibleRows = Mathf.Max(1, (int)(listAvail / Mathf.Max(8f, pitch)));

            ClearListRows();
            contracts.Clear();

            ResolveScope(out string town, out string region, out int mapId);
            _ = region;
            if (townLabel != null)
            {
                string subtitle = (string.IsNullOrEmpty(town) ? "Local" : town) + "  ·  Local Notices";
                townLabel.Text = subtitle;
            }
            if (ModernQuestStateStore.Instance != null)
                contracts.AddRange(ModernQuestStateStore.Instance.GetPostedContractsForTown(mapId));

            if (postedCountLabel != null)
            {
                postedCountLabel.Text = contracts.Count == 1 ? "1 posted" : contracts.Count + " posted";
                PlaceRm(postedCountLabel, S(773f - ListX0Ref), S(168f - ContentTopRef));
            }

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
            for (int i = 0; i < listRows.Count; i++)
            {
                if (listRows[i] != null && listRows[i].Card != null)
                    listPanel.Components.Remove(listRows[i].Card);
            }
            listRows.Clear();
        }

        void RebuildVisibleRows()
        {
            ClearListRows();

            float cardX = S(CardX0Ref - ListX0Ref);
            float cardW = S(CardX1Ref - CardX0Ref);
            float cardH = S(CardHRef);
            float firstY = S(CardFirstYRef - ContentTopRef);
            float pitch = S(CardHRef + CardGapRef);
            int end = Mathf.Min(contracts.Count, scrollOffset + visibleRows);

            for (int i = scrollOffset; i < end; i++)
            {
                ModernContractState c = contracts[i];
                int vis = i - scrollOffset;
                int absIdx = i;
                float y = firstY + vis * pitch;

                var row = new ListRow { AbsIndex = absIdx };
                Button b = DaggerfallUI.AddButton(new Vector2(cardX, y), new Vector2(cardW, cardH), listPanel);
                b.Label.Text = string.Empty;
                b.Outline.Enabled = false;
                b.OnMouseClick += (s, p) =>
                {
                    SelectContract(absIdx);
                    focusIndex = absIdx - scrollOffset;
                    RefreshFocus();
                };
                b.OnMouseScrollUp += (s) => ScrollList(-1);
                b.OnMouseScrollDown += (s) => ScrollList(1);
                row.Card = b;

                row.Accent = new Panel
                {
                    Position = new Vector2(0f, S(10f)),
                    Size = new Vector2(Mathf.Max(2f, S(3f)), cardH - S(20f)),
                    BackgroundColor = Color.clear
                };
                b.Components.Add(row.Accent);

                int sealD = Mathf.Max(16, Mathf.RoundToInt(S(48f)));
                int sealTex = sealD + 8;
                row.Seal = new Panel();
                b.Components.Add(row.Seal);
                row.Seal.Size = new Vector2(sealTex, sealTex);
                float sealCx = S(100f - CardX0Ref);
                row.Seal.Position = new Vector2(sealCx - sealTex * 0.5f, cardH * 0.5f - sealTex * 0.5f);
                Color tier = ModernV7Chrome.SealColorForContract(c);
                row.Seal.BackgroundTexture = ModernV7Chrome.WaxSeal(sealD, tier);
                row.Seal.BackgroundColor = Color.clear;
                string glyph = ModernV7Chrome.SealGlyph(c);
                float glyphPx = glyph.Length > 3 ? 20f : 22f;
                row.SealGlyph = MakeLabel(row.Seal, ModernV7Fonts.GaramondSemiBold, glyphPx, tier, glyph);
                ApplyFont(row.SealGlyph, ModernV7Fonts.GaramondSemiBold, glyphPx, tier);
                ModernV7Chrome.CenterLabelInBox(row.SealGlyph, sealTex, sealTex);

                bool on = absIdx == selected;
                string title = DisplayTitle(c.Title);
                float titleMax = cardW - S(146f - CardX0Ref) - S(16f);
                float titlePx = 33f;
                ApplyFont(row.Title = MakeLabel(b, ModernV7Fonts.GaramondMedium, titlePx,
                    on ? ModernV7Chrome.TextPrimary : ModernV7Chrome.TextCardUnselected, title),
                    ModernV7Fonts.GaramondMedium, titlePx,
                    on ? ModernV7Chrome.TextPrimary : ModernV7Chrome.TextCardUnselected);
                row.Title.Text = title;
                row.Title.WrapText = false;
                row.Title.MaxWidth = -1;
                row.Title.RefreshLayout();
                while (titlePx > 28f && row.Title.TextWidth > titleMax + 1f)
                {
                    titlePx -= 1f;
                    ApplyFont(row.Title, ModernV7Fonts.GaramondMedium, titlePx,
                        on ? ModernV7Chrome.TextPrimary : ModernV7Chrome.TextCardUnselected);
                    row.Title.RefreshLayout();
                }
                if (row.Title.TextWidth > titleMax + 1f)
                {
                    row.Title.WrapText = true;
                    row.Title.WrapWords = true;
                    row.Title.MaxWidth = Mathf.Max(40, (int)titleMax);
                    row.Title.RefreshLayout();
                }
                PlaceLm(row.Title, S(146f - CardX0Ref), S(44f));

                string status = c.Accepted ? "Accepted" : "Available";
                Color statusColor = c.Accepted ? ModernV7Chrome.TextAccepted : ModernV7Chrome.TextMeta;
                row.Status = MakeLabel(b, ModernV7Fonts.GaramondRegular, 25f, statusColor, status);
                ApplyFont(row.Status, ModernV7Fonts.GaramondRegular, 25f, statusColor);
                row.Status.Text = status;
                PlaceLm(row.Status, S(146f - CardX0Ref), S(88f));

                int dotD = Mathf.Max(3, Mathf.RoundToInt(S(5f)));
                row.Dot = MakeDot(b, dotD);
                float statusRight = row.Status.Position.x + row.Status.TextWidth;
                row.Dot.Position = new Vector2(statusRight + S(12f), S(88f) - dotD * 0.5f);

                string gold = FormatGold(c.GoldReward);
                row.Gold = MakeLabel(b, ModernV7Fonts.GaramondRegular, 25f, ModernV7Chrome.TextMeta, gold);
                ApplyFont(row.Gold, ModernV7Fonts.GaramondRegular, 25f, ModernV7Chrome.TextMeta);
                row.Gold.Text = gold;
                PlaceLm(row.Gold, row.Dot.Position.x + dotD + S(12f), S(88f));

                listRows.Add(row);
            }

            if (listScrollTrack != null)
            {
                listPanel.Components.Remove(listScrollTrack);
                listPanel.Components.Add(listScrollTrack);
            }
        }

        static string FormatGold(int gold)
        {
            return gold.ToString("N0", CultureInfo.InvariantCulture) + " gp";
        }

        static string DisplayTitle(string title)
        {
            string t = SanitizeContractText(title) ?? string.Empty;
            t = t.Replace('\n', ' ').Replace('\r', ' ').Trim();
            t = StripPrefix(t, "ACTIVE — ");
            t = StripPrefix(t, "ACTIVE - ");
            t = StripPrefix(t, "Active — ");
            t = StripPrefix(t, "Active - ");
            t = StripSuffix(t, " — ACTIVE");
            t = StripSuffix(t, " - ACTIVE");
            t = StripSuffix(t, " — Active");
            t = StripSuffix(t, " - Active");
            return t;
        }

        static string StripPrefix(string text, string prefix)
        {
            if (!string.IsNullOrEmpty(text) && text.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
                return text.Substring(prefix.Length).TrimStart();
            return text;
        }

        static string StripSuffix(string text, string suffix)
        {
            if (!string.IsNullOrEmpty(text) && text.EndsWith(suffix, System.StringComparison.OrdinalIgnoreCase))
                return text.Substring(0, text.Length - suffix.Length).TrimEnd();
            return text;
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

        /// <summary>
        /// CI helper: select a seeded contract by id so FACTION IMPACT wrap / objective layout
        /// are exercised on the intended posting (e.g. Contested Heirloom).
        /// </summary>
        public void SelectContractForVerification(string contractId)
        {
            if (string.IsNullOrEmpty(contractId) || contracts == null)
                return;
            for (int i = 0; i < contracts.Count; i++)
            {
                if (contracts[i] != null
                    && string.Equals(contracts[i].ContractId, contractId, System.StringComparison.Ordinal))
                {
                    SelectContract(i);
                    RefreshFocus();
                    return;
                }
            }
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
            SetDetailChromeVisible(false);
            if (detailObjectiveLabel != null)
                detailObjectiveLabel.Text = string.Empty;
            ClearBriefLines();
            AddBriefLine("Check back in a few days or try another town.");
            LayoutDetailLabels();
            RefreshActionButtons();
        }

        void SetDetailChromeVisible(bool on)
        {
            if (statusPill != null) statusPill.Enabled = on;
            if (goldMetaLabel != null) goldMetaLabel.Enabled = on;
            if (metaDot0 != null) metaDot0.Enabled = on;
            if (townMetaLabel != null) townMetaLabel.Enabled = on;
            if (metaDot1 != null) metaDot1.Enabled = on;
            if (venueMetaLabel != null) venueMetaLabel.Enabled = on;
            if (detailHairline != null) detailHairline.Enabled = on;
            if (detailSeal != null) detailSeal.Enabled = on;
            if (threatWordLabel != null) threatWordLabel.Enabled = on;
            if (threatTierLabel != null) threatTierLabel.Enabled = on;
            if (hazardNoteLabel != null) hazardNoteLabel.Enabled = on;
            if (objectiveStrip != null) objectiveStrip.Enabled = on;
            if (factionHeaderLabel != null) factionHeaderLabel.Enabled = on;
            if (factionBodyLabel != null) factionBodyLabel.Enabled = on;
            if (factionDot != null) factionDot.Enabled = on;
            if (factionDeltaLabel != null) factionDeltaLabel.Enabled = on;
        }

        void RenderContractDetail(ModernContractState c)
        {
            if (c == null)
            {
                RenderEmptyDetail();
                return;
            }

            SetDetailChromeVisible(true);

            if (detailTitleLabel != null)
                detailTitleLabel.Text = DisplayTitle(c.Title);

            if (statusPillLabel != null)
                statusPillLabel.Text = c.Accepted ? "ACCEPTED" : "AVAILABLE";
            if (statusPill != null)
                statusPill.Enabled = true;

            if (goldMetaLabel != null)
                goldMetaLabel.Text = FormatGold(c.GoldReward);

            ResolveScope(out string town, out string region, out int mapId);
            _ = region;
            _ = mapId;
            if (townMetaLabel != null)
                townMetaLabel.Text = string.IsNullOrEmpty(c.OriginTown) ? (town ?? string.Empty) : c.OriginTown;

            if (venueMetaLabel != null)
                venueMetaLabel.Text = FormatVenueShort(c);

            Color tier = ModernV7Chrome.SealColorForContract(c);
            string glyph = ModernV7Chrome.SealGlyph(c);
            int sealD = Mathf.Max(16, Mathf.RoundToInt(S(52f)));
            if (detailSeal != null)
            {
                int sealTex = sealD + 8;
                detailSeal.Size = new Vector2(sealTex, sealTex);
                detailSeal.BackgroundTexture = ModernV7Chrome.WaxSeal(sealD, tier);
                detailSeal.BackgroundColor = Color.clear;
            }
            if (detailSealGlyph != null)
            {
                float glyphPx = glyph.Length > 3 ? 20f : 22f;
                ApplyFont(detailSealGlyph, ModernV7Fonts.GaramondSemiBold, glyphPx, tier);
                detailSealGlyph.Text = glyph;
                detailSealGlyph.Size = detailSeal != null ? detailSeal.Size : new Vector2(sealD, sealD);
            }
            if (threatWordLabel != null)
                threatWordLabel.Text = ModernV7Chrome.ThreatWord(c);
            if (threatTierLabel != null)
                threatTierLabel.Text = ModernV7Chrome.ThreatTierCaption(c);

            if (hazardNoteLabel != null)
            {
                string hazard = DynamicQuestDirector.GetContractHazardNote(c) ?? string.Empty;
                hazard = hazard.Replace('\n', ' ').Replace('\r', ' ').Trim();
                hazard = hazard.Replace(" -- ", " — ");
                hazardNoteLabel.Text = hazard;
            }

            string body = string.Empty;
            if (!string.IsNullOrEmpty(c.Body))
                body = SanitizeContractText(c.Body).Replace('\n', ' ').Replace('\r', ' ').Trim();
            ClearBriefLines();
            WrapBrief(body);

            if (detailObjectiveLabel != null)
            {
                string objective = DynamicQuestDirector.FormatContractObjectiveLine(c) ?? string.Empty;
                objective = SanitizeContractText(objective).Replace('\n', ' ').Replace('\r', ' ').Trim();
                if (objective.StartsWith("Objective:", System.StringComparison.OrdinalIgnoreCase))
                    objective = objective.Substring("Objective:".Length).TrimStart();
                detailObjectiveLabel.Text = objective;
            }

            ParseFaction(c);
            LayoutDetailLabels();
        }

        static string FormatVenueShort(ModernContractState c)
        {
            if (c == null)
                return string.Empty;
            if (c.VenueKind == ContractVenueKind.TownHideout)
            {
                string building = !string.IsNullOrEmpty(c.TargetBuildingName)
                    ? c.TargetBuildingName
                    : (!string.IsNullOrEmpty(c.TargetLocationName) ? c.TargetLocationName : "Residence");
                return building + " (In Town)";
            }
            if (c.VenueKind == ContractVenueKind.WildernessCamp)
            {
                string site = !string.IsNullOrEmpty(c.CampLabel) ? c.CampLabel
                    : (!string.IsNullOrEmpty(c.TargetLocationName) ? c.TargetLocationName : "Open Camp");
                return site + " (Open Camp)";
            }
            string dungeon = !string.IsNullOrEmpty(c.TargetLocationName) ? c.TargetLocationName : "a nearby dungeon";
            return dungeon + " (Dungeon)";
        }

        void ParseFaction(ModernContractState c)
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
            stakes = stakes.Replace(" | ", " · ");

            string body = stakes;
            string delta = string.Empty;
            int plus = stakes.LastIndexOf('+');
            if (plus > 0)
            {
                int start = plus;
                while (start > 0 && stakes[start - 1] != ' ' && stakes[start - 1] != '·')
                    start--;
                // Keep "Commonfolk +1" together on the delta label when it is the trailing clause.
                int clause = stakes.LastIndexOf(" · ", System.StringComparison.Ordinal);
                if (clause >= 0 && clause < plus)
                {
                    body = stakes.Substring(0, clause).Trim();
                    delta = stakes.Substring(clause + 3).Trim();
                }
            }

            if (factionBodyLabel != null)
                factionBodyLabel.Text = body;
            if (factionDeltaLabel != null)
            {
                factionDeltaLabel.Text = delta;
                factionDeltaLabel.Enabled = !string.IsNullOrEmpty(delta);
            }
            if (factionDot != null)
                factionDot.Enabled = !string.IsNullOrEmpty(delta);
        }

        void ClearBriefLines()
        {
            for (int i = 0; i < briefLines.Count; i++)
            {
                if (briefLines[i] != null)
                    detailViewport.Components.Remove(briefLines[i]);
            }
            briefLines.Clear();
        }

        void AddBriefLine(string text)
        {
            TextLabel line = MakeLabel(detailViewport, ModernV7Fonts.GaramondRegular, 31f, ModernV7Chrome.TextBody, text ?? string.Empty);
            ApplyFont(line, ModernV7Fonts.GaramondRegular, 31f, ModernV7Chrome.TextBody);
            line.Text = text ?? string.Empty;
            ClipTo(line, detailViewport);
            briefLines.Add(line);
        }

        void WrapBrief(string text)
        {
            if (string.IsNullOrEmpty(text))
                return;
            float wrapW = S(1052f);
            string[] words = text.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            var line = new StringBuilder();
            for (int i = 0; i < words.Length; i++)
            {
                string trial = line.Length == 0 ? words[i] : line + " " + words[i];
                float w = ModernV7Chrome.MeasureText(ModernV7Fonts.GaramondRegular, trial, 31f, uiScale);
                if (w > wrapW && line.Length > 0)
                {
                    AddBriefLine(line.ToString());
                    line.Length = 0;
                    line.Append(words[i]);
                }
                else
                {
                    line.Length = 0;
                    line.Append(trial);
                }
            }
            if (line.Length > 0)
                AddBriefLine(line.ToString());
        }

        void LayoutDetailLabels()
        {
            if (detailViewport == null)
                return;

            float padX = S(DetailPadX0Ref - DetailX0Ref);
            float contentRight = S(DetailPadX1Ref - DetailX0Ref);
            float wrapW = S(DetailPadX1Ref - DetailPadX0Ref);
            int hair = ModernV7Chrome.HairlinePx(uiScale);
            float scroll = detailScrollY;

            ApplyFont(detailTitleLabel, ModernV7Fonts.CinzelMedium, 44f, ModernV7Chrome.DetailTitleGold);
            detailTitleLabel.WrapText = true;
            detailTitleLabel.WrapWords = true;
            detailTitleLabel.MaxWidth = Mathf.Max(40, (int)(wrapW - S(180f)));
            detailTitleLabel.RefreshLayout();
            // Top-align multi-line titles so they grow downward instead of into the status pill/meta row.
            float titleTop = S(190f - ContentTopRef) - scroll;
            detailTitleLabel.HorizontalAlignment = HorizontalAlignment.None;
            detailTitleLabel.VerticalAlignment = VerticalAlignment.None;
            detailTitleLabel.Position = new Vector2(padX, titleTop);

            bool showPill = statusPill != null && statusPill.Enabled;
            if (showPill)
            {
                ApplyFont(statusPillLabel, ModernV7Fonts.GaramondSemiBold, 19f, ModernV7Chrome.PillText);
                statusPillLabel.Text = statusPillLabel.Text;
                statusPillLabel.RefreshLayout();
                float pillH = S(40f);
                float pillW = statusPillLabel.TextWidth + S(36f);
                statusPill.Size = new Vector2(pillW, pillH);
                float titleH = Mathf.Max(pillH, detailTitleLabel.TextHeight);
                statusPill.Position = new Vector2(
                    contentRight - pillW,
                    titleTop + (titleH - pillH) * 0.5f);
                ModernV7Chrome.ApplyRounded(statusPill, Mathf.RoundToInt(pillH * 0.5f),
                    ModernV7Chrome.PillFill, ModernV7Chrome.PillBorder, 1);
                ModernV7Chrome.CenterLabelInBox(statusPillLabel, pillW, pillH);
            }

            float metaY = Mathf.Max(
                S(250f - ContentTopRef) - scroll,
                titleTop + detailTitleLabel.TextHeight + S(18f));
            ApplyFont(goldMetaLabel, ModernV7Fonts.GaramondRegular, 27f, ModernV7Chrome.GoldReward);
            PlaceLm(goldMetaLabel, padX, metaY);
            float mx = goldMetaLabel.Position.x + goldMetaLabel.TextWidth;
            int dotD = Mathf.Max(3, Mathf.RoundToInt(S(5f)));
            if (metaDot0 != null && metaDot0.Enabled)
            {
                metaDot0.Size = new Vector2(dotD, dotD);
                metaDot0.BackgroundTexture = ModernV7Chrome.DotTexture(dotD, ModernV7Chrome.DotSeparator);
                metaDot0.BackgroundColor = Color.clear;
                metaDot0.Position = new Vector2(mx + S(18f), metaY - dotD * 0.5f);
                mx = metaDot0.Position.x + dotD;
            }
            ApplyFont(townMetaLabel, ModernV7Fonts.GaramondRegular, 27f, ModernV7Chrome.TextMetaDetail);
            PlaceLm(townMetaLabel, mx + S(18f), metaY);
            mx = townMetaLabel.Position.x + townMetaLabel.TextWidth;
            if (metaDot1 != null && metaDot1.Enabled)
            {
                metaDot1.Size = new Vector2(dotD, dotD);
                metaDot1.BackgroundTexture = ModernV7Chrome.DotTexture(dotD, ModernV7Chrome.DotSeparator);
                metaDot1.BackgroundColor = Color.clear;
                metaDot1.Position = new Vector2(mx + S(18f), metaY - dotD * 0.5f);
                mx = metaDot1.Position.x + dotD;
            }
            ApplyFont(venueMetaLabel, ModernV7Fonts.GaramondRegular, 27f, ModernV7Chrome.TextMetaDetail);
            venueMetaLabel.MaxWidth = Mathf.Max(40, (int)(contentRight - (mx + S(18f))));
            venueMetaLabel.WrapText = true;
            venueMetaLabel.WrapWords = true;
            PlaceLm(venueMetaLabel, mx + S(18f), metaY);

            if (detailHairline != null)
            {
                float hairY = S(294f - ContentTopRef) - scroll;
                // Wrapped venue lines push the hairline down so meta never collides with threat chrome.
                if (venueMetaLabel != null && venueMetaLabel.TextHeight > S(30f))
                    hairY = Mathf.Max(hairY, metaY + venueMetaLabel.TextHeight * 0.5f + S(18f));
                detailHairline.Position = new Vector2(padX, hairY);
                detailHairline.Size = new Vector2(wrapW, hair);
            }

            float threatCy = S(350f - ContentTopRef) - scroll;
            if (detailSeal != null && detailSeal.Enabled)
            {
                float sealCx = S(899f - DetailX0Ref);
                detailSeal.Position = new Vector2(sealCx - detailSeal.Size.x * 0.5f, threatCy - detailSeal.Size.y * 0.5f);
                if (detailSealGlyph != null)
                    ModernV7Chrome.CenterLabelInBox(detailSealGlyph, detailSeal.Size.x, detailSeal.Size.y);
            }
            ApplyFont(threatWordLabel, ModernV7Fonts.GaramondSemiBold, 28f, ModernV7Chrome.ThreatLabel);
            PlaceLm(threatWordLabel, S(943f - DetailX0Ref), S(335f - ContentTopRef) - scroll);
            ApplyFont(threatTierLabel, ModernV7Fonts.GaramondRegular, 23f, ModernV7Chrome.TextMuted);
            PlaceLm(threatTierLabel, threatWordLabel.Position.x + threatWordLabel.TextWidth + S(18f),
                S(336f - ContentTopRef) - scroll);

            ApplyFont(hazardNoteLabel, ModernV7Fonts.GaramondItalic, 27f, ModernV7Chrome.HazardItalic);
            hazardNoteLabel.MaxWidth = Mathf.Max(40, (int)(contentRight - S(943f - DetailX0Ref)));
            hazardNoteLabel.WrapText = true;
            hazardNoteLabel.WrapWords = true;
            hazardNoteLabel.RefreshLayout();
            // Top-align wrapped hazard notes so a second line never eats into the brief block.
            float hazardTop = S(370f - ContentTopRef) - scroll;
            hazardNoteLabel.HorizontalAlignment = HorizontalAlignment.None;
            hazardNoteLabel.VerticalAlignment = VerticalAlignment.None;
            hazardNoteLabel.Position = new Vector2(S(943f - DetailX0Ref), hazardTop);

            float briefTop = Mathf.Max(
                S(440f - ContentTopRef) - scroll,
                hazardTop + Mathf.Max(hazardNoteLabel.TextHeight, S(27f)) + S(18f));
            float lineAdvance = S(46f);
            for (int i = 0; i < briefLines.Count; i++)
            {
                ApplyFont(briefLines[i], ModernV7Fonts.GaramondRegular, 31f, ModernV7Chrome.TextBody);
                briefLines[i].RefreshLayout();
                briefLines[i].Position = new Vector2(padX, briefTop + i * lineAdvance);
            }
            float briefBottom = briefLines.Count == 0
                ? briefTop
                : briefTop + (briefLines.Count - 1) * lineAdvance + (briefLines.Count > 0 ? briefLines[0].TextHeight : 0f);

            float objTop = Mathf.Max(S(622f - ContentTopRef) - scroll, briefBottom + S(28f));
            bool hasObj = detailObjectiveLabel != null && !string.IsNullOrEmpty(detailObjectiveLabel.Text);
            if (objectiveStrip != null)
            {
                objectiveStrip.Enabled = hasObj;
                if (hasObj)
                {
                    ApplyFont(objectiveHeaderLabel, ModernV7Fonts.GaramondSemiBold, 20f, ModernV7Chrome.GoldSoft);
                    ApplyFont(detailObjectiveLabel, ModernV7Fonts.GaramondMedium, 32f, ModernV7Chrome.TextPrimary);
                    // Inset text inside the #221E18 callout so multi-line objectives never clip.
                    float objPadX = S(28f);
                    float objInnerW = Mathf.Max(40f, wrapW - objPadX * 2f);
                    detailObjectiveLabel.MaxWidth = Mathf.Max(40, (int)objInnerW);
                    detailObjectiveLabel.WrapText = true;
                    detailObjectiveLabel.WrapWords = true;
                    detailObjectiveLabel.Size = new Vector2(objInnerW, S(400f));
                    detailObjectiveLabel.RefreshLayout();
                    float objTextH = Mathf.Max(detailObjectiveLabel.TextHeight, S(32f));
                    // Dynamic box height: header + text + vertical padding (never overflow/clip).
                    float objH = Mathf.Max(S(132f), S(28f) + S(36f) + objTextH + S(28f));
                    objectiveStrip.Position = new Vector2(padX, objTop);
                    objectiveStrip.Size = new Vector2(wrapW, objH);
                    ModernV7Chrome.ApplyRounded(objectiveStrip, Mathf.Max(1, Mathf.RoundToInt(S(6f))),
                        ModernV7Chrome.CalloutSurface, ModernV7Chrome.CalloutSurface, 0);
                    objectiveAccent.Position = new Vector2(0f, S(8f));
                    objectiveAccent.Size = new Vector2(Mathf.Max(2f, S(3f)), objH - S(16f));
                    PlaceLm(objectiveHeaderLabel, objPadX, S(28f));
                    detailObjectiveLabel.Position = new Vector2(objPadX, S(60f));
                    detailObjectiveLabel.Size = new Vector2(objInnerW, objTextH + S(8f));
                    objTop += objH;
                }
            }

            float facY = Mathf.Max(S(818f - ContentTopRef) - scroll, objTop + S(36f));
            bool hasFac = factionBodyLabel != null && !string.IsNullOrEmpty(factionBodyLabel.Text);
            if (factionHeaderLabel != null)
                factionHeaderLabel.Enabled = hasFac;
            if (factionBodyLabel != null)
                factionBodyLabel.Enabled = hasFac;
            float facBottom = facY;
            if (hasFac)
            {
                // Header on its own row; body/delta wrap to the full detail pad width so long
                // stakes lines (e.g. Contested Heirloom Bailiff/Broker copy) never clip right.
                ApplyFont(factionHeaderLabel, ModernV7Fonts.GaramondSemiBold, 20f, ModernV7Chrome.GoldSoft);
                factionHeaderLabel.Text = "FACTION IMPACT";
                factionHeaderLabel.WrapText = false;
                factionHeaderLabel.MaxWidth = -1;
                factionHeaderLabel.RefreshLayout();
                PlaceLm(factionHeaderLabel, padX, facY);

                float bodyY = facY + Mathf.Max(factionHeaderLabel.TextHeight, S(20f)) + S(12f);
                float bodyMaxW = Mathf.Max(40f, wrapW);
                ApplyFont(factionBodyLabel, ModernV7Fonts.GaramondRegular, 28f, ModernV7Chrome.FactionBody);
                factionBodyLabel.WrapText = true;
                factionBodyLabel.WrapWords = true;
                factionBodyLabel.MaxWidth = Mathf.Max(40, (int)bodyMaxW);
                factionBodyLabel.Size = new Vector2(bodyMaxW, S(400f));
                factionBodyLabel.RefreshLayout();
                PlaceLm(factionBodyLabel, padX, bodyY);
                float bodyH = Mathf.Max(factionBodyLabel.TextHeight, S(28f));
                facBottom = bodyY + bodyH;

                bool hasDelta = factionDeltaLabel != null && !string.IsNullOrEmpty(factionDeltaLabel.Text);
                if (factionDot != null)
                    factionDot.Enabled = false; // stacked wrap layout — no mid-line dot separator
                if (factionDeltaLabel != null)
                    factionDeltaLabel.Enabled = hasDelta;
                if (hasDelta)
                {
                    float deltaY = facBottom + S(10f);
                    ApplyFont(factionDeltaLabel, ModernV7Fonts.GaramondRegular, 28f, ModernV7Chrome.Better);
                    factionDeltaLabel.WrapText = true;
                    factionDeltaLabel.WrapWords = true;
                    factionDeltaLabel.MaxWidth = Mathf.Max(40, (int)bodyMaxW);
                    factionDeltaLabel.Size = new Vector2(bodyMaxW, S(400f));
                    factionDeltaLabel.RefreshLayout();
                    PlaceLm(factionDeltaLabel, padX, deltaY);
                    facBottom = deltaY + Mathf.Max(factionDeltaLabel.TextHeight, S(28f));
                }
            }

            float contentH = facBottom + S(40f) + scroll;
            detailContentHeight = Mathf.CeilToInt(contentH);
            float viewH = detailViewport.Size.y;
            int maxScroll = Mathf.Max(0, detailContentHeight - Mathf.CeilToInt(viewH - S(24f)));
            if (detailScrollY > maxScroll)
            {
                detailScrollY = maxScroll;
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
            string cleaned = sb.ToString().Trim();
            while (cleaned.IndexOf("  ", System.StringComparison.Ordinal) >= 0)
                cleaned = cleaned.Replace("  ", " ");
            return cleaned;
        }

        void DoPrimaryAction()
        {
            ModernContractState c = selected >= 0 && selected < contracts.Count ? contracts[selected] : null;
            if (c != null && c.Accepted && DynamicQuestDirector.CanTurnInContract(c))
                DoTurnIn();
            else if (c != null && c.Accepted)
                DoTravelMap();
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

        void DoTravelMap()
        {
            if (selected < 0 || selected >= contracts.Count)
                return;
            ModernContractState c = contracts[selected];
            CloseWindow();
            // Also pop Chronicle (or another Board) underneath so Travel Map → loading
            // never flashes Contract Board (Nick playtest 1.0.153).
            QuestPinStore.DismissModernQuestUiWindows();
            QuestPinStore.ShowContractOnTravelMap(c);
        }

        void DoAccept()
        {
            if (selected < 0 || selected >= contracts.Count || ModernQuestStateStore.Instance == null)
                return;
            ModernContractState c = contracts[selected];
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
            ModernContractState accepted = ModernQuestStateStore.Instance.FindAcceptedContractByTitle(c.Title);
            if (accepted != null)
                c = accepted;
            else
                c.Accepted = true;
            contracts[selected] = c;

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
            ShowToast("Accepted: " + DisplayTitle(c.Title));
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
            ShowToast("Tracking: " + DisplayTitle(c.Title));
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
                ShowToast("Untracked: " + DisplayTitle(c.Title));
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
            HandleDetailScroll();
            HandleGamepad();
        }

        void HandleDetailScroll()
        {
            float viewH = detailViewport != null ? detailViewport.Size.y : 100f;
            int maxScroll = Mathf.Max(0, detailContentHeight - Mathf.CeilToInt(viewH - S(24f)));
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
            int step = Mathf.Max(8, Mathf.RoundToInt(S(46f)));
            int next = Mathf.Clamp(detailScrollY + dy * step, 0, maxScroll);
            if (next == detailScrollY)
                return;
            detailScrollY = next;
            LayoutDetailLabels();
        }

        void HandleGamepad()
        {
            int listCount = listRows.Count;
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
                        else if (travelBtn != null && travelBtn.Enabled)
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
                        DoPrimaryAction();
                }
                else if (focusIndex == listCount + ActionAccept)
                {
                    if (canTurnIn)
                        DoTurnIn();
                    else
                        DoPrimaryAction();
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
            int listCount = listRows.Count;
            for (int i = 0; i < listCount; i++)
            {
                ListRow row = listRows[i];
                if (row == null || row.Card == null)
                    continue;
                bool on = (focusIndex < listCount && i == focusIndex)
                    || (selected - scrollOffset == i);
                row.Card.Outline.Enabled = false;
                ModernV7Chrome.ApplyRounded(row.Card, Mathf.Max(1, Mathf.RoundToInt(S(6f))),
                    on ? ModernV7Chrome.CardRowSelected : ModernV7Chrome.CardRow,
                    on ? ModernV7Chrome.CardRowSelected : ModernV7Chrome.CardRow, 0);
                if (row.Accent != null)
                    row.Accent.BackgroundColor = on ? ModernV7Chrome.GoldAccent : Color.clear;
                if (row.Title != null)
                    row.Title.TextColor = on ? ModernV7Chrome.TextPrimary : ModernV7Chrome.TextCardUnselected;
            }
        }

        void RefreshActionButtons()
        {
            ModernContractState c = selected >= 0 && selected < contracts.Count ? contracts[selected] : null;
            bool has = c != null;
            bool canTurnIn = has && DynamicQuestDirector.CanTurnInContract(c);
            bool tracked = has && QuestPinStore.Instance != null
                && QuestPinStore.Instance.IsModernObjectivePinned(c.Title);
            bool needsReturn = has && c.Accepted
                && DynamicQuestDirector.IsContractObjectiveMet(c)
                && !DynamicQuestDirector.IsPlayerAtContractOrigin(c);

            if (travelBtn != null)
            {
                travelBtn.Enabled = has;
                if (canTurnIn)
                {
                    travelLabel.Text = "Turn In";
                    travelKeyLabel.Text = "A";
                }
                else if (needsReturn)
                {
                    travelLabel.Text = "Return";
                    travelKeyLabel.Text = "A";
                }
                else if (has && c.Accepted)
                {
                    travelLabel.Text = "Travel Map";
                    travelKeyLabel.Text = "A";
                }
                else
                {
                    travelLabel.Text = "Accept Contract";
                    travelKeyLabel.Text = "A";
                }
                StyleActionButton(travelBtn, travelLabel, travelKey, travelKeyLabel, canTurnIn || needsReturn || (has && !c.Accepted));
            }
            if (trackBtn != null)
            {
                trackBtn.Enabled = has;
                if (has && c.Accepted)
                    trackLabel.Text = tracked ? "Untrack" : "Track Contract";
                else
                    trackLabel.Text = "Trash Posting";
                trackKeyLabel.Text = "X";
                StyleActionButton(trackBtn, trackLabel, trackKey, trackKeyLabel, true);
            }
        }

        void SyncBoardStatusForSelection()
        {
            SetBoardStatus(string.Empty);
        }

        void EnsureLegend()
        {
            if (legendBar != null)
            {
                ParentPanel.Components.Remove(legendBar);
                legendBar = null;
            }
            if (ParentPanel == null)
                return;

            var entries = new List<ModernV7Chrome.LegendEntry>
            {
                new ModernV7Chrome.LegendEntry("D-Pad", "Select Contract"),
                new ModernV7Chrome.LegendEntry("A", "Travel Map"),
                new ModernV7Chrome.LegendEntry("X", "Track Contract"),
                new ModernV7Chrome.LegendEntry("B", "Close"),
            };
            float parentW = lastParentW > 8f ? lastParentW : ParentPanel.Size.x;
            float barH = S(LegendHRef);
            legendBar = ModernV7Chrome.BuildLegendBar(ParentPanel, parentW, barH, uiScale, entries);
        }

        void LayoutLegend(float parentW, float parentH)
        {
            if (legendBar == null)
                return;
            float barH = S(LegendHRef);
            legendBar.Enabled = true;
            // Prefer the true bottom edge so letterboxed Fold canvases do not leave a gap under the bar.
            float legendY = parentH > barH + 1f
                ? parentH - barH
                : originY + S(LegendYRef);
            legendBar.Position = new Vector2(0f, legendY);
            legendBar.Size = new Vector2(parentW, barH);
            legendBar.BackgroundColor = ModernV7Chrome.LegendBar;
        }
    }
}
