using ScrapCircuit.Combat;
using UnityEngine;

namespace ScrapCircuit.Circuit
{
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
        [SerializeField, Min(0f)] private float shotBufferDuration = 0.25f;

        private BasicProjectilePool _pool;
        private float _cooldownTimer;
        private float _pendingShotTimer;

        public override void Initialize(ModuleDefinition definition, Transform ownerRoot, LayerMask hitMask)
        {
            base.Initialize(definition, ownerRoot, hitMask);
            _pendingShotTimer = 0f;
            InitializePool();
        }

        public override void TickWeapon(bool isTriggerHeld, Vector3 aimDirection, Vector3 aimWorldPoint, float deltaTime)
        {
            float safeDt = Mathf.Max(0f, deltaTime);
            if (_cooldownTimer > 0f)
            {
                _cooldownTimer = Mathf.Max(0f, _cooldownTimer - safeDt);
            }

            if (_pendingShotTimer > 0f)
            {
                _pendingShotTimer = Mathf.Max(0f, _pendingShotTimer - safeDt);
            }

            if (isTriggerHeld && _cooldownTimer <= 0f)
            {
                _pendingShotTimer = Mathf.Max(_pendingShotTimer, shotBufferDuration);
            }

            bool wantsToFire = isTriggerHeld || _pendingShotTimer > 0f;
            if (!wantsToFire || !IsAimPoseReady || _cooldownTimer > 0f || _pool == null)
            {
                return;
            }

            _pendingShotTimer = 0f;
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
                _pool.Release,
                despawnOffscreen: true);

            if (audioSource != null && rivetShotClip != null)
            {
                audioSource.pitch = Random.Range(0.94f, 1.06f);
                audioSource.PlayOneShot(rivetShotClip, shotVolume);
            }
        }

        public override void OnDetached()
        {
            _pendingShotTimer = 0f;
            CleanupPool();
        }

        private void OnDisable()
        {
            _pendingShotTimer = 0f;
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

            _pool = new BasicProjectilePool(projectilePrefab, "RivetModuleProjectilePool", initialPoolSize, maxPoolSize);
            _pool.Prewarm(initialPoolSize);
        }

        private void CleanupPool()
        {
            if (_pool != null)
            {
                _pool.Dispose();
                _pool = null;
            }
        }
    }
}
