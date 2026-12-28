using NUnit.Framework;
using ScrapCircuit.Circuit;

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
    }
}
