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
        Panel card;
        Panel headerPanel;
        Panel listPanel;
        Panel detailPanel;
        Panel promptBar;
        TextLabel titleLabel;
        TextLabel detailTitle;
        TextLabel detailBody;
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
        readonly GamepadMenuNavigator navigator = new GamepadMenuNavigator();
        int focusIndex;
        int scrollOffset;
        const int VisibleRows = 10;
        bool modernBuilt;
        bool confirmDelete;

        public bool IsUsingClassicFallback
        {
            get { return buyMode; }
        }

        public ModernSpellbookOverlay(IUserInterfaceManager uiManager, DaggerfallBaseWindow previous = null, bool buyMode = false)
            : base(uiManager, previous, buyMode)
        {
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
                Position = new Vector2(4, 3),
                Size = new Vector2(width - 8, 16),
                BackgroundColor = new Color(0.08f, 0.09f, 0.13f, 0.98f),
            };
            headerPanel.Outline.Enabled = true;
            headerPanel.Outline.Color = new Color(ModernMenuStyle.Gold.r, ModernMenuStyle.Gold.g, ModernMenuStyle.Gold.b, 0.55f);
            card.Components.Add(headerPanel);

            titleLabel = ModernMenuStyle.Label(headerPanel, new Vector2(6, 3), "Spellbook", ModernMenuStyle.GoldSoft, 0.9f);
            titleLabel.Size = new Vector2(width - 70, 12);

            closeBtn = ModernMenuStyle.MakeButton(headerPanel, new Rect(width - 62, 2, 46, 12), "Close", new Color(0.18f, 0.1f, 0.1f, 0.95f));
            closeBtn.Label.TextScale = 0.55f;
            closeBtn.OnMouseClick += (s, p) => CloseModern();

            float leftW = width * 0.56f - 10f;
            float rightW = width * 0.44f - 10f;

            listPanel = new Panel
            {
                Position = new Vector2(6, 22),
                Size = new Vector2(leftW, height - 54),
                BackgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.6f)
            };
            card.Components.Add(listPanel);

            detailPanel = new Panel
            {
                Position = new Vector2(leftW + 10f, 22),
                Size = new Vector2(rightW, height - 40),
                BackgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.6f)
            };
            detailPanel.Outline.Enabled = true;
            detailPanel.Outline.Color = new Color(ModernMenuStyle.Gold.r, ModernMenuStyle.Gold.g, ModernMenuStyle.Gold.b, 0.45f);
            card.Components.Add(detailPanel);

            detailTitle = ModernMenuStyle.Label(detailPanel, new Vector2(4, 3), string.Empty, ModernMenuStyle.GoldSoft, 0.7f);
            detailBody = ModernMenuStyle.Label(detailPanel, new Vector2(4, 15), string.Empty, ModernMenuStyle.BodyText, 0.55f);
            detailBody.WrapText = true;
            detailBody.WrapWords = true;
            detailBody.MaxWidth = (int)(rightW - 8);

            float detailBtnW = rightW - 8f;
            float detailBtnH = 11f;
            float detailBtnY = detailPanel.Size.y - 36f;
            equipBtn = ModernMenuStyle.MakeButton(detailPanel, new Rect(4, detailBtnY, detailBtnW, detailBtnH), "Equip", new Color(0.12f, 0.18f, 0.12f, 0.95f));
            equipBtn.Label.TextScale = 0.5f;
            equipBtn.OnMouseClick += (s, p) =>
            {
                if (!confirmDelete)
                    EquipFocused();
            };

            pinBtn = ModernMenuStyle.MakeButton(detailPanel, new Rect(4, detailBtnY + 12f, detailBtnW, detailBtnH), "Pin to Wheel", new Color(0.12f, 0.14f, 0.22f, 0.95f));
            pinBtn.Label.TextScale = 0.5f;
            pinBtn.OnMouseClick += (s, p) =>
            {
                if (!confirmDelete)
                    PinFocused();
            };

            deleteBtn = ModernMenuStyle.MakeButton(detailPanel, new Rect(4, detailBtnY + 24f, detailBtnW, detailBtnH), "Delete", new Color(0.2f, 0.1f, 0.1f, 0.95f));
            deleteBtn.Label.TextScale = 0.5f;
            deleteBtn.OnMouseClick += (s, p) => RequestDeleteFocused();

            confirmDeleteBtn = ModernMenuStyle.MakeButton(detailPanel, new Rect(4, detailBtnY + 12f, detailBtnW, detailBtnH), "Confirm", new Color(0.28f, 0.1f, 0.1f, 0.95f));
            confirmDeleteBtn.Label.TextScale = 0.5f;
            confirmDeleteBtn.Enabled = false;
            confirmDeleteBtn.OnMouseClick += (s, p) => RequestDeleteFocused();

            cancelDeleteBtn = ModernMenuStyle.MakeButton(detailPanel, new Rect(4, detailBtnY + 24f, detailBtnW, detailBtnH), "Cancel", new Color(0.14f, 0.14f, 0.18f, 0.95f));
            cancelDeleteBtn.Label.TextScale = 0.5f;
            cancelDeleteBtn.Enabled = false;
            cancelDeleteBtn.OnMouseClick += (s, p) =>
            {
                confirmDelete = false;
                RefreshPrompt();
                RefreshActionButtons();
            };

            float scrollY = 22f + (height - 54f) + 1f;
            scrollUpBtn = ModernMenuStyle.MakeButton(card, new Rect(6, scrollY, 16, 12), "▲", new Color(0.12f, 0.14f, 0.18f, 0.95f));
            scrollUpBtn.Label.TextScale = 0.55f;
            scrollUpBtn.OnMouseClick += (s, p) => ScrollSpells(-1);

            scrollRangeLabel = ModernMenuStyle.Label(card, new Vector2(24, scrollY + 2), string.Empty, ModernMenuStyle.MutedText, 0.5f);

            scrollDownBtn = ModernMenuStyle.MakeButton(card, new Rect(leftW - 10, scrollY, 16, 12), "▼", new Color(0.12f, 0.14f, 0.18f, 0.95f));
            scrollDownBtn.Label.TextScale = 0.55f;
            scrollDownBtn.OnMouseClick += (s, p) => ScrollSpells(1);

            promptBar = new Panel
            {
                Position = new Vector2(0, height - 14),
                Size = new Vector2(width, 14),
                BackgroundColor = ModernMenuStyle.PromptBg
            };
            card.Components.Add(promptBar);
            promptLabel = ModernMenuStyle.Label(promptBar, new Vector2(4, 2), string.Empty, ModernMenuStyle.MutedText, 0.55f);

            for (int i = 0; i < VisibleRows; i++)
            {
                float y = 2 + i * 11.5f;
                Button row = DaggerfallUI.AddButton(new Rect(2, y, leftW - 4, 11), listPanel);
                row.BackgroundColor = Color.clear;
                int captured = i;
                row.OnMouseClick += (s, p) =>
                {
                    focusIndex = scrollOffset + captured;
                    RefreshList();
                    RefreshDetail();
                };
                TextLabel name = ModernMenuStyle.Label(row, new Vector2(2, 2), string.Empty, ModernMenuStyle.BodyText, 0.82f);
                TextLabel pill = ModernMenuStyle.Label(row, new Vector2(leftW - 42, 2), string.Empty, Color.white, 0.6f);
                spellButtons.Add(row);
                costPills.Add(pill);
                row.Tag = name;
            }

            modernBuilt = true;
            RebuildSpells();
            RefreshPrompt();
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
            if (navigator.TryGetNavigationStep(out dx, out dy) && dy != 0)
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

                if (name != null)
                {
                    name.Text = spell.Name ?? "Spell";
                    name.TextColor = idx == focusIndex ? ModernMenuStyle.FocusGold : ModernMenuStyle.BodyText;
                }
                if (pill != null)
                {
                    pill.Text = string.Format("{0} MP", cost);
                    pill.TextColor = ModernMenuStyle.MagickaPill;
                }
                row.BackgroundColor = idx == focusIndex ? ModernMenuStyle.FocusFill : Color.clear;
            }
            RefreshScrollChrome();
        }

        void RefreshDetail()
        {
            EffectBundleSettings[] spells = GetSpellArray();
            if (spells.Length == 0 || focusIndex < 0 || focusIndex >= spells.Length)
            {
                detailTitle.Text = "No Spells";
                detailBody.Text = "Learn spells from guilds, or craft them at a Spellmaker.";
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
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine(string.Format("School: {0}", spell.ElementType));
            sb.AppendLine(string.Format("Magicka: {0}", cost));
            sb.AppendLine(string.Format("Target: {0}", FormatTarget(spell.TargetType)));
            sb.AppendLine();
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
                    sb.AppendLine(effectName);
                    sb.AppendLine(FormatEffectSettings(entry.Settings));
                }
            }
            detailBody.Text = sb.ToString();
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
            return string.Format("  Mag {0}-{1}  Dur {2}+{3}/lvl  Ch {4}+{5}/lvl",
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
                    "A Confirm Delete  B Cancel",
                    "Confirm  Cancel  Close");
                return;
            }
            promptLabel.Text = ModernMenuStyle.GamepadPrompt(
                "A Equip (LB Quick-Cast)  Y Pin Wheel  X Delete  B Close",
                "Equip  Pin  Delete  Scroll  Close");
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
