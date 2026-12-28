using NUnit.Framework;
using ScrapCircuit.Character;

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
    }
}
