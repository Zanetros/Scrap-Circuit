using System;
using UnityEngine;

namespace ScrapCircuit.Core
{
    /// <summary>
    /// Handles zero-GC despawning on death by returning the object to an assigned pool callback,
    /// or deactivating it for reuse instead of calling Destroy().
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(HealthComponent))]
    public sealed class PooledDespawnOnDeath : MonoBehaviour
    {
        private HealthComponent _health;
        private Action<GameObject> _releaseToPool;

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

        public void BindPoolRelease(Action<GameObject> releaseCallback)
        {
            _releaseToPool = releaseCallback;
        }

        public void PrepareForReuse()
        {
            if (_health == null)
            {
                _health = GetComponent<HealthComponent>();
            }

            _health.ResetHealth();
        }

        private void OnDied()
        {
            if (_releaseToPool != null)
            {
                _releaseToPool.Invoke(gameObject);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }
    }
}
