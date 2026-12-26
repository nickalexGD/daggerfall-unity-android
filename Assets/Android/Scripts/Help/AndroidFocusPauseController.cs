// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Opens the pause menu when Android Quick Settings / notification shade steals focus
    /// during active gameplay (no other UI open). Device builds only.
    /// </summary>
    public class AndroidFocusPauseController : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (Object.FindObjectOfType<AndroidFocusPauseController>() != null)
                return;
            var go = new GameObject("AndroidFocusPauseController");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<AndroidFocusPauseController>();
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus)
                return;

            try
            {
                if (GameManager.Instance == null)
                    return;
                if (GameManager.Instance.IsGamePaused)
                    return;
                if (GameManager.Instance.StateManager == null
                    || GameManager.Instance.StateManager.CurrentState != StateManager.StateTypes.Game)
                    return;
                if (DaggerfallUI.UIManager == null)
                    return;
                // WindowCount is stack depth excluding HUD — 0 means gameplay HUD only.
                if (DaggerfallUI.UIManager.WindowCount != 0)
                    return;
                if (!(DaggerfallUI.UIManager.TopWindow is DaggerfallHUD))
                    return;

                // Open pause options so the player sees the game is paused when dismissing the shade.
                DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiOpenPauseOptionsDialog);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[AndroidFocusPause] " + ex.Message);
            }
        }
#endif
    }
}
