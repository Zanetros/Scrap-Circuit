using ScrapCircuit.Circuit;
using ScrapCircuit.Combat;
using ScrapCircuit.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Pool;

namespace ScrapCircuit.Character
{
    [DisallowMultipleComponent]
    public sealed class PlayerBasicAttack : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerAimController aimController;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private BasicProjectile projectilePrefab;

        [Header("Input (New Input System)")]
        [Tooltip("Optional override for Left Attack. Leave empty for Left Mouse / Gamepad LB fallback.")]
        [SerializeField] private InputActionReference leftAttackActionReference;
        [Tooltip("Optional override for Right Attack. Leave empty for Right Mouse / Gamepad RB fallback.")]
        [SerializeField] private InputActionReference rightAttackActionReference;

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
        private InputAction _runtimeFallbackLeftAttack;
        private InputAction _runtimeFallbackRightAttack;
        private float _fireCooldownTimer;
        private bool _isFiring;

        public bool HasEquippedWeaponModules => _socketSystem != null && _socketSystem.EquippedWeaponCount > 0;
        public bool IsFiring => _isFiring;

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
            if (leftAttackActionReference != null && leftAttackActionReference.action != null)
            {
                leftAttackActionReference.action.Enable();
            }
            else
            {
                EnsureFallbackLeftAttackAction();
                _runtimeFallbackLeftAttack.Enable();
            }

            if (rightAttackActionReference != null && rightAttackActionReference.action != null)
            {
                rightAttackActionReference.action.Enable();
            }
            else
            {
                EnsureFallbackRightAttackAction();
                _runtimeFallbackRightAttack.Enable();
            }
        }

        private void OnDisable()
        {
            if (leftAttackActionReference != null && leftAttackActionReference.action != null)
            {
                leftAttackActionReference.action.Disable();
            }

            if (_runtimeFallbackLeftAttack != null)
            {
                _runtimeFallbackLeftAttack.Disable();
            }

            if (rightAttackActionReference != null && rightAttackActionReference.action != null)
            {
                rightAttackActionReference.action.Disable();
            }

            if (_runtimeFallbackRightAttack != null)
            {
                _runtimeFallbackRightAttack.Disable();
            }

            _isFiring = false;
        }

        private void OnDestroy()
        {
            _runtimeFallbackLeftAttack?.Dispose();
            _runtimeFallbackRightAttack?.Dispose();
            _projectilePool?.Dispose();
            if (_poolContainer != null)
            {
                Destroy(_poolContainer.gameObject);
            }
        }

        private void Update()
        {
            if (Time.timeScale <= 0f || PlayerControlGate.IsFireSuppressed || HubSceneRules.IsMainHubScene(gameObject.scene.name))
            {
                _isFiring = false;
                return;
            }

            if (_fireCooldownTimer > 0f)
            {
                _fireCooldownTimer = Mathf.Max(0f, _fireCooldownTimer - Time.deltaTime);
            }

            bool leftActive = IsLeftAttackActive();
            bool rightActive = IsRightAttackActive();
            _isFiring = !HasEquippedWeaponModules && (leftActive || rightActive);

            if (ShouldFireShot(leftActive, rightActive, HasEquippedWeaponModules, _fireCooldownTimer))
            {
                FireShot();
            }
        }

        public static bool ShouldFireShot(
            bool leftInputActive,
            bool rightInputActive,
            bool hasEquippedWeaponModules,
            float cooldownTimer)
        {
            return (leftInputActive || rightInputActive)
                && !hasEquippedWeaponModules
                && cooldownTimer <= 0f;
        }

        public static float ComputeShotCooldown(float rate)
        {
            return 1f / Mathf.Max(0.1f, rate);
        }

        private void FireShot()
        {
            if (_projectilePool == null)
            {
                return;
            }

            _fireCooldownTimer = ComputeShotCooldown(fireRate);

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

        private bool IsLeftAttackActive()
        {
            InputAction action = leftAttackActionReference != null && leftAttackActionReference.action != null
                ? leftAttackActionReference.action
                : _runtimeFallbackLeftAttack;

            return action != null && (action.IsPressed() || action.WasPressedThisFrame());
        }

        private bool IsRightAttackActive()
        {
            InputAction action = rightAttackActionReference != null && rightAttackActionReference.action != null
                ? rightAttackActionReference.action
                : _runtimeFallbackRightAttack;

            return action != null && (action.IsPressed() || action.WasPressedThisFrame());
        }

        private void EnsureFallbackLeftAttackAction()
        {
            if (_runtimeFallbackLeftAttack != null)
            {
                return;
            }

            _runtimeFallbackLeftAttack = new InputAction("BasicAttackLeft", InputActionType.Button);
            _runtimeFallbackLeftAttack.AddBinding("<Mouse>/leftButton");
            _runtimeFallbackLeftAttack.AddBinding("<Gamepad>/leftShoulder");
        }

        private void EnsureFallbackRightAttackAction()
        {
            if (_runtimeFallbackRightAttack != null)
            {
                return;
            }

            _runtimeFallbackRightAttack = new InputAction("BasicAttackRight", InputActionType.Button);
            _runtimeFallbackRightAttack.AddBinding("<Mouse>/rightButton");
            _runtimeFallbackRightAttack.AddBinding("<Gamepad>/rightShoulder");
        }
    }
}
