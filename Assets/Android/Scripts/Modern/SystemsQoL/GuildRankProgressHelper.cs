// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Computes exact guild promotion status from DFU Guild / IGuild APIs
    /// (skill thresholds, reputation, 28-day cooldown).
    /// </summary>
    public static class GuildRankProgressHelper
    {
        public const int PromotionCooldownDays = 28;

        public struct SkillCheck
        {
            public DFCareer.Skills Skill;
            public int Current;
            public int Required;
            public bool Met;
        }

        public struct RankProgress
        {
            public string GuildName;
            public int CurrentRank;
            public string CurrentTitle;
            public bool IsMaxRank;
            public int NextRank;
            public string NextTitle;
            public int Reputation;
            public int ReputationRequired;
            public bool ReputationMet;
            public SkillCheck Primary;
            public SkillCheck Secondary;
            public bool SkillsMet;
            public int CooldownDaysRemaining;
            public bool CooldownReady;
            public bool ReadyForPromotion;
        }

        public static List<RankProgress> GetAllMembershipProgress(PlayerEntity pe)
        {
            var list = new List<RankProgress>(6);
            if (pe == null || GameManager.Instance == null || GameManager.Instance.GuildManager == null)
                return list;

            List<IGuild> memberships = GameManager.Instance.GuildManager.GetMemberships();
            if (memberships == null)
                return list;

            for (int i = 0; i < memberships.Count; i++)
            {
                IGuild g = memberships[i];
                if (g == null || !g.IsMember())
                    continue;
                list.Add(Evaluate(g, pe));
            }
            return list;
        }

        public static RankProgress Evaluate(IGuild guild, PlayerEntity pe)
        {
            var result = new RankProgress
            {
                GuildName = guild != null ? guild.GetGuildName() : "Guild",
                CurrentRank = guild != null ? guild.Rank : -1,
                CurrentTitle = guild != null ? guild.GetTitle() : string.Empty,
                Reputation = guild != null && pe != null ? guild.GetReputation(pe) : 0
            };

            if (guild == null || pe == null || !guild.IsMember())
                return result;

            string[] titles = guild.RankTitles;
            int maxRank = titles != null ? titles.Length - 1 : Guild.rankReqReputation.Length - 1;
            if (result.CurrentRank >= maxRank)
            {
                result.IsMaxRank = true;
                result.NextRank = result.CurrentRank;
                result.NextTitle = result.CurrentTitle;
                result.CooldownReady = true;
                result.SkillsMet = true;
                result.ReputationMet = true;
                return result;
            }

            result.NextRank = result.CurrentRank + 1;
            result.NextTitle = (titles != null && result.NextRank < titles.Length)
                ? titles[result.NextRank]
                : string.Format("Rank {0}", result.NextRank);

            int reqIndex = Mathf.Clamp(result.NextRank, 0, Guild.rankReqReputation.Length - 1);
            result.ReputationRequired = Guild.rankReqReputation[reqIndex];
            result.ReputationMet = result.Reputation >= result.ReputationRequired;

            int highReq = Guild.rankReqSkillHigh[reqIndex];
            int lowReq = Guild.rankReqSkillLow[reqIndex];
            EvaluateSkillChecks(guild, pe, highReq, lowReq, out result.Primary, out result.Secondary, out result.SkillsMet);

            result.CooldownDaysRemaining = GetCooldownDaysRemaining(guild);
            result.CooldownReady = result.CooldownDaysRemaining <= 0;
            result.ReadyForPromotion = result.ReputationMet && result.SkillsMet && result.CooldownReady && !result.IsMaxRank;
            return result;
        }

        static void EvaluateSkillChecks(
            IGuild guild,
            PlayerEntity pe,
            int highReq,
            int lowReq,
            out SkillCheck primary,
            out SkillCheck secondary,
            out bool skillsMet)
        {
            primary = new SkillCheck { Skill = DFCareer.Skills.None, Required = highReq };
            secondary = new SkillCheck { Skill = DFCareer.Skills.None, Required = lowReq };
            skillsMet = false;

            List<DFCareer.Skills> guildSkills = guild.GuildSkills;
            if (guildSkills == null || guildSkills.Count == 0)
                return;

            // Rank by permanent skill value descending.
            var ranked = new List<KeyValuePair<DFCareer.Skills, int>>(guildSkills.Count);
            for (int i = 0; i < guildSkills.Count; i++)
            {
                DFCareer.Skills sk = guildSkills[i];
                ranked.Add(new KeyValuePair<DFCareer.Skills, int>(sk, pe.Skills.GetPermanentSkillValue(sk)));
            }
            ranked.Sort((a, b) => b.Value.CompareTo(a.Value));

            primary.Skill = ranked[0].Key;
            primary.Current = ranked[0].Value;
            primary.Required = highReq;
            primary.Met = primary.Current >= highReq;

            if (ranked.Count > 1)
            {
                secondary.Skill = ranked[1].Key;
                secondary.Current = ranked[1].Value;
            }
            else
            {
                secondary.Skill = ranked[0].Key;
                secondary.Current = ranked[0].Value;
            }
            secondary.Required = lowReq;
            secondary.Met = secondary.Current >= lowReq;

            // Mirror Guild.CalculateNumHighLowSkills: need ≥1 high and high+low ≥ 2.
            int high = 0, low = 0;
            for (int i = 0; i < ranked.Count; i++)
            {
                int v = ranked[i].Value;
                if (v >= highReq) high++;
                else if (v >= lowReq) low++;
            }
            skillsMet = high >= 1 && (high + low) >= 2;
        }

        public static int GetCooldownDaysRemaining(IGuild guild)
        {
            if (guild == null)
                return 0;
            GuildMembership_v1 data = guild.GetGuildData();
            int lastChange = data != null ? data.lastRankChange : 0;
            int today = Guild.CalculateDaySinceZero(DaggerfallUnity.Instance.WorldTime.Now);
            int readyDay = lastChange + PromotionCooldownDays;
            return Mathf.Max(0, readyDay - today);
        }

        public static string FormatCompactStrip(RankProgress p)
        {
            if (p.IsMaxRank)
                return string.Format("{0} — Rank {1} {2} (MAX)", p.GuildName, p.CurrentRank, p.CurrentTitle);

            if (p.ReadyForPromotion)
                return string.Format("{0} — Rank {1} {2} → {3}: Ready for promotion!",
                    p.GuildName, p.CurrentRank, p.CurrentTitle, p.NextTitle);

            var gaps = new List<string>(4);
            if (!p.Primary.Met)
                gaps.Add(string.Format("{0} {1}/{2}", p.Primary.Skill, p.Primary.Current, p.Primary.Required));
            if (!p.Secondary.Met)
                gaps.Add(string.Format("{0} {1}/{2}", p.Secondary.Skill, p.Secondary.Current, p.Secondary.Required));
            if (!p.ReputationMet)
                gaps.Add(string.Format("Rep {0}/{1}", p.Reputation, p.ReputationRequired));
            if (!p.CooldownReady)
                gaps.Add(string.Format("{0}d cooldown", p.CooldownDaysRemaining));

            return string.Format("Rank {0} {1} → {2}: {3}",
                p.CurrentRank, p.CurrentTitle, p.NextTitle,
                gaps.Count > 0 ? string.Join(", ", gaps.ToArray()) : "checking…");
        }

        public static void AppendDetailed(StringBuilder sb, RankProgress p)
        {
            if (p.IsMaxRank)
            {
                sb.AppendLine(string.Format("  {0}", p.GuildName));
                sb.AppendLine(string.Format("    Rank {0} — {1} (MAX)", p.CurrentRank, p.CurrentTitle));
                return;
            }

            sb.AppendLine(string.Format("  {0}", p.GuildName));
            sb.AppendLine(string.Format("    Rank {0} — {1}", p.CurrentRank, p.CurrentTitle));
            sb.AppendLine(string.Format("    Next: Rank {0} — {1}", p.NextRank, p.NextTitle));
            sb.AppendLine(FormatCheckLine("Primary", p.Primary));
            sb.AppendLine(FormatCheckLine("Secondary", p.Secondary));
            sb.AppendLine(string.Format("    Rep: {0}/{1} {2}",
                p.Reputation, p.ReputationRequired, p.ReputationMet ? "✓" : "✗"));
            if (p.CooldownReady)
                sb.AppendLine("    Cooldown: Ready");
            else
                sb.AppendLine(string.Format("    Cooldown: {0}d remaining", p.CooldownDaysRemaining));

            if (p.ReadyForPromotion)
                sb.AppendLine("    ★ Ready for promotion!");
        }

        static string FormatCheckLine(string label, SkillCheck check)
        {
            string mark = check.Met ? "✓" : "✗";
            string skill = check.Skill == DFCareer.Skills.None ? "?" : check.Skill.ToString();
            return string.Format("    {0}: {1} {2}/{3} {4}", label, skill, check.Current, check.Required, mark);
        }
    }
}
