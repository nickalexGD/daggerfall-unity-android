// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Lightweight local 2D A* navigation grid built from open-camp colliders
    /// (walls, carts, tents, crates, towers, props) with agent-radius padding.
    /// Used by <see cref="OpenCampEnemyTactics"/> for patrol / investigate / combat paths.
    /// </summary>
    public static class CampLocalAStarNav
    {
        public const float DefaultCellSize = 1.0f;
        /// <summary>Padded agent radius so thieves clear doorway jambs / wall geometry.</summary>
        public const float DefaultAgentRadius = 0.70f;

        static bool[,] blocked;
        static float originX;
        static float originZ;
        static float cellSize = DefaultCellSize;
        static int width;
        static int height;
        static Vector3 campCenter;
        static bool ready;

        struct ObstacleBounds
        {
            public float minX, maxX, minZ, maxZ;
            public float minY, maxY;
        }

        public static bool IsReady { get { return ready; } }

        /// <summary>Last <see cref="BuildForCamp"/> wall-clock milliseconds (CI / telemetry).</summary>
        public static float LastBuildMilliseconds { get; private set; }

        public static void Clear()
        {
            blocked = null;
            ready = false;
            width = height = 0;
            LastBuildMilliseconds = 0f;
        }

        /// <summary>
        /// Bake a walkability grid covering camp + approach perimeter from live colliders.
        /// Each collider caches world bounds once and stamps only the cells it overlaps.
        /// </summary>
        public static void BuildForCamp(GameObject campRoot, Vector3 center, float radius, float agentRadius = DefaultAgentRadius)
        {
            Clear();
            if (campRoot == null || radius < 4f)
                return;

            float t0 = Time.realtimeSinceStartup;

            campCenter = center;
            cellSize = DefaultCellSize;
            float pad = Mathf.Max(12f, agentRadius * 4f);
            float half = radius + pad;
            width = Mathf.Clamp(Mathf.CeilToInt((half * 2f) / cellSize) + 1, 16, 192);
            height = width;
            originX = center.x - (width * cellSize) * 0.5f;
            originZ = center.z - (height * cellSize) * 0.5f;
            blocked = new bool[width, height];

            Collider[] cols = campRoot.GetComponentsInChildren<Collider>(true);
            float inflate = Mathf.Max(0.35f, agentRadius);

            // Prefilter + cache world bounds ONCE (never GetComponentInParent / name inside cell loop).
            var obstacles = new List<ObstacleBounds>(cols != null ? cols.Length : 0);
            if (cols != null)
            {
                for (int c = 0; c < cols.Length; c++)
                {
                    Collider col = cols[c];
                    if (col == null || !col.enabled || col.isTrigger)
                        continue;
                    if (col is TerrainCollider)
                        continue;
                    if (IsEnemyOrFoeCollider(col))
                        continue;

                    Bounds b = col.bounds;
                    ObstacleBounds ob;
                    ob.minX = b.min.x - inflate;
                    ob.maxX = b.max.x + inflate;
                    ob.minZ = b.min.z - inflate;
                    ob.maxZ = b.max.z + inflate;
                    ob.minY = b.min.y;
                    ob.maxY = b.max.y;
                    obstacles.Add(ob);
                }
            }

            // Stamp only the cells each obstacle actually overlaps.
            for (int o = 0; o < obstacles.Count; o++)
            {
                ObstacleBounds ob = obstacles[o];
                int x0 = Mathf.Clamp(Mathf.FloorToInt((ob.minX - originX) / cellSize), 0, width - 1);
                int x1 = Mathf.Clamp(Mathf.FloorToInt((ob.maxX - originX) / cellSize), 0, width - 1);
                int z0 = Mathf.Clamp(Mathf.FloorToInt((ob.minZ - originZ) / cellSize), 0, height - 1);
                int z1 = Mathf.Clamp(Mathf.FloorToInt((ob.maxZ - originZ) / cellSize), 0, height - 1);

                for (int x = x0; x <= x1; x++)
                {
                    for (int z = z0; z <= z1; z++)
                    {
                        if (blocked[x, z])
                            continue;

                        Vector3 world = CellToWorldFast(x, z);
                        // Only block with roughly ground-level / mid-height obstacles (not tall roofs alone).
                        if (ob.maxY < world.y - 0.5f || ob.minY > world.y + 2.8f)
                            continue;

                        float cx = Mathf.Clamp(world.x, ob.minX, ob.maxX);
                        float cz = Mathf.Clamp(world.z, ob.minZ, ob.maxZ);
                        float distSq = (world.x - cx) * (world.x - cx) + (world.z - cz) * (world.z - cz);
                        if (distSq <= 0.01f)
                            blocked[x, z] = true;
                    }
                }
            }

            ready = true;
            LastBuildMilliseconds = (Time.realtimeSinceStartup - t0) * 1000f;
        }

        static bool IsEnemyOrFoeCollider(Collider col)
        {
            Transform t = col.transform;
            while (t != null)
            {
                if (t.GetComponent<OpenCampEnemyTactics>() != null)
                    return true;
                string n = t.name;
                if (!string.IsNullOrEmpty(n)
                    && n.StartsWith("ContractFoe_", System.StringComparison.Ordinal))
                    return true;
                // Proxy enemies used by CI verification.
                if (!string.IsNullOrEmpty(n)
                    && (n.StartsWith("ProxyEnemy", System.StringComparison.Ordinal)
                        || n.StartsWith("VerifyEnemy_", System.StringComparison.Ordinal)))
                    return true;
                t = t.parent;
            }
            return false;
        }

        /// <summary>Cell center XZ with camp-center Y (avoids SampleHeight during stamp loops).</summary>
        static Vector3 CellToWorldFast(int x, int z)
        {
            float wx = originX + (x + 0.5f) * cellSize;
            float wz = originZ + (z + 0.5f) * cellSize;
            return new Vector3(wx, campCenter.y, wz);
        }

        public static Vector3 CellToWorld(int x, int z)
        {
            float y = campCenter.y;
            Terrain terrain = Terrain.activeTerrain;
            float wx = originX + (x + 0.5f) * cellSize;
            float wz = originZ + (z + 0.5f) * cellSize;
            if (terrain != null && terrain.terrainData != null)
                y = terrain.SampleHeight(new Vector3(wx, 0f, wz)) + terrain.transform.position.y;
            return new Vector3(wx, y, wz);
        }

        public static bool WorldToCell(Vector3 world, out int x, out int z)
        {
            x = Mathf.FloorToInt((world.x - originX) / cellSize);
            z = Mathf.FloorToInt((world.z - originZ) / cellSize);
            return x >= 0 && z >= 0 && x < width && z < height;
        }

        public static bool IsBlocked(Vector3 world)
        {
            if (!ready)
                return false;
            int x, z;
            if (!WorldToCell(world, out x, out z))
                return false;
            return blocked[x, z];
        }

        /// <summary>
        /// A* path in XZ. Returns smoothed world waypoints (excluding start). Empty if no path.
        /// </summary>
        public static List<Vector3> FindPath(Vector3 start, Vector3 goal, int maxNodes = 2048)
        {
            var result = new List<Vector3>();
            if (!ready || blocked == null)
                return result;

            int sx, sz, gx, gz;
            if (!WorldToCell(start, out sx, out sz) || !WorldToCell(goal, out gx, out gz))
                return result;

            // Nudge start/goal out of blocked cells.
            if (!TryFindNearestWalkable(ref sx, ref sz, 4))
                return result;
            if (!TryFindNearestWalkable(ref gx, ref gz, 4))
                return result;

            if (sx == gx && sz == gz)
            {
                result.Add(CellToWorld(gx, gz));
                return result;
            }

            int[,] gScore = new int[width, height];
            int[,] cameX = new int[width, height];
            int[,] cameZ = new int[width, height];
            bool[,] closed = new bool[width, height];
            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < height; z++)
                {
                    gScore[x, z] = int.MaxValue;
                    cameX[x, z] = -1;
                    cameZ[x, z] = -1;
                }
            }

            var open = new List<int>(256);
            gScore[sx, sz] = 0;
            open.Add(Pack(sx, sz));

            int expanded = 0;
            bool found = false;
            while (open.Count > 0 && expanded < maxNodes)
            {
                expanded++;
                int bestIdx = 0;
                int bestF = int.MaxValue;
                for (int i = 0; i < open.Count; i++)
                {
                    int cx, cz;
                    Unpack(open[i], out cx, out cz);
                    int f = gScore[cx, cz] + Heuristic(cx, cz, gx, gz);
                    if (f < bestF)
                    {
                        bestF = f;
                        bestIdx = i;
                    }
                }

                int current = open[bestIdx];
                open.RemoveAt(bestIdx);
                int curX, curZ;
                Unpack(current, out curX, out curZ);
                if (closed[curX, curZ])
                    continue;
                closed[curX, curZ] = true;

                if (curX == gx && curZ == gz)
                {
                    found = true;
                    break;
                }

                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        if (dx == 0 && dz == 0)
                            continue;
                        int nx = curX + dx;
                        int nz = curZ + dz;
                        if (nx < 0 || nz < 0 || nx >= width || nz >= height)
                            continue;
                        if (closed[nx, nz] || blocked[nx, nz])
                            continue;
                        // No corner-cutting through blocked diagonals.
                        if (dx != 0 && dz != 0)
                        {
                            if (blocked[curX + dx, curZ] || blocked[curX, curZ + dz])
                                continue;
                        }

                        int step = (dx != 0 && dz != 0) ? 14 : 10;
                        int tentative = gScore[curX, curZ] + step;
                        if (tentative >= gScore[nx, nz])
                            continue;
                        gScore[nx, nz] = tentative;
                        cameX[nx, nz] = curX;
                        cameZ[nx, nz] = curZ;
                        open.Add(Pack(nx, nz));
                    }
                }
            }

            if (!found)
                return result;

            // Reconstruct
            var raw = new List<Vector3>(64);
            int px = gx, pz = gz;
            while (!(px == sx && pz == sz))
            {
                raw.Add(CellToWorld(px, pz));
                int pxx = cameX[px, pz];
                int pzz = cameZ[px, pz];
                if (pxx < 0)
                    break;
                px = pxx;
                pz = pzz;
            }
            raw.Reverse();

            // Simple corner smooth: keep points where direction changes.
            if (raw.Count <= 2)
            {
                result.AddRange(raw);
                return result;
            }

            result.Add(raw[0]);
            Vector3 prevDir = (raw[1] - raw[0]);
            prevDir.y = 0f;
            for (int i = 1; i < raw.Count - 1; i++)
            {
                Vector3 dir = raw[i + 1] - raw[i];
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.0001f || prevDir.sqrMagnitude < 0.0001f)
                {
                    result.Add(raw[i]);
                    prevDir = dir;
                    continue;
                }
                float cross = prevDir.x * dir.z - prevDir.z * dir.x;
                float dot = Vector3.Dot(prevDir.normalized, dir.normalized);
                if (Mathf.Abs(cross) > 0.15f || dot < 0.92f)
                    result.Add(raw[i]);
                prevDir = dir;
            }
            result.Add(raw[raw.Count - 1]);
            return result;
        }

        /// <summary>
        /// Next steering point along an A* path (or direct goal if grid unavailable).
        /// </summary>
        public static Vector3 SteerToward(Vector3 from, Vector3 goal, float lookAhead = 2.5f)
        {
            if (!ready)
            {
                Vector3 direct = goal - from;
                direct.y = 0f;
                return from + (direct.sqrMagnitude > 0.01f ? direct.normalized * lookAhead : Vector3.zero);
            }

            // If direct line is clear for a short probe, steer direct.
            if (!SegmentBlocked(from, goal, 0.6f))
                return goal;

            List<Vector3> path = FindPath(from, goal);
            if (path == null || path.Count == 0)
                return goal;

            float budget = lookAhead;
            Vector3 cursor = from;
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 delta = path[i] - cursor;
                delta.y = 0f;
                float mag = delta.magnitude;
                if (mag <= budget)
                {
                    budget -= mag;
                    cursor = path[i];
                    continue;
                }
                return cursor + delta.normalized * budget;
            }
            return path[path.Count - 1];
        }

        static bool SegmentBlocked(Vector3 a, Vector3 b, float step)
        {
            Vector3 delta = b - a;
            delta.y = 0f;
            float mag = delta.magnitude;
            if (mag < 0.01f)
                return IsBlocked(a);
            int samples = Mathf.Max(1, Mathf.CeilToInt(mag / Mathf.Max(0.4f, step)));
            for (int i = 0; i <= samples; i++)
            {
                float t = i / (float)samples;
                Vector3 p = a + delta * t;
                if (IsBlocked(p))
                    return true;
            }
            return false;
        }

        static bool TryFindNearestWalkable(ref int x, ref int z, int radius)
        {
            if (x >= 0 && z >= 0 && x < width && z < height && !blocked[x, z])
                return true;
            for (int r = 1; r <= radius; r++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dz = -r; dz <= r; dz++)
                    {
                        if (Mathf.Abs(dx) != r && Mathf.Abs(dz) != r)
                            continue;
                        int nx = x + dx;
                        int nz = z + dz;
                        if (nx < 0 || nz < 0 || nx >= width || nz >= height)
                            continue;
                        if (!blocked[nx, nz])
                        {
                            x = nx;
                            z = nz;
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        static int Heuristic(int x, int z, int gx, int gz)
        {
            int dx = Mathf.Abs(x - gx);
            int dz = Mathf.Abs(z - gz);
            // Octile distance * 10
            int mn = Mathf.Min(dx, dz);
            int mx = Mathf.Max(dx, dz);
            return 14 * mn + 10 * (mx - mn);
        }

        static int Pack(int x, int z)
        {
            return (x << 16) | (z & 0xffff);
        }

        static void Unpack(int packed, out int x, out int z)
        {
            x = (packed >> 16) & 0xffff;
            z = packed & 0xffff;
        }
    }
}
