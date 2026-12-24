// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop.Utility;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Applies gentle hillside / terraced district elevations to location heightmaps
    /// and matching RMB block roots. Toggleable via EnableTownTopography.
    /// </summary>
    public class TownTopographyController : MonoBehaviour
    {
        public static TownTopographyController Instance { get; private set; }

        readonly Dictionary<int, TownTopographyProfile> profileCache = new Dictionary<int, TownTopographyProfile>();

        void Awake()
        {
            Instance = this;
            TerrainHelper.ApplyTownTerracing = ApplyTerracingToMapPixel;
            StreamingWorld.OnUpdateLocationGameObject += OnUpdateLocationGameObject;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            if (TerrainHelper.ApplyTownTerracing == ApplyTerracingToMapPixel)
                TerrainHelper.ApplyTownTerracing = null;
            StreamingWorld.OnUpdateLocationGameObject -= OnUpdateLocationGameObject;
        }

        public TownTopographyProfile GetOrBuildProfile(DFLocation location)
        {
            if (!location.Loaded)
                return null;
            int mapId = location.MapTableData.MapId;
            TownTopographyProfile profile;
            if (profileCache.TryGetValue(mapId, out profile) && profile != null)
                return profile;
            profile = TownTopographyProfile.Build(location);
            if (profile != null)
                profileCache[mapId] = profile;
            return profile;
        }

        /// <summary>
        /// Hook invoked from DaggerfallTerrain.CompleteMapPixelDataUpdate after location flatten.
        /// Raises heightmap samples inside locationRect using flat-pad terrace sampling so each
        /// RMB block's building footprint stays level while street seams ramp smoothly.
        /// </summary>
        public void ApplyTerracingToMapPixel(ref MapPixelData mapPixel)
        {
            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableTownTopography)
                return;
            if (!mapPixel.hasLocation)
                return;
            if (mapPixel.heightmapSamples == null)
                return;

            // Only terrace settlement-style locations (not every dungeon exterior pad)
            if (!IsTerraceEligible(mapPixel.LocationType))
                return;

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || dfUnity.ContentReader == null || dfUnity.ContentReader.MapFileReader == null)
                return;

            DFLocation location;
            try
            {
                location = dfUnity.ContentReader.MapFileReader.GetLocation(mapPixel.mapRegionIndex, mapPixel.mapLocationIndex);
            }
            catch
            {
                return;
            }
            if (!location.Loaded)
                return;

            TownTopographyProfile profile = GetOrBuildProfile(location);
            if (profile == null)
                return;

            float maxTerrainHeight = dfUnity.TerrainSampler != null ? dfUnity.TerrainSampler.MaxTerrainHeight : 1539f;
            float terrainScale = TerrainHelper.defaultTerrainScale;
            float worldHeightRange = Mathf.Max(1f, maxTerrainHeight * terrainScale);

            int hDim = mapPixel.heightmapSamples.GetLength(0);
            Rect loc = mapPixel.locationRect;
            // locationRect is in tilemap space (0..WorldMapTileDim)
            float xMin = loc.xMin / MapsFile.WorldMapTileDim;
            float xMax = loc.xMax / MapsFile.WorldMapTileDim;
            float yMin = loc.yMin / MapsFile.WorldMapTileDim;
            float yMax = loc.yMax / MapsFile.WorldMapTileDim;

            DFPosition tilePos = TerrainHelper.GetLocationTerrainTileOrigin(location);
            float blockTiles = RMBLayout.RMBTilesPerBlock;
            float startU = tilePos.X / (float)MapsFile.WorldMapTileDim;
            float startV = tilePos.Y / (float)MapsFile.WorldMapTileDim;
            float blockSpanU = (profile.Width * blockTiles) / (float)MapsFile.WorldMapTileDim;
            float blockSpanV = (profile.Height * blockTiles) / (float)MapsFile.WorldMapTileDim;

            for (int y = 0; y < hDim; y++)
            {
                float v = (float)y / (float)(hDim - 1);
                bool insideY = v >= yMin && v <= yMax;
                for (int x = 0; x < hDim; x++)
                {
                    float u = (float)x / (float)(hDim - 1);
                    bool insideX = u >= xMin && u <= xMax;
                    if (!insideX || !insideY)
                        continue;

                    // UV within the RMB block grid (not the expanded clearance rect)
                    float bu = (u - startU) / Mathf.Max(0.0001f, blockSpanU);
                    float bv = (v - startV) / Mathf.Max(0.0001f, blockSpanV);
                    if (bu < 0f || bv < 0f || bu > 1f || bv > 1f)
                    {
                        // In clearance ring — gently fade terrace toward 0 at outer edge
                        float fade = 1f;
                        if (u < startU) fade = Mathf.Clamp01((u - xMin) / Mathf.Max(0.0001f, startU - xMin));
                        else if (u > startU + blockSpanU) fade = Mathf.Clamp01((xMax - u) / Mathf.Max(0.0001f, xMax - (startU + blockSpanU)));
                        if (v < startV) fade = Mathf.Min(fade, Mathf.Clamp01((v - yMin) / Mathf.Max(0.0001f, startV - yMin)));
                        else if (v > startV + blockSpanV) fade = Mathf.Min(fade, Mathf.Clamp01((yMax - v) / Mathf.Max(0.0001f, yMax - (startV + blockSpanV))));

                        // Sample nearest block edge rise (flat-pad) and fade it out
                        float edgeRise = profile.SampleRiseMeters(Mathf.Clamp01(bu), Mathf.Clamp01(bv));
                        float norm = (edgeRise * fade) / worldHeightRange;
                        mapPixel.heightmapSamples[y, x] += norm;
                        continue;
                    }

                    // Flat-pad sample: exact block rise under building footprints, smoothstep only in seams
                    float riseMeters = profile.SampleRiseMeters(bu, bv);
                    mapPixel.heightmapSamples[y, x] += riseMeters / worldHeightRange;
                }
            }
        }

        void OnUpdateLocationGameObject(GameObject locationObject, bool allowYield)
        {
            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableTownTopography)
                return;
            if (locationObject == null)
                return;

            DaggerfallLocation dfLocation = locationObject.GetComponent<DaggerfallLocation>();
            if (dfLocation == null)
                return;

            DFLocation location = dfLocation.Summary.LegacyLocation;
            if (!location.Loaded || !IsTerraceEligible(location.MapTableData.LocationType))
                return;

            TownTopographyProfile profile = GetOrBuildProfile(location);
            if (profile == null)
                return;

            DFPosition tilePos = TerrainHelper.GetLocationTerrainTileOrigin(location);
            Vector3 origin = new Vector3(
                tilePos.X * RMBLayout.RMBTileSide,
                2.0f * MeshReader.GlobalScale,
                tilePos.Y * RMBLayout.RMBTileSide);

            // Match StreamingWorld.CreateLocationGameObject sample (~55% of map-pixel UV).
            // Location root Y = terrain SampleHeight at that point (includes terrace rise).
            // Each RMB block is then offset by (blockRise - sampleRise) so its flat pad
            // sits exactly on the matching heightmap plateau — zero float / bury.
            float blockTiles = RMBLayout.RMBTilesPerBlock;
            float startU = tilePos.X / (float)MapsFile.WorldMapTileDim;
            float startV = tilePos.Y / (float)MapsFile.WorldMapTileDim;
            float blockSpanU = (profile.Width * blockTiles) / (float)MapsFile.WorldMapTileDim;
            float blockSpanV = (profile.Height * blockTiles) / (float)MapsFile.WorldMapTileDim;
            float sampleBu = (0.55f - startU) / Mathf.Max(0.0001f, blockSpanU);
            float sampleBv = (0.55f - startV) / Mathf.Max(0.0001f, blockSpanV);
            float sampleRise = profile.SampleRiseMeters(Mathf.Clamp01(sampleBu), Mathf.Clamp01(sampleBv));

            for (int i = 0; i < locationObject.transform.childCount; i++)
            {
                Transform child = locationObject.transform.GetChild(i);
                if (child.GetComponent<DaggerfallRMBBlock>() == null)
                    continue;

                Vector3 local = child.localPosition;
                int bx = Mathf.RoundToInt((local.x - origin.x) / RMBLayout.RMBSide);
                int by = Mathf.RoundToInt((local.z - origin.z) / RMBLayout.RMBSide);
                if (bx < 0 || by < 0 || bx >= profile.Width || by >= profile.Height)
                    continue;

                float blockRise = profile.GetRiseMeters(bx, by);
                // Relative to location root sample so perimeter blocks don't float
                float relative = blockRise - sampleRise;
                local.y = origin.y + relative;
                child.localPosition = local;
            }
        }

        public static bool IsTerraceEligible(DFRegion.LocationTypes type)
        {
            switch (type)
            {
                case DFRegion.LocationTypes.TownCity:
                case DFRegion.LocationTypes.TownHamlet:
                case DFRegion.LocationTypes.TownVillage:
                case DFRegion.LocationTypes.HomeFarms:
                case DFRegion.LocationTypes.HomeWealthy:
                case DFRegion.LocationTypes.HomePoor:
                case DFRegion.LocationTypes.ReligionTemple:
                case DFRegion.LocationTypes.ReligionCult:
                case DFRegion.LocationTypes.Tavern:
                    return true;
                default:
                    return false;
            }
        }
    }
}
