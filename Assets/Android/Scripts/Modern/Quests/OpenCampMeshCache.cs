// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using DaggerfallWorkshop;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Camp-only shared Unity Mesh cache gate. While active, <see cref="MeshReader.GetMesh"/>
    /// reuses cached Mesh assets by model id instead of allocating a new Mesh per instance.
    /// </summary>
    public static class OpenCampMeshCache
    {
        static int nestDepth;

        public static bool IsActive { get { return nestDepth > 0; } }

        public static void BeginCampSpawn()
        {
            nestDepth++;
            MeshReader.PreferSharedMeshCache = true;
        }

        public static void EndCampSpawn()
        {
            if (nestDepth > 0)
                nestDepth--;
            if (nestDepth == 0)
                MeshReader.PreferSharedMeshCache = false;
        }

        public static void Clear()
        {
            nestDepth = 0;
            MeshReader.PreferSharedMeshCache = false;
            MeshReader.ClearSharedMeshCache();
        }
    }
}
