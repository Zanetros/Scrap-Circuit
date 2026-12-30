using ScrapCircuit.Combat;
using ScrapCircuit.Core;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Pool;

namespace ScrapCircuit.Enemies
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class RivetGunnerController : MonoBehaviour, IEnemyTargetReceiver
    {
        [Header("Navigation")]
        [SerializeField, Min(0.5f)] private float moveSpeed = 3.8f;
        [SerializeField, Min(1f)] private float acceleration = 12f;
        [SerializeField, Min(30f)] private float angularSpeed = 320f;
        [SerializeField, Min(1f)] private float preferredRange = 11.0f;
        [SerializeField, Min(0.05f)] private float repathInterval = 0.2f;

        [Header("Rivet Attack (Medium Range)")]
        [SerializeField, Min(1f)] private float maxFireRange = 15.0f;
        [SerializeField, Range(5f, 45f)] private float aimAngleTolerance = 18f;
        [SerializeField, Min(1f)] private float aimTurnSpeed = 8f;
        [SerializeField, Min(0.2f)] private float fireCooldown = 1.15f;
        [SerializeField, Min(1f)] private float damage = 14f;
        [SerializeField, Min(2f)] private float projectileSpeed = 16f;
        [SerializeField, Min(0.2f)] private float projectileLifetime = 1.4f;
        [SerializeField, Min(0.05f)] private float projectileRadius = 0.2f;
        [SerializeField] private LayerMask lineOfSightMask = ~0;
        [SerializeField, Min(0.1f)] private float lineOfSightHeight = 0.95f;

        [Header("References")]
        [SerializeField] private Transform target;
        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private BasicProjectile projectilePrefab;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip rivetShotClip;
        [SerializeField, Range(0f, 1f)] private float shotVolume = 0.55f;

        private readonly RaycastHit[] _losBuffer = new RaycastHit[8];

        private NavMeshAgent _agent;
        private ObjectPool<BasicProjectile> _projectilePool;
        private Transform _poolContainer;
        private float _repathTimer;
        private float _fireTimer;
        private int _avoidancePriority = 58;
        private IDamageable _targetDamageable;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            ApplyAgentSettings();

            if (target == null)
            {
                GameObject playerObj = GameObject.FindWithTag("Player");
                if (playerObj != null)
                {
                    target = playerObj.transform;
                }
            }

            CacheTargetDamageable();
            InitializePool();
        }

        private void OnEnable()
        {
            if (_agent == null)
            {
                _agent = GetComponent<NavMeshAgent>();
            }

            _avoidancePriority = EnemyCrowdCoordinator.Register(transform, EnemyCrowdRole.MidRange, 2.2f);
            ApplyAgentSettings();
            _repathTimer = 0f;
            _fireTimer = fireCooldown * 0.6f;
        }

        private void OnDisable()
        {
            EnemyCrowdCoordinator.Unregister(transform);
        }

        private void OnDestroy()
        {
            _projectilePool?.Dispose();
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

        private void CacheTargetDamageable()
        {
            _targetDamageable = target != null ? target.GetComponent<IDamageable>() : null;
        }

        private void Update()
        {
            if (target == null || !_agent.isOnNavMesh)
            {
                return;
            }

            if (_targetDamageable == null)
            {
                CacheTargetDamageable();
            }

            if (_targetDamageable != null && _targetDamageable.IsDead)
            {
                _agent.isStopped = true;
                return;
            }

            float dt = Time.deltaTime;
            if (_fireTimer > 0f)
            {
                _fireTimer = Mathf.Max(0f, _fireTimer - dt);
            }

            Vector3 toTarget = target.position - transform.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            bool hasLos = HasLineOfSightToTarget();

            bool canAim = hasLos && distance <= maxFireRange;
            _agent.updateRotation = !canAim;

            if (!hasLos || distance > preferredRange)
            {
                _agent.stoppingDistance = hasLos ? preferredRange * 0.85f : 0.25f;
                _agent.isStopped = false;
                UpdateDestination(dt, hasLos);
            }
            else if (EnemyCrowdCoordinator.NeedsLateralReposition(
                transform,
                target.position,
                2.3f,
                out Vector3 strafeDest,
                2.8f,
                _agent.areaMask))
            {
                _agent.stoppingDistance = 0.25f;
                _agent.isStopped = false;
                _repathTimer -= dt;
                if (_repathTimer <= 0f)
                {
                    _agent.SetDestination(strafeDest);
                    _repathTimer = repathInterval;
                }
            }
            else
            {
                _agent.isStopped = true;
            }

            if (!_agent.isStopped)
            {
                EnemyCrowdCoordinator.ApplySoftSeparationMove(_agent, transform, 2.1f, 2.1f, dt);
            }

            if (canAim)
            {
                FaceDirection(toTarget, dt);

                float angle = toTarget.sqrMagnitude > 0.001f
                    ? Vector3.Angle(transform.forward, toTarget.normalized)
                    : 0f;

                if (angle <= aimAngleTolerance && _fireTimer <= 0f)
                {
                    FireRivet(toTarget);
                }
            }
        }

        private void FireRivet(Vector3 toTarget)
        {
            if (_projectilePool == null)
            {
                return;
            }

            _fireTimer = fireCooldown;
            Vector3 spawnPos = muzzlePoint != null
                ? muzzlePoint.position
                : transform.position + Vector3.up * lineOfSightHeight + transform.forward * 0.9f;

            Vector3 dir = toTarget.sqrMagnitude > 0.001f ? toTarget.normalized : transform.forward;
            dir.y = 0f;
            dir.Normalize();

            BasicProjectile proj = _projectilePool.Get();
            proj.Launch(
                transform,
                spawnPos,
                dir,
                projectileSpeed,
                damage,
                projectileRadius,
                projectileLifetime,
                lineOfSightMask,
                ReleaseProjectile,
                targetTagFilter: "Player");

            if (audioSource != null && rivetShotClip != null)
            {
                audioSource.pitch = Random.Range(0.94f, 1.06f);
                audioSource.PlayOneShot(rivetShotClip, shotVolume);
            }
        }

        private void UpdateDestination(float dt, bool hasLos)
        {
            _repathTimer -= dt;
            if (_repathTimer > 0f && _agent.hasPath && !_agent.isPathStale)
            {
                return;
            }

            _repathTimer = repathInterval;

            Vector3 desiredPoint = hasLos
                ? EnemyCrowdCoordinator.ComputeFlankDestination(
                    transform,
                    target.position,
                    EnemyCrowdRole.MidRange,
                    preferredRange * 0.9f,
                    2.2f,
                    1.6f,
                    _agent.areaMask)
                : target.position;

            if (!hasLos && NavMesh.SamplePosition(desiredPoint, out NavMeshHit hit, 2.5f, _agent.areaMask))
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
                1f - Mathf.Exp(-aimTurnSpeed * dt));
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

            int rayHits = Physics.RaycastNonAlloc(
                origin,
                delta / dist,
                _losBuffer,
                dist,
                lineOfSightMask,
                QueryTriggerInteraction.Ignore);

            float nearestObstacle = float.MaxValue;
            float targetHitDist = dist;

            for (int i = 0; i < rayHits; i++)
            {
                Transform hitTf = _losBuffer[i].transform;
                if (hitTf == transform || hitTf.IsChildOf(transform))
                {
                    continue;
                }

                if (hitTf == target || hitTf.IsChildOf(target))
                {
                    if (_losBuffer[i].distance < targetHitDist)
                    {
                        targetHitDist = _losBuffer[i].distance;
                    }
                    continue;
                }

                if (_losBuffer[i].distance < nearestObstacle)
                {
                    nearestObstacle = _losBuffer[i].distance;
                }
            }

            return nearestObstacle > targetHitDist;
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
            _agent.stoppingDistance = preferredRange;
            _agent.autoBraking = true;
            _agent.autoRepath = true;
            _agent.avoidancePriority = _avoidancePriority;
            _agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
        }

        private void InitializePool()
        {
            if (_projectilePool != null || projectilePrefab == null)
            {
                return;
            }

            _poolContainer = new GameObject($"{name}_RivetPool").transform;
            _projectilePool = new ObjectPool<BasicProjectile>(
                createFunc: CreateProjectile,
                actionOnGet: null,
                actionOnRelease: OnReleaseProjectile,
                actionOnDestroy: OnDestroyProjectile,
                collectionCheck: false,
                defaultCapacity: 8,
                maxSize: 24);
        }

        private BasicProjectile CreateProjectile()
        {
            BasicProjectile p = Instantiate(projectilePrefab, _poolContainer);
            p.gameObject.SetActive(false);
            return p;
        }

        private void ReleaseProjectile(BasicProjectile p)
        {
            if (_projectilePool != null)
            {
                _projectilePool.Release(p);
            }
            else if (p != null)
            {
                p.gameObject.SetActive(false);
            }
        }

        private static void OnReleaseProjectile(BasicProjectile p)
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
