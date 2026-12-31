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

        [Header("Interaction Input")]
        [Tooltip("Optional override for pickup interact. Leave empty for Keyboard Q / Gamepad West (Square/X) fallback.")]
        [SerializeField] private InputActionReference interactActionReference;

        [Header("Re-Prompt Cooldown (if declined)")]
        [SerializeField, Min(0.1f)] private float declineCooldown = 1.25f;

        [Header("Training / Infinite Reuse")]
        [SerializeField] private bool infiniteReusable = false;
        [SerializeField, Min(0.1f)] private float reuseCooldown = 0.45f;

        private Vector3 _anchorPosition;
        private float _phaseOffset;
        private float _declineCooldownTimer;
        private bool _collected;
        private ChassisSocketSystem _overlappingSockets;
        private InputAction _runtimeFallbackInteract;

        public ModuleDefinition Definition => moduleDefinition;
        public bool IsCollected => _collected;
        public bool IsPlayerInRange => _overlappingSockets != null;
        public bool IsInfiniteReusable => infiniteReusable;

        public void SetInfiniteReusable(bool value)
        {
            infiniteReusable = value;
        }

        private void Awake()
        {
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

        private void Start()
        {
            if (_anchorPosition == Vector3.zero)
            {
                _anchorPosition = new Vector3(transform.position.x, floatBaseHeight, transform.position.z);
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

            float bobY = Mathf.Sin(Time.time * floatFrequency + _phaseOffset) * floatAmplitude;
            transform.position = new Vector3(_anchorPosition.x, _anchorPosition.y + bobY, _anchorPosition.z);
            transform.Rotate(Vector3.up, spinSpeedDegrees * dt, Space.World);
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
            if (infiniteReusable)
            {
                _declineCooldownTimer = reuseCooldown;
                return;
            }

            _collected = true;
            _overlappingSockets = null;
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
    }
}
