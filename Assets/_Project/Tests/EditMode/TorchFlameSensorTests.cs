using NUnit.Framework;
using ScrapCircuit.Enemies;
using UnityEngine;

namespace ScrapCircuit.Tests.EditMode
{
    public sealed class TorchFlameSensorTests
    {
        [Test]
        public void ComputeFlameLength_ClampsToMinimumForTinyRange()
        {
            Assert.That(TorchFlameSensor.ComputeFlameLength(0.1f), Is.EqualTo(0.4f).Within(0.0001f));
            Assert.That(TorchFlameSensor.ComputeFlameLength(3.0f), Is.EqualTo(3.0f - 0.9f * 0.35f).Within(0.0001f));
        }

        [Test]
        public void HasOverlappingParticleInBuffer_IgnoresFadingTailAndHitsLiveParticle()
        {
            ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[2];

            buffer[0] = new ParticleSystem.Particle
            {
                position = new Vector3(1f, 0f, 1f),
                startLifetime = 1f,
                remainingLifetime = 0.1f
            };

            Assert.That(
                TorchFlameSensor.HasOverlappingParticleInBuffer(buffer, 1, new Vector3(1f, 0f, 1f), 0.55f),
                Is.False);

            buffer[1] = new ParticleSystem.Particle
            {
                position = new Vector3(1.2f, 5f, 1.1f),
                startLifetime = 1f,
                remainingLifetime = 0.6f
            };

            Assert.That(
                TorchFlameSensor.HasOverlappingParticleInBuffer(buffer, 2, new Vector3(1f, 0f, 1f), 0.55f),
                Is.True);
        }

        [Test]
        public void HasOverlappingParticleInBuffer_ReturnsFalseWhenOutsideRadius()
        {
            ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[1];
            buffer[0] = new ParticleSystem.Particle
            {
                position = new Vector3(5f, 0f, 5f),
                startLifetime = 1f,
                remainingLifetime = 0.8f
            };

            Assert.That(
                TorchFlameSensor.HasOverlappingParticleInBuffer(buffer, 1, Vector3.zero, 0.55f),
                Is.False);
        }
    }
}
