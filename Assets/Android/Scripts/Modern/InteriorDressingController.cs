// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Utility;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Deterministic per-building interior dressing: mood lighting + native ARENA2 prop clutter.
    /// Seeded by (locationId, buildingKey) so each tavern/shop/guild keeps a stable personality.
    /// </summary>
    public class InteriorDressingController : MonoBehaviour
    {
        public static InteriorDressingController Instance { get; private set; }

        const string DressingRootName = "InteriorDressing";
        const float DoorClearRadius = 1.8f;

        GameObject dressingRoot;
        readonly List<Light> moodLights = new List<Light>(4);
        int activeLocationId;
        int activeBuildingKey = -1;

        // Interior flat archives / records — tasteful native clutter (bottles, crates, plants, candelabras)
        static readonly int[][] PropSets =
        {
            new[] { 200, 7 },  // clutter
            new[] { 200, 8 },
            new[] { 200, 9 },
            new[] { 200, 10 },
            new[] { 210, 1 },  // candle / lamp
            new[] { 210, 3 },
            new[] { 210, 8 },
            new[] { 253, 10 }, // plant / décor
            new[] { 253, 17 },
            new[] { 253, 18 },
            new[] { 253, 41 },
            new[] { 253, 48 },
        };

        void Awake()
        {
            Instance = this;
            PlayerEnterExit.OnTransitionInterior += OnTransitionInterior;
            PlayerEnterExit.OnTransitionExterior += OnLeaveInterior;
            PlayerEnterExit.OnTransitionDungeonInterior += OnLeaveInterior;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            PlayerEnterExit.OnTransitionInterior -= OnTransitionInterior;
            PlayerEnterExit.OnTransitionExterior -= OnLeaveInterior;
            PlayerEnterExit.OnTransitionDungeonInterior -= OnLeaveInterior;
            Cleanup();
        }

        void LateUpdate()
        {
            if (moodLights.Count == 0)
                return;
            float time = Time.time;
            for (int i = 0; i < moodLights.Count; i++)
            {
                Light L = moodLights[i];
                if (L == null || !L.enabled)
                    continue;
                float baseIntensity = L.name.Contains("Forge") ? 1.4f : 1.05f;
                float flicker = 1f + 0.07f * Mathf.Sin(time * 5.5f + i * 2.1f) + 0.04f * Mathf.Sin(time * 11.3f + i);
                L.intensity = baseIntensity * flicker;
            }
        }

        void OnLeaveInterior(PlayerEnterExit.TransitionEventArgs args)
        {
            Cleanup();
        }

        void OnTransitionInterior(PlayerEnterExit.TransitionEventArgs args)
        {
            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableInteriorDressing)
                return;

            Cleanup();

            DaggerfallInterior interior = args != null ? args.DaggerfallInterior : null;
            if (interior == null && GameManager.Instance != null && GameManager.Instance.PlayerEnterExit != null)
                interior = GameManager.Instance.PlayerEnterExit.Interior;
            if (interior == null)
                return;

            int locationId = 0;
            int buildingKey = 0;
            try
            {
                locationId = interior.BuildingData.LocationId;
                buildingKey = interior.EntryDoor.buildingKey;
            }
            catch
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null && GameManager.Instance.PlayerGPS.HasCurrentLocation)
                    locationId = GameManager.Instance.PlayerGPS.CurrentLocation.MapTableData.MapId & 0xffff;
                buildingKey = interior.EntryDoor.buildingKey;
            }

            activeLocationId = locationId;
            activeBuildingKey = buildingKey;

            DFLocation.BuildingTypes buildingType = interior.BuildingData.BuildingType;
            int seed = unchecked((locationId * 73856093) ^ (buildingKey * 19349663));
            var rng = new System.Random(seed);

            dressingRoot = new GameObject(DressingRootName);
            dressingRoot.transform.SetParent(interior.transform, false);

            ApplyMoodLighting(buildingType, interior.transform, rng);
            ScatterProps(buildingType, interior, rng);

            // Nudge ambient particle rig toward hearth/dust
            if (WorldAtmosphereController.Instance != null)
            {
                // AmbientParticleRig reads building type from PlayerEnterExit each LateUpdate
            }
        }

        void ApplyMoodLighting(DFLocation.BuildingTypes buildingType, Transform interiorRoot, System.Random rng)
        {
            Color tint;
            float range;
            float intensity;
            int count = 1;
            string tag = "Hearth";

            switch (buildingType)
            {
                case DFLocation.BuildingTypes.Tavern:
                    tint = new Color(1f, 0.55f, 0.28f);
                    range = 8f;
                    intensity = 1.2f;
                    count = 2;
                    tag = "Hearth";
                    break;
                case DFLocation.BuildingTypes.GuildHall:
                    // Mages guild — cool arcane violet-blue (guild halls vary; use violet as distinctive mood)
                    tint = new Color(0.55f, 0.45f, 1f);
                    range = 7f;
                    intensity = 1.0f;
                    count = 2;
                    tag = "Arcane";
                    break;
                case DFLocation.BuildingTypes.WeaponSmith:
                case DFLocation.BuildingTypes.Armorer:
                    tint = new Color(1f, 0.4f, 0.15f);
                    range = 7.5f;
                    intensity = 1.35f;
                    count = 1;
                    tag = "Forge";
                    break;
                case DFLocation.BuildingTypes.Temple:
                    tint = new Color(1f, 0.85f, 0.45f);
                    range = 9f;
                    intensity = 1.1f;
                    count = 2;
                    tag = "Temple";
                    break;
                case DFLocation.BuildingTypes.Alchemist:
                    tint = new Color(0.45f, 0.85f, 0.55f);
                    range = 6.5f;
                    intensity = 0.95f;
                    count = 1;
                    tag = "Alchemy";
                    break;
                case DFLocation.BuildingTypes.Bookseller:
                case DFLocation.BuildingTypes.Library:
                    tint = new Color(1f, 0.78f, 0.5f);
                    range = 7f;
                    intensity = 1.0f;
                    count = 1;
                    tag = "Lamp";
                    break;
                case DFLocation.BuildingTypes.Palace:
                    tint = new Color(1f, 0.9f, 0.7f);
                    range = 10f;
                    intensity = 1.05f;
                    count = 2;
                    tag = "Palace";
                    break;
                case DFLocation.BuildingTypes.GeneralStore:
                case DFLocation.BuildingTypes.ClothingStore:
                case DFLocation.BuildingTypes.PawnShop:
                case DFLocation.BuildingTypes.GemStore:
                default:
                    tint = new Color(1f, 0.7f, 0.4f);
                    range = 6.5f;
                    intensity = 0.95f;
                    count = 1;
                    tag = "Shop";
                    break;
            }

            // Place lights near corners of interior bounds — away from entry door
            Vector3 entryHint = Vector3.zero;
            try { entryHint = interiorRoot.InverseTransformPoint(GameManager.Instance.PlayerObject.transform.position); }
            catch { /* ignore */ }

            Bounds bounds = ComputeLocalBounds(interiorRoot);
            Vector3 center = bounds.center;
            Vector3 ext = bounds.extents;

            for (int i = 0; i < count; i++)
            {
                Vector3 corner;
                if (i == 0)
                    corner = center + new Vector3(-ext.x * 0.55f, -ext.y * 0.1f + 1.2f, -ext.z * 0.55f);
                else
                    corner = center + new Vector3(ext.x * 0.55f, -ext.y * 0.1f + 1.2f, ext.z * 0.55f);

                // Keep away from player entry
                if (Vector3.Distance(new Vector3(corner.x, 0, corner.z), new Vector3(entryHint.x, 0, entryHint.z)) < DoorClearRadius)
                    corner = center + new Vector3(ext.x * 0.4f * (i == 0 ? 1 : -1), 1.2f, 0f);

                // Slight deterministic jitter
                corner.x += ((seedByte(rng) / 255f) - 0.5f) * 0.8f;
                corner.z += ((seedByte(rng) / 255f) - 0.5f) * 0.8f;

                var go = new GameObject("InteriorMoodLight_" + tag + "_" + i);
                go.transform.SetParent(dressingRoot.transform, false);
                go.transform.localPosition = corner;
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = tint;
                light.range = range;
                light.intensity = intensity;
                light.shadows = DaggerfallUnity.Settings != null && DaggerfallUnity.Settings.InteriorLightShadows
                    ? LightShadows.Soft : LightShadows.None;
                light.renderMode = LightRenderMode.ForcePixel;
                moodLights.Add(light);
            }

            // Soft ambient warmth nudge via RenderSettings for this interior session
            // (WeatherManager sets black fog indoors; we only tint ambient lightly)
            try
            {
                Color ambient = RenderSettings.ambientLight;
                RenderSettings.ambientLight = Color.Lerp(ambient, tint, 0.12f);
            }
            catch { /* ignore */ }
        }

        void ScatterProps(DFLocation.BuildingTypes buildingType, DaggerfallInterior interior, System.Random rng)
        {
            int count;
            switch (buildingType)
            {
                case DFLocation.BuildingTypes.Tavern: count = 5; break;
                case DFLocation.BuildingTypes.GeneralStore:
                case DFLocation.BuildingTypes.WeaponSmith:
                case DFLocation.BuildingTypes.Armorer:
                case DFLocation.BuildingTypes.Alchemist:
                case DFLocation.BuildingTypes.Bookseller: count = 4; break;
                case DFLocation.BuildingTypes.Temple:
                case DFLocation.BuildingTypes.GuildHall:
                case DFLocation.BuildingTypes.Palace: count = 4; break;
                default: count = 3; break;
            }

            Bounds bounds = ComputeLocalBounds(interior.transform);
            Vector3 center = bounds.center;
            Vector3 ext = bounds.extents;
            Vector3 entryLocal = Vector3.zero;
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerObject != null)
                    entryLocal = interior.transform.InverseTransformPoint(GameManager.Instance.PlayerObject.transform.position);
            }
            catch { /* ignore */ }

            for (int i = 0; i < count; i++)
            {
                // Wall / corner anchors
                float side = i % 4;
                Vector3 local;
                if (side == 0) local = new Vector3(center.x - ext.x * 0.72f, 0.02f, center.z + ((seedByte(rng) / 255f) - 0.5f) * ext.z * 0.8f);
                else if (side == 1) local = new Vector3(center.x + ext.x * 0.72f, 0.02f, center.z + ((seedByte(rng) / 255f) - 0.5f) * ext.z * 0.8f);
                else if (side == 2) local = new Vector3(center.x + ((seedByte(rng) / 255f) - 0.5f) * ext.x * 0.8f, 0.02f, center.z - ext.z * 0.72f);
                else local = new Vector3(center.x + ((seedByte(rng) / 255f) - 0.5f) * ext.x * 0.8f, 0.02f, center.z + ext.z * 0.72f);

                Vector3 flat = local; flat.y = 0;
                Vector3 entryFlat = entryLocal; entryFlat.y = 0;
                if (Vector3.Distance(flat, entryFlat) < DoorClearRadius)
                    continue;

                int[] pair = PropSets[rng.Next(0, PropSets.Length)];
                // Bias candles for temples / guilds, crates for shops / smithies
                if (buildingType == DFLocation.BuildingTypes.Temple || buildingType == DFLocation.BuildingTypes.GuildHall)
                    pair = PropSets[4 + rng.Next(0, 3)]; // 210 lights
                else if (buildingType == DFLocation.BuildingTypes.WeaponSmith || buildingType == DFLocation.BuildingTypes.Armorer || buildingType == DFLocation.BuildingTypes.GeneralStore)
                    pair = PropSets[rng.Next(0, 4)]; // 200 clutter

                try
                {
                    GameObject go = GameObjectHelper.CreateDaggerfallBillboardGameObject(pair[0], pair[1], dressingRoot.transform);
                    if (go == null)
                        continue;
                    go.transform.localPosition = local;
                    var billboard = go.GetComponent<DaggerfallBillboard>();
                    if (billboard != null)
                        billboard.AlignToBase();
                    var col = go.GetComponent<Collider>();
                    if (col != null)
                        col.enabled = false;
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning("InteriorDressing: prop spawn failed — " + ex.Message);
                }
            }
        }

        static Bounds ComputeLocalBounds(Transform root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers == null || renderers.Length == 0)
                return new Bounds(Vector3.up, new Vector3(6f, 3f, 6f));

            Bounds b = new Bounds(root.InverseTransformPoint(renderers[0].bounds.center), Vector3.zero);
            for (int i = 0; i < renderers.Length; i++)
            {
                Bounds wb = renderers[i].bounds;
                Vector3 c = root.InverseTransformPoint(wb.center);
                // Approximate extents in local space
                b.Encapsulate(c + Vector3.right * wb.extents.x);
                b.Encapsulate(c - Vector3.right * wb.extents.x);
                b.Encapsulate(c + Vector3.forward * wb.extents.z);
                b.Encapsulate(c - Vector3.forward * wb.extents.z);
                b.Encapsulate(c + Vector3.up * wb.extents.y);
                b.Encapsulate(c - Vector3.up * wb.extents.y);
            }
            return b;
        }

        static int seedByte(System.Random rng)
        {
            return rng.Next(0, 256);
        }

        void Cleanup()
        {
            moodLights.Clear();
            if (dressingRoot != null)
            {
                Destroy(dressingRoot);
                dressingRoot = null;
            }
            activeBuildingKey = -1;
            activeLocationId = 0;
        }
    }
}
