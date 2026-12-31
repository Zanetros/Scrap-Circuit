using NUnit.Framework;
using ScrapCircuit.Core;
using ScrapCircuit.Enemies;
using UnityEngine;
using UnityEngine.AI;

namespace ScrapCircuit.Tests.EditMode
{
    public sealed class EnemyHitStunTests
    {
        private GameObject _playerObj;
        private HealthComponent _playerHealth;
        private GameObject _enemyObj;

        [SetUp]
        public void SetUp()
        {
            _playerObj = new GameObject("TestPlayer");
            _playerHealth = _playerObj.AddComponent<HealthComponent>();
            _playerHealth.ResetHealth();
            _playerObj.transform.position = Vector3.zero;
        }

        [TearDown]
        public void TearDown()
        {
            if (_enemyObj != null) Object.DestroyImmediate(_enemyObj);
            if (_playerObj != null) Object.DestroyImmediate(_playerObj);
        }

        [Test]
        public void Tracker_RepeatedDamage_IsNonCumulative_AndResetsTimerToDuration()
        {
            _enemyObj = new GameObject("TrackerHost");
            HealthComponent health = _enemyObj.AddComponent<HealthComponent>();
            health.ResetHealth();

            Transform visualRoot = new GameObject("VisualRoot").transform;
            visualRoot.SetParent(_enemyObj.transform, false);
            visualRoot.localPosition = new Vector3(0.25f, 0.5f, -0.15f);

            var tracker = new EnemyHitStunTracker();
            float duration = EnemyHitStunTracker.DefaultDuration;
            int triggerCount = 0;
            tracker.Bind(health, () => duration, () => triggerCount++, visualRoot);

            health.TakeDamage(10f);
            Assert.That(tracker.IsStunned, Is.True);
            Assert.That(tracker.RemainingTime, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(triggerCount, Is.EqualTo(1));

            Assert.That(tracker.Tick(0.3f), Is.True);
            Assert.That(tracker.RemainingTime, Is.EqualTo(0.2f).Within(0.001f));
            Assert.That(visualRoot.localPosition.y, Is.EqualTo(0.5f).Within(0.001f));

            health.TakeDamage(10f);
            Assert.That(tracker.RemainingTime, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(triggerCount, Is.EqualTo(2));

            Assert.That(tracker.Tick(0.3f), Is.True);
            Assert.That(tracker.RemainingTime, Is.EqualTo(0.2f).Within(0.001f));

            Assert.That(tracker.Tick(0.25f), Is.False);
            Assert.That(tracker.IsStunned, Is.False);
            Assert.That(tracker.RemainingTime, Is.EqualTo(0f).Within(0.001f));
            Assert.That(visualRoot.localPosition.x, Is.EqualTo(0.25f).Within(0.001f));
            Assert.That(visualRoot.localPosition.y, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(visualRoot.localPosition.z, Is.EqualTo(-0.15f).Within(0.001f));

            tracker.Unbind();
        }

        [Test]
        public void Tracker_LethalDamageOrZeroDuration_DoesNotLeaveEnemyStunned()
        {
            _enemyObj = new GameObject("LethalHost");
            HealthComponent health = _enemyObj.AddComponent<HealthComponent>();
            health.ResetHealth();

            var tracker = new EnemyHitStunTracker();
            float duration = 0f;
            tracker.Bind(health, () => duration);

            health.TakeDamage(10f);
            Assert.That(tracker.IsStunned, Is.False);

            duration = 0.5f;
            health.TakeDamage(0f);
            Assert.That(tracker.IsStunned, Is.False);

            health.TakeDamage(health.MaxHealth + 50f);
            Assert.That(health.IsDead, Is.True);
            Assert.That(tracker.IsStunned, Is.False);

            tracker.Unbind();
        }

        [Test]
        public void ContactChaser_TakesDamage_PausesAttackDuringStun_ResetsNonCumulatively_ThenResumesCycle()
        {
            _enemyObj = new GameObject("TestContactChaserStun");
            _enemyObj.AddComponent<NavMeshAgent>();
            HealthComponent enemyHealth = _enemyObj.AddComponent<HealthComponent>();
            enemyHealth.ResetHealth();
            ContactChaserEnemyController chaser = _enemyObj.AddComponent<ContactChaserEnemyController>();
            chaser.SetTarget(_playerObj.transform);
            _enemyObj.transform.position = new Vector3(0.4f, 0f, 0f);

            float initialPlayerHealth = _playerHealth.CurrentHealth;

            enemyHealth.TakeDamage(10f);
            Assert.That(chaser.IsHitStunned, Is.True);
            Assert.That(chaser.CurrentState, Is.EqualTo(ContactChaserEnemyController.BehaviorState.HitStun));
            Assert.That(chaser.HitStunTimeRemaining, Is.EqualTo(0.5f).Within(0.001f));

            chaser.Tick(0.3f);
            Assert.That(_playerHealth.CurrentHealth, Is.EqualTo(initialPlayerHealth).Within(0.001f));
            Assert.That(chaser.CurrentState, Is.EqualTo(ContactChaserEnemyController.BehaviorState.HitStun));

            enemyHealth.TakeDamage(10f);
            Assert.That(chaser.HitStunTimeRemaining, Is.EqualTo(0.5f).Within(0.001f));

            chaser.Tick(0.3f);
            Assert.That(_playerHealth.CurrentHealth, Is.EqualTo(initialPlayerHealth).Within(0.001f));
            Assert.That(chaser.IsHitStunned, Is.True);

            chaser.Tick(0.25f);
            Assert.That(chaser.IsHitStunned, Is.False);
            Assert.That(chaser.CurrentState, Is.EqualTo(ContactChaserEnemyController.BehaviorState.Chasing));

            chaser.Tick(0.05f);
            Assert.That(_playerHealth.CurrentHealth, Is.EqualTo(initialPlayerHealth - chaser.ContactDamage).Within(0.01f));
        }

        [Test]
        public void ContactChaser_AdjustableHitStunDuration_ControlsLockTime()
        {
            _enemyObj = new GameObject("TestAdjustableStun");
            _enemyObj.AddComponent<NavMeshAgent>();
            HealthComponent enemyHealth = _enemyObj.AddComponent<HealthComponent>();
            enemyHealth.ResetHealth();
            ContactChaserEnemyController chaser = _enemyObj.AddComponent<ContactChaserEnemyController>();
            chaser.SetTarget(_playerObj.transform);
            chaser.SetHitStunDuration(0.8f);

            enemyHealth.TakeDamage(5f);
            Assert.That(chaser.HitStunTimeRemaining, Is.EqualTo(0.8f).Within(0.001f));

            chaser.Tick(0.5f);
            Assert.That(chaser.IsHitStunned, Is.True);

            chaser.Tick(0.35f);
            Assert.That(chaser.IsHitStunned, Is.False);
            Assert.That(chaser.CurrentState, Is.EqualTo(ContactChaserEnemyController.BehaviorState.Chasing));
        }

        [Test]
        public void AllBasicEnemyControllers_EnterAndExitHitStunOnDamage()
        {
            AssertControllerStunCycle(host =>
            {
                TorchEnemyController ctrl = host.AddComponent<TorchEnemyController>();
                ctrl.SetTarget(_playerObj.transform);
                return (
                    () => ctrl.IsHitStunned,
                    () => ctrl.HitStunTimeRemaining,
                    dt => ctrl.Tick(dt));
            });

            AssertControllerStunCycle(host =>
            {
                RivetGunnerController ctrl = host.AddComponent<RivetGunnerController>();
                ctrl.SetTarget(_playerObj.transform);
                return (
                    () => ctrl.IsHitStunned,
                    () => ctrl.HitStunTimeRemaining,
                    dt => ctrl.Tick(dt));
            });

            AssertControllerStunCycle(host =>
            {
                JetpackMissileEnemyController ctrl = host.AddComponent<JetpackMissileEnemyController>();
                ctrl.SetTarget(_playerObj.transform);
                return (
                    () => ctrl.IsHitStunned,
                    () => ctrl.HitStunTimeRemaining,
                    dt => ctrl.Tick(dt));
            });
        }

        [Test]
        public void FactorySupervisorBoss_RemainsImmuneToHitStunOnDamage()
        {
            _enemyObj = new GameObject("BossStunImmuneHost");
            _enemyObj.AddComponent<NavMeshAgent>();
            HealthComponent bossHealth = _enemyObj.AddComponent<HealthComponent>();
            bossHealth.ResetHealth();
            FactorySupervisorBossController boss = _enemyObj.AddComponent<FactorySupervisorBossController>();
            boss.SetTarget(_playerObj.transform);

            float healthBefore = bossHealth.CurrentHealth;
            bossHealth.TakeDamage(15f);
            boss.Tick(0.25f);

            Assert.That(bossHealth.CurrentHealth, Is.EqualTo(healthBefore - 15f).Within(0.01f));
            Assert.That(bossHealth.IsDead, Is.False);
        }

        private void AssertControllerStunCycle(
            System.Func<GameObject, (System.Func<bool> isStunned, System.Func<float> remaining, System.Action<float> tick)> factory)
        {
            GameObject host = new GameObject("EnemyStunTestHost");
            try
            {
                host.AddComponent<NavMeshAgent>();
                HealthComponent health = host.AddComponent<HealthComponent>();
                health.ResetHealth();

                var hooks = factory(host);
                Assert.That(hooks.isStunned(), Is.False);

                health.TakeDamage(10f);
                Assert.That(hooks.isStunned(), Is.True);
                Assert.That(hooks.remaining(), Is.EqualTo(0.5f).Within(0.001f));

                hooks.tick(0.3f);
                Assert.That(hooks.isStunned(), Is.True);
                Assert.That(hooks.remaining(), Is.EqualTo(0.2f).Within(0.001f));

                health.TakeDamage(10f);
                Assert.That(hooks.remaining(), Is.EqualTo(0.5f).Within(0.001f));

                hooks.tick(0.55f);
                Assert.That(hooks.isStunned(), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }
    }
}
