using System;
using System.Collections.Generic;
using ScrapCircuit.Core;
using ScrapCircuit.Enemies;
using UnityEngine;
using UnityEngine.AI;

namespace ScrapCircuit.Arena
{
    /// <summary>
    /// Zero-GC pooled wave spawner supporting multiple enemy types.
    /// Pre-warms a dedicated pool per enemy prefab and picks randomly among enemy types
    /// for each spawn point on every wave.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WaveSpawner : MonoBehaviour
    {
        [Header("Wave Configuration")]
        [SerializeField] private GameObject[] enemyPrefabs;
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField, Min(0f)] private float delayBetweenWaves = 2f;
        [SerializeField] private Transform playerTarget;

        private Stack<GameObject>[] _poolsByType;
        private readonly Dictionary<int, int> _instanceToTypeIndex = new Dictionary<int, int>(32);

        private int _currentWave;
        private int _aliveCount;
        private bool _waitingForNextWave;
        private float _nextWaveTimer;

        public event Action<int> WaveStarted;

        public int CurrentWave => _currentWave;
        public int AliveCount => _aliveCount;

        private void Awake()
        {
            if (playerTarget == null)
            {
                GameObject playerObj = GameObject.FindWithTag("Player");
                if (playerObj != null)
                {
                    playerTarget = playerObj.transform;
                }
            }

            PrewarmPools();
        }

        private void Start()
        {
            SpawnNextWave();
        }

        private void Update()
        {
            if (!_waitingForNextWave)
            {
                return;
            }

            _nextWaveTimer -= Time.deltaTime;
            if (_nextWaveTimer <= 0f)
            {
                _waitingForNextWave = false;
                SpawnNextWave();
            }
        }

        private void PrewarmPools()
        {
            if (enemyPrefabs == null || enemyPrefabs.Length == 0 || spawnPoints == null || spawnPoints.Length == 0)
            {
                return;
            }

            int typeCount = enemyPrefabs.Length;
            int perTypeCount = spawnPoints.Length;
            _poolsByType = new Stack<GameObject>[typeCount];

            for (int typeIdx = 0; typeIdx < typeCount; typeIdx++)
            {
                Stack<GameObject> stack = new Stack<GameObject>(perTypeCount);
                _poolsByType[typeIdx] = stack;

                GameObject prefab = enemyPrefabs[typeIdx];
                if (prefab == null)
                {
                    continue;
                }

                for (int i = 0; i < perTypeCount; i++)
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
        }

        private void SpawnNextWave()
        {
            if (spawnPoints == null || spawnPoints.Length == 0 || _poolsByType == null || _poolsByType.Length == 0)
            {
                return;
            }

            _currentWave++;
            _aliveCount = 0;

            for (int i = 0; i < spawnPoints.Length; i++)
            {
                Transform spawnPoint = spawnPoints[i];
                if (spawnPoint == null)
                {
                    continue;
                }

                GameObject enemy = PopRandomAvailableEnemy();
                if (enemy == null)
                {
                    break;
                }

                Vector3 spawnPos = spawnPoint.position;
                if (NavMesh.SamplePosition(spawnPos, out NavMeshHit navHit, 2.5f, NavMesh.AllAreas))
                {
                    spawnPos = navHit.position;
                }

                enemy.transform.SetPositionAndRotation(spawnPos, spawnPoint.rotation);

                PooledDespawnOnDeath despawn = enemy.GetComponent<PooledDespawnOnDeath>();
                if (despawn != null)
                {
                    despawn.PrepareForReuse();
                }

                AssignTarget(enemy);
                enemy.SetActive(true);

                NavMeshAgent agent = enemy.GetComponent<NavMeshAgent>();
                if (agent != null && agent.enabled)
                {
                    agent.Warp(spawnPos);
                }

                _aliveCount++;
            }

            WaveStarted?.Invoke(_currentWave);
        }

        private GameObject PopRandomAvailableEnemy()
        {
            int typeCount = _poolsByType.Length;
            int startIdx = UnityEngine.Random.Range(0, typeCount);

            for (int offset = 0; offset < typeCount; offset++)
            {
                int idx = (startIdx + offset) % typeCount;
                if (_poolsByType[idx] != null && _poolsByType[idx].Count > 0)
                {
                    return _poolsByType[idx].Pop();
                }
            }

            return null;
        }

        private void AssignTarget(GameObject enemy)
        {
            if (playerTarget == null)
            {
                return;
            }

            TorchEnemyController torch = enemy.GetComponent<TorchEnemyController>();
            if (torch != null)
            {
                torch.SetTarget(playerTarget);
                return;
            }

            RivetGunnerController gunner = enemy.GetComponent<RivetGunnerController>();
            if (gunner != null)
            {
                gunner.SetTarget(playerTarget);
            }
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
            if (_aliveCount == 0 && !_waitingForNextWave)
            {
                _waitingForNextWave = true;
                _nextWaveTimer = delayBetweenWaves;
            }
        }
    }
}
