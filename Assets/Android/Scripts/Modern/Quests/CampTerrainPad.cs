// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Flattens a soft-blended heightmap pad under an open camp, snapshots the original
    /// heights, and restores them cleanly on despawn so sloped wilderness never floats
    /// walls / crates / decks or leaves a permanent scar.
    /// </summary>
    public static class CampTerrainPad
    {
        const float BlendRingMeters = 6f;
        const float MinPadRadiusMeters = 8f;

        static Terrain activeTerrain;
        static int baseX;
        static int baseY;
        static int width;
        static int height;
        static float[,] savedHeights;
        static bool hasSnapshot;

        public static bool HasActivePad { get { return hasSnapshot; } }

        /// <summary>
        /// Snapshot + flatten/blend a circular pad around <paramref name="worldCenter"/>.
        /// Restores any previous pad first.
        /// </summary>
        public static bool Apply(Vector3 worldCenter, float campRadiusMeters)
        {
            Restore();

            Terrain terrain = FindTerrain(worldCenter);
            if (terrain == null || terrain.terrainData == null)
                return false;

            TerrainData data = terrain.terrainData;
            int res = data.heightmapResolution;
            Vector3 tpos = terrain.transform.position;
            Vector3 size = data.size;
            if (size.x < 1f || size.z < 1f || res < 2)
                return false;

            float padRadius = Mathf.Max(MinPadRadiusMeters, campRadiusMeters + 2f);
            float outerRadius = padRadius + BlendRingMeters;

            // Heightmap indices (Unity: x → world Z, y → world X).
            float nx0 = (worldCenter.x - outerRadius - tpos.x) / size.x;
            float nx1 = (worldCenter.x + outerRadius - tpos.x) / size.x;
            float nz0 = (worldCenter.z - outerRadius - tpos.z) / size.z;
            float nz1 = (worldCenter.z + outerRadius - tpos.z) / size.z;

            int ix0 = Mathf.Clamp(Mathf.FloorToInt(nx0 * (res - 1)), 0, res - 1);
            int ix1 = Mathf.Clamp(Mathf.CeilToInt(nx1 * (res - 1)), 0, res - 1);
            int iz0 = Mathf.Clamp(Mathf.FloorToInt(nz0 * (res - 1)), 0, res - 1);
            int iz1 = Mathf.Clamp(Mathf.CeilToInt(nz1 * (res - 1)), 0, res - 1);

            // Swap to heightmap x/y (x tracks world Z, y tracks world X).
            int hy0 = ix0;
            int hy1 = ix1;
            int hx0 = iz0;
            int hx1 = iz1;
            if (hx1 < hx0 || hy1 < hy0)
                return false;

            int w = hx1 - hx0 + 1;
            int h = hy1 - hy0 + 1;
            if (w < 2 || h < 2)
                return false;

            float[,] original = data.GetHeights(hx0, hy0, w, h);
            float[,] modified = new float[h, w];

            // Target height = average of interior samples (normalized 0–1).
            float sum = 0f;
            int count = 0;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float worldX = tpos.x + ((hy0 + y) / (float)(res - 1)) * size.x;
                    float worldZ = tpos.z + ((hx0 + x) / (float)(res - 1)) * size.z;
                    float dx = worldX - worldCenter.x;
                    float dz = worldZ - worldCenter.z;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);
                    if (dist <= padRadius)
                    {
                        sum += original[y, x];
                        count++;
                    }
                }
            }
            float target = count > 0 ? sum / count : original[h / 2, w / 2];

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float worldX = tpos.x + ((hy0 + y) / (float)(res - 1)) * size.x;
                    float worldZ = tpos.z + ((hx0 + x) / (float)(res - 1)) * size.z;
                    float dx = worldX - worldCenter.x;
                    float dz = worldZ - worldCenter.z;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);
                    float src = original[y, x];
                    if (dist <= padRadius)
                    {
                        modified[y, x] = target;
                    }
                    else if (dist >= outerRadius)
                    {
                        modified[y, x] = src;
                    }
                    else
                    {
                        float t = 1f - Mathf.InverseLerp(padRadius, outerRadius, dist);
                        // Smoothstep blend so the pad rim does not cliff.
                        t = t * t * (3f - 2f * t);
                        modified[y, x] = Mathf.Lerp(src, target, t);
                    }
                }
            }

            data.SetHeights(hx0, hy0, modified);

            activeTerrain = terrain;
            baseX = hx0;
            baseY = hy0;
            width = w;
            height = h;
            savedHeights = original;
            hasSnapshot = true;
            return true;
        }

        /// <summary>Restore the previously snapshotted heightmap patch, if any.</summary>
        public static void Restore()
        {
            if (!hasSnapshot)
                return;

            try
            {
                if (activeTerrain != null
                    && activeTerrain.terrainData != null
                    && savedHeights != null
                    && savedHeights.GetLength(0) == height
                    && savedHeights.GetLength(1) == width)
                {
                    activeTerrain.terrainData.SetHeights(baseX, baseY, savedHeights);
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("CampTerrainPad.Restore failed: " + ex.Message);
            }

            activeTerrain = null;
            savedHeights = null;
            baseX = baseY = width = height = 0;
            hasSnapshot = false;
        }

        static Terrain FindTerrain(Vector3 worldCenter)
        {
            Terrain active = Terrain.activeTerrain;
            if (active != null && active.terrainData != null)
                return active;

            Terrain[] terrains = Terrain.activeTerrains;
            if (terrains == null || terrains.Length == 0)
                return null;

            Terrain best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < terrains.Length; i++)
            {
                Terrain t = terrains[i];
                if (t == null || t.terrainData == null)
                    continue;
                Vector3 pos = t.transform.position;
                Vector3 size = t.terrainData.size;
                Vector3 center = pos + new Vector3(size.x * 0.5f, 0f, size.z * 0.5f);
                float dx = center.x - worldCenter.x;
                float dz = center.z - worldCenter.z;
                float d = dx * dx + dz * dz;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = t;
                }
            }
            return best;
        }
    }
}
