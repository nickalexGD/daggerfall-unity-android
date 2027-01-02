// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.IO;
using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Small JSON files stored inside an individual DFU save folder so modern systems are isolated per save.
    /// Only valid from SaveLoadManager OnSave / OnLoad handlers, which know the folder being processed.
    /// </summary>
    public static class ModernSaveSidecar
    {
        public static void Write(string fileName, string json)
        {
            string folder = SaveLoadManager.ActiveSaveFolder;
            if (string.IsNullOrEmpty(folder))
                return;
            try
            {
                File.WriteAllText(Path.Combine(folder, fileName), json);
            }
            catch (Exception ex)
            {
                Debug.LogWarningFormat("ModernSaveSidecar failed to write {0}: {1}", fileName, ex.Message);
            }
        }

        /// <summary>Returns null when this save has no such file (saves made before sidecars existed).</summary>
        public static string Read(string fileName)
        {
            string folder = SaveLoadManager.ActiveSaveFolder;
            if (string.IsNullOrEmpty(folder))
                return null;
            try
            {
                string path = Path.Combine(folder, fileName);
                return File.Exists(path) ? File.ReadAllText(path) : null;
            }
            catch (Exception ex)
            {
                Debug.LogWarningFormat("ModernSaveSidecar failed to read {0}: {1}", fileName, ex.Message);
                return null;
            }
        }
    }
}
