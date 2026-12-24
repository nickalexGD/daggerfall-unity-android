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
    /// Heightmap sampling uses flat-pad terraces: each block's inner footprint stays
    /// perfectly flat so buildings and doorways never tilt, float, or bury.
    /// </summary>
    public sealed class TownTopographyProfile
    {
        public const float MaxUnwalledRiseMeters = 7.0f;
        public const float MinWalledInteriorRiseMeters = 2.0f;
        public const float MaxWalledInteriorRiseMeters = 5.5f;

        /// <summary>
        /// Max adjacent-block step after softening — gentle walkable street ramps, no cliffs.
        /// </summary>
        public const float MaxAdjacentStepMeters = 2.0f;

        /// <summary>
        /// Outer seam margin per side of each RMB block (12.5% → ~75% flat pad).
        /// Only this margin cubic-ramps toward neighboring block elevations.
        /// </summary>
        public const float FlatPadMargin = 0.125f;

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
        /// Flat-pad terrace sample across the location in 0–1 UV space
        /// (0,0 = SW corner of block grid, 1,1 = NE). Inner ~75% of each RMB block
        /// returns that block's exact rise; outer ~12.5% margins smoothstep to neighbors.
        /// </summary>
        public float SampleRiseMeters(float u, float v)
        {
            if (rises == null || Width <= 0 || Height <= 0)
                return 0f;

            // Map UV onto block footprints: each block occupies 1.0 unit in [0, Width) x [0, Height)
            float fx = Mathf.Clamp01(u) * Width;
            float fy = Mathf.Clamp01(v) * Height;
            if (fx >= Width) fx = Width - 1e-4f;
            if (fy >= Height) fy = Height - 1e-4f;

            int bx = Mathf.FloorToInt(fx);
            int by = Mathf.FloorToInt(fy);
            float lx = fx - bx;
            float ly = fy - by;

            // Blend weights toward a horizontal / vertical neighbor (0 = fully this block).
            // At a shared edge the weight is 0.5 so both sides meet at the midpoint (C0 continuous).
            float wx;
            int xOther;
            SamplePadAxis(lx, bx, Width, out wx, out xOther);

            float wy;
            int yOther;
            SamplePadAxis(ly, by, Height, out wy, out yOther);

            float h00 = rises[bx, by];
            float h10 = rises[xOther, by];
            float h01 = rises[bx, yOther];
            float h11 = rises[xOther, yOther];

            float h0 = Mathf.Lerp(h00, h10, wx);
            float h1 = Mathf.Lerp(h01, h11, wx);
            return Mathf.Lerp(h0, h1, wy);
        }

        /// <summary>
        /// Computes blend toward a neighbor along one axis for flat-pad sampling.
        /// </summary>
        static void SamplePadAxis(float local, int index, int count, out float weight, out int otherIndex)
        {
            const float margin = FlatPadMargin;
            weight = 0f;
            otherIndex = index;

            if (local < margin && index > 0)
            {
                // Left / bottom margin: ramp from shared-edge midpoint into this pad
                float s = 1f - SmoothStep(0f, margin, local); // 1 at edge, 0 at pad
                weight = 0.5f * s;
                otherIndex = index - 1;
            }
            else if (local > 1f - margin && index < count - 1)
            {
                // Right / top margin: ramp from this pad toward shared-edge midpoint
                float s = SmoothStep(1f - margin, 1f, local); // 0 at pad end, 1 at edge
                weight = 0.5f * s;
                otherIndex = index + 1;
            }
        }

        static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-6f, edge1 - edge0));
            return t * t * (3f - 2f * t);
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

            // Peak bias: prefer palace / castle / temple / mage landmark blocks when present
            float peakX = (width - 1) * 0.5f;
            float peakY = (height - 1) * 0.5f;
            bool landmarkPeak = TryFindLandmarkPeak(location, width, height, out int landmarkX, out int landmarkY);
            if (landmarkPeak)
            {
                peakX = landmarkX;
                peakY = landmarkY;
                // Small jitter so landmark sits near — not always dead-center of — the peak
                float peakJitter = 0.15f;
                peakX += ((float)rng.NextDouble() * 2f - 1f) * peakJitter;
                peakY += ((float)rng.NextDouble() * 2f - 1f) * peakJitter;
            }
            else
            {
                float peakJitter = 0.35f;
                peakX += ((float)rng.NextDouble() * 2f - 1f) * peakJitter * (width - 1);
                peakY += ((float)rng.NextDouble() * 2f - 1f) * peakJitter * (height - 1);
            }
            peakX = Mathf.Clamp(peakX, 0, width - 1);
            peakY = Mathf.Clamp(peakY, 0, height - 1);

            float maxRise = walled ? MaxWalledInteriorRiseMeters : MaxUnwalledRiseMeters;
            // Per-location scale variety (75–100%) so towns feel distinct but always noticeable
            float scale = 0.75f + (float)rng.NextDouble() * 0.25f;
            maxRise *= scale;

            float[,] rises = new float[width, height];
            float maxDist = Mathf.Sqrt((width - 1) * (width - 1) + (height - 1) * (height - 1));
            if (maxDist < 0.001f) maxDist = 1f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool perimeter = walled && IsPerimeterBlock(x, y, width, height);
                    if (perimeter)
                    {
                        // Keep outer wall blocks at base so city walls / gates stitch cleanly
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
                        // Interior districts only: clamp into gentle +2.0..+5.5 band when rise is meaningful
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

            // Soften so no adjacent blocks differ by more than MaxAdjacentStepMeters.
            // Perimeter wall blocks on walled cities stay locked at 0f.
            SoftenAdjacent(rises, width, height, MaxAdjacentStepMeters, walled);

            return new TownTopographyProfile(mapId, width, height, locationType, rises);
        }

        /// <summary>
        /// Biases the high-ground peak toward palace / castle / temple / mage / custom landmark blocks.
        /// Prefers the highest-priority match when several landmarks exist.
        /// </summary>
        static bool TryFindLandmarkPeak(DFLocation location, int width, int height, out int peakX, out int peakY)
        {
            peakX = 0;
            peakY = 0;
            string[] names = location.Exterior.ExteriorData.BlockNames;
            if (names == null || names.Length == 0)
                return false;

            int bestPriority = int.MaxValue;
            bool found = false;

            for (int i = 0; i < names.Length; i++)
            {
                string name = names[i];
                if (string.IsNullOrEmpty(name))
                    continue;

                int priority = LandmarkPriority(name);
                if (priority < 0 || priority >= bestPriority)
                    continue;

                // BlockNames index = y * width + x (see MapsFile.GetRmbBlockName)
                int x = i % width;
                int y = i / width;
                if (y >= height)
                    continue;

                // Prefer interior landmarks over perimeter wall slots on walled cities
                bestPriority = priority;
                peakX = x;
                peakY = y;
                found = true;
            }

            return found;
        }

        /// <summary>
        /// Lower value = stronger peak bias. Returns -1 when the block is not a landmark.
        /// Matches PAL*, TEMP*/TMP*, CAST*, CUST*, MAGE*, KNG*, MANR*.
        /// </summary>
        static int LandmarkPriority(string blockName)
        {
            string n = blockName.ToUpperInvariant();
            if (n.StartsWith("PAL")) return 0;       // palace
            if (n.StartsWith("CAST")) return 1;      // castle
            if (n.StartsWith("TEMP") || n.StartsWith("TMP")) return 2; // temple
            if (n.StartsWith("CUST")) return 3;      // custom landmark
            if (n.StartsWith("MAGE")) return 4;      // mage guild
            if (n.StartsWith("KNG") || n.StartsWith("KSCA") || n.StartsWith("KHAW")
                || n.StartsWith("KROS") || n.StartsWith("KWHE")) return 5; // knightly orders
            if (n.StartsWith("MANR")) return 6;      // manor
            return -1;
        }

        public static bool IsPerimeterBlock(int x, int y, int width, int height)
        {
            return x == 0 || y == 0 || x == width - 1 || y == height - 1;
        }

        static void SoftenAdjacent(float[,] rises, int width, int height, float maxStep, bool lockWalledPerimeter)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (x + 1 < width)
                            SoftenPair(rises, x, y, x + 1, y, width, height, maxStep, lockWalledPerimeter);
                        if (y + 1 < height)
                            SoftenPair(rises, x, y, x, y + 1, width, height, maxStep, lockWalledPerimeter);
                    }
                }

                // Hard lock: perimeter wall blocks must remain exactly 0 after every pass
                if (lockWalledPerimeter)
                {
                    for (int y = 0; y < height; y++)
                    {
                        for (int x = 0; x < width; x++)
                        {
                            if (IsPerimeterBlock(x, y, width, height))
                                rises[x, y] = 0f;
                        }
                    }
                }
            }
        }

        static void SoftenPair(float[,] rises, int x0, int y0, int x1, int y1, int width, int height, float maxStep, bool lockWalledPerimeter)
        {
            bool p0 = lockWalledPerimeter && IsPerimeterBlock(x0, y0, width, height);
            bool p1 = lockWalledPerimeter && IsPerimeterBlock(x1, y1, width, height);

            if (p0 && p1)
            {
                rises[x0, y0] = 0f;
                rises[x1, y1] = 0f;
                return;
            }

            // Never lift a perimeter wall block — only pull the interior neighbor down if needed
            if (p0)
            {
                rises[x0, y0] = 0f;
                if (rises[x1, y1] > maxStep)
                    rises[x1, y1] = maxStep;
                return;
            }
            if (p1)
            {
                rises[x1, y1] = 0f;
                if (rises[x0, y0] > maxStep)
                    rises[x0, y0] = maxStep;
                return;
            }

            float d = rises[x1, y1] - rises[x0, y0];
            if (Mathf.Abs(d) <= maxStep)
                return;

            float mid = (rises[x0, y0] + rises[x1, y1]) * 0.5f;
            float half = maxStep * 0.5f;
            if (d > 0)
            {
                rises[x0, y0] = mid - half;
                rises[x1, y1] = mid + half;
            }
            else
            {
                rises[x0, y0] = mid + half;
                rises[x1, y1] = mid - half;
            }
            rises[x0, y0] = Mathf.Max(0f, rises[x0, y0]);
            rises[x1, y1] = Mathf.Max(0f, rises[x1, y1]);
        }
    }
}
