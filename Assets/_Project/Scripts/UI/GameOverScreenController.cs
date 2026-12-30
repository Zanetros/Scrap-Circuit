using System.Collections;
using ScrapCircuit.Arena;
using ScrapCircuit.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace ScrapCircuit.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class GameOverScreenController : MonoBehaviour
    {
        private const string DefaultHubSceneName = "MainHub";
        private const string DefaultReturnToHubLabel = "Voltar ao Hub";

        [Header("References")]
        [SerializeField] private HealthComponent playerHealth;
        [SerializeField] private string mainMenuSceneName = "MainMenu";
        [SerializeField] private string restartTargetSceneName = string.Empty;
        [SerializeField] private string restartButtonLabelOverride = string.Empty;

        [Header("Timing")]
        [SerializeField, Min(0f)] private float showDelay = 2f;

        private UIDocument _uiDocument;
        private VisualElement _overlay;
        private Button _restartButton;
        private Button _mainMenuButton;
        private Button _quitButton;
        private Coroutine _showRoutine;
        private bool _isPending;
        private bool _isShown;

        public bool IsPending => _isPending;
        public bool IsShown => _isShown;
        public float ShowDelay => showDelay;

        private void Awake()
        {
            _uiDocument = GetComponent<UIDocument>();

            if (playerHealth == null)
            {
                GameObject playerObj = GameObject.FindWithTag("Player");
                if (playerObj != null)
                {
                    playerHealth = playerObj.GetComponent<HealthComponent>();
                }
            }

            ResolveStageHubFallback();
        }

        private void OnEnable()
        {
            BindOrBuildElements();
            HideImmediate();

            if (playerHealth != null)
            {
                playerHealth.Died += OnPlayerDied;
            }
        }

        private void OnDisable()
        {
            if (playerHealth != null)
            {
                playerHealth.Died -= OnPlayerDied;
            }

            if (_showRoutine != null)
            {
                StopCoroutine(_showRoutine);
                _showRoutine = null;
            }

            if (_isPending || _isShown)
            {
                _isPending = false;
                _isShown = false;
                Time.timeScale = 1f;
                AudioListener.pause = false;
            }
            else
            {
                _isPending = false;
            }

            UnbindElements();
        }

        public static bool ShouldShowOverlay(bool playerDied, float elapsedSinceDeath, float delay)
        {
            if (!playerDied)
            {
                return false;
            }

            return elapsedSinceDeath >= Mathf.Max(0f, delay);
        }

        public static string ResolveRestartTargetScene(string configuredTargetScene, string stageHubScene, string activeSceneName)
        {
            if (!string.IsNullOrWhiteSpace(configuredTargetScene)) return configuredTargetScene;
            if (!string.IsNullOrWhiteSpace(stageHubScene)) return stageHubScene;
            return activeSceneName;
        }

        public static string ResolveRestartButtonLabel(string configuredLabelOverride, string stageHubScene, string defaultLabel)
        {
            if (!string.IsNullOrWhiteSpace(configuredLabelOverride)) return configuredLabelOverride;
            if (!string.IsNullOrWhiteSpace(stageHubScene)) return DefaultReturnToHubLabel;
            return defaultLabel;
        }

        private void OnPlayerDied()
        {
            if (_isPending || _isShown)
            {
                return;
            }

            _isPending = true;
            AudioListener.pause = true;
            if (showDelay <= 0f)
            {
                ShowImmediate();
            }
            else
            {
                _showRoutine = StartCoroutine(ShowAfterDelay());
            }
        }

        private IEnumerator ShowAfterDelay()
        {
            yield return new WaitForSeconds(showDelay);
            _showRoutine = null;
            ShowImmediate();
        }

        private void ShowImmediate()
        {
            if (_isShown)
            {
                return;
            }

            if (_overlay == null)
            {
                BindOrBuildElements();
            }

            _isPending = false;
            _isShown = true;
            Time.timeScale = 0f;
            AudioListener.pause = true;

            if (_overlay != null)
            {
                _overlay.RemoveFromClassList("gameover-overlay--hidden");
                _overlay.style.display = DisplayStyle.Flex;
            }

            MenuFocusUtility.ApplyInitialFocus(_restartButton, _overlay);
        }

        private void OnRestartClicked()
        {
            _isShown = false;
            _isPending = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;

            string stageHubScene = ResolveActiveStageHubSceneName();
            string targetScene = ResolveRestartTargetScene(restartTargetSceneName, stageHubScene, string.Empty);
            if (!string.IsNullOrWhiteSpace(targetScene))
            {
                SceneManager.LoadScene(targetScene);
                return;
            }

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

        private void ResolveStageHubFallback()
        {
            string stageHubScene = ResolveActiveStageHubSceneName();
            if (string.IsNullOrWhiteSpace(stageHubScene)) return;

            if (string.IsNullOrWhiteSpace(restartTargetSceneName)) restartTargetSceneName = stageHubScene;
            if (string.IsNullOrWhiteSpace(restartButtonLabelOverride)) restartButtonLabelOverride = DefaultReturnToHubLabel;
        }

        private static string ResolveActiveStageHubSceneName()
        {
            CircuitRunController runController = FindFirstObjectByType<CircuitRunController>();
            if (runController == null) return string.Empty;

            return runController.StageDefinition != null && !string.IsNullOrWhiteSpace(runController.StageDefinition.HubSceneName)
                ? runController.StageDefinition.HubSceneName
                : DefaultHubSceneName;
        }

        private void OnMainMenuClicked()
        {
            _isShown = false;
            _isPending = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneManager.LoadScene(mainMenuSceneName);
        }

        private void OnQuitClicked()
        {
            _isShown = false;
            _isPending = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void BindOrBuildElements()
        {
            if (_uiDocument == null || _uiDocument.rootVisualElement == null)
            {
                return;
            }

            UnbindElements();

            VisualElement root = _uiDocument.rootVisualElement;
            _overlay = root.Q<VisualElement>("gameover-overlay");

            if (_overlay == null)
            {
                BuildFallbackTree(root);
            }
            else
            {
                _restartButton = root.Q<Button>("btn-gameover-restart");
                _mainMenuButton = root.Q<Button>("btn-gameover-menu");
                _quitButton = root.Q<Button>("btn-gameover-quit");
            }

            if (_restartButton != null)
            {
                string resolvedLabel = ResolveRestartButtonLabel(
                    restartButtonLabelOverride,
                    ResolveActiveStageHubSceneName(),
                    _restartButton.text);
                if (!string.IsNullOrWhiteSpace(resolvedLabel))
                {
                    _restartButton.text = resolvedLabel;
                }

                _restartButton.clicked += OnRestartClicked;
            }
            if (_mainMenuButton != null) _mainMenuButton.clicked += OnMainMenuClicked;
            if (_quitButton != null) _quitButton.clicked += OnQuitClicked;
        }

        private void BuildFallbackTree(VisualElement root)
        {
            _overlay = new VisualElement { name = "gameover-overlay" };
            _overlay.AddToClassList("gameover-overlay");
            _overlay.style.position = Position.Absolute;
            _overlay.style.left = 0;
            _overlay.style.right = 0;
            _overlay.style.top = 0;
            _overlay.style.bottom = 0;
            _overlay.style.backgroundColor = new Color(8f / 255f, 12f / 255f, 18f / 255f, 0.84f);
            _overlay.style.alignItems = Align.Center;
            _overlay.style.justifyContent = Justify.Center;

            VisualElement card = new VisualElement { name = "gameover-card" };
            card.style.width = 480;
            card.style.paddingTop = 36;
            card.style.paddingBottom = 36;
            card.style.paddingLeft = 40;
            card.style.paddingRight = 40;
            card.style.backgroundColor = new Color(16f / 255f, 22f / 255f, 32f / 255f, 1f);
            card.style.borderTopWidth = 2;
            card.style.borderBottomWidth = 2;
            card.style.borderLeftWidth = 2;
            card.style.borderRightWidth = 2;
            Color accentRed = new Color(239f / 255f, 68f / 255f, 68f / 255f, 1f);
            card.style.borderTopColor = accentRed;
            card.style.borderBottomColor = accentRed;
            card.style.borderLeftColor = accentRed;
            card.style.borderRightColor = accentRed;
            card.style.borderTopLeftRadius = 8;
            card.style.borderTopRightRadius = 8;
            card.style.borderBottomLeftRadius = 8;
            card.style.borderBottomRightRadius = 8;
            card.style.alignItems = Align.Center;

            Label kicker = new Label("SYSTEM FAILURE");
            kicker.style.color = new Color(248f / 255f, 113f / 255f, 113f / 255f, 1f);
            kicker.style.fontSize = 14;
            kicker.style.unityFontStyleAndWeight = FontStyle.Bold;
            kicker.style.marginBottom = 8;

            Label title = new Label("GAME OVER");
            title.style.color = new Color(248f / 255f, 250f / 255f, 252f / 255f, 1f);
            title.style.fontSize = 38;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.marginBottom = 14;

            VisualElement divider = new VisualElement();
            divider.style.width = 220;
            divider.style.height = 3;
            divider.style.backgroundColor = accentRed;
            divider.style.marginBottom = 16;

            Label subtitle = new Label("Your chassis was destroyed.") { name = "gameover-subtitle" };
            subtitle.style.color = new Color(203f / 255f, 213f / 255f, 225f / 255f, 1f);
            subtitle.style.fontSize = 16;
            subtitle.style.unityTextAlign = TextAnchor.MiddleCenter;
            subtitle.style.marginBottom = 28;

            VisualElement actions = new VisualElement();
            actions.style.width = Length.Percent(100f);
            actions.style.alignItems = Align.Stretch;

            _restartButton = CreateFallbackButton("btn-gameover-restart", "Recomeçar Fase", 12f);
            _mainMenuButton = CreateFallbackButton("btn-gameover-menu", "Menu Principal", 12f);
            _quitButton = CreateFallbackButton("btn-gameover-quit", "Sair do Jogo", 0f);

            actions.Add(_restartButton);
            actions.Add(_mainMenuButton);
            actions.Add(_quitButton);

            card.Add(kicker);
            card.Add(title);
            card.Add(divider);
            card.Add(subtitle);
            card.Add(actions);

            _overlay.Add(card);
            root.Add(_overlay);
        }

        private static Button CreateFallbackButton(string elementName, string text, float marginBottom)
        {
            Color normalBg = new Color(30f / 255f, 41f / 255f, 59f / 255f, 1f);
            Color normalBorder = new Color(100f / 255f, 116f / 255f, 139f / 255f, 1f);
            Color highlightBg = new Color(14f / 255f, 165f / 255f, 233f / 255f, 1f);
            Color highlightBorder = new Color(125f / 255f, 211f / 255f, 252f / 255f, 1f);
            Color textColor = new Color(248f / 255f, 250f / 255f, 252f / 255f, 1f);

            Button button = new Button { name = elementName, text = text };
            button.style.height = 48;
            button.style.borderTopLeftRadius = 5;
            button.style.borderTopRightRadius = 5;
            button.style.borderBottomLeftRadius = 5;
            button.style.borderBottomRightRadius = 5;
            button.style.borderTopWidth = 2;
            button.style.borderBottomWidth = 2;
            button.style.borderLeftWidth = 2;
            button.style.borderRightWidth = 2;
            button.style.color = textColor;
            button.style.fontSize = 16;
            button.style.unityFontStyleAndWeight = FontStyle.Bold;
            button.style.marginBottom = marginBottom;

            ApplyButtonPalette(button, normalBg, normalBorder);
            button.RegisterCallback<FocusInEvent>(_ => ApplyButtonPalette(button, highlightBg, highlightBorder));
            button.RegisterCallback<FocusOutEvent>(_ => ApplyButtonPalette(button, normalBg, normalBorder));
            button.RegisterCallback<PointerEnterEvent>(_ => ApplyButtonPalette(button, highlightBg, highlightBorder));
            button.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (button.focusController?.focusedElement != button)
                {
                    ApplyButtonPalette(button, normalBg, normalBorder);
                }
            });

            return button;
        }

        private static void ApplyButtonPalette(Button button, Color background, Color border)
        {
            button.style.backgroundColor = background;
            button.style.borderTopColor = border;
            button.style.borderBottomColor = border;
            button.style.borderLeftColor = border;
            button.style.borderRightColor = border;
        }

        private void UnbindElements()
        {
            if (_restartButton != null) _restartButton.clicked -= OnRestartClicked;
            if (_mainMenuButton != null) _mainMenuButton.clicked -= OnMainMenuClicked;
            if (_quitButton != null) _quitButton.clicked -= OnQuitClicked;
        }

        private void HideImmediate()
        {
            if (_overlay != null)
            {
                _overlay.AddToClassList("gameover-overlay--hidden");
                _overlay.style.display = DisplayStyle.None;
            }
        }
    }
}
