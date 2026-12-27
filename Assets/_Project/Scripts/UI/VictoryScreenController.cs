using ScrapCircuit.Arena;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace ScrapCircuit.UI
{
    /// <summary>
    /// Celebration screen shown when all waves in WaveSpawner are cleared.
    /// Freezes gameplay while keeping BGM running, and offers Play Again or Main Menu.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class VictoryScreenController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private WaveSpawner waveSpawner;
        [SerializeField] private string mainMenuSceneName = "MainMenu";

        private UIDocument _uiDocument;
        private VisualElement _overlay;
        private Label _subtitleLabel;
        private Button _playAgainButton;
        private Button _mainMenuButton;
        private bool _isShown;

        private void Awake()
        {
            _uiDocument = GetComponent<UIDocument>();
            if (waveSpawner == null)
            {
                waveSpawner = FindFirstObjectByType<WaveSpawner>();
            }
        }

        private void OnEnable()
        {
            BindElements();
            HideImmediate();

            if (waveSpawner != null)
            {
                waveSpawner.AllWavesCleared += OnAllWavesCleared;
            }
        }

        private void OnDisable()
        {
            if (waveSpawner != null)
            {
                waveSpawner.AllWavesCleared -= OnAllWavesCleared;
            }

            UnbindElements();

            if (_isShown)
            {
                _isShown = false;
                Time.timeScale = 1f;
                AudioListener.pause = false;
            }
        }

        private void OnAllWavesCleared()
        {
            if (_isShown)
            {
                return;
            }

            if (_overlay == null)
            {
                BindElements();
            }

            _isShown = true;
            Time.timeScale = 0f;
            AudioListener.pause = true;

            if (_subtitleLabel != null && waveSpawner != null)
            {
                _subtitleLabel.text = $"All {waveSpawner.MaxWaves} waves defeated.";
            }

            _overlay?.RemoveFromClassList("victory-overlay--hidden");
            _playAgainButton?.Focus();
        }

        private void OnPlayAgainClicked()
        {
            _isShown = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;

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
            _isShown = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneManager.LoadScene(mainMenuSceneName);
        }

        private void BindElements()
        {
            if (_uiDocument == null || _uiDocument.rootVisualElement == null)
            {
                return;
            }

            VisualElement root = _uiDocument.rootVisualElement;
            _overlay = root.Q<VisualElement>("victory-overlay");
            _subtitleLabel = root.Q<Label>("victory-subtitle");
            _playAgainButton = root.Q<Button>("btn-play-again");
            _mainMenuButton = root.Q<Button>("btn-victory-menu");

            if (_playAgainButton != null) _playAgainButton.clicked += OnPlayAgainClicked;
            if (_mainMenuButton != null) _mainMenuButton.clicked += OnMainMenuClicked;
        }

        private void UnbindElements()
        {
            if (_playAgainButton != null) _playAgainButton.clicked -= OnPlayAgainClicked;
            if (_mainMenuButton != null) _mainMenuButton.clicked -= OnMainMenuClicked;
        }

        private void HideImmediate()
        {
            _overlay?.AddToClassList("victory-overlay--hidden");
        }
    }
}
