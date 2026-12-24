// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// PlayerPrefs-backed toggles for Modern Feel (haptics + UI/ambient audio).
    /// Defaults ON. Independent of SettingsManager INI so parallel menu PRs stay clean.
    /// </summary>
    public static class ModernFeelSettings
    {
        public const string PrefsHaptics = "dfu_modern_feel_haptics";
        public const string PrefsModernAudio = "dfu_modern_feel_audio";

        public static bool EnableHaptics
        {
            get { return PlayerPrefs.GetInt(PrefsHaptics, 1) != 0; }
            set
            {
                PlayerPrefs.SetInt(PrefsHaptics, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static bool EnableModernAudio
        {
            get { return PlayerPrefs.GetInt(PrefsModernAudio, 1) != 0; }
            set
            {
                PlayerPrefs.SetInt(PrefsModernAudio, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }
    }
}
