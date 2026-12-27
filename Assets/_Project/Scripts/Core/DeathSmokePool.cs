using UnityEngine;

namespace ScrapCircuit.Core
{
    /// <summary>
    /// Zero-GC ring-buffer pool for light smoke puffs spawned when enemies die.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DeathSmokePool : MonoBehaviour
    {
        public static DeathSmokePool Instance { get; private set; }

        [SerializeField] private ParticleSystem smokePrefab;
        [SerializeField, Min(4)] private int poolSize = 10;

        private ParticleSystem[] _pool;
        private int _nextIndex;

        private void Awake()
        {
            Instance = this;
            if (smokePrefab == null)
            {
                return;
            }

            _pool = new ParticleSystem[poolSize];
            for (int i = 0; i < poolSize; i++)
            {
                ParticleSystem ps = Instantiate(smokePrefab, transform);
                ps.name = $"DeathSmokePuff_{i + 1}";
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                _pool[i] = ps;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void SpawnSmoke(Vector3 worldPosition)
        {
            if (_pool == null || _pool.Length == 0)
            {
                return;
            }

            ParticleSystem ps = _pool[_nextIndex];
            _nextIndex = (_nextIndex + 1) % _pool.Length;
            if (ps == null)
            {
                return;
            }

            ps.transform.position = worldPosition + Vector3.up * 0.85f;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.Play();
        }
    }
}
