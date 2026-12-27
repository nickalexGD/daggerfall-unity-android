// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Scans active DFU quest Clock timers and formats remaining-time warnings
    /// for Rest / Fast Travel / HUD badges.
    /// </summary>
    public static class QuestTimerSafetyHelper
    {
        public static readonly Color GoldWarm = new Color(0xC9 / 255f, 0xA4 / 255f, 0x5C / 255f, 1f);
        public static readonly Color Amber = new Color(0.95f, 0.7f, 0.2f, 1f);
        public static readonly Color Crimson = new Color(0.9f, 0.25f, 0.28f, 1f);

        public struct TimedQuestInfo
        {
            public ulong QuestUid;
            public string DisplayName;
            public int RemainingSeconds;
            public Clock Clock;
        }

        /// <summary>All running (enabled, unfinished) clocks across active quests.</summary>
        public static List<TimedQuestInfo> GetActiveTimedQuests()
        {
            var list = new List<TimedQuestInfo>(8);
            if (QuestMachine.Instance == null)
                return list;

            ulong[] uids = QuestMachine.Instance.GetAllActiveQuests();
            if (uids == null)
                return list;

            for (int i = 0; i < uids.Length; i++)
            {
                Quest quest = QuestMachine.Instance.GetQuest(uids[i]);
                if (quest == null)
                    continue;

                QuestResource[] clocks = quest.GetAllResources(typeof(Clock));
                if (clocks == null)
                    continue;

                int soonest = int.MaxValue;
                Clock soonestClock = null;
                for (int c = 0; c < clocks.Length; c++)
                {
                    Clock clock = clocks[c] as Clock;
                    if (clock == null || !clock.Enabled || clock.Finished)
                        continue;
                    if (clock.RemainingTimeInSeconds < soonest)
                    {
                        soonest = clock.RemainingTimeInSeconds;
                        soonestClock = clock;
                    }
                }

                if (soonestClock == null)
                    continue;

                list.Add(new TimedQuestInfo
                {
                    QuestUid = quest.UID,
                    DisplayName = ResolveQuestName(quest),
                    RemainingSeconds = soonest,
                    Clock = soonestClock
                });
            }

            return list;
        }

        /// <summary>Soonest running clock that would expire within plannedSeconds, or null.</summary>
        public static bool TryGetExpiringQuest(int plannedSeconds, out TimedQuestInfo info)
        {
            info = default(TimedQuestInfo);
            if (plannedSeconds <= 0)
                return false;

            List<TimedQuestInfo> timed = GetActiveTimedQuests();
            int best = int.MaxValue;
            bool found = false;
            for (int i = 0; i < timed.Count; i++)
            {
                if (timed[i].RemainingSeconds <= plannedSeconds && timed[i].RemainingSeconds < best)
                {
                    best = timed[i].RemainingSeconds;
                    info = timed[i];
                    found = true;
                }
            }
            return found;
        }

        public static bool TryGetTimedQuest(ulong questUid, out TimedQuestInfo info)
        {
            info = default(TimedQuestInfo);
            List<TimedQuestInfo> timed = GetActiveTimedQuests();
            for (int i = 0; i < timed.Count; i++)
            {
                if (timed[i].QuestUid == questUid)
                {
                    info = timed[i];
                    return true;
                }
            }
            return false;
        }

        public static string ResolveQuestName(Quest quest)
        {
            if (quest == null)
                return "Quest";
            if (!string.IsNullOrEmpty(quest.DisplayName))
                return quest.DisplayName;
            if (QuestMachine.Instance != null)
            {
                string localized = QuestMachine.Instance.GetLocalizedQuestDisplayName(quest.QuestName);
                if (!string.IsNullOrEmpty(localized))
                    return localized;
            }
            return string.IsNullOrEmpty(quest.QuestName) ? "Quest" : quest.QuestName;
        }

        /// <summary>
        /// True when a running clock has a meaningful positive remaining time.
        /// Unset / zero / broken clocks should not surface as "Time: … left".
        /// </summary>
        public static bool HasMeaningfulRemaining(int remainingSeconds)
        {
            return remainingSeconds > 0 && remainingSeconds < int.MaxValue / 4;
        }

        public static string FormatCompactRemaining(int remainingSeconds)
        {
            if (!HasMeaningfulRemaining(remainingSeconds))
                return "No time limit";
            if (remainingSeconds < DaggerfallDateTime.SecondsPerDay)
            {
                int hours = Mathf.Max(1, Mathf.CeilToInt(remainingSeconds / (float)DaggerfallDateTime.SecondsPerHour));
                return string.Format("{0}h left", hours);
            }
            int days = Mathf.Max(1, Mathf.CeilToInt(remainingSeconds / (float)DaggerfallDateTime.SecondsPerDay));
            return string.Format("{0}d left", days);
        }

        public static string FormatFriendlyRemaining(int remainingSeconds)
        {
            if (!HasMeaningfulRemaining(remainingSeconds))
                return "No time limit";
            if (remainingSeconds < DaggerfallDateTime.SecondsPerHour)
            {
                int mins = Mathf.Max(1, Mathf.CeilToInt(remainingSeconds / (float)DaggerfallDateTime.SecondsPerMinute));
                return string.Format("{0}m left", mins);
            }
            if (remainingSeconds < DaggerfallDateTime.SecondsPerDay)
            {
                int hours = Mathf.Max(1, Mathf.CeilToInt(remainingSeconds / (float)DaggerfallDateTime.SecondsPerHour));
                return string.Format("{0}h left", hours);
            }
            int days = Mathf.Max(1, Mathf.CeilToInt(remainingSeconds / (float)DaggerfallDateTime.SecondsPerDay));
            return string.Format("{0}d left", days);
        }

        public static Color ColorForRemaining(int remainingSeconds)
        {
            if (remainingSeconds < DaggerfallDateTime.SecondsPerDay)
                return Crimson;
            if (remainingSeconds < 2 * DaggerfallDateTime.SecondsPerDay)
                return Amber;
            return GoldWarm;
        }

        public static string BuildRestWarning(int restHours, TimedQuestInfo info)
        {
            return string.Format(
                "Warning: Resting {0}h will expire [{1}] ({2})",
                restHours,
                Truncate(info.DisplayName, 28),
                FormatFriendlyRemaining(info.RemainingSeconds));
        }

        public static string BuildTravelWarning(int travelDays, TimedQuestInfo info)
        {
            return string.Format(
                "Warning: {0}-day trip will expire [{1}] ({2})",
                Mathf.Max(1, travelDays),
                Truncate(info.DisplayName, 24),
                FormatFriendlyRemaining(info.RemainingSeconds));
        }

        public static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s))
                return string.Empty;
            s = s.Replace('\n', ' ').Replace('\r', ' ');
            return s.Length <= max ? s : s.Substring(0, max - 1) + "…";
        }
    }
}
