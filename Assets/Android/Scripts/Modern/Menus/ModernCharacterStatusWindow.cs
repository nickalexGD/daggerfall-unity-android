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

        const int VisibleBodyRows = 9;
        const float BodyLineHeight = 12f;

        struct BodyLine
        {
            public string Left;
            public string Right;
            public bool Header;
        }

        Panel modernRoot;
        Panel card;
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

        public bool IsUsingClassicFallback
        {
            get { return classicMode || HasStatsRollout(); }
        }

        public ModernCharacterStatusWindow(IUserInterfaceManager uiManager)
            : base(uiManager)
        {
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
            float width = unfolded ? 310f : 300f;
            float height = unfolded ? 175f : 168f;

            card = ModernMenuStyle.MakeCard(new Vector2(width, height));
            modernRoot.Components.Add(card);

            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            nameLabel = ModernMenuStyle.Label(card, new Vector2(8, 3),
                string.Format("{0}  Lvl {1}", pe != null ? pe.Name : "Character", pe != null ? pe.Level : 0),
                ModernMenuStyle.GoldSoft, 0.72f);
            nameLabel.MaxWidth = (int)(width - 62);

            closeBtn = ModernMenuStyle.MakeCloseButton(card, width, "X Close");
            closeBtn.OnMouseClick += (s, p) => CloseModern();

            string[] tabNames = { "Stats & Skills", "Effects", "Reputation" };
            float tabGap = 3f;
            float tabW = (width - 16f - tabGap * 2f) / 3f;
            for (int i = 0; i < 3; i++)
            {
                int captured = i;
                tabButtons[i] = ModernMenuStyle.MakeButton(
                    card,
                    new Rect(8f + i * (tabW + tabGap), 15, tabW, 11),
                    tabNames[i],
                    new Color(0.1f, 0.12f, 0.18f, 0.95f));
                tabButtons[i].Label.TextScale = 0.48f;
                tabButtons[i].OnMouseClick += (s, p) => SelectTab((Tab)captured);
            }

            // Four equal vitals tracks on one row: HP / MP / FT / Enc (labeled underneath).
            float barGap = 4f;
            float barW = (width - 16f - barGap * 3f) / 4f;
            float barY = 28f;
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
                    new Vector2(8f + i * (barW + barGap), 35f),
                    string.Empty,
                    ModernMenuStyle.MutedText,
                    0.52f);
                vitalReadouts[i].MaxWidth = (int)barW;
            }

            float bodyTop = 46f;
            float colGap = 10f;
            float scrollReserve = 18f;
            float inner = width - 8f - scrollReserve;
            float colW = (inner - colGap) * 0.5f;
            for (int i = 0; i < VisibleBodyRows; i++)
            {
                float y = bodyTop + i * BodyLineHeight;
                bodyLeft[i] = ModernMenuStyle.Label(card, new Vector2(8, y), string.Empty, ModernMenuStyle.BodyText, 0.7f);
                bodyLeft[i].MaxWidth = (int)colW;
                bodyRight[i] = ModernMenuStyle.Label(card, new Vector2(8 + colW + colGap, y), string.Empty, ModernMenuStyle.BodyText, 0.7f);
                bodyRight[i].MaxWidth = (int)colW;
            }

            scrollUpBtn = ModernMenuStyle.MakeScrollButton(card, new Rect(width - 20, bodyTop, 14, 14), "^");
            scrollUpBtn.OnMouseClick += (s, p) => ScrollBody(-1);

            scrollDownBtn = ModernMenuStyle.MakeScrollButton(card, new Rect(width - 20, height - 30, 14, 14), "v");
            scrollDownBtn.OnMouseClick += (s, p) => ScrollBody(1);

            promptLabel = ModernMenuStyle.Label(card, new Vector2(6, height - 12), string.Empty, ModernMenuStyle.MutedText, 0.72f);
            modernBuilt = true;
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
                // Level-up just finished — switch to modern chrome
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

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                || (InputManager.Instance != null && InputManager.Instance.GetBackButtonDown()))
            {
                ModernMenuStyle.ConsumeBAndBack();
                CloseModern();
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
                nameLabel.Text = string.Format("{0}  Lvl {1}  XP {2:0}%", pe.Name, pe.Level, xp * 100f);

            if (vitalReadouts[0] != null)
                vitalReadouts[0].Text = string.Format("HP {0}/{1}", pe.CurrentHealth, pe.MaxHealth);
            if (vitalReadouts[1] != null)
                vitalReadouts[1].Text = string.Format("MP {0}/{1}", pe.CurrentMagicka, pe.MaxMagicka);
            if (vitalReadouts[2] != null)
                vitalReadouts[2].Text = string.Format("FT {0}/{1}", pe.CurrentFatigue, pe.MaxFatigue);
            if (vitalReadouts[3] != null)
                vitalReadouts[3].Text = string.Format("Enc {0:0.#}/{1}", pe.CarriedWeight, pe.MaxEncumbrance);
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

            float fullWidth = card != null ? card.Size.x - 26f : 260f;
            float colW = (fullWidth - 10f) * 0.5f;
            for (int i = 0; i < VisibleBodyRows; i++)
            {
                int idx = scroll + i;
                TextLabel left = bodyLeft[i];
                TextLabel right = bodyRight[i];
                if (left == null || right == null)
                    continue;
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
                    lines.Add(new BodyLine { Left = "  !! " + (diseases[i].name ?? "Disease") });
            }
            else lines.Add(new BodyLine { Left = "Diseases: none" });

            lines.Add(new BodyLine { Left = string.Empty });

            LiveEffectBundle[] poisons = mgr.PoisonBundles;
            if (poisons != null && poisons.Length > 0)
            {
                lines.Add(new BodyLine { Left = "Poisons", Header = true });
                for (int i = 0; i < poisons.Length; i++)
                    lines.Add(new BodyLine { Left = "  !! " + (poisons[i].name ?? "Poison") });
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
