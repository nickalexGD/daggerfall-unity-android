// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Gamepad-friendly Getting Started guide with short, spacious bullet pages.
    /// </summary>
    public class AdventurersGuideWindow : DaggerfallPopupWindow
    {
        const int BottomButtonCount = 3;
        const int ControllerPageIndex = 2;

        static readonly string[] PageTitles =
        {
            "Combat & Survival",
            "Spells & Rest",
            "Xbox Controller Layout",
            "Maps & Travel",
            "Pause Menu & Bestiary",
            "Dungeon Wayfinding",
        };

        static readonly string[] PageBodies =
        {
@"- Ready your weapon with RB, then swing with RT.
- Pressing RT while sheathed draws and swings cleanly.
- Aim with the Right Stick. Interact with A.
- Watch the top-center enemy health bar in fights.
- Save often from Pause. Privateer's Hold is unforgiving.",

@"- LT casts your currently equipped spell.
- D-Pad Left / Right cycles spells (see bottom-left HUD).
- Tap D-Pad Down to drink your Restoration Flask, even in combat.
- Hold then release D-Pad Down for Rest / Wait.
- Healing potions cannot be drunk in combat. Town inns refill the flask.
- Out of magicka shows a clear HUD warning, never silent.
- Hold Select/Back for the Quick-Slot Radial Wheel.",

string.Empty,

@"- D-Pad Up opens Smart Map (local / world / dungeon).
- World Map: stick or D-Pad select, LT/RT zoom, A travel.
- LB/RB switch sidebar and map focus (Fast Travel / Quests).
- Local Map: Right Stick pans gently, LT/RT zoom.
- R3 Focus on Me recenters on your position.
- Dungeon Map: L-Stick pan, R-Stick orbit, R3 Focus on Me.",

@"- Pause (Start) opens Adventurer's Guide, Graphics, Showcase.
- Chronicle & Contracts tracks quests and contract boards.
- Bestiary sits beside Chronicle. Open anytime to study foes.
- Enemies unlock when you hit/kill them or take real damage nearby.
- Resisted spells through walls do not unlock distant foes.",

@"- Hold Select/Back, then Radial, then Floor Mark inside dungeons.
- Markers glow at your feet (max 40); oldest recycle first.
- They clear automatically when you leave the dungeon.
- Bosses show a top-center Boss Health Banner.
- Adventurer's Notes glow in corridors. Press A to read.",
        };

        static readonly string[] ControllerLeft =
        {
            "Left Stick    Move",
            "Y             Jump",
            "L3            Sprint",
            "X             Inventory",
            "RT            Attack",
            "LT            Cast",
            "LB            Soft-lock",
            "D-Pad L/R     Cycle Spells",
            "D-Pad Down    Flask / Hold: Rest",
            "Hold Select   Radial",
        };

        static readonly string[] ControllerRight =
        {
            "Right Stick   Look",
            "R3            Sneak",
            "A             Interact",
            "B             Crouch / Cancel",
            "RB            Draw / Sheathe",
            "D-Pad Up      Smart Map",
            "Start         Pause",
            "Tap Select    Journal",
            "Maps: R3      Focus on Me",
            "",
        };

        Panel panel;
        Panel headerPanel;
        TextLabel titleLabel;
        TextLabel pageLabel;
        TextLabel bodyLabel;
        TextLabel hintLabel;
        readonly TextLabel[] leftBindLabels = new TextLabel[10];
        readonly TextLabel[] rightBindLabels = new TextLabel[10];
        Button prevButton;
        Button nextButton;
        Button closeButton;
        int pageIndex;
        int bottomFocus;
        float scrollY;

        public AdventurersGuideWindow(IUserInterfaceManager uiManager)
            : base(uiManager)
        {
            AllowCancel = false;
        }

        protected override void Setup()
        {
            ParentPanel.BackgroundColor = ScreenDimColor;

            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            float width = unfolded ? 312f : 304f;
            float height = unfolded ? 184f : 176f;

            panel = new Panel();
            panel.HorizontalAlignment = HorizontalAlignment.Center;
            panel.VerticalAlignment = VerticalAlignment.Middle;
            panel.Size = new Vector2(width, height);
            panel.BackgroundColor = new Color(0.05f, 0.06f, 0.1f, 0.94f);
            panel.Outline.Enabled = true;
            panel.Outline.Color = new Color(0.79f, 0.64f, 0.36f, 1f);
            NativePanel.Components.Add(panel);

            headerPanel = new Panel
            {
                Position = new Vector2(4, 3),
                Size = new Vector2(width - 8, 16),
                BackgroundColor = new Color(0.08f, 0.09f, 0.13f, 0.98f),
            };
            headerPanel.Outline.Enabled = true;
            headerPanel.Outline.Color = new Color(0.79f, 0.64f, 0.36f, 0.55f);
            panel.Components.Add(headerPanel);

            titleLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(6, 3), "Adventurer's Guide", headerPanel);
            titleLabel.TextColor = new Color(0.95f, 0.9f, 0.7f);
            titleLabel.ShadowColor = Color.clear;
            titleLabel.TextScale = 1.0f;
            titleLabel.Size = new Vector2(width - 24, 12);

            pageLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(10, 22), string.Empty, panel);
            pageLabel.TextColor = new Color(0.7f, 0.85f, 1f);
            pageLabel.ShadowColor = Color.clear;
            pageLabel.TextScale = 0.9f;
            pageLabel.Size = new Vector2(width - 20, 12);

            bodyLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(12, 36), string.Empty, panel);
            bodyLabel.TextColor = new Color(0.92f, 0.92f, 0.9f);
            bodyLabel.ShadowColor = Color.clear;
            bodyLabel.TextScale = 0.92f;
            bodyLabel.WrapText = true;
            bodyLabel.WrapWords = true;
            bodyLabel.MaxWidth = (int)(width - 24);
            bodyLabel.Size = new Vector2(width - 24, 96);

            float colW = (width - 28f) * 0.5f;
            for (int i = 0; i < leftBindLabels.Length; i++)
            {
                float y = 36f + i * 9.2f;
                leftBindLabels[i] = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(12, y), string.Empty, panel);
                leftBindLabels[i].TextColor = new Color(0.92f, 0.92f, 0.9f);
                leftBindLabels[i].ShadowColor = Color.clear;
                leftBindLabels[i].TextScale = 0.78f;
                leftBindLabels[i].Size = new Vector2(colW, 9);
                leftBindLabels[i].Enabled = false;

                rightBindLabels[i] = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(16 + colW, y), string.Empty, panel);
                rightBindLabels[i].TextColor = new Color(0.92f, 0.92f, 0.9f);
                rightBindLabels[i].ShadowColor = Color.clear;
                rightBindLabels[i].TextScale = 0.78f;
                rightBindLabels[i].Size = new Vector2(colW, 9);
                rightBindLabels[i].Enabled = false;
            }

            hintLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(10, height - 12), string.Empty, panel);
            hintLabel.TextColor = new Color(0.65f, 0.7f, 0.75f);
            hintLabel.ShadowColor = Color.clear;
            hintLabel.TextScale = 0.72f;
            hintLabel.Size = new Vector2(width - 20, 10);

            prevButton = DaggerfallUI.AddButton(new Vector2(10, height - 30), new Vector2(56, 14), panel);
            prevButton.Label.Text = "< Prev";
            prevButton.Label.TextScale = 0.85f;
            prevButton.OnMouseClick += (s, p) => ChangePage(-1);

            closeButton = DaggerfallUI.AddButton(new Vector2((width - 66f) * 0.5f, height - 30), new Vector2(66, 14), panel);
            closeButton.Label.Text = "Close";
            closeButton.Label.TextScale = 0.85f;
            closeButton.OnMouseClick += (s, p) => CloseWindow();

            nextButton = DaggerfallUI.AddButton(new Vector2(width - 66, height - 30), new Vector2(56, 14), panel);
            nextButton.Label.Text = "Next >";
            nextButton.Label.TextScale = 0.85f;
            nextButton.OnMouseClick += (s, p) => ChangePage(1);

            pageIndex = 0;
            bottomFocus = 2;
            scrollY = 0f;
            RefreshPage();
            RefreshBottomFocus();
            RefreshHint();
        }

        void ChangePage(int delta)
        {
            pageIndex = (pageIndex + delta + PageTitles.Length) % PageTitles.Length;
            scrollY = 0f;
            RefreshPage();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        void RefreshPage()
        {
            pageLabel.Text = string.Format("{0}  ({1}/{2})", PageTitles[pageIndex], pageIndex + 1, PageTitles.Length);
            bool controllerPage = pageIndex == ControllerPageIndex;
            bodyLabel.Enabled = !controllerPage;
            bodyLabel.Text = controllerPage ? string.Empty : PageBodies[pageIndex];
            bodyLabel.Position = new Vector2(12, 36 - scrollY);

            for (int i = 0; i < leftBindLabels.Length; i++)
            {
                bool show = controllerPage;
                leftBindLabels[i].Enabled = show;
                rightBindLabels[i].Enabled = show;
                if (show)
                {
                    leftBindLabels[i].Text = ControllerLeft[i];
                    rightBindLabels[i].Text = ControllerRight[i];
                }
            }
        }

        void RefreshHint()
        {
            if (hintLabel == null)
                return;
            hintLabel.Text = ModernMenuStyle.GamepadPrompt(
                "LB/RB Page   D-Pad L/R Buttons   Stick Scroll   B Close",
                "Tap Prev / Close / Next");
        }

        void RefreshBottomFocus()
        {
            SetBottomButtonVisual(prevButton, bottomFocus == 0);
            SetBottomButtonVisual(closeButton, bottomFocus == 1);
            SetBottomButtonVisual(nextButton, bottomFocus == 2);
        }

        static void SetBottomButtonVisual(Button button, bool focused)
        {
            if (button == null)
                return;
            button.Outline.Enabled = true;
            button.Outline.Color = focused
                ? new Color(1f, 0.82f, 0.28f, 0.95f)
                : new Color(0.45f, 0.5f, 0.55f, 0.7f);
            button.BackgroundColor = focused
                ? new Color(0.32f, 0.26f, 0.12f, 0.95f)
                : new Color(0.12f, 0.14f, 0.18f, 0.95f);
        }

        void MoveBottomFocus(int delta)
        {
            bottomFocus = (bottomFocus + delta + BottomButtonCount) % BottomButtonCount;
            RefreshBottomFocus();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        void ActivateBottomFocus()
        {
            if (bottomFocus == 0)
                ChangePage(-1);
            else if (bottomFocus == 2)
                ChangePage(1);
            else
                CloseWindow();
        }

        void ConsumeGuideNav()
        {
            AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxDpadLeft);
            AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxDpadRight);
            AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp);
            AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown);
            AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxLB);
            AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxRB);
        }

        public override void Update()
        {
            base.Update();
            RefreshHint();

            bool touch = AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity;
            bool backDown = AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                || (InputManager.Instance != null && InputManager.Instance.GetBackButtonDown());
            bool backUp = InputManager.Instance != null && InputManager.Instance.GetBackButtonUp();
            if (backDown || backUp)
            {
                ModernMenuStyle.ConsumeBAndBack();
                CloseWindow();
                return;
            }

            if (touch)
                return;

            if (!GamepadMapInput.IsActive && !AndroidXboxGamepadAdapter.IsGamepadConnected
                && !AndroidXboxGamepadAdapter.HasRecentGamepadActivity)
                return;

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxLB))
            {
                ConsumeGuideNav();
                ChangePage(-1);
                return;
            }
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB))
            {
                ConsumeGuideNav();
                ChangePage(1);
                return;
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadLeft))
            {
                ConsumeGuideNav();
                MoveBottomFocus(-1);
                return;
            }
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadRight))
            {
                ConsumeGuideNav();
                MoveBottomFocus(1);
                return;
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
            {
                ModernMenuStyle.ConsumeA();
                ActivateBottomFocus();
                return;
            }

            Vector2 stick = AndroidXboxGamepadAdapter.LeftStick;
            int scrollDir = 0;
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp))
                scrollDir = -1;
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown))
                scrollDir = 1;
            if (scrollDir != 0)
            {
                ConsumeGuideNav();
                if (pageIndex != ControllerPageIndex)
                {
                    float maxScroll = 40f;
                    scrollY = Mathf.Clamp(scrollY + scrollDir * 8f, 0f, maxScroll);
                    bodyLabel.Position = new Vector2(12, 36 - scrollY);
                }
            }
            else if (Mathf.Abs(stick.y) > 0.2f && pageIndex != ControllerPageIndex)
            {
                float maxScroll = 40f;
                scrollY = Mathf.Clamp(scrollY - stick.y * 50f * Time.unscaledDeltaTime, 0f, maxScroll);
                bodyLabel.Position = new Vector2(12, 36 - scrollY);
            }
        }
    }
}
