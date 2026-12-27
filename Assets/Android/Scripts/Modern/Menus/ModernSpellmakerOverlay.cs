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
        const int VisiblePickerRows = 8;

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

        Panel card;
        Panel leftCol;
        Panel rightCol;
        Panel promptBar;
        Panel pickerPanel;
        Panel postCraftPanel;

        Button nameBtn;
        TextLabel nameLabel;
        TextLabel mpPill;
        TextLabel goldPill;
        TextLabel goldOwnedLabel;
        TextLabel targetLabel;
        TextLabel elementLabel;
        TextLabel previewLabel;
        TextLabel promptLabel;
        TextLabel tuningHeader;
        TextLabel pickerHeader;
        TextLabel postCraftLabel;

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
        Button craftTouch;
        readonly Dictionary<FocusKind, TextLabel> sliderValueLabels = new Dictionary<FocusKind, TextLabel>();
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
            float width = unfolded ? 310f : 300f;
            float height = unfolded ? 175f : 168f;

            card = ModernMenuStyle.MakeCard(new Vector2(width, height));
            NativePanel.Components.Add(card);

            // Header: name + cost pills
            nameBtn = DaggerfallUI.AddButton(new Rect(6, 3, width * 0.42f, 12), card);
            nameBtn.BackgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.75f);
            nameBtn.Outline.Enabled = true;
            nameBtn.Outline.Color = new Color(ModernMenuStyle.Gold.r, ModernMenuStyle.Gold.g, ModernMenuStyle.Gold.b, 0.55f);
            nameBtn.OnMouseClick += (s, p) => { focus = FocusKind.Name; PromptRename(); RefreshAll(); };
            nameLabel = ModernMenuStyle.Label(nameBtn, new Vector2(3, 2), "New Spell", ModernMenuStyle.GoldSoft, 0.7f);

            mpPill = ModernMenuStyle.Label(card, new Vector2(width * 0.44f, 4), "0 MP", ModernMenuStyle.MagickaPill, 0.65f);
            goldPill = ModernMenuStyle.Label(card, new Vector2(width * 0.58f, 4), "0 gp", ModernMenuStyle.GoldSoft, 0.65f);
            goldOwnedLabel = ModernMenuStyle.Label(card, new Vector2(width * 0.74f, 4), string.Empty, ModernMenuStyle.MutedText, 0.6f);

            float leftW = width * 0.42f - 8f;
            float rightW = width * 0.58f - 10f;

            leftCol = new Panel
            {
                Position = new Vector2(6, 18),
                Size = new Vector2(leftW, height - 36),
                BackgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.6f)
            };
            card.Components.Add(leftCol);

            rightCol = new Panel
            {
                Position = new Vector2(leftW + 10f, 18),
                Size = new Vector2(rightW, height - 36),
                BackgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.6f)
            };
            rightCol.Outline.Enabled = true;
            rightCol.Outline.Color = new Color(ModernMenuStyle.Gold.r, ModernMenuStyle.Gold.g, ModernMenuStyle.Gold.b, 0.45f);
            card.Components.Add(rightCol);

            BuildSlots(leftW);
            BuildTargetElementRows(leftW);
            BuildTuningPanel(rightW);
            BuildPickerOverlay(width, height);
            BuildPostCraftOverlay(width, height);

            promptBar = new Panel
            {
                Position = new Vector2(0, height - 14),
                Size = new Vector2(width, 14),
                BackgroundColor = ModernMenuStyle.PromptBg
            };
            card.Components.Add(promptBar);
            promptLabel = ModernMenuStyle.Label(promptBar, new Vector2(4, 2), string.Empty, ModernMenuStyle.MutedText, 0.55f);

            // Touch action buttons (hidden labels; prompt bar carries Xbox glyphs in gamepad mode)
            closeTouch = ModernMenuStyle.MakeButton(card, new Rect(width - 108, height - 28, 50, 12), "X Close", new Color(0.22f, 0.1f, 0.1f, 0.95f));
            closeTouch.OnMouseClick += (s, p) => CloseModern();
            closeTouch.Label.TextScale = 0.52f;

            craftTouch = ModernMenuStyle.MakeButton(card, new Rect(width - 54, height - 28, 48, 12), "Craft", new Color(0.18f, 0.16f, 0.08f, 0.95f));
            craftTouch.OnMouseClick += (s, p) => CraftSpell();
            craftTouch.Label.TextScale = 0.55f;

            modernBuilt = true;
            CacheSpellmakerEffects();
            ResetModernDefaults();
            RefreshAll();
        }

        void BuildSlots(float leftW)
        {
            for (int i = 0; i < MaxSlots; i++)
            {
                float y = 4 + i * 28f;
                Button row = DaggerfallUI.AddButton(new Rect(3, y, leftW - 6, 26), leftCol);
                row.BackgroundColor = Color.clear;
                row.Outline.Enabled = true;
                row.Outline.Color = new Color(ModernMenuStyle.Gold.r, ModernMenuStyle.Gold.g, ModernMenuStyle.Gold.b, 0.35f);
                int captured = i;
                row.OnMouseClick += (s, p) => OnSlotActivated(captured);
                slotButtons[i] = row;
                slotNameLabels[i] = ModernMenuStyle.Label(row, new Vector2(3, 3), "+ Add Effect", ModernMenuStyle.BodyText, 0.65f);
                slotMetaLabels[i] = ModernMenuStyle.Label(row, new Vector2(3, 14), string.Empty, ModernMenuStyle.MutedText, 0.55f);

                Button remove = ModernMenuStyle.MakeButton(
                    leftCol,
                    new Rect(leftW - 20, y + 5, 14, 16),
                    "X",
                    new Color(0.22f, 0.1f, 0.1f, 0.95f));
                remove.Label.TextScale = 0.6f;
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

        void BuildTargetElementRows(float leftW)
        {
            float y = 4 + MaxSlots * 28f + 2f;
            Button targetBtn = DaggerfallUI.AddButton(new Rect(3, y, leftW - 6, 14), leftCol);
            targetBtn.BackgroundColor = Color.clear;
            targetBtn.OnMouseClick += (s, p) =>
            {
                focus = FocusKind.Target;
                CycleTarget(1);
            };
            targetLabel = ModernMenuStyle.Label(targetBtn, new Vector2(2, 2), "Target: Self", ModernMenuStyle.BodyText, 0.6f);
            targetBtn.Tag = FocusKind.Target;
            sliderRows[FocusKind.Target] = targetBtn;

            Button elementBtn = DaggerfallUI.AddButton(new Rect(3, y + 16, leftW - 6, 14), leftCol);
            elementBtn.BackgroundColor = Color.clear;
            elementBtn.OnMouseClick += (s, p) =>
            {
                focus = FocusKind.Element;
                CycleElement(1);
            };
            elementLabel = ModernMenuStyle.Label(elementBtn, new Vector2(2, 2), "Element: Magic", ModernMenuStyle.BodyText, 0.6f);
            elementBtn.Tag = FocusKind.Element;
            sliderRows[FocusKind.Element] = elementBtn;
        }

        void BuildTuningPanel(float rightW)
        {
            tuningHeader = ModernMenuStyle.Label(rightCol, new Vector2(4, 2), "Effect Tuning", ModernMenuStyle.GoldSoft, 0.7f);

            FocusKind[] kinds =
            {
                FocusKind.DurBase, FocusKind.DurPlus, FocusKind.DurPer,
                FocusKind.ChanceBase, FocusKind.ChancePlus, FocusKind.ChancePer,
                FocusKind.MagMin, FocusKind.MagMax, FocusKind.MagPlusMin, FocusKind.MagPlusMax, FocusKind.MagPer,
            };

            float y = 14f;
            for (int i = 0; i < kinds.Length; i++)
            {
                FocusKind kind = kinds[i];
                Button row = DaggerfallUI.AddButton(new Rect(3, y, rightW - 6, 11), rightCol);
                row.BackgroundColor = Color.clear;
                FocusKind captured = kind;
                row.OnMouseClick += (s, p) =>
                {
                    focus = captured;
                    // Tap left half −1, right half +1
                    Vector2 local = p;
                    bool increase = local.x > row.Size.x * 0.5f;
                    AdjustFocusedSlider(increase ? 1 : -1);
                    RefreshAll();
                };
                TextLabel label = ModernMenuStyle.Label(row, new Vector2(2, 1), SliderTitle(kind), ModernMenuStyle.MutedText, 0.55f);
                TextLabel value = ModernMenuStyle.Label(row, new Vector2(rightW - 36, 1), "1", ModernMenuStyle.BodyText, 0.55f);
                sliderRows[kind] = row;
                sliderValueLabels[kind] = value;
                row.Tag = label;
                y += 11f;
            }

            previewLabel = ModernMenuStyle.Label(rightCol, new Vector2(4, y + 2), string.Empty, ModernMenuStyle.BodyText, 0.55f);
            previewLabel.WrapText = true;
            previewLabel.WrapWords = true;
            previewLabel.MaxWidth = (int)(rightW - 8);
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
            pickerHeader = ModernMenuStyle.Label(pickerPanel, new Vector2(20, 3), "Add Effect - Destruction", ModernMenuStyle.GoldSoft, 0.7f);
            pickerHeader.MaxWidth = (int)(pickerW - 78);
            Button prevSchool = ModernMenuStyle.MakeButton(pickerPanel, new Rect(4, 2, 14, 12), "<", new Color(0.12f, 0.14f, 0.18f, 0.95f));
            prevSchool.OnMouseClick += (s, p) =>
            {
                schoolIndex = (schoolIndex + SchoolOrder.Length - 1) % SchoolOrder.Length;
                RebuildPickerList();
            };
            Button nextSchool = ModernMenuStyle.MakeButton(pickerPanel, new Rect(pickerW - 54, 2, 14, 12), ">", new Color(0.12f, 0.14f, 0.18f, 0.95f));
            nextSchool.OnMouseClick += (s, p) =>
            {
                schoolIndex = (schoolIndex + 1) % SchoolOrder.Length;
                RebuildPickerList();
            };
            pickerBackBtn = ModernMenuStyle.MakeButton(pickerPanel, new Rect(pickerW - 38, 2, 34, 12), "Back", new Color(0.22f, 0.1f, 0.1f, 0.95f));
            pickerBackBtn.Label.TextScale = 0.52f;
            pickerBackBtn.OnMouseClick += (s, p) => ClosePicker();

            pickerScrollUpBtn = ModernMenuStyle.MakeButton(pickerPanel, new Rect(pickerW - 16, 16, 12, 12), "^", new Color(0.12f, 0.14f, 0.18f, 0.95f));
            pickerScrollUpBtn.Label.TextScale = 0.55f;
            pickerScrollUpBtn.OnMouseClick += (s, p) => ScrollPicker(-1);
            pickerScrollDownBtn = ModernMenuStyle.MakeButton(pickerPanel, new Rect(pickerW - 16, 16 + (VisiblePickerRows - 1) * 14f, 12, 12), "v", new Color(0.12f, 0.14f, 0.18f, 0.95f));
            pickerScrollDownBtn.Label.TextScale = 0.55f;
            pickerScrollDownBtn.OnMouseClick += (s, p) => ScrollPicker(1);

            for (int i = 0; i < VisiblePickerRows; i++)
            {
                float y = 16 + i * 14f;
                Button row = DaggerfallUI.AddButton(new Rect(4, y, pickerW - 22, 13), pickerPanel);
                row.BackgroundColor = Color.clear;
                int captured = i;
                row.OnMouseClick += (s, p) =>
                {
                    pickerFocus = pickerScroll + captured;
                    ConfirmPickerSelection();
                };
                TextLabel label = ModernMenuStyle.Label(row, new Vector2(3, 2), string.Empty, ModernMenuStyle.BodyText, 0.62f);
                pickerRows.Add(row);
                pickerRowLabels.Add(label);
            }
        }

        void BuildPostCraftOverlay(float width, float height)
        {
            postCraftPanel = new Panel
            {
                Position = new Vector2(40, 50),
                Size = new Vector2(width - 80, 70),
                BackgroundColor = new Color(0.08f, 0.09f, 0.12f, 0.98f),
                Enabled = false
            };
            postCraftPanel.Outline.Enabled = true;
            postCraftPanel.Outline.Color = ModernMenuStyle.Gold;
            card.Components.Add(postCraftPanel);

            postCraftLabel = ModernMenuStyle.Label(postCraftPanel, new Vector2(6, 8), string.Empty, ModernMenuStyle.BodyText, 0.65f);
            postCraftLabel.WrapText = true;
            postCraftLabel.WrapWords = true;
            postCraftLabel.MaxWidth = (int)(width - 96);

            Button equipBtn = ModernMenuStyle.MakeButton(postCraftPanel, new Rect(6, 46, 70, 14), "Equip (A)", new Color(0.12f, 0.18f, 0.12f, 0.95f));
            equipBtn.OnMouseClick += (s, p) => FinishPostCraft(equip: true, pin: false);
            Button pinBtn = ModernMenuStyle.MakeButton(postCraftPanel, new Rect(82, 46, 70, 14), "Pin LB (Y)", new Color(0.12f, 0.14f, 0.22f, 0.95f));
            pinBtn.OnMouseClick += (s, p) => FinishPostCraft(equip: true, pin: true);
            Button doneBtn = ModernMenuStyle.MakeButton(postCraftPanel, new Rect(158, 46, 50, 14), "Done", new Color(0.2f, 0.12f, 0.1f, 0.95f));
            doneBtn.OnMouseClick += (s, p) => FinishPostCraft(equip: false, pin: false);
        }

        public override void OnPush()
        {
            InitEffectSlots();
            mode = UiMode.Main;
            nameManuallySet = false;
            focusedSlot = 0;
            focus = FocusKind.Slot0;
            schoolIndex = 0;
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

            if (AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity)
            {
                if (InputManager.Instance != null && InputManager.Instance.GetBackButtonUp())
                    CloseModern();
                return;
            }

            HandleMainGamepad();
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

            // LB / RB fast ±5 on sliders (edge + hold-to-repeat)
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
            if (AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity)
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
            if (AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity)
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
                bool touch = AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity;
                pickerHeader.Text = touch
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
                pickerRowLabels[i].Text = pickerEffects[idx].DisplayName ?? pickerEffects[idx].Key;
                pickerRowLabels[i].TextColor = selected ? ModernMenuStyle.FocusGold : ModernMenuStyle.BodyText;
            }

            bool canScroll = pickerEffects.Count > VisiblePickerRows;
            if (pickerScrollUpBtn != null)
                pickerScrollUpBtn.Enabled = canScroll && pickerScroll > 0;
            if (pickerScrollDownBtn != null)
                pickerScrollDownBtn.Enabled = canScroll && pickerScroll + VisiblePickerRows < pickerEffects.Count;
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

        string BuildPreviewText()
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
                string name = template.DisplayName ?? template.Key;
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

                sb.Append(name);
                if (bits.Count > 0)
                    sb.Append(": ").Append(string.Join(", ", bits.ToArray()));
                sb.AppendLine();
            }

            sb.AppendFormat("{0} - Costs {1} MP", FormatTarget(selectedTarget), liveMpCost);
            return sb.ToString().TrimEnd();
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
                // Auto-name before failing — controller players shouldn't be blocked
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
            {
                postCraftLabel.Text = string.Format(
                    "'{0}' added to your spellbook.\nEquip for LB quick-cast, or pin to the radial wheel.",
                    craftedSpellName);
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
                if (!canAfford && liveGoldCost > 0)
                    goldOwnedLabel.Text = string.Format("Have {0} - need {1} more", gold, liveGoldCost - gold);
                else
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

                slotNameLabels[i].Text = template.DisplayName ?? template.Key;
                slotNameLabels[i].TextColor = focus == slotFocus ? ModernMenuStyle.FocusGold : ModernMenuStyle.BodyText;
                slotMetaLabels[i].Text = string.Format("{0} - {1} MP", SchoolName(template.Properties.MagicSkill), shareMp);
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
                    ? string.Format("Tuning: {0}", template.DisplayName)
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
            TextLabel title = row.Tag as TextLabel;
            if (title != null)
            {
                title.Text = SliderTitle(kind);
                title.TextColor = focus == kind ? ModernMenuStyle.FocusGold : ModernMenuStyle.MutedText;
            }
            TextLabel val;
            if (sliderValueLabels.TryGetValue(kind, out val) && val != null)
            {
                val.Text = value.ToString();
                val.TextColor = focus == kind ? ModernMenuStyle.FocusGold : ModernMenuStyle.BodyText;
            }
        }

        void RefreshPreview()
        {
            if (previewLabel != null)
                previewLabel.Text = BuildPreviewText();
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
            if (closeTouch != null)
                closeTouch.Enabled = !overlayOpen;
            if (craftTouch != null)
                craftTouch.Enabled = !overlayOpen;
            for (int i = 0; i < MaxSlots; i++)
            {
                if (slotRemoveButtons[i] != null)
                    slotRemoveButtons[i].Enabled = !overlayOpen && SlotFilled(i);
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
                "A Select/Add  -  Y Craft & Buy  -  X Remove/Rename  -  B Close",
                "Tap slot  -  X Remove  -  Craft  -  Close");
        }

        static string SliderTitle(FocusKind kind)
        {
            switch (kind)
            {
                case FocusKind.DurBase: return "Duration base";
                case FocusKind.DurPlus: return "Duration +per";
                case FocusKind.DurPer: return "Duration /levels";
                case FocusKind.ChanceBase: return "Chance base %";
                case FocusKind.ChancePlus: return "Chance +per";
                case FocusKind.ChancePer: return "Chance /levels";
                case FocusKind.MagMin: return "Magnitude min";
                case FocusKind.MagMax: return "Magnitude max";
                case FocusKind.MagPlusMin: return "Mag +min";
                case FocusKind.MagPlusMax: return "Mag +max";
                case FocusKind.MagPer: return "Magnitude /levels";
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
