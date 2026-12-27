using UnityEngine;

namespace ScrapCircuit.Core
{
    /// <summary>
    /// Runs two phase-locked looping BGM tracks (normal and low-health intense)
    /// and crossfades smoothly to the intense version when player health drops below 30%.
    /// Respects AudioVolumeSettings.Music live.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AdaptiveMusicController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private HealthComponent playerHealth;
        [SerializeField] private AudioSource normalSource;
        [SerializeField] private AudioSource intenseSource;

        [Header("Settings")]
        [SerializeField, Range(0.05f, 0.9f)] private float lowHealthThreshold = 0.3f;
        [SerializeField, Range(0f, 1f)] private float baseVolume = 0.35f;
        [SerializeField, Min(0.05f)] private float crossfadeDuration = 0.75f;

        private float _intenseBlend;
        private bool _isLowHealth;

        private void Awake()
        {
            if (playerHealth == null)
            {
                GameObject playerObj = GameObject.FindWithTag("Player");
                if (playerObj != null)
                {
                    playerHealth = playerObj.GetComponent<HealthComponent>();
                }
            }
        }

        private void OnEnable()
        {
            AudioVolumeSettings.VolumesChanged += ApplyVolumes;

            if (playerHealth != null)
            {
                playerHealth.HealthChanged += OnPlayerHealthChanged;
                EvaluateHealth(playerHealth.CurrentHealth, playerHealth.MaxHealth);
            }
        }

        private void Start()
        {
            if (normalSource != null && intenseSource != null)
            {
                double startDsp = AudioSettings.dspTime + 0.05;
                normalSource.loop = true;
                intenseSource.loop = true;
                normalSource.ignoreListenerPause = true;
                intenseSource.ignoreListenerPause = true;
                normalSource.PlayScheduled(startDsp);
                intenseSource.PlayScheduled(startDsp);
            }

            _intenseBlend = _isLowHealth ? 1f : 0f;
            ApplyVolumes();
        }

        private void OnDisable()
        {
            AudioVolumeSettings.VolumesChanged -= ApplyVolumes;

            if (playerHealth != null)
            {
                playerHealth.HealthChanged -= OnPlayerHealthChanged;
            }
        }

        private void Update()
        {
            float targetBlend = _isLowHealth ? 1f : 0f;
            if (!Mathf.Approximately(_intenseBlend, targetBlend))
            {
                float step = Time.unscaledDeltaTime / Mathf.Max(0.05f, crossfadeDuration);
                _intenseBlend = Mathf.MoveTowards(_intenseBlend, targetBlend, step);
                ApplyVolumes();
            }
        }

        private void OnPlayerHealthChanged(float current, float max)
        {
            EvaluateHealth(current, max);
        }

        private void EvaluateHealth(float current, float max)
        {
            float ratio = max > 0f ? current / max : 1f;
            _isLowHealth = ratio < lowHealthThreshold && current > 0f;
        }

        private void ApplyVolumes()
        {
            float musicVol = baseVolume * AudioVolumeSettings.GetChannelMultiplier(AudioChannel.Music);

            if (normalSource != null)
            {
                normalSource.volume = musicVol * (1f - _intenseBlend);
            }

            if (intenseSource != null)
            {
                intenseSource.volume = musicVol * _intenseBlend;
            }
        }
    }
}
