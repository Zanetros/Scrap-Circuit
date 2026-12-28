using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ScrapCircuit.Circuit
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class ModulePickup : MonoBehaviour
    {
        public static event Action<ModulePickup, ChassisSocketSystem> PickupRequested;

        [Header("Module Data")]
        [SerializeField] private ModuleDefinition moduleDefinition;

        [Header("Floating & Spin")]
        [SerializeField] private float floatBaseHeight = 0.75f;
        [SerializeField] private float floatAmplitude = 0.16f;
        [SerializeField] private float floatFrequency = 2.6f;
        [SerializeField] private float spinSpeedDegrees = 110f;

        [Header("Lifetime & Blink Warning")]
        [SerializeField, Min(1f)] private float lifetime = 10f;
        [SerializeField, Min(0.5f)] private float blinkWarningDuration = 3f;
        [SerializeField, Min(1f)] private float blinkMinFrequency = 5f;
        [SerializeField, Min(1f)] private float blinkMaxFrequency = 14f;

        [Header("Interaction Input")]
        [Tooltip("Optional override for pickup interact. Leave empty for Keyboard Q / Gamepad West (Square/X) fallback.")]
        [SerializeField] private InputActionReference interactActionReference;

        [Header("Re-Prompt Cooldown (if declined)")]
        [SerializeField, Min(0.1f)] private float declineCooldown = 1.25f;

        private MeshRenderer[] _renderers;
        private Vector3 _anchorPosition;
        private float _phaseOffset;
        private float _remainingLifetime;
        private float _blinkPhase;
        private float _declineCooldownTimer;
        private bool _renderersVisible = true;
        private bool _collected;
        private ChassisSocketSystem _overlappingSockets;
        private InputAction _runtimeFallbackInteract;

        public ModuleDefinition Definition => moduleDefinition;
        public bool IsCollected => _collected;
        public bool IsPlayerInRange => _overlappingSockets != null;

        private void Awake()
        {
            _renderers = GetComponentsInChildren<MeshRenderer>(true);
            if (GetComponent<PickupRangeArrowIndicator>() == null)
            {
                gameObject.AddComponent<PickupRangeArrowIndicator>();
            }
        }

        private void OnEnable()
        {
            if (interactActionReference != null && interactActionReference.action != null)
            {
                interactActionReference.action.Enable();
            }
            else
            {
                EnsureFallbackInteractAction();
                _runtimeFallbackInteract.Enable();
            }
        }

        private void OnDisable()
        {
            _overlappingSockets = null;

            if (interactActionReference != null && interactActionReference.action != null)
            {
                interactActionReference.action.Disable();
            }

            if (_runtimeFallbackInteract != null)
            {
                _runtimeFallbackInteract.Disable();
            }
        }

        private void OnDestroy()
        {
            _runtimeFallbackInteract?.Dispose();
        }

        public void Initialize(ModuleDefinition definition, Vector3 dropWorldPosition)
        {
            moduleDefinition = definition;
            _anchorPosition = new Vector3(dropWorldPosition.x, floatBaseHeight, dropWorldPosition.z);
            transform.position = _anchorPosition;
            _phaseOffset = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            _remainingLifetime = lifetime;
            _blinkPhase = 0f;
            _declineCooldownTimer = 0f;
            _collected = false;
            _overlappingSockets = null;
            SetRenderersVisible(true);
            gameObject.SetActive(true);
        }

        private void Start()
        {
            if (_anchorPosition == Vector3.zero)
            {
                _anchorPosition = new Vector3(transform.position.x, floatBaseHeight, transform.position.z);
            }

            if (_remainingLifetime <= 0f)
            {
                _remainingLifetime = lifetime;
            }
        }

        private void Update()
        {
            if (_collected || Time.timeScale <= 0f)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (_declineCooldownTimer > 0f)
            {
                _declineCooldownTimer = Mathf.Max(0f, _declineCooldownTimer - dt);
            }

            if (CanTriggerPickup(
                _collected,
                _overlappingSockets != null,
                moduleDefinition != null,
                WasInteractPressedThisFrame(),
                _declineCooldownTimer,
                Time.timeScale))
            {
                TriggerPickup(_overlappingSockets);
                if (_collected)
                {
                    return;
                }
            }

            _remainingLifetime -= dt;
            if (_remainingLifetime <= 0f)
            {
                Consume();
                return;
            }

            float bobY = Mathf.Sin(Time.time * floatFrequency + _phaseOffset) * floatAmplitude;
            transform.position = new Vector3(_anchorPosition.x, _anchorPosition.y + bobY, _anchorPosition.z);
            transform.Rotate(Vector3.up, spinSpeedDegrees * dt, Space.World);

            if (_remainingLifetime <= blinkWarningDuration)
            {
                float warningProgress = 1f - Mathf.Clamp01(_remainingLifetime / Mathf.Max(0.01f, blinkWarningDuration));
                float freq = Mathf.Lerp(blinkMinFrequency, blinkMaxFrequency, warningProgress);
                _blinkPhase += dt * freq * Mathf.PI * 2f;
                SetRenderersVisible(Mathf.Sin(_blinkPhase) >= 0f);
            }
            else if (!_renderersVisible)
            {
                SetRenderersVisible(true);
            }
        }

        public static bool CanTriggerPickup(
            bool collected,
            bool hasOverlappingSockets,
            bool hasDefinition,
            bool interactPressed,
            float declineCooldownTimer,
            float timeScale)
        {
            return !collected
                && hasOverlappingSockets
                && hasDefinition
                && interactPressed
                && declineCooldownTimer <= 0f
                && timeScale > 0f;
        }

        private void OnTriggerEnter(Collider other)
        {
            RegisterOverlappingSockets(other);
        }

        private void OnTriggerStay(Collider other)
        {
            if (_overlappingSockets == null)
            {
                RegisterOverlappingSockets(other);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (_overlappingSockets == null)
            {
                return;
            }

            ChassisSocketSystem sockets = other.GetComponentInParent<ChassisSocketSystem>();
            if (sockets == _overlappingSockets)
            {
                _overlappingSockets = null;
            }
        }

        public void MarkDeclined()
        {
            _declineCooldownTimer = declineCooldown;
        }

        public void Consume()
        {
            _collected = true;
            _overlappingSockets = null;
            SetRenderersVisible(true);
            gameObject.SetActive(false);
        }

        private void RegisterOverlappingSockets(Collider other)
        {
            if (_collected || other == null)
            {
                return;
            }

            ChassisSocketSystem sockets = other.GetComponentInParent<ChassisSocketSystem>();
            if (sockets != null)
            {
                _overlappingSockets = sockets;
            }
        }

        private void TriggerPickup(ChassisSocketSystem sockets)
        {
            if (sockets == null || moduleDefinition == null)
            {
                return;
            }

            if (PickupRequested != null)
            {
                PickupRequested.Invoke(this, sockets);
            }
            else if (sockets.TryEquipModule(moduleDefinition))
            {
                Consume();
            }
        }

        private bool WasInteractPressedThisFrame()
        {
            InputAction action = interactActionReference != null && interactActionReference.action != null
                ? interactActionReference.action
                : _runtimeFallbackInteract;

            return action != null && action.WasPressedThisFrame();
        }

        private void EnsureFallbackInteractAction()
        {
            if (_runtimeFallbackInteract != null)
            {
                return;
            }

            _runtimeFallbackInteract = new InputAction("PickupInteract", InputActionType.Button);
            _runtimeFallbackInteract.AddBinding("<Keyboard>/q");
            _runtimeFallbackInteract.AddBinding("<Gamepad>/buttonWest");
        }

        private void SetRenderersVisible(bool visible)
        {
            if (_renderersVisible == visible || _renderers == null)
            {
                return;
            }

            _renderersVisible = visible;
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null)
                {
                    _renderers[i].enabled = visible;
                }
            }
        }
    }
}
