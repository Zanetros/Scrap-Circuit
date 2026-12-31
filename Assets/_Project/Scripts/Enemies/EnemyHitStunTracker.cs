using System;
using ScrapCircuit.Core;
using UnityEngine;
using UnityEngine.AI;

namespace ScrapCircuit.Enemies
{
    public sealed class EnemyHitStunTracker
    {
        public const float DefaultDuration = 0.5f;

        private const float JitterAmplitude = 0.055f;
        private const float JitterFrequency = 58f;

        private HealthComponent _health;
        private Func<float> _durationProvider;
        private Action _onStunTriggered;
        private Transform _visualRoot;
        private float _baseVisualX;
        private float _baseVisualZ;
        private bool _hasVisualOffset;
        private float _remainingTime;
        private float _jitterPhase;

        public bool IsStunned => _remainingTime > 0f;
        public float RemainingTime => _remainingTime > 0f ? _remainingTime : 0f;

        public void Bind(
            HealthComponent health,
            Func<float> durationProvider,
            Action onStunTriggered = null,
            Transform visualRoot = null)
        {
            Unbind();
            _health = health;
            _durationProvider = durationProvider;
            _onStunTriggered = onStunTriggered;
            _visualRoot = visualRoot;

            if (_visualRoot != null)
            {
                Vector3 localPos = _visualRoot.localPosition;
                _baseVisualX = localPos.x;
                _baseVisualZ = localPos.z;
            }

            if (_health != null)
            {
                _health.Damaged += OnDamaged;
                _health.Died += Clear;
            }
        }

        public void Unbind()
        {
            if (_health != null)
            {
                _health.Damaged -= OnDamaged;
                _health.Died -= Clear;
                _health = null;
            }

            RestoreVisualPosition();
            _durationProvider = null;
            _onStunTriggered = null;
            _visualRoot = null;
            _remainingTime = 0f;
            _jitterPhase = 0f;
        }

        public void Trigger(float duration)
        {
            if (duration <= 0f)
            {
                return;
            }

            if (_health != null && (_health.IsDead || (!_health.NeverDie && _health.CurrentHealth <= 0f)))
            {
                Clear();
                return;
            }

            _remainingTime = duration;
            _jitterPhase = 0f;
            _onStunTriggered?.Invoke();
        }

        public bool Tick(float deltaTime)
        {
            if (_remainingTime <= 0f)
            {
                return false;
            }

            if (deltaTime > 0f)
            {
                _remainingTime = Mathf.Max(0f, _remainingTime - deltaTime);
            }

            if (_remainingTime > 0f)
            {
                ApplyShockJitter(deltaTime);
                return true;
            }

            RestoreVisualPosition();
            return false;
        }

        public void Clear()
        {
            _remainingTime = 0f;
            _jitterPhase = 0f;
            RestoreVisualPosition();
        }

        public static void FreezeAgent(NavMeshAgent agent)
        {
            if (agent == null || !agent.isOnNavMesh)
            {
                return;
            }

            agent.isStopped = true;
            agent.velocity = Vector3.zero;
            if (agent.hasPath)
            {
                agent.ResetPath();
            }
        }

        private void OnDamaged(float amount)
        {
            if (amount <= 0f)
            {
                return;
            }

            float duration = _durationProvider != null ? _durationProvider() : 0f;
            Trigger(duration);
        }

        private void ApplyShockJitter(float deltaTime)
        {
            if (_visualRoot == null)
            {
                return;
            }

            _jitterPhase += Mathf.Max(0f, deltaTime) * JitterFrequency;
            Vector3 localPos = _visualRoot.localPosition;
            localPos.x = _baseVisualX + Mathf.Sin(_jitterPhase) * JitterAmplitude;
            localPos.z = _baseVisualZ + Mathf.Cos(_jitterPhase * 1.37f) * (JitterAmplitude * 0.7f);
            _visualRoot.localPosition = localPos;
            _hasVisualOffset = true;
        }

        private void RestoreVisualPosition()
        {
            if (!_hasVisualOffset || _visualRoot == null)
            {
                _hasVisualOffset = false;
                return;
            }

            Vector3 localPos = _visualRoot.localPosition;
            localPos.x = _baseVisualX;
            localPos.z = _baseVisualZ;
            _visualRoot.localPosition = localPos;
            _hasVisualOffset = false;
        }
    }
}
