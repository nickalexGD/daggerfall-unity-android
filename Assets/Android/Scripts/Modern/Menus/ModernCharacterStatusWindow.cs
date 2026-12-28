// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Clean tabbed character sheet. Classic DFU UI is kept underneath for level-up
    /// (StatsRollout); modern chrome covers it the rest of the time.
    /// </summary>
    public class ModernCharacterStatusWindow : DaggerfallCharacterSheetWindow
    {
        enum Tab { StatsSkills, Effects, Reputation }

        const int VisibleBodyRows = 8;
        const float BodyLineHeight = 11.5f;
        const float HeaderScale = 0.85f;
        const float TabScale = 0.74f;
        const float VitalScale = 0.76f;
        const float BodyScale = 0.75f;
        const float ButtonScale = 0.72f;
        const float PromptH = 16f;
        const float TabH = 14f;

        struct BodyLine
        {
            public string Left;
            public string Right;
            public bool Header;
        }

        Panel modernRoot;
        Panel card;
        Panel bodyViewport;
        Panel promptBar;
        TextLabel nameLabel;
        TextLabel promptLabel;
        Button closeBtn;
        Button scrollUpBtn;
        Button scrollDownBtn;
        readonly Button[] tabButtons = new Button[3];
        Panel hpTrack, hpFill, mpTrack, mpFill, fatTrack, fatFill, encTrack, encFill;
        readonly TextLabel[] vitalReadouts = new TextLabel[4];
        readonly TextLabel[] bodyLeft = new TextLabel[VisibleBodyRows];
        readonly TextLabel[] bodyRight = new TextLabel[VisibleBodyRows];
        readonly List<BodyLine> bodyLines = new List<BodyLine>();
        readonly GamepadMenuNavigator navigator = new GamepadMenuNavigator();
        Tab tab = Tab.StatsSkills;
        bool classicMode;
        bool modernBuilt;
        int scroll;
        int bodyLineCount;
        float cardWidth;
        float cardHeight;
        float bodyTop;
        float viewportW;
        bool bodyDragging;
        Vector2 bodyDragLast;
        float nextStickScroll;

        public bool IsUsingClassicFallback
        {
            get { return classicMode || HasStatsRollout(); }
        }

        public ModernCharacterStatusWindow(IUserInterfaceManager uiManager)
            : base(uiManager)
        {
        }

        static bool IsControllerUiActive()
        {
            return GamepadMapInput.IsActive
                || (AndroidXboxGamepadAdapter.IsGamepadMode && !AndroidXboxGamepadAdapter.HasRecentTouchActivity);
        }

        static void ClipTo(BaseScreenComponent component, Panel viewport)
        {
            if (component == null || viewport == null)
                return;
            component.RestrictedRenderAreaCoordinateType = BaseScreenComponent.RestrictedRenderArea_CoordinateType.CustomParent;
            component.RestrictedRenderAreaCustomParent = viewport;
        }

        protected override void Setup()
        {
            // Always build classic controls first so StatsRollout / level-up keep working.
            base.Setup();
            AllowCancel = false;

            if (HasStatsRollout())
            {
                classicMode = true;
                return;
            }

            BuildModernOverlay();
            SetClassicVisible(false);
            classicMode = false;
            RefreshAll();
        }

        bool HasStatsRollout()
        {
            if (NativePanel == null)
                return false;
            for (int i = 0; i < NativePanel.Components.Count; i++)
            {
                if (NativePanel.Components[i] is StatsRollout)
                    return true;
            }
            return false;
        }

        void BuildModernOverlay()
        {
            if (modernBuilt)
                return;

            modernRoot = new Panel
            {
                Position = Vector2.zero,
                Size = new Vector2(320, 200),
                // Cover classic parchment so modern chrome is the only visible UI
                BackgroundColor = new Color(0.02f, 0.03f, 0.06f, 0.98f)
            };
            NativePanel.Components.Add(modernRoot);

            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            cardWidth = unfolded ? 310f : 300f;
            cardHeight = unfolded ? 175f : 168f;
            float width = cardWidth;
            float height = cardHeight;

            card = ModernMenuStyle.MakeCard(new Vector2(width, height));
            modernRoot.Components.Add(card);

            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            nameLabel = ModernMenuStyle.Label(card, new Vector2(8, 3),
                string.Format("{0}  Lvl {1}", pe != null ? pe.Name : "Character", pe != null ? pe.Level : 0),
                ModernMenuStyle.GoldSoft, HeaderScale);
            nameLabel.MaxWidth = (int)(width - 62);
            nameLabel.WrapText = true;
            nameLabel.WrapWords = true;
            nameLabel.RefreshLayout();
            float nameH = Mathf.Max(12f, nameLabel.TextHeight);

            closeBtn = ModernMenuStyle.MakeButton(
                card,
                new Rect(width - 54, 3, 50, 13),
                "X Close",
                new Color(0.22f, 0.1f, 0.1f, 0.95f));
            closeBtn.Label.TextScale = ButtonScale;
            closeBtn.OnMouseClick += (s, p) => CloseModern();
            closeBtn.Enabled = !IsControllerUiActive();

            string[] tabNames = { "Stats & Skills", "Effects", "Reputation" };
            float tabGap = 3f;
            float tabW = (width - 16f - tabGap * 2f) / 3f;
            for (int i = 0; i < 3; i++)
            {
                int captured = i;
                tabButtons[i] = ModernMenuStyle.MakeButton(
                    card,
                    new Rect(8f + i * (tabW + tabGap), 3f + nameH + 2f, tabW, TabH),
                    tabNames[i],
                    new Color(0.1f, 0.12f, 0.18f, 0.95f));
                tabButtons[i].Label.TextScale = TabScale;
                tabButtons[i].OnMouseClick += (s, p) => SelectTab((Tab)captured);
            }

            // Four equal vitals tracks on one row: HP / MP / FT / Enc (labeled underneath).
            float barGap = 4f;
            float barW = (width - 16f - barGap * 3f) / 4f;
            float tabY = 3f + nameH + 2f;
            float barY = tabY + TabH + 2f;
            hpTrack = MakeTrack(card, new Vector2(8, barY), barW);
            hpFill = MakeFill(hpTrack, ModernMenuStyle.HpBar);
            mpTrack = MakeTrack(card, new Vector2(8 + (barW + barGap), barY), barW);
            mpFill = MakeFill(mpTrack, ModernMenuStyle.MpBar);
            fatTrack = MakeTrack(card, new Vector2(8 + (barW + barGap) * 2f, barY), barW);
            fatFill = MakeFill(fatTrack, ModernMenuStyle.FatigueBar);
            encTrack = MakeTrack(card, new Vector2(8 + (barW + barGap) * 3f, barY), barW);
            encFill = MakeFill(encTrack, new Color(0.55f, 0.75f, 0.45f, 0.95f));

            for (int i = 0; i < 4; i++)
            {
                vitalReadouts[i] = ModernMenuStyle.Label(
                    card,
                    new Vector2(8f + i * (barW + barGap), barY + 7f),
                    string.Empty,
                    ModernMenuStyle.MutedText,
                    VitalScale);
                vitalReadouts[i].MaxWidth = (int)barW;
            }

            bodyTop = barY + 7f + 12f;
            float scrollReserve = 18f;
            viewportW = width - 8f - scrollReserve;
            float viewportH = height - PromptH - bodyTop - 2f;
            bodyViewport = new Panel
            {
                Position = new Vector2(8, bodyTop),
                Size = new Vector2(viewportW, viewportH),
                BackgroundColor = Color.clear
            };
            card.Components.Add(bodyViewport);

            float colGap = 10f;
            float colW = (viewportW - colGap) * 0.5f;
            for (int i = 0; i < VisibleBodyRows; i++)
            {
                float y = i * BodyLineHeight;
                bodyLeft[i] = ModernMenuStyle.Label(bodyViewport, new Vector2(0, y), string.Empty, ModernMenuStyle.BodyText, BodyScale);
                bodyLeft[i].MaxWidth = (int)colW;
                ClipTo(bodyLeft[i], bodyViewport);
                bodyRight[i] = ModernMenuStyle.Label(bodyViewport, new Vector2(colW + colGap, y), string.Empty, ModernMenuStyle.BodyText, BodyScale);
                bodyRight[i].MaxWidth = (int)colW;
                ClipTo(bodyRight[i], bodyViewport);
            }

            scrollUpBtn = ModernMenuStyle.MakeScrollButton(card, new Rect(width - 20, bodyTop, 14, 14), "^");
            scrollUpBtn.Label.TextScale = ButtonScale;
            scrollUpBtn.OnMouseClick += (s, p) => ScrollBody(-1);

            scrollDownBtn = ModernMenuStyle.MakeScrollButton(card, new Rect(width - 20, height - PromptH - 16f, 14, 14), "v");
            scrollDownBtn.Label.TextScale = ButtonScale;
            scrollDownBtn.OnMouseClick += (s, p) => ScrollBody(1);

            promptBar = new Panel
            {
                Position = new Vector2(0, height - PromptH),
                Size = new Vector2(width, PromptH),
                BackgroundColor = new Color(0.02f, 0.03f, 0.06f, 1f)
            };
            card.Components.Add(promptBar);
            promptLabel = ModernMenuStyle.Label(promptBar, new Vector2(6, 3), string.Empty, ModernMenuStyle.MutedText, ButtonScale);
            promptLabel.MaxWidth = (int)(width - 12);
            modernBuilt = true;
        }

        void LayoutHeaderChrome()
        {
            if (!modernBuilt || nameLabel == null || card == null)
                return;

            float width = cardWidth;
            float height = cardHeight;
            nameLabel.TextScale = HeaderScale;
            nameLabel.MaxWidth = (int)(width - (IsControllerUiActive() ? 16f : 62f));
            nameLabel.WrapText = true;
            nameLabel.WrapWords = true;
            nameLabel.RefreshLayout();
            float nameH = Mathf.Max(12f, nameLabel.TextHeight);
            nameLabel.Size = new Vector2(width - (IsControllerUiActive() ? 16f : 62f), nameH);

            float tabY = 3f + nameH + 2f;
            float tabGap = 3f;
            float tabW = (width - 16f - tabGap * 2f) / 3f;
            for (int i = 0; i < 3; i++)
            {
                if (tabButtons[i] == null)
                    continue;
                tabButtons[i].Position = new Vector2(8f + i * (tabW + tabGap), tabY);
                tabButtons[i].Size = new Vector2(tabW, TabH);
            }

            float barGap = 4f;
            float barW = (width - 16f - barGap * 3f) / 4f;
            float barY = tabY + TabH + 2f;
            if (hpTrack != null) hpTrack.Position = new Vector2(8, barY);
            if (mpTrack != null) mpTrack.Position = new Vector2(8 + (barW + barGap), barY);
            if (fatTrack != null) fatTrack.Position = new Vector2(8 + (barW + barGap) * 2f, barY);
            if (encTrack != null) encTrack.Position = new Vector2(8 + (barW + barGap) * 3f, barY);
            for (int i = 0; i < 4; i++)
            {
                if (vitalReadouts[i] == null)
                    continue;
                vitalReadouts[i].Position = new Vector2(8f + i * (barW + barGap), barY + 7f);
                vitalReadouts[i].MaxWidth = (int)barW;
            }

            bodyTop = barY + 7f + 12f;
            float viewportH = Mathf.Max(24f, height - PromptH - bodyTop - 2f);
            if (bodyViewport != null)
            {
                bodyViewport.Position = new Vector2(8, bodyTop);
                bodyViewport.Size = new Vector2(viewportW, viewportH);
            }
            if (scrollUpBtn != null)
                scrollUpBtn.Position = new Vector2(width - 20, bodyTop);
            if (scrollDownBtn != null)
                scrollDownBtn.Position = new Vector2(width - 20, height - PromptH - 16f);
        }

        void SetClassicVisible(bool visible)
        {
            // Toggle modern cover; classic controls (incl. StatsRollout) stay intact underneath.
            if (modernRoot != null)
                modernRoot.Enabled = !visible;
        }

        static Panel MakeTrack(Panel parent, Vector2 pos, float width)
        {
            var track = new Panel
            {
                Position = pos,
                Size = new Vector2(width, 6),
                BackgroundColor = ModernMenuStyle.BarTrack
            };
            parent.Components.Add(track);
            return track;
        }

        static Panel MakeFill(Panel track, Color color)
        {
            var fill = new Panel
            {
                Position = Vector2.zero,
                Size = track.Size,
                BackgroundColor = color
            };
            track.Components.Add(fill);
            return fill;
        }

        public override void OnPush()
        {
            base.OnPush();

            // After base Refresh/UpdatePlayerValues, StatsRollout may have been added for level-up.
            if (HasStatsRollout())
            {
                classicMode = true;
                SetClassicVisible(true);
                return;
            }

            classicMode = false;
            if (!modernBuilt && IsSetup)
                BuildModernOverlay();
            SetClassicVisible(false);
            tab = Tab.StatsSkills;
            scroll = 0;
            if (modernBuilt)
                RefreshAll();
        }

        public override void Update()
        {
            if (!IsSetup)
            {
                base.Update();
                return;
            }

            // Still leveling? Keep classic path until StatsRollout is removed.
            if (HasStatsRollout())
            {
                classicMode = true;
                SetClassicVisible(true);
                base.Update();
                return;
            }

            if (classicMode)
            {
                // Level-up just finished -- switch to modern chrome
                classicMode = false;
                if (!modernBuilt)
                    BuildModernOverlay();
                SetClassicVisible(false);
                RefreshAll();
            }

            ParentPanel.Update();
            RefreshVitals();
            RefreshPrompt();
            RefreshTab();
            RefreshScrollButtons();
            RefreshCloseVisibility();
            UpdateBodyTouchScroll();

            if (AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity)
            {
                if (InputManager.Instance != null && InputManager.Instance.GetBackButtonUp())
                    CloseModern();
                return;
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxLB))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxLB);
                CycleTab(-1);
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxRB);
                CycleTab(1);
            }

            int dx, dy;
            if (navigator.TryGetNavigationStep(out dx, out dy) && dy != 0)
            {
                ScrollBody(dy);
            }

            Vector2 rightStick = AndroidXboxGamepadAdapter.RightStick;
            if (Time.unscaledTime >= nextStickScroll && Mathf.Abs(rightStick.y) >= 0.55f)
            {
                ScrollBody(rightStick.y > 0f ? -1 : 1);
                nextStickScroll = Time.unscaledTime + 0.14f;
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                || (InputManager.Instance != null && InputManager.Instance.GetBackButtonDown()))
            {
                ModernMenuStyle.ConsumeBAndBack();
                CloseModern();
            }
        }

        void RefreshCloseVisibility()
        {
            if (closeBtn != null)
                closeBtn.Enabled = !IsControllerUiActive();
        }

        void UpdateBodyTouchScroll()
        {
            if (bodyViewport == null)
                return;

            float wheel = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(wheel) > 0.01f)
                ScrollBody(wheel > 0f ? -1 : 1);

            Vector2 mouse = new Vector2(Input.mousePosition.x, AScreen.height - Input.mousePosition.y);
            if (Input.GetMouseButtonDown(0))
            {
                Rect screen = bodyViewport.Rectangle;
                if (screen.Contains(mouse))
                {
                    bodyDragging = true;
                    bodyDragLast = mouse;
                }
            }
            else if (Input.GetMouseButton(0) && bodyDragging)
            {
                float dy = mouse.y - bodyDragLast.y;
                float nativeScale = NativePanel != null ? Mathf.Max(1f, NativePanel.LocalScale.y) : 1f;
                float nativeDy = dy / nativeScale;
                if (Mathf.Abs(nativeDy) >= BodyLineHeight)
                {
                    ScrollBody(nativeDy > 0f ? -1 : 1);
                    bodyDragLast = mouse;
                }
            }
            else if (Input.GetMouseButtonUp(0))
            {
                bodyDragging = false;
            }
        }

        void CloseModern()
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            CloseWindow();
        }

        void SelectTab(Tab next)
        {
            if (tab == next)
                return;
            tab = next;
            scroll = 0;
            RefreshAll();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        void CycleTab(int delta)
        {
            tab = (Tab)(((int)tab + 3 + delta) % 3);
            scroll = 0;
            RefreshAll();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        void ScrollBody(int delta)
        {
            int maxScroll = Mathf.Max(0, bodyLineCount - VisibleBodyRows);
            int next = Mathf.Clamp(scroll + delta, 0, maxScroll);
            if (next == scroll)
                return;
            scroll = next;
            RefreshBody();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        void RefreshAll()
        {
            RefreshVitals();
            RefreshTab();
            RefreshBody();
            RefreshPrompt();
            RefreshScrollButtons();
            RefreshCloseVisibility();
        }

        void RefreshVitals()
        {
            if (!modernBuilt || GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return;
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            ModernMenuStyle.DrawBar(hpTrack, hpFill, pe.MaxHealth > 0 ? (float)pe.CurrentHealth / pe.MaxHealth : 0f);
            ModernMenuStyle.DrawBar(mpTrack, mpFill, pe.MaxMagicka > 0 ? (float)pe.CurrentMagicka / pe.MaxMagicka : 0f);
            ModernMenuStyle.DrawBar(fatTrack, fatFill, pe.MaxFatigue > 0 ? (float)pe.CurrentFatigue / pe.MaxFatigue : 0f);
            float encMax = Mathf.Max(1f, pe.MaxEncumbrance);
            ModernMenuStyle.DrawBar(encTrack, encFill, Mathf.Clamp01(pe.CarriedWeight / encMax));
            int skillSum = pe.CurrentLevelUpSkillSum;
            int startSum = pe.StartingLevelUpSkillSum;
            int nextThresh = startSum + pe.Level * 15;
            int prevThresh = startSum + (pe.Level - 1) * 15;
            float xp = 0f;
            if (nextThresh > prevThresh)
                xp = Mathf.Clamp01((float)(skillSum - prevThresh) / (nextThresh - prevThresh));

            if (nameLabel != null)
            {
                nameLabel.Text = string.Format("{0}  Lvl {1}  XP {2:0}%", pe.Name, pe.Level, xp * 100f);
                LayoutHeaderChrome();
            }

            float barGap = 4f;
            float barW = (cardWidth - 16f - barGap * 3f) / 4f;
            if (vitalReadouts[0] != null)
            {
                vitalReadouts[0].TextScale = VitalScale;
                vitalReadouts[0].MaxWidth = (int)barW;
                vitalReadouts[0].Text = string.Format("HP {0}/{1}", pe.CurrentHealth, pe.MaxHealth);
            }
            if (vitalReadouts[1] != null)
            {
                vitalReadouts[1].TextScale = VitalScale;
                vitalReadouts[1].MaxWidth = (int)barW;
                vitalReadouts[1].Text = string.Format("MP {0}/{1}", pe.CurrentMagicka, pe.MaxMagicka);
            }
            if (vitalReadouts[2] != null)
            {
                vitalReadouts[2].TextScale = VitalScale;
                vitalReadouts[2].MaxWidth = (int)barW;
                vitalReadouts[2].Text = string.Format("FT {0}/{1}", pe.CurrentFatigue, pe.MaxFatigue);
            }
            if (vitalReadouts[3] != null)
            {
                vitalReadouts[3].TextScale = VitalScale;
                vitalReadouts[3].MaxWidth = (int)barW;
                vitalReadouts[3].Text = string.Format("Enc {0:0.#}/{1}", pe.CarriedWeight, pe.MaxEncumbrance);
            }
        }

        void RefreshTab()
        {
            if (!modernBuilt)
                return;
            for (int i = 0; i < tabButtons.Length; i++)
            {
                if (tabButtons[i] == null)
                    continue;
                bool on = (int)tab == i;
                tabButtons[i].Outline.Color = on ? ModernMenuStyle.FocusGold : ModernMenuStyle.Gold;
                tabButtons[i].BackgroundColor = on ? ModernMenuStyle.FocusFill : new Color(0.1f, 0.12f, 0.18f, 0.95f);
                tabButtons[i].Label.TextColor = on ? ModernMenuStyle.FocusGold : ModernMenuStyle.GoldSoft;
                tabButtons[i].Label.TextScale = TabScale;
            }
        }

        void RefreshBody()
        {
            if (!modernBuilt || GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return;
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            bodyLines.Clear();
            switch (tab)
            {
                case Tab.StatsSkills:
                    AppendStats(bodyLines, pe);
                    AppendSkills(bodyLines, pe, "Primary", pe.GetPrimarySkills());
                    AppendSkills(bodyLines, pe, "Major", pe.GetMajorSkills());
                    AppendSkills(bodyLines, pe, "Minor", pe.GetMinorSkills());
                    break;
                case Tab.Effects:
                    AppendEffects(bodyLines);
                    break;
                case Tab.Reputation:
                    AppendReputation(bodyLines, pe);
                    break;
            }

            bodyLineCount = bodyLines.Count;
            int maxScroll = Mathf.Max(0, bodyLineCount - VisibleBodyRows);
            scroll = Mathf.Clamp(scroll, 0, maxScroll);

            float fullWidth = viewportW;
            float colW = (fullWidth - 10f) * 0.5f;
            for (int i = 0; i < VisibleBodyRows; i++)
            {
                int idx = scroll + i;
                TextLabel left = bodyLeft[i];
                TextLabel right = bodyRight[i];
                if (left == null || right == null)
                    continue;
                left.TextScale = BodyScale;
                right.TextScale = BodyScale;
                left.Position = new Vector2(0, i * BodyLineHeight);
                right.Position = new Vector2(colW + 10f, i * BodyLineHeight);
                if (idx < 0 || idx >= bodyLines.Count)
                {
                    left.Text = string.Empty;
                    right.Text = string.Empty;
                    left.Enabled = true;
                    right.Enabled = false;
                    continue;
                }

                BodyLine line = bodyLines[idx];
                left.Enabled = true;
                left.Text = line.Left ?? string.Empty;
                right.Text = line.Right ?? string.Empty;
                left.TextColor = line.Header ? ModernMenuStyle.GoldSoft : ModernMenuStyle.BodyText;
                right.TextColor = ModernMenuStyle.BodyText;
                bool full = line.Header || string.IsNullOrEmpty(line.Right);
                left.MaxWidth = (int)(full ? fullWidth : colW);
                right.MaxWidth = (int)colW;
                right.Enabled = !full;
            }
            RefreshScrollButtons();
        }

        void RefreshScrollButtons()
        {
            if (!modernBuilt)
                return;
            int maxScroll = Mathf.Max(0, bodyLineCount - VisibleBodyRows);
            bool canScroll = maxScroll > 0;
            if (scrollUpBtn != null)
                scrollUpBtn.Enabled = canScroll && scroll > 0;
            if (scrollDownBtn != null)
                scrollDownBtn.Enabled = canScroll && scroll < maxScroll;
        }

        static void AppendStats(List<BodyLine> lines, PlayerEntity pe)
        {
            string race = pe.RaceTemplate != null ? pe.RaceTemplate.Name : "?";
            string career = pe.Career != null ? pe.Career.Name : "?";
            lines.Add(new BodyLine { Left = string.Format("{0}  {1}  {2}", race, career, pe.Gender), Header = true });
            lines.Add(new BodyLine { Left = "Attributes", Header = true });

            var cells = new List<string>(DaggerfallStats.Count);
            for (int i = 0; i < DaggerfallStats.Count; i++)
            {
                DFCareer.Stats s = (DFCareer.Stats)i;
                cells.Add(FormatNamedValue(StatName(s), pe.Stats.GetLiveStatValue(s)));
            }
            AppendPairedRows(lines, cells);
            lines.Add(new BodyLine { Left = string.Empty });
        }

        static void AppendSkills(List<BodyLine> lines, PlayerEntity pe, string title, List<DFCareer.Skills> skills)
        {
            lines.Add(new BodyLine { Left = title, Header = true });
            if (skills == null || skills.Count == 0)
            {
                lines.Add(new BodyLine { Left = "(none)" });
                lines.Add(new BodyLine { Left = string.Empty });
                return;
            }

            var cells = new List<string>(skills.Count);
            for (int i = 0; i < skills.Count; i++)
            {
                DFCareer.Skills sk = skills[i];
                cells.Add(FormatNamedValue(SkillName(sk), pe.Skills.GetLiveSkillValue(sk)));
            }
            AppendPairedRows(lines, cells);
            lines.Add(new BodyLine { Left = string.Empty });
        }

        static void AppendPairedRows(List<BodyLine> lines, List<string> cells)
        {
            if (cells == null)
                return;
            for (int i = 0; i < cells.Count; i += 2)
            {
                string left = cells[i];
                string right = (i + 1 < cells.Count) ? cells[i + 1] : string.Empty;
                lines.Add(new BodyLine { Left = left, Right = right });
            }
        }

        static string FormatNamedValue(string name, int value)
        {
            return string.Format("{0}   {1}", name, value);
        }

        static string StatName(DFCareer.Stats stat)
        {
            ITextProvider tp = DaggerfallUnity.Instance != null ? DaggerfallUnity.Instance.TextProvider : null;
            string n = tp != null ? tp.GetStatName(stat) : null;
            return string.IsNullOrEmpty(n) ? stat.ToString() : n;
        }

        static string SkillName(DFCareer.Skills skill)
        {
            ITextProvider tp = DaggerfallUnity.Instance != null ? DaggerfallUnity.Instance.TextProvider : null;
            string n = tp != null ? tp.GetSkillName(skill) : null;
            return string.IsNullOrEmpty(n) ? skill.ToString() : n;
        }

        static void AppendEffects(List<BodyLine> lines)
        {
            EntityEffectManager mgr = GameManager.Instance.PlayerEffectManager;
            if (mgr == null)
            {
                lines.Add(new BodyLine { Left = "No effect manager." });
                return;
            }

            LiveEffectBundle[] diseases = mgr.DiseaseBundles;
            if (diseases != null && diseases.Length > 0)
            {
                lines.Add(new BodyLine { Left = "Diseases", Header = true });
                for (int i = 0; i < diseases.Length; i++)
                    lines.Add(new BodyLine { Left = "  - " + (diseases[i].name ?? "Disease") });
            }
            else lines.Add(new BodyLine { Left = "Diseases: none" });

            lines.Add(new BodyLine { Left = string.Empty });

            LiveEffectBundle[] poisons = mgr.PoisonBundles;
            if (poisons != null && poisons.Length > 0)
            {
                lines.Add(new BodyLine { Left = "Poisons", Header = true });
                for (int i = 0; i < poisons.Length; i++)
                    lines.Add(new BodyLine { Left = "  - " + (poisons[i].name ?? "Poison") });
            }
            else lines.Add(new BodyLine { Left = "Poisons: none" });

            lines.Add(new BodyLine { Left = string.Empty });
            lines.Add(new BodyLine { Left = "Active Effects", Header = true });
            int shown = 0;
            LiveEffectBundle[] effects = mgr.EffectBundles;
            if (effects != null)
            {
                for (int i = 0; i < effects.Length; i++)
                {
                    LiveEffectBundle b = effects[i];
                    if (b == null || b.bundleType == BundleTypes.Disease || b.bundleType == BundleTypes.Poison)
                        continue;
                    lines.Add(new BodyLine { Left = "  - " + (b.name ?? "Effect") });
                    shown++;
                }
            }
            if (shown == 0)
                lines.Add(new BodyLine { Left = "  (none)" });
        }

        static void AppendReputation(List<BodyLine> lines, PlayerEntity pe)
        {
            lines.Add(new BodyLine { Left = "Guilds & Rank Progress", Header = true });
            GuildManager gm = GameManager.Instance.GuildManager;
            if (gm == null)
            {
                lines.Add(new BodyLine { Left = "  (unavailable)" });
                return;
            }

            List<GuildRankProgressHelper.RankProgress> progress = GuildRankProgressHelper.GetAllMembershipProgress(pe);
            if (progress == null || progress.Count == 0)
            {
                lines.Add(new BodyLine { Left = "  No guild memberships." });
                return;
            }

            for (int i = 0; i < progress.Count; i++)
            {
                var sb = new StringBuilder();
                GuildRankProgressHelper.AppendDetailed(sb, progress[i]);
                string block = sb.ToString();
                string[] parts = block.Split('\n');
                for (int p = 0; p < parts.Length; p++)
                {
                    string row = parts[p];
                    if (row == null)
                        continue;
                    if (row.Length > 0 && row[row.Length - 1] == '\r')
                        row = row.Substring(0, row.Length - 1);
                    lines.Add(new BodyLine { Left = row });
                }
                if (i < progress.Count - 1)
                    lines.Add(new BodyLine { Left = string.Empty });
            }
        }

        void RefreshPrompt()
        {
            if (promptLabel == null)
                return;
            promptLabel.Text = ModernMenuStyle.GamepadPrompt(
                "LB/RB Tabs  |  D-Pad Scroll  |  B Close",
                "Tap tabs  |  ^ v Scroll  |  Close");
        }
    }
}
