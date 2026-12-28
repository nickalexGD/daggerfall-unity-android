// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Modern RPG dialogue card — gold speaker header, wrapped body, dynamic choice layout,
    /// full Xbox gamepad nav. Supports multi-turn intermediate nodes via stage NextStage chains.
    /// </summary>
    public class ModernBranchingChoiceWindow : DaggerfallPopupWindow
    {
        readonly string arcId;
        ModernQuestStage stage;

        Panel panel;
        Panel divider;
        TextLabel speakerLabel;
        TextLabel bodyLabel;
        TextLabel hintLabel;
        Button closeBtn;
        readonly List<Button> choiceButtons = new List<Button>();
        int focusIndex;
        float nextStick;
        float panelWidth;
        float panelHeight;

        static readonly Color Gold = new Color(0.98f, 0.9f, 0.55f);
        static readonly Color GoldOutline = new Color(1f, 0.82f, 0.28f, 0.95f);
        static readonly Color DimOutline = new Color(0.45f, 0.5f, 0.55f, 0.7f);
        static readonly Color FocusFill = new Color(0.16f, 0.14f, 0.08f, 0.95f);
        static readonly Color IdleFill = new Color(0.1f, 0.12f, 0.18f, 0.92f);

        public ModernBranchingChoiceWindow(IUserInterfaceManager uiManager, string arcId, ModernQuestStage stage)
            : base(uiManager)
        {
            this.arcId = arcId;
            this.stage = stage;
            AllowCancel = true;
        }

        /// <summary>Replace stage content in-place for multi-turn intermediate dialogue nodes.</summary>
        public void LoadStage(ModernQuestStage next)
        {
            stage = next;
            RebuildContent();
        }

        protected override void Setup()
        {
            ParentPanel.BackgroundColor = ScreenDimColor;
            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            panelWidth = unfolded ? 312f : 300f;
            panelHeight = unfolded ? 178f : 168f;

            panel = new Panel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Middle,
                Size = new Vector2(panelWidth, panelHeight),
                BackgroundColor = new Color(0.04f, 0.05f, 0.09f, 0.96f)
            };
            panel.Outline.Enabled = true;
            panel.Outline.Color = new Color(0.9f, 0.75f, 0.3f, 0.85f);
            NativePanel.Components.Add(panel);

            speakerLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, 4), string.Empty, panel);
            speakerLabel.TextColor = Gold;
            speakerLabel.ShadowColor = Color.clear;
            speakerLabel.TextScale = 0.85f;
            speakerLabel.MaxWidth = (int)(panelWidth - 62);

            closeBtn = ModernMenuStyle.MakeButton(
                panel,
                new Rect(panelWidth - 50, 3, 46, 12),
                "X Close",
                new Color(0.22f, 0.1f, 0.1f, 0.95f));
            closeBtn.Label.TextScale = 0.52f;
            closeBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                CloseWindow();
            };

            divider = new Panel
            {
                Position = new Vector2(8, 16),
                Size = new Vector2(panelWidth - 16, 1),
                BackgroundColor = new Color(0.85f, 0.7f, 0.3f, 0.55f)
            };
            panel.Components.Add(divider);

            bodyLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, 20), string.Empty, panel);
            bodyLabel.TextColor = new Color(0.88f, 0.9f, 0.92f);
            bodyLabel.ShadowColor = Color.clear;
            bodyLabel.TextScale = 0.7f;
            bodyLabel.WrapText = true;
            bodyLabel.WrapWords = true;
            bodyLabel.MaxWidth = (int)(panelWidth - 16);

            hintLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, panelHeight - 12),
                string.Empty, panel);
            hintLabel.TextColor = new Color(0.65f, 0.7f, 0.75f);
            hintLabel.ShadowColor = Color.clear;
            hintLabel.TextScale = 0.62f;
            hintLabel.Size = new Vector2(panelWidth - 16, 10);
            RefreshFooter();

            RebuildContent();
        }

        void RebuildContent()
        {
            for (int i = 0; i < choiceButtons.Count; i++)
                panel.Components.Remove(choiceButtons[i]);
            choiceButtons.Clear();
            focusIndex = 0;

            string header = stage.Title;
            speakerLabel.Text = Truncate(header, 42);
            speakerLabel.MaxWidth = (int)(panelWidth - 62);
            if (closeBtn != null)
                closeBtn.Position = new Vector2(panelWidth - 50, 3);
            bodyLabel.Text = stage.Body ?? string.Empty;

            // Estimate wrapped body height so choices never overlap text
            float bodyStartY = 20f;
            float approxCharsPerLine = (panelWidth - 16f) / (6.2f * bodyLabel.TextScale);
            int lines = 1;
            if (!string.IsNullOrEmpty(stage.Body) && approxCharsPerLine > 1f)
            {
                string[] words = stage.Body.Split(' ');
                float run = 0;
                lines = 1;
                for (int w = 0; w < words.Length; w++)
                {
                    run += words[w].Length + 1;
                    if (run > approxCharsPerLine)
                    {
                        lines++;
                        run = words[w].Length + 1;
                    }
                }
            }
            float lineH = 10f * bodyLabel.TextScale;
            float bodyHeight = Mathf.Clamp(lines * lineH + 4f, 28f, panelHeight - 70f);
            float choicesStartY = bodyStartY + bodyHeight + 4f;

            // Grow panel slightly on unfolded if many choices
            int choiceCount = stage.Choices != null ? stage.Choices.Length : 0;
            float needed = choicesStartY + choiceCount * 20f + 16f;
            if (needed > panelHeight)
            {
                panelHeight = Mathf.Min(needed, 190f);
                panel.Size = new Vector2(panelWidth, panelHeight);
                hintLabel.Position = new Vector2(8, panelHeight - 12);
                hintLabel.Size = new Vector2(panelWidth - 16, 10);
            }
            RefreshFooter();

            float y = choicesStartY;
            if (stage.Choices != null)
            {
                for (int i = 0; i < stage.Choices.Length; i++)
                {
                    ModernQuestChoice c = stage.Choices[i];
                    string label = c.Label ?? string.Empty;
                    Button b = DaggerfallUI.AddButton(new Vector2(10, y), new Vector2(panelWidth - 20, 18), panel);
                    b.Label.Text = Truncate(label, 52);
                    b.Label.TextScale = 0.68f;
                    b.Label.TextColor = new Color(0.95f, 0.93f, 0.85f);
                    b.Label.ShadowColor = Color.clear;
                    b.BackgroundColor = IdleFill;
                    b.Outline.Enabled = true;
                    b.Outline.Color = DimOutline;
                    int captured = i;
                    b.OnMouseClick += (s, p) => ConfirmChoice(captured);
                    choiceButtons.Add(b);
                    y += 20f;
                }
            }

            RefreshFocus();
        }

        public override void Update()
        {
            base.Update();
            RefreshFooter();
            if (choiceButtons.Count == 0)
                return;

            int dy = 0;
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp)) dy = -1;
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown)) dy = 1;
            else
            {
                Vector2 stick = AndroidXboxGamepadAdapter.LeftStick;
                if (Time.unscaledTime >= nextStick)
                {
                    if (stick.y >= 0.55f) { dy = -1; nextStick = Time.unscaledTime + 0.22f; }
                    else if (stick.y <= -0.55f) { dy = 1; nextStick = Time.unscaledTime + 0.22f; }
                }
            }

            if (dy != 0)
            {
                focusIndex = (focusIndex + dy + choiceButtons.Count) % choiceButtons.Count;
                RefreshFocus();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA)
                || Input.GetKeyDown(KeyCode.Return))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxA);
                ConfirmChoice(focusIndex);
            }
        }

        void RefreshFooter()
        {
            if (hintLabel == null)
                return;
            hintLabel.Text = ModernMenuStyle.GamepadPrompt(
                "D-Pad/Stick Navigate   A Confirm   B Back",
                "Tap choice  -  Close");
        }

        void RefreshFocus()
        {
            for (int i = 0; i < choiceButtons.Count; i++)
            {
                bool on = i == focusIndex;
                choiceButtons[i].Outline.Color = on ? GoldOutline : DimOutline;
                choiceButtons[i].BackgroundColor = on ? FocusFill : IdleFill;
            }
        }

        void ConfirmChoice(int index)
        {
            if (index < 0 || stage.Choices == null || index >= stage.Choices.Length)
                return;
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);

            ModernQuestChoice choice = stage.Choices[index];

            // Multi-turn: if next stage exists and is not an ending, stay in window and load it
            if (string.IsNullOrEmpty(choice.EndingId)
                && !string.IsNullOrEmpty(choice.NextStage)
                && choice.NextStage != "done"
                && DynamicQuestDirector.Instance != null
                && ModernQuestStateStore.Instance != null)
            {
                ModernQuestArc def;
                ModernQuestStage next;
                if (ModernQuestCatalog.TryGetArc(arcId, out def)
                    && ModernQuestCatalog.TryGetStage(def, choice.NextStage, out next))
                {
                    // Apply progression without closing when the next beat is still dialogue-gated
                    // (no unmet exterior/dungeon objectives) — otherwise close and pin.
                    DynamicQuestDirector.Instance.ApplyChoice(arcId, choice);

                    var state = ModernQuestStateStore.Instance.GetOrCreateArc(arcId);
                    // Stay in the choice window only for immediate moral / dialogue beats.
                    // Physical exploration stages close so the player acts in the world.
                    bool needsWorld = DynamicQuestDirector.StageRequiresWorldAction(next, def)
                        && !DynamicQuestDirector.IsStageObjectiveMet(state, next, def);
                    bool physicalBranch = DynamicQuestDirector.StageUsesPhysicalActionBranching(next, def);
                    bool stayForDialogue = !needsWorld && !physicalBranch && !state.Completed
                        && (DynamicQuestDirector.StageIsMoralDilemma(next, def)
                            || DynamicQuestDirector.StageHasAnyEndingChoice(next)
                            || !DynamicQuestDirector.StageRequiresWorldAction(next, def));
                    if (stayForDialogue)
                    {
                        LoadStage(next);
                        return;
                    }
                }
                else if (DynamicQuestDirector.Instance != null)
                {
                    DynamicQuestDirector.Instance.ApplyChoice(arcId, choice);
                }
            }
            else if (DynamicQuestDirector.Instance != null)
            {
                DynamicQuestDirector.Instance.ApplyChoice(arcId, choice);
            }

            CloseWindow();
        }

        static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= max)
                return s;
            return s.Substring(0, max - 1) + "...";
        }
    }
}
