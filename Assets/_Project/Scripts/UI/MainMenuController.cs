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

        private UIDocument _uiDocument;
        private Button _playButton;
        private Button _quitButton;

        private void Awake()
        {
            _uiDocument = GetComponent<UIDocument>();
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        private void OnEnable()
        {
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
                _playButton.Focus();
            }

            if (_quitButton != null)
            {
                _quitButton.clicked += OnQuitClicked;
            }
        }

        private void OnDisable()
        {
            if (_playButton != null) _playButton.clicked -= OnPlayClicked;
            if (_quitButton != null) _quitButton.clicked -= OnQuitClicked;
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
