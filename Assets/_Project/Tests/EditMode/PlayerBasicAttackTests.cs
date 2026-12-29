using System.Reflection;
using NUnit.Framework;
using ScrapCircuit.Character;
using ScrapCircuit.Circuit;
using UnityEngine;

namespace ScrapCircuit.Tests.EditMode
{
    public sealed class PlayerBasicAttackTests
    {
        [Test]
        public void ShouldFireShot_AllowsLeftRightOrBothWhenOffCooldown()
        {
            Assert.IsTrue(PlayerBasicAttack.ShouldFireShot(true, false, false, 0f));
            Assert.IsTrue(PlayerBasicAttack.ShouldFireShot(false, true, false, 0f));
            Assert.IsTrue(PlayerBasicAttack.ShouldFireShot(true, true, false, 0f));
            Assert.IsFalse(PlayerBasicAttack.ShouldFireShot(false, false, false, 0f));
        }

        [Test]
        public void ShouldFireShot_BlocksWhenCooldownActiveEvenWithBothInputsPressed()
        {
            float cooldown = PlayerBasicAttack.ComputeShotCooldown(3f);
            Assert.IsFalse(PlayerBasicAttack.ShouldFireShot(true, true, false, cooldown));
            Assert.IsFalse(PlayerBasicAttack.ShouldFireShot(false, true, false, 0.01f));
            Assert.IsFalse(PlayerBasicAttack.ShouldFireShot(true, false, false, 0.01f));
        }

        [Test]
        public void ShouldFireShot_BlocksWhenWeaponModulesAreEquipped()
        {
            Assert.IsFalse(PlayerBasicAttack.ShouldFireShot(true, true, true, 0f));
        }

        [Test]
        public void PassiveFeetAndBackModules_DoNotDisableBasicAttack_OnlyArmWeaponsDo()
        {
            GameObject playerHost = new GameObject("TestPlayerBasicAttackHost");
            GameObject feetPrefabObj = new GameObject("TestFeetPrefab");
            GameObject backPrefabObj = new GameObject("TestBackPrefab");
            GameObject armPrefabObj = new GameObject("TestArmPrefab");
            ModuleDefinition feetDef = ScriptableObject.CreateInstance<ModuleDefinition>();
            ModuleDefinition backDef = ScriptableObject.CreateInstance<ModuleDefinition>();
            ModuleDefinition armDef = ScriptableObject.CreateInstance<ModuleDefinition>();

            try
            {
                feetDef.moduleId = "test_feet";
                feetDef.allowedSlotCategory = ModuleSlotCategory.Feet;
                feetDef.equippedPrefab = feetPrefabObj.AddComponent<PassiveFeetModule>();

                backDef.moduleId = "test_back";
                backDef.allowedSlotCategory = ModuleSlotCategory.Back;
                backDef.equippedPrefab = backPrefabObj.AddComponent<PassiveBackModule>();

                armDef.moduleId = "test_arm";
                armDef.allowedSlotCategory = ModuleSlotCategory.Arms;
                armDef.equippedPrefab = armPrefabObj.AddComponent<RivetCannonWeaponModule>();

                ChassisSocketSystem sockets = playerHost.AddComponent<ChassisSocketSystem>();
                PlayerBasicAttack basicAttack = playerHost.AddComponent<PlayerBasicAttack>();

                Transform leftSocket = new GameObject("WeaponSocket_Left").transform;
                Transform rightSocket = new GameObject("WeaponSocket_Right").transform;
                leftSocket.SetParent(playerHost.transform, false);
                rightSocket.SetParent(playerHost.transform, false);

                SetField(sockets, "weaponSocketTransforms", new[] { leftSocket, rightSocket });
                InvokePrivate(sockets, "Awake");
                InvokePrivate(basicAttack, "Awake");

                Assert.IsFalse(basicAttack.HasEquippedWeaponModules);
                Assert.AreEqual(0, sockets.EquippedWeaponCount);

                Assert.IsTrue(sockets.TryEquipModule(feetDef));
                Assert.AreEqual(1, sockets.EquippedCount);
                Assert.AreEqual(0, sockets.EquippedWeaponCount);
                Assert.IsFalse(basicAttack.HasEquippedWeaponModules);
                Assert.IsTrue(PlayerBasicAttack.ShouldFireShot(true, false, basicAttack.HasEquippedWeaponModules, 0f));

                Assert.IsTrue(sockets.TryEquipModule(backDef));
                Assert.AreEqual(2, sockets.EquippedCount);
                Assert.AreEqual(0, sockets.EquippedWeaponCount);
                Assert.IsFalse(basicAttack.HasEquippedWeaponModules);
                Assert.IsTrue(PlayerBasicAttack.ShouldFireShot(true, false, basicAttack.HasEquippedWeaponModules, 0f));

                Assert.IsTrue(sockets.TryEquipModule(armDef));
                Assert.AreEqual(3, sockets.EquippedCount);
                Assert.AreEqual(1, sockets.EquippedWeaponCount);
                Assert.IsTrue(basicAttack.HasEquippedWeaponModules);
                Assert.IsFalse(PlayerBasicAttack.ShouldFireShot(true, false, basicAttack.HasEquippedWeaponModules, 0f));
            }
            finally
            {
                Object.DestroyImmediate(playerHost);
                Object.DestroyImmediate(feetPrefabObj);
                Object.DestroyImmediate(backPrefabObj);
                Object.DestroyImmediate(armPrefabObj);
                Object.DestroyImmediate(feetDef);
                Object.DestroyImmediate(backDef);
                Object.DestroyImmediate(armDef);
            }
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"Field '{fieldName}' not found.");
            field.SetValue(target, value);
        }

        private static void InvokePrivate(object target, string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method, $"Method '{methodName}' not found.");
            method.Invoke(target, null);
        }
    }
}
