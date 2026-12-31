using System;
using UnityEngine;
using UnityEngine.Pool;

namespace ScrapCircuit.Combat
{
    public sealed class BasicProjectilePool : IDisposable
    {
        private readonly BasicProjectile _prefab;
        private readonly Transform _container;
        private readonly ObjectPool<BasicProjectile> _pool;
        private bool _disposed;

        public BasicProjectilePool(BasicProjectile prefab, string containerName, int defaultCapacity = 8, int maxSize = 24)
        {
            _prefab = prefab;
            _container = new GameObject(containerName).transform;
            int capacity = Mathf.Max(1, defaultCapacity);
            _pool = new ObjectPool<BasicProjectile>(
                createFunc: CreateProjectile,
                actionOnGet: null,
                actionOnRelease: OnReleaseProjectile,
                actionOnDestroy: OnDestroyProjectile,
                collectionCheck: false,
                defaultCapacity: capacity,
                maxSize: Mathf.Max(capacity, maxSize));
        }

        public BasicProjectile Get() => _pool.Get();

        public void Prewarm(int count)
        {
            if (_disposed || count <= 0)
            {
                return;
            }

            BasicProjectile[] buffer = new BasicProjectile[count];
            for (int i = 0; i < count; i++)
            {
                buffer[i] = _pool.Get();
            }

            for (int i = 0; i < count; i++)
            {
                _pool.Release(buffer[i]);
            }
        }

        public void Release(BasicProjectile projectile)
        {
            if (projectile == null)
            {
                return;
            }

            if (!_disposed)
            {
                _pool.Release(projectile);
            }
            else
            {
                projectile.gameObject.SetActive(false);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _pool.Dispose();
            if (_container != null)
            {
                DestroyObject(_container.gameObject);
            }
        }

        private BasicProjectile CreateProjectile()
        {
            BasicProjectile projectile = UnityEngine.Object.Instantiate(_prefab, _container);
            projectile.gameObject.SetActive(false);
            return projectile;
        }

        private static void OnReleaseProjectile(BasicProjectile projectile)
        {
            if (projectile != null)
            {
                projectile.gameObject.SetActive(false);
            }
        }

        private static void OnDestroyProjectile(BasicProjectile projectile)
        {
            if (projectile != null)
            {
                DestroyObject(projectile.gameObject);
            }
        }

        private static void DestroyObject(UnityEngine.Object obj)
        {
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(obj);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }
    }
}
