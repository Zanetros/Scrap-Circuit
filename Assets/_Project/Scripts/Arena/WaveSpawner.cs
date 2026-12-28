using System;
using System.Collections.Generic;
using ScrapCircuit.Core;
using ScrapCircuit.Enemies;
using UnityEngine;
using UnityEngine.AI;

namespace ScrapCircuit.Arena
{
    [DisallowMultipleComponent]
    public sealed class WaveSpawner : MonoBehaviour
    {
        private struct PendingEnemySpawn
        {
            public GameObject Enemy;
            public Vector3 Position;
            public Quaternion Rotation;
            public EnemySpawnIndicator Indicator;
            public float Elapsed;
            public float Duration;
        }

        [Header("Wave Progression")]
        [SerializeField, Min(1)] private int maxWaves = 10;
        [SerializeField, Min(1)] private int startingEnemies = 4;
        [SerializeField, Min(0)] private int enemiesPerWaveIncrease = 1;
        [SerializeField, Min(0f)] private float waveIntervalSeconds = 4f;
        [SerializeField, Min(0f)] private float victoryDelay = 2f;

        [Header("Spawn Telegraph")]
        [SerializeField, Min(0f)] private float spawnTelegraphDuration = 1.25f;
        [SerializeField, Min(0.2f)] private float spawnIndicatorRadius = 1.05f;
        [SerializeField, Min(0.005f)] private float spawnIndicatorGroundOffset = 0.04f;
        [SerializeField] private Color spawnIndicatorRingColor = new Color(1f, 0.28f, 0.14f, 0.92f);
        [SerializeField] private Color spawnIndicatorFillColor = new Color(1f, 0.25f, 0.12f, 0.28f);

        [Header("Enemies & Spawns")]
        [SerializeField] private GameObject[] enemyPrefabs;
        [SerializeField] private float[] enemySpawnWeights;
        [SerializeField, Min(0.05f)] private float contactChaserSpawnWeight = 0.5f;
        [SerializeField, Min(0.05f)] private float jetpackEnemySpawnWeight = 0.65f;
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField, Min(0f)] private float spawnJitterRadius = 2.0f;
        [SerializeField] private Transform playerTarget;
        [SerializeField, HideInInspector] private int wavePoolSyncVersion;

        private Stack<GameObject>[] _poolsByType;
        private float[] _resolvedWeights;
        private int[] _availableCountsBuffer;
        private EnemySpawnIndicatorPool _indicatorPool;
        private readonly List<PendingEnemySpawn> _pendingSpawns = new List<PendingEnemySpawn>(32);
        private int[] _shuffledSpawnIndices;
        private readonly Dictionary<int, int> _instanceToTypeIndex = new Dictionary<int, int>(64);

        private int _currentWave;
        private int _aliveCount;
        private bool _waitingForNextWave;
        private bool _waitingForVictory;
        private bool _allWavesCompleted;
        private float _nextWaveTimer;
        private float _victoryTimer;

        public event Action<int, int> WaveStarted;
        public event Action AllWavesCleared;

        public int CurrentWave => _currentWave;
        public int MaxWaves => maxWaves;
        public int AliveCount => _aliveCount;
        public int PendingSpawnCount => _pendingSpawns.Count;
        public bool AllWavesCompleted => _allWavesCompleted;
        public float DelayBetweenWaves => waveIntervalSeconds;
        public float SpawnTelegraphDuration => spawnTelegraphDuration;
        public bool IsWaitingForNextWave => _waitingForNextWave;
        public float NextWaveTimeRemaining => _waitingForNextWave ? Mathf.Max(0f, _nextWaveTimer) : 0f;

        private void Awake()
        {
            if (playerTarget == null)
            {
                GameObject playerObj = GameObject.FindWithTag("Player");
                if (playerObj != null) playerTarget = playerObj.transform;
            }

            PrewarmPools();
            InitializeSpawnOrderBuffer();
        }

#if UNITY_EDITOR
        private const int CurrentWavePoolSyncVersion = 2;

        private void OnValidate() => SyncEditorWavePoolIfNeeded();

        internal void SyncEditorWavePoolIfNeeded()
        {
            if (wavePoolSyncVersion >= CurrentWavePoolSyncVersion) return;
            contactChaserSpawnWeight = 0.5f;
            if (WaveSpawnSelection.TryAutoRegisterNewEnemies(ref enemyPrefabs, ref enemySpawnWeights, contactChaserSpawnWeight, jetpackEnemySpawnWeight, forceSyncSpecialWeights: true))
            {
                wavePoolSyncVersion = CurrentWavePoolSyncVersion;
                UnityEditor.EditorUtility.SetDirty(this);
            }
        }
#endif

        private void Start() => SpawnNextWave();

        private void Update() => Tick(Time.deltaTime);

