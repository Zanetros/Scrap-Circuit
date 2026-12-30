using System.Collections.Generic;
using ScrapCircuit.Circuit;
using ScrapCircuit.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace ScrapCircuit.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class PlayerModulesHudController : MonoBehaviour
    {
        private sealed class SlotView
        {
            public VisualElement Root;
            public Label SocketLabel;
            public VisualElement IconElement;
            public Label PlaceholderLabel;
            public Label NameLabel;
        }

        [SerializeField] private ChassisSocketSystem playerSockets;

        private UIDocument _uiDocument;
        private VisualElement _modulesPanel;
        private Label _countLabel;
        private VisualElement _slotsRow;
        private readonly List<SlotView> _slotViews = new List<SlotView>();
        private bool _isSubscribed;

        private void Awake()
        {
            _uiDocument = GetComponent<UIDocument>();

            if (playerSockets == null)
            {
                GameObject playerObj = GameObject.FindWithTag("Player");
                if (playerObj != null)
                {
                    playerSockets = playerObj.GetComponent<ChassisSocketSystem>();
                }
            }
        }

        private void OnEnable()
        {
            BindVisualElements();
            SubscribeToSockets();
            RefreshDisplay();
        }

        private void Start()
        {
            BindVisualElements();
            SubscribeToSockets();
            RefreshDisplay();
        }

        private void OnDisable()
        {
            UnsubscribeFromSockets();
        }

        public void SetSocketTarget(ChassisSocketSystem sockets)
        {
            UnsubscribeFromSockets();
            playerSockets = sockets;

            if (isActiveAndEnabled)
            {
                SubscribeToSockets();
                RefreshDisplay();
            }
        }

        public static string FormatSocketShortLabel(string rawDisplayName, int socketIndex)
        {
            if (!string.IsNullOrWhiteSpace(rawDisplayName))
            {
                if (rawDisplayName.IndexOf("Left", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "LEFT";
                }

                if (rawDisplayName.IndexOf("Right", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "RIGHT";
                }

                if (rawDisplayName.IndexOf("Back", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "BACK";
                }

                if (rawDisplayName.IndexOf("Feet", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    rawDisplayName.IndexOf("Foot", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    rawDisplayName.IndexOf("Leg", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "FEET";
                }

                return rawDisplayName.Trim().ToUpperInvariant();
            }

            return $"SLOT {socketIndex + 1}";
        }

        public static string FormatCountText(int equippedCount, int socketCount)
        {
            int safeSockets = Mathf.Max(0, socketCount);
            int safeEquipped = Mathf.Clamp(equippedCount, 0, safeSockets);
            return $"{safeEquipped} / {safeSockets}";
        }

        private void SubscribeToSockets()
        {
            if (_isSubscribed || playerSockets == null)
            {
                return;
            }

            playerSockets.ModuleEquipped += OnModuleEquipped;
            _isSubscribed = true;
        }

        private void UnsubscribeFromSockets()
        {
            if (!_isSubscribed || playerSockets == null)
            {
                _isSubscribed = false;
                return;
            }

            playerSockets.ModuleEquipped -= OnModuleEquipped;
            _isSubscribed = false;
        }

        private void BindVisualElements()
        {
            if (_uiDocument == null || _uiDocument.rootVisualElement == null)
            {
                return;
            }

            VisualElement root = _uiDocument.rootVisualElement;
            _modulesPanel = root.Q<VisualElement>("modules-panel");
            _countLabel = root.Q<Label>("modules-count");
            _slotsRow = root.Q<VisualElement>("modules-slots-row");

            if (_modulesPanel != null)
            {
                bool hideInHub = HubSceneRules.IsMainHubScene(gameObject.scene.name);
                _modulesPanel.style.display = hideInHub ? DisplayStyle.None : DisplayStyle.Flex;
            }
        }

        private void OnModuleEquipped(int socketIndex, ModuleDefinition definition)
        {
            RefreshDisplay();
        }

        private void RefreshDisplay()
        {
            if (_slotsRow == null || _countLabel == null)
            {
                BindVisualElements();
            }

            if (_slotsRow == null || playerSockets == null)
            {
                return;
            }

            int socketCount = Mathf.Max(0, playerSockets.SocketCount);
            EnsureSlotViews(socketCount);

            if (_countLabel != null)
            {
                _countLabel.text = FormatCountText(playerSockets.EquippedCount, socketCount);
            }

            for (int i = 0; i < socketCount; i++)
            {
                ModuleDefinition def = playerSockets.GetEquippedDefinition(i);
                string socketName = FormatSocketShortLabel(playerSockets.GetSocketDisplayName(i), i);
                ApplySlotState(_slotViews[i], socketName, def, i == socketCount - 1);
            }
        }

        private void EnsureSlotViews(int socketCount)
        {
            if (_slotViews.Count == socketCount)
            {
                return;
            }

            _slotsRow.Clear();
            _slotViews.Clear();

            for (int i = 0; i < socketCount; i++)
            {
                SlotView view = CreateSlotView();
                _slotViews.Add(view);
                _slotsRow.Add(view.Root);
            }
        }

        private static SlotView CreateSlotView()
        {
            VisualElement root = new VisualElement { pickingMode = PickingMode.Ignore };
            root.AddToClassList("module-slot");

            Label socketLabel = new Label { pickingMode = PickingMode.Ignore };
            socketLabel.AddToClassList("module-slot-socket");
            root.Add(socketLabel);

            VisualElement iconFrame = new VisualElement { pickingMode = PickingMode.Ignore };
            iconFrame.AddToClassList("module-slot-icon-frame");

            VisualElement iconElement = new VisualElement { pickingMode = PickingMode.Ignore };
            iconElement.AddToClassList("module-slot-icon");

            Label placeholderLabel = new Label("—") { pickingMode = PickingMode.Ignore };
            placeholderLabel.AddToClassList("module-slot-placeholder");

            iconFrame.Add(iconElement);
            iconFrame.Add(placeholderLabel);
            root.Add(iconFrame);

            Label nameLabel = new Label { pickingMode = PickingMode.Ignore };
            nameLabel.AddToClassList("module-slot-name");
            root.Add(nameLabel);

            return new SlotView
            {
                Root = root,
                SocketLabel = socketLabel,
                IconElement = iconElement,
                PlaceholderLabel = placeholderLabel,
                NameLabel = nameLabel
            };
        }

        private static void ApplySlotState(SlotView view, string socketName, ModuleDefinition def, bool isLast)
        {
            bool hasModule = def != null;

            view.Root.EnableInClassList("module-slot--equipped", hasModule);
            view.Root.EnableInClassList("module-slot--last", isLast);
            view.SocketLabel.text = socketName;

            bool hasIcon = hasModule && def.icon != null;
            view.IconElement.style.display = hasIcon ? DisplayStyle.Flex : DisplayStyle.None;
            view.IconElement.style.backgroundImage = hasIcon
                ? new StyleBackground(def.icon)
                : StyleKeyword.None;

            view.PlaceholderLabel.style.display = hasIcon ? DisplayStyle.None : DisplayStyle.Flex;
            view.PlaceholderLabel.text = hasModule ? "?" : "—";

            view.NameLabel.text = hasModule && !string.IsNullOrWhiteSpace(def.displayName)
                ? def.displayName
                : "EMPTY";
            view.NameLabel.EnableInClassList("module-slot-name--empty", !hasModule);
        }
    }
}
