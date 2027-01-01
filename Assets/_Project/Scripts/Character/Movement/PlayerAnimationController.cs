using ScrapCircuit.Core;
using UnityEngine;

namespace ScrapCircuit.Character
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerMotor))]
    public sealed class PlayerAnimationController : MonoBehaviour
    {
        public static readonly int SpeedHash = Animator.StringToHash("Speed");
        public static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
        public static readonly int MoveXHash = Animator.StringToHash("MoveX");
        public static readonly int MoveZHash = Animator.StringToHash("MoveZ");
        public static readonly int AnimSpeedHash = Animator.StringToHash("AnimSpeed");
        public static readonly int IsTurningHash = Animator.StringToHash("IsTurning");
        public static readonly int TurnYawHash = Animator.StringToHash("TurnYaw");

        [Header("References")]
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private Animator animator;
        [SerializeField] private Transform visualRoot;

        [Header("Locomotion")]
        [SerializeField, Min(0.01f)] private float moveSpeedThreshold = 0.2f;
        [SerializeField, Min(0f)] private float blendDampTime = 0.05f;
        [SerializeField, Min(0f)] private float stopDampTime = 0.03f;
        [SerializeField] private bool groundAnimatorLocalY = true;

        [Header("Stride Sync")]
        [Tooltip("World-space speed (u/s) covered by the run cycle at 1.0x playback speed.")]
        [SerializeField, Min(0.1f)] private float runAnimationReferenceSpeed = 4.2f;
        [SerializeField, Min(0.1f)] private float minAnimSpeed = 0.75f;
        [SerializeField, Min(0.5f)] private float maxAnimSpeed = 2.25f;
        [SerializeField, Min(0f)] private float animSpeedDampTime = 0.05f;

        [Header("Turn In Place")]
        [SerializeField] private bool enableTurnInPlace = true;
        [SerializeField, Range(15f, 80f)] private float turnInPlaceStartAngle = 35f;
        [SerializeField, Range(1f, 20f)] private float turnInPlaceStopAngle = 4f;
        [SerializeField, Min(60f)] private float turnInPlaceMinSpeed = 160f;
        [SerializeField, Min(120f)] private float turnInPlaceMaxSpeed = 380f;
        [SerializeField, Min(1f)] private float turnInPlaceCatchupRate = 4.2f;
        [SerializeField, Min(60f)] private float turnStepReferenceSpeed = 200f;
        [SerializeField, Range(0.25f, 1f)] private float turnStepMaxWeight = 0.65f;
        [SerializeField, Min(0f)] private float turnExitGraceTime = 0.18f;
        [SerializeField, Min(0f)] private float turnYawDampTime = 0.08f;
        [SerializeField, Min(0.5f)] private float maxTurnAnimSpeed = 1.45f;
        [SerializeField, Range(0f, 80f)] private float maxUpperBodyTwist = 60f;
        [SerializeField, Min(1f)] private float upperBodyTwistSmooth = 14f;
        [SerializeField, Min(1f)] private float movingBodyAlignSpeed = 16f;

        private Transform _spineBone;
        private Transform _chestBone;
        private Transform _upperChestBone;
        private Transform _headBone;
        private float _bodyYaw;
        private float _currentUpperBodyTwist;
        private float _turnGraceTimer;
        private float _lastTurnSign;
        private bool _isTurningInPlace;
        private bool _hasInitializedYaw;
        private bool _hasDedicatedTurnParams;

        private void Awake()
        {
            if (motor == null)
            {
                motor = GetComponent<PlayerMotor>();
            }

            if (visualRoot == null)
            {
                Transform found = transform.Find("VisualRoot");
                visualRoot = found != null ? found : transform;
            }

            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>(true);
            }

            if (groundAnimatorLocalY && animator != null && animator.transform != transform)
            {
                Vector3 localPos = animator.transform.localPosition;
                localPos.y = 0f;
                animator.transform.localPosition = localPos;
            }

            CacheHumanoidUpperBodyBones();
            CacheTurnAnimatorParameters();
            InitializeBodyYaw();
            if (GetComponent<ScrapCircuit.Circuit.ChassisSocketSystem>() != null && !TryGetComponent<PlayerModularArmRigController>(out _)) gameObject.AddComponent<PlayerModularArmRigController>();
        }

        private void Update()
        {
            if (motor == null || animator == null || !animator.isActiveAndEnabled)
            {
                return;
            }

            if (!_hasInitializedYaw)
            {
                InitializeBodyYaw();
            }

            float dt = Time.deltaTime;
            Vector3 velocity = motor.PlanarVelocity;
            float planarSpeed = velocity.magnitude;
            float referenceSpeed = motor.EffectiveMoveSpeed;
            bool isMoving = ShouldPlayRun(planarSpeed, moveSpeedThreshold);

            float targetAimYaw = GetReferenceAimYaw();
            float yawVelocity = 0f;

            if (enableTurnInPlace && !PlayerControlGate.IsLocked && CanOffsetAnimatorTransform())
            {
                UpdateTurnInPlaceState(
                    _bodyYaw,
                    targetAimYaw,
                    isMoving,
                    _isTurningInPlace,
                    turnInPlaceStartAngle,
                    turnInPlaceStopAngle,
                    turnInPlaceMinSpeed,
                    turnInPlaceMaxSpeed,
                    turnInPlaceCatchupRate,
                    movingBodyAlignSpeed,
                    dt,
                    out _bodyYaw,
                    out _isTurningInPlace,
                    out yawVelocity);
            }
            else
            {
                _bodyYaw = targetAimYaw;
                _isTurningInPlace = false;
            }

            if (isMoving || !enableTurnInPlace || PlayerControlGate.IsLocked)
            {
                _turnGraceTimer = 0f;
            }
            else if (_isTurningInPlace)
            {
                _turnGraceTimer = turnExitGraceTime;
                if (Mathf.Abs(yawVelocity) > 1f)
                {
                    _lastTurnSign = Mathf.Sign(yawVelocity);
                }
            }
            else if (_turnGraceTimer > 0f)
            {
                _turnGraceTimer = Mathf.Max(0f, _turnGraceTimer - dt);
            }

            bool turnAnimActive = !isMoving && (_isTurningInPlace || _turnGraceTimer > 0f);
            Vector3 facingForward = Quaternion.Euler(0f, _bodyYaw, 0f) * Vector3.forward;
            bool useDedicatedTurn = _hasDedicatedTurnParams && turnAnimActive;
            bool isSteppingInLocomotion = isMoving || (turnAnimActive && !_hasDedicatedTurnParams);
            float activeDampTime = isSteppingInLocomotion ? blendDampTime : stopDampTime;

            Vector2 localMove;
            float normalizedSpeed;
            float targetAnimSpeed;
            float targetTurnYaw = 0f;

            if (isMoving)
            {
                localMove = ComputeLocalMoveVector(velocity, facingForward, runAnimationReferenceSpeed, moveSpeedThreshold);
                normalizedSpeed = ComputeNormalizedSpeed(planarSpeed, referenceSpeed, moveSpeedThreshold);
                targetAnimSpeed = ComputeAnimationPlaybackSpeed(
                    planarSpeed,
                    runAnimationReferenceSpeed,
                    moveSpeedThreshold,
                    minAnimSpeed,
                    maxAnimSpeed);
            }
            else if (useDedicatedTurn)
            {
                localMove = Vector2.zero;
                normalizedSpeed = 0f;
                float effectiveYawVel = _isTurningInPlace ? yawVelocity : _lastTurnSign * (turnStepReferenceSpeed * 0.2f);
                targetTurnYaw = ComputeTurnInPlaceBlend(effectiveYawVel, turnStepReferenceSpeed);
                targetAnimSpeed = ComputeTurnInPlacePlaybackSpeed(
                    effectiveYawVel,
                    turnStepReferenceSpeed,
                    0.85f,
                    maxTurnAnimSpeed);
            }
            else if (turnAnimActive)
            {
                localMove = ComputeTurnInPlaceMoveVector(yawVelocity, turnStepReferenceSpeed, turnStepMaxWeight);
                normalizedSpeed = localMove.magnitude;
                targetAnimSpeed = ComputeTurnInPlacePlaybackSpeed(
                    yawVelocity,
                    turnStepReferenceSpeed,
                    0.85f,
                    maxTurnAnimSpeed);
            }
            else
            {
                localMove = Vector2.zero;
                normalizedSpeed = 0f;
                targetAnimSpeed = 1f;
            }

            float targetTwist = enableTurnInPlace && !isMoving && !PlayerControlGate.IsLocked
                ? ComputeUpperBodyAimTwist(_bodyYaw, targetAimYaw, maxUpperBodyTwist)
                : 0f;
            _currentUpperBodyTwist = Mathf.Lerp(
                _currentUpperBodyTwist,
                targetTwist,
                1f - Mathf.Exp(-upperBodyTwistSmooth * dt));

            animator.SetBool(IsMovingHash, isSteppingInLocomotion);
            animator.SetFloat(SpeedHash, normalizedSpeed, activeDampTime, dt);
            animator.SetFloat(MoveXHash, localMove.x, activeDampTime, dt);
            animator.SetFloat(MoveZHash, localMove.y, activeDampTime, dt);
            animator.SetFloat(AnimSpeedHash, targetAnimSpeed, animSpeedDampTime, dt);

            if (_hasDedicatedTurnParams)
            {
                animator.SetBool(IsTurningHash, useDedicatedTurn);
                animator.SetFloat(TurnYawHash, targetTurnYaw, turnYawDampTime, dt);
            }
        }

        private void LateUpdate()
        {
            if (!enableTurnInPlace || animator == null || !animator.isActiveAndEnabled)
            {
                return;
            }

            if (CanOffsetAnimatorTransform())
            {
                float visualYaw = GetReferenceAimYaw();
                float localYawOffset = Mathf.DeltaAngle(visualYaw, _bodyYaw);
                animator.transform.localRotation = Quaternion.Euler(0f, localYawOffset, 0f);
            }

            if (Mathf.Abs(_currentUpperBodyTwist) > 0.05f)
            {
                ApplyUpperBodyTwist(_currentUpperBodyTwist);
            }
        }

        private void CacheHumanoidUpperBodyBones()
        {
            if (animator == null || !animator.isHuman)
            {
                return;
            }

            _spineBone = animator.GetBoneTransform(HumanBodyBones.Spine);
            _chestBone = animator.GetBoneTransform(HumanBodyBones.Chest);
            _upperChestBone = animator.GetBoneTransform(HumanBodyBones.UpperChest);
            _headBone = animator.GetBoneTransform(HumanBodyBones.Head);
        }

        private void CacheTurnAnimatorParameters()
        {
            _hasDedicatedTurnParams = false;
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }

            bool hasIsTurning = false;
            bool hasTurnYaw = false;
            AnimatorControllerParameter[] parameters = animator.parameters;
            for (int i = 0; i < parameters.Length; i++)
            {
                int hash = parameters[i].nameHash;
                if (hash == IsTurningHash) hasIsTurning = true;
                else if (hash == TurnYawHash) hasTurnYaw = true;
            }

            _hasDedicatedTurnParams = hasIsTurning && hasTurnYaw;
        }

        private void InitializeBodyYaw()
        {
            _bodyYaw = GetReferenceAimYaw();
            _hasInitializedYaw = true;
        }

        private float GetReferenceAimYaw()
        {
            Transform refTransform = visualRoot != null ? visualRoot : transform;
            return refTransform.eulerAngles.y;
        }

        private bool CanOffsetAnimatorTransform()
        {
            return animator != null
                && animator.transform != transform
                && animator.transform != visualRoot;
        }

        private void ApplyUpperBodyTwist(float totalTwistDegrees)
        {
            float spineWeight = _spineBone != null ? 0.25f : 0f;
            float chestWeight = _chestBone != null ? 0.30f : 0f;
            float upperChestWeight = _upperChestBone != null ? 0.20f : 0f;
            float headWeight = _headBone != null ? 0.25f : 0f;
            float weightSum = spineWeight + chestWeight + upperChestWeight + headWeight;
            if (weightSum <= 0.0001f)
            {
                return;
            }

            float invSum = 1f / weightSum;
            RotateBoneWorldYaw(_spineBone, totalTwistDegrees * spineWeight * invSum);
            RotateBoneWorldYaw(_chestBone, totalTwistDegrees * chestWeight * invSum);
            RotateBoneWorldYaw(_upperChestBone, totalTwistDegrees * upperChestWeight * invSum);
            RotateBoneWorldYaw(_headBone, totalTwistDegrees * headWeight * invSum);
        }

        private static void RotateBoneWorldYaw(Transform bone, float yawDegrees)
        {
            if (bone == null || Mathf.Abs(yawDegrees) < 0.001f)
            {
                return;
            }

            bone.rotation = Quaternion.AngleAxis(yawDegrees, Vector3.up) * bone.rotation;
        }

        public static bool ShouldPlayRun(float planarSpeed, float threshold)
        {
            return planarSpeed > Mathf.Max(0.001f, threshold);
        }

        public static float ComputeNormalizedSpeed(float planarSpeed, float referenceSpeed, float threshold)
        {
            if (!ShouldPlayRun(planarSpeed, threshold))
            {
                return 0f;
            }

            float denom = Mathf.Max(0.1f, referenceSpeed);
            return Mathf.Clamp(planarSpeed / denom, 0f, 1.5f);
        }

        public static Vector2 ComputeLocalMoveVector(
            Vector3 planarVelocity,
            Vector3 facingForward,
            float referenceSpeed,
            float threshold)
        {
            planarVelocity.y = 0f;
            float planarSpeed = planarVelocity.magnitude;
            if (!ShouldPlayRun(planarSpeed, threshold))
            {
                return Vector2.zero;
            }

            facingForward.y = 0f;
            Vector3 forward = facingForward.sqrMagnitude > 0.0001f
                ? facingForward.normalized
                : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

            Vector3 moveDir = planarVelocity / planarSpeed;
            float scale = Mathf.Clamp01(planarSpeed / Mathf.Max(0.1f, referenceSpeed));

            float moveX = Vector3.Dot(moveDir, right) * scale;
            float moveZ = Vector3.Dot(moveDir, forward) * scale;
            return new Vector2(moveX, moveZ);
        }

        public static float ComputeAnimationPlaybackSpeed(
            float planarSpeed,
            float referenceStrideSpeed,
            float threshold,
            float minAnimSpeed,
            float maxAnimSpeed)
        {
            if (!ShouldPlayRun(planarSpeed, threshold))
            {
                return 1f;
            }

            float strideSpeed = Mathf.Max(0.1f, referenceStrideSpeed);
            if (planarSpeed <= strideSpeed)
            {
                return 1f;
            }

            float safeMin = Mathf.Max(0.1f, minAnimSpeed);
            float safeMax = Mathf.Max(safeMin, maxAnimSpeed);
            return Mathf.Clamp(planarSpeed / strideSpeed, safeMin, safeMax);
        }

        public static void UpdateTurnInPlaceState(
            float currentBodyYaw,
            float targetAimYaw,
            bool isMoving,
            bool wasTurning,
            float startAngle,
            float stopAngle,
            float minTurnSpeedDegPerSec,
            float maxTurnSpeedDegPerSec,
            float catchupRate,
            float movingAlignSpeed,
            float deltaTime,
            out float newBodyYaw,
            out bool isTurning,
            out float yawVelocityDegPerSec)
        {
            PlayerTurnInPlaceMath.UpdateState(
                currentBodyYaw, targetAimYaw, isMoving, wasTurning,
                startAngle, stopAngle, minTurnSpeedDegPerSec, maxTurnSpeedDegPerSec,
                catchupRate, movingAlignSpeed, deltaTime,
                out newBodyYaw, out isTurning, out yawVelocityDegPerSec);
        }

        public static float ComputeTurnInPlaceBlend(float yawVelocityDegPerSec, float referenceTurnSpeedDegPerSec)
        {
            return PlayerTurnInPlaceMath.ComputeBlend(yawVelocityDegPerSec, referenceTurnSpeedDegPerSec);
        }

        public static Vector2 ComputeTurnInPlaceMoveVector(
            float yawVelocityDegPerSec,
            float referenceTurnSpeedDegPerSec,
            float maxStepWeight)
        {
            return PlayerTurnInPlaceMath.ComputeFallbackMoveVector(
                yawVelocityDegPerSec, referenceTurnSpeedDegPerSec, maxStepWeight);
        }

        public static float ComputeTurnInPlacePlaybackSpeed(
            float yawVelocityDegPerSec,
            float referenceTurnSpeedDegPerSec,
            float minAnimSpeed,
            float maxAnimSpeed)
        {
            return PlayerTurnInPlaceMath.ComputePlaybackSpeed(
                yawVelocityDegPerSec, referenceTurnSpeedDegPerSec, minAnimSpeed, maxAnimSpeed);
        }

        public static float ComputeUpperBodyAimTwist(float bodyYaw, float aimYaw, float maxTwistDegrees)
        {
            return PlayerTurnInPlaceMath.ComputeUpperBodyAimTwist(bodyYaw, aimYaw, maxTwistDegrees);
        }
    }
}
