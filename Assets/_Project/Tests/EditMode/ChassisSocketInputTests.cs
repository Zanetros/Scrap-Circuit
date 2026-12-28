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
        }

        [Test]
        public void ResolveSocketFireChannel_FallsBackToParityWhenUnnamed()
        {
            Assert.AreEqual(SocketFireChannel.Left, ChassisSocketSystem.ResolveSocketFireChannel("Socket_A", 0));
            Assert.AreEqual(SocketFireChannel.Right, ChassisSocketSystem.ResolveSocketFireChannel("Socket_B", 1));
            Assert.AreEqual(SocketFireChannel.Left, ChassisSocketSystem.ResolveSocketFireChannel(null, 0));
            Assert.AreEqual(SocketFireChannel.Right, ChassisSocketSystem.ResolveSocketFireChannel("", 1));
        }
    }
}
