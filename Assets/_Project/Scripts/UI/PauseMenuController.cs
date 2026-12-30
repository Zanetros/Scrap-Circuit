using ScrapCircuit.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace ScrapCircuit.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class PauseMenuController : MonoBehaviour
    {
        [Header("Input")]
        [SerializeField] private InputActionReference pauseActionReference;

        [Header("Navigation")]
        [SerializeField] private string mainMenuSceneName = "MainMenu";

        private UIDocument _uiDocument;
        private InputAction _runtimeFallbackPause;

        private VisualElement _overlay;
        private Button _audioTabButton;
        private Button _controlsTabButton;
        private VisualElement _audioPanel;
        private VisualElement _controlsPanel;
        private Slider _masterSlider;
        private Slider _playerSlider;
        private Slider _enemiesSlider;
        private Slider _musicSlider;
        private Label _masterValueLabel;
        private Label _playerValueLabel;
        private Label _enemiesValueLabel;
        private Label _musicValueLabel;
        private Button _resumeButton;
        private Button _restartButton;
        private Button _mainMenuButton;

        private bool _isPaused;
        private float _previousTimeScale = 1f;
        private HealthComponent _playerHealth;
        private GameOverScreenController _gameOverScreen;

        public bool IsPaused => _isPaused;

        private void Awake()
        {
            _uiDocument = GetComponent<UIDocument>();

            GameObject playerObj = GameObject.FindWithTag("Player");
            if (playerObj != null)
            {
                _playerHealth = playerObj.GetComponent<HealthComponent>();
            }

            EnsureGameOverScreenExists();
        }

        private void EnsureGameOverScreenExists()
        {
            _gameOverScreen = FindFirstObjectByType<GameOverScreenController>();
            if (_gameOverScreen != null || _uiDocument == null)
            {
                return;
            }

            GameObject go = new GameObject("UI_GameOverScreen");
            UIDocument doc = go.AddComponent<UIDocument>();
            doc.panelSettings = _uiDocument.panelSettings;
            doc.sortingOrder = _uiDocument.sortingOrder + 5f;
            _gameOverScreen = go.AddComponent<GameOverScreenController>();
        }

        private void OnEnable()
        {
            BindElements();
            SyncSlidersFromSettings();
            HideImmediate();

            if (pauseActionReference != null && pauseActionReference.action != null)
            {
                pauseActionReference.action.performed += OnPausePerformed;
                pauseActionReference.action.Enable();
            }
            else
            {
                EnsureFallbackPauseAction();
                _runtimeFallbackPause.performed += OnPausePerformed;
                _runtimeFallbackPause.Enable();
            }
        }

        private void OnDisable()
        {
            UnbindElements();

            if (pauseActionReference != null && pauseActionReference.action != null)
            {
                pauseActionReference.action.performed -= OnPausePerformed;
                pauseActionReference.action.Disable();
            }

            if (_runtimeFallbackPause != null)
            {
                _runtimeFallbackPause.performed -= OnPausePerformed;
                _runtimeFallbackPause.Disable();
            }

            if (_isPaused)
            {
                _isPaused = false;
                float restored = _previousTimeScale > 0f ? _previousTimeScale : 1f;
                Time.timeScale = restored;
                AudioListener.pause = restored <= 0f;
                AudioVolumeSettings.Save();
            }
        }

        private void OnDestroy()
        {
            _runtimeFallbackPause?.Dispose();
        }

        private void OnPausePerformed(InputAction.CallbackContext _)
        {
            if (IsGameOverActive())
            {
                return;
            }

            if (_isPaused)
            {
                Resume();
            }
            else
            {
                Pause();
            }
        }

        private bool IsGameOverActive()
        {
            if (_playerHealth != null && _playerHealth.IsDead)
            {
                return true;
            }

            return _gameOverScreen != null && (_gameOverScreen.IsPending || _gameOverScreen.IsShown);
        }

        public void Pause()
        {
            if (_isPaused)
            {
                return;
            }

            if (_overlay == null)
            {
                BindElements();
            }

            _previousTimeScale = Time.timeScale;
            _isPaused = true;
            Time.timeScale = 0f;
            AudioListener.pause = true;

            SyncSlidersFromSettings();
            ShowAudioTab();
            _overlay?.RemoveFromClassList("pause-overlay--hidden");
            MenuFocusUtility.ApplyInitialFocus(_resumeButton, _overlay);
        }

        public void Resume()
        {
            if (!_isPaused)
            {
                return;
            }

            _isPaused = false;
            HideImmediate();
            Time.timeScale = _previousTimeScale;
            AudioListener.pause = _previousTimeScale <= 0f;
            AudioVolumeSettings.Save();
        }

        private void OnRestartClicked()
        {
            _isPaused = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            AudioVolumeSettings.Save();

            Scene active = SceneManager.GetActiveScene();
            if (active.buildIndex >= 0)
            {
                SceneManager.LoadScene(active.buildIndex);
            }
            else
            {
                SceneManager.LoadScene(active.name);
            }
        }

        private void OnMainMenuClicked()
        {
            _isPaused = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            AudioVolumeSettings.Save();
            SceneManager.LoadScene(mainMenuSceneName);
        }

        private void BindElements()
        {
            if (_uiDocument == null || _uiDocument.rootVisualElement == null)
            {
                return;
            }

            VisualElement root = _uiDocument.rootVisualElement;
            _overlay = root.Q<VisualElement>("pause-overlay");

            _audioTabButton = root.Q<Button>("tab-audio");
            _controlsTabButton = root.Q<Button>("tab-controls");
            _audioPanel = root.Q<VisualElement>("panel-audio");
            _controlsPanel = root.Q<VisualElement>("panel-controls");

            _masterSlider = root.Q<Slider>("slider-master");
            _playerSlider = root.Q<Slider>("slider-player");
            _enemiesSlider = root.Q<Slider>("slider-enemies");
            _musicSlider = root.Q<Slider>("slider-music");

            _masterValueLabel = root.Q<Label>("val-master");
            _playerValueLabel = root.Q<Label>("val-player");
            _enemiesValueLabel = root.Q<Label>("val-enemies");
            _musicValueLabel = root.Q<Label>("val-music");

            _resumeButton = root.Q<Button>("btn-resume");
            _restartButton = root.Q<Button>("btn-restart");
            _mainMenuButton = root.Q<Button>("btn-main-menu");

            _masterSlider?.RegisterValueChangedCallback(OnMasterChanged);
            _playerSlider?.RegisterValueChangedCallback(OnPlayerChanged);
            _enemiesSlider?.RegisterValueChangedCallback(OnEnemiesChanged);
            _musicSlider?.RegisterValueChangedCallback(OnMusicChanged);

            if (_audioTabButton != null) _audioTabButton.clicked += ShowAudioTab;
            if (_controlsTabButton != null) _controlsTabButton.clicked += ShowControlsTab;
            if (_resumeButton != null) _resumeButton.clicked += Resume;
            if (_restartButton != null) _restartButton.clicked += OnRestartClicked;
            if (_mainMenuButton != null) _mainMenuButton.clicked += OnMainMenuClicked;
        }

        private void UnbindElements()
        {
            _masterSlider?.UnregisterValueChangedCallback(OnMasterChanged);
            _playerSlider?.UnregisterValueChangedCallback(OnPlayerChanged);
            _enemiesSlider?.UnregisterValueChangedCallback(OnEnemiesChanged);
            _musicSlider?.UnregisterValueChangedCallback(OnMusicChanged);

            if (_audioTabButton != null) _audioTabButton.clicked -= ShowAudioTab;
            if (_controlsTabButton != null) _controlsTabButton.clicked -= ShowControlsTab;
            if (_resumeButton != null) _resumeButton.clicked -= Resume;
            if (_restartButton != null) _restartButton.clicked -= OnRestartClicked;
            if (_mainMenuButton != null) _mainMenuButton.clicked -= OnMainMenuClicked;
        }

        private void ShowAudioTab()
        {
            _audioPanel?.RemoveFromClassList("pause-tab-panel--hidden");
            _controlsPanel?.AddToClassList("pause-tab-panel--hidden");
            _audioTabButton?.AddToClassList("pause-tab--active");
            _controlsTabButton?.RemoveFromClassList("pause-tab--active");
        }

        private void ShowControlsTab()
        {
            _audioPanel?.AddToClassList("pause-tab-panel--hidden");
            _controlsPanel?.RemoveFromClassList("pause-tab-panel--hidden");
            _audioTabButton?.RemoveFromClassList("pause-tab--active");
            _controlsTabButton?.AddToClassList("pause-tab--active");
        }

        private void SyncSlidersFromSettings()
        {
            SetSliderAndLabel(_masterSlider, _masterValueLabel, AudioVolumeSettings.Master);
            SetSliderAndLabel(_playerSlider, _playerValueLabel, AudioVolumeSettings.Player);
            SetSliderAndLabel(_enemiesSlider, _enemiesValueLabel, AudioVolumeSettings.Enemies);
            SetSliderAndLabel(_musicSlider, _musicValueLabel, AudioVolumeSettings.Music);
        }

        private void OnMasterChanged(ChangeEvent<float> evt)
        {
            AudioVolumeSettings.Master = evt.newValue;
            UpdatePercentLabel(_masterValueLabel, evt.newValue);
        }

        private void OnPlayerChanged(ChangeEvent<float> evt)
        {
            AudioVolumeSettings.Player = evt.newValue;
            UpdatePercentLabel(_playerValueLabel, evt.newValue);
        }

        private void OnEnemiesChanged(ChangeEvent<float> evt)
        {
            AudioVolumeSettings.Enemies = evt.newValue;
            UpdatePercentLabel(_enemiesValueLabel, evt.newValue);
        }

        private void OnMusicChanged(ChangeEvent<float> evt)
        {
            AudioVolumeSettings.Music = evt.newValue;
            UpdatePercentLabel(_musicValueLabel, evt.newValue);
        }

        private static void SetSliderAndLabel(Slider slider, Label label, float value)
        {
            slider?.SetValueWithoutNotify(value);
            UpdatePercentLabel(label, value);
        }

        private static void UpdatePercentLabel(Label label, float value)
        {
            if (label != null)
            {
                label.text = $"{Mathf.RoundToInt(Mathf.Clamp01(value) * 100f)}%";
            }
        }

        private void HideImmediate()
        {
            _overlay?.AddToClassList("pause-overlay--hidden");
        }

        private void EnsureFallbackPauseAction()
        {
            if (_runtimeFallbackPause != null)
            {
                return;
            }

            _runtimeFallbackPause = new InputAction("Pause", InputActionType.Button);
            _runtimeFallbackPause.AddBinding("<Keyboard>/escape");
            _runtimeFallbackPause.AddBinding("<Gamepad>/start");
        }
    }
}
