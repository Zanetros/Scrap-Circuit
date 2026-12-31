using ScrapCircuit.Combat;
using ScrapCircuit.Core;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Pool;

namespace ScrapCircuit.Enemies
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class JetpackMissileEnemyController : MonoBehaviour, IEnemyTargetReceiver
    {
        [Header("Navigation")]
        [SerializeField, Min(0.5f)] private float moveSpeed = 3.6f;
        [SerializeField, Min(1f)] private float acceleration = 10f;
        [SerializeField, Min(30f)] private float angularSpeed = 300f;
        [SerializeField, Min(0.05f)] private float repathInterval = 0.2f;

        [Header("Hover Visual")]
        [SerializeField] private Transform visualRoot;
        [SerializeField, Min(0f)] private float hoverBaseHeight = 0.55f;
        [SerializeField, Min(0f)] private float hoverAmplitude = 0.14f;
        [SerializeField, Min(0f)] private float hoverFrequency = 2.6f;
        [SerializeField] private Transform leftThrusterPoint;
        [SerializeField] private Transform rightThrusterPoint;
        [SerializeField] private Material thrusterFlameMaterial;

        [Header("Homing Missile Attack")]
        [SerializeField, Min(2f)] private float maxFireRange = 17.5f;
        [SerializeField, Range(0f, 0.25f)] private float viewportMargin = 0.03f;
        [SerializeField, Min(1f)] private float aimTurnSpeed = 7f;
        [SerializeField, Min(0.5f)] private float fireCooldown = 3.4f;
        [SerializeField, Min(1f)] private float missileDamage = 45f;
        [SerializeField, Min(1f)] private float missileSpeed = 7.5f;
        [SerializeField, Min(10f)] private float missileTurnSpeedDegrees = 155f;
        [SerializeField, Min(0.5f)] private float missileLifetime = 3.6f;
        [SerializeField, Min(0.1f)] private float missileExplosionRadius = 0.8f;
        [SerializeField, Min(0.05f)] private float missileHitRadius = 0.28f;
        [SerializeField] private LayerMask missileHitMask = ~0;

        [Header("Hit Stun")]
        [SerializeField, Min(0f)] private float hitStunDuration = EnemyHitStunTracker.DefaultDuration;

        [Header("References")]
        [SerializeField] private Transform target;
        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private HomingMissileProjectile missilePrefab;

        private readonly EnemyHitStunTracker _hitStun = new EnemyHitStunTracker();
        private NavMeshAgent _agent;
        private Camera _cachedCamera;
        private IDamageable _targetDamageable;
        private ObjectPool<HomingMissileProjectile> _missilePool;
        private Transform _poolContainer;
        private ParticleSystem _leftFlame;
        private ParticleSystem _rightFlame;
        private float _repathTimer;
        private float _fireTimer;
        private int _avoidancePriority = 70;
        private float _hoverPhaseOffset;

        public bool IsHitStunned => _hitStun.IsStunned;
        public float HitStunTimeRemaining => _hitStun.RemainingTime;
        public float HitStunDuration => hitStunDuration;

        public void SetHitStunDuration(float duration) => hitStunDuration = Mathf.Max(0f, duration);

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _cachedCamera = Camera.main;
            _hoverPhaseOffset = Random.Range(0f, Mathf.PI * 2f);
            ApplyAgentSettings();

            if (target == null)
            {
                target = PlayerLocator.Transform;
            }

            CacheTargetDamageable();
            InitializePool();
            EnsureThrusterParticles();
        }

        private void OnEnable()
        {
            if (_agent == null)
            {
                _agent = GetComponent<NavMeshAgent>();
            }

            if (_cachedCamera == null)
            {
                _cachedCamera = Camera.main;
            }

            _avoidancePriority = EnemyCrowdCoordinator.Register(transform, EnemyCrowdRole.Artillery, 2.3f);
            Transform stunVisual = visualRoot != null ? visualRoot : transform.Find("VisualRoot");
            _hitStun.Bind(GetComponent<HealthComponent>(), () => hitStunDuration, OnHitStunTriggered, stunVisual);
            ApplyAgentSettings();
            _repathTimer = 0f;
            _fireTimer = fireCooldown * 0.55f;
            SetThrustersPlaying(true);
        }

        private void OnDisable()
        {
            _hitStun.Unbind();
            EnemyCrowdCoordinator.Unregister(transform);
            SetThrustersPlaying(false);
        }

        private void OnDestroy()
        {
            _missilePool?.Dispose();
            if (_poolContainer != null)
            {
                Destroy(_poolContainer.gameObject);
            }
        }

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
            CacheTargetDamageable();
        }

        public static bool IsVisibleInViewport(Vector3 viewportPoint, float margin = 0.03f)
        {
            float clampedMargin = Mathf.Clamp(margin, 0f, 0.45f);
            return viewportPoint.z > 0f &&
                   viewportPoint.x >= clampedMargin &&
                   viewportPoint.x <= 1f - clampedMargin &&
                   viewportPoint.y >= clampedMargin &&
                   viewportPoint.y <= 1f - clampedMargin;
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;

            if (_hitStun.IsStunned)
            {
                StopAgent();
                if (!_hitStun.Tick(dt)) _repathTimer = 0f;
                return;
            }

            UpdateHoverVisual();

            if (target == null || _agent == null || !_agent.isOnNavMesh) return;

            if (_targetDamageable == null) CacheTargetDamageable();
            if (_targetDamageable != null && _targetDamageable.IsDead)
            {
                StopAgent();
                return;
            }

            if (_fireTimer > 0f) _fireTimer = Mathf.Max(0f, _fireTimer - dt);

            Vector3 toTarget = target.position - transform.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            bool inCameraView = IsSelfVisibleToCamera();
            bool canEngage = distance <= maxFireRange && inCameraView;

            if (!canEngage)
            {
                _agent.updateRotation = true;
                _agent.isStopped = false;
                EnemyCrowdCoordinator.ApplySoftSeparationMove(_agent, transform, 2.2f, 2.0f, dt);
                _repathTimer -= dt;
                if (_repathTimer <= 0f)
                {
                    Vector3 dest = EnemyCrowdCoordinator.ComputeFlankDestination(
                        transform,
                        target.position,
                        EnemyCrowdRole.Artillery,
                        10.5f,
                        2.3f,
                        1.6f,
                        _agent.areaMask);
                    _agent.SetDestination(dest);
                    _repathTimer = repathInterval;
                }

                return;
            }

            _agent.updateRotation = false;
            if (EnemyCrowdCoordinator.NeedsLateralReposition(
                transform,
                target.position,
                2.3f,
                out Vector3 strafeDest,
                2.6f,
                _agent.areaMask))
            {
                _agent.isStopped = false;
                _repathTimer -= dt;
                if (_repathTimer <= 0f)
                {
                    _agent.SetDestination(strafeDest);
                    _repathTimer = repathInterval;
                }
                EnemyCrowdCoordinator.ApplySoftSeparationMove(_agent, transform, 2.2f, 2.0f, dt);
            }
            else
            {
                StopAgent();
            }
            EnemyTargetingUtility.FaceDirection(transform, toTarget, aimTurnSpeed, dt);

            if (_fireTimer <= 0f)
            {
                FireHomingMissile(toTarget.sqrMagnitude > 0.001f ? toTarget.normalized : transform.forward);
                _fireTimer = fireCooldown;
            }
        }

        private bool IsSelfVisibleToCamera()
        {
            if (_cachedCamera == null)
            {
                return false;
            }

            Vector3 probePos = visualRoot != null ? visualRoot.position : transform.position + Vector3.up * 0.8f;
            return IsVisibleInViewport(_cachedCamera.WorldToViewportPoint(probePos), viewportMargin);
        }

        private void FireHomingMissile(Vector3 launchDirection)
        {
            if (_missilePool == null)
            {
                return;
            }

            Vector3 spawnPos = muzzlePoint != null
                ? muzzlePoint.position
                : transform.position + Vector3.up * (hoverBaseHeight + 0.9f) + transform.forward * 0.6f;

            HomingMissileProjectile missile = _missilePool.Get();
            missile.Launch(
                spawnPos,
                launchDirection,
                target,
                missileSpeed,
                missileTurnSpeedDegrees,
                missileDamage,
                missileExplosionRadius,
                missileLifetime,
                missileHitRadius,
                missileHitMask,
                transform,
                ReleaseMissile);
        }

        private void ReleaseMissile(HomingMissileProjectile missile)
        {
            if (missile != null && _missilePool != null)
            {
                _missilePool.Release(missile);
            }
        }

        private void InitializePool()
        {
            if (missilePrefab == null)
            {
                return;
            }

            GameObject container = new GameObject($"{name}_MissilePool");
            _poolContainer = container.transform;

            _missilePool = new ObjectPool<HomingMissileProjectile>(
                createFunc: () =>
                {
                    HomingMissileProjectile instance = Instantiate(missilePrefab, _poolContainer);
                    instance.gameObject.SetActive(false);
                    return instance;
                },
                actionOnGet: null,
                actionOnRelease: m =>
                {
                    if (m != null)
                    {
                        m.gameObject.SetActive(false);
                    }
                },
                actionOnDestroy: m =>
                {
                    if (m != null)
                    {
                        Destroy(m.gameObject);
                    }
                },
                collectionCheck: false,
                defaultCapacity: 4,
                maxSize: 12);
        }

        private void UpdateHoverVisual()
        {
            if (visualRoot == null)
            {
                return;
            }

            float bob = Mathf.Sin(Time.time * hoverFrequency + _hoverPhaseOffset) * hoverAmplitude;
            Vector3 localPos = visualRoot.localPosition;
            localPos.y = hoverBaseHeight + bob;
            visualRoot.localPosition = localPos;
        }

        private void EnsureThrusterParticles()
        {
            if (_leftFlame == null && leftThrusterPoint != null)
            {
                _leftFlame = CreateThrusterFlame(leftThrusterPoint, "LeftThrusterFlame");
            }

            if (_rightFlame == null && rightThrusterPoint != null)
            {
                _rightFlame = CreateThrusterFlame(rightThrusterPoint, "RightThrusterFlame");
            }
        }

        private ParticleSystem CreateThrusterFlame(Transform anchor, string emitterName)
        {
            GameObject emitterObj = new GameObject(emitterName);
            emitterObj.transform.SetParent(anchor, false);
            emitterObj.transform.localPosition = Vector3.zero;
            emitterObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            ParticleSystem ps = emitterObj.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.28f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 3.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.28f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.72f, 0.18f, 0.95f),
                new Color(1f, 0.32f, 0.08f, 0.9f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 32;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 26f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 10f;
            shape.radius = 0.05f;

            ParticleSystem.SizeOverLifetimeModule sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.1f));

            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (thrusterFlameMaterial != null)
            {
                renderer.sharedMaterial = thrusterFlameMaterial;
            }

            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        private void SetThrustersPlaying(bool play)
        {
            if (_leftFlame != null)
            {
                if (play) _leftFlame.Play();
                else _leftFlame.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            if (_rightFlame != null)
            {
                if (play) _rightFlame.Play();
                else _rightFlame.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private void CacheTargetDamageable()
        {
            _targetDamageable = target != null ? target.GetComponent<IDamageable>() : null;
        }

        private void ApplyAgentSettings()
        {
            if (_agent == null)
            {
                return;
            }

            _agent.speed = moveSpeed;
            _agent.acceleration = acceleration;
            _agent.angularSpeed = angularSpeed;
            _agent.stoppingDistance = 0.5f;
            _agent.avoidancePriority = _avoidancePriority;
            _agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
        }

        private void OnHitStunTriggered()
        {
            StopAgent();
        }

        private void StopAgent()
        {
            EnemyHitStunTracker.FreezeAgent(_agent);
        }
    }
}
