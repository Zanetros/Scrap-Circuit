using UnityEngine;

namespace ScrapCircuit.Core
{
    /// <summary>
    /// Triggers a pooled light smoke puff at the object's position when HealthComponent dies.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(HealthComponent))]
    public sealed class DeathSmokeOnDeath : MonoBehaviour
    {
        private HealthComponent _health;

        private void Awake()
        {
            _health = GetComponent<HealthComponent>();
        }

        private void OnEnable()
        {
            if (_health != null)
            {
                _health.Died += OnDied;
            }
        }

        private void OnDisable()
        {
            if (_health != null)
            {
                _health.Died -= OnDied;
            }
        }

        private void OnDied()
        {
            if (DeathSmokePool.Instance != null)
            {
                DeathSmokePool.Instance.SpawnSmoke(transform.position);
            }
        }
    }
}