        public void Tick(float deltaTime)
        {
            if (_allWavesCompleted || deltaTime <= 0f)
            {
                return;
            }

            TickPendingSpawns(deltaTime);

            if (_waitingForVictory)
            {
                _victoryTimer -= deltaTime;
                if (_victoryTimer <= 0f)
                {
                    CompleteAllWaves();
                }

                return;
            }

            if (!_waitingForNextWave)
            {
                return;
            }

            _nextWaveTimer -= deltaTime;
            if (_nextWaveTimer <= 0f)
            {
                _waitingForNextWave = false;
                SpawnNextWave();
            }
        }

        public int GetEnemyCountForWave(int waveNumber)
        {
            return startingEnemies + Mathf.Max(0, waveNumber - 1) * enemiesPerWaveIncrease;
        }

        private void PrewarmPools()
        {
            if (enemyPrefabs == null || enemyPrefabs.Length == 0 || spawnPoints == null || spawnPoints.Length == 0)
            {
                return;
            }

            int typeCount = enemyPrefabs.Length;
            int maxWaveEnemies = GetEnemyCountForWave(maxWaves);
            _poolsByType = new Stack<GameObject>[typeCount];
            _resolvedWeights = new float[typeCount];
            _availableCountsBuffer = new int[typeCount];

            for (int typeIdx = 0; typeIdx < typeCount; typeIdx++)
            {
                _resolvedWeights[typeIdx] = WaveSpawnSelection.ResolveWeight(
                    enemyPrefabs,
                    enemySpawnWeights,
                    typeIdx,
                    contactChaserSpawnWeight,
                    jetpackEnemySpawnWeight);
                Stack<GameObject> stack = new Stack<GameObject>(maxWaveEnemies);
                _poolsByType[typeIdx] = stack;

                GameObject prefab = enemyPrefabs[typeIdx];
                if (prefab == null)
                {
                    continue;
                }

                for (int i = 0; i < maxWaveEnemies; i++)
                {
                    GameObject instance = Instantiate(prefab, transform);
                    instance.name = $"{prefab.name}_Pooled_{i + 1}";
                    instance.SetActive(false);

                    _instanceToTypeIndex[instance.GetInstanceID()] = typeIdx;

                    PooledDespawnOnDeath despawn = instance.GetComponent<PooledDespawnOnDeath>();
                    if (despawn != null)
                    {
                        despawn.BindPoolRelease(OnEnemyDespawned);
                    }

                    stack.Push(instance);
                }
            }

            _indicatorPool ??= new EnemySpawnIndicatorPool(transform);
            _indicatorPool.Prewarm(
                maxWaveEnemies,
                spawnIndicatorRadius,
                spawnIndicatorGroundOffset,
                spawnIndicatorRingColor,
                spawnIndicatorFillColor);
        }

        private void SpawnNextWave()
        {
            if (_allWavesCompleted || _currentWave >= maxWaves)
            {
                return;
            }

            if (spawnPoints == null || spawnPoints.Length == 0 || _poolsByType == null || _poolsByType.Length == 0)
            {
                return;
            }

            _currentWave++;
            int enemiesToSpawn = GetEnemyCountForWave(_currentWave);
            _aliveCount = 0;

            ShuffleSpawnIndices();

            for (int i = 0; i < enemiesToSpawn; i++)
            {
                int spawnIdx = _shuffledSpawnIndices != null && _shuffledSpawnIndices.Length == spawnPoints.Length
                    ? _shuffledSpawnIndices[i % _shuffledSpawnIndices.Length]
                    : i % spawnPoints.Length;

                Transform spawnPoint = spawnPoints[spawnIdx];
                if (spawnPoint == null)
                {
                    continue;
                }

                GameObject enemy = PopRandomAvailableEnemy();
                if (enemy == null)
                {
                    break;
                }

                Vector3 desiredPos = spawnPoint.position;
                if (i >= spawnPoints.Length && spawnJitterRadius > 0.05f)
                {
                    Vector2 jitter = UnityEngine.Random.insideUnitCircle * spawnJitterRadius;
                    desiredPos += new Vector3(jitter.x, 0f, jitter.y);
                }

                if (NavMesh.SamplePosition(desiredPos, out NavMeshHit navHit, 3.0f, NavMesh.AllAreas))
                {
                    desiredPos = navHit.position;
                }

                if (spawnTelegraphDuration > 0f)
                {
                    _indicatorPool ??= new EnemySpawnIndicatorPool(transform);
                    EnemySpawnIndicator indicator = _indicatorPool.Acquire(
                        spawnIndicatorRadius,
                        spawnIndicatorGroundOffset,
                        spawnIndicatorRingColor,
                        spawnIndicatorFillColor);
                    indicator.Show(desiredPos);
                    _pendingSpawns.Add(new PendingEnemySpawn
                    {
                        Enemy = enemy,
                        Position = desiredPos,
                        Rotation = spawnPoint.rotation,
                        Indicator = indicator,
                        Elapsed = 0f,
                        Duration = spawnTelegraphDuration
                    });
                }
                else
                {
                    ActivateSpawnedEnemy(enemy, desiredPos, spawnPoint.rotation);
                }
            }

            WaveStarted?.Invoke(_currentWave, maxWaves);
        }

