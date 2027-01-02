// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Visual 2-column save/load card grid for Android (Z Fold 8 4:3).
    /// </summary>
    public class ModernSaveLoadOverlay : DaggerfallUnitySaveGameWindow
    {
        struct SaveCard
        {
            public int Key;
            public SaveInfo_v1 Info;
        }

        Panel card;
        TextLabel headerLabel;
        TextLabel promptHint;
        Button newSaveBtn;
        Button deleteBtn;
        Button confirmDeleteBtn;
        Button cancelDeleteBtn;
        Button prevPageBtn;
        Button nextPageBtn;
        Button closeBtn;
        readonly List<Button> cards = new List<Button>();
        readonly List<SaveCard> saves = new List<SaveCard>();
        readonly GamepadMenuNavigator navigator = new GamepadMenuNavigator();
        int focusIndex;
        int page;
        const int CardsPerPage = 6; // 2×3
        bool confirmDelete;
        bool modernBuilt;

        public ModernSaveLoadOverlay(IUserInterfaceManager uiManager, Modes mode, DaggerfallBaseWindow previous = null, bool displayMostRecentChar = false)
            : base(uiManager, mode, previous, displayMostRecentChar)
        {
        }

        protected override void Setup()
        {
            AllowCancel = false;
            // Opaque letterbox so Fold edges never show corrupted/transparent chrome behind the grid.
            ParentPanel.BackgroundColor = new Color(0.02f, 0.02f, 0.03f, 1f);
            NativePanel.BackgroundColor = Color.clear;

            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            float width = unfolded ? 310f : 300f;
            float height = unfolded ? 180f : 172f;

            card = ModernMenuStyle.MakeCard(new Vector2(width, height));
            NativePanel.Components.Add(card);

            headerLabel = ModernMenuStyle.Label(card, new Vector2(8, 3), string.Empty, ModernMenuStyle.GoldSoft, 0.8f);
            headerLabel.MaxWidth = (int)(width - 62);
            ModernV7Fonts.Apply(headerLabel, ModernV7Fonts.CinzelMedium, 28f);
            promptHint = ModernMenuStyle.Label(card, new Vector2(6, height - 14), string.Empty, ModernMenuStyle.MutedText, 0.72f);
            promptHint.WrapText = true;
            promptHint.WrapWords = true;
            promptHint.MaxWidth = (int)(width - 12);
            promptHint.Size = new Vector2(width - 12, 16);
            promptHint.HorizontalAlignment = HorizontalAlignment.Center;
            ModernV7Fonts.Apply(promptHint, ModernV7Fonts.GaramondMedium, 18f);

            closeBtn = ModernMenuStyle.MakeButton(card, new Rect(width - 50, 2, 46, 12), "X Close", new Color(0.18f, 0.1f, 0.1f, 0.95f));
            closeBtn.Label.TextScale = 0.55f;
            closeBtn.OnMouseClick += (s, p) =>
            {
                if (confirmDelete)
                {
                    confirmDelete = false;
                    RefreshPrompt();
                    RefreshActionButtons();
                    return;
                }
                CloseWindow();
            };

            // Slightly taller cards so date lines + AUTO/MANUAL pills never collide with titles.
            float cardW = (width - 24) / 2f;
            float cardH = unfolded ? 38f : 36f;
            float cardGap = 3f;
            float cardsTop = 16f;
            for (int i = 0; i < CardsPerPage; i++)
            {
                int col = i % 2;
                int row = i / 2;
                float x = 8 + col * (cardW + 8);
                float y = cardsTop + row * (cardH + cardGap);
                Button btn = DaggerfallUI.AddButton(new Rect(x, y, cardW, cardH), card);
                btn.BackgroundColor = new Color(0.06f, 0.07f, 0.1f, 0.95f);
                btn.Outline.Enabled = true;
                btn.Outline.Color = ModernMenuStyle.Gold;
                int captured = i;
                btn.OnMouseClick += (s, p) =>
                {
                    if (confirmDelete)
                        return;
                    if (saves.Count == 0 && Mode == Modes.SaveGame && captured == 0)
                    {
                        QuickNewSave();
                        return;
                    }
                    focusIndex = page * CardsPerPage + captured;
                    if (focusIndex < saves.Count)
                        ActivateFocused(false);
                    RefreshCards();
                };
                TextLabel line1 = ModernMenuStyle.Label(btn, new Vector2(3, 2), string.Empty, ModernMenuStyle.GoldSoft, 0.82f);
                TextLabel line2 = ModernMenuStyle.Label(btn, new Vector2(3, 13), string.Empty, ModernMenuStyle.BodyText, 0.72f);
                TextLabel line3 = ModernMenuStyle.Label(btn, new Vector2(3, 26), string.Empty, ModernMenuStyle.MutedText, 0.68f);
                TextLabel pill = ModernMenuStyle.Label(btn, new Vector2(cardW - 40, 2), string.Empty, Color.white, 0.68f);
                ModernV7Fonts.Apply(line1, ModernV7Fonts.GaramondSemiBold, 20f);
                ModernV7Fonts.Apply(line2, ModernV7Fonts.GaramondRegular, 17f);
                ModernV7Fonts.Apply(line3, ModernV7Fonts.GaramondRegular, 16f);
                ModernV7Fonts.Apply(pill, ModernV7Fonts.GaramondSemiBold, 16f);
                btn.Tag = new TextLabel[] { line1, line2, line3, pill };
                cards.Add(btn);
            }

            float actionY = cardsTop + 3f * (cardH + cardGap) + 1f;
            float btnH = 12f;
            newSaveBtn = ModernMenuStyle.MakeButton(card, new Rect(6, actionY, 70, btnH), "+ New Save", new Color(0.12f, 0.16f, 0.12f, 0.95f));
            newSaveBtn.Label.TextScale = 0.62f;
            newSaveBtn.OnMouseClick += (s, p) =>
            {
                if (Mode == Modes.SaveGame && !confirmDelete)
                    QuickNewSave();
            };

            deleteBtn = ModernMenuStyle.MakeButton(card, new Rect(70, actionY, 46, btnH), "Delete", new Color(0.2f, 0.1f, 0.1f, 0.95f));
            deleteBtn.Label.TextScale = 0.5f;
            deleteBtn.OnMouseClick += (s, p) =>
            {
                if (confirmDelete || saves.Count == 0)
                    return;
                confirmDelete = true;
                RefreshPrompt();
                RefreshActionButtons();
            };

            confirmDeleteBtn = ModernMenuStyle.MakeButton(card, new Rect(6, actionY, 78, btnH), "Confirm Delete", new Color(0.28f, 0.1f, 0.1f, 0.95f));
            confirmDeleteBtn.Label.TextScale = 0.48f;
            confirmDeleteBtn.Enabled = false;
            confirmDeleteBtn.OnMouseClick += (s, p) =>
            {
                if (!confirmDelete)
                    return;
                DoDeleteFocused();
                confirmDelete = false;
                RefreshPrompt();
                RefreshActionButtons();
            };

            cancelDeleteBtn = ModernMenuStyle.MakeButton(card, new Rect(88, actionY, 50, btnH), "Cancel", new Color(0.14f, 0.14f, 0.18f, 0.95f));
            cancelDeleteBtn.Label.TextScale = 0.5f;
            cancelDeleteBtn.Enabled = false;
            cancelDeleteBtn.OnMouseClick += (s, p) =>
            {
                confirmDelete = false;
                RefreshPrompt();
                RefreshActionButtons();
            };

            prevPageBtn = ModernMenuStyle.MakeButton(card, new Rect(width - 108, actionY, 48, btnH), "< Prev", new Color(0.12f, 0.14f, 0.18f, 0.95f));
            prevPageBtn.Label.TextScale = 0.48f;
            prevPageBtn.OnMouseClick += (s, p) =>
            {
                if (!confirmDelete)
                    ChangePage(-1);
            };

            nextPageBtn = ModernMenuStyle.MakeButton(card, new Rect(width - 56, actionY, 50, btnH), "Next >", new Color(0.12f, 0.14f, 0.18f, 0.95f));
            nextPageBtn.Label.TextScale = 0.48f;
            nextPageBtn.OnMouseClick += (s, p) =>
            {
                if (!confirmDelete)
                    ChangePage(1);
            };

            // Keep a hidden text box so protected helpers that touch saveNameTextBox stay safe
            saveNameTextBox.Position = new Vector2(-1000, -1000);
            saveNameTextBox.Size = new Vector2(1, 1);
            NativePanel.Components.Add(saveNameTextBox);

            modernBuilt = true;
            currentPlayerName = GameManager.Instance != null && GameManager.Instance.PlayerEntity != null
                ? GameManager.Instance.PlayerEntity.Name
                : string.Empty;
            RebuildSaves();
            RefreshHeader();
            RefreshPrompt();
            RefreshActionButtons();
        }

        public override void OnPush()
        {
            // Skip classic OnPush UI refresh — run minimal state init
            if (GameManager.Instance != null && GameManager.Instance.PlayerEntity != null)
                currentPlayerName = GameManager.Instance.PlayerEntity.Name;

            if (displayMostRecentChar && GameManager.Instance != null && GameManager.Instance.SaveLoadManager != null)
            {
                GameManager.Instance.SaveLoadManager.EnumerateSaves();
                int recent = GameManager.Instance.SaveLoadManager.FindMostRecentSave();
                if (recent != -1)
                {
                    SaveInfo_v1 info = GameManager.Instance.SaveLoadManager.GetSaveInfo(recent);
                    if (!string.IsNullOrEmpty(info.characterName))
                        currentPlayerName = info.characterName;
                }
            }

            confirmDelete = false;
            page = 0;
            focusIndex = 0;
            if (modernBuilt)
            {
                RebuildSaves();
                RefreshHeader();
                RefreshPrompt();
                RefreshActionButtons();
            }
        }

        public override void Update()
        {
            if (!IsSetup)
            {
                // Trigger Setup via base machinery without classic Update side-effects
                base.Update();
                return;
            }

            // Avoid classic Enter-to-save / loading countdown path unless loading
            if (loading)
            {
                base.Update();
                return;
            }

            ParentPanel.Update();
            RefreshPrompt();
            RefreshActionButtons();

            if (AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity)
            {
                if (InputManager.Instance != null && InputManager.Instance.GetBackButtonUp())
                {
                    if (confirmDelete)
                    {
                        confirmDelete = false;
                        RefreshPrompt();
                        RefreshActionButtons();
                    }
                    else
                        CloseWindow();
                }
                return;
            }

            int dx, dy;
            if (navigator.TryGetNavigationStep(out dx, out dy))
            {
                MoveFocus(dx, dy);
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxLB)
                || AndroidXboxGamepadAdapter.LeftTriggerDown)
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxLB);
                ChangePage(-1);
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB)
                     || AndroidXboxGamepadAdapter.RightTriggerDown)
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxRB);
                ChangePage(1);
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
            {
                ModernMenuStyle.ConsumeA();
                if (confirmDelete)
                {
                    DoDeleteFocused();
                    confirmDelete = false;
                    RefreshPrompt();
                    RefreshActionButtons();
                }
                else
                {
                    ActivateFocused(false);
                }
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY) && Mode == Modes.SaveGame)
            {
                ModernMenuStyle.ConsumeY();
                QuickNewSave();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxX))
            {
                ModernMenuStyle.ConsumeX();
                if (!confirmDelete)
                {
                    confirmDelete = true;
                    RefreshPrompt();
                    RefreshActionButtons();
                }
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
                    CloseWindow();
                }
            }
        }

        void RebuildSaves()
        {
            saves.Clear();
            if (GameManager.Instance == null || GameManager.Instance.SaveLoadManager == null)
                return;

            SaveLoadManager mgr = GameManager.Instance.SaveLoadManager;
            mgr.EnumerateSaves();
            int[] keys = mgr.GetCharacterSaveKeys(currentPlayerName);
            if (keys == null)
                return;

            var list = new List<SaveCard>();
            for (int i = 0; i < keys.Length; i++)
            {
                SaveInfo_v1 info = mgr.GetSaveInfo(keys[i]);
                list.Add(new SaveCard { Key = keys[i], Info = info });
            }
            saves.AddRange(list.OrderByDescending(s => s.Info.dateAndTime != null ? s.Info.dateAndTime.realTime : 0L));

            if (focusIndex >= saves.Count)
                focusIndex = Mathf.Max(0, saves.Count - 1);
            EnsurePage();
            RefreshCards();
        }

        void EnsurePage()
        {
            int pageCount = Mathf.Max(1, (saves.Count + CardsPerPage - 1) / CardsPerPage);
            page = Mathf.Clamp(page, 0, pageCount - 1);
            if (focusIndex < page * CardsPerPage || focusIndex >= (page + 1) * CardsPerPage)
                page = focusIndex / CardsPerPage;
        }

        void ChangePage(int delta)
        {
            int pageCount = Mathf.Max(1, (saves.Count + CardsPerPage - 1) / CardsPerPage);
            int next = page + delta;
            if (next < 0 || next >= pageCount)
                return;
            page = next;
            focusIndex = page * CardsPerPage;
            if (focusIndex >= saves.Count)
                focusIndex = Mathf.Max(0, saves.Count - 1);
            RefreshCards();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        void MoveFocus(int dx, int dy)
        {
            if (saves.Count == 0)
                return;
            int local = focusIndex - page * CardsPerPage;
            int col = local % 2;
            int row = local / 2;
            col = Mathf.Clamp(col + dx, 0, 1);
            row = Mathf.Clamp(row + dy, 0, 2);
            int nextLocal = row * 2 + col;
            int next = page * CardsPerPage + nextLocal;
            if (next >= saves.Count)
                next = saves.Count - 1;
            focusIndex = Mathf.Max(0, next);
            RefreshCards();
        }

        void RefreshHeader()
        {
            if (headerLabel == null)
                return;
            string action = Mode == Modes.SaveGame ? "Save Game" : "Load Game";
            int pageCount = Mathf.Max(1, (saves.Count + CardsPerPage - 1) / CardsPerPage);
            headerLabel.Text = string.Format("{0} - {1}   p{2}/{3}", action, currentPlayerName, page + 1, pageCount);
        }

        void RefreshCards()
        {
            EnsurePage();
            RefreshHeader();
            for (int i = 0; i < cards.Count; i++)
            {
                int idx = page * CardsPerPage + i;
                Button btn = cards[i];
                TextLabel[] labels = btn.Tag as TextLabel[];
                if (idx < 0 || idx >= saves.Count)
                {
                    bool createFirst = saves.Count == 0 && Mode == Modes.SaveGame && i == 0 && page == 0;
                    btn.Enabled = createFirst;
                    if (createFirst)
                    {
                        btn.BackgroundColor = ModernMenuStyle.FocusFill;
                        btn.Outline.Color = ModernMenuStyle.FocusGold;
                        if (labels != null && labels.Length >= 4)
                        {
                            labels[0].Text = "+ Create First Save";
                            labels[0].TextColor = ModernMenuStyle.FocusGold;
                            labels[1].Text = "Tap to write a new manual save";
                            labels[2].Text = string.Empty;
                            labels[3].Text = string.Empty;
                        }
                    }
                    else if (labels != null && labels.Length >= 4)
                    {
                        labels[0].Text = string.Empty;
                        labels[1].Text = string.Empty;
                        labels[2].Text = string.Empty;
                        labels[3].Text = string.Empty;
                    }
                    continue;
                }
                btn.Enabled = true;
                SaveCard sc = saves[idx];
                SaveInfo_v1 info = sc.Info;
                bool focused = idx == focusIndex;
                btn.BackgroundColor = focused ? ModernMenuStyle.FocusFill : new Color(0.06f, 0.07f, 0.1f, 0.95f);
                btn.Outline.Color = focused ? ModernMenuStyle.FocusGold : ModernMenuStyle.Gold;

                string gameDate = "-";
                try
                {
                    var dt = new DaggerfallDateTime();
                    dt.FromClassicDaggerfallTime((uint)info.dateAndTime.gameTime);
                    gameDate = dt.DateString();
                }
                catch { }

                string realDate = "-";
                try
                {
                    realDate = DateTime.FromBinary(info.dateAndTime.realTime).ToShortDateString();
                }
                catch { }

                bool isAuto = IsAutoSaveName(info.saveName);
                if (labels != null && labels.Length >= 4)
                {
                    labels[3].Text = isAuto ? "AUTO" : "MANUAL";
                    labels[3].TextColor = isAuto ? ModernMenuStyle.AutoPill : ModernMenuStyle.ManualPill;
                    // Keep AUTO/MANUAL flush-right and reserve title width so long names never collide.
                    float pillW = Mathf.Max(28f, labels[3].TextWidth + 4f);
                    labels[3].Position = new Vector2(Mathf.Max(8f, btn.Size.x - pillW - 4f), 2f);
                    labels[0].Text = string.IsNullOrEmpty(info.saveName) ? "(unnamed)" : info.saveName;
                    labels[0].TextColor = focused ? ModernMenuStyle.FocusGold : ModernMenuStyle.GoldSoft;
                    labels[0].MaxWidth = Mathf.Max(20, (int)(labels[3].Position.x - 8f));
                    labels[1].Text = string.Format("{0}  -  {1}", info.characterName, gameDate);
                    labels[2].Text = string.Format("Saved {0}", realDate);
                }
            }
            RefreshActionButtons();
        }

        static bool IsAutoSaveName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return false;
            return string.Equals(name, "QuickSave", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "AutoSave", StringComparison.OrdinalIgnoreCase);
        }

        void RefreshPrompt()
        {
            if (promptHint == null)
                return;
            if (confirmDelete)
            {
                promptHint.Text = ModernMenuStyle.GamepadPrompt("A Confirm Delete  -  B Cancel", "Confirm Delete  -  Cancel  -  Close");
                return;
            }
            if (Mode == Modes.SaveGame)
            {
                promptHint.Text = ModernMenuStyle.GamepadPrompt(
                    "A Save/Overwrite  -  Y New Manual  -  X Delete  -  B Back",
                    "Tap slot  -  + New Save  -  Delete  -  Prev/Next  -  Close");
            }
            else
            {
                promptHint.Text = ModernMenuStyle.GamepadPrompt(
                    "A Load  -  X Delete  -  LB/RB Page  -  B Back",
                    "Tap slot  -  Delete  -  Prev/Next  -  Close");
            }
        }

        void RefreshActionButtons()
        {
            if (!modernBuilt)
                return;

            int pageCount = Mathf.Max(1, (saves.Count + CardsPerPage - 1) / CardsPerPage);
            bool hasSaves = saves.Count > 0;

            if (newSaveBtn != null)
                newSaveBtn.Enabled = Mode == Modes.SaveGame && !confirmDelete;
            if (deleteBtn != null)
                deleteBtn.Enabled = hasSaves && !confirmDelete;
            if (confirmDeleteBtn != null)
                confirmDeleteBtn.Enabled = confirmDelete;
            if (cancelDeleteBtn != null)
                cancelDeleteBtn.Enabled = confirmDelete;
            if (prevPageBtn != null)
                prevPageBtn.Enabled = !confirmDelete && page > 0;
            if (nextPageBtn != null)
                nextPageBtn.Enabled = !confirmDelete && page < pageCount - 1;
            if (closeBtn != null)
                closeBtn.Enabled = true;

            // Hide confirm pair unless needed so they don't cover New/Delete.
            if (confirmDeleteBtn != null)
                confirmDeleteBtn.Enabled = confirmDelete;
            if (newSaveBtn != null && confirmDelete)
                newSaveBtn.Enabled = false;
            if (deleteBtn != null && confirmDelete)
                deleteBtn.Enabled = false;
        }

        void ActivateFocused(bool forceNew)
        {
            if (Mode == Modes.SaveGame)
            {
                if (forceNew || saves.Count == 0)
                {
                    QuickNewSave();
                    return;
                }
                if (focusIndex < 0 || focusIndex >= saves.Count)
                    return;
                string name = saves[focusIndex].Info.saveName;
                saveNameTextBox.Text = name;
                // Overwrite confirm
                DaggerfallMessageBox messageBox = new DaggerfallMessageBox(uiManager, this);
                messageBox.SetText(new string[] { TextManager.Instance.GetLocalizedText("confirmOverwriteSave"), "" });
                messageBox.AddButton(DaggerfallMessageBox.MessageBoxButtons.Yes);
                messageBox.AddButton(DaggerfallMessageBox.MessageBoxButtons.No);
                messageBox.OnButtonClick += (sender, button) =>
                {
                    sender.CloseWindow();
                    if (button == DaggerfallMessageBox.MessageBoxButtons.Yes)
                    {
                        GameManager.Instance.SaveLoadManager.Save(currentPlayerName, name);
                        if (ModernQuestToast.Instance != null)
                            ModernQuestToast.Show("Game Saved", 3.2f);
                        CloseWindow();
                    }
                };
                uiManager.PushWindow(messageBox);
            }
            else
            {
                if (focusIndex < 0 || focusIndex >= saves.Count)
                    return;
                string name = saves[focusIndex].Info.saveName;
                saveNameTextBox.Text = name;
                GameManager.Instance.SaveLoadManager.PromptLoadGame(currentPlayerName, name, () =>
                {
                    loading = true;
                    loadingCountdown = 2;
                });
            }
        }

        void QuickNewSave()
        {
            string name = string.Format("Manual {0}", DateTime.Now.ToString("MMM d HH:mm"));
            if (name.Length > 26)
                name = name.Substring(0, 26);
            GameManager.Instance.SaveLoadManager.Save(currentPlayerName, name);
            if (ModernQuestToast.Instance != null)
                ModernQuestToast.Show("Game Saved", 3.2f);
            else
                DaggerfallUI.AddHUDText("Game Saved");
            CloseWindow();
        }

        void DoDeleteFocused()
        {
            if (focusIndex < 0 || focusIndex >= saves.Count)
                return;
            int key = saves[focusIndex].Key;
            GameManager.Instance.SaveLoadManager.DeleteSaveFolder(key);
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            RebuildSaves();
            RefreshPrompt();
        }
    }
}
