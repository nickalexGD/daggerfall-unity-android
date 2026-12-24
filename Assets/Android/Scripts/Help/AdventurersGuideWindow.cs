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
    /// Gamepad-friendly Getting Started guide with D-pad page cycling and stick scroll.
    /// </summary>
    public class AdventurersGuideWindow : DaggerfallPopupWindow
    {
        static readonly string[] PageTitles =
        {
            "Escaping Privateer's Hold",
            "Your First Steps in the World",
            "Xbox Controller Quick Reference",
            "Dungeon Immersion & Wayfinding",
        };

        static readonly string[] PageBodies =
        {
@"COMBAT & SURVIVAL
• Ready your weapon (RB) and swing with RT. Aim with the right stick.
• Rest often (D-Pad Down / Rest menu) to heal and restore magicka & fatigue.
• Loot fallen enemies and containers with A (Contextual Interact).
• Save frequently from the Pause menu — Privateer's Hold is unforgiving.
• Explore carefully; the exit leads to the Iliac Bay overworld.

TIPS
• Use Instant Cast (LT) once you have a spell ready.
• If a fight goes poorly, run (LB), rest, then try again.
• Keep an eye on the top HUD target health bar while fighting.",

@"WORLD MAP & TOWNS
• Open Smart Map (D-Pad Up): local map indoors/towns, world map in wilderness.
• On the World Map, use the left stick / D-Pad to highlight regions & towns, LT/RT to zoom, A to travel.
• Fast-travel to a nearby town (e.g. Gothway Garden or Daggerfall City).
• Sell loot at General Stores / Weapon Smiths for gold.

GUILDS & MAIN QUEST
• Join the Mages Guild to buy or make utility & elemental spells.
• Join the Fighters Guild for combat quests and training.
• Wait for Lady Brisienna's letter — it begins the Main Quest.
• Train skills, buy gear, and explore before diving deep into dungeons.",

@"DEFAULT XBOX / 8BITDO LAYOUT
Left Stick  Move          Right Stick  Look
RT Attack / Swing         LT Instant-Cast Spell
RB Ready / Sheathe        LB Sprint / Run
A Contextual Interact     B Jump (Back in menus)
X Inventory               Y Crouch
D-Pad L/R Cycle Spells    D-Pad Up Smart Map
D-Pad Down Rest / Wait    Start Pause
Back Journal              L3 Toggle Run   R3 Center View

MAPS
World Map: Stick/D-Pad select · LT/RT zoom · LB/RB filters · A travel · X Find · B back
Dungeon Map: L-Stick pan · R-Stick orbit · LT/RT zoom · LB/RB floors · Y recenter · B close",

@"DUNGEON ATMOSPHERE
• Each dungeon type gets its own fog tint, ambient light, and subtle stone reverb.
• Moody / Crisp / Classic Visual Presets scale how strong the atmosphere feels.
• Warm torch & brazier flicker is gentle — never a strobe. Exits restore outdoor light cleanly.

WAYFINDING
• Hold LB to open the Quick-Slot Radial Wheel, then select Floor Mark.
• Drops a glowing floor torch or chalk rune at your feet (max 40 per dungeon).
• Markers recycle oldest-first and clear automatically when you leave the dungeon.

3D DUNGEON MAP
• Your current floor band stays bright; floors above/below dim for vertical clarity.
• Explored corridors keep warm color; unvisited geometry reads cooler / gray.

BOSSES & NOTES
• Formidable foes show a top-center Boss Health Banner (under the target HP bar).
• Occasional Adventurer's Notes glow in corridors — press A (Interact) to read.
• Notes are short and spoiler-free: atmosphere only, never quest spoilers.",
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
            panel.Size = new Vector2(280, 160);
            panel.BackgroundColor = new Color(0.05f, 0.06f, 0.1f, 0.94f);
            panel.Outline.Enabled = true;
            NativePanel.Components.Add(panel);

            titleLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, 6), "Adventurer's Guide", panel);
            titleLabel.TextColor = new Color(0.95f, 0.9f, 0.7f);
            titleLabel.ShadowColor = Color.clear;

            pageLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, 18), string.Empty, panel);
            pageLabel.TextColor = new Color(0.7f, 0.85f, 1f);
            pageLabel.ShadowColor = Color.clear;
            pageLabel.TextScale = 0.85f;

            bodyLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(10, 32), string.Empty, panel);
            bodyLabel.TextColor = new Color(0.9f, 0.9f, 0.88f);
            bodyLabel.ShadowColor = Color.clear;
            bodyLabel.TextScale = 0.75f;
            bodyLabel.WrapText = true;
            bodyLabel.WrapWords = true;
            bodyLabel.MaxWidth = 260;

            hintLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, 148), "[D-Pad L/R] Page  [Stick] Scroll  [B] Close", panel);
            hintLabel.TextColor = new Color(0.65f, 0.7f, 0.75f);
            hintLabel.ShadowColor = Color.clear;
            hintLabel.TextScale = 0.7f;

            prevButton = DaggerfallUI.AddButton(new Vector2(8, 130), new Vector2(50, 12), panel);
            prevButton.Label.Text = "< Prev";
            prevButton.OnMouseClick += (s, p) => ChangePage(-1);

            nextButton = DaggerfallUI.AddButton(new Vector2(222, 130), new Vector2(50, 12), panel);
            nextButton.Label.Text = "Next >";
            nextButton.OnMouseClick += (s, p) => ChangePage(1);

            closeButton = DaggerfallUI.AddButton(new Vector2(110, 130), new Vector2(60, 12), panel);
            closeButton.Label.Text = "Close";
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
            bodyLabel.Position = new Vector2(10, 32 - scrollY);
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
                    float maxScroll = pageIndex == 3 ? 140f : 80f;
                    scrollY = Mathf.Clamp(scrollY - stick.y * 60f * Time.unscaledDeltaTime, 0f, maxScroll);
                    bodyLabel.Position = new Vector2(10, 32 - scrollY);
                }
            }
        }
    }
}
