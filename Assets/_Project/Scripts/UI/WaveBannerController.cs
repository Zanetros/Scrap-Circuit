using ScrapCircuit.Arena;
using UnityEngine;
using UnityEngine.UIElements;

namespace ScrapCircuit.UI
{
    /// <summary>
    /// Displays a large centered "Wave N" banner with fade-out and an industrial
    /// horn/chime SFX at the start of every wave.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class WaveBannerController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private WaveSpawner waveSpawner;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip waveStartClip;
        [SerializeField, Range(0f, 1f)] private float waveSoundVolume = 0.65f;

        [Header("Timing")]
        [SerializeField, Min(0.05f)] private float fadeInDuration = 0.15f;
        [SerializeField, Min(0.1f)] private float holdDuration = 1.25f;
        [SerializeField, Min(0.1f)] private float fadeOutDuration = 0.9f;

        private UIDocument _uiDocument;
        private VisualElement _bannerBox;
        private Label _bannerLabel;

        private bool _isAnimating;
        private float _animElapsed;
        private int _lastShownWave;

        private void Awake()
        {
            _uiDocument = GetComponent<UIDocument>();

            if (waveSpawner == null)
            {
                waveSpawner = FindFirstObjectByType<WaveSpawner>();
            }

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
            }
        }

        private void OnEnable()
        {
            BindElements();
            SetOpacity(0f);

            if (waveSpawner != null)
            {
                waveSpawner.WaveStarted += OnWaveStarted;
            }
        }

        private void Start()
        {
            // Catch Wave 1 if WaveSpawner.Start() executed before this Start().
            if (waveSpawner != null && waveSpawner.CurrentWave > 0 && _lastShownWave != waveSpawner.CurrentWave)
            {
                ShowWave(waveSpawner.CurrentWave);
            }
        }

        private void OnDisable()
        {
            if (waveSpawner != null)
            {
                waveSpawner.WaveStarted -= OnWaveStarted;
            }
        }

        private void Update()
        {
            if (!_isAnimating)
            {
                return;
            }

            _animElapsed += Time.deltaTime;
            float totalDuration = fadeInDuration + holdDuration + fadeOutDuration;

            if (_animElapsed < fadeInDuration)
            {
                float t = _animElapsed / fadeInDuration;
                SetOpacity(Mathf.Clamp01(t));
            }
            else if (_animElapsed < fadeInDuration + holdDuration)
            {
                SetOpacity(1f);
            }
            else if (_animElapsed < totalDuration)
            {
                float t = (_animElapsed - fadeInDuration - holdDuration) / fadeOutDuration;
                SetOpacity(1f - Mathf.Clamp01(t));
            }
            else
            {
                SetOpacity(0f);
                _isAnimating = false;
            }
        }

        private void OnWaveStarted(int waveNumber, int maxWaves)
        {
            ShowWave(waveNumber);
        }

        private void ShowWave(int waveNumber)
        {
            _lastShownWave = waveNumber;

            if (_bannerBox == null || _bannerLabel == null)
            {
                BindElements();
            }

            if (_bannerLabel != null)
            {
                _bannerLabel.text = $"Wave {waveNumber}";
            }

            _animElapsed = 0f;
            _isAnimating = true;
            SetOpacity(0f);

            if (audioSource != null && waveStartClip != null)
            {
                audioSource.pitch = 1f;
                audioSource.PlayOneShot(waveStartClip, waveSoundVolume);
            }
        }

        private void BindElements()
        {
            if (_uiDocument == null || _uiDocument.rootVisualElement == null)
            {
                return;
            }

            VisualElement root = _uiDocument.rootVisualElement;
            _bannerBox = root.Q<VisualElement>("wave-banner-box");
            _bannerLabel = root.Q<Label>("wave-banner-text");
        }

        private void SetOpacity(float alpha)
        {
            if (_bannerBox != null)
            {
                _bannerBox.style.opacity = alpha;
            }
        }
    }
}
