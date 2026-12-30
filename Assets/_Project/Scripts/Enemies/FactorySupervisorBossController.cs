using System;
using System.Collections.Generic;
using ScrapCircuit.Combat;
using ScrapCircuit.Core;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Pool;

namespace ScrapCircuit.Enemies
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NavMeshAgent))]
    [RequireComponent(typeof(HealthComponent))]
    public sealed class FactorySupervisorBossController : MonoBehaviour, IEnemyTargetReceiver
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private enum BossState { Chase = 0, VolleyTelegraph = 1, ChargeTelegraph = 2, Charging = 3, Recover = 4 }

        [Header("Navigation")]
        [SerializeField, Min(1f)] private float baseMoveSpeed = 4.2f;
        [SerializeField, Min(1f)] private float acceleration = 14f;
        [SerializeField, Min(60f)] private float angularSpeed = 360f;
        [SerializeField, Min(0.05f)] private float repathInterval = 0.2f;

        [Header("Rivet Fan Volley")]
        [SerializeField] private BasicProjectile projectilePrefab;
        [SerializeField] private Transform muzzlePoint;
        [SerializeField, Min(1)] private int volleyCount = 5;
        [SerializeField, Range(15f, 120f)] private float volleySpreadDegrees = 52f;
        [SerializeField, Min(3f)] private float projectileSpeed = 14f;
        [SerializeField, Min(1f)] private float projectileDamage = 14f;
        [SerializeField, Min(0.1f)] private float projectileRadius = 0.25f;
        [SerializeField, Min(0.5f)] private float projectileLifetime = 3f;
        [SerializeField] private LayerMask projectileHitMask = ~0;
        [SerializeField, Min(0.2f)] private float volleyTelegraphDuration = 0.55f;

        [Header("Overdrive Charge")]
        [SerializeField, Min(0.2f)] private float chargeTelegraphDuration = 0.65f;
        [SerializeField, Min(4f)] private float chargeSpeed = 18f;
        [SerializeField, Min(0.2f)] private float chargeDuration = 0.55f;
        [SerializeField, Min(1f)] private float chargeDamage = 26f;
        [SerializeField, Min(0.5f)] private float chargeHitRadius = 1.6f;

        [Header("Minion Summon & Pacing")]
        [SerializeField] private GameObject scrapOrbPrefab;
        [SerializeField, Min(1)] private int minionsPerSummon = 2;
        [SerializeField, Min(1)] private int maxActiveMinions = 4;
        [SerializeField, Min(2f)] private float summonCooldown = 9f;
        [SerializeField, Min(0.4f)] private float attackCooldown = 2.2f;
        [SerializeField, Min(0.2f)] private float recoverDuration = 0.65f;
        [SerializeField] private Renderer[] accentRenderers = Array.Empty<Renderer>();

        private readonly List<GameObject> _activeMinions = new List<GameObject>();
        private Action<float>[] _stateHandlers;
        private NavMeshAgent _agent;
        private HealthComponent _health;
        private Transform _target;
        private IDamageable _targetDamageable;
        private ObjectPool<BasicProjectile> _projectilePool;
        private Transform _poolContainer;
        private MaterialPropertyBlock _propertyBlock;

        private BossState _state = BossState.Chase;
        private CircuitBusProfile _busProfile = CircuitBusInfo.GetProfile(CircuitBusType.None);
        private float _stateTimer;
        private float _attackTimer = 1.4f;
        private float _summonTimer = 5f;
        private int _avoidancePriority = 20;
        private float _repathTimer;
        private Vector3 _chargeDirection;
        private bool _chargeHitDealt;
        private int _attackPatternIndex;

        public CircuitBusType DominantBus => _busProfile.BusType;
        public float SpeedMultiplier => _busProfile.BossSpeedMultiplier;
        public float CooldownMultiplier => _busProfile.BossCooldownMultiplier;
        public float ChargeDamageMultiplier => _busProfile.BossChargeDamageMultiplier;

        public void SetTarget(Transform newTarget)
        {
            _target = newTarget;
            _targetDamageable = _target != null ? _target.GetComponent<IDamageable>() : null;
        }

        public void ApplyCircuitModifier(CircuitBusType dominantBus)
        {
            _busProfile = CircuitBusInfo.GetProfile(dominantBus);
            ApplyAgentSettings();
            ApplyAccentColor(_busProfile.AccentColor, dominantBus == CircuitBusType.None ? 0.5f : 1.8f);
        }

        public void ConfigurePrefabs(BasicProjectile projectile, GameObject minionPrefab, Transform muzzle, Renderer[] accents)
        {
            projectilePrefab = projectile;
            scrapOrbPrefab = minionPrefab;
            muzzlePoint = muzzle;
            accentRenderers = accents ?? Array.Empty<Renderer>();
        }

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _health = GetComponent<HealthComponent>();
            _propertyBlock = new MaterialPropertyBlock();
            _stateHandlers = new Action<float>[]
            {
                TickChase,
                TickVolleyTelegraph,
                TickChargeTelegraph,
                TickCharging,
                TickRecover
            };

            ApplyAgentSettings();
            InitializeProjectilePool();
        }

        private void OnEnable()
        {
            _avoidancePriority = EnemyCrowdCoordinator.Register(transform, EnemyCrowdRole.Boss, 2.6f);
            _health.Died += OnBossDied;
            if (_target == null) SetTarget(PlayerLocator.Transform);
            ApplyAgentSettings();
        }

        private void OnDisable()
        {
            EnemyCrowdCoordinator.Unregister(transform);
            _health.Died -= OnBossDied;
        }

        private void OnDestroy()
        {
            ClearSurvivingMinions();
            if (_poolContainer != null) Destroy(_poolContainer.gameObject);
        }

        private void Update()
        {
            if (_health.IsDead || !EnsureActiveTarget()) return;

            PruneDeadMinions();
            _stateHandlers[(int)_state](Time.deltaTime);
        }

        private bool EnsureActiveTarget()
        {
            if (_target == null) SetTarget(PlayerLocator.Transform);
            if (_target == null) return false;

            if (_targetDamageable != null && _targetDamageable.IsDead)
            {
                StopAgent();
                return false;
            }

            return true;
        }

        private void TickChase(float dt)
        {
            UpdateChasePath(dt);
            TrySummonMinions(dt);

            _attackTimer -= dt;
            if (_attackTimer <= 0f) BeginNextAttack();
        }

        private void TickVolleyTelegraph(float dt)
        {
            FaceTarget(dt, 14f);
            _stateTimer -= dt;
            if (_stateTimer > 0f) return;

            FireRivetVolley();
            EnterRecover();
        }

        private void TickChargeTelegraph(float dt)
        {
            FaceTarget(dt, 16f);
            _stateTimer -= dt;
            if (_stateTimer > 0f) return;

            Vector3 toTarget = _target.position - transform.position;
            toTarget.y = 0f;
            _chargeDirection = toTarget.sqrMagnitude > 0.001f ? toTarget.normalized : transform.forward;
            _chargeHitDealt = false;
            _state = BossState.Charging;
            _stateTimer = chargeDuration;
        }

        private void TickCharging(float dt)
        {
            Vector3 step = _chargeDirection * (chargeSpeed * _busProfile.BossSpeedMultiplier * dt);
            if (_agent.isOnNavMesh) _agent.Move(step);
            else transform.position += step;

            TryDealChargeHit();
            _stateTimer -= dt;
            if (_stateTimer <= 0f) EnterRecover();
        }

        private void TickRecover(float dt)
        {
            _stateTimer -= dt;
            if (_stateTimer > 0f) return;

            _state = BossState.Chase;
            _attackTimer = attackCooldown * _busProfile.BossCooldownMultiplier;
        }

        private void UpdateChasePath(float dt)
        {
            if (!_agent.isOnNavMesh) return;

            _agent.isStopped = false;
            _repathTimer -= dt;
            if (_repathTimer > 0f) return;

            _agent.SetDestination(_target.position);
            _repathTimer = repathInterval;
        }

        private void TrySummonMinions(float dt)
        {
            _summonTimer -= dt;
            if (_summonTimer > 0f || scrapOrbPrefab == null || _activeMinions.Count >= maxActiveMinions) return;

            SummonMinions();
            _summonTimer = summonCooldown * _busProfile.BossCooldownMultiplier;
        }

        private void BeginNextAttack()
        {
            StopAgent();
            bool useCharge = (_attackPatternIndex++ % 2) == 1;
            _state = useCharge ? BossState.ChargeTelegraph : BossState.VolleyTelegraph;
            _stateTimer = (useCharge ? chargeTelegraphDuration : volleyTelegraphDuration) * _busProfile.BossCooldownMultiplier;
            ApplyAccentColor(useCharge ? new Color(1f, 0.25f, 0.12f, 1f) : new Color(1f, 0.85f, 0.2f, 1f), 2.5f);
        }

        private void TryDealChargeHit()
        {
            if (_chargeHitDealt || _targetDamageable == null || _targetDamageable.IsDead) return;

            Vector3 delta = _target.position - transform.position;
            delta.y = 0f;
            float radius = chargeHitRadius * _busProfile.BossChargeRadiusMultiplier;
            if (delta.sqrMagnitude > radius * radius) return;

            _targetDamageable.TakeDamage(chargeDamage * _busProfile.BossChargeDamageMultiplier);
            _chargeHitDealt = true;
        }

        private void EnterRecover()
        {
            _state = BossState.Recover;
            _stateTimer = recoverDuration * _busProfile.BossCooldownMultiplier;
            ApplyAccentColor(_busProfile.AccentColor, _busProfile.BusType == CircuitBusType.None ? 0.5f : 1.8f);
        }

        private void FireRivetVolley()
        {
            if (_projectilePool == null) return;

            Vector3 spawnPos = muzzlePoint != null
                ? muzzlePoint.position
                : transform.position + Vector3.up * 1.15f + transform.forward * 1.25f;

            Vector3 baseDir = _target.position - spawnPos;
            baseDir.y = 0f;
            baseDir = baseDir.sqrMagnitude < 0.001f ? transform.forward : baseDir.normalized;

            int count = Mathf.Max(1, volleyCount);
            float startAngle = count > 1 ? -volleySpreadDegrees * 0.5f : 0f;
            float angleStep = count > 1 ? volleySpreadDegrees / (count - 1) : 0f;

            for (int i = 0; i < count; i++)
            {
                Vector3 dir = Quaternion.AngleAxis(startAngle + i * angleStep, Vector3.up) * baseDir;
                _projectilePool.Get().Launch(
                    transform, spawnPos, dir, projectileSpeed, projectileDamage, projectileRadius,
                    projectileLifetime, projectileHitMask, ReleaseProjectile, targetTagFilter: PlayerLocator.PlayerTag);
            }
        }

        private void SummonMinions()
        {
            int toSpawn = Mathf.Min(minionsPerSummon, maxActiveMinions - _activeMinions.Count);
            for (int i = 0; i < toSpawn; i++)
            {
                float angle = (i == 0 ? -75f : 75f) * Mathf.Deg2Rad;
                Vector3 spawnPos = transform.position + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * 2.4f;
                if (NavMesh.SamplePosition(spawnPos, out NavMeshHit hit, 3f, NavMesh.AllAreas)) spawnPos = hit.position;

                GameObject minion = Instantiate(scrapOrbPrefab, spawnPos, Quaternion.identity);
                minion.GetComponent<IEnemyTargetReceiver>()?.SetTarget(_target);
                _activeMinions.Add(minion);
            }
        }

        private void OnBossDied()
        {
            StopAgent();
            ClearSurvivingMinions();
        }

        private void PruneDeadMinions()
        {
            for (int i = _activeMinions.Count - 1; i >= 0; i--)
            {
                if (_activeMinions[i] == null || !_activeMinions[i].activeInHierarchy) _activeMinions.RemoveAt(i);
            }
        }

        private void ClearSurvivingMinions()
        {
            for (int i = 0; i < _activeMinions.Count; i++)
            {
                if (_activeMinions[i] != null) Destroy(_activeMinions[i]);
            }

            _activeMinions.Clear();
        }

        private void FaceTarget(float dt, float turnSpeed)
        {
            Vector3 toTarget = _target.position - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toTarget.normalized, Vector3.up), 1f - Mathf.Exp(-turnSpeed * dt));
        }

        private void ApplyAgentSettings()
        {
            if (_agent == null) return;
            _agent.speed = baseMoveSpeed * _busProfile.BossSpeedMultiplier;
            _agent.acceleration = acceleration;
            _agent.angularSpeed = angularSpeed;
            _agent.stoppingDistance = 4.5f;
            _agent.avoidancePriority = _avoidancePriority;
        }

        private void StopAgent()
        {
            if (!_agent.isOnNavMesh) return;
            _agent.isStopped = true;
            _agent.velocity = Vector3.zero;
        }

        private void ApplyAccentColor(Color color, float emissionIntensity)
        {
            if (accentRenderers == null) return;
            _propertyBlock ??= new MaterialPropertyBlock();

            for (int i = 0; i < accentRenderers.Length; i++)
            {
                Renderer r = accentRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetColor(BaseColorId, color);
                _propertyBlock.SetColor(EmissionColorId, color * emissionIntensity);
                r.SetPropertyBlock(_propertyBlock);
            }
        }

        private void InitializeProjectilePool()
        {
            if (_projectilePool != null || projectilePrefab == null) return;
            _poolContainer = new GameObject($"{name}_BossProjectiles").transform;
            _projectilePool = new ObjectPool<BasicProjectile>(
                createFunc: () => { BasicProjectile p = Instantiate(projectilePrefab, _poolContainer); p.gameObject.SetActive(false); return p; },
                actionOnGet: null,
                actionOnRelease: p => { if (p != null) p.gameObject.SetActive(false); },
                actionOnDestroy: p => { if (p != null) Destroy(p.gameObject); },
                collectionCheck: false,
                defaultCapacity: 10,
                maxSize: 24);
        }

        private void ReleaseProjectile(BasicProjectile proj)
        {
            if (_projectilePool != null) _projectilePool.Release(proj);
            else if (proj != null) proj.gameObject.SetActive(false);
        }
    }
}
