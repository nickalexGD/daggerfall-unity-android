// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Throttled AutoSave on dungeon enter/exit, fast travel, and rest finish.
    /// </summary>
    public class SmartAutoSaveController : MonoBehaviour
    {
        public const string AutoSaveName = "AutoSave";
        public const float MinSecondsBetweenSaves = 45f;

        public static SmartAutoSaveController Instance { get; private set; }

        float lastSaveRealtime = -999f;

        void Awake()
        {
            Instance = this;
            PlayerEnterExit.OnTransitionDungeonInterior += OnDungeonEnter;
            PlayerEnterExit.OnTransitionDungeonExterior += OnDungeonExit;
            DaggerfallTravelPopUp.OnPostFastTravel += OnFastTravel;
            DaggerfallRestWindow.OnRestFinished += OnRestFinished;
        }

        void OnDestroy()
        {
            PlayerEnterExit.OnTransitionDungeonInterior -= OnDungeonEnter;
            PlayerEnterExit.OnTransitionDungeonExterior -= OnDungeonExit;
            DaggerfallTravelPopUp.OnPostFastTravel -= OnFastTravel;
            DaggerfallRestWindow.OnRestFinished -= OnRestFinished;
            if (Instance == this)
                Instance = null;
        }

        void OnDungeonEnter(PlayerEnterExit.TransitionEventArgs args)
        {
            TryAutoSave("Entered dungeon");
        }

        void OnDungeonExit(PlayerEnterExit.TransitionEventArgs args)
        {
            TryAutoSave("Exited dungeon");
        }

        void OnFastTravel()
        {
            TryAutoSave("Fast travel");
        }

        void OnRestFinished()
        {
            TryAutoSave("Rest finished");
        }

        void TryAutoSave(string reason)
        {
            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableSmartAutoSave)
                return;
            if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return;
            if (GameManager.Instance.SaveLoadManager == null || !GameManager.Instance.SaveLoadManager.IsReady())
                return;
            if (Time.realtimeSinceStartup - lastSaveRealtime < MinSecondsBetweenSaves)
                return;

            string character = GameManager.Instance.PlayerEntity.Name;
            if (string.IsNullOrEmpty(character))
                return;

            lastSaveRealtime = Time.realtimeSinceStartup;
            try
            {
                GameManager.Instance.SaveLoadManager.Save(character, AutoSaveName);
                // Silent autosave — yellow HUD reserved for critical messages only

            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("SmartAutoSave failed: " + ex.Message);
            }
        }
    }
}
