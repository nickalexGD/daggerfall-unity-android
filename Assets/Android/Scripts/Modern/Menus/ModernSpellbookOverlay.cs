// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Controller-first spellbook for Android. Buy-mode falls back to classic DFU UI.
    /// A equips ready spell (LB quick-casts). Y pins to radial wheel. X deletes. B closes.
    /// </summary>
    public class ModernSpellbookOverlay : DaggerfallSpellBookWindow
    {
        const float HeaderScale = 0.85f;
        const float BodyScale = 0.75f;
        const float ButtonScale = 0.72f;
        const float PromptH = 16f;
        const float ActionBtnH = 13f;
        const float ActionGap = 1f;
        const float ListRowH = 13f;
        const int VisibleRows = 8;

        Panel card;
        Panel headerPanel;
        Panel listPanel;
        Panel detailPanel;
        Panel detailViewport;
        Panel promptBar;
        TextLabel titleLabel;
        TextLabel detailTitle;
        TextLabel promptLabel;
        TextLabel scrollRangeLabel;
        Button closeBtn;
        Button scrollUpBtn;
        Button scrollDownBtn;
        Button equipBtn;
        Button pinBtn;
        Button deleteBtn;
        Button confirmDeleteBtn;
        Button cancelDeleteBtn;
        readonly List<Button> spellButtons = new List<Button>();
        readonly List<TextLabel> costPills = new List<TextLabel>();
        readonly List<TextLabel> detailBodyLabels = new List<TextLabel>();
        readonly List<float> detailBodyBaseY = new List<float>();
        readonly GamepadMenuNavigator navigator = new GamepadMenuNavigator();
        int focusIndex;
        int scrollOffset;
        bool modernBuilt;
        bool confirmDelete;
        float detailScrollY;
        float detailContentH;
        float detailViewportH;
        bool detailDragging;
        Vector2 detailDragLast;
        float leftW;
        float rightW;

        public bool IsUsingClassicFallback
        {
            get { return buyMode; }
        }

        public ModernSpellbookOverlay(IUserInterfaceManager uiManager, DaggerfallBaseWindow previous = null, bool buyMode = false)
            : base(uiManager, previous, buyMode)
        {
        }

        static bool IsControllerUiActive()
        {
            return GamepadMapInput.IsActive
                || (AndroidXboxGamepadAdapter.IsGamepadMode && !AndroidXboxGamepadAdapter.HasRecentTouchActivity);
        }

        static void ClipTo(BaseScreenComponent component, Panel viewport)
        {
            if (component == null || viewport == null)
                return;
            component.RestrictedRenderAreaCoordinateType = BaseScreenComponent.RestrictedRenderArea_CoordinateType.CustomParent;
            component.RestrictedRenderAreaCustomParent = viewport;
        }

        protected override void Setup()
        {
            if (buyMode)
            {
                base.Setup();
                return;
            }

            AllowCancel = false;
            ParentPanel.BackgroundColor = ScreenDimColor;
            NativePanel.BackgroundColor = Color.clear;
            NativePanel.BackgroundTexture = null;

            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            float width = unfolded ? 310f : 300f;
            float height = unfolded ? 175f : 168f;

            card = ModernMenuStyle.MakeCard(new Vector2(width, height));
            NativePanel.Components.Add(card);

            headerPanel = new Panel
            {
                Position = new Vector2(4, 2),
                Size = new Vector2(width - 8, 16),
                BackgroundColor = new Color(0.08f, 0.09f, 0.13f, 0.98f),
            };
            headerPanel.Outline.Enabled = true;
            headerPanel.Outline.Color = new Color(ModernMenuStyle.Gold.r, ModernMenuStyle.Gold.g, ModernMenuStyle.Gold.b, 0.55f);
            card.Components.Add(headerPanel);

            titleLabel = ModernMenuStyle.Label(headerPanel, new Vector2(6, 3), "Spellbook", ModernMenuStyle.GoldSoft, HeaderScale);
            titleLabel.Size = new Vector2(width - 70, 12);

            closeBtn = ModernMenuStyle.MakeButton(headerPanel, new Rect(width - 62, 2, 50, 13), "X Close", new Color(0.18f, 0.1f, 0.1f, 0.95f));
            closeBtn.Label.TextScale = ButtonScale;
            closeBtn.OnMouseClick += (s, p) => CloseModern();
            closeBtn.Enabled = !IsControllerUiActive();

            leftW = width * 0.54f - 10f;
            rightW = width - leftW - 18f;

            float contentTop = 20f;
            float contentBottom = height - PromptH;
            float listH = contentBottom - contentTop - 15f;

            listPanel = new Panel
            {
                Position = new Vector2(6, contentTop),
                Size = new Vector2(leftW, listH),
                BackgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.6f)
            };
            card.Components.Add(listPanel);

            detailPanel = new Panel
            {
                Position = new Vector2(leftW + 12f, contentTop),
                Size = new Vector2(rightW, contentBottom - contentTop),
                BackgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.6f)
            };
            detailPanel.Outline.Enabled = true;
            detailPanel.Outline.Color = new Color(ModernMenuStyle.Gold.r, ModernMenuStyle.Gold.g, ModernMenuStyle.Gold.b, 0.45f);
            card.Components.Add(detailPanel);

            detailTitle = ModernMenuStyle.Label(detailPanel, new Vector2(4, 2), string.Empty, ModernMenuStyle.GoldSoft, HeaderScale);
            detailTitle.WrapText = true;
            detailTitle.WrapWords = true;
            detailTitle.MaxWidth = (int)(rightW - 8);

            detailViewport = new Panel
            {
                Position = new Vector2(3, 16),
                Size = new Vector2(rightW - 6, 40),
                BackgroundColor = Color.clear
            };
            detailPanel.Components.Add(detailViewport);

            float detailBtnW = rightW - 8f;
            equipBtn = ModernMenuStyle.MakeButton(detailPanel, new Rect(4, 0, detailBtnW, ActionBtnH), "[A] Equip", new Color(0.12f, 0.18f, 0.12f, 0.95f));
            equipBtn.Label.TextScale = ButtonScale;
            equipBtn.OnMouseClick += (s, p) =>
            {
                if (!confirmDelete)
                    EquipFocused();
            };

            pinBtn = ModernMenuStyle.MakeButton(detailPanel, new Rect(4, 0, detailBtnW, ActionBtnH), "[Y] Pin to Wheel", new Color(0.12f, 0.14f, 0.22f, 0.95f));
            pinBtn.Label.TextScale = ButtonScale;
            pinBtn.OnMouseClick += (s, p) =>
            {
                if (!confirmDelete)
                    PinFocused();
            };

            deleteBtn = ModernMenuStyle.MakeButton(detailPanel, new Rect(4, 0, detailBtnW, ActionBtnH), "[X] Delete", new Color(0.2f, 0.1f, 0.1f, 0.95f));
            deleteBtn.Label.TextScale = ButtonScale;
            deleteBtn.OnMouseClick += (s, p) => RequestDeleteFocused();

            confirmDeleteBtn = ModernMenuStyle.MakeButton(detailPanel, new Rect(4, 0, detailBtnW, ActionBtnH), "[A] Confirm", new Color(0.28f, 0.1f, 0.1f, 0.95f));
            confirmDeleteBtn.Label.TextScale = ButtonScale;
            confirmDeleteBtn.Enabled = false;
            confirmDeleteBtn.OnMouseClick += (s, p) => RequestDeleteFocused();

            cancelDeleteBtn = ModernMenuStyle.MakeButton(detailPanel, new Rect(4, 0, detailBtnW, ActionBtnH), "[B] Cancel", new Color(0.14f, 0.14f, 0.18f, 0.95f));
            cancelDeleteBtn.Label.TextScale = ButtonScale;
            cancelDeleteBtn.Enabled = false;
            cancelDeleteBtn.OnMouseClick += (s, p) =>
            {
                confirmDelete = false;
                RefreshPrompt();
                RefreshActionButtons();
            };

            float scrollY = contentTop + listH + 1f;
            scrollUpBtn = ModernMenuStyle.MakeButton(card, new Rect(6, scrollY, 16, 13), "^", new Color(0.12f, 0.14f, 0.18f, 0.95f));
            scrollUpBtn.Label.TextScale = ButtonScale;
            scrollUpBtn.OnMouseClick += (s, p) => ScrollSpells(-1);

            scrollRangeLabel = ModernMenuStyle.Label(card, new Vector2(24, scrollY + 2), string.Empty, ModernMenuStyle.MutedText, BodyScale);

            scrollDownBtn = ModernMenuStyle.MakeButton(card, new Rect(leftW - 10, scrollY, 16, 13), "v", new Color(0.12f, 0.14f, 0.18f, 0.95f));
            scrollDownBtn.Label.TextScale = ButtonScale;
            scrollDownBtn.OnMouseClick += (s, p) => ScrollSpells(1);

            promptBar = new Panel
            {
                Position = new Vector2(0, height - PromptH),
                Size = new Vector2(width, PromptH),
                BackgroundColor = new Color(0.02f, 0.03f, 0.06f, 1f)
            };
            card.Components.Add(promptBar);
            promptLabel = ModernMenuStyle.Label(promptBar, new Vector2(4, 3), string.Empty, ModernMenuStyle.MutedText, ButtonScale);
            promptLabel.MaxWidth = (int)(width - 8);

            for (int i = 0; i < VisibleRows; i++)
            {
                float y = 2 + i * ListRowH;
                Button row = DaggerfallUI.AddButton(new Rect(2, y, leftW - 4, ListRowH - 1f), listPanel);
                row.BackgroundColor = Color.clear;
                ClipTo(row, listPanel);
                int captured = i;
                row.OnMouseClick += (s, p) =>
                {
                    focusIndex = scrollOffset + captured;
                    RefreshList();
                    RefreshDetail();
                };
                TextLabel name = ModernMenuStyle.Label(row, new Vector2(2, 2), string.Empty, ModernMenuStyle.BodyText, 0.82f);
                name.MaxWidth = (int)(leftW - 48);
                ClipTo(name, listPanel);
                TextLabel pill = ModernMenuStyle.Label(row, new Vector2(leftW - 42, 2), string.Empty, Color.white, BodyScale);
                ClipTo(pill, listPanel);
                spellButtons.Add(row);
                costPills.Add(pill);
                row.Tag = name;
            }

            LayoutDetailChrome();
            modernBuilt = true;
            RebuildSpells();
            RefreshPrompt();
        }

        void LayoutDetailChrome()
        {
            if (detailPanel == null)
                return;

            if (detailTitle != null)
            {
                detailTitle.MaxWidth = (int)(rightW - 8);
                detailTitle.WrapText = true;
                detailTitle.WrapWords = true;
                detailTitle.RefreshLayout();
                float titleH = Mathf.Max(12f, detailTitle.TextHeight);
                detailTitle.Size = new Vector2(rightW - 8f, titleH);
            }

            float titleHUsed = detailTitle != null ? Mathf.Max(12f, detailTitle.Size.y) : 12f;
            float actionBlock = ActionBtnH * 3f + ActionGap * 2f;
            float viewportTop = 2f + titleHUsed + 2f;
            detailViewportH = Mathf.Max(24f, detailPanel.Size.y - viewportTop - actionBlock - 4f);
            if (detailViewport != null)
            {
                detailViewport.Position = new Vector2(3, viewportTop);
                detailViewport.Size = new Vector2(rightW - 6f, detailViewportH);
            }

            float btnY = detailPanel.Size.y - actionBlock - 2f;
            float detailBtnW = rightW - 8f;
            if (equipBtn != null)
            {
                equipBtn.Position = new Vector2(4, btnY);
                equipBtn.Size = new Vector2(detailBtnW, ActionBtnH);
            }
            if (pinBtn != null)
            {
                pinBtn.Position = new Vector2(4, btnY + ActionBtnH + ActionGap);
                pinBtn.Size = new Vector2(detailBtnW, ActionBtnH);
            }
            if (deleteBtn != null)
            {
                deleteBtn.Position = new Vector2(4, btnY + (ActionBtnH + ActionGap) * 2f);
                deleteBtn.Size = new Vector2(detailBtnW, ActionBtnH);
            }
            if (confirmDeleteBtn != null)
            {
                confirmDeleteBtn.Position = new Vector2(4, btnY + ActionBtnH + ActionGap);
                confirmDeleteBtn.Size = new Vector2(detailBtnW, ActionBtnH);
            }
            if (cancelDeleteBtn != null)
            {
                cancelDeleteBtn.Position = new Vector2(4, btnY + (ActionBtnH + ActionGap) * 2f);
                cancelDeleteBtn.Size = new Vector2(detailBtnW, ActionBtnH);
            }
        }

        public override void OnPush()
        {
            if (buyMode)
            {
                base.OnPush();
                return;
            }

            // Avoid classic SetDefaults/RefreshSpellsList (listbox not built in modern mode)
            toggleClosedBinding = InputManager.Instance.GetBinding(InputManager.Actions.CastSpell);
            DaggerfallUI.Instance.PlayOneShot(SoundClips.OpenBook);
            confirmDelete = false;
            if (modernBuilt)
                RebuildSpells();
        }

        public override void Update()
        {
            if (buyMode)
            {
                base.Update();
                return;
            }

            // Ensure Setup() runs via base, then take over input for modern UI
            if (!IsSetup)
            {
                base.Update();
                return;
            }

            // Drive DFU panel hit-testing (touch) without classic spellbook input
            ParentPanel.Update();

            RefreshPrompt();
            RefreshActionButtons();
            RefreshScrollChrome();
            RefreshCloseVisibility();
            UpdateDetailScrolling();

            if (AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity)
            {
                // Touch uses row buttons; still allow B/back close
                if (InputManager.Instance != null && InputManager.Instance.GetBackButtonUp())
                {
                    ModernMenuStyle.ConsumeBAndBack();
                    if (confirmDelete)
                    {
                        confirmDelete = false;
                        RefreshPrompt();
                        RefreshActionButtons();
                    }
                    else
                        CloseModern();
                }
                return;
            }

            int dx, dy;
            if (navigator.TryGetNavigationStep(out dx, out dy))
            {
                if (dy != 0)
                {
                    EffectBundleSettings[] spells = GetSpellArray();
                    if (spells.Length > 0)
                    {
                        focusIndex = (focusIndex + dy + spells.Length) % spells.Length;
                        EnsureVisible();
                        RefreshList();
                        RefreshDetail();
                        DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                    }
                }
                else if (dx != 0)
                {
                    ScrollDetail(dx * 12f);
                }
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
            {
                ModernMenuStyle.ConsumeA();
                if (confirmDelete)
                {
                    confirmDelete = false;
                    RefreshPrompt();
                    RefreshActionButtons();
                }
                else
                {
                    EquipFocused();
                }
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY))
            {
                ModernMenuStyle.ConsumeY();
                PinFocused();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxX))
            {
                ModernMenuStyle.ConsumeX();
                RequestDeleteFocused();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                     || (InputManager.Instance != null && InputManager.Instance.GetBackButtonDown()))
            {
                ModernMenuStyle.ConsumeBAndBack();
                if (confirmDelete)
                {
                    confirmDelete = false;
                    RefreshPrompt();
                    RefreshActionButtons();
                }
                else
                {
                    CloseModern();
                }
            }
        }

        void RefreshCloseVisibility()
        {
            if (closeBtn != null)
                closeBtn.Enabled = !IsControllerUiActive();
        }

        void CloseModern()
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.PageTurn);
            CloseWindow();
        }

        EffectBundleSettings[] GetSpellArray()
        {
            EffectBundleSettings[] spells = GameManager.Instance.PlayerEntity.GetSpells();
            return spells ?? new EffectBundleSettings[0];
        }

        void RebuildSpells()
        {
            EffectBundleSettings[] spells = GetSpellArray();
            if (focusIndex >= spells.Length)
                focusIndex = Mathf.Max(0, spells.Length - 1);
            EnsureVisible();
            RefreshList();
            RefreshDetail();
            RefreshScrollChrome();
            RefreshActionButtons();
        }

        void EnsureVisible()
        {
            EffectBundleSettings[] spells = GetSpellArray();
            if (spells.Length == 0)
            {
                scrollOffset = 0;
                return;
            }
            if (focusIndex < scrollOffset)
                scrollOffset = focusIndex;
            if (focusIndex >= scrollOffset + VisibleRows)
                scrollOffset = focusIndex - VisibleRows + 1;
            scrollOffset = Mathf.Clamp(scrollOffset, 0, Mathf.Max(0, spells.Length - VisibleRows));
        }

        void ScrollSpells(int delta)
        {
            EffectBundleSettings[] spells = GetSpellArray();
            if (spells.Length <= VisibleRows)
                return;
            scrollOffset = Mathf.Clamp(scrollOffset + delta, 0, Mathf.Max(0, spells.Length - VisibleRows));
            if (focusIndex < scrollOffset)
                focusIndex = scrollOffset;
            if (focusIndex >= scrollOffset + VisibleRows)
                focusIndex = Mathf.Min(spells.Length - 1, scrollOffset + VisibleRows - 1);
            EnsureVisible();
            RefreshList();
            RefreshDetail();
            RefreshScrollChrome();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        void RefreshList()
        {
            EffectBundleSettings[] spells = GetSpellArray();
            for (int i = 0; i < VisibleRows; i++)
            {
                int idx = scrollOffset + i;
                Button row = spellButtons[i];
                TextLabel name = row.Tag as TextLabel;
                TextLabel pill = costPills[i];
                if (idx < 0 || idx >= spells.Length)
                {
                    row.Enabled = false;
                    continue;
                }
                row.Enabled = true;
                EffectBundleSettings spell = spells[idx];
                int cost = 0;
                try
                {
                    int _;
                    (_, cost) = FormulaHelper.CalculateTotalEffectCosts(spell.Effects, spell.TargetType, null, spell.MinimumCastingCost);
                }
                catch { /* keep 0 */ }

                if (pill != null)
                {
                    pill.Text = string.Format("{0} MP", cost);
                    pill.TextColor = ModernMenuStyle.MagickaPill;
                    pill.TextScale = BodyScale;
                    pill.RefreshLayout();
                    float pillW = Mathf.Max(28f, pill.TextWidth + 2f);
                    pill.Position = new Vector2(leftW - 8f - pillW, 2);
                    pill.Size = new Vector2(pillW, 11);
                }
                if (name != null)
                {
                    name.Text = spell.Name ?? "Spell";
                    name.TextColor = idx == focusIndex ? ModernMenuStyle.FocusGold : ModernMenuStyle.BodyText;
                    float pillReserve = pill != null ? pill.Size.x + 8f : 36f;
                    name.MaxWidth = Mathf.Max(24, (int)(leftW - 10f - pillReserve));
                }
                row.BackgroundColor = idx == focusIndex ? ModernMenuStyle.FocusFill : Color.clear;
            }
            RefreshScrollChrome();
        }

        void ClearDetailBodyLabels()
        {
            if (detailViewport == null)
                return;
            for (int i = 0; i < detailBodyLabels.Count; i++)
            {
                if (detailBodyLabels[i] != null)
                    detailViewport.Components.Remove(detailBodyLabels[i]);
            }
            detailBodyLabels.Clear();
            detailBodyBaseY.Clear();
        }

        float AddDetailBodyLine(string text, Color color, float y)
        {
            if (detailViewport == null)
                return y;
            if (string.IsNullOrEmpty(text))
                return y + 4f;

            int wrapW = Mathf.Max(24, (int)(detailViewport.Size.x - 2f));
            TextLabel label = ModernMenuStyle.Label(detailViewport, new Vector2(0, y), text, color, BodyScale);
            label.WrapText = true;
            label.WrapWords = true;
            label.MaxWidth = wrapW;
            ClipTo(label, detailViewport);
            label.RefreshLayout();
            float h = Mathf.Max(10f, label.TextHeight);
            label.Size = new Vector2(detailViewport.Size.x, h);
            detailBodyLabels.Add(label);
            detailBodyBaseY.Add(y);
            return y + h + 2f;
        }

        void ApplyDetailScrollPositions()
        {
            float maxScroll = Mathf.Max(0f, detailContentH - detailViewportH);
            detailScrollY = Mathf.Clamp(detailScrollY, 0f, maxScroll);
            for (int i = 0; i < detailBodyLabels.Count; i++)
            {
                TextLabel label = detailBodyLabels[i];
                if (label == null)
                    continue;
                float baseY = i < detailBodyBaseY.Count ? detailBodyBaseY[i] : 0f;
                label.Position = new Vector2(0f, baseY - detailScrollY);
            }
        }

        void ScrollDetail(float delta)
        {
            float maxScroll = Mathf.Max(0f, detailContentH - detailViewportH);
            if (maxScroll <= 0.5f)
                return;
            float next = Mathf.Clamp(detailScrollY + delta, 0f, maxScroll);
            if (Mathf.Abs(next - detailScrollY) < 0.01f)
                return;
            detailScrollY = next;
            ApplyDetailScrollPositions();
        }

        void UpdateDetailScrolling()
        {
            if (detailViewport == null)
                return;

            float maxScroll = Mathf.Max(0f, detailContentH - detailViewportH);
            bool canScroll = maxScroll > 0.5f;

            Vector2 rightStick = AndroidXboxGamepadAdapter.RightStick;
            if (canScroll && Mathf.Abs(rightStick.y) > 0.25f)
                ScrollDetail(-rightStick.y * 48f * Time.unscaledDeltaTime);

            float wheel = Input.GetAxis("Mouse ScrollWheel");
            if (canScroll && Mathf.Abs(wheel) > 0.01f)
                ScrollDetail(-wheel * 40f);

            Vector2 mouse = new Vector2(Input.mousePosition.x, AScreen.height - Input.mousePosition.y);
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
                if (canScroll)
                    ScrollDetail(-dy / nativeScale);
                detailDragLast = mouse;
            }
            else if (Input.GetMouseButtonUp(0))
            {
                detailDragging = false;
            }
        }

        void RefreshDetail()
        {
            ClearDetailBodyLabels();
            detailScrollY = 0f;
            detailContentH = 0f;

            EffectBundleSettings[] spells = GetSpellArray();
            if (spells.Length == 0 || focusIndex < 0 || focusIndex >= spells.Length)
            {
                detailTitle.Text = "No Spells";
                LayoutDetailChrome();
                detailContentH = AddDetailBodyLine("Learn spells from guilds, or craft them at a Spellmaker.", ModernMenuStyle.BodyText, 0f);
                ApplyDetailScrollPositions();
                RefreshActionButtons();
                return;
            }

            EffectBundleSettings spell = spells[focusIndex];
            int cost = 0;
            try
            {
                int _;
                (_, cost) = FormulaHelper.CalculateTotalEffectCosts(spell.Effects, spell.TargetType, null, spell.MinimumCastingCost);
            }
            catch { }

            detailTitle.Text = spell.Name ?? "Spell";
            LayoutDetailChrome();

            float y = 0f;
            y = AddDetailBodyLine(string.Format("School: {0}", spell.ElementType), ModernMenuStyle.BodyText, y);
            y = AddDetailBodyLine(string.Format("Magicka: {0}", cost), ModernMenuStyle.BodyText, y);
            y = AddDetailBodyLine(string.Format("Target: {0}", FormatTarget(spell.TargetType)), ModernMenuStyle.BodyText, y);
            y = AddDetailBodyLine(string.Empty, ModernMenuStyle.BodyText, y);
            if (spell.Effects != null)
            {
                for (int i = 0; i < spell.Effects.Length; i++)
                {
                    EffectEntry entry = spell.Effects[i];
                    string effectName = entry.Key;
                    if (GameManager.Instance.EntityEffectBroker != null
                        && GameManager.Instance.EntityEffectBroker.HasEffectTemplate(entry.Key))
                    {
                        IEntityEffect template = GameManager.Instance.EntityEffectBroker.GetEffectTemplate(entry.Key);
                        if (template != null && !string.IsNullOrEmpty(template.DisplayName))
                            effectName = template.DisplayName;
                    }
                    y = AddDetailBodyLine(effectName, ModernMenuStyle.GoldSoft, y);
                    y = AddDetailBodyLine(FormatEffectSettings(entry.Settings), ModernMenuStyle.MutedText, y);
                }
            }
            detailContentH = y;
            ApplyDetailScrollPositions();
            RefreshActionButtons();
        }

        static string FormatTarget(TargetTypes t)
        {
            switch (t)
            {
                case TargetTypes.CasterOnly: return "Self";
                case TargetTypes.ByTouch: return "Touch";
                case TargetTypes.SingleTargetAtRange: return "Single at Range";
                case TargetTypes.AreaAroundCaster: return "Area around Caster";
                case TargetTypes.AreaAtRange: return "Area at Range";
                default: return t.ToString();
            }
        }

        static string FormatEffectSettings(EffectSettings s)
        {
            return string.Format("Mag {0}-{1}  Dur {2}+{3}/lvl  Ch {4}+{5}/lvl",
                s.MagnitudeBaseMin, s.MagnitudeBaseMax,
                s.DurationBase, s.DurationPlus,
                s.ChanceBase, s.ChancePlus);
        }

        void RefreshPrompt()
        {
            if (promptLabel == null)
                return;
            if (confirmDelete)
            {
                promptLabel.Text = ModernMenuStyle.GamepadPrompt(
                    "A Confirm  B Cancel",
                    "Confirm  Cancel");
                return;
            }
            promptLabel.Text = ModernMenuStyle.GamepadPrompt(
                "D-Pad Spells  R-Stick Detail  B Close",
                "Tap spell  Drag detail  Close");
        }

        void RefreshActionButtons()
        {
            if (!modernBuilt)
                return;
            EffectBundleSettings[] spells = GetSpellArray();
            bool hasSpell = spells.Length > 0 && focusIndex >= 0 && focusIndex < spells.Length;
            if (equipBtn != null)
                equipBtn.Enabled = hasSpell && !confirmDelete;
            if (pinBtn != null)
                pinBtn.Enabled = hasSpell && !confirmDelete;
            if (deleteBtn != null)
                deleteBtn.Enabled = hasSpell && !confirmDelete;
            if (confirmDeleteBtn != null)
                confirmDeleteBtn.Enabled = confirmDelete;
            if (cancelDeleteBtn != null)
                cancelDeleteBtn.Enabled = confirmDelete;
        }

        void RefreshScrollChrome()
        {
            if (!modernBuilt)
                return;
            EffectBundleSettings[] spells = GetSpellArray();
            int count = spells.Length;
            bool canScroll = count > VisibleRows;
            if (scrollUpBtn != null)
                scrollUpBtn.Enabled = canScroll && scrollOffset > 0;
            if (scrollDownBtn != null)
                scrollDownBtn.Enabled = canScroll && scrollOffset + VisibleRows < count;
            if (scrollRangeLabel != null)
            {
                if (count <= 0)
                    scrollRangeLabel.Text = string.Empty;
                else if (!canScroll)
                    scrollRangeLabel.Text = string.Format("{0} spells", count);
                else
                {
                    int first = scrollOffset + 1;
                    int last = Mathf.Min(count, scrollOffset + VisibleRows);
                    scrollRangeLabel.Text = string.Format("{0}-{1} of {2}", first, last, count);
                }
            }
        }

        void EquipFocused()
        {
            EffectBundleSettings[] spells = GetSpellArray();
            if (focusIndex < 0 || focusIndex >= spells.Length)
                return;

            EffectBundleSettings settings = spells[focusIndex];
            bool noCost = settings.Tag == PlayerEntity.lycanthropySpellTag;
            EntityEffectManager effects = GameManager.Instance.PlayerEffectManager;
            if (effects == null)
                return;

            effects.SetEquippedSpellFromSettings(settings);
            effects.SetReadySpell(new EntityEffectBundle(settings, GameManager.Instance.PlayerEntityBehaviour), noCost);
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            if (ModernQuestToast.Instance != null)
                ModernQuestToast.Show(string.Format("Equipped: {0}", settings.Name), 3.2f);
            else
                DaggerfallUI.AddHUDText(string.Format("Equipped: {0}", settings.Name));
            CloseWindow();
        }

        void PinFocused()
        {
            EffectBundleSettings[] spells = GetSpellArray();
            if (focusIndex < 0 || focusIndex >= spells.Length)
                return;
            if (RadialWheelController.Instance == null)
            {
                DaggerfallUI.AddHUDText("Radial wheel unavailable");
                return;
            }
            int slot;
            if (RadialWheelController.Instance.PinSpell(focusIndex, out slot))
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                string msg = string.Format("Pinned '{0}' to wheel slot {1}", spells[focusIndex].Name, slot + 1);
                if (ModernQuestToast.Instance != null)
                    ModernQuestToast.Show(msg, 3.2f);
                else
                    DaggerfallUI.AddHUDText(msg);
            }
        }

        void RequestDeleteFocused()
        {
            EffectBundleSettings[] spells = GetSpellArray();
            if (focusIndex < 0 || focusIndex >= spells.Length)
                return;

            EffectBundleSettings spell = spells[focusIndex];
            if (spell.Tag == PlayerEntity.vampireSpellTag)
            {
                DaggerfallUI.MessageBox(TextManager.Instance.GetLocalizedText("cannotDeleteVamp"));
                return;
            }
            if (spell.Tag == PlayerEntity.lycanthropySpellTag)
            {
                DaggerfallUI.MessageBox(TextManager.Instance.GetLocalizedText("cannotDeleteWere"));
                return;
            }

            if (!confirmDelete)
            {
                confirmDelete = true;
                RefreshPrompt();
                RefreshActionButtons();
                return;
            }

            confirmDelete = false;
            GameManager.Instance.PlayerEntity.DeleteSpell(focusIndex);
            DaggerfallUI.Instance.PlayOneShot(SoundClips.PageTurn);
            RebuildSpells();
            RefreshPrompt();
        }
    }
}
