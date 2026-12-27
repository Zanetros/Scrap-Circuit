using System.Collections.Generic;
using ScrapCircuit.Core;
using UnityEngine;

namespace ScrapCircuit.Circuit
{
    /// <summary>
    /// Short-range flamethrower module. Multiple equipped TorchWeaponModules
    /// each run their own flame jet and damage ticks, combining DPS naturally.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TorchWeaponModule : WeaponModuleBase
    {
        [Header("References")]
        [SerializeField] private ParticleSystem flameParticles;
        [SerializeField] private AudioSource flameLoopAudio;

        [Header("Torch Stats")]
        [SerializeField, Min(1f)] private float damagePerSecond = 25f;
        [SerializeField, Min(0.05f)] private float damageTickInterval = 0.2f;
        [SerializeField, Min(0.5f)] private float flameLength = 2.6f;
        [SerializeField, Range(5f, 45f)] private float flameConeHalfAngle = 16f;
        [SerializeField, Min(0.05f)] private float flameBeamRadius = 0.35f;

        private readonly Collider[] _overlapBuffer = new Collider[16];
        private readonly RaycastHit[] _losBuffer = new RaycastHit[8];
        private readonly HashSet<int> _hitTargetIds = new HashSet<int>(16);

        private float _tickTimer;
        private bool _wasFiring;

        public override void Initialize(ModuleDefinition definition, Transform ownerRoot, LayerMask hitMask)
        {
            base.Initialize(definition, ownerRoot, hitMask);
            SetFlameActive(false);
        }

        public override void TickWeapon(bool isTriggerHeld, Vector3 aimDirection, Vector3 aimWorldPoint, float deltaTime)
        {
            if (!isTriggerHeld)
            {
                if (_wasFiring)
                {
                    _wasFiring = false;
                    SetFlameActive(false);
                }
                return;
            }

            if (!_wasFiring)
            {
                _wasFiring = true;
                _tickTimer = 0.1f; // Brief travel delay so flame visibly reaches target
                SetFlameActive(true);
            }

            _tickTimer -= deltaTime;
            if (_tickTimer <= 0f)
            {
                _tickTimer = damageTickInterval;
                ApplyFlameDamage(aimDirection);
            }
        }

        public override void OnDetached()
        {
            _wasFiring = false;
            SetFlameActive(false);
        }

        private void OnDisable()
        {
            _wasFiring = false;
            SetFlameActive(false);
        }

        private void ApplyFlameDamage(Vector3 aimDirection)
        {
            Vector3 nozzlePos = flameParticles != null
                ? flameParticles.transform.position
                : transform.position;

            Vector3 jetForward = flameParticles != null
                ? flameParticles.transform.forward
                : (aimDirection.sqrMagnitude > 0.001f ? aimDirection.normalized : transform.forward);
            jetForward.y = 0f;
            if (jetForward.sqrMagnitude < 0.001f)
            {
                jetForward = transform.forward;
            }
            jetForward.Normalize();

            Vector3 sphereCenter = nozzlePos + jetForward * (flameLength * 0.5f);
            float searchRadius = flameLength * 0.5f + flameBeamRadius + 0.5f;

            int hitCount = Physics.OverlapSphereNonAlloc(
                sphereCenter,
                searchRadius,
                _overlapBuffer,
                HitMask,
                QueryTriggerInteraction.Ignore);

            _hitTargetIds.Clear();

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = _overlapBuffer[i];
                if (col == null)
                {
                    continue;
                }

                Transform hitTf = col.transform;
                if (OwnerRoot != null && (hitTf == OwnerRoot || hitTf.IsChildOf(OwnerRoot)))
                {
                    continue;
                }

                IDamageable damageable = col.GetComponentInParent<IDamageable>();
                if (damageable == null || damageable.IsDead)
                {
                    continue;
                }

                Component damageableComp = damageable as Component;
                if (damageableComp == null || !_hitTargetIds.Add(damageableComp.GetInstanceID()))
                {
                    continue;
                }

                Vector3 targetCenter = col.bounds.center;
                Vector3 nozzleToTarget = new Vector3(targetCenter.x - nozzlePos.x, 0f, targetCenter.z - nozzlePos.z);

                float forwardDist = Vector3.Dot(nozzleToTarget, jetForward);
                if (forwardDist < -0.15f || forwardDist > flameLength)
                {
                    continue;
                }

                Vector3 closestOnJet = jetForward * Mathf.Max(0f, forwardDist);
                float lateralDist = (nozzleToTarget - closestOnJet).magnitude;
                float allowedRadius = flameBeamRadius + Mathf.Max(0f, forwardDist) * Mathf.Tan(flameConeHalfAngle * Mathf.Deg2Rad);

                if (lateralDist > allowedRadius)
                {
                    continue;
                }

                if (!HasLineOfSight(nozzlePos, damageableComp.transform, targetCenter))
                {
                    continue;
                }

                damageable.TakeDamage(damagePerSecond * damageTickInterval);
            }
        }

        private bool HasLineOfSight(Vector3 origin, Transform targetRoot, Vector3 targetPoint)
        {
            Vector3 flatTarget = new Vector3(targetPoint.x, origin.y, targetPoint.z);
            Vector3 delta = flatTarget - origin;
            float dist = delta.magnitude;
            if (dist <= 0.05f)
            {
                return true;
            }

            int rayHits = Physics.RaycastNonAlloc(
                origin,
                delta / dist,
                _losBuffer,
                dist,
                HitMask,
                QueryTriggerInteraction.Ignore);

            float nearestObstacle = float.MaxValue;
            float targetHitDist = dist;

            for (int i = 0; i < rayHits; i++)
            {
                Transform tf = _losBuffer[i].transform;
                if (OwnerRoot != null && (tf == OwnerRoot || tf.IsChildOf(OwnerRoot)))
                {
                    continue;
                }

                if (tf == targetRoot || tf.IsChildOf(targetRoot))
                {
                    if (_losBuffer[i].distance < targetHitDist)
                    {
                        targetHitDist = _losBuffer[i].distance;
                    }
                    continue;
                }

                if (_losBuffer[i].distance < nearestObstacle)
                {
                    nearestObstacle = _losBuffer[i].distance;
                }
            }

            return nearestObstacle > targetHitDist;
        }

        private void SetFlameActive(bool active)
        {
            if (flameParticles != null)
            {
                if (active)
                {
                    if (!flameParticles.isPlaying)
                    {
                        flameParticles.Play();
                    }
                }
                else if (flameParticles.isPlaying)
                {
                    flameParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }

            if (flameLoopAudio != null)
            {
                if (active)
                {
                    if (!flameLoopAudio.isPlaying)
                    {
                        flameLoopAudio.Play();
                    }
                }
                else if (flameLoopAudio.isPlaying)
                {
                    flameLoopAudio.Stop();
                }
            }
        }
    }
}
