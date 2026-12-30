using System;
using ScrapCircuit.Core;
using UnityEngine;
using UnityEngine.Serialization;

namespace ScrapCircuit.Arena
{
    [Serializable]
    public struct StageEnemyEntry
    {
        public GameObject enemyPrefab;
        public GameObject modulePickupPrefab;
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

        [Header("Enemy Budget")]
        [SerializeField, Min(1f)] private float baseEnemyBudget = 4f;
        [SerializeField, Min(0f)] private float enemyBudgetPerRoom = 1.5f;
        [SerializeField, Min(1)] private int maxEnemiesPerRoom = 10;
        [SerializeField, Min(0.5f)] private float spawnTelegraphDuration = 1.35f;

        [Header("Room Clear Rewards")]
        [SerializeField, Range(0f, 1f)] private float moduleRewardChance = 0.7f;
        [SerializeField, Min(1)] private int minScrapReward = 10;
        [SerializeField, Min(1)] private int maxScrapReward = 25;

        [Header("Repair Station Scarcity")]
        [SerializeField, Min(0)] private int maxRepairStationsPerRun = 1;
        [SerializeField, Range(0f, 1f)] private float workshopRepairChance = 0.45f;

        [Header("Hand-Crafted Rooms & Prefabs")]
        [FormerlySerializedAs("roomShellPrefabs")]
        [SerializeField] private RoomShell[] roomPrefabs = Array.Empty<RoomShell>();
        [FormerlySerializedAs("bossRoomShellPrefab")]
        [SerializeField] private RoomShell bossRoomPrefab;
        [SerializeField] private StageEnemyEntry[] enemyPool = Array.Empty<StageEnemyEntry>();
        [SerializeField] private GameObject bossEnemyPrefab;
        [SerializeField] private RoomHazardPress hydraulicPressPrefab;
        [SerializeField] private RoomRepairStation repairStationPrefab;
        [SerializeField] private BossKeyPickup bossKeyPickupPrefab;
        [SerializeField] private ExtractionPad extractionPadPrefab;
        [SerializeField] private ScrapPickup scrapPickupPrefab;

        public string StageId => stageId;
        public string DisplayName => displayName;
        public string SceneName => sceneName;
        public string HubSceneName => hubSceneName;
        public string RequiredUnlockKeyId => requiredUnlockKeyId;
        public string BossRewardKeyId => bossRewardKeyId;
        public string BossRewardKeyDisplayName => bossRewardKeyDisplayName;
        public int NormalRoomCount => Mathf.Max(1, normalRoomCount);
        public int MaxEnemiesPerRoom => Mathf.Max(1, maxEnemiesPerRoom);
        public float SpawnTelegraphDuration => Mathf.Max(0.25f, spawnTelegraphDuration);

        public RoomShell[] RoomPrefabs => roomPrefabs;
        public RoomShell BossRoomPrefab => bossRoomPrefab;
        public StageEnemyEntry[] EnemyPool => enemyPool;
        public GameObject BossEnemyPrefab => bossEnemyPrefab;
        public RoomHazardPress HydraulicPressPrefab => hydraulicPressPrefab;
        public RoomRepairStation RepairStationPrefab => repairStationPrefab;
        public float ModuleRewardChance => Mathf.Clamp01(moduleRewardChance);
        public int MinScrapReward => Mathf.Max(1, minScrapReward);
        public int MaxScrapReward => Mathf.Max(MinScrapReward, maxScrapReward);
        public int MaxRepairStationsPerRun => Mathf.Max(0, maxRepairStationsPerRun);
        public float WorkshopRepairChance => Mathf.Clamp01(workshopRepairChance);
        public BossKeyPickup BossKeyPickupPrefab => bossKeyPickupPrefab;
        public ExtractionPad ExtractionPadPrefab => extractionPadPrefab;
        public ScrapPickup ScrapPickupPrefab => scrapPickupPrefab;

        public float GetEnemyBudget(int roomIndex, CircuitBusType activeBus, bool isOverloaded)
        {
            float baseBudget = Mathf.Max(1f, baseEnemyBudget + Mathf.Max(0, roomIndex) * enemyBudgetPerRoom);
            return baseBudget * CircuitBusInfo.GetProfile(activeBus).GetBudgetMultiplier(isOverloaded);
        }

        public float GetEnemySpeedMultiplier(CircuitBusType activeBus, bool isOverloaded)
        {
            return CircuitBusInfo.GetProfile(activeBus).GetSpeedMultiplier(isOverloaded);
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
