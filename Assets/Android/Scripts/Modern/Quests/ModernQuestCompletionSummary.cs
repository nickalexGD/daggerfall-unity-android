// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using System.Text;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Snapshot of a custom story quest ending for the Quest Completed overlay and Chronicle.
    /// ASCII-only strings for DaggerfallFont compatibility.
    /// </summary>
    public sealed class ModernQuestCompletionSummary
    {
        public string QuestTitle = string.Empty;
        public string EndingText = string.Empty;
        public int GoldGranted;
        public readonly List<string> ItemNames = new List<string>();
        public string WorldTitle = string.Empty;
        public readonly List<string> ReputationLines = new List<string>();

        /// <summary>
        /// Compact outcome lines (each prefixed with "- "), joined by newlines for save storage
        /// and Chronicle paragraph splitting.
        /// </summary>
        public string BuildOutcomeSummary()
        {
            var sb = new StringBuilder(128);
            AppendOutcomeLines(sb, "\n");
            return sb.ToString();
        }

        public void AppendOutcomeLines(StringBuilder sb, string separator)
        {
            if (sb == null)
                return;
            bool first = true;
            if (GoldGranted > 0)
            {
                AppendLine(sb, separator, ref first, "- Gold: +" + GoldGranted + " gold");
            }
            for (int i = 0; i < ItemNames.Count; i++)
            {
                if (string.IsNullOrEmpty(ItemNames[i]))
                    continue;
                AppendLine(sb, separator, ref first, "- Item: " + ItemNames[i]);
            }
            if (!string.IsNullOrEmpty(WorldTitle))
                AppendLine(sb, separator, ref first, "- Title Earned: " + WorldTitle);
            for (int i = 0; i < ReputationLines.Count; i++)
            {
                if (string.IsNullOrEmpty(ReputationLines[i]))
                    continue;
                AppendLine(sb, separator, ref first, ReputationLines[i]);
            }
        }

        static void AppendLine(StringBuilder sb, string separator, ref bool first, string line)
        {
            if (!first && !string.IsNullOrEmpty(separator))
                sb.Append(separator);
            sb.Append(line);
            first = false;
        }

        public bool HasOutcomeLines()
        {
            return GoldGranted > 0
                || ItemNames.Count > 0
                || !string.IsNullOrEmpty(WorldTitle)
                || ReputationLines.Count > 0;
        }
    }
}
