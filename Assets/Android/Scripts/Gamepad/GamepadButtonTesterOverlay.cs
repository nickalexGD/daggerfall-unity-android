// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Optional on-screen readout of live Xbox / 8BitDo gamepad state for verification on Android.
    /// Enabled via Settings → Gamepad Button Tester.
    /// </summary>
    public class GamepadButtonTesterOverlay : MonoBehaviour
    {
        static GamepadButtonTesterOverlay instance;
        GUIStyle style;
        Texture2D bg;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (instance != null)
                return;
            GameObject go = new GameObject("GamepadButtonTesterOverlay");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<GamepadButtonTesterOverlay>();
        }

        void EnsureStyle()
        {
            if (style != null)
                return;
            style = new GUIStyle(GUI.skin.box);
            style.alignment = TextAnchor.UpperLeft;
            style.fontSize = Mathf.Max(14, Screen.height / 45);
            style.normal.textColor = Color.white;
            style.padding = new RectOffset(8, 8, 8, 8);
            bg = new Texture2D(1, 1);
            bg.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.65f));
            bg.Apply();
            style.normal.background = bg;
        }

        void OnGUI()
        {
            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.GamepadButtonTester)
                return;

            EnsureStyle();
            string text = AndroidXboxGamepadAdapter.GetLiveTesterText();
            float width = Mathf.Min(Screen.width * 0.42f, 420f);
            float height = Mathf.Min(Screen.height * 0.35f, 280f);
            GUI.Box(new Rect(12f, 12f, width, height), text, style);
        }

        void OnDestroy()
        {
            if (bg != null)
                Destroy(bg);
        }
    }
}
