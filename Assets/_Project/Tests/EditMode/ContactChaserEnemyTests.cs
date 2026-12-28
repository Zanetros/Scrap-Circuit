using NUnit.Framework;
using ScrapCircuit.Arena;
using ScrapCircuit.Core;
using ScrapCircuit.Enemies;
using UnityEngine;
using UnityEngine.AI;

namespace ScrapCircuit.Tests.EditMode
{
    public sealed class ContactChaserEnemyTests
    {
        private GameObject _enemyObj;
        private GameObject _playerObj;
        private ContactChaserEnemyController _controller;
        private HealthComponent _playerHealth;

        [SetUp]
        public void SetUp()
        {
            _playerObj = new GameObject("TestPlayer");
            _playerHealth = _playerObj.AddComponent<HealthComponent>();
            _playerHealth.ResetHealth();
            _playerObj.transform.position = Vector3.zero;

            _enemyObj = new GameObject("TestContactChaser");
            _enemyObj.AddComponent<NavMeshAgent>();
            _controller = _enemyObj.AddComponent<ContactChaserEnemyController>();
            _controller.SetTarget(_playerObj.transform);
        }

        [TearDown]
        public void TearDown()
        {
            if (_enemyObj != null)
            {
                Object.DestroyImmediate(_enemyObj);
            }

            if (_playerObj != null)
            {
                Object.DestroyImmediate(_playerObj);
            }
        }

        [Test]
        public void ContactWithPlayer_DealsDamageOnce_ThenPausesBeforeResumingChase()
        {
            _enemyObj.transform.position = new Vector3(0.5f, 0f, 0f);
            float initialHealth = _playerHealth.CurrentHealth;

            _controller.Tick(0.05f);

            Assert.That(_playerHealth.CurrentHealth, Is.EqualTo(initialHealth - _controller.ContactDamage).Within(0.01f));
            Assert.That(_controller.CurrentState, Is.EqualTo(ContactChaserEnemyController.BehaviorState.RecoveryPause));

            float healthAfterFirstHit = _playerHealth.CurrentHealth;
            _controller.Tick(_controller.PostContactPauseDuration * 0.5f);

            Assert.That(_playerHealth.CurrentHealth, Is.EqualTo(healthAfterFirstHit).Within(0.01f));
            Assert.That(_controller.CurrentState, Is.EqualTo(ContactChaserEnemyController.BehaviorState.RecoveryPause));

            _controller.Tick(_controller.PostContactPauseDuration * 0.6f);
            Assert.That(_controller.CurrentState, Is.EqualTo(ContactChaserEnemyController.BehaviorState.Chasing));

            _controller.Tick(0.05f);
            Assert.That(_playerHealth.CurrentHealth, Is.EqualTo(healthAfterFirstHit - _controller.ContactDamage).Within(0.01f));
            Assert.That(_controller.CurrentState, Is.EqualTo(ContactChaserEnemyController.BehaviorState.RecoveryPause));
        }

        [Test]
        public void OutsideContactRadius_DoesNotDealDamage()
        {
            _enemyObj.transform.position = new Vector3(_controller.ContactRadius + 2f, 0f, 0f);
            float initialHealth = _playerHealth.CurrentHealth;

            _controller.Tick(0.1f);

            Assert.That(_playerHealth.CurrentHealth, Is.EqualTo(initialHealth).Within(0.01f));
            Assert.That(_controller.CurrentState, Is.EqualTo(ContactChaserEnemyController.BehaviorState.Chasing));
        }

        [Test]
        public void WeightedSelection_SpawnsLowWeightEnemyLessFrequentlyAndSkipsEmptyPools()
        {
            float[] weights = { 1f, 1f, 0.35f };
            int[] available = { 5, 5, 5 };

            int rareCount = 0;
            const int samples = 1000;
            for (int i = 0; i < samples; i++)
            {
                float roll = (i + 0.5f) / samples;
                if (WaveSpawnSelection.SelectWeightedTypeIndex(weights, available, roll) == 2)
                {
                    rareCount++;
                }
            }

            float expectedRatio = 0.35f / 2.35f;
            float actualRatio = rareCount / (float)samples;
            Assert.That(actualRatio, Is.EqualTo(expectedRatio).Within(0.01f));

            int[] onlyRareLeft = { 0, 0, 2 };
            Assert.That(WaveSpawnSelection.SelectWeightedTypeIndex(weights, onlyRareLeft, 0.25f), Is.EqualTo(2));
        }

        [Test]
        public void SetTarget_IgnoresPhysicalCollisionWithPlayerCollider()
        {
            SphereCollider enemyCol = _enemyObj.AddComponent<SphereCollider>();
            CapsuleCollider playerCol = _playerObj.AddComponent<CapsuleCollider>();

            _controller.SetTarget(_playerObj.transform);

            Assert.That(Physics.GetIgnoreCollision(enemyCol, playerCol), Is.True);
        }

        [Test]
        public void ResolveWeight_DefaultsContactChaserToLowerWeight()
        {
            GameObject[] prefabs = { _playerObj, _enemyObj };

            float normalWeight = WaveSpawnSelection.ResolveWeight(prefabs, null, 0, 0.35f);
            float chaserWeight = WaveSpawnSelection.ResolveWeight(prefabs, null, 1, 0.35f);

            Assert.That(normalWeight, Is.EqualTo(1f).Within(0.001f));
            Assert.That(chaserWeight, Is.EqualTo(0.35f).Within(0.001f));
        }
    }
}
