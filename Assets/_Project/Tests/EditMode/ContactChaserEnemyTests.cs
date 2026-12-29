using NUnit.Framework;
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
        public void SetTarget_IgnoresPhysicalCollisionWithPlayerCollider()
        {
            SphereCollider enemyCol = _enemyObj.AddComponent<SphereCollider>();
            CapsuleCollider playerCol = _playerObj.AddComponent<CapsuleCollider>();

            _controller.SetTarget(_playerObj.transform);

            Assert.That(Physics.GetIgnoreCollision(enemyCol, playerCol), Is.True);
        }
    }
}
