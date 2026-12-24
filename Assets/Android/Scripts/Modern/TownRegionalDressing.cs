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
    /// Deterministic per-location dressing pass using only native ARENA2 billboard flats.
    /// Places tasteful, collision-safe scatter around plazas, street edges, outskirts,
    /// and atmospheric dungeon entrances. Never blocks doors or roads.
    /// </summary>
    public class TownRegionalDressing : MonoBehaviour
    {
        public static TownRegionalDressing Instance { get; private set; }

        const string DressingRootName = "TownRegionalDressing";
        const float DoorClearRadius = 2.4f;
        const float PropSpacing = 3.2f;

        readonly HashSet<int> dressedMapIds = new HashSet<int>();
        GameObject activeDressingRoot;
        ParticleSystem dungeonMist;
        Light dungeonTorchLeft;
        Light dungeonTorchRight;
        float torchFlickerPhase;
        Material mistMat;
        Texture2D softCircle;

        // Conservative native flat records (nature archives vary by climate — record indices are typical shrubs/trees/rocks)
        static readonly int[] NatureTreeRecords = { 0, 1, 2, 3, 4, 5 };
        static readonly int[] NatureShrubRecords = { 10, 11, 12, 13, 14 };
        static readonly int[] NatureRockRecords = { 20, 21, 22, 23 };
        static readonly int[] LightBrazierRecords = { 1, 3, 5, 8, 11 };
        // Exterior clutter flats commonly present in ARENA2
        static readonly int[] MiscCrateBarrelRecords = { 7, 8, 9, 10 }; // archive 200 subset used as clutter when available

        void Awake()
        {
            Instance = this;
            StreamingWorld.OnUpdateLocationGameObject += OnLocationUpdated;
            StreamingWorld.OnInitWorld += OnInitWorld;
            PlayerGPS.OnEnterLocationRect += OnEnterLocation;
            PlayerGPS.OnExitLocationRect += OnExitLocation;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            StreamingWorld.OnUpdateLocationGameObject -= OnLocationUpdated;
            StreamingWorld.OnInitWorld -= OnInitWorld;
            PlayerGPS.OnEnterLocationRect -= OnEnterLocation;
            PlayerGPS.OnExitLocationRect -= OnExitLocation;
            CleanupDressing();
            if (mistMat != null) Destroy(mistMat);
            if (softCircle != null) Destroy(softCircle);
        }

        void OnInitWorld()
        {
            dressedMapIds.Clear();
            CleanupDressing();
        }

        void OnExitLocation()
        {
            CleanupDressing();
        }

        void OnEnterLocation(DFLocation location)
        {
            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableTownRegionalDressing)
                return;
            TryDressLocation(location);
        }

        /// <summary>
        /// Re-apply dressing for the current streamed location (used by Visual Showcase).
        /// </summary>
        public void ForceRefreshCurrentLocation()
        {
            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableTownRegionalDressing)
                return;
            if (GameManager.Instance == null || GameManager.Instance.StreamingWorld == null)
                return;
            DaggerfallLocation current = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
            if (current == null)
                return;
            TryDressLocation(current.Summary.LegacyLocation, current.transform, force: true);
        }

        void Update()
        {
            if (dungeonTorchLeft == null && dungeonTorchRight == null)
                return;

            torchFlickerPhase += Time.unscaledDeltaTime;
            float flicker = 1f + 0.12f * Mathf.Sin(torchFlickerPhase * 7.3f)
                + 0.08f * Mathf.Sin(torchFlickerPhase * 13.1f + 1.7f);
            if (dungeonTorchLeft != null && dungeonTorchLeft.enabled)
                dungeonTorchLeft.intensity = 1.6f * flicker;
            if (dungeonTorchRight != null && dungeonTorchRight.enabled)
                dungeonTorchRight.intensity = 1.6f * (1f + 0.12f * Mathf.Sin(torchFlickerPhase * 7.3f + 0.9f)
                    + 0.08f * Mathf.Sin(torchFlickerPhase * 13.1f + 2.4f));
        }

        void OnLocationUpdated(GameObject locationObject, bool allowYield)
        {
            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableTownRegionalDressing)
                return;
            if (locationObject == null)
                return;
            DaggerfallLocation dfLoc = locationObject.GetComponent<DaggerfallLocation>();
            if (dfLoc == null)
                return;
            // Location GameObject was (re)built — always re-apply dressing under the new root
            TryDressLocation(dfLoc.Summary.LegacyLocation, locationObject.transform, force: true);
        }

        void TryDressLocation(DFLocation location, Transform locationTransform = null, bool force = false)
        {
            if (!location.Loaded)
                return;

            int mapId = location.MapTableData.MapId;
            if (!force && dressedMapIds.Contains(mapId) && activeDressingRoot != null)
                return;

            if (locationTransform == null)
            {
                if (GameManager.Instance == null || GameManager.Instance.StreamingWorld == null)
                    return;
                DaggerfallLocation current = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
                if (current == null || current.Summary.MapID != mapId)
                    return;
                locationTransform = current.transform;
            }

            CleanupDressing();
            activeDressingRoot = new GameObject(DressingRootName);
            activeDressingRoot.transform.SetParent(locationTransform, false);

            var type = location.MapTableData.LocationType;
            if (IsDungeonExterior(type) || type == DFRegion.LocationTypes.Graveyard || type == DFRegion.LocationTypes.Coven)
            {
                DressDungeonEntrance(location, locationTransform);
            }
            else if (TownTopographyController.IsTerraceEligible(type))
            {
                DressSettlement(location, locationTransform);
            }

            dressedMapIds.Add(mapId);
        }

        void DressSettlement(DFLocation location, Transform locationTransform)
        {
            int seed = location.MapTableData.MapId;
            var rng = new System.Random(seed);
            ClimateNatureSets nature = ClimateSwaps.FromAPITextureSet(location.Climate.NatureSet);
            int natureArchive = ClimateSwaps.GetNatureArchive(nature,
                DaggerfallUnity.Instance != null && DaggerfallUnity.Instance.WorldTime != null &&
                DaggerfallUnity.Instance.WorldTime.Now.SeasonValue == DaggerfallDateTime.Seasons.Winter
                    ? ClimateSeason.Winter : ClimateSeason.Summer);

            bool desert = nature == ClimateNatureSets.Desert || nature == ClimateNatureSets.SubTropical;
            bool mountain = nature == ClimateNatureSets.Mountains || nature == ClimateNatureSets.WoodlandHills;
            bool swamp = nature == ClimateNatureSets.Swamp || nature == ClimateNatureSets.HauntedWoodlands;
            bool wealthy = location.MapTableData.LocationType == DFRegion.LocationTypes.TownCity ||
                           location.MapTableData.LocationType == DFRegion.LocationTypes.HomeWealthy ||
                           location.MapTableData.LocationType == DFRegion.LocationTypes.ReligionTemple;

            int width = location.Exterior.ExteriorData.Width;
            int height = location.Exterior.ExteriorData.Height;
            DFPosition tilePos = TerrainHelper.GetLocationTerrainTileOrigin(location);
            Vector3 origin = new Vector3(tilePos.X * RMBLayout.RMBTileSide, 0f, tilePos.Y * RMBLayout.RMBTileSide);

            // Collect door positions (local to location) for clearance
            List<Vector3> doorPositions = CollectDoorPositions(locationTransform);

            int propBudget = wealthy ? 28 : (desert || mountain || swamp ? 18 : 22);
            propBudget = Mathf.Min(propBudget, 36);

            for (int i = 0; i < propBudget; i++)
            {
                int bx = rng.Next(0, Mathf.Max(1, width));
                int by = rng.Next(0, Mathf.Max(1, height));

                // Prefer edges / plazas: bias toward block margins
                float edge = (float)rng.NextDouble();
                float lx, lz;
                if (edge < 0.55f)
                {
                    // Street-edge of a block
                    bool alongX = rng.Next(0, 2) == 0;
                    if (alongX)
                    {
                        lx = origin.x + bx * RMBLayout.RMBSide + (float)rng.NextDouble() * RMBLayout.RMBSide;
                        lz = origin.z + by * RMBLayout.RMBSide + (rng.Next(0, 2) == 0 ? 1.2f : RMBLayout.RMBSide - 1.2f);
                    }
                    else
                    {
                        lx = origin.x + bx * RMBLayout.RMBSide + (rng.Next(0, 2) == 0 ? 1.2f : RMBLayout.RMBSide - 1.2f);
                        lz = origin.z + by * RMBLayout.RMBSide + (float)rng.NextDouble() * RMBLayout.RMBSide;
                    }
                }
                else
                {
                    // Outskirts ring just outside block grid
                    float side = rng.Next(0, 4);
                    if (side == 0) { lx = origin.x - 2.5f - (float)rng.NextDouble() * 4f; lz = origin.z + (float)rng.NextDouble() * height * RMBLayout.RMBSide; }
                    else if (side == 1) { lx = origin.x + width * RMBLayout.RMBSide + 2.5f + (float)rng.NextDouble() * 4f; lz = origin.z + (float)rng.NextDouble() * height * RMBLayout.RMBSide; }
                    else if (side == 2) { lx = origin.x + (float)rng.NextDouble() * width * RMBLayout.RMBSide; lz = origin.z - 2.5f - (float)rng.NextDouble() * 4f; }
                    else { lx = origin.x + (float)rng.NextDouble() * width * RMBLayout.RMBSide; lz = origin.z + height * RMBLayout.RMBSide + 2.5f + (float)rng.NextDouble() * 4f; }
                }

                Vector3 localPos = new Vector3(lx, 0f, lz);
                if (IsNearDoor(localPos, doorPositions, DoorClearRadius))
                    continue;

                int archive;
                int record;
                PickSettlementProp(rng, desert, mountain, swamp, wealthy, natureArchive, out archive, out record);
                SpawnFlat(archive, record, localPos, locationTransform);
            }

            // Market / tavern block clutter — small crate/barrel/lantern clusters near building edges
            int marketClusters = wealthy ? 4 : 2;
            for (int c = 0; c < marketClusters; c++)
            {
                int bx = rng.Next(0, Mathf.Max(1, width));
                int by = rng.Next(0, Mathf.Max(1, height));
                float baseX = origin.x + bx * RMBLayout.RMBSide + RMBLayout.RMBSide * 0.5f;
                float baseZ = origin.z + by * RMBLayout.RMBSide + RMBLayout.RMBSide * 0.5f;
                for (int k = 0; k < 3; k++)
                {
                    Vector3 lp = new Vector3(
                        baseX + ((float)rng.NextDouble() - 0.5f) * 6f,
                        0f,
                        baseZ + ((float)rng.NextDouble() - 0.5f) * 6f);
                    if (IsNearDoor(lp, doorPositions, DoorClearRadius + 0.5f))
                        continue;
                    int rec = MiscCrateBarrelRecords[rng.Next(0, MiscCrateBarrelRecords.Length)];
                    // Prefer lights archive lanterns mixed with misc clutter
                    if (k == 2)
                        SpawnFlat(TextureReader.LightsTextureArchive, LightBrazierRecords[rng.Next(0, LightBrazierRecords.Length)], lp, locationTransform);
                    else
                        SpawnFlat(200, rec, lp, locationTransform);
                }
            }
        }

        void DressDungeonEntrance(DFLocation location, Transform locationTransform)
        {
            int seed = location.MapTableData.MapId ^ 0x5f3759df;
            var rng = new System.Random(seed);
            ClimateNatureSets nature = ClimateSwaps.FromAPITextureSet(location.Climate.NatureSet);
            int natureArchive = ClimateSwaps.GetNatureArchive(nature, ClimateSeason.Summer);

            Vector3 doorPos;
            Vector3 doorNormal;
            if (!FindDungeonEntranceDoor(locationTransform, out doorPos, out doorNormal))
            {
                // Fallback: first collected door in local space, converted to world
                List<Vector3> doorPositions = CollectDoorPositions(locationTransform);
                if (doorPositions.Count == 0)
                    return;
                doorPos = locationTransform.TransformPoint(doorPositions[0]);
                doorNormal = locationTransform.forward;
            }

            doorNormal.y = 0f;
            if (doorNormal.sqrMagnitude < 0.0001f)
                doorNormal = Vector3.forward;
            doorNormal.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, doorNormal).normalized;

            List<Vector3> doorLocals = CollectDoorPositions(locationTransform);

            // Twin flanking braziers / standing torches — grounded, clear of the doorway path
            Vector3 leftBrazierWorld = GroundWorldPos(doorPos + doorNormal * 2.2f - right * 2.5f);
            Vector3 rightBrazierWorld = GroundWorldPos(doorPos + doorNormal * 2.2f + right * 2.5f);
            Vector3 leftBrazierLocal = locationTransform.InverseTransformPoint(leftBrazierWorld);
            Vector3 rightBrazierLocal = locationTransform.InverseTransformPoint(rightBrazierWorld);

            var leftFlat = SpawnFlat(
                TextureReader.LightsTextureArchive,
                LightBrazierRecords[rng.Next(0, LightBrazierRecords.Length)],
                leftBrazierLocal, locationTransform);
            var rightFlat = SpawnFlat(
                TextureReader.LightsTextureArchive,
                LightBrazierRecords[rng.Next(0, LightBrazierRecords.Length)],
                rightBrazierLocal, locationTransform);

            EnsureDungeonTorch(ref dungeonTorchLeft, "DungeonEntranceTorchL",
                (leftFlat != null ? leftFlat.transform.position : leftBrazierWorld) + Vector3.up * 1.5f);
            EnsureDungeonTorch(ref dungeonTorchRight, "DungeonEntranceTorchR",
                (rightFlat != null ? rightFlat.transform.position : rightBrazierWorld) + Vector3.up * 1.5f);

            // Weathered framing trees, dead trunks, and boulders flanking the approach
            for (int i = 0; i < 8; i++)
            {
                float side = (i % 2 == 0) ? -1f : 1f;
                float along = 4.5f + (i / 2) * 1.5f + (float)rng.NextDouble() * 0.8f;
                float lateral = 4f + (float)rng.NextDouble() * 3.5f;
                Vector3 world = GroundWorldPos(doorPos + doorNormal * along + right * (side * lateral));
                Vector3 lp = locationTransform.InverseTransformPoint(world);
                if (IsNearDoor(lp, doorLocals, DoorClearRadius + 1f))
                    continue;

                bool rock = rng.NextDouble() < 0.4;
                int record = rock
                    ? NatureRockRecords[rng.Next(0, NatureRockRecords.Length)]
                    : NatureTreeRecords[rng.Next(0, NatureTreeRecords.Length)];
                SpawnFlat(natureArchive, record, lp, locationTransform);
            }

            // Clearly visible rolling ground mist at the dungeon mouth
            Vector3 mistWorld = GroundWorldPos(doorPos + doorNormal * 1.5f);
            mistWorld.y += 0.5f;
            EnsureDungeonMist(locationTransform.InverseTransformPoint(mistWorld));
        }

        void EnsureDungeonTorch(ref Light torch, string name, Vector3 worldPos)
        {
            if (torch == null)
            {
                var go = new GameObject(name);
                go.transform.SetParent(activeDressingRoot != null ? activeDressingRoot.transform : transform, false);
                torch = go.AddComponent<Light>();
                torch.type = LightType.Point;
                torch.color = new Color(1f, 0.62f, 0.282f); // #FF9E48 warm amber-orange
                torch.range = 12f;
                torch.intensity = 1.6f;
                torch.shadows = LightShadows.None;
            }
            torch.transform.position = worldPos;
            torch.enabled = true;
        }

        void EnsureDungeonMist(Vector3 localPos)
        {
            if (activeDressingRoot == null)
                return;

            if (softCircle == null)
                softCircle = CreateSoftCircle(48);
            if (mistMat == null)
            {
                Shader shader = Shader.Find("Particles/Standard Unlit");
                if (shader == null) shader = Shader.Find("Legacy Shaders/Particles/Additive");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                mistMat = new Material(shader);
                mistMat.mainTexture = softCircle;
            }

            if (dungeonMist == null)
            {
                var go = new GameObject("DungeonEntranceMist");
                go.transform.SetParent(activeDressingRoot.transform, false);
                dungeonMist = go.AddComponent<ParticleSystem>();
                var rend = go.GetComponent<ParticleSystemRenderer>();
                if (rend != null)
                {
                    rend.material = mistMat;
                    rend.renderMode = ParticleSystemRenderMode.Billboard;
                    rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                var main = dungeonMist.main;
                main.loop = true;
                main.playOnAwake = true;
                main.maxParticles = 28;
                main.startLifetime = 7f;
                main.startSize = 1.8f;
                main.startSpeed = 0.08f;
                main.startColor = new Color(0.55f, 0.62f, 0.68f, 0.38f);
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var emission = dungeonMist.emission;
                emission.rateOverTime = 5f;
                var shape = dungeonMist.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(7f, 1.4f, 7f);
            }

            dungeonMist.transform.localPosition = localPos;
            if (!dungeonMist.isPlaying)
                dungeonMist.Play(true);
        }

        void PickSettlementProp(System.Random rng, bool desert, bool mountain, bool swamp, bool wealthy, int natureArchive, out int archive, out int record)
        {
            archive = natureArchive;
            if (desert || mountain)
            {
                record = NatureRockRecords[rng.Next(0, NatureRockRecords.Length)];
                if (rng.NextDouble() < 0.35)
                    record = NatureShrubRecords[rng.Next(0, NatureShrubRecords.Length)];
            }
            else if (swamp)
            {
                record = NatureTreeRecords[rng.Next(0, NatureTreeRecords.Length)];
                if (rng.NextDouble() < 0.3)
                    record = NatureShrubRecords[rng.Next(0, NatureShrubRecords.Length)];
            }
            else if (wealthy)
            {
                double roll = rng.NextDouble();
                if (roll < 0.55)
                    record = NatureTreeRecords[rng.Next(0, NatureTreeRecords.Length)];
                else if (roll < 0.85)
                    record = NatureShrubRecords[rng.Next(0, NatureShrubRecords.Length)];
                else
                {
                    archive = TextureReader.LightsTextureArchive;
                    record = LightBrazierRecords[rng.Next(0, LightBrazierRecords.Length)];
                }
            }
            else
            {
                record = rng.NextDouble() < 0.6
                    ? NatureShrubRecords[rng.Next(0, NatureShrubRecords.Length)]
                    : NatureTreeRecords[rng.Next(0, NatureTreeRecords.Length)];
            }
        }

        GameObject SpawnFlat(int archive, int record, Vector3 localPos, Transform locationTransform)
        {
            if (activeDressingRoot == null || locationTransform == null)
                return null;
            try
            {
                // Snap to terrain so props are not buried on sloped dungeon mounds
                Vector3 world = GroundWorldPos(locationTransform.TransformPoint(localPos));
                localPos = locationTransform.InverseTransformPoint(world);

                GameObject go = GameObjectHelper.CreateDaggerfallBillboardGameObject(archive, record, activeDressingRoot.transform);
                if (go == null)
                    return null;
                go.transform.localPosition = localPos;
                var billboard = go.GetComponent<DaggerfallBillboard>();
                if (billboard != null)
                    billboard.AlignToBase();

                // No collider blocking — ensure any collider is trigger or removed for safety
                var col = go.GetComponent<Collider>();
                if (col != null)
                    col.enabled = false;

                return go;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("TownRegionalDressing: failed to spawn flat " + archive + "/" + record + " — " + ex.Message);
                return null;
            }
        }

        /// <summary>
        /// Raycast down onto terrain/collision so props sit flush on the surface.
        /// </summary>
        static Vector3 GroundWorldPos(Vector3 worldPos)
        {
            RaycastHit hit;
            Vector3 origin = new Vector3(worldPos.x, worldPos.y + 60f, worldPos.z);
            if (Physics.Raycast(origin, Vector3.down, out hit, 200f))
                return hit.point;
            return worldPos;
        }

        /// <summary>
        /// Lowest ground-level dungeon entrance — same heuristic as VisualShowcase / StreamingWorld.
        /// </summary>
        static bool FindDungeonEntranceDoor(Transform locationTransform, out Vector3 worldPos, out Vector3 worldNormal)
        {
            worldPos = Vector3.zero;
            worldNormal = Vector3.forward;
            if (locationTransform == null)
                return false;

            int foundIndex = -1;
            float lowestHeight = float.MaxValue;
            DaggerfallStaticDoors foundCollection = null;
            DaggerfallStaticDoors[] doors = locationTransform.GetComponentsInChildren<DaggerfallStaticDoors>(true);
            for (int s = 0; s < doors.Length; s++)
            {
                DaggerfallStaticDoors collection = doors[s];
                if (collection == null || collection.Doors == null)
                    continue;
                for (int i = 0; i < collection.Doors.Length; i++)
                {
                    if (collection.Doors[i].doorType != DoorTypes.DungeonEntrance)
                        continue;
                    Vector3 pos = collection.GetDoorPosition(i);
                    if (pos.y < lowestHeight)
                    {
                        lowestHeight = pos.y;
                        foundCollection = collection;
                        foundIndex = i;
                    }
                }
            }

            if (foundCollection == null || foundIndex < 0)
                return false;

            worldPos = foundCollection.GetDoorPosition(foundIndex);
            worldNormal = foundCollection.GetDoorNormal(foundIndex);
            return true;
        }

        static List<Vector3> CollectDoorPositions(Transform locationTransform)
        {
            var list = new List<Vector3>(32);
            if (locationTransform == null)
                return list;

            DaggerfallStaticDoors[] doors = locationTransform.GetComponentsInChildren<DaggerfallStaticDoors>(true);
            for (int i = 0; i < doors.Length; i++)
            {
                if (doors[i] == null || doors[i].Doors == null)
                    continue;
                for (int d = 0; d < doors[i].Doors.Length; d++)
                {
                    // Instance GetDoorPosition returns true world space (static overload needs owner* set).
                    Vector3 world = doors[i].GetDoorPosition(d);
                    list.Add(locationTransform.InverseTransformPoint(world));
                }
            }
            return list;
        }

        static bool IsNearDoor(Vector3 localPos, List<Vector3> doors, float radius)
        {
            float r2 = radius * radius;
            for (int i = 0; i < doors.Count; i++)
            {
                Vector3 d = doors[i] - localPos;
                d.y = 0f;
                if (d.sqrMagnitude < r2)
                    return true;
            }
            return false;
        }

        static bool IsDungeonExterior(DFRegion.LocationTypes type)
        {
            return type == DFRegion.LocationTypes.DungeonKeep ||
                   type == DFRegion.LocationTypes.DungeonRuin ||
                   type == DFRegion.LocationTypes.DungeonLabyrinth;
        }

        void CleanupDressing()
        {
            if (activeDressingRoot != null)
            {
                Destroy(activeDressingRoot);
                activeDressingRoot = null;
            }
            dungeonMist = null;
            dungeonTorchLeft = null;
            dungeonTorchRight = null;
        }

        static Texture2D CreateSoftCircle(int size)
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
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    a *= a;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply(false, true);
            return tex;
        }
    }
}
