// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.IO;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Launches the Android package installer for a downloaded APK via FileProvider.
    /// </summary>
    public static class AndroidApkInstaller
    {
        const string FileProviderAuthoritySuffix = ".fileprovider";
        const string CustomProviderClass = "net.dfworkshop.dfu.ApkFileProvider";

        /// <summary>
        /// Attempts to open the system installer for the given APK path.
        /// </summary>
        public static bool InstallApk(string apkPath, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(apkPath) || !File.Exists(apkPath))
            {
                error = "APK file not found.";
                return false;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                using (AndroidJavaObject context = activity.Call<AndroidJavaObject>("getApplicationContext"))
                {
                    // Android 8+ unknown sources permission — canRequestPackageInstalls lives on PackageManager, not Activity
                    if (GetSdkInt() >= 26)
                    {
                        bool canInstall = false;
                        using (AndroidJavaObject pm = context.Call<AndroidJavaObject>("getPackageManager"))
                        {
                            canInstall = pm.Call<bool>("canRequestPackageInstalls");
                        }

                        if (!canInstall)
                        {
                            OpenUnknownSourcesSettings(activity);
                            error = "Enable 'Install unknown apps' for Daggerfall Unity, then tap Install Downloaded APK.";
                            return false;
                        }
                    }

                    string authority = Application.identifier + FileProviderAuthoritySuffix;
                    AndroidJavaObject fileObj = new AndroidJavaObject("java.io.File", apkPath);
                    AndroidJavaObject contentUri = GetContentUri(context, authority, fileObj);
                    if (contentUri == null)
                    {
                        error = "Could not create content URI for APK.";
                        return false;
                    }

                    const int FLAG_GRANT_READ_URI_PERMISSION = 1;
                    const int FLAG_ACTIVITY_NEW_TASK = 0x10000000;

                    using (AndroidJavaObject intent = new AndroidJavaObject("android.content.Intent", "android.intent.action.VIEW"))
                    {
                        intent.Call<AndroidJavaObject>("setDataAndType", contentUri, "application/vnd.android.package-archive");
                        intent.Call<AndroidJavaObject>("addFlags", FLAG_GRANT_READ_URI_PERMISSION);
                        intent.Call<AndroidJavaObject>("addFlags", FLAG_ACTIVITY_NEW_TASK);
                        activity.Call("startActivity", intent);
                    }

                    return true;
                }
            }
            catch (Exception ex)
            {
                error = "Installer error: " + ex.Message;
                Debug.LogError("[AndroidApkInstaller] " + error);
                return false;
            }
#else
            error = "APK install is only available on Android devices.";
            Debug.Log("[AndroidApkInstaller] " + error + " Path=" + apkPath);
            return false;
#endif
        }

        /// <summary>
        /// Opens Android's "Install unknown apps" settings for this package (Android 8+).
        /// </summary>
        public static bool OpenUnknownSourcesSettings()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    return OpenUnknownSourcesSettings(activity);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[AndroidApkInstaller] OpenUnknownSourcesSettings: " + ex.Message);
                return false;
            }
#else
            return false;
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static bool OpenUnknownSourcesSettings(AndroidJavaObject activity)
        {
            using (AndroidJavaClass settings = new AndroidJavaClass("android.provider.Settings"))
            using (AndroidJavaObject uri = new AndroidJavaClass("android.net.Uri")
                .CallStatic<AndroidJavaObject>("parse", "package:" + Application.identifier))
            using (AndroidJavaObject intent = new AndroidJavaObject("android.content.Intent",
                settings.GetStatic<string>("ACTION_MANAGE_UNKNOWN_APP_SOURCES"), uri))
            {
                activity.Call("startActivity", intent);
            }
            return true;
        }

        static AndroidJavaObject GetContentUri(AndroidJavaObject context, string authority, AndroidJavaObject fileObj)
        {
            // Prefer our bundled provider (no androidx required)
            try
            {
                using (AndroidJavaClass provider = new AndroidJavaClass(CustomProviderClass))
                {
                    return provider.CallStatic<AndroidJavaObject>("getUriForFile", context, authority, fileObj);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AndroidApkInstaller] Custom provider failed: " + ex.Message);
            }

            // Fallbacks if a dependency happens to be present
            try
            {
                using (AndroidJavaClass fileProvider = new AndroidJavaClass("androidx.core.content.FileProvider"))
                {
                    return fileProvider.CallStatic<AndroidJavaObject>("getUriForFile", context, authority, fileObj);
                }
            }
            catch (Exception) { /* ignore */ }

            try
            {
                using (AndroidJavaClass fileProvider = new AndroidJavaClass("android.support.v4.content.FileProvider"))
                {
                    return fileProvider.CallStatic<AndroidJavaObject>("getUriForFile", context, authority, fileObj);
                }
            }
            catch (Exception) { /* ignore */ }

            return null;
        }

        static int GetSdkInt()
        {
            using (AndroidJavaClass version = new AndroidJavaClass("android.os.Build$VERSION"))
            {
                return version.GetStatic<int>("SDK_INT");
            }
        }
#endif
    }
}
