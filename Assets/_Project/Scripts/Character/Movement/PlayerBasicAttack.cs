using ScrapCircuit.Circuit;
using ScrapCircuit.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Pool;

namespace ScrapCircuit.Character
{
    /// <summary>
    /// Medium-cadence pooled projectile shooter for the player's basic attack.
    /// Supports both tap-to-fire and hold-to-fire on Mouse and Gamepad with zero runtime GC.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerBasicAttack : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerAimController aimController;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private BasicProjectile projectilePrefab;

        [Header("Input (New Input System)")]
        [Tooltip("Assign Player/Attack from InputSystem_Actions, or leave empty for Left Click / Gamepad RB & West fallback.")]
        [SerializeField] private InputActionReference attackActionReference;

        [Header("Weapon Stats (Medium Cadence)")]
        [SerializeField, Min(0.5f)] private float fireRate = 3.0f;
        [SerializeField, Min(1f)] private float damage = 12f;
        [SerializeField, Min(1f)] private float projectileSpeed = 24f;
        [SerializeField, Min(0.1f)] private float projectileLifetime = 1.4f;
        [SerializeField, Min(0.02f)] private float projectileRadius = 0.18f;
        [SerializeField] private Vector3 muzzleLocalOffset = new Vector3(0f, 0.95f, 0.85f);
        [SerializeField] private LayerMask hitMask = ~0;

        [Header("Pooling")]
        [SerializeField, Min(4)] private int initialPoolSize = 16;
        [SerializeField, Min(8)] private int maxPoolSize = 64;

        [Header("Audio")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip basicShotClip;
        [SerializeField, Range(0f, 1f)] private float shotVolume = 0.55f;

        private ObjectPool<BasicProjectile> _projectilePool;
        private Transform _poolContainer;
        private ChassisSocketSystem _socketSystem;
        private InputAction _runtimeFallbackAttack;
        private bool _isFireHeld;
        private float _fireCooldownTimer;

        private bool HasEquippedWeaponModules => _socketSystem != null && _socketSystem.EquippedCount > 0;

        private void Awake()
        {
            _socketSystem = GetComponent<ChassisSocketSystem>();

            if (aimController == null)
            {
                aimController = GetComponent<PlayerAimController>();
            }

            if (visualRoot == null)
            {
                visualRoot = transform;
            }

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
            }

            InitializePool();
        }

        private void OnEnable()
        {
            if (attackActionReference != null && attackActionReference.action != null)
            {
                attackActionReference.action.started += OnFireStarted;
                attackActionReference.action.canceled += OnFireCanceled;
                attackActionReference.action.Enable();
            }
            else
            {
                EnsureFallbackAttackAction();
                _runtimeFallbackAttack.started += OnFireStarted;
                _runtimeFallbackAttack.canceled += OnFireCanceled;
                _runtimeFallbackAttack.Enable();
            }
        }

        private void OnDisable()
        {
            _isFireHeld = false;

            if (attackActionReference != null && attackActionReference.action != null)
            {
                attackActionReference.action.started -= OnFireStarted;
                attackActionReference.action.canceled -= OnFireCanceled;
                attackActionReference.action.Disable();
            }

            if (_runtimeFallbackAttack != null)
            {
                _runtimeFallbackAttack.started -= OnFireStarted;
                _runtimeFallbackAttack.canceled -= OnFireCanceled;
                _runtimeFallbackAttack.Disable();
            }
        }

        private void OnDestroy()
        {
            _runtimeFallbackAttack?.Dispose();
            _projectilePool?.Dispose();
            if (_poolContainer != null)
            {
                Destroy(_poolContainer.gameObject);
            }
        }

        private void Update()
        {
            if (Time.timeScale <= 0f)
            {
                return;
            }

            if (_fireCooldownTimer > 0f)
            {
                _fireCooldownTimer = Mathf.Max(0f, _fireCooldownTimer - Time.deltaTime);
            }

            if (_isFireHeld && !HasEquippedWeaponModules && _fireCooldownTimer <= 0f)
            {
                FireShot();
            }
        }

        private void OnFireStarted(InputAction.CallbackContext _)
        {
            if (Time.timeScale <= 0f)
            {
                return;
            }

            _isFireHeld = true;
            if (!HasEquippedWeaponModules && _fireCooldownTimer <= 0f)
            {
                FireShot();
            }
        }

        private void OnFireCanceled(InputAction.CallbackContext _)
        {
            _isFireHeld = false;
        }

        private void FireShot()
        {
            if (_projectilePool == null)
            {
                return;
            }

            _fireCooldownTimer = 1f / Mathf.Max(0.1f, fireRate);

            Vector3 aimDir = aimController != null && aimController.HasValidAim
                ? aimController.AimDirection
                : visualRoot.forward;
            aimDir.y = 0f;
            if (aimDir.sqrMagnitude < 0.001f)
            {
                aimDir = Vector3.forward;
            }
            else
            {
                aimDir.Normalize();
            }

            Vector3 spawnPos = transform.position
                + Vector3.up * muzzleLocalOffset.y
                + aimDir * muzzleLocalOffset.z;

            BasicProjectile projectile = _projectilePool.Get();
            projectile.Launch(
                transform,
                spawnPos,
                aimDir,
                projectileSpeed,
                damage,
                projectileRadius,
                projectileLifetime,
                hitMask,
                ReleaseProjectile,
                despawnOffscreen: true);

            if (audioSource != null && basicShotClip != null)
            {
                audioSource.pitch = Random.Range(0.96f, 1.05f);
                audioSource.PlayOneShot(basicShotClip, shotVolume);
            }
        }

        private void InitializePool()
        {
            if (projectilePrefab == null)
            {
                return;
            }

            _poolContainer = new GameObject("PlayerProjectilePool").transform;
            _projectilePool = new ObjectPool<BasicProjectile>(
                createFunc: CreatePooledProjectile,
                actionOnGet: null,
                actionOnRelease: OnReleaseProjectile,
                actionOnDestroy: OnDestroyProjectile,
                collectionCheck: false,
                defaultCapacity: initialPoolSize,
                maxSize: maxPoolSize);

            // Pre-warm pool so initial combat frames allocate zero objects.
            BasicProjectile[] prewarm = new BasicProjectile[initialPoolSize];
            for (int i = 0; i < initialPoolSize; i++)
            {
                prewarm[i] = _projectilePool.Get();
            }

            for (int i = 0; i < initialPoolSize; i++)
            {
                _projectilePool.Release(prewarm[i]);
            }
        }

        private BasicProjectile CreatePooledProjectile()
        {
            BasicProjectile instance = Instantiate(projectilePrefab, _poolContainer);
            instance.gameObject.SetActive(false);
            return instance;
        }

        private void ReleaseProjectile(BasicProjectile projectile)
        {
            if (_projectilePool != null)
            {
                _projectilePool.Release(projectile);
            }
            else if (projectile != null)
            {
                projectile.gameObject.SetActive(false);
            }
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
                Destroy(projectile.gameObject);
            }
        }

        private void EnsureFallbackAttackAction()
        {
            if (_runtimeFallbackAttack != null)
            {
                return;
            }

            _runtimeFallbackAttack = new InputAction("Attack", InputActionType.Button);
            _runtimeFallbackAttack.AddBinding("<Mouse>/leftButton");
            _runtimeFallbackAttack.AddBinding("<Gamepad>/rightShoulder");
            _runtimeFallbackAttack.AddBinding("<Gamepad>/buttonWest");
        }
    }
}
