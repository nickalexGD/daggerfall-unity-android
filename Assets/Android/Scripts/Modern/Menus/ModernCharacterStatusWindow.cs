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

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Clean tabbed character sheet. Classic DFU UI is kept underneath for level-up
    /// (StatsRollout); modern chrome covers it the rest of the time.
    /// </summary>
    public class ModernCharacterStatusWindow : DaggerfallCharacterSheetWindow
    {
        enum Tab { StatsSkills, Effects, Reputation }

        Panel modernRoot;
        Panel card;
        TextLabel tabLabel;
        TextLabel bodyLabel;
        TextLabel promptLabel;
        Panel hpTrack, hpFill, mpTrack, mpFill, fatTrack, fatFill, encTrack, encFill;
        TextLabel vitalsLabel;
        readonly GamepadMenuNavigator navigator = new GamepadMenuNavigator();
        Tab tab = Tab.StatsSkills;
        bool classicMode;
        bool modernBuilt;
        int scroll;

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
            ModernMenuStyle.Label(card, new Vector2(8, 3),
                string.Format("{0}  ·  Lvl {1}", pe != null ? pe.Name : "Character", pe != null ? pe.Level : 0),
                ModernMenuStyle.GoldSoft, 0.8f);

            tabLabel = ModernMenuStyle.Label(card, new Vector2(8, 15), string.Empty, ModernMenuStyle.BodyText, 0.65f);

            hpTrack = MakeTrack(card, new Vector2(8, 28), 90);
            hpFill = MakeFill(hpTrack, ModernMenuStyle.HpBar);
            mpTrack = MakeTrack(card, new Vector2(104, 28), 90);
            mpFill = MakeFill(mpTrack, ModernMenuStyle.MpBar);
            fatTrack = MakeTrack(card, new Vector2(200, 28), 90);
            fatFill = MakeFill(fatTrack, ModernMenuStyle.FatigueBar);
            encTrack = MakeTrack(card, new Vector2(8, 38), width - 16);
            encFill = MakeFill(encTrack, new Color(0.55f, 0.75f, 0.45f, 0.95f));
            vitalsLabel = ModernMenuStyle.Label(card, new Vector2(8, 46), string.Empty, ModernMenuStyle.MutedText, 0.55f);

            bodyLabel = ModernMenuStyle.Label(card, new Vector2(8, 58), string.Empty, ModernMenuStyle.BodyText, 0.62f);
            bodyLabel.WrapText = true;
            bodyLabel.WrapWords = true;
            bodyLabel.MaxWidth = (int)(width - 16);

            promptLabel = ModernMenuStyle.Label(card, new Vector2(6, height - 12), string.Empty, ModernMenuStyle.MutedText, 0.55f);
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
                scroll = Mathf.Max(0, scroll + dy);
                RefreshBody();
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

        void CycleTab(int delta)
        {
            tab = (Tab)(((int)tab + 3 + delta) % 3);
            scroll = 0;
            RefreshAll();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        void RefreshAll()
        {
            RefreshVitals();
            RefreshTab();
            RefreshBody();
            RefreshPrompt();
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
            vitalsLabel.Text = string.Format("HP {0}/{1}  MP {2}/{3}  FT {4}/{5}  Enc {6:0.#}/{7}  XP {8:0}%",
                pe.CurrentHealth, pe.MaxHealth,
                pe.CurrentMagicka, pe.MaxMagicka,
                pe.CurrentFatigue, pe.MaxFatigue,
                pe.CarriedWeight, pe.MaxEncumbrance,
                xp * 100f);
        }

        void RefreshTab()
        {
            if (tabLabel == null)
                return;
            tabLabel.Text = tab == Tab.StatsSkills
                ? "▸ Stats & Skills   Effects   Reputation"
                : (tab == Tab.Effects
                    ? "  Stats & Skills  ▸ Effects   Reputation"
                    : "  Stats & Skills   Effects  ▸ Reputation");
        }

        void RefreshBody()
        {
            if (bodyLabel == null || GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return;
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            StringBuilder sb = new StringBuilder();
            switch (tab)
            {
                case Tab.StatsSkills:
                    AppendStats(sb, pe);
                    AppendSkills(sb, pe, "Primary", pe.GetPrimarySkills());
                    AppendSkills(sb, pe, "Major", pe.GetMajorSkills());
                    AppendSkills(sb, pe, "Minor", pe.GetMinorSkills());
                    break;
                case Tab.Effects:
                    AppendEffects(sb);
                    break;
                case Tab.Reputation:
                    AppendReputation(sb, pe);
                    break;
            }
            string full = sb.ToString();
            string[] lines = full.Split('\n');
            int start = Mathf.Clamp(scroll, 0, Mathf.Max(0, lines.Length - 1));
            StringBuilder view = new StringBuilder();
            for (int i = start; i < lines.Length && i < start + 12; i++)
                view.AppendLine(lines[i]);
            bodyLabel.Text = view.ToString();
        }

        static void AppendStats(StringBuilder sb, PlayerEntity pe)
        {
            string race = pe.RaceTemplate != null ? pe.RaceTemplate.Name : "?";
            string career = pe.Career != null ? pe.Career.Name : "?";
            sb.AppendLine(string.Format("{0}  {1}  {2}", race, career, pe.Gender));
            for (int i = 0; i < DaggerfallStats.Count; i++)
            {
                DFCareer.Stats s = (DFCareer.Stats)i;
                sb.Append(string.Format("{0}:{1}  ", s, pe.Stats.GetLiveStatValue(s)));
                if ((i + 1) % 3 == 0)
                    sb.AppendLine();
            }
            if (DaggerfallStats.Count % 3 != 0)
                sb.AppendLine();
        }

        static void AppendSkills(StringBuilder sb, PlayerEntity pe, string title, List<DFCareer.Skills> skills)
        {
            sb.AppendLine(title + ":");
            if (skills == null)
                return;
            for (int i = 0; i < skills.Count; i++)
            {
                DFCareer.Skills sk = skills[i];
                sb.AppendLine(string.Format("  {0}: {1}", sk, pe.Skills.GetLiveSkillValue(sk)));
            }
        }

        static void AppendEffects(StringBuilder sb)
        {
            EntityEffectManager mgr = GameManager.Instance.PlayerEffectManager;
            if (mgr == null)
            {
                sb.AppendLine("No effect manager.");
                return;
            }

            LiveEffectBundle[] diseases = mgr.DiseaseBundles;
            if (diseases != null && diseases.Length > 0)
            {
                sb.AppendLine("Diseases:");
                for (int i = 0; i < diseases.Length; i++)
                    sb.AppendLine("  !! " + (diseases[i].name ?? "Disease"));
            }
            else sb.AppendLine("Diseases: none");

            LiveEffectBundle[] poisons = mgr.PoisonBundles;
            if (poisons != null && poisons.Length > 0)
            {
                sb.AppendLine("Poisons:");
                for (int i = 0; i < poisons.Length; i++)
                    sb.AppendLine("  !! " + (poisons[i].name ?? "Poison"));
            }
            else sb.AppendLine("Poisons: none");

            LiveEffectBundle[] effects = mgr.EffectBundles;
            sb.AppendLine("Active Effects:");
            int shown = 0;
            if (effects != null)
            {
                for (int i = 0; i < effects.Length; i++)
                {
                    LiveEffectBundle b = effects[i];
                    if (b == null || b.bundleType == BundleTypes.Disease || b.bundleType == BundleTypes.Poison)
                        continue;
                    sb.AppendLine("  · " + (b.name ?? "Effect"));
                    shown++;
                }
            }
            if (shown == 0)
                sb.AppendLine("  (none)");
        }

        static void AppendReputation(StringBuilder sb, PlayerEntity pe)
        {
            sb.AppendLine("Guilds & Affiliations:");
            GuildManager gm = GameManager.Instance.GuildManager;
            if (gm == null)
            {
                sb.AppendLine("  (unavailable)");
                return;
            }
            List<IGuild> memberships = gm.GetMemberships();
            if (memberships == null || memberships.Count == 0)
            {
                sb.AppendLine("  No guild memberships.");
                return;
            }
            for (int i = 0; i < memberships.Count; i++)
            {
                IGuild g = memberships[i];
                if (g == null || !g.IsMember())
                    continue;
                sb.AppendLine(string.Format("  {0} — {1} (rank {2}, rep {3})",
                    g.GetGuildName(), g.GetTitle(), g.Rank, g.GetReputation(pe)));
            }
        }

        void RefreshPrompt()
        {
            if (promptLabel == null)
                return;
            promptLabel.Text = ModernMenuStyle.GamepadPrompt(
                "LB/RB Tabs  ·  D-Pad Scroll  ·  B Close",
                "LB/RB Tabs  ·  B Close");
        }
    }
}
