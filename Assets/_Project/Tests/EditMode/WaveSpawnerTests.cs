using System.Reflection;
using NUnit.Framework;
using ScrapCircuit.Arena;
using ScrapCircuit.Core;
using UnityEngine;

namespace ScrapCircuit.Tests.EditMode
{
    public sealed class WaveSpawnerTests
    {
        private GameObject _spawnerHost;
        private GameObject _enemyPrefab;
        private GameObject _spawnPointObj;
        private WaveSpawner _spawner;

        [SetUp]
        public void SetUp()
        {
            _enemyPrefab = new GameObject("TestEnemyPrefab");
            _enemyPrefab.AddComponent<HealthComponent>();
            _enemyPrefab.AddComponent<PooledDespawnOnDeath>();
            _enemyPrefab.SetActive(false);

            _spawnPointObj = new GameObject("TestSpawnPoint");
            _spawnPointObj.transform.position = new Vector3(3f, 0f, -2f);

            _spawnerHost = new GameObject("WaveSpawnerTestHost");
            _spawner = _spawnerHost.AddComponent<WaveSpawner>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_spawnerHost != null)
            {
                Object.DestroyImmediate(_spawnerHost);
            }

            if (_enemyPrefab != null)
            {
                Object.DestroyImmediate(_enemyPrefab);
            }

            if (_spawnPointObj != null)
            {
                Object.DestroyImmediate(_spawnPointObj);
            }
        }

        [Test]
        public void DefaultDelayBetweenWaves_IsFourSeconds()
        {
            Assert.That(_spawner.DelayBetweenWaves, Is.EqualTo(4f).Within(0.001f));
        }

        [Test]
        public void SpawnWave_ShowsGroundIndicatorCenteredAtSpawn_ThenSpawnsEnemyAfterTelegraph()
        {
            ConfigureSpawner(maxWaves: 2, startingEnemies: 1, delayBetweenWaves: 4f, telegraphDuration: 1.0f);
            InvokePrivate(_spawner, "Awake");
            InvokePrivate(_spawner, "Start");

            Assert.That(_spawner.CurrentWave, Is.EqualTo(1));
            Assert.That(_spawner.PendingSpawnCount, Is.EqualTo(1));
            Assert.That(_spawner.AliveCount, Is.EqualTo(0));

            EnemySpawnIndicator[] indicators = _spawnerHost.GetComponentsInChildren<EnemySpawnIndicator>(true);
            EnemySpawnIndicator activeIndicator = null;
            for (int i = 0; i < indicators.Length; i++)
            {
                if (indicators[i].IsVisible)
                {
                    activeIndicator = indicators[i];
                    break;
                }
            }

            Assert.That(activeIndicator, Is.Not.Null);
            Assert.That(activeIndicator.transform.position.x, Is.EqualTo(_spawnPointObj.transform.position.x).Within(0.01f));
            Assert.That(activeIndicator.transform.position.z, Is.EqualTo(_spawnPointObj.transform.position.z).Within(0.01f));
            Assert.That(activeIndicator.transform.position.y, Is.GreaterThan(_spawnPointObj.transform.position.y));

            _spawner.Tick(0.5f);
            Assert.That(activeIndicator.Progress, Is.EqualTo(0.5f).Within(0.01f));
            Assert.That(_spawner.AliveCount, Is.EqualTo(0));

            _spawner.Tick(0.5f);
            Assert.That(activeIndicator.IsVisible, Is.False);
            Assert.That(_spawner.PendingSpawnCount, Is.EqualTo(0));
            Assert.That(_spawner.AliveCount, Is.EqualTo(1));
        }

        [Test]
        public void WaveClear_WaitsFourSecondsBeforeStartingNextWave()
        {
            ConfigureSpawner(maxWaves: 2, startingEnemies: 1, delayBetweenWaves: 4f, telegraphDuration: 0.5f);
            InvokePrivate(_spawner, "Awake");
            InvokePrivate(_spawner, "Start");

            _spawner.Tick(0.5f);
            Assert.That(_spawner.AliveCount, Is.EqualTo(1));

            GameObject activeEnemy = FindActiveChildEnemy(_spawnerHost.transform);
            Assert.That(activeEnemy, Is.Not.Null);

            InvokePrivate(_spawner, "OnEnemyDespawned", activeEnemy);
            Assert.That(_spawner.AliveCount, Is.EqualTo(0));
            Assert.That(_spawner.IsWaitingForNextWave, Is.True);
            Assert.That(_spawner.NextWaveTimeRemaining, Is.EqualTo(4f).Within(0.01f));

            _spawner.Tick(3.9f);
            Assert.That(_spawner.CurrentWave, Is.EqualTo(1));
            Assert.That(_spawner.IsWaitingForNextWave, Is.True);

            _spawner.Tick(0.15f);
            Assert.That(_spawner.CurrentWave, Is.EqualTo(2));
            Assert.That(_spawner.IsWaitingForNextWave, Is.False);
            Assert.That(_spawner.PendingSpawnCount, Is.EqualTo(1));
        }

        private void ConfigureSpawner(int maxWaves, int startingEnemies, float delayBetweenWaves, float telegraphDuration)
        {
            SetField(_spawner, "maxWaves", maxWaves);
            SetField(_spawner, "startingEnemies", startingEnemies);
            SetField(_spawner, "enemiesPerWaveIncrease", 0);
            SetField(_spawner, "waveIntervalSeconds", delayBetweenWaves);
            SetField(_spawner, "spawnTelegraphDuration", telegraphDuration);
            SetField(_spawner, "spawnJitterRadius", 0f);
            SetField(_spawner, "enemyPrefabs", new[] { _enemyPrefab });
            SetField(_spawner, "spawnPoints", new[] { _spawnPointObj.transform });
        }

        private static GameObject FindActiveChildEnemy(Transform parent)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child.gameObject.activeSelf && child.GetComponent<PooledDespawnOnDeath>() != null)
                {
                    return child.gameObject;
                }
            }

            return null;
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"Field '{fieldName}' not found.");
            field.SetValue(target, value);
        }

        private static void InvokePrivate(object target, string methodName, params object[] args)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, $"Method '{methodName}' not found.");
            method.Invoke(target, args);
        }
    }
}
