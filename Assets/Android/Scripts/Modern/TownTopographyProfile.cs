// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using DaggerfallConnect;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Deterministic per-location terrace elevation profile for RMB blocks.
    /// Seeded from MapId / world coords so the same town always nests the same way.
    /// </summary>
    public sealed class TownTopographyProfile
    {
        public const float MaxUnwalledRiseMeters = 4.5f;
        public const float MinWalledInteriorRiseMeters = 1.5f;
        public const float MaxWalledInteriorRiseMeters = 3.5f;

        public readonly int MapId;
        public readonly int Width;
        public readonly int Height;
        public readonly DFRegion.LocationTypes LocationType;
        public readonly bool IsWalledCity;

        /// <summary>World-space terrace rise in meters for each RMB block [x, y].</summary>
        readonly float[,] rises;

        TownTopographyProfile(int mapId, int width, int height, DFRegion.LocationTypes locationType, float[,] rises)
        {
            MapId = mapId;
            Width = width;
            Height = height;
            LocationType = locationType;
            IsWalledCity = locationType == DFRegion.LocationTypes.TownCity;
            this.rises = rises;
        }

        public float GetRiseMeters(int blockX, int blockY)
        {
            if (rises == null || Width <= 0 || Height <= 0)
                return 0f;
            blockX = Mathf.Clamp(blockX, 0, Width - 1);
            blockY = Mathf.Clamp(blockY, 0, Height - 1);
            return rises[blockX, blockY];
        }

        /// <summary>
        /// Bilinear sample of terrace rise across the location in 0–1 UV space
        /// (0,0 = SW block corner, 1,1 = NE). Used for smooth heightmap blending.
        /// </summary>
        public float SampleRiseMeters(float u, float v)
        {
            if (rises == null || Width <= 0 || Height <= 0)
                return 0f;

            float fx = Mathf.Clamp01(u) * Mathf.Max(0, Width - 1);
            float fy = Mathf.Clamp01(v) * Mathf.Max(0, Height - 1);
            int x0 = Mathf.FloorToInt(fx);
            int y0 = Mathf.FloorToInt(fy);
            int x1 = Mathf.Min(x0 + 1, Width - 1);
            int y1 = Mathf.Min(y0 + 1, Height - 1);
            float tx = fx - x0;
            float ty = fy - y0;

            float a = rises[x0, y0];
            float b = rises[x1, y0];
            float c = rises[x0, y1];
            float d = rises[x1, y1];
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        public static TownTopographyProfile Build(DFLocation location)
        {
            if (!location.Loaded)
                return null;

            int width = location.Exterior.ExteriorData.Width;
            int height = location.Exterior.ExteriorData.Height;
            if (width <= 0 || height <= 0)
                return null;

            int mapId = location.MapTableData.MapId;
            var locationType = location.MapTableData.LocationType;
            bool walled = locationType == DFRegion.LocationTypes.TownCity;

            // Deterministic seed from map id + world pixel
            int seed = mapId ^ (location.MapTableData.Latitude * 73856093) ^ (location.MapTableData.Longitude * 19349663);
            var rng = new System.Random(seed);

            // Slope direction: gentle hillside across the town
            float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
            Vector2 slopeDir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

            // Peak bias toward temple / palace / center for unwalled; toward center for walled interiors
            float peakX = (width - 1) * 0.5f;
            float peakY = (height - 1) * 0.5f;
            float peakJitter = 0.35f;
            peakX += ((float)rng.NextDouble() * 2f - 1f) * peakJitter * (width - 1);
            peakY += ((float)rng.NextDouble() * 2f - 1f) * peakJitter * (height - 1);
            peakX = Mathf.Clamp(peakX, 0, width - 1);
            peakY = Mathf.Clamp(peakY, 0, height - 1);

            float maxRise = walled ? MaxWalledInteriorRiseMeters : MaxUnwalledRiseMeters;
            // Slight per-location scale variety (70–100%)
            float scale = 0.7f + (float)rng.NextDouble() * 0.3f;
            maxRise *= scale;

            float[,] rises = new float[width, height];
            float maxDist = Mathf.Sqrt((width - 1) * (width - 1) + (height - 1) * (height - 1));
            if (maxDist < 0.001f) maxDist = 1f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool perimeter = walled && (x == 0 || y == 0 || x == width - 1 || y == height - 1);
                    if (perimeter)
                    {
                        // Keep outer wall blocks at base so city walls stitch cleanly
                        rises[x, y] = 0f;
                        continue;
                    }

                    // Combined hillside slope + radial rise toward peak
                    float cx = x - peakX;
                    float cy = y - peakY;
                    float radial = 1f - Mathf.Clamp01(Mathf.Sqrt(cx * cx + cy * cy) / maxDist);
                    float slope = Vector2.Dot(new Vector2(x, y), slopeDir);
                    float slopeNorm = (slope / maxDist) * 0.5f + 0.5f; // 0–1

                    float t = Mathf.Clamp01(radial * 0.65f + slopeNorm * 0.35f);
                    // Smoothstep for walkable gravel ramps (no cliffs)
                    t = t * t * (3f - 2f * t);

                    float rise = t * maxRise;
                    if (walled)
                    {
                        // Interior districts only: clamp into gentle +1.5..+3.5 band when rise is meaningful
                        if (rise > 0.25f)
                            rise = Mathf.Lerp(MinWalledInteriorRiseMeters, maxRise, Mathf.Clamp01((rise - 0.25f) / Mathf.Max(0.01f, maxRise - 0.25f)));
                        else
                            rise = 0f;
                    }

                    // Tiny deterministic micro-variation so adjacent pads don't look identical
                    float micro = ((seed ^ (x * 374761 + y * 668265)) & 255) / 255f;
                    rise += (micro - 0.5f) * 0.15f;
                    rises[x, y] = Mathf.Max(0f, rise);
                }
            }

            // Second pass: soften so no adjacent blocks differ by more than ~1.25m (walkable seams)
            SoftenAdjacent(rises, width, height, 1.25f);

            return new TownTopographyProfile(mapId, width, height, locationType, rises);
        }

        static void SoftenAdjacent(float[,] rises, int width, int height, float maxStep)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (x + 1 < width)
                        {
                            float d = rises[x + 1, y] - rises[x, y];
                            if (Mathf.Abs(d) > maxStep)
                            {
                                float mid = (rises[x, y] + rises[x + 1, y]) * 0.5f;
                                float half = maxStep * 0.5f;
                                if (d > 0) { rises[x, y] = mid - half; rises[x + 1, y] = mid + half; }
                                else { rises[x, y] = mid + half; rises[x + 1, y] = mid - half; }
                                rises[x, y] = Mathf.Max(0f, rises[x, y]);
                                rises[x + 1, y] = Mathf.Max(0f, rises[x + 1, y]);
                            }
                        }
                        if (y + 1 < height)
                        {
                            float d = rises[x, y + 1] - rises[x, y];
                            if (Mathf.Abs(d) > maxStep)
                            {
                                float mid = (rises[x, y] + rises[x, y + 1]) * 0.5f;
                                float half = maxStep * 0.5f;
                                if (d > 0) { rises[x, y] = mid - half; rises[x, y + 1] = mid + half; }
                                else { rises[x, y] = mid + half; rises[x, y + 1] = mid - half; }
                                rises[x, y] = Mathf.Max(0f, rises[x, y]);
                                rises[x, y + 1] = Mathf.Max(0f, rises[x, y + 1]);
                            }
                        }
                    }
                }
            }
        }
    }
}
