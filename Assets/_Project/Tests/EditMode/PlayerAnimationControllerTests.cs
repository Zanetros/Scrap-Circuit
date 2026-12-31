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

        [Test]
        public void ComputeLocalMoveVector_AboveStrideReferenceSpeed_ClampsToUnitCircle()
        {
            Vector2 run = PlayerAnimationController.ComputeLocalMoveVector(Vector3.forward * 7.2f, Vector3.forward, 4.2f, 0.2f);
            Assert.AreEqual(0f, run.x, 0.001f);
            Assert.AreEqual(1f, run.y, 0.001f);
        }

        [Test]
        public void ComputeAnimationPlaybackSpeed_MatchesStrideAndRespectsBounds()
        {
            Assert.AreEqual(1f, PlayerAnimationController.ComputeAnimationPlaybackSpeed(0f, 4.2f, 0.2f, 0.75f, 2.25f), 0.001f);
            Assert.AreEqual(1f, PlayerAnimationController.ComputeAnimationPlaybackSpeed(2.1f, 4.2f, 0.2f, 0.75f, 2.25f), 0.001f);
            Assert.AreEqual(1f, PlayerAnimationController.ComputeAnimationPlaybackSpeed(4.2f, 4.2f, 0.2f, 0.75f, 2.25f), 0.001f);
            Assert.AreEqual(7.2f / 4.2f, PlayerAnimationController.ComputeAnimationPlaybackSpeed(7.2f, 4.2f, 0.2f, 0.75f, 2.25f), 0.001f);
            Assert.AreEqual(2.25f, PlayerAnimationController.ComputeAnimationPlaybackSpeed(20f, 4.2f, 0.2f, 0.75f, 2.25f), 0.001f);
        }

        [Test]
        public void UpdateTurnInPlaceState_KeepsFeetPlantedInsideThreshold_ThenStepsWhenExceeded()
        {
            PlayerAnimationController.UpdateTurnInPlaceState(
                0f, 30f, false, false, 42f, 5f, 240f, 540f, 6.5f, 16f, 0.02f,
                out float yawSmall, out bool turningSmall, out float velSmall);

            Assert.AreEqual(0f, yawSmall, 0.001f);
            Assert.IsFalse(turningSmall);
            Assert.AreEqual(0f, velSmall, 0.001f);

            PlayerAnimationController.UpdateTurnInPlaceState(
                0f, 60f, false, false, 42f, 5f, 240f, 540f, 6.5f, 16f, 0.05f,
                out float yawTurn, out bool turningLarge, out float velTurn);

            Assert.IsTrue(turningLarge);
            Assert.Greater(yawTurn, 0f);
            Assert.Greater(velTurn, 0f);

            PlayerAnimationController.UpdateTurnInPlaceState(
                57f, 60f, false, true, 42f, 5f, 240f, 540f, 6.5f, 16f, 0.05f,
                out float yawStop, out bool turningStop, out float _);

            Assert.IsFalse(turningStop);
            Assert.AreEqual(57f, yawStop, 0.001f);
        }

        [Test]
        public void ComputeTurnInPlaceMoveVector_AndUpperBodyTwist_MatchTurnDirection()
        {
            Vector2 rightStep = PlayerAnimationController.ComputeTurnInPlaceMoveVector(260f, 260f, 0.85f);
            Assert.AreEqual(0.85f, rightStep.x, 0.001f);
            Assert.Less(rightStep.y, 0f);

            Vector2 leftStep = PlayerAnimationController.ComputeTurnInPlaceMoveVector(-260f, 260f, 0.85f);
            Assert.AreEqual(-0.85f, leftStep.x, 0.001f);

            Assert.AreEqual(35f, PlayerAnimationController.ComputeUpperBodyAimTwist(0f, 35f, 65f), 0.001f);
            Assert.AreEqual(-65f, PlayerAnimationController.ComputeUpperBodyAimTwist(0f, -120f, 65f), 0.001f);

            Assert.AreEqual(0f, PlayerAnimationController.ComputeTurnInPlaceBlend(0f, 260f), 0.001f);
            Assert.AreEqual(1f, PlayerAnimationController.ComputeTurnInPlaceBlend(300f, 260f), 0.001f);
            Assert.AreEqual(-0.5f, PlayerAnimationController.ComputeTurnInPlaceBlend(-130f, 260f), 0.001f);
        }
    }
}
