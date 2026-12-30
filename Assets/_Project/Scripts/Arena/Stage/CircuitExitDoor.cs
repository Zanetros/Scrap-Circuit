using System;
using ScrapCircuit.Core;
using UnityEngine;

namespace ScrapCircuit.Arena
{
    [DisallowMultipleComponent]
    public sealed class CircuitExitDoor : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private Collider triggerZone;
        [SerializeField] private GameObject lockedBarrier;
        [SerializeField] private Renderer[] accentRenderers = Array.Empty<Renderer>();
        [SerializeField] private TextMesh labelMesh;
        [SerializeField, Min(0.1f)] private float dwellSeconds = 0.25f;

        private MaterialPropertyBlock _propertyBlock;
        private bool _isUnlocked;
        private bool _isBossDoor;
        private bool _playerInside;
        private float _dwellTimer;
        private CircuitBusType _assignedBus;

        public event Action<CircuitExitDoor, CircuitBusType, bool> Entered;

        public bool IsUnlocked => _isUnlocked;
        public bool IsBossDoor => _isBossDoor;
        public CircuitBusType AssignedBus => _assignedBus;

        private void Awake()
        {
            _propertyBlock = new MaterialPropertyBlock();
            if (triggerZone != null)
            {
                triggerZone.isTrigger = true;
            }
        }

        public void SetLocked(string lockedLabel = "TRANCADA")
        {
            _isUnlocked = false;
            _isBossDoor = false;
            _assignedBus = CircuitBusType.None;
            _playerInside = false;
            _dwellTimer = 0f;

            if (lockedBarrier != null)
            {
                lockedBarrier.SetActive(true);
            }

            ApplyAccentColor(new Color(0.28f, 0.31f, 0.36f, 1f), 0.1f);
            SetLabel(lockedLabel, new Color(0.65f, 0.7f, 0.78f, 1f));
        }

        public void UnlockForBus(CircuitBusType busType, bool isOverloadContinuation)
        {
            _isUnlocked = true;
            _isBossDoor = false;
            _assignedBus = busType;
            _playerInside = false;
            _dwellTimer = 0f;

            if (lockedBarrier != null)
            {
                lockedBarrier.SetActive(false);
            }

            Color color = CircuitBusInfo.GetColor(busType);
            ApplyAccentColor(color, isOverloadContinuation ? 2.4f : 1.4f);

            string title = CircuitBusInfo.GetDisplayName(busType).ToUpperInvariant();
            string label = isOverloadContinuation ? $"{title}\n[SOBRECARGA]" : title;
            SetLabel(label, color);
        }

        public void UnlockForBoss(CircuitBusType dominantBus)
        {
            _isUnlocked = true;
            _isBossDoor = true;
            _assignedBus = dominantBus;
            _playerInside = false;
            _dwellTimer = 0f;

            if (lockedBarrier != null)
            {
                lockedBarrier.SetActive(false);
            }

            Color color = new Color(1f, 0.8f, 0.2f, 1f);
            ApplyAccentColor(color, 2.2f);
            SetLabel("SALA DO BOSS\n[ENERGIZADA]", color);
        }

        public void ConfigureReferences(Collider trigger, GameObject barrier, Renderer[] accents, TextMesh label)
        {
            triggerZone = trigger;
            lockedBarrier = barrier;
            accentRenderers = accents ?? Array.Empty<Renderer>();
            labelMesh = label;
        }

        private void Update()
        {
            if (!_isUnlocked || !_playerInside)
            {
                return;
            }

            _dwellTimer += Time.deltaTime;
            if (_dwellTimer >= dwellSeconds)
            {
                _isUnlocked = false;
                _playerInside = false;
                Entered?.Invoke(this, _assignedBus, _isBossDoor);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!_isUnlocked || !IsPlayerCollider(other))
            {
                return;
            }

            _playerInside = true;
            _dwellTimer = 0f;
        }

        private void OnTriggerExit(Collider other)
        {
            if (!IsPlayerCollider(other))
            {
                return;
            }

            _playerInside = false;
            _dwellTimer = 0f;
        }

        private static bool IsPlayerCollider(Collider other)
        {
            return other != null && (other.CompareTag(PlayerLocator.PlayerTag) ||
                (other.transform.root != null && other.transform.root.CompareTag(PlayerLocator.PlayerTag)));
        }

        private void ApplyAccentColor(Color color, float emissionIntensity)
        {
            if (_propertyBlock == null)
            {
                _propertyBlock = new MaterialPropertyBlock();
            }

            for (int i = 0; i < accentRenderers.Length; i++)
            {
                Renderer r = accentRenderers[i];
                if (r == null)
                {
                    continue;
                }

                r.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetColor(BaseColorId, color);
                _propertyBlock.SetColor(EmissionColorId, color * emissionIntensity);
                r.SetPropertyBlock(_propertyBlock);
            }
        }

        private void SetLabel(string text, Color color)
        {
            if (labelMesh == null)
            {
                return;
            }

            labelMesh.text = text;
            labelMesh.color = color;
        }
    }
}
