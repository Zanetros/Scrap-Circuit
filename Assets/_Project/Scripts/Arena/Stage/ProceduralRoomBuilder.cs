using System.Collections.Generic;
using ScrapCircuit.Core;
using UnityEngine;

namespace ScrapCircuit.Arena
{
    public sealed class BuiltRoomInstance
    {
        public RoomShell Shell { get; }
        public RoomLayout Layout { get; }
        public List<RoomHazardPress> Hazards { get; } = new List<RoomHazardPress>();
        public RoomRepairStation RepairStation { get; set; }

        public BuiltRoomInstance(RoomShell shell, RoomLayout layout)
        {
            Shell = shell;
            Layout = layout;
        }
    }

    [DisallowMultipleComponent]
    public sealed class ProceduralRoomBuilder : MonoBehaviour
    {
        [SerializeField] private Transform roomContainer;

        public BuiltRoomInstance BuildRoom(
            StageDefinition stage,
            int roomSeed,
            CircuitBusType activeBus,
            bool isOverloaded,
            bool isBossRoom,
            CircuitBusType bossDominantBus,
            IReadOnlyList<CircuitBusType> routedHistory)
        {
            ClearCurrentRoom();

            RoomShell shellPrefab = PickShellPrefab(stage, roomSeed, isBossRoom);
            if (shellPrefab == null)
            {
                Debug.LogError("[ProceduralRoomBuilder] Missing RoomShell prefab in StageDefinition.");
                return null;
            }

            Transform parent = EnsureContainer();
            RoomShell shell = Instantiate(shellPrefab, Vector3.zero, Quaternion.identity, parent);
            shell.name = isBossRoom ? "ActiveRoom_Boss" : $"ActiveRoom_Seed_{roomSeed}";

            CircuitBusType effectiveBus = isBossRoom ? bossDominantBus : activeBus;
            CircuitBusProfile busProfile = CircuitBusInfo.GetProfile(effectiveBus);

            shell.ApplyActiveBusVisual(effectiveBus, !isBossRoom && isOverloaded);
            shell.SetRoutingPanelActive(false);
            shell.ApplyBossSocketHistory(routedHistory);

            int hazardCount = busProfile.SpawnsHydraulicHazards && stage.HydraulicPressPrefab != null
                ? (isBossRoom ? 3 : (isOverloaded ? 4 : 2))
                : 0;

            var request = new RoomLayoutRequest
            {
                Width = shell.GridSize.x,
                Height = shell.GridSize.y,
                Seed = roomSeed,
                Anchors = shell.GetAnchors(isBossRoom),
                AnchorClearance = stage.AnchorClearanceRadius,
                Obstacles = stage.BuildObstacleSpecs(),
                MinObstacles = isBossRoom ? Mathf.Min(2, stage.MinObstaclesPerRoom) : stage.MinObstaclesPerRoom,
                MaxObstacles = isBossRoom ? Mathf.Min(3, stage.MaxObstaclesPerRoom) : stage.MaxObstaclesPerRoom,
                MaxObstacleCoverage = isBossRoom ? 0.08f : stage.MaxObstacleCoverage,
                ObstaclePadding = stage.ObstaclePadding,
                SpawnCount = isBossRoom ? 4 : stage.MaxEnemiesPerRoom,
                MinSpawnDistanceFromEntry = 3,
                HazardCount = hazardCount
            };

            RoomLayout layout = RoomLayoutGenerator.Generate(request);
            var instance = new BuiltRoomInstance(shell, layout);

            SpawnObstacles(stage, shell, layout, roomSeed);
            SpawnHazards(stage, instance, isOverloaded && !isBossRoom);
            SpawnRepairStationIfNeeded(stage, instance, busProfile.SpawnsRepairStation, !isBossRoom && isOverloaded);

            Physics.SyncTransforms();
            shell.RebuildNavMesh();

            return instance;
        }

        public void ClearCurrentRoom()
        {
            if (roomContainer == null)
            {
                return;
            }

            for (int i = roomContainer.childCount - 1; i >= 0; i--)
            {
                GameObject child = roomContainer.GetChild(i).gameObject;
                if (Application.isPlaying)
                {
                    Destroy(child);
                }
                else
                {
                    DestroyImmediate(child);
                }
            }
        }

        private Transform EnsureContainer()
        {
            if (roomContainer == null)
            {
                var container = new GameObject("ActiveRoomContainer");
                container.transform.SetParent(transform, false);
                roomContainer = container.transform;
            }

            return roomContainer;
        }

        private static RoomShell PickShellPrefab(StageDefinition stage, int seed, bool isBossRoom)
        {
            if (isBossRoom && stage.BossRoomShellPrefab != null)
            {
                return stage.BossRoomShellPrefab;
            }

            RoomShell[] shells = stage.RoomShellPrefabs;
            if (shells == null || shells.Length == 0)
            {
                return stage.BossRoomShellPrefab;
            }

            var rng = new System.Random(seed ^ 0x1337);
            return shells[rng.Next(0, shells.Length)];
        }

        private static void SpawnObstacles(StageDefinition stage, RoomShell shell, RoomLayout layout, int seed)
        {
            StageObstacleEntry[] pool = stage.ObstaclePool;
            if (pool == null || pool.Length == 0)
            {
                return;
            }

            var rng = new System.Random(seed ^ 0x42F9);
            Transform root = shell.DynamicContentRoot;

            for (int i = 0; i < layout.Obstacles.Count; i++)
            {
                PlacedObstacle placed = layout.Obstacles[i];
                if (placed.PoolIndex < 0 || placed.PoolIndex >= pool.Length)
                {
                    continue;
                }

                GameObject prefab = pool[placed.PoolIndex].prefab;
                if (prefab == null)
                {
                    continue;
                }

                Vector3 worldCenter = shell.FootprintToWorldCenter(placed.Origin, placed.Footprint, 0f);
                Quaternion rotation = placed.Footprint.x == placed.Footprint.y
                    ? Quaternion.Euler(0f, rng.Next(0, 4) * 90f, 0f)
                    : Quaternion.identity;

                Instantiate(prefab, worldCenter, rotation, root);
            }
        }

        private static void SpawnHazards(StageDefinition stage, BuiltRoomInstance instance, bool overloaded)
        {
            if (stage.HydraulicPressPrefab == null || instance.Layout.HazardCells.Count == 0)
            {
                return;
            }

            Transform root = instance.Shell.DynamicContentRoot;
            for (int i = 0; i < instance.Layout.HazardCells.Count; i++)
            {
                Vector3 pos = instance.Shell.CellToWorld(instance.Layout.HazardCells[i], 0f);
                RoomHazardPress press = Instantiate(stage.HydraulicPressPrefab, pos, Quaternion.identity, root);
                press.ConfigureOverload(overloaded, 0.7f + i * 0.55f);
                instance.Hazards.Add(press);
            }
        }

        private static void SpawnRepairStationIfNeeded(
            StageDefinition stage,
            BuiltRoomInstance instance,
            bool shouldSpawn,
            bool isOverloaded)
        {
            if (!shouldSpawn || stage.RepairStationPrefab == null)
            {
                return;
            }

            Vector3 pos = instance.Shell.CellToWorld(instance.Shell.PanelCell, 0f) + new Vector3(0f, 0f, -1.6f);
            RoomRepairStation station = Instantiate(stage.RepairStationPrefab, pos, Quaternion.identity, instance.Shell.DynamicContentRoot);
            station.ConfigureOverload(isOverloaded);
            instance.RepairStation = station;
        }
    }
}
