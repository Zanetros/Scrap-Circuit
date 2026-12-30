using System;
using System.Collections;
using System.Collections.Generic;
using ScrapCircuit.Core;
using ScrapCircuit.Enemies;
using UnityEngine;
using UnityEngine.AI;

namespace ScrapCircuit.Arena
{
    internal sealed class RoomEncounterSpawner
    {
        private readonly List<HealthComponent> _activeEnemies = new List<HealthComponent>();
        private readonly List<EnemySpawnIndicator> _activeIndicators = new List<EnemySpawnIndicator>();
        private readonly List<int> _spawnedEnemyPoolIndices = new List<int>();
        private readonly EnemySpawnIndicatorPool _indicatorPool;

        public event Action<int> AliveCountChanged;
        public event Action EncounterCleared;

        public int AliveCount => _activeEnemies.Count;
        public IReadOnlyList<int> SpawnedEnemyPoolIndices => _spawnedEnemyPoolIndices;

        public RoomEncounterSpawner(Transform poolParent)
        {
            _indicatorPool = new EnemySpawnIndicatorPool(poolParent);
            _indicatorPool.Prewarm(12, 1.05f, 0.04f, new Color(1f, 0.3f, 0.14f, 0.92f), new Color(1f, 0.25f, 0.12f, 0.26f));
        }

        public void Reset()
        {
            _activeEnemies.Clear();
            _spawnedEnemyPoolIndices.Clear();
            ReleaseAllIndicators();
        }

        public IEnumerator SpawnNormalRoom(
            StageDefinition stage,
            BuiltRoomInstance room,
            CircuitRunState runState,
            int roomSeed)
        {
            EnemySpawnOption[] options = stage.BuildEnemyOptions();
            float budget = stage.GetEnemyBudget(runState.CurrentRoomIndex, runState.CurrentBus, runState.IsOverloaded);
            List<int> planned = EnemyBudgetPlanner.Plan(options, budget, runState.CurrentRoomIndex, stage.MaxEnemiesPerRoom, roomSeed ^ 0x71E3);
            List<Vector3> spawnPositions = CollectSpawnPositions(room.Shell, planned.Count, roomSeed ^ 0x3D17);

            int count = Mathf.Min(planned.Count, spawnPositions.Count);
            if (count == 0)
            {
                EncounterCleared?.Invoke();
                yield break;
            }

            Vector3[] positions = AcquireIndicators(spawnPositions, count);
            yield return RunTelegraph(stage.SpawnTelegraphDuration);
            ReleaseAllIndicators();

            float speedMultiplier = stage.GetEnemySpeedMultiplier(runState.CurrentBus, runState.IsOverloaded);
            Transform playerTransform = PlayerLocator.Transform;
            StageEnemyEntry[] pool = stage.EnemyPool;

            for (int i = 0; i < count; i++)
            {
                int poolIndex = planned[i];
                GameObject prefab = pool[poolIndex].enemyPrefab;
                if (prefab == null) continue;

                if (!_spawnedEnemyPoolIndices.Contains(poolIndex))
                {
                    _spawnedEnemyPoolIndices.Add(poolIndex);
                }

                GameObject enemy = UnityEngine.Object.Instantiate(prefab, positions[i], Quaternion.identity, room.Shell.DynamicContentRoot);
                ConfigureEnemy(enemy, playerTransform, speedMultiplier);
            }

            AliveCountChanged?.Invoke(_activeEnemies.Count);
            if (_activeEnemies.Count == 0) EncounterCleared?.Invoke();
        }

        public IEnumerator SpawnBoss(StageDefinition stage, BuiltRoomInstance room, CircuitBusType dominantBus)
        {
            if (stage.BossEnemyPrefab == null)
            {
                EncounterCleared?.Invoke();
                yield break;
            }

            Vector3 bossPos = SampleOnNavMesh(room.Shell.GetBossSpawnPosition(0f), 3f);
            Color bossColor = CircuitBusInfo.GetColor(dominantBus);
            EnemySpawnIndicator indicator = _indicatorPool.Acquire(1.8f, 0.05f, bossColor, new Color(bossColor.r, bossColor.g, bossColor.b, 0.25f));
            indicator.Show(bossPos);
            _activeIndicators.Add(indicator);

            yield return RunTelegraph(stage.SpawnTelegraphDuration + 0.35f);
            ReleaseAllIndicators();

            GameObject bossObj = UnityEngine.Object.Instantiate(stage.BossEnemyPrefab, bossPos, Quaternion.identity, room.Shell.DynamicContentRoot);
            bossObj.GetComponent<IEnemyTargetReceiver>()?.SetTarget(PlayerLocator.Transform);
            bossObj.GetComponent<FactorySupervisorBossController>()?.ApplyCircuitModifier(dominantBus);
            TrackHealth(bossObj);
            AliveCountChanged?.Invoke(_activeEnemies.Count);
        }

