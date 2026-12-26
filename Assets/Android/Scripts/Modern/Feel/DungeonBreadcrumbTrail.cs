// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Records player path inside dungeons into a capped circular buffer and renders
    /// a bright cyan dotted trail on the 3D dungeon automap layer (always-on-top).
    /// </summary>
    public class DungeonBreadcrumbTrail : MonoBehaviour
    {
        public static DungeonBreadcrumbTrail Instance { get; private set; }

        public const int MaxPoints = 1500;
        public const float RecordDistance = 1.1f;
        const float ProximitySkipDistance = 0.55f;
        const int ProximityLookback = 24;
        const float MarkerScale = 0.20f;

        // Bright cyan/ice-blue — contrasts against parchment walls, red player, green entrance, orange markers.
        static readonly Color TrailColor = new Color(0.28f, 0.90f, 1.0f, 0.88f);

        readonly Vector3[] points = new Vector3[MaxPoints];
        int count;
        int head; // next write index
        Vector3 lastRecorded = Vector3.positiveInfinity;

        GameObject trailRoot;
        GameObject[] markers;
        Material sharedMat;
        bool lastMapOpen;

        void Awake()
        {
            Instance = this;
        }

        void OnEnable()
        {
            PlayerEnterExit.OnTransitionDungeonExterior += OnLeaveDungeon;
            PlayerEnterExit.OnTransitionExterior += OnLeaveDungeon;
            PlayerEnterExit.OnTransitionInterior += OnLeaveDungeon;
            SaveLoadManager.OnStartLoad += OnStartLoad;
        }

        void OnDisable()
        {
            PlayerEnterExit.OnTransitionDungeonExterior -= OnLeaveDungeon;
            PlayerEnterExit.OnTransitionExterior -= OnLeaveDungeon;
            PlayerEnterExit.OnTransitionInterior -= OnLeaveDungeon;
            SaveLoadManager.OnStartLoad -= OnStartLoad;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            DestroyVisuals();
            if (sharedMat != null)
                Destroy(sharedMat);
        }

        void OnLeaveDungeon(PlayerEnterExit.TransitionEventArgs args)
        {
            Clear();
        }

        void OnStartLoad(SaveData_v1 saveData)
        {
            Clear();
        }

        public void Clear()
        {
            count = 0;
            head = 0;
            lastRecorded = Vector3.positiveInfinity;
            HideVisuals();
        }

        void Update()
        {
            if (GameManager.Instance == null || !GameManager.Instance.IsPlayingGame())
                return;

            bool inDungeon = GameManager.Instance.IsPlayerInsideDungeon || GameManager.Instance.IsPlayerInsideCastle;
            if (!inDungeon)
            {
                if (count > 0)
                    Clear();
                return;
            }

            RecordIfMoved();

            bool mapOpen = IsAutomapWindowOpen();
            if (mapOpen)
            {
                EnsureVisuals();
                SyncVisuals();
            }
            else if (lastMapOpen)
            {
                HideVisuals();
            }
            lastMapOpen = mapOpen;
        }

        void RecordIfMoved()
        {
            Transform player = GameManager.Instance.PlayerObject != null
                ? GameManager.Instance.PlayerObject.transform
                : null;
            if (player == null)
                return;

            Vector3 pos = player.position;
            if (float.IsPositiveInfinity(lastRecorded.x) || Vector3.Distance(pos, lastRecorded) >= RecordDistance)
            {
                // Skip stacking blobs when backtracking over recent trail points.
                if (IsNearRecentPoint(pos))
                    return;

                points[head] = pos;
                head = (head + 1) % MaxPoints;
                if (count < MaxPoints)
                    count++;
                lastRecorded = pos;
            }
        }

        bool IsNearRecentPoint(Vector3 pos)
        {
            int lookback = count < ProximityLookback ? count : ProximityLookback;
            for (int i = 1; i <= lookback; i++)
            {
                int idx = (head - i + MaxPoints) % MaxPoints;
                if (Vector3.Distance(pos, points[idx]) < ProximitySkipDistance)
                    return true;
            }
            return false;
        }

        public static bool IsAutomapWindowOpen()
        {
            if (DaggerfallUI.UIManager == null)
                return false;
            return DaggerfallUI.UIManager.TopWindow is DaggerfallAutomapWindow;
        }

        void EnsureVisuals()
        {
            Automap automap = Automap.instance;
            if (automap == null)
                return;

            if (trailRoot == null)
            {
                GameObject parent = GameObject.Find("Automap/InteriorAutomap");
                trailRoot = new GameObject("ModernFeelBreadcrumbs");
                if (parent != null)
                    trailRoot.transform.SetParent(parent.transform, true);
                trailRoot.layer = automap.LayerAutomap;
            }

            if (sharedMat == null)
                sharedMat = CreateTrailMaterial();

            if (markers == null || markers.Length != MaxPoints)
            {
                DestroyMarkersOnly();
                markers = new GameObject[MaxPoints];
                for (int i = 0; i < MaxPoints; i++)
                {
                    GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    go.name = "Breadcrumb_" + i;
                    go.transform.SetParent(trailRoot.transform, false);
                    go.transform.localScale = Vector3.one * MarkerScale;
                    go.layer = automap.LayerAutomap;

                    // No physics on automap layer
                    var col = go.GetComponent<Collider>();
                    if (col != null)
                        Destroy(col);

                    var mr = go.GetComponent<MeshRenderer>();
                    if (mr != null)
                    {
                        mr.sharedMaterial = sharedMat;
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                    }

                    go.SetActive(false);
                    markers[i] = go;
                }
            }
            else
            {
                // Keep layer in sync if Automap remaps
                int layer = automap.LayerAutomap;
                if (trailRoot.layer != layer)
                {
                    trailRoot.layer = layer;
                    for (int i = 0; i < markers.Length; i++)
                    {
                        if (markers[i] != null)
                            markers[i].layer = layer;
                    }
                }
            }
        }

        void SyncVisuals()
        {
            if (markers == null)
                return;

            // Oldest → newest: head-count .. head-1 (mod)
            for (int i = 0; i < MaxPoints; i++)
            {
                if (i < count)
                {
                    int idx = (head - count + i + MaxPoints) % MaxPoints;
                    markers[i].transform.position = points[idx];
                    if (!markers[i].activeSelf)
                        markers[i].SetActive(true);
                }
                else if (markers[i].activeSelf)
                {
                    markers[i].SetActive(false);
                }
            }
        }

        void HideVisuals()
        {
            if (markers == null)
                return;
            for (int i = 0; i < markers.Length; i++)
            {
                if (markers[i] != null && markers[i].activeSelf)
                    markers[i].SetActive(false);
            }
        }

        void DestroyMarkersOnly()
        {
            if (markers == null)
                return;
            for (int i = 0; i < markers.Length; i++)
            {
                if (markers[i] != null)
                    Destroy(markers[i]);
            }
            markers = null;
        }

        void DestroyVisuals()
        {
            DestroyMarkersOnly();
            if (trailRoot != null)
            {
                Destroy(trailRoot);
                trailRoot = null;
            }
        }

        static Material CreateTrailMaterial()
        {
            Material mat = null;

            // Prefer Resources material so Android builds never strip the custom shader.
            Material template = Resources.Load<Material>("AutomapTrailDot");
            if (template != null)
            {
                mat = new Material(template);
            }
            else
            {
                Shader shader = Shader.Find("Daggerfall/AutomapTrailDot");
                if (shader == null)
                    shader = Shader.Find("Sprites/Default");
                if (shader == null)
                    shader = Shader.Find("Unlit/Transparent");
                if (shader == null)
                    shader = Shader.Find("Standard");

                mat = new Material(shader);
                if (shader != null && shader.name == "Standard")
                {
                    mat.SetFloat("_Mode", 3f);
                    mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    mat.SetInt("_ZWrite", 0);
                    mat.DisableKeyword("_ALPHATEST_ON");
                    mat.EnableKeyword("_ALPHABLEND_ON");
                    mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    mat.renderQueue = 3000;
                }
            }

            mat.SetColor("_Color", TrailColor);
            mat.color = TrailColor;
            return mat;
        }

        /// <summary>
        /// Called from DungeonAutomapEnhancer while the map is open (optional nudge).
        /// </summary>
        public void NotifyAutomapOpen()
        {
            EnsureVisuals();
            SyncVisuals();
        }
    }
}
