// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Drop glowing floor markers (warm floor torch / chalk rune) at dungeon intersections.
    /// Pooled/capped (max 40), recycled oldest-first, cleaned on dungeon exit. Gamepad via Radial Wheel.
    /// </summary>
    public class DungeonWayfindingController : MonoBehaviour
    {
        public static DungeonWayfindingController Instance { get; private set; }

        public const int MaxMarkers = 40;
        const float MinPlaceDistance = 1.1f;
        const float MarkerHeight = 0.04f;

        readonly Queue<GameObject> markers = new Queue<GameObject>(MaxMarkers);
        readonly List<GameObject> markerList = new List<GameObject>(MaxMarkers);
        GameObject root;
        Material torchMat;
        Material chalkMat;
        Texture2D softGlowTex;
        Mesh torchMesh;
        Mesh chalkMesh;
        Vector3 lastPlacePos = new Vector3(float.MaxValue, 0, 0);
        int placeToggle; // alternate torch / chalk for visual variety

        void Awake()
        {
            Instance = this;
            PlayerEnterExit.OnTransitionDungeonExterior += OnLeaveDungeon;
            PlayerEnterExit.OnTransitionExterior += OnLeaveDungeon;
            PlayerEnterExit.OnTransitionInterior += OnLeaveDungeon;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            PlayerEnterExit.OnTransitionDungeonExterior -= OnLeaveDungeon;
            PlayerEnterExit.OnTransitionExterior -= OnLeaveDungeon;
            PlayerEnterExit.OnTransitionInterior -= OnLeaveDungeon;
            CleanupAll();
            DestroySharedAssets();
        }

        void LateUpdate()
        {
            if (!IsFeatureEnabled())
                return;
            if (GameManager.Instance == null || !GameManager.Instance.IsPlayerInsideDungeon)
                return;
            if (GameManager.IsGamePaused || RadialWheelController.IsOpen)
                return;

            // Subtle idle flicker on marker lights — no allocations
            float time = Time.time;
            for (int i = 0; i < markerList.Count; i++)
            {
                GameObject go = markerList[i];
                if (go == null)
                    continue;
                Light L = go.GetComponentInChildren<Light>();
                if (L == null || !L.enabled)
                    continue;
                float baseI = go.name.Contains("Chalk") ? 0.55f : 0.85f;
                L.intensity = baseI * (1f + 0.07f * Mathf.Sin(time * 4.5f + i * 1.3f));
            }
        }

        public static bool IsFeatureEnabled()
        {
            return DaggerfallUnity.Settings != null && DaggerfallUnity.Settings.EnableDungeonImmersion;
        }

        void OnLeaveDungeon(PlayerEnterExit.TransitionEventArgs args)
        {
            CleanupAll();
        }

        /// <summary>Drop a marker at the player's feet. Returns false if not in a dungeon or too close to last.</summary>
        public bool TryPlaceMarker()
        {
            if (!IsFeatureEnabled())
                return false;
            if (GameManager.Instance == null || !GameManager.Instance.IsPlayerInsideDungeon)
            {
                DaggerfallUI.AddHUDText("Waymarks only work inside dungeons", 2f);
                return false;
            }
            if (GameManager.Instance.PlayerObject == null)
                return false;

            Vector3 pos = GameManager.Instance.PlayerObject.transform.position;
            if (Vector3.Distance(pos, lastPlacePos) < MinPlaceDistance)
            {
                DaggerfallUI.AddHUDText("Marker already nearby", 1.5f);
                return false;
            }

            EnsureAssets();
            EnsureRoot();

            // Cap: recycle oldest
            if (markers.Count >= MaxMarkers)
            {
                GameObject old = markers.Dequeue();
                markerList.Remove(old);
                if (old != null)
                    Destroy(old);
            }

            bool chalk = (placeToggle++ % 2) == 1;
            GameObject marker = chalk ? BuildChalkMarker() : BuildTorchMarker();
            marker.transform.SetParent(root.transform, false);

            // Raycast down for floor
            Vector3 place = pos;
            RaycastHit hit;
            if (Physics.Raycast(pos + Vector3.up * 0.5f, Vector3.down, out hit, 3f, DFULayerMasks.CorporealMask))
                place = hit.point + Vector3.up * MarkerHeight;
            else
                place.y -= 0.9f; // approximate feet

            marker.transform.position = place;
            // Face a consistent world direction; chalk runes get a slight random yaw
            float yaw = chalk ? Random.Range(0f, 360f) : 0f;
            marker.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            markers.Enqueue(marker);
            markerList.Add(marker);
            lastPlacePos = place;

            DaggerfallUI.Instance.PlayOneShot(SoundClips.Ignite);
            DaggerfallUI.AddHUDText(chalk ? "Chalk mark placed" : "Floor torch placed", 1.5f);
            return true;
        }

        void EnsureRoot()
        {
            if (root != null)
                return;
            root = new GameObject("DungeonWayfindingMarkers");
            Object.DontDestroyOnLoad(root);
        }

        void CleanupAll()
        {
            while (markers.Count > 0)
            {
                GameObject go = markers.Dequeue();
                if (go != null)
                    Destroy(go);
            }
            markerList.Clear();
            if (root != null)
            {
                Destroy(root);
                root = null;
            }
            lastPlacePos = new Vector3(float.MaxValue, 0, 0);
        }

        void EnsureAssets()
        {
            if (softGlowTex == null)
                softGlowTex = BuildSoftGlowTexture(48);
            if (torchMat == null)
            {
                torchMat = CreateUnlitMat(new Color(1f, 0.7f, 0.35f, 0.95f), softGlowTex);
                chalkMat = CreateUnlitMat(new Color(0.75f, 0.9f, 1f, 0.9f), softGlowTex);
            }
            if (torchMesh == null)
                torchMesh = BuildTorchMesh();
            if (chalkMesh == null)
                chalkMesh = BuildChalkRuneMesh();
        }

        void DestroySharedAssets()
        {
            if (torchMat != null) Destroy(torchMat);
            if (chalkMat != null) Destroy(chalkMat);
            if (softGlowTex != null) Destroy(softGlowTex);
            if (torchMesh != null) Destroy(torchMesh);
            if (chalkMesh != null) Destroy(chalkMesh);
            torchMat = chalkMat = null;
            softGlowTex = null;
            torchMesh = chalkMesh = null;
        }

        GameObject BuildTorchMarker()
        {
            var go = new GameObject("Waymark_FloorTorch");
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = torchMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = torchMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            // Soft point light — warm, short range
            var lightGo = new GameObject("Glow");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.18f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.65f, 0.3f);
            light.range = 3.2f;
            light.intensity = 0.85f;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;

            // Billboard flame disc
            var flame = GameObject.CreatePrimitive(PrimitiveType.Quad);
            flame.name = "Flame";
            Object.Destroy(flame.GetComponent<Collider>());
            flame.transform.SetParent(go.transform, false);
            flame.transform.localPosition = new Vector3(0f, 0.22f, 0f);
            flame.transform.localScale = new Vector3(0.18f, 0.28f, 0.18f);
            var fmr = flame.GetComponent<MeshRenderer>();
            fmr.sharedMaterial = torchMat;
            fmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Face camera each frame via BillboardTowardsCamera
            flame.AddComponent<WaymarkBillboard>();

            return go;
        }

        GameObject BuildChalkMarker()
        {
            var go = new GameObject("Waymark_ChalkRune");
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = chalkMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = chalkMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var lightGo = new GameObject("Glow");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.7f, 0.85f, 1f);
            light.range = 2.4f;
            light.intensity = 0.55f;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;

            return go;
        }

        /// <summary>
        /// Small tapered torch stake + base disc. Outward-facing winding (Unity LH).
        /// </summary>
        static Mesh BuildTorchMesh()
        {
            // Reuse entrance mesh builder for the stake box + a flat disc base
            Mesh stake = DungeonEntranceMeshBuilder.CreateBoxMesh(new Vector3(0.06f, 0.28f, 0.06f), 1f);
            // Disc as a low flat box
            Mesh baseDisc = DungeonEntranceMeshBuilder.CreateBoxMesh(new Vector3(0.22f, 0.02f, 0.22f), 1f);

            var verts = new List<Vector3>(40);
            var norms = new List<Vector3>(40);
            var uvs = new List<Vector2>(40);
            var tris = new List<int>(60);

            AppendMesh(stake, new Vector3(0f, 0.16f, 0f), verts, norms, uvs, tris);
            AppendMesh(baseDisc, new Vector3(0f, 0.01f, 0f), verts, norms, uvs, tris);

            Object.Destroy(stake);
            Object.Destroy(baseDisc);

            var mesh = new Mesh { name = "WaymarkTorch" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Flat glowing chalk rune (octagon ring) lying on the floor. Outward-facing.
        /// </summary>
        static Mesh BuildChalkRuneMesh()
        {
            const int sides = 8;
            const float outer = 0.2f;
            const float inner = 0.11f;
            float y = 0.015f;

            var verts = new List<Vector3>(sides * 4);
            var norms = new List<Vector3>(sides * 4);
            var uvs = new List<Vector2>(sides * 4);
            var tris = new List<int>(sides * 6);

            for (int i = 0; i < sides; i++)
            {
                float a0 = (i / (float)sides) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;
                Vector3 o0 = new Vector3(Mathf.Cos(a0) * outer, y, Mathf.Sin(a0) * outer);
                Vector3 o1 = new Vector3(Mathf.Cos(a1) * outer, y, Mathf.Sin(a1) * outer);
                Vector3 i0 = new Vector3(Mathf.Cos(a0) * inner, y, Mathf.Sin(a0) * inner);
                Vector3 i1 = new Vector3(Mathf.Cos(a1) * inner, y, Mathf.Sin(a1) * inner);

                int b = verts.Count;
                // Top-facing quad (winding: o0, o1, i1 / o0, i1, i0) — normal +Y
                verts.Add(o0); verts.Add(o1); verts.Add(i1); verts.Add(i0);
                for (int n = 0; n < 4; n++) norms.Add(Vector3.up);
                uvs.Add(new Vector2(0, 0));
                uvs.Add(new Vector2(1, 0));
                uvs.Add(new Vector2(1, 1));
                uvs.Add(new Vector2(0, 1));
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
            }

            // Center diamond
            int c = verts.Count;
            float d = inner * 0.55f;
            verts.Add(new Vector3(0, y + 0.001f, d));
            verts.Add(new Vector3(d, y + 0.001f, 0));
            verts.Add(new Vector3(0, y + 0.001f, -d));
            verts.Add(new Vector3(-d, y + 0.001f, 0));
            for (int n = 0; n < 4; n++) norms.Add(Vector3.up);
            uvs.Add(new Vector2(0.5f, 1));
            uvs.Add(new Vector2(1, 0.5f));
            uvs.Add(new Vector2(0.5f, 0));
            uvs.Add(new Vector2(0, 0.5f));
            tris.Add(c); tris.Add(c + 1); tris.Add(c + 2);
            tris.Add(c); tris.Add(c + 2); tris.Add(c + 3);

            var mesh = new Mesh { name = "WaymarkChalkRune" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void AppendMesh(Mesh src, Vector3 offset, List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris)
        {
            int baseIndex = verts.Count;
            Vector3[] sv = src.vertices;
            Vector3[] sn = src.normals;
            Vector2[] su = src.uv;
            int[] st = src.triangles;
            for (int i = 0; i < sv.Length; i++)
            {
                verts.Add(sv[i] + offset);
                norms.Add(i < sn.Length ? sn[i] : Vector3.up);
                uvs.Add(i < su.Length ? su[i] : Vector2.zero);
            }
            for (int i = 0; i < st.Length; i++)
                tris.Add(st[i] + baseIndex);
        }

        static Material CreateUnlitMat(Color color, Texture2D tex)
        {
            Shader shader = Shader.Find("Unlit/Transparent") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
            var mat = new Material(shader);
            mat.color = color;
            if (tex != null && mat.HasProperty("_MainTex"))
                mat.mainTexture = tex;
            return mat;
        }

        static Texture2D BuildSoftGlowTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply(false, true);
            return tex;
        }
    }

    /// <summary>Lightweight Y-billboard for waymark flame / clue / note quads.</summary>
    public class WaymarkBillboard : MonoBehaviour
    {
        void LateUpdate()
        {
            Camera cam = GameManager.Instance != null ? GameManager.Instance.MainCamera : Camera.main;
            if (cam == null)
                return;
            // Cylindrical facing: preserve prior LookRotation(camera.forward) winding
            // (cam.forward ≈ -(camPos - spritePos) when looking at the sprite).
            Vector3 awayFromCamera = transform.position - cam.transform.position;
            awayFromCamera.y = 0f;
            if (awayFromCamera.sqrMagnitude < 0.001f)
                return;
            transform.rotation = Quaternion.LookRotation(awayFromCamera.normalized, Vector3.up);
        }
    }
}
