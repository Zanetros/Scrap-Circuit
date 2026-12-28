using System.Reflection;
using NUnit.Framework;
using ScrapCircuit.Character;
using ScrapCircuit.Circuit;
using UnityEngine;

namespace ScrapCircuit.Tests.EditMode
{
    public sealed class SpeedBootsModuleTests
    {
        private GameObject _playerHost;
        private GameObject _equippedPrefabObj;
        private ModuleDefinition _bootsDef;
        private ChassisSocketSystem _sockets;
        private PlayerMotor _motor;

        [SetUp]
        public void SetUp()
        {
            _equippedPrefabObj = new GameObject("TestBootsPrefab");
            PassiveFeetModule bootsComp = _equippedPrefabObj.AddComponent<PassiveFeetModule>();

            _bootsDef = ScriptableObject.CreateInstance<ModuleDefinition>();
            _bootsDef.moduleId = "speed_boots";
            _bootsDef.displayName = "Boost Treads";
            _bootsDef.allowedSlotCategory = ModuleSlotCategory.Feet;
            _bootsDef.mass = 0f;
            _bootsDef.moveSpeedMultiplier = 1.25f;
            _bootsDef.equippedPrefab = bootsComp;

            _playerHost = new GameObject("TestPlayerHost");
            _playerHost.AddComponent<CharacterController>();
            _sockets = _playerHost.AddComponent<ChassisSocketSystem>();
            _motor = _playerHost.AddComponent<PlayerMotor>();

            Transform leftSocket = new GameObject("ModuleSocket_Left").transform;
            Transform rightSocket = new GameObject("ModuleSocket_Right").transform;
            leftSocket.SetParent(_playerHost.transform, false);
            rightSocket.SetParent(_playerHost.transform, false);

            SetField(_sockets, "weaponSocketTransforms", new[] { leftSocket, rightSocket });
            InvokePrivate(_sockets, "Awake");
            InvokePrivate(_motor, "Awake");
        }

        [TearDown]
        public void TearDown()
        {
            if (_playerHost != null)
            {
                Object.DestroyImmediate(_playerHost);
            }

            if (_equippedPrefabObj != null)
            {
                Object.DestroyImmediate(_equippedPrefabObj);
            }

            if (_bootsDef != null)
            {
                Object.DestroyImmediate(_bootsDef);
            }
        }

        [Test]
        public void FeetModule_CanOnlyBeEquippedInFeetSocket()
        {
            Assert.That(_bootsDef.CanEquipInSocket(ChassisSocketType.Feet), Is.True);
            Assert.That(_bootsDef.CanEquipInSocket(ChassisSocketType.LeftArm), Is.False);
            Assert.That(_bootsDef.CanEquipInSocket(ChassisSocketType.RightArm), Is.False);
            Assert.That(_bootsDef.CanEquipInSocket(ChassisSocketType.Back), Is.False);

            int feetSocketIndex = -1;
            for (int i = 0; i < _sockets.SocketCount; i++)
            {
                ChassisSocketType type = _sockets.GetSocketType(i);
                if (type == ChassisSocketType.Feet)
                {
                    feetSocketIndex = i;
                    Assert.That(_sockets.CanEquipInSocket(i, _bootsDef), Is.True);
                }
                else
                {
                    Assert.That(_sockets.CanEquipInSocket(i, _bootsDef), Is.False);
                    Assert.That(_sockets.EquipModuleAtSocket(i, _bootsDef), Is.False);
                }
            }

            Assert.That(feetSocketIndex, Is.GreaterThanOrEqualTo(0));
            Assert.That(_sockets.EquipModuleAtSocket(feetSocketIndex, _bootsDef), Is.True);
        }

        [Test]
        public void EquippingSpeedBoots_MultipliesPlayerEffectiveMoveSpeedBy125x()
        {
            float baseEffectiveSpeed = _motor.EffectiveMoveSpeed;
            Assert.That(_sockets.MoveSpeedMultiplier, Is.EqualTo(1f).Within(0.001f));

            bool equipped = _sockets.TryEquipModule(_bootsDef);
            Assert.That(equipped, Is.True);
            Assert.That(_sockets.MoveSpeedMultiplier, Is.EqualTo(1.25f).Within(0.001f));
            Assert.That(_motor.EffectiveMoveSpeed, Is.EqualTo(baseEffectiveSpeed * 1.25f).Within(0.01f));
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
