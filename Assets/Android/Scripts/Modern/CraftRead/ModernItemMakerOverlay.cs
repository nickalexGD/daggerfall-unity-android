// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Controller-first / touch-friendly Item Maker (Enchanting). Preserves classic DFU enchanting
    /// rules (capacity, gold cost x10, slot limit 10, forced enchantments, exclusivity filters).
    /// </summary>
    public class ModernItemMakerOverlay : DaggerfallItemMakerWindow
    {
        const int MaxEnchantSlots = 10;
        const int VisibleItemRows = 6;
        const float HeaderScale = 0.85f;
        const float BodyScale = 0.75f;
        const float ButtonScale = 0.72f;
        const float SelectedRowH = 15f;
        const float CatalogRowH = 12f;
        const float PromptH = 16f;
        const float SummaryH = 30f;

        enum UiMode { Main, ItemPick, Catalog, Secondary }
        enum CatalogTab { Powers, SideEffects }

        Panel card;
        Panel leftCol;
        Panel rightCol;
        Panel promptBar;
        Panel capacityTrack;
        Panel capacityFill;
        Panel overlayPanel;
        Panel selectedViewport;
        Panel catalogViewport;
        Panel summaryPanel;

        Button nameBtn;
        TextLabel nameLabel;
        TextLabel capacityLabel;
        TextLabel goldPill;
        TextLabel goldOwnedLabel;
        TextLabel selectedHeader;
        TextLabel catalogHeader;
        TextLabel summaryLabel;
        TextLabel soulBoundLabel;
        TextLabel promptLabel;
        Button powersTabBtn;
        Button sideTabBtn;
        Button enchantTouchBtn;
        Button closeBtn;
        Button pickItemBtn;
        Button removeBtn;
        Button catalogScrollUpBtn;
        Button catalogScrollDownBtn;
        Button selectedScrollUpBtn;
        Button selectedScrollDownBtn;
        Button overlayBackBtn;
        Button overlayScrollUpBtn;
        Button overlayScrollDownBtn;
        TextLabel catalogRangeLabel;
        TextLabel selectedRangeLabel;
        TextLabel overlayTitleLabel;
        TextLabel overlayRangeLabel;

        /// <summary>Main-column sentinel for the Pick/Swap Item header when no enchantments are listed.</summary>
        const int PickItemFocusSlot = -1;

        readonly List<Button> itemPickRows = new List<Button>();
        readonly List<TextLabel> itemPickLabels = new List<TextLabel>();
        readonly List<Button> selectedRows = new List<Button>();
        readonly List<TextLabel> selectedLabels = new List<TextLabel>();
        readonly List<TextLabel> selectedCostLabels = new List<TextLabel>();
        readonly List<Button> catalogRows = new List<Button>();
        readonly List<TextLabel> catalogLabels = new List<TextLabel>();
        readonly List<TextLabel> catalogCostLabels = new List<TextLabel>();

        readonly List<DaggerfallUnityItem> eligibleItems = new List<DaggerfallUnityItem>();
        readonly List<EnchantmentSettings> selectedPowers = new List<EnchantmentSettings>();
        readonly List<EnchantmentSettings> selectedSideEffects = new List<EnchantmentSettings>();
        readonly List<IEntityEffect> powerTemplates = new List<IEntityEffect>();
        readonly List<IEntityEffect> sideTemplates = new List<IEntityEffect>();
        readonly List<EnchantmentSettings> allPowerEnchantments = new List<EnchantmentSettings>();
        readonly List<EnchantmentSettings> allSideEnchantments = new List<EnchantmentSettings>();
        readonly List<IEntityEffect> catalogEffects = new List<IEntityEffect>();
        readonly List<EnchantmentSettings> secondaryOptions = new List<EnchantmentSettings>();

        readonly GamepadMenuNavigator navigator = new GamepadMenuNavigator();

        UiMode mode = UiMode.Main;
        CatalogTab catalogTab = CatalogTab.Powers;
        DaggerfallUnityItem selectedItem;
        string customName = string.Empty;
        bool nameManuallySet;
        bool modernBuilt;
        bool selectedArmed;

        int visibleSelectedRows = 4;
        int visibleCatalogRows = 5;
        int itemPickFocus;
        int itemPickScroll;
        int selectedFocus;
        int selectedScroll;
        int catalogFocus;
        int catalogScroll;
        int secondaryFocus;
        int secondaryScroll;

        public ModernItemMakerOverlay(IUserInterfaceManager uiManager, DaggerfallBaseWindow previous = null)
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

            // Keep classic name label alive off-screen so any base callbacks stay safe
            itemNameLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(-2000, -2000), string.Empty, NativePanel);
            itemNameLabel.Enabled = false;

            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            float width = unfolded ? 310f : 300f;
            float height = unfolded ? 175f : 168f;

            card = ModernMenuStyle.MakeCard(new Vector2(width, height));
            NativePanel.Components.Add(card);

            // Top bar: name + capacity + gold
            nameBtn = DaggerfallUI.AddButton(new Rect(6, 3, width * 0.34f, 14), card);
            nameBtn.BackgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.75f);
            nameBtn.Outline.Enabled = true;
            nameBtn.Outline.Color = new Color(ModernMenuStyle.Gold.r, ModernMenuStyle.Gold.g, ModernMenuStyle.Gold.b, 0.55f);
            nameBtn.OnMouseClick += (s, p) => PromptRename();
            nameLabel = ModernMenuStyle.Label(nameBtn, new Vector2(3, 2), "Select an item", ModernMenuStyle.GoldSoft, HeaderScale);
            nameLabel.MaxWidth = (int)(width * 0.34f - 6);
            nameLabel.WrapText = false;

            capacityTrack = new Panel
            {
                Position = new Vector2(width * 0.36f, 4),
                Size = new Vector2(width * 0.22f, 8),
                BackgroundColor = ModernMenuStyle.BarTrack
            };
            card.Components.Add(capacityTrack);
            capacityFill = new Panel
            {
                Position = Vector2.zero,
                Size = new Vector2(0, 8),
                BackgroundColor = ModernMenuStyle.Better
            };
            capacityTrack.Components.Add(capacityFill);
            capacityLabel = ModernMenuStyle.Label(card, new Vector2(width * 0.36f, 13), "0/0 pts", ModernMenuStyle.MutedText, BodyScale);

            goldPill = ModernMenuStyle.Label(card, new Vector2(width * 0.60f, 3), "0 gp", ModernMenuStyle.GoldSoft, BodyScale);
            goldPill.Size = new Vector2(width - 54 - width * 0.60f - 4f, 10);
            goldOwnedLabel = ModernMenuStyle.Label(card, new Vector2(width * 0.60f, 13), string.Empty, ModernMenuStyle.MutedText, BodyScale);
            goldOwnedLabel.Size = new Vector2(width - 54 - width * 0.60f - 4f, 9);

            closeBtn = ModernMenuStyle.MakeButton(
                card,
                new Rect(width - 50, 3, 46, 13),
                "X Close",
                new Color(0.22f, 0.1f, 0.1f, 0.95f));
            closeBtn.Label.TextScale = ButtonScale;
            closeBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                CloseWindow();
            };
            closeBtn.Enabled = IsTouchUiActive();

            float leftW = width * 0.46f - 8f;
            float rightX = leftW + 10f;
            float rightW = width - rightX - 6f;
            float colTop = 22f;
            float colH = height - PromptH - SummaryH - colTop - 2f;

            leftCol = new Panel
            {
                Position = new Vector2(6, colTop),
                Size = new Vector2(leftW, colH),
                BackgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.6f)
            };
            card.Components.Add(leftCol);

            rightCol = new Panel
            {
                Position = new Vector2(rightX, colTop),
                Size = new Vector2(rightW, colH),
                BackgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.6f)
            };
            rightCol.Outline.Enabled = true;
            rightCol.Outline.Color = new Color(ModernMenuStyle.Gold.r, ModernMenuStyle.Gold.g, ModernMenuStyle.Gold.b, 0.45f);
            card.Components.Add(rightCol);

            pickItemBtn = ModernMenuStyle.MakeButton(leftCol, new Rect(3, 2, leftW - 6, 13), "Y - Pick Item", new Color(0.12f, 0.13f, 0.18f, 0.95f));
            pickItemBtn.OnMouseClick += (s, p) => OpenItemPick();
            pickItemBtn.Label.TextScale = ButtonScale;

            selectedHeader = ModernMenuStyle.Label(leftCol, new Vector2(4, 16), "Selected", ModernMenuStyle.Gold, HeaderScale);
            selectedHeader.Size = new Vector2(leftW - 70, 11);
            selectedHeader.MaxWidth = (int)(leftW - 70);
            selectedRangeLabel = ModernMenuStyle.Label(leftCol, new Vector2(leftW - 66, 17), string.Empty, ModernMenuStyle.MutedText, BodyScale);
            selectedRangeLabel.Size = new Vector2(32, 10);

            selectedScrollUpBtn = ModernMenuStyle.MakeButton(
                leftCol,
                new Rect(leftW - 30, 16, 13, 11),
                "^",
                new Color(0.12f, 0.14f, 0.18f, 0.95f));
            selectedScrollUpBtn.Label.TextScale = ButtonScale;
            selectedScrollUpBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                ScrollSelected(-1);
            };
            selectedScrollDownBtn = ModernMenuStyle.MakeButton(
                leftCol,
                new Rect(leftW - 15, 16, 13, 11),
                "v",
                new Color(0.12f, 0.14f, 0.18f, 0.95f));
            selectedScrollDownBtn.Label.TextScale = ButtonScale;
            selectedScrollDownBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                ScrollSelected(1);
            };

            float selectedViewTop = 28f;
            float removeH = 13f;
            float selectedViewH = colH - selectedViewTop - removeH - 4f;
            visibleSelectedRows = Mathf.Max(3, Mathf.FloorToInt(selectedViewH / SelectedRowH));
            selectedViewH = visibleSelectedRows * SelectedRowH;

            selectedViewport = new Panel
            {
                Position = new Vector2(3, selectedViewTop),
                Size = new Vector2(leftW - 6, selectedViewH),
                BackgroundColor = Color.clear
            };
            leftCol.Components.Add(selectedViewport);
            ClipTo(selectedViewport, selectedViewport);

            for (int i = 0; i < visibleSelectedRows; i++)
            {
                Button row = DaggerfallUI.AddButton(new Rect(0, i * SelectedRowH, leftW - 6, SelectedRowH - 1f), selectedViewport);
                row.BackgroundColor = new Color(0.08f, 0.09f, 0.12f, 0.85f);
                int captured = i;
                row.OnMouseClick += (s, p) => HandleSelectedRowTap(selectedScroll + captured);
                ClipTo(row, selectedViewport);
                selectedRows.Add(row);
                TextLabel lbl = ModernMenuStyle.Label(row, new Vector2(3, 2), string.Empty, ModernMenuStyle.BodyText, BodyScale);
                lbl.WrapText = true;
                lbl.WrapWords = true;
                lbl.MaxWidth = (int)(leftW - 40);
                ClipTo(lbl, selectedViewport);
                selectedLabels.Add(lbl);
                TextLabel cost = ModernMenuStyle.Label(row, new Vector2(leftW - 34, 2), string.Empty, ModernMenuStyle.MutedText, BodyScale);
                ClipTo(cost, selectedViewport);
                selectedCostLabels.Add(cost);
            }

            removeBtn = ModernMenuStyle.MakeButton(
                leftCol,
                new Rect(3, colH - removeH - 2f, leftW - 6, removeH),
                "Remove",
                new Color(0.22f, 0.1f, 0.1f, 0.95f));
            removeBtn.Label.TextScale = ButtonScale;
            removeBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                TryRemoveFocusedEnchantment();
            };

            powersTabBtn = ModernMenuStyle.MakeButton(rightCol, new Rect(3, 2, (rightW - 10) * 0.5f, 13), "Powers", new Color(0.14f, 0.12f, 0.06f, 0.95f));
            powersTabBtn.OnMouseClick += (s, p) => { catalogTab = CatalogTab.Powers; catalogFocus = 0; catalogScroll = 0; RebuildCatalogList(); RefreshAll(); };
            powersTabBtn.Label.TextScale = ButtonScale;

            sideTabBtn = ModernMenuStyle.MakeButton(rightCol, new Rect(6 + (rightW - 10) * 0.5f, 2, (rightW - 10) * 0.5f, 13), "Side Effects", new Color(0.12f, 0.13f, 0.18f, 0.95f));
            sideTabBtn.OnMouseClick += (s, p) => { catalogTab = CatalogTab.SideEffects; catalogFocus = 0; catalogScroll = 0; RebuildCatalogList(); RefreshAll(); };
            sideTabBtn.Label.TextScale = ButtonScale;

            catalogHeader = ModernMenuStyle.Label(rightCol, new Vector2(4, 16), "Catalog", ModernMenuStyle.Gold, HeaderScale);
            catalogHeader.Size = new Vector2(rightW - 70, 11);
            catalogHeader.MaxWidth = (int)(rightW - 70);
            catalogRangeLabel = ModernMenuStyle.Label(rightCol, new Vector2(rightW - 66, 17), string.Empty, ModernMenuStyle.MutedText, BodyScale);
            catalogRangeLabel.Size = new Vector2(32, 10);

            catalogScrollUpBtn = ModernMenuStyle.MakeButton(
                rightCol,
                new Rect(rightW - 30, 16, 13, 11),
                "^",
                new Color(0.12f, 0.14f, 0.18f, 0.95f));
            catalogScrollUpBtn.Label.TextScale = ButtonScale;
            catalogScrollUpBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                ScrollCatalog(-1);
            };
            catalogScrollDownBtn = ModernMenuStyle.MakeButton(
                rightCol,
                new Rect(rightW - 15, 16, 13, 11),
                "v",
                new Color(0.12f, 0.14f, 0.18f, 0.95f));
            catalogScrollDownBtn.Label.TextScale = ButtonScale;
            catalogScrollDownBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                ScrollCatalog(1);
            };

            float catalogViewTop = 28f;
            float catalogViewH = colH - catalogViewTop - 2f;
            visibleCatalogRows = Mathf.Max(3, Mathf.FloorToInt(catalogViewH / CatalogRowH));
            catalogViewH = visibleCatalogRows * CatalogRowH;

            catalogViewport = new Panel
            {
                Position = new Vector2(3, catalogViewTop),
                Size = new Vector2(rightW - 6, catalogViewH),
                BackgroundColor = Color.clear
            };
            rightCol.Components.Add(catalogViewport);
            ClipTo(catalogViewport, catalogViewport);

            for (int i = 0; i < visibleCatalogRows; i++)
            {
                Button row = DaggerfallUI.AddButton(new Rect(0, i * CatalogRowH, rightW - 6, CatalogRowH - 1f), catalogViewport);
                row.BackgroundColor = new Color(0.08f, 0.09f, 0.12f, 0.85f);
                int captured = i;
                row.OnMouseClick += (s, p) =>
                {
                    int abs = catalogScroll + captured;
                    if (abs >= 0 && abs < catalogEffects.Count)
                    {
                        catalogFocus = abs;
                        mode = UiMode.Catalog;
                        ActivateCatalogSelection();
                    }
                };
                ClipTo(row, catalogViewport);
                catalogRows.Add(row);
                TextLabel name = ModernMenuStyle.Label(row, new Vector2(3, 1), string.Empty, ModernMenuStyle.BodyText, BodyScale);
                name.MaxWidth = (int)(rightW - 48);
                ClipTo(name, catalogViewport);
                catalogLabels.Add(name);
                TextLabel cost = ModernMenuStyle.Label(row, new Vector2(rightW - 44, 1), string.Empty, ModernMenuStyle.MutedText, BodyScale);
                ClipTo(cost, catalogViewport);
                catalogCostLabels.Add(cost);
            }

            summaryPanel = new Panel
            {
                Position = new Vector2(6, height - PromptH - SummaryH),
                Size = new Vector2(width - 12, SummaryH - 1f),
                BackgroundColor = new Color(0.04f, 0.05f, 0.08f, 0.96f)
            };
            summaryPanel.Outline.Enabled = true;
            summaryPanel.Outline.Color = new Color(ModernMenuStyle.Gold.r, ModernMenuStyle.Gold.g, ModernMenuStyle.Gold.b, 0.4f);
            card.Components.Add(summaryPanel);
            ClipTo(summaryPanel, summaryPanel);

            summaryLabel = ModernMenuStyle.Label(summaryPanel, new Vector2(4, 2), string.Empty, ModernMenuStyle.MutedText, BodyScale);
            summaryLabel.WrapText = true;
            summaryLabel.WrapWords = true;
            summaryLabel.MaxWidth = (int)(width - 78);
            ClipTo(summaryLabel, summaryPanel);

            soulBoundLabel = ModernMenuStyle.Label(summaryPanel, new Vector2(4, 16), string.Empty, ModernMenuStyle.GoldSoft, BodyScale);
            soulBoundLabel.WrapText = true;
            soulBoundLabel.WrapWords = true;
            soulBoundLabel.MaxWidth = (int)(width - 78);
            soulBoundLabel.Enabled = false;
            ClipTo(soulBoundLabel, summaryPanel);

            enchantTouchBtn = ModernMenuStyle.MakeButton(summaryPanel, new Rect(width - 70, 8, 52, 13), "Enchant", new Color(0.18f, 0.16f, 0.08f, 0.95f));
            enchantTouchBtn.OnMouseClick += (s, p) => EnchantItem();
            enchantTouchBtn.Label.TextScale = ButtonScale;

            promptBar = new Panel
            {
                Position = new Vector2(0, height - PromptH),
                Size = new Vector2(width, PromptH),
                // Fully opaque bottom bar so controller bindings stay readable on Fold 8.
                BackgroundColor = new Color(0.02f, 0.03f, 0.06f, 1f)
            };
            card.Components.Add(promptBar);
            promptLabel = ModernMenuStyle.Label(promptBar, new Vector2(4, 3), string.Empty, ModernMenuStyle.BodyText, ButtonScale);
            promptLabel.MaxWidth = (int)(width - 8);

            BuildOverlay(width, height);

            modernBuilt = true;
            EnumerateEnchantments();
            RebuildCatalogList();
            RefreshEligibleItems();
            RefreshAll();
        }

        void BuildOverlay(float width, float height)
        {
            overlayPanel = new Panel
            {
                Position = Vector2.zero,
                Size = new Vector2(width, height),
                BackgroundColor = new Color(0.02f, 0.03f, 0.05f, 0.92f),
                Enabled = false
            };
            card.Components.Add(overlayPanel);

            overlayTitleLabel = ModernMenuStyle.Label(overlayPanel, new Vector2(10, 4), "Pick Item", ModernMenuStyle.GoldSoft, HeaderScale);
            overlayTitleLabel.Size = new Vector2(width - 120, 12);
            overlayRangeLabel = ModernMenuStyle.Label(overlayPanel, new Vector2(10, 17), string.Empty, ModernMenuStyle.MutedText, BodyScale);
            overlayRangeLabel.Size = new Vector2(width - 90, 10);

            overlayScrollUpBtn = ModernMenuStyle.MakeButton(
                overlayPanel,
                new Rect(width - 78, 4, 13, 12),
                "^",
                new Color(0.12f, 0.14f, 0.18f, 0.95f));
            overlayScrollUpBtn.Label.TextScale = ButtonScale;
            overlayScrollUpBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                ScrollOverlay(-1);
            };
            overlayScrollDownBtn = ModernMenuStyle.MakeButton(
                overlayPanel,
                new Rect(width - 63, 4, 13, 12),
                "v",
                new Color(0.12f, 0.14f, 0.18f, 0.95f));
            overlayScrollDownBtn.Label.TextScale = ButtonScale;
            overlayScrollDownBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                ScrollOverlay(1);
            };

            overlayBackBtn = ModernMenuStyle.MakeButton(
                overlayPanel,
                new Rect(width - 46, 3, 40, 13),
                "Back",
                new Color(0.22f, 0.1f, 0.1f, 0.95f));
            overlayBackBtn.Label.TextScale = ButtonScale;
            overlayBackBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                HandleBack();
            };

            for (int i = 0; i < VisibleItemRows; i++)
            {
                Button row = DaggerfallUI.AddButton(new Rect(10, 30 + i * 18, width - 20, 16), overlayPanel);
                row.BackgroundColor = new Color(0.1f, 0.11f, 0.14f, 0.95f);
                int captured = i;
                row.OnMouseClick += (s, p) =>
                {
                    int abs = itemPickScroll + captured;
                    if (mode == UiMode.ItemPick && abs >= 0 && abs < eligibleItems.Count)
                    {
                        itemPickFocus = abs;
                        ConfirmItemPick();
                    }
                    else if (mode == UiMode.Secondary && abs >= 0 && abs < secondaryOptions.Count)
                    {
                        secondaryFocus = abs;
                        ConfirmSecondary();
                    }
                };
                itemPickRows.Add(row);
                TextLabel lbl = ModernMenuStyle.Label(row, new Vector2(4, 3), string.Empty, ModernMenuStyle.BodyText, BodyScale);
                lbl.MaxWidth = (int)(width - 28);
                itemPickLabels.Add(lbl);
            }
        }

        static void ClipTo(BaseScreenComponent component, Panel viewport)
        {
            if (component == null || viewport == null)
                return;
            component.RestrictedRenderAreaCoordinateType = BaseScreenComponent.RestrictedRenderArea_CoordinateType.CustomParent;
            component.RestrictedRenderAreaCustomParent = viewport;
        }

        static bool IsTouchUiActive()
        {
            return AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity;
        }

        public override void OnPush()
        {
            if (!IsSetup)
                return;

            selectedItem = null;
            selectedPowers.Clear();
            selectedSideEffects.Clear();
            customName = string.Empty;
            nameManuallySet = false;
            // Start in Catalog so D-pad Up/Down immediately scrolls Powers / Side Effects.
            mode = UiMode.Catalog;
            catalogTab = CatalogTab.Powers;
            selectedFocus = PickItemFocusSlot;
            selectedScroll = 0;
            selectedArmed = false;
            catalogFocus = 0;
            catalogScroll = 0;
            EnumerateEnchantments();
            RebuildCatalogList();
            RefreshEligibleItems();
            RefreshAll();
        }

        public override void Update()
        {
            if (!IsSetup || !modernBuilt)
            {
                base.Update();
                return;
            }

            ParentPanel.Update();
            RefreshChrome();
            RefreshPrompt();

            if (IsTouchUiActive())
            {
                if (InputManager.Instance != null && InputManager.Instance.GetBackButtonUp())
                    HandleBack();
                return;
            }

            switch (mode)
            {
                case UiMode.ItemPick: HandleItemPickInput(); break;
                case UiMode.Secondary: HandleSecondaryInput(); break;
                case UiMode.Catalog:
                case UiMode.Main:
                default: HandleMainInput(); break;
            }
        }

        #endregion

        #region Enchantment Data

        void EnumerateEnchantments()
        {
            powerTemplates.Clear();
            sideTemplates.Clear();
            allPowerEnchantments.Clear();
            allSideEnchantments.Clear();

            EntityEffectBroker broker = GameManager.Instance.EntityEffectBroker;
            if (broker == null)
                return;

            List<IEntityEffect> templates = broker.GetEnchantmentEffectTemplates(true);
            var powerKeys = new HashSet<string>();
            var sideKeys = new HashSet<string>();

            foreach (IEntityEffect effect in templates)
            {
                EnchantmentSettings[] settings = effect.GetEnchantmentSettings();
                if (settings == null || settings.Length == 0)
                    continue;

                foreach (EnchantmentSettings enchantment in settings)
                {
                    if (enchantment.EnchantCost > 0)
                    {
                        allPowerEnchantments.Add(enchantment);
                        if (!powerKeys.Contains(effect.Key))
                        {
                            powerKeys.Add(effect.Key);
                            powerTemplates.Add(effect);
                        }
                    }
                    else
                    {
                        allSideEnchantments.Add(enchantment);
                        if (!sideKeys.Contains(effect.Key))
                        {
                            sideKeys.Add(effect.Key);
                            sideTemplates.Add(effect);
                        }
                    }
                }
            }
        }

        void RebuildCatalogList()
        {
            catalogEffects.Clear();
            List<IEntityEffect> source = catalogTab == CatalogTab.Powers ? powerTemplates : sideTemplates;
            if (selectedItem == null)
            {
                catalogEffects.AddRange(source);
                return;
            }

            EnchantmentSettings[] currentPowers = selectedPowers.ToArray();
            EnchantmentSettings[] currentSides = selectedSideEffects.ToArray();

            foreach (IEntityEffect effect in source)
            {
                if (!effect.HasItemMakerFlags(ItemMakerFlags.AllowMultiplePrimaryInstances)
                    && ContainsEnchantmentKey(effect.Key))
                    continue;
                if (effect.HasItemMakerFlags(ItemMakerFlags.WeaponOnly) && selectedItem.ItemGroup != ItemGroups.Weapons)
                    continue;
                if (effect.IsEnchantmentExclusiveTo(currentPowers) || effect.IsEnchantmentExclusiveTo(currentSides))
                    continue;
                catalogEffects.Add(effect);
            }
        }

        bool ContainsEnchantmentKey(string effectKey)
        {
            for (int i = 0; i < selectedPowers.Count; i++)
                if (selectedPowers[i].EffectKey == effectKey) return true;
            for (int i = 0; i < selectedSideEffects.Count; i++)
                if (selectedSideEffects[i].EffectKey == effectKey) return true;
            return false;
        }

        bool ContainsEnchantmentSettings(EnchantmentSettings enchantment)
        {
            for (int i = 0; i < selectedPowers.Count; i++)
                if (selectedPowers[i].Equals(enchantment)) return true;
            for (int i = 0; i < selectedSideEffects.Count; i++)
                if (selectedSideEffects[i].Equals(enchantment)) return true;
            return false;
        }

        int TotalEnchantmentCost()
        {
            // Classic capacity: exclude forced children (ParentEnchantment != 0)
            int total = 0;
            for (int i = 0; i < selectedPowers.Count; i++)
            {
                if (selectedPowers[i].ParentEnchantment != 0) continue;
                total += selectedPowers[i].EnchantCost;
            }
            for (int i = 0; i < selectedSideEffects.Count; i++)
            {
                if (selectedSideEffects[i].ParentEnchantment != 0) continue;
                total += selectedSideEffects[i].EnchantCost;
            }
            return total;
        }

        int TotalGoldCost()
        {
            // Classic gold: all powers including forced x 10 (side effects do not add gold)
            int powerGold = 0;
            for (int i = 0; i < selectedPowers.Count; i++)
                powerGold += selectedPowers[i].EnchantCost;
            return powerGold * 10;
        }

        int SelectedCount()
        {
            return selectedPowers.Count + selectedSideEffects.Count;
        }

        EnchantmentSettings GetSelectedAt(int index)
        {
            if (index < 0) return default(EnchantmentSettings);
            if (index < selectedPowers.Count)
                return selectedPowers[index];
            int sideIdx = index - selectedPowers.Count;
            if (sideIdx >= 0 && sideIdx < selectedSideEffects.Count)
                return selectedSideEffects[sideIdx];
            return default(EnchantmentSettings);
        }

        bool SelectedHasSoulBound()
        {
            string key = EnchantmentTypes.SoulBound.ToString();
            for (int i = 0; i < selectedPowers.Count; i++)
            {
                if (selectedPowers[i].ClassicType == EnchantmentTypes.SoulBound || selectedPowers[i].EffectKey == key)
                    return true;
            }
            for (int i = 0; i < selectedSideEffects.Count; i++)
            {
                if (selectedSideEffects[i].ClassicType == EnchantmentTypes.SoulBound || selectedSideEffects[i].EffectKey == key)
                    return true;
            }
            return false;
        }

        bool CatalogHighlightsSoulBound()
        {
            if (mode != UiMode.Catalog && mode != UiMode.Secondary)
                return false;
            if (catalogFocus < 0 || catalogFocus >= catalogEffects.Count)
                return false;
            IEntityEffect effect = catalogEffects[catalogFocus];
            return effect != null && effect.Key == EnchantmentTypes.SoulBound.ToString();
        }

        /// <summary>
        /// Matches SoulBound.EnumerateFilledTraps: player inventory soul traps plus filled Azura's Star.
        /// Wagon is not counted by classic Item Maker / SoulBound consumption.
        /// </summary>
        int CountFilledSoulGems()
        {
            PlayerEntity player = GameManager.Instance.PlayerEntity;
            if (player == null || player.Items == null)
                return 0;

            int count = 0;
            for (int i = 0; i < player.Items.Count; i++)
            {
                DaggerfallUnityItem item = player.Items.GetItem(i);
                if (item != null
                    && item.IsOfTemplate(ItemGroups.MiscItems, (int)MiscItems.Soul_trap)
                    && item.TrappedSoulType != MobileTypes.None)
                    count++;
            }

            List<DaggerfallUnityItem> amulets = player.Items.SearchItems(ItemGroups.Jewellery, (int)Jewellery.Amulet);
            if (amulets != null)
            {
                for (int i = 0; i < amulets.Count; i++)
                {
                    DaggerfallUnityItem amulet = amulets[i];
                    if (amulet != null
                        && amulet.ContainsEnchantment(EnchantmentTypes.SpecialArtifactEffect, (short)ArtifactsSubTypes.Azuras_Star)
                        && amulet.TrappedSoulType != MobileTypes.None)
                        count++;
                }
            }
            return count;
        }

        #endregion

        #region Item Picker

        void RefreshEligibleItems()
        {
            eligibleItems.Clear();
            PlayerEntity player = GameManager.Instance.PlayerEntity;
            if (player == null || player.Items == null)
                return;

            for (int i = 0; i < player.Items.Count; i++)
            {
                DaggerfallUnityItem item = player.Items.GetItem(i);
                if (item == null || item == selectedItem || item.IsEnchanted || item.IsPotion)
                    continue;
                if (IsEnchantable(item))
                    eligibleItems.Add(item);
            }
        }

        static bool IsEnchantable(DaggerfallUnityItem item)
        {
            bool isWeaponOrArmor =
                (item.ItemGroup == ItemGroups.Weapons || item.ItemGroup == ItemGroups.Armor) &&
                !item.IsOfTemplate(ItemGroups.Weapons, (int)Weapons.Arrow);
            if (isWeaponOrArmor)
                return true;
            if (item.IsIngredient && item.ItemGroup == ItemGroups.Gems)
                return true;
            switch (item.ItemGroup)
            {
                case ItemGroups.MensClothing:
                case ItemGroups.WomensClothing:
                case ItemGroups.Jewellery:
                    return true;
                default:
                    return false;
            }
        }

        void OpenItemPick()
        {
            RefreshEligibleItems();
            if (eligibleItems.Count == 0)
            {
                DaggerfallUI.MessageBox("You have no items that can be enchanted.");
                return;
            }
            mode = UiMode.ItemPick;
            itemPickFocus = 0;
            itemPickScroll = 0;
            selectedArmed = false;
            overlayPanel.Enabled = true;
            RefreshOverlayList();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        void ConfirmItemPick()
        {
            if (itemPickFocus < 0 || itemPickFocus >= eligibleItems.Count)
                return;
            selectedItem = eligibleItems[itemPickFocus];
            selectedPowers.Clear();
            selectedSideEffects.Clear();
            nameManuallySet = false;
            customName = AutogenName();
            // Return to catalog so Up/Down immediately browses powers again.
            mode = UiMode.Catalog;
            selectedFocus = PickItemFocusSlot;
            selectedScroll = 0;
            selectedArmed = false;
            overlayPanel.Enabled = false;
            RebuildCatalogList();
            RefreshAll();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        #endregion

        #region Catalog / Add / Remove

        void ActivateCatalogSelection()
        {
            if (selectedItem == null)
            {
                DaggerfallUI.MessageBox(1653); // must have item selected
                mode = UiMode.Main;
                return;
            }
            if (SelectedCount() >= MaxEnchantSlots)
            {
                DaggerfallUI.MessageBox(catalogTab == CatalogTab.Powers ? 1657 : 1658);
                mode = UiMode.Main;
                return;
            }
            if (catalogFocus < 0 || catalogFocus >= catalogEffects.Count)
                return;

            IEntityEffect effect = catalogEffects[catalogFocus];
            EnchantmentSettings[] filtered = GetFilteredEnchantments(effect);

            if (filtered.Length == 1 && filtered[0].ClassicType != EnchantmentTypes.SoulBound)
            {
                AddEnchantmentSettings(filtered[0]);
                // Stay in Catalog so Up/Down keeps browsing powers after an add.
                mode = UiMode.Catalog;
                selectedArmed = false;
                RebuildCatalogList();
                RefreshAll();
                return;
            }

            if (effect.HasItemMakerFlags(ItemMakerFlags.AlphaSortSecondaryList))
                filtered = filtered.OrderBy(o => o.SecondaryDisplayName).ToArray();

            secondaryOptions.Clear();
            EnchantmentSettings[] currentPowers = selectedPowers.ToArray();
            EnchantmentSettings[] currentSides = selectedSideEffects.ToArray();
            foreach (EnchantmentSettings enchantment in filtered)
            {
                if (!effect.HasItemMakerFlags(ItemMakerFlags.AllowMultipleSecondaryInstances)
                    && ContainsEnchantmentSettings(enchantment))
                    continue;

                EnchantmentParam comparerParam = new EnchantmentParam
                {
                    ClassicParam = enchantment.ClassicParam,
                    CustomParam = enchantment.CustomParam
                };
                if (effect.IsEnchantmentExclusiveTo(currentPowers, comparerParam)
                    || effect.IsEnchantmentExclusiveTo(currentSides, comparerParam))
                    continue;

                secondaryOptions.Add(enchantment);
            }

            if (secondaryOptions.Count == 0)
            {
                mode = UiMode.Main;
                return;
            }

            mode = UiMode.Secondary;
            secondaryFocus = 0;
            secondaryScroll = 0;
            selectedArmed = false;
            overlayPanel.Enabled = true;
            RefreshOverlayList();
        }

        EnchantmentSettings[] GetFilteredEnchantments(IEntityEffect effect)
        {
            List<EnchantmentSettings> source = catalogTab == CatalogTab.Powers ? allPowerEnchantments : allSideEnchantments;
            return source.Where(e => e.EffectKey == effect.Key).ToArray();
        }

        void ConfirmSecondary()
        {
            if (secondaryFocus < 0 || secondaryFocus >= secondaryOptions.Count)
                return;

            EnchantmentSettings enchantmentSettings = secondaryOptions[secondaryFocus];
            IEntityEffect enchantmentEffect = GameManager.Instance.EntityEffectBroker.GetEffectTemplate(enchantmentSettings.EffectKey);
            EnchantmentParam enchantmentParam = new EnchantmentParam
            {
                ClassicParam = enchantmentSettings.ClassicParam,
                CustomParam = enchantmentSettings.CustomParam
            };

            EnchantmentSettings[] forcedPowers = null;
            EnchantmentSettings[] forcedSideEffects = null;
            ForcedEnchantmentSet? forcedSet = enchantmentEffect != null
                ? enchantmentEffect.GetForcedEnchantments(enchantmentParam)
                : null;
            if (forcedSet != null)
            {
                SortForcedEnchantments(enchantmentSettings, forcedSet.Value, out forcedPowers, out forcedSideEffects);
                int forcedCount = (forcedPowers != null ? forcedPowers.Length : 0)
                    + (forcedSideEffects != null ? forcedSideEffects.Length : 0);
                if (SelectedCount() + forcedCount + 1 > MaxEnchantSlots)
                {
                    DaggerfallUI.MessageBox(TextManager.Instance.GetLocalizedText("noRoomInItem"));
                    return;
                }
            }

            AddEnchantmentSettings(enchantmentSettings);
            AddForcedPowers(forcedPowers);
            AddForcedSideEffects(forcedSideEffects);

            mode = UiMode.Catalog;
            selectedArmed = false;
            overlayPanel.Enabled = false;
            RebuildCatalogList();
            MaybeAutogenName();
            RefreshAll();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        void SortForcedEnchantments(EnchantmentSettings parent, ForcedEnchantmentSet set,
            out EnchantmentSettings[] forcedPowersOut, out EnchantmentSettings[] forcedSideEffectsOut)
        {
            var forcedPowers = new List<EnchantmentSettings>();
            var forcedSides = new List<EnchantmentSettings>();
            if (set.forcedEffects != null)
            {
                foreach (ForcedEnchantment forced in set.forcedEffects)
                {
                    IEntityEffect effect = GameManager.Instance.EntityEffectBroker.GetEffectTemplate(forced.key);
                    if (effect == null) continue;
                    EnchantmentSettings? settings = effect.GetEnchantmentSettings(forced.param);
                    if (settings == null) continue;
                    EnchantmentSettings forcedSettings = settings.Value;
                    forcedSettings.ParentEnchantment = parent.GetHashCode();
                    if (forcedSettings.EnchantCost > 0)
                        forcedPowers.Add(forcedSettings);
                    else
                        forcedSides.Add(forcedSettings);
                }
            }
            forcedPowersOut = forcedPowers.ToArray();
            forcedSideEffectsOut = forcedSides.ToArray();
        }

        void AddEnchantmentSettings(EnchantmentSettings enchantment)
        {
            if (enchantment.EnchantCost > 0)
                selectedPowers.Add(enchantment);
            else
                selectedSideEffects.Add(enchantment);
        }

        void AddForcedPowers(EnchantmentSettings[] powerEnchantments)
        {
            if (powerEnchantments == null) return;
            for (int i = 0; i < powerEnchantments.Length; i++)
                selectedPowers.Add(powerEnchantments[i]);
        }

        void AddForcedSideEffects(EnchantmentSettings[] sideEffectEnchantments)
        {
            if (sideEffectEnchantments == null) return;
            for (int i = 0; i < sideEffectEnchantments.Length; i++)
                selectedSideEffects.Add(sideEffectEnchantments[i]);
        }

        void HandleSelectedRowTap(int abs)
        {
            int total = SelectedCount();
            if (abs < 0 || abs >= total)
                return;

            // First tap / tap of a different row only focuses. Second tap on the armed row removes.
            if (mode == UiMode.Main && selectedFocus == abs && selectedArmed)
            {
                RemoveFocusedEnchantment();
                return;
            }

            selectedFocus = abs;
            mode = UiMode.Main;
            selectedArmed = true;
            EnsureSelectedVisible();
            RefreshAll();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        void TryRemoveFocusedEnchantment()
        {
            if (SelectedCount() <= 0 || selectedFocus < 0 || selectedFocus >= SelectedCount())
                return;
            RemoveFocusedEnchantment();
        }

        void RemoveFocusedEnchantment()
        {
            int total = SelectedCount();
            if (total == 0 || selectedFocus < 0 || selectedFocus >= total)
                return;

            EnchantmentSettings removed = GetSelectedAt(selectedFocus);
            int parentHash = removed.GetHashCode();

            if (selectedFocus < selectedPowers.Count)
                selectedPowers.RemoveAt(selectedFocus);
            else
                selectedSideEffects.RemoveAt(selectedFocus - selectedPowers.Count);

            // Remove forced children keyed by parent hash
            selectedPowers.RemoveAll(e => e.ParentEnchantment == parentHash);
            selectedSideEffects.RemoveAll(e => e.ParentEnchantment == parentHash);

            selectedArmed = false;
            if (SelectedCount() <= 0)
            {
                selectedFocus = PickItemFocusSlot;
                selectedScroll = 0;
                mode = UiMode.Catalog;
            }
            else
            {
                selectedFocus = Mathf.Clamp(selectedFocus, 0, SelectedCount() - 1);
                EnsureSelectedVisible();
            }
            RebuildCatalogList();
            MaybeAutogenName();
            RefreshAll();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        #endregion

        #region Enchant / Rename / Autogen

        void EnchantItem()
        {
            const int notEnoughGold = 1650;
            const int notEnoughEnchantmentPower = 1651;
            const int itemEnchanted = 1652;
            const int itemMustBeSelected = 1653;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);

            if (selectedItem == null)
            {
                DaggerfallUI.MessageBox(itemMustBeSelected);
                return;
            }
            if (SelectedCount() == 0)
            {
                DaggerfallUI.MessageBox(TextManager.Instance.GetLocalizedText("noEnchantments"));
                return;
            }

            int totalEnchantmentCost = TotalEnchantmentCost();
            int totalGoldCost = TotalGoldCost();
            int itemPower = selectedItem.GetEnchantmentPower();
            PlayerEntity player = GameManager.Instance.PlayerEntity;

            if (player.GetGoldAmount() < totalGoldCost)
            {
                DaggerfallUI.MessageBox(notEnoughGold);
                return;
            }
            if (itemPower < totalEnchantmentCost)
            {
                DaggerfallUI.MessageBox(notEnoughEnchantmentPower);
                return;
            }

            player.DeductGoldAmount(totalGoldCost);
            DaggerfallUI.MessageBox(itemEnchanted);

            if (selectedItem.IsAStack())
                selectedItem = player.Items.SplitStack(selectedItem, 1);

            var combined = new List<EnchantmentSettings>();
            combined.AddRange(selectedPowers);
            combined.AddRange(selectedSideEffects);
            selectedItem.SetEnchantments(combined.ToArray(), player);

            string finalName = string.IsNullOrEmpty(customName) ? selectedItem.shortName : customName;
            selectedItem.RenameItem(finalName);
            itemNameLabel.Text = finalName;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.MakeItem);

            if (ModernQuestToast.Instance != null)
                ModernQuestToast.Show(string.Format("Enchanted {0}!", finalName), 3.5f);

            selectedItem = null;
            selectedPowers.Clear();
            selectedSideEffects.Clear();
            customName = string.Empty;
            nameManuallySet = false;
            selectedArmed = false;
            selectedScroll = 0;
            RebuildCatalogList();
            RefreshEligibleItems();
            RefreshAll();
        }

        void PromptRename()
        {
            if (selectedItem == null)
                return;
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            DaggerfallInputMessageBox mb = new DaggerfallInputMessageBox(uiManager, this);
            mb.TextBox.Text = string.IsNullOrEmpty(customName) ? AutogenName() : customName;
            mb.SetTextBoxLabel(TextManager.Instance.GetLocalizedText("enterNewName"));
            mb.OnGotUserInput += (sender, input) =>
            {
                if (!string.IsNullOrEmpty(input))
                {
                    customName = input;
                    nameManuallySet = true;
                    itemNameLabel.Text = input;
                    RefreshHeader();
                }
            };
            mb.Show();
        }

        void MaybeAutogenName()
        {
            if (nameManuallySet || selectedItem == null)
                return;
            customName = AutogenName();
        }

        string AutogenName()
        {
            if (selectedItem == null)
                return string.Empty;

            string prefix = string.Empty;
            if (selectedPowers.Count > 0)
            {
                string secondary = selectedPowers[0].SecondaryDisplayName;
                string primary = selectedPowers[0].PrimaryDisplayName;
                if (!string.IsNullOrEmpty(secondary))
                {
                    // Prefer a short evocative word from the spell/effect name
                    string[] parts = secondary.Split(' ');
                    prefix = parts.Length > 0 ? parts[0] : secondary;
                    if (prefix.Length > 12)
                        prefix = prefix.Substring(0, 12);
                }
                else if (!string.IsNullOrEmpty(primary))
                {
                    prefix = primary;
                }
            }

            string material = string.Empty;
            if (selectedItem.ItemGroup == ItemGroups.Weapons)
                material = DaggerfallUnity.Instance.TextProvider.GetWeaponMaterialName((WeaponMaterialTypes)selectedItem.nativeMaterialValue);
            else if (selectedItem.ItemGroup == ItemGroups.Armor
                     && (ArmorMaterialTypes)selectedItem.nativeMaterialValue >= ArmorMaterialTypes.Iron)
                material = DaggerfallUnity.Instance.TextProvider.GetArmorMaterialName((ArmorMaterialTypes)selectedItem.nativeMaterialValue);

            string baseName = selectedItem.shortName ?? selectedItem.ItemName ?? "Item";
            // Avoid duplicating material already present in shortName
            if (!string.IsNullOrEmpty(material) && baseName.IndexOf(material, StringComparison.OrdinalIgnoreCase) < 0)
                baseName = material + " " + baseName;

            if (!string.IsNullOrEmpty(prefix) && baseName.IndexOf(prefix, StringComparison.OrdinalIgnoreCase) < 0)
                return prefix + " " + baseName;
            return baseName;
        }

        #endregion

        #region Refresh UI

        void RefreshAll()
        {
            if (!modernBuilt)
                return;
            RefreshHeader();
            RefreshSelectedList();
            RefreshCatalogList();
            RefreshSummary();
            RefreshOverlayList();
            RefreshPrompt();
            RefreshCatalogScrollChrome();
            RefreshSelectedScrollChrome();
            RefreshChrome();
        }

        void RefreshChrome()
        {
            bool touch = IsTouchUiActive();
            bool overlayOpen = overlayPanel != null && overlayPanel.Enabled;
            if (closeBtn != null)
                closeBtn.Enabled = touch && !overlayOpen;
            if (removeBtn != null)
                removeBtn.Enabled = !overlayOpen && SelectedCount() > 0 && selectedFocus >= 0;
            if (enchantTouchBtn != null)
                enchantTouchBtn.Enabled = !overlayOpen;
        }

        void ScrollCatalog(int delta)
        {
            if (catalogEffects.Count <= visibleCatalogRows)
                return;
            int maxOffset = Mathf.Max(0, catalogEffects.Count - visibleCatalogRows);
            int next = Mathf.Clamp(catalogScroll + delta, 0, maxOffset);
            if (next == catalogScroll)
                return;
            catalogScroll = next;
            if (catalogFocus < catalogScroll)
                catalogFocus = catalogScroll;
            if (catalogFocus >= catalogScroll + visibleCatalogRows)
                catalogFocus = catalogScroll + visibleCatalogRows - 1;
            mode = UiMode.Catalog;
            RefreshAll();
        }

        void ScrollSelected(int delta)
        {
            int total = SelectedCount();
            if (total <= visibleSelectedRows)
                return;
            int maxOffset = Mathf.Max(0, total - visibleSelectedRows);
            int next = Mathf.Clamp(selectedScroll + delta, 0, maxOffset);
            if (next == selectedScroll)
                return;
            selectedScroll = next;
            if (selectedFocus >= 0)
            {
                if (selectedFocus < selectedScroll)
                    selectedFocus = selectedScroll;
                if (selectedFocus >= selectedScroll + visibleSelectedRows)
                    selectedFocus = selectedScroll + visibleSelectedRows - 1;
                selectedArmed = false;
                mode = UiMode.Main;
            }
            RefreshAll();
        }

        void ScrollOverlay(int delta)
        {
            if (mode == UiMode.ItemPick)
            {
                if (eligibleItems.Count <= VisibleItemRows)
                    return;
                int maxOffset = Mathf.Max(0, eligibleItems.Count - VisibleItemRows);
                int next = Mathf.Clamp(itemPickScroll + delta, 0, maxOffset);
                if (next == itemPickScroll)
                    return;
                itemPickScroll = next;
                if (itemPickFocus < itemPickScroll)
                    itemPickFocus = itemPickScroll;
                if (itemPickFocus >= itemPickScroll + VisibleItemRows)
                    itemPickFocus = itemPickScroll + VisibleItemRows - 1;
            }
            else if (mode == UiMode.Secondary)
            {
                if (secondaryOptions.Count <= VisibleItemRows)
                    return;
                int maxOffset = Mathf.Max(0, secondaryOptions.Count - VisibleItemRows);
                int next = Mathf.Clamp(secondaryScroll + delta, 0, maxOffset);
                if (next == secondaryScroll)
                    return;
                secondaryScroll = next;
                if (secondaryFocus < secondaryScroll)
                    secondaryFocus = secondaryScroll;
                if (secondaryFocus >= secondaryScroll + VisibleItemRows)
                    secondaryFocus = secondaryScroll + VisibleItemRows - 1;
            }
            RefreshOverlayList();
        }

        void RefreshCatalogScrollChrome()
        {
            bool canScroll = catalogEffects.Count > visibleCatalogRows;
            bool canUp = canScroll && catalogScroll > 0;
            bool canDown = canScroll && catalogScroll + visibleCatalogRows < catalogEffects.Count;
            SetScrollButtonState(catalogScrollUpBtn, canUp, canScroll);
            SetScrollButtonState(catalogScrollDownBtn, canDown, canScroll);
            if (catalogRangeLabel != null)
            {
                if (catalogEffects.Count == 0)
                    catalogRangeLabel.Text = string.Empty;
                else if (canScroll)
                {
                    int start = catalogScroll + 1;
                    int end = Mathf.Min(catalogEffects.Count, catalogScroll + visibleCatalogRows);
                    catalogRangeLabel.Text = string.Format("{0}-{1}", start, end);
                }
                else
                    catalogRangeLabel.Text = string.Format("{0}", catalogEffects.Count);
            }
        }

        void RefreshSelectedScrollChrome()
        {
            int total = SelectedCount();
            bool canScroll = total > visibleSelectedRows;
            bool canUp = canScroll && selectedScroll > 0;
            bool canDown = canScroll && selectedScroll + visibleSelectedRows < total;
            SetScrollButtonState(selectedScrollUpBtn, canUp, canScroll);
            SetScrollButtonState(selectedScrollDownBtn, canDown, canScroll);
            if (selectedRangeLabel != null)
            {
                if (total <= 0)
                    selectedRangeLabel.Text = string.Empty;
                else if (canScroll)
                {
                    int start = selectedScroll + 1;
                    int end = Mathf.Min(total, selectedScroll + visibleSelectedRows);
                    selectedRangeLabel.Text = string.Format("{0}-{1}", start, end);
                }
                else
                    selectedRangeLabel.Text = string.Format("{0}", total);
            }
        }

        void RefreshOverlayScrollChrome(int count, int scroll)
        {
            bool canScroll = count > VisibleItemRows;
            bool canUp = canScroll && scroll > 0;
            bool canDown = canScroll && scroll + VisibleItemRows < count;
            SetScrollButtonState(overlayScrollUpBtn, canUp, canScroll);
            SetScrollButtonState(overlayScrollDownBtn, canDown, canScroll);
            if (overlayTitleLabel != null)
                overlayTitleLabel.Text = mode == UiMode.Secondary ? "Pick Variant" : "Pick Item";
            if (overlayRangeLabel != null)
            {
                if (count <= 0)
                    overlayRangeLabel.Text = string.Empty;
                else if (canScroll)
                {
                    int start = scroll + 1;
                    int end = Mathf.Min(count, scroll + VisibleItemRows);
                    overlayRangeLabel.Text = string.Format("{0}-{1} of {2}", start, end, count);
                }
                else
                    overlayRangeLabel.Text = string.Format("{0}", count);
            }
        }

        static void SetScrollButtonState(Button button, bool active, bool visibleBtn)
        {
            if (button == null)
                return;
            button.Enabled = visibleBtn;
            if (!visibleBtn)
                return;
            button.BackgroundColor = active
                ? new Color(0.12f, 0.14f, 0.18f, 0.95f)
                : new Color(0.08f, 0.09f, 0.12f, 0.55f);
            button.Label.TextColor = active ? ModernMenuStyle.GoldSoft : ModernMenuStyle.MutedText;
            button.Outline.Color = active ? ModernMenuStyle.Gold : new Color(0.35f, 0.38f, 0.42f, 0.45f);
        }

        void RefreshHeader()
        {
            if (selectedItem == null)
            {
                nameLabel.Text = "Select an item";
                capacityLabel.Text = "- pts";
                goldPill.Text = "0 gp";
                ModernMenuStyle.DrawBar(capacityTrack, capacityFill, 0f);
                capacityFill.BackgroundColor = ModernMenuStyle.MutedText;
            }
            else
            {
                nameLabel.Text = string.IsNullOrEmpty(customName) ? selectedItem.shortName : customName;
                int used = TotalEnchantmentCost();
                int max = selectedItem.GetEnchantmentPower();
                capacityLabel.Text = string.Format("{0}/{1} pts", used, max);
                float ratio = max > 0 ? Mathf.Clamp01((float)used / max) : 0f;
                ModernMenuStyle.DrawBar(capacityTrack, capacityFill, Mathf.Min(1f, ratio));
                if (used > max)
                    capacityFill.BackgroundColor = ModernMenuStyle.Worse;
                else if (used > 0 && selectedSideEffects.Count > 0 && used <= max)
                    capacityFill.BackgroundColor = ModernMenuStyle.Better;
                else if (used > 0)
                    capacityFill.BackgroundColor = ModernMenuStyle.Gold;
                else
                    capacityFill.BackgroundColor = ModernMenuStyle.MutedText;

                goldPill.Text = string.Format("{0} gp", TotalGoldCost());
            }

            PlayerEntity player = GameManager.Instance.PlayerEntity;
            goldOwnedLabel.Text = player != null ? string.Format("({0} owned)", player.GetGoldAmount()) : string.Empty;

            powersTabBtn.BackgroundColor = catalogTab == CatalogTab.Powers
                ? new Color(0.22f, 0.18f, 0.08f, 0.95f)
                : new Color(0.12f, 0.13f, 0.18f, 0.95f);
            sideTabBtn.BackgroundColor = catalogTab == CatalogTab.SideEffects
                ? new Color(0.22f, 0.18f, 0.08f, 0.95f)
                : new Color(0.12f, 0.13f, 0.18f, 0.95f);
            catalogHeader.Text = catalogTab == CatalogTab.Powers
                ? "Powers"
                : "Sides";
        }

        void RefreshSelectedList()
        {
            int total = SelectedCount();
            selectedHeader.Text = "Selected";
            EnsureSelectedVisible();

            // Focusable Pick/Swap header -- always available so Main never goes dead with zero enchantments.
            if (pickItemBtn != null)
            {
                bool pickFocused = mode == UiMode.Main && (total == 0 || selectedFocus == PickItemFocusSlot);
                pickItemBtn.Label.Text = selectedItem == null ? "Y/A - Pick Item" : "Y/A - Swap Item";
                pickItemBtn.BackgroundColor = pickFocused
                    ? ModernMenuStyle.FocusFill
                    : new Color(0.12f, 0.13f, 0.18f, 0.95f);
                pickItemBtn.Outline.Enabled = true;
                pickItemBtn.Outline.Color = pickFocused ? ModernMenuStyle.FocusGold : ModernMenuStyle.Gold;
                pickItemBtn.Label.TextColor = pickFocused ? ModernMenuStyle.FocusGold : ModernMenuStyle.GoldSoft;
            }

            for (int i = 0; i < visibleSelectedRows; i++)
            {
                int abs = selectedScroll + i;
                Button row = selectedRows[i];
                if (abs < 0 || abs >= total)
                {
                    row.Enabled = false;
                    continue;
                }
                row.Enabled = true;
                EnchantmentSettings e = GetSelectedAt(abs);
                bool focused = mode == UiMode.Main && selectedFocus == abs;
                row.BackgroundColor = focused ? ModernMenuStyle.FocusFill : new Color(0.08f, 0.09f, 0.12f, 0.85f);
                row.Outline.Enabled = focused;
                row.Outline.Color = ModernMenuStyle.FocusGold;

                string pts = e.EnchantCost > 0
                    ? string.Format("+{0}", e.EnchantCost)
                    : e.EnchantCost.ToString();
                string label = string.IsNullOrEmpty(e.SecondaryDisplayName)
                    ? e.PrimaryDisplayName
                    : string.Format("{0}: {1}", e.PrimaryDisplayName, e.SecondaryDisplayName);
                selectedLabels[i].Text = label ?? string.Empty;
                selectedLabels[i].TextColor = e.EnchantCost > 0 ? ModernMenuStyle.GoldSoft : ModernMenuStyle.Better;
                selectedCostLabels[i].Text = pts;
                selectedCostLabels[i].TextColor = e.EnchantCost > 0 ? ModernMenuStyle.GoldSoft : ModernMenuStyle.Better;
            }
        }

        void RefreshCatalogList()
        {
            if (catalogFocus >= catalogEffects.Count)
                catalogFocus = Mathf.Max(0, catalogEffects.Count - 1);
            if (catalogFocus < catalogScroll)
                catalogScroll = catalogFocus;
            if (catalogFocus >= catalogScroll + visibleCatalogRows)
                catalogScroll = catalogFocus - visibleCatalogRows + 1;
            catalogScroll = Mathf.Clamp(catalogScroll, 0, Mathf.Max(0, catalogEffects.Count - visibleCatalogRows));

            for (int i = 0; i < visibleCatalogRows; i++)
            {
                int abs = catalogScroll + i;
                Button row = catalogRows[i];
                if (abs < 0 || abs >= catalogEffects.Count)
                {
                    row.Enabled = false;
                    continue;
                }
                row.Enabled = true;
                IEntityEffect effect = catalogEffects[abs];
                // Only highlight the catalog column while Catalog owns D-pad Up/Down.
                bool focused = mode == UiMode.Catalog && abs == catalogFocus;
                row.BackgroundColor = focused ? ModernMenuStyle.FocusFill : new Color(0.08f, 0.09f, 0.12f, 0.85f);
                row.Outline.Enabled = focused;
                row.Outline.Color = ModernMenuStyle.FocusGold;
                catalogLabels[i].Text = effect.GroupName ?? effect.Key;
                catalogLabels[i].TextColor = focused ? ModernMenuStyle.GoldSoft : ModernMenuStyle.BodyText;

                // Show representative cost range hint
                EnchantmentSettings[] filtered = GetFilteredEnchantments(effect);
                if (filtered.Length > 0)
                {
                    int min = filtered.Min(e => e.EnchantCost);
                    int max = filtered.Max(e => e.EnchantCost);
                    if (min == max)
                        catalogCostLabels[i].Text = min > 0 ? string.Format("+{0}", min) : min.ToString();
                    else if (min > 0)
                        catalogCostLabels[i].Text = string.Format("+{0}..{1}", min, max);
                    else
                        catalogCostLabels[i].Text = string.Format("{0}..{1}", min, max);
                    catalogCostLabels[i].TextColor = min > 0 ? ModernMenuStyle.Gold : ModernMenuStyle.Better;
                }
                else
                {
                    catalogCostLabels[i].Text = string.Empty;
                }
            }
        }

        void RefreshSummary()
        {
            bool showSoul = CatalogHighlightsSoulBound() || SelectedHasSoulBound();
            if (soulBoundLabel != null)
            {
                soulBoundLabel.Enabled = showSoul;
                if (showSoul)
                    soulBoundLabel.Text = string.Format("Soul Bound consumes 1 filled Soul Gem (You have: {0})", CountFilledSoulGems());
                else
                    soulBoundLabel.Text = string.Empty;
            }

            if (summaryLabel != null)
            {
                summaryLabel.MaxWidth = (int)(card.Size.x - 78);
                if (showSoul)
                    summaryLabel.Position = new Vector2(4, 1);
                else
                    summaryLabel.Position = new Vector2(4, 4);
            }

            if (selectedItem == null)
            {
                summaryLabel.Text = "Pick an item, then add Powers. Side Effects refund capacity.";
                return;
            }

            if (mode == UiMode.Catalog && catalogFocus >= 0 && catalogFocus < catalogEffects.Count)
            {
                IEntityEffect effect = catalogEffects[catalogFocus];
                string tip = catalogTab == CatalogTab.Powers
                    ? string.Format("{0} - adds power (capacity and gold).", effect.GroupName)
                    : string.Format("{0} - side effect that refunds capacity.", effect.GroupName);
                int used = TotalEnchantmentCost();
                int max = selectedItem.GetEnchantmentPower();
                summaryLabel.Text = string.Format("{0}  {1}/{2} pts  {3} gp", tip, used, max, TotalGoldCost());
            }
            else
            {
                summaryLabel.Text = string.Format("{0}  {1}/{2} pts  {3} gp to enchant",
                    customName, TotalEnchantmentCost(), selectedItem.GetEnchantmentPower(), TotalGoldCost());
            }
        }

        void RefreshOverlayList()
        {
            if (overlayPanel == null || !overlayPanel.Enabled)
                return;

            if (mode == UiMode.ItemPick)
            {
                EnsurePickVisible(ref itemPickFocus, ref itemPickScroll, eligibleItems.Count, VisibleItemRows);
                RefreshOverlayScrollChrome(eligibleItems.Count, itemPickScroll);
                for (int i = 0; i < VisibleItemRows; i++)
                {
                    int abs = itemPickScroll + i;
                    Button row = itemPickRows[i];
                    if (abs < 0 || abs >= eligibleItems.Count)
                    {
                        row.Enabled = false;
                        continue;
                    }
                    row.Enabled = true;
                    bool focused = abs == itemPickFocus;
                    row.BackgroundColor = focused ? ModernMenuStyle.FocusFill : new Color(0.1f, 0.11f, 0.14f, 0.95f);
                    row.Outline.Enabled = focused;
                    row.Outline.Color = ModernMenuStyle.FocusGold;
                    DaggerfallUnityItem item = eligibleItems[abs];
                    itemPickLabels[i].Text = string.Format("{0}  ({1} pts)", item.LongName, item.GetEnchantmentPower());
                    itemPickLabels[i].TextColor = focused ? ModernMenuStyle.GoldSoft : ModernMenuStyle.BodyText;
                }
            }
            else if (mode == UiMode.Secondary)
            {
                EnsurePickVisible(ref secondaryFocus, ref secondaryScroll, secondaryOptions.Count, VisibleItemRows);
                RefreshOverlayScrollChrome(secondaryOptions.Count, secondaryScroll);
                for (int i = 0; i < VisibleItemRows; i++)
                {
                    int abs = secondaryScroll + i;
                    Button row = itemPickRows[i];
                    if (abs < 0 || abs >= secondaryOptions.Count)
                    {
                        row.Enabled = false;
                        continue;
                    }
                    row.Enabled = true;
                    bool focused = abs == secondaryFocus;
                    row.BackgroundColor = focused ? ModernMenuStyle.FocusFill : new Color(0.1f, 0.11f, 0.14f, 0.95f);
                    row.Outline.Enabled = focused;
                    row.Outline.Color = ModernMenuStyle.FocusGold;
                    EnchantmentSettings e = secondaryOptions[abs];
                    string pts = e.EnchantCost > 0 ? string.Format("+{0}", e.EnchantCost) : e.EnchantCost.ToString();
                    itemPickLabels[i].Text = string.Format("{0}  {1}", e.SecondaryDisplayName, pts);
                    itemPickLabels[i].TextColor = focused ? ModernMenuStyle.GoldSoft : ModernMenuStyle.BodyText;
                }
            }
        }

        static void EnsurePickVisible(ref int focus, ref int scroll, int count, int visible)
        {
            if (count <= 0) { focus = 0; scroll = 0; return; }
            focus = Mathf.Clamp(focus, 0, count - 1);
            if (focus < scroll) scroll = focus;
            if (focus >= scroll + visible) scroll = focus - visible + 1;
            scroll = Mathf.Clamp(scroll, 0, Mathf.Max(0, count - visible));
        }

        void EnsureSelectedVisible()
        {
            int total = SelectedCount();
            if (total <= 0)
            {
                selectedScroll = 0;
                return;
            }
            selectedScroll = Mathf.Clamp(selectedScroll, 0, Mathf.Max(0, total - visibleSelectedRows));
            if (selectedFocus < 0)
                return;
            if (selectedFocus >= total)
                selectedFocus = total - 1;
            if (selectedFocus < selectedScroll)
                selectedScroll = selectedFocus;
            if (selectedFocus >= selectedScroll + visibleSelectedRows)
                selectedScroll = selectedFocus - visibleSelectedRows + 1;
            selectedScroll = Mathf.Clamp(selectedScroll, 0, Mathf.Max(0, total - visibleSelectedRows));
        }

        void RefreshPrompt()
        {
            if (promptLabel == null)
                return;

            switch (mode)
            {
                case UiMode.ItemPick:
                    promptLabel.Text = ModernMenuStyle.GamepadPrompt(
                        "A Select  ^/v Scroll  B Back",
                        "Tap item  ^/v Scroll  Back");
                    break;
                case UiMode.Secondary:
                    promptLabel.Text = ModernMenuStyle.GamepadPrompt(
                        "A Add  ^/v Scroll  B Back",
                        "Tap variant  ^/v Scroll  Back");
                    break;
                default:
                    string aAction;
                    string xAction;
                    if (mode == UiMode.Main && SelectedCount() > 0 && selectedFocus >= 0)
                    {
                        aAction = selectedArmed ? "A Remove" : "A Select";
                        xAction = "X Remove";
                    }
                    else if (mode == UiMode.Main)
                    {
                        aAction = "A Pick";
                        xAction = "X Enchant";
                    }
                    else
                    {
                        aAction = "A Add";
                        xAction = "X Enchant";
                    }
                    promptLabel.Text = ModernMenuStyle.GamepadPrompt(
                        string.Format("{0}  {1}  LB Rename  Y Item  RB Tab  B Close", aAction, xAction),
                        "Tap name Rename  Tap row twice Remove  Enchant  Close");
                    break;
            }
        }

        #endregion

        #region Input

        void HandleMainInput()
        {
            // LB opens rename. RB toggles Powers / Side Effects.
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxLB))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxLB);
                PromptRename();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxRB);
                catalogTab = catalogTab == CatalogTab.Powers ? CatalogTab.SideEffects : CatalogTab.Powers;
                catalogFocus = 0;
                catalogScroll = 0;
                mode = UiMode.Catalog;
                selectedArmed = false;
                RebuildCatalogList();
                RefreshAll();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }

            int dx, dy;
            if (navigator.TryGetNavigationStep(out dx, out dy))
            {
                selectedArmed = false;
                if (dx != 0)
                {
                    // Left column <-> right catalog. Empty Main still keeps Pick Item focusable.
                    if (dx > 0)
                    {
                        mode = UiMode.Catalog;
                    }
                    else
                    {
                        mode = UiMode.Main;
                        if (SelectedCount() <= 0)
                            selectedFocus = PickItemFocusSlot;
                        else if (selectedFocus == PickItemFocusSlot)
                            selectedFocus = 0;
                    }
                }
                if (dy != 0)
                {
                    if (mode == UiMode.Catalog || (mode == UiMode.Main && dx > 0))
                    {
                        mode = UiMode.Catalog;
                        if (catalogEffects.Count > 0)
                            catalogFocus = (catalogFocus + dy + catalogEffects.Count) % catalogEffects.Count;
                    }
                    else
                    {
                        mode = UiMode.Main;
                        NavigateMainColumn(dy);
                    }
                }
                EnsureSelectedVisible();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                RefreshAll();
            }

            // Y = Pick/Swap Item at any time (even after an item is already selected).
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY))
            {
                ModernMenuStyle.ConsumeY();
                OpenItemPick();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
            {
                ModernMenuStyle.ConsumeA();
                if (mode == UiMode.Main)
                {
                    if (SelectedCount() <= 0 || selectedFocus == PickItemFocusSlot)
                        OpenItemPick();
                    else if (selectedArmed)
                        RemoveFocusedEnchantment();
                    else
                    {
                        selectedArmed = true;
                        RefreshAll();
                        DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                    }
                }
                else
                {
                    // Catalog: A adds the focused power / side effect.
                    if (selectedItem == null)
                        OpenItemPick();
                    else
                        ActivateCatalogSelection();
                }
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxX))
            {
                ModernMenuStyle.ConsumeX();
                if (mode == UiMode.Main && SelectedCount() > 0 && selectedFocus >= 0)
                    RemoveFocusedEnchantment();
                else
                    EnchantItem();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                     || (InputManager.Instance != null && InputManager.Instance.GetBackButtonDown()))
            {
                ModernMenuStyle.ConsumeBAndBack();
                CloseWindow();
            }
        }

        /// <summary>
        /// Main column cycles Pick/Swap header + enchantment rows so Up/Down is never dead.
        /// </summary>
        void NavigateMainColumn(int dy)
        {
            int total = SelectedCount();
            if (total <= 0)
            {
                selectedFocus = PickItemFocusSlot;
                return;
            }

            // Order: PickItem (-1) then enchantment indices 0..total-1
            int index = selectedFocus == PickItemFocusSlot ? 0 : selectedFocus + 1;
            int count = total + 1;
            index = (index + dy + count) % count;
            selectedFocus = index == 0 ? PickItemFocusSlot : index - 1;
        }

        void HandleItemPickInput()
        {
            int dx, dy;
            if (navigator.TryGetNavigationStep(out dx, out dy) && dy != 0 && eligibleItems.Count > 0)
            {
                itemPickFocus = (itemPickFocus + dy + eligibleItems.Count) % eligibleItems.Count;
                RefreshOverlayList();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
            {
                ModernMenuStyle.ConsumeA();
                ConfirmItemPick();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                     || (InputManager.Instance != null && InputManager.Instance.GetBackButtonDown()))
            {
                ModernMenuStyle.ConsumeBAndBack();
                mode = UiMode.Catalog;
                overlayPanel.Enabled = false;
                RefreshAll();
            }
        }

        void HandleSecondaryInput()
        {
            int dx, dy;
            if (navigator.TryGetNavigationStep(out dx, out dy) && dy != 0 && secondaryOptions.Count > 0)
            {
                secondaryFocus = (secondaryFocus + dy + secondaryOptions.Count) % secondaryOptions.Count;
                RefreshOverlayList();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
            {
                ModernMenuStyle.ConsumeA();
                ConfirmSecondary();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                     || (InputManager.Instance != null && InputManager.Instance.GetBackButtonDown()))
            {
                ModernMenuStyle.ConsumeBAndBack();
                mode = UiMode.Catalog;
                overlayPanel.Enabled = false;
                RefreshAll();
            }
        }

        void HandleBack()
        {
            ModernMenuStyle.ConsumeBAndBack();
            if (mode == UiMode.ItemPick || mode == UiMode.Secondary)
            {
                mode = UiMode.Catalog;
                overlayPanel.Enabled = false;
                RefreshAll();
            }
            else
            {
                CloseWindow();
            }
        }

        #endregion
    }
}
