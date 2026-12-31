using ScrapCircuit.Core;
using UnityEngine;

namespace ScrapCircuit.Enemies
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(HealthComponent))]
    public sealed class TrainingDummy : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private TextMesh statsLabel;

        [Header("Damage Readout")]
        [SerializeField, Min(0.5f)] private float idleResetSeconds = 4.0f;

        [Header("Hit Recoil")]
        [SerializeField, Range(2f, 25f)] private float hitTiltDegrees = 12f;
        [SerializeField, Min(1f)] private float recoilDamping = 14f;
        [SerializeField, Min(2f)] private float recoilFrequency = 22f;

        private HealthComponent _health;
        private Quaternion _baseVisualRotation = Quaternion.identity;
        private float _totalDamage;
        private float _lastHitDamage;
        private float _firstHitTime = -1f;
        private float _lastHitTime = -1f;
        private float _recoilAmplitude;
        private float _recoilPhase;

        public float TotalDamage => _totalDamage;
        public float LastHitDamage => _lastHitDamage;

        public void ConfigureReferences(Transform visual, TextMesh label)
        {
            visualRoot = visual;
            statsLabel = label;
        }

        private void Awake()
        {
            _health = GetComponent<HealthComponent>();
            if (_health != null)
            {
                _health.SetNeverDie(true);
            }

            if (visualRoot == null)
            {
                Transform found = transform.Find("VisualRoot");
                visualRoot = found != null ? found : transform;
            }

            _baseVisualRotation = visualRoot.localRotation;
            UpdateReadoutText(0f);
        }

        private void OnEnable()
        {
            if (_health != null)
            {
                _health.SetNeverDie(true);
                _health.Damaged += OnDamaged;
            }
        }

        private void OnDisable()
        {
            if (_health != null)
            {
                _health.Damaged -= OnDamaged;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_recoilAmplitude > 0.05f && visualRoot != null)
            {
                _recoilPhase += dt * recoilFrequency;
                _recoilAmplitude = Mathf.Lerp(_recoilAmplitude, 0f, 1f - Mathf.Exp(-recoilDamping * dt));
                float tilt = Mathf.Sin(_recoilPhase) * _recoilAmplitude;
                visualRoot.localRotation = _baseVisualRotation * Quaternion.Euler(tilt, 0f, tilt * 0.4f);
            }
            else if (visualRoot != null && _recoilAmplitude > 0f)
            {
                _recoilAmplitude = 0f;
                visualRoot.localRotation = _baseVisualRotation;
            }

            if (_lastHitTime >= 0f && Time.time - _lastHitTime >= idleResetSeconds)
            {
                ResetDamageStats();
            }
        }

        public static float ComputeWindowDps(float totalDamage, float elapsedSeconds)
        {
            if (totalDamage <= 0f)
            {
                return 0f;
            }

            return totalDamage / Mathf.Max(0.25f, elapsedSeconds);
        }

        public void ResetDamageStats()
        {
            _totalDamage = 0f;
            _lastHitDamage = 0f;
            _firstHitTime = -1f;
            _lastHitTime = -1f;
            UpdateReadoutText(0f);
        }

        private void OnDamaged(float amount)
        {
            if (amount <= 0f)
            {
                return;
            }

            float now = Time.time;
            if (_firstHitTime < 0f)
            {
                _firstHitTime = now;
            }

            _lastHitTime = now;
            _lastHitDamage = amount;
            _totalDamage += amount;

            _recoilAmplitude = hitTiltDegrees;
            _recoilPhase = 0f;

            float dps = ComputeWindowDps(_totalDamage, now - _firstHitTime);
            UpdateReadoutText(dps);
        }

        private void UpdateReadoutText(float dps)
        {
            if (statsLabel == null)
            {
                return;
            }

            if (_totalDamage <= 0f)
            {
                statsLabel.text = "ALVO DE TREINO\nVIDA INFINITA";
                return;
            }

            statsLabel.text = $"DANO: {Mathf.RoundToInt(_lastHitDamage)}  |  TOTAL: {Mathf.RoundToInt(_totalDamage)}\nDPS: {Mathf.RoundToInt(dps)}/s";
        }
    }
}
