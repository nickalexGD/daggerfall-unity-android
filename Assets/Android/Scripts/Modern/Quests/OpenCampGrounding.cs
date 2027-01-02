// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Shared open-camp seating helpers: elevated vs ground support from authored tags/
    /// categories, Unity-correct yaw footprint sampling, wall scale, and mesh-pivot offsets.
    /// Used by contract camps and quest open zones.
    /// </summary>
    public static class OpenCampGrounding
    {
        public const float WallScaleX = 1.18f;
        public const float WallScaleZ = 1.08f;
        public const float TallGroundOffsetThreshold = 2.5f;

        public static bool IsElevatedPlacementTag(string tag)
        {
            if (string.IsNullOrEmpty(tag))
                return false;
            if (tag == "watch_deck"
                || tag == "watch_deck_2"
                || tag == "elevated_prop"
                || tag == "elevated_slab"
                || tag == "tier2_deck"
                || tag == "tier3_deck"
                || string.Equals(tag, "bonus_elevated", System.StringComparison.OrdinalIgnoreCase))
                return true;

            if (tag.IndexOf("elevated_step", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (tag.IndexOf("vault_", System.StringComparison.OrdinalIgnoreCase) >= 0
                && tag.IndexOf("step", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            // Deck / rampart / terrace / bridge tags that sit above grade.
            string t = tag.ToLowerInvariant();
            if (t.IndexOf("rampart", System.StringComparison.Ordinal) >= 0
                || t.IndexOf("terrace", System.StringComparison.Ordinal) >= 0
                || t.IndexOf("balcony", System.StringComparison.Ordinal) >= 0
                || t.IndexOf("overlook", System.StringComparison.Ordinal) >= 0
                || t.IndexOf("bridge", System.StringComparison.Ordinal) >= 0
                || t.IndexOf("deck", System.StringComparison.Ordinal) >= 0
                || t.IndexOf("slab_pillar", System.StringComparison.Ordinal) >= 0
                || t.IndexOf("pilaster", System.StringComparison.Ordinal) >= 0)
                return true;

            return false;
        }

        public static bool IsWallCategory(string category)
        {
            if (string.IsNullOrEmpty(category))
                return false;
            string c = category.ToLowerInvariant();
            return c.StartsWith("wall", System.StringComparison.Ordinal)
                || c == "fence_low"
                || c == "gatehouse";
        }

        public static bool IsStructuralFoundationCategory(string category)
        {
            if (string.IsNullOrEmpty(category))
                return false;
            switch (category)
            {
                case "wall_stone":
                case "wall_timber":
                case "fence_low":
                case "pillar":
                case "tower_keep":
                case "tower_landmark":
                case "citadel_keep":
                case "gatehouse":
                case "crag":
                case "tall_crag":
                case "monument_arch":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Tall ground structures (stone walls, tall crags) must never use the single-point
        /// center-sample elevated path — even when authored groundOffsetY ≥ 2.5.
        /// </summary>
        public static bool ForcesGroundedFootprintSample(OpenCampLayoutCatalog.CampPlacement placement)
        {
            string cat = placement.Category ?? string.Empty;
            if (cat == "wall_stone"
                || cat == "wall_timber"
                || cat == "fence_low"
                || cat == "crag"
                || cat == "tall_crag")
                return true;
            if (cat.StartsWith("wall", System.StringComparison.OrdinalIgnoreCase))
                return true;
            return false;
        }

        /// <summary>
        /// Elevated decks / props keep authored offset; tall ground walls/crags stay grounded.
        /// </summary>
        public static bool IsElevatedPlacement(OpenCampLayoutCatalog.CampPlacement placement)
        {
            if (ForcesGroundedFootprintSample(placement))
                return false;

            if (IsElevatedPlacementTag(placement.Tag))
                return true;

            string cat = placement.Category ?? string.Empty;
            if (cat == "deck_platform")
                return true;

            return placement.GroundOffsetY >= TallGroundOffsetThreshold;
        }

        public static bool IsFlushInteractivePlacement(OpenCampLayoutCatalog.CampPlacement placement)
        {
            string category = placement.Category ?? string.Empty;
            if (category == "stairs"
                || category == "door"
                || category == "ladder"
                || category == "chest"
                || category == "note")
                return true;

            string tag = placement.Tag ?? string.Empty;
            if (string.IsNullOrEmpty(tag))
                return false;
            string t = tag.ToLowerInvariant();
            return t.IndexOf("interactive", System.StringComparison.Ordinal) >= 0
                || t.IndexOf("climbable", System.StringComparison.Ordinal) >= 0
                || t.IndexOf("vault", System.StringComparison.Ordinal) >= 0
                || t.IndexOf("chest", System.StringComparison.Ordinal) >= 0
                || t.IndexOf("note", System.StringComparison.Ordinal) >= 0
                || t.IndexOf("door", System.StringComparison.Ordinal) >= 0
                || t.IndexOf("ladder", System.StringComparison.Ordinal) >= 0
                || t.IndexOf("stair", System.StringComparison.Ordinal) >= 0;
        }

        /// <summary>
        /// Unity Y-rotation of a local XZ offset (matches Quaternion.Euler(0,yaw,0) * v).
        /// </summary>
        public static void RotateYawXZ(float lx, float lz, float yawDegrees, out float rx, out float rz)
        {
            float yawRad = yawDegrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(yawRad);
            float sin = Mathf.Sin(yawRad);
            // Unity left-handed Y rotation: x' = x*cos + z*sin; z' = -x*sin + z*cos
            rx = lx * cos + lz * sin;
            rz = -lx * sin + lz * cos;
        }

        public static float SampleTerrainOrFallback(float worldX, float worldZ, float fallbackY)
        {
            float y = SampleTerrainHeight(worldX, worldZ);
            return y <= float.MinValue * 0.5f ? fallbackY : y;
        }

        public static float SampleTerrainHeight(float worldX, float worldZ)
        {
            Terrain terrain = Terrain.activeTerrain;
            if (terrain != null && terrain.terrainData != null)
                return terrain.SampleHeight(new Vector3(worldX, 0f, worldZ)) + terrain.transform.position.y;

            RaycastHit hit;
            Vector3 origin = new Vector3(worldX, 5000f, worldZ);
            if (Physics.Raycast(origin, Vector3.down, out hit, 10000f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            origin.y = 200f;
            if (Physics.Raycast(origin, Vector3.down, out hit, 400f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            return float.MinValue;
        }

        /// <summary>
        /// Ground-level mesh Y from a 5-point terrain sample (center + yaw-rotated footprint).
        /// Uses Unity-correct rotation; optional mesh bounds for off-center pivots + wall scale.
        /// </summary>
        public static float ComputeGroundedCampMeshY(
            OpenCampLayoutCatalog.CampPlacement placement,
            Vector3 xz,
            Vector3 campCenter,
            float campYawDegrees,
            float halfW,
            float halfD,
            Vector3 localBoundsCenter,
            Vector3 lossyScale)
        {
            float fallbackY = campCenter.y;
            float totalYaw = campYawDegrees + placement.RotYDegrees;

            // Off-center pivot: sample around the mesh bounds center projected into XZ.
            float cxOff = localBoundsCenter.x * lossyScale.x;
            float czOff = localBoundsCenter.z * lossyScale.z;
            float ox, oz;
            RotateYawXZ(cxOff, czOff, totalYaw, out ox, out oz);
            float sampleX = xz.x + ox;
            float sampleZ = xz.z + oz;

            float minCornerY = SampleTerrainOrFallback(sampleX, sampleZ, fallbackY);
            float maxCornerY = minCornerY;

            // Apply runtime wall scale to the footprint used for corner samples.
            float scaledHalfW = halfW * Mathf.Abs(lossyScale.x);
            float scaledHalfD = halfD * Mathf.Abs(lossyScale.z);

            for (int ix = -1; ix <= 1; ix += 2)
            {
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    float lx = ix * scaledHalfW;
                    float lz = iz * scaledHalfD;
                    float rx, rz;
                    RotateYawXZ(lx, lz, totalYaw, out rx, out rz);
                    float cornerY = SampleTerrainOrFallback(sampleX + rx, sampleZ + rz, fallbackY);
                    if (cornerY < minCornerY)
                        minCornerY = cornerY;
                    if (cornerY > maxCornerY)
                        maxCornerY = cornerY;
                }
            }

            float slopeDelta = maxCornerY - minCornerY;
            if (IsStructuralFoundationCategory(placement.Category))
            {
                float sink = Mathf.Clamp(0.65f + slopeDelta * 0.35f, 0.65f, 1.15f);
                return minCornerY + placement.GroundOffsetY - sink;
            }

            if (placement.ModelId == OpenCampLayoutCatalog.ClimbableStairsModelId)
                return minCornerY + placement.GroundOffsetY;

            if (IsFlushInteractivePlacement(placement))
                return minCornerY + placement.GroundOffsetY - 0.05f;
            return minCornerY + placement.GroundOffsetY - 0.05f;
        }

        /// <summary>
        /// Convert a support-surface Y into a transform.position.y that seats mesh bounds.min
        /// on that surface (handles pivots that are not at the mesh bottom).
        /// </summary>
        public static float ApplyMeshPivotGroundOffset(float supportY, Mesh mesh, Vector3 lossyScale)
        {
            if (mesh == null)
                return supportY;
            float pivotToBottom = mesh.bounds.min.y * lossyScale.y;
            return supportY - pivotToBottom;
        }

        /// <summary>
        /// Downward placement restricted to terrain and walkable decks (never wall tops / roofs).
        /// </summary>
        public static bool TryDownwardWalkableFloor(
            Vector3 candidate,
            Vector3 referencePos,
            bool rejectWater,
            out Vector3 result)
        {
            result = candidate;
            RaycastHit[] hits = Physics.RaycastAll(
                candidate + Vector3.up * 6.5f,
                Vector3.down,
                16f,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0)
                return false;

            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null)
                    continue;
                if (hit.normal.y < 0.55f)
                    continue;
                if (IsWallOrRoofCollider(hit.collider))
                    continue;
                if (rejectWater && IsAtOrBelowWater(hit.point))
                    continue;
                if (Mathf.Abs(hit.point.y - referencePos.y) > 14f)
                    continue;
                result = hit.point;
                return true;
            }
            return false;
        }

        static bool IsWallOrRoofCollider(Collider col)
        {
            if (col == null)
                return false;
            if (col is TerrainCollider)
                return false;

            Transform t = col.transform;
            while (t != null)
            {
                string n = t.name ?? string.Empty;
                string lower = n.ToLowerInvariant();
                if (lower.IndexOf("proxystructure", System.StringComparison.Ordinal) >= 0
                    || lower.IndexOf("wall", System.StringComparison.Ordinal) >= 0
                    || lower.IndexOf("roof", System.StringComparison.Ordinal) >= 0
                    || lower.IndexOf("curtain", System.StringComparison.Ordinal) >= 0
                    || lower.IndexOf("parapet", System.StringComparison.Ordinal) >= 0
                    || lower.IndexOf("bastion", System.StringComparison.Ordinal) >= 0)
                {
                    // Walkable decks / slabs are allowed.
                    if (lower.IndexOf("deck", System.StringComparison.Ordinal) >= 0
                        || lower.IndexOf("slab", System.StringComparison.Ordinal) >= 0
                        || lower.IndexOf("walk", System.StringComparison.Ordinal) >= 0
                        || lower.IndexOf("ramp", System.StringComparison.Ordinal) >= 0
                        || lower.IndexOf("stair", System.StringComparison.Ordinal) >= 0
                        || lower.IndexOf("platform", System.StringComparison.Ordinal) >= 0)
                        return false;
                    return true;
                }
                t = t.parent;
            }
            return false;
        }

        static bool IsAtOrBelowWater(Vector3 worldPos)
        {
            float oceanY = 0f;
            try
            {
                if (DaggerfallUnity.Instance != null && DaggerfallUnity.Instance.TerrainSampler != null)
                    oceanY = DaggerfallUnity.Instance.TerrainSampler.OceanElevation;
            }
            catch { /* sampler unavailable */ }
            return worldPos.y <= oceanY + 0.4f;
        }
    }
}
