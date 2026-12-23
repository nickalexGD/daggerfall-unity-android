// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Chronicle hub: Active Stories / World Status / shortcut to Tavern Contracts.
    /// LB/RB switch tabs; A opens beat or contracts; B closes.
    /// </summary>
    public class ModernChronicleWindow : DaggerfallPopupWindow
    {
        enum Tab { Stories, Status, Contracts }

        Panel panel;
        TextLabel titleLabel;
        TextLabel bodyLabel;
        TextLabel tabLabel;
        readonly List<Button> rowButtons = new List<Button>();
        readonly List<System.Action> rowActions = new List<System.Action>();
        Tab tab = Tab.Stories;
        int focusIndex;

        public ModernChronicleWindow(IUserInterfaceManager uiManager)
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

            titleLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, 4), "Chronicle & Contracts", panel);
            titleLabel.TextColor = new Color(0.98f, 0.9f, 0.55f);
            titleLabel.ShadowColor = Color.clear;

            tabLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, 16), string.Empty, panel);
            tabLabel.TextColor = new Color(0.7f, 0.85f, 1f);
            tabLabel.ShadowColor = Color.clear;
            tabLabel.TextScale = 0.7f;

            bodyLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, 28), string.Empty, panel);
            bodyLabel.TextColor = new Color(0.85f, 0.88f, 0.9f);
            bodyLabel.ShadowColor = Color.clear;
            bodyLabel.TextScale = 0.65f;
            bodyLabel.WrapText = true;
            bodyLabel.WrapWords = true;
            bodyLabel.MaxWidth = (int)(width - 16);

            TextLabel hint = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, height - 12),
                "LB/RB Tabs   A Open   B Back   D-Pad Navigate", panel);
            hint.TextColor = new Color(0.65f, 0.7f, 0.75f);
            hint.ShadowColor = Color.clear;
            hint.TextScale = 0.65f;

            RebuildTab();
        }

        public override void Update()
        {
            base.Update();

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxLB))
            {
                tab = (Tab)(((int)tab + 2) % 3);
                RebuildTab();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB))
            {
                tab = (Tab)(((int)tab + 1) % 3);
                RebuildTab();
            }

            int dy = 0;
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp)) dy = -1;
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown)) dy = 1;
            if (dy != 0 && rowButtons.Count > 0)
            {
                focusIndex = (focusIndex + dy + rowButtons.Count) % rowButtons.Count;
                RefreshFocus();
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA) && rowActions.Count > 0)
            {
                if (focusIndex >= 0 && focusIndex < rowActions.Count && rowActions[focusIndex] != null)
                    rowActions[focusIndex]();
            }
        }

        void RebuildTab()
        {
            for (int i = 0; i < rowButtons.Count; i++)
                panel.Components.Remove(rowButtons[i]);
            rowButtons.Clear();
            rowActions.Clear();
            focusIndex = 0;

            float width = panel.Size.x;
            switch (tab)
            {
                case Tab.Stories:
                    tabLabel.Text = "Active Stories";
                    bodyLabel.Text = "Choose a tale to continue. Keep answers short — the Bay hates lectures.";
                    BuildStoryRows(width);
                    break;
                case Tab.Status:
                    tabLabel.Text = "World Status & Reputation";
                    BuildStatus(width);
                    break;
                case Tab.Contracts:
                    tabLabel.Text = "Tavern Contracts";
                    bodyLabel.Text = "Witcher-style notices. Best checked inside any tavern.";
                    AddRow(10, 48, width - 20, "Open Contract Board", () =>
                    {
                        uiManager.PushWindow(new ModernContractBoardWindow(uiManager));
                    });
                    if (DynamicQuestDirector.Instance != null)
                    {
                        AddRow(10, 70, width - 20, "Refresh Board (Tavern)", () =>
                        {
                            DynamicQuestDirector.Instance.RefreshTavernContracts();
                            DaggerfallUI.AddHUDText("Contract board refreshed.");
                        });
                    }
                    break;
            }
            RefreshFocus();
        }

        void BuildStoryRows(float width)
        {
            float y = 48f;
            if (ModernQuestStateStore.Instance == null)
            {
                bodyLabel.Text = "No chronicle data yet.";
                return;
            }

            int shown = 0;
            for (int i = 0; i < ModernQuestCatalog.Arcs.Length; i++)
            {
                ModernQuestArc arc = ModernQuestCatalog.Arcs[i];
                var state = ModernQuestStateStore.Instance.GetOrCreateArc(arc.Id);
                if (state.StageId == "locked")
                    continue;

                string suffix = state.Completed ? " (Closed)" : " — continue";
                string label = arc.Title + suffix;
                string capturedId = arc.Id;
                bool done = state.Completed;
                AddRow(10, y, width - 20, label, () =>
                {
                    if (done)
                    {
                        DaggerfallUI.AddHUDText("This chronicle page is finished.");
                        return;
                    }
                    CloseWindow();
                    if (DynamicQuestDirector.Instance != null)
                        DynamicQuestDirector.Instance.OpenCurrentBeat(capturedId);
                });
                y += 20f;
                shown++;
                if (shown >= 5)
                    break;
            }

            if (shown == 0)
                bodyLabel.Text = "No active stories yet. Play naturally — hooks find you.";
        }

        void BuildStatus(float width)
        {
            var sb = new System.Text.StringBuilder();
            if (ModernQuestStateStore.Instance != null)
            {
                var data = ModernQuestStateStore.Instance.Data;
                sb.AppendFormat("Contracts done: {0}   Foes felled: {1}\n", data.ContractsCompleted, data.EnemiesSlain);
                if (data.WorldTitles != null && data.WorldTitles.Count > 0)
                {
                    sb.Append("Titles: ");
                    for (int i = 0; i < data.WorldTitles.Count; i++)
                    {
                        if (i > 0) sb.Append(", ");
                        sb.Append(data.WorldTitles[i]);
                    }
                }
                else
                    sb.Append("Titles: (none yet)");
            }
            bodyLabel.Text = sb.ToString();

            AddRow(10, 70, width - 20, "Pin Active Story to Compass", () =>
            {
                if (QuestPinStore.Instance != null)
                    QuestPinStore.Instance.RefreshModernPin();
                DaggerfallUI.AddHUDText("Compass pin refreshed.");
            });
        }

        void AddRow(float x, float y, float w, string label, System.Action action)
        {
            Button b = DaggerfallUI.AddButton(new Vector2(x, y), new Vector2(w, 16), panel);
            b.Label.Text = label;
            b.Label.TextScale = 0.68f;
            b.Label.TextColor = new Color(0.95f, 0.93f, 0.85f);
            b.Label.ShadowColor = Color.clear;
            b.BackgroundColor = new Color(0.1f, 0.12f, 0.18f, 0.92f);
            b.Outline.Enabled = true;
            b.Outline.Color = new Color(0.45f, 0.5f, 0.55f, 0.7f);
            System.Action captured = action;
            b.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                if (captured != null) captured();
            };
            rowButtons.Add(b);
            rowActions.Add(action);
        }

        void RefreshFocus()
        {
            for (int i = 0; i < rowButtons.Count; i++)
            {
                bool on = i == focusIndex;
                rowButtons[i].Outline.Color = on
                    ? new Color(1f, 0.82f, 0.28f, 0.95f)
                    : new Color(0.45f, 0.5f, 0.55f, 0.7f);
            }
        }
    }
}
