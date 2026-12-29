using ScrapCircuit.Circuit;
using UnityEngine;
using UnityEngine.UIElements;

namespace ScrapCircuit.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class ModulePickupUiController : MonoBehaviour
    {
        private UIDocument _uiDocument;
        private VisualElement _overlay;
        private VisualElement _iconElement;
        private Label _nameLabel;
        private Label _damageLabel;
        private Label _rangeLabel;
        private VisualElement _confirmSection;
        private VisualElement _socketSection;
        private VisualElement _socketButtonsContainer;
        private Button _yesButton;
        private Button _noButton;
        private Button _backButton;

        private ModulePickup _activePickup;
        private ChassisSocketSystem _activeSockets;
        private bool _isOpen;

        private void Awake()
        {
            _uiDocument = GetComponent<UIDocument>();
        }

        private void OnEnable()
        {
            BindElements();
            ModulePickup.PickupRequested += OnPickupRequested;
            HideModalImmediate();
        }

        private void OnDisable()
        {
            ModulePickup.PickupRequested -= OnPickupRequested;
            UnbindButtons();

            if (_isOpen)
            {
                _isOpen = false;
                Time.timeScale = 1f;
                AudioListener.pause = false;
            }
        }

        private void BindElements()
        {
            if (_uiDocument == null || _uiDocument.rootVisualElement == null)
            {
                return;
            }

            VisualElement root = _uiDocument.rootVisualElement;
            _overlay = root.Q<VisualElement>("modal-overlay");
            _iconElement = root.Q<VisualElement>("module-icon");
            _nameLabel = root.Q<Label>("module-name");
            _damageLabel = root.Q<Label>("stat-damage");
            _rangeLabel = root.Q<Label>("stat-range");
            _confirmSection = root.Q<VisualElement>("confirm-section");
            _socketSection = root.Q<VisualElement>("socket-section");
            _socketButtonsContainer = root.Q<VisualElement>("socket-buttons-container");
            _yesButton = root.Q<Button>("btn-yes");
            _noButton = root.Q<Button>("btn-no");
            _backButton = root.Q<Button>("btn-back");

            if (_yesButton != null) _yesButton.clicked += OnYesClicked;
            if (_noButton != null) _noButton.clicked += OnNoClicked;
            if (_backButton != null) _backButton.clicked += OnBackClicked;
        }

        private void UnbindButtons()
        {
            if (_yesButton != null) _yesButton.clicked -= OnYesClicked;
            if (_noButton != null) _noButton.clicked -= OnNoClicked;
            if (_backButton != null) _backButton.clicked -= OnBackClicked;
        }

        private void OnPickupRequested(ModulePickup pickup, ChassisSocketSystem sockets)
        {
            if (_isOpen || pickup == null || sockets == null || pickup.Definition == null)
            {
                return;
            }

            if (_overlay == null)
            {
                BindElements();
            }

            _activePickup = pickup;
            _activeSockets = sockets;
            _isOpen = true;

            PopulateModuleInfo(pickup.Definition);
            ShowConfirmStep();

            if (_overlay != null)
            {
                _overlay.RemoveFromClassList("modal-overlay--hidden");
            }

            Time.timeScale = 0f;
            AudioListener.pause = true;
            MenuFocusUtility.ApplyInitialFocus(_yesButton, _overlay);
        }

        private void PopulateModuleInfo(ModuleDefinition def)
        {
            if (_nameLabel != null)
            {
                _nameLabel.text = def.displayName;
            }

            if (_damageLabel != null)
            {
                if (def.displayDamage <= 0f && (!Mathf.Approximately(def.dashDurationMultiplier, 1f) || !Mathf.Approximately(def.dashCooldownMultiplier, 1f)))
                {
                    int cdReduction = Mathf.RoundToInt((1f - def.dashCooldownMultiplier) * 100f);
                    _damageLabel.text = $"{def.dashDurationMultiplier:0.##}x Dash / -{cdReduction}% CD";
                }
                else if (def.displayDamage <= 0f && !Mathf.Approximately(def.moveSpeedMultiplier, 1f))
                {
                    _damageLabel.text = $"{def.moveSpeedMultiplier:0.##}x Speed";
                }
                else
                {
                    _damageLabel.text = $"{Mathf.RoundToInt(def.displayDamage)}{def.damageUnitLabel}";
                }
            }

            if (_rangeLabel != null)
            {
                if (def.allowedSlotCategory == ModuleSlotCategory.Feet)
                {
                    _rangeLabel.text = "Feet (Passive)";
                }
                else if (def.allowedSlotCategory == ModuleSlotCategory.Back)
                {
                    _rangeLabel.text = "Back (Passive)";
                }
                else
                {
                    _rangeLabel.text = def.GetRangeDisplayName();
                }
            }

            if (_iconElement != null)
            {
                _iconElement.style.backgroundImage = def.icon != null
                    ? new StyleBackground(def.icon)
                    : StyleKeyword.None;
            }
        }

        private void ShowConfirmStep()
        {
            _confirmSection?.RemoveFromClassList("action-section--hidden");
            _socketSection?.AddToClassList("action-section--hidden");
            MenuFocusUtility.ApplyInitialFocus(_yesButton, _overlay);
        }

        private void ShowSocketSelectionStep()
        {
            _confirmSection?.AddToClassList("action-section--hidden");
            _socketSection?.RemoveFromClassList("action-section--hidden");
            BuildSocketButtons();
        }

        private void BuildSocketButtons()
        {
            if (_socketButtonsContainer == null || _activeSockets == null)
            {
                return;
            }

            _socketButtonsContainer.Clear();
            int socketCount = _activeSockets.SocketCount;
            Button firstButton = null;

            for (int i = 0; i < socketCount; i++)
            {
                int socketIndex = i;
                if (_activePickup != null &&
                    !_activeSockets.CanEquipInSocket(socketIndex, _activePickup.Definition))
                {
                    continue;
                }

                string socketName = _activeSockets.GetSocketDisplayName(socketIndex);
                ModuleDefinition equipped = _activeSockets.GetEquippedDefinition(socketIndex);

                VisualElement wrapper = new VisualElement();
                wrapper.AddToClassList("socket-slot-wrapper");

                Button socketButton = new Button(() => OnSocketSelected(socketIndex))
                {
                    text = string.Empty
                };
                socketButton.AddToClassList("socket-slot-btn");

                if (equipped == null)
                {
                    Label plusLabel = new Label("+");
                    plusLabel.AddToClassList("socket-slot-plus");
                    plusLabel.pickingMode = PickingMode.Ignore;
                    socketButton.Add(plusLabel);
                }
                else
                {
                    socketButton.AddToClassList("socket-slot-btn--filled");
                    VisualElement iconEl = new VisualElement();
                    iconEl.AddToClassList("socket-slot-icon");
                    iconEl.pickingMode = PickingMode.Ignore;
                    if (equipped.icon != null)
                    {
                        iconEl.style.backgroundImage = new StyleBackground(equipped.icon);
                    }
                    socketButton.Add(iconEl);
                }

                Label caption = new Label(socketName);
                caption.AddToClassList("socket-slot-caption");
                caption.pickingMode = PickingMode.Ignore;

                wrapper.Add(socketButton);
                wrapper.Add(caption);
                _socketButtonsContainer.Add(wrapper);

                if (firstButton == null)
                {
                    firstButton = socketButton;
                }
            }

            MenuFocusUtility.ApplyInitialFocus(firstButton, _overlay);
        }

        public static bool TryResolveAutoEquipSocketIndex(
            ChassisSocketSystem sockets,
            ModuleDefinition definition,
            out int socketIndex)
        {
            socketIndex = -1;
            if (sockets == null || definition == null)
            {
                return false;
            }

            if (definition.allowedSlotCategory != ModuleSlotCategory.Back &&
                definition.allowedSlotCategory != ModuleSlotCategory.Feet)
            {
                return false;
            }

            int socketCount = sockets.SocketCount;
            for (int i = 0; i < socketCount; i++)
            {
                if (sockets.CanEquipInSocket(i, definition))
                {
                    socketIndex = i;
                    return true;
                }
            }

            return false;
        }

        private void OnYesClicked()
        {
            ModuleDefinition definition = _activePickup != null ? _activePickup.Definition : null;
            if (TryResolveAutoEquipSocketIndex(_activeSockets, definition, out int autoSocketIndex))
            {
                OnSocketSelected(autoSocketIndex);
                return;
            }

            ShowSocketSelectionStep();
        }

        private void OnBackClicked()
        {
            ShowConfirmStep();
        }

        private void OnNoClicked()
        {
            if (_activePickup != null)
            {
                _activePickup.MarkDeclined();
            }

            CloseModal();
        }

        private void OnSocketSelected(int socketIndex)
        {
            ModulePickup pickup = _activePickup;
            ChassisSocketSystem sockets = _activeSockets;

            CloseModal();

            if (pickup != null && sockets != null && pickup.Definition != null)
            {
                if (sockets.EquipModuleAtSocket(socketIndex, pickup.Definition))
                {
                    pickup.Consume();
                }
            }
        }

        private void CloseModal()
        {
            _activePickup = null;
            _activeSockets = null;
            _isOpen = false;
            HideModalImmediate();
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        private void HideModalImmediate()
        {
            if (_overlay != null)
            {
                _overlay.AddToClassList("modal-overlay--hidden");
            }
        }
    }
}
