using UnityEngine;

namespace ScrapCircuit.Enemies
{
    public static class TorchFlameSensor
    {
        private const float NozzleOffset = 0.9f;
        private const float VisibleLifetimeFraction = 0.75f;
        private const float FadingTailThreshold = 0.25f;

        public static float ComputeFlameLength(float attackRange)
        {
            return Mathf.Max(0.4f, attackRange - NozzleOffset * 0.35f);
        }

        public static void SyncFlameSpeedToRange(ParticleSystem particles, float attackRange)
        {
            if (particles == null)
            {
                return;
            }

            ParticleSystem.MainModule main = particles.main;
            float visibleLifetime = Mathf.Max(
                0.1f,
                (main.startLifetime.constantMin + main.startLifetime.constantMax) * 0.5f * VisibleLifetimeFraction);
            float baseSpeed = ComputeFlameLength(attackRange) / visibleLifetime;
            main.startSpeed = new ParticleSystem.MinMaxCurve(baseSpeed * 0.88f, baseSpeed * 1.12f);
        }

        public static void SetFlameActive(ParticleSystem particles, AudioSource loopAudio, bool active)
        {
            if (particles != null)
            {
                if (active)
                {
                    if (!particles.isEmitting)
                    {
                        particles.Play(true);
                    }
                }
                else if (particles.isEmitting)
                {
                    particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }

            if (loopAudio != null)
            {
                if (active)
                {
                    if (!loopAudio.isPlaying)
                    {
                        loopAudio.Play();
                    }
                }
                else if (loopAudio.isPlaying)
                {
                    loopAudio.Stop();
                }
            }
        }

        public static bool HasOverlappingFlameParticle(
            ParticleSystem particles,
            ParticleSystem.Particle[] buffer,
            Vector3 targetPosition,
            float hitRadius)
        {
            if (particles == null || buffer == null || buffer.Length == 0)
            {
                return false;
            }

            int aliveCount = particles.GetParticles(buffer);
            if (aliveCount <= 0)
            {
                return false;
            }

            ParticleSystem.MainModule main = particles.main;
            Transform spaceTransform = null;
            if (main.simulationSpace == ParticleSystemSimulationSpace.Local)
            {
                spaceTransform = particles.transform;
            }
            else if (main.simulationSpace == ParticleSystemSimulationSpace.Custom)
            {
                spaceTransform = main.customSimulationSpace;
            }

            if (spaceTransform != null)
            {
                int count = Mathf.Min(aliveCount, buffer.Length);
                for (int i = 0; i < count; i++)
                {
                    buffer[i].position = spaceTransform.TransformPoint(buffer[i].position);
                }
            }

            return HasOverlappingParticleInBuffer(buffer, aliveCount, targetPosition, hitRadius);
        }

        public static bool HasOverlappingParticleInBuffer(
            ParticleSystem.Particle[] buffer,
            int aliveCount,
            Vector3 targetPosition,
            float hitRadius)
        {
            if (buffer == null || aliveCount <= 0 || hitRadius < 0f)
            {
                return false;
            }

            int count = Mathf.Min(aliveCount, buffer.Length);
            float hitRadiusSq = hitRadius * hitRadius;

            for (int i = 0; i < count; i++)
            {
                ParticleSystem.Particle p = buffer[i];
                if (p.startLifetime > 0f && p.remainingLifetime < p.startLifetime * FadingTailThreshold)
                {
                    continue;
                }

                float dx = p.position.x - targetPosition.x;
                float dz = p.position.z - targetPosition.z;
                if (dx * dx + dz * dz <= hitRadiusSq)
                {
                    return true;
                }
            }

            return false;
        }

        public static bool HasLineOfSight(Transform self, Transform target, float height, LayerMask lineOfSightMask)
        {
            return EnemyTargetingUtility.HasLineOfSight(self, target, height, lineOfSightMask);
        }
    }
}
