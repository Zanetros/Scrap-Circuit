using UnityEngine;
using UnityEngine.AI;

namespace ScrapCircuit.Enemies
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class TorchEnemyController : MonoBehaviour
    {
        private enum State
        {
            Chasing,
            Windup,
            Firing,
            Cooldown
        }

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
        [SerializeField, Min(0.1f)] private float burstDuration = 1.25f;
        [SerializeField, Min(0.1f)] private float cooldownDuration = 0.85f;

        [Header("Torch Flame Visual")]
        [Tooltip("Automatically scales particle start speed so the flame length matches Attack Range.")]
        [SerializeField] private bool autoMatchFlameToRange = true;

        [Header("References")]
        [SerializeField] private Transform target;
        [SerializeField] private ParticleSystem torchFlameParticles;

        private NavMeshAgent _agent;
        private State _state = State.Chasing;
        private float _repathTimer;
        private float _stateTimer;

        public bool IsFiring => _state == State.Firing;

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

        private bool UseConfig => !overrideInInspector && config != null;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            ApplyRuntimeSettings();

            if (target == null)
            {
                GameObject playerObj = GameObject.FindWithTag("Player");
                if (playerObj != null)
                {
                    target = playerObj.transform;
                }
            }

            SetFlameActive(false);
        }

        private void OnEnable()
        {
            if (_agent == null)
            {
                _agent = GetComponent<NavMeshAgent>();
            }

            ApplyRuntimeSettings();
            _state = State.Chasing;
            _repathTimer = 0f;
            SetFlameActive(false);
        }

        private void OnDisable()
        {
            SetFlameActive(false);
        }

        private void OnValidate()
        {
            if (attackExitRange < attackRange + 0.1f)
            {
                attackExitRange = attackRange + 0.1f;
            }

            if (_agent == null)
            {
                _agent = GetComponent<NavMeshAgent>();
            }

            ApplyRuntimeSettings();
        }

        private void Update()
        {
            ApplyRuntimeSettings();

            if (target == null || !_agent.isOnNavMesh)
            {
                SetFlameActive(false);
                return;
            }

            float dt = Time.deltaTime;
            Vector3 toTarget = target.position - transform.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;

            switch (_state)
            {
                case State.Chasing:
                    UpdateChasing(dt, toTarget, distance);
                    break;

                case State.Windup:
                    UpdateWindup(dt, toTarget, distance);
                    break;

                case State.Firing:
                    UpdateFiring(dt, toTarget, distance);
                    break;

                case State.Cooldown:
                    UpdateCooldown(dt, toTarget, distance);
                    break;
            }
        }

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
        }

        private void UpdateChasing(float dt, Vector3 toTarget, float distance)
        {
            _agent.isStopped = false;
            UpdateDestination(dt);

            if (distance <= AttackRange)
            {
                FaceDirection(toTarget, dt);

                float angle = toTarget.sqrMagnitude > 0.001f
                    ? Vector3.Angle(transform.forward, toTarget.normalized)
                    : 0f;

                if (angle <= AimAngleTolerance)
                {
                    EnterWindup();
                }
            }
        }

        private void UpdateWindup(float dt, Vector3 toTarget, float distance)
        {
            _agent.isStopped = true;
            FaceDirection(toTarget, dt);

            if (distance > AttackExitRange)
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
            _agent.isStopped = true;
            FaceDirection(toTarget, dt);

            _stateTimer -= dt;
            if (_stateTimer <= 0f || distance > AttackExitRange)
            {
                EnterCooldown();
            }
        }

        private void UpdateCooldown(float dt, Vector3 toTarget, float distance)
        {
            _agent.isStopped = false;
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
            _agent.isStopped = true;
            SetFlameActive(false);
        }

        private void EnterFiring()
        {
            _state = State.Firing;
            _stateTimer = BurstDuration;
            _agent.isStopped = true;
            SetFlameActive(true);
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

            Vector3 desiredPoint = target.position;
            if (NavMesh.SamplePosition(desiredPoint, out NavMeshHit hit, 2.5f, _agent.areaMask))
            {
                desiredPoint = hit.position;
            }

            _agent.SetDestination(desiredPoint);
        }

        private void FaceDirection(Vector3 planarDir, float dt)
        {
            if (planarDir.sqrMagnitude < 0.0001f)
            {
                return;
            }

            Quaternion targetRot = Quaternion.LookRotation(planarDir.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                targetRot,
                1f - Mathf.Exp(-AimTurnSpeed * dt));
        }

        private void SetFlameActive(bool active)
        {
            if (torchFlameParticles == null)
            {
                return;
            }

            if (active)
            {
                if (!torchFlameParticles.isPlaying)
                {
                    torchFlameParticles.Play();
                }
            }
            else if (torchFlameParticles.isPlaying)
            {
                torchFlameParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private void ApplyRuntimeSettings()
        {
            if (_agent != null)
            {
                _agent.speed = MoveSpeed;
                _agent.acceleration = Acceleration;
                _agent.angularSpeed = AngularSpeed;
                _agent.stoppingDistance = StoppingDistance;
                _agent.autoBraking = true;
                _agent.autoRepath = true;
                _agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            }

            if (autoMatchFlameToRange && torchFlameParticles != null)
            {
                ParticleSystem.MainModule main = torchFlameParticles.main;
                float avgLifetime = Mathf.Max(0.1f, (main.startLifetime.constantMin + main.startLifetime.constantMax) * 0.5f);
                float nozzleOffset = 0.9f;
                float desiredFlameLength = Mathf.Max(0.4f, AttackRange - nozzleOffset * 0.5f);
                float baseSpeed = desiredFlameLength / avgLifetime;
                main.startSpeed = new ParticleSystem.MinMaxCurve(baseSpeed * 0.85f, baseSpeed * 1.15f);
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
