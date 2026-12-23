// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Ensures Addressables are packed into CI/player builds. Project setting
// m_BuildAddressablesWithPlayerBuild is already 1; this preprocess hardens
// that flag so game-ci/unity-builder always includes assets/aa/ in the APK.

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// NOTE: Do not use a namespace segment named "Editor" under DaggerfallWorkshop —
// it shadows UnityEditor.Editor and breaks existing DFU custom editors (CS0118).
namespace DaggerfallWorkshop.CI
{
    public class CIEnsureAddressablesBuilt : IPreprocessBuildWithReport
    {
        public int callbackOrder { get { return -50; } }

        public void OnPreprocessBuild(BuildReport report)
        {
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                Debug.LogWarning("[CIEnsureAddressablesBuilt] No AddressableAssetSettings found — skipping.");
                return;
            }

            // Build Addressables content together with the player build (enum value 1).
            if (settings.BuildAddressablesWithPlayerBuild !=
                AddressableAssetSettings.PlayerBuildOption.BuildWithPlayer)
            {
                settings.BuildAddressablesWithPlayerBuild =
                    AddressableAssetSettings.PlayerBuildOption.BuildWithPlayer;
                EditorUtility.SetDirty(settings);
                Debug.Log("[CIEnsureAddressablesBuilt] Forced BuildAddressablesWithPlayerBuild = BuildWithPlayer.");
            }
            else
            {
                Debug.Log("[CIEnsureAddressablesBuilt] Addressables already set to BuildWithPlayer.");
            }
        }
    }
}
#endif
