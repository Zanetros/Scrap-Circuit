using System.Collections.Generic;
using ScrapCircuit.Arena;
using ScrapCircuit.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace ScrapCircuit.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class CircuitRunHudController : MonoBehaviour
    {
        [SerializeField] private CircuitRunController runController;

        private UIDocument _uiDocument;
        private Label _roomTitleLabel;
        private Label _busBadgeLabel;
        private Label _scrapLabel;
        private VisualElement _socketsRow;
        private VisualElement _promptContainer;
        private Label _promptTitleLabel;
        private Label _promptSubLabel;
        private VisualElement _fadeOverlay;
        private readonly List<VisualElement> _socketDots = new List<VisualElement>();

        public void SetRunController(CircuitRunController controller)
        {
            if (runController != null)
            {
                runController.StateChanged -= OnRunStateChanged;
                runController.TransitionFadeChanged -= OnTransitionFadeChanged;
            }

            runController = controller;
            if (isActiveAndEnabled && runController != null)
            {
                runController.StateChanged += OnRunStateChanged;
                runController.TransitionFadeChanged += OnTransitionFadeChanged;
            }
        }

        private void Awake()
        {
            _uiDocument = GetComponent<UIDocument>();
            if (runController == null)
            {
                runController = FindFirstObjectByType<CircuitRunController>();
            }
        }

        private void OnEnable()
        {
            BuildHudTree();
            if (runController != null)
            {
                runController.StateChanged += OnRunStateChanged;
                runController.TransitionFadeChanged += OnTransitionFadeChanged;
            }
        }

        private void OnDisable()
        {
            if (runController != null)
            {
                runController.StateChanged -= OnRunStateChanged;
                runController.TransitionFadeChanged -= OnTransitionFadeChanged;
            }
        }

        private void BuildHudTree()
        {
            if (_uiDocument == null || _uiDocument.rootVisualElement == null)
            {
                return;
            }

            VisualElement root = _uiDocument.rootVisualElement;
            root.Clear();
            root.pickingMode = PickingMode.Ignore;

            var topBar = new VisualElement();
            topBar.pickingMode = PickingMode.Ignore;
            topBar.style.position = Position.Absolute;
            topBar.style.top = 14;
            topBar.style.left = 0;
            topBar.style.right = 0;
            topBar.style.alignItems = Align.Center;

            var pill = new VisualElement();
            pill.pickingMode = PickingMode.Ignore;
            pill.style.backgroundColor = new Color(10f / 255f, 16f / 255f, 24f / 255f, 0.86f);
            pill.style.borderTopWidth = 2;
            pill.style.borderBottomWidth = 2;
            pill.style.borderLeftWidth = 2;
            pill.style.borderRightWidth = 2;
            Color border = new Color(56f / 255f, 74f / 255f, 96f / 255f, 1f);
            pill.style.borderTopColor = border;
            pill.style.borderBottomColor = border;
            pill.style.borderLeftColor = border;
            pill.style.borderRightColor = border;
            pill.style.borderTopLeftRadius = 8;
            pill.style.borderTopRightRadius = 8;
            pill.style.borderBottomLeftRadius = 8;
            pill.style.borderBottomRightRadius = 8;
            pill.style.paddingLeft = 18;
            pill.style.paddingRight = 18;
            pill.style.paddingTop = 8;
            pill.style.paddingBottom = 8;
            pill.style.maxWidth = 760;
            pill.style.alignItems = Align.Center;
            pill.style.overflow = Overflow.Hidden;

            _roomTitleLabel = new Label("FASE 1: A FÁBRICA · SALA 1/5");
            _roomTitleLabel.style.color = new Color(241f / 255f, 245f / 255f, 249f / 255f, 1f);
            _roomTitleLabel.style.fontSize = 15;
            _roomTitleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _roomTitleLabel.style.whiteSpace = WhiteSpace.Normal;
            _roomTitleLabel.style.unityTextAlign = TextAnchor.MiddleCenter;

            _busBadgeLabel = new Label("CIRCUITO NEUTRO");
            _busBadgeLabel.style.color = CircuitBusInfo.GetColor(CircuitBusType.None);
            _busBadgeLabel.style.fontSize = 12;
            _busBadgeLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _busBadgeLabel.style.whiteSpace = WhiteSpace.Normal;
            _busBadgeLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _busBadgeLabel.style.marginTop = 3;

            _scrapLabel = new Label("SUCATA: 0");
            _scrapLabel.style.color = new Color(251f / 255f, 191f / 255f, 36f / 255f, 1f);
            _scrapLabel.style.fontSize = 12;
            _scrapLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _scrapLabel.style.marginTop = 3;

            _socketsRow = new VisualElement();
            _socketsRow.style.flexDirection = FlexDirection.Row;
            _socketsRow.style.marginTop = 6;

            pill.Add(_roomTitleLabel);
            pill.Add(_busBadgeLabel);
            pill.Add(_scrapLabel);
            pill.Add(_socketsRow);
            topBar.Add(pill);
            root.Add(topBar);

            _promptContainer = new VisualElement();
            _promptContainer.pickingMode = PickingMode.Ignore;
            _promptContainer.style.position = Position.Absolute;
            _promptContainer.style.bottom = 26;
            _promptContainer.style.left = 0;
            _promptContainer.style.right = 0;
            _promptContainer.style.alignItems = Align.Center;
            _promptContainer.style.display = DisplayStyle.None;

            var promptCard = new VisualElement();
            promptCard.pickingMode = PickingMode.Ignore;
            promptCard.style.backgroundColor = new Color(10f / 255f, 16f / 255f, 24f / 255f, 0.9f);
            promptCard.style.borderTopWidth = 2;
            promptCard.style.borderBottomWidth = 2;
            promptCard.style.borderLeftWidth = 2;
            promptCard.style.borderRightWidth = 2;
            Color accent = new Color(56f / 255f, 189f / 255f, 248f / 255f, 1f);
            promptCard.style.borderTopColor = accent;
            promptCard.style.borderBottomColor = accent;
            promptCard.style.borderLeftColor = accent;
            promptCard.style.borderRightColor = accent;
            promptCard.style.borderTopLeftRadius = 8;
            promptCard.style.borderTopRightRadius = 8;
            promptCard.style.borderBottomLeftRadius = 8;
            promptCard.style.borderBottomRightRadius = 8;
            promptCard.style.paddingLeft = 22;
            promptCard.style.paddingRight = 22;
            promptCard.style.paddingTop = 10;
            promptCard.style.paddingBottom = 10;
            promptCard.style.maxWidth = 760;
            promptCard.style.alignItems = Align.Center;
            promptCard.style.overflow = Overflow.Hidden;

            _promptTitleLabel = new Label();
            _promptTitleLabel.style.color = Color.white;
            _promptTitleLabel.style.fontSize = 15;
            _promptTitleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _promptTitleLabel.style.whiteSpace = WhiteSpace.Normal;
            _promptTitleLabel.style.unityTextAlign = TextAnchor.MiddleCenter;

            _promptSubLabel = new Label();
            _promptSubLabel.style.color = new Color(203f / 255f, 213f / 255f, 225f / 255f, 1f);
            _promptSubLabel.style.fontSize = 13;
            _promptSubLabel.style.whiteSpace = WhiteSpace.Normal;
            _promptSubLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _promptSubLabel.style.marginTop = 4;

            promptCard.Add(_promptTitleLabel);
            promptCard.Add(_promptSubLabel);
            _promptContainer.Add(promptCard);
            root.Add(_promptContainer);

            _fadeOverlay = new VisualElement();
            _fadeOverlay.pickingMode = PickingMode.Ignore;
            _fadeOverlay.style.position = Position.Absolute;
            _fadeOverlay.style.top = 0;
            _fadeOverlay.style.bottom = 0;
            _fadeOverlay.style.left = 0;
            _fadeOverlay.style.right = 0;
            _fadeOverlay.style.backgroundColor = Color.black;
            _fadeOverlay.style.opacity = 0f;
            _fadeOverlay.style.display = DisplayStyle.None;
            root.Add(_fadeOverlay);
        }

        private void OnTransitionFadeChanged(float alpha)
        {
            if (_fadeOverlay == null)
            {
                return;
            }

            float clamped = Mathf.Clamp01(alpha);
            _fadeOverlay.style.opacity = clamped;
            _fadeOverlay.style.display = clamped > 0.005f ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void OnRunStateChanged(CircuitRunSnapshot snapshot)
        {
            if (_roomTitleLabel == null)
            {
                BuildHudTree();
                if (_roomTitleLabel == null)
                {
                    return;
                }
            }

            if (snapshot.IsBossRoom)
            {
                _roomTitleLabel.text = $"{snapshot.StageDisplayName.ToUpperInvariant()} · SALA DO BOSS";
                _busBadgeLabel.text = "SUPERVISOR DA FÁBRICA";
                _busBadgeLabel.style.color = new Color(1f, 0.8f, 0.2f, 1f);
            }
            else
            {
                int roomNumber = snapshot.CurrentRoomIndex + 1;
                _roomTitleLabel.text = $"{snapshot.StageDisplayName.ToUpperInvariant()} · SALA {roomNumber}/{snapshot.NormalRoomCount} · INIMIGOS: {snapshot.RemainingEnemies}";
                string busTitle = CircuitBusInfo.GetDisplayName(snapshot.ActiveBus).ToUpperInvariant();
                _busBadgeLabel.text = snapshot.IsOverloaded
                    ? $"{busTitle} · {CircuitBusInfo.GetOverloadSummary(snapshot.ActiveBus)}"
                    : $"{busTitle} · {CircuitBusInfo.GetEffectSummary(snapshot.ActiveBus)}";
                _busBadgeLabel.style.color = CircuitBusInfo.GetColor(snapshot.ActiveBus);
            }

            if (_scrapLabel != null)
            {
                _scrapLabel.text = $"SUCATA: {snapshot.ScrapBalance}";
            }

            RefreshSocketDots(snapshot);
            RefreshPrompt(snapshot);
        }

        private void RefreshSocketDots(CircuitRunSnapshot snapshot)
        {
            int socketCount = Mathf.Max(1, snapshot.NormalRoomCount - 1);
            while (_socketDots.Count < socketCount)
            {
                var dot = new VisualElement();
                dot.style.width = 14;
                dot.style.height = 14;
                dot.style.borderTopLeftRadius = 7;
                dot.style.borderTopRightRadius = 7;
                dot.style.borderBottomLeftRadius = 7;
                dot.style.borderBottomRightRadius = 7;
                dot.style.marginLeft = 4;
                dot.style.marginRight = 4;
                _socketsRow.Add(dot);
                _socketDots.Add(dot);
            }

            for (int i = 0; i < _socketDots.Count; i++)
            {
                CircuitBusType bus = (snapshot.RoutedHistory != null && i < snapshot.RoutedHistory.Count)
                    ? snapshot.RoutedHistory[i]
                    : CircuitBusType.None;
                _socketDots[i].style.backgroundColor = bus == CircuitBusType.None
                    ? new Color(45f / 255f, 55f / 255f, 70f / 255f, 1f)
                    : CircuitBusInfo.GetColor(bus);
            }
        }

        private void RefreshPrompt(CircuitRunSnapshot snapshot)
        {
            if (snapshot.IsBossDefeated)
            {
                _promptContainer.style.display = DisplayStyle.Flex;
                _promptTitleLabel.text = snapshot.IsKeyCollected
                    ? "CHAVE DO SETOR 2 COLETADA!"
                    : "SUPERVISOR DERROTADO!";
                _promptSubLabel.text = snapshot.IsKeyCollected
                    ? "Pise no Pad de Extração para voltar ao MainHub e destrancar a Fase 2."
                    : "Pegue a Chave Dourada no centro da arena.";
                return;
            }

            if (!snapshot.IsRoomCleared || snapshot.IsBossRoom)
            {
                _promptContainer.style.display = DisplayStyle.None;
                return;
            }

            _promptContainer.style.display = DisplayStyle.Flex;
            if (snapshot.CurrentRoomIndex >= snapshot.NormalRoomCount - 1)
            {
                _promptTitleLabel.text = "PORTÃO DO BOSS LIBERADO!";
                _promptSubLabel.text = "Aproxime-se da porta dourada e pressione Clique Esq. ou X para entrar.";
                return;
            }

            string optA = FormatOption("ESQ", snapshot.OptionA, snapshot.OptionAOverloads);
            string optB = FormatOption("DIR", snapshot.OptionB, snapshot.OptionBOverloads);
            _promptTitleLabel.text = "SALA LIMPA · CLIQUE ESQ. OU X NA PORTA PARA ENTRAR";
            _promptSubLabel.text = $"{optA}   |   {optB}";
        }

        private static string FormatOption(string side, CircuitBusType bus, bool overloads)
        {
            string name = CircuitBusInfo.GetDisplayName(bus).ToUpperInvariant();
            return overloads ? $"{side}: {name} [SOBRECARGA!]" : $"{side}: {name}";
        }
    }
}
