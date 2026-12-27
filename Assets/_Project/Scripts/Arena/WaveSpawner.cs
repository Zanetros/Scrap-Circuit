using System;
using System.Collections.Generic;
using ScrapCircuit.Core;
using ScrapCircuit.Enemies;
using UnityEngine;
using UnityEngine.AI;

namespace ScrapCircuit.Arena
{
    /// <summary>
    /// Basic zero-GC pooled wave spawner.
    /// Pre-instantiates enemies once at Awake(), spawns one per spawn point each wave,
    /// and respawns the next wave after delayBetweenWaves once all active enemies are defeated.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WaveSpawner : MonoBehaviour
    {
        [Header("Wave Configuration")]
        [SerializeField] private GameObject enemyPrefab;
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField, Min(0f)] private float delayBetweenWaves = 2f;
        [SerializeField] private Transform playerTarget;

        private readonly List<GameObject> _pool = new List<GameObject>(8);
        private readonly Stack<GameObject> _available = new Stack<GameObject>(8);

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

            PrewarmPool();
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

        private void PrewarmPool()
        {
            if (enemyPrefab == null || spawnPoints == null || spawnPoints.Length == 0)
            {
                return;
            }

            int poolSize = spawnPoints.Length;
            for (int i = 0; i < poolSize; i++)
            {
                GameObject instance = Instantiate(enemyPrefab, transform);
                instance.name = $"{enemyPrefab.name}_Pooled_{i + 1}";
                instance.SetActive(false);

                PooledDespawnOnDeath despawn = instance.GetComponent<PooledDespawnOnDeath>();
                if (despawn != null)
                {
                    despawn.BindPoolRelease(OnEnemyDespawned);
                }

                _pool.Add(instance);
                _available.Push(instance);
            }
        }

        private void SpawnNextWave()
        {
            if (spawnPoints == null || spawnPoints.Length == 0 || _available.Count == 0)
            {
                return;
            }

            _currentWave++;
            _aliveCount = 0;

            for (int i = 0; i < spawnPoints.Length; i++)
            {
                if (_available.Count == 0)
                {
                    break;
                }

                Transform spawnPoint = spawnPoints[i];
                if (spawnPoint == null)
                {
                    continue;
                }

                GameObject enemy = _available.Pop();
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

                TorchEnemyController torchCtrl = enemy.GetComponent<TorchEnemyController>();
                if (torchCtrl != null && playerTarget != null)
                {
                    torchCtrl.SetTarget(playerTarget);
                }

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

        private void OnEnemyDespawned(GameObject enemy)
        {
            if (enemy == null || !enemy.activeSelf)
            {
                return;
            }

            enemy.SetActive(false);
            _available.Push(enemy);

            _aliveCount = Mathf.Max(0, _aliveCount - 1);
            if (_aliveCount == 0 && !_waitingForNextWave)
            {
                _waitingForNextWave = true;
                _nextWaveTimer = delayBetweenWaves;
            }
        }
    }
}
