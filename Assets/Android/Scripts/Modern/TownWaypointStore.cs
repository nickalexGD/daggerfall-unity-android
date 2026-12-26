// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Lightweight active town-building waypoint for classic HUDCompass + town map directory.
    /// Auto-clears when the player arrives (~10 m) or leaves the location.
    /// </summary>
    public class TownWaypointStore : MonoBehaviour
    {
        public static TownWaypointStore Instance { get; private set; }

        const float ArrivalMeters = 10f;

        bool hasWaypoint;
        int buildingKey;
        string buildingName = string.Empty;
        string buildingTypeLabel = string.Empty;
        Vector3 worldPosition;
        uint locationId;
        string locationName = string.Empty;

        public bool HasWaypoint { get { return hasWaypoint; } }
        public string BuildingName { get { return buildingName; } }
        public int BuildingKey { get { return buildingKey; } }

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        void Update()
        {
            if (!hasWaypoint || GameManager.Instance == null || GameManager.Instance.PlayerObject == null)
                return;

            // Leave location → clear
            if (GameManager.Instance.PlayerGPS != null)
            {
                if (!GameManager.Instance.PlayerGPS.IsPlayerInTown()
                    || (GameManager.Instance.PlayerGPS.HasCurrentLocation
                        && !string.IsNullOrEmpty(locationName)
                        && GameManager.Instance.PlayerGPS.CurrentLocation.Name != locationName))
                {
                    Clear(silent: true);
                    return;
                }
            }

            // Arrive within ~10 m → clear
            Vector3 delta = GameManager.Instance.PlayerObject.transform.position - worldPosition;
            delta.y = 0f;
            if (delta.magnitude <= ArrivalMeters)
            {
                DaggerfallUI.AddHUDText(string.Format("Arrived: {0}", buildingName));
                Clear(silent: true);
            }
        }

        public void SetWaypoint(BuildingSummary summary, string displayName, string typeLabel, Vector3 worldPos, uint locId, string locName)
        {
            hasWaypoint = true;
            buildingKey = summary.buildingKey;
            buildingName = string.IsNullOrEmpty(displayName) ? "Waypoint" : displayName;
            buildingTypeLabel = typeLabel ?? string.Empty;
            worldPosition = worldPos;
            locationId = locId;
            locationName = locName ?? string.Empty;
            DaggerfallUI.AddHUDText(string.Format("Waypoint: {0}", buildingName));
        }

        public void Clear(bool silent = false)
        {
            if (!hasWaypoint)
                return;
            hasWaypoint = false;
            buildingKey = 0;
            buildingName = string.Empty;
            buildingTypeLabel = string.Empty;
            worldPosition = Vector3.zero;
            locationId = 0;
            locationName = string.Empty;
            if (!silent)
                DaggerfallUI.AddHUDText("Town waypoint cleared.");
        }

        public bool TryGetWaypoint(out Vector3 worldPos, out string label, out float distanceMeters)
        {
            worldPos = worldPosition;
            label = buildingName;
            distanceMeters = 0f;
            if (!hasWaypoint)
                return false;

            if (GameManager.Instance != null && GameManager.Instance.PlayerObject != null)
            {
                Vector3 delta = worldPosition - GameManager.Instance.PlayerObject.transform.position;
                delta.y = 0f;
                distanceMeters = delta.magnitude;
            }
            return true;
        }
    }
}
