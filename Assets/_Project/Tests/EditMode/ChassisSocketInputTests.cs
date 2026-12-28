using NUnit.Framework;
using ScrapCircuit.Circuit;

namespace ScrapCircuit.Tests.EditMode
{
    public sealed class ChassisSocketInputTests
    {
        [Test]
        public void ResolveSocketFireChannel_MapsBySocketNameFirst()
        {
            Assert.AreEqual(SocketFireChannel.Left, ChassisSocketSystem.ResolveSocketFireChannel("WeaponSocket_Left", 1));
            Assert.AreEqual(SocketFireChannel.Right, ChassisSocketSystem.ResolveSocketFireChannel("WeaponSocket_Right", 0));
            Assert.AreEqual(SocketFireChannel.Left, ChassisSocketSystem.ResolveSocketFireChannel("left_mount", 1));
            Assert.AreEqual(SocketFireChannel.Right, ChassisSocketSystem.ResolveSocketFireChannel("right_mount", 0));
            Assert.AreEqual(SocketFireChannel.Passive, ChassisSocketSystem.ResolveSocketFireChannel("ModuleSocket_Back", 0));
            Assert.AreEqual(SocketFireChannel.Passive, ChassisSocketSystem.ResolveSocketFireChannel("ModuleSocket_Feet", 1));
        }

        [Test]
        public void ResolveSocketFireChannel_FallsBackByIndexWhenUnnamed()
        {
            Assert.AreEqual(SocketFireChannel.Left, ChassisSocketSystem.ResolveSocketFireChannel("Socket_A", 0));
            Assert.AreEqual(SocketFireChannel.Right, ChassisSocketSystem.ResolveSocketFireChannel("Socket_B", 1));
            Assert.AreEqual(SocketFireChannel.Passive, ChassisSocketSystem.ResolveSocketFireChannel("Socket_C", 2));
            Assert.AreEqual(SocketFireChannel.Passive, ChassisSocketSystem.ResolveSocketFireChannel("Socket_D", 3));
            Assert.AreEqual(SocketFireChannel.Left, ChassisSocketSystem.ResolveSocketFireChannel(null, 0));
            Assert.AreEqual(SocketFireChannel.Right, ChassisSocketSystem.ResolveSocketFireChannel("", 1));
        }

        [Test]
        public void ResolveSocketType_IdentifiesArmsBackAndFeet()
        {
            Assert.AreEqual(ChassisSocketType.LeftArm, ChassisSocketSystem.ResolveSocketType("WeaponSocket_Left", 3));
            Assert.AreEqual(ChassisSocketType.RightArm, ChassisSocketSystem.ResolveSocketType("WeaponSocket_Right", 2));
            Assert.AreEqual(ChassisSocketType.Back, ChassisSocketSystem.ResolveSocketType("ModuleSocket_Back", 0));
            Assert.AreEqual(ChassisSocketType.Feet, ChassisSocketSystem.ResolveSocketType("ModuleSocket_Feet", 0));
            Assert.AreEqual(ChassisSocketType.Feet, ChassisSocketSystem.ResolveSocketType("Leg_Mount", 1));
            Assert.AreEqual(ChassisSocketType.Back, ChassisSocketSystem.ResolveSocketType(null, 2));
            Assert.AreEqual(ChassisSocketType.Feet, ChassisSocketSystem.ResolveSocketType(null, 3));
        }

        [Test]
        public void ModuleDefinition_RestrictsModulesBySlotCategory()
        {
            Assert.IsTrue(ModuleDefinition.IsCompatible(ModuleSlotCategory.Arms, ChassisSocketType.LeftArm));
            Assert.IsTrue(ModuleDefinition.IsCompatible(ModuleSlotCategory.Arms, ChassisSocketType.RightArm));
            Assert.IsFalse(ModuleDefinition.IsCompatible(ModuleSlotCategory.Arms, ChassisSocketType.Back));
            Assert.IsFalse(ModuleDefinition.IsCompatible(ModuleSlotCategory.Arms, ChassisSocketType.Feet));

            Assert.IsTrue(ModuleDefinition.IsCompatible(ModuleSlotCategory.Back, ChassisSocketType.Back));
            Assert.IsFalse(ModuleDefinition.IsCompatible(ModuleSlotCategory.Back, ChassisSocketType.LeftArm));
            Assert.IsFalse(ModuleDefinition.IsCompatible(ModuleSlotCategory.Back, ChassisSocketType.Feet));

            Assert.IsTrue(ModuleDefinition.IsCompatible(ModuleSlotCategory.Feet, ChassisSocketType.Feet));
            Assert.IsFalse(ModuleDefinition.IsCompatible(ModuleSlotCategory.Feet, ChassisSocketType.RightArm));
            Assert.IsFalse(ModuleDefinition.IsCompatible(ModuleSlotCategory.Feet, ChassisSocketType.Back));

            Assert.IsTrue(ModuleDefinition.IsCompatible(ModuleSlotCategory.Any, ChassisSocketType.LeftArm));
            Assert.IsTrue(ModuleDefinition.IsCompatible(ModuleSlotCategory.Any, ChassisSocketType.Back));
            Assert.IsTrue(ModuleDefinition.IsCompatible(ModuleSlotCategory.Any, ChassisSocketType.Feet));
        }
    }
}
