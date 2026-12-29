using System.Reflection;
using NUnit.Framework;
using ScrapCircuit.Arena;
using ScrapCircuit.Character;
using ScrapCircuit.Circuit;
using ScrapCircuit.Combat;
using ScrapCircuit.Core;
using ScrapCircuit.Enemies;
using UnityEngine;
using UnityEngine.AI;

namespace ScrapCircuit.Tests.EditMode
{
    public sealed class JetpackEnemyAndModuleTests
    {
        private GameObject _playerHost;
        private GameObject _missileHost;
        private GameObject _enemyHost;
        private GameObject _equippedPrefabObj;
        private ModuleDefinition _jetpackDef;
        private ChassisSocketSystem _sockets;
        private PlayerMotor _motor;
        private HealthComponent _playerHealth;

        [SetUp]
        public void SetUp()
        {
            _equippedPrefabObj = new GameObject("TestJetpackBackPrefab");
            PassiveBackModule backModule = _equippedPrefabObj.AddComponent<PassiveBackModule>();

            _jetpackDef = ScriptableObject.CreateInstance<ModuleDefinition>();
            _jetpackDef.moduleId = "jetpack_booster";
            _jetpackDef.displayName = "Jetpack Thruster";
            _jetpackDef.allowedSlotCategory = ModuleSlotCategory.Back;
            _jetpackDef.mass = 0f;
            _jetpackDef.dashCooldownMultiplier = 0.85f;
            _jetpackDef.dashDurationMultiplier = 1.25f;
            _jetpackDef.equippedPrefab = backModule;

            _playerHost = new GameObject("TestPlayerHost");
            _playerHost.AddComponent<CharacterController>();
            _playerHealth = _playerHost.AddComponent<HealthComponent>();
            _playerHealth.ResetHealth();
            _sockets = _playerHost.AddComponent<ChassisSocketSystem>();
            _motor = _playerHost.AddComponent<PlayerMotor>();

            Transform leftSocket = new GameObject("ModuleSocket_Left").transform;
            Transform rightSocket = new GameObject("ModuleSocket_Right").transform;
            leftSocket.SetParent(_playerHost.transform, false);
            rightSocket.SetParent(_playerHost.transform, false);

            SetField(_sockets, "weaponSocketTransforms", new[] { leftSocket, rightSocket });
            InvokePrivate(_sockets, "Awake");
            InvokePrivate(_motor, "Awake");

            _missileHost = new GameObject("TestHomingMissile");
            _enemyHost = new GameObject("TestJetpackEnemy");
            _enemyHost.AddComponent<NavMeshAgent>();
            _enemyHost.AddComponent<JetpackMissileEnemyController>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_playerHost != null) Object.DestroyImmediate(_playerHost);
            if (_missileHost != null) Object.DestroyImmediate(_missileHost);
            if (_enemyHost != null) Object.DestroyImmediate(_enemyHost);
            if (_equippedPrefabObj != null) Object.DestroyImmediate(_equippedPrefabObj);
            if (_jetpackDef != null) Object.DestroyImmediate(_jetpackDef);
        }

        [Test]
        public void HomingMissile_CurvesTowardPlayerAndDeals45DamageOnImpact()
        {
            HomingMissileProjectile missile = _missileHost.AddComponent<HomingMissileProjectile>();
            _playerHost.transform.position = new Vector3(0f, 0f, 3f);
            float initialHealth = _playerHealth.CurrentHealth;
            bool released = false;

            missile.Launch(
                position: Vector3.zero,
                initialDirection: Vector3.right,
                target: _playerHost.transform,
                speed: 10f,
                turnSpeedDegrees: 360f,
                damage: 45f,
                explosionRadius: 1.5f,
                lifetime: 3f,
                hitRadius: 0.3f,
                hitMask: ~0,
                ownerRoot: _enemyHost.transform,
                releaseCallback: _ => released = true);

            for (int i = 0; i < 40 && missile.IsActive; i++)
            {
                missile.Tick(0.05f);
            }

            Assert.That(released, Is.True);
            Assert.That(_playerHealth.CurrentHealth, Is.EqualTo(initialHealth - 45f).Within(0.01f));
        }

