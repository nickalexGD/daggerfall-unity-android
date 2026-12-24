// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Controller-first branching dialogue for Phase 3 story beats.
    /// D-Pad/stick moves gold focus; A confirms; B backs out. Short text + tone-tagged choices.
    /// </summary>
    public class ModernBranchingChoiceWindow : DaggerfallPopupWindow
    {
        readonly string arcId;
        readonly ModernQuestStage stage;

        Panel panel;
        readonly List<Button> choiceButtons = new List<Button>();
        int focusIndex;

        public ModernBranchingChoiceWindow(IUserInterfaceManager uiManager, string arcId, ModernQuestStage stage)
            : base(uiManager)
        {
            this.arcId = arcId;
            this.stage = stage;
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

            TextLabel title = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, 4), stage.Title, panel);
            title.TextColor = new Color(0.98f, 0.9f, 0.55f);
            title.ShadowColor = Color.clear;

            TextLabel body = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, 18), stage.Body, panel);
            body.TextColor = new Color(0.88f, 0.9f, 0.92f);
            body.ShadowColor = Color.clear;
            body.TextScale = 0.7f;
            body.WrapText = true;
            body.WrapWords = true;
            body.MaxWidth = (int)(width - 16);

            float y = 78f;
            if (stage.Choices != null)
            {
                for (int i = 0; i < stage.Choices.Length; i++)
                {
                    ModernQuestChoice c = stage.Choices[i];
                    string label = string.Format("[{0}]  {1}", c.Tone, c.Label);
                    Button b = DaggerfallUI.AddButton(new Vector2(10, y), new Vector2(width - 20, 18), panel);
                    b.Label.Text = label;
                    b.Label.TextScale = 0.7f;
                    b.Label.TextColor = new Color(0.95f, 0.93f, 0.85f);
                    b.Label.ShadowColor = Color.clear;
                    b.BackgroundColor = new Color(0.1f, 0.12f, 0.18f, 0.92f);
                    b.Outline.Enabled = true;
                    b.Outline.Color = new Color(0.45f, 0.5f, 0.55f, 0.7f);
                    int captured = i;
                    b.OnMouseClick += (s, p) => ConfirmChoice(captured);
                    choiceButtons.Add(b);
                    y += 22f;
                }
            }

            TextLabel hint = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, height - 12),
                "A Confirm   B Back   D-Pad Navigate", panel);
            hint.TextColor = new Color(0.65f, 0.7f, 0.75f);
            hint.ShadowColor = Color.clear;
            hint.TextScale = 0.65f;

            focusIndex = 0;
            RefreshFocus();
        }

        float nextStick;

        public override void Update()
        {
            base.Update();
            // UniversalMenuGamepadNav also drives focus; this keeps a reliable local highlight.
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
                ConfirmChoice(focusIndex);
            }
        }

        void RefreshFocus()
        {
            for (int i = 0; i < choiceButtons.Count; i++)
            {
                bool on = i == focusIndex;
                choiceButtons[i].Outline.Color = on
                    ? new Color(1f, 0.82f, 0.28f, 0.95f)
                    : new Color(0.45f, 0.5f, 0.55f, 0.7f);
                choiceButtons[i].BackgroundColor = on
                    ? new Color(0.16f, 0.14f, 0.08f, 0.95f)
                    : new Color(0.1f, 0.12f, 0.18f, 0.92f);
            }
        }

        void ConfirmChoice(int index)
        {
            if (index < 0 || stage.Choices == null || index >= stage.Choices.Length)
                return;
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            if (DynamicQuestDirector.Instance != null)
                DynamicQuestDirector.Instance.ChooseOption(arcId, stage.Choices[index]);
            CloseWindow();
        }
    }
}
