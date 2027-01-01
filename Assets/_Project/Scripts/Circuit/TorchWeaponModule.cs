using System.Collections.Generic;
using ScrapCircuit.Core;
using UnityEngine;

namespace ScrapCircuit.Circuit
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(30)]
    public sealed class TorchWeaponModule : WeaponModuleBase
    {
        [Header("References")]
        [SerializeField] private ParticleSystem flameParticles;
        [SerializeField] private AudioSource flameLoopAudio;

        [Header("Torch Stats")]
        [SerializeField, Min(1f)] private float damagePerSecond = 40f;
        [SerializeField, Min(0.05f)] private float damageTickInterval = 0.2f;
        [SerializeField, Min(0.5f)] private float flameLength = 2.6f;
        [SerializeField, Range(5f, 45f)] private float flameConeHalfAngle = 16f;
        [SerializeField, Min(0.05f)] private float flameBeamRadius = 0.35f;

        [Header("Emitter Alignment")]
        [SerializeField, Range(0f, 0.99f)] private float ignitionAlignmentDot = 0.92f;
        [SerializeField, Min(0f)] private float maxIgnitionDelay = 0.05f;

        private readonly Collider[] _overlapBuffer = new Collider[16];
        private readonly RaycastHit[] _losBuffer = new RaycastHit[8];
        private readonly HashSet<int> _hitTargetIds = new HashSet<int>(16);

        private Transform _nozzleAnchor;
        private GameObject _detachedFlameVfxObject;
        private Vector3 _lastFlatAimDirection = Vector3.forward;
        private float _tickTimer;
        private float _ignitionWaitTimer;
        private bool _isTriggerActive;
        private bool _wasFiring;

        public override bool HasReadyCarryStance => true;
        public Transform FlameEmitterTransform => flameParticles != null ? flameParticles.transform : null;
        public Transform NozzleAnchor => _nozzleAnchor;

        public override void Initialize(ModuleDefinition definition, Transform ownerRoot, LayerMask hitMask)
        {
            base.Initialize(definition, ownerRoot, hitMask);
            EnsureDetachedFlameEmitter(ownerRoot);
            _lastFlatAimDirection = ResolveFlatAimDirection(ownerRoot != null ? ownerRoot.forward : transform.forward);
            SyncFlameEmitterTransform(useAimRotation: false);
            SetFlameActive(false);
        }

        public override void TickWeapon(bool isTriggerHeld, Vector3 aimDirection, Vector3 aimWorldPoint, float deltaTime)
        {
            _lastFlatAimDirection = ResolveFlatAimDirection(aimDirection);

            if (!isTriggerHeld)
            {
                _isTriggerActive = false;
                _ignitionWaitTimer = 0f;
                if (_wasFiring)
                {
                    _wasFiring = false;
                    SetFlameActive(false);
                }
                return;
            }

            _isTriggerActive = true;
            if (flameParticles != null)
            {
                flameParticles.transform.rotation = Quaternion.LookRotation(_lastFlatAimDirection, Vector3.up);
            }

            if (!IsAimPoseReady)
            {
                _ignitionWaitTimer = 0f;
                if (_wasFiring)
                {
                    _wasFiring = false;
                    SetFlameActive(false);
                }
                return;
            }

            if (!_wasFiring)
            {
                _ignitionWaitTimer += Mathf.Max(0f, deltaTime);
                if (!IsBarrelAlignedForIgnition(_lastFlatAimDirection) && _ignitionWaitTimer < maxIgnitionDelay)
                {
                    return;
                }

                SyncFlameEmitterTransform(useAimRotation: true);
                _wasFiring = true;
                _tickTimer = 0.1f;
                SetFlameActive(true);
            }
            else if (flameParticles != null && !flameParticles.isEmitting)
            {
                flameParticles.Play(true);
            }

            _tickTimer -= deltaTime;
            if (_tickTimer <= 0f)
            {
                _tickTimer = damageTickInterval;
                ApplyFlameDamage(_lastFlatAimDirection);
            }
        }

        private void LateUpdate()
        {
            SyncFlameEmitterTransform(useAimRotation: _isTriggerActive || _wasFiring);
        }

        public override void OnDetached()
        {
            _isTriggerActive = false;
            _ignitionWaitTimer = 0f;
            _wasFiring = false;
            SetFlameActive(false);
        }

        private void OnDisable()
        {
            _isTriggerActive = false;
            _ignitionWaitTimer = 0f;
            _wasFiring = false;
            SetFlameActive(false);
        }

        private void OnDestroy()
        {
            if (_detachedFlameVfxObject == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(_detachedFlameVfxObject);
            }
            else
            {
                DestroyImmediate(_detachedFlameVfxObject);
            }

            _detachedFlameVfxObject = null;
        }

        public void SyncFlameEmitterTransform(bool useAimRotation)
        {
            if (flameParticles == null)
            {
                return;
            }

            Transform anchor = _nozzleAnchor != null ? _nozzleAnchor : transform;
            flameParticles.transform.position = anchor.position;

            if (useAimRotation && _lastFlatAimDirection.sqrMagnitude > 0.0001f)
            {
                flameParticles.transform.rotation = Quaternion.LookRotation(_lastFlatAimDirection, Vector3.up);
            }
            else
            {
                flameParticles.transform.rotation = anchor.rotation;
            }
        }

        private void EnsureDetachedFlameEmitter(Transform ownerRoot)
        {
            if (flameParticles == null)
            {
                return;
            }

            Transform emitterTf = flameParticles.transform;
            if (_nozzleAnchor == null)
            {
                GameObject anchorGo = new GameObject("TorchNozzleAnchor");
                _nozzleAnchor = anchorGo.transform;
                _nozzleAnchor.SetParent(transform, false);
                if (emitterTf.parent == transform)
                {
                    _nozzleAnchor.localPosition = emitterTf.localPosition;
                    _nozzleAnchor.localRotation = emitterTf.localRotation;
                }
                else
                {
                    _nozzleAnchor.position = emitterTf.position;
                    _nozzleAnchor.rotation = emitterTf.rotation;
                }
            }

            if (ownerRoot != null && emitterTf.parent != ownerRoot)
            {
                emitterTf.SetParent(ownerRoot, true);
                emitterTf.localScale = Vector3.one;
                _detachedFlameVfxObject = emitterTf.gameObject;
            }
        }

        private bool IsBarrelAlignedForIgnition(Vector3 flatAimDirection)
        {
            Transform anchor = _nozzleAnchor != null ? _nozzleAnchor : transform;
            return Vector3.Dot(anchor.forward, flatAimDirection) >= ignitionAlignmentDot;
        }

        private Vector3 ResolveFlatAimDirection(Vector3 aimDirection)
        {
            Vector3 flat = new Vector3(aimDirection.x, 0f, aimDirection.z);
            if (flat.sqrMagnitude > 0.0001f)
            {
                return flat.normalized;
            }

            Vector3 fallback = new Vector3(transform.forward.x, 0f, transform.forward.z);
            if (fallback.sqrMagnitude > 0.0001f)
            {
                return fallback.normalized;
            }

            return _lastFlatAimDirection.sqrMagnitude > 0.0001f ? _lastFlatAimDirection.normalized : Vector3.forward;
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
                    if (!flameParticles.isEmitting)
                    {
                        flameParticles.Play(true);
                    }
                }
                else if (flameParticles.isEmitting)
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