        private static List<Vector3> CollectSpawnPositions(RoomShell shell, int desiredCount, int seed)
        {
            var validPoints = new List<Vector3>();
            IReadOnlyList<Transform> markers = shell.EnemySpawnPoints;

            for (int i = 0; i < markers.Count; i++)
            {
                if (markers[i] != null)
                {
                    Vector3 pos = markers[i].position;
                    validPoints.Add(new Vector3(pos.x, 0f, pos.z));
                }
            }

            if (validPoints.Count == 0)
            {
                Vector3 center = shell.GetRewardPosition(0f);
                int fallbackCount = Mathf.Max(1, desiredCount);
                for (int i = 0; i < fallbackCount; i++)
                {
                    float angle = (Mathf.PI * 2f * i) / fallbackCount;
                    validPoints.Add(center + new Vector3(Mathf.Cos(angle) * 4.5f, 0f, Mathf.Sin(angle) * 4.5f));
                }
            }

            int[] chosen = RoomPoolSelector.PickDistinctIndices(validPoints.Count, desiredCount, seed);
            var result = new List<Vector3>(chosen.Length);
            for (int i = 0; i < chosen.Length; i++)
            {
                result.Add(validPoints[chosen[i]]);
            }

            return result;
        }

        private Vector3[] AcquireIndicators(IReadOnlyList<Vector3> rawPositions, int count)
        {
            var positions = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                Vector3 pos = SampleOnNavMesh(rawPositions[i], 2f);
                positions[i] = pos;
                EnemySpawnIndicator indicator = _indicatorPool.Acquire(1.05f, 0.04f, new Color(1f, 0.3f, 0.14f, 0.92f), new Color(1f, 0.25f, 0.12f, 0.28f));
                indicator.Show(pos);
                _activeIndicators.Add(indicator);
            }

            return positions;
        }

        private IEnumerator RunTelegraph(float duration)
        {
            float elapsed = 0f;
            float safeDuration = Mathf.Max(0.01f, duration);
            while (elapsed < safeDuration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / safeDuration);
                for (int i = 0; i < _activeIndicators.Count; i++)
                {
                    _activeIndicators[i].SetProgress(progress);
                }

                yield return null;
            }
        }

        private void ConfigureEnemy(GameObject enemy, Transform playerTransform, float speedMultiplier)
        {
            enemy.GetComponent<IEnemyTargetReceiver>()?.SetTarget(playerTransform);

            NavMeshAgent agent = enemy.GetComponent<NavMeshAgent>();
            if (agent != null)
            {
                agent.speed *= speedMultiplier;
            }

            TrackHealth(enemy);
        }

        private void TrackHealth(GameObject enemy)
        {
            HealthComponent health = enemy.GetComponent<HealthComponent>();
            if (health == null) return;

            _activeEnemies.Add(health);
            health.Died += () => OnEnemyDied(health);
        }

        private void OnEnemyDied(HealthComponent enemy)
        {
            _activeEnemies.Remove(enemy);
            AliveCountChanged?.Invoke(_activeEnemies.Count);
            if (_activeEnemies.Count == 0)
            {
                EncounterCleared?.Invoke();
            }
        }

        private void ReleaseAllIndicators()
        {
            for (int i = 0; i < _activeIndicators.Count; i++)
            {
                _indicatorPool.Release(_activeIndicators[i]);
            }

            _activeIndicators.Clear();
        }

        private static Vector3 SampleOnNavMesh(Vector3 position, float maxDistance)
        {
            return NavMesh.SamplePosition(position, out NavMeshHit hit, maxDistance, NavMesh.AllAreas)
                ? hit.position
                : position;
        }
    }
}
