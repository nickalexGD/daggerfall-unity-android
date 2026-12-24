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

            detailLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, 88), string.Empty, panel);
            detailLabel.TextColor = new Color(0.85f, 0.88f, 0.9f);
            detailLabel.ShadowColor = Color.clear;
            detailLabel.TextScale = 0.65f;
            detailLabel.WrapText = true;
            detailLabel.WrapWords = true;
            detailLabel.MaxWidth = (int)(width - 16);

            TextLabel hint = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, height - 12),
                "A Select/Accept   X Spare Twist   Y Full Bounty   B Back", panel);
            hint.TextColor = new Color(0.65f, 0.7f, 0.75f);
            hint.ShadowColor = Color.clear;
            hint.TextScale = 0.62f;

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
                b.Label.TextScale = 0.7f;
                b.Label.TextColor = new Color(0.95f, 0.93f, 0.85f);
                b.Label.ShadowColor = Color.clear;
                b.BackgroundColor = new Color(0.1f, 0.12f, 0.18f, 0.92f);
                b.Outline.Enabled = true;
                b.Outline.Color = new Color(0.45f, 0.5f, 0.55f, 0.7f);
                b.OnMouseClick += (s, p) => SelectContract(idx);
                buttons.Add(b);
                y += 22f;
            }

            if (contracts.Count == 0)
                detailLabel.Text = "No contracts posted. Visit a tavern later, or refresh from Chronicle.";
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
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.PinModernObjective(c.Title, c.ObjectiveHint);
        }

        public override void Update()
        {
            base.Update();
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
                SelectContract(focusIndex);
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
    }
}
