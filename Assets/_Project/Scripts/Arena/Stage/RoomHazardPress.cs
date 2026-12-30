using System.Collections.Generic;
using ScrapCircuit.Core;
using UnityEngine;

namespace ScrapCircuit.Arena
{
    [DisallowMultipleComponent]
    public sealed class RoomHazardPress : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private enum PressPhase
        {
            Idle,
            Telegraph,
            Slam,
            Recover
        }

        [Header("Timing")]
        [SerializeField, Min(0.5f)] private float idleDuration = 2.6f;
        [SerializeField, Min(0.3f)] private float telegraphDuration = 1.05f;
        [SerializeField, Min(0.1f)] private float slamHoldDuration = 0.4f;
        [SerializeField, Min(0.2f)] private float recoverDuration = 0.7f;

        [Header("Impact")]
        [SerializeField, Min(0.5f)] private float impactRadius = 1.45f;
        [SerializeField, Min(1f)] private float enemyDamage = 55f;
        [SerializeField, Min(1f)] private float playerDamage = 20f;
        [SerializeField] private LayerMask hitMask = ~0;

        [Header("Visuals")]
        [SerializeField] private Transform pressHead;
        [SerializeField] private Renderer warningPadRenderer;
        [SerializeField] private float raisedHeight = 3.2f;
        [SerializeField] private float slammedHeight = 0.45f;

        private readonly Collider[] _hitBuffer = new Collider[24];
        private readonly HashSet<IDamageable> _damagedThisSlam = new HashSet<IDamageable>();
        private MaterialPropertyBlock _propertyBlock;
        private PressPhase _phase = PressPhase.Idle;
        private float _timer;
        private bool _isActive = true;

        public float EnemyDamage => enemyDamage;
        public float PlayerDamage => playerDamage;
        public float ImpactRadius => impactRadius;

        public void ConfigureOverload(bool overloaded, float initialDelayOffset)
        {
            if (overloaded)
            {
                idleDuration = Mathf.Max(1.2f, idleDuration * 0.75f);
                enemyDamage *= 1.45f;
            }

            _timer = Mathf.Max(0.2f, initialDelayOffset);
        }

        public void SetHazardActive(bool active)
        {
            _isActive = active;
            if (!active)
            {
                _phase = PressPhase.Idle;
                SetHeadHeight(raisedHeight);
                SetPadColor(new Color(0.25f, 0.25f, 0.28f, 1f), 0f);
            }
        }

        public void ConfigureReferences(Transform head, Renderer padRenderer)
        {
            pressHead = head;
            warningPadRenderer = padRenderer;
        }

        private void Awake()
        {
            _propertyBlock = new MaterialPropertyBlock();
            _timer = idleDuration * 0.5f;
            SetHeadHeight(raisedHeight);
        }

        private void Update()
        {
            if (!_isActive)
            {
                return;
            }

            _timer -= Time.deltaTime;
            switch (_phase)
            {
                case PressPhase.Idle:
                    SetHeadHeight(raisedHeight);
                    SetPadColor(new Color(0.35f, 0.24f, 0.14f, 1f), 0.1f);
                    if (_timer <= 0f)
                    {
                        _phase = PressPhase.Telegraph;
                        _timer = telegraphDuration;
                    }
                    break;

                case PressPhase.Telegraph:
                    float t = 1f - Mathf.Clamp01(_timer / Mathf.Max(0.01f, telegraphDuration));
                    float pulse = 0.6f + Mathf.Sin(t * Mathf.PI * 6f) * 0.4f;
                    SetPadColor(new Color(1f, 0.48f, 0.08f, 1f), 0.8f + pulse * 1.4f);
                    SetHeadHeight(Mathf.Lerp(raisedHeight, raisedHeight - 0.55f, t));
                    if (_timer <= 0f)
                    {
                        TriggerSlamImpact();
                        _phase = PressPhase.Slam;
                        _timer = slamHoldDuration;
                    }
                    break;

                case PressPhase.Slam:
                    SetHeadHeight(slammedHeight);
                    SetPadColor(new Color(1f, 0.22f, 0.08f, 1f), 2.2f);
                    ApplySlamDamage();
                    if (_timer <= 0f)
                    {
                        _phase = PressPhase.Recover;
                        _timer = recoverDuration;
                    }
                    break;

                case PressPhase.Recover:
                    float r = 1f - Mathf.Clamp01(_timer / Mathf.Max(0.01f, recoverDuration));
                    SetHeadHeight(Mathf.Lerp(slammedHeight, raisedHeight, r));
                    SetPadColor(new Color(0.5f, 0.3f, 0.15f, 1f), 0.2f);
                    if (_timer <= 0f)
                    {
                        _phase = PressPhase.Idle;
                        _timer = idleDuration;
                    }
                    break;
            }
        }

        public void TriggerSlamImpact()
        {
            SetHeadHeight(slammedHeight);
            _damagedThisSlam.Clear();
            ApplySlamDamage();
        }

        private void ApplySlamDamage()
        {
            Vector3 bottom = transform.position + Vector3.up * 0.2f;
            Vector3 top = transform.position + Vector3.up * 2.4f;
            int hits = Physics.OverlapCapsuleNonAlloc(bottom, top, impactRadius, _hitBuffer, hitMask, QueryTriggerInteraction.Collide);

            for (int i = 0; i < hits; i++)
            {
                Collider col = _hitBuffer[i];
                if (col == null)
                {
                    continue;
                }

                IDamageable damageable = col.GetComponentInParent<IDamageable>();
                if (damageable == null || damageable.IsDead || !_damagedThisSlam.Add(damageable))
                {
                    continue;
                }

                bool isPlayer = col.CompareTag(PlayerLocator.PlayerTag) ||
                    (col.transform.root != null && col.transform.root.CompareTag(PlayerLocator.PlayerTag));
                damageable.TakeDamage(isPlayer ? playerDamage : enemyDamage);
            }
        }

        private void SetHeadHeight(float y)
        {
            if (pressHead != null)
            {
                Vector3 pos = pressHead.localPosition;
                pos.y = y;
                pressHead.localPosition = pos;
            }
        }

        private void SetPadColor(Color color, float emissionIntensity)
        {
            if (warningPadRenderer == null)
            {
                return;
            }

            if (_propertyBlock == null)
            {
                _propertyBlock = new MaterialPropertyBlock();
            }

            warningPadRenderer.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(BaseColorId, color);
            _propertyBlock.SetColor(EmissionColorId, color * emissionIntensity);
            warningPadRenderer.SetPropertyBlock(_propertyBlock);
        }
    }
}
