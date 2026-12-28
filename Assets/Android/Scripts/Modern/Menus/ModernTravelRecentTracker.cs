// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Records visited towns/locations into the travel Recent list — only after a real
    /// arrival (fast travel / walking into a new location), never the initial save-load sample.
    /// </summary>
    public class ModernTravelRecentTracker : MonoBehaviour
    {
        string lastKey = string.Empty;
        bool primed;
        string boundCharacter = string.Empty;

        void OnEnable()
        {
            DaggerfallTravelPopUp.OnPostFastTravel += OnPostFastTravel;
        }

        void OnDisable()
        {
            DaggerfallTravelPopUp.OnPostFastTravel -= OnPostFastTravel;
        }

        void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return;

            // Character / New Game / Playtest Lab switch — reset priming and clear stale slate.
            string character = GameManager.Instance.PlayerEntity.Name ?? string.Empty;
            if (!string.Equals(character, boundCharacter, System.StringComparison.Ordinal))
            {
                boundCharacter = character;
                lastKey = string.Empty;
                primed = false;
            }

            if (GameManager.Instance.PlayerGPS == null)
                return;
            if (!GameManager.Instance.PlayerGPS.HasCurrentLocation)
                return;

            DFLocation loc = GameManager.Instance.PlayerGPS.CurrentLocation;
            string key = loc.MapTableData.MapId + "|" + loc.Name;

            // First observation after load/spawn: remember without recording (avoids seeding
            // Recent from a save's current cell or prior-session leftovers).
            if (!primed)
            {
                lastKey = key;
                primed = true;
                return;
            }

            if (key == lastKey)
                return;
            lastKey = key;
            ModernTravelDestStore.RecordRecent(loc.RegionName, loc.Name, loc.MapTableData.MapId);
        }

        void OnPostFastTravel()
        {
            // Force a re-sample next frame after arrival so the destination is recorded.
            lastKey = string.Empty;
            primed = true;
        }
    }
}
