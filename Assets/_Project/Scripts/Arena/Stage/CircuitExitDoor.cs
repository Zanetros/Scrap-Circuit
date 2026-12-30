using System;
using System.Collections;
using ScrapCircuit.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ScrapCircuit.Arena
{
    [DisallowMultipleComponent]
    public sealed class CircuitExitDoor : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Header("References")]
        [SerializeField] private Collider triggerZone;
        [SerializeField] private GameObject lockedBarrier;
        [SerializeField] private Renderer[] accentRenderers = Array.Empty<Renderer>();
        [SerializeField] private TextMesh labelMesh;
        [SerializeField] private SpriteRenderer emblemRenderer;

        [Header("Open & Entry Animation")]
        [SerializeField, Min(0.1f)] private float doorOpenDuration = 0.32f;
        [SerializeField, Min(0.5f)] private float doorOpenLiftHeight = 2.8f;
        [SerializeField, Min(0.15f)] private float playerWalkInDuration = 0.42f;
        [SerializeField] private Vector3 emblemLocalOffset = new Vector3(0f, 1.45f, 0.42f);
        [SerializeField, Min(0.3f)] private float emblemBaseScale = 1.35f;

        private MaterialPropertyBlock _propertyBlock;
        private InputAction _interactAction;
        private Vector3 _barrierClosedLocalPos;
        private bool _hasBarrierClosedPos;
        private bool _isUnlocked;
        private bool _isBossDoor;
        private bool _playerInside;
        private bool _isTransitioning;
        private bool _holdsControlLock;
        private bool _holdsFireSuppression;
        private CircuitBusType _assignedBus;

        public event Action<CircuitExitDoor, CircuitBusType, bool> Entered;

        public bool IsUnlocked => _isUnlocked;
        public bool IsBossDoor => _isBossDoor;
        public bool IsPlayerInside => _playerInside;
        public CircuitBusType AssignedBus => _assignedBus;

        private void Awake()
        {
            _propertyBlock = new MaterialPropertyBlock();
            if (triggerZone != null)
            {
                triggerZone.isTrigger = true;
            }

            if (lockedBarrier != null)
            {
                _barrierClosedLocalPos = lockedBarrier.transform.localPosition;
                _hasBarrierClosedPos = true;
            }

            if (labelMesh != null)
            {
                labelMesh.gameObject.SetActive(false);
            }

            EnsureEmblemRenderer();
        }

        private void OnEnable()
        {
            EnsureInteractAction();
            _interactAction.Enable();
        }

        private void OnDisable()
        {
            SetPlayerInside(false);
            _interactAction?.Disable();
            ReleaseControlLockIfHeld();
        }

        private void OnDestroy()
        {
            _interactAction?.Dispose();
            SetPlayerInside(false);
            ReleaseControlLockIfHeld();
        }

        public void SetLocked()
        {
            _isUnlocked = false;
            _isBossDoor = false;
            _isTransitioning = false;
            _assignedBus = CircuitBusType.None;
            SetPlayerInside(false);

            ResetBarrierPosition();
            ApplyAccentColor(new Color(0.28f, 0.31f, 0.36f, 1f), 0.1f);
            SetEmblem(DoorEmblemKind.Locked, new Color(0.75f, 0.8f, 0.88f, 1f));
        }

        public void UnlockForBus(CircuitBusType busType, bool isOverloadContinuation)
        {
            _isUnlocked = true;
            _isBossDoor = false;
            _isTransitioning = false;
            _assignedBus = busType;
            _playerInside = false;

            ResetBarrierPosition();
            Color color = CircuitBusInfo.GetColor(busType);
            ApplyAccentColor(color, isOverloadContinuation ? 2.4f : 1.5f);
            SetEmblem(DoorEmblemIcons.FromBus(busType), color);
        }

        public void UnlockForBoss()
        {
            _isUnlocked = true;
            _isBossDoor = true;
            _isTransitioning = false;
            _assignedBus = CircuitBusType.None;
            _playerInside = false;

            ResetBarrierPosition();
            Color color = new Color(1f, 0.8f, 0.2f, 1f);
            ApplyAccentColor(color, 2.2f);
            SetEmblem(DoorEmblemKind.Boss, color);
        }

        public void ConfigureReferences(
            Collider trigger,
            GameObject barrier,
            Renderer[] accents,
            TextMesh label = null,
            SpriteRenderer emblem = null)
        {
            triggerZone = trigger;
            lockedBarrier = barrier;
            accentRenderers = accents ?? Array.Empty<Renderer>();
            labelMesh = label;
            emblemRenderer = emblem;

            if (lockedBarrier != null)
            {
                _barrierClosedLocalPos = lockedBarrier.transform.localPosition;
                _hasBarrierClosedPos = true;
            }
        }

        public static bool CanTriggerDoorInteract(
            bool isUnlocked,
            bool isTransitioning,
            bool playerInside,
            bool interactPressed,
            float timeScale)
        {
            return isUnlocked
                && !isTransitioning
                && playerInside
                && interactPressed
                && timeScale > 0f;
        }

        private void Update()
        {
            UpdateEmblemHighlight();

            bool interactPressed = _interactAction != null && _interactAction.WasPressedThisFrame();
            if (CanTriggerDoorInteract(_isUnlocked, _isTransitioning, _playerInside, interactPressed, Time.timeScale))
            {
                StartCoroutine(PlayOpenAndEnterSequence());
            }
        }

        private IEnumerator PlayOpenAndEnterSequence()
        {
            _isTransitioning = true;
            _isUnlocked = false;
            SetPlayerInside(false);

            AcquireControlLock();
            ProceduralSfx.PlayDoorOpen(transform.position);
            Color burstColor = emblemRenderer != null ? emblemRenderer.color : Color.white;
            ProceduralSfx.SpawnSparkBurst(transform.position + Vector3.up * 0.4f, burstColor, 14);

            Vector3 barrierStart = lockedBarrier != null ? lockedBarrier.transform.localPosition : Vector3.zero;
            Vector3 barrierTarget = barrierStart + Vector3.up * doorOpenLiftHeight;
            Vector3 emblemStart = emblemRenderer != null ? emblemRenderer.transform.localPosition : emblemLocalOffset;
            Vector3 emblemTarget = emblemStart + Vector3.up * doorOpenLiftHeight;

            Collider barrierCollider = lockedBarrier != null ? lockedBarrier.GetComponent<Collider>() : null;
            if (barrierCollider != null)
            {
                barrierCollider.enabled = false;
            }

            float elapsed = 0f;
            float openDuration = Mathf.Max(0.05f, doorOpenDuration);
            while (elapsed < openDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / openDuration));
                if (lockedBarrier != null)
                {
                    lockedBarrier.transform.localPosition = Vector3.Lerp(barrierStart, barrierTarget, t);
                }

                if (emblemRenderer != null)
                {
                    emblemRenderer.transform.localPosition = Vector3.Lerp(emblemStart, emblemTarget, t);
                }

                yield return null;
            }

            Transform player = PlayerLocator.Transform;
            if (player != null)
            {
                CharacterController controller = player.GetComponent<CharacterController>();
                bool hadControllerEnabled = controller != null && controller.enabled;
                if (controller != null)
                {
                    controller.enabled = false;
                }

                Vector3 startPos = player.position;
                Vector3 endPos = transform.TransformPoint(new Vector3(0f, 0f, 1.55f));
                endPos.y = startPos.y;

                Vector3 moveDir = endPos - startPos;
                moveDir.y = 0f;
                Quaternion startRot = player.rotation;
                Quaternion targetRot = moveDir.sqrMagnitude > 0.001f
                    ? Quaternion.LookRotation(moveDir.normalized, Vector3.up)
                    : transform.rotation;

                float walkElapsed = 0f;
                float walkDuration = Mathf.Max(0.05f, playerWalkInDuration);
                while (walkElapsed < walkDuration)
                {
                    walkElapsed += Time.deltaTime;
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(walkElapsed / walkDuration));
                    player.SetPositionAndRotation(
                        Vector3.Lerp(startPos, endPos, t),
                        Quaternion.Slerp(startRot, targetRot, Mathf.Clamp01(t * 2.2f)));
                    yield return null;
                }

                if (controller != null && hadControllerEnabled)
                {
                    controller.enabled = true;
                }
            }

            ReleaseControlLockIfHeld();
            Entered?.Invoke(this, _assignedBus, _isBossDoor);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!_isUnlocked || _isTransitioning || !IsPlayerCollider(other))
            {
                return;
            }

            SetPlayerInside(true);
        }

        private void OnTriggerStay(Collider other)
        {
            if (!_isUnlocked || _isTransitioning || _playerInside || !IsPlayerCollider(other))
            {
                return;
            }

            SetPlayerInside(true);
        }

        private void OnTriggerExit(Collider other)
        {
            if (!IsPlayerCollider(other))
            {
                return;
            }

            SetPlayerInside(false);
        }

        private void SetPlayerInside(bool inside)
        {
            _playerInside = inside;
            if (inside && !_holdsFireSuppression)
            {
                _holdsFireSuppression = true;
                PlayerControlGate.PushFireSuppression();
            }
            else if (!inside && _holdsFireSuppression)
            {
                _holdsFireSuppression = false;
                PlayerControlGate.PopFireSuppression();
            }
        }

        private void ResetBarrierPosition()
        {
            if (lockedBarrier != null)
            {
                lockedBarrier.SetActive(true);
                if (_hasBarrierClosedPos)
                {
                    lockedBarrier.transform.localPosition = _barrierClosedLocalPos;
                }

                Collider barrierCollider = lockedBarrier.GetComponent<Collider>();
                if (barrierCollider != null)
                {
                    barrierCollider.enabled = true;
                }
            }

            EnsureEmblemRenderer();
            if (emblemRenderer != null)
            {
                emblemRenderer.transform.localPosition = emblemLocalOffset;
                emblemRenderer.transform.localScale = Vector3.one * emblemBaseScale;
            }
        }

        private void EnsureEmblemRenderer()
        {
            if (emblemRenderer != null)
            {
                return;
            }

            var emblemObj = new GameObject("DoorEmblem");
            emblemObj.transform.SetParent(transform, false);
            emblemObj.transform.localPosition = emblemLocalOffset;
            emblemObj.transform.localRotation = Quaternion.identity;
            emblemObj.transform.localScale = Vector3.one * emblemBaseScale;
            emblemRenderer = emblemObj.AddComponent<SpriteRenderer>();
            emblemRenderer.sortingOrder = 5;
        }

        private void SetEmblem(DoorEmblemKind kind, Color color)
        {
            EnsureEmblemRenderer();
            if (emblemRenderer == null)
            {
                return;
            }

            emblemRenderer.sprite = DoorEmblemIcons.GetSprite(kind);
            emblemRenderer.color = color;
        }

        private void UpdateEmblemHighlight()
        {
            if (emblemRenderer == null || _isTransitioning)
            {
                return;
            }

            float targetScale = (_isUnlocked && _playerInside)
                ? emblemBaseScale * (1.16f + Mathf.Sin(Time.time * 7f) * 0.06f)
                : emblemBaseScale;

            emblemRenderer.transform.localScale = Vector3.Lerp(
                emblemRenderer.transform.localScale,
                Vector3.one * targetScale,
                Time.deltaTime * 12f);
        }

        private void EnsureInteractAction()
        {
            if (_interactAction != null)
            {
                return;
            }

            _interactAction = new InputAction("DoorInteract", InputActionType.Button);
            _interactAction.AddBinding("<Mouse>/leftButton");
            _interactAction.AddBinding("<Gamepad>/buttonWest");
        }

        private void AcquireControlLock()
        {
            if (_holdsControlLock)
            {
                return;
            }

            _holdsControlLock = true;
            PlayerControlGate.PushLock();
        }

        private void ReleaseControlLockIfHeld()
        {
            if (!_holdsControlLock)
            {
                return;
            }

            _holdsControlLock = false;
            PlayerControlGate.PopLock();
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
    }
}
