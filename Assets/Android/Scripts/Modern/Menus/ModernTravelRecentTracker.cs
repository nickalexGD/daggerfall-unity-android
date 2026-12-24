// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>Records visited towns/locations into the travel Recent list.</summary>
    public class ModernTravelRecentTracker : MonoBehaviour
    {
        string lastKey = string.Empty;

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
            if (GameManager.Instance == null || GameManager.Instance.PlayerGPS == null)
                return;
            if (!GameManager.Instance.PlayerGPS.HasCurrentLocation)
                return;

            DFLocation loc = GameManager.Instance.PlayerGPS.CurrentLocation;
            string key = loc.MapTableData.MapId + "|" + loc.Name;
            if (key == lastKey)
                return;
            lastKey = key;
            ModernTravelDestStore.RecordRecent(loc.RegionName, loc.Name, loc.MapTableData.MapId);
        }

        void OnPostFastTravel()
        {
            // Force a re-sample next frame after arrival
            lastKey = string.Empty;
        }
    }
}
