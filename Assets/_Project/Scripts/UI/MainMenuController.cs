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
        [SerializeField] private string gameplaySceneName = "Gym_Greybox";

        [Header("Menu Music")]
        [SerializeField] private AudioClip menuMusicClip;
        [SerializeField] private AudioSource menuMusicSource;
        [SerializeField, Range(0f, 1f)] private float menuMusicVolume = 0.42f;

        private UIDocument _uiDocument;
        private Button _playButton;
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
            _playButton = root.Q<Button>("btn-play");
            _quitButton = root.Q<Button>("btn-quit");

            if (_playButton != null)
            {
                _playButton.clicked += OnPlayClicked;
            }

            if (_quitButton != null)
            {
                _quitButton.clicked += OnQuitClicked;
            }

            MenuFocusUtility.ApplyInitialFocus(_playButton, root);
        }

        private void OnDisable()
        {
            AudioVolumeSettings.VolumesChanged -= ApplyMusicVolume;
            if (_playButton != null) _playButton.clicked -= OnPlayClicked;
            if (_quitButton != null) _quitButton.clicked -= OnQuitClicked;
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
