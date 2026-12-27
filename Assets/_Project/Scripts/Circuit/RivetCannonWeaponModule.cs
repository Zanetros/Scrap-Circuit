using ScrapCircuit.Combat;
using UnityEngine;
using UnityEngine.Pool;

namespace ScrapCircuit.Circuit
{
    /// <summary>
    /// Medium-range industrial Rivet Cannon weapon module with pooled zero-GC projectiles.
    /// Can be stacked in multiple sockets or paired with TorchWeaponModule.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RivetCannonWeaponModule : WeaponModuleBase
    {
        [Header("References")]
        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private BasicProjectile projectilePrefab;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip rivetShotClip;
        [SerializeField, Range(0f, 1f)] private float shotVolume = 0.65f;

        [Header("Rivet Cannon Stats")]
        [SerializeField, Min(0.5f)] private float fireRate = 2.6f;
        [SerializeField, Min(1f)] private float damage = 30f;
        [SerializeField, Min(2f)] private float projectileSpeed = 28f;
        [SerializeField, Min(0.1f)] private float projectileLifetime = 1.2f;
        [SerializeField, Min(0.05f)] private float projectileRadius = 0.22f;
        [SerializeField, Min(4)] private int initialPoolSize = 12;
        [SerializeField, Min(8)] private int maxPoolSize = 48;

        private ObjectPool<BasicProjectile> _pool;
        private Transform _poolContainer;
        private float _cooldownTimer;

        public override void Initialize(ModuleDefinition definition, Transform ownerRoot, LayerMask hitMask)
        {
            base.Initialize(definition, ownerRoot, hitMask);
            InitializePool();
        }

        public override void TickWeapon(bool isTriggerHeld, Vector3 aimDirection, Vector3 aimWorldPoint, float deltaTime)
        {
            if (_cooldownTimer > 0f)
            {
                _cooldownTimer = Mathf.Max(0f, _cooldownTimer - deltaTime);
            }

            if (!isTriggerHeld || _cooldownTimer > 0f || _pool == null)
            {
                return;
            }

            _cooldownTimer = 1f / Mathf.Max(0.1f, fireRate);

            Vector3 spawnPos = muzzlePoint != null ? muzzlePoint.position : transform.position;
            Vector3 flatAimDir = aimDirection;
            flatAimDir.y = 0f;
            if (flatAimDir.sqrMagnitude < 0.001f)
            {
                flatAimDir = transform.forward;
                flatAimDir.y = 0f;
            }
            flatAimDir.Normalize();

            // Converge trajectory directly toward the mouse/aim world point.
            // If cursor is very close to the player body, project forward so twin guns don't cross inward.
            Vector3 ownerPos = OwnerRoot != null ? OwnerRoot.position : transform.position;
            Vector3 toAimFromOwner = new Vector3(aimWorldPoint.x - ownerPos.x, 0f, aimWorldPoint.z - ownerPos.z);
            Vector3 targetPoint = toAimFromOwner.sqrMagnitude >= 2.25f
                ? new Vector3(aimWorldPoint.x, spawnPos.y, aimWorldPoint.z)
                : new Vector3(ownerPos.x, spawnPos.y, ownerPos.z) + flatAimDir * 6f;

            Vector3 shotDir = targetPoint - spawnPos;
            shotDir.y = 0f;
            if (shotDir.sqrMagnitude < 0.001f)
            {
                shotDir = flatAimDir;
            }
            shotDir.Normalize();

            BasicProjectile proj = _pool.Get();
            proj.Launch(
                OwnerRoot,
                spawnPos,
                shotDir,
                projectileSpeed,
                damage,
                projectileRadius,
                projectileLifetime,
                HitMask,
                ReleaseProjectile,
                despawnOffscreen: true);

            if (audioSource != null && rivetShotClip != null)
            {
                audioSource.pitch = Random.Range(0.94f, 1.06f);
                audioSource.PlayOneShot(rivetShotClip, shotVolume);
            }
        }

        public override void OnDetached()
        {
            CleanupPool();
        }

        private void OnDestroy()
        {
            CleanupPool();
        }

        private void InitializePool()
        {
            if (_pool != null || projectilePrefab == null)
            {
                return;
            }

            _poolContainer = new GameObject("RivetModuleProjectilePool").transform;
            _pool = new ObjectPool<BasicProjectile>(
                createFunc: CreateProjectile,
                actionOnGet: null,
                actionOnRelease: OnRelease,
                actionOnDestroy: OnDestroyProjectile,
                collectionCheck: false,
                defaultCapacity: initialPoolSize,
                maxSize: maxPoolSize);

            BasicProjectile[] prewarm = new BasicProjectile[initialPoolSize];
            for (int i = 0; i < initialPoolSize; i++)
            {
                prewarm[i] = _pool.Get();
            }

            for (int i = 0; i < initialPoolSize; i++)
            {
                _pool.Release(prewarm[i]);
            }
        }

        private void CleanupPool()
        {
            if (_pool != null)
            {
                _pool.Dispose();
                _pool = null;
            }

            if (_poolContainer != null)
            {
                Destroy(_poolContainer.gameObject);
                _poolContainer = null;
            }
        }

        private BasicProjectile CreateProjectile()
        {
            BasicProjectile p = Instantiate(projectilePrefab, _poolContainer);
            p.gameObject.SetActive(false);
            return p;
        }

        private void ReleaseProjectile(BasicProjectile p)
        {
            if (_pool != null)
            {
                _pool.Release(p);
            }
            else if (p != null)
            {
                p.gameObject.SetActive(false);
            }
        }

        private static void OnRelease(BasicProjectile p)
        {
            if (p != null)
            {
                p.gameObject.SetActive(false);
            }
        }

        private static void OnDestroyProjectile(BasicProjectile p)
        {
            if (p != null)
            {
                Destroy(p.gameObject);
            }
        }
    }
}
