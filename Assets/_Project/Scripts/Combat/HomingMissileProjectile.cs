using System;
using ScrapCircuit.Core;
using UnityEngine;

namespace ScrapCircuit.Combat
{
    [DisallowMultipleComponent]
    public sealed class HomingMissileProjectile : MonoBehaviour
    {
        public const float ExpirationDamageMultiplier = 0.5f;

        private readonly RaycastHit[] _hitBuffer = new RaycastHit[8];
        private readonly Collider[] _overlapBuffer = new Collider[16];

        private Transform _ownerRoot;
        private Transform _target;
        private Vector3 _direction;
        private float _speed;
        private float _turnSpeedRadians;
        private float _damage;
        private float _explosionRadius;
        private float _hitRadius;
        private float _remainingLifetime;
        private LayerMask _hitMask;
        private Action<HomingMissileProjectile> _releaseCallback;
        private bool _active;

        public bool IsActive => _active;
        public Vector3 Direction => _direction;
        public float RemainingLifetime => _remainingLifetime;

        public static float ComputeExpirationDamage(float directDamage)
        {
            return Mathf.Floor(Mathf.Max(0f, directDamage) * ExpirationDamageMultiplier);
        }

        public void Launch(
            Vector3 position,
            Vector3 initialDirection,
            Transform target,
            float speed,
            float turnSpeedDegrees,
            float damage,
            float explosionRadius,
            float lifetime,
            float hitRadius,
            LayerMask hitMask,
            Transform ownerRoot,
            Action<HomingMissileProjectile> releaseCallback)
        {
            _ownerRoot = ownerRoot;
            _target = target;
            _direction = initialDirection;
            _direction.y = 0f;
            _direction = _direction.sqrMagnitude > 0.0001f ? _direction.normalized : Vector3.forward;
            _speed = Mathf.Max(1f, speed);
            _turnSpeedRadians = Mathf.Max(0f, turnSpeedDegrees) * Mathf.Deg2Rad;
            _damage = Mathf.Max(0f, damage);
            _explosionRadius = Mathf.Max(0.1f, explosionRadius);
            _hitRadius = Mathf.Max(0.05f, hitRadius);
            _remainingLifetime = Mathf.Max(0.1f, lifetime);
            _hitMask = hitMask;
            _releaseCallback = releaseCallback;
            _active = true;

            transform.SetPositionAndRotation(position, Quaternion.LookRotation(_direction, Vector3.up));
            gameObject.SetActive(true);
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        public void Tick(float deltaTime)
        {
            if (!_active || deltaTime <= 0f)
            {
                return;
            }

            _remainingLifetime -= deltaTime;
            if (_remainingLifetime <= 0f)
            {
                Explode(transform.position, ComputeExpirationDamage(_damage));
                return;
            }

            if (_target != null)
            {
                Vector3 toTarget = _target.position - transform.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.0001f)
                {
                    Vector3 desiredDir = toTarget.normalized;
                    _direction = Vector3.RotateTowards(_direction, desiredDir, _turnSpeedRadians * deltaTime, 0f);
                    _direction.y = 0f;
                    if (_direction.sqrMagnitude > 0.0001f)
                    {
                        _direction.Normalize();
                    }
                }
            }

            float stepDistance = _speed * deltaTime;
            Vector3 currentPos = transform.position;

            int hitCount = Physics.SphereCastNonAlloc(
                currentPos,
                _hitRadius,
                _direction,
                _hitBuffer,
                stepDistance,
                _hitMask,
                QueryTriggerInteraction.Ignore);

            if (hitCount > 0)
            {
                int closestIdx = -1;
                float closestDist = float.MaxValue;

                for (int i = 0; i < hitCount; i++)
                {
                    Transform hitTf = _hitBuffer[i].transform;
                    if (hitTf == null)
                    {
                        continue;
                    }

                    if (_ownerRoot != null && (hitTf == _ownerRoot || hitTf.IsChildOf(_ownerRoot)))
                    {
                        continue;
                    }

                    if (_hitBuffer[i].distance < closestDist)
                    {
                        closestDist = _hitBuffer[i].distance;
                        closestIdx = i;
                    }
                }

                if (closestIdx >= 0)
                {
                    Vector3 impactPos = _hitBuffer[closestIdx].point;
                    transform.position = impactPos;
                    Explode(impactPos, _damage);
                    return;
                }
            }

            Vector3 nextPos = currentPos + _direction * stepDistance;
            transform.SetPositionAndRotation(nextPos, Quaternion.LookRotation(_direction, Vector3.up));

            if (_target != null)
            {
                Vector3 planarDelta = _target.position - nextPos;
                planarDelta.y = 0f;
                float directRadius = _hitRadius + 0.45f;
                if (planarDelta.sqrMagnitude <= directRadius * directRadius)
                {
                    Explode(nextPos, _damage);
                }
            }
        }

        private void Explode(Vector3 explosionPos, float damageAmount)
        {
            if (!_active)
            {
                return;
            }

            IDamageable damagedTarget = null;
            int overlapCount = Physics.OverlapSphereNonAlloc(
                explosionPos,
                _explosionRadius,
                _overlapBuffer,
                _hitMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < overlapCount; i++)
            {
                Collider col = _overlapBuffer[i];
                if (col == null)
                {
                    continue;
                }

                Transform hitTf = col.transform;
                if (_ownerRoot != null && (hitTf == _ownerRoot || hitTf.IsChildOf(_ownerRoot)))
                {
                    continue;
                }

                if (_target != null && hitTf != _target && !hitTf.IsChildOf(_target))
                {
                    continue;
                }

                IDamageable damageable = hitTf.GetComponentInParent<IDamageable>();
                if (damageable != null && damageable != damagedTarget && !damageable.IsDead)
                {
                    damageable.TakeDamage(damageAmount);
                    damagedTarget = damageable;
                }
            }

            if (damagedTarget == null && _target != null)
            {
                Vector3 planarDelta = _target.position - explosionPos;
                planarDelta.y = 0f;
                if (planarDelta.sqrMagnitude <= _explosionRadius * _explosionRadius)
                {
                    IDamageable targetDamageable = _target.GetComponent<IDamageable>();
                    if (targetDamageable != null && !targetDamageable.IsDead)
                    {
                        targetDamageable.TakeDamage(damageAmount);
                    }
                }
            }

            DeathSmokePool.Instance?.SpawnSmoke(explosionPos);
            ReturnToPool();
        }

        private void ReturnToPool()
        {
            if (!_active)
            {
                return;
            }

            _active = false;
            gameObject.SetActive(false);
            _releaseCallback?.Invoke(this);
        }
    }
}
