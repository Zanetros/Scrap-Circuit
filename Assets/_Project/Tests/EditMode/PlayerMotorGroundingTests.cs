using NUnit.Framework;
using ScrapCircuit.Character;
using UnityEngine;

namespace ScrapCircuit.Tests.EditMode
{
    public sealed class PlayerMotorGroundingTests
    {
        [Test]
        public void ComputeGroundedControllerCenterY_AlignsBottomToLocalZero()
        {
            const float height = 1.8f;
            const float skinWidth = 0.08f;

            float centerY = PlayerMotor.ComputeGroundedControllerCenterY(height, skinWidth);
            float bottomY = centerY - height * 0.5f - skinWidth;

            Assert.AreEqual(0.98f, centerY, 0.0001f);
            Assert.AreEqual(0f, bottomY, 0.0001f);
        }

        [Test]
        public void ComputeGroundedControllerCenterY_HandlesCustomAndZeroValues()
        {
            Assert.AreEqual(1.05f, PlayerMotor.ComputeGroundedControllerCenterY(2.0f, 0.05f), 0.0001f);
            Assert.AreEqual(0.9f, PlayerMotor.ComputeGroundedControllerCenterY(1.8f, 0f), 0.0001f);
            Assert.AreEqual(0f, PlayerMotor.ComputeGroundedControllerCenterY(-1f, -0.1f), 0.0001f);
        }

        [Test]
        public void ResolveWalkDirection_AllowsMovementWhileFiringUnlessMultiplierIsZero()
        {
            Vector3 north = Vector3.forward;
            Assert.AreEqual(north, PlayerMotor.ResolveWalkDirection(north, false));
            Assert.AreEqual(north, PlayerMotor.ResolveWalkDirection(north, true, 0.5f));
            Assert.AreEqual(Vector3.zero, PlayerMotor.ResolveWalkDirection(north, true, 0f));
        }

        [Test]
        public void ApplyFiringSpeedMultiplier_HalvesMoveSpeedWhileFiring()
        {
            Assert.AreEqual(8f, PlayerMotor.ApplyFiringSpeedMultiplier(8f, false, 0.5f), 0.0001f);
            Assert.AreEqual(4f, PlayerMotor.ApplyFiringSpeedMultiplier(8f, true, 0.5f), 0.0001f);
            Assert.AreEqual(0f, PlayerMotor.ApplyFiringSpeedMultiplier(8f, true, 0f), 0.0001f);
        }

        [Test]
        public void ComputeDesiredFacingDirection_UsesMovementNormallyAndAimWhileFiring()
        {
            Vector3 moveFacing = PlayerMotor.ComputeDesiredFacingDirection(false, true, Vector3.right, Vector3.forward * 5f);
            Assert.AreEqual(Vector3.forward, moveFacing);

            Vector3 idleFacing = PlayerMotor.ComputeDesiredFacingDirection(false, true, Vector3.right, Vector3.zero);
            Assert.AreEqual(Vector3.zero, idleFacing);

            Vector3 fireFacing = PlayerMotor.ComputeDesiredFacingDirection(true, true, Vector3.right, Vector3.forward * 5f);
            Assert.AreEqual(Vector3.right, fireFacing);
        }
    }
}
