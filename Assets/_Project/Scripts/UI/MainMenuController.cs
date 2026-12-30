using ScrapCircuit.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace ScrapCircuit.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class MainMenuController : MonoBehaviour
    {
        [Header("Scene Transition")]
        [SerializeField] private string gameplaySceneName = "MainHub";

        [Header("Menu Music")]
        [SerializeField] private AudioClip menuMusicClip;
        [SerializeField] private AudioSource menuMusicSource;
        [SerializeField, Range(0f, 1f)] private float menuMusicVolume = 0.42f;

        private UIDocument _uiDocument;
        private VisualElement _mainPanel;
        private VisualElement _controlsPanel;
        private Button _playButton;
        private Button _controlsButton;
        private Button _controlsBackButton;
        private Button _quitButton;

        private void Awake()
        {
            _uiDocument = GetComponent<UIDocument>();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            EnsureMusicSource();

            if (GetComponent<PerformanceHudController>() == null)
            {
                gameObject.AddComponent<PerformanceHudController>();
            }
        }

        private void Start()
        {
            if (menuMusicSource != null && menuMusicClip != null && !menuMusicSource.isPlaying)
            {
                menuMusicSource.clip = menuMusicClip;
                menuMusicSource.loop = true;
                ApplyMusicVolume();
                menuMusicSource.Play();
            }
        }

        private void OnEnable()
        {
            AudioVolumeSettings.VolumesChanged += ApplyMusicVolume;

            if (_uiDocument == null || _uiDocument.rootVisualElement == null)
            {
                return;
            }

            VisualElement root = _uiDocument.rootVisualElement;
            _mainPanel = root.Q<VisualElement>("main-panel");
            _controlsPanel = root.Q<VisualElement>("controls-panel");
            _playButton = root.Q<Button>("btn-play");
            _controlsButton = root.Q<Button>("btn-controls");
            _controlsBackButton = root.Q<Button>("btn-controls-back");
            _quitButton = root.Q<Button>("btn-quit");

            if (_playButton != null)
            {
                _playButton.clicked += OnPlayClicked;
            }

            if (_controlsButton != null)
            {
                _controlsButton.clicked += ShowControlsPanel;
            }

            if (_controlsBackButton != null)
            {
                _controlsBackButton.clicked += ShowMainPanel;
            }

            if (_quitButton != null)
            {
                _quitButton.clicked += OnQuitClicked;
            }

            ShowMainPanel();
        }

        private void OnDisable()
        {
            AudioVolumeSettings.VolumesChanged -= ApplyMusicVolume;
            if (_playButton != null) _playButton.clicked -= OnPlayClicked;
            if (_controlsButton != null) _controlsButton.clicked -= ShowControlsPanel;
            if (_controlsBackButton != null) _controlsBackButton.clicked -= ShowMainPanel;
            if (_quitButton != null) _quitButton.clicked -= OnQuitClicked;
        }

        private void ShowMainPanel()
        {
            _mainPanel?.RemoveFromClassList("menu-panel--hidden");
            _controlsPanel?.AddToClassList("menu-panel--hidden");
            MenuFocusUtility.ApplyInitialFocus(_playButton, _mainPanel);
        }

        private void ShowControlsPanel()
        {
            _mainPanel?.AddToClassList("menu-panel--hidden");
            _controlsPanel?.RemoveFromClassList("menu-panel--hidden");
            MenuFocusUtility.ApplyInitialFocus(_controlsBackButton, _controlsPanel);
        }

        private void EnsureMusicSource()
        {
            if (menuMusicSource == null && menuMusicClip != null)
            {
                menuMusicSource = GetComponent<AudioSource>();
                if (menuMusicSource == null)
                {
                    menuMusicSource = gameObject.AddComponent<AudioSource>();
                }
            }

            if (menuMusicSource != null)
            {
                menuMusicSource.playOnAwake = false;
                menuMusicSource.loop = true;
                menuMusicSource.spatialBlend = 0f;
                menuMusicSource.ignoreListenerPause = true;
            }
        }

        private void ApplyMusicVolume()
        {
            if (menuMusicSource == null)
            {
                return;
            }

            menuMusicSource.volume = menuMusicVolume * AudioVolumeSettings.GetChannelMultiplier(AudioChannel.Music);
        }

        private void OnPlayClicked()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneManager.LoadScene(gameplaySceneName);
        }

        private void OnQuitClicked()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
