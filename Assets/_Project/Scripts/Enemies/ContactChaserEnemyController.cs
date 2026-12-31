using ScrapCircuit.Core;
using UnityEngine;
using UnityEngine.AI;

namespace ScrapCircuit.Enemies
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class ContactChaserEnemyController : MonoBehaviour, IEnemyTargetReceiver
    {
        public enum BehaviorState
        {
            Chasing,
            RecoveryPause,
            HitStun
        }

        [Header("Navigation")]
        [SerializeField, Min(0.5f)] private float moveSpeed = 7.6f;
        [SerializeField, Min(1f)] private float acceleration = 26f;
        [SerializeField, Min(30f)] private float angularSpeed = 540f;
        [SerializeField, Min(0.05f)] private float repathInterval = 0.1f;

        [Header("Contact Attack")]
        [SerializeField, Min(1f)] private float contactDamage = 15f;
        [SerializeField, Min(0.2f)] private float contactRadius = 0.95f;
        [SerializeField, Min(0.1f)] private float postContactPauseDuration = 1.25f;

        [Header("Hit Stun")]
        [SerializeField, Min(0f)] private float hitStunDuration = EnemyHitStunTracker.DefaultDuration;

        [Header("References")]
        [SerializeField] private Transform target;

        private readonly EnemyHitStunTracker _hitStun = new EnemyHitStunTracker();
        private NavMeshAgent _agent;
        private Collider _selfCollider;
        private IDamageable _targetDamageable;
        private BehaviorState _state = BehaviorState.Chasing;
        private float _repathTimer;
        private float _pauseTimer;
        private int _avoidancePriority = 80;

        public BehaviorState CurrentState => _state;
        public float PauseTimeRemaining => _state == BehaviorState.RecoveryPause ? Mathf.Max(0f, _pauseTimer) : 0f;
        public float ContactDamage => contactDamage;
        public float ContactRadius => contactRadius;
        public float PostContactPauseDuration => postContactPauseDuration;
        public float HitStunDuration => hitStunDuration;
        public bool IsHitStunned => _hitStun.IsStunned;
        public float HitStunTimeRemaining => _hitStun.RemainingTime;

        public void SetHitStunDuration(float duration)
        {
            hitStunDuration = Mathf.Max(0f, duration);
        }

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _selfCollider = GetComponent<Collider>();
            ApplyAgentSettings();

            if (target == null)
            {
                target = PlayerLocator.Transform;
            }

            CacheTargetReferences();
        }

        private void OnEnable()
        {
            if (_agent == null)
            {
                _agent = GetComponent<NavMeshAgent>();
            }

            if (_selfCollider == null)
            {
                _selfCollider = GetComponent<Collider>();
            }

            _avoidancePriority = EnemyCrowdCoordinator.Register(transform, EnemyCrowdRole.MeleeChaser, 1.35f);
            _hitStun.Bind(GetComponent<HealthComponent>(), () => hitStunDuration, OnHitStunTriggered, transform.Find("VisualRoot"));
            ApplyAgentSettings();
            CacheTargetReferences();
            _state = BehaviorState.Chasing;
            _repathTimer = 0f;
            _pauseTimer = 0f;
        }

        private void OnDisable()
        {
            _hitStun.Unbind();
            EnemyCrowdCoordinator.Unregister(transform);
        }

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
            CacheTargetReferences();
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        public void Tick(float deltaTime)
        {
            if (target == null || deltaTime <= 0f)
            {
                return;
            }

            if (_targetDamageable == null)
            {
                CacheTargetReferences();
            }

            if (_targetDamageable != null && _targetDamageable.IsDead)
            {
                StopAgent();
                return;
            }

            if (_hitStun.IsStunned)
            {
                StopAgent();
                if (!_hitStun.Tick(deltaTime))
                {
                    _state = _pauseTimer > 0f ? BehaviorState.RecoveryPause : BehaviorState.Chasing;
                    _repathTimer = 0f;
                }

                return;
            }

            if (_state == BehaviorState.RecoveryPause)
            {
                StopAgent();
                _pauseTimer -= deltaTime;
                if (_pauseTimer <= 0f)
                {
                    _state = BehaviorState.Chasing;
                    _pauseTimer = 0f;
                    _repathTimer = 0f;
                }

                return;
            }

            Vector3 toTarget = target.position - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude <= contactRadius * contactRadius)
            {
                _targetDamageable?.TakeDamage(contactDamage);
                _state = BehaviorState.RecoveryPause;
                _pauseTimer = postContactPauseDuration;
                StopAgent();
                return;
            }

            if (_agent != null && _agent.isOnNavMesh)
            {
                _agent.isStopped = false;
                EnemyCrowdCoordinator.ApplySoftSeparationMove(_agent, transform, 1.35f, 2.2f, deltaTime);
                _repathTimer -= deltaTime;
                if (_repathTimer <= 0f)
                {
                    Vector3 dest = toTarget.sqrMagnitude > 2.4f * 2.4f
                        ? EnemyCrowdCoordinator.ComputeFlankDestination(
                            transform,
                            target.position,
                            EnemyCrowdRole.MeleeChaser,
                            1.55f,
                            1.45f,
                            1.25f,
                            _agent.areaMask)
                        : target.position;
                    _agent.SetDestination(dest);
                    _repathTimer = repathInterval;
                }
            }
        }

        private void CacheTargetReferences()
        {
            _targetDamageable = target != null ? target.GetComponent<IDamageable>() : null;
            IgnoreTargetCollisions();
        }

        private void IgnoreTargetCollisions()
        {
            if (target == null)
            {
                return;
            }

            if (_selfCollider == null)
            {
                _selfCollider = GetComponent<Collider>();
            }

            if (_selfCollider == null)
            {
                return;
            }

            Collider[] targetColliders = target.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < targetColliders.Length; i++)
            {
                Collider targetCol = targetColliders[i];
                if (targetCol != null && targetCol != _selfCollider)
                {
                    Physics.IgnoreCollision(_selfCollider, targetCol, true);
                }
            }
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
            _agent.stoppingDistance = Mathf.Max(0.1f, contactRadius * 0.9f);
            _agent.avoidancePriority = _avoidancePriority;
            _agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
            _agent.autoBraking = false;
        }

        private void OnHitStunTriggered()
        {
            _state = BehaviorState.HitStun;
            StopAgent();
        }

        private void StopAgent()
        {
            EnemyHitStunTracker.FreezeAgent(_agent);
        }
    }
}
