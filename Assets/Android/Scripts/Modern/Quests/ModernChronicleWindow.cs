// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Chronicle hub: Stories / Town / Status / Contracts — full gamepad, Z Fold aware.
    /// </summary>
    public class ModernChronicleWindow : DaggerfallPopupWindow
    {
        const int StoriesPerPage = 5;

        enum Tab { Stories, Town, Status, Contracts }

        struct StoryRow
        {
            public string ArcId;
            public string Label;
            public bool Completed;
            public bool ObjectiveReady;
            public bool ObjectiveBlocked;
            public string Progress;
            public string StageTitle;
            public string StageBody;
            public string PinText;
        }

        Panel panel;
        TextLabel titleLabel;
        TextLabel bodyLabel;
        TextLabel tabLabel;
        TextLabel pageLabel;
        readonly List<Button> rowButtons = new List<Button>();
        readonly List<System.Action> rowActions = new List<System.Action>();
        readonly List<StoryRow> storyRows = new List<StoryRow>();
        Tab tab = Tab.Stories;
        int focusIndex;
        int storyPage;
        const int TabCount = 4;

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

            pageLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(width - 72, 16), string.Empty, panel);
            pageLabel.TextColor = new Color(0.85f, 0.78f, 0.45f);
            pageLabel.ShadowColor = Color.clear;
            pageLabel.TextScale = 0.65f;

            bodyLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, 28), string.Empty, panel);
            bodyLabel.TextColor = new Color(0.85f, 0.88f, 0.9f);
            bodyLabel.ShadowColor = Color.clear;
            bodyLabel.TextScale = 0.65f;
            bodyLabel.WrapText = true;
            bodyLabel.WrapWords = true;
            bodyLabel.MaxWidth = (int)(width - 16);

            TextLabel hint = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, height - 12),
                "LB/RB Tabs   LT/RT Page   A Open   B Back   D-Pad Navigate", panel);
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
                tab = (Tab)(((int)tab + TabCount - 1) % TabCount);
                storyPage = 0;
                RebuildTab();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB))
            {
                tab = (Tab)(((int)tab + 1) % TabCount);
                storyPage = 0;
                RebuildTab();
            }

            if (tab == Tab.Stories)
            {
                if (AndroidXboxGamepadAdapter.LeftTriggerDown)
                    ChangeStoryPage(-1);
                else if (AndroidXboxGamepadAdapter.RightTriggerDown)
                    ChangeStoryPage(1);
            }

            int dy = 0;
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp)) dy = -1;
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown)) dy = 1;
            if (dy != 0 && rowButtons.Count > 0)
            {
                int next = focusIndex + dy;
                if (tab == Tab.Stories && storyRows.Count > StoriesPerPage)
                {
                    if (next < 0)
                    {
                        ChangeStoryPage(-1);
                        focusIndex = rowButtons.Count > 0 ? rowButtons.Count - 1 : 0;
                        RefreshFocus();
                        return;
                    }
                    if (next >= rowButtons.Count)
                    {
                        ChangeStoryPage(1);
                        focusIndex = 0;
                        RefreshFocus();
                        return;
                    }
                }
                focusIndex = (next + rowButtons.Count) % rowButtons.Count;
                RefreshFocus();
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA) && rowActions.Count > 0)
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxA);
                if (focusIndex >= 0 && focusIndex < rowActions.Count && rowActions[focusIndex] != null)
                    rowActions[focusIndex]();
            }
        }

        void ChangeStoryPage(int delta)
        {
            int pageCount = Mathf.Max(1, (storyRows.Count + StoriesPerPage - 1) / StoriesPerPage);
            int next = storyPage + delta;
            if (next < 0 || next >= pageCount)
                return;
            storyPage = next;
            RebuildTab();
        }

        void RebuildTab()
        {
            for (int i = 0; i < rowButtons.Count; i++)
                panel.Components.Remove(rowButtons[i]);
            rowButtons.Clear();
            rowActions.Clear();
            focusIndex = 0;
            if (pageLabel != null)
                pageLabel.Text = string.Empty;

            float width = panel.Size.x;
            switch (tab)
            {
                case Tab.Stories:
                    tabLabel.Text = "Stories · Town · Status · Contracts";
                    bodyLabel.Text = "Gold [Ready] = decision. Blue = finish the objective first.";
                    BuildStoryRows(width);
                    break;
                case Tab.Town:
                    tabLabel.Text = "Town — Local Happenings";
                    BuildTown(width);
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

        void BuildTown(float width)
        {
            CityHappening h;
            bool quiet;
            string townName = "this town";
            if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null
                && GameManager.Instance.PlayerGPS.HasCurrentLocation)
                townName = GameManager.Instance.PlayerGPS.CurrentLocation.Name;

            if (CityHappeningsDirector.Instance == null
                || !CityHappeningsDirector.Instance.TryGetCurrentHappening(out h, out quiet)
                || quiet)
            {
                bodyLabel.Text = "A quiet town — nothing unusual is stirring here.";
                AddRow(10, 70, width - 20, "Ask locals later (Talk → X Local Leads)", () =>
                {
                    DaggerfallUI.AddHUDText("Talk to an NPC and press X for Local Leads.");
                });
                return;
            }

            bodyLabel.Text = h.Title + " — " + Truncate(h.Bulletin, 140);
            bool hasQuest = !string.IsNullOrEmpty(h.LinkedArcId);
            string btn = hasQuest ? "Investigate this happening" : "Look into it";
            AddRow(10, 78, width - 20, btn, () =>
            {
                if (CityHappeningsDirector.Instance != null)
                    CityHappeningsDirector.Instance.InvestigateCurrent();
                RebuildTab();
            }, new Color(1f, 0.84f, 0.28f));

            if (hasQuest)
            {
                AddRow(10, 98, width - 20, "Pin related story (if started)", () =>
                {
                    if (QuestPinStore.Instance != null)
                        QuestPinStore.Instance.PinModernArc(h.LinkedArcId);
                    DaggerfallUI.AddHUDText("Compass pin refreshed.");
                });
            }
        }

        void CollectStoryRows()
        {
            storyRows.Clear();
            if (ModernQuestStateStore.Instance == null)
                return;

            for (int i = 0; i < ModernQuestCatalog.Arcs.Length; i++)
            {
                ModernQuestArc arc = ModernQuestCatalog.Arcs[i];
                var state = ModernQuestStateStore.Instance.GetOrCreateArc(arc.Id);
                if (state.StageId == "locked")
                    continue;

                StoryRow row = new StoryRow
                {
                    ArcId = arc.Id,
                    Completed = state.Completed,
                };

                string badge = ModernQuestCatalog.TierBadge(arc.Tier) + " ";

                if (state.Completed)
                {
                    row.Label = badge + arc.Title + " (Closed)";
                }
                else
                {
                    ModernQuestStage stage;
                    if (ModernQuestCatalog.TryGetStage(arc, state.StageId, out stage))
                    {
                        row.StageTitle = stage.Title;
                        row.StageBody = stage.Body;
                        row.PinText = stage.PinText;
                        if (DynamicQuestDirector.StageHasGameplayObjective(stage))
                        {
                            row.Progress = DynamicQuestDirector.FormatStageObjectiveProgress(state, stage);
                            row.ObjectiveReady = DynamicQuestDirector.IsStageObjectiveMet(state, stage);
                            row.ObjectiveBlocked = !row.ObjectiveReady;
                        }
                    }

                    if (row.ObjectiveBlocked)
                        row.Label = Truncate(badge + arc.Title + "  " + row.Progress, 44);
                    else if (row.ObjectiveReady)
                        row.Label = Truncate(badge + arc.Title + "  [Ready]", 44);
                    else
                        row.Label = Truncate(badge + arc.Title + " — continue", 44);
                }

                storyRows.Add(row);
            }
        }

        static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= max)
                return s;
            return s.Substring(0, max - 1) + "…";
        }

        void BuildStoryRows(float width)
        {
            CollectStoryRows();
            if (storyRows.Count == 0)
            {
                bodyLabel.Text = "No active stories yet. Explore, talk, rest, and delve — hooks are missable.";
                return;
            }

            int pageCount = Mathf.Max(1, (storyRows.Count + StoriesPerPage - 1) / StoriesPerPage);
            if (storyPage >= pageCount)
                storyPage = pageCount - 1;
            if (storyPage < 0)
                storyPage = 0;

            if (pageLabel != null)
                pageLabel.Text = string.Format("Page {0}/{1}", storyPage + 1, pageCount);

            int start = storyPage * StoriesPerPage;
            float y = 48f;
            int shown = 0;
            for (int i = start; i < storyRows.Count && shown < StoriesPerPage; i++, shown++)
            {
                StoryRow row = storyRows[i];
                StoryRow captured = row;
                Color? labelColor = null;
                if (captured.ObjectiveReady && !captured.Completed)
                    labelColor = new Color(1f, 0.84f, 0.28f);
                else if (captured.ObjectiveBlocked)
                    labelColor = new Color(0.72f, 0.82f, 0.95f);

                AddRow(10, y, width - 20, captured.Label, () => OnStorySelected(captured), labelColor);
                y += 20f;
            }
        }

        void OnStorySelected(StoryRow row)
        {
            if (row.Completed)
            {
                DaggerfallUI.AddHUDText("This chronicle page is finished.");
                return;
            }

            if (row.ObjectiveBlocked)
            {
                string beat = !string.IsNullOrEmpty(row.StageTitle) ? row.StageTitle : "Current beat";
                string reminder = !string.IsNullOrEmpty(row.PinText) ? row.PinText : row.StageBody;
                string msg = beat + ": " + Truncate(reminder, 90);
                DaggerfallUI.AddHUDText(msg);
                if (!string.IsNullOrEmpty(row.Progress))
                    ModernQuestToast.Show(row.Progress + " — then return to the Chronicle.");
                if (QuestPinStore.Instance != null)
                    QuestPinStore.Instance.PinModernArc(row.ArcId);
                return;
            }

            CloseWindow();
            if (DynamicQuestDirector.Instance != null)
                DynamicQuestDirector.Instance.OpenCurrentBeat(row.ArcId);
        }

        void BuildStatus(float width)
        {
            var sb = new System.Text.StringBuilder();
            string region = "Unknown";
            int legalRep = 0;
            if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
            {
                region = GameManager.Instance.PlayerGPS.CurrentLocalizedRegionName;
                try
                {
                    int idx = GameManager.Instance.PlayerGPS.CurrentRegionIndex;
                    var pe = GameManager.Instance.PlayerEntity;
                    if (pe != null && pe.RegionData != null && idx >= 0 && idx < pe.RegionData.Length)
                        legalRep = pe.RegionData[idx].LegalRep;
                }
                catch { /* region data may be unavailable */ }
            }

            int epicDone = 0, sideDone = 0, shortDone = 0, active = 0;
            int happenings = 0, relics = 0;
            if (ModernQuestStateStore.Instance != null)
            {
                var data = ModernQuestStateStore.Instance.Data;
                for (int i = 0; i < ModernQuestCatalog.Arcs.Length; i++)
                {
                    var arc = ModernQuestCatalog.Arcs[i];
                    var st = ModernQuestStateStore.Instance.GetOrCreateArc(arc.Id);
                    if (st.Completed)
                    {
                        if (arc.Tier == ModernQuestTier.Epic) epicDone++;
                        else if (arc.Tier == ModernQuestTier.Medium) sideDone++;
                        else shortDone++;
                    }
                    else if (st.StageId != "locked" && st.StageId != "done")
                        active++;
                }

                if (data.TriggeredHooks != null)
                {
                    for (int i = 0; i < data.TriggeredHooks.Count; i++)
                    {
                        string hook = data.TriggeredHooks[i];
                        if (hook != null && hook.StartsWith("happening_invest_"))
                            happenings++;
                        if (hook != null && hook.StartsWith("relic_"))
                            relics++;
                    }
                }

                sb.AppendFormat("Region: {0}   Legal Rep: {1}\n", region, legalRep);
                sb.AppendFormat("Stories closed — Epic {0} · Side {1} · Short {2}   Active {3}\n",
                    epicDone, sideDone, shortDone, active);
                sb.AppendFormat("Happenings investigated: {0}   Relics found: {1}\n", happenings, relics);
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
            else
            {
                sb.AppendFormat("Region: {0}   Legal Rep: {1}\nNo chronicle data yet.", region, legalRep);
            }

            bodyLabel.Text = sb.ToString();

            AddRow(10, 108, width - 20, "Pin Active Story to Compass", () =>
            {
                if (QuestPinStore.Instance != null)
                    QuestPinStore.Instance.RefreshModernPin();
                DaggerfallUI.AddHUDText("Compass pin refreshed.");
            });
        }

        void AddRow(float x, float y, float w, string label, System.Action action, Color? labelColor = null)
        {
            Button b = DaggerfallUI.AddButton(new Vector2(x, y), new Vector2(w, 16), panel);
            b.Label.Text = label;
            b.Label.TextScale = 0.68f;
            b.Label.TextColor = labelColor.HasValue ? labelColor.Value : new Color(0.95f, 0.93f, 0.85f);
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
