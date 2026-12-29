using System.Reflection;
using NUnit.Framework;
using ScrapCircuit.Circuit;
using ScrapCircuit.UI;
using UnityEngine;

namespace ScrapCircuit.Tests.EditMode
{
    public sealed class ModulePickupInteractionTests
    {
        [Test]
        public void CanTriggerPickup_RequiresContactAndInteractPress()
        {
            Assert.IsFalse(ModulePickup.CanTriggerPickup(false, true, true, false, 0f, 1f));
            Assert.IsFalse(ModulePickup.CanTriggerPickup(false, false, true, true, 0f, 1f));
            Assert.IsTrue(ModulePickup.CanTriggerPickup(false, true, true, true, 0f, 1f));
        }

        [Test]
        public void CanTriggerPickup_BlocksWhenCollectedPausedOrOnCooldown()
        {
            Assert.IsFalse(ModulePickup.CanTriggerPickup(true, true, true, true, 0f, 1f));
            Assert.IsFalse(ModulePickup.CanTriggerPickup(false, true, true, true, 0.2f, 1f));
            Assert.IsFalse(ModulePickup.CanTriggerPickup(false, true, true, true, 0f, 0f));
            Assert.IsFalse(ModulePickup.CanTriggerPickup(false, true, false, true, 0f, 1f));
        }

        [Test]
        public void AutoEquipOnConfirm_ResolvesDirectlyForBackAndFeet_ButNotArms()
        {
            GameObject host = new GameObject("TestAutoEquipHost");
            ModuleDefinition feetDef = ScriptableObject.CreateInstance<ModuleDefinition>();
            ModuleDefinition backDef = ScriptableObject.CreateInstance<ModuleDefinition>();
            ModuleDefinition armDef = ScriptableObject.CreateInstance<ModuleDefinition>();

            try
            {
                feetDef.allowedSlotCategory = ModuleSlotCategory.Feet;
                backDef.allowedSlotCategory = ModuleSlotCategory.Back;
                armDef.allowedSlotCategory = ModuleSlotCategory.Arms;

                ChassisSocketSystem sockets = host.AddComponent<ChassisSocketSystem>();
                Transform leftSocket = new GameObject("WeaponSocket_Left").transform;
                Transform rightSocket = new GameObject("WeaponSocket_Right").transform;
                leftSocket.SetParent(host.transform, false);
                rightSocket.SetParent(host.transform, false);

                FieldInfo socketsField = typeof(ChassisSocketSystem).GetField("weaponSocketTransforms", BindingFlags.Instance | BindingFlags.NonPublic);
                MethodInfo awakeMethod = typeof(ChassisSocketSystem).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
                socketsField.SetValue(sockets, new[] { leftSocket, rightSocket });
                awakeMethod.Invoke(sockets, null);

                Assert.IsTrue(ModulePickupUiController.TryResolveAutoEquipSocketIndex(sockets, feetDef, out int feetIndex));
                Assert.AreEqual(ChassisSocketType.Feet, sockets.GetSocketType(feetIndex));

                Assert.IsTrue(ModulePickupUiController.TryResolveAutoEquipSocketIndex(sockets, backDef, out int backIndex));
                Assert.AreEqual(ChassisSocketType.Back, sockets.GetSocketType(backIndex));

                Assert.IsFalse(ModulePickupUiController.TryResolveAutoEquipSocketIndex(sockets, armDef, out int armIndex));
                Assert.AreEqual(-1, armIndex);
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(feetDef);
                Object.DestroyImmediate(backDef);
                Object.DestroyImmediate(armDef);
            }
        }
    }
}
