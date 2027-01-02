// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

namespace DaggerfallWorkshop.Game
{
    /// <summary>Decides when the HUD tracker may choose a quest on the player's behalf.</summary>
    public static class QuestTrackerPolicy
    {
        /// <summary>
        /// Auto-pin only fills an empty tracker the player has not deliberately cleared.
        /// Explicitly tracking a quest resets <paramref name="playerUntracked"/>.
        /// </summary>
        public static bool ShouldAutoPin(bool hasActivePin, bool playerUntracked)
        {
            return !hasActivePin && !playerUntracked;
        }
    }
}
