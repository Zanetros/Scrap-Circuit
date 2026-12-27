using System;
using UnityEngine;

namespace ScrapCircuit.Circuit
{
    /// <summary>
    /// Floating, rotating world pickup dropped by enemies.
    /// Raises PickupRequested when the player touches it so the UI modal can confirm and pick a socket.
    /// </summary>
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

        public ModuleDefinition Definition => moduleDefinition;
        public bool IsCollected => _collected;

        private void Awake()
        {
            _renderers = GetComponentsInChildren<MeshRenderer>(true);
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
            if (_collected)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (_declineCooldownTimer > 0f)
            {
                _declineCooldownTimer = Mathf.Max(0f, _declineCooldownTimer - dt);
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

        private void OnTriggerEnter(Collider other)
        {
            TryPromptPickup(other);
        }

        private void OnTriggerStay(Collider other)
        {
            // Allows re-prompting if the player walks back or stays after declineCooldown expires.
            if (_declineCooldownTimer <= 0f && Time.timeScale > 0f)
            {
                TryPromptPickup(other);
            }
        }

        public void MarkDeclined()
        {
            _declineCooldownTimer = declineCooldown;
        }

        public void Consume()
        {
            _collected = true;
            SetRenderersVisible(true);
            gameObject.SetActive(false);
        }

        private void TryPromptPickup(Collider other)
        {
            if (_collected || _declineCooldownTimer > 0f || moduleDefinition == null || Time.timeScale <= 0f)
            {
                return;
            }

            ChassisSocketSystem sockets = other.GetComponentInParent<ChassisSocketSystem>();
            if (sockets == null)
            {
                return;
            }

            if (PickupRequested != null)
            {
                PickupRequested.Invoke(this, sockets);
            }
            else if (sockets.TryEquipModule(moduleDefinition))
            {
                // Fallback if no modal UI listener exists in a test scene.
                Consume();
            }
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