        private void TickPendingSpawns(float deltaTime)
        {
            for (int i = _pendingSpawns.Count - 1; i >= 0; i--)
            {
                PendingEnemySpawn pending = _pendingSpawns[i];
                pending.Elapsed += deltaTime;

                float progress = pending.Duration > 0f
                    ? Mathf.Clamp01(pending.Elapsed / pending.Duration)
                    : 1f;

                if (pending.Indicator != null)
                {
                    pending.Indicator.SetProgress(progress);
                }

                if (pending.Elapsed >= pending.Duration)
                {
                    _indicatorPool?.Release(pending.Indicator);
                    _pendingSpawns.RemoveAt(i);
                    ActivateSpawnedEnemy(pending.Enemy, pending.Position, pending.Rotation);
                }
                else
                {
                    _pendingSpawns[i] = pending;
                }
            }
        }

        private void ActivateSpawnedEnemy(GameObject enemy, Vector3 position, Quaternion rotation)
        {
            if (enemy == null)
            {
                return;
            }

            enemy.transform.SetPositionAndRotation(position, rotation);

            if (enemy.TryGetComponent(out PooledDespawnOnDeath despawn)) despawn.PrepareForReuse();

            AssignTarget(enemy);
            enemy.SetActive(true);

            if (enemy.TryGetComponent(out NavMeshAgent agent) && agent.enabled) agent.Warp(position);

            _aliveCount++;
        }

        private void InitializeSpawnOrderBuffer()
        {
            if (spawnPoints == null || spawnPoints.Length == 0) return;

            _shuffledSpawnIndices = new int[spawnPoints.Length];
            for (int i = 0; i < _shuffledSpawnIndices.Length; i++) _shuffledSpawnIndices[i] = i;
        }

        private void ShuffleSpawnIndices()
        {
            if (_shuffledSpawnIndices == null || _shuffledSpawnIndices.Length != spawnPoints.Length) InitializeSpawnOrderBuffer();
            if (_shuffledSpawnIndices == null) return;

            for (int i = _shuffledSpawnIndices.Length - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                int temp = _shuffledSpawnIndices[i];
                _shuffledSpawnIndices[i] = _shuffledSpawnIndices[j];
                _shuffledSpawnIndices[j] = temp;
            }
        }

        private GameObject PopRandomAvailableEnemy()
        {
            int typeCount = _poolsByType.Length;
            for (int i = 0; i < typeCount; i++)
            {
                _availableCountsBuffer[i] = _poolsByType[i] != null ? _poolsByType[i].Count : 0;
            }

            int chosenIdx = WaveSpawnSelection.SelectWeightedTypeIndex(
                _resolvedWeights,
                _availableCountsBuffer,
                UnityEngine.Random.value);

            return chosenIdx >= 0 ? _poolsByType[chosenIdx].Pop() : null;
        }

        private void AssignTarget(GameObject enemy)
        {
            if (playerTarget == null)
            {
                return;
            }

            if (enemy.TryGetComponent(out TorchEnemyController torch)) torch.SetTarget(playerTarget);
            else if (enemy.TryGetComponent(out RivetGunnerController gunner)) gunner.SetTarget(playerTarget);
            else if (enemy.TryGetComponent(out ContactChaserEnemyController chaser)) chaser.SetTarget(playerTarget);
            else if (enemy.TryGetComponent(out JetpackMissileEnemyController jetpack)) jetpack.SetTarget(playerTarget);
        }

        private void OnEnemyDespawned(GameObject enemy)
        {
            if (enemy == null || !enemy.activeSelf)
            {
                return;
            }

            enemy.SetActive(false);

            if (_instanceToTypeIndex.TryGetValue(enemy.GetInstanceID(), out int typeIdx) &&
                _poolsByType != null &&
                typeIdx >= 0 &&
                typeIdx < _poolsByType.Length &&
                _poolsByType[typeIdx] != null)
            {
                _poolsByType[typeIdx].Push(enemy);
            }

            _aliveCount = Mathf.Max(0, _aliveCount - 1);
            if (_aliveCount == 0 && _pendingSpawns.Count == 0)
            {
                if (_currentWave >= maxWaves)
                {
                    if (!_allWavesCompleted && !_waitingForVictory)
                    {
                        if (victoryDelay <= 0f)
                        {
                            CompleteAllWaves();
                        }
                        else
                        {
                            _waitingForVictory = true;
                            _waitingForNextWave = false;
                            _victoryTimer = victoryDelay;
                        }
                    }
                }
                else if (!_waitingForNextWave)
                {
                    _waitingForNextWave = true;
                    _nextWaveTimer = waveIntervalSeconds;
                }
            }
        }

        private void CompleteAllWaves()
        {
            _allWavesCompleted = true;
            _waitingForNextWave = false;
            _waitingForVictory = false;
            AllWavesCleared?.Invoke();
        }
    }
}
