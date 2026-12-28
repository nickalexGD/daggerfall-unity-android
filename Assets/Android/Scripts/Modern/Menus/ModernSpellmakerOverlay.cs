// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Controller-first / touch-friendly Spell Maker overlay. Preserves 100% of DFU
    /// spellcrafting rules (bitmask targets/elements, EffectSettings ranges, FormulaHelper costs,
    /// gold deduct + AddSpell) while presenting a charcoal/gold modern card UI.
    /// </summary>
    public class ModernSpellmakerOverlay : DaggerfallSpellMakerWindow
    {
        const int MaxSlots = 3;
        const int VisiblePickerRows = 6;
        const float HeaderScale = 0.85f;
        const float BodyScale = 0.75f;
        const float ButtonScale = 0.72f;
        const float TuningRowH = 11f;
        const float PromptBarH = 16f;
        const float ActionBtnH = 14f;
        const float BottomReserve = 32f;

        enum UiMode { Main, Picker, PostCraft }
        enum FocusKind
        {
            Name,
            Slot0, Slot1, Slot2,
            Target, Element,
            DurBase, DurPlus, DurPer,
            ChanceBase, ChancePlus, ChancePer,
            MagMin, MagMax, MagPlusMin, MagPlusMax, MagPer,
        }

        static readonly DFCareer.MagicSkills[] SchoolOrder =
        {
            DFCareer.MagicSkills.Destruction,
            DFCareer.MagicSkills.Restoration,
            DFCareer.MagicSkills.Alteration,
            DFCareer.MagicSkills.Illusion,
            DFCareer.MagicSkills.Mysticism,
            DFCareer.MagicSkills.Thaumaturgy,
        };

        static readonly TargetTypes[] TargetCycle =
        {
            TargetTypes.CasterOnly,
            TargetTypes.ByTouch,
            TargetTypes.SingleTargetAtRange,
            TargetTypes.AreaAroundCaster,
            TargetTypes.AreaAtRange,
        };

        static readonly ElementTypes[] Elements =
        {
            ElementTypes.Fire,
            ElementTypes.Cold,
            ElementTypes.Shock,
            ElementTypes.Poison,
            ElementTypes.Magic,
        };

        static readonly FocusKind[] TuningOrder =
        {
            FocusKind.DurBase, FocusKind.DurPlus, FocusKind.DurPer,
            FocusKind.ChanceBase, FocusKind.ChancePlus, FocusKind.ChancePer,
            FocusKind.MagMin, FocusKind.MagMax, FocusKind.MagPlusMin, FocusKind.MagPlusMax, FocusKind.MagPer,
        };

        Panel card;
        Panel leftCol;
        Panel rightCol;
        Panel promptBar;
        Panel pickerPanel;
        Panel pickerDescPanel;
        Panel postCraftPanel;
        Panel tuningViewport;
        Panel tuningContent;
        Panel previewBox;

        Button nameBtn;
        TextLabel nameLabel;
        TextLabel mpPill;
        TextLabel goldPill;
        TextLabel goldOwnedLabel;
        TextLabel targetLabel;
        TextLabel elementLabel;
        TextLabel previewSummary;
        TextLabel previewTargetNote;
        TextLabel previewElementNote;
        TextLabel previewGold;
        TextLabel previewMp;
        TextLabel promptLabel;
        TextLabel tuningHeader;
        TextLabel pickerHeader;
        TextLabel pickerDescLabel;
        TextLabel postCraftLabel;
        TextLabel postCraftHint;
        TextLabel tuningScrollUp;
        TextLabel tuningScrollDown;

        readonly Button[] slotButtons = new Button[MaxSlots];
        readonly Button[] slotRemoveButtons = new Button[MaxSlots];
        readonly TextLabel[] slotNameLabels = new TextLabel[MaxSlots];
        readonly TextLabel[] slotMetaLabels = new TextLabel[MaxSlots];
        readonly List<Button> pickerRows = new List<Button>();
        readonly List<TextLabel> pickerRowLabels = new List<TextLabel>();
        Button pickerScrollUpBtn;
        Button pickerScrollDownBtn;
        Button pickerBackBtn;
        Button closeTouch;
        Button closeTopTouch;
        Button craftTouch;
        Button postEquipBtn;
        Button postPinBtn;
        Button postDoneBtn;
        readonly Dictionary<FocusKind, TextLabel> sliderValueLabels = new Dictionary<FocusKind, TextLabel>();
        readonly Dictionary<FocusKind, TextLabel> sliderTitleLabels = new Dictionary<FocusKind, TextLabel>();
        readonly Dictionary<FocusKind, Button> sliderRows = new Dictionary<FocusKind, Button>();
        readonly List<IEntityEffect> allSpellmakerEffects = new List<IEntityEffect>();
        readonly List<IEntityEffect> pickerEffects = new List<IEntityEffect>();

        readonly GamepadMenuNavigator navigator = new GamepadMenuNavigator();

        UiMode mode = UiMode.Main;
        FocusKind focus = FocusKind.Slot0;
        int focusedSlot;
        int schoolIndex;
        int pickerFocus;
        int pickerScroll;
        int liveGoldCost;
        int liveMpCost;
        bool nameManuallySet;
        bool modernBuilt;
        string craftedSpellName = string.Empty;
        int craftedSpellIndex = -1;
        float bumperHoldNext;

        float cardW;
        float cardH;
        float rightColW;
        float tuningViewportH;
        float tuningContentH;
        float tuningScrollY;
        bool tuningDragging;
        bool tuningDragMoved;
        Vector2 tuningDragLast;

        public ModernSpellmakerOverlay(IUserInterfaceManager uiManager, DaggerfallBaseWindow previous = null)
            : base(uiManager, previous)
        {
        }

        #region Setup / Lifecycle

        protected override void Setup()
        {
            AllowCancel = false;
            ParentPanel.BackgroundColor = ScreenDimColor;
            NativePanel.BackgroundColor = Color.clear;
            NativePanel.BackgroundTexture = null;

            // Hidden classic name label so EnterName_OnGotUserInput stays safe
            spellNameLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(-2000, -2000), string.Empty, NativePanel);
            spellNameLabel.Enabled = false;

            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            cardW = unfolded ? 310f : 300f;
            cardH = unfolded ? 175f : 168f;
            float width = cardW;
            float height = cardH;

            card = ModernMenuStyle.MakeCard(new Vector2(width, height));
            NativePanel.Components.Add(card);

            // Header: name + cost pills
            nameBtn = DaggerfallUI.AddButton(new Rect(6, 2, width * 0.42f, 14), card);
            nameBtn.BackgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.75f);
            nameBtn.Outline.Enabled = true;
            nameBtn.Outline.Color = new Color(ModernMenuStyle.Gold.r, ModernMenuStyle.Gold.g, ModernMenuStyle.Gold.b, 0.55f);
            nameBtn.OnMouseClick += (s, p) => { focus = FocusKind.Name; PromptRename(); RefreshAll(); };
            nameLabel = ModernMenuStyle.Label(nameBtn, new Vector2(3, 2), "New Spell", ModernMenuStyle.GoldSoft, HeaderScale);
            nameLabel.MaxWidth = (int)(width * 0.42f - 8f);
            nameLabel.WrapText = true;
            nameLabel.WrapWords = true;

            mpPill = ModernMenuStyle.Label(card, new Vector2(width * 0.44f, 4), "0 MP", ModernMenuStyle.MagickaPill, BodyScale);
            goldPill = ModernMenuStyle.Label(card, new Vector2(width * 0.56f, 4), "0 gp", ModernMenuStyle.GoldSoft, BodyScale);
            goldOwnedLabel = ModernMenuStyle.Label(card, new Vector2(width * 0.68f, 4), string.Empty, ModernMenuStyle.MutedText, BodyScale);
            goldOwnedLabel.Enabled = false;

            closeTopTouch = ModernMenuStyle.MakeButton(card, new Rect(width - 52, 2, 48, 13), "X Close", new Color(0.22f, 0.1f, 0.1f, 0.95f));
            closeTopTouch.Label.TextScale = ButtonScale;
            closeTopTouch.OnMouseClick += (s, p) => CloseModern();

            float leftW = width * 0.47f - 8f;
            rightColW = width * 0.53f - 10f;
            float contentTop = 18f;
            float previewH = 41f;
            float previewGap = 2f;
            float columnH = height - contentTop - BottomReserve - previewH - previewGap;

            leftCol = new Panel
            {
                Position = new Vector2(6, contentTop),
                Size = new Vector2(leftW, columnH),
                BackgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.6f)
            };
            card.Components.Add(leftCol);

            rightCol = new Panel
            {
                Position = new Vector2(leftW + 10f, contentTop),
                Size = new Vector2(rightColW, columnH),
                BackgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.6f)
            };
            rightCol.Outline.Enabled = true;
            rightCol.Outline.Color = new Color(ModernMenuStyle.Gold.r, ModernMenuStyle.Gold.g, ModernMenuStyle.Gold.b, 0.45f);
            card.Components.Add(rightCol);

            BuildSlots(leftW, columnH);
            BuildTargetElementRows(leftW, columnH);
            BuildTuningPanel(rightColW, columnH);
            BuildPreviewBox(width, height, contentTop + columnH + previewGap, previewH);
            BuildPickerOverlay(width, height);
            BuildPostCraftOverlay(width, height);

            promptBar = new Panel
            {
                Position = new Vector2(0, height - PromptBarH),
                Size = new Vector2(width, PromptBarH),
                BackgroundColor = new Color(0.02f, 0.03f, 0.06f, 1f)
            };
            card.Components.Add(promptBar);
            promptLabel = ModernMenuStyle.Label(promptBar, new Vector2(4, 3), string.Empty, ModernMenuStyle.BodyText, ButtonScale);
            promptLabel.MaxWidth = (int)(width - 8f);

            // Touch action buttons sit above the opaque prompt bar.
            closeTouch = ModernMenuStyle.MakeButton(card, new Rect(width - 112, height - BottomReserve + 1f, 54, ActionBtnH), "X Close", new Color(0.22f, 0.1f, 0.1f, 0.95f));
            closeTouch.OnMouseClick += (s, p) => CloseModern();
            closeTouch.Label.TextScale = ButtonScale;

            craftTouch = ModernMenuStyle.MakeButton(card, new Rect(width - 54, height - BottomReserve + 1f, 48, ActionBtnH), "Craft", new Color(0.18f, 0.16f, 0.08f, 0.95f));
            craftTouch.OnMouseClick += (s, p) => CraftSpell();
            craftTouch.Label.TextScale = ButtonScale;

            modernBuilt = true;
            CacheSpellmakerEffects();
            ResetModernDefaults();
            RefreshAll();
        }

        void BuildSlots(float leftW, float contentH)
        {
            float slotH = contentH >= 80f ? 16f : 14f;
            for (int i = 0; i < MaxSlots; i++)
            {
                float y = 2 + i * slotH;
                Button row = DaggerfallUI.AddButton(new Rect(3, y, leftW - 6, slotH - 1f), leftCol);
                row.BackgroundColor = Color.clear;
                row.Outline.Enabled = true;
                row.Outline.Color = new Color(ModernMenuStyle.Gold.r, ModernMenuStyle.Gold.g, ModernMenuStyle.Gold.b, 0.35f);
                int captured = i;
                row.OnMouseClick += (s, p) => OnSlotActivated(captured);
                slotButtons[i] = row;
                slotNameLabels[i] = ModernMenuStyle.Label(row, new Vector2(3, 3), "+ Add Effect", ModernMenuStyle.BodyText, BodyScale);
                slotNameLabels[i].MaxWidth = (int)(leftW - 24f);
                slotMetaLabels[i] = ModernMenuStyle.Label(row, new Vector2(leftW - 48f, 3), string.Empty, ModernMenuStyle.MutedText, BodyScale);
                slotMetaLabels[i].MaxWidth = 28;

                Button remove = ModernMenuStyle.MakeButton(
                    leftCol,
                    new Rect(leftW - 18, y + 1, 14, 13),
                    "X",
                    new Color(0.22f, 0.1f, 0.1f, 0.95f));
                remove.Label.TextScale = ButtonScale;
                remove.OnMouseClick += (s, p) =>
                {
                    focusedSlot = captured;
                    focus = SlotFocus(captured);
                    ClearSlot(captured);
                };
                remove.Enabled = false;
                slotRemoveButtons[i] = remove;
            }
        }

        void BuildTargetElementRows(float leftW, float contentH)
        {
            float slotH = contentH >= 80f ? 16f : 14f;
            float y = 2 + MaxSlots * slotH + 2f;
            Button targetBtn = DaggerfallUI.AddButton(new Rect(3, y, leftW - 6, 13), leftCol);
            targetBtn.BackgroundColor = Color.clear;
            targetBtn.OnMouseClick += (s, p) =>
            {
                focus = FocusKind.Target;
                CycleTarget(1);
            };
            targetLabel = ModernMenuStyle.Label(targetBtn, new Vector2(2, 2), "Target: Self", ModernMenuStyle.BodyText, BodyScale);
            targetLabel.MaxWidth = (int)(leftW - 10f);
            targetBtn.Tag = FocusKind.Target;
            sliderRows[FocusKind.Target] = targetBtn;

            Button elementBtn = DaggerfallUI.AddButton(new Rect(3, y + 14, leftW - 6, 13), leftCol);
            elementBtn.BackgroundColor = Color.clear;
            elementBtn.OnMouseClick += (s, p) =>
            {
                focus = FocusKind.Element;
                CycleElement(1);
            };
            elementLabel = ModernMenuStyle.Label(elementBtn, new Vector2(2, 2), "Element: Magic", ModernMenuStyle.BodyText, BodyScale);
            elementLabel.MaxWidth = (int)(leftW - 10f);
            elementBtn.Tag = FocusKind.Element;
            sliderRows[FocusKind.Element] = elementBtn;
        }

        void BuildTuningPanel(float rightW, float contentH)
        {
            tuningHeader = ModernMenuStyle.Label(rightCol, new Vector2(4, 1), "Effect Tuning", ModernMenuStyle.GoldSoft, HeaderScale);
            tuningHeader.MaxWidth = (int)(rightW - 8f);
            tuningHeader.WrapText = true;
            tuningHeader.WrapWords = true;

            float headerH = 13f;
            tuningViewportH = contentH - headerH - 2f;

            tuningViewport = new Panel
            {
                Position = new Vector2(2, headerH),
                Size = new Vector2(rightW - 4f, tuningViewportH),
                BackgroundColor = new Color(0.04f, 0.05f, 0.08f, 0.55f)
            };
            rightCol.Components.Add(tuningViewport);

            tuningContent = new Panel
            {
                Position = Vector2.zero,
                Size = new Vector2(rightW - 4f, TuningOrder.Length * TuningRowH),
                BackgroundColor = Color.clear
            };
            tuningViewport.Components.Add(tuningContent);

            for (int i = 0; i < TuningOrder.Length; i++)
            {
                FocusKind kind = TuningOrder[i];
                Button row = DaggerfallUI.AddButton(new Rect(2, i * TuningRowH, rightW - 16f, TuningRowH), tuningContent);
                row.BackgroundColor = Color.clear;
                FocusKind captured = kind;
                row.OnMouseClick += (s, p) =>
                {
                    if (tuningDragMoved)
                        return;
                    focus = captured;
                    // Tap left half -1, right half +1
                    Vector2 local = p;
                    bool increase = local.x > row.Size.x * 0.5f;
                    AdjustFocusedSlider(increase ? 1 : -1);
                    RefreshAll();
                };
                TextLabel label = ModernMenuStyle.Label(row, new Vector2(2, 1), SliderTitle(kind), ModernMenuStyle.MutedText, BodyScale);
                TextLabel value = ModernMenuStyle.Label(row, new Vector2(rightW - 40f, 1), "1", ModernMenuStyle.BodyText, BodyScale);
                sliderRows[kind] = row;
                sliderTitleLabels[kind] = label;
                sliderValueLabels[kind] = value;
                row.Tag = label;
                ClipToViewport(row, tuningViewport);
                ClipToViewport(label, tuningViewport);
                ClipToViewport(value, tuningViewport);
            }

            tuningScrollUp = ModernMenuStyle.Label(rightCol, new Vector2(rightW - 12f, headerH), "^", ModernMenuStyle.GoldSoft, ButtonScale);
            tuningScrollUp.Enabled = false;
            tuningScrollDown = ModernMenuStyle.Label(rightCol, new Vector2(rightW - 12f, headerH + tuningViewportH - 9f), "v", ModernMenuStyle.GoldSoft, ButtonScale);
            tuningScrollDown.Enabled = false;
        }

        void BuildPreviewBox(float width, float height, float previewY, float previewH)
        {
            previewBox = new Panel
            {
                Position = new Vector2(6, previewY),
                Size = new Vector2(width - 12f, previewH),
                BackgroundColor = new Color(0.06f, 0.07f, 0.10f, 0.92f)
            };
            previewBox.Outline.Enabled = true;
            previewBox.Outline.Color = new Color(ModernMenuStyle.Gold.r, ModernMenuStyle.Gold.g, ModernMenuStyle.Gold.b, 0.4f);
            card.Components.Add(previewBox);

            int previewWrap = (int)(width - 20f);
            previewSummary = MakeClippedPreviewLabel(new Vector2(3, 1), previewWrap, true);
            previewTargetNote = MakeClippedPreviewLabel(new Vector2(3, 16), previewWrap, false);
            previewElementNote = MakeClippedPreviewLabel(new Vector2(3, 23), previewWrap, false);
            previewGold = MakeClippedPreviewLabel(new Vector2(3, 30), (int)(width * 0.58f), false);
            previewMp = MakeClippedPreviewLabel(new Vector2(width * 0.62f, 30), (int)(width * 0.32f), false);
        }

        TextLabel MakeClippedPreviewLabel(Vector2 pos, int wrap, bool wrapText)
        {
            TextLabel label = ModernMenuStyle.Label(previewBox, pos, string.Empty, ModernMenuStyle.BodyText, BodyScale);
            label.MaxWidth = wrap;
            label.WrapText = wrapText;
            label.WrapWords = wrapText;
            ClipToViewport(label, previewBox);
            return label;
        }

        void BuildPickerOverlay(float width, float height)
        {
            pickerPanel = new Panel
            {
                Position = new Vector2(8, 16),
                Size = new Vector2(width - 16, height - 34),
                BackgroundColor = new Color(0.08f, 0.09f, 0.12f, 0.98f),
                Enabled = false
            };
            pickerPanel.Outline.Enabled = true;
            pickerPanel.Outline.Color = ModernMenuStyle.Gold;
            card.Components.Add(pickerPanel);

            float pickerW = width - 16f;
            pickerHeader = ModernMenuStyle.Label(pickerPanel, new Vector2(20, 2), "Add Effect - Destruction", ModernMenuStyle.GoldSoft, HeaderScale);
            pickerHeader.MaxWidth = (int)(pickerW - 86);
            Button prevSchool = ModernMenuStyle.MakeButton(pickerPanel, new Rect(4, 2, 14, 13), "<", new Color(0.12f, 0.14f, 0.18f, 0.95f));
            prevSchool.Label.TextScale = ButtonScale;
            prevSchool.OnMouseClick += (s, p) =>
            {
                schoolIndex = (schoolIndex + SchoolOrder.Length - 1) % SchoolOrder.Length;
                RebuildPickerList();
            };
            Button nextSchool = ModernMenuStyle.MakeButton(pickerPanel, new Rect(pickerW - 58, 2, 14, 13), ">", new Color(0.12f, 0.14f, 0.18f, 0.95f));
            nextSchool.Label.TextScale = ButtonScale;
            nextSchool.OnMouseClick += (s, p) =>
            {
                schoolIndex = (schoolIndex + 1) % SchoolOrder.Length;
                RebuildPickerList();
            };
            pickerBackBtn = ModernMenuStyle.MakeButton(pickerPanel, new Rect(pickerW - 42, 2, 38, 13), "Back", new Color(0.22f, 0.1f, 0.1f, 0.95f));
            pickerBackBtn.Label.TextScale = ButtonScale;
            pickerBackBtn.OnMouseClick += (s, p) => ClosePicker();

            float rowH = 13f;
            float listTop = 16f;
            pickerScrollUpBtn = ModernMenuStyle.MakeButton(pickerPanel, new Rect(pickerW - 16, listTop, 12, 12), "^", new Color(0.12f, 0.14f, 0.18f, 0.95f));
            pickerScrollUpBtn.Label.TextScale = ButtonScale;
            pickerScrollUpBtn.OnMouseClick += (s, p) => ScrollPicker(-1);
            pickerScrollDownBtn = ModernMenuStyle.MakeButton(pickerPanel, new Rect(pickerW - 16, listTop + (VisiblePickerRows - 1) * rowH, 12, 12), "v", new Color(0.12f, 0.14f, 0.18f, 0.95f));
            pickerScrollDownBtn.Label.TextScale = ButtonScale;
            pickerScrollDownBtn.OnMouseClick += (s, p) => ScrollPicker(1);

            for (int i = 0; i < VisiblePickerRows; i++)
            {
                float y = listTop + i * rowH;
                Button row = DaggerfallUI.AddButton(new Rect(4, y, pickerW - 22, 12), pickerPanel);
                row.BackgroundColor = Color.clear;
                int captured = i;
                row.OnMouseClick += (s, p) =>
                {
                    pickerFocus = pickerScroll + captured;
                    ConfirmPickerSelection();
                };
                TextLabel label = ModernMenuStyle.Label(row, new Vector2(3, 1), string.Empty, ModernMenuStyle.BodyText, BodyScale);
                label.MaxWidth = (int)(pickerW - 28f);
                pickerRows.Add(row);
                pickerRowLabels.Add(label);
            }

            float descY = listTop + VisiblePickerRows * rowH + 2f;
            pickerDescPanel = new Panel
            {
                Position = new Vector2(4, descY),
                Size = new Vector2(pickerW - 8f, 22f),
                BackgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.9f)
            };
            pickerPanel.Components.Add(pickerDescPanel);
            pickerDescLabel = ModernMenuStyle.Label(pickerDescPanel, new Vector2(3, 2), string.Empty, ModernMenuStyle.MutedText, BodyScale);
            pickerDescLabel.MaxWidth = (int)(pickerW - 16f);
            pickerDescLabel.WrapText = true;
            pickerDescLabel.WrapWords = true;
            ClipToViewport(pickerDescLabel, pickerDescPanel);
        }

        void BuildPostCraftOverlay(float width, float height)
        {
            postCraftPanel = new Panel
            {
                Position = new Vector2(16, 40),
                Size = new Vector2(width - 32, 82),
                BackgroundColor = new Color(0.08f, 0.09f, 0.12f, 0.98f),
                Enabled = false
            };
            postCraftPanel.Outline.Enabled = true;
            postCraftPanel.Outline.Color = ModernMenuStyle.Gold;
            card.Components.Add(postCraftPanel);

            postCraftLabel = ModernMenuStyle.Label(postCraftPanel, new Vector2(6, 6), string.Empty, ModernMenuStyle.BodyText, BodyScale);
            postCraftLabel.WrapText = true;
            postCraftLabel.WrapWords = true;
            postCraftLabel.MaxWidth = (int)(width - 48);

            postCraftHint = ModernMenuStyle.Label(postCraftPanel, new Vector2(6, 28), string.Empty, ModernMenuStyle.MutedText, BodyScale);
            postCraftHint.WrapText = true;
            postCraftHint.WrapWords = true;
            postCraftHint.MaxWidth = (int)(width - 48);

            postEquipBtn = ModernMenuStyle.MakeButton(postCraftPanel, new Rect(6, 60, 70, 16), "Equip", new Color(0.12f, 0.18f, 0.12f, 0.95f));
            postEquipBtn.Label.TextScale = ButtonScale;
            postEquipBtn.OnMouseClick += (s, p) => FinishPostCraft(equip: true, pin: false);
            postPinBtn = ModernMenuStyle.MakeButton(postCraftPanel, new Rect(80, 60, 100, 16), "Pin Quick Cast", new Color(0.12f, 0.14f, 0.22f, 0.95f));
            postPinBtn.Label.TextScale = ButtonScale;
            postPinBtn.OnMouseClick += (s, p) => FinishPostCraft(equip: true, pin: true);
            postDoneBtn = ModernMenuStyle.MakeButton(postCraftPanel, new Rect(184, 60, 52, 16), "Done", new Color(0.2f, 0.12f, 0.1f, 0.95f));
            postDoneBtn.Label.TextScale = ButtonScale;
            postDoneBtn.OnMouseClick += (s, p) => FinishPostCraft(equip: false, pin: false);
        }

        public override void OnPush()
        {
            InitEffectSlots();
            mode = UiMode.Main;
            nameManuallySet = false;
            focusedSlot = 0;
            focus = FocusKind.Slot0;
            schoolIndex = 0;
            tuningScrollY = 0f;
            tuningDragging = false;
            tuningDragMoved = false;
            if (modernBuilt)
                ResetModernDefaults();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.OpenBook);
        }

        protected override void SetDefaults()
        {
            ResetModernDefaults();
        }

        void ResetModernDefaults()
        {
            allowedTargets = EntityEffectBroker.TargetFlags_All;
            allowedElements = EntityEffectBroker.ElementFlags_MagicOnly;
            selectedTarget = TargetTypes.CasterOnly;
            selectedElement = ElementTypes.Magic;
            selectedIcon = new SpellIcon { index = defaultSpellIcon };
            editOrDeleteSlot = -1;
            nameManuallySet = false;

            EffectEntry[] slots = EffectEntries;
            for (int i = 0; i < MaxSlots && slots != null; i++)
                slots[i] = new EffectEntry();

            if (spellNameLabel != null)
                spellNameLabel.Text = string.Empty;

            liveGoldCost = 0;
            liveMpCost = 0;
            UpdateAllowedTargetsAndElements();
            MaybeAutogenName();
            if (modernBuilt)
                RefreshAll();
        }

        #endregion

        #region Update / Input

        public override void Update()
        {
            if (!IsSetup)
            {
                base.Update();
                return;
            }

            ParentPanel.Update();
            RefreshPrompt();

            if (mode == UiMode.PostCraft)
            {
                HandlePostCraftInput();
                return;
            }

            if (mode == UiMode.Picker)
            {
                HandlePickerInput();
                return;
            }

            UpdateTuningScrolling();

            if (IsTouchUi())
            {
                if (InputManager.Instance != null && InputManager.Instance.GetBackButtonUp())
                    CloseModern();
                return;
            }

            HandleMainGamepad();
        }

        static bool IsTouchUi()
        {
            return AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity;
        }

        void HandleMainGamepad()
        {
            int dx, dy;
            if (navigator.TryGetNavigationStep(out dx, out dy))
            {
                if (focus == FocusKind.Target && dx != 0)
                {
                    CycleTarget(dx);
                }
                else if (focus == FocusKind.Element && dx != 0)
                {
                    CycleElement(dx);
                }
                else if (IsSliderFocus(focus) && dx != 0)
                {
                    AdjustFocusedSlider(dx);
                }
                else if (dy != 0 || (dx != 0 && !IsSliderFocus(focus) && focus != FocusKind.Target && focus != FocusKind.Element))
                {
                    MoveFocus(dy != 0 ? dy : 0, dx);
                }
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                RefreshAll();
            }

            // LB / RB fast +/-5 on sliders (edge + hold-to-repeat)
            if (IsSliderFocus(focus))
            {
                if (TryBumperStep(AndroidXboxGamepadAdapter.IdxLB, -5)
                    || TryBumperStep(AndroidXboxGamepadAdapter.IdxRB, 5))
                {
                    RefreshAll();
                }
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
            {
                ModernMenuStyle.ConsumeA();
                ActivateFocused();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY))
            {
                ModernMenuStyle.ConsumeY();
                CraftSpell();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxX))
            {
                ModernMenuStyle.ConsumeX();
                HandleXAction();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                     || (InputManager.Instance != null && InputManager.Instance.GetBackButtonDown()))
            {
                ModernMenuStyle.ConsumeBAndBack();
                CloseModern();
            }
        }

        void HandlePickerInput()
        {
            if (IsTouchUi())
            {
                if (InputManager.Instance != null && InputManager.Instance.GetBackButtonUp())
                    ClosePicker();
                return;
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxLB))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxLB);
                schoolIndex = (schoolIndex + SchoolOrder.Length - 1) % SchoolOrder.Length;
                RebuildPickerList();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxRB);
                schoolIndex = (schoolIndex + 1) % SchoolOrder.Length;
                RebuildPickerList();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }

            int dx, dy;
            if (navigator.TryGetNavigationStep(out dx, out dy) && dy != 0 && pickerEffects.Count > 0)
            {
                pickerFocus = (pickerFocus + dy + pickerEffects.Count) % pickerEffects.Count;
                EnsurePickerVisible();
                RefreshPickerList();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
            {
                ModernMenuStyle.ConsumeA();
                ConfirmPickerSelection();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                     || (InputManager.Instance != null && InputManager.Instance.GetBackButtonDown()))
            {
                ModernMenuStyle.ConsumeBAndBack();
                ClosePicker();
            }
        }

        void HandlePostCraftInput()
        {
            if (IsTouchUi())
            {
                if (InputManager.Instance != null && InputManager.Instance.GetBackButtonUp())
                    FinishPostCraft(equip: false, pin: false);
                return;
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
            {
                ModernMenuStyle.ConsumeA();
                FinishPostCraft(equip: true, pin: false);
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY))
            {
                ModernMenuStyle.ConsumeY();
                FinishPostCraft(equip: true, pin: true);
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                     || (InputManager.Instance != null && InputManager.Instance.GetBackButtonDown()))
            {
                ModernMenuStyle.ConsumeBAndBack();
                FinishPostCraft(equip: false, pin: false);
            }
        }

        #endregion

        #region Tuning scroll / clip

        static void ClipToViewport(BaseScreenComponent component, Panel viewport)
        {
            if (component == null || viewport == null)
                return;
            component.RestrictedRenderAreaCoordinateType = BaseScreenComponent.RestrictedRenderArea_CoordinateType.CustomParent;
            component.RestrictedRenderAreaCustomParent = viewport;
        }

        void UpdateTuningScrolling()
        {
            if (tuningViewport == null || mode != UiMode.Main)
                return;

            float maxScroll = Mathf.Max(0f, tuningContentH - tuningViewportH);
            bool canScroll = maxScroll > 0.5f;

            Vector2 rightStick = AndroidXboxGamepadAdapter.RightStick;
            if (canScroll && Mathf.Abs(rightStick.y) > 0.25f)
                ScrollTuning(-rightStick.y * 48f * Time.unscaledDeltaTime);

            float wheel = Input.GetAxis("Mouse ScrollWheel");
            if (canScroll && Mathf.Abs(wheel) > 0.01f)
                ScrollTuning(-wheel * 40f);

            Vector2 mouse = new Vector2(Input.mousePosition.x, AScreen.height - Input.mousePosition.y);
            if (Input.GetMouseButtonDown(0))
            {
                Rect screen = tuningViewport.Rectangle;
                if (screen.Contains(mouse))
                {
                    tuningDragging = true;
                    tuningDragMoved = false;
                    tuningDragLast = mouse;
                }
            }
            else if (Input.GetMouseButton(0) && tuningDragging)
            {
                float dy = mouse.y - tuningDragLast.y;
                if (Mathf.Abs(dy) > 2f)
                    tuningDragMoved = true;
                float nativeScale = NativePanel != null ? Mathf.Max(1f, NativePanel.LocalScale.y) : 1f;
                if (canScroll)
                    ScrollTuning(-dy / nativeScale);
                tuningDragLast = mouse;
            }
            else if (Input.GetMouseButtonUp(0))
            {
                tuningDragging = false;
            }
        }

        void ScrollTuning(float delta)
        {
            float maxScroll = Mathf.Max(0f, tuningContentH - tuningViewportH);
            float next = Mathf.Clamp(tuningScrollY + delta, 0f, maxScroll);
            if (Mathf.Abs(next - tuningScrollY) < 0.01f)
                return;
            tuningScrollY = next;
            ApplyTuningScrollPositions();
        }

        void ApplyTuningScrollPositions()
        {
            if (tuningContent == null)
                return;
            float maxScroll = Mathf.Max(0f, tuningContentH - tuningViewportH);
            tuningScrollY = Mathf.Clamp(tuningScrollY, 0f, maxScroll);
            tuningContent.Position = new Vector2(0f, -tuningScrollY);
            tuningContent.Size = new Vector2(tuningContent.Size.x, Mathf.Max(tuningViewportH, tuningContentH));

            bool canScroll = maxScroll > 0.5f;
            if (tuningScrollUp != null)
                tuningScrollUp.Enabled = canScroll && tuningScrollY > 0.5f;
            if (tuningScrollDown != null)
                tuningScrollDown.Enabled = canScroll && tuningScrollY < maxScroll - 0.5f;
        }

        void EnsureFocusedTuningVisible()
        {
            if (!IsSliderFocus(focus))
                return;
            Button row;
            if (!sliderRows.TryGetValue(focus, out row) || row == null || !row.Enabled)
                return;

            float rowTop = row.Position.y;
            float rowBot = rowTop + TuningRowH;
            if (rowTop < tuningScrollY)
                tuningScrollY = rowTop;
            else if (rowBot > tuningScrollY + tuningViewportH)
                tuningScrollY = rowBot - tuningViewportH;
            ApplyTuningScrollPositions();
        }

        void LayoutTuningRows()
        {
            float y = 0f;
            for (int i = 0; i < TuningOrder.Length; i++)
            {
                FocusKind kind = TuningOrder[i];
                Button row;
                if (!sliderRows.TryGetValue(kind, out row) || row == null)
                    continue;
                if (!row.Enabled)
                    continue;
                row.Position = new Vector2(2f, y);
                y += TuningRowH;
            }
            tuningContentH = y;
            if (tuningContentH < 0.5f)
                tuningScrollY = 0f;
            ApplyTuningScrollPositions();
            EnsureFocusedTuningVisible();
        }

        #endregion

        #region Focus / Sliders

        static bool IsSliderFocus(FocusKind k)
        {
            return k >= FocusKind.DurBase && k <= FocusKind.MagPer;
        }

        static FocusKind SlotFocus(int slot)
        {
            return (FocusKind)((int)FocusKind.Slot0 + Mathf.Clamp(slot, 0, MaxSlots - 1));
        }

        static bool IsSlotFocus(FocusKind k)
        {
            return k == FocusKind.Slot0 || k == FocusKind.Slot1 || k == FocusKind.Slot2;
        }

        static int SlotIndexFromFocus(FocusKind k)
        {
            return (int)k - (int)FocusKind.Slot0;
        }

        List<FocusKind> BuildFocusOrder()
        {
            var order = new List<FocusKind>
            {
                FocusKind.Name,
                FocusKind.Slot0, FocusKind.Slot1, FocusKind.Slot2,
                FocusKind.Target, FocusKind.Element,
            };

            IEntityEffect template = GetSlotTemplate(focusedSlot);
            if (template != null)
            {
                if (template.Properties.SupportDuration)
                {
                    order.Add(FocusKind.DurBase);
                    order.Add(FocusKind.DurPlus);
                    order.Add(FocusKind.DurPer);
                }
                if (template.Properties.SupportChance)
                {
                    order.Add(FocusKind.ChanceBase);
                    order.Add(FocusKind.ChancePlus);
                    order.Add(FocusKind.ChancePer);
                }
                if (template.Properties.SupportMagnitude)
                {
                    order.Add(FocusKind.MagMin);
                    order.Add(FocusKind.MagMax);
                    order.Add(FocusKind.MagPlusMin);
                    order.Add(FocusKind.MagPlusMax);
                    order.Add(FocusKind.MagPer);
                }
            }
            return order;
        }

        void MoveFocus(int dy, int dx)
        {
            List<FocusKind> order = BuildFocusOrder();
            int idx = order.IndexOf(focus);
            if (idx < 0) idx = 0;

            if (dy != 0)
            {
                idx = (idx + dy + order.Count) % order.Count;
                focus = order[idx];
            }
            else if (dx != 0)
            {
                // Horizontal: jump between left column and first slider when available
                if (focus <= FocusKind.Element && order.Count > 6)
                    focus = order[6];
                else if (IsSliderFocus(focus))
                    focus = SlotFocus(focusedSlot);
            }

            if (IsSlotFocus(focus))
                focusedSlot = SlotIndexFromFocus(focus);
        }

        void ActivateFocused()
        {
            if (focus == FocusKind.Name)
            {
                PromptRename();
                return;
            }
            if (IsSlotFocus(focus))
            {
                OnSlotActivated(SlotIndexFromFocus(focus));
                return;
            }
            if (focus == FocusKind.Target)
            {
                CycleTarget(1);
                return;
            }
            if (focus == FocusKind.Element)
            {
                CycleElement(1);
                return;
            }
        }

        void HandleXAction()
        {
            if (focus == FocusKind.Name)
            {
                PromptRename();
                return;
            }
            if (IsSlotFocus(focus))
            {
                int slot = SlotIndexFromFocus(focus);
                if (SlotFilled(slot))
                    ClearSlot(slot);
                else
                    PromptRename();
                return;
            }
            PromptRename();
        }

        void OnSlotActivated(int slot)
        {
            focusedSlot = Mathf.Clamp(slot, 0, MaxSlots - 1);
            focus = SlotFocus(focusedSlot);
            if (!SlotFilled(focusedSlot))
                OpenPicker();
            RefreshAll();
        }

        void AdjustFocusedSlider(int delta)
        {
            if (!SlotFilled(focusedSlot) || !IsSliderFocus(focus))
                return;

            EffectEntry entry = EffectEntries[focusedSlot];
            EffectSettings s = entry.Settings;

            switch (focus)
            {
                case FocusKind.DurBase: s.DurationBase = Clamp(s.DurationBase + delta, 1, 60); break;
                case FocusKind.DurPlus: s.DurationPlus = Clamp(s.DurationPlus + delta, 1, 60); break;
                case FocusKind.DurPer: s.DurationPerLevel = Clamp(s.DurationPerLevel + delta, 1, 20); break;
                case FocusKind.ChanceBase: s.ChanceBase = Clamp(s.ChanceBase + delta, 1, 100); break;
                case FocusKind.ChancePlus: s.ChancePlus = Clamp(s.ChancePlus + delta, 1, 100); break;
                case FocusKind.ChancePer: s.ChancePerLevel = Clamp(s.ChancePerLevel + delta, 1, 20); break;
                case FocusKind.MagMin:
                    s.MagnitudeBaseMin = Clamp(s.MagnitudeBaseMin + delta, 1, 100);
                    if (s.MagnitudeBaseMin > s.MagnitudeBaseMax) s.MagnitudeBaseMax = s.MagnitudeBaseMin;
                    break;
                case FocusKind.MagMax:
                    s.MagnitudeBaseMax = Clamp(s.MagnitudeBaseMax + delta, 1, 100);
                    if (s.MagnitudeBaseMax < s.MagnitudeBaseMin) s.MagnitudeBaseMin = s.MagnitudeBaseMax;
                    break;
                case FocusKind.MagPlusMin:
                    s.MagnitudePlusMin = Clamp(s.MagnitudePlusMin + delta, 1, 100);
                    if (s.MagnitudePlusMin > s.MagnitudePlusMax) s.MagnitudePlusMax = s.MagnitudePlusMin;
                    break;
                case FocusKind.MagPlusMax:
                    s.MagnitudePlusMax = Clamp(s.MagnitudePlusMax + delta, 1, 100);
                    if (s.MagnitudePlusMax < s.MagnitudePlusMin) s.MagnitudePlusMin = s.MagnitudePlusMax;
                    break;
                case FocusKind.MagPer: s.MagnitudePerLevel = Clamp(s.MagnitudePerLevel + delta, 1, 20); break;
            }

            entry.Settings = s;
            EffectEntries[focusedSlot] = entry;
            RecalcCosts();
            MaybeAutogenName();
        }

        static int Clamp(int v, int min, int max)
        {
            return Mathf.Clamp(v, min, max);
        }

        bool TryBumperStep(int buttonIndex, int delta)
        {
            if (AndroidXboxGamepadAdapter.GetButtonDown(buttonIndex))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(buttonIndex);
                AdjustFocusedSlider(delta);
                bumperHoldNext = Time.unscaledTime + GamepadMenuNavigator.RepeatDelay;
                return true;
            }
            if (AndroidXboxGamepadAdapter.GetButton(buttonIndex) && Time.unscaledTime >= bumperHoldNext)
            {
                AdjustFocusedSlider(delta);
                bumperHoldNext = Time.unscaledTime + GamepadMenuNavigator.RepeatRate;
                return true;
            }
            return false;
        }

        #endregion

        #region Targets / Elements / Slots

        protected override void SetSpellTarget(TargetTypes targetType)
        {
            if ((allowedTargets & targetType) == TargetTypes.None)
                return;
            selectedTarget = targetType;
            RecalcCosts();
            if (modernBuilt) RefreshAll();
        }

        protected override void SetSpellElement(ElementTypes elementType)
        {
            if ((allowedElements & elementType) == ElementTypes.None)
                return;
            selectedElement = elementType;
            MaybeAutogenName();
            if (modernBuilt) RefreshAll();
        }

        protected override void UpdateAllowedButtons()
        {
            UpdateAllowedTargetsAndElements();
        }

        void UpdateAllowedTargetsAndElements()
        {
            if (GetFirstUsedEffectSlotIndex() == -1)
            {
                allowedTargets = EntityEffectBroker.TargetFlags_All;
                allowedElements = EntityEffectBroker.ElementFlags_MagicOnly;
                selectedTarget = TargetTypes.CasterOnly;
                selectedElement = ElementTypes.Magic;
                RecalcCosts();
                return;
            }

            allowedTargets = EntityEffectBroker.TargetFlags_All;
            allowedElements = EntityEffectBroker.ElementFlags_MagicOnly;
            EffectEntry[] slots = EffectEntries;
            for (int i = 0; i < MaxSlots; i++)
            {
                if (string.IsNullOrEmpty(slots[i].Key))
                    continue;
                IEntityEffect template = GameManager.Instance.EntityEffectBroker.GetEffectTemplate(slots[i].Key);
                if (template == null)
                    continue;
                allowedTargets &= template.Properties.AllowedTargets;
                allowedElements |= template.Properties.AllowedElements;
            }

            if ((allowedTargets & selectedTarget) == TargetTypes.None)
                SelectFirstAllowedTargetTypeModern();
            if ((allowedElements & selectedElement) == ElementTypes.None)
                SelectFirstAllowedElementTypeModern();

            RecalcCosts();
        }

        void SelectFirstAllowedTargetTypeModern()
        {
            for (int i = 0; i < TargetCycle.Length; i++)
            {
                if ((allowedTargets & TargetCycle[i]) == TargetCycle[i])
                {
                    selectedTarget = TargetCycle[i];
                    return;
                }
            }
        }

        void SelectFirstAllowedElementTypeModern()
        {
            for (int i = 0; i < Elements.Length; i++)
            {
                if ((allowedElements & Elements[i]) == Elements[i])
                {
                    selectedElement = Elements[i];
                    return;
                }
            }
        }

        void CycleTarget(int dir)
        {
            int idx = Array.IndexOf(TargetCycle, selectedTarget);
            if (idx < 0) idx = 0;
            for (int step = 0; step < TargetCycle.Length; step++)
            {
                idx = (idx + dir + TargetCycle.Length) % TargetCycle.Length;
                if ((allowedTargets & TargetCycle[idx]) == TargetCycle[idx])
                {
                    SetSpellTarget(TargetCycle[idx]);
                    return;
                }
            }
        }

        void CycleElement(int dir)
        {
            int idx = Array.IndexOf(Elements, selectedElement);
            if (idx < 0) idx = 0;
            for (int step = 0; step < Elements.Length; step++)
            {
                idx = (idx + dir + Elements.Length) % Elements.Length;
                if ((allowedElements & Elements[idx]) == Elements[idx])
                {
                    SetSpellElement(Elements[idx]);
                    return;
                }
            }
        }

        bool SlotFilled(int slot)
        {
            EffectEntry[] slots = EffectEntries;
            return slots != null && slot >= 0 && slot < slots.Length && !string.IsNullOrEmpty(slots[slot].Key);
        }

        IEntityEffect GetSlotTemplate(int slot)
        {
            if (!SlotFilled(slot))
                return null;
            EntityEffectBroker broker = GameManager.Instance.EntityEffectBroker;
            if (broker == null || !broker.HasEffectTemplate(EffectEntries[slot].Key))
                return null;
            return broker.GetEffectTemplate(EffectEntries[slot].Key);
        }

        void ClearSlot(int slot)
        {
            if (!SlotFilled(slot))
                return;
            EffectEntries[slot] = new EffectEntry();
            UpdateAllowedTargetsAndElements();
            MaybeAutogenName();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            RefreshAll();
        }

        protected override void SetIcon(SpellIcon icon)
        {
            if (string.IsNullOrEmpty(icon.key) || !DaggerfallUI.Instance.SpellIconCollection.HasPack(icon.key))
            {
                icon.key = string.Empty;
                icon.index = icon.index % DaggerfallUI.Instance.SpellIconCollection.SpellIconCount;
            }
            selectedIcon = icon;
        }

        protected override void SetStatusLabels()
        {
            // Costs refreshed via RefreshHeaderPills in modern UI
            RecalcCosts();
            if (modernBuilt)
                RefreshHeaderPills();
        }

        #endregion

        #region Effect Picker

        void CacheSpellmakerEffects()
        {
            allSpellmakerEffects.Clear();
            EntityEffectBroker broker = GameManager.Instance.EntityEffectBroker;
            if (broker == null)
                return;

            string[] groups = broker.GetGroupNames(true, MagicCraftingStations.SpellMaker);
            for (int g = 0; g < groups.Length; g++)
            {
                List<IEntityEffect> templates = broker.GetEffectTemplates(groups[g], MagicCraftingStations.SpellMaker);
                for (int i = 0; i < templates.Count; i++)
                {
                    if (templates[i] != null)
                        allSpellmakerEffects.Add(templates[i]);
                }
            }
        }

        void OpenPicker()
        {
            if (GetFirstFreeEffectSlotIndex() == -1 && !SlotFilled(focusedSlot))
            {
                DaggerfallUI.MessageBox(1707);
                return;
            }
            // Prefer empty slot when opening from empty; keep focusedSlot
            if (SlotFilled(focusedSlot))
            {
                int free = GetFirstFreeEffectSlotIndex();
                if (free == -1)
                {
                    DaggerfallUI.MessageBox(1707);
                    return;
                }
                focusedSlot = free;
                focus = SlotFocus(focusedSlot);
            }

            mode = UiMode.Picker;
            pickerPanel.Enabled = true;
            RebuildPickerList();
            RefreshPrompt();
        }

        void ClosePicker()
        {
            mode = UiMode.Main;
            pickerPanel.Enabled = false;
            RefreshPrompt();
            RefreshAll();
        }

        void RebuildPickerList()
        {
            pickerEffects.Clear();
            DFCareer.MagicSkills school = SchoolOrder[Mathf.Clamp(schoolIndex, 0, SchoolOrder.Length - 1)];
            for (int i = 0; i < allSpellmakerEffects.Count; i++)
            {
                IEntityEffect e = allSpellmakerEffects[i];
                if (e.Properties.MagicSkill == school)
                    pickerEffects.Add(e);
            }
            pickerEffects.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));
            pickerFocus = 0;
            pickerScroll = 0;
            if (pickerHeader != null)
            {
                pickerHeader.Text = IsTouchUi()
                    ? string.Format("Add Effect - {0}", SchoolName(school))
                    : string.Format("Add Effect - {0}  (LB/RB)", SchoolName(school));
            }
            RefreshPickerList();
        }

        void ScrollPicker(int delta)
        {
            int maxScroll = Mathf.Max(0, pickerEffects.Count - VisiblePickerRows);
            if (maxScroll <= 0)
                return;
            pickerScroll = Mathf.Clamp(pickerScroll + delta, 0, maxScroll);
            if (pickerFocus < pickerScroll)
                pickerFocus = pickerScroll;
            if (pickerFocus >= pickerScroll + VisiblePickerRows)
                pickerFocus = Mathf.Min(pickerEffects.Count - 1, pickerScroll + VisiblePickerRows - 1);
            RefreshPickerList();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        void EnsurePickerVisible()
        {
            if (pickerFocus < pickerScroll)
                pickerScroll = pickerFocus;
            if (pickerFocus >= pickerScroll + VisiblePickerRows)
                pickerScroll = pickerFocus - VisiblePickerRows + 1;
            pickerScroll = Mathf.Clamp(pickerScroll, 0, Mathf.Max(0, pickerEffects.Count - VisiblePickerRows));
        }

        void RefreshPickerList()
        {
            for (int i = 0; i < VisiblePickerRows; i++)
            {
                int idx = pickerScroll + i;
                if (idx < 0 || idx >= pickerEffects.Count)
                {
                    pickerRows[i].Enabled = false;
                    continue;
                }
                pickerRows[i].Enabled = true;
                bool selected = idx == pickerFocus;
                pickerRows[i].BackgroundColor = selected ? ModernMenuStyle.FocusFill : Color.clear;
                pickerRowLabels[i].Text = pickerEffects[idx].DisplayName ?? "Spell Effect";
                pickerRowLabels[i].TextColor = selected ? ModernMenuStyle.FocusGold : ModernMenuStyle.BodyText;
            }

            bool canScroll = pickerEffects.Count > VisiblePickerRows;
            if (pickerScrollUpBtn != null)
                pickerScrollUpBtn.Enabled = canScroll && pickerScroll > 0;
            if (pickerScrollDownBtn != null)
                pickerScrollDownBtn.Enabled = canScroll && pickerScroll + VisiblePickerRows < pickerEffects.Count;

            if (pickerDescLabel != null)
            {
                if (pickerFocus >= 0 && pickerFocus < pickerEffects.Count)
                    pickerDescLabel.Text = DescribeEffect(pickerEffects[pickerFocus]);
                else
                    pickerDescLabel.Text = "No effects in this school.";
            }
        }

        void ConfirmPickerSelection()
        {
            if (pickerFocus < 0 || pickerFocus >= pickerEffects.Count)
                return;
            AddEffectToSlot(focusedSlot, pickerEffects[pickerFocus]);
            ClosePicker();
        }

        void AddEffectToSlot(int slot, IEntityEffect template)
        {
            if (template == null)
                return;
            slot = Mathf.Clamp(slot, 0, MaxSlots - 1);

            EffectEntry entry = new EffectEntry(template.Key, BaseEntityEffect.DefaultEffectSettings());
            EffectEntries[slot] = entry;
            focusedSlot = slot;
            focus = SlotFocus(slot);
            UpdateAllowedTargetsAndElements();
            MaybeAutogenName();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            RefreshAll();
        }

        protected override void AddAndEditSlot(IEntityEffect effectTemplate)
        {
            int slot = GetFirstFreeEffectSlotIndex();
            if (slot < 0)
                return;
            AddEffectToSlot(slot, effectTemplate);
        }

        #endregion

        #region Naming / Costs / Preview

        void MaybeAutogenName()
        {
            if (nameManuallySet)
                return;
            string generated = GenerateSpellName();
            SetSpellName(generated, markManual: false);
        }

        void SetSpellName(string name, bool markManual)
        {
            if (markManual)
                nameManuallySet = true;
            if (spellNameLabel != null)
                spellNameLabel.Text = name ?? string.Empty;
            if (nameLabel != null)
                nameLabel.Text = string.IsNullOrEmpty(name) ? "New Spell" : name;
        }

        string GenerateSpellName()
        {
            IEntityEffect primary = null;
            for (int i = 0; i < MaxSlots; i++)
            {
                primary = GetSlotTemplate(i);
                if (primary != null)
                    break;
            }
            if (primary == null)
                return "New Spell";

            string elementWord = ElementAdjective(selectedElement);
            string effectWord = primary.DisplayName ?? primary.GroupName ?? "Spell";

            // Evocative composites for common cases
            string key = primary.Key ?? string.Empty;
            if (key.StartsWith("Damage-Health", StringComparison.OrdinalIgnoreCase))
            {
                if (selectedElement == ElementTypes.Fire) return "Arcane Fireball";
                if (selectedElement == ElementTypes.Cold) return "Frostbite";
                if (selectedElement == ElementTypes.Shock) return "Thunderbolt";
                if (selectedElement == ElementTypes.Poison) return "Venom Dart";
                return "Arcane Bolt";
            }
            if (key.IndexOf("Shield", StringComparison.OrdinalIgnoreCase) >= 0
                || key.IndexOf("Resist", StringComparison.OrdinalIgnoreCase) >= 0
                || key.IndexOf("Ward", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return string.Format("{0} Ward", elementWord);
            }
            if (key.StartsWith("Heal", StringComparison.OrdinalIgnoreCase)
                || key.IndexOf("Regenerate", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return selectedElement == ElementTypes.Magic ? "Shadow Mending" : string.Format("{0} Mending", elementWord);
            }
            if (key.IndexOf("Invisibility", StringComparison.OrdinalIgnoreCase) >= 0
                || key.IndexOf("Shadow", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Veil of Shadows";
            }

            // Default: "Element EffectName"
            if (effectWord.IndexOf(elementWord, StringComparison.OrdinalIgnoreCase) >= 0)
                return effectWord;
            return string.Format("{0} {1}", elementWord, effectWord);
        }

        static string ElementAdjective(ElementTypes e)
        {
            switch (e)
            {
                case ElementTypes.Fire: return "Fire";
                case ElementTypes.Cold: return "Frost";
                case ElementTypes.Shock: return "Storm";
                case ElementTypes.Poison: return "Venom";
                default: return "Arcane";
            }
        }

        void PromptRename()
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            DaggerfallInputMessageBox mb = new DaggerfallInputMessageBox(uiManager, this);
            mb.TextBox.Text = spellNameLabel != null ? spellNameLabel.Text : string.Empty;
            mb.SetTextBoxLabel(TextManager.Instance.GetLocalizedText("enterSpellName") + " ");
            mb.OnGotUserInput += (sender, input) =>
            {
                SetSpellName(input ?? string.Empty, markManual: true);
                RefreshAll();
            };
            mb.Show();
        }

        protected override void EnterName_OnGotUserInput(DaggerfallInputMessageBox sender, string input)
        {
            SetSpellName(input ?? string.Empty, markManual: true);
            RefreshAll();
        }

        void RecalcCosts()
        {
            liveGoldCost = 0;
            liveMpCost = 0;
            if (CountUsedEffectSlots() == 0)
                return;
            try
            {
                (liveGoldCost, liveMpCost) = FormulaHelper.CalculateTotalEffectCosts(EffectEntries, selectedTarget);
            }
            catch
            {
                liveGoldCost = 0;
                liveMpCost = 0;
            }
        }

        string BuildPreviewSummary()
        {
            if (CountUsedEffectSlots() == 0)
                return "Add an effect to begin crafting.";

            PlayerEntity player = GameManager.Instance.PlayerEntity;
            int level = player != null ? player.Level : 1;
            var sb = new StringBuilder();

            for (int i = 0; i < MaxSlots; i++)
            {
                IEntityEffect template = GetSlotTemplate(i);
                if (template == null)
                    continue;

                EffectSettings s = EffectEntries[i].Settings;
                string name = template.DisplayName ?? "Spell Effect";
                List<string> bits = new List<string>();

                if (template.Properties.SupportMagnitude)
                {
                    int mult = s.MagnitudePerLevel > 0 ? (int)Mathf.Floor(level / (float)s.MagnitudePerLevel) : 0;
                    int min = s.MagnitudeBaseMin + s.MagnitudePlusMin * mult;
                    int max = s.MagnitudeBaseMax + s.MagnitudePlusMax * mult;
                    bits.Add(string.Format("{0}-{1} {2}", min, max, FormatElement(selectedElement)));
                }
                if (template.Properties.SupportDuration)
                {
                    int mult = s.DurationPerLevel > 0 ? (int)Mathf.Floor(level / (float)s.DurationPerLevel) : 0;
                    int rounds = s.DurationBase + s.DurationPlus * mult;
                    bits.Add(string.Format("{0} rounds", rounds));
                }
                if (template.Properties.SupportChance)
                {
                    int mult = s.ChancePerLevel > 0 ? (int)Mathf.Floor(level / (float)s.ChancePerLevel) : 0;
                    int chance = s.ChanceBase + s.ChancePlus * mult;
                    bits.Add(string.Format("{0}% chance", chance));
                }

                if (sb.Length > 0)
                    sb.Append(" | ");
                sb.Append(name);
                if (bits.Count > 0)
                    sb.Append(": ").Append(string.Join(", ", bits.ToArray()));
            }

            return sb.ToString();
        }

        static string TargetNote(TargetTypes t)
        {
            switch (t)
            {
                case TargetTypes.CasterOnly: return "Caster Only - affects you";
                case TargetTypes.ByTouch: return "Touch - melee range";
                case TargetTypes.SingleTargetAtRange: return "Single Target - hits one foe at range";
                case TargetTypes.AreaAroundCaster: return "Area Around Caster - hits nearby foes";
                case TargetTypes.AreaAtRange: return "Area at Range - explodes on impact";
                default: return "Choose who this spell affects";
            }
        }

        static string ElementNote(ElementTypes e)
        {
            switch (e)
            {
                case ElementTypes.Fire: return "Fire - burns foes";
                case ElementTypes.Cold: return "Frost - chills foes";
                case ElementTypes.Shock: return "Shock - zaps foes";
                case ElementTypes.Poison: return "Poison - toxic damage";
                case ElementTypes.Magic: return "Magic - pure arcane";
                default: return "Choose the spell element";
            }
        }

        static string DescribeEffect(IEntityEffect effect)
        {
            if (effect == null)
                return "Select an effect to see what it does.";

            string key = effect.Key ?? string.Empty;
            string group = effect.GroupName ?? string.Empty;
            string display = effect.DisplayName ?? string.Empty;
            string hay = (key + " " + group + " " + display);

            if (HasToken(hay, "ContinuousDamage") || HasToken(hay, "Continuous Damage"))
                return "Deals damage over several rounds.";
            if (HasToken(hay, "Damage"))
                return "Deals instant damage to the target.";
            if (HasToken(hay, "Drain"))
                return "Temporarily lowers an attribute or pool.";
            if (HasToken(hay, "Transfer"))
                return "Steals health or attributes from the target.";
            if (HasToken(hay, "Disintegrate"))
                return "Destroys the target if the spell takes hold.";
            if (HasToken(hay, "Heal") || HasToken(hay, "Restore"))
                return "Restores lost health, attributes, or fatigue.";
            if (HasToken(hay, "Regenerate"))
                return "Slowly restores health over time.";
            if (HasToken(hay, "Cure"))
                return "Removes poison, disease, or paralysis.";
            if (HasToken(hay, "Fortify"))
                return "Temporarily raises an attribute.";
            if (HasToken(hay, "FreeAction") || HasToken(hay, "Free Action"))
                return "Protects against paralysis.";
            if (HasToken(hay, "SpellAbsorption") || HasToken(hay, "Spell Absorption") || HasToken(hay, "Absorption"))
                return "Chance to absorb hostile spells as magicka.";
            if (HasToken(hay, "SpellReflection") || HasToken(hay, "Spell Reflection") || HasToken(hay, "Reflection"))
                return "Chance to bounce spells back at the caster.";
            if (HasToken(hay, "SpellResistance") || HasToken(hay, "Spell Resistance"))
                return "Chance to ignore hostile spells.";
            if (HasToken(hay, "ElementalResistance") || HasToken(hay, "Resistance") || HasToken(hay, "Resist"))
                return "Reduces damage from an element.";
            if (HasToken(hay, "Shield"))
                return "Absorbs incoming physical damage.";
            if (HasToken(hay, "Levitate"))
                return "Lets you fly freely for a time.";
            if (HasToken(hay, "WaterWalking") || HasToken(hay, "Water Walking"))
                return "Lets you walk on water.";
            if (HasToken(hay, "WaterBreathing") || HasToken(hay, "Water Breathing"))
                return "Lets you breathe underwater.";
            if (HasToken(hay, "Slowfall"))
                return "Slows your fall from heights.";
            if (HasToken(hay, "Jumping"))
                return "Increases jump height.";
            if (HasToken(hay, "Climbing"))
                return "Improves climbing on walls.";
            if (HasToken(hay, "Paralyze"))
                return "Freezes the target in place.";
            if (HasToken(hay, "Invisibility"))
                return "Makes you unseen by foes.";
            if (HasToken(hay, "Chameleon"))
                return "Makes you harder to notice.";
            if (HasToken(hay, "Shadow"))
                return "Hides you in darkness.";
            if (HasToken(hay, "Light"))
                return "Creates a light around you.";
            if (HasToken(hay, "Open"))
                return "Unlocks doors and containers.";
            if (HasToken(hay, "Lock"))
                return "Locks a door or container.";
            if (HasToken(hay, "Recall"))
                return "Returns you to a marked place.";
            if (HasToken(hay, "Teleport"))
                return "Marks a spot or returns you to it.";
            if (HasToken(hay, "Silence"))
                return "Stops the target from casting.";
            if (HasToken(hay, "Sleep"))
                return "Puts the target to sleep.";
            if (HasToken(hay, "Pacify") || HasToken(hay, "Calm"))
                return "Calms a type of creature so it ignores you.";
            if (HasToken(hay, "Charm"))
                return "Makes a humanoid friendlier.";
            if (HasToken(hay, "Frenzy"))
                return "Enrages the target into attacking.";
            if (HasToken(hay, "Dispel"))
                return "Dispels magic, undead, or daedra.";
            if (HasToken(hay, "Detect"))
                return "Reveals enemies, magic, or treasure nearby.";
            if (HasToken(hay, "Identify"))
                return "Identifies a magic item you hold.";
            if (HasToken(hay, "SoulTrap") || HasToken(hay, "Soul Trap"))
                return "Traps a soul in a soul gem.";
            if (HasToken(hay, "CreateItem") || HasToken(hay, "Create Item"))
                return "Creates a temporary item.";
            if (HasToken(hay, "Comprehend"))
                return "Lets you understand other tongues.";

            switch (effect.Properties.MagicSkill)
            {
                case DFCareer.MagicSkills.Destruction:
                    return "A Destruction effect that harms a foe.";
                case DFCareer.MagicSkills.Restoration:
                    return "A Restoration effect that mends or wards.";
                case DFCareer.MagicSkills.Alteration:
                    return "An Alteration effect that changes the body or world.";
                case DFCareer.MagicSkills.Illusion:
                    return "An Illusion effect that tricks the senses.";
                case DFCareer.MagicSkills.Mysticism:
                    return "A Mysticism effect that bends magic itself.";
                case DFCareer.MagicSkills.Thaumaturgy:
                    return "A Thaumaturgy effect that aids travel or awareness.";
                default:
                    return "A spell effect you can add and then tune.";
            }
        }

        static bool HasToken(string hay, string token)
        {
            return !string.IsNullOrEmpty(hay)
                && hay.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        #endregion

        #region Craft / Buy

        void CraftSpell()
        {
            const int notEnoughGold = 1702;
            const int noSpellBook = 1703;
            const int youMustChooseAName = 1704;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            PlayerEntity player = GameManager.Instance.PlayerEntity;
            if (player == null)
                return;

            if (!player.Items.Contains(ItemGroups.MiscItems, (int)MiscItems.Spellbook))
            {
                DaggerfallUI.MessageBox(noSpellBook);
                return;
            }

            List<EffectEntry> effects = GetEffectEntries();
            if (effects.Count == 0)
            {
                DaggerfallUI.MessageBox(TextManager.Instance.GetLocalizedText("noEffectsError"));
                return;
            }

            RecalcCosts();
            int moneyAvailable = player.GetGoldAmount();
            if (moneyAvailable < liveGoldCost)
            {
                DaggerfallUI.MessageBox(notEnoughGold);
                return;
            }

            if (spellNameLabel == null || string.IsNullOrEmpty(spellNameLabel.Text))
            {
                // Auto-name before failing -- controller players shouldn't be blocked
                MaybeAutogenName();
                if (string.IsNullOrEmpty(spellNameLabel.Text))
                {
                    DaggerfallUI.MessageBox(youMustChooseAName);
                    return;
                }
            }

            player.DeductGoldAmount(liveGoldCost);

            EffectBundleSettings spell = new EffectBundleSettings();
            spell.Version = EntityEffectBroker.CurrentSpellVersion;
            spell.BundleType = BundleTypes.Spell;
            spell.TargetType = selectedTarget;
            spell.ElementType = selectedElement;
            spell.Name = spellNameLabel.Text;
            spell.IconIndex = selectedIcon.index;
            spell.Icon = selectedIcon;
            spell.Effects = effects.ToArray();

            player.AddSpell(spell);
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ParchmentScratching);

            EffectBundleSettings[] spells = player.GetSpells();
            craftedSpellIndex = spells != null ? spells.Length - 1 : -1;
            craftedSpellName = spell.Name;

            if (ModernQuestToast.Instance != null)
                ModernQuestToast.Show(string.Format("Inscribed: {0}", craftedSpellName), 3.2f);
            else
                DaggerfallUI.AddHUDText(string.Format("Inscribed: {0}", craftedSpellName));

            mode = UiMode.PostCraft;
            pickerPanel.Enabled = false;
            postCraftPanel.Enabled = true;
            if (postCraftLabel != null)
                postCraftLabel.Text = string.Format("'{0}' added to your spellbook.", craftedSpellName);
            if (postCraftHint != null)
            {
                postCraftHint.Text = IsTouchUi()
                    ? "Equip for quick-cast, or pin to the radial wheel."
                    : "Equip for LB quick-cast, or pin to the radial wheel.";
            }
            RefreshPrompt();
        }

        void FinishPostCraft(bool equip, bool pin)
        {
            postCraftPanel.Enabled = false;
            mode = UiMode.Main;

            if (craftedSpellIndex >= 0)
            {
                EffectBundleSettings[] spells = GameManager.Instance.PlayerEntity.GetSpells();
                if (spells != null && craftedSpellIndex < spells.Length)
                {
                    EffectBundleSettings settings = spells[craftedSpellIndex];
                    if (equip)
                    {
                        EntityEffectManager effects = GameManager.Instance.PlayerEffectManager;
                        if (effects != null)
                        {
                            effects.SetEquippedSpellFromSettings(settings);
                            effects.SetReadySpell(new EntityEffectBundle(settings, GameManager.Instance.PlayerEntityBehaviour), false);
                        }
                    }
                    if (pin && RadialWheelController.Instance != null)
                    {
                        int slot;
                        if (RadialWheelController.Instance.PinSpell(craftedSpellIndex, out slot))
                        {
                            string msg = string.Format("Pinned '{0}' to wheel slot {1}", settings.Name, slot + 1);
                            if (ModernQuestToast.Instance != null)
                                ModernQuestToast.Show(msg, 3.2f);
                            else
                                DaggerfallUI.AddHUDText(msg);
                        }
                    }
                    else if (equip)
                    {
                        string msg = string.Format("Equipped: {0}", settings.Name);
                        if (ModernQuestToast.Instance != null)
                            ModernQuestToast.Show(msg, 3.2f);
                    }
                }
            }

            ResetModernDefaults();
            if (equip || pin)
            {
                CloseModern();
            }
            else
            {
                RefreshAll();
            }
        }

        void CloseModern()
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            CloseWindow();
        }

        #endregion

        #region Refresh / Format

        void RefreshAll()
        {
            if (!modernBuilt)
                return;
            RecalcCosts();
            RefreshHeaderPills();
            RefreshSlots();
            RefreshTargetElement();
            RefreshTuning();
            RefreshPreview();
            RefreshFocusVisuals();
            RefreshPrompt();
        }

        void RefreshHeaderPills()
        {
            if (nameLabel != null && spellNameLabel != null)
                nameLabel.Text = string.IsNullOrEmpty(spellNameLabel.Text) ? "New Spell" : spellNameLabel.Text;

            if (mpPill != null)
                mpPill.Text = string.Format("{0} MP", liveMpCost);

            PlayerEntity player = GameManager.Instance.PlayerEntity;
            int gold = player != null ? player.GetGoldAmount() : 0;
            bool canAfford = gold >= liveGoldCost;

            if (goldPill != null)
            {
                goldPill.Text = string.Format("{0} gp", liveGoldCost);
                goldPill.TextColor = canAfford || liveGoldCost == 0 ? ModernMenuStyle.GoldSoft : ModernMenuStyle.Crimson;
            }
            if (goldOwnedLabel != null)
            {
                goldOwnedLabel.Text = string.Format("Gold: {0}", gold);
                goldOwnedLabel.TextColor = canAfford || liveGoldCost == 0 ? ModernMenuStyle.MutedText : ModernMenuStyle.Crimson;
            }
        }

        void RefreshSlots()
        {
            for (int i = 0; i < MaxSlots; i++)
            {
                IEntityEffect template = GetSlotTemplate(i);
                FocusKind slotFocus = SlotFocus(i);
                slotButtons[i].BackgroundColor = (focus == slotFocus) ? ModernMenuStyle.FocusFill : Color.clear;

                if (slotRemoveButtons[i] != null)
                    slotRemoveButtons[i].Enabled = template != null && mode == UiMode.Main;

                if (template == null)
                {
                    slotNameLabels[i].Text = string.Format("Slot {0}: + Add Effect", i + 1);
                    slotNameLabels[i].TextColor = focus == slotFocus ? ModernMenuStyle.FocusGold : ModernMenuStyle.MutedText;
                    slotNameLabels[i].MaxWidth = (int)(slotButtons[i].Size.x - 8f);
                    slotMetaLabels[i].Text = string.Empty;
                    continue;
                }

                int shareMp = 0;
                try
                {
                    int _;
                    (_, shareMp) = FormulaHelper.CalculateEffectCosts(EffectEntries[i]);
                }
                catch { }

                slotNameLabels[i].Text = template.DisplayName ?? "Spell Effect";
                slotNameLabels[i].TextColor = focus == slotFocus ? ModernMenuStyle.FocusGold : ModernMenuStyle.BodyText;
                slotNameLabels[i].MaxWidth = (int)(slotButtons[i].Size.x - 50f);
                slotMetaLabels[i].Text = string.Format("{0} MP", shareMp);
                slotMetaLabels[i].TextColor = ModernMenuStyle.MutedText;
            }
        }

        void RefreshTargetElement()
        {
            if (targetLabel != null)
            {
                targetLabel.Text = string.Format("Target: < {0} >", FormatTarget(selectedTarget));
                targetLabel.TextColor = focus == FocusKind.Target ? ModernMenuStyle.FocusGold : ModernMenuStyle.BodyText;
            }
            if (elementLabel != null)
            {
                elementLabel.Text = string.Format("Element: < {0} >", FormatElement(selectedElement));
                elementLabel.TextColor = focus == FocusKind.Element ? ModernMenuStyle.FocusGold : ModernMenuStyle.BodyText;
            }
            if (sliderRows.ContainsKey(FocusKind.Target))
                sliderRows[FocusKind.Target].BackgroundColor = focus == FocusKind.Target ? ModernMenuStyle.FocusFill : Color.clear;
            if (sliderRows.ContainsKey(FocusKind.Element))
                sliderRows[FocusKind.Element].BackgroundColor = focus == FocusKind.Element ? ModernMenuStyle.FocusFill : Color.clear;
        }

        void RefreshTuning()
        {
            IEntityEffect template = GetSlotTemplate(focusedSlot);
            if (tuningHeader != null)
            {
                tuningHeader.Text = template != null
                    ? string.Format("Tuning: {0}", template.DisplayName ?? "Spell Effect")
                    : "Select a slot to tune";
            }

            EffectSettings s = template != null ? EffectEntries[focusedSlot].Settings : BaseEntityEffect.DefaultEffectSettings();
            bool hasDur = template != null && template.Properties.SupportDuration;
            bool hasChance = template != null && template.Properties.SupportChance;
            bool hasMag = template != null && template.Properties.SupportMagnitude;

            SetSlider(FocusKind.DurBase, hasDur, s.DurationBase);
            SetSlider(FocusKind.DurPlus, hasDur, s.DurationPlus);
            SetSlider(FocusKind.DurPer, hasDur, s.DurationPerLevel);
            SetSlider(FocusKind.ChanceBase, hasChance, s.ChanceBase);
            SetSlider(FocusKind.ChancePlus, hasChance, s.ChancePlus);
            SetSlider(FocusKind.ChancePer, hasChance, s.ChancePerLevel);
            SetSlider(FocusKind.MagMin, hasMag, s.MagnitudeBaseMin);
            SetSlider(FocusKind.MagMax, hasMag, s.MagnitudeBaseMax);
            SetSlider(FocusKind.MagPlusMin, hasMag, s.MagnitudePlusMin);
            SetSlider(FocusKind.MagPlusMax, hasMag, s.MagnitudePlusMax);
            SetSlider(FocusKind.MagPer, hasMag, s.MagnitudePerLevel);
            LayoutTuningRows();
        }

        void SetSlider(FocusKind kind, bool enabled, int value)
        {
            Button row;
            if (!sliderRows.TryGetValue(kind, out row) || row == null)
                return;
            row.Enabled = enabled;
            if (!enabled)
                return;
            row.BackgroundColor = focus == kind ? ModernMenuStyle.FocusFill : Color.clear;
            TextLabel title;
            if (sliderTitleLabels.TryGetValue(kind, out title) && title != null)
            {
                title.Text = SliderTitle(kind);
                title.TextColor = focus == kind ? ModernMenuStyle.FocusGold : ModernMenuStyle.MutedText;
            }
            TextLabel val;
            if (sliderValueLabels.TryGetValue(kind, out val) && val != null)
            {
                val.Text = value.ToString();
                val.TextColor = focus == kind ? ModernMenuStyle.FocusGold : ModernMenuStyle.BodyText;
                val.TextScale = BodyScale;
                float valueX = row.Size.x - val.TextWidth - 4f;
                val.Position = new Vector2(Mathf.Max(70f, valueX), 1f);
            }
        }

        void RefreshPreview()
        {
            PlayerEntity player = GameManager.Instance.PlayerEntity;
            int gold = player != null ? player.GetGoldAmount() : 0;

            if (previewSummary != null)
                previewSummary.Text = BuildPreviewSummary();
            if (previewTargetNote != null)
                previewTargetNote.Text = TargetNote(selectedTarget);
            if (previewElementNote != null)
                previewElementNote.Text = ElementNote(selectedElement);
            if (previewGold != null)
                previewGold.Text = string.Format("Gold Cost {0} / Your Gold {1}", liveGoldCost, gold);
            if (previewMp != null)
                previewMp.Text = string.Format("MP Cost {0}", liveMpCost);
        }

        void RefreshFocusVisuals()
        {
            if (nameBtn != null)
            {
                nameBtn.BackgroundColor = focus == FocusKind.Name
                    ? ModernMenuStyle.FocusFill
                    : new Color(0.05f, 0.06f, 0.09f, 0.75f);
            }
            if (nameLabel != null)
                nameLabel.TextColor = focus == FocusKind.Name ? ModernMenuStyle.FocusGold : ModernMenuStyle.GoldSoft;
        }

        void RefreshPrompt()
        {
            if (promptLabel == null)
                return;

            bool overlayOpen = mode != UiMode.Main;
            bool touch = IsTouchUi();

            if (closeTouch != null)
                closeTouch.Enabled = !overlayOpen && touch;
            if (closeTopTouch != null)
                closeTopTouch.Enabled = !overlayOpen && touch;
            if (craftTouch != null)
                craftTouch.Enabled = !overlayOpen && touch;
            for (int i = 0; i < MaxSlots; i++)
            {
                if (slotRemoveButtons[i] != null)
                    slotRemoveButtons[i].Enabled = !overlayOpen && SlotFilled(i);
            }

            if (postEquipBtn != null)
                postEquipBtn.Label.Text = touch ? "Equip" : "Equip [A]";
            if (postPinBtn != null)
            {
                postPinBtn.Label.Text = touch ? "Pin Quick Cast" : "Pin [Y]";
                postPinBtn.Size = new Vector2(touch ? 100f : 70f, postPinBtn.Size.y);
            }
            if (postDoneBtn != null)
            {
                float pinRight = postPinBtn != null ? postPinBtn.Position.x + postPinBtn.Size.x + 4f : 154f;
                postDoneBtn.Position = new Vector2(pinRight, postDoneBtn.Position.y);
            }

            if (mode == UiMode.Picker)
            {
                promptLabel.Text = ModernMenuStyle.GamepadPrompt(
                    "A Add  -  LB/RB School  -  B Cancel",
                    "Tap effect  -  ^/v Scroll  -  Back");
                return;
            }
            if (mode == UiMode.PostCraft)
            {
                promptLabel.Text = ModernMenuStyle.GamepadPrompt(
                    "A Equip  -  Y Pin Wheel  -  B Done",
                    "Equip  -  Pin  -  Done");
                return;
            }

            promptLabel.Text = ModernMenuStyle.GamepadPrompt(
                "A Select/Add  -  Y Craft  -  X Remove  -  B Close  -  Stick Scroll",
                "Tap slot  -  Drag tune  -  Craft  -  Close");
        }

        static string SliderTitle(FocusKind kind)
        {
            switch (kind)
            {
                case FocusKind.DurBase: return "Base Duration";
                case FocusKind.DurPlus: return "Duration Bonus";
                case FocusKind.DurPer: return "Duration / Lvl";
                case FocusKind.ChanceBase: return "Base Chance";
                case FocusKind.ChancePlus: return "Chance Bonus";
                case FocusKind.ChancePer: return "Chance / Lvl";
                case FocusKind.MagMin: return "Base Min Power";
                case FocusKind.MagMax: return "Base Max Power";
                case FocusKind.MagPlusMin: return "Bonus Min Power";
                case FocusKind.MagPlusMax: return "Bonus Max Power";
                case FocusKind.MagPer: return "Power / Lvl";
                default: return kind.ToString();
            }
        }

        static string SchoolName(DFCareer.MagicSkills skill)
        {
            switch (skill)
            {
                case DFCareer.MagicSkills.Destruction: return "Destruction";
                case DFCareer.MagicSkills.Restoration: return "Restoration";
                case DFCareer.MagicSkills.Alteration: return "Alteration";
                case DFCareer.MagicSkills.Illusion: return "Illusion";
                case DFCareer.MagicSkills.Mysticism: return "Mysticism";
                case DFCareer.MagicSkills.Thaumaturgy: return "Thaumaturgy";
                default: return "Magic";
            }
        }

        static string FormatTarget(TargetTypes t)
        {
            switch (t)
            {
                case TargetTypes.CasterOnly: return "Self";
                case TargetTypes.ByTouch: return "Touch";
                case TargetTypes.SingleTargetAtRange: return "Target at Range";
                case TargetTypes.AreaAroundCaster: return "Area Around Caster";
                case TargetTypes.AreaAtRange: return "Area at Range";
                default: return t.ToString();
            }
        }

        static string FormatElement(ElementTypes e)
        {
            switch (e)
            {
                case ElementTypes.Fire: return "Fire";
                case ElementTypes.Cold: return "Frost";
                case ElementTypes.Shock: return "Shock";
                case ElementTypes.Poison: return "Poison";
                case ElementTypes.Magic: return "Magic";
                default: return e.ToString();
            }
        }

        #endregion
    }
}
