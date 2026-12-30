using NUnit.Framework;
using ScrapCircuit.Character;
using ScrapCircuit.UI;

namespace ScrapCircuit.Tests.EditMode
{
    public sealed class PlayerDeathAndGameOverTests
    {
        [Test]
        public void EvaluateFallNormalized_StartsAtZeroAndSettlesAtOne()
        {
            Assert.AreEqual(0f, PlayerDeathSequence.EvaluateFallNormalized(0f, 0.75f), 0.0001f);
            Assert.Greater(PlayerDeathSequence.EvaluateFallNormalized(0.4f, 0.75f), 0f);
            Assert.AreEqual(1f, PlayerDeathSequence.EvaluateFallNormalized(0.75f, 0.75f), 0.0001f);
            Assert.AreEqual(1f, PlayerDeathSequence.EvaluateFallNormalized(2f, 0.75f), 0.0001f);
            Assert.AreEqual(1f, PlayerDeathSequence.EvaluateFallNormalized(0f, 0f), 0.0001f);
        }

        [Test]
        public void EvaluateFallAngle_ReachesTargetAngleWithSideSign()
        {
            Assert.AreEqual(-90f, PlayerDeathSequence.EvaluateFallAngle(0.75f, 0.75f, 90f, -1f), 0.001f);
            Assert.AreEqual(90f, PlayerDeathSequence.EvaluateFallAngle(0.75f, 0.75f, 90f, 1f), 0.001f);
        }

        [Test]
        public void ComputeFloorLiftY_PreventsClippingBelowFloor()
        {
            Assert.AreEqual(0.42f, PlayerDeathSequence.ComputeFloorLiftY(-0.4f, 0f, 0.02f), 0.0001f);
            Assert.AreEqual(0f, PlayerDeathSequence.ComputeFloorLiftY(0.15f, 0f, 0.02f), 0.0001f);
        }

        [Test]
        public void ShouldShowOverlay_WaitsForDelayAfterDeath()
        {
            Assert.IsFalse(GameOverScreenController.ShouldShowOverlay(false, 5f, 2f));
            Assert.IsFalse(GameOverScreenController.ShouldShowOverlay(true, 0f, 2f));
            Assert.IsFalse(GameOverScreenController.ShouldShowOverlay(true, 1.99f, 2f));
            Assert.IsTrue(GameOverScreenController.ShouldShowOverlay(true, 2f, 2f));
            Assert.IsTrue(GameOverScreenController.ShouldShowOverlay(true, 3.5f, 2f));
        }

        [Test]
        public void ResolveRestartTargetScene_PrefersStageHubOverActiveStageScene()
        {
            Assert.AreEqual("MainHub", GameOverScreenController.ResolveRestartTargetScene(string.Empty, "MainHub", "Stage_Factory"));
            Assert.AreEqual("CustomScene", GameOverScreenController.ResolveRestartTargetScene("CustomScene", "MainHub", "Stage_Factory"));
            Assert.AreEqual("Gym_Greybox", GameOverScreenController.ResolveRestartTargetScene(string.Empty, string.Empty, "Gym_Greybox"));
        }

        [Test]
        public void ResolveRestartButtonLabel_UsesReturnToHubInsideStages()
        {
            Assert.AreEqual("Voltar ao Hub", GameOverScreenController.ResolveRestartButtonLabel(string.Empty, "MainHub", "Recomeçar Fase"));
            Assert.AreEqual("Sair da Arena", GameOverScreenController.ResolveRestartButtonLabel("Sair da Arena", "MainHub", "Recomeçar Fase"));
            Assert.AreEqual("Recomeçar Fase", GameOverScreenController.ResolveRestartButtonLabel(string.Empty, string.Empty, "Recomeçar Fase"));
        }
    }
}
