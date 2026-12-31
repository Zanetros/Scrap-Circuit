using System;
using ScrapCircuit.Circuit;
using ScrapCircuit.Core;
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
        [SerializeField] private PlayerAimController aimController;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private bool alignControllerCenterToGround = true;

        [Header("Input (New Input System)")]
        [Tooltip("Assign Player/Move from InputSystem_Actions, or leave empty for built-in WASD/Arrows/Gamepad fallback.")]
        [SerializeField] private InputActionReference moveActionReference;

        [Tooltip("Assign a Dash action, or leave empty for built-in Space / Gamepad Right Trigger fallback.")]
        [SerializeField] private InputActionReference dashActionReference;

        [Header("Mass Testing (Greybox)")]
        [Tooltip("Extra mass added on top of baseMass when testing weight/inertia before attaching modular parts.")]
        [SerializeField, Range(0f, 40f)] private float debugAdditionalMass = 0f;

        [Header("Fallback Defaults (used if Config is null)")]
        [SerializeField, Min(0.1f)] private float defaultMoveSpeed = 7.5f;
        [SerializeField, Min(0.1f)] private float defaultAcceleration = 45f;
        [SerializeField, Min(0.1f)] private float defaultDeceleration = 55f;
        [SerializeField, Range(0f, 1f)] private float defaultFiringMoveSpeedMultiplier = 0.5f;
        [SerializeField, Min(0.1f)] private float defaultTurnSpeed = 18f;
        [SerializeField] private float defaultGravity = -20f;

        private CharacterController _controller;
        private PlayerBasicAttack _basicAttack;
        private ChassisSocketSystem _socketSystem;
        private IMassProvider _massProvider;
        private IMoveSpeedModifierProvider _moveSpeedModifierProvider;
        private IDashModifierProvider _dashModifierProvider;
        private InputAction _runtimeFallbackMove;
        private InputAction _runtimeFallbackDash;

        private Vector3 _planarVelocity;
        private float _verticalVelocity;

        private bool _isDashing;
        private Vector3 _dashDirection;
        private float _dashTimer;
        private float _dashCooldownTimer;
        private float _dashBufferTimer;
        private float _activeDashSpeed;

        public event Action<Vector3, float> Dashed;

        public Vector3 PlanarVelocity => _planarVelocity;
        public bool IsDashing => _isDashing;
        public float DashCooldownRemaining => Mathf.Max(0f, _dashCooldownTimer);
        public float TotalMass => GetBaseMass() + GetAdditionalMass();
        public float EffectiveMoveSpeed => ComputeEffectiveMoveSpeed();
        public float EffectiveDashDuration => ComputeEffectiveDashDuration();
        public float EffectiveDashCooldown => ComputeEffectiveDashCooldown();

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            AlignControllerCenterToGround();
            _basicAttack = GetComponent<PlayerBasicAttack>();
            _socketSystem = GetComponent<ChassisSocketSystem>();
            _massProvider = GetComponent<IMassProvider>();
            _moveSpeedModifierProvider = GetComponent<IMoveSpeedModifierProvider>();
            _dashModifierProvider = GetComponent<IDashModifierProvider>();

            if (visualRoot == null) visualRoot = transform;
            if (cameraRig == null) cameraRig = FindFirstObjectByType<IsometricCameraRig>();
            if (aimController == null) aimController = GetComponent<PlayerAimController>();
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

            if (dashActionReference != null && dashActionReference.action != null)
            {
                dashActionReference.action.performed += OnDashPerformed;
                dashActionReference.action.Enable();
            }
            else
            {
                EnsureFallbackDashAction();
                _runtimeFallbackDash.performed += OnDashPerformed;
                _runtimeFallbackDash.Enable();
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

            if (dashActionReference != null && dashActionReference.action != null)
            {
                dashActionReference.action.performed -= OnDashPerformed;
                dashActionReference.action.Disable();
            }

            if (_runtimeFallbackDash != null)
            {
                _runtimeFallbackDash.performed -= OnDashPerformed;
                _runtimeFallbackDash.Disable();
            }
        }

        private void OnDestroy()
        {
            _runtimeFallbackMove?.Dispose();
            _runtimeFallbackDash?.Dispose();
        }

        private void Update()
        {
            if (PlayerControlGate.IsLocked)
            {
                _planarVelocity = Vector3.zero;
                _isDashing = false;
                return;
            }

            float dt = Time.deltaTime;
            if (_dashCooldownTimer > 0f)
            {
                _dashCooldownTimer = Mathf.Max(0f, _dashCooldownTimer - dt);
            }

            if (_dashBufferTimer > 0f)
            {
                _dashBufferTimer = Mathf.Max(0f, _dashBufferTimer - dt);
            }

            Vector2 moveInput = ReadMoveInput();
            Vector3 desiredDirection = ResolveWorldDirection(moveInput);
            bool isFiring = IsActivelyFiring();

            if (!_isDashing && _dashBufferTimer > 0f && _dashCooldownTimer <= 0f)
            {
                StartDash(desiredDirection);
            }

            if (_isDashing)
            {
                _dashTimer -= dt;
                _planarVelocity = _dashDirection * _activeDashSpeed;

                if (_dashTimer <= 0f)
                {
                    _isDashing = false;
                    float maxNormalSpeed = ComputeMoveSpeedForState(isFiring);
                    if (_planarVelocity.magnitude > maxNormalSpeed)
                    {
                        _planarVelocity = _planarVelocity.normalized * maxNormalSpeed;
                    }
                }
            }
            else
            {
                Vector3 walkDirection = ResolveWalkDirection(desiredDirection, isFiring, GetFiringMoveSpeedMultiplier());
                float effectiveSpeed = ComputeMoveSpeedForState(isFiring);
                float massRatio = GetMassRatio();
                float inertiaExp = config != null ? config.massInertiaExponent : 0.65f;
                float inertiaFactor = 1f / Mathf.Pow(massRatio, inertiaExp);

                float accel = (config != null ? config.acceleration : defaultAcceleration) * inertiaFactor;
                float decel = (config != null ? config.deceleration : defaultDeceleration) * inertiaFactor;

                Vector3 targetVelocity = walkDirection * effectiveSpeed;
                float rate = walkDirection.sqrMagnitude > 0.001f ? accel : decel;
                _planarVelocity = Vector3.MoveTowards(_planarVelocity, targetVelocity, rate * dt);
            }

            float gravity = config != null ? config.gravity : defaultGravity;
            if (_controller.isGrounded && _verticalVelocity < 0f) _verticalVelocity = -2f;
            else _verticalVelocity += gravity * dt;

            Vector3 motion = _planarVelocity + Vector3.up * _verticalVelocity;
            _controller.Move(motion * dt);

            UpdateVisualRotation(dt, isFiring);
        }

        private void OnDashPerformed(InputAction.CallbackContext _)
        {
            _dashBufferTimer = config != null ? config.dashInputBufferTime : 0.12f;
        }

        private void StartDash(Vector3 moveDirection)
        {
            bool dashTowardMove = config == null || config.dashTowardMoveInput;
            Vector3 chosenDir = Vector3.zero;

            if (dashTowardMove && moveDirection.sqrMagnitude > 0.01f)
            {
                chosenDir = moveDirection.normalized;
            }
            else if (aimController != null && aimController.HasValidAim)
            {
                chosenDir = aimController.AimDirection;
            }
            else
            {
                chosenDir = visualRoot.forward;
            }

            chosenDir.y = 0f;
            _dashDirection = chosenDir.sqrMagnitude > 0.001f ? chosenDir.normalized : Vector3.forward;

            float massRatio = GetMassRatio();
            float baseDashSpeed = config != null ? config.dashSpeed : 20f;
            float dashSpeedExp = config != null ? config.massDashSpeedExponent : 0.30f;

            _activeDashSpeed = baseDashSpeed / Mathf.Pow(massRatio, dashSpeedExp);
            _dashTimer = ComputeEffectiveDashDuration();
            _dashCooldownTimer = ComputeEffectiveDashCooldown();
            _dashBufferTimer = 0f;
            _isDashing = true;

            float kineticImpulse = TotalMass * _activeDashSpeed;
            Dashed?.Invoke(_dashDirection, kineticImpulse);
        }

        public static Vector3 ResolveWalkDirection(Vector3 desiredDirection, bool isFiring, float firingSpeedMultiplier = 0.5f)
        {
            return isFiring && firingSpeedMultiplier <= 0f ? Vector3.zero : desiredDirection;
        }

        public static float ApplyFiringSpeedMultiplier(float moveSpeed, bool isFiring, float firingSpeedMultiplier)
        {
            return isFiring ? moveSpeed * Mathf.Clamp01(firingSpeedMultiplier) : moveSpeed;
        }

        public static Vector3 ComputeDesiredFacingDirection(
            bool isFiring,
            bool hasValidAim,
            Vector3 aimDirection,
            Vector3 planarVelocity)
        {
            if (isFiring)
            {
                aimDirection.y = 0f;
                return hasValidAim && aimDirection.sqrMagnitude > 0.001f ? aimDirection.normalized : Vector3.zero;
            }

            planarVelocity.y = 0f;
            return planarVelocity.sqrMagnitude > 0.01f ? planarVelocity.normalized : Vector3.zero;
        }

        private bool IsActivelyFiring()
        {
            return (_basicAttack != null && _basicAttack.IsFiring)
                || (_socketSystem != null && _socketSystem.IsFiring);
        }

        private void UpdateVisualRotation(float dt, bool isFiring)
        {
            bool hasAim = aimController != null && aimController.HasValidAim;
            Vector3 aimDir = hasAim ? aimController.AimDirection : Vector3.zero;
            Vector3 lookDirection = ComputeDesiredFacingDirection(isFiring, hasAim, aimDir, _planarVelocity);
            if (lookDirection.sqrMagnitude < 0.001f) return;

            float turnSpeed = config != null ? config.turnSpeed : defaultTurnSpeed;
            Quaternion targetRotation = Quaternion.LookRotation(lookDirection, Vector3.up);
            visualRoot.rotation = Quaternion.Slerp(visualRoot.rotation, targetRotation, 1f - Mathf.Exp(-turnSpeed * dt));
        }

        private float GetBaseMass()
        {
            return config != null ? Mathf.Max(1f, config.baseMass) : 10f;
        }

        private float GetAdditionalMass()
        {
            float providerMass = _massProvider != null ? Mathf.Max(0f, _massProvider.AdditionalMass) : 0f;
            return providerMass + Mathf.Max(0f, debugAdditionalMass);
        }

        private float GetMassRatio()
        {
            return Mathf.Max(1f, TotalMass / GetBaseMass());
        }

        private float GetFiringMoveSpeedMultiplier()
        {
            return Mathf.Clamp01(config != null ? config.firingMoveSpeedMultiplier : defaultFiringMoveSpeedMultiplier);
        }

        private float ComputeMoveSpeedForState(bool isFiring)
        {
            return ApplyFiringSpeedMultiplier(ComputeEffectiveMoveSpeed(), isFiring, GetFiringMoveSpeedMultiplier());
        }

        private float ComputeEffectiveMoveSpeed()
        {
            float baseSpeed = config != null ? config.moveSpeed : defaultMoveSpeed;
            float penaltyExp = config != null ? config.massSpeedPenaltyExponent : 0.35f;
            float minMultiplier = config != null ? config.minSpeedMultiplier : 0.45f;

            float massMultiplier = Mathf.Max(minMultiplier, 1f / Mathf.Pow(GetMassRatio(), penaltyExp));
            float passiveMultiplier = _moveSpeedModifierProvider != null
                ? Mathf.Max(0.1f, _moveSpeedModifierProvider.MoveSpeedMultiplier)
                : 1f;
            return baseSpeed * massMultiplier * passiveMultiplier;
        }

        private float ComputeEffectiveDashDuration()
        {
            float baseDuration = config != null ? config.dashDuration : 0.16f;
            float durationMult = _dashModifierProvider != null
                ? Mathf.Max(0.1f, _dashModifierProvider.DashDurationMultiplier)
                : 1f;
            return baseDuration * durationMult;
        }

        private float ComputeEffectiveDashCooldown()
        {
            float baseCooldown = config != null ? config.dashCooldown : 0.75f;
            float dashCdExp = config != null ? config.massDashCooldownExponent : 0.25f;
            float cooldownMult = _dashModifierProvider != null
                ? Mathf.Max(0.1f, _dashModifierProvider.DashCooldownMultiplier)
                : 1f;
            return baseCooldown * Mathf.Pow(GetMassRatio(), dashCdExp) * cooldownMult;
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

        public static float ComputeGroundedControllerCenterY(float height, float skinWidth)
        {
            return Mathf.Max(0f, height) * 0.5f + Mathf.Max(0f, skinWidth);
        }

        private void AlignControllerCenterToGround()
        {
            if (!alignControllerCenterToGround || _controller == null)
            {
                return;
            }

            Vector3 center = _controller.center;
            center.y = ComputeGroundedControllerCenterY(_controller.height, _controller.skinWidth);
            _controller.center = center;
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
            _runtimeFallbackMove.AddBinding(
                "<Gamepad>/leftStick",
                processors: "stickDeadzone(min=0.15,max=0.85)");
        }

        private void EnsureFallbackDashAction()
        {
            if (_runtimeFallbackDash != null)
            {
                return;
            }

            _runtimeFallbackDash = new InputAction("Dash", InputActionType.Button);
            _runtimeFallbackDash.AddBinding("<Keyboard>/space");
            _runtimeFallbackDash.AddBinding(
                "<Gamepad>/rightTrigger",
                interactions: "press(pressPoint=0.2)");
        }
    }
}
