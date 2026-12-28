// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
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
    /// + PlayerEntity inventory/wagon consumption -- same brew rules as classic.
    /// </summary>
    public class ModernPotionMakerOverlay : DaggerfallPotionMakerWindow
    {
        const float TitleScale = 0.88f;
        const float HeaderScale = 0.85f;
        const float BodyScale = 0.78f;
        const float ButtonScale = 0.74f;
        const float PromptScale = 0.74f;
        const float PromptBarH = 16f;
        const float ColTop = 16f;
        const float RecipeHeaderH = 13f;
        const float RecipeRowH = 12f;
        const float IngredHeaderH = 12f;
        const float IngredRowH = 9f;
        const float BrewRowH = 15f;

        Panel card;
        Panel leftCol;
        Panel rightCol;
        Panel recipeViewport;
        Panel ingredViewport;
        Panel effectViewport;
        Panel descViewport;
        Panel promptBar;
        TextLabel titleLabel;
        TextLabel recipesHeader;
        TextLabel ingredientsHeader;
        TextLabel detailName;
        TextLabel detailEffects;
        TextLabel detailDesc;
        TextLabel brewHint;
        TextLabel promptLabel;
        TextLabel rangeLabel;
        Button brewBtn;
        Button closeBtn;
        Button scrollUpBtn;
        Button scrollDownBtn;
        Button ingredUpBtn;
        Button ingredDownBtn;

        readonly List<Button> recipeButtons = new List<Button>();
        readonly List<TextLabel> recipeLabels = new List<TextLabel>();
        readonly List<TextLabel> recipeChecks = new List<TextLabel>();
        readonly List<TextLabel> ingredLabels = new List<TextLabel>();
        readonly List<PotionRecipe> knownRecipes = new List<PotionRecipe>();
        readonly List<int> detailIngredIds = new List<int>();
        readonly Dictionary<int, int> ingredientHave = new Dictionary<int, int>();
        readonly GamepadMenuNavigator navigator = new GamepadMenuNavigator();

        int visibleRecipeRows = 8;
        int visibleIngredRows = 6;
        int focusIndex;
        int scrollOffset;
        int ingredScroll;
        int lastDetailFocus = -1;
        bool modernBuilt;
        bool waitForNavRelease;
        float ignoreInputUntil;
        float cardWidth;
        float cardHeight;
        float rightColW;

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
            cardWidth = unfolded ? 310f : 300f;
            cardHeight = unfolded ? 175f : 168f;

            card = ModernMenuStyle.MakeCard(new Vector2(cardWidth, cardHeight));
            NativePanel.Components.Add(card);

            titleLabel = ModernMenuStyle.Label(card, new Vector2(8, 3), "Potion Maker", ModernMenuStyle.GoldSoft, TitleScale);
            titleLabel.Size = new Vector2(cardWidth - 62, 12);

            closeBtn = ModernMenuStyle.MakeButton(
                card,
                new Rect(cardWidth - 52, 2, 48, 13),
                "X Close",
                new Color(0.22f, 0.1f, 0.1f, 0.95f));
            closeBtn.Label.TextScale = ButtonScale;
            closeBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                CloseWindow();
            };
            closeBtn.Enabled = IsTouchUiActive();

            float leftW = cardWidth * 0.46f - 10f;
            rightColW = cardWidth * 0.54f - 10f;
            float colH = cardHeight - ColTop - PromptBarH - 1f;

            leftCol = new Panel
            {
                Position = new Vector2(6, ColTop),
                Size = new Vector2(leftW, colH),
                BackgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.6f)
            };
            card.Components.Add(leftCol);
            leftCol.OnMouseScrollUp += (s) => ScrollRecipes(-1);
            leftCol.OnMouseScrollDown += (s) => ScrollRecipes(1);

            recipesHeader = ModernMenuStyle.Label(leftCol, new Vector2(4, 1), "Recipes", ModernMenuStyle.Gold, HeaderScale);
            recipesHeader.Size = new Vector2(52, 12);

            rangeLabel = ModernMenuStyle.Label(leftCol, new Vector2(54, 2), string.Empty, ModernMenuStyle.MutedText, PromptScale);
            rangeLabel.Size = new Vector2(leftW - 88, 11);

            scrollUpBtn = ModernMenuStyle.MakeButton(
                leftCol,
                new Rect(leftW - 32, 1, 14, 12),
                "^",
                new Color(0.12f, 0.14f, 0.18f, 0.95f));
            scrollUpBtn.Label.TextScale = ButtonScale;
            scrollUpBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                ScrollRecipes(-1);
            };

            scrollDownBtn = ModernMenuStyle.MakeButton(
                leftCol,
                new Rect(leftW - 16, 1, 14, 12),
                "v",
                new Color(0.12f, 0.14f, 0.18f, 0.95f));
            scrollDownBtn.Label.TextScale = ButtonScale;
            scrollDownBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                ScrollRecipes(1);
            };

            float recipeViewH = colH - RecipeHeaderH - 1f;
            visibleRecipeRows = Mathf.Max(1, Mathf.FloorToInt(recipeViewH / RecipeRowH));
            recipeViewH = visibleRecipeRows * RecipeRowH;

            recipeViewport = new Panel
            {
                Position = new Vector2(1, RecipeHeaderH),
                Size = new Vector2(leftW - 2, recipeViewH),
                BackgroundColor = Color.clear
            };
            leftCol.Components.Add(recipeViewport);
            recipeViewport.OnMouseScrollUp += (s) => ScrollRecipes(-1);
            recipeViewport.OnMouseScrollDown += (s) => ScrollRecipes(1);

            for (int i = 0; i < visibleRecipeRows; i++)
            {
                Button row = DaggerfallUI.AddButton(new Rect(1, i * RecipeRowH, leftW - 4, RecipeRowH - 1f), recipeViewport);
                row.BackgroundColor = new Color(0.08f, 0.09f, 0.12f, 0.85f);
                ClipTo(row, recipeViewport);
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
                row.OnMouseScrollUp += (s) => ScrollRecipes(-1);
                row.OnMouseScrollDown += (s) => ScrollRecipes(1);
                recipeButtons.Add(row);

                TextLabel check = ModernMenuStyle.Label(row, new Vector2(2, 2), string.Empty, ModernMenuStyle.Better, BodyScale);
                ClipTo(check, recipeViewport);
                recipeChecks.Add(check);
                TextLabel name = ModernMenuStyle.Label(row, new Vector2(14, 2), string.Empty, ModernMenuStyle.BodyText, BodyScale);
                ClipTo(name, recipeViewport);
                recipeLabels.Add(name);
            }

            rightCol = new Panel
            {
                Position = new Vector2(leftW + 10f, ColTop),
                Size = new Vector2(rightColW, colH),
                BackgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.6f)
            };
            rightCol.Outline.Enabled = true;
            rightCol.Outline.Color = new Color(ModernMenuStyle.Gold.r, ModernMenuStyle.Gold.g, ModernMenuStyle.Gold.b, 0.45f);
            card.Components.Add(rightCol);
            rightCol.OnMouseScrollUp += (s) => ScrollIngredients(-1);
            rightCol.OnMouseScrollDown += (s) => ScrollIngredients(1);

            detailName = ModernMenuStyle.Label(rightCol, new Vector2(4, 2), string.Empty, ModernMenuStyle.GoldSoft, 0.82f);
            detailName.Size = new Vector2(rightColW - 8, 11);

            effectViewport = new Panel
            {
                Position = new Vector2(4, 13),
                Size = new Vector2(rightColW - 8, 16),
                BackgroundColor = Color.clear
            };
            rightCol.Components.Add(effectViewport);
            detailEffects = ModernMenuStyle.Label(effectViewport, new Vector2(0, 0), string.Empty, ModernMenuStyle.BodyText, BodyScale);
            detailEffects.WrapText = true;
            detailEffects.WrapWords = true;
            detailEffects.MaxWidth = (int)(rightColW - 8);
            ClipTo(detailEffects, effectViewport);

            descViewport = new Panel
            {
                Position = new Vector2(4, 29),
                Size = new Vector2(rightColW - 8, 20),
                BackgroundColor = Color.clear
            };
            rightCol.Components.Add(descViewport);
            detailDesc = ModernMenuStyle.Label(descViewport, new Vector2(0, 0), string.Empty, ModernMenuStyle.MutedText, BodyScale);
            detailDesc.WrapText = true;
            detailDesc.WrapWords = true;
            detailDesc.MaxWidth = (int)(rightColW - 8);
            ClipTo(detailDesc, descViewport);

            ingredientsHeader = ModernMenuStyle.Label(rightCol, new Vector2(4, 50), "Ingredients", ModernMenuStyle.Gold, HeaderScale);
            ingredientsHeader.Size = new Vector2(rightColW - 40, 12);

            ingredUpBtn = ModernMenuStyle.MakeButton(
                rightCol,
                new Rect(rightColW - 32, 50, 14, 12),
                "^",
                new Color(0.12f, 0.14f, 0.18f, 0.95f));
            ingredUpBtn.Label.TextScale = ButtonScale;
            ingredUpBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                ScrollIngredients(-1);
            };

            ingredDownBtn = ModernMenuStyle.MakeButton(
                rightCol,
                new Rect(rightColW - 16, 50, 14, 12),
                "v",
                new Color(0.12f, 0.14f, 0.18f, 0.95f));
            ingredDownBtn.Label.TextScale = ButtonScale;
            ingredDownBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                ScrollIngredients(1);
            };

            float ingredTop = 50f + IngredHeaderH;
            float brewTop = colH - BrewRowH;
            float ingredViewH = brewTop - ingredTop - 1f;
            visibleIngredRows = Mathf.Max(1, Mathf.FloorToInt(ingredViewH / IngredRowH));
            ingredViewH = visibleIngredRows * IngredRowH;

            ingredViewport = new Panel
            {
                Position = new Vector2(2, ingredTop),
                Size = new Vector2(rightColW - 4, ingredViewH),
                BackgroundColor = Color.clear
            };
            rightCol.Components.Add(ingredViewport);
            ingredViewport.OnMouseScrollUp += (s) => ScrollIngredients(-1);
            ingredViewport.OnMouseScrollDown += (s) => ScrollIngredients(1);

            for (int i = 0; i < visibleIngredRows; i++)
            {
                TextLabel row = ModernMenuStyle.Label(ingredViewport, new Vector2(2, i * IngredRowH + 1f), string.Empty, ModernMenuStyle.MutedText, BodyScale);
                ClipTo(row, ingredViewport);
                ingredLabels.Add(row);
            }

            brewHint = ModernMenuStyle.Label(rightCol, new Vector2(4, brewTop + 2), string.Empty, ModernMenuStyle.MutedText, PromptScale);
            brewHint.Size = new Vector2(rightColW - 50, 12);

            brewBtn = ModernMenuStyle.MakeButton(rightCol, new Rect(rightColW - 46, brewTop, 42, 14), "Brew", new Color(0.18f, 0.16f, 0.08f, 0.95f));
            brewBtn.OnMouseClick += (s, p) => BrewSelected();
            brewBtn.Label.TextScale = ButtonScale;

            promptBar = new Panel
            {
                Position = new Vector2(0, cardHeight - PromptBarH),
                Size = new Vector2(cardWidth, PromptBarH),
                BackgroundColor = new Color(0.02f, 0.03f, 0.06f, 1f)
            };
            card.Components.Add(promptBar);
            promptLabel = ModernMenuStyle.Label(promptBar, new Vector2(4, 3), string.Empty, ModernMenuStyle.MutedText, PromptScale);
            promptLabel.Size = new Vector2(cardWidth - 8, 12);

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
            ingredScroll = 0;
            lastDetailFocus = -1;
            RefreshRecipes();
            RefreshAll();
        }

        public override void OnPop()
        {
            knownRecipes.Clear();
            ingredientHave.Clear();
            detailIngredIds.Clear();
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

        int CountMissingIngredients(PotionRecipe recipe)
        {
            if (recipe == null || recipe.Ingredients == null)
                return 0;

            List<int> uniqueIds = new List<int>();
            foreach (PotionRecipe.Ingredient ing in recipe.Ingredients)
            {
                if (!uniqueIds.Contains(ing.id))
                    uniqueIds.Add(ing.id);
            }

            int missing = 0;
            for (int i = 0; i < uniqueIds.Count; i++)
            {
                int id = uniqueIds[i];
                int need = CountNeed(recipe, id);
                int have;
                ingredientHave.TryGetValue(id, out have);
                if (have < need)
                    missing++;
            }
            return missing;
        }

        void CollectRecipeEffects(PotionRecipe recipe, List<string> namesOut, List<string> keysOut)
        {
            namesOut.Clear();
            keysOut.Clear();
            if (recipe == null)
                return;

            EntityEffectBroker broker = GameManager.Instance.EntityEffectBroker;
            if (broker == null)
                return;

            IEntityEffect primary = broker.GetPotionRecipeEffect(recipe);
            if (primary != null)
            {
                if (!string.IsNullOrEmpty(primary.DisplayName))
                    namesOut.Add(primary.DisplayName);
                if (!string.IsNullOrEmpty(primary.Key))
                    keysOut.Add(primary.Key);
            }

            if (recipe.SecondaryEffects == null)
                return;

            for (int i = 0; i < recipe.SecondaryEffects.Count; i++)
            {
                string key = recipe.SecondaryEffects[i];
                if (string.IsNullOrEmpty(key) || !broker.HasEffectTemplate(key))
                    continue;
                IEntityEffect tmpl = broker.GetEffectTemplate(key);
                if (tmpl == null)
                    continue;
                if (!string.IsNullOrEmpty(tmpl.DisplayName) && !namesOut.Contains(tmpl.DisplayName))
                    namesOut.Add(tmpl.DisplayName);
                if (!keysOut.Contains(key))
                    keysOut.Add(key);
            }
        }

        static string DescribePotion(PotionRecipe recipe, List<string> keys, List<string> names)
        {
            string recipeKey = recipe != null ? recipe.DisplayNameKey : null;
            if (recipeKey == "purification")
                return "Cures poison and disease, restores health, and grants invisibility.";
            if (recipeKey == "healTrue")
                return "Fully restores lost health.";
            if (recipeKey == "healing")
                return "Restores some lost health.";
            if (recipeKey == "cureDisease")
                return "Cures active diseases.";
            if (recipeKey == "curePoison")
                return "Cures active poisons.";
            if (recipeKey == "restorePower")
                return "Replenishes spent spell points.";
            if (recipeKey == "stamina")
                return "Restores lost fatigue.";
            if (recipeKey == "orcStrength")
                return "Temporarily raises Strength.";
            if (recipeKey == "waterWalking")
                return "Lets you walk on water.";
            if (recipeKey == "resistFire")
                return "Raises resistance to fire.";
            if (recipeKey == "resistFrost")
                return "Raises resistance to frost.";
            if (recipeKey == "resistShock")
                return "Raises resistance to shock.";
            if (recipeKey == "resistPoison")
                return "Raises resistance to poison.";
            if (recipeKey == "slowFalling")
                return "Slows your fall from heights.";
            if (recipeKey == "waterBreathing")
                return "Lets you breathe underwater.";
            if (recipeKey == "levitation")
                return "Lets you levitate.";
            if (recipeKey == "freeAction")
                return "Cures paralysis and restores free movement.";
            if (recipeKey == "chameleonForm")
                return "Makes you harder to see.";
            if (recipeKey == "shadowForm")
                return "Cloaks you in shadow.";
            if (recipeKey == "invisibility")
                return "Makes you invisible.";

            return BuildEffectSentence(keys, names);
        }

        static string BuildEffectSentence(List<string> keys, List<string> names)
        {
            List<string> clauses = new List<string>();
            if (keys != null)
            {
                for (int i = 0; i < keys.Count; i++)
                {
                    string clause = ClauseForEffectKey(keys[i]);
                    if (!string.IsNullOrEmpty(clause) && !clauses.Contains(clause))
                        clauses.Add(clause);
                }
            }

            if (clauses.Count == 0 && names != null)
            {
                for (int i = 0; i < names.Count; i++)
                {
                    if (string.IsNullOrEmpty(names[i]))
                        continue;
                    string clause = "applies " + names[i];
                    if (!clauses.Contains(clause))
                        clauses.Add(clause);
                }
            }

            if (clauses.Count == 0)
                return "A crafted alchemical potion.";

            string joined = JoinClauses(clauses);
            if (string.IsNullOrEmpty(joined))
                return "A crafted alchemical potion.";
            return char.ToUpperInvariant(joined[0]) + joined.Substring(1) + ".";
        }

        static string ClauseForEffectKey(string key)
        {
            if (string.IsNullOrEmpty(key))
                return null;
            if (key == "Cure-Disease")
                return "cures active diseases";
            if (key == "Cure-Poison")
                return "cures active poisons";
            if (key == "Heal-Health")
                return "restores health";
            if (key == "Heal-SpellPoints")
                return "replenishes spell points";
            if (key == "Heal-Fatigue")
                return "restores fatigue";
            if (key == "Fortify-Strength")
                return "raises Strength";
            if (key == "FreeAction")
                return "cures paralysis";
            if (key == "Levitate")
                return "lets you levitate";
            if (key == "WaterWalking")
                return "lets you walk on water";
            if (key == "WaterBreathing")
                return "lets you breathe underwater";
            if (key == "Slowfall")
                return "slows falling";
            if (key == "Invisibility-Normal")
                return "grants invisibility";
            if (key == "Chameleon-Normal")
                return "makes you harder to see";
            if (key == "Shadow-Normal")
                return "cloaks you in shadow";
            if (key == "ElementalResistance-fire")
                return "raises resistance to fire";
            if (key == "ElementalResistance-frost")
                return "raises resistance to frost";
            if (key == "ElementalResistance-shock")
                return "raises resistance to shock";
            if (key == "ElementalResistance-poison")
                return "raises resistance to poison";
            return null;
        }

        static string JoinClauses(List<string> clauses)
        {
            if (clauses == null || clauses.Count == 0)
                return string.Empty;
            if (clauses.Count == 1)
                return clauses[0];
            if (clauses.Count == 2)
                return clauses[0] + " and " + clauses[1];

            string result = clauses[0];
            for (int i = 1; i < clauses.Count - 1; i++)
                result += ", " + clauses[i];
            result += ", and " + clauses[clauses.Count - 1];
            return result;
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

            for (int i = 0; i < visibleRecipeRows; i++)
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
            RefreshChrome();
            RefreshPrompt();
            RefreshScrollChrome();
        }

        void ScrollRecipes(int delta)
        {
            if (knownRecipes.Count <= visibleRecipeRows)
                return;
            int maxOffset = Mathf.Max(0, knownRecipes.Count - visibleRecipeRows);
            int next = Mathf.Clamp(scrollOffset + delta, 0, maxOffset);
            if (next == scrollOffset)
                return;
            scrollOffset = next;
            if (focusIndex < scrollOffset)
                focusIndex = scrollOffset;
            if (focusIndex >= scrollOffset + visibleRecipeRows)
                focusIndex = scrollOffset + visibleRecipeRows - 1;
            RefreshAll();
        }

        void ScrollIngredients(int delta)
        {
            if (detailIngredIds.Count <= visibleIngredRows)
                return;
            int maxOffset = Mathf.Max(0, detailIngredIds.Count - visibleIngredRows);
            int next = Mathf.Clamp(ingredScroll + delta, 0, maxOffset);
            if (next == ingredScroll)
                return;
            ingredScroll = next;
            RefreshDetail();
            RefreshScrollChrome();
        }

        void RefreshScrollChrome()
        {
            bool canScroll = knownRecipes.Count > visibleRecipeRows;
            bool canUp = canScroll && scrollOffset > 0;
            bool canDown = canScroll && scrollOffset + visibleRecipeRows < knownRecipes.Count;
            SetScrollButtonState(scrollUpBtn, canUp, canScroll);
            SetScrollButtonState(scrollDownBtn, canDown, canScroll);
            if (rangeLabel != null)
            {
                if (knownRecipes.Count == 0)
                    rangeLabel.Text = string.Empty;
                else if (canScroll)
                {
                    int start = scrollOffset + 1;
                    int end = Mathf.Min(knownRecipes.Count, scrollOffset + visibleRecipeRows);
                    rangeLabel.Text = string.Format("{0}-{1} of {2}", start, end, knownRecipes.Count);
                }
                else
                    rangeLabel.Text = string.Format("{0}", knownRecipes.Count);
            }

            bool ingCanScroll = detailIngredIds.Count > visibleIngredRows;
            bool ingCanUp = ingCanScroll && ingredScroll > 0;
            bool ingCanDown = ingCanScroll && ingredScroll + visibleIngredRows < detailIngredIds.Count;
            SetScrollButtonState(ingredUpBtn, ingCanUp, ingCanScroll);
            SetScrollButtonState(ingredDownBtn, ingCanDown, ingCanScroll);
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
                detailEffects.Text = string.Empty;
                detailDesc.Text = "Find potion recipe items to learn formulae.";
                brewHint.Text = string.Empty;
                detailIngredIds.Clear();
                ingredScroll = 0;
                lastDetailFocus = -1;
                for (int i = 0; i < ingredLabels.Count; i++)
                    ingredLabels[i].Text = string.Empty;
                RefreshScrollChrome();
                return;
            }

            if (focusIndex != lastDetailFocus)
            {
                ingredScroll = 0;
                lastDetailFocus = focusIndex;
            }

            PotionRecipe recipe = knownRecipes[focusIndex];
            detailName.Text = recipe.DisplayName;

            List<string> effectNames = new List<string>();
            List<string> effectKeys = new List<string>();
            CollectRecipeEffects(recipe, effectNames, effectKeys);
            if (effectNames.Count > 0)
                detailEffects.Text = string.Join(", ", effectNames.ToArray());
            else
                detailEffects.Text = "Unknown powers";
            detailDesc.Text = DescribePotion(recipe, effectKeys, effectNames);

            detailIngredIds.Clear();
            if (recipe.Ingredients != null)
            {
                foreach (PotionRecipe.Ingredient ing in recipe.Ingredients)
                {
                    if (!detailIngredIds.Contains(ing.id))
                        detailIngredIds.Add(ing.id);
                }
            }

            int maxIngScroll = Mathf.Max(0, detailIngredIds.Count - visibleIngredRows);
            ingredScroll = Mathf.Clamp(ingredScroll, 0, maxIngScroll);

            for (int i = 0; i < ingredLabels.Count; i++)
            {
                int abs = ingredScroll + i;
                if (abs < 0 || abs >= detailIngredIds.Count)
                {
                    ingredLabels[i].Text = string.Empty;
                    continue;
                }

                int id = detailIngredIds[abs];
                int need = CountNeed(recipe, id);
                int have;
                ingredientHave.TryGetValue(id, out have);
                ItemTemplate template = DaggerfallUnity.Instance.ItemHelper.GetItemTemplate(id);
                string name = template.name ?? ("#" + id);
                bool ok = have >= need;
                ingredLabels[i].Text = string.Format("{0}  {1}/{2}", name, have, need);
                ingredLabels[i].TextColor = ok ? ModernMenuStyle.Better : ModernMenuStyle.Worse;
            }

            if (CanBrew(recipe))
            {
                brewHint.Text = "Ready to Brew";
                brewHint.TextColor = ModernMenuStyle.Better;
            }
            else
            {
                int missing = CountMissingIngredients(recipe);
                brewHint.Text = string.Format("Missing {0} ingredient(s)", missing);
                brewHint.TextColor = ModernMenuStyle.Worse;
            }

            RefreshScrollChrome();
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
            if (focusIndex >= scrollOffset + visibleRecipeRows)
                scrollOffset = focusIndex - visibleRecipeRows + 1;
            scrollOffset = Mathf.Clamp(scrollOffset, 0, Mathf.Max(0, knownRecipes.Count - visibleRecipeRows));
        }

        void RefreshChrome()
        {
            if (closeBtn != null)
                closeBtn.Enabled = IsTouchUiActive();
            if (titleLabel != null)
                titleLabel.Size = new Vector2(IsTouchUiActive() ? cardWidth - 62f : cardWidth - 16f, 12);
        }

        void RefreshPrompt()
        {
            if (promptLabel == null)
                return;
            promptLabel.Text = ModernMenuStyle.GamepadPrompt(
                "A/Y Brew Potion  -  ^ v Select  -  < > Ingred  -  B Close",
                "Tap recipe - Brew - ^ v Scroll - Close");
        }

        static bool IsTouchUiActive()
        {
            return AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity;
        }

        static void ClipTo(BaseScreenComponent component, Panel viewport)
        {
            if (component == null || viewport == null)
                return;
            component.RestrictedRenderAreaCoordinateType = BaseScreenComponent.RestrictedRenderArea_CoordinateType.CustomParent;
            component.RestrictedRenderAreaCustomParent = viewport;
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
            if (navigator.TryGetNavigationStep(out dx, out dy) && knownRecipes.Count > 0)
            {
                if (dy != 0)
                {
                    focusIndex = (focusIndex + dy + knownRecipes.Count) % knownRecipes.Count;
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                    RefreshAll();
                }
                else if (dx != 0)
                {
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                    ScrollIngredients(dx);
                }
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
