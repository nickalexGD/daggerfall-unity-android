// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Controller-first / touch-friendly Potion Maker. Uses DFU PotionRecipe + EntityEffectBroker
    /// + PlayerEntity inventory/wagon consumption — same brew rules as classic.
    /// </summary>
    public class ModernPotionMakerOverlay : DaggerfallPotionMakerWindow
    {
        const int VisibleRecipeRows = 9;
        const int VisibleIngredRows = 6;

        Panel card;
        Panel leftCol;
        Panel rightCol;
        Panel promptBar;
        TextLabel titleLabel;
        TextLabel detailName;
        TextLabel detailEffect;
        TextLabel brewHint;
        TextLabel promptLabel;
        TextLabel rangeLabel;
        Button brewBtn;
        Button closeBtn;
        Button scrollUpBtn;
        Button scrollDownBtn;

        readonly List<Button> recipeButtons = new List<Button>();
        readonly List<TextLabel> recipeLabels = new List<TextLabel>();
        readonly List<TextLabel> recipeChecks = new List<TextLabel>();
        readonly List<TextLabel> ingredLabels = new List<TextLabel>();
        readonly List<PotionRecipe> knownRecipes = new List<PotionRecipe>();
        readonly Dictionary<int, int> ingredientHave = new Dictionary<int, int>();
        readonly GamepadMenuNavigator navigator = new GamepadMenuNavigator();

        int focusIndex;
        int scrollOffset;
        bool modernBuilt;
        bool waitForNavRelease;
        float ignoreInputUntil;

        public ModernPotionMakerOverlay(IUserInterfaceManager uiManager, DaggerfallBaseWindow previous = null)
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

            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            float width = unfolded ? 310f : 300f;
            float height = unfolded ? 175f : 168f;

            card = ModernMenuStyle.MakeCard(new Vector2(width, height));
            NativePanel.Components.Add(card);

            titleLabel = ModernMenuStyle.Label(card, new Vector2(8, 4), "Potion Maker", ModernMenuStyle.GoldSoft, 0.85f);
            titleLabel.Size = new Vector2(width - 62, 12);

            closeBtn = ModernMenuStyle.MakeButton(
                card,
                new Rect(width - 50, 3, 46, 12),
                "X Close",
                new Color(0.22f, 0.1f, 0.1f, 0.95f));
            closeBtn.Label.TextScale = 0.52f;
            closeBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                CloseWindow();
            };

            float leftW = width * 0.46f - 10f;
            float rightW = width * 0.54f - 10f;

            leftCol = new Panel
            {
                Position = new Vector2(6, 18),
                Size = new Vector2(leftW, height - 36),
                BackgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.6f)
            };
            card.Components.Add(leftCol);
            ModernMenuStyle.Label(leftCol, new Vector2(4, 2), "Recipes", ModernMenuStyle.Gold, 0.6f);
            rangeLabel = ModernMenuStyle.Label(leftCol, new Vector2(48, 2), string.Empty, ModernMenuStyle.MutedText, 0.45f);
            rangeLabel.Size = new Vector2(leftW - 82, 10);

            scrollUpBtn = ModernMenuStyle.MakeButton(
                leftCol,
                new Rect(leftW - 30, 1, 13, 11),
                "^",
                new Color(0.12f, 0.14f, 0.18f, 0.95f));
            scrollUpBtn.Label.TextScale = 0.55f;
            scrollUpBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                ScrollRecipes(-1);
            };

            scrollDownBtn = ModernMenuStyle.MakeButton(
                leftCol,
                new Rect(leftW - 15, 1, 13, 11),
                "v",
                new Color(0.12f, 0.14f, 0.18f, 0.95f));
            scrollDownBtn.Label.TextScale = 0.55f;
            scrollDownBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                ScrollRecipes(1);
            };

            rightCol = new Panel
            {
                Position = new Vector2(leftW + 10f, 18),
                Size = new Vector2(rightW, height - 36),
                BackgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.6f)
            };
            rightCol.Outline.Enabled = true;
            rightCol.Outline.Color = new Color(ModernMenuStyle.Gold.r, ModernMenuStyle.Gold.g, ModernMenuStyle.Gold.b, 0.45f);
            card.Components.Add(rightCol);

            detailName = ModernMenuStyle.Label(rightCol, new Vector2(4, 3), string.Empty, ModernMenuStyle.GoldSoft, 0.75f);
            detailEffect = ModernMenuStyle.Label(rightCol, new Vector2(4, 15), string.Empty, ModernMenuStyle.BodyText, 0.55f);
            detailEffect.WrapText = true;
            detailEffect.WrapWords = true;
            detailEffect.MaxWidth = (int)(rightW - 8);

            ModernMenuStyle.Label(rightCol, new Vector2(4, 36), "Ingredients", ModernMenuStyle.Gold, 0.55f);
            for (int i = 0; i < VisibleIngredRows; i++)
            {
                TextLabel row = ModernMenuStyle.Label(rightCol, new Vector2(4, 46 + i * 11), string.Empty, ModernMenuStyle.MutedText, 0.52f);
                ingredLabels.Add(row);
            }

            brewHint = ModernMenuStyle.Label(rightCol, new Vector2(4, rightCol.Size.y - 26), string.Empty, ModernMenuStyle.MutedText, 0.5f);
            brewBtn = ModernMenuStyle.MakeButton(rightCol, new Rect(rightW - 54, rightCol.Size.y - 16, 48, 12), "Brew", new Color(0.18f, 0.16f, 0.08f, 0.95f));
            brewBtn.OnMouseClick += (s, p) => BrewSelected();
            brewBtn.Label.TextScale = 0.55f;

            for (int i = 0; i < VisibleRecipeRows; i++)
            {
                Button row = DaggerfallUI.AddButton(new Rect(2, 14 + i * 14, leftW - 4, 13), leftCol);
                row.BackgroundColor = new Color(0.08f, 0.09f, 0.12f, 0.85f);
                int captured = i;
                row.OnMouseClick += (s, p) =>
                {
                    int abs = scrollOffset + captured;
                    if (abs >= 0 && abs < knownRecipes.Count)
                    {
                        focusIndex = abs;
                        RefreshAll();
                    }
                };
                recipeButtons.Add(row);

                TextLabel check = ModernMenuStyle.Label(row, new Vector2(2, 2), string.Empty, ModernMenuStyle.Better, 0.55f);
                recipeChecks.Add(check);
                TextLabel name = ModernMenuStyle.Label(row, new Vector2(14, 2), string.Empty, ModernMenuStyle.BodyText, 0.55f);
                recipeLabels.Add(name);
            }

            promptBar = new Panel
            {
                Position = new Vector2(0, height - 14),
                Size = new Vector2(width, 14),
                BackgroundColor = ModernMenuStyle.PromptBg
            };
            card.Components.Add(promptBar);
            promptLabel = ModernMenuStyle.Label(promptBar, new Vector2(4, 2), string.Empty, ModernMenuStyle.MutedText, 0.55f);

            modernBuilt = true;
            RefreshRecipes();
            RefreshAll();
        }

        public override void OnPush()
        {
            waitForNavRelease = true;
            ignoreInputUntil = Time.unscaledTime + 0.2f;
            if (!IsSetup)
                return;
            focusIndex = 0;
            scrollOffset = 0;
            RefreshRecipes();
            RefreshAll();
        }

        public override void OnPop()
        {
            knownRecipes.Clear();
            ingredientHave.Clear();
        }

        public override void Update()
        {
            if (!IsSetup || !modernBuilt)
            {
                base.Update();
                return;
            }

            ParentPanel.Update();
            RefreshPrompt();

            if (AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity)
            {
                if (InputManager.Instance != null && InputManager.Instance.GetBackButtonUp())
                {
                    ModernMenuStyle.ConsumeBAndBack();
                    CloseWindow();
                }
                return;
            }

            HandleGamepad();
        }

        #endregion

        #region Data

        void RefreshRecipes()
        {
            knownRecipes.Clear();
            ingredientHave.Clear();

            PlayerEntity player = GameManager.Instance.PlayerEntity;
            if (player == null)
                return;

            List<DaggerfallUnityItem> recipeItems = new List<DaggerfallUnityItem>();
            foreach (ItemCollection bag in new[] { player.Items, player.WagonItems })
            {
                if (bag == null) continue;
                for (int i = 0; i < bag.Count; i++)
                {
                    DaggerfallUnityItem item = bag.GetItem(i);
                    if (item == null) continue;
                    if (item.IsIngredient && !item.IsEnchanted)
                    {
                        int id = item.TemplateIndex;
                        int add = Mathf.Max(1, item.stackCount);
                        if (ingredientHave.ContainsKey(id))
                            ingredientHave[id] += add;
                        else
                            ingredientHave[id] = add;
                    }
                    else if (item.IsPotionRecipe)
                    {
                        recipeItems.Add(item);
                    }
                }
            }

            EntityEffectBroker broker = GameManager.Instance.EntityEffectBroker;
            if (broker == null)
                return;

            foreach (DaggerfallUnityItem recipeItem in recipeItems)
            {
                PotionRecipe recipe = broker.GetPotionRecipe(recipeItem.PotionRecipeKey);
                if (recipe != null && !knownRecipes.Contains(recipe))
                    knownRecipes.Add(recipe);
            }
            knownRecipes.Sort((a, b) => string.CompareOrdinal(a.DisplayName, b.DisplayName));
        }

        bool CanBrew(PotionRecipe recipe)
        {
            if (recipe == null || recipe.Ingredients == null)
                return false;
            foreach (PotionRecipe.Ingredient ing in recipe.Ingredients)
            {
                int have;
                if (!ingredientHave.TryGetValue(ing.id, out have) || have < 1)
                    return false;
            }
            // Account for duplicate ingredient ids requiring multiple units
            Dictionary<int, int> need = new Dictionary<int, int>();
            foreach (PotionRecipe.Ingredient ing in recipe.Ingredients)
            {
                if (need.ContainsKey(ing.id)) need[ing.id]++;
                else need[ing.id] = 1;
            }
            foreach (var kv in need)
            {
                int have;
                if (!ingredientHave.TryGetValue(kv.Key, out have) || have < kv.Value)
                    return false;
            }
            return true;
        }

        int CountNeed(PotionRecipe recipe, int templateId)
        {
            if (recipe == null || recipe.Ingredients == null)
                return 0;
            int n = 0;
            foreach (PotionRecipe.Ingredient ing in recipe.Ingredients)
            {
                if (ing.id == templateId)
                    n++;
            }
            return n;
        }

        #endregion

        #region Brew

        void BrewSelected()
        {
            if (knownRecipes.Count == 0 || focusIndex < 0 || focusIndex >= knownRecipes.Count)
            {
                DaggerfallUI.MessageBox(TextManager.Instance.GetLocalizedText("noRecipes"));
                return;
            }

            PotionRecipe recipe = knownRecipes[focusIndex];
            if (!CanBrew(recipe))
            {
                DaggerfallUI.MessageBox(TextManager.Instance.GetLocalizedText("reqIngredients"));
                return;
            }

            int recipeKey = recipe.GetHashCode();
            PlayerEntity player = GameManager.Instance.PlayerEntity;

            // Consume one of each required ingredient from inventory, then wagon (classic MixCauldron order)
            Dictionary<int, int> need = new Dictionary<int, int>();
            foreach (PotionRecipe.Ingredient ing in recipe.Ingredients)
            {
                if (need.ContainsKey(ing.id)) need[ing.id]++;
                else need[ing.id] = 1;
            }

            foreach (var kv in need)
            {
                int remaining = kv.Value;
                remaining = ConsumeIngredient(player.Items, kv.Key, remaining);
                if (remaining > 0)
                    remaining = ConsumeIngredient(player.WagonItems, kv.Key, remaining);
                if (remaining > 0)
                {
                    DaggerfallUI.MessageBox(TextManager.Instance.GetLocalizedText("reqIngredients"));
                    RefreshRecipes();
                    RefreshAll();
                    return;
                }
            }

            player.Items.AddItem(ItemBuilder.CreatePotion(recipeKey));
            DaggerfallUI.Instance.PlayOneShot(SoundClips.MakePotion);

            string toast = string.Format("Brewed {0}!", recipe.DisplayName);
            if (ModernQuestToast.Instance != null)
                ModernQuestToast.Show(toast, 3.5f);
            else
                DaggerfallUI.AddHUDText(toast);

            RefreshRecipes();
            if (focusIndex >= knownRecipes.Count)
                focusIndex = Mathf.Max(0, knownRecipes.Count - 1);
            RefreshAll();
        }

        static int ConsumeIngredient(ItemCollection bag, int templateId, int count)
        {
            if (bag == null || count <= 0)
                return count;

            for (int safety = 0; safety < 64 && count > 0; safety++)
            {
                DaggerfallUnityItem item = null;
                for (int i = 0; i < bag.Count; i++)
                {
                    DaggerfallUnityItem candidate = bag.GetItem(i);
                    if (candidate != null && candidate.IsIngredient && !candidate.IsEnchanted && candidate.TemplateIndex == templateId)
                    {
                        item = candidate;
                        break;
                    }
                }
                if (item == null)
                    break;

                bag.RemoveOne(item);
                count--;
            }
            return count;
        }

        #endregion

        #region UI Refresh

        void RefreshAll()
        {
            if (!modernBuilt)
                return;

            EnsureFocusVisible();

            for (int i = 0; i < VisibleRecipeRows; i++)
            {
                int abs = scrollOffset + i;
                Button row = recipeButtons[i];
                if (abs < 0 || abs >= knownRecipes.Count)
                {
                    row.Enabled = false;
                    continue;
                }

                row.Enabled = true;
                PotionRecipe recipe = knownRecipes[abs];
                bool can = CanBrew(recipe);
                bool focused = abs == focusIndex;

                row.BackgroundColor = focused
                    ? ModernMenuStyle.FocusFill
                    : new Color(0.08f, 0.09f, 0.12f, 0.85f);
                row.Outline.Enabled = focused;
                row.Outline.Color = ModernMenuStyle.FocusGold;

                recipeChecks[i].Text = can ? "*" : "-";
                recipeChecks[i].TextColor = can ? ModernMenuStyle.Better : ModernMenuStyle.MutedText;
                recipeLabels[i].Text = recipe.DisplayName;
                recipeLabels[i].TextColor = can
                    ? (focused ? ModernMenuStyle.GoldSoft : ModernMenuStyle.BodyText)
                    : new Color(0.45f, 0.48f, 0.5f, 1f);
            }

            RefreshDetail();
            RefreshPrompt();
            RefreshScrollChrome();
        }

        void ScrollRecipes(int delta)
        {
            if (knownRecipes.Count <= VisibleRecipeRows)
                return;
            int maxOffset = Mathf.Max(0, knownRecipes.Count - VisibleRecipeRows);
            int next = Mathf.Clamp(scrollOffset + delta, 0, maxOffset);
            if (next == scrollOffset)
                return;
            scrollOffset = next;
            if (focusIndex < scrollOffset)
                focusIndex = scrollOffset;
            if (focusIndex >= scrollOffset + VisibleRecipeRows)
                focusIndex = scrollOffset + VisibleRecipeRows - 1;
            RefreshAll();
        }

        void RefreshScrollChrome()
        {
            bool canScroll = knownRecipes.Count > VisibleRecipeRows;
            bool canUp = canScroll && scrollOffset > 0;
            bool canDown = canScroll && scrollOffset + VisibleRecipeRows < knownRecipes.Count;
            SetScrollButtonState(scrollUpBtn, canUp, canScroll);
            SetScrollButtonState(scrollDownBtn, canDown, canScroll);
            if (rangeLabel != null)
            {
                if (knownRecipes.Count == 0)
                    rangeLabel.Text = string.Empty;
                else if (canScroll)
                {
                    int start = scrollOffset + 1;
                    int end = Mathf.Min(knownRecipes.Count, scrollOffset + VisibleRecipeRows);
                    rangeLabel.Text = string.Format("{0}-{1} of {2}", start, end, knownRecipes.Count);
                }
                else
                    rangeLabel.Text = string.Format("{0}", knownRecipes.Count);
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

        void RefreshDetail()
        {
            if (knownRecipes.Count == 0 || focusIndex < 0 || focusIndex >= knownRecipes.Count)
            {
                detailName.Text = "No recipes";
                detailEffect.Text = "Find potion recipe items to learn formulae.";
                brewHint.Text = string.Empty;
                for (int i = 0; i < ingredLabels.Count; i++)
                    ingredLabels[i].Text = string.Empty;
                return;
            }

            PotionRecipe recipe = knownRecipes[focusIndex];
            detailName.Text = recipe.DisplayName;

            IEntityEffect effect = GameManager.Instance.EntityEffectBroker.GetPotionRecipeEffect(recipe);
            if (effect != null)
                detailEffect.Text = string.Format("{0} - drink to apply this effect.", effect.DisplayName);
            else
                detailEffect.Text = "A crafted alchemical potion.";

            // Unique ingredient rows
            List<int> uniqueIds = new List<int>();
            if (recipe.Ingredients != null)
            {
                foreach (PotionRecipe.Ingredient ing in recipe.Ingredients)
                {
                    if (!uniqueIds.Contains(ing.id))
                        uniqueIds.Add(ing.id);
                }
            }

            for (int i = 0; i < ingredLabels.Count; i++)
            {
                if (i >= uniqueIds.Count)
                {
                    ingredLabels[i].Text = string.Empty;
                    continue;
                }

                int id = uniqueIds[i];
                int need = CountNeed(recipe, id);
                int have;
                ingredientHave.TryGetValue(id, out have);
                ItemTemplate template = DaggerfallUnity.Instance.ItemHelper.GetItemTemplate(id);
                string name = template.name ?? ("#" + id);
                bool ok = have >= need;
                ingredLabels[i].Text = string.Format("{0}  {1}/{2}", name, have, need);
                ingredLabels[i].TextColor = ok ? ModernMenuStyle.Better : ModernMenuStyle.Worse;
            }

            brewHint.Text = CanBrew(recipe) ? "Ready to brew" : "Missing ingredients";
            brewHint.TextColor = CanBrew(recipe) ? ModernMenuStyle.Better : ModernMenuStyle.Worse;
        }

        void EnsureFocusVisible()
        {
            if (knownRecipes.Count == 0)
            {
                focusIndex = 0;
                scrollOffset = 0;
                return;
            }
            focusIndex = Mathf.Clamp(focusIndex, 0, knownRecipes.Count - 1);
            if (focusIndex < scrollOffset)
                scrollOffset = focusIndex;
            if (focusIndex >= scrollOffset + VisibleRecipeRows)
                scrollOffset = focusIndex - VisibleRecipeRows + 1;
            scrollOffset = Mathf.Clamp(scrollOffset, 0, Mathf.Max(0, knownRecipes.Count - VisibleRecipeRows));
        }

        void RefreshPrompt()
        {
            if (promptLabel == null)
                return;
            promptLabel.Text = ModernMenuStyle.GamepadPrompt(
                "A/Y Brew Potion  -  ^ v Select  -  B Close",
                "Tap recipe - Brew - ^ v Scroll - Close");
        }

        #endregion

        #region Input

        void HandleGamepad()
        {
            if (Time.unscaledTime < ignoreInputUntil)
                return;

            if (waitForNavRelease)
            {
                if (!PotionNavHeld())
                    waitForNavRelease = false;
                else
                    return;
            }

            int dx, dy;
            if (navigator.TryGetNavigationStep(out dx, out dy) && dy != 0 && knownRecipes.Count > 0)
            {
                focusIndex = (focusIndex + dy + knownRecipes.Count) % knownRecipes.Count;
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                RefreshAll();
            }

            bool brewA = AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA);
            bool brewY = AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY);
            if (brewA || brewY)
            {
                if (brewA) ModernMenuStyle.ConsumeA();
                if (brewY) ModernMenuStyle.ConsumeY();
                BrewSelected();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                     || (InputManager.Instance != null && InputManager.Instance.GetBackButtonDown()))
            {
                ModernMenuStyle.ConsumeBAndBack();
                CloseWindow();
            }
        }

        static bool PotionNavHeld()
        {
            if (AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxA)
                || AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxY)
                || AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadLeft)
                || AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadRight)
                || AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadUp)
                || AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadDown))
                return true;
            Vector2 stick = AndroidXboxGamepadAdapter.LeftStick;
            return stick.sqrMagnitude >= GamepadMenuNavigator.StickDeadzone * GamepadMenuNavigator.StickDeadzone;
        }

        #endregion
    }
}
