using ScrapCircuit.Core;
using UnityEngine;

namespace ScrapCircuit.Circuit
{
    /// <summary>
    /// Rolls a configurable drop chance when HealthComponent dies and spawns the enemy's
    /// modular weapon pickup at the death position.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(HealthComponent))]
    public sealed class ModuleDropOnDeath : MonoBehaviour
    {
        [Header("Drop Settings")]
        [SerializeField] private ModuleDefinition moduleToDrop;
        [SerializeField, Range(0f, 1f)] private float dropChance = 0.2f;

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
            if (moduleToDrop == null || moduleToDrop.pickupPrefab == null)
            {
                return;
            }

            if (Random.value > dropChance)
            {
                return;
            }

            ModulePickup pickup = Instantiate(moduleToDrop.pickupPrefab);
            pickup.Initialize(moduleToDrop, transform.position);
        }
    }
}
