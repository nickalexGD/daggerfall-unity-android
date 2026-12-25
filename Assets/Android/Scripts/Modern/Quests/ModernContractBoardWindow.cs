// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Endless dynamic tavern contract board — 3 rotating Witcher-style notices with twist turn-in.
    /// </summary>
    public class ModernContractBoardWindow : DaggerfallPopupWindow
    {
        Panel panel;
        TextLabel detailLabel;
        TextLabel hint;
        Button spareBtn;
        Button bountyBtn;
        Button closeBtn;
        readonly List<Button> buttons = new List<Button>();
        readonly List<ModernContractState> contracts = new List<ModernContractState>();
        int focusIndex;
        int selected = -1;

        public ModernContractBoardWindow(IUserInterfaceManager uiManager)
            : base(uiManager)
        {
            AllowCancel = true;
        }

        protected override void Setup()
        {
            ParentPanel.BackgroundColor = ScreenDimColor;
            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            float width = unfolded ? 310f : 300f;
            float height = unfolded ? 175f : 168f;

            panel = new Panel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Middle,
                Size = new Vector2(width, height),
                BackgroundColor = new Color(0.04f, 0.05f, 0.09f, 0.96f)
            };
            panel.Outline.Enabled = true;
            panel.Outline.Color = new Color(0.9f, 0.75f, 0.3f, 0.85f);
            NativePanel.Components.Add(panel);

            TextLabel title = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, 4), "Tavern Contract Board", panel);
            title.TextColor = new Color(0.98f, 0.9f, 0.55f);
            title.ShadowColor = Color.clear;

            closeBtn = ModernMenuStyle.MakeButton(panel, new Rect(width - 50, 2, 46, 12), "Close", new Color(0.18f, 0.1f, 0.1f, 0.95f));
            closeBtn.Label.TextScale = 0.52f;
            closeBtn.OnMouseClick += (s, p) => CloseWindow();

            detailLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, 86), string.Empty, panel);
            detailLabel.TextColor = new Color(0.85f, 0.88f, 0.9f);
            detailLabel.ShadowColor = Color.clear;
            detailLabel.TextScale = 0.78f;
            detailLabel.WrapText = true;
            detailLabel.WrapWords = true;
            detailLabel.MaxWidth = (int)(width - 16);

            float actionY = height - 28f;
            float actionW = (width - 22f) * 0.5f;
            spareBtn = ModernMenuStyle.MakeButton(panel, new Rect(8, actionY, actionW, 13), "Spare (½ Gold)", new Color(0.12f, 0.16f, 0.12f, 0.95f));
            spareBtn.Label.TextScale = 0.55f;
            spareBtn.OnMouseClick += (s, p) => TurnIn(true);
            spareBtn.Enabled = false;

            bountyBtn = ModernMenuStyle.MakeButton(panel, new Rect(12 + actionW, actionY, actionW, 13), "Claim Full Bounty", new Color(0.18f, 0.14f, 0.08f, 0.95f));
            bountyBtn.Label.TextScale = 0.55f;
            bountyBtn.OnMouseClick += (s, p) => TurnIn(false);
            bountyBtn.Enabled = false;

            hint = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, height - 12), string.Empty, panel);
            hint.TextColor = new Color(0.65f, 0.7f, 0.75f);
            hint.ShadowColor = Color.clear;
            hint.TextScale = 0.62f;
            RefreshHint();

            if (DynamicQuestDirector.Instance != null
                && (ModernQuestStateStore.Instance == null || ModernQuestStateStore.Instance.GetActiveContracts().Count == 0))
            {
                DynamicQuestDirector.Instance.RefreshTavernContracts();
            }

            RebuildList(width);
        }

        void RebuildList(float width)
        {
            for (int i = 0; i < buttons.Count; i++)
                panel.Components.Remove(buttons[i]);
            buttons.Clear();
            contracts.Clear();

            if (ModernQuestStateStore.Instance != null)
                contracts.AddRange(ModernQuestStateStore.Instance.GetActiveContracts());

            float y = 20f;
            for (int i = 0; i < contracts.Count && i < 3; i++)
            {
                ModernContractState c = contracts[i];
                string label = string.Format("{0}  ({1}g)", c.Title, c.GoldReward);
                int idx = i;
                Button b = DaggerfallUI.AddButton(new Vector2(10, y), new Vector2(width - 20, 18), panel);
                b.Label.Text = label;
                b.Label.TextScale = 0.78f;
                b.Label.TextColor = new Color(0.95f, 0.93f, 0.85f);
                b.Label.ShadowColor = Color.clear;
                b.BackgroundColor = new Color(0.1f, 0.12f, 0.18f, 0.92f);
                b.Outline.Enabled = true;
                b.Outline.Color = new Color(0.45f, 0.5f, 0.55f, 0.7f);
                b.OnMouseClick += (s, p) =>
                {
                    SelectContract(idx);
                    AcceptSelectedContract();
                };
                buttons.Add(b);
                y += 22f;
            }

            if (contracts.Count == 0)
            {
                selected = -1;
                detailLabel.Text = "No contracts posted. Visit a tavern later, or refresh from Chronicle.";
                RefreshActionButtons();
            }
            else
                SelectContract(0);
        }

        void SelectContract(int idx)
        {
            if (idx < 0 || idx >= contracts.Count)
                return;
            selected = idx;
            focusIndex = idx;
            ModernContractState c = contracts[idx];
            detailLabel.Text = c.Body + "\n" + c.ObjectiveHint
                + (string.IsNullOrEmpty(c.ArmorRewardId) ? string.Empty : "\nPossible unique armor reward.");
            RefreshFocus();
            RefreshActionButtons();
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.PinModernObjective(c.Title, c.ObjectiveHint);
        }

        void AcceptSelectedContract()
        {
            if (selected < 0 || selected >= contracts.Count)
                SelectContract(focusIndex);
            if (selected < 0 || selected >= contracts.Count)
                return;
            ModernContractState c = contracts[selected];
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.PinModernObjective(c.Title, c.ObjectiveHint);
            string msg = "Accepted: " + c.Title + ". Tracked on compass.";
            detailLabel.Text = c.Body + "\n" + c.ObjectiveHint
                + (string.IsNullOrEmpty(c.ArmorRewardId) ? string.Empty : "\nPossible unique armor reward.")
                + "\n" + msg;
            if (ModernQuestToast.Instance != null)
                ModernQuestToast.Show(msg, 3.2f);
            else
                DaggerfallUI.AddHUDText(msg);
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        public override void Update()
        {
            base.Update();
            RefreshHint();
            RefreshActionButtons();

            if (buttons.Count == 0)
                return;

            int dy = 0;
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp)) dy = -1;
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown)) dy = 1;
            if (dy != 0)
            {
                focusIndex = (focusIndex + dy + buttons.Count) % buttons.Count;
                SelectContract(focusIndex);
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxA);
                AcceptSelectedContract();
            }

            // X = spare twist turn-in, Y = full bounty
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxX))
                TurnIn(true);
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY))
                TurnIn(false);
        }

        void TurnIn(bool spareTwist)
        {
            if (selected < 0 || selected >= contracts.Count || DynamicQuestDirector.Instance == null)
                return;
            DynamicQuestDirector.Instance.TurnInContract(contracts[selected], spareTwist);
            CloseWindow();
        }

        void RefreshFocus()
        {
            for (int i = 0; i < buttons.Count; i++)
            {
                bool on = i == focusIndex;
                buttons[i].Outline.Color = on
                    ? new Color(1f, 0.82f, 0.28f, 0.95f)
                    : new Color(0.45f, 0.5f, 0.55f, 0.7f);
            }
        }

        void RefreshActionButtons()
        {
            bool show = selected >= 0 && selected < contracts.Count;
            if (spareBtn != null)
                spareBtn.Enabled = show;
            if (bountyBtn != null)
                bountyBtn.Enabled = show;
        }

        void RefreshHint()
        {
            if (hint == null)
                return;
            hint.Text = ModernMenuStyle.GamepadPrompt(
                "A Accept   X Spare Twist   Y Full Bounty   B Back",
                "Tap contract   Spare   Claim   Close");
        }
    }
}
