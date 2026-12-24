// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Procedural mesh primitives for dungeon-entrance architecture.
    /// All meshes use world-scale box / perimeter / triplanar UVs so ARENA2
    /// masonry tiles crisply regardless of dimensions (no stretched textures).
    ///
    /// Winding invariant (Unity left-handed): triangle (v0, v1, v2) is
    /// front-facing in the direction of Cross(v1-v0, v2-v0). Every primitive
    /// triangle is orientation-checked against an expected outward direction
    /// and (i1, i2) are swapped when the geometric normal points inward.
    /// </summary>
    public static class DungeonEntranceMeshBuilder
    {
        /// <summary>
        /// Axis-aligned box centered at origin. Size is full extents in meters.
        /// Per-face UVs use planar projection of vertex positions / uvScale.
        /// </summary>
        public static Mesh CreateBoxMesh(Vector3 size, float uvScale = 0.35f)
        {
            float hx = size.x * 0.5f;
            float hy = size.y * 0.5f;
            float hz = size.z * 0.5f;
            if (uvScale < 0.001f)
                uvScale = 0.35f;

            var verts = new List<Vector3>(24);
            var norms = new List<Vector3>(24);
            var uvs = new List<Vector2>(24);
            var tris = new List<int>(36);

            // +Z front
            AddQuadOriented(verts, norms, uvs, tris,
                new Vector3(-hx, -hy, hz), new Vector3(hx, -hy, hz),
                new Vector3(hx, hy, hz), new Vector3(-hx, hy, hz),
                Vector3.forward, uvScale, planar: true);
            // -Z back
            AddQuadOriented(verts, norms, uvs, tris,
                new Vector3(hx, -hy, -hz), new Vector3(-hx, -hy, -hz),
                new Vector3(-hx, hy, -hz), new Vector3(hx, hy, -hz),
                Vector3.back, uvScale, planar: true);
            // +X right
            AddQuadOriented(verts, norms, uvs, tris,
                new Vector3(hx, -hy, hz), new Vector3(hx, -hy, -hz),
                new Vector3(hx, hy, -hz), new Vector3(hx, hy, hz),
                Vector3.right, uvScale, planar: true);
            // -X left
            AddQuadOriented(verts, norms, uvs, tris,
                new Vector3(-hx, -hy, -hz), new Vector3(-hx, -hy, hz),
                new Vector3(-hx, hy, hz), new Vector3(-hx, hy, -hz),
                Vector3.left, uvScale, planar: true);
            // +Y top
            AddQuadOriented(verts, norms, uvs, tris,
                new Vector3(-hx, hy, hz), new Vector3(hx, hy, hz),
                new Vector3(hx, hy, -hz), new Vector3(-hx, hy, -hz),
                Vector3.up, uvScale, planar: true);
            // -Y bottom
            AddQuadOriented(verts, norms, uvs, tris,
                new Vector3(-hx, -hy, -hz), new Vector3(hx, -hy, -hz),
                new Vector3(hx, -hy, hz), new Vector3(-hx, -hy, hz),
                Vector3.down, uvScale, planar: true);

            return BuildMesh("DFEntranceBox", verts, norms, uvs, tris);
        }

        /// <summary>
        /// Tapered N-sided prism (octagonal medieval turret / plinth).
        /// Centered on Y, base at y=0, top at y=height. Perimeter UVs unwrap around.
        /// </summary>
        public static Mesh CreateOctagonalCylinderMesh(float bottomRadius, float topRadius, float height, int sides = 8, float uvScale = 0.35f)
        {
            sides = Mathf.Max(3, sides);
            if (uvScale < 0.001f)
                uvScale = 0.35f;

            float perimeter = Mathf.PI * (bottomRadius + topRadius);
            float vMax = height / uvScale;

            var verts = new List<Vector3>(sides * 4 + 2 + sides * 2);
            var norms = new List<Vector3>(sides * 4 + 2 + sides * 2);
            var uvs = new List<Vector2>(sides * 4 + 2 + sides * 2);
            var tris = new List<int>(sides * 12);

            for (int i = 0; i < sides; i++)
            {
                float a0 = (i / (float)sides) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * bottomRadius, 0f, Mathf.Sin(a0) * bottomRadius);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * bottomRadius, 0f, Mathf.Sin(a1) * bottomRadius);
                Vector3 t0 = new Vector3(Mathf.Cos(a0) * topRadius, height, Mathf.Sin(a0) * topRadius);
                Vector3 t1 = new Vector3(Mathf.Cos(a1) * topRadius, height, Mathf.Sin(a1) * topRadius);
                Vector3 outward = (b0 + b1) * 0.5f;
                if (outward.sqrMagnitude < 1e-8f)
                    outward = (t0 + t1) * 0.5f;
                outward.y = 0f;

                float u0 = (i / (float)sides) * (perimeter / uvScale);
                float u1 = ((i + 1) / (float)sides) * (perimeter / uvScale);
                // Explicit perimeter UVs (not planar) — preserve unwrap when winding flips.
                AddQuadOrientedExplicitUV(verts, norms, uvs, tris,
                    b0, b1, t1, t0,
                    new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, vMax), new Vector2(u0, vMax),
                    outward);
            }

            // Top cap (+Y)
            Vector3 topCenter = new Vector3(0f, height, 0f);
            for (int i = 0; i < sides; i++)
            {
                float a0 = (i / (float)sides) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * topRadius, height, Mathf.Sin(a0) * topRadius);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * topRadius, height, Mathf.Sin(a1) * topRadius);
                AddTriOrientedExplicitUV(verts, norms, uvs, tris,
                    topCenter, p0, p1,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f + Mathf.Cos(a0) * 0.5f, 0.5f + Mathf.Sin(a0) * 0.5f),
                    new Vector2(0.5f + Mathf.Cos(a1) * 0.5f, 0.5f + Mathf.Sin(a1) * 0.5f),
                    Vector3.up);
            }

            // Bottom cap (-Y)
            Vector3 botCenter = Vector3.zero;
            for (int i = 0; i < sides; i++)
            {
                float a0 = (i / (float)sides) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * bottomRadius, 0f, Mathf.Sin(a0) * bottomRadius);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * bottomRadius, 0f, Mathf.Sin(a1) * bottomRadius);
                AddTriOrientedExplicitUV(verts, norms, uvs, tris,
                    botCenter, p0, p1,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f + Mathf.Cos(a0) * 0.5f, 0.5f + Mathf.Sin(a0) * 0.5f),
                    new Vector2(0.5f + Mathf.Cos(a1) * 0.5f, 0.5f + Mathf.Sin(a1) * 0.5f),
                    Vector3.down);
            }

            return BuildMesh("DFEntranceOctCylinder", verts, norms, uvs, tris);
        }

        /// <summary>
        /// Conical turret roof: base ring at y=0, apex at y=height.
        /// </summary>
        public static Mesh CreateConicalRoofMesh(float radius, float height, int sides = 8, float uvScale = 0.45f)
        {
            sides = Mathf.Max(3, sides);
            if (uvScale < 0.001f)
                uvScale = 0.45f;

            var verts = new List<Vector3>(sides * 3 + sides + 1);
            var norms = new List<Vector3>(sides * 3 + sides + 1);
            var uvs = new List<Vector2>(sides * 3 + sides + 1);
            var tris = new List<int>(sides * 6);

            Vector3 apex = new Vector3(0f, height, 0f);
            float slant = Mathf.Sqrt(radius * radius + height * height);
            float vMax = slant / uvScale;
            float perimeter = Mathf.PI * 2f * radius;

            for (int i = 0; i < sides; i++)
            {
                float a0 = (i / (float)sides) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                // Outward for cone flank: radial of base midpoint, with upward bias so the
                // exterior slope faces away from the axis (not into the hollow cone).
                Vector3 outward = (p0 + p1) * 0.5f;
                outward.y = 0f;
                if (outward.sqrMagnitude < 1e-8f)
                    outward = Vector3.up;
                else
                    outward = (outward.normalized + Vector3.up * 0.35f).normalized;

                float u0 = (i / (float)sides) * (perimeter / uvScale);
                float u1 = ((i + 1) / (float)sides) * (perimeter / uvScale);
                AddTriOrientedExplicitUV(verts, norms, uvs, tris,
                    p0, p1, apex,
                    new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2((u0 + u1) * 0.5f, vMax),
                    outward);
            }

            // Underside (-Y)
            Vector3 botCenter = Vector3.zero;
            for (int i = 0; i < sides; i++)
            {
                float a0 = (i / (float)sides) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                AddTriOrientedExplicitUV(verts, norms, uvs, tris,
                    botCenter, p0, p1,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f + Mathf.Cos(a0) * 0.5f, 0.5f + Mathf.Sin(a0) * 0.5f),
                    new Vector2(0.5f + Mathf.Cos(a1) * 0.5f, 0.5f + Mathf.Sin(a1) * 0.5f),
                    Vector3.down);
            }

            return BuildMesh("DFEntranceConeRoof", verts, norms, uvs, tris);
        }

        /// <summary>
        /// Continuous semicircular stone archway in the X/Y plane, extruded along Z.
        /// Inner opening half-width = innerRadius; crown at y = innerRadius.
        /// Place so springing line sits at the desired world height (local y=0 at springers).
        /// Inner soffit faces point into the doorway passage so the tunnel roof is visible.
        /// </summary>
        public static Mesh CreateCurvedArchMesh(float innerRadius, float outerRadius, float depth, int segments = 9, float uvScale = 0.35f)
        {
            segments = Mathf.Max(3, segments);
            if (outerRadius <= innerRadius)
                outerRadius = innerRadius + 0.4f;
            if (uvScale < 0.001f)
                uvScale = 0.35f;

            float hz = depth * 0.5f;
            int ringVerts = segments + 1;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            var inner = new Vector3[ringVerts];
            var outer = new Vector3[ringVerts];
            for (int i = 0; i < ringVerts; i++)
            {
                float t = i / (float)segments;
                float ang = t * Mathf.PI;
                float c = Mathf.Cos(ang);
                float s = Mathf.Sin(ang);
                inner[i] = new Vector3(c * innerRadius, s * innerRadius, 0f);
                outer[i] = new Vector3(c * outerRadius, s * outerRadius, 0f);
            }

            for (int i = 0; i < segments; i++)
            {
                Vector3 i0 = inner[i];
                Vector3 i1 = inner[i + 1];
                Vector3 o0 = outer[i];
                Vector3 o1 = outer[i + 1];

                // Front (+Z)
                AddQuadOriented(verts, norms, uvs, tris,
                    new Vector3(o0.x, o0.y, hz),
                    new Vector3(o1.x, o1.y, hz),
                    new Vector3(i1.x, i1.y, hz),
                    new Vector3(i0.x, i0.y, hz),
                    Vector3.forward, uvScale, planar: true);
                // Back (-Z)
                AddQuadOriented(verts, norms, uvs, tris,
                    new Vector3(o1.x, o1.y, -hz),
                    new Vector3(o0.x, o0.y, -hz),
                    new Vector3(i0.x, i0.y, -hz),
                    new Vector3(i1.x, i1.y, -hz),
                    Vector3.back, uvScale, planar: true);
                // Outer extrude — away from arch center
                Vector3 outerOut = ((o0 + o1) * 0.5f);
                outerOut.z = 0f;
                AddQuadOriented(verts, norms, uvs, tris,
                    new Vector3(o0.x, o0.y, -hz),
                    new Vector3(o1.x, o1.y, -hz),
                    new Vector3(o1.x, o1.y, hz),
                    new Vector3(o0.x, o0.y, hz),
                    outerOut, uvScale, planar: true);
                // Inner soffit — into the doorway passage (toward arch center / -radial)
                Vector3 innerOut = -((i0 + i1) * 0.5f);
                innerOut.z = 0f;
                AddQuadOriented(verts, norms, uvs, tris,
                    new Vector3(i1.x, i1.y, -hz),
                    new Vector3(i0.x, i0.y, -hz),
                    new Vector3(i0.x, i0.y, hz),
                    new Vector3(i1.x, i1.y, hz),
                    innerOut, uvScale, planar: true);
            }

            // Springer end caps (right at ang=0 → +X, left at ang=PI → -X)
            AddQuadOriented(verts, norms, uvs, tris,
                new Vector3(outer[0].x, outer[0].y, -hz),
                new Vector3(outer[0].x, outer[0].y, hz),
                new Vector3(inner[0].x, inner[0].y, hz),
                new Vector3(inner[0].x, inner[0].y, -hz),
                Vector3.right, uvScale, planar: true);
            int last = ringVerts - 1;
            AddQuadOriented(verts, norms, uvs, tris,
                new Vector3(outer[last].x, outer[last].y, hz),
                new Vector3(outer[last].x, outer[last].y, -hz),
                new Vector3(inner[last].x, inner[last].y, -hz),
                new Vector3(inner[last].x, inner[last].y, hz),
                Vector3.left, uvScale, planar: true);

            return BuildMesh("DFEntranceArch", verts, norms, uvs, tris);
        }

        /// <summary>
        /// Organic low-poly faceted cliff / boulder. Flat-shaded triangles, triplanar UVs,
        /// flat/sunken bottom so the mesh sits firmly in the ground.
        /// </summary>
        public static Mesh CreateFacetedRockMesh(Vector3 radii, int seed, float uvScale = 0.45f)
        {
            if (uvScale < 0.001f)
                uvScale = 0.45f;

            int latSegs = 6;
            int lonSegs = 8;
            var rng = new System.Random(seed);

            var points = new List<Vector3>();
            points.Add(new Vector3(0f, radii.y, 0f)); // north pole
            for (int lat = 1; lat < latSegs; lat++)
            {
                float v = lat / (float)latSegs;
                float phi = v * Mathf.PI;
                for (int lon = 0; lon < lonSegs; lon++)
                {
                    float u = lon / (float)lonSegs;
                    float theta = u * Mathf.PI * 2f;
                    float nx = Mathf.Sin(phi) * Mathf.Cos(theta);
                    float ny = Mathf.Cos(phi);
                    float nz = Mathf.Sin(phi) * Mathf.Sin(theta);
                    float jitter = 0.72f + (float)rng.NextDouble() * 0.45f;
                    float crag = 1f + ((float)rng.NextDouble() - 0.5f) * 0.35f * Mathf.Sin(phi);
                    Vector3 p = new Vector3(nx * radii.x * jitter * crag, ny * radii.y * jitter, nz * radii.z * jitter * crag);
                    points.Add(p);
                }
            }
            points.Add(new Vector3(0f, -radii.y * 0.15f, 0f));

            const float baseY = -0.35f;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 p = points[i];
                if (p.y < baseY)
                    p.y = baseY;
                if (p.y < 0f)
                    p.y = Mathf.Lerp(p.y, baseY, 0.55f);
                points[i] = p;
            }

            // Centroid for robust outward reference after bottom flattening.
            Vector3 centroid = Vector3.zero;
            for (int i = 0; i < points.Count; i++)
                centroid += points[i];
            centroid /= points.Count;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            System.Action<int, int, int> addOriented = (ia, ib, ic) =>
            {
                Vector3 a = points[ia];
                Vector3 b = points[ib];
                Vector3 c = points[ic];
                Vector3 mid = (a + b + c) / 3f;
                Vector3 outward = mid - centroid;
                // Sunken base facets: prefer -Y so the underside is not inverted.
                if (mid.y <= baseY + 0.05f && outward.y > -0.05f)
                    outward = Vector3.down;
                else if (outward.sqrMagnitude < 1e-8f)
                    outward = mid.sqrMagnitude > 1e-8f ? mid : Vector3.up;
                AddTriOriented(verts, norms, uvs, tris, a, b, c, outward, uvScale, triplanar: true);
            };

            // Top cap
            for (int lon = 0; lon < lonSegs; lon++)
            {
                int cur = 1 + lon;
                int next = 1 + ((lon + 1) % lonSegs);
                addOriented(0, cur, next);
            }

            // Middle quads as two tris
            for (int lat = 0; lat < latSegs - 2; lat++)
            {
                int row = 1 + lat * lonSegs;
                int nextRow = 1 + (lat + 1) * lonSegs;
                for (int lon = 0; lon < lonSegs; lon++)
                {
                    int a = row + lon;
                    int b = row + ((lon + 1) % lonSegs);
                    int c = nextRow + ((lon + 1) % lonSegs);
                    int d = nextRow + lon;
                    addOriented(a, b, c);
                    addOriented(a, c, d);
                }
            }

            // Bottom cap
            int south = points.Count - 1;
            int lastRow = 1 + (latSegs - 2) * lonSegs;
            for (int lon = 0; lon < lonSegs; lon++)
            {
                int cur = lastRow + lon;
                int next = lastRow + ((lon + 1) % lonSegs);
                addOriented(south, next, cur);
            }

            return BuildMesh("DFEntranceRock", verts, norms, uvs, tris);
        }

        /// <summary>
        /// Gabled / pitched roof with triangular front &amp; back pediments.
        /// Width along X, depth along Z, ridge height along Y. Origin at floor center of eaves.
        /// </summary>
        public static Mesh CreatePitchedRoofMesh(float width, float height, float depth, float uvScale = 0.45f)
        {
            if (uvScale < 0.001f)
                uvScale = 0.45f;

            float hx = width * 0.5f;
            float hz = depth * 0.5f;

            Vector3 eavesFL = new Vector3(-hx, 0f, hz);
            Vector3 eavesFR = new Vector3(hx, 0f, hz);
            Vector3 eavesBL = new Vector3(-hx, 0f, -hz);
            Vector3 eavesBR = new Vector3(hx, 0f, -hz);
            Vector3 ridgeF = new Vector3(0f, height, hz);
            Vector3 ridgeB = new Vector3(0f, height, -hz);

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            // Left slope (−X / +Y)
            AddQuadOriented(verts, norms, uvs, tris,
                eavesFL, ridgeF, ridgeB, eavesBL,
                new Vector3(-1f, 0.5f, 0f), uvScale, planar: true);
            // Right slope (+X / +Y)
            AddQuadOriented(verts, norms, uvs, tris,
                eavesBR, ridgeB, ridgeF, eavesFR,
                new Vector3(1f, 0.5f, 0f), uvScale, planar: true);
            // Front pediment (+Z)
            AddTriOriented(verts, norms, uvs, tris,
                eavesFL, eavesFR, ridgeF, Vector3.forward, uvScale, planar: true);
            // Back pediment (−Z)
            AddTriOriented(verts, norms, uvs, tris,
                eavesBR, eavesBL, ridgeB, Vector3.back, uvScale, planar: true);
            // Underside (−Y)
            AddQuadOriented(verts, norms, uvs, tris,
                eavesFR, eavesFL, eavesBL, eavesBR,
                Vector3.down, uvScale, planar: true);

            return BuildMesh("DFEntrancePitchedRoof", verts, norms, uvs, tris);
        }

        // ---------------------------------------------------------------------
        // Orientation-checked triangle / quad helpers
        // ---------------------------------------------------------------------

        /// <summary>
        /// Append a triangle, swapping (v1, v2) — and their UVs — whenever
        /// Cross(v1-v0, v2-v0) points against <paramref name="expectedOutward"/>.
        /// </summary>
        static void AddTriOriented(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris,
            Vector3 v0, Vector3 v1, Vector3 v2, Vector3 expectedOutward, float uvScale,
            bool planar = false, bool triplanar = false)
        {
            Vector3 n = Vector3.Cross(v1 - v0, v2 - v0);
            if (Vector3.Dot(n, expectedOutward) < 0f)
            {
                Vector3 tmp = v1;
                v1 = v2;
                v2 = tmp;
                n = -n;
            }

            if (n.sqrMagnitude < 1e-12f)
                n = expectedOutward.sqrMagnitude > 1e-8f ? expectedOutward.normalized : Vector3.up;
            else
                n.Normalize();

            Vector2 uv0, uv1, uv2;
            if (triplanar || planar)
            {
                uv0 = PlanarUV(v0, n, uvScale);
                uv1 = PlanarUV(v1, n, uvScale);
                uv2 = PlanarUV(v2, n, uvScale);
            }
            else
            {
                uv0 = PlanarUV(v0, n, uvScale);
                uv1 = PlanarUV(v1, n, uvScale);
                uv2 = PlanarUV(v2, n, uvScale);
            }

            int bi = verts.Count;
            verts.Add(v0); norms.Add(n); uvs.Add(uv0);
            verts.Add(v1); norms.Add(n); uvs.Add(uv1);
            verts.Add(v2); norms.Add(n); uvs.Add(uv2);
            tris.Add(bi); tris.Add(bi + 1); tris.Add(bi + 2);
        }

        /// <summary>
        /// Same as AddTriOriented but with caller-supplied UVs that travel with
        /// the swapped vertices (keeps perimeter unwraps from mirroring).
        /// </summary>
        static void AddTriOrientedExplicitUV(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris,
            Vector3 v0, Vector3 v1, Vector3 v2,
            Vector2 uv0, Vector2 uv1, Vector2 uv2,
            Vector3 expectedOutward)
        {
            Vector3 n = Vector3.Cross(v1 - v0, v2 - v0);
            if (Vector3.Dot(n, expectedOutward) < 0f)
            {
                Vector3 tmpV = v1; v1 = v2; v2 = tmpV;
                Vector2 tmpU = uv1; uv1 = uv2; uv2 = tmpU;
                n = -n;
            }

            if (n.sqrMagnitude < 1e-12f)
                n = expectedOutward.sqrMagnitude > 1e-8f ? expectedOutward.normalized : Vector3.up;
            else
                n.Normalize();

            int bi = verts.Count;
            verts.Add(v0); norms.Add(n); uvs.Add(uv0);
            verts.Add(v1); norms.Add(n); uvs.Add(uv1);
            verts.Add(v2); norms.Add(n); uvs.Add(uv2);
            tris.Add(bi); tris.Add(bi + 1); tris.Add(bi + 2);
        }

        /// <summary>
        /// Append a flat-shaded quad (two tris) with orientation check on the
        /// first triangle; the second triangle inherits the same vertex order.
        /// Quad winding a→b→c→d; if Cross(b-a, d-a) fights expectedOutward,
        /// vertices become a→d→c→b (and UVs follow).
        /// </summary>
        static void AddQuadOriented(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 expectedOutward, float uvScale,
            bool planar = false)
        {
            Vector3 n = Vector3.Cross(b - a, d - a);
            if (Vector3.Dot(n, expectedOutward) < 0f)
            {
                // Reverse perimeter: a,b,c,d → a,d,c,b
                Vector3 tmp = b; b = d; d = tmp;
                n = -n;
            }

            if (n.sqrMagnitude < 1e-12f)
                n = expectedOutward.sqrMagnitude > 1e-8f ? expectedOutward.normalized : Vector3.up;
            else
                n.Normalize();

            Vector2 uva = PlanarUV(a, n, uvScale);
            Vector2 uvb = PlanarUV(b, n, uvScale);
            Vector2 uvc = PlanarUV(c, n, uvScale);
            Vector2 uvd = PlanarUV(d, n, uvScale);

            int bi = verts.Count;
            verts.Add(a); norms.Add(n); uvs.Add(uva);
            verts.Add(b); norms.Add(n); uvs.Add(uvb);
            verts.Add(c); norms.Add(n); uvs.Add(uvc);
            verts.Add(d); norms.Add(n); uvs.Add(uvd);
            tris.Add(bi); tris.Add(bi + 1); tris.Add(bi + 2);
            tris.Add(bi); tris.Add(bi + 2); tris.Add(bi + 3);
        }

        static void AddQuadOrientedExplicitUV(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d,
            Vector2 uva, Vector2 uvb, Vector2 uvc, Vector2 uvd,
            Vector3 expectedOutward)
        {
            Vector3 n = Vector3.Cross(b - a, d - a);
            if (Vector3.Dot(n, expectedOutward) < 0f)
            {
                Vector3 tmpV = b; b = d; d = tmpV;
                Vector2 tmpU = uvb; uvb = uvd; uvd = tmpU;
                n = -n;
            }

            if (n.sqrMagnitude < 1e-12f)
                n = expectedOutward.sqrMagnitude > 1e-8f ? expectedOutward.normalized : Vector3.up;
            else
                n.Normalize();

            int bi = verts.Count;
            verts.Add(a); norms.Add(n); uvs.Add(uva);
            verts.Add(b); norms.Add(n); uvs.Add(uvb);
            verts.Add(c); norms.Add(n); uvs.Add(uvc);
            verts.Add(d); norms.Add(n); uvs.Add(uvd);
            tris.Add(bi); tris.Add(bi + 1); tris.Add(bi + 2);
            tris.Add(bi); tris.Add(bi + 2); tris.Add(bi + 3);
        }

        static Vector2 PlanarUV(Vector3 pos, Vector3 normal, float uvScale)
        {
            Vector3 n = normal.normalized;
            float ax = Mathf.Abs(n.x);
            float ay = Mathf.Abs(n.y);
            float az = Mathf.Abs(n.z);
            if (ax >= ay && ax >= az)
                return new Vector2(pos.z / uvScale, pos.y / uvScale);
            if (ay >= ax && ay >= az)
                return new Vector2(pos.x / uvScale, pos.z / uvScale);
            return new Vector2(pos.x / uvScale, pos.y / uvScale);
        }

        static Mesh BuildMesh(string name, List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris)
        {
            return BuildMesh(name, verts.ToArray(), norms.ToArray(), uvs.ToArray(), tris.ToArray());
        }

        static Mesh BuildMesh(string name, Vector3[] verts, Vector3[] norms, Vector2[] uvs, int[] tris)
        {
            var mesh = new Mesh();
            mesh.name = name;
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            // Flat-shaded meshes use unique verts per face, so recalculated normals
            // match the winding-derived face normals and stay consistent with culling.
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
