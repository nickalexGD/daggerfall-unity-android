// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Location-scoped contract board — browse, accept, track, and turn in posted work.
    /// </summary>
    public class ModernContractBoardWindow : DaggerfallPopupWindow
    {
        static readonly Color ControllerLegendBg = new Color(0.07f, 0.07f, 0.09f, 1f);
        static readonly Color ControllerLegendGold = new Color(0.98f, 0.82f, 0.35f, 1f);
        static readonly Color ControllerLegendText = new Color(0.95f, 0.92f, 0.78f, 1f);

        readonly string originTown;
        readonly string originRegion;
        readonly int originMapId;

        Panel panel;
        Panel listPanel;
        Panel detailPanel;
        TextLabel detailLabel;
        readonly List<Button> listButtons = new List<Button>();
        readonly List<Button> actionButtons = new List<Button>();
        readonly List<ModernContractState> contracts = new List<ModernContractState>();
        readonly List<string> detailLines = new List<string>(24);
        int focusIndex;
        int selected = -1;
        int detailScroll;

        Button acceptBtn;
        Button trackBtn;
        Button turnInBtn;

        Panel controllerLegendBar;
        Panel controllerLegendAccent;
        TextLabel controllerLegendLabel;
        bool controllerLegendAdded;

        const int ActionAccept = 0;
        const int ActionTrack = 1;
        const int ActionTurnIn = 2;

        public ModernContractBoardWindow(IUserInterfaceManager uiManager)
            : this(uiManager, null, null, 0)
        {
        }

        public ModernContractBoardWindow(IUserInterfaceManager uiManager, string town, string region, int mapId)
            : base(uiManager)
        {
            AllowCancel = true;
            originTown = town;
            originRegion = region;
            originMapId = mapId;
        }

        protected override void Setup()
        {
            ParentPanel.BackgroundColor = ScreenDimColor;

            ResolveScope(out string town, out string region, out int mapId);

            if (DynamicQuestDirector.Instance != null)
                DynamicQuestDirector.Instance.RefreshBoardContractsForTown(town, region, mapId);

            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            float width = unfolded ? 360f : 300f;
            float height = unfolded ? 210f : 188f;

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

            string header = string.IsNullOrEmpty(town) ? "Contract Board" : ("Contract Board - " + town);
            TextLabel title = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, 4), header, panel);
            title.TextColor = new Color(0.98f, 0.9f, 0.55f);
            title.ShadowColor = Color.clear;
            title.MaxWidth = (int)(width - 16);

            float listW = width * 0.42f;
            float detailW = width - listW - 18f;
            float bodyTop = 20f;
            float bodyH = height - 52f;

            listPanel = new Panel
            {
                Position = new Vector2(8f, bodyTop),
                Size = new Vector2(listW, bodyH),
                BackgroundColor = new Color(0.06f, 0.07f, 0.11f, 0.92f)
            };
            listPanel.Outline.Enabled = true;
            listPanel.Outline.Color = new Color(0.35f, 0.4f, 0.48f, 0.6f);
            panel.Components.Add(listPanel);

            detailPanel = new Panel
            {
                Position = new Vector2(10f + listW, bodyTop),
                Size = new Vector2(detailW, bodyH - 18f),
                BackgroundColor = new Color(0.05f, 0.06f, 0.1f, 0.94f)
            };
            detailPanel.Outline.Enabled = true;
            detailPanel.Outline.Color = new Color(0.35f, 0.4f, 0.48f, 0.55f);
            panel.Components.Add(detailPanel);

            detailLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(4, 2), string.Empty, detailPanel);
            detailLabel.TextColor = new Color(0.85f, 0.88f, 0.9f);
            detailLabel.ShadowColor = Color.clear;
            detailLabel.TextScale = 0.72f;
            detailLabel.WrapText = false;
            detailLabel.MaxWidth = (int)(detailW - 8);

            float actionY = bodyTop + bodyH - 16f;
            float actionW = (detailW - 6f) / 3f;
            acceptBtn = ModernMenuStyle.MakeButton(panel, new Rect(10f + listW, actionY, actionW, 13f),
                "Accept", new Color(0.1f, 0.16f, 0.12f, 0.95f));
            acceptBtn.Label.TextScale = 0.52f;
            acceptBtn.OnMouseClick += (s, p) => DoAccept();
            actionButtons.Add(acceptBtn);

            trackBtn = ModernMenuStyle.MakeButton(panel,
                new Rect(12f + listW + actionW, actionY, actionW, 13f),
                "Track", new Color(0.12f, 0.14f, 0.2f, 0.95f));
            trackBtn.Label.TextScale = 0.52f;
            trackBtn.OnMouseClick += (s, p) => DoTrack();
            actionButtons.Add(trackBtn);

            turnInBtn = ModernMenuStyle.MakeButton(panel,
                new Rect(14f + listW + actionW * 2f, actionY, actionW, 13f),
                "Turn In", new Color(0.18f, 0.14f, 0.08f, 0.95f));
            turnInBtn.Label.TextScale = 0.52f;
            turnInBtn.OnMouseClick += (s, p) => DoTurnIn();
            actionButtons.Add(turnInBtn);

            RebuildContractList(listW, bodyH);
            EnsureControllerLegend();
        }

        void ResolveScope(out string town, out string region, out int mapId)
        {
            town = originTown;
            region = originRegion;
            mapId = originMapId;
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null
                    && GameManager.Instance.PlayerGPS.HasCurrentLocation)
                {
                    if (string.IsNullOrEmpty(town))
                        town = GameManager.Instance.PlayerGPS.CurrentLocation.Name;
                    if (string.IsNullOrEmpty(region))
                        region = GameManager.Instance.PlayerGPS.CurrentLocation.RegionName;
                    if (mapId == 0)
                        mapId = GameManager.Instance.PlayerGPS.CurrentMapID;
                }
            }
            catch { /* GPS unavailable */ }
        }

        void RebuildContractList(float listW, float bodyH)
        {
            for (int i = 0; i < listButtons.Count; i++)
                listPanel.Components.Remove(listButtons[i]);
            listButtons.Clear();
            contracts.Clear();

            ResolveScope(out string town, out string region, out int mapId);
            if (ModernQuestStateStore.Instance != null)
                contracts.AddRange(ModernQuestStateStore.Instance.GetPostedContractsForTown(mapId));

            float y = 2f;
            float rowH = 16f;
            int maxRows = Mathf.Max(1, (int)((bodyH - 4f) / rowH));
            for (int i = 0; i < contracts.Count && i < maxRows; i++)
            {
                ModernContractState c = contracts[i];
                string suffix = c.Accepted ? "  [Accepted]" : string.Empty;
                string label = string.Format("{0}  ({1}g){2}", c.Title, c.GoldReward, suffix);
                int idx = i;
                Button b = DaggerfallUI.AddButton(new Vector2(2, y), new Vector2(listW - 6f, rowH - 1f), listPanel);
                b.Label.Text = label;
                b.Label.TextScale = 0.7f;
                b.Label.TextColor = new Color(0.95f, 0.93f, 0.85f);
                b.Label.ShadowColor = Color.clear;
                b.BackgroundColor = new Color(0.1f, 0.12f, 0.18f, 0.92f);
                b.Outline.Enabled = true;
                b.Outline.Color = new Color(0.45f, 0.5f, 0.55f, 0.7f);
                b.OnMouseClick += (s, p) =>
                {
                    SelectContract(idx);
                    focusIndex = idx;
                    RefreshFocus();
                };
                listButtons.Add(b);
                y += rowH;
            }

            if (contracts.Count == 0)
            {
                selected = -1;
                detailLines.Clear();
                detailLines.Add("No notices pinned for this town.");
                detailLines.Add("Check back after sundown.");
                detailScroll = 0;
                RenderDetailText();
                RefreshActionButtons();
            }
            else
            {
                SelectContract(0);
                focusIndex = 0;
            }
            RefreshFocus();
        }

        void SelectContract(int idx)
        {
            if (idx < 0 || idx >= contracts.Count)
                return;
            selected = idx;
            focusIndex = idx;
            ModernContractState c = contracts[idx];
            BuildDetailLines(c);
            detailScroll = 0;
            RenderDetailText();
            RefreshActionButtons();
        }

        void BuildDetailLines(ModernContractState c)
        {
            detailLines.Clear();
            if (c == null)
                return;

            int wrapCols = ResolveWrapColumns();
            detailLines.Add(SanitizeContractText(c.Title));
            detailLines.Add(string.Empty);
            if (!string.IsNullOrEmpty(c.Body))
                AppendWrapped(SanitizeContractText(c.Body), wrapCols);
            detailLines.Add(string.Empty);
            if (!string.IsNullOrEmpty(c.ObjectiveHint))
            {
                detailLines.Add("Objective:");
                AppendWrapped(SanitizeContractText(c.ObjectiveHint), wrapCols);
            }
            string from = string.IsNullOrEmpty(c.OriginTown) ? "Unknown" : c.OriginTown;
            string reg = string.IsNullOrEmpty(c.OriginRegion) ? "" : (", " + c.OriginRegion);
            detailLines.Add(string.Empty);
            detailLines.Add("From: " + from + reg);
            detailLines.Add("Due: " + FormatDue(c));
            detailLines.Add(string.Format("Reward: {0} gold", c.GoldReward));
            if (!string.IsNullOrEmpty(c.ArmorRewardId))
                detailLines.Add("Bonus: unique armor on turn-in");
            if (c.Accepted && DynamicQuestDirector.IsContractObjectiveMet(c)
                && !DynamicQuestDirector.IsPlayerAtContractOrigin(c))
            {
                detailLines.Add(string.Empty);
                detailLines.Add("Return to " + from + " to turn in");
            }
        }

        int ResolveWrapColumns()
        {
            // Approximate glyph width for DefaultFont at TextScale 0.72 inside the detail panel.
            float panelW = detailPanel != null ? detailPanel.Size.x : 140f;
            float usable = Mathf.Max(40f, panelW - 10f);
            int cols = Mathf.FloorToInt(usable / 4.4f);
            return Mathf.Clamp(cols, 18, 42);
        }

        /// <summary>Strip any leftover #alias# / {token} placeholders so they never reach the UI.</summary>
        static string SanitizeContractText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;
            var sb = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == '#')
                {
                    int end = text.IndexOf('#', i + 1);
                    if (end > i)
                    {
                        i = end;
                        continue;
                    }
                }
                if (ch == '{')
                {
                    int end = text.IndexOf('}', i + 1);
                    if (end > i)
                    {
                        i = end;
                        continue;
                    }
                }
                sb.Append(ch);
            }
            return sb.ToString().Trim();
        }

        void AppendWrapped(string text, int width)
        {
            if (string.IsNullOrEmpty(text))
                return;
            if (width < 8)
                width = 8;
            string[] words = text.Replace('\n', ' ').Split(' ');
            var line = new StringBuilder(width + 8);
            for (int i = 0; i < words.Length; i++)
            {
                string word = words[i];
                if (word.Length == 0)
                    continue;
                // Hard-break overlong tokens so they cannot clip the panel edge.
                while (word.Length > width)
                {
                    if (line.Length > 0)
                    {
                        detailLines.Add(line.ToString());
                        line.Length = 0;
                    }
                    detailLines.Add(word.Substring(0, width));
                    word = word.Substring(width);
                }
                if (line.Length == 0)
                {
                    line.Append(word);
                    continue;
                }
                if (line.Length + 1 + word.Length <= width)
                {
                    line.Append(' ');
                    line.Append(word);
                    continue;
                }
                detailLines.Add(line.ToString());
                line.Length = 0;
                line.Append(word);
            }
            if (line.Length > 0)
                detailLines.Add(line.ToString());
        }

        static string FormatDue(ModernContractState c)
        {
            if (c == null)
                return "7 days";
            double now = 0;
            try
            {
                if (DaggerfallUnity.Instance != null && DaggerfallUnity.Instance.WorldTime != null)
                    now = DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.ToSeconds();
            }
            catch { /* clock unavailable */ }

            if (c.DeadlineGameSeconds > 0 && now > 0)
            {
                double remain = c.DeadlineGameSeconds - now;
                double days = remain / 86400.0;
                if (days < 0)
                    days = 0;
                if (!c.Accepted)
                    return "7 days (if accepted)";
                return string.Format("{0:0.#} days left", days);
            }
            return "7 days";
        }

        void RenderDetailText()
        {
            if (detailLabel == null)
                return;
            int visible = Mathf.Max(4, (int)(detailPanel.Size.y / 9f));
            int start = Mathf.Clamp(detailScroll, 0, Mathf.Max(0, detailLines.Count - visible));
            var sb = new StringBuilder();
            for (int i = start; i < detailLines.Count && i < start + visible; i++)
            {
                if (i > start)
                    sb.Append('\n');
                sb.Append(detailLines[i]);
            }
            detailLabel.Text = sb.ToString();
        }

        void DoAccept()
        {
            if (selected < 0 || selected >= contracts.Count || ModernQuestStateStore.Instance == null)
                return;
            ModernContractState c = contracts[selected];
            if (c.Accepted)
            {
                ShowStatus("Already accepted.");
                return;
            }
            if (!ModernQuestStateStore.Instance.TryAcceptContract(c.ContractId))
                return;
            c.Accepted = true;
            if (listButtons.Count > selected && listButtons[selected] != null)
            {
                listButtons[selected].Label.Text = string.Format("{0}  ({1}g)  [Accepted]",
                    c.Title, c.GoldReward);
            }
            BuildDetailLines(c);
            RenderDetailText();
            RefreshActionButtons();
            ShowStatus("Accepted: " + c.Title);
        }

        void DoTrack()
        {
            if (selected < 0 || selected >= contracts.Count)
                return;
            ModernContractState c = contracts[selected];
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.PinModernObjective(c.Title, c.ObjectiveHint);
            ShowStatus("Tracking: " + c.Title);
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        void DoTurnIn()
        {
            if (selected < 0 || selected >= contracts.Count || DynamicQuestDirector.Instance == null)
                return;
            ModernContractState c = contracts[selected];
            if (!DynamicQuestDirector.CanTurnInContract(c))
            {
                if (DynamicQuestDirector.IsContractObjectiveMet(c)
                    && !DynamicQuestDirector.IsPlayerAtContractOrigin(c))
                {
                    string town = string.IsNullOrEmpty(c.OriginTown) ? "the origin town" : c.OriginTown;
                    ShowStatus("Return to " + town + " to turn in");
                }
                else
                    ShowStatus("Not ready to turn in.");
                return;
            }
            DynamicQuestDirector.Instance.TurnInContract(c, false);
            CloseWindow();
        }

        void ShowStatus(string msg)
        {
            if (ModernQuestToast.Instance != null)
                ModernQuestToast.Show(msg, 3f);
            else
                DaggerfallUI.AddHUDText(msg);
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        public override void Update()
        {
            base.Update();
            RefreshActionButtons();
            EnsureControllerLegend();
            ApplyControllerLegendLayout();
            HandleGamepad();
        }

        void HandleGamepad()
        {
            int totalFocus = listButtons.Count + actionButtons.Count;
            if (totalFocus == 0)
                return;

            int dy = 0;
            int dx = 0;
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp))
                dy = -1;
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown))
                dy = 1;
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadRight))
                dx = 1;
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadLeft))
                dx = -1;

            if (dy != 0)
            {
                focusIndex = (focusIndex + dy + totalFocus) % totalFocus;
                if (focusIndex < listButtons.Count)
                    SelectContract(focusIndex);
                else
                    RefreshFocus();
            }
            else if (dx != 0)
            {
                // From list → Accept; from actions → back to selected list row.
                if (dx > 0 && focusIndex < listButtons.Count && acceptBtn != null && acceptBtn.Enabled)
                    focusIndex = listButtons.Count + ActionAccept;
                else if (dx < 0 && focusIndex >= listButtons.Count && selected >= 0)
                    focusIndex = selected;
                else
                    focusIndex = (focusIndex + dx + totalFocus) % totalFocus;
                RefreshFocus();
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxA);
                // A accepts the highlighted contract from the list OR when Accept is focused.
                if (focusIndex < listButtons.Count)
                    DoAccept();
                else if (focusIndex == listButtons.Count + ActionAccept)
                    DoAccept();
                else if (focusIndex == listButtons.Count + ActionTrack)
                    DoTrack();
                else if (focusIndex == listButtons.Count + ActionTurnIn)
                    DoTurnIn();
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxX))
            {
                if (focusIndex == listButtons.Count + ActionTrack || focusIndex < listButtons.Count)
                    DoTrack();
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY))
            {
                if (focusIndex == listButtons.Count + ActionTurnIn || focusIndex < listButtons.Count)
                    DoTurnIn();
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                || InputManager.Instance.GetBackButtonDown())
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxB);
                CloseWindow();
            }
        }

        void RefreshFocus()
        {
            for (int i = 0; i < listButtons.Count; i++)
            {
                bool on = i == focusIndex;
                listButtons[i].Outline.Color = on
                    ? new Color(1f, 0.82f, 0.28f, 0.95f)
                    : new Color(0.45f, 0.5f, 0.55f, 0.7f);
            }
            for (int i = 0; i < actionButtons.Count; i++)
            {
                bool on = focusIndex == listButtons.Count + i;
                actionButtons[i].Outline.Enabled = true;
                actionButtons[i].Outline.Color = on
                    ? new Color(1f, 0.82f, 0.28f, 0.95f)
                    : new Color(0.45f, 0.5f, 0.55f, 0.55f);
            }
        }

        void RefreshActionButtons()
        {
            ModernContractState c = selected >= 0 && selected < contracts.Count ? contracts[selected] : null;
            bool has = c != null;
            if (acceptBtn != null)
                acceptBtn.Enabled = has && !c.Accepted;
            if (trackBtn != null)
                trackBtn.Enabled = has;
            if (turnInBtn != null)
            {
                bool canTurnIn = has && DynamicQuestDirector.CanTurnInContract(c);
                turnInBtn.Enabled = canTurnIn;
                if (has && DynamicQuestDirector.IsContractObjectiveMet(c)
                    && !DynamicQuestDirector.IsPlayerAtContractOrigin(c))
                    turnInBtn.Label.Text = "Return";
                else
                    turnInBtn.Label.Text = "Turn In";
            }
        }

        void EnsureControllerLegend()
        {
            bool show = AndroidXboxGamepadAdapter.IsGamepadMode && !AndroidXboxGamepadAdapter.HasRecentTouchActivity;
            if (!show)
            {
                if (controllerLegendBar != null)
                    controllerLegendBar.Enabled = false;
                return;
            }

            if (!controllerLegendAdded)
            {
                controllerLegendBar = new Panel
                {
                    BackgroundColor = ControllerLegendBg,
                    HorizontalAlignment = HorizontalAlignment.None,
                    VerticalAlignment = VerticalAlignment.None,
                    Enabled = false
                };
                controllerLegendAccent = new Panel
                {
                    BackgroundColor = ControllerLegendGold,
                    HorizontalAlignment = HorizontalAlignment.None,
                    VerticalAlignment = VerticalAlignment.None
                };
                controllerLegendBar.Components.Add(controllerLegendAccent);
                controllerLegendLabel = new TextLabel
                {
                    TextColor = ControllerLegendText,
                    ShadowColor = Color.clear,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Middle
                };
                controllerLegendBar.Components.Add(controllerLegendLabel);
                ParentPanel.Components.Add(controllerLegendBar);
                controllerLegendAdded = true;
            }
        }

        void ApplyControllerLegendLayout()
        {
            if (controllerLegendBar == null || controllerLegendLabel == null || ParentPanel == null)
                return;

            bool gamepad = AndroidXboxGamepadAdapter.IsGamepadMode && !AndroidXboxGamepadAdapter.HasRecentTouchActivity;
            if (!gamepad)
            {
                controllerLegendBar.Enabled = false;
                return;
            }

            float letterboxBelow = 0f;
            Rect parentR = ParentPanel.Rectangle;
            Rect nativeR = parentR;
            if (NativePanel != null)
            {
                _ = NativePanel.Rectangle;
                nativeR = NativePanel.Rectangle;
                letterboxBelow = Mathf.Max(0f, parentR.yMax - nativeR.yMax);
            }

            if (letterboxBelow < 18f)
            {
                controllerLegendBar.Enabled = false;
                return;
            }

            float parentW = ParentPanel.Size.x;
            if (parentW < 8f)
                parentW = parentR.width;

            float barY = nativeR.yMax - parentR.yMin;
            float barH = letterboxBelow;
            float accentH = Mathf.Clamp(barH * 0.08f, 1.5f, 2f);

            controllerLegendBar.Enabled = true;
            controllerLegendBar.Position = new Vector2(0f, barY);
            controllerLegendBar.Size = new Vector2(parentW, barH);
            if (controllerLegendAccent != null)
            {
                controllerLegendAccent.Position = Vector2.zero;
                controllerLegendAccent.Size = new Vector2(parentW, accentH);
            }

            ModernContractState c = selected >= 0 && selected < contracts.Count ? contracts[selected] : null;
            var parts = new List<string>(4);
            if (c != null && !c.Accepted)
                parts.Add("[A] Accept");
            if (c != null)
                parts.Add("[X] Track");
            if (c != null && DynamicQuestDirector.CanTurnInContract(c))
                parts.Add("[Y] Turn In");
            else if (c != null && c.Accepted && DynamicQuestDirector.IsContractObjectiveMet(c)
                && !DynamicQuestDirector.IsPlayerAtContractOrigin(c))
            {
                string town = string.IsNullOrEmpty(c.OriginTown) ? "origin town" : c.OriginTown;
                parts.Add("Return to " + town);
            }
            parts.Add("[B] Close");
            controllerLegendLabel.Text = string.Join(" | ", parts.ToArray());

            float textScale = Mathf.Clamp(barH / 22f, 0.62f, 1f);
            controllerLegendLabel.TextScale = textScale;
            controllerLegendLabel.Position = new Vector2(0f, accentH);
            controllerLegendLabel.Size = new Vector2(parentW, Mathf.Max(8f, barH - accentH));
        }
    }
}