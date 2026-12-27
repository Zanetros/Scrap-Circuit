using System;
using ScrapCircuit.Core;
using UnityEngine;

namespace ScrapCircuit.Combat
{
    /// <summary>
    /// Zero-GC pooled projectile using swept SphereCastNonAlloc so fast shots never tunnel
    /// through enemies or walls and never allocate per-frame garbage.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BasicProjectile : MonoBehaviour
    {
        private readonly RaycastHit[] _hitBuffer = new RaycastHit[8];

        private Transform _ownerRoot;
        private Vector3 _direction;
        private float _speed;
        private float _damage;
        private float _radius;
        private float _remainingLifetime;
        private LayerMask _hitMask;
        private string _targetTagFilter;
        private bool _despawnOffscreen;
        private Camera _cachedCamera;
        private Action<BasicProjectile> _releaseCallback;
        private bool _active;

        public void Launch(
            Transform ownerRoot,
            Vector3 position,
            Vector3 direction,
            float speed,
            float damage,
            float radius,
            float lifetime,
            LayerMask hitMask,
            Action<BasicProjectile> releaseCallback,
            string targetTagFilter = null,
            bool despawnOffscreen = false)
        {
            _ownerRoot = ownerRoot;
            _direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            _speed = speed;
            _damage = damage;
            _radius = radius;
            _remainingLifetime = lifetime;
            _hitMask = hitMask;
            _targetTagFilter = targetTagFilter;
            _despawnOffscreen = despawnOffscreen;
            if (_despawnOffscreen && _cachedCamera == null)
            {
                _cachedCamera = Camera.main;
            }
            _releaseCallback = releaseCallback;
            _active = true;

            transform.SetPositionAndRotation(position, Quaternion.LookRotation(_direction, Vector3.up));
            gameObject.SetActive(true);
        }

        private void Update()
        {
            if (!_active)
            {
                return;
            }

            float dt = Time.deltaTime;
            _remainingLifetime -= dt;
            if (_remainingLifetime <= 0f)
            {
                ReturnToPool();
                return;
            }

            float stepDistance = _speed * dt;
            Vector3 currentPos = transform.position;

            if (_despawnOffscreen)
            {
                if (_cachedCamera == null)
                {
                    _cachedCamera = Camera.main;
                }

                if (_cachedCamera != null)
                {
                    Vector3 vp = _cachedCamera.WorldToViewportPoint(currentPos);
                    if (vp.z < 0f || vp.x < -0.02f || vp.x > 1.02f || vp.y < -0.02f || vp.y > 1.02f)
                    {
                        ReturnToPool();
                        return;
                    }
                }
            }

            int hitCount = Physics.SphereCastNonAlloc(
                currentPos,
                _radius,
                _direction,
                _hitBuffer,
                stepDistance,
                _hitMask,
                QueryTriggerInteraction.Ignore);

            if (hitCount > 0)
            {
                int closestIndex = -1;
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

                    // Ignore friendly damageable units (prevent enemy friendly fire) while still hitting walls.
                    if (!string.IsNullOrEmpty(_targetTagFilter))
                    {
                        IDamageable hitDmg = _hitBuffer[i].collider != null
                            ? _hitBuffer[i].collider.GetComponentInParent<IDamageable>()
                            : null;
                        if (hitDmg != null)
                        {
                            Component dmgComp = hitDmg as Component;
                            if (dmgComp != null && !dmgComp.CompareTag(_targetTagFilter))
                            {
                                continue;
                            }
                        }
                    }

                    if (_hitBuffer[i].distance < closestDist)
                    {
                        closestDist = _hitBuffer[i].distance;
                        closestIndex = i;
                    }
                }

                if (closestIndex >= 0)
                {
                    Collider hitCollider = _hitBuffer[closestIndex].collider;
                    IDamageable damageable = hitCollider != null
                        ? hitCollider.GetComponentInParent<IDamageable>()
                        : null;

                    if (damageable != null && !damageable.IsDead)
                    {
                        damageable.TakeDamage(_damage);
                    }

                    ReturnToPool();
                    return;
                }
            }

            transform.position = currentPos + _direction * stepDistance;
        }

        private void ReturnToPool()
        {
            if (!_active)
            {
                return;
            }

            _active = false;
            if (_releaseCallback != null)
            {
                _releaseCallback.Invoke(this);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }
    }
}
