// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Physical town contract board — opens a location-scoped contract window on activate.
    /// </summary>
    public class TownContractBoard : MonoBehaviour, IPlayerActivable
    {
        public string OriginTown;
        public string OriginRegion;
        public int OriginMapId;

        public void Activate(RaycastHit hit)
        {
            if (DaggerfallUI.UIManager == null)
                return;

            string town = OriginTown;
            string region = OriginRegion;
            int mapId = OriginMapId;
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null
                    && GameManager.Instance.PlayerGPS.HasCurrentLocation)
                {
                    if (string.IsNullOrEmpty(town))
                        town = GameManager.Instance.PlayerGPS.CurrentLocation.Name;
                    if (string.IsNullOrEmpty(region))
                        region = GameManager.Instance.PlayerGPS.CurrentLocation.RegionName;
                    if (mapId == 0)
                        mapId = GameManager.Instance.PlayerGPS.CurrentMapID;
                }
            }
            catch { /* GPS mid-transition */ }

            DaggerfallUI.UIManager.PushWindow(new ModernContractBoardWindow(
                DaggerfallUI.UIManager, town, region, mapId));
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }
    }
}