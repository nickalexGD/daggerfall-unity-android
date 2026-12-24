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

            // 24 verts (unique normals + UVs per face)
            var verts = new Vector3[24];
            var norms = new Vector3[24];
            var uvs = new Vector2[24];
            var tris = new int[36];

            // +Z front
            verts[0] = new Vector3(-hx, -hy, hz); verts[1] = new Vector3(hx, -hy, hz);
            verts[2] = new Vector3(hx, hy, hz); verts[3] = new Vector3(-hx, hy, hz);
            for (int i = 0; i < 4; i++) norms[i] = Vector3.forward;
            // -Z back
            verts[4] = new Vector3(hx, -hy, -hz); verts[5] = new Vector3(-hx, -hy, -hz);
            verts[6] = new Vector3(-hx, hy, -hz); verts[7] = new Vector3(hx, hy, -hz);
            for (int i = 4; i < 8; i++) norms[i] = Vector3.back;
            // +X right
            verts[8] = new Vector3(hx, -hy, hz); verts[9] = new Vector3(hx, -hy, -hz);
            verts[10] = new Vector3(hx, hy, -hz); verts[11] = new Vector3(hx, hy, hz);
            for (int i = 8; i < 12; i++) norms[i] = Vector3.right;
            // -X left
            verts[12] = new Vector3(-hx, -hy, -hz); verts[13] = new Vector3(-hx, -hy, hz);
            verts[14] = new Vector3(-hx, hy, hz); verts[15] = new Vector3(-hx, hy, -hz);
            for (int i = 12; i < 16; i++) norms[i] = Vector3.left;
            // +Y top
            verts[16] = new Vector3(-hx, hy, hz); verts[17] = new Vector3(hx, hy, hz);
            verts[18] = new Vector3(hx, hy, -hz); verts[19] = new Vector3(-hx, hy, -hz);
            for (int i = 16; i < 20; i++) norms[i] = Vector3.up;
            // -Y bottom
            verts[20] = new Vector3(-hx, -hy, -hz); verts[21] = new Vector3(hx, -hy, -hz);
            verts[22] = new Vector3(hx, -hy, hz); verts[23] = new Vector3(-hx, -hy, hz);
            for (int i = 20; i < 24; i++) norms[i] = Vector3.down;

            for (int i = 0; i < 24; i++)
                uvs[i] = PlanarUV(verts[i], norms[i], uvScale);

            int t = 0;
            for (int f = 0; f < 6; f++)
            {
                int b = f * 4;
                tris[t++] = b; tris[t++] = b + 1; tris[t++] = b + 2;
                tris[t++] = b; tris[t++] = b + 2; tris[t++] = b + 3;
            }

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

            // Flat-shaded sides (4 verts/face) + top fan + bottom fan
            int flatVertCount = sides * 4 + 2 + sides * 2;
            var verts = new Vector3[flatVertCount];
            var norms = new Vector3[flatVertCount];
            var uvs = new Vector2[flatVertCount];
            var tris = new List<int>(sides * 12);
            int vi = 0;

            for (int i = 0; i < sides; i++)
            {
                float a0 = (i / (float)sides) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * bottomRadius, 0f, Mathf.Sin(a0) * bottomRadius);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * bottomRadius, 0f, Mathf.Sin(a1) * bottomRadius);
                Vector3 t0 = new Vector3(Mathf.Cos(a0) * topRadius, height, Mathf.Sin(a0) * topRadius);
                Vector3 t1 = new Vector3(Mathf.Cos(a1) * topRadius, height, Mathf.Sin(a1) * topRadius);
                Vector3 n = Vector3.Cross(b1 - b0, t0 - b0).normalized;
                if (Vector3.Dot(n, (b0 + b1) * 0.5f) < 0f)
                    n = -n;

                float u0 = (i / (float)sides) * (perimeter / uvScale);
                float u1 = ((i + 1) / (float)sides) * (perimeter / uvScale);

                verts[vi] = b0; norms[vi] = n; uvs[vi] = new Vector2(u0, 0f); vi++;
                verts[vi] = b1; norms[vi] = n; uvs[vi] = new Vector2(u1, 0f); vi++;
                verts[vi] = t1; norms[vi] = n; uvs[vi] = new Vector2(u1, vMax); vi++;
                verts[vi] = t0; norms[vi] = n; uvs[vi] = new Vector2(u0, vMax); vi++;

                int b = i * 4;
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
            }

            int topC = vi;
            verts[vi] = new Vector3(0f, height, 0f);
            norms[vi] = Vector3.up;
            uvs[vi] = new Vector2(0.5f, 0.5f);
            vi++;
            int topRing = vi;
            for (int i = 0; i < sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                verts[vi] = new Vector3(Mathf.Cos(a) * topRadius, height, Mathf.Sin(a) * topRadius);
                norms[vi] = Vector3.up;
                uvs[vi] = new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f);
                vi++;
            }
            for (int i = 0; i < sides; i++)
            {
                tris.Add(topC);
                tris.Add(topRing + i);
                tris.Add(topRing + ((i + 1) % sides));
            }

            int botC = vi;
            verts[vi] = new Vector3(0f, 0f, 0f);
            norms[vi] = Vector3.down;
            uvs[vi] = new Vector2(0.5f, 0.5f);
            vi++;
            int botRing = vi;
            for (int i = 0; i < sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                verts[vi] = new Vector3(Mathf.Cos(a) * bottomRadius, 0f, Mathf.Sin(a) * bottomRadius);
                norms[vi] = Vector3.down;
                uvs[vi] = new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f);
                vi++;
            }
            for (int i = 0; i < sides; i++)
            {
                tris.Add(botC);
                tris.Add(botRing + ((i + 1) % sides));
                tris.Add(botRing + i);
            }

            // Trim arrays if we over-allocated
            if (vi < verts.Length)
            {
                System.Array.Resize(ref verts, vi);
                System.Array.Resize(ref norms, vi);
                System.Array.Resize(ref uvs, vi);
            }

            return BuildMesh("DFEntranceOctCylinder", verts, norms, uvs, tris.ToArray());
        }

        /// <summary>
        /// Conical turret roof: base ring at y=0, apex at y=height.
        /// </summary>
        public static Mesh CreateConicalRoofMesh(float radius, float height, int sides = 8, float uvScale = 0.45f)
        {
            sides = Mathf.Max(3, sides);
            if (uvScale < 0.001f)
                uvScale = 0.45f;

            int vertCount = sides * 3 + sides + 1; // side tris (3 each) + bottom ring + center
            var verts = new List<Vector3>(vertCount);
            var norms = new List<Vector3>(vertCount);
            var uvs = new List<Vector2>(vertCount);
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
                Vector3 n = Vector3.Cross(p1 - p0, apex - p0).normalized;
                if (n.y < 0f) n = -n;

                float u0 = (i / (float)sides) * (perimeter / uvScale);
                float u1 = ((i + 1) / (float)sides) * (perimeter / uvScale);
                int b = verts.Count;
                verts.Add(p0); norms.Add(n); uvs.Add(new Vector2(u0, 0f));
                verts.Add(p1); norms.Add(n); uvs.Add(new Vector2(u1, 0f));
                verts.Add(apex); norms.Add(n); uvs.Add(new Vector2((u0 + u1) * 0.5f, vMax));
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
            }

            // Underside
            int botC = verts.Count;
            verts.Add(Vector3.zero); norms.Add(Vector3.down); uvs.Add(new Vector2(0.5f, 0.5f));
            int ring = verts.Count;
            for (int i = 0; i < sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
                norms.Add(Vector3.down);
                uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int i = 0; i < sides; i++)
            {
                tris.Add(botC);
                tris.Add(ring + ((i + 1) % sides));
                tris.Add(ring + i);
            }

            return BuildMesh("DFEntranceConeRoof", verts.ToArray(), norms.ToArray(), uvs.ToArray(), tris.ToArray());
        }

        /// <summary>
        /// Continuous semicircular stone archway in the X/Y plane, extruded along Z.
        /// Inner opening half-width = innerRadius; crown at y = innerRadius.
        /// Place so springing line sits at the desired world height (local y=0 at springers).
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
            // Front/back faces + inner/outer extrusions + ends
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            // Build angle samples from 0 (right springer) to PI (left springer)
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

            // Helper to add a quad (flat-shaded)
            System.Action<Vector3, Vector3, Vector3, Vector3> addQuad = (a, b, c, d) =>
            {
                Vector3 n = Vector3.Cross(b - a, d - a).normalized;
                int baseIdx = verts.Count;
                verts.Add(a); norms.Add(n); uvs.Add(PlanarUV(a, n, uvScale));
                verts.Add(b); norms.Add(n); uvs.Add(PlanarUV(b, n, uvScale));
                verts.Add(c); norms.Add(n); uvs.Add(PlanarUV(c, n, uvScale));
                verts.Add(d); norms.Add(n); uvs.Add(PlanarUV(d, n, uvScale));
                tris.Add(baseIdx); tris.Add(baseIdx + 1); tris.Add(baseIdx + 2);
                tris.Add(baseIdx); tris.Add(baseIdx + 2); tris.Add(baseIdx + 3);
            };

            for (int i = 0; i < segments; i++)
            {
                Vector3 i0 = inner[i];
                Vector3 i1 = inner[i + 1];
                Vector3 o0 = outer[i];
                Vector3 o1 = outer[i + 1];

                // Front (+Z)
                addQuad(
                    new Vector3(o0.x, o0.y, hz),
                    new Vector3(o1.x, o1.y, hz),
                    new Vector3(i1.x, i1.y, hz),
                    new Vector3(i0.x, i0.y, hz));
                // Back (-Z)
                addQuad(
                    new Vector3(o1.x, o1.y, -hz),
                    new Vector3(o0.x, o0.y, -hz),
                    new Vector3(i0.x, i0.y, -hz),
                    new Vector3(i1.x, i1.y, -hz));
                // Outer extrude
                addQuad(
                    new Vector3(o0.x, o0.y, -hz),
                    new Vector3(o1.x, o1.y, -hz),
                    new Vector3(o1.x, o1.y, hz),
                    new Vector3(o0.x, o0.y, hz));
                // Inner extrude (opening)
                addQuad(
                    new Vector3(i1.x, i1.y, -hz),
                    new Vector3(i0.x, i0.y, -hz),
                    new Vector3(i0.x, i0.y, hz),
                    new Vector3(i1.x, i1.y, hz));
            }

            // Springer end caps (right at ang=0, left at ang=PI)
            addQuad(
                new Vector3(outer[0].x, outer[0].y, -hz),
                new Vector3(outer[0].x, outer[0].y, hz),
                new Vector3(inner[0].x, inner[0].y, hz),
                new Vector3(inner[0].x, inner[0].y, -hz));
            int last = ringVerts - 1;
            addQuad(
                new Vector3(outer[last].x, outer[last].y, hz),
                new Vector3(outer[last].x, outer[last].y, -hz),
                new Vector3(inner[last].x, inner[last].y, -hz),
                new Vector3(inner[last].x, inner[last].y, hz));

            return BuildMesh("DFEntranceArch", verts.ToArray(), norms.ToArray(), uvs.ToArray(), tris.ToArray());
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

            // Generate displaced sphere points, then flatten bottom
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
                    // Stronger displacement on mid-latitudes for craggy look
                    float crag = 1f + ((float)rng.NextDouble() - 0.5f) * 0.35f * Mathf.Sin(phi);
                    Vector3 p = new Vector3(nx * radii.x * jitter * crag, ny * radii.y * jitter, nz * radii.z * jitter * crag);
                    points.Add(p);
                }
            }
            // South pole — pull below origin so bottom is flat/sunken
            points.Add(new Vector3(0f, -radii.y * 0.15f, 0f));

            // Flatten anything below y=0 down to a sunken base plane
            const float baseY = -0.35f;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 p = points[i];
                if (p.y < baseY)
                    p.y = baseY;
                // Soft flatten lower hemisphere toward base
                if (p.y < 0f)
                    p.y = Mathf.Lerp(p.y, baseY, 0.55f);
                points[i] = p;
            }

            // Build triangles with flat normals (UV sphere topology)
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            System.Action<int, int, int> addTri = (ia, ib, ic) =>
            {
                Vector3 a = points[ia];
                Vector3 b = points[ib];
                Vector3 c = points[ic];
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                // Keep outward-facing
                Vector3 mid = (a + b + c) / 3f;
                if (Vector3.Dot(n, mid) < 0f)
                    n = -n;
                int baseIdx = verts.Count;
                verts.Add(a); norms.Add(n); uvs.Add(TriplanarUV(a, n, uvScale));
                verts.Add(b); norms.Add(n); uvs.Add(TriplanarUV(b, n, uvScale));
                verts.Add(c); norms.Add(n); uvs.Add(TriplanarUV(c, n, uvScale));
                tris.Add(baseIdx); tris.Add(baseIdx + 1); tris.Add(baseIdx + 2);
            };

            // Top cap
            for (int lon = 0; lon < lonSegs; lon++)
            {
                int cur = 1 + lon;
                int next = 1 + ((lon + 1) % lonSegs);
                addTri(0, cur, next);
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
                    addTri(a, b, c);
                    addTri(a, c, d);
                }
            }

            // Bottom cap
            int south = points.Count - 1;
            int lastRow = 1 + (latSegs - 2) * lonSegs;
            for (int lon = 0; lon < lonSegs; lon++)
            {
                int cur = lastRow + lon;
                int next = lastRow + ((lon + 1) % lonSegs);
                addTri(south, next, cur);
            }

            return BuildMesh("DFEntranceRock", verts.ToArray(), norms.ToArray(), uvs.ToArray(), tris.ToArray());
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

            // Roof planes + pediment triangles + underside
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

            System.Action<Vector3, Vector3, Vector3, Vector3> addQuad = (a, b, c, d) =>
            {
                Vector3 n = Vector3.Cross(b - a, d - a).normalized;
                int bi = verts.Count;
                verts.Add(a); norms.Add(n); uvs.Add(PlanarUV(a, n, uvScale));
                verts.Add(b); norms.Add(n); uvs.Add(PlanarUV(b, n, uvScale));
                verts.Add(c); norms.Add(n); uvs.Add(PlanarUV(c, n, uvScale));
                verts.Add(d); norms.Add(n); uvs.Add(PlanarUV(d, n, uvScale));
                tris.Add(bi); tris.Add(bi + 1); tris.Add(bi + 2);
                tris.Add(bi); tris.Add(bi + 2); tris.Add(bi + 3);
            };

            System.Action<Vector3, Vector3, Vector3> addTri = (a, b, c) =>
            {
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                int bi = verts.Count;
                verts.Add(a); norms.Add(n); uvs.Add(PlanarUV(a, n, uvScale));
                verts.Add(b); norms.Add(n); uvs.Add(PlanarUV(b, n, uvScale));
                verts.Add(c); norms.Add(n); uvs.Add(PlanarUV(c, n, uvScale));
                tris.Add(bi); tris.Add(bi + 1); tris.Add(bi + 2);
            };

            // Left slope
            addQuad(eavesFL, ridgeF, ridgeB, eavesBL);
            // Right slope
            addQuad(eavesBR, ridgeB, ridgeF, eavesFR);
            // Front pediment
            addTri(eavesFL, eavesFR, ridgeF);
            // Back pediment
            addTri(eavesBR, eavesBL, ridgeB);
            // Underside (eaves rectangle)
            addQuad(eavesFR, eavesFL, eavesBL, eavesBR);

            return BuildMesh("DFEntrancePitchedRoof", verts.ToArray(), norms.ToArray(), uvs.ToArray(), tris.ToArray());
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

        static Vector2 TriplanarUV(Vector3 pos, Vector3 normal, float uvScale)
        {
            // Weighted blend pick of dominant axis — same as planar for flat-shaded facets
            return PlanarUV(pos, normal, uvScale);
        }

        static Mesh BuildMesh(string name, Vector3[] verts, Vector3[] norms, Vector2[] uvs, int[] tris)
        {
            var mesh = new Mesh();
            mesh.name = name;
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
