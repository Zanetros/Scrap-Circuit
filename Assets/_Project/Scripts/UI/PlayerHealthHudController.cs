using ScrapCircuit.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace ScrapCircuit.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class PlayerHealthHudController : MonoBehaviour
    {
        [SerializeField] private HealthComponent playerHealth;

        private UIDocument _uiDocument;
        private VisualElement _healthPanel;
        private Label _valueLabel;
        private VisualElement _barFill;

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

            if (GetComponent<PlayerModulesHudController>() == null)
            {
                gameObject.AddComponent<PlayerModulesHudController>();
            }

            if (GetComponent<PerformanceHudController>() == null)
            {
                gameObject.AddComponent<PerformanceHudController>();
            }
        }

        private void OnEnable()
        {
            BindVisualElements();

            if (playerHealth != null)
            {
                playerHealth.HealthChanged += OnHealthChanged;
                UpdateDisplay(playerHealth.CurrentHealth, playerHealth.MaxHealth);
            }
        }

        private void OnDisable()
        {
            if (playerHealth != null)
            {
                playerHealth.HealthChanged -= OnHealthChanged;
            }
        }

        public void SetHealthTarget(HealthComponent health)
        {
            if (playerHealth != null)
            {
                playerHealth.HealthChanged -= OnHealthChanged;
            }

            playerHealth = health;

            if (playerHealth != null && isActiveAndEnabled)
            {
                playerHealth.HealthChanged += OnHealthChanged;
                UpdateDisplay(playerHealth.CurrentHealth, playerHealth.MaxHealth);
            }
        }

        private void BindVisualElements()
        {
            if (_uiDocument == null || _uiDocument.rootVisualElement == null)
            {
                return;
            }

            VisualElement root = _uiDocument.rootVisualElement;
            _healthPanel = root.Q<VisualElement>("health-panel");
            _valueLabel = root.Q<Label>("health-value");
            _barFill = root.Q<VisualElement>("health-bar-fill");

            if (_healthPanel != null)
            {
                bool hideInHub = HubSceneRules.IsMainHubScene(gameObject.scene.name);
                _healthPanel.style.display = hideInHub ? DisplayStyle.None : DisplayStyle.Flex;
            }
        }

        private void OnHealthChanged(float current, float max)
        {
            UpdateDisplay(current, max);
        }

        private void UpdateDisplay(float current, float max)
        {
            if (_valueLabel == null || _barFill == null)
            {
                BindVisualElements();
            }

            int currentInt = Mathf.CeilToInt(current);
            int maxInt = Mathf.CeilToInt(max);
            float ratio = max > 0f ? Mathf.Clamp01(current / max) : 0f;

            if (_valueLabel != null)
            {
                _valueLabel.text = $"{currentInt} / {maxInt}";
            }

            if (_barFill != null)
            {
                _barFill.style.width = new Length(ratio * 100f, LengthUnit.Percent);
                _barFill.EnableInClassList("health-bar-fill--mid", ratio <= 0.5f && ratio > 0.25f);
                _barFill.EnableInClassList("health-bar-fill--low", ratio <= 0.25f);
            }
        }
    }
}
