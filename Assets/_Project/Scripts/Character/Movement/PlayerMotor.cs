using UnityEngine;
using UnityEngine.InputSystem;

namespace ScrapCircuit.Character
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerMotor : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private PlayerMovementConfig config;
        [SerializeField] private IsometricCameraRig cameraRig;
        [SerializeField] private Transform visualRoot;

        [Header("Input (New Input System)")]
        [Tooltip("Assign Player/Move from InputSystem_Actions, or leave empty to use built-in WASD/Arrows/Gamepad fallback.")]
        [SerializeField] private InputActionReference moveActionReference;

        [Header("Fallback Defaults (used if Config is null)")]
        [SerializeField, Min(0.1f)] private float defaultMoveSpeed = 7.5f;
        [SerializeField, Min(0.1f)] private float defaultAcceleration = 45f;
        [SerializeField, Min(0.1f)] private float defaultDeceleration = 55f;
        [SerializeField, Min(0.1f)] private float defaultTurnSpeed = 14f;
        [SerializeField] private float defaultGravity = -20f;

        private CharacterController _controller;
        private InputAction _runtimeFallbackMove;
        private Vector3 _planarVelocity;
        private float _verticalVelocity;

        public Vector3 PlanarVelocity => _planarVelocity;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();

            if (visualRoot == null)
            {
                visualRoot = transform;
            }

            if (cameraRig == null)
            {
                cameraRig = FindFirstObjectByType<IsometricCameraRig>();
            }
        }

        private void OnEnable()
        {
            if (moveActionReference != null && moveActionReference.action != null)
            {
                moveActionReference.action.Enable();
            }
            else
            {
                EnsureFallbackMoveAction();
                _runtimeFallbackMove.Enable();
            }
        }

        private void OnDisable()
        {
            if (moveActionReference != null && moveActionReference.action != null)
            {
                moveActionReference.action.Disable();
            }

            if (_runtimeFallbackMove != null)
            {
                _runtimeFallbackMove.Disable();
            }
        }

        private void OnDestroy()
        {
            _runtimeFallbackMove?.Dispose();
        }

        private void Update()
        {
            Vector2 moveInput = ReadMoveInput();
            Vector3 desiredDirection = ResolveWorldDirection(moveInput);

            float moveSpeed = config != null ? config.moveSpeed : defaultMoveSpeed;
            float acceleration = config != null ? config.acceleration : defaultAcceleration;
            float deceleration = config != null ? config.deceleration : defaultDeceleration;
            float turnSpeed = config != null ? config.turnSpeed : defaultTurnSpeed;
            float gravity = config != null ? config.gravity : defaultGravity;

            Vector3 targetVelocity = desiredDirection * moveSpeed;
            float rate = desiredDirection.sqrMagnitude > 0.001f ? acceleration : deceleration;
            _planarVelocity = Vector3.MoveTowards(_planarVelocity, targetVelocity, rate * Time.deltaTime);

            if (_controller.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }
            else
            {
                _verticalVelocity += gravity * Time.deltaTime;
            }

            Vector3 motion = _planarVelocity + Vector3.up * _verticalVelocity;
            _controller.Move(motion * Time.deltaTime);

            if (_planarVelocity.sqrMagnitude > 0.01f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(_planarVelocity.normalized, Vector3.up);
                visualRoot.rotation = Quaternion.Slerp(
                    visualRoot.rotation,
                    targetRotation,
                    1f - Mathf.Exp(-turnSpeed * Time.deltaTime));
            }
        }

        private Vector2 ReadMoveInput()
        {
            if (moveActionReference != null && moveActionReference.action != null)
            {
                return moveActionReference.action.ReadValue<Vector2>();
            }

            return _runtimeFallbackMove != null
                ? _runtimeFallbackMove.ReadValue<Vector2>()
                : Vector2.zero;
        }

        private Vector3 ResolveWorldDirection(Vector2 moveInput)
        {
            if (moveInput.sqrMagnitude < 0.0001f)
            {
                return Vector3.zero;
            }

            if (cameraRig != null)
            {
                return cameraRig.InputToWorldDirection(moveInput);
            }

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                Vector3 camForward = Vector3.ProjectOnPlane(mainCam.transform.forward, Vector3.up).normalized;
                Vector3 camRight = Vector3.ProjectOnPlane(mainCam.transform.right, Vector3.up).normalized;
                Vector3 dir = camForward * moveInput.y + camRight * moveInput.x;
                return dir.sqrMagnitude > 1f ? dir.normalized : dir;
            }

            Vector3 fallback = new Vector3(moveInput.x, 0f, moveInput.y);
            return fallback.sqrMagnitude > 1f ? fallback.normalized : fallback;
        }

        private void EnsureFallbackMoveAction()
        {
            if (_runtimeFallbackMove != null)
            {
                return;
            }

            _runtimeFallbackMove = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            _runtimeFallbackMove.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            _runtimeFallbackMove.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            _runtimeFallbackMove.AddBinding("<Gamepad>/leftStick");
        }
    }
}