        [Test]
        public void HomingMissile_ExplodesOnExpiration_DamagingOnlyWithinExplosionRadius()
        {
            HomingMissileProjectile missile = _missileHost.AddComponent<HomingMissileProjectile>();
            _playerHost.transform.position = new Vector3(0f, 0f, 10f);
            float initialHealth = _playerHealth.CurrentHealth;

            missile.Launch(
                position: Vector3.zero,
                initialDirection: Vector3.forward,
                target: _playerHost.transform,
                speed: 2f,
                turnSpeedDegrees: 90f,
                damage: 45f,
                explosionRadius: 1.5f,
                lifetime: 0.5f,
                hitRadius: 0.25f,
                hitMask: ~0,
                ownerRoot: _enemyHost.transform,
                releaseCallback: null);

            missile.Tick(0.6f);
            Assert.That(missile.IsActive, Is.False);
            Assert.That(_playerHealth.CurrentHealth, Is.EqualTo(initialHealth).Within(0.01f));

            _playerHost.transform.position = new Vector3(0f, 0f, 1.2f);
            missile.Launch(
                position: Vector3.zero,
                initialDirection: Vector3.back,
                target: _playerHost.transform,
                speed: 1f,
                turnSpeedDegrees: 0f,
                damage: 45f,
                explosionRadius: 1.5f,
                lifetime: 0.2f,
                hitRadius: 0.25f,
                hitMask: ~0,
                ownerRoot: _enemyHost.transform,
                releaseCallback: null);

            missile.Tick(0.25f);
            Assert.That(HomingMissileProjectile.ComputeExpirationDamage(45f), Is.EqualTo(22f));
            Assert.That(_playerHealth.CurrentHealth, Is.EqualTo(initialHealth - 22f).Within(0.01f));
        }

        [Test]
        public void ViewportVisibilityCheck_RejectsOffscreenPositions()
        {
            Assert.That(JetpackMissileEnemyController.IsVisibleInViewport(new Vector3(0.5f, 0.5f, 10f)), Is.True);
            Assert.That(JetpackMissileEnemyController.IsVisibleInViewport(new Vector3(-0.1f, 0.5f, 10f)), Is.False);
            Assert.That(JetpackMissileEnemyController.IsVisibleInViewport(new Vector3(1.05f, 0.5f, 10f)), Is.False);
            Assert.That(JetpackMissileEnemyController.IsVisibleInViewport(new Vector3(0.5f, 0.5f, -1f)), Is.False);
        }

        [Test]
        public void BackModule_CanOnlyEquipInBackSocket_AndImprovesDashCooldownAndLength()
        {
            Assert.That(_jetpackDef.CanEquipInSocket(ChassisSocketType.Back), Is.True);
            Assert.That(_jetpackDef.CanEquipInSocket(ChassisSocketType.LeftArm), Is.False);
            Assert.That(_jetpackDef.CanEquipInSocket(ChassisSocketType.RightArm), Is.False);
            Assert.That(_jetpackDef.CanEquipInSocket(ChassisSocketType.Feet), Is.False);

            float baseDuration = _motor.EffectiveDashDuration;
            float baseCooldown = _motor.EffectiveDashCooldown;

            for (int i = 0; i < _sockets.SocketCount; i++)
            {
                if (_sockets.GetSocketType(i) != ChassisSocketType.Back)
                {
                    Assert.That(_sockets.EquipModuleAtSocket(i, _jetpackDef), Is.False);
                }
            }

            Assert.That(_sockets.TryEquipModule(_jetpackDef), Is.True);
            Assert.That(_sockets.DashDurationMultiplier, Is.EqualTo(1.25f).Within(0.001f));
            Assert.That(_sockets.DashCooldownMultiplier, Is.EqualTo(0.85f).Within(0.001f));
            Assert.That(_motor.EffectiveDashDuration, Is.EqualTo(baseDuration * 1.25f).Within(0.001f));
            Assert.That(_motor.EffectiveDashCooldown, Is.EqualTo(baseCooldown * 0.85f).Within(0.001f));
        }

        [Test]
        public void ResolveWeight_AssignsMediumWeightToJetpackEnemy()
        {
            GameObject[] prefabs = { _playerHost, _enemyHost };
            float weight = WaveSpawnSelection.ResolveWeight(prefabs, null, 1, 0.35f, 0.65f);
            Assert.That(weight, Is.EqualTo(0.65f).Within(0.001f));
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"Field '{fieldName}' not found.");
            field.SetValue(target, value);
        }

        private static void InvokePrivate(object target, string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, $"Method '{methodName}' not found.");
            method.Invoke(target, null);
        }
    }
}
