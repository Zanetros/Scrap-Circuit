using ScrapCircuit.Core;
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

        [Header("Torch Damage")]
        [SerializeField, Min(0f)] private float damagePerSecond = 20f;
        [SerializeField, Min(0.05f)] private float damageTickInterval = 0.2f;
        [SerializeField, Range(5f, 45f)] private float flameConeHalfAngle = 15f;
        [SerializeField, Min(0.05f)] private float flameBeamRadius = 0.35f;
        [SerializeField] private LayerMask lineOfSightMask = ~0;
        [SerializeField, Min(0.1f)] private float lineOfSightHeight = 0.95f;

        [Header("Torch Flame Visual")]
        [Tooltip("Automatically scales particle start speed so the flame length matches Attack Range.")]
        [SerializeField] private bool autoMatchFlameToRange = true;

        [Header("References")]
        [SerializeField] private Transform target;
        [SerializeField] private ParticleSystem torchFlameParticles;

        private NavMeshAgent _agent;
        private IDamageable _targetDamageable;
        private State _state = State.Chasing;
        private float _repathTimer;
        private float _stateTimer;
        private float _damageTickTimer;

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
                GameObject playerObj = GameObject.FindWithTag("Player");
                if (playerObj != null)
                {
                    target = playerObj.transform;
                }
            }

            CacheTargetDamageable();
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
            _agent.isStopped = true;
            FaceDirection(toTarget, dt);

            bool hasLos = HasLineOfSightToTarget();
            if (!hasLos || distance > AttackExitRange)
            {
                EnterChasing();
                return;
            }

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
            // Small delay so flame particles visibly reach the target before the first damage tick.
            _damageTickTimer = 0.14f;
            _agent.isStopped = true;
            SetFlameActive(true);
        }

        private void TryApplyTorchDamage(Vector3 toTarget, float distance)
        {
            if (DamagePerSecond <= 0f || target == null || !HasLineOfSightToTarget())
            {
                return;
            }

            if (_targetDamageable == null)
            {
                CacheTargetDamageable();
                if (_targetDamageable == null)
                {
                    return;
                }
            }

            if (_targetDamageable.IsDead)
            {
                return;
            }

            // Measure directly from the actual flame nozzle along the particle stream direction.
            Vector3 nozzlePos = torchFlameParticles != null
                ? torchFlameParticles.transform.position
                : transform.position + Vector3.up * lineOfSightHeight + transform.forward * 0.9f;
            Vector3 flameForward = torchFlameParticles != null
                ? torchFlameParticles.transform.forward
                : transform.forward;
            flameForward.y = 0f;
            if (flameForward.sqrMagnitude < 0.001f)
            {
                flameForward = transform.forward;
            }
            flameForward.Normalize();

            Vector3 targetPos = target.position;
            Vector3 nozzleToTarget = new Vector3(targetPos.x - nozzlePos.x, 0f, targetPos.z - nozzlePos.z);

            float forwardDist = Vector3.Dot(nozzleToTarget, flameForward);
            float flameReach = ComputeFlameLength();
            if (forwardDist < -0.2f || forwardDist > flameReach)
            {
                return;
            }

            // Perpendicular distance from the center of the flame jet.
            Vector3 closestPointOnJet = flameForward * Mathf.Max(0f, forwardDist);
            float lateralDist = (nozzleToTarget - closestPointOnJet).magnitude;

            // Allowed radius expands with the cone angle along the jet length.
            float coneRadiusAtDist = flameBeamRadius + Mathf.Max(0f, forwardDist) * Mathf.Tan(FlameConeHalfAngle * Mathf.Deg2Rad);
            if (lateralDist <= coneRadiusAtDist)
            {
                _targetDamageable.TakeDamage(DamagePerSecond * DamageTickInterval);
            }
        }

        private float ComputeFlameLength()
        {
            const float nozzleOffset = 0.9f;
            return Mathf.Max(0.4f, AttackRange - nozzleOffset * 0.5f);
        }

        private bool HasLineOfSightToTarget()
        {
            if (target == null)
            {
                return false;
            }

            Vector3 origin = transform.position + Vector3.up * lineOfSightHeight;
            Vector3 destination = target.position + Vector3.up * lineOfSightHeight;
            Vector3 delta = destination - origin;
            float dist = delta.magnitude;
            if (dist <= 0.05f)
            {
                return true;
            }

            Vector3 dir = delta / dist;
            RaycastHit[] hits = Physics.RaycastAll(origin, dir, dist, lineOfSightMask, QueryTriggerInteraction.Ignore);
            float nearestObstacleDist = float.MaxValue;
            float targetHitDist = dist;

            for (int i = 0; i < hits.Length; i++)
            {
                Transform hitTransform = hits[i].transform;
                if (hitTransform == transform || hitTransform.IsChildOf(transform))
                {
                    continue;
                }

                if (hitTransform == target || hitTransform.IsChildOf(target))
                {
                    if (hits[i].distance < targetHitDist)
                    {
                        targetHitDist = hits[i].distance;
                    }
                    continue;
                }

                if (hits[i].distance < nearestObstacleDist)
                {
                    nearestObstacleDist = hits[i].distance;
                }
            }

            return nearestObstacleDist > targetHitDist;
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
                if (_state != State.Chasing)
                {
                    _agent.stoppingDistance = StoppingDistance;
                }
                _agent.autoBraking = true;
                _agent.autoRepath = true;
                _agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            }

            if (autoMatchFlameToRange && torchFlameParticles != null)
            {
                ParticleSystem.MainModule main = torchFlameParticles.main;
                float avgLifetime = Mathf.Max(0.1f, (main.startLifetime.constantMin + main.startLifetime.constantMax) * 0.5f);
                float desiredFlameLength = ComputeFlameLength();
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
