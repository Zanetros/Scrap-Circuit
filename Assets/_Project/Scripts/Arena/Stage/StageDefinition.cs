using System;
using ScrapCircuit.Core;
using UnityEngine;

namespace ScrapCircuit.Arena
{
    [Serializable]
    public struct StageObstacleEntry
    {
        public GameObject prefab;
        public Vector2Int footprint;
        [Min(0.01f)] public float weight;
        [Min(0)] public int maxPerRoom;

        public Vector2Int SanitizedFootprint => new Vector2Int(
            Mathf.Max(1, footprint.x),
            Mathf.Max(1, footprint.y));

        public float SanitizedWeight => Mathf.Max(0.01f, weight);
    }

    [Serializable]
    public struct StageEnemyEntry
    {
        public GameObject enemyPrefab;
        [Min(0.25f)] public float threatCost;
        [Min(0.01f)] public float weight;
        [Min(0)] public int minRoomIndex;
    }

    [CreateAssetMenu(fileName = "Stage_Factory", menuName = "Scrap Circuit/Arena/Stage Definition")]
    public sealed class StageDefinition : ScriptableObject
    {
        [Header("Identity & Progression")]
        [SerializeField] private string stageId = "stage_factory";
        [SerializeField] private string displayName = "Fase 1: A Fábrica";
        [SerializeField] private string sceneName = "Stage_Factory";
        [SerializeField] private string hubSceneName = "MainHub";
        [SerializeField] private string requiredUnlockKeyId = string.Empty;
        [SerializeField] private string bossRewardKeyId = "key_factory_boss";
        [SerializeField] private string bossRewardKeyDisplayName = "Chave do Setor 2";

        [Header("Circuit Rooms")]
        [SerializeField, Min(1)] private int normalRoomCount = 5;
        [SerializeField, Min(0)] private int minObstaclesPerRoom = 3;
        [SerializeField, Min(0)] private int maxObstaclesPerRoom = 5;
        [SerializeField, Range(0.05f, 0.35f)] private float maxObstacleCoverage = 0.1f;
        [SerializeField, Min(0)] private int anchorClearanceRadius = 1;
        [SerializeField, Min(0)] private int obstaclePadding = 1;

        [Header("Enemy Budget")]
        [SerializeField, Min(1f)] private float baseEnemyBudget = 4f;
        [SerializeField, Min(0f)] private float enemyBudgetPerRoom = 1.5f;
        [SerializeField, Min(1)] private int maxEnemiesPerRoom = 10;
        [SerializeField, Min(0.5f)] private float spawnTelegraphDuration = 1.35f;

        [Header("Prefabs & Pools")]
        [SerializeField] private RoomShell[] roomShellPrefabs = Array.Empty<RoomShell>();
        [SerializeField] private RoomShell bossRoomShellPrefab;
        [SerializeField] private StageObstacleEntry[] obstaclePool = Array.Empty<StageObstacleEntry>();
        [SerializeField] private StageEnemyEntry[] enemyPool = Array.Empty<StageEnemyEntry>();
        [SerializeField] private GameObject bossEnemyPrefab;
        [SerializeField] private RoomHazardPress hydraulicPressPrefab;
        [SerializeField] private RoomRepairStation repairStationPrefab;
        [SerializeField] private BossKeyPickup bossKeyPickupPrefab;
        [SerializeField] private ExtractionPad extractionPadPrefab;
        [SerializeField] private GameObject[] bonusModulePickupPrefabs = Array.Empty<GameObject>();

        public string StageId => stageId;
        public string DisplayName => displayName;
        public string SceneName => sceneName;
        public string HubSceneName => hubSceneName;
        public string RequiredUnlockKeyId => requiredUnlockKeyId;
        public string BossRewardKeyId => bossRewardKeyId;
        public string BossRewardKeyDisplayName => bossRewardKeyDisplayName;
        public int NormalRoomCount => Mathf.Max(1, normalRoomCount);
        public int MinObstaclesPerRoom => Mathf.Max(0, minObstaclesPerRoom);
        public int MaxObstaclesPerRoom => Mathf.Max(MinObstaclesPerRoom, maxObstaclesPerRoom);
        public float MaxObstacleCoverage => Mathf.Clamp(maxObstacleCoverage, 0.05f, 0.35f);
        public int AnchorClearanceRadius => Mathf.Max(0, anchorClearanceRadius);
        public int ObstaclePadding => Mathf.Max(0, obstaclePadding);
        public int MaxEnemiesPerRoom => Mathf.Max(1, maxEnemiesPerRoom);
        public float SpawnTelegraphDuration => Mathf.Max(0.25f, spawnTelegraphDuration);

        public RoomShell[] RoomShellPrefabs => roomShellPrefabs;
        public RoomShell BossRoomShellPrefab => bossRoomShellPrefab;
        public StageObstacleEntry[] ObstaclePool => obstaclePool;
        public StageEnemyEntry[] EnemyPool => enemyPool;
        public GameObject BossEnemyPrefab => bossEnemyPrefab;
        public RoomHazardPress HydraulicPressPrefab => hydraulicPressPrefab;
        public RoomRepairStation RepairStationPrefab => repairStationPrefab;
        public BossKeyPickup BossKeyPickupPrefab => bossKeyPickupPrefab;
        public ExtractionPad ExtractionPadPrefab => extractionPadPrefab;
        public GameObject[] BonusModulePickupPrefabs => bonusModulePickupPrefabs;

        public float GetEnemyBudget(int roomIndex, CircuitBusType activeBus, bool isOverloaded)
        {
            float baseBudget = Mathf.Max(1f, baseEnemyBudget + Mathf.Max(0, roomIndex) * enemyBudgetPerRoom);
            return baseBudget * CircuitBusInfo.GetProfile(activeBus).GetBudgetMultiplier(isOverloaded);
        }

        public float GetEnemySpeedMultiplier(CircuitBusType activeBus, bool isOverloaded)
        {
            return CircuitBusInfo.GetProfile(activeBus).GetSpeedMultiplier(isOverloaded);
        }

        public ObstacleSpec[] BuildObstacleSpecs()
        {
            if (obstaclePool == null || obstaclePool.Length == 0)
            {
                return Array.Empty<ObstacleSpec>();
            }

            var specs = new ObstacleSpec[obstaclePool.Length];
            for (int i = 0; i < obstaclePool.Length; i++)
            {
                StageObstacleEntry entry = obstaclePool[i];
                specs[i] = new ObstacleSpec(i, entry.SanitizedFootprint, entry.SanitizedWeight, entry.maxPerRoom);
            }

            return specs;
        }

        public EnemySpawnOption[] BuildEnemyOptions()
        {
            if (enemyPool == null || enemyPool.Length == 0)
            {
                return Array.Empty<EnemySpawnOption>();
            }

            var options = new EnemySpawnOption[enemyPool.Length];
            for (int i = 0; i < enemyPool.Length; i++)
            {
                StageEnemyEntry entry = enemyPool[i];
                options[i] = new EnemySpawnOption(i, entry.threatCost, entry.weight, entry.minRoomIndex);
            }

            return options;
        }
    }
}
