using ScrapCircuit.Core;
using UnityEngine;
using UnityEngine.AI;

namespace ScrapCircuit.Enemies
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class TorchEnemyController : MonoBehaviour, IEnemyTargetReceiver
    {
        private enum State { Chasing, Windup, Firing, Cooldown, HitStun }

        [Header("Configuration Source")]
        [Tooltip("Optional preset asset. Enable 'Override In Inspector' below to tune values directly on this GameObject.")]
        [SerializeField] private TorchEnemyConfig config;
        [SerializeField] private bool overrideInInspector = true;

        [Header("Navigation")]
        [SerializeField, Min(0.5f)] private float moveSpeed = 4.6f;
        [SerializeField, Min(1f)] private float acceleration = 14f;
        [SerializeField, Min(30f)] private float angularSpeed = 360f;
        [SerializeField, Min(0.5f)] private float stoppingDistance = 2.4f;
        [SerializeField, Min(0.05f)] private float repathInterval = 0.15f;

        [Header("Torch Attack (Short Range)")]
        [SerializeField, Min(0.5f)] private float attackRange = 3.0f;
        [SerializeField, Min(0.5f)] private float attackExitRange = 3.8f;
        [SerializeField, Range(5f, 90f)] private float aimAngleTolerance = 35f;
        [SerializeField, Min(1f)] private float aimTurnSpeed = 10f;
        [SerializeField, Min(0f)] private float windupDuration = 0.35f;
        [SerializeField, Min(0.1f)] private float burstDuration = 1.45f;
        [SerializeField, Min(0.1f)] private float cooldownDuration = 0.45f;
        [Tooltip("Fraction of Move Speed kept while actively spraying flames so the enemy pressures moving players.")]
        [SerializeField, Range(0f, 1f)] private float firingMoveSpeedMultiplier = 0.8f;

        [Header("Torch Damage")]
        [SerializeField, Min(0f)] private float damagePerSecond = 20f;
        [SerializeField, Min(0.05f)] private float damageTickInterval = 0.2f;
        [SerializeField, Range(5f, 45f)] private float flameConeHalfAngle = 15f;
        [SerializeField, Min(0.1f)] private float particleHitRadius = 0.55f;
        [SerializeField] private LayerMask lineOfSightMask = ~0;
        [SerializeField, Min(0.1f)] private float lineOfSightHeight = 0.95f;

        [Header("Torch Flame Visual")]
        [Tooltip("Automatically scales particle start speed so the flame length matches Attack Range.")]
        [SerializeField] private bool autoMatchFlameToRange = true;

        [Header("Hit Stun")]
        [SerializeField, Min(0f)] private float hitStunDuration = EnemyHitStunTracker.DefaultDuration;

        [Header("References")]
        [SerializeField] private Transform target;
        [SerializeField] private ParticleSystem torchFlameParticles;
        [SerializeField] private AudioSource torchLoopAudio;

        private readonly ParticleSystem.Particle[] _particleBuffer = new ParticleSystem.Particle[128];
        private readonly EnemyHitStunTracker _hitStun = new EnemyHitStunTracker();

        private NavMeshAgent _agent;
        private IDamageable _targetDamageable;
        private State _state = State.Chasing;
        private float _repathTimer;
        private float _stateTimer;
        private float _damageTickTimer;
        private int _avoidancePriority = 40;

        public bool IsFiring => _state == State.Firing;
        public bool IsHitStunned => _hitStun.IsStunned;
        public float HitStunTimeRemaining => _hitStun.RemainingTime;
        public float HitStunDuration => UseConfig ? config.hitStunDuration : hitStunDuration;

        public void SetHitStunDuration(float duration) => hitStunDuration = Mathf.Max(0f, duration);

        private float MoveSpeed => UseConfig ? config.moveSpeed : moveSpeed;
        private float Acceleration => UseConfig ? config.acceleration : acceleration;
        private float AngularSpeed => UseConfig ? config.angularSpeed : angularSpeed;
        private float StoppingDistance => UseConfig ? config.stoppingDistance : stoppingDistance;
        private float RepathInterval => UseConfig ? config.repathInterval : repathInterval;
        private float AttackRange => UseConfig ? config.attackRange : attackRange;
        private float AttackExitRange => Mathf.Max(AttackRange + 0.1f, UseConfig ? config.attackExitRange : attackExitRange);
        private float AimAngleTolerance => UseConfig ? config.aimAngleTolerance : aimAngleTolerance;
        private float AimTurnSpeed => UseConfig ? config.aimTurnSpeed : aimTurnSpeed;
        private float WindupDuration => UseConfig ? config.windupDuration : windupDuration;
        private float BurstDuration => UseConfig ? config.burstDuration : burstDuration;
        private float CooldownDuration => UseConfig ? config.cooldownDuration : cooldownDuration;
        private float DamagePerSecond => UseConfig ? config.damagePerSecond : damagePerSecond;
        private float DamageTickInterval => Mathf.Max(0.05f, UseConfig ? config.damageTickInterval : damageTickInterval);
        private float FlameConeHalfAngle => UseConfig ? config.flameConeHalfAngle : flameConeHalfAngle;

        private bool UseConfig => !overrideInInspector && config != null;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            ApplyRuntimeSettings();

            if (target == null)
            {
                target = PlayerLocator.Transform;
            }

            CacheTargetDamageable();
            SetFlameActive(false);
        }

        private void OnEnable()
        {
            if (_agent == null) _agent = GetComponent<NavMeshAgent>();

            _avoidancePriority = EnemyCrowdCoordinator.Register(transform, EnemyCrowdRole.CloseRange, 1.95f);
            _hitStun.Bind(GetComponent<HealthComponent>(), () => HitStunDuration, OnHitStunTriggered, transform.Find("VisualRoot"));
            ApplyRuntimeSettings();
            _state = State.Chasing;
            _repathTimer = 0f;
            SetFlameActive(false);
        }

        private void OnDisable()
        {
            _hitStun.Unbind();
            EnemyCrowdCoordinator.Unregister(transform);
            SetFlameActive(false);
        }

        private void OnValidate()
        {
            if (attackExitRange < attackRange + 0.1f) attackExitRange = attackRange + 0.1f;
            if (_agent == null) _agent = GetComponent<NavMeshAgent>();
            ApplyRuntimeSettings();
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        public void Tick(float dt)
        {
            ApplyRuntimeSettings();
            if (dt <= 0f) return;

            if (_hitStun.IsStunned)
            {
                SetFlameActive(false);
                EnemyHitStunTracker.FreezeAgent(_agent);
                if (!_hitStun.Tick(dt))
                {
                    _repathTimer = 0f;
                    if (_agent != null && _agent.isOnNavMesh) EnterChasing();
                    else _state = State.Chasing;
                }
                return;
            }

            if (target == null || _agent == null || !_agent.isOnNavMesh)
            {
                SetFlameActive(false);
                return;
            }

            if (_targetDamageable == null) CacheTargetDamageable();
            if (_targetDamageable != null && _targetDamageable.IsDead)
            {
                _agent.isStopped = true;
                SetFlameActive(false);
                return;
            }

            EnemyCrowdCoordinator.ApplySoftSeparationMove(_agent, transform, 1.9f, 2.3f, dt);
            Vector3 toTarget = target.position - transform.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;

            switch (_state)
            {
                case State.Chasing: UpdateChasing(dt, toTarget, distance); break;
                case State.Windup: UpdateWindup(dt, toTarget, distance); break;
                case State.Firing: UpdateFiring(dt, toTarget, distance); break;
                case State.Cooldown: UpdateCooldown(dt, toTarget, distance); break;
            }
        }

        private void OnHitStunTriggered()
        {
            _state = State.HitStun;
            SetFlameActive(false);
            EnemyHitStunTracker.FreezeAgent(_agent);
        }

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
            CacheTargetDamageable();
        }

        private void UpdateChasing(float dt, Vector3 toTarget, float distance)
        {
            bool hasLos = HasLineOfSightToTarget();
            _agent.stoppingDistance = hasLos ? StoppingDistance : 0.25f;
            _agent.isStopped = false;
            UpdateDestination(dt);

            if (hasLos && distance <= AttackRange)
            {
                _agent.updateRotation = false;
                FaceDirection(toTarget, dt);

                float angle = toTarget.sqrMagnitude > 0.001f
                    ? Vector3.Angle(transform.forward, toTarget.normalized)
                    : 0f;

                if (angle <= AimAngleTolerance)
                {
                    EnterWindup();
                }
            }
            else
            {
                _agent.updateRotation = true;
            }
        }

        private void UpdateWindup(float dt, Vector3 toTarget, float distance)
        {
            _agent.isStopped = false;
            _agent.updateRotation = false;
            _agent.speed = MoveSpeed * firingMoveSpeedMultiplier;
            _agent.stoppingDistance = Mathf.Min(StoppingDistance, 1.5f);
            UpdateDestination(dt);
            FaceDirection(toTarget, dt);

            if (distance > AttackExitRange || !HasLineOfSightToTarget())
            {
                EnterChasing();
                return;
            }

            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                EnterFiring();
            }
        }

        private void UpdateFiring(float dt, Vector3 toTarget, float distance)
        {
            bool hasLos = HasLineOfSightToTarget();
            if (!hasLos || distance > AttackExitRange)
            {
                EnterChasing();
                return;
            }

            _agent.isStopped = false;
            _agent.updateRotation = false;
            _agent.speed = MoveSpeed * firingMoveSpeedMultiplier;
            _agent.stoppingDistance = 1.4f;
            UpdateDestination(dt);
            FaceDirection(toTarget, dt);

            _damageTickTimer -= dt;
            if (_damageTickTimer <= 0f)
            {
                _damageTickTimer = DamageTickInterval;
                TryApplyTorchDamage(toTarget, distance);
            }

            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                EnterCooldown();
            }
        }

        private void UpdateCooldown(float dt, Vector3 toTarget, float distance)
        {
            _agent.isStopped = false;
            _agent.updateRotation = true;
            UpdateDestination(dt);

            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                EnterChasing();
            }
        }

        private void EnterChasing()
        {
            _state = State.Chasing;
            _agent.isStopped = false;
            SetFlameActive(false);
        }

        private void EnterWindup()
        {
            _state = State.Windup;
            _stateTimer = WindupDuration;
            _agent.isStopped = false;
            SetFlameActive(false);
        }

        private void EnterFiring()
        {
            _state = State.Firing;
            _stateTimer = BurstDuration;
            _damageTickTimer = 0f;
            _agent.isStopped = false;
            SetFlameActive(true);
        }

        private void TryApplyTorchDamage(Vector3 toTarget, float distance)
        {
            if (DamagePerSecond <= 0f || target == null || torchFlameParticles == null || !HasLineOfSightToTarget()) return;

            if (_targetDamageable == null)
            {
                CacheTargetDamageable();
                if (_targetDamageable == null) return;
            }

            if (_targetDamageable.IsDead) return;

            if (TorchFlameSensor.HasOverlappingFlameParticle(
                    torchFlameParticles, _particleBuffer, target.position, particleHitRadius))
            {
                _targetDamageable.TakeDamage(DamagePerSecond * DamageTickInterval);
            }
        }

        private bool HasLineOfSightToTarget()
        {
            return TorchFlameSensor.HasLineOfSight(transform, target, lineOfSightHeight, lineOfSightMask);
        }

        private void CacheTargetDamageable()
        {
            _targetDamageable = target != null ? target.GetComponent<IDamageable>() : null;
        }

        private void EnterCooldown()
        {
            _state = State.Cooldown;
            _stateTimer = CooldownDuration;
            _agent.isStopped = false;
            SetFlameActive(false);
        }

        private void UpdateDestination(float dt)
        {
            _repathTimer -= dt;
            if (_repathTimer > 0f && _agent.hasPath && !_agent.isPathStale)
            {
                return;
            }

            _repathTimer = RepathInterval;
            Vector3 desiredPoint = (_state == State.Firing || _state == State.Windup)
                && EnemyCrowdCoordinator.NeedsLateralReposition(transform, target.position, 2.1f, out Vector3 strafePoint, 2.4f, _agent.areaMask)
                ? strafePoint
                : EnemyCrowdCoordinator.ComputeFlankDestination(
                    transform, target.position, EnemyCrowdRole.CloseRange, Mathf.Max(1.6f, StoppingDistance), 2.0f, 1.6f, _agent.areaMask);
            _agent.SetDestination(desiredPoint);
        }

        private void FaceDirection(Vector3 planarDir, float dt)
        {
            EnemyTargetingUtility.FaceDirection(transform, planarDir, AimTurnSpeed, dt);
        }

        private void SetFlameActive(bool active)
        {
            TorchFlameSensor.SetFlameActive(torchFlameParticles, torchLoopAudio, active);
        }

        private void ApplyRuntimeSettings()
        {
            if (_agent != null)
            {
                if (_state != State.Firing && _state != State.Windup)
                {
                    _agent.speed = MoveSpeed;
                }
                _agent.acceleration = Acceleration;
                _agent.angularSpeed = AngularSpeed;
                if (_state != State.Chasing && _state != State.Firing && _state != State.Windup)
                {
                    _agent.stoppingDistance = StoppingDistance;
                }
                _agent.autoBraking = true;
                _agent.autoRepath = true;
                _agent.avoidancePriority = _avoidancePriority;
                _agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
            }

            if (torchFlameParticles != null)
            {
                ParticleSystem.MainModule main = torchFlameParticles.main;
                if (main.simulationSpace != ParticleSystemSimulationSpace.Local)
                {
                    main.simulationSpace = ParticleSystemSimulationSpace.Local;
                }
            }

            if (autoMatchFlameToRange)
            {
                TorchFlameSensor.SyncFlameSpeedToRange(torchFlameParticles, AttackRange);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 origin = transform.position + Vector3.up * 0.05f;

            Gizmos.color = new Color(1f, 0.45f, 0.1f, 0.85f);
            Gizmos.DrawWireSphere(origin, AttackRange);

            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.65f);
            Gizmos.DrawWireSphere(origin, StoppingDistance);
        }
    }
}
