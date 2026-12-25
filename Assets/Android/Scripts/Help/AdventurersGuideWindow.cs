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
@"• Ready your weapon with RB, then swing with RT.
• Pressing RT while sheathed draws and swings cleanly.
• Aim with the Right Stick. Interact with A.
• Watch the top-center enemy health bar in fights.
• Save often from Pause — Privateer's Hold is unforgiving.",

@"• LT casts your currently equipped spell.
• D-Pad Left / Right cycles spells (see bottom-left HUD).
• D-Pad Down opens Rest / Wait to heal and restore magicka.
• Out of magicka shows a clear HUD warning — never silent.
• Hold Select/Back for the Quick-Slot Radial Wheel.",

@"Left Stick  Move          Right Stick  Look
Y Jump                     B Crouch (Cancel in menus)
X Inventory                A Interact
LB Sprint / Run            RB Draw / Sheathe
RT Attack / Swing          LT Cast Spell
L3 Sneak (toggle)          R3 Center View / Focus on Me
D-Pad L/R Cycle Spells     D-Pad Up Smart Map
D-Pad Down Rest / Wait     Start Pause
Hold Select  Radial Wheel  Tap Select  Journal",

@"• D-Pad Up opens Smart Map (local / world / dungeon).
• World Map: stick or D-Pad select · LT/RT zoom · A travel.
• LB/RB switch sidebar ↔ map focus (Fast Travel / Quests).
• Local Map: Right Stick pans gently · LT/RT zoom.
• R3 or Focus on Me recenters on your position.
• Dungeon Map: L-Stick pan · R-Stick orbit · R3 Focus on Me.",

@"• Pause (Start) → Adventurer's Guide, Graphics, Showcase.
• Chronicle & Contracts tracks quests and contract boards.
• Bestiary sits beside Chronicle — open anytime to study foes.
• Enemies unlock when you hit/kill them or take real damage nearby.
• Resisted spells through walls do not unlock distant foes.",

@"• Hold Select/Back → Radial → Floor Mark inside dungeons.
• Markers glow at your feet (max 40); oldest recycle first.
• They clear automatically when you leave the dungeon.
• Bosses show a top-center Boss Health Banner.
• Adventurer's Notes glow in corridors — press A to read.",
        };

        Panel panel;
        TextLabel titleLabel;
        TextLabel pageLabel;
        TextLabel bodyLabel;
        TextLabel hintLabel;
        Button prevButton;
        Button nextButton;
        Button closeButton;
        int pageIndex;
        float scrollY;

        public AdventurersGuideWindow(IUserInterfaceManager uiManager)
            : base(uiManager)
        {
            AllowCancel = true;
        }

        protected override void Setup()
        {
            ParentPanel.BackgroundColor = ScreenDimColor;

            panel = new Panel();
            panel.HorizontalAlignment = HorizontalAlignment.Center;
            panel.VerticalAlignment = VerticalAlignment.Middle;
            panel.Size = new Vector2(290, 168);
            panel.BackgroundColor = new Color(0.05f, 0.06f, 0.1f, 0.94f);
            panel.Outline.Enabled = true;
            NativePanel.Components.Add(panel);

            titleLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(10, 6), "Adventurer's Guide", panel);
            titleLabel.TextColor = new Color(0.95f, 0.9f, 0.7f);
            titleLabel.ShadowColor = Color.clear;
            titleLabel.TextScale = 1.0f;

            pageLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(10, 20), string.Empty, panel);
            pageLabel.TextColor = new Color(0.7f, 0.85f, 1f);
            pageLabel.ShadowColor = Color.clear;
            pageLabel.TextScale = 0.9f;

            bodyLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(12, 36), string.Empty, panel);
            bodyLabel.TextColor = new Color(0.92f, 0.92f, 0.9f);
            bodyLabel.ShadowColor = Color.clear;
            bodyLabel.TextScale = 0.92f;
            bodyLabel.WrapText = true;
            bodyLabel.WrapWords = true;
            bodyLabel.MaxWidth = 266;

            hintLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(10, 154), "[D-Pad L/R] Page  [Stick] Scroll  [B] Close", panel);
            hintLabel.TextColor = new Color(0.65f, 0.7f, 0.75f);
            hintLabel.ShadowColor = Color.clear;
            hintLabel.TextScale = 0.8f;

            prevButton = DaggerfallUI.AddButton(new Vector2(10, 136), new Vector2(56, 14), panel);
            prevButton.Label.Text = "< Prev";
            prevButton.Label.TextScale = 0.85f;
            prevButton.OnMouseClick += (s, p) => ChangePage(-1);

            nextButton = DaggerfallUI.AddButton(new Vector2(224, 136), new Vector2(56, 14), panel);
            nextButton.Label.Text = "Next >";
            nextButton.Label.TextScale = 0.85f;
            nextButton.OnMouseClick += (s, p) => ChangePage(1);

            closeButton = DaggerfallUI.AddButton(new Vector2(112, 136), new Vector2(66, 14), panel);
            closeButton.Label.Text = "Close";
            closeButton.Label.TextScale = 0.85f;
            closeButton.OnMouseClick += (s, p) => CloseWindow();

            pageIndex = 0;
            scrollY = 0f;
            RefreshPage();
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
            bodyLabel.Text = PageBodies[pageIndex];
            bodyLabel.Position = new Vector2(12, 36 - scrollY);
        }

        public override void Update()
        {
            base.Update();

            if (GamepadMapInput.IsActive)
            {
                if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadLeft)
                    || AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxLB))
                    ChangePage(-1);
                if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadRight)
                    || AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB))
                    ChangePage(1);

                Vector2 stick = AndroidXboxGamepadAdapter.LeftStick;
                if (Mathf.Abs(stick.y) > 0.2f)
                {
                    float maxScroll = 40f;
                    scrollY = Mathf.Clamp(scrollY - stick.y * 50f * Time.unscaledDeltaTime, 0f, maxScroll);
                    bodyLabel.Position = new Vector2(12, 36 - scrollY);
                }
            }
        }
    }
}
