using NUnit.Framework;
using ScrapCircuit.Character;
using UnityEngine;

namespace ScrapCircuit.Tests.EditMode
{
    public sealed class PlayerAnimationControllerTests
    {
        [Test]
        public void ShouldPlayRun_ReturnsFalseAtOrBelowThreshold()
        {
            Assert.IsFalse(PlayerAnimationController.ShouldPlayRun(0f, 0.2f));
            Assert.IsFalse(PlayerAnimationController.ShouldPlayRun(0.2f, 0.2f));
        }

        [Test]
        public void ShouldPlayRun_ReturnsTrueAboveThreshold()
        {
            Assert.IsTrue(PlayerAnimationController.ShouldPlayRun(0.25f, 0.2f));
            Assert.IsTrue(PlayerAnimationController.ShouldPlayRun(7.5f, 0.2f));
        }

        [Test]
        public void ComputeNormalizedSpeed_ClampsAndRespectsThreshold()
        {
            Assert.AreEqual(0f, PlayerAnimationController.ComputeNormalizedSpeed(0.1f, 7.5f, 0.2f));
            Assert.AreEqual(0.5f, PlayerAnimationController.ComputeNormalizedSpeed(3.75f, 7.5f, 0.2f), 0.001f);
            Assert.AreEqual(1.0f, PlayerAnimationController.ComputeNormalizedSpeed(7.5f, 7.5f, 0.2f), 0.001f);
            Assert.AreEqual(1.5f, PlayerAnimationController.ComputeNormalizedSpeed(20f, 7.5f, 0.2f), 0.001f);
        }

        [Test]
        public void ComputeLocalMoveVector_FacingForward_MapsWorldDirectionsDirectly()
        {
            Vector3 forward = Vector3.forward;

            Vector2 fwd = PlayerAnimationController.ComputeLocalMoveVector(Vector3.forward * 7.5f, forward, 7.5f, 0.2f);
            Assert.AreEqual(0f, fwd.x, 0.001f);
            Assert.AreEqual(1f, fwd.y, 0.001f);

            Vector2 back = PlayerAnimationController.ComputeLocalMoveVector(Vector3.back * 7.5f, forward, 7.5f, 0.2f);
            Assert.AreEqual(0f, back.x, 0.001f);
            Assert.AreEqual(-1f, back.y, 0.001f);

            Vector2 left = PlayerAnimationController.ComputeLocalMoveVector(Vector3.left * 7.5f, forward, 7.5f, 0.2f);
            Assert.AreEqual(-1f, left.x, 0.001f);
            Assert.AreEqual(0f, left.y, 0.001f);

            Vector2 right = PlayerAnimationController.ComputeLocalMoveVector(Vector3.right * 7.5f, forward, 7.5f, 0.2f);
            Assert.AreEqual(1f, right.x, 0.001f);
            Assert.AreEqual(0f, right.y, 0.001f);
        }

        [Test]
        public void ComputeLocalMoveVector_FacingRight_MovingLeftBecomesBackward()
        {
            Vector3 facingRight = Vector3.right;

            Vector2 moveLeft = PlayerAnimationController.ComputeLocalMoveVector(Vector3.left * 7.5f, facingRight, 7.5f, 0.2f);
            Assert.AreEqual(0f, moveLeft.x, 0.001f);
            Assert.AreEqual(-1f, moveLeft.y, 0.001f);

            Vector2 moveForward = PlayerAnimationController.ComputeLocalMoveVector(Vector3.forward * 7.5f, facingRight, 7.5f, 0.2f);
            Assert.AreEqual(-1f, moveForward.x, 0.001f);
            Assert.AreEqual(0f, moveForward.y, 0.001f);

            Vector2 moveBack = PlayerAnimationController.ComputeLocalMoveVector(Vector3.back * 7.5f, facingRight, 7.5f, 0.2f);
            Assert.AreEqual(1f, moveBack.x, 0.001f);
            Assert.AreEqual(0f, moveBack.y, 0.001f);
        }

        [Test]
        public void ComputeLocalMoveVector_BelowThreshold_ReturnsZeroForIdle()
        {
            Vector2 idle = PlayerAnimationController.ComputeLocalMoveVector(new Vector3(0.05f, 0f, 0.05f), Vector3.right, 7.5f, 0.2f);
            Assert.AreEqual(Vector2.zero, idle);
        }
    }
}
