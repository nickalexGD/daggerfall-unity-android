// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Questing;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Stores the currently pinned / tracked quest for HUD + compass.
    /// </summary>
    public class QuestPinStore : MonoBehaviour
    {
        public static QuestPinStore Instance { get; private set; }

        ulong pinnedQuestUid;
        string pinnedTitle = string.Empty;
        string pinnedBody = string.Empty;
        string destLocationName = string.Empty;
        string destRegionName = string.Empty;
        Vector3 destWorldHint;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public bool HasPinnedQuest
        {
            get { return pinnedQuestUid != 0; }
        }

        public bool IsPinnedQuest(ulong questUid)
        {
            return pinnedQuestUid != 0 && pinnedQuestUid == questUid;
        }

        public void PinQuest(Quest quest, Message logMessage, Place place)
        {
            if (quest == null)
            {
                Clear();
                return;
            }

            pinnedQuestUid = quest.UID;
            pinnedTitle = quest.DisplayName;
            if (string.IsNullOrEmpty(pinnedTitle))
                pinnedTitle = quest.QuestName;

            pinnedBody = "Active objective";
            if (logMessage != null)
            {
                var tokens = logMessage.GetTextTokens();
                if (tokens != null && tokens.Length > 0)
                {
                    System.Text.StringBuilder sb = new System.Text.StringBuilder();
                    for (int i = 0; i < tokens.Length && i < 8; i++)
                    {
                        if (!string.IsNullOrEmpty(tokens[i].text))
                        {
                            if (sb.Length > 0) sb.Append(' ');
                            sb.Append(tokens[i].text);
                        }
                    }
                    if (sb.Length > 0)
                        pinnedBody = sb.ToString();
                }
            }

            if (place != null && !string.IsNullOrEmpty(place.SiteDetails.locationName))
            {
                destLocationName = place.SiteDetails.locationName;
                destRegionName = place.SiteDetails.regionName;
                destWorldHint = Vector3.zero;
            }
            else
            {
                destLocationName = string.Empty;
                destRegionName = string.Empty;
            }

            DaggerfallUI.AddHUDText("Quest pinned: " + pinnedTitle);
        }

        public void Clear()
        {
            pinnedQuestUid = 0;
            pinnedTitle = string.Empty;
            pinnedBody = string.Empty;
            destLocationName = string.Empty;
            destRegionName = string.Empty;
        }

        public bool TryGetPinnedText(out string title, out string body)
        {
            title = pinnedTitle;
            body = pinnedBody;
            if (pinnedQuestUid == 0)
                return false;

            // Drop pin if quest finished
            Quest q = QuestMachine.Instance != null ? QuestMachine.Instance.GetQuest(pinnedQuestUid) : null;
            if (q == null || q.QuestBreak)
            {
                Clear();
                return false;
            }
            return true;
        }

        public bool TryGetPinnedDestination(out Vector3 worldPos, out string label)
        {
            worldPos = Vector3.zero;
            label = "!";
            if (pinnedQuestUid == 0 || string.IsNullOrEmpty(destLocationName))
                return false;

            // Same location: prefer current quest marker origin
            DaggerfallWorkshop.QuestMarker marker;
            Vector3 buildingOrigin;
            if (QuestMachine.Instance != null
                && QuestMachine.Instance.GetCurrentLocationQuestMarker(out marker, out buildingOrigin)
                && buildingOrigin.sqrMagnitude > 0.01f)
            {
                worldPos = buildingOrigin;
                label = "!";
                return true;
            }

            // Different location — approximate by map pixel if player GPS knows the place
            if (GameManager.Instance.PlayerGPS != null
                && GameManager.Instance.PlayerGPS.HasCurrentLocation
                && GameManager.Instance.PlayerGPS.CurrentLocation.Name == destLocationName)
            {
                worldPos = GameManager.Instance.PlayerObject.transform.position + GameManager.Instance.MainCamera.transform.forward * 20f;
                label = "!";
                return true;
            }

            // Point toward general travel direction using map coords when available
            label = "→";
            return false;
        }

        public void ShowOnMap()
        {
            if (string.IsNullOrEmpty(destLocationName))
            {
                DaggerfallUI.AddHUDText("No destination to show on map.");
                return;
            }

            // Open travel map; user can Find location. If we have a Place, journal path already supports GotoPlace.
            DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiOpenTravelMapWindow);
            DaggerfallUI.AddHUDText(string.Format("Find: {0}", destLocationName));
        }
    }
}
